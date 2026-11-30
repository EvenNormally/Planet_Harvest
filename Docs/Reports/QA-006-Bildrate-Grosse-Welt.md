# QA 006 · Bildrate und Laden auf der großen Welt (r 120 m, Plattform v4)

Gemessen am 30.11.2026 mit `Builds/Prototyp/PlanetHarvest.exe -screen-width 1920 -screen-height 1080 -screen-fullscreen 0`
und den Schaltern `-ph-benchmark` (Oberfläche am Spawn), neu `-ph-benchmark-tunnel` (Startgalerie unter Tage) und
`-ph-benchmark-base` (Deck der Elevator-Plattform zwischen Containern und Ports), dazu `-ph-benchmark-station` und
`-ph-benchmark-inventory`. Szenario wie QA 004/005: 5 s Aufwärmen (ab Frame 31), 20 s Messung, Kamera schwenkt, alle
0,15 s ein Bohrloch (r ≈ 2 m) nahe dem Spawn. Branch `feature/elevator-welt-ausbau`. Je ein Lauf.
AMD Ryzen 7 3700X, NVIDIA GeForce RTX 3070, Qualität PC, VSync aus.

| Ort | Mittel | FPS | Median | P95 | P99 | Max | Frames > 16,7 ms |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Oberfläche | 2,08 ms | 482 | 1,92 | 2,54 | 7,14 | 13,50 | 0 |
| Startgalerie (Tunnel) | 1,94 ms | 516 | 1,79 | 2,38 | 6,08 | 13,18 | 0 |
| Elevator-Plattform | 1,98 ms | 506 | 1,80 | 2,43 | 7,08 | 13,25 | 0 |
| Raumstation (ganzer Planet im Blick) | 5,15 ms | 194 | 5,01 | 7,29 | 9,07 | 14,56 | 0 |
| Oberfläche, Inventar offen | 2,79 ms | 359 | 2,71 | 3,52 | 6,01 | 13,48 | 0 |

Weitere Werte: Meshing 3,1 ms je Chunk-Neubau (150 Neubauten in 20 s, Budget 6 ms je Frame); Speicher (Unity) 211–230 MB;
3 078 Chunks mit Daten von 4 913; Planet 7 690 128 Zellen.

## Laden

| Stand | Laden bis Szene | längster der ersten Frames | Summe |
| --- | --- | --- | --- |
| erster Build der großen Welt | 19,1 s | 16,1 s (im ersten Lauf als „Max 16 091 ms“ in die Messung gerutscht) | ≈ 35 s |
| nach Parallelisierung | 7,4 s | 4,3 s | ≈ 12 s |

Ursachen und Maßnahmen: Das Sampling der 3 078 Oberflächen-Chunks lief einfädig (10,6 s) und die Tiefe wurde je Zelle
doppelt berechnet → `Parallel.For` über alle Kerne und gemeinsame Tiefe (0,73 s, Zellzahl identisch); die Suche der
Oberflächen-Chunks (2,1 s) läuft ebenfalls parallel; der Benchmark zählt die ersten 30 Frames (Shader-/Mesh-Upload)
jetzt als Start und nicht als Frame-Zeit. Ein Ladebildschirm für die verbleibenden ≈ 12 s fehlt noch (offen).

## Vergleich mit QA 005 (48-m-Planet)

| Lauf | QA 005 | QA 006 |
| --- | --- | --- |
| Oberfläche | 1,70 ms (589 FPS) | 2,08 ms (482 FPS) |
| Raumstation | 2,45 ms (408 FPS) | 5,15 ms (194 FPS) |
| Inventar offen | 2,42 ms (413 FPS) | 2,79 ms (359 FPS) |

Die Station sieht jetzt den ganzen 120-m-Planeten mit ≈ 1 200 Chunk-Meshes und 4 600 Deko-Teilen (Deko-Sektoren sind
dort ausgeblendet, die Chunks nicht): größter relativer Anstieg, aber weit über 60 FPS. Ein grobes Fern-LOD für Chunks
ist damit derzeit nicht nötig („Jobs/Burst nur, wenn die Messung es verlangt“).

## Nicht gemessen

- Mittelklasse-PC (nur die Entwicklermaschine), 1440p/4K.
- Zwei parallele Bohrer + Roboter auf der großen Welt im Player (das Editor-Szenario `ProfilingScenarioTests` deckt zwei
  Bohrer mit Netz ab, Ergebnis siehe Testlauf); Großmaschinen gibt es noch nicht (Ticket M3-01).
- Langzeitlauf mit 2 h Abbau im Player; die Spielstandgröße dafür ist simuliert (`VoxelStorageTests`: 517 225 Zellen
  → 173 KB Delta).
