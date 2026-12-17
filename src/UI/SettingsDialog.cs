using System;
using System.ComponentModel;
using System.Configuration;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace GamePresence
{
    internal sealed class SettingsDialog : AppWindow
    {
        private readonly ComboBox source;
        private readonly ComboBox language;
        private static readonly string[] Languages = { "auto", "ru", "en" };
        private readonly ComboBox identity;
        private readonly CheckBox preview;
        private readonly TextBox appId;
        private readonly string[] ids;
        private readonly string[] folders;
        private readonly LocalSettings settings;
        private readonly int originalSource;
        private readonly string[] names = { Strings.Get("AllGames"), "Dota 2", "Counter-Strike 2", "CS:GO Legacy", "Rainbow Six Siege", "Cyberpunk 2077", "Stardew Valley" };
        private readonly string[] keys = { "ApplicationId", "DotaApplicationId", "Cs2ApplicationId", "CsgoApplicationId", "SiegeApplicationId", "CyberpunkApplicationId", "StardewApplicationId" };
        private FarmMetric farmMetric;
        private bool farmPlayful;
        internal StardewCard Farm;
        private CyberpunkMode mode;
        private CardFeatures features;
        private int previousId;
        internal int SourceIndex { get { return source.SelectedIndex; } }
        internal bool HasChanges { get; private set; }

        internal SettingsDialog(LocalSettings settings, GameActivity[] demos, int selection)
        {
            this.settings = settings;
            originalSource = selection;
            Text = Strings.Get("SettingsTitle");
            ClientSize = new Size(Px(472), Px(481));
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = ShowInTaskbar = false;
            ShowIcon = false;
            Section(Strings.Get("SessionGame"), 16, 18, 232);
            Section(Strings.Get("Language"), 16, 261, 191);
            source = DropDown(Strings.Get("ChooseGame"), 20, 45, 233);
            source.Items.Add(Strings.Get("Detect"));
            for (int i = 1; i < names.Length; ++i) source.Items.Add(names[i]);
            source.Items.AddRange(demos);
            source.SelectedIndex = selection;
            language = DropDown(Strings.Get("Language"), 263, 45, 189);
            language.Items.AddRange(new[] { Strings.Get("SystemLanguage"), "Русский", "English" });
            language.SelectedIndex = Math.Max(0, Array.IndexOf(Languages, settings.Language));
            preview = Place(new CheckBox { Text = Strings.Get("PreviewOption"),
                Checked = settings.PreviewOnly || string.IsNullOrEmpty(settings.ApplicationId) }, 22, 83, 430, 27);
            Section(Strings.Get("Folders"), 125);
            folders = new[] { settings.DotaFolder, settings.CounterStrikeFolder };
            FolderRow(0, "Dota 2", 154);
            FolderRow(1, "Counter-Strike", 193);

            Section(Strings.Get("VoiceIcon"), 245);
            ids = Array.ConvertAll(keys, k => (string)settings[k]);
            if (string.IsNullOrEmpty(ids[0])) ids[0] = LocalSettings.DefaultId;
            identity = DropDown(Strings.Get("DiscordApp"), 20, 277, 189);
            identity.Items.AddRange(names);
            identity.SelectedIndex = 0;
            var field = Place(new Panel { BackColor = Surface }, 218, 277, 234, 32);
            field.Controls.Add(new Label { Text = "App ID", ForeColor = Muted, TextAlign = ContentAlignment.MiddleLeft,
                Bounds = Box(8, 0, 49, 32) });
            appId = new TextBox { MaxLength = 20, BackColor = Surface, ForeColor = Fore, BorderStyle = BorderStyle.None,
                Text = ids[0], AccessibleName = "Application ID", Bounds = Box(62, 7, 168, 24) };
            field.Controls.Add(appId);
            identity.SelectedIndexChanged += delegate
            {
                ids[previousId] = appId.Text.Trim();
                previousId = identity.SelectedIndex;
                appId.Text = ids[previousId];
            };
            var portal = Place(new LinkLabel { LinkColor = Accent, ActiveLinkColor = Fore, LinkBehavior = LinkBehavior.HoverUnderline,
                Text = Strings.Get("Portal"), AutoSize = true }, 18, 321, 240, 24);
            portal.LinkClicked += OpenPortal;
            var reset = Place(new LinkLabel { LinkColor = Accent, ActiveLinkColor = Fore, LinkBehavior = LinkBehavior.HoverUnderline,
                Text = Strings.Get("Reset"), TextAlign = ContentAlignment.TopRight }, 333, 321, 122, 24);
            reset.LinkClicked += delegate { appId.Text = previousId == 0 ? LocalSettings.DefaultId : ""; };
            Place(new Panel { BackColor = Border }, 20, 357, 432, 1);
            mode = settings.CyberpunkView;
            features = settings.CyberpunkFeatures;
            var customize = Place(new ActionButton("Cyberpunk 2077", "\uE9E9") { ForeColor = Accent }, 19, 371, 213, 39);
            customize.AccessibleName = Strings.Get("CpSettings");
            customize.Click += delegate
            {
                using (var dialog = new CyberpunkDialog(mode, features))
                {
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    mode = dialog.Mode;
                    features = dialog.Features;
                }
            };
            farmMetric = settings.StardewMetric;
            farmPlayful = settings.StardewPlayful;
            var farm = Place(new ActionButton("Stardew Valley", "\uE9E9") { ForeColor = Accent }, 240, 371, 213, 39);
            farm.AccessibleName = Strings.Get("SvSettings");
            farm.Click += delegate
            {
                using (var dialog = new StardewDialog(farmMetric, farmPlayful))
                {
                    if (Farm != null) dialog.ShowSave(Farm);
                    if (dialog.ShowDialog(this) != DialogResult.OK) return;
                    farmMetric = dialog.Metric;
                    farmPlayful = dialog.Playful;
                }
            };
            CancelButton = Place(new ActionButton(Strings.Get("Cancel"), null) { DialogResult = DialogResult.Cancel }, 208, 424, 106, 39);
            var save = Place(new ActionButton(Strings.Get("Save"), null, true), 321, 424, 132, 39);
            save.Click += SaveSettings;
            AcceptButton = save;
        }

        private void Section(string text, int y, int x = 18, int width = 436)
        {
            Place(new Label { Text = text, Font = new Font("Segoe UI Semibold", 11) }, x, y, width, 25);
        }

        private void FolderRow(int index, string name, int y)
        {
            Place(new Label { Text = name, TextAlign = ContentAlignment.MiddleLeft }, 18, y, 130, 32);
            var auto = Place(new ActionButton(Strings.Get("Auto"), null), 266, y, 73, 32);
            var choose = Place(new ActionButton(Strings.Get("Browse"), null), 345, y, 108, 32);
            var hint = Place(new Label { TextAlign = ContentAlignment.MiddleLeft, ForeColor = Muted }, 153, y, 100, 32);
            Action refresh = delegate
            {
                bool manual = !string.IsNullOrEmpty(folders[index]);
                auto.Visible = manual;
                hint.Text = manual ? Strings.Get("Manual") : Strings.Get("SteamFolder");
            };
            refresh();
            auto.Click += delegate { folders[index] = ""; refresh(); };
            choose.Click += delegate
            {
                using (var browser = new FolderBrowserDialog { Description = Strings.Get("InstallFolder") + name,
                    SelectedPath = folders[index], ShowNewFolderButton = false })
                {
                    if (browser.ShowDialog(this) != DialogResult.OK) return;
                    string path = browser.SelectedPath;
                    bool valid = index == 0 ? ValveGsiConfig.CfgIn(path, "dota2") != null :
                        ValveGsiConfig.CfgIn(path, "cs2") != null || ValveGsiConfig.CfgIn(path, "csgo") != null;
                    if (!valid) { MessageBox.Show(this, Strings.Get("ChooseRoot") + name + ".", Text); return; }
                    folders[index] = path;
                    refresh();
                }
            };
        }

        private void OpenPortal(object sender, LinkLabelLinkClickedEventArgs args)
        {
            string id = appId.Text.Trim();
            if (id.Length == 0) id = ids[0];
            string url = "https://discord.com/developers/applications";
            if (LocalSettings.ValidId(id)) url += "/" + id + "/information";
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch (Win32Exception) { MessageBox.Show(this, Strings.Get("BrowserError"), Text); }
        }

        private void SaveSettings(object sender, EventArgs args)
        {
            ids[previousId] = appId.Text.Trim();
            if (ids[0].Length == 0) ids[0] = LocalSettings.DefaultId;
            for (int i = 0; i < ids.Length; ++i)
            {
                if (ids[i].Length > 0 && !LocalSettings.ValidId(ids[i]))
                {
                    identity.SelectedIndex = i;
                    MessageBox.Show(this, Strings.Get("IdError"), Text);
                    appId.Focus();
                    return;
                }
            }
            HasChanges = SourceIndex != originalSource;
            try
            {
                if (settings.StardewMetric != farmMetric || settings.StardewPlayful != farmPlayful)
                {
                    settings.StardewMetric = farmMetric;
                    settings.StardewPlayful = farmPlayful;
                    HasChanges = true;
                }
                if (settings.CyberpunkView != mode || settings.CyberpunkFeatures != features)
                {
                    settings.CyberpunkView = mode;
                    settings.CyberpunkFeatures = features;
                    HasChanges = true;
                }
                if (settings.Language != Languages[language.SelectedIndex])
                {
                    settings.Language = Languages[language.SelectedIndex];
                    HasChanges = true;
                }
                if (settings.DotaFolder != folders[0] || settings.CounterStrikeFolder != folders[1] || settings.PreviewOnly != preview.Checked)
                {
                    settings.DotaFolder = folders[0];
                    settings.CounterStrikeFolder = folders[1];
                    settings.PreviewOnly = preview.Checked;
                    HasChanges = true;
                }
                for (int i = 0; i < ids.Length; ++i)
                {
                    if ((string)settings[keys[i]] == ids[i]) continue;
                    settings[keys[i]] = ids[i];
                    HasChanges = true;
                }
                if (HasChanges) settings.Save();
                DialogResult = DialogResult.OK;
            }
            catch (ConfigurationErrorsException)
            {
                settings.Reload();
                MessageBox.Show(this, Strings.Get("SettingsWriteFailed"), Text);
            }
        }
    }
}
