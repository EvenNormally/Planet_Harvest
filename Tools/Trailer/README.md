# Trailer: Schnitt und Ton

Alles liest dieselbe Schnittliste `edl.py`. Python: `Builds/Trailer2/venv/bin/python` (unten `P`), Aufrufe aus dem Projektroot.

```sh
P=Builds/Trailer2/venv/bin/python
$P Tools/Trailer/cut.py                          # Schnittliste prüfen, Tabelle mit Filmzeiten und fehlenden Bildern
$P Tools/Trailer/mix.py                          # Ton → out/mix.wav, out/mix_bericht.json (rechnet die Musik bei Bedarf neu)
$P Tools/Trailer/render.py --lang de --preview   # schnelle 1080p-Vorschau (…_vorschau.mp4)
$P Tools/Trailer/render.py --strict              # fertig: de und en, je 2160p und 1080p; fehlende Bilder sind ein Fehler
$P Tools/Trailer/check.py                        # alle Dateien in out/ prüfen (Exit 1 bei Fehlern)
```

- Reihenfolge: `mix.py` **vor** `render.py`. Hat sich nur der Ton geändert: `mix.py`, dann `render.py --mux [--lang … --preview]`.
- `--range 21 27` rendert nur ein Zeitfenster (Filmsekunden), Dateiname mit `_21-27s`. `--edl DATEI` nimmt eine andere Liste.
- `mix.py --stems` schreibt Musik und Geräusche zusätzlich einzeln; `--music DATEI` nimmt eine fertige Musik.
- `titles.py --lang en --out ORDNER` schreibt alle Titel als Einzelbilder auf Grau.
- `despeckle.py SHOT_DIR --dry --sheet BLATT.jpg` schlägt Leuchtpunkte vor, die nur ein einziges Bild lang da sind (ein Pixel weit über
  allem, was das Spiel beleuchtet, wächst durch den Bloom zu einer Lichtkugel); Brocken und Funken schlägt es auch vor, darum erst das
  Blatt ansehen und dann nur die bestätigten Stellen ausbessern: `despeckle.py SHOT_DIR --only BILD:X,Y`. Das Original bleibt in
  `shots/_speckle/`. Seit die Aufnahme den Bloom begrenzt (`TrailerDetail`), ist das nur noch das Netz darunter.
  `despeckle.py SHOT_DIR --calm VON-BIS [--circle X,Y,R]` beruhigt einen klein gesehenen Planeten, auf dem Leuchtpflanzen funkeln
  (kleiner als ein Pixel, in einem Bild getroffen, im nächsten nicht): Wo das weichgezeichnete Bild heller ist als das davor und das
  danach, tritt das Mittel der beiden Nachbarbilder an die Stelle (nie heller als das Bild selbst). Benutzt für den Planeten im
  Finale (`19_Finale --calm 91-334 --circle 1940,1960,390`).
- Ausgaben: `Builds/Trailer2/out/`; `out/bild/` enthält die Bilder ohne Ton und je Datei `*.schnitt.json` (Stand des Schnitts).

## Schnittliste

Filmbild `f` eines Clips ist immer Quellbild `in + (f - Clipbeginn)`: kein Tempo, kein Zoom, keine Auslassung.

**CLIPS**: `shot` (Ordner unter `Builds/Trailer2/shots`, `None` = Schwarz), `in`, dazu **entweder** `out` (Bild hinter dem letzten)
**oder** `until` (Filmsekunde, in der der nächste Clip beginnt; Bilder für dessen Kreuzblende kommen automatisch dazu).
Optional `xfade` (Kreuzblende vom vorigen Clip), `fade_in`/`fade_out` (von/nach Schwarz), alles in Bildern; `db`, `mute_sounds`, `tail`.
Mit `until` bleiben alle späteren Clips stehen, wenn ein `in` sich ändert; mit `out` verschiebt sich, was folgt.
Einstellungen mit HUD gibt es je Sprache: Liegt neben `NAME` ein Ordner `NAME_en` (gleiche Länge), nimmt die englische Fassung ihn.
Fehlt eine Einstellung oder wird sie gerade aufgenommen, steht dort „fehlt: NAME“. Reicht eine fertige nicht, ist das ein Fehler.

**Zeiten** in TITLES, CUES, SOUNDS, SFX_DIPS: Filmsekunde `12.5`, Clipbeginn `("05_Dynamit",)` oder Quellbild `("05_Dynamit", 92)`.
Die letzten beiden wandern mit dem Schnitt, auch die Musik (`CUES` → `music.py --cues`).

**TITLES**: `at`, `to`, `de`, `en`, `style` (`gross`, `klein`, `logo`), `y` (Mitte, 0 oben … 1 unten), `size`, `fade_in`, `fade_out` (s),
`sub_de`/`sub_en` (Unterzeile). `{Wort}` = Akzentfarbe, `\n` = neue Zeile. Zu breite Zeilen werden kleiner gesetzt.

**SOUNDS** (handgesetzt): `at` oder `shot` (+ `frame`), `name` (Kennung aus `Tools/Audio/katalog.json`) oder `file`, `db`, `pan`, `dur`,
`fade_in`, `fade_out`. Klänge aus den Aufnahmeberichten kommen von selbst; Motor- und Umgebungsschleifen stehen dort nicht.
`SOUND_MUTE` filtert Namen, `SOUND_LEVEL` ändert Pegel, `SFX_DB`/`MUSIC_DB` sind die Hauptregler.
Im Bericht von `mix.py` sollten Musik und Geräusche je Clip etwa gleichauf liegen (±4 LU), große Schläge darüber.
