"""Builds one or more logistics buildings (Blender 5.1, headless):

    blender --background --factory-startup --python Tools/Blender/logistics/build_logistics.py -- l01_zusammenfuehrer [--no-export]
            [--render DIR] [--size 1024x768] [--lods]

A module provides:
    NAME, DESCRIPTION               FBX name below Assets/_Game/Art/Models/Buildings (the .meta stays, GUIDs are kept)
    SIZE                            largest extent in metres (detail limits, ambient occlusion reach)
    FOOTPRINT, HEIGHT               (x, z) in metres and the top the rules assume (Buildings/BuildingModels.BodyHeight)
    LEVELS                          number of level marks Stufe1..n
    PARTS                           moving parts the game looks up (logistics_kit: MOTION CONTRACT)
    ANCHORS (optional)              anchors besides Bedienpult and Port_Out
    RIG                             numbers LogisticsRig needs (gate, clamp, arm)
    build(r)                        declares all parts, anchors and colliders (runs once per level of detail)
    preview(r, t) (optional)        poses the model for a working picture
Renders the rest pose and the working pose; with --lods also the two lower levels.
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import logistics_kit as L  # noqa: E402
import pump_kit as P  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


render_dir = option("--render")
size = tuple(int(v) for v in option("--size", "1024x768").split("x"))
taken = {render_dir, option("--size")}
VIEWS = (("vorne", 205.0, 20.0), ("seite", 100.0, 8.0), ("hinten", 35.0, 34.0))

for name in [a for a in argv if not a.startswith("--") and a not in taken]:
    mod = importlib.import_module(name)
    pump = L.Station(mod)
    pump.build_levels(mod.build)
    lo, hi = pump.visible_bounds()
    print(f"[logistik] {pump.name}: size {[round(hi[i] - lo[i], 3) for i in range(3)]} lo {[round(v, 3) for v in lo]} "
          f"hi {[round(v, 3) for v in hi]} triangles {pump.level_triangles()} parts {len(pump.parts)}")
    problems = L.check(pump, mod)
    for p in problems:
        print("[logistik] CONTRACT", p)
    if not problems:
        print("[logistik] contract ok")
    if render_dir:
        views = getattr(mod, "VIEWS", VIEWS)
        for path in P.K.render_views(pump, os.path.join(render_dir, "ruhe"), size=size, views=views):
            print("[logistik] render", path)
        if hasattr(mod, "preview"):
            mod.preview(pump, 70.0)
            for path in P.K.render_views(pump, os.path.join(render_dir, "arbeit"), size=size, views=views[:2]):
                print("[logistik] render", path)
            pump.pose({})
            pump.slide({})
            for p in pump.parts:
                p.obj.scale = (1, 1, 1)
        if "--lods" in argv:
            for level in (1, 2):
                pump.show_level(level)
                for path in P.K.render_views(pump, os.path.join(render_dir, f"lod{level}"), size=size, views=views[:1]):
                    print("[logistik] render", path)
            pump.show_level(0)
    if "--no-export" not in argv:
        if problems:
            print("[logistik] not exported: fix the contract first")
        else:
            print("[logistik] exported", pump.write(name, mod.RIG))
