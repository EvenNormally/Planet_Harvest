# Planet Harvest · Entwicklungsplan „Logistiknetz"

Auftrag: `~/Claude-Inbox/20261221-165435-6de12039ccaf66cb/auftrag_logistik_plan.txt` (21.12.2026).
Stand der Analyse: Branch `feature/testwelt` @ `e8dec59`, Spielstand v26, Entscheidungen bis #286.

## Context

Die Logistik besteht heute aus einzelnen, streng linearen Traktorstrahl-Ketten (Trichter → Masten → genau ein Ziel).
Verzweigen und Zusammenführen geht nur über 2×2-Rastergebäude (Sortierer, Zusammenführer), es gibt höchstens 64 Masten
auf dem ganzen Planeten, keine Gesamtübersicht, keine Lagerregeln, keinen Umschlag für Fahrzeuge und keine Drohne, die
Roboterkisten leert. Der Auftrag verlangt, daraus ein vom Spieler geplantes, zusammenhängendes Netz zu machen, das
einfach zu verstehen und schwer zu optimieren ist, ohne dem Spieler die Planung abzunehmen (kein globales autonomes
Netz, keine Autopiloten, keine Förderbänder).

Dieser Plan ist das Ergebnis des Planmodus: Analyse, Konzept, Zahlen, Tests und eine Reihenfolge in kleinen, einzeln
spielbaren Phasen. Es wird noch nichts implementiert. Kennzeichnung im ganzen Dokument: **[IST]** = vorhanden und im
Code nachgelesen, **[NEU]** = Vorschlag dieses Plans, **[OFFEN]** = Entscheidung des Nutzers nötig (Kapitel 17).

Erster Schritt nach der Freigabe: diesen Plan als `Docs/Design/LOGISTIKNETZ_PLAN.md` einchecken (Branch
`feature/logistiknetz`, abgezweigt von `feature/testwelt`, weil die Testwelt gebraucht wird) und die freigegebenen
Entscheidungen ab #287 in `ENTSCHEIDUNGEN.md` eintragen.

---

## 1. Analyse des Ist-Zustands

### 1.1 Strahlnetz [IST]

| Thema | Befund | Fundstelle |
| --- | --- | --- |
| Modell | `BeamNetwork` hält eine Liste unabhängiger `BeamLine`s. Jede hat einen `BeamChain` (Slots mit Material und Volumen, 4 Slots je Abschnitt), höchstens 8 Quellen (`Feeders`) und genau ein Ziel (Port oder Gebäude). | `Logistics/BeamNetwork.cs:169-262`, `BeamChain.cs:47`, `BeamLinks.cs:94` |
| Topologie | Streng linear. Kein Mast gehört zu zwei Ketten. Vereinen nur am Zusammenführer (4 Eingänge), Teilen nur am Sortierer (3 Auslässe). Kreise werden abgelehnt. | #233, #238, `BeamLinks.Reaches` |
| Takt | 0,5 s je Schritt, über `Time.deltaTime` aufsummiert, ohne Obergrenze beim Nachholen. Quellen übergeben alle 0,25 s. Nur Host/Solo rechnet. | `BeamChain.Step:258-335`, `BeamNetwork.cs:703-732, 2212-2232` |
| Leistung | Mk I–IV: 120 / 480 / 1 920 / 4 800 m³/min, Reichweite 8 / 12 / 16 / 20 m, Mast 40 / 160 / 640 / 2 560 Cr. Jeder Knoten hat seine Stufe, die Kette ist so schnell wie ihr schwächster Knoten. Wasser ×5. | `BeamTiers.cs:25-34`, #160, #197, #244 |
| Gemische | Ein Material je Slot. Der Trichter lädt immer die **kleinste `MaterialId` zuerst** (keine Fairness). Eingelassen wird nur, was am Ziel Platz hat (`BeamIntake.Room`); ein abgelehntes Kopfpaket hält trotzdem alles dahinter auf. | `BeamChain.cs:317-329`, `BeamNetwork.cs:145`, #204 |
| Rückstau | Kopf bleibt stehen (`Blocked`), Kette und Trichter füllen sich, Quelle wartet. Nichts geht verloren. | `BeamChain.Step` |
| Im Transport | Volumen liegt in echten Inventaren (`Lane`, `Hopper`) und steht im Spielstand (`BeamChainSnapshot.slots/volumes/hopper`). | `BeamChain.cs:15-34, 511` |
| Reichweite | Reiner 3D-Abstand, **keine Sichtprüfung** zwischen Masten. Masten und Trichter brauchen 30 m freien Himmel (`PlacementRules.asset`), stehen also nicht in Tunneln. Mk IV schwebt bis 12 m über Baugrund. | `BeamNetwork.cs:1717-1728`, `BeamTiers.cs:20` |
| Bodenverlust | Masten sinken radial; ruhende Ketten werden reihum geprüft (eine je Physikschritt). Nach dem Absenken der Plattform `Reevaluate`, Ketten werden nie für den Spieler umgelegt (#188). | `BeamNetwork.FixedTick`, `EarthMining.cs:698-707` |
| Kennung | Ketten haben **keine feste Kennung**: Listenindex plus „gesehene Knotenzahl". Ein globaler `active`-Index für die Kette im Bau, geteilt von der ganzen Crew. | `ExpeditionCrew.cs:1137-1152`, `BeamNetwork.cs:279` |
| Mastlimit 64 | `BeamSettings.maximumMasts` (`Range(2,64)`), geprüft in `ChainRule`, `NodeRule`, Kartensperre, Spielstandprüfung. **Kein Formatgrund**, sondern Bildzeit: 64 Masten kosten 0,22 ms (Budget 0,10 ms, QA-010), im Editor 1,6–1,9 ms bei 39–43 Ketten (QA-018, größter Einzelposten). | `BeamSettings.cs:20`, `BeamNetwork.cs:1241, 1278, 1876` |
| Darstellung | Je Knoten ein GameObject mit Modell, je Abschnitt ein Zylinder; jede Layoutänderung baut die **ganze Kette** neu. Fracht instanziert (`BeamCargoRenderer`, keine Objekte je Stück). | `BeamNetwork.cs:2260-2373`, `BeamCargoRenderer.cs:59-89` |
| Anzeige | `BeamLineStatus` (m³/min über 10 s, Engpass, Rückstau, Bruchstelle) nur für die anvisierte bzw. neueste Kette; acht Verknüpfungszustände (#243). Keine Gesamtübersicht. | `BeamFlow.cs:26`, `EarthHud.cs:885-975` |

### 1.2 Gebäude [IST]

| Gebäude (`BuildingKind`) | Speicher m³ | Preis je Stufe | Ab Auftrag | Ein/Aus | Limit | Einstellungen |
| --- | --- | --- | --- | --- | --- | --- |
| Pufferlager (3), 2×2 | 400 / 1 600 / 6 400 | 250 / 1 500 / 9 000 | 3 / 6 / 10 | 1 / 1 | 8 | nur an/aus |
| Sortierer (7), 2×2 | 200 je Material | 600 | 3 | 1 / 3 | 5 | je Auslass Aus, Filter, Anteil 1–9, Rest |
| Zusammenführer (13), 2×2 | 40 / 160 | 300 / 1 800 | 3 / 7 | 4 / 1 | 12 | keine |
| Kugeltank (12), 2×2 | 500 / 2 500 (Wasser) | 200 / 1 500 | 2 / 6 | 4 / 1 | – | keine |
| Drohnensender (14), 3×3 | 80 / 240 / 480 | 1 500 / 6 000 / 18 000 | 5 / 8 / 11 | 4 / – | 6 | Empfänger, Maske, Startregel |
| Drohnenempfänger (15), 3×3 | 120 / 400 / 800 | 1 000 / 4 000 / 12 000 | 5 / 8 / 11 | – / 1 | 6 | – |
| Hangar (8), 3×3 | Drohnenpuffer 30 / 80 / 200 | 6 000 / 40 000 / 150 000 | 10 / 13 / 15 | – | 2 | an/aus; nicht am Strahlnetz |

Katalog ist eine Tabelle im Code (`Buildings/BuildingCatalog.cs:217-275`), `BuildingKind` ist Save- und Netzformat
(letzter Wert 15). Zustand rein in `BuildingLedger` (höchstens 256 Gebäude), Regeln rein in `BuildRules`, Szene in
`BuildingRegistry`. Gebäude schieben nie: `BeamNetwork.SupplyFromSources` zieht reihum nach längster Wartezeit, ohne
Priorität. Einstellungen sind ein untypisiertes `int[]` fester Länge (Sortierer 9, Sender 5) und nur für diese zwei
Arten erlaubt (`BuildingLedger.ValidConfig`).

### 1.3 Roboter, Drohnen, Fahrzeuge [IST]

- **Roboter** (`Machines/RobotCatalog.cs:223-239`): Präzision 240 m³/min, Kiste 48 m³; Flächenräumer 900, 80 m³;
  Großroboter 6 100, 600 m³. Die Kiste **ist** der Robotertrichter (keine eigene Bilanzzeile, #237), steht höchstens 24 m
  neben der Zone und wird nur auf drei Wegen leer: E (Rucksack), verknüpfte Kette (12 m), Rückbau. Volle Kiste = Roboter
  wartet.
- **Bergungsdrohnen** (Hangar): suchen ihre Ziele selbst (Inseln, Kapseln) und laden per Uplink-Regel direkt in die
  Annahme des Lifts; sie fliegen nie Material nach Hause (`Drones/DroneFleetState.cs:216-229`).
- **Kurierdrohnen** (#240): einzige Drohnen, die Ladung zwischen zwei vom Spieler gewählten Gebäuden fliegen. Buchung
  mit Platzreservierung beim Start, Ladung als eigene Bilanzzeile (`Buildings/CourierRules.cs`).
- **Fahrzeuge** (`Vehicles/VehicleUpgrades.cs:88-150`): Laderäume 120 m³ (Bike) bis 30 000 m³ (Transporter Stufe 4).
  Entladen mit E am Lift (sofort) oder in jeden Trichter in Reichweite über `BeamNetwork.Feed`, ohne Rate: ein
  Schwebefahrzeug füllt je Tastendruck nur den Trichter (6–384 m³). Transferstrahl des Transporters 250 m³/s.
  **Kein Weg belädt ein Fahrzeug aus einem Gebäude.**

### 1.4 Spielstand, Koop, Bilanz [IST]

- Spielstand v26: `JsonUtility` + gzip, atomar mit `.bak`; vor dem Schreiben volle Prüfung mit Bilanz
  (`Core/ExpeditionSnapshot.cs:664-766, 856-867, 899-919`). Migration als Kette `if (version == n) {…}` in `Upgrade`
  (`:329-619`); seit v23 meist nur Markerschritte mit optionalen Feldern.
- Koop: Host sendet alle **0,1 s** `Capture(false)` als JSON, darin die **ganze Logistik mit jedem Slot jeder Kette**
  ohne Revisionssperre (`ExpeditionCrew.cs:720, 1520-1527`). Gebäude, Kapseln, Baufelder reisen nur bei geänderter
  Revision, Drohnen als kompakte `DroneView`-Liste. Gemessen 367 KB/s mit einem Gast (QA-018). Beim Gast springt die
  Fracht im 10-Hz-Takt, weil `moved` und Takt dort nicht laufen.
- Bilanz: `Booked(m)` summiert Rucksäcke, Container, Kabine, Orbit, Ketten, Roboterkisten, Laderäume, Kapseln,
  Gebäudeinhalte, Kurierladungen, Drohnenpuffer. Geprüft nur bei vollem Zustand (Speichern, Laden, Beitritt); im Betrieb
  prüfen nur Testwelt und PlayMode-Sonden.
- Lift: eine Kabine, 10 Fahrten/min, je Fahrt ein Container. Stein: 120 → 480 → 1 200 → 3 000 → 12 000 → 30 000 m³/min
  nach 0 / 4 / 6 / 9 / 12 / 15 Aufträgen (`Progression/LogisticsTiers.cs:14`). **Ein Strahl je Port.**

### 1.5 Tests und Testwelt [IST]

EditMode rund 1 073 Tests (2–3 min), PlayMode rund 220 (43 min). Testwelt: 43 Stationen, davon 41 aktiv, Logistik an
41–4B (Nummer 47 ist frei), Gesamtkette 81, Gast-Probe 91, Rundlauf 101, Last 111. Station = `TestStation`-Klasse mit
`OnBuild`, `Collect`, Szenarien, `Budget`; Ampel aus `StationReport`. Kein nachgebildeter Transport: Koop-Tests laufen
über echtes Loopback-TCP (`TestWorld/GuestProbe`).

---

## 2. Wiederverwendbare Systeme

| Baustein [IST] | Wiederverwendung im Plan |
| --- | --- |
| `BeamChain`-Schrittregel (Slots, Stufe je Knoten, Paketteilung, echtes `Lane`-Inventar) | Regel und Zahlen bleiben; sie wandert von „eine Liste je Kette" auf „Slots je Kante" eines Graphen. Die Klasse dient als Referenz für einen Differenztest. |
| `BeamTiers`, `BeamSettings`, Lizenzmodell | unverändert, Stufentabelle wird nur ergänzt. |
| `IBeamEndpoint`, `IBeamSource`, `BuildingEndpoint`, `BufferSource`, `RobotBoxSource`, `WaterSource`, `PortSink` | bleiben die Anschlüsse der Geräte; bekommen Nachfrage-Maske und Ratenzähler. |
| `BeamLinks` (reine Regeln, Kreisprüfung), Verknüpfen-Modus, `LinkOverlay`, acht Zustände | Kreisprüfung und Marken werden auf den Graphen erweitert, der Modus bleibt für Zubringer. |
| `PlacementService`, `VoxelGround`, `SupportCheck`, `SupportWatch` | Bodenprüfung der Streckenplanung und ereignisgesteuerte Bodenüberwachung der Masten. |
| `PlacementGhost` (`Circle`, `Link`, `Feed`), `BuildPlanner.SnapToRange`, `StationKit.Chain` (Versatzsuche 0 / ±1,5 / ±3 m) | Grundlage der Streckenvorschau und der automatischen Maststellung. |
| `BuildingCatalog` → `BuildingLedger` → `BuildRules` → `BuildingRegistry`, `BuildingSheet`, `DevicePart` | Muster für alle neuen Gebäude und Fensterteile. |
| `SorterSplit` (Defizitverfahren ohne Zufall) | Verteil- und Vorrangregel für Knoten, Sortierer, Zusammenführer. |
| `CourierRules` (Phasen, Reservierung beim Start, eigene Bilanzzeile), `CourierViews`, `DroneRig` | Buchungsmuster und Darstellung der Sammeldrohnen. |
| `DroneFlight` + `IDroneWorld`/`SceneWorld` (Großkreis, radial, geländebewusst, ohne Physik) | Flugbahn der Sammeldrohnen. |
| `VehicleBay.Transload` (reine, ratenbegrenzte Umladung), `VehicleBay.Transfer`-Schleife | Kern des Frachtdocks. |
| `SalvageCapsules`, `EarthMining.RemoveWithLoad` | jeder Rückbau mit Inhalt, auch für neue Geräte. |
| `Revision`/`ContentRevision`, `DroneView`, `FrameFragments` | Vorlage für Topologie-/Inhaltsabgleich und kompakte Kantenansichten im Koop. |
| `ScreenKit`, `UiKit`, `TeleportScreen` (kleinstes Vollbildmenü), `SurveyMarkerView`, `GridOverlay`, `ZoneOutline` | Logistikübersicht, Weltmarkierung, Arbeitsbereiche. |
| Testwelt (`TestStation`, `StationKit`, `StationReport`, `TestWorldLedger`, `TestWorldMeter`, `GuestProbe`) | alle neuen Abnahmen. |
| `FrameMeter`, `AllocationProbe` | Leistungs- und Allokationsgrenzen als Tests. |

---

## 3. Schwachstellen

1. **Lineares Listenmodell.** Slots, Stufen und Links sind nach Position indiziert; Abzweig, Einmündung und gemeinsame
   Hauptleitung sind ohne neuen Kern nicht möglich.
2. **Keine festen Kennungen** für Ketten und Knoten, ein globaler `active`-Index für alle Spieler: zwei Bauende stören sich.
3. **Unfaire Materialwahl** (kleinste `MaterialId` zuerst) und Kopfblockade bei Gemischen.
4. **Mastlimit 64** bei 0,22 ms für 64 Masten; die Kosten liegen in Szene und Anzeige, nicht im Format: lineare Suchen je
   Frame (`FindSource`, `LineAt`, `IsConnected`), ein Objekt je Knoten, Neuaufbau ganzer Ketten, Bodenprüfung reihum.
5. **Koop sendet alle Slots 10-mal je Sekunde** als JSON und allokiert dabei; Gäste sehen springende Fracht und keine Raten.
6. **Zeitverhalten:** Schrittzahl ohne Deckel nach einem Ruckler, Reihenfolge zwischen Netz, Gebäuden und Lift nicht festgelegt.
7. **Kleine harte Grenzen:** `HoveringMask` kennt nur 31 Knoten je Kette (latenter Fehler schon heute), `portFlow[32]`,
   `MaxEndpointChains = 64`, 8 Quellen, 4 Eingänge, Sortierer fest mit 3 Auslässen.
8. **Lager ohne Regeln:** kein Filter, kein Mindest-/Höchstbestand, ein Eingang, `Room = long.MaxValue`.
9. **Keine Raten je Gebäude oder Auslass**, keine Gesamtübersicht, HUD zeigt nur eine Kette.
10. **Einstellungen:** `int[]` fester Länge, zwei Gebäudearten, Texte auf 128 / 96 Zeichen begrenzt.
11. **Fahrzeuge:** Entladen in Trichter ohne Rate und ohne Puffer; Beladen fehlt.
12. **Endgame-Deckel:** ein Strahl je Port mit höchstens 4 800 m³/min gegen 30 000 m³/min Kabine und 36 600 m³/min
    aus sechs Großrobotern. Infrastruktur lohnt spät weniger als das Abladen am Lift.
13. **Nebenbefunde:** `RobotTakers`/`RobotHopper.TrySpill` sind seit #237 toter Code; `ARCHITECTURE.md` nennt ein nicht
    mehr vorhandenes `BeamNetwork.TakeOver`; `Docs/Balancing/LOGISTIK.md` §2 und §5 sowie `DURCHSATZ.md` sind veraltet;
    ob die Finalabrechnung fliegende Kurierladungen erfasst, ist ungeklärt (#256).

---

## 4. Neues Gesamtkonzept [NEU]

### 4.1 Leitidee

Das Netz ist ein **gerichteter Graph ohne Kreise aus Knoten und Strahlabschnitten**, den allein der Spieler baut.
Jeder Mast kann ein **Knotenmast** werden: Dort münden Strecken ein oder zweigen ab. Kluge Regeln (Filter, Anteile,
Bestände) sitzen weiter in Gebäuden. Es gibt keine Wegsuche über das Netz hinaus: An jedem Knoten entscheidet nur die
dort eingestellte Regel, in welchen der vom Spieler gebauten Abgänge ein Paket geht.

```
Roboterkiste 1 ─▶┐
                 ├─▶ K1 ═══▶ K2 ═══ Hauptleitung (gemischt) ═══▶ [Sortierer] ─A▶ Eisenlager ─▶ Port Eisen
Roboterkiste 2 ─▶┘           ▲                                        │ B▶ Kupferlager ─▶ Port Kupfer
Sammelstation ──────────────▶┘                                        └─C▶ K3 ─▶ Port Stein
                                                                            └─Überlauf▶ Großlager
 ─▶ Strecke (Masten)   ═▶ Hauptleitung   K = Knotenmast   [ ] = Rastergebäude
```

### 4.2 Varianten des Kerns

| Variante | Vorteile | Nachteile | Urteil |
| --- | --- | --- | --- |
| A · Ketten bleiben, nur Gebäude verbinden (heute) | kein Umbau | jede Abzweigung braucht ein 2×2-Gebäude in einem Baufeld; kein gemeinsamer Strang; Limits bleiben | erfüllt den Auftrag nicht |
| **B · Graph aus Knoten und Kanten mit Slots (Empfehlung)** | bewährte Paketregel und Bilanz bleiben; Abzweig an jedem Mast; Rechenaufwand linear in Kanten; alte Ketten sind ein Sonderfall und wandern verlustfrei | Kern von `BeamNetwork` wird ersetzt (größter Einzelschritt, Kapitel 17) | **empfohlen** |
| C · Flussmodell (Raten statt Pakete, Lösung je Netz) | skaliert am besten | keine sichtbaren Pakete, Material im Transport nur genähert, Gemische und Reihenfolge schwer erklärbar, neue Bilanzlogik | abgelehnt |

### 4.3 Bausteine

| Begriff | Bedeutung | Status |
| --- | --- | --- |
| Sammeltrichter / Saugmast | Einstieg: nimmt Rucksack, Fahrzeug und bis 8 verknüpfte Quellen in 12 m | [IST], bleibt |
| Mast, Schwebeknoten | ein Eingang, ein Ausgang | [IST] |
| **Knotenmast** | Mast mit Weichenkopf: bis 4 Anschlüsse, davon höchstens 3 Abgänge; Regel Gleichmäßig, Vorrang oder Überlauf; Warteschleife | [NEU] |
| Strecke | zusammenhängender Lauf zwischen zwei Verzweigungen oder Enden; trägt Namen, wird als Ganzes aufgerüstet, umgedreht, abgebaut | [NEU] (abgeleitet) |
| Netz | Zusammenhangskomponente über Strecken, Zubringer, Gebäude und Drohnenrouten; trägt Namen | [NEU] (abgeleitet) |
| Anschluss | Ein- oder Auslass eines Geräts (Gebäude, Roboterkiste, Port, Dock, Sammelstation) | [IST] `IBeamEndpoint`/`IBeamSource`, erweitert |

### 4.4 Was bewusst nicht kommt

Keine Wegsuche zu unverbundenen Gebäuden, keine selbst entstehenden Strecken, keine Drohne mit freier Zielwahl, kein
Autopilot, keine Förderbänder, keine Umleitung ohne ausdrückliche Überlaufregel, kein automatisches Auskippen in Kapseln
im Betrieb.

---

## 5. Gebäude und Geräte

| Gerät | Status | Kern der Änderung |
| --- | --- | --- |
| Sammeltrichter, Saugmast, Mast, Schwebeknoten | [IST] | feste Kennungen, Teil des Graphen |
| Knotenmast | [NEU] | freies Gerät wie der Mast, entsteht direkt oder durch Anschließen einer Strecke an einen Mast |
| Pufferlager | [IST] erweitert | Stufen = klein / mittel / groß bleiben **Ausbaustufen** (gleiche 2×2-Fläche, kein Umsetzen); neu Lagerregeln, 1 / 2 / 3 Eingänge, 1 / 2 / 2 Auslässe |
| Materialsilo | [NEU], eigenes Gebäude | 2×2, hoch, **ein** Material (Wahl im Fenster), vierfaches Volumen zum Preis eines Lagers |
| Industrie-Großlager | [NEU], eigenes Gebäude | 4×4, 40 000 / 160 000 m³, 4 Ein- und 4 Auslässe; eigene Fläche und eigenes Modell rechtfertigen ein eigenes Gebäude |
| Kugeltank | [IST] | bekommt nur Auslassregeln (Mindestbestand, an/aus) |
| Sortierer | [IST] erweitert | neue Betriebsarten je Auslass (Kapitel 9.5), eigenständiger Überlauf |
| Zusammenführer | [IST] erweitert | Eingänge mit Vorrang, Anteil, an/aus, gemessener Eingangsleistung |
| Frachtdock | [NEU] | **ein** Gebäude für Ent- und Beladen mit Betriebsart (Kapitel 5.2) |
| Sammeldrohnenstation | [NEU] | eigenes Gebäude mit gemeinsam genutzter Drohnentechnik (Kapitel 10) |
| Drohnensender/-empfänger, Hangar | [IST] | unverändert; erscheinen in Übersicht und Logistikmodus |

### 5.1 Lager: Stufe oder eigenes Gebäude?

- **Stufen** für alles, was nur größer wird (Pufferlager I–III): kein Abriss, Inhalt bleibt, alte Stände unverändert.
- **Eigenes Gebäude**, wenn Grundfläche, Anschlusszahl oder Zweck sich ändern: Silo (ein Material, billig und groß)
  und Großlager (16 Zellen, vier mal vier Anschlüsse, Spätspiel).

### 5.2 Frachtdock: ein Gebäude oder zwei?

| Variante | Vorteile | Nachteile |
| --- | --- | --- |
| Zwei Gebäude (Entlade- und Beladestation) | Zweck auf den ersten Blick klar | zwei Modelle, zwei Katalogzeilen, doppelte Regeln und Tests; gleiche Geometrie |
| **Ein Frachtdock mit Betriebsart Entladen / Beladen (Empfehlung)** | ein Modell, ein Fenster, Umrüsten statt Neubau; Lampe und Bodenmarkierung zeigen die Art (orange Pfeil hinein, mint Pfeil heraus) | Betriebsart muss sichtbar sein |

Das Dock arbeitet immer nur in einer Richtung. Inhalt im Zwischenlager bleibt beim Umschalten liegen und läuft in der
neuen Art weiter ab. Fahrzeuge fährt weiter nur der Spieler.

---

## 6. Bedienkonzept und Abläufe

### 6.1 Streckenbau [NEU]

Karte „Strecke" im Reiter Logistik (ersetzt den Einstieg über die Trichterkarte; einzelne Masten bleiben möglich).

1. **Start wählen:** Auslass eines Geräts, vorhandener Trichter, vorhandener Mast (wird Knotenmast = Abzweig), offenes
   Streckenende (= Verlängern) oder freier Boden (setzt einen Trichter).
2. **Zwischenpunkte** beliebig setzen; jeder ist ein fester Mastplatz.
3. **Ziel wählen:** Einlass eines Geräts, Port, vorhandener Mast (Einmündung) oder freier Boden (offenes Ende).
4. **Vorschau** läuft ab dem Start mit: Geistermasten, Strahl mit Richtungspfeilen, Tafel mit Länge, Mastzahl, Kosten,
   Förderleistung, empfohlener Stufe und Problemen.
5. **Bestätigen** baut alles auf einmal und bucht einmal ab; Abbrechen kostet nichts.

| Aktion | Maus und Tastatur | Gamepad |
| --- | --- | --- |
| Punkt setzen / Ziel bestätigen | LMB oder E | RT oder A |
| letzten Punkt zurücknehmen | RMB | B |
| ganze Planung abbrechen | Esc | B halten |
| Strecke mit offenem Ende abschließen | Enter | Y |
| Stufe wechseln | U | Steuerkreuz rechts |
| Einrasten an/aus | G | L3 |
| Schwebehöhe (Mk IV) | Bild↑/↓, Shift + Mausrad | Steuerkreuz hoch/runter |
| einzelnen Mast von Hand setzen | wie bisher (Karte „Mast") | wie bisher |
| Rückbau im Baumodus | N | **X halten** (heute fehlt die Belegung) |

Bearbeiten: Mast anvisieren und M (umsetzen, wie heute), Einfügen (heute `TryInsertNode`), „Strecke aufrüsten",
„Strecke umdrehen", „Strecke abbauen", „Abschnitt entfernen" (zwei Masten wählen), „Benennen" im Gerätefenster des
Masts. Richtung umdrehen ist erlaubt, wenn beide Enden die neue Richtung tragen (Quelle am neuen Anfang oder offen,
Abnehmer am neuen Ende oder offen) und kein Kreis entsteht; Pakete bleiben in ihren Slots.

### 6.2 Besonderheiten des Planeten

| Lage | Regel |
| --- | --- |
| Kugel, radiale Schwerkraft | Planung in planetenlokalen Punkten, Zwischenstrecken als Großkreisbogen, Abstand immer im Raum gemessen; „oben" ist radial. |
| Berge und Täler | Abstand der Masten schrumpft mit dem Höhenunterschied, bis der 3D-Abstand ≤ 90 % der Reichweite ist. |
| Ungültiger Platz | Versatzsuche quer zur Strecke (0, ±1,5, ±3 m) und entlang (±1 m); bleibt nichts, wird der Abschnitt rot mit genau einem Grund. |
| Wasser | wie heute abgelehnt; Vorschau schlägt Schwebeknoten vor, wenn Mk IV lizenziert ist. |
| Höhlen, Tunnel, Schächte | Masten brauchen heute 30 m freien Himmel und können dort nicht stehen. **[OFFEN]** Variante „Innenmast" (Kapitel 17, E7). Bis dahin: Schwebeknoten, sonst klarer Ablehnungsgrund. |
| Schwebende Plattformen, Decks | Deckboden zählt als Boden (`DeckGround`), wie heute. |
| Fortschreitender Abbau | Masten sinken wie heute; Vorschau warnt, wenn ein Platz in einer Roboterzone oder über geplantem Abbau liegt. |
| Absenken des Lifts | Vorwarnung je Kante (`LinesOutOfRangeAfter`); getrennte Port-Abschnitte werden rot, nichts wird automatisch umgelegt (#188). |

### 6.3 Logistikmodus und Übersicht [NEU]

- **P** schaltet den Logistikmodus in der Welt (Gamepad: Select halten). Bauen und Abbauen bleiben dabei möglich.
- Im Logistikmodus öffnet **Tab** die Logistikübersicht; sie ist außerdem fünfter Reiter des Inventars und Knopf im
  Versandterminal. Keine baubare Logistikzentrale (Kapitel 17, E5).
- E an jedem Gerät öffnet weiter das eine Gerätefenster (#246); Einstellungen brauchen keine Nähe.

---

## 7. Benutzeroberflächen (Schemata)

### 7.1 Streckenvorschau (HUD-Tafel)

```
┌ Strecke: Kiste Räumer 2 ▶ Hauptleitung Nord ──────────┐
│ Länge 86 m · 7 Masten · 1 Knotenmast (Umbau)          │
│ Kosten 1 280 Cr (Guthaben 9 400)                      │
│ Leistung 480 m³/min (Mk II) · Quelle liefert 900      │
│ ▲ Empfohlen: Mk III      ✕ Mast 5: zu steil (34°)     │
│ [LMB] Punkt  [RMB] zurück  [U] Stufe  [Enter] fertig  │
└───────────────────────────────────────────────────────┘
```

### 7.2 Logistikübersicht (Vollbild, `ScreenKit`)

```
┌ LOGISTIK ── Netze │ Lager │ Roboter │ Drohnen │ Lift │ Probleme (3) ───────── Filter: [Alle ▾] ┐
│ Netze             │                 Karte des gewählten Netzes               │ Auswahl          │
│ ● Nordfeld   78 % │   ▣Kiste──▶◆──▶◆═══▶◆═══▶▣Sortierer──▶▣Eisenlager──▶◎Port │ Hauptleitung Nord│
│ ▲ Südhang    96 % │   ▣Kiste──▶◆──┘         └──▶▣Kupferlager                  │ Ist   1 410 /min │
│ ✕ Seeufer   unterb│   ✈Sammelstation──▶◆──┘                                   │ Soll  1 920 /min │
│ ○ Reserve   aus   │                                                          │ Auslastung 73 %  │
│                   │   Linienfarbe + Symbol = Zustand, Dicke = Stufe          │ Im Transport 212 │
│ [Umbenennen]      │   [In der Welt markieren] [Weg von: Eisen ▾]             │ Engpass: Mast 4  │
├───────────────────┴──────────────────────────────────────────────────────────┴──────────────────┤
│ Abbau 3 240 /min · Transport 2 910 /min · Orbit 2 400 /min · Im Transport 1 180 m³ · Lager 61 % │
└─────────────────────────────────────────────────────────────────────────────────────────────────┘
```

Die Karte ist die tangentiale Projektion der echten Lage (Netzmitte als Ursprung), also wiedererkennbar. Auswahl eines
Materials färbt nur Wege, auf denen es liegen darf oder liegt. „Probleme" listet blockierte Wege, fehlende Abnehmer,
unterbrochene Verbindungen und stehende Produktion mit Sprung zum Gerät.

### 7.3 Lagerfenster (Sonderteil „Lagerregeln")

```
 Material      Erlaubt  Mindest  Höchst   Bestand
 Eisenerz        ✓      1 000    4 000    2 310 ▓▓▓▓▓░░░
 Kupfererz       ✓          0    1 000      640 ▓▓▓░░░░░
 Stein           ✕          –        –        0
 Einlass 1  [an]  max 480 /min      Auslass A  [Normal ▾]  Vorrang 1  max –
 Einlass 2  [aus]                   Auslass B  [Überlauf ▾] Vorrang 2  max 240 /min
 Bei vollem Lager: (•) warten  ( ) Überlauf über Auslass B
```

### 7.4 Sortierer, Zusammenführer, Dock, Sammelstation

```
 Sortierer   A [Filter ▾] Eisen, Kupfer         Ist 310 /min   bei Blockade: [warten ▾]
             B [Anteil ▾] 3 Teile  max 240/min  Ist 240 /min   bei Blockade: [überspringen ▾]
             C [Überlauf ▾]                      Ist   0 /min
             [✓] Auftragsmaterial zuerst
 Zusammenf.  Eingang 1 [an] Vorrang 1  Anteil 50 %  Ist 240 /min
             Eingang 2 [an] Vorrang 2  Anteil 50 %  Ist 120 /min     Modus: [Anteil ▾]
 Frachtdock  Betriebsart [Entladen ▾]  Start [automatisch ▾]  Filter [Alle ▾]
             Transporter  ▓▓▓▓▓░░░ 18 400 / 30 000 m³   Zwischenlager ▓▓░░ 7 900 / 30 000
 Sammelstat. Bereich [Radius 70 m ▾]  Kisten [alle im Bereich ▾]  ab Füllstand 40 %
             Drohnen aktiv 3 / 4   [✓] volle Kisten zuerst   Filter [Alle ▾]
```

### 7.5 Logistikmodus in der Welt

| Zustand | Farbe | Symbol (farbunabhängig) |
| --- | --- | --- |
| Normalbetrieb | Grün | Haken |
| Hohe Auslastung (≥ 90 %) | Gelb | Dreieck |
| Rückstau, Engpass | Orange | Sanduhr |
| Unterbrochen, blockiert | Rot | Kreuz |
| Wassertransport | Blau | Tropfen |
| Material ohne erreichbaren Abnehmer | Violett | Fragezeichen |
| Deaktiviert, inaktiv | Grau | Ring |

Dazu: laufende Pfeile im Strahl (Richtung), Materialchips am Paketstrom, Ein- und Auslässe als Pfeilmarken an den
Geräten, Füllstandsbalken, m³/min am gewählten Abschnitt, Reichweitenringe nur am gewählten Gerät, Arbeitsbereiche der
Drohnen als Bodenumriss, gleiche Umrissfarbe je Netz.

---

## 8. Technische Architektur und Datenstrukturen [NEU]

### 8.1 Schichten

```
rein (EditMode)                                    Szene
───────────────────────────────────────────────    ─────────────────────────────────────────
BeamGraph        Knoten, Kanten, Kennungen,        BeamNetwork (bleibt Fassade für EarthMining,
                 Prüfung, Topologie-Reihenfolge      BuildPlanner, Crew: Plan/TryBuild/Status …)
BeamGraphSim     Slots je Kante, Schritt,          BeamNodeViews   Knotenobjekte nah, gepoolt
                 Warteschleifen (echte Inventare)  BeamFarRenderer instanzierte Masten/Strahlen fern
BeamDemand       Nachfrage-Masken je Kante         BeamCargoRenderer [IST]
JunctionRules    Verteilen und Einsammeln          LogisticsOverlay  Logistikmodus
RoutePlanner     Punkte → Mastplätze               BuildPlannerRoutes Streckenbau
FlowMeter        gemessene Raten                   UI/LogisticsScreen, DeviceParts
LogisticsStats   Netze, Summen, Probleme
LogisticsClock   ein fester Takt für alles
```

`BeamNetwork` behält seine öffentlichen Aufrufe, damit `BuildPlanner`, `EarthMining*`, `ExpeditionCrew`,
`BuildingRegistry`, `StationKit` und die Tests schrittweise umziehen. `BeamLine` wird zur Sicht auf eine Strecke.

### 8.2 Daten

```
Knoten   id (nie wiederverwendet), kind {Trichter, Saugmast, Mast, Knotenmast}, fuß (planetenlokal), yaw,
         fundament, stufe, regel {Gleich, Vorrang, Überlauf}, gewicht/vorrang je Anschluss, name-Verweis,
         warteschleife[14] (cm³), an/aus
Kante    id, von, nach (Knoten oder Anschluss: Gerätart, Kennung, Ein-/Auslassnummer), slots[4] Material,
         volumen[4] cm³, offen (Reichweite), medium
Strecke  abgeleitet: Folge von Kanten zwischen zwei Verzweigungen; gespeichert nur {id, name}
Netz     abgeleitet: Komponente; gespeichert nur {kleinste Streckenkennung → name}
```

Laufzeit als flache Felder (Struktur aus Arrays, Index = Kantennummer), eine Kennung-zu-Index-Tabelle, alles einmal
angelegt und nur bei Topologieänderung neu sortiert. Stufe einer Kante = Stufe ihres sendenden Knotens (#160 bleibt).

### 8.3 Spielstand (`BeamGraphSnapshot`, v27)

```
logistics: { license, nextNode, nextEdge, nextRoute,
             nodes[]  {id, kind, foot, yaw, foundation, tier, rule, weights[], park[14], off},
             edges[]  {id, from, to, device, deviceId, port, slots[], volumes[], water},
             feeds[]  {node, device, id, outlet},          // Zubringer wie heute BeamLinkRef
             routes[] {id, name}, networks[] {route, name},
             lines[]  // nur noch gelesen (≤ v26) }
```

Flache, über Kennungen verknüpfte Arrays, weil `JsonUtility` weder Wörterbücher noch Polymorphie noch `null` kennt.

### 8.4 Takt

Ein `LogisticsClock` (Schritt 0,5 s, höchstens 4 Nachholschritte je Frame, danach wird Zeit verworfen statt
aufzuholen) ruft in fester Reihenfolge:

```
1 Geräte melden Nachfrage      (Lager, Sortierer, Ports, Dock, Sammelstation: Maske + Platz je Material)
2 BeamDemand rückwärts         (Senken → Quellen, je Kante eine 16-Bit-Materialmaske)
3 BeamGraphSim rückwärts       (Senken zuerst, damit ein voller Zug gemeinsam vorrückt)
4 Quellen → Trichter           (Zubringer, heute SupplyFromSources)
5 Gebäuderegeln                (Lager, Sortierer, Zusammenführer, Dock, Kuriere, Sammeldrohnen)
6 FlowMeter und Zustände
```

Die Reihenfolge der Knoten wird nur bei Topologieänderung berechnet; da Kreise abgelehnt werden, existiert sie immer.

### 8.5 Einstellungen der Gebäude

Ein gemeinsames Format `BuildingConfig`: `int[]` mit Kopf (Formatnummer der Gebäudeart), geprüft je Art durch eine reine
Funktion `Valid`. Eine Gast-Absicht `building_config` (Text bis 512 Zeichen) ersetzt `building_sorter` und
`building_courier`; alte 9er- und 5er-Felder werden beim Laden in das neue Format gehoben. Namen sind Texte bis 24
Zeichen, geprüft auf erlaubte Zeichen, Absicht `logi_name`.

---

## 9. Transportregeln und Materialfluss

### 9.1 Schritt je Kante (unverändert aus `BeamChain`)

Ein Material je Slot. Ein Paket rückt einen Slot vor, wenn der nächste frei ist. Beim Übergang in die nächste Kante
geht höchstens das Schrittvolumen des sendenden Knotens (1 / 4 / 16 / 40 m³) hinüber, der Rest bleibt (Paketteilung).
Ein geschlossener Abschnitt (außer Reichweite, Gerät aus) friert ein: nichts hinein, nichts heraus, nichts verloren.

### 9.2 Knotenmast

- **Einsammeln:** Der Abgang hat je Schritt das Schrittvolumen des Knotens. Wartende Eingänge teilen es nach dem
  Defizitverfahren: gleich, nach Vorrang (höherer zuerst, Rest reihum) oder nach Gewicht. Das ersetzt die Regel
  „kleinste `MaterialId` zuerst" und gilt auch im Trichter (reihum über wartende Materialien).
- **Verteilen:** Für das Kopfpaket kommen nur Abgänge in Frage, deren Nachfrage-Maske das Material trägt. Unter ihnen
  wählt die Regel: Gleichmäßig (Defizit), Vorrang (erster freier in der eingestellten Reihenfolge) oder Überlauf (der
  als Überlauf markierte Abgang nur, wenn alle anderen passenden gerade nichts nehmen).
- **Gemeinsame Kapazität:** Jeder Abgang hat sein eigenes Schrittvolumen; der Durchsatz eines Wegs ist sein
  schwächster Abschnitt, wie heute, nur je Kante gemessen.

### 9.3 Kopfblockade in gemischten Leitungen

Drei Stufen, damit ein einzelnes Material eine Hauptleitung nicht dauerhaft lahmlegt:

```
1 Nachfragesignal   Eine Quelle speist Material m nur ein, wenn die Maske ihres Abgangs m trägt, also irgendein
                    über die gebauten Wege und Regeln erreichbarer Abnehmer gerade Platz für m meldet.
                    Ohne Abnehmer bleibt m in der Quelle (Kiste violett „kein Abnehmer", wie heute).
2 Warteschleife     Kann ein Knotenmast sein Kopfpaket nicht weitergeben, parkt er es in seiner Warteschleife
                    (4 Schrittvolumen je Knoten, sichtbar als kreisende Fracht) und lässt das nächste durch.
                    Geparktes hat Vorrang, sobald sein Abgang wieder nimmt.
3 Überlauf          Nur wenn der Spieler ihn baut und einstellt (Knotenmast, Sortierer, Lager).
Sonst               Die Warteschleife ist voll → echter Stau: Knoten orange, Ursache mit Material und Gerät im
                    Fenster, in der Übersicht unter „Probleme". Das ist die gewollte, lösbare Aufgabe.
```

Das Nachfragesignal ist Rückstau, keine Wegsuche: Es schaut nur entlang gebauter Kanten und eingestellter Regeln.
Abnehmer melden `Platz − bereits auf dem Weg befindliches Volumen` für Wege, die nur zu ihnen führen (Verallgemeinerung
von `BeamIntake.Room`), damit ein fast volles Ziel nicht überfahren wird.

### 9.4 Unterbrechung, Abschalten, Schleifen

| Fall | Verhalten |
| --- | --- |
| Abschnitt außer Reichweite, Mast entfernt | Abschnitt friert ein; stromauf Rückstau; nach Reparatur läuft alles weiter. Entfernte Knoten geben Inhalt an Rucksack, Rest als Frachtkapsel. |
| Gerät ausgeschaltet oder ohne Halt | meldet keine Nachfrage und gibt nichts ab; Inhalt bleibt. |
| Ziel abgerissen | Kante endet offen, Maske leer, kein Einspeisen mehr; vorhandene Pakete warten bis zu neuem Ziel. |
| Kreis | Jede Änderung prüft den ganzen Graphen samt Gebäuden, Zubringern, Drohnenrouten und Docks (`BeamLinks.Reaches` erweitert) und wird mit `link.circle` abgelehnt. |
| Erhaltung | Jede Bewegung ist ein `HarvestInventory.TransferTo`; Volumen der Slots und Warteschleifen liegt in echten Inventaren. |

### 9.5 Lager, Sortierer, Zusammenführer

**Lagerregeln** (`StorageRules`, rein): je Material erlaubt/gesperrt, Mindest- und Höchstbestand; je Einlass an/aus,
Vorrang, Höchstmenge je Minute; je Auslass Art (Normal, Überlauf, Aus), Vorrang, Höchstmenge je Minute, „erst ab
Füllstand x %"; Verhalten bei vollem Lager (warten oder Überlauf). Wirkung: `Room(m)` = Höchstbestand − Bestand,
`Holds(m)` = Bestand − Mindestbestand (reservierte Menge bleibt liegen; E am Lager kommt weiter an alles).
Beispiel des Auftrags: Eisenlager, Mindestbestand 1 000 m³, Auslass A normal zum Lift: Alles über 1 000 fließt ab.

**Sortierer** je Auslass: Aus · Filter · Anteil (Gewicht 1–9; gleichmäßig = gleiche Gewichte) · Vorrang (Reihenfolge)
· Nach freiem Platz (Gewicht = gemeldeter Platz stromab) · Überlauf (eigenständig, nimmt nur, was die passenden Auslässe
nicht nehmen) · Rest. Dazu je Auslass Höchstmenge je Minute und „bei Blockade warten / überspringen", global
„Auftragsmaterial zuerst". Ein für Eisen gefilterter, blockierter Auslass hält Eisen zurück, bis er frei wird, außer
der Spieler hat einen Überlauf eingerichtet. Heutiges Verhalten („Anteil überspringt stumme Auslässe nach 1,5 s") wird
zur sichtbaren Voreinstellung „überspringen".

**Zusammenführer**: bis 4 Eingänge, je Eingang an/aus, Vorrang, Anteil; Modus Gleichmäßig, Vorrang, Anteil; gemessene
Leistung je Eingang. Er teilt die Regelklasse mit dem Knotenmast und hat zusätzlich Speicher (40 / 160 m³).

### 9.6 Ports des Lifts

Ports nehmen weiter nur ihr Material; das Nachfragesignal lässt dadurch in eine Port-Strecke nur dieses Material ein.
**[OFFEN]** E3: Ports nehmen mit der Logistikstufe mehrere Strecken auf (1 / 1 / 2 / 2 / 3 / 4), damit das Netz die
Kabine im Spätspiel füllen kann.

---

## 10. Drohnenlogik und Arbeitsbereiche [NEU]

### 10.1 Auf welcher Grundlage?

| Variante | Urteil |
| --- | --- |
| Hangar erweitern | Abgelehnt: Bergungsdrohnen wählen Ziele selbst und senden per Uplink direkt zum Lift; genau das verbietet der Auftrag. `DroneBrain` ist fest auf Inseln und Kapseln gebaut, höchstens 2 Hangars. |
| Kurierstationen erweitern | Abgelehnt: Punkt-zu-Punkt mit einem Empfänger, analytische Bahn ohne Geländeprüfung. |
| **Neues Gebäude „Sammeldrohnenstation" mit geteilter Technik (Empfehlung)** | Buchung nach `CourierRules` (Reservierung, eigene Bilanzzeile), Flug über `DroneFlight`/`SceneWorld`, Anzeige über `CourierViews`/`DroneRig`, Speicher und Auslass wie der Drohnenempfänger (`BufferSource`). Hangar und Kuriere bleiben unverändert. |

### 10.2 Ablauf

```
 Kiste R1   Kiste R2   Kiste R3          Station wählt je freier Drohne die beste Kiste im Bereich:
     \         |         /               Wertung = Füllgrad × Vorrang − Entfernungsanteil (volle zuerst, wenn gewählt)
      \   Sammeldrohnen /                Bedingungen: im Bereich · nicht ausgeschlossen · Füllgrad ≥ Schwelle ·
       ┌───────────────────┐                          Material im Filter · Andockplatz der Kiste frei ·
       │ Sammelstation     │                          Platz im Stationslager für eine volle Drohnenladung
       │ Zwischenlager     │──▶ Auslass ──▶ vom Spieler gebaute Strecke (sonst füllt sich das Lager und steht)
       └───────────────────┘
 Phasen: Bereit → Hinflug → Laden (Kiste → Drohne) → Rückflug → Entladen (Drohne → Stationslager) → Bereit
```

- Jede Drohne gehört zu ihrer Station und liefert nur dorthin. Sie nimmt nur aus Roboterkisten, nie aus Lagern,
  Trichtern oder Kapseln, und nie außerhalb des Bereichs.
- **Arbeitsbereich:** Kreis um die Station (Radius je Stufe, im Fenster verkleinerbar) **und** Auswahl: „alle Kisten im
  Bereich" oder „nur ausgewählte"; einzelne Kisten lassen sich im Verknüpfen-Modus ein- und ausschließen (höchstens 16
  Ausnahmen je Station). Vieleck-Bereiche werden nicht gebaut (Kapitel 17, E9).
- **Buchung:** Beim Start wird im Stationslager Platz für eine volle Ladung reserviert; die Ladung passt bei der
  Rückkehr also immer. An der Kiste nimmt die Drohne `min(Inhalt, Ladung, Filter)` per `Hopper.TransferTo`. Ladung in
  der Luft ist eine eigene Bilanzzeile (`CollectorRules.Holding`).
- **Andockplätze** (`CrateClaims`, rein, für alle Stationen gemeinsam): Präzision 1, Flächenräumer 1, Großroboter 2.

### 10.3 Problemfälle

| Fall | Verhalten |
| --- | --- |
| Stationslager voll | kein Start; fliegende Drohnen haben reservierten Platz; Zustand „voll (Rückstau)". |
| Keine Strecke am Auslass | Lager füllt sich, dann wie oben; Zustand violett „kein Abnehmer", Lösungssatz im Fenster. |
| Alle Drohnen beschäftigt | Kisten warten; reine Information. |
| Überlappende Bereiche | erlaubt; die Kiste gehört der Drohne, die den Andockplatz zuerst belegt. Kein Verteilen zwischen Stationen. |
| Zwei Drohnen, eine Kiste | zweiter Anflug nur bei freiem Andockplatz und Restinhalt ≥ Schwelle abzüglich bereits beanspruchter Menge. |
| Kiste wird im Flug versetzt | Ziel ist die Roboterkennung, nicht der Punkt: Drohne steuert die neue Lage an; liegt sie außerhalb des Bereichs, kehrt sie leer um. |
| Roboter wird im Flug abgebaut | Kisteninhalt geht den normalen Rückbauweg (Rucksack, Kapsel); Drohne kehrt leer um. |
| Station im Flug ausgeschaltet | keine neuen Starts; Drohnen mit Ladung liefern noch ab, leere kehren heim. |
| Station im Flug abgebaut | **[OFFEN] E8**, Empfehlung: erlaubt; Ladung jeder fliegenden Drohne wird Frachtkapsel an ihrem Ort (wie beim Hangar), Stationslager → Rucksack, Rest Kapsel. |
| Untergrund ändert sich | Reiseflughöhe je Etappe aus `IDroneWorld` (10 m über dem höchsten Gelände der Strecke); Abstieg prüft die Anflugrichtungen neu; unerreichbar → Kiste 60 s gesperrt (Sperrmuster aus `DroneFleetState`). |
| Spieler leert gleichzeitig | alle Entnahmen laufen im selben Host-Takt nacheinander über `TransferTo`; die Drohne nimmt, was noch da ist, notfalls nichts (Leerflug). |
| Strecke entnimmt gleichzeitig | wie oben. Reihenfolge im Takt fest: Strecken, dann Drohnen, dann Spieleraktionen des Frames. |
| Speichern und Laden im Flug | `CollectorSnapshot` (Station, Platz, Phase, Fortschritt, Roboterkennung, Start- und Zielpunkt, Reiseradius, Ladung[14], reservierter Platz); Bahn wird nach dem Laden neu vermessen wie bei Kurieren. |

---

## 11. Balancing und Freischaltungen

Alle Zahlen mit [NEU] sind Modellwerte: Sie werden in `Progression/Balancing` als Tabellen abgelegt, von
`NetworkBalanceTests` gegen den Code gehalten und in Phase 10 an Messungen aus der Testwelt angepasst.

### 11.1 Bezugsgrößen [IST]

| Spielphase | Aufträge | Kabine Stein m³/min | Strahl (Lizenz) | Abbau |
| --- | --- | --- | --- | --- |
| Früh | 1–3 | 120 | Mk I 120 | Hand, Uplink U1 30 |
| Mittel | 4–6 | 480 → 1 200 | Mk II 480 (ab 4) | Präzision 240, Räumer 900 (ab 5), Großroboter 6 100 (ab 6) |
| Industrie | 7–9 | 1 200 → 3 000 | Mk III 1 920 (ab 9) | Schaufelrad, Depot II |
| Spät | 10–12 | 3 000 → 12 000 | Mk IV 4 800 (ab 12) | Transporter bis 30 000 m³, Krabbler |
| Endgame | 13–18 | 12 000 → 30 000 | Mk IV | Leviathan (direkt), Aufträge 60 000–400 000 m³ |

### 11.2 Strahlgeräte

| Gerät | Kosten | Ab Auftrag | Leistung | Reichweite | Anschlüsse | Limit |
| --- | --- | --- | --- | --- | --- | --- |
| Mast Mk I–IV [IST] | 40 / 160 / 640 / 2 560 | 1 / 4 / 9 / 12 | 120 / 480 / 1 920 / 4 800 | 8 / 12 / 16 / 20 m | 1 / 1 | siehe Netzgröße |
| Knotenmast [NEU] | Mastpreis + gleicher Aufschlag (80 / 320 / 1 280 / 5 120) | 3 | Stufe je Abgang | wie Mast | 4, davon ≤ 3 Abgänge | zählt als Knoten |
| Warteschleife [NEU] | – | – | 4 Schrittvolumen (4 / 16 / 64 / 160 m³) | – | – | – |
| Netzgröße [NEU] | – | – | – | – | – | **1 024 Knoten** statt 64 Masten (Rückfall 512, Kapitel 13) |
| Mk V „Hauptstrahl" **[OFFEN] E4** | Mast 10 000, Lizenz 150 000 | 15 | 12 000 | 24 m | 1 / 1 | – |

Begründung: Der Knotenaufschlag macht eine Abzweigung so teuer wie einen zweiten Mast; damit bleibt „eine gemischte
Hauptleitung" gegen „mehrere reine Strecken" eine echte Kostenfrage (#161). Ab Auftrag 3, weil dort Roboter, Lager und
Sortierer dazukommen; Aufträge 1–2 bleiben einfache Ketten.

### 11.3 Lager

| Gebäude | Fläche | Speicher m³ | Kosten | Ab Auftrag | Ein / Aus | Limit |
| --- | --- | --- | --- | --- | --- | --- |
| Pufferlager I–III [IST, Anschlüsse NEU] | 2×2 | 400 / 1 600 / 6 400 | 250 / 1 500 / 9 000 | 3 / 6 / 10 | 1/1 · 2/2 · 3/2 | 8 → 12 |
| Materialsilo I–III [NEU] | 2×2, Höhe 9 m | 1 600 / 6 400 / 25 600 | 400 / 2 400 / 14 000 | 4 / 7 / 11 | 2/1 · 2/2 · 2/2 | 12 |
| Industrie-Großlager I–II [NEU] | 4×4 | 40 000 / 160 000 | 60 000 / 250 000 | 12 / 15 | 4/4 | 3 |
| Kugeltank [IST] | 2×2 | 500 / 2 500 | 200 / 1 500 | 2 / 6 | 4/1 | – |

Begründung: Das Silo fasst das Vierfache des Lagers gleicher Stufe für das 1,6-Fache des Preises, kann aber nur ein
Material; das belohnt Sortieren. Das Großlager orientiert sich an den Spätaufträgen (Orbitalring 60 000 m³ Stein,
Planetenschale 400 000 m³) und am Transporter (30 000 m³): Stufe I nimmt eine Transporterladung, Stufe II einen
Auftragsschritt. Preislich liegt es zwischen Hangar II (40 000) und III (150 000) bzw. darüber.

### 11.4 Frachtdock [NEU]

| Stufe | Kosten | Ab Auftrag | Zwischenlager | Umschlag | Anschlüsse | Fläche | Limit |
| --- | --- | --- | --- | --- | --- | --- | --- |
| I | 1 200 | 5 | 2 000 m³ | 40 m³/s | 1 | 4×4 + Standfläche 4×4 frei | 4 |
| II | 9 000 | 8 | 8 000 m³ | 150 m³/s | 2 | | |
| III | 60 000 | 11 | 30 000 m³ | 500 m³/s | 3 | | |

Begründung: Riesenbohrer (ab 5) 1 500–8 000 m³, Schaufelrad (ab 8) 6 000–20 000 m³, Transporter und Krabbler (ab 10)
bis 30 000 m³: jede Stufe nimmt die Ladung der Fahrzeuge ihrer Zeit in 40–60 s vollständig auf. Der Abfluss ist durch
die angeschlossenen Strecken begrenzt (Stufe III: 3 × Mk IV = 14 400 m³/min, das Lager läuft in gut 2 min leer), also
bleibt das Netz die Aufgabe. Vorteil gegenüber heute: Ein Schwebefahrzeug füllt je Tastendruck nur einen Trichter
(höchstens 384 m³), ein schweres muss bis zu 15 min stehen bleiben. Geeignet: Transporter, Sammler, Bike ab Stufe 2,
Riesenbohrer, Schaufelrad, Krabbler; der Leviathan hat keinen Laderaum.

### 11.5 Sammeldrohnenstation [NEU]

| Stufe | Kosten | Ab Auftrag | Drohnen | Ladung | Tempo | Radius | Stationslager | Auslässe | ≈ m³/min bei mittlerer Entfernung |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| I | 2 000 | 5 | 3 | 20 m³ | 12 m/s | 40 m | 240 m³ | 1 | 360 |
| II | 12 000 | 8 | 4 | 50 m³ | 16 m/s | 70 m | 1 000 m³ | 2 | 1 200 |
| III | 50 000 | 11 | 6 | 110 m³ | 22 m/s | 110 m | 4 000 m³ | 2 | 4 200 |

Limit 3 Stationen, ab Auftrag 12 vier; Fläche 3×3 mit Landeplatz auf dem Dach (Bausatz des Drohnensenders).
Rechenweg: Umlauf = 2 × (⅔ Radius ÷ Tempo) + 2 × Andocken (2 / 1,5 / 1 s) + 2 × Steigen (10 m ÷ Tempo) ≈ 10 s; Leistung
= Drohnen × Ladung ÷ Umlauf. Am Rand des Bereichs sinkt sie um etwa ein Drittel.

Einordnung: Die Station liegt je Stufe knapp unter der Kabine ihrer Zeit (480 / 1 200 / 12 000) und bedient ein Feld aus
Präzisionsrobotern (5 × 240 = 1 200) oder Flächenräumern (4 × 900 = 3 600), ohne dass beim Umsetzen eines Roboters
Strecken neu gelegt werden müssen. Der direkte Strahl bleibt besser, wo es um Dauerleistung geht: Mk II an der Kiste
kostet 440 Cr für 480 m³/min ohne Entfernungsverlust, ein Großroboter (6 100 m³/min) ist nur mit zwei Mk-IV-Abgängen
zu leeren.

### 11.6 Verhältnisse

| Paar | Aussage |
| --- | --- |
| Präzisionsroboter ↔ Strahl | 240 gegen Mk I 120: früh drosselt die Strecke; Mk II trägt zwei Roboter. |
| Flächenräumer ↔ Strahl | 900: zwei Mk-II-Strecken oder eine Mk-III-Strecke für zwei Räumer. |
| Großroboter ↔ Hauptleitung | 6 100 über Mk IV 4 800: zwei Trichter an einer Kiste (Quellen werden reihum bedient) und zwei Abgänge, oder Mk V (E4). |
| Roboterfeld ↔ Sammelstation | Tabelle 11.5; Station für Fläche und Umzug, Strahl für Dauerleistung. |
| Fahrzeug ↔ Dock | Tabelle 11.4; das Dock ersetzt Stehzeit durch Planung des Abflusses. |
| Netz ↔ Lift | Heute deckelt „ein Strahl je Port" bei 4 800 gegen bis zu 30 000 m³/min Kabine. Mit E3 (bis 4 Strecken je Port) erreicht das Netz 19 200, mit E4 dazu 30 000. |
| Uplink ↔ Logistik | U1–U5 30 / 120 / 300 / 750 / 2 400 m³/min je Spieler, jeweils ein Viertel bis die Hälfte des Strahls derselben Zeit und nur, solange der Spieler selbst abbaut. Unverändert. |
| Direkte Orbitlieferung ↔ Infrastruktur | Leviathan, Dynamit-Überlauf und Singularität zahlen weiter keine Volumen-Credits (#124); Credits verdient nur, was über Container und Kabine läuft. Unverändert. |

Weitere Limits: Sortierer 5 → 8, Zusammenführer 12, `MaxBuildings` 256 bleibt (Summe der neuen Limits liegt darunter).

---

## 12. Multiplayer- und Speicherkonzept

**Grundsatz [IST]:** Host entscheidet, Gäste senden Absichten, dieselben reinen Funktionen prüfen Vorschau und Host.

| Thema | Lösung [NEU] |
| --- | --- |
| Kennungen | Absichten nennen Knoten-, Kanten- und Streckenkennungen plus gesehene Revision des Elements statt Listenindex und Knotenzahl. Veraltete Anfragen: Hinweis `net.changed`, nichts gebucht. |
| Bauen | Keine geteilte „aktive Kette" mehr. Eine Strecke wird lokal geplant und mit **einer** Absicht `route_build` (Start, Ziel, Punkte ≤ 32, Stufe, Medium, Schwebehöhe) gesendet; der Host plant mit `RoutePlanner` neu und baut alles oder nichts. Zwei Spieler stören sich nur, wenn sie denselben Platz wollen; dann gewinnt der erste. |
| Weitere Absichten | `route_upgrade`, `route_reverse`, `route_remove`, `section_remove`, `node_rule`, `logi_name`, `building_config` (ersetzt `building_sorter`/`building_courier`), `dock_start`, `dock_stop`, `logi_watch`. Vorhandene `beam_*` und `link_*` bleiben mit Kennungen. |
| Zustand | Topologie (Knoten, Kanten, Zubringer, Namen) reist nur bei geänderter `TopologyRevision` (Muster `BuildingLedger.Revision`). Inhalte reisen **einmal je Simulationsschritt** (2 Hz) als gepackte `EdgeView`-Liste nur für geänderte Kanten (Base64-Bytes: Kantenindex, 4 Slots mit Material und Füllstufe, Zustand). Volle Slots nur im Vollzustand. |
| Anzeige beim Gast | Der Gast führt den Schritt-Takt lokal mit und interpoliert Pakete zwischen zwei Ansichten; die Fracht springt nicht mehr. Raten und Zustände kommen als `LogisticsStatsView` (1 Hz), solange der Gast Übersicht oder Logistikmodus offen hat (`logi_watch`). |
| Spätbeitritt | Vollzustand wie heute; Logistik dann vollständig mit allen Slots, Warteschleifen und Drohnenladungen. Bilanzprüfung beim Beitritt wie heute. |
| Gleichzeitige Änderungen | Alle Änderungen laufen beim Host nacheinander durch dieselben Regeln; Einstellungen gewinnen in Eingangsreihenfolge, die Antwort ist immer der neue Zustand. |
| Versionen | v27 Graph, Kennungen, Namen (Phase 1–3) · v28 Gebäude-Einstellungen, Silo, Großlager (Phase 5–6) · v29 Frachtdock, Sammelstation (Phase 8–9). Jeder Schritt sperrt wie bisher gemischte Builds im Koop (#242); deshalb höchstens drei Schritte. |

### Materialbilanz

Jede Menge liegt in genau einem echten Inventar; jedes hat eine Zeile in `ExpeditionSnapshot.Booked`:

| Ort | Zeile | Status |
| --- | --- | --- |
| Rucksäcke (auch abwesender Spieler) | `host`, `guests[]` | [IST] |
| Roboter und Roboterkisten | `MiningRobot.Holding` (Kiste = Trichter) | [IST] |
| Lager, Silo, Großlager, Sortierer-Warteraum, Zusammenführer, Kugeltank, Pumpen | `BuildingLedger.Holding` (Gebäudeinhalt) | [IST], neue Arten ohne neue Zeile |
| Frachtdock-Zwischenlager, Stationslager der Sammelstation | Gebäudeinhalt | [NEU], keine neue Zeile |
| Fahrzeuge | `VehicleBay.Holding` | [IST] |
| Transportleitungen (Slots, Trichter) | `BeamGraph.Holding` (ersetzt `BeamNetwork.Holding`) | [NEU] |
| Warteschleifen der Knotenmasten | Teil von `BeamGraph.Holding` | [NEU] |
| Kurierdrohnen im Flug | `BuildingsSnapshot.couriers` | [IST] |
| Sammeldrohnen im Flug | `CollectorRules.Holding` | [NEU] |
| Bergungsdrohnen | `DroneFleetState.Holding` | [IST] |
| Frachtkapseln | `SalvageCapsules.Holding` | [IST] |
| Lift-Container, Kabine, Orbit | `freight.loadsByMaterial`, `cabinLoad`, `deliveredByMaterial` | [IST] |

Zusätzlich [NEU] eine **Live-Bilanz** (`Core/LiveLedger`): in Development-Builds und in der Testwelt summiert der Host
alle 5 s dieselben Orte direkt aus den Laufzeitobjekten und meldet die erste Abweichung mit dem Ort, dessen Summe sich
geändert hat. Das findet Fehler dort, wo sie entstehen, statt erst beim Speichern. `FinaleSettlement` bekommt Graph,
Warteschleifen, Docks und Sammeldrohnen; dabei wird der offene Punkt „Kurierladung im Finale" (#256) geklärt.

---

## 13. Performancekonzept

| Kostenstelle heute | Maßnahme [NEU] |
| --- | --- |
| Lineare Suchen je Frame (`FindSource`, `LineAt`, `IsConnected`, `Feeders.Contains`) | Kennung-zu-Index-Tabellen, Ergebnisse nur bei Topologieänderung neu. |
| Schritt je Kette mit `List.Insert` | flache Felder je Kante; Schritt ist eine Schleife über die vorsortierte Kantenfolge, keine Allokation. Netze werden reihum auf die Frames eines Schritts verteilt. |
| Nachholschritte ohne Deckel | höchstens 4 je Frame. |
| Bodenprüfung reihum je Physikschritt | Chunk-zu-Knoten-Verzeichnis nach dem Muster von `SupportWatch`; geprüft wird nur nach `VoxelPlanet.CellMined` im betroffenen Chunk, höchstens 8 Knoten je Frame. |
| Ein GameObject je Knoten, Neuaufbau ganzer Ketten | Nah (≤ 120 m): gepoolte Knotenobjekte, höchstens 4 neue je Frame, Änderung je Knoten statt je Strecke. Fern: Masten und Strahlen instanziert (`Graphics.RenderMeshInstanced`, Stapel zu 256) aus Sektorlisten, ohne Objekte. |
| Fracht | [IST] instanziert; Stückzahl je Paket sinkt mit der Entfernung, Grenzen `CargoRange`/`OrbitRange` bleiben. |
| Logistikmodus | Zustand als Farbe und Laufpfeil im Strahl-Shader (`Resources/TractorBeam`), keine Zusatzobjekte je Kante. Symbole und Beschriftungen aus einem Pool (64, Muster `LinkOverlay`), nur die nächsten; fernere Probleme als ein Sammelzeichen je Netz. Auffrischung alle 0,25 s, Text nur bei geänderter Signatur. |
| Koop | Kapitel 12: Topologie bei Änderung, Kantenansichten je Schritt, keine Slots mehr in 10 Hz. |
| Messwerte | `FlowMeter`: je Anschluss und je Strecke ein Ring aus 12 Fächern zu 5 s (ganze Zahlen), je Material nur an Geräten. |

**Abnahmeziele** (Referenz wie QA-010: Windows-Release, Ryzen 3700X / RTX 3070; dazu Vergleichslauf Editor/Mac wie QA-018):

| Größe | Ziel bei 1 024 Knoten, 200 Geräten |
| --- | --- |
| `BeamNetwork` je Frame | Mittel ≤ 0,40 ms, Spitze ≤ 2,0 ms |
| Allokationen je Frame im Dauerbetrieb | 0 |
| Bildzeit P95 gegenüber Grundlast | höchstens + 0,5 ms |
| Netz je Gast, nur Logistik | ≤ 40 KB/s |
| Logistikanteil im Beitrittspaket | ≤ 400 KB |
| Spielstand | ≤ 600 KB gepackt |

Werden die Ziele verfehlt, gilt 512 Knoten als Rückfallgrenze; die Grenze steht in `BeamSettings` und in der
Spielstandprüfung, nie in Feldgrößen.

---

## 14. Migration bestehender Spielstände

1. **v26 → v27** (`ExpeditionSnapshot.Upgrade`, Markerschritt; Umbau beim `Restore`, Muster #235/#242): Jede
   `BeamLineSnapshot` wird zu Knoten (Trichter, Masten in Reihenfolge, Kennungen fortlaufend) und Kanten; Slots und
   Volumina werden 1:1 übernommen (Abschnitt k → Kante k), Trichterinhalt bleibt am Trichterknoten, `feeders` werden
   Zubringer, `port`/`endpoint` das Ziel der letzten Kante, Stufen je Knoten bleiben. `active` entfällt (offene Enden
   bleiben offen). Ältere Wege (v9 → v10, v23 → v24) laufen weiter vor diesem Schritt.
2. **v27 → v28:** Sortierer-`config` (9 Zahlen) und Sender-`config` (5 Zahlen) werden in `BuildingConfig` gehoben;
   Pufferlager ohne Regeln = alles erlaubt, Mindestbestand 0, Höchstbestand = Kapazität (heutiges Verhalten).
3. **v28 → v29:** nur neue, optionale Felder (Docks, Sammeldrohnen).

Zusagen: Kein Schritt ändert eine Menge (Test: `Booked` je Material vor und nach jedem Schritt gleich, für alle
vorhandenen Spielstand-Vorlagen der Tests und für einen echten Stand aus der Testwelt). Kein Schritt ändert die
Weltkennung. Ältere Builds lehnen neue Stände über die Versionsnummer ab. Entwicklerstände (`developer`) bleiben von der
Bilanz ausgenommen. Bestehende Anlagen verhalten sich nach dem Laden wie vorher, mit einer bewussten Ausnahme: die
faire Materialwahl im Trichter (Kapitel 9.2).

---

## 15. Betroffene und neue Dateien (unter `Assets/_Game/`, jede neue Datei mit `.meta`)

**Neu, rein:** `Logistics/BeamGraph.cs`, `BeamGraphSim.cs`, `BeamDemand.cs`, `JunctionRules.cs`, `RoutePlanner.cs`,
`FlowMeter.cs`, `LogisticsStats.cs`, `LogisticsClock.cs`, `BeamGraphMigration.cs` · `Buildings/BuildingConfig.cs`,
`StorageRules.cs`, `DockRules.cs`, `CollectorRules.cs`, `CrateClaims.cs` · `Core/LiveLedger.cs` ·
`Progression/Balancing/NetworkBalance.cs`.

**Neu, Szene und UI:** `Logistics/BeamNodeViews.cs`, `BeamFarRenderer.cs` · `Buildings/CollectorViews.cs` ·
`Mining/BuildPlannerRoutes.cs`, `LogisticsOverlay.cs` · `UI/LogisticsScreen.cs`, `LogisticsMap.cs`, `RouteHud.cs`,
`StorageScreen.cs`, `MergerScreen.cs`, `DockScreen.cs`, `CollectorScreen.cs`, `LocalizationNetwork.cs`.

**Geändert (Schwerpunkte):**
- `Logistics/BeamNetwork.cs` (Fassade über dem Graphen, Darstellung ausgelagert), `BeamChain.cs` (bleibt als Referenz
  und Leser alter Stände), `BeamLinks.cs`, `BeamTiers.cs`, `BeamSettings.cs` + `ScriptableObjects/TractorBeam.asset`,
  `BeamFlow.cs`, `BeamCargoRenderer.cs`, `Resources/TractorBeam.shader`.
- `Buildings/BuildingCatalog.cs`, `BuildingLedger.cs`, `BuildRules.cs`, `BuildingRegistry.cs`, `BuildingEndpoint.cs`,
  `BufferSource.cs`, `BufferRules.cs`, `SorterRules.cs`, `BuildingSheet.cs`, `BuildCardFacts.cs`, `BuildingModels.cs`,
  `LogisticsRig.cs`, `DemolishRules.cs`; `RobotTakers.cs` entfällt.
- `Machines/RobotBox.cs`, `MiningRobotFleet.cs` (Andockplätze) · `Vehicles/VehicleBay.cs` (Lage- und Stillstandsabfrage,
  Dock-Umschlag), `HeavyVehicleDriver.cs` · `Drones/DroneFlight.cs` (nur Nutzung).
- `Core/ExpeditionSnapshot.cs` (v27–v29, `Booked`, `Validate`, `Upgrade`), `Core/ExpeditionCrew.cs` (Absichten,
  revisionsgesteuerter Abgleich, Ansichten), `Mining/FinaleSettlement.cs`.
- `Mining/EarthMining.cs`, `EarthMiningDevice.cs`, `EarthMiningLinks.cs`, `EarthMiningDemolish.cs`, `BuildPlanner.cs`,
  `BuildInput.cs`, `BuildChoices.cs`, `Assets/InputSystem_Actions.inputactions`.
- `UI/BuildPanel.cs`, `BuildingScreen.cs`, `DevicePart.cs`, `SorterScreen.cs`, `CourierScreen.cs`, `EarthHud.cs`,
  `InventoryScreen.cs`, `ShippingMenu.cs`, `FieldMenu.cs` (`Logistics = 20`), `Localization.cs`.
- Testwelt: `TestWorld/TestWorldLayout.cs`, `TestWorldCatalog.cs`, `StationKit.cs`, `StationBudget.cs`,
  `Stations/LogisticsStations.cs`, neue `Stations/NetworkStations.cs`, `StorageStations.cs`, `DockStations.cs`,
  `CollectorStations.cs`, `UI/LocalizationTestWorld.cs`, danach `World/Testwelt.bytes` neu backen.
- `Core/IndustryScenario.cs`, `Progression/Balancing/CampaignModel.cs`, `LogisticsBalance`.
- Modelle: `Tools/Blender/logistics` (Knotenmast, Silo, Großlager, Frachtdock, Sammelstation, Sammeldrohne) mit
  Manifest; bis dahin Grundformen über `BuildingModels.AwaitsModel`. Eintrag in `Docs/KI_NUTZUNG.md` vor dem Einchecken.
- Dokumente: `ARCHITECTURE.md`, `README.md`, `ENTSCHEIDUNGEN.md` (ab #287), `Docs/Balancing/LOGISTIK.md` (neu fassen),
  `Docs/QA/Testwelt-Stationen.md`, `Docs/Reports/QA-019…`, `Docs/STAND_<Datum>.md` je Phase.

---

## 16. Test- und Abnahmeplan

Regeln: Durchsatz gilt als erreicht bei ± 6 % nach 14 s (wie Station 43). Bilanz heißt immer: Abweichung exakt 0 cm³
je Material (`TestWorldLedger`, `BalanceProbe`, `LiveLedger`). Jede Station hat eine Ampel; PlayMode-Tests fahren die
Stationen über `TestWorldDriver`. Je Phase laufen nur die betroffenen Klassen; ein vollständiger PlayMode-Lauf einmal
am Ende (Phase 10).

### 16.1 Neue Teststationen

| Nr. | Station | Inhalt |
| --- | --- | --- |
| 47 | Knotenmast | Abzweig und Einmündung, drei Regeln |
| 4C | Gemischte Hauptleitung | vier Materialien, drei Quellen, Sortierer am Ende |
| 4D | Vorrang und Überlauf | Lager mit Höchstbestand, Überlaufziel |
| 4E | Blockade | ein Material ohne Abnehmer auf gemischter Leitung, Warteschleife |
| 4F | Streckenbau | geplante Strecke über Hügel, ungültiger Abschnitt, Kostenprobe |
| 4G | Umbau im Betrieb | verlängern, abzweigen, aufrüsten, Knoten entfernen |
| 66 | Lagerregeln | Mindestbestand, Reserve, Höchstmenge je Minute |
| 67 | Silo und Großlager | Kapazitäten, Fremdmaterial abgelehnt |
| 29 | Frachtdock | Entladen, Beladen, Wegfahren, voller Abfluss |
| 39 | Sammeldrohnen | Feld aus fünf Robotern, eine Station |
| 3A | Überlappende Bereiche | zwei Stationen, gemeinsame Kisten |
| 82 | Gesamtnetz | Roboter, Sammelstation, Dock, Hauptleitung, Sortierer, Lager, Ports |
| 111 | Last (neue Szenarien) | „Großnetz 1 000 Knoten", „Dauerlauf 30 min" |

### 16.2 Szenarien

| # | Szenario | Vorbedingung | Eingabe | Erwartung | Messbares Kriterium | Wo |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Einfache Strecke | Trichter, 1 Mast, Stein-Port | 90 m³ einfüllen | alles kommt an | Port + Leitung + Trichter = 90 m³; Rate 120 ± 6 % | Station 41, `BeamGraphSimTests` |
| 2 | Verzweigtes Netz | Knotenmast mit 2 Abgängen in 2 Lager, Regel Gleichmäßig | 200 m³ | 100 / 100 | Abweichung ≤ 1 Schrittvolumen | 47 |
| 3 | Gemischte Hauptleitung | 3 Quellen, 4 Materialien, Sortierer A/B/C | je 60 m³ | sortenrein in den Lagern | Fremdmaterial = 0; Bilanz 0 | 4C |
| 4 | Quellen ungleicher Leistung | Mk I, II, IV münden in Mk-III-Hauptleitung | Trichter dauernd gefüllt | jede Quelle wird bedient, Summe = Engpass | Summe 1 920 ± 6 %; keine Quelle < 80 % ihres fairen Anteils | 46, 47 |
| 5 | Vorrangverteilung | Knoten Regel Vorrang, Abgang 1 Mk I, Abgang 2 Mk II | 600 m³/min einspeisen | Abgang 1 voll ausgelastet, Rest über 2 | 120 ± 6 % / 480 ± 6 % | 4D |
| 6 | Überlauf bei vollem Lager | Lager Höchstbestand 400, Überlauf-Auslass zu zweitem Lager | 700 m³ | 400 bleiben, 300 laufen über | Bestände 400 / 300; ohne Überlaufregel staut die Leitung | 4D |
| 7 | Blockierter Ausgang | Sortierer A = Filter Eisen, Ziel voll; einmal mit, einmal ohne Überlauf C | Eisen und Kupfer mischen | ohne Überlauf wartet Eisen, Kupfer fließt weiter; mit Überlauf geht Eisen nach C | Kupferrate ≥ 90 % des Sollwerts trotz Eisenstau; Zustand „blockiert durch Eisenerz" | 4E, `BeamDemandTests` |
| 8 | Mindestbestand, Reserve | Eisenlager Mindestbestand 1 000, Auslass zum Port | 1 400 m³ Eisen | 1 000 bleiben, 400 gehen zum Port | Lager = 1 000, Port + Leitung = 400 | 66, `StorageRulesTests` |
| 9 | Unterbrochene Strecke | laufende Strecke | Mast entfernen, wieder einsetzen | Abschnitt friert ein, läuft weiter | Bilanz 0; Zustand rot, danach grün; Inhalt des Masts in Rucksack oder Kapsel | 49 |
| 10 | Erweiterung im Betrieb | laufendes Netz | Abzweig an Mast 3 bauen | kein Paket geht verloren, neuer Zweig fließt nach ≤ 3 Schritten | Bilanz 0; keine Rate fällt länger als 2 s auf 0 | 4G |
| 11 | Ganze Strecke aufrüsten | 6 Masten Mk I, Guthaben passend | „Strecke aufrüsten" auf Mk II | alle Knoten Mk II, ein Betrag | Abbuchung = Summe der Differenzen; Rate 480 ± 6 % | 4G, `BeamGraphTests` |
| 12 | Knoten entfernen im Betrieb | Knotenmast mit gefüllter Warteschleife | abbauen | Inhalt → Rucksack, Rest Kapsel; Strecken enden offen | Bilanz 0; Erstattung 100 % | 4G, 55 |
| 13 | Gleichzeitig Be- und Entladen | zwei Docks (Entladen, Beladen), zwei Fahrzeuge | beide starten | beide Vorgänge laufen unabhängig | Summen beider Laderäume + Lager konstant | 29 |
| 14 | Fahrzeug verlässt das Dock | Entladen läuft bei 50 % | wegfahren | Vorgang stoppt sofort, Rest bleibt im Laderaum | Laderaum + Zwischenlager = Anfangsladung; Zustand „unterbrochen" | 29, `DockRulesTests` |
| 15 | Sammeldrohnen leeren mehrere Kisten | 5 Roboter, Station II, Auslass zum Lager | Roboter starten | keine Kiste bleibt länger als 60 s voll | Stationsdurchsatz ≥ 80 % des Tabellenwerts; Bilanz 0 | 39 |
| 16 | Überlappende Bereiche | 2 Stationen, 3 gemeinsame Kisten | laufen lassen | nie zwei Drohnen am selben Andockplatz | Zähler Doppelbelegung = 0; beide Stationen > 0 m³ | 3A, `CrateClaimsTests` |
| 17 | Volle Sammelstation | Station ohne Auslass | laufen lassen | Lager füllt sich, dann keine Starts; fliegende Drohnen entladen noch | Lager ≤ Kapazität; Zustand violett; Bilanz 0 | 39 |
| 18 | Entnahme durch Drohne, Spieler, Strecke | eine Kiste mit Strecke, Station im Bereich, Spieler an der Kiste | 20-mal E, während beide ziehen | jede Menge genau einmal gebucht | Bilanz 0 nach jedem Takt (`LiveLedger`) | 39, `CollectorRulesTests` |
| 19 | Abbau des Untergrunds | Mast, Knotenmast, Lager, Dock auf Boden | Boden aushöhlen | Masten sinken, Gebäude pausiert, Schwebeknoten bleibt | Reichweite neu bewertet; kein Verlust; Zustand korrekt | 37, 71 |
| 20 | Absenken des Lifts | Strecke am Port, Netz dahinter | Absenken auslösen | Vorwarnung nennt betroffene Abschnitte; danach rot oder weiter verbunden | Liste der Vorwarnung = tatsächlich getrennte Kanten; Bilanz 0 | `PlatformLoweringPlayTests`, 71 |
| 21 | Speichern und Laden in allen Transporten | Station 82 in vollem Betrieb: Pakete, Warteschleife, Dock mitten im Umschlag, Sammel- und Kurierdrohnen in der Luft | speichern, verändern, laden | Zustand identisch, alles läuft weiter | JSON-Vergleich gleich; Bilanz 0; jede Drohne beendet ihren Flug | 101, `SnapshotV27/28/29Tests` |
| 22 | Host und Gäste ändern gleichzeitig | Host und Gast-Probe | beide bauen an denselben Mast, ändern dieselbe Regel | einer gewinnt, der andere bekommt `net.changed`; nichts doppelt gebucht | genau eine Abbuchung; Topologie bei beiden gleich | 91, `NetworkCoopPlayTests` |
| 23 | Später Koop-Beitritt | Station 82 läuft 60 s | Gast tritt bei | Gast hat denselben Graphen und dieselben Mengen | Knoten-, Kanten-, Gebäudezahl gleich; Beitrittsbilanz besteht; Logistikanteil ≤ 400 KB | 91 |
| 24 | Erhaltung unter hoher Last | 1 000 Knoten, 12 Quellen, 4 Materialien, Zufallsumbauten aus festem Startwert | 5 min bei 4-facher Zeit | nichts entsteht oder verschwindet | Bilanz 0 nach jedem Schritt (EditMode: 100 000 Schritte) | `BeamGraphSimTests`, 111 |
| 25 | Große Netze | 1 024 Knoten, 200 Geräte | Lastszenario | Ziele aus Kapitel 13 | Werte der Abnahmetabelle; 0 Allokationen | 111, `NetworkLoadPlayTests` (Profiling) |
| 26 | Langzeittest | Station 82, Roboter fördern dauernd | 30 min (bei 4-facher Zeit) | kein Stillstand ohne Ursache, kein Speicherwachstum | Bilanz 0; Orbitmenge = Abbau − Bestände; Speicher ± 5 % | 111 |
| 27 | Migration | Stände v9, v17, v23, v26 aus den Vorlagen, dazu ein Testwelt-Stand | laden | gleiche Mengen, gleiche Wege | `Booked` je Material unverändert; Durchsatz jeder Strecke wie vorher ± 6 % | `SnapshotV27Tests` |
| 28 | Differenz alt gegen neu | beliebige lineare Kette | 10 000 Schritte in `BeamChain` und `BeamGraphSim` | gleiche Lieferfolge | Slot für Slot gleich (mit alter Materialwahl als Schalter) | `BeamGraphSimTests` |
| 29 | Kreis | Netz mit Sortierer und Drohnenroute | Kreis schließen | abgelehnt | `link.circle`, nichts gebucht | 45, `BeamGraphTests` |
| 30 | Streckenplanung | Hügel, Wasser, Steilwand | Strecke mit 3 Punkten planen | Mastplätze gültig, Kosten stimmen, Host baut dasselbe | Vorschau = gebautes Ergebnis (Plätze ± 1 cm); Abbuchung = Vorschau | 4F, `RoutePlannerTests` |

### 16.3 Neue Testklassen

EditMode: `BeamGraphTests`, `BeamGraphSimTests`, `BeamDemandTests`, `JunctionRulesTests`, `RoutePlannerTests`,
`FlowMeterTests`, `LogisticsStatsTests`, `BuildingConfigTests`, `StorageRulesTests`, `DockRulesTests`,
`CollectorRulesTests`, `CrateClaimsTests`, `LiveLedgerTests`, `NetworkBalanceTests`, `SnapshotV27Tests`,
`SnapshotV28Tests`, `SnapshotV29Tests`; erweitert: `SorterRulesTests`, `BuildingSheetTests`, `BuildCardFactsTests`,
`UiTextTests`, `TestWorldRulesTests`, `TestWorldLayoutTests`, `FinaleSettlementTests`.
PlayMode: `NetworkPlayTests`, `RouteBuildPlayTests`, `LogisticsScreenPlayTests`, `DockPlayTests`, `CollectorPlayTests`,
`NetworkCoopPlayTests`, `NetworkLoadPlayTests`; erweitert: `TestWorldLogisticsPlayTests`, `BuildingFunctionPlayTests`,
`BuildingWindowPlayTests`, `UiLayoutPlayTests`, `TestWorldSessionPlayTests`.

---

## 17. Risiken und offene Entscheidungen

### 17.1 Technische Risiken

| # | Risiko | Gegenmaßnahme |
| --- | --- | --- |
| R1 | Der Kern von `BeamNetwork` (2 803 Zeilen) wird ersetzt; größter Einzelschritt | Phase 1 ändert kein Verhalten; Fassade bleibt; Differenztest gegen `BeamChain`; alle vorhandenen Strahl- und Stationstests müssen ohne Änderung bestehen. |
| R2 | Leistungsziele bei 1 024 Knoten werden verfehlt | Messung in Phase 4 vor allen weiteren Inhalten; Rückfallgrenze 512. |
| R3 | Nachfragesignal flattert an fast vollen Zielen | Platz in ganzen Schrittvolumen melden, unterwegs befindliche Menge abziehen, Zustand erst nach 3 Schritten wechseln (wie `LimitMemory`). |
| R4 | Umfang der Übersicht (Netzkarte) | Phase 7 in drei Teilen; Listen und Summen sind ohne Karte nutzbar. |
| R5 | Versionssprünge trennen Koop-Builds | höchstens drei Sprünge, jeweils am Phasenende. |
| R6 | Sechs neue Blender-Modelle | zuerst Grundformen (`AwaitsModel`), Modelle gebündelt in Phase 10. |
| R7 | Abnahmemessung braucht Windows-Release, gearbeitet wird auf dem Mac | Vergleichslauf Editor/Mac je Phase, Windows-Messung in Phase 4 und 10; im Bericht getrennt ausweisen. |
| R8 | Gamepad ist voll belegt | nur Halte-Belegungen und Menüeinträge; `UiLayoutPlayTests` und `InputHintsTests` prüfen. |
| R9 | Gast-Anzeige weicht vom Host ab | Ansicht je Schritt mit Schrittzähler; der Gast rechnet nie selbst, er interpoliert nur. |
| R10 | Tunnel und Schächte sind mit Masten nicht erreichbar (30 m freier Himmel) | Entscheidung E7; bis dahin Schwebeknoten und klarer Grund in der Vorschau. |

### 17.2 Offene Designentscheidungen (mit Empfehlung)

| # | Frage | Varianten | Empfehlung |
| --- | --- | --- | --- |
| E1 | Kernmodell | A Ketten + Gebäude · B Graph mit Slots · C Flussmodell | **B** |
| E2 | Wo wird verzweigt? | nur Gebäude · **jeder Mast als Knotenmast** · eigenes Knotengerät | Knotenmast an jedem Mast; Gebäude für kluge Regeln |
| E3 | Strecken je Port | 1 (heute) · gestaffelt 1 / 1 / 2 / 2 / 3 / 4 nach Logistikstufe | gestaffelt; kleiner Eingriff, löst den Spätspiel-Deckel |
| E4 | Mk V „Hauptstrahl" | nein · ja ab Auftrag 15 | erst in Phase 10 nach Messung entscheiden; mit E3 womöglich unnötig |
| E5 | Zugang zur Übersicht | Taste + Inventarreiter · baubare Logistikzentrale | Taste und Reiter; Information hinter einem Gebäude zu verstecken hilft der Planung nicht |
| E6 | Fahrzeugstation | zwei Gebäude · ein Frachtdock mit Betriebsart | ein Frachtdock |
| E7 | Tunnel und Schächte | nichts · „Innenmast" (ohne Himmelsregel, an Wand oder Decke) | Innenmast als Zusatz zu Phase 3, wenn gewünscht (eigene Platzierungsregel und Modell) |
| E8 | Sammelstation abreißen mit Drohnen in der Luft | verweigern (wie Sender) · erlauben, Ladung wird Kapsel (wie Hangar) | erlauben |
| E9 | Arbeitsbereich | Radius + Kistenauswahl · frei gezeichnetes Vieleck | Radius + Auswahl |
| E10 | Netzgrenze | fest 1 024 · nach Lizenz gestaffelt (128 / 256 / 512 / 1 024) | fest; Kosten begrenzen ohnehin |
| E11 | Tasten | P Logistikmodus, Tab Übersicht, Select halten | wie genannt (P, F1, F2, F4, F7 sind frei) |
| E12 | Faire Materialwahl im Trichter auch für alte Anlagen | ja · nur neue Strecken | ja; einzige bewusste Verhaltensänderung für Bestand |

### 17.3 Eigene Zusatzideen, kritisch bewertet

| Idee | Spielernutzen | Aufwand | Wirkung auf die Herausforderung | Urteil |
| --- | --- | --- | --- | --- |
| Nachfragesignal | hoch (keine toten Leitungen durch Fremdmaterial) | mittel | erhält sie: fehlende Abnehmer bleiben sichtbar und müssen gebaut werden | aufnehmen |
| Warteschleife am Knotenmast | hoch | gering | mildert nur kurze Störungen, Dauerstau bleibt | aufnehmen |
| Live-Bilanz | nur Entwicklung und Tests | gering | keine | aufnehmen |
| Stau-Meldung als Toast („Hauptleitung Nord steht: Eisenerz") | mittel | gering | zeigt das Problem, löst es nicht | aufnehmen (Phase 7) |
| Mk V | mittel, nur Endgame | mittel (Modell, Tabelle) | neue Bauaufgabe parallele Stränge | offen (E4) |
| Innenmast | hoch im Tiefbau | mittel | öffnet Höhlen für Logistik | offen (E7) |
| Streckenvorlagen kopieren | mittel | hoch | nimmt Planungsarbeit ab | ablehnen |
| Verteilung nach Zielvorrang über mehrere Knoten hinweg | gering | hoch | wäre eine Wegsuche, widerspricht dem Auftrag | ablehnen |
| Logistikzentrale als Gebäude | gering | mittel | versteckt Information | ablehnen |

---

## 18. Reihenfolge der Implementierung

Erst der Kern ohne sichtbare Änderung, dann das Netz, dann der Baukomfort, dann die Größe, dann Gebäude und Regeln,
dann Übersicht, zuletzt die zwei neuen Stationen und das Balancing. Begründung: Jede spätere Phase braucht feste
Kennungen und den Graphen; die Leistungsarbeit muss vor den großen Teststationen liegen, weil die Testwelt sich heute
64 Masten teilt; die Übersicht braucht die Messwerte aus Phase 2; Dock und Sammelstation brauchen das gemeinsame
Einstellungsformat aus Phase 5.

```
P0 Vorarbeit ─▶ P1 Graphkern ─▶ P2 Knotenmast ─▶ P3 Streckenbau ─▶ P4 Große Netze
                                      │                                  │
                                      └────────▶ P7 Übersicht ◀──────────┤
                                 P5 Lager ─▶ P6 Sortierer/Zusammenführer ┤
                                      └─▶ P8 Frachtdock ─▶ P9 Sammeldrohnen ─▶ P10 Balancing und Abschluss
```

---

## 19. Entwicklungsphasen (jede einzeln spielbar und prüfbar)

| Phase | Inhalt | Danach spielbar und prüfbar | Spielstand | Abnahme |
| --- | --- | --- | --- | --- |
| **0 Vorarbeit** | `LogisticsClock` (fester Takt, Deckel, feste Reihenfolge); `HoveringMask` und `portFlow` berichtigt; toter Code (`RobotTakers`, `TrySpill`) entfernt; `LiveLedger`; Grundmessung; veraltete Stellen in `ARCHITECTURE.md` und `LOGISTIK.md` berichtigt | Spiel verhält sich wie vorher | v26 | alle vorhandenen Strahl-, Gebäude- und Testwelt-Tests unverändert grün; Bericht QA-019 (Grundlast) |
| **1 Graphkern** | `BeamGraph`, `BeamGraphSim` hinter der Fassade `BeamNetwork`; feste Kennungen in Absichten; Migration | alle heutigen Ketten laufen auf dem neuen Kern | v27 | Szenarien 1, 9, 27, 28, 29; Stationen 41–4B, 81, 91, 101 grün |
| **2 Knotenmast** | Abzweig und Einmündung, Regeln, Nachfragesignal, Warteschleife, faire Materialwahl, `FlowMeter` | Beispielnetz des Auftrags baubar (noch Mast für Mast) | v27 | Szenarien 2–5, 7; Stationen 47, 4C, 4E |
| **3 Streckenbau** | `RoutePlanner`, Vorschau, `route_build`, verlängern, abzweigen, Abschnitt entfernen, Strecke aufrüsten, umdrehen, benennen; Gamepad-Belegung | Strecke in drei Klicks; Umbau im Betrieb | v27 | Szenarien 10–12, 22, 30; Stationen 4F, 4G; `BuildPanelPlayTests` |
| **4 Große Netze** | Darstellung nah und fern, Bodenwacht, Koop-Abgleich mit Ansichten, Grenze 1 024 | Großanlage läuft flüssig, Gast sieht fließende Fracht | v27 | Szenarien 23–25; Bericht QA-020 (Mac und Windows) |
| **5 Lager** | `BuildingConfig`, `StorageRules`, Lagerfenster, mehr Anschlüsse, Silo, Großlager (Grundformen) | Mindestbestand, Überlauf, sortenreines Silo | v28 | Szenarien 6, 8; Stationen 66, 67, 4D |
| **6 Sortierer und Zusammenführer** | neue Betriebsarten, Blockadeverhalten, Eingangsregeln, Messwerte im Fenster | alle Verteilarten einstellbar | v28 | Szenarien 5–7; Stationen 44–46 erweitert |
| **7 Übersicht und Logistikmodus** | a) Zustände, Farben, Symbole, Pfeile in der Welt · b) Übersicht mit Listen, Summen, Problemen · c) Netzkarte, Benennen, Markieren, Materialweg; Statistik für Gäste | Engpass in Sekunden zu finden | v28 | `LogisticsScreenPlayTests`, `UiLayoutPlayTests`, Handprüfung mit zwei Instanzen |
| **8 Frachtdock** | `DockRules`, Gebäude, Fenster, Fahrzeugerkennung, Be- und Entladen | Transporter in einer Minute entladen und wegfahren | v29 | Szenarien 13, 14; Station 29 |
| **9 Sammeldrohnenstation** | `CollectorRules`, `CrateClaims`, Gebäude, Bereich, Fenster, Darstellung | Roboterfeld ohne Einzelstrecken | v29 | Szenarien 15–18; Stationen 39, 3A |
| **10 Balancing und Abschluss** | Tabellen gegen Messung, E3/E4, Kampagnenmodell, Blender-Modelle, Gesamtstation 82, Dauerlauf, Finalabrechnung, Dokumente | Kampagne von Auftrag 1 bis 18 mit Netz | v29 | Szenarien 19–21, 26; vollständiger EditMode- und einmal vollständiger PlayMode-Lauf; QA-021 |

Jede Phase endet mit Statusbericht `Docs/STAND_<Datum>.md`, den Entscheidungen in `ENTSCHEIDUNGEN.md`, angepasster
`ARCHITECTURE.md`/`README.md` und einem eigenen Commit-Block auf `feature/logistiknetz` (kein Push, kein PR ohne Auftrag).

---

## 20. Empfehlungen

1. **Variante B freigeben** (Graph mit Knotenmast). Sie hält die bewährte Paket- und Bilanzlogik, macht alte Ketten zum
   Sonderfall und ist die einzige Variante, die alle Punkte des Auftrags ohne Wegsuche erfüllt.
2. **Phase 0 und 1 zuerst und ohne neue Funktionen.** Der Kernumbau ist das größte Risiko; er soll allein gegen die
   vorhandenen Tests bestehen, bevor sich Verhalten ändert.
3. **E3 (mehrere Strecken je Port) früh entscheiden**, weil sonst kein Netz die Kabine im Spätspiel füllen kann und der
   Ausbau sich dann nicht über den ganzen Spielverlauf lohnt.
4. **Mastlimit erst nach Messung anheben** (Phase 4), mit der Grenze als Einstellung und 512 als Rückfall.
5. **Ein Frachtdock, eine neue Sammelstation**, beide auf vorhandener Technik (`Transload`, `CourierRules`,
   `DroneFlight`); Hangar und Kuriere bleiben unangetastet.
6. **Überlauf und Blockadeverhalten immer als ausdrückliche Einstellung**, nie als stilles Umleiten; das heutige
   stille Überspringen im Sortierer wird sichtbar gemacht.
7. **Zahlen als Tabellen im Code mit Tests** (`NetworkBalanceTests`) und `Docs/Balancing/LOGISTIK.md` neu fassen; die
   Datei widerspricht dem Code heute an mehreren Stellen.
8. **Tests wie gewohnt nur für berührte Bereiche**, ein vollständiger PlayMode-Lauf einmal am Ende von Phase 10.

---

## Verification

So wird jede Phase von Ende zu Ende geprüft (Editor über Unity MCP, wie in `Docs/STAND_2026-12-21b.md`):

1. **EditMode**, betroffene Klassen, dann einmal vollständig (rund 2–3 min):
   `unity test . --mode EditMode --output Logs/editmode-results.xml` bzw. `mcp__UnityMCP__run_tests` mit
   `PlanetHarvest.Tests.<Klasse>` (z. B. `BeamGraphSimTests`, `SnapshotV27Tests`).
2. **PlayMode**, nur die Klassen der Phase (z. B. `TestWorldLogisticsPlayTests`, `NetworkPlayTests`,
   `BuildingFunctionPlayTests`, `TractorBeamTests`); den vollständigen Lauf erst in Phase 10.
3. **Testwelt von Hand:** Szene `PlanetHarvest_Testgelaende`, F8, die Stationen der Phase anfahren, Szenarien starten,
   Ampeln und Reiter „Welt → Bilanz" prüfen; Reiter „Leistung" für die Werte aus Kapitel 13.
4. **Koop:** Gast-Probe an Station 91; zusätzlich zwei Instanzen (Koop-Testbuild mit `-ph-testwelt` als Host, Editor
   als Gast) für alles, was ein Gast sieht (fließende Fracht, Übersicht, Logistikmodus).
5. **Spielstand:** Rundlauf an Station 101 im vollen Betrieb; ein vor der Phase gespeicherter Stand muss laden und
   dieselbe Bilanz zeigen.
6. **Leistung:** Lastszenarien an Station 111, `TestWorldLoadPlayTests`/`NetworkLoadPlayTests` (Kategorie Profiling),
   Ergebnis als `Docs/Reports/QA-NNN-*.md`; Windows-Release-Messung in Phase 4 und 10.
7. **Repository:** `powershell -File Tools/Validate-Repository.ps1` (auf dem Mac der Python-Nachbau der Regeln; im
   Bericht ausweisen, was nicht lief).

Der Abschlussbericht jeder Phase nennt die echten Änderungen, die exakt ausgeführten Tests mit Ergebnis und die nicht
geprüften Bereiche.

