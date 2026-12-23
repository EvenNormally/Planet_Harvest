# QA-026 · Leistung vorher und nachher, Dreieckszahlen, Sichtprüfung der neuen Modelle

Branch `feature/modelle-figuren-leistung`, 23.12.2026. Entscheidungen `ENTSCHEIDUNGEN.md` #408–#431.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Mac mini, Apple M4, 16 GB). Die Bildratengrenze hat kein Test eigens
  gesetzt.
- Gemessen über `ProfilerRecorder`: „Main Thread“ (Zeit je Bild) und „GC Allocated In Frame“. Angegeben sind Median und
  95. Perzentil über je 240 Bilder. **Jede Zeile ist eine einzelne Messung** (ein Lauf vorher, ein Lauf nachher).
- „Vorher“: Stand `1630209` (Kanone und Wald aus QA-025 von derselben Nacht, UI und Netz vor der ersten Änderung dieses
  Auftrags neu gemessen). „Nachher“: Arbeitsbaum dieses Branches mit allen Änderungen, gemessen um 05:35 Uhr bei ruhendem
  Rechner (kein Blender-Lauf nebenher), ohne Beweisbilder.
- Tests: `CannonModelPlayTests.TheCannonCostIsMeasured`, `FloraPlayTests.TheForestCostIsMeasured`,
  `UiEvidencePlayTests.TheUiCostIsMeasured`, `NetworkLoadPlayTests.NetAThousandMastsStayWithinTheBudget` und
  `NetAGuestFollowsAThousandMasts`.

## Ergebnisse

Hauptthread in ms, Median (P95).

| Messung | Zustand | vorher | nachher |
| --- | --- | --- | --- |
| Kanone | Modell aus | 6,29 (10,82) | 6,01 (6,93) |
| Kanone | in Ruhe | 7,85 (11,79) | 6,40 (7,99) |
| Kanone | Lader arbeitet | 7,86 (11,90) | 6,37 (7,86) |
| Kanone | Laden (Zündfolge) | 7,61 (14,47) | 6,23 (7,85) |
| Kanone | Schuss | 7,62 (12,30) | 6,24 (8,18) |
| Wald | aus, Stand | 6,99 (9,80) | 6,12 (6,99) |
| Wald | aus, Drehen | 6,15 (10,61) | 5,46 (7,09) |
| Wald | an, Stand | 8,78 (9,28) | 7,26 (8,01) |
| Wald | an, Drehen | 8,31 (9,70) | 7,19 (8,11) |
| UI | HUD aus | 7,63 (11,21) | 6,29 (7,73) |
| UI | HUD | 7,64 (11,36) | 6,49 (7,63) |
| UI | Inventar offen | 8,84 (10,00) | 6,91 (8,31) |
| UI | Gerätefenster offen | 8,94 (14,78) | 7,33 (9,12) |
| Netz (Host) | leere Welt | 8,04 (11,11) | 6,61 (7,73) |
| Netz (Host) | 1024 Masten, Blick vom Boden | 10,84 (11,49) | 8,84 (9,61) |
| Netz (Host) | 1024 Masten, Blick von oben | 12,53 (13,69) | 11,81 (12,34) |

Weitere Werte:

| Größe | vorher | nachher |
| --- | --- | --- |
| Kanone: Aufpreis des Modells in Ruhe (Ruhe minus „Modell aus“) | 1,56 ms | 0,39 ms |
| Wald: Aufpreis im Stand (an minus aus) | 1,79 ms | 1,14 ms |
| Wald: Aufpreis beim Drehen | 2,16 ms | 1,73 ms |
| Wald: Renderer selbst (`FloraRenderer.LastFrameMs`), Stand / Drehen | 0,59 / 0,64 ms | 0,40 / 0,43 ms |
| Wald im Blick | 2.159 Pflanzen, 377 Schatten, 206 Aufrufe | 2.161 Pflanzen, 377 Schatten, 207 Aufrufe |
| Gast bei 1024 Masten: Datenstrom gesamt | 67 KB/s | 39 KB/s |
| Gast bei 1024 Masten: Strahlinhalt | 10,8 KB/s | 10,3 KB/s |
| Host, 1024 Masten vom Boden: Netzanteil je Bild | 0,955 ms | 0,917 ms |
| Sockel der Allokation je Bild (alle Zustände) | 9.959 B | 9.907 B |

## Einordnung

- **Kanone:** Der Aufpreis des Modells fällt auf etwa ein Viertel. Ursache ist das Zusammenfassen der unbewegten Teile
  (#417): je Detailstufe 147 Renderer, davon 26 mit Schatten.
- **Wald:** Im Stand hält der Renderer seine Stapel (#419); der Aufpreis sinkt um gut ein Drittel. Beim Drehen müssen die
  Stapel weiter neu gebaut werden, dort ist der Gewinn kleiner. Das Planziel von 1,5 ms für den Wald hält jetzt der Stand,
  das Drehen noch nicht.
- **Grundlast:** Auch die Zeilen ohne das jeweilige System sind schneller (zum Beispiel „Modell aus“, „HUD aus“, leere
  Welt). Dazu tragen die URP-Einstellungen (#422), die ruhende Station und das Entwicklerpanel ohne `OnGUI` bei. Ein Teil
  des Unterschieds ist aber Streuung zwischen zwei Einzelläufen: Die Vorher-Läufe haben auffällig hohe P95-Werte. **Die Mediane der Grundlast taugen deshalb als Richtung, nicht als genaue Differenz.**
  Belastbarer sind die Aufpreise innerhalb eines Laufs (zweite Tabelle).
- **Inventar und Gerätefenster:** Die Vorschaukameras rendern ohne Konturmasken, Schatten und Nachbearbeitung (#421). Der
  Aufpreis eines offenen Inventars sinkt von 1,2 ms auf 0,4 ms über dem HUD.
- **Koop:** Der Gast empfängt bei gleichem Geschehen gut 40 % weniger Daten (#424). Der Strahlinhalt selbst war schon
  vorher auf Änderungen beschränkt und bleibt gleich.
- **Sockel der Allokation:** Die rund 10 KB je Bild sind geblieben. Das Entwicklerpanel war nicht die Ursache; sie ist
  weiter offen.

## Dreieckszahlen der neuen Modelle

Zahlen aus den Manifesten der Kits (LOD0 / LOD1 / LOD2).

| Modell | vorher | nachher |
| --- | --- | --- |
| Resonanzgabel | rund 45.000 bis 58.000, ohne Detailstufen | 24.832 / 7.790 / 1.916 |
| Plasma-Peitsche | wie oben | 21.658 / 6.512 / 1.856 |
| Gravitationsgreifer | wie oben | 24.422 / 7.810 / 1.914 |
| Phasen-Zerleger | wie oben | 16.060 / 6.812 / 1.824 |
| Nanit-Schwarm | 46.008, ohne Detailstufen | 24.380 / 7.572 / 1.890 |
| Singularitäts-Werfer | 45.160, ohne Detailstufen | 24.844 / 7.752 / 1.894 |
| HoverBike | 51.605 in LOD0 | 28.928 / 11.761 / 3.694 |
| HoverHauler | 71.463 in LOD0 | 46.954 / 21.001 / 5.688 |
| Riesenbohrer | 89.679 / 47.629 / 11.591 | 54.529 / 29.167 / 7.093 |
| Schaufelradbagger | 111.151 / 58.115 / 11.527 | 85.020 / 34.291 / 7.370 |
| Driftsammler | 59.740 in LOD0 | 59.388 / 20.795 / 4.029 |
| Leviathan | 93.808 in LOD0 | 92.792 / 30.060 / 7.248 |
| Kristallkrabbe | 87.864 / 32.942 / 8.600 | 86.994 / 30.453 / 7.029 |
| Figuren (je Figur) | Budget 12.000 / 4.000 / 1.400 | 11.722 bis 11.882 / 3.980 / 1.390 |

Materialplätze der Alien-Werkzeuge: vorher 23 bis 41, jetzt zwei (`PH_finish` und ein Leuchtplatz).

## Sichtprüfung

Bilder in `Docs/Reports/QA-026/`. Alle von der Leitung angesehen.

| Bild | Was es zeigt | Befund |
| --- | --- | --- |
| `figur_vergleich_Orange.jpg` (ebenso `Blue`, `Yellow`, `Green`) | je Ansicht links die Referenz, rechts das neue Modell (vorn, Seite, hinten; Blender, Cycles) | Vorn und hinten nah an der Referenz. In der Seitenansicht nach einer Nachbesserung runder und tiefer; die Referenz bleibt noch etwas gedrungener (Kopf im Verhältnis größer, Beine kürzer). |
| `titel.jpg` | Titelszene im Spiel | Die Crew steht auf dem Boden, niemand schwebt. |
| `titel_traeger_1.jpg`, `titel_traeger_2.jpg` | Träger im Titel von der Seite, 0,2 s Abstand | Er läuft mit `Stroll`, die Füße stehen im Gras auf Bodenhöhe, der Schritt wandert weiter. |
| `figuren_werkzeug.jpg` | Orange, Yellow und Blue in der Haltepose mit Resonanzgabel, Gravitationsgreifer und Singularitäts-Werfer (Unity, Editor) | Die Werkzeuge sitzen in der neuen Faust. |
| `werkzeuge_unity.jpg` | die sechs Alien-Werkzeuge im Unity-Shader | Perlmutt-Schimmer sichtbar, je Gerät eine Akzentfarbe. |
| `fahrzeuge_unity.jpg` | die Fahrzeugbilder aus Unity (`IconBaker`) | Alle sieben vollständig, in Spielmaterial und mit ihrer Akzentfarbe (Industrie orange mit cyanfarbenem Licht, Sammler cyan, Krabbe pink, Leviathan orange im Maul). Standbilder aus dem Bildbäcker, keine Fahrt im Spiel. |
| `kanone_gesamt.jpg`, `kanone_ring.jpg`, `kanone_ring_oben.jpg` | Kanone nach dem Zusammenfassen der festen Teile | Unverändert vollständig; Statusanzeige, Baken und Rohrlampen leuchten jetzt. |
| `wald_boden.jpg`, `wald_oben.jpg`, `urwald_boden.jpg` | Wald nach den Änderungen am Renderer | Dicht wie zuvor, keine fehlenden Stapel oder Schatten im Bild. |
| `urp/vorher_*.jpg`, `urp/nachher_*.jpg` | Wald von oben, Urwald am Boden und Kanonenring vor und nach den URP-Einstellungen | Kein sichtbarer Unterschied. |

## Grenzen der Messung

- Einzelläufe im Editor auf einem Mac; kein Windows-Build, keine GPU-Zeiten.
- Die Vorher-Läufe für UI und Netz liefen, als auf dem Rechner noch nichts anderes arbeitete; der Vorher-Lauf für Kanone
  und Wald stammt aus QA-025 wenige Stunden früher.
- Autospeichern im Hintergrund (#423) ist nicht gemessen, nur über `SaveQueueTests` und die Speichertests geprüft.
- Die Fußanpassung am Hang und vier Figuren zugleich sind nicht eigens gemessen (der geplante Messtest mit vier Figuren
  ist nicht entstanden).
