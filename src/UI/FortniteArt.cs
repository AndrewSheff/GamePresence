using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace GamePresence
{
    // Original vector illustrations drawn locally. No game textures or network requests.
    internal static class FortniteIcons
    {
        private static Color Ink(int rgb) { return Color.FromArgb(255, Color.FromArgb(rgb)); }

        private static void Shape(Graphics g, int color, params float[] xy)
        {
            var points = new PointF[xy.Length / 2];
            for (int i = 0; i < points.Length; i++) points[i] = new PointF(xy[i * 2], xy[i * 2 + 1]);
            using (var brush = new SolidBrush(Ink(color))) g.FillPolygon(brush, points);
        }

        private static void Sun(Graphics g, int color, float x, float y, float size)
        {
            using (var brush = new SolidBrush(Ink(color))) g.FillEllipse(brush, x, y, size, size);
        }

        private static void Spark(Graphics g, int x, int y, int r)
        {
            Shape(g, 0xfffbe1, x, y-r, x+1, y-1, x+r, y, x+1, y+1, x, y+r, x-1, y+1, x-r, y, x-1, y-1);
        }

        private static void Crown(Graphics g)
        {
            Shape(g, 0xa34819, 10,25, 26,35, 40,13, 54,35, 70,25, 61,61, 19,61);
            Shape(g, 0xffce32, 10,22, 27,33, 40,11, 53,33, 70,22, 61,54, 19,54);
            Shape(g, 0xfff7a4, 10,22, 27,33, 40,11, 40,24, 27,41);
            Shape(g, 0xffed69, 40,11, 53,33, 70,22, 54,44);
            Shape(g, 0xf48b21, 14,36, 28,46, 40,34, 52,46, 66,36, 61,54, 19,54);
            Shape(g, 0xfff5a4, 18,51, 62,51, 61,58, 19,58);
            Shape(g, 0xffb92c, 40,53, 62,51, 61,58, 40,58);
            Shape(g, 0x8e390f, 40,29, 47,39, 40,48, 33,39);
            Shape(g, 0x1aceee, 40,30, 46,38, 40,45, 34,38);
            Shape(g, 0xc2ffff, 40,30, 40,38, 34,38);
        }

        private static void Tree(Graphics g, int x, int y, int height)
        {
            float a = height / 3f;
            Shape(g, 0x104563, x,y-height, x+a*.8f,y-height*.4f, x+a*.4f,y-height*.4f,
                x+a,y, x-a,y, x-a*.4f,y-height*.4f, x-a*.8f,y-height*.4f);
            Shape(g, 0x0cb489, x,y-height, x,y, x-a,y, x-a*.4f,y-height*.4f, x-a*.8f,y-height*.4f);
        }

        private static void Island(Graphics g, bool storm)
        {
            Shape(g, 0x1e2154, 3,48, 74,48, 59,62, 51,61, 42,71, 34,64, 27,65, 10,55);
            Shape(g, 0x59348d, 5,48, 26,50, 35,64, 28,61, 21,62);
            Shape(g, 0x9652ac, 43,50, 60,50, 51,61, 46,59, 42,67);
            Shape(g, 0x099480, 3,46, 25,39, 49,38, 75,45, 64,52, 32,55, 10,51);
            Shape(g, storm ? 0x73e9dd : 0x9de863, 3,46, 25,38, 48,37, 75,45, 60,49, 32,51);
            Shape(g, 0x3ac3f6, 34,39, 43,39, 40,42, 50,45, 37,50, 38,73, 30,62, 30,50, 41,46, 31,44);
            Shape(g, 0xc7ffff, 32,51, 34,51, 34,65);
            Shape(g, 0xffe0a1, 42,30, 57,30, 57,42, 42,42);
            Shape(g, 0xe89158, 52,30, 59,30, 59,42, 52,42);
            Shape(g, 0xcc334a, 38,32, 46,23, 54,23, 62,32);
            Shape(g, 0xff7952, 38,32, 46,23, 54,32);
            Shape(g, 0x352856, 45,35, 49,35, 49,42, 45,42);
            Tree(g, 23,41,23);
            Tree(g, 15,46,14);
            Tree(g, 62,44,15);
            if (storm)
            {
                Shape(g, 0xd8fcff, 48,0, 30,17, 38,17, 31,31, 51,12, 43,12, 57,0);
                using (var pen = new Pen(Ink(0xe0b3ff), 2.3f)) g.DrawArc(pen, 0,29,80,27, 323, 233);
            }
            else
            {
                Shape(g, 0x173c70, 29,16, 40,23, 51,16, 41,26, 39,26);
                Shape(g, 0x303a8c, 20,16, 28,9, 41,7, 53,10, 60,17, 45,15, 40,18, 33,15);
                Shape(g, 0xffee63, 20,16, 28,9, 41,7, 53,10, 60,17, 47,13, 40,16, 32,13);
            }
        }

        internal static Bitmap Draw(FortniteArt art, bool badge, int size)
        {
            var image = new Bitmap(size, size);
            using (var g = Graphics.FromImage(image))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.ScaleTransform(size / 80f, size / 80f);
                if (badge)
                {
                    g.Clear(Ink(0x17234d));
                    if (art == FortniteArt.Summit) Crown(g);
                    else if (art == FortniteArt.Crown)
                        Shape(g, 0xffe484, 40,8, 49,28, 71,31, 55,47, 59,69, 40,58, 21,69, 25,47, 9,31, 31,28);
                    else if (art == FortniteArt.Storm)
                        Shape(g, 0xe7b1ff, 44,7, 16,45, 36,45, 29,73, 65,29, 44,29, 54,7);
                    else
                    {
                        using (var pen = new Pen(Ink(0x95f1ff), 6))
                        {
                            g.DrawEllipse(pen, 18,18,44,44);
                            g.DrawLine(pen,40,8,40,25); g.DrawLine(pen,40,55,40,72);
                            g.DrawLine(pen,8,40,25,40); g.DrawLine(pen,55,40,72,40);
                        }
                        Sun(g, 0xffeb84, 35,35,10);
                    }
                    return image;
                }
                bool storm = art == FortniteArt.Storm;
                bool warm = art == FortniteArt.Sunset || art == FortniteArt.Fight;
                bool win = art == FortniteArt.Crown;
                int top = storm ? 0x371378 : warm ? 0x8339b0 : win ? 0x1155ca : 0x2862d1;
                int bottom = storm ? 0xda58ff : warm ? 0xffb059 : 0x4bf0ed;
                using (var sky = new LinearGradientBrush(new Rectangle(0,0,80,80), Ink(top), Ink(bottom), 78f))
                    g.FillRectangle(sky, 0,0,80,80);
                Sun(g, storm ? 0xaf77ff : warm ? 0xffdc84 : 0x9bf7fa, 5,12,31);
                Shape(g, 0xfff6f6, 0,27, 32,24, 24,27, 0,29);
                Shape(g, 0xffedf3, 53,18, 80,14, 80,17);
                Shape(g, 0x6356b3, 0,60, 16,49, 27,53, 54,37, 80,54, 80,80, 0,80);
                Shape(g, 0x303675, 0,64, 24,55, 52,66, 80,45, 80,80, 0,80);
                Shape(g, 0x162459, 0,62, 32,74, 80,59, 80,80, 0,80);
                if (win)
                {
                    for (int i = -1; i <= 6; i++)
                        Shape(g, 0x83f5ff, 40,53, i * 18 - 16,0, i * 18 - 10,0);
                    Crown(g);
                    Spark(g, 15,15,5); Spark(g, 61,10,4); Spark(g, 32,64,4);
                }
                else if (art == FortniteArt.Summit)
                {
                    Shape(g, 0x222e74, 2,71, 44,25, 80,70);
                    Shape(g, 0x4666ba, 2,71, 44,25, 38,55);
                    Shape(g, 0xc7f8ff, 24,47, 44,25, 60,45, 46,38, 40,44, 38,39);
                    Shape(g, 0xffefc5, 42,6, 45,6, 45,27, 42,27);
                    Shape(g, 0xffb52a, 45,6, 69,12, 45,19);
                    Tree(g, 12,68,26); Tree(g, 65,61,17);
                }
                else Island(g, storm);
                Spark(g, 9,38,3); Spark(g, 68,24,4);
            }
            return image;
        }
    }
}
