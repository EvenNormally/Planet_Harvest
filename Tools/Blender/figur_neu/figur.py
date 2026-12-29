"""The miners, second version: soft canvas suit, metal helmet with a real glass visor. All shapes are distance fields
(sdf.py). Space: x = right hand side of the figure, y = forward, z = up, metres. Bone names and joints match the figures in
the game (charaktere/char_kit.py), plus Fingers_* and Thumb_*."""
import math

import bpy
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree

import sdf as S
import stoffe as M
from sdf import V, ease, keys, smax, smin
from wesen import P

# ------------------------------------------------------------------ joints
SHOULDER, ELBOW, WRIST = V(.232, -.008, 1.310), V(.300, -.018, 1.105), V(.358, .012, .912)
HIP, KNEE, ANKLE = V(.122, 0, .80), V(.150, .018, .50), V(.178, -.022, .17)
BALL, TIP = V(.192, .125, .05), V(.192, .27, .05)
HAND = (WRIST - ELBOW) / np.linalg.norm(WRIST - ELBOW)
KNUCKLE = WRIST + HAND * .098 * 1.2 + V(0, .004, 0)
# drawn at one size, then scaled about a point: helmet smaller, hands and boots bigger
HELMET, GLOVE, BOOT = (V(0, .014, 1.440), .89), (WRIST, 1.20), (V(.192, .02, 0), 1.10)
HEAD_C, HEAD_R = V(0, .014, 1.698), V(.263, .278, .290)

PARENTS = {
    "Root": None, "Hips": "Root", "Spine": "Hips", "Chest": "Spine", "Neck": "Chest", "Head": "Neck", "HelmetSocket": "Head",
    "BackpackSocket": "Chest"}
for _s in "LR":
    PARENTS.update({"Shoulder_" + _s: "Chest", "UpperArm_" + _s: "Shoulder_" + _s, "LowerArm_" + _s: "UpperArm_" + _s,
                    "Hand_" + _s: "LowerArm_" + _s, "Fingers_" + _s: "Hand_" + _s, "Thumb_" + _s: "Hand_" + _s,
                    "UpperLeg_" + _s: "Hips", "LowerLeg_" + _s: "UpperLeg_" + _s, "Foot_" + _s: "LowerLeg_" + _s, "Toe_" + _s: "Foot_" + _s})
PARENTS["ToolSocket"] = "Hand_R"


def build_of(p, group="body"):
    """Stretches the shapes of Orange to the build of the chosen miner."""
    p = np.atleast_2d(np.asarray(p, float))
    if group == "head":
        return HELMET[0] + (p - HELMET[0]) * P.H
    if group == "pack":
        back = V(0, -.15, 1.22)
        return back + (p - back) * V(P.PACK, P.PACK, 1 + (P.PACK - 1) * .5) + V(0, -.15 * (P.D - 1), 0)
    slim = ease((p[:, 2] - 1.33) / .09) * ease((.17 - np.abs(p[:, 0])) / .05)  # the neck keeps the size of the helmet ring
    w = P.W + (1 + (P.H - 1) * .9 - P.W) * slim
    d = P.D + (1 + (P.H - 1) * .9 - P.D) * slim
    return np.column_stack([p[:, 0] * w, p[:, 1] * d, p[:, 2]])


def swell(p, centre, k):
    """Gloves and boots grow about their joint, on top of the stretched place of that joint."""
    return build_of(centre)[0] + (p - centre) * k


def side(p, s):
    return V(p[0] * s, p[1], p[2])


def joints():
    j = {"Root": (V(0, 0, 0), V(0, 0, .25)), "Hips": (V(0, 0, .80), V(0, 0, 1.02)), "Spine": (V(0, 0, 1.02), V(0, 0, 1.20)),
         "Chest": (V(0, 0, 1.20), V(0, 0, 1.42)), "Neck": (V(0, -.01, 1.42), V(0, -.01, 1.50)),
         "Head": (V(0, -.01, 1.50), V(0, -.01, 1.95)), "HelmetSocket": (V(0, 0, 1.930), V(0, 0, 2.010)),
         "BackpackSocket": (V(0, -.15, 1.22), V(0, -.30, 1.22))}
    for n, s in (("L", -1), ("R", 1)):
        k = lambda p: side(p, s)
        j["Shoulder_" + n] = (V(s * .07, -.008, 1.36), k(SHOULDER))
        j["UpperArm_" + n] = (k(SHOULDER), k(ELBOW))
        j["LowerArm_" + n] = (k(ELBOW), k(WRIST))
        j["Hand_" + n] = (k(WRIST), k(WRIST + HAND * .098))
        j["Fingers_" + n] = (k(KNUCKLE), k(KNUCKLE + HAND * .09))
        j["Thumb_" + n] = (k(WRIST + HAND * .042 + V(-.010, .043, 0)), k(WRIST + HAND * .12 + V(-.024, .084, 0)))
        j["UpperLeg_" + n] = (k(HIP), k(KNEE))
        j["LowerLeg_" + n] = j["Knee_" + n] = (k(KNEE), k(ANKLE))
        j["Foot_" + n] = (k(ANKLE), k(BALL))
        j["Toe_" + n] = (k(BALL), k(TIP))
    fist = WRIST + HAND * .156 + V(-.02, 0, 0)
    j["ToolSocket"] = (fist, fist + V(0, .08, 0))
    fitted = {}
    for name, ends in j.items():
        s = -1 if name.endswith("_L") else 1
        if name[:-2] in ("Hand", "Fingers", "Thumb") or name == "ToolSocket":
            fitted[name] = [side(swell(side(e, s), WRIST, P.G), s) for e in ends]
        elif name[:-2] in ("Toe", "Foot"):
            fitted[name] = [side(boot_fit(side(e, s)), s) for e in ends]
        else:
            group = "head" if name in ("HelmetSocket",) else "pack" if name == "BackpackSocket" else "body"
            fitted[name] = [build_of(e, group)[0] for e in ends]
    for n in "LR":  # chains stay closed
        fitted["LowerArm_" + n][1] = fitted["Hand_" + n][0]
        fitted["LowerLeg_" + n][1] = fitted["Foot_" + n][0]
    return fitted


def boot_fit(p):
    c = V(.185, -.02, 0)
    return build_of(c)[0] * V(1, 0, 1) + V(0, c[1], 0) + (np.asarray(p, float) - c) * V(P.BOOT, P.BOOT, 1 + (P.BOOT - 1) * .4)


def build_rig():
    arm = bpy.data.armatures.new("Rig")
    rig = bpy.data.objects.new("Rig", arm)
    bpy.context.scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    J = joints()
    for name, parent in PARENTS.items():
        b = arm.edit_bones.new(name)
        b.head, b.tail = (Vector(v) for v in J[name])
        d = (b.tail - b.head).normalized()
        b.align_roll(Vector((0, 1, 0)) if abs(d.y) < .8 else Vector((0, 0, 1)))
        if parent:
            b.parent = arm.edit_bones[parent]
        b.use_deform = name not in ("Root", "HelmetSocket", "ToolSocket")
    bpy.ops.object.mode_set(mode='OBJECT')
    arm.display_type = 'STICK'
    rig.show_in_front = True
    return rig


# ------------------------------------------------------------------ cloth body
def mirrored(p):
    return np.column_stack([np.abs(p[:, 0]), p[:, 1], p[:, 2]])


ARM = [SHOULDER + V(-.02, 0, .012), ELBOW, WRIST]
ARM_ELBOW = float(np.linalg.norm(ARM[1] - ARM[0]))
ARM_LEN = ARM_ELBOW + float(np.linalg.norm(WRIST - ELBOW))
LEG = [HIP + V(-.004, -.004, .02), KNEE, ANKLE + V(0, .008, .02)]
LEG_KNEE = float(np.linalg.norm(LEG[1] - LEG[0]))


def trunk(q, grow=0.0):
    z = q[:, 2]
    a = keys(z, ((.74, .150), (.84, .186), (.93, .188), (1.02, .176), (1.12, .200), (1.24, .222), (1.33, .205), (1.39, .135), (1.45, .098))) + grow
    b = keys(z, ((.74, .120), (.84, .146), (.93, .142), (1.02, .132), (1.12, .150), (1.24, .162), (1.33, .142), (1.39, .112), (1.45, .092))) + grow
    yc = keys(z, ((.74, -.010), (.93, -.008), (1.10, .004), (1.24, .004), (1.45, -.006)))
    n = 2.35
    d = ((np.abs(q[:, 0]) / a) ** n + (np.abs(q[:, 1] - yc) / b) ** n) ** (1 / n)
    return smax((d - 1) * np.minimum(a, b) * .93, np.maximum(.765 - z, z - 1.44), .05)


def arm(q):
    d, s = S.chain(q, ARM)
    # a short over-sleeve ends above the elbow, the sleeve gathers in front of the cuff
    r = keys(s, ((0, .090), (.06, .094), (.112, .090), (.128, .079), (.17, .073), (.215, .072), (.27, .077), (.34, .081), (.385, .071), (.42, .052)))
    return d - r, s


def leg(q):
    d, s = S.chain(q, LEG)
    r = keys(s, ((0, .125), (.08, .126), (.17, .115), (.27, .102), (.33, .099), (.41, .108), (.48, .118), (.535, .110), (.565, .092), (.59, .080), (.65, .078)))
    return d - r, s


def ridge(p, seed):
    """Sharp-crested folds, about -0.5 .. 0.5."""
    n = S.noise(p, seed)
    return .62 - 1.75 * np.sqrt(n * n + .035)


def folds(p, q, arm_s, leg_s, which):
    """Height of the folds in metres: gathers at elbow, knee, cuffs and waist, long soft drapes elsewhere."""
    warp = np.column_stack([S.noise(p * 7, 1), S.noise(p * 7, 2), S.noise(p * 7, 3)])
    w = p + .022 * warp
    sg = np.where(p[:, 0] > 0, 1, 0)
    hump = lambda x, c, r: np.exp(-((x - c) / r) ** 2)
    k = 1.55
    # arms: rings across the sleeve, tilted, denser at elbow and cuff
    across = np.column_stack([w[:, 0] * 7 + sg * 9, w[:, 1] * 9, arm_s * 16 + warp[:, 0] * .5 + q[:, 1] * 9])
    ha = ridge(across, 11) * (.0035 + .0065 * hump(arm_s, ARM_ELBOW, .055) + .0065 * hump(arm_s, .365, .045) + .003 * hump(arm_s, .04, .04)) * (1 - hump(arm_s, .118, .035))
    across = np.column_stack([w[:, 0] * 6 + sg * 7, w[:, 1] * 7, leg_s * 12.5 + warp[:, 1] * .5 - q[:, 1] * 7 + q[:, 0] * 5])
    hl = ridge(across, 21) * (.0045 + .0070 * hump(leg_s, LEG_KNEE, .070) + .0095 * hump(leg_s, .50, .055) + .0055 * hump(leg_s, .06, .06))
    drape = np.column_stack([w[:, 0] * 8, w[:, 1] * 7, w[:, 2] * 9 + np.abs(w[:, 0]) * 9])
    ht = ridge(drape, 31) * (.0045 + .0065 * hump(p[:, 2], 1.085, .05) + .0050 * hump(p[:, 2], .90, .06))
    soft = S.noise(p * 8, 41) * .0022
    return k * (ha * which[0] + hl * which[1] + ht * which[2]) + soft


def parts(q):
    da, sa = arm(q)
    dl, sl = leg(q)
    dt = trunk(q)
    # hems: over-sleeve and trouser end get a rolled edge
    da = smin(da, np.hypot(da + .001, sa - .114) - .0080, .008)
    da = smax(da, (q @ HAND) - (WRIST @ HAND - .004), .006)
    return da, sa, dl, sl, dt


def suit(p, fold=True):
    q = mirrored(p)
    da, sa, dl, sl, dt = parts(q)
    legs = smax(dl, -(q[:, 0] - .004), .010)
    d = smin(smin(dt, legs, .045), da, .040)
    d = smax(d, .232 - q[:, 2], .006)
    if fold:
        near = np.stack([da, dl, dt])
        w = np.exp(-np.clip(near - near.min(axis=0), 0, 1) / .018)
        live = np.abs(d) < .035
        h = np.zeros(len(p))
        if live.any():
            h[live] = folds(p[live], q[live], sa[live], sl[live], (w / w.sum(axis=0))[:, live])
        d = d - h
    return d


def suit_panel(p):
    """Signed distance to the border of the dark cloth."""
    q = mirrored(p)
    da, sa, dl, sl, dt = parts(q)
    x, y, z = q.T
    on_arm = (da < dl) & (da < dt - .012)
    # crotch and inner thighs
    inner = np.maximum(x - keys(z, ((.50, .040), (.58, .095), (.70, .112), (.82, .098), (.94, .083), (1.0, .080))), np.maximum(z - 1.2, .49 - z))
    leg_x = np.interp(z, [ANKLE[2], KNEE[2], HIP[2]], [ANKLE[0], KNEE[0], HIP[0]])
    outer = smax(np.abs(y - .002 - (z - .6) * .10) - .034, np.maximum(leg_x + .03 - x, np.abs(z - .645) - .155), .02)
    back = np.abs(z - .497) - .040 - .035 * ease((-y - .01) / .06)
    flank = smax(np.abs(y + .012) - keys(z, ((.98, .050), (1.1, .070), (1.25, .055))), np.maximum(.10 - x, .98 - z), .02)
    low = np.minimum(np.minimum(inner, np.minimum(outer, back)), flank)
    # arms: a patch in the bend of the elbow
    axis_y = np.interp(sa, [0, ARM_ELBOW, ARM_LEN], [ARM[0][1], ARM[1][1], ARM[2][1]])
    axis_x = np.interp(sa, [0, ARM_ELBOW, ARM_LEN], [ARM[0][0], ARM[1][0], ARM[2][0]])
    bend = smax(np.abs(sa - .205) - .076, .012 - (y - axis_y) * .8 + (x - axis_x) * .55, .03)
    return np.where(on_arm, bend, low)


def laplace(weights, quads, count, rounds):
    a = np.concatenate([quads[:, 0], quads[:, 1], quads[:, 2], quads[:, 3]])
    b = np.concatenate([quads[:, 1], quads[:, 2], quads[:, 3], quads[:, 0]])
    n = np.maximum(np.bincount(a, minlength=count) + np.bincount(b, minlength=count), 1)
    for _ in range(rounds):
        weights = {k: .5 * w + .5 * (np.bincount(a, w[b], count) + np.bincount(b, w[a], count)) / n for k, w in weights.items()}
    return weights


def body_weights(p):
    q = mirrored(p)
    da, sa, dl, sl, dt = parts(q)
    z = q[:, 2]
    right = ease(p[:, 0] / .03 + .5)
    sides = {"R": right, "L": 1 - right}
    w = {}
    arm_w = ease((dt - da) / .075 + .30 - .40 * ease((1.28 - z) / .06))
    leg_w = (1 - arm_w) * ease((.855 - z + .18 * (q[:, 0] - .10)) / .13)
    body = 1 - arm_w - leg_w
    hips, chest = 1 - ease((z - .96) / .12), ease((z - 1.13) / .12)
    collar = ease((q[:, 0] - .10) / .10) * ease((z - 1.24) / .08) * .75
    w["Hips"] = body * hips
    w["Spine"] = body * (1 - hips) * (1 - chest)
    w["Chest"] = body * (1 - hips) * chest * (1 - collar)
    low_a, low_l = ease((sa - ARM_ELBOW) / .11 + .5), ease((sl - LEG_KNEE) / .15 + .5)
    ankle = ease((.215 - z) / .07) * .6
    for n, m in sides.items():
        w["Shoulder_" + n] = body * (1 - hips) * chest * collar * m
        w["UpperArm_" + n] = arm_w * (1 - low_a) * m
        w["LowerArm_" + n] = arm_w * low_a * m
        w["UpperLeg_" + n] = leg_w * (1 - low_l) * m
        w["LowerLeg_" + n] = leg_w * low_l * (1 - ankle) * m
        w["Foot_" + n] = leg_w * low_l * ankle * m
    return w


# ------------------------------------------------------------------ assembling
class Figure:
    def __init__(self, fine=1.0):
        self.fine = fine
        self.rig = build_rig()
        self.objects, self.tree, self.suit_weights = [], None, None
        self.mat = materials()

    def follow(self, p, rounds=5):
        """Weights of the cloth underneath."""
        out = {k: np.zeros(len(p)) for k in self.suit_weights}
        for i, co in enumerate(p):
            hits = self.tree.find_n(co, rounds)
            total = sum(1 / (h[2] + .004) for h in hits)
            for _, idx, dist in hits:
                for k, w in self.suit_weights.items():
                    out[k][i] += w[idx] / (dist + .004) / total
        return out

    def add(self, name, fn, lo, hi, cell, material, weights, both=False, relax=4, scale=None, group=None, **attributes):
        """weights: bone name, dict bone -> share, function(points) -> dict, or "suit"; "*" in a bone name = side. `both`
        mirrors the part to the left."""
        p, f = S.surface(fn, lo, hi, cell * self.fine, relax)
        if weights == "suit":
            w = self.follow(p)
        elif callable(weights):
            w = weights(p)
        else:
            w = {k: np.full(len(p), v) for k, v in (weights if isinstance(weights, dict) else {weights: 1.0}).items()}
        extra = {k: v(p) for k, v in attributes.items()}
        if scale:
            p = scale[0] + (p - scale[0]) * scale[1]
        if group is None:
            group = {id(HELMET): "head", id(GLOVE): "glove", id(BOOT): "boot"}.get(id(scale)) or ("pack" if weights == "BackpackSocket" else "body")
        made = [self.finish(name + ("_R" if both else ""), p, f, material, {k.replace("*", "R"): v for k, v in w.items()}, extra, group)]
        if both:
            swap = lambda k: k.replace("*", "L") if "*" in k else (k[:-1] + {"R": "L", "L": "R"}[k[-1]] if k[-2:] in ("_R", "_L") else k)
            made.append(self.finish(name + "_L", p * V(-1, 1, 1), f[:, ::-1], material, {swap(k): v for k, v in w.items()}, extra, group))
        return made

    def finish(self, name, p, f, material, w, extra, group="body"):
        if P.hard and "edge" not in extra:  # how far a point stands out of its surroundings: bevels > 0, grooves < 0
            q = np.asarray(f)
            step = np.linalg.norm(p[q[:, 0]] - p[q[:, 1]], axis=1).mean()
            extra = {**extra, "edge": edges(p, f, max(2, round((.0075 / step) ** 2 * 2)))}
        obj = S.mesh_object(name, p, f, self.mat[material], **extra)
        m = -1 if group in ("glove", "boot") and p[:, 0].mean() < 0 else 1
        q = p * V(m, 1, 1)
        q = swell(q, WRIST, P.G) if group == "glove" else boot_fit(q) if group == "boot" else build_of(q, group)
        obj.data.vertices.foreach_set("co", (q * V(m, 1, 1)).astype(np.float32).ravel())
        obj.data.update()
        for bone, values in w.items():
            if values.max() < .004:
                continue
            g = obj.vertex_groups.new(name=bone)
            for i in np.nonzero(values > .004)[0]:
                g.add([int(i)], float(values[i]), 'REPLACE')
        obj.parent = self.rig
        mod = obj.modifiers.new("Rig", 'ARMATURE')
        mod.object, mod.use_deform_preserve_volume = self.rig, True
        self.objects.append(obj)
        return obj


def edges(p, f, rounds):
    """Height of every point above its smoothed surroundings, in metres."""
    got = laplace({i: p[:, i] for i in range(3)}, np.asarray(f), len(p), rounds)
    flat = np.stack([got[i] for i in range(3)], axis=1)
    return np.sum((p - flat) * S.normals(p, f), axis=1)


def materials():
    return {
        "suit": M.cloth("Anzug_Stoff", P.suit, M.DARK),
        "strap": M.webbing("Gurtband", "#453B36"),
        "leather": M.plain("Leder_dunkel", "#544A45", .07, .15),
        "glove": M.plain("Handschuh", "#5A504A", .05, .10),
        "boot": M.plain("Stiefel", "#5C514B", .06, .12),
        "pad": M.plain("Polster_hell", M.CREAM, .18, .38, .18),
        "sole": M.plain("Sohle", "#DDBE94", .05, .25, .25),
        "rubber": M.plain("Gummi_dunkel", "#2E2A28", .10, .30, .0),
        "helmet": M.lacquer("Helm_Metall", P.suit),
        "trim": M.metal("Metall_hell", M.CREAM, .55, .55),
        "steel": M.metal("Stahl", "#A9A6A2"),
        "dark_steel": M.metal("Stahl_dunkel", "#4A4441", .55, .7),
        "glass": M.glass("Visier_Glas"),
        "window": M.glass("Behaelter_Glas", "#9FD8E6", .10, False),
        "lens": M.glass("Lampe_Glas", "#FFF4DA", .08, False),
        "display": M.display("Gesicht_Anzeige", M.face_image()),
        "lamp": M.glow("Lampe_Licht", "#FFF1B8", 1.25),
        "led": M.glow("Anzeige_Licht", M.GLOW, 1.1),
        "ore": M.plain("Erz", "#A4603A", .12, .3, .5),
    }


# ------------------------------------------------------------------ parts
def build(fine=1.0):
    F = Figure(fine)
    p, f = S.surface(suit, (-.48, -.21, .15), (.48, .21, 1.46), .0062 * fine, 3)
    w = laplace(body_weights(p), f, len(p), 10)
    fold = suit(p, False)
    F.finish("Anzug", p, f, "suit", w, {"panel": suit_panel(p), "fold": fold, "run": p[:, 2] + .8 * np.abs(p[:, 0]) + .8 * p[:, 1]})
    F.suit_weights = w
    F.tree = KDTree(len(p))
    for i, co in enumerate(p):
        F.tree.insert(co, i)
    F.tree.balance()
    smooth = lambda p: suit(p, False)
    chest(F, smooth)
    belt(F, smooth)
    knees(F, smooth)
    cuffs(F)
    glove(F)
    boot(F)
    helmet(F)
    pack(F)
    return F


def strap_line(p, pts, half):
    """Distance to a band seen from the front: polyline in (|x|, z)."""
    q = np.column_stack([np.abs(p[:, 0]), np.zeros(len(p)), p[:, 2]])
    return S.chain(q, [V(x, 0, z) for x, z in pts])[0] - half


def chest(F, base):
    # straps from the pack over the shoulders to the yoke, and on down to the belt
    front = [(.128, 1.46), (.122, 1.36), (.100, 1.27)]
    body = lambda p: trunk(mirrored(p))
    wide = lambda p: smin(body(p), arm(mirrored(p))[0], .045)

    def straps(p):
        d = strap_line(p, front, .030)
        down = strap_line(p, [(.112, 1.24), (.124, 1.12), (.128, 1.03)], .021)
        rear = strap_line(p, [(.128, 1.46), (.118, 1.34), (.110, 1.05)], .030)
        region = np.where(p[:, 1] > -.01, np.minimum(d, down), rear)
        return S.shell(region, wide(p), .008, .0062, .007)
    F.add("Gurte", straps, (-.24, -.21, 1.0), (.24, .23, 1.48), .0048, "strap", "suit")

    yoke = [(-.150, 1.292), (-.118, 1.300), (-.088, 1.262), (.088, 1.262), (.118, 1.300), (.150, 1.292), (.146, 1.236), (.098, 1.205),
            (.070, 1.168), (-.070, 1.168), (-.098, 1.205), (-.146, 1.236)]

    if "armour" in P.gear:  # bigger plate, down to the stomach
        yoke = [(-.150, 1.300), (-.112, 1.312), (-.092, 1.292), (.092, 1.292), (.112, 1.312), (.150, 1.300), (.140, 1.190), (.096, 1.118), (-.096, 1.118), (-.140, 1.190)]
        armour(F, body)

    def plate(p):
        region = np.maximum(S.polygon(p[:, 0], p[:, 2], yoke, .008), -p[:, 1])
        return S.shell(region, body(p), .021, .0110, .013)
    stiff = lambda p: {"Chest": np.full(len(p), .9), "Spine": np.full(len(p), .1)}
    F.add("Brustplatte", plate, (-.18, 0, 1.08), (.18, .24, 1.35), .0042, "pad", stiff)
    knobs = lambda p: S.ellipsoid(mirrored(p), V(.122, body_front(.122, 1.258) + .030, 1.258), (.0105, .006, .0105))
    F.add("Brustnieten", knobs, (-.15, .05, 1.23), (.15, .24, 1.29), .0026, "steel", stiff)

    def collar(p):
        z = p[:, 2]
        r = np.hypot(p[:, 0], (p[:, 1] + .004) * 1.06)
        wave = .0045 * np.cos((z - 1.40) * 2 * math.pi / .021)
        return smax(np.abs(r - keys(z, ((1.36, .150), (1.40, .122), (1.49, .118))) - wave) - .010, np.abs(z - 1.425) - .062, .010)
    F.add("Kragen", collar, (-.19, -.19, 1.35), (.19, .19, 1.50), .0045, "rubber", lambda p: {
        "Chest": 1 - ease((p[:, 2] - 1.39) / .08), "Neck": ease((p[:, 2] - 1.39) / .08)})


def body_front(x, z):
    """y of the smooth body surface at (x, z)."""
    lo, hi = 0.0, .3
    for _ in range(40):
        y = (lo + hi) / 2
        lo, hi = (y, hi) if trunk(np.array([[x, y, z]]))[0] < 0 else (lo, y)
    return y


def belt(F, base):
    body = lambda p: trunk(mirrored(p))
    level = 1.012
    band = lambda p: S.shell(np.abs(p[:, 2] - level) - .026, body(p), .009, .0070, .007)
    F.add("Guertel", band, (-.23, -.19, .97), (.23, .19, 1.06), .0048, "strap", {"Hips": .65, "Spine": .35})
    y = body_front(0, level)
    hip = {"Hips": .65, "Spine": .35}

    def buckle(p):
        c = V(0, y + .021, level)
        d = S.box(p, c, (.047, .0105, .036), .010)
        return smax(d, -S.box(p, c + V(0, .013, 0), (.032, .006, .021), .005), .004)
    F.add("Schnalle", buckle, (-.06, y - .005, level - .05), (.06, y + .05, level + .05), .0028, "trim", hip)
    F.add("Schnallenkern", lambda p: S.box(p, V(0, y + .026, level), (.012, .007, .015), .005), (-.03, y, level - .03),
          (.03, y + .05, level + .03), .0024, "steel", hip)

    # pouches at the sides
    out = V(.94, .34, 0)
    out /= np.linalg.norm(out)
    R = S.frame((0, 0, 1), out)
    c = V(.188, .052, .962) + out * .026

    def pouch(p):
        d = S.box(p, c, (.048, .031, .066), .020, R)
        return d - .0016 * S.noise(p * 38, 5)

    def flap(p):
        q = (p - c) @ R.T
        d = np.abs(S.box(p, c, (.048, .031, .066), .020, R) - .0055) - .0042
        return smax(d, .020 - q[:, 2] - .30 * np.abs(q[:, 0]) + .010, .006)
    lo, hi = c - .11, c + .11
    F.add("Tasche", pouch, lo, hi, .0046, "leather", {"Hips": 1.0}, both=True)
    F.add("Taschenklappe", flap, lo, hi, .0038, "leather", {"Hips": 1.0}, both=True)
    stud = c + out * .041 + V(0, 0, .022)
    F.add("Taschenknopf", lambda p: S.disc(p, stud, out, .0085, .004, .0025), stud - .02, stud + .02, .0022, "trim", {"Hips": 1.0}, both=True)


def knees(F, base):
    axis = (ANKLE - KNEE) / np.linalg.norm(ANKLE - KNEE)
    limb = lambda p: leg(mirrored(p))[0]
    c = KNEE + V(0, 0, .002)
    w = {"LowerLeg_*": .62, "UpperLeg_*": .38}

    def region(p, wx, wz):
        x, z = np.abs(p[:, 0] - np.interp(p[:, 2], [ANKLE[2], KNEE[2], HIP[2]], [ANKLE[0], KNEE[0], HIP[0]])), np.abs(p[:, 2] - c[2])
        cx, cz = np.maximum(x - wx + .034, 0), np.maximum(z - wz + .034, 0)
        return np.maximum(np.hypot(cx, cz) - .034, .0 - p[:, 1] + .01)

    def pad(p):
        d = S.shell(region(p, .066, .064), limb(p), .020, .0120, .016)
        rim = np.abs(region(p, .066, .064) + .017) - .0022
        groove = np.maximum(rim, np.abs(limb(p) - .034) - .005)
        return smax(d, -groove, .004)
    lo, hi = c + V(-.10, 0, -.09), c + V(.10, .17, .09)
    F.add("Knieschutz", pad, lo, hi, .0040, "pad", w, both=True)
    band = lambda p: S.shell(np.abs(p[:, 2] - c[2] + .004) - .015, limb(p), .008, .0048, .005)
    F.add("Kniegurt", band, c + V(-.14, -.14, -.04), c + V(.14, .14, .04), .0045, "strap", w, both=True)


def cuffs(F):
    d = HAND
    c = WRIST - d * .010
    w = {"LowerArm_*": .55, "Hand_*": .45}

    def cuff(p):
        s = (p - c) @ d
        r = np.linalg.norm(p - c - s[:, None] * d, axis=1)
        return smax(np.abs(r - .0635 + .10 * s) - .0085, np.abs(s) - .025, .010)
    F.add("Manschette", cuff, c - .095, c + .095, .0040, "pad", w, both=True)
    ring = lambda p: S.ring(p, c + d * .027, d, .056, .0058)
    F.add("Manschettenring", ring, c - .09, c + .10, .0032, "dark_steel", w, both=True)
    out = np.cross(d, V(0, 1, 0))
    out *= np.sign(out[0])
    out /= np.linalg.norm(out)
    k = c + out * .071
    F.add("Manschettenclip", lambda p: S.box(p, k, (.013, .017, .007), .005, S.frame(out, d)), k - .035, k + .035, .0026, "steel", w, both=True)


def glove(F):
    d = HAND
    fwd = V(0, 1, 0) - d * d[1]
    fwd /= np.linalg.norm(fwd)
    inn = np.cross(d, fwd)
    inn *= -np.sign(inn[0])  # the palm faces the body
    at = lambda a, b, c=0.0: WRIST + d * a + fwd * b + inn * c
    R = np.stack([fwd, inn, d])
    fingers = []
    for i, (b, length) in enumerate(((.0385, .92), (.0130, 1.0), (-.0130, .96), (-.0375, .80))):
        k = at(.094 - .004 * abs(i - 1.2), b, .000)
        a1 = k + (d * .036 + inn * .011) * length
        a2 = a1 + (d * .022 + inn * .021) * length
        a3 = a2 + (d * .006 + inn * .022) * length
        fingers.append([k - d * .012, k, a1, a2, a3])
    thumb = [at(.022, .026, .008), at(.052, .054, .014), at(.082, .064, .026), at(.104, .060, .038)]

    def hand(p):
        wrist = S.rod(p, at(-.03, 0), at(.04, 0), .046, .044)
        palm = S.box(p, at(.058, 0, 0), (.051, .0275, .048), .026, R)
        k = smin(wrist, palm, .030)
        for pts in fingers:
            k = smin(k, S.limb(p, pts, ((0, .0195), (.05, .0190), (.10, .0165))), .0075)
        k = smin(k, S.limb(p, thumb, ((0, .0245), (.045, .0215), (.10, .0175))), .014)
        if P.hard:
            return k
        return k - .0016 * S.noise(p * 45, 7) - .0022 * ridge(np.column_stack([p @ fwd * 14, p @ inn * 14, p @ d * 55]), 8) * ease((.05 - (p - WRIST) @ d) / .04)

    def weights(p):
        s, b = (p - WRIST) @ d, (p - WRIST) @ fwd
        dt, st = S.chain(p, thumb)
        df = np.min([S.chain(p, pts)[0] for pts in fingers], axis=0)
        th = ease((df - dt) / .02 + .5) * ease(st / .045 - .1) * (b > .03)
        fi = (1 - th) * ease((s - .078) / .030)
        lower = (1 - th) * (1 - fi) * (1 - ease((s + .03) / .04)) * .5
        return {"Hand_*": 1 - th - fi - lower, "Fingers_*": fi, "Thumb_*": th, "LowerArm_*": lower}
    F.add("Handschuh", hand, at(.06, 0) - .15, at(.06, 0) + .15, .0040, "glove", weights, both=True, scale=GLOVE)
    guard = lambda p: S.shell(np.maximum(S.box(p, at(.062, 0, 0), (.036, .08, .026), .018, R), (p - WRIST) @ inn), hand(p), .004, .0045, .006)
    F.add("Handruecken", guard, at(.06, 0) - .11, at(.06, 0) + .11, .0034, "leather", {"Hand_*": 1.0}, both=True, scale=GLOVE)


# ------------------------------------------------------------------ boots
def foot_plan(p, grow=0.0):
    """Outline of the foot from above, signed distance; the right foot, straight ahead."""
    x, y = p[:, 0] - BALL[0], p[:, 1]
    # wider at the ball, narrower at the heel, a touch fuller outside
    w = keys(y, ((-.14, .066), (-.06, .072), (.04, .078), (.13, .090), (.22, .086), (.29, .070)))
    c = keys(y, ((-.14, -.006), (0, -.002), (.13, .002), (.29, -.006)))
    a = np.clip(y, -.125 + .066, .268 - .080)
    return np.where((y > -.125 + .066) & (y < .268 - .080), np.abs(x - c) - w, np.hypot(x - c, y - a) - w) - grow


def boot(F):
    w_foot = lambda p: {"Toe_*": ease((p[:, 1] - BALL[1]) / .05 + .5) * ease((.17 - p[:, 2]) / .04),
                        "Foot_*": 1 - ease((p[:, 1] - BALL[1]) / .05 + .5) * ease((.17 - p[:, 2]) / .04)}

    def upper(p):
        z = p[:, 2]
        top = keys(p[:, 1], ((-.14, .150), (0, .160), (.08, .152), (.15, .128), (.21, .108), (.28, .082)))
        vamp = smax(foot_plan(p, -.004), z - top, .060)
        shaft = S.rod(p, V(.190, -.035, .09), ANKLE + V(.002, -.004, .095), .080, .086)
        d = smin(vamp, shaft, .040)
        d = smax(smax(d, .030 - z, .006), z - .252, .010)
        crease = ridge(np.column_stack([p[:, 0] * 7, p[:, 1] * 30 + z * 22, z * 12]), 51)
        return d - crease * .0050 * np.exp(-((p[:, 1] - .075) / .05) ** 2 - ((z - .13) / .06) ** 2) - .0012 * S.noise(p * 30, 52)

    def weights(p):
        w = w_foot(p)
        shin = ease((p[:, 2] - .165) / .09)
        return {"Foot_*": w["Foot_*"] * (1 - shin), "Toe_*": w["Toe_*"], "LowerLeg_*": w["Foot_*"] * shin}
    lo, hi = V(.08, -.16, -.01), V(.31, .30, .29)
    F.add("Stiefel", upper, lo, hi, .0048, "boot", weights, both=True, scale=BOOT)

    def sole(p):
        x, y, z = p[:, 0] - BALL[0], p[:, 1], p[:, 2]
        plan = foot_plan(p, .009)
        spring = .010 * ease((y - .17) / .12) ** 2  # the tip rises a little
        d = smax(plan, np.maximum(spring - z, z - spring - .054), .010)
        cut = np.abs(((y + .013) / .052 + .5) % 1 - .5) * .052 - .0065
        lug = np.maximum(cut, z - .020 - spring)
        lug = np.maximum(lug, .040 - np.abs(x))
        waist = np.maximum(np.maximum(np.abs(y + .012) - .022, z - .011), -9)
        return smax(smax(d, -lug, .005), -waist, .006)
    F.add("Sohle", sole, lo, hi + V(.01, .01, -.2), .0042, "sole", w_foot, both=True, scale=BOOT)

    def cap(p):
        region = np.maximum(.178 - p[:, 1] - .25 * (p[:, 2] - .04), .036 - p[:, 2])
        return S.shell(region, upper(p), .0045, .0060, .008)
    F.add("Zehenkappe", cap, V(.08, .12, .02), V(.31, .31, .16), .0038, "leather", w_foot, both=True, scale=BOOT)
    shell = lambda p: S.rod(p, V(.190, -.035, .09), ANKLE + V(.002, -.004, .095), .080, .086)
    band = lambda p: S.shell(np.abs(p[:, 2] - .205 - .10 * (p[:, 1] + .03)) - .0135, shell(p), .0085, .0050, .005)
    shin = {"LowerLeg_*": .55, "Foot_*": .45}
    F.add("Stiefelgurt", band, V(.06, -.16, .16), V(.31, .12, .26), .0042, "strap", shin, both=True, scale=BOOT)

    def tab(p):
        q = np.hypot(np.maximum(np.abs(p[:, 0] - .181) - .030, 0), np.maximum(np.abs(p[:, 2] - .207) - .008, 0)) - .013
        return S.shell(np.maximum(q, .0 - p[:, 1]), shell(p), .0195, .0085, .010)
    F.add("Stiefelplatte", tab, V(.10, 0, .17), V(.27, .14, .26), .0034, "pad", shin, both=True, scale=BOOT)


# ------------------------------------------------------------------ helmet
def visor(p, grow=0.0):
    """Outline of the opening seen from the front, signed distance."""
    middle, a, high, low = P.visor
    x, z = np.abs(p[:, 0]), p[:, 2] - middle
    up = z > 0
    b = np.where(up, high, low)
    n = np.where(up, 2.9, 3.1)
    r = np.maximum(((x / a) ** n + (np.abs(z) / b) ** n) ** (1 / n), 1e-6)
    g = np.hypot((x / a) ** (n - 1) / a, (np.abs(z) / b) ** (n - 1) / b) / r ** (n - 1)
    return np.maximum((r - 1) / np.maximum(g, 1e-6), -(p[:, 1] - .05)) - grow


def dome(F, name, radii, thick, grow, material, rings=40, spokes=160):
    """A thin pane behind the opening: even rings from the middle to the rim on an ellipsoid, front and back face."""
    a = np.arange(spokes) * 2 * math.pi / spokes
    far = np.zeros(spokes)
    for i, t in enumerate(a):
        lo, hi = 0.0, .4
        for _ in range(40):
            mid = (lo + hi) / 2
            inside = visor(V(math.cos(t) * mid, .3, P.visor[0] + math.sin(t) * mid)[None], grow)[0] < 0
            lo, hi = (mid, hi) if inside else (lo, mid)
        far[i] = lo
    flat = [V(0, 0, P.visor[0])] + [V(math.cos(t) * f * r, 0, P.visor[0] + math.sin(t) * f * r) for r in np.arange(1, rings + 1) / rings for t, f in zip(a, far)]
    flat = np.array(flat)

    def lift(r):
        q = (flat - HEAD_C) / r
        out = flat.copy()
        out[:, 1] = HEAD_C[1] + r[1] * np.sqrt(np.maximum(1 - q[:, 0] ** 2 - q[:, 2] ** 2, .0))
        return out
    n = len(flat)
    p = np.concatenate([lift(radii), lift(radii - thick)])
    at = lambda ring, k: 1 + (ring - 1) * spokes + k % spokes
    faces = []
    for k in range(0, spokes, 2):
        faces.append([0, at(1, k + 2), at(1, k + 1), at(1, k)])
    for r in range(1, rings):
        faces += [[at(r, k), at(r, k + 1), at(r + 1, k + 1), at(r + 1, k)] for k in range(spokes)]
    faces = np.array(faces)
    q = p[faces]
    if np.cross(q[:, 2] - q[:, 0], q[:, 3] - q[:, 1])[:, 1].sum() < 0:
        faces = faces[:, ::-1]
    edge = [[at(rings, k), at(rings, k + 1), at(rings, k + 1) + n, at(rings, k) + n] for k in range(spokes)]
    f = np.concatenate([faces, faces[:, ::-1] + n, np.array(edge)])
    p = HELMET[0] + (p - HELMET[0]) * HELMET[1]
    return F.finish(name, p, f, material, {"Head": np.ones(len(p))}, {}, "head")


def brim(p):
    """Like visor(), but measured along the shell, so the frame keeps its width round the cheeks."""
    return visor(p) / np.clip((p[:, 1] - .014) / .278, .35, 1)


def face(F):
    """Glass pane and pixel display behind it."""
    dome(F, "Visier", HEAD_R + V(-.004, 0, -.004), .0045, .005, "glass")
    obj = dome(F, "Anzeige", HEAD_R - .036, .003, .012, "display")
    uv = obj.data.uv_layers.new(name="Gesicht")
    co = np.array([v.co for v in obj.data.vertices])
    vi = np.array([l.vertex_index for l in obj.data.loops])
    k = HELMET[1] * P.H
    middle = HELMET[0][2] + (P.visor[0] + .002 - HELMET[0][2]) * k
    u = np.column_stack([.5 - co[vi, 0] / (.355 * k), .5 + (co[vi, 2] - middle) / (.222 * k)])  # seen from the front, right is left
    uv.data.foreach_set("uv", u.astype(np.float32).ravel())


def helmet(F):
    skull = lambda p: S.ellipsoid(p, HEAD_C, HEAD_R)
    lo, hi = HEAD_C - HEAD_R - .05, HEAD_C + HEAD_R + .05
    crown = lambda p: np.abs(np.abs(p[:, 0]) - .062)
    bottom = 1.452

    def shell(p):
        d = smax(np.abs(skull(p) + .010) - .010, -(brim(p) - .010), .008)
        d = smax(d, bottom - p[:, 2], .008)
        # raised crest plate
        crest = S.shell(np.maximum(np.abs(p[:, 0]) - .052, 1.76 - p[:, 2]), skull(p), .004, .0065, .006)
        return smin(d, smax(crest, -visor(p, .012), .006), .006) if "stripe" not in P.gear else d
    F.add("Helm", shell, lo, hi, .0046, "helmet", "Head", scale=HELMET, seam=lambda p: np.abs(p[:, 0]) - .062, seamoff=lambda p: np.maximum(1.70 - p[:, 2], 0) + ("stripe" in P.gear),
          joint=lambda p: p[:, 2] - 1.63, jointoff=lambda p: np.maximum(p[:, 1], 0))

    rim = lambda p: smin(np.hypot(brim(p) - .004, skull(p) - .001) - .0115, np.hypot(brim(p) - .012, skull(p) + .003) - .007, .006)
    F.add("Visierrahmen", lambda p: smax(np.abs(brim(p) - .0300) - .0180, np.abs(skull(p) - .006) - .0095, .010), lo + V(0, .20, 0), hi, .0042, "trim", "Head", scale=HELMET)
    F.add("Visierdichtung", rim, lo + V(0, .24, 0), hi, .0038, "rubber", "Head", scale=HELMET)

    face(F)
    inner = lambda p: smax(np.abs(S.ellipsoid(p, HEAD_C, HEAD_R - .030)) - .004, np.maximum(-visor(p, -.002), bottom + .004 - p[:, 2]), .004)
    F.add("Helmfutter", inner, lo, hi, .0080, "rubber", "Head", scale=HELMET)

    neck = lambda p: smax(np.abs(np.hypot(p[:, 0], (p[:, 1] - .012) * .96) - .148) - .013, np.abs(p[:, 2] - 1.458) - .017, .010)
    F.add("Halsring", neck, (-.19, -.19, 1.42), (.19, .20, 1.50), .0040, "dark_steel", "Head", scale=HELMET)

    # ear cups
    c = V(.262, .002, 1.678)
    F.add("Ohrpolster", lambda p: S.ring(p, c + V(-.012, 0, 0), (1, 0, 0), .066, .0155), c - .10, c + .10, .0042, "rubber", "Head", both="comm" not in P.gear, scale=HELMET)

    def cup(p):
        d = S.disc(p, c + V(.012, 0, 0), (1, 0, 0), .069, .025, .018)
        return smax(d, -S.ring(p, c + V(.038, 0, 0), (1, 0, 0), .040, .0045), .003)
    F.add("Ohrmuschel", cup, c - .10, c + .10, .0040, "trim", "Head", both="comm" not in P.gear, scale=HELMET)
    F.add("Ohrdeckel", lambda p: S.disc(p, c + V(.037, 0, 0), (1, 0, 0), .024, .005, .003), c - .05, c + .06, .0030, "steel", "Head", both="comm" not in P.gear, scale=HELMET)

    if "stripe" in P.gear:
        stripe(F, skull, lo, hi)
    if "comm" in P.gear:
        comm(F)
    if "filter" in P.gear:
        breather(F, skull)
    if "lamp" not in P.gear:
        return
    # lamp on the forehead
    axis = V(0, .965, .26)
    axis /= np.linalg.norm(axis)
    m = V(0, .222, 1.915)

    def housing(p):
        d = S.disc(p, m, axis, .060, .034, .012)
        d = smin(d, S.disc(p, m - axis * .060, axis, .050, .050, .014), .012)
        return smax(d, -S.disc(p, m + axis * .034, axis, .046, .020, .004), .004)
    F.add("Lampengehaeuse", housing, m - .11, m + .11, .0036, "dark_steel", "Head", scale=HELMET)
    F.add("Lampenring", lambda p: S.ring(p, m + axis * .032, axis, .0525, .0075), m - .09, m + .09, .0032, "steel", "Head", scale=HELMET)
    F.add("Lampenlicht", lambda p: S.disc(p, m + axis * .017, axis, .043, .003, .002), m - .07, m + .07, .0034, "lamp", "Head", scale=HELMET)
    q = m + axis * .030
    lens = lambda p: smax(np.linalg.norm(p - (q - axis * .052), axis=1) - .069, -((p - q) @ axis), .003)
    F.add("Lampenglas", lens, m - .08, m + .09, .0036, "lens", "Head", scale=HELMET)
    bolt = lambda p: S.ellipsoid(mirrored(p), V(.041, -.115, 1.965), (.009, .009, .006))
    F.add("Helmschrauben", bolt, (-.06, -.14, 1.94), (.06, -.09, 1.99), .0024, "steel", "Head", scale=HELMET)


def stripe(F, skull, lo, hi):
    """Bright metal band over the crown, bedded in rubber."""
    over = lambda p: np.where(p[:, 1] > .02, np.maximum(.040 - brim(p), 1.72 - p[:, 2]), 1.70 - p[:, 2])
    band = lambda p: S.shell(smax(np.abs(p[:, 0]) - .058, over(p), .012), skull(p), .006, .0100, .009)
    F.add("Helmstreifen", band, lo, hi, .0044, "trim", "Head", scale=HELMET)
    bed = lambda p: S.shell(smax(np.abs(p[:, 0]) - .070, over(p) - .012, .012), skull(p), .002, .0055, .005)
    F.add("Helmstreifen_Bett", bed, lo, hi, .0044, "rubber", "Head", scale=HELMET)


def comm(F):
    """Radio on the right ear: a dark box in a bright frame with two light bars."""
    c = V(.318, .010, 1.680)
    lo, hi = c - .13, c + .13
    F.add("Funk_Rahmen", lambda p: smax(S.box(p, c, (.030, .078, .078), .024), -S.box(p, c + V(.026, 0, 0), (.016, .056, .056), .014), .004), lo, hi, .0042,
          "trim", "Head", scale=HELMET)
    F.add("Funk_Kern", lambda p: S.box(p, c + V(.008, 0, 0), (.020, .060, .060), .014), lo, hi, .0044, "leather", "Head", scale=HELMET)
    F.add("Funk_Licht", lambda p: S.box(np.column_stack([p[:, 0], p[:, 1], c[2] + np.abs(p[:, 2] - c[2])]), c + V(.028, 0, .017), (.004, .031, .0085), .0035),
          lo, hi, .0030, "led", "Head", scale=HELMET)
    F.add("Funk_Sockel", lambda p: S.disc(p, c + V(-.044, 0, 0), (1, 0, 0), .058, .022, .008), lo, hi, .0046, "rubber", "Head", scale=HELMET)


def breather(F, skull):
    """Air filter at the chin: a bright guard with four slots."""
    c = V(0, .235, 1.505) + (V(0, .012, .016) if P.hard else 0)  # clear of the collar
    R = S.frame((0, .42, 1), (0, 1, 0))
    lo, hi = c - .13, c + .13

    def guard(p):
        q = (p - c) @ R.T
        shape = S.polygon(q[:, 0], q[:, 2], [(-.078, .040), (.078, .040), (.066, -.030), (.040, -.052), (-.040, -.052), (-.066, -.030)], .010)
        d = smax(shape, np.abs(q[:, 1] - .012 + q[:, 0] ** 2 * 2.2) - .032, .014)
        slot = np.maximum(np.abs((q[:, 0] + .056) % .028 - .014) - .0062, np.abs(q[:, 2] + .004) - .027)
        slot = np.maximum(np.maximum(slot, np.abs(q[:, 0]) - .054), .030 - q[:, 1] - q[:, 0] ** 2 * 2.2)
        return smax(d, -slot, .003)
    F.add("Filter", guard, lo, hi, .0034, "trim", "Head", scale=HELMET)

    def core(p):
        q = (p - c) @ R.T
        return S.box(np.column_stack([q[:, 0], q[:, 1] + q[:, 0] ** 2 * 2.2, q[:, 2]]), V(0, .010, -.004), (.060, .024, .032), .008)
    F.add("Filterkern", core, lo, hi, .0044, "rubber", "Head", scale=HELMET)


def armour(F, body):
    """Shoulder plates on rubber pads and a second chest plate: the strong miner."""
    c = SHOULDER + V(.012, 0, .010)
    way = V(.50, .06, .86)
    way /= np.linalg.norm(way)
    limb = lambda p: smin(trunk(mirrored(p)), arm(mirrored(p))[0], .045)
    R = S.frame(way, (0, 1, 0))
    w = {"UpperArm_*": .55, "Shoulder_*": .45}

    def outline(p, grow):
        q = (p - c) @ R.T
        return S.polygon(q[:, 0], q[:, 1], np.array([(-.062, .052), (-.040, .074), (.040, .074), (.074, .046), (.074, -.046), (.040, -.074), (-.040, -.074), (-.062, -.052)]) * grow, .010)
    cover = lambda p, grow: smax(outline(p, grow), .016 - (p - c) @ way, .02)
    lo, hi = c - V(.15, .15, .12), c + V(.16, .15, .17)
    F.add("Schulterpolster", lambda p: S.shell(cover(p, 1.06), limb(p), .012, .0110, .010), lo, hi, .0036, "leather", w, both=True)
    F.add("Schulterplatte", lambda p: S.shell(cover(p, .92), limb(p), .028, .0125, .013), lo, hi, .0044, "pad", w, both=True)
    knobs = []
    for u, v in ((.046, .044), (.046, -.044), (-.034, .046), (-.034, -.046)):
        a = c + R.T @ V(u, v, 0)
        for _ in range(60):  # onto the plate
            a = a + way * (.040 - limb(a[None])[0]) * .6
        knobs.append(a)
    F.add("Schulternieten", lambda p: np.min([np.linalg.norm(p - a, axis=1) for a in knobs], axis=0) - .0095, lo, hi, .0030, "steel", w, both=True)


# ------------------------------------------------------------------ backpack
def pack(F):
    """The ore container: cream caps, dark tub, a glass box with ore in it and three light bars."""
    c = V(0, -.262, 1.205)
    w = "BackpackSocket"
    at = lambda x, y, z: c + V(x, y, z)
    lo, hi = c - V(.25, .17, .27), c + V(.25, .15, .29)

    def cap(p):
        d = S.box(p, at(0, 0, .150), (.196, .104, .044), .026)
        d = smin(d, S.box(p, at(0, .010, .192), (.105, .062, .022), .014), .012)
        return smax(d, -S.box(p, at(0, -.112, .150), (.070, .014, .014), .008), .006)
    F.add("Behaelter_Deckel", cap, lo, hi, .0050, "trim", w)
    F.add("Behaelter_Griff", lambda p: S.box(p, at(0, .010, .214), (.055, .030, .014), .010), lo + V(0, 0, .40), hi + V(0, 0, .02), .0045, "leather", w)

    def foot(p):
        return S.box(p, at(0, 0, -.120), (.196, .104, .030), .022)
    F.add("Behaelter_Rand", foot, lo, hi, .0050, "trim", w)
    tub = lambda p: smin(S.box(p, at(0, .004, -.165), (.170, .086, .050), .034), S.box(p, at(0, .058, .015), (.178, .036, .150), .020), .012)
    F.add("Behaelter_Wanne", tub, lo, hi, .0055, "leather", w)
    posts = lambda p: S.box(np.column_stack([np.abs(p[:, 0]), p[:, 1:]]), at(.174, -.074, .015), (.014, .016, .118), .009)
    F.add("Behaelter_Holme", posts, lo, hi, .0044, "leather", w)
    strut = lambda p: S.box(p, at(.078, -.082, .015), (.008, .010, .118), .006)
    F.add("Behaelter_Steg", strut, lo, hi, .0040, "leather", w)
    F.add("Behaelter_Rueckwand", lambda p: S.box(p, at(0, .018, .015), (.170, .010, .118), .006), lo, hi, .0055, "rubber", w)
    pane = lambda p: S.box(p, at(0, -.034, .015), (.176, .052, .114), .014)
    F.add("Behaelter_Glas", pane, lo, hi, .0060, "window", w)

    # three light bars behind the glass on the right, seen from behind
    bars = lambda p: S.box(np.column_stack([p[:, 0], p[:, 1], (p[:, 2] - c[2] - .015 + .0525) % .052 + c[2]]), at(.122, -.070, .026), (.021, .010, .0185), .008)
    F.add("Behaelter_Anzeige", lambda p: np.maximum(bars(p), np.abs(p[:, 2] - c[2] - .015) - .078), lo, hi, .0042, "led", w)

    rng = np.random.default_rng(5)
    lumps = []
    for x, y, z, r in ((-.105, -.036, -.052, .046), (-.022, -.040, -.056, .043), (.052, -.034, -.060, .038), (-.064, -.032, .012, .044), (.010, -.030, .006, .034)):
        lumps.append((at(x, y, z), r, rng.normal(size=(9, 3))))

    def ore(p):
        d = np.full(len(p), 1e3)
        for m, r, planes in lumps:
            k = np.linalg.norm(p - m, axis=1) - r
            for q in planes:
                k = smax(k, (p - m) @ (q / np.linalg.norm(q)) - r * .80, .010)
            d = np.minimum(d, k)
        return d
    F.add("Erz", ore, lo, hi, .0046, "ore", w)
    # hooks that carry the straps
    hook = lambda p: S.box(p, at(.122, .098, .165), (.036, .030, .022), .012)
    F.add("Behaelter_Halter", hook, at(.05, .04, .11), at(.20, .16, .22), .0044, "leather", w, both=True)
