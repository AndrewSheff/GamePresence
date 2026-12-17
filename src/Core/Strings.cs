using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Web.Script.Serialization;

namespace GamePresence
{
    // Both catalogs live in the executable. Change catalogs only between monitor sessions.
    internal static class Strings
    {
        private static readonly Dictionary<string, string> English = Read("en");
        private static readonly Dictionary<string, string> Russian = Read("ru");
        private static volatile Dictionary<string, string> current = English;

        internal static string Resolve(string preference, CultureInfo system)
        {
            if (preference == "ru" || preference == "en") return preference;
            return system.TwoLetterISOLanguageName == "ru" ? "ru" : "en";
        }

        internal static void Use(string preference)
        {
            current = Resolve(preference, CultureInfo.CurrentUICulture) == "ru" ? Russian : English;
        }

        internal static bool IsRussian { get { return current == Russian; } }

        internal static string Get(string key)
        {
            string value;
            return current.TryGetValue(key, out value) ? value : English[key];
        }

        private static Dictionary<string, string> Read(string language)
        {
            using (var stream = typeof(Strings).Assembly.GetManifestResourceStream("GamePresence.locales." + language + ".json"))
            using (var reader = new StreamReader(stream))
                return new JavaScriptSerializer().Deserialize<Dictionary<string, string>>(reader.ReadToEnd());
        }
    }
}
