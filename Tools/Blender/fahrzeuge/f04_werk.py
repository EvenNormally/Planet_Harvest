"""f04 bucket wheel excavator · drawing helpers for a machine of 30 m (used by all f04_* modules, no other vehicle).

Everything is drawn in Unity space (metres, x right, y up, z forward). `lv` = coarsest level of detail that still shows a
shape (0 close up, 1 middle, 2 always); without it the size decides. Contact rules that keep the audit clean: a shape either
stays clear of its neighbour or dips into it by 2 cm and more; plates never end flush; bars of one lattice plane differ in
thickness where they cross.
"""
import math

from mathutils import Matrix, Vector

import fahrzeug_kit as V
from fahrzeug_kit import K, X, Y, Z, add_faces, axis_frame, bone_frame, trs  # noqa: F401

SIDE = bone_frame((0, 0, 0), Z, Y, X)       # plate(poly (z, y), from x, to x)
FRONT = bone_frame((0, 0, 0), X, Y, Z)      # plate(poly (x, y), from z, to z)
PLAN = bone_frame((0, 0, 0), X, Z, Y)       # plate(poly (x, z), from y, to y)


def vec(*v):
    return Vector(v)


def mir(v, s):
    """The point on the side s (-1 left, 1 right)."""
    return Vector((v[0] * s, v[1], v[2]))


def span(s, a, b):
    """Sorted pair s * a, s * b."""
    return sorted((s * a, s * b))


class Stift(V.Pen):
    """Pen of this machine."""

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        pts = [m @ Vector(v) for v in geo[0]]
        size = max(max(p[i] for p in pts) - min(p[i] for p in pts) for i in range(3))
        if self.lod:
            if self.lod > (lv if lv is not None else 2 if size >= 1.5 else 1 if size >= 0.35 else 0):
                return
            if self.lod == 2 or size < 2.6:
                bevel = 0.0
        elif size < 0.16:
            bevel = 0.0
        self.p.add(geo, m, color, bevel, angle, seg, keep=True)

    def on(self, m):
        """Pen in a frame relative to this one."""
        return Stift(self.p, self.m @ m)

    def ring(self, c, axis, r_in, r_out, z0, z1, color, n=24, chamfer=0.02, lv=None):
        """Closed ring of rectangular section."""
        e = 0.0 if self.lod else min(chamfer, (r_out - r_in) * 0.3, (z1 - z0) * 0.3)
        prof = [(r_in, z0), (r_out - e, z0), (r_out, z0 + e), (r_out, z1 - e), (r_out - e, z1), (r_in, z1)] if e else \
            [(r_in, z0), (r_out, z0), (r_out, z1), (r_in, z1)]
        self.put(K.geo_lathe_z(prof, self.p._n(n), closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def revolve(self, c, axis, rows, n=28, lv=2, coarse=None):
        """Closed turned body in several colours: rows (radius, height, colour of the stretch to the next row), from pole to
        pole or, without poles, closed back to the first row. `coarse` = rows of level 2."""
        if self.lod > lv:
            return
        if self.lod == 2 and coarse:
            rows = coarse
        n = max(8, self.p._n(n))
        m = axis_frame(self.at(c), self.turn @ Vector(axis))
        verts, rings, faces, colors = [], [], [], []
        for r, h, _ in rows:
            if r <= 1e-6:
                rings.append([len(verts)])
                verts.append(m @ Vector((0, 0, h)))
            else:
                rings.append(list(range(len(verts), len(verts) + n)))
                verts += [m @ Vector((r * math.cos(2 * math.pi * (k + 0.5) / n), r * math.sin(2 * math.pi * (k + 0.5) / n), h)) for k in range(n)]
        for i, j in [(i, i + 1) for i in range(len(rows) - 1)] + ([(len(rows) - 1, 0)] if len(rings[0]) > 1 else []):
            a, b = rings[i], rings[j]
            for k in range(n):
                q = (k + 1) % n
                faces.append((a[0], b[q], b[k]) if len(a) == 1 else (a[k], a[q], b[0]) if len(b) == 1 else (a[k], a[q], b[q], b[k]))
                colors.append(rows[i][2])
        add_faces(self.p, verts, faces, colors)

    def rivet(self, pos, axis, r=0.05, color="iron", lv=0):
        """Domed head, its open foot reaches into the plate."""
        if self.lod <= lv:
            self.p.add(V.turned([(r * 1.05, -r * 0.5), (r * 0.9, r * 0.35), (0, r * 0.62)], 6), axis_frame(self.at(pos), self.turn @ Vector(axis)), color, keep=True)

    def rivets(self, a, b, n, axis, r=0.05, color="iron", lv=0):
        a, b = Vector(a), Vector(b)
        for i in range(n):
            self.rivet(a.lerp(b, i / (n - 1) if n > 1 else 0.5), axis, r, color, lv)

    def bolt_ring(self, c, axis, circle_r, count, r=0.05, color="iron", phase=0.0, lv=0):
        m = axis_frame(Vector(c), Vector(axis))
        for i in range(count if self.lod <= lv else 0):
            a = phase + 2 * math.pi * i / count
            self.rivet(m @ Vector((math.cos(a) * circle_r, math.sin(a) * circle_r, 0)), axis, r, color, lv)

    def strap(self, pts, t, w0, w1, color, bevel=0.0, lv=1):
        """Bent sheet: polyline (u, v) in the pen's plane, thickness t to its left (negative: right), from w0 to w1."""
        pts = [Vector(p) for p in pts]
        verts, n = [], len(pts)
        for i, p in enumerate(pts):
            d0 = (p - pts[i - 1]).normalized() if i else (pts[1] - p).normalized()
            d1 = (pts[i + 1] - p).normalized() if i < n - 1 else d0
            n0, n1 = Vector((-d0.y, d0.x)), Vector((-d1.y, d1.x))
            q = p + (n0 + n1) * (t / max(0.2, 1 + n0.dot(n1)))
            verts += [(p.x, p.y, w0), (p.x, p.y, w1), (q.x, q.y, w1), (q.x, q.y, w0)]
        faces = [(0, 1, 2, 3), tuple(4 * n - 4 + k for k in (3, 2, 1, 0))]
        faces += [(4 * i + k, 4 * i + (k + 1) % 4, 4 * i + 4 + (k + 1) % 4, 4 * i + 4 + k) for i in range(n - 1) for k in range(4)]
        self.put((verts, faces), self.m, color, min(bevel, abs(t) * 0.35), 50.0, 1, lv)

    def bar(self, a, b, across, high, color, up=Y, bevel=0.0, lv=None, trim=(0.0, 0.0), end=None):
        """Straight box girder from a to b: `high` is measured along `up`, `across` square to it; end = (across, high) at b."""
        a, b = Vector(a), Vector(b)
        d = (b - a).normalized()
        a, b = a + d * trim[0], b - d * trim[1]
        s = Vector(up).cross(d).normalized()
        t = d.cross(s)
        secs = [[tuple(p + s * (x * w / 2) + t * (y * h / 2)) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
                for p, (w, h) in ((a, (across, high)), (b, end or (across, high)))]
        self.loft(secs, color, bevel, angle=30.0, lv=lv)

    def lamp(self, pos, size, color="glow_amber", axis="z", rot=(0, 0, 0), lv=1, bezel="graphite_dark"):
        """Light bar in a dark bezel. pos = middle of the surface it sits on, axis = local axis it looks along."""
        k, s = "xyz".index(axis[-1]), -1 if axis[0] == "-" else 1
        w, h = size
        f = self.on(trs(pos, rot))
        dims = {0: lambda g, t: (t, h + g, w + g), 1: lambda g, t: (w + g, t, h + g), 2: lambda g, t: (w + g, h + g, t)}[k]

        def off(d):
            return tuple(d * s if i == k else 0 for i in range(3))
        f.box(off(0.005), dims(0.11, 0.07), bezel, bevel=0.0, lv=min(lv, 1))
        f.box(off(0.030), dims(0.0, 0.06), color, bevel=0.0, lv=lv)

    def flood(self, pos, axis, r=0.17, color="glow_cyan", lv=1):
        """Floodlight: drum with a lit lens, looks along `axis`."""
        self.revolve(pos, axis, [(0, -r * 1.3, "graphite"), (r * 0.55, -r * 1.25, "graphite"), (r, -r * 0.4, "graphite"), (r * 1.08, r * 0.35, "graphite_dark"),
                                 (r * 0.86, r * 0.35, color), (r * 0.80, r * 0.18, color), (0, r * 0.24, color)], 12, lv)

    def stripes(self, pos, size, count, rot=(0, 0, 0), lv=1):
        """Slanted warning stripes on a dark plate."""
        w, h, t = size
        f = self.on(trs(pos, rot))
        f.box((0, 0, 0), (w, h, t), "graphite_dark", bevel=0.0, lv=lv)
        step = (w - h * 0.6) / count
        for i in range(count):
            x = -w / 2 + step * (i + 0.24)
            f.plate([(x, -h * 0.42), (x + step * 0.5, -h * 0.42), (x + step * 0.5 + h * 0.5, h * 0.42), (x + h * 0.5, h * 0.42)],
                    0.0, t * 0.5 + 0.012, "hazard", 0, lv=lv)


# ------------------------------------------------------------------ steelwork
def tube_line(pen, pts, r, color, lv=1, n=6):
    """Pipe with mitred corners through the points (cheap: no rounding)."""
    if pen.lod <= lv:
        n = n if pen.lod == 0 else 4
        pen.p.add(K.geo_sweep([tuple(pen.at(p)) for p in pts], K.circle(r, n)), None, color, keep=True)


def railing(pen, pts, h=1.0, color="safety", lv=1, up=Y, posts=True):
    """Hand rail, knee rail and posts along foot points; the posts stand 6 cm deep in the floor."""
    pts, u = [Vector(p) for p in pts], Vector(up).normalized()
    if pen.lod > lv:
        return
    tube_line(pen, [p + u * h for p in pts], 0.045, color, lv)
    if pen.lod == 0:
        tube_line(pen, [p + u * h * 0.54 for p in pts], 0.028, "iron", 0, 5)
    for i, p in enumerate(pts if posts else ()):
        pen.tube(p - u * 0.06, p + u * h, 0.034, "graphite", 6, chamfer=0, open=1 if i in (0, len(pts) - 1) else 3, lv=lv if pen.lod == 0 else 1)


def ladder(pen, foot, head, width, rungs, across=X, color="safety", lv=1):
    foot, head = Vector(foot), Vector(head)
    side = Vector(across).normalized() * width / 2
    for e in (-1, 1):
        pen.tube(foot + side * e, head + side * e, 0.038, color, 6, chamfer=0, lv=lv)
    for i in range(rungs):
        p = foot.lerp(head, (i + 0.5) / rungs)
        pen.tube(p - side, p + side, 0.024, "iron", 5, chamfer=0, open=3, lv=0)


def lattice(pen, lower, upper, bays, chord, web, normal=X, colors=("hull_dark", "iron"), lv=(2, 1), posts=True, start=0, ends=True):
    """Lattice girder in one plane. lower and upper = (from, to) of the chords; chord = (in plane, along normal); web = thickness
    of the diagonals; they run in zigzag, the posts are thinner so that they never lie flush with them."""
    (a0, a1), (b0, b1) = [tuple(Vector(p) for p in c) for c in (lower, upper)]
    for p, q in ((a0, a1), (b0, b1)):
        pen.bar(p, q, chord[0], chord[1], colors[0], up=normal, bevel=0.03, lv=lv[0])
    for i in range(bays):
        t0, t1 = i / bays, (i + 1) / bays
        p, q = (a0.lerp(a1, t0), b0.lerp(b1, t1)) if (i + start) % 2 == 0 else (b0.lerp(b1, t0), a0.lerp(a1, t1))
        w = web * (1.0 if i % 2 else 0.84)
        pen.bar(p, q, w, w, colors[1], up=normal, lv=lv[1])
    if posts:
        for i in range(0 if ends else 1, bays + (1 if ends else 0)):
            t = i / bays
            pen.bar(a0.lerp(a1, t), b0.lerp(b1, t), web * 0.62, web * 0.62, colors[1], up=normal, lv=0)


def joint(pen, c, axis, r, h=0.10, color="safety", eye="graphite", bolts=8, lv=2, glow=None):
    """Round bearing cap: coloured rim, dark dished face, centre nut."""
    rows = [(0, -0.08, color), (r, -0.08, color), (r, h * 0.6, color), (r * 0.9, h, color), (r * 0.66, h, eye), (r * 0.60, h * 0.45, eye),
            (r * 0.32, h * 0.45, glow or "iron"), (r * 0.28, h * 1.05, glow or "iron"), (0, h * 1.1, "iron")]
    pen.revolve(c, axis, rows, 28 if r > 0.4 else 18, lv, [(0, -0.08, color), (r, -0.08, color), (r, h, eye), (0, h, eye)])
    ax = Vector(axis).normalized()
    if bolts:
        pen.bolt_ring(Vector(c) + ax * h, ax, r * 0.78, bolts, max(0.03, r * 0.07), "graphite_dark")


def tooth(pen, base, out, along, size, tip="chrome", lv=1):
    """Digging tooth: tapered block with a chisel tip, one closed body in two colours."""
    if pen.lod > lv:
        return
    out, along = Vector(out).normalized(), Vector(along).normalized()
    m = bone_frame(base, along, out, along.cross(out).normalized())
    w, h = size * 0.5, size
    rows = ((0.62, -0.14 * h, 0.55), (0.52, h * 0.55, 0.42), (0.30, h, 0.10))
    verts = [m @ Vector(p) for a, y, b in rows for p in ((-w * a, y, -w * b), (w * a, y, -w * b), (w * a, y, w * b), (-w * a, y, w * b))]
    faces = [(3, 2, 1, 0), (8, 9, 10, 11)] + [(o + k, o + (k + 1) % 4, o + 4 + (k + 1) % 4, o + 4 + k) for o in (0, 4) for k in range(4)]
    add_faces(pen.p, verts, faces, ["tooth", tip] + ["tooth"] * 4 + [tip] * 4)


def beacon(r, owner, name, base, s=1.0, color="glow_amber", up=Y):
    """Rotating warning light: the foot belongs to `owner`, the lens is a part of its own."""
    b, base, u = Stift(owner), Vector(base), Vector(up).normalized()
    b.tube(base - u * 0.10, base + u * 0.07 * s, 0.17 * s, "graphite", 12, chamfer=0.02, open=1, lv=1)
    c = base + u * (0.07 * s + 0.012)
    p = r.part(name, c, owner)
    Stift(p).lathe(c, u, [(0, 0), (0.12 * s, 0), (0.12 * s, 0.18 * s), (0.09 * s, 0.26 * s), (0, 0.28 * s)], "graphite_dark", 12, lv=2)
    for a0 in (0, 180):
        V.sector(p, c, u, [(0.10 * s, 0.03 * s), (0.145 * s, 0.03 * s), (0.145 * s, 0.17 * s), (0.105 * s, 0.245 * s), (0.07 * s, 0.215 * s)], a0 - 52, a0 + 52, color, 4, lv=1)
    r.motion(name, "spin", Y, 0, 540, "rotating beacon", [("Spin", 400, "Dig"), ("Spin", 140, "Ridden")])
    return p


def octagon(rx, rz, c=0.4):
    """Outline (x, z) of a box with cut corners, c = share of the cut."""
    a, b = rx * (1 - c), rz * (1 - c)
    return [(a, -rz), (rx, -b), (rx, b), (a, rz), (-a, rz), (-rx, b), (-rx, -b), (-a, -rz)]


def quad_box(pen, lower, upper, color, bevel=0.0, lv=None):
    """Body between two outlines (lists of points in the pen's frame, same count)."""
    pen.loft([[tuple(p) for p in lower], [tuple(p) for p in upper]], color, bevel, angle=25.0, lv=lv)


def aim(a, b, a2, b2):
    """Degrees about x (game sense) that turn the line a-b into the line a2-b2 (all in one plane x = const)."""
    u, w = Vector(b) - Vector(a), Vector(b2) - Vector(a2)
    return math.degrees(math.atan2(u.y, u.z) - math.atan2(w.y, w.z))


def turn_x(p, centre, degrees):
    """Point turned about the x axis through `centre` (game sense: + takes y towards z)."""
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    d = Vector(p) - Vector(centre)
    return Vector(centre) + Vector((d.x, d.y * c - d.z * s, d.y * s + d.z * c))


def clear_check(r, points, faces, others, label):
    """Contract check of this module (the kit knows only pairs of parts): the body must not touch the parts `others`."""
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromPolygons([K.B(p) for p in points], faces)
    bad = []
    for p in r.parts:
        if p.name in others and len(p.bm.faces):
            hits = tree.overlap(BVHTree.FromBMesh(p.bm))
            if hits:
                bad.append(f"{label} touches {p.name} ({len(hits)} face pairs)")
    return bad


def rim(pen, outline, y0, y1, inset, color, lv=1, bevel=0.0):
    """Mitred frame along a convex outline (x, z), counter-clockwise or not, from y0 to y1, `inset` wide to the inside."""
    if pen.lod > lv:
        return
    pts = [Vector(p) for p in outline]
    n = len(pts)
    mid = sum(pts, Vector((0, 0))) / n
    inner = []
    for i, p in enumerate(pts):
        d0, d1 = (p - pts[i - 1]).normalized(), (pts[(i + 1) % n] - p).normalized()
        n0, n1 = Vector((-d0.y, d0.x)), Vector((-d1.y, d1.x))
        if n0.dot(mid - p) < 0:
            n0, n1 = -n0, -n1
        inner.append(p + (n0 + n1) * (inset / (1 + n0.dot(n1))))
    verts = [(q.x, y, q.y) for ring, y in ((pts, y0), (pts, y1), (inner, y1), (inner, y0)) for q in ring]
    faces = [(k * n + i, k * n + (i + 1) % n, (k + 1) % 4 * n + (i + 1) % n, (k + 1) % 4 * n + i) for k in range(4) for i in range(n)]
    pen.put((verts, faces), pen.m, color, bevel, 40.0, 1, lv)


def open_box(pen, x, z0, z1, y0, y1, wall, floor, color, inside, bevel=0.0, lv=2):
    """Open bunker as one closed body: y1 = function of z for the rim, `floor` = height of its bottom inside."""
    def ring(dx, dz, y):
        return [(sx * (x - dx), y(z) if callable(y) else y, z) for sx, z in ((-1, z0 + dz), (1, z0 + dz), (1, z1 - dz), (-1, z1 - dz))]
    rings = [ring(0, 0, y0), ring(0, 0, y1), ring(wall, wall, y1), ring(wall, wall, floor)]
    verts = [pen.m @ Vector(p) for q in rings for p in q]
    faces, cols = [(3, 2, 1, 0), (12, 13, 14, 15)], [color, inside]
    for k, c in enumerate((color, color, inside)):
        faces += [(k * 4 + i, k * 4 + (i + 1) % 4, k * 4 + 4 + (i + 1) % 4, k * 4 + 4 + i) for i in range(4)]
        cols += [c] * 4
    if pen.lod <= lv:
        add_faces(pen.p, verts, faces, cols)


__all__ = [n for n in dir() if not n.startswith("_")]
