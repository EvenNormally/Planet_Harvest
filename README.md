# Planet Harvest

## Erster spielbarer Prototyp

Starte `Builds/Prototyp/PlanetHarvest.exe` oder öffne `Assets/_Game/Scenes/PlanetHarvest_Earth.unity` in Unity und drücke Play. Gespielt wird auf dem **Küstenplaneten** (r **340 m**, Umfang 2,1 km): einer festen, gebackenen Grundwelt, die für alle Spieler und auf jedem Rechner gleich ist (Küsten, Erzadern, Höhlen, Ruinen, Geheimnisse). Ein Drittel der Oberfläche ist Meer mit Sichelbucht, Klippen, Stränden und zwei Inseln; dazu der tiefe **Bergsee** zwischen Basaltwänden und der flache **Sporensee** mit Kupferpilzhainen und Leuchtufern. Ein Landgürtel führt einmal um den Planeten (zu Fuß ≈ 9 min). Drei Städte einer verschwundenen Zivilisation: die **Hafenstadt** knapp eine Gehminute vom Landeplateau (Türme, Kaistufen, Festmachringe, gekippter Schiffsrumpf), die **Schleusenstadt** am Bergsee (drei Schleusenkammern, Wartungsweg, gebrochener Aquädukt) und die **Hochstadt** über dem Sporensee (Zisternenhof, Wohnterrassen, Sternwarte). Erze liegen nach Tiefe wie bisher; nahe der Basis gibt es Kupfer-, Eisen- und Quarzadern und einen ersten Höhleneingang. Rechts vor dem Startpunkt steht der Space Elevator auf seiner 35-m-Plattform. Der Basis-Teleporter zur Raumstation steht auf einem Balkon am Außenring des Decks (hinter dem Annahme-Trichter, vom äußeren Laufweg aus begehbar); Fahrzeuge parken am Stellplatz der Basis auf dem Boden. Spielstände einer anderen Planetenbasis (z. B. der 150-m-Welt) werden mit Hinweis abgelehnt; die Datei bleibt erhalten.

**Grundwelt neu backen** (nur bewusst, ändert die Basisversion): im Editor **Planet Harvest → Welt → Küstenplanet neu backen**, im Batch `-executeMethod PlanetHarvest.Editor.WorldBakeTool.BakeFromCommandLine`. Modelle der Städte aktualisieren: **Planet Harvest → Modelle → Küstenstädte importieren** (liest `E:\Planet_Miner\BlenderExports\FBX\Coast*`).

| Eingabe | Aktion |
| --- | --- |
| WASD, Maus, Leertaste | Laufen, schauen, springen |
| Shift (Gamepad: linker Stick drücken) | Sprinten (×1,75) |
| F12 / F6 | Entwicklermodus: Panel / Fliegen (Editor, Development-Build oder Start mit `-ph-dev`). Im Panel: Teleport auch zu den Orten des Küstenplaneten (Kai, unterer Kai, dritte Schleuse, Werkstatt, Hochstadt, Sternwarte, Seen, erste Höhle). Nur Host/Solo: Teststände Anfang/Mitte/Endgame, Materialien in 1/10/100/1000 m³, Werkzeuge und Upgradestufen einzeln, Credits, Kampagnenstufe, Fahrzeuge, Baupläne, unendlicher Rucksack, Härte ignorieren (Handwerkzeuge schneiden jede Schicht; markiert den Spielstand wie die anderen Schalter) |
| **V** oder **7** (Gamepad: Steuerkreuz hoch) | **Bauplan** öffnen – überall zu Fuß, egal welches Werkzeug in der Hand liegt. Hotbar-Platz **7** ist ab Spielbeginn der Bauplan; Werkzeuge füllen die Plätze 1–6, Verbrauchsgüter und Scanner die freien Plätze ab 8. Taste **0** ist der zehnte Platz. Tastaturkürzel im Feld: **B** (Trichter/Mast), **J** (Roboter), **H** (Großroboter) starten die Vorschau direkt |
| Im Bauplan | Sechs Kategorien (Logistik, Fahrzeuge, Roboter, Rohstoffe, Basis, Konstruktion; **Tab**, LB/RB), darunter Karten mit Modellbild, Preis, den wichtigsten Werten und Sperrgrund. Ein Klick wählt eine Karte, rechts stehen Zweck, Kosten, Freischaltung, Stellfläche, Limit und der Ausbau als „Istwert → neuer Wert“. **Platzieren** (Enter, Doppelklick, Pad A) startet die Vorschau, **Hotbar zuweisen** (Pad X) legt den Eintrag auf einen freien Platz (Platz 7 und Werkzeugplätze sind gesperrt; gespeichert je Spieler), **Abbauen** (N) startet den Abbaumodus. **RMB / Esc / V** (B) schließen |
| In der Bauvorschau | **LMB / E** (RT / A) bauen, **RMB / Esc** (B) abbrechen, **V** (R3) zurück in den Bauplan, **R / Q** (RB / LB) drehen (Rastergebäude 90°, freie Geräte 15°), **G** (L3) Einrasten an/aus, **M** (X) anvisiertes Gebäude, Mast oder Roboter kostenlos umsetzen (Inhalt reist mit), **T** (Y) aufrüsten, **U** (Steuerkreuz rechts) Strahlstufe für neue Trichter/Masten (Mk I–III), **N** wechselt in den Abbaumodus. Rastergebäude rasten in **Baufelder** mit 2-m-Zellen ein; der Ghost zeigt das echte Modell, rot nennt genau einen Grund. Gezahlt wird einmal beim Bestätigen |
| Konstruktion (Bauplan, Kategorie „Konstruktion“) | Bodenplatte, Plattform, Treppe, Rampe, Wand, Türrahmen, Geländer, Eckteil. Teile **schweben frei** (kein Boden, keine Stütze nötig) und rasten im Baufeld auf Ober- und Seitenflächen ein. **Bild↑ / Bild↓** (Steuerkreuz hoch/runter) verschieben die Arbeitsebene um ein Geschoss (4 m), **Shift + Mausrad** um 1 m; zielt man ins Freie, sitzt die Vorschau in fester Entfernung auf der Arbeitsebene. Pufferlager, Sortierer, Vermessung, Feld-Teleporter, Depot, Pumpwerk, Hangar, Trichter und Masten dürfen auf Decks stehen, wenn die ganze Stellfläche belegt ist; sie verlieren dort nie den Halt, auch wenn das Gelände darunter abgebaut wird. Nichts darf höher reichen als die Oberkante der gebauten Turmkrone des Elevators („Zu hoch“) |
| Schwebeknoten (Bauplan, Logistik, ab Lizenz Mk IV) | Strahlknoten Mk IV, der **nie absinkt**: als Mast oder als erster Trichter einer Kette. In der Vorschau wählen **Bild↑ / Bild↓** (Steuerkreuz hoch/runter) die Schwebehöhe in 4-m-Schritten, **Shift + Mausrad** in 1-m-Schritten (0–12 m über dem anvisierten Boden); zielt man ins Freie, steht der Knoten am Zielpunkt. Höher als 12 m über dem Boden darunter wird abgelehnt („Zu hoch“). Aufrüsten eines bestehenden Masts auf Mk IV (**T**) lässt ihn an Ort und Stelle schweben. 40 m³ je Takt (4 800 m³/min), Reichweite 20 m |
| **N** (zu Fuß, in der Vorschau oder Schaltfläche „Abbauen“) | **Abbaumodus**: das anvisierte Objekt (Gebäude, Trichter, Mast, Roboter, Konstruktionsteil) wird als Ganzes rot markiert, der HUD nennt Name, Erstattung (100 %) und wohin der Inhalt geht (Rucksack, Rest als Frachtkapsel) oder den Sperrgrund (bernstein). **LMB** (RT / A) entfernt genau dieses Objekt, der Modus bleibt an; **RMB / Esc** (B) beendet ihn. Gesperrt: Trichter mit Masten („erst die Masten“), die Platte unter einer Maschine („Trägt: …“), Space Elevator und Basis-Teleporter |
| E an einem Gebäude, Trichter, Mast, Roboter oder einer Roboterkiste | Öffnet immer dasselbe **Fenster**: oben Name, Stufe und ein Satz, was das Gerät gerade tut und was fehlt, daneben der Knopf, der hilft. Links Zweck, Kennzahlen und Inhalt, in der Mitte die Einstellungen, **Verbindungen** (Partner aus einer Liste wählen, lösen, zeigen) und „So geht's“, rechts die Aktionen: Hauptaktion, An/Aus, Ausbauen, Versetzen, Abbauen (zweiter Klick bestätigt). **E im Fenster** führt die Hauptaktion aus, **Esc** (B) schließt. Anvisierte Geräte zeigen immer drei Zeilen: Name, Zustand, Taste |
| Was die Gebäude können | **Werkstatt** (begehbare Halle 14 × 12 m mit Tor, Tür und Vorfeld; das Fenster öffnet auch von außen): Fahrzeugliste – bestellen, nächste Stufe kaufen, stornieren (100 % zurück). HoverBike, Schwebe-Sammler und HoverHauler entstehen in der **Innenbucht**; einsteigen und durch das Tor hinausfahren. Riesenbohrer, Kristall-Krabbler, Schaufelradbagger und Leviathan werden **vor der Halle von 2–4 Baudrohnen montiert** (markierte Zone, 24–90 s; Fahrwerk, Aufbau, Abzug, Freigabe). Ist Bucht oder Fläche belegt, wartet der bezahlte Auftrag mit sichtbarem Grund. **Pufferlager**: Rucksack ein- und auslagern. **Sortierer**: Menü „Sortierregeln“ (je Auslass A/B/C Aus, Filter, Anteil oder Rest; Vorlagen 50/50 und „Alles auf A“). **Zusammenführer** und **Drohnenempfänger**: Inhalt in den Rucksack. **Drohnensender**: Drohnenroute einstellen (Empfänger, Materialien, Startregel, an/aus). **Vermessungsstation**: „Nächsten Fund zeigen“ markiert das nächste Vorkommen – Lichtsäule in Materialfarbe mit „Material · Entfernung · Tiefe“ in der Welt und dasselbe Ziel im Kompass (am Rand als Pfeil); abgebaut springt die Marke zum Rest des Vorkommens oder verschwindet. **Feld-Teleporter**: zur Basis oder zu einem anderen Feld-Teleporter. **Basis-Teleporter**: Zielliste mit Orbitalstation und jedem Feld-Teleporter („Feldteleporter 2 · 212 m“). **Roboterdepot**: Arbeitsfläche, Tiefe und Materialfilter der Roboter wählen, Roboter zurückrufen. **Hangar**: Drohnen an/aus. Ein Gebäude **ohne Halt** (rote Lampe) senkt der Knopf „Absenken“ in 3 s auf den nächsten Boden ab |
| E an einer Frachtkapsel | Inhalt in den Rucksack übernehmen (auch teilweise). Kapseln entstehen beim Rückbau gefüllter Bauten und schweben ortsfest |
| Drohnenhangar (ab Auftrag 10) | Die Drohnen fliegen selbstständig zu **schwebenden Inseln** (abgetrennte Geländestücke) und Frachtkapseln, bauen sie ab und liefern direkt in die Container. Blick auf den Hangar zeigt Zahl, Zustand und freie Inseln |
| Im Wasser: WASD, Leertaste, C / Strg (Gamepad B) | Schwimmen, auftauchen, abtauchen; unter Wasser folgt die Bewegung dem Blick |
| Wasser abpumpen (Bauplan, Kategorie Logistik) | **Uferpumpe** ans Ufer stellen (saugt bis 24 m weit und 6 m tief), **Schwimmpumpe** direkt aufs Wasser (mindestens 1,2 m tief, sinkt mit dem Pegel), **Saugturm** für große Tiefe (60 m weit, 34 m tief), **Kugeltank** als Speicher, **Pumpwerk** beschleunigt alle Pumpen. Jeder See und das Meer haben einen eigenen Pegel, der mit jedem geförderten m³ sinkt, bis der Grund trocken liegt. Wasser läuft nur über **Wasserstrahlen** (Karte „Wasserstrahl“: Saugmast plus Traktormasten, gleiche Stufen und Lizenz): verknüpfte Pumpen und Kugeltanks in 12 m (Schwimmpumpe 64 m) speisen den Saugmast, die Kette endet an einem Kugeltank oder am **Wasseranschluss** des Lifts (Standrohr am Plattformrand neben der Rampe). Dort geht das Wasser sofort in die Lieferung, es gibt keinen Wassercontainer. Meldet eine Pumpe „trocken“, kostenlos näher ans Wasser umsetzen. **E** an der Pumpe entnimmt den Tank in den Rucksack |
| K | Charakter (Fähigkeitenbaum, Reiter Bewegung / Tragen & Liefern / Sensorik): jede Stufe mit Credits kaufen (je Spieler) |
| Q | Seitenschub (Fähigkeit „Seitenschub“): schnellt dich in Laufrichtung, Ladungen und Abklingzeit je Stufe. Gesperrt im Baumodus (dort dreht Q die Vorschau), in Menüs, auf Fahrzeugen und am Grav-Lift |
| Leertaste in der Luft halten | Schubdüsen (Fähigkeit „Schubdüsen“): steigen, solange Treibstoff da ist; der HUD zeigt Ladungen und Treibstoff |
| X | Erzpeilung (Fähigkeit „Erzpeilung“): Richtung, Entfernung und Tiefe zum nächsten Erz, Markierung für 8 s; Stufe 2 bevorzugt Auftragsmaterial. Ohne Peilung, mit Erzsonar: nächstes Erz mit Entfernung |
| (passiv) | Rucksack-Uplink (Fähigkeit „Rucksack-Uplink“, ersetzt das frühere Fernentladen mit U): fördert den Rucksack überall auf dem Planeten in die Elevator-Container, auch im Fahrzeug und mit offenem Menü; auf der Station und in der Pause ruht er. Ist ein Auftragsrest komplett im Container, geht er automatisch hoch. Die Taste U ist entfallen |
| E an den Automaten auf der Station | Minispiele Schrottball und Frachtamt 7-B (A/W/D, Leertaste; Esc zurück) |
| Linke Maustaste klicken | Ein Klick ist ein Einstich mit dem ausgerüsteten Werkzeug (Muster und Härte je Werkzeugstufe). **Halten** baut nur mit Dauerwerkzeugen (Saugrüssel, Doppelrotor) fortlaufend ab |
| Hotbar-Kachel „Dynamit“ + linke Maustaste, oder G | Dynamitstange werfen (Startbestand 0; ab Auftrag 3 an der Bank für 12 Cr je Stange, max. 20; bricht bis Härte 2). Sie klebt am Gelände und sprengt nach 3 s einen Krater (r 3,5 m, mit „Sprengladung“ bis 5,5 m); geschützte Zonen bleiben stehen, Spieler in der Nähe werden weggestoßen. Das Material landet im Rucksack, der Rest geht direkt in den Orbit. Nachschub (5 Stück) und Sprengladung an der Bank der Station, Reiter Upgrades |
| R oder Steuerkreuz rechts | Werkzeugoption der aktuellen Stufe wechseln (z. B. Formkopf des Handbohrers: Mulde, Tunnel, Scheibe). Phasen-Zerleger ab Stufe 2: Profil rund / eckig / Rampe. Restscanner in der Hand ab Stufe 1: Materialfilter. Im Riesenbohrer ab Ausbau 1: Röhren- / Rampenprofil |
| 1–4 oder Mausrad | Werkzeug oder Materialprobe in die Hand nehmen |
| E am passenden Behälter | Material aus dem 24-m³-Rucksack umladen. Volle Behälter starten automatisch. Erneut E mit leerem Materialfach verschickt eine Teilladung bei freiem Lift. Mit jedem abgeschlossenen Akt steigt die Logistikstufe: alle Container und damit jede Kabinenfahrt fassen das 4- / 10- / 25- / 100- / 250-Fache (Stein 12 → 3 000 m³) |
| E an der Werkbank | Für gemeinsame Liefererlöse einen persönlichen Bohrer kaufen |
| Tab oder I | Inventar und Crew-Menü öffnen |
| F5 / F9 | Expedition speichern / letzten Speicherpunkt laden |
| F3 | Bildrate einblenden |
| B, dann LMB oder E | Nach dem Landevertrag einen Sammeltrichter setzen, dann Traktormasten in Richtung Elevator bauen. **Auf einen Port am Plattformrand zielen** (bis 24 m): die Vorschau rastet auf einen freien Mastplatz davor ein und zeigt den Strahl zum Port. Mit dem Anschluss übernimmt der Trichter das Material des Ports (Anzeige über dem Trichter); jeder Port nimmt nur sein Material, je Port eine Kette. Danach startet B eine neue Kette. Ein neuer Trichter verknüpft die Quellen in seiner Reichweite (Lager, Kisten, Auslässe), der letzte Mast setzt das Ziel. |
| O (Verknüpfen) | Knopf „Verknüpfen“ im Baupanel oder **O**: Trichter anvisieren und Linksklick wählt die Kette und zeigt ihre Quellen, ein Mast wählt ihr Ziel. Dann eine Quelle (Pufferlager, Roboterkiste, Zusammenführer, Sortierer-Auslass, Drohnenempfänger, Pumpe, Kugeltank) bzw. ein Ziel (Port, Lager, Zusammenführer, Sortierer, Drohnensender, Kugeltank) anvisieren: **Linksklick** verknüpft oder löst, **Rechtsklick** geht zurück. Eine Kette hat bis zu 8 Quellen und genau ein Ziel; eine Quelle darf mehrere Ketten speisen. Strahl mint = möglich, rot = Grund im HUD (Reichweite, Medium, Kreislauf). Eine Roboterkiste versetzt man hier: Kiste anvisieren, Linksklick, Boden anvisieren, Linksklick |
| Roboterkiste | Jeder Roboter stellt beim Setzen eine Kiste an den Rand seiner Zone und lädt nur dort ab; ist sie voll, wartet er. Verknüpfte Ketten ziehen aus ihr (12 m), **E** öffnet das Fenster des Roboters, dort leert „In den Rucksack“ die Kiste. Lampe mint = Kette zieht, bernstein = voll, violett = Material, das keine verknüpfte Kette nimmt |
| Zusammenführer, Sortierer, Drohnen | **Zusammenführer** (ab Auftrag 3): bis zu 4 Ketten hinein, eine hinaus. **Sortierer**: eine Kette hinein, drei Auslässe A/B/C mit eigenen Regeln. **Drohnensender** (ab Auftrag 5) schickt, was seine Ketten bringen, mit 1–3 Kurierdrohnen (20–40 m³ je Flug) zu einem **Drohnenempfänger** irgendwo auf dem Planeten; alle Routen auch über „Drohnenrouten“ im Versandterminal des Lifts |
| Strahlketten Mk I–III | Jeder Trichter und Mast hat eine Stufe für den Abschnitt, den er sendet: 120 / 480 / 1 920 m³/min, Reichweite 8 / 12 / 16 m. Die Kette ist so schnell wie ihr langsamstes Stück; der Blick auf Trichter oder Mast nennt Durchsatz, Engpass und Rückstau. Pufferlager, Zusammenführer und Drohnensender nehmen als Kettenziel jedes Material, der Sortierer alles, was einer seiner Auslässe ausgibt (bis 200 m³ Wartemenge) |
| E am Riesenbohrer / Schaufelradbagger (Bank, ab Auftrag 5 / 8) | Einsteigen (Kamera hinter dem Fahrzeug). **WASD** fahren, **F** oder **linke Maustaste halten** graben, **Leertaste / C** Bohrneigung (Riesenbohrer, bohrt 8-m-Röhren auch in Berge und nach unten; **R** wechselt ab Ausbau 1 zum Rampenprofil 12 × 6 m, ±12°). Der Schaufelradbagger trägt 12 m breite Bahnen auf einer festen **Arbeitsebene** ab: der erste Stand setzt sie, auf anderer Höhe **C 1 s im Stand halten**, um sie zu verlegen; auf unebenem Stand gräbt er nicht. Zu harte Schichten für die aktuelle Ausbaustufe meldet der HUD („Zu hart für diese Stufe“). Ausbaustufen je Fahrzeugtyp an der Bank (Garage), sie gelten nur für diesen Typ. Das Material landet im Laderaum (1500 / 4000 m³); voll = Graben stoppt. **E** in der Nähe eines angeschlossenen Sammeltrichters lädt ab (jeder Trichter nimmt sein Port-Material), sonst Absteigen hinter dem Fahrzeug |
| E am Schwebe-Sammler / Kristall-Krabbler (Bank, ab Auftrag 4 / 10 und 200 m³ Kristall im Orbit) | **Schwebe-Sammler:** schwebt mit 2,4-fachem Tempo; volle Rucksäcke (ab 75 %) aller Spieler im Umkreis von 30 m leeren sich in seinen Laderaum (400 / 800 / 1600 m³ je Stufe). **L** (Steuerkreuz runter) ruft den geparkten Sammler herbei. **E** am Elevator sortiert den Laderaum über die Annahme in die Container, an einem Sammeltrichter lädt E dessen Material ab, sonst Absteigen. **Kristall-Krabbler:** läuft auf sechs Beinen über bis zu 3,5 m hohe Stufen; **F** / linke Maustaste halten löst eine 14 m breite, 5 m hohe Schneise in den Laderaum (6000 / 12 000 / 24 000 m³), **Leertaste / C** Sohle hoch/tief; **E** lädt an Trichtern oder am Elevator ab (alle Materialien sortiert). Stufen für beide an der Bank (Fahrzeugkarte) |
| E am Leviathan (Bank, ab Auftrag 16 und 200 m³ Kernmaterial im Orbit) | Endgame-Fahrzeug: **schwimmt durch Fels**, **WASD** fahren und drehen, **Leertaste / C** steigen und sinken (bis 30 m über die Oberfläche). **F** / linke Maustaste halten: der Schlund frisst eine Kugel von 16 / 20 / 24 m Radius (Stufe an der Bank) und schickt alles **direkt in den Orbit** (zählt für Aufträge und Quote, keine Volumen-Credits). **E** steigt ab |
| **J** / **H** bzw. Bauplan „Roboter“ | **Abbauroboter** setzen. Auf dem Gelände liegt das **Zonenraster**: die eigene Zone grün oder rot, belegte Zonen orange, dazu der Umriss der Säule bis zur gewählten Tiefe. Zonen überschneiden sich nie. Zielt man auf eine belegte Zone, springt die Vorschau **bündig** auf das freie Nachbarfeld (**G** schaltet das Einrasten ab). **R / Q** oder Mausrad drehen den Roboter, **Shift + Mausrad** ändert die Zonengröße, **Bild↑ / Bild↓** die Tiefe, **U** den Materialfilter (Präzisionsroboter). Der Roboter startet sofort, der Modus bleibt für den nächsten offen. Abgebaut wird im Abbaumodus (**N**), umgesetzt mit **M** |
| Robotertypen | **Präzisionsroboter** (ab Auftrag 3, 80 Cr): rund 8 m breite Zone, 240 m³/min, Trichter 48 m³, Materialfilter; 1 / 3 / 5 Stück je nach Depot. **Flächenräumer** (ab Auftrag 5, 600 Cr, braucht ein Depot): rund 15 oder 31 m, 900 m³/min. **Großroboter** (ab Auftrag 6, 1 200 Cr, bis zu 6): rund 31 oder 61 m, 6 100 m³/min, Trichter 600 m³. Jeder räumt seine Säule Schale für Schale bis zur gewählten Tiefe, bis zu hartem Fels oder bis zur Kernschale. Mit Depot Stufe 2 schneiden alle ab Auftrag 5 Härte 3 und ab Auftrag 9 Härte 4. Entladen wird an Trichtern und Pufferlagern in 7 / 12 / 16 m ab Zonenrand; Material ohne Abnehmer landet in einer **Frachtkapsel** am Zonenrand. E am Roboter startet oder stoppt ihn und übernimmt seine Ladung |
| Beim Mastbau ins Freie zielen | Mast in der Luft setzen. Er fällt zum nächsten Boden und rutscht beim Untergraben nach. |

**Plattform senkt sich.** Wird der Boden unter der Plattform abgebaut (mindestens die Hälfte der Teleskopbeine hängt 2 m über dem Boden), warnt der Elevator 3 s (Sirene, Leuchtfeuer, Hinweis) und senkt die Plattform mit allem darauf auf den höchsten verbleibenden Boden. Der freigelegte Teil des Ankerpfeilers geht direkt in den Orbit. Kabinenfahrten warten so lange. Verbundene Ketten bleiben verbunden, solange der Port in Reichweite bleibt; sonst blinkt der Port bernstein. Die Warnung nennt, wie viele Ketten ihren Port verlieren; eine getrennte Kette verbindet sich wieder, sobald ein weiterer Mast gesetzt, der letzte Mast umgesetzt oder aufgerüstet ist.

**Wegbrechender Untergrund.** Nichts wird zerstört und kein Material geht verloren. Trichter und Masten sinken selbst zum nächsten Boden; reißt dabei eine Verbindung, bleiben die Pakete in der Kette stehen, bis sie wieder in Reichweite ist. Rastergebäude zeigen ihren Halt: ab 75 % tragend, 40–75 % gefährdet (bernstein, läuft weiter), darunter ohne Halt (rot, pausiert, Inhalt bleibt) – dann absenken (E), umsetzen (M) oder im Abbaumodus (N) rückbauen. Was auf einem Konstruktionsdeck steht, verliert den Halt nie. Roboter schweben und arbeiten weiter. Beim Finale kehrt die Flotte zurück, und alle Puffer werden einmal abgerechnet.

**Mehrspieler über Steam (bis zu 4).** Steam muss laufen. Im Titel **Mehrspieler** wählen: Es entsteht eine Lobby nur für Freunde, und der Lobbyraum öffnet sich. **Freunde einladen** öffnet das Steam-Overlay; Eingeladene nehmen die Einladung in Steam an (auch aus einem laufenden Solospiel, das vorher automatisch gesichert wird) und erscheinen als Aliens mit ihrem Steam-Namen im Raum. Der Host geht zur Startkonsole und drückt **E**: **Neue Expedition** oder **Spielstand laden**, dann laden alle den Planeten. Wer später einer laufenden Expedition beitritt, landet direkt auf dem Planeten. **Esc** gibt im Lobbyraum die Maus für die Knöpfe frei, **Verlassen** führt zurück zum Titel. Eine andere Spielversion wird schon vor dem Verbinden abgelehnt. Wer zurückkommt, bekommt seinen Platz mit Rucksack und Werkzeugen wieder.

**LAN-Test ohne Steam.** `PlanetHarvest.exe -harvestLobbyHost` öffnet den Lobbyraum als Host über TCP 24781, `PlanetHarvest.exe -harvestLobbyJoin 127.0.0.1` (oder die LAN-IP) tritt bei; ab dort gilt derselbe Ablauf.

**Direkt über IP (bis zu 4).** Beide starten dieselbe Version; der Host lehnt einen Gast mit anderer Spielversion (Spielstandversion) mit Hinweis ab. Im Inventar wählt einer **Crew hosten**, der andere trägt die erreichbare IP des Hosts ein und wählt **IP beitreten**. Für zwei Instanzen auf demselben Rechner gilt `127.0.0.1`. Direktverbindung über TCP-Port 24781 (für `-harvestHost`/`-harvestJoin` per `-harvestPort <n>` änderbar), im LAN über die lokale IP. Bis zu drei Gäste; ein Gast kann nach einer Unterbrechung seinen Crewplatz wieder übernehmen. Der Host verwaltet Gelände, Lift und Credits. Jeder Spieler hat einen eigenen Rucksack und eigene Werkzeugkäufe.

**Speicherpunkte.** F5 sichert alle Crewplätze samt Inventaren, Positionen, Werkzeugen, Bohrformen und laufender Fracht. Beim Trennen einer verbundenen Crew legt der Host einen zusätzlichen automatischen Speicherpunkt an. F9 lädt den jüngsten manuellen oder automatischen Stand. **Autosave** (solo und Host): alle 5 Minuten Spielzeit und nach jedem abgeschlossenen Auftrag; Intervall in den Einstellungen (Aus / 5 / 10 / 15 min). Er wartet, solange die Plattform absinkt, das Finale läuft oder Ladungen fliegen. Die Dateien liegen unter `Application.persistentDataPath` (Windows: LocalLow im Firmen-/Produktordner), im Batch-Test im temporären Unity-Cache. Nach dem Verlassen einer fremden Sitzung kehrt der Gast in seine vorherige lokale Welt zurück.

## Voraussetzungen

| Werkzeug | Festgestellter Stand |
| --- | --- |
| Unity Editor | **6000.3.28f1**, Revision 8f082d2fe476 |
| URP | 17.3.0 |
| Input System | 1.20.1, aktiviert |
| Unity Test Framework | 1.6.0 |
| Pipeline für Editor-Automation | 0.10.0-exp.1 |
| Git / Git LFS | 2.53.0.windows.1 / 3.7.1 |
| Codex CLI | 0.163.0, ChatGPT-Anmeldung vorhanden |
| Offizielles Unity-Plugin | 0.1.8-beta, installiert und aktiviert |
| Unity CLI | 1.0.0-beta.16 |

Editorversion nicht eigenmächtig aktualisieren. Vollständige Paketauflösung steht in
`Packages/manifest.json` und `Packages/packages-lock.json`.
Vorhandene Template-Pakete, einschließlich AI-Preview-Paketen, bleiben erhalten.

## Einstieg

```powershell
git clone https://github.com/EvenNormally/Planet_Harvest.git
cd Planet_Harvest
git lfs install --local
git lfs pull
```

In Unity Hub diesen Ordner unter Projects hinzufügen und mit **6000.3.28f1** öffnen.
Die vollständige Anleitung steht in [SETUP.md](SETUP.md).

## Struktur

Eigener Code und eigene Assets: `Assets/_Game/`.
Bereiche: Core, Player, Planets, Voxel, Mining, Resources, Logistics, Economy,
Progression, UI, Audio, Art (Materials/Models/Textures/Shaders), Prefabs, Scenes,
ScriptableObjects, Editor, Tests (EditMode/PlayMode).
Drittanbieter gehören nach `Assets/ThirdParty/`; bestehende Template-Assets bleiben an ihrem Ort.

**Achtung:** Unity behandelt Ordner namens `Resources` speziell. `Assets/_Game/Resources`
enthält die Shader `EarthSky`, `FieldFinish` und `LakeWater`, die per `Resources.Load`
geladen werden und deshalb dort bleiben müssen. Große Terrain- oder Art-Daten nicht in
Resources legen.

## Zusammenarbeit und Prüfung

`main` ist stabil; Features auf `feature/...`, Fehler auf `fix/...`, Dokumentation auf
`docs/...`. Änderungen per Pull Request mit Review des zweiten Entwicklers.
Details: [CONTRIBUTING.md](CONTRIBUTING.md), verbindliche Agent-Regeln: [AGENTS.md](AGENTS.md).

```powershell
powershell -File Tools/Validate-Repository.ps1
unity test . --mode EditMode --output Logs/editmode-results.xml
unity test . --mode PlayMode --output Logs/playmode-results.xml
```

Vor Batch-Tests den interaktiven Editor regulär schließen. CI prüft die Repositorystruktur;
Unity-Lizenz und Editor-Tests werden lokal geprüft. Kein Cloud-Unity-Test wird vorgetäuscht.

Maßgebliches Design-Dokument ist
[Docs/Design/Planet_Harvest_Spieldesign_und_Entwicklungsplan.docx](Docs/Design/Planet_Harvest_Spieldesign_und_Entwicklungsplan.docx)
(Konzeptversion 1.0); bei Widersprüchen zu älteren Markdown-Dokumenten gilt dieses.

Weitere Dokumente: [Aktuelle Spielrichtung](Docs/CURRENT_GAME_DIRECTION.md), [Architektur](ARCHITECTURE.md),
[Spielkonzept](Docs/GAME_CONCEPT.md), [Codex-Implementierungsplan](Docs/IMPLEMENTATION_PLAN.md),
[Roadmap](DEVELOPMENT_ROADMAP.md), Archiv: [Spielidee (historisch)](Docs/Archive/GAME_DESIGN.md),
[Prüfbericht](Docs/Archive/SETUP_REPORT.md).
