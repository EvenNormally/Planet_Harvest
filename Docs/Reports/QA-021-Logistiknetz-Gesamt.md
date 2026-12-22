# QA-021 · Gesamtes Logistiknetz im Lauf (Phase 10)

Branch `feature/logistiknetz`, 22.12.2026. Plan `Docs/Design/LOGISTIKNETZ_PLAN.md` Kap. 16, Szenarien 25 (ganzes Netz) und 26
(Dauerlauf). Entscheidung `ENTSCHEIDUNGEN.md` #307.

## Bedingungen

- Unity-Editor 6000.3.28f1 im Play Mode auf macOS (Apple M4), Editorfenster im Hintergrund.
- Testwelt, Station 82 (`TestWorld/Stations/WholeNetworkStation`, nur auf Abruf aufgebaut; Station 4C vorher abgebaut, weil
  beide zusammen die Sortierergrenze 8 überschritten).
- Aufbau:
  - Sammeldrohnenstation mit Flächenräumer daneben;
  - Frachtdock im Entladebetrieb mit geparktem Schwebetransporter (400 m³ Eisenerz je Ladung; eine neue Ladung kommt, wenn
    Laderaum und Dock leer sind). Stein und Erde bringen die Sammeldrohnen aus der Kiste des Flächenräumers;
  - beide in einen Zusammenführer, von dort eine gemischte Hauptleitung Mk II im Zickzack mit Abzweig am ersten Mast (Knotenmast)
    zu Lager B, Ende im Sortierer;
  - Sortierer A: Filter Eisenerz → Lager A, B: Rest → Lager B;
  - ein Verbraucher leert Lager B laufend und Lager A ab drei Vierteln Füllung (abgebucht im Materialbuch der Testwelt).
- `TestWorldNetworkPlayTests`, je Test ein eigener Lauf.

## Ergebnisse

| Test | Prüfung | Ergebnis |
| --- | --- | --- |
| `TwnTheWholeNetworkRunsAndSurvivesASaveInFullSwing` | Eisen nur in Lager A, Verbraucher bekommt den Rest, Drohnen fliegen; Speichern und Laden mitten im Lauf, danach liefert die Hauptleitung weiter, Bilanz stimmt | bestanden |
| `TwnALateGuestGetsTheSameNetwork` | Gast-Probe tritt im vollen Lauf bei: gleiche Ketten, Gebäude, Drohnen (±1) | bestanden; Beitritt 71 KB, danach 717 KB in 3 s (ganze Testwelt) |
| `TwnTheNetworkRunsTenMinutesWithoutLossOrGrowth` | 600 s Spielzeit bei Zeitfaktor 4, Bilanz alle 10 s Echtzeit, Stau < 30 s, Speicher ≤ +5 % | bestanden |

### Dauerlauf (10 min Spielzeit)

| Größe | Ziel | Gemessen |
| --- | --- | --- |
| Durch die Hauptleitung geliefert | > 1 000 m³ | 2 418 m³ |
| Längster Stillstand der Hauptleitung | < 30 s | 1,0 s |
| Verwalteter Speicher vorher → nachher | ≤ +5 % | 1 528,3 → 1 528,4 MB (+0,01 %), Spitze 1 677,5 MB |
| Bilanzprüfungen der Testwelt | alle ohne Fehler | alle ohne Fehler |
| Nativer Speicher am Ende | – | 1 120 MB |

Frühere Läufe scheiterten am Aufbau der Station, nicht am Netz:
- Nach der ersten Ladung des Transporters und der Kiste des Flächenräumers kam nichts mehr nach, die Hauptleitung stand 470 s.
  Seitdem bringt die Station neue Ladungen und leert auch Lager A.
- Mit Eisen und Stein im Laderaum gab die Dockkette zuerst den Stein ab. Ob das Eisen in 120 s Lager A erreichte, hing vom
  Zeitpunkt ab (im vollständigen PlayMode-Lauf zweimal nicht). Seitdem trägt der Transporter nur Eisenerz.

### Sammeldrohnen (EditMode, `NetworkBalanceTests`)

Simulation in Schritten von 1/60 s, Planetenradius 344 m, sechs Kisten eines Flächenräumers im Ring bei zwei Dritteln des
Radius, Stationslager wird laufend geleert.

| Stufe | Tabelle | Gemessen | Abweichung |
| --- | --- | --- | --- |
| I | 300 m³/min | 285 m³/min | −5 % |
| II | 1 050 m³/min | 1 000 m³/min | −5 % |
| III | 3 700 m³/min | 3 630 m³/min | −2 % |

## Nicht gemessen

- Bildzeit mit Station 82 (der Lauf misst Bilanz und Durchsatz, nicht die Bildzeit; Grundlast der großen Netze steht in QA-020).
- Windows-Build, Gamepad, zwei echte Instanzen.
- Ein einstündiger Dauerlauf.
