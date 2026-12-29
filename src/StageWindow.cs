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

            SourceInitialized += delegate
            {
                _handle = new WindowInteropHelper(this).Handle;
                Fit();
            };
            Loaded += delegate { Fit(); Activate(); _animator.Start(); };
            DpiChanged += delegate { Dispatcher.BeginInvoke(new Action(Fit)); };
            Deactivated += delegate { Fit(); };
            KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Escape) EscapeGuard.Close(); };
            // Nach einer Auflösungsänderung stimmt der Nachbau nicht mehr.
            SystemEvents.DisplaySettingsChanged += delegate { EscapeGuard.Close(); };
        }

        void Fit()
        {
            if (_handle == IntPtr.Zero) return;
            var b = _scene.Snapshot.Bounds;
            Native.SetWindowPos(_handle, new IntPtr(-1), b.X, b.Y, b.Width, b.Height, 0x10 /*NOACTIVATE*/);
            var source = HwndSource.FromHwnd(_handle);
            if (source == null || source.CompositionTarget == null) return;
            Matrix m = source.CompositionTarget.TransformToDevice;
            _scene.Root.LayoutTransform = m.M11 == 1 ? Transform.Identity : new ScaleTransform(1 / m.M11, 1 / m.M22);
        }
    }
}
