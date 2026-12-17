using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace GamePresence
{
    internal sealed class DotaSnapshot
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

        private readonly DotaCardOptions options;
        private readonly DotaMoments moments = new DotaMoments();

        internal DotaSnapshot(DotaCardOptions options) { this.options = options; }

        internal void Reset() { moments.Reset(); }

        internal GameActivity Parse(Dictionary<string, object> root)
        {
            if (GsiFields.Number(GsiFields.Section(root, "provider"), "appid") != 570) return null;
            var map = GsiFields.Section(root, "map");
            var player = GsiFields.Section(root, "player");
            var hero = GsiFields.Section(root, "hero");
            var activity = new GameActivity { GameId = "dota2", State = Strings.Get("Running") };
            string phase = GsiFields.Text(map, "game_state");
            string playerActivity = GsiFields.Text(player, "activity");
            string team = (GsiFields.Text(player, "team_name") ?? "").ToLowerInvariant();
            bool watching = playerActivity == "spectating" || team == "spectator"
                || HasTeamPlayers(player) || HasTeamPlayers(hero);
            bool live = phase == "DOTA_GAMERULES_STATE_GAME_IN_PROGRESS";
            bool result = phase == "DOTA_GAMERULES_STATE_POST_GAME";
            string winner = (GsiFields.Text(map, "win_team") ?? "").ToLowerInvariant();
            bool personal = !watching && !options.HideStats;
            bool track = live && personal && playerActivity == "playing" && options.View == DotaView.Moments;
            if (!track) Reset();
            if (phase == "DOTA_GAMERULES_STATE_DISCONNECT" ||
                (result && (watching || playerActivity != "playing" || (team != "radiant" && team != "dire")
                || (winner != "radiant" && winner != "dire"))))
            {
                activity.State = Strings.Get("GameOver");
                return activity;
            }
            if (playerActivity == "menu") { activity.State = Strings.Get("Menu"); return activity; }

            string stage;
            switch (phase)
            {
                case "DOTA_GAMERULES_STATE_HERO_SELECTION": stage = Strings.Get("HeroSelection"); break;
                case "DOTA_GAMERULES_STATE_STRATEGY_TIME": stage = Strings.Get("Strategy"); break;
                case "DOTA_GAMERULES_STATE_TEAM_SHOWCASE": stage = Strings.Get("Showcase"); break;
                case "DOTA_GAMERULES_STATE_PRE_GAME": stage = Strings.Get("PreGame"); break;
                case "DOTA_GAMERULES_STATE_POST_GAME":
                case "DOTA_GAMERULES_STATE_GAME_IN_PROGRESS": stage = null; break;
                default: return activity;
            }

            activity.IsInMatch = !watching && !result;
            var parts = new List<string>();
            int? radiant = GsiFields.Number(map, "radiant_score");
            int? dire = GsiFields.Number(map, "dire_score");
            if (stage != null) parts.Add(stage);
            object paused;
            bool pause = live && map.TryGetValue("paused", out paused) && Equals(paused, true);
            if (watching) activity.Details = Strings.Get("Watching");
            else
            {
                string name;
                string key = GsiFields.Text(hero, "name") ?? "";
                string side = team == "radiant" ? Strings.Get("Radiant") : team == "dire" ? Strings.Get("Dire") : null;
                string portrait = Heroes.TryGetValue(key, out name) ? key.Substring("npc_dota_hero_".Length) : null;
                int? level = GsiFields.Number(hero, "level");
                string character = name != null && level > 0 ? name + Strings.Get("DotaLevel") + level : name;
                string label = result ? Strings.Get(winner == team ? "DotaWin" : "DotaLoss") : null;
                string heroHint = name == null ? null : name + (team == "radiant" ? Strings.Get("RadiantHint") :
                    team == "dire" ? Strings.Get("DireHint") : "");
                string matchHint = null;
                if (personal && stage == null)
                {
                    var stats = new DotaStats(player, team, radiant, dire, GsiFields.Number(map, "clock_time"));
                    if (stats.Complete) parts.Add(stats.Kills + "/" + stats.Deaths + "/" + stats.Assists);
                    string moment = track ? moments.Update(MatchId(map), portrait, stats) : null;
                    if (live && !pause)
                    {
                        if (options.View == DotaView.Stats) label = stats.Metric(options.Metric);
                        else label = moment ?? Performance(stats);
                    }
                    if (options.View != DotaView.Classic)
                    {
                        heroHint = stats.Highlights() ?? heroHint;
                        matchHint = stats.Economy();
                    }
                }

                if (portrait != null && !options.LogoFirst)
                {
                    activity.ArtworkKey = portrait;
                    activity.BadgeKey = BadgeAsset.DotaLogoKey;
                    activity.IconHint = heroHint;
                    activity.BadgeHint = matchHint ?? Join("Dota 2", side);
                }
                else
                {
                    activity.BadgeKey = portrait;
                    activity.BadgeHint = heroHint;
                    activity.IconHint = matchHint;
                }
                string line = Join(character, side);
                if (line != null && label != null && line.Length + label.Length > 37 && name != null && level > 0)
                    line = Join(name + " " + level, side);
                activity.Details = label == null ? line : line == null ? label : line + " • " + label;
            }
            if (stage == null && radiant.HasValue && dire.HasValue)
                parts.Add(string.Format(CultureInfo.InvariantCulture, Strings.Get("DotaScore"), radiant, dire));
            if (stage == null || phase == "DOTA_GAMERULES_STATE_PRE_GAME")
            {
                object seconds;
                if (map.TryGetValue("clock_time", out seconds) && seconds is int)
                {
                    long time = Math.Abs((long)(int)seconds);
                    parts.Add(string.Format(CultureInfo.InvariantCulture, "{0}{1}:{2:00}", (int)seconds < 0 ? "−" : "", time / 60, time % 60));
                }
                if (pause) parts.Add(Strings.Get("Paused"));
            }
            activity.State = parts.Count > 0 ? string.Join(" · ", parts) : Strings.Get(result ? "GameOver" : "InMatch");
            return activity;
        }

        private static string Join(string first, string second)
        {
            return first == null ? second : second == null ? first : first + " · " + second;
        }

        private static string MatchId(Dictionary<string, object> map)
        {
            object value;
            ulong number;
            return map.TryGetValue("matchid", out value) && (value is string || value is long || value is int) &&
                ulong.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.None, CultureInfo.InvariantCulture, out number)
                ? number.ToString(CultureInfo.InvariantCulture) : null;
        }

        private static string Performance(DotaStats stats)
        {
            if (!stats.Consistent || !(stats.Seconds >= 8 * 60)) return null;
            int seconds = stats.Seconds.Value, kills = stats.Kills.Value, deaths = stats.Deaths.Value, assists = stats.Assists.Value;
            int ownScore = stats.Own.Value, enemyScore = stats.Other.Value;
            long involved = (long)kills + assists;

            // Prefer one specific achievement over a generic performance label.
            double participation = (double)involved / Math.Max(1, ownScore);
            int? streak = stats.Streak;
            if (streak >= 5 && streak <= kills) return Strings.Get("Unstoppable");
            if (kills >= 10 && kills >= 2L * deaths && kills >= 0.35 * ownScore) return Strings.Get("KillingMachine");

            // Local GSI exposes last hits. Low creep farm plus frequent assists
            // suggests support play without relying on spectator-only ward stats.
            int? lastHits = stats.LastHits;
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
            if (stats.Denies >= 15) return Strings.Get("DenyMaster");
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
