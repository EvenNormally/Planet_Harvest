# QA-025 · Kosten von Wald und Kanone, Sichtprüfung von Ring, Ruinen und Wildnis

Branch `feature/wildnis-grabung-kanonenring`, 23.12.2026. Entscheidungen `ENTSCHEIDUNGEN.md` #378–#407.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Mac mini, Apple M4, 16 GB). Die Bildratengrenze hat kein Test eigens
  gesetzt.
- Gemessen über `ProfilerRecorder`: „Main Thread“ (Zeit je Bild) und „GC Allocated In Frame“ (verwaltete Allokation je
  Bild). Angegeben sind Median und 95. Perzentil über je 240 Bilder. **Jede Zeile ist eine einzelne Messung** (ein Lauf).
- Wald: PlayMode-Test `FloraPlayTests.TheForestCostIsMeasured`. Neuer Spielstand, Solo, der Spieler steht im Urwald
  (Biom `DeepForest`) neben einem Baum, Blick waagerecht. „Wald aus“ schaltet nur `FloraRenderer` ab; Feld, Kollision und
  alle anderen Systeme laufen weiter. „Drehen“ dreht den Spieler je Bild um 1,5°.
- Kanone: PlayMode-Test `CannonModelPlayTests.TheCannonCostIsMeasured` wie in QA-024, mit dem neuen Modell
  (`OrbitalCannon_v1`, LOD0 297.092 Dreiecke, LOD1 157.758, LOD2 72.640; Zahlen aus dem Kit) und dem neuen Zustand „Laden“.

## Ergebnisse Wald

| Zustand | Hauptthread ms, Median (P95) | Allokation Byte je Bild, Median (P95) |
| --- | --- | --- |
| Wald aus, Stand | 6,99 (9,80) | 9959 (10538) |
| Wald aus, Drehen | 6,15 (10,61) | 10419 (18111) |
| Wald an, Stand | 8,78 (9,28) | 9959 (10508) |
| Wald an, Drehen | 8,31 (9,70) | 10451 (18163) |

Im Blick des Messpunkts: 2.159 Pflanzen, 377 davon mit Schatten, 206 Zeichenaufrufe. Der Renderer selbst meldet 0,59 ms
(Stand) und 0,64 ms (Drehen) je Bild (`FloraRenderer.LastFrameMs`).

## Ergebnisse Kanone

| Zustand | Hauptthread ms, Median (P95) | Allokation Byte je Bild, Median (P95) |
| --- | --- | --- |
| Modell aus | 6,29 (10,82) | 9959 (10590) |
| Kanone in Ruhe | 7,85 (11,79) | 9959 (10430) |
| Lader arbeitet | 7,86 (11,90) | 9959 (10562) |
| Laden (Zündfolge) | 7,61 (14,47) | 9959 (11359) |
| Schuss | 7,62 (12,30) | 9959 (11411) |

## Einordnung

- **Der sichtbare Wald kostet an der dichtesten Stelle im Median 1,8 ms (Stand) bis 2,2 ms (Drehen) Hauptthread.** Davon
  entfallen rund 0,6 ms auf die Auswahl im `FloraRenderer`, der Rest auf Culling und Aufbau der Zeichenaufrufe in Unity.
  Das Planziel „Flora ≤ 1,5 ms Hauptthread“ ist damit für den Renderer selbst erreicht, für die Gesamtkosten im Urwald um
  0,3 bis 0,7 ms verfehlt.
- **Keine zusätzliche Allokation je Bild durch den Wald:** Im Stand ist der Median mit und ohne Wald gleich (9959 Byte,
  derselbe Sockel wie in QA-023 und QA-024). Beim Drehen liegt er mit Wald 32 Byte über dem Drehen ohne Wald; die
  rund 460 Byte beim Drehen stammen vom Versetzen des Spielers im Test. Der Test schlägt fehl, wenn der Wald mehr als
  64 Byte je Bild kostet.
- **Die Kanone kostet im Median 1,6 ms** gegenüber „Modell aus“ (QA-024: 1,5 bis 1,7 ms), trotz 13 % mehr Dreiecken und
  zwölf Behältern. Lader, Laden und Schuss liegen im Median bei oder unter „in Ruhe“ und allokieren nichts zusätzlich.
  Das P95 beim Laden ist mit 14,47 ms höher als in den anderen Zuständen; bei einer einzelnen Messung lässt sich nicht
  sagen, ob das an den Effekten oder an der Streuung liegt.

## Sichtprüfung

Bilder aus den PlayMode-Tests (`GameDriver.Evidence`, 1280×720) in `Docs/Reports/QA-025/`:

| Bild | Zeigt |
| --- | --- |
| `kanone_ring.jpg`, `kanone_ring_oben.jpg` | Zwölf Behälter im Ring um den Turm, Trichter, Ringschiene am Verschluss |
| `kanone_arm_umlauf.jpg` | Schlitten auf der Ringschiene, Arm trägt die Erdkapsel um den Turm |
| `kanone_arm_greift.jpg`, `kanone_arm_oben.jpg`, `kanone_arm_muendung.jpg` | Greifen am Platz, Fahrt an der Schiene, Abwurf über der Mündung |
| `kanone_schuss.jpg` | Mündungsblitz mit Lichtstoß am Himmel |
| `wald_boden_2.jpg`, `wald_kronen.jpg`, `wald_oben.jpg` | Waldrand am Landeplateau aus Bodensicht, Blick in die Kronen, Lichtung von oben |
| `urwald_boden.jpg`, `urwald_boden_2.jpg`, `urwald_oben.jpg` | Urwald: Dornenband, Pilze und Stämme aus Bodensicht, geschlossenes Kronendach von oben |
| `<Modell>_1_vergraben.jpg`, `<Modell>_2_frei.jpg` | Je eine Ruine vor und nach der Grabung: Leuchtturm, Bootswerkstatt, Schleusenbecken, Leitturm, Sternwarte, Tempel, Schrein, Signalturm |

Befunde und Korrekturen aus der Sichtprüfung:

- **Verschlossene Behälter waren fast schwarz** und als eigene Formen nicht zu erkennen. Der Abdunklungston ist heller
  gesetzt (`StageCapsule.SealedTint`); `kanone_ring.jpg` zeigt den neuen Stand.
- **Der Wald versperrte den Rundweg und einen Aussichtspunkt.** Behoben mit #407 (alter Pfad, Standplätze).
- **Eine fertig freigelegte Ruine steht in einem schmalen Graben**, weil die Grabung nur die Hülle plus 1 m verlangt
  (`ExcavationSites.Margin`). Für die Bilder „frei“ hat der Test zusätzlich eine 3,5 m breite Grube ausgehoben, so wie ein
  Spieler gräbt. Ohne diese Grube ist der Unterschied von außen kaum zu sehen.
- Die Bilder der Kanone aus der freien Kamera zeigen keinen Wald: Der Wald wird für die Hauptkamera eingereiht, die der
  Test nur für das Bild versetzt. Aus Spielersicht (`wald_boden.jpg`) steht er.

## Grenzen der Messung

- Editor im Play Mode, kein Build, kein Windows-Rechner, **keine GPU-Zeiten**. Dichter Wald belastet vor allem die
  Grafikkarte (Dreiecke, Überzeichnung, Schatten); das zeigt die Hauptthread-Zeit nicht. Die Messung im Windows-Player
  (`-ph-benchmark-forest`, schreibt `benchmark-forest.txt`) steht aus.
- Ein Messpunkt je System, je ein Lauf. Nicht gemessen: Laufen durch den Wald (Nachladen von Sektoren), Flug über den
  Wald, vier Spieler, Wald zusammen mit einer Stadt im Blick, Fällen vieler Pflanzen in kurzer Zeit.
- Kein Vorher-Wert für die alte Vegetation mit demselben Test.
