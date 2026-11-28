# Entscheidungen

Getroffene Annahmen während der autonomen Umsetzung. Jede Zeile ist eine Empfehlung, die ohne Rückfrage
umgesetzt wurde; Änderungen bitte hier vermerken.

| Datum | Bereich | Entscheidung | Begründung |
| --- | --- | --- | --- |
| 2026-11-28 | Aufträge | Orbitlieferungen werden den Aufträgen der Reihe nach zugeordnet; Überschuss bleibt für Folgeaufträge stehen. | Lieferungen zwischen Stufen gehen nie verloren, keine Doppelzählung, Save braucht nur Summen. |
| 2026-11-28 | Aufträge | Abschlussboni 10/15/20/30 Credits für Akt 1 (von Ben bestätigt, Platzhalter). | Erstes Upgrade direkt nach dem Landevertrag erreichbar. |
| 2026-11-28 | Save | Version-1-Stände: bereits erfüllte Aufträge gelten als vergütet. | Laden darf keine Credits erzeugen. |
| 2026-11-28 | Upgrades | Drei Achsen mit je drei Kaufstufen, Preise 20–120 Credits (von Ben bestätigt, Platzhalter). | Kapitel 8: erstes Upgrade nach 10–15 Minuten. |
| 2026-11-28 | Upgrades | Credits gemeinsam, Upgradestufen pro Spieler. | Designdokument Kapitel 8: „Ausrüstung kann pro Spieler bleiben“. |
| 2026-11-28 | Transport | Eine Mastkette pro Expedition: Sammeltrichter, bis zu 12 Masten, Einspeisung in den passenden Lift-Container. | Hält den Vertical Slice klein; mehrere Ketten später über eine Liste derselben Logik. |
| 2026-11-28 | Transport | Klumpen = genau 1 m³; je Abschnitt 4 Plätze, ein Schritt je 0,5 s. | Diskrete Plätze sind trivial zu synchronisieren und zu speichern. |
| 2026-11-28 | Transport | Masten sind antigrav und bleiben stehen, wenn darunter gegraben wird. | Keine Erhaltungsrisiken durch umkippende Klumpen. |
| 2026-11-28 | Transport | Freischaltung nach dem Landevertrag, Trichter 30 und Mast 40 Credits; Abbau erstattet den Preis und geht nur bei leerem letzten Abschnitt. | Kein Materialverlust beim Rückbau. |
| 2026-11-28 | Transport | Bauen mit B (Gamepad Steuerkreuz hoch), Abbauen mit N (Steuerkreuz runter), Trichter befüllen mit E. | Freie Tasten, analog zur Ladeinteraktion am Lift. |
| 2026-11-28 | Save | Version 3 enthält die Mastkette; ältere Stände laden ohne Kette. | Rückwärtskompatibel. |
| 2026-11-28 | Bohrroboter | Ein Roboter pro Expedition, 80 Credits, Freischaltung nach dem Landevertrag, Platzieren/Abbauen mit J (Steuerkreuz links). | Erste Maschine im Vertical Slice; Abbau erstattet nur bei leerem Trichter. |
| 2026-11-28 | Bohrroboter | Arbeitsbereich 8 × 8 Zellen, 2 über bis 4 unter der Oberfläche, Abbau in Tranchen von oben mit Profil Scheibe, ein Schlag je 0,8 s. | Sichtbarer, planbarer Fortschritt; langsamer als ein aufgerüsteter Spieler. |
| 2026-11-28 | Bohrroboter | Schutzzone: kein Arbeitsbereich näher als 11 m an Lift oder Werkbank, zusätzlich schützt jeder Schnitt die Fundamente. | Doppelte Sicherung gegen Zerstörung der Basis. |
| 2026-11-28 | Bohrroboter | E am Roboter übergibt zuerst den Trichterinhalt, sonst Start/Stopp; steht ein Sammeltrichter in 7 m Nähe, entlädt der Roboter automatisch dorthin. | Keine zusätzliche Taste; Roboter und Traktorstrahl ergänzen sich. |
| 2026-11-28 | Bohrroboter | Energie entfällt im Slice. | Kurzkonzept sah Batterie vor; zurückgestellt, um Umfang zu halten. |
| 2026-11-28 | Wasser | Neue MaterialIds Wasser = 7 und Biomasse = 8 (angehängt). Spielstand Version 4 verlängert alle Materialarrays. | Bestehende IDs bleiben stabil. |
| 2026-11-28 | Wasser | Der Bergsee ist ein Reservoir mit 60 m³ ohne Fluidsimulation; die Oberfläche sinkt sichtbar mit dem Restvolumen. | Kapitel 6 verlangt leerbare Reservoire, keine Simulation. |
| 2026-11-28 | Wasser | Feste Pumpstation am Seeufer, Kauf mit E für 60 Credits nach dem Landevertrag, 1 m³ je 1,5 s in einen 10-m³-Glastank; Übergabe per E oder automatisch an einen nahen Sammeltrichter. | Kein weiteres Platzierungssystem nötig. |
| 2026-11-28 | Wasser | Lift-Container: Glaskugel (10 m³, 3 Credits/m³) für Wasser, organischer Glastank (6 m³, 4 Credits/m³) für Biomasse. | Containertypen laut Kapitel 5. |
| 2026-11-28 | Biomasse | Jede Kiefer gibt beim Ernten mit dem Bohrer einmalig 1 m³ Biomasse; Bäume ohne Boden verschwinden ohne Ertrag. | Endliche, nachvollziehbare Menge; keine Materialerzeugung. |
| 2026-11-28 | Fortschritt | Wasser und Biomasse zählen nicht zur Orbitquote des festen Planeten. | Quote ist laut Richtung relativ zum festen Planetenkörper definiert. |
| 2026-11-28 | Art | Modelle entstehen per Python-Skript in Blender 5.1.2 (bereits installiert, keine Neuinstallation) aus Grundkörpern mit flachen Vertexfarben; `.blend` wird nicht versioniert, nur Skript und FBX. | Reproduzierbar, klein, passt zum facettierten Stil und zum vorhandenen FieldFinish-Shader. |
| 2026-11-28 | Art | FBX bleibt nach bestehender `.gitattributes`-Regel in Git LFS (15 Dateien, zusammen etwa 0,3 MB); Vorschaubild als normales PNG unter `Docs/Art/`. | Bestehende Teamregel aus CONTRIBUTING; geringe LFS-Last. |
| 2026-11-28 | Art | Material-Import der FBX ist aus; zur Laufzeit erhalten alle Modellteile das gemeinsame FieldFinish-Material. Jedes System behält seine Grundkörper als Rückfall. | Einheitlicher Look, keine eingebetteten Materialien, Spiel bleibt ohne Modelle lauffähig. |
| 2026-11-28 | Art | Animationen prozedural im Code: Containerfüllung aus Lagerdaten, federnder Lift beim Start, Bohrerdrehung, pulsierender Strahl mit drehenden Ringen, Roboter-Laufzyklus, pulsierende Werkbankleuchte, Pumpenhub mit Spritzwasser, Staub beim Roboterabbau. | Keine Animator-Controller nötig, alles an echte Zustände gekoppelt. |
| 2026-11-28 | Welt | Generatorversion 3: Kristallhöhle (Radius 4,6 m, 15 m tief, offener Schacht) gegenüber dem Landeplatz und Felszone ab 13 m Tiefe mit doppelter Eisenaderdichte. Ältere Spielstände passen nicht mehr zur Welt und werden mit Meldung abgelehnt. | Regel: Generatoränderungen dürfen alte Stände nicht still verändern. |
| 2026-11-28 | Material | Kristall = MaterialId 9 (40 Credits/m³, leuchtendes Glasprisma, 4 m³), teilt die Quarz-Darstellungsschicht im Terrain; Spielstand Version 5. | Kapitel 5; kein neues Terrainmaterial-Asset nötig. |
| 2026-11-28 | Kampagne | Akt 2: Lastenlift (60 Stein, 8 Eisen), Sortierhalle (40 Erde, 6 Kupfer, 30 Stein). Akt 3: Kühlkreislauf (20 Wasser, 6 Eisen), Biolabor (20 Wasser, 10 Biomasse, 4 Kupfer), Kristallresonator (6 Kristall, 4 Quarz). Boni 40–100 Credits. | Kapitel 6; ein Test prüft, dass die endliche Welt alle Mengen hergibt. |
| 2026-11-28 | Easter Egg | Konfetti-Pilz am Boden der Kristallhöhle: Bohrer drauf, Konfetti, Zähler; kein Spielvorteil und nicht gespeichert. | Humor laut Kapitel 9, ohne Wirtschaft zu beeinflussen. |
| 2026-11-28 | Einstellungen | F10 öffnet Lautstärke, Grafikstufe, UI-Skalierung (75–150 %), Sprache und Neubelegung von „Interagieren“; gespeichert als `settings.json` neben den Spielständen. | Kleinster sinnvoller Umfang; weitere Aktionen lassen sich mit derselben Rebinding-Logik ergänzen. |
| 2026-11-28 | Lokalisierung | DE/EN für Einstellungen, Restscanner, Endsequenz und Tastenhinweis; übrige HUD-Texte bleiben vorerst Deutsch. | Infrastruktur steht; restliche Texte schrittweise migrieren. |
| 2026-11-28 | Restscanner | Taste Z nach Erfüllung aller Aufträge: nächstgelegene feste Restzelle im Umkreis von 48 m mit Markierung für 6 s. | Kapitel 6: Spiel darf nicht an einem unsichtbaren Krümel scheitern. |
| 2026-11-28 | Endsequenz | Ende, sobald alle Aufträge erfüllt sind und 99,5 % des festen Planeten im Orbit sind; Statistik und Abspann, danach freier Abbau. Spielzeit zählt nur die laufende Sitzung. | Die letzten Promille sind ohne Großmaschinen kaum erreichbar. |
| 2026-11-28 | QA | Profiling als PlayMode-Test, Bericht nur mit Umgebungsvariable nach `Docs/Reports/`. | Normale Testläufe verändern das Repository nicht. |
| 2026-11-28 | Art | Projekt rendert linear; alle Vertex- und Shaderfarben sind sRGB notiert und werden im Shader mit `SRGBToLinear` umgerechnet. Vorher wirkte alles pastellig. | Farben entsprechen jetzt Palette und Referenzbild. |
| 2026-11-28 | Art | Gemeinsamer Lichtkern `PlanetToon.hlsl` für Terrain und Modelle: weiche Toon-Stufe, violette Schattenseite, empfangene Sonnenschatten, Nebel. Licht/Ambient/Dunst setzt `PlanetAtmosphere` zur Laufzeit. | Szene bleibt unverändert; ein Ort für die Lichtstimmung. |
| 2026-11-28 | Terrain | Glatte Dichte-Normalen (78 % weich, 22 % Facette) statt reiner Flächennormalen; Geometrie und Abbauform unverändert. | Kein Treppenmuster mehr, Low-Poly-Charakter bleibt. |
| 2026-11-28 | Terrain | Meshing nutzt wiederverwendete Puffer, einen Eck-Cache und Solidität direkt aus dem Dichtearray. Editor-Messung 151 Chunks: 2,14 → 1,51 ms je Chunk. | Bekannte Engstelle aus QA 001 entschärft, ohne Save-/Netzformat zu ändern. |
| 2026-11-28 | Art | Kein `DepthOnly`-Pass im Terrain-Shader. | Mit URP-Depth-Priming verwarf `ZTest Equal` sonst das gesamte Terrain. |
| 2026-11-28 | Art | Neuer Handbohrer und sieben Natur-Props per `build_models.py`; `.blend` weiterhin nicht versioniert (Skript ist Quelle). Gelten als Zwischenstand, bis die finalen Modelle aus `E:\Planet_Miner\BlenderExports` übernommen sind. | Parallel entstehen finale Modelle; keine doppelte Arbeit. |
| 2026-11-28 | Welt | `PlanetDecoration`: rund 530 Props deterministisch verteilt, ohne Collider, an Bodenzellen gebunden; Basis und See bleiben frei. | Rein optisch, keine Ressourcen, Koop sieht dieselbe Welt. |
| 2026-11-28 | UI | HUD nach Referenz: Erz-Chips oben links, Kompass oben Mitte (Nord = Planetenachse), Auftrag oben rechts, Balken unten links, Hotbar mit gelber Auswahl. Keine Lebens-/Energieanzeige, da diese Systeme nicht existieren. | Referenz zeigt Leben/Energie; nichts Unimplementiertes vortäuschen. |
| 2026-11-28 | UI | Esc/Start öffnet ein Pausemenü (Weiter, Speichern, Laden, Einstellungen, Titel, Beenden). Solo friert `Time.timeScale` ein, verbundene Crew läuft weiter. `FieldMenu` um `Pause` und `Title` erweitert (angehängt). | Designdokument Kapitel 11. |
| 2026-11-28 | UI | Startbildschirm über der lebenden Welt. Neue Boot-Szene `PlanetHarvest_Boot` (Build-Index 0) setzt `GameBoot.ShowTitle` und lädt die Planetenszene; direktes Öffnen der Planetenszene (Editor, Tests) startet ohne Titel. | Bestehende Tests und Arbeitsabläufe bleiben unverändert. |
| 2026-11-28 | Onboarding | Hinweis „Nächster Schritt“ wird aus dem Spielstand abgeleitet (abbauen → verladen → Orbit → Landevertrag → Upgrade → Traktorstrahl) und verschwindet danach. | Funktioniert auch nach Laden/Beitritt, kein separater Tutorialmodus. |
