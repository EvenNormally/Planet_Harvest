# Klangbausatz: Kurzanleitung

Alle Klänge des Spiels entstehen hier: als Rezept (Python, numpy), offline gerechnet, geprüft, dann ins Projekt kopiert.
Kein KI-Audiomodell. Fremde Aufnahmen nur unter CC0 und nie roh.

## Dateien

| Datei | Aufgabe |
|---|---|
| `katalog.json` | **Einzige Quelle**: jede Kennung mit Gruppe, Art (`1` Einzelklang, `L` Schleife), Varianten, Länge, Pegelklasse, Reichweite, Beschreibung. `nr` nie ändern, nur hinten ergänzen. |
| `rezepte/r_<gruppe>.py` | je Gruppe ein Modul, je Kennung eine Funktion `def Kennung(v, rnd)` |
| `au_core.py` | Werkzeuge der Rezepte: Oszillatoren, Rauschen, Hüllkurven, Filter, Hall, Körnung, Schleifen, Pegel, Aufnahmen lesen |
| `au_audit.py` | Abschluss (`finish`), Kennwerte (`measure`), Prüfung (`audit`) |
| `au_sheet.py` | Kontrollblatt: Wellenform und Spektrogramm je Datei |
| `build_klaenge.py` | bauen, prüfen, installieren |
| `quellen.json`, `fetch_quellen.py` | fremde CC0-Pakete: Seite, Datei, SHA-256, Lesedatum |
| `quellen_blatt.py` | Kontrollblatt fremder Aufnahmen (ansehen, bevor man sie verwendet) |
| `katalog_to_cs.py` | schreibt `Assets/_Game/Audio/SoundId.cs` |
| `manifest.json` | der installierte Stand; ihn liest der Import in Unity |

`quellen/` und `out/` sind nicht eingecheckt.

## Befehle (im Projektroot; `blender` = `/Applications/Blender.app/Contents/MacOS/Blender` auf dem Mac)

```sh
python3 Tools/Audio/fetch_quellen.py                                   # CC0-Pakete holen (einmal)
blender --background --factory-startup --python Tools/Audio/build_klaenge.py -- <Gruppe …|all> --out Tools/Audio/out
blender --background --factory-startup --python Tools/Audio/build_klaenge.py -- schritte --out Tools/Audio/out --nur StepStone,StepSoil
blender --background --factory-startup --python Tools/Audio/quellen_blatt.py -- kenney_scifi --out Tools/Audio/out/quellen
python3 Tools/Audio/build_klaenge.py -- all --out Tools/Audio/out --install   # kopiert nur geprüfte Klänge
python3 Tools/Audio/katalog_to_cs.py                                   # nach Änderung am Katalog
```

Danach in Unity **Planet Harvest → Klänge → Klänge importieren** und zum Hören **Planet Harvest → Klänge → Abhören**.

Der Build schreibt `out/<gruppe>/<Kennung>_<n>.wav`, `out/manifest/<gruppe>.json` und die Blätter
`out/blatt/klang-<gruppe>.png` mit `.txt` (bei `--nur`: `klang-<gruppe>-teil.*`). Er endet mit Fehler, solange Befunde offen sind.

## Ein Rezept

```python
from au_core import *

def StepStone(v, rnd):      # v = Variante 0 … n-1, rnd = numpy-Generator, je Kennung und Variante fest
    ...
    return signal           # mono (n,) oder stereo (n, 2), 44,1 kHz; Pegel egal
```

- Zufall nur aus `rnd`, damit ein Build sich wiederholt.
- `finish` übernimmt: Rumpeln unter 22 Hz weg, Stille an den Enden weg, saubere Ein- und Ausblendung, Spitze auf −3 dBFS,
  Varianten gleich laut. Schleifen bleiben in der Länge unangetastet: ihre Naht muss das Rezept selbst schließen
  (`loopable`, oder Rhythmus und Töne mit ganzer Periodenzahl: `snap`, `periods`).
- Wie laut ein Klang im Spiel ist, bestimmt nicht die Datei, sondern die Pegelklasse im Katalog: Der Import rechnet aus
  der gemessenen Lautheit (`laut`) die Lautstärke aus.
- Aufnahmen: `source('paket/datei.ogg')`. Der Build notiert jede verwendete Datei; `--install` schreibt daraus `Quellen_CC0.txt`.
- Ausnahme von der Prüfung nur mit Grund im Modul: `AUDIT_ALLOW = {"Kennung": {"Anfang des Befunds": "Grund"}}`.

## Was die Prüfung verlangt

Mono oder stereo laut Katalog · Länge im Bereich (`exakt` auf 2 ms) · kein Gleichanteil · nicht still · Stereo löscht sich in
Mono nicht aus · Einzelklang: setzt in 12 ms ein, klingt aus statt abzureißen · Schleife: kein Sprung und kein Pegelsprung an
der Naht · Varianten: gleich laut, aber nicht derselbe Klang · Aufnahme nicht roh übernommen · Quelle CC0.

## Das Kontrollblatt lesen

Je Datei eine Kachel mit Nummer (`L` = Schleife, rotes `!` = Befund), oben die Wellenform, unten das Spektrogramm
(40 Hz unten bis 20 kHz oben, logarithmisch, 80 dB Farbumfang). **Schleifen sind um die halbe Länge gedreht**: Die Naht
liegt in der Mitte unter den weißen Marken. Sieht man dort eine Kante, hört man sie.
Die `.txt` nennt je Datei Länge, Lautheit, Anstieg, Abfall, Schwerpunkt und die Energie in fünf Bändern
(unter 120 Hz, bis 500, bis 2000, bis 6000, darüber; dB relativ zur Summe).

Niemand im Bausatz kann hören. Das Blatt und die Zahlen sind die Kontrolle; das letzte Wort hat das Ohr im Abhörfenster.
