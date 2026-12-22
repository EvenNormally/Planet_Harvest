"""f06 crystal crab: body, vent plates, crystals, saddle, gills, tail and the three upgrade stages.

The body is three things: UNDER, the dark trunk between the legs; the carapace, a lens on the BODY hull that overhangs the
legs like the shell of a real crab, with sunken bays under the vent plates and a sunken spine; a pearl rim all round its edge,
scalloped over the legs, with bone teeth between them. Everything that lies on a surface is a pane(): a closed curved scale
with rounded corners and a raised edge of its own colour, so plates, tail scales, gills and belly bands share one language.
"""
import math

from mathutils import Matrix, Vector

from fahrzeug_kit import K, X, Y, Z, Hull, add_faces, axis_frame, ball, circle, monotone, smooth
from f06_mass import (BODY, CROWN, CROWN_TIP, FIELD_ARM, FIELD_WHEEL, GILL, GRIP, HEART, LEGS, PLATES, POD, SEAT, SIDES, TAIL, TAIL_CRYSTAL,
                      WREATH, WREATH_R, YOKE, cluster_base, gill_pivot, leg_frame, mir, plate_pivot, tapered)

UP = Vector(Y)


# ------------------------------------------------------------------ shapes of this file
def lerp(a, b, t):
    return a + (b - a) * t


def pane(part, at, nu, nv, rim, crest, thick, face, edge, corner=0.5, lv=2):
    """Closed curved scale. at(x, y, off) -> point, x and y from -1 to 1 across the scale, off = height over its surface.
    rim = width of the raised edge as a share of the half size (x, y), crest = its height; the edge has its own colour."""
    lod = part.tool.lod
    if lod > lv:
        return
    nu, nv = (max(least, int(round(n * (1, 0.5, 0.3)[lod]))) for n, least in ((nu, 2), (nv, 2)))
    if lod == 0 and crest > 0:
        top = ((1.35, 0.0), (0.95, crest), (0.35, crest), (0.0, crest - thick * 0.45))
    elif lod < 2:
        top = ((1.0, 0.0), (0.40, crest if crest > 0 else -thick * 0.08), (0.0, -thick * 0.40))
    else:
        top = ((1.0, 0.0), (0.0, crest * 0.5))
    under = (0.35 if lod == 0 else 0.0, -thick)

    def loc(i, j, q, off):
        x, y = (2 * i / nu - 1) * (1 - q * rim[0]), (2 * j / nv - 1) * (1 - q * rim[1])
        return at(x * math.sqrt(1 - corner * y * y / 2), y * math.sqrt(1 - corner * x * x / 2), off)
    w = nu + 1
    cells = [(i, j) for j in range(nv + 1) for i in range(w)]
    loop = [(i, 0) for i in range(w)] + [(nu, j) for j in range(1, nv + 1)] + [(i, nv) for i in reversed(range(nu))] + [(0, j) for j in reversed(range(1, nv))]
    n = len(loop)
    verts = [loc(i, j, *top[0]) for i, j in cells]
    quads = [(j * w + i, j * w + i + 1, (j + 1) * w + i + 1, (j + 1) * w + i) for j in range(nv) for i in range(nu)]
    faces, colors = list(quads), [face] * len(quads)
    last = [j * w + i for i, j in loop]
    for k, (q, off) in enumerate(top[1:]):
        cur = list(range(len(verts), len(verts) + n))
        verts += [loc(i, j, q, off) for i, j in loop]
        faces += [(last[k0], last[(k0 + 1) % n], cur[(k0 + 1) % n], cur[k0]) for k0 in range(n)]
        colors += [face if k == 0 and len(top) == 4 else edge] * n
        last = cur
    base = len(verts)
    verts += [loc(i, j, *under) for i, j in cells]
    low = [base + j * w + i for i, j in loop]
    faces += [(last[k], last[(k + 1) % n], low[(k + 1) % n], low[k]) for k in range(n)] + [tuple(base + c for c in q) for q in quads]
    colors += [edge] * n + [face] * len(quads)
    add_faces(part, [tuple(v) for v in verts], faces, colors)


def on_hull(hull, z0, z1, a0, a1, off=0.0, s=1):
    """at() of a scale that lies on a hull: x runs from z0 to z1, y from angle a0 to a1; s = -1 mirrors it."""
    def at(x, y, o):
        return mir(hull.at(lerp(z0, z1, (x + 1) / 2), lerp(a0, a1, (y + 1) / 2), off + o), s)
    return at


class Tube:
    """Smooth limb through points (x, y, z, half width, half height); angle 0 = side, 90 = towards `up`."""

    def __init__(self, points, up=UP):
        self.rows, self.up = smooth([tuple(p) for p in points], 12), Vector(up)

    def frame(self, t):
        t = min(max(t, 0.0), 1.0) * (len(self.rows) - 1)
        i = min(int(t), len(self.rows) - 2)
        a, b = (Vector(self.rows[k][:3]) for k in (i, i + 1))
        w, h = (lerp(self.rows[i][k], self.rows[i + 1][k], t - i) for k in (3, 4))
        d = (b - a).normalized()
        side = d.cross(self.up).normalized()
        return a.lerp(b, t - i), d, side, side.cross(d), w, h

    def at(self, t, angle, off=0.0):
        p, d, side, top, w, h = self.frame(t)
        if t > 1 or t < 0:
            p = p + d * ((t - min(max(t, 0), 1)) * self.length())
        a = math.radians(angle)
        return p + side * (math.cos(a) * (w + off)) + top * (math.sin(a) * (h + off))

    def length(self):
        return sum((Vector(a[:3]) - Vector(b[:3])).length for a, b in zip(self.rows, self.rows[1:]))

    def scale(self, t0, t1, a0, a1, off0=0.0, off1=None):
        """at() of a scale on this limb: x runs along it, y round it; its height changes from off0 to off1."""
        off1 = off0 if off1 is None else off1

        def at(x, y, o):
            u = (x + 1) / 2
            return self.at(lerp(t0, t1, u), lerp(a0, a1, (y + 1) / 2), lerp(off0, off1, u) + o)
        return at

    def solid(self, part, color, t0=0.0, t1=1.0, nt=8, na=12, lv=2):
        lod = part.tool.lod
        if lod > lv:
            return
        nt, na = max(1, int(round(nt * (1, 0.5, 0.25)[lod]))), max(5, int(round(na * (1, 0.6, 0.42)[lod])))
        verts = [tuple(self.at(lerp(t0, t1, i / nt), 360.0 * k / na)) for i in range(nt + 1) for k in range(na)]
        faces = [(i * na + k, i * na + (k + 1) % na, (i + 1) * na + (k + 1) % na, (i + 1) * na + k) for i in range(nt) for k in range(na)]
        faces += [tuple(range(na))[::-1], tuple(range(nt * na, (nt + 1) * na))]
        add_faces(part, verts, faces, [color] * len(faces))


def loft(part, m, rows, n=24, e=2.0, lv=2, thin=()):
    """Stack of super-ellipses in the frame m: rows (half x, half y, height, colour up to the next row[, dx, dy]); radius 0 =
    a point, otherwise the ends are closed. `thin` = rows that level 2 leaves out."""
    lod = part.tool.lod
    if lod > lv:
        return
    if lod:
        rows = [r for i, r in enumerate(rows) if i not in thin]
    n = (part._n(n), max(8, int(n * 0.45)), max(5, int(n * 0.26)))[lod]
    verts, rings, faces, colors = [], [], [], []
    for r in rows:
        dx, dy = r[4:6] if len(r) > 4 else (0, 0)
        if r[0] <= 1e-6:
            rings.append([len(verts)])
            verts.append(tuple(m @ Vector((dx, dy, r[2]))))
            continue
        rings.append(list(range(len(verts), len(verts) + n)))
        for k in range(n):
            c, s = math.cos(2 * math.pi * k / n), math.sin(2 * math.pi * k / n)
            q = (abs(c) ** e + abs(s) ** e) ** (-1 / e)
            verts.append(tuple(m @ Vector((dx + r[0] * c * q, dy + r[1] * s * q, r[2]))))
    for a, b, r in zip(rings, rings[1:], rows):
        for k in range(n):
            f = [a[k % len(a)], a[(k + 1) % len(a)], b[(k + 1) % len(b)], b[k % len(b)]]
            f = tuple(dict.fromkeys(f))
            if len(f) > 2:
                faces.append(f)
                colors.append(r[3])
    for ring, r in ((rings[0], rows[0]), (rings[-1], rows[-1])):
        if len(ring) > 1:
            faces.append(tuple(ring))
            colors.append(r[3])
    add_faces(part, verts, faces, colors)


def level_frame(centre, up=1):
    """Frame for loft(): x = world x, y = world z, height = up or down."""
    m = Matrix(((1, 0, 0), (0, 0, up), (0, 1, 0))).to_4x4()
    m.translation = Vector(centre)
    return m


def turn(part, centre, axis, rows, n=24, lv=2, thin=()):
    """Turned body, rows (radius, height along the axis, colour)."""
    loft(part, axis_frame(centre, axis), [(r, r, h, c) for r, h, c in rows], n, 2.0, lv, thin)


def hoop(part, centre, axis, rows, n=32, lv=2):
    """Turned closed ring, rows (radius, height, colour up to the next row)."""
    lod = part.tool.lod
    if lod > lv:
        return
    if lod == 2 and len(rows) > 5 or lod == 1 and len(rows) > 9:
        rows = rows[::2]
    n, m, c = (part._n(n), max(9, int(n * 0.45)), max(8, int(n * 0.25)))[lod], axis_frame(centre, axis), len(rows)
    verts = [tuple(m @ Vector((r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n), h))) for k in range(n) for r, h, _ in rows]
    faces, colors = [], []
    for k in range(n):
        for i in range(c):
            j, l = (i + 1) % c, (k + 1) % n
            faces.append((k * c + i, k * c + j, l * c + j, l * c + i))
            colors.append(rows[i][2])
    add_faces(part, verts, faces, colors)


def line(part, pts, r, color="glow_pink", steps=2, sides=5, lv=1):
    """Round line along points (smoothed): veins, ribs, rails."""
    lod = part.tool.lod
    if lod > lv:
        return
    path = smooth([tuple(p) for p in pts], (steps, 1, 1)[lod])
    part.add(K.geo_sweep(path, circle(r, (sides, max(3, sides - 2), 3)[lod])), None, color, keep=True)


def horn(part, base, axis, r, h, color="bone", bend=(0, 0, 0), n=7, lv=1):
    """Curved tooth: round foot, tip bent towards `bend`."""
    lod = part.tool.lod
    if lod > lv:
        return
    base, axis, bend = Vector(base), Vector(axis).normalized(), Vector(bend)
    n, steps = (n, 5, 4)[lod], (4, 2, 1)[lod]
    verts, faces = [], []
    for i in range(steps):
        t = i / steps
        p = base + axis * h * t + bend * h * t * t
        m = axis_frame(p, axis + bend * 2 * t)
        rr = r * (1 - t) ** 0.75
        verts += [tuple(m @ Vector((rr * math.cos(2 * math.pi * k / n), rr * math.sin(2 * math.pi * k / n), 0))) for k in range(n)]
    verts.append(tuple(base + axis * h + bend * h))
    for i in range(steps - 1):
        faces += [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for k in range(n)]
    faces += [((steps - 1) * n + k, (steps - 1) * n + (k + 1) % n, steps * n) for k in range(n)] + [tuple(range(n))[::-1]]
    add_faces(part, verts, faces, [color] * len(faces))


FACETS = ("glow_pink", "rose_quartz", "glow_pink", "glow_pink", "rose_quartz", "glow_rose")


def gem(part, foot, axis, r, h, seed=0, ground=None, lv=1, sides=6):
    """Crystal with uneven facets of three tones. ground = (point, normal, depth): its root ends flat there."""
    lod = part.tool.lod
    if lod > lv:
        return
    m, sides = axis_frame(foot, axis), (sides, 5, 4)[lod]
    ax = Vector(axis).normalized()
    turn_ = seed * 1.9
    rows = [(0.80, 0.0, 0.0), (1.0, 0.20, 0.0), (0.84, 0.70, 0.07)] if lod < 2 else [(0.9, 0.0, 0.0), (0.9, 0.70, 0.0)]
    verts = []
    for k0, (q, z, wild) in enumerate(rows):
        for k in range(sides):
            a = 2 * math.pi * k / sides + turn_
            rr = r * q * (1 + 0.10 * math.sin(2.4 * k + seed))
            p = m @ Vector((rr * math.cos(a), rr * math.sin(a), h * (z + wild * math.sin(1.7 * k + 2.1 * seed))))
            if k0 == 0 and ground is not None:
                p = p + ax * ((ground[2] - (p - Vector(ground[0])).dot(ground[1])) / ax.dot(ground[1]))
            verts.append(tuple(p))
    verts.append(tuple(m @ Vector((r * 0.18 * math.cos(seed), r * 0.18 * math.sin(seed), h))))
    faces, colors = [tuple(range(sides))[::-1]], ["glow_pink"]
    for k in range(sides):
        j = (k + 1) % sides
        for i in range(len(rows) - 1):
            faces.append((i * sides + k, i * sides + j, (i + 1) * sides + j, (i + 1) * sides + k))
            colors.append(FACETS[(k + seed) % 6])
        faces.append(((len(rows) - 1) * sides + k, (len(rows) - 1) * sides + j, len(rows) * sides))
        colors.append("glow_rose" if (k + seed) % 3 else "glow_pink")
    add_faces(part, verts, faces, colors)


def bunch(part, foot, n, lead, crystals, ground=None, depth=0.002):
    """Crystals out of one foot point: rows (along u, along v, lean u, lean v, radius, height, level). n = normal of the ground."""
    n, lead = Vector(n).normalized(), Vector(lead).normalized()
    u = n.cross(Vector(Z)).normalized()
    v = u.cross(n)
    for i, (pu, pv, lu, lv_, r, h, level) in enumerate(crystals):
        gem(part, Vector(foot) + u * pu + v * pv, lead + u * lu + v * lv_, r, h, i, (ground or foot, n, depth - 0.0025 * i), level)


def dish(part, foot, n, r, lv=2, color="bone"):
    """Socket of a crystal bunch: a rounded collar with a sunken floor."""
    turn(part, foot, n, [(r * 0.96, -0.026, color), (r * 1.06, 0.02, color), (r * 0.98, 0.066, color), (r * 0.80, 0.080, color), (r * 0.62, 0.050, "aubergine_dark"),
                         (0, 0.030, "aubergine_dark")], 20, lv, thin=(1, 3))


# ------------------------------------------------------------------ trunk and carapace
UNDER = Hull([(2.05, 2.36, 2.10, 1.74, 0.88, 2.2, 2.2), (1.70, 2.60, 2.10, 1.52, 1.52, 2.4, 2.4), (1.05, 2.78, 2.10, 1.33, 1.80, 2.6, 2.6),
              (0.30, 2.84, 2.10, 1.25, 1.96, 2.6, 2.6), (-0.46, 2.84, 2.10, 1.25, 1.90, 2.6, 2.6), (-1.22, 2.76, 2.10, 1.30, 1.70, 2.5, 2.5),
              (-1.75, 2.70, 2.09, 1.36, 1.76, 2.3, 2.3), (-2.35, 2.55, 2.08, 1.51, 1.31, 2.2, 2.2), (-2.85, 2.40, 2.05, 1.77, 0.74, 2.1, 2.1)])
# Lower edge of the carapace: angle on BODY along z. Arches where the thighs swing (measured over all gaits), low between them.
EDGE = monotone([(-2.80, 47.0), (-2.62, 39.5), (-2.40, 35.0), (-2.05, 30.0), (-1.70, 26.5), (-1.50, 26.5), (-1.36, 29.5), (-1.22, 31.0), (-1.08, 28.5), (-0.97, 22.5), (-0.84, 18.0),
                 (-0.74, 23.0), (-0.65, 30.0), (-0.55, 34.8), (-0.46, 36.0), (-0.37, 34.8), (-0.27, 30.0), (-0.18, 23.0), (-0.08, 18.0), (0.02, 22.0), (0.11, 28.0), (0.20, 32.8), (0.30, 34.0),
                 (0.40, 33.0), (0.49, 29.0), (0.57, 23.5), (0.66, 20.0), (0.75, 25.5), (0.84, 32.0), (0.94, 35.8), (1.04, 36.6), (1.15, 36.4), (1.24, 34.2), (1.34, 27.5), (1.45, 20.5), (1.70, 21.0),
                 (1.90, 25.0), (2.03, 35.0)])
SHELL_Z = (-2.80, 2.03)
BAY = (1.12, -1.86, 75.0)                                 # z front, z rear, inner angle of the sunken bays
OUTER = monotone([(SHELL_Z[0], 32.5), (-1.86, 33.6), (-0.60, 39.4), (1.12, 40.0), (SHELL_Z[1], 40.0)])      # their outer angle along z
WALL = (0.03, 0.8)                                        # width of their walls along z and in degrees
SPINE = 77.4                                              # the spine between this angle and its mirror image is sunken as well
RAIL = 76.0                                               # pearl rails beside the spine, hinge line of the vent plates


def brow(z, a):
    """The front edge of the carapace rises to a brow above the field housing."""
    t = min(max((z - 1.84) / (SHELL_Z[1] - 1.84), 0.0), 1.0)
    return 0.17 * t * t * (3 - 2 * t) * max(0.0, math.sin(math.radians(a))) ** 6


def shell_at(z, a, off=0.0):
    return BODY.at(z, a, off) + UP * brow(z, a)


def carapace(b):
    lod = b.tool.lod
    z1, z0, a1 = BAY
    rows = [SHELL_Z[0], -2.62, -2.42, -2.22, -2.04, z0 - WALL[0], z0, -1.62, -1.36, -1.22, -1.08, -0.97, -0.84, -0.65, -0.55, -0.37, -0.27, -0.08, 0.11, 0.20, 0.40, 0.49, 0.66, 0.84, 0.94,
            z1, z1 + WALL[0], 1.24, 1.34, 1.45, 1.62, 1.78, 1.92, SHELL_Z[1]]
    cols = [45, 52, 59, 67, a1, a1 + 0.5, SPINE - 0.7, SPINE, 83, 90]
    margin = (0.0, 0.5)
    if lod == 1:
        rows = [SHELL_Z[0], -2.45, z0 - WALL[0], z0, -1.40, -1.08, -0.84, -0.60, -0.32, -0.08, 0.15, 0.45, 0.66, 0.88, z1, z1 + WALL[0], 1.45, 1.75, SHELL_Z[1]]
        cols, margin = [50, 63, a1, a1 + 0.5, SPINE - 0.7, SPINE, 90], (0.0,)
    if lod == 2:
        rows, cols, margin = [SHELL_Z[0], -1.8, -1.22, -0.84, -0.46, -0.08, 0.30, 0.66, 1.09, 1.45, SHELL_Z[1]], [64, 90], (0.0,)
    dark, main = "aubergine_dark", "aubergine"

    def off(z, a, a0):
        if lod == 2 or not z0 - 1e-6 <= z <= z1 + 1e-6:
            return -0.06 if lod == 2 and 40 < a < 85 and z0 < z < z1 else 0.0
        return -0.14 if a0 - 1e-6 <= a <= a1 + 1e-6 else -0.075 if a >= SPINE - 1e-6 else 0.0
    verts, faces, colors, count = [], [], [], 0
    for i, z in enumerate(rows):
        e = EDGE(z)[0]
        a0 = OUTER(z)[0]
        half = cols if lod == 2 else [a0 - WALL[1], a0] + cols
        if e + 2 > half[0]:                                 # the ends are narrower
            half = [90 - (90 - c) * (88 - e) / (90 - half[0]) for c in half]
        half = [lerp(e, half[0], m) for m in margin] + half
        right = [(shell_at(z, a, off(z, a, a0)), a) for a in half]
        ring = [p for p, _ in right] + [mir(p, -1) for p, _ in reversed(right[:-1])]
        lip = ring[0]
        ring += [Vector((-lip.x * 0.60, lip.y - 0.03, z)), Vector((lip.x * 0.60, lip.y - 0.03, z))]
        count = len(ring)
        verts += [(p.x, p.y, z) for p in ring]
        if i:
            zm = (z + rows[i - 1]) / 2
            for k in range(count):
                j = (k + 1) % count
                faces.append(((i - 1) * count + k, (i - 1) * count + j, i * count + j, i * count + k))
                h = min(k, 2 * (len(half) - 1) - 1 - k)      # column seen from its own side
                am = (half[h] + half[h + 1]) / 2 if 0 <= h < len(half) - 1 else 0
                sunk = z0 - WALL[0] < zm < z1 + WALL[0] and (a0 - WALL[1] < am < a1 + 0.5 or am > SPINE - 0.7)
                rest = lod < 2 and (zm > z1 and am > 25 or zm < z0 - WALL[0] and am > 43)
                colors.append(dark if sunk or rest or h < 0 or k >= count - 3 else main)
    faces += [tuple(range(count))[::-1], tuple(range((len(rows) - 1) * count, len(rows) * count))]
    add_faces(b, verts, faces, colors + [dark, dark])


TEETH = ((-0.84, 0.28, 0.092, 0.55, 0.04), (-0.08, 0.34, 0.100, 0.55, 0.04), (0.66, 0.36, 0.105, 0.75, 0.04),    # z, length, radius, rise, seat
         (1.47, 0.40, 0.105, 1.10, 0.04), (1.66, 0.33, 0.092, 0.95, 0.04), (1.82, 0.26, 0.078, 0.95, 0.04))


def rim(b):
    """Pearl rim round the whole edge of the carapace, one closed loop, and the bone teeth on it."""
    lod = b.tool.lod
    z0, z1 = SHELL_Z
    if lod == 0:
        zs = [-2.71, -2.62, -2.52, -2.40, -2.28, -2.16, -2.04, -1.92, -1.80, -1.69, -1.57] + [-1.45 + 0.095 * k for k in range(31)] + [1.48, 1.58, 1.68, 1.78, 1.86, 1.93, 1.98]
    elif lod == 1:
        zs = [-2.62, -2.3, -1.95, -1.62, -1.40, -1.22, -1.08, -0.84, -0.60, -0.46, -0.32, -0.08, 0.15, 0.30, 0.45, 0.66, 0.88, 1.04, 1.18, 1.32, 1.45, 1.75, 1.92]
    else:
        zs = [-2.5, -1.8, -1.22, -0.84, -0.46, -0.08, 0.30, 0.66, 1.09, 1.45, 1.8]
    side = [(z, EDGE(z)[0]) for z in zs]
    front = [(z1, a) for a in ((35, 46, 58, 73, 90) if lod < 2 else (36, 90))]
    rear = [(z0, a) for a in ((90, 74, 59, 47) if lod < 2 else (90, 47))]
    right = rear[1:] + side + front[:-1]
    path = [(rear[0], 1)] + [(p, 1) for p in right] + [(front[-1], 1)] + [(p, -1) for p in reversed(right)]
    pts = [mir(shell_at(z, a, 0.018), s) for (z, a), s in path]
    ups = [mir(BODY.normal(z, a), s) for (z, a), s in path]
    slim = [min(1.0, max(0.0, (a - 20) / 13)) if z0 < z < z1 else 0.2 for (z, a), _ in path]                    # slender on the arches
    n = (6, 6, 4)[lod]
    m = len(pts)
    verts, faces, colors = [], [], []
    for i, p in enumerate(pts):
        d = (pts[(i + 1) % m] - pts[i - 1]).normalized()
        up = (ups[i] - d * ups[i].dot(d)).normalized()
        out = d.cross(up)
        for k in range(n):
            a = 2 * math.pi * (k + 0.5) / n
            verts.append(tuple(p + out * (math.cos(a) * lerp(0.118, 0.080, slim[i])) + up * (math.sin(a) * lerp(0.086, 0.062, slim[i]))))
    for i in range(m):
        j = (i + 1) % m
        faces += [(i * n + k, i * n + (k + 1) % n, j * n + (k + 1) % n, j * n + k) for k in range(n)]
        colors += ["pearl" if k < n / 2 else "pearl_shade" for k in range(n)]
    add_faces(b, verts, faces, colors)
    for z, h, r, rise, seat in TEETH:
        a = EDGE(z)[0]
        out = BODY.normal(z, a)
        out = Vector((out.x, rise, out.z)).normalized()
        for s in (-1, 1):
            horn(b, mir(shell_at(z, a) + out * seat, s), mir(out, s), r, h + 0.05, bend=mir((-0.12, 0.06, 0.12), s), n=6, lv=2)


def trunk(b):
    UNDER.core(b, -2.85, 2.05, 0.0, "aubergine_dark", 14, 22)
    # hip sockets: a cup that opens outwards and upwards, where the thigh swings, on a stout root out of the trunk
    for i in range(LEGS):
        hip, d, _ = leg_frame(i)
        way = (d * 0.50 + UP * 0.87).normalized()
        tapered(b, [(*(hip - d * 0.95 + UP * 0.02), 0.34), (*(hip - d * 0.52 - UP * 0.14), 0.315), (*(hip - d * 0.20 - UP * 0.26), 0.20)], "aubergine_dark", 10, 2, lv=1)
        turn(b, hip, way, [(0.15, -0.44, "pearl_shade"), (0.30, -0.33, "pearl_shade"), (0.368, -0.17, "pearl"), (0.372, -0.09, "pearl"), (0.350, -0.055, "pearl"), (0.326, -0.07, "aubergine_dark"),
                           (0.27, -0.20, "aubergine_dark"), (0, -0.345, "aubergine_dark")], 22, 1, (1, 4, 6))
    # soft pleats of the flanks between the sockets
    for s in (-1, 1):
        for z in (-0.84, -0.08, 0.66):
            pane(b, on_hull(UNDER, z - 0.085, z + 0.085, -34, 30, 0.035, s), 2, 4, (0.5, 0.18), 0.0, 0.06, "membrane", "membrane", 0.7, lv=0)
    # belly: pearl bands, broken round the heart
    for z0, z1, c in ((-2.72, -2.12, "pearl_shade"), (-2.06, -1.44, "pearl"), (-1.38, -0.78, "pearl"), (0.58, 1.10, "pearl"), (1.16, 1.60, "pearl_shade")):
        pane(b, on_hull(UNDER, z0, z1, -142, -38, 0.045), 4, 8, (0.16, 0.06), 0.0, 0.075, c, c, 0.35)
    for s in (-1, 1):
        pane(b, on_hull(UNDER, -0.72, 0.52, -71.5, -38, 0.045, s), 5, 4, (0.08, 0.14), 0.0, 0.075, "pearl", "pearl", 0.35, lv=1)
    floor = Vector((0, UNDER.at(HEART.z, -90).y, HEART.z))
    hoop(b, floor, -UP, [(0.62, -0.05, "bone"), (0.70, 0.06, "bone"), (0.66, 0.13, "bone"), (0.58, 0.15, "bone"), (0.51, 0.08, "aubergine_dark"), (0.52, -0.05, "aubergine_dark")], 34)
    for z in (-2.09, -1.41, 1.13):
        line(b, [UNDER.at(z, a, 0.012) for a in (-128, -115, -102, -90, -78, -65, -52)], 0.020, steps=1, lv=0)


def stern(b):
    """Collar the tail comes out of, scales and vein over it, socket of the rear crystal."""
    m = axis_frame((0, TAIL[0].y, -2.80), -Vector(Z))
    loft(b, m, [(0.60, 0.36, -0.10, "pearl_shade"), (0.62, 0.38, 0.08, "pearl_shade"), (0.60, 0.365, 0.12, "pearl_shade"), (0.56, 0.325, 0.125, "pearl_shade"), (0.54, 0.31, 0.07, "aubergine_dark")],
         30, 2.6, thin=(2,))
    for s in (-1, 1):
        pane(b, on_hull(BODY, -2.60, -2.03, 47, 75, 0.055, s), 4, 5, (0.12, 0.12), 0.014, 0.10, "aubergine", "pearl_shade", lv=1)
    dish(b, TAIL_CRYSTAL + UP * 0.045, BODY.normal(TAIL_CRYSTAL.z, 90), 0.20, 1)


def back(b):
    """Front shields, spine, rails, veins and what lies under the vent plates."""
    lod = b.tool.lod
    pane(b, on_hull(BODY, 1.26, 1.72, 71, 109, 0.060), 3, 6, (0.16, 0.10), 0.014, 0.11, "aubergine", "pearl_shade", 0.75, lv=1)
    turn(b, BODY.at(1.185, 90), BODY.normal(1.185, 90), [(0.055, -0.03, "bone"), (0.058, 0.012, "bone"), (0.035, 0.034, "bone")], 8, 0)
    for s in (-1, 1):
        pane(b, on_hull(BODY, 1.27, 1.86, 32.5, 55, 0.060, s), 4, 5, (0.12, 0.13), 0.014, 0.11, "aubergine", "pearl_shade", 0.6, lv=1)
        # rail beside the spine, runs into the socket of the crown
        line(b, [mir(BODY.at(z, RAIL, 0.018), s) for z in (1.20, 0.85, 0.5, 0.1, -0.3, -0.7, -1.05, -1.32)], 0.040, "pearl", 2, 7)
        # veins: from the yoke to the shoulders, on the outer margin, over the stern
        line(b, [mir(BODY.at(z, a, 0.004), s) for z, a in ((1.185, 88.6), (1.20, 72), (1.20, 60), (1.20, 51), (1.21, 43))], 0.018)
        line(b, [mir(BODY.at(z, a, 0.004), s) for z, a in ((1.20, 66), (1.36, 62.5), (1.42, 58.0))], 0.014, lv=0)
        line(b, [mir(BODY.at(z, a, 0.004), s) for z, a in ((-1.96, 62), (-1.955, 51), (-1.99, 42.5), (-2.18, 41.5), (-2.36, 43))], 0.018)
        # under the plates: gill ribs over a glowing floor
        for k in range(9):
            z = 0.98 - k * 0.335
            line(b, [mir(BODY.at(z, a, o), s) for a, o in ((41.5, -0.180), (48, -0.084), (57, -0.078), (66, -0.084), (73.0, -0.180))], 0.038, "membrane", 1, 4, lv=0)
            if k < 8:
                line(b, [mir(BODY.at(z - 0.167, a, -0.130), s) for a in (46, 59, 71)], 0.024, "glow_pink", 1, 4, lv=0)
    if lod == 0:
        for z in (-0.72, -0.88, -1.04):
            p, n = BODY.at(z, 90, -0.075), BODY.normal(z, 90)
            loft(b, axis_frame(p, n), [(0.052, 0.16, -0.03, "bone"), (0.052, 0.155, 0.05, "bone"), (0.030, 0.07, 0.10, "bone")], 14, 2.4)
    # socket of the crown: a deep collar with talons; the crystal turns and rises inside it
    c = Vector((CROWN.x, 0, CROWN.z))
    hoop(b, c, UP, [(0.46, 2.76, "pearl"), (0.55, 2.90, "pearl"), (0.535, 3.08, "pearl"), (0.47, 3.17, "bone"), (0.40, 3.19, "bone"), (0.365, 3.13, "aubergine_dark"), (0.365, 2.76, "aubergine_dark")], 34)
    for k in range(6):
        a = math.radians(30 + 60 * k)
        d = Vector((math.cos(a), 0, math.sin(a)))
        horn(b, c + d * 0.475 + UP * 3.10, d * 0.35 + UP, 0.070, 0.30, bend=-d * 0.30, n=6, lv=1)


def saddle(b):
    """Flat kneeling pad (SEAT_PAD) on a flared foot, a roll behind the feet, the bearing of the yoke."""
    m = level_frame((0, 0, -0.01))
    loft(b, m, [(0.25, 0.34, 3.02, "pearl_shade"), (0.25, 0.35, 3.18, "pearl_shade"), (0.33, 0.43, 3.32, "pearl"), (0.445, 0.53, 3.41, "pearl"), (0.46, 0.545, 3.455, "pearl"),
                (0.435, 0.52, 3.485, "pearl"), (0.40, 0.485, 3.47, "pearl")], 34, 3.2, thin=(1, 4))
    for s in (-1, 1):
        def at(x, y, o, s=s):
            soft = 0.010 * (1 - x * x) * (1 - y * y)          # the cushion gives a little in the middle
            return Vector((s * (0.205 + 0.187 * x), SEAT.y - soft + o, 0.03 + 0.435 * y))
        pane(b, at, 3, 5, (0.16, 0.08), -0.004, 0.085, "graphite", "graphite", 0.35)
    roll = Tube([(-0.40, 3.475, -0.44, 0.05, 0.05), (-0.30, 3.555, -0.485, 0.075, 0.075), (0, 3.58, -0.495, 0.085, 0.085), (0.30, 3.555, -0.485, 0.075, 0.075), (0.40, 3.475, -0.44, 0.05, 0.05)])
    roll.solid(b, "graphite", nt=8, na=11)
    for s in (-1, 1):                                       # bone clasps hold the roll
        turn(b, (s * 0.235, 3.566, -0.489), (1, -0.13 * s, 0), [(0.02, -0.026, "bone"), (0.094, -0.024, "bone"), (0.094, 0.024, "bone"), (0.02, 0.026, "bone")], 20, lv=1)
    turn(b, (YOKE.x, 0, YOKE.z), UP, [(0.21, 2.98, "pearl_shade"), (0.20, 3.10, "pearl"), (0.155, 3.20, "pearl"), (0.150, 3.24, "pearl"), (0.125, 3.25, "aubergine_dark"), (0.10, 3.21, "aubergine_dark"),
                                       (0, 3.17, "aubergine_dark")], 24, thin=(1, 3, 5))


# ------------------------------------------------------------------ vent plates and crystals
def plate_at(k, s):
    """Vent plate k: a scale that rises to the rear over the next one."""
    z0, z1 = PLATES[k][0], PLATES[k][1] - (0.10 if k < 2 else 0.06)

    def at(x, y, o):
        u, v = (x + 1) / 2, (y + 1) / 2
        dome = 0.045 * (1 - x * x) * (1 - y * y)
        return mir(BODY.at(lerp(z0, z1, u), lerp(OUTER(lerp(z0, z1, u))[0] + 1.6, 74.4, v), lerp(0.0, 0.105, u) + dome + o), s)
    return at


def plate_spot(k, s):
    """Point of plate k under its crystals and the normal of the plate there."""
    at = plate_at(k, s)
    z, z0, z1 = sum(PLATES[k]) / 2 - 0.10, PLATES[k][0], PLATES[k][1] - (0.10 if k < 2 else 0.06)
    x, a0 = 2 * (z0 - z) / (z0 - z1) - 1, OUTER(z)[0] + 1.6
    y = 2 * (52.0 - a0) / (74.4 - a0) - 1
    n = (at(x + 0.02, y, 0) - at(x - 0.02, y, 0)).cross(at(x, y + 0.02, 0) - at(x, y - 0.02, 0)).normalized()
    return at(x, y, 0), n if n.y > 0 else -n


def plate(g, k, s):
    at = plate_at(k, s)
    pane(g, at, 6, 7, (0.13, 0.075), 0.024, 0.048, "aubergine", "pearl", 0.42)
    dish(g, *plate_spot(k, s), 0.215, 1)
    for rows in (((0.10, 0.86), (0.13, 0.55), (0.16, 0.20)), ((0.10, -0.42), (-0.12, -0.58), (-0.42, -0.70)), ((0.42, -0.30), (0.56, -0.50), (0.62, -0.72))):
        line(g, [at(x, y, 0.004) for x, y in rows], 0.016, lv=0)
    # knuckles round the rail, on the hinge line
    p = plate_pivot(k, s)
    for z in (0.20, -0.20):
        q = p + Vector((0, BODY.at(p.z + z, RAIL).y - BODY.at(p.z, RAIL).y, z))
        turn(g, q, Z, [(0.062, -0.075, "bone"), (0.094, 0.0, "bone"), (0.062, 0.075, "bone")], 9, lv=0)


CLUSTERS = (                                              # along u (outwards), along v (forwards), lean u, lean v, radius, height, level
    ((0.0, 0.0, 0.0, 0.0, 0.092, 0.80, 2), (0.075, -0.05, 0.42, -0.20, 0.066, 0.54, 1), (-0.05, 0.085, -0.22, 0.36, 0.060, 0.46, 1), (-0.07, -0.065, -0.26, -0.34, 0.055, 0.40, 0),
     (0.06, 0.085, 0.44, 0.40, 0.048, 0.30, 0)),
    ((0.0, 0.0, 0.05, -0.05, 0.098, 0.90, 2), (0.07, 0.065, 0.40, 0.24, 0.070, 0.60, 1), (-0.07, 0.05, -0.28, 0.24, 0.058, 0.44, 1), (0.03, -0.095, 0.12, -0.44, 0.060, 0.50, 0),
     (-0.075, -0.06, -0.40, -0.30, 0.046, 0.30, 0)),
    ((0.0, 0.0, 0.08, -0.12, 0.088, 0.72, 2), (0.075, 0.045, 0.46, 0.14, 0.064, 0.50, 1), (-0.045, -0.08, -0.10, -0.42, 0.060, 0.46, 1), (-0.06, 0.075, -0.24, 0.34, 0.052, 0.36, 0),
     (0.05, -0.085, 0.48, -0.36, 0.045, 0.28, 0)))


def cluster(g, k, s):
    foot, lead = cluster_base(k, s)
    ground, n = plate_spot(k, s)
    # u = n x z points to +x on both sides' own mirror image: the left bunch is the mirrored right one
    rows = [(s * pu, pv, s * lu, lv_, r, h, level) for pu, pv, lu, lv_, r, h, level in CLUSTERS[k]]
    bunch(g, foot, n, lead, rows, ground)


def crown(g):
    foot = CROWN - UP * 0.44
    gem(g, foot, UP, 0.235, CROWN_TIP - foot.y, 3, lv=2, sides=6)
    if g.tool.lod < 2:
        turn(g, CROWN, UP, [(0.20, -0.40, "bone"), (0.315, -0.36, "bone"), (0.325, 0.06, "bone"), (0.30, 0.15, "bone"), (0.20, 0.17, "bone")], 26, thin=())
    for k, (deg, lean, r, h, level) in enumerate(((15, 0.27, 0.105, 0.98, 1), (88, 0.40, 0.085, 0.72, 1), (150, 0.24, 0.098, 1.12, 1), (222, 0.38, 0.080, 0.66, 1), (290, 0.30, 0.092, 0.86, 1))):
        a = math.radians(deg)
        d = Vector((math.cos(a), 0, math.sin(a)))
        gem(g, CROWN + d * 0.185 + UP * 0.02, d * lean + UP, r, h, k + 1, lv=level)


# ------------------------------------------------------------------ yoke, gills, heart, tail
def yoke(g):
    ball(g, YOKE, 0.115, "safety", 18, lv=2)
    col = Tube([(0, 3.33, 0.92, 0.062, 0.062), (0, 3.62, 1.00, 0.078, 0.070), (0, 3.92, 0.98, 0.066, 0.060), (0, 4.13, 0.86, 0.058, 0.055)], Z)
    col.solid(g, "bone", nt=8, na=12)
    pane(g, col.scale(0.16, 0.74, 20, 160, 0.022, 0.018), 5, 4, (0.10, 0.18), 0.008, 0.040, "pearl", "pearl", 0.6, lv=1)      # shield on its front
    line(g, [col.at(t, 90, 0.026) for t in (0.24, 0.42, 0.62)], 0.012, lv=0)
    for s in (-1, 1):
        bar = Tube([(s * 0.050, 4.16, 0.83, 0.040, 0.040), (s * 0.15, 4.235, 0.755, 0.040, 0.040), (s * 0.25, 4.315, 0.605, 0.032, 0.032), (s * 0.34, 4.33, 0.53, 0.028, 0.028),
                    (s * 0.46, 4.325, 0.485, 0.028, 0.028)])
        bar.solid(g, "bone", 0.0, 1.0, 9, 9)
        Tube([(*bar.frame(t)[0], 0.046, 0.046) for t in (0.56, 0.68, 0.80, 0.93)]).solid(g, "graphite", nt=4, na=10, lv=1)
        turn(g, (s * 0.462, 4.325, 0.485), (s, 0, -0.35), [(0.02, -0.035, "pearl"), (0.052, -0.015, "pearl"), (0.052, 0.015, "pearl"), (0.028, 0.038, "pearl")], 18, 2, (0, 3))
    top = Vector((0, 4.15, 0.845))
    turn(g, top, (0, 1, 0.35), [(0.045, -0.095, "pearl"), (0.092, -0.050, "pearl"), (0.096, 0.015, "pearl"), (0.060, 0.055, "pearl")], 20, 2, (0,))
    gem(g, top + Vector((0, 0.03, 0.01)), (0, 1, 0.35), 0.045, 0.21, 2, lv=1)


def gill(g, j, s):
    z, a = GILL[j]
    long = (0.26, 0.24, 0.24)[j]
    high = (17.0, 17.0, 16.0)[j]

    def at(x, y, o):
        u = (x + 1) / 2
        return mir(BODY.at(z - long * u + 0.05 * y * y, a - 10 + y * (high - 3.0 * u), 0.020 + 0.080 * u * (1 - 0.5 * y * y) + o), s)
    pane(g, at, 2, 5, (0.30, 0.12), 0.010, 0.030, "membrane", "pearl", 0.75, lv=1)
    line(g, [mir(BODY.at(z + 0.05 * d * d, a - 10 + d * high, 0.004), s) for d in (-0.72, 0, 0.72)], 0.034, "bone", 1, 6, lv=0)


def heart(g):
    m = level_frame(HEART, -1)
    loft(g, m, [(0, 0, -0.16, "glow_pink"), (0.27, 0.32, -0.10, "glow_pink"), (0.35, 0.41, 0.0, "glow_pink"), (0.31, 0.36, 0.09, "glow_pink"), (0.20, 0.235, 0.155, "glow_rose"), (0, 0, 0.18, "glow_rose")],
         26, 2.2, thin=(1, 3))
    for k in range(6):                                      # darker cords on it
        a = math.radians(30 + 60 * k)
        c, s = math.cos(a), math.sin(a)
        line(g, [m @ Vector((c * r, s * r * 1.17, h)) for r, h in ((0.335, -0.03), (0.33, 0.052), (0.245, 0.137), (0.135, 0.168))], 0.026, "rose_quartz", 1, 4, lv=0)


TAIL_SIZE = ((0.44, 0.150), (0.40, 0.140), (0.31, 0.115), (0.15, 0.065))


def tail_tube(i):
    a, b = TAIL[i], TAIL[i + 1]
    d = (b - a).normalized()
    up = Vector(X).cross(d)                                 # away from the curl
    up = up if up.y > 0 or i == 2 and up.z < 0 else -up
    mid = a.lerp(b, 0.5) + up * 0.03
    (w0, h0), (w1, h1) = TAIL_SIZE[i], TAIL_SIZE[i + 1]
    return Tube([(*a, w0, h0), (*mid, (w0 + w1) / 2, (h0 + h1) / 2), (*b, w1, h1)], up), d, up


def tail(g, i):
    tube, d, up = tail_tube(i)
    p = TAIL[i]
    w, h = TAIL_SIZE[i]
    turn(g, p, X, [(h * 0.80, -w * 0.88, "safety"), (h * 1.17, -w * 0.80, "safety"), (h * 1.17, w * 0.80, "safety"), (h * 0.80, w * 0.88, "safety")], 20, lv=1)
    tube.solid(g, "membrane", 0.0, 0.94 if i < 2 else 0.84, 5, 13)
    pane(g, tube.scale(0.36 if i == 0 else 0.10, 1.03 if i < 2 else 0.96, 6, 174, 0.050, 0.088 if i < 2 else 0.050), 4, 8, (0.14, 0.09), 0.018, 0.040, "aubergine", "pearl", 0.35)
    pane(g, tube.scale(0.24, 0.76, -42, -138, 0.028), 3, 4, (0.2, 0.2), 0.0, 0.05, "pearl_shade", "pearl_shade", 0.5, lv=1)
    line(g, [tube.at(t, 90, lerp(0.054, 0.092 if i < 2 else 0.054, t)) for t in ((0.44, 0.62, 0.80) if i == 0 else (0.28, 0.55, 0.78))], 0.018, lv=0)
    if i == 2:                                              # fan of five feathers
        for k in (-2, -1, 1, 2, 0):
            if g.tool.lod == 2 and k % 2:
                continue
            a = math.radians(27 * k)
            out = (d * math.cos(a) + Vector(X) * math.sin(a)).normalized()
            across = up.cross(out).normalized()
            root, long, wide = TAIL[3] - d * 0.10 + out * 0.02 + Vector(((0.052 if g.tool.lod < 2 else 0.02) * k, 0, 0)), (0.43, 0.40, 0.35)[abs(k)], (0.105, 0.098, 0.088)[abs(k)]
            lift = 0.046 * (2 - abs(k)) - 0.045

            def at(x, y, o, root=root, out=out, across=across, long=long, wide=wide, lift=lift):
                u = (x + 1) / 2
                return root + out * (long * u) + across * (y * wide * (0.45 + 0.75 * u - 0.25 * u * u)) + up * (lift + 0.05 * u * u + o)
            pane(g, at, 4, 2, (0.16, 0.30), 0.006, 0.028, "membrane" if k % 2 else "pearl", "pearl" if k % 2 else "pearl_shade", 0.9)


# ------------------------------------------------------------------ stage 1: storage sacs beside the tail
SAC = Vector((0, -0.12, -0.10))                           # middle of the sac from its pivot


def storage(st, s):
    c = mir(POD, s) + SAC
    top, low = c + UP * 0.57, c - UP * 0.57
    turn(st, top, UP, [(0.10, -0.110, "pearl"), (0.19, -0.090, "pearl"), (0.19, 0.0, "pearl"), (0.10, 0.055, "pearl"), (0, 0.065, "pearl")], 22, thin=(2,))
    turn(st, low, -UP, [(0.08, -0.06, "pearl"), (0.17, -0.045, "pearl"), (0.15, 0.01, "pearl"), (0, 0.06, "pearl")], 22, 1)
    for k in range(0, 5, 2 if st.tool.lod == 2 else 1):
        a = math.radians(90 - 90 * s + s * (18 + 72 * k))
        d = Vector((math.cos(a), 0, math.sin(a)))
        rib = Tube([(*(c + d * r + UP * y), 0.038, 0.030) for r, y in ((0.13, 0.555), (0.375, 0.345), (0.435, 0.0), (0.375, -0.35), (0.10, -0.570))], d.cross(UP))
        rib.solid(st, "bone", nt=6, na=6)
    for pts in ([(0.52, 2.10, -2.70, 0.075, 0.09), (0.74, 2.36, -2.86, 0.07, 0.07), (1.02, 2.36, -3.10, 0.05, 0.055)],
                [(0.60, 1.86, -2.60, 0.075, 0.09), (0.76, 1.42, -2.76, 0.07, 0.07), (1.02, 1.15, -3.08, 0.05, 0.05)]):
        Tube([(s * x, *rest) for x, *rest in pts]).solid(st, "bone", nt=6, na=8, lv=1)
    gem(st, top + UP * 0.02, UP + Vector((s * 0.12, 0, -0.25)), 0.060, 0.30, 1, lv=1)
    gem(st, top + UP * 0.02 + Vector((s * 0.05, 0, 0.05)), UP + Vector((s * 0.5, 0, 0.25)), 0.040, 0.18, 2, lv=0)


def sac(g, s):
    """Gourd with twelve lobes: pearl ribs, rose windows between them."""
    lod = g.tool.lod
    c = mir(POD, s) + SAC
    n = (20, 12, 8)[lod]
    rows = ((0.104, 0.515), (0.108, 0.42), (0.195, 0.33), (0.262, 0.18), (0.284, 0.0), (0.258, -0.18), (0.180, -0.32), (0.092, -0.42))      # room to swell in the cage
    rows = rows if lod == 0 else rows[::2] + rows[-1:] if lod == 1 else (rows[0], rows[3], rows[5], rows[7])
    verts, faces, colors = [], [], []
    for r, y in rows:
        for k in range(n):
            a = 2 * math.pi * (k + 0.5) / n
            q = r * (1.0 if r < 0.15 or lod else 1.035 if (k // 2) % 2 else 0.965)
            verts.append(tuple(c + Vector((q * math.cos(a), y, q * math.sin(a)))))
    for i in range(len(rows) - 1):
        for k in range(n):
            j = (k + 1) % n
            faces.append((i * n + k, i * n + j, (i + 1) * n + j, (i + 1) * n + k))
            pane_ = (k // 2) % 2 == 1 if lod == 0 else k % 2 == 1
            colors.append("rose_quartz" if pane_ and rows[i + 1][0] > 0.15 and rows[i][0] > (0.15 if lod == 0 else 0) else "pearl")
    faces += [tuple(range(n)), tuple(range((len(rows) - 1) * n, len(rows) * n))]
    add_faces(g, verts, faces, colors + ["pearl", "pearl"])


# ------------------------------------------------------------------ stage 2: storage ring round the crown
def big_storage(st):
    """Bearing ring under the wreath on two forked bone struts from the spine."""
    y = WREATH.y - 0.20
    hoop(st, (0, y, WREATH.z), UP, [(0.71, -0.035, "bone"), (0.85, -0.035, "bone"), (0.87, 0.0, "bone"), (0.85, 0.040, "bone"), (0.71, 0.040, "bone"), (0.69, 0.0, "bone")], 40)
    for e, foot, knee in ((1, (0, 3.02, -0.98), (0, 3.20, -0.86)), (-1, (0, 2.72, -2.26), (0, 2.98, -2.36))):
        for s in (-1, 1):
            a = math.radians(24)
            end = Vector((s * math.sin(a) * 0.78, y - 0.02, WREATH.z + e * math.cos(a) * 0.78))
            Tube([(s * 0.11, foot[1], foot[2], 0.075, 0.075), (s * 0.15, knee[1], knee[2], 0.065, 0.065), (*end, 0.045, 0.045)], X).solid(st, "bone", nt=5, na=8)


def wreath(g):
    R = WREATH_R
    hoop(g, WREATH, UP, [(R - 0.06, -0.135, "pearl_shade"), (R + 0.06, -0.135, "aubergine"), (R + 0.135, -0.04, "aubergine"), (R + 0.145, 0.06, "pearl"), (R + 0.10, 0.09, "pearl"), (R + 0.055, 0.03, "aubergine_dark"),
                         (R - 0.055, 0.03, "pearl"), (R - 0.10, 0.09, "pearl"), (R - 0.145, 0.06, "aubergine"), (R - 0.135, -0.04, "aubergine")], 44)
    count = (12, 10, 7)[g.tool.lod]
    for k in range(count):
        a = 2 * math.pi * k / count
        d, t = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
        q = k % 3
        gem(g, WREATH + d * R + UP * 0.015, UP + d * (0.30, 0.05, 0.42)[q] + t * (0.10, -0.22, 0.24)[q], (0.082, 0.068, 0.060)[q], (0.44, 0.34, 0.27)[q], k, lv=2)


# ------------------------------------------------------------------ stage 3: field arms
def arm_socket(st, s):
    a = mir(FIELD_ARM, s)
    n = mir(BODY.normal(1.36, 42.0), s)
    turn(st, a, n, [(0.25, -0.14, "pearl"), (0.275, -0.04, "pearl"), (0.255, 0.03, "pearl"), (0.215, 0.040, "pearl"), (0.195, 0.0, "aubergine_dark"), (0.17, -0.11, "aubergine_dark")], 26, 1, (1, 4))


def field_arm(g, s):
    a, w = mir(FIELD_ARM, s), mir(FIELD_WHEEL, s)
    ball(g, a, 0.17, "safety", 18, lv=2)
    hub = w - Vector((0, 0, 0.17))
    tube = Tube([(*a, 0.10, 0.10), (s * 1.90, 2.98, 1.62, 0.135, 0.115), (s * 2.05, 3.22, 2.02, 0.120, 0.105), (s * 1.96, 3.27, 2.36, 0.095, 0.085), (*hub, 0.075, 0.075)])
    tube.solid(g, "pearl", 0.03, 1.0, 12, 12)
    front = (20, 160)
    for t0, t1 in ((0.17, 0.47), (0.50, 0.86)):
        pane(g, tube.scale(t0, t1, *front, 0.030, 0.050), 3, 4, (0.13, 0.16), 0.010, 0.050, "aubergine", "bone", 0.5, lv=1)
    line(g, [tube.at(t, 90, 0.044) for t in (0.24, 0.32, 0.41)], 0.014, lv=0)
    line(g, [tube.at(t, 90, 0.046) for t in (0.58, 0.67, 0.77)], 0.014, lv=0)
    horn(g, tube.at(0.49, 50 if s > 0 else 130, -0.02), Vector((s * 0.7, 0.9, -0.5)), 0.055, 0.24, bend=(0, 0.1, -0.35), lv=1)
    turn(g, hub, Z, [(0.09, -0.07, "safety"), (0.135, -0.05, "safety"), (0.135, 0.045, "safety"), (0.10, 0.065, "safety")], 22, 1, (0,))


def field_wheel(g, s):
    """Emitter: a lens in a turbine of curved vanes, three talons and three crystals reach forward from its ring."""
    c = mir(FIELD_WHEEL, s)
    hoop(g, c, Z, [(0.335, -0.06, "aubergine"), (0.425, -0.075, "aubergine"), (0.465, -0.01, "aubergine"), (0.430, 0.055, "pearl"), (0.375, 0.080, "pearl"), (0.330, 0.035, "pearl_shade")], 36)
    turn(g, c, Z, [(0.06, -0.13, "bone"), (0.15, -0.075, "bone"), (0.185, 0.0, "bone"), (0.175, 0.035, "bone"), (0.14, 0.045, "bone")], 24, thin=(1, 3))
    turn(g, c, Z, [(0.150, 0.0, "glow_pink"), (0.148, 0.065, "glow_pink"), (0.095, 0.125, "glow_rose"), (0, 0.150, "glow_rose")], 20, thin=(1,))
    if g.tool.lod:                                          # the vanes become one disc
        turn(g, c, Z, [(0.39, -0.03, "membrane"), (0.39, 0.02, "membrane")], 26)
    for k in range(6):
        a = 2 * math.pi * k / 6

        def at(x, y, o, a=a):
            u = (x + 1) / 2
            r, q = lerp(0.13, 0.37, u), a + s * (0.55 * u + (0.39 - 0.07 * u) * y)
            return c + Vector((r * math.cos(q), r * math.sin(q), -0.005 + 0.030 * y + o))
        pane(g, at, 2, 2, (0.2, 0.3), 0.0, 0.022, "membrane", "membrane", 0.2, lv=0)
    for k in range(3):
        for e, q in enumerate((0.0, math.pi / 3)):
            a = 2 * math.pi * k / 3 + q
            d = Vector((math.cos(a), math.sin(a), 0))
            if e == 0:
                horn(g, c + d * 0.405 + Vector((0, 0, 0.03)), d * 0.25 + Vector(Z), 0.062, 0.34, bend=-d * 0.55, n=6, lv=1)
            else:
                gem(g, c + d * 0.400 + Vector((0, 0, 0.03)), d * 0.30 + Vector(Z), 0.055, 0.25, k, lv=1)


# ------------------------------------------------------------------ all parts
def build(r, b):
    trunk(b)
    carapace(b)
    rim(b)
    stern(b)
    back(b)
    saddle(b)
    for k in range(3):
        for s, _ in SIDES:
            i = 2 * k + (0 if s < 0 else 1)
            g = r.part(f"Panzer{i}", plate_pivot(k, s), b)
            plate(g, k, s)
            cluster(r.part(f"Kristall{i}", cluster_base(k, s)[0], g), k, s)
    g = r.part("Kristall6", TAIL_CRYSTAL, b)
    n = BODY.normal(TAIL_CRYSTAL.z, 90)
    bunch(g, TAIL_CRYSTAL, n, (0, 0.8, -1), ((0, 0, 0, 0, 0.082, 0.58, 2), (0.075, 0.03, 0.42, 0.15, 0.060, 0.42, 1), (-0.075, 0.03, -0.46, 0.10, 0.056, 0.36, 1), (0.0, -0.08, 0.10, -0.30, 0.046, 0.28, 0)), TAIL_CRYSTAL + n * 0.045)
    crown(r.part("Krone", CROWN, b))
    yoke(r.part("Lenker", YOKE, b))
    for s, t in SIDES:
        for j in range(3):
            gill(r.part(f"Kieme_{t}{j}", gill_pivot(j, s), b), j, s)
    parent = b
    for i in range(3):
        parent = r.part(f"Schwanz{i}", TAIL[i], parent)
        tail(parent, i)
    heart(r.part("Herz", HEART, b))

    st = r.part("Kristallspeicher", (0, POD.y, POD.z), b, stage=1)
    for s, t in SIDES:
        storage(st, s)
        sac(r.part("Speichersack_" + t, mir(POD, s), st), s)
    st = r.part("Grossspeicher", WREATH, b, stage=2)
    big_storage(st)
    wreath(r.part("Speicherkranz", WREATH, st))
    st = r.part("Feldschwingen", (0, FIELD_ARM.y, FIELD_ARM.z), b, stage=3)
    for s, t in SIDES:
        arm_socket(st, s)
        g = r.part("Feldarm_" + t, mir(FIELD_ARM, s), st)
        field_arm(g, s)
        field_wheel(r.part("Feldrad_" + t, mir(FIELD_WHEEL, s), g), s)
    r.anchor("Sitzpunkt", SEAT + Vector((0, 0.16, 0)), b)   # the game puts the rider's root 0.2 m below
