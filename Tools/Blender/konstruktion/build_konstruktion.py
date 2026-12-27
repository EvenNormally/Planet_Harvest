"""Builds the parts of the construction kit (Blender 5.x, headless):

    blender --background --factory-startup --python Tools/Blender/konstruktion/build_konstruktion.py -- all --out DIR
            [--no-export] [--audit DIR] [--audit-shots] [--no-bake] [--render DIR] [--size 1280x720] [--views a,b] [--lods]
    blender ... build_konstruktion.py -- --joints DIR [--case TEXT]         only the joint check of all parts
    blender ... build_konstruktion.py -- --house DIR --out DIR              pictures of a small house made of the parts in OUT
    python3 Tools/Blender/konstruktion/build_konstruktion.py -- all --out DIR --install

The runner, the mesh audit and the installer are those of the building kit (../gebaeude, ../common); what is different for construction
parts stands in k_kit.py (contract, tilted colliders, shade), k_fugen.py (joint check) and k_einsatz.py (way of the inserts).

An export needs three clean results: contract, mesh audit of the part, joint check of ALL parts (a change of one part can open the joint
of another; inserts are moved through their frame instead). Otherwise nothing is written and the exit code is 1; there is no --force. The manifest notes "contract", "audit", "joints", the
checksum of the FBX and the state of all parts the joints were checked with.
--install copies FBX, .blend and manifest and works without Blender. It refuses a part whose joints were checked with other neighbours than
the ones that lie in --out or, if missing there, in the project.
"""
import importlib
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
KITS = os.path.dirname(HERE)
for folder in (os.path.join(KITS, "common"), HERE):
    sys.path.insert(0, folder)

import kit_install  # noqa: E402

MODULES = sorted(f[:-3] for f in os.listdir(HERE) if f[0] == "k" and f[1:3].isdigit() and f.endswith(".py"))
MANIFESTS, BLENDS = os.path.join(HERE, "manifest"), os.path.join(HERE, "blend")
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def option(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


valued = ("--out", "--render", "--views", "--audit", "--size", "--joints", "--case", "--house")
taken = {argv.index(n) + 1 for n in valued if n in argv}
names = [a for i, a in enumerate(argv) if not a.startswith("--") and i not in taken]
modules = MODULES if "all" in names else names
unknown = [m for m in modules if m not in MODULES]
if unknown:
    sys.exit(f"[konstruktion] unknown {unknown}, one of {MODULES} or all")
out_dir, render_dir, wanted, audit_dir = option("--out"), option("--render"), option("--views"), option("--audit")
joints_dir, house_dir = option("--joints"), option("--house")
size = tuple(int(v) for v in option("--size", "1280x720").split("x"))
export = bool(modules) and "--no-export" not in argv
if (export or "--install" in argv or house_dir) and not out_dir:
    sys.exit("[konstruktion] --out DIR (or --no-export) is needed")
out_dir = os.path.abspath(out_dir) if out_dir else None


def entries(folder):
    found = {}
    for file in sorted(os.listdir(folder)) if os.path.isdir(folder) else ():
        if file.endswith(".json"):
            with open(os.path.join(folder, file), encoding="utf-8") as fh:
                e = json.load(fh)
            found[e["name"]] = e
    return found


def install():
    fresh = entries(os.path.join(out_dir, "manifest"))
    state = {**entries(MANIFESTS), **fresh}
    errors = []
    for m in modules:
        e = next((e for e in fresh.values() if e.get("module") == m), None)
        if e is None:
            errors.append(f"{m}: no manifest in {out_dir}, build it with --out first")
        elif e.get("joints") != "ok":
            errors.append(f"{e['name']}: joints {e.get('joints', 'not checked')}")
        else:
            for name, mark in e["joints_with"].items():
                have = state.get(name, {}).get("joints_with", {}).get(name)
                if have != mark:
                    errors.append(f"{e['name']}: its joints were checked with another state of {name}, build all parts together")
    if not errors:
        errors = [x for x in (kit_install.install("konstruktion", m, out_dir, MANIFESTS, BLENDS) for m in modules) if x]
    return errors


if "--install" in argv:
    trouble = install()
    sys.exit("\n".join("[konstruktion] not installed: " + e for e in trouble) if trouble else 0)
if export and "--no-bake" in argv:
    sys.exit("[konstruktion] --no-bake only together with --no-export")

import k_kit  # noqa: E402
import k_fugen  # noqa: E402
import k_einsatz  # noqa: E402

G = k_kit.G


def built(name, bake):
    mod = importlib.import_module(name)
    G.SRC.clear()
    b = k_kit.Construction(mod)
    b.bake = bake
    b.build_levels(mod.build)
    return mod, b


joints = None
if joints_dir or export:
    shapes, inserts = {}, {}
    for name in MODULES:
        mod, b = built(name, False)
        shapes[b.name] = k_fugen.Shape(b, name, G.SRC)
        if getattr(mod, "INSERT", None):
            inserts[b.name] = mod.INSERT
    joints = k_fugen.run(shapes, joints_dir or os.path.join(out_dir, "audit"), option("--case"))
    joints["defects"] += sum(len(k_einsatz.run(name, insert, shapes)) for name, insert in inserts.items())
failed = bool(joints and joints["defects"])

for name in modules:
    mod, b = built(name, "--no-bake" not in argv)
    lo, hi = b.visible_bounds()
    print(f"[konstruktion] {b.name}: lo {[round(v, 4) for v in lo]} hi {[round(v, 4) for v in hi]} triangles {b.level_triangles()} colliders {list(b.boxes)}")
    problems = k_kit.check(b, mod)
    for p in problems:
        print("[konstruktion] CONTRACT", p)
    print("[konstruktion] contract", f"{len(problems)} problems" if problems else "ok")
    report = None
    if audit_dir or export:
        report = k_kit.audit(b, mod, audit_dir or os.path.join(out_dir, "audit"), "--audit-shots" in argv)
    if render_dir:
        lift = getattr(mod, "LIFT", 0.0)
        views = [v for v in mod.VIEWS if not wanted or v[0] in wanted.split(",")]
        for path in k_kit.shots(b, render_dir, views, size, "", lift):
            print("[konstruktion] render", path)
        for level in (1, 2) if "--lods" in argv else ():
            b.show_level(level)
            for path in k_kit.shots(b, render_dir, views[:1], size, f"lod{level}_", lift):
                print("[konstruktion] render", path)
        b.show_level(0)
    open_ = len(problems) + (report["defects"] if report else 0)
    failed = failed or open_ > 0
    if export:
        if open_ or joints["defects"]:
            print(f"[konstruktion] not exported: {len(problems)} contract violations, {report['defects']} audit findings, {joints['defects']} joint findings")
            continue
        fbx, manifest = b.write_to(name, out_dir)
        kit_install.stamp(manifest, fbx, problems, report)
        with open(manifest, encoding="utf-8") as fh:
            entry = json.load(fh)
        entry["joints"], entry["joints_with"] = "ok" if "--case" not in argv else "partial", joints["parts"]
        with open(manifest, "w", encoding="utf-8") as fh:
            json.dump(entry, fh, indent=1, ensure_ascii=False)
            fh.write("\n")
        print("[konstruktion] exported", fbx, manifest)
if house_dir and not failed:
    import k_haus
    for path in k_haus.pictures(out_dir, house_dir, size):
        print("[konstruktion] render", path)
if failed:
    sys.exit(1)
