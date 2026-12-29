using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using DesktopStreich.Scene;

namespace DesktopStreich
{
    /// Deckt eine echte Taskleiste ab, sobald der Streich beginnt. Zeigt den Ausschnitt der Szene an dieser Stelle:
    /// zuerst die nachgebaute Leiste, nach dem Schmelzen den Hintergrund und durchkriechende Raupen.
    sealed class TaskbarCover : Window
    {
        const uint KeepRect = 0x1 | 0x2 | 0x10; // NOSIZE, NOMOVE, NOACTIVATE
        readonly IntPtr _bar;
        readonly DispatcherTimer _timer;
        IntPtr _handle;

        public static List<TaskbarCover> CoverAll(DesktopScene scene, IconInput input)
        {
            var covers = new List<TaskbarCover>();
            foreach (var t in scene.Taskbars)
            {
                var c = new TaskbarCover(scene, t);
                input.Attach(c);
                c.Show();
                covers.Add(c);
            }
            return covers;
        }

        TaskbarCover(DesktopScene scene, SceneTaskbar taskbar)
        {
            _bar = taskbar.Handle;
            SceneElement e = taskbar.Bar;
            var area = new Rect(e.HomeX, e.HomeY, e.Width, e.Height);

            Title = "DesktopStreich Taskleiste";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Background = Brushes.Black;
            var view = new Rectangle
            {
                Width = area.Width, Height = area.Height,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Fill = new VisualBrush(scene.Root) { ViewboxUnits = BrushMappingMode.Absolute, Viewbox = area, Stretch = Stretch.Fill }
            };
            // Der Ausschnitt kann um Bruchteile eines Pixels verschoben sein. Bei Hintergrund und Raupen fällt das nicht auf,
            // bei der Leiste schon: sie (und später ihr Wachs) liegt darum als eigenes, pixelgenaues Bild darüber.
            var bar = new Image { Stretch = Stretch.Fill, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
            RenderOptions.SetBitmapScalingMode(bar, BitmapScalingMode.NearestNeighbor);
            var content = new Grid { ClipToBounds = true, Children = { view, bar } };
            Content = content;
            CompositionTarget.Rendering += delegate
            {
                SceneElement shown = taskbar.Shown;
                if (shown == null || !shown.Visible) { bar.Source = null; return; }
                if (bar.Source == shown.Visual.Source) return;
                bar.Source = shown.Visual.Source;
                bar.Width = shown.Width;
                bar.Height = shown.Height;
            };

            SourceInitialized += delegate
            {
                _handle = new WindowInteropHelper(this).Handle;
                WindowTools.MakePassive(_handle);
                // Unsichtbar aufbauen und erst mit fertigem Bild zeigen, sonst blitzt es kurz auf.
                WindowTools.Cloak(_handle, true);
                var b = scene.Snapshot.Bounds;
                Native.SetWindowPos(_handle, new IntPtr(-1), b.X + (int)area.X, b.Y + (int)area.Y, (int)area.Width, (int)area.Height, 0x10);
                content.LayoutTransform = WindowTools.PixelScale(_handle);
            };
            int frames = 0;
            EventHandler onFrame = null;
            onFrame = delegate
            {
                if (++frames < 4) return;
                CompositionTarget.Rendering -= onFrame;
                WindowTools.Cloak(_handle, false);
            };
            Loaded += delegate { CompositionTarget.Rendering += onFrame; };

            PreviewMouseDown += delegate(object s, MouseButtonEventArgs m)
            {
                if (taskbar.Clicked != null) taskbar.Clicked(m.GetPosition(content).X);
            };

            // Das Startmenü holt die echte Leiste nach vorne.
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
            _timer.Tick += delegate { if (!IsAboveBar()) Native.SetWindowPos(_handle, IntPtr.Zero, 0, 0, 0, 0, KeepRect); };
            _timer.Start();
            Closed += delegate { _timer.Stop(); };
        }

        bool IsAboveBar()
        {
            for (IntPtr h = _bar; h != IntPtr.Zero; h = Native.GetWindow(h, 3 /*GW_HWNDPREV*/))
                if (h == _handle) return true;
            return false;
        }
    }

    static class WindowTools
    {
        /// Nicht in Alt+Tab und ohne Fokus beim Anklicken, wie der echte Desktop.
        public static void MakePassive(IntPtr h)
        {
            Native.SetWindowLong(h, -20, Native.GetWindowLong(h, -20) | 0x80 | 0x08000000 /*TOOLWINDOW, NOACTIVATE*/);
            HwndSource.FromHwnd(h).AddHook(OnMessage);
            // Sonst hält Windows das bildschirmfüllende Fenster für eine Vollbild-Anwendung
            // und lässt die echte Taskleiste dahinter verschwinden.
            Native.SetProp(h, "NonRudeHWND", new IntPtr(1));
        }

        static IntPtr OnMessage(IntPtr h, int message, IntPtr w, IntPtr l, ref bool handled)
        {
            // Schliessen (z.B. Alt+F4) nur über Ctrl+Alt+F12.
            if (message == 0x10 /*WM_CLOSE*/ && !ExitGuard.Closing) { handled = true; return IntPtr.Zero; }
            if (message != 0x21 /*WM_MOUSEACTIVATE*/) return IntPtr.Zero;
            handled = true;
            return new IntPtr(3 /*MA_NOACTIVATE*/);
        }

        public static void Cloak(IntPtr h, bool on)
        {
            int value = on ? 1 : 0;
            Native.DwmSetWindowAttribute(h, 13 /*DWMWA_CLOAK*/, ref value, 4);
        }

        /// Macht aus einer WPF-Einheit ein physisches Pixel.
        public static Transform PixelScale(IntPtr h)
        {
            Matrix m = HwndSource.FromHwnd(h).CompositionTarget.TransformToDevice;
            return m.M11 == 1 ? Transform.Identity : new ScaleTransform(1 / m.M11, 1 / m.M22);
        }
    }
}
