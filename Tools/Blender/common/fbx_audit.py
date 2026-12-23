"""Planet Harvest · geometry audit of finished FBX files (Blender 5.x). Started through mesh_audit.py, reads only:

    blender --background --factory-startup --python Tools/Blender/common/mesh_audit.py -- --fbx FILE [FILE ...] --report DIR
            [--allow FILE.json] [--axes auto|kit|coast] [--ground auto|Y|none] [--size M] [--each] [--no-fail]

--report DIR  <Name>_audit.txt and .json per file; the exit code is 1 while a file has open findings (--no-fail: always 0)
--allow FILE  {"<Name>": [[kind, part, other, [x, y, z] or null, radius, "reason"], ...], "*": [...]}; <Name> = file without .fbx
--axes        how Blender's axes map to the coordinates in the report: kit = (x, z, y), coast = (-x, z, -y) (coast ruins, cannon,
              station); auto = coast for files in a folder Coast or Base, else kit. Only the places in the report depend on it
--ground Y    height of the ground that carries standing bodies and hides what lies below it; none = no ground. auto (default) = 0 for
              coast files and for models that end at y = 0, none for models that reach deeper (containers round their middle)
--size M      size that sets the thresholds instead of the extent of the file: for structures people stand right next to. The
              cannon is 115 m tall, which would make 17 mm "too near" and let 18 cm pass as held; use --size 14 there
--each        every object by itself: for collections of separate models (decoration, plants) that lie over each other

Levels of detail are told apart by the suffixes __L1 and __L2 (also _LOD1, _LOD2) of the objects; the files of the cannon hold one
level each and are audited as such. Colliders (COL_*) and objects without faces are left out; <Model>_Lines (glowing strips laid
over the masonry) are decals. There is no motion check (the file does not say what moves) and no source line: findings name
objects and are gathered by place, their "lo" and "hi" in the report say where. build_staedte.py --audit=DIR uses the same File.
"""
import json
import os
import re
import sys

import bpy

import mesh_audit as A

LEVEL = re.compile(r"(?:__L|_LOD)([0-3])$")
SKIP = re.compile(r"^COL_")
GLASS_UV = 6.0                      # class GLASS + 1 in the UV set "Surface"


def plain(name):
    """Object name without Blender's .001"""
    return re.sub(r"\.\d{3}$", "", name)


def clear_faces(names):
    """Glass by the material name or, where the slots were merged, by the class in the UV set "Surface"."""
    slots = ["glass" in n.lower() for n in names]

    def reader(bm):
        uv = bm.loops.layers.uv.get("Surface")

        def clear(f):
            if uv is not None:
                return abs(f.loops[0][uv].uv.x - GLASS_UV) < 0.25
            return f.material_index < len(slots) and slots[f.material_index]
        return clear
    return reader


class File(A.Subject):
    def __init__(self, name, objects, allow, axes, ground, size=None):
        self.name, self.allow, self.ground = name, allow, ground
        self.to_unity = {"kit": A.from_kit, "coast": A.from_coast}[axes]
        self.levels = {}
        for o in objects:
            n = plain(o.name)
            m = LEVEL.search(n)
            self.levels.setdefault(int(m.group(1)) if m else 0, []).append((LEVEL.sub("", n), o))
        pts = [o.matrix_world @ v.co for _, o in self.levels[min(self.levels)] for v in o.data.vertices]
        low = min(p.z for p in pts)
        if ground == "auto":
            self.ground = 0.0 if axes == "coast" or low > -0.03 else None
        extent = max(max(p[k] for p in pts) - min(p[k] for p in pts) for k in range(3))
        self.size, self.cell = size or extent, max(0.05, extent * 0.06)

    def pieces(self):
        out = []
        for level in range(max(self.levels) + 1):
            seen, made = {}, []
            for n, o in self.levels.get(level, ()):
                seen[n] = seen.get(n, 0) + 1
                made.append(A.Piece(n if seen[n] == 1 else f"{n}#{seen[n]}", o.data, o.matrix_world.copy(),
                                    clear_faces([m.name if m else "" for m in o.data.materials]), decal=n.endswith("_Lines")))
            out.append(made)
        return out

    def drawn_by(self, i):
        return "-"


def option(argv, name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


def values(argv, name):
    out = []
    for a in argv[argv.index(name) + 1:] if name in argv else ():
        if a.startswith("--"):
            break
        out.append(a)
    return out


def mapping(path, axes):
    if axes != "auto":
        return axes
    folder = os.path.basename(os.path.dirname(os.path.abspath(path)))
    return "coast" if folder in ("Coast", "Base") else "kit"


def audit(path, folder, allowed, axes="auto", ground="auto", each=False, size=None):
    """Returns the reports of one file."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path, use_anim=False)
    bpy.context.view_layer.update()
    name = os.path.splitext(os.path.basename(path))[0]
    objects = [o for o in bpy.context.scene.objects if o.type == 'MESH' and len(o.data.polygons) and not SKIP.search(plain(o.name))]
    if not objects:
        raise SystemExit(f"[audit] {path}: no meshes to audit")
    allow = [tuple(e) for key in (name, "*") for e in allowed.get(key, ())]
    groups = {name: objects}
    if each:
        groups = {}
        for o in objects:
            groups.setdefault(name + "_" + LEVEL.sub("", plain(o.name)), []).append(o)
    out = []
    for title, members in groups.items():
        s = File(title, members, allow, mapping(path, axes), ground, size)
        print(f"[audit] {title}: {len(members)} objects, size {s.size:.2f} m, axes {mapping(path, axes)}, ground {s.ground}")
        out.append(A.run(s, folder))
    return out


def main(argv):
    files, folder = values(argv, "--fbx"), option(argv, "--report")
    if not files or not folder:
        raise SystemExit("[audit] usage: mesh_audit.py -- --fbx FILE [FILE ...] --report DIR [--allow FILE.json] "
                         "[--axes auto|kit|coast] [--ground auto|Y|none] [--size M] [--each] [--no-fail]")
    for path in files:
        if not os.path.isfile(path):
            raise SystemExit(f"[audit] {path} does not exist")
    allowed = {}
    if "--allow" in argv:
        with open(option(argv, "--allow"), encoding="utf-8") as fh:
            allowed = json.load(fh)
    ground = option(argv, "--ground", "auto")
    ground = None if ground == "none" else ground if ground == "auto" else float(ground)
    reports = []
    for path in files:
        reports += audit(path, os.path.abspath(folder), allowed, option(argv, "--axes", "auto"), ground, "--each" in argv, float(option(argv, "--size", 0)) or None)
    bad = [r for r in reports if r["defects"]]
    print(f"[audit] {len(reports)} models, {len(bad)} with open findings: " + (", ".join(f"{r['name']} {r['defects']}" for r in bad) or "-"))
    if bad and "--no-fail" not in argv:
        sys.exit(1)
