using System;
using System.Collections.Generic;
using System.Globalization;

namespace GamePresence
{
    [Flags]
    internal enum CardFeatures
    {
        Build = 1, Emblems = 2, Places = 4, Gigs = 8, Difficulty = 16,
        All = Build | Emblems | Places | Gigs | Difficulty
    }

    internal enum CyberpunkMode { Events, Session, Character }

    // Keep comparisons independent of the UI language. A save describes a point
    // in time, never the player's current position or a live game event.
    internal sealed class CyberpunkSession
    {
        internal const int MaxAgeMinutes = 15;
        private CyberpunkSave first, last;
        private int? initialGigs;
        private enum Moment { None, Route, Gig, Cred, Level, Hours, Legend }
        private Moment moment;
        private CyberpunkSave before, after;

        internal static string Build(int[] stats)
        {
            if (stats == null) return "v";
            int[] order = { 0, 1, 2, 3, 4 };
            Array.Sort(order, (a, b) => stats[b].CompareTo(stats[a]));
            int a1 = order[0], a2 = order[1];
            if (stats[a1] >= 15 && stats[a1] - stats[a2] >= 4) return a1.ToString(CultureInfo.InvariantCulture);
            if (stats[a2] >= 15 && stats[a2] - stats[order[2]] >= 4)
                return Math.Min(a1, a2).ToString(CultureInfo.InvariantCulture) + Math.Max(a1, a2).ToString(CultureInfo.InvariantCulture);
            return "v";
        }

        private bool ResetNeeded(CyberpunkSave save)
        {
            return last == null || last.Run != save.Run || save.PlaySeconds < last.PlaySeconds ||
                save.Level < last.Level || save.Cred < last.Cred ||
                (last.Gigs != null && save.Gigs != null && !save.Gigs.IsSupersetOf(last.Gigs));
        }

        private bool Active(DateTimeOffset now)
        {
            return moment != Moment.None && now >= after.SavedAt && now < after.SavedAt.AddSeconds(90);
        }

        internal void Accept(CyberpunkSave save)
        {
            if (last != null && save.SavedAt < last.SavedAt) return;
            if (ResetNeeded(save))
            {
                first = last = save;
                initialGigs = save.Gigs == null ? (int?)null : save.Gigs.Count;
                before = after = null;
                moment = Moment.None;
                return;
            }

            Moment next = Moment.None;
            if (last.Cred < 50 && save.Cred == 50) next = Moment.Legend;
            else if (last.PlaySeconds < 360000 && save.PlaySeconds >= 360000) next = Moment.Hours;
            else if (last.Level < save.Level) next = Moment.Level;
            else if (last.Cred < save.Cred) next = Moment.Cred;
            else if (last.Gigs != null && save.Gigs != null && save.Gigs.Count > last.Gigs.Count) next = Moment.Gig;
            else if (last.District != null && save.District != null && last.District != save.District) next = Moment.Route;

            if (last.Gigs == null || save.Gigs == null) initialGigs = save.Gigs == null ? (int?)null : save.Gigs.Count;
            if (!Active(save.SavedAt) || next >= moment ||
                (moment == Moment.Gig && save.Gigs == null) || (moment == Moment.Route && save.District == null))
            {
                moment = next;
                before = last;
                after = save;
            }
            last = save;
        }

        private static string T(string key) { return Strings.Get(key); }

        private string EventLine(Moment visible, out string emblem)
        {
            emblem = null;
            switch (visible)
            {
                case Moment.Legend: emblem = "legend"; return T("CpLegend");
                case Moment.Hours: emblem = "hours"; return T("CpCentury");
                case Moment.Level:
                    emblem = "level";
                    return T("CpLevel") + before.Level + " → " + after.Level;
                case Moment.Cred:
                    emblem = "cred";
                    return T("CpRep") + before.Cred + " → " + after.Cred;
                case Moment.Gig:
                    int count = after.Gigs.Count - initialGigs.Value;
                    emblem = count == 1 ? "gig" : "gigs";
                    if (count == 1) return T("CpOneGig");
                    string plural = count % 10 == 1 && count % 100 != 11 ? "CpGigSingle" :
                        count % 10 >= 2 && count % 10 <= 4 && (count % 100 < 12 || count % 100 > 14) ? "CpGigFew" : "CpGigMany";
                    return count + T(plural);
                case Moment.Route: return T("CpSaves") + T(before.District) + " → " + T(after.District);
                default: return null;
            }
        }

        private string Gains(string fallback, bool gigs)
        {
            var changes = new List<string>();
            if (last.Level > first.Level) changes.Add("+" + (last.Level - first.Level) + T("CpLvlGain"));
            if (last.Cred > first.Cred) changes.Add("+" + (last.Cred - first.Cred) + T("CpCredGain"));
            if (gigs && last.Gigs != null && last.Gigs.Count > initialGigs)
            {
                int count = last.Gigs.Count - initialGigs.Value;
                changes.Add("+" + count + T(count == 1 ? "CpSingleGigGain" : "CpGigGain"));
            }
            return changes.Count > 0 ? T("CpSession") + string.Join(" · ", changes) : fallback;
        }

        internal GameActivity Card(DateTimeOffset started, DateTimeOffset now, CyberpunkMode mode, CardFeatures features)
        {
            if (last == null || last.SavedAt < started || last.SavedAt > now ||
                now >= last.SavedAt.AddMinutes(MaxAgeMinutes)) return null;
            bool places = features.HasFlag(CardFeatures.Places) && last.District != null;
            bool gigs = features.HasFlag(CardFeatures.Gigs);
            bool difficulty = features.HasFlag(CardFeatures.Difficulty) && last.Difficulty != null;
            bool build = features.HasFlag(CardFeatures.Build);
            string code = build ? Build(last.Stats) : "v";
            string title = code == "v" ? T(last.Origin) : T("CpBuild" + code);
            string rep = T("CpRep") + last.Cred;
            string duration = last.PlaySeconds < 3600 ? (int)(last.PlaySeconds / 60) + T("CpMinutes") :
                (int)(last.PlaySeconds / 3600) + T("CpHours");
            string saved = places ? T("CpSave") + " · " + T(last.District) : rep;
            var info = new List<string> { T("CpSave") };
            if (places) info.Add(T(last.District));
            info.Add(T(last.Origin));
            info.Add(duration);
            info.Add(T("CpShortRep") + last.Cred);
            if (difficulty) info.Add(T(last.Difficulty));
            var stats = new List<string>();
            if (code != "v")
                foreach (char index in code) stats.Add(T("CpAttr" + index) + " " + last.Stats[index - '0']);

            Moment visible = mode == CyberpunkMode.Events && Active(now) ? moment : Moment.None;
            if ((visible == Moment.Route && !places) || (visible == Moment.Gig && !gigs)) visible = Moment.None;
            string emblem;
            string state = EventLine(visible, out emblem);
            if (mode == CyberpunkMode.Character) state = rep + " · " + duration;
            else if (mode == CyberpunkMode.Session) state = Gains(saved, gigs);
            else if (state == null) state = difficulty && last.Difficulty == "CpVeryHard" ?
                T("CpEdge") + T(last.Difficulty) : saved;

            return new GameActivity {
                GameId = "cyberpunk", StartedAt = started, IsSnapshot = true,
                Details = title + (visible == Moment.Level ? "" : " · " + T("CpLv") + last.Level),
                State = state, IconHint = string.Join(" · ", info),
                ArtworkKey = emblem != null && features.HasFlag(CardFeatures.Emblems) ? "event-" + emblem : null,
                BadgeKey = build ? "build-" + code : null,
                BadgeHint = !build ? null : stats.Count > 0 ? string.Join(" + ", stats) : T(last.Origin)
            };
        }
    }
}
