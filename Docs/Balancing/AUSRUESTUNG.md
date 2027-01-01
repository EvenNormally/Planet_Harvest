# Ausrüstung · Bestand Stand `main` (9d25e6d), 02.12.2026

Bestandsaufnahme für den Auftrag „Alien-Fahrzeuge, Werkzeuge, Bugfixes“ (Paket 0). Alle Werte aus dem Code bzw. den
ScriptableObjects. Rohraten der Handwerkzeuge stammen aus `DURCHSATZ.md` (Zellen je Schlag, gezählt mit `DrillStroke.Cut`).
Status: **spielbar** = kaufbar und im Spiel nutzbar, **nur Modell** = FBX/Prefab vorhanden, aber kein Spielcode,
**geplant** = Konzept dieses Auftrags (noch nicht gebaut).

> **Aktueller Stand 24.12.2026 (12 Kanonenstufen).** Preise, Schwellen und Stufen aller Geräte stehen in `PROGRESSION.md` (§2.2 was jede
> Stufe freischaltet, §4 Stufentabellen) und für Gebäude in `LOGISTIK.md` §5. Kurzfassung in Abschnitt 0; ab Abschnitt 1 folgt der
> Bestand vom 02.12.2026 zum Vergleich, „ab Auftrag“ zählt dort die alte Liste mit 18 Aufträgen.
> Stand der Tabellen: 24.12.2026, Schwellen geändert am 31.12.2026 (hier: Großroboter 6 → 7).
>
> **Stand vor der Umstellung (Progression, 03.12.2026).** Die Tabellen unten beschreiben den Code vom 02.12.2026.
> Mit der Umstellung gelten Einzelstufen je Werkzeug und je Fahrzeug, Härteklassen, ein Rucksack bis 2 000 m³ und der
> Rucksack-Uplink. Alle neuen Stufentabellen mit Preis und Auftragsschwelle stehen in `PROGRESSION.md` (Abschnitt 4),
> Schichten und Härte in `GEOLOGIE.md`; sie werden hier nicht doppelt geführt. Korrekturen zu einzelnen Aussagen sind
> unten als „Korrektur“ markiert.

Freischaltung heißt überall „nach N gefeuerten Stufen“ (`EarthFreight.CompletedContracts`). Es gibt **12 Stufen in sechs Akten**
(`ScriptableObjects/ElevatorContracts_Akt1.asset`, Namen in `Progression/StageGate.cs` [Code]); bis 24.12.2026 waren es 18 Aufträge.

## 0. Preise und Schwellen heute [Code]

| Gerät | ab Stufe | Preis Cr | vorher |
|---|---|---|---|
| Handbohrer St. 1 / 2 / 3 / 4 | 1 / 1 / 1 / 2 | 15 / 40 / 200 / 280 | St. 3 90, St. 4 160 |
| Laserpickel | 2 | 180 | 25, ab 0 |
| Bohrhandschuh | 2 | 240 | 45, ab 1 |
| Saugrüssel | 3 | 450 | 90, ab 2 |
| Resonanzgabel | 7 | 900 | 140, ab 3 |
| Plasmabohrer | 7 | 1 100 | 220, ab 5 |
| Plasma-Peitsche | 7 | 1 300 | 260, ab 4 |
| Gravitationsgreifer | 7 | 1 900 | 380, ab 6 |
| Doppelrotor | 8 | 3 000 | 520, ab 7 |
| Phasen-Zerleger | 10 | 4 500 | 900, ab 8 |
| Nanit-Schwarm | 10 | 9 000 | 1 800, ab 11 |
| Singularität (+ 500 m³ Alien-Legierung) | 10 | 12 000 | ab 14 |
| Restscanner | 10 | frei | ab 12 |
| Dynamit | 4 | 12 je Stange | ab 3 |
| Schwebe-Bike / Schwebe-Sammler | 4 | 150 / 350 | ab 2 / 4 |
| Kristall-Krabbler (+ 200 m³ Kristall) | 7 | 2 400 | ab 10 |
| Riesenbohrer / Schaufelradbagger | 8 | 900 / 6 000 | ab 5 / 8 |
| Transporter | 9 | 420 | ab 10 |
| Leviathan (+ 200 m³ Kernmaterial) | 12 | 60 000 | ab 16 |
| Bohrroboter / Flächenräumer / Großroboter | 6 / 6 / 7 | 300 / 600 / 3 000 | 80 ab 3 / 600 ab 5 / 1 200 ab 6 |
| Wasser (Verkauf) | – | 0,25 je m³ | 1 |

Der Großroboter gräbt von Anfang an Härte 3.

## 1. Handwerkzeuge (`Player/MiningTools.cs`, Enum `MiningTool`)

Schnittformen für alle Werkzeuge gleich (`DrillProfile`: Mulde, Tunnel, Scheibe; Taste R). Upgrades gelten für alle
Werkzeuge zusammen (`ScriptableObjects/ToolUpgrades.asset`): Radius ×1 / 1,2 / 1,4 / 1,65, Tempo ×1 / 1,3 / 1,6 / 2,0,
Rucksack 24 / 32 / 44 / 60 m³.

**Korrektur:** Gemeinsame Radius- und Tempo-Upgrades entfallen. `ToolUpgrades.asset` führt nur noch die
Rucksackstufen 0–11 (24 … 2 000 m³) [Code]; Werkzeugstufen werden je Werkzeug gekauft [Ziel, `PROGRESSION.md` 4.4].
Die Werkzeugtabelle unten (Preise, Schwellen, Rohraten) ist der alte Stand.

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

**Korrektur:** Die Alien-Werkzeuge Resonanzgabel, Plasma-Peitsche, Gravitationsgreifer, Phasen-Zerleger,
Nanit-Schwarm und Singularitäts-Werfer sind im Code als `MiningTool` vorhanden und spielbar (`Player/MiningTools.cs`
[Code]), nicht mehr nur geplant. Nach der Umstellung begrenzt früh der Abbau selbst (1-m³-Einstich, ≈ 50 m³/min
[Ziel]); siehe `PROGRESSION.md`.

## 2. Verbrauchsgüter (`Player/Consumables.cs`)

| Gerät | Status | Preis | Wirkung |
|---|---|---|---|
| Dynamit | spielbar | 4 Cr je Stange (Bündel 5, Start 5, max. 20) | Kugel r 3,5 / 4,5 / 5,5 m (Sprengladung 0 / 60 / 140 Cr), über `ExcavationScheduler`; Überlauf direkt in den Orbit |

**Korrektur [Ziel]:** Startbestand 0 statt 5, kaufbar ab Auftrag 3 für 12 Cr je Stange, Härte H2 (`PROGRESSION.md` 4.5).

## 3. Fahrzeuge (`Vehicles/VehicleBay.cs`, Enum `VehicleKind`)

| # | Fahrzeug | Status | Preis | ab Auftrag | Fortbewegung | Abbau | Laderaum | Größe B×H×L | Fahrt / Abbau m/s |
|---|---|---|---|---|---|---|---|---|---|
| 0 | HoverBike | spielbar | 150 | 2 | Laufphysik ×2,6 | – | – | 1,6×1,2×2,6 | – |
| 1 | HoverHauler | spielbar | 420 | 10 | Laufphysik ×2,0 | – | **keiner** | 1,6×1,2×2,6 | – |
| 2 | Riesenbohrer (DrillTank) | spielbar | 900 | 5 | kinematisch, Voxel-Bodenfolge | Röhre r 4 m, Neigung −45…+30° | 1 500 m³ | 5,5×4,5×10 | 6 / 2,5 |
| 3 | Schaufelradbagger (BucketWheelDrill) | spielbar | 1 600 | 8 | kinematisch, Voxel-Bodenfolge | liegender Zylinder r 7 m auf fester Sohle | 4 000 m³ | 8×7×14 | 4,5 / 2,2 |

**Korrektur:** Schwebe-Sammler, Kristall-Krabbler und Leviathan sind als `VehicleKind` 4–6 im Code vorhanden
(`Vehicles/VehicleBay.cs` [Code]). Schaufelradbagger nach der Umstellung [Ziel]: 6 000 Cr ab Auftrag 8, Hüllmaß
12 × 15 × 30 m (B × H × L), Kettenstandfläche 9 × 12 m, Rad Ø 10 m im Modell 1:1, Schnitt 9 m über der Sohle mit
Unterkante auf Kettenhöhe, Laderaum 6 000 m³, fester Arbeitsniveau-Radius statt Sohle 2,5 m unter den Ketten.
Transporter bekommt 1 500 m³ Laderaum. Alle Stufen: `PROGRESSION.md` 4.5. Die Zeile oben (1 600 Cr, 8 × 7 × 14 m) ist
der alte Stand.

Großfahrzeuge graben alle 0,25 s eine Kapsel über `ExcavationScheduler` (ohne Überlauf) und entladen nur an
angeschlossenen Sammeltrichtern (`BeamNetwork.Feed`, nur das Material der Kette). Kein Rufen, kein Mitfahrer.
Rohrate Riesenbohrer ≈ π · 4² · 2,5 · 60 ≈ 7 500 m³/min, Schaufelradbagger ≈ 2 · 7 · Sohle · 2,2 · 60 (≈ 6 000 m³/min bei 2,5 m Sohle).

## 4. Maschinen und Logistik

| Gerät | Status | Preis | ab Auftrag | Kennwerte | effektiv |
|---|---|---|---|---|---|
| Präzisionsroboter (`ScriptableObjects/DrillRobot.asset`) | spielbar | 80 | 3 | Zone 2×2 Felder (6–8 m), Tiefe 8/16/32 m oder bis zum Kern, Schale 1 m, Trichter 48 m³, Entladen ≤ 7 m ab Zonenrand, H2 (Depot 2: bis H4) | 240 m³/min roh, ≤ 120 m³/min je Kette Mk I |
| Flächenräumer (`Machines/RobotCatalog`) | spielbar (mit Depot) | 600 | 5 | Zone 4×4 oder 8×8 Felder (12–33 m), Schale 2 m, Trichter 80 m³, Entladen ≤ 12 m, H2 (Depot 2: bis H4) | 900 m³/min roh |
| Großroboter (`Machines/RobotCatalog`) | spielbar (Baumodus H) | 1 200 | 6 | Zone 8×8 oder 16×16 Felder (24–67 m), Tiefe 16/32/64 m oder bis zum Kern, Schale 4 m, Trichter 600 m³, Entladen ≤ 16 m, bis 6 Stück | 6 100 m³/min roh, begrenzt durch die Kette |
| Traktorstrahl-Kette | spielbar | – | Akt 2 | 1 m³ je 0,5 s, Port in 10 m Reichweite | 120 m³/min |
| Pumpe | spielbar | – | Akt 3 | 1 m³ je 1,5 s, Tank 10 m³ | 40 m³/min |
| Orbitalkanone (ersetzt die Kabine, #362) | spielbar | – | – | ein Schuss je Stufe; Überschuss wird sofort verkauft | keine Durchsatzgrenze |

## 5. Nur als Modell vorhanden (`Assets/_Game/Art/Models/…`)

| Modell | Ordner | Verwendung heute |
|---|---|---|
| TunnelBorer, LaserDrillTower, SeismicHammer, CoreDrillRig | `Drills/` | keine (drei davon als „bald“-Platzhalter in der Bank) |
| CrawlerExcavator, MegaDrillRing | `Machines/` | keine |
| Rover, AntigravCart, TowDrone, GravitySling, SuctionTube_* | `Transport/` | keine |
| MiningMech | `Vehicles/` | Körper des Großroboters |
| OrbitalHarvester | `Vehicles/` | Raumstation und Finale |

## 6. Damals geplant, inzwischen spielbar

**Korrektur:** Alle Geräte dieser Tabelle sind im Code vorhanden (`Player/MiningTools.cs`, `Vehicles/VehicleBay.cs`
[Code]); ihre neuen Stufen nach der Umstellung stehen in `PROGRESSION.md` 4.4 und 4.5.

| Gerät | Art | Rolle |
|---|---|---|
| Resonanzgabel, Plasma-Peitsche, Gravitationsgreifer, Phasen-Zerleger, Nanit-Schwarm, Singularitäts-Werfer | Werkzeuge 6–11 | Alien-Abbauprinzipien, Endgame-Werkzeug Singularität |
| Schwebe-Sammler, Kristall-Krabbler, Leviathan „Kernbrecher“ | Fahrzeuge 4–6 | Transport, Abbau, Endgame |

## 7. Engpässe (Befund)

1. Abbau ist nie der Engpass; Rucksack, Kette und Kabine begrenzen den Fortschritt auf etwa 200 m³/min.
   **Korrektur (nach der Umstellung):** gilt nicht mehr. Früh begrenzt der Abbau bzw. der Weg, danach
   Uplink, Ketten und Maschinen (keine Kabine mehr, #362), im Finale die Orbit-direkt-Geräte (`PROGRESSION.md`, Abschnitte 5–7).
2. Die Welt hat r 340 m und laut Bake 171,6 Mio feste Zellen (ENTSCHEIDUNGEN #101). Bei 200 m³/min wären 99,5 %
   erst nach über 14 000 h erreicht; das Finale ist ohne neue Logistik nicht erreichbar.
3. Bank und Inventar zeigen fest 6 Karten, die Hotbar höchstens 10 Kacheln (heute schon 11 Einträge, der Roboter fällt
   heraus). Neue Werkzeuge und Fahrzeuge brauchen dort Seiten bzw. eine Auswahl.
