"""Contract check and export of the ruin kit: FBX for Unity, manifest, .blend."""
import json
import math
import os

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

import st_kit as K

UNITY_MODELS = os.path.join(K.PROJECT, "Assets", "_Game", "Art", "Models", "Coast")
MANIFESTS = os.path.join(K.HERE, "manifest")
TRIALS = os.path.join(K.OUT, "manifest_trial")
LOD1_SHARE, LOD2_SHARE = 0.40, 0.12
AXES = {"rise": [0, 1, 0], "turn": [0, 1, 0], "open": [0, 1, 0]}


class ContractError(Exception):
    pass


def _bounds(parts):
    lo, hi = [1e9] * 3, [-1e9] * 3
    for p in parts:
        if not p.verts:
            continue
        a, b = p.bounds()
        lo, hi = [min(x, y) for x, y in zip(lo, a)], [max(x, y) for x, y in zip(hi, b)]
    return lo, hi


def _floating(parts, foundation, y_test=0.45):
    """Share and places of ground cells (0.5 m raster) that carry something just above the ground line but have no
    footing down to -foundation."""
    verts, polys = [], []
    for p in parts:
        base = len(verts)
        verts += p.verts
        polys += [[base + i for i in f] for f in p.faces]
    bvh = BVHTree.FromPolygons(verts, polys)
    lo, hi = _bounds(parts)
    used, bad = 0, []
    x = lo[0] + 0.25
    while x < hi[0]:
        z = lo[2] + 0.25
        while z < hi[2]:
            first = bvh.ray_cast(Vector((x, -50, z)), Vector((0, 1, 0)), 50 + y_test)
            if first[0] is not None:
                used += 1
                if first[0].y > -foundation + 0.02 and bvh.ray_cast(Vector((x, -0.03, z)), Vector((0, 1, 0)), 0.03 + y_test)[0] is not None:
                    bad.append((round(x, 1), round(z, 1)))
            z += 0.5
        x += 0.5
    return used, bad


def check(spec, lods):
    """Raises ContractError with all violations; returns the measured values."""
    m0, errors = lods[0], []
    solid = [m0.main] + ([m0._reveal] if m0._reveal else [])
    lo, hi = _bounds(solid)
    size, height = (hi[0] - lo[0], hi[2] - lo[2]), hi[1]
    for what, got, want in (("width x", size[0], spec.size[0]), ("depth z", size[1], spec.size[1]), ("height", height, spec.height)):
        if abs(got - want) > 0.1 * want + 1e-3:
            errors.append("%s %.2f m, wanted %.2f +-10 %%" % (what, got, want))
    for i, k in ((0, "x"), (2, "z")):
        if abs(lo[i] + hi[i]) / 2 > 0.06 * (hi[i] - lo[i]):
            errors.append("origin is %.2f m off the middle of the footprint in %s" % ((lo[i] + hi[i]) / 2, k))
    main_lo = m0.main.bounds()[0]
    if main_lo[1] > -K.FOUNDATION + 1e-3:
        errors.append("foundation only reaches %.2f m" % main_lo[1])
    used, bad = _floating([m0.main], K.FOUNDATION)
    if len(bad) > max(2, 0.04 * used):
        errors.append("%d of %d ground cells without a footing to -%.0f m, e.g. %s" % (len(bad), used, K.FOUNDATION, bad[:6]))
    tris = [m.main.tris() for m in lods]
    extra = m0.lines.tris() + (m0._reveal.tris() if m0._reveal else 0)
    tris[0] += extra
    if tris[0] > spec.budget:
        errors.append("LOD0 %d triangles > %d" % (tris[0], spec.budget))
    if tris[1] > LOD1_SHARE * tris[0]:
        errors.append("LOD1 %d triangles > 40 %% of %d" % (tris[1], tris[0]))
    if tris[2] > LOD2_SHARE * tris[0]:
        errors.append("LOD2 %d triangles > 12 %% of %d" % (tris[2], tris[0]))
    # Seabed landmarks (Sea_*) are few, unique and seen from close by: they may use up to 40000 triangles.
    cap = 40000 if spec.name.startswith("Sea_") else 16000
    if spec.budget > cap:
        errors.append("budget above %d" % cap)
    if not m0.lines.faces:
        errors.append("no water lines (_Lines)")
    if spec.site and (m0._reveal is None or not m0._reveal.faces):
        errors.append("no moving part (_Reveal)")
    if spec.site and (not spec.reveal or spec.reveal[0] not in AXES):
        errors.append("reveal must be ('rise' | 'turn' | 'open', amount)")
    if m0._reveal and m0._reveal.tris() > 3000:
        errors.append("_Reveal has %d triangles (it has no LOD, at most 3000)" % m0._reveal.tris())
    if not 1 <= len(m0.cols) <= 8:
        errors.append("%d collision bodies (1 to 8)" % len(m0.cols))
    if not 0.4 * spec.height - 1e-3 <= spec.bury <= 0.6 * spec.height + 1e-3:
        errors.append("bury %.1f m is not 40 to 60 %% of the height" % spec.bury)
    for c in spec.interior:
        for i, (a, b) in enumerate(((lo[0], hi[0]), (-0.5, hi[1]), (lo[2], hi[2]))):
            if c[i] - c[i + 3] / 2 < a - 0.01 or c[i] + c[i + 3] / 2 > b + 0.01:
                errors.append("interior box %s leaves the model" % (c,))
                break
    masonry = 0
    for c in m0.cols:
        a, b = c.bounds()
        box = math.prod(max(1e-6, b[i] - a[i]) for i in range(3))
        volume = sum((c.verts[f[0]]).dot(c.verts[f[i]].cross(c.verts[f[i + 1]])) for f in c.faces for i in range(1, len(f) - 1)) / 6
        if abs(volume) < 0.7 * box:
            continue
        masonry += 1
        for r in spec.interior:
            cut = math.prod(max(0.0, min(b[i], r[i] + r[i + 3] / 2) - max(a[i], r[i] - r[i + 3] / 2)) for i in range(3))
            if cut > 0.12 * math.prod(r[3:]):
                errors.append("%s blocks %.0f %% of an interior box" % (c.name, 100 * cut / math.prod(r[3:])))
    if not masonry:
        errors.append("no collision body fills 70 % of its bounds (masonry of the dig)")
    half = [round(max(-lo[0], hi[0]), 2), round(max(-lo[2], hi[2]), 2)]
    info = {"model": spec.name, "half": half, "height": round(height, 2), "foundation": K.FOUNDATION, "bury": spec.bury, "site": spec.site,
            "interior": [list(b) for b in spec.interior], "tris": tris,
            "extra_tris": {"reveal": m0._reveal.tris() if m0._reveal else 0, "lines": m0.lines.tris()}, "colliders": len(m0.cols)}
    if spec.reveal and m0._reveal:
        info["reveal"] = {"part": spec.name + "_Reveal", "kind": spec.reveal[0], "amount": spec.reveal[1], "axis": AXES[spec.reveal[0]],
                          "pivot": [round(v, 3) for v in m0._reveal.pivot]}
    return info, errors


def _fbx(path, objs, root):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=True,
                             mesh_smooth_type='OFF', use_mesh_modifiers=True, colors_type='SRGB', add_leaf_bones=False,
                             bake_anim=False, path_mode='STRIP', embed_textures=False, use_custom_props=False)


def finish(spec, lods, export=True, strict=True, gate=None):
    """Meshes, bake, contract check, FBX, manifest and .blend of one model. lods = [Model LOD0, LOD1, LOD2].
    gate(spec, objects) -> list of error texts, asked before the export (build_staedte.py --audit)."""
    coll = bpy.data.collections.new(spec.name)
    bpy.context.scene.collection.children.link(coll)
    info, errors = check(spec, lods)
    m0 = lods[0]
    objs = []
    for lod, m in enumerate(lods):
        parts = [m.main] + ([p for p in (m._reveal, m.lines) if p and p.faces] if lod == 0 else [])
        for p in parts:
            objs.append(K.to_object(p, spec, coll))
        # sparse LOD vertices sit in corners: without a floor whole walls would turn dark
        K.bake(parts, spec, floor=(0.12, 0.5, 0.62)[lod])
    objs += [K.to_object(c, spec, coll) for c in m0.cols]
    root = m0.main.obj
    for o in objs:
        if o is not root:
            o.parent = root
    for m in lods[1:]:
        m.main.obj.hide_render = True
        m.main.obj.hide_viewport = False
    print("[staedte] %-22s %s x %s x %s  LOD %s  reveal %d  lines %d  col %d" % (
        spec.name, info["half"][0] * 2, info["half"][1] * 2, info["height"], info["tris"], info["extra_tris"]["reveal"],
        info["extra_tris"]["lines"], len(m0.cols)), flush=True)
    for e in errors:
        print("[staedte]   CONTRACT %s: %s" % (spec.name, e), flush=True)
    bpy.context.view_layer.update()
    for e in gate(spec, objs) if gate else ():
        errors.append(e)
        print("[staedte]   AUDIT %s: %s" % (spec.name, e), flush=True)
    if errors and strict and export:
        raise ContractError(spec.name + ": " + "; ".join(errors))
    if export:
        os.makedirs(UNITY_MODELS, exist_ok=True)
        bpy.context.view_layer.update()
        _fbx(os.path.join(UNITY_MODELS, spec.name + ".fbx"), objs, root)
    folder = MANIFESTS if export else TRIALS           # a trial build leaves its measurements for manifest_frozen.py --dir
    os.makedirs(folder, exist_ok=True)
    with open(os.path.join(folder, spec.name + ".json"), "w", encoding="utf-8", newline="\n") as f:
        f.write("{\n" + ",\n".join("  %s: %s" % (json.dumps(k), json.dumps(v, ensure_ascii=False)) for k, v in info.items()) + "\n}\n")
    os.makedirs(K.OUT, exist_ok=True)
    return info, errors, objs
