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
                    Name = i.Name,
                    Icon = i.Icon == null ? null : Add(i.Name, ElementKind.Icon, i.Icon),
                    Label = i.Label == null ? null : Add(i.Name, ElementKind.Label, i.Label)
                });
            foreach (var t in s.Taskbars)
                Taskbars.Add(new SceneTaskbar { Bar = Add("Taskleiste", ElementKind.Taskbar, t.Image), Parts = t.Parts });
        }

        /// Neues Element auf die Ebene seiner Art legen (Hintergrund < Icon < Schrift < Taskleiste < Effekt).
        public SceneElement Add(string name, ElementKind kind, Sprite sprite)
        {
            var e = new SceneElement(name, kind, sprite);
            Panel.SetZIndex(e.Visual, (int)kind);
            _all.Add(e);
            Root.Children.Add(e.Visual);
            return e;
        }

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

        internal void Apply() { foreach (var e in _all) e.Apply(); }
    }
}
