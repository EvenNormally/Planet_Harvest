# Progression · Spielerweg, Stufen und Durchsatz

Stand 24.12.2026, Branch `feature/kampagne-station-finale`: **12 Kanonenstufen statt 18 Aufträge.** Dieses Dokument ist die
maßgebliche Stelle für alle Stufentabellen; `KAMPAGNE.md`, `DURCHSATZ.md`, `GEOLOGIE.md` und `AUSRUESTUNG.md` verweisen hierher.

Stand der Tabellen: 24.12.2026, Schwellen geändert am 31.12.2026 (§2.2, §4.5, §4.6; Mengen, Boni und Reihenfolge der Stufen gleich). Zeiten und
Modellwerte sind danach nicht neu gerechnet; Planetenmarken und Rückbau-Prämien (§4.7) sind in ihnen nicht enthalten.

Ziel der Umstellung: Die erste Stufe geht schnell, die zweite dauert spürbar länger, insgesamt weniger, aber längere Stufen; auf
Werkzeuge arbeitet man hin, und jede Stufe hat mit dem zu tun, was sie freischaltet.

Code: `Progression/StageGate.cs` (benannte Stufen), `ScriptableObjects/ElevatorContracts_Akt1.asset` (Mengen, Boni),
`Progression/StageUnlocks.cs` (was eine Stufe freischaltet), `Progression/Balancing/CampaignModel.cs` (Kampagnenmodell),
`Progression/Balancing/ProgressionBalance.cs` (Vertragsboden, Stufenlohn, Härtewege).
Tests (EditMode): `ProgressionBalanceTests`, `CampaignModelTests`, `StageUnlocksTests`, `ProgressionMirrorTests`, `LogisticsTierTests`.

**Kennzeichnung jeder Zahl:**
**[Code]** steht so im Repo (Asset oder Quelltext) · **[gemessen]** aus einem Messbericht unter `Docs/Reports` oder in der Welt
gezählt · **[Sim]** mit dem Kampagnenmodell gerechnet, am 24.12.2026 in Unity ausgegeben · **[Ziel]** Vorgabe.

„ab n“ heißt überall: nach n gefeuerten Stufen kaufbar (`EarthFreight.CompletedContracts`).

## 1. Rechenweg

- **Ein Schritt je Stufe** (dazu der Rückbau bis zum Finale), jeder mit eigener Ausrüstung, Weg, Such- und Bauzeit. Das Modell
  liest die Mengen aus dem Auftrags-Asset und verweigert eine Liste mit anderer Stufenzahl.
- **Rucksack-Rundlauf eines Spielers** (ohne Uplink): Füllzeit = Kapazität C / Rohrate R; Runde = C/R + 2d/v + 1,55 s Abladen;
  Lieferung = C / Runde. [Sim]
- **Mit Uplink U** (m³/s, `PackUplink`): Hält der Uplink mit (R ≤ U), liefert der Spieler R. Sonst das Bessere aus
  „stehen“ (U) und „pendeln“ (R·C / (C + (R − U)·T), T = 2d/v + 1,55 s). [Sim]
- **Schritt:** Durchsatz = Spieler × Lieferung + Ketten + Großmaschinen + Orbit-direkt, begrenzt durch das Terrain-Budget. Die
  Orbitalkanone nimmt ohne Grenze an [Code].
- **Wasser:** Pumpen laufen neben dem Graben und Bauen; nur der Rest der Pumpzeit wird gewartet. [Sim]
- **Mehrere Spieler:** Lieferung × Spielerzahl; Suchen/Bauen ÷ (1 + 0,5 × weitere Spieler); Maschinenleistung
  × (1 + 0,5 × weitere Spieler). „Zu viert“ ist gerechnet, nicht gemessen.
- **Vertragsboden:** Volumen-Credits der Mindestmengen plus Boni der gefeuerten Stufen, ohne Abraum. [Code]
- **Stufenlohn:** Stufenmaterial zahlt erst mit dem Schuss; was die Stufe nicht braucht, wird sofort verkauft. [Code]
- **Meilensteine:** Zeitpunkt des Schusses der Stufe plus 1 min Weg zur Station.

## 2. Stufentabelle

### 2.1 Mengen, Lohn, Zeit

Mengen und Boni [Code]. Zeiten [Sim], kumuliert bis zum Schuss, ohne die 21 s der Schussfolge.

| # | Stufe (Akt) | Lieferung in m³ | Bonus Cr | Stufenlohn Cr | Vertragsboden Cr | Ziel solo | Modell solo | zu viert |
|---|---|---|---|---|---|---|---|---|
| 1 | Landevertrag (1) | Erde 20 · Stein 12 | 10 | 60 | 60 | 8 min | 7 min | 6 min |
| 2 | Werkzeugschmiede (1) | Stein 420 · Kupfer 40 · Eisen 12 | 60 | 1 725 | 1 785 | 55 min | 53 min | 20 min |
| 3 | Absaugtechnik (2) | Erde 900 · Stein 500 · Kupfer 60 | 120 | 2 990 | 4 775 | 1 h 50 | 1 h 43 | 37 min |
| 4 | Werkstatthalle (2) | Eisen 160 · Kupfer 120 · Quarz 40 | 200 | 4 506 | 9 281 | 3 h | 2 h 50 | 1 h 01 |
| 5 | Erste Ebbe (2) | Wasser 12 000 · Eisen 100 | 300 | 4 425 | 13 706 | 4 h | 3 h 58 | 2 h 04 |
| 6 | Roboterwerk (3) | Eisen 400 · Kupfer 300 · Quarz 100 · Biomasse 40 | 450 | 11 377 | 25 083 | 5 h 30 | 5 h 27 | 2 h 34 |
| 7 | Kristallresonator (3) | Kristall 200 · Quarz 300 · Kupfer 200 | 600 | 19 001 | 44 084 | 7 h | 6 h 55 | 3 h 08 |
| 8 | Tagebauwerk (4) | Titan 800 · Eisen 3 000 · Kupfer 1 500 | 900 | 76 650 | 120 734 | 9 h | 8 h 58 | 3 h 57 |
| 9 | Große Ebbe (4) | Wasser 60 000 · Titan 500 | 1 200 | 31 200 | 151 934 | 11 h | 10 h 58 | 5 h 00 |
| 10 | Legierungsschmelze (5) | Alien-Legierung 500 · Gold 300 · Titan 1 500 | 1 800 | 139 800 | 291 734 | 14 h | 13 h 59 | 6 h 12 |
| 11 | Trockenes Meer (5) | Wasser 160 000 | 2 500 | 42 500 | 334 234 | 17 h | 16 h 39 | 7 h 55 |
| 12 | Kernbohrung (6) | Stein 400 000 · Erde 150 000 · Kern 3 000 · Gold 2 000 | 5 000 | 1 875 000 | 2 209 234 | 20 h | 19 h 07 | 9 h 21 |
| – | Finale (99 % entfernt) | Rest des Planeten | – | – | – | 15–30 h | **25,2 h** | **15,0 h** |
| – | Finale, Leviathan wie gemessen (QA-008) | – | – | – | – | 15–30 h | 29,7 h | 19,1 h |

Prüfung: `EveryStageLandsNearItsTargetTime` (±20 % solo), `TheCoastWorldCampaignReachesTheFinaleInFifteenToThirtyHours`.

- **Wasser** der Meeresstufen 5, 9 und 11 ist an das Meer gebunden (`Progression/SeaPlan`, `SeaPlanTests`): Die drei Mengen dürfen
  nur zusammen geändert werden.
- **Wasserpreis 0,25 Cr/m³** [Code `Water.asset`] (vorher 1): Mit 1 Cr zahlte Stufe 5 auf einen Schlag 13 425 Cr, mehr als alle vier
  Stufen davor zusammen (9 281). Prüfung: `TheSeaDoesNotPayMoreThanEverythingBefore`.

### 2.2 Was jede Stufe freischaltet [Code, aus den Katalogen über `StageUnlocks.Collect`]

| # | Neue Dinge | Weitere Stufen |
|---|---|---|
| Start | Handbohrer | – |
| 1 | Trichter, Mast, Konstruktionen (Strahl Mk I) | Handbohrer St. 1–3 (St. 3 bricht H2), Rucksack 32 und 44 |
| 2 | Laserpickel, Bohrhandschuh | Handbohrer St. 4, Rucksack 60 und 85 |
| 3 | Saugrüssel, Uferpumpe, Kugeltank | Rucksack 120 |
| 4 | Werkstatt, Schwebe-Bike, Schwebe-Sammler, Teleporter, Roboterdepot, Dynamit | Seitenschub, Schubdüsen, Erzpeilung je St. 1, zweite Uferpumpe, Rucksack 170 |
| 5 | Strahl Mk II, Pumpwerk, Schwimmpumpe | Bike St. 2, Kugeltank St. 2 |
| 6 | Bohrroboter, Flächenräumer, Vermessung, Pufferlager, Silo, Sortierer, Zusammenführer | Uplink U1 und U2, Erzfach St. 1, Rucksack 250 |
| 7 | Plasmabohrer, Resonanzgabel, Plasma-Peitsche, Gravitationsgreifer, Kristall-Krabbler, Großroboter (bis 31.12.2026 ab 6) | **Härte 3**, Bike St. 3, Seitenschub und Schubdüsen St. 2 |
| 8 | Riesenbohrer samt Rampe, Schaufelradbagger, Doppelrotor, Frachtdock, Sammelstation, Drohnensender und -empfänger | **Härte 4**, Depot St. 2, Uplink U3, Erzfach und Erzpeilung St. 2, Rucksack 400 |
| 9 | Strahl Mk III, Transporter, Saugturm | Riesenbohrer H3, Bagger St. 1, Uplink U4, zweiter Teleporter, Rucksack 650 |
| 10 | Phasen-Zerleger, Nanit-Schwarm, Singularität (dazu 500 m³ Alien-Legierung geliefert), Restscanner, Drohnenhangar (bis 31.12.2026 ab 9) | **Härte 5** (Singularität St. 1), Riesenbohrer H4, Bagger H3 |
| 11 | Strahl Mk IV mit Schwebeknoten, Großlager | Riesenbohrer H5, Krabbler H4, Uplink U5, Rucksack 1 100 |
| 12 | Leviathan (dazu 200 m³ Kernmaterial geliefert) | Transporter und Bagger St. 4, Hangar St. 3, Rucksack 2 000 |

Möbel und Bauteile stehen in §4.6. Den Hauptpreis jeder Stufe, mit dem Auftragsleiste und Enthüllung beginnen, nennt `Progression/StagePrize` [Code].

Prüfung: `StageUnlocksTests` (jede Stufe bringt mindestens ein neues Ding; keine Schwelle über 12; IDs und Reihenfolge wie im Asset;
jede Stufe ist ohne ihre eigene Freischaltung lieferbar; die Sonderbedingungen sind durch die Stufen davor erfüllt).

### 2.3 Die erste Stunde (solo)

| Zeit | Was passiert | Herkunft |
|---|---|---|
| 0:00 | Landung, Handbohrer: ein Klick, ein Einstich von 1 m³ | [Code] |
| ≈ 3 min | erste Sperre „Sedimentfels · Härte 2“ in 4 m Tiefe | [Sim] |
| ≈ 7 min | Landevertrag gefeuert, 60 Cr mit der Ankunft des Schusses | [Sim] |
| ≈ 8 min | erster Kauf: **Handbohrer Stufe 1 (15 Cr)**, dazu Rucksack 32 (20 Cr) | [Sim], Preise [Code] |
| 8–53 min | Werkzeugschmiede: rund 940 m³ samt Abraum. Überschuss bezahlt Handbohrer St. 2 (40) und St. 3 (200, bricht H2) | [Sim] |
| ≈ 53 min | erstes neues Werkzeug: Laserpickel (180 Cr) oder Bohrhandschuh (240 Cr) | [Sim], Preise [Code] |

Vor dem ersten Schuss gibt es nichts zu kaufen, auch wenn verkaufter Überschuss schon Credits bringt.

## 3. Meilensteine (Küstenwelt r 340 m) [Sim, Preise und Boden Code]

| Meilenstein | ab Stufe | Kosten Cr | Vertragsboden Cr | Modell-Credits | solo | zu viert |
|---|---|---|---|---|---|---|
| Erster Kauf: Handbohrer St. 1 | 1 | 15 | 60 | 65 | 8,1 min | 6,6 min |
| Erstes neues Werkzeug: Laserpickel | 2 | 180 | 1 785 | 2 498 | 53,5 min | 20,6 min |
| Erstes Dauersaugen: Saugrüssel | 3 | 450 | 4 775 | 6 802 | 104 min | 38 min |
| Erste größere Maschine: Bohrroboter | 6 | 300 | 25 083 | 47 270 | 5,46 h | 2,58 h |
| Automatischer Transfer: Uplink U1 | 6 | 350 | 25 083 | 47 270 | 5,46 h | 2,58 h |
| Härte 3: Laserpickel St. 3 (samt Stufen davor) | 7 | 1 000 | 44 084 | 101 271 | 6,93 h | 3,15 h |
| Rampe: Riesenbohrer St. 1 | 8 | 2 700 | 120 734 | 358 121 | 8,99 h | 3,97 h |
| Tagebau: Schaufelradbagger | 8 | 6 000 | 120 734 | 358 121 | 8,99 h | 3,97 h |
| Härte 4 (Gold, Alien-Legierung): Plasmabohrer St. 3 | 8 | 7 800 | 120 734 | 358 121 | 8,99 h | 3,97 h |
| Finale (99 % entfernt) | 12 | – | 2 209 234 | 4 187 841 | 25,2 h | 15,0 h |

Modell-Credits sind die Summe aller Einnahmen samt Abraum, ohne Ausgaben. Prüfung: `MilestonesMakeThePlayerWorkForTheTools`.

## 4. Stufentabellen

### 4.0 Preisregel der Handwerkzeuge

Die Werkzeugpreise sind mit den Stufen gestiegen, weil ein Schuss jetzt viel mehr zahlt als früher ein Auftrag: Mit den alten Preisen
wäre alles im Moment der Freischaltung mehrfach bezahlt gewesen. `TheToolsOfAStageCostMostOfItsPay` hält für die Werkzeugstufen 2, 3 und
7 fest, dass die dort freigeschalteten Werkzeuge samt Stufen mindestens 60 % des Stufenlohns kosten; man wählt also und spart auf den Rest. Der Handbohrer St. 1 (15 Cr)
und St. 2 (40 Cr) und die Singularität sind unverändert.

### 4.1 Rucksack (Bank) [Code `ScriptableObjects/ToolUpgrades.asset`]

| Stufe | m³ | Preis Cr | ab | Stufe | m³ | Preis Cr | ab |
|---|---|---|---|---|---|---|---|
| 0 | 24 | – | – | 6 | 170 | 700 | 4 |
| 1 | 32 | 20 | 1 | 7 | 250 | 1 500 | 6 |
| 2 | 44 | 45 | 1 | 8 | 400 | 4 000 | 8 |
| 3 | 60 | 90 | 2 | 9 | 650 | 10 000 | 9 |
| 4 | 85 | 180 | 2 | 10 | 1 100 | 25 000 | 11 |
| 5 | 120 | 350 | 3 | 11 | 2 000 | 60 000 | 12 |

Endgröße 2 000 m³ ≈ 83 × Start. Prüfung: `PackTiers_PriceAndCapacityRiseMonotonically`, `PackEndCapacityIsTwoMagnitudesAboveStart`.

### 4.2 Rucksack-Uplink [Code `Progression/PackUplink.cs`, Skill `carry.remote` in `Progression/SkillTree.cs`]

| Stufe | m³/s | m³/min | Preis Cr | ab | eine Kette der besten Lizenz m³/min | Anteil |
|---|---|---|---|---|---|---|
| U1 | 0,5 | 30 | 350 | 6 | 480 | 6 % |
| U2 | 2 | 120 | 1 500 | 6 | 480 | 25 % |
| U3 | 5 | 300 | 6 000 | 8 | 480 | 63 % |
| U4 | 12,5 | 750 | 30 000 | 9 | 1 920 | 39 % |
| U5 | 40 | 2 400 | 120 000 | 11 | 4 800 | 50 % |

Takt 0,25 s, höchstens 4 Takte je Frame, Auftragsmaterial zuerst, kein Stoß nach Rückstau [Code]. Prüfung:
`UplinkRateStaysBelowOneBeamChainOfItsTime` (ersetzt den Vergleich „höchstens ein Viertel der Kabine“, #362).

### 4.2a Strahllizenzen [Code `Logistics/BeamTiers.cs`, Details `LOGISTIK.md` §2]

| Lizenz | Preis | ab | Leistung je Kette | Besonderheit |
|---|---|---|---|---|
| Mk I | – | 1 | 120 m³/min | |
| Mk II | 600 | 5 | 480 m³/min | |
| Mk III | 6 000 | 9 | 1 920 m³/min | |
| Mk IV | 40 000 | 11 | 4 800 m³/min | Schwebeknoten: sinkt nie, bis 12 m über dem Boden (#197) |

**Ausbaulizenzen:** Weitere Stufen von Gebäuden und Maschinen brauchen zusätzlich eine einmalige Lizenz an Bord der Station zum
4-Fachen des Stufenpreises [Code `Progression/UpgradeLicenses.cs`]. Das Modell rechnet sie **nicht** mit (Abschnitt 9).

### 4.3 Bewegung und Komfort (Charakter-Bildschirm K) [Code `SkillCatalog`]

| Upgrade | Stufe 1 | Stufe 2 | Stufe 3 |
|---|---|---|---|
| Seitenschub `move.dash` (Q) | 4 m in 0,22 s, 2,5 s Abklingzeit · 100 Cr, ab 4 | 5 m, 2 Ladungen · 900, ab 7 | 6 m, 1,2 s · 2 500, ab 9 |
| Schubdüsen `move.thrust` (Leertaste in der Luft) | 3 m/s, 1,2 s ≈ 5 m · 200, ab 4 | 4 m/s, 2,0 s ≈ 10 m · 1 200, ab 7 | 5 m/s, 3,0 s ≈ 17 m · 3 500, ab 10 |
| Erzpeilung `sense.bearing` (X) | Richtung + Tiefe, 8 s · 250, ab 4 | bevorzugt Auftragsmaterial · 1 000, ab 8 | – |
| Erzfach `carry.ore` | +15 % für Nicht-Schüttgut · 150, ab 6 | +30 % · 1 200, ab 8 | +50 % · 3 000, ab 10 |

### 4.4 Handwerkzeuge [Code `Player/HandToolCatalog.cs`; Rohraten [Sim]]

Jede Stufe wird je Werkzeug gekauft. Stufe 0 ist der Kauf; Zahlen nach „·“ sind Preise in Cr. Rohraten bei 50 Einsätzen/min.

| Werkzeug · Bedienung | ab / Preis | Stufe 0 | Stufe 1 | Stufe 2 | Stufe 3 | Stufe 4 |
|---|---|---|---|---|---|---|
| Handbohrer · Tap, 5 m | 0 / Start | 1 Zelle, H1, ≈ 50 m³/min | 2 Zellen · 15 (ab 1) | 7 Zellen · 40 (ab 1) | **H2** · 200 (ab 1) | Formkopf · 280 (ab 2) |
| Laserpickel · Tap, 10 m | 2 / 180 | Linie 3 Zellen, **H2** | Linie 4, 14 m · 120 | Durchschuss · 200 | **H3** · 500 (ab 7) | Doppelimpuls · 900 |
| Bohrhandschuh · Tap + Folgetreffer, 3 m | 2 / 240 | Riss 7 Zellen, H2 | 19 Zellen · 160 | **H3** · 600 (ab 7) | Kettenriss · 1 000 | 27 Zellen · 1 600 |
| Saugrüssel · Continuous, 3,5 m | 3 / 450 | 4 m³/s, H1 | 6 m³/s · 250 | **H2** · 420 | 9 m³/s, 5 m · 650 | Sortierklappe · 1 000 |
| Resonanzgabel · Tap, 8 m | 7 / 900 | ≈ 6 m³ spröde, H2 | ≈ 12 m³ · 1 000 | **H3** · 1 800 | **H4 nur spröder Fels** · 3 300 (ab 8) | Stimmgabel · 5 400 |
| Plasmabohrer · Charge, 6 m | 7 / 1 100 | 1/7/19 Zellen, **H3 ab 75 %** | 1,1 s · 1 200 | Restwärme · 2 000 | **H4 ab 95 %** · 3 500 (ab 8) | Lanze · 5 500 |
| Plasma-Peitsche · Sweep, 12 m | 7 / 1 300 | Graben 8 m ≈ 9 m³, H2 | 12 m · 1 500 | **H3** · 2 400 | Bogenschlag · 3 800 | ≈ 41 m³ · 5 500 |
| Gravitationsgreifer · Charge, 18 m | 7 / 1 900 | ≈ 14 m³, H2 | ≈ 28 m³ · 2 200 | **H3** · 3 500 | 3 Ziele · 5 500 | ≈ 75 m³ · 9 000 |
| Doppelrotor · Continuous, 4 m | 8 / 3 000 | 12 m³/s, H2 | 15 m³/s · 2 400 | **H3** · 3 900 | Seitenführung · 5 400 | 22 m³/s · 8 400 |
| Phasen-Zerleger · Plan, 12 m | 10 / 4 500 | Tunnel ≈ 25–49 m³, H3 | 12 m · 6 000 | Profilwahl · 9 000 | **H4** · 13 500 | ≈ 240 m³ · 20 000 |
| Nanit-Schwarm · Tap, autonom | 10 / 9 000 | 400 Zellen, H3 | 800 · 12 000 | Aderbrücke · 18 000 | 1 600, **H4** · 27 000 | 2 Schwärme · 40 000 |
| Singularität · Throw | 10 + 500 m³ Alien / 12 000 | r 16 m, **H4**, Orbit | r 20 m, **H5** · 30 000 | Zünder · 45 000 | 6 s · 60 000 | r 24 m · 96 000 |
| Restscanner · Tap (Z) | 10 / frei | 120 m | Filter · 600 | Schicht/Härte · 1 200 | 3 Marker · 2 400 | – |

Stufenmechaniken (Code, reine Regeln in `Mining/AlienToolRules.cs`, `Mining/VeinJob.cs`, `Progression/ResidueScanner.cs`;
Prüfung `HandToolMechanicsTests`):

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
| Schwebe-Bike | 4 / 150 | ×2,6 = 10,4 m/s | Schubdüsen ×3,2 · 200 | Satteltaschen 120 m³ · 450 (ab 5) | Nachbrenner · 1 000 (ab 7) | – |
| Schwebe-Sammler | 4 / 350 | 400 m³ | 800 m³ · 1 050 | 1 600 m³ · 2 800 | 25 %, 50 m · 4 000 (ab 8) | 4 000 m³ · 9 000 (ab 11) |
| Kristall-Krabbler | 7 + 200 m³ Kristall / 2 400 | H3 | 12 000 m³ · 7 200 | 24 000 m³ · 19 200 | **H4** · 30 000 (ab 11) | – |
| Riesenbohrer | 8 / 900 | r 4 m, H2 | Rampenprofil · 1 800 (ab 8) | **H3** · 3 600 (ab 9) | **H4** · 7 200 (ab 10) | **H5** · 15 000 (ab 11) |
| Schaufelradbagger | 8 / 6 000 | Ø 10 m, ≈ 5 600 m³/min [Sim], H2 | ±50° · 4 000 (ab 9) | **H3** · 12 000 (ab 10) | Ø 13 m · 30 000 (ab 11) | Strahlabwurf · 60 000 (ab 12) |
| Transporter | 9 / 420 | 1 500 m³ | 4 000 m³ · 900 | Umschlagstrahl · 2 000 (ab 10) | 12 000 m³ · 5 000 (ab 11) | 30 000 m³ · 12 000 (ab 12) |
| Leviathan | 12 + 200 m³ Kern / 60 000 | r 16 m, H5, Orbit | r 20 m · 180 000 | r 24 m · 480 000 | 15/10 m/s · 600 000 | – |

Maschinen [Code `Machines/RobotCatalog.cs`]: Bohrroboter 300 Cr (vorher 80), Flächenräumer 600 Cr (braucht Depot), beide ab 6;
Großroboter 3 000 Cr (vorher 1 200) ab 7, gräbt von Anfang an H3. Dynamit H2, 12 Cr je Stange ab 4, Startbestand 0.
Gebäude: Tabelle in `LOGISTIK.md` §5.

### 4.6 Möbel und Bauteile [Code `Buildings/BuildingCatalog.cs`, `Construction/ConstructionCatalog.cs`]

Über die Kampagne verteilt, damit auch späte Stufen etwas für die Basis bringen. In Klammern die Schwelle bis 31.12.2026.

| ab | Möbel (Cr) | Bauteile (Cr) |
|---|---|---|
| 1 | Bank 40, Farnkübel 30 | Bodenplatte 10, Plattform 35, Treppe 25, Rampe 40, Wand 8, Türrahmen 10, Geländer 4, Eckteil 3 |
| 2 | Stehlampe 45 | Schiebetür 16 (1), Gittertür 14 (1) |
| 3 | Trampolin 150 | – |
| 4 | Tisch 50 (2) | Tor 30 (1) |
| 5 | Tischkicker 300 | – |
| 7 | Leuchtblumen 60 (3) | Fensterwand 10 (1) |
| 8 | Airhockey 400 (4) | – |
| 10 | Sessel 60 (2) | – |
| 12 | Bäumchen 80 (3) | – |

### 4.7 Planetenmarken und Rückbau-Prämien [Code `Progression/PlanetMarks.cs`, `Progression/DismantlePlan.cs`]

Einmalige Credits für den insgesamt entfernten Planeten, nie Material. Bis 10 Mio. m³ zählen Kubikmeter, darüber Prozent.

| Marke | ×1 | ×1,5 | ×2 | ×3 | ×5 | ×7,5 |
|---|---|---|---|---|---|---|
| 100 m³ | 5 | 5 | 10 | 10 | 15 | 20 |
| 1 000 m³ | 40 | 40 | 50 | 60 | 80 | 100 |
| 10 000 m³ | 150 | 150 | 200 | 250 | 300 | 400 |
| 100 000 m³ | 600 | 600 | 700 | 800 | 1 000 | 1 200 |
| 1 Mio. m³ | 1 500 | 1 500 | 1 500 | 2 000 | 2 000 | 2 500 |
| 10 Mio. m³ | 5 000 | – | – | – | – | – |

- **Prozentmarken** (Küstenwelt: 10 bis 95 %): 60 000 Cr je volle 10 %, 25 000 Cr je 5 % dazwischen.
- **Rückbau** nach Stufe 12: zehn Etappen zu je 10 %, die letzte endet mit dem Finale bei 99 %. Die Etappen zahlen nichts Eigenes, ihre Prämien sind
  die Prozentmarken.
- **Vorgabe:** Was die Marken bis zu einer Stufe zahlen, bleibt unter 5 % ihres Vertragsbodens [Ziel]; Prüfung `PlanetMarksTests.MarksStaySmallAgainstTheContractsAtEveryStage`.

## 5. Ausrüstungsannahme je Stufe [Sim]

Was zu Beginn der Stufe kaufbar ist und bezahlt werden kann. Prüfung: `StageEquipmentIsOnSaleWhenTheStageStarts`.

| Stufe | Werkzeug | Rohrate m³/min | Rucksack m³ | Uplink | Bewegung | Weg m | je Spieler m³/min | Engpass Spieler |
|---|---|---|---|---|---|---|---|---|
| 1 | Handbohrer St. 0 | 50 | 24 | – | zu Fuß | 71 | 22 | Weg |
| 2 | Handbohrer St. 1 | 100 | 32 | – | zu Fuß | 71 | 34 | Weg |
| 3 | Handbohrer St. 3 | 350 | 60 | – | zu Fuß zur Kette | 34 | 125 | Weg |
| 4 | Saugrüssel St. 0 | 240 | 120 | – | zu Fuß zur Kette | 34 | 148 | Abbau |
| 5 | Saugrüssel St. 0 | 240 | 120 | – | Schwebe-Bike zur Kette | 85 | 150 | Abbau |
| 6 | Saugrüssel St. 3 | 540 | 170 | – | Schwebe-Bike | 128 | 227 | Weg |
| 7, 8 | Saugrüssel St. 3 | 540 | 250 | U2 | Schwebe-Bike | 170 | 276 | Uplink |
| 9 | Doppelrotor St. 1 | 900 | 400 | U3 | Schwebe-Bike | 170 | 485 | Uplink |
| 10 | Doppelrotor St. 1 | 900 | 650 | U4 | Schwebe-Bike | 198 | 781 | Uplink |
| 11 | Doppelrotor St. 4 | 1 320 | 650 | U4 | Schwebe-Bike | 227 | 795 | Uplink |
| 12 | Doppelrotor St. 4 | 1 320 | 1 100 | U5 | Schwebe-Bike | 227 | 1 320 | Abbau |
| Rückbau | Doppelrotor St. 4 | 1 320 | 2 000 | U5 | Schwebe-Bike | 227 | 1 320 | Abbau |

## 6. Rechenbeispiele früh / mittel / Ende [Sim]

Prüfung: `EarlyMidLateThroughput_SoloAndFour`.

| | Früh (Stufe 1) | Mittel (Stufe 9) | Ende (Stufe 12) |
|---|---|---|---|
| Ausrüstung | Handbohrer St. 0, Rucksack 24, zu Fuß 25 m | Doppelrotor St. 1, Rucksack 400, U3, Bike 170 m | Doppelrotor St. 4, Rucksack 1 100, U5, Bagger |
| Rohabbau | 50 m³/min | 900 m³/min | 1 320 m³/min |
| Füllzeit | 29 s | 27 s ohne, 40 s mit Uplink | Uplink hält mit |
| Lieferung solo | 34 m³/min | 394 ohne, 300 stehend, **485** pendelnd | 1 320 m³/min |
| Engpass solo | Abbau (nah) | Uplink | Abbau |
| Zu viert | 134 | 1 940 | 10 880 mit Bagger |

## 7. Kampagne Küstenwelt (r 340 m, 170,8 Mio m³) [Sim]

Solo, Leviathan wie geplant (450 000 m³/min). Volumen samt Abraum und Räumung, ohne Wasser.

| Schritt | Volumen m³ | Durchsatz m³/min | Engpass | Fördern min | Suchen/Bauen min | Pumpen min | Summe min |
|---|---|---|---|---|---|---|---|
| 1 Landevertrag | 35 | 22 | Weg | 2 | 6 | – | 7 |
| 2 Werkzeugschmiede | 944 | 34 | Weg | 28 | 18 | – | 45 |
| 3 Absaugtechnik | 2 336 | 125 | Weg | 19 | 32 | – | 51 |
| 4 Werkstatthalle | 2 880 | 148 | Abbau | 19 | 47 | – | 67 |
| 5 Erste Ebbe | 900 | 150 | Abbau | 6 | 25 | 60 | 68 |
| 6 Roboterwerk | 8 400 | 227 | Weg | 37 | 52 | – | 89 |
| 7 Kristallresonator | 18 200 | 796 | Ketten/Maschinen | 23 | 65 | – | 88 |
| 8 Tagebauwerk | 95 400 | 1 416 | Ketten/Maschinen | 67 | 56 | – | 124 |
| 9 Große Ebbe | 64 660 | 1 795 | Ketten/Maschinen | 36 | 83 | 41 | 119 |
| 10 Legierungsschmelze | 573 900 | 6 381 | Ketten/Maschinen | 90 | 91 | – | 181 |
| 11 Trockenes Meer | 5 124 000 | 65 555 | Orbit-direkt | 78 | 83 | 25 | 161 |
| 12 Kernbohrung | 4 825 000 | 71 280 | Orbit-direkt | 68 | 80 | – | 147 |
| Rückbau bis zum Finale | 158 375 345 | 461 280 | Orbit-direkt | 343 | 20 | – | 363 |
| **Summe** | | | | | | | **25,2 h** |

Zu viert dauern die Schritte 6 / 14 / 17 / 24 / 63 / 30 / 34 / 49 / 63 / 72 / 103 / 86 / 339 min = **15,0 h**. Mit dem gemessenen Leviathan
(245 000 m³/min, QA-008 [gemessen]) sind es **29,7 h** solo und 19,1 h zu viert: solo knapp unter der Grenze von 30 h.

Zum Vergleich der Stand mit 18 Aufträgen (22.12.2026): 22,1 / 12,8 h geplant, 26,8 / 17,1 h gemessen.

## 8. Härte und Sackgassen

Tabelle je Stufe in `GEOLOGIE.md` §4. Kurz: Stufen 1–6 brauchen H1, 7 H2 (Kristall), 8 und 9 H3 (Titan), 10 H4 (Gold, Alien-Legierung),
12 H5 (Kern). Untergrenzen: **H3 ab 7, H4 ab 8, H5 ab 10** (vorher 5 / 9 / 13). Der billigste Pflichtweg liegt überall unter 70 % des
Vertragsbodens (`NoDeadEndBeforeHardnessGates`).

In der Welt gezählt (`StarterEarth`, 24.12.2026 [gemessen]):

- **Eisen für Stufe 2:** In H1 liegen im Umkreis von 60 m nur 25 m³ Eisen, alle in einem Ausbiss; bis 90 m kommt nichts dazu. In H2 sind es
  567 m³. Darum verlangt Stufe 2 nur 12 m³, und Handbohrer St. 3 (H2) ist schon ab Stufe 1 kaufbar: Wer das Eisen des Ausbisses
  verkauft hat, kommt mit dem Startwerkzeug weiter. Die Dauer der Stufe kommt aus dem Stein.
- **Kupfer** in H1: 389 m³ bis 60 m. **Quarz** in H1: 139 m³.
- **Kristall für Stufe 7:** In H2 der Kristallsteppe 844 m³ in 67 verdeckten Nestern von höchstens 20 m³, 10–13 m tief, meist 150–290 m
  von der Basis. 200 m³ sind also rund elf Funde.
- **Biomasse für Stufe 6:** 0,2–0,5 m³ je Baum, 40 m³ sind etwa 115–120 Bäume.

## 9. Was das Modell nicht belegt

- Such- und Bauzeiten sind geschätzt und machen bis Stufe 7 mehr als die Hälfte der Zeit aus.
- Die Ausbaulizenzen (4-facher Stufenpreis, Abschnitt 4.2a) fehlen in den Ausgaben.
- Das Modell prüft Käufe gegen den Stufenlohn und den Vertragsboden, simuliert aber kein Konto über die ganze Kampagne.
- „Zu viert“ ist eine Rechnung mit gleich guter Ausrüstung für alle.

## 10. Abgleich Modell ↔ Spiel

`ProgressionBalance` liest Preise, Schwellen und Härtestufen seit dem 24.12.2026 direkt aus den Katalogen (`HandToolCatalog`,
`RobotCatalog`, `VehicleBay`, `VehicleUpgrades`, `Consumables`) und die Stufen aus `StageGate`; gespiegelt ist nur noch die Rucksacktabelle,
weil sie in einem Asset liegt. `ProgressionMirrorTests` vergleicht sie mit `ToolUpgrades.asset` und prüft Untergrenzen, Laderäume,
Schwarmgröße, Dauerraten und den spröden Fels (`Clearance.IsBrittle`).

Nicht abgeglichen, weil nur gerechnet: Rohraten der Tap-Werkzeuge bei 50 Einsätzen/min und die Aufnahme des Baggers
(≈ 5 600 m³/min [Sim]; im Autopilot gemessen 1 485 m³/min, siehe `Docs/Reports/QA-009-Bildrate-Tagebau.md`).

## 11. Offener Spieltest (braucht Menschen)

- Stoppuhr für Stufe 1 bis 4: 8 min, 55 min, 1 h 50, 3 h?
- Stufe 2: Ermüden rund 940 m³ mit dem Handbohrer? Findet man die 12 m³ Eisen ohne Hilfe?
- Stufe 5: Wie fühlt sich die Pumpzeit an (60 min mit zwei Uferpumpen, davon solo gut die Hälfte neben anderer Arbeit)? Zu viert wartet man
  fast die ganze Stunde.
- Stufe 6: Sind rund 120 Bäume für 40 m³ Biomasse zu viel?
- Stufe 7: Findet man elf Kristallnester mit Sonar, Erzpeilung und Vermessung in vertretbarer Zeit?
- Sind die Werkzeugpreise samt Ausbaulizenzen ein Ziel oder eine Wand?
- Finale solo mit dem echten Leviathan-Tempo: bleibt es unter 30 h?
- Koop zu zweit: persönliche Käufe aus einer gemeinsamen Kasse.
- Schwenk- und Vorschubgefühl des Baggers; Rampenzugang.
