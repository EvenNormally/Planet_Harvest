# QA-009 · Bildrate und Sohle im Tagebau (Schaufelradbagger)

Datum 03.12.2026 · Branch `feature/gameplay-progression` (Arbeitsstand, nicht committet, Basis `00ed0f9`) ·
Windows-Build (Release, 1920×1080 Fenster, VSync aus, Qualität „PC“) · AMD Ryzen 7 3700X, NVIDIA GeForce RTX 3070 ·
Welt r 340 m (170,9 Mio Zellen).
Schalter `-ph-benchmark-bagger` (neu, `Core/FrameBenchmark.cs`), Stufe über `-ph-bagger-stage N` (setzt die Stufe ohne
Kauf, nur für die Messung). 5 s Aufwärmen, 90 s Messung, die ersten 30 Frames zählen nicht. Autopilot: Bagger auf Bank 1
der Schaugrube (`Core/ShowcaseScenario.cs`) vor der 9-m-Wand, gräbt durchgehend und fährt alle 8 s für 1,5 s vor.
**Je Stufe ein Lauf**, ohne parallel laufende Editor-Tests. Rohberichte: `benchmark-bagger.txt` im Spielstandordner.

**Hinweis:** anderer Rechner als QA-008 (dort Notebook mit Intel Arc 130V). Die Werte sind nicht mit QA-008
vergleichbar; auf dem Notebook ist der Bagger **nicht gemessen**.

Zweck: Sohlenregel im echten Spiel prüfen und über die Bagger-Stufe 3 „Großrad“ entscheiden (Plan „Gameplay, Abbau und
Progression“, Abschnitte 3.4, 6 und 7).

## Bildrate (gesamte 90 s)

| Stufe | Rad / Schwenk | Laden | Frames | Mittel | Median | P95 | P99 | Max | Frames > 16,7 ms | Scheduler Max je Frame | Chunk-Neubauten | Meshing je Chunk |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| 0 | r 5 m, ±35° | 8,2 s | 24 561 | 3,66 ms (273 FPS) | 3,35 | 6,18 | 7,85 | 41,29 ms | 35 | 0,43 ms | 329 | 2,65 ms |
| 1 | r 5 m, ±50° | 5,7 s | 24 844 | 3,62 ms (276 FPS) | 3,33 | 5,91 | 7,81 | 38,95 ms | 31 | 0,74 ms | 354 | 2,49 ms |
| 2 | r 5 m, ±50° | 5,7 s | 24 240 | 3,71 ms (269 FPS) | 3,41 | 6,11 | 7,91 | 39,45 ms | 31 | 0,76 ms | 350 | 2,58 ms |
| 3 „Großrad“ | r 6,5 m, ±50° | 5,7 s | 24 322 | 3,70 ms (270 FPS) | 3,39 | 6,21 | 7,91 | 41,38 ms | 35 | 0,76 ms | 373 | 2,44 ms |

Speicher (Unity) 245–246 MB in allen Läufen.

## Sohlenprüfung

Nach dem Lauf wird jede in der Messung entfernte Zelle gegen die Arbeitsebene `L` geprüft (Zellmittelpunkt-Radius ≥ L,
`StripBench.MayRemove`).

| Stufe | entfernte Zellen | Zellen mit Mitte unter `L` (Soll 0) | kleinster Abstand Mitte − `L` | `L` Beginn / tiefste | Ebenenwechsel | wegen Härte abgewiesen |
| --- | --- | --- | --- | --- | --- | --- |
| 0 | 2 228 | **0** | 0,002 m | 338,55 / 338,55 m | 1 (erstes Setzen) | 0 |
| 1 | 2 545 | **0** | 0,002 m | 338,55 / 338,55 m | 1 | 0 |
| 2 | 2 545 | **0** | 0,002 m | 338,55 / 338,55 m | 1 | 0 |
| 3 | 3 099 | **0** | 0,002 m | 338,55 / 338,55 m | 1 | 0 |

In allen Läufen gilt entfernt = Zuwachs im Laderaum (Materialbilanz).

## Durchsatz

| Stufe | Aufnahme im Autopilot [gemessen] | Planwert [Sim] |
| --- | --- | --- |
| 0 | 2 228 m³ in 90 s = 1 485 m³/min | ≈ 5 600 m³/min |
| 1 | 2 545 m³ in 90 s = 1 697 m³/min | ≈ 7 700 m³/min |
| 2 | 2 545 m³ in 90 s = 1 697 m³/min | wie Stufe 1 |
| 3 | 3 099 m³ in 90 s = 2 066 m³/min | ≈ 11 500 m³/min |

Die gemessene Aufnahme liegt bei rund einem Viertel der Planwerte. Der Autopilot fährt nur 1,5 s je 8 s mit
0,5 m/s vor, also ≈ 5,6 m je Minute; bei ≈ 24 m Sohlenbreite und 9 m Wand sind das rechnerisch ≈ 1 200 m³/min [Sim].
Im Szenario begrenzt damit der Vorschub des Autopiloten die Aufnahme. **Ob ein Spieler mit durchgehendem Vorschub die
Planwerte erreicht, ist nicht gemessen** und gehört in den offenen Spieltest; die Planwerte bleiben [Sim].

## Nicht gemessen

- Auswertung je Schwenkzyklus (der Benchmark schreibt nur Gesamtwerte)
- GC-Allokation je Frame im Grabbetrieb
- Lauf mit Bildratengrenze 20 FPS im Build (die Unabhängigkeit von der Bildrate ist nur im EditMode-Test
  `StripBenchTests` mit dt 0,016 / 0,5 / 1,0 s geprüft)
- Neustarts und Lenken während des Laufs (im PlayMode-Test `Bwe02` geprüft, nicht im Build)
- Abgabe an die Kabine, Zeit bis der Laderaum voll ist
- schwache Hardware (Notebook aus QA-008), Koop mit Gast
- Wiederholungsläufe (je Stufe nur ein Lauf)

## Sollwerte [Ziel]

| Kennwert | Soll | Herkunft |
| --- | --- | --- |
| Zellen unter `L` | **0** in jedem Lauf, auch bei 20 FPS und nach Neustart/Lenken | Plan 3.4 Sohlenregel, 6 |
| P95 | ≤ 16,7 ms auf dem Referenzrechner; auf dem Notebook aus QA-008 nicht schlechter als der Leviathan (P95 21,45 ms [gemessen QA-008]) | Plan 7 |
| Frames > 16,7 ms | ≤ 5 % | 60-FPS-Ziel |
| GC-Allokation je Frame im Grabbetrieb | 0 B (keine Allokationen pro Frame, AGENTS.md) | Projektregel |
| Ergebnis unabhängig von der Bildrate | entfernte m³ je Zyklus bei 20 FPS innerhalb ±5 % des normalen Laufs | Plan 3.4 (Job je Schwenkkapsel, Takt 0,5 s) |
| Aufnahme Stufe 0 | 5 600 m³/min ± 20 % | Plan 3.4 [Sim] |

## Befund

- **Sohle:** In allen vier Stufen 0 Zellen unter der Arbeitsebene bei 90 s Dauerbetrieb mit Vorschub; die Ebene bleibt
  auf 338,55 m. Die Spirale nach unten tritt nicht mehr auf.
- **Bildrate:** Auf dem Messrechner unkritisch (P95 ≈ 6 ms, P99 < 8 ms, 31–35 von ≈ 24 000 Frames über 16,7 ms).
  Das größere Rad (Stufe 3) ändert die Bildzeit nicht messbar; Chunk-Neubauten 373 statt 329.
- **Durchsatz:** siehe oben, im Autopilot rund ein Viertel der Planwerte; Planwerte unbestätigt.

## Freigabe Stufe 3 „Großrad“

**Freigegeben auf Grundlage dieser Messung** (ENTSCHEIDUNGEN.md #154): Sollwerte P95 ≤ 16,7 ms und 0 Zellen unter `L`
sind auf dem Messrechner für die Stufen 0–3 erfüllt. Der Sollwert „Aufnahme Stufe 0 5 600 m³/min ± 20 %“ ist im
Autopilot **nicht** erreicht (1 485 m³/min) und bleibt unbestätigt; er war kein Grund für die Sperre (die galt der
Meshing-Last). Vorbehalt: auf dem Notebook aus QA-008 nicht gemessen; fällt die
Messung dort schlechter aus als der Leviathan (P95 21,45 ms), wird die Stufe wieder gesperrt.
