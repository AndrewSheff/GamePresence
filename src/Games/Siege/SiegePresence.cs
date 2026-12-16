using System;
using System.ComponentModel;
using System.Diagnostics;

namespace GamePresence
{
    internal sealed class SiegePresence
    {
        private GameActivity current;
        private GameActivity lastRound;
        private GameActivity timedRound;
        private readonly SiegeReplayFeed replays = new SiegeReplayFeed();
        private int gamePid;
        private string replayFolder;

        internal GameActivity ReadActivity()
        {
            int sessionId;
            using (var current = Process.GetCurrentProcess())
                sessionId = current.SessionId;

            var candidates = Process.GetProcessesByName("RainbowSix");
            try
            {
                foreach (var game in candidates)
                {
                    try
                    {
                        if (game.SessionId != sessionId) continue;
                        DateTimeOffset? startedAt = null;
                        try { startedAt = game.StartTime.ToUniversalTime(); }
                        catch (Win32Exception) { /* A protected process can hide its start time. */ }
                        if (current == null || gamePid != game.Id || current.StartedAt != startedAt)
                        {
                            gamePid = game.Id;
                            lastRound = null;
                            replayFolder = SiegeReplayFeed.Locate(game);
                            current = new GameActivity
                            {
                                GameId = "r6siege",
                                State = Strings.Get("Running"),
                                StartedAt = startedAt
                            };
                        }
                        if (startedAt.HasValue)
                        {
                            var result = replays.Latest(replayFolder, gamePid, startedAt.Value, DateTimeOffset.UtcNow);
                            if (result != null)
                            {
                                if (lastRound != result)
                                {
                                    lastRound = result;
                                    timedRound = result.WithStartTime(startedAt.Value);
                                }
                                return timedRound;
                            }
                        }
                        return current;
                    }
                    catch (InvalidOperationException) { /* Process exited during the check. */ }
                }
                current = null;
                return null;
            }
            finally
            {
                foreach (var game in candidates) game.Dispose();
            }
        }
    }
}
