# Technische Architektur

> **Lesehinweis (B-21, 05.12.2026):** Die Abschnitte tragen ihren Stand (Datum, Spielstandversion) und beschreiben das
> System zu diesem Zeitpunkt; ältere Versionsangaben (v9 … v19) nennen, seit wann ein Feld existiert. Aktuell gelten:
> Küstenplanet **r 340 m** (gebackene Grundwelt, Abschnitt „Küstenplanet“) und die Spielstandversion aus dem Abschnitt
> „Spielstand“ am Ende (`ExpeditionSnapshot.CurrentVersion`). Die Prototyp-Welt r 150 m (`StarterEarth`, Generator 6) ist
> historisch und nur noch Testwelt.

## Spielbare Erd-Szene

`EarthVoxelGrid` sampelt das feste Dichtefeld. `VoxelData` führt entfernte Materialzellen und aktualisierte Dichten. Der Surface-Net-Mesher von `VoxelPlanet` berechnet gemeinsame Randvertices aus benachbarten Samples. Ein Schnitt markiert die betroffenen Chunks einschließlich ihrer Randnachbarn. Pro Frame werden bis zu vier Meshes und Collider aktualisiert. Vollständige Wiederherstellung aktualisiert die betroffene Geometrie vor dem Versetzen der Spieler.

`DrillStroke` bucht jeden abgebauten Kubikmeter in genau einen Rucksack. `EarthFreight` verbucht den Frachtwert bei Ankunft im Orbit und führt exportierte Volumen pro Material. `ExpeditionCrew` betreibt dieselben Regeln im Solo- und Hostbetrieb. Ein Gast sendet Bewegungszustand und Bedienabsicht. Der Host prüft den Zielstrahl, die Werkzeugreichweite, den Takt und die freie Kapazität. Eine geordnete TCP-Verbindung überträgt beim Beitritt einen vollständigen Snapshot und danach die neu entfernten Zellen. Beim Laden wechselt die Weltgeneration für ausstehende Netzwerkbefehle.

Der komprimierte Spielstand enthält Weltkennung mit Seed, Generatorversion und Einstellungen, Zelldeltas, zwei Crewplätze und die Liftbuchhaltung einschließlich Flugphase. Die Vollprüfung vergleicht die entfernte Menge jedes Materials mit den Rucksäcken, Behältern und ausgelieferten Mengen. Geschrieben wird zuerst in eine temporäre Datei, danach atomar mit Sicherung des Vorgängers.

## Materialien, Elevator-Aufträge und Planetenfortschritt

`MaterialDefinition` (ScriptableObject, `ScriptableObjects/Materials/`) beschreibt je Material Anzeigename,
Dichte in kg/m³, Credits pro m³, Containervolumen, Containertyp und Farbe. Schlüssel bleibt der
`MaterialId`-Enumwert; seine Zahlenwerte sind Save- und Netzformat und werden nie geändert.
`ElevatorContractSet` (`ScriptableObjects/ElevatorContracts_Akt1.asset`) listet die lieferbaren Materialien
(Reihenfolge = Portplätze an der Orbitalkanone) und die geordneten Aufträge mit Mindestmengen mehrerer Materialien und
einmaligem Abschlussbonus. Der Elevator-Prefab referenziert das Asset und erzeugt daraus ein reines
`FreightProgram` ohne Unity-Objektbezüge.

`ContractLedger` führt die gelieferten Volumen pro Material und die Stufe (`Completed`) als eigenen Zustand. Eine Stufe
endet nur mit der Ankunft ihres Schusses (`CompleteStage`); Verkäufe zählen allein für die Summen (`RecordSale`), nichts
geht auf spätere Aufträge über (#362). Der Bonus eines Auftrags wird genau einmal gezahlt; der Spielstand
speichert dafür die Zahl bereits vergüteter Aufträge. Volumen-Credits werden kumulativ und ganzzahlig
(Tausendstel-Credits) abgerundet, sodass viele kleine Lieferungen denselben Betrag wie eine große ergeben.

**Logistikstufen** (`Progression/LogisticsTiers`, ENTSCHEIDUNGEN.md #124, #364): Nach 0 / 4 / 6 / 9 / 12 / 15 Aufträgen
nimmt ein Port 1 / 1 / 2 / 2 / 3 / 4 Ketten (`LinesPerPort`). Containergrößen bestimmen sie nicht mehr; den Faktor nutzt nur
noch das Balancemodell. Die Stufe folgt aus den erfüllten Aufträgen, Spielstand und Gast brauchen kein eigenes Feld.
Werkzeuge, die ohne Rucksack liefern (Dynamit-Überlauf, Singularität, `ExcavationScheduler.DeliverAll`), füllen zuerst die
Kapseln der Stufe und zählen für Aufträge, Bonus und Quote, zahlen aber keine Volumen-Credits
(`DeliverDirect(…, volumeCredits: false)`), auch nicht beim Schuss (#367); der Ankerpfeiler beim Absenken zahlt.

`PlanetProgress` misst die globale Quote als Orbitvolumen relativ zum ursprünglichen festen Planetenvolumen
und weist Laderarm, Rohr und Schuss (im Flug), Kapseln auf dem Deck und Rucksäcke getrennt aus. Das HUD zeigt Auftrag, Teilmengen,
Orbitquote und die getrennten Mengen.

Spielstand Version 2 speichert Liefer- und Containermengen indiziert nach `MaterialId`. Version-1-Stände
(Arrays pro alter Auftragsposition Erde, Stein, Eisen, Kupfer, Quarz) werden beim Laden migriert; bereits
erfüllte Aufträge gelten als vergütet, damit Laden keine Credits erzeugt.

## Werkzeug-Upgrades

`ToolUpgradeSet` (`ScriptableObjects/ToolUpgrades.asset`, referenziert vom FieldEquipment-Prefab) definiert
drei Achsen mit Stufen aus Preis und Wert: Abbauradius (Faktor auf die Schnittgröße), Abbaugeschwindigkeit
(Faktor auf die Schlagfrequenz) und Aufnahmekapazität (Rucksackvolumen in m³, Stufe 0 = 24 m³).
`ToolUpgrades` hält die Stufen eines Spielers; bezahlt wird aus dem gemeinsamen Elevator-Guthaben, nur an
der Werkbank (Tasten 4–6 im Werkstattmenü). Im Koop sendet der Gast eine `upgrade`-Absicht; der Host prüft
Nähe zur Werkbank und Guthaben, wendet Radius und Takt auf die Gast-Schnitte an und überträgt die Stufen im
`MinerSnapshot`. Die Stufen liegen im Spielstand je Crewplatz; ältere Stände ohne Feld laden als Stufe 0.

**Stand Plan 3.3 (Spielstand v17):** Radius und Takt sind Altachsen; die Werkzeuge haben eigene Stufen 0–4
(`Player/HandToolCatalog`: Muster, Reichweite, Härteklasse, Merkmale, Preis, Auftragsschwelle; `MiningTools` hält Besitz
und Stufe je Spieler). Ein Klick ist ein Einstich (`DrillStroke`), Halten baut nur mit Dauerwerkzeugen (`ContinuousCut`).
Härte: `Planets/Strata` (`StrataMap`, Schicht je Zelle, unabhängig vom Abbau) gibt jeder Zelle eine Härteklasse;
`Mining/MiningAccess.CellGate` prüft in fester Reihenfolge Planetenkern, Schutz (Fundament eines Teleporters am Boden; unter der Kanone ist seit #531 nichts geschützt) und Härte
gegen die Freigabe des Werkzeugs bzw. Fahrzeugs (keine Allokation je Prüfung). Systempfade (Plattformsenkung,
Replikation) laufen ohne Gate. Der Entwicklerschalter „Härte ignorieren“ (`DeveloperMode.IgnoreHardness`) hebt nur die
Härte der lokalen Handwerkzeuge auf und markiert den Spielstand (`Tainted`). Das Tutorial nennt als ersten Kauf die
günstigste Werkzeugstufe (`Onboarding.CheapestToolStage`, Handbohrer Stufe 1).

## Tutorial (Progression/Tutorial, #580–#584)

Kein eigener Modus: `Tutorial` (rein) ist eine feste Liste von 25 Schritten in fünf Kapiteln. `UI/TutorialGuide` liest je
HUD-Takt das Spiel in einen `TutorialState` und fragt `Tutorial.Next` nach dem ersten offenen Schritt. Erledigt ist ein
Schritt durch seinen Zustand (`Fact`: Rucksack, Stufe, Schuss, Käufe, Ketten, Bauteile), durch eine Marke (`TutorialSeen`
für alles ohne Spur: Fenster geöffnet, Station besucht, Planet aus der Kuppel gesehen, verkauft …) oder weil der Zustand ihn einschließt (`Implied`).
Die Marken und der Schalter „Hinweise im HUD“ liegen je Spielstandplatz in `tutorial.json` neben den Spielständen
(`Progression/TutorialMemory`), nie im Spielstand oder Netz; Gäste merken nur für die Sitzung. Was die Karte „Nächster
Schritt“ zeigt, ordnet `Tutorial.Card` (Finale, erstes Gebäude, Schritt, Erzhinweis, Sparziel). Texte stehen als `tip.*` in
`UI/LocalizationTutorial`, Tasten und Preise setzt `UI/TutorialText` ein (`.pad`-Variante ohne Taste am Gerät). Das Ziel
eines Schritts (`Tutorial.Goal`) zeigt `UI/TutorialMarker` als Schild in der Welt und im Kompass; die Seite „Anleitung“
(`UI/TutorialScreen`, `FieldMenu.Tutorial`) listet alle Schritte aus demselben `TutorialGuide`. Neue Schritte: Enum,
`Fact` oder Marke, Text in beiden Sprachen (höchstens drei Argumente), bei einer roh gelesenen Taste die `.pad`-Variante.

## Platzierung (Planets/Placement)

Ein Regelwerk für alles, was auf dem Planeten steht. `PlacementService` ist reine Berechnung über eine
`IPlacementGround`-Schnittstelle (Strahl gegen das Terrain): Wand-/Deckenprüfung am Zielpunkt, Reichweite, Rahmen auf der
radialen Planet-Hochachse mit Yaw, freier Himmel über dem Platz, Mehrpunktprobe über den Footprint (Raster bzw. Ringe),
Ausgleichsebene (Neigung, Rauheit), Fuß auf dem höchsten Kontakt minus Sinktiefe, Fundament bis unter den tiefsten Kontakt,
danach die Regeln des Aufrufers. Ergebnis ist ein `PlacementResult` (Pose, Fundamenttiefe, Lokalisierungsschlüssel des
Grundes). `PlanetPlacement` verbindet das mit der Szene: Terrain-Layer `Terrain` (nur Voxel-Chunks), Überlappung gegen alle
anderen Layer, Schutzzonen (Fundament eines Pads am Boden), freizuhaltende Flächen (Plattform, Brücke, Jetpack-Dock, Teleporter-Balkon), Wasser,
und eine Standortsuche (`Site`) für vom Spiel gesetzte Objekte. Footprints liegen im `PlacementCatalog`
(`ScriptableObjects/PlacementRules.asset`). Nutzer: Elevator, Teleporter-Pad, Pumpe, Sammeltrichter, Traktormasten,
Bohrroboter, Fahrzeuge (Parken/Absteigen), Basis-Deko. `Grounding` baut nur noch das sichtbare Fundament einer bestätigten
Pose. Der Baumodus (`Mining/BuildPlanner`) zeigt einen Ghost (`PlacementGhost`) mit derselben Auswertung; ein Gast sendet
Ziel, Normale und Yaw planet-lokal, der Host prüft mit derselben Funktion und meldet das Ergebnis zurück. Gespeichert wird
die bestätigte Pose (Spielstand Version 7).

## Orbitalkanone (Logistics, Progression)

Entscheidungen #362–#385. Die Kanone ersetzt den Space Elevator; `EarthElevator`, `SpaceElevatorRig`, `SpaceElevatorModel`,
`EarthFreight`, `ShippingMenu` und die Modellnamen `SE_*` behalten ihre Namen (#363).

- **Regeln (`Progression/EarthFreight`, rein):** Je Anforderung der laufenden Stufe ein Stufencontainer, so groß wie die
  Anforderung (`StageCapacity`, `StageLoad`, `NeededForContract`; höchstens `ContractSpec.MaxRequirements` = 4). `Load`, `Unload`
  und `DeliverDirect` füllen zuerst ihn, der Rest wird sofort verkauft (`SoldCredits`, `SoldVolume`, `LastSale`). Abgelehnt wird
  nichts, hinter der Kanone staut sich also nichts. `Load` wirft nur bei Material außerhalb des Programms.
- **Lader und Schuss:** Volle Container stehen in `Queue`. `Flying`, `Returning`, `LegProgress` und `CabinLoad` beschreiben den
  Laderarm (12 s hinauf, 7 s zurück, für jeden Platz gleich lang), `Chambered` das Rohr, `State(material)` fasst das je Material
  zusammen (`CapsuleState`). `CheckFire` nennt den Grund (`FireCheck`), `Fire` startet den Schuss (`ShotFlying`): 9 s Zündung,
  12 s Flug, `ShotProgress` läuft über beides zusammen (`ShotSeconds` = 21), `Igniting` und `ShotRemaining` sind daraus abgeleitet.
  Erst die Ankunft zahlt Mengengeld und Bonus, schließt die Stufe, öffnet die nächste und meldet `ContractsRewarded`. `Hold`
  (Absenken) sperrt neue Laderfahrten und den Schuss; was schon am Arm hängt oder fliegt, kommt an, und die Plattform wartet
  darauf (#385). `ForceStage` nur für Entwicklermodus und Szenarien.
- **Schaft statt Standfüße (#531, #532):** Die Kanone hat keine Beine. Sie steht auf einem Schaft, der von ihrer Nabe bis ins
  Planetenherz reicht, und fährt beim Absenken an ihm herunter. Das Modell enthält ein Stück (`SE_Shaft_Segment`, 8 m, Ursprung
  unten), den Anker auf dem Herz (`SE_Shaft_Foot`) und den Antrieb im Antriebsschacht der Nabe (`SE_Shaft_Drive`, sechs Ritzel
  `SE_Shaft_Pinion_NN` auf Zahnstangen, sechs Bremsbacken `SE_Shaft_Clamp_NN`, Warnlampen `SE_Shaft_Signal`).
  `Logistics/CannonShaft` stapelt Kopien des Stücks vom oberen Ende bei der Landung bis ins Herz, **fest am Planeten** (je
  Kopie eine eigene Detailstufen-Gruppe), und schneidet den Stapel dort ab, wo die Plattform steht: Das angeschnittene Stück
  bekommt ein eigenes Netz, dessen Punkte über der Schnittebene auf die Ebene gedrückt werden; sie liegt in der Nabe und ist nie
  zu sehen. Regeln rein in `Logistics/ShaftPlan` (Anzahl, Schnitt, Ritzelwinkel, Backen). `SpaceElevatorRig.DriveShaft` dreht die
  Ritzel um Tiefe ÷ Teilkreisradius und schiebt die Backen; sie öffnen in der Warnzeit und schließen nach dem Aufsetzen.
  Alles folgt aus Landung und Tiefe der Plattform: nichts davon steht im Spielstand oder im Netz.
  **Boden:** Unter der Kanone ist nichts geschützt, auch nicht um den Schaft (`EarthMining.IsProtected` kennt nur noch das
  Fundament eines Teleporters am Boden). Der Schaft hat einen Körper auf der Ebene `Structure`: Körper stoßen an, Werkzeuge
  zielen hindurch. Das Absenken ist unverändert: `SampleFootprint` lässt den Bereich um den Schaft aus, `ReleaseAnchor` räumt
  und bucht, was dort noch steht. Für die Inselsuche der Drohnen ist der Bereich kein Anker mehr.
- **Szene (`Logistics/EarthElevator`):** zwölf Plätze im Ring um das Rohr, Platz i gehört Material i des Programms (`BayAzimuth`,
  `Container(material)`; `Capsule(material)` nur, solange die Stufe es verlangt). Auf jedem steht immer eine `StageCapsule` aus
  der Vorlage ihres Materials (`SpaceElevatorRig.CapsuleFor(ContainerKind)`): offen (`Open`, Größe logarithmisch über `ScaleFor`,
  Füllstand, Schild) oder verschlossen (`Seal`, dunkel, „wird sofort verkauft“). `Slot`/`Plots` sind die Portplätze je Material.
  `CargoStream` fliegt vom Trichter zur Kapsel oder zur Ankaufluke. Marker: `ElevatorIntake` (Trichter), `ShippingTerminal`
  (Verschluss), `LaunchTrigger` (Feuerpult).
- **Bewegung:** `LoaderMotion` (rein) ist der Fahrplan des Arms, allein aus dem replizierten Laderzustand: auf der Ringschiene zum
  Platz, greifen, über den Ring heben, auf dem kürzeren Weg zurück zur Weiche bei 270° (`HomeAzimuth`), am Rohr hinauf, über die
  Mündung schwenken, loslassen, zurück. Gäste lassen den Fortschritt zwischen zwei Paketen selbst weiterlaufen. `LoaderArm`
  rechnet daraus die Gelenke (`RobotIk.TwoBone`, Maße aus der Ruhelage des Modells). `SpaceElevatorRig` setzt Rohrsegmente und
  Schiene (`SetBuilt`), Schlitten (`SetCarriage(height, azimuthDegrees)`), Kammerlampen, Pultlampe und Rückstoß (`Animate`);
  `Arm`, `Capsule`, `FireConsole` und `Buyer` dürfen fehlen.
- **Zündfolge (`Logistics/FiringSequence`, rein, #383):** `At(age, segments)` liefert aus dem Alter des Schusses das ganze Bild
  (`FiringFrame`): `Lock` 0–2 s, `Charge` bis zum Schuss bei 9 s, `Flight` bis 21 s, `Afterglow` bis 30 s. `FiringClock` führt die
  Zeit (Host genau, Gast geglättet) und steigt beim Laden oder Beitreten in der richtigen Phase ein. Daran hängen Segment- und
  Kammerlampen, der Feuerhebel, der Rückstoß (`RecoilTravel`), `CannonBlast` (Spulen, Ventile, Blitz, Druckwelle, Rauchsäule,
  Geschoss mit Spur; einmal gebaut, ein Schuss bewegt und stößt nur aus) und `Audio/CannonVoice`. Der Blitz beleuchtet die
  Umgebung über `_PH_Blast` in `PlanetToon.hlsl`. `ShotFired` und `Rumbled` lösen `ViewShake` aus.
- **Bedienung und Koop:** `EarthMining.RequestFire` für Feuerpult (`HoldToFire`, 0,8 s) und Ladestand. Absichten: `unload`
  (Reichweite zum Trichter), `load` (Kapsel im Blick, nur ihr Material und höchstens ihr Rest), `fire` (Abstand zur Plattform,
  Alarm, `CheckFire`). Der Frachtzustand reist vollständig mit; Arm, Kapseln und Schuss leitet jede Maschine daraus ab.
- **Ladestand (`UI/ShippingMenu`, `FieldMenu.Shipping`):** Kapseln als Säulen in Ringreihenfolge, Sofortverkäufe, Rohr mit
  Schlitten und Feuerknopf, Plattformstreifen, Knöpfe für Drohnenrouten und Weltkarte.
- **Spielstand (seit v31):** `FreightSnapshot` mit `stage`, `chamberByMaterial`, `advanceByMaterial`, `unpaidByMaterial`, `shot`,
  `shotProgress` und den Verkaufssummen; `EarthFreight.Check` prüft geladene Stände. `UpgradeToCannon` migriert 30 → 31 (#371).
  Bilanz: `BalancePool.Containers` = Kapseln, `Cabin` = Arm, Rohr und Schuss, `Orbit` = geliefert samt Verkauf.
- **Modell:** Kit `Tools/Blender/kanone/` → `OrbitalCannon_v1` in `Art/Models/Base`, Import und Prefab über
  `Editor/SpaceElevatorImport` (Menü „Orbitalkanone Prefab bauen“). Schnittstellenmaße des Decks und die Ringwinkel stehen in
  `k_layout.py`, die zwölf Vorlagen `SE_Capsule_<ContainerKind>` in `k_containers.py`; `k_check.py` prüft ihren Vertrag, die freie
  Rundfahrt und die Reichweite des Arms (#379).
- **Testwelt:** Station 64 verkauft stufenfremdes Material, füllt eine ganze Stufe und feuert.

## Space Elevator v3 (Logistics)

> Abgelöst durch die Orbitalkanone (ENTSCHEIDUNGEN #362 ff.); weiter gelten der Import der `ph_*`-Eigenschaften und `COL_*`, das Auslesen aller Maße durch `SpaceElevatorRig` und die Brücke, nicht mehr Kabine, Halteseil, Rollen und die alten Container.

Modell aus `BlenderExports/SpaceElevator` mit Importskala 0,55 (`SpaceElevatorModel.Scale`). `Editor/SpaceElevatorImport`
liest die `ph_*`-Properties in `Art/ModelPart`, macht aus `COL_*` Collider (`COL_CoreAnchor_Keepout` nur als Volumen: seit #531 kein Abbauschutz mehr, nur noch der Bereich, den die sinkende Platte mitnimmt) und baut das Prefab mit
LODGroup; LOD1/2-Teile hängen unter ihrem LOD0-Teil, Folgeteile (`ph_follows`) unter dem bewegten Teil.
`SpaceElevatorRig` liest alle Maße aus dem Modell (Plattformradius, Deckhöhe, Kabinenweg, Keep-out-Zylinder, Einspeisung)
und steuert Turmsegmente, Krone/Tether, Kabine mit Schranke, Leuchten, Rollen, Statusanzeigen und die Brücke (Port von
`plan_chain` gegen das echte Gelände). `EarthElevator` verbindet das mit `EarthFreight`: Die Container stehen im
Containerring am Boden (`ElevatorYardLayout`, rein geometrisch + Bodenprüfung auf dem Startgelände, 12 reservierte Plätze,
je Platz Platzierungsregeln und Fundament), die Kabine fährt die Ladung mit `LegProgress` (erste 25 % = Beladung).
`CargoStream` zeigt den Materialstrom Trichter → Container → Kabine aus beobachteten Zustandsänderungen. Im Koop folgen
Replikate allein dem synchronisierten Frachtzustand.

## Große Welt, Chunk-Speicher und Streaming (Stand 30.11.2026)

Planet r 150 m (historisch, heute Testwelt; das Spiel nutzt den Küstenplaneten r 340 m, nächster Abschnitt)
(`StarterEarth.asset`, Generator 6 in `EarthPlanetField`): Landekappe ohne Relief bis 30° um den Pol,
Hügel/Bergkämme, Pilzwald, Felsfelder, die Alien-Biome Kristallsteppe, Leuchtsumpf, Tentakeldschungel und Sporenfelder
(`SurfaceBiome`; Bodenfarbe über den Blaukanal der Vertexfarbe im `EarthTerrain`-Shader), Seeliste `Lakes`
(`LakeBasin`: Bergsee plus fünf große Seen, Land ringsum eingeebnet); Höhlennetz aus Kapseln (Galerien mit Kammern, Kristallkavernen) in einem
16-m-Bucket-Raster, damit eine Dichteabfrage nur nahe Höhlen prüft; Erze nach Tiefe in Akt-Reihenfolge, seit #257 je Lagerstätte
gewichtet nach Biom (über ihrem Mittelpunkt) und Schicht (`Planets/OreDistribution`; Biom wird nur für Kandidatenzellen nach
Hash- und Formtest abgefragt). Die Erzversion ist Teil der Weltkennung (`/erzN`, aktuell `/erz4`). Pflanzen und Meeresfunde würfeln
mit `OreDistribution.ScatterKey` (fest `/erz2`), damit neue Erze sie nie verschieben. Die Starthöhle bekommt ihre Adern nicht aus dem
Bake, sondern aus `Planets/StarterOre` (rein: Site `cave.first` und ihre Gänge; Eisen rechts, Kupfer links, Quarz in der Kammer, #563).
In der Startregion (volle Wirkung bis 110 m um den Startpunkt, Ende bei 150 m) würfelt der Generator zusätzliche Eisenlager und Eisennester
dicht unter der Oberfläche (`StarterOre.IronBonus`, #576); alle übrigen Vorkommen bleiben. Erzsuche: `PlanetDecoration` setzt leuchtende
Erzbrocken über Erz bis 8 m Tiefe, `Progression/OreGuide` baut daraus Tipp (Karte „Nächster Schritt“, nach dem Tutorial), Biom-, Schicht- und Brocken-Meldungen
(`EarthHud.WatchProspecting`, zweimal je Sekunde, allokationsfrei bis auf die Meldung selbst; jede einmal je Expedition, gemerkt im Logbuch).
`EarthVoxelGrid` klassifiziert jeden 16³-Chunk aus den Feldgrenzen (Luft/Fels/gemischt). Luft und unberührter Fels
haben keine Daten und antworten aus dem Feld; gemischte Chunks werden beim Start parallel gesampelt, angebaute Chunks
beim ersten Abbau. Je Chunk ein Abbau-Bitset; `ChunkDeltaCodec` schreibt daraus komprimierte Deltas (Spielstand v9,
Beitritts-Snapshot in `terrain`-Paketen zu ≤ 256 Chunks). Meshes: alle Oberflächenchunks beim Start, danach nur
geänderte unter dem Frame-Budget. Deko wird über 28-m-Sektoren ausgeblendet, je nach Einstellung „Pflanzen-Sichtweite“ ab 95, 160
oder 220 m Kameraabstand (`FloraRange.Props`, #463).

Entwicklermodus (`Core/DeveloperMode`, nur Editor, Development-Build oder `-ph-dev`): IMGUI-Panel (F12) und Flug
ohne Kollision (`RadialPlayer.Flying`, F6). Abkürzungen setzen `DeveloperMode.Tainted`; das landet als `developer`
im Spielstand (`developer`, seit v12) und schaltet für diesen Stand die Materialbilanz ab; nur solche Stände dürfen einen
überfüllten Rucksack tragen. Die Cheats sind öffentliche Methoden (`GiveMaterial`, `SetToolOwned`, `SetUpgradeLevel`,
`SetCredits`, `SetCampaignStage`, `UnlockVehicle`, `UnlockBuildings`, `ApplyPreset`); Panel und Tests nutzen dieselben,
nur Host/Solo. Spielstand v13 speichert zusätzlich die Blickrichtung des Bohrroboters. Bei `Replica` bauen oder buchen
`BeamNetwork`, `DrillRobotUnit` und `PumpStation` nichts.
`Progression/Balancing/CampaignModel` ist das Rechenmodell der Kampagnendauer (Docs/Balancing).

## Testwelt (Stand 21.12.2026, #281–#286)

Szene `PlanetHarvest_Testgelaende` mit `Core/TestGround`: setzt `VoxelPlanet.SettingsOverride` auf `ScriptableObjects/TestWorld.asset`
und lädt dann die echte Erd-Szene ohne Titel. `TestWorld/TestWorldDirector` (von `TestGround` getickt) schaltet über `DeveloperMode`
frei, gründet die geplanten Bauraster und baut je Frame eine Station; `Core/TestGroundPanel` ist das Fenster (F8).

- **Welt:** `TestWorldLayout` (rein) ist die eine Tabelle aus Plätzen, Rastern und Geländemaßen; `Planets/TestWorldGenerator` macht
  daraus eine `BakedWorld`, `Editor/TestWorldBakeTool` schreibt `World/Testwelt.bytes`. Nach jeder Änderung an der Tabelle neu
  backen, `TestWorldLayoutTests` vergleicht.
- **Stationen:** `TestStation` mit `OnBuild`, `OnClear`, `OnTick`, `Collect` und Szenarien, aufgeführt in `TestWorldCatalog`. `StationKit`
  (über `ScenarioKit`) baut, zählt und räumt über die Host-Aufrufe des Spiels. Teile werden über ihre Lage im Platz gefunden.
- **Messung:** `StationReport` (Soll/Ist, Ampel), `StationAudit` (Bilanz der Station), `TestWorldLedger` (Bilanz der Welt),
  `StationBudget` (Spielgrenzen aller Stationen zusammen), `TestWorldMeter` (Bildzeiten und Systemzeiten).
- **Koop:** Beim Gast baut der Director nichts, er misst nur; Mengen erscheinen dort ohne Sollwert. `GuestProbe` ist ein roher
  TCP-Gast im selben Prozess. Nach einem Zurücksetzen schickt `ExpeditionCrew.ResendWorld` den Vollzustand.
- **Speichern:** nur in `TestGround.SaveFolder`; nach dem Laden setzt `Director.Loaded` die Bilanzen neu auf.

## Küstenplanet: gebackene Grundwelt, Streaming, Städte (Stand 23.12.2026, Weltversion 4)

Seit dem Küstenplaneten ist die Grundwelt **eine feste, versionierte Datei für alle Spieler**:
`Assets/_Game/World/Kuestenplanet.bytes` (≈ 3,7 MB, Deflate), referenziert von `StarterEarth.asset` (`bakedWorld`) und damit im
Player-Build enthalten. Erzeugt wird sie nur durch den expliziten Editor-Befehl **Planet Harvest → Welt → Küstenplanet neu backen**
(`Editor/WorldBakeTool`, Batch: `-executeMethod PlanetHarvest.Editor.WorldBakeTool.BakeFromCommandLine`).

- `Planets/CoastWorldGenerator` (rein, nur Bake und Tests, `Version` = 4): Entwurf als vorzeichenbehaftete Abstände und Höhenprofile –
  Meer (⅓ der Oberfläche, Sichelbucht, Klippen, Strände, zwei Inseln, Hafenbecken), Bergsee zwischen Basaltwänden mit Buchten,
  Ausläufer und Schleusengraben, Sporensee mit Landzunge, Wasserscheide, Landeplateau, Terrassen der Städte („Pads“ im lokalen
  Kugelrahmen), Höhlen, Erzadern, Orte und Bauteilposen, Verschüttung der Bauwerke, Biome (Urwald als Normalfall, #399),
  Laufroute (Großkreis z = 0 mit Umweg um die Basis).
- `Planets/BakedWorld`: Würfelkugel-Höhenkarte (6 × 641² Stützstellen, äquiangular, gemeinsame Kantenwerte, bilinear), Biom- und
  Wasserkörperkarte (Becken, in das eine Richtung entwässert), Kapseln (Höhlen), orientierte Kisten (Sedimentpfropfen, Werkstatt),
  Adern, Orte (`spawn`, `harbour.quay`, `locks.third`, `workshop.portal`, `observatory.relief`, `pump` …), Bauteile, Route,
  gezählte feste Zellen. SHA-256 der Nutzdaten = **Basisversion** (`kueste-g1-…`), Teil des Weltschlüssels.
- `EarthPlanetField(BakedWorld)`: dieselbe API wie der prozedurale Generator (der für Tests und alte Einstellungen bleibt).
  Wasserkörper stehen in `Lakes` (0 = Bergsee/Pumpe, 1 = Sporensee, 2 = Meer) mit eigenem Pegel (`LevelOf`), `WaterBodyAt`
  liefert das Becken. Steile Flächen (> ≈ 48°) zeigen Fels statt Rasenkante.
- **Streaming** (`VoxelPlanet`, `EarthVoxelGrid`, `PlanetFarShell`): gemischte Chunks werden nur bei Bedarf gesampelt; ungesampelte
  Chunks antworten aus dem Feld mit denselben Werten (Sampling ist ein Cache). Meshes und Collider gibt es nur im Umkreis von
  104 m um Kamera, Spieler und registrierte Fokuspunkte (Partner-Avatar), aufgebaut nach Entfernung unter dem Frame-Budget,
  Vorab-Sampling im Hintergrund; jenseits von +24 m werden Meshes, jenseits von +48 m unveränderte Samples freigegeben.
  `EnsureLoadedAround` lädt synchron (Start, `EarthMining.Place` bei Teleport/Laden, Pumpe). Die Fernansicht ist eine
  Kachelhülle aus der Höhenkarte (≈ 3,3-m-Raster, 0,45 m tiefer, ohne Collider); Kacheln innerhalb des fertig geladenen
  Nahbereichs werden ausgeblendet, angeschnittene Kacheln pixelgenau ausgeschnitten (`VoxelPlanet.ReadySpheres` je Fokuspunkt,
  `PlanetFarCut.hlsl`, Schlüsselwort `_PH_FAR_SHELL`), damit ihre groben Schrägen nicht vor echten Grubenwänden stehen.
  Abbau fern aller Spieler erscheint auch in der Fernansicht: `PlanetFarShell.Touch` hört auf `CellMined`/`CellRestored` und senkt
  die betroffenen Kacheln nach (3 je Bild, `FarShellPlayTests.Far01`); Tunnel sieht man dort nicht.
- Deko (Steine, Kristalle, Pflanzen in Höhlen und Seen) sucht ihren Boden über `VoxelPlanet.TryGround`/`TryVoxelRay` (Voxeldaten statt Collider); Deko wird je Sektor
  erst beim ersten Sichtkontakt instanziert (Dichte auf r ≈ 180 m gedeckelt). Alles, was an der Oberfläche wächst, kommt aus
  `Planets/Flora` (Abschnitt „Wildnis“). Entfallene Stücke (#432) bleiben in den Listen als `Retired` mit 0 Versuchen stehen: Jeder
  Eintrag zählt den Startwert weiter, ohne ihn rückte alles dahinter. `Entry.Solid` > 0 gibt großen Felsen, Kristallen und Stielen eine
  aufrechte Kapsel „Körper“ auf Ignore Raycast (#433), außer am alten Pfad und an benannten Orten (`OnPath`).
- **Städte und Einzelruinen** (`Planets/CoastSettlements`, Modelle über `Art/CoastModelSet` ← `Editor/CoastModelImport` aus
  `Art/Models/Coast`, Kit `Tools/Blender/staedte`): 92 Bauwerke an ihren gebackenen Posen (lokal oben = radial) auf der Ebene
  `PhysicsLayers.Structure`, `COL_*`-Hilfskörper als Kollider. Unter 330 m Abstand entstehen sie zu zweit je Bild, eine Stadt als
  Gruppe, jede Einzelruine für sich. Bodenkontakt, Verschüttung und Freilegen: nächster Abschnitt. Das Sternwarten-Relief wird zur Laufzeit aus der Höhenkarte erzeugt (alte Uferlinie
  = Sporensee + 1,4 m, gleiche Ausrichtung wie die Sichtöffnung), die Werkstatt hat eine Lampe.
- Wasser: `WaterSurfaces` baut die Flächen aus der Wasserkarte; `TryWaterDepth` fragt das Becken der Richtung und dessen Pegel
  ab. Nur der Bergsee (Index 0) hat einen Pumpvorrat; `PumpStation.Basin` ist das Becken vor dem Einlass, das Meer bleibt fest.
- Spielstände: Der Weltschlüssel `earth-starter/base/<Basisversion>` bindet sie an die Grundwelt.
  Stände einer anderen Basis, auch der Küstenwelt vor Weltversion 4, werden mit `save.otherBase` abgelehnt, die Datei bleibt.
  Positionsplausibilität 2 km
  (`MinerSnapshot.MaxPoseDistance`; vorher 200 m, hätte auf r 340 m Speichern, Koop-Posen und Fahrzeuge abgelehnt).

## Bauwerke und Grabungsstätten (Stand 23.12.2026, Spielstand v32)

Entscheidungen #386–#395.

- **Maße (`Planets/StructureSpecs`):** eine Zeile je Modell (halbe Grundfläche, Höhe, Fundament, Verschüttung, Stätte ja/nein,
  Bewegung, Innenräume). Die Tabelle zwischen den Marken `// <specs>` schreibt das Menü „Küstenmodelle: Maße aus Manifesten
  übernehmen“ aus `Tools/Blender/staedte/manifest/*.json`. Danach muss die Welt neu gebacken werden.
- **Bodenkontakt (`Planets/StructureSiting`, rein):** `Place` tastet die Grundfläche im 1-m-Raster ab und legt die Bodenlinie auf
  den tiefsten Punkt; das Fundament reicht 3 m darunter. Der Bake ebnet nur ein, was Fundament und Verschüttung nicht verdecken, und
  häuft dann die Hügel in die Höhenkarte (`Bury`, `FillRooms`). Handhöhen gibt es nicht mehr.
- **Regel (`Progression/ExcavationSites`, rein):** Kennung = Index in `BakedWorld.Structures`. Die Grabung sind die ursprünglich
  festen Zellen der Hülle, die nicht ganz im Mauerwerk liegen; frei ab 92 % (`ClearedShare`). Gezählt wird über die Zellereignisse,
  also bei jedem Abbauweg; die Zellliste entsteht erst in der Nähe und portionsweise (`Step`). `Restore` und `Capture` kennen nur
  fertige Stätten, `Check` prüft geladene Stände.
- **Ablauf (`Mining/EarthMiningSites`):** `FinishSite` läuft nur bei Host und Solo, zahlt einmal über `ExcavationRewards` (Credits, bei
  einer ganzen Stadt dazu Dynamit, nie Material) und meldet die Stätte mit `Crew.AnnounceSite`. Beim Gast übernimmt
  `SiteFinishedByHost`.
- **Bild:** `SiteReveal` (`RevealTimeline`, 6 s: Staub, drei Linien, bewegliches Teil `<Modell>_Reveal`), gesteuert von `SiteStage`
  (zwei Plätze). Laden, Beitritt und Streaming setzen den Endzustand sofort.
- **Zielen:** `PhysicsLayers.InteractionMask` lässt die Ebene `Structure` aus. Werkzeuge, E und die Gastprüfung des Hosts gehen durch
  Mauern hindurch; Körper, Geschosse und Platzierung nicht.
- **Anzeige:** Blickkarte bis 24 m (`EarthHud.ShowSite`), Symbole auf der Weltkarte (`MapMarkerKind.Site`), Texte in
  `UI/LocalizationSites`.

## Wildnis: instanzierte Pflanzen und Roden (Stand 24.12.2026, Spielstand v32)

Entscheidungen #396–#403, feste Körper #433, #436, eigenes Ende je Pflanze #434, eigene Meshes je Stufe #438, Sichtweite aus der
Einstellung und Stufenwechsel #463, Vorladen #467, Kronen #468.

- **Feld (`Planets/Flora/FloraField`, rein):** Würfelkugel mit Sektoren von rund 28 m, je Sektor 521 feste Plätze (`PlantId` = Sektor +
  Index). Art, Variante, Drehung und Größe folgen aus Weltschlüssel, Biom, Hang und Wasser, Host und Gast rechnen dasselbe. Lichtungen um
  Landepol und Plattform; Dornenbänder entlang einer Rauschlinie. `FloraSpecies` ist Teil des Spielstandformats: nur hinten ergänzen.
- **Zustand (`FloraState`):** nur gefällte Pflanzen, ein Bitset je berührtem Sektor. Fehlt die tragende Zelle, ist die Pflanze weg, ohne
  dass es gespeichert wird.
- **Szene (`FloraWorld`, `FloraRenderer`, `FloraFalls`):** kein GameObject je Pflanze. `Graphics.RenderMeshInstanced` in drei Stufen
  (Bäume bis 45 / 95 m und Sichtgrenze, Unterholz bis 18 / 40 m und Sichtgrenze), Sektoren strömen mit einem Budget je Bild nach. Dahinter
  färbt `EarthTerrain.shader` den Boden als Kronendach (`Canopy`). `TryFindPlant` rechnet, ohne Physik.
- **Vorladen und Behalten (`FloraPreload`, #467):** Einstellung „Pflanzen vorladen“. *Aus*: Ein Sektor fällt 8 s nach dem Verlassen des
  Zeichenbereichs aus dem Speicher. *Umgebung* (Vorgabe): alles bis zur doppelten Baum-Sichtweite bleibt, außerhalb davon 5 min. *Ganzer
  Planet*: nichts fällt heraus. `FloraRenderer.Scan` teilt die Sektoren in gezeichnet (`near`), fällig (`pending`) und voraus (`ahead`);
  voraus wird im Leerlauf je Bild einer erzeugt, der nächste zuerst (`LoadNearest`). Vor der Sichtgrenze wächst der Vorlauf mit der
  Geschwindigkeit des Auges (3 s Weg, höchstens 120 m). `FloraWorld.Tidy` räumt nach `LastUsed` (Zeichenbereich, Abfragen) und
  `LastKept` (behaltener Bereich). Ein nur behaltener Sektor hält seine Pflanzenliste in passender Länge; die Instanzmatrizen nimmt
  er aus einem Vorrat, sobald er in den Zeichenbereich kommt (`FloraSector.Prepare`), und gibt sie danach zurück (`Release`). So
  alloziert weder Stehen noch Drehen etwas; neue Felder entstehen nur, während Sektoren geladen werden. Ein Sektor im Speicher ohne
  Matrizen kommt wie ein fehlender an (`pending`, nächster zuerst, unter dem Budget, samt `Build`), damit ein Sprung in ein vorgeladenes
  Gebiet nicht ein paar hundert Sektoren in einem Bild füllt (#469).
- **Detailstufen (`FloraSight.Lod`, `LodSize`, `LodReach`):** Jede der sechs Varianten hat in allen drei Stufen ihr eigenes Mesh
  (`FloraCatalog.Entry.Near`, `Middle`, `Far`); keine Stufe teilt Formen, sonst wird beim Wechsel aus der Pflanze eine andere.
  - Alle sichtbaren Stufen wechseln sofort (Bänder 0, #463), Bäume bei 45 und 95 m, Unterholz bei 18 und 40 m. Die Übergabe nach
    Größe (#439) ließ Unterholz direkt vor dem Spieler aus dem Boden wachsen und ist abgelöst; damit der Wechsel nicht auffällt, hat die
    mittlere Stufe den Umriss der nahen (#468). Ein Wechsel ohne Band entsteht beim Sortieren der Stapel, nicht im Shader (`_Lod` trägt
    dafür keinen Weg): Bewegt sich die Kamera danach noch (`ViewShake`), bleibt die Pflanze in der einsortierten Stufe sichtbar.
  - Baumschatten: bis 16 m aus dem mittleren Mesh, dahinter aus dem fernen, Wechsel sofort. Von 36 bis 42 m schrumpfen sie in den Stammfuß.
  - Der Shader rechnet die Größe je Instanz aus `_Lod` (x/y Beginn und Ende des Wachsens, z/w des Schrumpfens in m, alles 0 = immer ganz)
    und multipliziert sie in den Wachstumsfaktor von `_Fade`, also in allen Pässen. `FloraSight.LodSize` und `FloraLodSize`
    (`Flora.hlsl`) müssen gleich bleiben, samt `LodLeast`/`LodMost`; mit Bändern von 0 liefern beide immer 1.
  - `FloraRenderer` hält einen Property-Block je Stufe. Eine Pflanze in einem Band (heute hat keine Stufe eines) läge in den Stapeln beider Stufen, der Bereich ist um
    `FloraHold.EyeSlack` und einen Zentimeter weiter als im Shader (`LodReach`; ohne Band stoßen die Stufen genau an der Grenze aneinander). `DrawnPlants` und `DrawnShadows` zählen sie einmal,
    `BlendedPlants` und `BlendedShadows` die zweite Kopie.
- **Sichtgrenzen (`FloraRange`, `FloraSight`, rein):** aus der Einstellung „Pflanzen-Sichtweite“ (`FloraQuality.Reach`, #463), nicht
  mehr aus der Augenhöhe: Niedrig 160 / 70 / 95 m, Mittel 220 / 100 / 160 m, Hoch 300 / 130 / 220 m für Bäume / Unterholz / Deko. Das
  Band, über das eine Pflanze an ihrem Ende wächst, ist ein Zehntel der Grenze. `FloraLimit` trennt die einsortierte (`Sorted`) von der
  gezeigten Grenze (`Shown`), die nur beim Wechsel der Einstellung
  gleitet und nie die größere ist. Jede Pflanze endet für sich zwischen 60 % und 100 % der Grenze; `FloraSight.Keep` und `FloraKeep`
  (`Flora.hlsl`) müssen gleich bleiben, weil der Renderer weglässt, was der Shader schon auf null geschrumpft hat. `_Fade` je Gruppe:
  x/y Beginn und Ende des Wachsens der letzten Pflanzen (m), z wie viel näher die ersten enden (Anteil). Global `_PH_FloraFar`: x Grenze
  der Bäume, y des Unterholzes, z Beginn des Ausdünnens der Bäume; dort setzt auch `Canopy` ein. 0 = kein Wald, feste Werte.
- **Feste Körper:** Vorrat von höchstens 640 Kapseln um Spieler und gemeldete Körper, getrennt von den schlankeren Zielkapseln
  (`FloraShape.Solid` gegen `Capsule`). Bäume, Dornen und liegende Stämme im Umkreis von 12 m; großes Unterholz im Umkreis von 8 m und nur
  für Spieler zu Fuß. `PlantInfo.Solid` ist abgeleitet und ändert nie, was wächst. Eine neue Kapsel, in der jemand steht, wartet
  (`WaitingCapsules`).
- **Verschwinden:** `FloraWorld.Swallow` (nur Host/Solo) nimmt die Pflanzen in der Bisskugel des Leviathan ohne Ertrag weg und lässt einen
  Teil sichtbar fallen oder zerstieben. `FloraSector.Refresh` meldet Pflanzen, deren Boden gerade abgebaut wurde, `ShowLost` lässt sie
  zerstieben (höchstens sechs je Bild, bis 190 m, `ShowMachineFalls`); nach Laden oder Beitritt bleibt es still (`Quiet`).
- **Form:** `Art/Shaders/Flora.hlsl` (`FloraShape`) verformt jede Instanz nach ihrem Standort, in allen Pässen gleich; der Fuß bleibt
  stehen. Keine Kontur- und keine Tuschemaske. Meshes und Eigenschaften je Art liegen in `ScriptableObjects/FloraCatalog.asset`
  (`Editor/FloraImport` aus dem Kit `Tools/Blender/pflanzen`).
- **Roden (`Mining/PlantCutting`, rein; `Mining/EarthMiningFlora`):** Werkzeug halten, Dauer = Zähigkeit durch Tempo des Werkzeugs.
  `HarvestPlant` bucht Biomasse, soweit der Rucksack Platz hat (`PlantBiomass`), der Rest verfällt.
- **Räumen ohne Ertrag (`ClearPlants`, Host/Solo):** Gebäude, Konstruktionsteile, Masten, Roboter und gefahrene Fahrzeuge
  (`VehicleBay.CrushPlants`: Schwebefahrzeuge nur Unterholz, schwere Maschinen auch Bäume).
- **Messung:** `-ph-benchmark-forest` schreibt `benchmark-forest.txt`.

## Space Elevator v4: Plattform, Ports, Absenken

> Abgelöst durch die Orbitalkanone (ENTSCHEIDUNGEN #362 ff.); weiter gelten Plattform, Plätze, Ports mit Materialbindung, Rampen und Absenken (die Teleskopbeine sind seit #532 durch den Schaft ersetzt) (`Hold` hält jetzt Laderarm und Schuss an), nicht mehr die alten Container und die Kabinenfahrten. Das Versandterminal heißt jetzt Ladestand.

Modell `BlenderExports/SpaceElevator/Scripts/se_build_v4.py`, Import Maßstab 1. `SpaceElevatorRig` liest Plätze
(`SE_Slot_XX`), Ports (`SE_Port_XX` mit Ring/Licht/Schild), Teleskopbeine (`SE_Leg_XX`) und beide Rampen aus dem
Modell. `EarthElevator` stellt die Container auf die Deck-Plätze (Reihenfolge = Programm), der Trichterplatz trägt den
Annahme-Trichter. `BeamNetwork` verwaltet mehrere `BeamLine`s; eine Kette verbindet sich mit dem Port in 10 m
Reichweite ihres letzten Masts, ihr Trichter nimmt dann nur dessen Material, `PortSink` lädt nur dieses Material in den
Container. `PlatformLowering` (rein) entscheidet Freigabe und Zieltiefe, `EarthElevator.UpdatePlatform` führt
Warnung, Ankerfreigabe (`EarthFreight.DeliverDirect`) und Absenken aus; Kabinenfahrten warten (`EarthFreight.Hold`).
Seit #255 nur auf Knopfdruck (`EarthElevator.RequestLower`, Versandterminal, Gast-Absicht `platform_lower`) und nur, wenn
Deck, Balkon und die Rampenspuren (`PlatformLowering.InStairs`) eine Stufe tief frei sind (`LowerStatus`, `MustBeClear`);
eine Rampe vor der Wand ihres Grabens fährt ein (`BridgeFit.DeadEnd`).
Spielstand v10 (Kettenliste mit Ports), v11 (`platformDrop`). Koop: Host entscheidet, Gast folgt dem Zustand.

## Space Elevator v5: Neumodell und Deck-Teleporter

> Abgelöst durch die Orbitalkanone (ENTSCHEIDUNGEN #362 ff.); weiter gelten Deck-Teleporter, Balkon, Schnittstellenmaße, Teilenamen und Export-Slots, nicht mehr das Turmmodell mit Kabine und Halteseil (neues Kit `Tools/Blender/kanone`).

Modell `Tools/Blender/elevator/` (`se5_kit`, `se5_layout`, `se5_tower`, `se5_deck`, `se5_teleporter`, `se5_build`,
`se5_render`, `se5_compare`), Ausgabe `BlenderExports/SpaceElevator/v5`, kopiert über `SpaceElevator_v4*.fbx` (Assetname,
GUIDs, Prefab bleiben). Alle Schnittstellenmaße kommen aus `se5_layout` (= v4, gemessen mit `measure_v4.py`); Namen,
Pivots, `ph_*`-Eigenschaften und `COL_*` wie v4, dazu `SE_Teleporter(_Balcony/_Ring/_Lamp)`, `COL_Teleporter_*` und
Portal-Laibungen `COL_Tower_Base_3..5`. `SpaceElevatorRig.Teleporter` ist Standfläche, Interaktionszentrum und Rückkehrpunkt;
`BalconyCentre/Radius/Bottom` stammen aus `COL_Teleporter_Deck`. `EarthMining` hängt das `TeleportPad` an den Marker
(`PadOnDeck`), der alte Bodenplatz wird `ParkingAnchor` für `VehicleBay`. `EarthElevator` zählt den Balkon zu
`Occupies`, `OnDeck` und zur Absenkprüfung. Export-Slots `SE_Finish/SE_Glow/SE_Field/SE_PortTint`; `SE_Field` →
`FieldVeil.mat` (`ModelLibrary.Spawn` behält Veil-Materialien, `IsVeil`). Lack ohne Abplatzer (Klasse 2, #139). Entscheidungen #133–#139.

## Versand und Freischaltung (Progression)

> Abgelöst durch die Orbitalkanone (ENTSCHEIDUNGEN #362 ff.); weiter gelten `Unload`, `Load`, der Marker `ElevatorIntake` und `MaterialUnlocks` als einziger Freischaltungszustand, nicht mehr `Ship`/`ShipContract`, `SetAutoShip`, die Container je Material und die Absichten `ship`/`autoship`.

`EarthFreight` (rein, ohne Unity-Objekte): `Unload(pack)` sortiert einen Rucksack in die Container (Annahme-Trichter,
Marker `ElevatorIntake`), `Load` lädt ein Material (E am Container, Traktorstrahl), `Ship`/`ShipContract` stellen Fahrten in
die Warteschlange (Terminal, Marker `ShippingTerminal` am Turmfuß), `SetAutoShip` je Container; bei Abfahrt wandert die
Containerladung in `CabinLoad`. `MaterialUnlocks` ist der einzige Freischaltungszustand (Bitmaske; Stufe = erster Auftrag,
der ein Material verlangt, oder Entdeckung im Rucksack) für Container, Erzliste, Inventar, Versandmenü und Sortierung.
Koop: Gast sendet `unload`, `load`, `ship` (Material oder −1 = Auftrag), `autoship`; der Host prüft Nähe (Trichter bzw.
Plattform) und Freischaltung mit denselben Funktionen und synchronisiert den Frachtzustand. Spielstand Version 8.

## Schwimmen, Fähigkeiten, Minispiele

`EarthLandscape.TryWaterDepth` ist die einzige Wasserabfrage (Becken + Pegel, Bergsee mit Pumpstand);
`RadialPlayer.Water` nutzt sie für den Schwimmzustand. `Progression/SkillTree` (rein): `SkillCatalog` (Index ist Save-
und Netzformat, nur anhängen) und `SkillSet` je Spieler in `ToolUpgrades.Skills`; Effekte wirken über `ToolUpgrades`
(Kapazität, Tempo, Radius), `RadialPlayer` (Bewegung) und `EarthMining` (Reichweite, Aktionen). Spielstand v14,
Koop-Absicht `skill`. `Station/Minigames` (rein) mit `UI/MinigameView`; ohne Spielstand und Netz.

**Stand Plan 3.2 (Spielstand v17):** Der Charakterbildschirm (`UI/SkillMenu`, Reiter Bewegung / Tragen & Liefern /
Sensorik) verkauft gestufte Fähigkeiten mit Auftragsschwelle.
- **Rucksack-Uplink** (`carry.remote`, ersetzt Fernentladen; Taste U und die Absicht `skill_unload` sind entfernt):
  `Progression/PackUplink` (rein, Rate je Stufe, Takt über `UplinkClock`) und `Player/PackUplinkDriver` (ein Treiber je
  Rucksack). `EarthMining` tickt auf Host/Solo jeden Frame den eigenen und den Gast-Rucksack
  (`ExpeditionCrew.PartnerPackOnPlanet`, Stufe aus den Gast-Fähigkeiten); bewegt wird ausschließlich über
  `EarthFreight.Load`, die Materialbilanz bleibt erhalten. Läuft auch im Fahrzeug und mit offenem Menü, ruht auf der
  Station und in der Pause (dt 0). Reset bei Laden, Teleport, Beitritt und Trennen. Stufenmaterial geht
  zuerst, alles andere wird verkauft; Rückstau und automatischen Restversand gibt es nicht mehr (#372). Der Gast berechnet seine HUD-Anzeige
  lesend aus dem replizierten Rucksack (`PackUplink.Status`), ohne neues Paketfeld.
- **Seitenschub / Schubdüsen** (`Player/MovementBoost`, `RadialPlayer.DashLevel/ThrustLevel`): Q bzw. Leertaste in der
  Luft; `RadialPlayer.BoostsLocked` sperrt beides im Baumodus, in Menüs, auf Fahrzeugen und am Grav-Lift. Rein lokal.
- **Klettern an Fels** (`Player/WallClimb` rein, `RadialPlayer.Climbing`, #570): Laufen gegen eine Felswand und Sprung halten, ohne
  Fähigkeit, Treibstoff oder Grenze. Nur an Kollidern des `VoxelPlanet`; Schubdüsen mit Treibstoff gehen vor. Rein lokal, das Gelände und
  die Materialbilanz bleiben unberührt. Der Hinweis (`GuideContext.ClimbOut`) erscheint bei vollem Rucksack oder Blick nach oben vor hoher Wand.
  Mitspieler sehen die Clips `Climb` und `ClimbHang` (#571): Die Pose trägt nur die Anzeigebits `ActClimbing` und `ActHanging`, den Fels
  sucht jeder Client im eigenen Gelände (`Characters/RockHold`), dreht die Figur dorthin und rückt sie an Wand oder Decke.
- **Erzpeilung** (`Progression/OreBearing`, X): Richtung, Entfernung und radiale Tiefe (nie Welt-Y) zum nächsten Erz,
  Stufe 2 bevorzugt Auftragsmaterial (`ContractPreference`), eine wiederverwendete Weltmarkierung für 8 s. Das alte
  Erzsonar nutzt dieselbe Suche. Jede Maschine liest ihr repliziertes Gelände, keine Absicht nötig.
- **Erzfach** (`carry.ore`): Zusatzplatz nur für Erze.

## Hotbar (Player)

`Player/Hotbar` (rein) belegt zehn **feste** Plätze (Tasten 1–9, 0; ENTSCHEIDUNGEN.md #174): Werkzeuge von links auf
1–6, Platz 7 ist ab Spielbeginn der Bauplan, Verbrauchsgüter und Restscanner nehmen freie Plätze ab 8, leere Plätze
bleiben leere Kacheln. `Player/HotbarPins` (rein) hält die persönlichen Verknüpfungen auf Bauplan-Einträge
(Gebäude, Geräte, Konstruktionsteile); sie haben Vorrang vor Verbrauchsgütern, nie vor Werkzeugen oder Platz 7, und
stehen je Spieler im Spielstand (`MinerSnapshot.hotbarPins`). Mausrad und LB/RB gehen durch alle gekauften Werkzeuge, auch durch die
ohne Kachel (`Hotbar.Step`, #561). `FieldEquipment` hält Auswahl und Handmodelle,
`EarthMining.UseHotbar` führt aus (ausrüsten, scannen, Bauplan öffnen, Vorschau einer Verknüpfung über `BuildPlanner`).

**Werkzeugbewegung in der Hand (ENTSCHEIDUNGEN.md #127–#130).** Die Handmodelle kommen aus
`Tools/Blender/werkzeuge/tNN_*.py` (Kit `werkzeug_kit.py`, Aufruf über `build_tool.py`, Manifest je Werkzeug in
`manifest/`). `gen_tool_rigs.py` erzeugt daraus `Player/ToolRigs.cs` (Kanäle, Hüllkurven, Handpose je `GameModel`).
`ToolRig` ist reine Logik: Kanäle Spin/Swing/Slide/Scale/Glow, Quellen drive (Anlauf/Halten/Auslauf), shot
(Einzelschlag), charge (echte Abklingzeit, läuft auch weggesteckt) und mark (Scanner-Fund). `ToolRigBinding` setzt
die Teile eines Modells jedes Frame von ihrer Ruhepose aus (Glow per `MaterialPropertyBlock` `_Glow`). Auslöser sind
nur `FieldEquipment.Strike(readyIn)` (erfolgreicher Einsatz) und `ShowScanner(scanned, found)`; Wechsel setzt auf Ruhe
zurück. Dazu kommen gehaltene Zustände: `Prepare()` jedes Bild, solange der Greifer lädt oder ein Tunnel geplant ist
(`ToolRig.Aim`, Quelle mark), und `ToolOut`, solange der Nanitenschwarm oder die geworfene Singularität unterwegs ist
(`ToolRig.Busy`, hält drive). Die Peitsche hält ihre Trefferpose für die Dauer des Schnitts (`Sustain`), charge folgt der
echten Abklingzeit der gekauften Stufe und fällt beim Einsatz weich. Gabel und Peitsche lockern sich über `mark`, solange
Gestein in Reichweite ist (`ReachHold`, 0,25 s Nachlauf); `Spend(readyIn)` zeigt nur das Laden, wenn die Zeit ohne
Schnitt läuft. Mitspieler sehen dasselbe über `ActAiming` und
`ActToolOut` in der Pose (`CharacterRig.SetToolState`); `ActToolOut` setzt nur der Host. Alles reine Anzeige. Editor: `ToolModelImport` (Menü „Planet Harvest/Modelle/Werkzeuge aus Manifest übernehmen“) übernimmt
Clips, Prefab und Animator, `ToolReviewRender` rendert die drei Referenzansichten. Kit-FBX werden im Blender-Raum
exportiert, Unity backt die Achsumrechnung (`bakeAxisConversion`).

## UI

Zwei Gestaltungen, zwei Baukästen (#594, #595): Das **HUD** und alles, was man im Spiel sieht (Hotbar, Meldungen, Schilder in
der Welt, Marken, Emote-Rad), ist „Feldgerät“ aus `UiKit`; **Menüs und Gerätefenster** sind „Gehäuse“ aus `Casing*`. `UiKit`,
`UiGauges`, `UiShape` und `UiMotion` sind eingefroren. Bei `IconKit` bleiben die Farbrollen und der HUD-Aufbau fest (#643). `UiKitFrozenTests` hält Farbrollen, Maße und Platten fest,
`HudFrozenPlayTests` vergleicht den ganzen HUD-Baum mit `Docs/QA/HUD-Abdruck.txt`. Wer das HUD absichtlich ändert, schreibt den
Abdruck neu (Datei löschen, Test einmal laufen lassen) und nennt das in `ENTSCHEIDUNGEN.md`.

**Gehäuse (#594–#601), Menüs und Gerätefenster.** Rot lackierte Platte mit Gummipuffern, dunkles Glas für die Funktionsgrafik,
Gummitasten, höchstens eine gelbe Haupttaste je Fenster. Lack, Glas, Tasten und Puffer bleiben prozedural (`CasingArt`).
Ruhende Gerätebauteile dürfen auf dem Glas als eigene Bildschichten liegen (#643, #650). Das Menü
**Planet Harvest → UI → Grafiken übernehmen** verarbeitet die Originale aus `Docs/Art/Quellen/UI/Geraete.tsv` mit
`CasingArt.Scale` und indexiert die PNGs aus `Assets/_Game/Art/UI/<Fenster>`. Die Szene erreicht die
`DeviceArtLibrary` über `IconLibrary.Devices`. Beim Aufbau lädt das Gesicht die Teile mit `DeviceArtLibrary.Get`.
Fehlt ein benötigtes Teil, bleibt die bisherige Codegrafik bedienbar. Texte, Füllstände, Lampen, Fokus und Bewegung
kommen zur Laufzeit hinzu. Beim Sortierer öffnet jede Buchse über `DiagramDropdown` ihre Liste direkt auf dem Glas.

| Datei | Inhalt |
| --- | --- |
| `UI/CasingKit` | Farbrollen (`Lacquer`, `Rubber`, `Glass`, `GlassTile`, `Slot`, `Cream`, `Dim`, `Readout`, `Primary`, `Needle`, `Lamp*`), Maße (`Pad` 16, `Gap` 8, `Row` 44, `KeyHeight` 46), `Plate` (Lack, Abnutzung, Abplatzer, Puffer; je Fenster aus dem Namen gewürfelt), `Pane` (Glas), `Tile`, `Sunk`, `Seam`, `Lamp`, `Text` (echte Schnitte Fredoka Medium/SemiBold, #601) |
| `UI/CasingArt` | Malt die Flächen beim ersten Menü aus Abstandsfeldern und Rauschen, 2 Texturpixel je Layoutpixel |
| `UI/CasingFrame` | `Window(screen, name, size, place, close, status, head)` → `CasingWindow` (Kopf mit Titel, Lampe + Zustand, „⋯“ und „✕“; Rumpf; `Resize`; Seiten über `AddPage`/`Show`); `CasingPick` (Auswahlseite mit Häkchen, Zähler, Zurücksetzen, Übernehmen) |
| `UI/CasingControls` | `Key` (`KeyLook.Plain`/`Primary`, Symbol, Tastenkappe, `SetUsable`), `Dropdown` (bis 9 Einträge, `SetCaption`), `Switch`, `Stepper`, `Slider`, `Toggle`, `Check`, `Field`, `Scroll` + `ListRow` (sichtbare Laufleiste, folgt der Auswahl), `CasingMenu` (hinter „⋯“), `CasingBack` |
| `UI/CasingGauges`, `UI/CasingShape` | `Dial` (Zeiger), `Readout` (Digitalwert), `Stat` (Kennwert-Kachel), `Bar`, `Scale`, `Path` (Rohr oder Strichlinie, `CasingFlow` lässt sie laufen), `Node`, `Pips`; Netze nur bei Wertänderung, Zeiger und Füllstände gleiten über `CasingGlide` (ohne Überschwingen, „Bewegung reduzieren“ schnappt) |
| `UI/LocalizationCasing*` | Neue Texte, je Bereich eine Tabelle |
| `Editor/DeviceGraphics`, `UI/DeviceArtLibrary` | Import und Zugriff auf gemalte Einzelteile über Pfade ohne Endung. Keine zweite Szene, keine Laufzeit-Dateizugriffe. |
| `Editor/CasingSheet` | **Planet Harvest → UI → Kontrollblatt schreiben** → `Logs/ui-casing-N.png` |

Regeln: Auf Lack steht nur `Cream`, Signalfarben nur auf Glas, Kachel, Mulde oder Gummi (#599, `CasingKitTests`). Auswahl nie durch
Durchklicken: kurze Listen als `Dropdown`, lange oder Mehrfachauswahl als Seite (`CasingPick`, ein Gast sendet einmal beim
Übernehmen, #598). **Esc und B** schließen zuerst eine offene Liste, dann die Seite, dann das Fenster: Wer etwas über ein Fenster
legt, meldet es bei `CasingBack` an; `EarthMining` fragt `CasingBack.Handle()` vor `CloseMenu()`. Tastatur und Gamepad gehen
zeilenweise durch ein Fenster (#602): `CasingNav` (rein) nennt zu einem Bedienteil den Nachbarn je Richtung, `CasingNavigator`
(auf jeder Fensterkarte) setzt ihn je Bild für das gewählte Bedienteil; Bedienteile mit eigenen Wegen (Listen, Auswahlzeilen)
bleiben unberührt, und eine geschlossene Unterseite gibt den Fokus an das Bedienteil zurück, das sie geöffnet hat. Texte in Fenstern, die verborgen
gebaut werden, messen sich erst, wenn sie sichtbar sind (`CasingKey.Refit`, `CasingDropdown.Refresh`).

**Feldgerät (#328–#347), HUD.** Baukasten: `UiKit` (Palette, Platte mit abgeschrägten Ecken über `Round`, Raster,
`Label`, `Box`), `ScreenKit` (nur noch Pips, römische Stufenzahlen und die Wanne der Weltkarte; seine Menühelfer sind mit
dem Wechsel auf „Gehäuse“ entfernt), `UiShape` + `UiGauges` (Ring, Segment-, Stapelbalken, Säule mit Marken,
Flussstriche, Verlaufslinie, Lampe, Tastenkappe; Mesh nur bei Wertänderung), `UiMotion` (Einblenden, `Glide`, `Pulse`,
`CountUp`; `UiMotion.Reduced` aus der Einstellung „Bewegung reduzieren“). `UI/UiLayout`: Textrollen (Wrap, Auto-Size-
Grenzen), `AutoBox` (Box wächst mit dem Text), `FitToScreen`, `HudScaler` (HUD mindestens 1080×600 Layoutpixel),
`SafeArea`, Kontrast-Hilfen. Absolute Anker, keine Layoutgruppen (#29). Alle sichtbaren Texte kommen aus `Localization`
(Schlüssel; die Texte des Neuaufbaus stehen in `LocalizationField`) bzw. `Localization.Data` (Datentexte).

**HUD** (`EarthHud` setzt zusammen und füllt alle 0,08 s; Teile in `HudParts`): `ContractStrip` (Auftrag), Tippplatte
„Nächster Schritt“, Kompass, `StatusChips`, `HotbarView` (kleine Felder), `PackBar` (Rucksack gestapelt nach Material),
`AimCard` (Blickkarte am Visier), `LookLine` (Blickzeile unten links), `ActionList` (Tastenliste), `OreList` (Fundzeile),
Fahrzeugkarte, `Toaster`. `HudCoveragePlayTests` hält die Fläche bei höchstens 9 % in Ruhe. Gestein zeigt die Blickkarte nur
beim ersten Hinsehen je Material (`FirstLook`, 4 s; bekannt = schon gezeigt, im Rucksack oder schon geliefert), danach die
Blickzeile (#348). Die Statuschips zeigen Planetenanteil, Credits, Kanone, Roboter, Crew und Bildrate; Störungen und
Rucksack-Uplink stehen dort nicht mehr (#349). Unter 0,01 % steht der Abbau in m³. Der `Toaster` reiht über `ToastQueue`; die Tafel der
Freischaltungen (`UnlockShow`) und das Schussbanner sind eigene Canvas und zählen nicht zum HUD.

**Was man jetzt tun kann:** `ActionGuide` (rein) baut aus einem `GuideContext` die Liste `GuideAction`; `Resolve` holt die
Tasten aus `InputHints` (Aktionen des Input Systems, für direkt gelesene Tasten `InputHints.Raw(GuideKey)`), `Parse`
zerlegt die Tastenzeilen der Modi. `EarthHud.RefreshGuide` baut nur neu, wenn sich die Signatur der Lage ändert.

**Gerätefenster (#350–#352, #596, #597, #650, #655–#657)** liegen rechts auf `CasingFrame`. `DevicePart.Size` nennt die Fläche
des Gesichts. `BuildingScreen.WindowSize` ergänzt Kopf, Meldungszeile und bei Bedarf die Aktionszeile. Die Obergrenze ist
640 × 660. Der Kopf zeigt Bild und Name, Zustand mit Lampe und die Stufen mit „Aufwerten“. Versetzen, Anleitung und
Abbauen liegen hinter „⋯“ (`CasingMenu`). Die Anleitung (`HelpPanel`) liegt über dem Gesicht.
`BuildingSheet.Part` bestimmt für jedes Gebäude genau ein Gesicht vom Typ `DevicePart`. Knoten, Trichter, Masten und
Roboter verwenden `JunctionPart`, `FunnelFace`, `RoutePart` und `DepotScreen`. `PlainFace` ist der Rückfall.
Ein Gesicht mit `Glazed => false` bringt sein Glas mit. Es setzt die Grafik aus gemalten Teilen und Anzeigen zusammen.
`UiFaces` liefert Behälter und Wasser, `FlowFace` Rohre und Stationen und `FaceParts` die Anzeigen für Roboter.
Seiten und Auswahl öffnen sich im Fenster (`Casing.AddPage`, `window.Pick`).
`MainOnGlass`, `SecondOnGlass` und `SwitchOnGlass` in `DevicePart` übernehmen Hauptaktion, Zweitaktion und Betriebsschalter.
`BuildingScreen` behält ihre Namen, prüft die Reichweite und führt den Befehl für Maus und Tasten aus. Die aktuelle Belegung
folgt der Hauptaktion, beim Kugeltank also mit leerem Rucksack dem rechten Handrad. Die Erklärungen bei Fokus und
Mauskontakt stammen weiterhin aus dem Rahmen. Unten teilen sich nur die
verbleibenden Worttasten den Platz. Eine leere Aktionszeile entfällt. Eine Buchse mit eigener Lösung meldet diese über
`Offers` an. Sonst bleibt die Lösungstaste neben dem Zustandssatz. Sie startet zum Beispiel das Mastwerkzeug
(`EarthMining.StartBeamAt`) oder zeigt das Gerät auf der Weltkarte (`ShowOnMap`).
Regeln eines Geräts liest ein Fenster nie direkt aus dem Verzeichnis, sondern über `EarthMining.ShownConfig` (#519): Beim Gast
ist das die eben erbetene Änderung, bis der Host antwortet oder ablehnt (`AskedRules`), sonst der bekannte Stand. Zeichnen und
Ändern nutzen denselben Wert.
**Vollbildmenüs** stehen auf `CasingFrame.Window` mit eigenen Maßen: `GameMenus` (Pause; Mehrspieler als Seite), `SettingsPanel`
(häufiges direkt, der Rest auf der Seite „Erweitert“), `TitleScreen` und die Karten des Lobbyraums, `InventoryScreen` (der Rucksack, mit
`InventoryPreview` und eigener Kamera; der zweite Reiter öffnet die Weltkarte, #561; die Hotbar darin bleibt `HotbarView`),
`ShippingMenu` (der Ladestand, #374), `BankMenu`, `BuildPanel`, `SkillMenu` und `TeleportScreen` (wählen, dann die gelbe Taste),
`LogisticsScreen` (die Weltkarte, #359), `CharacterScreen`, `TutorialScreen`, `LogbookScreen` (aus dem Pausenmenü), `MinigameView`, `EndingScreen`, `ShaderPanel`.
Die `IconLibrary` hält die Bilder für HUD und Menüs. Für gemalte Motive nennt `Docs/Art/Quellen/UI/Icons.tsv` Ziel und Original
ohne Endung. **Planet Harvest → Icons → Gemalte Icons übernehmen** übernimmt die Quellen aus `Docs/Art/Quellen/UI/Icons`.
`Editor/UiImageSource` mittelt die Farben nach Alphadeckung und setzt das Motiv mittig auf 86 % der längeren Kante.
`Editor/IconBaker` prüft Bild und Umriss getrennt gegen die Liste, bevor er ein Modell aufbaut. Ohne gültige Liste bricht der
Backlauf ab. `IconKit` liest Umrisse über `IconLibrary.Glyph` und kann sie bei fehlendem Bild weiterhin im Code zeichnen.

**Schilder in der Welt** (Stufenkapseln, Trichterfilter, Ports an der Orbitalkanone, Verbindungs- und Logistikanzeige) bekommen
ihre Platte und die Leiste in Zustands- oder Materialfarbe über `UI/WorldLabel` (`Create`, `Dress`, `Write`, `Accent`; in
`Billboard.cs`). Die Stationsschilder (`Station/SpaceStationHub.RefreshSigns`) folgen Sprache und Eingabegerät.

## Großabbau, Dynamit, Unterwelt und Finale (Stand 01.12.2026)

- **Großabbau:** `Mining/ExcavationJob` (reine Logik: Kapsel/Kugel in Zellkoordinaten, Ziel-Inventar, Schutzprädikat,
  optionaler Überlauf) und `Mining/ExcavationScheduler` (an `VoxelPlanet`, nur Host/Solo): ein gemeinsames Budget von
  1,5 ms / 60 000 Arbeitseinheiten pro Frame, reihum über bis zu 64 Aufträge; die Chunks eines Auftrags werden beim
  Einreihen im Hintergrund gesampelt. Überlauf geht mit `ExcavationScheduler.DeliverAll` in die Kapseln der Stufe, der Rest direkt in den Orbit.
  Neue große Abbauwerkzeuge nutzen ausschließlich diesen Weg, nie eine eigene Schleife über `TryMine`.
- **Meshing/Collider:** `VoxelPlanet.Flush` verwirft ferne Änderungen ohne Meshing, baut die nächsten Chunks zuerst und
  kocht Collider per `Physics.BakeMesh` auf Worker-Threads, während der Hauptthread den nächsten Chunk vernetzt. Die
  Collider aller sofort gezeigten Chunks sind vor dem Ende des Flush zugewiesen, die eines Schnitts wechseln mit seinen Meshes.
- **Schnitte (`VoxelPlanet.Cut`, #435):** Der Scheduler öffnet je `ExcavationJob` einen Schnitt (`BeginCut`, `Changed(…, cut)`,
  `EndCut`); `ApplyCells` tut es für Änderungen ab `GroupedCells` (128) Zellen, also auch beim Gast. Die betroffenen Chunks
  behalten Mesh, Collider und Zellliste, bis alle neu vernetzt sind (`Stage`), und wechseln dann in einem Bild (`Show`).
  Schnitte, die sich einen Chunk teilen, verschmelzen; auch eine Handänderung an einem wartenden Chunk schließt sich an. Nach
  `CutHoldSeconds` (0,5 s, ab Grabungsende noch einmal) erscheint, was fertig ist (`CutTimeouts`). `FlushAllNow` und
  `ApplyCells(replace)` zeigen alle Schnitte sofort, `EnsureLoaded*` die im geladenen Bereich. Abfragen: `CutsPending`,
  `WaitsForCut`, `CutPendingIn`. Voxeldaten und Buchung ändern sich sofort, nur das Bild wartet: Bodenproben, die den
  neuen Stand brauchen, fragen die Voxel (`TryVoxelRay`). Schrittweise Aufträge (Naniten, Roboter, Drohnen) und
  Handwerkzeuge zeigen ohne Schnitt.
- **Rückseiten:** `EarthTerrain.shader` zeichnet Forward, DepthOnly und DepthNormals beidseitig; Rückseiten sind dunkel und
  unbeleuchtet (`BackFace`), damit durch eine Lücke oder aus dem Fels nie der Himmel zu sehen ist. Die Konturmaske bleibt
  `Cull Back`. Die Fernansicht nutzt denselben Shader.
- **Koop:** Updates mit mehr als `ExpeditionCrew.BulkCells` (256) Zellen tragen ein `ChunkDeltaCodec`-Delta im Feld
  `terrain` statt der Zellliste. `Capture(full)` ruft vorher `Excavations.CompleteAll()`.
- **Dynamit:** `Player/Consumables` (Vorrat, Kauf, Sprengladungs-Stufe, Spielstand v15) und `Mining/DynamiteCharge`
  (gepoolt, radiale Ballistik, Lunte, Sprengauftrag in den Rucksack des Werfers).
- **Unterwelt:** `UnderworldPlan` (gemeinsam für Bake und prozedurales Feld) legt Höhlensysteme, Dome, Ruinen und die
  Herzkammer an; Deko über `PlanetDecoration.ScatterUnderground`.
- **Planetenherz:** `MaterialId.PlanetHeart` (14), Radius `EarthPlanetField.PlanetHeartRadius` (20 m, #200): fest, nicht
  abbaubar (`VoxelData.TryRemove`), nicht in `InitialCount`. Eigene leuchtende Terrainschicht.
- **Finale:** `PlanetProgress.MinedFraction` ≥ 0,99 (`CampaignModel.FinaleShare`, #495; Schutzzellen abgezogen) **und** die Plattform der Kanone steht auf dem Herz (#200) → `EarthMining.StartFinale` → Paket
  `finale` an den Gast, `UI/FinaleCutscene` nach `Progression/FinaleSequence`, danach `EndingScreen`. Flag `finaleDone`
  im Spielstand verhindert eine Wiederholung beim Laden.
- **Weg zum Finale (#126):** `Progression/FinaleCommentary` (rein) legt Quotenschwellen (25 … 98,9 %), die fehlende
  Planetenmasse bis 99 % und den sichtbaren Quotensprung (≥ 0,005 Prozentpunkte je HUD-Takt) fest. `EarthHud.ObserveQuota`
  zeigt den Kommentar der Kanone als Toast, ab 95 % mit `ViewShake`, und lässt die Planetenanzeige pulsieren. Jede Maschine
  rechnet aus ihrem eigenen Terrain, kein Netzpaket. `EarthMining.WorldLoads` (je voller Zustand: Laden, Beitritt,
  zurück zu Solo) setzt die Beobachtung neu, statt den Sprung zu kommentieren. Der Leviathan-Schlund rumpelt
  (`HeavyVehicleDriver`). `ViewShake` wird nur von `AlienToolFx` (Ausführungsreihenfolge 1000, nach den Kamera-Rigs)
  getickt. Schreibt ein Rig die Kamera selbst, wird dessen Position die neue Ruhelage.

## Großmaschinen: Abbaufahrzeuge und Großroboter

Beide graben ausschließlich über `Mining/ExcavationScheduler` (gemeinsames Budget pro Frame, nur Host/Solo); jede
entfernte Zelle wird von `ExcavationJob` genau einmal in den Laderaum bzw. Trichter gebucht, geschützte Zellen
(`EarthMining.IsFoundation`) bleiben. Entladen nur an angeschlossenen Sammeltrichtern (`BeamNetwork.Feed`).

- **Fahrzeuge** (`VehicleKind.GiantDrill` = Riesenbohrer, `BucketWheel` = Schaufelradbagger; `VehicleSpec.Heavy`):
  `Vehicles/HeavyVehicleDriver` fährt kinematisch (kein Rigidbody), oben = weg vom Planetenzentrum, Bodenfolge über
  Voxelstrahlen (`VoxelPlanet.TryVoxelRay`, sieht frisch gegrabene Zellen sofort), ohne Boden Fall entlang der
  Schwerkraft. Alle 0,25 s eine Kapsel: Riesenbohrer = Röhre r 4 m entlang der geneigten Fahrtrichtung (Sohle auf
  Kettenhöhe), Schaufelradbagger = liegender Zylinder r 7 m quer zur Fahrt auf einer festen Abbausohle (Kugelradius).
  Der Fahrer sitzt kinematisch (`RadialPlayer.Seated`) am Anker des Modells (`BW_Seat`, `Sitzpunkt`), ohne Anker auf dem Dach;
  Third-Person-Kamera; Fahrzeug ist Streaming-Fokus. Im Riesenbohrer kniet die Figur in der Kabine und dreht sich mit der
  Maschine (`HeavyVehicleDriver.CabPose`, #447), die Kamera bleibt über dem Dach.
  Liegt der Drehpunkt der Kamera im Fels, rückt er zum Rumpf (`FreePivot`, fragt die Voxel); der Abstand verkürzt sich
  sofort und wächst mit 20 m/s (`CameraEase`). Der Leviathan hat eigene Regeln (#579):
  Sein Rumpf stößt an (`Vehicles/SwimHull`, rein: Fühler vom Rückgrat zur Haut, der Fahrer fragt die Voxel). Mit geschlossenem Schlund
  zählt der ganze Rumpf, er gleitet am Boden entlang; frisst er, zählt nur der Kopf, und der Rumpf folgt durch die Bisse. Seine Kamera
  (`PlaceSwimView`) liegt immer im Freien auf der Seite des Rumpfs: Der Drehpunkt steht über dem Rücken und weicht bei Enge nach unten
  und zum Kopf aus, Fels (Voxel, Kollider) und Ruinen ziehen den Ausleger heran, `Foreseen` verkürzt ihn schon vorher. Pflanzen näher als 7 m an diesem
  Auge zeichnet `Flora.shader` nicht (`_PH_FloraEye`, #554). Der Leviathan nimmt vor jedem Biss die Pflanzen in der Kugel weg
  (`SwallowPlants`) und beißt erst wieder, wenn der letzte Biss zu sehen ist (`BiteShown`, höchstens 0,5 s, #435, #436).
  Koop: Gast sendet `vehicle_drive` (Achsen + Bits: 1 graben, 2/4 seitwärts), der Host simuliert; Pose, Laderaum, Modus
  und Abbauart kommen über den Snapshot.
- **Steuerung und Abbauarten (#254, #464, #466, Spielstand v26):** `Vehicles/HeavyControl` (rein) legt je Typ Lenkart (Raupen,
  Läufer, Schwimmer), Modi und Abbauarten (`DigPattern`, keine gehört zwei Fahrzeugen) fest. Nur der
  Schaufelradbagger hat Fahr- und Arbeitsmodus (`HeavyMode`, R, Umrüsten 3 s, währenddessen kein Fahren und
  Graben); T schaltet die Abbauart (Bohrer: Röhre, Rampe ab Stufe 1; Bagger: Hand- und Pendelschwenk; Krabbler:
  Schneise, Resonanzpuls; Leviathan: Schlund, Schichtfresser), bei Typen ohne Modi auch R. **Riesenbohrer (#464):** F bohrt jederzeit;
  er fährt mit und ohne Kopf entlang seiner geneigten Nase (`Pitch`, Leertaste/C, −45° bis +40°), also auch rückwärts und bergauf
  durch den eigenen Tunnel. Ohne Kopf und ohne Tasten folgt die Neigung dem Boden unter den Ketten (`FollowTracks`, zwei Sonden quer
  zur Kettenebene). Mit laufendem Kopf fährt er auf seiner Bohrlinie (`FollowGround(onLine)`): Der Boden, den er schneidet, ist die
  Kettenebene durch seinen eigenen Ort; würde er nach jedem Schritt auf die Voxel gesetzt, setzte der nächste Schnitt dort an und
  fräste beim Aufwärtsbohren die eigene Rampe weg. Die Röhre endet 3,5 m vor dem Bug, damit eine neue Neigung bald greift; die Mitte der runden Stirn liegt höchstens 1,5 m hinter dem Bug, sonst stünde er ab Stufe 3 vor der eigenen Röhre (`HeavyControl.BoreFace`, #469). Läufer und Schwimmer drehen
  den Körper zur Kamera (`viewHeading` in Weltrichtung, `SteerTowards`), A/D laufen bzw. gleiten seitwärts; der Leviathan
  hat Trägheit (`HeavyControl.Swim`). Der Bagger arbeitet nur im Arbeitsmodus mit festen Raupen (W/S Vorschub,
  Leertaste/C Schnitthöhe 0–6 m über der Ebene in `VehicleSnapshot.aim`); A/D schwenken den Ausleger in beiden Abbauarten von
  Hand (`BucketWheelSweep.Turn`, #466), der Pendelschwenk läuft über `Step`, solange das Rad läuft und niemand schwenkt, im
  Fahrmodus schwenkt `Home` zurück und `BucketWheelRig` hebt den
  Ausleger in Fahrstellung. Der Resonanzpuls ist ein Kugelauftrag beim Loslassen (Radius aus der Ladezeit), der
  Schichtfresser hält den Abstand zum Zentrum in `aim`. Zustand in `VehicleSnapshot.mode/pattern/aim`; Speichern rastet
  Umrüsten ein, `HeavyControl.Sanitize` macht ungültige Werte zu Fahrmodus bzw. erster Abbauart. Schwebefahrzeuge graben
  nicht; sie unterscheiden sich im Fahrgefühl (`VehicleBay.Handling` → `RadialPlayer.Acceleration`).
- **Federung (#526–#530, nur Anzeige):** Jedes Fahrzeug mit Bodenkontakt hat Stationen im Modell (Anker `Federpunkt<i>`,
  höchstens zwölf). `VehicleRig.Spring` misst dort je Bild den Boden (ein Strahl gegen das Gelände, `VehicleRig.Probe`; für
  stehende Fahrzeuge zweimal je Sekunde), die reine Klasse `Vehicles/Suspension` liefert daraus den Federweg je Station als
  Signal `Travel0`–`Travel11` (treibt gewöhnliche Zeilen in `VehicleMotions`) und den gefederten Körper (Hub, Nicken, Rollen:
  gedämpfte Feder mit weichen Anschlägen; Stöße des Fahrwerks als Geschwindigkeitssprung, Eintauchen und Kurvenneigung aus
  derselben Feder). Der Körper ist die Modellwurzel, beim Krabbler `Rumpf` (die Füße bleiben stehen; jede Kralle nimmt beim
  Aufsetzen die Bodenhöhe, `WalkerLegs.GroundAt`). `BucketWheelRig` setzt Oberbau und Ausleger selbst und bekommt die Lage über
  `VehicleBay.Sprung`. Kamera schwerer Fahrzeuge und Augen auf Schwebefahrzeugen (`RadialPlayer.LiftEyes`, ±0,25 m) folgen dem
  Hub. Federbeine (`Federbein<N>_Zylinder/_Stange/_Spirale`) richtet `Vehicles/StrutPairs` nach allem anderen aus, auch in der
  Montage (`AssemblyView`). Zahlen je Fahrzeug: `SuspensionSpec.Of`. Nichts davon wird gespeichert oder gesendet.
- **Ruhige Fahrt schwerer Fahrzeuge (#528, #529):** Neigung aus der Ausgleichsebene aller Bodenproben; vor einem Hindernis
  bremst die Maschine rechtzeitig (`HeavyControl.Approach`) und läuft am Hindernis aus statt in einem Bild zu halten; eine lange
  Maschine fällt nicht, solange beide Enden ihrer Standfläche Boden haben (sie überbrückt Gräben); der Leviathan dreht, gleitet
  und steigt über Rampen; Gäste sehen fremde schwere Fahrzeuge über `Core/PoseBuffer`. Messung: `VehicleSmoothnessPlayTests`
  (Gerade, Kurve, gegrabener Absatz, echte Bildrate; Reihen je Bild in `Logs/smooth-*.csv`), Bericht QA-033.
- **Randfälle (QA-035, #585–#593):** *Abstellen von Schwebefahrzeugen* (`VehicleBay.Rest`): tragender Boden unter dem Fahrer
  (`FloorUnder`, Prädikat `Structure` = Deck der Kanone, Konstruktionsdecks, Hallenböden), sonst der nächste ganze Stellplatz auf
  seiner Höhe (`PlanetPlacement.SiteNear`: Ringe um den Punkt, kein Fels dazwischen, Boden von 1,5 m darüber bis 6 m darunter;
  geparkte Schwebefahrzeuge gelten über `hoverParking` als belegt), sonst der Boden senkrecht darunter. `PlanetPlacement.Site`
  sucht dagegen von außen und gehört nur an die Oberfläche. Abgelehnte Ergebnisse von `PlacementService.Evaluate` tragen den
  Zielpunkt als Pose. `VehicleBay.Capture` liest nur. *Ausstieg schwerer Maschinen* (`HeavyVehicleDriver.ExitPose`): hinten, links,
  rechts, beim Leviathan der letzte Biss, vorn; `Stand` sucht dort den Boden und verlangt Platz für die Figur und kein Gebäude.
  Dieselbe Pose schreibt `ExpeditionCrew.CaptureSave` für jeden Fahrer in den Spielstand und nimmt `Leave` für einen getrennten
  Gast. Einsteigen: `VehicleBay.InReach` (bei schweren Maschinen auch entlang der Längsachse). *Boden schwerer Maschinen:* Voxel,
  dazu das Deck der Kanone (`OnCannonDeck`, Geometrie des Rigs ohne Strahl; in `FollowGround`, im Parkzweig und in `ComeDown`).
  Ein Leviathan ohne Fahrer sinkt auf den Boden (`ComeDown`, zweimal je Sekunde geprüft). Gebäude voraus fühlt `Blocked` mit einem
  Kasten über `HeavyControl.BlockWidth` der Breite. `TooHard` setzt `OnJobEnded` (kein Abbau, aber abgelehnte Zellen), nicht mehr
  `Enqueue` allein. Ohne Fahrer verfällt die Pulsladung. *Montagezonen:* `BuildingRegistry.VehicleInZone` sperrt eine Zone, in der
  ein eigenes Fahrzeug steht, für `AssemblySite` und `AssemblyClear`. Tests: `VehicleEdgeCasePlayTests` (18 Fälle).
- **Großroboter** (bis 6) sind eine der drei Roboterflotten, siehe „Roboter“ im Abschnitt „Baumodus, Gebäude und Logistik“.
- **Spielstand v15** (ohne neue Version): `fleet` (Einträge mit `RobotSnapshot.kind` = Giant), `VehicleSnapshot.cargo`;
  beide zählen in der Materialbilanz (`ExpeditionSnapshot.Validate`).
- **Fahrzeugstufen (Plan 3.4, Spielstand v17):** `Vehicles/VehicleUpgrades` (rein) hält je Typ eine Stufentabelle
  (Preis, Auftragsschwelle, Laderaum, Tempo, Sprint, Härte, Rampenprofil …) und die Kartentexte
  `vehicle.stage.<Typ>.<n>`. `VehicleBay.TryUpgrade(kind, wallet, atShop, expectedLevel)` kauft genau die nächste Stufe
  eines Typs (veraltete oder doppelte Anfragen kaufen nichts); `UpgradeState` liefert den Sperrgrund für die Bankkarte.
  `EarthMining.ChooseVehicle` kauft nur noch, `UpgradeVehicle` baut aus; Tempo über `VehicleBay.SpeedFactor`, der
  Nachbrenner des Schwebebikes über `SprintFactor` → `RadialPlayer.SprintBonus`. Abbaufahrzeuge schneiden nur bis zur
  Härte ihrer Stufe (`HeavyVehicleDriver.TooHard`, HUD `heavy.tooHard`). Riesenbohrer ab Stufe 1: Abbauart Rampe.
- **Arbeitsebene des Schaufelradbaggers** (`Vehicles/StripBench`, rein): feste Ebene als Abstand zum Planetenzentrum;
  das Einrichten des Arbeitsmodus (R) auf ebenem Stand setzt sie beim ersten Mal und verlegt sie auf anderer Höhe
  (bewusstes Neu-Einrichten); unebener Stand verweigert das Einrichten, eine im Arbeitsmodus erreichte andere Höhe gräbt
  nicht (`bwe.needsConfirm`). Entscheidungen und Bestätigung liegen beim Host; der HUD zeigt sie in der Statuszeile, Einmal-Meldungen als Toast.
- **Koop-Absichten:** `vehicle_buy` (nur Kauf), `vehicle_upgrade` (choice = Typ, `contact.x` = erwartete Stufe; Ablehnung
  als Hinweis `vehicle.upgradeLocked` bzw. `vehicle.upgradeMax`), `vehicle_mode` (choice = gefahrener Typ, `contact.x`
  0 = Modus/R, 1 = Abbauart/T, nur für den Fahrer, Antwort mit denselben Hinweisen wie beim Host). Host-Hinweise mit mehreren Argumenten reisen mit `|` getrennt im Feld `text`.
- **Handshake:** `hello` trägt `version` = `ExpeditionSnapshot.CurrentVersion`; `ExpeditionCrew.CheckHello` (rein)
  prüft zuerst die Version, dann die Weltkennung. Bei anderer Version sendet der Host `reject` (mit seiner Version),
  zeigt `crew.versionMismatch` und trennt nach `RejectSeconds`.

## Baumodus, Gebäude und Logistik (Stand 04.12.2026, Spielstand v18)

Entscheidungen #156–#172, Zahlen in `Docs/Balancing/LOGISTIK.md`. Leitregel: Material steckt immer in genau einem
Behälter (Rucksack, Puffer, Strahl-Slot, Laderaum, Stufenkapsel, Laderarm, Rohr, Frachtkapsel); verliert ein Behälter seinen
Ort, entsteht eine Frachtkapsel mit demselben Inhalt.

- **Raster (`Planets/Placement`, rein):** `SurfaceGrid` rechnet Zelle ↔ Pose für ein `BuildSite` (Ursprung, Tangente,
  Radius; Zellmaß 2 m, orthografische Projektion auf die Tangentialebene). `BuildSites` verwaltet die Baufelder (Feld 0
  am Elevatorfuß, Gründen, Überlappungsverbot, Aufräumen) und ihren Spielstand. Daneben stehen die **Rahmen** der Konstruktionen
  (`SiteKind.Frame`, #525; 64 m, höchstens die Hälfte des Abstands zum Planetenzentrum, #568): je Konstruktion einer am ersten Teil, damit sie dort waagrecht steht; sie dürfen alles überlappen.
  Gebäude am Boden nutzen nur Baufelder (`BuildSites.Find` ohne Art), Gebäude auf einem Deck dessen Rahmen (`BuildRules.DeckSite`).
  Was in verschiedenen Feldern steht, wird als Quader im Raum verglichen (`FrameBoxes`, `ModuleLedger.OverlapsAcross`,
  `BuildingLedger.OverlappingAcross`). `GridAddress` (Feld, Zelle,
  Vierteldrehung) ist Save- und Netzformat; die Pose wird daraus immer neu berechnet. `GridOverlay` setzt nur
  Shader-Globals (`_PHGrid*`, Roboterzonen `_PHZone*`), die Linien zeichnet `EarthTerrain.shader` (keine Raycasts, keine
  Allokationen). `ZoneOutline` baut den gewölbten Umriss einer Roboterzone bis zur gewählten Tiefe als ein Mesh.
- **Halt:** `SupportCheck` (rein) bewertet eine Stellfläche gegen `IPlacementGround`; `VoxelGround` liefert den Boden
  direkt aus den Voxeldaten (eigene DDA-Traversierung, auch fern vom Spieler). `Buildings/SupportWatch` merkt sich je
  Gebäude die betroffenen Chunks und prüft nur nach `VoxelPlanet.CellMined` dort (höchstens wenige Stellflächen je Frame).
- **Gebäude (`Buildings/`):** `BuildingCatalog` (Tabelle im Code: Zellen, Preise und Freischaltung je Stufe, Limits,
  `BuildingKind` = Save-Format) → `BuildingLedger` (reiner Zustand: Adresse, Stufe, Inhalt, Flags, Kopplung;
  `Capture/Restore/Validate/Holding`, `Revision`/`ContentRevision`) → `BuildRules` (reine Regeln `Check`, `Place`,
  `Move`, `Remove`, `Upgrade`, `Lower`; dieselbe Funktion für Vorschau, Bestätigung und Host) → `BuildingRegistry`
  (MonoBehaviour, `EarthMining.Buildings`: Szeneobjekte `Gebäude:<id>` mit Punkten `Ausgabe`/`Port_In`/`Port_Out`,
  Statuslampe, Bedienung per E, Panel-API `Preview/TryPlace/TryMove/TryRemove/TryUpgrade/TryLower/Use`,
  `TryUpgradeLine`, Werkstatt- und Depot-Ereignisse). Verhalten je Typ in kleinen reinen Klassen: `BufferRules`,
  `SorterRules` (Warteraum 200 m³ je Material, #204), `SurveyFinds`, `PumpHubRules` (stellt `WaterPump.SetInterval`), `DepotRules` (Roboterlimits),
  `HangarTiers`, `TeleporterRules`, `WorkshopLayout`. `BuildingEndpoint`/`BufferSource` machen Gebäude zu
  Kettenendpunkt und -quelle; Roboter geben nur über eine verknüpfte Kette, E oder den Rückbau ab (#237).
- **Baumodus (`Mining/`):** `BuildChoices` ordnet Katalogeintrag ↔ `BuildChoice` ↔ `BuildingKind` zu; `BuildPlanner`
  ist der eine Modus für alles (Rastergebäude über `Buildings.Preview/TryPlace`, freie Geräte über die bestehenden
  Systeme, Umsetzen von Gebäude, Mast und Roboter, Konstruktionsteile mit Arbeitsebene). `BuildInput` liest die Action-Map „Build“
  (`Assets/InputSystem_Actions.inputactions`; fehlt sie, entsteht dieselbe Belegung im Code) und ist nur im Baumodus
  aktiv. UI: `UI/BuildPanel` (`Baupanel`, `BuildCategory:<id>`, `BuildEntry:<id>`, `Platzieren`, `Abbauen`,
  `BuildingUpgrade:<zeile>`), `UI/TeleportScreen` (`Teleporterziele`, Basis-Teleporter); Menüzustände
  `FieldMenu.Build/Building/Teleport`. Seit v19 siehe Abschnitt „Baupanel, Werkstatt und Konstruktion“.
- **Ein Fenster für alle Geräte (#246, Aufbau seit #350):** `UI/BuildingScreen` (`Gebäudefenster`, `FieldMenu.Building`) zeigt das Gerät aus
  `EarthMining.Device` (`DeviceTarget`: Rastergebäude, Kettenknoten oder Roboter; `Mining/EarthMiningDevice`). Was es sagt und
  anbietet, entscheidet rein `Buildings/BuildingSheet` (Zustandssatz mit Lösung, Haupt- und Zweitaktion, Gesicht `SheetPart`); die
  Zielhilfe nutzt dieselben Sätze (`DeviceText.Aim`). Gesichter sind `DevicePart`-Klassen im selben Fenster (siehe Abschnitt UI);
  einen Reiter „Verbindungen“ gibt es nicht mehr (`LinksPanel` entfernt, `DeviceLinks` liefert nur noch Namen und Listen für
  Mast, Empfänger und Verknüpfen-Modus). Befehle laufen über `EarthMining`/`BuildingRegistry`, Gäste senden `building_store`,
  `building_take`, `robot_switch` und die vorhandenen Absichten. Neues Gebäude: Regeln in `BuildingSheet`, ein Gesicht, Texte `help.<id>`.
- **Knotenmasten (#292):** `BeamJunction` (rein, `IBeamEndpoint`: Regel, Warteschleife, Nachfrage rückwärts über `Takes`/`Room`) und
  `BeamNetworkJunctions` (partial `BeamNetwork`: `TryBranch`, `TryMerge`, `TryCut`, Rückbau, Umsetzen, Absinken, Spielstand, Modell).
  Ein Knotenmast ist letzter Knoten der ankommenden und Knoten 0 der abgehenden Ketten (`BeamLine.Into`, `Branch`, `JunctionAt`);
  Lage, Drehung und Stufe hält das Netz in allen gleich. Als Ziel hat er die Kennung `EndpointBase + Id`. Nach jeder
  Topologieänderung `Rewired()` aufrufen. Abgehende Ketten rechnen vor ankommenden (`OrderLines`). Knoten 0 eines Abzweigs ist kein
  Trichter: nie befüllen, nie als Quelle verknüpfen. `TotalMasts` zählt geteilte Masten einmal.
- **Strecken (#294):** `RoutePlanner` (rein: Punkte → Mastplätze auf dem Großkreis, seitliche Ausweichplätze, höchstens 90 % der Reichweite) und
  `BeamNetworkRoutes` (partial `BeamNetwork`: `PlanRoute`, `TryBuildRoute` alles oder nichts, `TryReverseRoute`, `TryRemoveFrom`, `TryNameRoute`).
  Vorschau, Host und Gast benutzen denselben `RouteOrder`; der Gast schickt ihn als `route_build`, der Host plant neu. `BuildPlannerRoutes` (partial `BuildPlanner`)
  übersetzt Fadenkreuz (`EarthMining.AimRoute`) und Tasten in den Auftrag, `UI/RoutePart` ist der Reiter im Gerätefenster. Namen stehen in `BeamLineSnapshot.name` (v27).
- **Strahlnetz (`Logistics/`):** `BeamTiers` (Stufentabelle Mk I–IV, Lizenz; Mk IV schwebt, `Hovers`, `HoverProblem`), `BeamChain` (Slots mit Material und
  Volumen, Stufe je Knoten, `InsertNode`, `TryRemoveNode`, `TrySetTier`, `SetLinkOpen`, `FindBottleneck`, `Backlog`,
  `DrainTo`), `BeamFlow` (`BeamBottleneck`, `BeamLineStatus`), `BeamNetwork` (Lizenz, Umsetzen,
  Einfügen, Endpunkte `IBeamEndpoint`, Quellen `IBeamSource`, Zielwahl `BestTarget`, `Reevaluate` nach Bodenverlust und Plattform-Absenkung,
  `LinesOutOfRangeAfter` für die Vorwarnung, `Status` je Kette). Die Lizenz ist bis Mk III die Stufe des ganzen Netzes (#560, `BeamTiers.StandingTier`):
  `TryBuyLicense` hebt jeden Knoten samt Knotenmasten an, neue entstehen gleich in ihr; Mk IV hebt nichts an (#565); einen Einzelausbau gibt es nicht, der Preis je Bauart ist bis Mk III fest (`BeamTiers.NodePrice`).
  Sammeltrichter haben kein Mengenlimit (#559): `FillHopper` nimmt alles, was das Ziel grundsätzlich annimmt, der Trichter wächst mit;
  `BeamTiers.HopperVolume` gilt nur noch für Mastpuffer und verknüpfte Quellen. Jede Kette hat eine feste Kennung (`BeamLine.Id`,
  `FindLine`, nie wiederverwendet, seit v27); Spielstand und Gast-Absichten nennen sie statt des Listenindex. `LogisticsClock`: feste Reihenfolge je Frame (Erzeuger und Lift,
  Strahlnetz, Gebäude) und höchstens 4 Simulationsschritte je Frame; mehr Zeit verfällt. Trichter und Masten sinken bei Bodenverlust selbst.
  Darstellung (#247, #295): `BeamNetworkViews` (partial `BeamNetwork`). Strahlen (`BeamStrandRenderer`) und Fracht (`BeamCargoRenderer`)
  sind instanziert; Farbe, Fluss und Stau stehen je Instanz in `_Tint`/`_Look` (Shader `Resources/TractorBeam`) und werden nur neu
  berechnet, wenn sich Inhalt, Anschluss oder Übergabe ändert. Trichter und Masten haben ihr Modell nur nahe der Kamera
  (`NearRange`/`KeepRange`), dahinter zeichnet `BeamFarRenderer` sie gebündelt. Zwischenspeicher für Weltpositionen gelten für eine
  Lage des Planeten (`planetFrame`). Nur Anzeige: Die Logik kennt weiter Pakete, keine Stücke.
  Bodenwacht: Ruhende Knoten werden nur geprüft, wenn neben ihnen abgebaut wurde (`VoxelPlanet.CellMined` → `WakeNodes`).
- **Lagerregeln (#297, #298, Spielstand v28):** `Buildings/StorageRules` (rein) liest die Regeln eines Lagers aus `Building.Config` (61 Zahlen) und beantwortet
  `Takes`/`Room`/`Accept` für `BuildingEndpoint` sowie `Holds`/`Supply` für `BufferSource`. `IBeamEndpoint.SinkFor(line)` und `Open(line)` geben jeder ankommenden Kette ihren
  eigenen Eingang; `BeamNetwork.TargetRoom` zieht ab, was alle Ketten zum selben Ziel schon tragen. `PortFlow` (Laufzeit, nicht gespeichert) hält Vorrang und Höchstmenge je Minute.
  Fenster: `UI/StoragePart`; Gast-Absicht `building_config` (Zahlen als Text, `BuildingConfigText`), geprüft in `EarthMining.ConfigureStorage`.
- **Sammeldrohnenstation (#306, Spielstand v29):** `Buildings/CollectorRules` (rein) wählt Kisten (Radius, Schwelle, Material, Liste), zählt Andockplätze
  (`CrateClaims`) und fliegt die Drohnen (`Step` auf dem Host, `Animate` beim Gast). Die Drohnen stehen in `BuildingsSnapshot.collectors` und reisen mit dem
  Gebäudeinhalt (`ContentRevision`). `BuildingRegistry.Crates` sammelt die Roboterkisten jedes Schritts in eine wiederverwendete Liste; `CourierViews` zeichnet
  sie in einem eigenen Pool. Abbauen mit fliegenden Drohnen: `CollectorRules.Recall` in `BuildRules.Remove`. Fenster `UI/CollectorPart`.
- **Frachtdock (#305, Spielstand v29):** `Buildings/DockRules` (rein) entscheidet Betriebsart, Filter, Umladeschritt und Standfläche; `BuildingEndpoint`
  und `BufferSource` lassen Ketten nur beim Beladen hinein und nur beim Entladen hinaus. `BuildingRegistry.TryDocked` sucht das Fahrzeug auf der
  reservierten Fläche (`Building.Reserved`, Ebenenpunkt der Baustelle), `StepDocks` lädt auf dem Host alle 0,25 s um. Fenster `UI/DockPart`,
  Einstellung über dieselbe Absicht `building_config`.
- **Balancing des Netzes (#307):** `Progression/Balancing/NetworkBalance` hält die Tabellen aus Plan Kap. 11 (Lager, Dock, Sammelstation, Ketten je Port)
  mit Begründung; `NetworkBalanceTests` gleicht sie mit Katalog und Regeln ab. Ketten je Port nach Logistikstufe: `LogisticsTiers.LinesPerPort`, geprüft in
  `BeamNetwork.PortProblem` (`LinesAt`). Das ganze Netz läuft als Teststation 82 (`WholeNetworkStation`, nur auf Abruf) in `TestWorldNetworkPlayTests`.
- **Netz im Koop (#296):** `BeamNetworkSync` zählt mit `StampLayout` jede Änderung am Aufbau (Prüfsumme über Knoten, Stufen, Ziele, Regeln, Namen).
  Das ganze Netz reist nur bei neuem Stempel (höchstens zweimal je Sekunde), dazwischen packt `BeamContentWriter` die Ketten, deren
  Inhalt sich geändert hat (`CrewPacket.beamStamp/beamLayout/beamContent`). Mengen sind exakt. Ein Gast wendet Inhalt nur auf den
  Stempel an, den er hat, und lässt die Fracht zwischen zwei Paketen weitergleiten (`BeamChain.Coast`). Wer neue Felder in den
  Aufbau einer Kette aufnimmt, muss sie in `LayoutHash` ergänzen, sonst erfahren Gäste die Änderung nicht.
- **Roboter (`Machines/`, #201–#205):** Ein Robotertyp ist ein `RobotSpec` im `RobotCatalog`, alle drei nutzen dieselbe
  Klasse. Reine Logik:
  - `ZoneGrid`: planetenfestes Würfelkugel-Raster, `RobotZone` = Adresse (Fläche, Tiefenstufe, Größe, Lage). Jede Voxelzelle
    gehört zu genau einem Feld, also keine Überschneidung und keine Lücke. Drei Tiefenstufen (61–122 m, 122–244 m, darüber)
    verdoppeln nach innen die Feldwinkel, damit Säulen nicht spitz zulaufen. `ZoneBlock` zählt die Zellen eines Stücks.
  - `MiningRobot`: ein Auftrag (Zone, Tiefe, Filter), Schale für Schale von oben, jedes Stück ein `ZoneJob` im
    `ExcavationScheduler`. Ende mit `RobotEnd` (Tiefe, zu hart, Kern, gemeinsames Feld). `RobotStatus` ist abgeleitet.
  - `ZoneLedger` reserviert die Säulen aller Flotten (`EarthMining.RobotZones`), `ZoneSnap` wählt die Zone unter dem Ziel und
    das bündige Nachbarfeld. An einer Stufengrenze wartet ein Roboter nur auf Nachbarn, die selbst noch hinunter arbeiten
    (`MiningRobot.DigsInto`); fallen sie weg, übernimmt er das gemeinsame Feld (`ContinueBelow`, #207). `RobotReach` misst die Entladereichweite seitlich ab Zonenrand. `RobotHopper` findet Material
    ohne Abnehmer und gibt es in eine Frachtkapsel.
  Szene: `MiningRobotFleet` (`EarthMining.Precision`, `Sweepers`, `Fleet`; Wähler `EarthMining.RobotFleet`) platziert, entlädt
  und zeigt die Körper. Baumodus: `Mining/BuildPlannerRobots`.
  Körper (#206): `RobotMotion` (rein) rechnet aus dem replizierten Zustand von `MiningRobot` Standplatz, Weg, Füße oder Ketten
  (`RobotStands`, `RobotDrive`, `RobotGait`, `RobotGround`), Werkzeug am Stück, Blicke und Abläufe zu Gelenkwinkeln; die Mathematik
  steht in `RobotIk`, der Charakter je Typ in `RobotStyle`. `RobotRig` überträgt sie auf das Modell und zeigt Lampe und Staub.
  Bis 80 m laufen alle Gelenke in jedem Frame, bis 250 m seltener und ohne Fußtastung, dahinter nur die Position. Die Anzeige ändert nie den Abbau.
  Modelle: `Tools/Blender/roboter` (Skripte, `.blend`, Manifest), Import über `Editor/RobotModelImport`
  („Planet Harvest/Modelle/Roboter importieren“): verschachtelte Gelenke, Teile `__L1`/`__L2` in einer LODGroup, keine Clips.
- **Fahrzeugaufträge:** `Vehicles/VehicleOrders` (rein: Dauer, Wartezustand, Storno) im `VehicleSnapshot`;
  `VehicleBay.TryOrder/Cancel/CompleteOrders`. Seit v19 hat ein Werkstattauftrag einen gespeicherten Platz (Bucht in
  der Halle bzw. Montagezone davor, `VehicleBay.OrderPlace`); Aufträge alter Stände enden am
  Basisstellplatz. Das frühere Lieferfeld gibt es nicht mehr (#178).
- **Frachtkapseln:** `Logistics/SalvageCapsules` (rein) + `SalvageCapsuleView`; `EarthMining.RemoveWithLoad` ist der
  gemeinsame Rückbauweg (Rucksack zuerst, Rest als Kapsel, Erstattung).
- **Inseln und Drohnen:** `Voxel/IslandIndex` (rein, Zeitscheiben, über `IIslandGrid`/`IIslandAnchors` testbar) erkennt
  abgetrennte Stücke; `Drones/DroneFleetState` (rein: Hangars, Reservierungen, Sperren), `DroneBrain` (Zustandsautomat),
  `DroneFlight` (Großkreis, radial), `DroneCutJob` (`IExcavation`, bucht über `CellGate` und den gemeinsamen
  `ExcavationScheduler`). `Drones/DroneFleet` (MonoBehaviour, `EarthMining.Drones`) verdrahtet Index, Hangars aus dem
  Gebäudebuch, Darstellung (`Drohne:<hangar>:<platz>`) und `HangarStatus` fürs HUD; nur Host/Solo simuliert.
- **Finale:** `Mining/FinaleSettlement.Run` stoppt Flotte und Roboter, schließt Abbau- und Fertigungsaufträge ab und
  rechnet alle Zwischenbehälter einmal über `EarthFreight.DeliverDirect` ab (reiner Kern `Settle`/`SettleAll`).
- **Koop:** Der Host entscheidet über Bauplatz, Ziel und Buchung. Gast-Absichten: `building_place/move/remove/upgrade/
  lower/use/switch`, `delivery_site`, `robot_place/move/toggle/remove/recall/config` (Flottenwähler in `contact.y`),
  `beam_license/upgrade/remove/select/move/insert`, `workshop_order/cancel`, `capsule_take`. Gebäude reisen nur bei
  geänderter Revision mit (bei gleichem Layout nur der Inhalt), Drohnen als kompakte `DroneView`-Liste.
- **Spielstand v18:** `sites`, `nextSite`, `buildings`, `capsules`, `precision`, `sweepers`, `drones`, `workshopGrant`,
  je Kette `chain.tiers`/Volumen/Endpunkt, Netz-Lizenz. `ExpeditionSnapshot.Booked` und `ValidateBalance` zählen alle
  neuen Behälter; `ValidateBuildState` prüft Baufelder, Gebäude, Kapseln und Drohnen.
- **Benchmark:** `-ph-benchmark-industrie` (Industriehof, Bericht `Docs/Reports/QA-010-Industriehof.md`).
  `Core/FrameMeter` misst je System (`BuildingRegistry`, `DroneFleet`, `BeamNetwork`, Roboterflotten) die Frame-Zeit
  und im Development-Build die Zahl der Allokationen (`LastFrameMs`, `LastFrameAllocations`); `-ph-benchmark-pit`
  nutzt dieselbe Sonde als Vergleichslauf.
- **Lastverteilung (aus QA-010, QA-020):** Ruhende Kettenknoten prüfen ihren Boden nur nach Abbau in ihrer Nähe (fallende und neue
  in jedem Schritt). Die Vermessungsstation frischt ihre Fundliste nach dem ersten Durchlauf mit 400 Zellen je Frame
  auf. Die Leerlauf-Animation der Masten läuft nur bis 60 m um die Kamera.

## Baupanel, Werkstatt und Konstruktion (Stand 04.12.2026, Spielstand v19)

Entscheidungen #174–#185, Abnahme `Docs/Reports/QA-011-Baupanel-Werkstatt-Konstruktion.md`.

- **Bedienung:** Aktion `Player/OpenBuildPanel` (V, Steuerkreuz hoch) und Hotbar-Platz 7 öffnen den Bauplan überall zu
  Fuß; `Player/CallCollector` (L, Steuerkreuz runter) ruft den Sammler. `UI/InputHints` liefert für das zuletzt benutzte
  Gerät den Anzeigenamen der tatsächlich gebundenen Taste (gecacht, `Revision` für abhängige Texte).
- **Baupanel (`UI/BuildPanel`):** Kategorie-Reiter, Kartenraster, Detailansicht. `Buildings/BuildCardFacts` (rein) ist
  die einzige Quelle der Kartenwerte und Sperrgründe und liest die Laufzeitkataloge (`BuildingCatalog`, `BeamTiers`,
  `RobotCatalog`, `BufferRules`, `HangarTiers`, `DepotRules`, `PumpHubRules`, `ConstructionCatalog`). Die Karten in
  `IconLibrary` zeigen die Modelle der Vorschau und der Szene (`BuildingModels.Build`, `ModuleModels.Build`). Die
  gemalten Karten schützt `Icons.tsv` vor dem Backen. Zur Laufzeit rendert dafür keine Kamera. Die Detailansicht zeigt nur das, was man zum Entscheiden braucht
  (#640): Preis und vier Kacheln (zwei Kennwerte, Stellfläche, Freischaltung). Vergleichsbalken gibt es im Bauplan nicht
  mehr; `CardFact.Share` bleibt als reiner Wert bestehen, wird aber nicht gezeichnet.
- **Modelle:** `Tools/Blender/buildings/*.py` erzeugen die Gebäude und den Bausatz, `Editor/BuildingModelImport` übernimmt
  sie (`COL_*` → Collider, benannte Punkte → `BuildingModels`-Punkte wie `Bedienpult`, `Bucht`, `Port_In`, `Port_Out`,
  `Ankunft`). Szenenaufbau eines Gebäudes: Wurzel `Gebäude:<id>` an der Mitte der Vorderkante (trägt den
  `BuildingMarker`), Kind `Modell` im Modellrahmen, Punkte als `Gebäude:<id>.<Punkt>`. Wer ein Gebäude aus einem
  Treffer bestimmt, sucht den Marker mit `GetComponentInParent`.
- **Werkstatt:** `Buildings/WorkshopLayout` (rein) hält Halle, Tor, Bucht, Pult, Vorfeld und die Kandidaten der
  Montagezone. `Vehicles/VehicleOrders` + `Vehicles/AssemblyPhases` (rein) rechnen Dauer, Phase und Zahl der Drohnen,
  `Vehicles/AssemblyPlan` (rein) Zeitfenster und Weg jedes Teils aus dem gespeicherten Auftragsstand; `Vehicles/AssemblyView`
  zeigt nur (`Montage:<Kind>`, `Baudrohne`, `Montagezone`, siehe „Neue Modelle, brechender Boden und Montage“), besessen wird erst
  mit der Freigabe. `BuildingRegistry` liefert `BayPose`,
  `BayOccupied`, `AssemblySite`/`AssemblyClear` und baut alte Werkstätten nach dem Laden um oder mit Erstattung zurück
  (`ConvertLegacyWorkshops`, #179).
- **Vermessung und Teleporter:** `Buildings/SurveyTarget` (`SurveyTargets`, `CompassMath`) hält das eine markierte
  Ziel (`EarthMining.SurveyMarks`); `UI/SurveyMarkerView` zeichnet daraus Lichtsäule, Beschriftung und Kompassmarke.
  `Buildings/TeleportTargets` (rein) listet und prüft Ziele, `UI/TeleportScreen` zeigt sie,
  `EarthMining.TeleportToField` prüft bei der Auswahl erneut.
- **Konstruktion (`Construction/`):** `ConstructionCatalog` (`ModuleKind` ist Save- und Netzformat), `ModuleLedger`
  (IDs werden nie wiederverwendet), `ModuleRules` (Check/Place/Remove, Rückbausperre), `DeckGround` (Boden = Gelände
  oder Deckoberseite, rechnerisch), dazu `Buildings/BuildVolumes` (räumliche Überlappung) und `Buildings/HeightLimit`
  (am Ort das Größere von Mündung in Landehöhe und ursprünglichem Gelände + 24 m, sinkt nie mit der Plattform, #182, #542). `Construction/ModuleRegistry` ist die Szenenseite (ein Objekt je Teil, geteilte Meshes),
  `BuildPlanner` führt die Arbeitsebene. `PlanetPlacement.Ground` bleibt geländeblind (Elevator); Bauregel, Halt und
  sinkende Masten fragen den Deckboden. Gebäude auf Decks speichern `onDeck`/`deckLevel` und verlieren nie den Halt.
- **Abbaumodus:** `Mining/EarthMiningDemolish` (Teil von `EarthMining`) bestimmt je Frame das Ziel
  (`BuildHit` → `ClassifyBuildHit`, für Masten ohne Collider `NodeNear`/`NodeOnRay`), `Buildings/DemolishRules` (rein)
  bewertet es (Erstattung, Verbleib des Inhalts, Sperrgrund), die Tönung läuft über `_Tint` per
  `MaterialPropertyBlock`, `UI/DemolishHud` baut die HUD-Zeile. Entfernt wird über dieselben Wege wie bisher
  (`Buildings.TryRemove`, `Modules.TryRemove`, `RemoveBeamNode`, `RemoveRobot`, neu `RemovePump`), beim Gast als Absicht.
- **Spielstand v19 und Koop:** siehe #184. Neue Absichten `module_place`, `module_remove`, `hotbar_pin`, `pump_remove`;
  `robot_remove` mit erwarteter Roboterzahl.
- **Gras und Hallenboden:** Wer Boden abdeckt oder freigibt, meldet das dem Gras: `BuildingRegistry` (Gebäude gesetzt,
  versetzt, entfernt) und `ModuleRegistry` (Konstruktionsteile) rufen `GrassRenderer.Invalidate(Punkt, Radius)`; die
  Chunks im Umkreis werden im Folgeframe mit der Abdeckprüfung neu gestreut, im Streaming-Budget (höchstens 256 offene
  Anfragen, weitere werden verworfen). Die Werkstatt steht mit `BuildingCatalog.WorkshopFloorLift` (negative Einsenkung
  −0,1 m) 10 cm über dem höchsten Bodenpunkt ihrer Stellfläche, damit kein Gelände durch den dünnen Hallenboden ragt
  (#186).
- **Arbeitsebene der Teilvorschau am Boden (#187):** `BuildPlanner.GroundLevel` nimmt die erste Ebene auf oder über
  dem anvisierten Boden und dem Boden 2 m dahinter, gemessen im Baufeld, das das Teil tatsächlich bekommt
  (`SiteFor`: vorhandenes oder geplantes Feld). Ein vom Teil gegründetes Feld liegt `FoundingLift` (0,15 m) über dem
  Boden unter dem Zielpunkt. Ohne Deck unter den Füßen und ohne angezielte Fläche (`baseSite` -1) folgt die Ebene je
  Frame dem höheren Wert aus Füßen und Boden; eine Ebene von einem Deck oder einer angezielten Fläche bleibt.
- **Abnahmehilfen:** `GameDriver.Evidence`/`EvidenceFrom`/`EvidenceOfBuilding` (Testassembly) speichern Belegbilder nur,
  solange `Temp/ph-evidence` existiert (erste Zeile = Zielordner); `EvidenceFrom` versetzt dafür nur die Kamera.
  `Core/BuildPanelCheck` spielt mit `-ph-check-bauplan` (Development-Build oder `-ph-dev`) den Bauplan-Ablauf im Build
  über eingereihte Eingabeereignisse auf eigenen Geräten und schreibt Bilder und `report.txt` nach
  `<persistentDataPath>/bauplan-check`. `ModuleRegistry.LastFrameMs` misst die Frame-Arbeit der Teileverwaltung wie
  `BuildingRegistry`/`BeamNetwork.LastFrameMs`; ausgewertet im Messfall `ConstructionPlayTests.Con90` (QA-011).
- **Tests:** rein in EditMode je Typ (`HotbarPinTests`, `ConstructionTests`, `DeckGroundTests`, `HeightLimitTests`, `BuildCardFactsTests`,
  `DemolishRulesTests`, `TeleportTargetsTests`, `CompassMathTests`, `WorkshopLayoutTests`, `SnapshotV19Tests` …); im
  laufenden Spiel `BuildPanelPlayTests` (Pnl, Geb, Wrk, Dem), `HotbarPlayTests`, `ConstructionPlayTests` und
  `BuildingFunctionPlayTests` (Fn01–Fn10: je Gebäude ein Funktionsnachweis über die normale Bedienung, mit eigener
  Bilanzprüfung `BalanceProbe`).

## Grafik-Überarbeitung (Dezember 2026)

Rein visuell; Weltlayout, Kollider, Spielstand (v15) und Koop sind unverändert (Entscheidungen #109–#113).

- **Licht:** `PlanetAtmosphere.UpdateView` (aus `EarthLandscape.RefreshView`, jedes Frame) stellt die Sonne für die Kamera
  auf 42° Höhe über dem eigenen Horizont und schreibt die Globals `_PH_PlanetCenter`, `_PH_SkyAmbient`, `_PH_GroundAmbient`,
  `_PH_ShadowTint`. Seit #637 wird die Sonne **mitgeführt** statt je Bild nach Norden gestellt (`Planets/SunCourse`, rein):
  `Carry` dreht sie mit dem „oben“ des Betrachters, `Turn` lässt sie gleichmäßig um den Horizont wandern (eine Runde in
  24 min, nur im Spiel, steht bei Pause). Es ist immer Tag. Start, Teleport (> 20 m) und Rückkehr aus dem Orbit beginnen
  bei `LocalSunDirection` (Azimut 125° zum lokalen Norden) plus bisherigem Lauf; näher als 25 m am Planetenzentrum steht
  sie. Rein visuell, je Client; die Editor-Werkzeuge (`TrailerKit`, `ShaderLookShots`, `VisualCompareRunner`) bleiben
  reproduzierbar, weil der Lauf außerhalb des Spiels ruht. `Art/Shaders/PlanetToon.hlsl` liefert `PlanetToonLightFull` (Hemisphären-Ambient entlang der Radiale,
  SSAO, Specular für Metall/Messing/Glas) für Gelände, Modelle und Gras. `PlanetDepth.hlsl` ergänzt DepthOnly/DepthNormals
  (Tiefentextur für Wasser, Normalen für SSAO). Post-Processing (`Art/PostEffects`) zur Laufzeit.
- **Modelle:** `Field Finish` liest Vertex-Alpha (AO) und UV1 (Materialklasse + 1, Kantenmaske); beides backt
  `BlenderExports/Scripts/ph_kit2.py` vor jedem Export. Kopien der Overhaul-Skripte in `Tools/Blender/overhaul/`.
- **Abgenutztes Metall (#275–#277, ersetzt „Stahlflut“ #269–#271):** `ModelLibrary.Spawn` fragt je Slot
  `Art/IndustrialPalette.Finish`: Technikmodelle (`IsIndustrial`: Werkzeuge, `Building_*`, `Machine_*`, `Kit_*`,
  `SpaceElevator_v4*`, `OrbitalCannon_v1*`, Roboter, Fahrzeuge, Masten, Trichter, Pumpen …) bekommen statt des schlichten Finish die geteilte
  Variante `IndustrialPalette.Worn` (Handwerkzeuge `WornSmall`, feineres Muster). Ausnahmen: Statuslampen, Port-Ringe,
  Glow-Slots und jedes Material mit eigenem `_Tint` (Bauvorschau, Hologramm). `Resources/FieldFinishWorn.shader` teilt den
  Code mit `FieldFinish` (`Art/Shaders/FieldFinish.hlsl`, `PH_WORN`): Im Vertex-Shader wird die Vertexfarbe über die
  3D-Tabelle `_PH_PaletteLut` (`IndustrialPalette.Lut`, aus den Rollenfarben des Looks) in Metall oder Lackrest umgesetzt,
  im Fragment-Shader kommen Lackabplatzer, Kratzer, Rost, Rauheitswechsel und Relief aus `_PH_WearDetail`
  (`Art/WearTextures`, zur Laufzeit erzeugt, triplanar im Objektraum). Ohne gesetzten Look (`_PH_Wear.x = 0`) sieht der
  Shader aus wie `FieldFinish`; Icons sind gebackene Bilder und zeigen weiter die Modellfarben.
- **Gelände:** Vertex-G = √(Tiefe/220 m) für die Farbrampe in `EarthTerrain.shader`; Fels mit facettierten Normalen. Die Rampe hat scharfe Grenzen an den Härtegrenzen der Schichten (4 / 13 / 40 m, `Planets/Strata`) und je Schicht ein Bruchbild (`Fracture`: Lagen im Sedimentfels, Säulenfugen im Basalt, Facetten im Tiefengestein). Erz ist der Fels der Schicht in der Erzfarbe (#555): dieselben Faktoren wie `StoneRock`, dazu je Material ein weiches Merkmal aus `OreHabit` (Eigenschaft `_Ore`, gesetzt in `VoxelPlanet.OreFinish`: Lagen, Schlieren, Wolken, Flecken, Platten, Gitter, glühende Fugen); neue Erze bekommen dort eine eigene Nummer, nie das Merkmal eines anderen. Ein Merkmal ist mindestens einen halben Meter groß, hat weiche Kanten und ändert die Helligkeit höchstens um ein Sechstel. Die Farbe endet genau an der Blockkante (#523); die zweite Farbe eines Erzes (`_Element`) tönt nur das Merkmal. Nachbarblöcke zeigen nie Erz.
- **Wasser:** `Resources/LakeWater.shader` transparent aus Opaque-/Tiefentextur (Absorption, Kaustik, Schaum, Glanz).
- **Gras:** `VoxelPlanet.ChunkMeshed`/`ChunkUnloaded` → `Planets/GrassRenderer` (Instancing, `Resources/Grass.shader`);
  Streuung als reine Logik in `Planets/GrassField` (`GrassFieldTests`). Ausschluss unter statischen Kollidern, Daten weit
  hinter dem Spieler werden freigegeben.
- **Vergleich:** `Editor/VisualCompareRunner` rendert Presets aus `Docs/Art/Vergleich/ansichten.json` (Ortsrahmen oder
  Schaugrube `Core/ShowcaseScenario`, Entwicklersitzung) als `vorher`/`nachher` und setzt Streifen
  „Referenz | vorher | nachher“ samt Farbmetriken zusammen. `FrameBenchmark` kennt `-ph-benchmark-harbor` und `-ph-benchmark-pit`, für das Endgame (QA-008) `-ph-benchmark-leviathan` (Leviathan per Autopilot `HeavyVehicleDriver.Autopilot`, echte Simulation) und `-ph-benchmark-singularity`; beide messen zusätzlich Scheduler-Zeit, Orbit-Lieferung und Spielstandgröße. Für den Tagebau (QA-009) `-ph-benchmark-bagger` (Schaufelradbagger per Autopilot in der Schaugrube, 90 s, prüft jede entfernte Zelle gegen die Arbeitsebene), mit `-ph-bagger-stage N` für eine Ausbaustufe.

## Shader-Look „Variante B“ mit Live-Einstellungen (Stand 21.12.2026, Spielstand v26 unverändert)

Rein visuell und lokal: kein Spielstandfeld, kein Netzpaket (Entscheidungen #262–#268, überarbeitet #272–#278). Auftrag: `Docs/Art/ShaderLook/Prompt.md`.

- **Eine Parameterquelle:** `Art/ShaderLookSettings` hält alle Werte in neun Gruppen (Konturen, Punktraster, Schatten,
  Licht, Farbe, Technikkonturen, Metall, Boden, Raumstation); die Tabelle `LookParams` (Kennung, Gruppe, Art, Bereich, Schritt, Einheit) speist
  Panel, Speicherung, Begrenzung und Tests. `Sanitize` begrenzt jeden Wert, hält den Punktdurchmesser unter 92 % des
  feinsten Punktabstands (`MaxDotDiameter`) und die Ausblendstrecken mindestens 2 m lang. `ShaderLookStore` Version 2:
  ein übernommener Look aus Version 1 wird verworfen, Presets werden migriert (#278).
- **Drei Stände:** Werk (`Resources/ShaderLook.asset`, `ShaderLookConfig`; fehlt das Asset, gelten die Feldvorgaben im
  Code), übernommen (`ShaderLookStore`, `shader-look.json` in `SaveSlots.Folder`, atomar mit `.bak`, defekte Datei →
  Werk) und aktuell (Laufzeitkopie in `Art/ShaderLook`). Im Play Mode wird kein Asset beschrieben. Der Inspector des
  Assets und das Spielmenü bearbeiten dieselbe Struktur; `OnValidate` schiebt Änderungen im Play Mode sofort ins Bild.
- **Anwenden:** `ShaderLook.Push` setzt die Globals (`_PH_Look`, `_PH_LookLight`, `_PH_Dots`, `_PH_DotsShade`,
  `_PH_DotsAxis`, `_PH_DotColor`, `_PH_Contour`, `_PH_ContourMore`, `_PH_ContourColor`, `_PH_Ink`, `_PH_InkMore`,
  `_PH_InkColor`, `_PH_Wear`, `_PH_WearMore`, `_PH_WearSteel`, `_PH_WearRust`, `_PH_PaletteLut`, `_PH_WearDetail`) und ruft `PlanetAtmosphere.ApplyLook` (Sonne,
  Schattenton, Dunst) sowie `PostEffects.ApplyLook` (Sättigung, Kontrast, Belichtung, Bloom). `PlanetAtmosphere.Apply`
  und `PostEffects.Apply` rufen ihrerseits `Push` bzw. `ApplyLook`, damit die Werte Szenen-, Kamera- und Werkzeugwechsel
  überstehen. Die Station dünnt den Dunst über `PlanetAtmosphere.SetHazeThinning` aus, statt die Dichte direkt zu setzen.
- **Punktraster:** in `PlanetToon.hlsl` (`PlanetDots`), also in jedem Shader, der `PlanetToonLightFull` nutzt (Gelände,
  Modelle, Werkzeuge, Figuren, Gras). Drei verschachtelte, um den Winkel gedrehte Raster (Abstand P, P/√2, P/2): Mit der
  Dunkelheit kommen Stufe für Stufe weitere Punkte dazu, und jede wächst von Radius 0 (#272). Die Dunkelheit legt
  Schlagschatten (Schattendämpfung des Hauptlichts), Formschatten (abgewandte Fläche, tiefer je weiter abgewandt) und
  Kontaktschatten (SSAO) übereinander. Die Raster sitzen **fest auf der Fläche** (#279): `PlanetToonLightFull` verankert
  sie im Weltraum (Gelände, Gras), `PlanetToonLightAnchored` mit `PlanetDotAnchorObject` im Objektraum in Metern (alles,
  was sich bewegt: `FieldFinish`, Rucksack). Projektion entlang der drei Achsen dieses Raums; der Abstand in Metern ist
  eine Zweierpotenz nahe dem eingestellten Bildabstand (Pixel bei 1080p) und blendet mit der Entfernung zur nächsten
  über. Die Objektgröße kommt aus dem Vertex-Shader (`PlanetObjectSize`), weil Instancing die Matrix nur dort setzt.
  `PlanetMaterial.raster` nimmt Flächen aus: Pixelgesicht, Anzeigen, leuchtende Teile. Himmel, Wasser, Effekte und UI
  nutzen die Funktion nicht.
- **Geländekonturen:** `EarthTerrain.shader` hat als einziger Shader den Pass `LightMode = PHTerrainMask`. Das
  Renderer-Feature `Art/ShaderLookFeature` (in `PC_Renderer` und `Mobile_Renderer`, eingetragen nur über
  `Editor/ShaderLookSetup`) zeichnet damit vor den Transparenten eine R32F-Maske: Augentiefe des **sichtbaren** Geländes
  (Vergleich mit der Tiefentextur), sonst 0. `Resources/TerrainContour.shader` legt Linien nur dort, wo Mitte und beide
  Nachbarn sichtbares Gelände sind und der ferne Nachbar um mehr als die Schwelle hinter der Verlängerung der nahen
  Fläche liegt (mindestens `contourMinStep`), an der Silhouette vor Himmel oder fernem Hintergrund und an Knicken der
  Facettennormalen, die aus der Maskentiefe gerechnet werden (#273); die Linie sitzt auf der nahen Seite. Technik,
  Figuren, Pflanzen und Wasser stehen nie in dieser Maske, bekommen also keine Geländelinie und erzeugen keine auf dem
  Gelände dahinter. Wasser und Effekte werden danach gezeichnet und liegen über den Linien.
- **Technikkonturen (#274):** Zweite Maske aus dem Pass `LightMode = PHInkMask`, den nur `FieldFinishWorn.shader`
  und `FieldFinishStation.shader` (abschaltbar über `stationInk`) haben;
  Pass 1 von `TerrainContour.shader` zeichnet Silhouetten (innen am Objekt), Tiefenstufen zwischen Bauteilen und Knicke
  aus `_CameraNormalsTexture` (`ConfigureInput(Normal)` nur, solange die Tusche an ist). Jede Linienart wird nur
  eingereiht, wenn sie eingeschaltet ist (`ShaderLook.ContoursActive`, `ShaderLook.InkActive`; Zähler
  `ShaderLookFeature.Enqueued`/`InkEnqueued`).
- **Panel:** `UI/ShaderPanel` (`FieldMenu.Shader = 19`, Untermenü der Einstellungen wie der Charakterbildschirm). Die
  Spielzeit läuft weiter, das Werkzeug bleibt sichtbar, Eingaben gehen an das Menü. Texte in `UI/LocalizationLook`.
- **Vom Preset zum Projektstandard:** Look im Spiel übernehmen, Play Mode beenden, dann
  **Planet Harvest → Grafik → Shader-Look: übernommene Werte als Projektstandard** (`ShaderLookSetup.AdoptApplied`)
  schreibt ihn nach `Resources/ShaderLook.asset`; dieses Asset einchecken.
- **Abnahmebilder:** `Editor/ShaderLookShots` (Spielerkamera mit Hand und Werkzeug, feste Ansichten `Views`, Stufen
  `vorher`/`nachher`/`ohne_konturen`/`ohne_tusche`/`ohne_verschleiss`, Testgrube mit Tunnel über Chunkgrenzen: `Dig`,
  Technikreihe neben dem Elevator über den echten `Spawn`-Weg: `Exhibit`/`ClearExhibit`). Bilder in
  `Docs/Art/ShaderLook/Aufnahmen` und `Docs/Art/Stahlflut/Runde2`.

## Weitere Entwicklungsrichtung

## Systemgrenzen

| Bereich | Verantwortung und Schnittstellen |
| --- | --- |
| Core | Einheiten, IDs, Lebenszyklus; keine Abhängigkeit von UI |
| Player | Input-Actions, Bewegung und Kamera; nutzt austauschbare Gravitation |
| Planets | Seed, Radius, Biome, radiales Gravitationsfeld |
| Voxel | Chunk-Koordinaten, Dichtefeld, Materialanteile, Meshing, Dirty-Queue |
| Mining | Werkzeugabfrage, Dichteänderung, tatsächliches entnommenes Volumen |
| Logistics | Stufenkapseln, Transport und Orbitalkanone |
| Economy | Preise, Transaktionen, Credits; keine Mesh-Abhängigkeit |
| Progression | Freischaltungen und Upgrades über Konfigurationsdaten |
| UI/Audio/Art | Darstellung von Zuständen und Ereignissen |
| ScriptableObjects | Unveränderliche Definitionen für Material, Werkzeug und Planet |

Konkrete Interfaces erst bei Implementierung einführen, etwa ITerrainEditor und IMaterialStorage. Vorhanden:
`IPlacementGround` (Planets/Placement) für Bodenproben der Platzierung.
`IGravityProvider` existiert seit dem Raumstation-Hub (`Planets/IGravityProvider.cs`): `PlanetGravity` (radial),
`Construction/DeckGravity` (im Spiel die Planetenquelle `RadialPlayer.HomeGravity`: radial, über Decks und der Kanonenplattform
senkrecht zum Deck, weich überblendet durch das reine `DeckField`, #567) und `Station/StationGravity` (Deck der umlaufenden Station, liefert Trägergeschwindigkeit und -drehung); `RadialPlayer`
läuft relativ zu diesem Bezugssystem. Runtime-Assemblies dürfen nicht von Editor/Test-Assemblies
abhängen. Fachliche asmdefs ergänzen, sobald wirklicher Code und Abhängigkeiten existieren.

## Terrain

Geplant ist ein planetlokales, in Chunks unterteiltes skalares Dichtefeld mit Materialdaten.
Marching Cubes zunächst gegen Alternativen prototypisieren. Kein GameObject pro Voxel.
Geteilte Rand-Samples oder Halo-Zellen sichern identische Chunk-Grenzen.
Mining verändert Dichte, markiert betroffene Nachbarchunks und erzeugt genau eine
Materialbuchung aus dem tatsächlich entnommenen Volumen. Wiederholtes Bohren in Luft
darf kein Material erzeugen. Materialdichte und m³/kg explizit unterscheiden.

CPU-Daten, Mesh und Collider getrennt verwalten. Meshing bei Bedarf über Jobs/Burst,
nach Messung; Unity-Objekte nur im zulässigen Thread aktualisieren.
Chunk-Größe und aktive Reichweite anhand eines dokumentierten PC-Benchmarks festlegen.
LOD-Übergänge und Kollisionsaktualisierungen sind eigene Akzeptanzpunkte.

## Bewegung und Gravitation

Richtung zum Planetenzentrum bestimmt unten, Kamera und Controller verwenden lokales oben.
Nahe dem Zentrum muss der Nullvektor behandelt werden. Zunächst ein aktiver Planet;
Wechsel mehrerer Gravitationsfelder später ausdrücklich entwerfen.

## Daten und Speicherung

Versioniertes Save-Schema: Welt-Seed + Generatorversion + Chunk-Deltas + Inventare +
Container + Wirtschaft/Upgrades. Stabile Material-IDs, keine Scene-Objekt-Referenzen.
Atomisches Schreiben mit Sicherung und Migration; Änderungen am Generator dürfen alte
Saves nicht still verändern. Determinismus, Chunk-Ränder, Masse/Volumen und Roundtrips testen.
Aktuell Spielstand v37 (`ExpeditionSnapshot.CurrentVersion`; v37: kein neues Feld, trennt Crews mit unterschiedlich großen Rahmen der Konstruktionen, #568; v36: kein neues Feld, trennt Stände und Crews mit Möbeln, Türen, Tor und Fenster von älteren Builds, #548; v35: `BuildSiteSnapshot.kind` für die Rahmen der Konstruktionen, der Schritt 34 → 35 bewegt nichts, #525; v34: kein neues Feld, trennt Stände und Crews mit Sortierer-Modi und Meeresgrund von älteren Builds; beim Laden eines älteren Stands räumt `EarthMining.ClearSeabedUnderOldEquipment` einmal die Meerespflanzen um Masten und Roboter, #517; v33: zwölf Stufen, Meeresvorschuss, Lizenzen, siehe „Kampagne in zwölf Stufen“; auch Kennung im Koop-Handshake und in der Steam-Lobby;
v22 Wasserkörper, v23 Crew mit vier Plätzen, siehe „Koop mit bis zu vier Spielern“, v24 verknüpfte Logistik, siehe
„Verknüpfte Logistik“, v31 Orbitalkanone, siehe „Orbitalkanone“, v32 Pflanzen (`flora`, `plantBiomass`) und Grabungsstätten
(`excavated`), siehe „Wildnis“ und „Bauwerke und Grabungsstätten“; `plants` entfällt dabei): seit v17 Werkzeugstufen,
gestufte Fähigkeiten (Uplink, Seitenschub, Schubdüsen, Erzfach, Erzpeilung) und Fahrzeugstufen samt Arbeitsebene; v18
ergänzt Baufelder, Rastergebäude, Frachtkapseln, Strahlstufen, weitere Roboterflotten, Fertigungsaufträge und Drohnen
(Abschnitt „Baumodus, Gebäude und Logistik“); v19 ergänzt Hotbar-Verknüpfungen, Konstruktionsteile, Gebäude auf Decks
und den Platz laufender Werkstattaufträge (Abschnitt „Baupanel, Werkstatt und Konstruktion“); v20 macht Strahlstufe und
Lizenz 3 (Mk IV, Schwebeknoten) gültig, ohne Daten zu ändern (Abschnitt „Schwebeknoten Mk IV“); v21 speichert Roboter mit
Zonenadresse, Schale und Standplatz statt Quader (#205). Ältere Stände werden migriert, sofern ihre Weltkennung noch passt;
mit Generator 8 (#200) und erneut mit Generator 9 und Weltversion 4 (#405) passt keine ältere Küstenwelt mehr.

## Schwebeknoten Mk IV (Stand 05.12.2026, Spielstand v20)

- **Stufe:** `BeamTiers.MkIV = 3` (angehängt, Save- und Netzformat), 40 m³ je Takt, Reichweite und Port-Reichweite 20 m,
  Lizenz 40 000 Cr (#197); der Schwebeknoten kostet 2 560 Cr, ein schwebender Trichter 1 920 (#566). `BeamTiers.Hovers(tier)`
  kennzeichnet schwebende Stufen.
- **Schweben:** `BeamNetwork.FixedTick` überspringt schwebende Knoten (kein Absinken, kein Fundament). Gespeichert wird wie
  bei jedem Knoten der Ankerpunkt (`nodes`), die Drehung und die Stufe (`chain.tiers`); kein neues Feld.
- **Bauen:** `Plan`, `PlanMove` und `PlanInsert` prüfen Mk-IV-Knoten mit `HoverPlacement` (kein Fels am Anker und am
  Strahlkern, Sichtlinie, `BeamTiers.HoverProblem`: höchstens 12 m über `BuildGround`) und werten sie im Luftmodus mit
  derselben Kettenregel (`ChainRule`/`NodeRule`, Bauhöhe, Mastlimit). Der Host leitet den Luftmodus aus der Stufe ab;
  der Gast sendet die Stufe wie bisher in `contact.x`. Mk IV ist eine eigene Mastart (#565): Die Lizenz hebt keinen stehenden
  Knoten an, nur die Karte `hovernode` baut sie (`BeamNetwork.ChooseHover`); Trichter, Mast und Strecke bleiben bei Mk III. Vom Gast
  zählt nur, ob er Mk IV verlangt; sonst baut der Host in der Lizenzstufe. Schwebehöhe: `BuildPlanner.HoverHeight` (Bild↑/↓ 4 m,
  Shift + Mausrad 1 m).
- **Modelle:** `GameModel.HoverNode`/`HoverHopper` (`Tools/Blender/logistics/models_hover_node.py`, LOD0–2 über
  `Schale_LOD0..2`, Teile `Ring`, `Strahlkern`, `Feld`). Ein Stufenwechsel auf oder von Mk IV baut die Knotenmodelle neu,
  auch beim Gast (`HoveringMask` im Replikvergleich).

## Wasser, Unterwasser und Pumpen (Stand 08.12.2026, Spielstand v22)

Ältere Abschnitte nennen noch `PumpStation`, `WaterPump` und ein festes Meer; maßgeblich ist dieser Abschnitt (#208–#218).

- **Reservoir und Pegel:** `Logistics/WaterWorks` hält je Wasserkörper (Reihenfolge von `EarthPlanetField.Lakes`) das
  entnommene Volumen; das ist der einzige gespeicherte Wasserzustand (`waterWorks.drawn[]`). `Planets/WaterBasins`
  berechnet beim Laden je Becken eine Volumen-Pegel-Kurve aus der gebackenen Oberfläche, `Planets/WaterLevels` macht
  daraus Logikpegel (Regeln) und geglätteten Anzeigepegel (Bild, Schwimmen). `EarthLandscape.TryWaterDepth` bleibt die
  einzige Wasserabfrage. Keine Fluidsimulation.
- **Pumpen:** Rastergebäude in `BuildingCatalog` (Uferpumpe, Schwimmpumpe, Saugturm, Kugeltank; Pumpwerk als Faktor).
  `Buildings/PumpRules` (Rate, Status, Übergabe) und `Buildings/WaterIntake` (Reichweite, Saughöhe, Mindesttiefe) sind
  reine Logik; `BuildingRegistry.StepPumps` läuft nur beim Host. Der Tank ist der Gebäudeinhalt und damit Teil der
  Materialbilanz; `WaterSource` speist Strahlketten. Der Gast leitet Status und Bewegung aus dem synchronisierten Zustand ab.
- **Wellen:** `Planets/WaterWaves` ist die einzige Quelle (vier Sinuswellen entlang der Radialen). `Art/Shaders/WaterWaves.hlsl`
  rechnet dasselbe mit Globals, die `EarthLandscape` setzt (`_PH_WaveVectors`, `_PH_WaveAmplitudes`, `_PH_WaterTime`).
  Wer eine Seite ändert, ändert beide.
- **Oberfläche:** `Resources/LakeWater.shader`, ein Material je Körper, Rauschen aus `Art/WaterTextures` (Laufzeit-Textur),
  Störringe aus `Art/WaterRipples` (Ringpuffer mit acht Einträgen, ohne Allokation).
- **Schale (#556):** `Planets/WaterShell` hält 8 m Ufer und 6 m unter dem Grund bis zum aktuellen Logikpegel fest, solange dort
  Wasser steht. Jeder Abbauweg fragt `EarthMining.IsKept` (Fundamente + Schale) über sein `CellGate`; `IsFoundation` allein gilt
  nur für Anker und `ProtectedSolidCells`. Grabungsstätten sind ausgenommen. Berechnet im Hintergrund beim Laden, nie gespeichert.
  Unter der Schale ist es trocken (`WaterShell.Dry`, #557): Die Antwort hängt nur vom Ort ab, nie vom Dach über dem Auge.
- **Unterwasser:** `Art/UnderwaterState` (rein) bestimmt Körper, Tauchtiefe und Blend der Linse. Unter der Wasserlinie ist
  alles Wasser außer dem Fels selbst (`WaterReach.Open`, #552) und allem unter der Schale (#557); die Szene fragt nur über `EarthLandscape.Underwater` und
  `TryWaterDepth`, damit Bild, Schwimmen und Klang gleich urteilen. Der Dunst der Luft bekommt unter Wasser die Dichte 0
  (`PlanetAtmosphere.SetSubmerged`); `RenderSettings.fog` wird nie geschaltet (#553). `Art/UnderwaterView`
  (an der Kamera, läuft nach allem, was die Kamera setzt) steuert Volume, Schwebeteilchen und Tiefpass, zählt Ein- und Auftauchen (`Splashes`) und setzt
  `UnderwaterFeature.Blend`; das Rauschen unter Wasser ist ein Bett der Umgebungsmischung (`Audio/AmbienceSound`, #537), der Pass
  (`Resources/Underwater.shader`) wird nur bei Blend > 0 eingereiht. Den Renderer-Eintrag setzt ausschließlich
  `Editor/UnderwaterFeatureSetup`.
- **Modelle und Bewegung:** `Tools/Blender/pumpen` erzeugt die fünf Modelle mit Manifest; `Buildings/PumpRig` bewegt
  die benannten Teile aus dem Gebäudezustand (kein Animator, keine Netzdaten). Geometriewerte stehen im Manifest und
  in `PumpRig.GeometryOf`; `PumpRigTests` hält beide gleich.

## Szenen und Zusammenarbeit

Build-Szenen: `PlanetHarvest_Boot` (zuerst; startet Steam, wertet die Lobby-Startargumente aus und lädt den Planeten
mit Titel), `PlanetHarvest_Earth` (einzige Spielszene, zeigt auch den Titel) und `PlanetHarvest_Lobby` (Lobbyraum,
erzeugt von `Editor/LobbySceneBuilder`, nie von Hand neu speichern). Szeneigentümer pro Aufgabe abstimmen.

## Startbildschirm und Spielstand-Plätze (Stand 19.12.2026, Spielstand v26 unverändert)

Entscheidung #260.

- **Plätze (`Core/SaveSlots`, statisch):** vier Plätze, je eine Speicher- und eine Autosave-Datei im Speicherordner
  (`SaveSlots.Folder`; Tests setzen `FolderOverride`). Platz 0 trägt die Dateinamen von vor den Plätzen. `Active` ist
  der Platz der laufenden Expedition; `ExpeditionCrew.SavePath`/`AutoPath`, F5, F9 und der Autosave folgen ihm.
  `Describe` liest die Übersicht (`SlotInfo`) aus dem neueren der beiden Stände und wirft nie: unlesbare Dateien zeigen
  als beschädigt, Stände neuerer Versionen als nicht ladbar. Kein Zusatzformat, keine Schemaänderung.
- **Titel (`UI/TitleScreen`, erzeugt von `GameMenus`):** Seiten Hauptmenü, Plätze (auch als Platzwahl für die
  Steam-Lobby) und Info, dazu die Löschfrage. `Play(slot)` wählt den Platz und schließt das Menü (leer) oder lädt
  vorher (`Crew.Load`, ein Fehler bleibt mit Grund im Titel). `EarthMining.TitleOpen` gilt auch hinter den
  Einstellungen, die aus dem Titel geöffnet wurden (`CloseMenu` führt dann zurück in den Titel); solange ruht die
  Solowelt, F5/F9 und Autosave sind aus, Esc gehört dem Titel.
- **Schau (`UI/TitleShow`):** leiht die Spielerkamera wie die Finale-Szene, findet den Boden per Raycast gegen den
  Planeten (wartet bis zu 3 s auf das Gelände, der Titel blendet erst danach auf) und bewegt Aliens, Strahl,
  Erzbrocken, Drohne und Kamera aus der ungebremsten Zeit, ohne Allokationen pro Frame. Sie baut nichts ab und bucht
  nichts; „oben“ ist überall die Richtung vom Planetenzentrum weg.
- **Zurück zum Titel:** `ExpeditionCrew.LeaveToTitle` (Pausemenü, Abspann) sichert in den Autosave des Platzes, beendet
  die Sitzung und lädt die Planetenszene mit Titel neu. Der Titel steht dadurch immer auf einer unberührten Welt.
- **Lobby:** `LobbyRoom` aktiviert an der Startkonsole nur die Wahl, die zum Platz passt (leer: neu, belegt: laden).

## Spielbare Charaktere und Pixelgesicht (Stand 19.12.2026, Spielstand v26 unverändert)

Entscheidung #261. Rein kosmetisch: Keine Figur spielt sich anders, nichts davon berührt Abbau, Buchhaltung oder Weltstand.

- **Modelle (seit 29.12.2026, #572–#574):** Formen aus `Tools/Blender/figur_neu` (`wesen.py` Maße, `panzer.py` Platten, `spiel.py`
  Reduktion und Texturen), Clips und Export aus `Tools/Blender/charaktere` (`char_kit.py`, `char_anims.py`, `build_characters.py`,
  `--clipcheck`). Ein gemeinsames Skelett (dazu `Knee_*`, `Fingers_*`, `Thumb_*`, Sockel `ToolSocket`, `HelmetSocket`, `BackpackSocket`), je Figur ein Skinned Mesh mit LOD0–2 und den
  Materialplätzen `PH_finish` (`MAT_CharacterSuit_<Name>`, Shader `SH_CharacterSuit` mit gebackener Farbe und Relief), `PH_glow_lamp`, `PH_visor`, `PH_pack`, `PH_glass`. UV0 trägt
  Visierkoordinaten bzw. Rucksackcodes (Brocken: y = 0, x = Index; Anzeige: y = 1, x = Segment).
- **Import (`Editor/CharacterModelImport`, `Editor/CharacterAssetBuilder`):** Generic-Rig, Clips mit Loop-Angaben aus
  `Tools/Blender/charaktere/manifest/*.json`, LODGroup. Der Builder legt `MAT_CharacterVisor` (`SH_PixelFace`),
  `MAT_CharacterPack`, `MAT_CharacterGlass`, den Controller `AC_PlayerCharacter` (Basis: 2D-Bewegung, Sprung/Fall/Landung,
  Jubel, über `Mode` Schwimmen und Fahren; Oberkörper mit Maske: Halten, Bohren, Gesten inkl. Winken) mit Override je Figur, die Prefabs `PF_PlayerCharacter_<Name>` und
  `PF_CharacterPreview`, die `CharacterDefinition`-Assets und den `CharacterCatalog` an; die `ModelLibrary` verweist darauf.
- **Laufzeit (`Characters/`):** `PixelFace` (16 × 10, Format `F1.16.10.<Palette>.<160 Hex-Ziffern>`, höchstens 15 Farben,
  vollständig geprüft beim Lesen), `FaceTemplates` (zwölf Vorlagen, Standardgesichter der fünf Figuren), `CharacterLook`
  (`L1|Figur|Gesicht`), `CharacterProfile` (Aussehen + acht Gesichter, atomar mit `.bak`, defekte Einträge fallen einzeln
  weg), `PackDisplay` (Füllstand und Brockenfarben nach größtem Rest), `CharacterRig` (Gesichtstextur Point/ohne Mips über
  MaterialPropertyBlock, nur bei Änderung neu geschrieben; Werkzeug am `ToolSocket` aus `FieldEquipment.HandModel`;
  Animator-Parameter aus beobachteten Posen; glättet 10-Hz-Posen), `CharacterAvatar` (Wurzel = Kapselmitte, Figur darunter,
  Tausch nur des Kinds), `CharacterPreview` (Bühne bei y = 6500, eigene Kamera nur bei geöffnetem Bildschirm).
- **Netz:** Paket `look` (Gast → Host: eigenes Aussehen; Host → alle: Platz + Aussehen), nur beim Beitritt und bei
  „Übernehmen“, höchstens alle 0,25 s je Mitglied angenommen. Der Host prüft mit `CharacterLook.TryDecode` und ordnet das
  Aussehen dem Platz des Absenders zu, ein Gast kann also nur sein eigenes ändern. Beim Verlassen fällt der Platz auf das
  Standardaussehen zurück. Posen tragen `act` (Bits 0–3: Werkzeug in der Hand, arbeitet, schwimmt, fährt; Bits 4–5 die
  letzte Geste Interact/Deliver/Wave, Bits 6–8 ein Zähler, der bei jeder neuen Geste weiterspringt; der Empfänger spielt
  sie, wenn sich der Zähler ändert, der erste gesehene Wert gleicht nur ab), `MinerSnapshot.act` nur im Netz;
  Werkzeug und Rucksackfüllung kommen aus dem bestehenden Zustand. Der Lobbyraum hängt das Aussehen alle 2 s an Pose bzw.
  Liste.
- **UI (`UI/CharacterScreen`, `FieldMenu.Character`):** nur am Kleiderspind im Quartier der Raumstation erreichbar
  (Anker `ST_Wardrobe`, `StationLayout.AtWardrobe`, `EarthMining.AtWardrobe`, #561), im Titel und Inventar nicht mehr. Bearbeitet wird ein Entwurf; erst „Übernehmen“ schreibt
  das Profil und löst `CharacterProfile.LookChanged` aus (Crew, Inventarvorschau).
- **Eigene Figur:** Der lokale Spieler bleibt in der Ego-Sicht ohne eigenen Körper (Werkzeug wie bisher über
  `FieldEquipment`); andere sehen die ganze Figur. Titel-Schau, Lobby, Crew-Avatare und Inventarvorschau nutzen die Figuren;
  ohne gebauten Katalog fällt alles auf das alte Alien zurück.

## Koop mit bis zu vier Spielern, Steam und Lobby (Stand 11.12.2026, Spielstand v23)

Entscheidungen #220–#230. Host-autoritativ wie bisher: Gäste senden nur Absichten, der Host prüft sie mit denselben
reinen Funktionen und sendet den Zustand (10 Hz) und beim Beitritt den vollständigen Weltstand.

- **Transport (`Net/ICrewTransport`):** Peer-Kennungen (Host sieht Gäste ab 1, Gast sieht den Host als 0), ganze
  JSON-Frames, zuverlässig und geordnet. `TcpCrewTransport` (LAN, Tests, Port 24781, bis 3 Gäste, B-03-Gegendruck je
  Link) und `SteamCrewTransport` (SteamNetworkingSockets P2P zum Lobbybesitzer, Relay als Rückfall, Teilung großer
  Frames über `FrameFragments` in 256-KB-Teile). `RemoteIdOf` liefert bei Steam die SteamID des Gegenübers.
- **Crew (`Core/CrewRoster`, rein; `Core/CrewMember`):** Platz 0 Host, 1–3 Gäste. `ExpeditionCrew` hält je Platz
  Rucksack, Werkzeuge, Stufen, Verbrauchsgüter, Hotbar, Uplink, Pose, Epoche und Avatar (Alien mit Namensschild,
  `Art/CrewAvatar`, `Art/CrewNameTag`). Absichten tragen das Mitglied (`HandleIntent(member, packet)`); Hinweise gehen
  gezielt an ein Mitglied (`NoticeTo(seat, …)`) oder an alle (`NoticeGuests`). Getrennte Mitglieder behalten ihren Platz.
- **Spielstand v23:** `MinerSnapshot` mit `seat`, `id`, `name`, `online`; `guests[]` statt `guest`. Die Bilanz zählt
  alle Rucksäcke, auch die abwesender Mitglieder. Migration 22 → 23 macht den alten Gast zu Platz 1 ohne Kennung.
- **Pflanzen und Grabungen (v32, #395, #406):** `flora` reist nur im Vollzustand, danach nennt `CrewPacket.felled` die neu gefällten
  Pflanzen. `excavated` kommt nur nach einer Änderung mit (`excavatedSent`). `site` ist eine einmalige Nachricht des Hosts für Animation,
  Klang und Text. Der Gast sendet beim Roden `plant` mit seinem Zielstrahl, der Host schneidet mit eigener Uhr (`CrewMember.PlantCuts`).
- **Steam (`Net/SteamService`, `SteamLobby`):** Steamworks.NET `2025.165.0`, App-ID nur in `SteamService.AppId` (480,
  Test-App). Kein Start im Batchmodus. Freundeslobby für 4 mit `game`, `version`, `state`; Einladung über das Overlay,
  Beitritt über `GameLobbyJoinRequested_t` oder `+connect_lobby`. `Editor/SteamBuildStep` legt `steam_appid.txt` neben
  die EXE; `steam_api64.dll` kommt als Plugin des Pakets in den Build.
- **Sitzung (`Net/CrewSession`, statisch):** besitzt Transport und Steam-Lobby über Szenenwechsel. Phasen: verbinden →
  Lobbyraum (die Sitzung tickt den Transport) → Laden (niemand tickt) → Spiel (`ExpeditionCrew.Start` übernimmt mit
  `CrewSession.Adopt`; Handshake-Frist 60 s). Fehler beenden die Sitzung und führen mit Hinweis zum Titel.
- **Lobbyraum (`Net/LobbyRoom`):** Raum aus Laufzeit-Teilen mit Kollidern, `Planets/FlatGravity` (unten = Raum-Unterseite,
  über `RadialPlayer.Gravity`), Startkonsole (Host: E → „Neue Expedition“ / „Spielstand laden“), vier Startfelder,
  Mitspieler als Aliens mit Steam-Namen. Protokoll: `lobby_pose` (Gast → Host), `lobby_roster` (Host → Gast, mit `self`),
  `lobby_start`, `lobby_reject` (andere Version über LAN). Die Crew ignoriert `lobby_*`; nur ein Gast in der
  Handshake-Phase bekommt einmal `lobby_start` (Spätbeitritt).
- **Testweg ohne Steam:** `-harvestLobbyHost` / `-harvestLobbyJoin <ip>` laufen denselben Lobbyfluss über TCP;
  `-harvestHost` / `-harvestJoin` und das Adressfeld im Crew-Menü bleiben. `-harvestPort <n>` ersetzt für
  `-harvestHost`/`-harvestJoin` den Standardport 24781 (Tests nutzen eigene Ports, #231). `ExpeditionCrew.GuestCount`
  zählt die verbundenen Gäste.

## Verknüpfte Logistik (Stand 12.12.2026, Spielstand v24)

Logistik verbindet sich nicht mehr über Nähe, sondern über ausdrückliche Verknüpfungen (ENTSCHEIDUNGEN.md #233–#242).
Die Kettenlogik (`Logistics/BeamChain`, Stufen Mk I–IV) ist unverändert; neu sind die beiden Enden einer `BeamLine`.

- **Verknüpfungen:** Jede Kette führt `Feeders` (`BeamLinkRef`: `BeamDevice` Gebäude/Roboterkiste, Kennung, Auslass;
  höchstens 8) und genau ein Ziel (`Port` oder `EndpointId`). Die Regeln sind rein in `Logistics/BeamLinks`
  (Reichweite, Medium, Limits, Kreisläufe über `IBeamLinkGraph`) und gelten gleich für Vorschau, Host und Gast.
  **Nichts verknüpft sich von selbst (#354, widerruft #234):** Quelle und Ziel entstehen nur durch einen Klick mit dem
  Mastwerkzeug oder im Verknüpfen-Modus (`Mining/EarthMiningLinks`, `UI/LinkHud`); `PruneFeeders` löst nur, was außer
  Reichweite gerät. Gast-Absichten `link_feed`, `link_unfeed`, `link_target`, `link_clear`, dazu `build` (mit Teil und
  Quelle) und `beam_end`.
- **Mastketten (#353–#357, Spielstand v30):** `BeamLine.MastStart` = Knoten 0 ist ein Mast; `IsFunnel(node)` unterscheidet
  ihn vom Trichter, `Masts`/`MastNumber` zählen wie der Spieler (`MastCount` bleibt der letzte Knotenindex). Der Puffer
  `BeamChain.Hopper` ist dann der unsichtbare Zwischenspeicher des ersten Masts. Reine Bauregeln in `Logistics/BeamBuild`
  (`BeamPart` Trichter/Mast, `StartsChain`, `ChainLimit`/`ChainsFull`: nur Ketten mit Ziel zählen, `MediumOpen`: das Medium
  einer leeren, unverbundenen Kette legt die erste Quelle oder das erste Ziel fest). Eine Kette aus einem einzigen Mast liefert
  über `BeamChain.Direct`/`HandOver` ohne Segment direkt ans Ziel. Trichter nehmen nur Handeinwurf und Fahrzeugladung; an
  eine Trichterkette lässt sich keine neue Quelle hängen, alte behalten ihre. Masten haben keinen Blocker: Der erste Mast
  einer neuen Kette prüft deshalb `NodeStandsAt` (kein stehender Knoten näher als der halbe Mastabstand), einzeln und als Strecke. Bauen: `EarthMining.BuildBeam` (solo, Host,
  Gast), `EndBeamLine`, `SelectBeamLine`; Werkzeug `Mining/BuildPlannerBeams` (partial `BuildPlanner`: `ChooseSource`,
  `ChooseTarget`, `ContinueChain`, `EndChain`, `Click` sagt, was der Klick tut) mit Lichtmarken aus `BeamToolMarks`.
- **Quellen und Ziele:** Quellen sind `IBeamSource` mit Auslassnummer (Pufferlager, Zusammenführer, Sortierer-Auslässe
  A/B/C, Drohnenempfänger, Pumpen, Kugeltanks, Roboterkisten), Ziele `IBeamEndpoint` (Ports, Wasseranschluss, Lager,
  Zusammenführer, Sortierer, Drohnensender, Kugeltanks). Gebäude: `Buildings/BuildingEndpoint`, `BufferSource`.
- **Roboterkiste:** `Machines/RobotBox` (rein: Platz am Zonenrand, Versetzregel, Kennung je Roboter) und
  `RobotBoxSource`. Der Kisteninhalt ist der Robotertrichter, also keine neue Bilanzzeile; Roboter laden nur dort ab.
- **Zusammenführer / Sortierer:** `Buildings/MergerRules`, `SorterRules` (16 Zahlen in `BuildingSnapshot.config`:
  je Auslass Modus, Maske, Gewicht; dann Höchstmenge und Blockadeverhalten je Auslass, „Auftragsmaterial zuerst“; 9 Zahlen
  aus älteren Ständen hebt `SorterRules.Lift`). Wer darf, entscheidet `SorterSplit` (Laufzeit, nicht gespeichert): Defizit bei
  Anteil, Vorrang nach Rang, Platz am Ziel, Überlauf erst, wenn niemand sonst fragt oder der Warteraum fast voll ist (#299).
  Zusammenführer: 18 Zahlen, Eingänge nach fester Kettenkennung, Zuteilung in `InletSplit` nur bei Platzmangel.
  Fensterteile `UI/SorterScreen` (Absicht `building_sorter`) und `UI/MergerPart` (Absicht `building_config`).
- **Gemessene Raten (#300):** `PortFlow` zählt je Ein- und Ausgang in Sekundenfächern; `Rate` ist der Mittelwert der letzten
  zehn vollen Sekunden (nur Host und Solo). `IBeamSource.Rate` speist die Stufenempfehlung der Streckenvorschau (`BeamTiers.TierFor`).
- **Logistikmodus und Statistik (#301–#303):** `Logistics/LogisticsStats` (rein) beurteilt jede Kette (`LineState`, sieben Zustände
  mit Farbe und Symbol), fasst Ketten über Union-Find zu Netzen (Knotenmast, gemeinsames Gebäude oder gemeinsame Quelle, nie
  die Kanone), summiert Netze und Gesamtwerte und führt die Problemliste (höchstens 64). `Mining/EarthMiningLogistics` füllt sie
  einmal je Sekunde aus `BeamNetwork.Status`, Gebäuden und Robotern und misst Abbau und Orbitlieferung über zehn Sekunden.
  Im Modus färbt `BeamNetwork.ShowStates` die Strahlen in `RefreshLook`, `Mining/LogisticsOverlay` setzt gepoolte Tafeln
  (kleine Welt-Canvases) an die nächsten Ketten. `UI/LogisticsScreen` ist `FieldMenu.Logistics` (20). Gäste bekommen Zustände,
  Raten und Summen des Hosts als Text (`CrewPacket.logisticsStats`, `LogisticsStats.Format/Apply`); nicht im Spielstand.
  `ChainCarries` ist der Materialweg, `NoticeJams` meldet Zustandswechsel zu Rückstau oder Unterbrechung (#304).
- **Weltkarte (#359, #360):** `UI/LogisticsScreen` zeigt statt der Listen den Planeten als Globus. `Art/PlanetGlobe` baut beim
  Öffnen eine Momentaufnahme (Würfelkugel, 6 × 96² Felder, über mehrere Bilder verteilt; reine Mathematik in `GlobeMath`):
  Höhe aus `EarthPlanetField.SurfaceRadius`, Abbau aus `PlanetFarShell.ShownRadius` bzw. `VoxelPlanet.TryGround` in Chunks mit
  Abbau, Farbe nach Biom (Tabelle passend zu `EarthTerrain.shader`), Tiefe und Wasserstand. `UI/WorldMapView` hält Bühne,
  Kamera (nur bei offener Karte) und Textur und liest Maus und Gamepad; `WorldMapLines` baut alle Ketten als ein Band-Mesh
  (Shader `Resources/GlobeLines`: Zustandsfarbe, Breite nach Auslastung, laufende Striche), `WorldMapMarkers` setzt gepoolte
  Symbole für Gebäude, Roboter, Fahrzeuge, Kanone und Crew (Zustandsfarbe aus `DeviceStatus`, Gruppen beim Herauszoomen),
  `WorldMapCard` ist die Karte unter dem Zeiger. `EarthMining.ShowOnMap` (`MapFocus`, `MapFocusRevision`) dreht den Globus auf
  ein Gerät, `ToggleMap` öffnet die Karte mit M. Die Karte zeigt kleine Gruben erst ab 1,5 m Tiefe; Tunnel sieht man nicht.
- **Wasser:** Ketten sind bei ihrem Start fest Wasser- oder Feststoffkette (`BeamLine.Water`). Wasser endet an einem
  Kugeltank oder am Wasseranschluss `SE_WaterPort` der Kanone (`SpaceElevatorRig.UseWaterPort`, Index = Programmplatz
  des Wassers); dort füllt es die Kapsel einer Wasserstufe, sonst wird es sofort verkauft (#366).
- **Drohnenstationen:** `Buildings/CourierRules` (rein: Einstellungen, Flugbahn, Phasen Laden/Hin/Entladen/Zurück,
  Platzreservierung beim Empfänger) und `CourierViews` (Darstellung, gepoolt). Kurierladungen sind eine eigene
  Bilanzzeile (`BuildingsSnapshot.couriers`). Seit #639 sind beide Stationen offene Landedecks ohne Gehäuse: **eine
  Drohne je Deck** (`DeckFree`; wer ankommt, wartet in einer Säule über dem Deck, `HoldMetres` je Drohne davor), Laden und
  Entladen dauern 5 s (`DockSeconds`). Was am Deck geschieht, folgt allein aus Phase und Fortschritt
  (`Buildings/CourierDock`, rein: Klammern zu → Arm kuppelt → Kiste füllt bzw. leert sich → Arm ab → Klammern auf), also
  ohne neues Feld in Spielstand oder Netz. `CourierViews` zeigt die Kiste die ganze Runde in der Klaue mit Füllstand im
  Schauglas, setzt weich auf (`CourierDock.Settle`) und stellt die Drohnen, die zu Hause sind, auf Deck und Wartepodeste
  (`Warte1`, `Warte2`; Plätze über `BuildingRegistry.SpotOf`). Sammeldrohnen sind davon unberührt. Fensterteil `UI/CourierScreen` am Sender oder über „Drohnenrouten“ im
  Ladestand, Absicht `building_courier`.
- **Modelle und Bewegung:** Blender-Bausatz `Tools/Blender/logistics` (`build_logistics.py -- l01_zusammenfuehrer …`,
  Manifeste in `logistics/manifest`, Import über `RobotModelImport`/`BuildingModelImport`). `Buildings/LogisticsRig`
  bewegt Trommel, Klappen, Wählkopf, Schieber, Landeklammern, Ladearm und Leuchtfeuer aus repliziertem Zustand
  (`BuildingRegistry.LogisticsInput`); `LogisticsRigTests` halten Manifest und C#-Geometrie gleich.
- **Spielstand v24:** Alle neuen Felder sind optional und werden in ihrer alten Bedeutung gelesen; der Schritt 23 → 24
  ändert keine Daten. Beim Laden übernehmen Ketten ohne `linked` einmalig die Quellen in Reichweite
  (`BeamNetwork.AdoptLegacyFeeders`), Roboter bekommen Kennung und Kistenplatz, Sortierer ohne Regeln senden alles an A,
  Wasser im alten Container wird geliefert, Ketten am Wasserport werden Wasserketten.

## Redesign der Gebäude, Fahrzeuge und Strahlgeräte (Stand 18.12.2026, Spielstand v25)

- **Bausätze:** `Tools/Blender/gebaeude` (`build_gebaeude.py -- g01_werkstatt … --out <ordner>`; Gebäude `g01`–`g19`,
  Strahlgeräte `s01`–`s05`) und `Tools/Blender/fahrzeuge` (`build_fahrzeug.py -- f01_hoverbike …`), Regeln wie Roboter
  und Pumpen: Z-up, Ursprung am Fuß, Ruhelage ohne Drehung, drei Detailstufen in einer FBX, AO im Alphakanal, Manifest je
  Modell. Gebaut wird immer in einen Ordner (`--out`), ins Projekt kopiert erst `--install` (#442). Manifeste liegen in `gebaeude/manifest`,
  `fahrzeuge/manifest`; die Gebäude mit `PumpRig` bzw. `LogisticsRig` behalten ihre Manifeste in `pumpen/manifest` und
  `logistics/manifest` (die Tests lesen dort `rig`). `RobotModelImport` liest alle Ordner. Dateinamen und GUIDs der
  Modelle bleiben, Grundflächen, Kollider, Anschlusspunkte und die vom Code gesuchten Teile ebenso.
- **Bewegung nach Tabelle (#248):** `Art/PartMotion` spielt eine `MoveSpec`-Tabelle ab (Teil, Art Spin/Turn/Slide/Sway/Bob/
  Swell/Pulse/Scroll/ScrollTurn/Roll, Achse, Ausschlag, Signal, Trägheit; `Name*` für nummerierte Teile mit Wellenphase), ohne Animator und ohne
  Allokation je Schritt. Tabellen erzeugt `Tools/Blender/fahrzeuge/manifest_to_cs.py <manifest> --rig R|B|D` aus dem
  Manifest; Teile, die `PumpRig`/`LogisticsRig` bewegen, lässt es aus.
  - Gebäude: `Buildings/BuildingMotions` + `BuildingRig` (Signale An, Arbeit, Tür, Tor, Fortschritt, Füllstand, Hin-und-her,
    für die Werkstatt dazu `CraneX`, `CraneZ`, `Hoist`, `Scan`, `Lift`, `Turn`, `Arm0`, `Arm1`).
    `BuildingRegistry.StepRigs/MovingInput` liefert sie neben `PumpRig` und `LogisticsRig`: Arbeit aus Inhaltsänderungen
    (repliziert), Pumpleistung, Bauaufträgen (Werkstatt), Drohnenverkehr (`DroneFleet.HangarTraffic`, Hangar), Reisen
    (Teleporter), Roboterbetrieb (Depot); Tür bei Spielern in der Nähe. Nähe- und Bildstufen wie bei den Pumpen.
  - Fahrzeuge: `Vehicles/VehicleMotions` + `VehicleRig` lesen Tempo, Lenkung, Gas, Bremse, Sprint aus der Bewegung des
    Körpers (beim Gast ohne neue Netzdaten), dazu Graben bei schweren Fahrzeugen (`Leans = false`, `VehicleBay.AnimateHeavy`).
    Füllstand und Entladen gelten für jedes Fahrzeug mit Laderaum (`VehicleBay.HoldWatch` liest beides aus dem replizierten Laderaum),
    `Charge`, `Discharge` und `Cooldown` für Puls und Biss, `Climb` für den Leviathan, `Walk`, `Shuffle`, `Pivot`, `Gait` für Läufer.
    Ketten und Räder laufen nach Weg je Seite (`WayL`, `WayR`, Spurweite `Table.TrackGauge`; `Scroll`, `ScrollTurn`, `Roll`), das
    Förderband des Baggers nach Grabzeit (`DigTime`, `VehicleMotions.BeltPitch`) (#446, #447). Tabellenzeilen können ihre Welle nach dem Weg zählen (`Pace.Way`), damit der Körper im Schritt wippt.
    Ausbaustufen blenden eigene Teile ein. Schwenken, Heben und Rad des Schaufelradbaggers bleiben bei `BucketWheelRig`.
  - Beine: `Vehicles/WalkerLegs` (#324) stellt `Bein<i>`–`Knie<i>`–`Fuss<i>` so, dass stehende Krallen (`Krallenpunkt<i>`) am Boden
    bleiben: beim Gehen, Seitwärtsgang, Drehen und Ducken. Gerade und ungerade Beine wechseln sich ab. Eingeschaltet über
    `VehicleMotions.Table.Stroke`/`StepHeight`; die Beine stehen deshalb nicht in der Tabelle.
  - Drohne: `Drones/DroneRig` (Flug, Tempo, Steigen, Last, angedockt, Arbeit, Schweißen) in Abbauflotte, Kurieren und Montage.
    `Weld` klappt den Schweißarm aus: beim Schweißen der Montage und beim Abbau, nie beim Kurier.
  - Strahlgeräte: `Logistics/BeamDeviceMotions` für Mast, Trichter, Schwebeknoten, Schwebetrichter (Signale verbunden,
    Fracht fließt, Trichterfüllung; nur nahe am Betrachter) und die Roboterkiste (`MiningRobotFleet.MoveBoxes`).
    `Ring` und `Strahlkern` bewegt weiter `BeamNetwork` selbst.
- **Geometrieprüfung:** gilt seit #441 für alle drei Kits und sperrt den Export, siehe „Neue Modelle, brechender Boden und Montage“.
- **Tests:** `BuildingRigTests`, `VehicleRigTests`, `DroneRigTests`, `BeamDeviceMotionTests` prüfen je Modell: jede
  Tabellenzeile findet ihr Teil in Ruhelage ohne Drehung, drei Detailstufen, und kein Teil verlässt beim Arbeiten das Modell.
  - Strahlköpfe: `Logistics/BeamHeadAim` dreht `Schwenkgabel` bzw. `Schwenkring` (Gieren, frei) und `Strahlkopf` (Neigen, ±60°) zum
    nächsten Knoten, am letzten Mast zum Ziel, am Knotenmast zum ersten Abgang seiner Regel; ohne Ziel Ruhelage. Reine Anzeige aus den
    Verknüpfungen; gerechnet wird nur, wenn sich etwas ändert oder ein Kopf noch dreht (`BeamNetwork.TurningHeads`).
- **Offen:** Kleine Teile (Hologramme) fehlen in den fernen Detailstufen.

## Bodenstruktur, Bildrate und Bodenproben (Stand 22.12.2026, Spielstand v29 unverändert)

Entscheidungen #308–#314, Messung `Docs/Reports/QA-022-Testwelt-Bildspitzen.md`.

- **Bodenstruktur:** `Art/TerrainTextures.Detail` ist eine zur Laufzeit erzeugte, kachelnde `Texture3D` (64³, Mipmaps;
  R Korn, G Klumpen, B weiche Flecken, A Höhe; jeder Kanal auf Mittel 0,5 normiert, damit die Helligkeit des Geländes
  gleich bleibt). `ShaderLook.Push` setzt sie als `_PH_TerrainDetail` und `_PH_Terrain` (x Körnung, y Relief,
  z 1/Kachel, w Kachel in m). `EarthTerrain.shader` fragt sie nur im Forward-Pass ab (`TerrainGrain`, zwei Maßstäbe,
  Mischung je Material); Tiefen-, Masken- und Schattenpässe kennen sie nicht. Körnung 0 oder keine gepushten Werte
  (Editor-Vorschau, Icon-Bake) ergibt das Bild ohne Struktur. Die Werte stehen als Gruppe `LookGroup.Terrain` (Reiter
  „Boden“) in `LookParams`; es sind damit acht Gruppen.
- **Bildrate:** `Core/FramePacing` übersetzt `GameSettings.frameLimit` (−1 VSync, 0 unbegrenzt, sonst Bilder je
  Sekunde) in `QualitySettings.vSyncCount` und `Application.targetFrameRate`; angewandt in `SettingsPanel.Apply`.
  `FramePacing.MeasureUnlimited` hebt die Grenze für Messungen auf.
- **Bodenproben:** `VoxelPlanet.EnsureLoadedAlong` lädt entlang eines Strahls nur bis zum ersten Boden und merkt
  Chunks außerhalb des Streaming-Radius für `HoldSeconds` (20 s) vor; `UnloadFar` lässt sie so lange stehen. Alle
  Sofort-Ladewege (`BuildPending`, `EnsureLoadedLocal`, `EnsureLoadedAlong`) backen Collider gebündelt als Job und
  weisen sie vor der Rückkehr zu: Der Collider steht weiterhin, bevor der Aufrufer weitermacht.
- **Messung:** `TestWorld/FrameSpikes` ordnet Bilder ab 20 ms den Unity-Phasen und den eigenen `PH.*`-Markern zu
  (`ProfilerRecorder`, kein eingeschalteter Profiler).

## Modelle, Figurenbewegung und Leistung (Stand 23.12.2026 b, Spielstand v32 unverändert)

Entscheidungen #408–#431, Messung `Docs/Reports/QA-026-Modelle-Figuren-Leistung.md`.

- **Alien-Werkzeuge:** Die sechs Geräte kommen aus `Tools/Blender/werkzeuge/t06…t11` mit drei Detailstufen in einem FBX
  (`<Teil>__L1`, `__L2` als Kinder des Teils; `Editor/ToolModelImport.ToolModelLevels` baut die `LODGroup`). `build_tool.py`
  prüft Vertrag und Netz und exportiert sonst nichts; `--install` kopiert nur den geprüften Stand. Entwürfe: #443. `ToolRigBinding` bewegt
  weiter nur `<Teil>`; der Leuchtkanal setzt `_Glow` auch an den Kindern der Detailstufen. Auch die dritte Person bekommt
  ein Rig (`CharacterRig.HoldTool`).
- **Alien-Schale:** Materialklasse 10 (`uv1.x` = 11) hat in `Art/Shaders/FieldFinish.hlsl` einen Perlmutt-Zweig. Klasse 11
  ist abgenutzter Satinlack; Alien-Modelle dürfen sie nicht für Schalen verwenden.
- **Fahrzeuge:** `VehicleBay.BuildHeavy` nutzt den Anker `Sitzpunkt` für Läufer, Leviathan und Riesenbohrer, `Kamerapunkt`, wo das
  Modell ihn hat (der Bohrer hat keinen). Die Modelle dieses Standes sind durch #445 und #446 ersetzt.
- **Figuren:** Körper seit #574 aus `Tools/Blender/figur_neu`, Clips
  aus `char_anims.py`. Beine in Bodenclips entstehen aus Fußzielen (`char_gait.py`: Standphase, Abrollen über den Ballen,
  Zweiknochen-Lösung, als FK gebacken). Das Manifest nennt je Laufclip `speed` (m/s) und `stride`; `clipcheck.py` prüft
  Sohle (höchstens 1 cm im Boden), Rutschen (höchstens 2 cm) und Durchdringung und ist vor jedem Export Pflicht.
- **Gang zur Laufzeit:** Der Mischbaum hält jeden Clip bei seinem echten Tempo (Idle 0, `Stroll` 1,5, `Walk` 4, `Run` 7,
  `WalkBack` 3, Seitschritte 3,5 m/s). `Characters/GaitBlend` (reine Logik) rechnet aus dem Ist-Tempo den Faktor `Pace` für
  den Zustand `Fortbewegung`, sodass die Füße nicht rutschen; Idle mischt sich nur unter 0,3 m/s bei. `FootPlanting` stellt
  die Füße nach der Animator-Auswertung auf den echten Boden (ein Strahl je Fuß entlang des eigenen Unten der Figur,
  `LegSolver`), nur in der Nähe und ohne Allokation. Ob eine Figur in der Luft ist, sagt das Posenbit `ActAirborne`, nicht
  mehr die Steiggeschwindigkeit.
- **Titel:** `UI/TitleShow` stellt alle Figuren auf `CharacterAvatar.CentreHeight`; der Träger läuft mit `Stroll` und folgt
  dem Boden je Bild über einen Strahl. `CharacterRig` setzt Tempo ungedämpft, wenn die Zeit steht (`SetMotionNow`).
- **Kanone:** `Editor/SpaceElevatorImport.CannonMerge` fasst unbewegte Teile beim Import je Detailstufe zusammen
  (`Statisch`, `Statisch_Klein`); was `SpaceElevatorRig` liest, bleibt einzeln. Kennung in den `.fbx.meta`
  (`userData: ph-merge-1`).
- **Speichern:** `Core/SaveQueue` schreibt Autospeicherstände im Hintergrund (Erfassen und Prüfen im Hauptthread, ein
  Auftrag zur Zeit, ein wartender wird vom neueren ersetzt). F5, Menü und Beenden schreiben synchron bzw. rufen
  `FlushSaves()`.
- **Koop:** `Core/CrewSections` vergleicht den Text der Abschnitte Fracht, Fahrzeuge, Flotte, Präzision, Kehrer,
  Wasserwerke und Ausrüstung je Platz. Unveränderte nennt `CrewPacket.same` (Bitmaske: 1 Fracht, 2 Fahrzeuge, 4 Flotte,
  8 Präzision, 16 Kehrer, 32 Wasserwerke, 256 << Platz Ausrüstung); der Gast setzt seine gehaltene Kopie ein. Posen reisen
  je Takt. Host und Gast brauchen denselben Stand.
- **Nichts jedes Bild neu:** `FloraRenderer` behält Stapel bis zu einer Bewegung des Auges (0,25 m, 1,5°) oder einer
  Sektoränderung (`Planets/Flora/FloraHold`), `PlanetDecoration` baut Sektoren mit Zeitbudget, `VoxelPlanet` verwendet
  Chunk-Objekte wieder, Station und Hologramm ruhen ab 80 m. Vorschaukameras (Zieltextur, ohne Schatten) bekommen keine
  Konturmasken (`ShaderLookFeature.IsPreview`). Bewegte HUD-Teile liegen auf eigenen Unter-Canvas.
- **Testwelt:** Liefernde Stationen zielen auf den Port ihrer Seite; die Zuordnung steht nur in `TestWorldLayout.Ports`.

## Neue Modelle, brechender Boden und Montage (Stand 23.12.2026, Spielstand v32 unverändert)

Entscheidungen #441–#462. Bodenbruch und Montagebild sind reine Anzeige: Voxeldaten, Buchung, Spielstand und Weltkennung bleiben gleich.

- **Netzprüfung (`Tools/Blender/common`, #441, #442):** `mesh_audit.py` prüft Gebäude, Strahlgeräte, Fahrzeuge und Werkzeuge in allen
  drei Stufen: Sauberkeit, flimmernde und zu nahe Flächen, streifende Durchdringungen, offene Ränder, schwebende Formen; auf Stufe 0
  auch Kollisionen in Bewegung und den Platz der Figur. Offene Befunde sperren den Export, `--install` verlangt die Prüfsumme des
  geprüften FBX. Ausnahmen nur als `AUDIT_ALLOW` mit Grund, Budgets als `BUDGET` je Modul (LOD1 ≤ 35 %, LOD2 ≤ 8 % bei Gebäuden und
  Fahrzeugen). Anleitungen: `common/README.md` und `KIT_READY.md` je Kit.
- **Vertrag der Modelle (#443–#450):** Fest sind Außenmaße, Anker und Anschlüsse, Ausbaustufen, Kollider und die Namen, die der Code
  liest. Alle übrigen Teile gehören dem Modell und seiner Tabelle (`ToolRigs`, `VehicleMotions`, `BuildingMotions`,
  `BeamDeviceMotions`). Alien-Technik ist frei entworfen, siehe `Docs/Art/ART_BIBLE.md`.
- **Bodenbruch (#451, #452):**
  - Naht: Wer Boden abbaut, öffnet `VoxelPlanet.Breaking(source)`. Zellen, die in diesem Bereich entfernt werden, gehen je Chunk in
    `Mining/GroundBreakQueue` und werden frei, sobald das neue Mesh des Chunks gezeigt wird, bei einem Schnitt (#435) also mit ihm.
    Laden und Beitritt öffnen keinen Bereich und bleiben ohne Effekt, bei Host und Solo auch die sinkende Plattform und
    Entwicklergrabungen. Der Gast kann diese nicht unterscheiden: Bei ihm bricht jede Zelle eines laufenden Updates, ohne Meldung des
    Hosts zerbröselt sie neutral, also auch unter der sinkenden Plattform. Zeigt ein Schnitt nach Zeitablauf ein älteres Mesh, warten
    die Zellen des Chunks auf den noch fälligen Neubau.
  - `Mining/GroundBreak` (rein) rechnet Auswahl, Bahn, Größe und Farbe der Brocken aus Zelle, Alter und Quelle (`BreakSource`: Stil, Ort,
    Achse, Radius). `BreakStyle` nur hinten ergänzen. Aufträge nennen ihre Quelle über `IBreaksGround`/`ExcavationJob.Break`.
  - `Mining/GroundBreakRenderer` zeichnet instanziert (`Resources/GroundBreak.shader`), ohne GameObject je Brocken und ohne Allokation je
    Bild. Das Material `Resources/GroundBreak.mat` muss bleiben: Nur ein Material-Asset mit Instancing hält die Instancing-Varianten
    im Player-Build (`m_InstancingStripping` = „Strip Unused“). Grenzen: `MostPieces` 1.500, je Bruch 220 (Schlund 180, Schnecke und Rad 80), `Reach` 130 m, `Capacity` 2.048 wartende Zellen.
  - Koop: Der Host schickt im Update höchstens `MostNotes` (12) `BreakNote` (`CrewPacket.breaks`) vor den Zellen. Zellen ohne Meldung
    zerbröseln. `HeavyVehicleDriver` liest beim Gast aus denselben Meldungen, dass ein Fahrzeug arbeitet.
  - Ton: `ExpeditionAudio.GroundBreaks` (fünf erzeugte Klänge, Mindestabstand je Stil, eigene Tonquellen, damit ihre Tonhöhe keine
    anderen Klänge verstimmt).
- **Risse vor dem Bruch (#453):** `Mining/GroundBreakMarks` sammelt je Bild höchstens `Most` (8) Marken aus vorhandenem Zustand und setzt
  sie als globale Felder für `EarthTerrain.shader`. Haftende Singularitäten zählen von jedem Spieler, Roboter teilen sich die restlichen
  Plätze nach Nähe (`GroundBreak.NearestSlot`). `Most` und `PH_BREAK_MARKS` im Shader müssen gleich bleiben.
- **Montage (#454–#456):**
  - `Vehicles/AssemblyPlan` (rein) fasst Teile zu Lasten zusammen und legt je Teil Fenster, Weg und Bauart fest (`AssemblyStyle`). Alles
    ist eine Funktion des Auftragsfortschritts, nie der lokalen Zeit; Laden, Beitritt und Gast brauchen deshalb keine eigenen Daten.
    Ablauf: Bauplan und Abtastung bis 10 %, Fahrgestell bis 25 %, Lasten bis 80 % (`FitEnd`), Probelauf (`AssemblyTest`), Parkhaltung.
  - `AssemblyParts` liest die Teile aus dem Modell und verbirgt Ausbaustufen, `AssemblyEffects` zeichnet Strahlen, Funken und die Masten
    der Montagezone, `AssemblyView` stellt alles auf den Stand des Plans.
  - `AssemblyView.Drive` liefert `BuildingRegistry.MovingInput` die Signale der Hallenmaschinen, `Buildings/WeldingArm` löst die
    Schweißarme aus den Drehpunkten des Modells. Namen, Achsen und Wege sind der Rig-Vertrag in `Buildings/WorkshopLayout`; wer das
    Werkstattmodell ändert, ändert beide Seiten. Wartet ein Auftrag nur, ruhen die Maschinen.
  - Bauzeit in der Bucht `AssemblyPhases.SmallDuration`: 8 s + 1 s je 1 000 Cr, höchstens 12 s.
  - Übergabe (#461): `VehicleBay` stellt das fertige Fahrzeug mit `VehicleRig.Settle` in die Haltung, mit der die Montage endet
    (`PartMotion.Settle`: Teile direkt auf ihr Signal, Drehwinkel aus den Laufzeiten von `AssemblyTest.Signals`, Wellen blenden ein).
    Wer den Probelauf ändert, ändert damit beide Seiten.
- **Strukturen der Welt (#458, #459):** Die Manifeste der 38 Küstenmodelle sind eingefroren (`staedte/manifest_frozen.py`: nur
  Dreieckszahlen dürfen vom eingecheckten Stand abweichen), ebenso `measure.json` der Kanone (`kanone/k_contract.py`). Die Kanone hält
  ihren Prüfstand als Sperrklinke (`k_audit.py`, `k_audit_known.json`). Beim Rückstoß gleitet das Rohr an stehenden Anbauten vorbei;
  die Lampen am Rohr sinken über `SpaceElevatorRig.SinkBarrelLamps` mit. `RecoilTravel` und `k_layout.RECOIL` müssen gleich bleiben.
- **Prüfbilder (#457):** `Tests/PlayMode/ModelReviewPlayTests` nimmt Fahrzeuge, Werkzeuge, Gebäude, Strahlköpfe, Montage und Bruchstile
  im Spiel auf, nur wenn `Temp/ph-evidence` existiert.

## Bagger rundum, ruhige Fahrzeuge, Frachtdock, Laderaum, Bausatz und Icons (Stand 24.12.2026 b, Spielstand v32 unverändert)

Entscheidungen #470–#486, Messung `Docs/Reports/QA-031-Fahrzeuge-Ruckeln.md`. Kein neues Spielstand- oder Netzfeld; neu sind nur die
Absichten `vehicle_stow` und `vehicle_take`.

- **Schaufelradbagger (#470):** `BucketWheelSweep` (rein) führt den Schwenk je Bild: Hand ohne Anschlag, Pendel um eine Mitte mit weichen
  Wendepunkten. Jeder Abbauauftrag schneidet die Kapsel vom Nabenpunkt des letzten Schnitts zum jetzigen; das Pendel läuft höchstens
  `MaxStepDegrees` vor dem letzten Schnitt her und wartet am Rand auf ihn (`AtEdge`). `BucketWheelRig` glättet die Anzeige, beim Gast über
  die 10-Hz-Werte.
- **Bodenfolge (#471, #472):** Schwere Fahrzeuge mitteln 27 Proben über die Standfläche und führen die Höhe weich nach
  (`HeavyControl.CellEntry`, `LiftTime`); Fahren und Lenken haben Rampen. Hover-Fahrzeuge schweben an einer Feder über dem Mittel aus
  fünf Proben längs des Wegs (`RadialPlayer.HoverGap`, `HoverAhead`, `HoverPush`); die Sicht dreht je Bild (`ViewRotation`). Eine Probe
  voraus ohne Boden ist eine Kante, ein Hang oder eine Wand, `HoverAhead` unterscheidet sie mit einem Strahl (#485).
- **Mitspieler (#473):** `Core/PoseBuffer` führt gezeigte Lagen zwischen den Netzlagen weiter. Nur Anzeige.
- **Frachtdock (#474):** `DockRules.Activity` ist die eine Quelle für Bewegung, Materialstrom, Meldung und HUD-Zeile. `TryDocked` prüft
  `VehicleBay.LivePosition`, also auch ein Fahrzeug mit Fahrer.
- **Laderaum (#475):** `Vehicles/HoldAccess` (rein) regelt Reichweite und Menge; `VehicleBay.MoveHold` ist der eine Weg für Solo, Host und
  die Absichten der Gäste. `EarthMining.TapOrStow` trennt kurz und lang auf E und zählt nur einen Druck, der dort begann. Ein von Hand
  gefüllter Rucksack bleibt von der Sammelautomatik ausgenommen, bis er einmal unter der Schwelle war (`VehicleBay.LeftAlone`).
- **Bausatz (#476–#481, #525):** Welcher Konstruktion ein Teil gehört, sagt `ModuleRules.FindSite` (die angezielte, sonst die mit dem
  nächsten Teil innerhalb `JoinReach` = 12 m seitlich und `JoinHeight` = 32 m in der Höhe, sonst ein neuer Rahmen am Zielpunkt).
  Die gründende Platte hat den Ursprung in ihrer Mitte; der Rand gilt je Ebene (`ModuleRules.Fits`), keine Ebene liegt im Planetenherz.
  „Unten“ ist auf Decks senkrecht zum Deck, siehe Deckschwerkraft (#567). `ModuleRules.AddressFor` schnappt jedes Teil ins Modulraster (`ConstructionCatalog.ModuleCells` = 2 Zellen =
  4 m); die Lage des Rasters liefert `ModuleLedger.PhaseAt` aus dem nächsten stehenden Deck. Kantenteile tragen ihre Seite in `Turns`
  (`ModuleAddress.Canonical`). Treppen und Rampen (`ModuleEntry.Sloped`) werden am Fuß angezielt und stehen auf ihrer Ebene.
  `ModuleJoints.Collect` leitet die Pfosten aus dem Bestand ab, `ModuleRegistry.SyncPosts` zeigt sie. Die Modelle baut
  `Tools/Blender/konstruktion` samt Fugenprüfung; ihr Manifest-Ordner steht in `Editor/RobotModelImport`.
- **Icons (#482–#486, #643–#649)** kommen über `GameIcons` und `IconLibrary` aus `Art/Icons`. `Editor/PaintedIcons` schreibt
  Bilder und Umrisse gemäß `Icons.tsv`. `Editor/IconBaker` liefert die übrigen Ausgaben der Modelle. Für jeden Wert von
  `Icon` liegt ein `Glyph_<Icon>` in 96 × 96 vor. `IconKit.FromLibrary` tönt ihn beim ersten Zugriff und speichert das Ergebnis.
  Rot enthält die Helligkeit, Grün die Deckung samt Rand und Alpha den Körper. Für einfarbige Bedienzeichen gilt Grün = Alpha,
  Rot = 128. Bei fehlender oder unlesbarer Quelle greift `DrawFallback`. `Editor/IconSheet` schreibt das Kontrollblatt.

## Kampagne in zwölf Stufen, Meeresplan, Schussklassen, Finale und Raumstation (Stand 24.12.2026 c, Spielstand v33)

Entscheidungen #487–#501.

- **Stufen und Schwellen:** Die Stufenliste steht allein in `ScriptableObjects/ElevatorContracts_Akt1.asset` (zwölf Stufen).
  Jede Schwelle im Code nennt ihre Stufe über `Progression/StageGate` (`StageGate.Suction` statt `3`; „nach *n* erfüllten
  Stufen“). `Progression/StageUnlocks` leitet aus den Katalogen ab, was eine Stufe öffnet (Auftragsleiste, Ladestand,
  Enthüllung, Test); eine zweite Tabelle gibt es nicht. Wer die Liste ändert, friert vorher die bisherige neben `LegacyProgram.V32` ein,
  denn Spielstände speichern nur den Index der Stufe.
- **Balance:** `Progression/Balancing/CampaignModel` rechnet je Stufe mit den Mengen des Assets und den Preisen der Kataloge;
  Zielzeiten und Preisregeln sichern `CampaignModelTests`, `ProgressionBalanceTests`, `LogisticsTierTests`
  (`Docs/Balancing/PROGRESSION.md`).
- **Meeresplan (`Progression/SeaPlan`, rein):** Meeres-Stufe ist jede Stufe aus `SeaPlan.StageIds`. `Allowance` = Wasser aller
  Meeres-Stufen bis zur laufenden plus 2 %; `Reserve` = Meer − Allowance. `BuildingRegistry.StepPumps` gibt die Reserve an
  `PumpRules.Advance`/`StatusOf` (Zustand `PumpStatus.Reserved`). Nur das Meer (`Earth.SeaIndex`) ist begrenzt. Gäste rechnen
  dasselbe aus Stufe und Wasserabschnitt. `WaterIntake.SumpShare`: Ein Rest unter 2 % des Beckens unter einer Pumpe gilt als leer.
- **Spielstand v33 (`ExpeditionSnapshot.UpgradeToV33`):** Stufenabbildung über `LegacyProgram.StageAfterV32`
  (`EarthFreight.UpgradeToStageList`: fliegender Schuss kommt zuerst an, Ladung füllt die neue Stufe oder wird verkauft),
  Meeresvorschuss (`FreightSnapshot.CreditSeaWater` → `seaAdvance`, wird beim Beginn einer Meeres-Stufe zu deren Vorschuss),
  Lizenzen aus stehenden Stufen (`GrantLegacyLicenses`), Crew an Bord auf den Teleporter (`MoveStationCrewToPad`).
- **Schuss (`Logistics/ShotProfile`, rein):** Art (Fels, Wasser, Kern), Stärke und Klasse 1–5 folgen aus Programm und Stufe,
  nie aus der Ladung; Host, Gast und geladener Stand zeigen deshalb dasselbe ohne Netzfeld. `CannonBlast` (Fels), `WaterShot`
  (Wassersäule, Regen, Regenbogen), `Art/ShotSky` (Wolkenloch, Himmelsring), `UI/ShotShow` (Kameraschnitt nur im Bild, nah unter
  dem Rauchring, die größten Schüsse enden weit; Banner),
  `Audio/CannonVoice`. `FiringSequence` und ihre Zeiten sind unverändert. Probeschüsse im Entwicklermodus rühren die Fracht
  nicht an.
- **Finale:** `Progression/FinaleSequence` (rein, 41,5 s): Klammern → Einsaugen → Überladen → Schuss → Flug → Explosion →
  Druckwelle → Abblende. `UI/FinaleCutscene` führt Kamera und Himmel, `UI/FinaleStage` Herz, Klammern, Explosion; die Kanone
  spielt ihre eigene Schussfolge. Auslöser `CampaignModel.FinaleShare` = 0,99. Ton aus `Audio/FinaleVoice` (synthetisiert).
- **Raumstation:** Modell `Art/Models/Station/OrbitalStation.fbx` aus `Tools/Blender/station` (Import
  `Editor/StationModelImport`, Menü „Planet Harvest → Modelle → Raumstation importieren“). `Station/StationLayout` liest alle
  Plätze (`ST_Pad`, `ST_Tool_NN`, `ST_Desk_*`, `ST_Turntable`, `ST_Window_NN` …) und beweglichen Teile (`ST_Clamp_NN`,
  `ST_ArmA_*`, `ST_SolarWing_NN` …) aus dem Modell; fehlt ein Name, steht der Ersatzaufbau (`StationLayout.Fallback`), mit dem
  auch die EditMode-Tests rechnen. Die Station steht nicht in der Industrieliste (`IndustrialPalette`), sondern hat
  ein eigenes Finish mit leichter Abnutzung und Tuschelinien (`FieldFinishStation.shader`, siehe Stand 31.12.2026). `SpaceStationHub`: Bahn 900 m über dem Landeplatz, 600 s je Umlauf; an Bord hebt
  `EarthMining.Place` die Far-Clip-Ebene auf `SpaceStationHub.FarClip`.
  **Fensterplanet (#603, #604):** Die Kuppel ist verglast (sieben Scheiben, `ST_Window_01…07`). An Bord zeigt
  `Station/WindowPlanet` statt des Live-Planeten eine verkleinerte Kugel auf der Linie zum Planetenmittelpunkt; Ort, Größe,
  „verdeckt den Live-Planeten“ und der Takt der Abzüge stehen rein in `WindowPlanetRules`. Die Kugel ist ein `Art/PlanetGlobe`
  mit dem Shader `Resources/WindowPlanet` (eigene Tiefenpässe, damit die Geländekonturen des Live-Planeten nicht darüber
  gezeichnet werden). Farbe, Relief, Nachtlicht und Wolken kommen aus berechneten Karten (`Art/PlanetSurfaceMaps`, siehe Stand 31.12.2026).
  Ein neuer Abzug folgt aus `VoxelData.RemovedCount` und `WaterLevels.ShownRevision`. `SpaceStationHub.LateUpdate` schaltet
  sie mit `Watched` ein und aus; in Zwischensequenzen bleibt sie aus. Nur Anzeige, nie gespeichert oder gesendet.
  `Station/ToolRoom` zeigt 14 Halter (zwölf Werkzeuge in der Reihenfolge von `MiningTool`, Restscanner, Sprengmittel) im Zustand
  gesperrt / zu kaufen / im Besitz; der Zustand ist der des lokalen Crewmitglieds und wird weder gespeichert noch gesendet.
  `Station/UpgradeBay` spielt die Montage nach `UpgradeBayRules` (rein: Dauer, Ablauf, Drehteller, Probestrahl); die Armwinkel
  rechnet `StationArmIk` aus der Lage der Werkzeugspitze. Blickziele sind `Station/StationSpot` (Pult oder Halter). Ein Pult öffnet sein Fenster (`EarthMining.OpenDesk`), ein Halter der
  Werkzeugwand hat keines (#524): `EarthMining.UseMount(platz)` kauft oder rüstet aus, was `Station/ToolOffer` (rein) für diesen Platz
  anbietet; dieselbe Antwort lesen Schild, Blickkarte (`EarthHud.DeskCard`), Tastenliste (`GuideSpot.Mount`) und der Host
  (`ExpeditionCrew.MountOpen`, antwortet auf jede Ablehnung mit ihrem Grund).
  Die Blickkästen liegen **vor** den Kollisionswänden des Modells (Wand 0,22 m vor dem Halter, Pultfront 0,16 m vor dem Pult),
  sonst trifft der Blick die Wand. Schilder hängen fest (`WorldLabel.CreateFixed`, kein Billboard). Die Innenteile
  (alles außer `StationLayout.IsOutside`) bekommen das Stations-Finish mit dem Schalter `_PH_ROOM`
  (`SpaceStationHub.LightRooms`). Das Licht kommt nicht vom Material, sondern vom Ort: Lampen je Raum statt Sonne (`RoomLight.hlsl`). An Bord schaltet `PlanetAtmosphere.SetSpace(1)` den Himmel auf offenen Weltraum (`_PH_SkySpace` in
  `EarthSky.shader`). Die Spielautomaten sind Teil von `ST_In_Quarters` samt Kollider; der Code setzt dort nur Schild und Platz.
- **Käufe:** `Station/StationDesk` nennt die sechs Pulte; `EarthMining.BuysAt` verlangt für jeden Kauf den Stand am passenden
  Pult (`StationLayout.NearDesk`, 5 m), der Host prüft Gäste genauso. `Progression/UpgradeLicenses` (rein) hält die Lizenzen
  je Ausbaulinie (`BuildingCatalog.UpgradeLines`, Strahl über `BeamNetwork.License`); Abschnitt `CrewSections.Licenses`,
  Absicht `license_buy`. Fahrzeuge bestellt nur die Werkstatt am Boden.

## Raumstation: Feinschliff (Stand 24.12.2026 d)

Entscheidungen #502–#508. Spielstand, Weltkennung und Netzformat sind unverändert.

- **Flächentexturen:** `Art/StationTextures` berechnet beim ersten Gebrauch ein `Texture2DArray` (elf Lagen, 512², Mipmaps:
  Wandpaneel, Hüllenplatte, Boden, Stoff, Solarzellen, Folie, Bildschirm, Warnstreifen, drei Bildschirmbilder; R Helligkeit, G Linien, B Bildschirmlicht, A Höhe).
  `FieldFinish.hlsl` legt es im Objektraum in Metern auf (`StationSurface`, Kastenprojektion, unabhängig von den UVs), wählt die
  Lage aus der Materialklasse im zweiten UV-Satz (Klassen 13–22 des Stations-Kits) und blendet zwischen 40 und 120 m aus.
  Seit #638 ist die Station ruhig: Wand = drei große Platten je 3-m-Kachel mit feiner Fuge, ohne Schrauben; Hülle = Platten
  2 × 1 m mit Nieten nur an den Ecken; die Stärke der Fugen regelt `stationPanels`. Abnutzung kommt aus dem Material statt
  aus Kleinteilen: `StationWear` legt feine Kratzer (`_PH_WearDetail` G, Regler `stationScratch`) auf Lack, innen dichter in
  Tritt- und Griffhöhe (`PlanetRoomPoint`). Beide Werte reisen in `_PH_StationMore` (y, z).
  Schalter `_PH_STATION` (Hülle, Sonnenlicht) im selben Satz wie `_PH_ROOM` (innen), beide nur in `FieldFinishStation.shader`. `SpaceStationHub.LightRooms` verteilt drei
  eigene Materialien: Raumfinish, Hüllenfinish und eine Glühkopie für innen, deren Bildschirme laufen; das geteilte Finish und
  `ModelLibrary.Glow` bleiben unberührt. `StationTextures.Detail` (global `_PH_StationDetail`) schaltet die Struktur ab.
- **Teleporter:** `Station/TeleportPadRules` (rein) beschreibt einen Sprung von 1,6 s: Hub und Drehung der drei Ringe, Blende,
  Lichtsäule, Blitz, Funken, Statuslicht. `TeleportPad.Assemble(ort, layout, modelle, finish)` nimmt an Bord die Teile des
  Stationsmodells (`ST_PadRing_NN`, `ST_PadIris`, `ST_PadLamp`, Anker `ST_PadTop`), an der Kanone bleibt deren Modell; beide
  bekommen dieselbe Lichtsäule (`Resources/ShotVeil.shader` über `ShotParts`). Ohne die Ringe im Modell steht das alte Pad.
- **Wahlfreie Namen:** `StationLayout.OptionalPartNames` (Ringe, Blende, Lampe, `ST_Level_NN`, `ST_Fan_NN`,
  `ST_Door_<Raum>_L/_R`, `ST_DoorLock_<Raum>_L/_R`, `ST_DoorBolt_<Raum>_L/_R`; seit 31.12.2026 auch `ST_ArmA_Tip_N`, `ST_ArmB_Tip`, `ST_ArmA_Finger_N`, `ST_Jaw_NN`,
  `ST_Turntable_Pinion`, `ST_Turntable_Contact`, `ST_Shutter_NN`, `ST_ShutterEdge_NN`, `ST_DoorLamp_<Raum>`, `ST_DeskScreen_<Pult>`). Fehlt eines, bewegt oder leuchtet es nicht; der Import meldet, wie viele gefunden wurden. Pflicht bleiben
  die 41 Anker und 35 beweglichen Teile aus Stand c.
- **Ausbauraum:** `UpgradeBay.Play(pult, stufe, ding)` stellt das gekaufte Ding auf den Drehteller (`UpgradeBay.Subjects`,
  `SubjectName`; Werkzeug, Rucksack, Fahrzeug, Gebäude der Ausbaulinie, Strahlmast), skaliert in die freie Hülle unter den
  Armköpfen. Den Ablauf nennt `UpgradeBayRules` (rein, siehe Stand 31.12.2026). Schild über dem Teller; Pultschilder zeigen den Besitz
  (`SpaceStationHub.CountDesk`). Gäste sehen die Montage aus dem Zustandswechsel (`FollowPurchases`), ohne Netzfeld.
- **Leben an Bord** (`SpaceStationHub.Idle`, nur solange jemand in 140 m ist): Flügel folgen der Sonne
  (`StationLayout.WingAngle`), Lüfter drehen, Türen öffnen für die eigene Kamera und Mitspieler an Bord (reines Bild, kein Kollider, #641).
  `ToolRoom.Look` hebt das angesehene Werkzeug an, `ToolRoom.Preview` übersteuert die Wand für das Entwicklermenü.
- **Wasser aus der Höhe:** `LakeWater.shader` nimmt „oben“ immer aus `_PH_WorldToPlanet`, nie aus `_PH_PlanetCenter.w` (das ist
  nur der Schalter des Umgebungslichts und über 120 m Kamerahöhe 0). Schaum und Uferlinien blenden zwischen 250 und 600 m aus.
- **Testzugang:** `DeveloperMode.DrawStation` (F12, Abschnitt „Raumstation“) und Teststation 15 (`TestWorld/Stations/OrbitStations`).

## Gebäudefarben, Sortierer mit zwei Modi, Meeresgrund (Stand 24.12.2026 e, Spielstand v34)

Entscheidungen #509–#515. Kein neues Feld in Spielstand oder Netz, Weltkennung unverändert. Die Version steigt trotzdem auf 34
(#515): Ein Build mit v33 lehnt Sortierer-Regeln mit 20 Zahlen ab und kennt den Meeresgrund nicht.

- **Modellbilder ohne gemalte Quelle** erzeugt `Editor/IconBaker`. Er beleuchtet mit Sonne, Halbkugellicht und Schattenton des Spiels und legt die Farbkorrektur des
  Werks-Looks auf jedes Bild (`IconBaker.Grade`). Gebacken wird immer mit den Werksfarben.
- **Gebäudefarben:** `Art/BuildingPalette` (Enum `BuildingColours`, nur hinten ergänzen) liefert je Palette die fünf Rollen
  für `IndustrialPalette.Map`. `ShaderLook.PushBuildings` schreibt die zweite Tabelle `_PH_BuildingLut` und `_PH_BuildingRust`;
  `FieldFinishWorn` wählt mit `_WorksPaint` (1 = Werksfarben, das Material der Handwerkzeuge). Farbige Paletten haben einen
  lackierten Körper (`Roles.Body`), der helle und mittlere Töne deckt. Einstellung `GameSettings.buildingColours` in
  `settings.json`; außerhalb des Spielmodus gilt `BuildingPalette.Default`.
- **Sortierer:** `SorterRules` kennt den Gerätemodus (Zahl [16]: 0 abgeleitet, 1 sortieren, 2 splitten) und drei Anteile
  ([17..19], 0–100). Längen 9, 16 und 20 sind gültig. `SorterSplit` verteilt je Material nach den Anteilen. Fenster
  `UI/SorterScreen` mit `UI/RatioBar` (zwei Griffe). Gäste senden `building_sorter` wie bisher.
- **Pflanzen des Meeresgrunds:** `Planets/Flora/FloraFieldSea` (Teil von `FloraField`) entscheidet Plätze tiefer als
  `SeabedDepth` unter der ursprünglichen Wasserlinie mit eigener Zufallsfolge (`SeabedSalt`); die Regel des Landes bleibt Bit
  für Bit gleich. Arten 16–22 in `FloraSpecies`. Module `Tools/Blender/pflanzen/meeresgrund_gross.py` und `meeresgrund_klein.py`.
- **Meeresfunde:** `Planets/SeabedFinds` (rein) rechnet die Plätze der sechs Modelle `Sea_*` aus der gebackenen Welt,
  `SeabedFindsView` stellt sie auf (Ebene `Structure`, Detailstufen, keine Konturen) und hält 6 m Lichtung frei
  (`KeepsPlantsOut`). Maße in `Planets/SeabedSpecs`, geschrieben vom Menü „Küstenmodelle: Maße aus Manifesten übernehmen“;
  `StructureSpecs` und damit der Bake bleiben unberührt. `Progression/SeabedDiscovery` (rein) leitet „entdeckt“ aus der
  Wasserlinie ab, `Mining/EarthMiningFinds` meldet das Auftauchen, `UI/FindText` benennt, `WorldMapMarkers` zeigt
  `MapMarkerKind.Find`. Module `Tools/Blender/staedte/meeresgrund_a.py` und `meeresgrund_b.py` (Budget bis 40 000 Dreiecke für
  `Sea_*` in `st_export.py`).
- **Zahlen:** `Localization.Number` gruppiert ab fünf Stellen mit geschütztem Leerzeichen; `CountUp` und das Credits-Feld
  nutzen es.

## Klang (Stand 25.12.2026 d, Spielstand v35 unverändert)

Entscheidungen #533–#540. Klang ist nur Anzeige: nie gespeichert, nie gesendet, kein Netzfeld.

- **Bausatz `Tools/Audio`:** `katalog.json` (387 Klänge, einzige Quelle; 383–387 für Freischaltung, Schloss, Kuppelklappen, Planet, Errungenschaft) → Rezepte `rezepte/r_<gruppe>.py` (je Kennung eine
  Funktion, Hilfen in `h_<gruppe>.py`, Werkzeugkasten `au_core.py`) → Prüfung `au_audit.py` (sperrt `--install`) →
  Kontrollblätter `au_sheet.py` → `--install` kopiert nach `Art/Audio/<Ordner>` und schreibt `manifest.json` und
  `Art/Audio/Quellen_CC0.txt`. Fremde Aufnahmen nur CC0, festgehalten in `quellen.json` (`fetch_quellen.py`). Läuft in
  Blenders Python (numpy, `aud`). `katalog_to_cs.py` schreibt `Audio/SoundId.cs` (Nummern nur hinten ergänzen).
- **Bank:** `Editor/SoundImport` (**Planet Harvest → Klänge → Klänge importieren**) setzt die Importeinstellungen und baut
  `ScriptableObjects/SoundBank.asset` (je Kennung Clips, Lautstärke je Variante aus der gemessenen Lautheit und der Pegelklasse,
  Tonhöhenspanne, Mindestabstand, Reichweite, Gruppe, „trocken“). Sie hängt an `ModelLibrary.Sounds`.
  `Editor/SoundAudition` (**Klänge → Abhören**) spielt jede Variante und schreibt Urteile nach `Logs/klang-urteile.json`.
- **Kern `Audio/`:** `SoundBoard` (Klangpult: 24 Stimmen für Einzelklänge, bis 40 Schleifen, jede mit eigener Quelle; acht
  Gruppen `SoundBus` mit Pegel, Vorrang und Pause; lebt über Szenenwechsel), `SoundLoop` (Schleifengriff mit Blende),
  `SoundVoices` + `VoiceRanks` (viele Quellen, wenige feste Stimmen), `SoundRules` (rein: Variante, Abstand, Entfernung).
  Alles statisch erreichbar und ohne Pult oder Bank wirkungslos (`SoundBoard.Play`, `PlayAt`). Für Tests: `Played`,
  `Recent`, `LoopHeard`, `LoopsHeard`, `VoicesHeard`.
- **Familien:** `ExpeditionAudio` (am Spieler) öffnet das Pult und hält die Teile. Regeln rein, Szenenseite fragt ab:

  | Szenenseite | Reine Regeln | Hört |
  |---|---|---|
  | `PlayerSound` | `StepSound` (`StepCadence`, `SlideStop`) | Schritte nach Boden, Sprung, Landung, Düsen, Schwimmen, Gravlift, Teleport |
  | `ToolSound` | `ToolTone` (`ToolRun`, `HandCues`) | Hotbar und Werkzeug ziehen, Schlag, Dauerwerkzeuge, Aufladen, Scan, Entladen, Käufe |
  | `CrewSound` | dieselben | fremde Figuren an ihrem Ort (Schritte, Sprung, Dauerwerkzeuge) |
  | `MachineSound` | `MachineTone`, `SeenList`, `RecentIds` | Gebäude, Pumpen, Bausatz, Roboter, Drohnen, Setzen/Ausbau/Abriss |
  | `LogisticsSound` (`BeamSound`, `YardSound`, `StationSound`, `CarriedSound`) | `BeamTone`, `LoaderTone`, `YardTone`, `StationTone` | Strahlketten, Behälter, Laderarm, Plattform, Station, Funde |
  | `VehicleSound` | `EngineTone`, `VehicleWatch` | Triebwerk in vier Schichten, Abbauwerkzeuge, Tritte, Federung, Montage |
  | `AmbienceSound` | `AmbienceMix`, `AmbienceScan` | Betten nach Biom, Höhe, Tiefe, Ufer, Pflanzen, Station, Wasser |
  | `UiSound` (statisch), `UI/UiMotion.ButtonSound` | `UiCues`, `BuildCues` | Knöpfe, Fenster, Meldungen, HUD-Ereignisse, Baumodus |
  | `CannonVoice`, `FinaleVoice` | `FiringSequence`, `ShotProfile`, `FinaleSequence` | Schuss und Finale; `CueClip` nimmt den Bankklang, sonst `SynthClip` |

- **Laden und Beitreten:** Jede Familie nimmt den vorgefundenen Zustand stumm an (`EarthMining.WorldLoads`, `VehicleBay.Loads`,
  0,5 s Ruhe). Neue Lesezugriffe der Spielsysteme sind Zähler und Abfragen (z. B. `RadialPlayer.LandingCount`,
  `BuildingRegistry.Heard`, `BeamNetwork.SinkCount`, `VehicleRig.Steps`), nie Events.
- **Tests:** rein `SoundCoreTests`, `StepSoundTests`, `ToolToneTests`, `MachineToneTests`, `BeamToneTests`, `LoaderToneTests`,
  `YardToneTests`, `StationToneTests`, `EngineToneTests`, `VehicleWatchTests`, `AmbienceMixTests`, `AmbienceScanTests`,
  `UiSoundTests`; Bank und Herkunft `SoundBankTests`; Szene `SoundBoardPlayTests`, `SoundPlayTests` (Schritte, Sprung, Fenster,
  Werkzeug, Fahrzeug, keine Allokation je Bild, Summenpegel des größten Schusses).

## Spaß und Einrichtung (Stand 27.12.2026, Spielstand v36)

Entscheidungen #543–#550. Emotes, Stupser, Sitzen, Trampolin, Türen und Spieltische sind Anzeige oder ein kleiner Schubs: nichts
davon steht im Spielstand, nichts davon berührt Wirtschaft oder Material. Gespeichert werden nur die Möbel (als Gebäude) und die
neuen Bauteile.

- **Reine Regeln (`Assets/_Game/Fun`, EditMode):** `EmoteCode` (Zustand und Geste in den Anzeigebits der Pose: Bits 12–15 und
  16–17 von `act`), `EmoteWheelRule` (acht Felder, Winkel → Feld, Tippen), `HighFiveRule`, `SeatRule` (Platz belegt, wer weicht),
  `BounceRule`, `Furnishings` (die eine Stelle, die weiß, was ein Möbel kann, und die Namen seiner Anker), `ITableGame` mit
  `AirHockeyRules` und `FoosballRules` (fester Schritt 1/120 s, eigener Gegner `Bot`, Zustand als `float[]` für das Netz).
  Türen: `Construction/DoorRule`.
- **Szene:** `Fun/FunDriver` (Teilklassen: Rad und Emotes, `…Crew` Stupser und High-Five, `…Seats` Sitzen und Trampolin,
  `…Tables` Spielen) hängt am Spieler; `EarthMining` ruft je Bild `Fun.Step()` (wahr: das Bild gehört dem Spaß) und bei E auf
  einem Gebäude `Fun.Use(...)` vor dem Gerätefenster. Ein Bild, in dem `Step` nicht lief (Menü, Baumodus, Fahrzeug, Lift), beendet
  alles (`Cancel`). `Player/EmoteView` zeigt die eigene Figur von außen (eigene `CharacterAvatar`, Kamera auf den Augen des
  Spielers, `RadialPlayer.Posed` hält den Körper still). `Fun/GameTables` rechnet und zeigt die Tische, `UI/EmoteWheel` das Rad.
- **Figur:** `CharacterRig.Gesture` (Clap, Point, Shrug, HighFive hinten) und `CharacterRig.Emote` (None, Dance, SitGround,
  SitSeat, Cheer, Play) als gehaltener Zustand (`SetEmote`, Animator-Parameter `Emote`); Clips aus `Tools/Blender/charaktere`,
  Zustände aus `Editor/CharacterAssetBuilder`.
- **Koop:** Emote und Sitzen brauchen kein Paket, sie stehen in `act` (`ExpeditionCrew.LocalAct`, `ActMask`, `ActOf`).
  Neu sind zwei Absichten und zwei Einmal-Pakete (`Core/ExpeditionCrewFun.cs`): `nudge` (Host prüft Ort, Abstand, Takt →
  Paket `nudge` an alle) und `table_input` (Eingabe eines Gasts; zählt nur für die Seite, an der sein Körper mit `Play` steht) →
  Paket `table` (Zustand des laufenden Tischs, 30 Hz, Feld `CrewPacket.table`). Wer sitzt und wer spielt, leitet jeder Rechner
  aus Pose und Zustand ab; bei Gleichstand weicht der höhere Crewplatz (`SeatRule.Yields`).
- **Möbel:** `BuildingKind` 20–29, `BuildingCategory.Furnishing`, Einträge über `BuildingCatalog.Furniture(...)` (eine Zelle,
  Airhockey zwei; eine Stufe; auf Decks erlaubt). Kein Fenster, keine Lampe, kein Pult, keine Ports (`BuildingModelTests` nimmt
  sie aus, `FunModelTests` prüft stattdessen ihre Anker). Modelle g20–g29 im Gebäude-Bausatz; Vertragsnamen: `Sitz1`/`Sitz2`,
  `Sprungtuch`, `Seite_A`/`Seite_B`, `Feld`, `Anzeige`, `Puck`, `Schlaeger_A/B`, `Ball`, `Stange_A1..A4`/`Stange_B1..B4`.
  Der Ursprung eines Rastergebäudes liegt an seiner Vorderkante (das Modell steht eine halbe Tiefe dahinter): am Möbel wird
  immer über Anker gemessen, nie über `RootOf(...)`.
- **Türen:** `ModuleKind.Door`, `BarDoor`, `Gate`, `Window` (9–12). `ModuleModels.Build` hängt die Blätter (`Blatt`, `Blatt2`)
  unter das Rahmenmodell, `ModuleRegistry.MoveDoors` öffnet sie für die eigene Figur und die Crew und spielt die Klänge;
  `PoseLeaves` schiebt (1,25 m entlang +x) oder schwenkt (Scharniere bei ∓1,6 m). Modelle k11–k15 im Bausatz `konstruktion`.
- **Lobbyraum (#550):** `Fun/LobbyEmotes` am Spieler des Lobbyraums nutzt dasselbe Rad (`UI/EmoteWheel` fragt nur ein
  `IEmoteWheelSource`), dieselbe Hand am Rad (`Fun/EmoteWheelInput`) und dieselbe Außenkamera (`EmoteView` mit eigener Probenmaske);
  `act` reist in `LobbyPacket`/`LobbyPlayer`, `LobbyRoom.ShowEmotes` zeigt es an den Figuren. Keine Sitze, Tische, Stupser.
- **Was beim Umbau hält:** Die Registry tauscht bei geändertem Fundament nur das Modell unter derselben Wurzel. Tische suchen ihre
  Teile dann neu (`GameTables.Bind`, Spiel und Spieler bleiben), Trampoline ihr Tuch, Sitze ihre Anker (`SeatAnchors`).
- **Klang:** Kennungen 363–382; der eigene Körper klingt aus `FunDriver`, die anderen aus ihren Anzeigebits (`WatchCrew`). Ein Gast
  hört am Tisch, was der Host gezählt hat, nicht den eigenen Vorlauf.
- **Tests:** EditMode `FunRulesTests`, `FunModelTests`, `AirHockeyRulesTests`, `FoosballRulesTests`; PlayMode `FunPlayTests`
  (Rad, Bank, Trampolin auf Deck, Türen samt Speichern, beide Tische) und `FunNetworkPlayTests` (Host + `GuestProbe`:
  Emote, Stupser, High-Five, geteilte Bank, Airhockey mit Gast bis zum Tor; Emotes im Lobbyraum).

## Freischaltungen, Belohnungstakt, Bewegung und Licht der Station, Planet aus dem All (Stand 31.12.2026, Spielstand v37 unverändert)

Entscheidungen #605–#635. Alles hier folgt aus dem Spielzustand oder liegt lokal neben den Spielständen: kein neues Feld in Spielstand oder Netz,
Weltkennung unverändert. Mengen, Zahl, Reihenfolge und IDs der zwölf Stufen sind gleich geblieben, verschoben sind nur Schwellen in
`BuildingCatalog`, `RobotCatalog`, `HangarTiers` und `ConstructionCatalog` (`Docs/Balancing/PROGRESSION.md` §2.2).

### Freischaltungen und Enthüllung

- **Was eine Stufe öffnet:** `Progression/StageUnlocks.Collect` leitet es weiter aus den Katalogen ab, jetzt auch Bauteile,
  Rucksackgrößen, Härten, Teleporter- und Portzahlen, neue Materialien und Meeresanteile (`UnlockKind`, nur hinten ergänzen).
  `StagePrize` nennt je Stufe den Hauptpreis, `Headline` stellt ihn in der Auftragsleiste voran; der Ladestand zeigt dasselbe als Bilder.
- **Karten:** `UnlockFeed` (rein) macht daraus geordnete Karten (Hauptpreis, Dinge, Versorgung, Fähigkeiten, Einrichtung; Ausbaustufen
  als eine Sammelkarte) mit festem Schlüssel (`tool:…`, `build:…`, `beam:…`) und dem Ort, an dem man das Neue findet.
- **Tafel:** `UI/UnlockShow` hat wie `ShotShow` ein eigenes Canvas und gehört nicht zum HUD. Auslöser ist allein der Anstieg von
  `CompletedContracts`, darum sehen Host und Gast dasselbe; nach Laden und Beitreten bleibt sie stumm. Den Ablauf (höchstens
  fünf Karten, höchstens 9 s, Ausblick auf die nächste Stufe) rechnet `UnlockTimeline` (rein). Menü, Schussbanner und Finale gehen vor.
- **„NEU“:** `UnlockMemory` merkt je Spielstandplatz, was noch niemand angesehen hat. Bauplan, Pulte, Werkstatt und
  Fähigkeiten zeigen Marke und Zähler; `UI/CasingReveal` lässt Schloss und Karte einmal aufspringen. An der Werkzeugwand bleibt der
  Riegel eines neu käuflichen Halters zu, bis jemand davorsteht (`ToolRoom`); was man kaufen kann, sagt weiter allein `ToolOffer`.
  Im Bauplan heißt das Vorhängeschloss nur noch „Stufe fehlt“, andere Gründe färben Lampe und Text.
- **Meldungen:** `UI/ToastQueue` (rein) ordnet den `Toaster`: Feierliches zuerst und nie verworfen, von den übrigen warten höchstens vier.

### Belohnungstakt

- **Planetenmarken:** `Progression/PlanetMarks` (rein) kennt Marken von 100 m³ bis 10 Mio. m³, darüber alle 5 %. Die erreichte Marke
  folgt aus `RemovedCount`. Host oder Solo zahlen in `Mining/EarthMiningMarks` nur Credits, nie Material, und nach dem Finale nichts mehr; eine
  geladene Welt übernimmt den Stand, ohne zu zahlen. Wo die Kanone kommentiert (`FinaleCommentary`), ersetzt ihr Satz die Meldung.
- **Rückbau:** Nach Stufe 12 zeigt die Auftragsleiste zehn Etappen aus `DismantlePlan` (rein, aus dem abgebauten Anteil; die letzte endet mit dem
  Finale bei 99 %). Die Auftragsliste bleibt unberührt.
- **In der Stufe:** `StageBeats` (rein) meldet volle Kapseln, bei großen Stufen und Meeres-Stufen auch 25, 50 und 75 %.
- **Logbuch:** `Logbook` (rein) + `LogbookMemory`, Fenster `UI/LogbookScreen` (`FieldMenu.Logbook`, Pausenmenü): Welt, Funde, Technik, Chronik, Erfolge.
  Biom-, Schicht- und Brocken-Meldungen lesen dieselbe Seite und kommen deshalb einmal je Expedition.
- **Errungenschaften:** `Achievements` (rein, IDs nur hinten ergänzen) mit `AchievementWatch` und `AchievementMemory`. Was eine geladene Welt schon
  erfüllt, wird still vergeben; ein Gast bekommt nichts für das, was vor seinem Beitritt da war; `DeveloperMode.Tainted` zählt nicht.
  `Rewards` öffnet drei Gebäudepaletten und drei Gesichter, nur Aussehen. `Net/IAchievementSink` ist die Naht für Steam und hat noch keine Umsetzung.
- **Sparziel:** `SavingsGoal` (rein) rechnet Preis und Fehlbetrag aus den Katalogen, `UI/SavingsGoalPin` ist die Taste „Anheften“ in Bauplan, Pulten,
  Werkstatt und Fähigkeiten. Die HUD-Karte ist das letzte Thema in `Tutorial.Card` (`CardTopic.Goal`).
- **Szenenseite:** `UI/ProgressWatch` vergleicht Zustände, keine Events. `EndingScreen` hat die Seite „Bilanz“ (Zeiten aus `RecordMemory`).
- **Lokale Dateien** neben den Spielständen, atomar geschrieben, in Testläufen nur im Speicher. Gäste merken
  Freischaltungen, Logbuch und Zeiten nur für die Sitzung.

  | Datei | Inhalt | gilt je |
  |---|---|---|
  | `unlocks.json` | noch nicht angesehene Freischaltungen | Platz |
  | `logbook.json` | Biome, Schicht, Erze, gebaute Gebäude, Sparziel | Platz |
  | `records.json` | Zeit je Stufe und bis zum Finale, High-Fives, Tischsiege; Bestzeiten über alle Plätze | Platz |
  | `achievements.json` | Errungenschaften, Bestwerte der Automaten | Profil |

### Raumstation: Bewegung

- **Arme:** `Station/StationArmIk` (rein) misst Gelenke und Werkzeugspitzen in der Ruhepose und rechnet zu Ort und Neigung der Spitze die Winkel
  innerhalb der Gelenkgrenzen. `StationHull` nimmt den Umriss des ausgestellten Dings ab, `UpgradeBayPlan` legt daraus die Plätze der Spitzen fest,
  `UpgradeBayRules` den Ablauf: Backen spannen, Arme fahren an, je Ausbaustufe setzt Arm A ein Teil und Arm B schweißt, während der Teller
  unter der Düse dreht, dann Abtasten, Rückfahrt, Ehrenrunde. Das Werkzeug an Arm A (Greifer, Schrauber, Scanner) richtet sich nach dem Pult.
- **Zwei Seiten:** Dieselben Regeln stehen für die Prüfposen des Kits in `Tools/Blender/station/station_motion.py`; wer eine Seite ändert, ändert die andere.
- **Werkzeugwand, Türen, Pulte:** `ToolMountRules` (Riegel, Ausschwingen) und `StationLifeRules` (Türsignal, Pultschirme, Ladelicht), beide rein.
- **Türen (#641):** `StationDoorRules` (rein) macht aus einer Zahl je Tür (0 verriegelt … 1 offen) die Stellung von Schloss, Riegel und Blatt und
  entscheidet aus Abstand und Annäherung, wann sie öffnet. `StationDoor.Pose` stellt die Teile, `SpaceStationHub.SlideDoors` fragt Kamera und
  Mitspieler ab. Schloss und Riegel sind wahlfreie Teile des Modells. Nie gespeichert oder gesendet.
- **Klappen:** `StationShutters` öffnet und schließt die Kuppel (`SpaceStationHub.SetShutters`, 0…1). Fehlen sie im Modell, stehen einfache Platten davor.
  Am roten Schalter (`ST_Switch`, #636; Blick über `StationLayout.LooksAtSwitch`, weil Kollider der fliegenden Station dem Bild nachhängen) stellt die Crew sie selbst: `ShutCupola` setzt den Wunsch, `StepShutters` fährt Klappen und
  Hebel dorthin. Gäste senden `cupola`, der Host antwortet mit `CrewPacket.cupolaShut` in jedem Zustand; nie gespeichert. Der erste Blick
  (`PlanetReveal.HoldsShutters`) hat Vorrang.

### Raumstation: Finish und Raumlicht

- **Finish:** `Resources/FieldFinishStation.shader` baut auf `FieldFinish.hlsl` (`PH_STATION_FINISH`): Flächentexturen, leichte Abnutzung
  (Abplatzer an Kanten, Griffspuren, Ruß um den Drehteller; kein Rost) und der Pass `PHInkMask`. Schalter `_PH_ROOM` innen,
  `_PH_STATION` außen. In der Industrieliste (`IndustrialPalette`) steht die Station weiterhin nicht: Das abgenutzte Metall machte ihr Weiß zu Stahl.
- **Raumlicht nach Ort:** `Art/Shaders/RoomLight.hlsl` greift am Anfang von `PlanetToonLightAnchored`. Was in einem Raum steht (Wand, Werkzeug, Figur,
  Fahrzeug auf dem Teller), bekommt das Licht seiner Lampen, egal mit welchem Material. Kästen aus `StationLayout.Rooms` (Boden- und Deckenkollider),
  Lampen und Stimmung je Raum aus `RoomLightRules` (rein); `Station/RoomLight` setzt die Globals nur, solange jemand in der Nähe ist.
  Auf dem Planeten ist `_PH_RoomOn` 0. Einen Raum schaltet niemand am Material.
- **Regler:** Gruppe „Raumstation“ in `ShaderLookSettings` (Linien, Abnutzung, Ruß, Raster, Grundlicht, Lampen, Hüllenweiß, Dunst).

### Fensterplanet

- **Karten:** `Art/PlanetSurfaceMaps` rechnet auf der Grafikkarte (`Resources/PlanetSurfaceBake.shader`, Mathematik in `PlanetSurface.hlsl`) vier
  Würfelkarten: Farbe, Normalen, Nachtlicht, Wolken. Quelle sind Höhen, Biome und Becken der gebackenen Welt, der Abbau (`PlanetGlobe.Dug`),
  der Wasserstand und die Lampen der eigenen Basis; keine Bilddatei. Je Schritt entsteht eine Würfelseite einer Karte. Kantenlänge 512, 1024 oder 1536
  nach Qualitätsstufe und Grafikspeicher. Graben und Pumpen backen Farbe, Normalen und Nachtlicht neu, die Wolken bleiben. Der Speicher
  wird nach dem Verlassen der Station wieder frei.
- **Bild:** `WindowPlanet.shader` (Boden, Meer mit Sonnenglanz, Wolkenschatten, Nacht), `WindowPlanetClouds.shader` und `WindowPlanetHalo.shader` (Luft)
  teilen sich `WindowPlanetLight.hlsl`; Vorbild der Werte ist das Material des Planeten. Die Kugel liefert nur noch die Form. `WindowPlanetRules.Satellite`
  dämpft die Spielfarben. Den Himmel an Bord malt `SpaceSky.hlsl`; Schussflug und Finale behalten ihren eigenen.
- **Sonne an Bord:** `WindowSunRules` (rein): ein Umlauf ist ein Tag, die Nacht ist kurz. Sie folgt allein aus der Umlaufphase, die der Gast ohnehin hat,
  und wirkt nur im Bild an Bord (`PlanetAtmosphere.SetSpaceSun`, `ClearSpaceSun`); am Boden scheint die Sonne des Bodens.
- **Erster Blick:** `PlanetReveal` + `PlanetRevealRules` (rein). Bis dahin sind Klappen zu und Hologramm aus. Beim ersten Schritt in die Kuppel gehen die Lampen
  aus, die Klappen öffnen über der Nachtseite, dann geht die Sonne hinter dem Planeten auf. Die Steuerung bleibt frei; wer geht, bekommt sofort den
  Normalzustand. Gemerkt als `TutorialSeen.Planet` in `tutorial.json`. „Bewegung reduzieren“ öffnet die Klappen ohne Fahrt.
- Weltkarte, Fernschale und Finale nutzen die Karten nicht.

## Trailer (Stand 26.12.2026, nur Editor und Werkzeuge; Spielstand v35 unverändert)

Der Trailer wird im laufenden Spiel gedreht (ENTSCHEIDUNGEN #541). Nichts davon läuft im Spiel mit.

- **Aufnahme (`Assets/_Game/Editor`, Editor-Assembly):** `TrailerShots` (jede Einstellung eine Methode, Menü **Planet Harvest → Trailer**),
  `TrailerFilm` (Ablauf einer Einstellung: Aufbau, Gelände laden, Probelauf, Vorlauf, Aufnahme in 3840×2160 mit 60 Bildern/s nach
  `Builds/Trailer2/shots/<Name>` samt Bericht `<Name>.json` mit Kameramaßen und gespielten Klängen), `TrailerPath` (Kamera als
  Spline, rein aus der Bildnummer), `TrailerDetail` (höchste Detailstufe, Gelände einfrieren, Fernschale und Sonne festsetzen,
  Tore je Bild), `TrailerKit` (Figuren, Fahrzeuge, Graben, Ich-Sicht), `TrailerPlanet` + `TrailerAir.shader` (Ersatzplanet für
  Ansichten von außen), `TrailerExport` (Weltdaten für den Bausatz).
- **Naht in der Runtime:** Sichtweiten von Pflanzen, Gras, Strahlen, Robotern, Pumpen und Brocken sind statische Felder mit den
  alten Werten (`FloraRenderer.FixLevel`, `GrassRenderer.Radius`, `BeamNetwork.NearRange` …). Nur die Aufnahme setzt sie.
  Dazu `FinaleCutscene.ShakeTime`: Das Wackeln des Finales läuft im Spiel in Echtzeit (Feld leer), in der Aufnahme nach Filmzeit,
  weil ein 4K-Bild länger als ein Sechzigstel braucht und aus dem Wackeln sonst Zittern würde.
- **Ersatzplanet:** `Tools/Blender/trailer/build_ersatzplanet.py` rechnet aus `Builds/Trailer2/ersatzplanet/basis` (1281² je
  Würfelfläche, geschrieben von `TrailerExport`) ein Feinrelief und eine Wolkenschicht; Küsten, Plätze und Pflanzflächen bleiben.
  `TrailerPlanet` baut daraus 1536 Kacheln mit dem Material der Fernschale (Vertexfarben nach deren Vertrag) und kann Krater
  einrechnen (`Carve`). Keine Datei davon liegt unter `Assets/`.
- **Schnitt und Ton (`Tools/Trailer`):** `edl.py` (Schnittliste, Titel de/en, Musikpunkte, Geräusche), `cut.py`, `render.py`,
  `mix.py`, `titles.py`, `check.py`, `music.py` (Partitur, reine Synthese), `qc.py`/`sheet.py` (Prüfung der Einstellungen),
  `despeckle.py` (bessert Leuchtpunkte aus, die nur ein einziges Bild lang da sind; schlägt vor, ausgebessert wird nur Bestätigtes;
  `--calm` beruhigt einen klein gesehenen, funkelnden Planeten).
  Jedes Quellbild ist genau ein Filmbild. Aufrufe: `Tools/Trailer/README.md`.

