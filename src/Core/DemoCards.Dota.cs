namespace GamePresence
{
    internal static partial class DemoCards
    {
        internal enum DotaScene { Match, Opener, Triple, Setup, Comeback, Support, Streak, Farm, Pause, Victory, Defeat, Spectate }

        // Send invented frames through the same adapter as a real match. No demo reaches the live tracker.
        internal static GameActivity Dota(DotaCardOptions options, DotaScene scene)
        {
            var feed = new DotaSnapshot(options);
            var root = Read("dota-in-match");
            var player = GsiFields.Section(root, "player");
            var map = GsiFields.Section(root, "map");
            var hero = GsiFields.Section(root, "hero");
            player["last_hits"] = 158;
            player["denies"] = 11;
            player["gpm"] = 543;
            player["xpm"] = 631;
            player["kill_streak"] = 3;
            switch (scene)
            {
                case DotaScene.Opener:
                    hero["name"] = "npc_dota_hero_pudge";
                    hero["level"] = 1;
                    map["radiant_score"] = map["dire_score"] = 0;
                    map["clock_time"] = 9;
                    player.Clear();
                    player["activity"] = "playing";
                    player["team_name"] = "radiant";
                    player["kills"] = player["deaths"] = player["assists"] = 0;
                    feed.Parse(root);
                    player["kills"] = map["radiant_score"] = 1;
                    map["clock_time"] = 11;
                    break;
                case DotaScene.Triple:
                    hero["name"] = "npc_dota_hero_juggernaut";
                    feed.Parse(root);
                    map["clock_time"] = 1487;
                    map["radiant_score"] = 27;
                    player["kills"] = 10;
                    player["kill_streak"] = 6;
                    break;
                case DotaScene.Setup:
                case DotaScene.Support:
                    hero["name"] = scene == DotaScene.Setup ? "npc_dota_hero_crystal_maiden" : "npc_dota_hero_dazzle";
                    player["team_name"] = "dire";
                    player["kills"] = 1;
                    player["kill_streak"] = 0;
                    player["assists"] = 11;
                    player["last_hits"] = 32;
                    player["gpm"] = 321;
                    player["xpm"] = 426;
                    map["radiant_score"] = 15;
                    map["dire_score"] = 20;
                    if (scene == DotaScene.Setup) feed.Parse(root);
                    map["dire_score"] = 24;
                    map["clock_time"] = 1488;
                    player["assists"] = 15;
                    break;
                case DotaScene.Comeback:
                    hero["name"] = "npc_dota_hero_earthshaker";
                    map["dire_score"] = 29;
                    feed.Parse(root);
                    map["clock_time"] = 1489;
                    map["radiant_score"] = 29;
                    player["assists"] = 11;
                    break;
                case DotaScene.Streak:
                    hero["name"] = "npc_dota_hero_invoker";
                    player["kill_streak"] = 7;
                    break;
                case DotaScene.Farm:
                    hero["name"] = "npc_dota_hero_antimage";
                    player["last_hits"] = 236;
                    player["gpm"] = 722;
                    player["xpm"] = 698;
                    break;
                case DotaScene.Pause:
                    map["paused"] = true;
                    break;
                case DotaScene.Victory:
                case DotaScene.Defeat:
                    hero["name"] = "npc_dota_hero_phantom_assassin";
                    map["game_state"] = "DOTA_GAMERULES_STATE_POST_GAME";
                    map["win_team"] = scene == DotaScene.Victory ? "radiant" : "dire";
                    break;
                case DotaScene.Spectate:
                    player["activity"] = "spectating";
                    break;
            }
            return feed.Parse(root);
        }
    }
}
