using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace GamePresence
{
    internal static partial class DemoCards
    {
        internal static GameActivity[] Create()
        {
            return CreateFor(CyberpunkMode.Events, CardFeatures.All);
        }

        internal static GameActivity[] CreateFor(CyberpunkMode mode, CardFeatures features,
            FarmMetric farmMetric = FarmMetric.Perfection, bool playful = true, DotaCardOptions dota = default(DotaCardOptions))
        {
            return new[]
            {
                Dota(dota, DotaScene.Match),
                CounterStrikeSnapshot.Parse(Read("cs2-local-player"), "cs2"),
                new GameActivity
                {
                    GameId = "r6siege",
                    Details = "Vigil · " + Strings.Get("Ranked") + " · " + Strings.Get("Bomb"),
                    State = "2–0 · " + Strings.Get("AfterRound") + "2"
                },
                Cyberpunk(mode, features),
                StardewCard.Example(farmMetric, playful)
            };
        }

        // Exercise the production comparison and formatting with invented saves.
        internal enum Scene { Fresh, Route, Level, Cred, Gig, Gigs, Legend, Hours, Hard, Unknown, Reload, Stale }

        internal static GameActivity Cyberpunk(CyberpunkMode mode, CardFeatures features,
            Scene scene = Scene.Legend, string build = "24")
        {
            var now = DateTimeOffset.UtcNow;
            var session = new CyberpunkSession();
            int[] stats = { 9, 11, 8, 8, 11 };
            if (build != "v")
                for (int i = 0; i < build.Length; ++i) stats[build[i] - '0'] = 20 - i;
            int level = Math.Max(1, stats.Sum() - 21);
            var previous = new CyberpunkSave { SavedAt = now.AddMinutes(-5), Run = "demo", Level = level - 1,
                Cred = 45, PlaySeconds = 67 * 3600, Gigs = new HashSet<string>(), District = "CpPlace10962" };
            var save = new CyberpunkSave { SavedAt = now, Run = "demo", Level = level, Cred = 47, PlaySeconds = 68 * 3600,
                Gigs = new HashSet<string>(), District = "CpPlace10962", Stats = stats, Origin = "CpStreetKid", Difficulty = "CpHard" };
            var first = new CyberpunkSave { SavedAt = now.AddMinutes(-30), Run = "demo", Level = level - 2,
                Cred = 44, PlaySeconds = 66 * 3600, Gigs = new HashSet<string>() };
            if (scene != Scene.Level) previous.Level = level;
            if (scene != Scene.Cred) previous.Cred = 47;
            switch (scene)
            {
                case Scene.Route: previous.District = "CpPlace10947"; save.District = "CpPlace10945"; break;
                case Scene.Gig: save.Gigs.Add("one"); break;
                case Scene.Gigs: save.Gigs.UnionWith(new[] { "one", "two", "three" }); break;
                case Scene.Legend: save.Cred = 50; break;
                case Scene.Hours: save.PlaySeconds = 100 * 3600; break;
                case Scene.Hard: save.Difficulty = "CpVeryHard"; break;
                case Scene.Unknown: save.District = null; break;
                case Scene.Reload: save.District = null; save.PlaySeconds = 52 * 3600; save.Cred = 39; break;
            }
            session.Accept(first);
            session.Accept(previous);
            session.Accept(save);
            return session.Card(now.AddMinutes(-46), scene == Scene.Stale ? now.AddMinutes(16) : now, mode, features);
        }

        private static Dictionary<string, object> Read(string fixture)
        {
            using (var stream = typeof(DemoCards).Assembly.GetManifestResourceStream("GamePresence.demo." + fixture + ".json"))
            using (var reader = new StreamReader(stream))
                return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reader.ReadToEnd());
        }
    }
}
