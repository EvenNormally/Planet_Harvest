"""The four miners of Planet Harvest (reference Docs/Art/Referenzen/Referenz_Charaktere.png): one shared body builder,
per-character proportions and equipment. Everything in Unity space (see char_kit.py)."""
import math
import random

from mathutils import Matrix, Vector

import char_kit as C
from char_kit import V, frame_y, hexc, lerp, smooth, trs, PAINTED

# ------------------------------------------------------------------ the four specs
SPECS = {
    "Orange": dict(
        suit=hexc("#E8742A"), suit_dark=hexc("#C85E1C"),
        W=1.0, D=1.0, L=1.0, G=1.0, BOOT=1.0, H=1.0, HH=1.0, PW=1.0,
        shoulder="pad", chest="band", helmet=("lamp",), face="Orange", ARM_OUT=2.0, STYLE="steady"),
    "Blue": dict(
        suit=hexc("#7DA6D2"), suit_dark=hexc("#5E87B5"),
        W=0.9, D=0.93, L=0.9, G=0.95, BOOT=0.95, H=0.97, HH=1.0, PW=0.95,
        shoulder="pad", chest="band", helmet=("stripe", "brow", "comm"), face="Blue", ARM_OUT=5.0, STYLE="light"),
    "Yellow": dict(
        suit=hexc("#F2AE1C"), suit_dark=hexc("#CF8C12"),
        W=1.2, D=1.12, L=1.2, G=1.22, BOOT=1.2, H=1.05, HH=1.0, PW=1.08,
        shoulder="armor", chest="plate", helmet=("stripe", "brow"), face="Yellow", ARM_OUT=7.0, STYLE="heavy"),
    "Green": dict(
        suit=hexc("#7C9A4C"), suit_dark=hexc("#5F7B37"),
        W=0.86, D=0.9, L=0.86, G=0.92, BOOT=0.93, H=0.92, HH=0.96, PW=0.92,
        shoulder="pad", chest="band", helmet=("stripe", "brow", "filter"), face="Green", ARM_OUT=5.0, STYLE="nimble"),
}

# 16 x 10 default faces (top row first). Colours: C cyan, Y yellow, G green.
FACES = {
    "Orange": ["................",
               "................",
               "....##....##....",
               "....##....##....",
               "................",
               "...#........#...",
               "....#......#....",
               ".....######.....",
               "................",
               "................"],
    "Blue": ["................",
             "................",
             "....##..........",
             "....##....####..",
             "................",
             "................",
             ".....#....#.....",
             "......####......",
             "................",
             "................"],
    "Yellow": ["................",
               "...##......##...",
               "....##....##....",
               ".....#....#.....",
               "................",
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


# ------------------------------------------------------------------ body sections (shared, scaled per spec)
class Body:
    """Torso or pelvis as superellipse sections; surface points for straps and plates."""

    def __init__(self, keys, W, D, e=3.0):
        # keys: (y, w, d, cz)
        self.keys = [(y, w * W, d * D, cz) for y, w, d, cz in keys]
        self.e = e

    def sec(self, y):
        k = self.keys
        if y <= k[0][0]:
            return k[0][1:]
        for a, b in zip(k, k[1:]):
            if y <= b[0]:
                t = (y - a[0]) / (b[0] - a[0])
                return tuple(lerp(a[i], b[i], t) for i in (1, 2, 3))
        return k[-1][1:]

    def sections(self):
        return [(y, w, d, self.e, 0.0, cz) for y, w, d, cz in self.keys]

    def surf(self, x, y, side=1, lift=0.0):
        """Point on the front (side 1) or back (-1) surface at (x, y), lifted along the normal."""
        w, d, cz = self.sec(y)
        u = min(0.999, abs(2 * x / w))
        z = cz + side * d / 2 * (1 - u ** self.e) ** (1 / self.e)
        p = Vector((x, y, z))
        if lift:
            p += self.normal(x, y, side) * lift
        return p

    def normal(self, x, y, side=1):
        h = 0.004
        dx = self.surf(x + h, y, side) - self.surf(x - h, y, side)
        dy = self.surf(x, y + h, side) - self.surf(x, y - h, side)
        n = dx.cross(dy) if side > 0 else dy.cross(dx)
        return n.normalized()


def plate(points, normals, out, inn):
    """Thin plate over a grid of surface points (rows of columns): top lifted by `out`, sides down to `inn` below."""
    rows, cols = len(points), len(points[0])
    verts, faces = [], []
    top = [[None] * cols for _ in range(rows)]
    bot = [[None] * cols for _ in range(rows)]
    for r in range(rows):
        for c in range(cols):
            p, n = points[r][c], normals[r][c]
            verts.append(tuple(p + n * out))
            top[r][c] = len(verts) - 1
            verts.append(tuple(p - n * inn))
            bot[r][c] = len(verts) - 1
    for r in range(rows - 1):
        for c in range(cols - 1):
            faces.append((top[r][c], top[r][c + 1], top[r + 1][c + 1], top[r + 1][c]))
    ring = [(0, c) for c in range(cols)] + [(r, cols - 1) for r in range(1, rows)] + \
           [(rows - 1, c) for c in range(cols - 2, -1, -1)] + [(r, 0) for r in range(rows - 2, 0, -1)]
    for i in range(len(ring)):
        a, b = ring[i], ring[(i + 1) % len(ring)]
        faces.append((top[a[0]][a[1]], bot[a[0]][a[1]], bot[b[0]][b[1]], top[b[0]][b[1]]))
    return verts, faces


def rounded_grid(cols, rows, e=5.0):
    """(s, t) in [-1, 1]^2 squeezed into a superellipse outline (rounded rectangle)."""
    out = []
    for r in range(rows):
        t = -1 + 2 * r / (rows - 1)
        line = []
        for c in range(cols):
            s = -1 + 2 * c / (cols - 1)
            rho = max(abs(s), abs(t))
            if rho < 1e-6:
                line.append((0.0, 0.0))
                continue
            a = math.atan2(t, s)
            ca, sa = abs(math.cos(a)), abs(math.sin(a))
            r_sq = 1 / max(ca, sa)
            r_se = (ca ** e + sa ** e) ** (-1 / e)
            k = r_se / r_sq
            line.append((s * k, t * k))
        out.append(line)
    return out


def body_plate(m, body, x0, x1, y0, y1, color, bone, side=1, out=0.012, inn=0.01, cols=4, rows=4, rounded=None):
    cols = max(2, cols if m.lod == 0 else min(cols, 3))
    rows = max(2, rows if m.lod == 0 else min(rows, 3))
    if rounded:
        grid = rounded_grid(max(cols, 5) if m.lod == 0 else 4, max(rows, 4) if m.lod == 0 else 3, rounded)
        pts = [[(lerp(x0, x1, (s + 1) / 2), lerp(y0, y1, (t + 1) / 2)) for s, t in line] for line in grid]
    else:
        pts = [[(lerp(x0, x1, c / (cols - 1)), lerp(y0, y1, r / (rows - 1))) for c in range(cols)] for r in range(rows)]
    P = [[body.surf(x, y, side) for x, y in line] for line in pts]
    N = [[body.normal(x, y, side) for x, y in line] for line in pts]
    return m.add(plate(P, N, out, inn), color, bone)


def blend(a, b, y0, y1):
    """Weight function: bone a below y0, b above y1, smooth in between (Unity y)."""
    def fn(p):
        t = smooth((p.y - y0) / (y1 - y0))
        return {a: 1 - t, b: t} if 0 < t < 1 else ({a: 1.0} if t <= 0 else {b: 1.0})
    return fn


# ------------------------------------------------------------------ joints
def joints(P):
    W, L = P["W"], P["L"]
    j = {}
    hy = 0.80
    j["Root"] = (V(0, 0, 0), V(0, 0.25, 0))
    j["Hips"] = (V(0, hy, 0), V(0, 1.02, 0))
    j["Spine"] = (V(0, 1.02, 0), V(0, 1.20, 0))
    j["Chest"] = (V(0, 1.20, 0), V(0, 1.43, 0))
    j["Neck"] = (V(0, 1.43, 0), V(0, 1.50, 0))
    j["Head"] = (V(0, 1.50, 0), V(0, 1.95, 0))
    top = helmet_frame(P)[0].y + helmet_frame(P)[1][1]
    j["HelmetSocket"] = (V(0, top, 0), V(0, top + 0.08, 0))
    j["BackpackSocket"] = (V(0, 1.22, -0.16 * P["D"]), V(0, 1.22, -0.30 * P["D"]))
    for side, s in (("L", -1), ("R", 1)):
        sh = V(s * 0.218 * W, 1.35, -0.01)
        d1 = V(s * (0.40 + 0.3 * (W - 1)), -1, 0.03).normalized()
        el = sh + d1 * 0.255
        d2 = V(s * (0.33 + 0.3 * (W - 1)), -1, 0.14).normalized()
        wr = el + d2 * 0.19
        hand = wr + d2 * 0.17 * P["G"]
        j["Shoulder_" + side] = (V(s * 0.07, 1.37, -0.01), sh)
        j["UpperArm_" + side] = (sh, el)
        j["LowerArm_" + side] = (el, wr)
        j["Hand_" + side] = (wr, hand)
        # slim builds keep their thighs apart: the leg line never comes closer than a thigh radius plus a gap
        lx = max(0.14 * W, 0.135 * L + 0.014)
        hip = V(s * lx, hy, 0)
        knee = V(s * (lx + 0.005), 0.50, 0.015)
        ankle = V(s * (lx + 0.01), 0.17, 0)
        ball = V(s * (lx + 0.01), 0.05, 0.13 * P["BOOT"])
        tip = V(s * (lx + 0.01), 0.05, 0.27 * P["BOOT"])
        j["UpperLeg_" + side] = (hip, knee)
        j["LowerLeg_" + side] = (knee, ankle)
        j["Foot_" + side] = (ankle, ball)
        j["Toe_" + side] = (ball, tip)
    wr, hand = j["Hand_R"]
    fist = fist_centre(wr, hand, 1, P)
    j["ToolSocket"] = (fist, fist + V(0, 0, 0.08))
    return j


def fist_centre(wr, hand, s, P):
    d = (hand - wr).normalized()
    return wr + d * 0.16 * P["G"] + V(-s * 0.012, 0, 0)


def helmet_frame(P):
    H, HH = P["H"], P["HH"]
    rx, ry, rz = 0.245 * H, 0.268 * H * HH, 0.262 * H
    centre = V(0, 1.445 + ry * 0.93, -0.005)
    return centre, (rx, ry, rz)


def on_helmet(P, yaw, pitch, scale=1.0):
    c, (rx, ry, rz) = helmet_frame(P)
    y, p = math.radians(yaw), math.radians(pitch)
    d = V(math.sin(y) * math.cos(p), math.sin(p), math.cos(y) * math.cos(p))
    point = c + V(rx * d.x, ry * d.y, rz * d.z) * scale
    n = V(d.x / rx, d.y / ry, d.z / rz).normalized()
    return point, n


# visor window in helmet angles
VISOR_YAW, VISOR_PITCH0, VISOR_PITCH1, VISOR_E = 57.0, -38.0, 27.0, 5.0


def visor_point(P, s, t, lift=0.0):
    yaw = s * VISOR_YAW
    pitch = lerp(VISOR_PITCH0, VISOR_PITCH1, (t + 1) / 2)
    bulge = 1.022 + 0.014 * (1 - s * s) * (1 - t * t) + lift
    return on_helmet(P, yaw, pitch, bulge)


def face_rect(P):
    """UV rectangle of the 16 x 10 display on the visor with square pixels (u across, v up)."""
    c, (rx, ry, rz) = helmet_frame(P)
    width = (visor_point(P, 1, 0)[0] - visor_point(P, -1, 0)[0]).length * 1.08  # arc a bit longer than the chord
    height = (visor_point(P, 0, 1)[0] - visor_point(P, 0, -1)[0]).length * 1.02
    v_span = 0.80
    px = height * v_span / 10
    u_span = min(0.86, px * 16 / width)
    u0 = 0.5 - u_span / 2
    v0 = 0.50 - v_span / 2 + 0.02
    return (round(u0, 4), round(v0, 4), round(u0 + u_span, 4), round(v0 + v_span, 4))


# ------------------------------------------------------------------ the builder
def build(m, P, J):
    W, D, L, G, BOOT = P["W"], P["D"], P["L"], P["G"], P["BOOT"]
    lod = m.lod
    rnd = random.Random(7)

    torso = Body([(1.00, 0.41, 0.29, 0.0), (1.10, 0.43, 0.30, 0.005), (1.24, 0.47, 0.33, 0.012),
                  (1.35, 0.48, 0.32, 0.008), (1.44, 0.36, 0.27, 0.0)], W, D, 3.0)
    pelvis = Body([(0.70, 0.27, 0.22, 0.0), (0.76, 0.41, 0.27, 0.0), (0.88, 0.44, 0.30, 0.0),
                   (1.04, 0.43, 0.30, 0.0)], W, D, 2.8)
    trunk = blend("Spine", "Chest", 1.12, 1.30)

    # --- torso and pelvis
    m.loft(torso.sections(), 20, "suit", trunk)
    m.loft(pelvis.sections(), 20, "suit", "Hips", cap0=0.66)
    # dark side panels below the arms
    for s in (-1, 1):
        for side in (1, -1):
            x0, x1 = (0.14 * W, 0.205 * W) if s > 0 else (-0.205 * W, -0.14 * W)
            body_plate(m, torso, x0, x1, 1.04, 1.30, "strap", trunk, side, 0.006, 0.01, 3, 4)
    # centre column front (chest plate down to the crotch) and back
    body_plate(m, torso, -0.055 * W, 0.055 * W, 1.02, 1.27, "strap", trunk, 1, 0.009, 0.01, 3, 4)
    body_plate(m, pelvis, -0.07 * W, 0.07 * W, 0.74, 1.02, "strap", "Hips", 1, 0.009, 0.01, 3, 4)
    body_plate(m, pelvis, -0.09 * W, 0.09 * W, 0.74, 1.02, "strap", "Hips", -1, 0.008, 0.01, 3, 4)
    body_plate(m, torso, -0.12 * W, 0.12 * W, 1.02, 1.36, "strap", trunk, -1, 0.007, 0.01, 3, 4)
    # chest: cream band (normal) or a big reinforced plate (strong build)
    if P["chest"] == "band":
        body_plate(m, torso, -0.155 * W, 0.155 * W, 1.255, 1.335, "cream", "Chest", 1, 0.022, 0.01, 6, 3, rounded=6)
    else:
        body_plate(m, torso, -0.145 * W, 0.145 * W, 1.22, 1.38, "cream", "Chest", 1, 0.028, 0.01, 6, 4, rounded=5)
        body_plate(m, torso, -0.08 * W, 0.08 * W, 1.255, 1.34, "cream_dark", "Chest", 1, 0.04, 0.0, 4, 3, rounded=5)
    # harness straps: from the belt up over the shoulders, down the back to the pack
    for s in (-1, 1):
        pts = []
        for i in range(7):
            t = i / 6
            y = lerp(1.03, 1.36, t)
            x = s * lerp(0.105, 0.125, smooth(t * 1.2)) * W
            pts.append(torso.surf(x, y, 1, 0.013))
        top = torso.surf(s * 0.13 * W, 1.43, 1)
        pts.append(V(s * 0.13 * W, 1.455, top.z * 0.55))
        pts.append(V(s * 0.13 * W, 1.465, -0.02))
        back = torso.surf(s * 0.13 * W, 1.40, -1, 0.013)
        pts.append(V(back.x, 1.44, back.z * 0.6))
        pts.append(back)
        pts.append(torso.surf(s * 0.125 * W, 1.30, -1, 0.013))
        m.strip(pts, 0.072 * W, 0.016, "strap_dark", trunk)
        # cream shoulder pad on the strap
        sp = V(s * 0.19 * W, 1.468, -0.005)
        m.rbox((0.12 * W, 0.042, 0.18 * D), "cream", "Chest", trs(sp + V(0, 0.005, 0), (0, 0, -s * 22)), n=10, e=4)

    # --- belt, buckle, pouches
    bw, bd = pelvis.sec(1.0)[0] + 0.03, pelvis.sec(1.0)[1] + 0.03
    m.loft([(0.965, bw, bd, 2.8), (1.045, bw, bd, 2.8)], 20, "strap", "Hips")
    front = pelvis.surf(0, 1.005, 1)
    m.rbox((0.12 * W, 0.075, 0.04), "cream", "Hips", trs(front + V(0, 0, 0.022)), n=8, e=4)
    m.rbox((0.06 * W, 0.03, 0.02), "cream_dark", "Hips", trs(front + V(0, 0, 0.045)), n=8, e=4)
    for s in (-1, 1):
        for x in (0.105, 0.17):
            p = pelvis.surf(s * x * W, 0.97, 1, 0.035)
            n = pelvis.normal(s * x * W, 0.97, 1)
            yaw = math.degrees(math.atan2(n.x, n.z))
            m.rbox((0.09 * W, 0.13, 0.07), "strap", "Hips", trs(p, (0, yaw, 0)), n=8, e=5)
            m.rbox((0.095 * W, 0.035, 0.075), "strap_dark", "Hips", trs(p + V(0, 0.06, 0), (0, yaw, 0)), n=8, e=5)
            if x > 0.2:
                break

    # --- collar and neck
    m.loft([(1.40, 0.25 * W, 0.24 * D, 2.4), (1.425, 0.29 * W, 0.265 * D, 2.4), (1.46, 0.285 * W, 0.26 * D, 2.4),
            (1.485, 0.25 * W, 0.23 * D, 2.4)], 18, "cream", "Neck")
    m.loft([(1.46, 0.24, 0.22, 2.2), (1.56, 0.22, 0.20, 2.2)], 14, "strap_dark", "Neck")

    # --- helmet
    build_helmet(m, P)

    # --- arms
    for side, s in (("L", -1), ("R", 1)):
        sh, el = J["UpperArm_" + side]
        _, wr = J["LowerArm_" + side]
        _, hand = J["Hand_" + side]
        d1 = (el - sh).normalized()
        d2 = (wr - el).normalized()
        up, low, hb = "UpperArm_" + side, "LowerArm_" + side, "Hand_" + side
        m.dome((0.095 * L, 0.095 * L, 0.095 * L), "suit", up, trs(sh), n=12, rings=6)
        m.limb(sh, el + d1 * 0.02, [(0, 0.085 * L, 0.085 * L), (0.3, 0.092 * L, 0.09 * L), (0.7, 0.088 * L, 0.085 * L),
                                    (1, 0.078 * L, 0.076 * L)], "suit", up, n=10)
        # shoulder pad (strap end) or armour
        if P["shoulder"] == "armor":
            f = frame_y(sh + V(s * 0.02, 0.035, 0), V(s * 0.45, 1, 0))
            m.dome((0.135 * L, 0.095 * L, 0.135 * L), "cream", up, f, n=14, rings=5, lat0=-10, lat1=90)
            m.dome((0.148 * L, 0.055 * L, 0.148 * L), "suit_dark", up, f @ Matrix.Translation(V(0, -0.03, 0)), n=14,
                   rings=3, lat0=-15, lat1=45)
        else:
            f = frame_y(sh + V(s * 0.01, 0.0, 0), V(s * 0.3, 1, 0))
            m.dome((0.112 * L, 0.10 * L, 0.11 * L), "suit", up, f, n=12, rings=5, lat0=-20, lat1=90)
        # elbow joint and forearm
        m.dome((0.07 * L, 0.07 * L, 0.07 * L), "strap", low, trs(el), n=10, rings=5)
        m.tube(el - d1 * 0.028, el + d2 * 0.028, 0.09 * L, 0.09 * L, "strap", low, n=10, forward=(0, 0, 1), e=2.3)
        m.limb(el - d2 * 0.02, wr, [(0, 0.076 * L, 0.074 * L), (0.35, 0.086 * L, 0.083 * L), (1, 0.076 * L, 0.074 * L)],
               "suit", low, n=10)
        # cream cuff at the wrist
        m.tube(wr - d2 * 0.08, wr - d2 * 0.005, 0.094 * L, 0.097 * L, "cream", low, n=12, e=3.0)
        build_glove(m, P, wr, hand, s, hb)

    # --- legs
    for side, s in (("L", -1), ("R", 1)):
        hip, knee = J["UpperLeg_" + side]
        _, ankle = J["LowerLeg_" + side]
        up, low, foot, toe = "UpperLeg_" + side, "LowerLeg_" + side, "Foot_" + side, "Toe_" + side
        dk = (knee - hip).normalized()
        m.limb(hip + V(0, 0.07, 0), knee + dk * 0.035, [(0, 0.122 * L, 0.118 * L), (0.3, 0.13 * L, 0.126 * L), (0.75, 0.122 * L, 0.117 * L),
                                          (1, 0.108 * L, 0.104 * L)], "suit", up, n=12)
        # knee joint, pad, shin; the dark band sits clearly outside both limb ends (no coplanar faces)
        m.dome((0.1 * L, 0.085, 0.1 * L), "strap", low, trs(knee), n=12, rings=5)
        dl = (ankle - knee).normalized()
        m.limb(knee - dk * 0.03, ankle + V(0, 0.12, 0), [(0, 0.104 * L, 0.10 * L), (0.35, 0.114 * L, 0.11 * L), (1, 0.104 * L, 0.10 * L)],
               "suit", low, n=12)
        m.loft([(0, 0.25 * L, 0.245 * L, 2.6), (0.038, 0.25 * L, 0.245 * L, 2.6)], 14, "strap", low,
               frame_y(knee + dl * 0.035, dl))
        kp = knee + V(0, 0.035, 0.097 * L)
        m.rbox((0.2 * L, 0.205 * L, 0.042), "cream", low, trs(kp + V(0, 0, -0.006), (-8, 0, 0)), n=16, e=3.2, rows=3, radius=0.45)
        m.rbox((0.14 * L, 0.145 * L, 0.05), "cream_dark", low, trs(kp + V(0, 0, 0.014), (-8, 0, 0)), n=16, e=3.2, rows=3)
        build_boot(m, P, ankle, s, foot, toe)

    # --- backpack
    build_pack(m, P, rnd)
    return m


def build_glove(m, P, wr, hand, s, bone):
    """Big rounded work glove: flared cuff, soft hand block, four capsule fingers curled a little towards the palm,
    thumb in front. Local frame: y down the hand, z forward, x = -world x (the palm, facing the body, is local +x * s)."""
    g = 1.4 * P["G"]
    d = (hand - wr).normalized()
    f = frame_y(wr, d, (0, 0, 1))
    fwd = (f.to_3x3() @ V(0, 0, 1)).normalized()
    m.loft([(-0.01, 0.15 * g, 0.15 * g, 2.4), (0.045 * g, 0.165 * g, 0.17 * g, 2.4), (0.06 * g, 0.15 * g, 0.16 * g, 2.4)],
           14, "glove_dark", bone, f)
    m.rbox((0.105 * g, 0.12 * g, 0.155 * g), "glove", bone, f @ Matrix.Translation(V(0, 0.112 * g, 0)), n=14, e=2.6,
           rows=3, radius=0.45)
    for k in range(4):
        z = lerp(0.054, -0.054, k / 3) * g
        length = (0.082 - abs(z) * 0.35) * g
        a = V(s * 0.006 * g, 0.150 * g - abs(z) * 0.25, z)
        tip = a + V(s * 0.38, 1.0, 0.0).normalized() * length
        r = 0.0195 * g
        m.limb(f @ a, f @ tip, [(0, r * 1.05, r), (0.55, r * 1.08, r * 1.02), (0.85, r * 0.92, r * 0.88), (1, r * 0.6, r * 0.58)],
               "glove", bone, n=10, e=2.2, forward=fwd, cap0="flat", cap1=length + r * 0.32)
    a, b = V(s * 0.03 * g, 0.075 * g, 0.07 * g), V(s * 0.055 * g, 0.15 * g, 0.09 * g)
    tl = (b - a).length
    r = 0.025 * g
    m.limb(f @ a, f @ b, [(0, r, r), (0.6, r * 1.02, r), (0.9, r * 0.85, r * 0.85), (1, r * 0.58, r * 0.58)],
           "glove", bone, n=10, e=2.2, forward=fwd, cap0="flat", cap1=tl + r * 0.32)
    # knuckle guard on the back of the hand
    m.rbox((0.03 * g, 0.055 * g, 0.13 * g), "glove_dark", bone, f @ Matrix.Translation(V(-s * 0.05 * g, 0.12 * g, 0)),
           n=10, e=2.6, rows=3, radius=0.45)


def build_boot(m, P, ankle, s, foot, toe):
    """One continuous boot shell (shaft, instep and rounded toe in a single loft, so no intersection seams); the toe
    front is weighted to the toe bone. The cuff and strap sit a clear margin outside the shell."""
    BOOT, L = P["BOOT"], P["L"]
    x = ankle.x
    ball_z = 0.13 * BOOT

    def weights(p):
        w = smooth((p.z - (ball_z - 0.03 * BOOT)) / (0.07 * BOOT)) if p.y < 0.15 else 0.0
        return {foot: 1.0 - w, toe: w} if w > 0 else {foot: 1.0}

    m.loft([(0.33, 0.225 * BOOT, 0.235 * BOOT, 2.6, x, -0.005),
            (0.29, 0.23 * BOOT, 0.25 * BOOT, 2.6, x, 0.0),
            (0.24, 0.24 * BOOT, 0.275 * BOOT, 2.9, x, 0.015),
            (0.17, 0.255 * BOOT, 0.33 * BOOT, 3.2, x, 0.045 * BOOT),
            (0.12, 0.262 * BOOT, 0.39 * BOOT, 3.5, x, 0.065 * BOOT),
            (0.085, 0.265 * BOOT, 0.42 * BOOT, 3.7, x, 0.072 * BOOT),
            (0.06, 0.262 * BOOT, 0.42 * BOOT, 3.7, x, 0.072 * BOOT)], 20, "boot", weights)
    # top cuff (dark, a clear margin wider than the shaft) and the cream strap across the front
    m.loft([(0.285, 0.248 * BOOT, 0.268 * BOOT, 2.6, x, -0.001), (0.355, 0.243 * BOOT, 0.255 * BOOT, 2.6, x, -0.006)], 20,
           "strap_dark", foot)
    # strap: an arc round the front half of the shaft, 6 mm proud of it
    ty = (0.255 - 0.24) / (0.29 - 0.24)
    sw, sd = lerp(0.24, 0.23, ty) * BOOT, lerp(0.275, 0.25, ty) * BOOT
    zc2 = lerp(0.015, 0.0, ty)
    arc = []
    for k in range(15):
        t = math.radians(lerp(-104, 104, k / 14))
        cs, sn = math.sin(t), math.cos(t)
        inset = 0.004 if abs(k - 7) == 7 else -0.006
        w2, d2 = sw / 2 - inset, sd / 2 - inset
        sx, sz = math.copysign(abs(cs) ** (2 / 2.9), cs), math.copysign(abs(sn) ** (2 / 2.9), sn)
        arc.append(V(x + w2 * sx, 0.255, zc2 + d2 * sz))
    m.strip(arc, 0.036, 0.012, "sole", foot)
    m.rbox((0.055 * BOOT, 0.045, 0.02), "cream_dark", foot, trs(V(x, 0.255, zc2 + sd / 2 + 0.012)), n=8, e=4)
    # thick tan sole with a darker tread
    m.rbox((0.285 * BOOT, 0.08, 0.46 * BOOT), "sole", foot, trs(V(x, 0.045, 0.075 * BOOT)), n=12, e=4.5)
    m.rbox((0.27 * BOOT, 0.03, 0.44 * BOOT), "cream_dark", foot, trs(V(x, 0.012, 0.075 * BOOT)), n=12, e=4.5)


def build_helmet(m, P):
    c, (rx, ry, rz) = helmet_frame(P)
    lod = m.lod
    head = "Head"
    # shell
    m.dome((rx, ry, rz), "suit", head, trs(c), n=20, rings=10, lat0=-58, lat1=90)
    # chin guard / lower rim in cream
    m.loft([(0, 2 * rx * 0.86, 2 * rz * 0.86, 2.2), (0.05, 2 * rx * 0.9, 2 * rz * 0.9, 2.2)], 20, "cream", head,
           trs(c + V(0, -ry * 0.93, 0.0)))
    # visor
    ns, nt = (16, 12) if lod == 0 else ((12, 8) if lod == 1 else (8, 6))
    grid = rounded_grid(ns, nt, VISOR_E)
    verts, faces, uvs = [], [], []
    for r, line in enumerate(grid):
        for cidx, (s, t) in enumerate(line):
            p, _ = visor_point(P, s, t)
            verts.append(tuple(p))
            # u runs from the miner's right (+x, the viewer's left) to its left: the face reads like a picture
            uvs.append(((1 - s) / 2, (t + 1) / 2))
    for r in range(nt - 1):
        for cidx in range(ns - 1):
            a = r * ns + cidx
            faces.append((a, a + 1, a + ns + 1, a + ns))
    m.add((verts, faces), "visor", head, slot="PH_visor", smooth=True, uv=lambda i, p: uvs[i])
    # dark gasket round the visor
    ring = []
    n = 40 if lod == 0 else 24
    for k in range(n):
        a = 2 * math.pi * k / n
        ca, sa = math.cos(a), math.sin(a)
        r_se = (abs(ca) ** VISOR_E + abs(sa) ** VISOR_E) ** (-1 / VISOR_E)
        s, t = ca * r_se * 1.03, sa * r_se * 1.03
        ring.append(tuple(visor_point(P, max(-1.06, min(1.06, s)), max(-1.06, min(1.06, t)), -0.012)[0]))
    m.add(C.sweep(ring + ring[:1], [(-0.012, -0.012), (0.012, -0.012), (0.012, 0.012), (-0.012, 0.012)], False),
          "visor_rim", head)
    extras = P["helmet"]
    # ear discs
    for s in (-1, 1):
        if s > 0 and "comm" in extras:
            continue
        p, nrm = on_helmet(P, s * 90, -8, 0.985)
        m.tube(p, p + nrm * 0.05, 0.095 * P["H"], 0.09 * P["H"], "cream", head, n=14)
        m.tube(p + nrm * 0.05, p + nrm * 0.06, 0.06 * P["H"], 0.055 * P["H"], "cream_dark", head, n=12)
    if "brow" in extras:
        # cream band above the visor, ear to ear
        pts = [on_helmet(P, a, 27, 1.012)[0] for a in range(-84, 85, 12 if lod == 0 else 21)]
        m.strip(pts, 0.05, 0.022, "cream", head)
    if "stripe" in extras:
        pts = []
        for k in range(15 if lod == 0 else 8):
            a = lerp(28, 200, k / (14 if lod == 0 else 7))
            pa = math.radians(a)
            pts.append(c + V(0, ry * math.sin(pa), rz * math.cos(pa)) * 1.012)
        m.add(C.sweep(pts, [(-0.04, -0.012), (0.04, -0.012), (0.04, 0.012), (-0.04, 0.012)]), "cream", head)
    if "lamp" in extras:
        p, nrm = on_helmet(P, 0, 47, 0.97)
        # cream head band from the lamp down to both ear discs (reference: side view)
        for s in (-1, 1):
            # stays above the visor's corner, then drops into the ear disc
            path = ((9, 46), (20, 45), (32, 43), (45, 40), (57, 35), (66, 28), (74, 18), (80, 8))
            pts = [on_helmet(P, s * a, b, 1.012)[0] for a, b in path]
            m.strip(pts, 0.04, 0.016, "cream", head)
        # dark nub on the crown (reference: back view)
        top, tn = on_helmet(P, 0, 100, 0.985)
        m.tube(top, top + tn * 0.03, 0.04, 0.035, "strap_dark", head, n=10)
        fwd = (nrm + V(0, 0, 0.7)).normalized()
        m.tube(p - fwd * 0.02, p + fwd * 0.06, 0.075, 0.072, "strap_dark", head, n=16)
        m.tube(p + fwd * 0.055, p + fwd * 0.078, 0.082, 0.08, "cream", head, n=16)
        m.tube(p + fwd * 0.075, p + fwd * 0.086, 0.06, 0.055, "lamp", head, n=16, slot="PH_glow_lamp")
    if "comm" in extras:
        p, nrm = on_helmet(P, 88, -6, 0.99)
        f = Matrix((V(0, 0, -1), V(0, 1, 0), V(1, 0, 0))).transposed().to_4x4()
        f.translation = p + V(0.03, 0, 0)
        # chamfered box: octagon prism (x outwards)
        m.loft([(-0.035, 0.16, 0.15, 3.2), (0.04, 0.16, 0.15, 3.2)], 8, "cream", head,
               Matrix.Translation(p + V(0.025, 0, 0)) @ Matrix.Rotation(-math.pi / 2, 4, 'Z'))
        m.loft([(0.04, 0.12, 0.11, 3.2), (0.055, 0.115, 0.105, 3.2)], 8, "strap_dark", head,
               Matrix.Translation(p + V(0.025, 0, 0)) @ Matrix.Rotation(-math.pi / 2, 4, 'Z'))
        for dy in (-0.018, 0.018):
            m.rbox((0.012, 0.016, 0.06), "glow_cyan", head, trs(p + V(0.083, dy, 0)), n=6, e=6, slot="PH_glow_lamp")
    if "filter" in extras:
        p, nrm = on_helmet(P, 0, -42, 1.0)
        f = frame_y(p + nrm * 0.02, V(0, 1, 0.0), nrm)
        m.rbox((0.17, 0.09, 0.07), "cream", head, f, n=10, e=3.4)
        for k in range(4):
            x = lerp(-0.045, 0.045, k / 3)
            m.rbox((0.014, 0.055, 0.02), "strap_dark", head, f @ Matrix.Translation(V(x, 0, 0.033)), n=6, e=4)


def build_pack(m, P, rnd):
    PW, D = P["PW"], P["D"]
    bone = "BackpackSocket"
    W, H, DEP = 0.44 * PW, 0.54, 0.27 * PW
    cy = 1.245
    # front face of the pack rests on the back (torso back surface at the pack's height: d/2 = 0.165 D)
    zf = -0.158 * D
    zb = zf - DEP
    zc = (zf + zb) / 2
    # back plate against the body, cream caps, dark corner pillars
    m.rbox((W - 0.02, H - 0.06, 0.05), "pack", bone, trs(V(0, cy, zf - 0.02)), n=10, e=6)
    for y, h in ((cy + H / 2 - 0.045, 0.09), (cy - H / 2 + 0.045, 0.09)):
        m.rbox((W + 0.03, h, DEP + 0.035), "cream", bone, trs(V(0, y, zc)), n=12, e=5)
        m.rbox((W - 0.04, 0.012, DEP - 0.03), "cream_dark", bone, trs(V(0, y + (h / 2 if y > cy else -h / 2), zc)), n=10, e=6)
    for x in (-1, 1):
        for z in (zf - 0.045, zb + 0.025):
            m.rbox((0.05, H - 0.12, 0.05), "frame", bone, trs(V(x * (W / 2 - 0.025), cy, z)), n=8, e=4)
    # gauge housings: back face (+x side) and both side faces near the back edge
    seg_n, seg_h = 3, 0.05
    span = H - 0.24
    housings = [(V(W / 2 - 0.075, cy, zb + 0.005), "back")] + [(V(x * (W / 2 + 0.002), cy, zb + 0.065), "side")
                                                                 for x in (-1, 1)]
    for pos, kind in housings:
        size = (0.075, span, 0.04) if kind == "back" else (0.04, span, 0.075)
        m.rbox(size, "frame", bone, trs(pos), n=8, e=5)
        for j in range(seg_n):
            y = cy - span / 2 + 0.05 + j * (seg_h + 0.022) + seg_h / 2
            if kind == "back":
                sp, ss = pos + V(0, y - cy, -0.022), (0.042, seg_h, 0.012)
            else:
                sx = 1 if pos.x > 0 else -1
                sp, ss = pos + V(sx * 0.022, y - cy, 0), (0.012, seg_h, 0.042)
            m.rbox(ss, "glow_cyan", bone, trs(sp), n=6, e=6, slot="PH_pack", uv=lambda i, p, j=j: ((j + 0.5) / seg_n, 1.0))
    # windows (glass) on the back and both sides
    gx0, gx1 = -W / 2 + 0.05, W / 2 - 0.115
    gy0, gy1 = cy - H / 2 + 0.09, cy + H / 2 - 0.09
    m.add(([(gx0, gy0, zb + 0.012), (gx1, gy0, zb + 0.012), (gx1, gy1, zb + 0.012), (gx0, gy1, zb + 0.012)], [(0, 1, 2, 3)]),
          "glass", bone, slot="PH_glass", smooth=True)
    for x in (-1, 1):
        gz0, gz1 = zf - 0.07, zb + 0.105
        X = x * (W / 2 - 0.005)
        m.add(([(X, gy0, gz0), (X, gy0, gz1), (X, gy1, gz1), (X, gy1, gz0)], [(0, 1, 2, 3)]),
              "glass", bone, slot="PH_glass", smooth=True)
    # dark interior: front wall and both side walls, so the windows show the ore against a dark lining and nobody
    # looks straight through the pack at the body
    m.rbox((W - 0.06, H - 0.17, 0.02), "frame", bone, trs(V(0, cy, zf - 0.055)), n=8, e=6)
    for x in (-1, 1):
        m.rbox((0.012, H - 0.17, DEP - 0.075), "frame", bone, trs(V(x * (W / 2 - 0.03), cy, zc + 0.005)), n=8, e=6)
    # ore lumps: 12, bottom layer first (the pack shader shows lump i when fill > i / 12)
    lumps = 12
    cols = (-0.085, 0.0, 0.085)
    for i in range(lumps):
        layer, col = divmod(i, 3)
        x = (cols[col] + (0.025 if layer % 2 else -0.02)) * PW - 0.025
        y = gy0 + 0.04 + layer * 0.064
        z = zc + rnd.uniform(-0.03, 0.03) - 0.005
        r = 0.048 * rnd.uniform(0.9, 1.1) * PW
        n = 6 if m.lod == 0 else 5
        verts, faces = C.dome(r, r * 0.85, r, n, 3 if m.lod == 0 else 2)
        jit = random.Random(100 + i)
        verts = [(vx * jit.uniform(0.85, 1.15), vy * jit.uniform(0.8, 1.1), vz * jit.uniform(0.85, 1.15)) for vx, vy, vz in verts]
        rot = trs(V(x, y, z), (jit.uniform(-30, 30), jit.uniform(0, 360), jit.uniform(-25, 25)))
        m.add(C.transform((verts, faces), rot), "lump", bone, slot="PH_pack", smooth=False, uv=lambda k, p, i=i: ((i + 0.5) / lumps, 0.0))
