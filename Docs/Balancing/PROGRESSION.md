# Progression · Spielerweg, Stufen und Durchsatz

Stand 03.12.2026, Branch `feature/gameplay-progression`. Grundlage ist der freigegebene Plan „Gameplay, Abbau und
Progression“ (Abschnitte 3 und 4). Dieses Dokument ist die maßgebliche Stelle für alle Stufentabellen;
`KAMPAGNE.md`, `DURCHSATZ.md` und `AUSRUESTUNG.md` verweisen hierher.

Code: `Assets/_Game/Progression/Balancing/CampaignModel.cs` (Kampagnenmodell),
`Assets/_Game/Progression/Balancing/ProgressionBalance.cs` (Zielwerte, Vertragsboden, erster Kauf, Härtewege).
Tests: `Tests/EditMode/ProgressionBalanceTests.cs`, `CampaignModelTests.cs`, `LogisticsTierTests.cs`.

**Kennzeichnung jeder Zahl:**
**[Code]** steht so im Repo (Asset oder Quelltext) · **[gemessen]** aus einem Messbericht unter `Docs/Reports` ·
**[Sim]** mit den Formeln des Kampagnenmodells gerechnet · **[Ziel]** Vorgabe des Plans, im Code noch nicht oder nicht
vollständig umgesetzt.

**Hinweis zu den [Sim]-Werten:** Die Tabellen in diesem Dokument sind von Hand mit genau den Formeln aus
`CampaignModel` gerechnet. Die EditMode-Tests sind bei Abfassung **nicht gelaufen**. Maßgeblich sind die Tabellen, die
die Tests schreiben, wenn `PLANET_HARVEST_BALANCING_REPORT` auf einen Ordner zeigt (`PROGRESSION_KAMPAGNE.md`,
`PROGRESSION_RECHENBEISPIELE.md`, `KAMPAGNE_KUESTENWELT.md`). Weichen sie ab, gelten die geschriebenen Tabellen.

**Stand 22.12.2026 (Orbitalkanone, ENTSCHEIDUNGEN #362 ff.):** Die Kabine ist als Engpass entfallen, Stufenmaterial zahlt erst mit
dem Schuss. Die Modellwerte in den Abschnitten 2, 3, 6, 7 und 9 sind mit dem geänderten `CampaignModel` neu berechnet.

## 1. Rechenweg

- **Rucksack-Rundlauf eines Spielers** (ohne Uplink): Füllzeit = Kapazität C / Rohrate R des Werkzeugs der Phase;
  Runde = C/R + 2d/v + 1,55 s Abladen; Lieferung = C / Runde. [Sim]
- **Mit Uplink U** (m³/s, `PackUplink`): Hält der Uplink mit (R ≤ U), liefert der Spieler R. Sonst das Bessere aus
  „stehen“ (U) und „pendeln“ (R·C / (C + (R − U)·T), T = 2d/v + 1,55 s). Pendeln lohnt, wenn C > U·T. [Sim]
- **Akt:** Durchsatz = Spieler × Lieferung + Ketten × 120 m³/min + Großmaschinen + Orbit-direkt, begrenzt durch das
  Terrain-Budget. Die Orbitalkanone nimmt ohne Grenze an [Code].
- **Mehrere Spieler:** Lieferung × Spielerzahl; Suchen/Bauen ÷ (1 + 0,5 × weitere Spieler); Maschinenleistung
  × (1 + 0,5 × weitere Spieler). **„Zu viert“ ist eine Modellrechnung:** Das Spiel hat einen Host und einen Gast
  (`Core/ExpeditionCrew.cs`); vier Spieler lassen sich nicht messen.
- **Vertragsboden:** Volumen-Credits der Mindestmengen (je Material auf die kumulierte Menge, abgerundet wie
  `MaterialSpec.CreditsFor`) plus Boni der erfüllten Aufträge, ohne Abraum. [Code, aus dem Auftrags-Asset gerechnet]
- **Meilensteine:** Auftrag n gilt nach n/Akt-Aufträgen der Akt-Dauer als erfüllt (gleichmäßig verteilt), plus
  1 min Weg zur Station (Teleport, Kauf). Die ersten beiden Meilensteine sind **aktive** Minuten ohne Einführung.

## 2. Die ersten zehn Minuten (solo, aktive Zeit)

| Zeit | Was passiert | Guthaben | Herkunft |
|---|---|---|---|
| 0:00 | Landung. Ein Klick setzt einen 1-m³-Einstich; Halten wiederholt nicht. | 0 | [Ziel] |
| ≈ 0:30–0:55 | 24 Klicks bei 50 Klicks/min, Rucksack voll (24 m³) | 0 | [Sim] 28,8 s Füllzeit |
| ≈ 0:50–1:15 | Abladen: 12 m³ Stein füllen die Kapsel, 6 m³ darüber werden sofort verkauft | +15 | [Code] Stein 2,5 Cr/m³, Kapsel 12 m³ |
| ≈ 1:50 | Station, Bank: **Handbohrer Stufe 1 (15 Cr)** | 0 | [Sim] 1,8 min; Preis [Ziel] |
| 3–6 | Landevertrag gefeuert (20 Erde + 12 Stein): 50 Cr Volumen + 10 Bonus mit der Ankunft des Schusses | ≈ 60 | [Code] |
| ≈ 4,1 | Trichtergrube bis 4 m: erste Sperre „Sedimentfels · Härte 2“ | – | [Sim] Kegel 45°, 67 m³ |
| 4–8 | Handbohrer Stufe 2 (40 Cr) oder Laserpickel (25 Cr, H2) | – | [Ziel] |
| 6–10 | Rucksack 32 m³ (20 Cr) | – | [Code] |

Modell für den ersten Kauf [Sim]: 18 m³ / 21,9 m³/min (Akt-1-Lieferung, 71 m Weg) + 1 min Station = **1,8 min**. Nah an der
Basis (25 m) liefert ein Spieler 33,6 m³/min [Sim]; dann wären es 1,5 min. Zwei Wege führen zum Geld
(`ProgressionBalance.FirstPurchase`, es gilt das kleinere Volumen):

- **Überschuss (gilt für das ausgelieferte Programm):** 12 m³ Stein füllen die Kapsel, 6 m³ werden sofort verkauft = 15 Cr.
- **Schuss:** die ganze erste Stufe, 32 m³ = 60 Cr, dazu die Zeit für Lader und Flug (`EarthFreight.StageLaunchSeconds`).

Das Modell nimmt an, dass man gezielt Stein abbaut. Wer nur Erde bringt, braucht 35 m³ oder feuert die Stufe.

## 3. Meilensteine (Küstenwelt r 340 m)

„Plan“ = Zeitkorridor aus Plan Abschnitt 4 [Ziel]. „Modell“ = `CampaignModel.CoastWorld` mit dem geplanten
Leviathan-Tempo [Sim]. Vertragsboden [Code] aus dem Auftrags-Asset; Modell-Credits [Sim] enthalten den Abraum.

| Meilenstein | ab Auftrag | Kosten Cr | Vertragsboden Cr | Modell-Credits | Plan solo | Modell solo | Plan zu viert | Modell zu viert |
|---|---|---|---|---|---|---|---|---|
| Erster Kauf: Handbohrer St. 1 | – | 15 [Ziel] | 15 (Überschuss Stein) | 15 | 1,5–3 min aktiv | 1,8 min | gleich | 1,8 min |
| Erste gesperrte Schicht (S2) | – | 25 Laserpickel [Ziel] | 60 | 60 | 4–10 min | 4,1 min | gleich | 4,1 min |
| Erstes Dauersaugen: Saugrüssel | 2 | 90 [Ziel] | 150 | 408 | 20–45 min | 40,5 min | 15–25 min | 18,8 min |
| Erste größere Maschine: Bohrroboter | 3 | 80 [Code] | 240 | 612 | – | 60,2 min | – | 27,7 min |
| Automatischer Transfer: Uplink U1 | 3 | 350 [Code] | 240 | 612 | 50–80 min | 60,2 min | 30–45 min | 27,7 min |
| Härte 3: Plasmabohrer | 5 | 220 [Ziel] | 654 | 8 224 | 1,5–2,5 h | 2,38 h | 1–1,5 h | 1,03 h |
| Rampe: Riesenbohrer St. 1 | 6 | 900 + 1 800 [Ziel] | 891 | 15 632 | ≈ 3,5 h | 3,42 h | ≈ 1,5 h | 1,45 h |
| Tagebau: Schaufelradbagger | 8 | 6 000 [Ziel] | 1 216 | 159 249 | 6–8 h | **5,69 h** | 3,5–4,5 h | **2,36 h** |
| Härte 4 (Gold, Alien): Plasmabohrer St. 3 | 9 | 1 370 [Ziel] | 1 662 | 231 057 | ≈ 7–8 h | 6,82 h | ≈ 4 h | **2,81 h** |
| Finale (99,5 % entfernt) | 18 | – | 2 548 182 | – | 23–28 h | **22,1 h** | 15–20 h | **12,8 h** |
| Finale, Leviathan wie gemessen (QA-008) | 18 | – | – | – | ≈ 27,7 h | 26,8 h | – | 17,1 h |

Fett = außerhalb des Plankorridors. Die Abweichungen und ihre Ursachen stehen in Abschnitt 9.

## 4. Stufentabellen

### 4.1 Rucksack (Bank, Kapazitätsachse) [Code `ScriptableObjects/ToolUpgrades.asset`]

| Stufe | m³ | Preis Cr | ab Auftrag | Stufe | m³ | Preis Cr | ab Auftrag |
|---|---|---|---|---|---|---|---|
| 0 | 24 | – | – | 6 | 170 | 700 | 4 |
| 1 | 32 | 20 | 0 | 7 | 250 | 1 500 | 6 |
| 2 | 44 | 45 | 0 | 8 | 400 | 4 000 | 8 |
| 3 | 60 | 90 | 1 | 9 | 650 | 10 000 | 9 |
| 4 | 85 | 180 | 2 | 10 | 1 100 | 25 000 | 12 |
| 5 | 120 | 350 | 3 | 11 | 2 000 | 60 000 | 14 |

Endgröße 2 000 m³ ≈ 83 × Start (1,9 Größenordnungen) [Code]: fasst den größten Schwarm (1 600 Zellen [Ziel]), bleibt
unter Bagger (6 000 m³ [Ziel]) und Transporter Stufe 1 (4 000 m³ [Ziel]). Prüfung:
`PackTiers_PriceAndCapacityRiseMonotonically`, `PackEndCapacityIsTwoMagnitudesAboveStart`.

### 4.2 Rucksack-Uplink [Code `Progression/PackUplink.cs`, Skill `carry.remote` in `Progression/SkillTree.cs`]

| Stufe | m³/s | m³/min | Preis Cr | ab Auftrag | eine Kette der besten Lizenz m³/min | Anteil |
|---|---|---|---|---|---|---|
| U1 | 0,5 | 30 | 350 | 3 | 120 | 25 % |
| U2 | 2 | 120 | 1 500 | 4 | 480 | 25 % |
| U3 | 5 | 300 | 6 000 | 6 | 480 | 63 % |
| U4 | 12,5 | 750 | 30 000 | 9 | 1 920 | 39 % |
| U5 | 40 | 2 400 | 120 000 | 12 | 4 800 | 50 % |

Takt 0,25 s, höchstens 4 Takte je Frame, Auftragsmaterial zuerst, kein Stoß nach Rückstau [Code]. Prüfung:
`UplinkRateStaysBelowOneBeamChainOfItsTime` (ersetzt den Vergleich „höchstens ein Viertel der Kabine“, #362).

### 4.2a Strahllizenzen [Code `Logistics/BeamTiers.cs`, Details `LOGISTIK.md` §2]

| Lizenz | Preis | ab Auftrag | Leistung je Kette | Besonderheit |
|---|---|---|---|---|
| Mk I | – | 1 | 120 m³/min | Strahl ab Auftrag 1 |
| Mk II | 600 | 4 | 480 m³/min | |
| Mk III | 6 000 | 9 | 1 920 m³/min | |
| Mk IV | 40 000 | 12 (Beginn Akt 5) | 4 800 m³/min | Schwebeknoten: sinkt nie, bis 12 m über dem Boden (#197) |

Die Mk-IV-Lizenz liegt in der Preisliga der anderen Akt-5-Käufe (Rucksack 25 000, Uplink U5 120 000) und ist bei
den Guthaben zu Akt 5 aus Abschnitt 7 in wenigen Aufträgen bezahlbar [Rechnung, nicht im Spieltest geprüft].

### 4.3 Bewegung und Komfort (Charakter-Bildschirm K)

Preise und Auftragsschwellen [Code `SkillCatalog`]; Wirkungen [Ziel] (Umsetzung `Player/MovementBoost.cs`,
`Progression/OreBearing.cs`), außer dem Erzfach-Anteil [Code `SkillSet.OreCompartmentShareAt`].

| Upgrade | Stufe 1 | Stufe 2 | Stufe 3 |
|---|---|---|---|
| Seitenschub `move.dash` (Q) | 4 m in 0,22 s, 2,5 s Abklingzeit · 100 Cr, ab 2 | 5 m, 2 Ladungen · 900, ab 6 | 6 m, 1,2 s · 2 500, ab 9 |
| Schubdüsen `move.thrust` (Leertaste in der Luft) | 3 m/s, 1,2 s ≈ 5 m · 200, ab 3 | 4 m/s, 2,0 s ≈ 10 m · 1 200, ab 6 | 5 m/s, 3,0 s ≈ 17 m · 3 500, ab 10 |
| Erzpeilung `sense.bearing` (X) | Richtung + Tiefe, 8 s · 250, ab 3 | bevorzugt Auftragsmaterial · 1 000, ab 7 | – |
| Erzfach `carry.ore` | +15 % für Nicht-Schüttgut · 150, ab 3 | +30 % · 1 200, ab 7 | +50 % · 3 000, ab 11 |

### 4.4 Handwerkzeuge [Code `Player/HandToolCatalog.cs`; Rohraten [Sim]]

Jede Stufe wird je Werkzeug gekauft. „ab“ = erfüllte Aufträge; Stufe 0 ist der Kauf. Rohraten [Sim] bei 50 Einsätzen/min.

| Werkzeug · Bedienung | ab / Preis | Stufe 0 | Stufe 1 | Stufe 2 | Stufe 3 | Stufe 4 |
|---|---|---|---|---|---|---|
| Handbohrer · Tap, 5 m | 0 / Start | 1 Zelle, H1, ≈ 50 m³/min | 2 Zellen · 15 | 7 Zellen · 40 | **H2** · 90 (ab 1) | Formkopf · 160 |
| Laserpickel · Tap, 10 m | 0 / 25 | Linie 3 Zellen, **H2** | Linie 4, 14 m · 30 | Durchschuss · 70 | **H3** · 140 (ab 5) | Doppelimpuls · 260 |
| Bohrhandschuh · Tap + Folgetreffer, 3 m | 1 / 45 | Riss 7 Zellen, H2 | 19 Zellen · 60 | **H3** · 120 (ab 5) | Kettenriss · 220 | 27 Zellen · 400 |
| Saugrüssel · Continuous, 3,5 m | 2 / 90 | 4 m³/s, H1 | 6 m³/s · 120 | **H2** · 220 | 9 m³/s, 5 m · 380 | Sortierklappe · 600 |
| Resonanzgabel · Tap, 8 m | 3 / 140 | ≈ 6 m³ spröde, H2 | ≈ 12 m³ · 160 | **H3** · 300 (ab 5) | **H4 nur spröder Fels** · 550 (ab 9) | Stimmgabel · 900 |
| Plasma-Peitsche · Sweep, 12 m | 4 / 260 | Graben 8 m ≈ 9 m³, H2 | 12 m · 300 | **H3** · 480 (ab 5) | Bogenschlag · 750 | ≈ 41 m³ · 1 100 |
| Plasmabohrer · Charge, 6 m | 5 / 220 | 1/7/19 Zellen, **H3 ab 75 %** | 1,1 s · 200 | Restwärme · 350 | **H4 ab 95 %** · 600 (ab 9) | Lanze · 900 |
| Gravitationsgreifer · Charge, 18 m | 6 / 380 | ≈ 14 m³, H2 | ≈ 28 m³ · 450 | **H3** · 700 | 3 Ziele · 1 100 | ≈ 75 m³ · 1 800 |
| Doppelrotor · Continuous, 4 m | 7 / 520 | 12 m³/s, H2 | 15 m³/s · 400 | **H3** · 650 | Seitenführung · 900 | 22 m³/s · 1 400 |
| Phasen-Zerleger · Plan, 12 m | 8 / 900 | Tunnel ≈ 25–49 m³, H3 | 12 m · 1 200 | Profilwahl · 1 800 | **H4** · 2 700 (ab 9) | ≈ 240 m³ · 4 000 |
| Nanit-Schwarm · Tap, autonom | 11 / 1 800 | 400 Zellen, H3 | 800 · 2 400 | Aderbrücke · 3 600 | 1 600, **H4** · 5 400 | 2 Schwärme · 8 000 |
| Singularität · Throw | 14 + 500 m³ Alien / 12 000 | r 16 m, **H4**, Orbit | r 20 m, **H5** · 30 000 | Zünder · 45 000 | 6 s · 60 000 | r 24 m · 96 000 |
| Restscanner · Tap (Z) | 12 / frei | 120 m | Filter · 600 | Schicht/Härte · 1 200 | 3 Marker · 2 400 | – |

Stufenmechaniken (Code, reine Regeln in `Mining/AlienToolRules.cs`, `Mining/VeinJob.cs`, `Progression/ResidueScanner.cs`;
Prüfung `HandToolMechanicsTests`, im Editor noch nicht ausgeführt):

- **Bogenschlag** (Plasma-Peitsche St. 3): Halten zeichnet bis zu 4 Knickpunkte auf (Abstand ≥ Länge/5, mind. 1,5 m;
  St. 3: 2,4 m, St. 4: 3,2 m), Loslassen schließt ab. Höchstens 6 Punkte, Gesamtlänge = Stufenlänge (12/16 m), Radius
  der Stufe, je Abschnitt ein Aushub mit demselben Gate.
- **Mehrfachgriff** (Gravitationsgreifer St. 3): beim Aufladen anvisierte Stellen werden Pfropfen, höchstens 3 je
  Einsatz, Abstand ≥ Pfropfendurchmesser (St. 3: 2,8 m, St. 4: 4 m), nie dieselbe Zelle doppelt.
- **Profilwahl** (Phasen-Zerleger ab St. 2, Taste R): rund (wie bisher), eckig (3 × 3-Querschnitt bei r 1,4, Boden
  zum Planetenzentrum, flache Enden), Rampe (±20° gegen die radiale Horizontale, Richtung nach Blick).
- **Aderbrücke** (Nanit-Schwarm ab St. 2): springt über genau 1 feste Fremdzelle (nie Herz, nie geschützt) zur gleichen
  Materialart dahinter; die übersprungene Zelle bleibt stehen, zwei Fremdzellen werden nie überbrückt.
- **Restscanner-Filter** (St. 1, Scanner in der Hand + R): alle Materialien oder ein Geländematerial (11 Stück, nie
  Planetenherz). **3 Marker** (St. 3): bis zu 3 Fundstellen, mindestens 8 m auseinander, nach Entfernung sortiert, je
  mit Restmenge (verbundene Zellen des Materials, gezählt bis 500). Gefilterte und Mehrfach-Suchen laufen in
  Zeitscheiben (1,5 ms je Frame, höchstens 1,5 Mio. Zellen).

### 4.5 Fahrzeuge [Code `Vehicles/VehicleUpgrades.cs`, `Vehicles/VehicleBay.cs`; Aufnahme des Baggers [Sim]]

| Fahrzeug | ab / Preis | Stufe 0 | Stufe 1 | Stufe 2 | Stufe 3 | Stufe 4 |
|---|---|---|---|---|---|---|
| HoverBike | 2 / 150 [Code] | ×2,6 = 10,4 m/s [Code] | Schubdüsen ×3,2 · 200 | Satteltaschen 120 m³ · 450 (ab 4) | Nachbrenner · 1 000 (ab 6) | – |
| Transporter | 10 / 420 [Code] | 1 500 m³ | 4 000 m³ · 900 | Umschlagstrahl · 2 000 (ab 11) | 12 000 m³ · 5 000 (ab 13) | 30 000 m³ · 12 000 (ab 15) |
| Schwebe-Sammler | 4 / 350 [Code] | 400 m³ | 800 m³ · 1 050 [Code] | 1 600 m³ · 2 800 [Code] | 25 %, 50 m · 4 000 (ab 8) | 4 000 m³ · 9 000 (ab 12) |
| Riesenbohrer | 5 / 900 [Code] | r 4 m, H2 | Rampenprofil · 1 800 (ab 6) | **H3** · 3 600 (ab 7) | **H4** · 7 200 (ab 11) | **H5** · 15 000 (ab 13) |
| Schaufelradbagger | 8 / 6 000 | Ø 10 m, ≈ 5 600 m³/min [Sim], H2 | ±50° · 4 000 (ab 9) | **H3** · 12 000 (ab 10) | Ø 13 m · 30 000 (ab 12; freigegeben nach QA-009, #154) | Strahlabwurf · 60 000 (ab 14) |
| Kristall-Krabbler | 10 + 200 m³ Kristall / 2 400 [Code] | H3 | 12 000 m³ · 7 200 [Code] | 24 000 m³ · 19 200 [Code] | **H4** · 30 000 (ab 13) | – |
| Leviathan | 16 + 200 m³ Kern / 60 000 [Code] | r 16 m, H5, Orbit | r 20 m · 180 000 [Code] | r 24 m · 480 000 [Code] | 15/10 m/s · 600 000 (ab 17) | – |

Maschinen: Bohrroboter H2, 80 Cr ab Auftrag 3 [Code `DrillRobot.asset`], Großroboter H3
(1 200 Cr ab 6 [Code]), Dynamit H2 (12 Cr je Stange ab Auftrag 3, Startbestand 0 [Code]).

## 5. Ausrüstungsannahme je Akt (Kampagnenmodell)

Eine Annahme je Akt, gewählt nach Plan 3.2–3.4 und Abschnitt 4: was ab Aktbeginn kaufbar ist und vom Akt-Guthaben
bezahlt werden kann. Wege bei r 340 m (Autorenwert bei r 120 m × 2,83). [Sim]; Rohraten [Ziel]. Prüfung:
`ActEquipmentIsOnSaleWhenTheActStarts` (Rucksackstufe und Uplink zu Aktbeginn kaufbar).

| Akt | Werkzeug | Rohrate m³/min | Rucksack m³ | Uplink | Bewegung | Weg m | je Spieler m³/min | Engpass Spieler |
|---|---|---|---|---|---|---|---|---|
| 1 Landung und Prüfung | Handbohrer St. 0 | 50 | 24 | – | zu Fuß 4 m/s | 71 | 21,9 | Weg |
| 2 Logistik aufbauen | Saugrüssel St. 0 | 240 | 85 | U1 | HoverBike 10,4 m/s | 128 | 115,7 | Uplink |
| 3 Flüssigkeiten erschließen | Saugrüssel St. 3 | 540 | 250 | U3 | HoverBike | 170 | 348,9 | Uplink |
| 4 Industrielle Expansion | Doppelrotor St. 1 | 900 | 650 | U4 | HoverBike | 198 | 780,8 | Uplink |
| 5 Alien-Technik | Doppelrotor St. 4 | 1 320 | 1 100 | U5 | HoverBike | 227 | 1 320 | Abbau |
| 6 Planetenvernichtung | Doppelrotor St. 4 | 1 320 | 2 000 | U5 | HoverBike | 227 | 1 320 | Abbau |

Ketten, Großmaschinen und Orbit-direkt-Geräte je Akt sind unverändert aus dem bisherigen Modell übernommen
(`KAMPAGNE.md`).

## 6. Rechenbeispiele früh / mittel / Ende

Prüfung: `EarlyMidLateThroughput_SoloAndFour` (Toleranz ±15 % gegen die Planwerte, Engpass exakt).

| | Früh (Akt 1) | Mittel (Akt 3) | Ende (Akt 5) |
|---|---|---|---|
| Ausrüstung | Handbohrer St. 0, Rucksack 24, zu Fuß 25 m | Saugrüssel St. 3 (9 m³/s), Rucksack 250, U3, Bike 170 m | Doppelrotor St. 4 (22 m³/s), Rucksack 1 100, U5 |
| Rohabbau [Ziel] | 50 m³/min (vor der Umstellung 1 292 [gemessen DURCHSATZ.md]) | 540 m³/min | 1 320 m³/min |
| Füllzeit [Sim] | 28,8 s | 27,8 s ohne, 62,5 s mit Uplink | Uplink ≥ Abbau, Rucksack nur Puffer |
| Lieferung solo [Sim] | 33,6 m³/min | 241,9 ohne, 300 stehend, **348,9** pendelnd | 1 320 m³/min |
| Engpass solo [Sim] | Abbau (nah); im Modell-Akt 1 mit 71 m der Weg | Uplink (zwischen U und R) | Abbau |
| Zu viert (Modell) [Sim] | 134,4: Abbau | 1 395,5: Uplink | 5 280 + Bagger 5 600 = 10 880: Maschinen |
| Nächster Kauf [Ziel] | Stufe 2 (40 Cr) | Rucksack 400 (4 000 Cr) | U5 / Rucksack 2 000 über Prämien |

## 7. Kampagne Küstenwelt (r 340 m, 170,8 Mio m³ [Code]) [Sim]

Solo, Leviathan wie geplant (450 000 m³/min):

| Akt | Volumen m³ | je Spieler m³/min | Durchsatz m³/min | Engpass | Fördern min | Suchen/Bauen min | Summe min |
|---|---|---|---|---|---|---|---|
| 1 | 204 | 21,9 | 21,9 | Weg | 9,3 | 69,7 | 79,0 |
| 2 | 9 260 | 115,7 | 235,7 | Ketten/Maschinen | 39 | 86 | 125 |
| 3 | 86 170 | 348,9 | 1 309 | Ketten/Maschinen | 66 | 138 | 204 |
| 4 | 343 956 | 780,8 | 3 781 | Ketten/Maschinen | 91 | 168 | 258 |
| 5 | 5 273 600 | 1 320 | 68 280 | Orbit-direkt | 77 | 139 | 216 |
| 6 | 164 232 810 | 1 320 | 461 280 | Orbit-direkt | 356 | 87 | 443 |
| **Summe** | | | | | | | **22,1 h** |

Zu viert (Modellrechnung): Akte 36 / 50 / 82 / 102 / 121 / 378 min = **12,8 h**; Akt 1 Weg, Akt 2 Uplink, Akte 3–4
Ketten/Maschinen, Akte 5–6 Orbit-direkt.

Leviathan wie gemessen (245 000 m³/min, QA-008 [gemessen]): **26,8 h** solo, **17,1 h** zu viert.

Mit der Kabine (bis 22.12.2026) waren es 22,6 / 15,1 h geplant und 27,3 / 19,4 h gemessen; sie begrenzte solo die Akte 3–4, zu viert
die Akte 2–4.

Vergleich r 120 m (gleiche Akte, Kugelvolumen 7,24 Mio m³): **≈ 6,4 h** solo, **≈ 2,8 h** zu viert [Sim]. Auf r 120
wäre die Kampagne weit unter dem Korridor 15–30 h; maßgeblich bleibt r 340.

Vorher (Modell vor der Umstellung, `KAMPAGNE.md`): 22,9 h solo, 15,2 h zu viert. Die Gesamtdauer ändert sich kaum,
weil Handwerkzeug, Rucksack und Uplink unter 0,5 % des Planeten bewegen; verschoben haben sich die Engpässe in den
Akten 1–4.

## 8. Härte und Sackgassen

Siehe `GEOLOGIE.md`. Kurz: Aufträge 1–8 brauchen H1, Auftrag 9 und 11 H2 (Kristall), 10, 12 und 15 H3 (Titan),
13 und 14 H4 (Gold, Alien-Legierung), 16 und 18 H5 (Kern). Der billigste Pflichtweg liegt überall unter 70 % des
Vertragsbodens [Sim].

## 9. Abweichungen des Modells vom Plan [Sim]

| Punkt | Plan | Modell | Ursache |
|---|---|---|---|
| Tagebau (Auftrag 8) | 6–8 h solo, 3,5–4,5 h zu viert | 5,69 h / 2,36 h | keine Kabine mehr: Akt 3 dauert solo 204, zu viert 82 min |
| Uplink U1 zu viert | 30–45 min | 27,7 min | Akt 1 zu viert 35,6 min; drei Viertel davon bis Auftrag 3 |
| H4 für Gold/Alien | Resonanzgabel bis St. 3, 1 150 Cr | Plasmabohrer St. 3, 1 370 Cr | Gold und Alien-Legierung sind kein spröder Fels (`Clearance.IsBrittle`); die Gabel schneidet H4 nur in Stein, Quarz, Kristall, Regolith |
| Finale solo | 23–28 h | 22,1 h (geplanter Leviathan), 26,8 h (gemessen) | Plan 22,9 / 27,7 h stammen aus dem alten Modell |
| Finale zu viert | 15–20 h | 12,8 h (geplanter Leviathan), 17,1 h (gemessen) | ohne Kabine zählt die volle Leistung von vier Spielern und ihren Maschinen |
| Vertragsboden Auftrag 8 / 9 | 1 297 / 1 743 | 1 216 / 1 662 | das Spiel rundet je Material ab; Wasser bringt 1 statt 3 Cr/m³ (#244) |
| Erste größere Maschine | – | 60 min solo (vorher 21 min) | Bohrroboter ab Auftrag 3 statt 1 |
| Erster Kauf | – | 1,8 min aktiv | Überschuss Stein wird sofort verkauft (Abschnitt 2) |

## 10. Abgleich Modell ↔ Spiel

`ProgressionBalance` spiegelt Preise, Auftragsschwellen, Härtestufen und Raten des Plans für das Kampagnenmodell und die
Sackgassen-Prüfung. `Tests/EditMode/ProgressionMirrorTests.cs` vergleicht jeden gespiegelten Wert mit den Katalogen, die
das Spiel benutzt (gelaufen am 03.12.2026, 5 Tests grün):

- alle Härtewege (Werkzeug bzw. Fahrzeug, Stufe, kumulierter Preis, Auftragsschwelle, Härte, Härte für spröden Fels)
  gegen `HandToolCatalog`, `VehicleUpgrades`/`VehicleBay`, `DrillRobot.asset`, `GiantRobotSpec`, `Consumables`;
- jede Stufe im Spiel, die die Härte anhebt, steht auch im Modell;
- Untergrenzen H3 ab Auftrag 5, H4 ab 9, H5 ab 13 gelten in den echten Katalogen;
- Meilensteine (erster Kauf 15 Cr, Laserpickel 25, Saugrüssel 90 ab Auftrag 2, Bohrroboter 80 ab 3, Rampe 2 700 ab 6,
  Bagger 6 000 ab 8), Laderäume, Schwarmgröße und Dauerraten;
- spröder Fels = Stein, Quarz, Kristall, Regolith (`Clearance.IsBrittle`).

Nicht abgeglichen, weil nur gerechnet: Rohraten der Tap-Werkzeuge bei 50 Einsätzen/min und die Aufnahme des Baggers
(≈ 5 600 m³/min [Sim]; im Autopilot gemessen 1 485 m³/min, siehe `Docs/Reports/QA-009-Bildrate-Tagebau.md`).

## 11. Offener Spieltest (braucht Menschen)

- Erste zehn Minuten mit Stoppuhr: erster Kauf nach 1,5–3 min, erste Sperre nach 4–10 min.
- Ermüdung bei rund 200 Klicks in Akt 1 (204 m³ bei 1 m³ je Klick).
- Zeit bis zum Saugrüssel (Modell 40 min solo) und Gefühl des Dauersaugens.
- Such- und Bauzeiten je Akt (Hauptanteil der Akte 1–4, nur geschätzt).
- Schwenk- und Vorschubgefühl des Baggers; Rampenzugang.
- Koop zu zweit: persönliche Käufe aus einer gemeinsamen Kasse (Akt 1 laut Plan ≈ 1,4-mal langsamer bis zum gleichen
  Ausbau [Sim, Plan]).
