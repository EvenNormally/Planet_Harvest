# QA-020 · Logistiknetz mit 1 024 Masten

Branch `feature/logistiknetz`, 21.12.2026, Phase 4. Vergleich vor und nach dem Umbau von Darstellung, Bodenwacht und Koop-Abgleich.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Apple M4), Editorfenster im Hintergrund, je Zeile ein Lauf.
- `NetworkLoadPlayTests`: 64 Strecken mit je 16 Masten Mk III sternförmig um den Lift, vier Materialien, alle Trichter ständig voll,
  Ziele nehmen alles ab. 12 s Anlauf, 4 s Messung.

## Bildzeit

| Szenario | Bild vorher | Bild nachher | P95 vorher | P95 nachher | Netz vorher | Netz nachher | Spitze nachher |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Leeres Netz | 5,00 ms | 5,12 ms | 5,44 | 5,69 | 0,012 ms | 0,015 ms | 0,03 ms |
| 1 024 Masten, Blick vom Boden | 14,71 ms | 7,65 ms | 15,57 | 8,61 | 6,101 ms | 0,807 ms | 1,08 ms |
| 1 024 Masten, Blick von oben | 18,62 ms | 10,34 ms | 19,07 | 10,53 | 3,842 ms | 0,562 ms | 0,81 ms |

Allokationen je Bild: 0 in allen Läufen. Vom Boden werden weniger Frachtstücke gezeichnet als vorher (1 364 statt 3 936), weil
Strecken außerhalb des Bildes jetzt wegfallen.

## Koop

| Größe | Ziel | Gemessen |
| --- | --- | --- |
| Laufender Strahlinhalt je Gast, 1 024 Masten | ≤ 40 KB/s | 10,8 KB/s |
| Aufbau des Netzes im Beitrittspaket (JSON) | ≤ 400 KB | 129 KB |
| Laufender Strahlinhalt je Gast, Testwelt mit 42 Ketten | – | 1,2 KB/s |

Der Gast ist die Gast-Probe über TCP im selben Prozess. Der gesamte Verkehr der Testwelt sank von 374 KB/s (QA-019, unter Volllast)
auf rund 190 KB/s; die beiden Werte stammen aus verschiedenen Szenarien und sind nur grob vergleichbar.

## Erhaltung

80 Masten entfernt und 69 Abzweige gesetzt, zufällig, bei vierfacher Zeit und vollen Trichtern: Eingefüllt = in Strecken + entnommen +
abgeliefert, auf den Kubikzentimeter, nach je 20 Schritten geprüft.

## Einordnung

- Das Ziel aus Kapitel 13 (0,40 ms im Mittel, Spitze 2,0 ms, P95 höchstens 0,5 ms über Grundlast) gilt für Windows-Release. Im Editor
  liegt das Mittel bei 0,56 bis 0,81 ms, also **darüber**; die Spitze hält das Ziel. Das P95 des ganzen Bildes liegt im Editor rund
  3 bis 5 ms über dem leeren Netz: Das ist überwiegend Zeichenlast von Strahlen, Fracht und Masten, nicht Rechenzeit des Netzes.
- Ob das Ziel auf der Referenzmaschine erreicht wird, ist damit **offen**. Die Grenze 1 024 bleibt trotzdem stehen; sie steht nur in
  `BeamSettings` und lässt sich auf 512 senken, solange kein Spielstand mehr Masten hat.

## Nicht gemessen

Windows-Release, zweite echte Spielinstanz, Größe des gepackten Spielstands, Knotenmasten in großer Zahl im Bild, 200 Geräte zugleich.
