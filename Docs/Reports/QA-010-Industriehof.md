# QA-010 · Industriehof: Bildrate, Systemzeiten, Allokationen, Bilanz

Datum 04.12.2026 · Branch `feature/baumodus-logistik` (Arbeitsstand, nicht committet, Basis `0f7df84`) ·
Windows-Build, 1920×1080 Fenster, VSync aus, Qualität „PC“ · AMD Ryzen 7 3700X, NVIDIA GeForce RTX 3070 ·
Welt r 340 m (170,9 Mio Zellen).
Schalter `-ph-benchmark-industrie` (neu, `Core/FrameBenchmark.cs`, Szene `Core/IndustryScenario.cs`). Ablauf: Aufbau im
ersten Frame, Warten bis der Inselindex die Inseln freigegeben hat, dann Roboterstart, 5 s Aufwärmen, 90 s Messung, die
ersten 30 Frames zählen nicht; die Kamera schwenkt am Grubenrand. Vergleichslauf ohne die neue Szene:
`-ph-benchmark-pit` (Schaugrube ohne Industrie-Szene, 20 s Messung, 0 abgebaute Zellen) mit derselben Sonde.

**Je Variante ein Lauf**, ohne parallel laufende Editor-Tests: Release-Build (`Builds/QA-010/`, mit `-ph-dev`) für die
Bildzeiten, Development-Build (`Builds/QA-010-dev/`) für die Allokationen, weil die Profiler-Zähler nur dort arbeiten.
Rohberichte: `Logs/QA-010/*.txt` (nicht im Repo) bzw. `benchmark-industrie.txt` im Spielstandordner.

Zweck: Budget und Spieltest aus Abschnitt 11 des Plans „Bauen und Automatisieren auf einem schrumpfenden Planeten“.

## Ergebnis in Kürze

- **Bildzeit-Ziele verfehlt:** P95 10,15 ms (Ziel ≤ 8,5), P99 16,11 ms (Ziel ≤ 12) im Release-Build.
- **Budget der neuen Systeme eingehalten:** zusammen 0,54 ms im Mittel (Ziel ≤ 1,0 ms). Das Strahlnetz allein liegt
  mit 0,22 ms über seinem Einzelbudget von 0,10 ms.
- **„0 B Allokation je Frame“ nicht erreicht.** Schon die leere Schaugrube allokiert in jedem Frame
  (Mittel 804 B); die Industrie-Szene liegt bei 1 329 B. Die neuen Systeme allokieren nicht in jedem
  Frame, aber in einzelnen Frames (Drohnen und Roboter).
- **Materialbilanz stimmt** nach 90 s Betrieb, Spielstand v18 schreibt und lädt, das Koop-Beitrittspaket hat 49 KB.
- Die Szene weicht in drei Punkten vom Plan ab (Abbauanteil, ein Präzisionsroboter statt drei, Drohnen meist ohne
  Arbeit); siehe „Abweichungen der Szene“.

## Szene (erreicht / Ziel)

| Größe | erreicht | Ziel (Plan §11) |
| --- | --- | --- |
| Abgebauter Anteil | 0,243 % (416 014 Zellen, Schaugrube mit drei Bänken) | 70 % |
| Rastergebäude | 12 (4 Pufferlager St. 3, Depot St. 2, 2 Hangars St. 3, Werkstatt, Feld-Teleporter, Vermessung St. 2, Pumpwerk St. 2, Sortierer an Reserve-Port 13) | 12 |
| Großroboter | 6 | 6 |
| Präzisionsroboter | **1** | 3 |
| Flächenräumer | 2 | 2 |
| Ketten / Masten | 12 Ketten (11 verbunden), 64 Masten in gemischten Stufen | 12 / 64 |
| Drohnen | 12 (2 Hangars St. 3) | 12 |
| Inseln | 200 Würfel à 8 Zellen; Index zu Messbeginn 205 erkannt, 190 freigegeben | 200 |

Aufbau in 3,6–3,8 s über die öffentlichen Spielsysteme (Kampagne und Credits über den Entwicklermodus, Gebäude über
`BuildingRegistry`, Ketten über `BeamNetwork`, Roboter über ihre Flotten).

## Bildzeit

| Lauf | Frames | Mittel | Median | P95 | P99 | Max | Frames > 16,7 ms | Chunk-Neubauten | Meshing je Chunk |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Industrie, Release | 11 901 | 7,56 | 7,05 | **10,15** | **16,11** | 42,32 ms | 98 | 2 793 | 1,31 ms |
| Industrie, Development | 11 493 | 7,83 | 7,26 | 10,89 | 17,03 | 47,33 ms | 142 | 2 800 | 1,41 ms |
| Leere Schaugrube, Release (20 s) | 3 601 | 5,56 | 5,38 | 7,32 | 8,41 | 10,40 ms | 0 | 1 | – |
| Leere Schaugrube, Development (20 s) | 3 468 | 5,77 | 5,67 | 6,67 | 7,48 | 10,13 ms | 0 | 1 | – |

Die Industrie-Szene kostet im Release-Build im Mittel rund 2,0 ms mehr je Frame als die leere Grube. Davon
entfallen 0,54 ms auf die neuen Systeme (nächste Tabelle). Der Rest (rund 1,5 ms) ist nicht aufgeschlüsselt. In Frage kommen der Abbau der sechs Großroboter
(rund 19 400 Zellen und 2 793 Chunk-Neubauten in 90 s, Meshing rechnerisch etwa 0,31 ms je Frame im Mittel,
aber in Schüben) und das Rendern der zusätzlichen Objekte. **Diese Anteile sind nicht getrennt gemessen.**
Ein Lauf „sechs Großroboter ohne die neuen Systeme“ fehlt; ob die Ziele ohne Baumodus-Systeme erreicht würden, ist
deshalb offen.

## Zeit und Allokationen je System

Zeit: eigene Stoppuhr um die Frame-Arbeit jedes Systems (`LastFrameMs`), Mittel über alle Messframes.
Allokationen: Profiler-Zähler „GC.Alloc“ um dieselbe Arbeit (`Core/FrameMeter.cs`), nur im Development-Build.

| System | Budget (Plan §11) | Release Mittel / Max | Development Mittel / Max | Allokationen in 90 s (Development) |
| --- | --- | --- | --- | --- |
| Halt-Prüfung und Gebäude (`BuildingRegistry`) | ≤ 0,15 ms | 0,120 / 1,208 ms | 0,135 / 1,288 ms | 2 in 1 Frame |
| Inselindex und Drohnen (`DroneFleet`) | ≤ 0,30 + 0,20 ms | 0,202 / 2,336 ms | 0,243 / 2,454 ms | 2 275 in 388 Frames, höchstens 22 je Frame |
| Strahlnetz, 12 Ketten, 64 Masten (`BeamNetwork`) | ≤ 0,10 ms | **0,221 / 1,123 ms** | 0,256 / 2,150 ms | 26 in 1 Frame |
| Großroboter (6) | – | 0,025 / 0,520 ms | 0,027 / 0,196 ms | 2 530 in 116 Frames, höchstens 66 je Frame |
| Präzisionsroboter (1) | – | 0,005 / 0,178 ms | 0,004 / 0,196 ms | 453 in 41 Frames |
| Flächenräumer (2) | – | 0,007 / 0,166 ms | 0,007 / 0,177 ms | 132 in 12 Frames |
| **Neue Systeme zusammen** (erste drei Zeilen) | ≤ 1,0 ms im Mittel | **0,54 ms** | 0,63 ms | – |

- Inselindex: 4 720 KB Speicher (Budget 32 MB), nicht unvollständig, nicht gekappt. Voller Durchlauf nach dem Aufbau
  der Grube: 9,6 s (Release) bzw. 9,9 s (Development) bis zur Freigabe von 190 der 205 erkannten Inseln (Budget ≤ 10 s,
  knapp eingehalten; darin stecken die zwei
  Bestätigungsdurchläufe und die 3 s Ruhezeit der Freigaberegel).
- Rasteranzeige (GPU) und der Abbau der Drohnen im gemeinsamen Abbau-Budget sind nicht einzeln gemessen.

**Während der Messung behoben** (erster Messlauf → Endstand; der Rohbericht des ersten Laufs ist überschrieben):

| Befund | vorher | nachher | Änderung |
| --- | --- | --- | --- |
| Vermessungsstation suchte dauerhaft 4 000 Zellen je Frame | Gebäude 0,743 ms | 0,12 ms (Release), 0,14 ms (Development) | erster Durchlauf mit 2 000, danach Auffrischen mit 400 Zellen je Frame (`SurveyFinds.RefreshBudget`) |
| Jeder Mast prüfte bei jeder Geländeänderung irgendwo auf dem Planeten seinen Boden | Strahlnetz 0,445 ms | 0,22 ms (Release), 0,26 ms (Development) | ruhende Ketten reihum eine je Physikschritt; fallende sofort. Dazu weniger Engine-Aufrufe je Paket und keine Leerlauf-Animation jenseits von 140 m |
| `foreach` über die Port-Liste des Elevators allokierte in jedem Frame | 1 Allokation je Frame, auch ohne Kette | 0 im Dauerbetrieb; einmal 26 in einem Frame | Schleife mit Index (`BeamNetwork.UpdatePorts`) |

## Allokationen (Development-Build)

| Lauf | Mittel je Frame | P95 | Max | Frames mit Allokation | Allokationen gesamt | GC-Läufe (Gen. 0) |
| --- | --- | --- | --- | --- | --- | --- |
| Leere Schaugrube (20 s) | 804 B | 5 286 B | 647 988 B | alle | 26 393 (≈ 7,6 je Frame) | 6 |
| Industrie (90 s) | 1 329 B | 7 872 B | 649 442 B | alle | 132 962 (≈ 11,6 je Frame) | 3 |

- Das Ziel „0 B je Frame“ ist **nicht erreicht**. Das Spiel allokiert auch ohne die Industrie-Szene in jedem Frame
  (leere Grube, die neuen Systeme zählen dort 0 Allokationen). Wer dort allokiert, ist nicht untersucht; die Sonde
  misst nur die oben genannten Systeme einzeln. Ein Lauf auf dem Codestand vor dieser Arbeit fehlt.
- Drohnen und Roboter allokieren nicht in jedem Frame, aber in einzelnen Frames (Drohnen in 388, Großroboter in 116
  von 11 493), nach dem Muster zu urteilen beim Anlegen neuer Abbauaufträge. Alle gemessenen Systeme zusammen kommen
  auf rund 5 400 von 132 962 Allokationen. Die übrigen 96 % entstehen außerhalb der gemessenen Systeme; wo, ist nicht
  untersucht.
- Der größte Einzelwert ist in beiden Szenen fast gleich (649 442 B und 647 988 B), stammt also nicht aus der
  Industrie-Szene.

## Speicher, Spielstand, Koop, Bilanz

| Messung | Wert |
| --- | --- |
| Unity belegt, Start → Ende (Release) | 274 → 276 MB |
| Mono genutzt / Heap, Start → Ende (Release) | 93,9 → 97,2 MB / 99,6 → 99,6 MB |
| Spielstand v18 (gzip) | 23 382 B (22 KB), schreiben mit Prüfung 358 ms, lesen 6 ms |
| Koop-Beitritt | 50 287 B (49 KB): Terrain 2 Pakete mit 21 628 B, Weltpaket 28 659 B, aufbereitet in 229 ms |
| Materialbilanz nach der Messung | gebucht 1 048 172 m³ = abgebaut 416 014 m³ + per Kampagnensprung direkt geliefert 632 158 m³ → **stimmt** |

Die Bilanz ist im Benchmark eigens nachgerechnet, weil die reguläre Prüfung in Entwickler-Sitzungen übersprungen wird.

## Ketten am Ende der Messung

| Kette | Ziel | Stufen (Trichter → letzter Mast) | Zustand | Durchsatz | gemeldeter Engpass | Rückstau |
| --- | --- | --- | --- | --- | --- | --- |
| 1 (Grube) | Pufferlager 4 | III-III-II-III-II-III | verbunden | 480 m³/min | Abschnitt, Knoten 2 (Mk II) | 208 m³ |
| 2 (Grube) | Pufferlager 1 | III-III-II-III-II-III-II | **unterbrochen** | 0 | Verbindung, Knoten 6 (Mk II) | 276 m³ |
| 3 (Basis) | Port Erde | I-II-III-I-II-III | verbunden | 120 m³/min | Abschnitt, Knoten 0 (Mk I) | 5 m³ |
| 4 (Basis) | Port Stein | II-III-I-II-III-I | verbunden | 120 m³/min | Abschnitt, Knoten 2 (Mk I) | 54 m³ |
| 5–12 (Basis) | Ports Eisenerz … Alien-Legierung | gemischt | verbunden | 0 | kein Zufluss | 0 |

Jede Kette meldet einen zum Aufbau passenden Engpass: Die laufenden Ketten nennen ihren schwächsten Knoten, die acht
Ketten ohne Roboter „kein Zufluss“. Kette 2 ist unterbrochen, weil ihr Ziel, Pufferlager 1, im Lauf seinen Halt verliert
und pausiert (Fall G2 der Entscheidungsmatrix). Vermutlich gräbt ein Großroboter daneben den Boden weg; die Ursache
ist nicht einzeln geprüft.

## Abweichungen der Szene vom Plan

- **Abbauanteil 0,24 % statt 70 %.** 70 % wären rund 120 Mio Zellen; Aufbau und Vollprüfung des Spielstands sind damit
  nicht in vertretbarer Zeit herstellbar. **Das Verhalten bei weit abgebautem Planeten (Speicher der angebauten Chunks,
  Inselindex mit vielen Komponenten) ist damit nicht gemessen.**
- **1 statt 3 Präzisionsroboter:** Nur an einer Kette steht das Port-Material vor dem Trichter an.
- **Drohnen:** Die 200 Inseln (1 600 m³) sind nach wenigen Sekunden abgeräumt; am Ende sind 18 Inseln erkannt und 3
  freigegeben, alle 12 Drohnen stehen. Über den größten Teil des Messfensters laufen die Drohnen also ohne Abbau. Der
  Zustand der Drohnen zu Messbeginn wird nicht ausgegeben.
- **Roboter am Ende:** von 6 Großrobotern arbeitet 1, 3 stehen im Rückstau (volle Pufferlager bzw. Engpass der Kette),
  2 haben keinen Abnehmer (Großroboter 4 steht 17,2 m vom Pufferlager, Reichweite 16 m; ein Pufferlager ist ohne Halt).
  Beide Flächenräumer stehen von Beginn an im Rückstau hinter einem Mk-I-Trichter.
- Port 4 bekam keine Kette (`place.tooFar`); die 12 Ketten verteilen sich auf die übrigen Ports und zwei Pufferlager.
- 4 der 6 Großroboter entladen direkt in Pufferlager statt in Ketten.

## Nicht gemessen

- Bildzeit mit sechs Großrobotern **ohne** die neuen Systeme (Trennung von Altlast und Neuem).
- Planet zu 70 % abgebaut; Speicherwachstum über lange Spielzeit.
- Notebook aus QA-008 (Intel Arc 130V); alle Werte stammen vom Desktop.
- Allokationen im Release-Build (Zähler nur im Development-Build).
- GPU-Zeit der Rasteranzeige; Baumodus mit offenem Panel und Ghost.
- Größe und Takt der laufenden Koop-Pakete (gemessen ist nur das Beitrittspaket).
- Wiederholungsläufe: je Variante ein Lauf, keine Streuung.
- Spieltest mit Menschen (Zeit bis zum ersten laufenden Trichter, Verständlichkeit der Gründe, Engpass finden).
