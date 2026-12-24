# Pflanzen-Kit · Kurzanleitung

Status: einsatzbereit. Die Signaturen unten bleiben kompatibel. Maße in Unity-Koordinaten (Meter, y oben, Ursprung am
Boden in der Stammmitte). Vertrag: Name, Budget und Vertexdaten prüft `p_export.check`, bei Fehlern entsteht keine FBX.

## Aufrufe (im Repository)

```
B=/Applications/Blender.app/Contents/MacOS/Blender
$B --background --factory-startup --python Tools/Blender/pflanzen/build_plants.py -- Fern_Giant --render --quick --no-export
$B ... build_plants.py -- Fern_Giant Bush_Broadleaf --render --compare     # exportiert FBX + Manifest
$B ... build_plants.py -- all            $B ... build_plants.py -- --forest [--quick]
```

- `--render` schreibt `out/<Art>.png` (drei Zeilen L0, L1, L2 mit je V1..V6, jede Variante in ihrer Spalte; Figur 1,8 m) und `out/<Art>_nah.png`
  (V1, V3, V4 aus Augenhöhe; **der wichtigste Blick, der Spieler sieht Kronen von unten**).
- `--backfaces` malt sichtbare Rückseiten magenta (das Spiel zeichnet sie nicht). `--compare` legt die Referenzbilder dazu.
- `--forest` mischt alle Arten, deren `.blend` in `out/` liegt, dicht auf einem Hügel (`out/Waldstueck.png`).

## Artenmodul (`unterwuchs.py`, Muster: `baeume.py`)

```python
import p_kit as K
from p_kit import LEAF, UP, WOOD, bark, direction, ramp

def fern_giant(p):                                 # p = K.Plant: eine Variante in einer LOD
    r = p.rng("form")                              # Zufall je Namensschild, in allen LODs gleich
    count = p.pick(7, 9, 6, 11, 8, 10)             # ein Wert je Variante 1..6
    seg = p.q(5, 3, 2)                             # ein Wert je LOD
    shade = ramp("teal_dark", "teal", "teal_light")
    for i, g in enumerate(K.rosette((0, -0.02, 0), UP, count, 1.4, 0.42, r, pitch=50, seg=seg, shape="broad", droop=0.5)):
        p.add(g, lambda v, t, k: shade(k * 0.7 + t * 0.3), LEAF, flex=1.0, jitter=0.06, tag="leaf%d" % i)
    p.add(K.roots(3, 0.06, 0.4, r, 4, 2, 0.1), "bark", WOOD)      # der Fuß muss unter y = 0 reichen
    p.deform(("displace", 0.15, 0.8, p.species + str(p.variant)), ("bend", 12, r.uniform(0, 360)))

SPECIES = {"Fern_Giant": dict(build=fern_giant, category="bush", size="small", height=(1.5, 2.5),
                              heights=(1.6, 2.4, 1.9, 2.1, 1.5, 2.3), trunk_radius=0.2, blocks=False)}
```

- Budget je Stufe (`K.BUDGET`): Bäume 5000/1800/350 Dreiecke, `size="small"` 600/360/100. Das sind Obergrenzen, keine Ziele. `heights` = Zielhöhe je Variante; `finish()` skaliert die Pflanze
  genau darauf und setzt den tiefsten Punkt auf -0,5 m. Liegende Arten (`Log_Fallen`): `height` ist die Höhe über dem Boden,
  nicht die Länge; oder `p.fit = False` und Maße selbst treffen.
- Jede der sechs Varianten gibt es in allen drei Stufen: `<Art>_V1__L0` … `<Art>_V6__L2`, zusammen 18 Meshes. Die Fernstufe
  muss Farben, Umriss, Proportionen und Höhe ihrer eigenen Variante behalten, sonst springt die Pflanze beim Gehen sichtbar um
  (bis Dezember 2026 gab es nur zwei Fernformen `A`/`B` für alle sechs). In der Übersicht je Spalte von oben nach unten vergleichen;
  **L1 hat denselben Umriss wie L0** (gleiche Teller, Radien, Randpunkte, Blattzahl) und spart nur Segmente und Innendetail: das Spiel
  wechselt hart zwischen den Stufen, ohne Überblenden.
  `p_export.check` meldet als Hinweis, wenn L2 in Farbe oder Breite deutlich von L0 abweicht.
- `p.collider(x, z, radius, höhe)` schreibt senkrechte Kapseln je Variante ins Manifest (nur für blockende Arten nötig).

## Helfer (alle liefern `Geo` mit `v`, `f`, `t`, `k`)

| Helfer | Zweck |
| --- | --- |
| `tube(points, radii, n, ridges, depth, twist, flare, tip, squash)` | Stamm, Ast, Stängel, Ranke; `radii` wird über die Länge abgetastet, `flare=(höhe, stärke, lappen, phase)` Wurzelanlauf |
| `roots(count, r0, reach, rng, n, steps, height)` | Wurzelarme bis -0,5 m |
| `skin(nodes, edges, smooth, target)` | verschweißtes Astwerk über Skin-Modifier, Knoten 0 = Wurzel |
| `leaf(base, along, up, length, width, seg, shape, lift, droop, fold, thick)` | dickes geschlossenes Blatt; `seg*6-3` Dreiecke (`fold<0`: V-Falte, `seg*8-4`); `seg=1` ist ein `chip`; Formen `broad lance round drop blade` |
| `chip(base, along, up, length, width, fold)` | billigstes Blatt, 6 Dreiecke |
| `flake(base, along, up, length, width, fold)` | Blatt der Fernstufe, 4 Dreiecke, geschlossen |
| `thin(points, count)` | Indizes der Pfadpunkte, die die Form am besten halten: verteilt die wenigen Segmente der Fernstufe |
| `rosette(base, axis, count, length, width, rng, pitch, ...)` | Blattkranz, Liste von Geos |
| `pad(centre, rx, rz, height, rng, n, lobes, axis, spin, jag, rings, ..., peak)` | flacher Kronenteller mit gezacktem Rand |
| `Canopy(centre, rx, rz, height, rng, lobes, axis, spin, jag, ..., peak, fine)` | feiner Kronenteller der Bäume: `.mesh("near" \| "mid" \| "far", n, shut)`, der Rand ist bei gleichem `n` in `near` und `mid` Punkt für Punkt gleich; `shut=False` ohne Unterseite, für eine Kuppel, die in einem Teller steckt; `.frill(r, n)` Reihe Blattspitzen auf der Oberseite (4n Dreiecke, nur L0); `.top(yaw, r)`, `.shingle(yaw, r, lift)` Punkt und Lage auf der Oberseite |
| `stitch(a, b)` | Flächen zwischen zwei Ringen mit verschiedener Punktzahl |
| `blob(centre, radii, rng, detail, rough, flat)` | Klumpen (20/80/320 Dreiecke) |
| `lathe(profile, n, m, wobble, lobes)`, `cap(m, r, kind, n, gills, stem, ...)`, `cap_profile(kind, rows)` (`rows="fine"`: runder Hut), `cap_point`, `dot`, `bracket` | Drehkörper, Pilzhut (`dome flat bell bowl ball`) mit Lamellen (`far=True`: glatte Unterseite aus n Dreiecken), Punkte, Konsolenpilz |
| `along_curve(geo, points, count)` | Array- + Curve-Modifier: Teil (entlang +z) längs eines Pfads wiederholen |
| `hang(start, length, rng)`, `spline(points, steps)`, `place(origin, axis, spin, scale)`, `frame_out(origin, out, pitch, roll)` (Lage für `bracket`), `direction(yaw, pitch)` | Pfade und Lagen |
| `modify(geo, stack...)`, `p.deform(stack...)` | Modifier: `("displace", stärke, größe, seed)`, `("bump", ...)`, `("bend", grad, richtung)`, `("twist", grad)`, `("taper", faktor)`, `("decimate", anteil)` |
| `ramp(farben...)`, `mix`, `bark(dark, mid, light, scale, moss)` | Farbfunktionen; Farbe in `p.add` ist Schlüssel aus `K.PALETTE`, RGB oder `f(v, t, k)` |

`t` läuft längs des Teils (0 Ansatz, 1 Spitze), `k` ist die helle Seite (Oberseite, Mittelrippe, Rindenwulst).
`p.add(geo, farbe, klasse, flex, anchor, jitter, tag)`: Klassen `WOOD` 8, `LEAF` 9, `GLOW` 7 (Kristallklasse, Vereinbarung für
Leuchtteile, weil es nur ein Material gibt), `MATTE` 1 für Pilze, Blüten und Früchte
(`LEAF` verschiebt den Farbton je Pflanze stark ins Gelb- oder Blaugrüne, siehe `Flora.shader`). `flex` gibt Spitzen zusätzliches Biegegewicht. `anchor` = Höhe des
Ansatzes: hängende Teile und Kronenteller schwingen mit ihrem Ast, statt abzureißen.

## Typische Fehler

- **Offene oder einlagige Flächen**: das Spiel zeichnet keine Rückseiten. Blätter immer mit `leaf`/`chip`, Rohrenden im Boden
  oder in anderen Teilen verstecken; mit `--backfaces` prüfen.
- **LODs weichen ab**: Zufallszahlen, die nur in einer LOD gezogen werden, verschieben alle folgenden. Für jedes Teil ein eigenes
  `p.rng("name%d" % i)` und alle Maße ziehen, bevor nach `p.lod` verzweigt wird; `tag` für `jitter` angeben.
- **Verformungen je Stufe**: `bend`, `twist` und `taper` rechnen über den Hüllquader. `finish()` leiht L1 und L2 deshalb Hüllquader und
  Breitenmaßstab von L0; L0 muss im selben Lauf zuerst gebaut werden (macht `build_plants.py` so).
- **Budget überschritten**: das Kit dezimiert automatisch und meldet es. Bis etwa 10 % unsichtbar, darüber Segmente senken.
- **Teile reißen auseinander**: Verformungen der ganzen Pflanze nur über `p.deform`, nicht je Teil. `displace` wirkt stetig im Raum.
- L2 aus wenigen großen Körpern bauen (Rohr mit 3 bis 5 Seiten, `pad(..., rings=3, n=6)`, `blob(detail=0)`, `flake`), keine Kreuzbilder.
- **L2 lässt Teile weg**: die übrigen behalten Nummer, Winkel und Zufallszahlen (`for i in (j * anzahl // gezeigt for j in range(gezeigt))`),
  nicht neu verteilen. Ansätze auf den groben Pfad der Fernstufe legen, nicht auf den feinen, sonst schweben Äste und Blätter.
- Eigene Farben: `K.PALETTE.setdefault("name", K.hexc("#..."))` im Artenmodul, das Kit nicht ändern.
