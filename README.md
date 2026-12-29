# DesktopStreich

Liest den aktuellen Windows-Desktop aus und baut ihn als randlose Vollbild-Anwendung über alle Monitore nach.
**ESC beendet jederzeit.** Am echten Desktop wird nichts verändert, es wird nur gelesen.

## Bauen und starten

    powershell -ExecutionPolicy Bypass -File build.ps1          # erzeugt bin\DesktopStreich.exe
    powershell -ExecutionPolicy Bypass -File build.ps1 -Test    # zusätzlich Pixelvergleich und ESC-Test (übernimmt kurz den Bildschirm)

Es ist nichts zu installieren: Der Compiler (C# 5) und .NET Framework 4.8 gehören zu Windows 10/11.

| Option | Wirkung |
|---|---|
| `--demo` | kleine Beispielanimation |
| `--export ORDNER` | alle erkannten Teile als PNG und Liste speichern |
| `--fallback` | Ersatzweg erzwingen (siehe unten) |

Fehler landen in `%TEMP%\DesktopStreich.log`.

## Aufbau

- `src/Capture`: Analyse. Ergebnis ist ein `DesktopSnapshot`: Hintergrund je Monitor (ohne Icons), Symbol und Schriftzug je Icon als eigene Bilder mit Alpha, Taskleisten mit den Positionen ihrer Knöpfe.
- `src/Scene`: `DesktopScene` stellt jedes Teil als `SceneElement` dar (Position, Skalierung, Drehung, Deckkraft, Rohpixel). `Slice` zerlegt ein Element in Streifen.
- `src/Animation`: `IDesktopAnimation` (`Start`, `Update`, `Stop`) und der `Animator`, der sie pro Bild antreibt. `WaveDemo` ist die Vorlage.
- `src/EscapeGuard.cs`: ESC in eigenem Thread, wirkt auch ohne Fokus und bei hängender Animation.

Neue Animation: Klasse mit `IDesktopAnimation` in `src/Animation` anlegen und in `Program.cs` mit `animator.Play(...)` starten.
Raupe: `scene.Slice(icon.Label, n)` und die Segmente samt `icon.Icon` entlang eines Pfads bewegen.
Schmelzen: `scene.Slice(taskbar.Bar, 2..4)`, je Spalte `PivotY = 0` und `ScaleY`/`Y` ändern.

## Grenzen

- Offene Fenster werden nicht nachgebaut, gezeigt wird der freie Desktop. Uhr und Taskleiste sind eine Momentaufnahme.
- Pixelgenau ist der Nachbau auf Windows 11 ab 24H2 (dort liegen die Icons auf einer eigenen Ebene). Ältere Versionen nutzen den Ersatzweg: Hintergrund, Icons und Schrift werden neu gezeichnet, sehr ähnlich, aber ohne Verknüpfungspfeile.
- Getestet mit zwei Monitoren bei 100 % Skalierung.
