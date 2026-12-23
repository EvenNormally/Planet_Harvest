"""Planet Harvest · plant kit: contract check (KONTRAKT 3.1), FBX, manifest and .blend of one species."""
import json
import math
import os

import bpy

import p_kit as K


def expected(species):
    return ["%s_V%d__L%d" % (species, v, lod) for lod in range(3) for v in range(1, K.VARIANTS + 1)]


def points(ob):
    return [K.U(v.co) for v in ob.data.vertices]


def look(ob):
    """(mean surface colour, reach from the stem) of a mesh, to compare the levels of one variant."""
    me = ob.data
    col = me.color_attributes["Col"].data
    total, area = [0.0] * 3, 0.0
    for p in me.polygons:
        area += p.area
        for i in p.loop_indices:
            for c in range(3):
                total[c] += col[i].color_srgb[c] * p.area / p.loop_total
    return [c / area for c in total], _radius(points(ob), 0.0, 99, 1.0)


def check(species, spec, objs):
    """Returns (errors, warnings)."""
    bad, warn = [], []
    names = [o.name for o in objs]
    for n in expected(species):
        if n not in names:
            bad.append("missing " + n)
    budget = K.BUDGET[spec.get("size", "tree")]
    lo, hi = spec["height"]
    tops = []
    for o in objs:
        lod = int(o.name[-1])
        me = o.data
        n = K.tris(o)
        if n > budget[lod]:
            bad.append("%s: %d triangles > %d" % (o.name, n, budget[lod]))
        if n < budget[lod] * 0.25:
            warn.append("%s: only %d triangles" % (o.name, n))
        pts = points(o)
        top, low = max(p.y for p in pts), min(p.y for p in pts)
        tops.append(top)
        if not lo * 0.95 <= top <= hi * 1.05:
            bad.append("%s: height %.2f outside %s" % (o.name, top, (lo, hi)))
        if low > -K.ROOT_DEPTH + 0.02 or low < -K.ROOT_DEPTH - 0.02:
            bad.append("%s: foot at %.2f instead of -%.1f" % (o.name, low, K.ROOT_DEPTH))
        if o.location.length > 1e-6 or o.scale[0] != 1:
            bad.append(o.name + ": transform not applied")
        col, uv = me.color_attributes.get("Col"), me.uv_layers.get("Surface")
        if not col or not uv or me.uv_layers.find("Surface") != 1:
            bad.append(o.name + ": vertex colour or UV1 missing")
            continue
        cls = {round(d.uv[0]) for d in uv.data}
        if not cls <= set(range(1, 14)):
            bad.append("%s: classes %s" % (o.name, cls))
        bend = [d.uv[1] for d in uv.data]
        if min(bend) < 0 or max(bend) > 1.0001 or max(bend) < 0.95:
            bad.append("%s: bend weight %.2f..%.2f" % (o.name, min(bend), max(bend)))
        ao = [d.color[3] for d in col.data]
        if max(ao) < 0.6 or min(ao) > 0.95:
            bad.append("%s: occlusion %.2f..%.2f" % (o.name, min(ao), max(ao)))
        if len(me.materials) != 1:
            bad.append(o.name + ": exactly one material expected")
        if any(not math.isfinite(c) for p in pts for c in p):
            bad.append(o.name + ": broken coordinates")
        turned = sum(1 for p in me.polygons if p.area < 1e-9)
        if turned > 6:
            warn.append("%s: %d degenerate faces" % (o.name, turned))
    by = {o.name: o for o in objs}
    for v in range(1, K.VARIANTS + 1):                           # a plant must not change its look with the distance
        pair = [by.get("%s_V%d__L%d" % (species, v, lod)) for lod in (0, 2)]
        if not all(pair):
            continue
        (near, wide), (far, wide2) = map(look, pair)
        if math.dist(near, far) > 0.18:
            warn.append("V%d: L2 has another colour than L0 (%.2f apart)" % (v, math.dist(near, far)))
        if not 0.6 <= wide2 / wide <= 1.35:                    # thin arched tips may be lost
            warn.append("V%d: L2 is %.2f times as wide as L0" % (v, wide2 / wide))
    if len({round(t, 1) for t in tops[:K.VARIANTS]}) < 4:
        warn.append("variants have nearly the same height")
    return bad, warn


def _radius(pts, y0, y1, share):
    r = sorted(math.hypot(p.x, p.z) for p in pts if y0 <= p.y <= y1)
    return r[int((len(r) - 1) * share)] if r else 0.0


def manifest(species, spec, objs, plants):
    l0 = [o for o in objs if o.name.endswith("__L0")]
    crowns = [round(_radius(points(o), 0.0, 99, 0.96), 2) for o in l0]
    tops = [round(max(p.y for p in points(o)), 2) for o in l0]
    data = {
        "species": species, "category": spec["category"], "height": list(spec["height"]),
        "trunk_radius": spec["trunk_radius"], "crown_radius": round(sum(crowns) / len(crowns), 2), "blocks": spec["blocks"],
        "tris": {"L%d" % k: [K.tris(o) for o in objs if o.name.endswith("__L%d" % k)] for k in range(3)},
        "variant_height": tops, "variant_crown_radius": crowns,
    }
    cols = [[[round(c, 2) for c in k] for k in p.colliders] for p in plants if p.lod == 0]
    if any(cols):
        data["colliders"] = cols     # per variant: [x, z, radius, height] of vertical capsules
    return data


def save(species, spec, objs, plants, fbx=True):
    os.makedirs(K.OUT, exist_ok=True)
    os.makedirs(K.MANIFEST, exist_ok=True)
    bad, warn = check(species, spec, objs)
    for w in warn:
        print("[pflanzen] %s: note: %s" % (species, w))
    for b in bad:
        print("[pflanzen] %s: ERROR: %s" % (species, b))
    bpy.context.preferences.filepaths.save_version = 0         # no .blend1 copies
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(K.OUT, species + ".blend"), compress=True, check_existing=False)
    data = manifest(species, spec, objs, plants)
    if fbx and not bad:
        os.makedirs(K.UNITY_MODELS, exist_ok=True)
        bpy.ops.object.select_all(action='DESELECT')
        for o in objs:
            o.select_set(True)
        bpy.ops.export_scene.fbx(
            filepath=os.path.join(K.UNITY_MODELS, species + ".fbx"), use_selection=True, object_types={'MESH'},
            apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
            bake_space_transform=True, mesh_smooth_type='OFF', use_mesh_modifiers=True, colors_type='SRGB',
            add_leaf_bones=False, bake_anim=False, path_mode='STRIP', embed_textures=False, use_custom_props=False)
        with open(os.path.join(K.MANIFEST, species + ".json"), "w") as f:
            json.dump(data, f, indent=1)
            f.write("\n")
    print("[pflanzen] %s: %s, tris %s, crown %.2f m%s" % (species, "FAILED" if bad else "ok", data["tris"], data["crown_radius"],
                                                         "" if fbx and not bad else " (not exported)"))
    return not bad
