# Ausrüstung · Bestand Stand `main` (9d25e6d), 02.12.2026

Bestandsaufnahme für den Auftrag „Alien-Fahrzeuge, Werkzeuge, Bugfixes“ (Paket 0). Alle Werte aus dem Code bzw. den
ScriptableObjects. Rohraten der Handwerkzeuge stammen aus `DURCHSATZ.md` (Zellen je Schlag, gezählt mit `DrillStroke.Cut`).
Status: **spielbar** = kaufbar und im Spiel nutzbar, **nur Modell** = FBX/Prefab vorhanden, aber kein Spielcode,
**geplant** = Konzept dieses Auftrags (noch nicht gebaut).

Freischaltung heißt überall „nach N erfüllten Elevator-Aufträgen“ (`EarthFreight.CompletedContracts`). Es gibt heute
12 Aufträge in den Akten 1–4 (`ScriptableObjects/ElevatorContracts_Akt1.asset`).

## 1. Handwerkzeuge (`Player/MiningTools.cs`, Enum `MiningTool`)

Schnittformen für alle Werkzeuge gleich (`DrillProfile`: Mulde, Tunnel, Scheibe; Taste R). Upgrades gelten für alle
Werkzeuge zusammen (`ScriptableObjects/ToolUpgrades.asset`): Radius ×1 / 1,2 / 1,4 / 1,65, Tempo ×1 / 1,3 / 1,6 / 2,0,
Rucksack 24 / 32 / 44 / 60 m³.

| # | Werkzeug | Status | Preis | ab Auftrag | Reichweite | Takt s | Schnittfaktor | Mulde Oberfläche m³ | Rohrate m³/min (Radius 0 / 3) |
|---|---|---|---|---|---|---|---|---|---|
| 0 | Handbohrer (HandDrill) | spielbar | 0 | 0 | 5 m | 0,65 | 1,0 | 14 | 1 292 / 3 600 |
| 1 | Laserpickel (LaserPick) | spielbar | 20 | 0 | 8 m | 0,46 | 1,2 | 18 | 2 348 / 7 696 |
| 2 | Bohrhandschuh (DrillGlove) | spielbar | 50 | 0 | 6 m | 0,24 | 1,45 | 23 | 5 750 / 27 000 |
| 3 | Saugrüssel (SuctionTrunk) | spielbar | 90 | 4 | 4 m | 0,30 | 1,75 | 51 | 10 200 / 36 200 |
| 4 | Plasmabohrer (PlasmaDrill) | spielbar | 160 | 6 | 7 m | 0,18 | 1,6 | 39 | 13 000 / 49 333 |
| 5 | Doppelrotor (TwinRotorDrill) | spielbar | 260 | 9 | 6 m | 0,13 | 1,9 | 51 | 23 538 / 105 692 |
| – | Restscanner (ResidueScanner) | spielbar (Taste Z) | – | alle Aufträge oder 90 % | – | – | – | – | kein Abbau |

Ein voller Rucksack beendet den Schlag (kein Überlauf). Effektiver Durchsatz ist durch die Logistik begrenzt
(Rucksack-Rundlauf 36–280 m³/min zu Fuß, siehe `DURCHSATZ.md` §2).

## 2. Verbrauchsgüter (`Player/Consumables.cs`)

| Gerät | Status | Preis | Wirkung |
|---|---|---|---|
| Dynamit | spielbar | 4 Cr je Stange (Bündel 5, Start 5, max. 20) | Kugel r 3,5 / 4,5 / 5,5 m (Sprengladung 0 / 60 / 140 Cr), über `ExcavationScheduler`; Überlauf direkt in den Orbit |

## 3. Fahrzeuge (`Vehicles/VehicleBay.cs`, Enum `VehicleKind`)

| # | Fahrzeug | Status | Preis | ab Auftrag | Fortbewegung | Abbau | Laderaum | Größe B×H×L | Fahrt / Abbau m/s |
|---|---|---|---|---|---|---|---|---|---|
| 0 | HoverBike | spielbar | 150 | 2 | Laufphysik ×2,6 | – | – | 1,6×1,2×2,6 | – |
| 1 | HoverHauler | spielbar | 420 | 10 | Laufphysik ×2,0 | – | **keiner** | 1,6×1,2×2,6 | – |
| 2 | Riesenbohrer (DrillTank) | spielbar | 900 | 5 | kinematisch, Voxel-Bodenfolge | Röhre r 4 m, Neigung −45…+30° | 1 500 m³ | 5,5×4,5×10 | 6 / 2,5 |
| 3 | Schaufelradbagger (BucketWheelDrill) | spielbar | 1 600 | 8 | kinematisch, Voxel-Bodenfolge | liegender Zylinder r 7 m auf fester Sohle | 4 000 m³ | 8×7×14 | 4,5 / 2,2 |

Großfahrzeuge graben alle 0,25 s eine Kapsel über `ExcavationScheduler` (ohne Überlauf) und entladen nur an
angeschlossenen Sammeltrichtern (`BeamNetwork.Feed`, nur das Material der Kette). Kein Rufen, kein Mitfahrer.
Rohrate Riesenbohrer ≈ π · 4² · 2,5 · 60 ≈ 7 500 m³/min, Schaufelradbagger ≈ 2 · 7 · Sohle · 2,2 · 60 (≈ 6 000 m³/min bei 2,5 m Sohle).

## 4. Maschinen und Logistik

| Gerät | Status | Preis | ab Auftrag | Kennwerte | effektiv |
|---|---|---|---|---|---|
| Bohrroboter (`ScriptableObjects/DrillRobot.asset`) | spielbar | 80 | 1 | Bereich 8×8×4, Scheibe Faktor 1,2 je 0,8 s, Trichter 12 m³, Schutzradius 11 m, Entladen ≤ 7 m | ≤ 120 m³/min (Kette) |
| Großroboter (`Machines/GiantRobotSpec`, Code) | spielbar (Baumodus H) | 1 200 | 6 | Bereich bis 64×64×32, Kapsel r 3 m, Raster 4 m, 1,2 s Pause, Trichter 600 m³, bis 6 Stück | ≤ 120 m³/min je Kette |
| Traktorstrahl-Kette | spielbar | – | Akt 2 | 1 m³ je 0,5 s, Port in 10 m Reichweite | 120 m³/min |
| Pumpe | spielbar | – | Akt 3 | 1 m³ je 1,5 s, Tank 10 m³ | 40 m³/min |
| Kabine | spielbar | – | – | eine Containerladung je Fahrt (2 × 3 s) | 20–200 m³/min je Material |

## 5. Nur als Modell vorhanden (`Assets/_Game/Art/Models/…`)

| Modell | Ordner | Verwendung heute |
|---|---|---|
| TunnelBorer, LaserDrillTower, SeismicHammer, CoreDrillRig | `Drills/` | keine (drei davon als „bald“-Platzhalter in der Bank) |
| CrawlerExcavator, MegaDrillRing | `Machines/` | keine |
| Rover, AntigravCart, TowDrone, GravitySling, SuctionTube_* | `Transport/` | keine |
| MiningMech | `Vehicles/` | Körper des Großroboters |
| OrbitalHarvester | `Vehicles/` | Raumstation und Finale |

## 6. Geplant (dieser Auftrag, Konzept im Plan)

| Gerät | Art | Rolle |
|---|---|---|
| Resonanzgabel, Plasma-Peitsche, Gravitationsgreifer, Phasen-Zerleger, Nanit-Schwarm, Singularitäts-Werfer | Werkzeuge 6–11 | Alien-Abbauprinzipien, Endgame-Werkzeug Singularität |
| Schwebe-Sammler, Kristall-Krabbler, Leviathan „Kernbrecher“ | Fahrzeuge 4–6 | Transport, Abbau, Endgame |

## 7. Engpässe (Befund)

1. Abbau ist nie der Engpass; Rucksack, Kette und Kabine begrenzen den Fortschritt auf etwa 200 m³/min.
2. Die Welt hat r 340 m und laut Bake 171,6 Mio feste Zellen (ENTSCHEIDUNGEN #101). Bei 200 m³/min wären 99,5 %
   erst nach über 14 000 h erreicht; das Finale ist ohne neue Logistik nicht erreichbar.
3. Bank und Inventar zeigen fest 6 Karten, die Hotbar höchstens 10 Kacheln (heute schon 11 Einträge, der Roboter fällt
   heraus). Neue Werkzeuge und Fahrzeuge brauchen dort Seiten bzw. eine Auswahl.
