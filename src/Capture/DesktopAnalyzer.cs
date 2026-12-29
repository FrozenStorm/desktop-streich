using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace DesktopStreich.Capture
{
    /// Zerlegt den echten Desktop in Einzelteile. Liest nur, verändert nichts.
    static class DesktopAnalyzer
    {
        /// Gesamtfläche aller Monitore.
        public static Rectangle ScreenBounds()
        {
            return new Rectangle(Native.GetSystemMetrics(76), Native.GetSystemMetrics(77), Native.GetSystemMetrics(78), Native.GetSystemMetrics(79));
        }

        public static DesktopSnapshot Analyze(bool forceFallback)
        {
            var snap = new DesktopSnapshot { Bounds = ScreenBounds() };
            var monitors = new List<Rectangle>();
            Native.MonitorProc add = delegate(IntPtr m, IntPtr dc, ref Native.RECT r, IntPtr l)
            {
                monitors.Add(ToScene(snap, r.ToRectangle()));
                return true;
            };
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, add, IntPtr.Zero);

            IntPtr view = FindDesktopView();
            bool iconsVisible = view != IntPtr.Zero && Native.IsWindowVisible(Native.FindWindowEx(view, IntPtr.Zero, "SysListView32", null));
            List<ShellItem> items = iconsVisible ? ShellDesktop.ReadItems() : new List<ShellItem>();

            // Ab Windows 11 24H2 liegen Hintergrund und Icons in getrennten Ebenen, die Icons mit echtem Alphakanal.
            PixelBuffer wallpaper = null, layer = null;
            if (!forceFallback && view != IntPtr.Zero)
            {
                wallpaper = ReadWallpaperLayer(snap.Bounds);
                if (wallpaper != null) layer = ReadIconLayer(view, snap.Bounds);
            }

            WallpaperSettings settings = WallpaperSettings.Read();
            var drawn = new List<Sprite>();
            foreach (var m in monitors) drawn.Add(FallbackRenderer.RenderWallpaper(m, snap.Bounds, settings));

            if (layer != null)
            {
                var areas = new List<Rectangle>();
                foreach (var it in items) areas.Add(Rectangle.Union(it.IconRect, it.LabelArea));
                WallpaperCleaner.RemoveIcons(wallpaper, layer, areas, drawn);
                wallpaper.MakeOpaque();
                foreach (var m in monitors) snap.Wallpapers.Add(new Sprite(wallpaper.Crop(m), m.Location));
                if (iconsVisible) SplitIconLayer(snap, layer, items);
            }
            else
            {
                snap.UsedFallback = true;
                snap.Wallpapers = drawn;
                foreach (var item in items) snap.Icons.Add(FallbackRenderer.RenderIcon(item));
            }
            foreach (var item in items)
            {
                IconInfo info = snap.Icons.Find(delegate(IconInfo i) { return i.Source == item; });
                if (info != null)
                {
                    int bottom = info.Label != null ? info.Label.Bounds.Bottom : info.Icon.Bounds.Bottom;
                    info.Cell = Rectangle.FromLTRB(item.LabelArea.Left, item.IconRect.Top, item.LabelArea.Right, bottom + 3);
                    info.ShellId = item.ShellId;
                }
                item.Dispose();
            }

            return snap;
        }

        static Rectangle ToScene(DesktopSnapshot s, Rectangle r)
        {
            r.Offset(-s.Bounds.X, -s.Bounds.Y);
            return r;
        }

        static IntPtr FindDesktopView()
        {
            IntPtr found = IntPtr.Zero;
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                string c = Native.ClassOf(h);
                if (c == "Progman" || c == "WorkerW") found = Native.FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                return found == IntPtr.Zero;
            }, IntPtr.Zero);
            return found;
        }

        static PixelBuffer ReadWallpaperLayer(Rectangle bounds)
        {
            IntPtr progman = Native.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null);
            IntPtr worker = Native.FindWindowEx(progman, IntPtr.Zero, "WorkerW", null);
            if (worker == IntPtr.Zero || Native.RectOf(worker) != bounds) return null;
            return PixelBuffer.FromWindow(worker, true);
        }

        static PixelBuffer ReadIconLayer(IntPtr view, Rectangle bounds)
        {
            if (Native.RectOf(view) != bounds) return null;
            PixelBuffer p = PixelBuffer.FromWindow(view, false);
            if (p == null) return null;
            // Ohne brauchbaren Alphakanal ist entweder alles deckend oder Farbe steht auf Alpha 0.
            int transparent = 0;
            foreach (int c in p.Data)
            {
                if ((c & 0xFF000000) != 0) continue;
                if (c != 0) return null;
                transparent++;
            }
            return transparent > p.Data.Length / 10 ? p : null;
        }

        static void SplitIconLayer(DesktopSnapshot snap, PixelBuffer layer, List<ShellItem> items)
        {
            // Erst alle Symbole ausschneiden, dann die Schriftzüge aus dem, was übrig bleibt.
            foreach (var it in items) { HighlightRemover.Clean(layer, it); FindSplit(layer, it); }
            foreach (var it in items)
                snap.Icons.Add(new IconInfo { Source = it, Name = it.Name, Icon = Cut(layer, it.IconRect) });
            for (int i = 0; i < items.Count; i++)
                snap.Icons[i].Label = Cut(layer, items[i].LabelArea);
            snap.Icons.RemoveAll(delegate(IconInfo i) { return i.Icon == null && i.Label == null; });
            snap.Rest = Cut(layer, new Rectangle(0, 0, layer.Width, layer.Height));
        }

        /// Der Explorer meldet die Icon-Position nur ungefähr (Innenabstand je nach Skalierung).
        /// Die Trennlinie liegt in der Mitte der grössten Lücke zwischen Symbol und Schriftzug.
        static void FindSplit(PixelBuffer layer, ShellItem it)
        {
            int size = it.IconRect.Height, left = it.LabelArea.Left, width = it.LabelArea.Width;
            int from = it.IconRect.Bottom - 2, to = it.IconRect.Bottom + size / 3;
            int split = it.IconRect.Bottom + size / 9, best = 0, run = 0;
            for (int y = from; y < to; y++)
            {
                run = layer.FindContent(new Rectangle(left, y, width, 1)).IsEmpty ? run + 1 : 0;
                if (run > best) { best = run; split = y - run / 2; }
            }
            int bottom = it.LabelArea.Bottom;
            it.IconRect = Rectangle.FromLTRB(left, it.IconRect.Top, left + width, split);
            it.LabelArea = Rectangle.FromLTRB(left, split, left + width, Math.Max(split + 1, bottom));
        }

        static Sprite Cut(PixelBuffer layer, Rectangle area)
        {
            Rectangle r = layer.FindContent(area);
            if (r.IsEmpty) return null;
            var s = new Sprite(layer.Crop(r), r.Location);
            layer.Clear(r);
            return s;
        }
    }
}
