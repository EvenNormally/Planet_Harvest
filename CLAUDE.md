# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Planet Harvest: Unity-Spiel (Koop-Abbau eines ganzen Planeten), Unity **6000.3.28f1**, C#, URP 17.3.0,
neues Input System, Windows x64. Projektdokumente sind Deutsch, Code und Kommentare Englisch.

## Verbindliche Regeln

`AGENTS.md` gilt auch für Claude Code (ursprünglich für Codex geschrieben). Das Wichtigste daraus:

- Editor- und Paketversionen nicht ändern. Force Text und Visible Meta Files erhalten.
- Jedes neue Asset und jeder neue Ordner unter `Assets/` braucht seine `.meta`; GUIDs nie neu erzeugen.
  Assets über Editor/AssetDatabase verschieben, nicht per Dateisystem. Bestehende Szenen nicht grundlos neu speichern.
- Ein GameObject pro Voxel ist verboten. Keine Allokationen pro Frame, Mesh/Collider-Updates bündeln.
- Gravitation ist radial: Welt-Y ist nie „oben“. Immer die Richtung zum Planetenzentrum bzw. `IGravityProvider` nutzen.
- Editor-Code nur in der Editor-Assembly; Runtime darf nie von Editor- oder Test-Assemblies abhängen.
- Git: nie auf `main` arbeiten oder pushen, kein `reset --hard`, kein `clean -fd`, kein Force-Push.
  Feature-Branches (`feature/…`, `fix/…`, `docs/…`); zwei Entwickler arbeiten am Projekt.
  `Library/`, `Temp/`, `Logs/`, `Builds/`, `UserSettings/`, `.codex/` nicht committen.
- Keine Tests deaktivieren, keine Testerfolge behaupten, die nicht tatsächlich gelaufen sind.
  Abschlussbericht: echte Änderungen, exakt ausgeführte Tests mit Ergebnis, nicht geprüfte Bereiche.

## Befehle (PowerShell, im Projektroot)

```powershell
powershell -File Tools/Validate-Repository.ps1          # Meta/GUID/Ignore-Prüfung, läuft auch in CI
unity test . --mode EditMode --output Logs/editmode-results.xml
unity test . --mode PlayMode --output Logs/playmode-results.xml
```

- Vor Batch-Tests muss der interaktive Unity-Editor geschlossen sein.
- Einzelner Test: über den Unity-Editor-Batchmodus mit `-runTests -testPlatform EditMode -testFilter <Name>`,
  z. B. `-testFilter PlanetHarvest.Tests.OnboardingTests`. Testklassen liegen im Namespace `PlanetHarvest.Tests`.
- Ist der Editor offen: `Tools/Invoke-UnityPipeline.ps1 -Command <cmd>` spricht die lokale Unity-Pipeline an
  (Token aus `Library/Pipeline/.unity-pipeline-port`). Im Paketmanifest ist außerdem CoplayDev Unity MCP eingetragen.
- CI (`.github/workflows/repository-integrity.yml`) führt nur `Validate-Repository.ps1` aus. Unity-Tests laufen ausschließlich lokal.
- Gebäude (g01–g19, auch Wasser und Logistik), Möbel (g20–g29) und Strahlgeräte (s01–s05): `… --python Tools/Blender/gebaeude/build_gebaeude.py --
  <modul> --out DIR`, danach `python3 Tools/Blender/gebaeude/build_gebaeude.py -- <modul> --out DIR --install` (kopiert nur). Bewegungszeilen
  aus dem Manifest: `fahrzeuge/manifest_to_cs.py`. Roboter: `Tools/Blender/roboter`. Import über `RobotModelImport` + `BuildingModelImport`.
- Bauteile der Spieler (k01–k15, darunter Türblätter als „Einsatz“ ohne Fugenprüfung): `… --python Tools/Blender/konstruktion/build_konstruktion.py -- all --out DIR [--house DIR]`, danach
  `python3 … -- all --out DIR --install` (kopiert nur) und **Planet Harvest → Modelle → Gebäudemodelle importieren**. Immer `all`: Die
  Fugenprüfung stellt jedes Paar aneinander und sperrt Export und `--install`. Maße und Achsen sind Vertrag (#480).
- Icons: **Planet Harvest → Icons backen** (Modellbilder) oder **Icons → Gemalte Icons übernehmen** (Liste in `Docs/Art/Quellen/UI/Icons.tsv`), danach **Icons → Kontrollblatt schreiben** (`Logs/icon-sheet-N.png`) durchsehen.
- **Netzprüfung (#441):** In den Kits Gebäude, Fahrzeuge und Werkzeuge sperren offene Befunde Export und `--install`; Ausnahmen nur als
  `AUDIT_ALLOW` mit Grund im Modul. Fertige FBX: `… --python Tools/Blender/common/mesh_audit.py -- --fbx DATEI --report DIR`
  (`Tools/Blender/common/README.md`).
- Spielbare Figuren: `Tools/Blender/charaktere` (`build_characters.py -- Orange Blue Yellow Green Red` exportiert nach
  `Art/Models/Characters` und `Art/Textures/Characters`; Formen aus `Tools/Blender/figur_neu`; `--quick` baut gröber für Arbeit an Clips, `--clipcheck`
  prüft alle Clips auf Durchdringung, Sohle im Boden und rutschende Standfüße und ist vor jedem Export Pflicht; Beine in
  Bodenclips kommen aus Fußzielen in `char_gait.py`, nie aus Handwinkeln). Danach in Unity **Planet Harvest → Charaktere → Assets erzeugen**
  (`Editor/CharacterAssetBuilder`: Materialien, Animator, Prefabs, `CharacterCatalog`).
- Alien-Werkzeuge: `… --python Tools/Blender/werkzeuge/build_tool.py -- <modul> --out DIR` baut drei Detailstufen und prüft
  Vertrag und Netz; `python3 Tools/Blender/werkzeuge/build_tool.py -- <modul> --out DIR --install` kopiert nur den geprüften
  Stand. Danach `gen_tool_rigs.py` und **Planet Harvest → Modelle → Werkzeuge aus Manifest übernehmen**. Fahrzeuge:
  `… --python Tools/Blender/fahrzeuge/build_fahrzeug.py -- fNN_… --out DIR [--render DIR --audit DIR] [--install]`, danach **Planet Harvest → Fahrzeug-Bilder backen**. Maße (±10 %), Anker, Ausbaustufen und die Namen, die der Code
  liest (`VehicleMotions`, `WalkerLegs`, `BucketWheelRig`, `StrutPairs`: `Federpunkt<i>`, `Federbein<N>_*`), sind Vertrag.
- Orbitalkanone: `blender --background --factory-startup --python Tools/Blender/kanone/k_build.py -- build export unity`
  (`build` baut LOD0–2, `export` schreibt FBX, `.blend` und `measure.json` nach `Tools/Blender/kanone/out`, `unity` kopiert die
  drei FBX nach `Art/Models/Base`). Danach in Unity **Planet Harvest → Modelle → Orbitalkanone Prefab bauen**.
- Städte und Ruinen: `blender --background --factory-startup --python Tools/Blender/staedte/build_staedte.py -- <Modell|Modul …>`
  (`--render`, `--draft`, `--no-export`; prüft den Vertrag und schreibt FBX nach `Art/Models/Coast` samt
  `manifest/<Modell>.json`). Danach in Unity **Planet Harvest → Modelle → Küstenmodelle: Maße aus Manifesten übernehmen**
  (schreibt `Planets/StructureSpecs.cs`), **Küstenstädte importieren** und bei geänderten Maßen **Planet Harvest → Welt →
  Küstenplanet neu backen** (ändert die Weltkennung).
- Pflanzen: `… --python Tools/Blender/pflanzen/build_plants.py -- <Art …|all>` (`--render`, `--quick`, `--no-export`; `--forest`
  rendert ein Waldstück) exportiert nach `Art/Models/Flora`. Danach **Planet Harvest → Modelle → Flora importieren**
  (`FloraCatalog.asset`).
- Raumstation: `… --python Tools/Blender/station/build_station.py -- --out Tools/Blender/station/out [--render DIR --lods]` baut drei
  Detailstufen und prüft Vertrag (`st_contract.json`) und Netz; `python3 Tools/Blender/station/build_station.py -- --out
  Tools/Blender/station/out --install` kopiert nur. Danach **Planet Harvest → Modelle → Raumstation importieren**. Namen und Achsen der
  Anker (`ST_*`) sind Vertrag: `Station/StationLayout` liest sie.
- Klänge: `… --python Tools/Audio/build_klaenge.py -- <Gruppe …|all> --out Tools/Audio/out` rechnet die Rezepte, prüft und schreibt
  Kontrollblätter (`out/blatt`); `python3 Tools/Audio/build_klaenge.py -- all --out Tools/Audio/out --install` kopiert nur den geprüften
  Stand und schreibt `manifest.json`. Danach **Planet Harvest → Klänge → Klänge importieren**; abhören über **Klänge → Abhören**.
  Neue Kennung: `katalog.json` (Nummer nur hinten), dann `python3 Tools/Audio/katalog_to_cs.py`. Fremdes Material nur CC0 über
  `fetch_quellen.py`; kein KI-Audiomodell (`Docs/KI_NUTZUNG.md`).
- Kurzanleitungen der Kits: `KIT_READY.md` im jeweiligen Ordner.
- Blender-Modelle werden per Skript erzeugt (`Tools/Blender/build_models.py`, `models_station.py`, `render_preview.py`);
  Exporte liegen außerhalb des Repos in `E:\Planet_Miner\BlenderExports` und werden mit Editor-Werkzeugen
  (`Editor/ModelImportTool`, `Editor/SpaceElevatorImport`, `Editor/IconBaker`) importiert.

## Architektur im Überblick

Details stehen in `ARCHITECTURE.md`; vor Änderungen an einem Bereich den passenden Abschnitt lesen.

- **Assemblies:** `Assets/_Game/PlanetHarvest.Runtime.asmdef` (alles unter `_Game`), `Editor/PlanetHarvest.Editor`,
  `Tests/EditMode` und `Tests/PlayMode`. Namespaces `PlanetHarvest.<Bereich>`.
- **Szenen:** `PlanetHarvest_Boot` (startet Steam, lädt den Planeten mit Titelmenü), `PlanetHarvest_Earth` (einzige Spielszene)
  und `PlanetHarvest_Lobby` (Mehrspieler-Lobbyraum, erzeugt von `Editor/LobbySceneBuilder`). Wird die Erd-Szene direkt
  geöffnet (Editor, Tests), wird der Titel übersprungen.
- **Reine Logik und Szene sind getrennt.** Viele Kernsysteme sind bewusst ohne Unity-Objekte geschrieben und in EditMode testbar:
  `EarthFreight`, `FreightProgram`, `ContractLedger`, `MaterialUnlocks`, `PlacementService` (über `IPlacementGround`),
  `PlatformLowering`, `LoaderMotion`, `FiringSequence`, `ExcavationSites`, `StructureSiting`, `FloraField`, `FloraSight`, `FloraRange`, `PlantCutting`,
  `Hotbar`, `Onboarding`, `Tutorial`, `CampaignModel`, `GaitBlend`, `CrewSections`, `SaveQueue`, `UnlockFeed`, `PlanetMarks`, `Achievements`, `StationArmIk`. MonoBehaviours wie `EarthElevator`, `PlanetPlacement`, `EarthMining` verbinden sie mit
  der Szene. Neue Regeln nach diesem Muster bauen.
- **Terrain:** `EarthPlanetField` (deterministisches Dichtefeld, Seed + Generatorversion, Biome, Seen, Höhlen, Erze nach Tiefe)
  → `EarthVoxelGrid` (16³-Chunks: Luft/Fels/gemischt, Abbau-Bitset) → `VoxelPlanet` (Surface-Net-Meshing mit gemeinsamen
  Randvertices, begrenztes Mesh-Budget pro Frame; Großabbau erscheint als „Schnitt“ in einem Bild, #435).
  `ChunkDeltaCodec` komprimiert Abbau-Deltas für Spielstand und Netzwerk.
- **Starterze (#563):** Die Adern der Starthöhle stehen in `Planets/StarterOre` (rein, nicht im Bake). Wer Erze ändert, erhöht
  `OreDistribution.Version` (Weltkennung); Pflanzen und Meeresfunde würfeln mit `ScatterKey` und bleiben dadurch stehen.
- **Bodenbruch (#451–#453):** Abgebaute Zellen zerfallen in Brocken, sobald ihr Loch zu sehen ist (`Mining/GroundBreak*`, Naht
  `VoxelPlanet.Breaking`). Nur Anzeige, instanziert, kein GameObject je Brocken; Buchung und Zeitpunkt des Abbaus bleiben. Neue
  Abbauwege nennen ihren `BreakStyle` (nur hinten ergänzen), Gäste bekommen ihn als `BreakNote`.
- **Materialbuchhaltung ist eine Invariante:** Jeder abgebaute Kubikmeter wird genau einmal gebucht (`DrillStroke` → Rucksack →
  Kapsel der Stufe → Laderarm und Rohr → Orbit, oder Sofortverkauf direkt als geliefert). Die Vollprüfung vergleicht
  entfernte Menge mit Rucksäcken, Kapseln, Arm, Rohr und Lieferungen.
  Neue Materialflüsse müssen diese Bilanz erhalten (Ausnahme: Spielstände mit `DeveloperMode.Tainted`).
- **Koop (bis 4 Spieler):** `Core/ExpeditionCrew` betreibt Solo und Host mit denselben Regeln, je Crewplatz ein
  `CrewMember` (Platzvergabe rein in `CrewRoster`). Gäste senden nur Absichten (`unload`, `load`, `fire`, `upgrade`,
  Platzierungsziel …); der Host prüft sie mit denselben reinen Funktionen und synchronisiert den Zustand (Beitritts-Snapshot
  + Deltas). Transport über `Net/ICrewTransport`: TCP (Port 24781, LAN/Tests) oder Steam P2P (`Net/SteamCrewTransport`,
  Steamworks.NET, App-ID nur in `SteamService.AppId`). `Net/CrewSession` trägt Transport und Steam-Lobby vom Titel über den
  Lobbyraum (`Net/LobbyRoom`) in die Spielszene. Neue Interaktionen brauchen beide Wege.
  Abschnitte des Zustands reisen nur bei Änderung (`Core/CrewSections`, `CrewPacket.same`); Posen je Takt.
- **Spielstand:** `Core/ExpeditionSnapshot`, versioniert (aktuell v37), atomar geschrieben mit Sicherung. Vier Plätze
  (`Core/SaveSlots`, gewählt im Startbildschirm `UI/TitleScreen`); Tests nutzen `SaveSlots.FolderOverride`. Autospeichern
  schreibt im Hintergrund (`Core/SaveQueue`), F5, Menü und Beenden synchron. Schemaänderungen
  erhöhen die Version und migrieren ältere Stände. Generatoränderungen ändern die Weltkennung, sodass alte Stände
  abgelehnt statt still verändert werden. Das Aussehen der Figur gehört nicht in den Spielstand, sondern ins Profil
  (`Characters/CharacterProfile`, `character-profile.json` im selben Ordner).
- **Stufen der Kanone (#487–#491):** Zwölf Stufen in `ElevatorContracts_Akt1`. Schwellen nennen ihre Stufe über `Progression/StageGate`,
  nie als nackte Zahl; was eine Stufe öffnet, leitet `StageUnlocks` aus den Katalogen ab. Wer die Liste ändert, friert die alte neben
  `LegacyProgram.V32` ein und migriert. Meerwasser gibt `Progression/SeaPlan` nur für die Meeres-Stufen bis zur laufenden frei.
- **Freischaltungen (#605–#612):** Was eine Stufe öffnet, steht weiter nur in den Katalogen; `StageUnlocks` leitet alles ab (auch Bausatz,
  Rucksack, Härte, Limits), `StagePrize` nennt nur die Rangfolge. Die Enthüllung nach dem Schuss (`UI/UnlockShow`, Ablauf rein in
  `Progression/UnlockTimeline`) hat ein eigenes Canvas und folgt allein aus dem Anstieg der erfüllten Stufen. „NEU“-Marken sind lokal
  (`Progression/UnlockMemory`, `unlocks.json` je Platz), Animation nur über `UI/CasingReveal`. Das Schloss im Bauplan heißt nur „Stufe fehlt“.
- **Belohnungstakt (#629–#635):** Planetenmarken (`Progression/PlanetMarks`), Rückbau-Etappen (`DismantlePlan`) und Zwischenmomente
  (`StageBeats`) folgen rein aus dem Zustand; der Host zahlt beim Überschreiten, nichts davon steht im Spielstand oder Netz, Belohnungen sind
  nie Material. Logbuch, Rekorde, Sparziel (je Platz) und Errungenschaften (je Profil) liegen in lokalen Dateien über `Progression/LocalFile`;
  Errungenschaften nur hinten ergänzen. Meldungen laufen über `UI/ToastQueue` (Feiern verfallen nie).
- **Schuss und Finale (#492–#495):** Art und Klasse eines Schusses folgen rein aus Programm und Stufe (`Logistics/ShotProfile`), nie aus
  der Ladung; so zeigen Host, Gast und geladener Stand dasselbe ohne Netzfeld. Das Finale folgt `Progression/FinaleSequence`.
- **Raumstation (#496–#501):** Alle Plätze und beweglichen Teile kommen aus dem Modell (`Station/StationLayout`), nichts hart codieren.
  An Bord gibt es Werkzeuge, Stufen und Lizenzen (`Progression/UpgradeLicenses`), nie Fahrzeuge oder Maschinen; jeder Kauf prüft den
  Stand am passenden Pult (`StationDesk`), auch für Gäste. Die Station hat ein eigenes Finish (`Resources/FieldFinishStation`, #618): weiß, leichte Abnutzung, Tuschelinien, Regler in der Gruppe
  „Raumstation“. Licht an Bord kommt nach Ort aus `Station/RoomLight` (Regeln rein in `RoomLightRules`, Räume aus `StationLayout.Rooms`,
  #619), nie über ein eigenes Material für Dinge im Raum. Die Arme im Ausbauraum rechnen ihren Weg (`Station/StationArmIk`, Ablauf rein in
  `UpgradeBayRules`, #613–#615): keine festen Winkel setzen. Die Werkzeugwand
  hat kein Fenster (#524): Blick + E kauft oder rüstet aus; was ein Halter anbietet, sagt allein `Station/ToolOffer` (rein).
  Die Figur ändert man nur am Kleiderspind im Quartier (`ST_Wardrobe`, #561), nicht im Titel oder Inventar.
  Aus der verglasten Kuppel sieht man nicht den Live-Planeten, sondern seinen Stellvertreter (`Station/WindowPlanet`, Regeln rein in
  `WindowPlanetRules`, #603, #604): nur Anzeige, folgt Abbau und Wasserstand, nie gespeichert oder gesendet. Farbe, Relief, Nachtlicht und
  Wolken rechnet `Art/PlanetSurfaceMaps` je Pixel aus der gebackenen Welt (#621–#623, keine Bilddatei); die Sonne an Bord folgt rein aus der
  Umlaufphase (`Station/WindowSunRules`, #624), die Phase selbst wird nie verschoben. Der erste Blick ist inszeniert (`Station/PlanetReveal`,
  Regeln rein in `PlanetRevealRules`, #628). Weltkarte, Fernschale und Finale bleiben davon unberührt.
- **Tutorial (#580–#584):** Kein eigener Modus. Jeder Schritt folgt aus dem Spielzustand (`Progression/Tutorial`, rein) oder aus
  einer Marke für Dinge ohne Spur (`TutorialSeen`, nur hinten ergänzen; lokal in `tutorial.json` je Spielstandplatz, nie im Spielstand
  oder Netz). Texte als `tip.*` in `UI/LocalizationTutorial` mit höchstens drei Argumenten, Tasten nur über `UI/TutorialText`
  (`.pad`-Variante, wo das Gamepad keine Taste hat). Karte, Wegmarke (`UI/TutorialMarker`) und Seite „Anleitung“ lesen denselben
  `UI/TutorialGuide`; nichts davon legt eine zweite Platte ins HUD.
- **Stabile IDs:** Die Zahlenwerte von `MaterialId` sind Save- und Netzformat und dürfen nie geändert werden.
  Konfiguration liegt in ScriptableObject-Assets (u. a. `ScriptableObjects/Materials/`, `ElevatorContracts_Akt1`,
  `ToolUpgrades`, `PlacementRules`, Planet `StarterEarth`); veränderlicher Zustand gehört in den Spielstand.
- **Platzierung:** Alles, was auf dem Planeten steht (Elevator, Trichter, Masten, Roboter, Fahrzeuge, Deko), läuft über
  `Planets/Placement` (`PlacementService`, `PlacementCatalog`, Ghost im Baumodus `Mining/BuildPlanner`).
- **Bausatz (#476–#481):** Bauteile schnappen ins 4-m-Modulraster, dessen Lage das nächste stehende Deck vorgibt (`ModuleRules.AddressFor`,
  `ModuleLedger.PhaseAt`). Kantenteile decken genau eine Modulkante und werden gewendet, nicht gedreht. Pfosten sind reine Ableitung
  (`Construction/ModuleJoints`), nie gespeichert oder gesendet. Jede Konstruktion hat einen eigenen Rahmen (`SiteKind.Frame`, #525), damit
  sie an ihrem Platz waagrecht steht; welcher Rahmen gilt, sagt nur `ModuleRules.FindSite`. Auf Decks und der Kanonenplattform zieht die
  Schwerkraft der Spielfigur senkrecht zum Deck (`Construction/DeckField` rein, `DeckGravity`, #567): „oben“ der Figur immer aus `RadialPlayer.Gravity`. Gebäude am Boden nutzen nur Baufelder.
- **Spaß und Einrichtung (#543–#550):** Emotes, Stupser, Sitzen, Trampolin und Türen sind nur Anzeige: Sie reisen in den Anzeigebits der
  Pose (`Fun/EmoteCode`) oder folgen aus der Nähe (`Construction/DoorRule`), nie gespeichert. Möbel sind Rastergebäude ohne Fenster,
  Lampe, Pult und Ports; was ein Möbel kann, sagt allein `Fun/Furnishings`, Plätze und bewegte Teile kommen als Anker aus dem Modell
  (`Sitz<N>`, `Seite_A/B`, `Feld`, `Stange_*` …, der Ursprung eines Gebäudes liegt an seiner Vorderkante). Spieltische rechnet der Host
  mit reinen Regeln (`ITableGame`); sie zahlen nie etwas aus. Szenenseite: `Fun/FunDriver`, `Fun/GameTables`, `Player/EmoteView`; im Lobbyraum `Fun/LobbyEmotes` (nur Emotes).
- **Montage (#454–#456):** Jeder Weg folgt allein aus dem Auftragsfortschritt (`Vehicles/AssemblyPlan`, rein), nie aus der Zeit; so
  zeigen Laden und Gast dasselbe ohne neue Daten. Kran, Arme und Drehteller der Werkstatt treibt `AssemblyView.Drive` nach dem
  Rig-Vertrag in `Buildings/WorkshopLayout`.
- **Federung (#526–#530):** Nur Anzeige, nie gespeichert oder gesendet. Stationen `Federpunkt<i>` im Modell → Bodenprobe →
  `Vehicles/Suspension` (rein) → Signale `Travel<i>` für Zeilen in `VehicleMotions` und der gefederte Körper für Modell und Kamera.
  Federbeine folgen dem Namensvertrag `Federbein<N>_Zylinder/_Stange/_Spirale` (`Vehicles/StrutPairs`, auch in der Montage). Zahlen
  nur in `SuspensionSpec.Of`; ob eine Änderung ruhiger fährt, sagt `VehicleSmoothnessPlayTests` (QA-033), nicht das Gefühl.
- **Wasser:** Jeder Wasserkörper hat ein Reservoir (`Logistics/WaterWorks`) und einen Pegel (`Planets/WaterLevels`,
  Kurve aus `WaterBasins`). Pumpen sind Rastergebäude (`Buildings/PumpRules`, `WaterIntake`). Die Wellen kommen aus
  `Planets/WaterWaves` und müssen in C# und `Art/Shaders/WaterWaves.hlsl` gleich bleiben. Unterwasser: `Art/UnderwaterView`
  + `UnderwaterFeature` (Renderer-Eintrag nur über `Editor/UnderwaterFeatureSetup`).
- **Bauwerke und Grabungen (#386–#395):** Maße nur in `Planets/StructureSpecs`, Höhe nur über `StructureSiting`, nie von Hand.
  Halb verschüttet im Bake; frei ab 92 % (`Progression/ExcavationSites`, Host zählt und zahlt, Belohnung nie Material).
  Physikebene `Structure`: Werkzeuge und E zielen hindurch, Körper nicht.
- **Meeresgrund (#512, #513):** Pflanzen unter der ursprünglichen Wasserlinie kommen aus `Flora/FloraFieldSea` mit eigener
  Zufallsfolge, die Regel des Landes bleibt unberührt. Die sechs Funde `Sea_*` stehen **nicht im Bake**: Plätze rein aus
  `Planets/SeabedFinds`, Maße in `Planets/SeabedSpecs`, „entdeckt“ folgt allein aus der Wasserlinie (`Progression/SeabedDiscovery`),
  nie gespeichert oder gesendet. Wer hier etwas ändert, darf `StructureSpecs` und die Weltkennung nicht berühren.
- **Pflanzen (#396–#403):** `Planets/Flora`, instanziert, **kein GameObject je Pflanze**; `FloraField` ist deterministisch,
  gespeichert und gesendet werden nur gefällte. `FloraSpecies` nur hinten ergänzen. Roden über `Mining/PlantCutting`; Bauen und
  Fahren räumt über `ClearPlants` ohne Ertrag. Sichtweite und Vorladen kommen aus den Einstellungen
  (`FloraRange`, `FloraQuality`, #463, #467), nie aus der Augenhöhe; die Stufen wechseln sofort. `FloraSight.Keep` und `FloraKeep` in
  `Flora.hlsl` müssen gleich bleiben (#434), ebenso `FloraSight.LodSize` und `FloraLodSize`.
- **Orbitalkanone (Klassen heißen weiter `EarthElevator`/`SpaceElevatorRig`):** `SpaceElevatorRig` liest alle Maße, Plätze
  (`SE_Slot_XX`), Ports (`SE_Port_XX`), Kapselplätze, den Laderarm und den Schaft samt Antrieb (`SE_Shaft_*`, #532) aus dem importierten
  Blender-Modell; nicht hart codieren. Die Kanone hat keine Beine: Sie fährt an einem Schaft zum Planetenherz herunter, der fest am
  Planeten steht (`Logistics/CannonShaft`, Regeln rein in `ShaftPlan`); nur Anzeige und Körper, nie gespeichert oder gesendet. Stufenregeln stehen rein in `EarthFreight` (ENTSCHEIDUNGEN #362–#375): je Anforderung eine Kapsel in Auftragsgröße,
  alles andere wird sofort verkauft, kein Übertrag, ein Schuss je Stufe, gefeuert nur durch den Spieler.
  Zwölf Behälter stehen immer im Ring, einer je Material (verschlossen, wenn die Stufe ihn nicht braucht); der Laderarm läuft auf der
  Ringschiene (`LoaderMotion`). Der Schuss folgt `FiringSequence` (Schuss bei 9 s, Ankunft und Buchung bei 21 s, #378–#385).
  Materialtransport erfolgt über Traktorstrahl-Ketten (`BeamNetwork`) zu Ports, **keine Förderbänder** (Designentscheidung). Ketten beginnen an einem Mast direkt an der Quelle
  (`BeamLine.MastStart`) oder an einem Sammeltrichter (nur Handeinwurf, `IsFunnel`). **Nichts verknüpft sich von selbst**
  (ENTSCHEIDUNGEN #353–#357): Quelle und Ziel setzt nur ein Klick mit dem Mastwerkzeug (`Mining/BuildPlannerBeams`,
  reine Regeln in `Logistics/BeamBuild`) oder der Verknüpfen-Modus.
  Die Strahl-Lizenz ist bis Mk III die Stufe aller Masten und Trichter, einzelne Knoten rüstet niemand aus (#560); Mk IV ist eine eigene
  Mastart (Schwebeknoten), ihre Lizenz schaltet nur die Karte frei (#565); der Sammeltrichter hat kein
  Mengenlimit (#559).
- **Klang (#533–#540):** Nur Anzeige, nie gespeichert oder gesendet; nach Laden und Beitreten klingt nichts, was schon steht. Alles
  spielt über `Audio/SoundBoard` (`Play`, `PlayAt`, `SoundLoop`, `SoundVoices`), nie über eigene Tonquellen. Was wann klingt, sagen
  reine Regeln (`StepSound`, `ToolTone`, `MachineTone`, `EngineTone`, `AmbienceMix`, `UiCues` …); die Szenenseite (`PlayerSound`,
  `MachineSound` …) fragt Zähler ab, keine Events. Lautstärke kommt aus der Pegelklasse im Katalog, nicht aus dem Code. Knöpfe klingen
  nur über `UiMotion.ButtonSound`; ein Vorgang, ein Klang (#539).
- **Gebäudefarben (#510):** Paletten in `Art/BuildingPalette` (nur hinten ergänzen), lokal in `settings.json`, nie im Spielstand
  oder Netz. Handwerkzeuge und gebackene Icons behalten die Werksfarben.
- **UI:** Alle sichtbaren Texte kommen aus `UI/Localization` bzw. `LocalizationTexts`/`LocalizationField` (Deutsch ist
  Autorensprache, dazu Englisch); absolute Anker, keine Layoutgruppen. Tasten in Hinweisen immer über `InputHints`, nie fest
  im Text. **Zwei Baukästen (#594–#601):** Das HUD und alles, was man im Spiel sieht (Schilder, Marken, Emote-Rad), ist
  „Feldgerät“ (#328–#361) aus `UiKit`, `UiGauges`, `UiShape`, `UiMotion`; diese Klassen sind eingefroren
  (`UiKitFrozenTests`, `HudFrozenPlayTests` gegen `Docs/QA/HUD-Abdruck.txt`) und werden für Menüs nicht geändert. Menüs und
  Gerätefenster sind „Gehäuse“ (rote Lackplatte, Glasfeld, Gummitasten): Farben und Maße nur aus `CasingKit`, Fenster über
  `CasingFrame.Window` (Kopf, Unterseiten, „⋯“-Menü), Bedienteile aus `CasingControls` (Taste, Dropdown, Auswahlseite
  `CasingPick`, Schalter, Stepper, Schieber), Anzeigen aus `CasingGauges`/`CasingShape` (Zeiger, Digitalwert, Tank, Fluss);
  Lack, Tasten, Glas und Puffer zeichnet `CasingArt`. Ruhende Gerätebauteile dürfen gemalt sein (#650). Originale unter
  `Docs/Art/Quellen/UI` in `Geraete.tsv` eintragen und **Planet Harvest → UI → Grafiken übernehmen** ausführen.
  Über `DeviceArtLibrary.Get` beim Aufbau lesen, fehlende Ebenen durch die Codegrafik ersetzen. Bewegungen und Zustände
  zeichnet weiterhin das Gesicht. Auf Lack steht nur Papierweiß, Signalfarben nur auf Glas und Gummi
  (#599); je Fenster höchstens eine gelbe Haupttaste. Auswahl nie durch Durchklicken, sondern Dropdown oder Unterseite (#598);
  Esc/B geht über `CasingBack` erst aus Liste und Unterseite, dann schließt das Fenster. Tastatur und Gamepad gehen zeilenweise
  durch ein Fenster (`CasingNav`, #602): keine eigene Navigation je Fenster setzen. Kontrollblatt: **Planet Harvest →
  UI → Kontrollblatt schreiben**. Was man gerade tun kann, liefert die reine Klasse `UI/ActionGuide` (Tastenliste,
  Blickkarte). Das HUD (`EarthHud` + `HudParts`) darf in Ruhe höchstens 9 % des Bildes bedecken (`HudCoveragePlayTests`).
  Geräte öffnen das angedockte `BuildingScreen` (ohne Reiter, #350): Jedes Gerät hat genau ein „Gesicht“ (`DevicePart`,
  gewählt über `BuildingSheet.Part`), das seine Funktion als große Grafik zeigt und seine Größe selbst nennt
  (`DevicePart.Size`; das Fenster wächst darum bis höchstens 640×660, #596); Aktionen stehen als Worttasten unten, Seltenes
  unter „⋯“ (#597); keine Übersichts- oder Verbindungslisten. Die Logistikübersicht ist die Weltkarte
  (`UI/LogisticsScreen` + `WorldMap*`, Globus aus `Art/PlanetGlobe`, #359). Schilder in der Welt bekommen ihre Platte
  über `UI/WorldLabel`. Bilder kommen aus `GameIcons`, Symbole aus `IconKit`. Gemalte Bilder und Umrisse schützt die Liste
  `Docs/Art/Quellen/UI/Icons.tsv` beim Backen (#643). Originale mit C2PA aufbewahren.
  Für jeden Wert von `Icon` ein 96-Pixel-Bild `Glyph_*.png` in der Bibliothek hinterlegen. Dinge erhalten den
  Umriss ihres eigenen Bilds. Alle Zustände müssen auch in einer Farbe unterscheidbar sein (#301, #484, #649).
- **Shader-Look:** Alle einstellbaren Grafikwerte (Geländekonturen, Technikkonturen, Punktraster, abgenutztes Metall,
  Schatten, Licht, Farben) stehen in `Art/ShaderLookSettings` (Tabelle `LookParams`); `Art/ShaderLook.Push` wendet sie an.
  Linien bekommen nur das Gelände (Pass `PHTerrainMask` in `EarthTerrain.shader`) und die Technik samt Raumstation (Pass `PHInkMask`, nur in
  `Resources/FieldFinishWorn.shader` und `Resources/FieldFinishStation.shader`), nie Figuren, Pflanzen, Wasser, Container oder Alien-Technik. Technik bekommt ihr
  Material über `ModelLibrary.Spawn` → `Art/IndustrialPalette.Finish` (Farbtabelle + Verschleiß, ENTSCHEIDUNGEN #274–#277).
  Werte liegen lokal in `shader-look.json`, nicht im Spielstand. Renderer-Eintrag nur über `Editor/ShaderLookSetup`.
- `Assets/_Game/Resources` enthält nur Shader, die per `Resources.Load` geladen werden (dazu Schriften, das kleine
  Werk-Preset `ShaderLook.asset` und `GroundBreak.mat`, das die Instanzierungs-Varianten im Build hält, #462). Keine großen Daten dort ablegen.
- Entwicklermodus (`Core/DeveloperMode`): F12-Panel, F6-Flug, nur im Editor, in Development-Builds oder mit `-ph-dev`.

## Dokumentation und Arbeitsweise

- Maßgebliches Design: `Docs/Design/Planet_Harvest_Spieldesign_und_Entwicklungsplan.docx` (geht älteren Markdown-Dokumenten vor),
  aktuelle Richtung in `Docs/CURRENT_GAME_DIRECTION.md`.
- Arbeitsaufträge kommen als `AUFTRAG*.md` (Projektroot bzw. `E:\Planet_Miner\`). Den tatsächlichen Stand zuerst mit
  `git status`, aktuellem Branch und Historie prüfen; vorhandene Systeme nicht neu bauen.
- Nach einem Arbeitsschritt wird ein Statusbericht `Docs/STAND_<Datum>[a-d].md` angelegt (Branch, Umsetzungstabelle, Hinweise,
  Offenes). Designentscheidungen werden fortlaufend nummeriert in `ENTSCHEIDUNGEN.md` festgehalten, Bildraten-Messungen als
  `Docs/Reports/QA-NNN-*.md`. `README.md` (Steuerung) und `ARCHITECTURE.md` bei Verhaltensänderungen aktualisieren.
- KI-Nutzung für Steam: Neue Inhalte aus generativen Modellen (Bilder, Texturen, Audio, Modelle, Shopmaterial) und jede
  neue Art KI-gestützter Inhalte vor dem Einchecken in `Docs/KI_NUTZUNG.md` eintragen; KI zur Laufzeit nur nach eigener
  Entscheidung (ändert die Steam-Angabe).
- PRs folgen `.github/pull_request_template.md`. PRs nur auf ausdrücklichen Auftrag öffnen.
