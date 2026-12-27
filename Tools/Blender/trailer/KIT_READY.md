# Trailer-Kit: Ersatzplanet und Wolken

Baut für die Orbit-Aufnahmen des Trailers aus den Höhendaten des Spiels ein feineres Relief desselben Planeten und eine stilisierte
Wolkenschicht. Nur Geometrie: Netze, Normalen und Farben des Planeten macht Unity aus den Radien. Nichts davon gehört ins Spiel.

## Befehle

```sh
KIT=Tools/Blender/trailer/build_ersatzplanet.py
BL=/Applications/Blender.app/Contents/MacOS/Blender
B=Builds/Trailer2/ersatzplanet

# Relief (rund 20 s) und Wolken (rund 15 s)
$BL --background --factory-startup --python $KIT -- --basis $B/basis --out $B/relief --clouds
# dazu alle Kontrollbilder (rund 5 min)
$BL --background --factory-startup --python $KIT -- --basis $B/basis --out $B/relief --clouds --render $B/kontrolle
# nur Bilder eines vorhandenen Reliefs; mit PH_RENDER_CLAY=1 ohne Farben (…_lehm_…), so sieht man die Form allein
PH_RENDER_CLAY=1 $BL --background --factory-startup --python $KIT -- --basis $B/basis --out $B/relief --no-relief --render $B/kontrolle --views orbit_sued,bergflanke
```

| Option | Wirkung |
| --- | --- |
| `--basis DIR` | Eingabe aus Unity (`basis.json`, `face{f}.radius.f32`, `.biome.u8`, `.water.u8`), wird nur gelesen |
| `--out DIR` | `face{f}.radius.f32` (gleiches Raster und Format wie die Basis) und `relief.json` mit allen Messwerten |
| `--clouds` | `wolken.bin` und `wolken.json` in den Ordner `wolken` **neben** `--out` |
| `--render DIR`, `--views a,b` | Kontrollbilder; Anfänge der Bildnamen. `PH_RENDER_SAMPLES` setzt die Abtastungen (24) |
| `--no-relief` | nimmt das Relief, das schon in `--out` liegt |

Verletzt das Relief eine harte Vorgabe oder die Wolken eine Prüfung, endet der Lauf mit Rückgabewert 1. Das Relief wird dann nicht geschrieben.

## Dateien

| Datei | Inhalt |
| --- | --- |
| `ep_grid.py` | Würfelkugel-Raster: Abbildung, Nähte, Fortsetzung über Kanten, Weichzeichner, Steigung |
| `ep_noise.py` | Rauschen und Felsblöcke aus der 3D-Position, fester Startwert |
| `ep_relief.py` | alle Formen, Masken und Grenzen des Reliefs; Zahlen hier ändern |
| `ep_checks.py` | die sechs harten Vorgaben, gemessen am Ergebnis |
| `ep_clouds.py` | Wolken: Rezept, Netz, Verteilung, Dateiformat, Bilder |
| `ep_render.py` | Kontrollbilder (Cycles auf der CPU) |

## Vertrag

- Achsen und Maße: Unity (x rechts, y oben, z vorn), Meter, Planetenmitte im Ursprung. Nur `ep_render.to_blender` rechnet um.
- Jede Form ist eine Funktion der 3D-Position, nie der Koordinaten einer Würfelseite. Gemeinsame Randwerte sind bitgleich.
- Unverändert bleiben: 0,5 m Höhe um jeden Wasserspiegel, 30 m um jedes Bauwerk und jeden Ort, 80 m um Start und Kanone. Danach blendet
  das Relief ein (2,5 m Höhe, 15 m Boden). Was nass war, bleibt nass.
- Wo Pflanzen stehen können (Steigung bis 0,9), höchstens 0,25 m Abweichung, sonst höchstens 3 m.
- `wolken.bin`, je Block: `int32` Ecken, `int32` Indizes, `float32` Orte, `float32` Normalen, `uint32` Indizes. Vorderseiten im
  Uhrzeigersinn wie in Unity: `Cross(b − a, c − a)` zeigt **aus** der Wolke heraus, wie bei `RecalculateNormals` und
  `Planets/WaterSurfaces.cs`. In den Kontrollbildern sind Rückseiten magenta; ein Bild ohne Magenta beweist den Umlaufsinn.

## Grenzen

- Auf ebenem Waldboden, Wiesen und nahe der Orte ändert sich wenig, das verlangt der Vertrag. Reicher werden Klippen, Seeufer,
  Felsenfelder, steile Hänge und der Meeresgrund.
- Der Fuß der Küstenklippen zeigt weiter die Treppe des 0,83-m-Rasters, weil die Küstenlinie unverändert bleiben muss.
