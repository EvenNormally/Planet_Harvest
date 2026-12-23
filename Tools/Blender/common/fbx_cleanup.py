"""Planet Harvest · cleans an existing FBX whose generator is not at hand (decoration, station, cargo pieces: they came from
E:\\Planet_Miner\\BlenderExports with ph_lib.py).

    blender --background --factory-startup --python Tools/Blender/common/fbx_cleanup.py -- FILE.fbx [...] [--lift] [--write] [--work DIR]

Mesh: removes loose points and edges, zero-length edges and faces without area; closed bodies that are inside out are turned.
--lift   coplanar faces of two bodies that flicker: the face of the smaller body is moved out along its normal until it clears the
         other one by a little more than the band of mesh_audit.py. A move that would change the bounds of the object is left out.
--write  overwrites the file, and only when the comparison below passes. Without it the result stays in --work.

Kept: objects, hierarchy, pivots, material slots, vertex colours, both UV sets, normals. The clean mesh is exported with the
settings of build_models.py (axes and scale as ModelImportTool expects them) and only its Geometry nodes are put into the
original file: transforms, ids, materials and the animation take "Work" stay as they were, bit for bit. The .meta is never touched.

Comparison: every raw FBX node outside the geometry, names of the layers; on a fresh import objects, parents, slots, bounds and
pivots to 1e-4 m; no vertex colour or UV value that was not there before.
Exit code 1 if a file fails."""
import glob
import json
import os
import shutil
import sys
import tempfile

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
from io_scene_fbx import encode_bin, parse_fbx  # noqa: E402

TOLERANCE = 1e-4
TINY = 1e-5
FLICKER = 0.0005                 # faces closer than this are moved apart; wider gaps are the drawing of the model


# ------------------------------------------------------------------ comparison
CLOCK = (b'FileId', b'CreationTime', b'CreationTimeStamp')          # written anew by the encoder
ADD = {'B': "add_bool", 'C': "add_char", 'Z': "add_int8", 'Y': "add_int16", 'I': "add_int32", 'L': "add_int64", 'F': "add_float32", 'D': "add_float64",
       'R': "add_bytes", 'S': "add_string", 'i': "add_int32_array", 'l': "add_int64_array", 'f': "add_float32_array", 'd': "add_float64_array",
       'b': "add_bool_array", 'c': "add_byte_array"}


def plain(v):
    return tuple(v) if hasattr(v, "__len__") and not isinstance(v, bytes) else v


def raw(path):
    """Everything outside the meshes as (path, values), the layer names of the meshes and the takes."""
    out = {"nodes": [], "layers": {}, "takes": []}

    def walk(e, at):
        if e.id in CLOCK:
            return
        if e.id == b'Geometry':
            out["nodes"].append((at + "/Geometry", tuple(plain(v) for v in e.props)))
            out["layers"][e.props[1].split(b'\0')[0].decode()] = [(r.id.decode(), next((u.props[0].decode() for u in r.elems if u.id == b'Name'), ""))
                                                                 for r in e.elems if r.id.startswith(b'LayerElement')]
            return
        if e.id == b'AnimationStack':
            out["takes"].append(e.props[1].split(b'\0')[0].decode())
        here = at + "/" + e.id.decode()
        out["nodes"].append((here, tuple(plain(v) for v in e.props)))
        for q in e.elems:
            walk(q, here)
    for e in parse_fbx.parse(path)[0].elems:
        walk(e, "")
    return out


def splice(original, clean_export, out):
    """Writes the original file with the Geometry contents of the clean export (matched by name)."""
    root, version = parse_fbx.parse(original)
    fresh = {q.props[1]: q for e in parse_fbx.parse(clean_export)[0].elems if e.id == b'Objects' for q in e.elems if q.id == b'Geometry'}

    def copy(e):
        n = encode_bin.FBXElem(e.id)
        for v, t in zip(e.props, e.props_type):
            getattr(n, ADD[chr(t)])(v)
        source = fresh[e.props[1]] if e.id == b'Geometry' else e
        n.elems = [copy(q) for q in source.elems]
        return n
    encode_bin.write(out, copy(root), version)


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    bpy.context.view_layer.update()
    return sorted(bpy.data.objects, key=lambda o: o.name)


def corners(me):
    """The values a corner may carry: colour, UV sets."""
    out = {}
    for a in me.color_attributes:
        out["colour " + a.name] = {tuple(round(c, 2) for c in d.color_srgb) for d in a.data}
    for a in me.uv_layers:
        out["uv " + a.name] = {(round(d.uv[0], 3), round(d.uv[1], 3)) for d in a.data}
    return out


def state(objects):
    out = {}
    for o in objects:
        e = {"type": o.type, "parent": o.parent.name if o.parent else None, "matrix": [c for row in o.matrix_world for c in row]}
        if o.type == 'MESH':
            pts = [o.matrix_world @ v.co for v in o.data.vertices]
            used = {i for p in o.data.polygons for i in p.vertices}
            pts = [pts[i] for i in used]
            e["bounds"] = [f(p[k] for p in pts) for f in (min, max) for k in range(3)]
            e["slots"] = [m.name if m else None for m in o.data.materials]
            e["corners"] = corners(o.data)
            e["tris"] = sum(len(p.vertices) - 2 for p in o.data.polygons)
        out[o.name] = e
    return out


def near(a, b, tol):
    return len(a) == len(b) and all(abs(x - y) <= tol for x, y in zip(a, b))


def compare(before, after, raw_before, raw_after):
    bad = []
    if raw_before["layers"] != raw_after["layers"]:
        bad.append("layers %s -> %s" % (raw_before["layers"], raw_after["layers"]))
    if len(raw_before["nodes"]) != len(raw_after["nodes"]):
        bad.append("fbx nodes %d -> %d" % (len(raw_before["nodes"]), len(raw_after["nodes"])))
    bad += ["fbx node %s -> %s" % (str(a)[:200], str(b)[:200]) for a, b in zip(raw_before["nodes"], raw_after["nodes"]) if a != b][:5]
    if sorted(before) != sorted(after):
        return bad + ["objects %s -> %s" % (sorted(before), sorted(after))]
    for n, a in before.items():
        b = after[n]
        for k in ("type", "parent", "slots"):
            if a.get(k) != b.get(k):
                bad.append("%s %s: %s -> %s" % (n, k, a.get(k), b.get(k)))
        if not near(a["matrix"], b["matrix"], TOLERANCE):
            bad.append("%s pivot moved" % n)
        if "bounds" in a and not near(a["bounds"], b["bounds"], TOLERANCE):
            bad.append("%s bounds %s -> %s" % (n, [round(x, 5) for x in a["bounds"]], [round(x, 5) for x in b["bounds"]]))
        for k, values in a.get("corners", {}).items():
            step = 0.011 if k.startswith("colour") else 0.0011
            fresh = b["corners"].get(k)
            if fresh is None:
                bad.append("%s lost %s" % (n, k))
                continue
            strange = [v for v in fresh - values if not any(near(v, w, step) for w in values)]
            if strange:
                bad.append("%s %s has %d new values, e.g. %s" % (n, k, len(strange), strange[0]))
    return bad


# ------------------------------------------------------------------ clean-up
def keep_normals(me):
    a = me.attributes.new("ph_normal", 'FLOAT_VECTOR', 'CORNER')
    a.data.foreach_set("vector", [c for n in me.corner_normals for c in n.vector])


def restore_normals(me):
    a = me.attributes["ph_normal"]
    normals = [Vector(d.vector) for d in a.data]
    me.attributes.remove(a)
    me.normals_split_custom_set([n.normalized() if n.length > 1e-6 else Vector((0, 0, 1)) for n in normals])


def islands(bm):
    seen, out = {}, []
    for f in bm.faces:
        if f in seen:
            continue
        stack, isl = [f], []
        seen[f] = len(out)
        while stack:
            g = stack.pop()
            isl.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h not in seen:
                        seen[h] = len(out)
                        stack.append(h)
        out.append(isl)
    return out


def tidy(bm):
    n = {"loose points": 0, "faces without area": 0, "bodies inside out": 0}
    faces = len(bm.faces)
    weld = {}
    for e in bm.edges:
        if e.calc_length() < TINY:
            a, b = e.verts
            while a in weld:
                a = weld[a]
            while b in weld:
                b = weld[b]
            if a is not b:
                weld[b] = a
    if weld:
        # (not dissolve_degenerate: that mixes the vertex colours of the corners it joins)
        for v in weld:
            while weld[v] in weld:
                weld[v] = weld[weld[v]]
        bmesh.ops.weld_verts(bm, targetmap=weld)
    dead = [f for f in bm.faces if f.calc_area() < 1e-10]
    bmesh.ops.delete(bm, geom=dead, context='FACES_ONLY')
    n["faces without area"] = faces - len(bm.faces)
    bmesh.ops.delete(bm, geom=[e for e in bm.edges if not e.link_faces], context='EDGES')
    loose = [v for v in bm.verts if not v.link_faces]
    n["loose points"] = len(loose)
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    layer = bm.loops.layers.float_vector["ph_normal"]
    for isl in islands(bm):
        if any(len(e.link_faces) != 2 for f in isl for e in f.edges):
            continue
        c = sum((f.calc_center_median() for f in isl), Vector()) / len(isl)
        if sum((f.calc_center_median() - c).dot(f.normal) * f.calc_area() for f in isl) < 0:
            n["bodies inside out"] += 1
            for f in isl:
                f.normal_flip()
                for lp in f.loops:
                    lp[layer] = -lp[layer]
    return n


def lift(meshes, band, passes=6):
    """meshes = {object: bmesh}; moves coplanar faces apart. Returns the number of moved faces and of the pairs left over."""
    moved, left = 0, 0
    limits = {}
    for o, bm in meshes.items():
        limits[o] = [(min(v.co[k] for v in bm.verts) - TOLERANCE / 2, max(v.co[k] for v in bm.verts) + TOLERANCE / 2) for k in range(3)]
    for _ in range(passes):
        verts, polys, info = [], [], []
        for o, bm in meshes.items():
            bm.verts.index_update()
            bm.normal_update()
            base = len(verts)
            verts.extend(o.matrix_world @ v.co for v in bm.verts)
            for k, isl in enumerate(islands(bm)):
                size = sum(f.calc_area() for f in isl)
                for f in isl:
                    polys.append([base + v.index for v in f.verts])
                    info.append((o, k, size, f, (o.matrix_world.to_3x3() @ f.normal).normalized()))
        bvh = BVHTree.FromPolygons(verts, polys)
        want = {}
        for i, poly in enumerate(polys):
            o, k, size, f, n = info[i]
            pts = [verts[j] for j in poly]
            c = sum(pts, Vector()) / len(pts)
            for q in [c] + [p.lerp(c, 0.15) for p in pts]:
                for _, _, j, _ in bvh.find_nearest_range(q, FLICKER):
                    a, b = info[i], info[j]
                    if (a[0] is b[0] and a[1] == b[1]) or n.dot(b[4]) < 0.9995:
                        continue
                    # the smaller body gives way, equal ones by their order
                    s, t = (i, j) if (a[2], a[0].name, a[1]) < (b[2], b[0].name, b[1]) else (j, i)
                    height = (verts[polys[s][0]] - verts[polys[t][0]]).dot(info[t][4])
                    if abs(height) < FLICKER * 2:
                        want[s] = max(want.get(s, 0.0), band * 1.15 - height)
        left = 0
        targets = {}
        for s, d in want.items():
            o, _, _, f, _ = info[s]
            for v in f.verts:
                key = (o, v)
                if d > targets.get(key, (0.0, None))[0]:
                    targets[key] = (d, f.normal.copy())
        done = 0
        for (o, v), (d, n) in targets.items():
            q = v.co + n * d
            if any(not lo <= q[k] <= hi for k, (lo, hi) in enumerate(limits[o])):
                left += 1
                continue
            v.co = q
            done += 1
        moved += done
        if not done:
            break
    return moved, left


def upright(objects):
    """The importer hands the axis change to the root as a rotation; the exporter expects unturned objects in Blender space."""
    world = {o: o.matrix_world.copy() for o in objects}
    seen = set()
    for o in objects:
        if o.type == 'MESH' and o.data not in seen:
            seen.add(o.data)
            m = world[o].copy()
            m.translation = Vector()
            o.data.transform(m)
            if m.determinant() < 0:
                o.data.flip_normals()
    for o in objects:
        o.animation_data_clear()
        o.matrix_parent_inverse.identity()
        o.matrix_basis = Matrix.Translation(world[o].translation - (world[o.parent].translation if o.parent else Vector()))
    for a in list(bpy.data.actions):
        bpy.data.actions.remove(a)
    bpy.context.view_layer.update()


def export(path):
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={'EMPTY', 'MESH'}, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
        bake_space_transform=True, mesh_smooth_type='OFF', colors_type='SRGB', add_leaf_bones=False, use_mesh_modifiers=True, use_custom_props=False,
        path_mode='STRIP', embed_textures=False)


def clean(path, work, lifting):
    objects = load(path)
    before, raw_before = state(objects), raw(path)
    meshes = {}
    report = {"file": path}
    upright(objects)
    for o in objects:
        if o.type != 'MESH':
            continue
        keep_normals(o.data)
        bm = bmesh.new()
        bm.from_mesh(o.data)
        for k, n in tidy(bm).items():
            report[k] = report.get(k, 0) + n
        meshes[o] = bm
    if lifting:
        lo = [min(e["bounds"][k] for e in before.values() if "bounds" in e) for k in range(3)]
        hi = [max(e["bounds"][k + 3] for e in before.values() if "bounds" in e) for k in range(3)]
        import mesh_audit
        report["moved points"], report["points at the bounds"] = lift(meshes, mesh_audit.near_band(max(h - q for h, q in zip(hi, lo))))
    for o, bm in meshes.items():
        bm.to_mesh(o.data)
        bm.free()
        restore_normals(o.data)
        o.data.update()
    fresh = os.path.join(work, os.path.basename(path))
    export(fresh + ".tmp.fbx")
    splice(path, fresh + ".tmp.fbx", fresh)
    os.remove(fresh + ".tmp.fbx")
    after = state(load(fresh))
    report["triangles"] = [sum(e.get("tris", 0) for e in s.values()) for s in (before, after)]
    report["differences"] = compare(before, after, raw_before, raw(fresh))
    return fresh, report


def main(argv):
    work = argv[argv.index("--work") + 1] if "--work" in argv else tempfile.mkdtemp(prefix="fbx_cleanup_")
    os.makedirs(work, exist_ok=True)
    files = [p for a in argv if a.lower().endswith(".fbx") for p in sorted(glob.glob(a))]
    failed = 0
    for path in files:
        fresh, report = clean(os.path.abspath(path), work, "--lift" in argv)
        ok = not report["differences"]
        failed += not ok
        if ok and "--write" in argv:
            shutil.copyfile(fresh, path)
        report["written"] = ok and "--write" in argv
        print("[cleanup] %s %s" % ("ok  " if ok else "FAIL", json.dumps(report, ensure_ascii=False)), flush=True)
    print("[cleanup] %d files, %d failed, results in %s" % (len(files), failed, work), flush=True)
    return failed


if __name__ == "__main__":
    sys.exit(1 if main(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []) else 0)
