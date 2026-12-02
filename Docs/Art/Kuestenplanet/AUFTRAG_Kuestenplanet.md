# Claude-Code-Auftrag für Planet Harvest – Der Küstenplanet

Arbeite im Unity-Hauptprojekt `E:\Planet_Miner\Planet_Harvester_Projekt\Planet_Miner`. Implementiere einen festen, abbaubaren Kugelplaneten für alle Spieler. Öffne zuerst die drei Konzeptbilder neben dieser Datei. Lies die Projektregeln in AGENTS.md und CLAUDE.md sowie den dort genannten Projektkontext. Die Bilder geben Farbe, Formen und Blickrichtungen vor. Leite den tatsächlichen Maßstab aus Spielergröße und Gehgeschwindigkeit ab.

## Ein Planet für alle

Erstelle einen expliziten Unity-Editor-Befehl, der die komplette Grundwelt einmal reproduzierbar backt. Liefere die versionierten Weltdaten im Player-Build mit. Ein neuer Run lädt dieselben Küsten, Erzadern, Höhlen, Ruinen und Geheimnisse. Abbau, Bauwerke, Pumpzustand und Fortschritt gehören jeweils zum Spielstand. Der Hinweis „Grabe unter der dritten Schleuse“ muss auch auf einem zweiten Rechner funktionieren.

## Geografie und Reisezeit

Gestalte ein zusammenhängendes, dauerhaft mit Wasser gefülltes Meer über ungefähr ein Drittel der Planetenoberfläche. Gliedere die Küste mit einer langen Sichelbucht, Steilklippen, flachen Stränden und zwei vorgelagerten Inseln. Steht man am unteren Kai und blickt aufs offene Wasser, verschwindet das gegenüberliegende Festland hinter dem Horizont.

Lege zusätzlich zwei große Süßwasserseen in eigenständigen Becken an. Der tiefe Bergsee liegt zwischen violettgrauen Basaltwänden. Auf der anderen Seite der Wasserscheide liegt ein breiter, flacher Sporensee mit kupferfarbenen Pilzhainen und leuchtenden Uferpflanzen. Jeder See soll entlang seiner längsten Wasserstrecke mindestens ein Zehntel des Planetenumfangs überspannen. Gib beiden eine eigene Uferlinie, erkennbare Untiefen und mehrere Stellen, an denen man hinein- und wieder hinauskommt. Integriere das bestehende Schwimmen und Pumpen. Prüfe insbesondere, dass eine Pumpe am Bergsee das richtige Becken anspricht und der Meeresspiegel stabil bleibt.

Plane einen durchgehenden, ungefähr einem Großkreis folgenden Landgürtel. Auch mit Meer und Seen muss man den Planeten auf diesem Weg vollständig zu Fuß umrunden können. Bestimme das reale normale Gehtempo in der Startausrüstung anhand des aktiven RadialPlayer und seiner Bewegungsfaktoren. Rechne für den Mindestradius mit Gehgeschwindigkeit × 480 Sekunden / (2π). Ziele auf neun Minuten und weise mindestens acht Minuten mit einer tatsächlichen Umrundung nach. Behalte das Bewegungstempo bei. Die Route soll ihre Länge aus dem Planetenumfang beziehen und in beide Richtungen ohne Schwimmen, Teleport, Fahrzeuge oder künstliche Wartezeiten begehbar sein.

## Drei Städte derselben verschwundenen Zivilisation

1. **Die Hafenstadt am Meer.** Von der Elevator-Rampe aus stehen zwei versetzte Hafentürme in einer Geländekerbe. Nach etwa einer Gehminute erreicht man sie. Die unteren Kaistufen führen ins Meer. Weiter oben liegen alte Anlegestellen und ein gekippter Schiffsrumpf im trockenen Sediment. Drei Reihen bronzener Festmachringe erzählen, wie weit das Wasser früher reichte. Erhalte am Spawn eine ebene Fläche für den Elevator, die Rampen und erste Bauvorhaben sowie leicht erreichbare Erze und einen ersten Höhleneingang.
2. **Die Schleusenstadt am Bergsee.** Drei gestaffelte Schleusenkammern sind in den Fels eingelassen. Am schmalen Seeausläufer überspannt ein gebrochener Aquädukt das Wasser. Ein alter Wartungsweg macht die Höhenunterschiede zu Fuß erfahrbar. Kupfergrüne Adern verraten unter der dritten Schleuse eine Werkstatt. Ihr Eingang besteht aus echtem abbaubarem Sediment. Wer ihn freibohrt, entdeckt auf einer Werkbank ein sorgfältig geflicktes Modellboot in einer steinernen Badewanne.
3. **Die Hochstadt über dem Sporensee.** Zisternenhöfe, kleine Wohnterrassen und eine geschlitzte Sternwartenkuppel bestimmen die Silhouette. Eine begehbare Gasse führt vom Seeufer bis zum Aussichtspunkt. Im Boden der Sternwarte liegt ein Relief der alten Küste. Durch die Sichtöffnung passen Relief und heutige Landzunge aus einer bestimmten Blickrichtung zusammen. Das ist das zweite Easter Egg.

Verbinde die Städte durch dieselben Steinprofile, abgeschrägte Toröffnungen und drei eingemeißelte Wasserstandslinien. Jede Stadt bekommt erkennbare Wohn- oder Arbeitsräume abseits ihrer Landmarke. Verknüpfe die Orte mit vorhandenen Biomen wie Kristallsteppe, Pilzwald und Leuchtsumpf. Plane Sichtachsen und ruhige Wegstücke. Beide Geheimnisse sollen sich durch genaues Hinsehen und normales Spielen entdecken lassen.

## Blender-Aufträge für Subagenten

Du darfst die Modellierung parallel an Blender-Subagenten delegieren. Nutze dafür, sofern verfügbar, drei getrennte Arbeitspakete. Gib jedem Agenten die Bildreferenzen, die Spielermaße, das gemeinsame Materialset und einen eigenen Ausgabeordner. Schau dir vorher die bestehenden BlenderExports, das Manifest und den Unity-Modellimport an. Verwende die vorhandenen Namens-, Achsen-, Maßstabs- und Exportkonventionen.

| Arbeitspaket | In Blender zu modellieren |
| --- | --- |
| Hafenstadt | Modulare Kais, Treppen, Festmachringe, zwei verwandte Hafentürme, Schiffsrumpf und kleine Lagerhäuser. Nutze 02-Hafenstadt.png als Leitbild. |
| Schleusenstadt | Drei kombinierbare Schleusenkammern, Tore, Aquäduktsegmente, Wartungszugang, Werkbank, Wanne und Modellboot. Nutze 03-Schleusenstadt.png für Proportionen und Materialgrenzen. |
| Hochstadt | Zisternen, Wohnterrassen, Treppengassen, Sternwarte und Küstenrelief. Stimme die Form des Reliefs mit der tatsächlich gebackenen Landzunge ab. |

Lass die Agenten editierbare Blender-Quellen, Unity-kompatible Exporte und je eine Modellvorschau liefern. Verwende gemeinsame Materialien für violettgrauen Stein, verwitterte Bronze und wenige farbige Akzente. Setze brauchbare Pivots an Standflächen und Modulanschlüssen. Prüfe Türhöhen, Treppen, Kollision und Silhouetten mit der echten Spielfigur. Der Hauptagent übernimmt Import, Prefabs, Platzierung auf der Kugel und Integration. Bei fehlender Agentenfunktion kannst du dieselben Modellpakete nacheinander erstellen.

## Technische Integration

Prüfe den aktiven Szenenstart, StarterEarth.asset, EarthPlanetSettings, EarthPlanetField, EarthLandscape, EarthVoxelGrid, VoxelPlanet, PlanetDecoration, RadialPlayer und ChunkDeltaCodec. Der vorhandene StarterEarth ist mit Seed 7219 und Radius 150 konfiguriert. Das bestehende Raster klassifiziert beim Aufbau den gesamten Chunkbereich und bereitet gemischte Chunks vor. Prüfe Speicherverbrauch, Zählergrenzen und Laufzeit, bevor du den Radius erhöhst.

Lade im Spiel die gebackene Basis mit stabilen Chunk- und Ortskennungen. Stromlinienförmige Fernansichten dürfen eine geringere Detailstufe haben. Stelle im Nahbereich konsistente Voxel, Meshes und Collider bereit, auch nach Teleport und Laden eines Saves. Richte Schwerkraft, Gebäude und Wasserflächen lokal an der Kugel aus. Halte Materialprogression, Fracht, Kampagnenabschluss und Rückkehr von der Station bei der neuen Größe spielbar. Verknüpfe Spielstände mit der Basisversion und behandle inkompatible Altsaves über den bestehenden Hinweispfad. Ihre Dateien bleiben erhalten.

## Abnahme

- Vergleiche zwei frische Spielstände anhand von Spawn, Küstenlinie, beiden Seen, Werkstatt und einer Erzader. Öffne die Werkstatt teilweise in Spielstand A. Prüfe nach erneutem Laden den Durchbruch in A und den verschlossenen Zugang in B.
- Vermesse Meer und Seen auf der Kugeloberfläche. Laufe die Umrundung mit dem normalen Spielercontroller über beide Hemisphären. Berichte Umfang, Radius, Normaltempo, Streckenlänge, tatsächliche Spielzeit, Meeresflächenanteil und längste Ausdehnung beider Seen. Kennzeichne berechnete und gemessene Werte.
- Prüfe Spawn, erste Fracht, Abbau, Schwimmen, Pumpen, Uferwechsel, Chunkübergänge und Stationsrückkehr. Miss Startzeit, Speicherbedarf und auffällige Nachladeruckler auf der verfügbaren Testmaschine.
- Kompiliere das Projekt. Führe die passenden EditMode- und PlayMode-Tests sowie Tools/Validate-Repository.ps1 aus. Liefere echte Ingame-Bilder aus dem Orbit, vom unteren Kai und von der dritten Schleuse. Berichte den Editor-Befehl für einen bewussten Neubau, die Testergebnisse und offen gebliebene Prüfungen.
