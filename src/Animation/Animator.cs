using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows.Media;
using DesktopStreich.Scene;

namespace DesktopStreich.Animation
{
    /// Eine Animation ändert Elemente der Szene. Neue Effekte: Klasse anlegen und in Program.cs mit animator.Play starten.
    interface IDesktopAnimation
    {
        void Start(DesktopScene scene);
        /// time = Sekunden seit Start, delta = Sekunden seit dem letzten Bild. false = fertig.
        bool Update(double time, double delta);
        /// Aufräumen und den Originalzustand wiederherstellen.
        void Stop();
    }

    /// Treibt alle laufenden Animationen einmal pro Bildschirmbild an.
    sealed class Animator
    {
        sealed class Entry { public IDesktopAnimation Animation; public double Delay, Time; public bool Started; }

        readonly DesktopScene _scene;
        readonly List<Entry> _entries = new List<Entry>();
        public int Frames;
        public double Seconds, SlowestStep; // Messwerte für den Test
        TimeSpan _last;
        bool _running;

        public Animator(DesktopScene scene) { _scene = scene; }

        public void Play(IDesktopAnimation a) { Play(a, 0); }
        public void Play(IDesktopAnimation a, double delaySeconds)
        {
            _entries.Add(new Entry { Animation = a, Delay = delaySeconds });
        }

        /// Eine noch wartende Animation vorziehen. Läuft sie schon oder ist sie früher dran, ändert sich nichts.
        public void Hurry(IDesktopAnimation a, double delaySeconds)
        {
            foreach (var x in _entries)
                if (x.Animation == a && !x.Started) x.Delay = Math.Min(x.Delay, delaySeconds);
        }

        public void Start()
        {
            if (_running) return;
            _running = true;
            CompositionTarget.Rendering += OnFrame;
        }

        void OnFrame(object sender, EventArgs e)
        {
            TimeSpan now = ((RenderingEventArgs)e).RenderingTime;
            if (now == _last) return; // WPF meldet dasselbe Bild manchmal doppelt
            double delta = _last == TimeSpan.Zero ? 0 : Math.Min(0.1, (now - _last).TotalSeconds);
            _last = now;
            Frames++;
            Seconds += delta;
            var watch = Stopwatch.StartNew();
            Step(delta);
            SlowestStep = Math.Max(SlowestStep, watch.Elapsed.TotalMilliseconds);
        }

        /// Ohne Darstellung vorspulen.
        public void FastForward(double seconds)
        {
            for (; seconds > 0; seconds -= 1 / 30.0) Step(1 / 30.0);
        }

        public void Step(double delta)
        {
            if (_entries.Count == 0) return;

            foreach (var x in _entries.ToArray())
            {
                if (!x.Started)
                {
                    x.Delay -= delta;
                    if (x.Delay > 0) continue;
                    x.Started = true;
                    x.Animation.Start(_scene);
                }
                else x.Time += delta;
                if (!x.Animation.Update(x.Time, delta))
                {
                    x.Animation.Stop();
                    _entries.Remove(x);
                }
            }
            _scene.Apply();
        }
    }
}
