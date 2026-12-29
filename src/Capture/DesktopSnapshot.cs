using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;

namespace DesktopStreich.Capture
{
    /// Ein Bildausschnitt mit seiner Position in Pixeln, relativ zur linken oberen Ecke aller Monitore.
    sealed class Sprite
    {
        public PixelBuffer Pixels;
        public Point Position;
        public Rectangle Bounds { get { return new Rectangle(Position.X, Position.Y, Pixels.Width, Pixels.Height); } }
        public Sprite(PixelBuffer pixels, Point position) { Pixels = pixels; Position = position; }
    }

    sealed class IconInfo
    {
        public string Name;
        public Sprite Icon;   // nur das Symbol
        public Sprite Label;  // nur der Schriftzug (mit Schatten)
        internal ShellItem Source;   // nur während der Analyse gültig
        public Rectangle Cell;       // anklickbare Fläche in Ruhe
        public System.IntPtr ShellId; // Kennung (PIDL), mit der Windows den echten Eintrag öffnet
    }

    sealed class TaskbarPart { public string Name; public Rectangle Bounds; }

    sealed class TaskbarInfo
    {
        public Sprite Image;
        /// Knöpfe, Uhr usw. mit Position relativ zur Taskleiste.
        public List<TaskbarPart> Parts = new List<TaskbarPart>();
    }

    /// Ergebnis der Analyse: reine Daten, unabhängig von der Darstellung.
    sealed class DesktopSnapshot
    {
        /// Gesamtfläche aller Monitore in Bildschirmkoordinaten.
        public Rectangle Bounds;
        public List<Sprite> Wallpapers = new List<Sprite>(); // eines pro Monitor
        public List<IconInfo> Icons = new List<IconInfo>();
        public List<TaskbarInfo> Taskbars = new List<TaskbarInfo>();
        /// Sichtbares auf der Icon-Ebene, das keinem Icon zugeordnet werden konnte.
        public Sprite Rest;
        public bool UsedFallback;
    }

    static class SnapshotExporter
    {
        public static void Export(DesktopSnapshot s, string dir)
        {
            Directory.CreateDirectory(dir);
            var log = new StringBuilder();
            log.AppendLine("Fläche " + s.Bounds + (s.UsedFallback ? " (Ersatzweg)" : ""));
            for (int i = 0; i < s.Wallpapers.Count; i++) Save(log, dir, "hintergrund" + i, "", s.Wallpapers[i]);
            for (int i = 0; i < s.Icons.Count; i++)
            {
                Save(log, dir, "icon" + i.ToString("00"), s.Icons[i].Name, s.Icons[i].Icon);
                Save(log, dir, "text" + i.ToString("00"), s.Icons[i].Name, s.Icons[i].Label);
            }
            for (int i = 0; i < s.Taskbars.Count; i++)
            {
                Save(log, dir, "taskleiste" + i, "", s.Taskbars[i].Image);
                foreach (var p in s.Taskbars[i].Parts) log.AppendLine("    " + p.Bounds + " " + p.Name);
            }
            Save(log, dir, "rest", "", s.Rest);
            File.WriteAllText(Path.Combine(dir, "elemente.txt"), log.ToString(), Encoding.UTF8);
        }

        static void Save(StringBuilder log, string dir, string file, string name, Sprite s)
        {
            if (s == null) { log.AppendLine(file + " fehlt " + name); return; }
            log.AppendLine(file + " " + s.Bounds + " " + name);
            s.Pixels.SavePng(Path.Combine(dir, file + ".png"));
        }
    }
}
