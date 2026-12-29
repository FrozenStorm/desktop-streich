using System;
using System.Collections.Generic;
using System.Windows.Threading;

namespace DesktopStreich
{
    /// Der Streich verhält sich wie der Desktop: Programme, die über ein Icon geöffnet werden, liegen davor.
    /// Der Streich muss "immer im Vordergrund" sein, um die echte Taskleiste zu verdecken. Darum bekommen
    /// geöffnete Fenster diese Eigenschaft vorübergehend ebenfalls; Release nimmt sie ihnen wieder weg.
    sealed class WindowLayer
    {
        const uint KeepRect = 0x1 | 0x2 | 0x10; // NOSIZE, NOMOVE, NOACTIVATE
        const uint Async = 0x4000;              // nicht auf hängende Programme warten
        static readonly IntPtr TopMost = new IntPtr(-1), NoTopMost = new IntPtr(-2);

        // Oberfläche von Windows selbst (Taskleiste, Startmenü, Alt+Tab)
        static readonly HashSet<string> Shell = new HashSet<string>
        {
            "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "ForegroundStaging",
            "XamlExplorerHostIslandWindow", "MultitaskingViewFrame", "TaskListThumbnailWnd", "NotifyIconOverflowWindow",
            "TopLevelWindowForOverflowXamlIsland", "tooltips_class32"
        };

        static readonly object Sync = new object();
        static readonly List<IntPtr> Raised = new List<IntPtr>(); // unterstes zuerst
        static volatile bool _released; // beim Beenden meldet Windows noch Fokuswechsel, die nichts mehr anheben dürfen
        static readonly HashSet<IntPtr> Changed = new HashSet<IntPtr>();

        readonly IntPtr _stage;
        readonly HashSet<IntPtr> _old = new HashSet<IntPtr>(); // war schon vor dem Streich offen, bleibt verdeckt
        readonly HashSet<IntPtr> _ignored = new HashSet<IntPtr>();
        readonly DispatcherTimer _timer;
        readonly Native.WinEventProc _onForeground;
        DateTime _lastOpen;

        public WindowLayer(IntPtr stage)
        {
            _stage = stage;
            Native.EnumWindows(delegate(IntPtr h, IntPtr l) { if (Native.IsWindowVisible(h)) _old.Add(h); return true; }, IntPtr.Zero);
            _onForeground = OnForeground;
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _timer.Tick += delegate { FindNewWindows(); };
        }

        /// Vor dem Öffnen eines Icons aufrufen.
        public void ExpectWindow()
        {
            _lastOpen = DateTime.UtcNow;
            if (_timer.IsEnabled) return;
            _timer.Start();
            Native.SetWinEventHook(3, 3 /*EVENT_SYSTEM_FOREGROUND*/, IntPtr.Zero, _onForeground, 0, 0, 0);
        }

        /// Reihenfolge herstellen: geöffnete Fenster, direkt dahinter der Streich, dahinter die Taskleiste.
        public void Arrange()
        {
            if (_released) return;
            IntPtr lowest = IntPtr.Zero;
            lock (Sync)
            {
                Raised.RemoveAll(delegate(IntPtr h) { return !Native.IsWindow(h); });
                foreach (IntPtr h in Raised)
                {
                    if (Native.IsIconic(h) || !Native.IsWindowVisible(h) || Native.IsHungAppWindow(h)) continue;
                    if (!Move(h, TopMost)) continue;
                    Move(h, IntPtr.Zero); // HWND_TOP: innerhalb der obersten Ebene ganz nach vorne
                    if (lowest == IntPtr.Zero) lowest = h;
                }
            }
            Move(_stage, lowest == IntPtr.Zero ? TopMost : lowest);
        }

        static bool Move(IntPtr h, IntPtr after) { return Native.SetWindowPos(h, after, 0, 0, 0, 0, KeepRect); }

        void OnForeground(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time)
        {
            h = Native.GetAncestor(h, 2 /*GA_ROOT*/);
            if (h == IntPtr.Zero || h == _stage || Shell.Contains(Native.ClassOf(h))) return;
            // Ein schon offenes Programm (z.B. der Browser) holt beim Öffnen sein altes Fenster nach vorne.
            if (_old.Contains(h) && (DateTime.UtcNow - _lastOpen).TotalSeconds < 8) _old.Remove(h);
            if (!_old.Contains(h)) { if (!_ignored.Contains(h)) Raise(h); return; }
            // Wurde ein geöffnetes Fenster geschlossen, gibt Windows den Fokus an ein verdecktes: zurück zum Streich.
            bool closed;
            lock (Sync) closed = Raised.RemoveAll(delegate(IntPtr r) { return !Native.IsWindowVisible(r); }) > 0;
            if (closed) { Native.SetForegroundWindow(_stage); Arrange(); }
        }

        /// Findet auch Fenster, die ohne Fokus erscheinen (Startbilder, langsame Programme).
        void FindNewWindows()
        {
            var found = new List<IntPtr>();
            Native.EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                if (h == _stage || _old.Contains(h) || _ignored.Contains(h) || !Native.IsWindowVisible(h)) return true;
                lock (Sync) if (Raised.Contains(h)) return true;
                if (Shell.Contains(Native.ClassOf(h))) { _ignored.Add(h); return true; }
                int cloaked;
                Native.DwmGetWindowAttribute(h, 14 /*CLOAKED*/, out cloaked, 4);
                bool passive = (Native.GetWindowLong(h, -20) & 0x08000020 /*NOACTIVATE, TRANSPARENT*/) != 0;
                if (cloaked == 0 && !passive && Native.RectOf(h).Width > 1) found.Add(h);
                return true;
            }, IntPtr.Zero);
            for (int i = found.Count - 1; i >= 0; i--) Raise(found[i]); // EnumWindows liefert das oberste zuerst
        }

        void Raise(IntPtr h)
        {
            if (_released) return;
            bool already = (Native.GetWindowLong(h, -20) & 8 /*TOPMOST*/) != 0;
            if (!already && !Move(h, TopMost))
            {
                // Programme mit Administratorrechten lassen sich nicht anheben: dann gibt der Streich den Vordergrund ab.
                _ignored.Add(h);
                Move(_stage, NoTopMost);
                Move(_stage, h);
                return;
            }
            lock (Sync)
            {
                Raised.Remove(h);
                Raised.Add(h);
                if (!already) Changed.Add(h);
            }
            Arrange();
        }

        /// Fenster zurücksetzen. Darf aus jedem Thread und mehrfach aufgerufen werden.
        public static void Release()
        {
            lock (Sync)
            {
                _released = true;
                foreach (IntPtr h in Raised)
                    if (Changed.Contains(h)) Native.SetWindowPos(h, NoTopMost, 0, 0, 0, 0, Native.IsHungAppWindow(h) ? KeepRect | Async : KeepRect);
                Raised.Clear();
                Changed.Clear();
            }
        }
    }
}
