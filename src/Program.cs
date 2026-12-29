using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using DesktopStreich.Animation;
using DesktopStreich.Capture;
using DesktopStreich.Scene;

[assembly: AssemblyTitle("DesktopStreich")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace DesktopStreich
{
    /// Optionen:
    ///   --still           nur der Nachbau, ohne Animationen
    ///   --vorschau ORDNER SEKUNDE...  Einzelbilder des Streichs speichern, ohne Vollbild
    ///   --fallback        Ersatzweg für ältere Windows-Versionen erzwingen
    ///   --ab SEKUNDE      ohne Klick beginnen und zu dieser Stelle des Streichs vorspulen
    ///   --messen DATEI    Bildrate beim Beenden speichern
    ///   --export ORDNER   erkannte Elemente als PNG + Liste speichern, ohne Vollbild
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            bool first;
            using (new Mutex(true, "DesktopStreich.SingleInstance", out first))
            {
                if (!first) return 0;
                try { return Run(args); }
                catch (Exception ex)
                {
                    // Bei jedem Fehler beenden: der echte Desktop ist darunter unverändert.
                    try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "DesktopStreich.log"), ex.ToString()); } catch { }
                    return 1;
                }
            }
        }

        static int Run(string[] args)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            // Vor der Analyse starten, damit ESC wirklich jederzeit gilt.
            EscapeGuard.Start(app.Dispatcher);

            DesktopSnapshot snapshot = DesktopAnalyzer.Analyze(args.Contains("--fallback"));

            int export = Array.IndexOf(args, "--export");
            if (export >= 0 && export + 1 < args.Length)
            {
                SnapshotExporter.Export(snapshot, args[export + 1]);
                return 0;
            }

            var scene = new DesktopScene(snapshot);
            var animator = new Animator(scene);
            int preview = Array.IndexOf(args, "--vorschau");
            if (preview >= 0 && preview + 2 < args.Length)
            {
                Prank.Schedule(scene, animator, null, new Random());
                Preview.Render(scene, animator, args[preview + 1], args.Skip(preview + 2).ToArray());
                return 0;
            }

            int from = Array.IndexOf(args, "--ab");
            bool started = args.Contains("--still");
            if (from >= 0 && from + 1 < args.Length)
            {
                Prank.Schedule(scene, animator, null, new Random());
                animator.FastForward(double.Parse(args[from + 1], CultureInfo.InvariantCulture));
                started = true;
            }

            var stage = new StageWindow(scene, animator);
            stage.Input.Clicked += delegate(SceneIcon icon)
            {
                if (started) return;
                started = true;
                Prank.Schedule(scene, animator, icon, new Random());
            };
            int code = app.Run(stage);
            int measure = Array.IndexOf(args, "--messen");
            if (measure >= 0 && measure + 1 < args.Length)
                File.WriteAllText(args[measure + 1], string.Format(CultureInfo.InvariantCulture,
                    "{0:0} Bilder/s, langsamster Rechenschritt {1:0.0} ms", animator.Frames / Math.Max(0.001, animator.Seconds), animator.SlowestStep));
            return code;
        }
    }
}
