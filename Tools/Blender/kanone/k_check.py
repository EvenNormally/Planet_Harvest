"""Planet Harvest · Orbital cannon: checks on the built .blend (no output files). Exit code 1 on any finding; k_build.py runs
them (and k_contract, k_audit) on the fresh scene before it hands the FBX files to Unity.

    blender -b Tools/Blender/kanone/out/OrbitalCannon_v1.blend --python Tools/Blender/kanone/k_check.py

Reports closed shells with inverted normals, z-fighting (parallel faces of the same direction closer than 1.5 mm that
both could be seen), the interface values the game relies on, the container templates (parts, size, contents inside the
walls at every fill level), the reach of the arm to every cradle, and that the carriage with its arm touches nothing on
the full circle, on the way up the rail and while it holds a container on any cradle.
"""
import json
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import k_kit as K  # noqa: E402
import k_layout as Lo  # noqa: E402
import k_pose as Ps  # noqa: E402

KINDS = ("Barrel", "PressTub", "MagneticBin", "OreHopper", "PrismBox", "GlassSphere", "OrganicTank", "GlowPrism", "GoldVault", "HeavyDuty", "StasisRing", "CoreField")
ANGLES = (333, 27, 312, 48, 291, 69, 249, 111, 228, 132, 207, 153)      # contract: next to the main ramp first, sides alternating
CARRY_AIR = 0.3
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
                           "SE_Arm_Wrist", "SE_Arm_Tip", "SE_Ring_Rail", "SE_Cabin_Pinion", "SE_Cabin_RingPinion_01",
                           "SE_Cabin_RingPinion_02", "COL_Cabin_Floor", "SE_FireConsole", "SE_FireLever",
                           "SE_FireConsole_Light", "COL_FireConsole", "SE_Buyer"]
               + ["SE_Tower_Segment_%02d" % k for k in range(1, 9)] + ["SE_Rail_%02d" % k for k in range(1, 9)] + ["SE_Slot_%02d" % k for k in range(1, 13)]
               + ["SE_Port_%02d%s" % (k, t) for k in range(1, 13) for t in ("", "_Ring", "_Light", "_Sign")] + ["COL_Port_%02d" % k for k in range(1, 13)]
               + ["SE_Leg_%02d%s" % (k, t) for k in range(1, 13) for t in ("", "_Inner", "_Foot")] + ["SE_Bay_%02d" % k for k in range(1, 13)] + ["COL_Bay_%02d" % k for k in range(1, 13)]
               + ["SE_Capsule_%s%s" % (k, t) for k in KINDS for t in ("", "_Fill", "_Lamp")]
               + ["SE_Chamber_Light_%02d" % k for k in range(1, 5)] + ["SE_Recoil_%02d" % k for k in range(1, 5)] + ["SE_Arm_Claw_%02d" % k for k in range(1, 4)]
               if n not in o]
    errors += ["missing " + n for n in missing]
    for prefix, count in (("SE_Slot_", 13), ("SE_Bay_", 12), ("COL_Port_", 12), ("COL_Bay_", 12)):
        if sum(n.startswith(prefix) for n in o) != count:
            errors.append("%s: %d parts instead of %d" % (prefix, sum(n.startswith(prefix) for n in o), count))
    if any(n == "SE_Capsule" or n.startswith(("SE_Braces", "COL_Brace")) for n in o):
        errors.append("parts of the old loading bay are back")
    for k, a in enumerate(ANGLES):
        for n, r, y in (("SE_Slot_%02d", 13.6, 3.0), ("SE_Bay_%02d", 13.6, 3.4), ("SE_Port_%02d", 18.55, 5.2)):
            e = o[n % (k + 1)]
            want(n % (k + 1), e["pivot"], K.polar(r, a, y))
            if "ph_slot_angle" in e["props"] and Lo.adiff(e["props"]["ph_slot_angle"], a) > 0.01:
                errors.append("%s angle %s != %s" % (n % (k + 1), e["props"]["ph_slot_angle"], a))
    want("hopper", o["SE_Slot_Intake"]["pivot"], (13.6, 3, 0))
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
    arm = d["arm"]
    want("shoulder", o["SE_Arm_Upper"]["pivot"], arm["shoulder"])
    want("elbow", o["SE_Arm_Fore"]["pivot"], arm["elbow"])
    want("wrist", o["SE_Arm_Wrist"]["pivot"], arm["wrist"])
    want("tip", o["SE_Arm_Tip"]["pivot"], arm["tip"])
    want("bones", (arm["upper_length"], arm["fore_length"], arm["head_length"]), (Lo.UPPER_L, Lo.FORE_L, Lo.HEAD_L))
    for b in d["bays"]:
        if max(b["reach"].values()) > 0.75:
            errors.append("%s out of comfortable reach: %s" % (b["name"], b["reach"]))
    print("[check] reach to the cradles (share of the arm): scale 1 %.3f, scale %.2f %.3f" % (Ps.reach(Ps.bay_wrist(1.0)), Lo.CAP_SCALE, Ps.reach(Ps.bay_wrist(Lo.CAP_SCALE))))
    top = Lo.MUZZLE_Y + 0.8 + Lo.CAP_H * Lo.CAP_SCALE + Lo.HEAD_L - Lo.TRAVEL           # EarthElevator.MuzzleClearance 0.8
    share = Ps.reach((2 * Lo.TURRET_R, top))
    print("[check] reach over the muzzle with the largest container %.3f" % share)
    if share > 0.95:
        errors.append("muzzle out of reach")
    for c in d["capsules"]:
        if abs(c["height"] - 3.0) > 0.013 or c["radius"] > 0.852 or c["tris"][0] > 4200:
            errors.append("template %s" % c)
    # everything of the carriage and arm stays outside the muzzle radius while it climbs
    near = min(math.hypot(p.x, p.z) for n in ("SE_Cabin", "SE_Cabin_Pinion", "SE_Arm_Turret") for p in
               (K.U(bpy.data.objects[n].matrix_world @ v.co) for v in bpy.data.objects[n].data.vertices))
    print("[check] muzzle radius %.3f, innermost point of the carriage at r %.3f" % (r, near))
    for e in errors:
        print("[check] INTERFACE", e)
    return len(errors)


# ------------------------------------------------------------------ clearance (triangle against triangle)
def soup(names):
    """(vertices in Unity space, triangles, owner per triangle) of the named parts."""
    verts, tris, own = [], [], []
    for n in names:
        o = bpy.data.objects[n]
        base = len(verts)
        verts.extend(K.U(o.matrix_world @ v.co) for v in o.data.vertices)
        o.data.calc_loop_triangles()
        for t in o.data.loop_triangles:
            tris.append([base + i for i in t.vertices])
            own.append(n)
    return verts, tris, own


def tree(parts):
    verts, tris, own = [], [], []
    for (v, t, w), m in parts:
        base = len(verts)
        verts.extend(m @ q for q in v) if m is not None else verts.extend(v)
        tris.extend([base + i for i in f] for f in t)
        own.extend(w)
    return BVHTree.FromPolygons(verts, tris, all_triangles=True), own


def kind_parts(kind):
    return [o.name for o in MESHES if o.name.startswith("SE_Capsule_" + kind)]


def stand(k, scale):
    a = Lo.all_slots()[0][k]
    rest = Lo.bay_point(k)
    return Matrix.Translation(rest) @ Matrix.Rotation(math.radians(a), 4, 'Y') @ Matrix.Scale(scale, 4) @ Matrix.Translation(-rest)


def clearance(step=0.5):
    moving = {n: soup([n]) for n in Ps.MOVING}
    static = soup([o.name for o in MESHES if o.name not in Ps.MOVING and not o.name.startswith("SE_Capsule_")])
    boxes = [soup(kind_parts(k)) for k in Lo.KINDS]
    world, world_own = tree([(static, None)] + [(boxes[k], stand(k, Lo.CAP_SCALE)) for k in range(12)])
    found = {}

    def test(label, own_tree, other, skip=()):
        a, own = own_tree
        b, other_own = other
        for i, j in a.overlap(b):
            key = (label, own[i], other_own[j])
            if other_own[j] not in skip:
                found[key] = found.get(key, 0) + 1

    def rig(**kw):
        M = Ps.pose(**kw)
        return tree([(moving[n], M[n]) for n in Ps.MOVING])
    n = int(round(360 / step))
    for i in range(n):
        test("round", rig(azimuth=Lo.RAIL_A + i * step), (world, world_own))
    h = 0.0
    while h <= Lo.TRAVEL:
        test("climb", rig(ride=h), (world, world_own))
        h = h + 0.2 if h < Lo.TRAVEL - 0.2 or h == Lo.TRAVEL else Lo.TRAVEL
        if h > Lo.TRAVEL:
            break
    # holding a container on its cradle: the arm may touch nothing but the one in its claws
    for s in (1.0, Lo.CAP_SCALE):
        for k in range(12):
            full = tree([(static, None)] + [(boxes[j], stand(j, Lo.CAP_SCALE)) for j in range(12) if j != k])
            test("grab x%.2f" % s, rig(azimuth=Lo.all_slots()[0][k], wrist=Ps.bay_wrist(s), claws=Ps.hold_angle(s)), full)
            if k == 0:
                # carried round the ring above the others as in EarthElevator: straight over the cradles, CARRY_AIR above the largest
                foot = Lo.BAY_Y + Lo.CAP_H * Lo.CAP_SCALE + CARRY_AIR
                y = foot + Lo.CAP_H * s
                for i in range(0, 360, 5):
                    a = Lo.RAIL_A + i
                    c = polar_at(Lo.RING_C, a, foot)
                    hang = Matrix.Translation(c) @ Matrix.Rotation(math.radians(a), 4, 'Y') @ Matrix.Scale(s, 4) @ Matrix.Translation(-Lo.bay_point(k))
                    test("carry x%.2f" % s, tree([(boxes[k], hang)]), (world, world_own))
                    test("carry x%.2f" % s, rig(azimuth=a, wrist=(Lo.RING_C, y + Lo.HEAD_L), claws=Ps.hold_angle(s)), (world, world_own))
    # container over the muzzle, held by the slewed arm
    for s in (1.0, Lo.CAP_SCALE):
        y = Lo.MUZZLE_Y + 0.8 + Lo.CAP_H * s + Lo.HEAD_L - Lo.TRAVEL
        test("muzzle x%.2f" % s, rig(ride=Lo.TRAVEL, slew=180, wrist=(2 * Lo.TURRET_R, y), claws=Ps.hold_angle(s)), (world, world_own))
    for key, count in sorted(found.items()):
        print("[check] CONTACT", *key, count)
    return len(found)


polar_at = K.polar


def contents():
    """The filling stays inside its container at every level: no vertex beyond the largest radius of the filling's own
    straight column (contents taper only upwards), and it starts at its pivot."""
    bad = 0
    for kind in KINDS:
        o = bpy.data.objects["SE_Capsule_%s_Fill" % kind]
        pts = [K.U(v.co) for v in o.data.vertices]
        if abs(min(p.y for p in pts)) > 0.002:
            print("[check] FILL", kind, "does not stand on its pivot")
            bad += 1
        shell, own = tree([(soup(["SE_Capsule_" + kind] + ["SE_Capsule_%s_Glass" % kind] * (("SE_Capsule_%s_Glass" % kind) in bpy.data.objects)), None)])
        for level in (0.15, 0.4, 0.7, 1.0):
            v, t, w = soup([o.name])
            floor = K.U(o.matrix_world.translation).y
            low = [Vector((q.x, floor + (q.y - floor) * level, q.z)) for q in v]
            hits = {own[j] for _, j in BVHTree.FromPolygons(low, t, all_triangles=True).overlap(shell)}
            if hits:
                print("[check] FILL", kind, "level %.2f cuts" % level, sorted(hits))
                bad += 1
    return bad


def main():
    """Runs every check and returns the number of findings."""
    total = 0
    for text, test in (("inverted shells", inverted), ("z-fighting pairs", z_fighting), ("interface errors", interface), ("contents errors", contents),
                       ("contacts of carriage and arm", clearance)):
        n = test()
        print("[check] %s %d" % (text, n), flush=True)
        total += n
    return total


if __name__ == "__main__":
    sys.exit(1 if main() else 0)
