# Balancing-Modell der Kampagne (Paket 1)

Code: `Assets/_Game/Progression/Balancing/CampaignModel.cs`, Test: `Tests/EditMode/CampaignModelTests.cs`
(schreibt `KAMPAGNE_TABELLE.md` und `KAMPAGNE_RADIEN.csv` neu, wenn `PLANET_HARVEST_BALANCING_REPORT` auf diesen
Ordner zeigt).

## Rechenweg

Ein Akt dauert *Volumen / Durchsatz + Suchen/Bauen*.

- **Volumen** = Mindestmengen der Aufträge × (1 + Abraum) + Räumungsanteil × Planetenvolumen; der letzte Akt räumt
  den Rest bis 99,5 % (Finale).
- **Durchsatz** = min(Rucksäcke + Ketten × 120 m³/min + Großmaschinen, Kabinenleistung des Akts,
  Terrain-Budget 20 000 m³/min). Rucksack-Rundlauf = Kapazität / (2 × Weg / Tempo + 2,85 s Abladen und Abbau) –
  Abbau selbst ist nie der Engpass (`DURCHSATZ.md`).
- **Suchen/Bauen**: geschätzte Minuten je Akt (neue Vorkommen finden, Höhlen/Reservoire freilegen, Ketten und
  Maschinen bauen und umsetzen); Wege und Suchzeit wachsen linear mit dem Radius.
- **Mehrere Spieler**: Rucksäcke × Spielerzahl; Suchen/Bauen ÷ (1 + 0,5 × weitere Spieler); Maschinenleistung
  × (1 + 0,5 × weitere Spieler); Kabine und Terrain-Budget bleiben gemeinsam.
- **Meilensteine**: erstes Upgrade = Einführung 9 min + Landevertrag (50 m³, 90 Credits) + Weg zur Bank 2 min;
  erste größere Maschine = Bohrroboter nach Auftrag 4 für 150 Credits.

## Annahmen, die im Spieltest geprüft werden müssen

| Annahme | Wert | Wirkung |
| --- | --- | --- |
| Suchen/Bauen je Akt (solo, r 120) | 36 / 70 / 120 / 150 / 130 / 85 min | Hauptanteil der Akte 1–4 |
| Kabinenleistung je Akt | 100 / 400 / 600 / 2 500 / 12 000 / 20 000 m³/min | verlangt mitwachsende Kabine (Elevator-Stufen, M1/M3) |
| Großmaschinen | 0 / 0 / 0 / 1 500 / 9 000 / 16 000 m³/min | Großbohrer, Tagebau, Bohrkranz (M3) |
| Terrain-Budget | 20 000 m³/min ≈ 333 Zellen/s | Messung in QA-006 |
| Räumung Akt 5 | 25 % des Planeten | Rest im Akt 6 |

## Ergebnis

Gewählt wird der kleinste Kandidat, mit dem die Solo-Kampagne mindestens 15 h dauert: **r = 120 m**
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
