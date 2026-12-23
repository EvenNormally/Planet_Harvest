# Stadt-Kit (Ruinen der Küstenzivilisation): Anleitung

Bauen (headless, von überall; etwa 5 bis 15 s je Modell mit Render):

```bash
/Applications/Blender.app/Contents/MacOS/Blender --background --factory-startup \
  --python Tools/Blender/staedte/build_staedte.py -- <Modell oder Modul ...> [Optionen]
```

| Option | Wirkung |
| --- | --- |
| `--render` | `out/<Model>.png`: links Vorderseite freigelegt (Ruhelage), rechts Rückseite mit Verschüttungsebene `bury` und ausgespieltem Reveal; orange Kapsel = Spieler 2,2 m |
| `--draft` | kleiner und schneller (zum Iterieren) |
| `--no-export` | weder FBX noch Manifest, Vertragsfehler werden nur gemeldet; die Maße landen in `out/manifest_trial/` |
| `--audit=DIR` | Mesh-Prüfung je Modell (`../common/README.md`) samt Weg des Reveal-Teils. Offene Funde sperren den Export, außer das Modell steht in `AUDIT_OPEN` (`build_staedte.py`, Reste der Bereinigung vom 23.12.2026) |
| `--lods` | `out/<Model>_lods.png`, LOD0 bis LOD2 nebeneinander |
| `--view=ex,ey,ez,tx,ty,tz` | freier Blick (Auge, Ziel) nach `out/<Model>_view.png`, z. B. in den Innenraum |
| `--backfaces` | sichtbare Rückseiten magenta (das Spiel zeichnet sie nicht). Auch deckungsgleiche Flächen werden magenta (Flimmern im Spiel): 1 bis 2 cm versetzen. Gewollt doppelseitige Flächen (`both=True`) dürfen magenta sein |
| `--overview` | `out/_<modul>.png`, Übersicht der Stadt aus den gespeicherten `.blend` |
| `--list` | Modelle auflisten |

Ausgabe: `Assets/_Game/Art/Models/Coast/<Model>.fbx`, `manifest/<Model>.json`, `out/` (nicht versioniert). Bei Vertragsfehlern
wird nicht exportiert (Rückgabewert 1). **Nur eigene Module anfassen** (`schleuse.py`, `hochstadt.py`, `wildnis.py`); eigene
Helfer in das eigene Modul schreiben, nicht in `st_kit.py`. Immer nur die eigenen Modelle bauen.

**Manifeste sind eingefroren:** Aus ihnen ist die Welt gebacken. Nach jedem Bau `python3 manifest_frozen.py [Modell …]` (nach
`--no-export` mit `--dir out/manifest_trial`): vergleicht mit `HEAD`, nur Dreieckszahlen dürfen abweichen, sonst Rückgabewert 1.

Sauberes Mesh: nur geschlossene Körper. Dünne Bretter und Tuch mit `p.sheet`, Plattenschalen mit `K.shell_grid`, Mauern und Böden
mit `K.rows_shell`; Teile, die sich an einer Ecke treffen, mit `K._step(m)` um Millimeter versetzen, nie zwei Flächen in eine Ebene legen.

## Ein Modell

Vorlage zum Abschauen: `house_a` in `hafen.py`.

```python
import st_kit as K
from st_kit import FRONT, RIGHT, BACK, LEFT, Opening, model, outline_rect, trs

@model("Lock_PumpHouse", size=(10, 8), height=8, bury=4.0, reveal=("turn", 180), interior=[(0, 2, 0, 8, 3.8, 6)])
def pump_house(m):                              # läuft dreimal: LOD 0, 1, 2
    p, hx, hz = m.main, 4.6, 3.6
    ol = outline_rect(hx, hz)                   # Kanten 0 vorn, 1 rechts (+x), 2 hinten, 3 links
    door = Opening(0, 0.12, 1.8, 2.8, 0.6)      # x, Schwelle, lichte Breite, Höhe, Abschrägung
    lean = K.taper(0.012)
    K.foundation(p, ol, 0.12)                   # voller Sockel bis -3,05 m
    with p.warp(lean):
        fr = K.walls(p, ol, 0, 5, {FRONT: [door]}, {RIGHT: K.ruin_top(-hz, hz, 5.3, 3.9, 4)}, 0.55)
        K.gate_frame(p, fr[FRONT][0], door)
    K.water_ring(m, ol, 3.4, warp=lean, waves=(FRONT,))     # außerhalb des with-Blocks, oder innen ohne warp=
    rv = m.reveal((0, 5, 0))                    # Drehpunkt; danach rv.box(...), K.sun_sign(rv, ...)
    m.col_walls(ol, 0, 5, 0.55, {FRONT: [door]})            # je Wand ein Körper, Tür bleibt frei
    m.col_box((0, -1.45, 0), (2 * hx, 3.2, 2 * hz))         # Boden
```

`@model`-Parameter: `size` und `height` = Sollmaße (geprüft ±10 %, Dachüberstand, Gesims und Ruhelage des Reveal zählen mit),
`bury` 40 bis 60 % der Höhe, `budget` Standard 12.000 (große Bauten bis 16.000), `site=False` für Bauteile ohne Stätte (kein
Reveal nötig), `moss`, `sediment` 0 bis 1 für die automatische Verwitterung.

## Raum und Rahmen

- Alles in Unity-Metern: x rechts, y oben, **z vorn (Tür +z)**, y = 0 ist die Bodenlinie.
- **Wandrahmen** (`m` der Wandbausteine): x entlang der Wand, y oben, z = Außennormale, Wandfläche bei z = 0. Vorn ist
  Rahmen-x = Modell-x; von außen betrachtet zeigt +x nach **links** (Unity ist linkshändig). Woher: `fr = K.walls(...)` →
  `fr[kante][0]`, oder `K.wall_frame(punkt, normale)`, `K.edges_of(outline)`.
- `trs(pos, rot, size)` = Unity-Matrix, `axis_frame(origin, achse)` = lokales y entlang der Achse.
- `with p.warp(fn)`: biegt alles im Block. `K.taper(k)` (geböschte Wände, 0,01 bis 0,03 je Meter), `K.lean(rx, rz, pivot)`
  (gekippt), `K.bend_round(R)` (runde Wand: Rahmen `None`, x = Bogenlänge, `max_dx=0.8`, `recess=0.12`).
- Grundrisse: `outline_rect(hx, hz, ch)` (mit `ch` Achteck, dann 8 Kanten), `outline_ngon(r, n)`.

## Formen (`Part`-Methoden, alle mit optionalem `m=`)

`box(pos, size, farbe, rot, ch=Fase)`, `beam(p0, p1, b, h, farbe)`, `rod(p0, p1, r, farbe)`, `lathe([(r, y)...], farbe, pos, n, axis=)`,
`prism(umriss_xy, z0, z1, farbe, m, ch=)`, `plate(umriss_xz, y0, y1, farbe)`, `sweep(punkte, profil, farbe)`,
`tube(punkte, r0, r1, farbe)`, `torus(pos, normale, R, r, farbe)`, `loft(ringe, farbe)`, `rock(pos, size, farbe)`,
`quad(a, b, c, d, farbe)` (offen, zahlenmäßig gegen den Uhrzeigersinn), `add(geo, farbe, m)`.

**LOD automatisch:** Teile mit kleiner Diagonale entfallen (LOD1 unter 0,55 m, LOD2 unter 1,7 m), `keep=True` verhindert das.
Fasen gibt es nur in LOD0. Eigene Abfragen über `K.cur_lod()`. Reveal, Linien und Kollision kommen nur aus LOD0.

Farben: `K.PALETTE` (`stone`, `stone_light`, `stone_dark`, `stone_deep`, `stone_warm`, `bronze`, `bronze_dark`, `copper`, `verdigris`,
`wood*`, `tile_red`, `tile_dark`, `plaster`, `moss`, `leaf`, `leaf_teal`, `root*`, `sediment*`, `glass`, `glow_amber`, `glow_cyan` ...).
Vorschlag zur Unterscheidung: Hafen Kupferdächer, Schleuse Bronzeplatten und Flachdächer, Hochstadt `tile_red`.

## Stilbausteine

| Baustein | Zweck |
| --- | --- |
| `foundation(p, outline, top)` | Sockel bis −3,05 m; **jede frei stehende Stütze, Stufe, Säule braucht einen eigenen** (`column(..., base_to=-3.05)`) |
| `walls`, `masonry(p, m, x0, x1, y0, y1, dicke, openings, top, skip=, back=)` | Mauerwerk aus Einzelsteinen; `top` = Bruchkante (`ruin_top` oder Funktion x → Höhe), `skip(x, y)` = Loch, `back="stones"` für freistehende Mauern. Moos auf Bruchkanten kommt von selbst |
| `quoins`, `moulding` | Eckquader, gemeinsames Steinprofil als Gesims/Sockel (`skip(kante, x)`, `gaps`) |
| `Opening`, `gate_frame(p, m, o, rings=)`, `window`, `bronze_leaf` | abgeschrägtes Tor aus Keilsteinen, gestuft mit `rings` (dann die Wand um 0,44 je Zusatzring breiter und 0,22 höher öffnen), Fenster mit Gitter, Bronzeflügel |
| `water_ring(m, outline, y, waves=, warp=, skip=)`, `water_lines`, `wave_emblem(m, rahmen, x, y, w)` | die drei Wasserstandslinien (Pflicht, landen in `<Model>_Lines`); Wellen an Schauseiten, gerade Linien sonst (spart Dreiecke) |
| `gable_wall`, `gable_roof`, `sheet_roof`, `bronze_hood`, `dome` | Dachformen; `skip(u, v)` reißt Löcher, Sparren bleiben stehen |
| `column`, `arch` + `arch_opening`, `stairs` + `stair_collider`, `floor_slabs` | Treppe beginnt im Rahmenursprung und steigt nach −z (also in die Wand hinein) |
| `bronze_strap`, `mooring_ring`, `bollard`, `chain`, `sun_sign`, `crate`, `barrel` | Beschläge, Zeichen (Sonne über drei Wellen), Ausstattung |
| `rubble`, `sand_drift`, `roots(p, rahmen, x, y, laenge)`, `vines(p, rahmen, x0, x1, y, laenge, dichte, z, seed, leaf=)`, `moss_edge`, `moss_pad`, `broad_plant` | Einsturz und Bewuchs. `moss_edge` nur auf unversehrte Gesimse, Bruchkanten haben schon Moos |

## Reveal: Vertrag mit der Animation

Ruhelage (eingefahren, geschlossen) modellieren, Drehpunkt über `m.reveal(pivot)`. `rise` = Meter entlang +y. `turn` und
`open` drehen beide um die **Hochachse** durch den Drehpunkt, `amount` in Grad, auch negativ (positiv: was nach +z zeigt,
schwenkt nach +x). Klappen mit waagerechter Achse gibt es nicht: als `rise` bauen oder als schwenkenden Flügel. Torflügel:
Drehpunkt an der Angel; bei zwei Flügeln ist nur einer das Reveal. Genau ein Teil je Modell, höchstens 3.000 Dreiecke. In
Ruhelage darf es verdeckt sein. Im rechten Bild prüfen.

In `_Lines` steht der Linienindex in `Surface.v` (uv1.y): 0 untere, 0,5 mittlere, 1 obere Linie (nacheinander einschaltbar).

## Typische Fehler

- „ground cells without a footing“: etwas steht über Boden ohne Sockel (Stufe, Schutt außerhalb, Gesims). Sockel ergänzen oder
  Schutt nach innen legen. Schutt und Pflanzen zählen auch zum Grundriss.
- Linien unsichtbar: `water_ring` ohne `warp=` bei geböschten Wänden, oder innerhalb des `with`-Blocks mit `warp=` (dann doppelt
  gebogen). `with m.main.warp(...)` biegt `m.lines` mit.
- LOD2 über 12 %: Fensterrahmen, Gesimse (`keep=True`) hinter `if K.cur_lod() < 2` setzen. LOD1 über 40 %: Ausstattung ebenso.
- LODs müssen gleich aussehen: Zufall nur über `K.rng("name", seed)`, nie über Aufrufe, die von der LOD abhängen.
- Türen mindestens 1,6 × 2,75 m licht, Stufen höchstens 0,25 m hoch, Innenboden höchstens 0,2 m über der Bodenlinie.
- Höchstens 8 `COL_`-Körper. Das Spiel nimmt die **Hüllbox jedes Körpers, der sie zu mindestens 70 % füllt, als Mauerwerk**
  (dort muss nicht gegraben werden): ein Körper je Wand, Pfeiler oder Platte, nie eine Box über einen Innenraum (wird
  geprüft). `m.col_walls` legt je gerader Wand einen Körper an (schräge Wände teilen sich einen) und liefert eine Liste.
  Kleinteile sammeln: `m.col_box(pos, size, into=koerper)`; so ein lockerer Körper kollidiert, zählt aber nicht als Mauerwerk.
- `interior` sind Luftquader, die mit Erde gefüllt werden: nicht in Wände ragen lassen.

**Drehsinn bei `turn`/`open`:** positives `amount` dreht wie `Quaternion.AngleAxis(amount, up)` im Spiel, also +x nach −z
und −x nach +z (nach vorn). Das Prüfbild zeigt die Endpose nur von hinten; ein Teil an der Vorderseite deshalb nachrechnen
oder die Endpose von vorn rendern (`--view=… --awake`, ohne `--render`), sonst schwenkt es unbemerkt in die Wand.
