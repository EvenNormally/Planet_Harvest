"""Builds one or more hand tools (Blender 5.1, headless).

    blender --background --factory-startup --python build_tool.py -- t05_doppelrotor [--no-export] [--render DIR]

Exports the FBX straight into the Unity project (the .meta stays, GUIDs and references are kept), saves the editable
.blend next to this script (blend/) and writes manifest/<Name>.json (clip ranges, review views and the in-game
motion rig for Editor/ToolModelImport and Player/ToolRig). A tool module provides:

    NAME, CATEGORY        FBX name and folder below Assets/_Game/Art/Models ("" = directly in Models)
    build() -> Tool       geometry, parts and the preview take with its sections
    GAME_MODEL            PlanetHarvest.Art.GameModel value (default NAME)
    VIEWS (optional)      ((tag, yaw, pitch), ...) camera angles matching its three reference images
    PROFILE, HAND, RIG    envelope timing, pose in the hand and part motions for the game (Player/ToolRig.cs);
                          gen_tool_rigs.py turns the manifests into Assets/_Game/Player/ToolRigs.cs
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
PROJECT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
MODELS = os.path.join(PROJECT, "Assets", "_Game", "Art", "Models")

import werkzeug_kit as K  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
export = "--no-export" not in argv
render_dir = argv[argv.index("--render") + 1] if "--render" in argv else None
modules = [a for a in argv if not a.startswith("--") and a != render_dir]

for name in modules:
    mod = importlib.import_module(name)
    tool = mod.build()
    lo, hi = tool.bounds()
    views = getattr(mod, "VIEWS", None)
    print(f"[werkzeuge] {tool.name}: size {[round(hi[i] - lo[i], 3) for i in range(3)]} "
          f"lo {[round(v, 3) for v in lo]} hi {[round(v, 3) for v in hi]} triangles {tool.triangles()}")
    if export:
        fbx = os.path.join(MODELS, mod.CATEGORY, mod.NAME + ".fbx")
        blend = os.path.join(HERE, "blend", mod.NAME + ".blend")
        vs = views or K.VIEWS
        extra = {"game_model": getattr(mod, "GAME_MODEL", mod.NAME),
                 "view_tags": [v[0] for v in vs], "view_yaw": [v[1] for v in vs], "view_pitch": [v[2] for v in vs],
                 "profile": getattr(mod, "PROFILE", {}), "hand": getattr(mod, "HAND", {}),
                 "rig": getattr(mod, "RIG", [])}
        tool.export(fbx, blend, os.path.join(HERE, "manifest", mod.NAME + ".json"), extra)
        print(f"[werkzeuge] exported {fbx}")
    if render_dir:
        for path in K.render_views(tool, render_dir, views=views):
            print(f"[werkzeuge] render {path}")
