using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading;

namespace GamePresence
{
    // Tail only complete UTF-8 lines. A partial line is reread on the next scan.
    internal sealed class FortniteLog
    {
        private const int Limit = 4 * 1024 * 1024;
        private readonly byte[] chunk = new byte[32768], line = new byte[4096];
        private DateTime created;
        private long cursor;
        private int fingerprint;
        private bool skip;

        private static int Fingerprint(Stream stream, long at)
        {
            stream.Position = Math.Max(0, at - 48);
            int hash = 17;
            for (long p = stream.Position; p < at; p++) hash = unchecked(hash * 31 + stream.ReadByte());
            return hash;
        }

        internal void Poll(string file, FortniteSession session, DateTimeOffset now, CancellationToken token)
        {
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var stamp = File.GetCreationTimeUtc(file);
                    long end = stream.Length;
                    if (stamp != created || end < cursor || end - cursor > Limit ||
                        (cursor != 0 && fingerprint != Fingerprint(stream, cursor)))
                    {
                        session.ResetLive();
                        created = stamp;
                        cursor = Math.Max(0, end - Limit);
                        skip = cursor > 0;
                    }
                    stream.Position = cursor;
                    int used = 0;
                    while (stream.Position < end)
                    {
                        token.ThrowIfCancellationRequested();
                        long offset = stream.Position;
                        int n = stream.Read(chunk, 0, (int)Math.Min(chunk.Length, end - offset));
                        if (n == 0) break;
                        for (int i = 0; i < n; i++)
                        {
                            if (chunk[i] != 10)
                            {
                                if (!skip && used < line.Length) line[used++] = chunk[i];
                                else { skip = true; cursor = offset + i + 1; }
                                continue;
                            }
                            cursor = offset + i + 1;
                            if (!skip && used > 33 && line[0] == '[' && line[24] == ']' && line[29] == ']')
                            {
                                const int pos = 30;
                                if (line[pos] == 'L' && line[pos+1] == 'o' && line[pos+2] == 'g')
                                    Parse(Encoding.UTF8.GetString(line, 0, used).TrimEnd('\r'), session, now);
                            }
                            used = 0;
                            skip = false;
                        }
                    }
                    fingerprint = Fingerprint(stream, cursor);
                }
            }
            catch (IOException) { session.ResetLive(); cursor = 0; skip = false; }
            catch (UnauthorizedAccessException) { session.ResetLive(); cursor = 0; skip = false; }
            finally
            {
                Array.Clear(chunk, 0, chunk.Length);
                Array.Clear(line, 0, line.Length);
            }
        }

        private static void Parse(string text, FortniteSession session, DateTimeOffset now)
        {
            string message = text.Substring(30);
            if (!message.StartsWith("LogBattleRoyaleGamePhaseLogic:", StringComparison.Ordinal) &&
                !message.StartsWith("LogFort:", StringComparison.Ordinal) &&
                !message.StartsWith("LogDemo:", StringComparison.Ordinal) &&
                !message.StartsWith("LogFortPostGamePlacementOverlay:", StringComparison.Ordinal) &&
                !message.StartsWith("LogLoad: LoadMap:", StringComparison.Ordinal) &&
                !message.StartsWith("LogExit:", StringComparison.Ordinal)) return;
            DateTimeOffset at;
            if (DateTimeOffset.TryParseExact(text.Substring(1, 23), "yyyy.MM.dd-HH.mm.ss:fff",
                CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out at)
                && at >= session.Start && at <= now.AddSeconds(2)) session.Message(message, at);
        }
    }
}
