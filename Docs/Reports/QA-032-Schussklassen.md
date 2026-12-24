# QA-032 · Bildzeiten: Schussklassen, Wasserstrahl, Finale, Raumstation

Branch `feature/kampagne-station-finale`, 24.12.2026. Entscheidungen `ENTSCHEIDUNGEN.md` #492–#495 und #497–#500.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Apple M4), Bildrate nicht begrenzt, 1920×1080. **Ein Lauf.**
- `ShowFramePlayTests.Frm01_ShotsFinaleAndStationAreMeasured` misst die echte Zeit je Bild (`Time.unscaledDeltaTime`) bei
  normaler Spielgeschwindigkeit; nur das Warten zwischen den Fenstern läuft schnell. Der Test schreibt `Logs/qa-032.txt`.
- Schüsse sind Probeschüsse (`EarthElevator.StageShot`, wie im Entwicklermodus): nur Bild, Ton und Wackeln, die Fracht bleibt.
  Der Betrachter steht am Parkplatz, 47 m von der Kanone, und sieht zur Mündung. Das Finale ist die Probe aus dem
  Entwicklermodus (`EarthMining.RehearseFinale`).
- Stand der Welt: Spielbeginn, also ohne Fabrik, Fahrzeuge und Abbau. Die Zahlen zeigen die Kosten der Effekte und des
  Stationsmodells, nicht die eines späten Spielstands.
- Gemessen **vor** zwei kleinen Änderungen, danach nicht wiederholt: Die Nahkamera des Schnitts steht tiefer (#493), und die
  beiden Spielautomaten sind Teil des Stationsmodells (+3.160 Dreiecke in LOD0).

## Ergebnis

| Fenster | Bilder | Mittel (ms) | 95 % (ms) | Längstes (ms) |
| --- | --- | --- | --- | --- |
| Boden in Ruhe | 511 | 5,9 | 7,0 | 16,4 |
| Schuss Klasse 1, erste Sekunde | 185 | 5,4 | 6,0 | 10,7 |
| Schuss Klasse 1, 1–6 s | 950 | 5,3 | 5,9 | 8,8 |
| Schuss Klasse 1, Ankunft | 581 | 5,2 | 5,9 | 9,0 |
| Schuss Klasse 5, erste Sekunde | 265 | 3,8 | 4,6 | 5,7 |
| Schuss Klasse 5, 1–6 s | 951 | 5,3 | 7,9 | **108,2** |
| Schuss Klasse 5, Ankunft | 588 | 5,1 | 5,6 | 11,5 |
| Wasserstrahl Klasse 5, erste Sekunde | 286 | 3,5 | 4,4 | 6,3 |
| Wasserstrahl Klasse 5, 1–6 s | 1.112 | 4,5 | 5,9 | 8,7 |
| Wasserstrahl Klasse 5, Ankunft | 611 | 4,9 | 5,7 | 7,0 |
| Finale 0–6 s | 777 | 7,7 | 17,5 | 23,7 |
| Finale 6–12 s | 796 | 7,5 | 18,2 | 24,5 |
| Finale 12–18 s | 750 | 8,0 | 19,2 | 24,2 |
| Finale 18–24 s | 1.352 | 4,4 | 7,6 | 22,3 |
| Finale 24–30 s | 1.321 | 4,5 | 10,5 | 12,1 |
| Finale 31–37 s | 757 | 7,9 | 12,3 | 19,6 |
| Finale 37–43 s | 1.111 | 4,4 | 4,9 | 8,8 |
| Station, Werkzeugraum | 594 | 5,1 | 6,0 | 11,3 |
| Station, Ausbauraum während einer Montage | 783 | 3,8 | 4,3 | 6,6 |
| Station, Kuppelfenster zum Planeten | 256 | 11,8 | 13,0 | 16,6 |
| Station, Quartier | 705 | 4,3 | 5,1 | 8,3 |

## Befunde

- **Die Schussklassen kosten im Mittel nichts Messbares.** Klasse 5 liegt im Mittel bei der Ruhe am Boden (5,3 gegen 5,9 ms),
  95 % der Bilder unter 8 ms. Der Wasserstrahl ist nicht teurer als der Felsschuss.
- **Ein Ruck von 108 ms beim ersten großen Schuss.** Er fiel in das Fenster, in dem der Kameraschnitt in die Totale wechselt
  (rund 200 m neuer Standpunkt). Beim Wasserstrahl derselben Klasse mit demselben Schnitt kam er nicht wieder (längstes Bild
  8,7 ms). Das spricht für einmaliges Nachladen beim ersten Mal (Shader-Varianten im Editor, Gelände und Pflanzen am neuen
  Standpunkt); die Ursache ist **nicht eingegrenzt** und im Build nicht geprüft.
- **Finale:** In den ersten 18 s (Klammern, Einsaugen, Überladen) liegen 5 % der Bilder bei 17–19 ms, das längste bei 24,5 ms.
  Das ist über dem Ziel von 16,7 ms, aber ohne einzelnen Ruck. Schuss, Flug und Explosion sind unauffällig.
- **Station:** Die Innenräume kosten so viel wie der Boden in Ruhe. Der Blick aus der Kuppel auf den ganzen Planeten ist mit
  11,8 ms das teuerste Bild (Sichtweite 2600 m, ganzer Planet und Außenhülle im Bild), bleibt aber unter 16,7 ms.

## Nicht gemessen

- Windows-Build und Referenz-PC; alle Zahlen stammen aus dem Editor auf dem Mac.
- Klassen 2 bis 4 und die kleineren Wasserstrahlen (sie liegen zwischen den gemessenen).
- Ein später Spielstand mit Fabrik, Fahrzeugen und abgetragenem Gelände; Koop mit Gästen an Bord.
- Der Lauf `-ph-benchmark-station` lief nicht.
