using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DesktopStreich.Scene;

namespace DesktopStreich
{
    /// Mausbedienung wie auf dem echten Desktop: Klick markiert, Doppelklick öffnet, auch bei kriechenden Raupen.
    sealed class IconInput
    {
        public event Action<SceneIcon> Clicked;

        readonly DesktopScene _scene;
        readonly Border _hoverFrame, _selectFrame;
        SceneIcon _hover, _selected;
        Point? _start, _mouse;

        public IconInput(DesktopScene scene)
        {
            _scene = scene;
            _hoverFrame = Frame(0x20, 0x30);
            _selectFrame = Frame(0x38, 0x60);
            CompositionTarget.Rendering += delegate { UpdateFrames(); };
        }

        /// Mausereignisse eines Fensters übernehmen, das (einen Teil der) Szene zeigt.
        public void Attach(Window window)
        {
            window.MouseMove += delegate(object s, MouseEventArgs e)
            {
                Point p = e.GetPosition(_scene.Root);
                if (_start == null) _start = p; // beim Erscheinen des Fensters noch nichts hervorheben
                if (p != _start) _mouse = p;
            };
            window.MouseLeave += delegate { _mouse = null; };
            window.MouseLeftButtonDown += OnDown;
        }

        void OnDown(object sender, MouseButtonEventArgs e)
        {
            SceneIcon hit = _scene.IconAt(e.GetPosition(_scene.Root));
            bool open = hit != null && e.ClickCount == 2 && hit == _selected;
            _selected = hit;
            if (hit == null) return;
            if (Clicked != null) Clicked(hit);
            if (!open || hit.ShellId == IntPtr.Zero) return;
            Open(hit.ShellId);
        }

        void UpdateFrames()
        {
            // Raupen kriechen auch unter der ruhenden Maus durch.
            _hover = _mouse == null ? null : _scene.IconAt(_mouse.Value);
            Place(_hoverFrame, _hover);
            Place(_selectFrame, _selected);
        }

        static void Place(Border frame, SceneIcon icon)
        {
            Visibility v = icon == null ? Visibility.Hidden : Visibility.Visible;
            if (frame.Visibility != v) frame.Visibility = v;
            if (icon == null) return;
            Rect r = icon.Bounds;
            Canvas.SetLeft(frame, Math.Round(r.X));
            Canvas.SetTop(frame, Math.Round(r.Y));
            frame.Width = Math.Round(r.Width);
            frame.Height = Math.Round(r.Height);
        }

        Border Frame(byte fill, byte line)
        {
            var b = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(fill, 190, 220, 255)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(line, 220, 235, 255)),
                BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
                Visibility = Visibility.Hidden, IsHitTestVisible = false
            };
            Panel.SetZIndex(b, 1); // über dem Hintergrund, unter den Icons
            _scene.Root.Children.Add(b);
            return b;
        }

        static void Open(IntPtr id)
        {
            Native.AllowSetForegroundWindow(-1);
            // Eigener Thread: langsame Programme dürfen die Animation nicht anhalten.
            var t = new Thread(delegate()
            {
                var info = new Native.SHELLEXECUTEINFO
                {
                    Mask = 0x4 | 0x100 /*IDLIST, NOASYNC*/, IdList = id, Show = 1
                };
                info.Size = Marshal.SizeOf(info);
                Native.ShellExecuteEx(ref info); // Fehlermeldungen zeigt Windows selbst
            }) { IsBackground = true };
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
        }
    }
}
