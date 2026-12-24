# Netz- und Durchdringungsprüfung für alle Blender-Kits

Ein Prüfkern für alle Kits. Jeder Export wird geprüft, offene Befunde verhindern ihn (Rückgabewert 1). Schwellen: ENTSCHEIDUNGEN #316.

| Datei | Inhalt |
| --- | --- |
| `mesh_audit.py` | der Prüfkern (Beschreibung aller Prüfungen im Dateikopf) |
| `mesh_clean.py` | bereinigt jede gezeichnete Form einzeln, bevor sie ins Teil kommt; merkt sich die Quellzeile (`src`) |
| `rider.py` | Platz für die sitzende Figur (`RIDER_CLEAR`) |
| `fbx_audit.py` | prüft fertige FBX-Dateien |
| `kit_install.py` | Prüfstempel im Manifest und `--install` |

Anbindung der Kits: `fahrzeuge/fahrzeug_audit.py`, `gebaeude/gebaeude_audit.py`, `werkzeuge/werkzeug_audit.py`. Das Kit `konstruktion`
(Bauteile der Spieler) nutzt Läufer und Netzprüfung des Gebäude-Kits und prüft dazu die Fugen (`konstruktion/k_fugen.py`,
`konstruktion/KIT_READY.md`).

## Befehle

```sh
BL="/Applications/Blender.app/Contents/MacOS/Blender --background --factory-startup --python"      # in zsh: ${=BL}
KIT=Tools/Blender

# schneller Prüflauf ohne Export
$BL $KIT/fahrzeuge/build_fahrzeug.py -- f08_towdrone     --no-export --no-bake --audit DIR [--audit-shots]
$BL $KIT/gebaeude/build_gebaeude.py  -- g01_werkstatt    --no-export --no-bake --audit DIR [--audit-shots]
$BL $KIT/werkzeuge/build_tool.py     -- t08_gravitationsgreifer --no-export    --audit DIR [--audit-shots]

# Bau mit Vertrag und Prüfung (Bericht in OUT/audit), danach ins Projekt
$BL $KIT/fahrzeuge/build_fahrzeug.py -- f08_towdrone  --out OUT [--install]      # baut und installiert in einem Lauf
$BL $KIT/gebaeude/build_gebaeude.py  -- g01_werkstatt --out OUT
python3 $KIT/gebaeude/build_gebaeude.py -- g01_werkstatt --out OUT --install      # kopiert nur, baut nichts
$BL $KIT/werkzeuge/build_tool.py -- t08_gravitationsgreifer --out OUT
python3 $KIT/werkzeuge/build_tool.py -- t08_gravitationsgreifer --out OUT --install

# Städte und Ruinen: Prüfung vor dem Export, nur mit --audit
$BL $KIT/staedte/build_staedte.py -- Harbor_Gate --audit=DIR [--no-export]

# fertige FBX (Ruinen, Kanone, Station, Deko)
$BL $KIT/common/mesh_audit.py -- --fbx DATEI.fbx [...] --report DIR [--allow FILE.json] [--axes auto|kit|coast]
    [--ground auto|Y|none] [--size M] [--each] [--no-fail]
```

Bericht: `<Name>_audit.txt` (alle Befunde) und `.json`; die Konsole zeigt nur die größten. Kanone: `--size 14`, sonst zählt ihre Höhe
von 115 m als Maßstab. Sammeldateien mit Modellen nebeneinander oder übereinander: `--each`.

## Befunde

| Klasse | Bedeutung | Übliche Lösung |
| --- | --- | --- |
| `hygiene` | je Teil: doppelte Punkte (< 0,01 mm), Flächen ohne Inhalt, Splitter, Kanten mit mehr als zwei Flächen, lose Punkte und Kanten, verdrehte oder gefaltete Flächen, umgestülpte Körper, doppelte Flächen | Form an der genannten Zeile richtig zeichnen |
| `zfight` | gleich gerichtete Flächen zweier Körper < 0,2 mm: flimmern | klar versenken oder klar abheben |
| `near` | dasselbe unter max(1 mm, Größe · 0,00015); Modelle unter 1,25 m: Größe · 0,0008 (Werkzeug von 0,5 m: 0,4 mm) | Abstand vergrößern |
| `graze` | Flächen zweier Körper schneiden sich unter 15° | steiler eintauchen lassen oder trennen |
| `open` | offener Rand, der von außen zu sehen ist | Rand in den Körper darunter versenken oder schließen |
| `float` | Körper, die nichts hält; Lücke über max(4 mm, Größe · 0,0016) | anschließen; ein ganzes freies Teil (Rotor) zählt nicht |
| `motion` | ein bewegtes Teil trifft in seinem Bereich ein anderes: mehr als Ruhewert · 1,5 + 2 Flächenpaare | Platz schaffen oder Bereich ändern |
| `group` | dasselbe für gemeinsame Posen (`AUDIT_GROUPS`) | wie oben |
| `rider` | Fahrzeugfläche mehr als 20 mm in der Figur (`RIDER_CLEAR`) | Sitz, Haube oder Hebel verschieben |

Bei Gebäuden und Ruinen gilt der Boden (y = 0): Was darauf steht, ist gehalten; was darauf oder darunter liegt, wird nicht bewertet.
Alle drei Detailstufen werden geprüft; `motion`, `group` und `rider` nur auf Stufe 0.

```
[audit] L0 zfight    68  Dach:606 (housing/louvre) x Dach:606 (housing/louvre) at (2.4594, 2.8352, 0.0) R
```

Stufe 0, 68 Dreiecke, beide Formen aus Zeile 606 (Funktion `housing`, gezeichnet mit `louvre`), Mitte in Unity-Koordinaten, rechte
Seite. Zeichnet eine Hilfsdatei, steht sie mit dem Aufruf dabei: `g_hilfe_lager.py rail/hose < g16_silo.py:210`.

Befunde nur auf L1/L2 eines Werkzeugs kommen meist vom Dezimieren („LOD2 was decimated“): `shape()` selbst ausdünnen.

## Angaben im Modul

```python
AUDIT_ALLOW = (          # (Klasse, Teil, anderes Teil, Ort oder None, Radius, "Grund")
    ("float", "Gehaeuse", "Gehaeuse", (0, 0.05, 0.1), 0.03, "schwebende Rückenschale, Absicht"),
    ("motion", "Kolben*", "Zylinder*", None, 0, "Kolben läuft im Zylinder"),
)
AUDIT_GROUPS = (
    ("Schere_L", "Scherenfinger_L"),                                  # gemeinsam durch ihre Bereiche, 8 Schritte
    {"name": "Greifen", "parts": ("Schere_L",), "poses": ("greifen",  # Name aus POSES oder Angaben wie dort
                                                          dict(turns={"Schere_L": 20}, slides={}, scales={}))},
)
BUDGET = (80000, 28000, 6400)   # Fahrzeuge, Gebäude: Dreiecke L0, L1, L2; dazu L1 <= 35 %, L2 <= 8 % von L0
RIDER_CLEAR = True              # Fahrzeuge: Figur auf "Sitzpunkt"; als dict mit pose, figure, lean, hands, feet, poses, ignore (rider.py)
AUDIT_MOVES = (("Kolben0", "slide", (0, 1, 0), -0.32, 0.0),)   # Gebäude: Teile, die Spielcode bewegt (PumpRig, LogisticsRig)
```

- `AUDIT_ALLOW`: Namen mit `*` und `?`; ein Ort gilt auch gespiegelt (x → −x). Ohne Grund (mindestens 12 Zeichen) oder für das ganze
  Modell (`"*"`, `"*"`, `None`) ist ein Eintrag selbst ein Befund. Bei `motion` steht zuerst das bewegte Teil, bei `hygiene` als
  zweiter Name der Text des Befunds, bei `rider` die Gliedmaße. Nur für Absicht, nie zum Abschalten.
- Weitere Posen: Gebäude `dict(signals={"working": 1}, seconds=0.4)`, Werkzeuge `{"frame": 50}` (Bild des Takes), überall auch eine
  Funktion bzw. `turns`/`slides`/`scales`. Bei Gebäuden laufen Teile desselben Signals schon in der Einzelprüfung gemeinsam.
- Strahlgeräte (`DEVICE = True`): `BUDGET` bleibt (mindestens, höchstens) für L0 mit den Anteilen 60 %/20 % aus `s_hilfe`.
- Städte: `AUDIT_ALLOW` im Stadtmodul, Teilnamen beginnen mit dem Modellnamen (`Harbor_Gate`, `Harbor_Gate_Reveal`).
- FBX: `--allow FILE.json` mit `{"<Name>": [["open", "Teil", "*", null, 0, "Grund"]], "*": [...]}`.

## Was blockiert

- Export der drei Kits: Vertragsverstoß oder offener Befund. `--no-export` baut, rendert und berichtet immer.
- `--force` exportiert trotzdem, das Manifest hält es fest (`contract`, `audit`) und `--install` lehnt ab. Achtung: `build_tool.py`
  schreibt ohne `--out` direkt ins Projekt, dort mit `--force` also auch einen ungeprüften Stand.
- `--install` verlangt Vertrag „ok“, Prüfung „ok“ und die Prüfsumme des geprüften FBX; `.meta` bleibt liegen. Manifeste der Gebäude:
  g07–g11 nach `pumpen/manifest`, g12–g15 nach `logistics/manifest`, sonst `gebaeude/manifest`; eine Kopie am falschen Ort wird entfernt.
