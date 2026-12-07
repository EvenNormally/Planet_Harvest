# Geologie · Schichten, Härte und Sackgassen-Prüfung

Stand 03.12.2026, Branch `feature/gameplay-progression`. Grundlage: Plan „Gameplay, Abbau und Progression“, Abschnitt 3.1.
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
  Quarz), dazu Kupfer, Quarz und Eisen in der Landegalerie. Damit sind die Akt-1-Erze ohne H2 erreichbar.
- Ertrag bleibt 1 m³ je Zelle. Anzeige [Ziel]: „Basalt · Härte 3 · Eisen“, gesperrt „… · benötigt: Plasmabohrer“.

## 2. Härte, spröder Fels und Untergrenzen

- Härteklasse = Zahlenwert der Schicht (S1 = 1 … K = 5) [Code `StrataMap.Hardness`].
- Jedes Werkzeug, Fahrzeug und jede Maschine hat eine Freigabe `Clearance` mit zwei Grenzen: allgemein und für
  **spröden Fels** [Code]. Spröde sind Stein, Quarz, Kristall und Regolith (die Materialien, die die Resonanzgabel
  mit voller Reichweite schneidet, `AlienToolRules.ResonanceShare`). Gold und Alien-Legierung sind **nicht** spröde:
  Die H4-Stufe der Resonanzgabel öffnet deshalb Tiefengestein, aber nicht die Gold- und Alien-Zellen darin.
- Harte Untergrenzen unabhängig vom Preis [Ziel, Plan-Entscheidung 5]: H3 frühestens ab Auftrag 5, H4 ab 9, H5 ab 13.
  Die Spiegeltabelle `ProgressionBalance.HardnessPaths` hält sie ein (`MirroredHardnessPathsKeepTheHardFloors`).
- Billigste Freigabe je Klasse [Ziel, Preise aus Plan 3.3/3.4]: H2 Laserpickel 25 Cr (ab 0) bzw. Dynamit 12 Cr je Stange
  (ab 3); H3 Plasmabohrer 220 Cr (ab 5); H4 spröde Resonanzgabel bis Stufe 3 1 150 Cr (ab 9), H4 für Erz Plasmabohrer
  bis Stufe 3 1 370 Cr (ab 9); H5 Riesenbohrer bis Stufe 4 28 500 Cr (ab 13).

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

Regel: Für jeden Auftrag ist jedes verlangte Material mit den bis dahin kaufbaren Freigaben erreichbar, und der
billigste Pflichtweg (Werkzeug oder Fahrzeug samt Stufen bis zur nötigen Härte) kostet höchstens 70 % des bis dahin
sicher verdienten Vertragsbodens. Test: `ProgressionBalanceTests.NoDeadEndBeforeHardnessGates`.

Die Schicht eines Materials ist die tiefere aus der Plantabelle (Abschnitt 1) und einer Stichprobe des echten Felds
(`ShippedWorld`: gesetzte Adern, 600 Säulen bis 95 m, Schalen um die Kristallhöhlen, Punkte in der Kernschale). Eine
Stichprobe kann eine flache Fundstelle verpassen, nie eine erfinden; sie ist deshalb eine obere Schranke. Der Test
prüft zusätzlich die Summe aller Pflichtwege bis zum jeweiligen Auftrag.

Tabelle mit den Schichten der Plantabelle [Sim; Vertragsboden Code]:

| # | Auftrag | Material (flachste Schicht) | Härte | billigster Weg (ab Auftrag) | Kosten Cr | Vertragsboden Cr | 70 % |
|---|---|---|---|---|---|---|---|
| 1 | Landevertrag | Erde S1, Stein S1 | H1 | Handbohrer (Start) | 0 | 0 | 0 |
| 2 | Tragwerk | Eisen S1 (Ausbiss), Stein | H1 | Handbohrer | 0 | 60 | 42 |
| 3 | Stromleitungen | Kupfer S1, Erde | H1 | Handbohrer | 0 | 150 | 105 |
| 4 | Orbitalsensoren | Quarz S1 (Ausbiss), Kupfer | H1 | Handbohrer | 0 | 240 | 168 |
| 5 | Lastenlift | Stein, Eisen | H1 | Handbohrer | 0 | 374 | 262 |
| 6 | Sortierhalle | Erde, Kupfer, Stein | H1 | Handbohrer | 0 | 654 | 458 |
| 7 | Kühlkreislauf | Wasser (Pumpe), Eisen | H1 | Handbohrer | 0 | 891 | 624 |
| 8 | Biolabor | Wasser, Biomasse (Ernte), Kupfer | H1 | Handbohrer | 0 | 1 078 | 755 |
| 9 | Kristallresonator | Kristall S2, Quarz | H2 | Dynamit (3) bzw. Laserpickel (0) | 12 / 25 | 1 296 | 907 |
| 10 | Titanträger | Titan S3, Stein | H3 | Plasmabohrer (5) | 220 | 1 742 | 1 219 |
| 11 | Quarzlinsen | Quarz, Kristall S2 | H2 | Dynamit bzw. Laserpickel | 12 / 25 | 2 177 | 1 524 |
| 12 | Industriehalle | Titan S3, Eisen, Kupfer | H3 | Plasmabohrer | 220 | 2 637 | 1 846 |
| 13 | Goldkontakte | Gold S4, Kupfer | H4 (nicht spröde) | Plasmabohrer St. 3 (9) | 1 370 | 3 362 | 2 353 |
| 14 | Alien-Legierung | Alien-Legierung S4, Titan | H4 (nicht spröde) | Plasmabohrer St. 3 | 1 370 | 39 762 | 27 833 |
| 15 | Orbitalring | Stein, Eisen, Titan S3 | H3 | Plasmabohrer | 220 | 160 362 | 112 253 |
| 16 | Kernbohrung | Kern K, Alien-Legierung | H5 | Riesenbohrer St. 4 (13) | 28 500 | 491 262 | 343 883 |
| 17 | Planetenschale | Stein, Erde | H1 | Handbohrer | 0 | 622 762 | 435 933 |
| 18 | Letzte Lieferung | Kern K, Gold, Kristall | H5 | Riesenbohrer St. 4 | 28 500 | 1 775 262 | 1 242 683 |

Summe der Pflichtwege bis Auftrag 13: Laserpickel bzw. Dynamit + Plasmabohrer St. 3 ≈ 1 395 Cr gegen 2 353 Cr; bis
Auftrag 16 zusätzlich Riesenbohrer St. 4: ≈ 29 900 Cr gegen 343 883 Cr [Sim].

Liegt die Feldstichprobe für Kristall in S3 statt S2 (Kavernen tiefer als die Plantabelle), verlangen Auftrag 9 und 11
H3; der Weg ist dann der Plasmabohrer (220 Cr, ab 5) und bleibt unter 70 % [Sim]. S1 bleibt immer abbaubar und
verkäuflich.

## 5. Offen

- Die Stichprobe des Felds ist im Test hinterlegt, aber nicht gelaufen (keine Testausführung in dieser Sitzung).
- Härtewerte der Werkzeug- und Fahrzeugstufen sind Spiegel des Plans; Abgleich mit `HandToolCatalog` und
  `VehicleUpgrades`, sobald diese fertig sind (`PROGRESSION.md`, Abschnitt 10).
- Schichtfarbe im Terrain-Shader und HUD-Texte sind [Ziel].
