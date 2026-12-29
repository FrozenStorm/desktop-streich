using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using DesktopStreich.Animation;
using DesktopStreich.Scene;
using Microsoft.Win32;

namespace DesktopStreich
{
    /// Randloses Fenster über allen Monitoren. Eine Szeneneinheit ist immer ein physisches Pixel.
    sealed class StageWindow : Window
    {
        readonly DesktopScene _scene;
        readonly Animator _animator;
        IntPtr _handle;
        WindowLayer _layer;
        public readonly IconInput Input;

        public StageWindow(DesktopScene scene, Animator animator)
        {
            _scene = scene;
            _animator = animator;
            Title = "DesktopStreich";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Background = Brushes.Black;
            Content = scene.Root;
            Input = new IconInput(scene, this);
            Input.Opening += delegate { _layer.ExpectWindow(); };

            SourceInitialized += delegate
            {
                _handle = new WindowInteropHelper(this).Handle;
                Native.SetWindowLong(_handle, -20, Native.GetWindowLong(_handle, -20) | 0x80 /*TOOLWINDOW: nicht in Alt+Tab*/);
                HwndSource.FromHwnd(_handle).AddHook(OnMessage);
                _layer = new WindowLayer(_handle);
                Fit();
            };
            Loaded += delegate { Fit(); Activate(); _animator.Start(); };
            DpiChanged += delegate { Dispatcher.BeginInvoke(new Action(Fit)); };
            Deactivated += delegate { _layer.Arrange(); };
            Closed += delegate { WindowLayer.Release(); };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) EscapeGuard.Close(); };
            // Nach einer Auflösungsänderung stimmt der Nachbau nicht mehr.
            SystemEvents.DisplaySettingsChanged += delegate { EscapeGuard.Close(); };
        }

        /// Wie beim echten Desktop holt ein Klick den Streich nicht vor geöffnete Fenster.
        static IntPtr OnMessage(IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            if (message != 0x21 /*WM_MOUSEACTIVATE*/) return IntPtr.Zero;
            handled = true;
            return new IntPtr(3 /*MA_NOACTIVATE*/);
        }

        void Fit()
        {
            if (_handle == IntPtr.Zero) return;
            var b = _scene.Snapshot.Bounds;
            Native.SetWindowPos(_handle, IntPtr.Zero, b.X, b.Y, b.Width, b.Height, 0x14 /*NOACTIVATE, NOZORDER*/);
            _layer.Arrange();
            var source = HwndSource.FromHwnd(_handle);
            if (source == null || source.CompositionTarget == null) return;
            Matrix m = source.CompositionTarget.TransformToDevice;
            _scene.Root.LayoutTransform = m.M11 == 1 ? Transform.Identity : new ScaleTransform(1 / m.M11, 1 / m.M22);
        }
    }
}
