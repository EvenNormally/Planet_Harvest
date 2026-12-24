"""Planet Harvest · plant kit (Blender 5.x, stand-alone, headless, no image textures). Guide: KIT_READY.md.

Geometry, colour and bake helpers for the flora (contract 3.1). Conventions:

  * every number is UNITY space: metres, y up, origin = ground in the middle of the trunk. B() maps to Blender for
    modifiers and export, exactly like the cannon kit (Tools/Blender/kanone/k_kit.py);
  * helpers return a Geo (vertices, faces, two helper values per vertex: t = along the part, k = "light side");
    faces are wound counter-clockwise seen from outside in plain right-handed maths, Geo -> Blender flips them;
  * a Plant collects Geos (`plant.add(geo, colour, WOOD | LEAF | ...)`), then `finish()` runs the variant's modifier
    stack over the whole plant, bakes ambient occlusion and writes one mesh object;
  * vertex colour "Col": sRGB base colour, alpha = ambient occlusion. UV set 0 is unused filler, UV set 1 "Surface":
    x = Field Finish class + 1, y = bend weight (0 at the ground .. 1 at the tips);
  * all shapes are closed or have their opening buried: the game culls back faces.
"""
import colorsys
import math
import os
import random

import bpy
from mathutils import Matrix, Quaternion, Vector, geometry, noise
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(HERE, "out")
MANIFEST = os.path.join(HERE, "manifest")
UNITY_MODELS = os.path.join(PROJECT, "Assets", "_Game", "Art", "Models", "Flora")

# uv1.x = class + 1, see Assets/_Game/Art/Shaders/FieldFinish.hlsl
MATTE, WOOD, LEAF, WET, GLOW = 1, 8, 9, 10, 7
MATERIAL = "PH_Flora"
VARIANTS = 6
UP = Vector((0, 1, 0))
BUDGET = {"tree": (5000, 1800, 350), "small": (600, 360, 100)}
ROOT_DEPTH = 0.5


def hexc(h):
    return tuple(int(h[i:i + 2], 16) / 255 for i in (1, 3, 5))


# sRGB, picked from Docs/Art/ART_BIBLE.md and the two reference images
PALETTE = {
    # foliage: sunny yellow green, deep forest green, teal broad leaves, olive (mangrove)
    "leaf_lime": hexc("#B4DA3C"), "leaf": hexc("#7DC445"), "leaf_mid": hexc("#54A133"), "leaf_dark": hexc("#2F6E3A"),
    "leaf_deep": hexc("#234F42"),
    "teal_light": hexc("#55CFA2"), "teal": hexc("#22A088"), "teal_dark": hexc("#15675A"),
    "olive_light": hexc("#A6B83A"), "olive": hexc("#6E8F36"), "olive_dark": hexc("#3B5A33"),
    "moss": hexc("#8FB52E"), "moss_light": hexc("#C3D53A"),
    # wood
    "bark": hexc("#9C6A4E"), "bark_light": hexc("#C9946C"), "bark_dark": hexc("#6A474A"),
    "mauve": hexc("#8F7385"), "mauve_light": hexc("#B99BAE"), "mauve_dark": hexc("#6A5070"),
    "ash": hexc("#B7A58E"), "ash_dark": hexc("#7A6660"), "vine": hexc("#5F7A35"), "vine_dark": hexc("#3E5233"),
    # mushrooms
    "stem": hexc("#F0DCC0"), "stem_dark": hexc("#C49E8C"), "gill": hexc("#F6D7B8"), "gill_dark": hexc("#C27F78"),
    "cap_pink": hexc("#F0647C"), "cap_pink_light": hexc("#FF9AA0"), "cap_pink_dark": hexc("#B43C6A"),
    "cap_orange": hexc("#F28A3A"), "cap_orange_light": hexc("#FFBE66"), "cap_orange_dark": hexc("#C2552E"),
    "cap_violet": hexc("#8E62C8"), "cap_violet_light": hexc("#C09AF0"), "cap_violet_dark": hexc("#5A3A94"),
    "dots": hexc("#FFEBCB"),
    # accents
    "blossom": hexc("#F58AC0"), "blossom_light": hexc("#FFC2DC"), "blossom_dark": hexc("#C24C93"),
    "fruit": hexc("#FF9E24"), "fruit_dark": hexc("#D4562A"), "glow_cyan": hexc("#6CF2E4"),
}


def rgb(c):
    return PALETTE[c] if isinstance(c, str) else c


def mix(a, b, t):
    a, b = rgb(a), rgb(b)
    t = min(1.0, max(0.0, t))
    return tuple(p + (q - p) * t for p, q in zip(a, b))


def ramp(*colours):
    """ramp("a", "b", "c") -> f(x): piecewise linear colour over x = 0..1."""
    cols = [rgb(c) for c in colours]

    def f(x):
        x = min(0.9999, max(0.0, x)) * (len(cols) - 1)
        i = int(x)
        return mix(cols[i], cols[i + 1], x - i)
    return f


def shift(c, rng, amount=0.04):
    """Slight hue / value scatter for one group of leaves."""
    h, s, v = colorsys.rgb_to_hsv(*rgb(c))
    dh, dv = rng
    return colorsys.hsv_to_rgb((h + dh * amount * 0.3) % 1.0, s, min(1.0, max(0.0, v * (1 + dv * amount * 2.2))))


def bark(dark="bark_dark", mid="bark", light="bark_light", scale=1.6, moss=0.0):
    """Colour function for wood: long vertical streaks, k (ridges) lighter, optional moss on the lower trunk."""
    f = ramp(dark, mid, light)

    def g(v, t, k):
        n = noise.noise(Vector((v.x * scale, v.y * scale * 0.25, v.z * scale))) * 0.5 + 0.5
        c = f(0.12 + 0.62 * k + 0.7 * (n - 0.5))
        if moss > 0 and v.y < moss:
            m = noise.noise(v * 1.7 + Vector((7, 3, 1))) * 1.3 + 0.62 - v.y / moss
            c = mix(c, mix("leaf_mid", "moss", k), min(0.8, max(0.0, m * 1.8)))
        return c
    return g


def lerp(a, b, t):
    return a + (b - a) * t


def clamp01(x):
    return min(1.0, max(0.0, x))


# ------------------------------------------------------------------ Unity <-> Blender
def B(v):
    return Vector((-v[0], -v[2], v[1]))


def U(v):
    return Vector((-v[0], v[2], -v[1]))


# ------------------------------------------------------------------ Geo
class Geo:
    """Triangle / quad soup: v positions, f index tuples, t and k one float per vertex."""
    __slots__ = ("v", "f", "t", "k")

    def __init__(self, v=None, f=None, t=None, k=None):
        self.v = [Vector(p) for p in v] if v else []
        self.f = list(f) if f else []
        self.t = list(t) if t is not None else [0.0] * len(self.v)
        self.k = list(k) if k is not None else [0.5] * len(self.v)

    def join(self, other):
        n = len(self.v)
        self.v += other.v
        self.f += [tuple(i + n for i in q) for q in other.f]
        self.t += other.t
        self.k += other.k
        return self

    def move(self, m):
        """Transforms by a Matrix (4x4) or an offset (vector). Mirroring matrices flip the faces."""
        if isinstance(m, Matrix):
            self.v = [m @ p for p in self.v]
            if m.to_3x3().determinant() < 0:
                self.f = [tuple(reversed(q)) for q in self.f]
        else:
            m = Vector(m)
            self.v = [p + m for p in self.v]
        return self

    def tris(self):
        return sum(len(q) - 2 for q in self.f)


def join(geos):
    out = Geo()
    for g in geos:
        out.join(g)
    return out


# ------------------------------------------------------------------ small maths
def direction(yaw, pitch=0.0):
    """Unit vector: yaw in degrees (0 = +z, 90 = +x), pitch above the horizon."""
    a, b = math.radians(yaw), math.radians(pitch)
    return Vector((math.sin(a) * math.cos(b), math.sin(b), math.cos(a) * math.cos(b)))


def place(origin, axis=UP, spin=0.0, scale=1.0):
    """Matrix whose local +y points along `axis`; spin in degrees about it."""
    q = UP.rotation_difference(Vector(axis).normalized())
    return (Matrix.Translation(Vector(origin)) @ q.to_matrix().to_4x4()
            @ Matrix.Rotation(math.radians(spin), 4, 'Y') @ Matrix.Diagonal((scale, scale, scale, 1)))


def frame_out(origin, out, pitch=0.0, roll=0.0):
    """Matrix for shelves: local +z along the horizontal direction `out`, +y up; pitch lifts the rim, roll tilts (degrees)."""
    out = Vector((out[0], 0, out[2])).normalized()
    m = Matrix((UP.cross(out), UP, out)).transposed().to_4x4()
    m.translation = Vector(origin)
    return m @ Matrix.Rotation(math.radians(-pitch), 4, 'X') @ Matrix.Rotation(math.radians(roll), 4, 'Z')


def spline(points, steps):
    """Catmull-Rom through the points, `steps` segments in total (even in parameter)."""
    pts = [Vector(p) for p in points]
    ext = [pts[0] * 2 - pts[1]] + pts + [pts[-1] * 2 - pts[-2]]
    out = []
    for i in range(steps + 1):
        x = i / steps * (len(pts) - 1)
        s = min(int(x), len(pts) - 2)
        u = x - s
        a, b, c, d = ext[s], ext[s + 1], ext[s + 2], ext[s + 3]
        out.append(0.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u ** 3))
    return out


def sample(values, x):
    """Linear lookup in a list of numbers, x = 0..1."""
    x = clamp01(x) * (len(values) - 1)
    i = min(int(x), len(values) - 2)
    return lerp(values[i], values[i + 1], x - i)


def frames(points):
    """(point, x, y, tangent) along a polyline by parallel transport (no flips), x cross y = tangent."""
    pts = [Vector(p) for p in points]
    out, x = [], None
    for i, p in enumerate(pts):
        a, b = pts[max(0, i - 1)], pts[min(len(pts) - 1, i + 1)]
        t = (b - a).normalized()
        if x is None:
            ref = Vector((1, 0, 0)) if abs(t.x) < 0.9 else Vector((0, 0, 1))
            x = (ref - t * ref.dot(t)).normalized()
        else:
            x = (x - t * x.dot(t)).normalized()
        out.append((p, x, t.cross(x), t))
    return out


# ------------------------------------------------------------------ wood
def tube(points, radii, n=8, ridges=0, depth=0.0, twist=0.0, flare=None, tip=True, squash=1.0, base=False):
    """Round shape along a polyline. radii: list sampled over the length. ridges / depth: bark ridges around the
    section, turned by `twist` degrees over the length; k = 1 on a ridge. flare = (height, amount, lobes, phase): root
    buttresses on the first metres. tip / base: close the end / the start with a point (open ends must be buried)."""
    fr = frames(points)
    m = len(fr)
    g = Geo()
    rings = []
    for i, (p, x, y, t) in enumerate(fr):
        s = i / (m - 1)
        r = sample(radii, s)
        ring = []
        for j in range(n):
            a = 2 * math.pi * j / n
            c = math.cos(ridges * a + math.radians(twist) * s) if ridges else 0.0
            rr = r * (1 + depth * c)
            if flare:
                h, amount, lobes, phase = flare
                f = max(0.0, 1 - max(0.0, p.y) / h) ** 2.2
                rr *= 1 + amount * f * (0.35 + 0.65 * max(0.0, math.cos(lobes * a + phase)) ** 1.5)
            g.v.append(p + x * (math.cos(a) * rr) + y * (math.sin(a) * rr * squash))
            g.t.append(s)
            g.k.append(0.5 + 0.5 * c)
            ring.append(len(g.v) - 1)
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        g.f += [(a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]) for j in range(n)]
    if tip:
        p, _, _, t = fr[-1]
        g.v.append(p + t * sample(radii, 1.0) * 0.6)
        g.t.append(1.0)
        g.k.append(0.6)
        e = len(g.v) - 1
        g.f += [(rings[-1][j], rings[-1][(j + 1) % n], e) for j in range(n)]
    if base:
        p, _, _, t = fr[0]
        g.v.append(p - t * sample(radii, 0.0) * 0.4)
        g.t.append(0.0)
        g.k.append(0.4)
        e = len(g.v) - 1
        g.f += [(rings[0][(j + 1) % n], rings[0][j], e) for j in range(n)]
    return g


def roots(count, r0, reach, rng, n=5, steps=4, height=0.45, depth=ROOT_DEPTH, spread=0.35):
    """Root arms: leave the trunk at `height`, hug the ground and dive to -depth. r0 = thickness at the trunk."""
    out = Geo()
    for i in range(count):
        yaw = 360 * i / count + rng.uniform(-1, 1) * 180 / count * spread * 2
        ln = reach * rng.uniform(0.75, 1.25)
        d, side = direction(yaw), direction(yaw + 90) * rng.uniform(-0.25, 0.25) * ln
        pts = spline([UP * height, d * ln * 0.38 + UP * height * 0.45, d * ln * 0.78 + side * 0.5 + UP * 0.02,
                      d * ln + side - UP * depth], steps)
        out.join(tube(pts, [r0, r0 * 0.75, r0 * 0.45, r0 * 0.2], n))
    return out


def skin(nodes, edges, smooth=1, target=0):
    """Welded branch network through the Skin modifier. nodes = [(position, radius)], edges = [(i, j)], node 0 = root.
    smooth = subdivision levels (0 gives square four-sided wood for LODs), target = triangle limit (Decimate).
    t is the distance to the root node over the reach, k the upward side."""
    me = bpy.data.meshes.new("skin")
    me.from_pydata([B(p) for p, _ in nodes], edges, [])
    ob = bpy.data.objects.new("skin", me)
    bpy.context.scene.collection.objects.link(ob)
    mod = ob.modifiers.new("Skin", 'SKIN')
    mod.branch_smoothing = 0.6
    mod.use_smooth_shade = True
    layer = me.skin_vertices[0].data
    for i, (_, r) in enumerate(nodes):
        layer[i].radius = (r, r)
        layer[i].use_root = i == 0
    if smooth:
        sub = ob.modifiers.new("Sub", 'SUBSURF')
        sub.levels = sub.render_levels = smooth
    g = _evaluate(ob, plain=True)
    if target and g.tris() > target:
        g = modify(g, ("decimate", target / g.tris()))
    root = Vector(nodes[0][0])
    reach = max((Vector(p) - root).length for p, _ in nodes) or 1.0
    normals = vertex_normals(g)
    g.t = [clamp01((p - root).length / reach) for p in g.v]
    g.k = [0.5 + 0.5 * q.y for q in normals]
    return g


def vertex_normals(g):
    out = [Vector() for _ in g.v]
    for q in g.f:
        a, b, c = g.v[q[0]], g.v[q[1]], g.v[q[2]]
        nrm = (b - a).cross(c - a)
        for i in q:
            out[i] += nrm
    return [q.normalized() if q.length > 1e-12 else UP.copy() for q in out]


# ------------------------------------------------------------------ foliage
LEAF_SHAPES = {
    "broad": [0.16, 0.72, 1.0, 0.82, 0.42, 0.0], "lance": [0.2, 0.62, 0.9, 0.78, 0.45, 0.0],
    "round": [0.25, 0.85, 1.0, 1.0, 0.75, 0.0], "drop": [0.12, 0.35, 0.7, 1.0, 0.85, 0.0],
    "blade": [0.8, 1.0, 0.9, 0.7, 0.4, 0.0],
}


def leaf(base, along, up, length, width, seg=3, shape="broad", lift=0.12, droop=0.35, fold=0.16, thick=0.03):
    """One thick closed leaf (safe with back-face culling). along = start direction, up = upper side at the base.
    droop bends it towards -y (share of the length at the tip), lift arches it. fold > 0 = roof with a raised midrib
    (6 triangles per segment), fold < 0 = V-fold with a sunken midrib (8). seg = 1 gives a chip (6 triangles). t = along, k = 1 midrib, 0 margin, low below."""
    if seg == 1:
        along, up = Vector(along).normalized(), Vector(up)       # straight to the tip of the bent leaf
        tip = along + (up - along * up.dot(along)).normalized() * lift * 0.81 - UP * droop
        return chip(base, tip, up, length * tip.length, width, abs(fold) + 0.1)
    along, up = Vector(along).normalized(), Vector(up)
    up = (up - along * up.dot(along)).normalized()
    side = along.cross(up)
    base = Vector(base)
    prof = LEAF_SHAPES[shape]
    g = Geo()
    vee = fold < 0
    rows = []
    for i in range(seg):
        s = i / seg
        w = width * 0.5 * sample(prof, s)
        c = base + along * (length * s) + up * (lift * length * math.sin(math.pi * 0.7 * s)) - UP * (droop * length * s * s)
        f = up * (abs(fold) * width * sample(prof, s))
        l, r = c - side * w, c + side * w
        if vee:
            l, r, mid = l + f, r + f, c
            pts, ks = [l, mid, r, c - up * thick * length], [0.45, 1.0, 0.45, 0.0]
        else:
            pts, ks = [l, c + f + up * thick * length * 0.5, r], [0.3, 1.0, 0.3]
        rows.append(len(g.v))
        g.v += pts
        g.t += [s] * len(pts)
        g.k += ks
    c = base + along * length + up * (lift * length * math.sin(math.pi * 0.7)) - UP * (droop * length)
    g.v.append(c)
    g.t.append(1.0)
    g.k.append(0.5)
    e, m = len(g.v) - 1, 4 if vee else 3
    for a, b in zip(rows, rows[1:]):
        g.f += [(a + (j + 1) % m, b + (j + 1) % m, b + j, a + j) for j in range(m)]
    g.f += [(rows[-1] + (j + 1) % m, e, rows[-1] + j) for j in range(m)]
    return g


def chip(base, along, up, length, width, fold=0.25):
    """Cheapest leaf (6 triangles): a folded, closed diamond for canopy edges."""
    along, up = Vector(along).normalized(), Vector(up)
    up = (up - along * up.dot(along)).normalized()
    side = along.cross(up)
    base = Vector(base)
    c = base + along * length * 0.42
    v = [base, c - side * width * 0.5, c + side * width * 0.5, base + along * length, c + up * width * fold]
    return Geo(v, [(0, 4, 1), (1, 4, 3), (3, 4, 2), (2, 4, 0), (0, 1, 2), (1, 3, 2)], [0, 0.4, 0.4, 1, 0.5], [0.4, 0.3, 0.3, 0.6, 1])


def flake(base, along, up, length, width, fold=0.25):
    """Leaf for the far LOD (4 triangles): a closed diamond, folded along its middle. t and k like a chip."""
    along, up = Vector(along).normalized(), Vector(up)
    up = (up - along * up.dot(along)).normalized()
    side = along.cross(up)
    base = Vector(base)
    c = base + along * length * 0.42 - up * width * fold
    v = [base, c - side * width * 0.5, c + side * width * 0.5, base + along * length]
    return Geo(v, [(0, 3, 1), (0, 2, 3), (0, 1, 2), (1, 3, 2)], [0, 0.4, 0.4, 1], [0.7, 0.35, 0.35, 0.7])


def thin(points, count):
    """Indices of the `count` points that keep the shape of a path best (ends included): the far LOD spends its few
    segments where a variant bends most."""
    keep = [0, len(points) - 1]
    while len(keep) < min(count, len(points)):
        worst, at = -1.0, None
        for a, b in zip(keep, keep[1:]):
            d = points[b] - points[a]
            for i in range(a + 1, b):
                q = points[i] - points[a]
                s = clamp01(q.dot(d) / max(1e-9, d.dot(d)))
                off = (q - d * s).length
                if off > worst:
                    worst, at = off, i
        keep = sorted(keep + [at])
    return keep


def rosette(base, axis, count, length, width, rng, pitch=35, seg=3, shape="broad", lift=0.12, droop=0.35, fold=0.16,
            scatter=0.18, spin=0.0, thick=0.03):
    """Ring of leaves around an axis; returns a list of Geos (one per leaf, so each gets its own colour shift)."""
    q = UP.rotation_difference(Vector(axis).normalized())
    out = []
    for i in range(count):
        yaw = spin + 360 * i / count + rng.uniform(-1, 1) * scatter * 300 / count
        p = pitch + rng.uniform(-1, 1) * scatter * 60
        s = 1 + rng.uniform(-1, 1) * scatter
        along, up = q @ direction(yaw, p), q @ direction(yaw + 180, 90 - p)
        out.append(leaf(base, along, up, length * s, width * s, seg, shape, lift, droop, fold, thick))
    return out


def pad(centre, rx, rz, height, rng, n=20, lobes=5, axis=UP, spin=0.0, jag=0.16, rings=5, sag=0.12, rough=0.1, pleat=0.5, peak=0.0):
    """Flat layered crown pad, closed: scalloped, jagged leaf rim, bulging top, hollow underside. k = 0 below .. 1 on
    top, t = distance from the middle. peak raises the middle (domed crowns). n should be even (rim points alternate by `jag`)."""
    # (radius, height, k); the lower rows form the underside
    rows = {5: [(0.0, 0.10, 0.0), (0.58, 0.06, 0.1), (1.0, 0.0, 0.42), (0.86, 0.48, 0.72), (0.5, 0.9, 0.92), (0.0, 1.0, 1.0)],
            4: [(0.0, 0.08, 0.0), (1.0, 0.0, 0.4), (0.82, 0.55, 0.78), (0.4, 0.95, 0.95), (0.0, 1.0, 1.0)],
            3: [(0.0, 0.08, 0.0), (1.0, 0.0, 0.45), (0.62, 0.85, 0.9), (0.0, 1.0, 1.0)]}[rings]
    ph, seed = rng.uniform(0, 6.28), Vector((rng.uniform(0, 50), 0, rng.uniform(0, 50)))
    m = place(centre, axis, spin)
    g = Geo()
    ringi = []
    for ri, (r, h, k) in enumerate(rows):
        if r == 0:
            bump = 0 if ri == 0 else noise.noise(seed) * rough + peak
            g.v.append(m @ Vector((0, height * (h + bump), 0)))
            g.t.append(0.0)
            g.k.append(k)
            ringi.append([len(g.v) - 1])
            continue
        ring = []
        for j in range(n):
            a = 2 * math.pi * j / n
            lobe = abs(math.cos(lobes * a / 2 + ph)) ** 0.7
            edge = r ** 2
            rr = r * (1 - 0.24 * edge * (1 - lobe)) * (1 + rough * noise.noise(seed + Vector((math.sin(a) * 1.7, 0, math.cos(a) * 1.7))))
            if r > 0.95:
                rr *= 1 + (jag if j % 2 == 0 else -jag * 0.6)
            y = h - sag * edge * 1.2 + (0.22 * (lobe - 0.6) if 0.3 < r < 0.95 and k > 0.5 else 0)
            y += rough * 0.8 * noise.noise(seed + Vector((math.sin(a) * 2.3 * r, 5, math.cos(a) * 2.3 * r)))
            if r > 0.95 and j % 2 == 0:
                y -= jag * 0.8
            elif 0.3 < r < 0.95 and k < 0.6:            # pleated underside: the player mostly looks at it from below
                y += pleat * (0.5 if j % 2 else -0.5)
                k += 0.34 * pleat * (0 if j % 2 else 1)
            g.v.append(m @ Vector((math.sin(a) * rr * rx, y * height, math.cos(a) * rr * rz)))
            g.t.append(r)
            if r > 0.95:
                k += 0.22 if j % 2 == 0 else -0.16
            elif k > 0.3:
                k += 0.18 * (lobe - 0.6) + 0.35 * noise.noise(seed + Vector((math.sin(a) * 3.1 * r, 9, math.cos(a) * 3.1 * r)))
            g.k.append(clamp01(k))
            ring.append(len(g.v) - 1)
        ringi.append(ring)
    # rows run from the middle of the underside over the rim to the top; angles run clockwise seen from above
    for a, b in zip(ringi, ringi[1:]):
        for j in range(n):
            j2 = (j + 1) % n
            q = [a[j % len(a)], a[j2 % len(a)], b[j2 % len(b)], b[j % len(b)]]
            u = [x for i, x in enumerate(q) if x not in q[:i]]
            g.f.append(tuple(u))
    return g


# Rows of a Canopy: (radius, height, k, points as a share of the rim points); the first ones form the underside
CANOPY = {
    "near": [(0.0, 0.10, 0.0, 0), (0.36, 0.085, 0.06, 0.5), (0.72, 0.045, 0.2, 1), (1.0, 0.0, 0.42, 1), (0.93, 0.32, 0.6, 1),
             (0.77, 0.64, 0.79, 0.5), (0.5, 0.9, 0.92, 0.5), (0.22, 0.985, 0.98, 0.25), (0.0, 1.0, 1.0, 0)],
    "mid": [(0.0, 0.10, 0.0, 0), (0.64, 0.055, 0.16, 0.5), (1.0, 0.0, 0.42, 1), (0.85, 0.50, 0.72, 0.5), (0.48, 0.91, 0.92, 0.25),
            (0.0, 1.0, 1.0, 0)],
    "far": [(0.0, 0.08, 0.0, 0), (1.0, 0.0, 0.42, 1), (0.76, 0.64, 0.8, 0.7), (0.0, 1.0, 1.0, 0)],
}


class Canopy:
    """Crown pad for trees, same shape as pad() (same random numbers), but the outline is a smooth function of the angle and
    does not depend on the detail: mesh("near", n) and mesh("mid", n) have the same rim point for point, "mid" only has fewer
    points inside. Rows may have different point counts. n = rim points, even (every second one is a leaf tip)."""

    def __init__(self, centre, rx, rz, height, rng, lobes=5, axis=UP, spin=0.0, jag=0.08, sag=0.12, rough=0.1, pleat=0.5,
                 peak=0.0, fine=0.07):
        self.size, self.lobes, self.jag = (rx, height, rz), lobes, jag
        self.sag, self.rough, self.pleat, self.peak, self.fine = sag, rough, pleat, peak, fine
        self.ph, self.seed = rng.uniform(0, 6.28), Vector((rng.uniform(0, 50), 0, rng.uniform(0, 50)))
        self.m = place(centre, axis, spin)

    def noise(self, a, r, scale, row):
        return noise.noise(self.seed + Vector((math.sin(a) * scale * r, row, math.cos(a) * scale * r)))

    def point(self, a, r, h, upper):
        """(position in the space of the pad, lobe value) at the angle a (radians)."""
        lobe = abs(math.cos(self.lobes * a / 2 + self.ph)) ** 0.7
        edge = r ** 2
        rr = r * (1 - 0.24 * edge * (1 - lobe)) * (1 + self.rough * self.noise(a, 1.0, 1.7, 0))
        y = h - self.sag * edge * 1.2 + self.rough * 0.8 * self.noise(a, r, 2.3, 5)
        if upper:
            y += 0.22 * (lobe - 0.6) * min(1.0, r / 0.5) * min(1.0, (1 - r) / 0.14) + self.peak * (1 - r * r)
            y += self.fine * self.noise(a, r, 6.0, 2) * min(1.0, (1 - r) / 0.2) * 1.6
        x, yy, z = self.size
        return Vector((math.sin(a) * rr * x, y * yy, math.cos(a) * rr * z)), lobe

    def mesh(self, level, n, shut=True):
        """level: key of CANOPY. shut = False leaves the underside out, for a dome that sits in another pad."""
        g, rings = Geo(), []
        rows = CANOPY[level]
        rim = next(i for i, q in enumerate(rows) if q[0] == 1.0)
        for ri, (r, h, k0, share) in enumerate(rows):
            if ri < rim and not shut:
                continue
            count = max(3, round(n * share)) if r else 1
            ring = []
            for j in range(count):
                step = 2 * math.pi / count
                a = step * j
                wild = self.noise(a, 9.0, 1.0, 13)              # no two leaves of the rim are alike
                if 0 < ri <= rim and self.jag:
                    a += step * 0.45 * self.noise(a, 9.0, 1.0, 17)
                p, lobe = self.point(a, r, h, ri > rim)
                k = k0
                tip = j % 2 == 0
                if ri == rim:
                    s = 1 + (self.jag * (1 + 0.8 * wild) if tip else -self.jag * (0.6 - 0.5 * wild))
                    p.x, p.z = p.x * s, p.z * s
                    p.y -= self.jag * 0.8 * self.size[1] if tip else 0
                    k += (0.2 if tip else -0.12) if self.jag else 0.04
                elif ri < rim and r > 0.3:                   # pleated underside: the player mostly looks at it from below
                    deep = self.pleat * min(1.0, r / 0.6) * (0.85 + 0.9 * wild)
                    p.y += deep * (-0.65 if tip else 0.15) * self.size[1]
                    k += 0.3 * deep if tip else 0.0
                elif r:
                    if ri == rim + 1 and share == 1 and not tip:  # follows the notch of the rim, else the edge folds over
                        p.x, p.z = p.x * (1 - self.jag * 0.8), p.z * (1 - self.jag * 0.8)
                    k += 0.18 * (lobe - 0.6) + 0.3 * self.noise(a, r, 3.1, 9) + 0.22 * self.noise(a, r, 6.0, 2)
                    if level == "mid" and r > 0.8:                # light and dark tips stand in for the frill of L0
                        k += 0.1 if tip else -0.1
                g.v.append(self.m @ p)
                g.t.append(r)
                g.k.append(clamp01(k))
                ring.append(len(g.v) - 1)
            rings.append(ring)
        for a, b in zip(rings, rings[1:]):
            g.f += stitch(a, b)
        return g

    def top(self, yaw, r):
        """World position on the upper side; yaw in degrees about the axis of the pad, r = share of the radius."""
        rows = [q for q in CANOPY["near"] if q[2] >= 0.42]
        for (r0, h0, *_), (r1, h1, *_) in zip(rows, rows[1:]):
            if r1 <= r <= r0:
                return self.m @ self.point(math.radians(yaw), r, lerp(h1, h0, (r - r1) / (r0 - r1)), True)[0]

    def shingle(self, yaw, r, lift=8.0):
        """(position, direction, normal) of a leaf that lies on the upper side and points down to the rim; lift in degrees."""
        at = self.top(yaw, r)
        along = (self.top(yaw, min(1.0, r + 0.06)) - self.top(yaw, r - 0.06)).normalized()
        nrm = along.cross(self.top(yaw + 5, r) - self.top(yaw - 5, r)).normalized()
        if nrm.dot(self.m.to_3x3() @ UP) < 0:
            nrm = -nrm
        x = math.radians(lift)
        return at, along * math.cos(x) + nrm * math.sin(x), nrm


    def frill(self, r, n, lift=0.05, hang=0.07):
        """Closed row of leaf tips that lies on the upper side at the radius r, like shingles (4n triangles, n even). lift and
        hang (how far the tips reach down) are shares of the radius."""
        g = Geo()
        rows = [q for q in CANOPY["near"] if q[2] >= 0.42]
        k0 = next(lerp(b[2], a[2], (r - b[0]) / (a[0] - b[0])) for a, b in zip(rows, rows[1:]) if b[0] <= r <= a[0])
        wide = self.size[0]
        ring = [[], [], []]
        for j in range(n):
            tip = j % 2 == 0
            a = 2 * math.pi * (j + 0.5) / n
            wild = self.noise(a, 9.0, 1.0, 21)
            yaw = math.degrees(a) + 160 / n * self.noise(a, 9.0, 1.0, 25)
            _, along, nrm = self.shingle(yaw, r - 0.02, 0)
            out = min(0.985, r + (hang * (1 + wild) if tip else -hang * 0.5))
            for i, (p, t, k) in enumerate(((self.top(yaw, out - 0.02) - nrm * wide * 0.08, r, 0.15),
                                           (self.top(yaw, out) + nrm * wide * lift * (1 if tip else 0.7), 1.0, k0 + (0.16 if tip else -0.1)),
                                           (self.top(yaw, r - 0.2) - nrm * wide * 0.05, r, k0 + 0.02))):
                ring[i].append(len(g.v))
                g.v.append(p)
                g.t.append(t)
                g.k.append(clamp01(k))
        for j in range(n):                                       # both sides of a tip split along the line notch - inner point of the tip
            a, b = (j, (j + 1) % n)
            p, q, s, t = ring[0][a], ring[0][b], ring[1][b], ring[1][a]
            g.f += [(p, q, s), (p, s, t)] if j % 2 == 0 else [(p, q, t), (q, s, t)]
        g.f += stitch(ring[1], ring[2])
        return g


def stitch(a, b):
    """Faces between two closed rings of vertex numbers with any point counts, both starting at angle 0. One ring may be a
    single point. Same winding as the rows of pad()."""
    na, nb = len(a), len(b)
    if na == nb:
        return [(a[j], a[(j + 1) % na], b[(j + 1) % nb], b[j]) for j in range(na)]
    if na == 1 or nb == 1:
        return [(a[0], b[(j + 1) % nb], b[j]) for j in range(nb)] if na == 1 else [(a[j], a[(j + 1) % na], b[0]) for j in range(na)]
    out, i, j = [], 0, 0
    while i < na or j < nb:
        if j >= nb or (i < na and (i + 0.5) / na <= (j + 0.5) / nb):
            out.append((a[i % na], a[(i + 1) % na], b[j % nb]))
            i += 1
        else:
            out.append((a[i % na], b[(j + 1) % nb], b[j % nb]))
            j += 1
    return out


def blob(centre, radii, rng, detail=1, rough=0.18, flat=0.0, axis=UP):
    """Lumpy ball (icosphere: detail 0 = 20, 1 = 80, 2 = 320 triangles). flat cuts the lower part. k = upward side."""
    v, f = _ico(detail)
    seed = Vector((rng.uniform(0, 90), rng.uniform(0, 90), rng.uniform(0, 90)))
    rx, ry, rz = radii if not isinstance(radii, (int, float)) else (radii,) * 3
    m = place(centre, axis, rng.uniform(0, 360))
    g = Geo()
    for p in v:
        r = 1 + rough * noise.noise(p * 1.7 + seed) * 2
        y = p.y * r
        if flat and y < 0:
            y *= 1 - flat
        g.v.append(m @ Vector((p.x * r * rx, y * ry, p.z * r * rz)))
        g.t.append(0.5 + 0.5 * p.y)
        g.k.append(0.5 + 0.5 * p.y)
    g.f = list(f)
    return g


_ICO = {}


def _ico(detail):
    if detail in _ICO:
        return _ICO[detail]
    p = (1 + math.sqrt(5)) / 2
    v = [Vector(q).normalized() for q in ((-1, p, 0), (1, p, 0), (-1, -p, 0), (1, -p, 0), (0, -1, p), (0, 1, p),
                                          (0, -1, -p), (0, 1, -p), (p, 0, -1), (p, 0, 1), (-p, 0, -1), (-p, 0, 1))]
    f = [(0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6),
         (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1)]
    for _ in range(detail):
        mid, nf = {}, []

        def m(a, b):
            key = (min(a, b), max(a, b))
            if key not in mid:
                v.append(((v[a] + v[b]) / 2).normalized())
                mid[key] = len(v) - 1
            return mid[key]
        for a, b, c in f:
            x, y, z = m(a, b), m(b, c), m(c, a)
            nf += [(a, x, z), (b, y, x), (c, z, y), (x, y, z)]
        f = nf
    _ICO[detail] = (v, f)
    return v, f


# ------------------------------------------------------------------ mushrooms and lathes
def lathe(profile, n, m=None, wobble=0.0, lobes=0, seed=0.0, arc=360.0):
    """Revolves (r, y) from bottom to top (outside to the right). r = 0 closes with a fan. wobble = radial noise share,
    lobes = scalloped section. t = along the profile, k = 0.5. arc < 360 leaves the shape open at the cut."""
    g, rings = Geo(), []
    full = arc >= 359.9
    count = n if full else n + 1
    for i, (r, y) in enumerate(profile):
        s = i / (len(profile) - 1)
        if r <= 1e-6:
            g.v.append(Vector((0, y, 0)))
            g.t.append(s)
            g.k.append(0.5)
            rings.append([len(g.v) - 1] * count)
            continue
        ring = []
        for j in range(count):
            a = math.radians(arc) * j / n
            rr = r * (1 + wobble * 2 * noise.noise(Vector((math.sin(a) * 1.6 + seed, y * 0.4, math.cos(a) * 1.6))))
            if lobes:
                rr *= 1 - 0.1 * (1 - abs(math.cos(lobes * a / 2 + seed)))
            g.v.append(Vector((math.sin(a) * rr, y, math.cos(a) * rr)))
            g.t.append(s)
            g.k.append(0.5)
            ring.append(len(g.v) - 1)
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        for j in range(n):
            j2 = (j + 1) % count
            q = [a[j], a[j2], b[j2], b[j]]
            u = [x for i, x in enumerate(q) if x not in q[:i]]
            if len(u) > 2:
                g.f.append(tuple(u))
    if m is not None:
        g.move(m)
    return g


CAPS = {
    # upper side from the rim to the middle, unit radius: (r, y)
    "dome": [(0.95, -0.10), (1.0, 0.0), (0.93, 0.2), (0.72, 0.42), (0.4, 0.57), (0.0, 0.63)],
    "flat": [(0.96, -0.07), (1.0, 0.0), (0.9, 0.12), (0.65, 0.22), (0.32, 0.28), (0.0, 0.30)],
    "bell": [(0.97, -0.16), (1.0, -0.04), (0.8, 0.26), (0.55, 0.62), (0.3, 0.92), (0.0, 1.05)],
    "bowl": [(0.95, 0.12), (1.0, 0.22), (0.9, 0.27), (0.62, 0.19), (0.3, 0.11), (0.0, 0.08)],
    "ball": [(0.72, -0.24), (0.95, -0.05), (1.0, 0.25), (0.82, 0.62), (0.45, 0.85), (0.0, 0.93)],
}


def cap_profile(kind, rows=None):
    """Upper side of a cap from the rim to the middle. rows: None = the table, "fine" = rounded, twice the rows."""
    prof = CAPS[kind]
    if rows == "fine":
        curve = [(-prof[-2][0], prof[-2][1])]                   # mirrored at the axis: the middle stays round
        soft = spline([Vector((a, b, 0)) for a, b in prof[1:] + curve], 2 * len(prof[1:]))
        prof = prof[:1] + [(v.x, v.y) for v in soft[:2 * len(prof) - 4]] + prof[-1:]
    elif rows == 3:                                          # far LOD: widest ring, shoulder, middle
        prof = [prof[1], prof[3], prof[-1]]
    elif rows and rows < len(prof):
        keep = sorted({0, 1, len(prof) - 1} | {round(1 + (len(prof) - 2) * i / (rows - 2)) for i in range(rows - 1)})
        prof = [prof[i] for i in keep]
    return prof


def cap(m, r, kind="dome", n=20, gills=0, stem=0.2, wobble=0.05, lobes=0, seed=0.0, rows=None, far=False):
    """Mushroom cap (origin = where the stem meets the gills, local +y up). Returns (upper, gills): t = 0 rim .. 1 middle
    on the upper side; on the gill side k alternates 0 / 1 over the lamellae. gills = number of lamella folds (0 = n);
    far = plain underside of n triangles instead of lamellae."""
    prof = cap_profile(kind, rows)
    top = lathe([(a * r, b * r) for a, b in prof], n, None, wobble, lobes, seed)
    for i, v in enumerate(top.v):
        top.t[i] = clamp01(1 - math.hypot(v.x, v.z) / r)
    if far:
        under = Geo([Vector(v) for v in top.v[:n]] + [Vector((0, 0, 0))], [(n, (j + 1) % n, j) for j in range(n)], [0.0] * n + [1.0], [0.5] * (n + 1))
        return top.move(m), under.move(m)
    g = Geo()
    count = 2 * (gills or n // 2)
    rim_r, rim_y = prof[0]
    for ring, (rr, y) in enumerate(((rim_r, rim_y), (max(stem * 1.05, rim_r * 0.55), rim_y * 0.55 + 0.02), (stem * 0.7, 0.0))):
        for j in range(count):
            a = 2 * math.pi * j / count
            w = 1 + wobble * 2 * noise.noise(Vector((math.sin(a) * 1.6 + seed, rim_y * r * 0.4, math.cos(a) * 1.6)))
            if lobes:
                w *= 1 - 0.1 * (1 - abs(math.cos(lobes * a / 2 + seed)))
            low = (0.0 if ring == 0 else 0.075) * (1 if j % 2 else -0.2)
            if ring == 0:                                # exactly on the edge of the upper side: no gap at the rim
                x = j * n / count
                g.v.append(top.v[int(x)].lerp(top.v[(int(x) + 1) % n], x - int(x)))
                g.t.append(0.0)
                g.k.append(float(j % 2))
                continue
            g.v.append(Vector((math.sin(a) * rr * w * r, (y - low) * r, math.cos(a) * rr * w * r)))
            g.t.append(ring / 2)
            g.k.append(float(j % 2))
    for ring in range(2):
        for j in range(count):
            a, b = ring * count + j, ring * count + (j + 1) % count
            g.f.append((b, a, a + count, b + count))
    return top.move(m), g.move(m)


def cap_point(kind, r, share, yaw, rows=None):
    """Point and normal on the upper side of a cap in its local space; share = radius share 0..1, rows as in cap()."""
    prof = cap_profile(kind, rows)[1:]
    for (r0, y0), (r1, y1) in zip(prof, prof[1:]):
        if r1 <= share <= r0:
            u = (share - r1) / max(1e-6, r0 - r1)
            y = lerp(y1, y0, u)
            slope = Vector((-(y0 - y1), r0 - r1))
            break
    else:
        y, slope = prof[-1][1], Vector((0, 1))
    slope.normalize()
    d = direction(yaw)
    return d * share * r + UP * y * r, (d * slope.x + UP * slope.y).normalized()


def dot(m, pos, nrm, size, n=7, high=0.28):
    """Raised spot on a cap (n triangles)."""
    q = m @ place(Vector(pos) - Vector(nrm) * size * 0.25, nrm)
    v = [q @ Vector((math.sin(2 * math.pi * j / n) * size, 0, math.cos(2 * math.pi * j / n) * size)) for j in range(n)]
    v.append(q @ Vector((0, size * (high + 0.22), 0)))
    return Geo(v, [(j, (j + 1) % n, n) for j in range(n)], [0.0] * n + [1.0], [0.4] * n + [1.0])


def bracket(m, r, thick, rng, n=9, rows=3, arc=200.0, sag=0.15):
    """Shelf fungus: half disc growing out of a trunk. Origin = on the trunk, local +z outwards, +y up. t = 0 at the
    trunk .. 1 at the rim (growth bands), k = 1 upper side, 0 pore side. Closed."""
    g = Geo()
    seed = rng.uniform(0, 50)
    lower = max(1, rows // 2)
    # (share of the radius, height, t, k): bulging upper side, blunt rim, pore side
    out = [(i / rows) ** 0.6 for i in range(rows + 1)]           # rows crowd towards the rim, for narrow growth bands
    section = [(s, thick * (0.16 + 0.5 * (1 - s ** 2.4) + (0.07 if i % 2 else -0.03)), s, 1.0) for i, s in enumerate(out)]
    section += [(i / lower * (0.96 if i == lower else 1), -thick * (0.2 + 0.8 * (1 - (i / lower) ** 1.5)), i / lower, 0.0)
                for i in range(lower, -1, -1)]
    grid = []
    for s, y, t, k in section:
        line = []
        for j in range(n + 1):
            a = math.radians(-arc / 2 + arc * j / n)
            rr = r * s * (1 + 0.26 * noise.noise(Vector((math.sin(a) * 1.8 + seed, 0, math.cos(a) * 1.8))))
            line.append(len(g.v))
            g.v.append(m @ Vector((math.sin(a) * rr, y - sag * r * s * s * 0.5, math.cos(a) * rr)))
            g.t.append(t)
            g.k.append(k)
        grid.append(line)
    for a, b in zip(grid, grid[1:]):
        g.f += [(a[j], b[j], b[j + 1], a[j + 1]) for j in range(n)]
    flat = [Vector((s, y, 0)) for s, y, _, _ in section]          # close both cuts next to the trunk; the section is not convex
    for tri in geometry.tessellate_polygon([flat]):
        a, b, c = tri
        if (flat[b] - flat[a]).cross(flat[c] - flat[a]).z > 0:
            b, c = c, b
        g.f += [(grid[a][n], grid[b][n], grid[c][n]), (grid[c][0], grid[b][0], grid[a][0])]
    return clean(g)


def clean(g, dist=1e-4):
    """Merges coincident vertices and drops degenerate faces."""
    seen, remap, out = {}, [], Geo()
    for i, p in enumerate(g.v):
        key = (round(p.x / dist / 5), round(p.y / dist / 5), round(p.z / dist / 5))
        if key not in seen:
            seen[key] = len(out.v)
            out.v.append(p)
            out.t.append(g.t[i])
            out.k.append(g.k[i])
        remap.append(seen[key])
    for q in g.f:
        u = []
        for i in q:
            if remap[i] not in u:
                u.append(remap[i])
        if len(u) > 2:
            out.f.append(tuple(u))
    return out


# ------------------------------------------------------------------ vines
def along_curve(geo, points, count, spacing=None):
    """Repeats a part along a path with the Array and Curve modifiers. geo is modelled along local +z, starting at the
    origin; spacing defaults to the path length / count."""
    pts = [Vector(p) for p in points]
    total = sum((b - a).length for a, b in zip(pts, pts[1:]))
    step = spacing or total / count
    cu = bpy.data.curves.new("path", 'CURVE')
    cu.dimensions = '3D'
    cu.twist_mode = 'MINIMUM'
    sp = cu.splines.new('POLY')
    sp.points.add(len(pts) - 1)
    for i, p in enumerate(pts):
        sp.points[i].co = (*B(p), 1)
    path = bpy.data.objects.new("path", cu)
    bpy.context.scene.collection.objects.link(path)
    ob = _object(geo)
    arr = ob.modifiers.new("Array", 'ARRAY')
    arr.fit_type = 'FIXED_COUNT'
    arr.count = count
    arr.use_relative_offset = False
    arr.use_constant_offset = True
    arr.constant_offset_displace = B((0, 0, step))
    crv = ob.modifiers.new("Curve", 'CURVE')
    crv.object = path
    crv.deform_axis = 'NEG_Y'
    out = _evaluate(ob)
    bpy.data.objects.remove(path)
    bpy.data.curves.remove(cu)
    return out


def hang(start, length, rng, sway=0.12, steps=3):
    """Points of a hanging vine."""
    p = Vector(start)
    a = rng.uniform(0, 360)
    return [p + direction(a) * (math.sin(i / steps * 2.4) * sway * length) - UP * (length * i / steps) for i in range(steps + 1)]


# ------------------------------------------------------------------ modifiers
ATTRS = ("t", "k")


def _object(g, extra=None):
    """Geo -> linked Blender object with its values as point attributes."""
    me = bpy.data.meshes.new("tmp")
    me.from_pydata([B(p) for p in g.v], [], [tuple(reversed(q)) for q in g.f])
    for name in ATTRS:
        me.attributes.new(name, 'FLOAT', 'POINT').data.foreach_set("value", getattr(g, name))
    for name, values in (extra or {}).items():
        me.attributes.new(name, 'FLOAT', 'POINT').data.foreach_set("value", values)
    ob = bpy.data.objects.new("tmp", me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def _evaluate(ob, plain=False, extra=()):
    """Applies the modifiers of a temporary object, removes it and returns a Geo (and the extra attributes)."""
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    ev = ob.evaluated_get(dg)
    me = ev.to_mesh()
    g = Geo([U(v.co) for v in me.vertices], [tuple(reversed(p.vertices)) for p in me.polygons])
    more = {}
    if not plain:
        for name in ATTRS + tuple(extra):
            data = [0.0] * len(me.vertices)
            me.attributes[name].data.foreach_get("value", data)
            if name in ATTRS:
                setattr(g, name, data)
            else:
                more[name] = data
    ev.to_mesh_clear()
    src = ob.data
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(src)
    return (g, more) if extra else g


def modify(g, *stack, extra=None):
    """Runs a stack of Blender modifiers over a Geo and applies it. Entries:
      ("displace", strength, size, seed)       noise in all three directions, continuous in space: joined parts stay joined
      ("bump", strength, size, seed)           noise along the normals (closed lumps)
      ("bend", degrees, yaw)                   SimpleDeform bend over the full height, towards yaw
      ("twist", degrees) ("taper", factor)     SimpleDeform about the vertical axis
      ("decimate", ratio)                      Decimate collapse
    `extra` = {name: values per vertex}; then returns (Geo, extra)."""
    ob = _object(g, extra)
    helpers = []
    for i, (kind, *a) in enumerate(stack):
        if kind in ("displace", "bump"):
            strength, size, seed = a
            tex = bpy.data.textures.new("noise", 'CLOUDS')
            tex.noise_scale = size
            tex.noise_depth = 1
            tex.cloud_type = 'COLOR'
            rnd = random.Random("tex%s" % seed)
            at = bpy.data.objects.new("texspace", None)
            at.location = [rnd.uniform(-60, 60) for _ in range(3)]
            bpy.context.scene.collection.objects.link(at)
            helpers.append((at, tex))
            mod = ob.modifiers.new("Displace%d" % i, 'DISPLACE')
            mod.texture = tex
            mod.texture_coords = 'OBJECT'
            mod.texture_coords_object = at
            mod.strength = strength
            mod.mid_level = 0.5
            mod.direction = 'RGB_TO_XYZ' if kind == "displace" else 'NORMAL'
        elif kind in ("bend", "twist", "taper"):
            mod = ob.modifiers.new("Deform%d" % i, 'SIMPLE_DEFORM')
            mod.deform_method = kind.upper()
            if kind == "taper":
                mod.factor = a[0]
                mod.deform_axis = 'Z'
            else:
                mod.angle = math.radians(a[0])
                mod.deform_axis = 'X' if kind == "bend" else 'Z'
            at = bpy.data.objects.new("axis", None)
            if kind == "bend":
                # the bend turns +z towards +y of the helper object; Unity yaw -> Blender heading
                d = B(direction(a[1]))
                at.rotation_euler = (0, 0, math.atan2(-d.x, d.y))
            bpy.context.scene.collection.objects.link(at)
            mod.origin = at
            helpers.append((at, None))
        elif kind == "decimate":
            mod = ob.modifiers.new("Decimate%d" % i, 'DECIMATE')
            mod.ratio = min(1.0, a[0])
            mod.use_collapse_triangulate = True
        else:
            raise ValueError("unknown modifier " + kind)
    out = _evaluate(ob, extra=tuple(extra) if extra else ())
    for at, tex in helpers:
        bpy.data.objects.remove(at)
        if tex:
            bpy.data.textures.remove(tex)
    return out


# ------------------------------------------------------------------ plant
_NEAR = {}      # (species, variant) -> corners before the modifier stack and scale of L0, see Plant.finish()


class Plant:
    """One mesh of a species. lod 0..2, variant 1..6; every variant has a mesh of its own at every level."""

    def __init__(self, species, variant, lod, height, small=False):
        self.species, self.variant, self.lod, self.small = species, variant, lod, small
        self.H = float(height)
        self.geo = Geo()
        self.col, self.cls, self.bend = [], [], []
        self.stack = []
        self.calls = 0
        self.colliders = []
        self.sharp = 38.0
        self.ao = (1.6, 0.85)           # reach in metres, strength
        self.fit = True                 # scale so that the top sits exactly at H
        self.budget = BUDGET["small" if small else "tree"][lod]

    def rng(self, tag=""):
        """Random stream of its own per tag: the same in every LOD, however many numbers another part used."""
        return random.Random("%s/%d/%s" % (self.species, self.variant, tag))

    def pick(self, *values):
        """One value per variant (six), or per detail level when three are given."""
        return values[self.variant - 1] if len(values) == VARIANTS else values[self.lod]

    def q(self, l0, l1, l2):
        """Detail by LOD."""
        return (l0, l1, l2)[self.lod]

    def add(self, geo, colour, cls=LEAF, flex=0.0, anchor=None, jitter=0.0, tag=None):
        """colour: palette key, rgb, or f(v, t, k). flex: extra bend weight at t = 1 (leaf tips, hanging vines).
        anchor: height of the attachment; the whole part bends like that point (hanging parts). jitter: colour scatter;
        tag names the part, so that it keeps the same shift in every LOD (default: running number of the add call)."""
        if isinstance(geo, (list, tuple)):
            for i, g in enumerate(geo):
                self.add(g, colour, cls, flex, anchor, jitter, "%s.%d" % (tag, i) if tag else None)
            return self
        self.calls += 1
        r = self.rng("jitter%s" % (tag or self.calls))
        s = (r.uniform(-1, 1), r.uniform(-1, 1))
        for v, t, k in zip(geo.v, geo.t, geo.k):
            c = colour(v, t, k) if callable(colour) else rgb(colour)
            self.col.append(shift(c, s, jitter) if jitter else c)
            self.cls.append(float(cls))
            y = v.y if anchor is None else anchor
            self.bend.append(min(1.0, clamp01(y / self.H) ** 1.4 * 0.85 + flex * t * 0.3))
        self.geo.join(geo)
        return self

    def deform(self, *stack):
        """Modifiers for the whole plant (see modify); run in finish(), the same for every LOD."""
        self.stack += stack

    def collider(self, x, z, radius, height):
        """Vertical capsule for the game, before the modifier stack."""
        self.colliders.append([x, z, radius, height])

    def finish(self):
        extra = {"r": [c[0] for c in self.col], "g": [c[1] for c in self.col], "b": [c[2] for c in self.col],
                 "cls": self.cls, "bend": self.bend}
        g = self.geo
        near = _NEAR.get((self.species, self.variant)) if self.lod else None
        if self.stack:
            # bend, twist and taper work over the bounding box: the coarser levels borrow the box of L0 as loose points,
            # otherwise every level bends by another amount and the outlines drift apart
            n = len(g.v)
            box = near[0] if near else _corners(g.v)
            g.v = g.v + box
            for name in ATTRS:
                setattr(g, name, getattr(g, name) + [0.0] * len(box))
            g, extra = modify(g, *self.stack, extra={key: q + [0.0] * len(box) for key, q in extra.items()})
            g.v, g.t, g.k = g.v[:n], g.t[:n], g.k[:n]
            extra = {key: q[:n] for key, q in extra.items()}
        else:
            box = []
        n = g.tris()
        if n > self.budget:
            print("[pflanzen] %s V%d L%d: %d > %d triangles, decimating" % (self.species, self.variant, self.lod, n, self.budget))
            g, extra = modify(g, ("decimate", (self.budget - 6) / n), extra=extra)
        if self.fit:
            s = self.H / max(p.y for p in g.v)
            wide = near[1] if near else s                     # as wide as L0; the height only follows if the top would be off
            s = wide if abs(wide / s - 1) < 0.025 else s
            g.v = [Vector((p.x * wide, p.y * s, p.z * wide)) for p in g.v]
            if self.lod == 0:
                _NEAR[self.species, self.variant] = box, s
            self.colliders = [[c * s for c in q] for q in self.colliders]
        low = min(p.y for p in g.v)
        if low < 0:
            for p in g.v:
                if p.y < 0:
                    p.y *= ROOT_DEPTH / -low
        ao = bake_ao(g, *self.ao)
        top = max(extra["bend"]) or 1.0
        name = self.name()
        me = bpy.data.meshes.new(name)
        me.from_pydata([B(p) for p in g.v], [], [tuple(reversed(q)) for q in g.f])
        me.validate()
        for p in me.polygons:
            p.use_smooth = True
        me.set_sharp_from_angle(angle=math.radians(self.sharp))
        me.materials.append(material())
        uv0, uv1 = me.uv_layers.new(name="UVMap"), me.uv_layers.new(name="Surface")
        idx = [0] * len(me.loops)
        me.loops.foreach_get("vertex_index", idx)
        col = me.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
        cols, a, b = [], [], []
        for i in idx:
            cols += (clamp01(extra["r"][i]), clamp01(extra["g"][i]), clamp01(extra["b"][i]), ao[i])
            a += (g.v[i].x * 0.1, g.v[i].y * 0.1)
            b += (round(extra["cls"][i]), 0.0 if g.v[i].y <= 0 else clamp01(extra["bend"][i] / top))
        col.data.foreach_set("color_srgb", cols)
        uv0.data.foreach_set("uv", a)
        uv1.data.foreach_set("uv", b)
        me.color_attributes.active_color = col
        me.uv_layers.active = uv0
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob

    def name(self):
        return "%s_V%d__L%d" % (self.species, self.variant, self.lod)


def _corners(pts):
    lo, hi = [[f(p[i] for p in pts) for i in range(3)] for f in (min, max)]
    return [Vector((x, y, z)) for x in (lo[0], hi[0]) for y in (lo[1], hi[1]) for z in (lo[2], hi[2])]


# ------------------------------------------------------------------ ambient occlusion
def _hemisphere(n):
    out = []
    for i in range(n):
        z = 1 - (i + 0.5) / n
        r = math.sqrt(max(0, 1 - z * z))
        a = i * math.pi * (3 - math.sqrt(5))
        out.append(Vector((math.cos(a) * r, math.sin(a) * r, max(0.1, z))).normalized())
    return out


def bake_ao(g, reach=1.6, strength=0.85, rays=20):
    """Occlusion per vertex (1 = open), against the plant itself and the ground."""
    bvh = BVHTree.FromPolygons(g.v, g.f, all_triangles=False)
    nrm = vertex_normals(g)
    dirs = _hemisphere(rays)
    out = []
    for p, n in zip(g.v, nrm):
        x = n.orthogonal().normalized()
        y = n.cross(x)
        o = p + n * 0.02
        hit = 0.0
        for d in dirs:
            w = x * d.x + y * d.y + n * d.z
            loc, _, _, dist = bvh.ray_cast(o, w, reach)
            if loc is None and w.y < -0.05 and o.y > 0:
                dist = o.y / -w.y
                loc = dist < reach or None
            if loc is not None:
                hit += 1 - dist / reach * 0.7
        out.append(max(0.12, 1 - strength * hit / rays))
    return out


# ------------------------------------------------------------------ scene
def material():
    """Review material: vertex colour x occlusion. In the game the flora shader reads the vertex data."""
    m = bpy.data.materials.get(MATERIAL)
    if m:
        return m
    m = bpy.data.materials.new(MATERIAL)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    bsdf.inputs["Roughness"].default_value = 0.85
    bsdf.inputs["Specular IOR Level"].default_value = 0.2
    c = nt.nodes.new("ShaderNodeVertexColor")
    c.layer_name = "Col"
    ao = nt.nodes.new("ShaderNodeMath")
    ao.operation = 'MULTIPLY_ADD'
    ao.inputs[1].default_value, ao.inputs[2].default_value = 0.85, 0.15
    nt.links.new(c.outputs["Alpha"], ao.inputs[0])
    mul = nt.nodes.new("ShaderNodeVectorMath")
    mul.operation = 'SCALE'
    nt.links.new(c.outputs["Color"], mul.inputs[0])
    nt.links.new(ao.outputs[0], mul.inputs["Scale"])
    nt.links.new(mul.outputs[0], bsdf.inputs["Base Color"])
    # glowing parts (class 7) shine a little in the review render
    uv = nt.nodes.new("ShaderNodeUVMap")
    uv.uv_map = "Surface"
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(uv.outputs[0], sep.inputs[0])
    cmp = nt.nodes.new("ShaderNodeMath")
    cmp.operation = 'COMPARE'
    cmp.inputs[1].default_value, cmp.inputs[2].default_value = GLOW, 0.4
    nt.links.new(sep.outputs["X"], cmp.inputs[0])
    nt.links.new(c.outputs["Color"], bsdf.inputs["Emission Color"])
    nt.links.new(cmp.outputs[0], bsdf.inputs["Emission Strength"])
    return m


def clear():
    for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.materials, bpy.data.curves, bpy.data.cameras, bpy.data.lights,
                 bpy.data.textures):
        for item in list(coll):
            coll.remove(item)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)
