# QA 005 · Bildrate mit Containerring, Materialstrom und neuem Inventar

Gemessen am 30.11.2026 mit `Builds/Prototyp/PlanetHarvest.exe -screen-width 1920 -screen-height 1080 -screen-fullscreen 0`
und `-ph-benchmark` (Planetenoberfläche), `-ph-benchmark-station` (Raumstation) und neu `-ph-benchmark-inventory`
(Planetenoberfläche, Inventar dauerhaft offen, 3D-Vorschau der Crewfigur rendert jeden Frame).
Branch `feature/versand-container-inventar`, gleiches Szenario und gleiche Maschine wie QA 004. Je ein Lauf:

```
Ort: Planetenoberfläche
Frames: 11775 · Mittel 1.70 ms (589 FPS) · Median 1.52 · P95 2.16 · P99 6.19 · Max 13.24 ms
Frames über 16,7 ms: 0
Abgebaute Zellen: 1505 · Chunk-Rebuilds: 158 · Meshing 2.83 ms je Chunk

Ort: Raumstation (Planet durch die Kuppel)
Frames: 8158 · Mittel 2.45 ms (408 FPS) · Median 2.40 · P95 2.94 · P99 5.42 · Max 11.14 ms
Frames über 16,7 ms: 0

Ort: Planetenoberfläche, Inventar offen (3D-Vorschau)
Frames: 8255 · Mittel 2.42 ms (413 FPS) · Median 2.36 · P95 3.04 · P99 5.39 · Max 11.54 ms
Frames über 16,7 ms: 0
```

AMD Ryzen 7 3700X, NVIDIA GeForce RTX 3070, Qualität PC, VSync aus.

## Vergleich mit QA 004

| Lauf | Mittel | P99 | Max | Frames > 16,7 ms |
| --- | --- | --- | --- | --- |
| QA 004, Planet | 1,70 ms (587 FPS) | 3,04 ms | 10,69 ms | 0 |
| QA 005, Planet | 1,70 ms (589 FPS) | 6,19 ms | 13,24 ms | 0 |
| QA 004, Station | 2,48 ms (404 FPS) | 5,33 ms | 11,14 ms | 0 |
| QA 005, Station | 2,45 ms (408 FPS) | 5,42 ms | 11,14 ms | 0 |
| QA 005, Inventar offen | 2,42 ms (413 FPS) | 5,39 ms | 11,54 ms | 0 |

## Einordnung

- Mittelwert auf dem Planeten unverändert. P99 und Max sind höher als in QA 004 (ein Lauf, Spitzen durch Chunk-Neubau;
  Messrauschen zwischen Einzelläufen wurde nicht über mehrere Läufe gemittelt).
- Offenes Inventar kostet ~0,7 ms je Frame (zweite Kamera auf 512² RenderTexture plus Vollbild-UI); keine Ausreißer
  über 16,7 ms. Die Vorschaukamera ist geschlossen und auf den anderen Reitern deaktiviert.
- Der Materialstrom nutzt einen Pool (keine Allokation pro Frame) und war im Szenario nicht aktiv; nicht separat gemessen.
- Nicht gemessen: Mittelklasse-PC, Koop mit zwei Prozessen unter Last, 1440p/21:9 im Player.
