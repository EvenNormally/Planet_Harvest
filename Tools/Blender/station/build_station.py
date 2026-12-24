"""Builds the orbital station (Blender 5.x, headless):

    blender --background --factory-startup --python Tools/Blender/station/build_station.py -- --out DIR
            [--no-export] [--audit DIR] [--audit-shots] [--no-bake] [--render DIR] [--size 1280x720] [--views a,b] [--lods] [--parts] [--record]
    python3 Tools/Blender/station/build_station.py -- --out DIR --install

--out DIR     writes DIR/OrbitalStation.fbx (three levels of detail in one file), DIR/blend/OrbitalStation.blend and
              DIR/manifest/OrbitalStation.json; needed unless --no-export (default of --install: out/ next to this file)
--no-export   draft: pictures (--render DIR) and audit (--audit DIR) only
--install     builds nothing, needs no Blender: copies the checked state from --out DIR into the project (FBX to
              Assets/_Game/Art/Models/Station/, .blend to blend/, manifest to manifest/ next to this file). Refuses a build whose
              contract or audit was not clean or whose FBX changed since. An existing .meta stays
--audit DIR   geometry audit (../common/mesh_audit.py). Every export is audited; open findings or a broken contract block it (exit code 1)
--no-bake     without the baked occlusion, only together with --no-export
--record      writes st_contract.json from this build: only for an intended change of names, places or axes
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "common")))

import kit_install  # noqa: E402

MODULE = "sta_orbital"
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


out_dir, render_dir, wanted, audit_dir = option("--out"), option("--render"), option("--views"), option("--audit")
size = tuple(int(v) for v in option("--size", "1280x720").split("x"))
export = "--no-export" not in argv
if "--install" in argv:
    trouble = kit_install.install("station", MODULE, os.path.abspath(out_dir or os.path.join(HERE, "out")), os.path.join(HERE, "manifest"), os.path.join(HERE, "blend"))
    sys.exit("[station] not installed: " + trouble if trouble else 0)
if export and not out_dir:
    sys.exit("[station] --out DIR (or --no-export) is needed")
if export and "--no-bake" in argv:
    sys.exit("[station] --no-bake only together with --no-export")
out_dir = os.path.abspath(out_dir) if out_dir else None

import station_kit as S  # noqa: E402
import sta_orbital as mod  # noqa: E402

S.G.SRC.clear()
b = S.Station(mod)
b.bake = "--no-bake" not in argv
b.build_levels(mod.build)
lo, hi = b.visible_bounds()
print(f"[station] {b.name}: lo {[round(v, 3) for v in lo]} hi {[round(v, 3) for v in hi]} triangles {b.level_triangles()} "
      f"parts {sum(not b._proxy(p.name) for p in b.parts)} moving {len(b.motion)} anchors {len(b.anchors)} colliders {len(b.boxes)}")
if "--parts" in argv:
    for level, parts in enumerate(b.levels):
        for p in parts:
            if S.gebaeude_audit._alive(p.obj) and not b._proxy(p.name):
                print(f"[station]   L{level} {p.name}: {sum(len(f.vertices) - 2 for f in p.obj.data.polygons)} triangles")
    for n, line, what in S.weights(b):
        print(f"[station]   {n:6d} {line} {what}")
if "--record" in argv:
    S.record(b)
    print("[station] recorded", S.CONTRACT)
problems = S.check(b, mod)
for p in problems:
    print("[station] CONTRACT", p)
print("[station] contract", f"{len(problems)} problems" if problems else "ok")
report = None
if audit_dir or export:
    report = S.audit(b, mod, audit_dir or os.path.join(out_dir, "audit"), "--audit-shots" in argv)
if render_dir:
    views = [v for v in mod.VIEWS if not wanted or v[0] in wanted.split(",")]
    for path in S.shots(b, render_dir, views, size):
        print("[station] render", path)
    for level in (1, 2) if "--lods" in argv else ():
        b.show_level(level)
        for path in S.shots(b, render_dir, mod.VIEWS[:1], size, f"lod{level}_"):
            print("[station] render", path)
    b.show_level(0)
if export:
    if problems or report["defects"]:
        print(f"[station] not exported: {len(problems)} contract violations, {report['defects']} audit findings")
        sys.exit(1)
    fbx, manifest = b.write_to(MODULE, out_dir)
    kit_install.stamp(manifest, fbx, problems, report)
    print("[station] exported", fbx, manifest)
