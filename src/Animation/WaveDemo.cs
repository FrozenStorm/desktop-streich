using System;
using System.Collections.Generic;
using DesktopStreich.Scene;

namespace DesktopStreich.Animation
{
    /// Vorlage für eigene Effekte (nur mit --demo): Schriftzüge wellen sich, Icons wippen mit.
    sealed class WaveDemo : IDesktopAnimation
    {
        DesktopScene _scene;
        readonly Dictionary<SceneIcon, List<SceneElement>> _slices = new Dictionary<SceneIcon, List<SceneElement>>();

        public void Start(DesktopScene scene)
        {
            _scene = scene;
            foreach (var i in scene.Icons)
                if (i.Label != null) _slices[i] = scene.Slice(i.Label, 4);
        }

        public bool Update(double time, double delta)
        {
            foreach (var pair in _slices)
            {
                for (int n = 0; n < pair.Value.Count; n++)
                    pair.Value[n].Y = pair.Value[n].HomeY + 4 * Math.Sin(time * 6 - n * 0.45);
                if (pair.Key.Icon != null) pair.Key.Icon.Rotation = 6 * Math.Sin(time * 3);
            }
            return true;
        }

        public void Stop()
        {
            foreach (var pair in _slices)
            {
                _scene.Unslice(pair.Key.Label, pair.Value);
                if (pair.Key.Icon != null) pair.Key.Icon.Reset();
            }
        }
    }
}
