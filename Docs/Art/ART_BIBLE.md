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
| Gelände | Saftiges Grün in großen weichen Facetten, Krater in Terrakotta-Ringen | Glatte Dichte-Normalen, Ringe nach Radius im Terrain-Shader. Gilt am Boden; aus dem All siehe „Planet aus dem All“ |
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
| Raumstation (Stand 31.12.2026) | Weiß `#F5F6F4`, Skelett `#3A3F46`, Kantenband Rostorange `#A8482A`, Petrol `#3F7774`, Warnstreifen `#D9A62E` | Zielwert rund 60 % Weiß auf dunklem Skelett (#620); Regeln unter „Raumstation“ |
| Himmel | Zenit `#3D33A8`, Horizont `#DBA8F0` | Skybox |
| UI | Platte `#1C202D` (92 % deckend), Fenster `#141620` (96 %), Wanne `#111418`, Text `#F4F0E2`, Nebentext `#C4CCDE`, Leuchtleiste Cyan `#46E2F4`, Hauptaktion und Warnung Ocker `#F0BA42`, Fortschritt Orange `#FF982C`, in Ordnung Mint `#78E8B0`, Störung Rot `#FF7A68`, Tuschelinie `#1A1221` | `UI/UiKit` |

## Regeln

1. **Schatten nie grau:** Schattenseiten werden violett getönt (`PlanetToon.hlsl`), Höhlen bleiben farbig.
2. **Farbraum:** Das Projekt rendert linear. Alle im Code/Shader notierten Farben und Blender-Vertexfarben sind
   sRGB und werden im Shader mit `SRGBToLinear` umgerechnet.
3. **Emission sparsam:** Nur Kristalle, Erzfacetten, Statusleuchten und Displays leuchten.
4. **Keine Texturflut:** Flache Vertexfarben plus prozedurale Muster im Planetenraum; keine Fototexturen. Die Karten des
   Planeten aus dem All sind keine: Das Spiel rechnet sie aus der eigenen Welt.
5. **Lesbarkeit vor Detail:** Erze, Bohrkanten, Füllstände und Maschinenstatus müssen auf 15 m erkennbar sein.
6. **Keine Förderbänder:** Logistik ist Alien-Technik (Traktorstrahl, schwebende Klumpen, Saugrüssel, Drohnen).
   Das Referenzbild zeigt Bänder; diese werden bewusst nicht übernommen.
7. **Shader:** Gelände `Planet Harvest/Earth Terrain`, alle Modelle `Planet Harvest/Field Finish` (Technik `… Worn`,
   Raumstation `… Station`); alle nutzen denselben Lichtkern und werfen/empfangen Schatten.
8. **UI:** Platten mit abgeschrägten Ecken statt Pillen, keine weißen Ränder oder Schlagschatten. Cyan heißt aktiv, Ocker Hauptaktion oder Warnung, Orange Fortschritt. Zahlen fett; was sich als Ring, Balken oder Symbol zeigen lässt, steht nicht als Textzeile. Das HUD bedeckt in Ruhe höchstens 9 % des Bildes und belegt drei Ecken plus die Mitte unten. Bewegung ohne Überschwingen.

## Raumstation (Stand 01.01.2027)

Menschliche Technik wie am Boden, aber gepflegt und weiß. **Ruhig (#638):** wenige große, bündige Flächen; was an der Wand kleiner als
eine Faust wäre, gibt es nicht.

- **Weiß auf dunklem Skelett:** Verkleidung und Platten weiß; Spanten, Sockel, Tür- und Fensterrahmen dunkel. Rostorange nur als
  Kantenband und Modulring, Warnstreifen nur an Schwellen und Beweglichem, Petrol für Wohnliches.
- **Große Platten:** Wände, Decken und Hülle bestehen aus wenigen großen Platten mit feiner Fuge. Stauraum ist eine glatte Front mit einer
  Griffmulde, kein Stapel aus Schubfächern; Pulte haben einen Schirm und eine ruhige Bedienfläche, keine Tastenreihen. Keine Kästen,
  Kabelbündel, Schilder, Riegel oder Schrauben als Zierde.
- **Aus einem Guss (#642):** Ein Bauteil ist eine geschlossene Haut, kein Stapel aus Kästen. Übergänge sind modelliert (Stufe, Schräge, Mulde),
  nichts steckt ineinander. Schrauben, Zierlinien und Schablonen sind Textur.
- **Türen sind das Detail (#641):** Sie dürfen reicher sein als die Wand: gestufte Fuge, Schlossscheiben, Riegel, Lichtlinie im Rahmen in der
  Farbe des Raums. Erst entriegeln, dann gleiten.
- **Abnutzung aus dem Material:** feine Kratzer und Scheuerspuren im Lack, dichter in Tritt- und Griffhöhe, dazu Abplatzer an Kanten und
  Ruß um den Drehteller. Nie als zusätzliches 3D-Teil. Kein Rost: Weiß bleibt weiß.
- **Tuschelinien** wie an der Technik am Boden, das Punktraster schwächer. Weil jede Stufe im Modell eine Linie bekommt, ist jede Stufe
  eine Entscheidung.
- **Licht je Raum:** Ankunft neutral, Werkzeugraum mit hellen Nischen, Lichtkegel über dem Drehteller, Kuppel dunkel, Quartier warm.
- **Funktion zeigen:** Arme, Backen, Ritzel, Riegel und Klappen bewegen sich nur, wenn sie etwas tun, und berühren, was sie bearbeiten.

## Planet aus dem All (Stand 31.12.2026)

Vorbild ist die Erde, gezeigt wird der Spielplanet: seine Küsten, Biome, Gruben und Wasserstände.

- **Scharf statt weich:** klare Küstenlinien und Biomgrenzen, sichtbares Relief, gedämpfte Farben wie auf einem Satellitenbild. Die großen weichen
  Facetten bleiben die Regel für den Boden.
- **Licht macht das Bild:** eine Sonne, echte Nachtseite mit den Lichtern der eigenen Basis, Sonnenglanz auf dem Meer, Wolken mit Schatten, dünne
  blaue Lufthülle, die am Übergang zur Nacht orange wird. Der Himmel ist fast schwarz mit feinen Sternen.
- **Berechnet, nicht fotografiert:** Farbe, Relief, Nachtlicht und Wolken entstehen im Spiel aus den Daten der Welt (`Art/PlanetSurfaceMaps`).
- Keine Tuschelinien, kein Punktraster.

## Alien-Tech (freie Entwürfe seit 23.12.2026)

Gilt für die sechs Alien-Werkzeuge und die drei Alien-Fahrzeuge (ENTSCHEIDUNGEN #443, #445). Alien-Technik ist **nicht mehr an die
Regeln der menschlichen Technik gebunden**: Formensprache, Materialien und Bewegung entwirft jedes Gerät für sich. Quellen und
ausführliche Beschreibung stehen im Kopf der Module `Tools/Blender/werkzeuge/t06…t11` und `Tools/Blender/fahrzeuge/f05`–`f07`.
Der Grav-Lift stammt noch aus `Tools/Blender/alien/models_alien_tech.py` und folgt der älteren Formensprache (#118).

**Was weiter gilt:**

- **Eine Akzentfarbe je Gerät.** Nur sie leuchtet (`PH_glow_*`). Bei den Werkzeugen ist sie gleich `AlienToolFx.Accent`, damit Gerät
  und Effekt zusammengehören.
- **Lesbare Funktion.** Man sieht am Gerät, was es tut, wie voll oder bereit es ist. Jede Bewegung hängt an einem echten Signal des
  Spiels (`Player/ToolRig`, `Vehicles/VehicleRig`); Bewegung ohne Anlass gibt es nur als ruhiges Atmen.
- **Keine Tuschelinien.** Konturen bekommen nur Gelände und menschliche Technik (dazu zählt die Raumstation).
- **Vorhandene Materialklassen.** Schalen in der Klasse „Alien-Schale“ (`K.ALIEN` = 10, `uv1.x` = 11, Perlmutt in `FieldFinish.hlsl`),
  dunkle Kerne und Griffe als Gelenkklasse, Licht als Kristallklasse. Keine Warnstreifen.
- **Maße.** Werkzeuge mit Ursprung am Griff, Außenmaße ±10 % des Vorgängers, Fahrzeuge ebenso; Anker wie `Sitzpunkt` bleiben.

**Werkzeuge:**

| Gerät | Entwurf | Akzent | Woran man den Zustand liest |
| --- | --- | --- | --- |
| Resonanzgabel | „Die Glocke im Kelch“: zwei gekreuzte Stimmgabeln auf einem Stab, der in einer Blüte endet; darin wartet der Klöppel | Türkis | Blüte springt auf, Klöppel schlägt an, drei Wellenringe laufen voraus; die verschobenen Gewichte gleiten zurück, bis das Gerät wieder gestimmt ist |
| Plasma-Peitsche | „Die Farnspirale“: ein Rückgrat aus 14 Wirbeln, eingerollt wie ein Farn, zwischen zwei Haspeln | Magenta | Spirale rollt aus und legt den Plasmafaden frei; der Vorrat über der Hand leert und füllt sich |
| Gravitationsgreifer | „Die gefangene Masse“: eine schwere Lichtperle in drei Kardanringen, davor ein Kelch aus fünf Blättern | Violett | Beim Laden wirbeln die Ringe, das Gegengewicht steigt über den Kamm; beim Treffer schließt sich der Kelch zur Faust |
| Phasen-Zerleger | „Der Tunnel im Modell“: zwei Portale auf zwei langen, in Scheiben geschnittenen Klingen | Mint | Der erste Klick schickt das Endportal voraus, dazwischen steht der Tunnel als Licht; der Schnitt lässt ihn verschwinden |
| Nanit-Schwarm | ein aufgeschnittener Nautilus, der einen Schwarm ausbrütet | Gelbgrün | Jede Kammer ist ein Teil der Ladung: nach dem Einsatz leer, dann wächst die Brut Kammer für Kammer nach |
| Singularitäts-Werfer | ein schwarzer Mond, der einen Stern hält, ohne Lauf und Mündung | Weiß auf Schwarz | Beim Wurf richten sich drei Ringe aus und fahren zum Lauf aus; danach hängt der Käfig schlaff, bis die nächste Kugel verdichtet ist |

**Fahrzeuge:**

| Fahrzeug | Entwurf | Akzent | Woran man den Zustand liest |
| --- | --- | --- | --- |
| Schwebe-Sammler (4,3 × 1,0 × 3,6 m) | „Gezeitensichel“: eine Sichel aus zwölf schwebenden Wirbeln um ein schmales Boot; Mund, Schlund, Herz, Sichel in einer Linie | Cyan | Mund neigt sich beim Sammeln zum Boden, zehn Speicherperlen steigen mit der Füllung aus der Sichel |
| Kristall-Krabbler (9,0 × 4,4 × 9,0 m) | „Wandelnde Geode“: eine Knospe auf acht Stelzen, darin ein klingender Kristall in drei Kardanringen; zwei Sicheln mit Stimmgabeln, keine Scheren | Pink | Was arbeitet, öffnet sich wie eine Blüte, was schläft, ist Knospe; Rippen öffnen sich mit der Pulsladung, sechs Kristalle zeigen den Laderaum |
| Leviathan (Modell 34 × 24 × 69 m, im Spiel auf 26 × 18 × 60 m eingepasst) | „Das Tier ist der Schlund“: acht Blütenblätter, drei Mahlkränze, sieben frei schwimmende Segmente, Kelch am Schwanz | Orange | Blätter öffnen sich um den Biss, jede verschluckte Schicht wandert als Licht von Reif zu Reif und verlässt den Kelch in den Orbit |

**Abgrenzung:** Menschliche Technik (klassische Werkzeuge, HoverBike, HoverHauler, Riesenbohrer, Schaufelradbagger, Transportdrohne,
Gebäude, Strahlgeräte) folgt weiter den Regeln oben.

## UI-Grafiken vom 02.01.2027

Das [Stilblatt](Referenzen/UI/Stilblatt_Grafik.png) zeigt die Strichstärke an Materialien, Gebäuden, Fahrzeugen, sechs
Zeichen und dem Sortierer. Für jedes Motiv ist die bisherige Datei die Formvorlage. Ausrichtung, Proportionen,
Material und Anbauteile müssen zum Modell in der Spielwelt passen. Licht fällt von links oben. Die dunkle Tuschekante
bleibt geschlossen, Gebrauchsspuren sitzen an Kanten. Kein Schlagschatten. Die längere Seite des Motivs füllt 86 %
des transparenten Quadrats. Zuerst das 38-Pixel-Bild auf dem Kontrollblatt prüfen.

Die Kennfarben der Rohstoffe folgen `IconKit.MaterialColor`. So lässt sich zum Beispiel Kupfer an seinen türkisen
Einschlüssen von Eisen mit silbernen Einschlüssen auf orangefarbenem Gestein unterscheiden. Die Werkzeugbilder,
Dynamit und ihre Umrisse bleiben wie bisher. Die Bildquelle und die ausgelieferte Datei sind getrennt erfasst
(siehe [KI-Nutzung](../KI_NUTZUNG.md)). Im HUD bleiben die Maße, die Farbrollen und die Oberflächen gleich.

### Tönbare Zeichen

Die 96-Pixel-Umrisse zeigen das jeweilige Motiv ohne Umgebung. Die Deckung der Form steckt in Alpha, die Form mit
Rand in Grün und das Licht in Rot. Bei den emaillierten Zeichen soll die größte Fläche den Farbton ihrer Rolle
behalten. Licht sitzt an der linken oberen Kante. Aktionen, Maus und Gesten brauchen einen gleichmäßigen Strich
und freie Zwischenräume. Hier sind Grün und Alpha gleich und Rot ist 128. Die sieben Zustandsformen auf dem
Kontrollblatt stets in derselben Farbe und bei 38 Pixeln vergleichen.

### Gemalte Funktionsgrafiken

Ein Gerät hat einen ruhenden Körper und getrennte Bedien- und Anzeigeebenen. Die Teile folgen dem
[Sortierer](Referenzen/UI/Sortierer.png) in Frontalansicht. Die obere linke Kante fängt das Licht, dunkle Fugen
trennen die Baugruppen. Orange markiert die Fassungen der Technik. Kein Schriftzug, Zahlenwert, Leuchten oder
Ladungszustand gehört ins Grundbild. Verbindungen überlagert der laufende Strich von `CasingFlow`, das Licht der
Lampen kommt aus `CasingKit`. Eine weiße Maske zeigt den Fokus in der Signalfarbe auf Glas oder Gummi.

Die Maße in `Docs/Art/Quellen/UI/Geraete.tsv` sind Layoutpixel. Der Import schreibt zwei Bildpunkte pro Achse und
Layoutpixel. `fit` erhält die Proportionen. Bei festen Anschlusspunkten wie am Verteiler passt `axes` die sichtbaren
Grenzen an das vorgegebene Rechteck an. Die transparenten Ränder fließen mit ihrer Deckung ins Flächenmittel ein.
