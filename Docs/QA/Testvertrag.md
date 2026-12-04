# Testvertrag (Folgeauftrag, 01.12.2026)

Die Verhaltenstests bedienen das Spiel über Eingaben, vorhandenen Spielzustand und die folgenden öffentlichen Namen.
Namen sind GameObject-Namen der UI; Klicks laufen über `Button.onClick` bzw. `ExecuteEvents`.

| Bereich | Vertrag |
|---|---|
| Baupanel | Bauwerkzeug in der Hand + **V** (Gamepad: rechter Stick drücken) öffnet `Baupanel`; V/Esc schließt. Einträge: Button `BuildEntry:<id>` mit Kind-Texten `Zweck`, `Kosten`, `Freischaltung`; Panel-Text `Guthaben`. Auswahl schließt das Panel und startet die Vorschau (`Planner.Active != None`). |
| Gebäude-IDs | `hopper`, `robot`, `pump`, `teleporter`, `elevatorBase` (einmalig, schon errichtet → nicht auswählbar), `workshop`, `sorter`, `buffer`, `pumphub`, `survey` |
| Gebäude in der Welt | GameObject `Gebäude:<id>`; **E** davor nutzt es. Ausbau: Button `BuildingUpgrade:<id>` im Baupanel. Traktorstrahl V2: Button `BuildingUpgrade:beam`. |
| Kernfunktionen | sorter: E sortiert den Rucksack in die Elevator-Container. buffer: E lagert den Rucksack ein, E mit leerem Rucksack holt zurück. pumphub: Pumpe fördert schneller (`Pump.Pump.IntervalSeconds` bzw. Tankzuwachs). survey: E meldet den nächsten Erzfund (`BuildMessage` nennt ein Material). |
| Werkstatt | E an `Gebäude:workshop` öffnet `Werkstatt`; Button `Vehicle:<VehicleKind>`; Fahrzeug erscheint am freien Ausgabepunkt und ist mit E besteigbar. |
| Ergänzung 04.12.2026 (Baumodus, Gebäude, Logistik) | Weitere Gebäude-IDs: `mast`, `depot`, `sweeper`, `giant`, `hangar`. Weitere Kind-Texte je Eintrag: `Name`, `Stellfläche`, `Status`; je Ausbauzeile `Name`, `Stufe`, `Preis`, `Status`. Ausbauzeilen: `beam`, `buffer`, `survey`, `depot`, `pumphub`, `hangar`. Benannte Punkte unter einem Gebäude: `Gebäude:<id>.Ausgabe` (Werkstatt-Ausfahrt), `Gebäude:<id>.Port_In`, `Gebäude:<id>.Port_Out`. Werkstatt zusätzlich: `VehicleCancel:<VehicleKind>` (Auftrag stornieren), `VehicleSite:<VehicleKind>` (Lieferfeld für Schwerfahrzeuge setzen). E am Depot öffnet `Roboterdepot` mit `DepotArea:<n>`, `DepotDepth:<n>`, `DepotFilter:<n>`, `DepotRecall:<n>` je Roboterzeile. Inventar-Reiter Baupläne: Button `OpenBuildPanel`. Drohnen: GameObject `Drohne:<hangarId>:<platz>`. Tasten im Baumodus: E/LMB bauen, Esc/RMB abbrechen, R/Q drehen, G Einrasten, M umsetzen, N rückbauen, T aufrüsten, U Strahlstufe. |
| Skilltree | **K** öffnet `Skilltree`; Button `SkillNode:<id>` mit Kind-Texten `Preis`, `Wirkung`, `Voraussetzung`, `Stufe`; Panel-Text `Guthaben`. Ein Klick kauft die nächste Stufe für den Creditpreis in `Preis` (erste Zahl). |
| Minispiele | Auf der Station: GameObject `Minispiel:Schrottball` und `Minispiel:Frachtsortierer`; E davor startet die Runde, UI `Minispiel.Panel` mit Text `Punkte` und `Zeit`; Esc bricht ab; erneutes E startet neu; nach Rundenende Text `Ergebnis`. |
| Schwimmen | Keine neue Eingabe: WASD, Leertaste (auftauchen), C/linke Strg (Gamepad B) abtauchen. Wasserstand = `Earth.WaterLevel` bzw. gesunkene Pumpsee-Oberfläche. |
| Koop | Host akzeptiert bis zu 3 Gäste; `ExpeditionCrew.GuestCount`. |
