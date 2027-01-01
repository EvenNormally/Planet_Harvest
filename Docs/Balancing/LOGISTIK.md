# Logistik · Strahlstufen, Roboter, Gebäude, Drohnen

Stand 04.12.2026, Branch `feature/baumodus-logistik`. Grundlage ist der freigegebene Plan „Bauen und Automatisieren
auf einem schrumpfenden Planeten“ (Abschnitte 4–7 und 9.2). Dieses Dokument sammelt die Logistikwerte, wie sie im
Code stehen, und rechnet die Beispiele des Plans mit diesen Werten nach. Stufentabellen der Ausrüstung und der
Kampagne stehen weiter in `PROGRESSION.md`.

Code: `Assets/_Game/Logistics/BeamTiers.cs`, `Logistics/BeamSettings.cs` mit `ScriptableObjects/TractorBeam.asset`,
`Machines/RobotCatalog.cs`, `Machines/GiantRobot.cs` (`GiantRobotSpec`), `ScriptableObjects/DrillRobot.asset`,
`Buildings/BuildingCatalog.cs`, `Buildings/HangarTiers.cs`, `Buildings/DepotRules.cs`, `Buildings/BufferRules.cs`,
`Buildings/SorterRules.cs`, `Buildings/PumpHubRules.cs`, `Buildings/SurveyFinds.cs`, `Drones/DroneSettings.cs`,
`Vehicles/VehicleOrders.cs`, `Progression/LogisticsTiers.cs`, `Progression/EarthFreight.cs`,
`Progression/Balancing/CampaignModel.cs`, `Progression/Balancing/LogisticsBalance.cs`.
Tests: `Tests/EditMode/LogisticsBalanceTests.cs` (neu), `BeamTierTests.cs`, `CampaignModelTests.cs`,
`ProgressionBalanceTests.cs`.

**Kennzeichnung jeder Zahl:**
**[Code]** steht so im Repo (Konstante oder Asset, Fundstelle genannt) · **[Sim]** Sollwert einer EditMode-Simulation
(Testkonstante, Fundstelle genannt) · **[Rechnung]** von Hand aus [Code]-Werten gerechnet, mit denselben Formeln wie
`LogisticsBalance`. Nichts in diesem Dokument ist im Spiel gemessen.

**Hinweis:** Die [Rechnung]-Werte zu Feld B und zur gemischten Kette sind in `LogisticsBalanceTests.cs` als Tests
mit ± 2 % festgeschrieben. Der Test lief am 04.12.2026 im vollen EditMode-Lauf grün (649 / 649).

## 1. Rechenweg (Roboter über Ketten)

- **Kettenleistung** = Menge je Takt × 60 / Taktzeit; bei gemischten Stufen das kleinste Stück (Sender-Stufe jedes
  Knotens). `LogisticsBalance.ChainRate`, `BeamTiers.CubicMetresPerMinute`. [Code]
- **Durchsatz** eines Roboters an einer Kette = min(Roboter-Rohleistung, Kette). Die Orbitalkanone nimmt alles an (Kapsel
  oder Sofortverkauf, ENTSCHEIDUNGEN #362). `LogisticsBalance.Throughput`, Grenze als `LogisticsLimit` (Robot / Chain). [Code]
- **Räumzeit** = Volumen / Durchsatz + Umsetzen × 20 s. „Roboter frei“ = max(Volumen / Rohleistung,
  (Volumen − Puffer − Roboterpuffer) / Durchsatz) + Umsetzen. `LogisticsBalance.Clear`. Die Laufzeit eines Pakets
  durch die Kette (Plan: 8,5 s) ist **nicht** enthalten. [Code]
- **Kabine:** entfallen (#362, #364). Sie war bis 22.12.2026 der dritte Engpass (Abschnitt 8).
- **Kampagnenmodell, neue Regel (Plan 9.2):** Mit `CampaignModel.MachinesThroughChains = true` liefern Maschinen nur
  durch die Ketten des Akts: Automatik = min(Ketten × Stufenleistung, max(Ketten × 120, Maschinen)).
  Die Stufe je Akt folgt der Lizenz (Aufträge vor dem Akt, `CampaignModel.ChainTierOf`). Standard ist **aus**, weil
  die Korridortests (`CampaignModelTests`, `ProgressionBalanceTests`) die alte Regel „Ketten × 120 + Maschinen
  daneben“ festschreiben. `LogisticsBalance.ActComparisonTable` stellt beide Regeln gegenüber. [Code]

## 2. Strahlstufen Mk I–IV

Mk I kommt aus `TractorBeam.asset` (`BeamSettings`), Mk II–IV aus den Tabellen in `BeamTiers.cs`. Mk IV ist der
**Schwebeknoten** (ENTSCHEIDUNGEN #197): er sinkt nie und steht bis 12 m über dem Boden.

| | Mk I | Mk II | Mk III | Mk IV (Schwebeknoten) | Fundstelle |
|---|---|---|---|---|---|
| Menge je Takt | 1 m³ | 4 m³ | 16 m³ | 40 m³ | `BeamTiers.StepFactors` × `BeamChain.Lump` [Code] |
| Taktzeit | 0,5 s | 0,5 s | 0,5 s | 0,5 s | `TractorBeam.asset stepSeconds` [Code] |
| Förderleistung | 120 m³/min | 480 m³/min | 1 920 m³/min | 4 800 m³/min | `BeamTiers.CubicMetresPerMinute` [Rechnung; Mk IV gemessen 4 800 in `HoverNodePlayTests`] |
| Reichweite Knoten → Knoten | 8 m | 12 m | 16 m | 20 m | `range` / `NodeRanges` [Code] |
| Reichweite letzter Mast → Port/Sortierer/Puffer | 10 m | 13 m | 16 m | 20 m | `portRange` / `PortRanges` [Code] |
| Slots je Abschnitt | 4 | 4 | 4 | 4 | `slotsPerSegment` [Code] |
| Inhalt je Abschnitt | 4 m³ | 16 m³ | 64 m³ | 160 m³ | [Rechnung] |
| Trichter dieser Stufe | 6 m³ | 24 m³ | 96 m³ | 384 m³ | `hopperCubicMetres` / `HopperSizes` [Code] |
| Preis Mast / Trichter | 40 / 30 Cr | 160 / 120 Cr | 640 / 480 Cr | 2 560 / 1 920 Cr | `mastPrice`, `hopperPrice` / `MastPrices`, `HopperPrices` [Code] |
| Aufrüsten am Objekt (Differenz) | – | + 120 / + 90 Cr | + 480 / + 360 Cr (von Mk II) | + 1 920 / + 1 440 Cr (von Mk III) | `BeamTiers.UpgradePrice` [Code] |
| Lizenz (einmalig) | – (Strahl ab Stufe 1) | 600 Cr, ab Stufe 5 | 6 000 Cr, ab Stufe 9 | 40 000 Cr, ab Stufe 11 | `LicensePrices`, `LicenseContractCounts`, `unlockAfterContracts` [Code] |
| Schwebt (sinkt nie) | nein | nein | nein | ja, Anker 0–12 m über dem Boden | `BeamTiers.Hovers`, `HoverMaxHeight` [Code] |
| Masten insgesamt | 1 024 | | | | `maximumMasts`, `BuildingCatalog.MastLimit` [Code], #295 |

- **Mk IV, Begründung der Zahlen:** In Akt 5 liefert ein Großroboter rund 6 100 m³/min roh. Eine Mk-III-Kette deckt
  31 % davon, eine Mk-IV-Kette 79 %. 4 800 m³/min liegen unter den Großmaschinen von Akt 5 (6 000 m³/min), mehrere
  Ketten bleiben also sinnvoll. Preise und Trichter folgen dem Muster × 4; die Kosten je m³/min steigen (Senke im
  Spätspiel: 64 Knoten ≈ 164 000 Cr). Lizenz in der Liga des Rucksacks (25 000) und Uplinks U5 (120 000), alle ab Stufe 11.
- Die Lizenz Mk IV ändert die Baustufe für Trichter und Mast nicht über Mk III; Mk IV baut die eigene Karte
  „Schwebeknoten“. Mit **U** wechselt man nur zwischen Mk I–III. [Code `BeamNetwork.TryBuyLicense`, `BuildPlanner.CycleTier`]

- Ketten: eine je Port bzw. Endpunkt (Sortierer, Pufferlager). Ein Trichter nimmt nur das Material seines Ports;
  Endpunkt-Ketten nehmen jedes Programm-Material. In eine Kette zum Sortierer kommt von jedem Material nur so viel, wie er
  unterbringt (freier Container + Warteraum 200 m³, `BeamIntake`, `SorterRules.Room`). [Code `BeamNetwork`]
- Ein Mk-I-Mast direkt auf Mk III kostet am Objekt + 600 Cr (640 − 40), nicht + 480. [Code `UpgradePrice`]
- Seit Spielstand v30 (#353–#356) beginnt eine Kette an einem Mast direkt an der Quelle; der erste Mast kostet den
  Mastpreis und hat als Puffer das Trichtervolumen seiner Stufe (Tabelle oben). Ein einzelner Mast zwischen Quelle und Ziel
  liefert mit der Rate seiner Stufe. Der Sammeltrichter (Trichterpreis) nimmt nur Handeinwurf und Fahrzeugladung. Das
  Kettenlimit zählt nur Ketten mit Ziel; freie Ketten begrenzt die Mastzahl (1 024). Nichts verknüpft sich von selbst
  (#354). [Code `BeamBuild`, `BeamChain.HandOver`]

## 3. Trichtergrößen

| Stufe | Inhalt | Fundstelle |
|---|---|---|
| Mk I | 6 m³ | `TractorBeam.asset hopperCubicMetres` [Code] |
| Mk II | 24 m³ | `BeamTiers.HopperSizes[1]` [Code] |
| Mk III | 96 m³ | `BeamTiers.HopperSizes[2]` [Code] |
| Mk IV | 384 m³ | `BeamTiers.HopperSizes[3]` [Code] |

Mk II–IV fallen nie unter Mk I (`Math.Max` in `HopperCubicMetres`). [Code]

## 4. Robotertypen

`RobotCatalog.Precision`, `RobotCatalog.Sweeper`, `RobotCatalog.Giant`; die stehenden Präzisionsroboter nutzen
`RobotCatalog.From(DrillRobot.asset)` mit denselben Werten. Limits je Depotstufe auch in `DepotRules`.

| | Präzisionsroboter | Flächenräumer | Großroboter |
|---|---|---|---|
| Zone Standard (Breite an der Oberfläche, Tiefe) | rund 8 m, 16 m tief (2 × 2 Felder) [Code] | rund 31 m, 8 m tief (8 × 8 Felder) [Code] | rund 61 m, 32 m tief (16 × 16 Felder) [Code] |
| Größen wählbar | eine [Code] | rund 15 / 31 m (4 / 8 Felder) [Code] | rund 31 / 61 m (8 / 16 Felder) [Code] |
| Tiefen wählbar | 8 / 16 / 32 m / unbegrenzt [Code] | 4 / 8 / 16 m / unbegrenzt [Code] | 16 / 32 / 64 m / unbegrenzt [Code] |
| Schalen / Takt | 1 m dick; Arbeitszeit nach Volumen (`SecondsPerCubicMetre`), leere Stücke ohne Pause [Code] | 2 m dick, Takt ebenso [Code] | 4 m dick, Takt ebenso [Code] |
| Rohleistung (gleiche Härte) | 240 m³/min (`PrecisionRate`) [Code] | 900 m³/min (`SweeperRate`) [Code] | 6 100 m³/min (`GiantRate`, Rechenwert, im Spiel nicht gemessen) [Code] |
| Puffer | 48 m³ [Code] | 80 m³ [Code] | 600 m³ [Code] |
| Weiterarbeiten ab freiem Platz | 12 m³ [Code] | 20 m³ [Code] | 200 m³ [Code] |
| Entladereichweite (seitlich ab Zonenrand) | 7 m [Code] | 12 m [Code] | 16 m [Code] |
| Härte ohne / mit Depot St. 2 | H2 / H4 [Code] | H2 / H4 [Code] | H3 / H4; Untergrenzen gelten für alle: H3 ab Stufe 7 (dann kommt auch der Großroboter), H4 ab 8 [Code] |
| Materialfilter | ja [Code] | nein [Code] | nein [Code] |
| Preis | 300 Cr [Code] | 600 Cr [Code] | 3 000 Cr [Code] |
| Freischaltung | Stufe 6 [Code] | Stufe 6, braucht Depot [Code] | Stufe 7 [Code] |
| Limit ohne / Depot St. 1 / St. 2 | 1 / 3 / 5 (erster Präzisionsroboter mitgezählt) [Code] | 0 / 2 / 4 [Code] | 6 / 6 / 6 [Code] |

- Der Puffer steht als Roboterkiste neben der Zone (#237). Er wird nur auf drei Wegen leer: verknüpfte Kette, deren erster Mast
  (oder alter Trichter) in 12 m steht, E am Roboter (Rucksack), Rückbau. Ein Roboter lädt nicht von selbst in Lager oder Trichter. [Code `RobotBoxSource`]
- Volle Kiste: Der Roboter wartet. Material ohne Abnehmer bleibt in der Kiste, es entsteht keine Frachtkapsel. [Code]

## 5. Gebäudekatalog

`BuildingCatalog.cs`. Rasterzelle 2 m (`SurfaceGrid.CellSize`). Preise und „ab“ (gefeuerte Kanonenstufen; Stand der Tabellen: 24.12.2026, Schwellen geändert am 31.12.2026: Großroboter, Hangar, Möbel) je
Ausbaustufe getrennt durch „/“. Alle Werte [Code]. Ausbaustufen brauchen dazu eine einmalige Lizenz an der Station (4-facher Stufenpreis).

| Gebäude | Zellen (m) | Hang / Fundament / Freiraum | Preis je Stufe | ab | Limit | Speicher / Wirkung |
|---|---|---|---|---|---|---|
| Werkstatt | 4 × 5 (8 × 10) + Ausfahrt 4 × 3 | 15° / 2,5 m / 6 m | 120 | 4 | 2 | Fertigungsaufträge (Abschnitt 6) |
| Vermessung | 2 × 2 (4 × 4) | 22° / 1,6 m / 4 m | 350 / 2 500 | 6 / 9 | 2 | Suchradius 40 / 64 m (`SurveyFinds`) |
| Pufferlager | 2 × 2 (4 × 4) | 22° / 1,6 m / 4 m | 250 / 1 500 / 9 000 | 6 / 8 / 10 | 16 (#298) | 400 / 1 600 / 6 400 m³, Annahme 12 m, 1/2/3 Ein- und 1/2/2 Ausgänge |
| Materialsilo (#298) | 2 × 2 (4 × 4) | 20° / 1,8 m / 10 m | 400 / 2 400 / 14 000 | 6 / 9 / 11 | 12 | 1 600 / 6 400 / 25 600 m³, ein Material, 2 Ein- und 1/2/2 Ausgänge |
| Industrie-Großlager (#298) | 4 × 4 (8 × 8) | 18° / 2,4 m / 10 m | 60 000 / 250 000 | 11 / 12 | 3 | 40 000 / 160 000 m³, 4 Ein- und 4 Ausgänge |
| Feld-Teleporter | 2 × 2 (4 × 4) | 20° / 1,8 m / 30 m | 500 | 4 | 1, ab Stufe 9: 2 | – |
| Roboterdepot | 3 × 3 (6 × 6) | 20° / 2 m / 4 m | 400 / 4 000 | 4 / 8 | 1 | Limits und Härte (Abschnitt 4) |
| Pumpwerk | 2 × 2 (4 × 4) | 22° / 1,6 m / 4 m | 300 / 1 200 | 5 / 9 | 1 | Pumptakt 1,5 s → 1,0 / 0,6 s (40 → 60 / 100 m³/min) |
| Sortierer | 2 × 2 (4 × 4) | 22° / 1,6 m / 4 m | 600 | 6 | 8 | ein Eingang, drei Auslässe mit Filter, Anteil, Vorrang, Nach Platz, Überlauf oder Rest (#238, #299), je Auslass eine Höchstmenge; Warteraum 200 m³ je Material |
| Zusammenführer | 2 × 2 (4 × 4) | 22° / 1,6 m / 4 m | 300 / 1 800 | 6 / 8 | 16 | vier Eingänge, ein Auslass (#238), gleichmäßig, nach Vorrang oder Anteil (#299); 40 / 160 m³ |
| Kugeltank | 2 × 2 (4 × 4) | 22° / 1,6 m / 6 m | 200 / 1 500 | 3 / 5 | – | nur Wasser, 500 / 2 500 m³ (#239) |
| Drohnensender | 3 × 3 (6 × 6) | 20° / 1,6 m / 8 m | 1 500 / 6 000 / 18 000 | 8 / 10 / 11 | 6 | 80 / 240 / 480 m³ (#240) |
| Drohnenempfänger | 3 × 3 (6 × 6) | 20° / 1,6 m / 8 m | 1 000 / 4 000 / 12 000 | 8 / 10 / 11 | 6 | 120 / 400 / 800 m³ (#240) |
| Drohnenhangar | 3 × 3 (6 × 6) | 20° / 2 m / 30 m | 6 000 / 40 000 / 150 000 | 10 / 11 / 12 | 2 | Abschnitt 7 |

Geräte (kein Raster): Trichter 1,8 × 1,8 m (30 / 120 / 480 Cr, ab 1 / 5 / 9), Mast 1 × 1 m (40 / 160 / 640 Cr,
ab 1 / 5 / 9), Präzisionsroboter 1,4 × 1,6 m (300 Cr, ab 6), Flächenräumer 3 × 3 m (600 Cr, ab 6), Großroboter
7 × 7 m (3 000 Cr, ab 7), Uferpumpe 2,2 × 2,2 m (60 Cr, ab 3; zweite ab 4, dritte ab 9). [Code] Möbel und Bauteile: `PROGRESSION.md` §4.6.

- Pumptakt-Basis 1,5 s aus `WaterAndPump.asset pumpSeconds`; Pumpwerk-Stufen aus `PumpHubRules.Seconds`. [Code]
- Höchstens 256 Gebäude im Spielstand (`BuildingLedger.MaxBuildings`). [Code]
- Grenzwerte, die der Plan nicht festlegt (Werkstatt 2, Vermessung 2, Puffer 8, Depot 1, Pumpwerk 1), sind im Code
  als Annahme markiert (`BuildingCatalog`, Kommentar). [Code]

## 6. Fertigungsaufträge (Werkstatt)

`VehicleOrders.Duration`: Bauzeit = 0,75 s + 0,25 s je 1 000 Cr Preis, höchstens 8 s (`BaseSeconds`,
`SecondsPerThousandCredits`, `MaxSeconds`). [Code] Bei blockiertem Ausgabeplatz wird alle 0,5 s neu geprüft
(`RetrySeconds`). [Code] Am Stationsbank-Schalter ist die Bauzeit 0. [Code]

Beispiele [Rechnung]: Schwebe-Bike 150 Cr → 0,79 s · 6 000 Cr → 2,25 s · ab 29 000 Cr → 8 s (Obergrenze).

## 7. Hangar und Drohnen

`HangarTiers.cs`, `DroneSettings.cs`.

| Hangarstufe | Drohnen | Suchradius | Flug | Abbau je Drohne | Puffer | Härte | Preis | ab Stufe |
|---|---|---|---|---|---|---|---|---|
| 1 | 2 | 200 m | 14 m/s | 90 m³/min | 30 m³ | H3 | 6 000 Cr | 10 |
| 2 | 4 | 400 m | 20 m/s | 240 m³/min | 80 m³ | H4 | 40 000 Cr | 11 |
| 3 | 6 | planetweit | 28 m/s | 600 m³/min | 200 m³ | H5 | 150 000 Cr | 12 |

Alle Werte [Code]. Flottenlimit 2 Hangars (`HangarTiers.MaxHangars`) → höchstens 12 Drohnen, 12 × 600 =
7 200 m³/min [Rechnung]. Regeln [Code]: Reiseflughöhe 10 m über dem höchsten Gelände der Route, Schwebehöhe 3 m,
eine Drohne je angefangene 500 m³ eines Ziels, neues Ziel spätestens alle 2 s, Übergabe in die Annahme mit dem
2-Fachen der Abbaurate, „unerreichbar“ 60 s, verdoppelt bis 600 s, sechs Anflugrichtungen.

## 8. Kabinenleistung je Akt (abgelöst)

> **Abgelöst durch die Orbitalkanone (ENTSCHEIDUNGEN #362 ff.):** Es gibt keine Kabine und keine Durchsatzgrenze der Anlage
> mehr, und der Logistikfaktor vergrößert keinen Container (#364). Die Tabelle bleibt nur als Vergleich stehen.

Logistikfaktor nach Stufen 0 / 2 / 5 / 7 / 9 / 11 (bis 24.12.2026 nach Aufträgen 0 / 4 / 6 / 9 / 12 / 15): 1 / 4 / 10 / 25 / 100 / 250 (`LogisticsTiers.Steps`) [Code].
Kabine 10 Fahrten/min (2 × 3 s). Containergrößen aus
`ScriptableObjects/Materials/*.asset containerCubicMetres` [Code]: Erde 20, Stein 12, Eisen 4, Kupfer 5 m³.

| m³/min | Akt 1 | Akt 2 | Akt 3 | Akt 4 | Akt 5 | Akt 6 |
|---|---|---|---|---|---|---|
| Erde (20 m³) | 200 | 800 | 2 000 | 5 000 | 20 000 | 50 000 |
| Stein (12 m³) | 120 | 480 | 1 200 | 3 000 | 12 000 | 30 000 |
| Eisen (4 m³) | 40 | 160 | 400 | 1 000 | 4 000 | 10 000 |
| Kupfer (5 m³) | 50 | 200 | 500 | 1 250 | 5 000 | 12 500 |

Alle Tabellenwerte [Rechnung]. Die Kabine wurde von allen Materialien geteilt.

## 9. Rechenbeispiele des Plans, nachgerechnet

### 9.1 Plan 5.2, Feld A · Erztasche 8 × 8 × 4 m (96 m³ Eisen, 160 m³ Stein)

Ohne Paketlaufzeit (Modell), in Klammern mit den 8,5 s Laufzeit des Plans.

| Lösung | begrenzt durch | Räumzeit Modell | Plan | Bewertung |
|---|---|---|---|---|
| Präzision, Filter Eisen, Mk I, Akt 1 | Kette 120 | 96 / 120 = 0,80 min (0,94) | ≈ 2,5 min | **schneller als der Plan:** er rechnete mit der Kabine (Eisen 40 m³/min) [Rechnung] |
| Präzision ohne Filter, 2 Ketten Mk I | Kette Stein 120 | 160 / 120 = 1,33 min (1,47) | ≈ 3,9 min | **schneller als der Plan:** wie oben, Kabine geteilt [Rechnung] |
| Dasselbe Akt 3, Filter, Mk II | Roboter 240 | 0,40 min = 24 s (32,5 s) | ≈ 33 s | stimmt [Rechnung] |

Kosten der dritten Zeile [Code, Roboter seit 24.12.2026 300 statt 80 Cr]: Roboter 300 Cr, Trichter Mk II 120 Cr, 3 Masten Mk II 480 Cr, Lizenz Mk II 600 Cr.

### 9.2 Plan 5.2, Feld B · Abraumfeld 32 × 32 × 2 m = 2 048 m³ Erde (Akt 2)

| Lösung | begrenzt durch | Räumzeit | Plan | Bewertung |
|---|---|---|---|---|
| Präzision 8 × 8 × 2, 16-mal umsetzen (20 s), Mk I | Kette 120 | 17,07 + 5,33 = **22,4 min** | 22,4 min | stimmt [Rechnung, Test] |
| Präzision, 16-mal umsetzen, Mk II | Roboter 240 | 8,53 + 5,33 = **13,87 min** | 13,8 min | stimmt im Rahmen ± 2 % [Rechnung, Test] |
| Flächenräumer, Mk I | Kette 120 | **17,07 min** | 17,1 min | stimmt [Rechnung, Test] |
| Flächenräumer, Mk I + Pufferlager 400 m³ | Kette 120 | geliefert 17,07 min, Roboter frei nach (2 048 − 400 − 80) / 120 = **13,07 min** | 17,1 / 13,1 min | stimmt [Rechnung, Test] |
| Flächenräumer, Mk II | Kette 480 | **4,27 min** | 4,3 min | stimmt [Rechnung, Test] |
| Flächenräumer, Mk III (erst ab Stufe 9) | Roboter 900 | **2,28 min** | 2,3 min | stimmt [Rechnung, Test] |

- **Mk III auf Feld B:** Die frühere Grenze durch die Kabine (Erde 800 m³/min, 2,56 min) ist entfallen. Mk III gibt es erst
  ab Stufe 9 (Akt 4); in Akt 3 begrenzt also die beste lizenzierte Kette (Mk II, 480 m³/min, 4,27 min).
  [Code `LicenseContractCounts`, Test]
- Der Flächenräumer braucht ein Depot (ab Stufe 4) und ist ab Stufe 6 frei, also in Akt 3. [Code]

### 9.3 Plan 6.3 · gemischte Kette Mk III → Mk I → Mk II (Port Stein, Akt 4)

Quelle: Flächenräumer 900 m³/min, Puffer 80 m³.

| Stück | Sender-Stufe | kann | läuft | Auslastung |
|---|---|---|---|---|
| Abschnitt 1: Trichter → Mast 1 | Mk III | 1 920 | 120 | Rückstau |
| Abschnitt 2: Mast 1 → Mast 2 | **Mk I** | **120** | 120 | **100 %, Engpass Knoten 1** |
| Abgabe: Mast 2 → Port | Mk II | 480 | 120 | 25 % |

- Kettenleistung 120 m³/min, Engpass Knoten 1 (Mk I) [Rechnung; `BeamTierTests`, `LogisticsBalanceTests`].
- Roboter arbeitet mit 120 / 900 = **13,3 %** [Rechnung].
- Trichter (96 m³) voll nach **11,5 s**, Roboterpuffer (80 m³) voll („voll (Rückstau)“) nach **17,5 s**
  [Sim `BeamTierTests.HopperFullSeconds`, `SourceFullSeconds`, Takt für Takt nachgezählt]. **Abweichung:** Der Plan
  schätzt ≈ 16 s.
- Rückstau im Endzustand: Trichter 96 m³ + Mk-III-Abschnitt 48–64 m³ = 144–160 m³ [Sim `BeamTierTests`]. Das
  Anzeigebeispiel des Plans („Rückstau 136 m³“) ist nur ein Textbeispiel.
- Abhilfe 1: Mast 1 auf Mk II (+ 120 Cr) → 480 m³/min, Roboter bei **53,3 %** [Rechnung, Test].
- Abhilfe 2: alle Knoten Mk III → 1 920 ≥ 900, begrenzt durch den Roboter (900 m³/min) [Rechnung, Test]. **Abweichung
  bei den Kosten:** Mast 1 (Mk I) → Mk III kostet + 600 Cr, Mast 2 (Mk II) → Mk III + 480 Cr; der Plan nennt
  + 480 je Mast. [Code `UpgradePrice`]

## 10. Kampagnenmodell: Roboter über Ketten (Küstenwelt, solo)

> Tabelle nach dem Modell mit sechs Akten (bis 24.12.2026). `CoastWorld` rechnet jetzt je Stufe; Durchsätze in `PROGRESSION.md` §7.

Automatik je Akt in m³/min, Stufe nach Lizenz (Aufträge vor dem Akt: 0 / 4 / 6 / 9 / 12 / 15). Alle Werte [Rechnung]
aus den Aktdaten von `CampaignModel.CoastWorld` (Ketten, Maschinen) und den Formeln aus Abschnitt 1.

| Akt | Ketten | Stufe | Kettenkapazität | Maschinen | alte Regel (daneben) | neue Regel (durch) |
|---|---|---|---|---|---|---|
| 1 | 0 | Mk I | 0 | 0 | 0 | 0 |
| 2 | 1 | Mk II | 480 | 0 | 120 | 120 |
| 3 | 3 | Mk II | 1 440 | 600 | 960 | **600** |
| 4 | 5 | Mk III | 9 600 | 2 400 | 3 000 | **2 400** |
| 5 | 8 | Mk IV | 38 400 | 6 000 | 6 960 | **6 000** |
| 6 | 8 | Mk IV | 38 400 | 9 000 | 9 960 | **9 000** |

- Die neue Regel ist **opt-in** (`MachinesThroughChains`), weil die bestehenden Korridortests die alte Summe
  festschreiben. Mit der neuen Regel sinkt die Automatik in Akt 3–6 um 360–960 m³/min. Ob das die Aktdauern und
  damit die Korridore in `PROGRESSION.md` verschiebt, ist nicht nachgerechnet; das Orbit-direkt der
  Akte 5–6 bleibt unverändert.
- Ein Akt kann seine Stufe festlegen (`ActPlan.ChainTier`, Standard −1 = nach Lizenz). [Code]
- Seit Mk IV (05.12.2026) laufen die Akte 5 und 6 nach Lizenz mit Mk IV; die Automatik ändert sich nicht, weil dort die
  Maschinen begrenzen, nicht die Ketten. [Rechnung, `LogisticsBalanceTests`]

## 11. Offene Punkte

- Paketlaufzeit in der Kette fehlt im Modell (Feld A: + 8,5 s laut Plan).
- Die Großroboter-Rohleistung 6 100 m³/min ist ein Rechenwert; der Industrie-Benchmark
  (`-ph-benchmark-industrie`, `Core/IndustryScenario.cs`) gibt den Status der Roboter aus, misst aber keine Rohleistung.
- Die Tabellen dieses Dokuments sind von Hand gerechnet; die zugehörigen EditMode-Tests (`LogisticsBalanceTests`,
  `BeamTierTests`, `AcceptanceEditTests.T05`) liefen am 04.12.2026 grün.

## 12. Verknüpfte Logistik (12.12.2026, Spielstand v24)

Werte aus dem Code (`MergerRules`, `SorterRules`, `CourierRules`, `BuildingCatalog`, `RobotBox`); Begründung je Zeile.

| Element | Werte | Begründung |
| --- | --- | --- |
| Kette | bis 8 Quellen, genau 1 Ziel | 8 reicht für einen Robotergürtel mit Lagern; ein Ziel hält Rückstau und Anzeige eindeutig. Vereinen nur per Zusammenführer, Aufteilen nur per Sortierer (Nutzerwunsch). |
| Roboterkiste | Größe = bisheriger Robotertrichter, Reichweite zur Kette 12 m, höchstens 24 m neben der Zone | Kein neuer Speicher, also keine neue Bilanzzeile; 12 m wie Pufferlager. |
| Zusammenführer | 2 × 2 Zellen, Lager 40 / 160 m³, 300 / 1 800 Credits, ab Stufe 6 / 8, Limit 12, bis 4 Eingänge | Kleiner Puffer: er soll vereinen, nicht lagern. 4 Eingänge = eine Seite je Richtung. |
| Sortierer | 1 Eingang, 3 Auslässe A/B/C, Anteile in 2-m³-Schritten, Wartemenge 200 m³ | Drei Auslässe decken „Filter / Rest / Überlauf“ und 50/50-Teilungen ab; ein Auslass, der 1,5 s nicht fragt, zählt nicht mit, damit ein voller Ausgang nicht alles stoppt (Voreinstellung, umstellbar auf „andere warten“, #299). |
| Drohnensender | 3 × 3 Zellen, Lager 80 / 240 / 480 m³, 1 / 2 / 3 Drohnen, 20 / 30 / 40 m³ je Flug, 22 m/s, 1 500 / 6 000 / 18 000 Credits, ab Stufe 8 / 10 / 11, Limit 6 | Bei 22 m/s und 5 s am Deck (seit #639, vorher 2 s) braucht ein Flug über 1 km rund 100 s hin und zurück; Stufe 3 trägt damit etwa 70 m³/min, weniger als eine Mk-II-Kette (480 m³/min). Drohnen sind für Entfernung, Ketten für Masse. |
| Drohnenempfänger | 3 × 3 Zellen, Lager 120 / 400 / 800 m³, 1 000 / 4 000 / 12 000 Credits, ab Stufe 8 / 10 / 11, Limit 6 | Größer als der Sender, damit Ankünfte bei kurzem Rückstau der abgehenden Kette nicht warten. |
| Wasserstrahl | Stufen, Preise und Lizenz der Traktorstrahlen; Pumpe/Tank → Saugmast 12 m, Schwimmpumpe 64 m | Keine zweite Lizenzleiter; 64 m wie die frühere Schwimmpumpen-Übergabe. |
| Wasseranschluss | 1 je Kanone; Wasser füllt die Kapsel einer Wasserstufe, sonst wird es sofort verkauft (#366, vorher „kein Container“ #239) | Nutzerwunsch („geht sofort weg“) gilt weiter für alles, was die Stufe nicht braucht. |

**Ein Deck, 5 s (01.01.2027, #639).** Laden und Entladen dauern je 5 s statt 2 s, damit man sie sieht, und auf einem Deck
steht nur eine Drohne. Gerechnet aus `CourierRules` (Runde = 2 × Flug + 10 s, Flug = Strecke + 2 × 18 m Steigen bei 22 m/s):

| Strecke | Runde je Drohne | Stufe 1 (1 × 20 m³) | Stufe 2 (2 × 30 m³) | Stufe 3 (3 × 40 m³) | vorher Stufe 3 |
| --- | --- | --- | --- | --- | --- |
| 100 m | 22 s | 54 m³/min | 161 m³/min | 322 m³/min | 440 m³/min |
| 300 m | 41 s | 30 m³/min | 89 m³/min | 178 m³/min | 208 m³/min |
| 1 000 m | 104 s | 12 m³/min | 35 m³/min | 69 m³/min | 73 m³/min |

Das eine Deck begrenzt erst unter rund 50 m Strecke (drei Drohnen brauchen 15 s Ladezeit je Runde); ein Empfänger, den
mehrere Sender anfliegen, nimmt höchstens eine Ladung je 5 s an (bei 40 m³ also 480 m³/min), die übrigen warten in der
Säule über dem Deck. Auf kurzen Strecken trägt die Drohne damit rund ein Viertel weniger als vorher; dort ist die Kette
ohnehin das Mittel der Wahl. Preise, Lager und Freischaltung bleiben.

Nicht gemessen: echter Durchsatz der Kurierdrohnen im Spiel und Bildrate mit vielen Drohnen (Industriehof-Sonde).

## 13. Logistiknetz (Phase 10, 22.12.2026, Spielstand v29)

Tabellen als Code in `Progression/Balancing/NetworkBalance`; `NetworkBalanceTests` gleicht sie mit Katalog und Regeln ab.
Entscheidung `ENTSCHEIDUNGEN.md` #307.

| Gebäude | Volumen je Stufe (m³) | Preis (Credits) | ab Stufe | Begründung |
| --- | --- | --- | --- | --- |
| Pufferlager | 400 / 1 600 / 6 400 | 250 / 1 500 / 9 000 | 6 / 8 / 10 | Bestand; Grenze 16 |
| Silo | 1 600 / 6 400 / 25 600 | 400 / 2 400 / 14 000 | 6 / 9 / 11 | Vierfaches Volumen für den 1,6-fachen Preis: Sortieren lohnt sich |
| Großlager | 40 000 / 160 000 | 60 000 / 250 000 | 11 / 12 | Nimmt ganze Fahrzeugladungen auf |
| Frachtdock | 2 000 / 8 000 / 30 000 | 1 200 / 9 000 / 60 000 | 8 / 10 / 11 | Puffer = größte Fahrzeugladung der Zeit |
| Sammelstation | 240 / 1 000 / 4 000 | 2 000 / 12 000 / 50 000 | 8 / 10 / 11 | Platz für 12 / 20 / 36 Drohnenladungen |

**Frachtdock:** Es lädt 40 / 150 / 500 m³/s um. Die größte Fahrzeugladung seiner Zeit (2 000 / 8 000 / 30 000 m³) ist damit in
50 / 53 / 60 s umgeladen. Der Plan verlangt 40 bis 60 s, damit ein Fahrzeug kurz hält und nicht steht.

**Sammelstation:** 3 / 4 / 6 Drohnen tragen je Flug 20 / 50 / 110 m³, fliegen 12 / 16 / 22 m/s und docken 2 / 1,5 / 1 s an. Eine
Runde dauert 2 · Weg / v + 4 · 10 m / v + 2 · Andocken; die Drohnen steigen an beiden Enden auf 10 m und sinken wieder.

| Stufe | Radius | Modell bei ⅔ Radius | Messung (1/60 s, sechs Kisten im Ring) | Tabelle |
| --- | --- | --- | --- | --- |
| I | 40 m | ≈ 300 m³/min | 285 m³/min | 300 |
| II | 70 m | ≈ 1 050 m³/min | 1 000 m³/min | 1 050 |
| III | 110 m | ≈ 3 700 m³/min | 3 630 m³/min | 3 700 |

Der Plan nannte 360 / 1 200 / 4 200 m³/min und rechnete nur einen Aufstieg je Weg. Die Spielwerte bleiben, die Tabelle folgt der
Messung. Damit liefert jede Stufe weniger als die Ketten des Akts, in dem es sie gibt (480 / 1 440 / 9 600 m³/min):
Drohnen räumen Kisten, die Ketten tragen die Masse.

**Ketten je Port (E3):** 1 / 1 / 2 / 2 / 3 / 4 nach Logistikstufe (`LogisticsTiers.LinesPerPort`). Die Obergrenze eines Ports
ist Ketten × Kettenleistung der lizenzierten Stufe: ab Stufe 11 vier Ketten Mk IV zu je 4 800 m³/min,
zusammen 19 200 m³/min.

**E4 (Mk V):** nicht nötig. Ein einziger Port trägt in jedem Akt die Großmaschinen des Modells: Akt 3 960 zu 600, Akt 4 3 840 zu
2 400, Akt 5 14 400 zu 6 000, Akt 6 19 200 zu 9 000 m³/min (`NetworkBalance.PortShareOfMachines`). Die Masse des Endspiels liefern
Leviathan und Direktlieferungen. Der frühere Vergleich mit der Steinkabine ist entfallen (#362).

Nicht gemessen: Durchsatz eines Großlagers mit vier vollen Eingängen und Bildzeit mit mehreren Sammelstationen und vielen
Drohnen im Endspiel.
