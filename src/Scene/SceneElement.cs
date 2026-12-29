using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DesktopStreich.Capture;
using Image = System.Windows.Controls.Image;

namespace DesktopStreich.Scene
{
    enum ElementKind { Wallpaper, Icon, Label, Taskbar, Effect }

    /// Ein bewegliches Teil des Desktops. Animationen ändern nur diese Eigenschaften, die Szene zeichnet.
    sealed class SceneElement
    {
        public readonly string Name;
        public readonly ElementKind Kind;
        public readonly PixelBuffer Pixels;
        public readonly double HomeX, HomeY; // Originalposition

        public double X, Y;                              // Position der linken oberen Ecke
        public double ScaleX = 1, ScaleY = 1, Rotation;  // Rotation in Grad
        public double PivotX = 0.5, PivotY = 0.5;        // Drehpunkt, 0..1 der Elementgrösse
        public double Opacity = 1;
        public bool Visible = true;

        internal readonly Image Visual;
        readonly MatrixTransform _transform = new MatrixTransform();
        bool _smooth;
        WriteableBitmap _live;

        public int Width { get { return Pixels.Width; } }
        public int Height { get { return Pixels.Height; } }

        internal SceneElement(string name, ElementKind kind, Sprite sprite)
        {
            Name = name;
            Kind = kind;
            Pixels = sprite.Pixels;
            X = HomeX = sprite.Position.X;
            Y = HomeY = sprite.Position.Y;
            Visual = new Image
            {
                Source = Pixels.ToBitmap(), Width = Width, Height = Height,
                Stretch = Stretch.Fill, RenderTransform = _transform, IsHitTestVisible = false
            };
            RenderOptions.SetBitmapScalingMode(Visual, BitmapScalingMode.NearestNeighbor);
            Apply();
        }

        public void Reset()
        {
            X = HomeX; Y = HomeY; ScaleX = ScaleY = 1; Rotation = 0; PivotX = PivotY = 0.5; Opacity = 1; Visible = true;
        }

        /// Nach Änderungen an Pixels aufrufen, damit sie sichtbar werden.
        public void Refresh()
        {
            if (_live == null)
            {
                _live = new WriteableBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32, null);
                Visual.Source = _live;
            }
            _live.WritePixels(new Int32Rect(0, 0, Width, Height), Pixels.Data, Width * 4, 0);
        }

        internal void Apply()
        {
            double px = PivotX * Width, py = PivotY * Height;
            Matrix m = Matrix.Identity;
            m.Translate(-px, -py);
            m.Scale(ScaleX, ScaleY);
            m.Rotate(Rotation);
            m.Translate(px + X, py + Y);
            if (_transform.Matrix != m) _transform.Matrix = m;
            if (Visual.Opacity != Opacity) Visual.Opacity = Opacity;
            Visibility v = Visible ? Visibility.Visible : Visibility.Hidden;
            if (Visual.Visibility != v) Visual.Visibility = v;

            // In Ruhe pixelgenau, in Bewegung geglättet.
            bool smooth = ScaleX != 1 || ScaleY != 1 || Rotation != 0 || X != Math.Floor(X) || Y != Math.Floor(Y);
            if (smooth != _smooth)
            {
                _smooth = smooth;
                RenderOptions.SetBitmapScalingMode(Visual, smooth ? BitmapScalingMode.Linear : BitmapScalingMode.NearestNeighbor);
            }
        }
    }

    /// Icon und Schriftzug gehören zusammen, bleiben aber einzeln beweglich.
    sealed class SceneIcon
    {
        public string Name;
        public SceneElement Icon, Label; // eines davon kann null sein
    }

    sealed class SceneTaskbar
    {
        public SceneElement Bar;
        public List<TaskbarPart> Parts;
        public bool Gone; // weggeschmolzen, Fläche ist frei
    }
}
