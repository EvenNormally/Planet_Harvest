# QA-030 · Pflanzen laden ohne Springen, Kronen, Riesenbohrer

Branch `fix/pflanzen-laden-schwere-maschinen`, 24.12.2026. Entscheidungen `ENTSCHEIDUNGEN.md` #463–#468.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Apple M4), ohne VSync. **Je Zustand ein Lauf**; Unterschiede von wenigen Zehnteln
  einer Millisekunde liegen im Rauschen.
- „Vorher“ ist der Stand des Branches `feature/modelle-abbau-montage` (864b98a) mit dem neuen Messtest, „nachher“ der Arbeitsstand
  dieses Branches mit den neuen Kronen.
- Einstellungen nachher: Pflanzen-Sichtweite „Mittel“ (220 / 100 m), Vorladen „Umgebung“. Das sind die Vorgaben.

## Springen der Pflanzen

`FloraPopPlayTests.Pop01_LoadedPlantsDoNotComeOutOfTheGroundAgain`: Nur die Kamera bewegt sich, auf einem Großkreis ab dem Landeplatz.
Gezählt wird je Bild.

- **Grenzweg:** um wie viele Meter sich die gezeigte Sichtgrenze der Bäume auf dem Weg bewegt hat. Jede Pflanze endet bei 60–100 % der
  Grenze; wandert die Grenze, wachsen oder schrumpfen alle Pflanzen in diesem Bereich.
- **Zwischen zwei Stufen:** Pflanzen, die im Mittel gleichzeitig als wachsende oder schrumpfende Kopie in zwei Detailstufen lagen.
- **Erneut erzeugt:** Sektoren, die auf dem Weg zum zweiten Mal aus dem Feld erzeugt wurden.
- **Zu spät:** Sektoren mit Pflanzen, die erst erzeugt wurden, als sie schon näher als der Beginn des Ausdünnens lagen.
- **Im Endband:** Pflanzen, die im Mittel gerade im Band vor ihrem eigenen Ende standen, also mit der Entfernung wachsen oder
  schrumpfen. Das ist das gewollte Einwachsen am Rand der Sichtweite, kein Springen.

| Weg | Stand | Grenzweg | Zwischen zwei Stufen | Erzeugt (erneut) | Zu spät | Im Endband |
| --- | --- | --- | --- | --- | --- | --- |
| 100 m zu Fuß, 5 m/s | vorher | 0 m | 43 | 69 (0) | 0 | 420 |
| | nachher | 0 m | 0 | 733 (0) | 0 | 795 |
| 300 m Fahrt, 25 m/s | vorher | 15 m | 225 | 180 (0) | 0 | 743 |
| | nachher | 0 m | 0 | 316 (0) | 0 | 1.082 |
| 400 m zurück, 25 m/s, nach 10 s Pause | vorher | 5 m | 174 | 250 (250) | 0 | 575 |
| | nachher | 0 m | 0 | 33 (0) | 0 | 789 |
| Kamera im Stand von 2 auf 14 m | vorher | 40 m | 0 | 64 (4) | 0 | 371 |
| | nachher | 0 m | 0 | 0 | 0 | 586 |
| Kamera zurück auf 2 m | vorher | 40 m | 0 | 0 | 0 | 358 |
| | nachher | 0 m | 0 | 0 | 0 | 586 |

**Im Endband stehen nachher mehr Pflanzen als vorher** (um 40 bis 90 %). Es ist breiter geworden (ein Zehntel der Grenze, bei „Mittel“
22 m für Bäume statt 14 m) und die Sichtweite reicht weiter. Jede dieser Pflanzen wächst dafür langsamer und weiter weg: Bäume
frühestens ab etwa 110 m, Unterholz ab etwa 50 m. Der Test begrenzt diese Zahl nicht.

Nachher-Werte aus dem letzten Lauf, nach den Korrekturen aus dem Gegenlesen. Am Ende des Laufs: vorher 323 Sektoren im Speicher, Grenzen 200 / 70 m, 1.505 Pflanzen, 90 Aufrufe; nachher 1.433 Sektoren, Grenzen
220 / 100 m, 2.003 Pflanzen, 116 Aufrufe.

Der Test verlangt nachher: Grenzweg 0, keine Pflanze zwischen zwei Stufen, kein Sektor zu spät, auf dem Rückweg keiner erneut erzeugt;
bestanden.

## Kosten des Waldes

`FloraPlayTests.TheForestCostIsMeasured`, Median der Hauptthread-Zeit über 240 Bilder am selben Platz im Urwald, mit verstecktem und
mit gezeichnetem Wald. „Kosten“ ist die Differenz. „Vorher“ aus QA-028 (Endstand).

| Zustand | Versteckt | Gezeichnet | Kosten | Pflanzen | Aufrufe | Renderer |
| --- | --- | --- | --- | --- | --- | --- |
| Stand, vorher | 8,00 ms | 8,56 ms | 0,56 ms | 2.328 (+192) | 312 | 0,79 ms |
| Stand, nachher | 7,70 ms | 9,94 ms | 2,24 ms | 3.033 | 320 | 0,59 ms |
| Stand, nachher, Versuch mit nahen Stufen bis 35 / 14 m | 7,71 ms | 9,83 ms | 2,12 ms | 3.033 | 317 | 0,69 ms |
| Drehen, vorher | 7,32 ms | 8,40 ms | 1,08 ms | – | 311 | 0,57 ms |
| Drehen, nachher | 7,13 ms | 9,32 ms | 2,19 ms | 3.033 | 320 | 1,02 ms |

- **Der Wald kostet nachher rund 1,7 ms mehr je Bild im Stand.** Das Ziel aus dem Plan, „Mittel“ nicht langsamer als bisher, ist
  verfehlt. Es kommen drei Dinge zusammen: 30 % mehr Pflanzen (Sichtweite 220 / 100 statt vom Boden aus 200 / 70 m), doppelt so viele
  Dreiecke in der nahen und mittleren Stufe der Bäume und weiter draußen liegende Stufenwechsel. Welcher Teil wie viel ausmacht, ist nicht
  getrennt gemessen. Der eigene Anteil des Renderers auf der CPU ist gleich geblieben.
- Der Versuch mit näheren Stufenwechseln sparte 0,16 ms, das liegt im Rauschen; die weiteren Abstände (45 / 18 m) bleiben.
- Die Einstellung „Niedrig“ (160 / 70 m) ist nicht gemessen.
- Die Zeile „Versuch“ stammt aus einem früheren Lauf mit 7,66 / 9,94 ms im Stand als Vergleich.
- Speicher: Der gezeichnete Wald fordert im Stand je Bild 0 B mehr an als der versteckte, beim Drehen im Median 52 B (Grenze im Test
  64 B; im Lauf davor 0 B).
  Zwischenstand während der Arbeit: Solange die Umgebung nach dem Start vorgeladen wird, fallen je erzeugtem Sektor rund 4 KB an
  (einmalig, im Test 360 Sektoren in 3,9 s); der Test wartet das jetzt ab. Matrizen, die ein Sektor erst beim ersten Blick holte,
  kosteten beim Drehen 232 B je Bild im Median; sie werden jetzt beim Eintritt in den Zeichenbereich geholt.

## Meshes

Alle Meshes zusammen: 343.023 Dreiecke (vorher 188.846). Je Variante, kleinste bis größte:

| Gruppe | Nah | Mittel | Fern |
| --- | --- | --- | --- |
| Bäume, Pilze, Rankenbogen vorher | 1.307–2.494 | 388–795 | 104–199 |
| nachher | 2.537–4.990 | 929–1.795 | 212–347 |
| Unterholz vorher | 407–600 | 104–220 | 66–80 |
| nachher | 407–600 | 217–358 | 74–100 |

Überdeckung der Silhouette der mittleren Stufe mit der nahen (Angabe aus dem Kit, eigenes Messskript, 1,0 = deckungsgleich): Bäume und
Pilze 0,92–0,97 (vorher 0,70–0,94), Unterholz 0,69–0,93 (vorher 0,49–0,90).

## Riesenbohrer

`VehicleControlPlayTests`, mit echten Tasten.

| Messung | Wert |
| --- | --- |
| F + W + C, 6 s ab dem Parkplatz | 819 m³, 14,5 m Weg, Neigung −45° |
| Abwärts bohren, 5,5 s | 8,2 m tiefer |
| S ohne Kopf, 1 s im eigenen Tunnel | 4,5 m höher |
| Quer zum Tunnel, F + W + Leertaste, 7 s | 4,6 m höher, Neigung +37° |
| Bohren im Stand, 1 s | Höhe unverändert (Grenze im Test 5 cm) |

Alle Werte auf Ausbaustufe 0 (Röhre 4 m). Die Stufen 3 und 4 (Röhre 5,5 m) sind im Spiel nicht gefahren; für sie rechnet
`HeavyControlTests.TheDrillNeverStandsInFrontOfItsOwnTube` nach, dass der Schnitt die Zellen vor dem Bug erfasst (#469).

Vor der Korrektur, im selben Test gemessen:

- **Im Stand:** Mit laufendem Kopf wanderte die Höhe zwischen 4,7 und 5,3 m Tiefe, während nur die Nase gehoben wurde.
- **Aufwärts:** Mit +40° Neigung fuhr er 7 s lang waagerecht weiter und stieg erst in der letzten halben Sekunde. Der Boden war
  13 m voraus schon mit der alten Neigung geschnitten.
- **Ab etwa 9 m Tiefe** bleibt er auf Ausbaustufe 0 stehen, weil das Gestein dort zu hart ist (bis zu 159 von 166 Zellen eines Schnitts
  abgelehnt). Das ist Balance und unverändert; der Test bleibt darüber.

## Bilder

`Docs/Reports/Screenshots/QA-030/`: `wald_boden.jpg`, `wald_kronen.jpg` (Krone von unten), `urwald_boden.jpg`,
`fahrzeug_GiantDrill_1_parkt_vorne.jpg` (ohne Stützen). Aufgenommen im laufenden Spiel über `GameDriver.Evidence`.

## Nicht gemessen

- GPU-Zeiten und alles auf Windows; die Mehrkosten des Waldes können dort anders ausfallen.
- `-ph-benchmark-forest` (im Plan vorgesehen, vorher und nachher): nicht gelaufen, der Editor war für die Tests offen.
- Die Einstellungen „Niedrig“ und „Hoch“ sowie Vorladen „Ganzer Planet“ im laufenden Spiel; für sie gibt es nur die reinen Tests und
  `FloraSightPlayTests`.
- Wie die Stufenwechsel im Spiel wirken: Es gibt Standbilder, keinen Film. Die Zahl „0 Pflanzen zwischen zwei Stufen“ sagt, dass
  nichts mehr wächst oder schrumpft; ob der sofortige Wechsel bei 18 und 40 m (Unterholz) auffällt, muss ein Spieltest zeigen.
- Streuung über mehrere Läufe je Zustand.
- Last und Bild beim Gast im Koop.
