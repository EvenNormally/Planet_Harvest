# QA-014 · Wasser, Unterwasser und Pumpen: Messbasis und Verlauf

Branch `feature/wasser-pumpen`. Dieser Bericht wird je Etappe fortgeschrieben; die Basis stammt vom Stand vor jeder
Änderung am Wasser (Commit `882eba8`).

## Messbasis (08.12.2026, vor der Überarbeitung)

Gemessen im **Unity-Editor (Play Mode)** mit `VisualCompareRunner.MeasureFrames(12)`, Editorfenster ohne Fokus, VSync aus,
Qualität „PC“, AMD Ryzen 7 3700X, NVIDIA GeForce RTX 3070. **Je Ansicht ein Lauf.** Editorwerte sind nur untereinander
vergleichbar, nicht mit den Build-Messungen aus QA-013. Das Maximum enthält jeweils den Ruckler des Messaufrufs selbst.

| Ansicht (Spielerstandort) | Frames | Mittel | Median | P95 | P99 |
| --- | --- | --- | --- | --- | --- |
| `meer_ufer` (unterer Kai, Blick über das Meer) | 891 | 16,72 ms | 9,39 ms | 13,97 ms | 19,98 ms |
| `meer_halb` (Hafentürme, Blick über das Hafenbecken) | 1 362 | 10,25 ms | 8,64 ms | 10,30 ms | 11,68 ms |

Nicht gemessen: Windows-Build (`-ph-benchmark-harbor`), Unterwasser-Standort.

## Vorher-Bilder

Neue Ansichten in `Docs/Art/Vergleich/ansichten.json`, Bilder unter `Docs/Art/Vergleich/<ansicht>/vorher.png`:

| Ansicht | Zeigt | Befund vorher |
| --- | --- | --- |
| `meer_ufer` | Meer vom unteren Kai | Einfarbig dunkelblaue, glatte Fläche ohne Wellen, Schaum oder Spiegelung |
| `meer_halb` | Hafenbecken von den Türmen | Türkiser Saum nur am Rand, sonst einfarbig |
| `meer_unterwasser` | Kamera 4 m unter dem Meeresspiegel | Kein Unterwasser-Eindruck: klare Sicht, Himmel und Gras wie an Land |
| `meer_wasserlinie` | Kamera auf Höhe des Pegels | Keine Wasserlinie |
| `meer_leer` | Meer von der Bucht | Pegel fest |
| `bergsee_pumpe` | Pumpenplatz am Bergsee | Bauplatz-Platte, glatte Seefläche |
| `schwimmpumpe` | Wasser vor dem unteren Kai | Noch ohne Gebäude |
| `hafen_wasser` (`vorher_wasser.png`) | Kaitreppe von oben | Stand nach der Grafik-Überarbeitung vom 01.12. |

## Nach der Überarbeitung (08.12.2026, Commit `cbac8de` + Effekte)

Gleiche Methode, gleicher Rechner, **ein Lauf**. Editorwerte, nur mit der Messbasis oben vergleichbar.

| Ansicht | Frames | Mittel | Median | P95 | P99 | Gegenüber Basis (P95) |
| --- | --- | --- | --- | --- | --- | --- |
| `meer_ufer` | 1 115 | 13,36 ms | 9,17 ms | 11,23 ms | 13,38 ms | −2,74 ms |

Der neue Oberflächen-Shader ist an diesem Standort nicht teurer als der alte (Rauschen aus einer Textur statt je Pixel
berechnet). Ein einzelner Lauf im Editor ist keine belastbare Aussage über die Größe des Gewinns.

**Nicht gemessen:** `meer_halb` nach der Überarbeitung, ein Standort unter Wasser (Kosten des Unterwasser-Passes; das
Planziel ≤ 0,5 ms ist damit unbelegt), arbeitende Pumpen in Sichtweite, Windows-Build (`-ph-benchmark-harbor`).

## Nachher-Bilder

`Docs/Art/Vergleich/<ansicht>/nachher.png`, Streifen `<ansicht>_vergleich.jpg`.

| Ansicht | Befund nachher |
| --- | --- |
| `meer_ufer` | Bewegte Fläche mit Dünung, Himmelsspiegelung, Schaumlinien am Ufer, Tiefenverlauf |
| `hafen_wasser`, `hafen_treppe` | Klares flaches Wasser am Kai, Grund sichtbar, weiche Wasserkante |
| `meer_unterwasser` | Blaugrüner Nebel, Sicht nimmt mit der Entfernung ab, Wasseroberfläche von unten; Kaustik im Standbild nur schwach zu sehen |
| `meer_wasserlinie` | Wasserlinie quer über die Linse, darüber Himmel, darunter Unterwasserbild |

Nicht neu aufgenommen: `meer_halb`, `meer_leer`, `bergsee_pumpe`, `schwimmpumpe` (die beiden letzten bräuchten eine
gebaute Pumpe im Bild; die Modelle sind über die Blender-Renderbilder und die Bauplan-Bilder geprüft).

