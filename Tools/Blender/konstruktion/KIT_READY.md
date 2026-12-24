# Konstruktions-Kit: Kurzanleitung

Die acht Bauteile der Spieler und zwei Pfosten (k01–k10). Drei Detailstufen in einem FBX. Läufer, Netzprüfung und Installation stammen aus
dem Gebäude-Kit (`../gebaeude`, `../common`), das dafür unverändert bleibt.

## Befehle

```sh
KIT=Tools/Blender/konstruktion/build_konstruktion.py
BL=/Applications/Blender.app/Contents/MacOS/Blender

# Entwurf: Vertrag, Netzprüfung, Bilder, kein Export
$BL --background --factory-startup --python $KIT -- k05_wand --no-export --no-bake --audit <ordner> [--render <ordner>]
# nur die Fugenprüfung aller Teile (wenige Sekunden)
$BL --background --factory-startup --python $KIT -- --joints <ordner> [--case "Wand | Wand"]
# Bau mit allen drei Prüfungen, dazu Bilder der Teile und eines Hauses
$BL --background --factory-startup --python $KIT -- all --out <ordner> [--render <ordner> --lods] [--house <ordner>]
# Installieren: kopiert nur, braucht kein Blender
python3 $KIT -- all --out <ordner> --install
```

Immer `all` bauen und installieren: Ändert sich ein Teil, müssen seine Nachbarn neu geprüft sein, sonst lehnt `--install` ab.
FBX gehen nach `Assets/_Game/Art/Models/Construction` (die `.meta` bleibt), Manifest und `.blend` ins Kit. `out/` steht in `.gitignore`.
Der Unity-Import braucht den Ordner `Tools/Blender/konstruktion/manifest` in `Editor/RobotModelImport.Load` (Achsen, Detailstufen).

## Maße (Unity-Raum: x rechts, y oben, z vorn)

| Modul | FBX | Regelvolumen | Kollider (`COL_Box_…`) |
| --- | --- | --- | --- |
| k01 | `Kit_Floor` | 4 × 4, y −0,3 … 0 | `Platte` |
| k02 | `Kit_Platform` | 8 × 8, y −0,3 … 0 | `Platte` |
| k03 | `Kit_Stairs` | 2 × 6, steigt von −z (y 0) nach +z (y 4) | `Lauf`, `Wange0`, `Wange1` (geneigt) |
| k04 | `Kit_Ramp` | 4 × 8, steigt von −z (y 0) nach +z (y 4) | `Lauf`, `Kante0`, `Kante1` (geneigt) |
| k05 | `Kit_Wall` | 4 lang, ±0,15, 4 hoch | `Wand` |
| k06 | `Kit_DoorFrame` | wie Wand, Öffnung 1,4 × 2,6 | `Links`, `Rechts`, `Sturz` |
| k07 | `Kit_Railing` | 4 lang, 1,1 hoch | `Gelaender` |
| k08 | `Kit_Corner` | 0,3 × 0,3 × 1,1 | `Pfosten` |
| k09 | `Kit_Post_Wall` | 0,34 × 0,34 × 4 | `Pfosten` |
| k10 | `Kit_Post_Rail` | 0,34 × 0,34 × 1,1 | `Pfosten` |

Geneigte Kollider sind gedrehte Objekte mit gerader Box im eigenen Raum; der Winkel steht im Manifest (`unity_euler`).

## Vertrag (`CONSTRUCTION = True`, geprüft in `k_kit.check`)

- Ein gezeichnetes Objekt je Teil, keine Lampe, kein Pult, kein Anschluss. Zweiter Materialplatz nur mit `GLOW = True`.
- `LO`/`HI`: Regelvolumen, das kein sichtbarer Punkt verlässt. `EXACT`: Achsen, die auf **jeder** Detailstufe auf 0,1 mm stimmen.
- `COLLIDERS` vollständig, `CLEAR` frei, `BUDGET` eingehalten (LOD1 ≤ 35 %, LOD2 ≤ 8 % von LOD0).
- Netzprüfung wie bei den Gebäuden, aber ohne Boden: Auch Unterseiten zählen als sichtbar.

## Fugenregeln (Begründung im Kopf von `k_formen.py`)

- **Platten** berühren sich mit zwei Graten je Kante. Eine glatte Flanke läge in einer Ebene mit Wandenden und würde flimmern.
- **Wand und Türrahmen** enden gerade bei x = ±2. Fuß und Krone sind leicht gerippt: So kreuzen sich Wände über Eck ohne deckungsgleiche
  Flächen. Der Fuß ist die Krone minus 4 m, zwei Geschosse schließen genau. Keine Fläche liegt auf y = 0, −0,3, 3,7 oder 4,0.
- **Treppe und Rampe** erreichen ihre Endlinie nur mit einer Kante, alles andere endet 6 mm davor. Nichts liegt unter y = 0.
- **Pfosten** stehen 2 cm vor den Wandflächen. Das Eckteil passt in den Geländerpfosten.

## Fugenprüfung (`k_fugen.py`)

Stellt die Teile im Modulabstand zusammen (`CASES`, dazu das Haus aus `HOUSE`) und prüft alle drei Detailstufen:

| Klasse | Bedeutung |
| --- | --- |
| `zfight`, `near` | gleich gerichtete, überlappende Flächen zweier Teile unter 0,2 mm bzw. 1,2 mm |
| `graze` | Flächen zweier Teile schneiden sich sehr flach |
| `gap` | Fuge nicht geschlossen (Stoßfläche, Stoßkante, Lichtprobe), auf LOD0 und LOD1 |
| `proud` | ein Teil steht über seine Modulgrenze |

Offene Befunde sperren Export und `--install`; `--force` gibt es nicht. Ausnahmen nur als `JOINT_ALLOW` mit Grund im Modul, derzeit keine.
Neue Teile: Modul `kNN_….py` anlegen und Fälle in `CASES` ergänzen.
