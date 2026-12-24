# QA-031 · Fahrzeuge fahren ruhig

Branch `feature/fahrzeuge-dock-konstruktion-icons`, 24.12.2026. Entscheidungen `ENTSCHEIDUNGEN.md` #471–#473.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Apple M4). Der Test läuft mit festem Bildtakt (`Time.captureFramerate = 60`), damit
  die Zahlen nicht von der Bildrate des Laufs abhängen. **Je Zustand ein Lauf.**
- `VehicleSmoothnessPlayTests.Smo01_TheRideIsSmooth`: Jedes Fahrzeug steigt am Landeplatz auf, dreht von der Kanone weg und fährt
  6 s geradeaus und 4 s in einer Kurve (Raupen mit W + D, Hover-Fahrzeuge und Krabbler mit der Maus). Je Bild werden die Lage der
  Kamera und die des Fahrzeugkörpers aufgezeichnet.
- „Vorher“ ist der Stand von `main` (7bd718c) mit dem neuen Messtest, „nachher“ der Arbeitsstand.

## Kennzahlen

Aus den Lagen je Bild wird die zweite Differenz gebildet, also die Beschleunigung, die das Auge sieht.

- **Auf/ab:** Beschleunigung entlang „oben“ (zum Planetenzentrum hin und weg), quadratisches Mittel / größter Wert in m/s².
- **Drehen:** Änderung der Drehrate der Blickrichtung, quadratisches Mittel / größter Wert in °/s².
- **Wechsel:** wie oft die Bewegung entlang „oben“ je Sekunde die Richtung wechselt. Ein ruhiges Fahrzeug liegt unter 5, ein
  zitterndes bei der halben Bildrate.

## Ergebnis (Kamera)

| Fahrzeug | Strecke | Stand | Auf/ab | Drehen | Wechsel |
| --- | --- | --- | --- | --- | --- |
| Hoverbike | gerade | vorher | 9,1 / 74,9 | 272 / 367 | 4,4 /s |
| | | nachher | 7,3 / 47,8 | 0 / 0 | 0,2 /s |
| | Kurve | vorher | 5,1 / 43,1 | 2.192 / 4.335 | 2,5 /s |
| | | nachher | 0,3 / 0,7 | 0 / 1 | 0,0 /s |
| Hoverhauler | gerade | vorher | 5,9 / 48,0 | 242 / 376 | 1,7 /s |
| | | nachher | 7,8 / 43,4 | 0 / 0 | 0,2 /s |
| | Kurve | vorher | 4,4 / 44,8 | 2.190 / 4.336 | 0,9 /s |
| | | nachher | 0,2 / 0,7 | 0 / 0 | 0,0 /s |
| Driftsammler | gerade | vorher | 8,5 / 101,7 | 252 / 339 | 2,1 /s |
| | | nachher | 0,3 / 0,7 | 0 / 0 | 0,0 /s |
| | Kurve | vorher | 2,1 / 25,1 (nur 0,4 m gefahren) | 2.177 / 4.320 | 0,3 /s |
| | | nachher | 11,4 / 46,8 (31 m gefahren) | 1 / 2 | 0,3 /s |
| Riesenbohrer | gerade | vorher | 436,0 / 837,1 | 0 / 0 | 44,9 /s |
| | | nachher | 7,7 / 79,8 | 0 / 0 | 2,1 /s |
| | Kurve | vorher | 480,3 / 722,2 | 0 / 0 | 59,1 /s |
| | | nachher | 1,8 / 15,5 | 0 / 0 | 0,9 /s |
| Schaufelradbagger | gerade | vorher | 405,7 / 955,9 | 0 / 0 | 40,1 /s |
| | | nachher | 3,3 / 9,3 | 0 / 0 | 3,8 /s |
| | Kurve | vorher | 363,8 / 743,7 | 0 / 0 | 42,1 /s |
| | | nachher | 3,0 / 17,5 | 0 / 0 | 2,8 /s |
| Kristallkrabbler | gerade | vorher (andere Strecke) | 334,6 / 1.192,4 | – | 18,9 /s |
| | | nachher | 2,8 / 12,5 | 0 / 0 | 1,7 /s |
| | Kurve | nachher | 2,5 / 12,6 | 4 / 49 | 1,2 /s |

Der Vorher-Wert des Krabblers stammt aus dem ersten Messlauf auf der Strecke zur Kanone hin; auf der endgültigen Strecke gibt es für
ihn keinen Vorher-Lauf.

## Ursachen und was geändert wurde

**Schwere Fahrzeuge zitterten rund 40-mal je Sekunde um einige Zentimeter.** Die Bodenprobe (`VoxelPlanet.TryVoxelRay`) tastet in
Schritten von 0,2 m ab ihrem Ursprung; mit jedem Bild lag der Treffer deshalb bis zu 0,2 m anders, und die Maschine folgte ihm sofort.

- Die Entfernung zum Boden wird jetzt exakt bis zur Fläche der getroffenen Zelle gerechnet (`HeavyControl.CellEntry`).
- Die Höhe ist das Mittel über die Standfläche (27 Proben in gegenüberliegenden Paaren) und wird weich nachgeführt
  (`HeavyControl.LiftTime`, 0,16 bis 0,3 s). Was die Bodenneigung allein an Höhe bringt, wird sofort übernommen, damit die Maschine
  am Hang nicht im Boden hängt.
- Anfahren, Bremsen und Lenken haben eine Rampe (0,3 s / 0,2 s), die gezeigte Neigung läuft weich und wird auch im Stand nachgeführt.
- Die Kamera wird an Hindernisse herangezogen statt in einem Bild versetzt.

**Bei Hover-Fahrzeugen drehte die Sicht im Takt der Physik statt je Bild.** Die Drehung des Körpers wurde nur 50-mal je Sekunde
gesetzt und nicht zwischen den Takten interpoliert; in jeder Kurve sprang die Blickrichtung in Stufen.

- Die Blickrichtung wird je Bild aus der Mausbewegung gerechnet (`RadialPlayer.ViewRotation`), das Fahrzeug folgt ihr.
- Statt auf dem Geländenetz zu rutschen, schwebt das Fahrzeug an einer gedämpften Feder über dem Mittel des Bodens vor und hinter
  sich (`RadialPlayer.HoverPush`); ein Knick im Boden wird zur Kurve. Bodenkontakt gilt nach dem Abstand, nicht mehr nach der
  Steiggeschwindigkeit (früher galt jeder schnelle Anstieg als Flug).

**Mitspieler und ihre Fahrzeuge** bewegten sich in Stufen, weil ihre Lage zehnmal je Sekunde eintrifft. `Core/PoseBuffer` führt die
gezeigte Lage dazwischen gleichmäßig weiter (rein gerechnet, `PoseBufferTests`; im Spiel mit zwei Rechnern nicht gemessen).

## Was bleibt

- **Einzelne harte Stöße auf der Geraden der Hover-Fahrzeuge** (größter Wert 43–48 m/s² auf/ab): Die Strecke führt über einen Felsen
  und gegen einen Baumstamm. Das sind echte Zusammenstöße bei 8–10 m/s, kein Zittern; der Test begrenzt deshalb das Mittel und die
  Wechsel, nicht den größten Einzelwert.
- **Riesenbohrer, Gerade, größter Wert 79,8 m/s²:** ein einzelner Absatz auf der Strecke. Das Mittel liegt bei 7,7 (vorher 436).
- **Driftsammler in der Kurve:** Vorher kam er in der Kurve nicht voran (0,4 m), die Werte sind nicht vergleichbar.

## Grenzen im Test

Kamera, gerade und Kurve: Auf/ab im Mittel unter 25 m/s², Drehen unter 400 °/s² (größter Wert) und 100 °/s² (Mittel), weniger als
9 Wechsel je Sekunde. Schwere Fahrzeuge zusätzlich: Körper auf/ab im Mittel unter 25 m/s². Letzter Lauf: 6 von 6 bestanden.
