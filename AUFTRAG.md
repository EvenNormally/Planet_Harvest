# Planet Harvest – Entwicklungsauftrag für Claude Code (Fortsetzung des vorhandenen Projekts)

Du arbeitest als leitender Unity-Entwickler, Technical Artist, Blender-3D-Artist, Gameplay-Programmierer, UI/UX-Designer und QA-Verantwortlicher an unserem Steam-Spiel **Planet Harvest**. **Setze den vorhandenen Entwicklungsstand fort. Beginne keinesfalls bei null.** Arbeite eigenständig und pragmatisch. Dein Ziel ist ein sichtbar hochwertiger, flüssig spielbarer und überzeugender Vertical Slice, der sich möglichst weit in Richtung eines fertigen Spiels entwickelt. **Ein funktionierender Prototyp allein genügt nicht: Das Spiel soll beim Start bereits wie ein echtes, gestaltetes Indie-Spiel aussehen und sich so anfühlen.**

## Verbindliche Quellen

1. Unity-Projekt (aktueller, bestehender Code):
   `E:\Planet_Miner\Planet_Harvester_Projekt\Planet_Miner`
2. Originales Spieldesign und Entwicklungsplan, **vollständig** inklusive Tabellen und eingebetteten Bildern lesen:
   `E:\Planet_Miner\Planet_Harvest_Spieldesign_und_Entwicklungsplan.docx`
3. Visuelle Referenz aus unserem Screenshot, sobald die Datei dort vorhanden ist:
   `E:\Planet_Miner\Planet_Harvest_Visuelle_Referenz.png`
4. Bestehende Dokumentation im Repository, insbesondere:
   `Docs/STAND_2026-11-28.md`, `Docs/DECISIONS.md`, `Docs/Art/Modelluebersicht.png`, `Docs/Reports/`, README, CLAUDE.md und sonstige Projektanweisungen.

**Wichtig zu Quelle 3:** Falls das Referenzbild an diesem Pfad fehlt, prüfe andere eindeutig benannte Referenzbilder im Projekt. Erfinde nicht, es gesehen zu haben. Teile mir mit, welches Bild fehlt, arbeite aber an Aufgaben weiter, die keine visuelle Referenz erfordern. Verwende für die abschließende Look-Abnahme unbedingt das echte Bild, sobald vorhanden.

Falls du DOCX nicht direkt lesen kannst, extrahiere den Text und die Tabellen mit `python-docx` oder aus dem DOCX-ZIP/XML. Extrahiere bei Bedarf auch eingebettete Bilder. Übernimm die Spielidee und ihre konkreten Regeln als Quelle der Wahrheit, soweit sie nicht durch meine neueren Entscheidungen übersteuert werden.

## Was bereits implementiert wurde – zuerst **prüfen**, nicht erneut erstellen

Claude Code berichtete bereits über neun Entwicklungsphasen. Der jüngste Branch ist `feature/einstellungen-und-finale`; er enthält laut Bericht die vorherigen Feature-Branches. Genannt wurden folgende vorhandenen Systeme:

- Voxel-/SDF-Terrain mit formbasiertem Abbau, drei Bohrformen, Rucksack, Container, Elevator, Credits, Werkbank, Speichern/Laden, TCP-Koop.
- Materialdaten (Erde, Stein, Eisen, Kupfer, Quarz und später Kristall), datengetriebene Elevator-Aufträge, Planetenfortschritt.
- Werkzeug-Upgrades für Abbauradius, Tempo und Rucksackgröße; Host-Prüfung der Käufe; Persistenz.
- Performance-/Stresstests; bekannte Engstelle: etwa **3,7 ms** für das Neuberechnen eines Terrain-Chunks unter der damaligen Testkonfiguration.
- Alien-Traktorstrahl-Masten als sichtbarer Materialtransport; Bohrroboter; Wassersee, Pumpe, Biomasse.
- 15 in Blender erzeugte Low-Poly-Modelle inklusive Container, Crew, Roboter und Lift; zustandsgebundene Animationen.
- Felszone, Kristallhöhle, Akt 2 und 3, Kristallmaterial, Konfetti-Pilz.
- DE/EN, Einstellungen (F10), Restscanner (Z), Finale mit Statistik.
- Letztgemeldeter Teststatus: Repo-Prüfung grün, EditMode **76/76**, PlayMode **17/17**, Koop gegen einen neu gebauten Windows-Player. **Dies sind bisherige Berichte, keine neue Verifikation.**

Neuere Gestaltungsentscheidung: **Keine Förderbänder.** Stattdessen Alien-Technik wie sichtbar schwebende Materialklumpen über Traktorstrahl-Masten, Saugrüssel, Transportdrohnen, Gravitationsschleudern; Teleportation nur im Spätspiel. Nutze vorhandenen Transport als Basis und erweitere nur, wenn es spielerisch sinnvoll ist.

## Arbeitsregeln und Sicherheit

1. Stelle als Erstes mit `git status`, `git branch --show-current`, der Commit-Historie und dem echten Dateibestand fest, **was wirklich existiert** und welche Änderungen offen sind. Untersuche die reale Szenenhierarchie und die Unity Console mit dem bereits eingerichteten **CoplayDev Unity MCP**, soweit der Editor erreichbar ist.
2. **Nicht auf `main` entwickeln, nichts nach `main` mergen, keinen PR eröffnen und nichts force-pushen.** Arbeite ausgehend vom vollständigen Branch `feature/einstellungen-und-finale` auf einem weiteren klar benannten Feature-Branch. Wenn ein sicherer Branchwechsel wegen offener Änderungen nicht möglich ist, schütze diese Änderungen und frage nur bei echtem Konflikt nach. Du arbeitest an einem gemeinsamen Projekt mit zwei Entwicklern.
3. **Keine bestehenden Arbeiten verlieren.** Kein `git reset --hard`, kein blindes `git clean`, kein unkontrolliertes Verwerfen oder Überschreiben von Szenen, Prefabs, Projektsettings oder Assets. Speziell die bereits gemeldeten uncommitteten Unity-Änderungen an `ProjectSettings.asset` (SENTIS) und dem TMP-Fallback **zuerst diffen, verstehen und auf relevante Effekte prüfen**; nicht automatisch wegwerfen.
4. Bestehende Systeme erweitern statt neu implementieren. Bestehende Speicherdaten, Serialisierung, Netzwerkautorität, Multiplayer-Protokolle und Komponentenreferenzen beachten. Jede bewusst notwendige Breaking Change und Save-Migration dokumentieren.
5. Bei normalen Rückfragen **selbst die begründete Empfehlung wählen** und kurz in `Docs/DECISIONS.md` festhalten. Nur bei riskanten/destruktiven Schritten, fehlenden zwingenden Voraussetzungen oder unauflösbaren Teamkonflikten stoppen und nachfragen.
6. Nutze Unity MCP für Editor-/Szenenarbeit und zur Prüfung. Nutze Blender **wirklich** für endgültige 3D-Modelle: falls installiert, über Blender-Python (`bpy`) bzw. Blender-CLI/Blender-MCP. Wenn Blender nicht erreichbar ist, diagnostiziere den Pfad und benenne die genaue fehlende Voraussetzung; kennzeichne keine Unity-Primitives als in Blender modellierte Assets.
7. Nach jeder sinnvollen Etappe: kleine nachvollziehbare Commits auf dem Arbeitsbranch, relevante Prüfungen, eine kurze Fortschrittsnotiz. **Kein automatisches Pushen**, es sei denn, diese Sitzung hat hierfür bereits ausdrückliche Autorisierung; andernfalls Commit-IDs und Push-Befehl am Ende nennen.

## Priorität A: Realität prüfen und vollständig spielbaren Loop sichern

- Bestehende Szenen, Input, Controller, Terrain, Aufträge, Maschinen, Koop, Speichern, Intro und Finale am echten Code prüfen. Den letzten **gültigen, spielbaren Stand** schützen.
- Menü → Spiel starten → Planet betreten → Material abbauen → Material sammeln/transportieren → Auftrag abgeben → Credits erhalten → Upgrade kaufen → neue Zone/Technik freischalten → nächster Auftrag. Dieser Loop muss ohne Debug-Eingriffe verständlich funktionieren.
- Klare Ziele, verständliche Steuerung, Feedback zu Fortschritt, ein benutzbarer Tutorial-/Onboarding-Ablauf, Pause/Neustart/Speichern/Laden. Fehlermeldungen statt stiller Ausfälle.
- Kritische Bugs und die Terrain-Chunk-Neuberechnung priorisieren. Profiliere echte Framezeiten mit aktivem Rendering auf dem erreichbaren Windows-System, wenn möglich; erfinde keine 60-FPS-Messung. Begrenze unnötige Mesh- und Collider-Rebuilds, vermeide GC-Spitzen und prüfe Terrain-/Koop-Konsistenz.

## Priorität B: Fertiger visueller Eindruck nach Screenshot

- Analysiere das **echte Referenzbild** sorgfältig: Bildaufbau, Kamera, FOV, Lichtstimmung, Schatten, Farben, Oberflächen, Objektdichte, UI-Positionen, Typografie, Material- und Formensprache. Schreibe eine kurze Art-Bible (Palette, Formensprache, Licht, Shader, UI-Regeln) und halte dich daran.
- Der Stil ist **charakteristisches, farbiges, lebendiges, performantes Cartoon-/Low-Poly-3D**: grünere lebendige Planetoberfläche mit Gras, organischen Formen, farbigen Gesteinsschichten, glaubwürdiger Größenstaffelung, interessantem Alien-Design und klaren Silhouetten. Keine nüchternen Standard-Würfelwelten.
- Das Gelände soll **in der Form des Werkzeugs verformbar** sein, nicht bloß kubische Blöcke verschwinden lassen. Bewahre die vorhandene Terrain-Technik und verbessere die sichtbare Qualität statt sie durch einen Blockabbau zu ersetzen.
- **Alle final verwendeten spielrelevanten 3D-Modelle in Blender erstellen oder verbessern:** Spieler/Crew, Handwerkzeuge, mindestens drei Bohrköpfe, Roboter, Lift, Werkbank, Traktorstrahl-Masten, Pumpe, Saugrüssel oder Alien-Maschine nach Bedarf, verschiedene stein-/erztypische Behälter, große transparente **Glaskugel für Flüssigkeiten**, **fassartige Behälter für Gestein**, Kristallcontainer, Baum-/Gras-/Fels-/Kristallsets, markante Landmarken, Alien-Kleinteile.
- Bestehende 15 Blender-Modelle **zuerst prüfen und wiederverwenden**. Fehlende Modelle ergänzen; schwache Modelle gezielt überarbeiten. Keine bedeutungslosen Modell-Duplikate, keine unpassenden Assetstore-Stile. Quell-Dateien `.blend` und exportierte Unity-taugliche Modelle (`.fbx` oder `.glb`, abhängig von Projektpipeline) mit plausiblen Pivots, Maßstab, UVs/Materialslots und konsistenten Namen ablegen.
- Lebendige, zustandsabhängige Animationen: Lauf-/Idle-/Arbeitsbewegungen, rotierende Bohrköpfe, Pumpbewegungen, Liftbewegung, schwebende Materialklumpen, Maschinenstatus, VFX für Abbau/Absaugen/Treffer/Belohnung. Animationen müssen mit Gameplay-Zuständen verknüpft sein; nicht nur isoliert existieren.
- Gezieltes Lighting, Farbkontraste, Fog, sanfte Schatten, passende PBR-/Toon-Materialien, ausgewählte Partikel und Audio. Achte auf Performance und auf konsistente Bildsprache.
- Erstelle eine **sauber gestaltete, vollständig spielbare UI** im Stil des Referenzbildes: Startmenü, HUD (Rucksack, Materialien, Aufträge, Credits, Planetengesundheit, Upgrades), Tooltip/Hinweise, Pause, Einstellungen, Koop-Join, Fortschrittsfeedback, Endbildschirm. Lesbar in 1080p sowie unterschiedlichen Seitenverhältnissen; UI nicht mit reinen Provisorien beenden.
- Vergleiche nach Möglichkeit Screenshots vom echten Game-View wiederholt mit der Referenz, korrigiere offensichtliche Unterschiede und dokumentiere das Ergebnis ehrlich.

## Priorität C: Mehr vollständige Spielinhalte

- Prüfe die Word-Datei, welche Spielakte/Zonen/Endgame-Systeme insgesamt vorgesehen sind. Laut bisherigem Bericht sind Akt 1–3 fertig; implementiere die tatsächlich noch fehlenden Teile (ggf. Akt 4–6) in derselben Qualitätslinie, soweit Zeit, Architektur und Ressourcen reichen.
- Lieber eine wirklich durchspielbare, optisch stimmige Zone mit sauberem Loop als fünf leere, kaputte Szenen. Baue zusätzliche Akte inkrementell und vollständig ein: einzigartige Umgebungen, Materialien, Maschinen, Aufträge, Eskalation und Abschlussbedingungen.
- Alien-Logistik sichtbar und spielerisch lesbar halten. **Keine Förderbänder.** Intelligente Alien-Transportmechaniken, deren Materialfluss der Spieler nachvollziehen kann.
- Koop-Funktionen, Gast-Käufe und Host-Autorität mit zwei Instanzen prüfen, soweit die Umgebung es zulässt. Synchronisierung, Save-Format und UI gemeinsam testen.
- Wenn es der vorhandene Projektstand erlaubt: reife Steam-relevante Grundlagen wie Spielstart, Auflösung, Eingaben, Controller-Support, Audio-Mixer, Optionen, Quit, Build und Fehlerbehandlung vervollständigen. Keine Steamworks-Abhängigkeiten oder Zugangsdaten ohne zwingenden Bedarf ergänzen.

## Verifikation und Qualitätsmaßstab

Nach jeder Etappe den Editor kompilieren lassen, Console auslesen und relevante EditMode-/PlayMode-/Koop-Tests ausführen. Bei Grafik-/Spielgefühl-Änderungen zusätzlich **sichtbar im Game View prüfen**. Bevor du einen Abschnitt „fertig“ nennst, überprüfe:

- Keine neuen Compile-Errors und keine neu eingeführten Console-Errors.
- Bedienbarer Gameplay-Loop, richtige Komponenten/Prefab-Referenzen, keine fehlenden Materialien/Modelle.
- Einsteiger kann den Loop aus dem UI verstehen und tatsächlich spielen.
- Keine offensichtlichen Kollisions-, Save-/Load- und Koop-Regressionen.
- Blender-Assets sind tatsächlich importiert, sichtbar, richtig skaliert und sinnvoll animiert.
- FPS/Framezeit und wichtige Profiling-Metriken mit echter Messmethode ermittelt oder ausdrücklich als **nicht gemessen** markiert.
- Windows-Spielbuild erzeugt und soweit möglich auf Start-/Spielbarkeit geprüft; Probleme exakt nennen.

## Arbeitsablauf

1. **Bestandsaufnahme:** DOCX, Referenzbild, Git/Branches, Docs, Unity-Version, Architektur, MCP/Editor, vorhandene Blender-Dateien und Testberichte prüfen. Kurzer Befund: bestätigt / unbestätigt / fehlt.
2. **Plan für die restliche Session:** fünf bis zehn nach Wirkung sortierte, realistische Arbeitspakete. Bewahre den bestehenden Entwicklungsstand und priorisiere spielbare Ergebnisse.
3. **Selbstständig umsetzen:** Nicht nach dem Plan aufhören. Implementiere nacheinander die wichtigsten Punkte, inklusive Blender-Modellierung, Animationsintegration, UI, VFX, Tests und Dokumentation. Stopp nur bei echten Blockern oder wichtigen Sicherheitsentscheidungen.
4. **Fortschritt regelmäßig melden:** Was ist neu, welche Szene wurde verbessert, welcher Test ist grün, was ist noch offen? Jede Annahme dokumentieren.
5. **Abschluss:** Exakte Branch-/Commit-Namen, geänderte Dateien, Modell- und Animationsliste, Bilder/Beweispfade, Testergebnisse, FPS-Messungen, Build-Pfad und die wichtigsten noch fehlenden Punkte nennen. Nichts als „fertig“ melden, was nicht wirklich implementiert oder überprüft wurde.

**Beginne jetzt mit der Bestandsaufnahme und setze die Umsetzung anschließend eigenständig fort. Ziel: ein erkennbar hochwertiges, spielbares Planet Harvest, keine weitere reine Konzeptphase.**
