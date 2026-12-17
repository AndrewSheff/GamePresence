using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GamePresence
{
    // All preview choices here are synthetic. Only mode and visibility settings
    // leave this dialog, and only the parent settings window persists them.
    internal sealed class CyberpunkDialog : AppWindow
    {
        private static readonly string[] Builds = { "0", "1", "2", "3", "4", "01", "02", "03", "04", "12", "13", "14", "23", "24", "34", "v" };
        private readonly ComboBox mode, scene, build;
        private readonly Label caption;
        private readonly ToolTip hints = new ToolTip();
        private readonly Font heading = new Font("Segoe UI Semibold", 11f);
        private GameActivity card;
        private Bitmap large, badge;
        internal CyberpunkMode Mode { get { return (CyberpunkMode)mode.SelectedIndex; } }
        internal CardFeatures Features { get; private set; }

        internal CyberpunkDialog(CyberpunkMode selection, CardFeatures features)
        {
            Text = Strings.Get("CpSettings");
            ClientSize = new Size(Px(472), Px(512));
            ShowIcon = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            Features = features & CardFeatures.All;
            Heading("CpLocal", 16);
            scene = DropDown(Strings.Get("CpScenario"), 20, 153, 210);
            foreach (string key in Enum.GetNames(typeof(DemoCards.Scene))) scene.Items.Add(Strings.Get("CpScene" + key));
            scene.SelectedIndex = (int)DemoCards.Scene.Legend;
            build = DropDown(Strings.Get("CpBuild"), 242, 153, 210);
            foreach (string code in Builds) build.Items.Add(Strings.Get("CpBuild" + code));
            build.SelectedIndex = Array.IndexOf(Builds, "24");
            Heading("CpMode", 205);
            mode = DropDown(Strings.Get("CpMode"), 242, 201, 210);
            mode.Items.AddRange(new[] { Strings.Get("CpEvents"), Strings.Get("CpProgress"), Strings.Get("CpCharacter") });
            mode.SelectedIndex = Enum.IsDefined(typeof(CyberpunkMode), selection) ? (int)selection : 0;
            caption = Place(new Label { ForeColor = Muted }, 18, 244, 436, 45);
            Option(CardFeatures.Build, "CpShowBuild", 20, 297);
            Option(CardFeatures.Emblems, "CpEmblems", 242, 297);
            Option(CardFeatures.Places, "CpPlaces", 20, 330);
            Option(CardFeatures.Gigs, "CpGigs", 242, 330);
            Option(CardFeatures.Difficulty, "CpDifficulty", 20, 363);
            Place(new Label { Text = Strings.Get("CpHelp"), ForeColor = Muted }, 18, 399, 436, 45);
            Place(new Panel { BackColor = Border }, 20, 441, 432, 1);
            CancelButton = Place(new ActionButton(Strings.Get("Cancel"), null) { DialogResult = DialogResult.Cancel }, 208, 455, 106, 39);
            AcceptButton = Place(new ActionButton(Strings.Get("CpApply"), null, true) { DialogResult = DialogResult.OK }, 321, 455, 132, 39);
            mode.SelectedIndexChanged += RefreshCard;
            scene.SelectedIndexChanged += RefreshCard;
            build.SelectedIndexChanged += RefreshCard;
            RefreshCard(this, EventArgs.Empty);
        }

        private void Heading(string key, int y)
        {
            Place(new Label { Text = Strings.Get(key), Font = heading }, 18, y, 222, 27);
        }

        private void Option(CardFeatures flag, string key, int x, int y)
        {
            var check = Place(new CheckBox { Text = Strings.Get(key), Checked = Features.HasFlag(flag) }, x, y, 212, 28);
            check.CheckedChanged += delegate
            {
                Features = check.Checked ? Features | flag : Features & ~flag;
                RefreshCard(this, EventArgs.Empty);
            };
        }

        private void RefreshCard(object sender, EventArgs args)
        {
            caption.Text = Strings.Get("CpExplain" + Mode);
            build.Enabled = Features.HasFlag(CardFeatures.Build);
            card = DemoCards.Cyberpunk(Mode, Features, (DemoCards.Scene)scene.SelectedIndex, Builds[build.SelectedIndex]);
            if (large != null) large.Dispose();
            if (badge != null) badge.Dispose();
            large = card == null ? null : new Bitmap(typeof(MainWindow), card.Artwork == null ? "cyberpunk.jpg" : card.Artwork.Resource);
            badge = card == null || card.Badge == null ? null : new Bitmap(typeof(MainWindow), card.Badge.Resource);
            string tip = card == null ? Strings.Get("CpWaiting") : card.IconHint +
                (card.BadgeHint == null ? "" : "\n" + card.BadgeHint);
            hints.SetToolTip(this, tip);
            AccessibleDescription = card == null ? tip : card.Details + " " + card.State + " " + tip;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Rounded(Box(20, 47, 432, 94), Px(13)))
            using (var brush = new SolidBrush(Card)) g.FillPath(brush, path);
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;
            if (card == null)
            {
                TextRenderer.DrawText(g, Strings.Get("CpHidden"), heading, Box(38, 64, 390, 28), Fore, flags);
                TextRenderer.DrawText(g, Strings.Get("CpWaiting"), Font, Box(38, 94, 390, 23), Muted, flags);
                return;
            }
            MainWindow.DrawIcon(g, large, Box(38, 62, 64, 64), Px(13));
            if (badge != null)
            {
                using (var brush = new SolidBrush(Card)) g.FillEllipse(brush, Box(76, 101, 34, 34));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(badge, Box(79, 104, 28, 28));
            }
            TextRenderer.DrawText(g, card.GameName, heading, Box(119, 58, 295, 24), Fore, flags);
            TextRenderer.DrawText(g, card.Details, Font, Box(119, 83, 317, 22), Fore, flags);
            TextRenderer.DrawText(g, card.State, Font, Box(119, 105, 317, 22), Muted, flags);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (large != null) large.Dispose();
                if (badge != null) badge.Dispose();
                hints.Dispose();
                heading.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
