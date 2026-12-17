using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace GamePresence
{
    internal class AppWindow : Form
    {
        internal static readonly Color Background = Color.FromArgb(17, 18, 25);
        internal static readonly Color Card = Color.FromArgb(28, 30, 41);
        internal static readonly Color Surface = Color.FromArgb(41, 43, 58);
        internal static readonly Color Border = Color.FromArgb(49, 52, 69);
        internal static readonly Color Muted = Color.FromArgb(172, 177, 199);
        internal static readonly Color Fore = Color.FromArgb(245, 245, 250);
        internal static readonly Color Accent = Color.FromArgb(180, 172, 255);
        internal static readonly Color Mint = Color.FromArgb(109, 229, 186);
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

        protected Control LayoutParent { get; set; }

        protected T Place<T>(T control, int x, int y, int width, int height) where T : Control
        {
            control.Bounds = Box(x, y, width, height);
            (LayoutParent ?? this).Controls.Add(control);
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
            g.Clear(Parent == null ? AppWindow.Background : Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = AppWindow.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), (int)(8 * g.DpiX / 96f)))
            using (var brush = new SolidBrush(BackColor))
            using (var pen = new Pen(Focused ? AppWindow.Accent : AppWindow.Border))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
            int unit = (int)Math.Round(g.DpiX / 96f * 10);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(unit, 0, Width - 4 * unit, Height), ForeColor,
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float x = Width - unit * 1.7f, y = Height / 2f;
            using (var pen = new Pen(AppWindow.Muted, unit * 0.16f))
                g.DrawLines(pen, new[] { new PointF(x - unit * .46f, y - unit * .2f),
                    new PointF(x, y + unit * .25f), new PointF(x + unit * .46f, y - unit * .2f) });

        }
    }

    internal sealed class ToggleOption : CheckBox
    {
        internal ToggleOption()
        {
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int h = (int)Math.Round(20 * g.DpiX / 96), w = h * 9 / 5, y = (Height - h) / 2;
            var area = new Rectangle(1, y, w, h);
            using (var shape = AppWindow.Rounded(area, h / 2))
            using (var fill = new SolidBrush(Checked ? Color.FromArgb(112, 90, 234) : Color.FromArgb(71, 75, 95)))
            {
                g.FillPath(fill, shape);
                if (Focused && ShowFocusCues) g.DrawPath(Pens.White, shape);
            }
            int margin = Math.Max(2, h / 7);
            g.FillEllipse(Brushes.White, area.Left + margin + (Checked ? w - h : 0), y + margin,
                h - 2 * margin, h - 2 * margin);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(w + h / 2, 0, Width - w - h / 2, Height),
                ForeColor, TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    internal sealed class ActionButton : Button
    {
        private bool hover;
        private bool pressed;
        internal bool Primary { get; set; }
        internal Bitmap Tile { get; set; }

        protected override void Dispose(bool disposing)
        {
            if (disposing && Tile != null) { Tile.Dispose(); Tile = null; }
            base.Dispose(disposing);
        }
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
            Color fill = Primary ? Color.FromArgb(112, 90, 234) : AppWindow.Surface;
            if (Enabled && hover) fill = Primary ? Color.FromArgb(128, 108, 248) : Color.FromArgb(56, 58, 70);
            if (!Enabled || pressed) fill = ControlPaint.Dark(fill, 0.12f);
            Color ink = Enabled ? ForeColor : AppWindow.Muted;
            using (var path = AppWindow.Rounded(new Rectangle(1, 1, Width - 2, Height - 2), (int)(scale * 9)))
            using (var brush = new SolidBrush(fill))
            {
                if (Primary && Enabled)
                {
                    using (var gradient = new LinearGradientBrush(ClientRectangle, hover ?
                        Color.FromArgb(143, 120, 255) : Color.FromArgb(128, 104, 249), fill, 35f))
                        g.FillPath(gradient, path);
                }
                else g.FillPath(brush, path);
                if (Focused && ShowFocusCues) g.DrawPath(Pens.White, path);
            }
            var flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.HorizontalCenter;
            var bounds = ClientRectangle;
            if (Tile != null)
            {
                int size = (int)(28 * scale), gap = (int)(12 * scale);
                MainWindow.DrawIcon(g, Tile, new Rectangle(gap, (Height - size) / 2, size, size), (int)(7 * scale));
                var label = new Rectangle(size + 2 * gap, 0, Width - size - 4 * gap, Height);
                TextRenderer.DrawText(g, Text, Font, label, ink, TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                using (var pen = new Pen(AppWindow.Muted, scale * 1.5f))
                {
                    float x = Width - 18 * scale, y = Height / 2f;
                    g.DrawLines(pen, new[] { new PointF(x, y - 4 * scale), new PointF(x + 4 * scale, y), new PointF(x, y + 4 * scale) });
                }
                return;
            }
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
