using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace DesktopStreich
{
    /// Beendet die Anwendung mit Ctrl+Alt+F12, dem einzigen Weg hinaus. Darum doppelt abgesichert:
    /// systemweites Tastenkürzel und zusätzlich direkte Abfrage der Tasten, falls ein anderes Programm das Kürzel belegt.
    /// Läuft in eigenen Threads, wirkt also ohne Fokus und beendet eine hängende Animation notfalls hart.
    static class ExitGuard
    {
        const int VK_CONTROL = 0x11, VK_ALT = 0x12, VK_F12 = 0x7B;
        static Dispatcher _ui;
        static int _closing;

        public static bool Closing { get { return _closing != 0; } }

        public static void Start(Dispatcher ui)
        {
            _ui = ui;
            Run("Tastenkürzel", WaitForHotKey);
            Run("Tastenabfrage", Poll);
        }

        static void Run(string name, ThreadStart work)
        {
            new Thread(work) { IsBackground = true, Name = name, Priority = ThreadPriority.AboveNormal }.Start();
        }

        static void WaitForHotKey()
        {
            const uint AltControlNoRepeat = 0x1 | 0x2 | 0x4000;
            if (!Native.RegisterHotKey(IntPtr.Zero, 1, AltControlNoRepeat, VK_F12)) return; // belegt: Poll übernimmt
            Native.MSG m;
            while (Native.GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
                if (m.message == 0x312 /*WM_HOTKEY*/) Close();
        }

        static void Poll()
        {
            while (!Closing)
            {
                if (Down(VK_F12) && Down(VK_CONTROL) && Down(VK_ALT)) Close();
                Thread.Sleep(25);
            }
        }

        static bool Down(int key) { return (Native.GetAsyncKeyState(key) & 0x8000) != 0; }

        public static void Close()
        {
            if (Interlocked.Exchange(ref _closing, 1) != 0) return;
            Run("Notausgang", delegate
            {
                Thread.Sleep(700);
                Process.GetCurrentProcess().Kill();
            });
            _ui.BeginInvoke(DispatcherPriority.Send, new Action(delegate { Application.Current.Shutdown(); }));
        }
    }
}
