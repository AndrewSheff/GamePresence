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
        private readonly string[] names = { Strings.Get("AllGames"), "Dota 2", "Counter-Strike 2", "CS:GO Legacy", "Rainbow Six Siege", "Cyberpunk 2077", "Stardew Valley", "Fortnite" };
        private readonly string[] keys = { "ApplicationId", "DotaApplicationId", "Cs2ApplicationId", "CsgoApplicationId", "SiegeApplicationId", "CyberpunkApplicationId", "StardewApplicationId", "FortniteApplicationId" };
        private bool fortnitePlayful;
        private DotaCardOptions dotaCard;
        private FarmMetric farmMetric;
        private bool farmPlayful;
        internal StardewCard Farm;
        private CyberpunkMode mode;
        private CardFeatures features;
        private int previousId;
        internal int SourceIndex { get { return source.SelectedIndex; } }
        internal bool HasChanges { get; private set; }

        private readonly Panel[] pages = new Panel[3];
        private readonly ActionButton[] tabs = new ActionButton[3];

        private void ShowPage(int index)
        {
            for (int i = 0; i < tabs.Length; i++)
            {
                pages[i].Visible = i == index;
                tabs[i].Primary = i == index;
                tabs[i].Invalidate();
            }
        }

        private void Note(string key, int top, int height)
        {
            Place(new Label { Text = Strings.Get(key), ForeColor = Muted, Font = new Font("Segoe UI", 9.5f) },
                18, top, 432, height);
        }

        internal SettingsDialog(LocalSettings settings, GameActivity[] demos, int selection)
        {
            this.settings = settings;
            originalSource = selection;
            Text = Strings.Get("SettingsTitle");
            ClientSize = new Size(Px(472), Px(448));
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = ShowInTaskbar = false;
            ShowIcon = false;
            var titles = new[] { Strings.Get("UiGeneral"), Strings.Get("UiGames"), "Discord" };
            for (int i = 0; i < tabs.Length; i++)
            {
                int index = i;
                tabs[i] = Place(new ActionButton(titles[i], null), 19 + i * 146, 15, 142, 38);
                tabs[i].Click += delegate { ShowPage(index); };
                pages[i] = Place(new Panel { Visible = false }, 0, 72, 472, 307);
            }
            LayoutParent = pages[0];
            Section(Strings.Get("SessionGame"), 1);
            source = DropDown(Strings.Get("ChooseGame"), 20, 31, 432);
            source.Items.Add(Strings.Get("Detect"));
            for (int i = 1; i < names.Length; ++i) source.Items.Add(names[i]);
            source.Items.AddRange(demos);
            source.SelectedIndex = selection;
            Note("UiGeneralTip", 73, 48);
            Section(Strings.Get("Language"), 128);
            language = DropDown(Strings.Get("Language"), 20, 158, 432);
            language.Items.AddRange(new[] { Strings.Get("SystemLanguage"), "Русский", "English" });
            language.SelectedIndex = Math.Max(0, Array.IndexOf(Languages, settings.Language));
            Place(new Panel { BackColor = Border }, 20, 214, 432, 1);
            preview = Place(new ToggleOption { Text = Strings.Get("PreviewOption"),
                Checked = settings.PreviewOnly || string.IsNullOrEmpty(settings.ApplicationId) }, 20, 228, 432, 36);
            Note("CloseInfo", 270, 28);

            LayoutParent = pages[1];
            Section(Strings.Get("UiCards"), 1);
            Section(Strings.Get("Folders"), 163);
            folders = new[] { settings.DotaFolder, settings.CounterStrikeFolder };
            FolderRow(0, "Dota 2", 193);
            FolderRow(1, "Counter-Strike", 234);
            Note("UiAutoFolder", 277, 26);

            LayoutParent = pages[2];
            Section(Strings.Get("VoiceIcon"), 1);
            Note("UiAppTip", 34, 64);
            ids = Array.ConvertAll(keys, k => (string)settings[k]);
            if (string.IsNullOrEmpty(ids[0])) ids[0] = LocalSettings.DefaultId;
            Section(Strings.Get("DiscordApp"), 106);
            identity = DropDown(Strings.Get("DiscordApp"), 20, 137, 432);
            identity.Items.AddRange(names);
            identity.SelectedIndex = 0;
            var field = Place(new Panel { BackColor = Surface }, 20, 185, 432, 38);
            field.Controls.Add(new Label { Text = "App ID", ForeColor = Muted, TextAlign = ContentAlignment.MiddleLeft,
                Bounds = Box(10, 0, 53, 38) });
            appId = new TextBox { MaxLength = 20, BackColor = Surface, ForeColor = Fore, BorderStyle = BorderStyle.None,
                Text = ids[0], AccessibleName = "Application ID", Bounds = Box(71, 9, 350, 24) };
            field.Controls.Add(appId);
            identity.SelectedIndexChanged += delegate
            {
                ids[previousId] = appId.Text.Trim();
                previousId = identity.SelectedIndex;
                appId.Text = ids[previousId];
            };
            var portal = Place(new LinkLabel { LinkColor = Accent, ActiveLinkColor = Fore, LinkBehavior = LinkBehavior.HoverUnderline,
                Text = Strings.Get("Portal"), AutoSize = true }, 18, 242, 240, 24);
            portal.LinkClicked += OpenPortal;
            var reset = Place(new LinkLabel { LinkColor = Accent, ActiveLinkColor = Fore, LinkBehavior = LinkBehavior.HoverUnderline,
                Text = Strings.Get("Reset"), TextAlign = ContentAlignment.TopRight }, 305, 242, 147, 24);
            reset.LinkClicked += delegate { appId.Text = previousId == 0 ? LocalSettings.DefaultId : ""; };
            LayoutParent = pages[1];
            dotaCard = settings.DotaCard;
            var dota = Place(new ActionButton("Dota 2", null) { Tile = new Bitmap(typeof(MainWindow), "dota2.jpg") }, 19, 33, 214, 53);
            dota.AccessibleName = Strings.Get("DotaSettings");
            dota.Click += delegate
            {
                using (var dialog = new DotaDialog(dotaCard))
                    if (dialog.ShowDialog(this) == DialogResult.OK) dotaCard = dialog.Options;
            };
            mode = settings.CyberpunkView;
            features = settings.CyberpunkFeatures;
            var customize = Place(new ActionButton("Cyberpunk 2077", null) { Tile = new Bitmap(typeof(MainWindow), "cyberpunk.jpg") }, 19, 92, 214, 53);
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
            var farm = Place(new ActionButton("Stardew Valley", null) { Tile = new Bitmap(typeof(MainWindow), "stardew.farm-01.png") }, 239, 92, 214, 53);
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
            var fortnite = Place(new ActionButton("Fortnite", null) { Tile = FortniteIcons.Draw(FortniteArt.Drop, false, 96) }, 239, 33, 214, 53);
            fortnitePlayful = settings.FortnitePlayful;
            fortnite.AccessibleName = Strings.Get("FnTitle");
            fortnite.Click += delegate
            {
                using (var dialog = new FortniteDialog { Playful = fortnitePlayful })
                    if (dialog.ShowDialog(this) == DialogResult.OK) fortnitePlayful = dialog.Playful;
            };
            LayoutParent = null;
            ShowPage(0);
            Place(new Panel { BackColor = Border }, 20, 380, 432, 1);
            CancelButton = Place(new ActionButton(Strings.Get("Cancel"), null) { DialogResult = DialogResult.Cancel }, 208, 395, 106, 39);
            var save = Place(new ActionButton(Strings.Get("Save"), null, true), 321, 395, 132, 39);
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
                    ShowPage(2);
                    identity.SelectedIndex = i;
                    MessageBox.Show(this, Strings.Get("IdError"), Text);
                    appId.Focus();
                    return;
                }
            }
            HasChanges = SourceIndex != originalSource;
            try
            {
                if (settings.FortnitePlayful != fortnitePlayful)
                {
                    settings.FortnitePlayful = fortnitePlayful;
                    HasChanges = true;
                }
                if (!settings.DotaCard.Equals(dotaCard))
                {
                    settings.DotaCard = dotaCard;
                    HasChanges = true;
                }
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
