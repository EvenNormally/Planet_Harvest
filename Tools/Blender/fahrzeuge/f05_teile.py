"""f05 drift collector · the shapes of every part (called by f05_driftcollector.build once per level of detail)."""
import math

from mathutils import Vector

from fahrzeug_kit import K, X, Y, Z, Hull, smooth
from f05_form import Form, lerp, mir, rows_of
from f05_mass import (ARC, BACK, BOAT, BUBBLES, CAGE_R, CUTS, FANG_R, FANG_Z, FEATHERS, FIN_AT, FOOT, GAP, GLOW, GRIP, HEAD, HEART, INNER_R, IRIS, IRIS_R,
                      IRIS_Z, LEAF, LENS, LENS_LOW, LENS_R, MOUTH, MOUTH_R, REAR, REAR_R, RING, RING_R, SEAT_POINT, SEGMENTS, SIDE, SIDE_R, SPIKES, STRUT_SEAT, TAIL,
                      THROAT, VALVE, VALVE_R, VALVES, WHIRL, cell, collar, rib, segment_mid, strut_joints)

UP = Vector(Y)


def ray(deg, r=1.0):
    """Direction in the plane of the mouth: 0 = +x, 90 = up."""
    return Vector((math.cos(math.radians(deg)) * r, math.sin(math.radians(deg)) * r, 0))


def flat(deg, r=1.0):
    """Direction on the level: 0 = +z, 90 = +x."""
    return Vector((math.sin(math.radians(deg)) * r, 0, math.cos(math.radians(deg)) * r))


# ------------------------------------------------------------------ quilted body: plates, seams and channels in ONE closed skin
def ring_of(half, lod):
    """Full section from its right half. half = rows (angle -90 … 90, height over the hull, colour up to the next row[, level])."""
    rows = rows_of(half, lod, 3)
    right = list(rows)
    left = [(180 - rows[i][0], rows[i][1], rows[i - 1][2]) for i in range(len(rows) - 1, 0, -1)]
    left[0] = (90 + 1e-4, rows[-1][1], rows[-2][2])
    return right[:-1] + left                             # the row at 90 comes from the left half


def quilt(f, hull, half, zs, seam, chevron=0.0, front=(), rear=(), centre=None):
    """zs = rows (z, 1 on a plate / 0 in a seam); front, rear = rings that close the ends: (share of the end section or
    ("round", radius), z, colour of the strip that leads to them), the last one with share 0."""
    section = ring_of(half, f.lod)
    lo, hi = min(z for z, _ in zs), max(z for z, _ in zs)
    fold = lambda a: a if a <= 90 else 180 - a
    rings = []
    for z, on in zs:
        fade = min(1.0, (z - lo) / 0.18, (hi - z) / 0.18)
        rings.append([hull.at(max(lo, min(hi, z + chevron * fade * (abs(fold(a)) / 90) ** 2)), a, max(off, 0.0) * on + min(off, 0.0)) for a, off, _ in section])

    def close(ring, rows):
        out = []
        c = centre(ring[0].z) if centre else Vector((0, sum(p.y for p in ring) / len(ring), 0))
        for share, z, color in rows:
            if share == 0:
                out.append(([Vector((c.x, c.y, z))], color))
            elif isinstance(share, tuple):
                way = [Vector((p.x - c.x, p.y - c.y, 0)).normalized() * share[1] for p in ring]
                out.append(([Vector((c.x + w.x, c.y + w.y, z)) for w in way], color))
            else:
                out.append(([Vector((c.x + (p.x - c.x) * share, c.y + (p.y - c.y) * share, z)) for p in ring], color))
        return out
    head, stern = close(rings[0], front), close(rings[-1], rear)
    every = [r for r, _ in reversed(head)] + rings + [r for r, _ in stern]
    caps = [c for _, c in reversed(head)]
    tail = [c for _, c in stern]

    def paint(i, k):
        if i < len(caps):
            return caps[i]
        i -= len(caps)
        if i >= len(zs) - 1:
            return tail[i - len(zs) + 1]
        color = section[k][2]
        return seam if zs[i][1] == 0 and zs[i + 1][1] == 0 and color not in (GLOW, "abyss") else color
    f.loft(every, paint)


def plates(z0, z1, cuts, lod, step, wide=0.009, slope=0.007):
    """Stations from front to rear with a seam at every cut."""
    out = [(z0, 1)]
    marks = sorted(cuts, reverse=True) if lod == 0 else []
    here = z0
    for c in marks + [z1]:
        end = c + wide + slope if c != z1 else z1
        n = max(1, int(round((here - end) / (step * (1, 2.2, 4.4)[lod]))))
        out += [(lerp(here, end, i / n), 1) for i in range(1, n + 1)]
        if c != z1:
            out += [(c + wide, 0), (c - wide, 0), (c - wide - slope, 1)]
            here = c - wide - slope
    return out


# ------------------------------------------------------------------ the boat
SHELL_HALF = (
    (-90, 0.0, "tide_deep"), (-72, 0.0, "tide_deep", 0), (-52, 0.0, "tide_deep", 1), (-40, 0.0, "moon_dusk"), (-37, 0.012, "tide"), (-20, 0.015, "tide", 0),
    (-6, 0.012, "moon_dusk"), (-3, 0.0, "abyss", 1), (0, -0.010, GLOW), (7, -0.010, "abyss", 1), (10, 0.0, "moon_ice"), (13, 0.014, "moon"), (26, 0.019, "moon", 1),
    (42, 0.018, "moon", 0), (55, 0.013, "moon_ice"), (58, 0.0, "abyss", 0), (61, -0.006, GLOW, 0), (64, -0.006, "abyss", 0), (67, 0.0, "abyss", 1), (79, 0.0, "moon_dusk", 0), (81.5, 0.013, "moon_dusk", 0), (90, 0.016, "moon_dusk"))
SEAT = Hull([
    (0.040, 1.010, 0.985, 0.920, 0.050, 2.0, 2.0), (-0.020, 1.046, 0.996, 0.920, 0.104, 2.1, 2.1), (-0.140, 1.072, 1.004, 0.920, 0.160, 2.3, 2.4),
    (-0.280, 1.078, 1.006, 0.920, 0.186, 2.5, 2.6), (-0.440, 1.088, 1.008, 0.920, 0.184, 2.5, 2.6), (-0.560, 1.110, 1.014, 0.920, 0.148, 2.3, 2.4),
    (-0.630, 1.106, 1.020, 0.920, 0.090, 2.0, 2.1)])
SEAT_HALF = (
    (-90, 0.0, "abyss"), (-30, 0.0, "abyss", 0), (0, 0.0, "moon_dusk"), (8, 0.008, "moon_dusk", 0), (20, 0.008, "abyss", 1), (24, 0.0, "abyss", 1), (28, 0.0, "cushion"), (33, 0.007, "cushion", 0),
    (50, 0.010, "cushion", 0), (64, 0.008, "cushion", 1), (68, 0.001, GLOW, 0), (71, 0.001, "cushion", 0), (75, 0.008, "cushion", 1), (90, 0.010, "cushion"))


def boat(f):
    lod = f.lod
    quilt(f, BOAT, SHELL_HALF, plates(0.235, -1.300, (0.020, -0.250, -0.560, -0.840, -1.080), lod, 0.068), "abyss", -0.090,
          front=((("round", 0.152), 0.252, "moon_ice"), (("round", 0.130), 0.238, "abyss"), (("round", 0.104), 0.192, "abyss"), (("round", 0.074), 0.182, GLOW), (0, 0.172, GLOW)) if lod < 2 else ((0.62, 0.244, "moon_ice"), (0, 0.18, GLOW)),
          rear=((("round", 0.086), -1.325, "moon_ice"), (("round", 0.084), -1.362, "moon_ice"), (("round", 0.060), -1.366, "abyss"), (("round", 0.048), -1.340, "abyss"), (0, -1.332, GLOW))
          if lod < 2 else ((("round", 0.070), -1.362, "moon_ice"), (0, -1.350, GLOW)),
          centre=lambda z: Vector((0, 0.755, 0)) if z > 0 else Vector((0, VALVE.y, 0)))
    quilt(f, SEAT, SEAT_HALF, plates(0.040, -0.630, (-0.200, -0.410), lod, 0.060, 0.006, 0.008), "abyss", 0.03,
          front=((0.55, 0.054, "abyss"), (0, 0.058, "abyss")) if lod < 2 else ((0, 0.050, "abyss"),),
          rear=((0.60, -0.650, "abyss"), (0, -0.656, "abyss")) if lod < 2 else ((0, -0.645, "abyss"),))
    # belly lens: looks down through the tide ring
    c = Vector((0, 0.425, RING.z))
    f.turned(c, (0, -1, 0), [(0, -0.05, "tide"), (0.150, -0.05, "tide"), (0.168, 0.006, "moon_dusk"), (0.150, 0.026, "moon_ice"), (0.122, 0.024, "abyss", 1), (0.114, 0.010, "abyss", 1),
                              (0.100, 0.014, GLOW), (0.060, 0.034, GLOW, 1), (0, 0.042, GLOW)], 32)
    for s in (1, -1):
        # rails: two horns that hold the throat rings between them
        f.tube([(s * 0.212, 0.850, 0.060, 0.046), (s * 0.292, 0.862, 0.270, 0.040), (s * 0.366, 0.842, 0.520, 0.034), (s * 0.406, 0.815, 0.810, 0.028), (s * 0.426, 0.790, 1.070, 0.018)],
               "moon", 10, 5, flat=1.25, band=lambda t: "moon_ice" if t > 0.80 else "moon_dusk" if t < 0.16 else None)
        f.egg((s * 0.429, 0.787, 1.106), (s * 0.05, -0.09, 1), 0.015, 0.022, GLOW, 8, 5, 1)
        # foot rest: a leaf on a stalk, a second one bends over the toes
        f.tube([(s * 0.300, 0.735, -0.030, 0.036), (s * 0.450, 0.742, -0.030, 0.030), (s * 0.560, 0.764, -0.030, 0.026)], "moon_dusk", 8, 3, 1)
        y = FOOT.y - 0.016
        f.blade([((FOOT.x, y - 0.006, 0.205), 0.0, UP), ((FOOT.x + 0.004, y - 0.006, 0.110), 0.074, UP), ((FOOT.x + 0.004, y, -0.060), 0.080, UP), ((FOOT.x - 0.010, y, -0.190), 0.052, UP),
                 ((FOOT.x - 0.022, y, -0.262), 0.0, UP)], "abyss", "tide", "moon_ice", 0.030, 0.0, 6, 9, 1, s)
        f.blade([((FOOT.x, y - 0.004, 0.128), 0.052, (0, 0.2, 1)), ((FOOT.x, y + 0.055, 0.158), 0.070, (0, 0.4, 1)), ((FOOT.x, y + 0.108, 0.146), 0.048, (0, 1, 0.8)), ((FOOT.x, y + 0.124, 0.098), 0.0, (0, 1, 0.2))],
                "moon", "tide", None, 0.018, -0.25, 6, 8, 1, s)
        # sockets of the ribs, hinge beads of the saddle leaves
        for i in range(3):
            points, radii, _ = rib(i)
            a = mir(points[0], s)
            way = (mir(points[1], s) - a).normalized()
            f.turned(a - way * 0.034, way, [(0, -0.040, "abyss"), (0.066, -0.036, "moon_dusk"), (0.070, 0.004, "moon_dusk"), (0.060, 0.016, "abyss"), (0.050, 0.004, "abyss"), (0, -0.002, "abyss")], 18, 1)
        f.egg(mir(LEAF, s), Y, 0.017, 0.026, GLOW, 8, 5, 0)
    # tail root
    f.tube([(0, 0.722, -1.080, 0.050), (0, 0.676, -1.210, 0.040), (0, TAIL.y, -1.296, 0.026)], "moon_dusk", 10, 3, 1)
    f.egg(TAIL, Z, 0.019, 0.026, GLOW, 10, 6, 1)
    for k in range(4):
        horn(f, k)
    # calyx of the back leaf
    f.egg((BACK.x, BACK.y - 0.010, BACK.z - 0.040), X, 0.020, 0.080, GLOW, 8, 6, 0)


# ------------------------------------------------------------------ mouth
def mouth_ring(f):
    f.turned(MOUTH, Z, [(0.360, -0.052, "tide_deep"), (0.386, -0.070, "tide"), (0.410, -0.052, "tide", 1), (0.420, -0.016, "abyss", 1), (0.409, -0.010, GLOW), (0.409, 0.010, "abyss", 1), (0.420, 0.016, "moon"),
                        (0.414, 0.046, "moon", 1), (0.392, 0.066, "moon_ice"), (0.368, 0.058, "abyss"), (0.358, 0.030, GLOW, 0), (0.355, 0.010, "abyss", 0)], 52, 2, 16)
    for s in (1, -1):                                     # trunnions: they face the horns of the crescent
        f.turned(MOUTH + Vector((s * 0.396, 0, 0)), (s, 0, 0), [(0, -0.008, "moon_dusk"), (0.046, 0.000, "moon_dusk"), (0.040, 0.040, "moon_ice"), (0.030, 0.056, "abyss", 1), (0.024, 0.056, GLOW), (0.016, 0.082, GLOW, 1), (0, 0.092, GLOW)], 16)
    for i in range(6):
        d = ray(90 - 60 * i)
        f.egg(MOUTH + d * FANG_R + Vector((0, 0, FANG_Z)), Z, 0.018, 0.022, GLOW, 8, 5, 0)


def fang_axis(i):
    return tuple(Vector(Z).cross(ray(90 - 60 * i)).normalized())


def fang_pivot(i):
    return MOUTH + ray(90 - 60 * i, FANG_R) + Vector((0, 0, FANG_Z))


def fang(f, i):
    """Petal of the mouth: tulip leaf round its bead of light. + opens it outwards."""
    n, a = ray(90 - 60 * i), fang_pivot(i)
    d = lambda deg: Vector(Z) * math.cos(math.radians(deg)) + n * math.sin(math.radians(deg))
    q = lambda deg: n * math.cos(math.radians(deg)) - Vector(Z) * math.sin(math.radians(deg))
    p1 = a + d(4) * 0.027
    p2 = p1 + d(24) * 0.100
    p3 = p2 + d(4) * 0.105
    p4 = p3 + d(-28) * 0.105
    f.blade([(p1, 0.028, q(10)), (p2, 0.116, q(14)), (p3, 0.078, q(-8)), (p4, 0.0, q(-28))], "moon", "tide", GLOW, 0.024, -0.50, 8, 9, 2, 1, "moon_ice")


def inner_ring(f):
    f.turned(MOUTH, Z, [(0.266, -0.040, "tide_deep"), (0.292, -0.054, "tide"), (0.320, -0.036, "tide", 1), (0.331, -0.008, GLOW), (0.331, 0.006, "moon_ice"), (0.322, 0.034, "moon_ice", 1), (0.300, 0.050, "abyss"),
                        (0.274, 0.044, GLOW, 1), (0.262, 0.020, "abyss", 0), (0.262, -0.014, "abyss", 1)], 44, 2, 14)
    for s in (1, -1):                                     # upper and lower journal
        f.egg(MOUTH + Vector((0, s * 0.326, 0)), Y, 0.026, 0.018, GLOW, 10, 5, 0)


def iris_pivot(i):
    return MOUTH + ray(90 + 360 * i / IRIS, IRIS_R) + Vector((0, 0, IRIS_Z))


def iris(f, i):
    """Blade of the iris: a flat claw that winds from the rim almost to the middle. + turns it out of the way."""
    p, base = iris_pivot(i), 90 + 360 * i / IRIS
    steps = (9, 5, 3)[f.lod]
    left, right = [], []
    for j in range(steps + 1):
        t = j / steps
        r = IRIS_R + 0.012 - (IRIS_R - 0.072) * t
        mid = base + 30 * t * t
        w = 0.044 * (1 - t) ** 0.75 * (1 + 0.55 * math.sin(math.pi * t)) * (1.0 if t > 0.12 else 0.75) + 0.0016
        c, e = ray(mid, r), ray(mid + 90)
        left.append(MOUTH + c + e * w)
        right.append(MOUTH + c - e * w)
    outline = left + right[::-1]
    z = lambda h, k=1.0: [Vector((lerp(p.x, q.x, k), lerp(p.y, q.y, k), MOUTH.z + h)) for q in outline]
    c = "moon_ice" if i % 2 else "moon"
    if f.lod == 0:
        f.loft([z(IRIS_Z - 0.006), z(IRIS_Z + 0.002), z(IRIS_Z + 0.006, 0.94)], lambda i, k: "tide" if i == 0 else "moon_dusk", "tide_deep", c)
        f.turned(p, Z, [(0, 0.000, GLOW), (0.015, 0.001, GLOW), (0.013, 0.015, GLOW), (0, 0.019, GLOW)], 10, 0)
    else:
        f.loft([z(IRIS_Z - 0.006), z(IRIS_Z + 0.006)], "moon_dusk", "tide_deep", c)


# ------------------------------------------------------------------ throat and heart
def throat(f, i):
    c, a, b, h = THROAT[i]
    m = (a + b) / 2
    f.turned(c, Z, [(a + 0.004, -h * 0.80, "tide_deep"), (m, -h, "tide"), (b - 0.006, -h * 0.72, "moon_dusk", 1), (b - 0.002, -h * 0.30, "abyss", 0), (b - 0.010, -h * 0.20, GLOW, 1), (b - 0.010, h * 0.02, "abyss", 1),
                    (b, h * 0.12, "moon"), (b - 0.002, h * 0.60, "moon", 1), (m + 0.004, h, "moon_ice"), (a + 0.008, h * 0.82, "abyss"), (a, h * 0.30, GLOW, 1), (a, -h * 0.10, "abyss", 1)], (44, 40, 36)[i], 2, 12)


def whirl(f, i):
    """Vane wheel without a hub: the vanes wind inwards and backwards, the light of the heart shows through the middle."""
    c, r = WHIRL[i]
    turn = -1 if i == 1 else 1
    f.torus(c, Z, r - 0.010, 0.0080, GLOW, 32, 6, flat=1.9)
    count = (5, 5, 2)[f.lod]
    for k in range(count):
        rows = []
        for t, w in ((0.0, 0.018), (0.45, 0.034), (0.80, 0.024), (1.0, 0.0)):
            a = 360 * k / count + turn * 74 * t
            d = ray(a, lerp(r - 0.012, 0.062 + 0.012 * i, t))
            tilt = ray(a + turn * 90, 0.75)
            rows.append((c + d + Vector((0, 0, -0.012 * math.sin(math.pi * t))), w, Vector(Z) + tilt))
        f.blade(rows, "moon_ice" if k % 2 else "cargo", None, GLOW, 0.010, 0.0, 4, 6, 2)


def heart(f):
    f.crystal(HEART - UP * 0.096, Y, 0.058, 0.192, "cargo", GLOW, 7, 2, 0.60)
    for k in range(6 if f.lod == 0 else 3 if f.lod == 1 else 0):
        d = flat(360 * k / (6 if f.lod == 0 else 3) + 20)
        f.crystal(HEART + d * 0.032 - UP * 0.052, d * 0.62 + UP, 0.020, 0.094 + 0.014 * (k % 2), GLOW, GLOW, 5, 1)


def heart_ring(f, i):
    """0 = inner (lies flat, turns about x), 1 = outer (stands across the way, turns about y)."""
    a, b = CAGE_R[i]
    m, e = (a + b) / 2, (b - a) / 2
    f.turned(HEART, Y if i == 0 else Z, [(m - e, -e * 0.7, "moon_ice"), (m, -e * 1.1, "moon"), (m + e, -e * 0.5, GLOW, 1), (m + e, e * 0.5, "moon"), (m, e * 1.1, "moon_ice"), (m - e, e * 0.7, GLOW, 1)], 36, 2, 10)
    for s in (1, -1):                                     # journals on the axis the ring turns about
        way = Vector(X if i == 0 else Y) * s
        f.egg(HEART + way * (m + e * 0.6), way, 0.014, e * 1.02, GLOW, 8, 5, 0)


# ------------------------------------------------------------------ rider
def yoke(f):
    """Steering crescent on a short stalk; it reaches over the heart, a lens faces the rider."""
    y = 1.052
    f.tube([(0, 0.930, 0.088, 0.038), (0, 0.990, 0.096, 0.030), (0, y - 0.004, 0.126, 0.024)], "moon_dusk", 10, 3)
    pts = [(0.0, y + 0.004, 0.142, 0.031), (0.100, y + 0.014, 0.196, 0.026), (0.190, y + 0.056, 0.286, 0.021), (0.252, GRIP.y, 0.306, 0.013)]
    both = [(-p[0],) + p[1:] for p in reversed(pts)] + pts[1:]
    f.tube(both, "moon", 10, 4, flat=0.85)
    for s in (1, -1):
        q = mir(GRIP, s)
        f.turned((s * 0.240, q.y, q.z), (s, 0, 0), [(0, 0.000, "abyss"), (0.019, 0.004, "abyss"), (0.0245, 0.030, "abyss", 1), (0.0270, 0.068, "abyss", 1), (0.0245, 0.110, "abyss", 1), (0.018, 0.138, "moon_ice"), (0.013, 0.146, GLOW, 1), (0, 0.158, GLOW)], 14)
        f.blade([((0.190, q.y - 0.002, q.z + 0.040), 0.010, (0.1, 0.5, 1)), ((0.250, q.y + 0.016, q.z + 0.060), 0.026, (0.1, 0.5, 1)), ((0.330, q.y + 0.014, q.z + 0.058), 0.028, (0.1, 0.5, 1)),
                 ((0.410, q.y + 0.006, q.z + 0.020), 0.0, (0.7, 0.4, 0.7))], "moon", "tide", None, 0.014, -0.35, 4, 9, 1, s)
        f.tube([(s * 0.182, y + 0.052, 0.282, 0.012), (s * 0.196, q.y - 0.004, q.z + 0.040, 0.009)], "moon_dusk", 6, 1, 1)
    n = Vector((0, 0.72, -0.69)).normalized()
    f.turned((0, y + 0.016, 0.132), n, [(0, -0.012, "moon_dusk"), (0.017, -0.011, "moon_dusk"), (0.019, 0.006, "moon_ice"), (0.054, 0.013, "moon_ice"), (0.047, 0.023, "abyss"), (0.039, 0.019, GLOW), (0.022, 0.026, GLOW, 1), (0, 0.029, GLOW)], 22, 1)


def back_leaf(f):
    p = BACK + Vector((0, -0.010, -0.040))
    f.blade([(p + Vector((0, 0.026, -0.004)), 0.070, (0, 0.12, 1)), (p + Vector((0, 0.070, -0.022)), 0.122, (0, 0.2, 1)), (p + Vector((0, 0.120, -0.040)), 0.096, (0, 0.2, 1)), (p + Vector((0, 0.166, -0.052)), 0.0, (0, 0.2, 1))],
            "moon", "moon_ice", "moon_ice", 0.024, 0.32, 8, 9, 2, 1)


def saddle_leaf(f, s):
    """Leaf beside the saddle: open for the rider, it folds over the seat when the machine is parked."""
    rows = [(LEAF + Vector((x, y, z)), w, n) for x, y, z, w, n in ((0.024, 0.014, 0.0, 0.062, (0.80, -0.60, 0)), (0.064, 0.055, 0.004, 0.118, (0.90, -0.42, 0)),
                                                                   (0.078, 0.117, 0.008, 0.092, (0.98, 0.0, 0)), (0.062, 0.180, 0.012, 0.0, (0.95, 0.30, 0)))]
    f.blade(rows, "moon", "cushion", "moon_ice", 0.020, -0.10, 6, 9, 1, s)


# ------------------------------------------------------------------ crescent
SECTION = (                                              # u (inner … outer edge), v, colour of the strip to the next row, level
    (-0.86, 0.24, "rim"), (-0.75, 0.56, "top", 1), (-0.50, 0.84, "top"), (-0.20, 0.98, "top", 0), (0.06, 1.00, "top", 1), (0.29, 0.945, "abyss", 0), (0.315, 0.845, "abyss", 0), (0.355, 0.830, "abyss", 0),
    (0.415, 0.885, "flank"), (0.60, 0.73, "flank", 0), (0.80, 0.47, "flank"), (0.945, 0.19, "rim", 1), (0.985, 0.07, "abyss"), (0.915, 0.035, GLOW), (0.915, -0.050, "abyss", 1), (0.965, -0.11, "tide"),
    (0.80, -0.40, "tide", 1), (0.45, -0.68, "under"), (0.0, -0.82, "under", 1), (-0.45, -0.70, "tide"), (-0.76, -0.42, "tide", 1), (-0.87, -0.17, "abyss"), (-0.745, -0.10, GLOW), (-0.745, 0.12, "abyss"))
TOP = ("moon", "moon", "moon", "moon", "moon_ice", "moon_ice")
FLANK = ("moon_ice", "moon_ice", "moon_ice", "moon_dusk", "moon_dusk", "moon_dusk")
RIBS = (2, 3, 4, 4, 3, 2)


def segment(f, i, s):
    """One vertebra of the crescent: pearl above, water below, a channel of light along both edges and a lens at both ends."""
    lod = f.lod
    rows = rows_of(SECTION, lod, 3)
    a, b = CUTS[i] * ARC.length + GAP / 2, CUTS[i + 1] * ARC.length - GAP / 2
    wide = ARC.frame((a + b) / 2)[4]
    k = min(1.0, max(0.45, wide / 0.24))
    ends = (((0.0, 0.80), (0.008, 0.92), (0.028, 1.0)), ((0.0, 0.86), (0.028, 1.0)), ((0.0, 1.0),))[lod]
    n = (RIBS[i] * 4, 4, 2)[lod]
    a1, b1 = a + ends[-1][0] * k, b - ends[-1][0] * k
    st = [(a + d * k, q) for d, q in ends] + [(lerp(a1, b1, j / n), 1.0) for j in range(1, n)] + [(b - d * k, q) for d, q in reversed(ends)]

    def ring(d, q, lid=False):                            # lid: every corner on an ellipse, so that the seams do not fold in the end cap
        t = min(max((d - a1) / (b1 - a1), 0.0), 1.0)
        pillow = (abs(math.sin(math.pi * RIBS[i] * t)) ** 0.6 - 1.0) * 0.075 if lod == 0 else 0.0
        out = []
        for u, v, _ in rows:
            v *= 1 + pillow * max(0.0, min(1.0, (v - 0.3) / 0.4))
            long = math.hypot(u, v) if lid else 1.0
            u, v = u * q / long, v * q / long
            out.append(mir(ARC.at(d + 0.17 * wide * u * u, u, v), s))
        return out
    rings = [ring(*p) for p in st]
    low, high = [], []
    if lod == 2:
        low, high = [[mir(ARC.at(a - 0.004, 0, 0), s)]], [[mir(ARC.at(b + 0.004, 0, 0), s)]]
    else:
        for way, end, out in ((1, a, low), (-1, b, high)):
            out += [ring(end + way * 0.012 * k, 0.56, True)] + [[mir(ARC.at(end - way * 0.006 * k, 0, 0), s)]]
    every = low[::-1] + rings + high
    first, last = len(low), len(low) + len(rings) - 1
    names = {"top": TOP[i], "flank": FLANK[i], "rim": "moon_ice" if i < 3 else "moon_dusk", "under": "tide_deep"}
    per = max(1, n // RIBS[i]) if lod == 0 else 0

    def paint(j, c):
        if j < first or j >= last:
            cap = first - 1 - j if j < first else j - last
            return "abyss" if cap == 0 and lod < 2 else GLOW
        name = names.get(rows[c][2], rows[c][2])
        if lod == 0 and rows[c][2] == "top":
            q = j - first - (len(ends) - 1)
            if q < 0 or q >= n:
                return "moon_dusk"
            if q % per in (0, per - 1) and 0 < q < n - 1:
                return "moon_ice" if name == "moon" else "moon_dusk"
        return name
    f.loft(every, paint)


def crater(f, k):
    """Well of a storage cell on the crescent; its cell floats in it."""
    c, q, s, _ = cell(k)
    f.turned(c, Y, [(0, -0.105 * q, "moon_ice"), (0.200 * q, -0.105 * q, "moon_ice"), (0.170 * q, -0.018, "moon_ice", 1), (0.140 * q, 0.012, "moon_ice", 1), (0.124 * q, 0.032, "moon"), (0.116 * q, 0.036, "abyss", 1), (0.110 * q, 0.032, "abyss", 1),
                    (0.106 * q, 0.022, GLOW), (0.100 * q, 0.004, GLOW, 1), (0, 0.003, GLOW)], 20, 2, 6)


def pearl(f, k):
    """Storage cell: a pearl lid on a column of light; the fuller the hold, the higher it stands."""
    c, q, s, _ = cell(k)
    f.turned(c, Y, [(0, 0.017, GLOW), (0.050 * q, 0.018, GLOW), (0.084 * q, 0.031, GLOW, 1), (0.096 * q, 0.038, "moon_ice"), (0.094 * q, 0.049, "moon", 1), (0.078 * q, 0.049 + 0.018 * q, "moon"), (0.046 * q, 0.049 + 0.032 * q, "moon_ice", 1),
                    (0.018 * q, 0.049 + 0.037 * q, GLOW, 0), (0, 0.049 + 0.038 * q, GLOW)], 18, 2, 6)


def rib_of(f, i, s):
    """Rib between boat and crescent: a horn of pearl that ends in a bud of light just before the channel of the crescent."""
    points, radii, _ = rib(i)
    a, b = points[0], points[1]
    start = a + (b - a).normalized() * 0.004
    rows = [(*mir(p, s), r) for p, r in zip([start] + points[1:], radii)]
    f.tube([(*mir(start, s), radii[0] * 0.86)] + rows[1:], "moon", 12, 7, 2, 0.46, band=lambda t: "moon_dusk" if t < 0.10 else "moon_ice" if t > 0.84 else None)
    tip = mir(points[-1], s)
    way = (tip - mir(points[-2], s)).normalized()
    f.egg(tip + way * 0.018, way, 0.0150, 0.024, GLOW, 8, 5, 1)


def fin_frame(j):
    i, share = FIN_AT[j]
    c, t, o, u, w, h = ARC.frame(share * ARC.length)
    return c + o * (w * 0.985 + 0.014), t, o, u


def fin(f, j, s):
    """Stabiliser on the outer edge of the crescent: a sickle that points backwards. Turns about the edge."""
    p, t, o, u = fin_frame(j)
    L = (0.44, 0.40)[j]
    rows = [(p + o * 0.036, 0.030, u), (p + t * L * 0.22 + o * 0.076 - u * 0.004, 0.066, u + o * 0.15), (p + t * L * 0.58 + o * 0.128 - u * 0.002, 0.046, u + o * 0.2), (p + t * L + o * 0.150 + u * 0.016, 0.0, u)]
    f.blade(rows, "moon", "tide", GLOW, 0.022, 0.0, 6, 10, 2, s)


# ------------------------------------------------------------------ stern
def valve_axis(i):
    n = ray(45 + 90 * i)
    return tuple(Vector((0, 0, -1)).cross(n).normalized())


def valve_pivot(i):
    return VALVE + ray(45 + 90 * i, VALVE_R + 0.010)


def valve(f, i):
    """Petal of the stern valve, closed to a bud. + opens it outwards."""
    n, a = ray(45 + 90 * i), valve_pivot(i)
    back = Vector((0, 0, -1))
    f.blade([(a + back * 0.004 + n * 0.002, 0.036, n), (a + back * 0.052 + n * 0.010, 0.046, n), (a + back * 0.104 - n * 0.022, 0.030, n), (a + back * 0.146 - n * 0.052, 0.0, n)], "moon", GLOW, "moon_ice", 0.014, -0.55, 6, 9, 2)


def feather(f, i):
    a = 180 + (i - 2) * 24
    d, e = flat(a), flat(a + 90)
    L = (0.350, 0.420, 0.470, 0.420, 0.350)[i]
    y = Vector((0, 0.0245 * (-2, 0, 2, -1, 1)[i], 0))        # every feather in a layer of its own: they slide over each other
    rise = Vector((0, 0.10, 0))
    f.blade([(TAIL + d * 0.036 + y * 0.3, 0.007, UP), (TAIL + d * L * 0.40 + y, 0.027, UP), (TAIL + d * L * 0.74 + y + rise * 0.22, 0.041, UP), (TAIL + d * L + y + rise * 0.55, 0.0, UP)], "moon" if i % 2 == 0 else "moon_ice", "tide", GLOW, 0.016, 0.0, 6, 10, 2)


# ------------------------------------------------------------------ lift
CUP = ((0, -0.086, "moon_dusk"), (0.032, -0.078, "moon_dusk", 0), (0.058, -0.044, "moon"), (0.069, -0.004, "moon_ice"), (0.066, 0.014, GLOW, 0), (0.058, 0.012, "abyss"), (0.049, -0.020, "abyss", 0),
       (0.027, -0.046, "abyss", 1), (0, -0.052, "abyss"))
FOLDS = 6


def horn(f, k):
    """Horn of the boat that carries lens k: it grows out of the rail (front) or the flank (rear), bends over like the stem of a
    snowdrop and ends in a cup; the bellows hang in it."""
    top, low = strut_joints(k)
    s = 1 if top.x > 0 else -1
    d = (low - top).normalized()
    neck = top - d * 0.078
    if k < 2:
        rows = [(s * 0.392, 0.824, 0.690, 0.026), (s * 0.540, 0.866, 0.740, 0.034), (s * 0.740, 0.906, 0.870, 0.033), (s * 0.885, 0.908, 0.925, 0.029), (*neck, 0.026)]
    else:
        rows = [(s * 0.190, 0.650, -0.840, 0.050), (s * 0.420, 0.668, -0.862, 0.044), (s * 0.740, 0.772, -0.884, 0.036), (s * 0.980, 0.900, -0.872, 0.030), (*neck, 0.026)]
    f.tube(rows, "moon", 8, 3, 2, band=lambda t: "moon_dusk" if t < 0.16 else "moon_ice" if t > 0.84 else None)
    if f.lod < 2:
        f.turned(top, d, CUP, 14)


def bellows_end(f, at, way):
    """Ball that floats in a cup, with the collar the bellows are gripped by (upper and lower half of a strut alike)."""
    if f.lod < 2:
        f.turned(at, way, [(0, -0.040, GLOW), (0.042, 0.000, GLOW), (0.030, 0.030, "moon_dusk"), (0.062, 0.056, "moon_ice"), (0.060, 0.070, "abyss", 0), (0.047, 0.0635, "abyss", 0),
                           (0, 0.0635, "abyss")], 12)


def bellows(f, k):
    """The spring: a membrane in six folds, pearl on the upper and deep water on the lower side of each. In the valleys runs light; the
    further a lens hangs out, the more of it shows. The game squeezes this part along the strut."""
    a, b = strut_joints(k)
    d = (b - a).normalized()
    start, span = a + d * STRUT_SEAT, (b - a).length - 2 * STRUT_SEAT
    if f.lod == 2:
        f.turned(start, d, [(0, 0, "moon_ice"), (0.066, span * 0.25, "moon_ice"), (0.066, span * 0.75, "tide"), (0, span, "tide")], 18, least=5)
        return
    rows = [(0, 0, "abyss")]
    for i in range(FOLDS):
        wide = 0.074 + 0.018 * math.sin(math.pi * (i + 0.5) / FOLDS)
        for t, r, c, lv in ((0.0, 0.052 if i else 0.040, "cargo" if f.lod else GLOW, 1), (0.20, 0.058 if i else 0.048, "moon_ice", 0), (0.60 if i < FOLDS - 1 else 0.48, wide, "tide", 1)):
            rows.append((r, span * (i + t) / FOLDS, c, lv))
    f.turned(start, d, rows + [(0.040, span, "abyss"), (0, span, "abyss")], 14)


def lens_ring(f, k):
    """Outer gimbal ring of a lift lens with four low claws; its lower rim is the foot when parked. On the inner side, on the axis the ring
    tilts about, an arm holds the cup of the bellows."""
    c = LENS[k]
    a, b = LENS_R[0]
    low = -(c.y - LENS_LOW)
    f.turned(c, Y, [(a, low * 0.70, GLOW), (a + 0.010, low, GLOW, 1), (a + 0.022, low, "tide"), (b - 0.010, -0.052, "tide", 1), (b, -0.014, "moon"), (b - 0.002, 0.020, "moon", 1), (b - 0.018, 0.046, "moon_ice"), (a + 0.006, 0.046, "abyss"),
                    (a, 0.026, GLOW, 1), (a, 0.000, "abyss", 1)], 36, 2, 12)
    if f.lod == 2:
        return
    top, joint = strut_joints(k)
    s = 1 if c.x > 0 else -1
    f.tube([(c.x - s * 0.268, c.y - 0.016, c.z, 0.034), (c.x - s * 0.305, c.y - 0.046, c.z, 0.030), (joint.x + s * 0.034, c.y - 0.064, c.z, 0.021)], "moon", 8, 3, 1)
    f.turned(joint, top - joint, CUP, 14)
    for i in range(4):
        d = flat(45 + 90 * i)
        # low, so that the lens can come up by its whole travel below the crescent
        f.blade([(c + d * 0.264 + UP * 0.022, 0.056, d), (c + d * 0.276 + UP * 0.046, 0.050, d - UP * 0.35), (c + d * 0.296 + UP * 0.066, 0.030, d * 0.5 - UP), (c + d * 0.322 + UP * 0.076, 0.0, d * 0.3 - UP)], "moon", "tide", None, 0.018, -0.22, 4, 7, 1)


def lens_gimbal(f, k):
    c = LENS[k]
    a, b = LENS_R[1]
    m = (a + b) / 2
    f.turned(c, Y, [(a, -0.012, "abyss"), (m, -0.026, "tide"), (b, -0.010, GLOW, 1), (b, 0.010, "moon_ice"), (m, 0.026, "moon_ice"), (a, 0.012, "abyss")], 36, 1)
    for s in (1, -1):
        f.egg(c + Vector((0, 0, s * (b - 0.002))), Z, 0.015, 0.012, GLOW, 8, 5, 0)


def rotor(f, k):
    """Lens body: swept vanes round a drop of light. Right and left wheels are mirror images."""
    c, r = LENS[k], LENS_R[2]
    turn = 1 if c.x > 0 else -1
    if f.lod == 2:
        f.turned(c, Y, [(0, -0.030, GLOW), (r, 0.0, GLOW), (0, 0.040, GLOW)], 20, 2, 8)
        return
    count = (7, 5)[f.lod]
    for i in range(count):
        rows = []
        for t, w in ((0.0, 0.012), (0.40, 0.032), (0.78, 0.028), (1.0, 0.012)):
            a = 360 * i / count + turn * 64 * t
            rows.append((c + flat(a, lerp(0.030, r - 0.012, t)) - UP * 0.008 * t, w, UP + flat(a + 90 * turn, 0.50)))
        f.blade(rows, "moon_ice" if i % 2 else "cargo", "moon_dusk", None, 0.010, 0.0, 4, 5, 1)
    f.egg(c, Y, 0.046, 0.042, GLOW, 16, 7, 1)
    f.torus(c - UP * 0.008, Y, r - 0.010, 0.0065, GLOW, 28, 6, 1, flat=2.0)


def tide_ring(f):
    """Large wheel below the machine: fifteen swept blades on two hoops, no hub. It lifts the loose material towards the mouth."""
    a, b = RING_R
    f.torus(RING, Y, a + 0.075, 0.0110, GLOW, 48, 6, flat=1.9)
    f.torus(RING, Y, b - 0.105, 0.0150, "moon_dusk", 52, 6, flat=1.9)
    count = (15, 15, 8)[f.lod]
    for i in range(count):
        rows = []
        for t, w in ((0.0, 0.0), (0.24, 0.050), (0.62, 0.066), (1.0, 0.0)):
            d = flat(360 * i / count - 27 * t, lerp(a, b, t))
            rows.append((RING + d + UP * 0.010 * math.sin(math.pi * t), w, UP + flat(360 * i / count - 27 * t + 90, 0.30)))
        f.blade(rows, "moon" if i % 3 else "moon_ice", "tide", "moon_dusk", 0.016, 0.0, 4, 8, 2)


# ------------------------------------------------------------------ upgrades
def cage(f, c, radius, half, count, turn, axis_tip=0.030, foot=0.17):
    """Lantern: cup, ribs along the egg, a crown where they meet. The filling is a part of its own and grows inside."""
    f.turned(c - UP * half, Y, [(0, -0.030, "moon_dusk"), (radius * 0.40, -0.022, "moon_dusk"), (radius * 0.62, 0.014, "moon_ice"), (radius * 0.56, 0.030, "abyss"), (radius * 0.40, 0.014, "abyss", 1), (0, 0.004, GLOW)], 20)
    f.turned(c + UP * half, Y, [(0, -0.012, "moon_ice"), (radius * 0.24, -0.008, "moon_ice"), (radius * 0.20, 0.010, "moon_ice", 1), (radius * 0.08, 0.018, GLOW), (0, axis_tip, GLOW)], 14, 1)
    for i in range(count):
        d = flat(turn + 360 * i / count)
        rows = []
        for t, w in ((foot, 0.23), (0.36, 0.30), (0.62, 0.20), (0.96, 0.05)):
            p = math.pi * t
            rows.append((c + d * (radius * math.sin(p) * 1.02) - UP * (half * math.cos(p)), radius * w, d * math.sin(p) * half - UP * math.cos(p) * radius))
        f.blade(rows, "moon", "moon_dusk", None, 0.020, -0.30, 4, 9, 2 if i % 2 == 0 else 1)


def side_store(f):
    for s in (1, -1):
        c = mir(SIDE, s)
        cage(f, c, SIDE_R[0], SIDE_R[1], 5, 90 if s > 0 else -90)
        low = c - UP * (SIDE_R[1] + 0.012)
        f.tube([(s * 0.250, 0.700, -0.640, 0.044), (s * 0.480, 0.640, -0.650, 0.034), (s * 0.740, 0.630, -0.655, 0.032), (low.x, low.y, low.z, 0.040)], "moon", 10, 4, 2, band=lambda t: "moon_dusk" if t > 0.85 else None)


def side_fill(f, s):
    f.egg(mir(SIDE, s) - UP * 0.004, Y, SIDE_R[0] * 0.61, SIDE_R[1] * 0.64, GLOW, 18, 9, 2, 1.15, split=(0.62, "cargo"))


def rear_store(f):
    cage(f, REAR, REAR_R[0], REAR_R[1], 6, 0, 0.016, 0.195)
    f.turned(REAR - UP * 0.150, Y, [(0, -0.060, "moon_ice"), (0.088, -0.050, "moon_ice"), (0.066, 0.004, "moon_dusk"), (0, 0.012, "moon_dusk")], 20)


def rear_fill(f):
    f.egg(REAR + UP * 0.012, Y, REAR_R[0] * 0.62, REAR_R[1] * 0.56, GLOW, 18, 9, 2, 1.1, split=(0.62, "cargo"))


def crown(f):
    """Crescent of pearl round the upper half of the mouth, five cups in it."""
    pts = []
    for i in range(9):
        t = i / 8
        d = ray(26 + 128 * t, 0.476)
        pts.append((*(MOUTH + d + Vector((0, 0, -0.006))), 0.008 + 0.016 * math.sin(math.pi * t) ** 0.7))
    f.tube(pts, "moon", 10, 3, 2, 1.0, up=Z, band=lambda t: "moon_ice" if t < 0.12 or t > 0.88 else None)
    for i in range(SPIKES):
        d, p = spike_frame(i)
        f.turned(p - d * 0.034, d, [(0, -0.012, "moon_ice"), (0.022, -0.006, "moon_ice"), (0.028, 0.014, "moon_dusk"), (0.018, 0.014, "abyss"), (0, 0.008, GLOW)], 12, 0)


def spike_frame(i):
    a = 90 + (i - (SPIKES - 1) / 2) * 25
    d = (ray(a) * 0.62 + Vector((0, 0, 0.80))).normalized()
    return d, MOUTH + ray(a, 0.488) + d * 0.030


def spike(f, i):
    d, p = spike_frame(i)
    f.crystal(p, d, 0.0165, 0.100 - 0.008 * abs(i - 2), "cargo", GLOW, 6, 1, 0.35)


def bubble_foot(k):
    """Foot of a bubble of the collar (even = right, front to rear) and its size."""
    j, s = k // 2, 1 if k % 2 == 0 else -1
    p, way = collar((0.08, 0.38, 0.68, 0.98)[j], s)
    return p + UP * 0.030, (0.096, 0.092, 0.080, 0.066)[j], way


def big_store(f):
    """Collar above the rear half of the crescent: a second, flat crescent that floats on its field; eight bubbles sit on it in
    calyxes of three leaves."""
    at = (-0.12, 0.04, 0.20, 0.38, 0.56, 0.74, 0.92, 1.04)
    side = [(*collar(t)[0], w) for t, w in zip(at, (0.012, 0.034, 0.050, 0.054, 0.050, 0.044, 0.038, 0.034))]
    middle = (0, side[-1][1] + 0.004, side[-1][2] - 0.030, 0.030)
    f.tube(side + [middle] + [(-p[0],) + p[1:] for p in reversed(side)], "moon", 12, 3, 2, 0.42, band=lambda t: "moon_dusk" if t < 0.06 or t > 0.94 else "moon_ice" if 0.44 < t < 0.56 else None)
    for k in range(BUBBLES):
        p, r, way = bubble_foot(k)
        f.turned(p, Y, [(0, -0.040, "moon_dusk"), (r * 0.30, -0.038, "moon_dusk"), (r * 0.30, -0.004, "moon_dusk"), (r * 0.68, r * 0.09, "moon_ice"), (r * 0.58, r * 0.14, "abyss"), (r * 0.40, -r * 0.02, "abyss", 1), (0, -r * 0.05, GLOW)], 16, 1)
        turn = math.degrees(math.atan2(way.x, way.z))
        for i in range(3):
            d = flat(turn + 60 + 120 * i)
            f.blade([(p + d * r * 0.65 + UP * r * 0.115, r * 0.24, d), (p + d * r * 1.14 + UP * r * 0.42, r * 0.44, d), (p + d * r * 1.27 + UP * r * 0.95, r * 0.30, d), (p + d * r * 1.12 + UP * r * 1.50, 0.0, d)],
                    "moon", "moon_dusk", None, 0.014, -0.30, 4, 6, 1)


def bubble(f, k):
    p, r, _ = bubble_foot(k)
    f.egg(p + UP * r * 0.90, Y, r * 0.80, r * 0.88, GLOW, 16, 8, 2, 1.25, split=(0.55, "cargo"))
