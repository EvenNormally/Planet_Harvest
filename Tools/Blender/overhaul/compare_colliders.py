"""Collider invariance check of the visual overhaul: builds the coast (and optionally other) models with the scripts of
one directory WITHOUT exporting and writes a hash of every COL_* object (location + sorted vertex positions, 4 decimals)
and of the anchors per model.

    blender --background --factory-startup --python compare_colliders.py -- <scripts_dir> <out.json>
Run once with the backup directory and once with the current one, then compare the two JSON files.
"""
import hashlib
import importlib
import json
import os
import sys

args = sys.argv[sys.argv.index("--") + 1:]
SCRIPTS, OUT = args[0], args[1]
sys.path.insert(0, SCRIPTS)
import ph_lib  # noqa: E402

ph_lib.Model.export = lambda self: None
MODULES = [("models_coast_harbor", "CoastHarbor"), ("models_coast_locks", "CoastLocks"), ("models_coast_hightown", "CoastHighTown")]
result = {}
for module, category in MODULES:
    ph_lib.REGISTRY.clear()
    if module in sys.modules:
        importlib.reload(sys.modules[module])
    else:
        importlib.import_module(module)
    for name, cat, fn in list(ph_lib.REGISTRY):
        if cat != category:
            continue
        m = fn()
        cols = {}
        for g in m.groups:
            if not g.name.startswith("COL_") or g.obj is None:
                continue
            pts = sorted((round(v.co.x, 4), round(v.co.y, 4), round(v.co.z, 4)) for v in g.obj.data.vertices)
            loc = [round(c, 4) for c in g.obj.location]
            cols[g.name] = hashlib.md5(json.dumps([loc, pts]).encode()).hexdigest()
        anchors = getattr(m, "anchors", {})
        result[name] = {"colliders": cols, "anchors": hashlib.md5(json.dumps(anchors, sort_keys=True).encode()).hexdigest(),
                        "parts": sorted(gr.name for gr in m.groups if not gr.name.startswith("COL_"))}
with open(OUT, "w", encoding="utf-8") as f:
    json.dump(result, f, indent=1, sort_keys=True)
print("COLLIDER_HASHES", len(result))
