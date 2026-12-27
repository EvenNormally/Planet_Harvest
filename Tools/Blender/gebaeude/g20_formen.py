"""Shapes shared by the furniture g20..g27 (on top of gebaeude_kit and the pen of g16_formen, both stay untouched).

Furniture is looked at from half a metre away, so this pen keeps chamfers and round segments the building pen drops. Rules as for the
other kits: every shape is ONE closed body; sink by at least 4 mm or stand clear by at least 10 mm; never end two shapes in one plane.

Levels: a shape without `lv` is a close-up detail (level 0 only), lv=1 also stays on level 1, lv=2 always.

COLOURS   the game draws every model named Building_* with the worn metal finish: painted and metal classes go through its colour table
          (grey becomes steel, orange warning paint, mint the petrol role paint). What should stay cosy carries a class the table leaves
          alone: cloth = JOINT (dull, soft), wood = WOOD, foliage = LEAF, soil and paper = MATTE, enamel = CRYSTAL (glossy, not glowing).
"""
import math
import os
import random
import sys

from mathutils import Matrix, Vector

import g16_formen as F
import gebaeude_kit as G
from g16_formen import K, PLAN, X, Y, Z, axis_frame, bone_frame, cut_rect, hexc, trs  # noqa: F401
from r01_praezision import Pen as RobotPen

# The shade rule of the construction parts: a point that lies inside a neighbour would bake black and darken its whole face; it takes the
# light of the place where its edge comes out. k_kit names its own model files for the audit on import, here the g-files stay named.
sys.path.insert(0, os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "konstruktion")))
_named = (G.SRC.modules, G.SRC.helpers)
from k_kit import lift_buried  # noqa: E402
G.SRC.modules, G.SRC.helpers = _named

LEAF = 8                                    # Field Finish class of foliage (light shines through)

K.PALETTE.update({
    "frame": (hexc("#41464E"), K.PAINTED),              # dark steel of the construction parts k01..k10
    "mint": (hexc("#4FC9A0"), K.PAINTED),
    "mint_dark": (hexc("#2E8F73"), K.PAINTED),
    "cloth": (hexc("#57B79C"), K.JOINT),
    "cloth_deep": (hexc("#2F7F70"), K.JOINT),
    "cloth_orange": (hexc("#EB7A2C"), K.JOINT),
    "cloth_cream": (hexc("#EADFC6"), K.JOINT),
    "cloth_dark": (hexc("#33383F"), K.JOINT),
    "wood_light": (hexc("#C68B52"), G.WOOD),
    "wood_dark": (hexc("#8F5D35"), G.WOOD),
    "bark": (hexc("#8A5F45"), G.WOOD),
    "bark_dark": (hexc("#6A4738"), G.WOOD),
    "soil": (hexc("#5B4132"), K.MATTE),
    "soil_light": (hexc("#7A5A43"), K.MATTE),
    "pebble": (hexc("#A79C8C"), K.MATTE),
    "paper": (hexc("#EBDDBA"), K.MATTE),
    "ink": (hexc("#2B7C86"), K.MATTE),
    "ink_red": (hexc("#D2542F"), K.MATTE),
    "enamel": (hexc("#F0E9DA"), K.CRYSTAL),
    "coffee": (hexc("#3A2318"), K.CRYSTAL),
    "glow_purple": (hexc("#8B55FF"), K.CRYSTAL),
    "green_deep": (hexc("#1F5A3C"), LEAF),
    "green_dark": (hexc("#2F7D3F"), LEAF),
    "green": (hexc("#4FA63A"), LEAF),
    "green_light": (hexc("#7DC445"), LEAF),
    "green_lime": (hexc("#B4DA3C"), LEAF),
})


def round_segments(n, r):
    return min(n, 8 if r < 0.02 else 10 if r < 0.05 else 14 if r < 0.12 else 20 if r < 0.25 else 28 if r < 0.5 else 48)


class Form(F.Form):
    """Pen of g16_formen without the size limits of buildings: only `lv` decides what a level shows."""

    def sub(self, m):
        return Form(self.p, self.m @ m, self.inside)

    def put(self, geo, m, color, bevel=0.0, angle=45.0, seg=1, lv=None):
        if self.lod <= (lv or 0):
            self.p.add(geo, m, color, 0.0 if self.lod else bevel, angle, seg, keep=True)

    def tube(self, a, b, r, color, n=14, r1=None, chamfer=0.004, open=0, lv=None):
        RobotPen.tube(self, a, b, r, color, round_segments(n, max(r, r1 or 0)), r1, chamfer if r >= 0.02 else 0.0, open, lv)

    def ring(self, c, axis, r_in, r_out, z0, z1, color, n=24, chamfer=0.003, lv=None):
        RobotPen.ring(self, c, axis, r_in, r_out, z0, z1, color, round_segments(n, r_out), chamfer if r_out >= 0.04 else 0.0, lv)

    def lathe(self, c, axis, profile, color, n=24, lv=None):
        RobotPen.lathe(self, c, axis, profile, color, round_segments(n, max(q[0] for q in profile)), lv)

    def shell(self, c, axis, loop, color, n=24, lv=None):
        n = self.p._n(round_segments(n, max(q[0] for q in loop)))
        self.put(K.geo_lathe_z(loop, n, closed=True), axis_frame(self.at(c), self.turn @ Vector(axis)), color, lv=lv)

    def rod(self, points, r, color, bend=0.05, n=8, lv=None, closed=False, steps=4):
        """Bent bar with closed ends (or a closed loop) through the points."""
        if self.lod > (lv or 0):
            return
        pts = [tuple(self.at(q)) for q in points]
        if bend and not closed:
            pts = K.rounded_path(pts, bend, steps if self.lod == 0 else 1)
        self.put(K.geo_sweep(pts, K.circle(r, n if self.lod == 0 else 4), closed=closed), None, color, lv=lv)

    def rivet(self, pos, axis, r=0.011, color="steel_light"):
        self.screw(pos, axis, r, color)

    # ---- upholstery
    def cushion(self, c, size, color, corner=0.07, crown=0.018, piping=None, sag=0.0, lv=2):
        """Stuffed cushion on the local u-v plane at c, w = up. size = (u, v, height at the middle). piping = colour of the welt."""
        su, sv, h = size
        rim = h - crown
        if self.lod == 2:
            self.box((c[0], c[1], c[2] + h / 2), (su, sv, h), color, lv=lv)
            return
        steps = 4 if self.lod == 0 else 1
        rows = [(0.020, 0.0), (0.003, rim * 0.24), (0.0, rim * 0.5), (0.004, rim * 0.78), (0.022, rim)] if self.lod == 0 else [(0.004, 0.0), (0.0, rim * 0.6), (0.02, rim)]
        loops = [[(u, v, w) for u, v in K.rounded_rect(su - 2 * d, sv - 2 * d, max(0.012, corner - d), steps)] for d, w in rows]
        for k, up in ((0.80, 0.55), (0.45, 0.92 - sag)) if self.lod == 0 else ((0.6, 0.8),):
            loops.append([(u * k, v * k, rim + crown * up) for u, v, _ in loops[len(rows) - 1]])
        n = len(loops[0])
        verts = [(c[0] + u, c[1] + v, c[2] + w) for loop in loops for u, v, w in loop] + [(c[0], c[1], c[2] + rim + crown * (1.0 - sag))]
        last = (len(loops) - 1) * n
        faces = [tuple(range(n))[::-1]] + [(a * n + i, a * n + (i + 1) % n, (a + 1) * n + (i + 1) % n, (a + 1) * n + i)
                                           for a in range(len(loops) - 1) for i in range(n)]
        faces += [(last + i, last + (i + 1) % n, len(verts) - 1) for i in range(n)]
        self.put((verts, faces), self.m, color, lv=lv)
        if piping:
            path = [(c[0] + u, c[1] + v, c[2] + rim * 0.94) for u, v in K.rounded_rect(su - 0.026, sv - 0.026, corner - 0.013, 3)]
            self.rod(path, 0.0085, piping, n=6, closed=True)

    def button(self, c, r=0.016, color="cloth_deep"):
        """Upholstery button on the local plane, w = up."""
        self.lathe(c, Z, [(0, -0.008), (r, -0.008), (r, 0.002), (r * 0.6, 0.007), (0, 0.009)], color, 8)

    # ---- planters
    def soil(self, c, outline, height, seed, count=9, color="soil"):
        """Earth in a planter: closed slab over `outline` (u, v) with a heaped middle, lumps and pebbles on it. w = up, c = middle."""
        n = len(outline)
        k, up = 0.55, height
        verts = [(c[0] + u, c[1] + v, c[2] - 0.05) for u, v in outline] + [(c[0] + u, c[1] + v, c[2]) for u, v in outline]
        verts += [(c[0] + u * k, c[1] + v * k, c[2] + up) for u, v in outline] + [(c[0], c[1], c[2] + up * 1.15)]
        faces = [tuple(range(n))[::-1]] + [(a * n + i, a * n + (i + 1) % n, (a + 1) * n + (i + 1) % n, (a + 1) * n + i) for a in range(2) for i in range(n)]
        faces += [(2 * n + i, 2 * n + (i + 1) % n, 3 * n) for i in range(n)]
        self.put((verts, faces), self.m, color, lv=2)
        rnd, taken = random.Random(seed), []
        for i in range(count):
            a, q = 2.4 * i + rnd.uniform(-0.3, 0.3), rnd.uniform(0.5, 0.8)
            ru, rv = max(abs(u) for u, _ in outline), max(abs(v) for _, v in outline)
            u, v = ru * q * math.cos(a), rv * q * math.sin(a)
            s = rnd.uniform(0.016, 0.034)
            if any(math.hypot(u - a_, v - b_) < 0.08 for a_, b_ in taken):
                continue
            taken.append((u, v))
            self.rock((c[0] + u, c[1] + v, c[2] + up * 0.55 + s * 0.1), (s, s * 0.85, s * 0.8), "pebble" if i % 3 == 0 else "soil_light", seed + i)


# ------------------------------------------------------------------ frames (u, v, w)
def pen(part):
    return Form(part)


def plan(part, y=0.0):
    """u = x, v = z, w = height above y."""
    return Form(part, Matrix.Translation((0, y, 0)) @ PLAN)


def front(part, z=0.0):
    """u = x, v = y, w = z - plane."""
    return Form(part, bone_frame((0, 0, z), X, Y, Z))


def side(part, x=0.0, s=1):
    """u = z, v = y, w = outward along s * x."""
    return Form(part, bone_frame((x, 0, 0), Z, Y, (s, 0, 0)))


def lean(part, y, z, degrees):
    """Plane that leans back: u = x, v = up along it, w = towards the sitter; (y, z) = its foot."""
    a = math.radians(degrees)
    return Form(part, bone_frame((0, y, z), X, (0, math.cos(a), -math.sin(a)), (0, math.sin(a), math.cos(a))))


# ------------------------------------------------------------------ foliage: closed little bodies, the game draws no back faces
def direction(yaw, pitch):
    a, b = math.radians(yaw), math.radians(pitch)
    return Vector((math.cos(a) * math.cos(b), math.sin(b), math.sin(a) * math.cos(b)))


def chip(base, along, up, length, width, fold=0.22):
    """Folded closed leaflet of 6 triangles."""
    along = Vector(along).normalized()
    up = Vector(up)
    up = (up - along * up.dot(along)).normalized()
    across = along.cross(up)
    base = Vector(base)
    c = base + along * length * 0.42
    return ([base, c - across * width * 0.5, c + across * width * 0.5, base + along * length, c + up * width * fold],
            [(0, 4, 1), (1, 4, 3), (3, 4, 2), (2, 4, 0), (0, 1, 2), (1, 3, 2)])


def flake(base, along, up, length, width, fold=0.22):
    """The same for the far levels, 4 triangles."""
    v, _ = chip(base, along, up, length, width, fold)
    return [v[0], v[1] - (v[4] - (v[1] + v[2]) / 2), v[2] - (v[4] - (v[1] + v[2]) / 2), v[3]], [(0, 3, 1), (0, 2, 3), (0, 1, 2), (1, 3, 2)]


def blade(points, widths, up, thick=0.004, fold=0.18):
    """Leaf along a curve: folded roof section (3 points) at every point but the last, which is the tip."""
    pts = [Vector(q) for q in points]
    verts, faces = [], []
    for i, (q, w) in enumerate(zip(pts[:-1], widths)):
        t = (pts[i + 1] - (pts[i - 1] if i else q)).normalized()
        side_ = t.cross(Vector(up)).normalized()
        n = side_.cross(t)
        verts += [q - side_ * w / 2, q + n * (w * fold + thick), q + side_ * w / 2]
    verts.append(pts[-1])
    for i in range(len(pts) - 2):
        a, b = 3 * i, 3 * i + 3
        faces += [(a + j, a + (j + 1) % 3, b + (j + 1) % 3, b + j) for j in range(3)]
    a = 3 * (len(pts) - 2)
    faces += [(a + j, a + (j + 1) % 3, a + 3) for j in range(3)] + [(2, 1, 0)]
    return verts, faces


def merge(geos):
    verts, faces = [], []
    for v, f in geos:
        o = len(verts)
        verts += [tuple(q) for q in v]
        faces += [tuple(o + i for i in t) for t in f]
    return verts, faces


def arc(base, yaw, length, pitch0, pitch1, steps, ease=1.0):
    """Curve that starts at pitch0 and bends down to pitch1 (degrees)."""
    out = [Vector(base)]
    for i in range(steps):
        s = (i + 0.5) / steps
        out.append(out[-1] + direction(yaw, pitch0 + (pitch1 - pitch0) * s ** ease) * (length / steps))
    return out


def along(points, s):
    """Point and direction at the share s of a curve with even steps."""
    n = len(points) - 1
    x = min(max(s, 0.0), 1.0) * n
    i = min(int(x), n - 1)
    a, b = points[i], points[i + 1]
    return a + (b - a) * (x - i), (b - a).normalized()


def blob(centre, radii, seed, rough=0.12, fine=True):
    """Faceted clump: icosahedron (20 faces, `fine`: 80) with pushed points."""
    t = (1 + 5 ** 0.5) / 2
    v = [Vector(q).normalized() for q in ((-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t), (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1))]
    f = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6), (7, 1, 8),
         (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    if fine:
        mid, g = {}, []

        def middle(a, b):
            key = (min(a, b), max(a, b))
            if key not in mid:
                v.append(((v[a] + v[b]) / 2).normalized())
                mid[key] = len(v) - 1
            return mid[key]
        for a, b, c in f:
            d, e, h = middle(a, b), middle(b, c), middle(c, a)
            g += [(a, d, h), (b, e, d), (c, h, e), (d, e, h)]
        f = g
    rnd = random.Random(seed)
    c = Vector(centre)
    return [c + Vector(q[i] * radii[i] for i in range(3)) * rnd.uniform(1 - rough, 1 + rough) for q in v], f
