using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace DesktopStreich.Capture
{
    enum WallpaperFit { Center, Tile, Stretch, Fit, Fill, Span }

    /// Welche Bilddatei Windows auf welchem Monitor zeigt (in Bildschirmkoordinaten).
    sealed class WallpaperSettings
    {
        public WallpaperFit Fit = WallpaperFit.Fill;
        public int Color; // 0x00BBGGRR
        public readonly Dictionary<Rectangle, string> Files = new Dictionary<Rectangle, string>();

        public static WallpaperSettings Read()
        {
            var s = new WallpaperSettings();
            try
            {
                var d = (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
                int fit; uint count, color;
                if (d.GetPosition(out fit) == 0) s.Fit = (WallpaperFit)fit;
                if (d.GetBackgroundColor(out color) == 0) s.Color = (int)color;
                if (d.GetMonitorDevicePathCount(out count) != 0) return s;
                for (uint i = 0; i < count; i++)
                {
                    string id, file; Native.RECT r;
                    if (d.GetMonitorDevicePathAt(i, out id) == 0 && d.GetMonitorRECT(id, out r) == 0 && d.GetWallpaper(id, out file) == 0)
                        s.Files[r.ToRectangle()] = file;
                }
            }
            catch (COMException) { }
            catch (InvalidCastException) { }
            return s;
        }
    }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper
    {
        void _1();
        [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] out string file);
        [PreserveSig] int GetMonitorDevicePathAt(uint index, [MarshalAs(UnmanagedType.LPWStr)] out string monitor);
        [PreserveSig] int GetMonitorDevicePathCount(out uint count);
        [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out Native.RECT r);
        void _6();
        [PreserveSig] int GetBackgroundColor(out uint color);
        void _8();
        [PreserveSig] int GetPosition(out int position);
    }
}
