using System;
using System.Collections.Generic;
using System.Linq;

namespace GamePresence
{
    internal enum FarmMetric { Perfection, Fish, Mine, Cooking, Skills, Guild }

    // Standard 1.6 collections. A fish entry's first number is the count,
    // the second is a size record. Discard trash, furniture and quest items.
    internal sealed class StardewProgress
    {
        internal static readonly int[] Goals = { 100, 72, 120, 81, 5, 12 };
        internal static readonly string[] SkillFields = { "farmingLevel", "fishingLevel", "foragingLevel", "miningLevel", "combatLevel" };
        internal static readonly HashSet<string> Fish = Keys(
            "128 129 130 131 132 136 137 138 139 140 141 142 143 144 145 146 147 148 149 150 151 152 153 154 " +
            "155 156 157 158 159 160 161 162 163 164 165 267 269 372 682 698 699 700 701 702 704 705 706 707 " +
            "708 715 716 717 718 719 720 721 722 723 734 775 795 796 798 799 800 836 837 838 Goby CaveJelly " +
            "RiverJelly SeaJelly");
        internal static readonly HashSet<string> Food = Keys(
            "194 195 196 197 198 199 200 201 202 203 204 205 206 207 208 209 210 211 212 213 214 215 216 218 " +
            "219 220 221 222 223 224 225 226 227 228 229 230 231 232 233 234 235 236 237 238 239 240 241 242 " +
            "243 244 253 265 456 457 604 605 606 607 608 609 610 611 612 618 648 649 651 727 728 729 730 731 " +
            "732 733 903 904 905 906 907 921 MossSoup");
        internal static readonly HashSet<string> Shipping = Keys(
            "16 18 20 22 24 78 88 90 91 92 174 176 180 182 184 186 188 190 192 248 250 252 254 256 257 258 259 " +
            "260 262 264 266 268 270 271 272 274 276 278 280 281 282 283 284 289 296 300 303 304 305 306 307 " +
            "308 330 334 335 336 337 338 340 342 344 346 348 350 376 378 380 382 384 386 388 390 392 393 394 " +
            "396 397 398 399 400 402 404 406 408 410 412 414 416 417 418 420 421 422 424 426 428 430 432 433 " +
            "436 438 440 442 444 445 446 447 454 459 591 593 595 597 613 614 634 635 636 637 638 684 709 724 " +
            "725 726 766 767 768 769 771 787 807 812 814 815 829 830 832 834 848 851 881 909 910 Moss " +
            "MysticSyrup Raisins DriedFruit DriedMushrooms Carrot SummerSquash Broccoli Powdermelon SmokedFish");
        internal static readonly HashSet<string> Stardrops = Keys("CF_Fair CF_Mines CF_Spouse CF_Sewer CF_Statue CF_Fish museumComplete");
        internal static readonly HashSet<string> Datable = Keys("Abigail Alex Elliott Emily Haley Harvey Leah Maru Penny Sam Sebastian Shane");
        internal static readonly HashSet<string> Villagers = Keys(
            "Caroline Clint Demetrius Dwarf Evelyn George Gus Jas Jodi Kent Krobus Leo Lewis Linus Marnie Pam Pierre Robin Sandy Vincent Willy Wizard");
        internal static readonly HashSet<string> Landmarks = new HashSet<string> {
            "Earth Obelisk", "Water Obelisk", "Island Obelisk", "Desert Obelisk", "Gold Clock"
        };

        internal static readonly string[][] Groups = {
            new[] { "Green Slime", "Frost Jelly", "Sludge", "Tiger Slime" },
            new[] { "Shadow Brute", "Shadow Shaman", "Shadow Sniper" },
            new[] { "Bat", "Frost Bat", "Lava Bat", "Iridium Bat" },
            new[] { "Skeleton", "Skeleton Mage" },
            new[] { "Bug", "Fly", "Grub" },
            new[] { "Duggy", "Magma Duggy" },
            new[] { "Dust Spirit" },
            new[] { "Rock Crab", "Lava Crab", "Iridium Crab" },
            new[] { "Mummy" }, new[] { "Pepper Rex" },
            new[] { "Serpent", "Royal Serpent" },
            new[] { "Magma Sprite", "Magma Sparker" }
        };
        internal static readonly int[] Targets = { 1000, 150, 200, 50, 80, 30, 500, 60, 100, 50, 250, 150 };

        internal readonly int[] Skills = { -1, -1, -1, -1, -1 };
        internal readonly int[] Kills = new int[Targets.Length];
        internal readonly Dictionary<string, int> Caught = new Dictionary<string, int>();
        internal readonly Dictionary<string, int> Cooked = new Dictionary<string, int>();
        internal readonly Dictionary<string, int> Shipped = new Dictionary<string, int>();
        internal int Mine = -1, Monsters = -1, Crafts = -1, Friends = -1;
        internal bool HasFish, HasFood, HasShipping, HasKills, HasMail, Club;
        internal bool AllDrops;
        internal int MaxSkills { get { return Skills.Contains(-1) ? -1 : Skills.Count(v => v == 10); } }
        internal int Guild { get { return HasKills ? Kills.Where((n,i) => n >= Targets[i]).Count() : -1; } }
        internal int Species { get { return HasFish ? Caught.Count : -1; } }
        internal int Dishes { get { return HasFood ? Cooked.Count : -1; } }

        private static HashSet<string> Keys(string ids)
        {
            return new HashSet<string>(ids.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }

        // The tracker is shared. For personal categories take the best farmer in
        // each category independently. An incomplete save has no inferred score.
        internal static int Estimate(List<StardewProgress> farmers, HashSet<string> buildings, int walnuts, int waivers)
        {
            if (farmers.Count == 0 || walnuts < 0 || waivers < 0 || farmers.Any(p =>
                !p.HasShipping || !p.HasFish || !p.HasFood || !p.HasKills || !p.HasMail ||
                p.Crafts < 0 || p.Crafts > 149 || p.Friends < 0 || p.MaxSkills < 0)) return -1;
            double score = waivers + buildings.Count + (buildings.Contains("Gold Clock") ? 9 : 0);
            score += 5.0 * Math.Min(130, walnuts) / 130;
            score += 15.0 * farmers.Max(p => p.Shipped.Count) / Shipping.Count;
            score += 10.0 * farmers.Max(p => p.Crafts) / 149;
            score += 10.0 * farmers.Max(p => p.Dishes) / Food.Count;
            score += 10.0 * farmers.Max(p => p.Species) / Fish.Count;
            score += 11.0 * farmers.Max(p => p.Friends) / (Villagers.Count + Datable.Count);
            score += 5.0 * farmers.Max(p => p.Skills.Sum() / 2) / 25;
            if (farmers.Any(p => p.AllDrops)) score += 10;
            if (farmers.Any(p => p.Guild == Targets.Length)) score += 10;
            return Math.Min(100, (int)Math.Floor(score));
        }
    }
}
