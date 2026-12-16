using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace GamePresence
{
    internal sealed class SiegeReplayFeed
    {
        private string cachedPath;
        private long cachedSize;
        private DateTime cachedWrite;
        private SiegeRound cachedRound;

        // Query the executable path with limited rights. Siege can run from
        // multiexe while the game writes MatchReplay in its installation root.
        [DllImport("kernel32.dll")]
        private static extern SafeProcessHandle OpenProcess(int access, bool inherit, int pid);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(SafeProcessHandle handle, int flags, StringBuilder path, ref int size);

        internal static string Locate(Process game)
        {
            using (var handle = OpenProcess(0x1000, false, game.Id))
            {
                if (handle.IsInvalid) return null;
                var path = new StringBuilder(32768);
                int length = path.Capacity;
                if (!QueryFullProcessImageName(handle, 0, path, ref length)) return null;
                var install = new FileInfo(path.ToString()).Directory;
                if (string.Equals(install.Name, "multiexe", StringComparison.OrdinalIgnoreCase)) install = install.Parent;
                return Path.Combine(install.FullName, "MatchReplay");
            }
        }

        internal GameActivity Latest(string root, int pid, DateTimeOffset startedAt, DateTimeOffset now)
        {
            if (root == null || !Directory.Exists(root)) return null;
            try
            {
                // ISO local dates in the folder names sort in match order.
                // The PID and the embedded start time together exclude old sessions.
                var match = new DirectoryInfo(root).EnumerateDirectories("Match-????-??-??_??-??-??-" + pid)
                    .OrderByDescending(d => d.Name, StringComparer.Ordinal).FirstOrDefault();
                if (match == null) return null;

                int roundNumber = 0;
                FileInfo latest = null;
                string prefix = match.Name + "-R";
                foreach (var file in match.EnumerateFiles(prefix + "*.rec"))
                {
                    string name = Path.GetFileNameWithoutExtension(file.Name);
                    int number;
                    if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
                        int.TryParse(name.Substring(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out number)
                        && number > roundNumber)
                    {
                        latest = file;
                        roundNumber = number;
                    }
                }
                if (latest == null) return null;
                if (latest.FullName != cachedPath || latest.Length != cachedSize || latest.LastWriteTimeUtc != cachedWrite)
                {
                    // A writer may still be finishing this file. Sharing lets
                    // Siege finish or rotate it while we read only the header.
                    using (var stream = latest.Open(FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                        cachedRound = SiegeRound.Read(stream, roundNumber);
                    cachedPath = latest.FullName;
                    cachedSize = latest.Length;
                    cachedWrite = latest.LastWriteTimeUtc;
                }

                if (cachedRound == null || cachedRound.StartMilliseconds < startedAt.ToUnixTimeMilliseconds()) return null;
                long age = now.ToUnixTimeMilliseconds() - cachedRound.EndMilliseconds;
                return age >= 0 && age <= 15 * 60 * 1000 ? cachedRound.Activity : null;
            }
            catch (IOException) { return null; }
            catch (InvalidDataException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }
}
