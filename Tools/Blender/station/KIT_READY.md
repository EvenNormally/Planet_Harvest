# Raumstations-Kit: Kurzanleitung

Ein Modell, `OrbitalStation`: große weiße Menschenstation, grob im Stil der ISS, innen begehbar. Drei Detailstufen in einem FBX.
Muster ist das **Gebäude-Kit** (`../gebaeude`, `gebaeude_kit.py`): `<Teil>`, `<Teil>__L1`, `<Teil>__L2`, `COL_Box_*`, Anker als Empties,
Vertexfarben `Col` (Verdeckung im Alpha), UV-Sätze `UVMap` und `Surface`, Slots `PH_finish` und `PH_glow_light`, Manifest.
Prüfklassen und Format der Ausnahmen: `../common/README.md`.

## Befehle

```sh
KIT=Tools/Blender/station/build_station.py
BL=/Applications/Blender.app/Contents/MacOS/Blender

# Entwurf: Bilder und Prüfung, kein Export (Prüfung allein rund 30 s, alle Bilder rund 4 min)
$BL --background --factory-startup --python $KIT -- --no-export --no-bake --render <ordner> --audit <ordner> [--views aussen_vorn,innen_kuppel]
# Bau mit Vertrags- und Netzprüfung
$BL --background --factory-startup --python $KIT -- --out Tools/Blender/station/out --render Tools/Blender/station/out/render --lods
# Installieren: kopiert nur, baut nichts, braucht kein Blender
python3 $KIT -- --out Tools/Blender/station/out --install
```

| Option | Wirkung |
| --- | --- |
| `--out DIR` | `DIR/OrbitalStation.fbx`, `DIR/blend/…`, `DIR/manifest/…`, `DIR/audit/…`; Pflicht außer bei `--no-export` |
| `--install` | kopiert den geprüften Stand: FBX nach `Assets/_Game/Art/Models/Station/`, Manifest und `.blend` in dieses Kit. Lehnt ab, wenn Vertrag oder Prüfung nicht sauber waren oder das FBX nicht mehr das geprüfte ist |
| `--audit DIR`, `--audit-shots` | Bericht der Netzprüfung; Bilder der größten Befunde |
| `--render DIR` | Bilder aus `VIEWS`; `--size 1280x720`, `--views a,b`, `--lods` |
| `--parts` | Dreiecke je Teil und die teuersten Zeilen des Kits |
| `--no-bake` | ohne Verdeckung, nur mit `--no-export` |
| `--record` | schreibt `st_contract.json` neu: **nur bei gewollter Änderung** von Namen, Orten oder Achsen, dann auch Unity anpassen |

Offene Befunde oder ein verletzter Vertrag verhindern den Export (Rückgabewert 1). `out/` steht in `.gitignore`.

## Dateien

| Datei | Inhalt |
| --- | --- |
| `station_layout.py` | alle Maße, reines Python; zuerst hier ändern |
| `station_kit.py` | Palette, Zeichenstift `Pen`, Klasse `Station`, Vertrag, Prüfung, Bilder |
| `sta_huelle.py` | Hülle, Knoten, Andockstutzen, Luftschleuse, Kuppel außen, Tanks, Beschriftung |
| `sta_traeger.py` | Gitterträger, Solarflügel, Radiatoren, Kran, Parabolschüssel |
| `sta_innen.py` | Bausteine innen: Verkleidung, Leuchtbänder, Racks, Türrahmen, Luken, Schilder |
| `sta_ankunft.py`, `sta_werkzeug.py`, `sta_ausbau.py`, `sta_kuppel.py`, `sta_quartier.py` | die fünf Räume |
| `sta_orbital.py` | Modul: Budget, Prüfposen, Ansichten, Kollider, `build(r)` |
| `st_contract.json` | eingefrorener Vertrag, gegen den jeder Bau geprüft wird |

## Raum und Maße

Unity-Raum in Metern: x rechts, **y oben, Schwerkraft −y, −z zeigt zum Planeten**. Ursprung = Mitte des Ankunftsknotens auf dem Boden.
Alle Böden liegen auf y = 0, ohne Stufen. Türen 1,8 × 2,5 m.

| Raum | lichter Raum x | lichter Raum z | Höhe |
| --- | --- | --- | --- |
| Ankunft | −2,5 … 2,5 | −2,5 … 2,5 | 3,0 |
| Aussichtskuppel | −2,2 … 2,2 | −10,15 … −4,15 | 3,0 |
| Werkzeugraum | −2,2 … 2,2 | 4,15 … 18,35 | 3,0 |
| Ausbauraum | −15,15 … −4,15 | −3,6 … 3,6 | 3,6 |
| Quartier | 4,15 … 14,15 | −2,2 … 2,2 | 3,0 |

## Anker

+z des Ankers = Blick- oder Bedienrichtung in den Raum, +y oben. Genaue Werte: `st_contract.json` (`point`, `forward`) und das Manifest
(zusätzlich `rotation` als Quaternion x, y, z, w und `yaw` in Grad).

| Anker | Bedeutung |
| --- | --- |
| `ST_Pad` | Bodenmitte des Teleporters, freie Fläche Ø 3,2 m (Säule Radius 1,6 m von y 0,012 bis 2,58 ist leer, auch mit gehobenen Ringen) |
| `ST_Tool_01` … `_14` | Aufhängepunkt je Wandhalter, 1,30 m hoch; ungerade x = −1,7, gerade x = +1,7, von der Ankunft aus gezählt |
| `ST_Desk_Tools`, `_Pack`, `_Vehicles`, `_Machines`, `_Beam` | Oberkante der fünf Pulte |
| `ST_Turntable` | Mitte Drehteller, Oberkante; Kind von `ST_Turntable_Top`, dreht also mit |
| `ST_BeamFrom`, `ST_BeamTo` | Mündung (Kind von `ST_BeamEmitter`) und Zielscheibe |
| `ST_Arcade_01`, `_02` | Bodenmitte der beiden Automaten, Stellplatz je 1,2 × 1,0 m; +z = Blickrichtung des Bildschirms |
| `ST_Wardrobe` | Bodenmitte vor dem Kleiderspind im Quartier (w = 13,22), +z = in den Raum; hier öffnet E die Figurenanpassung (#561) |
| `ST_Holo`, `ST_Status` | Oberkante Hologrammsockel, Mitte der Statustafel |
| `ST_Window_01` … `_07` | Mitte jeder Fensteröffnung, +z nach außen; 01 ist das mittlere |
| `ST_Crew_01`, `_02` | Stehplätze für zwei Figuren |
| `ST_Sign_Tools`, `_Upgrades`, `_Cupola`, `_Quarters` | Schilder im Ankunftsknoten über den Türen |
| `ST_Sign_Arrival` | Schild im Werkzeugraum über der Tür zurück zur Ankunft |
| `ST_PadTop` | Mitte der unteren Linse des Deckenprojektors über dem Teleporter (0 / 2,60 / 0); dort endet die Lichtsäule |

## Bewegliche Teile

Alle Teile ruhen ohne eigene Drehung: Die lokale Achse ist die Modellachse, der Drehpunkt liegt im Gelenk.

| Teil | Achse | Bereich |
| --- | --- | --- |
| `ST_SolarWing_01` … `_08` | x | ±60°; ungerade = oben, gerade = unten. Weiter nur, wenn alle Flügel denselben Winkel haben |
| `ST_Dish` | y | ±150°; Nicken um x höchstens −5° bis +8° |
| `ST_Turntable_Top` | y | frei |
| `ST_ArmA_*` | Base, Head: y; Shoulder, Elbow, Wrist: x | Base ±100°, Shoulder 0…70°, Elbow −60…0°, Wrist ±12°, Head ±180° |
| `ST_ArmB_*` | wie A | Base ±100°, Shoulder −70…0°, Elbow 0…60°, Wrist ±12°, Head ±180° |
| `ST_Clamp_01` … `_14` | x | 0 = gesperrt (steht vor dem Werkzeug), +90° = offen |
| `ST_BeamEmitter` | x | ±18° |
| `ST_PadRing_01` … `_03` | y (drehen) und +y (heben) | Hub 0 … 1,9 / 1,3 / 0,7 m, Drehung frei; ruhen bündig versenkt im Bodengraben, 01 ist der innerste |
| `ST_PadIris` | y | 0 = geschlossen, ±60° = offen (neun Lamellen) |
| `ST_Fan_01` … `_04` | y | frei; Lüfterräder hinter den Deckengittern |
| `ST_Door_<Cupola, Tools, Upgrades, Quarters>_L` / `_R` | Schieben in der Türebene zur Türmitte | 0 = offen (Ruhe, Blatt steht in der Wandkassette) … 0,9 m = zu; reines Bild ohne Kollider |

`ST_Lamp_01` … `_14`, `ST_PadLamp` (Statuslicht am Bedienpfosten des Teleporters) und `ST_Level_01` … `_05` (Stufenleuchten vor dem
Drehteller, 1 links für den, der hereinkommt) sind eigene Teile mit `PH_glow_light` in Weiß (das Spiel färbt sie durch Multiplikation),
bewegen sich aber nicht. Die Arme hängen als
Kette Base → Shoulder → Elbow → Wrist → Head von der Decke. Die Bereiche gelten je Gelenk **aus der Ruhepose**, nicht in jeder Kombination.
Auf Durchdringung geprüft sind außerdem die Arbeitspose über dem Drehteller (`poses.arms_at_work` im Manifest, Ellbogen dort 73°) und die
halbe Strecke dorthin (alle Winkel × 0,5): Zwischen beiden Posen alle Gelenke gleichmäßig bewegen.

## Regeln

- Farben nur aus der Palette in `station_kit.py`; keine Bildtexturen. Was weiß ist, bleibt in Unity weiß (schlichtes Material ohne Verschleiß).
- Jede Farbe der Palette nennt ihre Flächenklasse (zweiter UV-Satz, x = Klasse + 1). Die Klassen 13 Paneel, 14 Boden, 15 Stoff, 16 Solar,
  17 Folie und 18 Bildschirm wählen in Unity die Lage der prozeduralen Flächentextur (`Art/StationTextures`, #502); das Kit selbst
  bleibt ohne Bilder und ohne zusätzliche Materialplätze.
- Der Teleporter ist Teil von `ST_In_Arrival`: Graben Radius 1,605–1,790 m, 9–10 cm tief, drei Ringe mit rund 10 mm Luft; vier Säulen bei
  (±2,22 / ±2,22) mit Kollider, Bedienpfosten neben der Kuppeltür. Die Ringe sind rotationssymmetrisch und werden nie skaliert.
- Auf dem Drehteller ist der Zylinder Radius 1,0 m von y 0,21 bis 1,80 leer, auch mit den Armen in Arbeitslage (Spannbacken ab
  Radius 1,033 m): Dort stellt das Spiel das gekaufte Ding aus.
- Prüfposen (`AUDIT_GROUPS`): Teleporter (Ringe in mehreren Höhen und Drehungen, Blende 30° / 37° / ±60°), Türen (10 / 50 / 100 % zu),
  Lüfter, dazu wie bisher Flügel, Schüssel, Arme, Bügel, Strahlkopf. Neue bewegliche Teile bekommen dort ihre Posen.
- Die gebackene Verdeckung schwächt `Station.lighten` ab (lange Flächen kaum, nie unter 0,72), sonst werden große Wände und LOD1 grau.
- Fenster sind echte Öffnungen, geschlossen nur durch Kollider. Luken und Luftschleuse sind Attrappen.
- Die Kuppel ist verglast: eine sechseckige Scheibe in der Mitte (Inkreis `DOME_IN` 0,80 m) und sechs geneigte Trapeze darum, zwischen
  Scheibe und Feldkante nur der Rahmen (`PANE_MID`, `PANE_RING`). Innen (`sta_kuppel.py`) und außen (`sta_huelle.py`) lesen dieselben
  Umrisse aus `panels()`; die Öffnung der Hülle ist um `HOLE` weiter als das Glas, damit Laibung und Außenrahmen nie in einer Ebene
  liegen. Die Klappen außen richten sich nach der Scheibe und stehen offen, ihr Scharnier sitzt im Außenrahmen.
- Der Vertrag prüft auch: freie Türen und Gänge, freie Pad-Fläche, Weg vom Pad in jeden Raum (Kapselradius 0,4 m), Kollider hinter jeder
  sichtbaren Wand auf Gehhöhe, höchstens 160 Boxen, Dreiecke 600.000 / 140.000 / 20.000 (ENTSCHEIDUNGEN #503).
- Der Kleiderspind (`wardrobe` in `sta_quartier.py`, offene Nische und Spiegel) ist fester Teil von `ST_In_Quarters`; das Schild „AUSSEHEN“ hängt der Code darüber.
- Die Spielautomaten (`cabinet` in `sta_quartier.py`: 01 Schrottball orange, 02 Frachtsortierer mint) sind fester Teil von `ST_In_Quarters`
  ohne Schrift; das Spiel ergänzt nur Kollider, Schild und Bedienung. Der Vertrag hält sie in 1,1 × 1,9 × 0,7 m um ihren Anker und verlangt
  dafür die Kollider `Arcade_01`, `_02` (1,1 × 1,6 × 0,7 m).
- LOD1 zeigt innen nur Verkleidung und große Möbel, LOD2 nur die Außenhülle.
- Schrift auf der Hülle und Kleinteile dürfen nicht genau auf den Fugen der Platten liegen, sonst meldet die Prüfung `graze` oder `near`.
