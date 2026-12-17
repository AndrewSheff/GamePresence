using System;

namespace GamePresence
{
    internal enum FortniteView { Match, Result, Session }
    internal enum FortniteArt { Drop, Fight, Storm, Crown, Sunset, Summit }

    // Fictional examples use the same captions as the adapter. They never enter GameMonitor.
    internal sealed class FortniteDemo
    {
        private sealed class Match
        {
            internal readonly string Team;
            internal readonly int Place, Kills, Assists, Seconds;
            internal Match(string team, int place, int kills, int assists, int seconds)
            {
                Team = team; Place = place; Kills = kills; Assists = assists; Seconds = seconds;
            }
        }

        private static readonly Match[] Games =
        {
            new Match("Solo", 73, 0, 0, 58), new Match("Duo", 4, 3, 6, 984),
            new Match("Duo", 2, 6, 3, 1170), new Match("Solo", 1, 5, 0, 1216),
            new Match("Solo", 1, 10, 0, 1143)
        };
        internal static int Count { get { return Games.Length; } }
        internal static int Phases(int index) { return index == 0 ? 2 : 4; }

        internal readonly GameActivity Card = new GameActivity { GameId = "fortnite" };
        internal readonly int Kills, Wins, Duration;
        internal readonly string Context, Caption, Extra, Clock;
        internal readonly FortniteArt Art;
        internal readonly bool Won;

        internal FortniteDemo(FortniteView view, int index, int phase, bool playful)
        {
            var game = Games[index];
            int best = 0, streak = 0, top = 0, elapsed = 0;
            for (int i = 0; i <= index; i++)
            {
                var item = Games[i];
                if (i < index) elapsed += item.Seconds;
                if (view != FortniteView.Session && i != index) continue;
                if (item.Place == 1) { Wins++; streak++; } else streak = 0;
                if (item.Place <= 10) top++;
                Kills += item.Kills;
                best = Math.Max(best, item.Kills);
            }
            Duration = view == FortniteView.Match ? new[] { 18, 48, game.Seconds / 2, game.Seconds - 15 }[phase] : game.Seconds;
            Clock = TimeSpan.FromSeconds(elapsed + Duration).ToString(@"hh\:mm\:ss");
            if (view == FortniteView.Match)
            {
                string step = new[] { "Bus", "Forming", "Shrinking", "Holding" }[phase];
                int remaining = phase == 3 ? (game.Team == "Solo" ? 2 : 10) : 0;
                FortniteText.Live(Card, playful, game.Team, step, remaining);
                Context = FortniteText.Text("Stage");
                Caption = FortniteText.Text("Step", phase + 1, Phases(index));
            }
            else if (view == FortniteView.Result)
            {
                Won = game.Place == 1;
                FortniteText.Result(Card, playful, game.Team, new FortniteReplay
                    { Position = game.Place, Kills = game.Kills, Assists = game.Assists });
                Context = FortniteText.Text("Summary");
                Caption = Card.Details;
                Extra = Card.State;
            }
            else
            {
                FortniteText.Session(Card, playful, index + 1, Wins, streak, top, best, Kills);
                Context = FortniteText.Text("Session");
                Caption = FortniteText.Text("Best", best);
                Extra = FortniteText.Text("TopCount", top);
            }
            Art = (FortniteArt)Enum.Parse(typeof(FortniteArt), Card.ArtworkKey);
        }
    }
}
