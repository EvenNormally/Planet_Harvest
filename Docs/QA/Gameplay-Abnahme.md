# Gameplay-Abnahmekatalog

Fortschreibbarer Katalog aller spielbaren Anforderungen (Quellen: `GI` = Game_Idee.docx, `GDD §n` = Planet_Harvest_Spieldesign_und_Entwicklungsplan.docx,
`AUF` = Erweiterungen des Entwicklungsauftrags /planet-dev, `CGD` = Docs/CURRENT_GAME_DIRECTION.md).
Status: **grün** = bestanden, **rot** = Test läuft und schlägt fachlich fehl (Funktion fehlt), **offen** = noch kein Test / nicht ausgeführt,
**manuell** = Prüfprotokoll, **blockiert** = technischer Blocker (mit Ursache).
Bewusste Projektentscheidung: Materialtransport über Traktorstrahlen, **keine Förderbänder** (ENTSCHEIDUNGEN.md, CLAUDE.md). Das GDD nennt Förderbänder
(§1 „alles außer Förderbänder“, §6/§7 Förderband) – Zielkonflikt: Förderband-Fälle werden durch Traktorstrahl-Ketten (G-Fälle) ersetzt.

## Ausgangslauf (vor jeder Produktionsänderung)

| Lauf | Branch/Stand | Befehl | Ergebnis |
|---|---|---|---|
| EditMode-Basis | feature/alien-biome-sprint-dev @ 270787d | Unity-MCP `run_tests` EditMode (Editor offen) | 149 von 149 bestanden, 52 s |
| PlayMode-Basis | dito | Unity-MCP `run_tests` PlayMode | 44 von 46 (662 s, Job `d30f390f…`). Rot: `ExpeditionTests.WindowsHostAcceptsGuestUnloadAndShipment` („Host emptied the guest backpack“, 24 m³ blieben), `ShippingPlayTests.BuildingTileStartsTheBuildModeAndToolsSwitchWithNumberKeys` (Taste kam nicht an). Beide einzeln wiederholt **2/2 grün** (39 s, Job `06ca24db…`) → flüchtig (Reihenfolge/Fokus), nicht abgeschwächt |
| Erster Testlauf EditMode (neue Tests, Spielcode unverändert) | dito + neue Testdateien | `run_tests` EditMode | 157: 151 grün, 6 rot (BLD-11, MIN-01, MIN-02, TLS-02, VEH-02, WLD-05); neu grün: WLD-02, ECO-02 |
| Erster Testlauf PlayMode (nur neue Klassen) | dito | Filter `DeveloperCheatPlayTests`, `BuildToolPlayTests` | 12: 1 grün (DEV-08), 11 rot (DEV-02…07, BLD-01, 03, 04, 09, 10), alle mit fachlicher Assertion |

Teststand Phase 1 (git blob-Hashes): `FutureStageAcceptanceTests.cs` 8a0734b2, `PlanetAndEconomyAcceptanceTests.cs` 536d6355,
`BuildToolPlayTests.cs` 2b8ba3c5, `DeveloperCheatPlayTests.cs` f6de8906.
Hinweis: Unity-Testläufe verändern `ProjectSettings/EditorSettings.asset` und die TMP-Fallback-Schrift als Nebenwirkung; beide werden zurückgesetzt und nicht committet.

## Subagenten-Protokoll

| Agent | Angefordert | Eingesetzt | Aufgabe | Befund |
|---|---|---|---|---|
| planet-inventur | Haiku 5.5 | vom Lauf nicht ausgewiesen | Gebäudesuche, F12, Werkzeugkatalog, Minispiele | Bauwerkzeug kennt nur `BuildChoice {None, Beam, Robot}`; Pumpe, Fahrzeug, Deko, Container, Pad, Lift ohne Bauweg; F12 ohne Itemvergabe/Stufensetzen/Presets; keine Minispiele |
| planet-architektur | Opus 5.5 | vom Lauf nicht ausgewiesen | Placement/Koop/Save-Wechselwirkung | P1: Roboter-Yaw/Pose wird weder gebaut noch gespeichert (`DrillRobotUnit.TryPlace`, `RobotSnapshot` nur `centre`); P1: `centre` nicht in `Validate` geprüft, `Apply` nicht atomar; P2: Host meldet bei Gast-Bau immer `place.credits`; P2: keine `Replica`-Sperre in mutierenden Methoden; P2: `unbuild`/`robot_remove` ohne Standort-/Reichweitenprüfung und ohne Notice; P2: Pumpe ohne gespeicherte Pose, kein Bauweg; P3: `build_air` ohne gespeichertes Flag. Folgetests: Gast-Bau ohne Credits/gültig/doppelt, Roboter-Yaw 45°, Late-Join-Posen, Save/Load-Posen, `TryBuild` mit Replica |

## Etappen und Fälle

### E1 – Entwickler-Testmodus (F12)
| ID | Quelle | Soll | Test / Verfahren | Status |
|---|---|---|---|---|
| DEV-01 | AUF E1 | Aktivierungsregel: Editor, Dev-Build oder `-ph-dev`, sonst inaktiv | `DeveloperModePlayTests` (Allowed im Editor) | grün (vorhanden, teilweise) |
| DEV-02 | AUF E1 | Jedes Material (alle `MaterialId` Ressourcen) mengenweise in den Rucksack geben, Grenzwerte (0, negativ, > Kapazität) | `DeveloperCheatPlayTests.Dev02_…`, Save/Load `Dev07_…` | grün (01.12.; Testkorrektur: Programmkatalog statt jeder `MaterialId`, Regolith muss abgelehnt werden) |
| DEV-03 | AUF E1 | Werkzeug- und Upgradelevel einzeln setzen (nicht nur Maximum) | `DeveloperCheatPlayTests.Dev03_…` | grün (01.12.) |
| DEV-04 | AUF E1 | Credits setzen/geben, Kampagnenstufe (Verträge) setzen | `DeveloperCheatPlayTests.Dev04_…` | grün (01.12.) |
| DEV-05 | AUF E1 | Fahrzeuge und Baupläne freischalten | `DeveloperCheatPlayTests.Dev05_…` | grün (01.12.) |
| DEV-06 | AUF E1 | Presets Anfang/Mitte/Endgame | `DeveloperCheatPlayTests.Dev06_…` | grün (01.12.) |
| DEV-07 | AUF E1 | Cheat setzt `Tainted`; Save/Load erhält Kennzeichen | `ShortcutsTaintTheSaveButItStillSavesAndLoads` | grün (vorhanden) |
| DEV-08 | AUF E1 | Regulärer Spielstand bleibt untainted, Balanceprüfung aktiv | `DeveloperCheatPlayTests.Dev08_…` | grün (schon im Erstlauf) |
| DEV-09 | AUF E1 | Gast: Cheats verweigert, Flug/Teleport erlaubt | manuell M-DEV-09 (Host/Gast-Prozess) | manuell |

### EB – Baumodus und Bauwerkzeug
| ID | Quelle | Soll | Test / Verfahren | Status |
|---|---|---|---|---|
| BLD-01 | AUF EB | Neue Kampagne: Bauwerkzeug im Besitz, bevor das erste Gebäude (Trichter, 1 Vertrag) nötig ist | `BuildToolPlayTests.Bld01_…` | grün (01.12.) |
| BLD-02 | AUF EB | Bauwerkzeug als Hotbar-Eintrag (Inventar/Hotbar ausrüstbar) | `BuildToolPlayTests.Bld01_…`/`Bld04_…` | grün (01.12., über BLD-01/04) |
| BLD-03 | AUF EB | Jeder spielerplatzierbare Gebäudetyp (Trichter, Mast, Roboter, Pumpe, Pad, Container, Fahrzeug, Deko) hat Bauweg über das Werkzeug | `BuildToolPlayTests.Bld03_…` (Namensliste; Container = Elevator-Modul, Deko = Kulisse, daher ausgenommen) | **rot**: Pumpe, Teleporter, Fahrzeug, Elevator-Basis ohne Bauweg |
| BLD-04 | AUF EB | Ablauf: ausrüsten → Gebäude wählen → Vorschau → drehen → bestätigen → Bohrer | `BuildToolPlayTests.Bld04_…` | teils grün: Auswahl/Vorschau/Bohrerwechsel über `UseHotbar`; Drehen und Bestätigen per Eingabe **offen, nicht getestet** |
| BLD-05 | AUF EB | Abbruch/Werkzeugwechsel ohne Nebenwirkung (keine Credits, kein Objekt) | `BuildToolPlayTests.Bld04_…` | grün (Abbruch ohne Kosten/Objekt, in BLD-04 geprüft) |
| BLD-06 | AUF EB | Gültiger Bau: Preis genau einmal, benutzbares Gebäude | vorhanden teilweise (`ShippingPlayTests`, `BeamChainTests`) | offen |
| BLD-07 | AUF EB | Radiale Ausrichtung, Kollision, Hang | `PlacementPlayTests` | grün (vorhanden) |
| BLD-08 | AUF EB | Gast/Host konkurrierende Platzierung, später Beitritt, Save/Load mit Pose | `PlacementPlayTests.GuestRequestGivesTheSamePoseAsTheHost`; Rest manuell M-BLD-08 | teils grün / manuell |

### E2 – Wirtschaftskreislauf
| ID | Quelle | Soll | Test | Status |
|---|---|---|---|---|
| ECO-01 | GI, GDD §3, AUF E2 | Frische Expedition: bohren → sortieren → Teilladung → Credits → Upgrade kaufen | `ExpeditionTests`, `ShippingPlayTests`, `EconomyLoopPlayTests.Eco01_…` | grün (`EconomyLoopPlayTests`, Szene direkt; Start über Titelmenü nur `MenuPlayTests`) |
| ECO-02 | AUF E2 | Überlappende Schnitte/volle Behälter/Wiederholung/Nachladen: keine Duplikate/Verluste | `HarvestRulesTests`, `PlanetAndEconomyAcceptanceTests.Eco02_…` | teils grün |
| ECO-03 | GDD §8 | Erstes Upgrade nach 10–15 min | `Docs/Balancing/KAMPAGNE.md` (Modell) | manuell |

### E3 – Planet
| ID | Quelle | Soll | Test | Status |
|---|---|---|---|---|
| WLD-01 | AUF E3 | Radius deutlich über Referenz (150 m) | `AlienWorldTests`, `EarthFieldTests` | grün (150 m vorhanden) |
| WLD-02 | AUF E3 | Berge mit Relief, Täler, mehrere große Seen, verzweigte Höhlen | `AlienWorldTests` (Seen/Biome); Höhenprofil/Höhlen-Erreichbarkeit offen | teils |
| WLD-03 | GDD §4 | Endliche abpumpbare Reservoire | `WaterTests` (nur Bergsee; große Seen Kulisse, Ticket M4-01) | teils / bekannte Lücke |
| WLD-04 | AUF E3 | Inkompatible Weltkennung wird abgelehnt | `ExpeditionTests` | grün |

### E4 – Werkzeugprogression
| ID | Quelle | Soll | Test | Status |
|---|---|---|---|---|
| TLS-01 | GI, GDD §7 | 6 Handwerkzeuge, Kauf/Ausrüsten/Freischaltung | `ToolTierTests`, `ToolUpgradeTests` | grün |
| TLS-02 | AUF E4 | Zusätzliche Stufen: Schlitzschneider, Tunnelbohrer, Flächenfräse, Kernschneider | `ToolProgressionTests.CatalogHasWideningCutShapes` | **rot** (6 von ≥ 10 Werkzeugen) |
| TLS-03 | AUF E4 | Durchsatz m³/min Starter vs. Endgame am Referenzgelände | `ToolProgressionTests.EndgameThroughputFarAboveStarter` | rot erwartet |

### E5 – Fahrzeuge und Automation
| ID | Quelle | Soll | Test | Status |
|---|---|---|---|---|
| VEH-01 | GDD §7 | Fahrzeuge kaufen/parken | `VehiclePlayTests` | grün |
| VEH-02 | AUF E5 | Riesenbohrer / Schaufelradbagger verformen Terrain, Fracht, Entladen | `VehicleMiningTests` | **rot** |
| AUT-01 | GDD §7 | Bohrroboter, Pumpe | `DrillRobotTests`, `DrillRobotPlayTests`, `WaterPlayTests` | grün |

### E6 – Raumschiff und Humor
| ID | Quelle | Soll | Test | Status |
|---|---|---|---|---|
| MIN-01 | AUF E6 | Minispiel Schrottball: Einstieg, Punkte, Rundenende, Abbruch, Neustart | `MinigameTests` | **rot** |
| MIN-02 | AUF E6 | Fracht-Sortierautomat | `MinigameTests` | **rot** |
| MIN-03 | GDD §9 | Easter Eggs ohne Fortschrittsverlust | manuell M-MIN-03 | manuell |

### E7 – Kampagne
| ID | Quelle | Soll | Test | Status |
|---|---|---|---|---|
| CMP-01 | GI, GDD §6 | Sieg erst nach Ankunft der letzten Fracht, genau einmal | `FinaleTests`, `FinalePlayTests` | grün |
| CMP-02 | GDD §6 | Restscanner | `FinaleTests` | grün |
| CMP-03 | GDD §9, AUF E7 | Koop 2–4 Spieler, Beitritt, Wiederverbindung | `ExpeditionTests` (2 Spieler in-process); echte Prozesse manuell M-CMP-03 | teils / manuell |
| CMP-04 | AUF E7 | Beschleunigter regulärer Durchlauf | manuell M-CMP-04 (Balancing-Spieltest) | manuell |

### Weitere Design-Anforderungen (GI / GDD), bestehend abgedeckt oder offen
Vorbedingung, sofern nicht anders genannt: frische Expedition in `PlanetHarvest_Earth`. Eingabe: normale Spielsteuerung.

| ID | Quelle | Soll | Test / Verfahren | Status |
|---|---|---|---|---|
| MOV-01 | GDD §4 | Radiale Gravitation, Gehen an Kuppe/Hang/untertage | `EarthTraversalTests` | grün (Basislauf) |
| MOV-02 | GDD §11 | WASD, Maus, Linksklick, E, Tab, B, M; Gamepad | `ShippingPlayTests`, `UiLayoutPlayTests`, `MenuPlayTests` | grün (teils flüchtig, siehe oben); freie Belegung **offen, kein Test** (Funktion fehlt) |
| TER-01 | GI, GDD §1, §12 | Abbau in Werkzeugform, keine sichtbaren Würfel, nur betroffene Chunks | `TerrainMeshingTests`, `VoxelStorageTests`; Optik manuell M-TER-01 | grün / manuell |
| MAT-01 | GDD §5 | ≥ 12 Materialien mit ID, Menge, Fundort | `EarthFieldTests`, `HarvestRulesTests` | grün |
| MAT-02 | GI, GDD §5 | Eigener, sichtbar füllender Container je Material | `ElevatorPlayTests`, `ModelLibraryTests`; Silhouette manuell M-MAT-02 | grün / manuell |
| MAT-03 | GDD §5 | Pflanzen liefern Biomasse und verschwinden mit dem Untergrund | `WaterPlayTests`, `DecorationPlayTests` | grün |
| ELV-01 | GI, GDD §6 | Stufen mit Mindestmengen; Teillieferungen zahlen | `ContractLedgerTests`, `ShippingTests`, ECO-02 | grün |
| ELV-02 | GDD §6 | 6 Akte mit 18–30 Aufträgen | `CampaignTests` | grün |
| ELV-03 | GDD §6 | Plattform sinkt mit abgebautem Boden, bleibt Endzone | `PlatformLoweringTests`, `PlatformLoweringPlayTests` | grün |
| LOG-01 | GDD §3, §7 | Materialfluss ohne Tragen (Traktorstrahl statt Förderband) | `BeamChainTests`, `TractorBeamTests` | grün |
| LOG-02 | GDD §7 | Materialwagen, Sortierer, Rohr/Kugeltank, Filtration | Funktion fehlt; durch Strahlketten ersetzt bzw. Ticket M4-01 | offen, kein Test (Designentscheidung nötig) |
| MCH-01 | GDD §7 | Arbeitsbereich-Vorschau, Start/Stopp, Statusleuchte | `DrillRobotTests`, `DrillRobotPlayTests` | grün |
| MCH-02 | GDD §7 | Basis/Elevator in geschützter Zone | `PlacementPlayTests.BuildingsDoNotOverlapAndBaseZonesStayFree` | grün |
| MCH-03 | GDD §7 | Abbauplaner mit Zonen, Energie | Funktion fehlt | offen, kein Test |
| ECN-01 | GDD §8, §9 | Gemeinsame Credits, Ausrüstung pro Spieler | `ExpeditionTests`, `ToolUpgradeTests` | grün |
| NET-01 | GDD §9, §12 | Host-autoritativ, Absichten statt Meshes, Late-Join-Snapshot | `ExpeditionTests` | grün (flüchtig mit Windows-Build) |
| NET-02 | GDD §9 | 4 Spieler (Host + 3 Gäste), Steam-Lobby, Lobbyraum | `CrewRosterTests`, `TcpCrewTransportTests`, `LobbySessionPlayTests`, `FollowUpPlayTests.Net03_…`; Steam mit zwei Konten manuell M-NET-04 | grün (TCP) / Steam manuell offen |
| SAV-01 | GDD §16 | Versionierte Saves, Migration, Krater nach Neustart identisch | `ExpeditionTests`, `VoxelStorageTests` | grün |
| HUD-01 | GDD §11 | Werkzeug, Füllung, Ziele, Planetenfortschritt, Maschinenwarnungen | `UiLayoutPlayTests`, `UiTextTests` | grün |
| SET-01 | GDD §11 | Lautstärke, Grafikqualität, UI-Skalierung, DE/EN, Solo-Pause | `UiTextTests`, `MenuPlayTests` | teils; Untertitel offen |
| STA-01 | GDD §19 | Abschlusstafel mit Statistik (Grube, Werkzeug, Wasserunfälle) | `FinalePlayTests` (Teilmenge) | teils |
| EGG-01 | GI, GDD §9 | Easter Eggs ohne Fortschrittsverlust | Funktion unbelegt | manuell M-MIN-03 |
| PRF-01 | GDD §16 | 60 FPS Mining-Szenen, P95/P99 | QA-007, Windows-Player | manuell |
| TUT-01 | GDD §16 | Einführung ohne Erklärung verständlich | `OnboardingTests`; Verständlichkeit manuell | grün / manuell |

### Neue Fälle aus der Architektur-Analyse
| ID | Quelle | Soll | Test | Status |
|---|---|---|---|---|
| BLD-09 | AUF EB (Pose), Agent-Befund | Roboter steht in der bestätigten Drehung, auch nach Save/Load | `BuildToolPlayTests.Bld09_…` | grün (01.12.) |
| BLD-10 | Agent-Befund, CLAUDE.md (Koop) | Replikat baut und bucht nie | `BuildToolPlayTests.Bld10_…` | grün (Roboter); Trichter/Pumpe gesperrt, aber ohne eigenen Test |
| BLD-11 | Agent-Befund | Ungültiges Roboter-Zentrum wird bei der Validierung abgelehnt | `FutureStageAcceptanceTests.Bld11_…` | grün (01.12.) |
| WLD-05 | AUF E3 | Unregelmäßige Seeufer (> 8 % Radiusschwankung) | `PlanetAndEconomyAcceptanceTests.Wld05_…` | **rot** (Seen sind exakte Kreise) |

### Manuelle Prüfprotokolle
- **M-DEV-09:** Host (Windows-Build `-ph-dev`) + Gast (Editor). Gast öffnet F12: nur Flug/Teleport aktiv, alle Cheats grau. Soll: Host-Credits ändern sich durch Gast-Klicks nie.
- **M-BLD-08:** Host und Gast zielen gleichzeitig auf dieselbe Stelle und bestätigen. Soll: genau ein Gebäude, genau eine Abbuchung, Gast erhält Ablehnungsgrund. Danach dritter Beitritt: gleiche Posen.
- **M-TER-01:** 5 min graben, Screenshots: keine sichtbaren Würfelkanten, keine Chunk-Löcher.
- **M-MAT-02:** Jeden Containertyp leer/halb/voll ansehen: Füllstand ohne HUD erkennbar.
- **M-MIN-03:** Easter Eggs auslösen, Save vorher/nachher vergleichen: keine Material-/Credit-Verluste.
- **M-CMP-03:** Host + Gast im Windows-Build: Beitritt während des Abbaus, Gast trennen, neu verbinden. Soll: identischer Stand.
- **M-CMP-04:** Solo ohne Cheats bis Akt 2; Zeit bis 1. Upgrade (Soll 10–15 min) und 1. Maschine (45–90 min) notieren.

Noch ohne automatisierten Test, obwohl automatisierbar: TLS-03 (Durchsatzmessung), BLD-05/06 vollständig, WLD-02 Erreichbarkeit der Höhlen vom Eingang, VEH-02 Verhalten (bisher nur Existenz), MIN-01/02 Ablauf (bisher nur Existenz). Diese Verhaltenstests werden vor der jeweiligen Etappe ergänzt (Testschranke je Funktion).

### Grafik / Veröffentlichung (separat, nicht automatisierbar)
GDD §10 Art Bible, §11 Einstellungen/Zugänglichkeit, §17 Steam – keine Abnahme in diesem Auftrag.

## Nachweise

Ergebnisse nur aus Unity-MCP-Testjobs im offenen Editor (6000.3.28f1); es wurden **keine XML-Dateien** erzeugt, Nachweis ist die Job-ID.

| Lauf nach den Änderungen (01.12.2026, Arbeitsbaum auf 270787d, uncommittet) | Ergebnis |
|---|---|
| EditMode vollständig, Job `b30929432ad0…` | 157: 152 grün, 5 rot = MIN-01, MIN-02, TLS-02, VEH-02, WLD-05 |
| PlayMode vollständig, Job `010254b85b03…` | 58: 56 grün, 2 rot = BLD-03 (Zukunftsfall) und `HotbarHoldsOnlyToolsAndTheDrillMines` (alte Hotbar-Regel) |
| nach Anpassung des Hotbar-Tests: `EarthEquipmentTests` + `BuildToolPlayTests`, Job `9e25b4808d1d…` | 10: 9 grün, 1 rot = BLD-03 |
| ECO-01 neu, Job `014865cf5e78…` | 1/1 grün (vorhandenes Verhalten, keine Produktionsänderung nötig) |
| `Tools/Validate-Repository.ps1` | bestanden: 1703 Dateien, 794 eindeutige GUIDs |

Nach dem letzten Teständerungsschritt gab es **keinen weiteren vollständigen PlayMode-Lauf**; die zwei später berührten bzw. neuen Klassen liefen gezielt.

### Bewusst geänderte Bestandstests (Spezifikationsänderung ENTSCHEIDUNGEN.md #87)
- `ShippingTests.HotbarHolds…`: Kachelart Bauwerkzeug zugelassen und genau einmal verlangt; 10 statt 9 Kacheln.
- `EarthEquipmentTests.HotbarHoldsOnlyToolsAndTheDrillMines`: Start mit Bohrer + Bauwerkzeug, Schultertasten wechseln hin und zurück.

### Nicht geprüft
- F12-Panel und Hotbar mit neuer Kachel **nicht visuell** angesehen (IMGUI-Bedienung nicht per Eingabe getestet, nur die Cheat-API).
- Kein neuer Windows-Build; `-ph-dev`, Gast-Rechte (M-DEV-09) und Replikat-Sperre mit zwei Prozessen nicht neu geprüft.
  Der Koop-Test nutzt den **alten** Build unter `Builds/Prototyp` (Protokollstand v12) und belegt v13-Koop nicht.
- Keine Performance-Messung (keine Änderung am Terrain- oder Mesh-Pfad).

## Stand je Etappe
| Etappe | Stand |
|---|---|
| E1 F12 | automatisierte Fälle grün; M-DEV-09, `-ph-dev`-Player und Sichtprüfung offen → **nicht abgenommen** |
| EB Bauwerkzeug | BLD-03 rot, BLD-04/06/08 unvollständig → **nicht abgenommen** |
| E2 | ECO-01/02 grün; ECO-03 manuell offen |
| E3–E7 | wie Tabellen oben; Verhaltenstests für TLS-03, VEH-02, MIN-01/02 noch zu schreiben |

## Folgeauftrag (Testphase vor jeder neuen Spielcode-Änderung, 01.12.2026)

Vertrag: `Docs/QA/Testvertrag.md`. Ausgangsstand: Arbeitsbaum des ersten Laufs (uncommittet, auf 270787d).

| Lauf | Ergebnis |
|---|---|
| EditMode `LandscapeAcceptanceTests` (Job a1b298a7…) | 6: 2 grün (PLN-06 Spawn flach, PLN-07 Höhlen erreichbar), 4 rot (PLN-02 942 m, PLN-03 Relief 32,8 m, PLN-04 keine Buchten, PLN-05 Hochland nicht hoch) |
| PlayMode Schwimmen/Skilltree/Baupanel/Folgefälle (Job 61fb3be9…) | 33: 31 rot, 2 grün: BLD-13 (blockierter Bauort kostet nichts) und SWM-04 – Letzteres **falsch grün** (stand auf dem Grund) |
| SWM-04 verschärft (Job 34a32f1f…) | rot: „floats instead of standing on the bed“ |
| WRK-02, WRK-03, SKL-06 (Job bc85ea86…) | 3 rot |
| Gemeldeter Schwimmfehler (SWM-01) | reproduziert: Spieler sinkt auf 4,2 m unter die Wasserlinie und läuft auf dem Seegrund |

Basiswerte Generator 6: Relief 32,8 m, Land P1..P99 23,0 m, Umfang 942,5 m. **Vorab-Ziele:** Relief ≥ 60 m, P1..P99 ≥ 40 m, Umfang ≥ 1000 m.
Testhashes: PlayMode/GameDriver.cs 2ffcbee8, PlayMode/SwimmingPlayTests.cs 45b6daba, PlayMode/SkillTreePlayTests.cs 32434274, PlayMode/BuildPanelPlayTests.cs 1bfcae35, PlayMode/FollowUpPlayTests.cs 8ab47283, EditMode/LandscapeAcceptanceTests.cs a3979d78

| ID | Funktion | Test |
|---|---|---|
| SWM-01…04 | Schwimmen/Tauchen | `SwimmingPlayTests` |
| SKL-01…06 | Skilltree (jede Stufe, Ablehnungen, echte Lieferung, Doppelsprung, F12, alter Stand) | `SkillTreePlayTests` |
| PNL-01…03, BLD-12/13 | Baupanel Maus/Tastatur/Gamepad | `BuildPanelPlayTests`, `FollowUpPlayTests` |
| GEB-01…05, TRK-01, WRK-01…03, VEH-03 | Gebäude, Ausbau, Strahl V2, Werkstatt, Abbaufahrzeuge | `BuildPanelPlayTests` |
| MIN-03 | beide Minispiele inkl. voller Runde | `FollowUpPlayTests.Min03_…` |
| TLS-03 | Werkzeugleiter, Schnittformen, Durchsatz | `FollowUpPlayTests.Tls03_…` |
| PLN-01…07 | Planet | `LandscapeAcceptanceTests`, `FollowUpPlayTests.Pln01_…` |
| NET-03 | Host mit 3 Gästen | `FollowUpPlayTests.Net03_…` (braucht aktuellen Windows-Build; grün am 11.12.2026) |

### Manuelle Protokolle (Folgeauftrag)
- **M-SKL-07** (2 Windows-Prozesse, gleicher Build): Host und Gast kaufen gleichzeitig denselben bzw. verschiedene Knoten bei Guthaben für genau einen Kauf. Soll: genau eine Abbuchung, Fähigkeiten je Spieler, nach Save/Load erhalten.
- **M-SWM-05** (Host+Gast): Gast schwimmt und taucht im Bergsee; Host sieht den Avatar an gleicher Höhe (±1 m).
- **M-PNL-04** (Host+Gast): beide bestätigen denselben Bauplatz in derselben Sekunde. Soll: ein Gebäude, eine Abbuchung, Ablehnungsgrund beim Verlierer.
- **M-NET-04** (2 PCs, 2 Steam-Konten, gleicher Build): Host wählt im Titel „Mehrspieler“, lädt über das Steam-Overlay ein, der Freund nimmt an und erscheint im Lobbyraum; Host startet an der Konsole. Soll: beide auf dem Planeten, Gast auf Platz 1 mit Steam-Namen, Abbau und Lieferung synchron, Wiederbeitritt findet denselben Platz.
- **M-PLN-08**: Screenshots aus gleicher Position (Boden am Landeplatz Blick Nord; Orbit-Station) vor/nach Generatorwechsel.
- **M-PRF-02** (Windows-Player): QA-007-Szenarien: Ladezeit, Speicher, P95/P99 bei Hand- und Maschinenabbau.
- **M-MIN-04**: Spaß/Verständlichkeit beider Minispiele, 3 Runden je Spiel.

## Stand nach Umsetzung (Folgeauftrag, 01.12.2026)

| Lauf (aktueller Arbeitsbaum, Unity-MCP, keine XML-Dateien) | Ergebnis |
|---|---|
| EditMode vollständig, Job `13dc4ce3…` | 163: 156 grün, 7 rot (TLS-02, VEH-02, PLN-02…05, WLD-05) |
| PlayMode vollständig, Job `4f8c7ea5…` (nach Entfernen von 47 verwaisten Testgeräten) | 95: 71 grün, 24 rot – alle rot sind fehlende Funktionen: PNL-01…03, BLD-03/12, GEB-01…05, TRK-01, WRK-01…03, VEH-03, TLS-03, PLN-01, NET-03 |
| Zwischenlauf Job `91b42243…`/`7e3f8e92…` | **verworfen**: Testinfrastrukturfehler (virtuelle Tastaturen blieben bei fehlgeschlagenen Tests registriert); Ursache behoben (`GameDriver.DisposeCurrent` im `TearDown`) |

| ID | Status |
|---|---|
| SWM-01…04 | **grün** (Editor); SWM-05 Host/Gast-Sicht manuell offen |
| SKL-01…06 | **grün** (Editor); M-SKL-07 (zwei Prozesse) offen; Preisbalance offen |
| MIN-01…03 | **grün** (Editor, volle Runde per Tasten); M-MIN-04 Spaßtest offen |
| BLD-13 | grün (schon Ausgangsstand) |
| PNL, GEB, TRK, WRK, VEH, TLS, PLN, NET-03, BLD-03/12, WLD-05 | **rot / nicht umgesetzt** |

Geänderte Prüfungen im Folgeauftrag: SKL-01 wartet zwischen zwei Käufen 0,35 s (Doppelklicksperre); SWM-04 **verschärft**
(Erstlauf war falsch grün); Testtreiber räumt Geräte jetzt auch bei Fehlschlag auf.
| Windows-x64-Build `Builds/Prototyp/PlanetHarvest.exe` (Unity-MCP `manage_build`, 15:46 UTC) | erfolgreich, 0 Fehler, 485 Warnungen, 161,8 MB; alter Build gesichert in `Builds/Prototyp-Sicherung-vor-QA` |
| `ExpeditionTests` gegen diesen Build (Job `21ce1faf…`) | 4/4 grün (Host = neuer Player, Gast = Editor); Logs `Logs/coop-player.log`, `Logs/coop-versand.log` ohne Exception |
