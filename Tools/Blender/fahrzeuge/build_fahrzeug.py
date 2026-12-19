"""Builds one or more vehicles (Blender 5.x, headless):

    blender --background --factory-startup --python Tools/Blender/fahrzeuge/build_fahrzeug.py -- f01_hoverbike --out DIR
            [--render DIR] [--only tag,tag] [--no-export] [--install]

--out DIR     writes DIR/<Name>.fbx, DIR/blend/<Name>.blend and DIR/manifest/<Name>.json
--install     copies the FBX over Assets/_Game/Art/Models/<CATEGORY>/<Name>.fbx (its .meta stays) and the manifest to
              Tools/Blender/fahrzeuge/manifest. Close Unity or expect an import.
--render DIR  pictures of the module's SHOTS; --only limits them to some tags

A vehicle module provides:
    NAME, CATEGORY, DESCRIPTION, SIZE   FBX name, folder below Art/Models, text, largest extent in metres
    OLD_SIZE                            (x, y, z) of the model it replaces, None for a new one
    PARTS, ANCHORS                      names the game or the code contract needs
    build(r)                            declares parts, motions and anchors (runs once per level of detail)
    POSES                               {tag: dict(turns={}, slides={}, scales={})} (degrees about the motion axis)
    SHOTS                               ((tag, dict(pose, stage, level, dummy, camera arguments of fahrzeug_kit.shoot)), ...)
    CLEAR                               ((pose tag, part, (other parts)), ...) pairs that must not touch in that pose
    RIG (optional)                      numbers for the game, copied into the manifest
"""
import importlib
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import fahrzeug_kit as V  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


def posed(vehicle, pose):
    """{part: value} becomes a turn about the axis the module recorded for the part."""
    turns = {}
    for name, value in pose.get("turns", {}).items():
        turns[name] = value if isinstance(value, tuple) else (vehicle.motions[name]["axis"], value)
    vehicle.pose(turns, pose.get("slides"), pose.get("scales"))


out, render_dir, only = option("--out"), option("--render"), option("--only")
export = "--no-export" not in argv
if export and not out:
    sys.exit("[fahrzeuge] --out DIR (or --no-export) is needed")
taken = {out, render_dir, only}

for name in [a for a in argv if not a.startswith("--") and a not in taken]:
    mod = importlib.import_module(name)
    v = V.Vehicle(mod)
    v.build_levels(mod.build)
    size = v.size_of()
    print(f"[fahrzeuge] {v.name}: size {[round(c, 3) for c in size]} lo {[round(c, 3) for c in v.extent[0]]} hi {[round(c, 3) for c in v.extent[1]]} "
          f"triangles {v.level_triangles()} parts {len(v.parts)} moving {len(v.motions)}")
    problems = V.check(v, mod)
    for pose, part, others in getattr(mod, "CLEAR", ()):
        v.pose()
        rest = v.hits(part, others)                     # bearings overlap by design: only more contact than at rest counts
        posed(v, mod.POSES[pose])
        for other, count in v.hits(part, others).items():
            if count > rest[other] * 1.5 + 2:
                problems.append(f"pose {pose}: {part} runs into {other} ({count} face pairs, {rest[other]} at rest)")
    v.pose()
    for p in problems:
        print("[fahrzeuge] CONTRACT", p)
    if not problems:
        print("[fahrzeuge] contract ok")
    if render_dir:
        for tag, shot in mod.SHOTS:
            if only and tag not in only.split(","):
                continue
            shot = dict(shot)
            posed(v, mod.POSES.get(shot.pop("pose", None), {}))
            v.show_stage(shot.pop("stage", 3), shot.pop("level", 0))
            rider = V.dummy(v, mod.RIDER) if shot.pop("dummy", False) else []
            print("[fahrzeuge] render", V.shoot(v, os.path.join(render_dir, f"{v.name}_{tag}.png"), **shot))
            for o in rider:
                V.bpy.data.objects.remove(o)
        v.pose()
        v.show_level(0)
    if export:
        if problems and "--force" not in argv:
            print("[fahrzeuge] not exported: fix the contract first")
            continue
        fbx = v.write(name, out, {"rig": getattr(mod, "RIG", {})})
        print("[fahrzeuge] exported", fbx)
        if "--install" in argv:
            target = os.path.join(V.R.PROJECT, "Assets", "_Game", "Art", "Models", mod.CATEGORY, v.name + ".fbx")
            shutil.copyfile(fbx, target)
            os.makedirs(os.path.join(HERE, "manifest"), exist_ok=True)
            shutil.copyfile(os.path.join(out, "manifest", v.name + ".json"), os.path.join(HERE, "manifest", v.name + ".json"))
            print("[fahrzeuge] installed", target)
