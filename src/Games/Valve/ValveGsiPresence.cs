using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Web.Script.Serialization;

namespace GamePresence
{
    internal sealed class ValveGsiPresence : IDisposable
    {
        private const int SnapshotLifetimeSeconds = 12;
        private readonly string gameId;
        private readonly CounterStrikeSnapshot counterStrike;
        private readonly DotaSnapshot dota;
        private readonly int windowsSession;
        private GameActivity running;
        private readonly object gate = new object();
        private readonly Stopwatch freshness = new Stopwatch();
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 65536, RecursionLimit = 32 };
        private readonly Mutex owner;
        private bool ownsConfig;
        private LoopbackGsiServer server;
        private readonly ValveGsiConfig config;
        private GameActivity snapshot;
        private DateTime receivedUtc;
        private long lastProviderTime;
        private readonly DateTime configChangedUtc;
        private int lastPid;
        internal int ProcessId { get { return lastPid; } }
        internal bool Failed { get { return server == null || server.Failed; } }

        internal ValveGsiPresence(string gameId, string folder, DotaCardOptions dotaCard)
        {
            this.gameId = gameId;
            if (gameId == "dota2") dota = new DotaSnapshot(dotaCard);
            else counterStrike = new CounterStrikeSnapshot(gameId);
            running = new GameActivity { GameId = gameId, State = Strings.Get("Running") };
            using (var self = Process.GetCurrentProcess()) windowsSession = self.SessionId;
            owner = new Mutex(false, @"Local\GamePresence.GSI." + gameId);
            try
            {
                try { ownsConfig = owner.WaitOne(0); }
                catch (AbandonedMutexException) { ownsConfig = true; }
                if (!ownsConfig) throw new IOException(Strings.Get("OtherWindow"));
                config = new ValveGsiConfig(gameId, folder);
                server = LoopbackGsiServer.Register(config.PreferredPort, config.Route, Receive);
                config.Install(server.Port);
                configChangedUtc = config.LastWriteTimeUtc;
            }
            catch { Dispose(); throw; }
        }

        private int Receive(string body)
        {
            Dictionary<string, object> root;
            try { root = json.DeserializeObject(body) as Dictionary<string, object>; }
            catch (ArgumentException) { return 400; }
            catch (InvalidOperationException) { return 400; }
            catch (FormatException) { return 400; }
            catch (OverflowException) { return 400; }
            if (root == null) return 400;
            if (GsiFields.Text(GsiFields.Section(root, "auth"), "token") != config.Token) return 403;
            var provider = GsiFields.Section(root, "provider");
            if (GsiFields.Number(provider, "appid") != (counterStrike == null ? 570 : 730)) return 400;
            object timestamp;
            long sent = 0;
            if (provider.TryGetValue("timestamp", out timestamp) &&
                !long.TryParse(Convert.ToString(timestamp, CultureInfo.InvariantCulture), NumberStyles.None, CultureInfo.InvariantCulture, out sent))
                return 400;
            lock (gate)
            {
                var now = DateTimeOffset.UtcNow;
                bool fresh = IsFresh(now);
                if (timestamp != null && (sent < now.ToUnixTimeSeconds() - SnapshotLifetimeSeconds || sent > now.ToUnixTimeSeconds() + 2 ||
                    (fresh && sent < lastProviderTime))) return 200;
                // Only accepted, ordered frames may change the remembered local player.
                if (!fresh) ResetAdapter();
                var next = dota != null ? dota.Parse(root) : counterStrike.Update(root);
                if (next == null) return 400;
                if (!next.SameCard(snapshot) || snapshot.IsInMatch != next.IsInMatch) snapshot = next;
                lastProviderTime = sent;
                receivedUtc = now.UtcDateTime;
                freshness.Restart();
            }
            return 200;
        }

        // Check both clocks: a delayed packet must not receive a second lifetime,
        // while a wall-clock adjustment must not keep old data indefinitely.
        private bool IsFresh(DateTimeOffset now)
        {
            return snapshot != null && freshness.Elapsed < TimeSpan.FromSeconds(SnapshotLifetimeSeconds)
                && (lastProviderTime == 0 || lastProviderTime >= now.ToUnixTimeSeconds() - SnapshotLifetimeSeconds);
        }

        private void ResetAdapter()
        {
            if (dota != null) dota.Reset();
            else counterStrike.Reset();
        }

        private void ClearSnapshot()
        {
            ResetAdapter();
            snapshot = null;
            receivedUtc = DateTime.MinValue;
            lastProviderTime = 0;
            freshness.Reset();
        }

        internal GameActivity ReadActivity(out string hint)
        {
            hint = Strings.Get("StartGame");
            if (Failed) { hint = Strings.Get("Stopped"); return null; }
            var games = Process.GetProcessesByName(gameId);
            try
            {
                foreach (var game in games)
                {
                    try
                    {
                        if (game.SessionId != windowsSession) continue;
                        DateTimeOffset? startedUtc = null;
                        try { startedUtc = game.StartTime.ToUniversalTime(); }
                        catch (Win32Exception) { }
                        lock (gate) return ActivityForProcess(game.Id, startedUtc, out hint);
                    }
                    catch (InvalidOperationException) { /* Exited between process snapshot and lookup. */ }
                }
                lock (gate) { ClearSnapshot(); lastPid = 0; }
                return null;
            }
            finally { foreach (var game in games) game.Dispose(); }
        }

        private GameActivity ActivityForProcess(int pid, DateTimeOffset? startedUtc, out string hint)
        {
            if (lastPid != 0 && (lastPid != pid || startedUtc > running.StartedAt))
                ClearSnapshot();
            if (startedUtc.HasValue)
            {
                if (receivedUtc < startedUtc.Value.UtcDateTime ||
                    (lastProviderTime != 0 && lastProviderTime < startedUtc.Value.ToUnixTimeSeconds()))
                    ClearSnapshot();
            }
            else if (lastPid != 0 && lastPid != pid) ClearSnapshot();

            // Keep a single origin even when Windows withholds the process start time.
            var now = DateTimeOffset.UtcNow;
            var start = startedUtc ?? (lastPid == pid ? running.StartedAt : null) ?? now;
            running = running.WithStartTime(start);
            lastPid = pid;
            if (IsFresh(now))
            {
                hint = null;
                snapshot = snapshot.WithStartTime(start);
                return snapshot;
            }

            hint = Strings.Get("WaitingForData");
            if (receivedUtc != DateTime.MinValue) return running;
            if (startedUtc.HasValue && configChangedUtc > startedUtc.Value.UtcDateTime)
                hint = Strings.Get("RestartGame");
            return running;
        }

        public void Dispose()
        {
            try
            {
                if (server != null)
                {
                    server.Unregister(config.Route);
                    server = null;
                }
            }
            finally
            {
                if (ownsConfig) { owner.ReleaseMutex(); ownsConfig = false; }
                owner.Dispose();
            }
        }
    }
}
