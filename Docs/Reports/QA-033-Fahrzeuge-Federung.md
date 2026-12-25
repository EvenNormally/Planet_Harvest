# QA-033 · Fahrzeuge mit Federung

Branch `feature/fahrzeug-federung`, 25.12.2026. Entscheidungen `ENTSCHEIDUNGEN.md` #526–#530. Vorgänger: QA-031.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Apple M4). **Je Zustand ein Lauf**; die Läufe mit echter Bildrate schwanken von
  Lauf zu Lauf (siehe unten).
- `VehicleSmoothnessPlayTests`, drei Strecken am Landeplatz:
  - **Gerade und Kurve** (`Smo01`, fester Bildtakt 60): 6 s geradeaus, 4 s Kurve. Sieben Fahrzeuge, neu mit Leviathan.
  - **Absatz** (`Smo02`, fester Bildtakt 60): ein Graben quer zur Fahrt, eine Zelle tief, 3 m lang, 11 m breit, 8 m voraus. Sechs
    Fahrzeuge mit Bodenkontakt.
  - **Echte Bildrate** (`Smo03`, Ziel 60 Bilder, ungleiche Bildzeiten, längstes Bild 26–31 ms): nur Messung, keine Grenzen.
- Gemessen wird am **Ende des Bildes** (nach der Federung), je Bild die Lage der Kamera und die des gefederten Körpers. Die Reihen
  je Bild liegen in `Logs/smooth-<Fahrzeug>-ride|step|real.csv`.
- „Vorher“: alter Code und alte Modelle mit dem neuen Messtest. „Nachher“: Endstand dieses Branchs.

## Kennzahlen

Zweite Differenz der Lage je Bild, also die Beschleunigung, die das Auge sieht. Angegeben ist immer **quadratisches Mittel / größter
Wert**. „Auf/ab“ in m/s² entlang „oben“, „Nicken“ in °/s² (Änderung der Drehrate um die Querachse).

## Gerade (fester Bildtakt)

| Fahrzeug | Stand | Kamera auf/ab | Körper auf/ab | Körper Nicken |
| --- | --- | --- | --- | --- |
| Hoverbike | vorher | 7,3 / 51,7 | 7,3 / 51,9 | 133 / 1.216 |
| | nachher | 7,0 / 31,9 | 7,0 / 31,8 | 27 / 235 |
| Hoverhauler | vorher | 8,0 / 43,1 | 8,0 / 43,0 | 61 / 410 |
| | nachher | 8,0 / 39,0 | 8,0 / 38,7 | 18 / 183 |
| Driftsammler | vorher | 0,3 / 0,7 | 0,3 / 0,9 | 22 / 181 |
| | nachher | 0,3 / 0,6 | 0,3 / 0,7 | 19 / 188 |
| Riesenbohrer | vorher | 8,9 / 78,7 | 9,2 / 77,9 | 95 / 453 |
| | nachher | 4,2 / 40,6 | 4,7 / 39,9 | 60 / 301 |
| Schaufelradbagger | vorher | 3,2 / 9,4 | 2,4 / 8,5 | 71 / 332 |
| | nachher | 1,5 / 6,0 | 1,0 / 1,9 | 57 / 271 |
| Kristallkrabbler | vorher | 3,0 / 10,5 | 27,9 / 91,7 | 265 / 787 |
| | nachher | 1,8 / 5,3 | 12,6 / 44,8 | 153 / 611 |
| Leviathan | nachher | 0,7 / 1,5 | 0,4 / 0,8 | 2 / 3 |

Für den Leviathan gibt es auf dieser Strecke keinen Vorher-Lauf (er kam erst mit diesem Test dazu); der Vergleich steht bei „Echte
Bildrate“.

**Kurve:** Krabbler Körper auf/ab 55,5 / 81,1 → 18,3 / 34,0, Nicken 506 / 729 → 208 / 371. Riesenbohrer Nicken 31 / 321 → 14 / 54,
Bagger 59 / 199 → 13 / 31. Driftsammler unverändert (Kamera auf/ab 11,6 / 52,7 → 12,5 / 53,4; er steigt in der Kurve über eine
Kuppe).

## Absatz (fester Bildtakt)

| Fahrzeug | Stand | Kamera auf/ab | Körper auf/ab | Körper Nicken |
| --- | --- | --- | --- | --- |
| Hoverbike | vorher | 4,9 / 31,0 | 5,0 / 30,6 | 106 / 1.355 |
| | nachher | 4,6 / 26,8 | 4,6 / 27,1 | 30 / 246 |
| Hoverhauler | vorher | 7,1 / 49,8 | 7,1 / 50,1 | 62 / 823 |
| | nachher | 7,8 / 47,5 | 7,8 / 47,2 | 52 / 440 |
| Driftsammler | vorher | 3,8 / 22,3 | 3,8 / 22,3 | 157 / 2.275 |
| | nachher | 3,8 / 18,4 | 3,8 / 18,8 | 50 / 283 |
| Riesenbohrer | vorher | 8,3 / 81,6 | 9,3 / 81,3 | 154 / 837 |
| | nachher | 4,1 / 41,9 | 4,8 / 30,8 | 84 / 515 |
| Schaufelradbagger | vorher | 6,2 / 43,2 | 4,9 / 42,8 | 95 / 695 |
| | nachher | 2,9 / 25,3 | 1,5 / 11,7 | 89 / 579 |
| Kristallkrabbler | vorher | 2,5 / 8,6 | 24,1 / 38,7 | 228 / 468 |
| | nachher | 2,0 / 6,3 | 9,6 / 16,9 | 120 / 270 |

## Echte Bildrate

| Fahrzeug | Stand | Kamera auf/ab | Körper auf/ab | Körper Nicken |
| --- | --- | --- | --- | --- |
| Hoverbike | vorher | 6,9 / 33,3 | 6,9 / 32,9 | 179 / 1.461 |
| | nachher | 7,2 / 34,9 | 7,2 / 35,0 | 133 / 977 |
| Hoverhauler | vorher | 8,3 / 53,4 | 8,3 / 52,9 | 95 / 904 |
| | nachher | 8,2 / 39,7 | 8,2 / 39,6 | 78 / 649 |
| Driftsammler | vorher | 0,3 / 0,9 | 0,4 / 1,3 | 101 / 1.057 |
| | nachher | 0,3 / 0,9 | 0,4 / 1,0 | 122 / 922 |
| Riesenbohrer | vorher | 6,9 / 58,2 | 7,4 / 59,4 | 201 / 1.736 |
| | nachher | 4,0 / 28,1 | 4,5 / 26,8 | 271 / 2.002 |
| Schaufelradbagger | vorher | 3,2 / 9,4 | 2,4 / 6,8 | 134 / 885 |
| | nachher | 3,1 / 16,8 | 1,1 / 2,9 | 148 / 1.060 |
| Kristallkrabbler | vorher | 2,5 / 10,1 | 26,6 / 76,5 | 334 / 1.282 |
| | nachher | 1,7 / 6,2 | 12,2 / 47,5 | 284 / 1.194 |
| Leviathan | vorher | 0,7 / 1,6 | 0,4 / 1,0 | 60 / 398 |
| | nachher | 0,7 / 1,8 | 0,4 / 0,9 | 71 / 490 |

Ein zweiter Nachher-Lauf (für die Kostenmessung unten) zeigt die Streuung: Riesenbohrer Kamera 3,7 / 17,9 und Nicken 237 / 1.925,
Hoverbike Nicken 102 / 544, Bagger Kamera 3,4 / 16,3 und Nicken 146 / 834, Leviathan Nicken 23 / 195.

## Was die Zahlen sagen

- **Schwere Fahrzeuge:** Was an der Kamera ankommt, ist auf der Geraden und über dem Absatz rund halbiert (Riesenbohrer 8,9 → 4,2,
  Bagger 3,2 → 1,5 und 6,2 → 2,9 m/s² im Mittel), die größten Stöße ebenso. Der Körper des Baggers bewegt sich kaum noch auf und
  ab (2,4 → 1,0).
- **Krabbler:** Der Rumpf schüttelte im Schritt; jetzt ist er um mehr als die Hälfte ruhiger (27,9 → 12,6 m/s²), in der Kurve um
  zwei Drittel. Er bleibt das unruhigste Fahrzeug: Der Rumpf wippt mit jedem Schritt, das ist seine Gangart.
- **Hover-Fahrzeuge:** Der Körper nickt auf der Geraden nur noch ein Fünftel bis ein Drittel so stark (Hoverbike 133 → 27 °/s²).
  **Das Mittel auf/ab an der Kamera ist praktisch gleich geblieben** (7,3 → 7,0 und 8,0 → 8,0). Die Reihe je Bild zeigt, warum: Es
  besteht aus einem echten Sprung über einen Felsen (rund 1 m hoch und zurück in 0,5 s) und zwei Zusammenstößen mit Bäumen (9,5 →
  4,4 m/s in ein bis zwei Bildern). Ohne diese drei Ereignisse läge das Mittel bei 4,5 m/s². Ein hochfrequentes Zittern gibt es
  nicht (0,6 Richtungswechsel je Sekunde). Die Federung kann einen Sprung und einen Aufprall nicht wegnehmen; Schwebefahrzeuge
  müssen um Bäume herumfahren.
- **Echte Bildrate, Nicken des Körpers:** Bei Riesenbohrer, Bagger, Driftsammler und Leviathan ist das Nicken des Körpers in diesem
  Lauf **nicht besser, teils schlechter** als vorher (Riesenbohrer 201 → 271 bzw. 237 °/s²). Die Kamera schwerer Fahrzeuge nickt
  nicht mit (0 / 0), man sieht es am Modell, nicht am Bild. Die Werte liegen in der Streuung zwischen zwei Läufen; eine Verbesserung
  ist hier nicht belegt.
- **Bagger, echte Bildrate:** Der größte Wert auf/ab an der Kamera ist höher als vorher (9,4 → 16,8 bzw. 16,3 m/s²), das Mittel
  gleich. Ursache nicht untersucht.
- **Hoverhauler über dem Absatz:** Mittel auf/ab an der Kamera etwas höher (7,1 → 7,8), größter Wert etwas niedriger.

## Zwei Funde aus den Reihen je Bild

1. **Krabbler in der Kurve:** Er lief gegen ein Hindernis und stand in einem Bild (seitlich 301 m/s²), danach Stop-and-go. Schwere
   Fahrzeuge bremsen jetzt vor einem Hindernis im Bremsweg (`HeavyControl.Approach`): 301 → 39 bzw. 56 m/s² (zwei Läufe).
2. **Bagger im Graben:** Er sackte 0,6 m in den 3 m langen Graben und kehrte am Grund in zwei Bildern um (59–63 m/s²). Eine lange
   Maschine fällt jetzt nicht mehr, solange fast ihre ganze Standfläche vor und hinter der Mitte Boden hat
   (`HeavyControl.SpanShare`): Kamera 6,2 / 43,2 → 2,9 / 25,3. Über einem Krater in ihrer Größe sinkt sie wie bisher
   (Testwelt-Station 27).

## Kosten

- **Rechenzeit der Federung selbst** (Bodenproben, Federn, Federbeine; `ProfilerMarker` `PH.Suspension`, je Bild über die Fahrt mit
  echter Bildrate): im Mittel 0,010–0,021 ms, größter Wert 0,032 ms (Riesenbohrer und Bagger am oberen Ende, Leviathan 0).
- **Mehr Teile zu zeichnen:** Riesenbohrer 78 → 140 Teile, Bagger 16 Renderer mehr, dazu Federbeine an den anderen. **Die Bildzeit
  dafür ist nicht gemessen:** `FrameBenchmark` braucht einen Player-Build, den es auf diesem Rechner nicht gibt.
- Dreiecke: Budgets um höchstens 8 % erhöht (#530), der Bagger bleibt im alten Budget.

## Grenzen der Messung

- Ein Lauf je Zustand, eine Strecke, ein Rechner, Editor statt Build.
- Die Federung ist nur Anzeige: Fahrphysik, Abbau und Buchung sind dieselben. Gemessen ist, was Kamera und Modell zeigen.
- Koop: Die Glättung für Gäste (#529) ist nur gerechnet (`PoseBufferTests`), nicht mit zwei Rechnern gemessen.
- Ob die Fahrt sich „gut anfühlt“, sagt keine dieser Zahlen. Sie sagen, wie viel Stoß am Auge ankommt.
