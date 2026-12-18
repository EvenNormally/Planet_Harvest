"""Builds one or more detailed grid buildings (Blender 5.x, headless):

    blender --background --factory-startup --python Tools/Blender/gebaeude/build_gebaeude.py -- g01_werkstatt [--out FOLDER]
            [--no-export] [--force] [--render FOLDER] [--size 1280x720] [--views a,b] [--lods]

Without --out the FBX goes to Assets/_Game/Art/Models/Buildings (the .meta stays, GUIDs are kept) and the manifest to
manifest/ next to this file; with --out everything (FBX, blend/, manifest/) lands in that folder.

A module provides:
    NAME, DESCRIPTION, SIZE         FBX name, text, largest extent in metres
    FOOTPRINT, HEIGHT               (x, z) in metres and the top the rules assume (Buildings/BuildingModels.BodyHeight)
    LEVELS, PARTS                   number of level marks Stufe1..n, parts the game looks up
    CLEAR                           (title, lo, hi, parts to ignore): volumes no visible geometry may enter in the rest pose
    UNCOVERED_OK                    parts that may stand at walking height without a collider (doors, gates)
    VIEWS                           review pictures: (name, eye, target, vertical fov[, figure])
    build(r)                        declares parts, moving parts, anchors and colliders (runs once per level of detail)
    WORK, WORK_VIEWS (optional)     signal values of a working picture (gebaeude_kit: MOTION TABLE) and its views ("arbeit")
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import gebaeude_kit as G  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


out_dir, render_dir, wanted = option("--out"), option("--render"), option("--views")
size = tuple(int(v) for v in option("--size", "1280x720").split("x"))
taken = {out_dir, render_dir, wanted, option("--size")}
failed = False

for name in [a for a in argv if not a.startswith("--") and a not in taken]:
    mod = importlib.import_module(name)
    b = G.Building(mod)
    b.build_levels(mod.build)
    lo, hi = b.visible_bounds()
    print(f"[gebaeude] {b.name}: lo {[round(v, 3) for v in lo]} hi {[round(v, 3) for v in hi]} triangles {b.level_triangles()} "
          f"parts {sum(not b._proxy(p.name) for p in b.parts)} moving {len(b.motion)} colliders {len(b.boxes)}")
    for p in b.parts:
        if "--parts" in argv and not b._proxy(p.name):
            pts = b._world(p)[0]
            print(f"[gebaeude]   {p.name}: {sum(len(f.vertices) - 2 for f in p.obj.data.polygons)} triangles, "
                  f"x {min(q.x for q in pts):.3f}..{max(q.x for q in pts):.3f} y {min(q.y for q in pts):.3f}..{max(q.y for q in pts):.3f} "
                  f"z {min(q.z for q in pts):.3f}..{max(q.z for q in pts):.3f}")
    problems = G.check(b, mod)
    for p in problems:
        print("[gebaeude] CONTRACT", p)
    print("[gebaeude] contract", f"{len(problems)} problems" if problems else "ok")
    if render_dir:
        def pick(views):
            return [v for v in views if not wanted or v[0] in wanted.split(",")]
        for path in G.shots(b, render_dir, pick(mod.VIEWS), size):
            print("[gebaeude] render", path)
        if hasattr(mod, "WORK") and pick(mod.WORK_VIEWS):
            b.signals(mod.WORK, getattr(mod, "WORK_SECONDS", 1.0))
            for path in G.shots(b, render_dir, pick(mod.WORK_VIEWS), size, "arbeit_"):
                print("[gebaeude] render", path)
            b.signals({})
        if "--lods" in argv:
            for level in (1, 2):
                b.show_level(level)
                for path in G.shots(b, render_dir, mod.VIEWS[:1], size, f"lod{level}_"):
                    print("[gebaeude] render", path)
            b.show_level(0)
    if "--no-export" not in argv:
        if problems and "--force" not in argv:
            failed = True
            print("[gebaeude] not exported: fix the contract first")
        else:
            print("[gebaeude] exported", *b.write_to(name, out_dir))
if failed:
    sys.exit(1)
