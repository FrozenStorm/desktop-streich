using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopStreich.Capture
{
    /// Windows liefert den Hintergrund nur mit den Icons darauf. Hier werden sie herausgerechnet,
    /// damit unter bewegten Icons und Schriftzügen der echte Hintergrund zum Vorschein kommt.
    static class WallpaperCleaner
    {
        const int MaxUnblendAlpha = 200; // darüber wird der Rundungsfehler beim Zurückrechnen zu gross

        /// wallpaper: Hintergrund mit Icons, icons: Icon-Ebene mit Alpha, areas: Umgebung je Icon,
        /// drawn: selbst gezeichnete Hintergrundbilder je Monitor.
        public static void RemoveIcons(PixelBuffer wallpaper, PixelBuffer icons, List<Rectangle> areas, List<Sprite> drawn)
        {
            int w = wallpaper.Width, h = wallpaper.Height;
            var open = new bool[w * h];
            for (int i = 0; i < open.Length; i++)
            {
                int a = (int)((uint)icons.Data[i] >> 24);
                if (a == 0) continue;
                if (a <= MaxUnblendAlpha) wallpaper.Data[i] = Unblend(wallpaper.Data[i], icons.Data[i], a);
                else open[i] = true;
            }

            foreach (Rectangle area in areas)
            {
                Rectangle r = Rectangle.Intersect(area, new Rectangle(0, 0, w, h));
                Sprite file = drawn.Find(delegate(Sprite s) { return s.Bounds.Contains(r); });
                if (file != null && Matches(wallpaper, icons, file, r)) CopyFrom(file, wallpaper, open, r);
            }
            Interpolate(wallpaper, open);
        }

        static int Unblend(int mixed, int icon, int a)
        {
            int result = unchecked((int)0xFF000000);
            for (int s = 0; s < 24; s += 8)
            {
                int c = ((((mixed >> s) & 255) - ((icon >> s) & 255)) * 255 + (255 - a) / 2) / (255 - a);
                result |= Math.Max(0, Math.Min(255, c)) << s;
            }
            return result;
        }

        /// Stimmt das selbst gezeichnete Bild rund um das Icon mit dem echten überein?
        static bool Matches(PixelBuffer real, PixelBuffer icons, Sprite file, Rectangle r)
        {
            long sum = 0, n = 0;
            for (int y = r.Top; y < r.Bottom; y++)
                for (int x = r.Left; x < r.Right; x++)
                {
                    int i = y * real.Width + x;
                    if (icons.Data[i] != 0) continue;
                    int a = real.Data[i], b = At(file, x, y);
                    for (int s = 0; s < 24; s += 8) sum += Math.Abs(((a >> s) & 255) - ((b >> s) & 255));
                    n += 3;
                }
            return n > 0 && sum <= n * 4;
        }

        static int At(Sprite s, int x, int y)
        {
            return s.Pixels.Data[(y - s.Position.Y) * s.Pixels.Width + x - s.Position.X];
        }

        static void CopyFrom(Sprite file, PixelBuffer target, bool[] open, Rectangle r)
        {
            for (int y = r.Top; y < r.Bottom; y++)
                for (int x = r.Left; x < r.Right; x++)
                {
                    int i = y * target.Width + x;
                    if (!open[i]) continue;
                    target.Data[i] = At(file, x, y);
                    open[i] = false;
                }
        }

        /// Notlösung ohne passende Bilddatei: Lücken aus den nächsten bekannten Pixeln links/rechts/oben/unten füllen.
        static void Interpolate(PixelBuffer p, bool[] open)
        {
            int w = p.Width, h = p.Height;
            int[] dx = { -1, 1, 0, 0 }, dy = { 0, 0, -1, 1 };
            for (int i = 0; i < open.Length; i++)
            {
                if (!open[i]) continue;
                double r = 0, g = 0, b = 0, sum = 0;
                for (int d = 0; d < 4; d++)
                {
                    int x = i % w, y = i / w, n = 0;
                    do { x += dx[d]; y += dy[d]; n++; }
                    while (x >= 0 && y >= 0 && x < w && y < h && open[y * w + x]);
                    if (x < 0 || y < 0 || x >= w || y >= h) continue;
                    int c = p.Data[y * w + x];
                    double f = 1.0 / n;
                    r += f * ((c >> 16) & 255); g += f * ((c >> 8) & 255); b += f * (c & 255); sum += f;
                }
                if (sum > 0)
                    p.Data[i] = unchecked((int)0xFF000000) | (int)(r / sum + .5) << 16 | (int)(g / sum + .5) << 8 | (int)(b / sum + .5);
            }
        }
    }
}
