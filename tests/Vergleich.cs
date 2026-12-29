// Startet den Nachbau, vergleicht den Bildschirm Pixel für Pixel mit dem echten Desktop und prüft ESC.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

static class Vergleich
{
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32")] static extern int GetSystemMetrics(int i);
    [DllImport("user32")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32")] static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    static readonly System.Collections.Generic.List<Rectangle> Bars = new System.Collections.Generic.List<Rectangle>();
    struct RECT { public int L, T, R, B; }

    static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string exe = a[0], dir = a[1];
        var v = new Rectangle(GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79));
        IntPtr progman = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null);
        IntPtr before = GetForegroundWindow();

        // Soll: echter Desktop ohne Fenster, darüber die echten Taskleisten vom Bildschirm.
        var soll = new Bitmap(v.Width, v.Height, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(soll))
        {
            IntPtr dc = g.GetHdc(); PrintWindow(progman, dc, 2); g.ReleaseHdc(dc);
            foreach (string c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
                for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, c, null)) != IntPtr.Zero; )
                {
                    RECT r; GetWindowRect(h, out r);
                    Bars.Add(Rectangle.FromLTRB(r.L, r.T, r.R, r.B));
                    g.CopyFromScreen(r.L, r.T, r.L - v.X, r.T - v.Y, new Size(r.R - r.L, r.B - r.T));
                }
        }

        var sw = Stopwatch.StartNew();
        Process p = Start(exe, "--still", sw);
        Thread.Sleep(700);
        var ist = new Bitmap(v.Width, v.Height, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(ist)) g.CopyFromScreen(v.X, v.Y, 0, 0, v.Size);
        bool ok = Compare(soll, ist, v, Path.Combine(dir, "abweichung.png"));
        ist.Save(Path.Combine(dir, "nachbau.png"));
        ok &= Escape(p, "ESC mit Fokus");

        // Vollast: viele Raupen und beide Taskleisten schmelzen.
        string fps = Path.Combine(dir, "bildrate.txt");
        File.Delete(fps);
        p = Start(exe, "--ab 24 --messen \"" + fps + "\"", Stopwatch.StartNew());
        Thread.Sleep(1500);
        SetForegroundWindow(before); // Fokus wegnehmen
        Thread.Sleep(4500);
        using (var g = Graphics.FromImage(ist)) g.CopyFromScreen(v.X, v.Y, 0, 0, v.Size);
        ist.Save(Path.Combine(dir, "streich.png"));
        int pid; GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        ok &= Escape(p, "ESC während des Streichs" + (pid == p.Id ? " (Fokus blieb beim Nachbau)" : " ohne Fokus"));
        Console.WriteLine(File.Exists(fps) ? File.ReadAllText(fps) : "keine Messung (hart beendet)");

        p = Process.Start(exe);
        Thread.Sleep(150);
        ok &= Escape(p, "ESC kurz nach dem Start");
        Console.WriteLine(ok ? "ALLES OK" : "FEHLER");
        return ok ? 0 : 1;
    }

    static Process Start(string exe, string args, Stopwatch sw)
    {
        Process p = Process.Start(exe, args);
        while (FindWindowEx(IntPtr.Zero, IntPtr.Zero, null, "DesktopStreich") == IntPtr.Zero)
        {
            if (p.HasExited || sw.ElapsedMilliseconds > 15000) throw new Exception("Nachbau startet nicht, siehe %TEMP%\\DesktopStreich.log");
            Thread.Sleep(10);
        }
        Console.WriteLine("Fenster nach " + sw.ElapsedMilliseconds + " ms");
        return p;
    }

    static bool Escape(Process p, string what)
    {
        var sw = Stopwatch.StartNew();
        keybd_event(0x1B, 1, 0, IntPtr.Zero); keybd_event(0x1B, 1, 2, IntPtr.Zero);
        bool gone = p.WaitForExit(3000);
        Console.WriteLine(what + ": " + (gone ? "beendet nach " + sw.ElapsedMilliseconds + " ms, Code " + p.ExitCode : "NICHT beendet"));
        if (!gone) p.Kill();
        return gone;
    }

    static bool Compare(Bitmap x, Bitmap y, Rectangle v, string file)
    {
        int[] a = Read(x), b = Read(y), d = new int[a.Length];
        int desktop = 0, max = 0, taskbar = 0;
        for (int i = 0; i < a.Length; i++)
        {
            int e = 0;
            for (int s = 0; s < 24; s += 8) e = Math.Max(e, Math.Abs(((a[i] >> s) & 255) - ((b[i] >> s) & 255)));
            if (e == 0) continue;
            var pt = new Point(i % v.Width + v.X, i / v.Width + v.Y);
            // Flächen ohne Monitor werden nicht dargestellt.
            if (!Array.Exists(Monitors(), delegate(Rectangle m) { return m.Contains(pt); })) continue;
            d[i] = 0xFFFFFF;
            if (Bars.Exists(delegate(Rectangle m) { return m.Contains(pt); })) taskbar++;
            else { desktop++; max = Math.Max(max, e); }
        }
        Console.WriteLine("Desktop: " + desktop + " abweichende Pixel, grösste Farbabweichung " + max + " von 255. Taskleisten: " + taskbar + " abweichende Pixel");
        var o = new Bitmap(x.Width, x.Height, PixelFormat.Format32bppRgb);
        var bd = o.LockBits(new Rectangle(0, 0, o.Width, o.Height), ImageLockMode.WriteOnly, o.PixelFormat);
        Marshal.Copy(d, 0, bd.Scan0, d.Length); o.UnlockBits(bd); o.Save(file);
        return max <= 2 && taskbar < 5000; // 1-2 Stufen Rundung; Uhr und Infobereich dürfen sich zwischendurch ändern
    }

    static Rectangle[] _monitors;
    delegate bool MP(IntPtr m, IntPtr dc, ref RECT r, IntPtr l);
    [DllImport("user32")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr c, MP p, IntPtr l);
    static Rectangle[] Monitors()
    {
        if (_monitors != null) return _monitors;
        var list = new System.Collections.Generic.List<Rectangle>();
        MP cb = delegate(IntPtr m, IntPtr dc, ref RECT r, IntPtr l) { list.Add(Rectangle.FromLTRB(r.L, r.T, r.R, r.B)); return true; };
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
        return _monitors = list.ToArray();
    }

    static int[] Read(Bitmap b)
    {
        var bd = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        var p = new int[b.Width * b.Height];
        Marshal.Copy(bd.Scan0, p, 0, p.Length); b.UnlockBits(bd);
        return p;
    }
}
