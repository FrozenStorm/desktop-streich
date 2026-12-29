using System;
using System.Drawing;

namespace DesktopStreich.Capture
{
    /// Wird die Anwendung per Doppelklick vom Desktop gestartet, ist ihr Icon gerade markiert.
    /// Der gleichmässige, halbtransparente Markierungskasten wird aus der Icon-Ebene herausgerechnet.
    static class HighlightRemover
    {
        public static void Clean(PixelBuffer layer, ShellItem item)
        {
            int size = item.IconRect.Width;
            int cx = item.IconRect.X + size / 2, cy = item.IconRect.Bottom + size / 7; // Lücke zwischen Symbol und Schrift
            int box = Get(layer, cx, cy);
            int a = (int)((uint)box >> 24);
            if (a == 0 || a > 230) return;
            for (int i = -3; i <= 3; i++) if (!Similar(Get(layer, cx + i * size / 8, cy), box)) return;

            int l = cx, r = cx, t = cy, b = cy;
            while (Get(layer, l - 1, cy) != 0 && cx - l < size * 2) l--;
            while (Get(layer, r + 1, cy) != 0 && r - cx < size * 2) r++;
            int column = l + 4;
            while (Get(layer, column, t - 1) != 0 && cy - t < size * 3) t--;
            while (Get(layer, column, b + 1) != 0 && b - cy < size * 3) b++;

            for (int y = t; y <= b; y++)
                for (int x = l; x <= r; x++)
                {
                    int i = y * layer.Width + x;
                    int edge = Math.Min(Math.Min(x - l, r - x), Math.Min(y - t, b - y));
                    int corner = Math.Min(x - l, r - x) + Math.Min(y - t, b - y);
                    layer.Data[i] = edge < 2 || corner < 7 ? 0 : Subtract(layer.Data[i], box, a);
                }
        }

        /// Umkehrung von "Pixel über Kasten".
        static int Subtract(int mixed, int box, int boxAlpha)
        {
            double alpha = 1 - (255 - (int)((uint)mixed >> 24)) / (double)(255 - boxAlpha);
            if (alpha < 0.05) return 0;
            int result = (int)(alpha * 255 + .5) << 24;
            for (int s = 0; s < 24; s += 8)
            {
                double c = ((mixed >> s) & 255) - ((box >> s) & 255) * (1 - alpha);
                result |= (int)Math.Max(0, Math.Min(alpha * 255, c + .5)) << s;
            }
            return result;
        }

        static bool Similar(int a, int b)
        {
            for (int s = 0; s < 32; s += 8) if (Math.Abs(((a >> s) & 255) - ((b >> s) & 255)) > 3) return false;
            return true;
        }

        static int Get(PixelBuffer p, int x, int y) { return x < 0 || y < 0 || x >= p.Width || y >= p.Height ? 0 : p.Data[y * p.Width + x]; }
    }
}
