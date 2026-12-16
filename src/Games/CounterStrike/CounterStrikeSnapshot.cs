using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace GamePresence
{
    internal sealed class CounterStrikeSnapshot
    {
        // One instance per live GSI route. Keep only confirmed local fields, never a player payload.
        private sealed class LocalPlayer
        {
            internal string Id, Map, Mode, Team, Stats, Label;
            internal int? Round;
            internal long? Completed;
        }

        private LocalPlayer local;
        private readonly string gameId;

        internal CounterStrikeSnapshot(string gameId) { this.gameId = gameId; }

        internal void Reset() { local = null; }

        internal static GameActivity Parse(Dictionary<string, object> root, string gameId)
        {
            return new CounterStrikeSnapshot(gameId).Update(root);
        }

        internal GameActivity Update(Dictionary<string, object> root)
        {
            var provider = GsiFields.Section(root, "provider");
            if (GsiFields.Number(provider, "appid") != 730) return null;
            var map = GsiFields.Section(root, "map");
            var player = GsiFields.Section(root, "player");
            string phase = GsiFields.Text(map, "phase");
            var activity = new GameActivity { GameId = gameId, State = Strings.Get("Running") };
            if (phase != "live" || GsiFields.Text(player, "activity") == "menu") Reset();
            if (phase == "gameover") { activity.State = Strings.Get("GameOver"); return activity; }
            if (GsiFields.Text(player, "activity") == "menu") { activity.State = Strings.Get("Menu"); return activity; }
            if (phase != "live" && phase != "warmup" && phase != "intermission") return activity;

            string name = GsiFields.Text(map, "name");
            if (string.IsNullOrWhiteSpace(name)) { Reset(); return activity; }
            name = name.Substring(Math.Max(name.LastIndexOf('/'), name.LastIndexOf('\\')) + 1);
            if (name.EndsWith(".bsp", StringComparison.OrdinalIgnoreCase) || name.EndsWith(".vpk", StringComparison.OrdinalIgnoreCase))
                name = name.Substring(0, name.Length - 4);
            string mapKey = name.ToLowerInvariant();
            bool known = BadgeAsset.Find(gameId, mapKey) != null;
            if (known || mapKey.StartsWith("de_", StringComparison.Ordinal) || mapKey.StartsWith("cs_", StringComparison.Ordinal))
                name = name.Substring(name.IndexOf('_') + 1);
            if (string.IsNullOrWhiteSpace(name) || name.Length > 48 || name.Any(char.IsControl)) { Reset(); return activity; }
            if (known)
            {
                name = MapName(mapKey, name);
                activity.BadgeKey = mapKey;
                activity.BadgeHint = name;
            }
            else name = char.ToUpperInvariant(name[0]) + name.Substring(1).Replace('_', ' ');
            string mode = Mode(GsiFields.Text(map, "mode"));
            activity.IconHint = mode;
            activity.Details = name;
            activity.IsInMatch = phase == "live" || phase == "intermission";
            var parts = new List<string>();
            if (phase == "warmup") parts.Add(Strings.Get("Warmup"));
            if (phase == "intermission") parts.Add(Strings.Get("HalfTime"));
            var ct = GsiFields.Number(GsiFields.Section(map, "team_ct"), "score");
            var t = GsiFields.Number(GsiFields.Section(map, "team_t"), "score");
            if (ct.HasValue && t.HasValue) parts.Add(string.Format(CultureInfo.InvariantCulture, "CT {0}–{1} T", ct, t));

            if (phase == "live")
                UpdateLocal(root, map, player, GsiFields.Text(provider, "steamid"), (long?)ct + t);
            if (local != null)
            {
                if (local.Team != null) activity.Details += Strings.Get("Side") + local.Team;
                if (local.Label != null) activity.Details += " • " + local.Label;
                if (local.Stats != null) parts.Insert(0, local.Stats);
            }
            if (activity.Details == name && mode != null) activity.Details += " · " + mode;
            if (phase == "live" && GsiFields.Text(GsiFields.Section(root, "round"), "phase") == "freezetime")
                parts.Add(Strings.Get("BuyPhase"));
            activity.State = parts.Count == 0 ? Strings.Get("InMatch") : string.Join(" · ", parts);
            return activity;
        }

        private void UpdateLocal(Dictionary<string, object> root, Dictionary<string, object> map,
            Dictionary<string, object> player, string id, long? completed)
        {
            ulong steamId;
            if (!ulong.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out steamId) || steamId == 0)
            {
                Reset();
                return;
            }
            string name = GsiFields.Text(map, "name");
            string mode = GsiFields.Text(map, "mode");
            int? round = GsiFields.Number(map, "round");
            // A side swap can decrease the CT score. Only the sum must be monotonic.
            if (local != null && (local.Id != id || local.Map != name || local.Mode != mode ||
                round < local.Round || completed < local.Completed)) Reset();

            bool watching = GsiFields.Text(player, "activity") == "spectating" || GsiFields.Text(player, "steamid") != id;
            if (local == null)
            {
                if (watching) return;
                local = new LocalPlayer { Id = id, Map = name, Mode = mode };
            }
            local.Round = round ?? local.Round;
            local.Completed = completed ?? local.Completed;
            if (watching)
            {
                // The camera target owns "player". Only an explicitly keyed row can update us.
                player = GsiFields.Section(GsiFields.Section(root, "allplayers"), id);
                string rowId = GsiFields.Text(player, "steamid");
                if (player == null || (rowId != null && rowId != id)) return;
            }

            string team = GsiFields.Text(player, "team");
            if (team == "CT" || team == "T") local.Team = team;
            var stats = GsiFields.Section(player, "match_stats");
            int? kills = GsiFields.Number(stats, "kills");
            int? deaths = GsiFields.Number(stats, "deaths");
            int? assists = GsiFields.Number(stats, "assists");
            if (!kills.HasValue || !deaths.HasValue || !assists.HasValue) return;

            string line = string.Format(CultureInfo.InvariantCulture, "{0}/{1}/{2}", kills, deaths, assists);
            if (line != local.Stats) local.Stats = line;
            else if (watching) return;
            local.Label = completed.HasValue ? Performance(root, player, id, mode, completed.Value,
                kills.Value, deaths.Value, assists.Value) : null;
        }

        private static string Performance(Dictionary<string, object> root, Dictionary<string, object> player,
            string id, string mode, long rounds, int kills, int deaths, int assists)
        {
            if (rounds < 5) return null;
            bool wingman = mode == "scrimcomp2v2" || mode == "wingman";
            if (!wingman && mode != "competitive" && mode != "premier" && mode != "casual") return null;

            // Regular player GSI usually contains only the local player's stats.
            // Round scores give the number of finished rounds, not team kills.
            double impact = kills + 0.5 * assists;
            var position = mode == "casual" ? Position.Unknown : TeamPosition(root, player, id, wingman ? 2 : 5);
            if (position == Position.Unknown)
            {
                if (impact >= rounds && impact >= 1.5 * deaths) return Strings.Get("Carrying");
                if (impact <= 0.4 * rounds && deaths >= 0.75 * rounds && impact <= 0.5 * deaths) return Strings.Get("Feeding");
            }
            else
            {
                if (position == Position.First && impact >= 0.75 * rounds && impact >= deaths) return Strings.Get("Carrying");
                if (position == Position.Last && impact <= 0.5 * rounds && deaths >= 0.75 * rounds) return Strings.Get("Feeding");
            }
            return null;
        }

        private enum Position { Unknown, First, Middle, Last }

        private static Position TeamPosition(Dictionary<string, object> root, Dictionary<string, object> local,
            string id, int expectedPlayers)
        {
            var players = GsiFields.Section(root, "allplayers");
            if (players == null) return Position.Unknown;
            string team = GsiFields.Text(local, "team");
            if (team != "T" && team != "CT") return Position.Unknown;
            var me = GsiFields.Section(players, id);
            int? score = GsiFields.Number(GsiFields.Section(local, "match_stats"), "score");
            if (!score.HasValue || GsiFields.Text(me, "team") != team ||
                GsiFields.Number(GsiFields.Section(me, "match_stats"), "score") != score) return Position.Unknown;

            int above = 0, below = 0, teammates = 0;
            foreach (var entry in players)
            {
                var other = entry.Value as Dictionary<string, object>;
                if (entry.Key == id || GsiFields.Text(other, "team") != team) continue;
                int? points = GsiFields.Number(GsiFields.Section(other, "match_stats"), "score");
                if (!points.HasValue) return Position.Unknown;
                teammates++;
                if (points > score) above++;
                if (points < score) below++;
            }
            if (teammates != expectedPlayers - 1) return Position.Unknown;
            if (below == teammates) return Position.First;
            if (above == teammates) return Position.Last;
            return Position.Middle;
        }

        private static string MapName(string key, string name)
        {
            switch (key)
            {
                case "de_dust2": return "Dust II";
                case "de_cbble": case "gd_cbble": return "Cobblestone";
                case "de_eldorado": return "El Dorado";
                case "de_stmarc": return "St. Marc";
                case "de_shortdust": return "Short Dust";
                case "de_shortnuke": return "Short Nuke";
                case "dz_junglety": return "Jungle";
                case "rush_001": return "Complex";
                default: return CultureInfo.InvariantCulture.TextInfo.ToTitleCase(name.ToLowerInvariant().Replace('_', ' '));
            }
        }

        private static string Mode(string mode)
        {
            switch (mode)
            {
                case "competitive": return Strings.Get("Competitive");
                case "casual": return Strings.Get("Casual");
                case "scrimcomp2v2": case "wingman": return Strings.Get("Wingman");
                case "deathmatch": return Strings.Get("Deathmatch");
                case "gungameprogressive": return Strings.Get("ArmsRace");
                case "gungametrbomb": return Strings.Get("Demolition");
                case "premier": return Strings.Get("Premier");
                case "training": return Strings.Get("Training");
                case "custom": return Strings.Get("Custom");
                default: return null;
            }
        }
    }
}
