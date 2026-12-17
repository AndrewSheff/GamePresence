using System;
using System.Drawing;

namespace GamePresence
{
    // Original, deterministic pixel landscape. Render once per window, never on a timer.
    internal static class PresenceSky
    {
        private static Color Blend(Color a, Color b, double f)
        {
            f = Math.Max(0, Math.Min(1, f));
            return Color.FromArgb((int)(a.R + (b.R - a.R) * f), (int)(a.G + (b.G - a.G) * f),
                (int)(a.B + (b.B - a.B) * f));
        }

        internal static Bitmap Create()
        {
            const int width = 288, height = 76, horizon = 57, sun = 224;
            var picture = new Bitmap(width, height);
            var sky = Color.FromArgb(47, 36, 106);
            var dusk = Color.FromArgb(149, 83, 204);
            var peach = Color.FromArgb(255, 150, 133);
            var light = Color.FromArgb(255, 238, 185);
            var night = Color.FromArgb(35, 30, 62);
            var random = new Random(715);
            for (int y = 0; y < height; y++)
            {
                int row = (y / 2) * 2;
                var tint = row < 30 ? Blend(sky, dusk, row / 30.0) : Blend(dusk, peach, (row - 30) / 23.0);
                if (y >= horizon) tint = Blend(Color.FromArgb(185, 99, 186), sky, (y - horizon) / 19.0);
                for (int x = 0; x < width; x++)
                {
                    int dx = x - sun, dy = y - 36;
                    double radius = Math.Sqrt(dx * dx + dy * dy);
                    var color = Blend(tint, peach, Math.Max(0, 1 - radius / 55) * .64);
                    if (radius < 13.4) color = Blend(light, peach, (dy + 9) / 28.0);
                    picture.SetPixel(x, y, color);
                }
            }
            using (var g = Graphics.FromImage(picture))
            {
                using (var brush = new SolidBrush(Color.White))
                {
                    for (int i = 0; i < 58; i++)
                    {
                        int x = random.Next(118, width), y = random.Next(0, 27);
                        brush.Color = Color.FromArgb(random.Next(100, 230), 253, 233, 255);
                        g.FillRectangle(brush, x, y, 1, 1);
                        if (i % 13 == 0)
                        {
                            g.FillRectangle(brush, x, y - 1, 1, 3);
                            g.FillRectangle(brush, x - 1, y, 3, 1);
                        }
                    }
                    for (int i = 0; i < 17; i++)
                    {
                        int x = random.Next(137, width), y = random.Next(24, 46);
                        brush.Color = Color.FromArgb(94, 255, 175, 195);
                        g.FillRectangle(brush, x, y, random.Next(6, 32), 1);
                        g.FillRectangle(brush, x + 6, y - 1, random.Next(4, 11), 1);
                    }
                    for (int i = 0; i < 120; i++)
                    {
                        int y = random.Next(horizon, height);
                        int x = random.Next(130, width);
                        brush.Color = Color.FromArgb(125, 240, 165, 215);
                        g.FillRectangle(brush, x, y, random.Next(1, 10), 1);
                        if (i % 4 == 0)
                        {
                            brush.Color = Color.FromArgb(200 - (y - horizon) * 7, light);
                            g.FillRectangle(brush, sun + random.Next(-10, 8), y, random.Next(2, 11), 1);
                        }
                    }
                    Ridge(g, brush, random, Color.FromArgb(115, 65, 162), 57,
                        0, 29, 148, 39, 175, 32, 191, 44, 204, 41, 220, 52, 248, 36, 266, 45, 288, 27);
                    Ridge(g, brush, random, Color.FromArgb(75, 49, 132), 58,
                        0, 29, 150, 30, 190, 48, 215, 56, 236, 51, 272, 34, 288, 29);
                    Ridge(g, brush, random, Color.FromArgb(47, 35, 94), 61,
                        0, 33, 135, 38, 159, 32, 203, 56, 215, 61, 237, 63, 265, 48, 288, 43);
                    for (int i = 0; i < 110; i++)
                    {
                        bool right = i % 2 == 0;
                        int x = right ? random.Next(233, 288) : random.Next(130, 205);
                        int baseY = right ? 63 - (x - 233) / 4 : 62 - (205 - x) / 3;
                        Tree(g, brush, x, baseY, random.Next(3, 10));
                    }
                    Ridge(g, brush, random, Color.FromArgb(27, 23, 58), 77,
                        0, 24, 160, 47, 193, 66, 210, 72, 225, 81, 241, 75, 266, 61, 288, 55);
                    for (int i = 0; i < 42; i++)
                    {
                        int x = random.Next(146, 201);
                        Tree(g, brush, x, 43 + (x - 146) / 2, random.Next(6, 22));
                    }
                    Tree(g, brush, 250, 72, 17);
                    Tree(g, brush, 259, 70, 29);
                    Tree(g, brush, 269, 68, 23);
                    Tree(g, brush, 278, 66, 43);
                    Tree(g, brush, 286, 68, 31);
                }
            }
            for (int x = 0; x < 212; x++)
            {
                double t = Math.Max(0, (x - 95) / 117.0);
                t = t * t * (3 - 2 * t);
                for (int y = 0; y < height; y++)
                    picture.SetPixel(x, y, Blend(Blend(night, sky, .18 * x / 160), picture.GetPixel(x, y), t));
            }
            return picture;
        }

        private static void Ridge(Graphics g, SolidBrush b, Random random, Color color, int bottom, params int[] points)
        {
            b.Color = color;
            for (int i = 2; i < points.Length; i += 2)
            for (int x = points[i - 2]; x < points[i]; x++)
            {
                double t = (x - points[i - 2]) / (double)(points[i] - points[i - 2]);
                int y = (int)(points[i - 1] + (points[i + 1] - points[i - 1]) * t) + random.Next(-1, 2);
                if (y < bottom) g.FillRectangle(b, x, y, 1, bottom - y);
            }
        }

        private static void Tree(Graphics g, SolidBrush b, int x, int y, int h)
        {
            g.FillRectangle(b, x, y - h, 1, h + 1);
            for (int j = 1; j < h * .9; j++)
            {
                int size = (int)(j * .19 + j % Math.Max(2, h / 5) * .32);
                g.FillRectangle(b, x - size, y - h + j, 2 * size + 1, 1);
            }
        }
    }
}
