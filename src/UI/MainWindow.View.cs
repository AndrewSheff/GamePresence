using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GamePresence
{
    internal sealed partial class MainWindow
    {
        private readonly ActionButton toggle = new ActionButton("", "\uE7E8", true);
        private readonly ActionButton options = new ActionButton("", "\uE713") { ForeColor = Muted };
        private readonly ActionButton activate = new ActionButton("", null) { ForeColor = Accent };
        private readonly ToolTip hints = new ToolTip { InitialDelay = 250, AutoPopDelay = 18000, ReshowDelay = 100, ShowAlways = true };
        private readonly Bitmap dota = new Bitmap(typeof(MainWindow), "dota2.jpg");
        private readonly Bitmap cs = new Bitmap(typeof(MainWindow), "cs2.jpg");
        private readonly Bitmap stardewIcon = new Bitmap(typeof(MainWindow), "stardew.farm-01.png");
        private readonly Bitmap cyberpunkIcon = new Bitmap(typeof(MainWindow), "cyberpunk.jpg");
        private readonly Bitmap sky = PresenceSky.Create();
        private readonly Bitmap fortniteIcon = FortniteIcons.Draw(FortniteArt.Drop, false, 96);
        private readonly Font heading = new Font("Segoe UI Semibold", 11.5f);
        private readonly Font tag = new Font("Segoe UI Semibold", 8.5f);
        private Bitmap artwork;
        private string fortniteArt;
        private Rectangle ModeBox { get { return Box(151, 191, 302, 39); } }
        private BadgeAsset artworkAsset;
        private readonly Bitmap siege = new Bitmap(typeof(MainWindow), "siege.jpg");
        private readonly Font headline = new Font("Segoe UI Semibold", 13f);
        private readonly Font subheading = new Font("Segoe UI Semibold", 10.5f);
        private readonly Font small = new Font("Segoe UI", 9.5f);
        private readonly Font compact = new Font("Segoe UI", 9f);
        private readonly Font symbol = new Font("Segoe MDL2 Assets", 10.5f);
        private readonly Timer clock = new Timer { Interval = 1000 };
        private BadgeAsset badgeAsset;
        private Bitmap badge;
        private GameActivity Activity { get { return report == null ? null : report.Activity; } }
        private Rectangle PreviewBox { get { return Box(20, 70, 432, 114); } }
        private Rectangle BadgeBox { get { return Box(76, 132, 34, 34); } }

        private void BuildWindow()
        {
            Text = "Game Presence";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            ClientSize = new Size(Px(472), Px(552));
            StartPosition = FormStartPosition.CenterScreen;
            Place(toggle, 271, 15, 136, 39);
            Place(options, 414, 15, 39, 39);
            Place(activate, 313, 238, 126, 34);
            clock.Tick += delegate
            {
                if (WindowState != FormWindowState.Minimized) Invalidate(Box(350, 84, 90, 42));
            };
            activate.Click += ActivateDota;
            toggle.Click += async delegate
            {
                if (enabled) await StopActivityAsync();
                else StartActivity();
            };
            options.Click += OpenSettings;
            AcceptButton = toggle;
            ActiveControl = toggle;
        }

        private void UpdateView()
        {
            bool busy = shutdown != null || closing;
            toggle.Enabled = !busy;
            options.Enabled = !busy && activation == null;
            toggle.Primary = !enabled;
            toggle.Text = enabled ? Strings.Get("Disable") : Strings.Get("Enable");
            activate.Visible = !Demo && (Source == null || Source == "dota2") &&
                (activation != null || (!DotaActive && (report == null || report.DotaRoot != null)));
            activate.Enabled = !busy && (activation == null || waitingForSteam);
            activate.Text = waitingForSteam ? Strings.Get("CancelActivation") : activation == null ? Strings.Get("Activate") : Strings.Get("Checking");
            string tip = waitingForSteam ? Strings.Get("CancelWait") : Strings.Get("ActivationInfo");
            if (hints.GetToolTip(activate) != tip)
            {
                activate.AccessibleDescription = tip;
                hints.SetToolTip(activate, tip);
            }
            var activity = Activity;
            clock.Enabled = activity != null && activity.StartedAt.HasValue;
            var asset = activity == null ? null : activity.Badge;
            if (badgeAsset != asset)
            {
                if (badge != null) badge.Dispose();
                badgeAsset = asset;
                badge = asset == null ? null : new Bitmap(typeof(MainWindow), asset.Resource);
            }
            var large = activity == null ? null : activity.Artwork;
            string key = activity != null && activity.GameId == "fortnite" ? activity.ArtworkKey : null;
            if (artworkAsset != large || key != fortniteArt)
            {
                if (artwork != null) artwork.Dispose();
                artworkAsset = large;
                fortniteArt = key;
                FortniteArt art;
                artwork = Enum.TryParse(key, out art) ? FortniteIcons.Draw(art, false, 160) :
                    large == null ? null : new Bitmap(typeof(MainWindow), large.Resource);
            }
            AccessibleDescription = status ?? Strings.Get("CloseInfo");
            if (activity != null)
                AccessibleDescription += " " + activity.GameName + " " + activity.Details + " " + activity.State
                    + " " + activity.IconHint + " " + activity.BadgeHint;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var activity = Activity;
            string tip = "";
            if (activity != null && PreviewBox.Contains(e.Location))
            {
                tip = badge != null && BadgeBox.Contains(e.Location) ? activity.BadgeHint :
                    activity.IconHint ?? activity.BadgeHint ?? "";
                if (string.IsNullOrEmpty(tip))
                    tip = string.IsNullOrEmpty(activity.Details) ? activity.State : activity.Details + "\n" + activity.State;
            }
            else if (ModeBox.Contains(e.Location)) tip = Strings.Get("UiSelect");
            else if (Box(20, 232, 432, 276).Contains(e.Location))
            {
                int row = Math.Min(5, (e.Y - Px(232)) / Px(46));
                string id = new[] { "dota2", CounterStrikeId, "r6siege", "fortnite", "cyberpunk", "stardew" }[row];
                tip = Notice(id) ?? (id == "cyberpunk" ? Strings.Get("CpHelp") : id == "stardew" ?
                    Strings.Get("SvHelp") : id == "fortnite" ? Strings.Get("UiFnHint") : "");
            }
            Cursor = ModeBox.Contains(e.Location) && options.Enabled ? Cursors.Hand : Cursors.Default;
            if (hints.GetToolTip(this) != tip) hints.SetToolTip(this, tip);
        }

        private static void Write(Graphics g, string value, Font font, Color color, Rectangle box, bool right = false)
        {
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            if (right) flags |= TextFormatFlags.Right;
            TextRenderer.DrawText(g, value, font, box, color, flags);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color light = enabled ? Mint : Muted;
            using (var halo = new SolidBrush(Color.FromArgb(26, light))) g.FillEllipse(halo, Box(21, 26, 17, 17));
            using (var dot = new SolidBrush(light)) g.FillEllipse(dot, Box(25, 30, 9, 9));
            string label = shutdown != null ? Strings.Get("Disconnecting") :
                enabled ? Strings.Get(!defaultsOnly && settings.PreviewOnly ? "UiLocal" : "UiVisible") : Strings.Get("UiHidden");
            if (Demo) label += Strings.Get("DemoSuffix");
            Write(g, label, headline, Fore, Box(47, 13, 216, 42));
            DrawActivity(g, Activity);

            Write(g, Strings.Get("UiGames"), heading, Fore, Box(21, 193, 127, 34));
            string mode = Demo ? Strings.Get("Demo") : Source == null ? Strings.Get("UiAuto") :
                Source == "csgo" ? "CS:GO Legacy" : new GameActivity { GameId = Source }.GameName;
            Write(g, mode, small, Accent, Box(155, 195, 275, 32), true);
            Write(g, "\uE76C", symbol, Accent, Box(436, 195, 17, 32));
            using (var path = Rounded(Box(20, 232, 432, 276), Px(14)))
            using (var brush = new SolidBrush(Card)) g.FillPath(brush, path);
            DrawGame(g, "dota2", "Dota 2", dota, 255);
            DrawGame(g, CounterStrikeId, CounterStrikeId == "csgo" ? "CS:GO Legacy" : "Counter-Strike 2", cs, 301);
            DrawGame(g, "r6siege", "Rainbow Six Siege", siege, 347);
            DrawGame(g, "fortnite", "Fortnite", fortniteIcon, 393);
            DrawGame(g, "cyberpunk", "Cyberpunk 2077", cyberpunkIcon, 439);
            DrawGame(g, "stardew", "Stardew Valley", stardewIcon, 485);

            bool connected = status == Strings.Get("Connected") || status == Strings.Get("Accepted");
            Write(g, connected ? "\uE73E" : "\uE946", symbol, connected ? Mint : Muted, Box(22, 509, 21, 42));
            Write(g, status ?? Strings.Get("CloseInfo"), small, connected ? Fore : Muted, Box(46, 509, 407, 42));
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left && options.Enabled && ModeBox.Contains(e.Location)) options.PerformClick();
        }

        private void DrawActivity(Graphics g, GameActivity activity)
        {
            using (var path = Rounded(PreviewBox, Px(15)))
            using (var pen = new Pen(Border))
            {
                if (activity == null)
                {
                    var state = g.Save();
                    g.SetClip(path);
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(sky, PreviewBox);
                    g.Restore(state);
                }
                else
                {
                    using (var gradient = new LinearGradientBrush(PreviewBox, Color.FromArgb(45, 40, 73), Card, 12f))
                        g.FillPath(gradient, path);
                }
                g.DrawPath(pen, path);
            }
            if (activity == null)
            {
                bool preview = !defaultsOnly && (settings.PreviewOnly || string.IsNullOrEmpty(settings.ApplicationId));
                string title = preview ? Strings.Get("PreviewOnly") : Strings.Get("DiscordActivity");
                string description = Strings.Get("StartHint");
                if (Source != null)
                {
                    string name = Source == "csgo" ? "CS:GO Legacy" : new GameActivity { GameId = Source }.GameName;
                    description = Demo ? Strings.Get("DemoFor") + name : Strings.Get("SelectedGame") + name;
                }
                if (enabled)
                {
                    title = report == null ? Strings.Get("Looking") : Strings.Get("Waiting");
                    description = Strings.Get("WaitHint");
                    if (report != null && Source != null && Source != "r6siege" && Source != "cyberpunk" && Source != "stardew" && Source != "fortnite" && !report.Ready.Contains(Source))
                        description = Strings.Get("SelectFolder");
                    if (report != null && report.FortniteHint != null)
                    {
                        title = "Fortnite";
                        description = report.FortniteHint;
                    }
                    else if (report != null && report.StardewHint == Strings.Get("SvWaiting"))
                    {
                        title = Strings.Get("SvWaiting");
                        description = Strings.Get("SvSaveHint");
                    }
                    else if (report != null && report.CyberpunkHint == Strings.Get("CpWaiting"))
                    {
                        title = Strings.Get("CpWaiting");
                        description = Strings.Get("CpSaveHint");
                    }
                }
                Write(g, Strings.Get("UiPreview"), tag, Accent, Box(38, 84, 265, 17));
                Write(g, title, headline, Fore, Box(38, 102, 270, 30));
                TextRenderer.DrawText(g, description, small, Box(38, 135, 239, 42), Color.FromArgb(215, 211, 237),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                return;
            }

            Bitmap image = activity.GameId == "fortnite" ? artwork ?? fortniteIcon :
                activity.GameId == "stardew" ? artwork ?? stardewIcon :
                activity.GameId == "cyberpunk" ? artwork ?? cyberpunkIcon :
                activity.GameId == "dota2" ? artwork ?? dota : activity.GameId == "r6siege" ? siege : cs;
            DrawIcon(g, image, Box(38, 93, 64, 64), Px(13));
            if (badge != null)
            {
                using (var bg = new SolidBrush(Card)) g.FillEllipse(bg, BadgeBox);
                var previous = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                if (activity.GameId == "dota2" && artwork != null) DrawIcon(g, badge, Box(79, 135, 28, 28), Px(14));
                else g.DrawImage(badge, Box(79, 135, 28, 28));
                g.InterpolationMode = previous;
            }

            bool timed = activity.StartedAt.HasValue;
            bool details = !string.IsNullOrEmpty(activity.Details);
            string titleText = activity.GameId == "csgo" ? "CS:GO Legacy" : activity.GameName;
            Write(g, titleText, headline, Fore, Box(119, details ? 85 : 97, timed ? 229 : 317, 28));
            if (timed)
            {
                var elapsed = DateTimeOffset.UtcNow - activity.StartedAt.Value;
                if (elapsed >= TimeSpan.Zero)
                {
                    string time = string.Format("{0:00}:{1:00}:{2:00}", (int)elapsed.TotalHours, elapsed.Minutes, elapsed.Seconds);
                    Write(g, time, small, Mint, Box(350, details ? 85 : 97, 84, 28), true);
                }
            }
            if (details) DrawLine(g, activity.Details, Fore, Box(119, 115, 317, 22));
            DrawLine(g, activity.State, Muted, Box(119, details ? 137 : 127, 317, 22));
        }

        private void DrawLine(Graphics g, string text, Color color, Rectangle line)
        {
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            bool fits = TextRenderer.MeasureText(g, text, Font, Size.Empty, flags).Width <= line.Width;
            Write(g, text, fits ? Font : compact, color, line);
        }

        internal static void DrawIcon(Graphics g, Bitmap image, Rectangle box, int radius)
        {
            using (var path = Rounded(box, radius))
            using (var texture = new TextureBrush(image, WrapMode.Clamp))
            {
                texture.TranslateTransform(box.Left, box.Top);
                texture.ScaleTransform((float)box.Width / image.Width, (float)box.Height / image.Height);
                g.FillPath(texture, path);
            }
        }

        private string CounterStrikeId
        {
            get
            {
                bool legacy = Source == "csgo" || (Activity != null && Activity.GameId == "csgo") ||
                    (Source == null && report != null && !report.Ready.Contains("cs2") && report.Ready.Contains("csgo"));
                return legacy ? "csgo" : "cs2";
            }
        }

        private string Notice(string id)
        {
            if (Demo || (Source != null && Source != id)) return null;
            if (id == "dota2" && waitingForSteam) return Strings.Get("ExitSteam");
            if (id == "dota2" && activationNote != null) return activationNote;
            if (report == null) return null;
            string problem;
            if (report.Problems.TryGetValue(id, out problem)) return problem;
            if (id == "fortnite" && (Activity == null || Activity.GameId != id)) return report.FortniteHint;
            if (id == "stardew")
            {
                if (Activity == null && report.StardewHint == Strings.Get("SvWaiting")) return null;
                return report.StardewHint;
            }
            if (id == "cyberpunk")
            {
                if (Activity == null && report.CyberpunkHint == Strings.Get("CpWaiting")) return null;
                return report.CyberpunkHint;
            }
            if (id == "dota2" && DotaRunning && report.DotaFlag != true)
                return report.DotaFlag == null ? Strings.Get("CannotCheckFlag") :
                    savedFlag == true ? Strings.Get("RestartDota") : Strings.Get("MissingFlag");
            if (Activity == null || Activity.GameId != id) return null;
            if (id == "r6siege" && Activity.State == Strings.Get("Running"))
                return Strings.Get("WaitRound");
            return report.Hint;
        }

        private void DrawGame(Graphics g, string id, string name, Bitmap image, int center)
        {
            bool allowed = Source == null || Source == id;
            bool current = Activity != null && Activity.GameId == id;
            bool isDota = id == "dota2" && allowed && !Demo;
            bool activated = isDota && DotaActive && activation == null;
            bool hasButton = isDota && activate.Visible;
            if (center != 255)
                using (var line = new Pen(Border)) g.DrawLine(line, Px(75), Px(center - 23), Px(437), Px(center - 23));
            if (current)
            {
                using (var strip = Rounded(Box(20, center - 12, 3, 24), Px(1)))
                using (var brush = new SolidBrush(Mint)) g.FillPath(brush, strip);
            }
            DrawIcon(g, image, Box(34, center - 15, 30, 30), Px(7));
            string note = Notice(id);
            bool save = id == "cyberpunk" || id == "stardew";
            string info = Strings.Get(save ? "CpVia" : id == "fortnite" ? "FnVia" :
                id == "r6siege" ? "ViaReplays" : "Automatic");
            if (!allowed) info = Strings.Get("Disabled");
            else if (Demo) info = Strings.Get("Demo");
            else if (current && id == "fortnite") info = report.FortniteHint ?? Strings.Get("UiActive");
            else if (current) info = Strings.Get(save && Activity.IsSnapshot ? "CpSnapshot" : "UiActive");
            else if (activated) info = Strings.Get("Activated");
            else if (report != null && (id == "dota2" || id == "csgo" || id == "cs2"))
                info = Strings.Get(report.Ready.Contains(id) ? "Ready" : "GameMissing");
            else if (Source == id) info = Strings.Get("Selected");
            Color ink = allowed ? Fore : Muted;
            Write(g, name, subheading, ink, Box(76, center - (note == null ? 12 : 22), 225, 24));
            if (note != null)
            {
                bool waiting = id == "fortnite" && report != null && report.FortniteHint == note;
                Color tint = waiting ? Muted : isDota && activationNote != null && savedFlag == true ? Mint : Warning;
                Write(g, note, compact, tint, Box(76, center, hasButton ? 228 : 360, 20));
            }
            if (hasButton || note != null) return;
            if (activated && !current) info = "✓  " + info;
            Write(g, info, small, current || activated ? Mint : Muted, Box(260, center - 12, 176, 24), true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                sky.Dispose();
                fortniteIcon.Dispose();
                heading.Dispose();
                tag.Dispose();
                clock.Dispose();
                hints.Dispose();
                if (badge != null) badge.Dispose();
                dota.Dispose();
                cs.Dispose();
                siege.Dispose();
                cyberpunkIcon.Dispose();
                stardewIcon.Dispose();
                if (artwork != null) artwork.Dispose();
                headline.Dispose();
                subheading.Dispose();
                symbol.Dispose();
                small.Dispose();
                compact.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
