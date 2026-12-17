using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GamePresence
{
    internal sealed class DotaDialog : AppWindow
    {
        private readonly Font heading = new Font("Segoe UI Semibold", 11f);
        private readonly ActionButton[] modes = new ActionButton[3];
        private readonly ComboBox scene, metric;
        private readonly CheckBox portrait, hide;
        private readonly Label caption, metricLabel, note;
        private readonly Bitmap logo = new Bitmap(typeof(MainWindow), "dota2.jpg");
        private Bitmap hero;
        private GameActivity card;
        private DotaView view;

        internal DotaCardOptions Options
        {
            get
            {
                return new DotaCardOptions { View = view, Metric = (DotaMetric)metric.SelectedIndex,
                    LogoFirst = !portrait.Checked, HideStats = hide.Checked };
            }
        }

        internal DotaDialog(DotaCardOptions options)
        {
            Text = Strings.Get("DotaSettings");
            ClientSize = new Size(Px(472), Px(505));
            ShowIcon = ShowInTaskbar = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Place(new Label { Text = Strings.Get("DotaDemo"), Font = heading }, 18, 19, 173, 26);
            scene = DropDown(Strings.Get("DotaDemo"), 191, 14, 261);
            foreach (int i in Enum.GetValues(typeof(DemoCards.DotaScene)))
                scene.Items.Add(Strings.Get("DotaScene" + i));
            scene.SelectedIndex = (int)DemoCards.DotaScene.Triple;

            Place(new Label { Text = Strings.Get("DotaModeTitle"), Font = heading }, 18, 227, 250, 26);
            view = options.View;
            for (int i = 0; i < modes.Length; i++)
            {
                DotaView selected = (DotaView)i;
                var button = Place(new ActionButton(Strings.Get("Dota" + selected), null), 19 + 146 * i, 255, 142, 37);
                button.Click += delegate { view = selected; RefreshCard(this, EventArgs.Empty); };
                modes[i] = button;
            }
            caption = Place(new Label { ForeColor = Muted }, 18, 303, 438, 44);
            metricLabel = Place(new Label { Text = Strings.Get("DotaFocus"), TextAlign = ContentAlignment.MiddleLeft },
                18, 350, 172, 31);
            metric = DropDown(Strings.Get("DotaFocus"), 191, 350, 261);
            foreach (int i in Enum.GetValues(typeof(DotaMetric))) metric.Items.Add(Strings.Get("DotaMetric" + i));
            metric.SelectedIndex = (int)options.Metric;
            note = Place(new Label { ForeColor = Accent, TextAlign = ContentAlignment.MiddleLeft },
                18, 346, 438, 44);
            portrait = Place(new CheckBox { Text = Strings.Get("DotaLarge"), Checked = !options.LogoFirst }, 22, 398, 205, 27);
            hide = Place(new CheckBox { Text = Strings.Get("DotaPrivate"), Checked = options.HideStats }, 232, 398, 222, 27);
            Place(new Panel { BackColor = Border }, 20, 437, 432, 1);
            CancelButton = Place(new ActionButton(Strings.Get("Cancel"), null) { DialogResult = DialogResult.Cancel }, 208, 450, 106, 39);
            AcceptButton = Place(new ActionButton(Strings.Get("CpApply"), null, true) { DialogResult = DialogResult.OK }, 321, 450, 132, 39);
            scene.SelectedIndexChanged += RefreshCard;
            metric.SelectedIndexChanged += RefreshCard;
            portrait.CheckedChanged += RefreshCard;
            hide.CheckedChanged += RefreshCard;
            RefreshCard(this, EventArgs.Empty);
        }

        private void RefreshCard(object sender, EventArgs args)
        {
            for (int i = 0; i < modes.Length; i++)
            {
                modes[i].Enabled = !hide.Checked;
                modes[i].Primary = (int)view == i && !hide.Checked;
                modes[i].Invalidate();
            }
            bool numbers = view == DotaView.Stats && !hide.Checked;
            metric.Visible = metric.Enabled = metricLabel.Visible = numbers;
            note.Visible = !numbers;
            int tip = hide.Checked ? 13 : view == DotaView.Classic ? 12 : scene.SelectedIndex;
            note.Text = Strings.Get("DotaHint" + tip);
            caption.Text = Strings.Get(hide.Checked ? "DotaExplainPrivate" : "DotaExplain" + view);
            card = DemoCards.Dota(Options, (DemoCards.DotaScene)scene.SelectedIndex);
            if (hero != null) hero.Dispose();
            var asset = card.Artwork ?? card.Badge;
            hero = asset == null ? null : new Bitmap(typeof(MainWindow), asset.Resource);
            AccessibleDescription = card.Details + " " + card.State + " " + card.IconHint + " " + card.BadgeHint;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Rounded(Box(20, 58, 432, 155), Px(13)))
            using (var brush = new SolidBrush(Card)) g.FillPath(brush, path);
            var large = card.Artwork == null ? logo : hero;
            MainWindow.DrawIcon(g, large, Box(37, 74, 64, 64), Px(13));
            if (hero != null)
            {
                using (var brush = new SolidBrush(Card)) g.FillEllipse(brush, Box(75, 112, 34, 34));
                MainWindow.DrawIcon(g, large == hero ? logo : hero, Box(78, 115, 28, 28), Px(14));
            }
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis |
                TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(g, card.GameName, heading, Box(118, 69, 317, 24), Fore, flags);
            TextRenderer.DrawText(g, card.Details, Font, Box(118, 94, 317, 22), Fore, flags);
            TextRenderer.DrawText(g, card.State, Font, Box(118, 116, 317, 22), Muted, flags);
            using (var pen = new Pen(Border)) g.DrawLine(pen, Px(36), Px(151), Px(436), Px(151));
            TextRenderer.DrawText(g, Strings.Get("DotaHover"), Font, Box(37, 158, 127, 23), Muted, flags);
            TextRenderer.DrawText(g, card.IconHint ?? card.GameName, Font, Box(168, 158, 270, 23), Mint, flags);
            TextRenderer.DrawText(g, card.BadgeHint ?? "", Font, Box(168, 181, 270, 23), Fore, flags);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (hero != null) hero.Dispose();
                logo.Dispose();
                heading.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
