using System;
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
    ///   --demo            kleine Beispielanimation (Beweis, dass das Grundgerüst trägt)
    ///   --fallback        Ersatzweg für ältere Windows-Versionen erzwingen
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
            // Hier werden später die Animationen eingehängt.
            if (args.Contains("--demo")) animator.Play(new WaveDemo());

            return app.Run(new StageWindow(scene, animator));
        }
    }
}
