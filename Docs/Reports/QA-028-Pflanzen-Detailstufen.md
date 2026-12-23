# QA-028 · Detailstufen der Pflanzen

Branch `fix/pflanzen-detailstufen`, 23.12.2026. Entscheidungen `ENTSCHEIDUNGEN.md` #438–#440.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Apple M4), ohne VSync. **Je Zustand ein Lauf**; Unterschiede von wenigen Zehnteln
  einer Millisekunde liegen im Rauschen.
- Bildzeit: `FloraPlayTests.TheForestCostIsMeasured`, Median der Hauptthread-Zeit über 240 Bilder, am selben Platz im Urwald, einmal mit
  verstecktem und einmal mit gezeichnetem Wald. „Kosten“ ist die Differenz der beiden.
- „Renderer“ ist die eigene Zeit von `FloraRenderer` (`LastFrameMs`), nicht die Zeit des ganzen Bildes.
- Die Werte „vorher“ stammen aus den Läufen zu QA-027.

## Kosten des Waldes im Stand

| Zustand | Versteckt | Gezeichnet | Kosten | Aufrufe | Renderer |
| --- | --- | --- | --- | --- | --- |
| Vorher | 7,87 ms | 8,21 ms | 0,34 ms | 207 | 0,30 ms |
| Raster, `clip` für jede Pflanze, sechs Formen | 7,92 ms | 10,11 ms | 2,19 ms | 313 | 0,60 ms |
| Dasselbe, Zeile mit `clip` auskommentiert (Versuch) | 7,97 ms | 8,67 ms | 0,70 ms | 313 | 0,76 ms |
| Raster nur für Pflanzen im Band (Schlüsselwort, zweites Material, eigene Stapel) | 7,82 ms | 9,57 ms | 1,75 ms | 535, davon 244 für das Band | 0,78 ms |
| **Endstand:** Übergabe nach Größe, Bäume sofort | 8,00 ms | 8,56 ms | 0,56 ms | 312 | 0,79 ms |

## Kosten des Waldes beim Drehen

| Zustand | Versteckt | Gezeichnet | Kosten | Aufrufe | Renderer |
| --- | --- | --- | --- | --- | --- |
| Vorher | 7,23 ms | 7,89 ms | 0,66 ms | – | – |
| **Endstand** | 7,32 ms | 8,40 ms | 1,08 ms | 311 | 0,57 ms |

Der Test verlangt, dass der gezeichnete Wald je Bild höchstens 64 B mehr Speicher anfordert als der versteckte, im Stand und beim Drehen;
bestanden.

## Pflanzen und Aufrufe

`FloraPlayTests.TheForestStandsDenseRoundThePlayer` und `FloraSightPlayTests.TheLimitsFollowTheHeightOfTheCamera`. In Klammern die
zusätzlichen Kopien der Pflanzen, die in den Stapeln zweier Stufen liegen.

| Blick | Stand | Pflanzen | Schatten | Aufrufe | Renderer |
| --- | --- | --- | --- | --- | --- |
| Wald, vom Boden | QA-027 | 2.042 | 45 | 111 | 0,26 ms |
| | Endstand | 2.048 (+29) | 45 | 179 | 0,28 ms |
| Urwald, vom Boden | QA-027 | 2.335 | 376 | 208 | 0,47 ms |
| | Endstand | 2.328 (+192) | 380 (+3) | 312 | 0,65 ms |
| aus 45 m Höhe (Grenzen 300 / 70 m) | QA-027 | 2.980 | – | 38 | 0,10 ms |
| | Endstand | 2.962 | – | 77 | 0,17 ms |

## Meshes

| Größe | Vorher | Endstand |
| --- | --- | --- |
| Fernformen je Art | 2 | 6 |
| Formen des Unterholzes in der mittleren Stufe | 3 | 6 |
| FBX-Dateien zusammen | 10,41 MB | 11,12 MB |

Dreiecke je Fernform im Endstand: große Arten 104–199 (Budget 200), kleine 66–80 (Budget 80). Alle Meshes zusammen: 188.846.

## Einordnung

- **Raster:** Mit sonst gleichem Stand kostete der Wald mit `clip` 2,19 ms, ohne 0,70 ms; die Zeile selbst ist also der teure Teil. Das
  Raster nur auf Pflanzen im Band zu begrenzen, senkte die Kosten auf 1,75 ms und brachte 535 Aufrufe. Deshalb verworfen (#440).
- **Raster gegen Endstand:** kein reiner Vergleich der Technik. In den drei Läufen mit Raster hatten auch die Bäume und ihre Schatten
  Bänder, es lagen also mehr Pflanzen in zwei Stufen als im Endstand.
- **Endstand gegen vorher:** 0,22 ms mehr im Stand, 0,42 ms mehr beim Drehen. Bei einem Lauf je Zustand ist das eine Größenordnung, kein
  genauer Wert.
- **Aufrufe:** Die zusätzlichen Aufrufe kommen aus den sechs Formen. Die Grenze im Test liegt bei 400.

## Nicht gemessen

- GPU-Zeiten; warum `clip` die Hauptthread-Zeit so stark hebt, ist deshalb nicht belegt.
- Bildzeit beim Laufen, also während Pflanzen laufend durch die Bänder gehen und die Stapel neu entstehen.
- Streuung über mehrere Läufe je Zustand.
- Wie auffällig die Wechsel noch sind; dafür gibt es nur zwei Bilder am Rand der Landelichtung (siehe `Docs/STAND_2026-12-23d.md`).
- Windows-Build, Bild und Last beim Gast.
- Der Endstand nach dem Gegenlesen: Alle Zahlen hier stammen vom Stand davor. Danach wurde nur verlegt, wo der Wechsel der Bäume
  entschieden wird (beim Sortieren statt im Shader); die Zahl der Kopien und Aufrufe ändert das nicht, gemessen wurde es nicht erneut.
