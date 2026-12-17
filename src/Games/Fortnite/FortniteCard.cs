using System.Globalization;

namespace GamePresence
{
    internal static class FortniteText
    {
        internal static string Text(string key, params object[] values)
        {
            return string.Format(CultureInfo.InvariantCulture, Strings.Get("Fn" + key), values);
        }

        internal static string Quantity(string key, int value)
        {
            if (!Strings.IsRussian) return Text(key + (value == 1 ? "0" : "2"), value);
            int n = value % 100;
            int form = n >= 11 && n <= 14 ? 2 : n % 10 == 1 ? 0 : n % 10 >= 2 && n % 10 <= 4 ? 1 : 2;
            return Text(key + form, value);
        }

        internal static void Live(GameActivity card, bool playful, string team, string phase, int remaining)
        {
            card.Details = Text("Build") + " · " + Text(team);
            card.State = remaining > 0 ? Text("Left", remaining) :
                Text(playful && phase == "Bus" ? "Landing" : phase);
            if (playful && team == "Solo" && remaining == 2) card.State = Text("Duel") + " · " + Text("Left", remaining);
            card.IconHint = Text(phase);
            card.ArtworkKey = phase == "Warmup" || phase == "Bus" ? "Drop" : "Storm";
        }

        internal static void Result(GameActivity card, bool playful, string team, FortniteReplay score)
        {
            string title = score.Position == 1 ? "Win" : playful && score.Position == 2 ? "Almost" :
                playful && score.Position <= 10 ? "Top" : "LastMatch";
            card.Details = Text(title) + " · #" + score.Position;
            card.State = score.Kills.HasValue ? Quantity("Kills", score.Kills.Value) +
                " · " + Text("Assists", score.Assists) : Text("Build") + " · " + Text(team);
            card.ArtworkKey = score.Position == 1 ? "Crown" : "Sunset";
            card.IconHint = Text("LastMatch") + " · " + Text(team) + " · #" + score.Position;
        }

        internal static void Session(GameActivity card, bool playful, int games, int wins, int streak, int top, int best, int? kills)
        {
            string record = playful && streak >= 2 ? Text("Run", streak) : Quantity("Wins", wins);
            card.Details = Text("Session") + " · " + (playful ? record : Quantity("Games", games));
            card.State = (kills.HasValue ? Quantity("Kills", kills.Value) : Text("TopCount", top)) +
                " · " + (playful ? Quantity("Games", games) : record);
            card.IconHint = (kills.HasValue ? Text("Best", best) + " · " : "") + Text("TopCount", top);
            card.ArtworkKey = "Summit";
        }
    }
}
