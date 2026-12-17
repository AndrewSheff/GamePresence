using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Xml;
using System.Xml.Linq;

namespace GamePresence
{
    internal sealed class StardewSave
    {
        internal const int Limit = 40 * 1024 * 1024;
        internal ulong Farm;
        internal int Day, Year, Season, House;
        internal int Ordinal { get { return ((Year - 1) * 4 + Season) * 28 + Day; } }
        internal long Played;
        internal int Perfection = -1;
        internal StardewProgress Player;
        internal static readonly string[] Seasons = { "spring", "summer", "fall", "winter" };

        internal int[] Scores()
        {
            return new[] { Perfection, Player.Species, Math.Min(120, Player.Mine), Player.Dishes, Player.MaxSkills, Player.Guild };
        }

        private static int Number(string text, int max = 100000000)
        {
            int n;
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n <= max ? n : -1;
        }

        private static string Key(XElement item)
        {
            string key = (string)item.Element("key") ?? "";
            return key.StartsWith("(O)", StringComparison.Ordinal) ? key.Substring(3) : key;
        }

        private static int Value(XElement item)
        {
            var value = item.Element("value");
            if (value == null) return -1;
            var array = value.Element("ArrayOfInt");
            return Number(array == null ? value.Value : (string)array.Element("int"));
        }

        private static bool Collection(XElement field, HashSet<string> allowed, Dictionary<string, int> target)
        {
            foreach (var item in field.Elements("item"))
            {
                string key = Key(item);
                if (!allowed.Contains(key)) continue;
                int n = Value(item);
                if (n < 0 || target.ContainsKey(key)) return false;
                if (n > 0) target.Add(key, n);
            }
            return true;
        }

        private static void Stats(XElement field, StardewProgress progress)
        {
            var kills = field.Element("specificMonstersKilled");
            if (kills != null)
            {
                progress.HasKills = true;
                foreach (var item in kills.Elements("item"))
                {
                    string key = Key(item);
                    int n = Value(item);
                    if (n < 0) { progress.HasKills = false; break; }
                    for (int i = 0; i < StardewProgress.Groups.Length; ++i)
                        if (Array.IndexOf(StardewProgress.Groups[i], key) >= 0)
                            progress.Kills[i] = checked(progress.Kills[i] + n);
                }
            }
            var stats = field.Element("Values");
            if (stats != null)
            {
                progress.Monsters = 0;
                foreach (var item in stats.Elements("item"))
                    if (Key(item).Equals("monstersKilled", StringComparison.OrdinalIgnoreCase))
                        progress.Monsters = Value(item);
            }
        }

        private static XElement Field(XmlReader xml)
        {
            using (var subtree = xml.ReadSubtree()) return XElement.Load(subtree, LoadOptions.None);
        }

        // Read only the required farmer fields. Neither raw XML nor personal
        // names, dialogue, inventories or social records survive this pass.
        private StardewProgress Farmer(XmlReader xml, bool host, CancellationToken stop)
        {
            var p = new StardewProgress();
            bool gotMineDrop = false, emptyCabin = false, skullKey = false;
            var drops = new HashSet<string>();
            while (xml.Read())
            {
                stop.ThrowIfCancellationRequested();
                if (xml.NodeType != XmlNodeType.Element || xml.Depth != 1) continue;
                string name = xml.LocalName;
                int skill = Array.IndexOf(StardewProgress.SkillFields, name);
                if (skill >= 0) { p.Skills[skill] = Number(Field(xml).Value, 10); continue; }
                switch (name)
                {
                    case "isCustomized": emptyCabin = Field(xml).Value == "false"; break;
                    case "houseUpgradeLevel": if (host) House = Number(Field(xml).Value, 3); break;
                    case "millisecondsPlayed":
                        if (host && !long.TryParse(Field(xml).Value, NumberStyles.None, CultureInfo.InvariantCulture, out Played))
                            Played = -1;
                        break;
                    case "deepestMineLevel": p.Mine = Number(Field(xml).Value); break;
                    case "hasSkullKey": skullKey = Field(xml).Value == "true"; break;
                    case "fishCaught": p.HasFish = Collection(Field(xml), StardewProgress.Fish, p.Caught); break;
                    case "recipesCooked": p.HasFood = Collection(Field(xml), StardewProgress.Food, p.Cooked); break;
                    case "basicShipped": p.HasShipping = Collection(Field(xml), StardewProgress.Shipping, p.Shipped); break;
                    case "stats": Stats(Field(xml), p); break;
                    case "craftingRecipes":
                        p.Crafts = Field(xml).Elements("item").Where(it => Value(it) > 0).Select(Key)
                            .Where(k => k.Length > 0 && k != "Wedding Ring").Distinct().Count();
                        break;
                    case "friendshipData":
                        var friends = new HashSet<string>();
                        foreach (var it in Field(xml).Elements("item"))
                        {
                            string key = Key(it);
                            int points = Number((string)it.Descendants("Points").FirstOrDefault());
                            if ((StardewProgress.Datable.Contains(key) && points >= 2000) ||
                                (StardewProgress.Villagers.Contains(key) && points >= 2500)) friends.Add(key);
                        }
                        p.Friends = friends.Count;
                        break;
                    case "chestConsumedMineLevels":
                        gotMineDrop = Field(xml).Elements("item").Any(it => Key(it) == "100" && (string)it.Element("value") == "true");
                        break;
                    case "mailReceived":
                        p.HasMail = true;
                        var flags = new HashSet<string>(Field(xml).Elements("string").Select(m => m.Value));
                        foreach (string id in StardewProgress.Stardrops)
                        {
                            if (flags.Contains(id)) drops.Add(id);
                        }
                        p.AllDrops = flags.Contains("gotMaxStamina");
                        p.Club = !flags.Contains("JojaMember") && new[] { "ccPantry", "ccCraftsRoom", "ccFishTank",
                            "ccVault", "ccBoilerRoom", "ccBulletin" }.All(flags.Contains);
                        break;
                }
            }
            if (skullKey) p.Mine = Math.Max(120, p.Mine);
            if (gotMineDrop) drops.Add("CF_Mines");
            p.AllDrops |= drops.SetEquals(StardewProgress.Stardrops);
            return !host && emptyCabin ? null : p;
        }

        internal static StardewSave Parse(Stream stream, CancellationToken stop)
        {
            var settings = new XmlReaderSettings {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = Limit,
                IgnoreComments = true, IgnoreWhitespace = true, IgnoreProcessingInstructions = true
            };
            try
            {
                using (var xml = XmlReader.Create(stream, settings))
                {
                    if (xml.MoveToContent() != XmlNodeType.Element || xml.Name != "SaveGame") return null;
                    var s = new StardewSave { Played = -1, Season = -1, House = -1 };
                    var farmers = new List<StardewProgress>();
                    var buildings = new HashSet<string>();
                    int walnuts = -1, waivers = 0;
                    bool vanilla = false, locations = false;
                    while (xml.Read())
                    {
                        stop.ThrowIfCancellationRequested();
                        if (xml.Depth > 120) return null;
                        if (xml.NodeType != XmlNodeType.Element || xml.Depth != 1) continue;
                        switch (xml.LocalName)
                        {
                            case "gameVersion":
                                string version = Field(xml).Value;
                                vanilla = version == "1.6" || version.StartsWith("1.6.", StringComparison.Ordinal);
                                break;
                            case "uniqueIDForThisGame":
                                if (!ulong.TryParse(Field(xml).Value, NumberStyles.None, CultureInfo.InvariantCulture, out s.Farm)) return null;
                                break;
                            case "dayOfMonth": s.Day = Number(Field(xml).Value, 28); break;
                            case "year": s.Year = Number(Field(xml).Value, 10000); break;
                            case "currentSeason": s.Season = Array.IndexOf(Seasons, Field(xml).Value.ToLowerInvariant()); break;
                            case "goldenWalnutsFound": walnuts = Number(Field(xml).Value); break;
                            case "perfectionWaivers": waivers = Number(Field(xml).Value, 100); break;
                            case "player":
                                if (s.Player != null) return null;
                                using (var part = xml.ReadSubtree()) s.Player = s.Farmer(part, true, stop);
                                farmers.Add(s.Player);
                                break;
                            case "farmhands":
                                using (var hands = xml.ReadSubtree())
                                    while (hands.Read())
                                        if (hands.Depth == 1 && hands.IsStartElement("Farmer"))
                                            using (var part = hands.ReadSubtree())
                                            {
                                                var other = s.Farmer(part, false, stop);
                                                if (other != null) farmers.Add(other);
                                            }
                                break;
                            case "locations":
                                locations = true;
                                using (var places = xml.ReadSubtree())
                                    while (places.Read())
                                    {
                                        stop.ThrowIfCancellationRequested();
                                        if (places.Depth > 120) return null;
                                        if (places.NodeType != XmlNodeType.Element || places.LocalName != "buildingType") continue;
                                        string type = Field(places).Value;
                                        if (StardewProgress.Landmarks.Contains(type)) buildings.Add(type);
                                    }
                                break;
                        }
                    }
                    if (!vanilla || s.Player == null || s.Farm == 0 || s.Year < 1 || s.Season < 0 || s.Day < 1 ||
                        s.House < 0 || s.Played < 0 || s.Played > 3600000000000L) return null;
                    if (locations) s.Perfection = StardewProgress.Estimate(farmers, buildings, walnuts, waivers);
                    return s;
                }
            }
            catch (XmlException) { return null; }
            catch (OverflowException) { return null; }
        }
    }
}
