using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace GamePresence
{
    internal static class DotaSnapshot
    {
        // Valve's English hero list, embedded so resolving names works offline.
        private static readonly Dictionary<string, string> Heroes = LoadHeroes();

        private static Dictionary<string, string> LoadHeroes()
        {
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            using (var reader = new StreamReader(typeof(DotaSnapshot).Assembly.GetManifestResourceStream("GamePresence.dota-heroes.txt")))
            {
                string row;
                while ((row = reader.ReadLine()) != null)
                {
                    int end = row.IndexOf('=');
                    names.Add(row.Substring(0, end), row.Substring(end + 1));
                }
            }
            return names;
        }

        internal static GameActivity Parse(Dictionary<string, object> root)
        {
            if (GsiFields.Number(GsiFields.Section(root, "provider"), "appid") != 570) return null;
            var map = GsiFields.Section(root, "map");
            var player = GsiFields.Section(root, "player");
            var hero = GsiFields.Section(root, "hero");
            var activity = new GameActivity { GameId = "dota2", State = Strings.Get("Running") };
            string phase = GsiFields.Text(map, "game_state");
            string playerActivity = GsiFields.Text(player, "activity");
            if (phase == "DOTA_GAMERULES_STATE_POST_GAME" || phase == "DOTA_GAMERULES_STATE_DISCONNECT")
            {
                activity.State = Strings.Get("GameOver");
                return activity;
            }
            if (playerActivity == "menu") { activity.State = Strings.Get("Menu"); return activity; }

            string team = (GsiFields.Text(player, "team_name") ?? "").ToLowerInvariant();
            bool watching = playerActivity == "spectating" || team == "spectator"
                || HasTeamPlayers(player) || HasTeamPlayers(hero);
            string stage;
            switch (phase)
            {
                case "DOTA_GAMERULES_STATE_HERO_SELECTION": stage = Strings.Get("HeroSelection"); break;
                case "DOTA_GAMERULES_STATE_STRATEGY_TIME": stage = Strings.Get("Strategy"); break;
                case "DOTA_GAMERULES_STATE_TEAM_SHOWCASE": stage = Strings.Get("Showcase"); break;
                case "DOTA_GAMERULES_STATE_PRE_GAME": stage = Strings.Get("PreGame"); break;
                case "DOTA_GAMERULES_STATE_GAME_IN_PROGRESS": stage = null; break;
                default: return activity;
            }

            activity.IsInMatch = !watching;
            var parts = new List<string>();
            int? radiant = GsiFields.Number(map, "radiant_score");
            int? dire = GsiFields.Number(map, "dire_score");
            if (stage != null) parts.Add(stage);
            if (watching) activity.Details = Strings.Get("Watching");
            else
            {
                string name;
                string key = GsiFields.Text(hero, "name") ?? "";
                if (Heroes.TryGetValue(key, out name))
                {
                    int? level = GsiFields.Number(hero, "level");
                    activity.Details = level > 0 ? name + Strings.Get("DotaLevel") + level : name;
                    // Only keys from the bundled Valve roster can reference an icon.
                    activity.BadgeKey = key.Substring("npc_dota_hero_".Length);
                    activity.BadgeHint = team == "radiant" ? name + Strings.Get("RadiantHint") :
                        team == "dire" ? name + Strings.Get("DireHint") : name;
                }
                string side = team == "radiant" ? Strings.Get("Radiant") : team == "dire" ? Strings.Get("Dire") : null;
                if (side != null)
                    activity.Details = activity.Details == null ? side : activity.Details + " · " + side;
                if (stage == null)
                {
                    int? kills = GsiFields.Number(player, "kills");
                    int? deaths = GsiFields.Number(player, "deaths");
                    int? assists = GsiFields.Number(player, "assists");
                    if (kills.HasValue && deaths.HasValue && assists.HasValue)
                    {
                        parts.Add(string.Format(CultureInfo.InvariantCulture, "{0}/{1}/{2}", kills, deaths, assists));
                        string label = Performance(player, team, radiant, dire, GsiFields.Number(map, "clock_time"),
                            kills.Value, deaths.Value, assists.Value);
                        if (label != null)
                            activity.Details = activity.Details == null ? label : activity.Details + " • " + label;
                    }
                }
            }
            if (stage == null)
            {
                if (radiant.HasValue && dire.HasValue)
                    parts.Add(string.Format(CultureInfo.InvariantCulture, Strings.Get("DotaScore"), radiant, dire));
            }
            if (stage == null || phase == "DOTA_GAMERULES_STATE_PRE_GAME")
            {
                object seconds;
                if (map.TryGetValue("clock_time", out seconds) && seconds is int)
                {
                    long time = Math.Abs((long)(int)seconds);
                    parts.Add(string.Format(CultureInfo.InvariantCulture, "{0}{1}:{2:00}", (int)seconds < 0 ? "−" : "", time / 60, time % 60));
                }
                object paused;
                if (map.TryGetValue("paused", out paused) && Equals(paused, true)) parts.Add(Strings.Get("Paused"));
            }
            activity.State = parts.Count > 0 ? string.Join(" · ", parts) : Strings.Get("InMatch");
            return activity;
        }

        private static string Performance(Dictionary<string, object> player, string team, int? radiant, int? dire,
            int? seconds, int kills, int deaths, int assists)
        {
            if (!seconds.HasValue || seconds.Value < 8 * 60 || !radiant.HasValue || !dire.HasValue) return null;
            if (team != "radiant" && team != "dire") return null;
            int ownScore = team == "radiant" ? radiant.Value : dire.Value;
            int enemyScore = team == "radiant" ? dire.Value : radiant.Value;
            long involved = (long)kills + assists;
            if (involved > ownScore || deaths > enemyScore) return null;

            // Prefer one specific achievement over a generic performance label.
            double participation = (double)involved / Math.Max(1, ownScore);
            int? streak = GsiFields.Number(player, "kill_streak");
            if (streak >= 5 && streak <= kills) return Strings.Get("Unstoppable");
            if (kills >= 10 && kills >= 2L * deaths && kills >= 0.35 * ownScore) return Strings.Get("KillingMachine");

            // Local GSI exposes last hits. Low creep farm plus frequent assists
            // suggests support play without relying on spectator-only ward stats.
            int? lastHits = GsiFields.Number(player, "last_hits");
            bool helping = assists >= 8 && assists >= 2L * kills && assists >= 2L * deaths && participation >= 0.55;
            if (helping)
            {
                if (lastHits * 60L <= 2.5 * seconds) return Strings.Get("DreamSupport");
                if (assists >= 10) return Strings.Get("AssistMaster");
            }
            if (deaths == 0 && seconds >= 15 * 60 && involved >= 8) return Strings.Get("Elusive");
            if (deaths >= 5 && deaths >= 0.30 * enemyScore && involved < deaths && participation < 0.40)
                return Strings.Get("Feeding");
            if (involved >= 10 && participation >= 0.80) return Strings.Get("TeamFighter");
            if (GsiFields.Number(player, "denies") >= 15) return Strings.Get("DenyMaster");
            if (seconds >= 12 * 60 && lastHits * 60L >= 8L * seconds)
                return Strings.Get("FarmKing");

            bool highImpact = participation >= 0.60 || (participation >= 0.50 && kills >= 0.35 * ownScore);
            if (involved >= 6 && involved >= 3L * deaths && highImpact) return Strings.Get("Carrying");
            return null;
        }

        private static bool HasTeamPlayers(Dictionary<string, object> section)
        {
            return GsiFields.Section(section, "team2") != null || GsiFields.Section(section, "team3") != null;
        }
    }
}
