# QA-036 · UI „Gehäuse“

30.12.2026, macOS, Unity-Editor 6000.3.28f1, Tests über Unity MCP. Branch `feature/ui-gehaeuse` (von `fix/fahrzeuge-randfaelle`,
dessen offene Änderungen im Arbeitsbaum liegen), nicht eingecheckt. Spielstand (v37) und Netzformat unverändert.

Auftrag: Alle Menüs und Gerätefenster bekommen die Gestaltung „Gehäuse“ (ENTSCHEIDUNGEN #594–#601); das HUD bleibt Bild für
Bild gleich, Regeln und Funktionen ändern sich nicht.

## Bleibt das HUD gleich?

`HudFrozenPlayTests` vergleicht den Baum `Feldanzeige/Spielanzeige/HUD` (Pfad, Rechteck, Farbe, Sprite, Schriftgröße je
`Graphic`), dazu `WorldLabel` und `Toaster`, mit `Docs/QA/HUD-Abdruck.txt`. Der Abdruck wurde **vor** der ersten Änderung
geschrieben. `UiKitFrozenTests` hält Rollen, Tags, Maße und die Prüfsummen von `Plate`, `Chip`, `Frame` und `Ring` fest.
Beide sind nach allen Etappen grün; `UiKit`, `UiGauges`, `UiShape`, `UiMotion`, `IconKit` wurden nicht bearbeitet.
`HudCoveragePlayTests` (höchstens 9 % in Ruhe) und `HudLookPlayTests` ebenfalls grün.

## Kosten

`UiEvidencePlayTests.TheUiCostIsMeasured`, Median über 240 Bilder im Editor (1080p), vor der Arbeit und danach:

| Zustand | vorher ms | vorher B/Bild | nachher ms | nachher B/Bild |
|---|---|---|---|---|
| HUD aus | 23,29 | 16 549 | 23,49 | 16 497 |
| HUD | 23,51 | 14 774 | 23,50 | 14 774 |
| Inventar offen | 23,65 | 15 149 | 23,68 | 14 635 |
| Gerätefenster offen | 23,84 | 10 276 | 23,77 | 10 526 |

Kein messbarer Unterschied; die Schwankung zwischen zwei Läufen ist größer als die Abstände. Die Allokation je Bild stammt
aus dem Editor selbst und liegt mit geschlossenem HUD am höchsten.

Oberflächen (`CasingArt`): 33 Texturen, gemalt beim ersten Menü, **168 bis 172 ms** im Editor (vier Messungen über
**Planet Harvest → UI → Kontrollblatt schreiben**). Das fällt einmal je Sitzung an, beim Öffnen des Titels. Im Build nicht
gemessen.

## Tests

| Lauf | Ergebnis |
|---|---|
| EditMode: `CasingKitTests`, `UiKitFrozenTests`, `UiThemeTests`, `UiTextTests`, `BuildingSheetTests` (Abschlusslauf) | 33 von 33 bestanden |
| PlayMode 1: `HudFrozenPlayTests`, `HudCoveragePlayTests`, `HudLookPlayTests`, `BuildingWindowPlayTests`, `DeviceFacePlayTests`, `StoreFacePlayTests`, `WaterFacePlayTests` | 13 von 14; gescheitert `EveryDeviceOpensTheSameCompleteWindow` (englisches „Into the backpack“ auf der Taste des Kugeltanks abgeschnitten). Behoben: Die Aktionszeile teilt ihre Breite nach Wortlänge |
| PlayMode 2: `MenuPlayTests`, `TitleScreenPlayTests`, `ShippingPlayTests`, `SkillTreePlayTests`, `CharacterPlayTests`, `UiEvidencePlayTests`, `UiLayoutPlayTests` | 32 von 32 bestanden |
| PlayMode 3 (100 Tests): `EveryDeviceOpensTheSameCompleteWindow`, `BuildPanelPlayTests`, `BuildingFunctionPlayTests`, `TutorialPlayTests`, `TestWorldLogisticsPlayTests`, `ShaderLookPlayTests`, `RouteBuildPlayTests`, `NetworkPlayTests`, `FinalePlayTests`, `FollowUpPlayTests`, `LobbySessionPlayTests`, `StationPlayTests`, `HotbarPlayTests`, `BuildToolPlayTests`, `FunPlayTests`, `SoundPlayTests`, `AcceptancePlayTests` | 97 bestanden, 1 übersprungen (`Net03`, braucht den Windows-Build), 2 gescheitert: `AcceptancePlayTests.T08` (siehe unten) und `LobbySessionPlayTests.Lob02` (`GetActiveTcpListeners` gibt es unter macOS nicht, bekannte Umgebungsursache) |
| PlayMode Abschluss (nach den Nachbesserungen aus der Bilddurchsicht): `HudFrozenPlayTests`, `BuildingWindowPlayTests`, `DeviceFacePlayTests`, `StoreFacePlayTests`, `UiLayoutPlayTests`, `UiEvidencePlayTests`, `MenuPlayTests`, `TitleScreenPlayTests`, `AcceptancePlayTests.T08` | 22 von 22 bestanden |
| PlayMode Nachlauf (nach der letzten Korrektur an den Tasten): `MenuPlayTests`, `UiEvidencePlayTests`, `HudFrozenPlayTests` | 8 von 8 bestanden |
| Nachtrag 30./31.12. · neue Tests einzeln: `GamepadMenuPlayTests` (3), `GuestWindowPlayTests` (5), Regeltests der Zeilen-Navigation in `CasingKitTests` | 8 von 8 und 30 von 30 bestanden |
| Nachtrag · `UiLayoutPlayTests` erweitert: jedes Gerätefenster (1188 Zustände) und alle übrigen Menüs (1332 Zustände) bei sechs Auflösungen und drei UI-Größen, dazu Erreichbarkeit jeder Taste mit dem Gamepad | erster Lauf 2053 Befunde an den Gerätefenstern und 7 an den Menüs; nach den Korrekturen unten bestanden |
| Nachtrag · EditMode, ganze Suite auf dem Endstand | 2025 von 2026; gescheitert nur `ProjectConfigurationTests.Windows64IsTheActiveBuildTarget` (auf dem Mac immer) |
| Nachtrag · PlayMode, ganze Suite auf dem Endstand (434 Tests, 112 Minuten) | 386 bestanden, 6 gescheitert, 42 übersprungen (41 Bildtests `ModelReviewPlayTests`, die nur mit Bildausgabe laufen, und `FollowUpPlayTests.Net03`, der den Windows-Build braucht) |
| Nachtrag · PlayMode Nachlauf der zwei angepassten Tests (`EarthEquipmentTests.AStageCapsule…`, `ExpeditionTests.TwoOverlappingDrills…`) | 2 von 2 bestanden |
| Nachtrag · Repository-Prüfung (`Validate-Repository.ps1` als Python nachgebaut, nicht im Repo) | 6314 Dateien, 2570 GUIDs, keine fehlende Meta-Datei, keine doppelte GUID. Einziger Befund: ignorierte `.meta` der temporären Testszenen `Assets/InitTestScene*` (legt der Testlauf an, nicht Teil dieser Arbeit) |

`AcceptancePlayTests.T08` (ein Mast verliert seinen Boden und sinkt) scheiterte im großen Lauf 3 mit „Expected: greater than
4.7, But was: 0.0005“ und bestand im Abschlusslauf ohne Änderung an Mast, Gelände oder Platzierung. Der Test berührt kein
Fenster. Er ist damit als wackelig einzustufen, nicht als Folge dieser Arbeit; die Ursache ist nicht untersucht.

### Die sechs Fehlschläge der ganzen PlayMode-Suite

Keiner berührt ein Fenster oder die Station; die Ursachen liegen in Ständen vor dieser Arbeit. Gegen den alten Stand
gelaufen ist keiner davon, die Zuordnung folgt aus dem Code und aus früheren Berichten.

| Test | Ursache | Stand |
|---|---|---|
| `LobbySessionPlayTests.Lob02` | `GetActiveTcpListeners` gibt es auf dem Mac nicht | Umgebung, bleibt rot |
| `EarthEquipmentTests.AStageCapsuleTakesOnlyItsMaterial…` | Der Test rechnete mit 20 m³ Erde in Stufe 1; seit #564 sind es 12 | Test fragt jetzt die Auftragsgröße ab, besteht |
| `ExpeditionTests.TwoOverlappingDrillsConserveMaterial…` | Der Test erwartete an jedem Netz unter dem Planeten einen Kollider; der Schaft der Kanone (#532) hat einen eigenen Körper. Schon im Stand 29.12. als rot vermerkt | Test prüft jetzt nur die Geländestücke, besteht |
| `FloraPlayTests.TheForestCostIsMeasured` | Mit gezeichnetem Wald 109 B je Bild mehr als ohne (beim Drehen), erlaubt sind 64; einzeln wiederholt 134 B im Stand und 63 B beim Drehen. Der Ruhewert selbst liegt bei rund 10 KB je Bild. Seit dem 26.12. als rot vermerkt (damals 90 bis 96 B, auch mit dem `FloraRenderer` des Commits davor); im Test ist kein Fenster offen | offen |
| `TestWorldBuildPlayTests.TwbBuildingRulesHold…` | Station 54 der Testwelt erwartet alle 12 Bauteilarten und baut seit Türen und Fenstern (#545) nur 8. Im Stand 29.12. b als rot vermerkt | offen: Die Station braucht die vier neuen Arten |
| `TestWorldSessionPlayTests.TwsARoundTripKeepsEveryPart…` | Seit dem Tutorial (#580) schreibt `TutorialGuide` seine Marken als `tutorial.json` in den Spielstandordner, auch in der Testwelt; der Test erlaubt dort nur den Unterordner `Testwelt`. `TutorialGuide` und Testwelt sind in dieser Arbeit unverändert | offen: Entscheidung nötig, ob die Testwelt Tutorial-Marken schreiben darf |

### Befunde der neuen Layout- und Gamepad-Prüfung, alle behoben

| Befund | Korrektur |
|---|---|
| Sortierer: Seiten „Sortieren“ und „Splitten“ lagen als volle Flächen übereinander | Die Seiten sind Halter ohne eigene Fläche |
| Vermessung: „Reichweite“ stand über dem Rand der Scheibe | Die Bezeichnung gehört zur Scheibe |
| Lager: Bestandszeile und Hinweis überlappten | Zeile neu gesetzt, der Hinweis hängt an der Seite, die er erklärt |
| Pumpenknoten: unsichtbare Fläche je Abgang in voller Größe | Fläche ohne Ausdehnung |
| Roboterfenster: Gesicht 456 breit in einem Fenster von 408 | `DevicePart.Fit`, das Fenster setzt die Größe des Gesichts |
| Inventar (Flüssigkeiten), Charakter, Mehrspieler-Seite: mit dem Gamepad stand nach dem Öffnen nichts im Fokus oder Tasten waren nicht erreichbar | Ein Fenster hält immer einen Fokus (`CasingNavigator.KeepFocus`, `Refocus`); Textfelder geben den Fokus seitlich weiter |

Nicht in der Erreichbarkeitsprüfung: die Leiste im Bauplan (hält den Fokus mit Absicht), das Shader-Panel (Mauswerkzeug)
und die Minispiele (Steuerkreuz spielt).

## Sichtprüfung

Die Tests schreiben über `GameDriver.Evidence` Bilder aller Menüs und jedes Gerätefensters (Gesicht, Hilfe, Ausbau, beim
Lager auch die Seiten, beim Sortierer beide Betriebsarten) nach `Logs/ui-gehaeuse/` (nicht im Repo). Durchgesehen wurden
Pause, Einstellungen, Titel, Ladestand, Bauplan, Inventar, Fähigkeiten, Weltkarte, Ausbauraum, Teleporter und 20 Bilder
der Gerätefenster. Daraus behoben:

| Befund | Korrektur |
|---|---|
| Eckpuffer lagen über Titeln und Tasten | Puffer 34 statt 40, weiter nach außen gesetzt |
| Gesperrte Taste auf Lack wirkte durchscheinend rot | `CasingKit.KeyOff` deckend |
| Bezeichnung im Dropdown je Fenster von Hand vermessen | `CasingDropdown.SetCaption` misst und setzt Naht und Wert |
| Drei Worttasten in schmalen Fenstern abgeschnitten (en) | Zeile teilt nach Bedarf, Nebentasten verlieren dort ihr Symbol |
| Leere Stufenzeile im Kopf (Sortierer, Werkstatt, Feldteleporter) | Kopf 84 statt 112 hoch, wenn das Gerät keine Stufen hat |
| „Einstellen“ und „Aufwerten“ im Kopf verschieden breit | beide 140 |
| Sortierer: Materialreihe unter Ausgang A ragte in die Glasecke | Reihe hält 12 px Abstand zum Rand |
| Mast: „Ziel verbinden“ doppelt (Kopf und gelbe Taste) | Ein Gesicht meldet, welche Hilfe es selbst anbietet (`DevicePart.Offers`) |
| Gewählte Taste wuchs um 2,5 % nach rechts über den Fensterrand (breite Tasten: 12 px) | Tasten des Baukastens wachsen nicht mehr; sie antworten mit hellerem Gummi, Fokusrahmen und Druckweg |
| Teleporter: Fußzeile nannte den Klick „Reisen“, obwohl er nur auswählt | Text „Ziel wählen“ |
| Anleitung des Depots nannte Einstellungen „in der Liste“ | Text nennt das Fenster des Roboters |

## Nicht geprüft

- `Tools/Validate-Repository.ps1` selbst (kein `pwsh` auf dem Mac); gelaufen ist die Nachbildung in Python.
- Von Hand gespielt wurde nicht. Gast gegen Host und der Weg nur mit dem Gamepad sind jetzt Tests
  (`GuestWindowPlayTests`, `GamepadMenuPlayTests`, Erreichbarkeit in `UiLayoutPlayTests`).
- Build für Windows und Bildkontrolle bei 21:9.
- Im Layout-Test fehlen die Lobby-Karten, die Vorlagenseite des Shader-Panels, „Runde vorbei“ der Minispiele sowie
  Schwimmpumpe, Saugturm und `PlainFace`.
- Englisch wurde nur dort angesehen, wo die Tests beide Sprachen durchlaufen (Gerätefenster, Layout).
