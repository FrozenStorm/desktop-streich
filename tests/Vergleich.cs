// Prüft den Streich auf dem laufenden System. Minimiert kurz alle Fenster (und stellt sie wieder her) und bewegt die Maus.
using System;
using System.Collections.Generic;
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
    static string _exe, _dir;
    static Rectangle _screen;
    static bool _ok = true;

    static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8;
        _exe = a[0]; _dir = a[1];
        _screen = new Rectangle(GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79));
        Point mouse; GetCursorPos(out mouse);
        List<IntPtr> open = OpenWindows();
        try
        {
            if (a.Length < 3) StartBehindWindows(); // drittes Argument: nur den Klicktest
            Prank();
            if (a.Length < 3) Load();
        }
        finally
        {
            for (int i = open.Count - 1; i >= 0; i--) if (IsIconic(open[i])) ShowWindow(open[i], 9 /*RESTORE*/);
            SetCursorPos(mouse.X, mouse.Y);
        }
        Console.WriteLine(_ok ? "ALLES OK" : "FEHLER");
        return _ok ? 0 : 1;
    }

    static void Check(string what, bool good) { Console.WriteLine((good ? "ok      " : "FEHLER  ") + what); _ok &= good; }

    static void StartBehindWindows()
    {
        IntPtr focus = GetForegroundWindow(), progman = FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null);
        var before = new List<IntPtr>();
        foreach (Point p in Grid()) before.Add(RootAt(p));
        Process run = Start("");
        IntPtr stage = Stage();
        Thread.Sleep(600);
        int moved = 0, desktop = 0, n = 0;
        foreach (Point p in Grid())
        {
            IntPtr old = before[n++], now = RootAt(p);
            if (old == progman) { desktop++; if (now != stage) moved++; }
            else if (now != old) moved++;
        }
        Check("Offene Fenster und Taskleisten unverändert sichtbar (" + moved + " von " + n + " Messpunkten anders, " + desktop + " auf dem Desktop)", moved == 0);
        CheckBars("nach dem Start");
        Check("Fokus bleibt beim bisherigen Programm", GetForegroundWindow() == focus);

        int[] real = Print(progman, null), copy = Print(stage, "nachbau.png");
        int diff = 0, max = 0;
        for (int i = 0; i < real.Length; i++)
        {
            int e = 0;
            for (int s = 0; s < 24; s += 8) e = Math.Max(e, Math.Abs(((real[i] >> s) & 255) - ((copy[i] >> s) & 255)));
            if (e == 0) continue;
            diff++; max = Math.Max(max, e);
        }
        Check("Nachbau gleicht dem Desktop: " + diff + " abweichende Pixel, höchstens um " + max + " von 255", max <= 2);
        Quit(run, "Beenden vor dem ersten Klick");
    }

    static void Prank()
    {
        Process.Start(_exe, "--export \"" + _dir + "\\teile\"").WaitForExit();
        string parts = File.ReadAllText(_dir + "\\teile\\elemente.txt");
        Match m = Regex.Match(parts, @"icon\d+ \{X=(\d+),Y=(\d+),Width=(\d+),Height=(\d+)\} (Papierkorb|Recycle Bin)");
        if (!m.Success) { Console.WriteLine("Klicktest übersprungen: kein Papierkorb auf dem Desktop"); return; }
        int x = _screen.X + Int(m, 1) + Int(m, 3) / 2, y = _screen.Y + Int(m, 2) + Int(m, 4) / 2;
        var icon = new Rectangle(x - 60, y - 40, 170, 110);
        var bars = new List<Rectangle>();
        foreach (Match b in Regex.Matches(parts, @"taskleiste\d+ \{X=(\d+),Y=(\d+),Width=(\d+),Height=(\d+)\}"))
            bars.Add(new Rectangle(_screen.X + Int(b, 1), _screen.Y + Int(b, 2), Int(b, 3), Int(b, 4)));

        Process run = Start("");
        IntPtr stage = Stage();
        SetCursorPos(x, y + 300);
        ShowDesktop();
        Check("Nachbau bleibt bei \"Desktop anzeigen\" sichtbar", RootAt(new Point(x, y)) == stage);
        int[] still = Shot(icon, null);
        Thread.Sleep(3000);
        Check("Ohne Klick bewegt sich nichts", Different(still, Shot(icon, null)) == 0);

        // Leere Stellen anklicken (auf jedem Monitor), auch doppelt: Taskleisten bleiben echt und vorne, nichts startet.
        foreach (Rectangle b in bars)
        {
            SetCursorPos(b.X + b.Width / 2 + 200, b.Y - 60); Thread.Sleep(60);
            Click(); Thread.Sleep(80); Click(); Thread.Sleep(900);
            CheckBars("nach Klick auf leere Stelle");
        }
        SetCursorPos(x, y + 300); Thread.Sleep(300);
        Check("Leere Stelle startet den Streich nicht", Different(still, Shot(icon, null)) == 0);

        var before = new List<int[]>();
        foreach (Rectangle b in bars) before.Add(Shot(b, "leiste" + before.Count + "-vorher.png"));
        SetCursorPos(x, y); Thread.Sleep(60); Click();
        Thread.Sleep(20);
        SetCursorPos(x, y + 300);
        Thread.Sleep(1000);
        for (int i = 0; i < bars.Count; i++)
        {
            IntPtr top = RootAt(Middle(bars[i]));
            int d = Different(before[i], Shot(bars[i], "leiste" + i + "-nachher.png"));
            Check("Taskleiste " + i + " abgedeckt, " + d + " Pixel anders als vorher", Pid(top) == run.Id && d < 1500);
        }
        Key(0x5B); Thread.Sleep(700); Key(0x5B); Thread.Sleep(500); // Startmenü auf und zu
        foreach (Rectangle b in bars) Check("Taskleiste bleibt nach dem Startmenü abgedeckt", Pid(RootAt(Middle(b))) == run.Id);
        Check("Angeklicktes Icon ist unterwegs", Different(still, Shot(icon, "klick.png")) > 500);

        // Doppelklick auf die Raupe öffnet den echten Papierkorb. Sie kriecht, darum zwei Versuche.
        // Nicht weiter rechts oder später klicken: dort liegen andere Icons, die sonst wirklich starten.
        var known = Windows("CabinetWClass");
        IntPtr w = IntPtr.Zero;
        for (int t = 0; t < 2 && w == IntPtr.Zero; t++)
        {
            SetCursorPos(x + 28 + 14 * t, y + 4); Thread.Sleep(60); Click(); Thread.Sleep(80); Click();
            for (int i = 0; i < 20 && w == IntPtr.Zero; i++)
            {
                Thread.Sleep(100);
                foreach (IntPtr h in Windows("CabinetWClass")) if (!known.Contains(h) && IsWindowVisible(h)) w = h;
            }
        }
        Thread.Sleep(1000);
        Point c = Point.Empty;
        if (w != IntPtr.Zero) { RECT r; GetWindowRect(w, out r); c = new Point((r.L + r.R) / 2, (r.T + r.B) / 2); }
        Check("Doppelklick auf Raupe öffnet das Programm sichtbar", w != IntPtr.Zero && RootAt(c) == w);
        SetCursorPos(x, y + 900); Thread.Sleep(60); Click(); Thread.Sleep(300);
        Check("Klick auf den Hintergrund verdeckt es nicht", w != IntPtr.Zero && RootAt(c) == w);
        if (bars.Count > 0)
        {
            // Klick auf die Leiste: schmilzt sofort an dieser Stelle, die zweite folgt 5 s später.
            var spot = new Rectangle(Middle(bars[0]).X - 40, bars[0].Y, 80, bars[0].Height);
            int[] solid = Shot(spot, null);
            int[] other = bars.Count > 1 ? Shot(bars[1], null) : null;
            SetCursorPos(Middle(bars[0]).X, Middle(bars[0]).Y); Thread.Sleep(60); Click();
            SetCursorPos(x, y + 300);
            Thread.Sleep(2500);
            int melted = Different(solid, Shot(spot, null));
            Shot(bars[0], "schmelzen.png");
            Check("Angeklickte Taskleiste schmilzt nach 2.5 s (" + melted + " von " + solid.Length + " Pixeln anders)", melted > solid.Length / 5);
            if (other != null)
            {
                Check("Andere Taskleiste ist noch ganz", Different(other, Shot(bars[1], null)) < 1500);
                Thread.Sleep(4500);
                Check("Andere Taskleiste folgt", Different(other, Shot(bars[1], null)) > 1500);
            }
        }

        Shot(_screen, "offen.png");
        Quit(run, "Beenden mit geöffnetem Programm");
        Thread.Sleep(200);
        Check("Echte Taskleiste ist danach wieder da", Pid(RootAt(Middle(bars[0]))) != run.Id && ClassOf(RootAt(Middle(bars[0]))) == "Shell_TrayWnd" || bars.Count == 0);
        if (w != IntPtr.Zero) PostMessage(w, 0x10 /*WM_CLOSE*/, IntPtr.Zero, IntPtr.Zero);
    }

    static void Load()
    {
        string fps = _dir + "\\bildrate.txt";
        File.Delete(fps);
        Process run = Start("--ab 21 --messen \"" + fps + "\"");
        Thread.Sleep(4000);
        Shot(_screen, "streich.png");
        Quit(run, "Beenden unter Vollast");
        Console.WriteLine("        " + (File.Exists(fps) ? File.ReadAllText(fps) : "keine Messung (hart beendet)"));
        // Kürzel von einem anderen Programm belegt
        bool taken = RegisterHotKey(IntPtr.Zero, 1, 3, 0x7B);
        run = Start("");
        Thread.Sleep(300);
        Quit(run, "Beenden bei belegtem Kürzel (" + taken + ")");
        UnregisterHotKey(IntPtr.Zero, 1);
        run = Process.Start(_exe);
        Thread.Sleep(150);
        Quit(run, "Beenden kurz nach dem Start");
    }

    #region Hilfen

    /// Windows darf den Nachbau nicht für eine Vollbild-Anwendung halten, sonst verlieren die Leisten "immer im Vordergrund".
    static void CheckBars(string when)
    {
        foreach (string c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" })
            foreach (IntPtr h in Windows(c))
            {
                RECT r; GetWindowRect(h, out r);
                var p = new Point((r.L + r.R) / 2, (r.T + r.B) / 2);
                Check("Echte Taskleiste " + when + " vorne", RootAt(p) == h && (GetWindowLong(h, -20) & 8) != 0);
            }
    }

    static int Int(Match m, int g) { return int.Parse(m.Groups[g].Value); }
    static Point Middle(Rectangle r) { return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }
    static IntPtr RootAt(Point p) { return GetAncestor(WindowFromPoint(p), 2); }
    static int Pid(IntPtr h) { int pid; GetWindowThreadProcessId(h, out pid); return pid; }
    static string ClassOf(IntPtr h) { var s = new StringBuilder(200); GetClassName(h, s, 200); return s.ToString(); }
    static IntPtr Stage() { return FindWindowEx(IntPtr.Zero, IntPtr.Zero, null, "DesktopStreich"); }

    static IEnumerable<Point> Grid()
    {
        for (int j = 0; j < 40; j++)
            for (int i = 0; i < 80; i++)
            {
                var p = new Point(_screen.X + (2 * i + 1) * _screen.Width / 160, _screen.Y + (2 * j + 1) * _screen.Height / 80);
                if (WindowFromPoint(p) != IntPtr.Zero) yield return p;
            }
    }

    static List<IntPtr> Windows(string cls)
    {
        var list = new List<IntPtr>();
        for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, cls, null)) != IntPtr.Zero; ) list.Add(h);
        return list;
    }

    static List<IntPtr> OpenWindows()
    {
        var list = new List<IntPtr>();
        foreach (IntPtr h in Windows(null)) if (IsWindowVisible(h) && !IsIconic(h)) list.Add(h);
        return list;
    }

    static void ShowDesktop()
    {
        object shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
        shell.GetType().InvokeMember("ToggleDesktop", System.Reflection.BindingFlags.InvokeMethod, null, shell, null);
        Thread.Sleep(1200);
    }

    static Process Start(string args)
    {
        var sw = Stopwatch.StartNew();
        Process p = Process.Start(_exe, args);
        while (Stage() == IntPtr.Zero)
        {
            if (p.HasExited || sw.ElapsedMilliseconds > 15000) throw new Exception("Nachbau startet nicht, siehe %TEMP%\\DesktopStreich.log");
            Thread.Sleep(10);
        }
        Console.WriteLine("        gestartet nach " + sw.ElapsedMilliseconds + " ms " + args);
        return p;
    }

    static void Quit(Process p, string what)
    {
        Key(0x1B);
        Check("ESC beendet nicht", !p.WaitForExit(400));
        var sw = Stopwatch.StartNew();
        keybd_event(0x11, 1, 0, IntPtr.Zero); keybd_event(0x12, 1, 0, IntPtr.Zero); keybd_event(0x7B, 1, 0, IntPtr.Zero);
        Thread.Sleep(60);
        keybd_event(0x7B, 1, 2, IntPtr.Zero); keybd_event(0x12, 1, 2, IntPtr.Zero); keybd_event(0x11, 1, 2, IntPtr.Zero);
        bool gone = p.WaitForExit(3000);
        Check(what + " mit Ctrl+Alt+F12 nach " + sw.ElapsedMilliseconds + " ms", gone);
        if (!gone) p.Kill();
    }

    static void Key(byte vk) { keybd_event(vk, 1, 0, IntPtr.Zero); keybd_event(vk, 1, 2, IntPtr.Zero); }
    static void Click() { mouse_event(2, 0, 0, 0, IntPtr.Zero); mouse_event(4, 0, 0, 0, IntPtr.Zero); }
    static int Different(int[] a, int[] b) { int n = 0; for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) n++; return n; }

    static int[] Shot(Rectangle r, string file) { return Capture(r.Size, file, delegate(Graphics g) { g.CopyFromScreen(r.X, r.Y, 0, 0, r.Size); }); }
    static int[] Print(IntPtr h, string file)
    {
        return Capture(_screen.Size, file, delegate(Graphics g) { IntPtr dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); });
    }

    static int[] Capture(Size s, string file, Action<Graphics> draw)
    {
        using (var b = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppRgb))
        {
            using (var g = Graphics.FromImage(b)) draw(g);
            if (file != null) b.Save(Path.Combine(_dir, file));
            var bd = b.LockBits(new Rectangle(Point.Empty, s), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            var p = new int[s.Width * s.Height];
            Marshal.Copy(bd.Scan0, p, 0, p.Length); b.UnlockBits(bd);
            for (int i = 0; i < p.Length; i++) p[i] &= 0xFFFFFF;
            return p;
        }
    }

    struct RECT { public int L, T, R, B; }
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32")] static extern int GetSystemMetrics(int i);
    [DllImport("user32")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
    [DllImport("user32")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32")] static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
    [DllImport("user32")] static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
    [DllImport("user32")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32")] static extern bool GetCursorPos(out Point p);
    [DllImport("user32")] static extern void mouse_event(uint f, int x, int y, int d, IntPtr e);
    [DllImport("user32")] static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32")] static extern IntPtr GetAncestor(IntPtr h, uint f);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32")] static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);

    #endregion
}
