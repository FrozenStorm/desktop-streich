using System;
using System.Drawing;
using DesktopStreich.Capture;
using DesktopStreich.Scene;

namespace DesktopStreich.Animation
{
    /// Eine Taskleiste wird weich, sackt spaltenweise unterschiedlich schnell ab und fliesst nach unten weg.
    /// Liegt sie oben oder seitlich, laufen lange Tropfen über den Bildschirm.
    sealed class MeltAnimation : IDesktopAnimation
    {
        const double Duration = 17;
        readonly SceneTaskbar _source;
        readonly Random _random;
        DesktopScene _scene;
        SceneElement _wax;
        double[] _delay, _run, _stretch, _top;
        double _unit;
        double? _origin;
        bool _fade; // Zeichenfläche endet mitten im Bild: Tropfen dort ausblenden

        public MeltAnimation(SceneTaskbar source, Random random) { _source = source; _random = random; }

        /// Vor dem Start: Stelle, an der das Wachs zuerst nachgibt.
        public void StartAt(double x) { if (_wax == null) _origin = x; }

        public void Start(DesktopScene scene)
        {
            _scene = scene;
            SceneElement bar = _source.Bar;
            _unit = Math.Max(0.8, scene.IconSize / 48.0);
            Rectangle m = scene.MonitorAt(bar.HomeX + bar.Width / 2.0, bar.HomeY + bar.Height / 2.0);
            int below = Math.Max(0, m.Bottom - (int)bar.HomeY - bar.Height);
            int height = bar.Height + Math.Min(below, (int)(420 * _unit));
            _wax = scene.Add(bar.Name, ElementKind.Taskbar, new Sprite(new PixelBuffer(bar.Width, height), new Point((int)bar.HomeX, (int)bar.HomeY)));
            bar.Visible = false;
            _source.Shown = _wax;
            _fade = height < bar.Height + below;

            int w = bar.Width;
            _top = new double[w];
            double[] wide = Noise(w, 150 * _unit), mid = Noise(w, 38 * _unit), fine = Noise(w, 13 * _unit);
            _delay = new double[w];
            _run = new double[w];
            _stretch = Noise(w, 30 * _unit);
            for (int x = 0; x < w; x++)
            {
                _delay[x] = 0.30 * wide[x] + 0.13 * mid[x] + 0.03 * fine[x]; // Anteil der Gesamtdauer
                _run[x] = 0.42 + 0.12 * mid[x];
                if (_origin == null) continue;
                // Rund um die Klickstelle sofort und schneller, nach aussen in den normalen Ablauf übergehend.
                double near = Math.Exp(-Math.Pow((x - _origin.Value) / (110 * _unit), 2));
                _delay[x] *= 1 - near;
                _run[x] *= 1 - 0.45 * near * (0.8 + 0.2 * fine[x]);
            }
        }

        public bool Update(double time, double delta)
        {
            double t = time / Duration;
            if (t >= 1) { _wax.Visible = false; _source.Gone = true; return true; }
            Draw(t);
            _wax.Refresh();
            return true;
        }

        public void Stop()
        {
            if (_wax == null) return;
            _scene.Remove(_wax);
            _source.Bar.Visible = true;
            _source.Shown = _source.Bar;
            _source.Gone = false;
        }

        void Draw(double t)
        {
            PixelBuffer bar = _source.Bar.Pixels, wax = _wax.Pixels;
            int w = wax.Width, h = wax.Height;
            for (int x = 0; x < w; x++)
            {
                double p = Math.Max(0, (t - _delay[x]) / _run[x]);
                _top[x] = (h + 4) * p * p * (0.6 + 0.4 * p);
            }
            Array.Clear(wax.Data, 0, wax.Data.Length);
            for (int x = 0; x < w; x++)
            {
                double top = _top[x];
                if (top >= h) continue;
                double p = Math.Max(0, (t - _delay[x]) / _run[x]);
                double length = bar.Height * (1 + p * (0.5 + 1.5 * _stretch[x])); // zieht sich beim Fliessen in die Länge
                double bottom = top + length;
                double slope = (_top[Math.Min(w - 1, x + 2)] - _top[Math.Max(0, x - 2)]) / 4;
                double soft = Math.Min(1, p * 5); // Wachsglanz erst, wenn es weich ist
                double light = Math.Max(-1, Math.Min(1, slope * 0.8)) * 42 * soft;

                int from = Math.Max(0, (int)Math.Floor(top)), to = Math.Min(h, (int)Math.Ceiling(bottom));
                for (int y = from; y < to; y++)
                {
                    double depth = y + 0.5 - top;
                    int c = bar.Sample(x + 0.5, Math.Max(0.5, Math.Min(bar.Height - 0.5, depth / length * bar.Height)));
                    double edge = depth / (7 * _unit);
                    // Dunkler Rand, darunter ein heller Glanzstreifen; Schattierung nach Neigung der Oberfläche.
                    double shade = light * Math.Exp(-edge * 0.5);
                    shade += soft * (edge < 0.15 ? -35 : 55 * Math.Exp(-Math.Pow((edge - 0.55) * 3, 2)));
                    double tail = (bottom - y) / (6 * _unit);
                    if (tail < 1) shade -= 40 * (1 - tail) * soft;
                    double cover = Math.Min(1, y + 1 - top) * Math.Min(1, bottom - y);
                    if (_fade) cover *= Math.Min(1, (h - y) / (160 * _unit));
                    wax.Data[y * w + x] = Shade(c, shade, cover);
                }
            }
        }

        static int Shade(int c, double add, double alpha)
        {
            alpha = Math.Max(0, Math.Min(1, alpha));
            int result = (int)(255 * alpha + .5) << 24;
            for (int s = 0; s < 24; s += 8)
                result |= (int)(Math.Max(0, Math.Min(255, ((c >> s) & 255) + add)) * alpha) << s;
            return result;
        }

        /// Weiches Zufallsprofil von 0 bis 1.
        double[] Noise(int count, double spacing)
        {
            var knots = new double[(int)(count / spacing) + 3];
            for (int i = 0; i < knots.Length; i++) knots[i] = _random.NextDouble();
            var result = new double[count];
            for (int x = 0; x < count; x++)
            {
                double u = x / spacing;
                int i = (int)u;
                u -= i;
                result[x] = knots[i] + (knots[i + 1] - knots[i]) * (0.5 - 0.5 * Math.Cos(Math.PI * u));
            }
            return result;
        }
    }
}
