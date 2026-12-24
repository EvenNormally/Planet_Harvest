"""Builds one or more vehicles (Blender 5.x, headless):

    blender --background --factory-startup --python Tools/Blender/fahrzeuge/build_fahrzeug.py -- f01_hoverbike --out DIR
            [--render DIR] [--only tag,tag] [--no-export] [--install] [--audit DIR] [--audit-shots] [--no-bake] [--no-cull]

--out DIR     writes DIR/<Name>.fbx, DIR/blend/<Name>.blend and DIR/manifest/<Name>.json
--install     after a clean export: copies the FBX over Assets/_Game/Art/Models/<CATEGORY>/<Name>.fbx (its .meta stays) and
              the manifest and the .blend to Tools/Blender/fahrzeuge. Close Unity or expect an import.
--force       exports in spite of contract violations or audit findings (never installable)
--render DIR  pictures of the module's SHOTS; --only limits them to some tags
--audit DIR   geometry audit (fahrzeug_audit.py): DIR/<Name>_audit.json and a table on the console. --audit-shots adds
              close-ups of the largest findings with the faces in question in red. Every export is audited (without --audit
              the report goes to OUT/audit): open findings block it, the exit code is 1.
--no-bake     skips the occlusion bake (much faster; only together with --no-export)
--no-cull     keeps the faces buried inside other bodies (to compare triangle counts)

A vehicle module provides (AUDIT_ALLOW, AUDIT_GROUPS and RIDER_CLEAR are optional, see fahrzeug_audit.py):
    NAME, CATEGORY, DESCRIPTION, SIZE   FBX name, folder below Art/Models, text, largest extent in metres
    OLD_SIZE                            (x, y, z) of the model it replaces, None for a new one
    PARTS, ANCHORS                      names the game or the code contract needs
    build(r)                            declares parts, motions and anchors (runs once per level of detail)
    POSES                               {tag: dict(turns={}, slides={}, scales={})} (degrees about the motion axis)
    SHOTS                               ((tag, dict(pose, stage, level, dummy, camera arguments of fahrzeug_kit.shoot)), ...)
    CLEAR                               ((pose tag, part, (other parts)), ...) pairs that must not touch in that pose
    RIG (optional)                      numbers for the game, copied into the manifest
    BUDGET (optional)                   (lod0, lod1, lod2) most triangles; level 1 <= 35 %, level 2 <= 8 % of level 0
    SUSPENSION (optional)               numbers of the sprung body for the game, copied into the manifest (see KIT_READY.md)
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import fahrzeug_kit as V  # noqa: E402
import kit_install  # noqa: E402

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


def posed(vehicle, pose):
    """{part: value} becomes a turn about the axis the module recorded for the part."""
    turns = {}
    for name, value in pose.get("turns", {}).items():
        turns[name] = value if isinstance(value, tuple) else (vehicle.motions[name]["axis"], value)
    vehicle.pose(turns, pose.get("slides"), pose.get("scales"))


out, render_dir, only, audit_dir = option("--out"), option("--render"), option("--only"), option("--audit")
export = "--no-export" not in argv
if export and not out:
    sys.exit("[fahrzeuge] --out DIR (or --no-export) is needed")
if export and "--no-bake" in argv:
    sys.exit("[fahrzeuge] --no-bake only together with --no-export")
V.CULL = "--no-cull" not in argv
taken = {out, render_dir, only, audit_dir}
failed = False

for name in [a for a in argv if not a.startswith("--") and a not in taken]:
    mod = importlib.import_module(name)
    V.SRC.clear()
    v = V.Vehicle(mod)
    v.bake = "--no-bake" not in argv
    v.build_levels(mod.build)
    size = v.size_of()
    print(f"[fahrzeuge] {v.name}: size {[round(c, 3) for c in size]} lo {[round(c, 3) for c in v.extent[0]]} hi {[round(c, 3) for c in v.extent[1]]} "
          f"triangles {v.level_triangles()} parts {len(v.parts)} moving {len(v.motions)} "
          f"buried faces dropped {[sum(p.culled for p in level) for level in v.levels]}")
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
    report = None
    if audit_dir or export:
        import fahrzeug_audit
        report = fahrzeug_audit.run(v, mod, audit_dir or os.path.join(out, "audit"), shots="--audit-shots" in argv)
        v.pose()
        v.show_level(0)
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
        if problems or report["defects"]:
            failed = True
            if problems:
                print("[fahrzeuge] not exported: fix the contract first" if "--force" not in argv else "[fahrzeuge] contract violated")
            if report["defects"]:
                print(f"[fahrzeuge] {'not exported: ' if '--force' not in argv else ''}{report['defects']} open audit findings, fix them or document an exception in AUDIT_ALLOW")
            if "--force" not in argv:
                continue
        fbx = v.write(name, out, {"rig": getattr(mod, "RIG", {}), "suspension": getattr(mod, "SUSPENSION", {})})
        kit_install.stamp(os.path.join(out, "manifest", v.name + ".json"), fbx, problems, report)
        print("[fahrzeuge] exported", fbx)
        if "--install" in argv:
            error = kit_install.install("fahrzeuge", name, out, os.path.join(HERE, "manifest"), os.path.join(HERE, "blend"))
            if error:
                failed = True
                print("[fahrzeuge] not installed:", error)
if failed:
    sys.exit(1)
