using System;
using System.Configuration;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GamePresence
{
    internal sealed partial class MainWindow : AppWindow
    {
        private readonly LocalSettings settings = new LocalSettings();
        private GameActivity[] examples;
        private readonly string pipePrefix;
        private readonly Func<GameActivity> readSiege;
        private readonly Func<string, string, string> findRoot;
        internal static readonly string[] Sources = { null, "dota2", "cs2", "csgo", "r6siege", "cyberpunk", "stardew", "fortnite" };
        private int sourceIndex;
        private GameMonitor monitor;
        private CyberpunkPresence cyberpunk;
        private StardewPresence stardew;
        private FortnitePresence fortnite;
        private GameReport report;
        private DiscordSession session;
        private string connectedId;
        private string status;
        private Task disconnect;
        private Task shutdown;
        private bool enabled;
        private bool closing;
        private bool canClose;
        private bool defaultsOnly;
        private bool Demo { get { return sourceIndex >= Sources.Length; } }
        private string Source { get { return Demo ? examples[sourceIndex - Sources.Length].GameId : Sources[sourceIndex]; } }

        internal MainWindow(string pipePrefix = "discord-ipc-",
            Func<GameActivity> readSiegeActivity = null, Func<string, string, string> findRoot = null)
        {
            this.pipePrefix = pipePrefix;
            readSiege = readSiegeActivity;
            this.findRoot = findRoot ?? ValveGsiConfig.FindRoot;
            try { settings.Reload(); settings.ResolveId("dota2"); }
            catch (ConfigurationErrorsException) { defaultsOnly = true; }
            ApplyLanguage();
            BuildWindow();
            UpdateView();
        }

        private void ApplyLanguage()
        {
            Strings.Use(defaultsOnly ? "auto" : settings.Language);
            examples = defaultsOnly ? DemoCards.Create() : DemoCards.CreateFor(settings.CyberpunkView, settings.CyberpunkFeatures,
                settings.StardewMetric, settings.StardewPlayful, settings.DotaCard);
            options.AccessibleName = Strings.Get("Settings");
            hints.SetToolTip(options, options.AccessibleName);
            hints.SetToolTip(this, "");
            activationNote = null;
        }

        private void StartActivity()
        {
            if (enabled || closing || shutdown != null) return;
            enabled = true;
            RefreshDotaOptions();
            status = Strings.Get("Connecting");
            if (Demo)
            {
                report = new GameReport { Activity = examples[sourceIndex - Sources.Length] };
            }
            else
            {
                if (Source == null || Source == "cyberpunk")
                {
                    if (cyberpunk == null) cyberpunk = new CyberpunkPresence();
                    cyberpunk.Mode = defaultsOnly ? CyberpunkMode.Events : settings.CyberpunkView;
                    cyberpunk.Features = defaultsOnly ? CardFeatures.All : settings.CyberpunkFeatures;
                }
                if (Source == null || Source == "stardew")
                {
                    if (stardew == null) stardew = new StardewPresence();
                    stardew.Metric = defaultsOnly ? FarmMetric.Perfection : settings.StardewMetric;
                    stardew.Playful = defaultsOnly || settings.StardewPlayful;
                }
                var run = new GameMonitor(Source, defaultsOnly ? null : settings.CounterStrikeFolder,
                    defaultsOnly ? null : settings.DotaFolder, readSiege ?? new SiegePresence().ReadActivity, findRoot, cyberpunk, stardew,
                    defaultsOnly ? new DotaCardOptions() : settings.DotaCard);
                if (Source == null || Source == "fortnite")
                {
                    if (fortnite == null) fortnite = new FortnitePresence(null);
                    fortnite.Playful = defaultsOnly || settings.FortnitePlayful;
                    run.Fortnite = fortnite;
                }
                monitor = run;
                run.Start(new Progress<GameReport>(data =>
                {
                    if (monitor != run || !enabled) return;
                    report = data;
                    SyncDiscord();
                    UpdateView();
                }));
            }
            SyncDiscord();
            UpdateView();
        }

        private void SyncDiscord()
        {
            if (!enabled || disconnect != null) return;
            var activity = report == null ? null : report.Activity;
            string id = defaultsOnly ? LocalSettings.DefaultId :
                settings.ResolveId(activity == null ? Source : activity.GameId);
            if (session != null && id != connectedId)
            {
                SwitchDiscord();
                return;
            }
            if (string.IsNullOrEmpty(id)) { status = Strings.Get("PreviewLocal"); return; }
            if (session == null)
            {
                connectedId = id;
                status = Strings.Get("Connecting");
                session = new DiscordSession(id, message =>
                {
                    status = message;
                    UpdateView();
                }, pipePrefix);
                session.Start(activity);
            }
            else session.Select(activity);
        }

        // Drain the old connection first. Reports received during the change
        // replace the pending card before we open the next connection.
        private async void SwitchDiscord()
        {
            var previous = session;
            session = null;
            disconnect = previous.StopAsync();
            await disconnect;
            disconnect = null;
            if (enabled) SyncDiscord();
        }

        private async Task StopActivityAsync()
        {
            if (shutdown != null) { await shutdown; return; }
            if (!enabled) return;
            enabled = false;
            if (activationCancel != null) activationCancel.Cancel();
            report = null;
            var run = monitor;
            monitor = null;
            cyberpunk = null;
            stardew = null;
            fortnite = null;
            var previous = session;
            session = null;
            status = Strings.Get("Disconnecting");
            Task gameStop = run == null ? Task.CompletedTask : run.StopAsync();
            Task discordStop = previous == null ? disconnect ?? Task.CompletedTask : previous.StopAsync();
            shutdown = Task.WhenAll(gameStop, discordStop);
            UpdateView();
            try { await shutdown; }
            finally
            {
                shutdown = null;
                status = null;
                UpdateView();
            }
        }

        private async void OpenSettings(object sender, EventArgs args)
        {
            if (defaultsOnly)
            {
                MessageBox.Show(this, Strings.Get("SettingsUnavailable"), Text);
                return;
            }
            using (var dialog = new SettingsDialog(settings, examples, sourceIndex))
            {
                dialog.Farm = report == null ? null : report.Farm;
                if (dialog.ShowDialog(this) != DialogResult.OK || !dialog.HasChanges) return;
                bool restart = enabled;
                var savedSession = cyberpunk;
                var farm = stardew;
                var island = fortnite;
                if (restart) await StopActivityAsync();
                sourceIndex = dialog.SourceIndex;
                ApplyLanguage();
                if (restart)
                {
                    if (!Demo && (Source == null || Source == "cyberpunk")) cyberpunk = savedSession;
                    if (!Demo && (Source == null || Source == "stardew")) stardew = farm;
                    if (!Demo && (Source == null || Source == "fortnite")) fortnite = island;
                    StartActivity();
                }
                else UpdateView();
            }
        }

        protected override async void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (canClose || (!enabled && shutdown == null && activation == null)) return;
            e.Cancel = true;
            if (closing) return;
            closing = true;
            if (activationCancel != null) activationCancel.Cancel();
            if (activation != null) await activation;
            await StopActivityAsync();
            canClose = true;
            BeginInvoke(new Action(Close));
        }
    }
}
