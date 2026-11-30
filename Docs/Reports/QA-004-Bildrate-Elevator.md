# QA 004 · Bildrate im Windows-Player mit Space Elevator v3, Platzierungssystem und neuer UI

Gemessen am 30.11.2026 mit `Builds/Prototyp/PlanetHarvest.exe -screen-width 1920 -screen-height 1080 -screen-fullscreen 0`
und `-ph-benchmark` (Planetenoberfläche) bzw. `-ph-benchmark-station` (Raumstation, Planet durch die Kuppel).
Branch `feature/elevator-platzierung-ui`, gleiches Szenario und gleiche Maschine wie QA 003. Je ein Lauf:

```
Ort: Planetenoberfläche
Frames: 11732 · Mittel 1.70 ms (587 FPS) · Median 1.64 · P95 2.13 · P99 3.04 · Max 10.69 ms
Frames über 16,7 ms: 0
Abgebaute Zellen: 1505 · Chunk-Rebuilds: 159 · Meshing 2.84 ms je Chunk

Ort: Raumstation (Planet durch die Kuppel)
Frames: 8074 · Mittel 2.48 ms (404 FPS) · Median 2.41 · P95 3.22 · P99 5.33 · Max 11.14 ms
Frames über 16,7 ms: 0
Abgebaute Zellen: 1507 · Chunk-Rebuilds: 159 · Meshing 2.82 ms je Chunk
```

AMD Ryzen 7 3700X, NVIDIA GeForce RTX 3070, Qualität PC, VSync aus.

## Vergleich mit QA 003

| Lauf | Mittel | P99 | Max | Frames > 16,7 ms |
| --- | --- | --- | --- | --- |
| QA 003, Planet | 1,61 ms (621 FPS) | 4,22 ms | 11,23 ms | 0 |
| QA 004, Planet | 1,70 ms (587 FPS) | 3,04 ms | 10,69 ms | 0 |
| QA 003, Station | 2,44 ms (410 FPS) | 5,17 ms | 10,92 ms | 0 |
| QA 004, Station | 2,48 ms (404 FPS) | 5,33 ms | 11,14 ms | 0 |

## Einordnung

- Der neue Elevator (LOD0 ~48 k Dreiecke laut Manifest, LODGroup mit LOD1 ~21 k / LOD2 ~10 k, Schatten nur für Teile
  > 4 m) kostet auf dem Planeten rund 0,09 ms je Frame; in der Station ist der Unterschied im Messrauschen.
- P99 auf dem Planeten besser als in QA 003; Spitzen bleiben bei ~11 ms (Chunk-Neubau, unverändert).
- Die Bauvorschau allokiert pro Frame nichts (vorab angelegte Linienpuffer, zwischengespeicherte Regeln); sie ist in
  diesem Szenario nicht aktiv und wurde nicht separat gemessen.
- Nicht gemessen: Mittelklasse-PC, Koop mit zwei Prozessen, 1440p/21:9 im Player.
