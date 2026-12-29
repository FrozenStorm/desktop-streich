using System;
using System.Drawing;
using DesktopStreich.Capture;
using DesktopStreich.Scene;

namespace DesktopStreich.Animation
{
    /// Ein Schriftzug kriecht als Raupe davon und trägt sein Icon wie ein Schneckenhaus.
    ///
    /// Fortbewegung wie bei einer Spannerraupe: Der Körper zieht sich zu einem Buckel zusammen (Hinterteil rückt nach)
    /// und streckt sich wieder (Kopf rückt vor). Der Schriftzug wird entlang dieser Körperlinie gebogen.
    sealed class CaterpillarAnimation : IDesktopAnimation
    {
        const double WakeTime = 1.6; // Kopf und Füsse wachsen, Icon setzt sich auf den Rücken
        const double MaxTilt = 28;   // Grad, damit die Schrift lesbar bleibt

        readonly SceneIcon _source;
        readonly Random _random;
        DesktopScene _scene;
        SceneElement _body;

        // Körper im eigenen Koordinatensystem (Pixel der Zeichenfläche)
        double _length, _half, _unit, _midX, _baseY, _maxSqueeze;
        double[] _curveY, _slope, _arc;

        // Zustand
        double _x, _y, _tilt, _tiltTarget, _nextTurn, _phase, _period, _squeeze, _head, _sway;
        int _direction;
        double _homeOffsetX, _homeOffsetY; // Icon relativ zur Textmitte in Ruhe

        public CaterpillarAnimation(SceneIcon source, Random random) { _source = source; _random = random; }

        public void Start(DesktopScene scene)
        {
            _scene = scene;
            SceneElement label = _source.Label;
            _length = label.Width;
            _half = label.Height / 2.0;
            _unit = Math.Max(0.8, scene.IconSize / 48.0);
            // Hohe (mehrzeilige) und kurze Schriftzüge dürfen sich weniger stark krümmen, sonst überlappt die Innenseite.
            _maxSqueeze = Math.Min(0.26, Math.Pow(0.055 * _length / _half, 2) + 0.05);

            int pad = (int)Math.Ceiling(24 * _unit);
            int hump = (int)Math.Ceiling(Hump(_maxSqueeze));
            int width = label.Width + 2 * pad, height = label.Height + hump + 2 * pad;
            _midX = pad + _length / 2;
            _baseY = pad + hump + _half;
            _curveY = new double[width + 1];
            _slope = new double[width + 1];
            _arc = new double[width + 1];

            _x = label.HomeX + _length / 2;
            _y = label.HomeY + _half;
            _body = scene.Add(label.Name, ElementKind.Label,
                new Sprite(new PixelBuffer(width, height), new Point((int)label.HomeX - pad, (int)label.HomeY - pad - hump)));
            _body.PivotX = _midX / width;
            _body.PivotY = _baseY / height;
            label.Visible = false;
            if (_source.Icon != null) scene.Raise(_source.Icon);
            scene.Raise(_body);
            _source.Body = _body;
            double foot = 6 * _unit, face = 12 * _unit;
            _source.BodyArea = new System.Windows.Rect(pad - face, pad, _length + 2 * face, hump + label.Height + foot);

            if (_source.Icon != null)
            {
                _homeOffsetX = _source.Icon.HomeX + _source.Icon.Width / 2.0 - _x;
                _homeOffsetY = _source.Icon.HomeY + _source.Icon.Height / 2.0 - _y;
            }

            Rectangle m = scene.MonitorAt(_x, _y);
            _direction = _x < m.X + m.Width / 2.0 ? 1 : -1;
            _period = 0.75 + 0.5 * _random.NextDouble();
            _nextTurn = WakeTime + 1 + 2 * _random.NextDouble();
        }

        public bool Update(double time, double delta)
        {
            double wake = Smooth(time / WakeTime);
            if (time > WakeTime)
            {
                Steer(time, delta);
                // Kopf wandert beim Umkehren auf die andere Seite; so lange bleibt die Raupe stehen.
                double wanted = _direction, step = 2.5 * delta;
                _head += Math.Max(-step, Math.Min(step, wanted - _head));
                if (Math.Abs(_head - wanted) < 0.01) Crawl(delta);
                else Relax(delta);
            }
            else _head = _direction * wake;

            BuildCurve();
            Draw(wake);
            _body.Refresh();

            _body.X = _x - _midX;
            _body.Y = _y - _baseY;
            _body.Rotation = _tilt;
            PlaceShell(wake, delta);
            return true;
        }

        public void Stop()
        {
            if (_body == null) return;
            _scene.Remove(_body);
            _source.Body = null;
            _source.Label.Visible = true;
            if (_source.Icon != null) _source.Icon.Reset();
        }

        #region Bewegung

        void Crawl(double delta)
        {
            _phase = (_phase + delta / _period) % 1;
            double before = _squeeze;
            _squeeze = _maxSqueeze * (0.5 - 0.5 * Math.Cos(2 * Math.PI * _phase));
            // Ein Ende steht fest, das andere bewegt sich: die Mitte wandert um die halbe Längenänderung.
            double way = Math.Abs(_squeeze - before) * _length / 2 * _direction;
            double a = _tilt * Math.PI / 180;
            _x += way * Math.Cos(a);
            _y += way * Math.Sin(a);
        }

        void Relax(double delta)
        {
            _squeeze = Math.Max(0, _squeeze - delta * 0.6);
            _phase = 0;
        }

        void Steer(double time, double delta)
        {
            if (time > _nextTurn)
            {
                _tiltTarget = (2 * _random.NextDouble() - 1) * MaxTilt;
                _nextTurn = time + 2 + 4 * _random.NextDouble();
            }

            Rectangle area = _scene.FreeArea(_x, _y);
            double reach = _length / 2 + 16 * _unit;
            if (_direction > 0 && _x + reach > area.Right) _direction = -1;
            else if (_direction < 0 && _x - reach < area.Left) _direction = 1;

            // Vom oberen und unteren Rand weglenken. Nach unten heisst bei Rechtslauf positive, bei Linkslauf negative Neigung.
            double top = area.Top + _scene.IconSize * 1.7 + _half, bottom = area.Bottom - _half - 14 * _unit;
            double sine = Math.Sin(_tilt * Math.PI / 180) * _direction;
            if (_y < top && _tiltTarget * _direction < 8) _tiltTarget = _direction * (8 + 14 * _random.NextDouble());
            else if (_y > bottom - 60 * _unit && _tiltTarget * _direction > -4) _tiltTarget = -_direction * (6 + 16 * _random.NextDouble());
            if (_y > bottom && sine > 0) _tiltTarget = -_direction * MaxTilt;

            double turn = 22 * delta;
            _tilt += Math.Max(-turn, Math.Min(turn, _tiltTarget - _tilt));
        }

        void PlaceShell(double wake, double delta)
        {
            SceneElement icon = _source.Icon;
            if (icon == null) return;
            // Der Sitz liegt etwas hinter der Mitte und folgt dem Buckel.
            double behind = -_head * _length * 0.06;
            int column = Clamp((int)Math.Round(_midX + behind), 0, _curveY.Length - 1);
            double seatX = behind, seatY = _curveY[column] - _baseY - _half - icon.Height / 2.0 + 4 * _unit;
            double lx = _homeOffsetX + (seatX - _homeOffsetX) * wake, ly = _homeOffsetY + (seatY - _homeOffsetY) * wake;

            double a = _tilt * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
            icon.X = _x + lx * cos - ly * sin - icon.Width / 2.0;
            icon.Y = _y + lx * sin + ly * cos - icon.Height / 2.0;
            // Das Haus schwankt träge nach.
            double lean = -_direction * 9 * Math.Sin(2 * Math.PI * _phase) * (_squeeze > 0 ? 1 : 0);
            _sway += (lean - _sway) * Math.Min(1, delta * 7);
            icon.Rotation = _tilt * wake + _sway;
        }

        #endregion

        #region Körper zeichnen

        /// Buckelhöhe, bei der die Körperlinie trotz Stauchung gleich lang bleibt.
        double Hump(double squeeze) { return 2 / Math.PI * _length * Math.Sqrt(squeeze * (1 - squeeze)); }

        void BuildCurve()
        {
            double chord = _length * (1 - _squeeze), hump = Hump(_squeeze), left = _midX - chord / 2;
            for (int x = 0; x < _curveY.Length; x++)
            {
                double u = (x - left) / chord;
                bool inside = u > 0 && u < 1;
                double s = inside ? Math.Sin(Math.PI * u) : 0;
                _curveY[x] = _baseY - hump * s * s;
                _slope[x] = inside ? -hump * Math.PI / chord * Math.Sin(2 * Math.PI * u) : 0;
            }
            _arc[0] = 0;
            for (int x = 1; x < _arc.Length; x++)
            {
                double m = (_slope[x - 1] + _slope[x]) / 2;
                _arc[x] = _arc[x - 1] + Math.Sqrt(1 + m * m);
            }
            // Bogenlänge so verschieben, dass die Körpermitte in der Textmitte liegt.
            double shift = _length / 2 - At(_arc, _midX);
            for (int x = 0; x < _arc.Length; x++) _arc[x] += shift;
        }

        void Draw(double wake)
        {
            PixelBuffer target = _body.Pixels;
            Array.Clear(target.Data, 0, target.Data.Length);
            if (wake > 0) DrawFeet(target, wake);

            PixelBuffer text = _source.Label.Pixels;
            int max = _curveY.Length - 1;
            for (int y = 0; y < target.Height; y++)
                for (int x = 0; x < target.Width; x++)
                {
                    // Fusspunkt auf der Körperlinie suchen (Newton), daraus Textspalte und Abstand zur Mitte.
                    double cx = x + 0.5, py = y + 0.5, fx = cx;
                    if (_squeeze > 0)
                        for (int i = 0; i < 3; i++)
                        {
                            double m = At(_slope, fx);
                            fx += ((cx - fx) + (py - At(_curveY, fx)) * m) / (1 + m * m);
                            if (fx < 0) fx = 0; else if (fx > max) fx = max;
                        }
                    double k = At(_slope, fx);
                    double v = ((py - At(_curveY, fx)) - (cx - fx) * k) / Math.Sqrt(1 + k * k) + _half;
                    if (v < -1 || v > text.Height + 1) continue;
                    int c = text.Sample(At(_arc, fx), v);
                    if (c != 0) target.Blend(x, y, c);
                }

            if (Math.Abs(_head) > 0.02) DrawHead(target, Math.Sign(_head), Math.Abs(_head));
        }

        void DrawFeet(PixelBuffer t, double wake)
        {
            double spacing = 9 * _unit, size = 2.3 * _unit * wake;
            int count = Math.Max(3, (int)(_length / spacing));
            double chord = _length * (1 - _squeeze), left = _midX - chord / 2;
            for (int i = 0; i < count; i++)
            {
                double fx = left + chord * (i + 0.5) / count, k = At(_slope, fx), n = Math.Sqrt(1 + k * k);
                double d = _half + 1.2 * _unit;
                // Füsse trippeln versetzt.
                double step = _squeeze > 0 ? Math.Sin(2 * Math.PI * _phase * 2 + i * 1.7) * _unit : 0;
                double x = fx - k / n * d + step, y = At(_curveY, fx) + d / n;
                t.Disc(x, y, size + _unit, 0, 0, 0, 0.7);
                t.Disc(x, y, size, 150, 205, 80, 1);
            }
        }

        void DrawHead(PixelBuffer t, int side, double grow)
        {
            double chord = _length * (1 - _squeeze), r = 7.5 * _unit * grow;
            double x = _midX + side * (chord / 2 + 4 * _unit), y = _baseY - 1.5 * _unit;
            // Fühler
            for (int i = 0; i < 2; i++)
            {
                double tipX = x + side * (2 + 6 * i) * _unit * grow + side * Math.Sin(_phase * 2 * Math.PI) * _unit;
                double tipY = y - 15 * _unit * grow;
                t.Line(x, y - r * 0.6, tipX, tipY, 0.9 * _unit, 60, 90, 30);
                t.Disc(tipX, tipY, 1.9 * _unit * grow, 235, 90, 60, 1);
            }
            t.Disc(x, y, r + _unit, 0, 0, 0, 0.7);
            t.Disc(x, y, r, 150, 205, 80, 1);
            // Augen und Mund
            for (int i = 0; i < 2; i++)
            {
                double ex = x + side * (i * 5.2 - 0.6) * _unit * grow, ey = y - 1.8 * _unit * grow;
                t.Disc(ex, ey, 2.5 * _unit * grow, 255, 255, 255, 1);
                t.Disc(ex + side * 0.8 * _unit, ey, 1.3 * _unit * grow, 20, 20, 20, 1);
            }
            t.Line(x + side * 0.5 * _unit * grow, y + 3.4 * _unit * grow, x + side * 4.5 * _unit * grow, y + 2.6 * _unit * grow, 0.6 * _unit, 50, 80, 20);
        }

        #endregion

        static double At(double[] table, double x)
        {
            if (x <= 0) return table[0];
            int i = (int)x;
            if (i >= table.Length - 1) return table[table.Length - 1];
            return table[i] + (table[i + 1] - table[i]) * (x - i);
        }

        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
        static double Smooth(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }
    }
}
