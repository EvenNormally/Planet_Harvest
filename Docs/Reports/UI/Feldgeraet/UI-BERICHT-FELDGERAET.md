# UI-Bericht · Neuaufbau „Feldgerät“ (22.12.2026)

Branch `feature/ui-feldgeraet`. Entscheidungen `ENTSCHEIDUNGEN.md` #328–#347, Messung `Docs/Reports/QA-023-UI-Neuaufbau.md`.

Alle Bilder: Editor, Game-View 1920×1080, Deutsch, 100 % UI-Skalierung, Entwickler-Voreinstellung „mid“ (Auftrag 10 von 18),
aufgenommen von `UiEvidencePlayTests` und `BuildingWindowPlayTests` über `GameDriver.Evidence`. Für das Repository auf
1280 px Breite verkleinert. „Vorher“ ist der Stand von `origin/main` (3672bbb) mit demselben Test.

## HUD

| Vorher | Nachher |
| --- | --- |
| ![HUD vorher](vorher_hud_ruhe.jpg) | ![HUD nachher](nachher_hud_ruhe.jpg) |

- Belegte Fläche in Ruhe: 8,8 % (Grenze 9 %), mit Tipp und Blickkarte 11,2 % (Grenze 14 %); gemessen von
  `HudCoveragePlayTests` bei 1280×720 und 1920×1080. Die alte Anordnung belegte nach den Maßen im Code rund 30 %; sie wurde
  nicht mit demselben Test gemessen.
- Die Rohstoffliste, der Infokasten und die Marke sind entfallen. Der Rucksackbalken zeigt die Ladung nach Material, neue
  Funde erscheinen kurz unten links.
- Unten rechts steht, was jetzt geht. **F1** klappt alle Tasten auf:

![Alle Tasten](nachher_hud_alle_tasten.jpg)

## Gerätefenster

Vorher füllte das Fenster 1240×690 von 1280×720 und dunkelte die Welt ab; ein Vorher-Bild mit demselben Test gibt es nicht.
Jetzt steht es rechts, die Welt bleibt sichtbar.

| Schmal (Geräte ohne Regeln) | Breit (Geräte mit Regeln) |
| --- | --- |
| ![Uferpumpe](nachher_fenster_ShorePump_Overview.jpg) | ![Pufferlager](nachher_fenster_Buffer_verbunden_Special.jpg) |
| Uferpumpe: Flussbild, Lastring, Werte, Inhalt, Aktionen mit Taste | Pufferlager: links Übersicht, rechts Lagerregeln je Material mit Balken und Marken |
| ![Trichter](nachher_fenster_Trichter_Route.jpg) | ![Sortierer](nachher_fenster_Sorter_Special.jpg) |
| Sammeltrichter, Reiter Strecke: Kette als Punktreihe, Durchsatz, Rückstau | Sortierer: drei Ausgänge als Spuren mit Materialkacheln |
| | ![Werkstatt](nachher_fenster_Workshop_Special.jpg) |
| | Fahrzeugwerkstatt: gebackene Fahrzeugbilder im Auftragsring, Stufen als Pips |
| | ![Depot](nachher_fenster_Depot_Special.jpg) |
| | Roboterdepot ohne Roboter: Limits als Segmentbalken |

Der Fenstertest öffnet jedes Gerät mit jedem Reiter in Deutsch und Englisch und prüft, dass kein Text abgeschnitten ist und
sich keine Blöcke überlappen (`BuildingWindowPlayTests.EveryDeviceOpensTheSameCompleteWindow`).

## Menüs

| Ansicht | Vorher | Nachher |
| --- | --- | --- |
| Inventar | ![](vorher_inventar.jpg) | ![](nachher_inventar.jpg) |
| Bauplan | ![](vorher_bauplan.jpg) | ![](nachher_bauplan.jpg) |
| Versand | ![](vorher_versand.jpg) | ![](nachher_versand.jpg) |
| Upgrade-Bank | ![](vorher_bank.jpg) | ![](nachher_bank.jpg) |
| Skilltree | ![](vorher_skilltree.jpg) | ![](nachher_skilltree.jpg) |
| Logistik | ![](vorher_logistik.jpg) | ![](nachher_logistik.jpg) |
| Teleporter | ![](vorher_teleporter.jpg) | ![](nachher_teleporter.jpg) |

Ohne Vorher-Bild: [Pause](nachher_pause.jpg), [Einstellungen](nachher_einstellungen.jpg).

## Schilder in der Welt

| Container | Ports am Space Elevator |
| --- | --- |
| ![Containerschild](nachher_schild_container.jpg) | ![Portschild](nachher_schild_port.jpg) |

## Im Bild gefunden und behoben

| Befund | Behoben durch |
| --- | --- |
| Heller Himmel und Sand schienen durch Gerätefenster, Vollbildmenüs, Pause und Einstellungen (92 bis 96 % Deckung) | Fenster- und Menüplatten decken zu 100 % (#334) |
| Titel „Sammeltrichter · Kette 1“ im schmalen Fenster abgeschnitten (12 Befunde im Fenstertest) | Titel zweizeilig, Schließen als Kreuz (#342) |
| Tastenliste überdeckte bei 150 % UI-Skalierung die Hotbar-Reihe (46 Befunde im Layouttest) | Die Liste rückt über Hotbar und Kontextzeile (#337) |
| Fundzeile zeigte nach dem Laden neun Zeilen auf einmal | höchstens vier Zeilen |
| Ringspuren und Balkenhintergründe auf dunkler Platte kaum zu sehen | hellere Spurfarbe |

## Nicht im Bild geprüft

- Englisch und 21:9 als Bild (die Layouttests prüfen beide Sprachen und mehrere Auflösungen rechnerisch, ohne Bild).
- Zusammenführer, Weiche, Dock, Sammelstation, Kurier, Drohnensender, Hangar, Teleporter-Gerät, Vermessung: Die Bilder
  liegen aus dem Fenstertest lokal vor (`Temp/UI-E6`, nicht versioniert), einzeln angesehen wurden Uferpumpe, Pufferlager,
  Sortierer, Werkstatt, Depot und Trichter.
- Titelbildschirm, Lobby, Ende, Finale, Minispiele, Charakter-Editor, Shader-Panel.
- Verbindungs- und Logistikanzeige in der Welt, Trichterfilter, Stationsschilder.
- Gamepad-Symbole und Fokusreihenfolge auf echter Hardware.
