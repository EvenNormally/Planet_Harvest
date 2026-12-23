"""Shapes and units shared by the four store buildings g16_silo, g17_grosslager, g18_frachtdock and g19_sammelstation (on top of
gebaeude_kit, which stays untouched). The pen `Form` and the small units lamp, beacon and fan are copies from g04_formen.py (that
file belongs to other buildings and is still changing).

Every shape is ONE closed body. Rule for every contact: sink by at least 4 mm or stand clear by at least 10 mm, never end two shapes in the
same plane, never let two round shapes of nearly the same radius cut each other.

What all four buildings share, so a player reads them alike:
  rollers()   fill gauge: a ladder of rollers, dark on one half and lit on the other. Signal fill with delay 1: one after the other rolls
              over and shows its lit side, so the row is a bar of light that grows with the content and is readable from 15 m;
  outlet()    beam outlet with a shutter (Auslassschieber<i>), a turning lens ring (Linse<i>) and 1..4 pips in the colour of the outlet;
  console()   operating desk with a cover that lifts for a player nearby (Pultklappe).

signals() of the kit poses a row "Name0..n" without its `delay`; here it is replaced (this process only) by the rule of Art/PartMotion.cs,
so review pictures and group checks show what the game shows.
"""
import math
import random
import re

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import K, PLAN, X, Y, Z, Pen, axis_frame, bone_frame, cut_rect, hexc, trs  # noqa: F401

if "fill" not in G.SIGNALS:
    G.SIGNALS = G.SIGNALS + ("fill",)              # BuildingRig.Fill (0..1)

K.PALETTE.update({
    "steel_light": (hexc("#A9ACAE"), K.METAL),
    "steel_mid": (hexc("#85898D"), K.METAL),
    "steel_deep": (hexc("#5D6167"), K.METAL),
    "ore_earth": (hexc("#7A5A44"), K.PAINTED),
    "ore_rust": (hexc("#A85B34"), K.PAINTED),
    "ore_stone": (hexc("#8F7F88"), K.PAINTED),
    "ore_dark": (hexc("#54464C"), K.PAINTED),
    "glow_green": (hexc("#8CF55A"), K.CRYSTAL),
    # outlets A..D in the colours of the game (BuildingModels.OutletColor)
    "glow_a": (hexc("#FA9929"), K.CRYSTAL),
    "glow_b": (hexc("#61D6AD"), K.CRYSTAL),
    "glow_c": (hexc("#8C9EFF"), K.CRYSTAL),
    "glow_d": (hexc("#FFD14D"), K.CRYSTAL),
})
OUTLET = ("glow_a", "glow_b", "glow_c", "glow_d")


def _signals(self, values, seconds=1.0):
    """Poses the model as Art/PartMotion.cs would, rows with their delay ({} = rest pose); Spin parts turn for `seconds`."""
    turn, shift, rows = {}, {}, {}
    for name in self.motion:
        m = re.match(r"^(.*?)(\d+)$", name)
        if m and self.motion[name].get("delay"):
            rows.setdefault(m.group(1), []).append(int(m.group(2)))
    for name, m in (self.motion.items() if values else ()):
        v = values.get(m["signal"], 1.0 if m["signal"] == "always" else 0.0)
        d = m.get("delay", 0.0)
        if d and m["move"] != "Spin":
            row, i = re.match(r"^(.*?)(\d+)$", name).groups()
            whole = 1 + d * (len(rows[row]) - 1)
            v = min(1.0, max(0.0, (v - d * int(i) / whole) * whole))
        if m["move"] == "Slide":
            shift[name] = tuple(c * m["amount"] * v for c in m["axis"])
        else:
            turn[name] = (tuple(m["axis"]), m["amount"] * v * (seconds if m["move"] == "Spin" else 1.0))
    self.pose(turn)
    self.slide(shift)


G.Building.signals = _signals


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



def level_marks(r, body, f, n, step=0.3, size=(0.22, 0.24), depth=0.03):
    """Stufe1..n: orange plates with one, two, three chevrons side by side in a dark frame; f = frame of the plate (u, v = middle, w = 0 the
    plane they stand on)."""
    w, h = size
    half = (n - 1) * step / 2 + w / 2 + 0.05
    f.plate(cut_rect(-half, half, -h / 2 - 0.05, h / 2 + 0.05, 0.05), -depth, 0.012, "graphite_dark", 0.005, lv=1)
    f.frame((-half - 0.014, half + 0.014), (-h / 2 - 0.064, h / 2 + 0.064), (-depth + 0.008, 0.026), 0.03, "steel_mid", 0.06)
    for i in range(n):
        u = ((n - 1) / 2 - i) * step                       # level 1 on the left of somebody who reads them
        p = f.p.tool.part(f"Stufe{i + 1}", pivot=tuple(f.at((u, 0, 0))), parent=body)
        q = Form(p, f.m)
        q.plate(cut_rect(u - w / 2, u + w / 2, -h / 2, h / 2, 0.035), 0.004, 0.035, "safety", 0.005, lv=1)
        for k in range(i + 1):
            q.chevron((u, (k - i / 2) * 0.062), 0.07, (0.028, 0.046), "hazard")


# ------------------------------------------------------------------ frames
def wall(part, n, d, along=0.0, y=0.0):
    """Upright plane with the outward normal n (x, z) at the distance d from the axis: u to the right as seen from outside is -u for the
    viewer's left ... u = Y x n, v = up, w = outwards; `along` shifts the origin along u."""
    n = Vector((n[0], 0, n[1])).normalized()
    t = Vector((0, 1, 0)).cross(n)
    return Form(part, bone_frame(tuple(n * d + t * along + Vector((0, y, 0))), t, Y, n))


def lying(f):
    """Frame inside f whose third axis is the u of f: for outlines in the (v, w) plane drawn out along u."""
    return f.sub(bone_frame((0, 0, 0), Y, Z, X))


# ------------------------------------------------------------------ foundation
def plinth(r, p, hx, hz, h, cut, lights=(1, 1, 1, 1), feet=True, tread=()):
    """Stepped foundation: dark foot, steel deck, a light line on every side (front, right, back, left), orange corner shoes. `tread` =
    (x0, x1, z0, z1) fields of tread plates on the deck."""
    q = plan(p)
    q.plate(cut_rect(-hx, hx, -hz, hz, cut), 0.0, h * 0.55, "graphite_dark", 0.025, lv=2)
    q.plate(cut_rect(-hx + 0.075, hx - 0.075, -hz + 0.075, hz - 0.075, cut - 0.03), h * 0.5, h, "steel_deep", 0.018, lv=2)
    v0, v1 = h * 0.2, h * 0.2 + 0.022
    for i, (n, d, half) in enumerate((((0, 1), hz, hx - cut), ((1, 0), hx, hz - cut), ((0, -1), hz, hx - cut), ((-1, 0), hx, hz - cut))):
        if lights[i]:
            f = wall(p, n, d)
            e = half - 0.12
            f.light((-e, e), (v0, v1), 0.0, lv=1, glow_lv=1)
    if feet:
        c = (hx - cut / 2, hz - cut / 2)
        for sx in (-1, 1):
            for sz in (-1, 1):
                n = Vector((sx, 0, sz)).normalized()
                t = Vector((0, 1, 0)).cross(n)
                f = Form(p, bone_frame((sx * c[0], 0, sz * c[1]), t, Y, n))
                e = cut * 0.707 - 0.05
                f.plate(cut_rect(-e, e, 0.012, h * 0.55 + 0.03, 0.03), -0.09, 0.035, "safety", 0.007, lv=1)
                for s in (-1, 1):
                    f.screw((s * (e - 0.06), h * 0.3, 0.035), Z, 0.018)
    b = plan(p, h)
    for x0, x1, z0, z1 in tread:
        b.plate(cut_rect(x0, x1, z0, z1, 0.05), -0.008, 0.012, "steel_mid", lv=1)
        nx, nz = max(1, int((x1 - x0) / 0.13)), max(1, int((z1 - z0) / 0.13))
        for i in range(nx):
            for k in range(nz):
                g = b.shift(x0 + (x1 - x0) * (i + 0.5) / nx, z0 + (z1 - z0) * (k + 0.5) / nz, 0).sub(
                    Matrix.Rotation(math.radians(45 if (i + k) % 2 else -45), 4, 'Z'))
                g.span((-0.042, 0.042), (-0.008, 0.008), (0.007, 0.019), "steel_light")


# ------------------------------------------------------------------ fill gauge
def rollers(r, body, f, name, first, count, v0, pitch, radius, half, u=0.0, w=0.0, glow="glow_cyan", signal="fill", delay=1.0, ease=3, axis=None):
    """Rollers name<first..> one above the other from v0 on; the axis of each lies along u at (v, w) of f. Dark half outside = empty.
    `axis`: one axis for a row that runs over several walls (180 degrees end alike about u and -u); only a row of equal rows stays one
    entry "Name*" in BuildingMotions, and only inside such an entry the delay counts."""
    ax = axis or tuple(f.turn @ Vector(X))
    for i in range(count):
        v = v0 + i * pitch
        p = move(r, f"{name}{first + i}", f.at((u, v, w)), body, "Turn", ax, 180, signal,
                 "gauge roller: turns its lit half outwards, one after the other from the bottom to the top (delay 1)", ease, bright=True, delay=delay)
        g = Form(p, f.m)
        n = (6, 4, 3)[r.lod]
        s = lying(g.shift(u, v, w))
        for color, a0, arc, e in (("graphite", -20, 220, 0.0015), (glow, 200, 140, -0.0015)):      # no light past the edge while dark
            s.plate([(radius * math.cos(math.radians(a0 + arc * k / n)), e + radius * math.sin(math.radians(a0 + arc * k / n))) for k in range(n + 1)],
                    -half, half, color, lv=2)
        for e in (-1, 1):                                  # rims, they carry the axle
            s.solid((0, 0, e * (half - 0.012)), (0, 0, e), [(radius * 1.12, 0), (radius * 1.12, 0.02), (radius * 0.3, 0.024)], "steel_mid", 10)
        s.plate([(-radius * 0.2, radius * 0.93), (radius * 0.2, radius * 0.93), (radius * 0.2, radius + 0.008), (-radius * 0.2, radius + 0.008)],
                -half * 0.7, half * 0.7, "steel_deep")


def dial(r, p, f, y=0.0, R=0.235, name="Zeiger", signal="fill", hint="dial needle: from empty over the top to full"):
    """Round gauge in the plane of f (middle at v = y): empty = left as seen by the player, over the top to full = right."""
    f.solid((0, y, -0.01), Z, [(R + 0.05, 0), (R + 0.05, 0.055), (R + 0.02, 0.055), (R + 0.02, 0.072)], "graphite", 24, lv=1)
    f.shell((0, y, 0), Z, [(R - 0.018, 0.05), (R + 0.012, 0.05), (R + 0.012, 0.1), (R - 0.004, 0.112), (R - 0.018, 0.1)], "safety", 24, lv=1)
    f.solid((0, y, 0.043), Z, [(R - 0.003, 0), (R - 0.003, 0.033)], "hull", 24, lv=1)
    k = R / 0.235
    for i in range(9):
        g = f.sub(Matrix.Translation((0, y, 0)) @ Matrix.Rotation(math.radians(-30 + 30 * i), 4, 'Z'))
        g.span(((0.155 if i % 2 else 0.14) * k, 0.198 * k), (-0.006, 0.006) if i % 2 else (-0.009, 0.009), (0.066, 0.079), "graphite_dark" if i < 7 else "red")
    f.screws((0, y, 0.045), Z, R + 0.034, 6, 0.009)
    z = move(r, name, f.at((0, y, 0.09)), p, "Turn", f.turn @ Vector(Z), 240, signal, hint, 3)
    g = Form(z, f.m).sub(Matrix.Translation((0, y, 0.09)) @ Matrix.Rotation(math.radians(-30), 4, 'Z'))
    g.plate([(-0.05 * k, -0.013), (0.0, -0.016), (0.18 * k, -0.004), (0.18 * k, 0.004), (0.0, 0.016), (-0.05 * k, 0.013)], -0.005, 0.008, "safety", lv=1)
    g.solid((0, 0, -0.012), Z, [(0.028, 0), (0.028, 0.026), (0.018, 0.034)], "graphite_dark", 10, lv=1)
    return z


# ------------------------------------------------------------------ beam outlet
def outlet(r, body, i, o, n, port, foot, name=None, port_out=0.76, shutter="working"):
    """Beam outlet i (0..3 = A..D) that stands on the deck `foot`: o = (x, z) of its back plane, n = outward normal (x, z). 0.44 m deep, 0.78 m
    wide, 1.88 m high, lens at y 1.0; the port point lies `port_out` in front of the back plane."""
    nn = Vector((n[0], 0, n[1])).normalized()
    t = Vector((0, 1, 0)).cross(nn)
    f = Form(body, bone_frame((o[0], 0, o[1]), t, Y, nn))
    glow = OUTLET[i]
    f.plate(cut_rect(-0.335, 0.335, foot - 0.01, 1.84, 0.1, "cd"), -0.06, 0.24, "steel_mid", 0.014, lv=2)
    f.plate(cut_rect(-0.39, 0.39, foot - 0.008, foot + 0.075, 0.03, "cd"), -0.03, 0.43, "graphite", 0.008, lv=1)
    for s in (-1, 1):
        f.span(sorted((s * 0.262, s * 0.345)), (foot + 0.06, 1.835), (0.2, 0.398), "graphite", 0.008, lv=1)
        f.span(sorted((s * 0.232, s * 0.285)), (0.62, 1.36), (0.366, 0.386), "steel_light")
        f.span(sorted((s * 0.325, s * 0.352)), (0.62, 1.5), (0.05, 0.1), "graphite_dark", lv=0)
        f.span(sorted((s * 0.34, s * 0.362)), (0.65, 1.47), (0.063, 0.087), glow, lv=1)
        for v in (0.56, 0.98, 1.44):
            f.screw((s * 0.312, v, 0.398), Z, 0.014)
    f.span((-0.29, 0.29), (1.345, 1.83), (0.372, 0.412), "steel_light", 0.006, lv=1)
    f.plate(cut_rect(-0.38, 0.38, 1.815, 1.875, 0.02, "cd"), 0.17, 0.435, "safety", 0.008, lv=1)
    f.warn((-0.22, 0.22), (foot + 0.13, foot + 0.2), 0.24, 4)
    f.vent((-0.2, 0.2), (foot + 0.24, 0.7), (0.232, 0.268), 3)
    # sign: one to four pips on a dark field
    f.plate(cut_rect(-0.24, 0.24, 1.5, 1.72, 0.05), 0.404, 0.424, "graphite_dark", lv=1)
    for k in range(i + 1):
        f.solid(((k - i / 2) * 0.115, 1.61, 0.412), Z, [(0.044, 0), (0.044, 0.018), (0.03, 0.028)], glow, 10, lv=1)
    # lens in its collar
    f.shell((0, 1.0, 0.23), Z, [(0.2, 0), (0.25, 0), (0.25, 0.045), (0.232, 0.062), (0.2, 0.062)], "steel_light", 24, lv=1)
    f.solid((0, 1.0, 0.23), Z, [(0.1, 0), (0.1, 0.03), (0.05, 0.05)], glow, 14, lv=1)
    f.screws((0, 1.0, 0.2905), Z, 0.217, 8, 0.009)
    name = name or f"Linse{i}"
    lens = move(r, name, f.at((0, 1.0, 0.27)), body, "Spin", nn, 140, "working", f"lens ring of outlet {'ABCD'[i]} turns while material leaves", 1)
    g = Form(lens, f.m)
    g.shell((0, 1.0, 0.27), Z, [(0.135, -0.018), (0.188, -0.018), (0.188, 0.018), (0.135, 0.018)], "graphite", 20, lv=1)
    for k in range(3):
        h = g.sub(Matrix.Translation((0, 1.0, 0)) @ Matrix.Rotation(math.radians(120 * k + 30), 4, 'Z'))
        h.plate([(0.108, -0.022), (0.15, -0.042), (0.172, -0.042), (0.172, 0.042), (0.15, 0.042), (0.108, 0.022)], 0.262, 0.299, "safety")
        h.solid((0.146, 0, 0.292), Z, [(0.014, 0), (0.014, 0.013)], glow, 8)
    gate = move(r, f"Auslassschieber{i}", f.at((0, 0.74, 0.33)), body, "Slide", Y, 0.53, shutter, f"shutter of outlet {'ABCD'[i]}: down = closed, slides up behind the sign", 3)
    g = Form(gate, f.m)
    g.span((-0.248, 0.248), (0.74, 1.27), (0.314, 0.336), "steel_light", lv=1)
    g.warn((-0.21, 0.21), (0.775, 0.865), 0.336, 4, lift=0.004)
    for v in (0.98, 1.1):
        g.span((-0.21, 0.21), (v - 0.012, v + 0.012), (0.328, 0.35), "steel_deep")
    g.span((-0.06, 0.06), (1.19, 1.225), (0.328, 0.354), "safety")
    r.anchor(port, tuple(f.at((0, 1.0, port_out))), body)
    return f


# ------------------------------------------------------------------ console
def console(r, body, x, z, floor, anchor, width=0.8):
    """Operating desk that faces +z (z = its front edge) with the cover Pultklappe; anchor = where the player's console point lies."""
    p = r.part("Pult", parent=body)
    f = Form(p, bone_frame((x, 0, z - 1.80), Z, Y, X))             # u = z, v = y, w = x; drawn for a front edge at 1.80
    z0, z1, y0, y1 = 1.46, 1.80, 1.10, 1.30
    hw = width / 2
    f.plate([(z0, floor - 0.01), (1.73, floor - 0.01), (1.73, 0.42), (1.70, 0.48), (1.70, 0.98), (z1 - 0.012, 1.055), (z1 - 0.012, y0), (z0, y1)],
            -hw + 0.045, hw - 0.045, "steel_mid", 0.012, lv=2)
    for s in (-1, 1):
        f.plate([(z0 - 0.02, floor - 0.006), (1.75, floor - 0.006), (1.75, 0.43), (1.72, 0.49), (1.72, 0.96), (z1 + 0.02, 1.045), (z1 + 0.02, y0 + 0.02), (z0 - 0.02, y1 + 0.045)],
                *sorted((s * (hw - 0.06), s * hw)), "graphite", 0.01, lv=2)
        f.plate([(1.52, 0.48), (1.66, 0.48), (1.66, 0.92), (1.52, 1.08)], *sorted((s * (hw - 0.01), s * (hw + 0.012))), "steel_light")
        f.span((1.55, 1.63), (0.56, 0.585), sorted((s * (hw + 0.004), s * (hw + 0.022))), "glow_cyan")
        f.plate([(z0 - 0.035, y1 - 0.04), (z0 + 0.02, y1 - 0.04), (z0 + 0.012, y1 + 0.102), (z0 - 0.027, y1 + 0.102)], *sorted((s * (hw - 0.04), s * (hw - 0.018))), "steel_deep", lv=1)
    g = front(p, z - 0.10).shift(x)
    g.vent((-hw + 0.14, hw - 0.14), (0.54, 0.72), (-0.008, 0.03), 4)
    g.span((-hw + 0.09, hw - 0.09), (0.8, 0.94), (-0.006, 0.014), "graphite_dark", lv=0)
    for k in range(5):
        g.span((-0.22 + k * 0.09, -0.16 + k * 0.09), (0.845, 0.895), (0.008, 0.024), "glow_cyan" if k != 3 else "glow_amber")
    h = front(p, z - 0.07).shift(x)
    h.warn((-hw + 0.1, hw - 0.1), (floor + 0.04, floor + 0.11), 0.0, 6)
    # desk
    up = Vector((0, y1 - y0, z0 - z1 + 0.012)).normalized()
    n = Vector(X).cross(up)
    n = n if n.y > 0 else -n
    mid = Vector((x, (y0 + y1) / 2, z - 1.80 + (z0 + z1 - 0.012) / 2))
    d = Form(p, bone_frame(mid, X, up, n))
    e = hw - 0.07
    d.span((-e, e), (-0.165, 0.165), (-0.01, 0.01), "graphite_dark", lv=1)
    d.span((-0.06, e - 0.025), (-0.14, 0.14), (0.004, 0.018), "screen")
    for k in range(5):
        d.span((e - 0.065 - k * 0.055, e - 0.03 - k * 0.055), (-0.115, -0.115 + (0.09, 0.15, 0.2, 0.12, 0.22)[k]), (0.012, 0.024), "glow_amber" if k == 3 else "glow_cyan")
    for i in range(2):
        for j in range(3):
            d.span((-0.13 - i * 0.08, -0.075 - i * 0.08), (0.07 - j * 0.085, 0.125 - j * 0.085), (0.004, 0.026), ("steel_light", "safety", "steel_light", "graphite", "red", "steel_light")[i * 3 + j])
    d.solid((-e + 0.055, 0.06, 0.004), Z, [(0.035, 0), (0.035, 0.018), (0.024, 0.03)], "safety", 10)
    # cover
    hinge = Vector((x, y1 + 0.075, z - 1.80 + z0 - 0.01))
    c = move(r, "Pultklappe", hinge, p, "Turn", X, -98, "door", "cover of the console swings up for a player nearby and shows the read-out", 4)
    e = Form(c, bone_frame(hinge, X, -up, n))                      # v = down the desk
    k0 = hw + 0.01
    e.plate(cut_rect(-k0, k0, -0.01, 0.39, 0.05, "cd"), -0.012, 0.012, "steel_light", 0.005, lv=2)
    e.span((-hw + 0.1, hw - 0.1), (0.06, 0.32), (-0.022, -0.006), "screen")
    for k in range(4):
        e.span((-hw + 0.15, hw - 0.15 - k * 0.09), (0.1 + k * 0.052, 0.122 + k * 0.052), (-0.03, -0.016), ("glow_cyan", "glow_amber", "glow_cyan", "glow_green")[k])
    e.tube((-hw + 0.01, 0, 0), (hw - 0.01, 0, 0), 0.018, "chrome", 8)
    e.warn((-hw + 0.07, hw - 0.07), (0.28, 0.35), 0.012, 7)
    r.anchor("Bedienpult", anchor, p)
    return p


# ------------------------------------------------------------------ access
def ladder(f, y0, y1, w, stand, cage=None, over=None, color="safety", gap=0.0):
    """Ladder in front of the plane of f, its rails at the distance w; `stand` = heights of the stand-offs that end at depth `gap`; cage = heights
    (from, to) of the hoops; over = (height, w) list: the rails run on over these points at the top."""
    for s in (-1, 1):
        u = s * 0.21
        pts = [(u, y0 - 0.01, w), (u, y1, w)] + [(u, v, ww) for v, ww in (over or ())]
        f.hose(pts, 0.024, color, 0.13, 6, lv=1)
        for v in stand:
            f.strut((u, v, gap - 0.012), (u, v, w - 0.004), 0.03, 0.02, "graphite")
    k = 0
    while y0 + 0.3 + k * 0.3 < y1 - 0.1:
        f.tube((-0.21, y0 + 0.3 + k * 0.3, w), (0.21, y0 + 0.3 + k * 0.3, w), 0.015, "steel_light", 6)
        k += 1
    if cage:
        a, b = cage
        n = max(1, int(round((b - a) / 0.75)))
        for i in range(n + 1):
            v = a + (b - a) * i / n + 0.011
            pts = [(0.21, v, w)] + [(0.27 * math.cos(math.radians(q)), v, w + 0.03 + 0.24 * math.sin(math.radians(q))) for q in range(0, 181, 30)] + [(-0.21, v, w)]
            f.hose(pts, 0.012, "graphite", 0.05, 5)
        for q in (45, 90, 135):
            c, s = 0.268 * math.cos(math.radians(q)), w + 0.03 + 0.236 * math.sin(math.radians(q))
            f.tube((c, a - 0.03, s), (c, b + 0.05, s), 0.011, "graphite", 5)


def railing(p, pts, y, height=0.9, color="safety", post="graphite", step=1.1, knee=True, lv=1):
    """Hand rail along a polyline of (x, z) at deck height y."""
    b = pen(p)
    for (x0, z0), (x1, z1) in zip(pts, pts[1:]):
        length = math.hypot(x1 - x0, z1 - z0)
        n = max(1, int(round(length / step)))
        for k in range(n + (1 if (x1, z1) == pts[-1] else 0)):
            x, z = x0 + (x1 - x0) * k / n, z0 + (z1 - z0) * k / n
            b.tube((x, y - 0.012, z), (x, y + height, z), 0.018, post, 6, lv=lv)
    b.hose([(x, y + height, z) for x, z in pts], 0.022, color, 0.07, 6, lv=lv)
    if knee:
        b.hose([(x, y + height * 0.5, z) for x, z in pts], 0.013, post, 0.07, 5)


def pipe(f, pts, r, color, clamps=(), bend=0.14, n=8, lv=0, clamp="graphite"):
    """Pipe or cable with clamps: (point index is not needed) clamps = (u, v, w of the plane it is held to) boxes."""
    f.hose(pts, r, color, bend, n, lv=lv)
    for u, v, w0, w1 in clamps:
        f.span((u - r - 0.02, u + r + 0.02), (v - 0.02, v + 0.02), (w0 - 0.006, w1), clamp)
