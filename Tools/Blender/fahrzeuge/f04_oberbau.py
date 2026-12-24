"""f04 bucket wheel excavator · superstructure: deck, boom bearings, tower, bunker, houses, cab, counter jib with ballast."""
import random

from f04_werk import *  # noqa: F401,F403
from f04_werk import (FRONT, K, PLAN, SIDE, V, X, Y, Z, Stift, Vector, add_faces, axis_frame, beacon, bone_frame, joint, ladder, lattice, math, mir, octagon,
                      open_box, railing, rim, span, trs, tube_line, vec)
from f04_fahrwerk import SLEW

HINGE = Vector((0, 6.2, 3.0))               # boom hinge
HUB = Vector((0, 5.4, 16.0))                # wheel hub, 16 m in front of the slew axis (VehicleUpgrades.ExcavatorBoom)
SEAT = Vector((4.58, 6.40, 1.55))           # rider's feet in the cab
CAM = Vector((0, 12.5, -3.0))               # camera pivot of the game
DECK = 3.90                                 # top of the deck
OUTLINE = [(-4.75, -4.55), (-4.25, -5.05), (4.10, -5.05), (4.60, -4.55), (4.60, 1.85), (2.95, 3.50), (-2.95, 3.50), (-4.75, 1.85)]
SLEW_RANGE = 180                            # degrees to either side of straight ahead: a full turn without a stop
PINION_RATIO = 11                           # turns of a slewing pinion per turn of the superstructure (BucketWheelRig.PinionRatio)
PINION_R = 0.27
PINIONS = [(-1.02, 3.10), (1.02, 3.10)]     # slewing drives of the base machine (x, z); stage 1 adds two
PINIONS_1 = [(-2.98, 1.36), (2.98, 1.36)]

COL_X, COL_Z = 2.15, -3.30                  # rear columns
HEAD = Vector((0, 13.90, -0.95))            # middle of the tower head
LEG = (Vector((2.15, 6.75, 2.30)), Vector((1.20, 13.85, -0.62)))       # front legs
BACK = (Vector((2.15, 7.75, -3.30)), Vector((1.20, 13.85, -1.30)))     # rear legs above the columns
LIFT = Vector((0.95, 13.40, -0.20))         # upper pins of the luffing cylinders (right side)
BUNKER = dict(x=1.80, z0=-2.90, z1=1.15, wall=0.13, floor=4.02)
FILL = 1.0                                  # metres the ore rises from empty to full
JIB_Y = 7.75
CAB_X = (3.62, 5.54)
DOOR = Vector((4.03, 6.43, -0.205))         # hinge of the cab door (inner edge of the rear wall)
GLASS_N = Vector((0, -0.2502, 0.9682))      # outward normal of the forward leaning windscreen
FANS = (Vector((-3.265, 6.80, -1.30)), Vector((-3.265, 6.80, -2.55)), Vector((3.24, 6.46, -3.80)))
FAN_R = (0.46, 0.46, 0.44)
DUMP = Vector((0, 4.45, -4.15))             # slewing pivot of the discharge boom
DUMP_END = -8.10


def rim_y(z):
    """Height of the bunker's edge: low in front, where the ore comes in, high at the back."""
    return 5.30 + (BUNKER["z1"] - z) * 0.30


# ====================================================================== deck
def deck(r, ob):
    b, plan, side = Stift(ob), Stift(ob, PLAN), Stift(ob, SIDE)
    b.revolve((0, 0, 0), Y, [(0, 3.06, "graphite"), (2.36, 3.06, "graphite"), (2.42, 3.12, "chrome"), (2.42, 3.30, "graphite"), (2.60, 3.36, "graphite"), (2.60, 3.60, "graphite"), (0, 3.60, "graphite")], 40, 2,
              [(0, 2.99, "graphite"), (2.42, 2.99, "graphite"), (2.42, 3.80, "graphite"), (0, 3.80, "graphite")])
    # girders under the plate
    for x in (-3.55, -1.95, 1.95, 3.55):
        b.box((x, 3.62, -0.75 if abs(x) < 2 else -1.45), (0.20, 0.34, 8.2 if abs(x) < 2 else 6.2), "graphite", bevel=0, lv=1)
    for z in (-4.70, -3.30, 2.55):
        b.box((-0.05, 3.60, z), (8.2 if z < 0 else 6.6, 0.26, 0.18), "graphite", bevel=0, lv=1)
    plan.plate(OUTLINE, 3.74, DECK, "graphite", 0.0, lv=2)
    big = [(x * 1.012 - 0.0009, (z + 0.8) * 1.012 - 0.8) for x, z in OUTLINE]
    rim(b, big, 3.50, 3.955, 0.11, "hull_dark", lv=2, bevel=0.03)
    # floor plates with gaps
    for x0, x1, z0, z1 in ((-4.62, -4.04, -4.40, -1.60), (-4.62, -4.04, -1.52, 1.60), (4.02, 4.48, -4.40, -1.55), (4.02, 4.48, -1.47, 1.55), (-2.35, 2.35, -4.92, -3.62),
                           (-1.75, 1.75, 1.62, 2.68)):
        b.box(((x0 + x1) / 2, 3.92, (z0 + z1) / 2), (x1 - x0, 0.06, z1 - z0), "iron", bevel=0, lv=1)
    # corner light bars, warning stripes in front
    for s, xa in ((-1, 4.75), (1, 4.60)):
        for z in (-3.6, 0.6):
            b.lamp((s * (xa * 1.012), 3.72, z), (1.1, 0.10), "glow_cyan" if z > 0 else "glow_amber", axis="x" if s > 0 else "-x")
    b.stripes((0, 3.72, 3.565), (3.2, 0.26, 0.05), 9)
    # railings: left walk, rear left and right, right walk up to the cab stair
    railing(b, [(-3.10, DECK, -4.92), (-4.20, DECK, -4.92), (-4.64, DECK, -4.48), (-4.64, DECK, -3.1), (-4.64, DECK, -1.7), (-4.64, DECK, -0.52)])
    railing(b, [(-4.64, DECK, 0.52), (-4.64, DECK, 1.80), (-3.72, DECK, 2.72), (-2.98, DECK, 3.42), (-2.60, DECK, 3.42)])
    railing(b, [(2.60, DECK, 3.42), (2.98, DECK, 3.42), (3.72, DECK, 2.63), (4.49, DECK, 1.80), (4.49, DECK, 0.52)])
    railing(b, [(4.49, DECK, -0.52), (4.49, DECK, -1.9), (4.49, DECK, -3.2), (4.49, DECK, -4.50), (4.05, DECK, -4.92), (3.10, DECK, -4.92)])
    for s, xa in ((-1, 4.66), (1, 4.51)):          # short ladders above the landings of the undercarriage
        ladder(b, (s * (xa + 0.13), 3.18, 0), (s * (xa + 0.13), 4.75, 0), 0.52, 5, across=Z)
        for z in (-0.26, 0.26):
            b.box((s * (xa + 0.05), 4.62, z), (0.20, 0.05, 0.04), "safety", bevel=0, lv=0)
            b.box((s * (xa + 0.10), 3.80, z), (0.24, 0.10, 0.12), "iron", bevel=0, lv=0)
    # boom bearings: two castings with the big eye
    for s in (-1, 1):
        w = span(s, 1.93, 2.41)
        side.plate(side.out((1.35, 3.86), (3.38, 3.86), (3.46, 4.7), (1.62, 6.55), (2.5, 6.98), (HINGE.z, HINGE.y, 0.66)), *w, "hull_dark", 0.06, lv=2)
        side.plate([(1.72, 4.15), (3.05, 4.15), (3.05, 4.75), (2.30, 5.65), (1.95, 5.65)], *span(s, 2.38, 2.47), "graphite", 0.0, lv=1)
        side.plate([(1.60, 3.96), (3.20, 3.96), (3.20, 4.10), (1.60, 4.10)], *span(s, 2.35, 2.50), "safety", 0.0, lv=1)
        joint(b, (s * 2.41, HINGE.y, HINGE.z), (s, 0, 0), 0.52, 0.13, "safety", bolts=10)
        for z in (1.62, 3.16):
            b.box((s * 2.17, 3.98, z), (0.80, 0.22, 0.16), "graphite", bevel=0, lv=1)
    b.bar((-1.98, 4.55, 1.95), (1.98, 4.55, 1.95), 0.34, 0.34, "graphite", lv=1)
    for x, z in PINIONS:
        slew_drive(b, x, z, 0.24, 0.62)


def slew_drive(b, x, z, rad, h, big=False):
    """Upright gear motor on the deck; its pinion below is a part of its own (base machine) or drawn with it (stage 1)."""
    c = vec(x, 0, z)
    b.revolve(c, Y, [(0, 3.30, "graphite"), (rad * 0.8, 3.30, "graphite"), (rad * 0.8, 3.80, "graphite"), (rad * 1.35, 3.88, "hull_dark"), (rad * 1.35, 3.97, "hull_dark"), (rad * 1.31, 4.00, "hull_dark"), (rad, 4.00, "hull_dark"),
                     (rad, 4.02 + h * 0.42, "safety"), (rad * 1.12, 4.04 + h * 0.42, "safety"), (rad * 1.12, 4.02 + h * 0.54, "graphite"), (rad * 0.82, 4.06 + h * 0.56, "graphite"), (rad * 0.82, 4.02 + h * 0.92, "graphite"),
                     (rad * 0.5, 4.02 + h, "graphite"), (0, 4.02 + h, "graphite")], 18, 2 if big else 1,
              [(0, 3.80, "graphite"), (rad * 1.2, 3.86, "hull_dark"), (rad, 4.02 + h * 0.5, "safety"), (rad * 0.8, 4.02 + h, "graphite"), (0, 4.02 + h, "graphite")])
    b.bolt_ring(c + vec(0, 4.00, 0), Y, rad * 1.14, 8, 0.028, "iron")


def pinion(p, x, z):
    """Pinion beside the ring gear; its tips run 1 cm clear of the teeth."""
    b, c = Stift(p), vec(x, 0, z)
    n = 9
    if p.tool.lod:
        b.tube(c + vec(0, 3.085, 0), c + vec(0, 3.22, 0), PINION_R * 0.92, "chrome", 12, chamfer=0, lv=1)
        return
    pts = []
    for k in range(n):
        for da, rad in ((-0.32, 0.78), (-0.14, 1.0), (0.14, 1.0), (0.32, 0.78)):
            a = 2 * math.pi * (k + da) / n
            pts.append((x + math.cos(a) * rad * PINION_R, z + math.sin(a) * rad * PINION_R))
    Stift(p, PLAN).plate(pts, 3.085, 3.22, "chrome", 0.0, lv=0)
    b.tube(c + vec(0, 3.20, 0), c + vec(0, 3.32, 0), 0.10, "iron", 8, chamfer=0, open=3, lv=0)


# ====================================================================== tower
def tower(r, h):
    b, side = Stift(h), Stift(h, SIDE)
    for s in (-1, 1):
        a, e = mir(LEG[0], s), mir(LEG[1], s)
        c, d = mir(BACK[0], s), mir(BACK[1], s)
        # shoe on the boom bearing, front leg, rear column, rear leg
        b.loft([[(s * x, 6.52, z) for x, z in ((1.98, 1.66), (2.52, 1.66), (2.52, 2.92), (1.98, 2.92))], [(s * x, 7.42, z) for x, z in ((1.97, 1.62), (2.36, 1.62), (2.36, 2.40), (1.97, 2.40))]],
               "safety", 0.05, lv=2)
        b.bar(a, e, 0.50, 0.36, "hull_dark", up=X, bevel=0.05, lv=2, end=(0.40, 0.32))
        b.box((s * COL_X, 5.85, COL_Z), (0.36, 4.0, 0.44), "hull_dark", bevel=0.05, lv=2)
        b.box((s * COL_X, 4.00, COL_Z), (0.72, 0.24, 0.80), "graphite", bevel=0.04, lv=1)
        b.bolt_ring((s * COL_X, 4.12, COL_Z), Y, 0.42, 4, 0.045, "iron", math.pi / 4)
        b.box((s * COL_X, 7.75, COL_Z), (0.50, 0.62, 0.62), "safety", bevel=0.05, lv=2)
        b.bar(c, d, 0.36, 0.30, "hull_dark", up=X, bevel=0.05, lv=2)
        # sill between shoe and column, side lattice above it
        b.bar((s * COL_X, 7.10, 1.80), (s * COL_X, 7.62, -3.1), 0.32, 0.24, "graphite", up=X, bevel=0.03, lv=2)

        def at(line, y):
            p, q = line
            t = (y - p.y) / (q.y - p.y)
            return p.lerp(q, t)
        levels = (7.45, 9.35, 11.20, 12.80)
        fr = [at((a, e), y) for y in levels]
        bk = [at((c, d), max(y, 7.75)) for y in levels]
        for i in (1, 2, 3):
            b.bar(fr[i], bk[i], 0.22, 0.20, "iron", up=X, lv=2 if i < 3 else 1)
        for i in (0, 1, 2):                 # diagonals end clear of the beams, on the legs themselves
            lo, hi = levels[i] + (0.36 if i else 0.28), levels[i + 1] - 0.36
            p, q = (at((a, e), lo), at((c, d), hi)) if i % 2 == 0 else (at((c, d), lo), at((a, e), hi))
            b.bar(p, q, 0.16 - 0.02 * (i % 2), 0.15, "iron", up=X, lv=1)
        # collars on the legs
        for line, y in (((a, e), 9.35), ((a, e), 11.2), ((c, d), 9.35), ((c, d), 11.2)):
            p, dr = at(line, y), (line[1] - line[0]).normalized()
            f = Stift(h, bone_frame(p, Vector(X).cross(dr).normalized().cross(dr) * -1, Vector(X).cross(dr).normalized(), dr))
            f.box((0, 0, 0), (0.44, 0.56, 0.34) if line[0].z > 0 else (0.40, 0.46, 0.34), "graphite", bevel=0.0, lv=1)
        b.lamp(at((a, e), 8.3) + vec(s * 0.150, 0, 0.02), (0.13, 1.0), "glow_cyan", axis="x" if s > 0 else "-x", rot=(math.degrees(-math.atan2(LEG[0].z - LEG[1].z, LEG[1].y - LEG[0].y)), 0, s * 7.6), lv=1)
        # clevis of the luffing cylinder in front of the head
        p = mir(LIFT, s)
        for e2 in (-1, 1):
            w = span(1, p.x + e2 * 0.20, p.x + e2 * 0.29)
            side.plate(side.out((-0.70, 13.72), (-0.70, 14.0), (-0.35, 14.0), (p.z, p.y, 0.20)), *w, "graphite", 0.0, lv=1)
        b.tube(p - vec(0.36, 0, 0), p + vec(0.36, 0, 0), 0.085, "chrome", 10, chamfer=0, lv=0)
    # cross beams between the side frames
    for line, y, c in ((LEG, 11.20, "iron"), (BACK, 9.35, "iron")):
        p = line[0].lerp(line[1], (y - line[0].y) / (line[1].y - line[0].y))
        b.bar(mir(p, -1), p, 0.18, 0.18, c, lv=1)
    p = LEG[0].lerp(LEG[1], 0.10)
    b.bar(mir(p, -1), p, 0.26, 0.26, "graphite", lv=2)
    b.stripes((0, p.y, p.z + 0.145), (2.6, 0.22, 0.05), 7)
    # head: box beam with sheaves, platform on top
    b.box((0, 13.90, -0.95), (3.10, 0.56, 0.86), "hull_dark", bevel=0.07, lv=2)
    for s in (-1, 1):
        b.box((s * 1.48, 13.88, -0.95), (0.24, 0.66, 1.00), "safety", bevel=0.04, lv=1)
        b.lamp((s * 1.60, 13.90, -0.95), (0.62, 0.16), "glow_cyan", axis="x" if s > 0 else "-x", lv=1)
        b.flood((s * 0.42, 13.62, -0.42), (s * 0.12, -0.62, 1), 0.16, "glow_cyan", lv=1)
        b.box((s * 0.42, 13.72, -0.57), (0.12, 0.24, 0.14), "graphite", bevel=0, lv=0)
    b.lamp((0, 13.95, -1.38), (1.30, 0.16), "glow_red", axis="-z", lv=2)
    b.box((0, 14.21, -1.00), (2.90, 0.08, 1.70), "iron", bevel=0, lv=2)
    railing(b, [(-1.38, 14.25, -0.22), (-1.38, 14.25, -1.78), (0, 14.25, -1.78), (0.72, 14.25, -1.78)], h=0.55)
    railing(b, [(1.38, 14.25, -1.30), (1.38, 14.25, -0.22), (0, 14.25, -0.22), (-1.38, 14.25, -0.22)], h=0.55, posts=False)
    for x, z in ((1.38, -1.30), (1.38, -0.22), (0, -0.22)):
        b.tube((x, 14.20, z), (x, 14.80, z), 0.034, "graphite", 6, chamfer=0, open=1, lv=0)
    # climbing ladder with hoops behind the right rear leg
    u = (BACK[1] - BACK[0]).normalized()
    foot, top = BACK[0] + u * 0.55 + vec(0.0, 0, -0.42), BACK[1] + vec(0.0, 0.55, -0.42)
    ladder(b, foot, top, 0.44, 18)
    out = vec(0, u.z, -u.y).normalized()
    if out.z > 0:
        out = -out
    for k in range(6 if r.lod == 0 else 0):
        p = foot.lerp(top, 0.24 + 0.13 * k)
        tube_line(b, [p + vec(-0.22, 0, 0), p + out * 0.38 + vec(-0.30, 0, 0), p + out * 0.62 + vec(-0.12, 0, 0), p + out * 0.62 + vec(0.12, 0, 0), p + out * 0.38 + vec(0.30, 0, 0), p + vec(0.22, 0, 0)], 0.022, "safety", 0, 5)
    for k in range(4):
        p = foot.lerp(top, 0.06 + 0.29 * k)
        b.bar(p - vec(0.23, 0, 0), p + vec(0.23, 0, 0), 0.07, 0.07, "iron", lv=0)
        b.bar(p, p + vec(0, 0, 0.36), 0.10, 0.045, "iron", lv=0)


# ====================================================================== bunker with the ore level
def bunker(r, h):
    b, side, q = Stift(h), Stift(h, SIDE), BUNKER
    open_box(b, q["x"], q["z0"], q["z1"], 3.86, rim_y, q["wall"], q["floor"], "hull_shade", "graphite_dark")
    # ribs outside, edge beam
    for s in (-1, 1):
        for z in (-2.35, -1.45, -0.55, 0.35):
            b.box((s * (q["x"] + 0.03), (3.88 + rim_y(z) - 0.12) / 2, z), (0.14, rim_y(z) - 0.12 - 3.88, 0.13), "hull_dark", bevel=0, lv=1)
        side.strap([(q["z0"] - 0.05, rim_y(q["z0"] - 0.05) + 0.03), (q["z1"] + 0.05, rim_y(q["z1"] + 0.05) + 0.03)], -0.13, *span(s, q["x"] - 0.16, q["x"] + 0.10), "safety", 0.0, lv=1)
    b.box((0, rim_y(q["z0"]) - 0.02, q["z0"] + 0.065), (3.20, 0.16, 0.22), "safety", bevel=0, lv=1)
    b.box((0, 5.02, q["z0"] - 0.02), (0.13, 2.2, 0.12), "hull_dark", bevel=0, lv=0)
    for x in (-1.2, 1.2):
        b.box((x, 5.10, q["z0"] - 0.02), (0.13, 2.4, 0.12), "hull_dark", bevel=0, lv=1)
    # gauge column on the rear wall: ten marks, the needle is a part
    b.box((0.86, 5.45, q["z0"] - 0.03), (0.34, 1.5, 0.10), "graphite_dark", bevel=0, lv=1)
    for k in range(6 if r.lod == 0 else 0):
        b.box((0.77, 4.85 + k * 0.24, q["z0"] - 0.085), (0.12, 0.03, 0.03), "glow_cyan", bevel=0, lv=0)
    # slide frame of the outlet above the discharge boom
    for x in (-0.52, 0.52):
        b.box((x, 4.72, q["z0"] - 0.05), (0.12, 1.24, 0.16), "graphite", bevel=0, lv=1)


def ore(r, h):
    """The load: a heap on a slab that rises with the hold."""
    q = BUNKER
    p = r.part("Fuellung", (0, 4.4, -0.9), h)
    b = Stift(p)
    x, z0, z1 = q["x"] - q["wall"] - 0.045, q["z0"] + q["wall"] + 0.045, q["z1"] - q["wall"] - 0.045
    rnd = random.Random(4)
    n = (9, 5, 2)[r.lod]
    verts, w = [], n + 1

    def top(u, v):
        z = z0 + (z1 - z0) * v
        edge = min(u, 1 - u, v, 1 - v) * 2
        return rim_y(z) - FILL - 0.16 + 0.62 * edge ** 0.8 * (1.1 - 0.5 * v)
    for j in range(w):
        for i in range(w):
            u, v = i / n, j / n
            inner = 0 < i < n and 0 < j < n
            verts.append((-x + 2 * x * u, top(u, v) + (rnd.uniform(-0.05, 0.07) if inner else 0), z0 + (z1 - z0) * v))
    faces = [(j * w + i, j * w + i + 1, (j + 1) * w + i + 1, (j + 1) * w + i) for j in range(n) for i in range(n)]
    loop = list(range(w)) + [j * w + n for j in range(1, w)] + [n * w + i for i in reversed(range(n))] + [j * w for j in reversed(range(1, n))]
    base = len(verts)
    verts += [(verts[i][0], verts[i][1] - 0.10, verts[i][2]) for i in loop]
    m = len(loop)
    faces += [(loop[i], loop[(i + 1) % m], base + (i + 1) % m, base + i) for i in range(m)] + [tuple(base + i for i in range(m))]
    add_faces(p, [Vector(v) for v in verts], faces, ["cream_dark"] * len(faces))
    for k in range(26 if r.lod == 0 else 9 if r.lod == 1 else 0):
        u, v = rnd.uniform(0.12, 0.88), rnd.uniform(0.10, 0.84)
        s = rnd.uniform(0.16, 0.34)
        rock(b, (-x + 2 * x * u, top(u, v) + s * 0.12, z0 + (z1 - z0) * v), s, rnd, "tooth" if k % 3 else "cream_dark")
    r.motion("Fuellung", "slide", Y, 0, FILL, "ore in the bunker: rises from the last remains to the brim with the load of the hold", [("Slide", FILL, "Load")])
    p = r.part("Fuellzeiger", (0.94, 4.85, q["z0"] - 0.12), h)
    Stift(p).box((0.94, 4.85, q["z0"] - 0.12), (0.16, 0.10, 0.05), "glow_amber", bevel=0, lv=1)
    r.motion("Fuellzeiger", "slide", Y, 0, 1.2, "needle of the load gauge on the rear wall of the bunker", [("Slide", 1.2, "Load")])
    p = r.part("Bunkerschieber", (0, 4.55, q["z0"] - 0.05), h)
    b = Stift(p)
    b.box((0, 4.55, q["z0"] - 0.055), (0.88, 0.80, 0.07), "safety", bevel=0.0, lv=2)
    for y in (4.35, 4.72):
        b.box((0, y, q["z0"] - 0.10), (0.78, 0.09, 0.06), "graphite", bevel=0, lv=0)
    r.motion("Bunkerschieber", "slide", Y, 0, 0.62, "outlet gate of the bunker: opens while unloading", [("Slide", 0.62, "Unload")])


def rock(b, c, s, rnd, color, sit=None):
    """Lump of ore: a box with uneven corners, turned at random. sit = height (pen space) its lowest corner lies on."""
    m = V.trs(c, (rnd.uniform(0, 360), rnd.uniform(0, 360), rnd.uniform(0, 360)))
    v, f = K.geo_box()
    v = [tuple(a * s * rnd.uniform(0.72, 1.15) for a in q) for q in v]
    if sit is not None:
        m = V.trs((0, sit - min((m @ Vector(q)).y for q in v), 0)) @ m
    f = [t for q in f for t in ((q[0], q[1], q[2]), (q[0], q[2], q[3]))]
    b.p.add((v, f), b.m @ m, color, keep=True)


def shaker(r, h):
    """Vibrating chute between the boom belt and the bunker."""
    c = vec(0, 5.6, 1.95)
    p = r.part("Ruettelschurre", c, h)
    side = Stift(p, SIDE)
    line = [(3.16, 5.74), (2.10, 5.56), (0.72, 5.46)]
    side.strap(line, -0.07, -0.86, 0.86, "iron", 0.0, lv=2)
    for s in (-1, 1):
        side.plate([(3.18, 5.62), (3.10, 6.02), (2.10, 5.96), (0.80, 5.80), (0.70, 5.36), (2.10, 5.45)], *span(s, 0.84, 0.94), "hull_dark", 0.0, lv=1)
        side.box((1.55, 5.62, s * 0.99), (0.34, 0.16, 0.14), "safety", bevel=0, lv=1)
    side.box((2.45, 5.42, 0), (0.42, 0.24, 0.50), "graphite", bevel=0, lv=1)
    b = Stift(h)
    for s in (-1, 1):                       # sprung feet on the cross beam and the bunker
        b.box((s * 1.02, 5.36, 1.30), (0.20, 0.30, 0.42), "graphite", bevel=0, lv=1)
        b.bar((s * 1.02, 4.68, 1.95), (s * 1.02, 5.36, 1.95), 0.16, 0.16, "graphite", up=Z, lv=1)
    r.motion("Ruettelschurre", "slide", Z, -0.02, 0.02, "vibrating chute under the head of the boom belt: shakes the ore into the bunker while digging", [("Bob", 0.018, "Dig")])


# ====================================================================== houses
def house_box(b, x0, x1, y0, y1, z0, z1, bays, out, roof="graphite"):
    """Steel house: dark core, panels with gaps on the outer flank (`out` = side), corner posts, roof edge."""
    b.box(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), "graphite_dark", bevel=0, lv=2)
    xo = x1 if out > 0 else x0
    L = z1 - z0
    for i in range(bays):
        a, e = z0 + L * i / bays + 0.09, z0 + L * (i + 1) / bays - 0.09
        yield i, a, e, xo
    for z in (z0, z1):
        for x in (x0, x1):
            b.box((x, (y0 + y1) / 2 - 0.03, z), (0.16, y1 - y0, 0.16), "hull_dark", bevel=0.02, lv=1)
    rim(b, [(x0 - 0.10, z0 - 0.10), (x1 + 0.10, z0 - 0.10), (x1 + 0.10, z1 + 0.10), (x0 - 0.10, z1 + 0.10)], y1 - 0.10, y1 + 0.07, 0.22, "hull_dark", lv=1)
    b.box(((x0 + x1) / 2, y1 + 0.005, (z0 + z1) / 2), (x1 - x0 - 0.15, 0.05, L - 0.15), roof, bevel=0, lv=1)


def left_house(r, h):
    """Engine house with louvres, two roof fans and the exhaust stacks."""
    b, side, front = Stift(h), Stift(h, SIDE), Stift(h, FRONT)
    x0, x1, y0, y1, z0, z1 = -3.95, -2.58, 3.87, 6.55, -4.50, 0.50
    for i, a, e, xo in house_box(b, x0, x1, y0, y1, z0, z1, 3, -1):
        if i == 0:
            continue                                    # louvres
        side.plate([(a, 4.25), (e, 4.25), (e, 6.30), (e - 0.14, 6.42), (a + 0.14, 6.42), (a, 6.30)], xo - 0.06, xo + 0.02, "hull" if i == 1 else "hull_dark", 0.02, lv=1)
        b.rivets((xo - 0.06, 4.38, a + 0.10), (xo - 0.06, 6.22, a + 0.10), 4, (-1, 0, 0), 0.035)
        b.rivets((xo - 0.06, 4.38, e - 0.10), (xo - 0.06, 6.22, e - 0.10), 4, (-1, 0, 0), 0.035)
    # crew door in the front bay, lamp above it
    side.plate([(-0.86, 3.98), (-0.02, 3.98), (-0.02, 5.90), (-0.12, 6.00), (-0.76, 6.00), (-0.86, 5.90)], x0 - 0.12, x0 - 0.04, "safety", 0.0, lv=1)
    side.plate([(-0.78, 4.04), (-0.10, 4.04), (-0.10, 5.90), (-0.78, 5.90)], x0 - 0.15, x0 - 0.05, "hull_dark", 0.0, lv=1)
    side.plate([(-0.66, 5.20), (-0.22, 5.20), (-0.22, 5.72), (-0.66, 5.72)], x0 - 0.17, x0 - 0.05, "visor", 0.0, lv=0)
    b.lamp((x0 - 0.06, 6.20, -0.44), (0.60, 0.10), "glow_amber", axis="-x", lv=1)
    b.lamp((x0 - 0.06, 5.70, -2.00), (1.00, 0.13), "glow_cyan", axis="-x", lv=1)
    b.box((x0 - 0.05, 4.75, -2.00), (0.09, 0.62, 0.90), "graphite", bevel=0, lv=1)
    for k in range(5):
        b.box((x0 - 0.10, 4.54 + 0.105 * k, -2.00), (0.05, 0.05, 0.78), "vent", bevel=0, lv=0)
    # louvre frame, slats are parts
    zc, L = (-4.41 + -2.92) / 2, 1.49
    b.box((x0 - 0.01, 5.30, zc), (0.10, 2.24, L), "vent", bevel=0, lv=1)
    for y in (4.16, 6.42):
        b.box((x0 - 0.06, y, zc), (0.22, 0.12, L + 0.02), "hull_dark", bevel=0, lv=1)
    for z in (zc - L / 2, zc + L / 2):
        b.box((x0 - 0.06, 5.29, z), (0.20, 2.20, 0.09), "hull_dark", bevel=0, lv=1)
    for i in range(6):
        y = 6.32 - i * 0.345
        p = r.part(f"Lamelle{i}", (x0 - 0.105, y, zc), h)
        Stift(p).loft([[(x0 - 0.13, y + 0.01, z), (x0 - 0.08, y + 0.01, z), (x0 - 0.10, y - 0.295, z), (x0 - 0.135, y - 0.295, z)] for z in (zc - L / 2 + 0.065, zc + L / 2 - 0.065)], "hull", 0.0, lv=1)
        r.motion(f"Lamelle{i}", "turn", Z, -60, 0, "louvre of the engine house, - opens (lower edge out): wide while digging, a gap while ridden",
                 [("Turn", -45, "Dig"), ("Turn", -15, "Ridden")])
    # front wall: cabinet and cable ducts
    front.plate([(-3.80, 4.10), (-2.74, 4.10), (-2.74, 6.20), (-3.80, 6.20)], z1 - 0.02, z1 + 0.06, "hull_dark", 0.02, lv=1)
    b.lamp((-3.27, 5.85, z1 + 0.06), (0.60, 0.12), "glow_cyan", axis="z", lv=1)
    b.box((-3.27, 4.95, z1 + 0.14), (0.74, 1.10, 0.26), "graphite", bevel=0.02, lv=1)
    for k in range(3):
        tube_line(b, [(-3.47 + 0.2 * k, 5.45, z1 + 0.14), (-3.47 + 0.2 * k, 5.62, z1 + 0.14), (-3.47 + 0.2 * k, 5.62, z1 - 0.05)], 0.035, "chrome", 0)
    # exhaust stacks with rain caps (parts)
    for k, x in enumerate((-3.60, -2.98)):
        c = vec(x, 0, -4.10)
        b.revolve(c, Y, [(0, 6.4, "graphite"), (0.26, 6.4, "graphite"), (0.26, 6.72, "hull_dark"), (0.20, 6.80, "hull_dark"), (0.20, 7.20, "graphite"), (0.25, 7.25, "graphite"), (0.25, 8.35, "graphite"), (0.17, 8.45, "graphite"),
                         (0.17, 9.02, "safety"), (0.205, 9.02, "safety"), (0.205, 9.16, "graphite_dark"), (0.13, 9.16, "graphite_dark"), (0.13, 8.95, "graphite_dark"), (0, 8.95, "graphite_dark")], 16, 2,
                  [(0, 6.4, "graphite"), (0.23, 6.4, "graphite"), (0.23, 8.4, "graphite"), (0.18, 9.16, "graphite_dark"), (0, 9.16, "graphite_dark")])
        for y in (7.45, 7.75, 8.05) if r.lod == 0 else ():
            b.ring(c, Y, 0.24, 0.275, y, y + 0.09, "hull_dark", 16, 0.0, lv=0)
        at = vec(x, 9.19, -4.31)
        p = r.part(f"Auspuffklappe{k}", at, h)
        f = Stift(p)
        f.tube((x, 9.18, -4.10), (x, 9.215, -4.10), 0.215, "hull_dark", 14, chamfer=0, lv=1)
        f.box((x, 9.20, -4.33), (0.14, 0.05, 0.10), "iron", bevel=0, lv=0)
        r.motion(f"Auspuffklappe{k}", "turn", X, -62, 0, "rain cap of the exhaust: opens when the engine runs, flutters under load",
                 [("Turn", -28, "Ridden"), ("Turn", -22, "Dig"), ("Sway", 6, "Dig")])
    b.box((-3.29, 7.05, -4.10), (0.50, 0.08, 0.10), "iron", bevel=0, lv=1)
    for i in (0, 1):
        roof_fan(r, h, i)


def roof_fan(r, h, i):
    """Fan in its collar: the blades run between roof and guard."""
    b, c, q = Stift(h), FANS[i], FAN_R[i]
    y = c.y - 0.27
    b.revolve((c.x, y, c.z), Y, [(0, -0.04, "graphite"), (q * 1.20, -0.04, "graphite"), (q * 1.20, 0.30, "safety"), (q * 1.14, 0.36, "safety"), (q * 1.05, 0.36, "graphite_dark"), (q * 1.05, 0.08, "vent"), (0, 0.08, "vent")], 28, 2,
              [(0, -0.04, "graphite"), (q * 1.2, -0.04, "graphite"), (q * 1.17, 0.36, "safety"), (q * 1.05, 0.36, "graphite_dark"), (q * 1.05, 0.08, "vent"), (0, 0.08, "vent")])
    if r.lod == 0:
        for rr in (0.42, 0.78):
            m = axis_frame(vec(c.x, y + 0.30, c.z), Y)
            h.add(K.geo_sweep([tuple(m @ Vector((math.cos(2 * math.pi * k / 20) * q * rr, math.sin(2 * math.pi * k / 20) * q * rr, 0))) for k in range(20)], K.circle(0.018, 5), caps=False, closed=True), None, "graphite_dark", keep=True)
        for k in range(4):
            d = vec(math.cos(math.pi / 4 + k * math.pi / 2), 0, math.sin(math.pi / 4 + k * math.pi / 2))
            g = vec(c.x, y + 0.31, c.z)
            b.tube(g + d * q * 0.02, g + d * q * 1.10, 0.022, "graphite_dark", 5, chamfer=0, open=2, lv=0)
    p = r.part(f"Luefter{i}", c - vec(0, 0.10, 0), h)
    at = c - vec(0, 0.10, 0)
    V.fan(p, at, Y, q * 0.24, q * 0.97, 7, (q * 0.36, q * 0.52), (26, 16), "hull_dark", "safety", sweep=-20, thick=0.10, fine=False)
    Stift(p).lathe(at, Y, [(0, -0.065), (q * 0.27, -0.065), (q * 0.27, 0.05), (q * 0.18, 0.085), (0, 0.085)], "graphite", 14, lv=1)
    s = 1 if i % 2 == 0 else -1
    r.motion(f"Luefter{i}", "spin", Y, -600, 600, "cooler fan: idles, runs up with the rider and again while digging", [("Spin", s * 90, "Always"), ("Spin", s * 260, "Ridden"), ("Spin", s * 300, "Dig")])


def right_house(r, h):
    """Switch house; its roof is the landing in front of the cab door."""
    b, side = Stift(h), Stift(h, SIDE)
    x0, x1, y0, y1, z0, z1 = 2.58, 3.90, 3.87, 6.16, -4.50, -1.30
    for i, a, e, xo in house_box(b, x0, x1, y0, y1, z0, z1, 3, 1, "iron"):
        side.plate([(a, 4.10), (e, 4.10), (e, 5.98), (a, 5.98)], xo - 0.02, xo + 0.06, "hull_dark" if i != 1 else "hull", 0.02, lv=1)
        b.box((xo + 0.075, 5.05, e - 0.12), (0.06, 0.34, 0.05), "chrome", bevel=0, lv=0)
        for k in range(4):
            b.box((xo + 0.065, 4.30 + k * 0.09, (a + e) / 2), (0.05, 0.045, 0.52), "vent", bevel=0, lv=0)
        b.lamp((xo + 0.06, 5.70, (a + e) / 2), (0.40, 0.07), ("glow_cyan", "glow_amber", "glow_cyan")[i], axis="x", lv=1)
    b.lamp((3.24, 5.70, z0 - 0.0), (0.70, 0.12), "glow_red", axis="-z", lv=1)
    for x in (2.95, 3.24, 3.53):
        tube_line(b, [(x, 3.92, z0 - 0.12), (x, 5.35, z0 - 0.12), (x, 5.35, z0 + 0.05)], 0.05, "hose", 1)
    # landing behind the cab: plate, rail, ladder up from the deck
    b.box((4.05, 6.28, -1.225), (2.90, 0.10, 2.25), "iron", bevel=0, lv=2)
    b.box((4.05, 6.19, -0.40), (2.70, 0.16, 0.16), "graphite", bevel=0, lv=1)
    b.box((4.72, 6.17, -2.20), (1.60, 0.16, 0.16), "graphite", bevel=0, lv=1)
    railing(b, [(5.40, 6.33, -0.42), (5.40, 6.33, -1.35), (5.40, 6.33, -2.26), (4.78, 6.33, -2.26)])
    railing(b, [(4.10, 6.33, -2.26), (3.92, 6.33, -2.26), (2.68, 6.33, -2.26), (2.68, 6.33, -1.35), (2.68, 6.33, -0.42)])
    ladder(b, (4.44, 3.92, -2.52), (4.44, 7.30, -2.40), 0.50, 10)
    b.bar((5.30, 6.20, -2.18), (4.40, 4.95, -2.18), 0.14, 0.14, "graphite", up=Z, lv=1)
    b.bar((4.40, 5.05, -2.18), (3.80, 5.05, -2.18), 0.12, 0.12, "graphite", up=Z, lv=1)
    roof_fan(r, h, 2)


# ====================================================================== cab
def cab_z(y, off=0.0):
    """z of the windscreen plane at height y."""
    return 2.52 + (y - 6.38) * 0.2584 + off


def cab(r, h):
    b, side, front = Stift(h), Stift(h, SIDE), Stift(h, FRONT)
    x0, x1 = CAB_X
    xm = (x0 + x1) / 2
    # floor and support
    side.plate([(-0.14, 6.20), (2.40, 6.20), (2.60, 6.385), (-0.14, 6.385)], x0 - 0.04, x1 + 0.04, "graphite", 0.0, lv=2)
    b.box((xm, 6.10, 1.10), (1.30, 0.26, 2.30), "graphite", bevel=0.04, lv=1)
    b.loft([[(3.55, 3.88, 0.45), (4.35, 3.88, 0.45), (4.35, 3.88, 1.35), (3.55, 3.88, 1.35)], [(4.05, 6.08, 0.35), (5.05, 6.08, 0.35), (5.05, 6.08, 1.75), (4.05, 6.08, 1.75)]], "hull_dark", 0.05, lv=2)
    for z in (0.55, 1.45):
        b.bar((3.40, 4.40, z), (4.02, 6.10, z + 0.02), 0.12, 0.10, "safety", up=Z, lv=1)
    # side walls: sill, glass, posts
    for s, x in ((-1, x0), (1, x1)):
        w = (x - 0.05, x + 0.05)
        side.plate([(-0.12, 6.34), (cab_z(6.34), 6.34), (cab_z(7.02), 7.02), (-0.12, 7.02)], *w, "hull", 0.02, lv=2)
        side.plate([(0.02, 6.98), (cab_z(6.98, -0.06), 6.98), (cab_z(8.52, -0.06), 8.52), (0.02, 8.52)], x - 0.012, x + 0.012, "visor", 0.0, lv=2)
        side.plate([(-0.10, 6.95), (0.06, 6.95), (0.06, 8.55), (-0.10, 8.55)], x - 0.065, x + 0.065, "hull_dark", 0.0, lv=1)
        side.plate([(cab_z(6.95, -0.12), 6.95), (cab_z(6.95, 0.015), 6.95), (cab_z(8.55, 0.015), 8.55), (cab_z(8.55, -0.12), 8.55)], x - 0.065, x + 0.065, "hull_dark", 0.0, lv=1)
        side.plate([(1.22, 6.95), (1.30, 6.95), (1.30, 8.55), (1.22, 8.55)], x - 0.04, x + 0.04, "graphite", 0.0, lv=0)
        side.plate([(0.20, 6.52), (2.30, 6.52), (2.40, 6.84), (0.20, 6.84)], *span(1, x + s * 0.04, x + s * 0.085), "safety", 0.0, lv=1)
    # windscreen: leans forward, the rider looks down at the wheel
    up = vec(0, 0.9682, 0.2502)
    f = Stift(h, bone_frame(vec(xm, 6.42, cab_z(6.42)), X, up, GLASS_N))
    hw = (x1 - x0) / 2
    f.plate([(-hw + 0.04, 0.06), (hw - 0.04, 0.06), (hw - 0.04, 2.12), (-hw + 0.04, 2.12)], -0.035, -0.010, "visor", 0.0, lv=2)
    f.box((0, 0.09, -0.02), (2 * hw + 0.12, 0.24, 0.10), "hull_dark", bevel=0.0, lv=1)
    f.box((0, 0.66, -0.02), (2 * hw - 0.04, 0.06, 0.05), "graphite", bevel=0.0, lv=1)
    f.lamp((0, 0.09, 0.03), (1.20, 0.09), "glow_amber", axis="z", lv=1)
    # rear wall with the door opening
    for a, e in ((x0 - 0.09, DOOR.x + 0.05), (4.93, x1 + 0.09)):
        front.plate([(a, 6.36), (e, 6.36), (e, 8.54), (a, 8.54)], -0.135, -0.06, "hull_dark", 0.0, lv=2)
    front.plate([(DOOR.x + 0.02, 8.22), (4.96, 8.22), (4.96, 8.54), (DOOR.x + 0.02, 8.54)], -0.128, -0.065, "hull", 0.0, lv=1)
    # roof with visor, work lights, air conditioner
    side.plate([(-0.30, 8.50), (3.42, 8.50), (3.50, 8.56), (3.30, 8.70), (-0.22, 8.70), (-0.30, 8.62)], x0 - 0.10, x1 + 0.10, "hull", 0.0, lv=2)
    side.plate([(2.90, 8.44), (3.56, 8.44), (3.60, 8.53), (3.36, 8.76), (2.90, 8.76)], x0 - 0.14, x0 + 0.02, "safety", 0.0, lv=1)
    side.plate([(2.90, 8.44), (3.56, 8.44), (3.60, 8.53), (3.36, 8.76), (2.90, 8.76)], x1 - 0.02, x1 + 0.14, "safety", 0.0, lv=1)
    b.box((4.45, 8.86, 0.62), (1.10, 0.36, 1.10), "hull_dark", bevel=0.05, lv=1)
    for k in range(4):
        b.box((4.12 + k * 0.22, 9.05, 0.62), (0.10, 0.04, 0.80), "vent", bevel=0, lv=0)
    b.lamp((xm, 8.61, 3.41), (1.0, 0.07), "glow_cyan", axis="z", lv=1)
    railing(b, [(x0 + 0.08, 8.70, 1.6), (x0 + 0.08, 8.70, 2.6)], h=0.42)
    # inside: perch, armrests with joysticks, console, screens
    q = SEAT
    b.box((q.x, 6.65, q.z - 0.58), (0.26, 0.56, 0.24), "graphite", bevel=0, lv=1)
    b.box((q.x, 6.965, q.z - 0.50), (0.56, 0.12, 0.44), "graphite_dark", bevel=0.03, lv=1)
    b.box((q.x, 6.80, q.z - 1.02), (0.14, 0.92, 0.10), "graphite", bevel=0, lv=1)
    b.box((q.x, 7.38, q.z - 0.96), (0.58, 0.92, 0.12), "graphite_dark", bevel=0.03, lv=1)
    b.box((q.x, 7.90, q.z - 0.97), (0.32, 0.20, 0.09), "safety", bevel=0, lv=0)
    for s in (-1, 1):
        b.box((q.x + s * 0.66, 6.86, q.z - 0.10), (0.18, 0.98, 0.56), "graphite", bevel=0.0, lv=1)
        b.tube((q.x + s * 0.66, 7.33, q.z + 0.10), (q.x + s * 0.66, 7.52, q.z + 0.13), 0.028, "safety", 6, chamfer=0, open=1, lv=0)
        b.box((q.x + s * 0.66, 7.36, q.z - 0.16), (0.12, 0.03, 0.18), "glow_cyan", bevel=0, lv=0)
    b.box((q.x, 6.78, q.z + 0.865), (1.30, 0.80, 0.07), "graphite", bevel=0, lv=1)
    for x, c in ((-0.42, "glow_cyan"), (0.0, "glow_amber"), (0.42, "glow_cyan")):
        b.box((q.x + x, 7.23, q.z + 0.90), (0.36, 0.22, 0.05), "graphite_dark", (28, 0, 0), bevel=0, lv=0)
        b.box((q.x + x, 7.245, q.z + 0.872), (0.29, 0.15, 0.03), c, (28, 0, 0), bevel=0, lv=0)
    # tank and pump under the cab
    b.revolve((3.90, 4.32, -1.05), Z, [(0, 0.0, "hull_dark"), (0.30, 0.03, "hull_dark"), (0.36, 0.12, "hull_dark"), (0.36, 1.18, "hull_dark"), (0.30, 1.27, "hull_dark"), (0, 1.30, "hull_dark")], 16, 1)


def door(r, h):
    p = r.part("Kabinentuer", DOOR, h)
    f = Stift(p, FRONT)
    a, e = DOOR.x + 0.03, 4.97
    f.plate([(a, 6.44), (e, 6.44), (e, 8.25), (a, 8.25)], -0.225, -0.165, "safety", 0.0, lv=2)
    f.plate([(a + 0.12, 7.10), (e - 0.12, 7.10), (e - 0.12, 8.10), (a + 0.12, 8.10)], -0.245, -0.150, "visor", 0.0, lv=1)
    f.plate([(a + 0.12, 6.56), (e - 0.12, 6.56), (e - 0.12, 6.98), (a + 0.12, 6.98)], -0.245, -0.190, "hull_dark", 0.0, lv=0)
    f.box((e - 0.09, 7.02, -0.27), (0.05, 0.26, 0.07), "chrome", bevel=0, lv=0)
    for y in (6.70, 7.95):
        Stift(p).tube((DOOR.x, y, DOOR.z), (DOOR.x, y + 0.18, DOOR.z), 0.035, "iron", 8, chamfer=0, lv=0)
    r.motion("Kabinentuer", "turn", Y, 0, 85, "cab door in the rear wall (hinge at its inner edge), + swings it out over the landing: open while parked", [("Turn", 80, "Parked")])


def wiper(r, h):
    xm = (CAB_X[0] + CAB_X[1]) / 2
    up = vec(0, 0.9682, 0.2502)
    base = vec(xm, 6.42, cab_z(6.42)) + up * 0.26 + GLASS_N * 0.045
    p = r.part("Wischer", base, h)
    f = Stift(p, bone_frame(base, X, up, GLASS_N))
    f.tube((0, 0, -0.05), (0, 0, 0.05), 0.05, "graphite", 8, chamfer=0, lv=0)
    f.box((0, 0.42, 0.022), (0.035, 0.84, 0.022), "graphite_dark", bevel=0, lv=1)
    f.box((0, 0.98, 0.0), (0.05, 0.92, 0.035), "graphite_dark", bevel=0, lv=1)
    Stift(h, bone_frame(base, X, up, GLASS_N)).box((0, 0, -0.045), (0.16, 0.14, 0.05), "graphite", bevel=0, lv=0)
    r.motion("Wischer", "turn", GLASS_N, -40, 40, "windscreen wiper, axis = normal of the leaning glass: sweeps while digging", [("Sway", 38, "Dig")])


def searchlights(r, h):
    """Two swivelling work lights on the cab roof."""
    for i, x in enumerate((CAB_X[0] + 0.32, CAB_X[1] - 0.32)):
        c = vec(x, 8.80, 2.95)
        Stift(h).tube((x, 8.66, 2.95), (x, 8.79, 2.95), 0.11, "graphite", 10, chamfer=0, open=1, lv=0)
        p = r.part(f"Suchscheinwerfer{i}", c, h)
        b = Stift(p)
        b.tube(c + vec(0, 0.005, 0), c + vec(0, 0.06, 0), 0.10, "iron", 10, chamfer=0, lv=0)
        for s in (-1, 1):
            b.box((x + s * 0.20, 8.99, 2.95), (0.035, 0.30, 0.09), "graphite", bevel=0, lv=0)
        b.box((x, 8.865, 2.95), (0.42, 0.04, 0.09), "graphite", bevel=0, lv=0)
        b.flood((x, 9.07, 2.95), (0, -0.16, 1), 0.165, "glow_cyan", lv=1)
        r.motion(f"Suchscheinwerfer{i}", "turn", Y, -22, 22, "work light on the cab roof: sweeps slowly over the cut while digging", [("Sway", 16, "Dig")])


# ====================================================================== counter jib with the ballast
def jib(r, h):
    b, side, front = Stift(h), Stift(h, SIDE), Stift(h, FRONT)
    for s in (-1, 1):
        x = s * COL_X
        lattice(b, ((x, 5.70, -3.20), (x, 6.15, -7.0)), ((x, JIB_Y, -3.20), (x, JIB_Y, -7.0)), 4, (0.24, 0.22), 0.15, lv=(2, 1), start=1)
        b.bar((x, JIB_Y, -6.9), (x, JIB_Y, -8.55), 0.30, 0.26, "hull_dark", up=X, lv=1)
        # tie rods from the head to the end of the jib, with turnbuckles
        for k, dz in enumerate((-0.20, 0.20)):
            p, q = vec(s * 1.48, 13.94 - dz * 0.5, -1.40), vec(s * COL_X, 7.98, -8.05 + dz)
            b.tube(p, q, 0.055, "chrome", 6, chamfer=0, lv=2 if k == 0 else 1)
            m = p.lerp(q, 0.80)
            d = (q - p).normalized()
            b.tube(m - d * 0.34, m + d * 0.34, 0.10, "safety", 8, chamfer=0.02, lv=1)
        b.box((x, 7.98, -8.05), (0.20, 0.36, 0.78), "graphite", bevel=0, lv=1)
        railing(b, [(s * 0.95, JIB_Y + 0.20, z) for z in (-4.0, -5.3, -6.6, -7.9)])
    for z in (-4.2, -5.6, -7.2):
        b.bar((-COL_X, JIB_Y, z), (COL_X, JIB_Y, z), 0.16, 0.16, "iron", lv=1)
    b.bar((-COL_X, 6.10, -5.1), (COL_X, 6.10, -5.1), 0.16, 0.16, "iron", lv=1)
    b.box((0, JIB_Y + 0.14, -6.0), (2.10, 0.12, 4.3), "iron", bevel=0, lv=1)
    # ballast: four cast slabs in a cradle
    b.box((0, 6.28, -7.85), (5.10, 2.16, 1.70), "graphite_dark", bevel=0, lv=2)
    for k in range(4):
        y0 = 5.12 + k * 0.565
        w = 2.72 - 0.10 * abs(k - 1.5)
        outline = octagon(w, 1.0, 0.24)
        Stift(h, PLAN).plate([(x, z - 7.85) for x, z in outline], y0, y0 + 0.52, "hull_dark", 0.05, lv=2)
    for x in (-1.75, 1.75):
        side.strap([(-6.72, 5.08), (-8.88, 5.08), (-8.88, 7.36), (-6.72, 7.36)], 0.09, x - 0.16, x + 0.16, "safety", 0.0, lv=1)
        b.rivets((x, 5.35, -8.97), (x, 7.10, -8.97), 4, (0, 0, -1), 0.05, "graphite_dark")
        b.box((x, 7.60, -7.60), (0.20, 0.40, 0.90), "graphite", bevel=0, lv=1)
    b.stripes((0, 5.95, -8.875), (2.6, 0.40, 0.05), 6, rot=(0, 180, 0))
    for s in (-1, 1):
        b.lamp((s * 1.02, 6.70, -8.855), (0.70, 0.18), "glow_red", axis="-z", lv=2)
    b.lamp((0, 5.40, -8.855), (0.90, 0.12), "glow_amber", axis="-z", lv=1)


# ====================================================================== discharge
def discharge(r, ob):
    """Discharge boom under the counter jib: carries the ore from the bunker gate out over the tail."""
    Stift(ob).revolve((DUMP.x, 0, DUMP.z), Y, [(0, 3.86, "graphite"), (0.62, 3.86, "graphite"), (0.62, 4.02, "safety"), (0.54, 4.08, "safety"), (0, 4.08, "safety")], 24, 1)
    p = r.part("Abwurfausleger", DUMP, ob)
    b, side = Stift(p), Stift(p, SIDE)
    b.revolve((DUMP.x, 0, DUMP.z), Y, [(0, 4.10, "graphite"), (0.44, 4.10, "graphite"), (0.44, 4.32, "graphite"), (0, 4.32, "graphite")], 18, 1)
    zf, ze = -3.30, DUMP_END
    for s in (-1, 1):
        side.plate([(zf, 4.26), (-5.2, 4.22), (ze, 4.36), (ze - 0.28, 4.50), (ze, 4.74), (zf, 4.74)], *span(s, 0.47, 0.57), "hull_dark", 0.0, lv=2)
        for z in (-4.2, -5.2, -6.2, -7.2):
            b.box((s * 0.58, 4.50, z), (0.07, 0.40, 0.10), "safety", bevel=0, lv=1)
        b.lamp((s * 0.57, 4.60, -5.7), (0.6, 0.07), "glow_cyan", axis="x" if s > 0 else "-x", lv=0)
    b.box((0, 4.56, (zf + ze) / 2), (0.98, 0.05, zf - ze - 0.3), "hose", bevel=0, lv=2)
    b.box((0, 4.42, (zf + ze) / 2), (0.98, 0.05, zf - ze - 0.4), "graphite", bevel=0, lv=1)
    rnd = random.Random(9)
    for k in range(9 if r.lod == 0 else 0):
        rock(b, (rnd.uniform(-0.22, 0.22), 4.62, -3.75 - k * 0.45), rnd.uniform(0.14, 0.22), rnd, "tooth", 4.592)
    r.motion("Abwurfausleger", "turn", Y, -24, 24, "discharge boom: swings out over the tail while unloading", [("Turn", 20, "Unload"), ("Sway", 3, "Unload")])
    c = vec(0, 4.50, ze - 0.10)
    q = r.part("Bandtrommel2", c, p)
    Stift(q).revolve(c, X, [(0, -0.455, "safety"), (0.13, -0.455, "graphite"), (0.17, -0.40, "graphite"), (0.17, 0.40, "graphite"), (0.13, 0.455, "safety"), (0, 0.455, "safety")], 14, 1)
    drum_marks(q, c, 0.17, 0.36)
    r.motion("Bandtrommel2", "spin", X, -400, 0, "head drum of the discharge belt", [("Spin", -300, "Unload")])
    c = vec(0, 4.62, ze - 0.42)
    q = r.part("Abwurfrutsche", c, p)
    f = Stift(q, SIDE)
    z0, z1 = c.z - 0.34, c.z + 0.10
    for s in (-1, 1):
        f.plate([(z0, 3.42), (z1, 3.42), (z1, 4.18), (c.z + 0.02, 4.80), (z0, 4.80)], *span(s, 0.60, 0.68), "safety", 0.0, lv=2)
    f.box((z0 + 0.055, 4.10, 0), (0.07, 1.30, 1.24), "safety", bevel=0, lv=2)
    f.box((z1 - 0.06, 3.72, 0), (0.07, 0.56, 1.22), "safety", bevel=0, lv=1)
    f.stripes((z0 + 0.008, 4.45, 0), (1.0, 0.24, 0.04), 4, rot=(0, -90, 0), lv=0)
    r.motion("Abwurfrutsche", "turn", X, -12, 12, "chute at the end of the discharge boom: rocks while the ore pours out", [("Sway", 8, "Unload")])


def drum_marks(p, c, radius, half):
    """Lagging bars on a conveyor drum, they show the turning."""
    if p.tool.lod:
        return
    for k in range(6):
        a = math.pi * k / 3
        f = Stift(p, bone_frame(c, X, (0, math.sin(a), math.cos(a)), (0, math.cos(a), -math.sin(a))))
        f.box((0, radius, 0), (half * 2, 0.035, 0.05), "iron", bevel=0, lv=0)


# ====================================================================== small parts on the head
def head_gear(r, h):
    c = vec(-0.85, 14.25, -1.0)
    b = Stift(h)
    b.tube(c - vec(0, 0.02, 0), c + vec(0, 0.24, 0), 0.10, "graphite", 12, chamfer=0, open=1, lv=0)
    p = r.part("Statusleuchte", c + vec(0, 0.25, 0), h)
    Stift(p).lathe(c, Y, [(0, 0.25), (0.11, 0.25), (0.11, 0.42), (0.07, 0.50), (0, 0.52)], "lamp", 12, lv=2)
    c = vec(0.0, 14.25, -1.0)
    b.tube(c - vec(0, 0.02, 0), c + vec(0, 0.30, 0), 0.12, "hull_dark", 12, chamfer=0, open=1, lv=1)
    p = r.part("Radar", c + vec(0, 0.31, 0), h)
    f = Stift(p)
    f.tube(c + vec(0, 0.31, 0), c + vec(0, 0.50, 0), 0.07, "graphite", 10, chamfer=0, open=2, lv=1)
    f.box(c + vec(0, 0.53, 0), (1.10, 0.16, 0.15), "hull", bevel=0.02, lv=2)
    f.box(c + vec(0, 0.53, 0.08), (0.96, 0.06, 0.03), "glow_cyan", bevel=0, lv=1)
    r.motion("Radar", "spin", Y, 0, 120, "radar bar on the tower head", [("Spin", 45, "Always"), ("Spin", 45, "Ridden")])
    c = vec(1.20, 14.25, -1.55)
    b.tube(c - vec(0, 0.02, 0), c + vec(0, 0.07, 0), 0.07, "graphite", 8, chamfer=0, open=1, lv=0)
    p = r.part("Antenne0", c + vec(0, 0.08, 0), h)
    f = Stift(p)
    f.tube(c + vec(0, 0.08, 0), c + vec(0, 0.22, 0), 0.04, "graphite", 8, chamfer=0, lv=1)
    f.tube(c + vec(0, 0.20, 0), c + vec(0, 1.55, 0), 0.018, "iron", 5, r1=0.010, chamfer=0, open=1, lv=1)
    r.motion("Antenne0", "turn", X, -15, 15, "whip aerial on the tower head", [("Sway", 3, "Always"), ("Sway", 6, "Dig"), ("Turn", -8, "Speed")])
    beacon(r, h, "Warnleuchte0", (0.85, 14.25, -1.0), 1.0)
    beacon(r, h, "Warnleuchte1", (5.20, 8.70, 0.30), 0.9)
    beacon(r, h, "Warnleuchte2", (-2.25, 7.33, -8.25), 1.1)


def lift_barrel(r, h, a, q, s, tag):
    """Barrel of a luffing cylinder: from its pin on the tower head towards the pin on the boom (rest pose)."""
    p = r.part("Hubzylinder_" + tag, a, h)
    b, d = Stift(p), (q - a).normalized()
    b.tube(a - vec(0.17, 0, 0), a + vec(0.17, 0, 0), 0.19, "safety", 14, chamfer=0.02, lv=1)
    b.revolve(a, d, [(0, 0.10, "graphite"), (0.15, 0.10, "graphite"), (0.21, 0.34, "hull_dark"), (0.21, 4.95, "graphite"), (0.25, 4.98, "graphite"), (0.25, 5.26, "graphite"), (0.19, 5.32, "graphite"), (0, 5.32, "graphite")], 18, 2,
              [(0, 0.10, "graphite"), (0.21, 0.12, "hull_dark"), (0.21, 5.32, "graphite"), (0, 5.32, "graphite")])
    if r.lod == 0:
        for t in (1.2, 2.6, 4.0):
            b.ring(a, d, 0.20, 0.245, t, t + 0.10, "safety", 18, 0.0, lv=0)
        e = vec(0, 0.25, 0)
        side = d.cross(Vector(X)).normalized()
        side = side if side.y > 0 else -side
        tube_line(b, [a + d * 0.45 + side * 0.18, a + d * 0.55 + side * 0.29, a + d * 4.9 + side * 0.29, a + d * 5.05 + side * 0.22], 0.03, "chrome", 0)
    return p


# ====================================================================== stage parts
def slew_stage(r, ob):
    p = r.part("Schwenkantrieb", SLEW, ob, stage=1)
    b = Stift(p)
    for x, z in PINIONS_1:
        slew_drive(b, x, z, 0.34, 1.35, True)
        s = 1 if x > 0 else -1
        for k in range(8 if r.lod == 0 else 0):
            a = math.pi * k / 4
            d = vec(math.cos(a), 0, math.sin(a))
            f = Stift(p, bone_frame(vec(x, 0, z), d, Y, d.cross(Vector(Y))))
            f.box((0.30, 5.02, 0), (0.12, 0.42, 0.045), "graphite", bevel=0, lv=0)
        b.lamp((x, 4.30, z + 0.335), (0.26, 0.10), "glow_cyan", axis="z", lv=1)
        b.revolve((x, 0, z), Y, [(0, 3.085, "chrome"), (0.25, 3.085, "chrome"), (0.25, 3.22, "chrome"), (0.12, 3.24, "chrome"), (0.12, 3.40, "chrome"), (0, 3.40, "chrome")], 12, 0)
        b.hose([(x, 4.9, z - 0.25), (x, 5.15, z - 0.52), (x * 0.99, 4.6, z - 0.60), (x * 0.98, 3.92, z - 0.62)], 0.05, "hose", 0.2, 6, lv=0)


def bunker_stage(r, h):
    """Stage 2: a raised hopper on the bunker with its own ribs, struts and warning edge."""
    p = r.part("Zusatzbunker", (0, 6.5, -0.9), h, stage=2)
    b, side = Stift(p), Stift(p, SIDE)
    q = BUNKER

    def low(z):
        return rim_y(z) + 0.045

    def high(z):
        return 7.55 + (q["z1"] - z) * 0.10
    # side and rear walls that lean outwards a little, the front stays open for the chute
    for s in (-1, 1):
        x, xo = q["x"] - 0.03, q["x"] + 0.02
        z0, z1 = q["z0"] + 0.02, 0.35
        b.loft([[(s * x, low(z0), z0), (s * (x + 0.08), low(z0), z0), (s * (xo + 0.08), high(z0), z0), (s * xo, high(z0), z0)],
                [(s * x, low(z1), z1), (s * (x + 0.08), low(z1), z1), (s * (xo + 0.08), high(z1), z1), (s * xo, high(z1), z1)]], "hull_shade", 0.0, lv=2)
        for z in (-2.2, -1.2, -0.2):
            b.loft([[(s * (x + 0.05), low(z) + 0.05, z + k * 0.06) for k in (-1, 1)] + [(s * (x + 0.15), low(z) + 0.05, z + k * 0.06) for k in (1, -1)],
                    [(s * (xo + 0.05), high(z) - 0.10, z + k * 0.06) for k in (-1, 1)] + [(s * (xo + 0.15), high(z) - 0.10, z + k * 0.06) for k in (1, -1)]], "hull_dark", 0.0, lv=1)
        side.strap([(z0 - 0.10, high(z0 - 0.1) + 0.05), (z1 + 0.06, high(z1 + 0.06) + 0.05)], -0.13, *span(s, xo - 0.04, xo + 0.14), "safety", 0.0, lv=1)
        b.lamp((s * (xo + 0.075), 7.20, -0.70), (0.55, 0.10), "glow_amber", axis="x" if s > 0 else "-x", lv=1)
    b.box((0, (low(q["z0"]) + high(q["z0"])) / 2, q["z0"] + 0.03), (3.60, high(q["z0"]) - low(q["z0"]) - 0.01, 0.09), "hull_shade", bevel=0, lv=2)
    b.box((0, high(q["z0"]) + 0.01, q["z0"] + 0.03), (3.50, 0.12, 0.17), "safety", bevel=0, lv=1)
    for x in (-1.0, 0.0, 1.0):
        b.box((x, 7.20, q["z0"] - 0.03), (0.12, 1.15, 0.10), "hull_dark", bevel=0, lv=1)
    b.stripes((0, 7.55, q["z0"] - 0.105), (1.7, 0.26, 0.05), 6, rot=(0, 180, 0))


def beam_stage(r, h):
    """Stage 4: transfer beam on the roof of the engine house: turret with four rails, spinning coil around the core."""
    c = vec(-3.265, 6.55, -0.18)
    p = r.part("Strahlwerfer", c, h, stage=4)
    b = Stift(p)
    b.revolve(c, Y, [(0, -0.06, "graphite"), (0.50, -0.06, "graphite"), (0.50, 0.14, "safety"), (0.38, 0.14, "hull_dark"), (0.27, 0.62, "hull_dark"), (0, 0.62, "hull_dark")], 24, 2)
    b.bolt_ring(c + vec(0, 0.14, 0), Y, 0.44, 10, 0.03, "iron")
    # the gun looks up and back, over the tail of the machine
    d = vec(0, 0.80, -0.60)
    o = c + vec(0, 0.80, 0)
    b.box(o + vec(0, -0.10, 0), (0.78, 0.50, 0.70), "graphite", bevel=0.05, lv=2)
    f = Stift(p, axis_frame(o, d))
    f.revolve((0, 0, 0), Z, [(0, 0.10, "graphite"), (0.32, 0.10, "graphite"), (0.32, 0.40, "safety"), (0.24, 0.48, "safety"), (0.13, 0.48, "glow_cyan"), (0.13, 1.72, "glow_cyan"), (0.05, 1.84, "glow_cyan"), (0, 1.84, "glow_cyan")], 18, 2,
              [(0, 0.10, "graphite"), (0.32, 0.10, "graphite"), (0.28, 0.48, "safety"), (0.13, 0.50, "glow_cyan"), (0.13, 1.75, "glow_cyan"), (0, 1.84, "glow_cyan")])
    for k in range(4):
        a = math.pi / 2 * k + math.pi / 4
        u = vec(math.cos(a), math.sin(a), 0)
        f.on(bone_frame((0, 0, 0), (-u.y, u.x, 0), u, Z)).plate([(-0.05, 0.26), (0.05, 0.26), (0.05, 0.34), (-0.05, 0.34)], 0.30, 0.94, "iron", 0, lv=1)
        f.on(bone_frame((0, 0, 0), (-u.y, u.x, 0), u, Z)).plate([(-0.05, 0.50), (0.05, 0.50), (0.05, 0.60), (-0.05, 0.60)], 0.90, 1.95, "hull_dark", 0, lv=1)
        f.on(bone_frame((0, 0, 0), (-u.y, u.x, 0), u, Z)).plate([(-0.075, 0.30), (0.075, 0.30), (0.075, 0.56), (-0.075, 0.56)], 0.84, 1.00, "safety", 0, lv=1)
    f.ring((0, 0, 1.88), Z, 0.46, 0.64, 0, 0.12, "safety", 24, 0.02, lv=1)
    b.hose([o + vec(0.30, -0.1, 0.2), o + vec(0.5, 0.1, 0.5), c + vec(0.42, 0.3, 0.46), c + vec(0.30, 0.08, 0.32)], 0.06, "hose", 0.2, 6, lv=0)
    ax = f.turn @ Vector(Z)
    at = o + ax * 1.40
    q = r.part("Strahlspule", at, p)
    g = Stift(q, axis_frame(at, d))
    g.ring((0, 0, 0), Z, 0.26, 0.40, -0.17, 0.17, "graphite", 24, 0.02, lv=1)
    g.ring((0, 0, 0), Z, 0.385, 0.43, -0.05, 0.05, "glow_cyan", 24, 0.0, lv=1)
    for k in range(6):
        a = math.pi * k / 3
        u = vec(math.cos(a), math.sin(a), 0)
        g.on(bone_frame((0, 0, 0), (-u.y, u.x, 0), u, Z)).box((0, 0.40, 0), (0.12, 0.09, 0.30), "safety", bevel=0, lv=0)
    r.motion("Strahlspule", "spin", ax, 0, 360, "coil round the core of the transfer beam (stage 4)", [("Spin", 260, "Dig"), ("Spin", 260, "Unload"), ("Spin", 20, "Always")])


# ====================================================================== all of it
def build(r, u):
    ob = r.part("Oberbau", SLEW, u)
    r.motion("Oberbau", "turn", Y, -SLEW_RANGE, SLEW_RANGE, "moved by code (BucketWheelRig: slew about the vertical through this pivot, all the way round without a stop); no table row")
    deck(r, ob)
    for i, (x, z) in enumerate(PINIONS):
        p = r.part(f"Schwenkritzel{i}", (x, 3.14, z), ob)
        pinion(p, x, z)
        r.motion(f"Schwenkritzel{i}", "spin", Y, -SLEW_RANGE * PINION_RATIO, SLEW_RANGE * PINION_RATIO,
                 f"pinion on the ring gear: {PINION_RATIO} turns per turn of the superstructure, the way it slews (BucketWheelRig.PinionRatio)", [("Spin", 110, "Dig")])
    h = r.part("Rumpf", SLEW, ob)
    tower(r, h)
    bunker(r, h)
    left_house(r, h)
    right_house(r, h)
    cab(r, h)
    jib(r, h)
    ore(r, h)
    shaker(r, h)
    door(r, h)
    wiper(r, h)
    searchlights(r, h)
    discharge(r, ob)
    head_gear(r, h)
    return ob, h
