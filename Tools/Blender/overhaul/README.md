# Blender-Skripte der Grafik-Überarbeitung (Dezember 2026)

Arbeitskopien der Skripte aus `E:\Planet_Miner\BlenderExports\Scripts` (dort liegt die maßgebliche Fassung neben
`ph_lib.py` und den übrigen `models_*.py`). Hier versioniert, damit die Überarbeitung nachvollziehbar bleibt.

| Datei | Zweck |
| --- | --- |
| `ph_kit2.py` | Modellier-Kit: behauene Einzelsteine (konvexe Hülle), Quadermauerwerk, Keilstein-Ringe; vor jedem Export gebackene Vertex-AO (Alpha von `Col`) und UV-Satz `Surface` (Materialklasse + 1, Kantenmaske) für `Field Finish`. |
| `coast_common.py` | Küsten-Kit: `block_wall`, `stairs`, `gate_frame` aus behauenen Steinen; Kollider-Funktionen unverändert. |
| `models_coast_harbor.py` | Hafen: Pflaster aus Einzelplatten, Türme mit Mauerwerk auf allen Seiten, Keilstein-Laibungen. |
| `models_overhaul.py` | Neu modelliert: Schaufelradbagger, Blattpflanze (`Fern`), Pilze, Felsen. |
| `build_all_kit2.py` | Baut alle Bestandsmodelle mit `ph_kit2` (AO, Klassen) neu. |
| `compare_colliders.py` | Hash-Vergleich aller `COL_*`-Körper, Anker und Teilnamen zwischen zwei Skriptständen. |

Bauen (headless):

```powershell
& "C:\Program Files\Blender Foundation\Blender 5.1\blender.exe" --background --factory-startup --python build_coast.py -- CoastHarbor models_coast_harbor
& "C:\Program Files\Blender Foundation\Blender 5.1\blender.exe" --background --factory-startup --python build_coast.py -- Machines models_overhaul
```

Danach in Unity: **Planet Harvest → Modelle → Küstenstädte importieren** bzw. die FBX nach `Assets/_Game/Art/Models/<Kategorie>/`
kopieren (die `.meta` bleibt) und **Planet Harvest → Modelle → Import-Einstellungen und Prefabs aktualisieren**.
