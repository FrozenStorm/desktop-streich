using System;
using System.Collections.Generic;
using System.Drawing;

namespace DesktopStreich.Capture
{
    static class TaskbarReader
    {
        public static List<TaskbarInfo> Read(Rectangle bounds)
        {
            var result = new List<TaskbarInfo>();
            var windows = new List<IntPtr>();
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                string c = Native.ClassOf(h);
                if ((c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd") && Native.IsWindowVisible(h)) windows.Add(h);
                return true;
            }, IntPtr.Zero);

            foreach (IntPtr h in windows)
            {
                Rectangle full = Native.RectOf(h);
                Rectangle r = Rectangle.Intersect(full, bounds);
                if (Math.Min(r.Width, r.Height) < 8) continue; // automatisch ausgeblendet
                PixelBuffer pixels = IsUncovered(h, r) ? PixelBuffer.FromScreen(r) : null;
                if (pixels == null)
                {
                    PixelBuffer p = PixelBuffer.FromWindow(h, true);
                    if (p == null) continue;
                    pixels = p.Crop(new Rectangle(r.X - full.X, r.Y - full.Y, r.Width, r.Height));
                    pixels.MakeOpaque();
                }
                var bar = new TaskbarInfo { Handle = h, Image = new Sprite(pixels, new Point(r.X - bounds.X, r.Y - bounds.Y)) };
                result.Add(bar);
            }
            return result;
        }

        /// Der Bildschirm zeigt die Taskleiste inklusive Transparenz, sofern kein Fenster darüber liegt.
        static bool IsUncovered(IntPtr bar, Rectangle r)
        {
            for (int i = 0; i < 32; i++)
            {
                double f = (i + 0.5) / 32;
                bool wide = r.Width >= r.Height;
                var p = new Native.POINT
                {
                    X = wide ? r.X + (int)(f * r.Width) : r.X + r.Width / 2,
                    Y = wide ? r.Y + r.Height / 2 : r.Y + (int)(f * r.Height)
                };
                if (Native.GetAncestor(Native.WindowFromPoint(p), 2 /*GA_ROOT*/) != bar) return false;
            }
            return true;
        }
    }
}
