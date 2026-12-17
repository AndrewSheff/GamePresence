using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GamePresence
{
    // The two drop-downs explore fictional saves. Only the selected metric
    // and tone are returned to SettingsDialog.
    internal sealed class StardewDialog : AppWindow
    {
        private readonly ComboBox stage, story;
        private readonly CheckBox playful;
        private readonly Button[] stats = new Button[6];
        private readonly Label title, details, state, caption;
        private StardewCard farm;
        private int lastExample;
        private readonly ToolTip tips = new ToolTip();
        private readonly Font heading = new Font("Segoe UI Semibold", 11f);
        private readonly Panel preview;
        private GameActivity card;
        private Bitmap large, badge;
        internal FarmMetric Metric { get; private set; }
        internal bool Playful { get { return playful.Checked; } }

        internal StardewDialog(FarmMetric metric, bool useHumor)
        {
            Metric = Enum.IsDefined(typeof(FarmMetric), metric) ? metric : FarmMetric.Perfection;
            Text = Strings.Get("SvSettings");
            ClientSize = new Size(Px(472), Px(500));
            ShowIcon = MinimizeBox = ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            caption = Place(new Label { Text = Strings.Get("SvLocal"), ForeColor = Muted, AutoEllipsis = true }, 18, 15, 304, 22);
            playful = Place(new CheckBox { Checked = useHumor, Text = Strings.Get("SvFunny") }, 332, 11, 120, 26);
            preview = Place(new Panel { BackColor = Card }, 20, 44, 432, 100);
            preview.Paint += PaintArt;
            title = Line(12, heading, Fore);
            details = Line(38, Font, Fore);
            state = Line(62, Font, Muted);
            Place(new Label { Text = Strings.Get("SvAllTime"), Font = heading }, 18, 164, 197, 26);
            stage = DropDown(Strings.Get("SvStage"), 218, 158, 234);
            for (int i = 0; i < StardewCard.Examples.Length; i++) stage.Items.Add(Strings.Get("SvStage" + i));
            stage.SelectedIndex = 3;
            for (int i = 0; i < stats.Length; i++)
            {
                int index = i;
                var button = Place(new Button { FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand,
                    UseVisualStyleBackColor = false, TextAlign = ContentAlignment.MiddleCenter,
                    AccessibleName = Strings.Get("SvMetric" + i) }, 20 + i % 3 * 146, 201 + i / 3 * 58, 140, 52);
                button.Click += delegate { Metric = (FarmMetric)index; RefreshCard(this, EventArgs.Empty); };
                stats[i] = button;
            }
            Place(new Label { Text = Strings.Get("SvDaily"), Font = heading }, 18, 335, 191, 28);
            story = DropDown(Strings.Get("SvDaily"), 198, 328, 254);
            foreach (var moment in StardewCard.Stories)
                story.Items.Add(moment == null ? Strings.Get("SvNoPair") : moment.Text(false, FarmMetric.Perfection));
            story.SelectedIndex = 0;
            Place(new Label { Text = Strings.Get("SvNote"), ForeColor = Muted }, 18, 374, 437, 61);
            Place(new Panel { BackColor = Border }, 20, 432, 432, 1);
            CancelButton = Place(new ActionButton(Strings.Get("Cancel"), null) { DialogResult = DialogResult.Cancel }, 208, 446, 106, 39);
            AcceptButton = Place(new ActionButton(Strings.Get("CpApply"), null, true) { DialogResult = DialogResult.OK }, 321, 446, 132, 39);
            stage.SelectedIndexChanged += ChangeStage;
            story.SelectedIndexChanged += RefreshCard;
            playful.CheckedChanged += RefreshCard;
            RefreshCard(this, EventArgs.Empty);
        }

        internal void ShowSave(StardewCard current)
        {
            farm = current;
            stage.Items.Add(Strings.Get("CpSnapshot"));
            stage.SelectedIndex = stage.Items.Count - 1;
        }

        private bool Saved { get { return farm != null && stage.SelectedIndex == StardewCard.Examples.Length; } }

        private void ChangeStage(object sender, EventArgs e)
        {
            story.SelectedIndexChanged -= RefreshCard;
            if (Saved)
            {
                lastExample = story.SelectedIndex;
                story.Items.Add(farm.Story == null ? Strings.Get("SvNoPair") : farm.Story.Text(false, FarmMetric.Perfection));
                story.SelectedIndex = story.Items.Count - 1;
            }
            else if (story.Items.Count > StardewCard.Stories.Length)
            {
                story.SelectedIndex = lastExample;
                story.Items.RemoveAt(story.Items.Count - 1);
            }
            story.Enabled = !Saved;
            story.SelectedIndexChanged += RefreshCard;
            RefreshCard(this, EventArgs.Empty);
        }

        private Label Line(int top, Font font, Color color)
        {
            var label = new Label { Bounds = Box(100, top, 319, 24), TextAlign = ContentAlignment.MiddleLeft,
                Font = font, ForeColor = color, AutoEllipsis = true, UseMnemonic = false };
            preview.Controls.Add(label);
            return label;
        }

        private void RefreshCard(object sender, EventArgs args)
        {
            caption.Text = Saved ? farm.Caption : Strings.Get("SvLocal");
            int[] values = Saved ? farm.Values : StardewCard.Examples[stage.SelectedIndex];
            for (int i = 0; i < stats.Length; i++)
            {
                var b = stats[i];
                bool selected = (int)Metric == i;
                b.ForeColor = selected ? Accent : Fore;
                b.BackColor = selected ? Color.FromArgb(53, 46, 83) : Surface;
                b.FlatAppearance.BorderColor = selected ? Accent : Surface;
                b.Text = Strings.Get("SvMetric" + i) + Environment.NewLine + StardewCard.Value(values, i);
                b.AccessibleDescription = b.Text;
            }
            card = Saved ? farm.Render(Metric, Playful) : StardewCard.Example(Metric, Playful, stage.SelectedIndex, story.SelectedIndex);
            title.Text = card.GameName;
            details.Text = card.Details;
            state.Text = card.State;
            if (large != null) large.Dispose();
            if (badge != null) badge.Dispose();
            large = new Bitmap(typeof(MainWindow), card.Artwork.Resource);
            badge = card.Badge == null ? null : new Bitmap(typeof(MainWindow), card.Badge.Resource);
            tips.SetToolTip(preview, card.IconHint + (card.BadgeHint == null ? "" : Environment.NewLine + card.BadgeHint));
            tips.SetToolTip(details, card.IconHint);
            tips.SetToolTip(state, card.BadgeHint);
            preview.Invalidate();
        }

        private void PaintArt(object sender, PaintEventArgs e)
        {
            if (large == null) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            MainWindow.DrawIcon(e.Graphics, large, Box(17, 17, 66, 66), Px(13));
            if (badge == null) return;
            using (var brush = new SolidBrush(Background)) e.Graphics.FillEllipse(brush, Box(54, 56, 34, 34));
            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(badge, Box(58, 60, 26, 26));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (large != null) large.Dispose();
                if (badge != null) badge.Dispose();
                tips.Dispose();
                heading.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
