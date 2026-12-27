# Konstruktions-Kit: Kurzanleitung

Die Bauteile der Spieler, zwei Pfosten (k01–k10), Tor und Fensterwand (k13, k15) und die Einsätze für Tür und Tor (k11, k12, k14). Drei Detailstufen in einem FBX. Läufer, Netzprüfung und Installation stammen aus
dem Gebäude-Kit (`../gebaeude`, `../common`), das dafür unverändert bleibt.

## Befehle

```sh
KIT=Tools/Blender/konstruktion/build_konstruktion.py
BL=/Applications/Blender.app/Contents/MacOS/Blender

# Entwurf: Vertrag, Netzprüfung, Bilder, kein Export
$BL --background --factory-startup --python $KIT -- k05_wand --no-export --no-bake --audit <ordner> [--render <ordner>]
# nur die Fugenprüfung aller Teile (wenige Sekunden)
$BL --background --factory-startup --python $KIT -- --joints <ordner> [--case "Wand | Wand"]
# Bau mit allen Prüfungen, dazu Bilder der Teile und eines Hauses
$BL --background --factory-startup --python $KIT -- all --out <ordner> [--render <ordner> --lods] [--house <ordner>]
# Installieren: kopiert nur, braucht kein Blender
python3 $KIT -- all --out <ordner> --install
```

Immer `all` bauen: Ändert sich ein Teil, müssen seine Nachbarn neu geprüft sein, sonst lehnt `--install` ab. Kommen nur Teile dazu, genügt es,
diese zu installieren (`-- k11_tuerblatt k13_torrahmen … --install`); so bleiben die Dateien der unveränderten Teile unberührt.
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
| k11 | `Kit_DoorLeaf` | Einsatz: x ±0,75, y 0,01 … 2,65 (Rollen bis 2,79), z 0,18 … 0,24 (Griff bis 0,27) | `Blatt` |
| k12 | `Kit_BarLeaf` | wie k11, Gitter | `Blatt` |
| k13 | `Kit_GateFrame` | wie Wand, Öffnung 3,2 × 3,4 | `Links`, `Rechts`, `Sturz` |
| k14 | `Kit_GateLeaf` | Einsatz: x −0,05 … 1,595 ab Angelachse, y 0,03 … 3,385, z ±0,1 | `Fluegel` |
| k15 | `Kit_Window` | wie Wand, Öffnung 2,0 × 1,4 ab y 1,0 | `Bruestung`, `Links`, `Rechts`, `Sturz` |

Geneigte Kollider sind gedrehte Objekte mit gerader Box im eigenen Raum; der Winkel steht im Manifest (`unity_euler`).

## Vertrag (`CONSTRUCTION = True`, geprüft in `k_kit.check`)

- Ein gezeichnetes Objekt je Teil, keine Lampe, kein Pult, kein Anschluss. Zweiter Materialplatz nur mit `GLOW = True`.
- `LO`/`HI`: Regelvolumen, das kein sichtbarer Punkt verlässt. `EXACT`: Achsen, die auf **jeder** Detailstufe auf 0,1 mm stimmen.
- `COLLIDERS` vollständig, `CLEAR` frei, `BUDGET` eingehalten (LOD1 ≤ 35 %, LOD2 ≤ 8 % von LOD0).
- Netzprüfung wie bei den Gebäuden, aber ohne Boden: Auch Unterseiten zählen als sichtbar.

## Einsätze (`INSERT`, geprüft in `k_einsatz.py`)

Ein Einsatz ist ein eigenes Modell, das das Spiel in einen Rahmen hängt und als Ganzes bewegt. Er steht nie neben einem Rasterteil und nimmt
darum nicht an der Fugenprüfung teil; `EXACT` ist frei, `LO`/`HI` ist sein eigenes Volumen. Alle anderen Regeln gelten. Statt der Fugen wird sein
Weg geprüft: auf allen Detailstufen in 30 Schritten (Tor: 30 je Seite) gegen Rahmen, Pfosten, Nachbarwände, Platten und den zweiten Flügel.
Befunde (`hit` = Flächen schneiden sich, `line` = Schiebeblatt verlässt die 4 m) sperren den Export wie offene Fugen.

- **k11, k12:** Ursprung und Achsen des Rahmens, geschlossen 3 cm vor der Außenseite (+z), 1 cm vor einem Wandpfosten. Weg **1,25 m entlang +x**:
  Das offene Blatt endet genau auf der Modullinie, 1,20 m der 1,40 m breiten Öffnung sind frei. Ganz frei würde sie erst ab 1,45 m, dann ragt das
  Blatt 0,20 m ins Nachbarteil. Beides zugleich geht nicht, neben der Öffnung sind nur 1,30 m Wand. Steht an der Ecke x = 2 eine Wand nach
  **außen** (+z), taucht das offene Blatt 15 cm in sie ein.
- **k14:** Angeln bei (∓1,6; 0; 0) des Rahmens, zweiter Flügel um 180° gedreht, Schwenk **±90°**. Die Pfosten stehen dafür 5,5 cm hinter der lichten
  Weite. Nahe der Angel (x < 0,17) ist nichts dicker als ±4,9 cm.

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

Offene Befunde sperren Export und `--install`; `--force` gibt es nicht. Ausnahmen nur als `JOINT_ALLOW` mit Grund im Modul. Derzeit
eine, in k13 und k15: Auf LOD2 liegt ihre Stirnseite unter einer Rampe in deren Flanke (x = ±2), beide in derselben Farbe; die Wand k05 verhält sich
dort ebenso. Neue Teile: Modul `kNN_….py` anlegen und Fälle in `CASES` ergänzen (`wall_like` liefert sie für Teile in der Wandlinie).
