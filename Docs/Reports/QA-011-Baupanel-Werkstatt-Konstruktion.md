# QA-011 · Baupanel, Werkstatt und Konstruktion: Abnahme je Gebäude

Datum 04.12.2026 · Branch `feature/baupanel-werkstatt-konstruktion` (Arbeitsstand, nicht committet, Basis `694bf79`) ·
Unity 6000.3.28f1, PlayMode im offenen Editor über Unity MCP · AMD Ryzen 7 3700X, NVIDIA GeForce RTX 3070.
Auftrag `Gameplay/Baupanel_Werkstatt_und_Konstruktion_Planauftrag.md`, Maßstab ist die Abnahmetabelle in Abschnitt 10
des freigegebenen Plans. Entscheidungen #174–#187, Stand und Umfang: `Docs/STAND_2026-12-04a.md`.

**Kein vollständiger PlayMode-Lauf, kein Kampagnendurchlauf** (so beauftragt). Jeder Fall ist ein eigener PlayMode-Test,
einzeln per Filter gestartet. Vorbereitung über die Entwickler-Presets `mid` bzw. `end` und Guthaben; weil die Presets
die Bilanzprüfung des Spielstands abschalten, rechnen die Funktionstests die Materialbilanz selbst nach
(`BalanceProbe` in `BuildingFunctionPlayTests`: je Programmmaterial gebuchte Menge vorher/nachher gegen tatsächlich
entnommene Zellen, gepumptes Wasser und geerntete Pflanzen, gelesen aus einem echten Spielstand).

## Ergebnis in Kürze

- Alle acht Gebäude, Sammeltrichter und Traktormast, die Wasserpumpe sowie Großroboter, Flächenräumer und die Karte
  `robot` (setzt je nach Zustand Bohr- oder Präzisionsroboter) haben je mindestens einen Test im laufenden Spiel, der
  eine konkrete Wirkung in m³, Credits oder Zellen prüft. Bei allen Materialflüssen der Funktionstests (Fn01–Fn09)
  stimmt die nachgerechnete Bilanz.
  Stand der Läufe: Abschnitt „Testläufe“.
- **Gegenüber Plan §10 nicht gelaufen:** HoverHauler und Kristall-Krabbler (geprüft sind HoverBike und Riesenbohrer),
  der Weg zu Fuß durch die Hallentür, die Vermessung ohne Treffer, das Konstruktionsszenario als ein zusammenhängender
  Ablauf (es ist auf fünf Tests verteilt, Wand und Bedienung des Lagers nach dem Abgraben fehlen), die Bauhöhe exakt
  0,5 m unter/über dem Limit, die doppelte Gastanfrage und alle Koop-Wege.
- Zehn Befunde während der Abnahme: acht im Spiel bzw. in der Darstellung behoben, zwei waren Testfehler. Der
  wichtigste kam aus dem Bediencheck im Build: Eine vom Boden aus gesetzte Bodenplatte verschwand im Gelände
  (Befund 8, behoben, neuer Test Con06).
- **Messung 300 Teile:** neue Systeme zusammen 0,04–0,05 ms je Frame im Mittel, Spitze höchstens 0,26 ms; Budget 1 ms
  eingehalten (Editor, drei Läufe, keine Allokationsmessung).
- Bediencheck im Windows-Development-Build: alle sieben Schritte bestanden (V, Mausklick auf Reiter und Karte,
  „Platzieren“, Linksklick, Rechtsklick), im dritten Lauf nach zwei Korrekturen.

## Wie die Tests bedienen

Das gilt für alle Zeilen der Tabelle und ist bei „über normale Bedienung“ mitzulesen:

- Tasten (V, 7, E, N, R, Enter, Esc, Bild↑, W, Ziffern) und Maustasten (LMB, RMB) laufen als eingereihte
  Eingabeereignisse über Test-Geräte des Input Systems (`GameDriver.Press`, `PressMouse`, `HoldFor`), also über die
  echten Bindungen. Shift + Mausrad über eine eigene Testmaus.
- Reiter, Karten und Schaltflächen der Bildschirme werden über `Button.onClick` ausgelöst (`GameDriver.Click`,
  `ChooseBuild` = Reiter → Karte → „Platzieren“), nicht über Mausbewegung. Echte Mausklicks auf die UI gibt es nur im
  Bediencheck im Build.
- **Bestätigt wird in den Funktionstests mit E**, nicht mit LMB (beides ist laut #171/#174 dieselbe Aktion). LMB als
  Bauklick läuft nur im Bediencheck im Build; im Abbaumodus wird LMB in den Tests gedrückt.
- Der Spieler wird für jeden Schritt an seine Stelle gesetzt (`EarthMining.Place`) und die Kamera geneigt
  (`GameDriver.Look`); gelaufen wird nur in Wrk01 (Ausfahrt mit W) und Con02 (Treppe mit W).
- Material kommt über Testhilfen in den Rucksack (`TryAdd`, `EarthEquipmentTests.Harvest`), Gruben und Reststücke werden
  über `TryMine` freigeschnitten; das ist Vorbereitung, nicht Gegenstand der Prüfung.

## Abnahmeprotokoll je Objekt

„Grün“ in der Spalte „tatsächliches Ergebnis“ meint die Filterläufe während der Abnahme am 04.12.2026; das Ergebnis der
Abschlussläufe steht im Abschnitt „Testläufe“. Die Werte sind die Prüfungen der Tests, keine abgelesenen Messwerte.

| Objekt | Aktion über normale Bedienung | erwartete Wirkung | tatsächliches Ergebnis | Beleg | gegenüber Plan §10 nicht gelaufen |
| --- | --- | --- | --- | --- | --- |
| Baupanel (alle Einträge) | V → Reiter → Karte (Klick wählt) → „Platzieren“, Enter oder Doppelklick → Vorschau → E; Esc/RMB schließt | Nur Karten der aktiven Kategorie; jede Karte mit Name, Kosten, Freischaltung, Status und Bild; Auswählen kostet nichts und startet keine Vorschau; Bestätigen baut genau ein Objekt und bucht einmal; letzte Kategorie und Karte bleiben gemerkt | Grün. Pnl01 (frischer Stand): alle Gebäudeeinträge, die Lizenzkarte und die 8 Konstruktionsteile genau in ihrem Reiter, je mit Texten und Bild; Detailansicht mit Zweck, Kosten, Freischaltung, Stellfläche; Elevator nur Anzeige; Guthaben unverändert. Pnl02: Enter startet die Robotervorschau, R dreht um 15°, Esc bricht ab, Taste 1 nimmt den Bohrer, nichts gebucht. Pnl03: Doppelklick startet die Vorschau, E baut einen Roboter, Preis genau einmal. Pnl05: 8 Teilekarten mit Katalogpreis, Bild und mindestens einer Zahl. Geb01: Werkstatt, Sortierer, Pufferlager, Pumpwerk, Vermessung und Feldteleporter über das Panel gesetzt, Guthaben sinkt, Lage nach Speichern/Laden < 5 cm gleich. Geb05/Trk01: Ausbau in der Detailansicht (Pumpwerk schneller; Strahllizenz V2 mit > 1,2 × Reichweite und Durchsatz) | `BuildPanelPlayTests.Pnl01`–`Pnl05`, `Geb01` (6 Fälle), `Geb05`, `Trk01`; `panel_spielbeginn_*.jpg`, `panel_karte_pufferlager_gewaehlt.jpg` | Mausbewegung und echte Klicks nur im Bediencheck im Build |
| Fahrzeugwerkstatt, kleines Fahrzeug | Werkstatt über das Panel bauen; E von außen an der Wand; E am Pult in der Halle; HoverBike bestellen (zwei Klicks); E einsteigen; 4 s W | Wand ist kein Pult; Preis einmal; Fertigung in der Bucht ohne Drohnen, Besitz erst mit der Freigabe; Fahrer verlässt die Halle durchs Tor; Stufenkauf am Pult einmal; Laden und blockierte Bucht ohne zweite Buchung | Grün. Wrk01: E von außen öffnet nichts und nennt das Pult; zwei Klicks buchen einmal; Auftragsplatz in der Bucht, 0 Drohnen, Montagebild sichtbar; Freigabe innerhalb von 12 s, Fahrzeug in der Bucht; danach steht der Fahrer mehr als 1 m vor der Torwand auf der Torachse. Wrk05: Stufe + 1 am Pult, zwei Klicks buchen einmal, Karte zeigt die neue Stufe. Wrk02: Speichern/Laden während der Fertigung, gleicher Platz und gleiche Lage, danach Freigabe in der Bucht, keine zweite Buchung. Wrk03: Spieler steht in der Bucht → fertig, aber nicht freigegeben, Grund `order.blockedBay`; nach dem Gang zum Pult Freigabe, weiter einmal gebucht | `BuildPanelPlayTests.Wrk01`, `Wrk02`, `Wrk03`, `Wrk05`; `werkstatt_bucht_fertigung.jpg`, `werkstatt_bucht_fahrzeug_fertig.jpg`, `modell_workshop.jpg` | Der Spieler wird ans Pult gesetzt, der Weg durch die Tür ist nicht gelaufen (nur EditMode-Strahlprüfung am Modell). HoverHauler und Schwebe-Sammler nicht bestellt (Plan: Hauler) |
| Fahrzeugwerkstatt, großes Fahrzeug | Preset `end`; Werkstatt bauen; am Pult Riesenbohrer bestellen; zusehen; in der Fahrwerkphase speichern und laden | Montagezone auf der Torachse hinter dem Vorfeld; mindestens 2 Drohnen; Phasen in Reihenfolge, Baugruppen kommen nur hinzu; Besitz erst nach der Freigabe; nach dem Laden gleiche Zone, gleiche Phase; genau einmal gebucht | Grün. Wrk04: Zone liegt jenseits von Halle + Vorfeld, ist markiert, Drohnenzahl ≥ 2 und gleich der Zahl der Drohnenobjekte; Phasen steigen monoton bis in die Fahrwerkphase; nach dem Laden gleiche Zone (< 1 cm), gleiche Lage, Fortschritt ± 0,05, gleiche Phase, gleiche Drohnenzahl, Bild = Funktion des gespeicherten Fortschritts; Aufbau- und Abzugsphase beobachtet; Fahrzeug nach der Freigabe < 1,5 m vom Montageplatz; Guthaben = vorher − Preis | `BuildPanelPlayTests.Wrk04`; `montage_1_Approach.jpg` … `montage_5_freigegeben.jpg` | Kristall-Krabbler (Plan: „−2 400 Cr genau einmal“), Schaufelradbagger und Leviathan nicht bestellt; versperrte Montagefläche nicht im Spiel; Einsteigen in den montierten Riesenbohrer nicht in Wrk04 (Veh03 fährt einen per Entwicklermodus freigeschalteten) |
| Vermessungsstation | Preset `mid`; über das Panel bauen; E an der Station; zum Fund drehen, abwenden; das Vorkommen abbauen | Welt- und Kompassmarke tragen dieselbe Ziel-ID und dasselbe Material; Peilungsabweichung < 3°; nach dem Abbau kein Ziel; leerer Umkreis → Meldung ohne Marke | Grün. Fn01: E setzt ein gültiges Ziel, die Meldung nennt das Material, die Zelle enthält es; Marke zeigt dieselbe ID und dasselbe Material; Lichtsäule auf der Radialen durch den Fund (Winkel < 0,5°); zum Fund gedreht: Kompass- und Weltpeilung < 3° auseinander, Marke in der Streifenmitte; abgewandt: am Rand geklemmt, gleiche ID; Kompasstext nennt Material und „m“. Erste Zelle abgebaut → Ziel springt zur nächsten Zelle desselben Vorkommens, ID bleibt; Vorkommen abgebaut → kein Ziel, Säule und Kompassmarke weg; Bilanz stimmt. Geb04: E meldet einen Fund mit Materialnamen | `BuildingFunctionPlayTests.Fn01`, `BuildPanelPlayTests.Geb04`; `vermessung_marke_und_kompass.jpg`, `modell_survey.jpg` | Leerer Umkreis: kein Test, die Meldung `survey.none` ist ungeprüft (EditMode prüft nur, dass ein Ziel ohne Material ungültig ist). Abgebaut wird mit `TryMine` (Testhilfe), nicht mit dem Handbohrer. Sichtbarkeit unterirdischer Funde nicht beurteilt |
| Pufferlager | Über das Panel bauen; E mit 7 m³ Erde im Rucksack, E mit leerem Rucksack. Zweiter Fall: Kette 1 (Trichter + Mast) speist das Lager, Kette 2 vom Auslass (`Port_Out`) zum Elevator-Port, 7 m³ in den Trichter | Inhalt 7 m³, Rucksack 0 → 7 m³; Rest = Zufluss − Abfluss | Grün. Geb03: Rucksack nach dem ersten E leer, nach dem zweiten wieder 7 m³ Erde. Fn07: der Mast neben dem Einlauf speist das Lager; 7 m³ in zwei Ladungen über E am Trichter; Lager hält 7 m³, Kette leer; nach dem Bau von Kette 2 gilt in jedem Frame Lager + Kette + Elevator = 7 m³, ein teilweise geleertes Lager wurde gesehen; am Ende 7 m³ am Elevator, Lager leer, Bilanz stimmt | `BuildPanelPlayTests.Geb03`, `BuildingFunctionPlayTests.Fn07`, `Dem01` (3 m³ Stein); `modell_buffer.jpg`, `panel_karte_pufferlager_gewaehlt.jpg` | – |
| Feldteleporter | Preset `end`; zwei über das Panel bauen; E am Basisteleporter; Zeile Nr. 2 wählen; E am Feldteleporter; Nr. 2 im Abbaumodus entfernen; Liste erneut öffnen | Ankunft < 3 m vom Punkt `Ankunft` der Nr. 2; zurück an der Basis; Liste hat danach eine Feldzeile; Ziel verschwindet bei offener Liste → Spieler bleibt an der Basis | Grün. Fn02: Liste mit 3 Zeilen (Station + 2), Zeile nennt „m“; nach der Wahl < 3 m vom Ankunftspunkt, > 5 m von der Basis; E am Feldgerät → < 4 m vom Basisteleporter; N + LMB entfernt Nr. 2 mit Erstattung; Liste danach 2 Zeilen ohne Nr. 2. Nr. 1 verschwindet bei offener Liste: Zeile fällt weg, die späte Wahl wird mit „teleport.gone“ abgelehnt, der Spieler bleibt (< 0,5 m) | `BuildingFunctionPlayTests.Fn02`, `Geb01`; `teleporter_zielliste.jpg`, `modell_teleporter.jpg` | Im letzten Fall wird Nr. 1 über `Buildings.TryRemove` entfernt und die späte Wahl über `TeleportToField` ausgelöst (die Zeile ist zu dem Zeitpunkt schon weg). Ausweichpunkte bei verstellter Ankunft nicht geprüft |
| Roboterdepot | Preset `end`; Flächenräumer ohne Depot wählen; Depot über das Panel bauen; Flächenräumer setzen; E am Depot, Flächenknopf; E am Räumer | Ohne Depot keine Vorschau; Fläche im Depotbildschirm gesetzt; Räumer arbeitet, abgebaute Zellen > 0 in 20 s, Bilanz stimmt | Grün. Fn04: ohne Depot startet „Platzieren“ keine Vorschau, das Panel bleibt offen; mit Depot genau ein Räumer; `DepotArea:0` ändert angezeigte und tatsächliche Arbeitsfläche; Esc schließt; E startet den Räumer (Zustand „arbeitet“, „Rückstau“ oder „kein Abnehmer“), abgebaute Zellen > 0 innerhalb von 25 s; Bilanz stimmt | `BuildingFunctionPlayTests.Fn04`; `modell_depot.jpg` | Fenster 25 s statt 20 s; „Rückstau“ und „kein Abnehmer“ gelten als laufend, weil der 80-m³-Trichter sofort voll sein kann (#185 c) |
| Pumpwerk | Wasserpumpe läuft; 9 s Fördervolumen messen; Pumpwerk über das Panel bauen; erneut 9 s. Ausbau in der Detailansicht | Gefördertes Volumen danach > 1,2 × vorher | Grün. Fn05: Pumpwerk verkürzt den Pumptakt; im zweiten 9-s-Fenster mehr als das 1,2-Fache des ersten; Bilanz (Wasser) stimmt. Geb04: Takt < 0,9 × vorher. Geb05: Ausbau bucht und verkürzt den Takt weiter | `BuildingFunctionPlayTests.Fn05`, `BuildPanelPlayTests.Geb04`, `Geb05`; `modell_pumphub.jpg` | Messfenster 9 s statt 20 s |
| Sortierer | Preset `mid`; über das Panel hinter einen Reserve-Port bauen; Kette (Trichter + Mast) zum Einlauf; 3 m³ Stein und 2 m³ Erde in den Trichter | Jedes Material in seinem Behälter, in m³ | Grün. Fn08: Sortierer koppelt an einen Reserve-Port, die Kette speist ihn; nach E am Trichter 3 m³ im Steincontainer und 2 m³ im Erdcontainer des Elevators, Kette leer, Bilanz stimmt. Geb02: E am Sortierer mit 5 m³ Stein → Rucksack leer, Elevator + 5 m³ | `BuildingFunctionPlayTests.Fn08`, `BuildPanelPlayTests.Geb02`; `modell_sorter.jpg` | „Behälter“ sind die Elevator-Container; eine eigene Ausgangskonfiguration hat der Sortierer nicht. Bei der Standortsuche wird ein nicht gekoppelter Sortierer per `TryRemove` wieder entfernt |
| Drohnenhangar | Preset `end`; Hangar über das Panel bauen; 3 × 3 × 3-m-Block 45 m entfernt, 5 m unter der Oberfläche freischneiden; warten | Reststück abgebaut; Annahme am Elevator + 27 m³ | Grün. Fn09: Grube > 200 Zellen, Block steht frei; innerhalb von 120 s sind alle 27 Zellen entnommen, eine Drohne dieses Hangars war < 12 m am Block; genau 27 Zellen mehr entfernt; Drohnenpuffer leer; Elevator + 27 m³ (abzüglich dessen, was aus dem Rucksack kam); Bilanz stimmt | `BuildingFunctionPlayTests.Fn09`; `modell_hangar.jpg` | Geprüft ist die Summe, nicht „27 m³ dieses Materials“; Grube und Block über `TryMine` |
| Sammeltrichter · Traktormast | Preset `mid`; Karte „Sammeltrichter“ → Trichter 30 m vor einem freien Port; Karte „Traktormast“ → Masten bis zum Port, letzter Mast auf den Port-Ring gezielt; 5 m³ in den Rucksack; E am Trichter | Paket kommt am Port an, m³ gebucht | Grün. Fn06: eine Kette mehr, erstes Teil ist der Trichter, mindestens 2 Masten, die Vorschau nennt den anvisierten Port, die Kette endet dort; E leert den Rucksack in den Trichter; innerhalb von 60 s genau 5 m³ am Elevator, Kette leer, Bilanz stimmt | `BuildingFunctionPlayTests.Fn06`, `Fn10`; `abbau_mast_markiert.jpg` | – |
| Wasserpumpe | E an der Pumpstation baut die Pumpe, E startet; 9 s warten; E entnimmt. Rückbau im Abbaumodus, danach E | Tank füllt sich, Entnahme + 1 m³ Wasser; Rückbau erstattet den Preis, Tank in den Rucksack | Grün. Fn05: Preis einmal; in 9 s ≥ 4 m³ im Tank, genau so viel wie dem See entnommen; E überträgt den ganzen Tank, mindestens 1 m³. Dem03: Ziel ist die Pumpe, Erstattung = Preis, Tankinhalt in den Rucksack, entnommene Seemenge bleibt gebucht; zweiter Klick ohne Wirkung; nach dem Modus baut E die Pumpe zum selben Preis neu | `BuildingFunctionPlayTests.Fn05`, `BuildPanelPlayTests.Dem03` | Die Pumpe steht an ihrem festen Platz und wird mit E gebaut, nicht über die Karte „pump“; in Dem03 werden zwei Pumpentakte direkt vorgerechnet (`Pump.Advance`) |
| Präzisions-, Flächen-, Großroboter | Preset `end`; Karte `robot` bzw. `giant` → setzen; E am Roboter; Flächenräumer siehe Depot | Je Typ abgebaute Zellen > 0 | Grün. Fn03 (2 Fälle): Roboter kostet, genau einer eines Typs mehr; E startet ihn; abgebaute Zellen > 0 innerhalb von 25 s; E stoppt; Bilanz stimmt. Flächenräumer: Fn04 | `BuildingFunctionPlayTests.Fn03` (`robot`, `giant`), `Fn04`, `BuildPanelPlayTests.Pnl03` | Die Karte `robot` setzt je nach Zustand Bohr- oder Präzisionsroboter; Fn03 akzeptiert beides, welcher gesetzt wurde, steht nur in der Testausgabe. Ein ausdrücklicher Präzisionsroboter-Fall fehlt |
| Konstruktion | Con01: Bodenplatte vom Boden aus mit Bild↑ und Shift + Mausrad auf ein Geschoss heben, E. Con02: Treppe zwischen zwei Plattformen hochgehen (W). Con03: Pufferlager per Vorschau auf ein Deck, Gelände darunter abgraben, speichern/laden. Con05: N, Platte unter dem Lager anvisieren, LMB; freies Geländer anvisieren, LMB, LMB | Spieler steht auf Ebene + 4; Lager arbeitet nach dem Abgraben und nach dem Laden; genau ein Teil weniger, eine Erstattung; gesperrte Platte bleibt mit Grund | Grün. Con01: Bild↑ = ein Geschoss, Shift + Mausrad = 1 m auf und ab; eine Platte, Preis einmal, Vorschau bleibt; der Spieler steht auf der Platte (± 0,35 m), nicht durchgefallen. Con02: Treppe steigt zum oberen Deck, mit W von Deck zu Deck, Füße auf + 4 m (± 0,35 m). Con03: Lager steht auf dem Deck, aufrecht zur Feldebene (< 0,5°); Grube > 100 Zellen darunter; Halt „trägt“, nicht pausiert, nicht gesunken; nach dem Laden Teile, Lager, Deckbezug, Lage (< 5 cm) gleich, weiter nicht pausiert. Con05: N in laufender Vorschau startet den Abbaumodus; Platte unter dem Lager gesperrt mit „Trägt: Pufferlager“, als Ganzes markiert, LMB lässt sie stehen, nichts erstattet; Geländer markiert, LMB entfernt es mit 100 % Erstattung, zweiter LMB nimmt weder etwas noch die Platte dahinter; RMB beendet. Con06 (zwei Fälle): Platte ohne Höhentasten mit E gesetzt, einmal auf den Boden gezielt, einmal mit Blick geradeaus; Oberkante in Plattenmitte 1,19 m bzw. 0,65 m über dem Gelände, alle fünf Messpunkte darüber | `ConstructionPlayTests.Con01`, `Con02`, `Con03`, `Con05`, `Con06`; `konstruktion_treppe_zwei_decks.jpg`, `konstruktion_puffer_auf_deck_ueber_grube.jpg`, `konstruktion_platte_am_boden_*.jpg`, `abbau_deck_gesperrt.jpg` | Kein zusammenhängender Ablauf: keine Wand im Zwei-Geschoss-Bau; das Lager steht auf einem einzelnen Deck 3 m über dem Gelände, nicht auf dem Oberdeck; nach dem Abgraben und nach dem Laden wird das Lager **nicht bedient** (geprüft sind Halt und Pause). Bühnenteile in Con02–Con05 über `ModuleRegistry.TryPlace` (die Funktion hinter dem Bestätigen), Vorschauen über `EarthMining.ChooseEntry` statt über das Panel |
| Bauhöhe | Con04: Wand-Vorschau, mit Bild↑ und Shift + Mausrad bis zur ersten Ebene, deren Wand über das Limit ragt; E; eine Ebene tiefer, E | Wand 0,5 m unter dem Limit gültig, 0,5 m darüber „Zu hoch“ | Grün. Con04: auf der ersten zu hohen Ebene rot mit `place.tooHigh` und Überstand 0,1–1,1 m (eine Nachkommastelle); E baut nichts, bucht nichts; eine Ebene tiefer gültig, gebaut, höchste Ecke ≤ Limit und weniger als 1,05 m darunter | `ConstructionPlayTests.Con04` | Abstand zum Limit im 1-m-Raster statt exakt ± 0,5 m; Bestandsschutz nach dem Absenken des Elevators nicht im Spiel |
| Platz 7 · Verknüpfung | Frischer Stand: Hotbar ansehen, V, 7, Taste 5; Panel: Pufferlager → „Hotbar zuweisen“ → Platz 7, dann Platz 9 → „Entfernen“; Werkstatt auf Platz 9 legen, speichern, lösen, laden; gesperrtes Teil auf Platz 8; ungültige Stelle bestätigen | Platz 7 = Bauplan, keine Gebäudekacheln; Verknüpfung übersteht das Laden; Guthaben nach ungültigem Klick unverändert | Grün. Hot01: 10 Plätze, Platz 1 Werkzeug, Platz 7 Bauplan, keine Gebäude- oder Verknüpfungskachel. Hot02/03: V und 7 öffnen den Bauplan, das Werkzeug bleibt in der Hand, RMB schließt, leere Taste 5 tut nichts. Pnl04: Platz 7 gesperrt mit Hinweis, Platz 9 zeigt das Pufferlager, Esc verlässt erst die Überlagerung, „Entfernen“ löst, kostenlos, Elevator nicht zuweisbar. Hot04: Werkstatt-Verknüpfung auf Platz 9 kommt nach Lösen und Laden aus dem Spielstand zurück. Hot05: gesperrtes Teil meldet den Grund, nach Freischaltung startet Taste 8 die Teilevorschau. Hot06: L ruft den Sammler. Bld13 und Con04: abgelehnte Bestätigung bucht nichts | `HotbarPlayTests.Hot01`–`Hot06`, `BuildPanelPlayTests.Pnl04`, `FollowUpPlayTests.Bld13`, `ConstructionPlayTests.Con04`; `panel_hotbar_zuweisen.jpg` | Plan: „Sortierer auf Platz 9, speichern/laden, entfernen“. Gelaufen ist die Zuweisung über das Panel mit dem Pufferlager ohne Speichern und das Speichern/Laden mit einer Werkstatt-Verknüpfung, die über `PinBuild` gesetzt wurde. Der Inventar-Reiter „Baupläne“ ist nicht eigens auf fehlende Gebäudeeinträge geprüft |
| Abbaumodus · doppelter Rückbau | N bzw. Schaltfläche „Abbauen“; Ziel anvisieren; LMB, LMB; wegsehen; RMB/Esc/V | Genau ein Objekt weniger, eine Erstattung; Markierung wechselt sofort; Geschütztes bleibt | Grün. Dem01: Pufferlager mit 3 m³ Stein ganz rot (alle Renderer), HUD nennt Name und Erstattung (100 % des Bezahlten); Wegsehen nimmt die Tönung im selben Zug weg; zwei Auslösungen im selben Frame entfernen genau ein Gebäude, eine Erstattung, 3 m³ zurück im Rucksack; weiterer LMB bucht nichts; Esc beendet den Modus statt zu pausieren. Dem02: Schaltfläche startet den Modus ohne Rückbau, V beendet ihn, der Space Elevator ist „geschützt“, ungetönt, nicht entfernbar, RMB beendet. Fn10: Trichter mit Mast gesperrt („Erst die Masten“), Mast über Fußpunkt und über das Fadenkreuz am Mast erkannt, ein Klick, eine Erstattung, zweiter Klick ohne Wirkung; danach Trichter frei; Roboter: zwei Auslösungen im selben Frame, genau einer weniger; kein Gelände berührt. Con05 siehe Konstruktion | `BuildPanelPlayTests.Dem01`–`Dem03`, `BuildingFunctionPlayTests.Fn10`, `Fn02`, `ConstructionPlayTests.Con05`; `abbau_gebaeude_rot_markiert.jpg`, `abbau_mast_markiert.jpg`, `abbau_deck_gesperrt.jpg` | Doppelte Gastanfrage nicht geprüft. „Zweimal im selben Frame“ ist der Aufruf `DemolishAimed()` zweimal hintereinander, nicht zwei LMB-Ereignisse. Rückbau von Werkstatt, Depot, Pumpwerk und Hangar mit ihren Folgen nicht im Spiel (nur `DemolishRulesTests`) |

## Befunde und Korrekturen

1. **E am Trichter einer Kette, die in ein Pufferlager oder einen Sortierer führt**, wurde mit „erst an einen Port
   anschließen“ abgelehnt. Behoben in `EarthMining` und `EarthHud`, Hinweistext `hint.hopperNoPort` nennt Port,
   Pufferlager und Sortierer (#185 b). Gefunden durch Fn07.
2. **Masten haben keinen Collider:** Im Abbaumodus und für M/T wurde ein Mast nur über seinen Fußpunkt am Boden
   erkannt. Zusätzlich zählt jetzt das Fadenkreuz auf dem Mast (`EarthMining.NodeOnRay`, 0,45 m um die Achse, #183).
   Gefunden durch Fn10.
3. **Belegbild:** Die Karte „Sammeltrichter“ hatte ein leeres, voll transparentes Bild. Neu gebacken; neuer Test
   `IconCoverageTests.NoBuildPictureIsEmpty` (#186).
4. **Belegbild:** Die Detailzeile zeigte „Stellfläche  Stellfläche 4 × 4 m (2 × 2“ doppelt und abgeschnitten. Die Texte
   `panel.size` und `panel.sizeGrid` tragen das Wort nicht mehr.
5. **Belegbild:** In der begehbaren Halle wuchs Gras durch den Boden, und das Gelände ragte über den 8 cm dünnen
   Hallenboden. Gras wird um gesetzte, versetzte und entfernte Gebäude und Teile neu gestreut
   (`GrassRenderer.Invalidate`, im Streaming-Budget); die Werkstatt steht 10 cm über dem höchsten Bodenpunkt statt
   12 cm eingesenkt (`BuildingCatalog.WorkshopFloorLift`), die Türschwelle liegt auf ebenem Boden bei rund 0,18 m (#186).
   Bestätigt nur durch die Belegbilder, kein Test.
6. **Belegbild:** Die markierte Zeile der Teleporter-Zielliste ragte über die Karte. Zeilenrand vergrößert.
7. **Dem01** las die HUD-Zeile zu früh (der HUD aktualisiert alle 0,08 s). Der Test wartet jetzt auf die Zeile;
   Testkorrektur, kein Spielfehler.
8. **Bediencheck im Build: Eine vom Boden aus gesetzte Bodenplatte verschwand im Gelände oder hing Meter in der
   Luft**, sobald man die Höhentasten nicht benutzte. Drei Ursachen in der Teilvorschau: Die Höhe des anvisierten Bodens
   wurde auf die nächste Ebene gerundet, also auch nach unten; für ein neues Baufeld galt „Ebene 0 = Boden“, obwohl die
   Ebene eines Feldes, das ein Nachbarfeld wegschiebt, am Zielpunkt Meter über dem Boden liegt (gemessen 4,0 m); beim
   Blick geradeaus wurde das neue Feld am Luftpunkt gegründet (gemessen 5,7 m über dem Boden). Jetzt gilt: erste Ebene
   auf oder über dem anvisierten Boden und dem Boden 2 m dahinter; ein neues Feld liegt 0,15 m über dem Boden unter
   dem Zielpunkt; ohne Deck unter den Füßen und ohne angezielte Fläche folgt die Ebene den Füßen bzw. dem Boden
   (`BuildPlanner.GroundLevel`, `FoundingLift`, #187). Neuer Test `ConstructionPlayTests.Con06` (zwei Fälle: Boden
   anvisiert, Blick geradeaus): Oberkante in Plattenmitte 1,19 m bzw. 0,65 m über dem Gelände, alle fünf Messpunkte
   darüber. Die Tests Con01–Con05 hatten das nicht gesehen, weil sie die Platte immer erst anheben.
9. **Belegbild:** Die markierte Zeile der Teleporter-Zielliste wuchs nur nach rechts (die Markierung skaliert um die
   linke obere Ecke). Der Drehpunkt der Zeilen liegt jetzt in der Mitte.
10. **`AcceptancePlayTests.T09`** war in den Abschlussläufen rot: Der Test bestellte noch auf den Ausgabepunkt am Tor
    und versperrte ihn mit einem Würfel; den Ausgabepunkt gibt es seit dem Werkstattumbau nicht mehr. Der Test bestellt
    jetzt an der Werkstatt und blockiert wie Wrk03 mit dem Spieler in der Bucht; alle Prüfungen (wartet, übersteht das
    Laden, keine zweite Buchung, Lieferung nach der Freigabe) sind geblieben. Testkorrektur, kein Spielfehler.

Vorbestehend und nicht behoben: Der Hinweis „Nächster Schritt“ (`tip.beam`) ist bei 1920 × 1080 abgeschnitten
(„…den Annahmetrichter anvisie“, auf allen Feldbildern zu sehen). Der Text stammt aus einem früheren Schritt; der
Layouttest prüft `tip.*`-Texte nicht.

## Messung 300 Teile

Test `ConstructionPlayTests.Con90_ThreeHundredPartsStayInsideTheFrameBudget` (Kategorie `Profiling`), Editor-PlayMode.
Aufbau: eine Plattform 3 m über dem Gelände mit einem Pufferlager darauf, darüber Bodenplatten in bis zu sechs
Geschossen, bis 300 Teile stehen. Einzelaufrufe als Mittel über 2 000 Wiederholungen, Systeme je Frame über 240 Frames
je Zustand. Drei Läufe am 04.12.2026; unten der letzte (Abschlusslauf, nach allen Korrekturen), Rohbericht
`Logs/QA-011-module.txt` (nicht im Repo).

```
Teile 300, Gebäude auf Deck 1
Setzen der 299 Teile samt Szenenobjekten: 39.0 ms gesamt · Folgeframe der Teileverwaltung: 0.00 ms
Ein Aufruf: Vorschauprüfung 0.1009 ms · Zielstrahl 0.0017 ms · Deck unter den Füßen 0.0012 ms · Rückbausperre 0.0002 ms · Teile über der Bauhöhe 0.3387 ms
Systeme je Frame (Teile + Gebäude + Strahlnetz), Mittel / Spitze: Leerlauf 0.043 / 0.076 ms · Teilvorschau 0.045 / 0.079 ms · Abbaumodus 0.047 / 0.089 ms
Ganzer Frame im Editor: Leerlauf 8.81 ms · Teilvorschau 7.80 ms · Abbaumodus 7.78 ms
Spielstand: 4.1 ms, 2803 Bytes, Teile gepackt in 1800 Zahlen
```

| Zustand | Systeme je Frame + Einzelaufrufe, die der Zustand je Frame höchstens macht | Budget (Plan §10, #173 f) |
| --- | --- | --- |
| Leerlauf | 0,043 ms | ≤ 1 ms → eingehalten |
| Teilvorschau | 0,045 + 0,101 (Prüfung) + 0,002 (Zielstrahl) = 0,148 ms; beim Gründen eines neuen Baufelds eine zweite Prüfung (#187): 0,249 ms | ≤ 1 ms → eingehalten |
| Abbaumodus | 0,047 + 0,002 (Zielstrahl) + 0,000 (Sperre) = 0,049 ms | ≤ 1 ms → eingehalten |

- Der Test prüft die drei Summen (ohne die zweite Prüfung beim Gründen) gegen 1 ms. Über die drei Läufe lagen die
  Mittel bei 0,043–0,047 ms und die Spitzen bei höchstens 0,255 ms.
- „Teile über der Bauhöhe“ (0,34 ms) läuft nur für die Absenkwarnung des Elevators, nicht je Frame.
- 299 statt 300 Teile in der Zeitmessung, weil die erste Plattform vor dem Start der Uhr steht.
- Spielstand: ganzer Stand der Testszene (gzip) mit Prüfung; 300 Teile belegen 1 800 Zahlen (6 je Teil). Der erste Lauf
  maß 26,5 ms, die beiden späteren 4,1 ms; der erste enthält vermutlich einmaligen Aufwand des ersten Speicherns.
- Nicht gemessen: Player-Build, Allokationen, GPU-Zeit der Teile. Die Bildzeit-Altlast aus QA-010 ist nicht Gegenstand
  dieses Schritts.

## Belegbilder

Ordner `Docs/Reports/QA-011/`. Die Bilder entstehen in den Tests selbst (`GameDriver.Evidence`, `EvidenceFrom`,
`EvidenceOfBuilding`), nur solange `Temp/ph-evidence` existiert (#186). Bilder aus einer freien Kamera zeigen im
Vordergrund das Werkzeug des Spielers, weil nur die Spielerkamera versetzt wird. Stand beim Schreiben dieses Berichts:

| Datei | Inhalt |
| --- | --- |
| `panel_spielbeginn_1_logistics.jpg` … `panel_spielbeginn_6_construction.jpg` | Pnl01, frischer Stand (Guthaben 0 Cr): je Reiter das Kartenraster, gesperrte Karten mit Schloss und Freischaltgrund |
| `panel_karte_pufferlager_gewaehlt.jpg` | Pnl04: Karte gewählt, Detailansicht mit Kosten, Freischaltung, Stellfläche „4 × 4 m (2 × 2 Felder)“, Limit, Kapazität und Ausbau „Stufe 1 → 2 · Kapazität 400 → 1600 m³“ |
| `panel_hotbar_zuweisen.jpg` | Pnl04: Überlagerung „Hotbar zuweisen“ mit den zehn Plätzen |
| `modell_buffer.jpg`, `modell_depot.jpg`, `modell_hangar.jpg`, `modell_pumphub.jpg`, `modell_sorter.jpg`, `modell_survey.jpg`, `modell_teleporter.jpg`, `modell_workshop.jpg` | Die acht gesetzten Gebäudemodelle, je ein Bild schräg von vorn (Geb01, Fn04, Fn09); keine beschriftete Sammelübersicht |
| `werkstatt_bucht_fertigung.jpg`, `werkstatt_bucht_fahrzeug_fertig.jpg` | Wrk01: HoverBike in der Bucht während und nach der Fertigung, Blick zum offenen Tor |
| `montage_1_Approach.jpg` … `montage_4_Depart.jpg`, `montage_5_freigegeben.jpg` | Wrk04: Riesenbohrer vor der Halle in den Phasen Anflug, Fahrwerk, Aufbau, Abzug und nach der Freigabe; Bildreihe statt Clip (kein ffmpeg auf dem Rechner) |
| `vermessung_marke_und_kompass.jpg` | Fn01 direkt nach E an der Station: Kompassmarke am rechten Rand geklemmt mit Material und Entfernung; die Lichtsäule liegt außerhalb des Bildes |
| `teleporter_zielliste.jpg` | Fn02: „Orbitalstation“, „Feldteleporter 1 · 60 m“, „Feldteleporter 2 · 74 m“ |
| `abbau_gebaeude_rot_markiert.jpg` | Dem01: Pufferlager ganz rot, HUD „Pufferlager · 250 Cr zurück · 3 m³ gehen in den Rucksack“ |
| `abbau_mast_markiert.jpg` | Fn10: Traktormast rot über das Fadenkreuz am Mast, HUD „Traktormast · 40 Cr zurück“ |
| `abbau_deck_gesperrt.jpg` | Con05: Plattform unter dem Lager bernsteinfarben, HUD „Plattform · Trägt: Pufferlager“; das Bild zeigt fast nur die Deckfläche |
| `konstruktion_treppe_zwei_decks.jpg` | Con02: zwei Plattformen mit Treppe, von außen |
| `konstruktion_puffer_auf_deck_ueber_grube.jpg` | Con03: Pufferlager auf der Plattform über der ausgehobenen Grube |
| `konstruktion_platte_am_boden_gezielt.jpg`, `konstruktion_platte_am_boden_geradeaus.jpg` | Con06: Bodenplatte ohne Höhentasten gesetzt, liegt knapp über dem Gras |
| `build_1_bauplan_offen.jpg` … `build_6_vorschau_beendet.jpg`, `build_bediencheck.txt` | Bediencheck im Windows-Development-Build, je Schritt ein Bild, dazu der Bericht |

Auf den Bildern nennt die Infozeile links weiter „B Sammeltrichter bauen (30 Cr)“, und die Strahlzeile in
`abbau_mast_markiert.jpg` endet mit „B/N“. Beides stimmt weiterhin: B startet die Strahlvorschau direkt (Tastaturkürzel
bleiben laut #174), N entfernt bzw. startet seit #183 den Abbaumodus. Vom Flächenräumer (neues Modell
`Machine_AreaSweeper`) gibt es kein Belegbild.

## Bediencheck im Windows-Development-Build

Schalter `-ph-check-bauplan` (`Core/BuildPanelCheck.cs`, nur Development-Build oder mit `-ph-dev`). Ablauf ohne Menschen:
Spielszene abwarten, Titel schließen, Preset `mid` und 5 000 Cr, dann **V → Mausklick auf den Reiter „Konstruktion“ →
Mausklick auf die Karte „Bodenplatte“ → „Platzieren“ → LMB → RMB**. Tasten und Maus sind eigene Geräte des Input
Systems mit eingereihten Ereignissen; die UI-Klicks laufen über den Mauszeiger und das EventSystem wie bei echter
Eingabe. Je Schritt ein Bild und eine Zeile in `report.txt` unter `<Spielstandordner>/bauplan-check`; Exitcode 0, wenn
alle Schritte bestehen, sonst 1. Es wird nie gespeichert oder geladen. Geprüft wird eine Bodenplatte, kein Gebäude.

Build: `Builds/QA-011-dev/PlanetHarvest.exe` (Windows x64, Development, 324 MB, über Unity MCP gebaut, 0 Fehler;
Szenen Boot und Earth wie in den Build Settings, Projekteinstellungen unverändert). Start mit
`-ph-check-bauplan -screen-width 1920 -screen-height 1080 -screen-fullscreen 0`. Drei Läufe:

1. **Lauf 1 hing auf dem Titelbild, ohne Bericht.** Der Titel hält die Spielzeit an, das Prüfskript wartete in Spielzeit.
   Das Skript wartet jetzt in Echtzeit; am Spiel wurde dafür nichts geändert.
2. **Lauf 2: Exitcode 0, alle Schritte bestanden – aber auf den Bildern war weder die Vorschau noch die gebaute Platte
   zu sehen** (Statuszeile „Ebene -3 m · Bauplatz frei“, danach „Platz belegt“). Die Platte lag im Gelände. Das ist
   Befund 8; der Check prüft Teilezahl und Buchung, nicht die Sichtbarkeit.
3. **Lauf 3 nach der Korrektur: Exitcode 0, rund 17 s.** Bericht (`Docs/Reports/QA-011/build_bediencheck.txt`):

```
OK    1. Vorbereitung (Entwickler-Preset mid, 5000 Cr) — ok
Bildschirm 1920×1080, Version 0.1.0, Development-Build True
OK    2. V öffnet den Bauplan — Menü Build
OK    3. Mausklick auf den Reiter Konstruktion — aktive Kategorie 5
OK    4. Mausklick wählt die Karte Bodenplatte, das Panel bleibt offen — gewählt floor
OK    5. Platzieren schließt das Panel und zeigt die Vorschau — Bodenplatte · 10 Credits  ·  Ebene -2 m · Bauplatz frei
OK    6. Linksklick baut genau ein Teil und bucht einmal — 1 Teil(e), 10 Cr (Preis 10 Cr)
OK    7. Rechtsklick beendet die Vorschau — aktiv None
Ergebnis: alle Schritte bestanden
```

Bilder `build_1_bauplan_offen.jpg` … `build_6_vorschau_beendet.jpg` (1920 × 1080, mit dem Wasserzeichen „Development
Build“). `build_3` zeigt den Bauplan auf dem Reiter Konstruktion mit der gewählten Karte Bodenplatte und der
Detailansicht (10 Cr, 4 × 4 m, „Höchstens 1024 Bauteile“); `build_5` die gebaute Platte knapp über der Wiese neben dem
Elevator, die Vorschau darüber rot mit „Platz belegt“. Das Guthaben im HUD zählt animiert herunter und zeigt in
`build_5` (0,6 s nach dem Klick) noch 5000, in `build_6` 4991; gebucht sind laut Bericht genau 10 Cr.

Nicht im Build geprüft: Gebäude (nur eine Bodenplatte), Controller, andere Auflösungen, Speichern und Laden.

## Testläufe

Abschlussläufe am 04.12.2026 nach der letzten Änderung am Spielcode (offener Editor über Unity MCP, je Zeile ein Lauf):

| Lauf | Filter | gesamt / bestanden / fehlgeschlagen | Dauer |
| --- | --- | --- | --- |
| EditMode | alle | 767 / 767 / 0 | 118 s |
| PlayMode A | `ConstructionPlayTests` (Con01–Con06, Con90), `BuildingFunctionPlayTests` (Fn01–Fn10), `HotbarPlayTests`, `UiLayoutPlayTests` | 26 / 26 / 0 | 296 s |
| PlayMode B | `BuildPanelPlayTests` (26), `BuildToolPlayTests`, `TractorBeamTests`, `FollowUpPlayTests` (Bld12, Bld13), `AcceptancePlayTests` (T01, T02, T03, T08, T09, T10, T11) | 42 / 42 / 0 | 450 s |
| PlayMode C | `PlacementPlayTests`, `GroundingPlayTests`, `WaterPlayTests`, `TeleporterDeckPlayTests`, `VehiclePlayTests`, `EarthEquipmentTests`, `DeveloperCheatPlayTests.Dev05`, Hotbar-Fall aus `ShippingPlayTests` | 16 / 16 / 0 | 83 s |
| Bediencheck im Build | `Builds/QA-011-dev/PlanetHarvest.exe -ph-check-bauplan` | 7 / 7 Schritte, Exitcode 0 | 17 s |
| `Tools/Validate-Repository.ps1` | – | bestanden (2620 Dateien, 1167 GUIDs) | – |

- Davor lief dieselbe Auswahl schon einmal (EditMode 767 / 767; PlayMode 43 + 14 + 14 grün, im vierten Lauf 10 von 11):
  rot war `AcceptancePlayTests.T09` wegen einer veralteten Testannahme (Befund 10 in QA-011), nach der Testkorrektur
  grün. Danach kamen noch die Korrekturen zu Befund 8 und 9 und der neue Test Con06; deshalb die Läufe oben.
- Nicht gelaufen: der vollständige PlayMode-Lauf und der Kampagnenlauf (so beauftragt), die übrigen Fälle aus
  `FollowUpPlayTests`, `DeveloperCheatPlayTests`, `ShippingPlayTests` und `AcceptancePlayTests`, alle nicht genannten
  PlayMode-Klassen.
- Die echten Spielstände (`expedition-crew-auto.json.gz`, `.bak`, `settings.json`) sind nach den Läufen und nach dem
  Build-Check bytegleich mit der Sicherung. `ProjectSettings/` ist unverändert (der Testlauf über Unity MCP schaltet
  `m_EnterPlayModeOptions` während eines PlayMode-Laufs um und stellt den Wert danach zurück).

Vorläufe während der Abnahme (offener Editor über Unity MCP, 04.12.2026, vor den Abschlussläufen):

- EditMode komplett: 766 / 766 grün (vor dem neuen Test `IconCoverageTests.NoBuildPictureIsEmpty`).
- PlayMode per Filter, jeweils grün: `BuildingFunctionPlayTests` 11 / 11 (Fn01–Fn10, Fn03 mit zwei Fällen),
  `BuildPanelPlayTests` 26 / 26, `ConstructionPlayTests` Con01–Con05 und Con90, `HotbarPlayTests`,
  `BuildToolPlayTests`, `TractorBeamTests`, `UiLayoutPlayTests`, die Bld-Fälle aus `FollowUpPlayTests`.
- Vorbestehend rot und unabhängig von diesem Schritt: `FollowUpPlayTests.Net03_AHostAcceptsThreeGuests`
  (`ExpeditionCrew.GuestCount` fehlt, siehe `Docs/STAND_2026-12-03b.md`).
- Kein vollständiger PlayMode-Lauf, kein Kampagnenlauf.

## Nur rechnerisch belegt (EditMode)

- **Hallendurchgang:** Tür (1,4 × 2,6 m), Weg von der Tür über den Fußweg in die Bucht, Tor frei bis zur lichten Höhe,
  Kopffreiheit, Boden und Dach: Strahlprüfungen am Modell (`BuildingModelTests.TheWorkshopIsAHallOneCanWalkAndDriveInto`).
  Im Spiel gelaufen ist nur die Ausfahrt durchs Tor.
- **Bucht und Montagezone:** Belegung durch Spieler und parkende Fahrzeuge, 15 Kandidaten der Montagezone außerhalb,
  nächste zuerst (`WorkshopLayoutTests`); Dauer, Phasen, Baugruppen und Drohnenbahnen (`AssemblyPhasesTests`).
- **Alte Werkstätten:** v18 → v19 mit `LegacyWorkshop` und Aufträgen an der Basis (`SnapshotV19Tests`), Umbau an Ort
  und Stelle bzw. Ablehnung bei Platzmangel (`BuildingRulesTests`, `BuildingLedgerTests`, `BuildingCatalogTests`). Der
  Umbau oder Rückbau nach dem Laden im Spiel (`ConvertLegacyWorkshops`) läuft in keinem PlayMode-Test.
- **Vermessung ohne Treffer:** nur, dass ein Ziel ohne Material ungültig ist und `Clear` das Ziel löscht
  (`CompassMathTests`); die Meldung selbst ist ungeprüft. Peilung, ±90°-Abbildung, Klemmen am Rand, Ziel hinter dem
  Spieler und Weiterspringen im Vorkommen zusätzlich in `CompassMathTests`.
- **Teleporterziele:** Nummerierung nach ID, Entfernungen, umgesetzte, abgeschaltete und haltlose Geräte stehen mit Grund
  in der Liste, `Resolve` lehnt verschwundene und fremde IDs ab (`TeleportTargetsTests`).
- **Konstruktion:** Katalog mit stabilen Zahlen, schwebende Platten, Stapeln in Geschossen, Kanten nur einmal belegt,
  Treppen, Preis/Erstattung, Sperre der tragenden Platte, räumliche Überlappung mit Gebäuden, Boxabfrage gegen
  Vollsuche, Baufeld gründen und freigeben, Speichern/Laden (`ConstructionTests`); Deckboden gegen Gelände
  (`DeckGroundTests`); Bauhöhe mit gedrehter Box, 1 cm Toleranz, Zählen der Überstände für die Absenkwarnung
  (`HeightLimitTests`). Rampe, Türrahmen und Eckteil stehen im Spiel nur als Karten (Pnl05) und als Modelle im
  Regelvolumen (`BuildingModelTests`).
- **Rückbauregeln:** Inhalt in Rucksack oder Kapsel, Erstattung, Folgen je Gebäude, gesperrter Trichter, geschützte
  Objekte, Robotersperre bei geänderter Flottengröße (`DemolishRulesTests`). Das ist die Regel hinter
  `robot_remove`; die Absicht selbst wird von keinem Test gesendet.
- **Kartenwerte und Bilder:** Werte aus den Regelklassen, Balken je Kategorie, Ausbauzeilen (`BuildCardFactsTests`);
  jedes Bild vorhanden, nicht leer, richtig benannt (`IconCoverageTests`); Modelle innerhalb der Stellfläche mit
  Punkten und Collidern, Vorschau ohne Collider (`BuildingModelTests`).
- **Hotbar und Spielstand:** feste Plätze, verdeckte Verknüpfung bleibt gespeichert, Validierung
  (`HotbarPinTests`); Verknüpfungen, Module, Decks, Gebäudeflags und Auftragsfelder über JSON und ihre Ablehnung bei
  kaputten Werten (`SnapshotV19Tests`).
- **Tastenhinweise:** je Steuerschema die gebundene Taste, Wechsel nach Umbelegung, keine neue Zeichenkette ohne
  Änderung (`InputHintsTests`).

## Offen und nicht geprüft

- **Werkstatt:** HoverHauler bestellen und ausfahren, Schwebe-Sammler, Kristall-Krabbler, Schaufelradbagger, Leviathan;
  versperrte Montagefläche; der Gang zu Fuß durch die Tür; Rückbau einer Werkstatt mit laufendem Auftrag; Umbau alter
  Werkstätten nach dem Laden im Spiel. Eine alte Werkstatt zeigt bis zum Umbau das neue Modell im alten Grundriss
  (#185 f).
- **Vermessung:** Meldung ohne Treffer; Sichtbarkeit unterirdischer Funde und der Lichtsäule.
- **Teleporter:** Ausweichpunkte bei verstellter Ankunft; ein Ziel, das umgesetzt oder abgeschaltet wird, während die
  Liste offen ist.
- **Konstruktion:** der Plan-Ablauf in einem Stück (Wand, Lager auf dem Oberdeck, Lager nach dem Abgraben und nach dem
  Laden bedienen); Rampe, Türrahmen und Eckteil im Spiel setzen; Einrasten an Seitenflächen und Zielstrahl zwischen Teil
  und Gelände unter festen Blickwinkeln (Plan §11). Konstruktionsteile werden nicht gegen Gelände oder Elevator geprüft
  (#185 e).
- **Bauhöhe:** exakt 0,5 m unter/über dem Limit; Bestandsschutz und Absenkwarnung mit Teilezahl im Spiel.
  Bohrroboter-Direktplatzierung und die Gastabsicht `robot_place` prüfen die Bauhöhe nicht (#185 d).
- **Wasserpumpe** über die Karte „pump“ des Bauplans.
- **Koop:** Keine der neuen Absichten (`module_place`, `module_remove`, `hotbar_pin`, `pump_remove`, abgesicherte
  `robot_remove`) und keine doppelte Gastanfrage wird von einem Test gesendet; nichts über zwei Instanzen oder zwei
  Rechner. `workshop_order` hat keinen eigenen Erwartungswert (#185 a).
- **Bedienung:** Controller nur als virtuelles Gamepad im Test (`FollowUpPlayTests.Bld12`: Steuerkreuz hoch öffnet
  den Bauplan, RB/LB wechseln den Reiter, A platziert, B bricht ab, nichts gebucht); kein echter Controller, die
  angezeigten Pad-Tasten nur in `InputHintsTests`.
- **Layout:** `UiLayoutPlayTests` prüft das Baupanel bei 1361 × 804 (und bei 1280 × 720 bis 3440 × 1440), auf Deutsch
  und Englisch, mit 75/100/150 % UI-Skalierung – aber nur den Reiter Logistik mit der Detailansicht der Lizenzkarte,
  den Reiter Konstruktion und die Hotbar-Überlagerung, jeweils im frühen Spielstand (2 Rohstoffe). Die Reiter
  Fahrzeuge, Roboter, Rohstoffe und Basis, die Werkstatt am Pult (`FieldMenu.Garage`), die Teleporterziele, das
  Roboterdepot und die HUD-Zeile des Abbaumodus sind nicht im Layouttest.
- **Spielgefühl:** Höhenwahl, Lesbarkeit der Karten, Farben und Tönung sind nicht von einem Menschen beurteilt.
- **Belege:** keine beschriftete Sammelübersicht der acht Modelle (kein Bildwerkzeug auf dem Rechner), kein Montageclip
  (kein ffmpeg), kein Bild des Flächenräumers.
- **Leistung:** Player-Build, Allokationen und GPU-Zeit der neuen Teile nicht gemessen.
