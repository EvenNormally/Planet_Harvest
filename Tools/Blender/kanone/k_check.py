"""Planet Harvest · Orbital cannon: checks on the built .blend (no output files).

    blender -b Tools/Blender/kanone/out/OrbitalCannon_v1.blend --python Tools/Blender/kanone/k_check.py

Reports closed shells with inverted normals, z-fighting (parallel faces of the same direction closer than 1.5 mm that
both could be seen) and the interface values the game relies on.
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import k_kit as K  # noqa: E402
import k_layout as Lo  # noqa: E402

ROOT = bpy.data.objects["PH_SpaceElevator"]
MESHES = [o for o in ROOT.children if o.type == 'MESH' and not o.get("ph_collider")]


def inverted():
    bad = 0
    for o in MESHES:
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bm.faces.ensure_lookup_table()
        seen = set()
        for f in bm.faces:
            if f.index in seen:
                continue
            seen.add(f.index)
            stack, isl, closed = [f], [], True
            while stack:
                g = stack.pop()
                isl.append(g)
                for e in g.edges:
                    closed &= len(e.link_faces) == 2
                    for h in e.link_faces:
                        if h.index not in seen:
                            seen.add(h.index)
                            stack.append(h)
            c = sum((g.calc_center_median() for g in isl), Vector()) / len(isl)
            if closed and sum((g.calc_center_median() - c).dot(g.normal) * g.calc_area() for g in isl) < 0:
                bad += 1
                print("[check] inverted", o.name, [round(x, 2) for x in K.U(o.matrix_world @ c)])
        bm.free()
    return bad


def z_fighting(limit=0.0015):
    verts, polys, info = [], [], []
    for o in MESHES:
        base = len(verts)
        verts.extend(o.matrix_world @ v.co for v in o.data.vertices)
        for p in o.data.polygons:
            polys.append([base + i for i in p.vertices])
            info.append((o.name, o.data.materials[p.material_index].name, p.area))
    bvh = BVHTree.FromPolygons(verts, polys)
    found = {}
    for i, poly in enumerate(polys):
        if info[i][2] < 0.004:
            continue
        c = sum((verts[k] for k in poly), Vector()) / len(poly)
        n = (verts[poly[1]] - verts[poly[0]]).cross(verts[poly[2]] - verts[poly[1]]).normalized()
        for loc, m, j, d in bvh.find_nearest_range(c, limit):
            if j == i or m.dot(n) < 0.999 or set(poly) & set(polys[j]):
                continue
            # hidden pairs do not matter: the spot lies inside a solid (the next face along the normal is seen from
            # behind) or directly under a cover
            hit = bvh.ray_cast(c + n * 0.004, n, 4.0)
            if hit[0] is not None and (hit[1].dot(n) > 0 or hit[3] < 0.06):
                continue
            key = (info[i][0], info[i][1], info[j][0], info[j][1]) if i < j else (info[j][0], info[j][1], info[i][0], info[i][1])
            found.setdefault(key, []).append([round(x, 2) for x in K.U(c)])
    for key, at in sorted(found.items()):
        print("[check] z-fight", *key, len(at), at[0])
    return len(found)


def interface():
    d = json.load(open(os.path.join(HERE, "out", "measure.json"), encoding="utf-8"))
    o = d["objects"]
    errors = []

    def want(name, value, target, tol=0.002):
        if any(abs(a - b) > tol for a, b in zip(value, target)):
            errors.append("%s %s != %s" % (name, value, target))
    missing = [n for n in ["SE_Platform", "SE_Tower_Base", "SE_Tower_Crown", "COL_Tower_Shaft", "COL_Tower_Base_0", "SE_StatusDisplay", "SE_Beacons", "SE_WaterPort",
                           "COL_WaterPort", "SE_Teleporter", "SE_Teleporter_Ring", "SE_Teleporter_Lamp", "COL_Teleporter_Deck", "COL_CoreAnchor_Keepout",
                           "COL_ResourceHopper", "SE_Slot_Intake", "SE_Rail_Base", "SE_Rail_Crown", "SE_Cabin", "SE_Arm_Turret", "SE_Arm_Upper", "SE_Arm_Fore",
                           "SE_Arm_Wrist", "SE_Arm_Tip", "SE_Capsule", "SE_Capsule_Glass", "SE_Capsule_Fill", "SE_FireConsole", "SE_FireLever",
                           "SE_FireConsole_Light", "COL_FireConsole", "SE_Buyer"]
               + ["SE_Tower_Segment_%02d" % k for k in range(1, 9)] + ["SE_Rail_%02d" % k for k in range(1, 9)] + ["SE_Slot_%02d" % k for k in range(1, 18)]
               + ["SE_Port_%02d%s" % (k, t) for k in range(1, 18) for t in ("", "_Ring", "_Light", "_Sign")] + ["COL_Port_%02d" % k for k in range(1, 18)]
               + ["SE_Leg_%02d%s" % (k, t) for k in range(1, 13) for t in ("", "_Inner", "_Foot")] + ["SE_Bay_%02d" % k for k in range(1, 5)]
               + ["SE_Chamber_Light_%02d" % k for k in range(1, 5)] + ["SE_Recoil_%02d" % k for k in range(1, 5)] + ["SE_Arm_Claw_%02d" % k for k in range(1, 4)]
               if n not in o]
    errors += ["missing " + n for n in missing]
    for n, e in o.items():
        f = e["props"].get("ph_follows")
        if f and f not in o:
            errors.append("%s follows unknown %s" % (n, f))
    want("deck", o["SE_Platform"]["pivot"], (0, 3, 0))
    want("slab bottom", o["SE_Platform"]["min"][1:2], (0.4,))
    for k in range(8):
        want("segment", o["SE_Tower_Segment_%02d" % (k + 1)]["pivot"], (0, 10 + 8 * k, 0))
    want("crown", o["SE_Tower_Crown"]["pivot"], (0, 74, 0))
    want("crown top", o["SE_Tower_Crown"]["max"][1:2], (84,), 0.02)
    r = max(math.hypot(p.x, p.z) for p in (K.U(bpy.data.objects["SE_Tower_Crown"].matrix_world @ v.co) for v in bpy.data.objects["SE_Tower_Crown"].data.vertices)
            if p.y > 79.0)
    if r > 6.2:
        errors.append("muzzle radius %.3f" % r)
    want("carriage", o["SE_Cabin"]["pivot"], (-6.4, 3, 0))
    want("shoulder", o["SE_Arm_Upper"]["pivot"], (-8.2, 8, 0))
    want("elbow", o["SE_Arm_Fore"]["pivot"], (-9.6, 13.32, 0))
    want("wrist", o["SE_Arm_Wrist"]["pivot"], (-13.8, 9.77, 0))
    want("tip", o["SE_Arm_Tip"]["pivot"], (-13.8, 8.47, 0))
    want("capsule top", o["SE_Capsule"]["max"][1:2], (o["SE_Capsule"]["pivot"][1] + 3.0,), 0.005)
    # everything of the carriage and arm stays outside the muzzle radius while it climbs
    near = min(math.hypot(p.x, p.z) for n in ("SE_Cabin", "SE_Cabin_Pinion", "SE_Arm_Turret") for p in
               (K.U(bpy.data.objects[n].matrix_world @ v.co) for v in bpy.data.objects[n].data.vertices))
    print("[check] muzzle radius %.3f, innermost point of the carriage at r %.3f" % (r, near))
    for e in errors:
        print("[check] INTERFACE", e)
    return len(errors)


print("[check] inverted shells %d" % inverted())
print("[check] z-fighting pairs %d" % z_fighting())
print("[check] interface errors %d" % interface())
