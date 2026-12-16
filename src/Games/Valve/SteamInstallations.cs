using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GamePresence
{
    internal static class SteamInstallations
    {
        internal static IEnumerable<string> GameFolders(string appId)
        {
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string steam in SteamRoots())
            {
                foreach (string library in Libraries(steam))
                {
                    if (!visited.Add(library)) continue;
                    string apps = Path.Combine(library, "steamapps");
                    string manifest = ReadText(Path.Combine(apps, "appmanifest_" + appId + ".acf"));
                    if (manifest.Length == 0) continue;
                    var id = Regex.Match(manifest, @"""appid""\s+""([^""]+)""", RegexOptions.IgnoreCase);
                    if (id.Success && id.Groups[1].Value != appId) continue;
                    var dir = Regex.Match(manifest, @"""installdir""\s+""([^""]+)""", RegexOptions.IgnoreCase);
                    string name = dir.Groups[1].Value;
                    // Steam stores a single folder name here, relative to steamapps\common.
                    if (name.Length == 0 || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                        name.TrimEnd('.', ' ') != name) continue;
                    string root = Path.Combine(apps, "common", name);
                    if (Directory.Exists(root)) yield return root;
                }
            }
        }

        internal static IEnumerable<string> SteamRoots()
        {
            var paths = new[] {
                RegistryPath(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath"),
                RegistryPath(@"HKEY_LOCAL_MACHINE\Software\WOW6432Node\Valve\Steam", "InstallPath"),
                RegistryPath(@"HKEY_LOCAL_MACHINE\Software\Valve\Steam", "InstallPath"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam")
            };
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in paths)
            {
                if (!Directory.Exists(path) || !Path.IsPathRooted(path)) continue;
                string root = Path.GetFullPath(path);
                if (seen.Add(root)) yield return root;
            }
        }

        private static string RegistryPath(string registryKey, string name)
        {
            try { return Registry.GetValue(registryKey, name, null) as string; }
            catch (SecurityException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (IOException) { return null; }
        }

        private static IEnumerable<string> Libraries(string steam)
        {
            yield return steam;
            foreach (string folder in new[] { "steamapps", "config" })
            {
                string vdf = ReadText(Path.Combine(steam, folder, "libraryfolders.vdf"));
                // Older clients used a numeric key. Ignore the numeric app-size entries
                // in modern VDF files by matching only absolute library paths.
                foreach (Match item in Regex.Matches(vdf, @"(?im)^\s*//[^\r\n]*|""(?:path|\d+)""\s+""([a-z]:[\\/][^""]*)"""))
                {
                    string path = item.Groups[1].Value.Replace(@"\\", @"\");
                    if (Directory.Exists(path)) yield return Path.GetFullPath(path);
                }
            }
        }

        private static string ReadText(string path)
        {
            // An unavailable library should not hide installations on other drives.
            if (!File.Exists(path)) return "";
            try { return File.ReadAllText(path); }
            catch (IOException) { return ""; }
            catch (UnauthorizedAccessException) { return ""; }
        }
    }
}
