# KI-Nutzung in Planet Harvest · Dokumentation für Steam

Stand: 02.01.2027. Pflegen bei jeder neuen KI-Nutzung (siehe Abschnitt 7) und vor jeder Einreichung bei Steam prüfen.
Diese Datei ist eine interne Arbeitsgrundlage, keine Rechtsberatung.

## 1. Kurzfassung

| Frage im Steam-Fragebogen | Antwort für Planet Harvest |
| --- | --- |
| **Vorab erzeugte Inhalte (Pre-Generated)**: Inhalte, die mit dem Spiel ausgeliefert, von Spielern genutzt und während der Entwicklung mit Hilfe von KI-Werkzeugen erstellt wurden | **Ja.** 3D-Modelle (aus KI-geschriebenen Blender-Skripten), Spieltexte und Übersetzung Deutsch/Englisch, synthetisierte Klänge, prozedurale Welt und mit einem Bildmodell gemalte UI-Grafiken. Konzeptbilder aus ChatGPT dienten als Vorlage für das Aussehen. |
| **Live erzeugte Inhalte (Live-Generated)**: Inhalte, die während des Spiels mit KI erzeugt werden | **Nein.** Das Spiel enthält kein KI-Modell und ruft keinen KI-Dienst auf. |
| Was nicht im Fokus der Offenlegung steht | KI als reines Effizienzwerkzeug bei der Entwicklung (Programmierassistenten Claude Code und Codex, Unity-MCP-Werkzeuge). Hier trotzdem intern dokumentiert. |

Vorgeschlagener Text für den Fragebogen und die Shopseite: Abschnitt 4.

## 2. Was Steam verlangt

Quelle: Steamworks-Dokumentation „Content Survey“, <https://partner.steamgames.com/doc/gettingstarted/contentsurvey>
(gelesen am 19.12.2026). Zitate im Original.

- Der Inhaltsfragebogen (Content Survey) muss vor der Prüfung ausgefüllt sein. Sein dritter Teil heißt **„Generative
  Artificial Intelligence Content“**: „The third part of the survey deals with generative artificial intelligence in your
  development or product.“
- Zwei Kategorien:
  - **Pre-Generated:** „Any kind of content that ships with your game and is consumed by players that is created with the
    help of AI tools during development.“
  - **Live-Generated:** „Any kind of content created with the help of AI tools while the game is running.“ Hier verlangt
    Valve eine Beschreibung der Schutzmaßnahmen: „you'll need to tell us what kind of guardrails you're putting on your AI
    to ensure it's not generating illegal content.“ Live erzeugte sexuelle Inhalte für Erwachsene veröffentlicht Valve
    derzeit nicht.
- **Was nicht im Fokus steht:** „We are aware that many modern game development environments have AI powered tools built
  into them. Efficiency gains through the use of these tools is not the focus of this section. Instead, it is concerned
  with the use of AI in creating content that ships with your game, and is consumed by players. This includes content such
  as artwork, sound, narrative, localization, etc.“ Programmierassistenten werden dort nicht ausdrücklich genannt. Wir
  behandeln sie deshalb als Effizienzwerkzeug, legen aber offen, wo ihr Ergebnis Inhalt wurde (Modelle, Texte, Klänge).
- **Rechte und Prüfung:** „Under the Steam Distribution Agreement, you promise Valve that your game will not include
  illegal or infringing content, and that your game will be consistent with your marketing materials.“ Die Prüfung vor der
  Veröffentlichung bewertet KI-Inhalte wie alle anderen Inhalte. Die Inhaltsregeln gelten auch für Inhalte, die nicht
  offengelegt wurden.
- **Änderungen nach der Freigabe:** Einige Antworten lassen sich nach der Freigabe nur über den Steam-Support ändern
  (<https://help.steampowered.com/wizard/HelpWithPublishing?issueid=901>), mit einer Zusammenfassung der Änderung, dem
  betroffenen Teil des Fragebogens und einer Anleitung, wie Prüfer den Inhalt im Spiel erreichen.
- **Shopseite:** Die Angaben erscheinen öffentlich auf der Shopseite im Abschnitt „AI Generated Content Disclosure“. Diese
  Darstellung ist nicht auf der gelesenen Valve-Seite beschrieben, sondern stammt aus Drittquellen; beim Ausfüllen prüfen.

Nicht bestätigt: Mehrere Blogs sprechen von einer Neufassung des KI-Abschnitts im Jahr 2026. Eine offizielle Valve-Seite
dazu wurde nicht gefunden; die Ankündigung vom Januar 2024 (<https://store.steampowered.com/news/group/4145017/view/3862463747997849618>)
ließ sich nicht maschinell lesen. Vor der Einreichung die Fragen im Steamworks-Fragebogen selbst gegen diese Datei halten.

## 3. Bestandsaufnahme

Ermittelt aus dem Repository am 19.12.2026: Git-Historie (Co-Autor-Angaben), Paketliste, Asset-Ordner, Bildmetadaten (C2PA).

### 3.1 Inhalte, die mit dem Spiel ausgeliefert werden (offenlegungspflichtig)

| Bereich | Wie KI beteiligt war | Ausgeliefert | Nachweis |
| --- | --- | --- | --- |
| **3D-Modelle** (Gebäude, Fahrzeuge, Werkzeuge, Roboter, Pflanzen, Landschaft, Küstenstädte, Alien-Technik, Space Elevator, Orbitalkanone, seit 24.12.2026 auch sieben Pflanzenarten und sechs Bauwerke des Meeresgrunds, `Flora/Kelp_Giant` … `Shell_Spire` und `Coast/Sea_*`, #512, #513; 200+ Dateien unter `Assets/_Game/Art/Models`) | Die Modelle werden von Python-Skripten in Blender erzeugt (`Tools/Blender/**`). Die Skripte wurden mit Claude Code geschrieben (alle 26 Commits in `Tools/Blender` mit Claude als Co-Autor). Auch das Modell der Orbitalkanone (`Tools/Blender/kanone`, 22.12.2026) entsteht aus Blender-Skripten, die mit Claude Code geschrieben wurden. Ebenso die neue Raumstation (`Tools/Blender/station`, `Art/Models/Station/OrbitalStation.fbx`, 24.12.2026, #497): Blender-Skripte mit Claude Code, ohne Vorlagenbild und ohne Bild- oder 3D-Generator; die Raumstation ISS war nur grobe Richtung, keine Nachbildung. Am 23.12.2026 kamen auf demselben Weg dazu: die zwölf Materialbehälter der Kanone (`Tools/Blender/kanone/k_containers.py`), 38 Modelle für Städte und Ruinen (`Tools/Blender/staedte` → `Art/Models/Coast`, ersetzen die 37 alten Stadtmodelle) und 16 Pflanzenarten (`Tools/Blender/pflanzen` → `Art/Models/Flora`). Ebenfalls am 23.12.2026 wurden die sechs Alien-Werkzeuge (`Tools/Blender/werkzeuge`) und die sieben Fahrzeuge (`Tools/Blender/fahrzeuge`) auf demselben Weg neu modelliert (ENTSCHEIDUNGEN #408–#416, #427, #431). Noch am selben Tag entstanden sie auf Wunsch des Nutzers erneut von Grund auf, dazu die Transportdrohne, die Rastergebäude und die fünf Strahlgeräte (`Tools/Blender/gebaeude`); neu ist nur die gemeinsame Netzprüfung (`Tools/Blender/common`), die Art der KI-Nutzung bleibt gleich (ENTSCHEIDUNGEN #441–#450). Keine Modelle aus einem Bild-zu-3D-Generator. Am 24.12.2026 auf demselben Weg überarbeitet: die 16 Pflanzenarten mit feineren Kronen (`Tools/Blender/pflanzen`, ENTSCHEIDUNGEN #468) und der Riesenbohrer ohne Stützen (`Tools/Blender/fahrzeuge/f03_riesenbohrer.py`, #465). Am 25.12.2026 bekamen sechs Fahrzeuge auf demselben Weg eine Federung im Modell (Federbeine, Bälge, Kristallkolben, pendelnde Raupen, geteilte Kette des Riesenbohrers; `Tools/Blender/fahrzeuge/f01`–`f06`, ENTSCHEIDUNGEN #526–#530), geschrieben von Claude Code (Fable 5.2, die Modellmodule von vier Agenten mit Claude Opus 5.6). Keine neue Art von Inhalten. | ja | `git log -- Tools/Blender`, Manifeste in `Tools/Blender/*/manifest.json`, `Tools/Blender/staedte/manifest/`, `Tools/Blender/pflanzen/manifest/`, `Tools/Blender/gebaeude/manifest/`, `Tools/Blender/fahrzeuge/manifest/`, ENTSCHEIDUNGEN #379, #386, #396, #441–#450 |
| **Visuelle Vorlagen** | Konzept- und Referenzbilder von ChatGPT (Bildmodell gpt-image) legten Stil, Küstenstädte, Teleporter und Space Elevator fest; die Modelle wurden danach gebaut. Für die Orbitalkanone stellte der Entwickler am 22.12.2026 ein Konzeptbild bereit (`Konzept_Weltraumkanone.png`), das nur die grobe Richtung für das Modell vorgab; es stammt ebenfalls von ChatGPT (Angabe des Entwicklers vom 22.12.2026: „ChatGPT Astra“). Am 30.12.2026 stellte der Entwickler fünf Referenzbilder für die Menüs und Gerätefenster bereit (`Docs/Art/Referenzen/UI/`: Drohnensender, Drohnensender mit Auswahlseite, Präzisionsroboter, Sortierer, Space Elevator); sie gaben nur die Richtung für den Look „Gehäuse“ vor (#594), nichts daraus wurde übernommen oder nachgezeichnet. Die Bilder selbst liegen nur in `Docs/` und werden **nicht** ausgeliefert. | nein (nur Einfluss auf ausgelieferte Modelle und Oberflächen) | C2PA-Signatur „ChatGPT / gpt-image / trainedAlgorithmicMedia“ in `Docs/Art/Kuestenplanet/01–03*.png`, `Docs/Art/Referenzen/Konzept_Teleporter_Space_Elevator.png`, `Docs/Art/Referenzen/Referenz_Charaktere.png` (vier Bergleute, 19.12.2026); `Docs/Art/Referenzen/Konzept_Weltraumkanone.png` (22.12.2026) trägt dieselbe Signatur, vom Entwickler am 22.12.2026 bestätigt; `Referenz_Inventar.png` mit C2PA „Claude provided this file“; `Referenz_Bergbau.png` ohne Herkunftsangabe; die fünf Bilder in `Docs/Art/Referenzen/UI/` (30.12.2026) tragen die C2PA-Signatur „ChatGPT / gpt-image“ |
| **Spielbare Charaktere** (`Assets/_Game/Art/Models/Characters/CH_Player_*.fbx`, Pixelgesicht-Vorlagen in `Characters/FaceTemplates.cs`) | Modelle, Skelett und Animationen entstehen aus Blender-Skripten (`Tools/Blender/charaktere`), die mit Claude Code geschrieben wurden; kein Bild-zu-3D-Generator. Vorlage für Aussehen und Gesichter war ein ChatGPT-Bild (siehe Zeile „Visuelle Vorlagen“). Die zwölf Gesichtsvorlagen sind von Hand gesetzte 16×10-Pixelmuster im Code. | ja | `Tools/Blender/charaktere`, ENTSCHEIDUNGEN.md #261; am 23.12.2026 auf demselben Weg neu modelliert und neu animiert (#428–#430); am 29.12.2026 durch fünf neue Figuren im Plattenanzug ersetzt (#572–#574, `Tools/Blender/figur_neu`): Formen, Kletterclips und die gebackenen Texturen `Art/Textures/Characters/TX_Character_*` entstehen aus Blender-Skripten von Claude Code; Vorlage für Rot war ein vom Entwickler gestelltes Bild (Herkunft nicht vermerkt), kein Bild- oder 3D-Generator |
| **Symbole** (`Assets/_Game/Art/Icons`) | Ausgangsbilder und Werkzeugumrisse aus dem Modell im Spiel (`Editor/IconBaker`, mit Claude geschrieben). Gemalte Ersetzungen stehen mit ihrem Original in `Docs/Art/Quellen/UI/Icons.tsv`. Handwerkzeuge und Dynamit bleiben beim Modellbild. | ja | #482–#484, #643, Git-Historie |
| **UI · Stilblatt** (02.01.2027) | OpenAI Imagegen, Modellkennung `gpt-image` laut C2PA. Neun Modellbilder und die Fenstervorlagen bestimmen Farben, Strich und Licht für die Serie. | nein | `Docs/Art/Referenzen/UI/Stilblatt_Grafik.png`, Original unter `Docs/Art/Quellen/UI/` |
| **UI · Materialien** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat zwölf `Material_*.png` nach den jeweiligen Modellbildern und dem Stilblatt für Materiallisten, Vorräte und HUD gemalt. Der Editor skaliert auf 256 × 256 Pixel. | ja | `Docs/Art/Quellen/UI/Icons/Material_*.png` mit C2PA und `Prompts/Icons-Material_Soil.md` |
| **Texturen** (`Assets/_Game/Art/Textures`: CargoPanel, DispatchStripes, RegolithGrain) | **Herkunft nicht geklärt** (keine Metadaten, eingecheckt mit dem Projektstart). | ja | offen, siehe Abschnitt 8 |
| **Spieltexte und Übersetzung** (alle Menü-, HUD-, Hilfe-, Auftrags-, Finale- und Kommentartexte, Deutsch und Englisch, `UI/Localization*.cs`) | Mit Claude Code und Codex geschrieben und übersetzt, von den Entwicklern beauftragt und geprüft. Valve nennt „narrative, localization“ ausdrücklich. | ja | Git-Historie |
| **Klänge** (`Assets/_Game/Art/Audio`, seit 25.12.2026: 362 Klänge in rund 550 WAV-Dateien, #533–#540; seit 27.12.2026 382 Klänge in 596 WAV-Dateien: 20 für Emotes, Möbel und Türen, #549, auf demselben Weg entstanden; zehn davon enthalten Aufnahmen aus den schon genannten CC0-Paketen, kein neues Paket, siehe `Quellen_CC0.txt`; seit 31.12.2026 387 Klänge in 601 WAV-Dateien: fünf für Freischaltungen, Kuppel und Errungenschaften, rein erzeugt, ohne Aufnahmen) | Die Klänge entstehen im Klangbausatz `Tools/Audio`: je Klang ein Rezept in Python (numpy), das offline rechnet (Oszillatoren, Rauschen, Filter, Hall, Schichten), dazu Prüfung und Kontrollblatt. Rezepte, Bausatz und das Klangsystem im Spiel (`Audio/SoundBoard` u. a.) wurden mit Claude Code geschrieben; die Rezepte von Claude-Agenten (Opus 5.6) nach Messwerten und Spektrogrammen; abgehört und beurteilt werden sie von den Entwicklern (`Editor/SoundAudition`). **Kein KI-Audiomodell**: Keine Datei stammt aus einem Klang-, Musik- oder Sprachgenerator; das im Editor vorhandene Werkzeug `generate_audio` wurde nicht benutzt. Ein Teil der Klänge enthält bearbeitete **fremde Aufnahmen unter CC0** (siehe 3.4). Als Rückfall ohne Klangbank bleiben die zur Laufzeit synthetisierten Klänge von Schuss, Finale und Grabung (`Audio/CannonVoice`, `Audio/FinaleVoice`, `Audio/SiteChime`, `Audio/SynthClip`, #492–#495), ebenfalls Code mit Claude. | ja | `Tools/Audio/manifest.json` (je Klang: Rezeptgruppe, verwendete Aufnahmen), `Tools/Audio/rezepte`, Git-Historie |
| **Welt und Level** (Küstenplanet `World/Kuestenplanet.bytes`, Biome, Höhlen, Erzverteilung, Städte) | Prozeduraler Generator, mit Claude geschrieben; die Welt wird einmal gebacken und ausgeliefert. Kein KI-Modell zur Laufzeit. | ja | `Planets/CoastWorldGenerator`, `Editor/WorldBakeTool` |
| **Shader, Effekte, Benutzeroberfläche** | Code und Layout mit Claude/Codex geschrieben. | ja | Git-Historie |
| **Emotes, Einrichtung, Türen** (27.12.2026, #543–#549: sieben Clips `Dance`, `SitGround`, `SitSeat`, `Clap`, `Point`, `Shrug`, `HighFive` in `CH_Player_*.fbx`; zehn Möbel `Building_Bench` … `Building_Foosball`; Bauteile `Kit_DoorLeaf`, `Kit_BarLeaf`, `Kit_GateFrame`, `Kit_GateLeaf`, `Kit_Window`; ihre Bauplan-Bilder `Build_*.png`) | Wie die übrigen Modelle und Animationen: aus Blender-Skripten der Bausätze (`Tools/Blender/charaktere`, `gebaeude` g20–g29, `konstruktion` k11–k15), geschrieben von Claude-Agenten (Opus 5.6) und mit den Prüfungen der Bausätze abgenommen (`--clipcheck`, Netz- und Fugenprüfung). Die ersten Ansichten hat `Editor/IconBaker` gerendert. Die neuen Ansichten stehen unter UI · Bauplanbilder. Bei den Modellen und Bewegungen kam kein 3D- oder Bewegungsgenerator zum Einsatz. Regeln, Texte (de/en) und Spielcode mit Claude Code. | ja | Manifeste der Bausätze, Git-Historie |
| **UI · Bauplanbilder** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat die Gebäude, Geräte, Möbel und Bauteile aus den entsprechenden Ansichten im Spiel für die Karten gemalt. 51 Ausgaben `Build_*.png` mit 256 × 256 Pixeln. Trichter und Wasserstrahl benutzen dasselbe Motiv. | ja | `Docs/Art/Quellen/UI/Icons/Build_*.png` mit C2PA, `Icons.tsv` und `Prompts/Icons-Build_*.md` |
| **UI · Fahrzeuge** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat die sieben Fahrzeugkarten `Vehicle_*.png` für Werkstatt, HUD und Menüs aus den jeweiligen Modellbildern und dem Stilblatt gemalt. Der Editor bringt sie auf 256 × 256 Pixel. | ja | `Docs/Art/Quellen/UI/Icons/Vehicle_*.png` mit C2PA, `Icons.tsv` und `Prompts/Icons-Vehicle_HoverBike.md` |
| **UI · Scanner und Bauplan** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `Scanner.png` und `Tool_Blueprint.png` für Ausrüstung und Schnellzugriff nach dem Stilblatt und den bisherigen Dateien gemalt. Ausgabe mit 256 × 256 Pixeln. | ja | `Docs/Art/Quellen/UI/Icons/Scanner.png`, `Tool_Blueprint.png` mit C2PA und `Prompts/Icons-Scanner.md` |
| **UI · Umrisse** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat 48 Vorlagen für Werte, Zustände, Aktionen, Maus, Gesten und weitere Symbole anhand des Kontrollblatts und des Stilblatts gemalt. Zehn Umrisse stammen aus den jeweiligen neuen Farbbildern. Der Editor schreibt die 58 `Glyph_*.png` mit 96 × 96 Pixeln in tönbaren Kanälen. | ja | `Docs/Art/Quellen/UI/Icons/Glyph_*.png` mit C2PA, `Icons.tsv` und `Prompts/Icons-Glyph_*.md` |
| **UI · Sortierer** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `Hopper.png`, `Outlet.png`, `Manifold.png` als Bestandstrichter, Auswahltaste und Verzweigung für die drei Ausgänge gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Sortierer/`. | ja | `Docs/Art/Quellen/UI/Sortierer/` mit C2PA, `Geraete.tsv` und `Prompts/Sortierer-Hopper.md` |
| **UI · Zusammenführer** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `Combiner.png`, `FeedTube.png` für das Zwischenlager und seine Leitungen gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Zusammenfuehrer/`. | ja | `Docs/Art/Quellen/UI/Zusammenfuehrer/` mit C2PA, `Geraete.tsv` und `Prompts/Zusammenfuehrer-Combiner.md` |
| **UI · Knoten** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `LoopHead.png`, `Coupling.png` für die sichtbare Warteschleife und die lösbare Verbindung zwischen zwei Knoten gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Knoten/`. | ja | `Docs/Art/Quellen/UI/Knoten/` mit C2PA, `Geraete.tsv` und `Prompts/Knoten-LoopHead.md` |
| **UI · Frachtdock** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `HaulBin.png`, `DockBin.png`, `FilterValve.png` als Laderaum, stationären Puffer und Materialwähler gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Frachtdock/`. | ja | `Docs/Art/Quellen/UI/Frachtdock/` mit C2PA, `Geraete.tsv` und `Prompts/Frachtdock-HaulBin.md` |
| **UI · Puffer, Silo und Großlager** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `BufferCabinet.png`, `SiloCabinet.png`, `WarehouseCabinet.png` für die Bestandsanzeige von Pufferlager, Silo und Großlager gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Lager/`. | ja | `Docs/Art/Quellen/UI/Lager/` mit C2PA, `Geraete.tsv` und `Prompts/Lager-BufferCabinet.md` |
| **UI · Sammeltrichter** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `Intake.png`, `PackShell.png` für Trichter und Rucksack im Einwurf gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Trichter/`. | ja | `Docs/Art/Quellen/UI/Trichter/` mit C2PA, `Geraete.tsv` und `Prompts/Trichter-Intake.md` |
| **UI · Kugeltank** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `WaterSphere.png`, `WaterWheel.png` für das runde Sichtfenster und die beiden Handräder gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Kugeltank/`. | ja | `Docs/Art/Quellen/UI/Kugeltank/` mit C2PA, `Geraete.tsv` und `Prompts/Kugeltank-WaterSphere.md` |
| **UI · Pumpen** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `PumpDrive.png`, `WaterCell.png`, `PumpFloat.png`, `IntakeFoot.png` für Antrieb, Tank, Schwimmkörper und Saugkorb aller drei Pumpen gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Pumpen/`. | ja | `Docs/Art/Quellen/UI/Pumpen/` mit C2PA, `Geraete.tsv` und `Prompts/Pumpen-PumpDrive.md` |
| **UI · Pumpwerk** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `BoostCore.png`, `PumpPort.png` für Druckverteiler und Pumpenfassungen gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Pumpwerk/`. | ja | `Docs/Art/Quellen/UI/Pumpwerk/` mit C2PA, `Geraete.tsv` und `Prompts/Pumpwerk-BoostCore.md` |
| **UI · Drohnenempfänger** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `SenderPod.png`, `ParcelCopter.png`, `FreightBox.png`, `LandingStore.png` für die Senderwahl, den Flug, die Fracht und das Lager am Landeplatz gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Empfaenger/`. | ja | `Docs/Art/Quellen/UI/Empfaenger/` mit C2PA, `Geraete.tsv` und `Prompts/Empfaenger-SenderPod.md` |
| **UI · Drohnensender** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `LoadTray.png` als ruhende Fassung für die Ladeanzeige und Materialwahl gemalt. Die Flugstrecke nutzt dieselben vier Ebenen wie der Empfänger. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Sender/`. | ja | `Docs/Art/Quellen/UI/Sender/` mit C2PA, `Geraete.tsv` und `Prompts/Sender-LoadTray.md` |
| **UI · Roboterdepot** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `DepotFront.png`, `MeterHood.png`, `RobotChest.png`, `DigArea.png`, `MineLayers.png` für das leere Depot, die Einfassung der Fortschrittsanzeige, die Materialkiste, die Abbauzone und den Querschnitt des Schachts gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Depot/`. | ja | `Docs/Art/Quellen/UI/Depot/` mit C2PA, `Geraete.tsv` und `Prompts/Depot-DepotFront.md` |
| **UI · Traktorstrahl** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `BeamGate.png`, `RelayRail.png` für die beiden Anschlüsse und die Leitung zwischen den Masten gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Strecke/`. | ja | `Docs/Art/Quellen/UI/Strecke/` mit C2PA, `Geraete.tsv` und `Prompts/Strecke-BeamGate.md` |
| **UI · Sammeldrohnenstation** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `ScannerDish.png` für das Radar der Sammeldrohnenstation gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Sammler/`. | ja | `Docs/Art/Quellen/UI/Sammler/` mit C2PA, `Geraete.tsv` und `Prompts/Sammler-ScannerDish.md` |
| **UI · Vermessungsstation** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `SurveyScope.png`, `SamplePad.png`, `FinderBody.png`, `FinderHand.png` für Radargehäuse, Probentisch, Kompassgehäuse und drehbare Nadel gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Vermessung/`. | ja | `Docs/Art/Quellen/UI/Vermessung/` mit C2PA, `Geraete.tsv` und `Prompts/Vermessung-SurveyScope.md` |
| **UI · Drohnenhangar** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `SalvageDrone.png`, `SalvageWorker.png`, `RockIsland.png`, `CargoCapsule.png` für die Draufsicht, die arbeitende Drohne, den schwebenden Block und die Frachtkapsel gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Hangar/`. | ja | `Docs/Art/Quellen/UI/Hangar/` mit C2PA, `Geraete.tsv` und `Prompts/Hangar-SalvageDrone.md` |
| **UI · Fahrzeugwerkstatt** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `ServiceLift.png`, `StopSwitch.png` für die Hebebühne und den Stoppknopf gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Werkstatt/`. | ja | `Docs/Art/Quellen/UI/Werkstatt/` mit C2PA, `Geraete.tsv` und `Prompts/Werkstatt-ServiceLift.md` |
| **UI · Feld-Teleporter** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `TransitArch.png`, `ArrivalPortal.png` für das Abreisetor und die Zielringe gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Teleporter/`. | ja | `Docs/Art/Quellen/UI/Teleporter/` mit C2PA, `Geraete.tsv` und `Prompts/Teleporter-TransitArch.md` |
| **UI · Bauplan** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `PlanBed.png`, `QuickSocket.png` für die Modellbühne im Bauplan und die Steckplätze der Kurzwahl gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Bauplan/`. | ja | `Docs/Art/Quellen/UI/Bauplan/` mit C2PA, `Geraete.tsv` und `Prompts/Bauplan-PlanBed.md` |
| **UI · Inventar** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `SampleBay.png`, `SuitRig.png`, `FreightBay.png` für Probenhalter, Anzughalter und Laderaum gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Inventar/`. | ja | `Docs/Art/Quellen/UI/Inventar/` mit C2PA, `Geraete.tsv` und `Prompts/Inventar-SampleBay.md` |
| **UI · Bank** (02.01.2027) | OpenAI Imagegen (`gpt-image`) hat `UpgradeBay.png`, `CreditPort.png` für den Drehtisch mit Greifer und Schweißarm sowie die Fassung der Credits-Anzeige gemalt. Der Editor schreibt die Ebenen nach `Assets/_Game/Art/UI/Bank/`. | ja | `Docs/Art/Quellen/UI/Bank/` mit C2PA, `Geraete.tsv` und `Prompts/Bank-UpgradeBay.md` |
| **Prozedurale Texturen** (`Art/TerrainTextures`, `Art/WearTextures`, `Art/WaterTextures`, `Art/StationTextures`: Bodenkörnung, Verschleiß, Wasser, Flächen der Raumstation; seit 24.12.2026 auch die Erzmuster im Geländeshader, #520; seit 30.12.2026 die Oberflächen der Menüs und Gerätefenster in `UI/CasingArt`: Lack, Abnutzung, Abplatzer, Gummi, Glas, Schrauben, #600) | Zur Laufzeit aus Rauschfunktionen, Abstandsfeldern und Rastern berechnet; der Code ist mit Claude geschrieben. Diese Flächen entstehen weiter im Code. Die separat aufgeführten UI-Bilder stammen aus einem Bildmodell. | ja (als Code) | Git-Historie, ENTSCHEIDUNGEN #308, #502 |
| **Trailer** (`Builds/Trailer/Planet_Harvest_Trailer.mp4`, 25.12.2026, und Trailer 2 in `Builds/Trailer2/out`, 26.12.2026; beide nicht im Repository) | Bilder im laufenden Spiel aufgenommen, Kamera und Szenen per Skript gestellt (`Editor/Trailer*.cs`, mit Claude geschrieben); Koop-Szenen mit gestellten Figuren. Trailer 2: Ansichten von außen zeigen ein höher aufgelöstes Ersatzmodell des Planeten, das ein Skript aus den gebackenen Weltdaten rechnet (`Tools/Blender/trailer`, prozedural, kein Bild- oder 3D-Modell). Schnitt, Titel und Musik mit Skripten von Claude erzeugt (`Tools/Trailer`). Musik rein rechnerisch synthetisiert, kein KI-Audiomodell, keine fremden Aufnahmen; Geräusche aus `Art/Audio`. | nein (Shop- und Werbematerial) | `Builds/Trailer/Schnitt`, `Tools/Trailer`, ENTSCHEIDUNGEN #541 |

### 3.2 Werkzeuge der Entwicklung (Effizienz, nicht im Fokus der Offenlegung)

| Werkzeug | Einsatz | Umfang |
| --- | --- | --- |
| Claude Code (Anthropic; Modelle Claude Opus 5.5, Claude Opus 5.6, Claude Fable 5.2) | Programmierung, Blender-Skripte, Texte, Tests, Dokumentation, Prüfungen | 149 von 168 Commits tragen einen Claude-Co-Autor (Stand 19.12.2026) |
| Codex CLI (OpenAI) | Programmierung nach `AGENTS.md` und `Docs/IMPLEMENTATION_PLAN.md`, vor allem in der Anfangsphase | in der Git-Historie nicht als Co-Autor ausgewiesen |
| ChatGPT-Bildmodell (OpenAI, gpt-image) | Konzeptbilder und Stilblätter für die Entwicklung. Ausgelieferte UI-Bilder sind in 3.1 erfasst. | Originale in `Docs/Art`, neue UI-Quellen in `Docs/Art/Quellen/UI` |
| Unity MCP (`com.coplaydev.unity-mcp`) | Steuerung des Editors durch den Assistenten (Kompilieren, Tests, Szenen) | Editor-Werkzeug |
| Unity AI Assistant (`com.unity.ai.assistant`) | Editor-Paket aus der Vorlage; die Generatoren melden „NoSubscription“ (kein Abo), eine Nutzung für Inhalte ist nicht bekannt | Editor-Paket |

### 3.3 KI zur Laufzeit

Keine. Im Spielcode gibt es keinen Verweis auf `Unity.InferenceEngine`/`Unity.Sentis` oder auf einen KI-Dienst. Das Paket
`com.unity.ai.inference` ist aus der Projektvorlage installiert, wird aber nicht genutzt. `com.unity.ai.navigation` ist die
Wegfindung (NavMesh) und keine generative KI.

### 3.4 Fremdes Material ohne KI (CC0)

Seit 25.12.2026 enthalten Klänge bearbeitete Aufnahmen aus fremden Paketen. Das ist keine KI-Nutzung, steht aber hier, weil
es dieselbe Frage beantwortet: woher ausgelieferte Inhalte stammen.

- **Nur CC0** (Creative Commons Zero). `Tools/Audio/fetch_quellen.py --add` nimmt ein Paket nur an, wenn das Lizenzfeld seiner
  Seite auf OpenGameArt genau „CC0“ nennt; Pakete mit zweiter Lizenz (z. B. CC-BY + CC0) wurden abgelehnt.
- **Nachweis:** `Tools/Audio/quellen.json` hält je Paket Titel, Urheber, Seite, Datei-URL, SHA-256 und Lesedatum fest;
  `Assets/_Game/Art/Audio/Quellen_CC0.txt` (mit ausgeliefert) nennt die verwendeten Pakete und je Klang die verwendeten
  Aufnahmen. Der Test `SoundBankTests.EveryForeignRecordingComesFromACc0PackOnRecord` hält beides zusammen.
- **Nie roh:** Aufnahmen werden geschnitten, umgestimmt, gefiltert und mit Synthese geschichtet; die Pakete selbst liegen
  nicht im Repository (`Tools/Audio/quellen/` ist ausgenommen).
- **Ob eine der fremden Aufnahmen ihrerseits mit KI entstand,** ist den Seiten nicht zu entnehmen; die verwendeten Pakete
  (Kenney, rubberduck, Einzelaufnahmen) sind als Aufnahmen bzw. klassische Klangeffekte veröffentlicht.

## 4. Textvorschlag für den Steam-Fragebogen

**Pre-Generated: Ja.** Vorschlag (Englisch für den Fragebogen, Deutsch zur Abstimmung):

> Generative AI tools were used during development to help create content that ships with the game. The 3D models are
> generated by Blender scripts written with an AI coding assistant (Claude), based on concept images created with an
> image model (ChatGPT). The game also includes pre-generated interface artwork created with an OpenAI image model,
> including resource icons based on our own models. In-game text and its German and English localization were written with AI assistance. Sound
> effects are produced by synthesis code written with AI assistance, partly layered with public-domain (CC0) recordings;
> no AI audio generator was used. All content was directed, reviewed and edited by the
> developers. The game does not generate any content with AI while it is running.

> Bei der Entwicklung wurden generative KI-Werkzeuge eingesetzt, um Inhalte zu erstellen, die mit dem Spiel ausgeliefert
> werden. Die 3D-Modelle entstehen aus Blender-Skripten, die mit einem KI-Programmierassistenten (Claude) geschrieben
> wurden, nach Konzeptbildern aus einem Bildmodell (ChatGPT). Das Spiel enthält außerdem vorab mit einem Bildmodell
> von OpenAI erzeugte UI-Grafiken, darunter Materialbilder nach unseren eigenen Modellen. Spieltexte und ihre deutsche und englische Fassung wurden mit
> KI-Unterstützung geschrieben. Die Klänge entstehen aus Synthese-Code, der mit KI-Unterstützung geschrieben wurde, teils
> geschichtet mit gemeinfreien Aufnahmen (CC0); ein KI-Audiogenerator wurde nicht benutzt. Alle
> Inhalte wurden von den Entwicklern beauftragt, geprüft und überarbeitet. Das Spiel erzeugt während des Spielens keine
> Inhalte mit KI.

**Live-Generated: Nein.** Keine Schutzmaßnahmen nötig, solange Abschnitt 3.3 gilt.

Anpassen, falls sich bis zur Einreichung etwas ändert: Shopseiten-Material (Kapselbilder, Trailer, Screenshots) gehört zu
den ausgelieferten bzw. beworbenen Inhalten. Wird dafür KI genutzt, den Text ergänzen.

## 5. Weitere Pflichten und Hinweise

- **Rechte:** Wir sichern Valve zu, dass nichts Rechtsverletzendes im Spiel ist. Deshalb keine KI-Ergebnisse übernehmen, die
  erkennbar fremde Marken, Figuren, Logos oder Stile bestimmter lebender Künstler nachbilden; Vorlagen aus `Docs/Art` dienen
  nur als Stilrichtung. Das Projekt verbietet ohnehin Nachbauten bestehender Spiele und das Nachahmen echter Personen oder
  Firmen.
- **Nutzungsbedingungen der Werkzeuge:** Vor der Veröffentlichung prüfen, dass die genutzten Konten (Anthropic, OpenAI) die
  kommerzielle Nutzung der Ergebnisse erlauben, und den Kontotyp hier vermerken.
- **Urheberrecht an KI-Ergebnissen:** Rein KI-erzeugte Inhalte sind in der EU nach derzeitiger Rechtsauffassung meist nicht
  urheberrechtlich geschützt, weil die menschliche Schöpfung fehlt. Die menschliche Leitung, Auswahl und Bearbeitung
  (Abschnitt 4) deshalb weiter festhalten: Entscheidungen in `ENTSCHEIDUNGEN.md`, Aufträge in `AUFTRAG*.md`, Prüfungen in
  den Statusberichten.
- **EU-KI-Verordnung (Art. 50, Transparenz):** Betrifft vor allem Deepfakes und KI-Texte zur Information der Öffentlichkeit.
  Bei offensichtlich künstlerischen Werken wie einem Spiel genügt eine Offenlegung, die das Werk nicht stört. Die
  Steam-Angabe deckt das nach unserer Einschätzung ab; ohne Live-KI und ohne echte Personen besteht kein weiterer Bedarf.
  Bei Zweifeln rechtlich prüfen lassen.
- **Ehrlichkeit gegenüber Spielern:** Die Angabe muss zu Shopseite und Werbung passen. Die Shopseite darf keine
  KI-Bilder als Spielszenen ausgeben.

## 6. Prüfliste vor der Einreichung

- [ ] Fragebogen-Abschnitt „Generative Artificial Intelligence Content“ gegen Abschnitt 4 ausgefüllt, Text aktualisiert
- [ ] Offene Punkte aus Abschnitt 8 geklärt
- [ ] Shopseiten-Material (Kapselbilder, Trailer, Screenshots): Herkunft hier eingetragen
- [ ] Musik oder Sprachaufnahmen, falls hinzugekommen: Herkunft eingetragen
- [ ] Im Build keine KI-Laufzeit (Abschnitt 3.3); ungenutzte KI-Pakete (`com.unity.ai.inference`, `com.unity.ai.assistant`) entfernt oder bewusst behalten
- [ ] Kontotypen und Nutzungsbedingungen der KI-Werkzeuge vermerkt
- [ ] Diese Datei mit Datum der Einreichung versehen und eingefroren (Kopie zum Release-Commit)

## 7. Pflege: so wird neue KI-Nutzung erfasst

- **Code und Texte:** Commits mit KI-Hilfe tragen die Zeile `Co-Authored-By:` des Assistenten. Das ist der Nachweis;
  hier nur neue Werkzeuge oder neue Inhaltsarten nachtragen.
- **Bilder, Texturen, Audio, Modelle aus generativen Modellen:** vor dem Einchecken hier in Abschnitt 3.1 eintragen
  (Datei, Werkzeug, Datum, wofür), Original mit Metadaten (C2PA) aufbewahren und nicht herausrechnen.
- **Neue Inhaltsart, die mit dem Spiel ausgeliefert wird** (z. B. Musik, Sprachausgabe, Shopbilder): Abschnitt 4 anpassen.
- **KI zur Laufzeit:** Nur nach eigener Entscheidung in `ENTSCHEIDUNGEN.md`. Dann wird die Antwort „Live-Generated: Ja“,
  Valve verlangt eine genaue Beschreibung samt Schutzmaßnahmen. Nach einer Freigabe geht das nur über den Steam-Support.

## 8. Offene Punkte

- Herkunft der drei Texturen in `Assets/_Game/Art/Textures` (CargoPanel, DispatchStripes, RegolithGrain) klären.
- Herkunft von `Docs/Art/Referenzen/Referenz_Bergbau.png`, `Docs/Art/Alien_Tech_Vorschau.png`, dem Konzeptbild im
  Design-Dokument (`Docs/Design/…docx`, auch `E:\Planet_Miner\Planet_Harvest_Visuelle_Referenz.png`) und den
  Vergleichsbildern in `Docs/Art/Vergleich` vermerken (vermutlich Renderings aus Blender/Unity bzw. KI-Konzepte).
- Codex-Anteil: welche frühen Commits mit Codex entstanden, ist in der Historie nicht markiert; bei Bedarf nachtragen.
- Kontotypen der KI-Werkzeuge (Abschnitt 5) eintragen.
