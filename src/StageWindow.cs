using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using DesktopStreich.Animation;
using DesktopStreich.Capture;
using DesktopStreich.Scene;
using Microsoft.Win32;

namespace DesktopStreich
{
    /// Randloses Fenster über alle Monitore, direkt auf dem echten Desktop und hinter allen anderen Fenstern.
    /// Eine Szeneneinheit ist immer ein physisches Pixel.
    sealed class StageWindow : Window
    {
        readonly DesktopScene _scene;
        readonly Animator _animator;
        readonly IconInput _input;
        IntPtr _handle;
        bool _begun;

        /// waitForClick = false: ein Klick auf ein Icon startet nichts.
        public StageWindow(DesktopScene scene, Animator animator, bool waitForClick)
        {
            _scene = scene;
            _animator = animator;
            Title = "DesktopStreich";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Background = Brushes.Black;
            Content = scene.Root;
            _input = new IconInput(scene);
            _input.Attach(this);
            if (waitForClick) _input.Clicked += Begin;

            // Der Desktop als Besitzer hält das Fenster unten, auch bei "Desktop anzeigen" (Win+D).
            new WindowInteropHelper(this).Owner = Native.FindWindowEx(IntPtr.Zero, IntPtr.Zero, "Progman", null);
            SourceInitialized += delegate
            {
                _handle = new WindowInteropHelper(this).Handle;
                WindowTools.MakePassive(_handle);
                Fit();
            };
            Loaded += delegate
            {
                Fit();
                _animator.Start();
                if (scene.Taskbars.Count > 0) TaskbarCover.CoverAll(scene, _input); // vorgespult gestartet
            };
            DpiChanged += delegate { Dispatcher.BeginInvoke(new Action(Fit)); };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) EscapeGuard.Close(); };
            // Nach einer Auflösungsänderung stimmt der Nachbau nicht mehr.
            SystemEvents.DisplaySettingsChanged += delegate { EscapeGuard.Close(); };
        }

        /// Erster Klick auf ein Icon: Taskleisten im jetzigen Zustand nachbauen, abdecken, Streich starten.
        void Begin(SceneIcon icon)
        {
            if (_begun) return;
            _begun = true;
            _scene.AddTaskbars(TaskbarReader.Read(_scene.Snapshot.Bounds));
            TaskbarCover.CoverAll(_scene, _input);
            Prank.Schedule(_scene, _animator, icon, new Random());
        }

        void Fit()
        {
            if (_handle == IntPtr.Zero) return;
            var b = _scene.Snapshot.Bounds;
            Native.SetWindowPos(_handle, new IntPtr(1) /*HWND_BOTTOM*/, b.X, b.Y, b.Width, b.Height, 0x10 /*NOACTIVATE*/);
            _scene.Root.LayoutTransform = WindowTools.PixelScale(_handle);
        }
    }
}
