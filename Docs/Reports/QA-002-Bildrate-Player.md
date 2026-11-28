# QA 002 · Bildrate im Windows-Player (Rendering aktiv)

Gemessen mit `Builds/VerticalSlice/PlanetHarvest.exe -screen-width 1920 -screen-height 1080 -screen-fullscreen 0 -ph-benchmark` (Branch feature/vertical-slice-polish, vor dem Austausch der finalen Blender-Modelle). Ist-Werte eines Laufs:

```
# Planet Harvest · Bildraten-Messung (Player-Build, Rendering aktiv)
Datum: 2026-11-28 11:07 UTC · AMD Ryzen 7 3700X 8-Core Processor  · NVIDIA GeForce RTX 3070 · 1920x1080 · Qualität PC · VSync 0
Szenario: 5 s Aufwärmen, 20 s Messung, Kamera schwenkt, alle 0.15 s ein Bohrloch (r≈2 m).
Frames: 14415 · Mittel 1.39 ms (720 FPS) · Median 1.14 · P95 1.62 · P99 2.78 · Max 177.08 ms
Frames über 16,7 ms: 46
Abgebaute Zellen: 1503 · Chunk-Rebuilds: 978 · Meshing 2.91 ms je Chunk
```

## Einordnung

- Auf diesem PC wird 60 FPS im Mittel weit übertroffen; 46 von 14415 Frames (0,3 %) liegen über 16,7 ms, Maximum 177 ms.
- Vermutete Ursache der Spitzen: `VoxelPlanet.TryMine` ruft je Zelle sofort `Flush(int.MaxValue)` auf; ein Bohrloch mit ~20 Zellen baut dieselben Chunks mehrfach im selben Frame. Nicht behoben, nächster Kandidat (Zellen sammeln, einmal flushen).
- Nicht gemessen: Mittelklasse-Referenz-PC, Koop mit zwei Prozessen, Spielstände nach langer Sitzung.

## Wiederholung mit finalen Blender-Modellen (Branch feature/blender-final-models)

```
# Planet Harvest · Bildraten-Messung (Player-Build, Rendering aktiv)
Datum: 2026-11-28 11:20 UTC · AMD Ryzen 7 3700X 8-Core Processor  · NVIDIA GeForce RTX 3070 · 1920x1080 · Qualität PC · VSync 0
Szenario: 5 s Aufwärmen, 20 s Messung, Kamera schwenkt, alle 0.15 s ein Bohrloch (r≈2 m).
Frames: 13918 · Mittel 1.44 ms (696 FPS) · Median 1.20 · P95 1.66 · P99 2.35 · Max 179.37 ms
Frames über 16,7 ms: 44
Abgebaute Zellen: 1507 · Chunk-Rebuilds: 956 · Meshing 2.90 ms je Chunk
```

Player-Log ohne Exceptions oder Mesh-Lesefehler.
