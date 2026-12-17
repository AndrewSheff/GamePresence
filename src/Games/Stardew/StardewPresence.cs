using System;
using System.Globalization;
using System.IO;
using System.Threading;

namespace GamePresence
{
    internal sealed class StardewPresence
    {
        internal FarmMetric Metric;
        internal bool Playful = true;
        internal StardewCard Current { get; private set; }
        internal const int MaxAgeMinutes = 30;
        private DateTimeOffset started;
        private int pid;
        private DateTime written;
        private string slot;
        private int nights;
        private StardewSave last;
        private StardewDay highlight;
        private long length;

        internal GameActivity ReadActivity(CancellationToken stop, out string hint)
        {
            hint = null;
            int processId;
            DateTimeOffset start;
            if (!GameProcess.Find("Stardew Valley", out processId, out start) &&
                !GameProcess.Find("StardewValley", out processId, out start))
            {
                Clear();
                return null;
            }
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrEmpty(profile) || profile.StartsWith(@"\\", StringComparison.Ordinal) ||
                new DriveInfo(Path.GetPathRoot(profile)).DriveType != DriveType.Fixed)
            {
                hint = Strings.Get("LocalFolder");
                return null;
            }
            var card = Read(Path.Combine(profile, "StardewValley", "Saves"), processId, start, DateTimeOffset.UtcNow, stop);
            if (card == null) hint = Strings.Get("SvWaiting");
            return card;
        }

        private void Clear()
        {
            last = null;
            Current = null;
            highlight = null;
            slot = null;
            written = DateTime.MinValue;
            nights = 0;
        }

        private static bool Safe(FileSystemInfo entry)
        {
            return entry.Exists && (entry.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Offline)) == 0;
        }

        private static bool SlotId(string name, out ulong id)
        {
            int i = name.LastIndexOf('_');
            id = 0;
            return i > 0 && ulong.TryParse(name.Substring(i + 1), NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
        }

        private static StardewSave Load(FileInfo file, CancellationToken stop)
        {
            if (!Safe(file) || file.Length < 10 || file.Length > StardewSave.Limit) return null;
            var time = file.LastWriteTimeUtc;
            var size = file.Length;
            StardewSave data;
            using (var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                data = StardewSave.Parse(stream, stop);
            file.Refresh();
            return Safe(file) && size == file.Length && time == file.LastWriteTimeUtc ? data : null;
        }

        internal GameActivity Read(string directory, int processId, DateTimeOffset start, DateTimeOffset now, CancellationToken stop)
        {
            if (pid != processId || start != started)
            {
                Clear();
                pid = processId;
                started = start;
            }
            var root = new DirectoryInfo(directory);
            for (var parent = root; parent != null; parent = parent.Parent)
                if (!Safe(parent)) return null;
            FileInfo latest = null;
            ulong farm = 0;
            var cutoff = now.UtcDateTime.AddMinutes(-MaxAgeMinutes);
            foreach (var folder in root.EnumerateDirectories())
            {
                if (stop.IsCancellationRequested) return null;
                ulong id;
                if (!Safe(folder) || !SlotId(folder.Name, out id)) continue;
                var file = new FileInfo(Path.Combine(folder.FullName, folder.Name));
                if (!Safe(file)) continue;
                var time = file.LastWriteTimeUtc;
                if (time < start.UtcDateTime || time <= cutoff || time > now.UtcDateTime || time < written ||
                    (latest != null && latest.LastWriteTimeUtc >= time)) continue;
                latest = file;
                farm = id;
            }
            if (latest == null || stop.IsCancellationRequested) return null;
            // Wait for the game to finish replacing both files. A backup or
            // SaveGameInfo on its own can never make an activity appear.
            var info = new FileInfo(Path.Combine(latest.DirectoryName, "SaveGameInfo"));
            if (!Safe(info) || info.Length == 0 || info.LastWriteTimeUtc < start.UtcDateTime ||
                Math.Abs((latest.LastWriteTimeUtc - info.LastWriteTimeUtc).TotalSeconds) > 90 ||
                (now.UtcDateTime - latest.LastWriteTimeUtc).TotalSeconds < 1 ||
                (now.UtcDateTime - info.LastWriteTimeUtc).TotalSeconds < 1) return null;
            if (slot != latest.FullName || written != latest.LastWriteTimeUtc || length != latest.Length)
            {
                var next = Load(latest, stop);
                if (next == null || next.Farm != farm || stop.IsCancellationRequested) return null;
                bool same = last != null && latest.FullName == slot && next.Farm == last.Farm;
                if (!same || next.Ordinal != last.Ordinal || next.Played != last.Played)
                {
                    StardewSave prior = same ? last : null;
                    // On the first observation the game's previous-day backup
                    // may supply a baseline, but can never supply the current row.
                    if (last == null)
                    {
                        try { prior = Load(new FileInfo(latest.FullName + "_old"), stop); }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                    highlight = StardewDay.Compare(prior, next, nights + 1);
                    nights = highlight == null ? 1 : nights + 1;
                }
                last = next;
                written = latest.LastWriteTimeUtc;
                length = latest.Length;
                slot = latest.FullName;
            }
            Current = new StardewCard(last, highlight, started);
            return Current.Render(Metric, Playful);
        }
    }
}
