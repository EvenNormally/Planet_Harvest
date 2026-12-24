# Werkzeug-Kit: Kurzanleitung

Handwerkzeuge t00–t12, dazu das unbewegte Requisit t13 (Bauplan). Die sechs Alien-Werkzeuge (t06–t11) werden mit drei Detailstufen gebaut und vor dem Export gegen einen
Vertrag geprüft. Module ohne `SLOTS_MAX` (t00–t05, t12) verhalten sich wie bisher.

## Befehle

```sh
BL=/Applications/Blender.app/Contents/MacOS/Blender
KIT=Tools/Blender/werkzeuge/build_tool.py

# Entwurf: Bilder, kein Export
$BL --background --factory-startup --python $KIT -- t06_resonanzgabel --no-export --render <ordner> [--shots] [--lods]
# Netz- und Durchdringungsprüfung ohne Export (Befunde: ../common/README.md)
$BL --background --factory-startup --python $KIT -- t06_resonanzgabel --no-export --audit <ordner> [--audit-shots]
# Bau mit Vertrags- und Netzprüfung in einen Ordner (nicht ins Projekt)
$BL --background --factory-startup --python $KIT -- t06_resonanzgabel --out Tools/Blender/werkzeuge/out/AlienTool_ResonanceFork
# Installieren: kopiert nur, baut nichts, braucht kein Blender
python3 $KIT -- t06_resonanzgabel --out Tools/Blender/werkzeuge/out/AlienTool_ResonanceFork --install
```

| Option | Wirkung |
| --- | --- |
| `--out DIR` | `DIR/<Name>.fbx`, `DIR/blend/<Name>.blend`, `DIR/manifest/<Name>.json` |
| `--install` | kopiert den geprüften Stand aus `--out`: FBX nach `Assets/_Game/Art/Models/<CATEGORY>/`, Manifest und `.blend` ins Kit. Lehnt ab, wenn der Vertrag verletzt war, die Prüfung offene Befunde hatte oder das FBX nicht mehr das geprüfte ist (Prüfsumme) |
| `--audit DIR` | Prüfbericht `<Name>_audit.txt` und `.json`; `--audit-shots` rendert die größten Befunde. Jeder Export wird geprüft (Vorgabe `OUT/audit`), offene Befunde verhindern ihn (Rückgabewert 1) |
| `--render DIR` | Bilder aus `VIEWS`; `--only tag,tag`, `--frame N` (Bild des Takes), `--level 0..2` |
| `--shots` | zusätzlich `SHOTS` des Moduls (Posen, Details) |
| `--lods` | die drei Stufen nebeneinander, `<Name>_lods.png` |
| `--force` | Export trotz Verstoß oder offener Befunde, nicht installierbar |

`PH_RENDER_SAMPLES` (Vorgabe 24) steuert Cycles. Ohne `--out` und ohne `--no-export` geht der Export wie früher direkt ins
Projekt. `out/` steht in `.gitignore`.

Nach dem Installieren: `python3 Tools/Blender/werkzeuge/gen_tool_rigs.py`, dann in Unity
**Planet Harvest → Modelle → Werkzeuge aus Manifest übernehmen**.

## Modulvertrag

Wie bisher: `NAME`, `CATEGORY`, `GAME_MODEL`, `VIEWS`, `PROFILE`, `HAND`, `RIG`, `build() -> Tool`. Neu:

```python
OLD_SIZE = (0.18, 0.198, 0.649)     # x, y, z der heutigen Fassung ("size" im bisherigen Manifest), Pflicht, +-10 %
SLOTS_MAX = 4                       # schaltet die Vertragsprüfung ein
BUDGET = (35000, 8000, 2000)        # Dreiecke LOD0, LOD1, LOD2; ohne Angabe gilt (25000, 8000, 2000)
PIVOTS = {"Zinke_L": (-0.058, 0, 0.262)}   # optional: Drehpunkte, die bleiben müssen (Toleranz 1 mm)
PARTS = ("Extra",)                  # optional: Pflichtteile, die nicht in RIG stehen
GRIP = (0.012, 0.045)               # optional: Abstand Ursprung -> Griffoberfläche links/rechts; None = kein Griff dort
AUDIT_ALLOW = (("float", "Gehaeuse", "*", (0, .05, .1), .03, "schwebende Rückenschale, Absicht"),)   # optional, werkzeug_audit.py
AUDIT_GROUPS = (("Zinke_L", "Zinke_R"),)   # optional: Teile, die gemeinsam bewegt geprüft werden
SHOTS = (("einsatz", dict(yaw=90, pitch=2, frame=50, level=0, hide=("Wellenimpuls",))),)   # optional

def shape(t):                       # läuft dreimal, t.lod = 0, 1, 2
    body = t.part("Gehaeuse")
    body.add(K.geo_ellipsoid(.05, .04, .1, t.n(48), t.n(24)), None, "pearl_teal")
    ring = t.part("Ring", (0, 0, .2))
    ring.add(K.geo_torus(.05, .004, t.n(64), t.n(10)), K.trs((0, 0, .2)), "glow_turquoise")

def build():
    t = K.Tool(NAME, CATEGORY, "Beschreibung")
    t.build_levels(shape, BUDGET)   # statt t.build()
    animate(t)                      # erst danach, einmal; Teile heißen wie immer
    return t
```

Die Alien-Werkzeuge sind freie Entwürfe (ENTSCHEIDUNGEN #443): Teilenamen, Drehpunkte und Rig bestimmt das Modul, `gen_tool_rigs.py`
überträgt sie ins Spiel. `PIVOTS` braucht nur, wer einen alten Drehpunkt behalten will. Fest bleiben Griff, Maße, Plätze und Akzentfarbe.
Eingaben des Rigs: drive (Halten, Unterwegssein), shot (Schnitt), charge (Abklingzeit), mark (Zielen, Laden, Gestein in Reichweite).

**Requisit (`PROP = True`, Beispiel `t13_bauplan.py`):** ein Gegenstand, mit dem niemand arbeitet. Kein `RIG`, kein Take, kein Griff
(`GRIP` nur, wenn das Modul einen angibt), Akzentfarbe freigestellt; `OLD_SIZE` ist das geplante Maß. Alles Übrige gilt wie bei einem
Werkzeug. `gen_tool_rigs.py` überspringt Requisiten (kein Rig), „Werkzeuge aus Manifest übernehmen“ ebenso (keine Clips): Das Prefab
entsteht über **Planet Harvest → Modelle → Import-Einstellungen und Prefabs aktualisieren**.

Alle Koordinaten sind Unity-Raum im Modell (x rechts, y oben, z Arbeitsrichtung), auch bei Teilen mit Drehpunkt.

**Prüfung (blockiert den Export):** alle Teile aus `RIG` und `Gehaeuse` vorhanden und nicht leer; in Bild 0 des Takes
Skalierung 1, keine Drehung, keine Verschiebung; Drehpunkte; Griff um den Ursprung; Außenmaße; höchstens `SLOTS_MAX`
Plätze und genau eine Akzentfarbe; Budget je Stufe; Take mit Clip-Abschnitten ab Bild 0 und mindestens einem bewegten Teil.

## Detailstufen

- Im FBX: `<Teil>`, darunter `<Teil>__L1` und `<Teil>__L2` (Ursprung gleich, ohne Drehung). `ToolRigBinding` bewegt nur
  `<Teil>`, die Stufen folgen. Unity baut daraus die LODGroup (`Editor/ToolModelImport.cs`).
- `t.lod` aktuelle Stufe, `t.n(48)` Segmente der Stufe (100/50/30 %), `t.pick(a, b, c)` ein Wert je Stufe.
- `part.cyl/ring/lathe` rechnen ihre Segmentzahl selbst um (nicht zusätzlich `t.n`). `part.add` nimmt die Geometrie, wie sie
  kommt: dort `t.n` in den Formen verwenden.
- Formen unter 1,5 % (L1) bzw. 5 % (L2) von `t.size` (0,5 m) fallen weg; `part.add(..., keep=True)` oder `part.keep = True`
  schützt sie. Fasen: L1 ein Segment, L2 keine.
- Liegt L1 oder L2 über dem Budget, wird dezimiert und gemeldet. Unter 50 % leidet die Form: dann `shape()` selbst ausdünnen.

## Formen

`geo_torus(R, r, n, k, squash)`, `geo_ellipsoid(rx, ry, rz, n, rings)`, `geo_gem(radius, front, back, n, girdle)`,
`geo_loft(rings, caps, closed)`, `geo_plate(fn, nu, nv, thick)` (gewölbte Schale mit auslaufendem Rand, für schwebende
Segmente), `catmull(points, steps)`; dazu wie bisher `geo_sweep`, `geo_lathe_z`, `geo_prism`, `axis_frame`, `trs`, neu `mirrored(geo)`.

`K.Tube(ctrl)` für organische Körper: Zeilen `(x, y, z, halbe Breite, halbe Höhe)`, weich verbunden, `u` = 0..1 nach Bogenlänge,
Winkel 0 = rechts, 90 = oben, 180 = links. Liefert Geometrie für `part.add(geo, None, farbe)`:
`skin(nu, na, u0, u1, grow)` Körper, `plate(u0, u1, a0, a1, nu, na, thick, lift, leaf, bend)` schwebende Schale über dem Körper,
`vein([(u, winkel), ...], breite)` Leuchtader auf der Fläche, `at(u, winkel, lift)` Punkt, `matrix(u, winkel)` Rahmen für Linsen.

## Farben und Materialplätze

| Platz | Farben (Schlüssel in `K.PALETTE`) | Klasse |
| --- | --- | --- |
| `PH_finish` | Schalen `pearl`, `pearl_shade`, `pearl_teal`, `pearl_rose`, `shell_violet`, `shell_deep` | `K.ALIEN` = 10 (uv1.x = 11, „Klasse 11“ der Art Bible) |
| `PH_finish` | dunkel `shell_night`, `alien_dark` | `K.JOINT` |
| `PH_finish` | Streben `bone` | `K.PAINTED` |
| `PH_glow_<akzent>` | `glow_turquoise`, `glow_magenta`, `glow_violet`, `glow_mint`, `glow_lime`, `glow_white` (Werte = `AlienToolFx.Accent`) | `K.CRYSTAL` |
| `PH_glass` | alles, was mit `glass` beginnt; nur wenn nötig, im Spiel undurchsichtig | `K.GLASS` |

- Eigene Farben: `K.PALETTE.update({"gabel_kern": ((r, g, b), K.ALIEN)})` (sRGB). Mit `glow_<akzent>_<ton>` entsteht eine Abstufung,
  die im selben Leuchtplatz bleibt. Nicht leuchtende Kristalle: eigene Farbe mit `K.CRYSTAL`.
- Plätze werden erst im FBX zusammengelegt; die `.blend` behält jede Farbe einzeln.
- Im Spiel zählt nur, ob ein Platz mit `PH_glow` beginnt (`ModelLibrary.IsGlow`); die Farbe steckt immer im Vertex.
- `RigKind.Glow` wirkt auf den Renderer des Teils: ein Teil mit Glow-Kanal soll nur aus Leuchtflächen bestehen, sonst glüht
  auch seine Schale.

## Typische Fehler

- Prüfung meldet auf L1/L2 `edges with more than two faces` oder `open`, auf L0 aber nicht: Das kommt vom Dezimieren
  („LOD2 was decimated to …“). `shape()` selbst ausdünnen, bis die Stufe ohne Dezimieren ins Budget passt.
- `scale ... at rest`: Effektteil in Bild 0 auf 0 skaliert. Ruhelage bleibt 1 (Teil klein modellieren, z. B. 1/60, und über
  `RIG` mit `idle: 0`, `work: 60` steuern), siehe `Wellenimpuls` in t06.
- `turned at frame 0`: Der Take muss in der modellierten Lage beginnen. `key_angle(θ)` entspricht in Unity `AngleAxis(-θ)`: im
  Take den negativen Wert des Rigs setzen.
- `grip: no surface`: Ursprung liegt nicht im Griff, oder der Griff gehört nicht zu `Gehaeuse`.
- `exactly one accent colour`: zwei verschiedene `glow_<akzent>`; Abstufungen als `glow_<akzent>_<ton>` benennen.
- Animation vor `build_levels`: Die Objekte gibt es erst danach.
- EEVEE stürzt auf dem Mac ohne Fenster ab; das Kit rendert dort mit Cycles.
