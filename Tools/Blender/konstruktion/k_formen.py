"""Shapes shared by the construction parts k01..k15. Unity space, metres.

Joint rules every shape here follows (k_fugen.py checks them):
  * MODULE LINE   what ends on it ends exactly on it and square: 4.000 m walls, 4.000 m plates.
  * PLATES        deck top y = 0, body down to -0.3. The two flanges of the edge beam end in a flat ridge (16 degrees) that stands on the
                  module line: two plates touch along both ridges over the whole edge, no light passes, a 12 mm groove shows. A flat
                  flank would lie in one plane with the end of every wall that ends there and flicker. The platform is drawn from the
                  same 4 m module, so its grooves run on.
  * ENDS          the square end face at x = +-2 belongs to walls, frames and railings. Stairs and ramp reach their line with an edge only,
                  everything else of them stops 6 mm before it.
  * WALLS         stand 8..17.5 mm deep in the plate and end 8 mm below the top of the plate of the next storey, never in its plane.
                  Foot and coping are ribbed (slope 0.19) and match: the wall of the next storey sits on it without a gap. Ribs, because
                  two walls over a corner share a square of 15 cm: ribbed faces cross there like a mitre, flat ones would flicker.
  * CORNER ZONE   for the same reason a wall has only foot, coping and end stile within the last 16 cm, all other ledges are sloped or
                  stop at STILE, which is more than half the wall thickness.
  * POSTS         0.34 m, 2 cm in front of the walls on every side; top 4 mm below the plate and 4 mm above the coping.
  * LEAVES        of sliding doors run in front of the outer face, 1 cm clear of the posts (LEAF_Z); inserts are checked by k_einsatz.py.
"""
import math

import k_kit
from g16_formen import Form, K, X, Y, Z, axis_frame, bone_frame, cut_rect, front, back, plan, side  # noqa: F401
from mathutils import Matrix, Vector

hexc = k_kit.G.R.hexc
K.PALETTE.update({
    "sheet": (hexc("#A9ACA9"), K.PAINTED),           # trapezoid sheet, light steel
    "cassette": (hexc("#8B9094"), K.PAINTED),
    "frame": (hexc("#41464E"), K.PAINTED),
    "frame_dark2": (hexc("#2B2F35"), K.PAINTED),
    "tread": (hexc("#8C9299"), k_kit.G.DECK),
    "tread_light": (hexc("#B3B7B8"), k_kit.G.DECK),
})

HALF = 2.0                         # half a module edge
STOREY = 4.0
RIDGE = -0.0205                    # height of the upper ridge on the flank of a plate, the lower one mirrors it
HIGH, LOW = -0.008, -0.0175        # ribs under a wall (and STOREY + these: ribs of the coping)
WALL = 0.15                        # half thickness at foot and coping
FACE = 0.132                       # half thickness of the stile
STILE = 0.185                       # width of the end stile
FOOT_TOP, HEAD_FOOT = 0.198, 3.80  # where the stile stands and ends


# ------------------------------------------------------------------ general bodies
def pen(part):
    return Form(part)


def put(p, verts, faces, color, lv=None):
    p.put((verts, faces), p.m, color, lv=lv)


def tube_of(p, loop0, loop1, color, caps=(False, False), lv=None):
    """Skin between two loops of equally many points; ends that lie inside another body stay open."""
    n = len(loop0)
    faces = [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    if caps[0]:
        faces.append(tuple(range(n))[::-1])
    if caps[1]:
        faces.append(tuple(range(n, 2 * n)))
    put(p, list(loop0) + list(loop1), faces, color, lv)


def along_x(p, poly, x0, x1, color, caps=(True, True), lv=None):
    """Section (z, y) drawn from x0 to x1."""
    tube_of(p, [(x0, y, z) for z, y in poly], [(x1, y, z) for z, y in poly], color, caps, lv)


def upright(p, poly, y0, y1, color, caps=(False, False), lv=None):
    """Section (x, z) drawn from y0 to y1."""
    tube_of(p, [(x, y0, z) for x, z in poly], [(x, y1, z) for x, z in poly], color, caps, lv)


def pillow(p, frame, poly, base, top, slope, color, lv=None):
    """Raised plate: outline `poly` (convex, counter-clockwise) at height `top`, flanks spreading by `slope` down to `base`, where it is
    open (let into the body below). frame = Form with (u, v, w = outwards)."""
    outer = inset(poly, -slope)
    n = len(poly)
    faces = [tuple(range(n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
    put(frame, [(u, v, top) for u, v in poly] + [(u, v, base) for u, v in outer], faces, color, lv)


def rect(u0, u1, v0, v1):
    return [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]


def inset(poly, d):
    """Convex outline moved inwards by d (either sense of rotation)."""
    n = len(poly)
    area = sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n))
    s = 1 if area > 0 else -1
    lines = []
    for i in range(n):
        (ax, ay), (bx, by) = poly[i], poly[(i + 1) % n]
        dx, dy = bx - ax, by - ay
        length = math.hypot(dx, dy)
        nx, ny = -dy / length * s, dx / length * s
        lines.append((nx, ny, nx * ax + ny * ay + d))
    out = []
    for i in range(n):
        (a, b, c), (e, f, g) = lines[i - 1], lines[i]
        det = a * f - b * e
        out.append(((c * f - b * g) / det, (a * g - c * e) / det))
    return out


def gem(p, frame, u, v, a, b, turn, base, tip, color, lv=None):
    """Lozenge of a tread plate: flat pyramid of four faces."""
    c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
    pts = [(a, 0), (0, b), (-a, 0), (0, -b)]
    put(frame, [(u + x * c - y * s, v + x * s + y * c, base) for x, y in pts] + [(u, v, tip)], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4)], color, lv)


def square(p, cx, cz, profile, color, closed=False, lv=None):
    """Four sided turned body: profile (half width, y) round the upright axis at (cx, cz)."""
    rows = [(d * math.sqrt(2), y) for d, y in profile]
    p.put(K.geo_lathe_z(rows, 4, closed=closed), axis_frame((cx, 0, cz), Y), color, lv=lv)


# ------------------------------------------------------------------ plates
def deck(p, cx, cz):
    """One 4 x 4 m module of a plate, centre (cx, cz)."""
    lod = p.lod
    x0, z0 = cx, cz
    e = HALF
    if lod < 2:
        rim = [(e - 0.006, 0), (e, RIDGE), (e - 0.006, 2 * RIDGE), (e - 0.03, -0.06), (e - 0.03, -0.24), (e - 0.006, -0.3 - 2 * RIDGE), (e, -0.3 - RIDGE),
               (e - 0.006, -0.3), (1.80, -0.3), (1.80, -0.28), (1.94, -0.275), (1.94, -0.06), (1.78, -0.05), (1.78, 0)]
    else:
        rim = [(e - 0.006, 0), (e, RIDGE), (e - 0.04, -0.15), (e, -0.3 - RIDGE), (e - 0.006, -0.3), (1.78, -0.3), (1.78, 0)]
    square(p, x0, z0, rim, "frame", closed=True, lv=2)
    if lod == 2:
        p.span((x0 - 1.8, x0 + 1.8), (-0.12, -0.02), (z0 - 1.8, z0 + 1.8), "tread", lv=2)
        return
    # carrying sheet: flat on top, trapezoid ribs below
    if lod == 0:
        waves, w = 8, 1.955
        step = 2 * w / waves
        low = []
        for i in range(waves):
            a = -w + step * i
            low += [(a + step * 0.16, -0.044), (a + step * 0.28, -0.10), (a + step * 0.72, -0.10), (a + step * 0.84, -0.044)]
        poly = [(-w, -0.034), (-w, -0.044)] + low + [(w, -0.044), (w, -0.034)]
        along_x(p, [(z0 + z, y) for z, y in poly], x0 - w, x0 + w, "steel_deep", caps=(False, False))
    else:
        p.span((x0 - 1.955, x0 + 1.955), (-0.09, -0.034), (z0 - 1.955, z0 + 1.955), "steel_deep", lv=1)
    for s in (-1, 1):                                       # bolts of the joint in the channel of the edge beam
        for u in (-1.2, 0.0, 1.2):
            p.screw((x0 + s * (e - 0.03), -0.15, z0 + u), (s, 0, 0), 0.028)
            p.screw((x0 + u, -0.15, z0 + s * (e - 0.03)), (0, 0, s), 0.028)
    top = plan(p.p)
    for sx in (-1, 1):
        for sz in (-1, 1):
            # tread panel with a cut corner, in the corner a gusset with its bolt
            a, b, c = 0.055, 1.735, 0.27
            poly = [(a, a), (b, a), (b, b - c), (b - c, b), (a, b)]
            poly = [(x0 + sx * u, z0 + sz * v) for u, v in poly]
            pillow(p, top, poly, -0.039, -0.007, 0.018, "tread", lv=1)
            tri = [(x0 + sx * u, z0 + sz * v) for u, v in ((b, b - c + 0.075), (b, b), (b - c + 0.075, b))]
            pillow(p, top, tri, -0.039, -0.013, 0.012, "safety", lv=0)
            p.screw((x0 + sx * (b - 0.062), -0.013, z0 + sz * (b - 0.062)), Y, 0.018)
            if lod == 0:
                for i in range(5):
                    for j in range(5):
                        u, v = 0.055 + 1.68 * (i + 0.5) / 5, 0.055 + 1.68 * (j + 0.5) / 5
                        if i + j < 8:
                            gem(p, top, x0 + sx * u, z0 + sz * v, 0.115, 0.027, 45 if (i + j) % 2 else -45, -0.0098, -0.0012, "tread_light")
    for x in (-0.93, 0.0, 0.93):                            # joists between the edge beams
        if lod == 0:
            q, s, k0, k1, t = 0.055, 0.009, -0.262, -0.088, 0.016
            poly = [(-q, k0), (q, k0), (q, k0 + t), (s, k0 + t), (s, k1 - t), (q, k1 - t), (q, k1), (-q, k1), (-q, k1 - t), (-s, k1 - t), (-s, k0 + t), (-q, k0 + t)]
        else:
            poly = [(-0.05, -0.262), (0.05, -0.262), (0.05, -0.08), (-0.05, -0.08)]
        tube_of(p, [(x0 + x + u, y, z0 - 1.95) for u, y in poly], [(x0 + x + u, y, z0 + 1.95) for u, y in poly], "frame", lv=1)


# ------------------------------------------------------------------ walls
def ribs(half, storey=0.0):
    """Points (z, y) of the ribbed underside (or, + 4 m, of the coping) from -half to +half: low, high, low ... low."""
    n = 6 if half > 0.13 else 4
    drop = 0.19 * half * 2 / n
    return [(-half + 2 * half * i / n, storey + HIGH - (0 if i % 2 else drop)) for i in range(n + 1)]


def foot(p, x0, x1):
    along_x(p, ribs(WALL) + [(WALL, 0.18), (FACE, FOOT_TOP), (-FACE, FOOT_TOP), (-WALL, 0.18)], x0, x1, "frame", lv=1)


def coping(p, x0=-HALF, x1=HALF):
    along_x(p, ribs(WALL, STOREY)[::-1] + [(-WALL, 3.818), (-FACE, HEAD_FOOT), (FACE, HEAD_FOOT), (WALL, 3.818)], x0, x1, "frame", lv=1)


def stile(p, s):
    """End stile on the module line at x = s * 2: a fine groove shows the joint of two walls. Half a splice plate on both faces."""
    a, b, c = HALF - STILE, HALF, 0.006
    poly = [(a, -FACE), (b - c, -FACE), (b, -FACE + c), (b, FACE - c), (b - c, FACE), (a, FACE)]
    upright(p, [(s * x, z) for x, z in poly], FOOT_TOP, HEAD_FOOT, "frame", caps=(True, True), lv=1)
    if p.lod == 0:
        for f in (front(p.p), back(p.p)):
            m = s if f.at((1, 0, 0)).x > 0 else -s
            for y in (0.62, 3.38):
                u = sorted((m * (HALF - 0.125), m * (HALF - 0.012)))
                f.span(u, (y - 0.13, y + 0.13), (FACE - 0.006, FACE + 0.006), "steel_mid")
                for d in (-0.075, 0.075):
                    f.screw((m * (HALF - 0.068), y + d, FACE + 0.006), Z, 0.018)


def sheet(p, x0, x1, y0, y1, waves):
    """Trapezoid sheet on the outer face (+z); its ends lie inside girt, coping and stiles."""
    x0, x1 = x0 + 0.006, x1 - 0.006                # never in the plane of the core's or the girt's end
    step = (x1 - x0) / waves
    pts = [(x0, 0.0), (x0, 0.05)]
    for i in range(waves):
        a = x0 + step * i
        pts += [(a + step * 0.17, 0.05), (a + step * 0.27, 0.105), (a + step * 0.73, 0.105), (a + step * 0.83, 0.05)]
    upright(p, pts + [(x1, 0.05), (x1, 0.0)], y0, y1, "sheet", lv=1)


def core(p, x0, x1, y0, y1):
    p.span((x0, x1), (y0, y1), (-0.052, 0.032), "frame_dark2", lv=1)


def kick(p, x0, x1, count):
    """Smooth plates at the foot of the outer face."""
    f, w = front(p.p), (x1 - x0) / count
    for i in range(count):
        pillow(p, f, rect(x0 + w * i + 0.035, x0 + w * (i + 1) - 0.035, 0.245, 0.945), 0.026, 0.084, 0.02, "cassette", lv=1)


def girt(p, x0, x1, y, color, bolts=0):
    p.span((x0, x1), (y - 0.05, y + 0.05), (0.01, 0.121), color, lv=1)
    f = front(p.p)
    for i in range(bolts):
        f.screw((x0 + (x1 - x0) * (i + 0.5) / bolts, y, 0.121), Z, 0.02)


def cassettes(p, x0, x1, rows, count):
    """Pressed cassettes on the inner face (-z)."""
    f, w = back(p.p), (x1 - x0) / count
    for y0, y1 in rows:
        for i in range(count):
            a, b = -(x0 + w * (i + 1)) + 0.03, -(x0 + w * i) - 0.03
            pillow(p, f, rect(a, b, y0, y1), 0.046, 0.092, 0.022, "cassette", lv=1)
            if p.lod == 0:
                m = min(0.12, (y1 - y0) * 0.2)
                pillow(p, f, rect(a + m, b - m, y0 + m, y1 - m), 0.088, 0.108, 0.02, "sheet")


def conduit(p, x0, x1, y, clamps):
    f = back(p.p)
    f.tube((-x1, y, 0.068), (-x0, y, 0.068), 0.021, "safety", 6, lv=0)
    for x in clamps:
        f.span((-x - 0.022, -x + 0.022), (y - 0.036, y + 0.036), (0.046, 0.1), "frame")


# ------------------------------------------------------------------ posts
def post(p, half, y1, body, foot_h, head_h, bolts, y0=HIGH / 2):
    """Square post on the grid node: foot block, fluted shaft, head block. half = half width of the blocks."""
    lod, h, c = p.lod, half, 0.018
    if lod == 2:
        square(p, 0, 0, [(0, y0), (h, y0), (h, y1 - head_h), (0, y1 - head_h)], "frame", lv=2)
        square(p, 0, 0, [(h, y1 - head_h), (h, y1), (0, y1)], "safety", lv=2)
        return

    def block(rows, color):
        loops = [[(u, y, v) for u, v in cut_rect(-d, d, -d, d, c)] for d, y in rows]
        n = 8
        faces = [tuple(range(n))[::-1], tuple(range((len(rows) - 1) * n, len(rows) * n))]
        for k in range(len(rows) - 1):
            faces += [(k * n + i, k * n + (i + 1) % n, (k + 1) * n + (i + 1) % n, (k + 1) * n + i) for i in range(n)]
        put(p, [q for loop in loops for q in loop], faces, color, lv=1)
    if lod == 0:
        block([(h, y0), (h, foot_h - 0.012), (h - 0.012, foot_h)], "frame")
        block([(h - 0.01, y1 - head_h), (h, y1 - head_h + 0.01), (h, y1 - 0.03), (h - 0.03, y1)], "safety")
    else:
        block([(h, y0), (h, foot_h)], "frame")
        block([(h, y1 - head_h), (h, y1)], "safety")
    s, g, d = h - 0.003, 0.075 if h > 0.16 else 0.065, h - 0.014
    pts = []
    for k in range(4):                                     # one side: corner cut, face, flute, face
        a = math.pi / 2 * k
        ca, sa = round(math.cos(a)), round(math.sin(a))
        row = [(s, -s + c), (s, -g), (d, -g + 0.01), (d, g - 0.01), (s, g), (s, s - c)] if lod == 0 else [(s, -s + c), (s, s - c)]
        pts += [(u * ca - v * sa, u * sa + v * ca) for u, v in row]
    upright(p, pts, foot_h - 0.02, y1 - head_h + 0.02, body, lv=1)
    for k in range(4 if lod == 0 else 0):
        a = math.pi / 2 * k
        n = Vector((math.cos(a), 0, math.sin(a)))
        for i in range(bolts):
            y = foot_h + (y1 - head_h - foot_h) * (i + 0.5) / bolts
            p.screw(tuple(n * d + Vector((0, y, 0))), tuple(n), 0.016, "steel_light")


# ------------------------------------------------------------------ slopes (stairs, ramp)
class Slope:
    """Walking line y = rise / run * (z - z0) from z0 to z1."""

    def __init__(self, run, rise):
        self.run, self.rise, self.z0, self.z1 = run, rise, -run / 2, run / 2
        self.k = rise / run
        self.angle = math.atan(self.k)
        self.length = math.hypot(run, rise)

    def y(self, z):
        return self.k * (z - self.z0)

    def frame(self, part):
        """u = x, v = way along the slope from the foot, w = height square to it."""
        c, s = math.cos(self.angle), math.sin(self.angle)
        return Form(part, bone_frame((0, 0, self.z0), X, (0, s, c), (0, c, -s)))

    def beam(self, p, section, color, ends=(None, None), caps=(True, True), lv=None, base=0.0):
        """Section of (x, height over the walking line) drawn up the slope. Whatever hangs below the line starts where it reaches
        y = base, so a part never dips below its foot. ends = function(dy) -> z for the lower and upper end."""
        lower = ends[0] or (lambda d: self.z0 + max(0.0, base - d) / self.k)
        upper = ends[1] or (lambda d: self.z1)
        tube_of(p, [(x, max(base, self.y(lower(d)) + d), lower(d)) for x, d in section], [(x, self.y(upper(d)) + d, upper(d)) for x, d in section], color, caps, lv)

    def box(self, r, name, x, w, v):
        """Collider lying on the slope: x range, height range square to the slope, way along the slope."""
        c, s = math.cos(self.angle), math.sin(self.angle)
        vm, wm = (v[0] + v[1]) / 2, (w[0] + w[1]) / 2
        centre = ((x[0] + x[1]) / 2, vm * s + wm * c, self.z0 + vm * c - wm * s)
        r.slope(name, centre, (x[1] - x[0], w[1] - w[0], v[1] - v[0]), math.degrees(self.angle))


# ------------------------------------------------------------------ sliding leaves (k11, k12): inserts of Kit_DoorFrame
LEAF = 0.75                        # half width: 5 cm more than the opening on either side
LEAF_FOOT, LEAF_TOP = 0.01, 2.65   # 1 cm above the plate, 5 cm above the opening
LEAF_Z = (0.18, 0.24)              # 30 mm in front of foot and coping (0.15), 10 mm in front of a wall post (0.17)
LEAF_HI = (LEAF, 2.79, 0.29)       # with rollers and handles
LEAF_WAY = 1.25                    # the open leaf ends on the module line x = 2; 1.20 m of the opening are free


def both(p):
    """Front and back face of a leaf as (pen, sign of u, function: depth z -> height w on this face)."""
    return ((front(p.p), 1, lambda z: z), (back(p.p), -1, lambda z: -z))


def hangers(p):
    """Two rollers on straps at the head of a leaf."""
    if p.lod == 2:
        return
    a, b = LEAF_Z
    for x in (-0.48, 0.48):
        y = LEAF_TOP + 0.082
        p.solid((x, y, 0), Z, [(0.052, a + 0.006), (0.057, a + 0.014), (0.057, b - 0.022), (0.052, b - 0.014)], "steel_light", 12, lv=1)
        if p.lod == 0:
            p.plate([(x - 0.06, LEAF_TOP - 0.17), (x + 0.06, LEAF_TOP - 0.17), (x + 0.06, LEAF_TOP + 0.02), (x + 0.032, LEAF_TOP + 0.125), (x - 0.032, LEAF_TOP + 0.125),
                     (x - 0.06, LEAF_TOP + 0.02)], b - 0.006, b + 0.012, "steel_mid")
            p.tube((x, y, a + 0.03), (x, y, b + 0.024), 0.02, "frame_dark2")
            for d in (-0.13, -0.05):
                p.screw((x, LEAF_TOP + d, b + 0.012), Z, 0.017)
        else:
            p.span((x - 0.05, x + 0.05), (LEAF_TOP - 0.17, LEAF_TOP + 0.12), (b - 0.018, b + 0.012), "steel_mid", lv=1)


def grip(p, x, y, plate, deep):
    """Pull in a bezel on both faces. plate = (back, front) depth the bezel sits on, deep = how far it may stand out there."""
    for (f, s, w), base, out in zip(both(p), (plate[1], plate[0]), deep):
        lift = lambda t: w(base) + t                       # noqa: E731
        u = sorted((s * (x - 0.075), s * (x + 0.075)))
        f.frame(u, (y - 0.19, y + 0.19), (lift(-0.004), lift(out)), 0.026, "frame_dark2")
        f.tube((s * x, y - 0.18, lift(out * 0.55)), (s * x, y + 0.18, lift(out * 0.55)), 0.016 if out > 0.02 else 0.0075, "safety", 6)
