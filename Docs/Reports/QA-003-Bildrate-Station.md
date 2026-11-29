# QA 003 · Bildrate im Windows-Player nach Raumstation-Hub und gebündeltem Meshing

Gemessen am 29.11.2026 mit `Builds/Prototyp/PlanetHarvest.exe -screen-width 1920 -screen-height 1080 -screen-fullscreen 0`
und den Schaltern `-ph-benchmark` (Planetenoberfläche) bzw. `-ph-benchmark-station` (Spieler steht in der Raumstation,
der Planet wird durch die Kuppel gerendert, unten wird weiter gebohrt). Branch `feature/raumstation-hub`.
Bloom an, 115 v2-Modelle, rund 1 060 Deko-Props. Ist-Werte je eines Laufs:

```
# Planet Harvest · Bildraten-Messung (Player-Build, Rendering aktiv)
Datum: 2026-11-29 14:24 UTC · AMD Ryzen 7 3700X 8-Core Processor  · NVIDIA GeForce RTX 3070 · 1920x1080 · Qualität PC · VSync 0
Ort: Planetenoberfläche
Szenario: 5 s Aufwärmen, 20 s Messung, Kamera schwenkt, alle 0.15 s ein Bohrloch (r≈2 m).
Frames: 12414 · Mittel 1.61 ms (621 FPS) · Median 1.52 · P95 2.05 · P99 4.22 · Max 11.23 ms
Frames über 16,7 ms: 0
Abgebaute Zellen: 1507 · Chunk-Rebuilds: 160 · Meshing 2.80 ms je Chunk

# Planet Harvest · Bildraten-Messung (Player-Build, Rendering aktiv)
Datum: 2026-11-29 14:25 UTC · AMD Ryzen 7 3700X 8-Core Processor  · NVIDIA GeForce RTX 3070 · 1920x1080 · Qualität PC · VSync 0
Ort: Raumstation (Planet durch die Kuppel)
Szenario: 5 s Aufwärmen, 20 s Messung, Kamera schwenkt, alle 0.15 s ein Bohrloch (r≈2 m).
Frames: 8204 · Mittel 2.44 ms (410 FPS) · Median 2.37 · P95 3.24 · P99 5.17 · Max 10.92 ms
Frames über 16,7 ms: 0
Abgebaute Zellen: 1507 · Chunk-Rebuilds: 157 · Meshing 2.84 ms je Chunk
```

## Vergleich mit QA 002

| Lauf | Mittel | P99 | Max | Frames > 16,7 ms | Chunk-Rebuilds |
| --- | --- | --- | --- | --- | --- |
| QA 002, finale Modelle (28.11.) | 1,44 ms (696 FPS) | 2,35 ms | 179,37 ms | 44 | 956 |
| QA 003, Planet | 1,61 ms (621 FPS) | 4,22 ms | 11,23 ms | 0 | 160 |
| QA 003, Station | 2,44 ms (410 FPS) | 5,17 ms | 10,92 ms | 0 | 157 |

## Einordnung

- Ursache der Spitzen bestätigt und behoben: `VoxelPlanet.TryMine` baute je Zelle alle betroffenen Chunks sofort neu.
  Jetzt sammelt `VoxelPlanet.Batch()` die Zellen eines Bohrlochs; neu gebaut wird in `LateUpdate` mit 6 ms Zeitbudget.
  Dadurch sinkt die Zahl der Rebuilds bei gleicher Abbaumenge (1 507 Zellen) von 956 auf 160.
- Das Spiel selbst (Bohrer, Roboter) nutzte schon `DrillStroke` ohne Sofort-Flush; dort wirkt nur das neue Zeitbudget.
- Mittelwert leicht schlechter als QA 002 (mehr Deko, Bloom, Station mit Hologramm am Himmel); die Station selbst kostet
  rund 0,8 ms je Frame, vor allem durch den vollständig sichtbaren Planeten.
- Nicht gemessen: Mittelklasse-Referenz-PC, Koop mit zwei Grafik-Prozessen, 1440p/21:9.
