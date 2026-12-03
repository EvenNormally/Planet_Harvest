# QA-008 · Bildrate, Spielstand und Netz im Endgame (Leviathan, Singularität)

Datum 02.12.2026 · Branch `feature/alien-fahrzeuge-werkzeuge` · Windows-Build (Release, 1920×1080 Fenster, VSync aus) ·
Intel Core Ultra 5 226V, Intel Arc 130V (8 GB) · Welt r 340 m (170,9 Mio Zellen).
Schalter `-ph-benchmark-leviathan`, `-ph-benchmark-singularity` (neu) und `-ph-benchmark` als Vergleich; 5 s Aufwärmen,
20 s Messung, die ersten 30 Frames zählen nicht. Gemessen ohne parallel laufende Editor-Tests.

**Hinweis:** anderer Rechner als QA-006/QA-007 (Notebook-GPU statt Desktop). Die Werte sind deshalb nur untereinander
vergleichbar, nicht mit den 470–490 FPS aus QA-007. Die Kommentare zu den Schaltern `-ph-benchmark-harbor`/`-pit` in
`FrameBenchmark` nennen „QA-008“ für die Optik-Überarbeitung; ein Bericht dazu wurde nie angelegt, die Nummer gilt jetzt
für diesen Bericht.

## Bildrate (Windows-Build)

| Szenario | Laden | Mittel | Median | P95 | P99 | Max | Frames > 16,7 ms | Scheduler Mittel / Max | abgebaut in 20 s | Chunk-Rebuilds | Meshing je Chunk |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Oberfläche (Bohrloch r 2 m alle 0,15 s) | 5,8 s | 10,68 ms (94 FPS) | 10,28 | 12,91 | 16,33 | 44,4 ms | 16 von 1 872 | – | 1 815 m³ | 149 | 3,87 ms |
| Singularität r 16 m alle 8 s | 6,8 s | 10,38 ms (96 FPS) | 10,19 | 11,59 | 16,65 | 41,3 ms | 19 von 1 927 | 0,03 / 3,98 ms | 23 468 m³ (4 Würfe) | 107 | 2,67 ms |
| Leviathan, Schlund r 16 m, schwimmt im Kreis | 7,0 s | 14,25 ms (70 FPS) | 12,81 | 21,45 | 26,80 | 57,1 ms | 227 von 1 404 | 0,32 / 5,26 ms | 81 582 m³ | 1 952 | 2,25 ms |

Alles Abgebaute ging in beiden Endgame-Szenarien vollständig in den Orbit (81 582 bzw. 23 468 m³ geliefert).

## Spielstand

| Szenario | abgebaute Zellen gesamt | Spielstand (gzip) | Schreiben |
| --- | --- | --- | --- |
| nach Singularität | 31 424 | 2 KB | 32 ms |
| nach Leviathan | 109 209 | 6 KB | 82 ms |

Der Abbau-Delta-Codec (`ChunkDeltaCodec`) packt zusammenhängende Röhren und Krater fast vollständig weg; der Spielstand
wächst mit der Oberfläche der Abbaukante, nicht mit dem Volumen.

## Netz (Editor, `AlienVehiclePlayTests.Avh05`)

Editor hostet, ein Roh-Gast tritt per TCP bei (Loopback); Leviathan frisst 5 s mit offenem Schlund.

| Messung | Wert |
| --- | --- |
| Beitritts-Snapshot frische Welt | 884 KB |
| Datenstrom an den Gast während des Fressens | 248 KB in 5 s (≈ 49 KB/s) für 34 333 m³ |
| Beitritts-Snapshot danach (34 333 abgebaute Zellen) | 896 KB, Beitritt vollständig (B-03) |

## Befund

- **Singularität:** unkritisch, Bildrate wie im Vergleichslauf. Die einzelnen Implosionen kosten je bis zu 4 ms Scheduler
  und erzeugen die wenigen Spitzen.
- **Leviathan:** spürbare Last. 70 FPS im Mittel, P95 21 ms, 16 % der Frames über 16,7 ms. Ursache ist das Meshing
  (≈ 98 Chunk-Rebuilds je Sekunde à 2,25 ms; der Scheduler selbst braucht im Mittel 0,3 ms). Auf diesem Notebook spielbar,
  aber über dem 60-FPS-Ziel. **Offen:** Stellschrauben aus dem Plan (Schlund nur als Sichel abtasten, vollständig geleerte
  Chunks ohne Meshing verwerfen) werden erst umgesetzt, wenn sich das auf dem Desktop-Rechner bestätigt; Radius und Tempo
  bleiben vorerst (#125).
- **Spielstand und Netz:** kein Engpass. Der Beitritt nach Massenabbau ist kaum größer als in einer frischen Welt; der
  Datenstrom von ≈ 49 KB/s liegt weit unter jedem LAN-Limit.
- Durchsatz im Build: 81 582 m³ in 20 s ≈ 245 000 m³/min im Kreis (im Editor geradeaus ≈ 410 000 m³/min, `Avh04`),
  weil sich die Kreisbahn mit der eigenen Röhre überschneidet.