using System;
using System.ComponentModel;
using System.Diagnostics;

namespace GamePresence
{
    internal static class GameProcess
    {
        internal static bool Find(string name, out int id, out DateTimeOffset start)
        {
            id = 0;
            start = default(DateTimeOffset);
            Process[] games = Process.GetProcessesByName(name);
            if (games.Length == 0) return false;
            try
            {
                int desktop;
                using (var current = Process.GetCurrentProcess()) desktop = current.SessionId;
                foreach (var game in games)
                {
                    try
                    {
                        if (game.SessionId != desktop || game.HasExited) continue;
                        var time = new DateTimeOffset(game.StartTime);
                        if (time <= start) continue;
                        start = time;
                        id = game.Id;
                    }
                    catch (InvalidOperationException) { }
                    catch (Win32Exception) { }
                }
            }
            finally { foreach (var game in games) game.Dispose(); }
            return id != 0;
        }
    }
}
