using System;
using System.Collections.Generic;
using System.Linq;

namespace GamePresence
{
    // A highlight is a comparison of two successive mornings on the same farm.
    // Keep a stable winner if several counters move together.
    internal sealed class StardewDay
    {
        internal readonly int Icon;
        internal readonly string Key;
        internal readonly int Count;
        internal readonly string Unit;
        private int priority;

        internal StardewDay(int icon, string key, int count = 0, string unit = null)
        {
            Icon = icon;
            Key = key;
            Count = count;
            Unit = unit;
        }

        private static int Amount(Dictionary<string, int> items, string key)
        {
            int value;
            return items.TryGetValue(key, out value) ? value : 0;
        }

        private static bool Lost(Dictionary<string, int> before, Dictionary<string, int> after)
        {
            return before.Any(pair => Amount(after, pair.Key) < pair.Value);
        }

        private static int Gain(Dictionary<string,int> before, Dictionary<string,int> after, params string[] ids)
        {
            long delta = 0;
            foreach (string id in ids) delta += Amount(after, id) - Amount(before, id);
            return delta > 0 && delta <= 1000000 ? (int)delta : 0;
        }

        internal static StardewDay Compare(StardewSave before, StardewSave after, int nights)
        {
            if (before == null || before.Farm != after.Farm || before.Ordinal + 1 != after.Ordinal ||
                before.Played > after.Played || before.House > after.House) return null;
            var a = before.Player;
            var b = after.Player;
            if ((a.HasFish && b.HasFish && Lost(a.Caught, b.Caught)) ||
                (a.HasFood && b.HasFood && Lost(a.Cooked, b.Cooked)) ||
                (a.HasShipping && b.HasShipping && Lost(a.Shipped, b.Shipped)) ||
                (b.Mine >= 0 && b.Mine < a.Mine) || (b.Monsters >= 0 && b.Monsters < a.Monsters)) return null;

            var best = new StardewDay(5, "Quiet");
            Action<int, StardewDay> offer = (rank, day) =>
            {
                if (rank > best.priority) { best = day; best.priority = rank; }
            };
            if (before.Perfection >= 0 && before.Perfection < 100 && after.Perfection == 100)
                offer(2000, new StardewDay(8, "Perfect"));
            if (a.HasMail && b.HasMail && !a.Club && b.Club) offer(1600, new StardewDay(8, "Club"));
            if (after.House > before.House) offer(1300, new StardewDay(8, "Home"));
            if (b.MaxSkills > a.MaxSkills && a.MaxSkills >= 0) offer(1200, new StardewDay(8, "MaxSkill"));
            if (b.Guild > a.Guild && a.Guild >= 0) offer(1150, new StardewDay(4, "Goal", b.Guild - a.Guild, "Goals"));
            if (a.Mine >= 0 && b.Mine > a.Mine)
            {
                int floors = b.Mine - a.Mine;
                if (a.Mine < 120 && b.Mine >= 120) offer(1500, new StardewDay(1, "Bottom"));
                if (b.Mine > 120)
                {
                    int cavern = b.Mine - 120;
                    offer(cavern >= 100 && a.Mine < 220 ? 1550 : 910, new StardewDay(1, cavern >= 100 ? "Deep" : "Cavern", cavern));
                }
                else offer(700 + Math.Min(200, floors * 6), new StardewDay(1, floors >= 20 ? "Underground" :
                    floors >= 10 ? "Lift" : "Scout", floors, "Floors"));
            }
            if (a.HasFish && b.HasFish)
            {
                int legendary = Gain(a.Caught, b.Caught, "159", "160", "163", "682", "775");
                if (legendary > 0) offer(1700, new StardewDay(0, "Legend", legendary, "Legends"));
                int species = b.Species - a.Species;
                if (species > 0) offer(710 + species, new StardewDay(0, "Species", species, "Species"));
                int fish = Gain(a.Caught, b.Caught, StardewProgress.Fish.Except(
                    new[] { "152", "153", "157", "CaveJelly", "RiverJelly", "SeaJelly" }).ToArray());
                if (fish > 0) offer(Math.Min(875, fish * 35), new StardewDay(0, fish >= 30 ? "Pond" :
                    fish >= 15 ? "Catch" : fish > 1 ? "Bite" : "Dinner", fish, "Fish"));
            }
            if (a.HasFood && b.HasFood)
            {
                int recipes = b.Dishes - a.Dishes;
                if (recipes > 0) offer(700 + recipes * 12, new StardewDay(3, recipes >= 5 ? "Tasting" :
                    recipes >= 3 ? "Gus" : "Taste", recipes, "Recipes"));
                int pizza = Gain(a.Cooked, b.Cooked, "206");
                if (pizza > 0) offer(Math.Min(850, pizza * 50), new StardewDay(3, "Pizza", pizza, "Pizza"));
                int soup = Gain(a.Cooked, b.Cooked, "199", "218", "219", "236", "456", "MossSoup");
                if (soup > 0) offer(Math.Min(850, soup * 45), new StardewDay(3, "Soup", soup, "Soup"));
                int cooked = Gain(a.Cooked, b.Cooked, StardewProgress.Food.ToArray());
                if (cooked > 0) offer(Math.Min(660, cooked * 25), new StardewDay(3, "Chef", cooked, "Dishes"));
            }
            if (a.HasShipping && b.HasShipping)
            {
                int parsnips = Gain(a.Shipped, b.Shipped, "24");
                if (parsnips > 0) offer(Math.Min(810, parsnips * 18), new StardewDay(2,
                    Amount(a.Shipped, "24") == 0 ? "First" : "Small", parsnips, "Parsnips"));
                int potatoes = Gain(a.Shipped, b.Shipped, "192");
                if (potatoes > 0) offer(Math.Min(820, potatoes * 15), new StardewDay(2, "Fries", potatoes, "Potatoes"));
                int pumpkins = Gain(a.Shipped, b.Shipped, "276");
                if (pumpkins > 0) offer(Math.Min(860, pumpkins * 14), new StardewDay(2, "Pumpkins", pumpkins, "Pumpkins"));
                int wine = Gain(a.Shipped, b.Shipped, "348");
                if (wine > 0) offer(Math.Min(870, wine * 15), new StardewDay(2, "Wine", wine, "Wine"));
                int sent = Gain(a.Shipped, b.Shipped, StardewProgress.Shipping.ToArray());
                if (sent > 0) offer(Math.Min(650, sent * 8), new StardewDay(2, "Shipper", sent, "Shipped"));
            }
            int monsters = b.Monsters - a.Monsters;
            if (a.Monsters >= 0 && monsters > 0)
            {
                bool duel = monsters == 1 && a.HasKills && b.HasKills && b.Kills[0] == a.Kills[0] + 1;
                offer(Math.Min(850, monsters * 23), duel ? new StardewDay(4, "Duel") :
                    new StardewDay(4, monsters >= 50 ? "Boss" : monsters >= 25 ? "Sweep" : "Patrol", monsters, "Monsters"));
            }
            if (nights == 7) offer(1000, new StardewDay(8, "Week"));
            return best;
        }

        internal string Text(bool playful, FarmMetric metric)
        {
            if (Key == "Bottom" && metric == FarmMetric.Mine) return Strings.Get(playful ? "SvLastStop" : "SvFirstBottom");
            string description = Strings.Get((playful ? "SvFun" : "SvPlain") + Key);
            if (Unit == null) return string.Format(description, Count);
            int last = Count % 10;
            int form = Count % 100 >= 11 && Count % 100 <= 14 ? 2 : last == 1 ? 0 : last >= 2 && last <= 4 ? 1 : 2;
            var forms = Strings.Get("SvUnit" + Unit).Split('|');
            string number = Count + " " + forms[form];
            return string.Format(description, number);
        }
    }
}
