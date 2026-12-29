using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Point = System.Drawing.Point;

namespace DesktopStreich.Capture
{
    /// Ersatzweg für Windows-Versionen ohne getrennte Desktop-Ebenen: zeichnet Hintergrund, Icons und Schrift selbst.
    /// Sehr ähnlich, aber nicht pixelgenau.
    static class FallbackRenderer
    {
        /// monitor in Szenenkoordinaten, desktop = Gesamtfläche in Bildschirmkoordinaten.
        public static Sprite RenderWallpaper(Rectangle monitor, Rectangle desktop, WallpaperSettings settings)
        {
            var onScreen = new Rectangle(monitor.X + desktop.X, monitor.Y + desktop.Y, monitor.Width, monitor.Height);
            string file;
            settings.Files.TryGetValue(onScreen, out file);
            // Bei "Span" liegt ein Bild über allen Monitoren, sonst eines pro Monitor.
            bool span = settings.Fit == WallpaperFit.Span;
            double w = span ? desktop.Width : monitor.Width, h = span ? desktop.Height : monitor.Height;
            double ox = span ? -monitor.X : 0, oy = span ? -monitor.Y : 0;

            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (var dc = visual.RenderOpen())
            {
                int c = settings.Color;
                var color = System.Windows.Media.Color.FromRgb((byte)c, (byte)(c >> 8), (byte)(c >> 16));
                dc.DrawRectangle(new SolidColorBrush(color), null, new Rect(0, 0, monitor.Width, monitor.Height));
                BitmapSource img = Load(file);
                if (img != null)
                {
                    double iw = img.PixelWidth, ih = img.PixelHeight;
                    if (settings.Fit == WallpaperFit.Tile)
                        dc.DrawRectangle(new ImageBrush(img) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, iw, ih) }, null, new Rect(0, 0, w, h));
                    else
                    {
                        double sx = 1, sy = 1; // Center
                        if (settings.Fit == WallpaperFit.Stretch) { sx = w / iw; sy = h / ih; }
                        else if (settings.Fit == WallpaperFit.Fit) sx = sy = Math.Min(w / iw, h / ih);
                        else if (settings.Fit != WallpaperFit.Center) sx = sy = Math.Max(w / iw, h / ih);
                        dc.DrawImage(img, new Rect(ox + (w - iw * sx) / 2, oy + (h - ih * sy) / 2, iw * sx, ih * sy));
                    }
                }
            }
            return new Sprite(Render(visual, monitor.Width, monitor.Height), monitor.Location);
        }

        public static IconInfo RenderIcon(ShellItem item)
        {
            var info = new IconInfo { Source = item, Name = item.Name };
            // Innenabstand des Explorers über dem Symbol, den die gemeldete Position nicht enthält.
            int pad = item.IconRect.Height / 9;
            IntPtr bmp;
            if (((IShellItemImageFactory)item.Item).GetImage(item.IconRect.Size, 0x4 /*SIIGBF_ICONONLY*/, out bmp) == 0)
            {
                try
                {
                    PixelBuffer p = ReadBitmap(bmp, item.IconRect.Width, item.IconRect.Height);
                    if (p != null) info.Icon = new Sprite(p, new Point(item.IconRect.X, item.IconRect.Y + pad));
                }
                finally { Native.DeleteObject(bmp); }
            }

            Rectangle a = item.LabelArea;
            var face = new Typeface(System.Windows.SystemFonts.IconFontFamily, System.Windows.SystemFonts.IconFontStyle, System.Windows.SystemFonts.IconFontWeight, FontStretches.Normal);
            double scale = Native.GetDpiForWindow(Native.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null)) / 96.0;
            var text = new FormattedText(item.Name, CultureInfo.CurrentUICulture, System.Windows.FlowDirection.LeftToRight, face,
                System.Windows.SystemFonts.IconFontSize * scale, System.Windows.Media.Brushes.White, null, TextFormattingMode.Display, 1.0)
            {
                TextAlignment = TextAlignment.Center,
                MaxTextWidth = Math.Max(1, a.Width - 8),
                MaxLineCount = 2,
                Trimming = TextTrimming.CharacterEllipsis
            };
            var visual = new DrawingVisual { Effect = new DropShadowEffect { BlurRadius = 3, ShadowDepth = 1, Opacity = 0.9 } };
            using (var dc = visual.RenderOpen()) dc.DrawText(text, new System.Windows.Point(4, 3));
            PixelBuffer label = Render(visual, a.Width, (int)Math.Ceiling(text.Height) + 8);
            Rectangle c = label.FindContent(new Rectangle(0, 0, label.Width, label.Height));
            if (!c.IsEmpty) info.Label = new Sprite(label.Crop(c), new Point(a.X + c.X, a.Y + c.Y + pad));
            return info;
        }

        static PixelBuffer Render(Visual v, int w, int h)
        {
            var target = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            target.Render(v);
            return PixelBuffer.FromBitmap(target);
        }

        static PixelBuffer ReadBitmap(IntPtr bmp, int w, int h)
        {
            var bi = new Native.BITMAPINFO { Size = 40, Width = w, Height = -h, Planes = 1, BitCount = 32 };
            var p = new PixelBuffer(w, h);
            IntPtr dc = Native.CreateCompatibleDC(IntPtr.Zero);
            int lines = Native.GetDIBits(dc, bmp, 0, (uint)h, p.Data, ref bi, 0);
            Native.DeleteDC(dc);
            return lines == h ? p : null;
        }

        static BitmapSource Load(string file)
        {
            try
            {
                if (string.IsNullOrEmpty(file) || !File.Exists(file)) return null;
                var b = new BitmapImage();
                b.BeginInit();
                b.CacheOption = BitmapCacheOption.OnLoad;
                b.UriSource = new Uri(file);
                b.EndInit();
                return b;
            }
            catch (Exception) { return null; } // unbekanntes Bildformat: nur Hintergrundfarbe
        }
    }
}
