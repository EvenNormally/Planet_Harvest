# QA-029 · Neue Modelle, brechender Boden, Montage

Branch `feature/modelle-abbau-montage`, 23.12.2026. Entscheidungen `ENTSCHEIDUNGEN.md` #441–#460.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Mac mini, Apple M4, 16 GB). **Je Zustand ein Lauf**; Unterschiede von wenigen
  Zehnteln einer Millisekunde liegen im Rauschen.
- Bildzeit: `ModelReviewPlayTests.Rev07_FrameTimeOfALeviathanBite`. Der Leviathan gräbt rund 6 s, jedes Bild wird mit
  `Time.unscaledDeltaTime` gemessen, VSync und Bildgrenze sind für die Messung aus. Die drei Läufe graben an verschiedenen Stellen,
  die Zahl der entfernten Zellen ist deshalb nicht gleich.
- Bilder: dieselbe Testklasse, nur aktiv mit `Temp/ph-evidence`. Angesehen wurden Sammelbögen der Bilder, nicht jedes Bild einzeln in
  voller Größe.

## Bildzeit beim Biss des Leviathans

| Zustand | Bilder | Mittel | 95 % | längstes Bild | Einträge im Brockenring (Spitze) | entfernte Zellen |
| --- | --- | --- | --- | --- | --- | --- |
| Brocken an | 734 | 8,2 ms | 15,3 ms | 17,5 ms | 29 | 4.465 |
| Brocken und Marken aus (`GroundBreakRenderer` abgeschaltet) | 699 | 8,6 ms | 16,3 ms | 18,3 ms | 0 | 1.969 |
| Brocken an, Wiederholung | 700 | 8,6 ms | 16,3 ms | 19,1 ms | 24 | 2.496 |

Zweiter Lauf am Endstand (nach den Korrekturen, #461, #462), während im Hintergrund vier Blender-Bauten liefen; deshalb nur als
Gegenprobe, nicht als Vergleich mit dem ersten:

| Zustand | Bilder | Mittel | 95 % | längstes Bild | Einträge im Brockenring (Spitze) | entfernte Zellen |
| --- | --- | --- | --- | --- | --- | --- |
| Brocken an | 594 | 10,1 ms | 16,6 ms | 26,4 ms | 29 | 4.444 |
| Brocken und Marken aus | 668 | 9,0 ms | 17,2 ms | 19,0 ms | 0 | 1.972 |
| Brocken an, Wiederholung | 664 | 9,0 ms | 17,6 ms | 19,8 ms | 24 | 2.491 |

Ergebnis: Die Brocken sind in dieser Messung nicht von der Streuung zu unterscheiden. Der erste Lauf mit Brocken gräbt jeweils gut
doppelt so viele Zellen wie die beiden anderen; sein längeres Bild im zweiten Durchgang (26,4 ms) lässt sich deshalb nicht den Brocken zuordnen. Der Leviathan selbst setzt keine Marken
(Risse und Glut), ihre Kosten sind damit nicht gemessen. `GroundBreakMarks.Enabled` ist fest (`static readonly`); ein Vergleich an
einem ladenden Plasmabohrer steht aus.

## Dreiecke und Teile, vorher und nachher

Stufen LOD0/LOD1/LOD2 aus den Manifesten, „vorher“ aus dem eingecheckten Stand (HEAD).

| Modell | vorher | nachher | Teile |
| --- | --- | --- | --- |
| AlienVehicle_CrystalCrawler | 86994/30453/7029 | 99804/32239/7861 | 93 → 97 |
| AlienVehicle_DriftCollector | 59388/20795/4029 | 73871/25640/5874 | 45 → 103 |
| AlienVehicle_Leviathan | 92792/30060/7248 | 114990/37673/6721 | 56 → 126 |
| BucketWheelDrill | 85020/34291/7370 | 85523/29687/6661 | 66 → 106 |
| DrillTank | 54529/29167/7093 | 65773/22539/5250 | 69 → 90 |
| HoverBike | 28928/11761/3694 | 35990/12419/2680 | 44 → 53 |
| HoverHauler | 46954/21001/5688 | 57502/19919/4504 | 61 → 80 |
| TowDrone | 22040/11878/3275 | 27142/9448/2097 | 39 → 46 |
| AlienTool_GravityGrapple | 24422/7810/1914 | 34816/7856/1730 | 8 → 23 |
| AlienTool_NaniteHive | 24380/7572/1890 | 34964/7798/1746 | 15 → 25 |
| AlienTool_PhaseSplitter | 16060/6812/1824 | 34904/7862/1696 | 9 → 21 |
| AlienTool_PlasmaLash | 21658/6512/1856 | 31878/7066/1834 | 15 → 25 |
| AlienTool_ResonanceFork | 24832/7790/1916 | 34978/7938/1984 | 7 → 23 |
| AlienTool_SingularityLauncher | 24844/7752/1894 | 34908/7802/1434 | 9 → 18 |
| Building_Workshop | 79492/24136/4320 | 80217/25264/4500 | 46 → 76 |
| Building_Survey | 35758/8090/802 | 33730/7390/1652 | 29 → 49 |
| Building_Teleporter | 37058/7066/888 | 35944/9276/2404 | 38 → 54 |
| Building_Depot | 40325/5334/1140 | 47450/15040/2268 | 32 → 56 |
| Building_Hangar | 35358/10104/1300 | 32308/11112/2448 | 31 → 40 |
| Building_Buffer | 38340/10672/1030 | 38522/12020/2488 | 29 → 41 |
| Building_ShorePump | 31272/11702/2396 | 34175/11488/2578 | 39 → 42 |
| Building_FloatPump | 42352/17346/4096 | 51348/15566/3788 | 52 → 53 |
| Building_SuctionTower | 52088/22210/6536 | 64787/21304/4404 | 53 → 59 |
| Building_PumpHub | 45026/11170/2082 | 55047/15858/3444 | 47 → 52 |
| Building_BallTank | 54184/15428/3474 | 34064/11920/2640 | 27 → 30 |
| Building_Sorter | 35502/10230/1602 | 33402/11280/2604 | 28 → 33 |
| Building_Merger | 28184/8206/1906 | 34466/11418/2474 | 28 → 29 |
| Building_DroneSender | 27050/7264/1518 | 30460/10342/2252 | 28 → 30 |
| Building_DroneReceiver | 27356/7376/1542 | 30190/10560/2396 | 28 → 32 |
| Building_Silo | 48514/12194/1242 | 39580/12324/2840 | 26 → 49 |
| Building_GreatStore | 57026/15078/1934 | 48600/15380/3190 | 26 → 58 |
| Building_CargoDock | 27442/9088/1514 | 28580/9376/1862 | 29 → 42 |
| Building_CollectorStation | 17508/5924/1130 | 21066/7216/1300 | 25 → 33 |
| TractorMast | 11746/3048/663 | 14443/4132/1088 | 11 → 15 |
| BeamHopper | 15696/4480/958 | 14085/3848/1024 | 14 → 23 |
| HoverNode | 10248/3536/870 | 12723/4088/990 | 12 → 27 |
| HoverHopper | 12292/3884/744 | 15343/5320/1220 | 15 → 31 |
| RobotBox | 8008/1824/218 | 8898/2148/392 | 10 → 15 |

Jedes dieser 38 Modelle wurde mit bestandener Vertragsprüfung und ohne offenen Befund der Mesh-Prüfung auf allen drei Stufen
installiert (#441). Was die Bildrate mit vielen neuen Gebäuden zugleich macht, ist nicht gemessen; die Teilezahl je Gebäude ist
gestiegen (Großlager 58, Depot 56), und jedes Teil ist ein eigener Renderer.

## Im Spiel angesehen

Bilder aus `ModelReviewPlayTests` (Endstand: ganze Klasse in einem Lauf bestanden; `Rev06` und zwei Fahrzeuge nach dem neuen Krabbler-Stil noch einmal):

| Bereich | Bilder | Befund |
| --- | --- | --- |
| Fahrzeuge (7) | geparkt von vorn und hinten, in Fahrt, beim Graben, Sitzansicht | Alle sieben stehen richtig, Materialien und Konturen stimmen. Nahsichten am Boden (`_4c_boden`) zeigen Bohrer, Schaufelrad, Krabbler und Leviathan mit ihren Brocken; dazu Schlund und Kelch des Leviathans. Am Schaufelrad sind in der Nahsicht nur wenige Brocken im Bild. Krabbler-Brocken sind pink, die des Leviathans glühen orange (#452). |
| Werkzeuge (12) | Ruhe, Einsatz, Boden nach dem Treffer, Außenansicht an einer Ersatzfigur | Jedes Werkzeug bricht den Boden in seinem Stil. Die Alien-Geräte sind in der Ich-Ansicht klein im Bild; je fünf Nahbilder über einen Einsatz (`_serie_1…5`) zeigen: Gabel öffnet die Blüte und wirft Wellenringe, Peitsche rollt aus, Greifer spreizt sich und hebt den Pfropfen, Zerleger spannt sein Feld, Schwarm verlässt den Nautilus und kehrt zurück, die Ringe des Werfers fahren zum Lauf aus. Flüssige Bewegung ist aus Standbildern nicht zu beurteilen. |
| Bruchstile (15) | je drei Zeitpunkte an einem 3-m-Krater | Alle Stile sind zu sehen und unterscheiden sich (Bröckeln, Splitter, Sog, Glut, Sprengung, Scheiben, Platten, Anheben, Auflösen, Naniten, Wirbel, Schlund, Schnecke, Rad, Kristall). |
| Montage in der Bucht (Bike, Hauler) | sieben Fortschritte aus zwei nahen Kameras | Bauplan als Hologramm mit Abtastfeld, Fahrgestell auf dem Lift, Teile an Strahlen der Arme, Schweißfunken, Tor öffnet sich zur Freigabe. |
| Montage draußen (Riesenbohrer) | neun Fortschritte aus zwei Kameras | Zone mit ausfahrenden Pfosten, Hologramm weicht Teil für Teil dem Fahrzeug, Strahlen der Drohnen, Bohrkopf zuletzt. Kran und Arme in der Halle ruhen dabei. |
| Gebäude (19) und Strahlgeräte (5) | zwei Ecken in Ruhe, einmal bei laufender Tabelle (an, arbeitet, Tür und Tor, Lager 60 %) | Alle stehen auf ihrem Sockel, Materialien und Betriebslicht stimmen, Tore, Klappen und Füllanzeigen bewegen sich; keine sichtbare Durchdringung. |
| Kanone | zehn Bilder aus `CannonModelPlayTests` nach der Säuberung | Deck, Ring, Verschluss, Laderarm in vier Lagen und Schuss unverändert im Aussehen. Der Rückstoß selbst ist nicht im Bild festgehalten. |
| Ruinen | je ein Bild verschüttet und freigelegt von acht Ruinen aus `ExcavationPlayTests` (Leuchtturm, Werkstatt, Observatorium, Tempel, Becken, Steuerturm, Schrein, Signalturm) | Mauerwerk geschlossen, Dächer und Kuppeln ganz, kein Flimmern im Standbild zu erkennen; die Bewegung beim Freilegen ist nicht im Bild. |
| Strahlköpfe | sechs Bilder einer Kette aus Trichter, Schwebeknoten, Mast, Schwebetrichter und Verteilermast (`Rev10_BeamHeads`) | Jeder Kopf schaut entlang seines abgehenden Strahls, auch schräg nach oben. Die Scheibe des Verteilermasts liegt frei unter der Gabel; Scheibe und Arme sind einfache Grundkörper und wirken neben dem neuen Modell grob. |

## Nicht gemessen

- Bildrate auf dem Zielsystem (Windows x64), Speicher, Ladezeit.
- Kosten der Marken vor dem Bruch.
- Koop: Bruchstile beim Gast wurden nicht im Bild geprüft.
