# QA-007 · Bildrate und Laden nach Generator 6 (r 150 m, Alien-Biome, große Seen)

Datum 30.11.2026 · Branch `feature/alien-biome-sprint-dev` · Windows-Build (Release, 1920×1080 Fenster) ·
Schalter `-ph-benchmark`, `-ph-benchmark-station`, `-ph-benchmark-base`, `-ph-benchmark-tunnel`
(5 s Aufwärmen, 20 s Messung, Kamera schwenkt, alle 0,15 s ein Bohrloch r ≈ 2 m; die ersten 30 Frames zählen nicht).
Gemessen ohne parallel laufende Editor-Tests (ein erster Lauf neben dem PlayMode-Testlauf lag deutlich schlechter und
zählt nicht).

| Ort | Laden bis Szene | Mittel | P95 | P99 | Max | Frames > 16,7 ms | Speicher |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Oberfläche | 10,1 s | 2,14 ms (467 FPS) | 2,60 | 6,97 | 19,7 ms | 7 | 257 MB |
| Raumstation | 10,2 s | 7,21 ms (139 FPS) | 10,88 | 12,14 | 21,0 ms | 7 | 279 MB |
| Elevator-Plattform | 10,2 s | 2,06 ms (485 FPS) | 2,48 | 6,67 | 19,7 ms | 7 | 257 MB |
| Startgalerie | 10,0 s | 2,06 ms (486 FPS) | 2,51 | 6,25 | 19,7 ms | 7 | 255 MB |

Planet: 14 661 477 Zellen, 4 921 gemischte Chunks mit Daten (QA-006 bei r 120: 7,7 Mio. Zellen). Laden bleibt bei
etwa 10 s, der längste Frame nach dem Laden 7,0–7,2 s (Oberflächen-Meshes).

## Befund

- Oberfläche, Plattform und Galerie: Mittelwerte im Rahmen von QA-006 (482–516 FPS dort, 467–486 FPS hier).
- **Offen:** In jedem Szenario genau 7 Frames um 20 ms (QA-006: 0). Ortsunabhängig, auch unter Tage; der
  Entwicklermodus ist ausgeschlossen (Kommandozeilenprüfung zwischengespeichert, kein IMGUI-Layout bei geschlossenem
  Panel, Messung danach unverändert). Vermutung: Garbage Collection durch die rund 1,5-fache Deko-Menge oder
  nachlaufende Chunk-Meshes. Nicht profiliert.
- **Offen:** Raumstation 139 FPS gegenüber 194 FPS in QA-006 – der größere Planet füllt mehr vom Kuppelbild.
