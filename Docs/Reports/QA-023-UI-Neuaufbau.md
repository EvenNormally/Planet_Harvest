# QA-023 · Kosten der neuen UI („Feldgerät“)

Branch `feature/ui-feldgeraet`, 22.12.2026. Entscheidungen `ENTSCHEIDUNGEN.md` #328–#347.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Mac mini, Apple M4, 16 GB), Game-View 1920×1080. Die Bildratengrenze hat der Test nicht eigens gesetzt.
- PlayMode-Test `UiEvidencePlayTests.TheUiCostIsMeasured`: Erd-Szene, Entwickler-Voreinstellung „mid“ (Auftrag 10 von 18),
  Solo, Spieler steht still.
- Gemessen über `ProfilerRecorder`: „Main Thread“ (Zeit je Bild) und „GC Allocated In Frame“ (verwaltete Allokation je Bild).
  Angegeben sind Median und 95. Perzentil.
- „HUD aus“ schaltet den Canvas „Feldanzeige“ und die Komponente `EarthHud` ab; Welt, Spieler und alle anderen Systeme
  laufen weiter. Die rund 10 kB je Bild in dieser Zeile stammen also nicht aus dem HUD (Editor, Tests, übrige Systeme).
- Je Zustand 240 Bilder, davor 0,5 s Wartezeit nach dem Umschalten.
- Drei Läufe am selben Tag, jeder Lauf ist eine einzelne Messung.

## Ergebnisse

Zeit des Hauptthreads in Millisekunden je Bild, Median (P95):

| Zustand | Lauf 1 | Lauf 2 | Lauf 3 |
| --- | --- | --- | --- |
| HUD aus | 6,71 (11,41) | 6,61 (11,01) | 6,67 (11,41) |
| HUD in Ruhe | 6,97 (9,73) | 6,92 (9,27) | 6,94 (10,16) |
| Inventar offen | 8,37 (9,26) | 8,02 (9,00) | 8,38 (9,69) |
| Gerätefenster offen (Pufferlager, breit) | 8,60 (11,73) | 8,21 (12,32) | 8,47 (12,94) |

Verwaltete Allokation in Byte je Bild, Median (P95):

| Zustand | Lauf 1 | Lauf 2 | Lauf 3 |
| --- | --- | --- | --- |
| HUD aus | 9959 (10538) | 9959 (10451) | 9959 (10394) |
| HUD in Ruhe | 9959 (10402) | 9959 (10538) | 9959 (10395) |
| Inventar offen | 9915 (11019) | 9915 (10839) | 9915 (10819) |
| Gerätefenster offen | 9915 (11371) | 9915 (11087) | 9915 (11434) |

## Einordnung

- **Das HUD kostet im Median 0,26 bis 0,31 ms** gegenüber „HUD aus“ und allokiert in Ruhe nichts zusätzlich (Median gleich,
  9959 Byte in beiden Zeilen). Der Test schlägt fehl, wenn das HUD in Ruhe mehr als 64 Byte je Bild mehr allokiert als
  „HUD aus“; das hält die Projektregel „keine Allokationen pro Frame“ für das HUD fest.
- **Ein offenes Vollbildmenü oder Gerätefenster kostet 1,4 bis 1,9 ms** gegenüber „HUD aus“. Der Median der Allokation ist
  dabei nicht höher; das 95. Perzentil liegt beim Gerätefenster rund 0,9 kB über „HUD aus“. Das Fenster füllt seine Werte
  in Abständen neu, nicht in jedem Bild.
- Die Anzeigen (`UiShape`) bauen ihr Mesh nur bei Wertänderung neu; `EarthHud.RefreshGuide` baut die Tastenliste nur, wenn
  sich die Lage ändert.

## Grenzen der Messung

- **Kein Vorher-Wert.** Die alte UI wurde vor dem Umbau nicht mit demselben Test gemessen; ein Vergleich vorher/nachher
  liegt deshalb nicht vor. Die Zahlen sind eine Ausgangsmessung für spätere Änderungen.
- Editor im Play Mode, kein Build; absolute Werte sind im Build niedriger. Kein Windows-Rechner, keine GPU-Zeiten.
- Gemessen wurde ein Gerätefenster (Pufferlager) und ein Vollbildmenü (Inventar), nicht jedes Fenster.
- Nicht gemessen: 4 Spieler, große Logistiknetze mit offenem Logistikmenü, 150 % UI-Skalierung.
