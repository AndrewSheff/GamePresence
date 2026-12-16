using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GamePresence
{
    internal static class DotaOptions
    {
        internal const string Flag = "-gamestateintegration";
        private const string SteamKey = @"HKEY_CURRENT_USER\Software\Valve\Steam";
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        internal static bool HasFlag(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return false;
            foreach (Match word in Regex.Matches(command, @"(?:[^\s""]+|""[^""]*"")+"))
            {
                if (word.Value.Trim('"').Equals(Flag, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        internal static bool? RunningWithFlag(int pid)
        {
            // Windows exposes the launch command as process metadata. Keep only
            // the answer for this process, never the command line itself.
            try
            {
                string query = "SELECT CommandLine FROM Win32_Process WHERE ProcessId=" + pid.ToString(CultureInfo.InvariantCulture);
                using (var search = new ManagementObjectSearcher(query))
                {
                    search.Options.Timeout = TimeSpan.FromSeconds(2);
                    using (var rows = search.Get())
                    {
                        foreach (ManagementObject row in rows)
                        using (row)
                        {
                            var command = row["CommandLine"] as string;
                            if (!string.IsNullOrWhiteSpace(command)) return HasFlag(command);
                        }
                    }
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (ManagementException) { }
            catch (COMException) { }
            catch (InvalidOperationException) { }
            return null;
        }

        internal static string ProfilePath()
        {
            string steam = SteamInstallations.SteamRoots().FirstOrDefault();
            if (steam == null) return null;
            object active = Registry.GetValue(SteamKey + @"\ActiveProcess", "ActiveUser", null);
            uint account = active is int ? unchecked((uint)(int)active) : 0;
            if (account == 0)
            {
                string login = Registry.GetValue(SteamKey, "AutoLoginUser", null) as string;
                string users = Path.Combine(steam, "config", "loginusers.vdf");
                if (!File.Exists(users)) return null;
                account = AccountFromLogin(File.ReadAllText(users), login);
            }
            if (account == 0) return null;
            string path = Path.Combine(steam, "userdata", account.ToString(CultureInfo.InvariantCulture), "config", "localconfig.vdf");
            return File.Exists(path) ? path : null;
        }

        internal static uint AccountFromLogin(string text, string login)
        {
            var users = SteamVdf.Parse(text).Group("users").Children;
            uint selected = 0;
            foreach (var user in users)
            {
                if (user.Children == null) continue;
                var account = user.Child("AccountName");
                var recent = user.Child("MostRecent");
                bool matches = string.IsNullOrWhiteSpace(login)
                    ? users.Count == 1 || (recent != null && recent.Value == "1")
                    : account != null && string.Equals(account.Value, login, StringComparison.OrdinalIgnoreCase);
                if (!matches) continue;
                ulong steamId;
                const ulong baseId = 76561197960265728UL;
                if (selected != 0 || !ulong.TryParse(user.Name, out steamId) || steamId <= baseId || steamId > baseId + uint.MaxValue)
                    return 0;
                selected = (uint)(steamId - baseId);
            }
            return selected;
        }

        internal static bool Configured(string path)
        {
            string text = Read(path);
            return Enable(text) == text;
        }

        private static string Read(string path)
        {
            var file = new FileInfo(path);
            if ((file.Attributes & FileAttributes.ReparsePoint) != 0 || file.Length > 32 * 1024 * 1024)
                throw new InvalidDataException();
            // Decode the BOM as a character so the original bytes survive re-encoding.
            return Utf8.GetString(File.ReadAllBytes(path));
        }

        internal static string Enable(string text)
        {
            var apps = SteamVdf.Parse(text).Group("UserLocalConfigStore").Group("Software")
                .Group("Valve").Group("Steam").Group("apps");
            var dota = apps.Child("570");
            if (dota != null)
            {
                var options = dota.Child("LaunchOptions");
                if (options != null)
                {
                    if (options.Value == null) throw new InvalidDataException();
                    if (HasFlag(options.Value.Replace("\\\"", "\""))) return text;
                    string separator = options.Value.Length == 0 || char.IsWhiteSpace(options.Value.Last()) ? "" : " ";
                    return text.Insert(options.End, separator + Flag);
                }
            }
            var parent = dota ?? apps;
            string newline = text.Contains("\r\n") ? "\r\n" : "\n";
            int lineStart = text.LastIndexOf('\n', parent.End) + 1;
            string indent = text.Substring(lineStart, parent.End - lineStart);
            bool ownLine = string.IsNullOrWhiteSpace(indent);
            if (!ownLine) indent = "";
            string child = indent + "\t";
            string setting = "\"LaunchOptions\"\t\t\"" + Flag + "\"";
            if (dota == null)
                setting = "\"570\"" + newline + child + "{" + newline + child + "\t" + setting + newline + child + "}";
            return text.Insert(ownLine ? lineStart : parent.End, (ownLine ? "" : newline) + child + setting + newline);
        }

        internal static bool Save(string path, Func<bool> steamRunning)
        {
            if (steamRunning()) throw new IOException();
            string original = Read(path);
            string updated = Enable(original);
            if (updated == original) return false;
            if (Enable(updated) != updated) throw new InvalidDataException();
            string suffix = ".gamepresence-" + Guid.NewGuid().ToString("N");
            string temp = path + suffix + ".tmp";
            try
            {
                File.WriteAllText(temp, updated, Utf8);
                if (steamRunning() || Read(path) != original) throw new IOException();
                File.Replace(temp, path, path + suffix + ".bak");
                return true;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
