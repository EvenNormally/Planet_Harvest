# Technische Architektur

## Spielbare Erd-Szene

`EarthVoxelGrid` sampelt das feste Dichtefeld. `VoxelData` führt entfernte Materialzellen und aktualisierte Dichten. Der Surface-Net-Mesher von `VoxelPlanet` berechnet gemeinsame Randvertices aus benachbarten Samples. Ein Schnitt markiert die betroffenen Chunks einschließlich ihrer Randnachbarn. Pro Frame werden bis zu vier Meshes und Collider aktualisiert. Vollständige Wiederherstellung aktualisiert die betroffene Geometrie vor dem Versetzen der Spieler.

`DrillStroke` bucht jeden abgebauten Kubikmeter in genau einen Rucksack. `EarthFreight` verbucht den Frachtwert bei Ankunft im Orbit und führt exportierte Volumen pro Material. `ExpeditionCrew` betreibt dieselben Regeln im Solo- und Hostbetrieb. Ein Gast sendet Bewegungszustand und Bedienabsicht. Der Host prüft den Zielstrahl, die Werkzeugreichweite, den Takt und die freie Kapazität. Eine geordnete TCP-Verbindung überträgt beim Beitritt einen vollständigen Snapshot und danach die neu entfernten Zellen. Beim Laden wechselt die Weltgeneration für ausstehende Netzwerkbefehle.

Der komprimierte Spielstand enthält Weltkennung mit Seed, Generatorversion und Einstellungen, Zelldeltas, zwei Crewplätze und die Liftbuchhaltung einschließlich Flugphase. Die Vollprüfung vergleicht die entfernte Menge jedes Materials mit den Rucksäcken, Behältern und ausgelieferten Mengen. Geschrieben wird zuerst in eine temporäre Datei, danach atomar mit Sicherung des Vorgängers.

## Materialien, Elevator-Aufträge und Planetenfortschritt

`MaterialDefinition` (ScriptableObject, `ScriptableObjects/Materials/`) beschreibt je Material Anzeigename,
Dichte in kg/m³, Credits pro m³, Containervolumen, Containertyp und Farbe. Schlüssel bleibt der
`MaterialId`-Enumwert; seine Zahlenwerte sind Save- und Netzformat und werden nie geändert.
`ElevatorContractSet` (`ScriptableObjects/ElevatorContracts_Akt1.asset`) listet die lieferbaren Materialien
(Reihenfolge = Container am Lift) und die geordneten Aufträge mit Mindestmengen mehrerer Materialien und
einmaligem Abschlussbonus. Der Elevator-Prefab referenziert das Asset und erzeugt daraus ein reines
`FreightProgram` ohne Unity-Objektbezüge.

`ContractLedger` führt die im Orbit angekommenen Volumen pro Material. Aufträge werden der Reihe nach aus
diesen Summen bedient: ein Auftrag verbraucht genau seine Mindestmengen, Überschuss bleibt für spätere
Aufträge stehen. Lieferungen zwischen Stufen sind damit erlaubt, zahlen Volumen-Credits und gehen weder
verloren noch werden sie doppelt gezählt. Der Bonus eines Auftrags wird genau einmal gezahlt; der Spielstand
speichert dafür die Zahl bereits vergüteter Aufträge. Volumen-Credits werden kumulativ und ganzzahlig
(Tausendstel-Credits) abgerundet, sodass Teillieferungen denselben Betrag wie volle Container ergeben.

`PlanetProgress` misst die globale Quote als Orbitvolumen relativ zum ursprünglichen festen Planetenvolumen
und weist Kabine (im Flug), Lift-Container und Rucksäcke getrennt aus. Das HUD zeigt Auftrag, Teilmengen,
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

## Platzierung (Planets/Placement)

Ein Regelwerk für alles, was auf dem Planeten steht. `PlacementService` ist reine Berechnung über eine
`IPlacementGround`-Schnittstelle (Strahl gegen das Terrain): Wand-/Deckenprüfung am Zielpunkt, Reichweite, Rahmen auf der
radialen Planet-Hochachse mit Yaw, freier Himmel über dem Platz, Mehrpunktprobe über den Footprint (Raster bzw. Ringe),
Ausgleichsebene (Neigung, Rauheit), Fuß auf dem höchsten Kontakt minus Sinktiefe, Fundament bis unter den tiefsten Kontakt,
danach die Regeln des Aufrufers. Ergebnis ist ein `PlacementResult` (Pose, Fundamenttiefe, Lokalisierungsschlüssel des
Grundes). `PlanetPlacement` verbindet das mit der Szene: Terrain-Layer `Terrain` (nur Voxel-Chunks), Überlappung gegen alle
anderen Layer, Schutzzonen (Elevator-Kernanker, Pad), freizuhaltende Flächen (Plattform, Brücke, Jetpack-Dock, Containerring mit Laufweg), Wasser,
und eine Standortsuche (`Site`) für vom Spiel gesetzte Objekte. Footprints liegen im `PlacementCatalog`
(`ScriptableObjects/PlacementRules.asset`). Nutzer: Elevator, Teleporter-Pad, Pumpe, Sammeltrichter, Traktormasten,
Bohrroboter, Fahrzeuge (Parken/Absteigen), Basis-Deko. `Grounding` baut nur noch das sichtbare Fundament einer bestätigten
Pose. Der Baumodus (`Mining/BuildPlanner`) zeigt einen Ghost (`PlacementGhost`) mit derselben Auswertung; ein Gast sendet
Ziel, Normale und Yaw planet-lokal, der Host prüft mit derselben Funktion und meldet das Ergebnis zurück. Gespeichert wird
die bestätigte Pose (Spielstand Version 7).

## Space Elevator v3 (Logistics)

Modell aus `BlenderExports/SpaceElevator` mit Importskala 0,55 (`SpaceElevatorModel.Scale`). `Editor/SpaceElevatorImport`
liest die `ph_*`-Properties in `Art/ModelPart`, macht aus `COL_*` Collider (Keep-out nur als Volumen) und baut das Prefab mit
LODGroup; LOD1/2-Teile hängen unter ihrem LOD0-Teil, Folgeteile (`ph_follows`) unter dem bewegten Teil.
`SpaceElevatorRig` liest alle Maße aus dem Modell (Plattformradius, Deckhöhe, Kabinenweg, Keep-out-Zylinder, Einspeisung)
und steuert Turmsegmente, Krone/Tether, Kabine mit Schranke, Leuchten, Rollen, Statusanzeigen und die Brücke (Port von
`plan_chain` gegen das echte Gelände). `EarthElevator` verbindet das mit `EarthFreight`: Die Container stehen im
Containerring am Boden (`ElevatorYardLayout`, rein geometrisch + Bodenprüfung auf dem Startgelände, 12 reservierte Plätze,
je Platz Platzierungsregeln und Fundament), die Kabine fährt die Ladung mit `LegProgress` (erste 25 % = Beladung).
`CargoStream` zeigt den Materialstrom Trichter → Container → Kabine aus beobachteten Zustandsänderungen. Im Koop folgen
Replikate allein dem synchronisierten Frachtzustand.

## Große Welt, Chunk-Speicher und Streaming (Stand 30.11.2026)

Planet r 150 m (`StarterEarth.asset`, Generator 6 in `EarthPlanetField`): Landekappe ohne Relief bis 30° um den Pol,
Hügel/Bergkämme, Pilzwald, Felsfelder, die Alien-Biome Kristallsteppe, Leuchtsumpf, Tentakeldschungel und Sporenfelder
(`SurfaceBiome`; Bodenfarbe über den Blaukanal der Vertexfarbe im `EarthTerrain`-Shader), Seeliste `Lakes`
(`LakeBasin`: Bergsee plus fünf große Seen, Land ringsum eingeebnet); Höhlennetz aus Kapseln (Galerien mit Kammern, Kristallkavernen) in einem
16-m-Bucket-Raster, damit eine Dichteabfrage nur nahe Höhlen prüft; Erze nach Tiefe in Akt-Reihenfolge.
`EarthVoxelGrid` klassifiziert jeden 16³-Chunk aus den Feldgrenzen (Luft/Fels/gemischt). Luft und unberührter Fels
haben keine Daten und antworten aus dem Feld; gemischte Chunks werden beim Start parallel gesampelt, angebaute Chunks
beim ersten Abbau. Je Chunk ein Abbau-Bitset; `ChunkDeltaCodec` schreibt daraus komprimierte Deltas (Spielstand v9,
Beitritts-Snapshot in `terrain`-Paketen zu ≤ 256 Chunks). Meshes: alle Oberflächenchunks beim Start, danach nur
geänderte unter dem Frame-Budget. Deko wird über 28-m-Sektoren ab 95 m Kameraabstand ausgeblendet.

Entwicklermodus (`Core/DeveloperMode`, nur Editor, Development-Build oder `-ph-dev`): IMGUI-Panel (F12) und Flug
ohne Kollision (`RadialPlayer.Flying`, F6). Abkürzungen setzen `DeveloperMode.Tainted`; das landet als `developer`
im Spielstand v12 und schaltet für diesen Stand die Materialbilanz ab.
`Progression/Balancing/CampaignModel` ist das Rechenmodell der Kampagnendauer (Docs/Balancing).

## Space Elevator v4: Plattform, Ports, Absenken

Modell `BlenderExports/SpaceElevator/Scripts/se_build_v4.py`, Import Maßstab 1. `SpaceElevatorRig` liest Plätze
(`SE_Slot_XX`), Ports (`SE_Port_XX` mit Ring/Licht/Schild), Teleskopbeine (`SE_Leg_XX`) und beide Rampen aus dem
Modell. `EarthElevator` stellt die Container auf die Deck-Plätze (Reihenfolge = Programm), der Trichterplatz trägt den
Annahme-Trichter. `BeamNetwork` verwaltet mehrere `BeamLine`s; eine Kette verbindet sich mit dem Port in 10 m
Reichweite ihres letzten Masts, ihr Trichter nimmt dann nur dessen Material, `PortSink` lädt nur dieses Material in den
Container. `PlatformLowering` (rein) entscheidet Auslöser und Zieltiefe, `EarthElevator.UpdatePlatform` führt
Warnung, Ankerfreigabe (`EarthFreight.DeliverDirect`) und Absenken aus; Kabinenfahrten warten (`EarthFreight.Hold`).
Spielstand v10 (Kettenliste mit Ports), v11 (`platformDrop`). Koop: Host entscheidet, Gast folgt dem Zustand.

## Versand und Freischaltung (Progression)

`EarthFreight` (rein, ohne Unity-Objekte): `Unload(pack)` sortiert einen Rucksack in die Container (Annahme-Trichter,
Marker `ElevatorIntake`), `Load` lädt ein Material (E am Container, Traktorstrahl), `Ship`/`ShipContract` stellen Fahrten in
die Warteschlange (Terminal, Marker `ShippingTerminal` am Turmfuß), `SetAutoShip` je Container; bei Abfahrt wandert die
Containerladung in `CabinLoad`. `MaterialUnlocks` ist der einzige Freischaltungszustand (Bitmaske; Stufe = erster Auftrag,
der ein Material verlangt, oder Entdeckung im Rucksack) für Container, Erzliste, Inventar, Versandmenü und Sortierung.
Koop: Gast sendet `unload`, `load`, `ship` (Material oder −1 = Auftrag), `autoship`; der Host prüft Nähe (Trichter bzw.
Plattform) und Freischaltung mit denselben Funktionen und synchronisiert den Frachtzustand. Spielstand Version 8.

## Hotbar (Player)

`Player/Hotbar` (rein) setzt die Kacheln aus Besitz und Freischaltung zusammen: Werkzeuge, Restscanner, Gebäude (nie
Materialien). `FieldEquipment` hält Auswahl und Handmodelle, `EarthMining.UseHotbar` führt aus (ausrüsten, scannen,
Baumodus über `BuildPlanner`).

## UI

`UiKit` + `UI/UiLayout`: Textrollen (Wrap, Auto-Size-Grenzen), `AutoBox` (Box wächst mit dem Text), `FitToScreen` (Panels
passen bei jeder UI-Skalierung), `HudScaler` (HUD mindestens 1080×600 Layoutpixel), `SafeArea`, Tasten-Chips, Kontrast-
Hilfen. Meldungen laufen über `EarthMining.Notify` in den `Toaster` (eigener Bereich). Alle sichtbaren Texte kommen aus
`Localization` (Schlüssel) bzw. `Localization.Data` (Datentexte, Deutsch als Autorensprache).
Vollbildmenüs im Stil von `Docs/Art/Referenzen/Referenz_Inventar.png` bauen auf `ScreenKit` auf (Panel mit Cyan-Rand,
aktive Pille cyan, Fortschritt orange, Pips): `InventoryScreen` (vier Reiter, Raster, Detailkarte, `InventoryPreview` mit
eigener Kamera nur bei offenem Rucksack-Reiter), `ShippingMenu` (Terminal), `BankMenu`. HUD-Bausteine: `OreList`
(freigeschaltete Rohstoffe, ab 7 zweispaltig), `HotbarView` (HUD und Inventar). Icons kommen aus `IconLibrary`
(`Editor/IconBaker` rendert sie aus den Blender-Modellen), Rückfall `IconKit`.

## Weitere Entwicklungsrichtung

## Systemgrenzen

| Bereich | Verantwortung und Schnittstellen |
| --- | --- |
| Core | Einheiten, IDs, Lebenszyklus; keine Abhängigkeit von UI |
| Player | Input-Actions, Bewegung und Kamera; nutzt austauschbare Gravitation |
| Planets | Seed, Radius, Biome, radiales Gravitationsfeld |
| Voxel | Chunk-Koordinaten, Dichtefeld, Materialanteile, Meshing, Dirty-Queue |
| Mining | Werkzeugabfrage, Dichteänderung, tatsächliches entnommenes Volumen |
| Logistics | Container, Transport und Space-Elevator-Aufträge |
| Economy | Preise, Transaktionen, Credits; keine Mesh-Abhängigkeit |
| Progression | Freischaltungen und Upgrades über Konfigurationsdaten |
| UI/Audio/Art | Darstellung von Zuständen und Ereignissen |
| ScriptableObjects | Unveränderliche Definitionen für Material, Werkzeug und Planet |

Konkrete Interfaces erst bei Implementierung einführen, etwa ITerrainEditor und IMaterialStorage. Vorhanden:
`IPlacementGround` (Planets/Placement) für Bodenproben der Platzierung.
`IGravityProvider` existiert seit dem Raumstation-Hub (`Planets/IGravityProvider.cs`): `PlanetGravity` (radial) und
`Station/StationGravity` (Deck der umlaufenden Station, liefert Trägergeschwindigkeit und -drehung); `RadialPlayer`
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

## Szenen und Zusammenarbeit

Die Erd-Szene ist die einzige vorhandene Spiel- und Build-Szene. Künftig getrennte Bootstrap-, Planet-
und Test-Szenen, modulare Player/Tool/Container-Prefabs. Szeneigentümer pro Aufgabe abstimmen.
Der aktuelle Netzwerkumfang sind ein Host und ein beitretender Gast (bis 4: Ticket M5-01).
