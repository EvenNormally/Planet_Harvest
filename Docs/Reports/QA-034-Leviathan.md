# QA-034 · Bildzeit des Leviathans

27.12.2026, macOS, Unity-Editor, Spielansicht 3840×2160, je 150 Bilder mit dem Unity-Profiler (Hauptthread), je Stand ein Lauf.
Die Messhilfe war vorübergehend und ist entfernt.

| Wert (ms) | vorher | nachher (#558) |
|---|---|---|
| Schwimmen: `PH.BuildPending`, schlechtestes Bild | 12,2 | 9,3 |
| Graben: `PH.Flush`, Mittel / schlechtestes Bild | 2,16 / 7,7 | 1,96 / 6,6 |
| Graben: `PH.BuildPending`, Mittel / schlechtestes Bild | 1,12 / 6,4 | 1,13 / 6,2 |
| Graben: ganzes Bild (`PlayerLoop`), Mittel / schlechtestes Bild | 18,85 / 63,8 | 17,54 / 63,8 |

## Woher die langen Bilder kommen

- **Rund 64 ms, wiederkehrend:** Davon sind 56–58 ms `WaitForLastPresentation`, also Warten auf die Bildausgabe. Sie treten auch im
  Stand ohne Graben auf (64,1 ms). Leviathan, Pflanzen oder Schatten abzuschalten änderte den Median nicht. Im Editor bei 4K gemessen;
  ob es im Build auch so ist, ist nicht geprüft.
- **Rund 90–150 ms, einmalig beim ersten Graben:** In der Profileraufnahme steckten 86,5 von 91,4 ms Skriptzeit in `Mono.JIT` unter
  `EventSystem.Update`: Code wird beim ersten Aufruf übersetzt. Nicht behoben.
- Das Graben selbst (`ExcavationScheduler`) kostet im Mittel 0,54 ms je Bild.

## Grenzen

Ein Lauf je Stand, die Unterschiede im Mittel liegen im Bereich der Streuung. Windows-Build nicht gemessen.
