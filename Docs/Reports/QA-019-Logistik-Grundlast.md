# QA-019 · Logistiknetz: Grundlast vor dem Graphkern

Branch `feature/logistiknetz`, 21.12.2026, Stand nach Phase 0. Vergleichswert für die Messungen der Phasen 4 und 10.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Apple M4), Editorfenster im Hintergrund, ein Lauf.
- `TestWorldLoadPlayTests.TwlEveryLoadRunsAndKeepsTheBalance`, gleiches Vorgehen wie QA-018 (3 s Anlauf, 12 s Messung, Grundlast 10 s).
- Laufende Materialbilanz (`WatchBalance`) aus.

## Ergebnis

| Szenario | Mittel | P95 | P99 | Spitze | Ketten | Ketten QA-018 | Gebäude | Netz |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Grundlast (39 Ketten, 54 Masten) | 10,54 ms | 12,68 | 34,71 | 35,5 | 1,64 | 1,59 | 0,50 | 0 KB/s |
| Roboter | 10,88 ms | 31,69 | 35,51 | 39,9 | 1,79 | 1,58 | 0,35 | 0 KB/s |
| Ketten (64 Masten) | 10,86 ms | 13,86 | 36,26 | 68,2 | 1,84 | 1,70 | 0,38 | 0 KB/s |
| Fahrzeuge | 11,19 ms | 31,59 | 37,22 | 60,5 | 1,92 | 1,85 | 0,36 | 0 KB/s |
| Gelände | 10,69 ms | 31,44 | 37,30 | 42,3 | 1,83 | 1,76 | 0,31 | 0 KB/s |
| Alles zugleich mit Gast | 12,37 ms | 32,13 | 37,93 | 92,8 | 1,92 | 1,87 | 0,37 | 374 KB/s |

`HoverNodePlayTests`: 64 Schwebeknoten im Mittel 0,362 ms, höchstens 0,479 ms, 0 Allokationen über 240 Bilder.

## Einordnung

- Die Kettenzeit liegt in jedem Szenario 0,05 bis 0,21 ms über QA-018. Es gibt je Stand nur einen Lauf; ob das Streuung ist
  oder an Phase 0 liegt, ist damit **nicht entschieden**.
- Ziel für 1 024 Knoten sind 0,40 ms im Mittel (Windows-Release). Der heutige Aufbau verfehlt das im Editor schon mit 54 Masten.

## Nicht gemessen

Windows-Release, 1920 × 1080, zweite echte Spielinstanz, Aufteilung der Netzlast nach Zuständen.
