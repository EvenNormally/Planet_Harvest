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
| UI | Abgerundete dunkle Chips mit farbigem Icon oben links, Kompass oben Mitte, Hotbar unten Mitte, Balken unten links | HUD-Umbau in `EarthHud` |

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
| Himmel | Zenit `#3D33A8`, Horizont `#DBA8F0` | Skybox |
| UI | Panel `#1C2140` (≈90 % deckend), Text `#F6F4DE`, Akzent Mint `#80E5BE`, Gelb `#FFD23F` | HUD |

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
8. **UI:** Abgerundete Flächen, eine Akzentfarbe je Information, Zahlen fett, nie mehr als drei Ecken belegt.
