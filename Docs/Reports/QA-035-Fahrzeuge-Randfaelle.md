# QA-035 · Fahrzeuge: Randfälle

30.12.2026, macOS, Unity-Editor 6000.3.28f1, Tests über Unity MCP. Branch `fix/fahrzeuge-randfaelle` (von `feature/tutorial`),
nicht eingecheckt. Spielstand (v37) und Netzformat unverändert.

Auftrag: alle sieben Fahrzeuge (Schwebe-Bike, Schwebe-Transporter, Schwebe-Sammler, Riesenbohrer, Schaufelradbagger,
Kristall-Krabbler, Leviathan) in Abbau, Fahrt, Entladen und Randfällen prüfen, Fehler dokumentieren und beheben.

Vorgehen: (1) vorhandene Fahrzeugtests als Ausgangslage, (2) drei lesende Durchsichten des Codes (schwere Fahrzeuge,
Schwebefahrzeuge und Laderaum, Koop/Spielstand/Aufträge), (3) jeder Verdacht als Test im laufenden Spiel nachgestellt
(`Tests/PlayMode/VehicleEdgeCasePlayTests`, 18 Fälle). **Ein Verdacht zählt hier nur als Fehler, wenn sein Test ihn vor der
Korrektur gezeigt hat.** Was nicht nachgestellt wurde, steht unter „Offen“.

## Ergebnis

19 Fehler gefunden und nachgestellt, 19 behoben. Jeder der 18 Tests war vor seiner Korrektur rot und ist danach grün
(Läufe siehe unten). Dazu eine Beobachtung, die sich als Testfehler erwies (B-01), und acht offene Punkte.

| Schwere | Anzahl | Kennungen |
|---|---|---|
| hoch (Spielstand, festsitzen, Material ohne Zutun) | 8 | F-03, F-08, F-10, F-11, F-13, F-16, F-17, F-18 |
| mittel (Fahrzeug weg oder im Weg, falsche Zusage) | 8 | F-01, F-02, F-04, F-05, F-09, F-12, F-14, F-19 |
| niedrig (Bedienung, Meldung) | 3 | F-06, F-07, F-15 |

## Fehler

Messwerte stammen aus den Protokollzeilen `[QA-035]` der Tests, „vorher“ aus dem Lauf vor der Korrektur.

### Schwebefahrzeuge (Bike, Transporter, Sammler)

| Nr. | Fahrzeug | Schritte | Erwartet | Vorher | Ursache | Nachher | Test |
|---|---|---|---|---|---|---|---|
| F-01 | Bike, Transporter, Sammler | In einer Höhle (Boden 18 m unter der Oberfläche) mit **E** absteigen | Fahrzeug steht neben dem Fahrer | Fahrzeug stand 16,6 m über dem Fahrer an der Oberfläche, außer Reichweite | `VehicleBay.Dismount` suchte den Stellplatz über `PlanetPlacement.Site`, das den Boden von außen (vom Orbit her) sucht | Fahrzeug bleibt auf der Höhe des Fahrers, höchstens 5 m entfernt, **E** steigt wieder auf | `Edge01` |
| F-02 | Sammler | In derselben Höhle mit **L** rufen | Landet beim Rufer oder lehnt ab | Meldung „kommt“, Landung 16,9 m über dem Rufer | `VehicleBay.TryCall`, dieselbe Suche von außen | Landet beim Rufer (unter 9 m, in Einstiegsreichweite) oder lehnt ab, wenn dort kein ganzer Stellplatz ist | `Edge02` |
| F-03 | alle drei | Über einem schmalen, tiefen Schacht absteigen (kein Platz ringsum hat alle Bodenproben) | Gültiger Stellplatz | Fahrzeug im Planetenzentrum, Drehung (0,0,0,0); `VehicleBay.Validate` wirft „Ungültiges Fahrzeug.“, **Speichern ist danach gesperrt** | Abgelehnte Ergebnisse von `PlacementService.Evaluate` trugen keine Pose; `Dismount` übernahm sie trotzdem | Abgelehnte Ergebnisse tragen den Zielpunkt samt Drehung; `VehicleBay.Rest` nimmt nur ganze Stellplätze, sonst den Boden senkrecht darunter | `Edge03`, EditMode `PlacementServiceTests.OverhangWithoutGroundIsRejected` |
| F-04 | alle drei | Auf dem Deck der Kanone absteigen | Fahrzeug steht auf dem Deck | 3,3 m unter dem Deck, im Sockel | Stellplatzsuche kennt nur das Gelände | Tragende Böden (Deck der Kanone, Konstruktionsdecks, Hallenböden) zählen zuerst (`VehicleBay.FloorUnder`) | `Edge04` |
| F-05 | alle drei | Direkt an einem geparkten Fahrzeug absteigen | Zwei Fahrzeuge nebeneinander | Beide am selben Punkt (Abstand 0,0 m) | Die Suche prüfte geparkte Schwebefahrzeuge nicht (sie haben keinen Kollider) | Regel `hoverParking` gilt auch beim Absteigen und Rufen (`VehicleBay.FreeSite`) | `Edge05` |
| F-06 | alle | Auf dem Teleporterfeld sitzend **E** drücken | Absteigen (die Meldung sagt „Erst absteigen (E)“) | **E** öffnete nichts und stieg nicht ab: Auf dem Feld kam man nicht mehr vom Fahrzeug | `EarthMining`: das Feld fing **E** vor dem Fahrzeug ab | Im Sattel gehört **E** dem Fahrzeug, auch auf dem Feld | `Edge06` |
| F-07 | Sammler | Sammler rufen, während er fliegt wird gespeichert (Autospeichern) | Flug läuft weiter | Der Anflug brach ab, der Sammler stand sofort am Ziel | `VehicleBay.Capture` setzte `calling` zurück, obwohl es nur liest | `Capture` ändert nichts mehr; nur ein volles `Restore` beendet den Flug | `Edge07` |
| F-08 | alle | Entwicklermodus: Teststand nimmt ein ausgebautes Fahrzeug weg, danach speichern | Gültiger Stand | `Validate` wirft „Ungültige Fahrzeugstufe.“ (nicht im Besitz, Stufe 2) | `VehicleBay.SetOwned(false)` ließ die Stufe stehen | Stufe geht mit dem Besitz auf 0 | `Edge08` |

### Schwere Fahrzeuge (Riesenbohrer, Schaufelradbagger, Kristall-Krabbler, Leviathan)

| Nr. | Fahrzeug | Schritte | Erwartet | Vorher | Ursache | Nachher | Test |
|---|---|---|---|---|---|---|---|
| F-09 | Riesenbohrer | Abbauart Rampe, 22 s schräg abwärts bohren, **E** | Fahrer steht frei im Tunnel | Tunnel 11,3 m tief: Fahrer teils im Fels (1 von 3 Punkten), Decke 0,6 m über ihm | `HeavyVehicleDriver.Release` setzte ihn fest 1,3 m über der Kettenhöhe hinter die Maschine; hinter einer abwärts fahrenden Maschine liegt der Boden höher | Der Boden wird gesucht (`ExitPose`, `Stand`): 0 von 3 Punkten im Fels, Decke 5,6 m | `Edge09` |
| F-10 | Leviathan | 9 s senkrecht abtauchen (53 m), **E** | Fahrer steht im Freien und kann wieder einsteigen | Fahrer mitten im Fels (3 von 3), 2,5 s später 54,6 m entfernt, **kein Wiedereinstieg**: die Maschine war verloren | Dieselbe feste Ausstiegsstelle; dazu misst die Einstiegsreichweite nur zur Mitte, die 30 m hinter dem Schlund liegt | Ausstieg in den letzten Biss vor dem Schlund; Einsteigen geht entlang des ganzen Rumpfs (`VehicleBay.InReach`). 0 von 3 im Fels, Wiedereinstieg klappt | `Edge10` |
| F-11 | Leviathan | 9 s steigen (30 m über Grund), **E** | Maschine bleibt erreichbar, Fahrer landet sicher | Kiel blieb dauerhaft 30,0 m über dem Boden, Fahrer 32,7 m über dem Boden abgesetzt | `Swim` fror eine Maschine ohne Fahrer an Ort und Stelle ein | Ohne Fahrer sinkt er mit 6 m/s auf den Boden (`ComeDown`); im Fels bleibt er liegen. Kiel 1,1 m über Grund nach 12 s, Fahrer 1,6 m über dem Boden | `Edge11` |
| F-12 | Riesenbohrer | Stufe 0 senkrecht in härteres Gestein bohren | Meldung „Zu hart für diese Stufe“ | Bohrer stand 3 s still, Schnitte abgelehnt (Härte 3), **keine Meldung**, `TooHard` nie gesetzt | Ein Schnitt, der vom weichen Tunnel ins harte Gestein reicht, wird nicht als Ganzes abgelehnt; `Enqueue` löschte `TooHard` bei jedem Auftrag | `OnJobEnded` meldet „zu hart“, wenn ein Auftrag keine Zelle nahm und Zellen ablehnte | `Edge12` |
| F-13 | alle vier | Im Riesenbohrer sitzend speichern, laden | Fahrer steht neben der Maschine | Fahrer stand 4,2 m von der Mitte **im Rumpf** der Maschine | Ein Spielstand parkt jedes Fahrzeug; gespeichert wurde die Sitzposition | Gespeichert wird die Ausstiegsstelle (`ExpeditionCrew.CaptureSave`), ebenso beim Trennen eines Gasts (`Leave`). Nach dem Laden 7,9 m neben der Maschine, frei, in Einstiegsreichweite | `Edge13` |
| F-15 | alle mit Laderaum | Auf eine Maschine mit vollem Laderaum steigen und **F** drücken; oder als Gast graben, bis er voll ist | Meldung „Laderaum voll“ | Nichts: Die Meldung kam nur dem Host und nur in dem Bild, in dem der Laderaum voll wurde | `HeavyVehicleDriver.Simulate`: `rider == miner.RiderId` und Flanke auf `Full` statt auf die Anfrage | Einmal je Tastendruck, an jeden Fahrer (`Tell`) | `Edge14` |
| F-16 | Kristall-Krabbler | Beim Entladen den Puls laden (**F** halten) und die Maschine verlassen (auch: Gast trennt die Verbindung) | Nichts feuert | Der Puls löste **ohne Fahrer** aus: 224 m³ abgebaut | Eine entladende Maschine gilt nicht als geparkt; das Loslassen von **F** fiel mit dem Absteigen zusammen | Ohne Fahrer verfällt die Ladung: 0 m³ | `Edge15` |
| F-17 | alle vier | Maschine steht auf dem Deck der Kanone (dorthin setzt sie die sinkende Plattform, B-09) | Bleibt auf dem Deck | Nach 3 s 3,06 m unter dem Deck im Sockel, mit Fahrer 3,16 m | Schwere Fahrzeuge kennen nur Voxel als Boden | Das Deck der Kanone trägt (`OnCannonDeck`, reine Geometrie des Rigs): 0,00 m, auch mit Fahrer und für den Leviathan. Wer dort absteigt, steht auf dem Deck (vorher 5,9 m darüber auf dem Dach) | `Edge16` |
| F-18 | alle vier | Maschine an der Werkstatt bauen lassen, stehen lassen, zweite bestellen | Zweite wartet oder nimmt eine andere Zone | Zweite Maschine wurde **1,0 m neben der ersten** montiert (die Körper brauchen 13,2 m) | `BuildingRegistry.ZoneTaken` sah nur andere Aufträge; schwere Körper sind für die Platzierung keine Hindernisse | Eigene Fahrzeuge in einer Zone sperren sie, auch bei der Übergabe (`VehicleInZone`); der Auftrag wartet mit „Wartet auf freie Montagefläche“ | `Edge17` |
| F-19 | Bohrer, Bagger, Krabbler | 0,9 m neben einem Pufferlager vorbeifahren (Körper 2,75 m breit je Seite) | Maschine hält vor dem Gebäude | Fuhr durch die Ecke des Lagers hindurch (13,8 m, also ganz) | `Blocked` suchte Gebäude mit einem einzigen Strahl auf der Mittellinie | Ein Kasten über 90 % der Breite (`HeavyControl.BlockWidth`) | `Edge18` |

### Koop

| Nr. | Fahrzeug | Schritte | Erwartet | Vorher | Ursache | Nachher | Test |
|---|---|---|---|---|---|---|---|
| F-14 | alle | Gast sitzt auf dem Bike und sendet `teleport` vom Feld aus | Host lehnt ab wie das Spiel des Gasts | Host versetzte den Gast auf die Station, das Bike blieb als „gefahren“ zurück | `ExpeditionCrew`, Absicht `teleport` prüfte nur den Ort | Host lehnt ab und meldet „Erst absteigen (E)“ | `Edge14` |

## Beobachtung ohne Fehler im Spiel

- **B-01** `VehicleControlPlayTests.Ctl04_TheDrillDrivesDownBackAndUp` scheiterte in der Ausgangslage und im Abschlusslauf
  („bohrt auf der Stelle und sinkt dabei nicht“: 15 bzw. 11 cm tiefer statt höchstens 5 cm) und bestand dazwischen einmal.
  Ursache ist der Test, kein Fehler des Bohrers: Zwischen zwei Tastenphasen ließ der Testtreiber die Tasten ein Bild lang los.
  Ohne laufenden Kopf legt sich die Nase auf die Ketten zurück (gemessen 3°) und richtet sich in der gemessenen Sekunde wieder
  auf. Während die Nase schwenkt, dreht die Schnittebene unter den Ketten und kann die Zelle unter der Mitte nehmen; die Maschine
  setzt dann um Zentimeter nach. Der Test hält die Tasten jetzt ohne Lücke und misst, sobald die Nase steht (Protokoll: 40°,
  +0,00 m). Dass der Bohrer beim Schwenken der Nase auf der Stelle um einige Zentimeter nachsetzen kann, bleibt; es folgt aus dem
  1-m-Raster der Zellen.

## Geprüft ohne Befund

Aus der Durchsicht des Codes, nicht eigens nachgestellt, soweit nicht ein vorhandener Test genannt ist:

- Absichten der Gäste werden auf Reichweite, NaN und Wertebereich geprüft; ein besetztes Fahrzeug nimmt keinen zweiten Fahrer;
  die Fahreingabe eines Gasts verfällt nach 0,6 s.
- Aufträge buchen einmal und erstatten beim Storno den vollen Preis; kein Laderaum schrumpft beim Ausbau.
- Ein voller Laderaum hält den Auftrag an, bevor eine Zelle entfernt wird; geschützte Zellen (Fundament, Uferschale) bleiben.
- Planetenherz: Der Kern (r 20 m) ist nicht abbaubar, der Leviathan bleibt über 35 m; „oben“ wird nie null.
- Fallgeschwindigkeit ist begrenzt; die Entladereichweite wird bei jeder Übergabe geprüft.
- Migrationen v16/v18 der Fahrzeugdaten; `Holding` zählt jeden Laderaum in der Bilanz.
- Tempofaktoren der Schwebefahrzeuge werden je Bild neu gesetzt; Aufsteigen ist in Menüs, im Baumodus, am Grav-Lift und im
  Sitzen gesperrt.
- Normalfall aller sieben Fahrzeuge (Fahren, Graben, Entladen, Rampen, Testwelt-Stationen 21–29): vorhandene Tests, siehe Läufe.

## Offen

Nicht nachgestellt und nicht geändert:

| Nr. | Punkt |
|---|---|
| O-1 | Frachtdock: Stehen zwei Fahrzeuge mit Laderaum auf der Standfläche, bedient `BuildingRegistry.TryDocked` das erste in der Reihenfolge der Typen, nicht das nähere |
| O-2 | Ein Gebäude lässt sich vermutlich über ein geparktes Schwebefahrzeug bauen (kein Kollider) |
| O-3 | Reißt die Verbindung eines Gasts länger als 0,6 s ab, während er den Puls des Krabblers lädt, feuert der Puls früh |
| O-4 | Gäste sehen den Anflug des gerufenen Sammlers nicht, er springt an sein Ziel |
| O-5 | Ein Schwebefahrzeug, das man über Wasser verlässt, steht danach auf dem Grund des Gewässers |
| O-6 | Der Leviathan schwimmt durch Gebäude; sein Rumpf fühlt nur Voxel. Braucht eine Entscheidung, ob Gebäude ihn aufhalten sollen |
| O-7 | `VehicleBay.CompleteOrders` (Finale) übernimmt die Pose eines Basisstellplatzes auch dann, wenn dieser ungültig ist |
| O-8 | Schwere Maschinen fahren weiter nicht auf Konstruktionsdecks der Spieler; nur das Deck der Kanone trägt sie (F-17) |

Aus der Prüfliste nicht eigens geprüft: Fahren an Klippen, über Wasser und über Ruinen; große Zeitschritte (niedrige
Bildrate); Einrichten und Umrüsten des Schaufelradbaggers in Grenzlagen; Strahlwurf Stufe 4 und Transferstrahl bei vollem
Transporter; Speichern während des Umrüstens; zwei Anfragen im selben Takt; Beitritt, während jemand fährt (dazu gibt es nur
`AlienVehiclePlayTests.Avh05`); Koop mit zwei echten Instanzen.

## Läufe

| Lauf | Ergebnis |
|---|---|
| EditMode, Ausgangslage: `AlienVehicleTests`, `VehicleOrderTests`, `VehicleRigTests`, `VehicleUpgradeTests`, `VehicleWatchTests`, `WalkerLegsTests`, `SuspensionTests`, `BucketWheelModelTests`, `AssemblyPlanTests`, `AssemblyPhasesTests` | 129 von 129 bestanden |
| PlayMode, Ausgangslage: `VehiclePlayTests`, `VehicleControlPlayTests`, `AlienVehiclePlayTests`, `TestWorldVehiclePlayTests` | 17 von 18 bestanden, gescheitert `Ctl04` (B-01) |
| PlayMode `VehicleEdgeCasePlayTests` `Edge01`–`Edge08` vor den Korrekturen | 0 von 8 bestanden |
| dieselben nach den Korrekturen | 8 von 8 bestanden |
| `Edge09`–`Edge13` vor den Korrekturen | 0 von 5 bestanden |
| `Edge09`–`Edge13` nach den Korrekturen | 4 von 5; `Edge10` scheiterte noch am Wiedereinstieg, nach `InReach` bestanden |
| `Edge14` vor den Korrekturen | gescheitert (Gast teleportiert); nach der ersten Korrektur gescheitert an der fehlenden Meldung; danach bestanden |
| `Edge15` mit abgeschalteter Korrektur / mit Korrektur | gescheitert (224 m³) / bestanden |
| `Edge16` vor / nach der Korrektur | gescheitert (−3,06 m) / bestanden |
| `Edge17` vor / nach der Korrektur | gescheitert (1,0 m) / bestanden |
| `Edge18` vor der Korrektur | gescheitert (13,8 m); nach der Korrektur erstmals im Abschlusslauf gelaufen und bestanden |
| `VehicleControlPlayTests.Ctl04` erneut (mit `Edge10`, `Edge14`) | bestanden |
| **Abschlusslauf** PlayMode: `VehicleEdgeCasePlayTests` (18), `VehiclePlayTests`, `VehicleControlPlayTests`, `AlienVehiclePlayTests`, `TestWorldVehiclePlayTests`, `VehicleSmoothnessPlayTests`, `BuildPanelPlayTests.Wrk*` | 60 von 61 bestanden, gescheitert `Ctl04` (B-01) |
| `Edge16` mit dem Zusatz „absteigen auf dem Deck“, vor der Korrektur | gescheitert (Fahrer 5,90 m über dem Deck) |
| Nachlauf nach Korrektur von Test `Ctl04` und Ausstieg auf dem Deck: `VehicleControlPlayTests` (4), `Edge09`, `Edge10`, `Edge13`, `Edge16` | 8 von 8 bestanden |
| EditMode zum Schluss: `PlacementServiceTests` und die zehn Klassen der Ausgangslage | 142 von 142 bestanden |

Nicht gelaufen: die ganze PlayMode-Suite, die übrigen EditMode-Klassen, `Tools/Validate-Repository.ps1` (kein `pwsh` auf dem Mac),
Koop mit zwei Instanzen, Windows-Build.

Hinweis zu F-11 und F-17: Der Teil „Leviathan auf dem Deck“ in `Edge16` sichert die neue Regel aus F-11 ab (ohne Fahrer sinkt
er); vor F-11 blieb ein Leviathan auf dem Deck stehen, weil er überall stehen blieb.
