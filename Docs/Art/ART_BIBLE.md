# Planet Harvest · Art-Bible (Vertical Slice)

Quelle: echtes Referenzbild `E:\Planet_Miner\Planet_Harvest_Visuelle_Referenz.png` (identisch mit dem im
Design-DOCX eingebetteten Konzeptbild) und Kapitel 10 des Designdokuments. Das Referenzbild ist ein
Konzeptbild, kein Gameplay-Beleg.

> **Stand Dezember 2026:** Maßgebliche Bildreferenzen sind `Docs/Art/Kuestenplanet/02-Hafenstadt.png` (Küste,
> Architektur, Wasser, Vegetation) und `Docs/Art/Referenzen/Referenz_Bergbau.png` (Bergbau, Maschinen, Fels). Abweichend von
> den Regeln unten: Himmel periwinkle statt Indigo, Wasser und Glas transparent (#110), Materialklassen mit Specular für
> Metall/Messing (#111), echtes 3D-Gras (#112), behauene Einzelsteine statt Kästen (#113). Vergleichsbilder:
> `Docs/Art/Vergleich/*_vergleich.jpg`.

## Bildanalyse der Referenz

| Aspekt | Beobachtung | Umsetzung im Spiel |
| --- | --- | --- |
| Kamera | First Person, Augenhöhe, weites FOV (~70–75°), Werkzeug groß rechts unten | Vorhandene Ich-Kamera; Werkzeug rechts unten im Bild |
| Komposition | Vordergrund Krater, Mittelgrund Maschinen-/Containerreihe, Hintergrund Hügel + Gasriese | Lift-Containerreihe am Landeplatz, Krater am Höhleneingang, Gasriese im Himmel |
| Licht | Sonniger Tag, weiche kurze Schatten, keine harten schwarzen Schatten | Weiche Sonnenschatten, violett getönte Schattenseite |
| Himmel | Tiefes Indigo oben, Lavendel-Rosa am Horizont, lila Wolken, großer gestreifter Planet, Mond | `EarthSky.shader` |
| Gelände | Saftiges Grün in großen weichen Facetten, Krater in Terrakotta-Ringen | Glatte Dichte-Normalen, Ringe nach Radius im Terrain-Shader |
| Formensprache | Große, weiche, leicht kantige Formen; überzeichnete, spielzeughafte Maschinen | Blender-Modelle mit wenigen, dicken Teilen und Fasen |
| UI | „Feldgerät“ (#328): dunkle Gusseisen-Platten mit abgeschrägten Ecken und Tuschekontur wie die Anzeigen an den Maschinen; Auftrag oben links, Kompass oben Mitte, Statuschips oben rechts, Hotbar mit Rucksackbalken unten Mitte, Tastenliste unten rechts | `UI/UiKit`, `UI/EarthHud`, `UI/HudParts` |

## Palette (sRGB)

| Rolle | Farbe | Verwendung |
| --- | --- | --- |
| Gras hell / dunkel | `#7DC445` / `#54A133` | Oberfläche, Flecken über Rauschmuster |
| Erde (Terrakotta) | `#B36133` / `#D98745` | Freigelegte Erde, Kraterringe |
| Gestein (Mauve-Braun) | `#8F7385` / `#B0919E` | Steinschichten, Sandstein-Saum |
| Kupfer | `#33DBE0` Türkis | Erzader, HUD-Chip „Cu“ |
| Eisen | `#FF9E24` Orange-Gold | Erzader, HUD-Chip „Fe“ |
| Quarz / Kristall | `#F76BDB` Magenta | Adern, Kristalle, HUD-Chip „Xc“ |
| Maschinen | Beige `#E8D2A6`, Petrol `#1F9C9C`, Gelb `#FFC93D`, Graphit `#2B2F45` | Gehäuse, Akzente, Warnstreifen |
| Industrietechnik „abgenutztes Metall“ (#275–#277, ersetzt „Stahlflut“) | Stahl `#757A80`, Gusseisen `#38383B`, Lackrest Petrol `#426B6B`, Warnlack Ocker `#B28C45`, Rost `#804021`; Betriebsleuchten behalten ihre Farbe | Überwiegend blankes und dunkles Metall; Lack nur als verblichene, an Kanten abgeplatzte Reste (Warnflächen, Gehäuse). Rost nur als Akzent in Poren, Ecken und kurzen Läufern. Raue und polierte Flächen wechseln. Gilt für Werkzeuge, Gebäude, Space Elevator, Maschinen, Roboter, Fahrzeuge und Logistik; umgesetzt im Shader (`FieldFinishWorn`), die Modellpaletten bleiben. Tuschelinien `#1A1221` an der Technik. |
| Himmel | Zenit `#3D33A8`, Horizont `#DBA8F0` | Skybox |
| UI | Platte `#1C202D` (92 % deckend), Fenster `#141620` (96 %), Wanne `#111418`, Text `#F4F0E2`, Nebentext `#C4CCDE`, Leuchtleiste Cyan `#46E2F4`, Hauptaktion und Warnung Ocker `#F0BA42`, Fortschritt Orange `#FF982C`, in Ordnung Mint `#78E8B0`, Störung Rot `#FF7A68`, Tuschelinie `#1A1221` | `UI/UiKit` |

## Regeln

1. **Schatten nie grau:** Schattenseiten werden violett getönt (`PlanetToon.hlsl`), Höhlen bleiben farbig.
2. **Farbraum:** Das Projekt rendert linear. Alle im Code/Shader notierten Farben und Blender-Vertexfarben sind
   sRGB und werden im Shader mit `SRGBToLinear` umgerechnet.
3. **Emission sparsam:** Nur Kristalle, Erzfacetten, Statusleuchten und Displays leuchten.
4. **Keine Texturflut:** Flache Vertexfarben plus prozedurale Muster im Planetenraum; keine Fototexturen.
5. **Lesbarkeit vor Detail:** Erze, Bohrkanten, Füllstände und Maschinenstatus müssen auf 15 m erkennbar sein.
6. **Keine Förderbänder:** Logistik ist Alien-Technik (Traktorstrahl, schwebende Klumpen, Saugrüssel, Drohnen).
   Das Referenzbild zeigt Bänder; diese werden bewusst nicht übernommen.
7. **Shader:** Gelände `Planet Harvest/Earth Terrain`, alle Modelle `Planet Harvest/Field Finish`; beide nutzen
   denselben Lichtkern und werfen/empfangen Schatten.
8. **UI:** Platten mit abgeschrägten Ecken statt Pillen, keine weißen Ränder oder Schlagschatten. Cyan heißt aktiv, Ocker Hauptaktion oder Warnung, Orange Fortschritt. Zahlen fett; was sich als Ring, Balken oder Symbol zeigen lässt, steht nicht als Textzeile. Das HUD bedeckt in Ruhe höchstens 9 % des Bildes und belegt drei Ecken plus die Mitte unten. Bewegung ohne Überschwingen.

## Alien-Tech (ab 02.12.2026)

Gilt für die Alien-Werkzeuge 6–11, die Alien-Fahrzeuge und den Grav-Lift (ENTSCHEIDUNGEN.md #118). Quelle:
`Tools/Blender/alien/models_alien_tech.py`, Vorschau `Docs/Art/Alien_Tech_Vorschau.png`.

- **Formensprache:** organisch-kristallin. Schalen statt Gehäuse, schwebende Segmente ohne sichtbare Achse, Ringe und
  Linsen statt Bohrkopf und Schaufel. Knochenfarbene Streben verbinden, nichts ist verschraubt.
- **Oberfläche:** perlmuttartige Schalen (`pearl`, `pearl_teal`, `pearl_rose`, `shell_violet`, `shell_deep`) mit der
  Shader-Klasse 11 „Alien-Schale“ in `FieldFinish`: Dünnschicht-Schimmer, der mit dem Blickwinkel wandert. Dunkle
  Griffe und Kammern (`dark`, `shell_night`) als Gelenkklasse.
- **Leuchten:** biolumineszente Adern und Kerne als `PH_glow_*`-Slots (Bloom). Jedes Gerät hat genau eine Akzentfarbe:
  Resonanzgabel türkis, Plasma-Peitsche magenta, Gravitationsgreifer violett, Phasen-Zerleger mint, Nanit-Schwarm
  gelbgrün, Singularitäts-Werfer weiß auf schwarz, Schwebe-Sammler cyan, Kristall-Krabbler pink, Leviathan orange.
- **Bewegung:** Teile namens `Ring` (Werkzeuge) bzw. `Ring`, `Ring2`, `Ring3` (Leviathan) drehen sich beim Einsatz um
  die Arbeitsachse +Z; die acht Beine des Kristall-Krabblers heißen `Bein0`–`Bein7` (mit `Knie`, `Fuss`), seine
  zwei ungleichen Scheren `Schere_L` (Brecher) und `Schere_R` (Schneider) mit beweglichem `Scherenfinger` (#323).
- **Maße:** Handwerkzeuge etwa 0,5 m, Ursprung am Griff. Schwebe-Sammler 4,4 × 0,9 × 3,6 m, Kristall-Krabbler etwa
  9 × 4,5 × 10 m, Leviathan etwa 26 × 18 × 60 m. Fahrzeuge haben einen Marker `Sitzpunkt`.
- **Abgrenzung:** die klassischen Werkzeuge (Petrol, Beige, Warnstreifen) bleiben menschlich-industriell; Alien-Tech
  verwendet keine Warnstreifen und keine Metallfarben.
