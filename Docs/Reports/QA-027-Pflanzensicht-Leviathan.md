# QA-027 · Sichtweite der Pflanzen, Leviathan-Bisse in einem Stück

Branch `fix/welt-feinschliff`, 23.12.2026. Entscheidungen `ENTSCHEIDUNGEN.md` #432–#437.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Apple M4). Werte aus den Protokollzeilen der PlayMode-Tests, **je ein Lauf**, mit
  allen Änderungen dieses Branches.
- **Kein Vorher-Nachher-Vergleich der Bildzeit.** Frühere Werte stammen aus anderen Berichten, von einem anderen Tag oder Stand, und
  stehen nur zur Einordnung daneben.
- Tests: `AlienVehiclePlayTests` (`Avh04`, `Avh06`), `FloraPlayTests.TheForestStandsDenseRoundThePlayer`,
  `FloraSightPlayTests.TheLimitsFollowTheHeightOfTheCamera`. Dazu eine kurze Sitzung von Hand im Editor.

## Leviathan

| Größe | Wert | Quelle |
| --- | --- | --- |
| Abbau in 5 s | 31.719 m³ (rund 380.000 m³/min) | `Avh04` |
| Schlechtestes Bild dabei | 22 ms | `Avh04` |
| Bisse, die in einem Stück erschienen | 20 | `Avh06` |
| Chunks, die dabei höchstens zugleich wechselten | 15 | `Avh06` |
| Bisse, die in die Zeitgrenze liefen | 0 | `Avh06` |
| Schnitte gezeigt / davon in der Zeitgrenze | 170 / 0 | Sitzung von Hand |

Frühere Messungen, kein strenger Vergleich:

| Quelle | Bedingungen | Abbau | Schlechtestes Bild |
| --- | --- | --- | --- |
| ENTSCHEIDUNGEN #125 | Editor, `Avh04`, früherer Stand | 34.236 m³ in 5 s (rund 410.000 m³/min) | 61 ms |
| QA-008 (02.12.2026) | Windows-Build, Notebook, Leviathan schwimmt 20 s im Kreis | 81.582 m³ in 20 s (rund 245.000 m³/min) | 57,1 ms |

## Wald

Eigene Zeit des Renderers (`FloraRenderer.LastFrameMs`), nicht die Zeit des ganzen Bildes.

| Blick | Pflanzen | Schatten | Aufrufe | Renderer | Flora-Sektoren im Speicher | Feste Kapseln |
| --- | --- | --- | --- | --- | --- | --- |
| Wald, vom Boden | 2.042 | 45 | 111 | 0,26 ms | 232 | 14 |
| Urwald, vom Boden | 2.335 | 376 | 208 | 0,47 ms | 298 | 94 |
| aus 45 m Höhe (Grenzen 300 / 70 m) | 2.980 | – | 38 | 0,10 ms | – | – |
| aus 70 m Höhe (Sitzung von Hand) | 2.479 | – | 79 | 0,16 ms | – | – |

In der Sitzung aus 70 m waren 134 Deko-Sektoren aktiv.

Zum Vergleich QA-026, Urwald: 2.161 Pflanzen, 377 Schatten, 207 Aufrufe, Renderer 0,40 ms im Stand und 0,43 ms beim Drehen. Diese Werte
stammen aus `TheForestCostIsMeasured`, einem anderen Test am gleichen Platz.

## Einordnung

- **Leviathan:** Die Bisse erscheinen geschlossen, in Test und Sitzung lief keiner in die Zeitgrenze von 0,5 s. Der Abbau je Minute
  liegt in der Größenordnung der früheren Editor-Messung. Ob das Warten auf den letzten Biss Durchsatz kostet, lässt sich aus
  Einzelläufen verschiedener Stände nicht ablesen.
- **Wald vom Boden:** Zu Fuß auf ebenem Boden bleibt die Grenze der Bäume bei 160 m, die des Unterholzes steigt von 45 auf 70 m. Dafür dünnt beides
  ab 60 % der Grenze aus. Im Urwald sind es rund 8 % mehr Pflanzen als in QA-026 bei fast gleicher Zahl der Aufrufe.
- **Wald von oben:** Trotz der Grenze von 300 m bleibt der Renderer in den beiden Blicken bei 0,10 und 0,16 ms.
- **Kapseln:** Der Vorrat fasst höchstens 640; der höchste Wert hier ist 94.

## Nicht gemessen

- Zeit des ganzen Bildes mit und ohne die Änderungen. `TheForestCostIsMeasured` lief mit und bestand, ein Gegenlauf ohne die
  Änderungen unter gleichen Bedingungen fehlt; seine Bildzeiten sind hier deshalb nicht ausgewertet.
- Speicher der zusätzlichen Sektoren von oben. Gerechnet, nicht gemessen: bei 300 m etwa 30 MB statt 10 MB Matrizen.
- Kosten des Bildes, in dem ein Schnitt wechselt, auf einem langsamen Rechner; darin auch das Gras am Kraterrand (bearbeitete
  Chunks bekommen seit dem Gegenlesen 4 ms je Bild statt unbegrenzt, `GrassRenderer.EditedBudgetMs`).
- Lasttest `GiantCraterAndSixMachinesStayWithinTheFrameBudgetAndBookEveryCell` (abgebrochen, ohne Ergebnis).
- GPU-Zeiten, Windows-Build, Bild und Last beim Gast.
