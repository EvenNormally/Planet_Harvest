# QA-015 · Modell-Redesign: Bildzeit vorher und nachher im Industriehof

Datum 18.12.2026 · Branch `feature/gebaeude-redesign` (Stand `893448d` und Modelle bis `63fde1c`) · **Unity-Editor (Play Mode)**
auf Apple M4 (10 Kerne), macOS. Werkzeug `VisualCompareRunner.MeasureFrames(20)`, je Ansicht und Variante **zwei Läufe**
nach mindestens 40 s Aufwärmen. Editorwerte sind nur untereinander vergleichbar, nicht mit den Windows-Messungen aus
QA-010 bis QA-014. Das Maximum (rund 665 ms) und der hohe P99 der Weitansicht entstehen in beiden Varianten gleich und
stammen vom Steuerbefehl des Editors während der Messung, nicht vom Spiel.

## Aufbau

Szene `Core/IndustryScenario` (dieselbe wie QA-010, per Reflexion im Editor gestartet): 11 Rastergebäude, sechs Großroboter,
Flächenräumer, Präzisionsroboter, Ketten mit Masten und Trichtern, 12 Drohnen, Schaufelradbagger. Abweichungen der Szene
wie in QA-010, dazu ein Pufferlager ohne Platz (`place.siteEdge`) und eine nicht verbundene Kette (`place.tooFar`), in beiden
Varianten gleich.

- **Nachher:** alle neuen Modelle (Gebäude, Strahlgeräte, Fahrzeuge, Drohne, Roboterkiste) mit ihren Bewegungstabellen.
- **Vorher:** dieselbe Szene, dieselbe Codebasis, aber die 24 alten FBX-Dateien vorübergehend wieder eingesetzt
  (aus der Sicherung vor dem Austausch). Teile, die das alte Modell nicht hat, überspringt `PartMotion`; die Roboterkiste
  bleibt das neue Modell (vorher gab es keins). Danach wurden die neuen Dateien per `git checkout` zurückgeholt.

Ansichten: **weit** (Kamera 45 m über und 55 m neben der Gebäudemitte, ganze Grube im Bild, Gebäude meist in den fernen
Detailstufen) und **nah** (16 m vor der Werkstatt, Hangar im Vordergrund, Spieler 12 m vor der Werkstatt, alle bewegten Teile
in Reichweite).

## Ergebnis

| Ansicht | Variante | Lauf | Frames | Mittel | Median | P95 | P99 |
| --- | --- | --- | --- | --- | --- | --- | --- |
| weit | vorher | 1 | 2 628 | 7,86 ms | 7,06 | 8,32 | 29,49 |
| weit | vorher | 2 | 2 649 | 7,79 ms | 7,20 | 8,32 | 29,47 |
| weit | nachher | 1 | 2 597 | 7,96 ms | 7,25 | 8,50 | 30,28 |
| weit | nachher | 2 | 2 514 | 8,22 ms | 7,31 | 9,37 | 30,26 |
| nah | vorher | 1 | 2 158 | 9,27 ms | 9,18 | 9,48 | 9,73 |
| nah | vorher | 2 | 2 177 | 9,49 ms | 9,10 | 9,44 | 9,67 |
| nah | nachher | 1 | 2 290 | 9,03 ms | 8,58 | 9,23 | 14,08 |
| nah | nachher | 2 | 2 316 | 8,92 ms | 8,55 | 9,02 | 10,15 |

- **Weit:** nachher im Mittel 0,1–0,4 ms und im P95 0,2–1,0 ms langsamer. Die beiden Nachher-Läufe streuen selbst um
  0,9 ms im P95; die Kamera stand vorher wegen anders benannter Ankerpunkte rund 7 m versetzt (Mitte aus den Gebäudeobjekten).
- **Nah:** nachher nicht langsamer (Mittel 8,9–9,0 statt 9,3–9,5 ms). Die Detailstufen und die Entfernungsdrossel der
  Bewegung halten die neuen Modelle im Rahmen.
- Keine Detailstufe wurde gesenkt; eine messbare Verschlechterung, die das verlangt hätte, zeigt sich in diesen Läufen nicht.

## Bilder

| Datei | Zeigt |
| --- | --- |
| `QA-015/hof_nah_vorher.jpg` | Nahansicht mit den alten Modellen (Werkstatt-Quader, alter Hangar) |
| `QA-015/hof_nah_nachher.jpg` | Gleiche Ansicht mit den neuen Modellen (Werkstatt mit Fensterfront und Rolltor, Hangar mit Landeplatz) |
| `QA-015/hof_weit_nachher.jpg` | Weitansicht der Grube mit den neuen Modellen (direkt nach dem Aufbau) |

## Nicht gemessen

Windows-Build (`-ph-benchmark-industrie`), Allokationen je Frame (nur im Development-Build zählbar), Wasserpumpen (in der
Szene gibt es kein Wasser), Fahrzeuge in Fahrt, Koop-Gast.
