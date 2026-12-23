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
| alle übrigen (`Idle`, `JumpUp`, `Fall`, `Land`, `Cheer`, `Hold`, `Drill`, `Switch`, `Interact`, `Deliver`, `Swim`, `SwimTread`, `Ride`, `Wave`) | 0 | keine |

Phasenlage: `Stroll`, `Walk`, `Run`, `WalkBack` und die Seitschritte beginnen bei t = 0 mit dem Aufsatz des linken Fußes,
der rechte setzt bei t = 0,5 auf. In einem Mischbaum mit normierter Zeit laufen sie deshalb synchron.

## Körper

Neu gebaut am 23.12.2026 nach `Docs/Art/Referenzen/Referenz_Charaktere.png` (`char_specs.py` Maße und Teile, `char_kit.py`
Bauteile und Schattierung). Rig unverändert: 25 Knochen, gleiche Namen, Füße y = 0, Hüfte y = 0,80.

Gelenke von Orange in Metern (Unity-Raum, rechte Seite; x der übrigen Figuren mal `W`, Fuß zusätzlich `BOOT`):

| Kopf von | x | y | z |
| --- | --- | --- | --- |
| `UpperArm_R` | 0,232 | 1,310 | −0,008 |
| `LowerArm_R` | 0,300 | 1,105 | −0,018 |
| `Hand_R` | 0,358 | 0,912 | 0,012 |
| `UpperLeg_R` | 0,122 | 0,800 | 0 |
| `LowerLeg_R` | 0,150 | 0,500 | 0,018 |
| `Foot_R` | 0,178 | 0,170 | −0,022 |
| `Toe_R` (Ballen) | 0,192 | 0,050 | 0,125 |
| `Neck` / `Head` | 0 | 1,420 / 1,500 | −0,010 |

- **Die Beine stehen nach unten leicht auseinander** (Hüfte 0,122, Knöchel 0,178), Arme hängen etwa 17 Grad ab.
- **Abrollen (umgesetzt):** Stiefelschale, Sohle und Profilkerben benutzen dieselbe Gewichtsfunktion (`build_boot`,
  `weights`): vor dem Ballen `Toe_*` = 1, dahinter `Foot_*` = 1, Übergang 6 cm um den Kopf von `Toe_*`, darin drei
  Querschnitte (Ballen −3,5 / 0 / +3,5 cm) in Wand, Ober- und Unterseite. Ballengelenk 5 cm über der Sohle, tiefster
  Punkt der Sohle y = 0. Zwischen y 0,14 und 0,215 geht der Schaft weich von `Foot_*` in `LowerLeg_*` über;
  Stulpe und Schienbein hängen ganz an `LowerLeg_*`.
- **Knie bis 110 Grad, Ellbogen bis 110 Grad** ohne offene Stelle: dunkle Manschette über beide Knochen, darin eine Kugel;
  die farbigen Schalen sind starr. Knieschoner hängen an `LowerLeg_*`.
- Platz am Kopf: Ohrkapseln reichen bis x = ±0,32 (Yellow ±0,36, Funkkasten von Blue +0,38), der Helm bis y = 2,00
  (Yellow 2,01). `HelmetSocket` liegt bei y 1,96 bis 1,98.
  Arme über Kopfhöhe brauchen deshalb Abspreizung nach außen.
- **Tiefe des Rumpfs:** Der Brustkorb ist vorn und hinten tief, läuft nach vorn aber schmaler zu (`Torso.egg`, `EGG`; breite
  Figuren stärker), damit gebeugte Unterarme daran vorbeikommen. Wer `EGG` senkt oder Gürteltaschen und Gurtlaschen nach außen
  rückt, muss `--clipcheck` neu laufen lassen. Bekannt: Yellow, Clip `Interact`, rechter Unterarm streift den Schultergurt.
- Schattierung: Facetten flach, schmale Fasen weich (`shade_mesh`, eigene Ecknormalen). Kein Zusammenfallen von LOD0:
  Jede Stufe wird passend gebaut, `decimate` greift nur bei LOD1 und LOD2.
- Pixelgesicht: UV0 des Visiers wie bisher (u von der rechten Seite der Figur zur linken, v nach oben); das Anzeigefeld
  `faceRect` ist größer als früher und steht im Manifest. Die Gesichter in `FACES` sind aus der Referenz abgelesen und
  dienen nur der Vorschau; im Spiel gilt `Characters/FaceTemplates.cs`.

Prüfen ohne Export:

```
Blender --background --factory-startup --python build_characters.py -- Orange --no-export --no-anims --compare out
Blender … -- Orange --no-export --no-anims --bend out/beuge     (Hocke, Arme, Schritt, Zehenknick)
Blender … -- Orange --no-export --no-anims --parts               (Dreiecke je Knochen und Farbe)
```

## Bewegung

`char_gait.py` (Fußziele, Abrollen, Zweiknochen-Lösung) und `char_anims.py` (Clips). Beinlängen und Gelenke kommen beim Backen
aus der Armatur, die Sohlenform aus `Body_LOD0`: Nach Änderungen am Körper nur neu bauen, Zahlen nachzutragen gibt es nicht.

- **Laufclip ändern:** Funktion in `char_anims.py` (`stroll`, `walk`, `run`, `walk_back`, `strafe`). `pitch_stance` ist die
  Fußneigung über die Standphase (0 bis 1), `pitch_swing` und `lift` gelten für die Schwungphase, `bob` federt das Becken.
  Die Beckenhöhe wählt `Gait.fit` so hoch, wie beide Standbeine mit gebeugtem Knie reichen.
- **Charakter je Figur:** `STYLES`. Paare wie `walk=(14, 4)` sind Bilder je Zyklus und Bilder Standphase; die Bildzahl
  bleibt gerade, damit beide Aufsätze auf ganze Bilder fallen.
- **Stehende Clips:** `stand(B, pose, feet)` stellt die Füße, egal wo das Becken ist. Beinwinkel nie von Hand setzen.
- **Prüfung:** `… build_characters.py -- Orange Blue Yellow Green --no-export --clipcheck`. Grenzen je Bodenclip: Sohle
  höchstens 1 cm unter dem Boden; in den Laufclips Rutschen höchstens 2 cm je Standphase, Standfuß höchstens 1 cm über dem
  Boden. Gemessen wird auch zwischen den Bildern (kubisch, wie im Spiel). Verstöße und Durchdringungen in einem Clip enden mit
  Rückgabewert 1; die Ruhehaltung (`Rest`) wird nur gemeldet, das Spiel zeigt sie nie.
