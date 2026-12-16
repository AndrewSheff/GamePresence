using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace GamePresence
{
    internal static class DemoCards
    {
        internal static GameActivity[] Create()
        {
            return new[]
            {
                DotaSnapshot.Parse(Read("dota-in-match")),
                CounterStrikeSnapshot.Parse(Read("cs2-local-player"), "cs2"),
                new GameActivity
                {
                    GameId = "r6siege",
                    Details = "Vigil · " + Strings.Get("Ranked") + " · " + Strings.Get("Bomb"),
                    State = "2–0 · " + Strings.Get("AfterRound") + "2"
                }
            };
        }

        private static Dictionary<string, object> Read(string fixture)
        {
            using (var stream = typeof(DemoCards).Assembly.GetManifestResourceStream("GamePresence.demo." + fixture + ".json"))
            using (var reader = new StreamReader(stream))
                return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(reader.ReadToEnd());
        }
    }
}
