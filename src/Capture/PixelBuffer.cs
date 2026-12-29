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
