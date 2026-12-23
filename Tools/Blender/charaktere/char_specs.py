"""The four miners of Planet Harvest (reference Docs/Art/Referenzen/Referenz_Charaktere.png): one shared body builder,
per-character proportions and equipment. Everything in Unity space (see char_kit.py)."""
import math
import random

from mathutils import Matrix, Vector

import char_kit as C
from char_kit import V, frame_y, hexc, lerp, smooth, trs, PAINTED

# ------------------------------------------------------------------ the four specs
# W torso and stance width, D depth, L limb thickness, G glove, BOOT boot; HX HY HZ helmet width, height, depth;
# PW backpack. Measured on the reference sheet (Orange = 1).
SPECS = {
    "Orange": dict(
        suit=hexc("#EE781F"), suit_dark=hexc("#C85E1C"),
        W=1.0, D=1.0, L=1.0, G=1.0, BOOT=1.0, HX=1.0, HY=1.0, HZ=1.0, PW=1.0,
        chest="band", armor=False, helmet=("lamp",), face="Orange", ARM_OUT=2.0, STYLE="steady"),
    "Blue": dict(
        suit=hexc("#7DA5C8"), suit_dark=hexc("#5E87B5"),
        W=0.93, D=0.94, L=0.9, G=0.96, BOOT=0.94, HX=0.99, HY=0.985, HZ=1.0, PW=0.95,
        chest="band", armor=False, helmet=("stripe", "comm"), face="Blue", ARM_OUT=5.0, STYLE="light"),
    "Yellow": dict(
        suit=hexc("#F2AE1C"), suit_dark=hexc("#CF8C12"),
        W=1.30, D=1.17, L=1.28, G=1.26, BOOT=1.26, HX=1.16, HY=1.01, HZ=1.06, PW=1.1,
        chest="plate", armor=True, helmet=("stripe",), face="Yellow", ARM_OUT=7.0, STYLE="heavy"),
    "Green": dict(
        suit=hexc("#869954"), suit_dark=hexc("#5F7B37"),
        W=0.87, D=0.92, L=0.82, G=0.92, BOOT=0.9, HX=0.99, HY=0.97, HZ=0.99, PW=0.93,
        chest="band", armor=False, helmet=("stripe", "filter"), face="Green", ARM_OUT=5.0, STYLE="nimble"),
}

# 16 x 10 default faces (top row first). Colours: C cyan, Y yellow, G green.
# Pixel for pixel as drawn on the reference sheet (preview only; the game's own defaults are Characters/FaceTemplates.cs).
FACES = {
    "Orange": ["................",
               "................",
               ".....#....#.....",
               ".....#....#.....",
               ".....#....#.....",
               "................",
               "....#......#....",
               ".....#....#.....",
               "......####......",
               "................"],
    "Blue": ["................",
             "................",
             ".....#..........",
             ".....#...###....",
             ".....#..........",
             "................",
             ".....#....#.....",
             "......####......",
             "................",
             "................"],
    "Yellow": ["................",
               "................",
               "...#........#...",
               "...##......##...",
               "....##....##....",
               "................",
               "......####......",
               "................",
               "................",
               "................"],
    "Green": ["................",
              "................",
              "....#......#....",
              "...#.#....#.#...",
              "..#...#..#...#..",
              "................",
              ".....#....#.....",
              "......####......",
              "................",
              "................"],
}
FACE_COLOURS = {"Orange": hexc("#3DE8F0"), "Blue": hexc("#3DE8F0"), "Yellow": hexc("#FFD21E"), "Green": hexc("#5CF08A")}


def palette(spec):
    pal = dict(C.SHARED)
    pal["suit"] = (spec["suit"], PAINTED)
    pal["suit_dark"] = (spec["suit_dark"], PAINTED)
    return pal


# joint tests of build_characters.py --bend (degrees in bone space, see char_anims.py)
BEND_POSES = {
    "hocke": {"UpperLeg_L": (95, 0, 0), "LowerLeg_L": (-110, 0, 0), "Foot_L": (15, 0, 0), "UpperLeg_R": (60, 0, 0),
              "LowerLeg_R": (-90, 0, 0), "UpperArm_L": (45, 0, 0), "LowerArm_L": (110, 0, 0), "UpperArm_R": (20, 0, 0),
              "LowerArm_R": (110, 0, 0), "Spine": (12, 0, 0), "Chest": (8, 0, 0), "Head": (-10, 0, 0)},
    "arme": {"UpperArm_L": (0, 0, 120), "LowerArm_L": (30, 0, 0), "UpperArm_R": (150, 0, 0), "LowerArm_R": (15, 0, 0),
             "Head": (0, 40, 0), "Chest": (0, 10, 0)},
    "schritt": {"UpperLeg_L": (45, 0, 0), "LowerLeg_L": (-15, 0, 0), "Foot_L": (10, 0, 0), "UpperLeg_R": (-32, 0, 0),
                "LowerLeg_R": (-30, 0, 0), "Foot_R": (-20, 0, 0), "Toe_R": (35, 0, 0), "UpperArm_L": (-35, 0, 0),
                "LowerArm_L": (40, 0, 0), "UpperArm_R": (45, 0, 0), "LowerArm_R": (50, 0, 0), "Spine": (6, 0, 0)},
}


# ------------------------------------------------------------------ weights
def blend(a, b, y0, y1):
    """Weight function: bone a below y0, b above y1, smooth in between (Unity y)."""
    def fn(p):
        t = smooth((p.y - y0) / (y1 - y0))
        return {a: 1 - t, b: t} if 0 < t < 1 else ({a: 1.0} if t <= 0 else {b: 1.0})
    return fn


def along(a, b, origin, axis, d0, d1):
    """Bone a up to distance d0 from `origin` along `axis`, bone b from d1 on, smooth in between."""
    axis = Vector(axis).normalized()

    def fn(p):
        t = smooth(((p - origin).dot(axis) - d0) / (d1 - d0))
        return {a: 1 - t, b: t} if 0 < t < 1 else ({a: 1.0} if t <= 0 else {b: 1.0})
    return fn


# ------------------------------------------------------------------ joints
BALL_Z = 0.125      # ball of the foot (head of Toe_*) in front of x-y plane, times BOOT
BALL_Y = 0.05


def joints(P):
    W = P["W"]
    j = {}
    hy = 0.80
    j["Root"] = (V(0, 0, 0), V(0, 0.25, 0))
    j["Hips"] = (V(0, hy, 0), V(0, 1.02, 0))
    j["Spine"] = (V(0, 1.02, 0), V(0, 1.20, 0))
    j["Chest"] = (V(0, 1.20, 0), V(0, 1.42, 0))
    j["Neck"] = (V(0, 1.42, -0.01), V(0, 1.50, -0.01))
    j["Head"] = (V(0, 1.50, -0.01), V(0, 1.95, -0.01))
    c, (_, ry, _) = helmet_frame(P)
    top = c.y + ry
    j["HelmetSocket"] = (V(0, top, 0), V(0, top + 0.08, 0))
    j["BackpackSocket"] = (V(0, 1.22, -0.16 * P["D"]), V(0, 1.22, -0.30 * P["D"]))
    for side, s in (("L", -1), ("R", 1)):
        sh = V(s * 0.232 * W, 1.310, -0.008)
        el = V(s * 0.300 * W, 1.105, -0.018)
        wr = V(s * 0.358 * W, 0.912, 0.012)
        hand = wr + (wr - el).normalized() * 0.17 * P["G"]
        j["Shoulder_" + side] = (V(s * 0.07, 1.36, -0.008), sh)
        j["UpperArm_" + side] = (sh, el)
        j["LowerArm_" + side] = (el, wr)
        j["Hand_" + side] = (wr, hand)
        # the stance opens downwards like in the reference: thighs, shins and boots each keep clear of the other leg
        hip = V(s * 0.122 * W, hy, 0)
        knee = V(s * 0.150 * W, 0.50, 0.018)
        ankle = V(s * 0.178 * W, 0.17, -0.022)
        fx = foot_x(P, s)
        ball = V(fx, BALL_Y, BALL_Z * P["BOOT"])
        j["UpperLeg_" + side] = (hip, knee)
        j["LowerLeg_" + side] = (knee, ankle)
        j["Foot_" + side] = (ankle, ball)
        j["Toe_" + side] = (ball, V(fx, BALL_Y, 0.27 * P["BOOT"]))
    wr, hand = j["Hand_R"]
    fist = fist_centre(wr, hand, 1, P)
    j["ToolSocket"] = (fist, fist + V(0, 0, 0.08))
    return j


def foot_x(P, s):
    return s * (0.178 * P["W"] + 0.014 * P["BOOT"])


def fist_centre(wr, hand, s, P):
    d = (hand - wr).normalized()
    return wr + d * 0.16 * P["G"] + V(-s * 0.012, 0, 0)


# ------------------------------------------------------------------ helmet frame and visor
def helmet_frame(P):
    r = (0.263 * P["HX"], 0.278 * P["HY"], 0.290 * P["HZ"])
    return V(0, 1.420 + r[1], 0.014), r


# visor outline in the unit sphere of the helmet, seen from the front: half width, middle height, arch above, bowl below
VISOR_A, VISOR_C, VISOR_TOP, VISOR_LOW = 0.875, -0.165, 0.50, 0.60


def outline(angle):
    """Visor rim at `angle` (0 = the miner's right, 90 up): (theta, phi) = direction round the look axis and away from it."""
    a = math.radians(angle)
    c, s = math.cos(a), math.sin(a)
    e = 2.9 if s > 0 else 2.35
    x = VISOR_A * math.copysign(abs(c) ** (2 / e), c)
    y = VISOR_C + (VISOR_TOP if s > 0 else VISOR_LOW) * math.copysign(abs(s) ** (2 / e), s)
    return math.atan2(y, x), math.asin(min(0.999, math.hypot(x, y)))


def full(d, e=2.16):
    """Unit direction -> point of the helmet: a little fuller than an ellipsoid, the lower front pushed forward so the
    visor stands upright instead of curving back to the chin."""
    p = d * (abs(d.x) ** e + abs(d.y) ** e + abs(d.z) ** e) ** (-1 / e)
    if d.z > 0 and d.y < 0:
        p.z *= 1 + 0.50 * (-d.y) ** 1.6
    return p


def helmet_point(P, theta, phi, scale=1.0):
    c, r = helmet_frame(P)
    d = full(V(math.sin(phi) * math.cos(theta), math.sin(phi) * math.sin(theta), math.cos(phi)))
    return c + V(r[0] * d.x, r[1] * d.y, r[2] * d.z) * scale


def rim_point(P, angle, out, scale):
    """Point `out` radians outside the visor rim (negative = inside), at `scale` of the helmet ellipsoid."""
    theta, phi = outline(angle)
    return helmet_point(P, theta, phi + out, scale)


def visor_point(P, s, t):
    """s, t in [-1, 1] squeezed into the outline: the visor bulges in the middle and lies deep at its rim."""
    c, r = helmet_frame(P)
    x = VISOR_A * s
    y = VISOR_C + (VISOR_TOP if t > 0 else VISOR_LOW) * t
    z = math.sqrt(max(0.0, 1 - x * x - y * y))
    edge = max(abs(s), abs(t)) ** 2.4
    k = lerp(1.015, 0.935, edge)
    d = full(V(x, y, z).normalized())
    return c + V(r[0] * d.x, r[1] * d.y, r[2] * d.z) * k


def face_rect(P):
    """UV rectangle of the 16 x 10 display on the visor (u across, v up); square pixels seen from the front."""
    _, r = helmet_frame(P)
    width, height = 2 * VISOR_A * r[0], (VISOR_TOP + VISOR_LOW) * r[1]
    u_span = 0.94
    v_span = u_span * width / 16 * 10 / height
    if v_span > 0.86:
        u_span *= 0.86 / v_span
        v_span = 0.86
    u0, v0 = 0.5 - u_span / 2, 0.5 - v_span / 2 + 0.005
    return round(u0, 4), round(v0, 4), round(u0 + u_span, 4), round(v0 + v_span, 4)


def squeezed_grid(cols, rows):
    """(s, t) in [-1, 1]^2 pressed into the visor outline."""
    out = []
    for r in range(rows):
        t = -1 + 2 * r / (rows - 1)
        line = []
        for c in range(cols):
            s = -1 + 2 * c / (cols - 1)
            m = max(abs(s), abs(t))
            if m < 1e-6:
                line.append((0.0, 0.0))
                continue
            e = 2.9 if t > 0 else 2.35
            a = math.atan2(t, s)
            ca, sa = abs(math.cos(a)), abs(math.sin(a))
            k = (ca ** e + sa ** e) ** (-1 / e) * max(ca, sa)
            line.append((s * k, t * k))
        out.append(line)
    return out


# ------------------------------------------------------------------ torso
class Torso:
    """Superellipse sections (y, w, d, cz); points and normals on the surface for straps and plates."""
    E = 2.7
    EGG = 0.34  # (broad miners more) how much the chest narrows towards the front: deep in profile, room for the forearms

    def egg(self, x, y, z):
        """Narrow a section point towards the front (from the waist up)."""
        w, d, cz = self.sec(y)
        front = max(0.0, (z - cz) / (d / 2))
        return x * (1 - self.egg_k * min(1.0, max(0.0, (y - 1.03) / 0.10)) * front ** 1.5)


    def __init__(self, P):
        W, D = P["W"], P["D"]
        self.egg_k = self.EGG + 0.6 * max(0.0, W - 1)
        self.keys = [(y, w * W, d * D, cz * D) for y, w, d, cz in (
            (0.965, 0.338, 0.292, 0.024), (1.045, 0.328, 0.286, 0.024), (1.12, 0.360, 0.322, 0.032),
            (1.205, 0.418, 0.356, 0.042), (1.30, 0.428, 0.348, 0.038), (1.375, 0.355, 0.290, 0.016), (1.425, 0.25, 0.225, -0.004))]

    def sec(self, y):
        k = self.keys
        y = max(k[0][0], min(k[-1][0], y))
        for a, b in zip(k, k[1:]):
            if y <= b[0]:
                t = (y - a[0]) / (b[0] - a[0])
                return tuple(lerp(a[i], b[i], t) for i in (1, 2, 3))

    def at(self, yaw, y, lift=0.0):
        """Point at `yaw` degrees from the front (positive = the miner's right)."""
        w, d, cz = self.sec(y)
        c, s = math.sin(math.radians(yaw)), math.cos(math.radians(yaw))
        e = 2 / self.E
        p = V(w / 2 * math.copysign(abs(c) ** e, c), y, cz + d / 2 * math.copysign(abs(s) ** e, s))
        p.x = self.egg(*p)
        return p + self.normal(yaw, y) * lift if lift else p

    def normal(self, yaw, y):
        a = self.at(yaw + 2, y) - self.at(yaw - 2, y)
        b = self.at(yaw, y + 0.02) - self.at(yaw, y - 0.02)
        n = b.cross(a) if b.cross(a).dot(V(math.sin(math.radians(yaw)), 0, math.cos(math.radians(yaw)))) > 0 else a.cross(b)
        return n.normalized()

    def front(self, x, y):
        """Yaw whose surface point has this x (front half)."""
        lo, hi = 0.0, 80.0
        for _ in range(24):
            mid = (lo + hi) / 2
            lo, hi = (mid, hi) if self.at(mid, y).x < abs(x) else (lo, mid)
        return math.copysign(lo, x)


def facing(origin, normal, up=(0, 1, 0)):
    """Frame of a plate: local x across, y up, z = the way it faces."""
    z = Vector(normal).normalized()
    y = Vector(up)
    y = (y - z * y.dot(z)).normalized()
    m = Matrix((y.cross(z), y, z)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


# ------------------------------------------------------------------ the builder
def build(m, P, J):
    build_trunk(m, P)
    build_pelvis(m, P)
    build_helmet(m, P)
    for side, s in (("L", -1), ("R", 1)):
        build_arm(m, P, J, side, s)
        build_leg(m, P, J, side, s)
    build_pack(m, P)
    return m


def rivets(m, frame, spots, bone, size=0.011):
    """Small dark sunk marks on plates (finest level only)."""
    if m.lod:
        return
    for x, y, z in spots:
        h = size / 2
        m.add(([(x - h, y - h * 0.8, z + 0.0008), (x + h, y - h * 0.8, z + 0.0008), (x + h * 0.8, y + h * 0.8, z + 0.0008),
                (x - h * 0.8, y + h * 0.8, z + 0.0008)], [(0, 1, 2, 3)]), "cream_dark", bone, frame, shade=C.FLAT,
              facing=frame.to_3x3() @ V(0, 0, 1))


def build_trunk(m, P):
    W, D = P["W"], P["D"]
    T = Torso(P)

    def trunk(p):
        if p.y < 1.10:
            return blend("Hips", "Spine", 0.96, 1.07)(p)
        return blend("Spine", "Chest", 1.12, 1.26)(p)

    # --- chest: suit colour, dark column in front, dark flanks and back
    def paint(p, n):
        if n.y > 0.9:
            return "strap_dark"
        yaw = abs(math.degrees(math.atan2(n.x, n.z)))
        if yaw < 14:
            return "strap" if p.y < 1.28 else None
        if yaw > 80:
            return "strap"
        return None

    verts, faces = C.loft([(y, w, d, T.E, 0, cz) for y, w, d, cz in T.keys], m.seg(12, 6))
    m.add(([(T.egg(*v), v[1], v[2]) for v in verts], faces), "suit", trunk, paint=paint, bevel=0.005, angle=20,
           recess=({"strap"}, 0.004))
    # --- neck: dark roll collar and bellows up into the helmet
    neck = blend("Neck", "Head", 1.46, 1.54)

    def collar(p):
        return blend("Chest", "Neck", 1.40, 1.46)(p) if p.y < 1.46 else neck(p)

    m.loft([(1.385, 0.275, 0.25, 2.3, 0, -0.012), (1.415, 0.285, 0.26, 2.3, 0, -0.012), (1.445, 0.25, 0.235, 2.3, 0, -0.012),
            (1.50, 0.235, 0.225, 2.2, 0, -0.012), (1.56, 0.22, 0.21, 2.2, 0, -0.01)], 12, "strap_dark", collar, bevel=0.006,
           cap0=None, cap1=None)

    # --- harness: straps from the chest plate over the shoulders to the pack, a second loop round the flank
    for s in (-1, 1):
        path = [(0.098, 1.285, 0.208), (0.120, 1.345, 0.190), (0.140, 1.397, 0.140), (0.152, 1.428, 0.060), (0.154, 1.430, -0.02),
                (0.152, 1.415, -0.085), (0.150, 1.36, -0.125), (0.148, 1.27, -0.138)]
        pts = [V(s * x * W, y, z * D) for x, y, z in path]
        nrm = [(p - V(p.x * 0.55, 1.29, 0)).normalized() for p in pts]
        m.ribbon(pts, nrm, 0.064 * W, 0.016, "strap", "Chest", sink=0.03)
        # cream pad riding on the strap
        i0, i1 = 2, 6
        pad = [p + n * 0.012 for p, n in zip(pts[i0:i1], nrm[i0:i1])]
        m.ribbon(pad, nrm[i0:i1], 0.074 * W, 0.020, "cream", "Chest")
        if m.lod == 2:
            continue
        loop = [(33, 1.335), (44, 1.27), (54, 1.20), (66, 1.14), (84, 1.09), (112, 1.075)]
        m.ribbon([T.at(s * a, y) for a, y in loop], [T.normal(s * a, y) for a, y in loop], 0.046 * W, 0.010, "strap_dark", trunk)

    # --- chest plate with two lugs that hold the straps
    front = T.at(0, 1.245)
    if P["chest"] == "plate":
        f = facing(front + V(0, -0.03, -0.004), V(0, 0.02, 1))
        w, h, t = 0.226 * W, 0.182, 0.042
        m.slab([(x, y) for x, y in C.cut_corners(w, h, 0.042)], t, "cream", "Chest", f, 0.013)
        rivets(m, f, [(x * w * 0.34, h * 0.31, t) for x in (-1, 1)], "Chest", 0.016)
        lug_x, lug_y = 0.098, 1.300
    else:
        f = facing(front + V(0, 0.002, -0.004), V(0, 0.02, 1))
        w, h = 0.184 * W, 0.100
        m.slab([(w * 0.36, -h / 2), (w / 2, -h * 0.1), (w / 2, h / 2), (-w / 2, h / 2), (-w / 2, -h * 0.1), (-w * 0.36, -h / 2)],
               0.040, "cream", "Chest", f, 0.007)
        lug_x, lug_y = 0.116, 1.274
    for s in (-1, 1):
        yaw = T.front(s * lug_x * W, lug_y)
        f = facing(T.at(yaw, lug_y) - T.normal(yaw, lug_y) * 0.004, T.normal(yaw, lug_y)) @ Matrix.Rotation(-s * 0.32, 4, 'Z')
        m.slab(C.cut_corners(0.084 * min(W, 1.05), 0.056, 0.012), 0.030, "cream", "Chest", f, 0.005)

    # --- belt with buckle and pouches
    bw, bd, bz = T.sec(0.99)
    m.loft([(0.945, bw + 0.026, bd + 0.034, 2.9, 0, bz), (0.952, bw + 0.038, bd + 0.046, 2.9, 0, bz),
            (1.022, bw + 0.038, bd + 0.046, 2.9, 0, bz), (1.030, bw + 0.026, bd + 0.034, 2.9, 0, bz)], 12, "strap", "Hips")
    zf = bz + bd / 2 + 0.020
    f = facing(V(0, 0.988, zf - 0.006), V(0, 0, 1))
    m.slab(C.cut_corners(0.132 * W, 0.098, 0.014), 0.034, "cream", "Hips", f, 0.010)
    if m.lod == 0:
        for s in (-1, 1):
            m.add(C.cbox(0.006, 0.05, 0.004, 0, corners=False), "cream_dark", "Hips", f @ Matrix.Translation(V(s * 0.043 * W, 0, 0.034)))
    for s in (-1, 1):
        x = s * 0.164 * W
        k = lerp(1, W, 0.5)
        f = facing(V(x, 0.960, bz + bd * 0.37), V(s * 0.38, 0, 1))
        m.cbox((0.098 * k, 0.150, 0.084), "strap", "Hips", f @ Matrix.Translation(V(0, -0.012, 0.0)), c=0.012)
        if m.lod < 2:
            m.cbox((0.108 * k, 0.060, 0.098), "strap_dark", "Hips", f @ Matrix.Translation(V(0, 0.046, 0.002)), c=0.012)
        if m.lod == 0:
            m.cbox((0.030, 0.030, 0.012), "strap_dark", "Hips", f @ Matrix.Translation(V(0, 0.010, 0.051)), c=0.0, corners=False)
    if m.lod == 2:
        return
    # small cream clip beside the left pouch
    f = facing(V(-0.118 * W, 1.004, bz + bd / 2 + 0.008), V(-0.25, 0, 1))
    m.cbox((0.034 * W, 0.05, 0.03), "cream", "Hips", f, c=0.007)


def build_pelvis(m, P):
    """Dark seat between the two trouser legs: closes the crotch from below."""
    W, D = P["W"], P["D"]
    m.loft([(0.735, 0.045 * W, 0.140 * D, 2.4, 0, 0.012), (0.775, 0.110 * W, 0.240 * D, 2.4, 0, 0.016), (0.85, 0.185 * W, 0.300 * D, 2.6, 0, 0.020),
            (0.97, 0.200 * W, 0.308 * D, 2.6, 0, 0.022)], 8, "strap", "Hips", cap1=None)


def build_leg(m, P, J, side, s):
    W, D, L = P["W"], P["D"], P["L"]
    hip, knee = J["UpperLeg_" + side]
    _, ankle = J["LowerLeg_" + side]
    up, low = "UpperLeg_" + side, "LowerLeg_" + side
    thigh = blend(up, "Hips", 0.71, 0.90)
    # thigh thickness follows L, the hip end the torso width
    hw = lerp(L, W, 0.75)

    def cx(y):
        return lerp(knee.x, hip.x, (y - knee.y) / (hip.y - knee.y))

    # --- trousers: from under the belt to above the knee; dark crotch wedge inside, dark seat, dark holster patch
    kl = lerp(L, D, 0.5)
    rings = [(1.000, 0.174 * W, 0.296 * D, 2.5, s * 0.080 * W, 0.022),
             (0.900, 0.208 * W, 0.322 * D, 2.5, s * 0.103 * W, 0.022),
             (0.800, 0.216 * hw, 0.324 * D, 2.4, cx(0.80), 0.022),
             (0.738, 0.212 * hw, 0.312 * D, 2.4, cx(0.738), 0.024),
             (0.728, 0.234 * hw, 0.338 * D, 2.4, cx(0.728), 0.025),
             (0.650, 0.234 * L, 0.332 * kl, 2.4, cx(0.65), 0.024),
             (0.566, 0.200 * L, 0.276 * kl, 2.4, cx(0.57), 0.020),
             (0.552, 0.172 * L, 0.240 * kl, 2.4, cx(0.56), 0.020)]

    def paint(p, n):
        if n.y < -0.8 and p.y < 0.60:
            return "strap_dark"
        mid = rings[-1]
        for a, c in zip(rings, rings[1:]):
            if p.y >= c[0]:
                t = (p.y - c[0]) / (a[0] - c[0])
                mid = [lerp(c[i], a[i], t) for i in range(6)]
                break
        # 0 front, 90 outside, -90 inside, measured on the unit section
        yaw = math.degrees(math.atan2((p.x - mid[4]) * s / mid[1], (p.z - mid[5]) / mid[2]))
        if p.y > 0.655 and (yaw < -12 or yaw > 168):
            return "strap"
        if p.y > 0.80 and 50 < yaw < 130:
            return "strap"
        return None

    m.loft(rings if m.lod < 2 else [rings[0], rings[2], rings[4], rings[5], rings[7]], 10 if m.lod < 2 else 12, "suit", thigh, paint=paint, bevel=0.005, angle=11, recess=({"strap"}, 0.004), cap0=None)

    # --- knee: dark sleeve over both bones with a ball inside
    down = (ankle - knee).normalized()
    bend = along(up, low, knee, (down + (knee - hip).normalized()), -0.055, 0.055)
    kd = lerp(L, D, 0.3)
    m.limb(V(cx(0.63), 0.63, 0.014), knee + down * 0.12,
           [(0, 0.080 * L, 0.110 * kd), (0.30, 0.083 * L, 0.113 * kd), (0.42, 0.080 * L, 0.109 * kd), (0.52, 0.082 * L, 0.112 * kd),
            (0.62, 0.080 * L, 0.109 * kd), (0.74, 0.083 * L, 0.110 * kd), (1, 0.078 * L, 0.104 * kd)], "strap", bend, n=8,
           cap0=None, cap1=None)
    if m.lod < 2:
        m.dome((0.077 * L, 0.090, 0.104 * kd), "strap", low, trs(knee), n=8, rings=4)

    # --- shin: narrow under the knee, flared low, tucked in above the boot
    def at(y):
        return knee + (ankle - knee) * ((knee.y - y) / (knee.y - ankle.y))

    shin = []
    for y, w, d, dz in ((0.303, 0.170, 0.210, 0.0), (0.326, 0.240, 0.300, -0.010), (0.396, 0.262, 0.330, -0.014),
                        (0.476, 0.212, 0.268, -0.004), (0.493, 0.180, 0.228, -0.002)):
        c = at(y)
        shin.append((y, w * L, d * kd, 2.6, c.x + s * 0.004, c.z + dz))
    m.loft(shin, 8, "suit", low, bevel=0.006)

    # --- knee pad: dark carrier and the cut-corner cream plate
    f = facing(knee + V(s * 0.002, 0.010, 0.066 * kd), V(s * 0.05, -0.12, 1))
    kw, kh = 0.182 * L, 0.188 * lerp(1, L, 0.45)
    if m.lod < 2:
        m.slab(C.cut_corners(kw + 0.024, kh + 0.024, 0.048 * L), 0.052, "strap_dark", low, f, 0.010)
    plate_f = f @ Matrix.Translation(V(0, 0, 0.026))
    out = C.cut_corners(kw, kh, 0.042 * L)
    m.add(C.skin([[(x, y, 0) for x, y in out], [(x, y, 0.058) for x, y in out], [(x * 0.80, y * 0.82, 0.096) for x, y in out]],
                 cap0=True, cap1=True), "cream", low, plate_f, bevel=0.004)
    rivets(m, plate_f, [(a * kw * 0.27, b * kh * 0.29, 0.0960) for a in (-1, 1) for b in (-1, 1)], low, 0.012)
    build_boot(m, P, J, side, s)


def foot_outline(P, x, w, zf, zb, sole=False):
    """Closed foot outline (x, z), mirrored about x: toe arc, three cross-sections round the ball, arch, heel arc.
    Every ring uses the same count, so walls and caps get matching cross-sections where the toe bends."""
    b = P["BOOT"]
    ball = BALL_Z * b
    hw = w / 2
    z0, z1 = ball + 0.035, ball - 0.035
    half = [(hw * 0.34, zf), (hw * 0.76, zf - (zf - z0) * 0.24), (hw * 0.98, z0 + (zf - z0) * 0.30), (hw, z0), (hw, ball), (hw * 0.985, z1)]
    if sole:
        half += [(hw * 0.96, ball - 0.075), (hw * 0.955, ball - 0.082), (hw * 0.945, zb + 0.116), (hw * 0.945, zb + 0.109)]
    else:
        half += [(hw * 0.93, (z1 + zb) / 2)]
    half += [(hw * 0.90, zb + 0.045), (hw * 0.66, zb + 0.010), (hw * 0.30, zb)]
    return [(x + a, z) for a, z in half] + [(x - a, z) for a, z in reversed(half)]


def foot_skin(rings):
    """Rings of foot_outline points -> closed skin whose caps are strips of quads from side to side."""
    verts, faces = C.skin(rings)
    n = len(rings[0])
    for first in (0, (len(rings) - 1) * n):
        for k in range(n // 2 - 1):
            faces.append((first + k, first + k + 1, first + n - 2 - k, first + n - 1 - k))
    return verts, faces


def build_boot(m, P, J, side, s):
    """Rounded boot: dark cuff on the shin, soft shaft across the ankle, broad toe, thick notched sole. Shell, sole and
    notches share one weight function: toe bone in front of the ball, foot bone behind it."""
    b = P["BOOT"]
    foot, toe, low = "Foot_" + side, "Toe_" + side, "LowerLeg_" + side
    _, ankle = J["LowerLeg_" + side]
    x = foot_x(P, s)
    ball = BALL_Z * b

    def weights(p):
        if p.y > 0.14:
            t = smooth((p.y - 0.14) / 0.075)
            return {foot: 1 - t, low: t} if 0 < t < 1 else ({low: 1.0} if t >= 1 else {foot: 1.0})
        t = smooth((p.z - (ball - 0.03)) / 0.06)
        return {foot: 1 - t, toe: t} if 0 < t < 1 else ({toe: 1.0} if t >= 1 else {foot: 1.0})

    ax, az = ankle.x, ankle.z
    zb, zf = -0.148 * b, 0.262 * b
    if m.lod == 2:
        # far figure: shaft with cuff, toe block and sole
        mid = (zf + zb) / 2
        for y0, y1, y2, c, sw, sd in ((0.075, 0.150, 0.240, "boot", 0.245, 0.41), (0.0, 0.0, 0.078, "sole", 0.272, 0.46)):
            rows = [(y0, sw * b, sd * b, 8, x, mid), (y2, sw * b, sd * b, 8, x, mid)] if c == "sole" else \
                   [(y0, sw * b, sd * b, 8, x, mid), (y1, 0.235 * b, 0.38 * b, 8, x, mid), (y2, 0.17 * b, 0.19 * b, 8, ax, az)]
            m.loft(rows, 4, c, weights, low=4)
        m.loft([(0.212, 0.206 * b, 0.220 * b, 8, ax, az), (0.306, 0.206 * b, 0.220 * b, 8, ax, az + 0.006)], 4, "strap", low, low=4)
        return

    def ring(y, cx, w, front, back):
        # upper rings keep the point order of the lowest one; their depth is remapped
        pts = foot_outline(P, 0, w * b, zf, zb)
        return [(cx + px, y, lerp(back, front, (pz - zb) / (zf - zb))) for px, pz in pts]

    shell = [ring(0.058, x, 0.240, zf, zb), ring(0.128, x, 0.250, zf + 0.006, zb),
             ring(0.176, x, 0.220, zf - 0.034 * b, zb + 0.002),
             ring(0.195, lerp(x, ax, 0.25), 0.182, 0.150 * b, zb + 0.006),
             ring(0.212, ax, 0.176, az + 0.116 * b, az - 0.116 * b),
             ring(0.240, ax, 0.170, az + 0.100 * b, az - 0.108 * b)]
    if m.lod == 1:
        shell = [shell[0], shell[2], shell[3], shell[5]]
    m.add(foot_skin(shell), "boot", weights, bevel=0.005, angle=28)

    # --- sole: raised lip at toe and heel, arch, dark notches in the tread
    def lip(z):
        t = (z - zb) / (zf - zb)
        return 0.088 if t > 0.80 else 0.070 if t > 0.34 else 0.080

    full = foot_outline(P, x, 0.272 * b, zf + 0.030, zb - 0.020, sole=True)
    inner = foot_outline(P, x, 0.252 * b, zf + 0.018, zb - 0.010, sole=True)
    n = len(full)
    up = [0.030 if min(k, n - 1 - k) in (7, 8) else 0.0 for k in range(n)]   # the two arch points of foot_outline
    rows = [[(px, h, pz) for (px, pz), h in zip(inner, up)], [(px, h + 0.010, pz) for (px, pz), h in zip(full, up)],
            [(px, lip(pz) - 0.010, pz) for px, pz in full], [(px, lip(pz), pz) for px, pz in inner]]
    if m.lod:
        rows = [rows[0], rows[2]]
    m.add(foot_skin(rows), "sole", weights)
    if m.lod == 0:
        cuts = [((full[k][0], full[k][1]), (full[k + 1][0], full[k + 1][1]), t)
                for k, t in ((0, 0.75), (2, 0.6), (4, 0.5), (9, 0.6), (11, 0.7), (len(full) - 2, 0.25), (len(full) - 4, 0.4),
                             (len(full) - 6, 0.5), (len(full) - 11, 0.4), (len(full) - 13, 0.3))]
        for a, c, t in cuts:
            a, c = V(a[0], 0, a[1]), V(c[0], 0, c[1])
            n = (c - a).cross(V(0, 1, 0)).normalized()
            p = a.lerp(c, t)
            if n.dot(p - V(x, 0, 0.05)) < 0:
                n = -n
            m.add(C.cbox(0.010, 0.026, 0.006, 0, corners=False), "boot", weights, facing(p + V(0, 0.023, 0) - n * 0.0018, n))

    # --- cuff with the cream tag
    c = ankle + (J["LowerLeg_" + side][0] - ankle) * 0.26 + V(0, 0, 0.002)
    m.loft([(0.212, 0.188 * b, 0.222 * b, 2.8, c.x, c.z), (0.222, 0.208 * b, 0.244 * b, 2.8, c.x, c.z),
            (0.296, 0.208 * b, 0.244 * b, 2.8, c.x + s * 0.001, c.z + 0.002), (0.306, 0.188 * b, 0.222 * b, 2.8, c.x, c.z)],
           10, "strap", low)
    m.slab(C.cut_corners(0.104 * b, 0.046, 0.009), 0.034, "cream", low, facing(V(c.x, 0.260, c.z + 0.112 * b), V(0, 0, 1)), 0.007)


def build_arm(m, P, J, side, s):
    L = P["L"]
    sh, el = J["UpperArm_" + side]
    _, wr = J["LowerArm_" + side]
    _, hand = J["Hand_" + side]
    up, low = "UpperArm_" + side, "LowerArm_" + side
    d1, d2 = (el - sh).normalized(), (wr - el).normalized()
    a1, a2 = (el - sh).length, (wr - el).length

    # --- arm under the shells: suit colour outside, dark inside and round the elbow
    def paint(p, n):
        t = (p - sh).dot(d1) / a1
        if n.x * s < 0.35 or t > 1.10:
            return "strap"
        return None

    bend = along(up, low, el, d1 + d2, -0.045, 0.045)
    r = 0.068 * L
    pts = [sh + d1 * a1 * 0.25, sh + d1 * a1 * 0.58, sh + d1 * a1 * 0.86, el, el + d2 * a2 * 0.16, el + d2 * a2 * 0.34]
    m.add(C.tube_path(pts, [(2.40 * r, 2.05 * r), (2.40 * r, 2.05 * r), (2.25 * r, 1.95 * r), (2.18 * r, 1.88 * r), (2.25 * r, 1.95 * r), (2.25 * r, 1.95 * r)],
                      m.seg(8), (0, 0, 1)), "suit", bend, paint=paint)
    if m.lod < 2:
        m.dome((0.063 * L, 0.068 * L, 0.073 * L), "strap", low, trs(el), n=8, rings=4)

    # --- shoulder cap: round top, flared sleeve edge
    k = lerp(1, L, 0.35)
    m.limb(sh, el, [(-0.36 * k, 0.042 * L, 0.054 * L), (-0.25 * k, 0.076 * L, 0.096 * L), (-0.02, 0.095 * L, 0.118 * L),
                    (0.565, 0.104 * L, 0.127 * L), (0.61, 0.098 * L, 0.121 * L), (0.62, 0.076 * L, 0.092 * L)],
           "suit", up, n=8, bevel=0.006)
    if P["armor"]:
        # cream shoulder armour: a thick plate draped over the outside of the cap
        out = V(s, 0, 0)
        out = (out - d1 * out.dot(d1)).normalized()
        fwd = V(0, 0, 1)
        fwd = (fwd - d1 * fwd.dot(d1)).normalized()
        prof = [(-1.0, -0.078 * k, 0.062 * L), (-0.45, -0.046 * k, 0.092 * L), (0.1, 0.004, 0.104 * L), (1.0, 0.066 * k, 0.110 * L)]

        def drape(u, v, h):
            for a, c in zip(prof, prof[1:]):
                if v <= c[0]:
                    break
            t = (v - a[0]) / (c[0] - a[0])
            y, rad = lerp(a[1], c[1], t), lerp(a[2], c[2], t) + h
            ang = math.radians(66) * u
            return sh + d1 * y + (out * math.cos(ang) + fwd * math.sin(ang) * 1.24) * rad

        us = [-1, -0.45, 0.45, 1] if m.lod < 2 else [-1, 1]
        vs = [-1, -0.45, 0.1, 1] if m.lod < 2 else [-1, 0.1, 1]
        grid = [[(u, v * (0.80 if abs(u) == 1 and v == 1 else 1)) for u in us] for v in vs]
        nu, nv = len(us), len(vs)
        edge = [(0, i) for i in range(nu)] + [(j, nu - 1) for j in range(1, nv)] + [(nv - 1, i) for i in range(nu - 2, -1, -1)] + \
               [(j, 0) for j in range(nv - 2, 0, -1)]
        verts = [drape(u * 0.93, v * 0.90, 0.024) for line in grid for u, v in line]
        verts += [drape(*grid[j][i], 0.015) for j, i in edge] + [drape(*grid[j][i], -0.012) for j, i in edge]
        faces = [(j * nu + i, j * nu + i + 1, (j + 1) * nu + i + 1, (j + 1) * nu + i) for j in range(nv - 1) for i in range(nu - 1)]
        base, ne = nu * nv, len(edge)
        for q in range(ne):
            q2 = (q + 1) % ne
            a, c = edge[q][0] * nu + edge[q][1], edge[q2][0] * nu + edge[q2][1]
            faces += [(a, c, base + q2, base + q), (base + q, base + q2, base + ne + q2, base + ne + q)]
        m.add((verts, faces), "cream", up, facing=out)
        for i in (0, 2) if m.lod == 0 else ():
            corners = [Vector(verts[2 * nu + i + q]) for q in (0, 1, nu, nu + 1)]
            p = sum(corners, V(0, 0, 0)) / 4
            n = (corners[3] - corners[0]).cross(corners[2] - corners[1]).normalized()
            n = n if n.dot(out) > 0 else -n
            rivets(m, facing(p + n * 0.001, n, d1), [(0, 0, 0)], up, 0.015)

    # --- forearm: thick padded shell, widest below the middle
    m.limb(el, wr, [(-0.04, 0.062 * L, 0.076 * L), (0.04, 0.080 * L, 0.098 * L), (0.42, 0.109 * L, 0.130 * L), (0.82, 0.097 * L, 0.115 * L),
                    (0.88, 0.072 * L, 0.086 * L)], "suit", low, n=8, bevel=0.006)
    # --- cream wrist ring
    k = lerp(1, L, 0.6)
    m.limb(wr - d2 * 0.030, wr + d2 * 0.036, [(0, 0.076 * k, 0.086 * k), (0.16, 0.087 * k, 0.098 * k), (0.84, 0.089 * k, 0.101 * k),
                                              (1, 0.078 * k, 0.090 * k)], "cream", low, n=10, e=2.3)
    build_glove(m, P, wr, hand, s, "Hand_" + side)


def build_glove(m, P, wr, hand, s, bone):
    """Mitten-like work glove: broad palm block, four thick fingers side by side curled towards the body, a stout thumb
    in front. Local frame: y down the hand, z forward, x = -world x (the palm side is local +x * s)."""
    g = 1.10 * P["G"]
    f = frame_y(wr, (hand - wr).normalized(), (0, 0, 1))
    if m.lod == 2:
        m.add(C.tube_path([V(s * px, py, 0) * g for px, py in ((0, 0.01), (0, 0.11), (0.030, 0.235))],
                          [(0.11 * g, 0.10 * g), (0.165 * g, 0.11 * g), (0.13 * g, 0.06 * g)], 4, (0, 0, 1)), "glove", bone, f)
        m.add(C.tube_path([V(s * px, py, pz) * g for px, py, pz in ((0.03, 0.06, 0.06), (0.066, 0.16, 0.08))],
                          [(0.055 * g, 0.05 * g), (0.04 * g, 0.04 * g)], 4, (0, 0, 1)), "glove", bone, f)
        return
    m.loft([(0.010 * g, 0.106 * g, 0.124 * g, 2.6), (0.040 * g, 0.116 * g, 0.142 * g, 2.6), (0.078 * g, 0.126 * g, 0.170 * g, 3.0),
            (0.132 * g, 0.120 * g, 0.174 * g, 3.0), (0.160 * g, 0.092 * g, 0.152 * g, 3.0)], 8, "glove", bone, f, bevel=0.005, low=8)
    spots = (0.061, 0.0205, -0.0205, -0.061) if m.lod == 0 else (0.0,)
    for z in spots:
        long = 1.0 - abs(z) * 1.6
        w = 0.0445 if m.lod == 0 else 0.166
        path = [(-0.018, 0.128, z), (-0.008, 0.148 + 0.028 * long, z * 0.98), (0.032, 0.152 + 0.044 * long, z * 0.94), (0.066, 0.140 + 0.026 * long, z * 0.90)]
        geo = C.tube_path([V(s * px, py, pz) * g for px, py, pz in path],
                          [(w * g, 0.070 * g), (w * g, 0.068 * g), (w * g, 0.060 * g), (w * 0.94 * g, 0.048 * g)], 6 if m.lod == 0 else 4,
                          (0, 0, 1), 3.4, 0.012 * g if m.lod < 2 else None)
        m.add(geo, "glove", bone, f)
    path = [(0.022, 0.050, 0.056), (0.050, 0.100, 0.090), (0.074, 0.148, 0.076)]
    m.add(C.tube_path([V(s * px, py, pz) * g for px, py, pz in path], [(0.060 * g, 0.060 * g), (0.058 * g, 0.056 * g), (0.050 * g, 0.048 * g)],
                      6 if m.lod < 2 else 4, (0, 0, 1), 2.6, 0.016 * g if m.lod < 2 else None), "glove", bone, f)


def build_helmet(m, P):
    c, (rx, ry, rz) = helmet_frame(P)
    lod, head, extras = m.lod, "Head", P["helmet"]
    steps = (26, 18, 12)[lod]

    # --- shell: few broad facets, soft edges, cut open for the visor and along a line rising to the back
    shell = C.dome(1, 1, 1, (16, 12, 8)[lod], (10, 7, 5)[lod])
    shell = [tuple(Vector(full(V(*v))[i] * (rx, ry, rz)[i] for i in range(3))) for v in shell[0]], shell[1]
    if lod == 0:
        shell = C.bevelled(shell, 0.004, 15.0)
    shell = [tuple(V(*v) + c) for v in shell[0]], shell[1]
    opening = C.skin([[rim_point(P, 360 * k / steps, 0.075, q) for k in range(steps)] for q in (0.45, 2.8)], cap0=True, cap1=True)
    slope = trs(V(0, 1.470 - 0.5, 0), (11, 0, 0))
    base = C.transform(C.cbox(1.2, 1.0, 1.2, 0, corners=False), slope)
    shell = C.cut(C.cut(shell, opening), base)
    m.add(shell, "suit", head, paint=lambda p, n: "strap_dark" if n.y < -0.9 and p.y < 1.62 else None,
          shade=C.SOFT if lod == 0 else C.FLAT)

    # --- deep-set visor
    ns, nt = ((12, 10), (8, 7), (6, 5))[lod]
    grid = squeezed_grid(ns, nt)
    verts = [tuple(visor_point(P, a, t)) for line in grid for a, t in line]
    # u runs from the miner's right (+x, the viewer's left) to its left: the face reads like a picture
    low, high = VISOR_LOW / (VISOR_LOW + VISOR_TOP), VISOR_TOP / (VISOR_LOW + VISOR_TOP)
    uvs = [((1 - a) / 2, low + t * (high if t > 0 else low)) for line in grid for a, t in line]
    faces = [(r * ns + k, r * ns + k + 1, (r + 1) * ns + k + 1, (r + 1) * ns + k) for r in range(nt - 1) for k in range(ns - 1)]
    m.add((verts, faces), "visor", head, slot="PH_visor", shade=C.SMOOTH, uv=lambda i, p: uvs[i], facing=(0, 0, 1))

    # --- thick shell rim round the visor: dark seal inside, suit colour outside
    def band(a0, a1, count, profile, color, closed=False, **kw):
        rows = []
        for k in range(count if closed else count + 1):
            a = lerp(a0, a1, k / count)
            rows.append([rim_point(P, a, out, q) for out, q in profile])
        return m.add(C.skin(rows, wrap_row=closed, wrap_col=not closed, cap0=not closed, cap1=not closed), color, head, **kw)

    rim = [(-0.015, 0.915), (0.012, 0.965), (0.012, 1.030), (0.034, 1.050), (0.120, 1.045), (0.150, 0.985)]
    if lod:
        rim = [(-0.015, 0.915), (0.020, 1.040), (0.120, 1.045), (0.150, 0.985)]
    if lod == 2:
        rim = [(-0.015, 0.93), (0.030, 1.045), (0.150, 0.985)]
    band(0, 360, steps, rim[1:] if lod == 0 else rim, "suit", closed=True, facing=(0, 0, 1))
    if lod == 0:
        band(0, 360, steps, rim[:2], "visor_rim", closed=True, facing=(0, 0, 1))

    # --- cream brow over the visor down to the ears, cream chin guard
    def bar(t0, t1, q):
        return [(t0, 0.99), (t0, q - 0.015), (t0 + 0.02, q), (t1 - 0.02, q), (t1, q - 0.015), (t1, 0.97)] if lod == 0 else \
               [(t0, 0.99), (t0, q), (t1, q), (t1, 0.97)]
    band(-6, 186, (12, 9, 7)[lod], bar(0.004, 0.185, 1.085), "cream")
    band(247, 293, (4, 4, 2)[lod], bar(0.000, 0.270, 1.078), "cream")

    # --- ears
    for s in (-1, 1):
        o = V(s * rx * 0.93, 1.655 * lerp(1, P["HY"], 0.25), -0.022)
        if s > 0 and "comm" in extras:
            build_comm(m, P, o)
            continue
        ax = V(s, 0, 0)
        if lod < 2:
            m.disc([(0, 0.108), (0.026, 0.108)], 12, "strap_dark", head, o, ax)
        m.disc([(0.018, 0.097), (0.048, 0.099), (0.068, 0.082), (0.078, 0.050)] if lod == 0 else [(0.020, 0.097), (0.066, 0.086)], 12, "cream", head, o, ax)

    # --- crown: cream stripe on a dark bed, or the lamp with its strap
    def crown(e0, e1, count, width, lift, thick, color):
        pts, nrm = [], []
        for k in range(count + 1):
            a = math.radians(lerp(e0, e1, k / count))
            d = full(V(0, math.sin(a), math.cos(a)))
            n = V(0, math.sin(a) / ry, math.cos(a) / rz).normalized()
            pts.append(c + V(0, ry * d.y, rz * d.z) + n * lift)
            nrm.append(n)
        m.ribbon(pts, nrm, width, thick, color, head, sink=0.03)

    count = (10, 8, 6)[lod]
    if "stripe" in extras:
        if lod < 2:
            crown(36, 140, count, 0.158, 0.0, 0.014, "strap_dark")
        crown(27, 136, count, 0.112, 0.006, 0.026, "cream")
    if "lamp" in extras:
        crown(34, 122, count, 0.126, 0.0, 0.016, "strap_dark")
        o = c + V(0, 0.209, 0.140)
        ax = V(0, 0.10, 1).normalized()
        m.disc([(0, 0.066), (0.050, 0.068), (0.056, 0.081), (0.112, 0.081), (0.122, 0.074)] if lod < 2 else [(0, 0.062), (0.124, 0.076)],
               14, "strap_dark", head, o, ax)
        m.disc([(0.118, 0.056), (0.132, 0.050), (0.138, 0.030)] if lod < 2 else [(0.118, 0.056), (0.134, 0.046)], 14, "lamp", head, o, ax,
               slot="PH_glow_lamp")
    if "filter" in extras:
        f = facing(c + V(0, -0.211 * P["HY"], 0.230 * P["HZ"]), V(0, -0.16, 1))
        m.slab(C.cut_corners(0.172, 0.122, 0.034), 0.098, "cream", head, f, 0.012)
        for k in range(4 if lod < 2 else 0):
            m.add(C.cbox(0.014, 0.066, 0.006, 0, corners=False), "strap_dark", head,
                  f @ Matrix.Translation(V(lerp(-0.045, 0.045, k / 3), 0, 0.099)))


def build_comm(m, P, o):
    """Radio box on the right ear: dark bed, cream octagon, dark display with two cyan bars (side and front)."""
    head = "Head"
    f = facing(o, V(1, 0, 0))
    m.slab(C.cut_corners(0.196, 0.206, 0.052), 0.030, "strap_dark", head, f, 0.008)
    m.slab(C.cut_corners(0.158, 0.170, 0.042), 0.084, "cream", head, f @ Matrix.Translation(V(0, 0, 0.012)), 0.014)
    m.slab(C.cut_corners(0.116, 0.124, 0.030), 0.040, "strap_dark", head, f @ Matrix.Translation(V(0, 0, 0.090)), 0.010)
    for y in (-0.021, 0.021):
        m.add(C.cbox(0.060, 0.020, 0.008, 0, corners=False), "glow_cyan", head, f @ Matrix.Translation(V(0, y, 0.131)), slot="PH_glow_lamp")
        m.add(C.cbox(0.026, 0.020, 0.006, 0, corners=False), "glow_cyan", head, trs(o + V(0.108, y, 0.058)), slot="PH_glow_lamp")


def build_pack(m, P):
    """Compact ore pack: cream caps with big slopes, dark body, windows with the ore, three gauge segments."""
    PW, D = P["PW"], P["D"]
    bone, lod = "BackpackSocket", m.lod
    zf = -0.132 * D                     # rests on the back
    w, dep = 0.462 * PW, 0.300 * lerp(1, PW, 0.5)
    zb = zf - dep
    zc = (zf + zb) / 2
    y0, y1 = 1.108, 1.366               # window opening
    at = lambda px, y, z: trs(V(px, y, z))
    # --- base, caps, lid
    m.cbox((w * 0.88, 0.115, dep * 0.90), "pack", bone, at(0, 0.985, zc + 0.004), c=0.016, bottom=0.050, corner=0.045)
    m.cbox((w, 0.088, dep + 0.012), "cream", bone, at(0, 1.066, zc), c=0.012, corner=0.030)
    m.cbox((w, 0.120, dep + 0.012), "cream", bone, at(0, 1.424, zc), c=0.012, top=0.052, corner=0.030, top_scale=(1.10, 1.24))
    if lod < 2:
        m.cbox((w * 0.66, 0.046, dep * 0.60), "pack", bone, at(0, 1.486, zc), c=0.012, corner=0.024)
    # cream wings beside the shoulders with dark brackets below
    for s in (-1, 1):
        m.cbox((0.100 * PW, 0.104, 0.130), "cream", bone, at(s * (w / 2 + 0.026 * PW), 1.406, zf - 0.078), c=0.012, top=0.026, corner=0.020)
        if lod < 2:
            m.cbox((0.040, 0.150, 0.046), "strap_dark", bone, at(s * (w / 2 + 0.010), 1.300, zf - 0.024), c=0.010)
    # --- dark lining: front wall, floor posts and the gauge panel at the right back corner of each window
    m.cbox((w * 0.94, y1 - y0 + 0.02, 0.05), "frame", bone, at(0, (y0 + y1) / 2, zf - 0.030), c=0.0, corner=0.0, corners=False)
    ym, hh = (y0 + y1) / 2, y1 - y0 + 0.02
    m.add(C.cbox(w - 0.03, 0.006, dep - 0.03, 0, corners=False), "frame", bone, at(0, y0 + 0.004, zc))
    zr = zb + 0.016
    for s in (-1, 1) if lod < 2 else ():
        m.add(C.cbox(0.026, hh, 0.026, 0, corners=False), "frame", bone, at(s * (w / 2 - 0.026), ym, zr + 0.010))
    # middle wall: whoever looks in from the side sees the ore on his side, not the landscape behind the pack
    if lod < 2:
        m.add(C.cbox(0.006, hh, dep - 0.075, 0, corners=False), "frame", bone, at(-0.045 * PW, ym, zc + 0.008))
    # gauge column fills the back right corner (seen from behind on the right) and, mirrored, the left side face
    col_w, col_d = 0.092 * PW, 0.062
    m.cbox((col_w, hh, col_d), "pack", bone, at(w / 2 - 0.012 - col_w / 2, ym, zr + col_d / 2 - 0.002), c=0.0, corner=0.012)
    m.cbox((0.022, hh, col_d), "pack", bone, at(-w / 2 + 0.022, ym, zr + col_d / 2 + 0.010), c=0.0, corner=0.004)
    seg = 0.050
    for j in range(3):
        y = ym - 0.062 + j * 0.062
        spots = [(V(w / 2 - 0.012 - col_w / 2, y, zr - 0.004), (seg, seg, 0.012)),
                 (V(w / 2 - 0.018, y, zr + col_d / 2), (0.020, seg, 0.042)), (V(-w / 2 + 0.018, y, zr + col_d / 2 + 0.010), (0.020, seg, 0.042))]
        for pos, size in spots:
            side = size[0] < 0.03
            if lod == 2 and side:
                continue
            if lod == 0 and not side:
                f = facing(pos, V(math.copysign(1, pos.x), 0, 0) if side else V(0, 0, -1))
                m.slab(C.cut_corners(seg * 0.94, seg, 0.010), 0.010, "glow_cyan", bone, f, 0.004, slot="PH_pack",
                       uv=lambda i, p, j=j: ((j + 0.5) / 3, 1.0))
            else:
                m.add(C.cbox(*size, 0, corners=False), "glow_cyan", bone, at(*pos), slot="PH_pack", uv=lambda i, p, j=j: ((j + 0.5) / 3, 1.0))
    # --- windows
    gx0, gx1 = -w / 2 + 0.030, w / 2 - 0.016 - col_w
    zg = zb + 0.010
    m.add(([(gx0, y0, zg), (gx1, y0, zg), (gx1, y1, zg), (gx0, y1, zg)], [(0, 1, 2, 3)]), "glass", bone, slot="PH_glass",
          shade=C.SMOOTH, facing=(0, 0, -1))
    for s in (-1, 1):
        gx = s * (w / 2 - 0.012)
        a, b = zf - 0.055, zr + col_d + (0.010 if s < 0 else 0)
        m.add(([(gx, y0, a), (gx, y0, b), (gx, y1, b), (gx, y1, a)], [(0, 1, 2, 3)]), "glass", bone, slot="PH_glass",
              shade=C.SMOOTH, facing=(s, 0, 0))
    # --- twelve ore lumps, lowest first (the pack shader shows lump i when fill > i / 12): the first three make the
    # little heap behind the back window
    r0 = 0.062
    span = (gx1 - gx0)
    cx = (gx0 + gx1) / 2
    back, deep = zb + 0.150, zf - 0.100
    spots = [(-0.24, 0, back), (0.24, 0, back), (0.0, 1, back - 0.004), (-0.05, 0, deep), (0.42, 0.2, deep), (-0.40, 0.5, deep),
             (0.34, 1.1, back + 0.01), (-0.34, 1.15, back + 0.01), (0.10, 1.3, deep), (0.0, 2.1, back + 0.012), (-0.33, 2.2, back + 0.02),
             (0.33, 2.2, back + 0.02)]
    for i, (u, layer, z) in enumerate(spots):
        jit = random.Random(100 + i)
        r = r0 * jit.uniform(0.94, 1.05)
        verts, faces = C.dome(r, r * 0.92, r, (6, 5, 4)[lod], (3, 3, 2)[lod])
        verts = [tuple(V(*v) * jit.uniform(0.90, 1.10)) for v in verts]
        rot = trs(V(cx + u * span, y0 + 0.046 + layer * 0.074, z), (jit.uniform(-30, 30), jit.uniform(0, 360), jit.uniform(-25, 25)))
        m.add((verts, faces), "lump", bone, rot, slot="PH_pack", shade=C.FLAT, uv=lambda k, p, i=i: ((i + 0.5) / 12, 0.0))
