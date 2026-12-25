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
| HoverBike | 38.500 / 13.400 / 3.050 |
| HoverHauler | 61.500 / 21.500 / 4.900 |
| Riesenbohrer | 73.400 / 25.600 / 5.870 |
| Schaufelradbagger | 105.000 / 36.700 / 8.400 |
| Schwebe-Sammler | 79.900 / 27.960 / 6.390 |
| Kristall-Krabbler | 108.500 / 36.750 / 8.400 |
| Leviathan | 115.000 / 40.000 / 9.200 |
| Transportdrohne | 27.500 / 9.600 / 2.200 |

## Federung

Jedes Fahrzeug mit Bodenkontakt hat eine Federung, die das Spiel aus dem echten Boden rechnet (`Vehicles/Suspension`, nur Anzeige).

- **Stationen:** `r.station(i, punkt, (ein, aus))` setzt den Anker `Federpunkt<i>` dorthin, wo Rad, Raupe oder Kissen in Ruhe
  den Boden trifft (Kissen: Mitte der Unterseite). Das Spiel misst dort den Boden und liefert das Signal `Travel<i>`:
  1 = ganz eingefedert (Boden drückt das Teil zum Körper), −1 = ganz ausgefedert, bezogen auf den größeren der beiden Wege.
  Höchstens zwölf Stationen (`Travel0` … `Travel11`), lückenlos ab 0.
- **Bewegung:** Das Teil, das federt, bekommt gewöhnliche Zeilen auf sein Signal, z. B. `("Slide", 0.08, "Travel0")` an einem
  Träger oder `("Turn", -7.5, "Travel3")` an einer Schwinge. `min`/`max` in `r.motion` decken den ganzen Federweg ab.
- **Federbeine:** `federbein(r, n, körperteil, bewegtes_teil, a, b, (ein, aus), bohrung, stil)` baut zwischen Gelenk `a` am
  Körperteil und Gelenk `b` am bewegten Teil drei Teile: `Federbein<n>_Zylinder` (am Körper), `Federbein<n>_Stange` (am bewegten
  Teil) und, je nach Stil, `Federbein<n>_Spirale`. Das Spiel richtet beide Hälften jedes Bild aufeinander aus und staucht die
  Spirale zwischen ihren Sitzen (`Vehicles/StrutPairs`); Zeilen brauchen diese Teile nicht. Stile: `feder` (Stahlfeder über
  Dämpfer), `hydraulik` (Zylinder ohne Feder), `balg` (Faltenbalg, Alien), `kristall` (Kristallkolben, Alien). Eigene Formen:
  `r.strut(…)` legt nur die drei Teile an, gezeichnet wird von Hand (Zylinder von `a` zu `b`, Stange von `b` zu `a`).
- `(ein, aus)` am Federbein ist der Weg, um den sich die **Gelenke** nähern und entfernen, nicht der Weg des Rades.
- An Federbein-Teilen hängt nichts. Posen, Bilder und die Netzprüfung richten die Federbeine wie das Spiel aus (`Vehicle.aim`).
- `SUSPENSION` im Modul nennt die Zahlen des gefederten Körpers fürs Manifest: `frequency` (Hz), `damping` (1 = aperiodisch),
  `heave` (m), `pitch` und `roll` (Grad, größter Ausschlag), `dive` (Grad bei voller Bremsung), `lean` (Grad in der Kurve).
  Das ist der Vorschlag des Modells. **Im Spiel gelten die Zahlen in `SuspensionSpec.Of` (`Vehicles/Suspension.cs`)**, die an der
  Fahrmessung eingestellt sind (QA-033); nur die Federwege dort müssen die des Modells sein. `manifest_to_cs.py` druckt beide
  als Kommentarzeile.
- Alle Zeilen auf `Travel<i>`, die zusammen ein Bild ergeben (Rad, Schwinge, Kettenstück), tragen dieselbe `ease`; sonst trennen
  sich Rad und Kette. Lenkung steht als letzte Zeile eines Teils, das auch wippt (spätere Zeilen drehen außen).
- Stationen dürfen an einem anderen Teil als `Rumpf` hängen, wenn `Rumpf` sich dreht (Bagger: `Unterwagen`).
- Die Montage (`AssemblyView`) richtet die Federbeine im Probelauf wie das gelieferte Fahrzeug aus.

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
