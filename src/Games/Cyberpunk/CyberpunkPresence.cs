using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace GamePresence
{
    internal sealed class CyberpunkPresence
    {
        internal CyberpunkMode Mode;
        internal CardFeatures Features = CardFeatures.All;
        private CyberpunkSession session;
        private int processId;
        private DateTimeOffset started;
        private string root, previousPath;
        private DateTime previousWrite;

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, IntPtr token, out IntPtr path);

        private static string SaveRoot()
        {
            var folder = new Guid("4C5C32FF-BB9D-43b0-B5B4-2D72E54EAAA4");
            IntPtr path;
            int result = SHGetKnownFolderPath(ref folder, 0x4000, IntPtr.Zero, out path); // Don't create or verify it.
            string saved;
            try
            {
                saved = result == 0 ? Marshal.PtrToStringUni(path) :
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Saved Games");
            }
            finally { Marshal.FreeCoTaskMem(path); }
            if (string.IsNullOrEmpty(saved) || saved.StartsWith(@"\\", StringComparison.Ordinal) ||
                new DriveInfo(Path.GetPathRoot(saved)).DriveType != DriveType.Fixed) return null;
            return Path.Combine(saved, "CD Projekt Red", "Cyberpunk 2077");
        }

        internal GameActivity ReadActivity(CancellationToken stop, out string hint)
        {
            hint = null;
            int id;
            DateTimeOffset start;
            if (!GameProcess.Find("Cyberpunk2077", out id, out start))
            {
                session = null;
                root = previousPath = null;
                return null;
            }
            if (root == null) root = SaveRoot();
            if (root == null) { hint = Strings.Get("LocalFolder"); return null; }
            var card = Read(root, id, start, DateTimeOffset.UtcNow, stop);
            if (card == null) hint = Strings.Get("CpWaiting");
            return card;
        }

        private static bool Slot(string name)
        {
            int dash = name.IndexOf('-');
            if (dash < 0 || dash == name.Length - 1) return false;
            string kind = name.Substring(0, dash);
            if (kind != "AutoSave" && kind != "QuickSave" && kind != "ManualSave") return false;
            for (int i = dash + 1; i < name.Length; i++)
                if (name[i] < '0' || name[i] > '9') return false;
            return true;
        }

        private static bool Safe(FileSystemInfo entry)
        {
            return entry.Exists && (entry.Attributes & (FileAttributes.ReparsePoint | FileAttributes.Offline)) == 0;
        }

        private static CyberpunkSave ReadSave(FileInfo file, DateTime written)
        {
            if (file.Length < 2 || file.Length > CyberpunkSave.Limit) return null;
            byte[] bytes = new byte[file.Length];
            using (var stream = file.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                for (int offset = 0; offset < bytes.Length; )
                {
                    int count = stream.Read(bytes, offset, bytes.Length - offset);
                    if (count == 0) return null;
                    offset += count;
                }
            }
            file.Refresh();
            if (!Safe(file) || file.Length != bytes.Length || file.LastWriteTimeUtc != written) return null;
            string json = Encoding.UTF8.GetString(bytes).TrimStart('\uFEFF');
            return CyberpunkSave.Parse(json, written);
        }

        internal GameActivity Read(string directory, int id, DateTimeOffset start, DateTimeOffset now, CancellationToken stop)
        {
            if (session == null || id != processId || start != started)
            {
                session = new CyberpunkSession();
                previousPath = null;
                previousWrite = DateTime.MinValue;
                processId = id;
                started = start;
            }
            var saves = new DirectoryInfo(directory);
            for (var parent = saves; parent != null; parent = parent.Parent)
                if (!Safe(parent)) return null;

            FileInfo newest = null;
            DateTime cutoff = now.AddMinutes(-CyberpunkSession.MaxAgeMinutes).UtcDateTime;
            foreach (var slot in saves.EnumerateDirectories())
            {
                if (stop.IsCancellationRequested) return null;
                if (!Slot(slot.Name) || !Safe(slot)) continue;
                var file = new FileInfo(Path.Combine(slot.FullName, "metadata.9.json"));
                if (!Safe(file) || file.LastWriteTimeUtc <= cutoff || file.LastWriteTimeUtc < start.UtcDateTime ||
                    file.LastWriteTimeUtc > now.UtcDateTime || file.LastWriteTimeUtc < previousWrite) continue;
                if (newest == null || file.LastWriteTimeUtc > newest.LastWriteTimeUtc) newest = file;
            }
            if (newest == null) return null;
            DateTime written = newest.LastWriteTimeUtc;
            if (written != previousWrite || newest.FullName != previousPath)
            {
                // Don't replace a good card for a file that's still being written.
                if ((now.UtcDateTime - written).TotalMilliseconds >= 400)
                {
                    CyberpunkSave save = ReadSave(newest, written);
                    if (save == null || save.SavedAt < start) return null;
                    session.Accept(save);
                    previousWrite = written;
                    previousPath = newest.FullName;
                }
            }
            return session.Card(start, now, Mode, Features);
        }
    }
}
