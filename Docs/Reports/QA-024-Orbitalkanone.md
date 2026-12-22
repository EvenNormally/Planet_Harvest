# QA-024 · Kosten der Orbitalkanone und Sichtprüfung im Spiel

Branch `feature/orbitalkanone`, 22.12.2026. Entscheidungen `ENTSCHEIDUNGEN.md` #362–#377.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Mac mini, Apple M4, 16 GB). Die Bildratengrenze hat der Test nicht
  eigens gesetzt.
- PlayMode-Test `CannonModelPlayTests.TheCannonCostIsMeasured`: Erd-Szene, neuer Spielstand (Landevertrag, Rohr mit vier
  von acht Segmenten), Solo. Der Spieler steht still auf dem Deck, 15 m von der Rohrachse, Blick waagerecht auf Verschluss,
  Laderarm und Ladebucht.
- Gemessen über `ProfilerRecorder`: „Main Thread“ (Zeit je Bild) und „GC Allocated In Frame“ (verwaltete Allokation je Bild).
  Angegeben sind Median und 95. Perzentil.
- „Modell aus“ schaltet alle Renderer des Kanonenmodells ab (`forceRenderingOff`); Regeln, Rig, Kollision und alle anderen
  Systeme laufen weiter.
- „Lader arbeitet“: Die Erdkapsel ist voll, der Arm trägt sie zur Mündung (Messung liegt innerhalb einer Fahrt).
  „Schuss“: ab dem Auslösen, mit Mündungsblitz, Rauch, Leuchtspur, Rückstoß und Erschütterung der Kamera.
- Je Zustand 240 Bilder. Drei Läufe am selben Tag, jeder Lauf ist eine einzelne Messung.
- Modell: `OrbitalCannon_v1`, LOD0 263.681 Dreiecke, LOD1 137.366, LOD2 63.208.

## Ergebnisse

Zeit des Hauptthreads in Millisekunden je Bild, Median (P95):

| Zustand | Lauf 1 | Lauf 2 | Lauf 3 |
| --- | --- | --- | --- |
| Modell aus | 6,09 (6,85) | 6,12 (6,70) | 6,14 (6,58) |
| Kanone in Ruhe | 7,60 (12,06) | 7,77 (9,92) | 7,59 (10,98) |
| Lader arbeitet | 7,28 (12,20) | 7,48 (11,99) | 7,62 (10,68) |
| Schuss | 7,11 (9,92) | 7,01 (9,86) | 7,08 (9,82) |

Verwaltete Allokation in Byte je Bild, Median (P95):

| Zustand | Lauf 1 | Lauf 2 | Lauf 3 |
| --- | --- | --- | --- |
| Modell aus | 9959 (10604) | 9959 (10547) | 9959 (10402) |
| Kanone in Ruhe | 9959 (10454) | 9959 (10725) | 9959 (10539) |
| Lader arbeitet | 9959 (10538) | 9959 (10538) | 9959 (10402) |
| Schuss | 9959 (10451) | 9959 (10539) | 9959 (10798) |

## Einordnung

- **Das sichtbare Modell kostet im Median 1,5 bis 1,7 ms** Hauptthread gegenüber „Modell aus“ (Blick aus der Nähe, LOD0).
- **Laderarm und Schuss kosten im Median nichts Messbares zusätzlich** (die Werte liegen bei oder unter „in Ruhe“; die
  Unterschiede zwischen den Zeilen sind kleiner als die Streuung zwischen den Läufen).
- **Keine zusätzliche Allokation je Bild:** Der Median ist in allen vier Zuständen gleich (9959 Byte; derselbe Sockel wie in
  QA-023 mit abgeschaltetem HUD, er stammt aus Editor, Test und übrigen Systemen). Der Test schlägt fehl, wenn der
  arbeitende Lader oder der Schuss mehr als 64 Byte je Bild über „in Ruhe“ liegen.
- **Dreiecksbudget:** LOD0 liegt mit 263.681 Dreiecken rund 5 % über dem Planwert von 250.000 (alter Turm: 215.000).

## Sichtprüfung

Bilder aus denselben PlayMode-Tests (`CannonModelPlayTests`, freie Kamera, 1280×720) in `Docs/Reports/QA-024/`:

| Bild | Zeigt |
| --- | --- |
| `kanone_gesamt.jpg` | Kanone mit vier Rohrsegmenten auf dem Planeten |
| `kanone_verschluss.jpg` | Verschluss mit Kammerlampen und Anzeige, Stützböcke, Laderarm |
| `kanone_bucht.jpg` | Ladebucht mit den zwei Kapseln des Landevertrags, Arm in Ruhe |
| `kanone_kapsel_halb.jpg` | Erdkapsel halb gefüllt (10 von 20 m³), Inhalt in Materialfarbe |
| `kanone_arm_greift.jpg` | Klaue schließt um den Hals der vollen Kapsel |
| `kanone_arm_oben.jpg` | Schlitten oben an der Schiene, Kapsel am Arm |
| `kanone_arm_muendung.jpg` | Arm hält die Kapsel über die Mündung |
| `kanone_schuss.jpg` | Mündungsblitz unmittelbar nach dem Auslösen |

Befund und Korrektur aus der Sichtprüfung: Die volle Erdkapsel war im ersten Bild blassgrau statt erdbraun. Ursache waren
der eingebackene Schatten des Inhalts und das leuchtende Feldglas; behoben mit #377 (Modell neu exportiert, gleiche
Dreieckszahlen).

Die Schilder der Kapseln erscheinen in den Bildern der freien Kamera gespiegelt, weil sie sich zur Spielerkamera drehen,
die für das Bild versetzt wird; aus Spielersicht (`kanone_verschluss.jpg`) sind sie lesbar.

## Grenzen der Messung

- **Kein Vorher-Wert.** Der alte Turm (`SpaceElevator_v4`) wurde vor dem Umbau nicht mit demselben Test gemessen.
- Editor im Play Mode, kein Build, kein Windows-Rechner, **keine GPU-Zeiten**. Die Hauptthread-Zeit zeigt Culling,
  Draw-Call-Aufbau und Skripte, nicht die Füllrate oder die Dreieckslast auf der Grafikkarte. Die Messung im Windows-Player
  (`-ph-benchmark`, wie QA-004) steht aus.
- Ein Blickpunkt (Deck, nah). Nicht gemessen: volles Rohr mit acht Segmenten, Blick aus der Ferne (LOD1/LOD2), vier
  Spieler, Kanone zusammen mit einem großen Logistiknetz.
- Nicht im Spiel angesehen: Schussbild mit Rauchring und Leuchtspur in der späteren Phase, Rückstoß in Bewegung,
  Feuerhebel am Pult in der Nahaufnahme, Kapseln der größten Stufen (Maßstab 1,75).
