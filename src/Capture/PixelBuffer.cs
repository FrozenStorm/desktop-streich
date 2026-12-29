using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesktopStreich.Capture
{
    /// Rohpixel (BGRA, mit Alpha vormultipliziert). Grundlage für alle Elemente und Pixel-Effekte.
    sealed class PixelBuffer
    {
        public readonly int Width, Height;
        public readonly int[] Data;

        public PixelBuffer(int width, int height) : this(width, height, new int[width * height]) { }
        public PixelBuffer(int width, int height, int[] data) { Width = width; Height = height; Data = data; }

        public PixelBuffer Crop(Rectangle r)
        {
            var result = new PixelBuffer(r.Width, r.Height);
            for (int y = 0; y < r.Height; y++)
                Array.Copy(Data, (r.Y + y) * Width + r.X, result.Data, y * r.Width, r.Width);
            return result;
        }

        public void Clear(Rectangle r)
        {
            for (int y = r.Top; y < r.Bottom; y++) Array.Clear(Data, y * Width + r.X, r.Width);
        }

        public void MakeOpaque()
        {
            for (int i = 0; i < Data.Length; i++) Data[i] |= unchecked((int)0xFF000000);
        }

        /// Kleinstes Rechteck innerhalb von area, das alle nicht transparenten Pixel enthält.
        public Rectangle FindContent(Rectangle area)
        {
            area.Intersect(new Rectangle(0, 0, Width, Height));
            int l = int.MaxValue, t = int.MaxValue, r = -1, b = -1;
            for (int y = area.Top; y < area.Bottom; y++)
                for (int x = area.Left; x < area.Right; x++)
                    if ((Data[y * Width + x] & 0xFF000000) != 0)
                    {
                        if (x < l) l = x;
                        if (x > r) r = x;
                        if (y < t) t = y;
                        b = y;
                    }
            return r < 0 ? Rectangle.Empty : Rectangle.FromLTRB(l, t, r + 1, b + 1);
        }

        /// Bilineare Abtastung; Pixelmitten liegen bei .5, ausserhalb ist alles transparent.
        public int Sample(double x, double y)
        {
            x -= 0.5; y -= 0.5;
            int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
            int fx = (int)((x - x0) * 256), fy = (int)((y - y0) * 256);
            int a = Get(x0, y0), b = Get(x0 + 1, y0), c = Get(x0, y0 + 1), d = Get(x0 + 1, y0 + 1);
            if ((a | b | c | d) == 0) return 0;
            int result = 0;
            for (int s = 0; s < 32; s += 8)
            {
                int top = ((a >> s) & 255) * (256 - fx) + ((b >> s) & 255) * fx;
                int bottom = ((c >> s) & 255) * (256 - fx) + ((d >> s) & 255) * fx;
                result |= ((top * (256 - fy) + bottom * fy + 32768) >> 16) << s;
            }
            return result;
        }

        int Get(int x, int y) { return x < 0 || y < 0 || x >= Width || y >= Height ? 0 : Data[y * Width + x]; }

        /// Vormultiplizierte Farbe über den vorhandenen Pixel legen.
        public void Blend(int x, int y, int color)
        {
            int i = y * Width + x, old = Data[i], inverse = 255 - (int)((uint)color >> 24);
            if (old == 0 || inverse == 0) { Data[i] = color; return; }
            int result = 0;
            for (int s = 0; s < 32; s += 8)
                result |= Math.Min(255, ((color >> s) & 255) + (((old >> s) & 255) * inverse + 127) / 255) << s;
            Data[i] = result;
        }

        /// Kreis mit geglättetem Rand.
        public void Disc(double cx, double cy, double radius, int r, int g, int b, double opacity)
        {
            Line(cx, cy, cx, cy, radius, r, g, b, opacity);
        }

        public void Line(double x1, double y1, double x2, double y2, double radius, int r, int g, int b)
        {
            Line(x1, y1, x2, y2, radius, r, g, b, 1);
        }

        void Line(double x1, double y1, double x2, double y2, double radius, int r, int g, int b, double opacity)
        {
            if (radius <= 0) return;
            int left = Math.Max(0, (int)(Math.Min(x1, x2) - radius - 1)), right = Math.Min(Width - 1, (int)(Math.Max(x1, x2) + radius + 1));
            int top = Math.Max(0, (int)(Math.Min(y1, y2) - radius - 1)), bottom = Math.Min(Height - 1, (int)(Math.Max(y1, y2) + radius + 1));
            double dx = x2 - x1, dy = y2 - y1, len = dx * dx + dy * dy;
            for (int y = top; y <= bottom; y++)
                for (int x = left; x <= right; x++)
                {
                    double px = x + 0.5 - x1, py = y + 0.5 - y1;
                    double t = len == 0 ? 0 : Math.Max(0, Math.Min(1, (px * dx + py * dy) / len));
                    double ex = px - t * dx, ey = py - t * dy;
                    double a = Math.Max(0, Math.Min(1, radius + 0.5 - Math.Sqrt(ex * ex + ey * ey))) * opacity;
                    if (a > 0) Blend(x, y, (int)(a * 255) << 24 | (int)(a * r) << 16 | (int)(a * g) << 8 | (int)(a * b));
                }
        }

        public BitmapSource ToBitmap()
        {
            var bmp = BitmapSource.Create(Width, Height, 96, 96, PixelFormats.Pbgra32, null, Data, Width * 4);
            bmp.Freeze();
            return bmp;
        }

        public static PixelBuffer FromBitmap(BitmapSource source)
        {
            var c = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
            var p = new PixelBuffer(c.PixelWidth, c.PixelHeight);
            c.CopyPixels(p.Data, p.Width * 4, 0);
            return p;
        }

        public void SavePng(string file)
        {
            var e = new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(ToBitmap()));
            using (var s = File.Create(file)) e.Save(s);
        }

        /// Fensterinhalt lesen, auch wenn er verdeckt ist. composed = inklusive DirectX-Inhalte, aber ohne Alpha.
        public static PixelBuffer FromWindow(IntPtr window, bool composed)
        {
            Rectangle r = Native.RectOf(window);
            if (r.Width <= 0 || r.Height <= 0) return null;
            bool ok = false;
            var p = Draw(r.Width, r.Height, delegate(IntPtr dc) { ok = Native.PrintWindow(window, dc, composed ? 2u : 0u); });
            return ok ? p : null;
        }

        public static PixelBuffer FromScreen(Rectangle r)
        {
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            try
            {
                var p = Draw(r.Width, r.Height, delegate(IntPtr dc)
                {
                    Native.BitBlt(dc, 0, 0, r.Width, r.Height, screen, r.X, r.Y, 0x00CC0020 /*SRCCOPY*/);
                });
                p.MakeOpaque();
                return p;
            }
            finally { Native.ReleaseDC(IntPtr.Zero, screen); }
        }

        static PixelBuffer Draw(int w, int h, Action<IntPtr> draw)
        {
            var bi = new Native.BITMAPINFO { Size = 40, Width = w, Height = -h, Planes = 1, BitCount = 32 };
            IntPtr bits, dc = Native.CreateCompatibleDC(IntPtr.Zero);
            IntPtr dib = Native.CreateDIBSection(IntPtr.Zero, ref bi, 0, out bits, IntPtr.Zero, 0);
            if (dib == IntPtr.Zero) { Native.DeleteDC(dc); throw new OutOfMemoryException("CreateDIBSection"); }
            IntPtr old = Native.SelectObject(dc, dib);
            try
            {
                draw(dc);
                Native.GdiFlush();
                var p = new PixelBuffer(w, h);
                Marshal.Copy(bits, p.Data, 0, p.Data.Length);
                return p;
            }
            finally
            {
                Native.SelectObject(dc, old);
                Native.DeleteObject(dib);
                Native.DeleteDC(dc);
            }
        }
    }
}
