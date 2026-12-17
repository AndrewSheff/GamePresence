using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GamePresence
{
    // A self-contained preview. Changing a scenario never changes the selected source.
    internal sealed class FortniteDialog : AppWindow
    {
        private readonly Font heading = new Font("Segoe UI Semibold", 11f);
        private readonly Font small = new Font("Segoe UI", 9f);
        private readonly CheckBox playful;
        private readonly ActionButton[] tabs = new ActionButton[3];
        private readonly ActionButton[] games = new ActionButton[FortniteDemo.Count];
        private readonly ActionButton[] phases = new ActionButton[4];
        private readonly ToolTip tips = new ToolTip { InitialDelay = 150, ShowAlways = true };
        private FortniteView view;
        private int index = FortniteDemo.Count - 1;
        private int phase = 3;
        private FortniteDemo sample;
        private Bitmap picture, badge;

        internal bool Playful
        {
            get { return playful.Checked; }
            set { playful.Checked = value; }
        }

        internal FortniteDialog()
        {
            Text = Strings.Get("FnTitle");
            ClientSize = new Size(Px(472), Px(516));
            ShowIcon = ShowInTaskbar = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            Place(new Label { Font = heading, Text = Strings.Get("FnPreview") }, 18, 14, 270, 26);
            playful = Place(new ToggleOption { Checked = true, Text = Strings.Get("FnFun") }, 289, 10, 165, 32);
            playful.CheckedChanged += delegate { UpdateSample(); };
            for (int i = 0; i < tabs.Length; i++)
            {
                var selected = (FortniteView)i;
                tabs[i] = Place(new ActionButton(Strings.Get("Fn" + selected), null), 19 + 146*i, 215, 142, 39);
                tabs[i].Click += delegate { view = selected; UpdateSample(); };
            }
            for (int i = 0; i < games.Length; i++)
            {
                int number = i;
                var game = new FortniteDemo(FortniteView.Result, number, 0, false);
                var item = Place(new ActionButton((i + 1).ToString(), null), 19 + i*88, 300, 82, 39);
                item.AccessibleName = string.Format(Strings.Get("FnHistory"), i + 1) + " · " + game.Card.IconHint;
                tips.SetToolTip(item, game.Card.IconHint + " · " + game.Card.State);
                item.Click += delegate
                {
                    index = number;
                    phase = Math.Min(phase, FortniteDemo.Phases(index) - 1);
                    UpdateSample();
                };
                games[i] = item;
            }
            for (int i = 0; i < phases.Length; i++)
            {
                int step = i;
                phases[i] = Place(new ActionButton(Strings.Get("FnPhase" + i), null), 19 + i*110, 382, 104, 38);
                phases[i].Click += delegate { phase = step; UpdateSample(); };
            }
            Place(new Panel { BackColor = Border }, 20, 443, 432, 1);
            AcceptButton = Place(new ActionButton(Strings.Get("CpApply"), null, true) { DialogResult = DialogResult.OK },
                336, 459, 117, 39);
            UpdateSample();
        }

        private static void Mark(ActionButton[] list, int selected)
        {
            for (int i = 0; i < list.Length; i++)
            {
                list[i].Primary = i == selected;
                list[i].Invalidate();
            }
        }

        private void UpdateSample()
        {
            var next = new FortniteDemo(view, index, phase, playful.Checked);
            if (sample == null || sample.Art != next.Art || sample.Wins != next.Wins)
            {
                if (picture != null) picture.Dispose();
                if (badge != null) badge.Dispose();
                picture = FortniteIcons.Draw(next.Art, false, 192);
                badge = FortniteIcons.Draw(next.Art == FortniteArt.Summit && next.Wins == 0 ? FortniteArt.Fight : next.Art, true, 80);
            }
            sample = next;
            Mark(tabs, (int)view);
            Mark(games, index);
            Mark(phases, phase);
            for (int i = 0; i < phases.Length; i++)
            {
                phases[i].Visible = view == FortniteView.Match;
                phases[i].Enabled = i < FortniteDemo.Phases(index);
            }
            AccessibleDescription = Strings.Get("FnLocal") + " " + sample.Card.Details + " " + sample.Card.State +
                " " + sample.Card.IconHint + " " + sample.Card.BadgeHint;
            Invalidate();
        }

        private void Line(Graphics g, string text, Rectangle bounds, Color ink, Font font, bool right = false)
        {
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            if (right) flags |= TextFormatFlags.Right;
            if (TextRenderer.MeasureText(g, text, font, Size.Empty, flags).Width > bounds.Width) font = small;
            TextRenderer.DrawText(g, text, font, bounds, ink, flags);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            var card = sample.Card;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Rounded(Box(20, 45, 432, 155), Px(14)))
            using (var fill = new SolidBrush(Card)) g.FillPath(fill, path);
            MainWindow.DrawIcon(g, picture, Box(36, 60, 66, 66), Px(13));
            using (var fill = new SolidBrush(Card)) g.FillEllipse(fill, Box(76, 99, 34, 34));
            MainWindow.DrawIcon(g, badge, Box(79, 102, 28, 28), Px(14));
            Line(g, card.GameName, Box(121, 55, 205, 24), Fore, heading);
            Line(g, sample.Clock, Box(338, 55, 96, 24), Mint, small, true);
            Line(g, card.Details, Box(121, 81, 314, 22), Fore, Font);
            Line(g, card.State, Box(121, 104, 314, 22), Muted, Font);
            using (var pen = new Pen(Border)) g.DrawLine(pen, Px(36), Px(138), Px(435), Px(138));
            Line(g, Strings.Get("FnHover"), Box(36, 144, 97, 24), Muted, small);
            Line(g, card.IconHint, Box(141, 144, 294, 24), Mint, Font);
            Line(g, Strings.Get("UiSource"), Box(36, 167, 100, 24), Muted, small);
            Line(g, Strings.Get(view == FortniteView.Match ? "FnLog" : "ViaReplays"), Box(141, 167, 294, 24), Fore, Font);
            string key = view == FortniteView.Session ? "FnThrough" : "FnHistory";
            Line(g, string.Format(Strings.Get(key), index + 1), Box(20, 265, 224, 26), Fore, heading);
            Line(g, sample.Context, Box(20, 349, 206, 27), Fore, heading);
            if (view == FortniteView.Match)
                Line(g, sample.Caption, Box(230, 349, 222, 27), Accent, Font, true);
            else
            {
                Line(g, sample.Caption, Box(20, 380, 432, 25), Mint, heading);
                Line(g, sample.Extra, Box(20, 406, 432, 24), Muted, Font);
            }
            Line(g, Strings.Get("FnLocal"), Box(20, 459, 310, 39), Muted, small);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (picture != null) picture.Dispose();
                if (badge != null) badge.Dispose();
                tips.Dispose();
                small.Dispose();
                heading.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
