# DesktopStreich

Liest den aktuellen Windows-Desktop aus und legt einen randlosen Nachbau über alle Monitore genau dorthin, hinter die offenen Fenster.
Der erste Klick auf ein Icon startet den Streich: Dieses und danach alle anderen kriechen als Raupen davon. 12 Sekunden nach dem Klick beginnen die Taskleisten zu schmelzen. Klickt jemand vorher auf eine Taskleiste, schmilzt sie sofort ab dieser Stelle.
Bis dahin funktionieren offene Fenster und die echte Taskleiste ganz normal. Beim ersten Klick wird die Taskleiste unbemerkt durch ihren Nachbau ersetzt.
Klick markiert, Doppelklick öffnet das echte Programm, auch bei Raupen. Fenster liegen immer vor dem Streich.
**Ctrl+Alt+F12 beendet jederzeit** (und nur das, ESC bewirkt nichts). Am echten Desktop wird nichts verändert, es wird nur gelesen.

## Herunterladen

[DesktopStreich.exe (neueste Version)](https://github.com/FrozenStorm/desktop-streich/releases/latest/download/DesktopStreich.exe), nichts zu installieren. Die EXE ist nicht signiert, Windows kann beim ersten Start warnen.

## Bauen und starten

    powershell -ExecutionPolicy Bypass -File build.ps1          # erzeugt bin\DesktopStreich.exe
    powershell -ExecutionPolicy Bypass -File build.ps1 -Test    # zusätzlich Pixelvergleich und Bedienungstest (minimiert kurz alle Fenster und bewegt die Maus)

Es ist nichts zu installieren: Der Compiler (C# 5) und .NET Framework 4.8 gehören zu Windows 10/11.

| Option | Wirkung |
|---|---|
| `--still` | nur der Nachbau, ohne Animationen |
| `--ab SEKUNDE` | ohne Klick beginnen, zu dieser Stelle vorspulen |
| `--vorschau ORDNER SEKUNDE...` | Einzelbilder des Streichs speichern, ohne Vollbild |
| `--messen DATEI` | Bildrate beim Beenden speichern |
| `--export ORDNER` | alle erkannten Teile als PNG und Liste speichern |
| `--fallback` | Ersatzweg erzwingen (siehe unten) |

Fehler landen in `%TEMP%\DesktopStreich.log`.

## Aufbau

- `src/Capture`: Analyse. Ergebnis ist ein `DesktopSnapshot`: Hintergrund je Monitor (ohne Icons), Symbol und Schriftzug je Icon als eigene Bilder mit Alpha, Taskleisten als Bild.
- `src/Scene`: `DesktopScene` stellt jedes Teil als `SceneElement` dar (Position, Skalierung, Drehung, Deckkraft, Rohpixel). `Slice` zerlegt ein Element in Streifen.
- `src/Animation`: `Prank` ist das Drehbuch mit allen Zeiten, `CaterpillarAnimation` und `MeltAnimation` sind die Effekte, der `Animator` treibt sie pro Bild an.
- `src/IconInput.cs`: Maus auf Icons und Raupen. `src/StageWindow.cs`: der Nachbau, dem Desktop zugeordnet und darum immer hinten. `src/TaskbarCover.cs`: Abdeckung der echten Taskleiste.
- `src/ExitGuard.cs`: Ctrl+Alt+F12 in eigenen Threads, wirkt auch ohne Fokus, bei belegtem Kürzel und bei hängender Animation.

Neue Animation: Klasse mit `IDesktopAnimation` (`Start`, `Update`, `Stop`) in `src/Animation` anlegen und in `Prank.cs` einplanen.

## Grenzen

- Kein Rechtsklickmenü, kein Verschieben von Icons, die nachgebaute Taskleiste reagiert nicht.
- Ändert sich die Bildschirmauflösung oder startet der Explorer neu, beendet sich die Anwendung.
- Automatisch ausgeblendete Taskleisten werden nicht ersetzt.
- Pixelgenau ist der Nachbau auf Windows 11 ab 24H2 (dort liegen die Icons auf einer eigenen Ebene). Ältere Versionen nutzen den Ersatzweg: Hintergrund, Icons und Schrift werden neu gezeichnet, sehr ähnlich, aber ohne Verknüpfungspfeile.
- Getestet mit zwei Monitoren bei 100 % Skalierung.

## Neue Version veröffentlichen

`AssemblyVersion` in `src/Program.cs` und den Text in `RELEASE.md` anpassen, dann einen Tag wie `v1.0.1` pushen. GitHub baut die EXE und legt das Release an.
