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
        private Bitmap artwork;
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
        private Rectangle PreviewBox { get { return Box(20, 70, 432, 110); } }
        private Rectangle BadgeBox { get { return Box(76, 132, 34, 34); } }

        private void BuildWindow()
        {
            Text = "Game Presence";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            ClientSize = new Size(Px(472), Px(502));
            StartPosition = FormStartPosition.CenterScreen;
            Place(toggle, 271, 15, 136, 39);
            Place(options, 414, 15, 39, 39);
            Place(activate, 329, 202, 124, 33);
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
            if (artworkAsset != large)
            {
                if (artwork != null) artwork.Dispose();
                artworkAsset = large;
                artwork = large == null ? null : new Bitmap(typeof(MainWindow), large.Resource);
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
            else if (Box(20, 192, 432, 52).Contains(e.Location)) tip = Notice("dota2") ?? "";
            else if (Box(20, 244, 432, 52).Contains(e.Location)) tip = Notice(CounterStrikeId) ?? "";
            else if (Box(20, 296, 432, 52).Contains(e.Location)) tip = Notice("r6siege") ?? "";
            else if (Box(20, 348, 432, 52).Contains(e.Location)) tip = Notice("cyberpunk") ?? Strings.Get("CpHelp");
            else if (Box(20, 400, 432, 52).Contains(e.Location)) tip = Notice("stardew") ?? Strings.Get("SvHelp");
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
            string label = shutdown != null ? Strings.Get("Disconnecting") : enabled ? Strings.Get("On") : Strings.Get("Off");
            if (Demo) label += Strings.Get("DemoSuffix");
            Write(g, label, headline, Fore, Box(47, 13, 220, 42));
            DrawActivity(g, Activity);

            DrawGame(g, "dota2", "Dota 2", dota, 218);
            DrawGame(g, CounterStrikeId, CounterStrikeId == "csgo" ? "CS:GO Legacy" : "Counter-Strike 2", cs, 270);
            DrawGame(g, "r6siege", "Rainbow Six Siege", siege, 322);
            DrawGame(g, "cyberpunk", "Cyberpunk 2077", cyberpunkIcon, 374);
            DrawGame(g, "stardew", "Stardew Valley", stardewIcon, 426);

            using (var line = new Pen(Border)) g.DrawLine(line, Px(20), Px(458), Px(452), Px(458));
            bool connected = status == Strings.Get("Connected") || status == Strings.Get("Accepted");
            Write(g, connected ? "\uE73E" : "\uE946", symbol, connected ? Mint : Muted, Box(23, 458, 21, 43));
            Write(g, status ?? Strings.Get("CloseInfo"), small, connected ? Fore : Muted, Box(47, 458, 406, 43));
        }

        private void DrawActivity(Graphics g, GameActivity activity)
        {
            using (var path = Rounded(PreviewBox, Px(15)))
            using (var fill = new SolidBrush(Card))
            using (var pen = new Pen(Border))
            {
                g.FillPath(fill, path);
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
                    if (report != null && Source != null && Source != "r6siege" && Source != "cyberpunk" && Source != "stardew" && !report.Ready.Contains(Source))
                        description = Strings.Get("SelectFolder");
                    if (report != null && report.StardewHint == Strings.Get("SvWaiting"))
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
                DrawPlaceholder(g);
                Write(g, title, headline, Fore, Box(119, 98, 318, 28));
                Write(g, description, Font, Muted, Box(119, 127, 318, 23));
                return;
            }

            Bitmap image = activity.GameId == "stardew" ? artwork ?? stardewIcon :
                activity.GameId == "cyberpunk" ? artwork ?? cyberpunkIcon :
                activity.GameId == "dota2" ? dota : activity.GameId == "r6siege" ? siege : cs;
            DrawIcon(g, image, Box(38, 93, 64, 64), Px(13));
            if (badge != null)
            {
                using (var bg = new SolidBrush(Card)) g.FillEllipse(bg, BadgeBox);
                var previous = g.InterpolationMode;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(badge, Box(79, 135, 28, 28));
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

        private void DrawPlaceholder(Graphics g)
        {
            using (var tile = Rounded(Box(38, 93, 64, 64), Px(15)))
            using (var fill = new SolidBrush(Color.FromArgb(52, 48, 80)))
                g.FillPath(fill, tile);
            var saved = g.Save();
            g.TranslateTransform(Px(70), Px(125));
            g.ScaleTransform(ScaleFactor, ScaleFactor);
            using (var stroke = new Pen(Accent, 2.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var path = new GraphicsPath())
            using (var ink = new SolidBrush(Accent))
            {
                path.AddBezier(-9, -11, -15, -11, -17, -5, -19, 6);
                path.AddBezier(-19, 6, -20, 14, -14, 15, -10, 10);
                path.AddLine(-10, 10, -6, 6);
                path.AddLine(-6, 6, 6, 6);
                path.AddLine(6, 6, 10, 10);
                path.AddBezier(10, 10, 14, 15, 20, 14, 19, 6);
                path.AddBezier(19, 6, 17, -5, 15, -11, 9, -11);
                path.CloseFigure();
                g.DrawPath(stroke, path);
                g.DrawLine(stroke, -12, -2, -5, -2);
                g.DrawLine(stroke, -8.5f, -5.5f, -8.5f, 1.5f);
                g.FillEllipse(ink, 5, -2, 3.8f, 3.8f);
                g.FillEllipse(ink, 10, -7, 3.8f, 3.8f);
            }
            g.Restore(saved);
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
            DrawIcon(g, image, Box(22, center - 16, 32, 32), Px(8));
            bool allowed = Source == null || Source == id;
            bool current = Activity != null && Activity.GameId == id;
            bool isDota = id == "dota2" && allowed && !Demo;
            bool activated = isDota && DotaActive && activation == null;
            bool hasButton = isDota && activate.Visible;
            string note = Notice(id);
            bool saveBased = id == "cyberpunk" || id == "stardew";
            string info = saveBased ? Strings.Get("CpVia") :
                id == "r6siege" ? Strings.Get("ViaReplays") : Strings.Get("Automatic");
            Color noteColor = isDota && activationNote != null && savedFlag == true ? Mint : Warning;
            if (!allowed) info = Strings.Get("Disabled");
            else if (Demo) info = Strings.Get("Demo");
            else if (current) info = saveBased ? Strings.Get("CpSnapshot") : Strings.Get("ActiveGame");
            else if (report != null && id != "r6siege" && !saveBased)
            {
                if (report.Ready.Contains(id)) info = Strings.Get("Ready");
                else info = Strings.Get("GameMissing");
            }
            else if (Source == id) info = Strings.Get("Selected");
            Write(g, name, subheading, allowed ? Fore : Muted, Box(68, center - (note == null ? 13 : 22), 256, 26));
            if (note != null)
                Write(g, note, small, noteColor, Box(68, center, hasButton || activated ? 255 : 384, 22));
            if (hasButton) return;
            if (activated)
            {
                info = Strings.Get("Activated");
                int textWidth = TextRenderer.MeasureText(g, info, small, Size.Empty, TextFormatFlags.NoPadding).Width;
                var check = Box(0, center - 13, 21, 26);
                check.X = Px(450) - textWidth - check.Width;
                Write(g, "\uE73E", symbol, Mint, check);
            }
            else if (note != null) return;
            Write(g, info, small, current || activated ? Mint : Muted, Box(275, center - 13, 175, 26), true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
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
