# Planet Harvest – Variante A in Unity umsetzen

Arbeite im bestehenden Unity-Projekt Planet Harvest. Implementiere den folgenden Look und die Live-Einstellungen im laufenden Spiel und prüfe ihn visuell. Ein Plan allein reicht nicht. Antworte auf Deutsch. Beschränke die Änderungen auf Darstellung, Shader-Einstellungen, zugehörige Dokumentation und Tests.

## Start auf dem Mac mini

Öffne Claude Code im aktualisierten Projektroot und übergib ihm diesen Auftrag.

> Lies `Docs/Art/ShaderLook/Prompt.md`, öffne die vier verlinkten PNGs und setze den vollständigen Auftrag inklusive Live-Einstellungen, Presets und visueller Abnahme um.

Nutze projektrelative Pfade. Prüfe den lokalen Unity-Editor und die aktive Grafik-API. Teste auf dem Mac mit Metal, sofern verfügbar. Erhalte das Windows-x64-Ziel und dokumentiere die tatsächlich geprüften Plattformen.

## Verbindliche Bildregel

**Nur die sichtbare Oberfläche des abbaubaren Planetenterrains bekommt stilisierte Konturen.** Die First-Person-Hand, Handschuhe, Arme und alle Werkzeuge bleiben in jeder Pose vollständig ohne gezeichneten Rand. Das gilt auch für Scanner, Bauwerkzeug, Figuren, Fahrzeuge, Gebäude, Treppen, Vegetation, lose Brocken, Wasser, Effekte und UI. Erhalte die natürliche Materialschattierung dieser Objekte. Auch ein Saum auf der Wand direkt außerhalb der Werkzeug-Silhouette wäre ein Fehler.

Öffne vor der Arbeit die vier PNGs neben dieser Datei als Bilder. Die Textregel oben hat Vorrang vor allen darin sichtbaren Objektkonturen. Die Bilder zeigen die gewünschte Lichtwirkung und sind keine Vorgabe für neue Modelle, einen geänderten Bildausschnitt oder ein entferntes HUD.

- [Grube-fein](06-Grube-fein.png) ist die Hauptreferenz für dezente Terrainkanten, Tiefe, Farbe und Volumen. Ignoriere die gezeichneten Ränder an Figur und Bohrer.
- [Space-Elevator](08-Space-Elevator.png) zeigt Metall, Gras und die Rundung des Turms.
- [Schleusenstadt](09-Schleusenstadt.png) zeigt Schlagschatten auf Fels und die räumliche Trennung der Ebenen.
- [Hafenkai](10-Hafenkai.png) zeigt die gewünschte Dichte der runden Punkte im Pollerschatten und ruhiges Wasser.

## Zielbild

1. **Tiefe beim Graben.** Zeichne feine, leicht transparente dunkelviolette Linien auf der vorderen Terrainseite echter Tiefensprünge. Grubenränder, überlappende Felsvorsprünge und Tunnelöffnungen sollen auch bei ähnlichen Gesteinsfarben gut lesbar sein. Beginne mit etwa 1–2 Bildpunkten bei 1080p und blende mit Entfernung sanft aus. Keine Linien an Dreieckskanten, Chunkgrenzen, Gesteinsfarben, Erzflecken oder Schattenübergängen. Vermeide einen Comicrahmen um jeden Fels.
2. **Runde Rasterschattierung.** Zeichne in echten Schlagschatten und dezent auf lichtabgewandten Flächen viele klar runde Punkte in einem regelmäßigen, diagonal versetzten Raster. Als Startwert etwa 20 % weniger Punktabstand als in der Grubenreferenz. Vergleiche mit dem Hafenkai und stimme im Spiel ab. Die Punktgröße nimmt mit der Schattentiefe zu und läuft im Halbschatten weich aus. Lass zwischen den Punkten Licht und erhalte die weiche Grundschattierung. Nutze Licht- und Schatteninformationen, damit dunkle Lacke in der Sonne sauber bleiben. Das Raster darf auf opaken Modellen einschließlich Werkzeugen vorkommen. Himmel, Wasseroberfläche, leuchtende Displays, Pixelgesichter, Effekte und UI bleiben frei. Vermeide Moiré und Flimmern in Bewegung durch geeignete Filterung.
3. **Volumen und Farbe.** Freundliche, mäßig gesättigte Cartoonfarben, warmes Sonnenlicht, weiches kühles Schattenlicht, indirekte Aufhellung, Kontaktschatten, abgerundete Glanzlichter und dezente atmosphärische Tiefe. Bewahre sichtbare Rundungen und Helligkeitsverläufe. Erze, Härtestufen und Statusfarben müssen gut unterscheidbar bleiben. Keine harten flächigen Farbstufen oder ausgebrannten Lichter.

## Shader im Spiel selbst einstellen

Ergänze unter **Einstellungen → Grafik → Shader** ein kompaktes, ausblendbares Panel mit freier Sicht auf die aktuelle Szene. Nutze das vorhandene UI und Eingabesystem. Ich möchte vor einer Grube stehen, Regler bewegen und das Ergebnis sofort im gleichen Kamerabild beurteilen können. Das soll im Play Mode und im gebauten Spiel ohne Neustart, erneutes Laden oder Codeänderung funktionieren. Verhindere beim Bedienen versehentliches Bohren und stelle beim Schließen die bisherige Eingabe und Cursorsteuerung wieder her.

| Gruppe | Unabhängig einstellbar |
|---|---|
| Terrainkonturen | Ein/Aus, Farbe, Deckkraft, Breite, Empfindlichkeit für Tiefensprünge, Beginn und Ende des Ausblendens in Metern |
| Punktraster | Ein/Aus, Punktabstand, maximaler Durchmesser, Winkel, Kantenweichheit, Farbe, Deckkraft, Einsatzschwelle, Stärke in Schlag- und Formschatten getrennt |
| Schatten | Schattentönung, Intensität und Weichheit des Lichtübergangs, Stärke der Kontaktverschattung |
| Licht und Volumen | Sonnenintensität, indirekte Aufhellung, Stärke von Glanzlichtern und atmosphärischem Nebel |
| Farben | Sättigung, Kontrast, Belichtung und Bloom-Intensität |

- Biete Schieberegler mit ablesbaren Zahlen und Einheiten, numerische Feineingabe, Farbauswahl und kurze deutsche Erklärungen. Begrenze z. B. den Punktdurchmesser abhängig vom Abstand, damit runde Punkte erkennbar bleiben. Skaliere Pixelmaße relativ zu 1080p. Keine Einstellung darf die Konturen auf andere Objekte ausweiten.
- Biete einen A/B-Vergleich zwischen letztem übernommenem und aktuellem Stand bei unveränderter Kamera. Ermögliche Zurücksetzen je Gruppe und für alle Gruppen, Übernehmen und Abbrechen. Abbrechen stellt alle zuvor aktiven Werte wieder her.
- Liefere **Variante A** mit dichterem Raster als unveränderliche Werkseinstellung. Eigene Presets lassen sich benennen, speichern, laden und löschen. Speichere übernommene Werte und eigene Presets lokal pro Nutzer außerhalb von Expedition, Spielstand und Git. Lade sie beim nächsten Start. Fange fehlende oder ungültige Daten mit sicheren Standardwerten ab. Die Wahl eines Spielers darf die Darstellung anderer Koop-Teilnehmer nicht verändern.
- Nutze eine gemeinsame Parameterquelle für Inspector und Spielmenü. Halte die Projektvorgaben in einer Konfiguration und die aktuell erprobten Werte in einer Laufzeitkopie. Das Experimentieren im Play Mode darf keine Änderungen an Projekt-Assets hinterlassen. Dokumentiere den Weg vom gelungenen Preset zum neuen Projektstandard.

## Vorgehen im Projekt

Prüfe zuerst Projektroot, Git-Status, lokale Projektregeln und aktuelle Versionen. Lies AGENTS.md, README.md, ARCHITECTURE.md, CONTRIBUTING.md, Docs/AI/UnityProjectContext.md und Docs/Art/ART_BIBLE.md. Erhalte lokale Änderungen und GUIDs. Nutze einen Feature-Branch. Kein Push. Unity 6000.3.28f1 und URP 17.3.0 beibehalten. Nimm vor dem Umbau reproduzierbare Vergleichsbilder auf.

Untersuche unter Assets/_Game insbesondere Art/Shaders/EarthTerrain.shader, PlanetToon.hlsl und PlanetDepth.hlsl, Resources/FieldFinish.shader, Planets/PlanetAtmosphere.cs, Voxel/VoxelPlanet.cs und Player/FieldEquipment.cs. Nutze die bestehende weiche Beleuchtung in PlanetToonLightFull und erhalte radiale Ausrichtung, SSAO, Materialglanz, Nebel, Wasser, Bau- und Roboterzonen. Prüfe für die RenderGraph-Integration Art/UnderwaterFeature.cs und Editor/UnderwaterFeatureSetup.cs. Wähle den einfachsten zuverlässigen Weg im tatsächlich aktiven Renderer.

- Erkenne sichtbares Terrain positiv über die generierten Terrain-Meshes bzw. deren Renderpass. Prüfe eine tiefengetestete Terrainmaske oder eine gleichwertige Lösung. Vermeide pauschale Kantenerkennung über das gesamte Kamerabild. Berücksichtige beim Vergleich die Sichtbarkeit von Zentrum UND Nachbarsamples. Erkenne für Gruben bevorzugt Vordergrundterrain vor weiter entferntem Terrain. Vordergrundobjekte dürfen weder Linien erhalten noch Linien auf dem Terrain hinter ihnen auslösen. Verdecktes Gelände darf nie durchscheinen. Prüfe Renderreihenfolge, transparente Flächen, MSAA und Render Scale.
- Prüfe, wie neu erzeugte, veränderte und wiederverwendete Chunks die Kennzeichnung bekommen. Kein GameObject pro Voxel, keine unnötigen Materialinstanzen, CPU-Readbacks oder laufenden GC-Allokationen im Spielbetrieb.
- Prüfe, welche Werte von `PlanetAtmosphere` und `Art/PostEffects.cs` zur Laufzeit gesetzt werden. Wende die Einstellungen an der zuständigen Stelle an, damit sie nach dem nächsten Frame, Kamerawechsel oder Werkzeugwechsel erhalten bleiben.

## Abnahme vor Abschluss

- Kompiliere in Unity. Prüfe Shaderfehler und Console. Ergänze sinnvolle Regressionstests und führe passende EditMode- und PlayMode-Tests aus. Prüfe das Repository mit `pwsh -File Tools/Validate-Repository.ps1` auf macOS bzw. `powershell -File Tools/Validate-Repository.ps1` unter Windows.
- Teste die Regler im laufenden Spiel mit sichtbarer Grube. Schalte Konturen und Raster unabhängig. Prüfe die sichtbare Wirkung jeder Gruppe, Extremwerte, A/B-Vergleich, Zurücksetzen, Abbrechen und Eingabefokus. Speichere ein eigenes Preset, starte neu, lade es wieder und vergleiche die Werte. Teste auch Löschen und fehlerhafte Einstellungsdaten mit isolierten Testdaten. Zeige das Panel und nenne den genauen Bedienweg.
- Vergleiche echte Unity-Aufnahmen bei gleicher Kamera, Beleuchtung und Auflösung vor und nach dem Umbau für Grube, Space Elevator, Schleuse und Hafen. Nutze vorhandene Presets, soweit passend. Öffne die Ergebnisse, vergleiche sie mit den Referenzen und korrigiere sichtbare Abweichungen. Bewahre alte Aufnahmen.
- **Unverzichtbarer Test mit der Spielerkamera.** Editor/VisualCompareRunner.cs blendet für seine Vergleichskamera die Renderer unter der Hauptkamera aus. Seine Bilder allein belegen keine konturfreien Werkzeuge. Nimm daher zusätzlich die normale First-Person-Ansicht mit sichtbarem Handbohrer und mindestens einem anderen Werkzeug auf. Schwenke sie vor Himmel, naher Felswand und über die Grubenkante. Vergleiche bei gleicher Pose nur Konturen an/aus, Raster unverändert. Die Grubenkante muss sichtbar reagieren, die Werkzeug-Silhouette einschließlich ihres Außenrands muss sauber bleiben. Prüfe auch Gebäude und Figuren vor Fels.
- Grabe im Spiel einen Tunnel über eine Chunkgrenze. Prüfe frisch geschnittene Kanten, Bewegung, wechselnde Entfernung, zwei Auflösungen und die Wasserlinie. Vergleiche die Framezeit in derselben Grubenszene mit und ohne Effekte und nenne die Messbedingungen.
- Berichte geänderte Dateien, Einstellorte, Bildpfade, tatsächliche Testergebnisse, Messwerte und offene Punkte. Falls Unity oder ein visueller Test nicht verfügbar ist, benenne die konkrete Lücke. Unterscheide Konzeptbilder von echten Spielaufnahmen.
