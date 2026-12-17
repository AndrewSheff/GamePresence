using System.Configuration;
using System.Globalization;

namespace GamePresence
{
    internal sealed class LocalSettings : ApplicationSettingsBase
    {
        internal const string DefaultId = "1582461934978990112";

        internal static bool ValidId(string id)
        {
            ulong value;
            return ulong.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value != 0;
        }

        internal string ResolveId(string gameId)
        {
            if (PreviewOnly || string.IsNullOrEmpty(ApplicationId)) return "";
            string preferred = null;
            switch (gameId)
            {
                case "fortnite": preferred = FortniteApplicationId; break;
                case "cyberpunk": preferred = CyberpunkApplicationId; break;
                case "stardew": preferred = StardewApplicationId; break;
                case "dota2": preferred = DotaApplicationId; break;
                case "cs2": preferred = Cs2ApplicationId; break;
                case "csgo": preferred = CsgoApplicationId; break;
                case "r6siege": preferred = SiegeApplicationId; break;
            }
            return ValidId(preferred) ? preferred : ApplicationId;
        }

        [UserScopedSetting, DefaultSettingValue("")]
        public string FortniteApplicationId
        {
            get { return (string)this["FortniteApplicationId"]; }
            set { this["FortniteApplicationId"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("True")]
        public bool FortnitePlayful
        {
            get { return (bool)this["FortnitePlayful"]; }
            set { this["FortnitePlayful"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("")]
        public string StardewApplicationId
        {
            get { return (string)this["StardewApplicationId"]; }
            set { this["StardewApplicationId"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("Perfection")]
        public FarmMetric StardewMetric
        {
            get { return (FarmMetric)this["StardewMetric"]; }
            set { this["StardewMetric"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("True")]
        public bool StardewPlayful
        {
            get { return (bool)this["StardewPlayful"]; }
            set { this["StardewPlayful"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("")]
        public string CyberpunkApplicationId
        {
            get { return (string)this["CyberpunkApplicationId"]; }
            set { this["CyberpunkApplicationId"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("Events")]
        public CyberpunkMode CyberpunkView
        {
            get { return (CyberpunkMode)this["CyberpunkView"]; }
            set { this["CyberpunkView"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("All")]
        public CardFeatures CyberpunkFeatures
        {
            get { return (CardFeatures)this["CyberpunkFeatures"]; }
            set { this["CyberpunkFeatures"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("auto")]
        public string Language
        {
            get { return (string)this["Language"]; }
            set { this["Language"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("False")]
        public bool PreviewOnly
        {
            get { return (bool)this["PreviewOnly"]; }
            set { this["PreviewOnly"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue(DefaultId)]
        public string ApplicationId
        {
            get { return (string)this["ApplicationId"]; }
            set { this["ApplicationId"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("")]
        public string CounterStrikeFolder
        {
            get { return (string)this["CounterStrikeFolder"]; }
            set { this["CounterStrikeFolder"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("")]
        public string DotaFolder
        {
            get { return (string)this["DotaFolder"]; }
            set { this["DotaFolder"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("Moments")]
        public DotaView DotaView
        {
            get { return (DotaView)this["DotaView"]; }
            set { this["DotaView"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("Participation")]
        public DotaMetric DotaMetric
        {
            get { return (DotaMetric)this["DotaMetric"]; }
            set { this["DotaMetric"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("False")]
        public bool DotaLogoFirst
        {
            get { return (bool)this["DotaLogoFirst"]; }
            set { this["DotaLogoFirst"] = value; }
        }

        [UserScopedSetting, DefaultSettingValue("False")]
        public bool DotaHideStats
        {
            get { return (bool)this["DotaHideStats"]; }
            set { this["DotaHideStats"] = value; }
        }

        internal DotaCardOptions DotaCard
        {
            get { return new DotaCardOptions { View = DotaView, Metric = DotaMetric, LogoFirst = DotaLogoFirst, HideStats = DotaHideStats }; }
            set
            {
                DotaView = value.View;
                DotaMetric = value.Metric;
                DotaLogoFirst = value.LogoFirst;
                DotaHideStats = value.HideStats;
            }
        }

        [UserScopedSetting, DefaultSettingValue("")]
        public string DotaApplicationId
        {
            get { return (string)this["DotaApplicationId"]; }
            set { this["DotaApplicationId"] = value; }
        }
        [UserScopedSetting, DefaultSettingValue("")]
        public string Cs2ApplicationId
        {
            get { return (string)this["Cs2ApplicationId"]; }
            set { this["Cs2ApplicationId"] = value; }
        }
        [UserScopedSetting, DefaultSettingValue("")]
        public string CsgoApplicationId
        {
            get { return (string)this["CsgoApplicationId"]; }
            set { this["CsgoApplicationId"] = value; }
        }
        [UserScopedSetting, DefaultSettingValue("")]
        public string SiegeApplicationId
        {
            get { return (string)this["SiegeApplicationId"]; }
            set { this["SiegeApplicationId"] = value; }
        }
    }
}
