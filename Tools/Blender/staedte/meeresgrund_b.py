"""Seabed landmarks, part b (Meeresgrund): relics of the drowned coast civilisation and of something older. They stand on the
floor of the sea, nothing buries them (site=False): the player finds them when the water is pumped away.

Every function builds one model in Unity space (metres, y up, front +z, origin on the ground line); see KIT_READY.md.
Growth (corals, sponges, weed, drifts) goes through Grow: every body is tested against what already stands there and only stays
when it neither grazes a surface nor hangs free, so the audit needs no exceptions for this module.
"""
import math
import re

from mathutils.bvhtree import BVHTree

import st_kit as K
from st_kit import (BRONZE, BRONZE_D, PATINA, STONE, STONE_D, STONE_DEEP, STONE_L, STONE_W, Matrix, Vector, axis_frame, cur_lod, edges_of,
                    frame, model, noise, outline_rect, rng, trs, wall_frame)

DEEP = -3.3                                      # every footing: the seabed under one corner may lie 3 m lower
UP = Vector((0, 1, 0))
K.SOURCES.modules = re.compile(r"^(hafen|schleuse|hochstadt|wildnis|meeresgrund_[a-z])\.py$")      # findings name the lines of this file

# corals, weed and the skin of the probe: accents that no city uses
K.PALETTE.update({
    "sbb_rose": ((0.93, 0.44, 0.50), K.MATTE),
    "sbb_orange": ((0.97, 0.57, 0.27), K.MATTE),
    "sbb_violet": ((0.62, 0.38, 0.76), K.MATTE),
    "sbb_cream": ((0.94, 0.86, 0.72), K.MATTE),
    "sbb_teal": ((0.22, 0.66, 0.62), K.MATTE),
    "sbb_weed": ((0.36, 0.56, 0.24), K.FOLIAGE),
    "sbb_silt": ((0.74, 0.50, 0.33), K.MATTE),
    "sbb_hull": ((0.80, 0.81, 0.78), K.PAINTED),
    "sbb_hull_worn": ((0.62, 0.66, 0.67), K.PAINTED),
    "sbb_hull_dark": ((0.30, 0.33, 0.41), K.PAINTED),
    "sbb_mark": ((0.88, 0.42, 0.22), K.PAINTED),
    "sbb_rust": ((0.56, 0.31, 0.22), K.MATTE),
})
CORALS = ("sbb_rose", "sbb_orange", "sbb_violet", "sbb_cream", "sbb_teal")


# ------------------------------------------------------------------ small geometry
def _n(*v):
    return noise.noise(Vector(v))


def around(axis_origin, axis, front=(0, 0, 1)):
    """Frame whose y runs along `axis` and whose z looks to `front` as well as it can."""
    y = Vector(axis).normalized()
    z = Vector(front) - y * y.dot(Vector(front))
    z.normalize()
    return frame(axis_origin, y.cross(z), y, z)


def shrink(outline, d):
    """Outline (x, z) moved inwards by d, order of the points kept."""
    if K.poly_area(outline) < 0:
        return K.poly_inset(outline[::-1], d)[::-1]
    return K.poly_inset(outline, d)


def kerb(p, outline, y0, y1, depth, seed, piece=1.3, color=STONE_L, lost=0.0, ch=.05, jitter=.014):
    """Course of single stones along an outline, mitred at its corners: the front of a step."""
    r, inner, n = rng("kerb", seed), shrink(outline, depth), len(outline)
    for i in range(n):
        a, b, c, d = (Vector(q) for q in (outline[i], outline[(i + 1) % n], inner[(i + 1) % n], inner[i]))
        ln = (b - a).length
        t = (b - a) / ln
        k = max(1, int(round(ln / piece)))
        cuts = [0.0] + [j / k + r.uniform(-.13, .13) / k for j in range(1, k)] + [1.0]
        for j in range(k):
            s0, s1, tint, up, out, gone = cuts[j], cuts[j + 1], r.uniform(.9, 1.07), r.uniform(-1, 1) * jitter, r.uniform(-.02, .02) if jitter else 0.0, r.random() < lost
            if gone:
                continue
            g = t * .012
            f0, f1 = a.lerp(b, s0) + g, a.lerp(b, s1) - g
            b0 = d + g if j == 0 else f0 + (d - a) - t * (d - a).dot(t)
            b1 = c - g if j == k - 1 else f1 + (c - b) - t * (c - b).dot(t)
            o = (a - d) - t * (a - d).dot(t)
            o = o.normalized() * out
            p.plate([tuple(f0 + o), tuple(f1 + o), tuple(b1), tuple(b0)], y0, y1 + up, color if r.random() < .72 else STONE if r.random() < .6 else STONE_W,
                    ch, tint, keep=True)


def tier(p, outline, y0, y1, depth, seed, base=None, **kw):
    """One step of a dais: dark core and its course of stones. base = depth of the core (footing)."""
    lod = cur_lod()
    low = y0 - .12 if base is None else base
    if lod:
        p.plate(outline, low, y1, STONE_L, tint=.97, keep=True)
        return
    p.plate(shrink(outline, .05), low, y1 - .04, STONE_D, keep=True)
    kerb(p, outline, y0 - .03, y1, depth, seed, **kw)


def arc_blocks(p, c, r0, r1, a0, a1, y0, y1, n, seed, color=STONE_L, ch=.05, gap=.012, jitter=.012, stagger=False, rough=0.0):
    """Blocks between two radii round c = (x, z), angle 0 = +z, 90 = +x (degrees). stagger: joints shifted by half a block."""
    r = rng("arc", seed)
    cuts = [i / n for i in range(n + 1)] if not stagger else [0.0] + [(i + .5) / n for i in range(n)] + [1.0]
    r0_, r1_ = r0, r1
    for u0, u1 in zip(cuts, cuts[1:]):
        q0, q1 = math.radians(a0 + (a1 - a0) * u0), math.radians(a0 + (a1 - a0) * u1)
        r0, r1 = (r0_ + r.uniform(-rough, rough), r1_ + r.uniform(-rough, rough)) if cur_lod() == 0 else (r0_, r1_)
        tint, up = r.uniform(.91, 1.07), r.uniform(-jitter, jitter)
        g0, g1 = gap / r0, gap / r1
        pt = lambda rr, q: (c[0] + rr * math.sin(q), c[1] + rr * math.cos(q))
        p.plate([pt(r0, q0 + g0), pt(r1, q0 + g1), pt(r1, q1 - g1), pt(r0, q1 - g0)], y0, y1 + (up if cur_lod() == 0 else 0), color if r.random() < .7 else STONE, ch, tint, keep=True)


def arc_solid(p, c, r0, r1, a0, a1, y0, y1, n, color):
    """The same arc as one body: core behind the joints and the far versions."""
    rings = []
    for i in range(n + 1):
        q = math.radians(a0 + (a1 - a0) * i / n)
        s, t = math.sin(q), math.cos(q)
        rings.append([(c[0] + rr * s, y, c[1] + rr * t) for rr, y in ((r0, y0), (r1, y0), (r1, y1), (r0, y1))])
    p.loft(rings, color, keep=True)


# ------------------------------------------------------------------ growth
class Grow:
    """Puts loose bodies on a finished part. A body stays only when it holds on to something and no face of it runs into
    another face at a flat angle (the rule of the audit); otherwise the next variant of the shape is tried."""

    def __init__(self, part):
        self.p, self.band = part, .006
        self.trees = [self._read(part.verts, part.faces)]
        self.lost = 0

    @staticmethod
    def _read(verts, faces):
        tris, normals, mids = [], [], []
        for f in faces:                                  # cut into triangles exactly like the audit does it with the finished mesh
            n = Vector()
            for i in range(len(f)):
                n += verts[f[i - 1]].cross(verts[f[i]])
            n, q = n.normalized(), f[::-1]
            for i in range(1, len(q) - 1):
                tris.append((q[0], q[i], q[i + 1]))
                normals.append(n)
                mids.append((verts[q[0]] + verts[q[i]] + verts[q[i + 1]]) / 3)
        lo = [min(v[i] for v in verts) for i in range(3)]
        hi = [max(v[i] for v in verts) for i in range(3)]
        return BVHTree.FromPolygons(verts, tris, all_triangles=True), normals, mids, lo, hi, [tuple(verts[i] for i in t) for t in tris]

    def hit(self, origin, direction, far=60.0):
        """First surface of the bare model on the way: (place, normal) or None."""
        loc, n, _, _ = self.trees[0][0].ray_cast(Vector(origin), Vector(direction).normalized(), far)
        return None if loc is None else (loc, n if n.dot(Vector(direction)) < 0 else -n)

    @staticmethod
    def _sound(body):
        """No part of the body turns its inside out: in front of every triangle lies the open, or a face that looks back."""
        tree, normals, mids = body[:3]
        for n, c, (p, q, r) in zip(normals, mids, body[5]):
            if (r - p).cross(q - p).normalized().dot(n) < .5:        # triangles are stored the other way round (see _read)
                return False
            for d in (n, (n + (q - p).normalized() * .5).normalized(), (n - (q - p).normalized() * .5).normalized()):
                loc, _, j, _ = tree.ray_cast(c + n * 2e-4, d)
                if loc is not None and normals[j].dot(d) > 1e-3:
                    return False
        return True

    def _clean(self, body, ground):
        tree, normals, mids, lo, hi, corners = body
        held = ground
        samples = [(i, c) for i, c in enumerate(mids)]
        for i, (a, b, c) in enumerate(corners):
            k = min(6, 2 + int(max((b - a).length, (c - a).length, (c - b).length) / .07))
            samples += [(i, a + (b - a) * ((x + 1 / 3) / k) + (c - a) * ((y + 1 / 3) / k)) for x in range(k) for y in range(k - x)]
        for t2, n2, m2, lo2, hi2, _ in self.trees:
            if any(hi[k] < lo2[k] - .01 or lo[k] > hi2[k] + .01 for k in range(3)):
                continue
            for i, j in tree.overlap(t2):
                held = True
                if normals[i].dot(n2[j]) > .955 and max(mids[i].y, m2[j].y) > -.01:
                    return False
            for i, c in samples:
                for _, _, j, _ in t2.find_nearest_range(c, self.band):
                    if normals[i].dot(n2[j]) > .97:
                        return False
            for j, c in enumerate(m2):
                if all(lo[k] - .01 < c[k] < hi[k] + .01 for k in range(3)):
                    for _, _, i, _ in tree.find_nearest_range(c, self.band):
                        if normals[i].dot(n2[j]) > .97:
                            return False
        return held

    def put(self, shape, color, tint=1.0, tries=6, keep=False, ground=False):
        """shape(k) -> (verts, faces[, colours]) of variant k in model space."""
        for k in range(tries):
            made = shape(k)
            verts, faces, colors = [Vector(v) for v in made[0]], [list(f) for f in made[1]], made[2] if len(made) > 2 else color
            lo = [min(v[i] for v in verts) for i in range(3)]
            hi = [max(v[i] for v in verts) for i in range(3)]
            if not keep and math.dist(lo, hi) < K.CULL[cur_lod()]:
                return False
            mid = sum(verts, Vector()) / len(verts)
            if sum((verts[f[0]] - mid).dot((verts[f[i]] - mid).cross(verts[f[i + 1]] - mid)) for f in faces for i in range(1, len(f) - 1)) < 0:
                faces = [f[::-1] for f in faces]
            body = self._read(verts, faces)
            if self._sound(body) and self._clean(body, ground):
                self.p.add((verts, faces), colors, None, tint, None, True)
                self.trees.append(body)
                return True
        self.lost += 1
        return False


class Sprout:
    """One closed mesh that grows by pushing faces outwards: branches without a single cut surface."""

    def __init__(self, ring):
        n = len(ring)
        self.v, self.f = [Vector(q) for q in ring], {0: list(range(n))[::-1], 1: list(range(n))}
        self.next, self.tone = 2, {0: 0, 1: 0}

    def centre(self, f):
        return sum((self.v[i] for i in self.f[f]), Vector()) / len(self.f[f])

    def normal(self, f):
        q = [self.v[i] for i in self.f[f]]
        n = Vector()
        for i in range(1, len(q) - 1):
            n += (q[i] - q[0]).cross(q[i + 1] - q[0])
        return n.normalized()

    def push(self, f, way, scale=.85, tone=0, turn=.8):
        """Moves a copy of face f by `way`, turned towards it; returns (new tip, side faces)."""
        ids, c, n = self.f.pop(f), None, None
        self.tone.pop(f)
        q = [self.v[i] for i in ids]
        c = sum(q, Vector()) / len(q)
        n = Vector()
        for i in range(1, len(q) - 1):
            n += (q[i] - q[0]).cross(q[i + 1] - q[0])
        rot = Matrix.Identity(3)
        w = Vector(way)
        if n.length > 1e-9:
            d = n.normalized().rotation_difference(w.normalized())
            rot = Matrix.Rotation(d.angle * turn, 3, d.axis) if d.angle > 1e-4 else rot
        base = len(self.v)
        self.v += [c + w + rot @ (a - c) * scale for a in q]
        new, k, sides = [base + i for i in range(len(ids))], len(ids), []
        for i in range(k):
            self.f[self.next] = [ids[i], ids[(i + 1) % k], new[(i + 1) % k], new[i]]
            self.tone[self.next] = tone
            sides.append(self.next)
            self.next += 1
        tip = self.next
        self.f[tip], self.tone[tip] = new, tone
        self.next += 1
        return tip, sides

    def arm(self, f, way, half, tone=0):
        """Moves a copy of the four-sided face f by `way` and makes it a square across it, half = half its edge."""
        q, w = [self.v[i] for i in self.f[f]], Vector(way)
        c, d = sum(q, Vector()) / 4, w.normalized()
        x = (q[1] + q[2] - q[0] - q[3])
        x = (x - d * x.dot(d)).normalized()
        y = d.cross(x)                                         # faces run counter-clockwise round the way out
        tip, sides = self.push(f, way, 1.0, tone, 0.0)
        for i, (a, b) in zip(self.f[tip], ((-1, -1), (1, -1), (1, 1), (-1, 1))):
            self.v[i] = c + w + (x * a + y * b) * half
        return tip, sides

    def geo(self, m, tones):
        keys = list(self.f)
        return [m @ v for v in self.v], [self.f[k] for k in keys], [tones[min(self.tone[k], len(tones) - 1)] for k in keys]


def seat(pos, normal, up=.5, turn=0.0):
    """Frame on a surface: y between its normal and straight up."""
    a = (Vector(normal) * (1 - up) + UP * up)
    return axis_frame(pos, a) @ trs((0, 0, 0), (0, turn, 0))


def antler(m, size, seed, color, flat=False):
    """Branching coral (flat: sea fan), one body. size = height."""
    lod, r = cur_lod(), rng("antler", seed)
    w = size * .075
    s = Sprout([(w * a * 1.35, -size * .12, w * b * 1.35) for a, b in ((-1, -1), (-1, 1), (1, 1), (1, -1))])
    tip, _ = s.arm(1, (0, size * .3, 0), w)
    for i in range(3 if lod == 0 else 2):
        k = 1 - (.27 if flat else .16) * i
        tip, sides = s.arm(tip, (r.uniform(-.03, .03) * size, size * .2, 0 if flat else r.uniform(-.03, .03) * size), w * k * .9, 0 if i < 1 else 1)
        order = sorted(sides, key=lambda q: -abs(s.normal(q).x))
        for f in (order[:2] if flat or i % 2 == 0 else order[2:]) if lod == 0 or i == 0 or flat else order[2:]:
            d = s.normal(f)
            d = Vector((d.x, 0, 0 if flat else d.z)).normalized()
            out, L = d.copy(), size * r.uniform(.17, .25) * k
            if not flat:
                out = (d + Vector((-d.z, 0, d.x)) * r.uniform(-.4, .4)).normalized()
            t2, _ = s.arm(f, (d * .9 + UP * .5) * L * .75, w * .62 * k, 1)
            t2, s2 = s.arm(t2, (out * .7 + UP * .8) * L * 1.05, w * .55 * k, 1)
            if lod == 0 and not (flat and i == 1):
                f2 = max(s2, key=lambda q: s.normal(q).dot(d))
                t3, _ = s.arm(f2, (d + UP * .05) * L * .66, w * .42 * k, 2)     # turns up in two gentle steps, no fold
                s.arm(t3, (d * .5 + UP * .75) * L * .5, w * .24 * k, 2)
            s.arm(t2, (d * .1 + UP) * L * (.8 + .3 * r.random()), w * .28 * k, 2)
    s.arm(tip, (0, size * .17, 0), w * .3, 2)
    tones = {"sbb_violet": ("sbb_violet", "sbb_violet", "sbb_rose"), "sbb_cream": ("sbb_cream",) * 3}.get(color, (color, color, "sbb_cream"))
    return s.geo(m, tones)


def sponge(m, r, h, seed, color):
    """Tube sponge with an open mouth."""
    q, n = rng("sponge", seed), (8, 6, 5)[cur_lod()]
    b1, b2, bend = q.uniform(.85, 1.0), q.uniform(1.0, 1.2), Vector((q.uniform(-.12, .12), 0, q.uniform(-.12, .12))) * h
    v, f = K.geo_lathe([(r * .75, -.2 * h - .04), (r * b1, h * .3), (r * b2, h * .82), (r * 1.06, h), (r * .7, h), (r * .5, h * .7), (0, h * .62)] if cur_lod() < 2 else
                       [(r * .75, -.2 * h - .04), (r, h), (0, h * .8)], n)
    v = [m @ (Vector(a) * 1.0 + bend * max(0, a[1] / h) ** 2) for a in v]
    c = [color] * len(f)
    if cur_lod() < 2:
        for i in range(4 * n, len(f) - 1):
            c[i] = "sbb_rust"
        c[-1] = color
    return v, f, c


def knob(m, r, seed, color, flat=.8):
    """Brain coral: a furrowed dome."""
    q, lod = rng("knob", seed), cur_lod()
    n = (11, 7, 5)[lod]
    prof = [(.8, -.28), (1.0, .12), (.9, .5), (.55, .82), (0, .95)] if lod == 0 else [(.8, -.28), (1.0, .2), (.6, .8), (0, .95)]
    v, f = K.geo_lathe(prof, n)
    v = [m @ Vector((x * r * (1 + .28 * _n(x * 2.1 + seed, y * 2, z * 2.1)), y * r * flat, z * r * (1 + .28 * _n(z * 2.1, seed + x * 2, y)))) for x, y, z in v]
    return v, f


def table(m, r, h, seed, color):
    """Plate coral on a short stem, its rim is wavy."""
    lod, q = cur_lod(), rng("table", seed)
    n = (11, 8, 6)[lod]
    prof = [(.26, -.35), (.2, .35), (.6, .72), (1.0, .92), (.97, 1.05), (.45, .98), (0, .9)] if lod == 0 else [(.24, -.35), (.2, .4), (1.0, .95), (.5, 1.02), (0, .95)]
    v, f = K.geo_lathe(prof, n)
    ph = q.uniform(0, 6)
    out = []
    for x, y, z in v:
        a, d = math.atan2(x, z), math.hypot(x, z)
        s = 1 + (.13 * math.sin(3 * a + ph) + .08 * math.sin(5 * a + 2 * ph)) * max(0, d - .3)
        out.append(m @ Vector((x * r * s, h * y + r * .09 * math.sin(4 * a + ph) * d * d, z * r * s)))
    return out, f, [color if i < (3 if lod == 0 else 2) * n else "sbb_cream" if i < (5 if lod == 0 else 3) * n and i >= (3 if lod == 0 else 2) * n and lod == 0 and i < 4 * n else color for i in range(len(f))]


def barnacle(m, r, seed):
    v, f = K.geo_lathe([(r, -r * .4), (r * .5, r * .95), (r * .3, r * .95), (0, r * .45)], 6)
    return [m @ Vector(a) for a in v], f


def ribbon(pts, w, t, side):
    """Weed: a lens-shaped strip through pts, pointed at its end, `side` = its broad direction."""
    side, v, f, k = Vector(side).normalized(), [], [], len(pts)
    for i, q in enumerate(pts):
        d = (Vector(pts[min(i + 1, k - 1)]) - Vector(pts[max(i - 1, 0)])).normalized()
        s = (side - d * d.dot(side)).normalized()
        o = d.cross(s)
        e = (1 - (i / (k - 1)) ** 3 * .85) * (1 + .22 * math.sin(i * 2.4))
        q = Vector(q)
        v += [q + s * w * e, q + o * t * e, q - s * w * e, q - o * t * e]
    for i in range(k - 1):
        f += [(i * 4 + j, i * 4 + (j + 1) % 4, i * 4 + 4 + (j + 1) % 4, i * 4 + 4 + j) for j in range(4)]
    return v, f + [(3, 2, 1, 0), tuple(range(4 * k - 4, 4 * k))]


def weed(g, pos, normal, length, n, seed, hang=True, color="sbb_weed"):
    """Tuft of strips out of one place of a surface; hang: they droop, otherwise they stand up."""
    r = rng("weed", seed)
    if cur_lod() == 2:
        return
    P, N = Vector(pos), Vector(normal)
    A = N.cross(UP) if abs(N.y) < .9 else Vector((1, 0, 0))
    A.normalize()
    for j in range(n if cur_lod() == 0 else (n + 1) // 2):
        x, ln, w, ph = r.uniform(-.09, .09) * n, length * r.uniform(.55, 1.0), r.uniform(.05, .09), r.uniform(0, 6)
        col = color if r.random() < .7 else "sbb_teal"
        k = max(3, int(ln / .42)) if cur_lod() == 0 else 3

        def strip(v, x=x, ln=ln, w=w, ph=ph, k=k):
            out = [P + A * (x + v * .03) - N * .14]
            for i in range(1, k + 1):
                t = i / k
                if hang:
                    q = P + A * (x + v * .03 + .1 * math.sin(3 * t + ph)) + N * (.10 + .05 * v + .10 * math.sin(math.pi * t) + .03 * math.sin(6 * t + ph)) - UP * ln * (t - .5 / k)
                else:
                    q = P + A * (x * (1 + 1.2 * t) + v * .03 + .16 * t * math.sin(4 * t + ph)) + N * ln * t * .8 + UP * ln * .25 * t + A.cross(N) * .22 * t * t * math.cos(ph)
                out.append(q)
            return ribbon(out, w * (1.0 if cur_lod() == 0 else 1.5), .018, A + (N if hang else Vector()) * .5 * math.sin(ph))
        g.put(strip, col, r.uniform(.85, 1.12), 5, keep=True)


def drift(g, pos, size, seed, color="sbb_silt", footing=False):
    """Heap of silt with steep rims; footing: it stands on the open ground and reaches down like every foundation."""
    r = rng("drift", seed)

    def heap(k):
        ph, tall = r.uniform(0, 6), size[1] * (1 + .12 * k)
        v, f = K.geo_lathe(([(.9, (DEEP - pos[1]) / tall)] if footing else []) + [(1.0, -.45), (.78, .3), (.42, .78), (0, 1.0)], (12, 8, 6)[cur_lod()])
        out = []
        for x, y, z in v:
            s = 1 + .14 * math.sin(3 * math.atan2(x, z) + ph) + .08 * math.sin(5 * math.atan2(x, z) + 2 * ph)
            out.append(Vector(pos) + Vector((x * s * size[0], y * tall, z * s * size[2])))
        return out, f
    return g.put(heap, color, r.uniform(.93, 1.05), 6, ground=footing)


def colony(g, kind, pos, normal, size, seed, color=None):
    """One group of growth of a kind on a place of a surface."""
    r = rng("colony", kind, seed)
    color = color or CORALS[r.randrange(len(CORALS))]
    P, N = Vector(pos), Vector(normal).normalized()
    turn = r.uniform(0, 360)
    A = N.orthogonal().normalized()
    B = N.cross(A)
    tint = r.uniform(.9, 1.1)
    if kind == "antler" or kind == "fan":
        return g.put(lambda k: antler(seat(P, N, .55, turn + 47 * k), size, seed + 13 * k, color, kind == "fan"), color, tint)
    if kind == "table":
        return g.put(lambda k: table(seat(P, N, .62, turn + 40 * k), size * .75, size * (.55 + .06 * k), seed + 17 * k, color), color, tint)
    if kind == "knob":
        return g.put(lambda k: knob(seat(P, N, .2, turn + 31 * k), size * .5, seed + k, color, .8 + .06 * k), color, tint)
    if kind == "sponge":
        for j in range(5 if cur_lod() == 0 else 3):
            a, d, h, w = j * 1.6 + r.uniform(-.3, .3), size * (.0 if j == 0 else r.uniform(.17, .25)), size * (.9 if j == 0 else r.uniform(.35, .7)), size * r.uniform(.13, .17)
            q = P + (A * math.cos(a) + B * math.sin(a)) * d
            g.put(lambda k: sponge(seat(q, N, .5, turn + 25 * k) @ trs((0, 0, 0), (0, 0, 8 * (j % 3 - 1) + 4 * k)), w, h, seed * 7 + j, color), color, tint)
        return True
    if kind == "barnacles":
        if cur_lod():
            return False
        for j in range(7):
            a, d, w = r.uniform(0, 6.3), size * math.sqrt(r.random()) * .6, size * r.uniform(.09, .17)
            h = g.hit(P + N * .5 + (A * math.cos(a) + B * math.sin(a)) * d, -N, 1.0)
            if h:
                g.put(lambda k: barnacle(seat(h[0], h[1], 0, 30 * j + 20 * k), w * (1 - .06 * k), seed), "sbb_cream", r.uniform(.8, 1.05), 4)
        return True
    raise KeyError(kind)


def reef(g, pos, normal, size, seed, high=3.0):
    """A whole patch of reef: a big head and smaller neighbours round it, sought on the surface from `high` above it."""
    r = rng("reef", seed)
    P, N = Vector(pos), Vector(normal)
    A = N.orthogonal().normalized()
    B = N.cross(A)
    hue = r.randrange(5)
    colony(g, "knob", P, N, size * 1.05, seed, CORALS[hue])
    a0 = r.uniform(0, 6.3)
    for j, kind in enumerate(("antler", "sponge", "knob", "table", "antler", "knob", "barnacles", "fan", "knob")):
        a, d = a0 + j * 2.4, size * (.55 + .085 * j)
        h = g.hit(P + N * high * .5 + (A * math.cos(a) + B * math.sin(a)) * d, -N, high)
        s = size * {"antler": .85, "sponge": .7, "table": .8, "fan": .95, "knob": .55, "barnacles": .7}[kind] * r.uniform(.75, 1.1)
        if h and h[1].dot(N) > .5:
            colony(g, kind, h[0], h[1], s, seed * 11 + j, CORALS[(hue + 1 + j + r.randrange(2)) % 5])


def dress(g, name, places):
    """places = [(kind, size, origin, direction, colour or None)]: growth where the rays meet the model."""
    for i, (kind, size, o, d, *col) in enumerate(places):
        h = g.hit(o, d)
        if h is None:
            continue
        seed = rng(name, i).randrange(1000)
        if kind == "reef":
            reef(g, h[0], h[1], size, seed)
        elif kind in ("weed", "grass"):
            weed(g, h[0], h[1], size, 4, seed, kind == "weed")
        else:
            colony(g, kind, h[0], h[1], size, seed, col[0] if col else None)


def bed(p, x, z, sx, sz, seed):
    """Silt that carries something lying on the open seabed: a low mound with its own footing."""
    ph = rng("bed", seed).uniform(0, 6)
    v, f = K.geo_lathe([(1.2, DEEP), (1.14, -1.6), (1.0, -.16), (.62, .03), (0, .08)], (14, 9, 6)[cur_lod()])
    p.add(([(x + a * sx * (1 + .1 * math.sin(3 * math.atan2(a, c) + ph)), b, z + c * sz * (1 + .1 * math.sin(3 * math.atan2(a, c) + ph))) for a, b, c in v], f), "sbb_silt", None, 1.0, None, True)


# ------------------------------------------------------------------ tide organ
def organ_pipe(p, base, axis, r, h, seed, color=BRONZE, broken=False, front=(0, 0, 1), foot=True):
    """Labial pipe in one closed mesh: foot, cone, mouth cut into the wall, two bands, rolled and hollow top."""
    lod, q, M = cur_lod(), rng("pipe", seed), around(base, axis, front)
    if lod:
        top = [(r, h), (r * .8, h), (r * .72, h - r * 1.6)] if lod == 1 else [(r, h), (0, h - r)]
        n, tide = 7 if lod == 1 else 5, min(h * .5, r * 2.85 + 1.9)
        v, f = K.geo_lathe([(r * .4, -.13), (r, r * 1.9)] + ([(r, tide)] if foot else []) + top, n)
        p.add((v, f), [PATINA if foot and i < 2 * n else color for i in range(len(f))], M, q.uniform(.92, 1.08), None, True)
        return M
    n, c0 = 12, r * 1.9                                     # c0 = end of the cone
    m0, m1 = c0 + r * .25, c0 + r * .95
    prof = [(r * .36, -.13), (r * .36, .02), (r * .46, .06), (r * .46, .15), (r, c0), (r, m0), (r, m1)] if foot else [(r * .8, c0 - .1), (r, c0), (r, m0), (r, m1)]
    tide = [m1 + (min(h * .55, m1 + 2.6) - m1) * t for t in (.36, .7, 1.0)] if foot else []      # rows for the patina the tides left
    prof += [(r, y) for y in tide]
    y = h * (.78 if not broken else .7)
    prof += [(r, y), (r * 1.07, y + .025), (r * 1.07, y + .1), (r, y + .125)]
    prof += [(r, h), (r * .84, h), (r * .78, h - r * 2)] if broken else [(r, h - .24), (r * 1.12, h - .18), (r * 1.12, h - .06), (r * 1.04, h), (r * .84, h), (r * .78, h - r * 2)]
    v, f = K.geo_lathe(prof, n)
    v = [Vector(a) for a in v]
    if broken:
        for k in range(n):
            d = q.uniform(-.55, .25) * r
            v[(len(prof) - 3) * n + k].y += d
            v[(len(prof) - 2) * n + k].y += d - .02
    cols = []
    for i in range(len(prof) - 1):
        ring = prof[i][0] > r * 1.03 and prof[i + 1][0] > r * 1.03
        low = prof[i + 1][1] < c0 + .01
        cols += ["dark" if i == len(prof) - 2 else BRONZE_D if ring or i == 2 and foot else PATINA if low and foot and i == 3 else color] * n
    first = next(i for i in range(len(prof)) if prof[i][1] == m1)
    for j in range(len(tide)):
        for k in range(n):
            if q.random() < (.95, .7, .35)[j]:
                cols[(first + j) * n + k] = PATINA
    cols += [BRONZE_D, "dark"]
    row = next(i for i in range(len(prof)) if prof[i][1] == m0)
    a, b = row * n, (row + 1) * n
    drop = {row * n + n - 1, row * n}
    loop = [a + n - 1, a, a + 1, b + 1, b, b + n - 1]
    inner = [len(v) + i for i in range(6)]
    v += [Vector((v[i].x * .5, v[i].y, v[i].z * .5)) for i in loop]
    keep = [(x, c) for i, (x, c) in enumerate(zip(f, cols)) if i not in drop]
    keep += [([loop[i], loop[(i + 1) % 6], inner[(i + 1) % 6], inner[i]], "dark") for i in range(6)]
    keep += [([inner[0], inner[1], inner[4], inner[5]], "dark"), ([inner[1], inner[2], inner[3], inner[4]], "dark")]
    p.add((v, [x for x, _ in keep]), [c for _, c in keep], M, q.uniform(.92, 1.08), None, True)
    w = r * .5
    p.prism([(-w, m1 - .02), (w, m1 - .02), (w * .9, m1 + r * .3), (0, m1 + r * 1.5), (-w * .9, m1 + r * .3)], r * .6, r * 1.05, BRONZE_D, M, r * .06, keep=True)     # upper lip
    p.prism([(-w * 1.05, m0 - r * .22), (w * 1.05, m0 - r * .22), (w * 1.05, m0 + .02), (-w * 1.05, m0 + .02)], r * .6, r * 1.12, BRONZE_D, M, r * .06, keep=True)
    return M


def ammonite(p, M, R, seed, color="plaster", turns=2.4, stripe="sbb_rose"):
    """Giant snail shell used as a horn: a ribbed spiral tube with a flared, hollow mouth. Lies in the yz plane of M, the
    mouth looks along +z at the height of the origin; R = distance of the mouth from the axis."""
    lod = cur_lod()
    per, n = (16, 9, 7)[lod], (10, 7, 5)[lod]
    count = int(turns * per)
    b = math.log(2.05) / (2 * math.pi)
    rings, cols = [], []

    def ring(th, k, push=0.0):
        rr = R * math.exp(-b * th)
        c = Vector((0, -math.cos(th) * rr, -math.sin(th) * rr))       # th = 0: lowest point, tube runs along z
        out = Vector((0, -math.cos(th), -math.sin(th)))
        t = Vector((0, -math.sin(th), math.cos(th)))
        s = rr * .37 * k
        return [c + t * push + out * (s * math.cos(2 * math.pi * j / n)) + Vector((1, 0, 0)) * (s * .92 * math.sin(2 * math.pi * j / n)) for j in range(n)]
    for i in range(count, -1, -1):
        rings.append(ring(2 * math.pi * i / per, 1.0 if lod or i % 2 else 1.13))
    if lod < 2:
        rings += [ring(0, 1.32, R * .3), ring(0, 1.5, R * .42), ring(0, 1.2, R * .43), ring(0, .85, R * .12)]
    else:
        rings += [ring(0, 1.4, R * .4)]
    v = [q for g in rings for q in g]
    f, c = [], []
    for i in range(len(rings) - 1):
        for j in range(n):
            f.append((i * n + j, i * n + (j + 1) % n, (i + 1) * n + (j + 1) % n, (i + 1) * n + j))
            c.append(stripe if (i // 2) % 3 == 0 and i < count else STONE_DEEP if lod < 2 and i >= len(rings) - 2 else color)
    f += [tuple(range(n - 1, -1, -1)), tuple(range(len(v) - n, len(v)))]
    p.add((v, f), c + [color, "dark" if lod < 2 else STONE_DEEP], M, 1.0, None, True)


def scallop(p, M, R, seed, color="sbb_cream", inner="sbb_rose"):
    """Fan shell standing in the xy plane of M (hinge at the origin, hollow side +z): radial ribs, thick skin."""
    lod = cur_lod()
    ribs = (9, 7, 4)[lod]
    cols, rows = ribs * 2 if lod == 0 else ribs, (5, 3, 2)[lod]
    r = rng("scallop", seed)

    def point(i, k, up):
        t = .1 + .9 * i / rows
        a = math.radians(-78 + 156 * k / cols)
        rib = (.035 if k % 2 else -.035) * R * t if lod == 0 else 0
        edge = 1 + (.05 if k % 2 else -.02) * (1 if i == rows else 0) * (lod == 0)
        d = R * t * edge * (1 - .1 * abs(k / cols - .5) * 2)
        z = R * (.42 * t * t - .5 * t) + rib
        return Vector((math.sin(a) * d, math.cos(a) * d, z + (0 if up else -.075 * R - .02)))
    K.shell_grid(_Framed(p, M), rows, cols, {(i, k): True for i in range(rows) for k in range(cols)}, point, lambda i, k: inner if (i + (k // 2)) % 3 else color, color,
                 {(i, k): r.uniform(.94, 1.05) for i in range(rows) for k in range(cols)})
    p.lathe([(R * .2, -.05 * R), (R * .24, .02 * R), (R * .14, .12 * R)], color, (0, 0, -.06 * R), 9, m=M, axis=(0, 0, 1), keep=lod < 2)


class _Framed:
    """Lets the kit's shell_grid draw in a frame."""

    def __init__(self, part, m):
        self.part, self.m = part, m

    def add(self, geo, color, m, tint, edges, keep, solid):
        return self.part.add(geo, color, self.m, tint, edges, keep, True)


@model("Sea_TideOrgan", size=(14, 10), height=11, bury=4.4, site=False, budget=40000, moss=.12, sediment=.6)
def tide_organ(m):
    """Tide organ: the sea once breathed through its pipes. Stepped dais, curved wind chest, fan of bronze pipes round a stele."""
    p, lod = m.main, cur_lod()
    HX, HZ, CH, RUN, RISE = 6.85, 4.85, 2.3, .42, .25
    tiers = [outline_rect(HX - RUN * i, HZ - RUN * i, CH - RUN * i * .59) for i in range(4)]
    if lod == 0:
        K.foundation(p, shrink(tiers[0], .1), 0.02, grow=.1, seed=3)
    for i, ol in enumerate(tiers):
        tier(p, ol, RISE * i, RISE * (i + 1), .62 if i < 3 else .85, 40 + i, DEEP if i == 0 else None, lost=(.05, .08, .04, .0)[i])
    top, hx, hz = 1.0, HX - 3 * RUN, HZ - 3 * RUN
    if lod < 2:
        K.floor_slabs(p, -hx + .87, hx - .87, -hz + .87, hz - .87, top + (.004 if lod == 0 else .03), 1.15, .1, STONE, STONE_L, seed=5,
                      cut=lambda x, z: abs(x) + abs(z) > hx + hz - CH - 1.35)
    # wind chest: a curved wall that opens to the front
    R, C, HALF, H = 7.6, (0.0, 5.2), 41.0, 2.5
    seg = 4 if lod < 2 else 2
    arc = lambda rr, a: (C[0] + rr * math.sin(math.radians(a)), C[1] - rr * math.cos(math.radians(a)))
    n = (10, 10, 5)[lod]
    front = [arc(R - .85, -HALF + 2 * HALF * i / n) for i in range(n + 1)]
    if lod == 0:
        arc_solid(p, C, R - .75, R + .7, 180 - HALF + .7, 180 + HALF - .7, top - .1, H + .06, n * 2, STONE_DEEP)
        for i in range(3):
            y0, y1 = top - .02 + (H - top) * i / 3, top - .02 + (H - top) * (i + 1) / 3
            arc_blocks(p, C, R - .85, R + .8, 180 - HALF, 180 + HALF, y0 + .006, y1 - .006, n, 21 + i, STONE, .045, jitter=0, stagger=i != 1, rough=0 if i == 1 else .025)
    else:
        arc_solid(p, C, R - .85 + .03 * lod * lod, R + .8, 180 - HALF, 180 + HALF, top - .1, H + .05, n, STONE)
    arc_blocks(p, C, R - 1.0, R + .95, 180 - HALF - 1, 180 + HALF + 1, H, H + .24, n + (2 if lod == 0 else 0), 31, jitter=0)
    if lod < 2:
        arc_blocks(p, C, R - 1.0, R + .95, 180 - HALF - 1, 180 + HALF + 1, top - .05, top + .2, n, 32)
    deck = H + .24
    # stele with the sun over the waves
    zs = C[1] - R
    y, k, r = deck - .1, 0, rng("stele")
    parts = 7 if lod == 0 else 1
    for k in range(parts):
        y0, y1 = deck - .1 + (8.55 - deck) * k / parts, deck - .1 + (8.55 - deck) * (k + 1) / parts
        w0, w1 = 1.3 - .5 * k / parts, 1.3 - .5 * (k + 1) / parts
        c, g = .1, .012 if lod == 0 else 0
        rg = lambda w, yy: [(x, yy, zs + z * .86) for x, z in reversed(outline_rect(w / 2, w / 2, c * w))]
        p.loft([rg(w0 - .03, y0 + g), rg(w0, y0 + g + .03), rg(w1, y1 - g - .03), rg(w1 - .03, y1 - g)] if lod == 0 else [rg(w0, y0), rg(w1, y1)],
               STONE_L if k % 2 else STONE, tint=r.uniform(.94, 1.06), keep=True)
        if lod == 0 and k in (2, 4):
            p.loft([rg(w1 * .9, y1 - .1), rg(w1 + .08, y1 - .07), rg(w1 + .08, y1 + .07), rg(w1 * .9, y1 + .1)], BRONZE, keep=True)
    if lod == 0:                                              # iron core of the stele, seen in the joints
        p.box((0, (deck + 8.4) / 2, zs), (.6, 8.4 - deck, .5), STONE_DEEP, keep=True)
    p.lathe([(.42, 0), (.42, .16), (.2, .34)], BRONZE_D, (0, 8.38, zs), 8, keep=lod < 2)
    K.sun_sign(p, trs((0, 10.05, zs)), .98, waves=True, glow=p)
    if lod == 2:
        p.box((0, 9.05, zs), (.12, 1.7, .1), BRONZE_D, keep=True)
    # pipes: every axis runs through one point deep below, so they open like a fan
    pivot = 8.2
    radii, highs = (.47, .43, .39, .345, .30, .255), (7.0, 6.35, 5.55, 4.7, 3.85, 3.05)
    feet = {}
    for s in (-1, 1):
        at = .62
        for i, (rr, h) in enumerate(zip(radii, highs)):
            at += rr + .07
            x, z = arc(R + .22, s * math.degrees(at / (R + .22)))
            at += rr + .07
            ax = Vector((x, pivot, (z - zs) * .25)).normalized()
            feet[s, i] = (Vector((x, deck, z)), ax, rr)
            snapped = (s, i) in ((1, 3), (-1, 5))
            organ_pipe(p, (x, deck, z), ax, rr, h * (.62 if snapped else 1), 50 + i + 9 * s, BRONZE if (i + s) % 3 else PATINA if i == 2 else BRONZE, snapped)
            if lod == 0:
                p.lathe([(rr * .4, -.004), (rr * .74, -.004), (rr * .74, .1), (rr * .6, .15), (rr * .4, .15)], BRONZE_D, (x, deck, z), 10, closed=True)
        at = 1.2
        for i, (rr, h) in enumerate(zip((.21, .19, .17, .15), (2.7, 2.35, 2.0, 1.65))):      # treble row in front
            x, z = arc(R - .62, s * math.degrees(at / (R - .62)))
            at += .86 - .05 * i
            ax = Vector((x, pivot, (z - zs) * .25 + .35)).normalized()
            if (s, i) != (-1, 2):
                organ_pipe(p, (x, deck, z), ax, rr, h, 80 + i + 9 * s, BRONZE if i % 2 else BRONZE_D)
            else:
                p.lathe([(rr * .5, -.1), (rr * .5, .2), (rr * .3, .2), (rr * .3, .02)], BRONZE_D, (x, deck, z), 8)
        for t, last in ((1.9, 5), (3.35, 3)):                 # yokes behind the pipes
            if lod == 2:
                continue
            pts = [Vector((s * .2, deck + t, zs - .1))]
            for i in range(last + 1):
                b, ax, rr = feet[s, i]
                pts.append(b + ax * t * (1 - .035 * i) + Vector((0, 0, -rr - .03)))
            pts.append(pts[-1] + (pts[-1] - pts[-2]) * .55)
            p.sweep(pts, [(-.05, -.1), (.05, -.1), (.05, .1), (-.05, .1)], BRONZE_D, keep=True)
    # fallen pipe over the steps
    organ_pipe(p, (-1.9, 1.33, 2.35), (-.55, -.42, 1.3), .29, 2.75, 97, BRONZE, True, (.4, 1, .3), foot=False)
    # shells: two giant horns on drums, three fans at the foot of the chest
    for s in (-1, 1):
        x, z = s * 4.05, 1.15
        p.lathe([(.86, -.1), (.86, .16), (.68, .26), (.62, .62), (.76, .74), (.76, .9)], STONE_L, (x, top, z), 8, keep=True)
        ammonite(p, trs((x, top + 2.1, z + .05), (0, s * -14, 0)), .98, 5 + s, turns=2.4)
    for i, a in enumerate((-22, 0, 22)):
        x, z = arc(R - 1.02, a)
        q = Vector((-math.sin(math.radians(a)), 0, math.cos(math.radians(a))))
        rr = .95 if a == 0 else .74
        S = frame((x, top + rr * .19, z), UP.cross(q), UP, q) @ trs((0, 0, rr * .32), (-14, 0, 0))
        if lod < 2:
            scallop(p, S, rr, i)
        if lod == 0:
            p.lathe([(rr * .1, -.1), (rr * .17, .03), (rr * .12, .11), (0, .15)], "glow_amber" if a == 0 else BRONZE, (0, rr * .52, -rr * .15), 9, m=S, axis=(0, 0, 1))
    # tide bowl in front of the chest
    p.lathe([(.55, -.1), (.55, .12), (.34, .3), (.42, .5), (.98, .74), (1.02, .9), (.9, .92), (.62, .72), (0, .66)] if lod < 2 else [(.5, -.1), (.4, .4), (1.0, .85), (0, .8)],
            STONE_L, (0, top, .55), 14, keep=True)
    if lod == 0:
        p.lathe([(.93, .78), (1.07, .78), (1.07, .87), (.93, .87)], BRONZE, (0, top, .55), 14, closed=True)
    # three water levels, on the stele and along the chest
    if lod == 0:
        for fr, w in edges_of(front + [arc(R + .8, 0)])[:n]:
            K.water_lines(m, fr, -w / 2 + .03, w / 2 - .03, top + .6, 0.0, .145, .025, .55, .05, band=False)
    grow_organ(p)
    dais = m.col()
    lo, hi = tiers[0], shrink(tiers[3], -.02)
    dais.loft([[(x, yy, z) for x, z in reversed(o)] for o, yy in ((lo, DEEP), (lo, 0.02), (hi, top))], STONE)
    c = m.col()
    for i in range(4):
        a0, a1 = -HALF + 2 * HALF * i / 4, -HALF + 2 * HALF * (i + 1) / 4
        c.add(K.geo_prism([arc(R - .95, a0), arc(R - .95, a1), arc(R + .9, a1), arc(R + .9, a0)], top - .2, deck), STONE, frame((0, 0, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0)))
    m.col_box((0, 5.6, zs), (1.15, 5.9, 1.0))
    c = m.col()
    for (s, i), (b, ax, rr) in feet.items():
        h = highs[i] * (.62 if (s, i) in ((1, 3), (-1, 5)) else 1)
        c.add(K.geo_lathe([(rr, .1), (rr, h)], 6), STONE, around(b, ax))
    for s in (-1, 1):
        c = m.col_box((s * 4.05, top + .4, 1.15), (1.5, 1.0, 1.5))
        m.col_box((s * 4.05, top + 1.9, 1.05), (.8, 2.0, 1.9), into=c)
    m.col_box((0, top + .4, .55), (1.5, 1.0, 1.5))


def grow_organ(p):
    g = Grow(p)
    D, F = (0, -1, 0), (0, 0, -1)
    for i, (x, z, sx, sz, h) in enumerate(((-6.0, 4.05, 1.0, .8, .55), (5.9, 3.9, 1.1, .9, .62), (6.0, -3.9, 1.0, .9, .7), (-5.9, -3.9, 1.1, .9, .6))):
        drift(g, (x, 0, z), (sx, h, sz), 60 + i, footing=True)
    for i, (x, z, sx, sz, h) in enumerate(((3.6, -.35, .7, .5, .3), (-3.5, -.3, .8, .5, .34), (-4.6, 2.6, .6, .5, .28), (2.6, 3.0, .7, .45, .26), (0, -3.42, 1.2, .3, .35))):
        drift(g, (x, 1.0, z), (sx, h, sz), 70 + i)
    dress(g, "organ", [
        # reefs on the steps
        ("reef", 1.0, (-5.6, 3, 2.7), D), ("reef", .85, (5.85, 3, 2.2), D), ("reef", .9, (5.7, 3, -2.9), D), ("reef", .95, (-5.75, 3, -2.7), D),
        ("table", 1.1, (-6.25, 3, .6), D, "sbb_orange"), ("knob", .9, (-6.35, 3, -.7), D, "sbb_teal"), ("sponge", .9, (6.3, 3, .2), D, "sbb_orange"),
        ("antler", 1.0, (4.4, 3, 3.75), D, "sbb_teal"), ("barnacles", .9, (3.4, 3, 4.3), D), ("knob", .7, (1.9, 3, 4.6), D, "sbb_rose"), ("knob", .45, (1.3, 3, 4.2), D, "sbb_orange"),
        ("sponge", .75, (-4.0, 3, 4.1), D, "sbb_rose"), ("barnacles", .8, (-.4, 3, 4.0), D), ("knob", .55, (-3.4, 3, 3.5), D, "sbb_violet"), ("grass", .8, (-.9, 3, 4.6), D),
        ("fan", 1.3, (-.6, 3, -3.95), D, "sbb_violet"), ("knob", .8, (.9, 3, -4.1), D, "sbb_teal"), ("antler", 1.0, (2.6, 3, -3.9), D, "sbb_rose"), ("sponge", .8, (-2.4, 3, -4.0), D, "sbb_orange"),
        # on the floor, the chest and its cover
        ("antler", .8, (-5.0, 2.4, .45), D, "sbb_orange"), ("knob", .5, (-4.95, 2.4, 1.2), D, "sbb_rose"), ("table", .7, (5.0, 2.4, .6), D, "sbb_teal"), ("grass", .8, (3.1, 2.4, 1.7), D),
        ("antler", .75, (-1.5, 3.4, -1.45), D, "sbb_rose"), ("knob", .55, (3.35, 3.4, -.85), D, "sbb_orange"), ("sponge", .55, (4.75, 3.4, .1), D, "sbb_violet"), ("knob", .5, (-2.55, 3.4, -1.2), D, "sbb_teal"),
        ("barnacles", .8, (2.0, 2.2, 5), F), ("barnacles", .8, (-3.4, 2.2, 5), F), ("weed", 1.0, (3.4, 2.65, 5), F), ("weed", .9, (-1.1, 2.65, 5), F),
        ("weed", 1.1, (-4.6, 2.65, 5), F), ("weed", 1.2, (1.6, 2.65, -9), (0, 0, 1)), ("weed", 1.3, (-2.6, 2.65, -9), (0, 0, 1)), ("table", .9, (2.6, 1.9, -9), (0, 0, 1), "sbb_rose"),
        ("table", 1.0, (-1.2, 1.7, -9), (0, 0, 1), "sbb_orange"), ("knob", .8, (.6, 1.9, -9), (0, 0, 1), "sbb_violet"), ("table", .8, (-3.3, 2.0, -9), (0, 0, 1), "sbb_teal"),
        # on the stele and high in the pipes
        ("table", .75, (.1, 6.0, 5), F, "sbb_orange"), ("knob", .5, (-.25, 4.4, 5), F, "sbb_rose"), ("weed", 1.3, (0, 7.3, 5), F), ("barnacles", .7, (.1, 5.1, 5), F), ("knob", .35, (.2, 4.0, 5), F, "sbb_violet"),
        ("table", .8, (0, 6.7, -9), (0, 0, 1), "sbb_violet"), ("weed", 1.5, (.1, 8.0, -9), (0, 0, 1)), ("knob", .6, (0, 5.0, -9), (0, 0, 1), "sbb_orange"),
        ("knob", .45, (1.55, 5.1, 5), F, "sbb_violet"), ("table", .6, (-2.75, 5.6, 5), F, "sbb_cream"), ("barnacles", .6, (-1.5, 6.4, 5), F), ("barnacles", .6, (2.6, 4.7, 5), F),
        ("table", .65, (4.6, 4.4, 5), F, "sbb_orange"), ("knob", .4, (-4.2, 4.3, 5), F, "sbb_teal"), ("weed", 1.0, (-3.6, 6.2, 5), F), ("weed", 1.0, (2.5, 7.0, 5), F),
        ("barnacles", .6, (-4.05, 9, .7), D), ("knob", .35, (4.05, 9, .8), D, "sbb_orange")])
    print("[staedte]   growth: %d bodies, %d without a clean place" % (len(g.trees) - 1, g.lost))


# ------------------------------------------------------------------ sunken gate
def glyph(m, M, kind, w, h, z, line):
    """Sign of the old script as flat glowing strips in the xy plane of M, w x h round the origin."""
    count = [0]

    def bar(x0, y0, x1, y1, t=.05):
        zz = z + .004 * (count[0] % 4)                         # strokes that cross never lie in one plane
        count[0] += 1
        a, b = Vector((x0 * w, y0 * h, zz)), Vector((x1 * w, y1 * h, zz))
        d = (b - a).normalized()
        n = Vector((-d.y, d.x, 0)) * t / 2
        m.lines.add(([a - n, b - n, b + n, a + n], [(0, 1, 2, 3)]), "glow_lines", M, solid=False, keep=True, line=line)
    if kind == 0:                                              # three waves
        for y in (-.32, 0, .32):
            bar(-.42, y - .08, -.02, y + .08)
            bar(.02, y + .08, .42, y - .08)
    elif kind == 1:                                            # sun over the horizon
        bar(-.42, -.3, .42, -.3)
        for a in (30, 90, 150):
            c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
            bar(c * .16, -.12 + s * .16, c * .42, -.12 + s * .5)
    elif kind == 2:                                            # house of the tide: nested gates
        for k in (.42, .18):
            bar(-k, -.42, -k, k - .05)
            bar(k, -.42, k, k - .05)
            bar(-k, k, k, k)
    elif kind == 3:                                            # fish
        bar(-.42, -.02, 0, .32)
        bar(.02, .32, .42, -.3)
        bar(-.42, -.08, 0, -.4)
        bar(.02, -.4, .42, .2)
    elif kind == 4:                                            # tide mark with three notches
        bar(0, -.45, 0, .45)
        for y in (-.3, 0, .3):
            bar(.09, y, .42 - abs(y) * .5, y)
            bar(-.09, y, -.42 + abs(y) * .5, y)
    else:                                                      # star, broken circle
        for a in range(0, 360, 60):
            c, s = math.cos(math.radians(a + 30)), math.sin(math.radians(a + 30))
            c2, s2 = math.cos(math.radians(a + 78)), math.sin(math.radians(a + 78))
            bar(c * .42, s * .42, c2 * .42, s2 * .42)
        bar(-.1, 0, .1, 0, .1)


def ring_stone(p, c, sec, a0, a1, steps, color, tint, M=None, groove=None, keep=True):
    """Voussoir of a standing ring round c = (x, y): cross-section (radius, z), from angle a0 to a1 (0 = up, 90 = +x).
    groove = numbers of section edges painted dark."""
    k, rings = len(sec), []
    for i in range(steps + 1):
        a = math.radians(a0 + (a1 - a0) * i / steps)
        rings += [(c[0] + r * math.sin(a), c[1] + r * math.cos(a), z) for r, z in sec]
    f, cols = [], []
    for i in range(steps):
        for j in range(k):
            f.append((i * k + j, i * k + (j + 1) % k, (i + 1) * k + (j + 1) % k, (i + 1) * k + j))
            cols.append(STONE_DEEP if groove and j in groove else color)
    turn = 1 if k == 16 else 0                                 # ends: strips between a point and its mirror image, the outline is not convex
    pair = lambda i: (2 * turn - 1 - i) % k
    ends = [(pair(i), pair(i + 1), i + 1, i) for i in range(turn, turn + k // 2 - 1)]
    f += ends + [tuple(steps * k + q for q in e[::-1]) for e in ends]
    return p.add((rings, f), cols + [STONE_D] * (2 * len(ends)), M, tint, None, keep)


def obelisk(m, x, z, half, top, h, seed, turn=0.0, cut=None):
    """Four-sided needle in drums; cut = height where it is snapped (sloping break). Stands on its own footing."""
    p, lod, r = m.main, cur_lod(), rng("obelisk", seed)
    M = trs((x, 0, z), (0, turn, 0))
    w = lambda y: half + (top - half) * y / h
    q = half + .31
    p.box((0, (DEEP + .3) / 2, 0), (2 * q, .3 - DEEP, 2 * q), STONE_D, m=M, ch=.05, keep=True)
    if lod == 0:                                               # rough courses of the footing, where the ground lies lower
        for i in range(4):
            F = M @ trs((0, 0, 0), (0, 90 * i, 0)) @ trs((0, 0, q))
            for j, (y0, y1) in enumerate(((-2.3, -1.55), (-1.55, -.75), (-.75, -.02))):
                c = r.uniform(-.35, .35) * q
                for a, b in ((-q + .06, c), (c, q - .06)):
                    K._pillow(p, F, a, b, y0, y1, r.uniform(.03, .08), STONE if r.random() < .4 else STONE_D, r.uniform(.9, 1.08), .07, r)
    p.box((0, .5, 0), (half * 2 + .34, .5, half * 2 + .34), STONE_L, m=M, ch=.07, keep=True)
    y, i, end = .7, 0, cut or h
    while y < end - .01:
        n = min(end, y + (r.uniform(.95, 1.35) if lod == 0 else 99))
        if end - n < 1.0:
            n = end
        a, b, g, e = w(y), w(n), .012 if lod == 0 else 0, .035 if lod == 0 else 0
        sq = lambda s, yy, tilt=0: [(s * u, yy + tilt * (u * .5 + v * .35) * s, s * v) for u, v in ((-1, 1), (-1, -1), (1, -1), (1, 1))]
        last = cut and n == end
        p.loft(([sq(a - e, y + g), sq(a, y + g + e)] + ([sq(w((y + n) / 2), (y + n) / 2)] if i == 0 else []) if lod == 0 else [sq(a, y)]) + ([sq(b, n - .25, .7), sq(b * .72, n + .1, .9)] if last else [sq(b, n - g - e), sq(b - e, n - g)] if lod == 0 else [sq(b, n)]),
               STONE_L if i % 3 == 1 else STONE, M, r.uniform(.93, 1.06), keep=True)
        if lod == 0 and i == 0:
            p.loft([sq(b - .05, n - .1), sq(b + .05, n - .07), sq(b + .05, n + .07), sq(b - .05, n + .1)], BRONZE, M, keep=True)
        y, i = n, i + 1
    if lod == 0:
        p.box((0, (end + .3) / 2, 0), (w(end) * 1.5, end - .9, w(end) * 1.5), STONE_DEEP, m=M, keep=True)
        lean_ = math.degrees(math.atan((half - top) / h))
        for i, y in enumerate(q for q in (2.55, 3.35, 4.15, 4.95, 5.75) if q < end - .6):
            for side in (0, 180):
                glyph(m, M @ trs((0, 0, 0), (0, side, 0)) @ trs((0, y, w(y)), (-lean_, 0, 0)), (i * 2 + seed + side // 180) % 6, .56, .46, .02, i * .25 if i % 2 == 0 and i < 5 else .5)


@model("Sea_SunkenGate", size=(18, 8.6), height=16, bury=6.4, site=False, budget=40000, moss=.12, sediment=.6)
def sunken_gate(m):
    """Sun gate: a ring of single stones with a band of glowing signs on a stepped plinth; rays on its crown, a broken needle at each side."""
    p, lod = m.main, cur_lod()
    FL, RO, RI = 2.1, 7.2, 5.35
    CY = FL + 4.85
    C = (0.0, CY)
    # plinth: footing, two courses, top slabs; shoulders that hold the ring
    base = outline_rect(4.9, 1.75)
    if lod == 0:
        K.foundation(p, shrink(outline_rect(5.6, 2.1), .1), 0, grow=.1, seed=8)
    tier(p, outline_rect(5.6, 2.1), 0, .42, .5, 11, DEEP)
    if lod == 0:
        tier(p, base, .42, 1.25, .6, 12, piece=1.25, color=STONE)
        tier(p, shrink(base, .04), 1.25, FL, .7, 13, piece=1.5, color=STONE_L)
        K.floor_slabs(p, -3.0, 3.0, -.98, .98, FL + .004, 1.1, .1, STONE, STONE_L, seed=6)
    else:
        p.plate(base, -1.0, FL + .02, STONE, keep=True)
    # ring: core, then 26 stones; one has fallen out and shows the bronze heart
    n = 26
    sec = [(RI, .62), (RI, -.62), (RI + .12, -.74), (RI + .42, -.74), (RI + .47, -.6), (RI + 1.13, -.6), (RI + 1.18, -.8), (RO - .14, -.8), (RO, -.66), (RO, .66),
           (RO - .14, .8), (RI + 1.18, .8), (RI + 1.13, .6), (RI + .47, .6), (RI + .42, .74), (RI + .12, .74)]
    core = [(RI + .1, -.5), (RO - .12, -.5), (RO - .12, .5), (RI + .1, .5)]
    r, missing = rng("ring"), 21
    if lod == 0:
        ring_stone(p, C, core, 0, 359.0, 52, BRONZE_D, 1.0)
        for i in range(n):
            if i == missing:
                continue
            a0, a1, dr = 360 * i / n, 360 * (i + 1) / n, r.uniform(-.03, .03)
            s = [(q + (dr if q > RI + 1 else dr * .3), z * (1 + dr * .4)) for q, z in sec]
            ring_stone(p, C, s, a0 + .11, a1 - .11, 2, STONE_L if i % 2 else STONE, r.uniform(.93, 1.07), groove=(4, 12))
            if i % 2 == 0 and CY + 6.8 * math.cos(math.radians((a0 + a1) / 2)) > FL + .6:
                F = trs((0, CY, 0), (0, 0, -(a0 + a1) / 2))
                for z in (-1, 1):                              # boss on the rim
                    p.lathe([(.17, -.05), (.17, .03), (.12, .08), (0, .13)], STONE_L, (0, RO - .39, z * .8), 7, m=F, axis=(0, 0, z), keep=True)
        for q in (.43, 1.09):                                  # bronze inlays along the band of signs
            for z in (-1, 1):
                zs = sorted((z * .56, z * .645))
                ring_stone(p, C, [(RI + q, zs[0]), (RI + q + .085, zs[0]), (RI + q + .085, zs[1]), (RI + q, zs[1])], 360 * (missing + 1) / n - 360.6, 122, 26, BRONZE, 1.0)
                ring_stone(p, C, [(RI + q, zs[0]), (RI + q + .085, zs[0]), (RI + q + .085, zs[1]), (RI + q, zs[1])], -122, 360 * missing / n - 359.4, 8, BRONZE, 1.0)
    else:
        far = [(RI, -.7), (RI + .47, -.7), (RI + .5, -.6), (RI + 1.13, -.6), (RI + 1.16, -.78), (RO, -.78), (RO, .78), (RI + 1.16, .78), (RI + 1.13, .6), (RI + .5, .6), (RI + .47, .7), (RI, .7)]
        ring_stone(p, C, far, 360 * (missing + 1) / n, 360 * (missing + n) / n, 25 if lod == 1 else 18, STONE, 1.0, groove=(2, 8))
        ring_stone(p, C, core, 360 * missing / n - 4, 360 * (missing + 1) / n + 4, 2, BRONZE_D, 1.0)
    # signs: one on every stone, both sides; they light from the ground up (line index by height)
    if lod == 0:
        for i in range(n):
            a = 360 * (i + .5) / n
            y = CY + 6.2 * math.cos(math.radians(a))
            if i == missing or y < FL + .4:
                continue
            for s in (0, 180):
                F = trs((0, CY, 0), (0, s, 0)) @ trs((0, 0, 0), (0, 0, -a)) @ trs((0, RI + .8, 0))
                glyph(m, F, (i * 5 + (s > 0) * 2) % 6, .74, .5, .632, 0 if y < 5 else .5 if y < 10 else 1.0)
    # bronze clamps over every other joint, with a stud; two are lost
    if lod < 2:
        for i in range(0, n, 2):
            a = 360 * i / n
            if CY + RO * math.cos(math.radians(a)) < FL + .8 or i in (6, 22):
                continue
            F = trs((0, CY, 0), (0, 0, -a))
            for s in (-1, 1):
                p.box((0, RO - .36, s * .84), (.3, .56, .14), BRONZE, m=F, ch=.04, keep=lod == 0)
                if lod == 0:
                    p.lathe([(.09, -.03), (.1, .04), (.05, .09), (0, .1)], BRONZE_D, (0, RO - .36, s * .905), 7, m=F, axis=(0, 0, s))
            p.box((0, RO + .02, 0), (.3, .2, 1.4), BRONZE, m=F, ch=.04, keep=lod == 0)
    # crown: rays of a sun; some snapped
    for k, (a, ln, snapped) in enumerate(((0, 1.72, 0), (27.7, 1.35, 0), (-27.7, 1.35, 0), (55.4, 1.05, 1), (-55.4, 1.15, 0))):
        F = trs((0, CY, 0), (0, 0, -a))
        w, b = (.62, .5) if k == 0 else (.46, .4)
        y0, y1 = RO - .12, RO + ln * (.5 if snapped else 1)
        t = .55 if snapped else .12
        q = lambda s, y, tilt=0: [(s * w * u, y + tilt * u, s * b * v) for u, v in ((-1, 1), (-1, -1), (1, -1), (1, 1))]
        p.loft([q(1.25, y0), q(1.25, RO + .16), q(1.0, RO + .3), q(t, y1, .16 if snapped else 0)], STONE_L, F, 1.0, keep=True)
        if lod == 0 and not snapped:
            p.loft([q(.72, RO + .5), q(.98, RO + .53), q(.92, RO + .68), q(.66, RO + .71)], BRONZE, F, keep=True)
    K.sun_sign(p, trs((0, CY + RO - .42, .98)), .62, waves=False, glow=p)
    K.sun_sign(p, trs((0, CY + RO - .42, -.98), (0, 180, 0)), .62, waves=False, glow=p)
    for s in (-1, 1):
        p.lathe([(.2, -.1), (.2, .22)], BRONZE_D, (0, CY + RO - .42, s * .75), 8, axis=(0, 0, s), keep=True)
    # shoulders
    for s in (-1, 1):
        for i, (x0, x1, y1, zz) in enumerate(((3.55, 5.35, 2.84, 1.42), (4.35, 6.0, 4.1, 1.22))):
            x0, x1 = (x0, x1) if s > 0 else (-x1, -x0)
            box = [(x0, zz), (x1, zz), (x1, -zz), (x0, -zz)]
            if lod == 0:
                ys = [FL - .22, y1] if i == 0 else [-.5, .55, 1.3, 2.05, 2.75, 3.45, y1]
                for j, (a, b) in enumerate(zip(ys, ys[1:])):
                    kerb(p, shrink(box, .02 * (j % 2)), a + .006, b - .006, .45, 80 + s + 7 * j, 1.0 if j % 2 else 1.35, STONE if i else STONE_L, jitter=0)
                p.plate(shrink(box, .075), DEEP if i else FL - .1, y1 - .05, STONE_D, keep=True)
            else:
                p.box(((x0 + x1) / 2, (y1 + (DEEP if i else FL - .1)) / 2, 0), (x1 - x0, y1 - (DEEP if i else FL - .1), zz * 2), STONE if i else STONE_L, ch=.1, keep=True)
        x0, x1 = (4.26, 6.09) if s > 0 else (-6.09, -4.26)
        p.box(((x0 + x1) / 2, 4.14, 0), (x1 - x0, .26, 2.62), STONE_L, ch=.07, keep=True)
    # stairs on both sides, cheek walls with bronze bowls
    run, width = 2.25, 4.3
    for s in (1, -1):
        F = wall_frame((0, 0, s * (1.72 + run)), (0, 0, s))
        K.stairs(p, F, width, FL, run, .235, seed=4 + s, solid_to=DEEP)
        for t in (-1, 1):
            x = t * 2.46
            for j, (z0, z1, y1) in enumerate(((1.52, 2.75, FL + .32), (2.6, 3.62, 1.55), (3.5, 4.24, .8))):
                e = .012 * j
                p.box((x, (y1 + DEEP) / 2 + .0, s * (z0 + z1) / 2), (.68 - e, y1 - DEEP, z1 - z0), STONE if j == 1 else STONE_L, ch=.06, keep=True)
            p.lathe([(.16, -.06), (.12, .1), (.34, .34), (.36, .42), (.29, .42), (.1, .2), (0, .18)] if lod == 0 else [(.14, -.06), (.36, .42), (0, .3)], BRONZE, (x, .8, s * 3.87), 10)
    # needles
    obelisk(m, 7.85, 1.45, .74, .34, 9.6, 1, 8, 7.4)
    obelisk(m, -7.75, 1.3, .74, .34, 9.6, 2, -11, 3.7)
    # its upper half lies in front, tip half buried
    T = around((-5.05, .42, 3.68), (-1, -.055, -.06), (0, 0, 1))
    sq = lambda w, y, k=0: [(w * u, y + k * u, w * v) for u, v in ((-1, 1), (-1, -1), (1, -1), (1, 1))]
    p.loft([sq(.53, -.1, -.22), sq(.5, .9), sq(.36, 3.0), sq(.02, 3.55)], STONE_L, T, keep=True)
    if lod == 0:
        p.loft([sq(.4, .95), sq(.56, .98), sq(.55, 1.15), sq(.4, 1.18)], BRONZE, T, keep=True)
    bed(p, -6.55, 3.62, 2.1, .72, 1)
    # the stone that fell out of the ring
    S = trs((4.5, .55, 3.08), (-74, 28, 0)) @ trs((0, -(RI + .95), 0))
    if lod == 0:
        glyph(m, S @ trs((0, RI + .8, 0)), 1, .74, .5, .632, 0)
    a = 180 / n
    ring_stone(p, (0, 0), sec, -a + .11, a - .11, 2, STONE, 1.03, S, (4, 12))
    bed(p, 4.5, 3.1, 1.5, 1.15, 2)
    grow_gate(p)
    # collision: plinth, ring (opening stays free), ramps, shoulders, needles
    m.col_box((0, (FL + DEEP) / 2, 0), (9.8, FL - DEEP, 3.5))
    c = m.col()
    for i in range(n):
        a0, a1 = 360 * i / n, 360 * (i + 1) / n
        if CY + RO * math.cos(math.radians((a0 + a1) / 2)) > FL - .4:
            ring_stone(c, C, [(RI, -.74), (RO, -.74), (RO, .74), (RI, .74)], a0, a1, 1, STONE, 1.0)
    for s in (1, -1):
        K.stair_collider(m, wall_frame((0, 0, s * (1.72 + run)), (0, 0, s)), width, FL, run)
    c = m.col()
    for s in (-1, 1):
        for x0, x1, y1, zz in ((3.55, 5.35, 2.84, 1.42), (4.35, 6.0, 4.25, 1.25)):
            m.col_box((s * (x0 + x1) / 2, y1 / 2, 0), (x1 - x0, y1, zz * 2), into=c)
    c2 = m.col()
    for s in (1, -1):
        for t in (-1, 1):
            for z0, z1, y1 in ((1.52, 2.75, FL + .32), (2.6, 3.62, 1.55), (3.5, 4.24, .8)):
                m.col_box((t * 2.46, (y1 - .5) / 2, s * (z0 + z1) / 2), (.68, y1 + .5, z1 - z0), into=c2)
    c2.loft([sq(.5, 0), sq(.36, 3.0)], STONE, T)
    m.col_box((4.45, .6, 3.08), (1.6, 1.3, 1.5), (0, 30, 0), into=c2)
    for x, z, h, t in ((7.85, 1.45, 7.2, 8), (-7.75, 1.3, 3.5, -11)):
        m.col_box((x, h / 2, z), (1.45, h, 1.45), (0, t, 0))


def grow_gate(p):
    g = Grow(p)
    D, F, B = (0, -1, 0), (0, 0, -1), (0, 0, 1)
    for i, (x, z, sx, sz, h) in enumerate(((-3.1, 3.7, .9, .55, .5), (6.9, 2.9, 1.0, .8, .55), (-6.9, -.6, 1.1, .8, .5), (6.6, -.9, 1.1, .8, .6), (-3.4, -3.3, 1.0, .7, .5), (3.5, -3.4, .9, .7, .45))):
        drift(g, (x, 0, z), (sx, h, sz), 160 + i, footing=True)
    CY = 6.95

    def rim(a, s=0, far=11, r=6.9):                          # ray on the ring: s = 0 from outside inwards, +-1 on the front / back face
        q = Vector((math.sin(math.radians(a)), math.cos(math.radians(a)), 0))
        c = Vector((0, CY, 0))
        return ((c + q * far + Vector((0, 0, .25 * ((a * 7) % 3 - 1))), -q) if s == 0 else (c + q * r + Vector((0, 0, s * 4)), Vector((0, 0, -s))))

    def inside(a, z=0.0):
        q = Vector((math.sin(math.radians(a)), math.cos(math.radians(a)), 0))
        return Vector((0, CY, z)), q
    dress(g, "gate", [
        ("reef", 1.0, (-5.05, 3, -1.93), D), ("reef", .9, (5.1, 3, 1.92), D), ("reef", 1.0, (6.9, 1.5, 2.9), D), ("reef", 1.0, (-7.0, 1.5, -.6), D), ("reef", .9, (6.6, 1.5, -.9), D),
        ("table", 1.2, rim(62)[0], rim(62)[1], "sbb_orange"), ("antler", 1.3, rim(47)[0], rim(47)[1], "sbb_rose"), ("knob", 1.1, rim(74)[0], rim(74)[1], "sbb_teal"), ("fan", 1.5, rim(-42)[0], rim(-42)[1], "sbb_violet"),
        ("table", 1.3, rim(-78)[0], rim(-78)[1], "sbb_rose"), ("sponge", 1.1, rim(-66)[0], rim(-66)[1], "sbb_orange"), ("knob", .9, rim(-14)[0], rim(-14)[1], "sbb_cream"), ("antler", 1.0, rim(15)[0], rim(15)[1], "sbb_teal"),
        ("table", 1.1, rim(93)[0], rim(93)[1], "sbb_violet"), ("knob", .9, rim(-95)[0], rim(-95)[1], "sbb_orange"), ("sponge", .9, rim(37)[0], rim(37)[1], "sbb_violet"),
        ("table", .9, *rim(83, 1), "sbb_rose"), ("knob", .7, *rim(100, 1), "sbb_orange"), ("table", 1.0, *rim(-84, 1), "sbb_teal"), ("knob", .6, *rim(-104, 1), "sbb_violet"), ("barnacles", .9, *rim(66, 1)),
        ("barnacles", .9, *rim(-55, 1)), ("knob", .5, *rim(-40, 1), "sbb_rose"), ("knob", .5, *rim(38, 1, 11, 5.55), "sbb_teal"), ("table", 1.0, *rim(70, -1), "sbb_orange"), ("table", .9, *rim(-70, -1), "sbb_violet"),
        ("knob", .8, *rim(105, -1), "sbb_rose"), ("barnacles", 1.0, *rim(-100, -1)), ("knob", .6, *rim(-35, -1), "sbb_teal"), ("barnacles", .9, *rim(30, -1)),
        *[("weed", ln, *inside(a, z)) for a, z, ln in ((-38, .3, 1.7), (-26, -.2, 2.3), (-15, .25, 1.6), (-5, -.3, 2.6), (8, .2, 1.8), (19, -.15, 2.2), (31, .3, 1.5), (43, -.1, 1.9))],
        ("knob", .7, *inside(76, .1), "sbb_orange"), ("table", .8, *inside(-81, 0), "sbb_cream"), ("barnacles", .8, *inside(-62, .1)), ("barnacles", .8, *inside(58, -.2)),
        ("antler", .8, (5.1, 9, -.9), D, "sbb_orange"), ("knob", .7, (-3.95, 3.4, 1.0), D, "sbb_teal"), ("sponge", .7, (4.0, 3.4, 1.05), D, "sbb_rose"), ("antler", .8, (-5.7, 4.8, .7), D, "sbb_cream"), ("fan", .9, (5.7, 4.8, .6), D, "sbb_violet"),
        ("weed", 1.3, (4.7, 4.05, 5), F), ("weed", 1.3, (-5.3, 4.05, 5), F), ("weed", 1.2, (-4.9, 4.05, -5), B), ("weed", 1.0, (3.9, 2.9, 5), F), ("weed", 1.0, (5.2, 4.05, -5), B),
        ("table", 1.0, (7.85, 4.6, 6), F, "sbb_orange"), ("knob", .6, (7.7, 3.3, 6), F, "sbb_rose"), ("barnacles", .8, (7.95, 2.5, 6), F), ("weed", 1.4, (7.8, 6.6, 6), F), ("table", .8, (12, 5.4, 1.55), (-1, 0, 0), "sbb_teal"), ("knob", .5, (12, 3.0, 1.4), (-1, 0, 0), "sbb_violet"),
        ("antler", .9, (-7.75, 9, 1.3), D, "sbb_rose"), ("knob", .7, (-7.6, 2.0, 6), F, "sbb_orange"), ("table", .8, (-12, 2.6, 1.3), (1, 0, 0), "sbb_violet"), ("barnacles", .8, (-7.8, 2.9, 6), F),
        ("sponge", .8, (-6.6, 3, 3.6), D, "sbb_teal"), ("knob", .5, (-5.9, 3, 3.65), D, "sbb_rose"), ("barnacles", .8, (4.4, 3, 3.1), D), ("knob", .5, (4.6, 3, 2.75), D, "sbb_violet"),
        ("knob", .4, (1.7, 5, 3.2), D, "sbb_orange"), ("barnacles", .7, (-1.6, 5, 2.6), D), ("grass", .7, (-1.8, 5, 3.4), D), ("knob", .45, (-1.7, 5, -3.1), D, "sbb_rose"), ("grass", .8, (1.7, 5, -2.7), D), ("sponge", .6, (2.0, 2.9, .75), D, "sbb_violet"),
        ("grass", .9, (5.3, 2, -1.95), D), ("grass", .8, (-5.35, 2, 1.95), D)])
    print("[staedte]   growth: %d bodies, %d without a clean place" % (len(g.trees) - 1, g.lost))


# ------------------------------------------------------------------ probe wreck
class Hull:
    """Skin of the probe: a round body along local x with radius r(x); local y up. at(x, angle, off): angle 0 = top, 90 = +z."""

    def __init__(self, m, radius):
        self.m, self.radius = m, radius

    def at(self, x, a, off=0.0):
        q = self.radius(x) + off
        w = math.radians(a)
        return self.m @ Vector((x, q * math.cos(w), q * math.sin(w)))

    def out(self, x, a):
        w, slope = math.radians(a), (self.radius(x + .05) - self.radius(x - .05)) / .1
        return (self.m.to_3x3() @ Vector((-slope, math.cos(w), math.sin(w)))).normalized()


def skin(p, H, xs, n, gone, thick, seed, mark, inner="sbb_hull_dark"):
    """Closed shell of the hull over the rows xs and n columns; gone(x, angle) = torn away. Far away the skin itself carries the
    colours of the armour plates; mark = (from, to) of the row in the signal colour."""
    def color(i, k):
        x, a = (xs[i] + xs[i + 1]) / 2, 360 * (k + .5) / n % 180
        return "sbb_hull_worn" if cur_lod() == 0 else "sbb_mark" if mark[0] < x < mark[1] and 45 < a < 135 else "sbb_hull_worn" if (i * 5 + k * 3) % 4 == 0 else "sbb_hull"
    r = rng("skin", seed)
    rows = len(xs) - 1
    here = {(i, k): not gone((xs[i] + xs[i + 1]) / 2, 360 * (k + .5) / n) for i in range(rows) for k in range(n)}
    for _ in range(3):                                         # plates that touch only at a corner get a neighbour
        for i in range(rows - 1):
            for k in range(n):
                k2 = (k + 1) % n
                if here[i, k] == here[i + 1, k2] != here[i, k2] == here[i + 1, k]:
                    here[i, k] = here[i, k2] = here[i + 1, k] = here[i + 1, k2] = True
    K.shell_grid(p, rows, n, here, lambda i, k, up: H.at(xs[i], 360 * k / n, 0 if up else -thick), color, inner,
                 {(i, k): r.uniform(.92, 1.06) for i in range(rows) for k in range(n)}, True)
    return here


def hull_plate(p, H, x0, x1, a0, a1, color, tint, lift=.045, sink=.05, gap=.03, steps=2, lifted=0.0):
    """Single armour plate on the skin with bevelled rims. lifted: one end stands off, torn loose."""
    ga = math.degrees(gap / H.radius((x0 + x1) / 2))
    x0, x1, a0, a1 = x0 + gap, x1 - gap, a0 + ga, a1 - ga
    be, bx = ga * 1.2, gap * 1.2
    ang = [a0 + (a1 - a0) * i / steps for i in range(steps + 1)]

    def ring(da, dx, off):
        return [H.at(x0 + dx, min(max(a, a0 + da), a1 - da), off) for a in ang] + [H.at(x1 - dx, min(max(a, a0 + da), a1 - da), off + lifted) for a in ang[::-1]]
    rings = [ring(0, 0, -sink), ring(0, 0, lift * .55), ring(be, bx, lift)]
    k = len(rings[0])
    v, f, e = [q for g in rings for q in g], [], []
    for i in range(2):
        f += [(i * k + j, i * k + (j + 1) % k, (i + 1) * k + (j + 1) % k, (i + 1) * k + j) for j in range(k)]
        e += [.8 if i else .4] * k
    for i in range(steps):                                     # strips across the plate: no crooked big faces
        for base, rev in ((0, True), (2 * k, False)):
            q = [base + i, base + i + 1, base + k - 2 - i, base + k - 1 - i]
            f.append(q[::-1] if rev else q)
            e.append(.1)
    p.add((v, f), color, None, tint, e, True)


def rivets(p, H, x0, x1, a0, a1, off, nx, na, r=.045):
    for i in range(nx):
        for k in range(na):
            x, a = x0 + (x1 - x0) * i / max(1, nx - 1), a0 + (a1 - a0) * k / max(1, na - 1)
            p.lathe([(r, -.03), (r * .6, .032)], BRONZE_D, H.at(x, a, off), 4, axis=H.out(x, a), keep=True)


def rib(p, H, x, a0, a1, seed, w=.13, d=.24, inside=.17, color="sbb_hull_dark", bend=0.0):
    """Hoop of the frame inside the skin from angle a0 to a1; bend = metres its free ends are pushed along x."""
    n = max(3, int(abs(a1 - a0) / (18, 20, 60)[cur_lod()]))
    rings = []
    for i in range(n + 1):
        t = i / n
        a = a0 + (a1 - a0) * t
        dx = bend * max(0, abs(t - .5) * 2 - .3) ** 2
        rings.append([H.at(x + dx - w / 2, a, -inside - d), H.at(x + dx + w / 2, a, -inside - d), H.at(x + dx + w / 2, a, -inside), H.at(x + dx - w / 2, a, -inside)])
    p.loft(rings, color, None, rng("rib", seed).uniform(.9, 1.1), keep=True)


def furrow(x, z):
    """Height of the ploughed seabed round the wreck."""
    t = max(0.0, 1 - ((x - .5) / 12.9) ** 2)
    side = math.exp(-((abs(z) - 3.7 - .3 * _n(x * .4, 2, 0)) / .75) ** 2)
    bow = math.exp(-((x - 10.9) / 1.3) ** 2) * math.exp(-(z / 3.0) ** 2) * 1.0
    h = side * (.95 + .5 * _n(x * .45, z * .3, 5) + (.35 if x > 3 else 0)) * t ** .6 + bow
    return h - .14 + .07 * _n(x * .9, z * .9, 1)


def tail_gone(x, a):
    """Torn away: the skin of the tail section at x, angle."""
    a %= 360
    if x > 3.1 + .8 * math.sin(math.radians(a * 2 + 40)) + .5 * math.sin(math.radians(a * 5)):
        return True
    return ((x - .1) / 1.35) ** 2 + ((a - 38) / 24) ** 2 < 1 or ((x + 2.6) / .8) ** 2 + ((a - 318) / 17) ** 2 < 1


def bow_gone(x, a):
    """Torn away: the skin of the bow section."""
    a %= 360
    return x < -2.9 + .9 * math.sin(math.radians(a * 3 + 80)) + .4 * math.sin(math.radians(a * 7)) or ((x - .2) / 1.1) ** 2 + ((a - 48) / 20) ** 2 < 1


@model("Sea_ProbeWreck", size=(26, 10), height=7, bury=2.8, site=False, budget=40000, moss=.1, sediment=.5)
def probe_wreck(m):
    """Probe ship older than the coast towns: broken in two on the seabed. Open tail section to walk into, bow ploughed into the ground."""
    p, lod = m.main, cur_lod()
    # ploughed ground: one closed body; its flanks widen downwards to the footing, the seabed round it may lie lower
    nx, nz = ((40, 18), (22, 12), (12, 8))[lod]
    HX, HZ = 12.5, 4.6
    X, Z = [-HX + 2 * HX * i / nx for i in range(nx + 1)], [-HZ + 2 * HZ * k / nz for k in range(nz + 1)]

    def ground(x, z):
        e = min(1.0, (HX - abs(x)) / 1.5, (HZ - abs(z)) / .7)
        y = furrow(x, z)
        if x < 9 and abs(z) < 2.35:
            y = .13 - .09 * abs(_n(x * .7, z * .9, 0))              # floor of the furrow, under the deck and in the gap
        return -.16 + (y + .16) * max(0.0, e)
    v, f, c, tints = [], [], [], []
    for x in X:
        for z in Z:
            j = 0 if x in (X[0], X[-1]) or z in (Z[0], Z[-1]) or lod else 1
            v.append((x + j * .2 * _n(x * 3, z * 3, 1), ground(x, z), z + j * .16 * _n(x * 3, z * 3, 9)))
    w = nz + 1
    for i in range(nx):
        for k in range(nz):
            f.append((i * w + k, i * w + k + 1, (i + 1) * w + k + 1, (i + 1) * w + k))
            c.append("sbb_silt")
            tints.append(.98 + .16 * _n(X[i] * .5, Z[k] * .7, 3))
    rim = [k for k in range(w)] + [i * w + nz for i in range(1, nx + 1)] + [nx * w + k for k in range(nz - 1, -1, -1)] + [i * w for i in range(nx - 1, 0, -1)]
    last, count = rim, len(rim)
    for y, out in ((-1.3, .24), (DEEP, .4)):
        b = len(v)
        for q in rim:
            x, _, z = v[q]
            o = out * (1 + .35 * _n(x * .8, y, z * .8))
            v.append((x + (o if x >= HX - 1e-6 else -o if x <= 1e-6 - HX else 0), y, z + (o if z >= HZ - 1e-6 else -o if z <= 1e-6 - HZ else 0)))
        for i in range(count):
            j = (i + 1) % count
            f.append((last[j], last[i], b + i, b + j))
            c.append("sediment_dark" if y < -2 else "sbb_silt")
        last = [b + i for i in range(count)]
    f.append(tuple(last[::-1]))
    c.append("sediment_dark")
    p.add((v, f), c, None, tints + [1.0] * (len(f) - len(tints)), None, True)

    # tail section: open towards the break, the player walks in
    T = trs((-5.6, 1.95, 0)) @ trs((0, 0, 0), (9, 0, 0))
    A = Hull(T, lambda x: 2.75 - .22 * max(0.0, (-x - 2.2) / 2.6) ** 2)
    n = (24, 16, 10)[lod]
    xa = [-4.8 + 9.0 * i / 12 for i in range(13)] if lod == 0 else [-4.8 + 9.0 * i / 6 for i in range(7)] if lod == 1 else [-4.8, -3.3, -1.8, 1.2, 4.2]
    skin(p, A, xa, n, tail_gone, .1, 1, (-3.3, -1.8))
    # bow section: nose down, rolled and turned aside
    Bm = trs((6.6, 1.75, .25), (0, 7, -7)) @ trs((0, 0, 0), (-24, 0, 0))
    BH = Hull(Bm, lambda x: 2.62 if x < 1.2 else 2.62 * math.sqrt(max(.03, 1 - ((x - 1.2) / 4.65) ** 2)) ** .9)
    xb = [-4.0, -3.2, -2.4, -1.6, -.8, 0, .8, 1.6, 2.4, 3.2, 4.0, 4.7, 5.2] if lod == 0 else [-4.0, -2.4, -.8, .8, 2.4, 3.8, 5.2] if lod == 1 else [-4.0, -1.0, .8, 2.4, 4.8]
    skin(p, BH, xb, n, bow_gone, .1, 2, (.8, 2.4))

    # armour plates in rows, some lost, some loose, one row in the old signal colour
    if lod == 0:
        r = rng("plates")
        for H, xs, gone, mark in ((A, [-4.8, -3.3, -1.8, -.3, 1.2, 2.7, 4.2], tail_gone, 1), (BH, [-4.0, -2.4, -.8, .8, 2.4, 3.6, 4.6], bow_gone, 3)):
            for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
                for k in range(12):
                    a0 = 30 * k + (15 if i % 2 else 0)
                    a1 = a0 + 30
                    t, lost, up = r.uniform(.92, 1.06), r.random(), r.random()
                    flank = 20 < a0 % 360 < 110 or 220 < a0 % 360 < 320       # the rails of the lines run there
                    holes = [gone(x0 + (x1 - x0) * u, a0 + 30 * q) for u in (.05, .5, .95) for q in (.08, .5, .92)]
                    if any(holes) or lost < .16 or min(H.at((x0 + x1) / 2, a, 0).y for a in (a0, a1)) < -.35:
                        continue
                    hull_plate(p, H, x0, x1, a0, a1, "sbb_mark" if i == mark and k % 6 in (1, 2, 3) else "sbb_hull" if r.random() < .8 else "sbb_hull_worn", t, lifted=.16 if up < .16 and not flank else 0)
                    if up >= .16 or flank:
                        rivets(p, H, x0 + .14, x1 - .14, a0 + 3.5, a1 - 3.5, .045, 3, 2)
    # frame: hoops, free where the skin is gone; stringers
    if lod < 2:
        for i, x in enumerate((-3.4, -1.9, -.4, 1.1, 2.6, 3.95)):
            rib(p, A, x, -142 if i < 5 else -118, 142 if i < 5 else 96, i, bend=.0 if i < 5 else .35)
        for i, x in enumerate((-3.75, -2.2, -.6, 1.0)):
            rib(p, BH, x, -122 if i else -74, 122 if i else 131, 10 + i, bend=0 if i else -.35)
        for a, x1 in ((-62, 4.6), (-20, 4.75), (20, 4.4), (62, 3.9), (98, 4.7), (-98, 4.3)):
            p.sweep([A.at(x, a, -.29) for x in (-4.6, -3.9, -3.2, -2.2, 1.5, 3.4)] + [A.at(x1, a + 3, -.29)], [(-.05, -.07), (.05, -.07), (.05, .07), (-.05, .07)],
                    "sbb_hull_dark", up=A.out(0, a), keep=True)
        for a, x0 in ((-58, -4.5), (-15, -4.2), (30, -4.7), (75, -4.35), (110, -4.5)):
            p.sweep([BH.at(x0, a, -.34), BH.at(-3.0, a, -.29), BH.at(1.2, a, -.29)], [(-.05, -.07), (.05, -.07), (.05, .07), (-.05, .07)], "sbb_hull_dark", up=BH.out(0, a), keep=True)
    probe_inside(m, T, Bm, A, BH)
    probe_outside(m, A, BH, T, Bm)
    grow_probe(p)
    # collision
    c = m.col()
    cx, cz = [-12.5, -9, -5, -1.7, 1.7, 5, 9, 11, 12.5], [-4.6, -4.1, -3.6, -3.0, -2.4, 2.4, 3.0, 3.6, 4.1, 4.6]
    q = len(cz)
    v = [(x, ground(x, z), z) for x in cx for z in cz]
    v += [(x, DEEP, z) for x, _, z in v]
    h, f = len(cx) * q, []
    for i in range(len(cx) - 1):
        for k in range(q - 1):
            a = i * q + k
            f += [(a, a + 1, a + q + 1, a + q), (h + a + q, h + a + q + 1, h + a + 1, h + a)]
        for k, s in ((0, 1), (q - 1, -1)):
            a = i * q + k
            f.append((a, a + q, h + a + q, h + a)[::s])
    for i, s in ((0, 1), (len(cx) - 1, -1)):
        for k in range(q - 1):
            a = i * q + k
            f.append((a + 1, a, h + a, h + a + 1)[::s])
    c.add((v, f), STONE)
    c = m.col_box((-5.7, -.5, 0), (8.6, 1.62, 3.9))            # deck of the tail section, with a ramp: the player has no step-up
    c.add(K.geo_prism([(-1.45, -.3), (-.55, -.3), (-.55, 0), (-1.45, .31)], -1.7, 1.7), STONE)
    for H, x0, x1 in ((A, -4.8, 3.2), (BH, -2.9, 1.2)):        # walls of the two tubes, their ends stay open
        c = m.col()
        for k in range(10):
            a0, a1 = 36 * k, 36 * (k + 1)
            if min(H.at(0, a0).y, H.at(0, a1).y) >= -.6:
                c.loft([[H.at(x, a0, .05), H.at(x, a1, .05), H.at(x, a1, -.3), H.at(x, a0, -.3)] for x in (x0, x1)], STONE)
    c = m.col()                                                # closed bow and engine block
    c.loft([[BH.at(x, 45 * k, 0) for k in range(8)] for x in (.35, 1.2, 3.0, 4.6, 5.3)], STONE)
    c.loft([[A.at(x, 45 * k, -.1) for k in range(8)] for x in (-4.9, -4.4)], STONE)
    c.loft([[A.at(x, 45 * k, d) for k in range(8)] for x, d in ((-6.9, -.9), (-4.9, -1.6))], STONE)


def probe_inside(m, T, Bm, A, BH):
    """Deck, bulkheads, conduits and what is left of the machines."""
    p, lod = m.main, cur_lod()
    # the deck lies level, although the hull is rolled
    if lod == 0:
        r = rng("deck")
        for i in range(8):
            for k in range(4):
                tint, y, rx, rz = r.uniform(.8, .95), r.uniform(-.012, .012), r.uniform(-.8, .8), r.uniform(-.6, .6)
                if (i, k) not in ((3, 0), (6, 2), (7, 3), (5, 3)):
                    p.box((-9.37 + 1.06 * i, .26 + y, -1.395 + .93 * k), (1.02, .09, .89), "sbb_hull_worn" if (i + k) % 3 else "sbb_hull_dark", (rx, 0, rz), tint=tint, keep=True)
        for z in (-1.4, -.47, .47, 1.4):
            p.box((-5.7, .1, z), (8.5, .2, .12), "sbb_hull_dark", keep=True)
    else:
        p.box((-5.7, .14, 0), (8.5, .32, 3.8), "sbb_hull_worn", tint=.85, keep=True)
    # bulkhead of the tail with the round eye of the probe: still faintly awake
    n, X = (20, 12, 8)[lod], (1, 0, 0)
    p.lathe([(0, -.16), (2.42, -.16), (2.42, .0), (0, .0)] if lod else [(0, -.16), (2.44, -.16), (2.44, .02), (1.62, .02), (1.52, -.06), (0, -.06)], "sbb_hull_dark", (-4.35, 0, 0), n, m=T, axis=X, keep=True)
    if lod < 2:
        p.lathe([(1.18, -.1), (1.4, -.1), (1.4, .1), (1.3, .2), (1.18, .2)], BRONZE, (-4.35, 0, 0), n, closed=True, m=T, axis=X, keep=True)
        p.lathe([(.62, -.1), (.84, -.1), (.84, .16), (.74, .24), (.62, .24)], "sbb_hull", (-4.35, 0, 0), n, closed=True, m=T, axis=X, keep=True)
        p.lathe([(.58, -.1), (.58, .1), (.4, .26), (0, .34)], "glow_cyan", (-4.35, 0, 0), 12, m=T, axis=X, keep=True)
    if lod == 0:
        for k in range(12):                                    # iris blades and bolts
            F = T @ axis_frame((-4.35, 0, 0), X) @ trs((0, 0, 0), (0, 30 * k, 0))
            p.box((0, .02, 1.02), (.12, .1, .5), "sbb_hull_worn", (0, 24, 0), .02, m=F, keep=True)
            p.lathe([(.07, -.05), (.07, .06), (.03, .09)], BRONZE_D, (0, .02, 1.95), 6, m=F, keep=True)
        # conduits along the walls, some hang down
        for a, rr, col, end in ((-80, .09, BRONZE_D, 3.3), (-72, .06, PATINA, 2.4), (84, .1, BRONZE_D, 2.9), (76, .06, "sbb_mark", 3.6), (-40, .07, "sbb_rust", 2.0)):
            pts = [A.at(-4.45 + (end + 4.45) * i / 6, a + 2.5 * math.sin(i * 1.7), -.56) for i in range(7)]
            pts += [pts[-1] + Vector((.35, -.12, 0)), pts[-1] + Vector((.6, -.45, .04))]
            p.tube(pts, rr, rr, col, 6, keep=True)
            for i in (1, 3, 5):
                q, o = pts[i], A.out(0, a)
                p.beam(q - o * .12, q + o * .5, .2, .06, "sbb_hull_dark", up=X, keep=True)
        # consoles left and right
        for x, z, s in ((-8.2, -1.3, 1), (-6.5, 1.32, -1), (-6.7, -1.3, 1)):
            F = trs((x, .28, z), (0, 0 if s > 0 else 180, 0))
            p.prism([(-.42, -.05), (.3, -.05), (.3, .55), (.38, .72), (-.1, 1.02), (-.42, 1.02)], -.5, .5, "sbb_hull", F @ frame((0, 0, 0), (0, 0, 1), (0, 1, 0), (-1, 0, 0)), .04, .04, tint=.9, keep=True)
            nrm = Vector((0, .48, .3)).normalized()
            p.box((0, 0, 0), (.8, .05, .34), "dark", m=F @ frame((0, .87, .14), X, nrm, Vector(X).cross(nrm)), keep=True)
            for j in range(3):
                p.lathe([(.07, -.01), (.07, .03), (.04, .05)], ("glow_amber", BRONZE, "sbb_mark")[(j + (x < -8)) % 3], Vector((-.26 + .26 * j, .87, .14)) + nrm * .02, 8, m=F, axis=nrm, keep=True)
        # data core in the middle: three rings round a dull crystal
        C = trs((-8.8, 1.05, .15), (18, 25, 12))
        p.lathe([(.4, -.85), (.4, -.75), (.26, -.62), (.26, -.5), (0, -.5)], "sbb_hull_dark", (0, 0, 0), 8, m=C, keep=True)
        p.lathe([(.0, -.56), (.17, -.36), (.2, .25), (0, .52)], "glow_cyan", (0, 0, 0), 6, m=C, keep=True)
        for y in (-.3, .0, .3):
            p.torus((0, y, 0), (0, 1, 0), .3, .045, BRONZE, 14, 5, m=C, keep=True)
        for k in range(3):
            a = math.radians(120 * k)
            p.rod((.3 * math.cos(a), -.64, .3 * math.sin(a)), (.3 * math.cos(a), .42, .3 * math.sin(a)), .035, BRONZE_D, 5, m=C, keep=True)
    # bow: bulkhead with a torn hatch
    N = (-1, 0, 0)
    p.lathe([(0, -.1), (2.3, -.1), (2.3, .08), (0, .08)] if lod else [(0, -.1), (2.32, -.1), (2.32, .08), (.95, .08), (.9, .0), (0, .0)], "sbb_hull_dark", (.4, 0, 0), n, m=Bm, axis=N, keep=True)
    if lod == 0:
        p.lathe([(.84, -.05), (1.08, -.05), (1.08, .16), (1.0, .22), (.84, .22)], "sbb_mark", (.4, 0, 0), 16, closed=True, m=Bm, axis=N, keep=True)
        for k in range(6):
            a = math.radians(60 * k + 10)
            p.rod((.33, .16 * math.cos(a), .16 * math.sin(a)), (.3, .9 * math.cos(a), .9 * math.sin(a)), .05, "sbb_hull_worn", 5, m=Bm, keep=True)
        p.lathe([(.2, -.05), (.2, .16), (.1, .22)], BRONZE, (.4, 0, 0), 10, m=Bm, axis=N, keep=True)
        for a, end in ((-70, -2.6), (60, -3.3), (92, -2.4)):
            pts = [BH.at(.4 + (end - .4) * i / 4, a, -.56) for i in range(5)]
            pts += [pts[-1] + Vector((-.3, -.15, 0)), pts[-1] + Vector((-.45, -.6, .05))]
            p.tube(pts, .08, .07, BRONZE_D if a != 60 else PATINA, 6, keep=True)


def probe_outside(m, A, BH, T, Bm):
    """Engine, antenna, sensors, broken wing, debris in the gap and the three glowing lines."""
    p, lod = m.main, cur_lod()
    # engine: thrust frame and a dented bell
    E = T @ trs((-4.75, 0, 0), (0, 3, -5)) @ axis_frame((0, 0, 0), (-1, 0, 0))
    n = (22, 12, 8)[lod]
    p.lathe([(2.3, -.12), (2.3, .1), (1.5, .55), (.7, .62), (0, .62)] if lod < 2 else [(2.3, -.12), (1.5, .55), (0, .6)], "sbb_hull_dark", (0, 0, 0), n, m=T @ axis_frame((-4.7, 0, 0), (-1, 0, 0)), keep=True)
    bell = [(.62, .3), (.55, .75), (.72, 1.05), (1.08, 1.5), (1.42, 2.05), (1.62, 2.65)]
    if lod == 0:
        v, f = K.geo_lathe([(a + .06, b) for a, b in bell] + [(1.74, 2.72), (1.7, 2.8)] + [(a - .05, b) for a, b in bell[:0:-1]] + [(0, .72)], n)
        v = [(x * (1 - .2 * max(0, -x / 1.7) ** 2 * (y > 1.2)), y + .16 * max(0, y - 2) * math.sin(3 * math.atan2(x, z)), z) for x, y, z in v]
        p.add((v, f), ["sbb_hull_dark" if i < 7 * n else "dark" for i in range(len(f))], E, 1.05, None, True)
        for y, rr in ((1.05, .86), (1.5, 1.22), (2.05, 1.55)):  # cooling hoops
            p.lathe([(rr - .14, y - .05), (rr, y - .05), (rr, y + .05), (rr - .14, y + .05)], BRONZE, (0, 0, 0), 22, closed=True, m=E, keep=True)
        for k in range(8):
            a = math.radians(45 * k + 12)
            q = lambda rr, y: (rr * math.cos(a), y, rr * math.sin(a))
            p.tube([q(1.45, .3), q(1.2, .7), q(.95, .95), q(.76, 1.0)], .07, .05, BRONZE_D if k % 2 else PATINA, 5, m=E, keep=True)
    else:
        p.lathe([(.65, .3), (.68, .9), (1.7, 2.75), (1.45, 2.65), (.5, .9), (0, .85)] if lod == 1 else [(.65, .3), (1.7, 2.75), (0, 1.2)], "sbb_hull_dark", (0, 0, 0), n, m=E, keep=True)
    # sensor dome closes the bow
    p.lathe([(1.2, -.3), (1.52, -.26), (1.56, -.02), (1.36, .1), (1.1, .1), (.95, .34), (.5, .56), (0, .62)] if lod < 2 else [(1.2, -.3), (1.56, 0), (.8, .45), (0, .6)], "sbb_hull_dark", (5.12, 0, 0), n, m=Bm, axis=(1, 0, 0), keep=True)
    if lod == 0:
        p.lathe([(1.4, -.2), (1.62, -.2), (1.62, -.08), (1.4, -.08)], BRONZE, (5.12, 0, 0), n, closed=True, m=Bm, axis=(1, 0, 0), keep=True)
    for k in range(4):                                         # small thrusters
        a = math.radians(90 * k + 45)
        p.lathe([(.2, 0), (.16, .35), (.3, .85), (.24, .85), (.1, .4), (0, .4)] if lod < 2 else [(.2, 0), (.3, .85), (0, .5)], BRONZE_D, (1.85 * math.cos(a), .1, 1.85 * math.sin(a)), 10, m=E)
    # antenna: bent mast, dish with a torn rim, feed on three struts
    foot = A.at(-1.35, -8, -.3)
    pts = [foot, foot + Vector((0, .68, -.02)), foot + Vector((.1, 1.0, -.07)), foot + Vector((.4, 1.23, -.11))]
    p.sweep(pts, K.circle(1.0, K.seg(8)), "sbb_hull_dark", up=(0, 0, 1), scales=[(.14 - .01 * i,) * 2 for i in range(4)], keep=True)
    if lod < 2:
        p.lathe([(.34, -.02), (.34, .12), (.2, .24)], BRONZE_D, A.at(-1.35, -8, 0), 10, axis=A.out(0, -8), keep=True)
    D = around(pts[-1] + Vector((.62, .55, .5)).normalized() * .14, (.62, .55, .5), (0, 1, 0))
    dn, rows = (20, 14, 8)[lod], (4, 3, 2)[lod]
    fold = lambda a, t: 0.0 if lod == 2 else -.35 * max(0, math.cos(a - 2.2)) ** 3 * t ** 3         # one side of the dish is folded in

    def point(i, k, up):
        t, a = .1 + .9 * i / rows, 2 * math.pi * k / dn
        rr, o = 1.55 * t * (1 + fold(a, t) * .4), fold(a, t)
        return Vector((rr * math.sin(a), .55 * t * t - o + (.05 if up else -.03), rr * math.cos(a)))
    gone = {(rows - 1, k) for k in (1, 2, 3)} | {(rows - 2, 2)} if lod == 0 else set()
    K.shell_grid(_Framed(p, D), rows, dn, {(i, k): (i, k) not in gone for i in range(rows) for k in range(dn)}, point,
                 lambda i, k: "sbb_hull" if (k // 2 + i) % 5 else "sbb_mark", "sbb_hull_worn", {(i, k): 1 - .05 * ((i + k) % 2) for i in range(rows) for k in range(dn)}, True)
    p.lathe([(.3, -.16), (.3, .04), (.12, .16), (0, .16)], BRONZE_D, (0, 0, 0), 10, m=D, keep=True)
    if lod < 2:
        for k in range(3):
            a = math.radians(120 * k + 50)
            p.rod((.85 * math.cos(a), .15, .85 * math.sin(a)), (.05 * math.cos(a), 1.12, .05 * math.sin(a)), .03, BRONZE_D, 5, m=D, keep=True)
        p.lathe([(.0, 1.0), (.13, 1.06), (.16, 1.25), (.06, 1.38), (0, 1.38)], BRONZE, (0, 0, 0), 8, m=D, keep=True)
    if lod == 0:
        for k in range(10):                                    # stiffeners on the back
            a = 2 * math.pi * (k + .5) / 10
            line = [(1.55 * t * (1 + fold(a, t) * .4) * math.sin(a), .55 * t * t - fold(a, t) - .05, 1.55 * t * (1 + fold(a, t) * .4) * math.cos(a)) for t in (.14, .4, .7)]
            p.sweep(line, [(-.025, -.07), (.025, -.07), (.025, .04), (-.025, .04)], "sbb_hull_dark", m=D, keep=True)
    # bow: lens turret, portholes and whiskers
    for x, a, rr in ((2.55, 20, .52), (2.35, 73, .3), (2.1, -42, .34)):
        P, O, k = BH.at(x, a, -.06), BH.out(x, a), 14 if rr > .4 else 10
        p.lathe([(rr * 1.25, -.36), (rr * 1.25, .14), (rr * 1.05, .3), (rr * .86, .3), (rr * .8, .14), (0, .14)], "sbb_hull_dark" if rr > .4 else BRONZE_D, P, k, axis=O, keep=lod < 2)
        if lod < 2:
            p.lathe([(rr * .74, .1), (rr * .7, .2), (rr * .4, .31), (0, .35)], "glow_amber" if rr > .4 else "glass", P, k, axis=O, keep=lod == 0)
    if lod < 2:
        for a, ln, by in ((-12, 1.7, .5), (-26, 1.2, -.3), (4, 1.0, .2)):
            P, O = BH.at(1.7, a, -.08), BH.out(1.7, a)
            p.sweep([P, P + O * ln * .5, P + O * ln + Vector((-by, -.1 * ln, 0))], K.circle(1.0, 5), BRONZE_D, up=(0, 0, 1), scales=[(.05,) * 2, (.035,) * 2, (.02,) * 2], keep=True)
    # broken wing of sun cells, leaning on the berm
    W = trs((-3.4, .98, 3.86), (24, -6, 5))
    if lod:
        p.add(K.geo_box(), ["sbb_hull_dark"] * 3 + ["sbb_teal"] + ["sbb_hull_dark"] * 2, W @ Matrix.Diagonal((4.8, .13, 1.9, 1)), keep=True)
        p.tube([A.at(1.3, 84, -.1), A.at(1.3, 84, .35), W @ Vector((-.9, -.21, -.95)), W @ Vector((-.9, -.21, .3))], .1, .08, "sbb_hull_dark", 4, keep=True)
    else:
        for i in range(5):
            if i == 3:
                continue
            F = W @ trs((-2.0 + i, -.02 * (i > 3), 0), (6, 0, -9) if i > 3 else (0, 0, 0))
            p.box((0, 0, 0), (.92, .1, 1.9), "sbb_hull_dark", m=F, ch=.025, keep=True)
            for j in range(3):
                for k in range(2):
                    if (i + 2 * j + k) % 7 != 3:
                        p.box((-.21 + .42 * k, .05, -.6 + .6 * j), (.37, .06, .54), "sbb_teal" if (i + j) % 3 else "glass", m=F, keep=True)
        for z in (-.55, .55):
            p.rod((-2.7, -.1, z), (2.75 if z < 0 else 1.2, -.1, z), .07, BRONZE_D, 6, m=W, keep=True)
        p.tube([A.at(1.3, 84, -.1), A.at(1.3, 84, .35), W @ Vector((-.9, -.21, -.95)), W @ Vector((-.9, -.21, .3))], .1, .08, "sbb_hull_dark", 6, keep=True)
    # tank in the gap
    tank = trs((1.35, .32, -.75), (84, 40, 0))
    p.lathe([(.12, -.95), (.3, -.85), (.42, -.6), (.42, .5), (.3, .75), (.12, .85)], "sbb_hull_worn", (0, 0, 0), 12, m=tank, keep=lod < 2)
    if lod == 0:
        for y in (-.42, .32):
            p.lathe([(.36, y - .05), (.46, y - .05), (.46, y + .05), (.36, y + .05)], BRONZE, (0, 0, 0), 12, closed=True, m=tank, keep=True)
    # three glowing lines on short rails along both flanks
    if lod == 0:
        for H, xs, roll, gone in ((A, (-4.8, -3.3, -1.8, -.3, 1.2, 2.7), 0, tail_gone), (BH, (-2.4, -.8, .8, 2.4), -15, bow_gone)):
            for i in range(3 * len(xs) - 3):                   # three dashes on every plate: none runs over a joint
                c, d = xs[i // 3], (xs[i // 3 + 1] - xs[i // 3] - .24) / 3
                u0, u1 = c + .12 + d * (i % 3) + .03, c + .12 + d * (i % 3 + 1) - .03
                for a, row in ((side * (72 - 4.6 * row) + roll, row) for side in (1, -1) for row in range(3)):
                    if any(gone(u + e, a + w) for u in (u0, u1) for e in (-.4, 0, .4) for w in (-9, 0, 9)):
                        continue
                    p.loft([[H.at(u, a - 1.4, -.034), H.at(u, a + 1.4, -.034), H.at(u, a + 1.1, .085), H.at(u, a - 1.1, .085)] for u in (u0, u1)], "sbb_hull_dark", keep=True)
                    q = [H.at(u0 + .03, a + .7, .1), H.at(u1 - .03, a + .7, .1), H.at(u1 - .03, a - .7, .1), H.at(u0 + .03, a - .7, .1)]
                    m.lines.add((q if (q[1] - q[0]).cross(q[2] - q[0]).dot(H.out(u0, a)) > 0 else q[::-1], [(0, 1, 2, 3)]), "glow_lines", solid=False, keep=True, line=row * .5)


def grow_probe(p):
    g = Grow(p)
    D = (0, -1, 0)
    drift(g, (-3.6, .28, -1.0), (.9, .28, .6), 201)
    drift(g, (-8.0, .28, .9), (.8, .24, .55), 202)
    if cur_lod() < 2:                                          # torn plates in the gap
        for i, (x, y, z, rot, sx, sz) in enumerate(((.75, .2, -2.6, (18, 25, 12), 1.7, 1.2), (1.4, .2, 1.95, (-17, 70, 9), 1.4, 1.1), (-.5, .2, 2.5, (16, -20, -18), 1.1, .9), (2.4, .55, -3.3, (34, 10, 14), 1.5, 1.1))):
            def torn(k, x=x, y=y, z=z, rot=rot, sx=sx, sz=sz):
                M = trs((x, y + .03 * k, z), (rot[0] * (1 + .12 * k), rot[1], rot[2] * (1 + .12 * k)))
                rim = [(-.5, -.5), (.38, -.5), (.5, -.2), (.42, .5), (.05, .38), (-.2, .5), (-.5, .3)]
                v, f = K.geo_prism(rim, -.045, .045)
                return [M @ Vector((a * sx, c, b * sz)) for a, b, c in v], f[:-2] + [q for e in (f[-2], f[-1]) for q in ((e[0], e[1], e[2]), (e[0], e[2], e[3], e[4]), (e[0], e[4], e[5], e[6]))]
            g.put(torn, "sbb_hull" if i % 2 else "sbb_mark", .95, 10, keep=True)
    side = lambda x, y, s: ((x, y, 9 * s), (0, 0, -s))
    dress(g, "probe", [
        ("reef", 1.1, (-9.6, 9, .3), D), ("reef", 1.0, (-4.9, 9, -1.1), D), ("reef", 1.05, (6.1, 9, .2), D),
        ("table", 1.4, (-6.6, 9, -1.4), D, "sbb_orange"), ("antler", 1.3, (-7.8, 9, .8), D, "sbb_rose"), ("fan", 1.5, (-3.4, 9, -.5), D, "sbb_violet"), ("knob", 1.0, (-5.9, 9, 1.0), D, "sbb_teal"),
        ("sponge", 1.2, (4.9, 9, -.9), D, "sbb_orange"), ("antler", 1.2, (7.4, 9, 1.0), D, "sbb_teal"), ("table", 1.2, (5.2, 9, 1.4), D, "sbb_rose"),
        *[("table", .9 + .1 * (i % 3), *side(x, y, s), CORALS[(i * 2 + 1) % 5]) for i, (x, y, s) in enumerate(((-9.4, 2.3, 1), (-7.2, 2.9, -1), (-3.6, 2.2, -1), (6.2, 2.0, -1), (7.9, 2.2, 1), (-8.8, 1.7, -1)))],
        *[("knob", .5 + .12 * (i % 3), *side(x, y, s), CORALS[(i * 3) % 5]) for i, (x, y, s) in enumerate(((-8.3, 1.8, 1), (-9.9, 1.5, -1), (-5.6, 1.7, -1), (5.1, 1.5, 1), (8.4, 1.4, -1), (7.0, 1.4, 1), (-6.4, 3.6, -1), (-4.6, 2.9, -1)))],
        *[("barnacles", .9, *side(x, y, s)) for x, y, s in ((-8.9, 2.7, 1), (-6.4, 1.9, -1), (-4.4, 1.5, -1), (6.6, 2.4, 1), (5.4, 2.1, -1), (7.6, 1.8, -1), (-7.9, 2.4, -1))],
        *[("weed", 1.2 + .2 * (i % 3), *side(x, y, s)) for i, (x, y, s) in enumerate(((-8.0, 3.4, 1), (-9.3, 3.2, -1), (-6.9, 3.8, -1), (-4.2, 3.6, -1), (6.0, 3.1, -1), (7.2, 3.2, 1), (5.0, 3.4, 1)))],
        # on the berms
        ("reef", 1.1, (-9.8, 5, 3.6), D), ("reef", 1.1, (3.2, 5, 3.7), D), ("reef", 1.1, (-1.6, 5, -3.65), D), ("knob", .8, (6.8, 5, -3.65), D, "sbb_cream"), ("reef", .9, (-7.6, 5, -3.6), D),
        ("sponge", 1.1, (10.9, 5, 2.4), D, "sbb_violet"), ("antler", 1.2, (11.0, 5, -1.9), D, "sbb_rose"), ("knob", 1.0, (.4, 5, 3.6), D, "sbb_orange"), ("fan", 1.4, (8.8, 5, 3.5), D, "sbb_violet"),
        ("grass", 1.0, (-11.0, 5, 2.9), D), ("grass", 1.0, (.9, 5, -3.6), D), ("grass", 1.1, (5.2, 5, 3.5), D), ("grass", 1.0, (-5.2, 5, -3.6), D), ("grass", .9, (9.6, 5, -3.2), D), ("grass", .9, (-11.4, 5, -2.6), D),
        # inside: small, along the walls
        ("knob", .5, (-6.2, 1.6, -1.35), D, "sbb_rose"), ("sponge", .6, (-4.7, 1.6, 1.3), D, "sbb_orange"), ("antler", .7, (-5.6, 1.6, -1.45), D, "sbb_violet"), ("grass", .6, (-3.0, 1.6, 1.2), D),
        ("knob", .5, (-9.0, 1.4, 0), (-1, 0, 0), "sbb_teal"), ("weed", 1.0, (-5.2, 2, .3), (0, 1, 0)), ("weed", .9, (-7.4, 2, -.4), (0, 1, 0))])
    print("[staedte]   growth: %d bodies, %d without a clean place" % (len(g.trees) - 1, g.lost))
