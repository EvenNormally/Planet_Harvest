"""f05 drift collector · shape library: closed bodies with one colour per strip, thinned out by level of detail.

Form is a pen of the vehicle kit, so fahrzeug_kit._source() names the line in f05_teile.py that called it, not a line in here.
Every method draws ONE closed body. Rows of a profile may end with a level: the coarsest level of detail that still shows them.
"""
import math

from mathutils import Matrix, Vector

import fahrzeug_kit as V
from fahrzeug_kit import add_faces, axis_frame, smooth

ROUND, ALONG = (1.0, 0.50, 0.28), (1.0, 0.50, 0.26)       # corners round a form, stations along it on the three levels


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


def lerp(a, b, t):
    return a + (b - a) * t


def rows_of(rows, lod, base):
    """Rows of a profile that this level still shows; `base` = length of a row without the optional level."""
    return [r[:base] for r in rows if (r[base] if len(r) > base else 2) >= lod]


class Form(V.Pen):
    def n(self, count, least=6):
        return count if self.lod == 0 else max(least, int(round(count * ROUND[self.lod] / 2)) * 2)

    def k(self, count, least=1):
        return count if self.lod == 0 else max(least, int(round(count * ALONG[self.lod])))

    # -- the one mesh builder
    def loft(self, rings, color, front=None, rear=None, closed=False):
        """Skin over rings (lists of points; a list of one point is a pole). color = name or function (strip, corner) -> name;
        front, rear = colour of a flat lid; closed: the last ring joins the first."""
        verts, faces, colors, at = [], [], [], []
        paint = color if callable(color) else lambda i, k: color
        for ring in rings:
            at.append(list(range(len(verts), len(verts) + len(ring))))
            verts += [tuple(p) for p in ring]
        pairs = list(zip(at, at[1:])) + ([(at[-1], at[0])] if closed else [])
        for i, (a, b) in enumerate(pairs):
            m = max(len(a), len(b))
            for k in range(m):
                j = (k + 1) % m
                if len(a) == 1:
                    faces.append((a[0], b[j], b[k]))
                elif len(b) == 1:
                    faces.append((a[k], a[j], b[0]))
                else:
                    faces.append((a[k], a[j], b[j], b[k]))
                colors.append(paint(i, k))
        if not closed:
            for ring, c in ((at[0], front), (at[-1], rear)):
                if len(ring) > 1 and c:
                    faces.append(tuple(ring))
                    colors.append(c)
        add_faces(self.p, verts, faces, colors)

    def turned(self, centre, axis, rows, n=32, lv=2, least=8, squash=1.0, wave=None):
        """Turned body. rows (radius, height, colour of the strip to the next row[, level]); radius 0 = pole. Without poles at both
        ends the profile is closed to a ring. wave = function (angle in degrees) -> factor on the radius."""
        if self.lod > lv:
            return
        rows = rows_of(rows, self.lod, 3)
        n = self.n(n, least)
        m = axis_frame(centre, axis)
        rings = []
        for r, h, _ in rows:
            if r <= 1e-6:
                rings.append([m @ Vector((0, 0, h))])
                continue
            ring = []
            for k in range(n):
                a = 2 * math.pi * (k + 0.5) / n
                q = r * (wave(math.degrees(a)) if wave else 1.0)
                ring.append(m @ Vector((q * math.cos(a), q * squash * math.sin(a), h)))
            rings.append(ring)
        self.loft(rings, lambda i, k: rows[i][2], closed=len(rings[0]) > 1)

    def torus(self, centre, axis, radius, wire, color, n=40, m=8, lv=2, flat=1.0):
        """Round hoop; flat = height : width of its section. A corner of the section points along the axis: a vane that ends in the
        hoop then meets steep sides, never a face that lies flat in the vane."""
        if self.lod > lv:
            return
        m = (m, max(4, m // 2 + 1), 3)[self.lod]
        first = 0.0 if m == 3 else math.pi / 2
        self.turned(centre, axis, [(radius + wire * math.cos(first + 2 * math.pi * k / m), wire * flat * math.sin(first + 2 * math.pi * k / m), color)
                                   for k in range(m)], n, lv)

    def egg(self, centre, axis, radius, half, color, n=20, steps=9, lv=2, point=1.0, low=None, split=None):
        """Egg round `centre`: half height `half`, point > 1 pulls the upper end to a tip. split = (share, colour above it)."""
        if self.lod > lv:
            return
        steps = max(3, self.k(steps, 3)) if self.lod else steps
        rows = []
        for i in range(steps + 1):
            t = i / steps
            r = math.sin(math.pi * t) ** (1.0 if t < 0.5 else point)
            c = split[1] if split and t >= split[0] else color
            rows.append((0.0 if i in (0, steps) else radius * r, -math.cos(math.pi * t) * (half if t >= 0.5 or low is None else low), c))
        self.turned(centre, axis, rows, n, lv, 5)

    def crystal(self, foot, axis, radius, height, color, tip, sides=6, lv=2, waist=0.55, back=0.0):
        """Faceted crystal: pointed foot (`back` below it), belt, tip."""
        if self.lod > lv:
            return
        sides = sides if self.lod == 0 else max(4, sides - 2) if self.lod == 1 else 4
        m = axis_frame(foot, axis)
        ring = lambda r, h, off: [m @ Vector((r * math.cos(2 * math.pi * (k + off) / sides), r * math.sin(2 * math.pi * (k + off) / sides), h)) for k in range(sides)]
        rings = [[m @ Vector((0, 0, -back))], ring(radius * 0.82, height * 0.20, 0), ring(radius, height * waist, 0), [m @ Vector((0, 0, height))]]
        self.loft(rings, lambda i, k: tip if i == 2 else color)

    def tube(self, rows, color, n=8, steps=4, lv=2, flat=1.0, up=(0, 1, 0), band=None, least=4):
        """Smooth round limb: rows (x, y, z, radius); both ends close in a point just past the last row. flat = height : width.
        band = function (share along it) -> colour or None."""
        if self.lod > lv:
            return
        path = smooth(rows, max(1, (steps, (steps + 1) // 2, 1)[self.lod]))
        n = (n, max(least, int(n * 0.6)), max(3, least - 1))[self.lod]
        pts = [Vector(p[:3]) for p in path]
        side = None
        rings = []
        for i, p in enumerate(path):
            t = (pts[min(len(pts) - 1, i + 1)] - pts[max(0, i - 1)]).normalized()
            side = t.cross(Vector(up)).normalized() if side is None else (side - t * side.dot(t)).normalized()
            top = side.cross(t)
            rings.append([pts[i] + side * (p[3] * math.cos(2 * math.pi * (k + 0.5) / n)) + top * (p[3] * flat * math.sin(2 * math.pi * (k + 0.5) / n)) for k in range(n)])
        a, b = (pts[0] - pts[1]).normalized(), (pts[-1] - pts[-2]).normalized()
        rings = [[pts[0] + a * path[0][3] * 0.6]] + rings + [[pts[-1] + b * path[-1][3] * 0.6]]
        last = len(rings) - 1
        self.loft(rings, (lambda i, k: band(i / last) or color) if band else color)

    def blade(self, rows, color, back=None, edge=None, thick=0.014, cup=0.0, nu=6, nv=8, lv=2, mirror=1, spine=None):
        """Grown blade: lens section, sharp rims. rows (point, half width, normal), smooth in between; width 0 = tip. cup > 0 bends
        the rims along the normal. edge = colour of the outermost strip, spine = colour of the two strips in the middle."""
        lod = self.lod
        if lod > lv:
            return
        s = mirror
        flat = [(p[0] * s, p[1], p[2], w, q[0] * s, q[1], q[2]) for p, w, q in rows]
        spans = len(flat) - 1
        path = smooth(flat, max(1, int(round(nv * (1, 0.55, 0.30)[lod] / spans))))
        nu = max(2, int(round(nu * (1, 0.6, 0.34)[lod] / 2)) * 2)
        us = [-1 + 2 * i / nu for i in range(nu + 1)]
        if edge and lod < 2 and nu >= 4:
            us[1], us[-2] = -0.82, 0.82
        widest = max(r[3] for r in path)
        front, rear = [], []
        for i, r in enumerate(path):
            c, w = Vector(r[:3]), max(0.0, r[3])
            t = (Vector(path[min(len(path) - 1, i + 1)][:3]) - Vector(path[max(0, i - 1)][:3])).normalized()
            across = t.cross(Vector(r[4:7])).normalized()
            q = across.cross(t).normalized()
            h = thick / 2 * min(1.0, 1.7 * w / widest)
            for u in us:
                p = c + across * (u * w) + q * (cup * w * u * u)
                d = q * (h * math.sqrt(max(0.0, 1 - u * u)))
                front.append(tuple(p + d))
                rear.append(tuple(p - d))
        m, o = len(us), len(front)
        faces, colors = [], []
        for j in range(len(path) - 1):
            for i in range(m - 1):
                rim = edge and lod < 2 and i in (0, m - 2)
                mid = spine and lod == 0 and i in (m // 2 - 1, m // 2)
                q = (j * m + i, j * m + i + 1, (j + 1) * m + i + 1, (j + 1) * m + i)
                faces += [q, tuple(o + k for k in reversed(q))]
                colors += [edge if rim else spine if mid else color, back or color]
        for j in (0, len(path) - 1):
            for i in range(m - 1):
                faces.append((j * m + i, j * m + i + 1, o + j * m + i + 1, o + j * m + i))
                colors.append(back or color)
        add_faces(self.p, front + rear, faces, colors)

    def polar(self, centre, axis, points, z0, z1, color, face=None):
        """Flat plate in the plane across `axis`: outline points (x, y) in the frame of the axis, from height z0 to z1."""
        m = axis_frame(centre, axis) if not isinstance(centre, Matrix) else centre
        self.loft([[m @ Vector((x, y, h)) for x, y in points] for h in (z0, z1)], color, color, face or color)
