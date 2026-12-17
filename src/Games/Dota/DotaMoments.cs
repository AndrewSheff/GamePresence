using System;
using System.Collections.Generic;
using System.Globalization;

namespace GamePresence
{
    // One instance per GSI source. Keep only counters, never the packet or player IDs.
    internal sealed class DotaMoments
    {
        private struct Sample
        {
            internal int Time, Kills, Assists, Deaths, Own, Other;
        }

        private readonly List<Sample> history = new List<Sample>();
        private string match, hero, team;
        private int deficit, priority;
        private long expires;
        private string caption;

        internal void Reset()
        {
            history.Clear();
            match = hero = team = caption = null;
            deficit = priority = 0;
        }

        private void Show(int time, int rank, string key, int count = 0)
        {
            if (rank < priority) return;
            priority = rank;
            caption = string.Format(CultureInfo.InvariantCulture, Strings.Get(key), count);
            expires = (long)time + 20;
        }

        // Observe only confirmed changes. A player joining at 12/1/9 has not just scored 12 kills.
        internal string Update(string id, string character, DotaStats stats)
        {
            if (!stats.Consistent || !stats.Seconds.HasValue || character == null)
            {
                Reset();
                return null;
            }
            var now = new Sample
            {
                Time = stats.Seconds.Value, Kills = stats.Kills.Value, Assists = stats.Assists.Value,
                Deaths = stats.Deaths.Value, Own = stats.Own.Value, Other = stats.Other.Value
            };
            if (history.Count != 0)
            {
                var last = history[history.Count - 1];
                if (id != match || character != hero || team != stats.Team || now.Time < last.Time ||
                    (long)now.Time - last.Time > 12 || now.Kills < last.Kills || now.Assists < last.Assists ||
                    now.Deaths < last.Deaths || now.Own < last.Own || now.Other < last.Other)
                    Reset();
            }
            int behind = now.Other - now.Own;
            if (history.Count == 0)
            {
                match = id;
                hero = character;
                team = stats.Team;
            }
            else
            {
                if (now.Time >= expires) { caption = null; priority = 0; }
                var last = history[history.Count - 1];
                history.RemoveAll(s => now.Time - s.Time > 25);

                // Count gains over observed intervals, never infer an official multikill award.
                int kills = 0, assists = 0;
                foreach (var sample in history)
                {
                    if (now.Time - sample.Time <= 15) kills = Math.Max(kills, now.Kills - sample.Kills);
                    assists = Math.Max(assists, now.Assists - sample.Assists);
                }
                if (deficit >= 5 && behind <= 0)
                {
                    Show(now.Time, 1, "DotaComeback");
                    deficit = 0;
                }
                if (now.Assists > last.Assists && assists >= 3)
                    Show(now.Time, 2, "DotaComboAssist", assists);
                if (now.Kills > last.Kills && kills >= 2)
                    Show(now.Time, 3, "DotaComboKill", kills);
                if (last.Own == 0 && last.Other == 0 && now.Own == 1 && now.Other == 0 && now.Kills == 1)
                    Show(now.Time, 3, "DotaOpener");
            }
            deficit = Math.Max(deficit, behind);
            // Keep the first and last samples within a second even on very fast feeds.
            if (history.Count >= 2 && history[history.Count - 2].Time == now.Time)
                history[history.Count - 1] = now;
            else history.Add(now);
            return caption;
        }
    }
}
