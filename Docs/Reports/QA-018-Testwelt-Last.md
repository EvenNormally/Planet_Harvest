# QA-018 · Testwelt: Lastszenarien der Station 111

Branch `feature/testwelt`, 21.12.2026. Test: `TestWorldLoadPlayTests.TwlEveryLoadRunsAndKeepsTheBalance` (Kategorie `Profiling`).

## Bedingungen

- **Gerät:** Unity-Editor 6000.3.28f1 im Play Mode auf macOS 27.3, Apple M4, Editorfenster im Hintergrund.
- **Auflösung:** Game-View 693 × 390 Pixel. Grafiklast bei 1080p ist damit **nicht** gemessen.
- **Messung:** `TestWorldMeter`, Echtzeit zwischen zwei Bildern. Je Szenario 3 s Anlauf, dann 12 s Messung; Grundlast 10 s.
- **Grundlast:** die fertige Testwelt mit 42 Gebäuden, 39 Ketten und 54 Masten im Betrieb. Jede Last kommt obendrauf.
- „Ketten“, „Roboter“, „Gebäude“ sind die eigenen Zeitmesser der Systeme (`LastFrameMs`), „Meshing“ ist Mittel / Spitze je Bild.
- „Netz“ zählt gesendete und empfangene Bytes des Hosts. „GC“ ist die Zahl der Speicherbereinigungen im Messfenster.

## Ergebnis

| Szenario | Mittel | P95 | P99 | Spitze | Meshing | Ketten | Roboter | Gebäude | GC | Netz |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Grundlast | 10,29 ms | 11,98 | 34,99 | 36,4 | 0,02 / 7,9 | 1,59 | 0,07 | 0,49 | 0 | 0 KB/s |
| Roboter (6 Großroboter) | 10,39 ms | 16,18 | 35,12 | 40,0 | 0,11 / 7,8 | 1,58 | 0,11 | 0,36 | 0 | 0 KB/s |
| Ketten (64 Masten, 43 Ketten) | 10,45 ms | 12,40 | 35,58 | 54,4 | 0,02 / 3,6 | 1,70 | 0,07 | 0,39 | 1 | 0 KB/s |
| Fahrzeuge (drei graben, Leviathan frisst) | 10,94 ms | 31,88 | 36,44 | 42,2 | 0,32 / 11,3 | 1,85 | 0,07 | 0,37 | 0 | 0 KB/s |
| Gelände (zwei Krater je Sekunde) | 10,44 ms | 16,53 | 36,76 | 45,7 | 0,09 / 7,1 | 1,76 | 0,07 | 0,32 | 0 | 0 KB/s |
| Alles zugleich mit Gast | 11,96 ms | 24,76 | 38,11 | 71,3 | 0,55 / 11,4 | 1,87 | 0,13 | 0,35 | 0 | 367 KB/s |

Belegter Speicher in allen Läufen 976 bis 1016 MB, ohne Anstieg von Szenario zu Szenario.

Nach allen Lasten und dem Zurücksetzen stimmt die Materialbilanz der ganzen Welt für jedes Material genau.

## Einordnung

- Die Dauerlast der Simulation ist klein: Alles zugleich kostet im Mittel 1,7 ms mehr als die Grundlast.
- Auffällig sind einzelne lange Bilder: Schon die Grundlast hat ein P99 von 35 ms. Die gemessenen Systemzeiten erklären das
  nicht; die Ursache (Spiel, Messung im Editor oder Editor selbst) ist **nicht untersucht**.
- Ketten sind der größte Einzelposten der gemessenen Systeme (1,6 bis 1,9 ms bei 39 bis 43 Ketten).
- Das Meshing kommt unter Last auf Spitzen bis 11,4 ms je Bild und damit über das angestrebte Budget von 6 ms.
- Das Netz überträgt mit einem Gast im Mittel 367 KB/s. Der Beitritt liegt vor dem Messfenster. Welche Zustände daran den
  größten Anteil haben, ist nicht aufgeschlüsselt; die Testwelt hat weit mehr Ketten und Gebäude als ein früher Spielstand.

## Nicht gemessen

- Windows-Build und 1920 × 1080.
- CPU-Auslastung in Prozent: Das Projekt liefert nur Bild- und Systemzeiten.
- Zweite echte Spielinstanz als Gast und mehr als ein Gast.
- Allokationen je Bild (nur die Zahl der Speicherbereinigungen).
