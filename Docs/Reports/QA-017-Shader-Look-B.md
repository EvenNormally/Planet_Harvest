# QA-017 · Shader-Look „Variante B“ und abgenutztes Metall: Bildzeit

Branch `feature/stahlflut`, Stand 21.12.2026, nichts committet. Entscheidungen #272–#278.

## Bedingungen

- **Gerät:** Unity-Editor 6000.3.28f1 im Play Mode auf macOS, Apple M4, Metal, Qualität „PC“.
- **Messung:** `VisualCompareRunner.MeasureFrames(8)`, je Lauf 8 Sekunden. Die Szene enthält die Testgrube aus
  `ShaderLookShots.Dig` und die Technikreihe aus `ShaderLookShots.Exhibit`.
- **Auflösung:** Das Game-View-Fenster war **693 × 390 Pixel** groß, nicht 1920 × 1080 wie bei QA-016. Die Werte sind
  deshalb nur untereinander vergleichbar. Bei 1080p kosten die Vollbild-Linienpässe und das Raster mehr; diese
  Auflösung wurde nicht gemessen.
- **Was die Stufen schalten:** „vorher“ schaltet Geländekonturen, Punktraster und Tusche ab. Das abgenutzte Metall bleibt
  dabei an, weil `FieldFinishWorn` den Technikmodellen schon beim Erzeugen zugewiesen wird. Die Kosten des Materials
  allein sind daher **nicht** gemessen. „ohne_verschleiss“ setzt nur die Mengen auf 0 (Abnutzung, Rost, Kratzer, Relief,
  Rauheit); der Shaderzweig läuft weiter.
- **Nicht in den Tabellen:** Das Maximum jedes Laufs (ca. 0,7–1,3 s) ist der Ruckler des Messaufrufs selbst.
- **Nicht gemessen:** Ein Windows-Build wurde nicht gemessen.

## Vor dem Elevator (Ansicht `technik`)

Im Bild: Werkstatt, Depot, Kugeltank, Bohrroboter, Schwebetransporter, Traktormast, Raupenbagger, Space Elevator.
Die Läufe stehen in der Reihenfolge, in der sie gemessen wurden.

| Lauf | Stufe | Frames | Mittel | Median | P95 | P99 |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | vorher (ohne Konturen, Raster, Tusche) | 1588 | 5,51 ms | 4,87 ms | 5,81 ms | 6,94 ms |
| 2 | nachher (Variante B) | 1366 | 6,35 ms | 5,81 ms | 6,37 ms | 7,21 ms |
| 3 | ohne Tusche | 1434 | 6,05 ms | 5,53 ms | 5,99 ms | 6,42 ms |
| 4 | ohne Verschleißmengen | 1363 | 6,36 ms | 5,83 ms | 6,50 ms | 7,15 ms |
| 5 | vorher | 1613 | 5,40 ms | 4,85 ms | 5,71 ms | 6,11 ms |
| 6 | nachher (Variante B) | 1413 | 6,15 ms | 5,63 ms | 6,12 ms | 6,94 ms |

## Am Rand der Testgrube (Ansicht `grube`)

| Lauf | Stufe | Frames | Mittel | Median | P95 | P99 |
| --- | --- | --- | --- | --- | --- | --- |
| 7 | vorher | 1614 | 5,75 ms | 4,79 ms | 5,81 ms | 8,52 ms |
| 8 | nachher (Variante B) | 1586 | 5,47 ms | 4,98 ms | 5,50 ms | 6,16 ms |
| 9 | vorher | 1662 | 5,21 ms | 4,76 ms | 5,11 ms | 5,89 ms |
| 10 | nachher (Variante B) | 1624 | 5,34 ms | 4,93 ms | 5,44 ms | 6,10 ms |

## Ergebnis

**Vor dem Elevator** kostet Variante B im Median rund **0,8–0,9 ms** je Bild (4,85–4,87 → 5,63–5,81 ms).

- Davon entfallen etwa **0,2–0,3 ms** auf die Technikkonturen: Lauf 3 gegen die Läufe 2 und 6.
- Der Rest kommt aus den Geländekonturen und dem dreistufigen Raster.
- Diese Ansicht ist der ungünstigste Fall: viel Technik im Bild, also eine volle Technikmaske, Normalentextur und viele
  Knickproben.

**An der Grube** steigt der Median um **0,15–0,2 ms** (4,76–4,79 → 4,93–4,98 ms). Im Bild ist dort nur der Handbohrer
als Technik zu sehen.

**Verschleißmengen** auf 0 ändern nichts (Lauf 4 gegen Lauf 2), wie zu erwarten: Es wird derselbe Code ausgeführt.

**Allokationen:** keine je Bild.

- Beide Masken sind RenderGraph-Texturen.
- Die Farbtabelle (32³) und die Verschleißtextur (256²) werden einmal erzeugt. Die Tabelle wird nur bei geänderten
  Rollenfarben neu gefüllt.
- Die Technik teilt sich zwei Materialien (`IndustrialPalette.Worn`, `WornSmall`); es gibt keine Instanzen je Objekt.

## Offen

- Die Messung bei 1920 × 1080 fehlt, ebenso ein Windows-Build.
- Die Kosten des Verschleißmaterials sind nicht einzeln gemessen. Dafür wäre ein Schalter nötig, der `_PH_Wear.x` auf 0
  setzt.
