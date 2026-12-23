"""Shapes and small units of g04_depot and g06_puffer (on top of gebaeude_kit, which stays untouched).

Form is the kit's pen with two other habits: a shape without an explicit level is a close-up detail (level 0 only), and it has
no chamfer unless it asks for one. Every shape it adds is ONE closed body: frames with their hole, bands round a building, steel
sections, shells of revolution. Rule for every contact: sink by at least 4 mm or stand clear by at least 10 mm, and never end two
shapes in the same plane.
"""
import math
import random

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import K, PLAN, X, Y, Z, Pen, axis_frame, bone_frame, cut_rect, hexc, trs  # noqa: F401

if "fill" not in G.SIGNALS:
    G.SIGNALS = G.SIGNALS + ("fill",)              # BuildingRig.Signal.Fill (0..1)

K.PALETTE.update({
    "steel_light": (hexc("#DADCDD"), K.METAL),
    "steel_mid": (hexc("#B4B7BA"), K.METAL),
    "steel_deep": (hexc("#777C82"), K.METAL),
    "ore_earth": (hexc("#7A5A44"), K.PAINTED),
    "ore_sand": (hexc("#C99A62"), K.PAINTED),
    "ore_rust": (hexc("#A85B34"), K.PAINTED),
    "ore_stone": (hexc("#8F7F88"), K.PAINTED),
    "ore_dark": (hexc("#54464C"), K.PAINTED),
    "ore_copper": (hexc("#33BFC4"), K.CRYSTAL),
    "ore_quartz": (hexc("#D86BC0"), K.CRYSTAL),
    "teal": (hexc("#2AA7A4"), K.PAINTED),
    "glow_mint": (hexc("#7DFFD0"), K.CRYSTAL),
    "glow_green": (hexc("#8CF55A"), K.CRYSTAL),
})


class Form(Pen):
    def sub(self, m):
        return Form(self.p, self.m @ m, self.inside)

    def shift(self, x=0.0, y=0.0, z=0.0):
        return self.sub(Matrix.Translation((x, y, z)))

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        super().put(geo, m, color, bevel, angle, seg, 0 if lv is None else lv)

    def box(self, pos, size, color, rot=(0, 0, 0), bevel=0.0, seg=1, lv=None):
        super().box(pos, size, color, rot, bevel, seg, lv)

    def span(self, u, v, w, color, bevel=0.0, seg=1, lv=None):
        super().span(u, v, w, color, bevel, seg, lv)

    def plate(self, poly, w0, w1, color, bevel=0.0, seg=1, lv=None):
        super().plate(poly, w0, w1, color, bevel, seg, lv)

    def loft(self, sections, color, bevel=0.0, seg=1, angle=20.0, lv=None):
        super().loft(sections, color, bevel, seg, angle, lv)

    # ---- closed bodies of revolution
    def solid(self, c, axis, profile, color, n=20, lv=None):
        """(radius, distance) rows; open ends are closed with a lid."""
        prof = list(profile)
        if prof[0][0] > 1e-6:
            prof.insert(0, (0, prof[0][1]))
        if prof[-1][0] > 1e-6:
            prof.append((0, prof[-1][1]))
        self.lathe(c, axis, prof, color, n, lv)

    def shell(self, c, axis, loop, color, n=24, lv=None):
        """Closed ring body from a loop of (radius, distance): tubes with a wall, cups, housings."""
        n = self.p._n(G.segments(n, max(q[0] for q in loop)))
        self.put(K.geo_lathe_z(loop, n, closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def torus(self, c, axis, R, r, color, n=32, m=6, lv=None):
        self.shell(c, axis, [(R + r * math.cos(2 * math.pi * i / m), r * math.sin(2 * math.pi * i / m)) for i in range(m)], color, n, lv)

    # ---- frames and bands
    def band(self, outer, inner, w0, w1, color, bevel=0.0, lv=None):
        """Flat ring body between two outlines with the same number of points, from w0 to w1."""
        n = len(outer)
        verts = [(u, v, w) for w in (w0, w1) for poly in (outer, inner) for u, v in poly]
        faces = []
        for i in range(n):
            j = (i + 1) % n
            faces += [(i, j, 2 * n + j, 2 * n + i), (n + i, 3 * n + i, 3 * n + j, n + j),
                      (2 * n + i, 2 * n + j, 3 * n + j, 3 * n + i), (i, n + i, n + j, j)]
        self.put((verts, faces), self.m, color, bevel, 33.0, 1, lv)

    def frame(self, u, v, w, bar, color, cut=0.0, bevel=0.0, lv=None):
        """Rectangular frame (one body), corners cut by `cut`."""
        c = cut if cut else 0.0
        a = cut_rect(u[0], u[1], v[0], v[1], c)
        k = max(0.0, c - bar * 0.5858) if c else 0.0
        b = cut_rect(u[0] + bar, u[1] - bar, v[0] + bar, v[1] - bar, max(k, 0.004) if c else 0.0)
        self.band(a, b, w[0], w[1], color, bevel, lv)

    def vent(self, u, v, w, count, color="graphite", frame="steel_deep", back="graphite_dark", bar=0.045, lv=0):
        """Louvre: frame, dark back, slanted blades let into the frame."""
        self.frame(u, v, w, bar, frame, lv=lv)
        self.span((u[0] + bar * 0.5, u[1] - bar * 0.5), (v[0] + bar * 0.5, v[1] - bar * 0.5), (w[0] - 0.004, w[0] + 0.012), back, lv=lv)
        step = (v[1] - v[0] - 2 * bar) / count
        depth = w[1] - w[0]
        for i in range(count):
            y = v[0] + bar + step * (i + 0.5)
            self.box(((u[0] + u[1]) / 2, y, w[0] + depth * 0.56), (u[1] - u[0] - bar, 0.012, depth * 0.8), color, (35, 0, 0), lv=lv)

    def light(self, u, v, w, color="glow_cyan", holder="graphite_dark", rim=0.02, lv=0, glow_lv=None):
        """Light strip in a dark holder; w = surface it sits on."""
        self.span((u[0] - rim, u[1] + rim), (v[0] - rim, v[1] + rim), (w - 0.006, w + 0.016), holder, lv=lv)
        self.span(u, v, (w + 0.004, w + 0.026), color, lv=lv if glow_lv is None else glow_lv)

    def warn(self, u, v, w, count, base="graphite_dark", color="hazard", lv=0, lift=0.007):
        """Warning stripes on a dark plate that lies on the surface w."""
        self.span(u, v, (w - 0.006, w + 0.012), base, lv=lv)
        width, h = u[1] - u[0], v[1] - v[0]
        step = (width - h * 0.5 - 0.012) / count
        for i in range(count):
            x = u[0] + 0.006 + step * (i + 0.2)
            self.plate([(x, v[0] + 0.006), (x + step * 0.52, v[0] + 0.006), (x + step * 0.52 + h * 0.5, v[1] - 0.006), (x + h * 0.5, v[1] - 0.006)],
                       w + 0.002, w + 0.012 + lift, color, lv=lv)

    def chevron(self, c, size, w, color, down=False, lv=0):
        """Arrow mark (one body) of half width `size`."""
        s = -1 if down else 1
        u, v = c
        p = [(-size, -0.45), (0, 0.45), (size, -0.45), (size * 0.55, -0.45), (0, 0.04), (-size * 0.55, -0.45)]
        self.plate([(u + a, v + s * b * size * 1.1) for a, b in p], w[0], w[1], color, lv=lv)

    # ---- steel sections between two points (local coordinates)
    def girder(self, a, b, h, width, color, web=0.3, flange=0.18, up=None, lv=1):
        """I section; h along `up` (default: as close to local up as possible)."""
        a, b = self.at(a), self.at(b)
        m = axis_frame(a, b - a)
        if up is not None:
            z = (b - a).normalized()
            y = self.turn @ Vector(up)
            y = (y - z * y.dot(z)).normalized()
            m = bone_frame(a, y.cross(z), y, z)
        t, s, q, k = h * flange, width * web / 2, width / 2, h / 2
        poly = [(-q, -k), (q, -k), (q, -k + t), (s, -k + t), (s, k - t), (q, k - t), (q, k), (-q, k), (-q, k - t), (-s, k - t), (-s, -k + t), (-q, -k + t)]
        self.put(K.geo_prism(poly, 0.0, (b - a).length), m, color, lv=lv)

    def strut(self, a, b, w, h, color, up=None, lv=1):
        """Rectangular bar from a to b."""
        a, b = self.at(a), self.at(b)
        m = axis_frame(a, b - a)
        if up is not None:
            z = (b - a).normalized()
            y = self.turn @ Vector(up)
            y = (y - z * y.dot(z)).normalized()
            m = bone_frame(a, y.cross(z), y, z)
        self.put(K.geo_prism([(-w / 2, -h / 2), (w / 2, -h / 2), (w / 2, h / 2), (-w / 2, h / 2)], 0.0, (b - a).length), m, color, lv=lv)

    # ---- material
    def rock(self, c, r, color, seed, lv=0):
        """Rough lump: r = (ru, rv, rw) half axes; 20 triangles, 8 on level 1."""
        rnd = random.Random(seed)
        if self.lod == 0:
            t = (1 + 5 ** 0.5) / 2
            q = 1 / math.hypot(1, t)
            v = [(-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1)]
            v = [tuple(k * q for k in p) for p in v]
            f = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
                 (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
        else:
            v = [(1, 0, 0), (0, 1, 0), (-1, 0, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)]
            f = [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (1, 0, 5), (2, 1, 5), (3, 2, 5), (0, 3, 5)]
        turn = Matrix.Rotation(rnd.uniform(0, 2 * math.pi), 4, 'Z') @ Matrix.Rotation(rnd.uniform(-0.5, 0.5), 4, 'X')
        pts = []
        for p in v:
            k = rnd.uniform(0.8, 1.0)
            q = turn @ Vector(p)
            pts.append((c[0] + q.x * r[0] * k, c[1] + q.y * r[1] * k, c[2] + q.z * r[2] * k))
        self.put((pts, f), self.m, color, lv=lv)

    def lump(self, c, r, h, color, seed, lv=0, foot=0.02):
        """Boulder that sits in a surface (local u-v plane at c, w = outwards): steep flanks, broken top; its open foot is sunk."""
        rnd = random.Random(seed)
        n = 6 if self.lod == 0 else 4
        a0 = rnd.uniform(0, 1.0)
        rows = []
        for w, k in ((-foot, 1.0), (h * 0.32, 0.97), (h, 0.56)) if self.lod == 0 else ((-foot, 1.0), (h * 0.9, 0.68)):
            tip = 0.12 * h * (w == h)
            rows.append([(c[0] + r[0] * k * q * math.cos(a), c[1] + r[1] * k * q * math.sin(a), c[2] + w + rnd.uniform(-tip, 0))
                         for q, a in ((rnd.uniform(0.86, 1.0), a0 + 2 * math.pi * (i + rnd.uniform(-0.15, 0.15)) / n) for i in range(n))])
        verts = [p for row in rows for p in row]
        faces = [(j * n + i, j * n + (i + 1) % n, (j + 1) * n + (i + 1) % n, (j + 1) * n + i) for j in range(len(rows) - 1) for i in range(n)]
        top = (len(rows) - 1) * n
        verts.append((c[0], c[1], c[2] + h * (1.02 if self.lod == 0 else 0.95)))
        faces += [(top + i, top + (i + 1) % n, len(verts) - 1) for i in range(n)]
        self.put((verts, faces), self.m, color, lv=lv)


# ------------------------------------------------------------------ frames
def pen(part, inside=False):
    return Form(part, None, inside)


def plan(part, y=0.0):
    """u = x, v = z, w = height above y."""
    return Form(part, Matrix.Translation((0, y, 0)) @ PLAN)


def front(part, z=0.0):
    """u = x, v = y, w = z - plane."""
    return Form(part, bone_frame((0, 0, z), X, Y, Z))


def back(part, z=0.0):
    """u = -x, v = y, w = outward (-z)."""
    return Form(part, bone_frame((0, 0, z), (-1, 0, 0), Y, (0, 0, -1)))


def side(part, x=0.0, s=1):
    """Looking at a wall with the normal s * x: u = z, v = y, w = outward."""
    return Form(part, bone_frame((x, 0, 0), Z, Y, (s, 0, 0)))


def move(r, name, pivot, parent, kind, axis, amount, signal, hint, ease=None, bright=False, delay=None):
    """r.moving with the response of the row (MoveSpec.Ease) noted in the manifest."""
    axis = tuple(round(c, 4) for c in axis)
    p = r.moving(name, tuple(pivot), parent, kind, axis, amount, signal, hint, bright)
    if r.lod == 0:
        if ease is not None:
            r.motion[name]["ease"] = ease
        if delay is not None:
            r.motion[name]["delay"] = delay
    return p


# ------------------------------------------------------------------ units
def cage_arches(b, foot, r, h, wire):
    """Guard of a lamp: two arches at right angles, one passing over the other."""
    x, y, z = foot
    for k in range(2):
        a = math.radians(45 + 90 * k)
        c, s, top = math.cos(a) * r, math.sin(a) * r, h + k * wire * 2.6
        b.hose([(x - c, y, z - s), (x - c, y + top, z - s), (x + c, y + top, z + s), (x + c, y, z + s)], wire, "graphite", r * 0.75, 5, lv=0)


def lamp(r, body, pos, r0=0.13, cage=True):
    """Statuslampe (white, tinted by the game) on a collar of `body`; the collar's foot is at pos.y - 0.27."""
    x, y, z = pos
    b = pen(body)
    b.solid((x, y - 0.27, z), Y, [(0.09, 0), (r0 + 0.05, 0.03), (r0 + 0.05, 0.1), (r0 + 0.02, 0.13)], "graphite", 16, lv=2)
    b.shell((x, y - 0.27, z), Y, [(r0 + 0.03, 0.05), (r0 + 0.065, 0.05), (r0 + 0.065, 0.085), (r0 + 0.03, 0.085)], "safety", 16, lv=0)
    if cage:
        cage_arches(b, (x, y - 0.16, z), r0 + 0.035, 0.375, 0.01)
    p = r.part("Statuslampe", pivot=pos, parent=body)
    pen(p).solid((x, y - 0.155, z), Y, [(r0, 0), (r0 + 0.012, 0.07), (r0 + 0.012, 0.2), (r0 - 0.03, 0.29), (0.04, 0.33)], "lamp", 16, lv=2)
    return p


def beacon(r, body, name, foot, signal="working", speed=220):
    """Warning beacon: foot and cage on `body`, the glowing reflector `name` turns about y."""
    x, y, z = foot
    b = pen(body)
    b.solid((x, y - 0.008, z), Y, [(0.12, 0), (0.12, 0.04), (0.085, 0.07), (0.085, 0.1)], "graphite", 12, lv=1)
    b.screws((x, y + 0.032, z), Y, 0.103, 4, 0.011, phase=0.5)
    cage_arches(b, (x, y + 0.02, z), 0.1, 0.27, 0.008)
    p = move(r, name, (x, y + 0.1, z), body, "Spin", Y, speed, signal, "beacon reflector turns while the building works", 2)
    q = pen(p)
    q.solid((x, y + 0.075, z), Y, [(0.03, 0), (0.03, 0.03), (0.062, 0.04), (0.062, 0.17), (0.035, 0.2)], "glow_amber", 12, lv=1)
    arc = [(0.078 * math.cos(math.radians(a)), 0.078 * math.sin(math.radians(a))) for a in (-65, -33, 0, 33, 65)]
    arc += [(0.05 * math.cos(math.radians(a)), 0.05 * math.sin(math.radians(a))) for a in (65, 0, -65)]
    Form(p, Matrix.Translation((x, y + 0.13, z)) @ PLAN).plate(arc, 0.0, 0.1, "chrome", lv=0)
    return p


def fan(r, body, name, foot, radius, height, blades, speed, signal="power", hint="roof fan", lv=1):
    """Upright fan housing on a deck: cup, guard rings and the rotor `name`."""
    x, y, z = foot
    b = pen(body)
    R = radius
    b.shell((x, y - 0.012, z), Y, [(R + 0.02, 0), (R + 0.1, 0), (R + 0.1, height * 0.55), (R + 0.055, height), (R + 0.02, height)], "steel_mid", 24, lv=2)
    b.solid((x, y - 0.012, z), Y, [(R + 0.035, 0.004), (R + 0.035, 0.03)], "graphite_dark", 20, lv=2)
    b.shell((x, y - 0.012, z), Y, [(R + 0.045, height * 0.86), (R + 0.112, height * 0.62), (R + 0.112, height * 0.74), (R + 0.062, height * 1.03), (R + 0.045, height * 1.03)],
            "safety", 24, lv=1)
    top = y - 0.012 + height * 0.93
    for k in range(3):
        a = 60 * k + 15
        b.box((x, top + (k - 1) * 0.005, z), (2 * R + 0.07, 0.014, 0.02 + 0.004 * k), "graphite", rot=(0, a, 0))
    b.shell((x, top, z), Y, [(R * 0.52, -0.019), (R * 0.52 + 0.018, -0.019), (R * 0.52 + 0.018, 0.019), (R * 0.52, 0.019)], "graphite", 16)
    b.tube((x, y + 0.012, z), (x, y + height * 0.36, z), R * 0.13, "graphite", 8, lv=0)
    p = move(r, name, (x, y + height * 0.48, z), body, "Spin", Y, speed, signal, hint, 1)
    q = pen(p)
    h = height * 0.2
    q.solid((x, y + height * 0.42, z), Y, [(R * 0.2, 0), (R * 0.2, h * 0.7), (R * 0.1, h)], "safety", 10, lv=lv)
    for k in range(blades):
        f = q.sub(Matrix.Translation((x, y + height * 0.48, z)) @ Matrix.Rotation(2 * math.pi * k / blades, 4, 'Y'))
        secs = []
        for rr, half, t in ((R * 0.16, R * 0.12, 40), (R * 0.95, R * 0.2, 22)):
            t = math.radians(t)
            du, dw = math.cos(t) * half, math.sin(t) * half
            nu, nw = -math.sin(t) * 0.006, math.cos(t) * 0.006
            secs.append([(rr, dw - nw, -du - nu), (rr, -dw - nw, du - nu), (rr, -dw + nw, du + nu), (rr, dw + nw, -du + nu)])
        f.loft(secs, "steel_light", lv=lv)
    return p


def level_marks(r, body, pos, step, size, facing=None, depth=0.02):
    """Stufe1..3: orange plates with a chevron side by side in a dark frame facing +z; pos = middle mark, its back plane."""
    x, y, z = pos
    b = front(body, z)
    w, h = size
    half = step + w / 2 + 0.03
    b.span((x - half, x + half), (y - h / 2 - 0.03, y + h / 2 + 0.03), (-depth, 0.008), "graphite_dark", lv=1)
    b.frame((x - half - 0.012, x + half + 0.012), (y - h / 2 - 0.042, y + h / 2 + 0.042), (-depth + 0.006, 0.02), 0.022, "steel_mid")
    for i in range(3):
        px = x + (i - 1) * step
        p = r.part(f"Stufe{i + 1}", pivot=(px, y, z), parent=body)
        q = front(p, z)
        q.plate(cut_rect(px - w / 2, px + w / 2, y - h / 2, y + h / 2, 0.025), 0.002, 0.03, "safety", lv=1)
        for k in range(i + 1):
            q.chevron((px, y + (k - i / 2) * 0.036), 0.05, (0.022, 0.038), "hazard")
