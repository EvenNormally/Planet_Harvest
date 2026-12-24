# Geologie · Schichten, Härte und Sackgassen-Prüfung

Stand 03.12.2026, Freigaben und Sackgassen-Prüfung 24.12.2026 (12 Stufen). Grundlage: Plan „Gameplay, Abbau und Progression“, Abschnitt 3.1.
Kennzeichnung wie in `PROGRESSION.md`: **[Code]** · **[gemessen]** · **[Sim]** · **[Ziel]**.

Code: `Assets/_Game/Planets/Strata.cs` (`StrataProfile`, `StrataMap`), `Assets/_Game/Mining/MiningAccess.cs`
(`Clearance`, `CellGate`, `Access`). Tests: `Tests/EditMode/StrataTests.cs`, `MiningAccessTests.cs`,
`ProgressionBalanceTests.NoDeadEndBeforeHardnessGates`, `MirroredHardnessPathsKeepTheHardFloors`.

## 1. Schichten

Die Schicht einer Zelle hängt nur an ihrer radialen Tiefe unter der **ursprünglichen** Oberfläche und am Abstand vom
Kern, nie am Abbauzustand. Seit Generator 8 sind Herz und Kernschale größer (#200); ältere Welten werden abgelehnt [Code].

| Schicht | Härte | Lokale Tiefe [Code] | Anteil r 340 [Sim] | Anteil r 120 [Sim] | Typische Materialien [Code] |
|---|---|---|---|---|---|
| S1 Lockerboden (`Topsoil`) | H1 | 0–4 m | 3,5 % (5,7 Mio m³) | 9,7 % | Erde bis ≈ 2,5–3 m, Stein, Kupfer ab 2,5 m, Ausbisse Kupfer/Eisen/Quarz |
| S2 Sedimentfels (`Sediment`) | H2 | 4–13 m | 7,5 % (12,4 Mio m³) | 19,4 % | Kupfer, Quarz, Eisen ab 7 m, Quarz an Galeriewänden ab 4 m, Decke der Kristallhöhle |
| S3 Basalt (`Basalt`) | H3 | 13–40 m | 20,3 % (33,4 Mio m³) | 41,3 % | Eisen doppelt häufig ab 13 m, Titan ab 28 m, Kristallkavernen |
| S4 Tiefengestein (`Deep`) | H4 | 40 m bis Kernschale | 68,1 % (112,1 Mio m³) [Rechnung] | 29,3 % | Gold ab 42 m, Alien-Legierung ab 55 m, Höhlensysteme 40–90 m, Dome 100–220 m |
| K Kernschale (`CoreShell`) | H5 | r < 61 m bei r 340 | 0,56 % (0,92 Mio m³) [Rechnung] | 0,28 % | Kernmaterial |
| Herz (`Heart`) | – | r < min(20 m, 0,6 · Kernradius) | – | – | nie abbaubar |

- Grenzen [Code `StrataProfile.For`]: ab r ≈ 120 m absolut 4 / 13 / 40 m, darunter 4 % / 13 % / 40 % der Krustendicke
  (Radius minus Kernradius). Kernradius = max(6,5 m, 0,15 · R, R − 279 m), Herz = min(20 m, 0,6 · Kernradius) [Code
  `EarthPlanetField.CoreRadiusFor`/`HeartRadiusFor`].
- Tiefenbänder der Erze [Code `EarthPlanetField`]: `TitaniumDepth` 28 m, `GoldDepth` 42 m, `AlienDepth` 55 m,
  Erzklumpen ab `oreDepth` 7 m, Felszone ab 13 m, Kristallhöhle Mitte 15 m, Radius 4,6 m.
- Ausbisse an der Basis [Code `CoastWorldGenerator`]: vier Adern 1,3 m unter der Oberfläche (zweimal Kupfer, Eisen,
  Quarz), dazu Kupfer, Quarz und Eisen in der Landegalerie. Damit sind die Erze der Stufe 2 ohne H2 erreichbar.
- Ertrag bleibt 1 m³ je Zelle. Anzeige [Ziel]: „Basalt · Härte 3 · Eisen“, gesperrt „… · benötigt: Plasmabohrer“.

## 2. Härte, spröder Fels und Untergrenzen

- Härteklasse = Zahlenwert der Schicht (S1 = 1 … K = 5) [Code `StrataMap.Hardness`].
- Jedes Werkzeug, Fahrzeug und jede Maschine hat eine Freigabe `Clearance` mit zwei Grenzen: allgemein und für
  **spröden Fels** [Code]. Spröde sind Stein, Quarz, Kristall und Regolith (die Materialien, die die Resonanzgabel
  mit voller Reichweite schneidet, `AlienToolRules.ResonanceShare`). Gold und Alien-Legierung sind **nicht** spröde:
  Die H4-Stufe der Resonanzgabel öffnet deshalb Tiefengestein, aber nicht die Gold- und Alien-Zellen darin.
- Harte Untergrenzen unabhängig vom Preis [Code, seit 24.12.2026]: H3 frühestens ab Stufe 7, H4 ab 8, H5 ab 10 (vorher 5 / 9 / 13).
  Die Spiegeltabelle `ProgressionBalance.HardnessPaths` hält sie ein (`MirroredHardnessPathsKeepTheHardFloors`).
- Billigste Freigabe je Klasse [Code]: H2 Dynamit 12 Cr je Stange (ab 4), Laserpickel 180 Cr (ab 2) oder Handbohrer bis Stufe 3 255 Cr
  (ab 1); H3 Laserpickel bis Stufe 3 1 000 Cr (ab 7); H4 spröde Resonanzgabel bis Stufe 3 7 000 Cr (ab 8), H4 für Erz Plasmabohrer bis
  Stufe 3 7 800 Cr (ab 8); H5 Singularität bis Stufe 1 42 000 Cr (ab 10) oder Riesenbohrer bis Stufe 4 28 500 Cr (ab 11).

## 3. Eine Prüfung für alle Abbaupfade

`CellGate.Check(zelle)` ist die eine Regel vor jedem Entfernen [Code `MiningAccess.cs`], in dieser Reihenfolge:

1. Luft oder schon abgebaut → nichts zu tun,
2. Planetenherz → versiegelt,
3. Schutz (Fundamente, Elevator-Abstand, Arbeitsbereiche) → geschützt,
4. Härte der Schicht gegen die Freigabe des Werkzeugs (spröder Fels mit eigener Grenze) → zu hart.

Ein Schnitt über eine Schichtgrenze entfernt nur die erlaubten Zellen. `CellGate.Survey` prüft ganze Quader vorab
(alles erlaubt → keine Zellprüfung, alles gesperrt → Auftrag wird nicht eingereiht).

Gilt für [Ziel]: Handwerkzeuge, Dauersaugen, Alien-Formen, Nanit-Schwarm, Singularität, Dynamit, Fahrzeuge und Roboter.
Ausgenommen sind nur Systempfade: Plattform-Absenkung, Replikation, Entwicklermodus. Welche Pfade die Prüfung schon
benutzen, gehört nicht zu diesem Dokument; die Verdrahtung liegt bei den Fachagenten und der zentralen Sitzung
(`LayerRuleForAllPaths` laut Plan Abschnitt 6).

## 4. Sackgassen-Prüfung

Regel: Für jede Stufe ist jedes verlangte Material mit den bis dahin kaufbaren Freigaben erreichbar, und der
billigste Pflichtweg (Werkzeug oder Fahrzeug samt Stufen bis zur nötigen Härte) kostet höchstens 70 % des bis dahin
sicher verdienten Vertragsbodens. Test: `ProgressionBalanceTests.NoDeadEndBeforeHardnessGates`.

Die Schicht eines Materials ist die tiefere aus der Plantabelle (Abschnitt 1) und einer Stichprobe des echten Felds
(`ShippedWorld`: gesetzte Adern, 600 Säulen bis 95 m, Schalen um die Kristallhöhlen, Punkte in der Kernschale). Eine
Stichprobe kann eine flache Fundstelle verpassen, nie eine erfinden; sie ist deshalb eine obere Schranke. Der Test
prüft zusätzlich die Summe aller Pflichtwege bis zum jeweiligen Auftrag.

Tabelle mit den Schichten der Plantabelle [Code, am 24.12.2026 ausgegeben]. „Boden“ ist der Vertragsboden vor der Stufe:

| # | Stufe | Material (flachste Schicht) | Härte | billigster Weg (ab Stufe) | Kosten Cr | Boden Cr | 70 % |
|---|---|---|---|---|---|---|---|
| 1 | Landevertrag | Erde S1, Stein S1 | H1 | Handbohrer (Start) | 0 | 0 | 0 |
| 2 | Werkzeugschmiede | Stein, Kupfer S1, Eisen S1 (Ausbiss) | H1 | Handbohrer | 0 | 60 | 42 |
| 3 | Absaugtechnik | Erde, Stein, Kupfer | H1 | Handbohrer | 0 | 1 785 | 1 249 |
| 4 | Werkstatthalle | Eisen, Kupfer, Quarz S1 | H1 | Handbohrer | 0 | 4 775 | 3 342 |
| 5 | Erste Ebbe | Wasser (Pumpe), Eisen | H1 | Handbohrer | 0 | 9 281 | 6 496 |
| 6 | Roboterwerk | Eisen, Kupfer, Quarz, Biomasse (Ernte) | H1 | Handbohrer | 0 | 13 706 | 9 594 |
| 7 | Kristallresonator | Kristall S2, Quarz, Kupfer | H2 | Dynamit (4) | 12 | 25 083 | 17 558 |
| 8 | Tagebauwerk | Titan S3, Eisen, Kupfer | H3 | Laserpickel St. 3 (7) | 1 000 | 44 084 | 30 858 |
| 9 | Große Ebbe | Wasser, Titan S3 | H3 | Laserpickel St. 3 | 1 000 | 120 734 | 84 513 |
| 10 | Legierungsschmelze | Alien-Legierung S4, Gold S4, Titan S3 | H4 (nicht spröde) | Plasmabohrer St. 3 (8) | 7 800 | 151 934 | 106 353 |
| 11 | Trockenes Meer | Wasser | – | – | 0 | 291 734 | 204 213 |
| 12 | Kernbohrung | Stein, Erde, Kern K, Gold S4 | H5 | Riesenbohrer St. 4 (11) | 28 500 | 334 234 | 233 963 |

Alle Pflichtwege zusammen: 12 + 1 000 + 7 800 + 28 500 ≈ 37 300 Cr gegen 233 963 Cr. In der Praxis reicht S1 bei Eisen nur für Stufe 2:
Die Menge in H1 ist klein, ab Stufe 4 braucht man H2 (Zählung in `PROGRESSION.md` §8). S1 bleibt immer abbaubar und
verkäuflich.

## 5. Offen

- Schichtfarbe im Terrain-Shader und HUD-Texte sind [Ziel].
