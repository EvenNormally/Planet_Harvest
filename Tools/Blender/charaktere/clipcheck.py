"""Checks over every clip of a figure (build_characters.py --clipcheck):

  * check(): interpenetration. Samples each animation, splits the deformed LOD0 mesh by the bone that drives each triangle
    and reports triangle pairs of parts that must never meet (forearm or glove in body, helmet or pack; glove in glove;
    leg in leg). Parts that are built to overlap at a joint (shoulder in chest, thigh in hip) are not compared.
  * ground(): feet. Plays the clips as the game does (poses keyed on whole frames, cubic in between) and measures the
    lowest point of the boots, and in the gaits how far the standing sole slides against the ground at clip speed.
  * seat(): sitting clips. Pelvis and thighs rest on the seat, trunk, pack and arms stay above it, both boots touch the
    ground and nothing goes below it."""
import numpy as np

import bpy
from mathutils.bvhtree import BVHTree

ARM = ("LowerArm_L", "Hand_L", "LowerArm_R", "Hand_R")
CORE = ("Hips", "Spine", "Chest", "Neck", "Head", "BackpackSocket")
PAIRS = [((a,), CORE) for a in ARM] + [
    (("Hand_L", "LowerArm_L"), ("Hand_R", "LowerArm_R")),
    (("Hand_L", "LowerArm_L"), ("UpperLeg_L", "LowerLeg_L", "Foot_L", "Toe_L")),
    (("Hand_R", "LowerArm_R"), ("UpperLeg_R", "LowerLeg_R", "Foot_R", "Toe_R")),
    (("UpperLeg_L", "LowerLeg_L", "Foot_L", "Toe_L"), ("UpperLeg_R", "LowerLeg_R", "Foot_R", "Toe_R")),
    (("LowerLeg_L", "Foot_L", "Toe_L"), ("UpperLeg_R",)), (("LowerLeg_R", "Foot_R", "Toe_R"), ("UpperLeg_L",)),
]


def part_of(bone):
    """Fingers and thumb count as the hand, the knee cap as the shin."""
    for own, part in (("Fingers_", "Hand_"), ("Thumb_", "Hand_"), ("Knee_", "LowerLeg_")):
        if bone and bone.startswith(own):
            return part + bone[-1]
    return bone


def regions(obj):
    deps = bpy.context.evaluated_depsgraph_get()
    ev = obj.evaluated_get(deps)
    mesh = ev.to_mesh()
    names = {g.index: g.name for g in obj.vertex_groups}
    owner = []
    for v in obj.data.vertices:
        best = max(v.groups, key=lambda g: g.weight, default=None)
        owner.append(part_of(names.get(best.group)) if best else None)
    verts = [obj.matrix_world @ v.co for v in mesh.vertices]
    tris = {}
    mesh.calc_loop_triangles()
    inner = mesh.attributes.get("inner")
    for t in mesh.loop_triangles:
        if inner and inner.data[t.polygon_index].value:
            continue
        tris.setdefault(owner[t.vertices[0]], []).append(tuple(t.vertices))
    ev.to_mesh_clear()
    return verts, tris


def tree(verts, tris, bones):
    polys = [t for b in bones for t in tris.get(b, [])]
    return BVHTree.FromPolygons(verts, polys, all_triangles=True) if polys else None


def check(rig, body, clip_fns, apply_pose, samples=8):
    """clip_fns: {name: fn(t) -> pose}. Returns [(clip, t, part a, part b, triangle pairs)]."""
    found = []
    for name, fn in clip_fns.items():
        for k in range(samples):
            t = k / samples
            apply_pose(rig, fn(t))
            bpy.context.view_layer.update()
            verts, tris = regions(body)
            for a, b in PAIRS:
                ta, tb = tree(verts, tris, a), tree(verts, tris, b)
                if not ta or not tb:
                    continue
                hits = len(ta.overlap(tb))
                if hits:
                    found.append((name, round(t, 2), "+".join(a), "+".join(b), hits))
    return found


# ------------------------------------------------------------------ feet
MAX_DEPTH = 0.01  # sole below the ground (metres)
MAX_SLIP = 0.02  # standing foot against the ground over one stance (metres)
MAX_FLOAT = 0.01  # lowest point of a standing foot above the ground (metres)


def keyed(fn, frames, loop):
    """frame (float) -> pose, interpolated like an imported clip: keys on whole frames, cubic with smooth tangents."""
    keys = [fn(f / frames) for f in range(frames + 1)]

    def key(i):
        return keys[i % frames] if loop else keys[max(0, min(frames, i))]

    def pose(f):
        i = int(np.floor(f + 1e-6))
        u = f - i
        if abs(u) < 1e-6:
            return key(i)
        a, b, c, d = key(i - 1), key(i), key(i + 1), key(i + 2)
        zero = (0.0, 0.0, 0.0)
        out = {}
        for bone in set(b) | set(c):
            va, vb, vc, vd = (k.get(bone, zero) for k in (a, b, c, d))
            out[bone] = tuple(
                vb[j] + 0.5 * u * (vc[j] - va[j] + u * (2 * va[j] - 5 * vb[j] + 4 * vc[j] - vd[j]
                                                       + u * (3 * (vb[j] - vc[j]) + vd[j] - va[j]))) for j in range(3))
        return out

    return pose


class Boots:
    """Fast skinning of the boot vertices (linear, like the engine)."""

    def __init__(self, rig, body):
        self.rig = rig
        names = {g.index: g.name for g in body.vertex_groups}
        self.sides = {}
        for side in ("L", "R"):
            bones = ["LowerLeg_" + side, "Foot_" + side, "Toe_" + side]
            co, weights = [], []
            for v in body.data.vertices:
                w = {names.get(g.group): g.weight for g in v.groups}
                row = [w.get(b, 0.0) for b in bones]
                if v.co.z < 0.15 and sum(row) > 0.5:
                    co.append((*v.co, 1.0))
                    weights.append([x / sum(row) for x in row])
            self.sides[side] = (bones, np.array(co), np.array(weights))

    def points(self, side):
        bones, co, weights = self.sides[side]
        out = np.zeros((len(co), 3))
        for k, b in enumerate(bones):
            m = np.array(self.rig.pose.bones[b].matrix @ self.rig.data.bones[b].matrix_local.inverted())
            out += weights[:, k:k + 1] * (co @ m.T)[:, :3]
        return out


def ground(rig, body, clips, apply_pose, ground_names, fps=24, sub=4):
    """clips: char_anims.clips(). Returns [{clip, lowest, frame, slip, float, ok}], slip and float only for gaits."""
    boots = Boots(rig, body)
    report = []
    for name, frames, loop, fn, meta in clips:
        if name not in ground_names:
            continue
        pose = keyed(fn, frames, loop)

        def at(f, sides=("L", "R")):
            apply_pose(rig, pose(f))
            bpy.context.view_layer.update()
            return {s: boots.points(s) for s in sides}

        step = 1.0 / sub if frames < 100 else 1.0
        lowest, when = 1e9, 0.0
        for k in range(int(frames / step) + 1):
            low = min(p[:, 2].min() for p in at(k * step).values())
            if low < lowest:
                lowest, when = float(low), k * step
        row = {"clip": name, "lowest": lowest, "frame": when, "slip": 0.0, "float": 0.0}
        speed = meta.get("speed", 0.0)
        if speed:
            carry = np.array([*meta["heading"], 0.0]) * speed / fps * step  # way of the figure per sample
            for side, start, stop in meta["stance"]:
                slid, last = np.zeros(3), None
                for k in range(int(round((stop - start) / step)) + 1):
                    p = at(start + k * step, (side,))[side]
                    h = p[:, 2] - p[:, 2].min()
                    row["float"] = max(row["float"], float(p[:, 2].min()))
                    if last is not None:
                        touch = np.exp(-(h + last[1]) / 0.0015)
                        slid += ((p - last[0] + carry) * touch[:, None]).sum(axis=0) / touch.sum()
                        row["slip"] = max(row["slip"], float(np.hypot(slid[0], slid[1])))
                    last = (p, h)
        row["ok"] = lowest >= -MAX_DEPTH and row["slip"] <= MAX_SLIP and row["float"] <= MAX_FLOAT
        report.append(row)
    return report


# ------------------------------------------------------------------ seats
MAX_GAP = 0.01  # pelvis against the seat, soles and everything else against the ground (metres)
LEGS = tuple(b + s for b in ("UpperLeg_", "LowerLeg_", "Foot_", "Toe_") for s in ("L", "R"))


def seat(rig, body, clips, apply_pose, seats, samples=16):
    """seats: {clip: height of the seat}. Returns [{clip, rest, above, sole, lowest, ok}]: lowest point of pelvis and
    thighs behind the hip joints and of trunk, pack, head and arms, both measured from the seat; the higher one of the two
    soles and the lowest point of the figure, measured from the ground. Worst sample each."""
    report = []
    for name, frames, loop, fn, meta in clips:
        if name not in seats:
            continue
        rest, above, sole, lowest = [], [], [], []
        for k in range(samples):
            apply_pose(rig, fn(k / samples))
            bpy.context.view_layer.update()
            verts, tris = regions(body)
            hip = rig.pose.bones["UpperLeg_R"].matrix.translation.y
            low = {b: min(verts[i].z for t in ts for i in t) for b, ts in tris.items() if b}
            under = [verts[i].z for b in ("Hips", "UpperLeg_L", "UpperLeg_R") for t in tris[b] for i in t
                     if seats[name] == 0 or verts[i].y <= hip]
            rest.append(min(under) - seats[name])
            above.append(min(z for b, z in low.items() if b not in LEGS and b != "Hips") - seats[name])
            sole.append(max(min(low["Foot_" + s], low["Toe_" + s]) for s in ("L", "R")))
            lowest.append(min(low.values()))
            part = min(low, key=low.get)
        row = {"clip": name, "rest": max(rest, key=abs), "above": min(above), "sole": max(sole), "lowest": min(lowest), "part": part}
        row["ok"] = (abs(row["rest"]) <= MAX_GAP and row["above"] >= -MAX_GAP and row["sole"] <= MAX_GAP
                     and row["lowest"] >= -MAX_GAP)
        report.append(row)
    return report


# ------------------------------------------------------------------ rock
MAX_ROCK = 0.02  # any part inside the rock (metres)
MAX_REACH = 0.03  # a holding hand or boot against the surface (metres)


def rock(rig, body, clips, apply_pose, faces, fps=24, sub=4):
    """faces: char_anims.ROCK. Climbing clips: how deep anything sinks into the rock, how far a holding hand or boot stays
    off it, and how far it slides while the figure moves on. Returns [{clip, deep, part, off, slip, ok}]."""
    report = []
    for name, frames, loop, fn, meta in clips:
        if name not in faces:
            continue
        axis, distance, way, c = faces[name]
        pose = keyed(fn, frames, loop)
        row = {"clip": name, "deep": 0.0, "part": "", "off": 0.0, "slip": 0.0}
        held = c["hold"] * frames
        first = {}
        for k in range(frames * sub):
            f = k / sub
            apply_pose(rig, pose(f))
            bpy.context.view_layer.update()
            verts, tris = regions(body)
            near = {b: max(verts[i].dot(axis) for t in ts for i in t) - distance for b, ts in tris.items() if b and ts}
            part = max(near, key=near.get)
            if near[part] > row["deep"]:
                row["deep"], row["part"] = near[part], f"{part} at {f:.2f}"
            for bones, start in ((("Hand_R",), 0), (("Foot_L", "Toe_L"), 0), (("Hand_L",), frames / 2), (("Foot_R", "Toe_R"), frames / 2)):
                if not start <= f <= start + held:
                    continue
                row["off"] = max(row["off"], -max(near[b] for b in bones if b in near))
                at = rig.pose.bones[bones[-1]].matrix.translation + way * (c["speed"] * f / fps)
                slid = at - first.setdefault(bones, at.copy())
                row["slip"] = max(row["slip"], slid.length)
        row["ok"] = row["deep"] <= MAX_ROCK and row["off"] <= MAX_REACH and row["slip"] <= MAX_SLIP
        report.append(row)
    return report
