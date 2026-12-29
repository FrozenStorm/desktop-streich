using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Controls;
using DesktopStreich.Capture;

namespace DesktopStreich.Scene
{
    /// Der nachgebaute Desktop als Ebenen einzelner Elemente (Einheit: physische Pixel).
    sealed class DesktopScene
    {
        public readonly DesktopSnapshot Snapshot;
        public readonly List<SceneElement> Wallpapers = new List<SceneElement>();
        public readonly List<SceneIcon> Icons = new List<SceneIcon>();
        public readonly List<SceneTaskbar> Taskbars = new List<SceneTaskbar>();
        internal readonly Canvas Root;
        int _raised;
        readonly List<SceneElement> _all = new List<SceneElement>();

        public DesktopScene(DesktopSnapshot s)
        {
            Snapshot = s;
            Root = new Canvas
            {
                Width = s.Bounds.Width, Height = s.Bounds.Height, ClipToBounds = true,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Left,
                VerticalAlignment = System.Windows.VerticalAlignment.Top
            };
            foreach (var w in s.Wallpapers) Wallpapers.Add(Add("Hintergrund", ElementKind.Wallpaper, w));
            if (s.Rest != null) Add("Rest", ElementKind.Icon, s.Rest);
            foreach (var i in s.Icons)
                Icons.Add(new SceneIcon
                {
                    Name = i.Name, Cell = i.Cell, ShellId = i.ShellId,
                    Icon = i.Icon == null ? null : Add(i.Name, ElementKind.Icon, i.Icon),
                    Label = i.Label == null ? null : Add(i.Name, ElementKind.Label, i.Label)
                });
        }

        /// Erst beim Beginn des Streichs aufrufen; bis dahin ist die echte Taskleiste zu sehen.
        public void AddTaskbars(List<TaskbarInfo> bars)
        {
            foreach (var t in bars)
            {
                SceneElement bar = Add("Taskleiste", ElementKind.Taskbar, t.Image);
                Taskbars.Add(new SceneTaskbar { Bar = bar, Shown = bar, Handle = t.Handle });
            }
        }

        /// Neues Element auf die Ebene seiner Art legen (Hintergrund < Icon < Schrift < Taskleiste < Effekt).
        public SceneElement Add(string name, ElementKind kind, Sprite sprite)
        {
            var e = new SceneElement(name, kind, sprite);
            Panel.SetZIndex(e.Visual, (int)kind * 10000);
            _all.Add(e);
            Root.Children.Add(e.Visual);
            return e;
        }

        /// Über alle anderen Icons und Schriftzüge legen, aber unter die Taskleiste.
        public void Raise(SceneElement e) { Panel.SetZIndex(e.Visual, (int)ElementKind.Label * 10000 + ++_raised); }

        public void Remove(SceneElement e)
        {
            _all.Remove(e);
            Root.Children.Remove(e.Visual);
        }

        /// Zerlegt ein Element in senkrechte Streifen und blendet das Original aus. Basis für
        /// Raupen (Schriftzug in Segmente) und Schmelzen (Taskleiste in schmale Spalten).
        public List<SceneElement> Slice(SceneElement e, int sliceWidth)
        {
            var parts = new List<SceneElement>();
            for (int x = 0; x < e.Width; x += sliceWidth)
            {
                var r = new Rectangle(x, 0, Math.Min(sliceWidth, e.Width - x), e.Height);
                parts.Add(Add(e.Name, e.Kind, new Sprite(e.Pixels.Crop(r), new Point((int)e.HomeX + x, (int)e.HomeY))));
            }
            e.Visible = false;
            return parts;
        }

        /// Macht Slice rückgängig.
        public void Unslice(SceneElement e, List<SceneElement> parts)
        {
            foreach (var p in parts) Remove(p);
            e.Visible = true;
        }

        /// Oberstes Icon bzw. oberste Raupe an einer Stelle, sonst null.
        public SceneIcon IconAt(System.Windows.Point p)
        {
            foreach (var t in Taskbars)
                if (t.Bar.Visible && new System.Windows.Rect(t.Bar.X, t.Bar.Y, t.Bar.Width, t.Bar.Height).Contains(p)) return null;
            SceneIcon best = null;
            int top = -1;
            foreach (var i in Icons)
            {
                int z = i.Body == null ? 0 : Panel.GetZIndex(i.Body.Visual);
                if (z > top && i.Contains(p)) { best = i; top = z; }
            }
            return best;
        }

        /// Übliche Icongrösse in Pixeln, Massstab für Effekte bei unterschiedlicher Skalierung.
        public double IconSize
        {
            get
            {
                double max = 0;
                foreach (var i in Icons) if (i.Icon != null) max = Math.Max(max, Math.Max(i.Icon.Width, i.Icon.Height));
                return max > 0 ? max : 48;
            }
        }

        /// Monitor, auf dem ein Punkt liegt (sonst der nächste).
        public Rectangle MonitorAt(double x, double y)
        {
            Rectangle best = Rectangle.Empty;
            double distance = double.MaxValue;
            foreach (var w in Snapshot.Wallpapers)
            {
                Rectangle r = w.Bounds;
                double dx = Math.Max(0, Math.Max(r.Left - x, x - r.Right)), dy = Math.Max(0, Math.Max(r.Top - y, y - r.Bottom));
                if (dx + dy >= distance) continue;
                distance = dx + dy;
                best = r;
            }
            return best;
        }

        /// Monitorfläche ohne noch vorhandene Taskleiste.
        public Rectangle FreeArea(double x, double y)
        {
            Rectangle m = MonitorAt(x, y);
            foreach (var t in Taskbars)
            {
                if (t.Gone) continue;
                var b = new Rectangle((int)t.Bar.HomeX, (int)t.Bar.HomeY, t.Bar.Width, t.Bar.Height);
                if (!m.IntersectsWith(b)) continue;
                if (b.Width >= b.Height)
                    m = b.Top - m.Top < m.Bottom - b.Bottom ? Rectangle.FromLTRB(m.Left, b.Bottom, m.Right, m.Bottom) : Rectangle.FromLTRB(m.Left, m.Top, m.Right, b.Top);
                else
                    m = b.Left - m.Left < m.Right - b.Right ? Rectangle.FromLTRB(b.Right, m.Top, m.Right, m.Bottom) : Rectangle.FromLTRB(m.Left, m.Top, b.Left, m.Bottom);
            }
            return m;
        }

        internal void Apply() { foreach (var e in _all) e.Apply(); }
    }
}
