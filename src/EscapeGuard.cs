using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;

namespace DesktopStreich
{
    /// Schliesst die Anwendung mit ESC, auch ohne Tastaturfokus und auch wenn eine Animation hängt:
    /// läuft in einem eigenen Thread und beendet notfalls den Prozess hart.
    static class EscapeGuard
    {
        const int VK_ESCAPE = 0x1B, WM_HOTKEY = 0x312, WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
        static Dispatcher _ui;
        static int _closing;
        static Native.HookProc _hook; // Referenz halten, sonst räumt der GC den Callback weg

        public static void Start(Dispatcher ui)
        {
            _ui = ui;
            new Thread(Loop) { IsBackground = true, Name = "ESC", Priority = ThreadPriority.AboveNormal }.Start();
        }

        static void Loop()
        {
            const uint MOD_NOREPEAT = 0x4000;
            if (!Native.RegisterHotKey(IntPtr.Zero, 1, MOD_NOREPEAT, VK_ESCAPE))
            {
                // ESC ist bereits von einem anderen Programm belegt.
                _hook = OnKey;
                Native.SetWindowsHookEx(13 /*WH_KEYBOARD_LL*/, _hook, Native.GetModuleHandle(null), 0);
            }
            Native.MSG m;
            while (Native.GetMessage(out m, IntPtr.Zero, 0, 0) > 0)
                if (m.message == WM_HOTKEY) Close();
        }

        static IntPtr OnKey(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && ((int)w == WM_KEYDOWN || (int)w == WM_SYSKEYDOWN) && Marshal.ReadInt32(l) == VK_ESCAPE)
                Close();
            return Native.CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        public static void Close()
        {
            if (Interlocked.Exchange(ref _closing, 1) != 0) return;
            new Thread(delegate()
            {
                Thread.Sleep(700);
                try { WindowLayer.Release(); } catch { }
                Process.GetCurrentProcess().Kill();
            }) { IsBackground = true }.Start();
            _ui.BeginInvoke(DispatcherPriority.Send, new Action(delegate { Application.Current.Shutdown(); }));
        }
    }
}
