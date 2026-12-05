# QA-012 · Schwebeknoten Mk IV: Strahlnetz-Zeit und Allokationen mit 64 Knoten

Datum 05.12.2026 · Branch `feature/schwebeknoten` (Basis `feature/bugfixes-schwebestrahl` `40e2553`) · Unity-Editor
6000.3.28f1 im Play Mode (Testläufer, kein Build) · AMD Ryzen 7 3700X, NVIDIA GeForce RTX 3070 · Szene
`PlanetHarvest_Earth` (Küstenwelt r 340 m).

Messfall: `HoverNodePlayTests.SixtyFourHoverNodesStayWithinOneMillisecondWithoutAllocations` (Kategorie `Profiling`).
Acht Ketten mit je acht Mk-IV-Knoten (Schwebetrichter + sieben Schwebemasten, Anker 2–8 m über dem Generator-Boden,
40–124 m vom Elevator in acht Richtungen), als Netz eingespielt. Eine Kette schließt nur an einem Port, deshalb
kommt das Layout wie aus einem Spielstand. Alle Trichter werden 60 Frames lang gefüllt, danach werden 240 Frames
gemessen: `BeamNetwork.LastFrameMs` (Update + FixedUpdate des Netzes, `FrameMeter`) und `LastFrameAllocations`.

**Ein Lauf**, im Editor. Werte aus dem Testlog: `QA-012 hover nodes: 64 nodes, mean 0,213 ms, max 0,423 ms,
allocations 0 over 240 frames`.

## Ergebnis

| Wert | gemessen | Ziel (Auftrag) |
|---|---|---|
| Knoten (schwebend) | 64 | 64 |
| Strahlnetz-Zeit je Frame, Mittel | **0,213 ms** | ≤ 1 ms |
| Strahlnetz-Zeit je Frame, Maximum | 0,423 ms | – |
| Allokationen des Strahlnetzes (240 Frames) | **0 B** | 0 |

- Schwebende Knoten verlassen die Absinkprüfung in `FixedTick` sofort (`BeamTiers.Hovers`), also keine Bodenstrahlen
  für sie. Der Rest der Zeit sind Kettentakt, Animation (Ringe, Kerne) und Paketanzeige wie bei stehenden Knoten.
- Durchsatz einer Mk-IV-Kette in den Stein-Port (Trichter dauernd voll, 40 s): **4 800 m³/min**, Engpass „Abschnitt“
  am Trichter, also die Stufe selbst (`HoverNodePlayTests.AMkFourChainCarries…`, Log `HoverNodePlayTests: Mk IV chain
  4800 m³/min`).

## Belegbild

`Docs/Reports/QA-012/Schwebeknoten_MkIV.jpg`: Schwebeknoten 8 m über dem Boden neben einem Schwebetrichter, Kette zum
nächsten Port. Aufgenommen im Test `AHoverNodeIsBuiltInTheAir…` über `GameDriver.Evidence`, solange `Temp/ph-evidence`
existiert (ENTSCHEIDUNGEN #186 d). Unity MCP war in dieser Sitzung nicht erreichbar; das Bild stammt deshalb aus dem
Test statt aus einer Aufnahme über MCP.

## Nicht gemessen

- Kein Windows-Build und keine Bildrate des ganzen Spiels mit 64 Schwebeknoten; gemessen ist nur das Strahlnetz im
  Editor. Ein Lauf im Release-Build (wie QA-010) steht aus.
- Die Messung hat kein Gegenstück mit 64 stehenden Knoten im selben Lauf.
