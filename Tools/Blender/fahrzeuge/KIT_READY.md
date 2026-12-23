# Fahrzeug-Kit: Kurzanleitung

Fahrzeuge f01–f07 und die Transportdrohne f08. Drei Detailstufen in einem FBX, geprüft vor jedem Export. Die Prüfklassen und das Format
der Ausnahmen stehen in `../common/README.md`.

## Befehle

```sh
KIT=Tools/Blender/fahrzeuge/build_fahrzeug.py
BL=/Applications/Blender.app/Contents/MacOS/Blender

# Entwurf: Bilder und Prüfung, kein Export
$BL --background --factory-startup --python $KIT -- f08_towdrone --no-export --no-bake --render <ordner> --audit <ordner> [--audit-shots]
# Bau mit Vertrags- und Netzprüfung in einen Ordner
$BL --background --factory-startup --python $KIT -- f08_towdrone --out Tools/Blender/fahrzeuge/out/TowDrone
# Bau und Installation in einem Lauf (nur bei sauberem Export)
$BL --background --factory-startup --python $KIT -- f08_towdrone --out Tools/Blender/fahrzeuge/out/TowDrone --install
```

| Option | Wirkung |
| --- | --- |
| `--out DIR` | `DIR/<Name>.fbx`, `DIR/blend/<Name>.blend`, `DIR/manifest/<Name>.json`; Pflicht außer bei `--no-export` |
| `--install` | kopiert nach dem Export FBX nach `Assets/_Game/Art/Models/<CATEGORY>/` (die `.meta` bleibt), Manifest und `.blend` ins Kit |
| `--audit DIR` | Bericht `<Name>_audit.txt` und `.json` (Vorgabe `OUT/audit`); `--audit-shots` rendert die größten Befunde |
| `--render DIR` | Bilder aus `SHOTS`, `--only tag,tag` wählt aus |
| `--no-bake` | ohne Verdeckung, schneller; nur mit `--no-export` |
| `--no-cull` | behält verdeckte Flächen (zum Vergleich der Dreieckszahlen) |
| `--force` | Export trotz Befunden, nicht installierbar |

**Offene Befunde oder ein verletzter Vertrag verhindern den Export** (Rückgabewert 1). Auf dem Mac rendert das Kit mit Cycles
(`PH_RENDER_ENGINE`, `PH_RENDER_SAMPLES` übersteuern). `out/` steht in `.gitignore`.

## Nach dem Installieren

1. Bewegungszeilen: `python3 Tools/Blender/fahrzeuge/manifest_to_cs.py <manifest> --rig R` (Drohne `--rig D`), Ergebnis nach
   `Vehicles/VehicleMotions.cs` bzw. `Drones/DroneRig.cs`.
2. In Unity **Planet Harvest → Fahrzeug-Bilder backen**.

## Modulvertrag

| Attribut | Bedeutung |
| --- | --- |
| `NAME`, `CATEGORY`, `DESCRIPTION`, `SIZE` | FBX-Name, Ordner unter `Art/Models`, Text, größte Ausdehnung in m |
| `OLD_SIZE` | Maße des Vorgängers, ±10 %; `None` für ein neues Fahrzeug |
| `PARTS`, `ANCHORS` | Teile und Punkte, die das Spiel braucht |
| `build(r)` | Teile, Bewegungen (`r.motion`), Anker; läuft einmal je Stufe |
| `POSES`, `SHOTS`, `CLEAR` | Posen, Bilder, Paare, die sich in einer Pose nicht berühren dürfen |
| `BUDGET` | Dreiecke LOD0, LOD1, LOD2; dazu LOD1 ≤ 35 % und LOD2 ≤ 8 % von LOD0 |
| `RIG` | optional: Zahlen fürs Spiel, landen im Manifest |
| `AUDIT_ALLOW`, `AUDIT_GROUPS`, `RIDER_CLEAR` | optional: Ausnahmen mit Grund, gemeinsam bewegte Teile, Platz der Figur |

Budgets der heutigen Module (Richtwert für neue Fassungen: LOD0 bis rund 125 % des Vorgängers, vom Kit nicht geprüft):

| Fahrzeug | LOD0 / LOD1 / LOD2 |
| --- | --- |
| HoverBike | 36.000 / 12.600 / 2.880 |
| HoverHauler | 58.000 / 20.300 / 4.640 |
| Riesenbohrer | 68.000 / 23.800 / 5.440 |
| Schaufelradbagger | 105.000 / 36.700 / 8.400 |
| Schwebe-Sammler | 74.000 / 25.900 / 5.920 |
| Kristall-Krabbler | 105.000 / 36.750 / 8.400 |
| Leviathan | 115.000 / 40.000 / 9.200 |
| Transportdrohne | 27.500 / 9.600 / 2.200 |

## Regeln

- Unity-Raum im Skript: x rechts, y oben, z Fahrtrichtung, Boden y = 0 (Drohne: Ursprung in der Rumpfmitte).
- Jedes bewegte Teil ist ein eigenes Objekt, Ursprung am Gelenk, Ruhelage ohne Drehung.
- Teile, deren Name mit `Schweber`, `Schwebekissen` oder `Ring` beginnt, dreht das Spiel um die eigene Hochachse. `Bein` ist für
  Laufbeine reserviert (`WalkerLegs`).
- Raupenketten: gerader Lauf `Scroll`, Umlenkung `ScrollTurn`, Räder `Roll`, Signal `WayL` oder `WayR`.
- Teile einer Ausbaustufe mit `r.part(…, stage=n)`; das Spiel und die Montage verbergen sie, bis die Stufe gekauft ist.
- Alien-Fahrzeuge (f05–f07) sind freie Entwürfe mit einer Akzentfarbe, siehe `Docs/Art/ART_BIBLE.md`.

## Typische Fehler

- Befund `motion`: Luft schaffen oder den Bereich in `r.motion` kleiner wählen; `AUDIT_ALLOW` nur für gewollte Berührung.
- `AUDIT_ALLOW` ohne Grund oder für das ganze Modell ist selbst ein Befund.
