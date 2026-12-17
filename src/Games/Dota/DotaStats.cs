using System;
using System.Collections.Generic;
using System.Globalization;

namespace GamePresence
{
    internal enum DotaView { Moments, Stats, Classic }
    internal enum DotaMetric { Participation, LastHits, Economy }

    internal struct DotaCardOptions
    {
        internal DotaView View;
        internal DotaMetric Metric;
        internal bool LogoFirst;
        internal bool HideStats;
    }

    internal sealed class DotaStats
    {
        internal readonly string Team;
        internal readonly int? Kills, Deaths, Assists, Own, Other, Seconds, LastHits, Denies, Streak;
        private readonly int? gpm, xpm;

        internal DotaStats(Dictionary<string, object> player, string team, int? radiant, int? dire, int? seconds)
        {
            Team = team;
            Seconds = seconds;
            if (team == "radiant") { Own = radiant; Other = dire; }
            if (team == "dire") { Own = dire; Other = radiant; }
            Kills = GsiFields.Number(player, "kills");
            Deaths = GsiFields.Number(player, "deaths");
            Assists = GsiFields.Number(player, "assists");
            LastHits = GsiFields.Number(player, "last_hits");
            Denies = GsiFields.Number(player, "denies");
            Streak = GsiFields.Number(player, "kill_streak");
            gpm = GsiFields.Number(player, "gpm");
            xpm = GsiFields.Number(player, "xpm");
        }

        internal bool Complete { get { return Kills.HasValue && Deaths.HasValue && Assists.HasValue; } }
        internal bool Consistent
        {
            get { return Complete && (long)Kills + Assists <= Own && Deaths <= Other; }
        }

        internal string Metric(DotaMetric metric)
        {
            switch (metric)
            {
                case DotaMetric.Participation:
                    if (!Consistent || Own <= 0) return null;
                    int percent = (int)(((Kills.Value + Assists.Value) * 100L + Own.Value / 2) / Own.Value);
                    return string.Format(CultureInfo.InvariantCulture, Strings.Get("DotaShare"), percent);
                case DotaMetric.LastHits:
                    if (LastHits.HasValue && Denies.HasValue) return LastHits + "/" + Denies + " LH/DN";
                    if (LastHits.HasValue) return LastHits + " LH";
                    if (Denies.HasValue) return Denies + " DN";
                    return null;
                case DotaMetric.Economy:
                    return gpm.HasValue ? gpm + " GPM" : null;
                default: return null;
            }
        }

        internal string Highlights()
        {
            var list = new List<string>();
            string share = Metric(DotaMetric.Participation);
            if (share != null) list.Add(share);
            if (Streak >= 2 && Streak <= Kills)
                list.Add(string.Format(CultureInfo.InvariantCulture, Strings.Get("DotaStreak"), Streak));
            return list.Count == 0 ? null : string.Join(" · ", list);
        }

        internal string Economy()
        {
            var list = new List<string>();
            if (LastHits.HasValue) list.Add(LastHits + " LH");
            if (Denies.HasValue) list.Add(Denies + " DN");
            if (gpm.HasValue) list.Add(gpm + " GPM");
            if (xpm.HasValue) list.Add(xpm + " XPM");
            return list.Count == 0 ? null : string.Join(" · ", list);
        }
    }
}
