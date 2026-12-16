using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32.SafeHandles;

namespace GamePresence
{
    // Calls and async continuations run on the window's synchronization context.
    // One loop owns all RPC writes, including the final clear for this PID.
    internal sealed class DiscordSession
    {
        private const int RequestTimeoutMs = 5000;
        private const int RefreshIntervalMs = 5000;
        private readonly string applicationId;
        private readonly string pipePrefix;
        private readonly Action<string> status;
        private readonly int pid;
        private readonly int sessionId;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private readonly CancellationTokenSource stopping = new CancellationTokenSource();
        private TaskCompletionSource<bool> changed = NewSignal();
        private NamedPipeClientStream pipe;
        private Task worker;
        private Task shutdown;
        private GameActivity selected;
        private string lastStatus;

        internal DiscordSession(string applicationId, Action<string> status, string pipePrefix)
        {
            this.applicationId = applicationId;
            this.status = status;
            this.pipePrefix = pipePrefix;
            using (var process = Process.GetCurrentProcess())
            {
                pid = process.Id;
                sessionId = process.SessionId;
            }
        }

        internal void Start(GameActivity activity)
        {
            selected = activity;
            worker = RunAsync();
        }

        internal void Select(GameActivity activity)
        {
            if (stopping.IsCancellationRequested || SameActivity(selected, activity)) return;
            selected = activity;
            NotifyChange();
        }

        private static bool SameActivity(GameActivity first, GameActivity second)
        {
            if (first == second) return true;
            return first != null && first.SameCard(second) && first.StartedAt == second.StartedAt;
        }

        private static bool IsRoutineUpdate(GameActivity sent, GameActivity target)
        {
            if (sent == null || target == null) return false;
            if (sent.GameId != target.GameId || sent.StartedAt != target.StartedAt) return false;
            if (sent.IsInMatch && !target.IsInMatch) return false;
            return sent.Details == null || target.Details != null;
        }

        private static TaskCompletionSource<bool> NewSignal()
        {
            return new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        private void NotifyChange()
        {
            var previous = changed;
            changed = NewSignal();
            previous.TrySetResult(true);
        }

        internal Task StopAsync()
        {
            if (shutdown == null) shutdown = StopCoreAsync();
            return shutdown;
        }

        private async Task StopCoreAsync()
        {
            stopping.Cancel();
            NotifyChange();
            // Give a healthy client time to acknowledge the clear. A stalled
            // handshake, read or write must not keep the window open.
            try
            {
                if (worker == null) return;
                if (await Task.WhenAny(worker, Task.Delay(1000)) != worker && pipe != null)
                    pipe.Dispose();
                await worker;
            }
            finally { stopping.Dispose(); }
        }

        private async Task RunAsync()
        {
            while (!stopping.IsCancellationRequested)
            {
                int retryDelay = 5000;
                try
                {
                    await ConnectAsync();
                    stopping.Token.ThrowIfCancellationRequested();
                    await ExchangeAsync();
                }
                catch (OperationCanceledException) { if (stopping.IsCancellationRequested) return; throw; }
                catch (DiscordRejection ex) { Report(ex.Message); retryDelay = 30000; }
                catch (IOException) { Report(Strings.Get("Reconnecting")); }
                catch (InvalidOperationException) { Report(Strings.Get("Reconnecting")); }
                catch (TimeoutException) { Report(Strings.Get("OpenDiscord")); }
                catch (UnauthorizedAccessException) { Report(Strings.Get("ConnectionRejected")); }
                finally
                {
                    if (pipe != null) pipe.Dispose();
                    pipe = null;
                }

                try { await Task.Delay(retryDelay, stopping.Token); }
                catch (OperationCanceledException) { return; }
            }
        }

        private void Report(string message)
        {
            if (stopping.IsCancellationRequested || lastStatus == message) return;
            lastStatus = message;
            status(message);
        }

        [DllImport("kernel32.dll")]
        private static extern bool GetNamedPipeServerSessionId(SafePipeHandle pipeHandle, out int serverSessionId);

        private async Task ConnectAsync()
        {
            bool denied = false;
            for (int index = 0; index < 10; index++)
            {
                stopping.Token.ThrowIfCancellationRequested();
                pipe = new NamedPipeClientStream(".", pipePrefix + index, PipeDirection.InOut,
                    PipeOptions.Asynchronous, System.Security.Principal.TokenImpersonationLevel.Identification);
                try
                {
                    await pipe.ConnectAsync(75, stopping.Token);
                    int serverSessionId;
                    if (GetNamedPipeServerSessionId(pipe.SafePipeHandle, out serverSessionId) && serverSessionId == sessionId)
                        return;
                }
                catch (UnauthorizedAccessException) { denied = true; }
                catch (TimeoutException) { }
                pipe.Dispose();
                pipe = null;
            }
            if (denied) throw new UnauthorizedAccessException();
            throw new TimeoutException();
        }

        private async Task ExchangeAsync()
        {
            await WriteAsync(0, JsonBytes(new { v = 1, client_id = applicationId }));
            bool ready = false;
            GameActivity sent = null;
            string nonce = null;
            Task deadline = Task.Delay(RequestTimeoutMs);
            Task cooldown = null;
            Task<Frame> incoming = ReadFrameAsync(pipe);
            try
            {
                while (true)
                {
                    bool stop = stopping.IsCancellationRequested;
                    if (stop && (!ready || (sent == null && nonce == null))) return;
                    GameActivity target = stop ? null : selected;
                    // Coalesce fast score/clock updates. Never queue a clear behind an old ACK,
                    // and let game changes and loss of telemetry bypass the refresh interval.
                    bool pending = ready && !SameActivity(sent, target);
                    bool defer = pending && cooldown != null && !cooldown.IsCompleted && IsRoutineUpdate(sent, target);
                    if (pending && !defer && (target == null || nonce == null))
                    {
                        sent = target;
                        nonce = Guid.NewGuid().ToString("N");
                        var activity = sent == null ? null : BuildActivity(sent);
                        var args = new { pid = pid, activity = activity };
                        await WriteAsync(1, JsonBytes(new { cmd = "SET_ACTIVITY", args = args, nonce = nonce }));
                        deadline = Task.Delay(RequestTimeoutMs);
                        cooldown = sent == null ? null : Task.Delay(RefreshIntervalMs);
                        // Recheck Stop/Select if it arrived during the write.
                        continue;
                    }

                    var change = changed.Task;
                    var timer = deadline ?? (defer ? cooldown : null);
                    var next = timer == null
                        ? await Task.WhenAny(incoming, change)
                        : await Task.WhenAny(incoming, change, timer);
                    if (next == deadline) throw new IOException(Strings.Get("DiscordTimeout"));
                    if (next != incoming) continue;

                    var frame = await incoming;
                    if (frame.Opcode == 3)
                    {
                        await WriteAsync(4, frame.Payload);
                    }
                    else if (frame.Opcode == 1 || frame.Opcode == 2)
                    {
                        var message = Parse(frame.Payload);
                        string evt = Field(message, "evt");
                        string reply = Field(message, "nonce");
                        if (frame.Opcode == 2 || (evt == "ERROR" && (!ready || reply == null || reply == nonce)))
                            throw Rejection(message, frame.Opcode == 2);
                        if (!ready && evt == "READY")
                        {
                            ready = true;
                            deadline = null;
                            Report(Strings.Get("Connected"));
                        }
                        else if (evt != "ERROR" && nonce != null && reply == nonce && Field(message, "cmd") == "SET_ACTIVITY")
                        {
                            nonce = null;
                            deadline = null;
                            if (sent == null) Report(Strings.Get("Connected"));
                            else if (selected != null && selected.GameId == sent.GameId)
                                Report(Strings.Get("Accepted"));
                        }
                    }
                    incoming = ReadFrameAsync(pipe);
                }
            }
            finally
            {
                // Release an outstanding overlapped read on timeout or exit.
                pipe.Dispose();
                ObserveOnClose(incoming);
            }
        }

        private sealed class DiscordRejection : IOException
        {
            internal DiscordRejection(string message) : base(message) { }
        }

        private static IOException Rejection(Dictionary<string, object> message, bool close)
        {
            // RPC CLOSE and ERROR have different code tables.
            object data;
            if (message.TryGetValue("data", out data) && data is Dictionary<string, object>)
                message = (Dictionary<string, object>)data;
            object value;
            int code = message.TryGetValue("code", out value) && value is int ? (int)value : 0;
            if (code == (close ? 4000 : 4007)) return new DiscordRejection(Strings.Get("BadAppId"));
            if (close && code == 4002) return new DiscordRejection(Strings.Get("RateLimit"));
            if (close) return new IOException();
            return new DiscordRejection(Strings.Get("ActivityRejected"));
        }

        private static void ObserveOnClose(Task operation)
        {
            operation.ContinueWith(t => t.Exception.Handle(ex => true), CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        private Dictionary<string, object> Parse(byte[] bytes)
        {
            try
            {
                var fields = json.DeserializeObject(Encoding.UTF8.GetString(bytes)) as Dictionary<string, object>;
                if (fields != null) return fields;
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            throw new IOException(Strings.Get("InvalidResponse"));
        }

        private static string Field(Dictionary<string, object> message, string key)
        {
            object value;
            return message.TryGetValue(key, out value) ? value as string : null;
        }

        private byte[] JsonBytes(object payload)
        {
            return Encoding.UTF8.GetBytes(json.Serialize(payload));
        }

        private static Dictionary<string, object> BuildActivity(GameActivity activity)
        {
            var data = new Dictionary<string, object> { { "state", activity.State } };
            if (activity.GameName != null)
                data.Add("name", activity.GameName);
            if (!string.IsNullOrEmpty(activity.Details))
                data.Add("details", activity.Details);
            if (activity.GameIconUrl != null)
            {
                var assets = new Dictionary<string, string>
                {
                    { "large_image", activity.GameIconUrl }, { "large_text", activity.IconHint ?? activity.GameName }
                };
                var badge = activity.Badge;
                if (badge != null)
                {
                    assets.Add("small_image", badge.Url);
                    assets.Add("small_text", activity.BadgeHint ?? activity.GameName);
                }
                data.Add("assets", assets);
            }
            if (activity.StartedAt.HasValue)
                data.Add("timestamps", new { start = activity.StartedAt.Value.ToUnixTimeSeconds() });
            return data;
        }

        private async Task WriteAsync(int opcode, byte[] payload)
        {
            var packet = new byte[8 + payload.Length];
            BitConverter.GetBytes(opcode).CopyTo(packet, 0);
            BitConverter.GetBytes(payload.Length).CopyTo(packet, 4);
            payload.CopyTo(packet, 8);
            var write = pipe.WriteAsync(packet, 0, packet.Length);
            if (await Task.WhenAny(write, Task.Delay(RequestTimeoutMs)) != write)
            {
                ObserveOnClose(write);
                throw new IOException(Strings.Get("SendFailed"));
            }
            await write;
        }

        private sealed class Frame
        {
            internal int Opcode;
            internal byte[] Payload;
        }

        private static async Task<Frame> ReadFrameAsync(Stream stream)
        {
            byte[] header = await ReadBytesAsync(stream, 8);
            int size = BitConverter.ToInt32(header, 4);
            if (size < 0 || size > 256 * 1024) throw new IOException(Strings.Get("InvalidSize"));
            return new Frame { Opcode = BitConverter.ToInt32(header, 0), Payload = await ReadBytesAsync(stream, size) };
        }

        private static async Task<byte[]> ReadBytesAsync(Stream stream, int size)
        {
            byte[] buffer = new byte[size];
            int offset = 0;
            while (offset < size)
            {
                int count = await stream.ReadAsync(buffer, offset, size - offset);
                if (count == 0) throw new EndOfStreamException(Strings.Get("Closed"));
                offset += count;
            }
            return buffer;
        }
    }
}
