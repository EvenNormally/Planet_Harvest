# Balancing-Modell der Kampagne

> **Maßgeblich (24.12.2026):** Das gebaute Spiel ist die Küstenwelt mit **r 340 m** und **12 Kanonenstufen**. Ergebnis: **25,2 h solo,
> 15,0 h zu viert** (Leviathan wie gemessen: 29,7 / 19,1 h) [Sim, in Unity gerechnet]. Stufentabelle, Meilensteine, Ausrüstung und
> Schritte stehen in `PROGRESSION.md`, die Regeln der Küstenwelt im letzten Abschnitt hier. Alles zu r 120 m und r 150 m und alle Tabellen
> mit sechs Akten sind **historische Modellstände** zum Vergleich.

Code: `Assets/_Game/Progression/Balancing/CampaignModel.cs`, Test: `Tests/EditMode/CampaignModelTests.cs`
(schreibt `KAMPAGNE_TABELLE.md` und `KAMPAGNE_RADIEN.csv` neu, wenn `PLANET_HARVEST_BALANCING_REPORT` auf diesen
Ordner zeigt).

**Umstellung 03.12.2026 (Progression):** Das Modell rechnet den Abbau nicht mehr als kostenlos. Ausrüstung je Akt,
Stufentabellen, Meilensteine, Rechenbeispiele und die neuen Ergebnisse stehen in `PROGRESSION.md`; die Sackgassen-
Prüfung in `GEOLOGIE.md`. Die Ergebnistabellen weiter unten sind **vor der Umstellung gerechnet** und bleiben als
Vergleich stehen.

**Umstellung 22.12.2026 (Orbitalkanone, ENTSCHEIDUNGEN #362 ff.):** Die Kabine ist entfallen, die Anlage begrenzt den Durchsatz nicht
mehr. Küstenwelt jetzt 22,1 h solo und 12,8 h zu viert (gemessener Leviathan 26,8 / 17,1 h), `Default()` bei r 150 m
27,3 / 16,7 h [Sim]. Alle Kabinenwerte in den älteren Ergebnissen unten sind abgelöst.

**Umstellung 24.12.2026 (12 Stufen):** `CampaignModel.CoastWorld(program)` rechnet einen Schritt je Stufe statt eines Akts, dazu den
Rückbau bis zum Finale (99 %), und liest die Mengen aus dem Auftrags-Asset. Neu sind Pumpzeiten (Wasser läuft neben dem Graben, nur der Rest
wird gewartet) und die Zeit je Stufe (`CampaignEstimate.StageMinutes`). `Default()` bleibt ein Vergleichsmodell mit seinen eigenen
24 Aufträgen in sechs Akten und hat mit der Stufenliste des Spiels nichts zu tun.

## Rechenweg (`Default()`, sechs Akte)

Ein Akt dauert *Volumen / Durchsatz + Suchen/Bauen*.

- **Volumen** = Mindestmengen der Aufträge × (1 + Abraum) + Räumungsanteil × Planetenvolumen; der letzte Akt räumt
  den Rest bis 99,5 % (Finale).
- **Durchsatz** = Rucksäcke + Ketten × 120 m³/min + Großmaschinen + Orbit-direkt,
  begrenzt durch das Terrain-Budget.
- **Rucksack-Rundlauf (neu)** = Kapazität / (Kapazität / Rohrate des Werkzeugs + 2 × Weg / Tempo + 1,55 s Abladen).
  Mit Rucksack-Uplink U: Rohrate R, wenn der Uplink mithält, sonst das Bessere aus „stehen“ (U) und „pendeln“
  (R·C / (C + (R − U)·T)). Vor der Umstellung: Kapazität / (2 × Weg / Tempo + 2,85 s), weil „zwei Schläge den
  Rucksack füllen“. **„Abbau ist nie der Engpass“ gilt nicht mehr:** früh begrenzt der Abbau (nah) bzw. der Weg (fern),
  danach Ketten und Maschinen (zu viert in Akt 2 der Uplink), im Finale die Orbit-direkt-Geräte.
- **Suchen/Bauen**: geschätzte Minuten je Akt (neue Vorkommen finden, Höhlen/Reservoire freilegen, Ketten und
  Maschinen bauen und umsetzen); Wege und Suchzeit wachsen linear mit dem Radius.
- **Mehrere Spieler**: Rucksäcke × Spielerzahl; Suchen/Bauen ÷ (1 + 0,5 × weitere Spieler); Maschinenleistung
  × (1 + 0,5 × weitere Spieler); das Terrain-Budget bleibt gemeinsam. „Zu viert“ ist eine Modellrechnung;
  das Spiel hat Host + einen Gast.
- **Meilensteine (Stand 22.12.2026, für das Spiel ersetzt durch `PROGRESSION.md` §3)**: erster Kauf = Handbohrer Stufe 1 (15 Cr) nach 18 m³ Stein (12 m³ Kapsel, 6 m³
  Sofortverkauf = 15 Cr, aus dem Auftrags-Asset gelesen) + 1 min Station, in aktiven Minuten; erste größere Maschine = Bohrroboter
  nach Auftrag 3 für 80 Cr; dazu erste gesperrte Schicht, Saugrüssel, Uplink U1, H3, Rampe, Tagebau, H4, Finale
  (`PROGRESSION.md`, Abschnitt 3). Vor der Umstellung: Einführung 9 min + Landevertrag (50 m³, 90 Credits, feste
  Konstanten, die nicht mehr zum Asset passten) + 2 min Bank; Bohrroboter nach Auftrag 4 bzw. 1.

## Annahmen, die im Spieltest geprüft werden müssen

| Annahme | Wert | Wirkung |
| --- | --- | --- |
| Suchen/Bauen je Akt (solo, r 120) | 36 / 70 / 120 / 150 / 130 / 85 min | Hauptanteil der Akte 1–4 |
| Großmaschinen | 0 / 0 / 0 / 1 500 / 9 000 / 16 000 m³/min | Großbohrer, Tagebau, Bohrkranz (M3) |
| Terrain-Budget | 20 000 m³/min ≈ 333 Zellen/s | Messung in QA-006 |
| Räumung Akt 5 | 25 % des Planeten | Rest im Akt 6 |

## Ergebnis (historisch: gerechnet vor der Umstellung, kleine Testwelten)

Nach der Umstellung [Sim, von Hand mit den Modellformeln, Test nicht gelaufen]: `Default()` ergibt bei r 150 m
≈ 27,4 h solo und ≈ 19 h zu viert, bei r 160 m ≈ 31,1 h; der Test `ChosenRadiusIsTheLargestCandidateInsideTheThirtyHourCorridor`
wählt damit weiter r 150 m. `CampaignModelTests.WritesTheBalancingTableOnRequest` schreibt die neuen Tabellen.

Damals gewählt (vor der Umstellung, historisch): der kleinste Kandidat, mit dem die Solo-Kampagne mindestens 15 h dauert: **r = 120 m**
(7,24 Mio. m³, 15,7-fach). 144 m läge bei 26 h, 160 m mit 32,7 h über dem Zielkorridor 15–30 h.

| Radius m | solo h | zu viert h |
| --- | --- | --- |
| 48 | 7,7 | 4,0 |
| 64 | 8,9 | 4,6 |
| 80 | 10,8 | 5,8 |
| 96 | 13,5 | 7,7 |
| **120** | **19,0** | **11,7** |
| 144 | 26,4 | 17,3 |
| 160 | 32,7 | 22,2 |

Radius 120 m · Planetenvolumen 7.238.229 m³ · 1 Spieler · **19,0 h**

| Akt | Volumen m³ | Durchsatz m³/min | Fördern min | davon von Hand | Suchen/Bauen min | Summe min | Credits |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 Landung und Prüfung | 400 | 57 | 7 | 14 % | 45 | 52 | 1.600 |
| 2 Logistik aufbauen | 2.715 | 282 | 10 | 7 % | 70 | 80 | 4.344 |
| 3 Flüssigkeiten erschließen | 3.425 | 539 | 6 | 2 % | 120 | 126 | 8.563 |
| 4 Industrielle Expansion | 16.600 | 2.250 | 7 | 0 % | 150 | 157 | 19.920 |
| 5 Planetarer Rückbau | 2.189.557 | 10.099 | 217 | 1 % | 130 | 347 | 109.478 |
| 6 Der letzte Brocken | 4.989.341 | 17.099 | 292 | 1 % | 85 | 377 | 99.787 |

Erstes Upgrade nach 11,9 min, erste größere Maschine nach 54 min.

Radius 120 m · Planetenvolumen 7.238.229 m³ · 4 Spieler · **11,7 h**

| Akt | Volumen m³ | Durchsatz m³/min | Fördern min | davon von Hand | Suchen/Bauen min | Summe min | Credits |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 1 Landung und Prüfung | 400 | 100 | 4 | 15 % | 23 | 27 | 1.600 |
| 2 Logistik aufbauen | 2.715 | 400 | 7 | 16 % | 28 | 35 | 4.344 |
| 3 Flüssigkeiten erschließen | 3.425 | 600 | 6 | 7 % | 48 | 54 | 8.563 |
| 4 Industrielle Expansion | 16.600 | 2.500 | 7 | 1 % | 60 | 67 | 19.920 |
| 5 Planetarer Rückbau | 2.189.557 | 12.000 | 182 | 2 % | 52 | 234 | 109.478 |
| 6 Der letzte Brocken | 4.989.341 | 20.000 | 249 | 1 % | 34 | 283 | 99.787 |

Erstes Upgrade nach 11,2 min, erste größere Maschine nach 29 min.

## Küstenwelt r 340 m, 12 Stufen (maßgeblich, 24.12.2026)

Code: `CampaignModel.CoastWorld(program)`. Tests: `ProgressionBalanceTests.EveryStageLandsNearItsTargetTime`,
`LogisticsTierTests.TheCoastWorldCampaignReachesTheFinaleInFifteenToThirtyHours` (schreibt `KAMPAGNE_KUESTENWELT.md`, wenn
`PLANET_HARVEST_BALANCING_REPORT` gesetzt ist).

| Akt | Stufen | Volumen m³ (ohne Wasser) | Wasser m³ | solo min | zu viert min |
| --- | --- | --- | --- | --- | --- |
| 1 | 1–2 | 979 | – | 53 | 20 |
| 2 | 3–5 | 6 116 | 12 000 | 185 | 104 |
| 3 | 6–7 | 26 600 | – | 177 | 64 |
| 4 | 8–9 | 160 060 | 60 000 | 243 | 112 |
| 5 | 10–11 | 5 697 900 | 160 000 | 342 | 174 |
| 6 | 12 und Rückbau | 163 200 345 | – | 511 | 425 |

- **Planetenvolumen** 170,8 Mio m³ (gebackene Zellzahl von `StarterEarth`), Finale bei 99 %.
- **Räumung:** Stufe 11 räumt nebenbei 3 % des Planeten; der Rückbau nach Stufe 12 trägt 93 % des Planeten und gut 6 h.
- **Orbit-direkt:** Singularität ab Stufe 11 60 000 m³/min, Leviathan im Rückbau 450 000 m³/min (Plan) oder 245 000 (gemessen, QA-008).
- **Wasser:** 200 m³/min in Stufe 5 (zwei Uferpumpen), 1 470 in Stufe 9. In Stufe 5 bestimmt die Pumpe die Dauer, sonst nicht.
- **Knapp:** Mit dem gemessenen Leviathan liegt das Finale solo bei 29,7 h. Längere Stufen oder ein langsamerer Rückbau reißen die 30 h.

## Küstenwelt r 340 m, sechs Akte (historisch, 02.12.2026, ENTSCHEIDUNGEN.md #124)

Code: `CampaignModel.CoastWorld()`, Test: `LogisticsTierTests.TheCoastWorldCampaignReachesTheFinaleInFifteenToThirtyHours`
(schreibt `KAMPAGNE_KUESTENWELT.md`, wenn `PLANET_HARVEST_BALANCING_REPORT` gesetzt ist). Die Tabellen oben
(r 120/150, `Default()`) bleiben als Vergleich stehen; maßgeblich ist seit dem 24.12.2026 der Abschnitt darüber.

Neu gegenüber `Default()`:

- **Planetenvolumen** 170,8 Mio m³ (gebackene Zellzahl von `StarterEarth`, nicht die Kugelformel).
- **Kabine aus den Logistikstufen** (abgelöst, #362/#364; `LogisticsTiers`): eine Containerladung je 6-s-Rundfahrt, Stein-Container
  12 × Faktor 1 / 4 / 10 / 25 / 100 / 250 → 120 / 480 / 1 200 / 3 000 / 12 000 / 30 000 m³/min.
- **Orbit-direkt-Durchsatz** (Singularitäts-Werfer, Leviathan) kommt zu Händen, Ketten und Maschinen hinzu, begrenzt nur durch das
  Terrain-Budget: Akt 5 60 000 m³/min, Akt 6 450 000 m³/min, Budget 1,2 Mio m³/min (Plan, Messung QA-008).
- **Suchzeiten** kürzer als in `Default()` (20 / 25 / 40 / 45 / 35 / 20 min bei r 120, skaliert ×2,83), weil die
  gebackene Welt die ersten Adern an die Basis legt und Fernwerkzeuge Vorkommen aus 9–18 m erreichen. **Annahme für den
  Spieltest.**
- Räumungsanteile 0 / 0,005 % / 0,05 % / 0,2 % / 3 % des Planeten in den Akten 1–5, Akt 6 räumt den Rest bis 99,5 %.

**Nach der Umstellung (03.12.2026, noch mit Kabine; aktuelle Werte oben) [Sim]:** 22,6 h solo, 15,1 h zu viert (Leviathan wie geplant); mit dem gemessenen
Leviathan-Durchsatz aus QA-008 (245 000 statt 450 000 m³/min) 27,4 h solo, 19,4 h zu viert. Erster Kauf nach 2,0 min
aktiv, Bohrroboter (ab Auftrag 3) nach 60 min. Bewegung in den Akten 2–6 jetzt HoverBike 10,4 m/s (vorher 9,6 m/s).

Die folgende Tabelle ist **vor der Umstellung** gerechnet:

Radius 340 m · Planetenvolumen 171.600.000 m³ · 1 Spieler · **22,9 h**

| Akt | Volumen m³ | Durchsatz m³/min | Fördern min | davon von Hand | Suchen/Bauen min | Summe min |
| --- | --- | --- | --- | --- | --- | --- |
| 1 Landung und Prüfung | 204 | 38 | 5 | 7 % | 70 | 75 |
| 2 Logistik aufbauen | 9.300 | 210 | 44 | 15 % | 86 | 130 |
| 3 Flüssigkeiten erschließen | 86.570 | 1.054 | 82 | 3 % | 138 | 220 |
| 4 Industrielle Expansion | 345.556 | 3.000 | 115 | 1 % | 168 | 283 |
| 5 Alien-Technik | 5.297.600 | 67.032 | 79 | 0 % | 139 | 218 |
| 6 Planetenvernichtung | 165.002.770 | 460.032 | 359 | 1 % | 87 | 445 |

Erstes Upgrade nach 12,3 min, erste größere Maschine (Bohrroboter, Auftrag 1) nach 21 min.
Zu viert: **15,2 h** (Akte 35 / 54 / 127 / 182 / 129 / 383 min).

Folgen: Akt 6 trägt 96 % des Planeten und gut 6 h der Spielzeit; ohne Leviathan (nur Singularität) läge Akt 6 bei
etwa 30 h. Der Durchsatz steigt von Akt zu Akt (38 → 460 000 m³/min, gut 12 000-fach).
