# Gebäude-Kit: Kurzanleitung

Rastergebäude g01–g19 (auch Wasser und Logistik) und Strahlgeräte s01–s05. Drei Detailstufen in einem FBX, geprüft vor jedem Export.
Die Prüfklassen und das Format der Ausnahmen stehen in `../common/README.md`.

## Befehle

```sh
KIT=Tools/Blender/gebaeude/build_gebaeude.py
BL=/Applications/Blender.app/Contents/MacOS/Blender

# Entwurf: Bilder und Prüfung, kein Export
$BL --background --factory-startup --python $KIT -- g01_werkstatt --no-export --no-bake --render <ordner> --audit <ordner> [--audit-shots]
# Bau mit Vertrags- und Netzprüfung in einen Ordner (nicht ins Projekt)
$BL --background --factory-startup --python $KIT -- g01_werkstatt --out <ordner>
# Installieren: kopiert nur, baut nichts, braucht kein Blender
python3 $KIT -- g01_werkstatt --out <ordner> --install
```

| Option | Wirkung |
| --- | --- |
| `--out DIR` | `DIR/<Name>.fbx`, `DIR/blend/<Name>.blend`, `DIR/manifest/<Name>.json`; Pflicht außer bei `--no-export` |
| `--install` | kopiert den geprüften Stand: FBX an den Ort aus dem Manifest (die `.meta` bleibt), `.blend` ins Kit, Manifest siehe unten. Lehnt ab, wenn Vertrag oder Prüfung nicht sauber waren oder das FBX nicht mehr das geprüfte ist |
| `--audit DIR` | Bericht `<Name>_audit.txt` und `.json` (Vorgabe `OUT/audit`); `--audit-shots` rendert die größten Befunde |
| `--render DIR` | Bilder aus `VIEWS`; `--size 1280x720`, `--views a,b`, `--lods`, `--parts` |
| `--no-bake` | ohne Verdeckung, schneller; nur mit `--no-export` |
| `--force` | Export trotz Befunden, nicht installierbar |

**Offene Befunde oder ein verletzter Vertrag verhindern den Export** (Rückgabewert 1). Auf dem Mac rendert das Kit mit Cycles
(`PH_RENDER_ENGINE`, `PH_RENDER_SAMPLES` übersteuern). `gebaeude/out` steht **nicht** in `.gitignore`: Bauordner nicht einchecken.

## Wohin die Manifeste gehen

| Module | Ordner |
| --- | --- |
| g07–g11 (Wasser) | `Tools/Blender/pumpen/manifest` |
| g12–g15 (Logistik) | `Tools/Blender/logistics/manifest` |
| alle anderen | `Tools/Blender/gebaeude/manifest` |

Unity-Import und Tests lesen genau dort; eine gleichnamige Kopie in einem der anderen Ordner entfernt `--install`.

## Nach dem Installieren

`python3 Tools/Blender/fahrzeuge/manifest_to_cs.py <manifest> --rig B` erzeugt die Bewegungszeilen für `Buildings/BuildingMotions.cs`
bzw. `Logistics/BeamDeviceMotions.cs`. Teile, die `PumpRig` oder `LogisticsRig` bewegen, lässt es aus.

## Modulvertrag

| Attribut | Bedeutung |
| --- | --- |
| `NAME`, `DESCRIPTION`, `SIZE` | FBX-Name, Text, größte Ausdehnung in m |
| `FOOTPRINT`, `HEIGHT` | Grundfläche (x, z) und Höhe, mit der die Regeln rechnen (`BuildingModels.BodyHeight`) |
| `LEVELS`, `PARTS` | Zahl der Stufenmarken `Stufe1..n`, Teile, die das Spiel sucht |
| `CLEAR` | Räume, die in Ruhelage frei bleiben (Bucht, Tür, Gehweg) |
| `UNCOVERED_OK` | Teile, die auf Gehhöhe ohne Kollider stehen dürfen |
| `VIEWS`, `WORK`, `WORK_VIEWS` | Prüfbilder, Signalwerte und Ansichten für ein Arbeitsbild |
| `build(r)` | Teile, bewegte Teile (`moving`), Anker, Kollider; läuft einmal je Stufe |
| `BUDGET` | Dreiecke LOD0, LOD1, LOD2; dazu LOD1 ≤ 35 % und LOD2 ≤ 8 % von LOD0. Strahlgeräte (`DEVICE = True`): (mindestens, höchstens) für LOD0, `LEVEL_BUDGET` für alle Stufen |
| `FURNITURE = True` | optional: Möbel (ab g20). Keine `Statuslampe`, kein Pult, kein Anschluss, keine Stufen, keine Mindesthöhe; dafür bleibt jeder Punkt 5 cm innerhalb der `FOOTPRINT` (`furniture_rules`) |
| `SHADE` | optional: Funktion `(parts, reach)` nach dem Verdeckungs-Bake; `g20_formen.lift_buried` hellt Punkte auf, die im Nachbarn stecken |
| `AUDIT_ALLOW`, `AUDIT_GROUPS` | optional: Ausnahmen mit Grund, gemeinsam bewegte Teile |
| `BAKE_APART` | optional: Teile, die ihren Ruheplatz verlassen (Puck, Ball, Stangen); einzeln verdeckt, ihr Schatten bleibt nicht im Modell |
| `AUDIT_MOVES` | optional: Teile, die `PumpRig`/`LogisticsRig` bewegen, mit Achse und Bereich, damit die Prüfung sie mitbewegt |

## Regeln

- Unity-Raum im Skript: x rechts, y oben, z Bedienseite, Ursprung in der Mitte der Grundfläche am Fuß.
- Grundfläche, Höhengrenze, Anschlüsse, `Statuslampe`, `Stufe1..3`, `COL_Box_*` und die vom Code gelesenen Namen bleiben.
- Werkstatt (g01): Kran, Abtastring, Teilelift, Drehteller und Schweißarme folgen dem Rig-Vertrag in `Buildings/WorkshopLayout.cs`.
  Wege und Achsen nur auf beiden Seiten zugleich ändern.
- Spieltische (g28 Airhockey, g29 Tischkicker, Formen in `g28_formen.py`): Der Spielcode bewegt `Puck`, `Schlaeger_A/B`, `Ball` und
  `Stange_A1..4`/`Stange_B1..4` selbst (keine Bewegungszeile, nur `AUDIT_MOVES`). Diese Namen, ihre Ruhelagen und die Anker `Feld`,
  `Seite_A/B` und `Anzeige` sind Vertrag. `r.anchor(…, yaw=180)` dreht einen Anker um y; der Winkel steht im Manifest.
- Fenster sind echte Öffnungen, der Spielshader kennt kein durchsichtiges Glas.
- Möbel g20–g27 (Bank, Sessel, Tisch, Farn, Baum, Leuchtblumen, Lampe, Trampolin): `FURNITURE = True`, eine Zelle von 2 × 2 m, Formen in
  `g20_formen.py`. Anker `Sitz1..n` (+z = Blickrichtung), `Licht` an der Lampe; `Sprungtuch` bewegt der Spielcode entlang y. Polster, Holz und Laub
  tragen Klassen, die der abgenutzte Metallshader nicht umfärbt.
- Drohnenstationen (g14 Sender, g15 Empfänger, gemeinsam `g14_station.py`, #639): offener Hof ohne Gehäuse, jedes Teil hat eine Aufgabe.
  Vertrag mit `Buildings/CourierViews`, `CourierDock` und `LogisticsRig`: Anker `Start` in der Deckmitte (Drohne blickt nach +z),
  `Landeklammer0..3` legen sich um `rig.clamp` Grad über die Fußteller, `Ladearm` dreht um sein +y um `rig.arm` Grad, bis der Anker
  `Kupplung` (Kind des Arms) 0,42 m links und 0,65 m über `Start` an der Kiste steht; `Strom` (Kind des Arms, Ursprung an der Kupplung)
  zeigt das Spiel nur, solange Material läuft. Sender: Anker `Warte1`, `Warte2` auf den Wartepodesten, die zugleich `Stufe2` und
  `Stufe3` sind. Empfänger: `Trommel` und `Auslassschieber` vor `Port_Out`, die Stufen sind Siloringe. Freiräume gegen die echte
  Drohne prüft `check.py` des jeweiligen Entwurfs (Arm im ganzen Schwenk, Klammern, Steigflug). Keine Zierteile ergänzen.
