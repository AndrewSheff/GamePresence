using System;

namespace GamePresence
{
    internal sealed class GameActivity
    {
        public string GameId { get; set; }
        public string Details { get; set; }
        public string State { get; set; }
        public string IconHint { get; set; }
        public string BadgeKey { get; set; }
        public string BadgeHint { get; set; }
        public bool IsSnapshot { get; set; }
        public string ArtworkKey { get; set; }
        public bool IsInMatch { get; set; }
        public DateTimeOffset? StartedAt { get; set; }

        internal bool SameCard(GameActivity other)
        {
            return other != null && GameId == other.GameId && Details == other.Details && State == other.State &&
                ArtworkKey == other.ArtworkKey && IconHint == other.IconHint && BadgeKey == other.BadgeKey && BadgeHint == other.BadgeHint;
        }

        internal GameActivity WithStartTime(DateTimeOffset start)
        {
            if (StartedAt == start) return this;
            var activity = (GameActivity)MemberwiseClone();
            activity.StartedAt = start;
            return activity;
        }

        internal string GameName
        {
            get
            {
                switch (GameId)
                {
                    case "fortnite": return "Fortnite";
                    case "cyberpunk": return "Cyberpunk 2077";
                    case "stardew": return "Stardew Valley";
                    case "dota2": return "Dota 2";
                    case "cs2": return "Counter-Strike 2";
                    case "csgo": return "Counter-Strike: Global Offensive";
                    case "r6siege": return "Rainbow Six Siege";
                    default: return null;
                }
            }
        }

        public override string ToString()
        {
            return Strings.Get("DemoPrefix") + GameName;
        }

        internal BadgeAsset Badge
        {
            get { return BadgeAsset.Find(GameId, BadgeKey); }
        }

        internal BadgeAsset Artwork
        {
            get { return BadgeAsset.Find(GameId, ArtworkKey); }
        }

        internal string GameIconUrl
        {
            get
            {
                switch (GameId)
                {
                    case "fortnite": return "https://cdn1.epicgames.com/item/fn/FN_Logo_512x512_1024x1024-0a19a924e7f61249ab0c76569abfdc31";
                    case "stardew": return Artwork == null ? null : Artwork.Url;
                    case "cyberpunk": return Artwork == null ?
                        "https://avatars.akamai.steamstatic.com/6897c3848f3e0350d512f59d5bae174a1e3739f9_full.jpg" : Artwork.Url;
                    case "dota2": return (Artwork ?? BadgeAsset.DotaLogo).Url;
                    case "cs2": case "csgo": return "https://avatars.akamai.steamstatic.com/8dbc71957312bbd3baea65848b545be9eae2a355_full.jpg";
                    case "r6siege": return "https://avatars.akamai.steamstatic.com/624745d333ac54aedb1ee911013e2edb7722550e_full.jpg";
                    default: return null;
                }
            }
        }
    }
}
