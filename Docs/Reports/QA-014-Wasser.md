# QA-014 · Wasser, Unterwasser und Pumpen: Messbasis und Verlauf

Branch `feature/wasser-pumpen`. Dieser Bericht wird je Etappe fortgeschrieben; die Basis stammt vom Stand vor jeder
Änderung am Wasser (Commit `882eba8`).

## Messbasis (08.12.2026, vor der Überarbeitung)

Gemessen im **Unity-Editor (Play Mode)** mit `VisualCompareRunner.MeasureFrames(12)`, Editorfenster ohne Fokus, VSync aus,
Qualität „PC“, AMD Ryzen 7 3700X, NVIDIA GeForce RTX 3070. **Je Ansicht ein Lauf.** Editorwerte sind nur untereinander
vergleichbar, nicht mit den Build-Messungen aus QA-013. Das Maximum enthält jeweils den Ruckler des Messaufrufs selbst.

| Ansicht (Spielerstandort) | Frames | Mittel | Median | P95 | P99 |
| --- | --- | --- | --- | --- | --- |
| `meer_ufer` (unterer Kai, Blick über das Meer) | 891 | 16,72 ms | 9,39 ms | 13,97 ms | 19,98 ms |
| `meer_halb` (Hafentürme, Blick über das Hafenbecken) | 1 362 | 10,25 ms | 8,64 ms | 10,30 ms | 11,68 ms |

Nicht gemessen: Windows-Build (`-ph-benchmark-harbor`), Unterwasser-Standort.

## Vorher-Bilder

Neue Ansichten in `Docs/Art/Vergleich/ansichten.json`, Bilder unter `Docs/Art/Vergleich/<ansicht>/vorher.png`:

| Ansicht | Zeigt | Befund vorher |
| --- | --- | --- |
| `meer_ufer` | Meer vom unteren Kai | Einfarbig dunkelblaue, glatte Fläche ohne Wellen, Schaum oder Spiegelung |
| `meer_halb` | Hafenbecken von den Türmen | Türkiser Saum nur am Rand, sonst einfarbig |
| `meer_unterwasser` | Kamera 4 m unter dem Meeresspiegel | Kein Unterwasser-Eindruck: klare Sicht, Himmel und Gras wie an Land |
| `meer_wasserlinie` | Kamera auf Höhe des Pegels | Keine Wasserlinie |
| `meer_leer` | Meer von der Bucht | Pegel fest |
| `bergsee_pumpe` | Pumpenplatz am Bergsee | Bauplatz-Platte, glatte Seefläche |
| `schwimmpumpe` | Wasser vor dem unteren Kai | Noch ohne Gebäude |
| `hafen_wasser` (`vorher_wasser.png`) | Kaitreppe von oben | Stand nach der Grafik-Überarbeitung vom 01.12. |

## Nach der Überarbeitung (08.12.2026, Commit `cbac8de` + Effekte)

Gleiche Methode, gleicher Rechner, **ein Lauf**. Editorwerte, nur mit der Messbasis oben vergleichbar.

| Ansicht | Frames | Mittel | Median | P95 | P99 | Gegenüber Basis (P95) |
| --- | --- | --- | --- | --- | --- | --- |
| `meer_ufer` | 1 115 | 13,36 ms | 9,17 ms | 11,23 ms | 13,38 ms | −2,74 ms |

Der neue Oberflächen-Shader ist an diesem Standort nicht teurer als der alte (Rauschen aus einer Textur statt je Pixel
berechnet). Ein einzelner Lauf im Editor ist keine belastbare Aussage über die Größe des Gewinns.

Die damals offenen Messungen stehen im Abschnitt „Abnahme“.

## Nachher-Bilder

`Docs/Art/Vergleich/<ansicht>/nachher.png`, Streifen `<ansicht>_vergleich.jpg`.

| Ansicht | Befund nachher |
| --- | --- |
| `meer_ufer` | Bewegte Fläche mit Dünung, Himmelsspiegelung, Schaumlinien am Ufer, Tiefenverlauf |
| `hafen_wasser`, `hafen_treppe` | Klares flaches Wasser am Kai, Grund sichtbar, weiche Wasserkante |
| `meer_unterwasser` | Blaugrüner Nebel, Sicht nimmt mit der Entfernung ab, Wasseroberfläche von unten; Kaustik im Standbild nur schwach zu sehen |
| `meer_wasserlinie` | Wasserlinie quer über die Linse, darüber Himmel, darunter Unterwasserbild |
| `meer_halb` | Meer vom Kai mit Dünung; tiefes Wasser kräftig blau, flache Stellen türkis |
| `meer_leer` | Füllstand 0: keine Wasserfläche, Grund begehbar. Er ist mit derselben Wiese bewachsen wie das Land |
| `bergsee_pumpe` | Arbeitende Uferpumpe am Bergsee, klares Flachwasser; der Strahl ist am Bildrand angeschnitten |
| `schwimmpumpe` | Schwimmpumpe am linken Bildrand angeschnitten, Schaumkante am Ponton (ganz zu sehen in der Nahaufnahme) |

Nahaufnahmen: `Docs/Reports/QA-014/schwimmpumpe_saugturm_strahl.png`, `Docs/Reports/QA-014/uferpumpe_kugeltank_strahl.png`.

## Abnahme der offenen Prüfungen (08.12.2026, nach `b64289c`)

### Testläufe

| Lauf | Stand | Ergebnis |
| --- | --- | --- |
| EditMode vollständig | `b64289c` | 889 / 889 |
| PlayMode `UnderwaterPlayTests` (neu) | `b64289c` | 1 / 3: Strahl legt Speicher an (Befund 1) |
| PlayMode `UnderwaterPlayTests` | nach Korrektur von Befund 1 | 3 / 3 |
| **PlayMode vollständig** (45 min) | mit Befunden 1–4 korrigiert | **191 / 195**, vier Fehlschläge siehe unten |
| PlayMode gezielt: `ExpeditionTests`, `EarthEquipmentTests`, `BugfixPlayTests`, `SeaPumpPlayTests`, `UnderwaterPlayTests`, `Upl07`, `Upl08` | Endstand, frischer Windows-Build | 24 / 24 |
| **EditMode vollständig** | Endstand | **889 / 889** |

Die vier Fehlschläge des vollständigen PlayMode-Laufs:

| Test | Ursache | Jetzt |
| --- | --- | --- |
| `EarthEquipmentTests.HotbarHoldsOnlyToolsAndTheDrillMines` | Der Test nahm das erste Partikelsystem unter dem Spieler, das sind seit #217 die Schwebeteilchen. Selektor zeigt jetzt auf „Abbausplitter“, die Aussage ist unverändert | grün |
| `ExpeditionTests.WindowsHostAcceptsGuestDrillAndRestoresItOnRejoin` | `Builds/Prototyp` war ein v20-Build („Host v20, Gast v22“) | grün mit frischem Build |
| `ExpeditionTests.WindowsHostAcceptsGuestUnloadAndShipment` | wie oben | grün mit frischem Build |
| `FollowUpPlayTests.Net03_AHostAcceptsThreeGuests` | `ExpeditionCrew.GuestCount` fehlt: Koop mit drei Gästen ist nicht gebaut. Schon vor diesem Auftrag rot (`STAND_2026-12-03b.md`) | **weiter rot** |

Der vollständige PlayMode-Lauf wurde nach den letzten Änderungen (Autosave-Weg, Testselektor) nicht wiederholt.

### Gefundene und behobene Fehler

| # | Befund | Gefunden durch | Korrektur |
| --- | --- | --- | --- |
| 1 | Der Übergabestrahl legte je Frame Speicher an (5 880 Allokationen in 120 Aufrufen bei der Uferpumpe, 1 560 bei der Schwimmpumpe); ohne Kugeltank suchte er jeden Frame neu | `UnderwaterPlayTests.Work01` | Emitter wird gemerkt, Suche höchstens zweimal je Sekunde; jetzt 0 |
| 2 | Der Strahl war kaum zu sehen und lief durch die Tankkugel | Sichtprüfung | Eigener Shader `WaterBeam`, Bogen vom Flansch in die Schale |
| 3 | Die Stelzen der Schwimmpumpe klappten mit den Wellen aus und ein | Sichtprüfung | Aufsetzen zählt am ruhigen Pegel (`PumpSlot.Aground`), Prüfung in `Work01` |
| 4 | Zwei Warnungen „Only custom filters can be played“ bei jedem Start | Testprotokoll | Tonquellen werden inaktiv eingerichtet |
| 5 | **Koop-Tests überschrieben den echten Autosave** (älter als dieser Auftrag): Trennen des Gasts und Beenden des Hosts umgingen die Testsperre | Vergleich der Spielstände nach dem Lauf | Alle Autosave-Wege laufen über `SaveAutomatically`. Die Dateien wurden aus der Sicherung zurückgespielt; nach dem nächsten Lauf waren sie bytegleich |

### Spielstand v21

Geprüft an einer Kopie des echten Autosaves (v21), geladen im Play Mode, als v22 gespeichert und wieder geladen:

| Kopie | Ergebnis |
| --- | --- |
| unverändert (keine Pumpe) | lädt, 438 502 Cr unverändert, nichts entnommen |
| von Hand ergänzt: gebaute Pumpe mit 5 m³ im Tank | lädt, 438 562 Cr (+60), Entnahme 0 (Tank floss zurück) |

### Bildzeit

**Windows-Build**, `-ph-benchmark-harbor`, 1920×1080, VSync aus, abwechselnd gestartet, je drei Läufe. QA-013 ist der Stand
vor der Wasser-Überarbeitung. Rohberichte: `Logs/QA-014/` (nicht im Repo).

| Build | Mittel (3 Läufe) | Median | P95 | P99 |
| --- | --- | --- | --- | --- |
| QA-013 (vorher) | 4,73 / 4,77 / 4,66 ms | 4,66 / 4,66 / 4,56 | 5,51 / 5,70 / 5,53 | 6,04 / 6,96 / 6,77 |
| QA-014 (nachher) | 4,66 / 4,82 / 4,84 ms | 4,61 / 4,74 / 4,75 | 5,39 / 5,62 / 5,62 | 5,88 / 6,18 / 6,23 |

Kein Unterschied außerhalb der Streuung.

**Unterwasser-Effekt** (Editor, 1920×1080, 3,7 m Tiefe am Kai, `UnderwaterView` an und aus im Wechsel, je 8 s):

| Paar | GPU-Median mit | GPU-Median ohne | Unterschied |
| --- | --- | --- | --- |
| 1 | 3,04 ms | 2,93 ms | 0,11 ms |
| 2 | 3,02 ms | 2,83 ms | 0,19 ms |
| 3 | 2,95 ms | 2,68 ms | 0,27 ms |

Planziel ≤ 0,5 ms im Editor eingehalten. Der Vergleich enthält Pass, Volume und Teilchen zusammen.

**Editor, `MeasureFrames(12)`:**

| Ansicht | Median | P95 | P99 | Hinweis |
| --- | --- | --- | --- | --- |
| `meer_halb`, Lauf 1 | 9,14 ms | 10,95 ms | 12,40 ms | Basis: 8,64 / 10,30 / 11,68 |
| `meer_halb`, Lauf 2 | 9,07 ms | 10,83 ms | 12,66 ms | |
| Drei arbeitende Pumpen und Kugeltank am Kai | 9,60 ms | 12,27 ms | 21,90 ms | ein Lauf direkt nach dem Bau, keine Vergleichsmessung |

`meer_halb` ist im Editor rund 0,5 ms langsamer als die Basis (dort ein Lauf). Die Ursache ist nicht aufgeschlüsselt; im Build
zeigt sich am Hafen kein Unterschied.

### Weiter nicht geprüft

- **Ton:** Pumpenton und Unterwasser-Ton sind nur über ihren Zustand geprüft (Stimmen, Tiefpass, Auslöser), niemand hat sie gehört.
- **Koop:** Dass ein Gast in einem zweiten Prozess selbst eine Pumpe baut. Geprüft sind Abbau, Entladen und Versand mit
  Windows-Host und der fallende Pegel beim Gast über eine echte Verbindung (`Sea03`, ein Prozess).
- **Gamepad** an den neuen Gebäuden und der Wasserplatzierung.
- **Ausleger des Saugturms** am Ansaugpunkt: auf den Bildern nicht zu beurteilen, nur `PumpRigTests`.
- **Dauerlauf:** Das Leeren des Meers über 67 Minuten ist gerechnet (`PumpRulesTests`), nicht gespielt. Gesehen sind 30 % und 0 %
  über den Entwickler-Füllstand.
- Bildzeit unter Wasser und mit arbeitenden Pumpen im Windows-Build.

### Gestaltung, offen

- Der Meeresgrund trägt dieselbe Wiese wie das Land, unter Wasser und nach dem Leeren. Glaubwürdiger wären Sand und Seegras.
- Kaustik am Grund ist im Standbild auch nach der Verstärkung kaum als Muster zu erkennen.
