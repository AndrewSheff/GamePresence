using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace GamePresence
{
    internal sealed class GameReport
    {
        internal GameActivity Activity;
        internal string Hint;
        internal string CyberpunkHint;
        internal string StardewHint;
        internal string FortniteHint;
        internal StardewCard Farm;
        internal string DotaRoot;
        internal bool DotaRunning;
        internal bool? DotaFlag;
        internal readonly Dictionary<string, string> Problems = new Dictionary<string, string>();
        internal readonly HashSet<string> Ready = new HashSet<string>();
    }

    // Each enabled interval owns its listeners and config mutexes on one worker.
    // Only completed snapshots cross to the window, which owns the Discord session.
    internal sealed class GameMonitor
    {
        private readonly string selected;
        private readonly string csFolder;
        private readonly string dotaFolder;
        private readonly Func<string, string, string> findRoot;
        private readonly Func<GameActivity> readSiege;
        private readonly CyberpunkPresence cyberpunk;
        private readonly StardewPresence stardew;
        internal FortnitePresence Fortnite;
        private readonly DotaCardOptions dotaCard;
        private delegate GameActivity ReadSnapshot(CancellationToken token, out string hint);
        private readonly CancellationTokenSource stop = new CancellationTokenSource();
        private readonly Dictionary<string, ValveGsiPresence> sources = new Dictionary<string, ValveGsiPresence>();
        private readonly Dictionary<string, string> problems = new Dictionary<string, string>();
        private string dotaRoot;
        private int dotaPid;
        private bool? dotaFlag;
        private string previous;
        private Task worker;

        internal GameMonitor(string selected, string csFolder, string dotaFolder,
            Func<GameActivity> readSiege, Func<string, string, string> findRoot, CyberpunkPresence cyberpunk, StardewPresence stardew,
            DotaCardOptions dotaCard)
        {
            this.selected = selected;
            this.csFolder = csFolder;
            this.dotaFolder = dotaFolder;
            this.readSiege = readSiege;
            this.findRoot = findRoot;
            this.cyberpunk = cyberpunk;
            this.stardew = stardew;
            this.dotaCard = dotaCard;
        }

        internal void Start(IProgress<GameReport> output)
        {
            worker = Task.Factory.StartNew(() => Run(output), CancellationToken.None,
                TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }

        internal async Task StopAsync()
        {
            stop.Cancel();
            try { await worker; }
            finally { stop.Dispose(); }
        }

        private void Run(IProgress<GameReport> output)
        {
            try
            {
                Prepare("cs2", csFolder);
                Prepare("dota2", dotaFolder);
                Prepare("csgo", csFolder);
                while (!stop.IsCancellationRequested)
                {
                    output.Report(Scan());
                    if (stop.Token.WaitHandle.WaitOne(2500)) break;
                }
            }
            finally
            {
                foreach (var source in sources.Values) source.Dispose();
            }
        }

        private void Prepare(string gameId, string manual)
        {
            if ((selected != null && selected != gameId) || stop.IsCancellationRequested) return;
            try
            {
                string root = findRoot(gameId, manual);
                if (root == null && !string.IsNullOrWhiteSpace(manual))
                    problems[gameId] = Strings.Get("CheckFolder");
                if (root == null || stop.IsCancellationRequested) return;
                sources.Add(gameId, new ValveGsiPresence(gameId, root, dotaCard));
                if (gameId == "dota2") dotaRoot = root;
            }
            catch (UnauthorizedAccessException) { problems[gameId] = Strings.Get("FolderDenied"); }
            catch (IOException ex) { problems[gameId] = ex.Message; }
            catch (Win32Exception) { problems[gameId] = Strings.Get("GameConnectionFailed"); }
            catch (ArgumentException) { problems[gameId] = Strings.Get("CheckFolder"); }
            catch (NotSupportedException) { problems[gameId] = Strings.Get("LocalFolder"); }
            catch (System.Security.SecurityException) { problems[gameId] = Strings.Get("FolderDenied"); }
        }

        private GameReport Scan()
        {
            var report = new GameReport { DotaRoot = dotaRoot };
            foreach (var problem in problems) report.Problems.Add(problem.Key, problem.Value);
            foreach (var source in sources)
            {
                if (stop.IsCancellationRequested) return report;
                string id = source.Key;
                try
                {
                    if (source.Value.Failed)
                    {
                        report.Problems[id] = Strings.Get("RestartApp");
                        continue;
                    }
                    string hint;
                    var activity = source.Value.ReadActivity(out hint);
                    report.Ready.Add(id);
                    if (id == "dota2")
                    {
                        int pid = source.Value.ProcessId;
                        if (dotaPid != pid)
                        {
                            dotaPid = pid;
                            dotaFlag = pid == 0 ? null : DotaOptions.RunningWithFlag(pid);
                        }
                        report.DotaRunning = activity != null;
                        // Fresh Dota telemetry also confirms the integration when
                        // Windows hides launch arguments for the running client.
                        if (!dotaFlag.HasValue && activity != null && hint == null) dotaFlag = true;
                        report.DotaFlag = dotaFlag;
                    }
                    Consider(report, activity, hint, previous);
                }
                catch (Win32Exception) { report.Problems[id] = Strings.Get("GameCheckFailed"); }
                catch (InvalidOperationException) { report.Problems[id] = Strings.Get("GameCheckFailed"); }
            }
            if (selected == null || selected == "r6siege")
            {
                try { Consider(report, readSiege(), null, previous); }
                catch (Win32Exception) { report.Problems["r6siege"] = Strings.Get("GameCheckFailed"); }
                catch (InvalidOperationException) { report.Problems["r6siege"] = Strings.Get("GameCheckFailed"); }
                catch (IOException) { report.Problems["r6siege"] = Strings.Get("ReplayFailed"); }
            }
            if (cyberpunk != null) ScanFiles(report, "cyberpunk", cyberpunk.ReadActivity, out report.CyberpunkHint);
            if (stardew != null)
            {
                ScanFiles(report, "stardew", stardew.ReadActivity, out report.StardewHint);
                if (report.Activity != null && report.Activity.GameId == "stardew") report.Farm = stardew.Current;
            }
            if (Fortnite != null) ScanFiles(report, "fortnite", Fortnite.ReadActivity, out report.FortniteHint);
            previous = report.Activity == null ? null : report.Activity.GameId;
            return report;
        }

        private void ScanFiles(GameReport report, string id, ReadSnapshot read, out string hint)
        {
            hint = null;
            if ((selected != null && selected != id) || stop.IsCancellationRequested) return;
            try { Consider(report, read(stop.Token, out hint), null, previous); }
            catch (OperationCanceledException) { if (!stop.IsCancellationRequested) throw; }
            catch (IOException) { report.Problems[id] = Strings.Get(id == "fortnite" ? "FnReadError" : "CpReadError"); }
            catch (UnauthorizedAccessException) { report.Problems[id] = Strings.Get("FolderDenied"); }
            catch (System.Security.SecurityException) { report.Problems[id] = Strings.Get("FolderDenied"); }
            catch (ArgumentException) { report.Problems[id] = Strings.Get(id == "fortnite" ? "FnReadError" : "CpReadError"); }
            catch (NotSupportedException) { report.Problems[id] = Strings.Get("LocalFolder"); }
            catch (Win32Exception) { report.Problems[id] = Strings.Get("GameCheckFailed"); }
            catch (InvalidOperationException) { report.Problems[id] = Strings.Get("GameCheckFailed"); }
        }

        internal static void Consider(GameReport report, GameActivity candidate, string hint, string previous)
        {
            if (candidate == null) return;
            var current = report.Activity;
            if (current != null)
            {
                // Live match, then a fresh saved snapshot, then a running game.
                int rank = current.IsInMatch ? 2 : current.IsSnapshot ? 1 : 0;
                int next = candidate.IsInMatch ? 2 : candidate.IsSnapshot ? 1 : 0;
                if (rank > next || (rank == next && previous != candidate.GameId)) return;
            }
            report.Activity = candidate;
            report.Hint = hint;
        }
    }
}
