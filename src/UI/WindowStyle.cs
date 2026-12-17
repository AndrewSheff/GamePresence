using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GamePresence
{
    internal class AppWindow : Form
    {
        internal static readonly Color Background = Color.FromArgb(20, 21, 25);
        internal static readonly Color Card = Color.FromArgb(31, 32, 39);
        internal static readonly Color Surface = Color.FromArgb(43, 44, 53);
        internal static readonly Color Border = Color.FromArgb(50, 51, 60);
        internal static readonly Color Muted = Color.FromArgb(171, 174, 190);
        internal static readonly Color Fore = Color.FromArgb(245, 245, 250);
        internal static readonly Color Accent = Color.FromArgb(180, 172, 255);
        internal static readonly Color Mint = Color.FromArgb(104, 219, 172);
        internal static readonly Color Warning = Color.FromArgb(255, 195, 127);
        protected readonly float ScaleFactor;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int data, int size);

        protected AppWindow()
        {
            AutoScaleMode = AutoScaleMode.None;
            using (var graphics = CreateGraphics()) ScaleFactor = graphics.DpiX / 96f;
            Font = new Font("Segoe UI", 10f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            BackColor = Background;
            ForeColor = Fore;
            DoubleBuffered = true;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = 1;
            if (DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int)) != 0)
                DwmSetWindowAttribute(Handle, 19, ref dark, sizeof(int));
            int color = ColorTranslator.ToWin32(Background);
            DwmSetWindowAttribute(Handle, 35, ref color, sizeof(int));
        }

        protected int Px(int size) { return (int)Math.Round(size * ScaleFactor); }

        protected Rectangle Box(int x, int y, int width, int height)
        {
            return new Rectangle(Px(x), Px(y), Px(width), Px(height));
        }

        protected T Place<T>(T control, int x, int y, int width, int height) where T : Control
        {
            control.Bounds = Box(x, y, width, height);
            Controls.Add(control);
            return control;
        }

        protected ComboBox DropDown(string name, int x, int y, int width)
        {
            var box = Place(new DarkDropDown { AccessibleName = name, DropDownStyle = ComboBoxStyle.DropDownList,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = Px(26), BackColor = Surface,
                ForeColor = Fore, FlatStyle = FlatStyle.Flat }, x, y, width, 32);
            box.DrawItem += delegate(object sender, DrawItemEventArgs e)
            {
                if (e.Index < 0) return;
                bool highlight = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
                using (var fill = new SolidBrush(highlight ? Color.FromArgb(87, 66, 178) : Surface))
                    e.Graphics.FillRectangle(fill, e.Bounds);
                TextRenderer.DrawText(e.Graphics, box.Items[e.Index].ToString(), box.Font, e.Bounds,
                    Fore, TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
                if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
            };
            return box;
        }

        internal static GraphicsPath Rounded(Rectangle bounds, int radius)
        {
            var path = new GraphicsPath();
            int size = 2 * radius;
            path.AddArc(bounds.Left, bounds.Top, size, size, 180, 90);
            path.AddArc(bounds.Right - size, bounds.Top, size, size, 270, 90);
            path.AddArc(bounds.Right - size, bounds.Bottom - size, size, size, 0, 90);
            path.AddArc(bounds.Left, bounds.Bottom - size, size, size, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    // Keep the native drop-down list and keyboard handling. Paint just the closed field.
    internal sealed class DarkDropDown : ComboBox
    {
        internal DarkDropDown()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnSelectedIndexChanged(EventArgs e)
        {
            base.OnSelectedIndexChanged(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            int unit = (int)Math.Round(g.DpiX / 96f * 10);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(unit, 0, Width - 4 * unit, Height), ForeColor,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float x = Width - unit * 1.7f, y = Height / 2f;
            using (var pen = new Pen(AppWindow.Muted, unit * 0.16f))
                g.DrawLines(pen, new[] { new PointF(x - unit * .46f, y - unit * .2f),
                    new PointF(x, y + unit * .25f), new PointF(x + unit * .46f, y - unit * .2f) });
            if (Focused && ShowFocusCues)
                using (var pen = new Pen(AppWindow.Accent)) g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
    }

    internal sealed class ActionButton : Button
    {
        private bool hover;
        private bool pressed;
        internal bool Primary { get; set; }
        private readonly string glyph;

        internal ActionButton(string text, string glyph, bool primary = false)
        {
            Primary = primary;
            this.glyph = glyph;
            Text = text;
            Font = new Font("Segoe UI Semibold", 10f);
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.Transparent;
            UseVisualStyleBackColor = false;
            DoubleBuffered = true;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float scale = g.DpiX / 96f;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            bool iconOnly = Text.Length == 0;
            Color fill = Primary ? Color.FromArgb(103, 85, 224) : AppWindow.Surface;
            if (Enabled && hover) fill = Primary ? Color.FromArgb(117, 100, 238) : Color.FromArgb(56, 58, 70);
            if (!Enabled || pressed) fill = ControlPaint.Dark(fill, 0.12f);
            Color ink = Enabled ? ForeColor : AppWindow.Muted;
            using (var path = AppWindow.Rounded(new Rectangle(1, 1, Width - 2, Height - 2), (int)(scale * 9)))
            using (var brush = new SolidBrush(fill))
            {
                if (!iconOnly || hover || pressed) g.FillPath(brush, path);
                if (Focused && ShowFocusCues) g.DrawPath(Pens.White, path);
            }
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter;
            var bounds = ClientRectangle;
            if (!string.IsNullOrEmpty(glyph))
            {
                using (var symbols = new Font("Segoe MDL2 Assets", iconOnly ? 14f : 11f))
                {
                    if (iconOnly)
                    {
                        TextRenderer.DrawText(g, glyph, symbols, bounds, hover && Enabled ? AppWindow.Fore : ink, flags);
                        return;
                    }
                    int gap = (int)(24 * scale);
                    int textWidth = TextRenderer.MeasureText(g, Text, Font, Size.Empty, flags).Width;
                    int left = (bounds.Width - textWidth - gap) / 2;
                    TextRenderer.DrawText(g, glyph, symbols, new Rectangle(left, 0, (int)(17 * scale), Height), ink, flags);
                    bounds.X = gap;
                    bounds.Width -= gap;
                }
            }
            TextRenderer.DrawText(g, Text, Font, bounds, ink, flags);
        }
    }
}
