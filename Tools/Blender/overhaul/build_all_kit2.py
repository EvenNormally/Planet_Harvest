"""Builds all Planet Harvest models. Run through the Blender MCP add-on (mcp_send.py --file build_all.py)
or headless:  blender --background --factory-startup --python build_all.py -- [ModelName ...]"""
import importlib
import json
import os
import sys
import time
import traceback

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

import ph_lib  # noqa: E402

importlib.reload(ph_lib)
import ph_kit2  # noqa: E402  (overhaul: AO, material classes, edge mask before every export)
importlib.reload(ph_kit2)
ph_lib.REGISTRY.clear()
MODULES = ["models_logistics", "models_machines", "models_items", "models_props", "models_characters", "models_future", "models_nature", "models_station", "models_alien"]
for name in MODULES:
    if os.path.exists(os.path.join(HERE, name + ".py")):
        if name in sys.modules:
            importlib.reload(sys.modules[name])
        else:
            importlib.import_module(name)

_seen = {}
for entry in ph_lib.REGISTRY:
    _seen[entry[0]] = entry
ph_lib.REGISTRY[:] = list(_seen.values())
ONLY = set(sys.argv[sys.argv.index("--") + 1:]) if "--" in sys.argv else set()
report = {"ok": [], "failed": {}}
manifest_path = os.path.join(ph_lib.ROOT, "manifest.json")
manifest = json.load(open(manifest_path, encoding="utf-8")) if os.path.exists(manifest_path) else {}
t0 = time.time()
for fname, category, fn in ph_lib.REGISTRY:
    if ONLY and fname not in ONLY and category not in ONLY:
        continue
    try:
        m = fn()
        m.export()
        lo, hi = m.bounds()
        manifest[m.name] = {
            "category": category, "description": m.description,
            "fbx": "FBX/%s/%s.fbx" % (category, m.name), "blend": "Blend/%s/%s.blend" % (category, m.name),
            "preview": "Previews/%s.png" % m.name,
            "parts": [g.name for g in m.groups],
            "follows": {g.name: g.parent.name for g in m.groups if isinstance(g.parent, ph_lib.Group)},
            "clips": [a[0] for a in m.actions] if m.actions else ([m.clip[0]] if m.clip else []),
            "clip_frames": {a[0]: a[2] - a[1] for a in m.actions} if m.actions else ({m.clip[0]: m.clip[1]} if m.clip else {}),
            "bounds_unity_min": [round(-hi.x, 3), round(lo.z, 3), round(-hi.y, 3)],
            "bounds_unity_max": [round(-lo.x, 3), round(hi.z, 3), round(-lo.y, 3)],
        }
        report["ok"].append(m.name)
    except Exception:
        report["failed"][fname] = traceback.format_exc()[-1500:]
with open(manifest_path, "w", encoding="utf-8") as f:
    json.dump(manifest, f, indent=1, ensure_ascii=False)
report["seconds"] = round(time.time() - t0, 1)
result = report
print(json.dumps(report, indent=1)[:6000])
