# Testwelt: Stationen und Bedienung

Die Testwelt ist ein kleiner, gebackener Planetenausschnitt, auf dem jede vorhandene Mechanik an einer nummerierten Station
fertig aufgebaut ist. Entscheidungen: `ENTSCHEIDUNGEN.md` #281–#286. Technik: `ARCHITECTURE.md`, Abschnitt „Testwelt“.

## Starten

1. Szene `Assets/_Game/Scenes/PlanetHarvest_Testgelaende.unity` öffnen und Play drücken.
2. Nach dem Laden bauen sich die Stationen in wenigen Sekunden selbst auf. Der Start liegt an der Orbitalkanone.
3. **F8** öffnet das Fenster der Testwelt.

## Fenster (F8)

| Reiter | Inhalt |
| --- | --- |
| Stationen | Liste mit Nummer und Ampel. Nummer eintippen und Enter reist hin. Je Station: Hinreisen, Zurücksetzen, Abbauen oder Aufbauen, Szenarien, Tabelle mit erwarteten und tatsächlichen Werten. |
| Spawnen | Material in den Rucksack, Fahrzeug vor den Spieler stellen, Werkzeugstufe, Dynamit. |
| Welt | Alles zurücksetzen, neu laden, speichern und laden, Bilanz der ganzen Welt, Verbrauch der Spielgrenzen. |
| Leistung | Bildzeiten, Zeiten der Systeme, Speicher, Netz; Lastszenarien. |

**Ampel:** Grün = Soll erreicht, Gelb = läuft noch, Rot = Abweichung, Grau = nicht aufgebaut oder reserviert. Dieselbe Farbe
steht am Schild der Station.

Stationsnummer = Abschnitt des Testplans × 10 + laufende Nummer (Station 43 = Abschnitt 4, dritte Station).

## Stationen

### 1x · Start

| Nr. | Station | Was zu sehen und zu prüfen ist | Szenarien |
| --- | --- | --- | --- |
| 11 | Start und Wegweiser | Von hier geht es zu jeder Station. Grün: Soll erreicht, Gelb: läuft noch, Rot: Abweichung. | – |
| 12 | Ausrüstung | Alle Werkzeuge gehören dir. Werkzeug und Stufe wählen und am Boden testen; Reichweite, Takt und Härte folgen der Stufe. | Alle Werkzeuge Stufe 1 · Alle Werkzeuge Stufe 2 · Alle Werkzeuge Stufe 3 · Alle Werkzeuge Stufe 4 · Alle Werkzeuge Stufe 5 |
| 15 | Raumstation | Steht am Platz der Ausrüstung. Die Szenarien bringen dich an Bord; das Fenster schließt sich dabei, F8 öffnet es wieder. Die Testwelt hat kein Meer: Das zeigt die Kuppel nur auf dem Küstenplaneten (F12, Umlauf 0,25). | An Bord gehen · Werkzeugraum · Pult Werkzeugstufen / Rucksack / Fahrzeuge / Maschinen / Traktorstrahl: alle Montagen · Teleporter: Sprung ansehen · Teleporter: hin und zurück · Werkzeugwand: alles gesperrt / käuflich / gekauft / echter Stand · Kuppel: Planetenrand (Umlauf 0,25) · Kuppel: Testwelt mit Teich (Umlauf 0) · Detailtexturen aus / an · Zurück zum Boden |

### 2x · Fahrzeuge

| Nr. | Station | Was zu sehen und zu prüfen ist | Szenarien |
| --- | --- | --- | --- |
| 21 | Fahrzeughof | Sechs Fahrzeuge, der Leviathan liegt an Station 28. [E] steigt ein und aus. Je Fahrzeug fährt nur einer; am Ende stehen alle wieder frei. | Überall ein- und aussteigen · Alle Fahrzeuge an ihren Platz |
| 22 | Messbahn | 100 m eben. Fahren, sprinten, loslassen: Das Tempo soll dem Wert der Ausbaustufe entsprechen. | Schwere Fahrzeuge messen |
| 23 | Rampen und Gefälle | Rampen mit 45, 20, 10, 30 und 60 Grad. Hinauf- und hinunterfahren; kein Fahrzeug kippt um, das gibt es im Spiel nicht. | Bohrer über alle Rampen · Krabbler über alle Rampen |
| 24 | Stufen und Hindernisse | Stufen von 0,5 bis 3,5 m, Buckel, Graben und drei Bodenarten. Schwere Fahrzeuge klettern bis zu ihrer Grenze; das Bodenmaterial ändert nichts. | Bohrer über die Stufen · Schaufelrad über die Stufen · Krabbler über die Stufen |
| 25 | Abbau mit Fahrzeugen | Felswand für den Bohrer, Bank für das Schaufelrad. Im Stand und in Fahrt abbauen; ein voller Laderaum stoppt den Abtrag. | Bohrer in die Wand · Schaufelrad an die Bank · Krabbler aufs Feld · Alle drei gleichzeitig · Laderaum fast voll |
| 26 | Umschlag | Mit dem Transporter an den Trichter fahren und mit [E] entladen. Laderaum, Trichter und Port müssen zusammen gleich viel ergeben. | Transporter entladen · Transferstrahl leert den Bohrer · Sammler leert den Rucksack |
| 27 | Eigenes Gelände | Szenario gräbt Krater und Graben. Darüberfahren und daneben parken: Fahrzeuge folgen dem neuen Boden. | Krater unter geparkten Fahrzeugen · Graben ausheben |
| 28 | Leviathan-Becken | Massiver Fels zum Schwimmen und Fressen. Das Material geht direkt in den Orbit. | Abtauchen und fressen · Schichtfresser hält die Tiefe |

### 3x · Abbau und Gelände

| Nr. | Station | Was zu sehen und zu prüfen ist | Szenarien |
| --- | --- | --- | --- |
| 31 | Rohstoffgarten | Zehn Vorkommen und ein Pflanzbeet. Das Material im Rucksack muss dem Vorkommen entsprechen, 1 m³ je Zelle. | Aus jedem Vorkommen eine Probe |
| 32 | Schichtbruch | Vier Sohlen mit Härte 1 bis 4. Ein zu schwaches Werkzeug wird abgelehnt, ein passendes baut ab. | Jede Sohle gegen Härte 1 bis 4 |
| 33 | Wand, Hang und Überhang | Senkrechte Wand mit Überhang und ein Hang mit 35 Grad. Löcher in jede Richtung; Oberfläche und Kollision müssen folgen. | Alle Bohrprofile in die Wand |
| 34 | Tunnel und Höhle | Tunnel in eine Kammer, daneben ein Hangar. Decken halten, schwebende Reste räumen die Hangar-Drohnen. | Seitentunnel graben · Graben ausheben · Kaverne ausbrechen · Felsblock freischneiden |
| 35 | Chunk-Grenze | Ecke von acht Geländeblöcken. Ein Schnitt trifft alle acht; ein zweiter Schnitt an derselben Stelle bucht nichts. | Kugel über die Ecke, zweimal · Zwanzigmal zurücksetzen und schneiden |
| 36 | Roboterfeld | Depot, drei Roboterarten und ein Pufferlager. Zonen überschneiden sich nie, die Bilanz muss aufgehen. | Roboter starten · Roboter anhalten |
| 37 | Untergraben | Szenario höhlt den Boden aus. Das Gebäude verliert seine Stütze und pausiert, der Mast sinkt, der Schwebeknoten bleibt. | Boden aushöhlen |
| 38 | Kernschacht | Schacht bis zur Kernschale (Härte 5). Darunter liegt das Planetenherz, das sich nicht abbauen lässt. | Kernschale und Herz prüfen |

### 4x · Ketten und Logistik

| Nr. | Station | Was zu sehen und zu prüfen ist | Szenarien |
| --- | --- | --- | --- |
| 41 | Direkte Kette | Trichter, ein Mast, Stein-Port. Alles Eingefüllte muss am Port ankommen. | Trichter nachfüllen |
| 42 | Lange Kette mit Kurve | Mehrere Masten über den Hügel zum Erde-Port. Gemessen wird der Abstand im Raum, nicht am Boden. | Trichter nachfüllen |
| 43 | Durchsatz und Engpass | Kette in ein Pufferlager, Stufe wählbar: 120, 480, 1 920 und 4 800 m³/min. Der langsamste Knoten begrenzt die Kette. | Alles Mk I · Alles Mk II · Alles Mk III · Alles Mk IV · Mk III mit einem Knoten Mk I |
| 44 | Sortierer | Vier Materialien hinein: Ausgang A Eisen, B Kupfer, C der Rest. In keinem Lager darf Fremdes liegen. | Mischung nachfüllen · Eisenlager zu, C als Überlauf · Wieder nach Filter |
| 45 | Verteiler, auch in Reihe | Sortierer im Modus Anteil: 1 zu 1, dahinter 1 zu 3. Erwartet sind 50, 12,5 und 37,5 Prozent. | Weitere 80 m³ verteilen · Kreis schließen (wird abgelehnt) · Vorrang für Ausgang A · Wieder halb und halb |
| 46 | Zusammenführer | Drei Ketten verschiedener Stufen in einen Zusammenführer und weiter zum Kupfer-Port. Jeder Eingang wird bedient. | Alle Trichter nachfüllen · Eingang 1 schließen · Eingang 1 öffnen |
| 47 | Knotenmast | Ein Mast mit zwei Abgängen. Gleichmäßig: 12 und 12 m³. Vorrang: alles über den ersten Abgang. | Gleichmäßig verteilen · Vorrang für Abgang 1 |
| 48 | Rückstau | Kein Abnehmer: Das Lager füllt sich, die Kette staut bis zum Trichter. Nach dem Öffnen läuft alles ohne Verlust ab. | Ausgang öffnen · Ausgang schließen |
| 49 | Unterbrechung | Einen Mast herausnehmen und wieder einsetzen, dann das Ziel abreißen. Die Kette hält ihre Ladung und läuft von selbst weiter. | Mast herausnehmen · Mast wieder einsetzen · Ziel abreißen |
| 4A | Drohnenkurier | Kurierdrohnen fliegen vom Sender zum Empfänger, von dort läuft eine Kette zum Kristall-Port. | Sender nachfüllen · Start nur mit voller Drohne · Start ab 5 m³ |
| 4B | Wasser | Uferpumpe und Schwimmpumpe füllen über Wasserketten den Kugeltank, der zum Wasser-Port abgibt. Der Teich sinkt dabei. | Wasser in Feststoffkette (wird abgelehnt) · Teich fast leeren · Teich füllen |
| 4C | Gemischte Hauptleitung | Drei Trichter mit vier Materialien, zwei Strecken münden in die Hauptleitung. Am Ende trennt ein Sortierer Erze von Erde und Stein. | Alle Trichter nachfüllen |
| 4D | Überlauf | 700 m³ Stein in ein Lager mit Höchstbestand 400. Der Überlauf-Ausgang gibt genau 300 m³ an das Silo weiter. | Leeren und neu füllen |
| 4E | Blockade | Niemand nimmt das Eisen ab: Es staut bis zur Quelle. Das Kupfer auf derselben Leitung fließt mit vollen 480 m³/min weiter. | Leeren und neu stauen |
| 4F | Streckenbau | Eine geplante Strecke steht in einem Schritt. Mastzahl und Preis stimmen mit der Vorschau überein. | Abbauen und neu verlegen · Unmögliche Strecke (wird abgelehnt) |
| 4G | Umbau im Betrieb | Eine laufende Strecke wird aufgerüstet, bekommt eine Umgehung und verliert sie wieder. Kein Kubikmeter geht verloren. | Strecke aufrüsten · Umgehung bauen · Umgehung entfernen |

### 5x · Gebäude

| Nr. | Station | Was zu sehen und zu prüfen ist | Szenarien |
| --- | --- | --- | --- |
| 51 | Bauwiese | Ebener Platz zum Bauen, Drehen, Versetzen, Aufwerten und Abreißen. Sind alle Plätze einer Art vergeben, andere Station abbauen. | Vermessung bauen bis abreißen · Jede Gebäudeart anfragen |
| 52 | Hangterrassen | Flächen mit 10 bis 30 Grad. Jede Gebäudeart steht nur bis zu ihrer Grenze; darüber wird sie abgelehnt. | Jede Art auf jeder Terrasse |
| 53 | Ungültige Plätze | Nische mit Decke, Wand, Wasser und Schutzzone. Jede Ablehnung muss den richtigen Grund nennen. | Alle ungültigen Plätze prüfen |
| 54 | Bausatz und Deck | Musterbau aus Bauteilen. Nur deckfähige Gebäude dürfen auf die Plattform. | Jede Art auf die Plattform · Bauteil über der Höhengrenze |
| 55 | Abriss im Betrieb | Laufende Kette mit Lager und Drohnen. Teile abreißen: Der Inhalt landet im Rucksack oder in einer Kapsel, nie im Nichts. | Nachfüllen · Ziel abreißen · Lager abreißen · Mast entfernen · Sender bei fliegenden Drohnen abreißen · Lager ausschalten · Lager einschalten |

### 6x · Lager und Produktion

| Nr. | Station | Was zu sehen und zu prüfen ist | Szenarien |
| --- | --- | --- | --- |
| 61 | Lager und Kapazität | Lager mit [E] füllen und leeren, auch über die Grenze. Was nicht hineinpasst, bleibt im Rucksack. | Alle Stufen füllen, überfüllen, leeren |
| 62 | Mehrfachzugriff | Ein Lager mit einer füllenden und zwei leerenden Ketten. Nichts darf doppelt oder verloren sein. | Trichter nachfüllen · Zwanzigmal von Hand hinein und heraus |
| 64 | Kanone und Ladestand | Kapseln der Stufe, Sofortverkauf, Laderarm und Schuss. Kapsel, Arm, Rohr und Orbit ergeben zusammen die Ladung. | 20 m³ stufenfremdes Material sofort verkaufen · Stufe füllen, laden und feuern |
| 65 | Produktion | Platz für Maschinen und Rezepte, sobald es sie gibt. | – |
| 66 | Lagerregeln | 1 400 m³ Eisenerz, Mindestbestand 1 000. Nur 400 m³ fließen ab, mit höchstens 480 m³/min. | Leeren und neu füllen |
| 67 | Silo und Großlager | Alle Stufen füllen und leeren. Das Silo nimmt nur sein gewähltes Material an. | Alle Stufen füllen, überfüllen, leeren |

### 7x · Ausfall und Energie

| Nr. | Station | Was zu sehen und zu prüfen ist | Szenarien |
| --- | --- | --- | --- |
| 71 | Ausfall und Wiederanlauf | Laufende Kette mit Lager und Sortierer. Ausschalten und wieder einschalten: Sie pausiert ohne Verlust und läuft weiter. | Trichter nachfüllen · Lager ausschalten · Lager einschalten · Boden unter dem Lager entfernen · Lager absenken |
| 72 | Energie | Platz für Stromnetz und Verbraucher, sobald es sie gibt. | – |

### 8x · Gesamtkette

| Nr. | Station | Was zu sehen und zu prüfen ist | Szenarien |
| --- | --- | --- | --- |
| 81 | Gesamtkette | Roboter, Lager, Sortierer, Drohnen und Ports arbeiten zusammen. Szenarien bringen Mangel, Überschuss und Ausfälle hinein. | Materialmangel: Roboter stoppen · Überschuss: Abraumlager voll · Sortierer ausschalten · Auto-Versand aus · Alles beheben |

### 9x · Koop

| Nr. | Station | Was zu sehen und zu prüfen ist | Szenarien |
| --- | --- | --- | --- |
| 91 | Koop | Im Pausenmenü hosten, in einer zweiten Instanz der Testwelt beitreten. Beide müssen dieselbe Testwelt gestartet haben. | Gast-Probe: beitreten, bauen, abbauen, gehen, wiederkommen · Sitzung hosten (LAN) · Sitzung beenden |

### 10x · Spielstand

| Nr. | Station | Was zu sehen und zu prüfen ist | Szenarien |
| --- | --- | --- | --- |
| 101 | Speichern und Laden | Der Rundlauf speichert, verändert, lädt und vergleicht. Gelände, Gebäude, Ketten und Lager müssen gleich sein. | Rundlauf: speichern, ändern, laden, vergleichen |

### 11x · Last

| Nr. | Station | Was zu sehen und zu prüfen ist | Szenarien |
| --- | --- | --- | --- |
| 111 | Lastfeld | Leer, bis ein Lastszenario startet. Messwerte stehen im Reiter Leistung. | Roboterlast: sechs Großroboter · Kettenlast: vier Ketten mehr, alle gefüllt · Fahrzeuglast: schwere Fahrzeuge graben · Geländelast: zwei Krater je Sekunde · Alles zugleich, dazu ein Gast · Last beenden |

## Koop mit zwei Spielinstanzen (Handprüfung)

Die Gast-Probe an Station 91 prüft das Protokoll des Hosts mit einem Gast ohne eigenes Spiel. Was ein echter Gast **sieht**,
braucht zwei Instanzen:

1. **Planet Harvest → Koop-Testbuild erstellen** legt einen Development-Build mit der Testszene in `Builds/Testwelt` ab.
2. Build mit `-ph-testwelt` starten, im Editor die Testszene starten.
3. Eine Instanz hostet (Pausenmenü oder Station 91), die andere tritt bei. Beide brauchen dieselbe Testwelt. Ohne Menü geht es
   mit `-harvestHost` bzw. `-harvestJoin 127.0.0.1` (Port über `-harvestPort`).
4. Prüfen:
   - Der Gast sieht alle Stationen, Schilder und Ampeln; Mengen und Durchsatz zeigt er ohne
     Sollwert, Station 81 bleibt bei ihm gelb, weil nur der Host Einspeisung und Lieferungen zählt.
   - Beide bauen an Station 31 gleichzeitig ab: kein doppelter Abtrag, gleiche Oberfläche.
   - Jeder fährt ein Fahrzeug aus Station 21; dasselbe Fahrzeug nimmt nur einen Fahrer.
   - Beide bauen an Station 51 auf denselben Platz: nur einer bekommt ihn.
   - Der Host setzt eine Station zurück: Beim Gast ist das Gelände danach ebenfalls wieder voll.
   - Gast verlässt und kommt wieder: gleicher Platz, gleicher Rucksack.

## Was das Spiel nicht hat

Diese Punkte der Wunschliste gibt es im Spiel nicht. Die Testwelt täuscht sie nicht vor:

- Produktion, Rezepte und Energie (Stationen 65 und 72 sind reservierte Plätze).
- Umkippen, Kollisionen zwischen Fahrzeugen und Einfluss des Bodenmaterials auf das Fahren.
- Bremswege: Schwere Fahrzeuge stehen sofort, nur der Leviathan gleitet nach.
- Geschlossene Ketten-Kreisläufe: Das Spiel lehnt sie ab, Station 45 prüft genau das.
- Aufschütten von Gelände. Das Zurücksetzen einer Station stellt abgebautes Gelände wieder her, das kann nur die Testwelt.

## Nicht automatisch geprüft

- Fahrgefühl, Kamera und Tempo der Schwebefahrzeuge (nur angezeigt).
- Einfluss der Bodenstreifen an Station 24 (es darf keinen geben).
- „Zu hart“ bei Fahrzeugen (bei Handwerkzeugen prüft das Station 32).
- Alles, was ein echter zweiter Bildschirm zeigt.

## Neue Station anlegen

1. Platz in `TestWorld/TestWorldLayout.Plots` eintragen; Gelände, falls nötig, in `Planets/TestWorldGenerator`, dann
   **Planet Harvest → Welt → Testwelt backen**. Stationen mit Gebäuden müssen in einem der Bauraster aus `Sites` liegen.
2. Klasse unter `TestWorld/Stations` von `TestStation` ableiten: `OnBuild`, `Collect`, Szenarien im Konstruktor, `Budget`.
3. In `TestWorldCatalog` eintragen, Texte in `UI/LocalizationTestWorld` (Deutsch und Englisch).
4. `TestWorldRulesTests` und `TestWorldLayoutTests` prüfen Platz, Texte und Spielgrenzen.
