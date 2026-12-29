# DesktopStreich

Liest den aktuellen Windows-Desktop aus und baut ihn als randlose Vollbild-Anwendung über alle Monitore nach.
Der erste Klick auf ein Icon startet den Streich: Dieses und danach alle anderen kriechen als Raupen davon. 12 Sekunden nach dem Klick beginnen die Taskleisten zu schmelzen.
Klick markiert, Doppelklick öffnet das echte Programm, auch bei Raupen. Geöffnete Fenster liegen vor dem Streich; solange er läuft, sind sie dafür "immer im Vordergrund".
**ESC beendet jederzeit.** Am echten Desktop wird nichts verändert, es wird nur gelesen.

## Bauen und starten

    powershell -ExecutionPolicy Bypass -File build.ps1          # erzeugt bin\DesktopStreich.exe
    powershell -ExecutionPolicy Bypass -File build.ps1 -Test    # zusätzlich Pixelvergleich und ESC-Test (übernimmt kurz den Bildschirm)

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

- `src/Capture`: Analyse. Ergebnis ist ein `DesktopSnapshot`: Hintergrund je Monitor (ohne Icons), Symbol und Schriftzug je Icon als eigene Bilder mit Alpha, Taskleisten mit den Positionen ihrer Knöpfe.
- `src/Scene`: `DesktopScene` stellt jedes Teil als `SceneElement` dar (Position, Skalierung, Drehung, Deckkraft, Rohpixel). `Slice` zerlegt ein Element in Streifen.
- `src/Animation`: `Prank` ist das Drehbuch mit allen Zeiten, `CaterpillarAnimation` und `MeltAnimation` sind die Effekte, der `Animator` treibt sie pro Bild an.
- `src/IconInput.cs`: Maus auf Icons und Raupen. `src/WindowLayer.cs`: geöffnete Programme vor den Streich legen.
- `src/EscapeGuard.cs`: ESC in eigenem Thread, wirkt auch ohne Fokus und bei hängender Animation.

Neue Animation: Klasse mit `IDesktopAnimation` (`Start`, `Update`, `Stop`) in `src/Animation` anlegen und in `Prank.cs` einplanen.

## Grenzen

- Kein Rechtsklickmenü, kein Verschieben von Icons, die nachgebaute Taskleiste reagiert nicht.
- Programme mit Administratorrechten lassen sich nicht anheben. Dann gibt der Streich den Vordergrund ab und die echte Taskleiste kann erscheinen.
- Bereits offene Fenster bleiben verdeckt.
- Offene Fenster werden nicht nachgebaut, gezeigt wird der freie Desktop. Uhr und Taskleiste sind eine Momentaufnahme.
- Pixelgenau ist der Nachbau auf Windows 11 ab 24H2 (dort liegen die Icons auf einer eigenen Ebene). Ältere Versionen nutzen den Ersatzweg: Hintergrund, Icons und Schrift werden neu gezeichnet, sehr ähnlich, aber ohne Verknüpfungspfeile.
- Getestet mit zwei Monitoren bei 100 % Skalierung.
