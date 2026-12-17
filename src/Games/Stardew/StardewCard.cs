using System;
using System.Collections.Generic;
using System.Globalization;

namespace GamePresence
{
    // Only display values cross over to the UI. Raw game data and save paths
    // stay on the monitor thread.
    internal sealed class StardewCard
    {
        internal readonly int[] Values;
        internal readonly StardewDay Story;
        internal readonly string Caption;
        private readonly int year, season, date, house;
        private readonly long played;
        private readonly DateTimeOffset started;

        internal StardewCard(StardewSave save, StardewDay story, DateTimeOffset start)
        {
            Values = save.Scores();
            Story = story;
            started = start;
            year = save.Year;
            season = save.Season;
            house = save.House;
            date = save.Day;
            played = save.Played;
            Caption = Date(date, season) + " · " + Strings.Get("SvYear") + year + " · " + Duration(played);
        }

        internal GameActivity Render(FarmMetric metric, bool playful)
        {
            return Format(year, season, date, house, played, Values, Story, metric, playful, started);
        }

        private static readonly int[][] Thresholds = {
            new[] { 0, 10, 25, 50, 75, 90, 100 },
            new[] { 0, 10, 30, 50, 70, 72 },
            new[] { 0, 20, 40, 80, 100, 120 },
            new[] { 0, 1, 15, 40, 70, 81 },
            new[] { 0, 1, 2, 3, 4, 5 },
            new[] { 0, 1, 4, 7, 10, 12 }
        };

        internal static string Value(int[] scores, int index)
        {
            if (scores[index] < 0) return "—";
            if (index == 0) return "≈" + scores[0] + "%";
            return scores[index] + "/" + StardewProgress.Goals[index];
        }

        internal static string Date(int day, int season)
        {
            return string.Format(Strings.Get("SvDate" + season), day);
        }

        internal static string Duration(long milliseconds)
        {
            return milliseconds < 3600000 ? milliseconds / 60000 + Strings.Get("CpMinutes") :
                milliseconds / 3600000 + Strings.Get("CpHours");
        }

        internal static GameActivity Create(StardewSave save, StardewDay day, FarmMetric metric, bool playful, DateTimeOffset start)
        {
            return new StardewCard(save, day, start).Render(metric, playful);
        }

        private static GameActivity Format(int year, int season, int day, int house, long played, int[] scores,
            StardewDay story, FarmMetric metric, bool playful, DateTimeOffset start)
        {
            int focus = (int)metric;
            if (focus < 0 || focus >= scores.Length) focus = 0;
            if (scores[focus] < 0) focus = Array.FindIndex(scores, score => score >= 0);
            string date = Date(day, season);
            string age = Strings.Get("SvYear") + year;
            string duration = Duration(played);
            string first = age + " · " + date;
            if (focus >= 0)
            {
                int rank = Array.FindLastIndex(Thresholds[focus], n => n <= scores[focus]);
                string label = Strings.Get(playful ? "SvTitle" + focus + "_" + rank : "SvPlainMetric" + focus);
                first = age + " · " + label + " · " + Value(scores, focus);
            }
            string prior = day > 1 ? Date(day - 1, season) : Date(28, (season + 3) % 4);
            string second = story == null ? (focus < 0 ? Strings.Get("SvPlayed") : date + " · ") + duration :
                story.Text(playful, (FarmMetric)focus);
            if (story != null && story.Key == "Quiet") second += " · " + prior;
            var tip = new List<string> { date, age, duration };
            for (int i = 0; i < scores.Length; i++)
                if (scores[i] >= 0) tip.Add(Strings.Get("SvHint" + i) + " " + Value(scores, i));
            return new GameActivity {
                GameId = "stardew", IsSnapshot = true, StartedAt = start,
                Details = first, State = second, IconHint = string.Join(" · ", tip),
                ArtworkKey = "farm-" + season.ToString(CultureInfo.InvariantCulture) + house.ToString(CultureInfo.InvariantCulture),
                BadgeKey = story == null ? null : "day-" + story.Icon.ToString(CultureInfo.InvariantCulture),
                BadgeHint = story == null ? null : (story.Key == "Week" ? "" : prior + " · ") + story.Text(false, (FarmMetric)focus)
            };
        }

        // Synthetic choices in the local preview use the same layout and translations.
        internal static readonly int[][] Examples = {
            new[] { -1, 6, 15, 0, 0, 0 }, new[] { 14, 19, 65, 7, 1, 1 },
            new[] { 31, 35, 95, 18, 2, 3 }, new[] { 46, 42, 110, 29, 3, 5 },
            new[] { 63, 55, 120, 47, 4, 8 }, new[] { 78, 64, 120, 65, 5, 10 },
            new[] { 96, 71, 120, 80, 5, 12 }, new[] { 100, 72, 120, 81, 5, 12 }
        };
        private static readonly int[,] Dates = {
            {1,0,9,0,4}, {1,1,22,1,21}, {1,3,12,1,39}, {2,0,17,2,64},
            {2,2,24,2,93}, {3,1,14,3,147}, {4,3,26,3,216}, {5,0,8,3,253}
        };
        internal static readonly StardewDay[] Stories = {
            new StardewDay(0, "Catch", 23, "Fish"), new StardewDay(0, "Dinner", 1, "Fish"),
            new StardewDay(0, "Bite", 9, "Fish"), new StardewDay(0, "Pond", 34, "Fish"),
            new StardewDay(0, "Species", 2, "Species"), new StardewDay(0, "Legend", 1, "Legends"),
            new StardewDay(1, "Scout", 5, "Floors"), new StardewDay(1, "Lift", 10, "Floors"),
            new StardewDay(1, "Underground", 20, "Floors"), new StardewDay(1, "Bottom"),
            new StardewDay(1, "Cavern", 50), new StardewDay(1, "Deep", 100),
            new StardewDay(2, "Small", 1, "Parsnips"), new StardewDay(2, "Fries", 32, "Potatoes"),
            new StardewDay(2, "Pumpkins", 84, "Pumpkins"), new StardewDay(2, "Wine", 120, "Wine"),
            new StardewDay(3, "Taste", 1, "Recipes"), new StardewDay(3, "Gus", 3, "Recipes"),
            new StardewDay(3, "Tasting", 5, "Recipes"), new StardewDay(3, "Pizza", 12, "Pizza"),
            new StardewDay(3, "Soup", 20, "Soup"), new StardewDay(4, "Duel"),
            new StardewDay(4, "Patrol", 12, "Monsters"), new StardewDay(4, "Sweep", 31, "Monsters"),
            new StardewDay(4, "Boss", 60, "Monsters"), new StardewDay(4, "Goal", 1, "Goals"),
            new StardewDay(2, "First", 15, "Parsnips"), new StardewDay(8, "Home"),
            new StardewDay(8, "Club"), new StardewDay(8, "MaxSkill"), new StardewDay(8, "Week"),
            new StardewDay(5, "Quiet"), new StardewDay(8, "Perfect"), null
        };

        internal static GameActivity Example(FarmMetric metric, bool playful, int stage = 3, int story = 0)
        {
            return Format(Dates[stage,0], Dates[stage,1], Dates[stage,2], Dates[stage,3], Dates[stage,4] * 3600000L,
                Examples[stage], Stories[story], metric, playful, DateTimeOffset.UtcNow.AddMinutes(-46));
        }
    }
}
