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
| `station_motion.py` | Posen, die das Spiel fährt (reines Python): Armrechnung, Zeitversatz der Gelenke, Klappenfolge. Gleiche Regeln wie `Station/StationArmIk.cs`, `UpgradeBayPlan.cs` und `StationShutters.cs`: immer beide Seiten ändern |
| `station_kit.py` | Palette, Zeichenstift `Pen`, Klasse `Station`, Vertrag, Prüfung, Bilder |
| `sta_huelle.py` | Hülle, Knoten, Andockstutzen, Luftschleuse, Kuppel außen, Tanks, Beschriftung |
| `sta_traeger.py` | Gitterträger, Solarflügel, Radiatoren, Kran, Parabolschüssel |
| `sta_innen.py` | Bausteine innen: Verkleidung, Leuchtbänder, Racks, Türrahmen, Luken, Schilder |
| `sta_tuer.py` | Türen: Blätter, Schlösser, Riegel, Rahmen, Durchgang, Schildplatte; `pose()` nennt die Prüfposen |
| `../common/mesh_fuse.py`, `../common/mesh_skin.py` | vereinigen die Körper eines Teils zu einer Haut und räumen das Netz auf |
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
| `ST_Switch` | Mitte des Klappenschalters am Geländer der Kuppel, +z = in den Raum; hier öffnet und schließt E die Klappen (#636) |
| `ST_Holo`, `ST_Status` | Oberkante Hologrammsockel, Mitte der Statustafel |
| `ST_Window_01` … `_07` | Mitte jeder Fensteröffnung, +z nach außen; 01 ist das mittlere |
| `ST_ShutterEdge_01` … `_07` | freie Kante jeder Kuppelklappe (Kind der Klappe); +z = Richtung der Klappe vom Scharnier aus, wenn sie zu ist. Achse und Winkel folgen daraus |
| `ST_ArmA_Tip_1` … `_3`, `ST_ArmB_Tip` | Werkzeugspitzen, Kinder des Kopfs: Greifer, Schrauber, Scanner; Schweißdüse. **−y = Richtung, in die das Werkzeug zeigt** (32° aus der Kopfachse geneigt) |
| `ST_Turntable_Contact` | Eingriffspunkt von Zahnkranz und Ritzel; das Spiel liest daraus die Übersetzung (120 : 12 Zähne) |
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
| `ST_ArmA_*` | Base, Head: y; Shoulder, Elbow, Wrist: x | Base ±100°, Shoulder 0…100°, Elbow −125…0° (allein nur bis −60°, darüber nur mit gesenkter Schulter), Wrist −12…80°, Head ±180° (Revolver: 0 / 120 / −120° = Greifer / Schrauber / Scanner zum Teller) |
| `ST_ArmB_*` | wie A | Base ±100°, Shoulder −100…0°, Elbow 0…125°, Wrist −80…12°, Head ±180° |
| `ST_ArmA_Finger_1` … `_3` | quer zum Werkzeug durch das eigene Scharnier | 0 = zu … 26° = offen |
| `ST_Jaw_01` … `_04` | Schieben zur Tellerachse (Kinder von `ST_Turntable_Top`) | 0 … 0,41 m; 01/03 und 02/04 stehen sich gegenüber |
| `ST_Turntable_Pinion` | y | −10 × Winkel des Drehtellers |
| `ST_Shutter_01` … `_07` | Scharnierkante, Nummer wie `ST_Window_…` | 0 = offen (Ruhe) … Vertragswert = zu; 01 hängt an 03 und klappt mit ihr. Nur in der Folge von `station_motion.shutters` bewegen |
| `ST_Switch_Lever` | x | 0 = oben, Kuppel offen (Ruhe) … +80° = unten, Kuppel zu |
| `ST_Clamp_01` … `_14` | x | 0 = gesperrt (steht vor dem Werkzeug), +90° = offen; −3° … 93° geprüft (Riegel, Ausschwingen) |
| `ST_BeamEmitter` | x | ±18° |
| `ST_PadRing_01` … `_03` | y (drehen) und +y (heben) | Hub 0 … 1,9 / 1,3 / 0,7 m, Drehung frei; ruhen bündig versenkt im Bodengraben, 01 ist der innerste |
| `ST_PadIris` | y | 0 = geschlossen, ±60° = offen (neun Lamellen) |
| `ST_Fan_01` … `_04` | y | frei; Lüfterräder hinter den Deckengittern |
| `ST_Door_<Cupola, Tools, Upgrades, Quarters>_L` / `_R` | Schieben in der Türebene zur Türmitte | 0 = offen (Ruhe, Blatt steht in der Wandkassette) … 0,95 m = zu, 4 mm Fuge (das Spiel drückt sie zu); reines Bild ohne Kollider |
| `ST_DoorLock_<Raum>_L` / `_R` | Türnormale, Kinder der Blätter, gegenläufig | 0 = frei (Ruhe) … 120° = verriegelt; nur Detailstufe 0 |
| `ST_DoorBolt_<Raum>_L` / `_R` | Schieben in Schließrichtung des eigenen Blatts | 0 = gezogen (Ruhe) … 0,11 m = über der Fuge; **nur bei geschlossenen Blättern vorschieben**; nur Detailstufe 0 |

`ST_Lamp_01` … `_14`, `ST_PadLamp` (Statuslicht am Bedienpfosten des Teleporters) und `ST_Level_01` … `_05` (Stufenleuchten vor dem
Drehteller, 1 links für den, der hereinkommt) sind eigene Teile mit `PH_glow_light` in Weiß (das Spiel färbt sie durch Multiplikation),
bewegen sich aber nicht. Ebenso `ST_DoorLamp_<Raum>` (Signalleuchten beidseits jeder Tür, weiß) und `ST_DeskScreen_<Pult>` (nur das
Leuchtende der Pultschirme: das Spiel dimmt es). Fest und ohne Bewegung sind `ST_Hull`, `ST_Truss`, `ST_Radiators` und die Räume
`ST_In_<Arrival, Cupola, Tools, Upgrades, Quarters>`.

Die Arme hängen als Kette Base → Shoulder → Elbow → Wrist → Head von der Decke. Die Bereiche gelten je Gelenk **aus der Ruhepose**, nicht
in jeder Kombination. Der Arm fährt nie frei: Die Spitze steht in der Ebene durch Grundgelenk und Tellerachse, gegeben durch Abstand von der
Achse, Höhe und Neigung (`station_motion.solve`). Geprüft sind (`AUDIT_GROUPS`): „bereit“ (`poses.arms_at_work`: 1,12 m neben der Achse, 1,45 m
hoch, 50° geneigt), der Weg dorthin mit Zeitversatz der Gelenke und mit jedem Werkzeug, neun Plätze am Teil, Revolver, Finger, Backen bei
drehendem Teller, Backe unter der Düse. Der Kopf wechselt das Werkzeug nur in Ruhe oder in „bereit“. Der Vertrag verlangt, dass in
„bereit“ beide Spitzen höchstens 1,2 m neben der Tellerachse und über dem Teller stehen und nach innen unten zeigen.

## Regeln

- Farben nur aus der Palette in `station_kit.py`; keine Bildtexturen. Was weiß ist, bleibt in Unity weiß; Material
  `Resources/FieldFinishStation.shader`: leichte Abnutzung, Tuschelinien. Mindestens etwa 60 % Weiß, dazu das dunkle Skelett `st_frame` (Spanten,
  Sockel, Tür- und Fensterrahmen, Hälse, Knoten des Gitterträgers), `st_band` nur als Kantenband und Modulring, `st_hazard` nur an Schwellen und
  Beweglichem, `st_petrol` für Wohnliches. Keine Zierschrauben (#638).
- **Ruhige Wände (#638):** wenige große, bündige Platten; an Wand und Decke nichts unter Faustgröße. Der Stift zeichnet Kleines gar
  nicht erst (`LEAST` in `station_kit.Pen`: Schrauben unter r 0,02 m, Griffe unter r 0,015 m, Schrift unter 0,10 m; `latch` und
  `panel(rivets=True)` zeichnen nichts). Stauraum ist eine glatte Front mit einer Griffmulde (`sta_innen.rack`, `_door`, `GRIP`), ein
  Pult hat einen Schirm und eine dunkle Bedienfläche. Kratzer und Scheuerspuren legt der Shader aufs Material
  (`Art/Shaders/FieldFinish.hlsl` `StationWear`, Regler „Kratzer“ und „Plattenfugen“), nie ein zusätzliches Teil. Jede Stufe im Modell
  bekommt im Spiel eine Tuschelinie: Wer etwas aufsetzt, setzt einen Strich.
- **Eine Haut je Teil (#642):** Beim Abschluss eines Teils werden alle Körper vereinigt. Gezeichnet werden darf mit überlappenden geschlossenen
  Körpern; bündig aneinander oder nur an einer Kante berührend ist schlecht (lieber 2 mm ineinander). Ein offener Körper (Drehkörper ohne
  Deckel, Blech ohne Rückseite) oder ein Rest, der nicht vereinigt werden konnte, ist ein Vertragsbruch und sperrt den Export.
  Verschiedene Teile enden voreinander; nur Gelenke, eingesetzte Lampen und Streben am Anschluss greifen ineinander.
- Jede Farbe der Palette nennt ihre Flächenklasse (zweiter UV-Satz, x = Klasse + 1). Die Klassen 13 Paneel, 14 Boden, 15 Stoff, 16 Solar,
  17 Folie, 18 Bildschirm, 19 Warnstreifen 20–22 Bildschirmbilder (Plan, Kurven, Anzeigen: `glow_plan`, `glow_curves`, `glow_dials`) und 23 Türblatt (`st_door`, `st_door_rim`) wählen in Unity die Lage der prozeduralen Flächentextur (`Art/StationTextures`, #502); das Kit selbst
  bleibt ohne Bilder und ohne zusätzliche Materialplätze.
- Der Teleporter ist Teil von `ST_In_Arrival`: Graben Radius 1,605–1,790 m, 9–10 cm tief, drei Ringe mit rund 10 mm Luft; vier Säulen bei
  (±2,22 / ±2,22) mit Kollider, Bedienpfosten neben der Kuppeltür. Die Ringe sind rotationssymmetrisch und werden nie skaliert.
- Auf dem Drehteller ist der Zylinder Radius 1,0 m von y 0,21 bis 1,80 leer, auch mit den Armen in Arbeitslage (Spannbacken ab
  Radius 1,033 m): Dort stellt das Spiel das gekaufte Ding aus.
- Prüfposen (`AUDIT_GROUPS`): Teleporter (Ringe in mehreren Höhen und Drehungen, Blende 30° / 37° / ±60°), Türen (10 / 50 / 96 / 100 % zu, dazu halb und ganz verriegelt),
  Lüfter, Klappen (sieben Zwischenstände der Folge und zu), Riegel (−3° / 93°), Drehteller mit Backen und Ritzel, Greifer, Revolver, dazu Flügel, Schüssel und Arme.
  Jedes bewegliche Teil prüft der Bau außerdem einzeln über seinen Vertragsbereich. Neue bewegliche Teile bekommen ihre Posen in `AUDIT_GROUPS`.
- Die gebackene Verdeckung schwächt `Station.lighten` ab (lange Flächen kaum, nie unter 0,72), sonst werden große Wände und LOD1 grau.
- Fenster sind echte Öffnungen, geschlossen nur durch Kollider. Luken und Luftschleuse sind Attrappen.
- Die Kuppel ist verglast: eine sechseckige Scheibe in der Mitte (Inkreis `DOME_IN` 0,80 m) und sechs geneigte Trapeze darum, zwischen
  Scheibe und Feldkante nur der Rahmen (`PANE_MID`, `PANE_RING`). Innen (`sta_kuppel.py`) und außen (`sta_huelle.py`) lesen dieselben
  Umrisse aus `panels()`; die Öffnung der Hülle ist um `HOLE` weiter als das Glas, damit Laibung und Außenrahmen nie in einer Ebene
  liegen. Die sieben Klappen (`shutters`) ruhen offen; ihre
  Scharniere sitzen auf dem Kragen um die Kuppel, geschlossen bilden sie einen flachen Deckel vor dem Glas.
- Der Vertrag prüft auch: freie Türen und Gänge, freie Pad-Fläche, Weg vom Pad in jeden Raum (Kapselradius 0,4 m), Kollider hinter jeder
  sichtbaren Wand auf Gehhöhe, höchstens 160 Boxen, Dreiecke 600.000 / 140.000 / 20.000 (ENTSCHEIDUNGEN #503).
- Der Kleiderspind (`wardrobe` in `sta_quartier.py`, zwei raumhohe Türen, eine davon ein Spiegel) ist fester Teil von `ST_In_Quarters`; das Schild „AUSSEHEN“ hängt der Code darüber.
- Die Spielautomaten (`cabinet` in `sta_quartier.py`: 01 Schrottball orange, 02 Frachtsortierer mint) sind fester Teil von `ST_In_Quarters`
  ohne Schrift; das Spiel ergänzt nur Kollider, Schild und Bedienung. Der Vertrag hält sie in 1,1 × 1,9 × 0,7 m um ihren Anker und verlangt
  dafür die Kollider `Arcade_01`, `_02` (1,1 × 1,6 × 0,7 m).
- LOD1 zeigt innen nur Verkleidung und große Möbel, LOD2 nur die Außenhülle.
- Schrift auf der Hülle und Kleinteile dürfen nicht genau auf den Fugen der Platten liegen, sonst meldet die Prüfung `graze` oder `near`.
