using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace GamePresence
{
    internal sealed class FortniteSession
    {
        private sealed class Match
        {
            internal string Team, Phase;
            internal bool InMatch, Ended;
            internal DateTimeOffset Recorded, Fresh, Placement, RemainingAt, ResultAt;
            internal int Remaining;
            internal FortniteReplay Score;
        }

        private readonly List<Match> history = new List<Match>();
        private readonly DateTimeOffset enabled;
        internal readonly DateTimeOffset Start;
        private Match active, latest;
        private bool playback;
        private DateTimeOffset last;
        private static readonly Regex Playlist = new Regex(@"::OnRep_CurrentPlaylistInfo\(\)\s+PlaylistName is Playlist_(\w+)\b");
        private static readonly Regex Phase = new Regex(@"(?:NewPhase| Phase) = EAthenaGamePhase::(\w+)(?:\. PhaseStep = EAthenaGamePhaseStep::(\w+))?");
        private static readonly Regex Left = new Regex(@"WarnCountdownStartingSoon: Invoked with PlayersRemaining: (\d{1,3})\s*$");

        internal FortniteSession(DateTimeOffset start, DateTimeOffset enabledAt)
        {
            Start = start;
            enabled = enabledAt;
        }

        internal void ResetLive()
        {
            active = null;
            playback = false;
            last = default(DateTimeOffset);
        }

        private void Track(Match match)
        {
            if (latest == match) return;
            // Log rotation can repeat the last complete match. Keep its original record.
            if (match.Recorded != default(DateTimeOffset))
            {
                var found = history.Find(game => game.Recorded == match.Recorded);
                if (found != null)
                {
                    if (found.Placement == default(DateTimeOffset)) found.Placement = match.Placement;
                    return;
                }
            }
            history.Add(match);
            latest = match;
        }

        internal void Message(string text, DateTimeOffset at)
        {
            if (at < Start || at < last) return;
            last = at;
            if (text.StartsWith("LogDemo:", StringComparison.Ordinal) &&
                (text.Contains("::PlayReplay") || text.Contains("PlayDemo") || text.Contains("InitConnect")))
            {
                playback = true;
                active = null;
                return;
            }
            if (text.StartsWith("LogLoad: LoadMap:", StringComparison.Ordinal) ||
                text.StartsWith("LogExit:", StringComparison.Ordinal))
            {
                active = null;
                playback = text.IndexOf("replay", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (playback && !text.Contains("Frontend") && !Regex.IsMatch(text, @"LoadMap: \d+\.\d+\.\d+\.\d+:"));
                return;
            }
            if (playback) return;
            if (text.StartsWith("LogFort: PLAYLIST:", StringComparison.Ordinal) && text.Contains("::OnRep_CurrentPlaylistInfo"))
            {
                string name = Playlist.Match(text).Groups[1].Value;
                string team = name == "DefaultSolo" ? "Solo" : name == "DefaultDuo" ? "Duo" : null;
                if (team == null) active = null;
                else if (active == null || active.Team != team) active = new Match { Team = team };
                return;
            }
            if (active == null) return;
            if (text.StartsWith("LogDemo: UReplaySubsystem::RecordReplay:", StringComparison.Ordinal))
            {
                if (!active.Ended && active.Recorded == default(DateTimeOffset)) active.Recorded = at;
                return;
            }
            if (text.StartsWith("LogFortPostGamePlacementOverlay:", StringComparison.Ordinal) && text.Contains("::LocalPlacementChanged"))
            {
                if (active.InMatch && active.Placement == default(DateTimeOffset) && at >= enabled)
                {
                    active.Placement = at;
                    Track(active);
                }
                active.Ended = true;
                return;
            }
            if (text.StartsWith("LogDemo: StopDemo:", StringComparison.Ordinal))
            {
                active = null;
                return;
            }
            if (active.Ended) return;
            if (text.StartsWith("LogBattleRoyaleGamePhaseLogic:", StringComparison.Ordinal))
            {
                var phase = Phase.Match(text);
                string stage = phase.Groups[1].Value, step = phase.Groups[2].Value;
                if (stage == "EndGame" || stage == "PostGame") { active.Ended = true; return; }
                if (stage == "Warmup" && !active.InMatch) active.Phase = "Warmup";
                else if (stage == "Aircraft") active.Phase = "Bus";
                else if (stage == "SafeZones")
                    active.Phase = step == "StormShrinking" ? "Shrinking" :
                        step == "StormHolding" ? "Holding" : step == "StormForming" ? "Forming" : "Match";
                else return;
                active.InMatch = stage != "Warmup";
                active.Fresh = at;
                if (active.InMatch && at >= enabled) Track(active);
                return;
            }
            if (active.InMatch && text.StartsWith("LogFort: [FortAthenaMutator_FinalCountdown", StringComparison.Ordinal))
            {
                int count;
                if (int.TryParse(Left.Match(text).Groups[1].Value, out count) && count > 0 && count <= 100)
                {
                    active.Remaining = count;
                    active.RemainingAt = at;
                }
            }
        }

        private static bool Pending(Match game, DateTimeOffset now)
        {
            return game.Score == null && game.Recorded != default(DateTimeOffset) &&
                game.Placement != default(DateTimeOffset) && (now - game.Placement).TotalMinutes <= 30;
        }

        internal bool NeedsResult(DateTimeOffset now)
        {
            return history.Exists(game => Pending(game, now));
        }

        internal void Accept(List<FortniteReplay> results, DateTimeOffset now)
        {
            foreach (var game in history)
            {
                if (!Pending(game, now)) continue;
                FortniteReplay match = null;
                bool ambiguous = false;
                foreach (var item in results)
                {
                    if (Math.Abs((item.Start - game.Recorded).TotalSeconds) > 2 ||
                        Math.Abs((item.Start.AddMilliseconds(item.EventTime) - game.Placement).TotalSeconds) > 12) continue;
                    if (match != null && (item.Start != match.Start || item.Position != match.Position ||
                        item.Kills != match.Kills || item.Assists != match.Assists)) ambiguous = true;
                    match = item;
                }
                if (match == null || ambiguous) continue;
                game.Score = match;
                game.ResultAt = now;
            }
        }

        private static string Text(string key, params object[] values) { return FortniteText.Text(key, values); }

        internal GameActivity Card(DateTimeOffset now, bool playful, out string hint)
        {
            hint = Text("Waiting");
            if (playback) { hint = Text("Watching"); return null; }
            var card = new GameActivity { GameId = "fortnite", StartedAt = Start };
            if (active != null && !active.Ended && active.Phase != null &&
                (now - active.Fresh).TotalSeconds <= 120)
            {
                if (active.InMatch) Track(active);
                bool fresh = active.Remaining > 0 && (now - active.RemainingAt).TotalSeconds <= 5;
                card.IsInMatch = active.InMatch;
                FortniteText.Live(card, playful, active.Team, active.Phase, fresh ? active.Remaining : 0);
                hint = Text("Live");
                return card;
            }
            if (latest == null) return null;
            card.IsSnapshot = true;
            if (latest.Score != null && (now - latest.ResultAt).TotalSeconds <= 45)
            {
                FortniteText.Result(card, playful, latest.Team, latest.Score);
                hint = Text("Result");
                return card;
            }
            if (latest.Placement != default(DateTimeOffset) && latest.Score == null &&
                (now - latest.Placement).TotalSeconds <= 20)
            {
                card.Details = Strings.Get("GameOver");
                card.State = hint = Text("Checking");
                card.ArtworkKey = "Sunset";
                return card;
            }
            int games = 0, wins = 0, top = 0, kills = 0, streak = 0, best = 0;
            bool complete = true;
            foreach (var game in history)
            {
                var score = game.Score;
                if (score == null) { streak = 0; continue; }
                games++;
                if (score.Position == 1) { wins++; streak++; } else streak = 0;
                if (score.Position <= 10) top++;
                if (!score.Kills.HasValue) complete = false;
                else { kills += score.Kills.Value; best = Math.Max(best, score.Kills.Value); }
            }
            if (games == 0)
            {
                if (latest.Placement != default(DateTimeOffset)) hint = Text("NoResult");
                return null;
            }
            FortniteText.Session(card, playful, games, wins, games == history.Count ? streak : 0, top, best,
                complete ? (int?)kills : null);
            hint = Text("Session");
            return card;
        }
    }
}
