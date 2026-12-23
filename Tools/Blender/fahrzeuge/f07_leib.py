"""f07 leviathan · trunk: seven swimming segments, travelling loads, clasps, oars, orbit chalice, tail fan, field coils."""
import math

from mathutils import Vector

import fahrzeug_kit as V
from f07_form import (AXIS_Y, BONE, GLOW, HOT, NIGHT, SIDES, bump, clamp, ease, fang, loops, mir, out, oval, pick, polar, sheet, tone, tube, turned)
from fahrzeug_kit import X, Y, Z

# ------------------------------------------------------------------ measures
JOINTS = (1.6, -4.4, -10.0, -15.1, -19.6, -23.5, -26.8)  # front joints of Segment 0..6 on the axis; 6 is the closed tail node
TAIL = -29.6
LOADS, CLASPS, OARS, BENDS = 6, 5, 7, 5                  # segments with a load, with clasps, with oars, oars with a second joint
CLASP_A = (("OR", 56), ("OL", 124), ("UL", -127), ("UR", -53))

_BODY = V.monotone([                                     # z: top, side, bottom radius of the hoops
    (2.0, 7.7, 7.3, 6.5), (-4.4, 7.3, 6.9, 6.2), (-10.0, 6.5, 6.2, 5.6), (-15.1, 5.5, 5.3, 4.8), (-19.6, 4.5, 4.3, 3.95), (-23.5, 3.55, 3.4, 3.1),
    (-26.8, 2.75, 2.6, 2.35), (-29.6, 1.7, 1.6, 1.5)])


def pitch(k):
    return JOINTS[k] - (JOINTS[k + 1] if k + 1 < len(JOINTS) else TAIL)


def body_r(z, a):
    return oval(a, *_BODY(z))


def size(k):
    """Girth of segment k, 1 at the first."""
    return _BODY(JOINTS[k])[1] / 7.2


def front(k):
    return JOINTS[k] - 0.10 * pitch(k)


def rear(k, a):
    """Rear edge of the hoop: a tongue over the spine, a small one under the belly, scalloped between."""
    p = pitch(k)
    return JOINTS[k] - p * (0.585 + 0.43 * bump(a, 90, 17) + 0.12 * bump(a, -90, 16) + 0.15 * (bump(a, 27, 11) + bump(a, 153, 11) + bump(a, -24, 10) + bump(a, 204, 10)))


def hoop_r(k, z, a, f):
    """Skin of the hoop; f = share of its length from the front edge. It flares to the rear, the tongue rises over the next hoop."""
    q = body_r(z, a) * (0.85 + 0.19 * f ** 1.2) + 0.65 * size(k) * bump(a, 90, 11) * ease(f * 1.8)
    q += 1.25 * size(k) * bump(a, 90, 21) * max(0.0, f - 0.45) ** 1.3
    return q + 0.35 * size(k) * bump(a, -90, 15)


# ------------------------------------------------------------------ segments
def hoop(r, g, k):
    lod, m = r.lod, size(k)
    steps = ((0.0, 0.05, 0.16, 0.32, 0.48, 0.64, 0.80, 0.93, 1.0), (0.0, 0.10, 0.45, 0.80, 1.0), (0.0, 0.5, 1.0))[lod]
    rows, colors = [], []
    for j, f in enumerate(steps):
        def row(a, f=f):
            z = front(k) + (rear(k, a) - front(k)) * f
            return polar(hoop_r(k, z, a, f) - (0.16 * m if f == 0 else 0), a, z)
        rows.append(row)
        g0 = f if j == len(steps) - 1 else (f + steps[j + 1]) / 2

        def color(a, g0=g0):
            return tone(0.05 + 0.50 * g0 ** 1.8 + (0.40 if g0 > 0.9 else 0.10 if g0 > 0.8 else 0.0) + 0.18 * bump(a, -90, 55) + 0.14 * g0 * bump(a, 90, 14))
        colors.append(color if j < len(steps) - 1 else tone(0.98))
    thick = 0.20

    def inner(f, extra=0.0):
        def row(a):
            z = front(k) + (rear(k, a) - front(k)) * f
            return polar(hoop_r(k, z, a, f) - body_r(z, a) * (thick + extra) - 0.10, a, z)
        return row
    if lod < 2:
        rows += [inner(0.985, -0.09), inner(0.90), inner(0.45), inner(0.08), inner(0.01, -0.07)]
        colors += [tone(0.45), NIGHT, NIGHT, tone(0.3), tone(0.5)]
    else:
        rows += [inner(0.9), inner(0.1)]
        colors += [NIGHT, NIGHT]
    loops(g, rows, (48, 24, 12), colors)
    thorn(r, g, k)
    for a in (39, 141):                                              # light organs over the oars
        z = JOINTS[k] - 0.33 * pitch(k)
        q, n = 0.42 * m ** 0.5, out(a)
        turned(g, polar(hoop_r(k, z, a, 0.5), a, z), n, [(0, -0.45, NIGHT), (q * 1.35, -0.45, NIGHT), (q * 1.25, 0.10, tone(0.9)), (q * 0.92, 0.15, GLOW), (q * 0.7, 0.30, HOT), (0, 0.42, HOT)], (14, 8, 5), lv=1, squash=(2.0, 0.8))
    if lod < 2:                                                      # spokes that hold the load's field, on the inside
        zc = JOINTS[k] - 0.34 * pitch(k)
        for a in (38, 142, 218, 322):
            q = hoop_r(k, zc, a, 0.5) - body_r(zc, a) * thick
            fang(g, polar(q + 0.1, a, zc), -out(a) + Vector((0, 0, -0.9)), Vector((0, 0, -0.5)), 1.15 * m, 0.34 * m, tone(0.55), GLOW, (6, 4, 3), 1, up=out(a + 90), sink=0.1)


def thorn(r, g, k):
    """Sickle on the spine. It ends in front of the next segment's thorn, so a bend never sticks one into the other."""
    p, m = pitch(k), size(k)
    z0, z1 = JOINTS[k] - (0.20 if k else 0.34) * p, JOINTS[k] - (0.78 if k else 0.84) * p
    h = (2.7, 2.9, 2.6, 2.15, 1.7, 1.3)[k]

    def foot(z):
        f = clamp((front(k) - z) / (front(k) - rear(k, 90)))
        return AXIS_Y + hoop_r(k, z, 90, f) - 0.30 * m

    def fn(u, v):
        a, b = z0 - (z0 - z1 + 0.10 * p) * v ** 1.5, z1 - 0.18 * p * v
        z = a + (b - a) * u
        base = foot(z0 + (z1 - z0) * u)
        return Vector((0, base * (1 - v) + (foot(z1) + h) * v - 0.35 * math.sin(math.pi * u) * v * (1 - v), z))
    sheet(g, fn, (5, 3, 1), (7, 4, 2), lambda u, v: (0.62 - 0.44 * v) * m, *[lambda u, v: GLOW if v > 0.9 and r.lod < 2 else tone(0.15 + 0.85 * v)] * 2, look=X, w=(0.14, 0.05))


def load_place(k):
    return Vector((0, AXIS_Y, JOINTS[k] - (0.83 if k < 5 else 0.62) * pitch(k)))


def load(r, g, k):
    """A swallowed layer on its way: a drop of light between two hoops, held by nothing but the field."""
    q, h = (0.42 if k < 5 else 0.36) * body_r(load_place(k).z, 0), (0.25, 0.25, 0.25, 0.23, 0.21, 0.15)[k] * pitch(k)
    spin = 3

    def swirl(i):
        return lambda a: HOT if math.cos(math.radians(spin * a + 40 * i)) > 0.45 else GLOW
    steps = (20, 42, 66, 90, 114, 138, 160) if r.lod == 0 else (35, 90, 145) if r.lod == 1 else (90,)
    rows = [(0, -h, GLOW)] + [(q * math.sin(math.radians(t)) ** 0.85, -h * math.cos(math.radians(t)), swirl(i)) for i, t in enumerate(steps)] + [(0, h, GLOW)]
    turned(g, load_place(k), Z, rows, (24, 12, 6))
    if r.lod < 2:                                                    # clods of the ground in its skin
        for i in range(6 if r.lod == 0 else 3):
            a, e = 360 / (6 if r.lod == 0 else 3) * i + 20 * k, (-1) ** i * 0.35
            w = math.sqrt(1 - e * e) ** 0.85
            c = load_place(k) + out(a) * q * w * 0.97 + Vector((0, 0, h * e))
            turned(g, c, out(a) + Vector((0, 0, e)), [(0, -0.30 * size(k), NIGHT), (0.40 * size(k), -0.05, NIGHT), (0.30 * size(k), 0.22 * size(k), NIGHT), (0, 0.30 * size(k), NIGHT)], (6, 4, 3), lv=1, squash=(1.7 - 0.25 * (i % 3), 0.75))


# ------------------------------------------------------------------ clasps
def clasp_joint(k, a):
    z = JOINTS[k] - 0.655 * pitch(k)
    return polar(body_r(z, a) * 0.97 + 0.05, a, z)


def clasp_axis(a):
    """+ lifts the rear end of the clasp off the load."""
    return tuple(-Vector(Z).cross(out(a)).normalized())


def clasp(r, g, k, a0):
    """Pair of ribs over the gap behind the hoop, joined at the root; eight of them cage a load and lift as it swells."""
    p, m, z0 = pitch(k), size(k), JOINTS[k] - 0.655 * pitch(k)
    q0 = body_r(z0, a0) * 0.97 + 0.05
    if r.lod == 2:                                       # one broad rib from far away
        tube(g, [(*polar(q0 + (0.42 * math.sin(math.pi * min(1, t * 1.1)) - 0.75 * max(0.0, t) ** 2.2) * m, a0, z0 - 0.385 * p * t), w * m) for t, w in ((0.0, 0.42), (0.5, 0.62), (1.0, 0.10))], tone(0.75), (8, 5, 4), (1, 1, 1), 0.6, up=out(a0))
        return
    tube(g, [(*polar(q0 - (0.08 if r.lod == 0 else 0.17) * m, a0 + e, z0 + 0.02), w * m) for e, w in ((-15.5, 0.10), (-11, 0.26), (0, 0.30), (11, 0.26), (15.5, 0.10))], tone(0.85), (8, 4, 3), (2, 1, 1), up=Z)
    for e in (-1, 1):
        pts = []
        for t, w in ((-0.02, 0.24), (0.22, 0.34), (0.55, 0.27), (0.82, 0.15), (1.0, 0.03)):
            pts.append((*polar(q0 + (0.42 * math.sin(math.pi * min(1, t * 1.1)) - 0.75 * max(0.0, t) ** 2.2) * m, a0 + e * (10.5 - 3.0 * t), z0 - 0.385 * p * t), w * (0.35 + 0.65 * m)))
        tube(g, pts, lambda t: tone(0.35 + 0.65 * t), (8, 5, 3), (3, 1, 1), 0.75, up=out(a0))


# ------------------------------------------------------------------ oars
SPAN = (8.9, 9.4, 9.5, 9.0, 7.6, 6.0, 4.4)              # how far an oar reaches out from its joint
OAR_A = 7.0


def oar_z(k):
    return JOINTS[k] - (0.48 if k == 0 else 0.40 if k == 1 else 0.36 if k < 6 else 0.42) * pitch(k)      # the first one keeps clear of the skull in a curve


def oar_joint(k, s):
    z = oar_z(k)
    return mir(polar(body_r(z, OAR_A) * 1.04 + (0.72 if k == 0 else 0.55), OAR_A, z), s)


def oar_line(k, x):
    """Plan of the oar of segment k at distance x from its joint: leading edge, trailing edge, height."""
    p, S = pitch(k), SPAN[k]
    t = clamp(x / S)
    c = (0.50 if k == 0 else 0.68 if k == 1 else 0.74) * p * (1 - t ** 2.6) ** 0.8 * (1 - 0.16 * t) + 0.05
    lead = oar_z(k) + 0.36 * p - (0.60 * S) * t ** 1.7
    return lead, lead - c, 1.15 * math.sin(math.pi * 0.62 * t) * (S / 9) - 1.0 * t ** 3


def bend_x(k):
    return 0.50 * SPAN[k]


def oar_bend(k, s):
    j, x = oar_joint(k, 1), bend_x(k)
    a, b, y = oar_line(k, x)
    return Vector(((j.x + x) * s, j.y + y, (a + b) / 2))


def oar(r, g, k, s, tip):
    """Side blade of a segment. The rows of oars beat one after the other from the head to the tail: that is what drives the animal."""
    j, S = oar_joint(k, 1), SPAN[k]
    bent = k < BENDS
    x0, x1 = (bend_x(k) + 0.13, S) if tip else (0.22, bend_x(k) - 0.13 if bent else S)

    def fn(u, v):
        x = x0 + (x1 - x0) * u
        a, b, y = oar_line(k, x)
        return Vector(((j.x + x) * s, j.y + y + 0.22 * math.sin(math.pi * v) * (1 - x / S), a + (b - a) * v))

    def skin(u, v):
        t = (x0 + (x1 - x0) * u) / S
        if r.lod < 2 and abs(v - 0.36) < 0.030 and 0.06 < t < 0.90 or r.lod == 0 and abs(v - 0.70) < 0.026 and 0.12 < t < 0.70:
            return GLOW
        return tone(0.06 + 0.62 * t ** 0.8 + 0.40 * v ** 2.5)

    def thick(u, v):
        t = (x0 + (x1 - x0) * u) / S
        return (0.56 - 0.42 * t) * (0.45 + 0.55 * size(k)) * (0.5 + 0.5 * math.sin(math.pi * v ** 0.6))
    parts = (6, 3, 2) if bent else (9, 5, 3)
    sheet(g, fn, parts, (5, 3, 2), thick, skin, lambda u, v: tone(0.30 + 0.5 * v), look=Y, mv=((0.36, 0.028), (0.70, 0.024)) if r.lod == 0 else ((0.36, 0.028),), w=(0.09 if tip or not bent else 0.12, 0.08))
    if not tip:                                          # shoulder
        c, p = oar_joint(k, s), pitch(k)
        z1, z2 = oar_z(k) + 0.36 * p, oar_z(k) - (0.38 if k else 0.24) * p
        w = 0.30 + 0.24 * size(k)
        tube(g, [(c.x, c.y, z1 + 0.10, w * 0.35), (c.x, c.y, z1 - 0.12 * p, w), (c.x, c.y, z2 + 0.14 * p, w * 1.02), (c.x, c.y, z2 - 0.10, w * 0.35)], lambda t: GLOW if t < 0.12 or t > 0.88 else tone(0.45 + 0.3 * t), (10, 6, 4), (3, 2, 1))


# ------------------------------------------------------------------ tail
CHALICE = Vector((0, 13.05, -27.75))
UP = Vector((0, 1.0, -0.22)).normalized()


def node(r, g):
    """Closed tail node: the gullet ends here and turns up into the chalice."""
    lod = r.lod
    zs = ((-27.05, 0.55), (-27.25, 0.86), (-27.7, 0.98), (-28.4, 1.06), (-29.0, 1.12)), ((-29.0, 0.92), (-29.5, 0.90), (-30.2, 0.78), (-30.9, 0.62), (-31.5, 0.34))
    rows, colors = [lambda a: polar(0, 0, -26.95)], [HOT]
    for part, ring in enumerate(zs):
        for j, (z, f) in enumerate(ring):
            if lod == 2 and j in (1, 3):
                continue
            rows.append(lambda a, z=z, f=f, j=j, part=part: polar(body_r(max(z, -29.6), a) * f, a, z - (0.25 * bump(a, 90, 30) if j == len(zs[part]) - 1 else 0)))
            colors.append(GLOW if part == 0 and j == 0 else tone(0.12 + 0.2 * j + 0.1 * part) if j < 4 else GLOW if part == 0 else tone(0.95))
    rows.append(lambda a: polar(0, 0, -31.9))
    loops(g, rows, (32, 18, 8), colors, "poles")
    # chalice stem: flutes that open like a horn
    c = CHALICE
    turned(g, c, UP, [(0, -2.6, NIGHT), (1.45, -2.6, tone(0.15)), (1.08, -1.7, tone(0.35)), (0.98, -0.95, tone(0.6)), (1.18, -0.35, tone(0.85)), (1.42, -0.05, tone(1.0)), (1.40, 0.10, tone(0.9)), (1.18, 0.06, GLOW), (0.90, -0.45, NIGHT), (0, -0.55, NIGHT)],
           (24, 14, 7), wave=lambda a, j: 1 + (0.05 * math.cos(math.radians(8 * a)) if lod == 0 and 1 <= j <= 4 else 0))


LEAVES = 6


def leaf_frame(k):
    a = math.radians(360 / LEAVES * k)
    e2 = Vector(X)
    e1 = UP.cross(e2).normalized()
    n = e2 * math.cos(a) + e1 * math.sin(a)
    return n, CHALICE + n * 1.55 + UP * 0.10


def leaf_axis(k):
    """+ opens the leaf outwards."""
    return tuple(UP.cross(leaf_frame(k)[0]).normalized())


def leaf(r, g, k):
    n, c = leaf_frame(k)
    side = UP.cross(n).normalized()

    def fn(u, v):
        s = 2 * u - 1
        q = 1.55 - 0.10 * v - 1.15 * v ** 2.2
        half = math.radians(27.0) * (1 - v ** 3) ** 0.6 * (0.72 + 0.28 * ease(v / 0.3)) + 0.02
        return CHALICE + (n * math.cos(s * half) + side * math.sin(s * half)) * q + UP * (0.22 + 2.35 * v)
    sheet(g, fn, (5, 3, 1), (6, 3, 1), lambda u, v: 0.20 - 0.09 * v, lambda u, v: GLOW if abs(2 * u - 1) < 0.15 and 0.15 < v < 0.85 else tone(0.3 + 0.7 * v), lambda u, v: GLOW if v > 0.25 else NIGHT, look=n, mu=((0.5, 0.06),) if r.lod == 0 else (), w=(0.12, 0.08), lv=1)


def orbit_lens(r, g):
    """The lens that throws the swallowed layer into orbit."""
    c = CHALICE + UP * 0.72
    turned(g, c, UP, [(0, -0.62, GLOW), (0.45, -0.50, GLOW), (0.78, -0.08, HOT), (0.62, 0.34, HOT), (0.30, 0.78, HOT), (0, 0.98, HOT)], (18, 10, 5))


FAN = ((6.0, 11.2, 4.6), (29.0, 9.0, 3.9), (51.0, 6.8, 3.1))     # elevation, reach, chord
FAN_Z = -30.55


def fan_joint(j, s):
    e = FAN[j][0]
    return mir(polar(1.62, e, FAN_Z), s)


def fan_axis(j, s):
    """+ lifts the blade: about the gullet's axis."""
    return (0, 0, s)


def fan(r, g, j, s):
    e, S, c0 = FAN[j]
    n = out(e)
    n2 = Vector((-n.y, n.x, 0))
    base = polar(1.62, e, FAN_Z)

    def fn(u, v):
        t = u
        lead = 1.05 - 3.55 * t ** 1.35 - 0.10 * j
        c = c0 * (1 - t ** 2.1) ** 0.8 * (0.42 + 0.58 * ease(t / 0.35)) + 0.05
        return mir(base + n * (0.12 + S * t) + n2 * (1.0 * t * t * (S / 11) + 0.12 * math.sin(math.pi * v)) + Vector((0, 0, max(lead - c * v, -34.3 - FAN_Z + 0.25 * t))), s)
    sheet(g, fn, (12, 6, 4), (5, 3, 2), lambda u, v: (0.50 - 0.38 * u) * (0.5 + 0.5 * math.sin(math.pi * v ** 0.6)), lambda u, v: GLOW if r.lod < 2 and abs(v - 0.42) < 0.035 and 0.05 < u < 0.9 else tone(0.08 + 0.62 * u + 0.38 * v ** 2),
          lambda u, v: tone(0.3 + 0.5 * u), look=mir(n2, s), mv=((0.42, 0.032),), w=(0.06, 0.09))


# ------------------------------------------------------------------ stage 3
COIL_K = 3
COIL = Vector((7.15, 18.05, -18.3))
COIL_R = 2.35


def coils(r, g):
    """Stage 3: two field coils on swept pylons above the fourth segment."""
    for s in (-1, 1):
        c = mir(COIL, s)
        axis = Vector((0, 0, 1))
        turned(g, c, axis, [(COIL_R - 0.46, -0.95, GLOW), (COIL_R - 0.42, 0.75, tone(0.35)), (COIL_R - 0.05, 1.30, tone(0.7)), (COIL_R + 0.42, 0.85, tone(0.55)), (COIL_R + 0.50, -0.35, tone(0.85)), (COIL_R + 0.10, -1.55, tone(1.0)), (COIL_R - 0.28, -1.50, tone(0.8))],
               (36, 20, 9), ring=True)
        z0 = JOINTS[COIL_K] - 0.46 * pitch(COIL_K)
        root = polar(hoop_r(COIL_K, z0, 62, 0.4) - 0.5, 62, z0)
        foot = COIL + (root - COIL).normalized() * (COIL_R + 0.15)
        foot = Vector((foot.x, foot.y, COIL.z + 0.1))
        mid = (root + foot) / 2 + Vector((-0.55, 0.45, -0.25))
        tube(g, [(*mir(root, s), 0.62), (*mir(mid, s), 0.44), (*mir(foot, s), 0.40)], lambda t: GLOW if 0.42 < t < 0.5 else tone(0.3 + 0.6 * t), (10, 6, 4), (6, 3, 1), 1.5, up=Z)
        for a in (90, 210, 330):                                     # swept vanes behind the ring
            n = out(a)
            fang(g, c + n * (COIL_R + 0.2) + Vector((0, 0, -0.7)), Vector((0, 0, -1)) + n * 0.42, -n * 0.22, 3.1, 0.34, tone(0.9), GLOW, (8, 5, 3), 2, up=out(a + 90), sink=0.2, steps=(3, 1, 1))


def vortex(r, g, s):
    c = mir(COIL, s)
    turned(g, c, Z, [(0, -0.75, HOT), (0.34, -0.35, HOT), (0.42, 0.15, HOT), (0.22, 0.60, HOT), (0, 0.85, HOT)], (14, 8, 5))
    count = pick(r.lod, 6, 5, 3)
    for j in range(count):
        a0 = 360 / count * j

        def fn(u, v, a0=a0):
            q = 0.30 + (COIL_R - 0.78 - 0.30) * v
            a = math.radians(a0 + s * 62 * v)
            n, t = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
            return c + n * q + t * ((u - 0.5) * 0.62 * s) + Vector((0, 0, (u - 0.5) * 0.7))
        sheet(g, fn, (3, 2, 1), (5, 3, 1), 0.13, lambda u, v: HOT if v < 0.4 else GLOW, GLOW, look=Z, w=(0.2, 0.08))
