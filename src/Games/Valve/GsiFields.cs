using System.Collections.Generic;

namespace GamePresence
{
    internal static class GsiFields
    {
        internal static Dictionary<string, object> Section(Dictionary<string, object> parent, string key)
        {
            object value;
            return parent != null && parent.TryGetValue(key, out value) ? value as Dictionary<string, object> : null;
        }

        internal static string Text(Dictionary<string, object> section, string key)
        {
            object value;
            return section != null && section.TryGetValue(key, out value) ? value as string : null;
        }

        internal static int? Number(Dictionary<string, object> section, string key)
        {
            object value;
            if (section == null || !section.TryGetValue(key, out value) || !(value is int)) return null;
            int n = (int)value;
            return n >= 0 ? (int?)n : null;
        }
    }
}
