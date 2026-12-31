"""Orbital station, arrival node: four doors and the teleporter. Floor lens with a turning iris (ST_PadIris), three rings that rest
in a trench round it (ST_PadRing_01 .. _03, the game lifts and spins them), ducts to four energy pylons in the corners, projector
under the ceiling (ST_PadTop) and a control post on the wall to the cupola with its status light (ST_PadLamp).

Heights: whatever lies inside L.PAD_RADIUS ends at most 6 mm above the floor. The trench is L.TRENCH wide and 9 cm deep."""
import math

from mathutils import Matrix, Vector

import station_layout as L
from sta_innen import DH, DW, WALL, _keys, cross_wall, door_frame, plinth, rack, screen, sign_plate
from station_kit import Pen, X, Y, Z, bone_frame, dice, end_pen, room_pen

ACCENT = {"Cupola": "st_mint", "Tools": "st_orange", "Upgrades": "st_mint", "Quarters": "st_orange"}
KINDS = ("vent", None, "locker", "bags", "drawers", "power", "vent", "locker")      # None = control post
FLOOR = bone_frame((0, 0, 0), X, (0, 0, -1), Y)            # x, y in the floor, z up
SLAB, BED = -0.100, -0.045                                 # floor of the trench, bed of the lens
HOLE = L.TRENCH[1] + 0.066                                 # the floor plates begin here
DUCT = 0.118                                               # half width of the floor ducts
T0, T1 = L.TRENCH


def spun(q, degrees):
    return q.sub(Matrix.Rotation(math.radians(degrees), 4, 'Z'))


def strip(q, inner, outer, z0, z1, color, lv=None):
    """Closed plate between two rows of equally many points (x, y): floor plates with one round side."""
    n = len(inner)
    pts = [*inner, *outer]
    verts = [(x, y, z) for z in (z0, z1) for x, y in pts]
    m, faces = 2 * n, [(0, n, 3 * n, 2 * n), (n - 1, 3 * n - 1, 4 * n - 1, 2 * n - 1)]
    for k in range(n - 1):
        faces += [(k, k + 1, n + k + 1, n + k), (m + k, m + n + k, m + n + k + 1, m + k + 1), (k, m + k, m + k + 1, k + 1), (n + k, n + k + 1, m + n + k + 1, m + n + k)]
    q.put((verts, faces), q.m, color, 0.0, lv=lv)


def hexagon(q, x, y, r, z0, z1, color, cut=0.007, turn=0.0):
    """Six sided stud, a little narrower at the top."""
    c = [(math.cos(math.radians(60 * k + turn)), math.sin(math.radians(60 * k + turn))) for k in range(6)]
    q.loft([[(x + a * s, y + b * s, z) for a, b in c] for s, z in ((r, z0), (r - cut, z1))], color, 0.0, lv=0)


def area(poly):
    return abs(sum(a * d - c * b for (a, b), (c, d) in zip(poly, poly[1:] + poly[:1]))) / 2


def inside(poly, r, n=48):
    """Part of a convex outline inside a circle round the origin."""
    for k in range(n):
        c, s = math.cos(2 * math.pi * k / n), math.sin(2 * math.pi * k / n)
        out = []
        for (a, b), (x, y) in zip(poly, poly[1:] + poly[:1]):
            d, e = a * c + b * s - r, x * c + y * s - r
            if d <= 0:
                out.append((a, b))
            if d * e < 0:
                out.append((a + (x - a) * d / (d - e), b + (y - b) * d / (d - e)))
        poly = [q for i, q in enumerate(out) if math.dist(q, out[i - 1]) > 1e-3]
        if len(poly) < 3:
            return []
    return poly


def band(q, r0, r1, z0, z1, color, n=72, cut=0.004, lv=None):
    """Flat ring with chamfered upper edges."""
    e = 0.0 if q.lod else cut
    q.turned([(r0, z0), (r1, z0), (r1, z1 - e), (r1 - e, z1), (r0 + e, z1), (r0, z1 - e)] if e else [(r0, z0), (r1, z0), (r1, z1), (r0, z1)], color, n, True, lv)


# ------------------------------------------------------------------ floor
def floor(q):
    e = L.NODE_HALF
    f = q.sub(FLOOR)
    s = e + WALL
    f.span((-s, s), (-s, s), (-0.16, SLAB), "st_floor_dark", 0.0, lv=1)
    s -= 0.008
    square = [(-s, -s), (s, -s), (s, s), (-s, s)]
    f.pierced(square, (0, 0), T1 + 0.045, SLAB - 0.02, -0.035, "st_floor_dark", 64, lv=1)
    if q.lod:
        f.pierced([(-e, -e), (e, -e), (e, e), (-e, e)], (0, 0), HOLE, -0.06, 0.0, "st_floor_light", 64, lv=1)
        return
    n = 8
    for i in range(4):
        g = spun(f, 90 * i)                                                     # x = towards a door
        half = DW - 0.006
        ys = [-half + 2 * half * k / 16 for k in range(17)]
        strip(g, [(math.sqrt(HOLE ** 2 - y * y), y) for y in ys], [(e, y) for y in ys], -0.06, 0.0, "st_floor_light")
        for side in (-1, 1):
            a0, a1 = math.asin((DW + 0.006) / HOLE), math.radians(45) - math.asin(DUCT / HOLE)
            arc = [a0 + (a1 - a0) * k / n for k in range(n + 1)]
            y0, y1 = DW + 0.006, e - DUCT * math.sqrt(2)
            # split once: a narrow plate along the trench, a wide one behind it
            out = [(e, y0 + (y1 - y0) * k / n) for k in range(n + 1)]
            inn = [(HOLE * math.cos(a), HOLE * math.sin(a)) for a in arc]
            mid = [Vector(p).lerp(Vector(o), 0.42) for p, o in zip(inn, out)]
            gap = [Vector(p).lerp(Vector(o), 0.435) for p, o in zip(inn, out)]
            for a, b, color in ((inn, mid, "st_floor_light"), (gap, out, "st_floor")):
                strip(g, [(x, y * side) for x, y in a], [(x, y * side) for x, y in b], -0.06, 0.0, color)
        duct(spun(f, 90 * i + 45), i)


def duct(g, i):
    """Cable duct in the floor from the trench to a pylon: x = away from the pad."""
    a, b = HOLE - 0.012, PYLON_R - 0.09
    for s in (-1, 1):
        g.span((a, b), (s * (DUCT - 0.020), s * (DUCT - 0.004)), (-0.05, 0.004), "st_shade", 0.0)
        for y, r, c in ((0.036, 0.011, "st_black"), (0.062, 0.011, "st_orange" if s > 0 else "st_seam")):
            g.tube((a, s * y, -0.026), (b, s * y, -0.026), r, c, 6, chamfer=0, lv=0)
    g.span((a, b), (-0.012, 0.012), (-0.05, -0.014), "glow_mint", 0.0)
    m = 7
    d = (b - a) / m
    for k in range(m):
        x = a + d * (k + 0.5)
        g.span((x - 0.026, x + 0.026), (-DUCT + 0.012, DUCT - 0.012), (-0.024 if k % 2 else -0.022, 0.0), "st_shade" if k % 2 else "st_dark", 0.0)


# ------------------------------------------------------------------ lens, iris, rings
def lens(r, p, q):
    f = q.sub(FLOOR)
    lod0 = f.lod == 0
    f.tube((0, 0, SLAB - 0.02), (0, 0, BED), T0 - 0.03, "st_black", 48, chamfer=0, lv=1)
    # middle: honeycomb of dark glass over the light
    f.turned([(0, BED - 0.01), (0.585, BED - 0.01), (0.585, -0.030), (0, -0.030)], "glow_mint", 48, lv=0)
    if lod0:
        pitch, rows = 0.1085, 6
        for j in range(-rows, rows + 1):
            for i in range(-rows, rows + 1):
                x, y = pitch * (i + j / 2), pitch * j * math.sqrt(3) / 2
                far = max(abs(i), abs(j), abs(i + j))
                if math.hypot(x, y) > 0.61:
                    continue
                cell = [(x + 0.0575 * math.cos(math.radians(60 * k + 30)), y + 0.0575 * math.sin(math.radians(60 * k + 30))) for k in range(6)]
                cell = inside(cell, 0.553)
                if len(cell) < 3 or area(cell) < 0.0012:
                    continue
                cx, cy = sum(a for a, _ in cell) / len(cell), sum(b for _, b in cell) / len(cell)
                f.loft([[(cx + (a - cx) * k, cy + (b - cy) * k, z) for a, b in cell] for k, z in ((1, -0.036), (1, -0.008), (0.88, -0.001))], "st_screen", 0.0, lv=0)
                if math.hypot(x, y) > 0.50:
                    continue
                if far in (0, 2, 4):
                    hexagon(f, x, y, 0.020 if far else 0.032, -0.010, 0.004, "glow_screen" if far == 2 else "glow_mint", 0.003, 30)
        for k in range(6):                                                      # the honeycomb ends in six dark segments
            f.sector([(0.560, -0.036), (0.592, -0.036), (0.592, -0.004), (0.560, -0.004)], 60 * k + 4, 60 * k + 56, "st_black", 10, lv=0)
    else:
        f.tube((0, 0, BED - 0.01), (0, 0, -0.004), 0.585, "st_screen", 32, lv=1)
    band(f, 0.590, 0.632, BED - 0.016, 0.003, "st_metal", 64, lv=0)
    # bed of the iris: light that shows between its blades
    if lod0:
        flat = ((-1, BED - 0.006), (-1, -0.037), (1, -0.037), (1, BED - 0.006))
        for k in range(BLADES):
            swirl(f, 360 / BLADES * (k + 0.5), lambda rad: 0.006 / rad, flat, "glow_mint")
            swirl(f, 360 / BLADES * k, lambda rad: math.radians(6.8), flat, "glow_mint")
    band(f, 1.138, 1.182, BED - 0.016, 0.003, "st_metal", 72, lv=0)
    # outer glass with emitters, light ring, white rim with a scale
    if lod0:
        for k in range(24):
            g = spun(f, 15 * k)
            g.sector([(1.176, BED - 0.008), (1.424, BED - 0.008), (1.424, -0.003), (1.176, -0.003)], 0.35, 14.65, "st_screen", 4)
            for a, r1, c in ((3.6, 1.235, "st_seam"), (7.5, 1.235, "st_dark"), (11.4, 1.235, "st_seam"), (5.5, 1.300, "st_dark"), (9.5, 1.300, "glow_screen" if k % 2 else "st_dark"), (7.5, 1.365, "glow_mint")):
                t = math.radians(a)
                hexagon(g, r1 * math.cos(t), r1 * math.sin(t), 0.027, -0.012, 0.004, c, 0.005, a)
    else:
        f.hoop((0, 0, 0), Z, 1.176, 1.424, BED - 0.01, -0.003, "st_screen", 72, lv=1)
    band(f, 1.420, 1.506, BED - 0.016, -0.008, "st_shade", 72, lv=0)
    if lod0:
        for k in range(48):
            f.sector([(1.434, -0.016), (1.488, -0.016), (1.488, -0.003), (1.484, 0.002), (1.438, 0.002), (1.434, -0.003)], 7.5 * k + 0.7, 7.5 * k + 6.8, "glow_mint", 1)
    else:
        f.hoop((0, 0, 0), Z, 1.430, 1.490, BED - 0.01, 0.002, "glow_mint", 72, lv=1)
    band(f, 1.500, T0, SLAB - 0.01, 0.004, "st_white", 84, lv=1)
    if lod0:
        for k in range(72):
            major = k % 6 == 0
            g = spun(f, 5 * k)
            if k % 18 == 9:
                continue
            g.span((1.512, 1.560 if major else 1.532), (-0.004, 0.004) if not major else (-0.009, 0.009), (-0.004, 0.0072), "st_orange" if major else "st_seam", 0.0)
        for k in range(12):
            a = math.radians(30 * k + 7.5)
            f.screw((1.580 * math.cos(a), 1.580 * math.sin(a), 0.004), Z, 0.017, "st_dark")
    # trench: lining, stators, outer rim
    f.hoop((0, 0, 0), Z, T0 - 0.02, T1 + 0.02, SLAB - 0.016, -0.088, "st_black", 72, lv=0)
    if lod0:
        for k in range(48):
            f.sector([(T0 + 0.022, -0.092), (T1 - 0.022, -0.092), (T1 - 0.022, -0.072), (T0 + 0.022, -0.072)], 7.5 * k + 0.8, 7.5 * k + (3.0 if k % 2 else 4.8), "glow_mint" if k % 2 else "st_foil_dark", 1)
    band(f, T1, HOLE - 0.006, SLAB - 0.01, 0.004, "st_frame", 84, lv=1)            # dark steel collar, warning stripes towards the four doors
    if lod0:
        for k in range(4):
            f.sector([(T1 + 0.012, -0.004), (HOLE - 0.018, -0.004), (HOLE - 0.018, 0.0085), (T1 + 0.012, 0.0085)], 90 * k - 18, 90 * k + 18, "st_hazard", 8)
        for k in range(48):
            if min(k % 12, 12 - k % 12) <= 2:
                continue
            if k % 6 == 3:                                                      # the corners, where the ducts begin
                g = spun(f, 7.5 * k)
                g.span((T1 + 0.012, HOLE - 0.016), (-0.10, 0.10), (-0.004, 0.0085), "st_dark", 0.0)
                g.span((T1 + 0.024, T1 + 0.040), (-0.07, 0.07), (0.002, 0.0125), "glow_mint", 0.0)
            else:
                g = spun(f, 7.5 * k)
                g.span((T1 + 0.014, HOLE - 0.020), (-0.010, 0.010), (-0.004, 0.0075), "st_orange" if k % 2 else "st_seam", 0.0)


BLADES, TWIST = 9, 52.0


def swirl(f, a0, half, section, color, r0=0.664, r1=1.104, steps=8):
    """Curved strip between two radii. half = function(radius) -> half width in radians, section = ((side -1 .. 1, z), ...)."""
    verts, faces, c = [], [], len(section)
    for i in range(steps + 1):
        rad = r0 + (r1 - r0) * i / steps
        a, h = math.radians(a0 + TWIST * i / steps), half(rad)
        verts += [(rad * math.cos(a + s * h), rad * math.sin(a + s * h), z) for s, z in section]
    for i in range(steps):
        a, b = c * i, c * (i + 1)
        faces += [(a + j, a + (j + 1) % c, b + (j + 1) % c, b + j) for j in range(c)]
    faces += [tuple(range(c))[::-1], tuple(range(c * steps, c * steps + c))]
    f.put((verts, faces), f.m, color, 0.0, lv=0)


def iris(r):
    """Shut at rest: only thin lines of light between the blades. A turn by 60 degrees either way is one and a half blades, then the
    gaps stand over the wide lights of the bed (see lens)."""
    t = r.moving("ST_PadIris", (0, 0, 0), None, "Turn", Y, 60.0, "pad_iris", "turns while the teleporter charges", True)
    f = Pen(t, None, True).sub(FLOOR)
    band(f, 0.640, 0.676, -0.030, 0.002, "st_metal", 64, lv=0)
    band(f, 1.092, 1.130, -0.030, 0.002, "st_metal", 72, lv=0)
    if f.lod:
        f.hoop((0, 0, 0), Z, 0.642, 1.128, -0.040, 0.001, "st_dark", 64, lv=1)
        return
    for k in range(BLADES):
        # the blades lean like a fan of sheets
        swirl(f, 360 / BLADES * k, lambda rad: math.radians(12.5) + 0.004 / rad, ((-1, -0.026), (-1, -0.015), (-0.42, -0.002), (1, -0.009), (1, -0.026)), "st_floor_dark" if k % 2 else "st_dark")
        a = math.radians(360 / BLADES * k + TWIST)                              # joint of the blade in the outer rim
        f.tube((1.111 * math.cos(a), 1.111 * math.sin(a), -0.004), (1.111 * math.cos(a), 1.111 * math.sin(a), 0.0055), 0.015, "st_orange", 8, chamfer=0, lv=0)


def rings(r):
    for i, (r0, r1) in enumerate(L.PAD_RINGS):
        t = r.moving(f"ST_PadRing_{i + 1:02d}", (0, 0, 0), None, "Slide", Y, L.PAD_LIFT[i], "pad_ring", "rises out of the floor and turns about y")
        f = Pen(t, None, True).sub(FLOOR)
        low, top, m = -0.060, -0.004, (r0 + r1) / 2
        if f.lod:
            f.hoop((0, 0, 0), Z, r0, r1, low, top, "st_white", 72, lv=1)
            continue
        # H section: white shells above and below a dark web, light in the channel on both sides and on top
        e = 0.005
        f.turned([(r0, top - 0.018), (r1, top - 0.018), (r1, top - e), (r1 - e, top), (r0 + e, top), (r0, top - e)], "st_white", 96, True, lv=0)
        f.turned([(r0, low + e), (r0 + e, low), (r1 - e, low), (r1, low + e), (r1, low + 0.018), (r0, low + 0.018)], "st_white", 96, True, lv=0)
        f.hoop((0, 0, 0), Z, r0 + 0.007, r1 - 0.007, low + 0.012, top - 0.012, "glow_mint", 96, lv=0)
        parts = (8, 10, 12)[i]
        for k in range(parts):
            g = spun(f, 360 / parts * k)
            half = 4.6 / m * 2.2
            g.sector([(r0 - 0.003, low + 0.004), (r1 + 0.003, low + 0.004), (r1 + 0.003, top - 0.004), (r1 - 0.004, top + 0.003), (r0 + 0.004, top + 0.003), (r0 - 0.003, top - 0.004)],
                     -half, half, "st_shade" if k % 2 else "st_dark", 4)
            g.sector([(m - 0.008, top - 0.004), (m + 0.008, top - 0.004), (m + 0.008, top + 0.0062), (m - 0.008, top + 0.0062)], -half * 0.55, half * 0.55, "st_orange" if k % 2 == 0 else "glow_mint", 2)
            g.sector([(m - 0.005, top - 0.004), (m + 0.005, top - 0.004), (m + 0.005, top + 0.0032), (m - 0.005, top + 0.0032)], half + 2.5, 360 / parts - half - 2.5, "glow_mint", 8)


# ------------------------------------------------------------------ pylons
PYLON_R = L.PYLON * math.sqrt(2)


def pylon(q, i):
    """Slim energy pylon in a corner, from the end of the floor duct to the ceiling. x = towards the pad, z up."""
    h = L.NODE_HIGH
    a = math.radians(90 * i + 45)
    d = Vector((-math.cos(a), 0, math.sin(a)))
    f = q.sub(bone_frame((-d.x * PYLON_R, 0, -d.z * PYLON_R), d, Vector(Y).cross(d), Y))
    f.turned([(0, -0.02), (0.138, -0.02), (0.138, 0.055), (0.122, 0.075), (0.122, 0.24), (0.092, 0.33), (0.092, 0.42), (0, 0.42)], "st_white", 16, lv=1)
    f.turned([(0, 2.46), (0.092, 2.46), (0.092, 2.56), (0.122, 2.65), (0.122, h - 0.10), (0.138, h - 0.08), (0.138, h + 0.01), (0, h + 0.01)], "st_white", 16, lv=1)
    f.tube((0, 0, 0.40), (0, 0, 2.48), 0.040, "glow_mint", 12, chamfer=0, lv=1)
    if f.lod:
        return
    n = 7
    for k in range(4):                                                          # uprights round the light
        c, s = math.cos(math.radians(90 * k + 45)), math.sin(math.radians(90 * k + 45))
        f.sub(Matrix.Rotation(math.radians(90 * k + 45), 4, 'Z')).span((0.058, 0.082), (-0.017, 0.017), (0.41, 2.47), "st_white", 0.005)
    for k in range(n):
        z = 0.60 + (2.28 - 0.60) * k / (n - 1)
        f.turned([(0.034, z - 0.022), (0.088, z - 0.022), (0.094, z - 0.012), (0.094, z + 0.012), (0.088, z + 0.022), (0.034, z + 0.022)], "st_frame", 12, True)
        if k % 3 == 0:
            f.hoop((0, 0, z), Z, 0.088, 0.0985, -0.006, 0.006, "st_orange", 16)
    for z, c in ((0.385, "st_orange"), (2.495, "st_orange")):
        f.hoop((0, 0, z), Z, 0.086, 0.099, -0.012, 0.012, c, 16)
    f.hoop((0, 0, 0.125), Z, 0.116, 0.1265, -0.010, 0.010, "glow_mint", 16)
    f.hoop((0, 0, h - 0.16), Z, 0.116, 0.1265, -0.010, 0.010, "glow_mint", 16)
    f.box((0.119, 0, 0.19), (0.016, 0.075, 0.06), "st_dark", bevel=0)
    for k in range(3):
        f.box((0.127, -0.022 + 0.022 * k, 0.19), (0.008, 0.012, 0.036), ("glow_mint", "glow_mint", "glow_orange")[k], bevel=0)
    for z in (0.92, 1.76):                                                      # brackets to the corner post
        f.span((-0.34, -0.07), (-0.022, 0.022), (z - 0.018, z + 0.018), "st_frame", 0.0)
        f.box((-0.075, 0, z), (0.050, 0.10, 0.07), "st_dark", bevel=0)
    for s in (-1, 1):
        f.rail([(-0.10, s * 0.03, 0.28), (-0.17, s * 0.06, 0.28), (-0.17, s * 0.06, 2.66), (-0.10, s * 0.03, 2.66)], 0.012, "st_black" if s > 0 else "st_orange", 0.05, 6)


# ------------------------------------------------------------------ ceiling
def projector(r, p, q):
    """Hangs over the pad; its lower lens face looks down on it. Frame: z = down from the ceiling."""
    h = L.NODE_HIGH
    c = q.sub(bone_frame((0, h, 0), X, Z, (0, -1, 0)))
    drop = h - L.PADTOP_Y
    c.turned([(1.30, -0.01), (1.30, 0.040), (1.275, 0.062), (0.30, 0.062), (0.30, -0.01)], "st_white", 72, True, lv=1)
    c.turned([(0.62, 0.05), (0.62, 0.085), (0.56, 0.105), (0.50, 0.21), (0.50, 0.275), (0.55, 0.300), (0.55, drop - 0.035), (0.525, drop + 0.012), (0.455, drop + 0.012),
              (0.440, drop - 0.03), (0, drop - 0.03), (0, 0.05)], "st_white", 48, lv=1)
    c.tube((0, 0, drop - 0.05), (0, 0, drop - 0.012), 0.446, "st_screen", 28, chamfer=0, lv=1)
    if c.lod:
        c.hoop((0, 0, 0), Z, 1.05, 1.22, 0.05, 0.085, "glow_panel", 48, lv=1)
        return
    # room light: twelve panes in a trough
    band(c, 1.020, 1.250, 0.05, 0.078, "st_shade", 72, lv=0)
    for k in range(12):
        c.sector([(1.055, 0.07), (1.215, 0.07), (1.215, 0.086), (1.209, 0.092), (1.061, 0.092), (1.055, 0.086)], 30 * k + 1.4, 30 * k + 28.6, "glow_panel", 6)
        g = spun(c, 30 * k)
        g.span((1.030, 1.240), (-0.013, 0.013), (0.07, 0.100), "st_seam", 0.0)
        g.screw((1.274, 0.06, 0.0610), Z, 0.017, "st_dark")
    # heat fins under a guard ring
    for k in range(40):
        g = spun(c, 9 * k + 4.5).sub(bone_frame((0, 0, 0), X, Z, (0, -1, 0)))
        g.plate([(0.470, 0.045), (0.930, 0.045), (0.930, 0.110), (0.700, 0.215), (0.470, 0.240)], -0.004, 0.004, "st_metal", 0.0, lv=0)
    c.hoop((0, 0, 0), Z, 0.905, 0.945, 0.052, 0.125, "st_frame", 72, 0.006)
    c.hoop((0, 0, 0.19), Z, 0.690, 0.715, 0.0, 0.034, "st_seam", 64)
    # collar and lens
    c.hoop((0, 0, 0.335), Z, 0.540, 0.562, -0.016, 0.016, "st_orange", 48)
    for k in range(24):
        a = math.radians(15 * k)
        c.sector([(0.540, 0.300), (0.558, 0.300), (0.558, 0.312), (0.540, 0.312)], 15 * k + 2, 15 * k + 9, "st_dark", 1)
    for k in range(6):
        a = math.radians(60 * k + 15)
        c.screw((0.490 * math.cos(a), 0.490 * math.sin(a), drop + 0.012), Z, 0.017, "st_dark")
    band(c, 0.395, 0.450, drop - 0.03, drop + 0.004, "st_metal", 48, lv=0)
    band(c, 0.300, 0.318, drop - 0.03, drop - 0.006, "st_seam", 40, 0.002, lv=0)
    for k in range(7):                                                          # one emitter in the middle, six round it
        a, far = math.radians(60 * k), 0.0 if k == 6 else 0.215
        x, y, w = far * math.cos(a), far * math.sin(a), 0.095 if k == 6 else 0.066
        c.sub(Matrix.Translation(Vector((x, y, 0)))).turned([(w - 0.018, drop - 0.03), (w, drop - 0.03), (w, drop - 0.008), (w - 0.006, drop - 0.002), (w - 0.018, drop - 0.002)], "st_metal", 20, True)
        c.tube((x, y, drop - 0.03), (x, y, drop if k == 6 else drop - 0.006), w - 0.024, "glow_mint", 16, chamfer=0, lv=0)
    for k in range(6):
        a = math.radians(60 * k + 30)
        hexagon(c, 0.355 * math.cos(a), 0.355 * math.sin(a), 0.022, drop - 0.02, drop - 0.004, "glow_screen", 0.003, 0)
    # conduits along the ceiling to the pylons
    for k in range(4):
        g = spun(c, 90 * k + 45)
        g.box((1.31, 0, 0.040), (0.15, 0.24, 0.090), "st_shade", bevel=0)
        g.box((1.31, 0, 0.086), (0.09, 0.16, 0.012), "st_dark", bevel=0)
        g.box((1.31, 0, 0.0925), (0.012, 0.11, 0.009), "glow_mint", bevel=0)
        for y, rad, col in ((-0.075, 0.020, "st_black"), (0.0, 0.028, "st_cloth"), (0.075, 0.020, "st_orange")):
            g.tube((1.36, y, 0.064), (PYLON_R - 0.10, y * 0.9, 0.064), rad, col, 8, chamfer=0, lv=0)
        for x in (1.50, 2.12, 2.45, 2.80):
            g.box((x, 0, 0.050), (0.055, 0.225, 0.100), "st_frame", bevel=0)
    r.anchor("ST_PadTop", (0, L.PADTOP_Y, 0), p)


# ------------------------------------------------------------------ control post
def control_post(r, p, f):
    """Desk of the teleporter in the place of a wall rack (frame on the wall, z into the room)."""
    half = 0.44
    plinth(f, -half + 0.03, half - 0.03, 0.265)
    f.plate_side([(-0.02, 0.10), (0.30, 0.10), (0.34, 0.17), (0.34, 0.72), (0.45, 0.90), (0.46, 0.975), (0.18, 1.08), (-0.02, 1.08)], -half, half, "st_white", 0.012, lv=1)
    f.plate_side([(-0.02, 1.07), (0.15, 1.07), (0.10, 1.92), (0.16, 1.98), (0.16, 2.50), (0.12, 2.54), (-0.02, 2.54)], -half + 0.005, half - 0.005, "st_shell", 0.012, lv=1)
    y0 = L.PADLAMP_Y
    spot = tuple(f.at((0, y0, 0.18)))
    if f.lod == 0:
        a = math.atan2(0.105, 0.28)
        g = f.sub(bone_frame((0, 1.0275, 0.32), X, (0, math.sin(a), -math.cos(a)), (0, math.cos(a), math.sin(a))))
        g.box((0, 0, 0.004), (0.80, 0.25, 0.026), "st_shade", bevel=0)
        rnd = dice("pad-post")
        _keys(g, rnd, -0.27, 0.01, 0.022, 5, 4, 0.042)
        g.tube((0.02, 0.0, 0.010), (0.02, 0.0, 0.026), 0.090, "st_dark", 12, chamfer=0)          # dial with a ring of light
        g.hoop((0.02, 0.0, 0.0), Z, 0.062, 0.074, 0.018, 0.031, "glow_mint", 24)
        g.tube((0.02, 0.0, 0.020), (0.02, 0.0, 0.050), 0.040, "st_metal", 12, chamfer=0)
        g.box((0.02, 0.022, 0.050), (0.008, 0.026, 0.010), "st_orange", bevel=0)
        for k in range(3):                                                      # three sliders, one per ring
            x = 0.20 + 0.065 * k
            g.box((x, 0, 0.019), (0.016, 0.19, 0.012), "st_black", bevel=0)
            g.box((x, -0.05 + 0.05 * k, 0.029), (0.040, 0.026, 0.026), "st_orange" if k == 1 else "st_white", bevel=0)
            g.box((x, 0.108, 0.018), (0.030, 0.010, 0.012), "glow_mint", bevel=0)
        t = math.atan2(0.05, 0.85)
        u = f.sub(bone_frame((0, 1.50, 0.1247), X, (0, math.cos(t), -math.sin(t)), (0, math.sin(t), math.cos(t))))
        screen(u, 0, 0, 0.76, 0.62, 0.016, "pad-post")
        f.span((-half + 0.09, half - 0.09), (0.24, 0.66), (0.33, 0.358), "st_shell", 0.008)
        f.louvre((-0.26, 0.26), (0.29, 0.47), (0.350, 0.380), 5, "st_seam", "st_shade", "st_black")
        f.handle((-0.18, 0.575, 0.358), (0.18, 0.575, 0.358), (0, 0, 0.040), 0.011, "st_metal")
        for s in (-1, 1):
            f.box((s * (half - 0.045), 0.44, 0.338), (0.034, 0.44, 0.016), "st_mint", bevel=0)
            f.handle((s * 0.395, 1.20, 0.142), (s * 0.395, 1.78, 0.108), (0, 0, 0.050), 0.011, "st_orange")
        # housing of the status light
        f.tube((0, y0, 0.15), (0, y0, 0.176), 0.178, "st_frame", 24, chamfer=0.006)
        f.hoop((0, y0, 0.0), Z, 0.150, 0.176, 0.17, 0.192, "st_shade", 32)
        for s in (-1, 1):
            f.louvre((s * 0.31 - 0.085, s * 0.31 + 0.085), (y0 - 0.13, y0 + 0.13), (0.155, 0.180), 6, "st_seam", "st_shade", "st_black")
    lamp = r.part("ST_PadLamp", spot)
    g = Pen(lamp, f.m, True)
    g.tube((0, y0, 0.170), (0, y0, 0.200), 0.062, "glow_lamp", 16, chamfer=0.004, lv=1)
    g.hoop((0, y0, 0.0), Z, 0.092, 0.132, 0.170, 0.194, "glow_lamp", 32, lv=0)


# ------------------------------------------------------------------ passages and sliding doors
def passage(q, a, b):
    """Lined passage to a room (frame of the room behind it) with a slot in both sides for the leaves of the door."""
    a, b = a - 0.012, b + 0.012
    s0, s1 = L.DOOR_AT - 0.048, L.DOOR_AT + 0.048
    q.span((-DW - 0.10, DW + 0.10), (-0.165, -0.032), (a, b), "st_floor_dark", 0.0, lv=1)
    for w0, w1 in ((a + 0.005, s0 - 0.004), (s1 + 0.004, 3.46), (3.47, b - 0.005)) if q.lod == 0 else ((a + 0.005, s0 - 0.004), (s1 + 0.004, b - 0.005)):
        q.span((-DW, DW), (-0.055, 0.0), (w0, w1), "st_floor", 0.006, lv=1)
    q.span((-DW, DW), (-0.050, 0.003), (s0, s1), "st_dark", 0.0, lv=1)          # threshold
    if q.lod == 0:                                                              # warning stripes at both ends
        for w0 in (a + 0.030, b - 0.130):
            q.span((-DW + 0.02, DW - 0.02), (-0.02, 0.005), (w0, w0 + 0.10), "st_hazard", 0.0)
    for s in (-1, 1):
        q.span((s * DW, s * (DW + 0.09)), (-0.12, DH + 0.05), (a, s0), "st_white", 0.0, lv=1)
        q.span((s * DW, s * (DW + 0.09)), (-0.12, DH + 0.05), (s1, b), "st_white", 0.0, lv=1)
        # cassette the open leaf stands in
        u0, u1 = DW + 0.082, DW + 1.00
        for w0, w1 in ((s0 - 0.030, s0 - 0.004), (s1 + 0.004, s1 + 0.030)):
            q.span((s * u0, s * u1), (-0.09, DH + 0.040), (w0, w1), "st_black", 0.0, lv=0)
        q.span((s * (u1 - 0.030), s * (u1 + 0.004)), (-0.08, DH + 0.030), (s0 - 0.020, s1 + 0.020), "st_black", 0.0, lv=0)
        q.span((s * (DW + 0.006), s * (u1 - 0.010)), (-0.075, -0.012), (s0 - 0.016, s1 + 0.016), "st_black", 0.0, lv=0)
        q.span((s * (DW + 0.006), s * (u1 - 0.010)), (DH + 0.006, DH + 0.024), (s0 - 0.016, s1 + 0.016), "st_black", 0.0, lv=0)
        if q.lod == 0:
            for i in range(3):                                                  # ribs of the bellows, let into the wall
                w = 3.10 + 0.40 * i
                q.span((s * (DW - 0.004), s * (DW + 0.02)), (0.02, DH - 0.02), (w - 0.035, w + 0.035), "st_frame", 0.0)
            for w in (s0 - 0.022, s1 + 0.022):                                  # lips of the slot
                q.span((s * (DW - 0.004), s * (DW + 0.02)), (0.02, DH - 0.02), (w - 0.010, w + 0.010), "st_dark", 0.0)
    q.span((-DW, DW), (DH, DH + 0.09), (a, b), "st_white", 0.0, lv=1)
    q.box((0, DH - 0.004, 3.47), (0.5, 0.02, 1.0), "glow_panel", bevel=0, lv=0)


def doors(r, room):
    """Two leaves per passage; at rest they stand open in their cassettes, the game slides them L.DOOR_SLIDE towards the middle."""
    accent = ACCENT[room.name]
    glow = "glow_orange" if accent == "st_orange" else "glow_mint"
    lo, hi, u0, u1 = 0.009, DH - 0.010, DW + 0.002, DW + 0.892
    for name, s in (("L", -1), ("R", 1)):
        way = tuple(c + 0.0 for c in L.turn(room, -s, 0, 0))
        t = r.moving(f"ST_Door_{room.name}_{name}", L.place(room, s * L.DOOR_PIVOT, 0, L.DOOR_AT), None, "Slide", way, L.DOOR_SLIDE,
                     f"door_{room.name.lower()}", "rest = open; closes towards the middle of the passage")
        q = room_pen(t, room).move(0, 0, L.DOOR_AT)
        q.span((s * (u0 + 0.012), s * u1), (lo, hi), (-0.022, 0.022), "st_shell", 0.0, lv=1)
        if q.lod:
            continue
        q.span((s * u0, s * (u0 + 0.040)), (lo + 0.004, hi - 0.004), (-0.026, 0.026), "st_black", 0.0)
        for e in (-1, 1):
            f = q.sub(bone_frame((0, 0, 0), (e, 0, 0), Y, (0, 0, e)))           # z away from the leaf
            k = s * e

            def x(v):
                return k * v
            for v0, v1, c in ((0.16, 0.86, "st_white"), (1.52, 2.36, "st_white")):
                f.plate([(x(u0 + 0.13), v0), (x(u1 - 0.05), v0), (x(u1 - 0.05), v1), (x(u0 + 0.13), v1), (x(u0 + 0.07), v1 - 0.06), (x(u0 + 0.07), v0 + 0.06)], 0.018, 0.031, c, 0.0, lv=0)
            f.plate([(x(u0 + 0.07), 0.95), (x(u1 - 0.05), 0.95), (x(u1 - 0.05), 1.43), (x(u0 + 0.07), 1.43)], 0.018, 0.028, "st_shade", 0.0, lv=0)
            f.plate([(x(u0 + 0.077), 1.12), (x(u1 - 0.057), 1.12), (x(u1 - 0.057), 1.26), (x(u0 + 0.077), 1.26)], 0.024, 0.033, accent, 0.0, lv=0)
            f.box((x(u0 + 0.054), 1.25, 0.022), (0.010, 2.10, 0.014), glow, bevel=0)
            f.box((x(u0 + 0.16), 1.19, 0.032), (0.050, 0.26, 0.010), "st_dark", bevel=0)
            for i in range(4):
                f.box((x(u0 + 0.30 + 0.12 * i), 0.30, 0.031), (0.030, 0.16, 0.010), "st_seam", bevel=0)
            for v in (0.24, 2.28):
                f.screw((x(u1 - 0.10), v, 0.031), Z, 0.017, "st_dark")


# ------------------------------------------------------------------ the room
def build(r):
    p = r.part("ST_In_Arrival")
    q = Pen(p, None, True)
    e, h = L.NODE_HALF, L.NODE_HIGH
    floor(q)
    q.span((-e, e), (h, h + WALL), (-e, e), "st_shell", 0.0, lv=1)
    if q.lod == 0:
        for room in L.ROOMS:                                                    # two arrows to every door
            f = room_pen(p, room)
            g = f.sub(bone_frame((0, 0, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)))
            for i in range(2):
                w = 1.96 + i * 0.17
                g.plate([(-0.34, w), (0, w + 0.16), (0.34, w), (0.34, w + 0.08), (0, w + 0.24), (-0.34, w + 0.08)], -0.005, 0.02, "st_white" if i else ACCENT[room.name], 0.0)
        c = q.sub(bone_frame((0, h, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)))
        for i in range(4):
            for k in range(4):
                c.panel((-e + 1.25 * i, -e + 1.25 * (i + 1)), (-e + 1.25 * k, -e + 1.25 * (k + 1)), (-0.02, 0.022), "st_white", bevel=0.008, rivets=True)
    lens(r, p, q)
    iris(r)
    rings(r)
    projector(r, p, q)
    for i in range(4):
        pylon(q, i)
    for i, room in enumerate(L.ROOMS):
        f = room_pen(p, room)
        cross_wall(f, e, h, 0, e, True, 1)
        passage(f, e, room.a)
        doors(r, room)
        g = end_pen(p, room, e, True)
        door_frame(g, accent=ACCENT[room.name], glow="glow_orange" if ACCENT[room.name] == "st_orange" else "glow_mint")
        sign_plate(g, accent=ACCENT[room.name])
        for s in (-1, 1):
            kind = KINDS[i * 2 + (s > 0)]
            if kind:
                rack(g.move(s * 1.57, 0, 0), 0.90, 2.52, kind, f"arrival{i}{s}", 0.24)
            else:
                control_post(r, p, g.move(s * 1.57, 0, 0))
            if g.lod == 0:                                                      # wall above the racks and behind the pylons
                g.panel(tuple(sorted((s * 1.14, s * 2.03))), (2.56, 2.96), (-0.01, 0.05), "st_white", bevel=0.01, rivets=True)
                for y0, y1 in ((0.02, 0.98), (0.98, 1.98), (1.98, 2.96)):
                    g.panel(tuple(sorted((s * 2.04, s * 2.392))), (y0, y1), (-0.01, 0.022), "st_shell", bevel=0.0)
    for sx in (-1, 1):                                                          # corner posts behind the pylons
        for sz in (-1, 1):
            q.span((sx * 2.410, sx * 2.51), (-0.03, h + 0.012), (sz * 2.410, sz * 2.51), "st_frame", 0.0, lv=1)
    for s in (-1, 1):                                                           # steel beams between them over the doors
        q.span((s * 2.402, s * 2.51), (h - 0.094, h + 0.016), (-2.515, 2.515), "st_frame", 0.006, lv=1)
        q.span((-2.495, 2.495), (h - 0.088, h + 0.036), (s * 2.406, s * 2.5075), "st_frame", 0.006, lv=1)
    r.anchor("ST_Pad", (0, 0, 0), p, (0, 0, -1))
    r.anchor("ST_Crew_01", (1.85, 0, 1.85), p, (-1, 0, -1))
    for name, (room, w, node) in L.SIGNS.items():
        if node:
            r.anchor(name, L.place(room, 0, L.SIGN_Y, w - 0.045), p, L.turn(room, 0, 0, -1))
