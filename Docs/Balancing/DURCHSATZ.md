# Durchsatz · Messung Stand `main` (fa68744), 30.11.2026

> **Gemessen vor der Umstellung (Progression, 03.12.2026).** Die Zellzahlen und Raten unten gelten für die alten
> Werkzeuge mit gemeinsamen Radius-/Tempo-Upgrades, die beim Halten wiederholt abbauen. Nach der Umstellung beginnt
> der Handbohrer mit einem 1-m³-Einstich (≈ 50 m³/min [Ziel]), jedes Werkzeug hat eigene Stufen, nur Saugrüssel und
> Doppelrotor bauen beim Halten dauernd ab. Neue Stufen, Rohraten und Rechenbeispiele: `PROGRESSION.md`. Die
> Messwerte hier bleiben unverändert als Vergleich stehen; sie sind nicht neu gemessen.

Grundlage für das Balancing-Modell (Paket 1, `Progression/Balancing/CampaignModel`). Alle Werte aus dem Code bzw.
den ScriptableObjects; die Zellzahlen je Schlag wurden im Editor mit genau der Schnittform aus `DrillStroke.Cut`
gezählt (1 Zelle = 1 m³). „Oberfläche“ = Schlag senkrecht auf flachen Boden (Zellen über der Kontaktschicht sind
Luft), „voll“ = Schlag im Fels.

## 1. Handwerkzeuge (Schnitt je Schlag)

Takt = `ToolSpec.RepeatSeconds`; Tempo-Upgrade teilt ihn (Stufe 3 = Faktor 2,0). Radius-Upgrade multipliziert die
Schnittgröße (1 / 1,2 / 1,4 / 1,65).

| Werkzeug | Radius-Stufe (Faktor) | Takt s (Tempo 0 / 3) | Mulde voll / Oberfläche m³ | Tunnel m³ | Scheibe voll / Oberfläche m³ | Rohrate Oberfläche Mulde m³/min (Tempo 0 / 3) |
|---|---|---|---|---|---|---|
| Handbohrer (0 Cr) | 0 (1) | 0,65 / 0,325 | 19 / 14 | 15 | 9 / 9 | 1 292 / 2 585 |
|  | 1 (1,2) | 0,65 / 0,325 | 27 / 18 | 20 | 13 / 13 | 1 662 / 3 323 |
|  | 2 (1,4) | 0,65 / 0,325 | 33 / 23 | 36 | 21 / 21 | 2 123 / 4 246 |
|  | 3 (1,65) | 0,65 / 0,325 | 57 / 39 | 45 | 75 / 50 | 3 600 / 7 200 |
| Laserpickel (20 Cr) | 0 (1) | 0,46 / 0,23 | 27 / 18 | 20 | 13 / 13 | 2 348 / 4 696 |
|  | 3 (1,65) | 0,46 / 0,23 | 93 / 59 | 78 | 111 / 74 | 7 696 / 15 391 |
| Bohrhandschuh (50 Cr) | 0 (1) | 0,24 / 0,12 | 33 / 23 | 45 | 21 / 21 | 5 750 / 11 500 |
|  | 3 (1,65) | 0,24 / 0,12 | 179 / 108 | 147 | 171 / 114 | 27 000 / 54 000 |
| Saugrüssel (90 Cr, ab Auftrag 4) | 0 (1) | 0,30 / 0,15 | 81 / 51 | 45 | 87 / 58 | 10 200 / 20 400 |
|  | 3 (1,65) | 0,30 / 0,15 | 305 / 181 | 290 | 243 / 162 | 36 200 / 72 400 |
| Plasmabohrer (160 Cr, ab 6) | 0 (1) | 0,18 / 0,09 | 57 / 39 | 45 | 63 / 42 | 13 000 / 26 000 |
|  | 3 (1,65) | 0,18 / 0,09 | 251 / 148 | 189 | 207 / 138 | 49 333 / 98 667 |
| Doppelrotor (260 Cr, ab 9) | 0 (1) | 0,13 / 0,065 | 81 / 51 | 54 | 111 / 74 | 23 538 / 47 077 |
|  | 3 (1,65) | 0,13 / 0,065 | 389 / 229 | 370 | 485 / 291 | 105 692 / 211 385 |

(Zwischenstufen aller Werkzeuge stehen in der Rohmessung am Ende.)

**Befund (gemessen vor der Umstellung):** Schon der Handbohrer füllt den 24-m³-Rucksack in **zwei Schlägen (1,3 s)**.
Die Abbaurate ist in keiner Phase der Engpass; das Spiel ist vollständig **logistikbegrenzt** (Tragen, Strahl, Kabine).

**Überholt durch die Umstellung:** Mit dem 1-m³-Einstich braucht der Rucksack 24 Klicks (≈ 29 s [Sim]); früh begrenzt
der Abbau (nah an der Basis) bzw. der Weg (fern), danach Uplink, Ketten und Maschinen
(`PROGRESSION.md`, Abschnitte 5 bis 7). Die Kabine ist seit der Orbitalkanone entfallen (ENTSCHEIDUNGEN #362 ff.); wo sie unten noch
vorkommt, ist der Stand davor gemeint.

## 2. Logistik

| Weg | Kennwert | Durchsatz |
| --- | --- | --- |
| Rucksack | 24 / 32 / 44 / 60 m³ (Kapazitätsstufen 0–3, 0/20/45/90 Cr) | siehe Rundlauf |
| Laufen | `MvpSettings.moveSpeed` 4 m/s | |
| HoverBike | 2,6 × = 10,4 m/s, 150 Cr ab Auftrag 2 | |
| HoverHauler | 2,0 × = 8 m/s, 420 Cr ab Auftrag 10 (keine Zusatzladung) | |
| Abladen am Trichter | E halten 0,35 s + 1,2 s × Füllung | |
| Traktorstrahl-Kette | 1 Klumpen = 1 m³ je Schritt 0,5 s, unabhängig von der Länge (Fließband) | **120 m³/min** je Kette |
| Sammeltrichter | 6 m³ Puffer, muss per E bzw. Roboter/Pumpe befüllt werden | |
| Präzisionsroboter | 240 m³/min roh, Trichter 48 m³, Zone 6–8 m breit und bis zur gewählten Tiefe (8 m bis Kern), entlädt automatisch in Trichter oder Pufferlager ≤ 7 m ab Zonenrand | effektiv durch die Kette begrenzt: ≤ 120 m³/min mit Mk I |
| Pumpe | 1 m³ je 1,5 s in 10-m³-Tank, See 60 m³ | 40 m³/min, insgesamt 60 m³ |
| Kabine (abgelöst, #362) | eine Containerladung je Fahrt, 2 × 3 s | Erde 20 m³ → 200 m³/min, Stein 12 → 120, Wasser 10 → 100, Biomasse/Titan 6 → 60, Kupfer 5 → 50, Eisen/Kristall/Gold 4 → 40, Quarz 3 → 30, Alien/Kern 2 → 20 m³/min (nur ein Material je Fahrt) |

### Rundlauf Rucksack (Abbau 2 Schläge + Weg hin/zurück + Abladen) – vor der Umstellung

Seit der Umstellung rechnet das Modell die Füllzeit als Kapazität / Rohrate (statt zwei Schlägen) und kennt den
Rucksack-Uplink; neue Werte in `PROGRESSION.md`, Abschnitt 6. Die Tabelle unten bleibt als Vergleich.

Mittlere Entfernung auf der Kugel = π r / 2 (Mittelwert über die Oberfläche), auf dem 48-m-Planeten ≈ 75 m;
„nah“ = 20 m.

| Rucksack | zu Fuß, 20 m | zu Fuß, 75 m | HoverBike, 20 m | HoverBike, 75 m |
| --- | --- | --- | --- | --- |
| 24 m³ | 112 m³/min | 36 m³/min | 215 m³/min | 83 m³/min |
| 32 m³ | 149 | 48 | 287 | 111 |
| 44 m³ | 205 | 65 | 394 | 153 |
| 60 m³ | 280 | 89 | 538 | 208 |

## 3. Laufzeiten Abbauort ↔ Elevator (48-m-Planet)

| Ziel | Entfernung | zu Fuß | HoverBike |
| --- | --- | --- | --- |
| Startpunkt → Elevator-Trichter | ≈ 24 m | 6 s | 2,3 s |
| Mittel über die Oberfläche | ≈ 75 m | 19 s | 7 s |
| Gegenseite (Kristallhöhle) | ≈ 150 m | 38 s | 14 s |

## 4. Folgerungen für Paket 1

(Stand vor der Umstellung. Punkt 1 gilt nach der Umstellung nur noch ab Akt 3: in den Akten 1–2 verkürzen
Werkzeug- und Rucksackstufen die Förderzeit direkt, siehe `PROGRESSION.md`.)

1. Kampagnenzeit = Summe über die Phasen aus *Volumen / min(Abbau, Logistik, Kabine)* plus Erkundungs- und
   Bauzeit. Werkzeug-Upgrades verkürzen fast nur die Suchzeit, nicht die Förderzeit.
2. Der 48-m-Planet (≈ 0,46 Mio. m³) wäre mit einer gesättigten Kette (120 m³/min) erst nach ≈ 64 h vollständig im
   Orbit; die Aufträge (≈ 420 m³) sind dagegen in < 2 h erledigt. Das Spielende hängt also an Großmaschinen und an
   einer Kabine, die mitwächst, nicht an Handwerkzeugen.
3. Eine größere Welt verlangt deshalb zwingend: mehrere Ketten (Paket 3), eine mit den Aufträgen wachsende
   Kabinenleistung und Großmaschinen mit eigenem Anschluss (Paket 5 M3).

## Rohmessung (Zellen je Schlag, Achse senkrecht nach unten)

`Werkzeug;Radiusfaktor;Mulde voll;Mulde Oberfläche;Tunnel voll;Tunnel Oberfläche;Scheibe voll;Scheibe Oberfläche`

```
Handbohrer;1;19;14;15;15;9;9
Handbohrer;1,2;27;18;20;20;13;13
Handbohrer;1,4;33;23;36;36;21;21
Handbohrer;1,65;57;39;45;45;75;50
Laserpickel;1;27;18;20;20;13;13
Laserpickel;1,2;33;23;45;45;21;21
Laserpickel;1,4;57;39;45;45;75;50
Laserpickel;1,65;93;59;78;78;111;74
Bohrhandschuh;1;33;23;45;45;21;21
Bohrhandschuh;1,2;81;51;45;45;87;58
Bohrhandschuh;1,4;93;59;78;78;111;74
Bohrhandschuh;1,65;179;108;147;147;171;114
Saugruessel;1;81;51;45;45;87;58
Saugruessel;1,2;123;76;78;78;135;90
Saugruessel;1,4;179;108;147;147;183;122
Saugruessel;1,65;305;181;290;261;243;162
Plasmabohrer;1;57;39;45;45;63;42
Plasmabohrer;1,2;81;51;78;78;111;74
Plasmabohrer;1,4;147;92;147;147;135;90
Plasmabohrer;1,65;251;148;189;168;207;138
Doppelrotor;1;81;51;54;54;111;74
Doppelrotor;1,2;147;92;147;147;147;98
Doppelrotor;1,4;251;148;189;168;207;138
Doppelrotor;1,65;389;229;370;333;485;291
Bohrroboter (Scheibe 1,2): 13 / 13
```
