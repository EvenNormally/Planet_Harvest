# Charakter-Kit: Kurzanleitung

## Manifest

`manifest/CH_Player_<Name>.json`, geschrieben von `build_characters.py`. Alle bisherigen Schlüssel bleiben
(`name`, `fbx`, `blend`, `triangles`, `faceRect`, `fps`, `clips`). Neu sind je Clip-Eintrag `speed` und `stride`:

```json
"clips": [
  { "name": "Idle", "frames": 240, "loop": true, "speed": 0.0, "stride": 0.0 },
  { "name": "Walk", "frames": 14, "loop": true, "speed": 4.0, "stride": 2.3333 }
]
```

| Schlüssel | Typ | Bedeutung |
| --- | --- | --- |
| `name` | string | Aktionsname, unverändert der Clipname in Unity |
| `frames` | int | Länge in Bildern bei `fps` (24); Dauer = `frames / fps` |
| `loop` | bool | Schleife |
| `speed` | float, m/s | Bodentempo, bei dem der Standfuß nicht rutscht; immer positiv (Betrag), `0` ohne Fortbewegung |
| `stride` | float, m | Weg je Zyklus (zwei Schritte) = `speed * frames / fps`; `0` ohne Fortbewegung |

Abwärtsverträglich: Beide Schlüssel stehen am Ende des Eintrags. Fehlen sie (altes Manifest), liest `JsonUtility` 0;
dann gelten für die Laufclips die Solltempi der Tabelle unten. `frames` ist je Figur verschieden, `speed` nicht.
Abspieltempo in Unity: `animator.speed = echtes Tempo / speed` (Maßstab der Figur 1).

| Clip | `speed` | Richtung in Unity |
| --- | --- | --- |
| `Stroll` (neu) | 1,5 | vorwärts (+Z) |
| `Walk` | 4,0 | vorwärts (+Z) |
| `Run` | 7,0 | vorwärts (+Z) |
| `WalkBack` | 3,0 | rückwärts (−Z) |
| `StrafeLeft` | 3,5 | links (−X) |
| `StrafeRight` | 3,5 | rechts (+X) |
| `Climb` | 2,0 | am Fels hinauf (+Y), nicht über den Boden |
| `ClimbHang` | 1,5 | unter der Decke Kopf voran (−Z) |
| alle übrigen (`Idle`, `JumpUp`, `Fall`, `Land`, `Cheer`, `Hold`, `Drill`, `Switch`, `Interact`, `Deliver`, `Swim`, `SwimTread`, `Ride`, `Wave`, `Dance`, `SitGround`, `SitSeat`, `Clap`, `Point`, `Shrug`, `HighFive`) | 0 | keine |

Phasenlage: `Stroll`, `Walk`, `Run`, `WalkBack` und die Seitschritte beginnen bei t = 0 mit dem Aufsatz des linken Fußes,
der rechte setzt bei t = 0,5 auf. In einem Mischbaum mit normierter Zeit laufen sie deshalb synchron.

### Emotes und Sitzen

| Clip | Bilder | Ebene | Inhalt und wichtige Bilder (24 je Sekunde) |
| --- | --- | --- | --- |
| `Dance` | 48, Schleife | ganzer Körper | vier Schläge zu 12 Bildern (120 je Minute); das Gewicht wechselt je Schlag den Fuß, der Ballen bleibt stehen |
| `SitGround` | 96, Schleife | ganzer Körper | sitzt am Boden, Beine nach vorn, Hände seitlich aufgestützt |
| `SitSeat` | 96, Schleife | ganzer Körper | sitzt auf 0,45 m, Wurzel am Boden unter dem Sitz, Hände auf den Oberschenkeln |
| `Clap` | 40, einmalig | Oberkörper | vier Schläge bei Bild 10, 16, 22 und 28 (`CLAP_HITS`) |
| `Point` | 32, einmalig | Oberkörper | rechter Arm nach vorn, gestreckt von Bild 8 bis 22 |
| `Shrug` | 32, einmalig | Oberkörper | Schultern oben von Bild 8 bis 20 |
| `HighFive` | 40, einmalig | Oberkörper | rechte Hand oben von Bild 8 bis 32, Schlag nach vorn bei Bild 20 |

- Die Gesten beginnen und enden in der Ruhehaltung von `Wave` und bewegen nur, was auf der Oberkörper-Ebene ankommt
  (Brust, Kopf, Arme); Becken, Bauch und Beine stehen still.
- **Bank für `SitSeat`:** Die Unterschenkel sind kurz (Kniegelenk 0,50 m über dem Boden), deshalb fallen die Oberschenkel nach
  vorn ab. Das Becken sitzt 8 cm vor der Wurzel, das Gesäß liegt bei 0 bis 5 cm vor ihr auf; davor sinken die Oberschenkel
  bis zu 8 cm in die Fläche ein (von außen nicht zu sehen). Vorderkante der Sitzfläche deshalb höchstens 15 cm vor der Wurzel (Waden
  beginnen bei 18 bis 20 cm, bei Yellow schon bei 14 cm), Lehne mindestens 40 cm dahinter (Rucksack, Yellow 39 cm). Breite je Platz 0,8 bis 0,95 m,
  Yellow 1,2 m; Scheitel auf 1,71 m, Yellow 1,84 m.
- `HighFive`: Der Arm ist kurz; die Fingerspitzen kommen auf 1,95 bis 2,08 m, also etwa auf Helmhöhe, neben dem Helm. Bei Bild 20 liegt die Hand
  0,40 m rechts und 0,31 m vor der Wurzel (Yellow 0,49 / 0,35). Rechte Hände zweier Figuren treffen sich also, wenn beide sich mit
  0,8 m Abstand und 0,8 m seitlichem Versatz (der andere steht rechts) gegenüberstehen.

### Klettern

| Clip | Bilder | Inhalt |
| --- | --- | --- |
| `Climb` | 16, Schleife | Wand 0,375 m vor der Wurzel (`CLIMB_WALL`); rechte Hand und linker Fuß halten Bild 0 bis 5, die anderen ab Bild 8 |
| `ClimbHang` | 20, Schleife | dieselbe Bewegung um 90° gekippt, Felsdecke 2,2 m über den Sohlen (`HANG_CEILING`) |

- Beide Maße stehen auch in `Characters/RockHold.cs`, die Tempi in `Player/WallClimb.cs`; nur gemeinsam ändern.
- `clipcheck.rock`: höchstens 2 cm im Fels, haltende Hand oder Sohle höchstens 3 cm davon weg und höchstens 2 cm Rutschen.
- Schnell an einem Clip arbeiten: `--no-export --clipcheck --only Climb,ClimbHang`. Vor dem Export immer die volle Prüfung.

## Körper

Seit 29.12.2026 (#574) kommen die Formen aus `../figur_neu` (`wesen.py` Maße, `panzer.py` Platten); `spiel.py` dort macht daraus das
Spielmodell: verdeckte Flächen weg, 19 900 / 5 950 / 2 990 Dreiecke, eine UV-Karte, gebackene Farbe (2048²) und Relief (1024²) in
`Assets/_Game/Art/Textures/Characters`. Füße y = 0, Hüfte y = 0,80, Knochennamen wie bisher.

- **Neue Knochen:** `Knee_*` (unter `UpperLeg_*`), `Fingers_*` und `Thumb_*` (unter `Hand_*`). Clips setzen sie nie selbst: `apply_pose` dreht
  die Kniescheibe halb so weit wie das Knie und liest den Griff aus `Grip_L|R` (0 offen, 1 Faust).
- Jede Platte hängt an genau einem Knochen und verformt sich nie. Nur der dunkle Innenanzug (Flächenattribut `inner`) biegt sich;
  `clipcheck` überspringt ihn.
- Pixelgesicht: UV0 des Visiers liegt genau auf der Anzeige, `faceRect` ist bei allen (0, 0, 1, 1).
- `char_specs.py` beschreibt die alten Figuren und dient nur noch `common/rider.py` (Platzprüfung der Fahrzeuge; die neue gelbe Figur ist
  gleich breit bis auf 1,5 %).

Schnell an Clips arbeiten: `build_characters.py -- Orange --quick --no-export --clipcheck --only Climb`. Danach in Unity
**Planet Harvest → Charaktere → Assets erzeugen**.

## Bewegung

`char_gait.py` (Fußziele, Abrollen, Zweiknochen-Lösung) und `char_anims.py` (Clips). Beinlängen und Gelenke kommen beim Backen
aus der Armatur, die Sohlenform aus `Body_LOD0`: Nach Änderungen am Körper nur neu bauen, Zahlen nachzutragen gibt es nicht.

- **Laufclip ändern:** Funktion in `char_anims.py` (`stroll`, `walk`, `run`, `walk_back`, `strafe`). `pitch_stance` ist die
  Fußneigung über die Standphase (0 bis 1), `pitch_swing` und `lift` gelten für die Schwungphase, `bob` federt das Becken.
  Die Beckenhöhe wählt `Gait.fit` so hoch, wie beide Standbeine mit gebeugtem Knie reichen.
- **Charakter je Figur:** `STYLES`. Paare wie `walk=(14, 4)` sind Bilder je Zyklus und Bilder Standphase; die Bildzahl
  bleibt gerade, damit beide Aufsätze auf ganze Bilder fallen.
- **Stehende Clips:** `stand(B, pose, feet)` stellt die Füße, egal wo das Becken ist. Beinwinkel nie von Hand setzen.
- **Hände mit Ziel:** `Skeleton.solve_arm` beugt den Arm zu einem Punkt (Klatschen, Hände auf den Beinen, High-Five) und dreht
  die Handfläche. Ziele an Schultergelenk, `W`, `L` und `glove(P)` messen, damit alle vier Figuren sie treffen.
- **Sitzen:** `Body.sit` senkt das Becken, bis die Unterseite hinter den Hüftgelenken auf der Höhe aus `SEATS` liegt.
- **Prüfung:** `… build_characters.py -- Orange Blue Yellow Green --no-export --clipcheck`. Grenzen je Bodenclip: Sohle
  höchstens 1 cm unter dem Boden; in den Laufclips Rutschen höchstens 2 cm je Standphase, Standfuß höchstens 1 cm über dem
  Boden. Sitzclips (`SEATS`) prüft zusätzlich `clipcheck.seat`: Gesäß höchstens 1 cm neben der Sitzhöhe, Rumpf, Rucksack und
  Arme nicht darunter, beide Sohlen am Boden, nichts tiefer als 1 cm darunter. Gemessen wird auch zwischen den Bildern (kubisch, wie im Spiel). Verstöße und Durchdringungen in einem Clip enden mit
  Rückgabewert 1; die Ruhehaltung (`Rest`) wird nur gemeldet, das Spiel zeigt sie nie.
