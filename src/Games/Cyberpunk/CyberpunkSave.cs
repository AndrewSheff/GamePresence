using System;
using System.Collections.Generic;
using System.Globalization;
using System.Web.Script.Serialization;

namespace GamePresence
{
    // Only non-narrative values used by the card survive decoding. No usernames,
    // coordinates, active quest titles, screenshots or save contents are retained.
    internal sealed class CyberpunkSave
    {
        internal const int Limit = 128 * 1024;
        internal DateTimeOffset SavedAt;
        internal string Run;
        internal int Level;
        internal int Cred;
        internal double PlaySeconds;
        internal int[] Stats;
        internal string Origin;
        internal string District;
        internal string Difficulty;
        internal HashSet<string> Gigs;

        // Verified StreetStory identifiers, excluding encounters and internal stages.
        private static readonly HashSet<string> GigIds = new HashSet<string>((
            "sts_ep1_01 sts_ep1_03 sts_ep1_04 sts_ep1_06 sts_ep1_07 sts_ep1_08 sts_ep1_10 sts_ep1_12 sts_ep1_13 " +
            "sts_bls_ina_02 sts_bls_ina_03 sts_bls_ina_04 sts_bls_ina_05 sts_bls_ina_06 sts_bls_ina_07 sts_bls_ina_08 sts_bls_ina_09 sts_bls_ina_11 " +
            "sts_cct_cpz_01 sts_cct_dtn_02 sts_cct_dtn_03 sts_cct_dtn_04 sts_cct_dtn_05 " +
            "sts_hey_gle_01 sts_hey_gle_03 sts_hey_gle_04 sts_hey_gle_05 sts_hey_gle_06 " +
            "sts_hey_rey_01 sts_hey_rey_02 sts_hey_rey_06 sts_hey_rey_08 sts_hey_rey_09 sts_hey_spr_01 sts_hey_spr_03 sts_hey_spr_06 " +
            "sts_pac_cvi_02 sts_pac_wwd_05 sts_std_arr_01 sts_std_arr_03 sts_std_arr_05 sts_std_arr_06 sts_std_arr_10 sts_std_arr_11 sts_std_arr_12 " +
            "sts_std_rcr_01 sts_std_rcr_02 sts_std_rcr_03 sts_std_rcr_04 sts_std_rcr_05 " +
            "sts_wat_kab_01 sts_wat_kab_02 sts_wat_kab_03 sts_wat_kab_04 sts_wat_kab_05 sts_wat_kab_06 sts_wat_kab_07 sts_wat_kab_08 " +
            "sts_wat_kab_101 sts_wat_kab_102 sts_wat_kab_107 sts_wat_lch_01 sts_wat_lch_03 sts_wat_lch_05 sts_wat_lch_06 " +
            "sts_wat_nid_01 sts_wat_nid_02 sts_wat_nid_03 sts_wat_nid_04 sts_wat_nid_05 sts_wat_nid_06 sts_wat_nid_07 sts_wat_nid_12 " +
            "sts_wbr_hil_01 sts_wbr_hil_06 sts_wbr_hil_07 sts_wbr_jpn_01 sts_wbr_jpn_02 sts_wbr_jpn_03 sts_wbr_jpn_05 sts_wbr_jpn_09 sts_wbr_jpn_12"
        ).Split(' '), StringComparer.Ordinal);

        private static readonly string[] Attributes = { "strength", "reflexes", "intelligence", "technicalAbility", "cool" };

        private static string Text(Dictionary<string, object> fields, string key)
        {
            object value;
            return fields.TryGetValue(key, out value) ? value as string : null;
        }

        private static double Number(Dictionary<string, object> fields, string key)
        {
            object value;
            if (!fields.TryGetValue(key, out value) ||
                !(value is int || value is decimal || value is long || value is double)) return -1;
            return Convert.ToDouble(value, CultureInfo.InvariantCulture);
        }

        private static int Whole(Dictionary<string, object> fields, string key, int min, int max)
        {
            double n = Number(fields, key);
            return n >= min && n <= max && Math.Truncate(n) == n ? (int)n : -1;
        }

        private static string Location(string name)
        {
            if (name == null || !name.StartsWith("LocKey#", StringComparison.Ordinal)) return null;
            int id;
            if (!int.TryParse(name.Substring(7), NumberStyles.None, CultureInfo.InvariantCulture, out id)) return null;
            if ((id >= 10945 && id <= 10976 && id != 10968) || id == 1997 || id == 1998 ||
                id == 34454 || id == 34455 || id == 51260 || id == 78523 || id == 87524 || id == 87525 || id == 94156)
                return "CpPlace" + id.ToString(CultureInfo.InvariantCulture);
            return null;
        }

        internal static CyberpunkSave Parse(string json, DateTimeOffset written)
        {
            if (string.IsNullOrWhiteSpace(json) || json.Length > Limit) return null;
            Dictionary<string, object> root;
            try
            {
                var serializer = new JavaScriptSerializer { MaxJsonLength = Limit, RecursionLimit = 24 };
                root = serializer.DeserializeObject(json) as Dictionary<string, object>;
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (FormatException) { return null; }
            catch (OverflowException) { return null; }
            object data, metadata;
            if (root == null || !root.TryGetValue("Data", out data)) return null;
            var container = data as Dictionary<string, object>;
            if (container == null || !container.TryGetValue("metadata", out metadata)) return null;
            var fields = metadata as Dictionary<string, object>;
            if (fields == null) return null;
            DateTime local;
            if (!DateTime.TryParseExact(Text(fields, "timestampString"), "H:mm:ss, d.M.yyyy",
                CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out local)) return null;
            // The game writes a local, second-resolution timestamp. A cloud copy can
            // have a recent file modification time but an old timestamp inside it.
            var offset = TimeZoneInfo.Local.GetUtcOffset(written);
            if (local.Year < 2020 || local.Year > 9900) return null;
            var recorded = new DateTimeOffset(local, offset);
            if (Math.Abs((recorded - written).TotalSeconds) > 90) return null;

            var save = new CyberpunkSave {
                SavedAt = recorded < written ? recorded : written,
                Run = Text(fields, "playthroughID"),
                Level = Whole(fields, "level", 1, 60),
                Cred = Whole(fields, "streetCred", 0, 50),
                PlaySeconds = Number(fields, "playTime")
            };
            if (string.IsNullOrWhiteSpace(save.Run) || save.Run.Length > 128 || save.Level < 1 || save.Cred < 0 ||
                !(save.PlaySeconds >= 0 && save.PlaySeconds <= 1e9)) return null;
            switch (Text(fields, "lifePath"))
            {
                case "Nomad": save.Origin = "CpNomad"; break;
                case "StreetKid": save.Origin = "CpStreetKid"; break;
                case "Corporate": case "Corpo": save.Origin = "CpCorpo"; break;
                default: save.Origin = "CpV"; break;
            }
            switch (Text(fields, "difficulty"))
            {
                case "Story": case "Easy": save.Difficulty = "CpEasy"; break;
                case "Normal": save.Difficulty = "CpNormal"; break;
                case "Hard": save.Difficulty = "CpHard"; break;
                case "VeryHard": case "Very_Hard": save.Difficulty = "CpVeryHard"; break;
            }
            save.District = Location(Text(fields, "locationName"));
            var stats = Array.ConvertAll(Attributes, key => Whole(fields, key, 3, 20));
            if (Array.IndexOf(stats, -1) < 0) save.Stats = stats;
            string finished = Text(fields, "finishedQuests");
            if (finished != null)
            {
                save.Gigs = new HashSet<string>(StringComparer.Ordinal);
                foreach (string id in finished.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))
                    if (GigIds.Contains(id)) save.Gigs.Add(id);
            }
            return save;
        }
    }
}
