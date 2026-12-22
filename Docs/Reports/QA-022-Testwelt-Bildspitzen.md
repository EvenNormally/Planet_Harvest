# QA-022 · Bildspitzen in der Testwelt, Kosten der Bodenstruktur

Branch `feature/gelaendestruktur-performance`, 22.12.2026. Entscheidungen `ENTSCHEIDUNGEN.md` #308–#314.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Apple M4), Editorfenster im Hintergrund, Bildrate unbegrenzt.
- PlayMode-Test `TestWorldLoadPlayTests.TwlEveryLoadRunsAndKeepsTheBalance` (Kategorie `Profiling`): Testwelt mit
  54 Stationen, 10 s Grundlast, danach fünf Lastszenarien; die Materialbilanz wird in jedem Lauf geprüft.
- Neu: `TestWorld/FrameSpikes` ordnet jedes Bild ab 20 ms den Unity-Phasen und den eigenen Markern zu.
- Werte in Millisekunden je Bild. Jeder Lauf ist eine einzelne Messung, keine Wiederholungen.

## Ergebnisse

| Szenario | Lauf | Bilder | Mittel | P95 | P99 | Spitze | Bilder ab 20 ms |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Grundlast | 1 vorher | 486 | 20,85 | 140,0 | 143,1 | 144,6 | 44 |
| Grundlast | 3 Chunks halten, Collider gebündelt | 1006 | 9,94 | 10,70 | 11,64 | 36,6 | 3 |
| Grundlast | 6 alles, mit Bodenstruktur | 1027 | 9,74 | 10,50 | 11,86 | 34,7 | 3 |
| Roboter | 1 vorher | – | 14,87 | 83,7 | – | – | – |
| Roboter | 6 | 1208 | 9,94 | 11,08 | 16,77 | 64,0 | 5 |
| Ketten | 1 vorher | – | 14,27 | 84,8 | – | – | – |
| Ketten | 6 | 1220 | 9,84 | 10,70 | 13,34 | 97,9 | 7 |
| Fahrzeuge | 1 vorher | – | 11,35 | – | 86,5 | – | – |
| Fahrzeuge | 6 | 1209 | 9,93 | 13,60 | 18,00 | 63,1 | 5 |
| Gelände | 1 vorher | – | 13,99 | 85,6 | – | – | – |
| Gelände | 6 | 1260 | 9,52 | 11,18 | 14,40 | 33,6 | 4 |
| Alles + Gast | 1 vorher | – | 12,52 | – | 87,5 | – | – |
| Alles + Gast | 6 | 1091 | 11,00 | 16,41 | 18,86 | 77,9 | 9 |

„–“: im ersten Lauf nicht festgehalten. Lauf 6 enthält alle Änderungen dieses Auftrags (Bodenstruktur an, gemeinsames
Meshing-Budget, Metal-Validierung aus). Die Materialbilanz stimmte in jedem abgeschlossenen Lauf.

## Ursache der Spitzen

Im ersten Lauf lagen in den Spitzenbildern etwa 120 ms im Marker `PH.EnsureLoaded`, aufgerufen aus den Stationsticks.
Der Aufrufweg: `OverflowStation.OnTick` → `ChainStation.Line` → `StationKit.At` → `ScenarioKit.Ground` →
`PlanetPlacement.Surface` (Strahl von Radius 359 m über 359 m) → `PlanetGround.Cast` → `VoxelPlanet.EnsureLoadedAlong`.
Jede Probe meshte 18–42 Chunks samt Collider synchron; der Streaming-Check entlud sie 0,25 s später wieder, weil sie
außerhalb des Radius lagen. Das wiederholte sich mehrmals je Sekunde.

Behoben durch (#312): Haltezeit von 20 s für solche Chunks, Abbruch am ersten Boden, gebündeltes Collider-Backen.

## Was bleibt

- **Etwa 28 ms in `Update`, 3–4 Bilder je 10 s**, in jedem Szenario gleich groß (27,6–28,3 ms) und in keinem eigenen
  Marker. Ursache nicht gefunden. Skripte lassen sich ohne eingeschalteten Profiler nicht einzeln zuordnen; der
  Versuch, den Profiler aus dem Messcode einzuschalten, hat den Editor zum Absturz gebracht („Allocating too large
  buffer for profiler“) und wurde entfernt. Nächster Schritt: Profiler-Fenster von Hand, im Spitzenbild nachsehen.
- **Einmalige Spitzen beim Start eines Szenarios (54–89 ms)**: erste Bodenprobe eines Platzes, dessen Chunks noch nie
  geladen waren. Danach hält die Haltezeit sie.

## Kosten der Bodenstruktur

Grundlast mit Struktur (Lauf 6) 9,74 ms gegen 9,94 ms ohne (Lauf 3): kein messbarer Unterschied, der Wert liegt in
der Streuung zwischen zwei Läufen. Zwei Volumentextur-Abrufe je Bildpunkt im Forward-Pass, kein weiterer Pass.

## Nicht gemessen

- Windows-Build (hier nicht möglich); alle Werte stammen aus dem Mac-Editor.
- Einzelwirkung von gemeinsamem Meshing-Budget, `SetTriangles` ohne Bounds und abgeschalteter Metal-Validierung:
  nur zusammen in Lauf 6, gegenüber Lauf 3 ohne erkennbare Änderung.
- Bildrate mit VSync oder festen Grenzen (die Messung läuft unbegrenzt).
- Erzeugungsdauer der Volumentextur (Ziel unter 30 ms) wurde nicht gestoppt.
- Autospeichern, Zeichenlast (Kaskaden, LOD, SSAO), Fernansicht, Gras und Deko mit Zeitbudget: nicht angefasst; Gras
  (höchstens 1,9 ms), Fernansicht (0,4 ms) und Deko (0,6 ms) waren in keinem Spitzenbild auffällig.
