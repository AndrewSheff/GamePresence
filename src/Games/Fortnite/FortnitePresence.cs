using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace GamePresence
{
    internal sealed class FortnitePresence
    {
        private sealed class Candidate
        {
            internal long Size;
            internal DateTime Modified;
            internal DateTimeOffset Retry;
            internal FortniteReplay Score;
        }

        private readonly Dictionary<string, Candidate> files = new Dictionary<string, Candidate>(StringComparer.OrdinalIgnoreCase);
        private readonly string saved;
        private FortniteSession session;
        private FortniteLog log;
        private int owner;
        internal bool Playful = true;

        internal FortnitePresence(string root)
        {
            saved = root ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "FortniteGame", "Saved");
        }

        internal GameActivity ReadActivity(CancellationToken token, out string hint)
        {
            int pid;
            DateTimeOffset start;
            GameProcess.Find("FortniteClient-Win64-Shipping", out pid, out start);
            return Scan(pid, start, DateTimeOffset.UtcNow, token, out hint);
        }

        internal GameActivity Scan(int pid, DateTimeOffset start, DateTimeOffset now, CancellationToken token, out string hint)
        {
            hint = null;
            token.ThrowIfCancellationRequested();
            if (pid == 0 || pid != owner || session == null || session.Start != start)
            {
                owner = pid;
                files.Clear();
                session = null;
                log = null;
                if (pid == 0) return null;
                session = new FortniteSession(start, now);
                log = new FortniteLog();
            }
            log.Poll(Path.Combine(saved, "Logs", "FortniteGame.log"), session, now, token);
            if (session.NeedsResult(now))
            {
                try { Results(now, token); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return session.Card(now, Playful, out hint);
        }

        private void Results(DateTimeOffset now, CancellationToken token)
        {
            var folder = new DirectoryInfo(Path.Combine(saved, "Demos"));
            if (!folder.Exists) return;
            var results = new List<FortniteReplay>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int read = 0;
            foreach (var file in folder.EnumerateFiles("*.replay"))
            {
                token.ThrowIfCancellationRequested();
                if (file.LastWriteTimeUtc < session.Start.UtcDateTime || file.Length < 64 ||
                    (file.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                string path = file.FullName;
                seen.Add(path);
                Candidate item;
                if (!files.TryGetValue(path, out item) || item.Modified != file.LastWriteTimeUtc || item.Size != file.Length)
                {
                    files[path] = new Candidate { Modified = file.LastWriteTimeUtc, Size = file.Length };
                    continue;
                }
                if (item.Score == null && now >= item.Retry && read < 3)
                {
                    read++;
                    var score = FortniteReplay.Read(path, token);
                    file.Refresh();
                    if (!file.Exists || file.Length != item.Size || file.LastWriteTimeUtc != item.Modified) continue;
                    item.Score = score;
                    item.Retry = now.AddSeconds(15);
                }
                if (item.Score != null) results.Add(item.Score);
            }
            foreach (string path in new List<string>(files.Keys)) if (!seen.Contains(path)) files.Remove(path);
            session.Accept(results, now);
        }
    }
}
