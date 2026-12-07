# QA-013 · Abbauroboter: Bildrate, Systemzeiten, Allokationen, Sichtprüfung

Datum 08.12.2026 · Branch `feature/roboter-zonen` (Commit `6b5ac55`) · Windows-Build, 1920×1080 Fenster, VSync aus,
Qualität „PC“ · AMD Ryzen 7 3700X, NVIDIA GeForce RTX 3070 · Welt r 340 m (Generator 8, 170,8 Mio Zellen).
Schalter `-ph-dev -ph-benchmark-industrie`, Szene und Ablauf wie QA-010 (6 Großroboter, 1 Präzisionsroboter,
2 Flächenräumer, 12 Ketten, 64 Masten, 12 Gebäude, 12 Drohnen, 90 s Messung). **Je Variante ein Lauf.** Der Unity-Editor war
geöffnet, aber im Leerlauf. Rohberichte: `Logs/QA-013/` (nicht im Repo).

## Ergebnis in Kürze

- **Roboter samt Körperanimation:** zusammen 0,16 ms je Frame im Mittel, höchstens 0,55 ms je Typ (Release).
- **Bildzeit-Ziele weiter verfehlt** und etwas schlechter als in QA-010: P95 11,34 ms (Ziel ≤ 8,5; QA-010: 10,15),
  P99 15,92 ms (Ziel ≤ 12; QA-010: 16,11).
- **Ein Fehler gefunden und behoben:** Das Feld legte je abgefragter Zelle ein Array an (siehe unten).
- **Materialbilanz stimmt** nach 90 s, Spielstand v21 schreibt und lädt.

## Bildzeit

| Lauf | Frames | Mittel | Median | P95 | P99 | Max | Frames > 16,7 ms | Chunk-Neubauten |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| QA-010 Release | 11 901 | 7,56 | 7,05 | 10,15 | 16,11 | 42,32 ms | 98 | 2 793 |
| **QA-013 Release** | 10 806 | 8,33 | 7,80 | **11,34** | **15,92** | 47,22 ms | 78 | 2 947 |
| QA-010 Development | 11 493 | 7,83 | 7,26 | 10,89 | 17,03 | 47,33 ms | 142 | 2 800 |
| **QA-013 Development** | 10 351 | 8,70 | 8,08 | 12,11 | 17,19 | 47,02 ms | 123 | 2 908 |

Im Mittel kostet die Szene 0,8 ms mehr als in QA-010. Gemessen sind davon rund 0,13 ms bei den Robotern und 0,12 ms beim
Strahlnetz. Der Rest ist **nicht aufgeschlüsselt**. In Frage kommen der schnellere Abbau (32 494 statt rund 19 400 Zellen im
Messfenster) und das Zeichnen der neuen Modelle (59 000 bis 142 000 Dreiecke in der höchsten Detailstufe).

## Zeit und Allokationen je System

Zeit aus dem Release-Build, Allokationen aus dem Development-Build (90 s). Die Roboterzeiten enthalten jetzt die Körper
(`RobotRig`); in QA-010 war die Bewegung Teil der alten Flotten.

| System | QA-010 Mittel / Max (Dev) | QA-013 Mittel / Max (Release) | Allokationen QA-010 | Allokationen QA-013 |
| --- | --- | --- | --- | --- |
| Großroboter (6) | 0,027 / 0,196 ms | 0,135 / 0,548 ms | 2 530 in 116 Frames | 1 066 in 524 Frames |
| Präzisionsroboter (1) | 0,004 / 0,196 ms | 0,010 / 0,422 ms | 453 in 41 Frames | 279 in 157 Frames |
| Flächenräumer (2) | 0,007 / 0,177 ms | 0,013 / 0,541 ms | 132 in 12 Frames | 155 in 75 Frames |
| Strahlnetz | 0,256 / 2,150 ms | 0,345 / **9,353 ms** | 26 in 1 Frame | 9 140 in 195 Frames |
| Halt-Prüfung und Gebäude | 0,135 / 1,288 ms | 0,137 / 1,273 ms | 2 in 1 Frame | 2 in 1 Frame |
| Inselindex und Drohnen | 0,243 / 2,454 ms | 0,209 / 1,321 ms | 2 275 in 388 Frames | 2 277 in 397 Frames |

- **Roboter:** Allokationen fallen in rund 5 % der Frames an, nicht in jedem. Woher sie kommen, ist nicht einzeln verfolgt.
- **Strahlnetz:** Die Spitzen passen dazu, dass Masten den Boden verlieren und sinken: Dann baut `BeamNetwork.BuildProps`
  die Objekte der Kette einmal neu (bestehendes Verhalten). Am Ende der Messung war eine Grubenkette deshalb unterbrochen.
  Die Zuordnung ist aus dem Code geschlossen, nicht mit dem Profiler belegt.

## Gefundener Fehler: ein Array je Zelle

Der erste Lauf zeigte bei „Halt-Prüfung und Gebäude“ 1 946 280 Allokationen in 90 s (bis 2 000 je Frame) und 26 statt 3–4
GC-Läufe. Ursache war die neue Kernregel: `Mathf.Max` mit drei Werten legt ein Array an, und `EarthPlanetField.CoreRadius`
wird für jede abgefragte Zelle gerechnet. Verschachtelt liefert sie denselben Wert ohne Allokation (`6b5ac55`).

Dabei fiel auf, dass **vier Allokationstests nie anschlagen konnten** (drei ältere, ein neuer für die Roboter): `GC.GetAllocatedBytesForCurrentThread`
liefert in Unitys Mono immer 0. Sie nutzen jetzt `AllocationProbe` (Profiler-Zähler „GC.Alloc“) und bestehen. Der neue Test
`PlanetHeartTests.SamplingTheFieldAllocatesNothing` meldet mit der alten Zeile 3 910 Allokationen, mit der neuen 0.

## Sichtprüfung im Editor

`SceneShotRunner.RunRobots` stellt alle drei Typen auf und fotografiert sie bei der Arbeit (Bilder in `Docs/Reports/QA-013/`).
Füße und Ketten stehen auf dem Boden, das Werkzeug arbeitet am Rand des Stücks, Raster und Umriss liegen auf dem Gelände.
Über 45 s aufgezeichnet bewegten sich alle drei stetig, ohne Sprung; der Großroboter lief höchstens 5,7 m/s.

## Nicht geprüft

- Sechs Großroboter ohne die übrigen Systeme, also der Anteil des Renderns.
- Robotkörper an Steilwänden. In der Simulation steckte der Großroboter bei 37 m Höhenunterschied in einer Zone kurz bis
  3,5 m im Fels.
- Eine Koop-Sitzung mit zwei echten Spielern.
