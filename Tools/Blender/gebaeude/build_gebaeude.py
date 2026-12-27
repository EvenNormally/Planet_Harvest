"""Builds one or more detailed grid buildings and beam devices (Blender 5.x, headless):

    blender --background --factory-startup --python Tools/Blender/gebaeude/build_gebaeude.py -- g01_werkstatt --out DIR
            [--no-export] [--force] [--audit DIR] [--audit-shots] [--no-bake]
            [--render DIR] [--size 1280x720] [--views a,b] [--lods] [--parts]
    python3 Tools/Blender/gebaeude/build_gebaeude.py -- g01_werkstatt --out DIR --install

--out DIR     writes DIR/<Name>.fbx, DIR/blend/<Name>.blend and DIR/manifest/<Name>.json; needed unless --no-export
--install     builds nothing: copies the checked state of the named modules from --out DIR into the project: the FBX to the
              place its manifest names (its .meta stays, GUIDs are kept), the .blend to blend/ next to this file, the manifest
              to the folder Unity reads (ENTSCHEIDUNGEN.md #251: g07..g11 Tools/Blender/pumpen/manifest, g12..g15
              Tools/Blender/logistics/manifest, all others manifest/ next to this file); a copy of the same name in one of the
              other two folders is removed. Works without Blender. Refuses a build that did not pass contract and audit or whose
              FBX changed since. Close Unity or expect an import.
--audit DIR   geometry audit (gebaeude_audit.py): DIR/<Name>_audit.txt and .json and a table on the console; --audit-shots adds
              close-ups of the largest findings. Every export is audited (without --audit the report goes to OUT/audit): open
              findings block it, the exit code is 1.
--no-bake     skips the occlusion bake (faster; only together with --no-export)
--force       exports in spite of contract violations or audit findings (never installable)

A module provides:
    NAME, DESCRIPTION, SIZE         FBX name, text, largest extent in metres
    FOOTPRINT, HEIGHT               (x, z) in metres and the top the rules assume (Buildings/BuildingModels.BodyHeight)
    LEVELS, PARTS                   number of level marks Stufe1..n, parts the game looks up
    CLEAR                           (title, lo, hi, parts to ignore): volumes no visible geometry may enter in the rest pose
    UNCOVERED_OK                    parts that may stand at walking height without a collider (doors, gates)
    VIEWS                           review pictures: (name, eye, target, vertical fov[, figure])
    build(r)                        declares parts, moving parts, anchors and colliders (runs once per level of detail)
    WORK, WORK_VIEWS (optional)     signal values of a working picture (gebaeude_kit: MOTION TABLE) and its views ("arbeit")
    BUDGET (optional)               (lod0, lod1, lod2) most triangles; level 1 <= 35 %, level 2 <= 8 % of level 0. Beam
                                    devices (DEVICE = True) keep (least, most) of level 0 and the shares of s_hilfe
    FURNITURE = True (optional)     furniture (g20..): no status lamp, console, port, level marks or least height; every point stays
                                    5 cm inside FOOTPRINT (gebaeude_kit.furniture_rules)
    BAKE_APART (optional)           parts that leave their rest place in the game (puck, ball): baked alone, no shade of theirs
                                    stays on the rest of the model
    SHADE (optional)                function(parts, reach) run after the occlusion bake of every level (g20_formen.lift_buried)
    AUDIT_ALLOW, AUDIT_MOVES, AUDIT_GROUPS (optional)   see gebaeude_audit.py
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "common")))

import kit_install  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
KITS = os.path.dirname(HERE)
OWN, PUMPS, LOGISTICS = os.path.join(HERE, "manifest"), os.path.join(KITS, "pumpen", "manifest"), os.path.join(KITS, "logistics", "manifest")


def option(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


def manifest_folder(module):
    """Where Editor/RobotModelImport, PumpRigTests and LogisticsRigTests read the manifest of a module."""
    number = int(module[1:3]) if module[0] == "g" and module[1:3].isdigit() else 0
    return PUMPS if 7 <= number <= 11 else LOGISTICS if 12 <= number <= 15 else OWN


out_dir, render_dir, wanted, audit_dir = option("--out"), option("--render"), option("--views"), option("--audit")
size = tuple(int(v) for v in option("--size", "1280x720").split("x"))
taken = {out_dir, render_dir, wanted, audit_dir, option("--size")}
modules = [a for a in argv if not a.startswith("--") and a not in taken]
export = "--no-export" not in argv
if (export or "--install" in argv) and not out_dir:
    sys.exit("[gebaeude] --out DIR (or --no-export) is needed; --install then copies the checked build into the project")
out_dir = os.path.abspath(out_dir) if out_dir else None
if "--install" in argv:
    errors = [e for e in (kit_install.install("gebaeude", m, out_dir, manifest_folder(m), os.path.join(HERE, "blend"), (OWN, PUMPS, LOGISTICS))
                          for m in modules) if e]
    sys.exit("\n".join("[gebaeude] not installed: " + e for e in errors) if errors else 0)
if export and "--no-bake" in argv:
    sys.exit("[gebaeude] --no-bake only together with --no-export")

import gebaeude_kit as G  # noqa: E402

failed = False

for name in modules:
    mod = importlib.import_module(name)
    G.SRC.clear()
    b = G.Building(mod)
    b.bake = "--no-bake" not in argv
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
    report = None
    if audit_dir or export:
        import gebaeude_audit
        report = gebaeude_audit.run(b, mod, audit_dir or os.path.join(out_dir, "audit"), shots="--audit-shots" in argv)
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
    if export:
        if problems or report["defects"]:
            failed = True
            stop = "" if "--force" in argv else "not exported: "
            if problems:
                print(f"[gebaeude] {stop}{len(problems)} contract violations, fix them first")
            if report["defects"]:
                print(f"[gebaeude] {stop}{report['defects']} open audit findings, fix them or document an exception in AUDIT_ALLOW")
            if stop:
                continue
        fbx, manifest = b.write_to(name, out_dir)
        kit_install.stamp(manifest, fbx, problems, report)
        print("[gebaeude] exported", fbx, manifest)
if failed:
    sys.exit(1)
