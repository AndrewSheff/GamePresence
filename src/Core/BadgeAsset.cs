using System;
using System.Collections.Generic;

namespace GamePresence
{
    // The embedded files are the allowlist. Never put a map path from GSI in a URL.
    internal sealed class BadgeAsset
    {
        private const string HeroBase = "https://cdn.steamstatic.com/apps/dota2/images/dota_react/heroes/icons/";
        private const string MapBase = "https://raw.githubusercontent.com/MurkyYT/cs2-map-icons/4c79f4a9e1502c138102cedf30cbe40430764d7d/images/";
        private const string LegacyBase = "https://raw.githubusercontent.com/vgalisson/csgo-map-icons/62aea83e8533a7d22328ca69/256x256/";
        private static readonly Dictionary<string, BadgeAsset> Heroes = new Dictionary<string, BadgeAsset>();
        private static readonly Dictionary<string, BadgeAsset> Maps = new Dictionary<string, BadgeAsset>(StringComparer.OrdinalIgnoreCase);

        internal readonly string Resource;
        internal readonly string Url;

        private BadgeAsset(string resource, string url)
        {
            Resource = resource;
            Url = url;
        }

        static BadgeAsset()
        {
            const string heroes = "GamePresence.heroes.";
            const string maps = "GamePresence.maps.";
            const string legacyPrefix = "map_icon_";
            foreach (string resource in typeof(BadgeAsset).Assembly.GetManifestResourceNames())
            {
                if (!resource.EndsWith(".png", StringComparison.Ordinal)) continue;
                if (resource.StartsWith(heroes, StringComparison.Ordinal))
                {
                    string file = resource.Substring(heroes.Length);
                    Heroes.Add(file.Substring(0, file.Length - 4), new BadgeAsset("heroes." + file, HeroBase + file));
                }
                else if (resource.StartsWith(maps, StringComparison.Ordinal))
                {
                    string file = resource.Substring(maps.Length);
                    string name = file.Substring(0, file.Length - 4);
                    bool legacy = name.StartsWith(legacyPrefix, StringComparison.Ordinal);
                    if (legacy) name = name.Substring(legacyPrefix.Length);
                    Maps.Add(name, new BadgeAsset("maps." + file, (legacy ? LegacyBase : MapBase) + file));
                }
            }
        }

        internal static BadgeAsset Find(string gameId, string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            BadgeAsset asset;
            if (gameId == "dota2") return Heroes.TryGetValue(key, out asset) ? asset : null;
            if (gameId == "cs2" || gameId == "csgo") return Maps.TryGetValue(key, out asset) ? asset : null;
            return null;
        }
    }
}
