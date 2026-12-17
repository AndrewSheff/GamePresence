using System;
using System.Collections.Generic;

namespace GamePresence
{
    // The embedded files are the allowlist. Never put a map path from GSI in a URL.
    internal sealed class BadgeAsset
    {
        private const string FarmBase = "https://raw.githubusercontent.com/AndrewSheff/GamePresence/532bbb0badd30c330da944728be2dd45a73b052b/assets/stardew/";
        private static readonly Dictionary<string, BadgeAsset> Stardew = new Dictionary<string, BadgeAsset>();
        private const string CyberpunkBase = "https://raw.githubusercontent.com/AndrewSheff/GamePresence/e1a09b036d76e37e0ed28eee980ad4ba70e3f15d/assets/cyberpunk/";
        private static readonly Dictionary<string, BadgeAsset> Cyberpunk = new Dictionary<string, BadgeAsset>();
        internal const string DotaLogoKey = "dota-logo";
        internal static readonly BadgeAsset DotaLogo = new BadgeAsset("dota2.jpg",
            "https://avatars.akamai.steamstatic.com/48eb825bb93787945065b460bdc109e395384ebf_full.jpg");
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
            const string cyberpunk = "GamePresence.cyberpunk.";
            const string stardew = "GamePresence.stardew.";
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
                else if (resource.StartsWith(stardew, StringComparison.Ordinal))
                {
                    string file = resource.Substring(stardew.Length);
                    Stardew.Add(file.Substring(0, file.Length - 4), new BadgeAsset("stardew." + file, FarmBase + file));
                }
                else if (resource.StartsWith(cyberpunk, StringComparison.Ordinal))
                {
                    string file = resource.Substring(cyberpunk.Length);
                    Cyberpunk.Add(file.Substring(0, file.Length - 4), new BadgeAsset("cyberpunk." + file, CyberpunkBase + file));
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
            if (gameId == "stardew") return Stardew.TryGetValue(key, out asset) ? asset : null;
            if (gameId == "cyberpunk") return Cyberpunk.TryGetValue(key, out asset) ? asset : null;
            if (gameId == "dota2" && key == DotaLogoKey) return DotaLogo;
            if (gameId == "dota2") return Heroes.TryGetValue(key, out asset) ? asset : null;
            if (gameId == "cs2" || gameId == "csgo") return Maps.TryGetValue(key, out asset) ? asset : null;
            return null;
        }
    }
}
