# QA-016 · Shader-Look „Variante A“: Bildzeit und Bildprüfung

Branch `feature/shader-look` (ab `390d15e`, nichts committet). Auftrag: `Docs/Art/ShaderLook/Prompt.md`.

## Bedingungen

Gemessen am 20.12.2026 im **Unity-Editor 6000.3.28f1 (Play Mode)** auf **macOS, Apple M4, Metal**, Qualität „PC“
(Forward+, MSAA 4x, Renderskala 1, SSAO), Game View fest auf **1920 × 1080**, VSync aus, kein Bildratenlimit.
`VisualCompareRunner.MeasureFrames(8)`, je Stufe 8 Sekunden, Spieler steht am Rand der Testgrube
(`ShaderLookShots.Dig`, Ansicht `grube`, Blick waagrecht über die Grube, Handbohrer im Bild). Entwicklersitzung mit
Schaugrube. Editorwerte sind nur untereinander vergleichbar; ein Windows-Build wurde nicht gemessen. Das Maximum jeder
Zeile ist der Ruckler des Messaufrufs selbst und steht deshalb nicht in der Tabelle.

## Bildzeit

Reihenfolge der Läufe wie in der Tabelle; „vorher“ = Variante A ohne Konturen und ohne Raster (rechnerisch der Stand vor
dieser Arbeit, siehe Entscheidung #265).

| Lauf | Stufe | Frames | Mittel | Median | P95 | P99 |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | vorher (ohne Konturen, ohne Raster) | 1474 | 6,29 ms | 5,30 ms | 5,76 ms | 8,27 ms |
| 2 | nachher (Variante A) | 1441 | 6,05 ms | 5,50 ms | 5,82 ms | 6,65 ms |
| 3 | ohne Konturen (Raster an) | 1488 | 5,83 ms | 5,32 ms | 5,64 ms | 6,57 ms |
| 4 | vorher | 1502 | 5,80 ms | 5,26 ms | 5,56 ms | 6,44 ms |
| 5 | nachher (Variante A) | 1434 | 6,09 ms | 5,54 ms | 5,82 ms | 6,64 ms |

**Ergebnis:** Variante A kostet in dieser Szene im Median rund **0,2–0,3 ms** je Bild (5,26–5,30 → 5,50–5,54 ms, etwa
4–5 %). Fast alles davon sind die Geländekonturen (Maskenpass über das sichtbare Gelände plus ein Vollbild-Pass); das
Punktraster allein liegt mit 5,32 ms innerhalb der Streuung der Vorher-Läufe. Sind die Konturen aus, wird kein Pass
eingereiht (`ShaderLookFeature.Enqueued` steht, geprüft im PlayMode-Test).

Keine CPU-Rücklesung, keine Materialinstanzen, keine Allokation je Bild: die Maske ist eine RenderGraph-Textur, die
Werte sind globale Shader-Vektoren, die nur bei einer Änderung gesetzt werden.

## Bildprüfung mit der Spielerkamera

Alle Bilder: echte Unity-Aufnahmen durch die Spielerkamera mit Hand und Werkzeug, 1920 × 1080, ohne HUD
(`Editor/ShaderLookShots`), Ordner `Docs/Art/ShaderLook/Aufnahmen`. Je Ansicht dieselbe Kamera für `_vorher`,
`_nachher` und `_ohne_konturen`.

**Werkzeug bleibt ohne Kontur.** Je Pose drei Aufnahmen im selben Aufruf: mit Konturen, ohne Konturen, ohne Werkzeug.
Werkzeugfläche = Pixel, die sich mit und ohne Werkzeug unterscheiden; Konturpixel = Pixel, die sich mit und ohne
Konturen unterscheiden (das Raster ist in beiden gleich). Ring = 3 Pixel um die Werkzeugfläche.

| Pose | Werkzeug | Konturpixel im Bild | davon auf dem Werkzeug | im 3-px-Ring (Ringfläche) |
| --- | --- | --- | --- | --- |
| vor Himmel (`himmel`) | Handbohrer | 0 | 0 | 0 (6 159) |
| nah an der Felswand (`grube_wand`) | Handbohrer | 5 095 | 2 | 104 (8 979) |
| über der Grubenkante (`grube_kante`) | Handbohrer | 1 666 | 0 | 0 (33 171) |
| Grubenrand (`grube`) | Handbohrer | 2 223 | 0 | 5 (23 405) |
| Tunnelmund (`tunnel`) | Handbohrer | 5 111 | 0 | 0 (13 480) |
| vor Himmel | Plasmabohrer | 0 | 0 | 0 (6 204) |
| nah an der Felswand | Plasmabohrer | 4 496 | 0 | 47 (9 180) |
| über der Grubenkante | Plasmabohrer | 1 700 | 0 | 0 (45 677) |

Die Treffer im Ring sind Geländelinien, die hinter dem Werkzeug weiterlaufen und an seiner Silhouette enden (höchstens
1,2 % des Rings); ein umlaufender Saum würde den Ring weitgehend füllen. Sichtprüfung:
`grube_wand_plasmabohrer_konturdifferenz.jpg` (Konturpixel rot). Die 2 Pixel „auf dem Werkzeug“ beim Handbohrer liegen
auf der Grenze der Werkzeugfläche (Schwellwert der Flächenbestimmung).

**Konturen an/aus bei unverändertem Raster:** `*_nachher.jpg` gegen `*_ohne_konturen.jpg`; die Grubenkante reagiert
(1 666–5 111 Konturpixel), vor dem Himmel 0.

**Gebäude vor Fels:** `schleuse_fels_*` (Geländer vor Felswand), `space_elevator_*`, `hafen_*`, `grossgrube_*`
(Schaufelradbagger am Grubenrand): keine Linie an Gebäuden, Geländern, Fahrzeugen.

**Figur vor Fels:** `figur_vor_fels_*` (eine Kopie der Spielerfigur in der Testgrube vor der Wand): keine Linie um die
Figur; die Geländelinien dahinter enden an ihrer Silhouette (91 Konturpixel im 3-px-Ring von 8 245, Figurfläche samt
Schlagschatten gemessen).

**Tunnel über Chunkgrenzen:** `tunnel_*`, `tunnel_innen_*` (26 m langer Tunnel, 16-m-Chunks): Linien an Tunnelmund und
Rippen, keine gerade Naht an Chunkgrenzen.

**Zwei weitere Auflösungen** (Ansicht `grube`): Anteil der Konturpixel 0,121 % bei 1280 × 720, 0,107 % bei 1920 × 1080,
0,081 % bei 2560 × 1440 (`grube_nachher_720p.jpg`, `grube_nachher_1440p.jpg`). Linien und Punkte skalieren mit der
Bildhöhe; bei 1440p fällt der Linienanteil etwas ab.

**Bewegung:** acht Schritte von je 18 cm am Grubenrand entlang, Konturpixel je Schritt
2354 · 3087 · 2707 · 3162 · 3189 · 4093 · 3514 · 4414; die Linien bleiben in jedem Schritt stehen, keine fällt aus
(`bewegung_0.jpg`, `bewegung_7.jpg`). Das ist eine Standbildfolge, keine Beurteilung im bewegten Bild.

**Wasserlinie:** `wasserlinie_*` (Kai, Blick über das Meer), `unterwasser_*`: Wasser wird nach den Linien gezeichnet,
auf der Wasserfläche liegt keine Linie und kein Raster.

## Nicht geprüft

- Windows-Build und andere Grafikkarten (nur macOS/Metal im Editor).
- Flimmern im bewegten Bild mit dem Auge (nur Standbildfolgen); Renderskala ungleich 1; Qualitätsstufe „Mobile“.
