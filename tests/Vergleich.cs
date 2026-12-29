// Startet den Nachbau, vergleicht den Bildschirm Pixel für Pixel mit dem echten Desktop und prüft ESC.
using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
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
        if (a.Length > 2 && a[2] == "klick") return Klicks(exe, dir, v) ? 0 : 1; // nur den Klicktest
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

        ok &= Klicks(exe, dir, v);

        p = Process.Start(exe);
        Thread.Sleep(150);
        ok &= Escape(p, "ESC kurz nach dem Start");
        Console.WriteLine(ok ? "ALLES OK" : "FEHLER");
        return ok ? 0 : 1;
    }

    /// Ohne Klick passiert nichts, ein Klick startet die Raupe, ein Doppelklick auf sie öffnet das echte Programm.
    static bool Klicks(string exe, string dir, Rectangle v)
    {
        Process.Start(exe, "--export \"" + dir + "\\teile\"").WaitForExit();
        Match m = Regex.Match(File.ReadAllText(dir + "\\teile\\elemente.txt"), @"icon\d+ \{X=(\d+),Y=(\d+),Width=(\d+),Height=(\d+)\} (Papierkorb|Recycle Bin)");
        if (!m.Success) { Console.WriteLine("Klicktest übersprungen: kein Papierkorb auf dem Desktop"); return true; }
        int x = v.X + int.Parse(m.Groups[1].Value) + int.Parse(m.Groups[3].Value) / 2, y = v.Y + int.Parse(m.Groups[2].Value) + int.Parse(m.Groups[4].Value) / 2;
        var area = new Rectangle(x - 60, y - 40, 170, 110);
        Point mouse; GetCursorPos(out mouse);
        SetCursorPos(v.X + v.Width - 300, v.Y + v.Height / 2);

        Process p = Start(exe, "", Stopwatch.StartNew());
        Thread.Sleep(600);
        int[] a = Shot(area, null);
        Thread.Sleep(5000);
        int before = Different(a, Shot(area, null));
        SetCursorPos(x, y); Thread.Sleep(60); Click();
        SetCursorPos(x, y + 300);
        Thread.Sleep(3000);
        int after = Different(a, Shot(area, dir + "\\klick.png"));
        Console.WriteLine("Ohne Klick veränderte Pixel: " + before + ", 3 s nach dem Klick: " + after);

        IntPtr old = IntPtr.Zero; var known = new System.Collections.Generic.HashSet<IntPtr>();
        while ((old = FindWindowEx(IntPtr.Zero, old, "CabinetWClass", null)) != IntPtr.Zero) known.Add(old);
        SetCursorPos(x + 30, y + 4); Thread.Sleep(60); Click(); Thread.Sleep(80); Click();
        IntPtr w = IntPtr.Zero;
        for (int i = 0; i < 60 && w == IntPtr.Zero; i++)
        {
            Thread.Sleep(100);
            for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, "CabinetWClass", null)) != IntPtr.Zero; ) if (!known.Contains(h)) w = h;
        }
        Thread.Sleep(1200);
        bool front = false, stays = false, reset = false, gone;
        if (w != IntPtr.Zero)
        {
            RECT r; GetWindowRect(w, out r);
            var c = new Point((r.L + r.R) / 2, (r.T + r.B) / 2);
            front = GetAncestor(WindowFromPoint(c), 2) == w;
            Shot(v, dir + "\\offen.png");
            // Klick auf eine freie Stelle des Streichs darf das Fenster nicht verdecken.
            SetCursorPos(v.X + 20, v.Y + 20); Thread.Sleep(60); Click(); Thread.Sleep(400);
            stays = GetAncestor(WindowFromPoint(c), 2) == w;
        }
        gone = Escape(p, "ESC mit geöffnetem Programm");
        Thread.Sleep(300);
        if (w != IntPtr.Zero)
        {
            reset = IsWindowVisible(w) && (GetWindowLong(w, -20) & 8) == 0;
            PostMessage(w, 0x10, IntPtr.Zero, IntPtr.Zero);
        }
        SetCursorPos(mouse.X, mouse.Y);
        Console.WriteLine("Doppelklick auf Raupe: geöffnet " + (w != IntPtr.Zero) + ", davor sichtbar " + front + ", bleibt davor " + stays + ", nach ESC normal " + reset);
        return before == 0 && after > 500 && front && stays && reset && gone;
    }

    static void Click() { mouse_event(2, 0, 0, 0, IntPtr.Zero); mouse_event(4, 0, 0, 0, IntPtr.Zero); }
    static int Different(int[] a, int[] b) { int n = 0; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) n++; return n; }
    static int[] Shot(Rectangle r, string file)
    {
        var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb);
        using (var g = Graphics.FromImage(b)) g.CopyFromScreen(r.X, r.Y, 0, 0, r.Size);
        if (file != null) b.Save(file);
        return Read(b);
    }

    [DllImport("user32")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32")] static extern void mouse_event(uint f, int x, int y, int d, IntPtr e);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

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
