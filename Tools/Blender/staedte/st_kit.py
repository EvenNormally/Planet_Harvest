"""Planet Harvest · ruin kit of the vanished coast civilisation (Blender 5.x, headless, stand-alone, no textures).

Shared by hafen.py, schleuse.py, hochstadt.py and wildnis.py. Conventions:

  * every number is UNITY space: metres, x right, y up, z forward (front / door side); origin = middle of the footprint
    on the ground line (y = 0). B() maps to Blender (-x, -z, y); the FBX export turns it back;
  * a model is built three times (LOD 0, 1, 2) by the same function; the shapes thin themselves out (see cur_lod());
  * wall blocks work in a WALL FRAME: x along the wall, y up, z = outward normal, wall face at z = 0. Seen from outside
    +x of the frame points to the LEFT (Unity is left-handed); front wall: frame x = model x;
  * vertex colour "Col" (sRGB, alpha = baked ambient occlusion) plus the UV set "Surface" (u = Field Finish class + 1,
    v = edge mask) carry the whole look. Everything but the glow shares one material slot.
"""
import math
import os
import random
import re
import sys
from contextlib import contextmanager

import bpy
from mathutils import Euler, Matrix, Vector, noise
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
PROJECT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(HERE, "out")
sys.path.insert(0, os.path.normpath(os.path.join(HERE, "..", "common")))
from mesh_clean import Sources  # noqa: E402  (which line drew a face: read by the audit, never exported)

# ------------------------------------------------------------------ Field Finish classes (0-based, uv1.x = class + 1)
MATTE, ROCK, PAINTED, JOINT, BRASS, GLASS, CRYSTAL, WOODC, FOLIAGE, WET = range(10)

# colour key: (sRGB, class). Old names of coast_common.py keep their values.
PALETTE = {
    "stone": ((0.60, 0.53, 0.68), MATTE),          # coast_stone, violet-grey masonry (main)
    "stone_light": ((0.72, 0.65, 0.79), MATTE),    # worn top faces, dressed courses, steps
    "stone_dark": ((0.42, 0.37, 0.50), MATTE),     # joints, recesses, foundation
    "stone_deep": ((0.28, 0.24, 0.36), MATTE),     # dark interior
    "stone_warm": ((0.66, 0.54, 0.62), MATTE),     # single warmer blocks
    "bronze": ((0.90, 0.69, 0.30), BRASS),
    "bronze_dark": ((0.64, 0.44, 0.16), BRASS),
    "copper": ((0.26, 0.62, 0.56), PAINTED),       # roof sheets, completely turned green
    "verdigris": ((0.33, 0.74, 0.64), MATTE),      # patina accent
    "moss": ((0.68, 0.80, 0.22), FOLIAGE),
    "leaf": ((0.42, 0.66, 0.20), FOLIAGE),         # vines
    "leaf_teal": ((0.16, 0.62, 0.58), FOLIAGE),    # broad leaves
    "root": ((0.50, 0.36, 0.27), WOODC),
    "root_dark": ((0.37, 0.26, 0.21), WOODC),
    "wood": ((0.55, 0.38, 0.26), WOODC),           # hull_wood
    "wood_dark": ((0.38, 0.26, 0.19), WOODC),
    "wood_pale": ((0.70, 0.56, 0.42), WOODC),
    "sediment": ((0.85, 0.47, 0.18), MATTE),
    "sediment_dark": ((0.62, 0.32, 0.14), MATTE),
    "tile_red": ((0.80, 0.40, 0.30), MATTE),
    "tile_dark": ((0.58, 0.28, 0.24), MATTE),
    "plaster": ((0.80, 0.70, 0.66), MATTE),        # inner walls, pale render
    "cloth": ((0.78, 0.36, 0.34), MATTE),
    "rope": ((0.72, 0.60, 0.40), WOODC),
    "dark": ((0.14, 0.12, 0.19), JOINT),
    "glass": ((0.55, 0.80, 0.86), GLASS),
    "glow_lines": ((0.30, 0.90, 1.00), CRYSTAL),   # the three water-level lines
    "glow_cyan": ((0.30, 0.90, 1.00), CRYSTAL),
    "glow_amber": ((1.00, 0.72, 0.28), CRYSTAL),
}
STONE, STONE_L, STONE_D, STONE_DEEP, STONE_W = "stone", "stone_light", "stone_dark", "stone_deep", "stone_warm"
BRONZE, BRONZE_D, COPPER, PATINA = "bronze", "bronze_dark", "copper", "verdigris"
MOSS, LEAF, TEAL, ROOT, WOOD, WOOD_D, WOOD_P = "moss", "leaf", "leaf_teal", "root", "wood", "wood_dark", "wood_pale"
STONES = (STONE, STONE_L, STONE_D, STONE_DEEP, STONE_W, "plaster", "tile_red", "tile_dark")

FOUNDATION = 3.0
# Shapes whose diagonal is smaller than this vanish in LOD 0 / 1 / 2 unless keep=True.
CULL = (0.0, 0.55, 1.7)

_LOD = 0


def cur_lod():
    return _LOD


def set_lod(lod):
    global _LOD
    _LOD = lod


def rng(*key):
    """Deterministic random stream for a key (the same in every LOD and every run)."""
    return random.Random("|".join(str(k) for k in key))


# ------------------------------------------------------------------ space
def B(v):
    """Unity (x, y, z) -> Blender (-x, -z, y). Mirrors, therefore finish() reverses the winding."""
    return Vector((-v[0], -v[2], v[1]))


def U(v):
    return Vector((-v[0], v[2], -v[1]))


def trs(pos=(0, 0, 0), rot=(0, 0, 0), size=(1, 1, 1)):
    """Unity-style matrix (degrees, order Z, X, Y)."""
    r = Euler(tuple(math.radians(a) for a in rot), 'ZXY').to_matrix().to_4x4()
    return Matrix.Translation(Vector(pos)) @ r @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))


def frame(origin, x, y, z):
    m = Matrix((Vector(x), Vector(y), Vector(z))).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def wall_frame(origin, normal):
    """Wall frame at `origin` (a point on the wall face, middle of the wall, at its foot) looking along `normal`."""
    z = Vector(normal).normalized()
    return frame(origin, Vector((0, 1, 0)).cross(z).normalized(), (0, 1, 0), z)


def axis_frame(origin, axis):
    """Frame whose local +y points along `axis` (lathes turn around local y)."""
    y = Vector(axis).normalized()
    ref = Vector((0, 0, 1)) if abs(y.z) < 0.9 else Vector((1, 0, 0))
    x = y.cross(ref).normalized()
    return frame(origin, x, y, x.cross(y).normalized())


FRONT, RIGHT, BACK, LEFT = 0, 1, 2, 3


def outline_rect(hx, hz, ch=0.0):
    """Footprint outline (x, z), edge 0 = front (+z), 1 = right (+x), 2 = back, 3 = left. With ch > 0 the corners are
    chamfered and the edges are front, front-right, right, back-right, back, back-left, left, front-left."""
    if ch <= 0:
        return [(-hx, hz), (hx, hz), (hx, -hz), (-hx, -hz)]
    return [(-hx + ch, hz), (hx - ch, hz), (hx, hz - ch), (hx, -hz + ch), (hx - ch, -hz), (-hx + ch, -hz),
            (-hx, -hz + ch), (-hx, hz - ch)]


def outline_ngon(r, n=8, start=None):
    """Regular n-gon of inner radius r, edge 0 faces the front."""
    R = r / math.cos(math.pi / n)
    a0 = -math.pi / n if start is None else math.radians(start)
    return [(R * math.sin(a0 + 2 * math.pi * k / n), R * math.cos(a0 + 2 * math.pi * k / n)) for k in range(n)]


def edges_of(outline, y=0.0, inset=0.0):
    """[(wall frame, width)] of every edge of an outline (faces outward). inset > 0 moves the faces inwards."""
    out = []
    n = len(outline)
    for i in range(n):
        a, b = Vector((outline[i][0], y, outline[i][1])), Vector((outline[(i + 1) % n][0], y, outline[(i + 1) % n][1]))
        d = (b - a)
        normal = d.normalized().cross(Vector((0, 1, 0)))
        out.append((wall_frame((a + b) / 2 - normal * inset, normal), d.length))
    return out


# ------------------------------------------------------------------ plain geometry: (verts, faces)
def geo_box():
    v = [(x, y, z) for x in (-.5, .5) for y in (-.5, .5) for z in (-.5, .5)]
    return v, [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]


def geo_chamfer_box(size, c):
    """Box with all twelve edges cut by c (44 triangles)."""
    hx, hy, hz = (s / 2 for s in size)
    c = min(c, hx * 0.9, hy * 0.9, hz * 0.9)
    v, idx = [], {}
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                for ax, p in enumerate(((sx * hx, sy * (hy - c), sz * (hz - c)), (sx * (hx - c), sy * hy, sz * (hz - c)),
                                        (sx * (hx - c), sy * (hy - c), sz * hz))):
                    idx[(sx, sy, sz, ax)] = len(v)
                    v.append(p)
    f = []
    for s in (-1, 1):
        f.append([idx[(s, a, b, 0)] for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        f.append([idx[(a, s, b, 1)] for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        f.append([idx[(a, b, s, 2)] for a, b in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
        for t in (-1, 1):
            f.append([idx[(s, t, -1, 0)], idx[(s, t, 1, 0)], idx[(s, t, 1, 1)], idx[(s, t, -1, 1)]])
            f.append([idx[(s, -1, t, 0)], idx[(s, 1, t, 0)], idx[(s, 1, t, 2)], idx[(s, -1, t, 2)]])
            f.append([idx[(-1, s, t, 1)], idx[(1, s, t, 1)], idx[(1, s, t, 2)], idx[(-1, s, t, 2)]])
            for w in (-1, 1):
                f.append([idx[(s, t, w, 0)], idx[(s, t, w, 1)], idx[(s, t, w, 2)]])
    return v, outward(v, f)


def outward(v, f):
    """Winds every face of a convex shape round the origin outwards."""
    out = []
    for q in f:
        a, b, c = (Vector(v[i]) for i in q[:3])
        out.append(list(q) if (b - a).cross(c - a).dot(a) > 0 else list(q)[::-1])
    return out


def geo_lathe(profile, n=16, a0=0.0, a1=360.0, closed=False):
    """(r, y) points turned around local y, angle 0 = +z, 90 = +x. closed: the profile is a loop (rings)."""
    full = a1 - a0 >= 359.999
    count = n if full else n + 1
    verts, faces, rings = [], [], []
    for r, y in profile:
        if r <= 1e-6:
            verts.append((0.0, y, 0.0))
            rings.append([len(verts) - 1] * count)
            continue
        ring = []
        for k in range(count):
            a = math.radians(a0 + (a1 - a0) * k / n)
            verts.append((r * math.sin(a), y, r * math.cos(a)))
            ring.append(len(verts) - 1)
        rings.append(ring)
    pairs = list(zip(rings, rings[1:])) + ([(rings[-1], rings[0])] if closed else [])
    for ra, rb in pairs:
        for k in range(n):
            k2 = (k + 1) % count
            q = []
            for i in (ra[k], ra[k2], rb[k2], rb[k]):
                if i not in q:
                    q.append(i)
            if len(q) > 2:
                faces.append(q)
    if full and not closed:
        if profile[0][0] > 1e-6:
            faces.append(list(reversed(rings[0])))
        if profile[-1][0] > 1e-6:
            faces.append(list(rings[-1]))
    if not full:
        faces.append([r[0] for r in rings])                 # end caps look away from the arc
        faces.append([r[-1] for r in rings][::-1])
    return verts, faces


def poly_area(poly):
    return sum(poly[i - 1][0] * poly[i][1] - poly[i][0] * poly[i - 1][1] for i in range(len(poly))) / 2


def poly_inset(poly, d):
    """Inset of a counter-clockwise polygon (mitred)."""
    out, n = [], len(poly)
    for i in range(n):
        p0, p1, p2 = Vector(poly[i - 1]), Vector(poly[i]), Vector(poly[(i + 1) % n])
        e0, e1 = (p1 - p0).normalized(), (p2 - p1).normalized()
        n0, n1 = Vector((-e0.y, e0.x)), Vector((-e1.y, e1.x))
        bis = n0 + n1
        bis = bis.normalized() if bis.length > 1e-6 else n0
        q = p1 + bis * (d / max(0.35, bis.dot(n0)))
        out.append((q.x, q.y))
    return out


def geo_prism(poly, z0, z1, c=0.0, c_back=0.0, back=True):
    """Polygon (x, y) extruded from z0 to z1; c / c_back chamfer the front (z1) / back edge."""
    if poly_area(poly) < 0:
        poly = poly[::-1]
    n = len(poly)
    loops = []
    if c_back > 0:
        loops += [(poly_inset(poly, c_back), z0), (poly, z0 + c_back)]
    else:
        loops += [(poly, z0)]
    if c > 0:
        loops += [(poly, z1 - c), (poly_inset(poly, c), z1)]
    else:
        loops += [(poly, z1)]
    verts = [(x, y, z) for p, z in loops for x, y in p]
    faces = []
    for k in range(len(loops) - 1):
        a, b = k * n, (k + 1) * n
        faces += [(a + i, a + (i + 1) % n, b + (i + 1) % n, b + i) for i in range(n)]
    if back:
        faces.append(tuple(range(n - 1, -1, -1)))
    faces.append(tuple(range(len(verts) - n, len(verts))))
    return verts, faces


def geo_sweep(points, section, closed=False, up=(0, 1, 0), scales=None, caps=True):
    """Counter-clockwise 2D section swept along a polyline, mitred; section y follows `up`."""
    pts = [Vector(p) for p in points]
    k, upv = len(section), Vector(up)
    verts, faces = [], []
    m = len(pts)
    for i, p in enumerate(pts):
        d0 = (p - pts[i - 1]).normalized() if (i or closed) else None
        d1 = (pts[(i + 1) % m] - p).normalized() if (i < m - 1 or closed) else None
        t = ((d0 or d1) + (d1 or d0)).normalized()
        ref = upv if abs(t.dot(upv)) < 0.97 else Vector((1, 0, 0))
        x = ref.cross(t).normalized()
        y = t.cross(x).normalized()
        mit = 1.0 / max(0.45, (d1 or d0).dot(t))
        sx, sy = scales[i] if scales else (1, 1)
        verts += [tuple(p + x * (u * sx * mit) + y * (v * sy)) for u, v in section]
    for i in range(m if closed else m - 1):
        a, b = i * k, ((i + 1) % m) * k
        faces += [(a + j, a + (j + 1) % k, b + (j + 1) % k, b + j) for j in range(k)]
    if caps and not closed:
        faces += [tuple(range(k - 1, -1, -1)), tuple(range((m - 1) * k, m * k))]
    return verts, faces


def geo_loft(rings):
    """Closed loft over rings of equal point count: rings = [[(x, y, z), ...], ...] bottom to top."""
    n = len(rings[0])
    verts = [p for r in rings for p in r]
    faces = []
    for k in range(len(rings) - 1):
        a, b = k * n, (k + 1) * n
        faces += [(a + i, a + (i + 1) % n, b + (i + 1) % n, b + i) for i in range(n)]
    faces += [tuple(range(n - 1, -1, -1)), tuple(range(len(verts) - n, len(verts)))]
    return verts, faces


def circle(r, n, start=0.0):
    return [(r * math.cos(2 * math.pi * (k + start) / n), r * math.sin(2 * math.pi * (k + start) / n)) for k in range(n)]


def bezier(p0, p1, p2, p3, steps):
    p = [Vector(q) for q in (p0, p1, p2, p3)]
    out = []
    for i in range(steps + 1):
        t = i / steps
        out.append((1 - t) ** 3 * p[0] + 3 * (1 - t) ** 2 * t * p[1] + 3 * (1 - t) * t * t * p[2] + t ** 3 * p[3])
    return out


def seg(n):
    return n if _LOD == 0 else max(5, int(round(n * (0.6 if _LOD == 1 else 0.4))))


# ------------------------------------------------------------------ part
SOURCES = Sources(re.compile(r"^(hafen|schleuse|hochstadt|wildnis)\.py$"), re.compile(r"^st_kit\.py$"))


class Part:
    """One exported mesh. All shape methods take an optional frame `m` (default: model space)."""

    def __init__(self, model, name, pivot=(0, 0, 0), collider=False):
        self.model, self.name, self.pivot, self.collider = model, name, Vector(pivot), collider
        self.verts, self.faces, self.col, self.tint, self.edge = [], [], [], [], []
        self.src = []                          # face -> key of SOURCES
        self.lineno = []                       # glow lines: 0 / 0.5 / 1 = lower, middle, upper line
        self._warps = []
        self._cut = None
        self.obj = None

    @contextmanager
    def warp(self, fn):
        """Bends everything added inside the block: fn(Vector in Unity model space) -> Vector. See taper(), lean().
        Warping m.main also warps m.lines."""
        both = [self] + ([self.model.lines] if self is self.model.main else [])
        for p in both:
            p._warps.append(fn)
        try:
            yield self
        finally:
            for p in both:
                p._warps.pop()

    def _put(self, m, v):
        p = m @ Vector(v) if m is not None else Vector(v)
        for fn in reversed(self._warps):
            p = Vector(fn(p))
        return p

    def add(self, geo, color, m=None, tint=1.0, edges=None, keep=False, solid=True, both=False, line=0.0):
        """Adds (verts, faces). solid: closed shape, winding is repaired by its volume. Open shapes must be wound
        counter-clockwise seen from outside (right-handed numbers). edges: per-face edge mask 0..1. color and tint may be
        lists with one entry per face, for closed shapes of several colours."""
        verts, faces = geo
        colors = color if isinstance(color, list) else [color] * len(faces)
        tints = tint if isinstance(tint, list) else [tint] * len(faces)
        for c in colors:
            if c not in PALETTE:
                raise KeyError("unknown colour " + c)
        pts = [self._put(m, v) for v in verts]
        if not keep and not self.collider and CULL[_LOD] > 0:
            lo = [min(p[i] for p in pts) for i in range(3)]
            hi = [max(p[i] for p in pts) for i in range(3)]
            if math.dist(lo, hi) < CULL[_LOD]:
                return self
        flip = False
        if solid:
            c = sum(pts, Vector()) / len(pts)
            vol = 0.0
            for f in faces:
                a = pts[f[0]] - c
                for i in range(1, len(f) - 1):
                    vol += a.dot((pts[f[i]] - c).cross(pts[f[i + 1]] - c))
            flip = vol < 0
        elif m is not None and m.determinant() < 0:
            flip = True
        src = SOURCES.here()
        for rev in ((flip, not flip) if both else (flip,)):
            base = len(self.verts)             # the back side gets its own vertices (doubled faces are invalid)
            self.verts += pts
            for i, f in enumerate(faces):
                f = [base + k for k in f]
                self.faces.append(f[::-1] if rev else f)
                self.col.append(colors[i])
                self.tint.append(tints[i])
                self.src.append(src)
                self.edge.append(edges[i] if edges else 0.25)
                self.lineno.append(line)
        return self

    def quad(self, a, b, c, d, color, m=None, tint=1.0, keep=True, both=False, edge=0.1):
        """Open quad, counter-clockwise seen from outside."""
        return self.add(([a, b, c, d], [(0, 1, 2, 3)]), color, m, tint, [edge], keep, False, both)

    def sheet(self, a, b, c, d, color, thick=0.03, m=None, tint=1.0, keep=True):
        """Thin closed board over a quad (counter-clockwise from outside), its back lies `thick` behind: cloth, planks, tin."""
        q = [Vector(v) for v in (a, b, c, d)]
        n = (q[2] - q[0]).cross(q[3] - q[1]).normalized() * thick
        return self.add(geo_loft([[tuple(v - n) for v in q], [tuple(v) for v in q]]), color, m, tint, None, keep)

    # shapes -----------------------------------------------------------
    def box(self, pos, size, color, rot=(0, 0, 0), ch=0.0, m=None, tint=1.0, keep=False):
        M = (m or Matrix.Identity(4)) @ trs(pos, rot)
        if ch > 0 and _LOD == 0:
            geo = geo_chamfer_box(size, ch)
            edges = [0.1 if len(f) == 4 and k % 11 < 3 else 0.8 for k, f in enumerate(geo[1])]
            return self.add(geo, color, M, tint, edges, keep)
        return self.add(geo_box(), color, M @ Matrix.Diagonal((*size, 1)), tint, None, keep)

    def beam(self, p0, p1, w, h, color, up=(0, 1, 0), ch=0.0, m=None, tint=1.0, keep=False):
        """Rectangular bar between two points, w across, h along `up`."""
        p0, p1 = Vector(p0), Vector(p1)
        z = (p1 - p0).normalized()
        u = Vector(up) if abs(z.dot(Vector(up).normalized())) < 0.98 else Vector((1, 0, 0) if abs(z.x) < 0.9 else (0, 0, 1))
        x = u.cross(z).normalized()
        M = (m or Matrix.Identity(4)) @ frame((p0 + p1) / 2, x, z.cross(x), z)
        return self.box((0, 0, 0), (w, h, (p1 - p0).length), color, ch=ch, m=M, tint=tint, keep=keep)

    def rod(self, p0, p1, r, color, n=6, r1=None, m=None, tint=1.0, keep=False):
        p0, p1 = Vector(p0), Vector(p1)
        ln = (p1 - p0).length
        M = (m or Matrix.Identity(4)) @ axis_frame(p0, p1 - p0)
        return self.add(geo_lathe([(r, 0), (r if r1 is None else r1, ln)], seg(n)), color, M, tint, None, keep)

    def lathe(self, profile, color, pos=(0, 0, 0), n=16, a0=0.0, a1=360.0, closed=False, m=None, axis=None, tint=1.0,
              keep=False):
        M = (m or Matrix.Identity(4)) @ (axis_frame(pos, axis) if axis else Matrix.Translation(Vector(pos)))
        return self.add(geo_lathe(profile, seg(n), a0, a1, closed), color, M, tint, None, keep)

    def prism(self, poly, z0, z1, color, m=None, ch=0.0, ch_back=0.0, tint=1.0, keep=False, back=True):
        """Outline (x, y) extruded along z of the frame, front edge chamfered by ch."""
        c = ch if _LOD == 0 else 0.0
        return self.add(geo_prism(poly, z0, z1, c, ch_back if _LOD == 0 else 0.0, back), color, m, tint, None, keep, back)

    def plate(self, poly, y0, y1, color, ch=0.0, tint=1.0, m=None, keep=False):
        """Footprint outline (x, z) extruded upwards from y0 to y1 (slabs, roofs, plinths)."""
        F = frame((0, 0, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0))
        return self.prism(poly, y0, y1, color, (m @ F) if m else F, ch, 0, tint, keep)

    def sweep(self, points, section, color, closed=False, up=(0, 1, 0), scales=None, m=None, tint=1.0, keep=False):
        return self.add(geo_sweep(points, section, closed, up, scales), color, m, tint, None, keep)

    def tube(self, points, r0, r1, color, n=5, m=None, tint=1.0, keep=False):
        """Round tapering tube (roots, ropes, pipes)."""
        k = len(points) - 1
        sc = [((r0 + (r1 - r0) * i / k),) * 2 for i in range(k + 1)]
        return self.add(geo_sweep(points, circle(1.0, seg(n) if n > 5 else n), scales=sc), color, m, tint, None, keep)

    def torus(self, pos, normal, R, r, color, n=14, k=6, m=None, tint=1.0, keep=False, a0=0.0, a1=360.0):
        prof = [(R + r * math.cos(2 * math.pi * i / k), r * math.sin(2 * math.pi * i / k)) for i in range(k)]
        return self.lathe(prof, color, pos, n, a0, a1, True, m, normal, tint, keep)

    def loft(self, rings, color, m=None, tint=1.0, keep=False):
        return self.add(geo_loft(rings), color, m, tint, None, keep)

    def rock(self, pos, size, color, rot=(0, 0, 0), seed=0, rough=0.16, m=None, tint=1.0, keep=False):
        """Broken block with eight displaced corners (12 triangles), for rubble and boulders."""
        r = rng("rock", seed, pos[0], pos[2])
        v, f = geo_box()
        v = [tuple(c * (1 - rough * r.random() * 2.2) for c in p) for p in v]
        return self.add((v, f), color, (m or Matrix.Identity(4)) @ trs(pos, rot, size), tint * r.uniform(0.92, 1.08), None, keep)

    # output -----------------------------------------------------------
    def tris(self):
        return sum(len(f) - 2 for f in self.faces)

    def bounds(self):
        return ([min(v[i] for v in self.verts) for i in range(3)], [max(v[i] for v in self.verts) for i in range(3)])


SOURCES.skip = (Part,)


# ------------------------------------------------------------------ warps
def taper(k, y0=0.0, cx=0.0, cz=0.0):
    """Walls lean inwards: the footprint shrinks by the share k per metre above y0 (0.02 = 2 % per metre)."""
    def fn(p):
        s = 1 - k * max(0.0, p.y - y0)
        return Vector((cx + (p.x - cx) * s, p.y, cz + (p.z - cz) * s))
    return fn


def lean(rx=0.0, rz=0.0, pivot=(0, 0, 0)):
    """Whole block tilted by degrees about a pivot (sunken towers, stranded hulls)."""
    M = Matrix.Translation(Vector(pivot)) @ trs((0, 0, 0), (rx, 0, rz)) @ Matrix.Translation(-Vector(pivot))
    return lambda p: M @ p


def bend_round(R):
    """Wall frame x / z -> round wall of radius R about the model axis: use with m = None and z = distance to R."""
    return lambda p: Vector(((R + p.z) * math.sin(p.x / R), p.y, (R + p.z) * math.cos(p.x / R)))


# ------------------------------------------------------------------ openings and masonry
class Opening:
    """Chamfered opening of the coast civilisation in a wall frame: centre x, sill y, clear width and height, chamfer."""

    def __init__(self, x, y, w, h, c=None):
        self.x, self.y, self.w, self.h = x, y, w, h
        self.c = min(w, h) * 0.3 if c is None else c

    def half(self, y):
        """Half width at height y (0 outside)."""
        if y < self.y - 1e-4 or y >= self.y + self.h - 1e-4:
            return 0.0
        return self.w / 2 - max(0.0, y - (self.y + self.h - self.c))

    def outline(self, grow=0.0):
        """From the left foot over the top to the right foot."""
        w, t, c = self.w / 2 + grow, self.y + self.h + grow, self.c + grow * 0.6
        b = self.y - (grow if self.y > 0.4 else 0)
        return [(self.x - w, b), (self.x - w, t - c), (self.x - w + c, t), (self.x + w - c, t), (self.x + w, t - c), (self.x + w, b)]


def ruin_top(x0, x1, high, low, seed=0, steps=5, notch=None):
    """Broken wall crown: function x -> height between low and high (piecewise linear). notch = (x, half width, height)
    cuts an extra breach."""
    r = rng("ruin", seed)
    xs = [x0 + (x1 - x0) * i / steps for i in range(steps + 1)]
    ys = [r.uniform(low, high) for _ in xs]

    def fn(x):
        t = min(max((x - x0) / (x1 - x0) * steps, 0), steps - 1e-6)
        i = int(t)
        y = ys[i] + (ys[i + 1] - ys[i]) * (t - i)
        if notch and abs(x - notch[0]) < notch[1]:
            y = min(y, notch[2] + (high - notch[2]) * (abs(x - notch[0]) / notch[1]) ** 2)
        return y
    return fn


def _merge(spans):
    out = []
    for a, b in sorted(spans):
        if out and a <= out[-1][1] + 0.02:
            out[-1][1] = max(out[-1][1], b)
        else:
            out.append([a, b])
    return out


def _subtract(spans, cuts, least=0.01):
    out = [list(s) for s in spans]
    for c, d in cuts:
        nxt = []
        for a, b in out:
            if d <= a or c >= b:
                nxt.append([a, b])
                continue
            if c > a:
                nxt.append([a, c])
            if d < b:
                nxt.append([d, b])
        out = nxt
    return [s for s in out if s[1] - s[0] > least]


def _pillow(part, m, a, b, y0, y1, z, color, tint, c, r, joint=0.05, core=None):
    """One dressed stone standing proud of the joint plane: front and four chamfers (10 triangles). It has no back: its rim
    is sunk into the core. core = (from, to) of the core where that ends before the stone does (wall ends)."""
    g = 0.022
    a, b, y0, y1 = a + g, b - g, y0 + g, y1 - g
    c = min(c, (b - a) * 0.3, (y1 - y0) * 0.3)
    j = [r.uniform(0.5, 1.6) for _ in range(8)]
    if r.random() < 0.16:                      # knocked-off corner
        k = r.randrange(4)
        j[k * 2] *= 2.6
        j[k * 2 + 1] *= 2.6
    zb = min(z - 0.09, -joint - 0.02)          # always starts behind the joint plane
    ra, rb = (max(a, core[0] + 0.012), min(b, core[1] - 0.012)) if core else (a, b)
    v = [(ra, y0, zb), (rb, y0, zb), (rb, y1, zb), (ra, y1, zb),
         (a + c * j[0], y0 + c * j[1], z), (b - c * j[2], y0 + c * j[3], z),
         (b - c * j[4], y1 - c * j[5], z), (a + c * j[6], y1 - c * j[7], z)]
    f = [(4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    part.add((v, f), color, m, tint, [0.12, 0.55, 0.7, 0.9, 0.7], True, False)


def rows_shell(part, m, rows, zf, zb, front, back, top, bottom, side, edge_top=0.5, bent=False):
    """One closed body out of rows of blocks lying on each other (walls, floors): no slit, no double face, no open edge.
    rows = [(y0, y1, [[(xa, xb, colour or None, tint), ...] per run of adjoining blocks]), ...] from the bottom up, front face
    at zf, back at zb. front (for colour None), back, top, bottom, side = (colour, tint). bent: the back is
    cut like the front (round walls); otherwise it is one face per run."""
    lines = {}                                  # height -> (x of every point on the front line, on the back line)
    key = lambda v: round(v, 5)
    for y0, y1, runs in rows:
        for y in (y0, y1):
            f, k = lines.setdefault(key(y), (set(), set()))
            for run in runs:
                f.update(key(c[0]) for c in run)
                f.add(key(run[-1][1]))
                k.update([key(c[0]) for c in (run if bent else run[:1])] + [key(run[-1][1])])
    verts, index, faces, cols, tints, edges = [], {}, [], [], [], []

    def at(x, y, z):
        k = (x, y, z)
        if k not in index:
            index[k] = len(verts)
            verts.append(k)
        return index[k]

    def between(a, b, y, side_):
        return sorted(x for x in lines[y][side_] if a <= x <= b)

    def face(ids, col, edge=0.1):
        faces.append(ids)
        cols.append(col[0])
        tints.append(col[1])
        edges.append(edge)
    for i, (y0, y1, runs) in enumerate(rows):
        y0, y1 = key(y0), key(y1)
        for run in runs:
            a, b = key(run[0][0]), key(run[-1][1])
            for xa, xb, col, tint in run:
                xa, xb = key(xa), key(xb)
                face([at(x, y0, zf) for x in between(xa, xb, y0, 0)] + [at(x, y1, zf) for x in between(xa, xb, y1, 0)[::-1]],
                     (col, tint) if col else front)
            for xa, xb in [(key(c[0]), key(c[1])) for c in run] if bent else [(a, b)]:
                face([at(x, y0, zb) for x in between(xa, xb, y0, 1)[::-1]] + [at(x, y1, zb) for x in between(xa, xb, y1, 1)], back)
            face([at(b, y0, zf), at(b, y0, zb), at(b, y1, zb), at(b, y1, zf)], side, 0.25)
            face([at(a, y0, zb), at(a, y0, zf), at(a, y1, zf), at(a, y1, zb)], side, 0.25)
        for other, y, up in ((rows[i + 1][2] if i + 1 < len(rows) else [], y1, True), (rows[i - 1][2] if i else [], y0, False)):
            hidden = [(key(r[0][0]), key(r[-1][1])) for r in other]
            for run in runs:
                for a, b in _subtract([(key(run[0][0]), key(run[-1][1]))], hidden, 0.0):
                    cuts = between(a, b, y, 1)
                    for xa, xb in zip(cuts, cuts[1:]):
                        f, k = [at(x, y, zf) for x in between(xa, xb, y, 0)], [at(x, y, zb) for x in between(xa, xb, y, 1)]
                        face(f + k[::-1] if up else k + f[::-1], top if up else bottom, edge_top if up else 0.1)
    if faces:
        part.add((verts, faces), cols, m, tints, edges, True, False)
    return part


def _step(m, by=0.005):
    """0 to 3 steps of 5 mm by the direction of a wall: courses and bands of two walls never lie in one plane at the corner."""
    return 0.0 if m is None else by * (int(round(math.degrees(math.atan2(m.col[2].x, m.col[2].z)) / 15)) % 4)


def _align(rows, tol=0.02, pinch=0.012):
    """Ends of rows lying on each other that nearly meet are made to meet; ends that touch only at a corner are parted."""
    for (_, _, low, *_), (_, _, high, *_) in zip(rows, rows[1:]):
        for k, s in enumerate(high):
            for q in low:
                for e in (0, 1):
                    if 0 < abs(s[e] - q[e]) < tol:
                        old, s[e] = s[e], q[e]
                        if s[1] - s[0] < 0.15 or k and s[0] < high[k - 1][1] + 0.05 or k < len(high) - 1 and s[1] > high[k + 1][0] - 0.05:
                            s[e] = old
            for q in low:
                if abs(s[0] - q[1]) < pinch:
                    s[0] = q[1] + pinch
                if abs(s[1] - q[0]) < pinch:
                    s[1] = q[0] - pinch
    return rows


def masonry(part, m, x0, x1, y0, y1, thick=0.6, openings=(), top=None, color=STONE, alt=STONE_L, alt_share=0.22,
            course=0.62, block=1.25, back="flat", back_color=STONE_D, joint=STONE_D, proud=0.05, chamfer=0.05, seed=0,
            skip=None, max_dx=99.0, recess=0.05, clip=None, moss=0.45):
    """Ashlar wall in wall frame m: face at z = 0, body reaches back to z = -thick. Built from single stones, so it
    can break off anywhere.

    openings: list of Opening. top: None or x -> height, stones above it are missing (ruin_top()). skip(x, y) -> True
    leaves out a stone (breach right through the wall). back: "flat" (inner face), "stones" (dressed on both sides) or
    None (never visible). max_dx: longest straight piece of the core, needed inside bend_round(). clip(yb, yt) ->
    (xa, xb) narrows a course (gables). moss: share of the broken crown that carries moss."""
    drop = _step(m)
    r = rng("masonry", seed, round(x0, 2), round(x1, 2), round(y0, 2))
    rows = max(1, int(round((y1 - y0) / course)))
    cuts = [y0 + (y1 - y0) * i / rows for i in range(rows + 1)]
    for o in openings:                         # courses break exactly at sills and lintels
        for y in (o.y, o.y + o.h + 0.02):      # 2 cm clearance: never coplanar with the gate frame
            if y0 + 0.05 < y < y1 - 0.05:
                k = min(range(1, len(cuts) - 1), key=lambda i: abs(cuts[i] - y)) if len(cuts) > 2 else None
                if k is not None and abs(cuts[k] - y) < 0.45 * course:
                    cuts[k] = y
                else:
                    cuts = sorted(cuts + [y])
    table = []                                 # per course: (yb, yt, [(a, b, colour, tint)], spans)
    for i, (yb, yt) in enumerate(zip(cuts, cuts[1:])):
        x = x0 - (r.uniform(0.3, 0.7) * block if i % 2 else 0.0)
        pieces = []
        holes = [(o.x - o.half(yb) - 0.02, o.x + o.half(yb) + 0.02) for o in openings if o.half(yb) > 0.02]
        while x < x1 - 0.02:
            w = block * r.uniform(0.7, 1.35)
            a, b = max(x, x0), min(x + w, x1)
            x += w
            if x1 - x < 0.35 * block:
                b, x = x1, x1
            col = alt if r.random() < alt_share else (STONE_W if color == STONE and r.random() < 0.12 else color)
            tint = r.uniform(0.88, 1.1)
            if b - a < 0.05:
                continue
            for pa, pb in _subtract([(a, b)], holes):
                if clip:
                    ca, cb = clip(yb, yt)
                    pa, pb = max(pa, ca), min(pb, cb)
                    if pb - pa < 0.08:
                        continue
                xc, yc = (pa + pb) / 2, (yb + yt) / 2
                if top is not None and yc > top(xc):
                    continue
                if skip and skip(xc, yc):
                    continue
                pieces.append((pa, pb, col, tint))
        table.append((yb, yt, pieces, _merge([(a, b) for a, b, _, _ in pieces])))

    def steps(a, b):
        n = max(1, int(math.ceil((b - a) / max_dx)))
        return [(a + (b - a) * k / n, a + (b - a) * (k + 1) / n) for k in range(n)]
    jit = rng("jit", seed, round(x0, 2), round(y0, 2))
    zc = -recess if _LOD == 0 else 0.0
    # the core ends just behind the face of the wall it meets at the corner
    end = recess + 0.01 if _LOD == 0 else 0.012
    rows = []
    for yb, yt, pieces, spans in table:
        rows.append((yb - drop, yt - drop, [[max(a, x0 + end), min(b, x1 - end)] for a, b in spans if min(b, x1 - end) - max(a, x0 + end) > 0.03]))
    _align(rows, 0.4 if _LOD == 2 else 0.02)
    if _LOD == 0:
        for (yb, yt, pieces, _), (_, _, core) in zip(table, rows):
            for a, b, col, tint in pieces:
                c = next((c for c in core if c[0] < b and c[1] > a), None)
                if c is None:
                    continue
                _pillow(part, m, a, b, yb, yt, proud * jit.uniform(0.2, 1.2), col, tint, chamfer, jit, recess, c)
                if back == "stones":
                    M = m @ trs((0, 0, -thick), (0, 180, 0)) if m is not None else trs((0, 0, -thick), (0, 180, 0))
                    _pillow(part, M, -b, -a, yb, yt, proud * jit.uniform(0.2, 1.2), col, tint, chamfer, jit, recess, (-c[1], -c[0]))
    # core: one closed body; LOD 1 paints the stones on it, two and two
    shell, i, below = [], 0, []
    while i < len(rows):
        j = i
        while _LOD != 1 and j + 1 < len(rows) and rows[j + 1][2] == rows[i][2]:
            j += 1
        runs, joints = [], []
        for a, b in rows[i][2]:
            if _LOD == 1:
                mine = [p for p in table[i][2] if p[0] < b - 0.02 and p[1] > a + 0.02]
                if max_dx > 50:
                    mine = [(p[0], q[1], p[2], (p[3] + q[3]) / 2) for p, q in zip(mine[::2], mine[1::2])] + (mine[-1:] if len(mine) % 2 else [])
                cells = [] if mine else [(a, b, color, 1.0)]
                for pa, pb, col, tint in mine:
                    cells += [(sa, sb, col, tint) for sa, sb in steps(pa, pb)]
                xs = [a] + [c[0] for c in cells[1:]] + [b]
                for q in range(1, len(xs) - 1):           # a joint that nearly meets one of the course below does meet it
                    near = min(below, key=lambda v: abs(v - xs[q]), default=xs[q])
                    if abs(near - xs[q]) < 0.32 and xs[q - 1] + .1 < near < xs[q + 1] - .1:
                        xs[q] = near
                joints += xs
                runs.append([(xs[k], xs[k + 1], c[2], c[3]) for k, c in enumerate(cells)])
            else:
                runs.append([(sa, sb, None, 1.0) for sa, sb in steps(a, b)])
        shell.append((rows[i][0], rows[j][1], runs))
        below = joints
        i = j + 1
    rows_shell(part, m, shell, zc, (-thick + recess) if back == "stones" and _LOD == 0 else -thick, (joint if _LOD == 0 else color, 1.0),
               ((color if _LOD else joint) if back == "stones" else back_color, 1.0), (STONE_L, 1.0), (color, 0.9), (color, 0.92), bent=max_dx < 50)
    if not (moss and _LOD < 2 and (top or skip) and max_dx > 50):
        return part
    for i, (yb, yt, _, spans) in enumerate(table):
        above = table[i + 1][3] if i + 1 < len(table) else []
        for a, b in _subtract(spans, above):
            if b - a > 0.35 and yt < y1 - 0.02 and jit.random() < moss * 1.6 and \
                    not any(o.x - o.w / 2 < b and o.x + o.w / 2 > a and abs(yt - o.y) < 0.05 for o in openings):
                w = min(b - a, 1.5) * jit.uniform(.7, .95)
                c = jit.uniform(a + w / 2, b - w / 2)
                moss_pad(part, (c, yt - .02, -thick * .45), (w, jit.uniform(.1, .2), thick * 1.05), seed + i, m=m)
                if _LOD == 0:
                    _tongue(part, m, c, yt, w * .3, jit.uniform(.2, .6), jit)
    return part


def walls(part, outline, y0, y1, openings=None, tops=None, thick=0.6, inset=0.0, seed=0, **kw):
    """Closed ring of masonry along a footprint outline. openings / tops: dict edge index -> list / function.
    Returns the wall frames [(m, width)] for decoration."""
    fr = edges_of(outline, 0.0, inset)
    for i, (m, w) in enumerate(fr):
        masonry(part, m, -w / 2, w / 2, y0, y1, thick, (openings or {}).get(i, ()), (tops or {}).get(i), seed=seed * 17 + i, **kw)
    return fr


def quoins(part, outline, y0, y1, size=(0.75, 0.45), h=0.62, color=STONE_L, proud=0.09, seed=0, tops=None):
    """Alternating corner stones on every corner of an outline (sharp corners only)."""
    n = len(outline)
    rows = max(1, int(round((y1 - y0) / h)))
    r = rng("quoin", seed)
    for i in range(n):
        p = Vector((outline[i][0], 0, outline[i][1]))
        dn = (Vector((outline[(i + 1) % n][0], 0, outline[(i + 1) % n][1])) - p).normalized()
        dp = (Vector((outline[i - 1][0], 0, outline[i - 1][1])) - p).normalized()
        limit = tops[i] if tops else y1
        if _LOD:
            y = min(limit, y1)
            c = (size[0] + size[1]) / 2
            mid = p + (dn + dp) * (c / 2 - proud)
            part.add(geo_box(), color, frame(mid + Vector((0, (y0 + y) / 2, 0)), dn * c, (0, y - y0 + 0.03, 0), dp * c), 1.0, None, True)
            continue
        for k in range(rows):
            a, b = y0 + (y1 - y0) * k / rows, y0 + (y1 - y0) * (k + 1) / rows
            if (a + b) / 2 > limit:
                break
            la, lb = (size[0], size[1]) if k % 2 else (size[1], size[0])
            j = r.uniform(0.7, 1.2)
            pr = proud * j
            mid = p + dn * (la / 2 - pr) + dp * (lb / 2 - pr) + Vector((0, (a + b) / 2, 0))
            F = frame(mid, dn, (0, 1, 0), dp)
            part.add(geo_box(), color if r.random() < 0.7 else STONE, F @ Matrix.Diagonal((la, b - a - 0.05, lb, 1)),
                     r.uniform(0.9, 1.08), [0.5] * 6, True)


# ------------------------------------------------------------------ style blocks of the civilisation
STONE_PROFILE = [(0.0, 0.0), (0.10, 0.0), (0.24, 0.16), (0.24, 0.34), (0.16, 0.42), (0.0, 0.42)]   # (out, up)


def moulding(part, outline, y, color=STONE_L, scale=1.0, profile=None, inset=0.0, seed=0, piece=2.2, gaps=0.0, skip=None,
             closed=True):
    """The shared stone profile as a cornice / plinth course round an outline, laid in single pieces. gaps = share of
    missing pieces; skip(edge index, x) -> True leaves a piece out."""
    prof = [(u * scale, v * scale) for u, v in (profile or STONE_PROFILE)]
    if _LOD == 2 and len(prof) > 4:
        out = max(u for u, _ in prof)
        far = [q for q in prof if q[0] > out * .95]
        prof = [prof[0], far[0], far[-1], prof[-1]]
    r = rng("moulding", seed, round(y, 2))
    n = len(outline)
    # adjacent edges must meet: extend every edge by the mitre of its neighbours
    fr = edges_of(outline, y, inset)
    if _LOD and not gaps:
        return _moulding_far(part, fr, prof, color, skip, closed, r)
    for i, (m, w) in enumerate(fr if closed else fr[:n - 1]):
        k = max(1, int(round(w / piece))) if _LOD == 0 else 1
        cuts = [-w / 2 + w * j / k + (r.uniform(-0.18, 0.18) * piece if 0 < j < k else 0) for j in range(k + 1)]
        turn = []
        for a, b in ((i - 1, i), (i, (i + 1) % n)):
            za, zb = fr[a][0].col[2].xyz, fr[b][0].col[2].xyz
            turn.append(math.tan(math.acos(max(-1, min(1, za.dot(zb)))) / 2))
        for j in range(k):
            a, b = cuts[j], cuts[j + 1]
            if (gaps and r.random() < gaps) or (skip and skip(i, (a + b) / 2)):
                continue
            tint = r.uniform(0.92, 1.06)
            ga = 0.0 if j == 0 else 0.015
            gb = 0.0 if j == k - 1 else 0.015
            verts = [(a + ga - (u * turn[0] if j == 0 else 0), v, u) for u, v in prof] + \
                    [(b - gb + (u * turn[1] if j == k - 1 else 0), v, u) for u, v in prof]
            q = len(prof)
            faces = [(t, t + 1, q + t + 1, q + t) for t in range(q - 1)] + [tuple(range(q - 1, -1, -1)), tuple(range(q, 2 * q)),
                                                                            (0, q, 2 * q - 1, q - 1)]
            part.add((verts, faces), color, m, tint, [0.5] * (q - 1) + [0.0] * 3, True)


def _moulding_far(part, fr, prof, color, skip, closed, r):
    """LOD 1 and 2 of moulding(): one strip round the corners, its rims sunk into the wall."""
    n = len(fr)
    if _LOD == 2 and len(prof) == 6:
        prof = [prof[0], prof[2], prof[3], prof[5]]
    prof = [(-0.05 if u == 0 else u, v) for u, v in prof]
    here = [(closed or i < n - 1) and not (skip and skip(i, 0.0)) for i in range(n)]
    if not any(here):
        return
    start = next((i for i in range(n) if here[i] and not here[i - 1]), 0)
    chains = []
    for k in range(n):
        i = (start + k) % n
        if here[i]:
            if k and here[i - 1]:
                chains[-1].append(i)
            else:
                chains.append([i])
    q, tint = len(prof), r.uniform(0.96, 1.03)
    for chain in chains:
        loop = len(chain) == n
        rings = []
        for i in chain + ([] if loop else [None]):
            m, w = fr[chain[-1] if i is None else i]
            other = fr[(chain[-1] + 1) % n if i is None else i - 1][0]
            t = math.tan(math.acos(max(-1, min(1, m.col[2].xyz.dot(other.col[2].xyz)))) / 2)
            rings.append([m @ Vector((w / 2 + u * t if i is None else -w / 2 - u * t, v, u)) for u, v in prof])
        verts, faces = [p for ring in rings for p in ring], []
        for k in range(len(rings) if loop else len(rings) - 1):
            a, b = k * q, (k + 1) % len(rings) * q
            faces += [(b + t, b + t + 1, a + t + 1, a + t) for t in range(q - 1)]
            if skip:                           # broken wall behind: it needs a back
                faces.append((b + q - 1, b, a, a + q - 1))
        if not loop:
            faces += [tuple(range(q)), tuple(range(len(verts) - 1, len(verts) - q - 1, -1))]
        part.add((verts, faces), color, None, tint, None, True, False)


def gate_frame(part, m, o, band=0.42, proud=0.16, depth=0.7, rings=1, color=STONE_L, inner=STONE, seed=0, sill=True):
    """Chamfered gate surround of single voussoirs. rings > 1 steps the frame back into the opening like the harbour
    gates of the reference (every further ring is narrower and sits 0.35 m deeper; opening `o` = innermost clear size
    is kept when you cut the wall with o_outer = Opening(o.x, o.y, o.w + 2*.22*(rings-1), o.h + .22*(rings-1)))."""
    for q in range(rings):
        inn = o.outline(0.22 * (rings - 1 - q)) if rings > 1 else o.outline()
        big = Opening(o.x, o.y, o.w, o.h, o.c)
        out = big.outline(0.22 * (rings - 1 - q) + (band if q == 0 else 0.34))
        z1 = proud - q * 0.34
        z0 = z1 - (depth if q == rings - 1 else min(depth, 0.5)) - 0.013       # never in one plane with the back of the wall
        r = rng("gate", seed, q)
        if _LOD:                               # far away: the whole surround is one closed band
            v = [(*p, z) for a, b in zip(inn, out) for p, z in ((a, z0), (b, z0), (b, z1), (a, z1))]
            e = 4 * len(inn) - 4
            part.add((v, [(0, 1, 2, 3), (e + 3, e + 2, e + 1, e)] + [(i + s, i + 4 + s, i + 4 + (s + 1) % 4, i + (s + 1) % 4) for i in range(0, e, 4) for s in range(4)]),
                     color if q == 0 else inner, m, r.uniform(0.95, 1.04), None, True)
            continue
        for k in range(len(inn) - 1):
            a0, a1, b0, b1 = Vector(inn[k]), Vector(inn[k + 1]), Vector(out[k]), Vector(out[k + 1])
            n = max(1, int(round((a1 - a0).length / 0.75)))
            for s in range(n):
                t0, t1 = s / n, (s + 1) / n
                g = 0.012 / max(0.05, (a1 - a0).length)
                poly = [a0.lerp(a1, t0 + g), a0.lerp(a1, t1 - g), b0.lerp(b1, t1 - g), b0.lerp(b1, t0 + g)]
                part.prism([tuple(p) for p in poly], z0, z1 + r.uniform(-0.03, 0.03), color if q == 0 else inner, m, 0.045,
                           tint=r.uniform(0.9, 1.08), keep=True)
    if sill and o.y > 0.3:
        w = o.w + 2 * band
        part.box((o.x, o.y - 0.124, proud * 0.5), (w + 0.2, 0.26, 0.42), color, ch=0.05, m=m, keep=_LOD < 2)


def _wave(x, amp, wavelength):
    return amp * math.sin(2 * math.pi * x / wavelength)


def water_lines(model, m, x0, x1, y, z=0.0, spacing=0.34, amp=0.0, wavelength=1.6, width=0.1, band=True, skip=None, part=None,
                step=None):
    """The three old water levels: three glowing grooves (into model.lines) on a dressed band of stone in wall frame m,
    face at z. amp > 0 = wavy (emblem over the door), 0 = straight (cheap, all round). The band covers
    y - 0.25 .. y + 2 * spacing + 0.25. skip(x) -> True interrupts the lines."""
    top = y + 2 * spacing + 0.25
    if band:
        p = part or model.main
        r = rng("band", round(x0, 2), round(y, 2), round(m.translation.x, 2), round(m.translation.z, 2))
        n = max(1, int(round((x1 - x0) / 1.9))) if _LOD == 0 else 1
        for k in range(n):
            a, b = x0 + (x1 - x0) * k / n, x0 + (x1 - x0) * (k + 1) / n
            if skip and skip((a + b) / 2):
                continue
            g, up = 0.012 if _LOD == 0 else 0, _step(m)
            e = 0.03 if _LOD else 0.014         # ends behind the face of the next wall
            a, b = a + (g if k else e), b - (g if k < n - 1 else e)
            p.prism([(a, y - 0.25 - up), (b, y - 0.25 - up), (b, top + up), (a, top + up)], z - 0.1, z + 0.125, STONE_L, m, 0.035,
                    tint=r.uniform(0.93, 1.04), keep=True, back=_LOD < 2)
    if _LOD:
        return
    step = step or (0.2 if amp else 1.2)
    n = max(1, int(round((x1 - x0) / step)))
    zf = z + (0.135 if band else 0.015)
    for row in range(3):
        for k in range(n):
            a, b = x0 + (x1 - x0) * k / n, x0 + (x1 - x0) * (k + 1) / n
            if skip and skip((a + b) / 2):
                continue
            ya, yb = y + row * spacing + _wave(a, amp, wavelength), y + row * spacing + _wave(b, amp, wavelength)
            h = width / 2
            model.lines.add(([(a, ya - h, zf), (b, yb - h, zf), (b, yb + h, zf), (a, ya + h, zf)], [(0, 1, 2, 3)]), "glow_lines", m,
                            solid=False, keep=True, line=row * 0.5)


def water_ring(model, outline, y, inset=0.0, spacing=0.34, skip=None, part=None, waves=(), amp=0.09, warp=None, **kw):
    """water_lines() all round an outline. waves = edge indices whose lines are wavy; skip(edge, x); warp = the
    function the walls were built with; call water_ring() OUTSIDE the `with part.warp()` block then."""
    def run():
        for i, (m, w) in enumerate(edges_of(outline, 0.0, inset)):
            sk = (lambda x, i=i: skip(i, x)) if skip else None
            water_lines(model, m, -w / 2, w / 2, y, 0.0, spacing, amp if i in waves else 0.0, skip=sk, part=part, **kw)
    if warp:
        with model.main.warp(warp):
            run()
    else:
        run()


def wave_emblem(model, m, x, y, w=2.0, spacing=0.36, plate=True):
    """The wave sign of the reference: a sunk plate with three wavy grooves, centred on x, lowest line at y."""
    if plate:
        model.main.prism([(x - w / 2 - .22, y - .3), (x + w / 2 + .22, y - .3), (x + w / 2 + .22, y + 2 * spacing + .3),
                          (x - w / 2 - .22, y + 2 * spacing + .3)], -0.1, 0.07, STONE_L, m, 0.05, keep=True, back=False)
    water_lines(model, m, x - w / 2, x + w / 2, y, 0.07 if plate else 0.0, spacing, 0.1, w / 2.5, 0.1, False)


def bronze_strap(part, m, pts, w=0.16, t=0.05, color=BRONZE, studs=True, keep=False):
    """Flat bronze band on a wall along (x, y) points, with studs at the ends."""
    for a, b in zip(pts, pts[1:]):
        a, b = Vector((*a, t / 2)), Vector((*b, t / 2))
        part.beam(a, b, t, w, color, up=(b - a).cross(Vector((0, 0, 1))), m=m, keep=keep)
    if studs and _LOD == 0:
        for p in (pts[0], pts[-1]):
            part.lathe([(w * .34, 0), (w * .22, 0.05)], BRONZE_D, (p[0], p[1], t), 5, m=m, axis=(0, 0, 1))


def bronze_leaf(part, m, w, h, c=0.0, t=0.12, side=0, color=BRONZE_D, trim=BRONZE, panels=3):
    """Bronze door leaf in a wall frame: lower left corner of the leaf at the origin, front at z = 0. c = chamfer of the
    upper corner on `side` (-1 left, +1 right, 0 both)."""
    poly = [(0, 0), (w, 0)] + ([(w, h - c), (w - c, h)] if c and side >= 0 else [(w, h)]) + \
           ([(c, h), (0, h - c)] if c and side <= 0 else [(0, h)])
    part.prism(poly, -t, 0, color, m, 0.02, 0.02, keep=True)
    b = 0.13
    part.box((w / 2, b / 2 + 0.03, 0.02), (w - 0.06, b, 0.07), trim, m=m)
    for x in (b / 2 + 0.02, w - b / 2 - 0.02):
        part.box((x, (h - c) / 2, 0.015), (b, h - c - 0.05, 0.065), trim, m=m)
    for k in range(1, panels + 1):
        y = (h - c) * k / panels - b / 2
        part.box((w / 2, y, 0.025), (w - 0.06, b, 0.08), trim, m=m)
        if _LOD == 0:
            for x in (0.09, w - 0.09):
                part.lathe([(0.05, 0), (0.03, 0.04)], BRONZE, (x, y, 0.065), 5, m=m, axis=(0, 0, 1))


def window(part, m, o, thick=0.6, bars=2, frame_band=0.26, seed=0, dark=True, shutter=False):
    """Window dressing for an Opening: voussoir frame, sill and bronze bars; dark = closes the opening behind the bars
    (houses without a room at that height)."""
    if _LOD < 2:
        gate_frame(part, m, o, frame_band, 0.1, 0.4, 1, seed=seed)
    if dark:
        part.prism(o.outline(0.1), -thick * 0.8, -thick * 0.65, "dark", m, keep=True)
    if _LOD == 0:
        for k in range(bars):
            x = o.x - o.w / 2 + o.w * (k + 1) / (bars + 1)
            part.box((x, o.y + o.h / 2, -0.2), (0.07, o.h, 0.07), BRONZE_D, m=m)
        part.box((o.x, o.y + o.h * 0.45, -0.17), (o.w, 0.08, 0.06), BRONZE, m=m)


def column(part, pos, h, r=0.35, n=8, color=STONE_L, collar=True, broken=False, seed=0, base_to=None):
    """Octagonal column with chamfered foot and capital and a bronze collar. broken = snapped shaft without a capital.
    base_to: plinth goes down to this height (free-standing columns: -3)."""
    x, y, z = pos
    b = r * 1.5
    if base_to is not None:
        y1 = y - .008                          # not in one plane with a floor at the foot of the column
        part.box((x, (y1 + base_to) / 2, z), (b * 2.1, y1 - base_to, b * 2.1), STONE_D, keep=True)
    part.lathe([(b, 0), (b, r * 0.5), (r * 1.1, r * 0.95)], color, (x, y, z), n, keep=True)
    drums = max(2, int(round(h / 1.1)))
    ro = rng("col", seed, round(x, 2), round(z, 2))
    top = h - (r * 1.3 if not broken else 0)
    y0 = r * 0.95
    k = drums if _LOD == 0 else 1
    for i in range(k):
        a, c = y0 + (top - y0) * i / k, y0 + (top - y0) * (i + 1) / k
        ra, rc = r * (1.06 - 0.12 * i / k), r * (1.06 - 0.12 * (i + 1) / k)
        g = 0.03 if _LOD == 0 else 0
        M = trs((x + ro.uniform(-.02, .02), y, z + ro.uniform(-.02, .02)), (0, ro.uniform(-4, 4), 0))
        prof = [(ra - g, a), (ra, a + g), (rc, c - g), (rc - g, c)] if _LOD == 0 else [(ra, a), (rc, c)]
        geo = geo_lathe(prof, seg(n))
        if broken and i == k - 1 and _LOD == 0:
            geo = ([(p[0], p[1] + (ro.uniform(-0.3, 0.12) if p[1] > c - 0.05 else 0), p[2]) for p in geo[0]], geo[1])
        part.add(geo, color, M, ro.uniform(0.9, 1.06), None, True)
    if not broken:
        part.lathe([(r * 0.95, top), (b, top + r * 0.55)], color, (x, y, z), n, keep=True)
        part.box((x, y + h - r * 0.37, z), (b * 2.1, r * 0.75, b * 2.1), color, ch=0.05, keep=True)
        if collar:
            part.lathe([(r * 1.02, top - 0.24), (r * 1.13, top - 0.2), (r * 1.13, top - 0.06), (r * 0.9, top - 0.02)], BRONZE, (x, y, z), n)


def arch(part, m, span, spring, rise, band=0.45, z0=-0.6, z1=0.1, stones=11, color=STONE_L, seed=0, broken=None, foot=True):
    """Voussoir arch in a wall frame, centred on x = 0: clear span, springing height, rise (rise = span / 2: round).
    broken = (from, to) share 0..1 of the arch that is missing. Returns the inner curve [(x, y)]."""
    r = rng("arch", seed)
    a, b = span / 2, rise
    k = stones if _LOD < 2 else 3

    def p(t, g):
        w = math.pi * (1 - t)
        return ((a + g) * math.cos(w), spring + (b + g) * math.sin(w))
    for i in range(k):
        if broken and broken[0] <= (i + 0.5) / k <= broken[1]:
            continue
        e = 0.004 if _LOD == 0 else 0
        t0, t1 = i / k + e, (i + 1) / k - e
        g = band * (1.25 if i == k // 2 else 1.0)
        part.prism([p(t0, 0), p(t1, 0), p(t1, g), p(t0, g)], z0, z1 + r.uniform(-0.03, 0.03) + (0.08 if i == k // 2 else 0), color, m, 0.045,
                   tint=r.uniform(0.9, 1.08), keep=True)
    return [p(i / 16, 0) for i in range(17)]


def arch_opening(span, spring, rise, x=0.0, y=0.0):
    """Opening-like object for masonry() below an arch()."""
    class _Arch(Opening):
        def half(self, yy):
            if yy < self.y - 1e-4 or yy >= self.y + self.h - 1e-4:
                return 0.0
            t = yy - (self.y + spring)
            return self.w / 2 if t <= 0 else self.w / 2 * math.sqrt(max(0.0, 1 - (t / rise) ** 2))
    return _Arch(x, y, span, spring + rise, rise * 0.6)


def stairs(part, m, width, rise, run, riser=0.25, color=STONE_L, seed=0, solid_to=None):
    """Straight stair in frame m: starts at the origin (bottom front edge) and climbs along -z... that is INTO the wall
    for a wall frame; bottom riser at z = 0, top at z = -run. solid_to: body reaches down to this local y."""
    n = max(1, int(round(rise / riser))) if _LOD < 2 else max(1, int(round(rise / 1.0)))
    r = rng("stairs", seed, round(rise, 2), round(width, 2))
    base = 0.0 if solid_to is None else solid_to
    hw, sink = width / 2, 0.03 if _LOD == 0 else 0.0
    # body: one saw-tooth prism, a little lower and narrower than the dressed treads that lie on it
    saw, back = [(sink, base)], run + (0.012 if _LOD == 0 else 0.02)
    for i in range(n):
        y1 = rise * (i + 1) / n - sink
        saw += [(run * i / n + sink, y1), (run * (i + 1) / n + sink if i < n - 1 else back, y1)]
    saw.append((back, base))
    k, w = len(saw), hw - sink
    verts = [(x, y, -z) for x in (-w, w) for z, y in saw]
    faces = [tuple(range(k)), tuple(range(2 * k - 1, k - 1, -1))] + [(i, k + i, k + (i + 1) % k, (i + 1) % k) for i in range(k)]
    part.add((verts, faces), [STONE, STONE] + [color] * (k - 2) + [STONE] * 2, m, 1.0, None, True)
    if _LOD:
        return
    for i in range(n):
        y0, y1, z0, z1 = rise * i / n - 0.07 if i else base - 0.02, rise * (i + 1) / n, -run * i / n, -run * (i + 1) / n
        k = max(1, int(round(width / 1.6)))
        cuts = [-hw] + sorted(-hw + width * j / k + r.uniform(-.2, .2) for j in range(1, k)) + [hw]
        for a, b in zip(cuts, cuts[1:]):
            d = r.uniform(-0.015, 0.02)
            sec = [(z0 - .012, y0), (z0 + d, y1 - .05), (z0 - .05 + d, y1), (z1 - .02, y1), (z1 - .02, y1 - .09)]
            e = .004 * (i % 2)                    # flanks of two steps never lie in one plane
            v = [(x, y, z) for x in (a + e, b - e) for z, y in sec]
            part.add((v, [(0, 1, 2, 3, 4), (9, 8, 7, 6, 5)] + [(q, q + 5, (q + 1) % 5 + 5, (q + 1) % 5) for q in range(5)]), color, m,
                     r.uniform(0.92, 1.06), [0.3, 0.3, 0.2, 0.9, 0.3, 0.0, 0.0], True)


def stair_collider(model, m, width, rise, run, thick=0.5):
    """Ramp over a stair with the same arguments (its own COL_ body)."""
    c = model.col()
    c.add(geo_prism([(0, 0), (0, -thick), (run, rise - thick), (run, rise)], -width / 2, width / 2), STONE,
          m @ frame((0, 0, 0), (0, 0, -1), (0, 1, 0), (1, 0, 0)))
    return c


def sheet_roof(part, a, b, c, d, rows, cols, color=COPPER, alt=BRONZE, alt_share=0.06, t=0.07, lap=0.12, skip=None, seed=0,
               under=WOOD_D, tint=(0.86, 1.1)):
    """Overlapping plates (copper sheets, tiles, slates) on a roof plane: a -> b along the eaves, c above b, d above a,
    with (b - a) x (d - a) pointing outwards (front slope: a = -x, b = +x). skip(u, v) -> True: missing plate (u along the eaves, v up the roof, both 0..1)."""
    a, b, c, d = (Vector(p) for p in (a, b, c, d))
    n = (b - a).cross(d - a).normalized() if (d - a).length > .01 else (b - a).cross(c - a).normalized()
    r = rng("roof", seed, round(a.x, 2), round(a.z, 2))

    def at(u, v, h=0.0):
        return a.lerp(b, u).lerp(d.lerp(c, u), v) + n * h
    if _LOD == 2:
        rows, cols = (2, 3) if skip else (1, 1)
    elif _LOD == 1:
        cols = max(1, cols // 2)
    if _LOD:
        return _sheet_roof_far(part, at, rows, cols, color, skip, t, under, r.uniform(*tint) if _LOD == 2 else tint, r, alt, alt_share) or n
    for i in range(rows):
        v0, v1 = i / rows, (i + 1) / rows
        ve = min(1.0, v1 + lap / max(0.1, (d - a).length))
        wid = (at(1, v0) - at(0, v0)).length
        k = max(1, int(round(cols * wid / max(0.1, (b - a).length))))
        off = 0.5 / k if (i % 2 and k > 2) else 0.0
        us = [0.0] + [min(1.0, (j + 1) / k - off) for j in range(k - (0 if not off else 0))] + ([1.0] if off else [])
        for u0, u1 in zip(us, us[1:]):
            if u1 - u0 < 1e-3:
                continue
            tn, col = r.uniform(*tint), alt if r.random() < alt_share else color
            j1, j2, slip = r.uniform(0, .04), r.uniform(0, .04), r.uniform(-.03, .03) / max(0.1, (d - a).length)
            if skip and skip((u0 + u1) / 2, (v0 + v1) / 2):
                continue
            g = (0.012 + 0.006 * (i % 2) + 0.003 * (n.z < -0.1 or n.x < -0.1) + 0.004 * (seed % 3)) / max(0.2, wid)      # the edges of two rows never lie in one plane
            vb = max(-0.03, v0 + slip)
            p = [at(u0 + g, vb, t + j1), at(u1 - g, vb, t + j2), at(u1 - g, ve, 0.02), at(u0 + g, ve, 0.02),
                 at(u0 + g, vb, 0), at(u1 - g, vb, 0), at(u1 - g, ve, -.04), at(u0 + g, ve, -.04)]
            f, cs = [(0, 1, 2, 3), (4, 5, 1, 0), (5, 6, 2, 1), (7, 4, 0, 3)], [col] * 4
            if under and not skip and i == 0 and ve >= 1:      # its upper end not in one plane with the end of the boards
                p[6:] = [at(u, 1 - .02 / max(0.1, (d - a).length), -.04) for u in (u1 - g, u0 + g)]
            if skip or i == 0 or not under:    # no boards below: the plate has a back of its own
                f, cs = f + [(7, 6, 5, 4), (2, 6, 7, 3)], cs + [under or col, col]
            else:                              # rim sunk into the boards
                vr = min(ve, 1 - .02 / max(0.1, (d - a).length))
                p[4:] = [at(u0 + g, vb, -.03), at(u1 - g, vb, -.03), at(u1 - g, vr, -.03), at(u0 + g, vr, -.03)]
            part.add((p, f), cs, None, tn, [0.15, 0.9, 0.6, 0.6, 0.0, 0.0][:len(f)], True, False)
    if under and not skip:                     # boards under the plates
        lo, hi = [at(u, v, -.05) for u, v in ((0, 0), (1, 0), (1, 1), (0, 1))], [at(u, v, .008) for u, v in ((0, 0), (1, 0), (1, 1), (0, 1))]
        if (d - c).length < 1e-4:              # up to a point
            lo, hi = lo[:3], hi[:3]
        part.add(geo_loft([[tuple(q) for q in lo], [tuple(q) for q in hi]]), under, None, 1.0, None, True)
    return n


def _sheet_roof_far(part, at, rows, cols, color, skip, t, under, tint, r, alt, share):
    """LOD 1 and 2 of sheet_roof(): one closed slab of coloured cells."""
    here = [[not (skip and skip((j + .5) / cols, (i + .5) / rows)) for j in range(cols)] for i in range(rows)]
    for i in range(rows - 1):                  # cells that touch only at a corner get a neighbour
        for j in range(cols - 1):
            if here[i][j] == here[i + 1][j + 1] != here[i][j + 1] == here[i + 1][j]:
                here[i][j] = here[i][j + 1] = True
    verts, index, faces, cs, ts = [], {}, [], [], []
    point = (at(0, 1) - at(1, 1)).length < 1e-4

    def v(i, j, up):
        if point and i == rows:
            j = 0
        k = (i, j, up)
        if k not in index:
            index[k] = len(verts)
            verts.append(at(j / cols, i / rows, t if up else -.05))
        return index[k]

    def face(ids, col, tn):
        ids = [q for n_, q in enumerate(ids) if q != ids[n_ - 1]]
        if len(ids) > 2:
            faces.append(ids)
            cs.append(col)
            ts.append(tn)
    get = lambda i, j: 0 <= i < rows and 0 <= j < cols and here[i][j]
    below = under or color
    for i in range(rows):
        for j in range(cols):
            tn = tint if isinstance(tint, float) else r.uniform(*tint)
            if not here[i][j]:
                continue
            face([v(i, j, 1), v(i, j + 1, 1), v(i + 1, j + 1, 1), v(i + 1, j, 1)], alt if share > .15 and rows * cols > 1 and r.random() < share else color, tn)
            if skip or cols * rows == 1:
                face([v(i + 1, j, 0), v(i + 1, j + 1, 0), v(i, j + 1, 0), v(i, j, 0)], below, 1.0)
            for (i2, j2), (a, b) in (((i - 1, j), ((i, j), (i, j + 1))), ((i, j + 1), ((i, j + 1), (i + 1, j + 1))),
                                     ((i + 1, j), ((i + 1, j + 1), (i + 1, j))), ((i, j - 1), ((i + 1, j), (i, j)))):
                if not get(i2, j2):
                    face([v(*a, 0), v(*b, 0), v(*b, 1), v(*a, 1)], color, .95)
    if not skip and cols * rows > 1:           # underside in one piece
        ring = [(0, j) for j in range(cols)] + [(i, cols) for i in range(rows)] + [(rows, j) for j in range(cols, 0, -1)] + [(i, 0) for i in range(rows, 0, -1)]
        face([v(*q, 0) for q in ring][::-1], below, 1.0)
    if faces:
        part.add((verts, faces), cs, None, ts, None, True, False)


def gable_roof(part, hx, hz, y, ridge, over=0.35, axis="x", rows=5, cols=9, color=COPPER, skip_front=None, skip_back=None,
               rafters=True, seed=0, ridge_cap=BRONZE, **kw):
    """Gable roof over a rectangle, eaves at y, ridge height `ridge` above the eaves, ridge along `axis`. skip_front /
    skip_back: missing plates of the two slopes, rafters stay visible in the holes."""
    M = Matrix.Identity(4) if axis == "x" else trs((0, 0, 0), (0, 90, 0))
    lx, lz = (hx, hz) if axis == "x" else (hz, hx)
    sl = ridge / lz
    yo = y - over * sl
    for s, sk in ((1, skip_front), (-1, skip_back)):
        e0, e1 = (-(lx + over) * s, yo, (lz + over) * s), ((lx + over) * s, yo, (lz + over) * s)
        r0, r1 = ((lx + over) * s, y + ridge, 0), (-(lx + over) * s, y + ridge, 0)
        sheet_roof(part, M @ Vector(e0), M @ Vector(e1), M @ Vector(r0), M @ Vector(r1), rows, cols, color, skip=sk, seed=seed + s, **kw)
        if rafters and sk and _LOD < 2:
            n = max(3, int(round(lx * 2 / 1.1)))
            for k in range(n + 1):
                x = -lx + 0.1 + (2 * lx - 0.2) * k / n
                part.beam(M @ Vector((x, y - 0.18, lz * s)), M @ Vector((x, y + ridge - 0.18, 0)), 0.13, 0.17, WOOD)
    if (skip_front or skip_back) and _LOD < 2:
        part.beam(M @ Vector((-lx, y + ridge - .2, 0)), M @ Vector((lx, y + ridge - .2, 0)), .18, .24, WOOD_D)
    if ridge_cap:
        k = max(2, int(round(lx))) if _LOD == 0 else 1
        r = rng("ridge", seed)
        for i in range(k):
            a, b = -(lx + over) + 2 * (lx + over) * i / k, -(lx + over) + 2 * (lx + over) * (i + 1) / k
            u = ((a + b) / 2 + lx + over) / (2 * (lx + over))
            if (skip_front and skip_front(u, .95)) or (skip_back and skip_back(1 - u, .95)):
                continue
            h = y + ridge
            F = M @ frame((0, 0, 0), (0, 0, -1), (0, 1, 0), (1, 0, 0))
            part.prism([(-.2, h - .2 * sl), (.2, h - .2 * sl), (.12, h + .2), (-.12, h + .2)], a + .01, b - .01, ridge_cap, F, 0, tint=r.uniform(.9, 1.05), keep=True)
    return y + ridge


def gable_wall(part, m, w, y, ridge, thick=0.5, color=STONE, seed=0, openings=(), skip=None, **kw):
    """Triangular masonry gable on top of a wall (wall frame), base width w at height y. skip(x, y) as in masonry()."""
    rows = max(2, int(round(ridge / .5)))

    def clip(yb, yt):
        half = w / 2 * max(0.0, 1 - (yt - y + 0.04) / ridge)
        return -half, half
    masonry(part, m, -w / 2, w / 2, y, y + ridge, thick, openings, None, color, seed=seed, course=ridge / rows, clip=clip, skip=skip, **kw)
    if not skip and not openings and _LOD < 2:         # closes the steps under the roof
        part.prism([(-w / 2, y), (w / 2, y), (0, y + ridge)], -thick * .8, -thick * .3, STONE_D, m, keep=True)


def bronze_hood(part, hx, hz, y, h, over=0.35, ch=0.8, color=BRONZE, seams=True, top=0.55, lip=0.45, m=None, seed=0):
    """Faceted bronze hood of the harbour towers: vertical lip, steep skirt, flat crown; seams = raised ribs."""
    def ring(s, yy, c):
        return [(x * s, yy, z * s) for x, z in reversed(outline_rect(hx + over, hz + over, c))]
    rings = [ring(0.93, y - 0.02, ch), ring(1.0, y + 0.06, ch), ring(1.0, y + lip, ch), ring(0.86, y + h * 0.62, ch * 1.02),
             ring(top, y + h, ch * 1.1)]
    part.loft(rings, color, m, keep=True)
    if seams and _LOD < 2:
        n = len(rings[0])
        M = m or Matrix.Identity(4)
        for k in range(n):
            for a, b in ((rings[2], rings[3]), (rings[3], rings[4])):
                p, q = Vector(a[k]), Vector(b[k])
                part.beam(M @ p, M @ q, 0.14, 0.1, BRONZE_D, up=Vector((p.x, 0.8 * hx, p.z)))
        part.lathe([(hx * .28, 0), (hx * .22, .18), (0, .26)], BRONZE_D, (M @ Vector((0, y + h, 0))), 8)
    return y + h


def shell_grid(part, rows, cols, here, point, color, inner, tints, round_=False, pole=False, edge=0.2):
    """Closed skin over a grid of plates: point(row, column, outside?) -> place, here[row, column] = plate present, tints likewise;
    color / inner may be functions (row, column) -> colour. round_: the last column meets the first; pole: the last row is one point."""
    verts, index, faces, cs, ts, es = [], {}, [], [], [], []

    def v(i, k, up):
        if round_:
            k %= cols
        q = (i, 0 if pole and i == rows else k, up)
        if q not in index:
            index[q] = len(verts)
            verts.append(point(i, q[1], up))
        return index[q]

    def face(ids, col, tn, e):
        ids = [q for n_, q in enumerate(ids) if q != ids[n_ - 1]]
        if len(ids) > 2:
            faces.append(ids)
            cs.append(col)
            ts.append(tn)
            es.append(e)
    pick = lambda c, i, k: c(i, k) if callable(c) else c
    for (i, k), on in here.items():
        if not on:
            continue
        col, tn = pick(color, i, k), tints[i, k]
        face([v(i, k, 1), v(i, k + 1, 1), v(i + 1, k + 1, 1), v(i + 1, k, 1)], col, tn, edge)
        face([v(i + 1, k, 0), v(i + 1, k + 1, 0), v(i, k + 1, 0), v(i, k, 0)], pick(inner, i, k), 1.0, 0.0)
        right, left = ((k + 1) % cols, (k - 1) % cols) if round_ else (k + 1, k - 1)
        for (i2, k2), (a, b) in (((i - 1, k), ((i, k), (i, k + 1))), ((i, right), ((i, k + 1), (i + 1, k + 1))),
                                 ((i + 1, k), ((i + 1, k + 1), (i + 1, k))), ((i, left), ((i + 1, k), (i, k)))):
            if not here.get((i2, k2)):
                face([v(*a, 0), v(*b, 0), v(*b, 1), v(*a, 1)], col, tn, 0.6)
    if faces:
        part.add((verts, faces), cs, None, ts, es, True, False)


def dome(part, r, y, h=None, n=16, rings=5, color=BRONZE, ribs=8, a0=0.0, a1=360.0, pos=(0, 0), thick=0.12, rib_color=BRONZE_D,
         skip=None, inner=STONE_DEEP):
    """Dome of single plates. a0..a1 leaves a slit; skip(angle, v) -> True drops a plate (0 = front, 90 = right)."""
    h = h or r
    rings_, n_ = (rings, n) if _LOD == 0 else ((3, max(8, n // 2)) if _LOD == 1 else (2, 8))
    ro = rng("dome", round(r, 2), round(y, 2))

    def p(a, v, g=0.0):
        w = v * math.pi / 2
        rr = (r + g) * math.cos(w)
        return (pos[0] + rr * math.sin(math.radians(a)), y + (h + g) * math.sin(w), pos[1] + rr * math.cos(math.radians(a)))
    full = a1 - a0 >= 359.9
    here, tn = {}, {}
    for i in range(rings_):
        for k in range(n_):
            tn[i, k] = ro.uniform(0.9, 1.07)
            here[i, k] = not (skip and skip((a0 + (a1 - a0) * (k + .5) / n_) % 360, (i + .5) / rings_))
    ring = lambda k: k % n_ if full else k
    for i in range(rings_ - 1):                # plates that touch only at a corner get a neighbour
        for k in range(n_ if full else n_ - 1):
            k2 = ring(k + 1)
            if here[i, k] == here[i + 1, k2] != here[i, k2] == here[i + 1, k]:
                here[i, k] = here[i, k2] = True
    shell_grid(part, rings_, n_, here, lambda i, k, up: p(a0 + (a1 - a0) * k / n_, i / rings_, 0.0 if up else -thick), color, inner, tn, full, True)
    if ribs and _LOD < 2:
        for k in range(ribs + (0 if full else 1)):
            a = a0 + (a1 - a0) * k / ribs
            part.sweep([p(a, min(v / rings_, .88), 0.03) for v in range(rings_ + 1)], [(-.09, -.03 - thick / 2), (.09, -.03 - thick / 2), (.09, .07), (-.09, .07)], rib_color,
                       up=(math.sin(math.radians(a)), 0.3, math.cos(math.radians(a))), keep=True)


# ------------------------------------------------------------------ ground
def foundation(part, outline, top=0.0, depth=FOUNDATION, grow=0.2, seed=0, rough=True):
    """Solid footing over the whole outline from -depth to `top`: closed body plus two courses of rough blocks right
    under the ground line. Every separate footing needs its own call."""
    d = depth + 0.05
    if poly_area(outline) < 0:
        outline = outline[::-1]
    poly = poly_inset(outline, -grow)
    part.plate(poly, -d, top - 0.02, STONE_D, keep=True)
    if rough and _LOD == 0:
        ol = poly[::-1]
        for i, (m, w) in enumerate(edges_of(ol)):
            r = rng("found", seed, i)
            for yb, yt in ((-1.25, -0.6), (-0.6, min(0.0, top) - 0.02)):
                x = -w / 2
                while x < w / 2 - 0.05:
                    e = min(w / 2, x + r.uniform(0.9, 1.9))
                    if w / 2 - e < 0.5:
                        e = w / 2
                    _pillow(part, m, x, e, yb, yt, r.uniform(0.03, 0.12), STONE if r.random() < .3 else STONE_D, r.uniform(.9, 1.1), 0.08, r)
                    x = e


def floor_slabs(part, x0, x1, z0, z1, y, size=1.5, t=0.12, color=STONE_L, alt=STONE, seed=0, missing=0.0, cut=None):
    """Paving of single slabs, top at y. cut(x, z) -> True leaves a slab out."""
    if _LOD:                                    # the coarse slab ends just behind the wall faces
        x0, x1, z0, z1 = x0 + .012, x1 - .012, z0 + .012, z1 - .012
    if _LOD == 2:
        part.plate([(x0, z1), (x1, z1), (x1, z0), (x0, z0)], y - t, y, color, keep=True)
        return
    r = rng("floor", seed, round(x0 - (.012 if _LOD else 0), 2), round(z0 - (.012 if _LOD else 0), 2))
    nz = max(1, int(round((z1 - z0) / size)))
    far = []
    for i in range(nz):
        far.append([])
        a, b = z0 + (z1 - z0) * i / nz, z0 + (z1 - z0) * (i + 1) / nz
        x = x0 - (size * 0.5 if i % 2 else 0)
        while x < x1 - 0.05:
            w = size * r.uniform(0.75, 1.35)
            l, h = max(x0, x), min(x1, x + w)
            x += w
            tn, dy, col = r.uniform(0.9, 1.08), r.uniform(-0.025, 0.025), alt if r.random() < 0.35 else color
            if h - l < 0.12 or r.random() < missing or (cut and cut((l + h) / 2, (a + b) / 2)):
                continue
            g, c = 0.015, 0.03
            if _LOD:
                far[-1].append((l, h, col, tn))
                continue
            v = [(l + g, y - t, b - g), (h - g, y - t, b - g), (h - g, y - t, a + g), (l + g, y - t, a + g),
                 (l + g + c, y + dy, b - g - c), (h - g - c, y + dy, b - g - c), (h - g - c, y + dy, a + g + c), (l + g + c, y + dy, a + g + c)]
            part.add((v, [(4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (3, 2, 1, 0)]), col, None, tn,
                     [0.1, .6, .6, .6, .6, 0], True, False)
    if _LOD:                                    # one closed slab; its rows run along +z, seen from above as a wall frame
        rows = []
        for i, cells in enumerate(far):
            runs = []
            for q in cells:
                if runs and q[0] - runs[-1][-1][1] < 0.02:
                    runs[-1][-1] = (runs[-1][-1][0], q[0], *runs[-1][-1][2:])
                    runs[-1].append(q)
                else:
                    runs.append([q])
            rows.append((z0 + (z1 - z0) * i / nz, z0 + (z1 - z0) * (i + 1) / nz, runs))
        for (_, _, low), (_, _, high) in zip(rows, rows[1:]):      # slabs that touch only at a corner are parted
            for s in high:
                for q in low:
                    if abs(s[0][0] - q[-1][1]) < 0.012:
                        s[0] = (q[-1][1] + 0.012, *s[0][1:])
                    if abs(s[-1][1] - q[0][0]) < 0.012:
                        s[-1] = (s[-1][0], q[0][0] - 0.012, *s[-1][2:])
        # frame: x = x, y = z of the floor, z = down; mirrored, so add() turns the faces (determinant < 0)
        rows_shell(part, frame((0, 0, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0)), rows, y, y - t, (color, 1), (color, .9), (color, .9), (color, .9),
                   (color, .9))


def rubble(part, centre, spread, n=10, size=0.55, color=STONE, seed=0, sediment=True):
    """Heap of broken blocks around a point on the ground, half sunk in."""
    r = rng("rubble", seed, centre[0], centre[2])
    cx, cy, cz = centre
    for k in range(n):
        a, d = r.uniform(0, 2 * math.pi), math.sqrt(r.random())
        s = size * r.uniform(0.5, 1.35) * (1.15 - 0.5 * d)
        part.rock((cx + math.cos(a) * d * spread[0], cy + s * 0.25 + (1 - d) * size * 0.5, cz + math.sin(a) * d * spread[1]),
                  (s * r.uniform(.9, 1.5), s * r.uniform(.6, 1), s), color if r.random() < .75 else STONE_L,
                  (r.uniform(-25, 25), r.uniform(0, 360), r.uniform(-25, 25)), seed * 31 + k)
    if sediment and _LOD < 2:
        part.add(geo_lathe([(1.0, -0.2), (0.75, 0.08), (0.35, 0.2), (0, 0.24)], seg(9)), "sediment",
                 trs((cx, cy, cz), (0, r.uniform(0, 90), 0), (spread[0] * 1.05, size * 1.1, spread[1] * 1.05)))


def sand_drift(part, pos, size, seed=0, color="sediment", rot=0.0):
    """Flat drift of dry sediment (corners, door sills)."""
    r = rng("drift", seed, pos[0])
    v, f = geo_lathe([(1.0, -0.15), (0.7, 0.35), (0.3, 0.85), (0, 1.0)], seg(9))
    v = [(x * (1 + r.uniform(-.12, .12)), y, z * (1 + r.uniform(-.12, .12))) for x, y, z in v]
    part.add((v, f), color, trs(pos, (0, rot, 0), (size[0] / 2, size[1], size[2] / 2)))


# ------------------------------------------------------------------ overgrowth
def roots(part, m, x, y, length, r=0.11, n=3, seed=0, color=ROOT, z=0.04, spread=0.5, over=0.5):
    """Strangler root on a wall frame: comes over the crown at (x, y) (over = metres behind it), splits into n strands
    that crawl down the face."""
    if _LOD == 2:
        return
    ro = rng("roots", seed, round(x, 2))
    for k in range(n):
        rr = r * ro.uniform(0.6, 1.1) if k else r
        ln = length * (1.0 if k == 0 else ro.uniform(0.45, 0.95))
        steps = max(4, int(ln / 0.55)) if _LOD == 0 else 3
        px = x + (k - (n - 1) / 2) * spread * 0.35
        pts = [Vector((px * 0.8 + x * 0.2, y + 0.05, -over)), Vector((px, y + rr * 0.8, -0.08))]
        drift = ro.uniform(-1, 1) * spread / steps + (k - (n - 1) / 2) * spread * 0.35 / steps
        for s in range(1, steps + 1):
            px += drift + ro.uniform(-0.16, 0.16)
            pts.append(Vector((px, y - ln * s / steps, z + rr * 0.45 + ro.uniform(0, 0.05))))
        part.tube(pts, rr, rr * 0.25, color if ro.random() < .7 else "root_dark", 5, m, ro.uniform(.9, 1.1), keep=True)
        if _LOD == 0 and k < 2 and len(pts) > 4:   # side shoots
            q = pts[len(pts) // 2]
            s = ro.choice((-1, 1))
            part.tube([q, q + Vector((s * .3, -.25, .02)), q + Vector((s * .5, -.75, .0))], rr * .5, rr * .15, color, 4, m)


def _leaf(part, m, p, down, side, size, color, tint):
    """Folded leaf facing the outside of the wall frame: a flat closed body of four triangles, its fold runs down the middle."""
    p, down, side = Vector(p), Vector(down) * size, Vector(side) * size * 0.42
    v = [p, p + down * 0.45 + side, p + down + Vector((0, 0, size * .16)), p + down * 0.45 - side]
    part.add((v, [(0, 2, 1), (0, 3, 2), (0, 1, 3), (2, 3, 1)]), color, m, tint, None, True)


def vines(part, m, x0, x1, y, length, density=1.0, z=0.06, seed=0, color=LEAF, leaf=0.3, stem=True):
    """Curtain of hanging tendrils with leaves in a wall frame from height y downwards (length = longest)."""
    if _LOD == 2:
        return
    ro = rng("vines", seed, round(x0, 2), round(y, 2))
    n = max(1, int(round((x1 - x0) * 2.2 * density)))
    for k in range(n):
        x, ln = x0 + (x1 - x0) * (k + ro.random()) / n, length * ro.uniform(0.3, 1.0)
        steps = max(2, int(ln / (leaf * 0.8)))
        px, pts = x, []
        for s in range(steps + 1):
            pts.append(Vector((px, y + 0.08 - ln * s / steps, z + ro.uniform(0, 0.05))))
            px += ro.uniform(-0.09, 0.09)
        for s in range(1, steps, 2):                 # every second leaf sits on the straight piece of the stem
            pts[s] = (pts[s - 1] + pts[s + 1]) / 2
        root = Vector((x, y - min(0.5, ln * 0.4), -0.1))   # every tendril grows out of the wall, below a broken crown too
        if _LOD:                                     # far away: a garland of long leaves, each starts in the tip of the last
            knots = [root] + [q + Vector((.1 if k_ % 2 else -.1, 0, 0)) for k_, q in enumerate(pts[1::3])]
            for q, q2 in zip(knots, knots[1:]):
                d = q2 - q
                s_ = Vector((-d.y, d.x, 0)).normalized() * leaf * ro.uniform(.45, .7)
                back = Vector((0, 0, .025))
                part.add(([q, q + d * .5 + s_ - back, q2 + d.normalized() * .06, q + d * .5 - s_ - back], [(0, 2, 1), (0, 3, 2), (0, 1, 3), (2, 3, 1)]),
                         color if ro.random() < .8 else MOSS, m, ro.uniform(.82, 1.15), None, True)
            continue
        if stem:
            part.tube([root] + [q - Vector((0, 0, .012)) for q in pts[::2] + ([pts[-1]] if len(pts) % 2 == 0 else [])], 0.022, 0.012, "root_dark", 3, m, keep=True)
        for s, p in enumerate(pts):
            sz = leaf * (1.1 - 0.5 * s / steps) * ro.uniform(0.8, 1.25)
            a = ro.uniform(0.35, 1.0) * (1 if s % 2 else -1)
            _leaf(part, m, p, (math.sin(a), -math.cos(a), 0.12), (math.cos(a), math.sin(a), 0), sz, color if ro.random() < .8 else MOSS, ro.uniform(.82, 1.15))


def moss_pad(part, pos, size, seed=0, color=MOSS, m=None):
    """Low cushion of moss (pos = middle of its underside)."""
    if _LOD == 2:
        return
    r = rng("moss", seed, round(pos[0], 2), round(pos[2], 2))
    v, f = geo_lathe([(0.5, 0), (0.42, 0.62), (0, 1.0)], 7 if _LOD == 0 else 5)
    v = [(x * r.uniform(.8, 1.2), y * r.uniform(.85, 1.1), z * r.uniform(.8, 1.2)) for x, y, z in v]
    turn, tint = r.uniform(0, 360) if m is None else 0, r.uniform(.88, 1.08)
    low = -.02 * r.random() / max(.02, size[1])     # undersides of two cushions never lie in one plane
    v = [(x, y if y > 0 else low, z) for x, y, z in v]
    part.add((v, f), color, (m or Matrix.Identity(4)) @ trs(pos, (0, turn, 0), size), tint)


def _tongue(part, m, c, y, t, h, r):
    """Moss hanging over an edge at height y of a wall frame."""
    part.add(([(c - t, y + .05, .1), (c + t, y + .05, .1), (c + t * .55, y - h * .6, .12), (c + r.uniform(-.1, .1), y - h, .09),
               (c - t * .6, y - h * .5, .12), (c, y - h * .3, -.09)], [(4, 3, 2, 1, 0), (0, 1, 5), (1, 2, 5), (2, 3, 5), (3, 4, 5), (4, 0, 5)]),
             MOSS, m, r.uniform(.85, 1.05), None, True)


def moss_edge(part, m, x0, x1, y, z=-0.1, cover=0.6, drip=0.35, seed=0):
    """Moss along an INTACT ledge or cornice at height y of a wall frame (broken crowns get theirs from masonry())."""
    if _LOD == 2:
        return
    r = rng("mossedge", seed, round(x0, 2), round(y, 2))
    x = x0
    while x < x1:
        w = r.uniform(0.5, 1.3)
        if r.random() < cover:
            c = min(x + w / 2, x1 - .2)
            moss_pad(part, (c, y - .02, z), (w, r.uniform(.1, .2), r.uniform(.45, .8)), seed + int(x * 9), m=m)
            if r.random() < 0.7 and _LOD == 0:
                _tongue(part, m, c, y, w * .32, drip * r.uniform(.5, 1.4), r)
        x += w


def broad_plant(part, pos, r=0.8, leaves=7, seed=0, color=TEAL):
    """Broad-leaved shore plant of the reference images."""
    if _LOD == 2:
        return
    ro = rng("plant", seed, round(pos[0], 2))
    p = Vector(pos)
    for k in range(leaves if _LOD == 0 else leaves // 2):
        a = 2 * math.pi * k / leaves + ro.uniform(-.25, .25)
        d, s = Vector((math.sin(a), 0, math.cos(a))), Vector((math.cos(a), 0, -math.sin(a)))
        L, w, u = r * ro.uniform(.75, 1.15), r * .2, ro.uniform(.55, 1.0)
        pts = [p, p + d * L * .35 + Vector((0, L * .5 * u, 0)), p + d * L * .8 + Vector((0, L * .62 * u, 0)), p + d * L * 1.15 + Vector((0, L * .35 * u, 0))]
        v = [pts[0], pts[1] + s * w, pts[1] - Vector((0, .05, 0)), pts[1] - s * w, pts[2] + s * w * .9, pts[2] - Vector((0, .06, 0)), pts[2] - s * w * .9, pts[3]]
        v += [v[2] - Vector((0, .035, 0)), v[5] - Vector((0, .03, 0))]          # keel: the underside is a second, lower skin
        part.add((v, [(0, 1, 2), (0, 2, 3), (1, 4, 5, 2), (2, 5, 6, 3), (4, 7, 5), (5, 7, 6),
                      (0, 8, 1), (0, 3, 8), (1, 8, 9, 4), (8, 3, 6, 9), (4, 9, 7), (9, 6, 7)]), color, None, ro.uniform(.82, 1.12), None, True)


# ------------------------------------------------------------------ small fittings
def mooring_ring(part, m, x, y, d=0.8, plate=True):
    """Bronze mooring ring on a wall frame (centre of its plate at x, y)."""
    if plate:
        part.box((x, y, 0.06), (d * .62, d * .8, 0.14), BRONZE_D, ch=0.03, m=m)
    part.rod((x - d * .2, y + d * .18, .2), (x + d * .2, y + d * .18, .2), d * .09, BRONZE, 6, m=m)
    part.torus((x, y - d * .22, .2), (0, 0.18, 1), d * .4, d * .085, BRONZE, 12, 5, m=m)


def bollard(part, pos, h=0.85, r=0.3):
    part.lathe([(r * 1.35, 0), (r * 1.35, .12), (r, .14), (r * .75, h * .55), (r * .8, h * .7), (r * 1.15, h * .82), (r * 1.1, h * .93), (0, h)],
               BRONZE, pos, 10, keep=_LOD < 2)


def chain(part, pts, r=0.05, color=BRONZE_D, link=0.26):
    """Chain along a polyline: alternating flat links (LOD0), a plain rope further away."""
    pts = [Vector(p) for p in pts]
    if _LOD:
        if _LOD == 1:
            part.tube(pts, r, r, color, 4)
        return
    d, k = [], 0
    for a, b in zip(pts, pts[1:]):
        n = max(1, int(round((b - a).length / link)))
        for i in range(n):
            p, q = a.lerp(b, i / n), a.lerp(b, (i + 1) / n)
            e = (q - p) * 0.14
            part.beam(p - e, q + e, r * (2.6 if k % 2 else 1.0), r * (1.0 if k % 2 else 2.6), color)
            k += 1
    return d


def crate(part, pos, size=(0.9, 0.8, 0.9), rot=0.0, color=WOOD, lid=True, seed=0):
    M = trs(pos, (0, rot, 0))
    x, y, z = size
    part.box((0, y / 2, 0), (x, y, z), color, m=M)
    if _LOD == 0:
        for s in (-1, 1):
            for t in (-1, 1):
                part.box((s * (x / 2 - .05), y / 2, t * (z / 2 - .05)), (.14, y + .04, .14), WOOD_D, m=M)
        part.box((0, y * .5, 0), (x + .05, .1, z + .05), BRONZE_D, m=M)


def barrel(part, pos, r=0.36, h=0.95, axis=(0, 1, 0), color=WOOD):
    part.lathe([(r * .82, 0), (r, h * .35), (r, h * .65), (r * .82, h)], color, pos, 9, axis=axis)
    if _LOD == 0:
        for t in (.16, .84):
            w = min(.05, h * .06)
            part.lathe([(r * .8, h * t - w), (r * .98, h * t - w * .7), (r * .98, h * t + w * .7), (r * .8, h * t + w)], BRONZE_D, pos, 9, axis=axis)


def sun_sign(part, m, r=0.8, color=BRONZE, waves=True, glow=None):
    """Emblem of the civilisation (vane, crest): sun disc with eight rays over three wave bars, in the xy plane of m,
    centre at the origin, readable from both sides. glow = part for a glowing core (e.g. the reveal part itself)."""
    part.lathe([(r * .5, -.07), (r * .58, 0), (r * .5, .07)], color, (0, 0, 0), 14, m=m, axis=(0, 0, 1), keep=True)
    for k in range(8):
        a = math.pi * 2 * k / 8
        if waves and math.sin(a) < -0.2:
            continue
        d = Vector((math.cos(a), math.sin(a), 0))
        s = Vector((-d.y, d.x, 0))
        L = r * (1.0 if k % 2 == 0 else .86)
        part.prism([tuple((d * r * .53 + s * r * .1).xy), tuple((d * r * .53 - s * r * .1).xy), tuple((d * L).xy)], -.045, .045, BRONZE_D if k % 2 else color, m)
    if waves:
        for row in range(3):
            w = r * (1.5 - row * .32)
            pts = [(-w / 2 + w * i / 8, -r * (.72 + row * .24) + _wave(i / 8, r * .05, .5), 0) for i in range(9)]
            e = min(.05, r * .07)
            part.sweep(pts, [(-e, -e), (e, -e), (e, e), (-e, e)], color, m=m)
        part.box((0, -r * 1.0, 0), (.1, r * 1.1, .07), BRONZE_D, m=m)
    if glow is not None:
        glow.lathe([(r * .36, -.11), (r * .36, .11)], "glow_amber", (0, 0, 0), 10, m=m, axis=(0, 0, 1), keep=True)


# ------------------------------------------------------------------ model
class Model:
    """What a build function gets. main = LOD mesh; lines = <Model>_Lines; reveal(pivot) = <Model>_Reveal; col() = next
    collision body, at most eight. A body may hold several boxes, but the game takes the bounding box of every body that
    fills at least 70 % of it as masonry: one body per wall / pier / slab, never one box over a room."""

    def __init__(self, spec):
        self.spec, self.name = spec, spec.name
        suffix = "" if _LOD == 0 else "__L%d" % _LOD
        self.main = Part(self, self.name + suffix)
        self.lines = Part(self, self.name + "_Lines")
        self._reveal = None
        self.cols = []

    def reveal(self, pivot):
        """The moving part, modelled in rest pose in model space; pivot = its axis point. Call once, reuse the result."""
        if self._reveal is None:
            self._reveal = Part(self, self.name + "_Reveal", pivot)
        return self._reveal

    def col(self):
        c = Part(self, "COL_%s_%02d" % (self.name, len(self.cols) + 1), collider=True)
        self.cols.append(c)
        return c

    def col_box(self, pos, size, rot=(0, 0, 0), into=None):
        """One box as its own body, or added to an existing body (into=)."""
        c = into or self.col()
        c.add(geo_box(), STONE, trs(pos, rot, size))
        return c

    def col_walls(self, outline, y0, y1, thick=0.6, openings=None, inset=0.0):
        """Walls of a room with free door openings (openings as for walls()): one body per axis-aligned wall (the game reads
        the bounds of a body as solid masonry), all slanted walls share one more. Returns the bodies."""
        bodies, slanted = [], None
        for i, (m, w) in enumerate(edges_of(outline, 0.0, inset)):
            if max(abs(m.col[2].x), abs(m.col[2].z)) > 0.999:
                c = self.col()
                bodies.append(c)
            else:
                c = slanted = slanted or self.col()
            xs = [-w / 2]
            for o in sorted((openings or {}).get(i, ()), key=lambda o: o.x):
                if o.y > 0.9:
                    continue
                a, b = o.x - o.w / 2, o.x + o.w / 2
                c.add(geo_box(), STONE, m @ trs(((xs[-1] + a) / 2, (y0 + y1) / 2, -thick / 2), (0, 0, 0), (a - xs[-1], y1 - y0, thick)))
                t = o.y + o.h
                if y1 - t > 0.05:
                    c.add(geo_box(), STONE, m @ trs((o.x, (t + y1) / 2, -thick / 2), (0, 0, 0), (o.w, y1 - t, thick)))
                xs.append(b)
            c.add(geo_box(), STONE, m @ trs(((xs[-1] + w / 2) / 2, (y0 + y1) / 2, -thick / 2), (0, 0, 0), (w / 2 - xs[-1], y1 - y0, thick)))
        return bodies + ([slanted] if slanted else [])


class Spec:
    def __init__(self, name, size, height, bury, fn, reveal=None, site=True, interior=(), budget=12000, moss=0.5, sediment=0.6):
        self.name, self.size, self.height, self.bury, self.fn, self.reveal = name, size, height, bury, fn, reveal
        self.site, self.interior, self.budget, self.moss, self.sediment = site, list(interior), budget, moss, sediment
        self.module = fn.__module__


REGISTRY = {}


def model(name, size, height, bury, reveal=None, site=True, interior=(), budget=12000, moss=0.5, sediment=0.6):
    """Decorator of a build function fn(m: Model). size = nominal footprint (x, z), height = nominal height, bury =
    metres of earth, reveal = (kind, amount): "rise" metres along +y, "turn" and "open" degrees about the
    vertical axis through the pivot (door leaf: pivot at the hinge), interior = [(cx, cy, cz, sx, sy, sz)], budget = LOD0 triangles (big ones up to 16000),
    moss / sediment 0..1 = strength of the automatic weathering."""
    def deco(fn):
        REGISTRY[name] = Spec(name, size, height, bury, fn, reveal, site, interior, budget, moss, sediment)
        return fn
    return deco


# ------------------------------------------------------------------ mesh output: weathering, AO, classes
def _smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def _mix(a, b, t):
    return tuple(p + (q - p) * t for p, q in zip(a, b))


def weather(key, rgb, p, n, ao, spec):
    """Colour of one face corner: age, damp, sediment stain and moss (sRGB in, sRGB out)."""
    low = noise.noise(p * 0.35) * 0.5 + 0.5
    mid = noise.noise(p * 1.1 + Vector((7, 3, 1))) * 0.5 + 0.5
    if key in STONES:
        k = 0.88 + 0.2 * low
        rgb = tuple(c * k for c in rgb)
        rgb = _mix(rgb, (0.50, 0.42, 0.60), 0.35 * _smooth(0.55, 0.85, mid))
        if n.y > 0.55 and spec.moss:
            rgb = _mix(rgb, PALETTE[MOSS][0], spec.moss * 1.3 * _smooth(0.55, 0.75, low * 0.6 + mid * 0.4 + 0.12) * 0.75)
        damp = _smooth(2.6, 0.2, p.y + (mid - 0.5) * 1.6)
        if spec.sediment:
            rgb = _mix(rgb, (0.74, 0.47, 0.32), min(0.6, spec.sediment * (0.42 * damp + (0.35 * damp if n.y > 0.5 else 0))))
    elif PALETTE[key][1] == BRASS:
        streak = noise.noise(Vector((p.x * 2.2, p.y * 0.5, p.z * 2.2))) * 0.5 + 0.5
        t = _smooth(0.5, 0.78, streak * 0.65 + low * 0.35 + (1 - ao) * 0.25 - 0.04)
        rgb = _mix(rgb, PALETTE[PATINA][0], t * 0.8)
        rgb = tuple(c * (0.86 + 0.2 * mid) for c in rgb)
    elif key == COPPER:
        rgb = _mix(rgb, (0.40, 0.76, 0.66), 0.7 * _smooth(0.45, 0.8, mid))
        rgb = _mix(rgb, PALETTE[BRONZE_D][0], 0.55 * _smooth(0.62, 0.8, 1 - low))
    elif PALETTE[key][1] == WOODC:
        rgb = _mix(rgb, (0.55, 0.50, 0.50), 0.4 * mid)
        rgb = tuple(c * (0.85 + 0.25 * low) for c in rgb)
    elif PALETTE[key][1] == FOLIAGE:
        rgb = tuple(c * (0.8 + 0.35 * low) for c in rgb)
    return rgb


def slot_of(key):
    return "PH_" + key if key.startswith("glow") else "PH_coast"


def to_object(part, spec, coll):
    """Part -> Blender object with split-by-angle normals. Colours follow in bake()."""
    piv = part.pivot
    me = bpy.data.meshes.new(part.name)
    me.from_pydata([B(v - piv) for v in part.verts], [], [f[::-1] for f in part.faces])
    me.validate(clean_customdata=False)
    ob = bpy.data.objects.new(part.name, me)
    coll.objects.link(ob)
    ob.location = B(piv)
    if part.collider:
        ob.display_type = 'WIRE'
        ob.hide_render = True
        ob["ph_collider"] = True
    else:
        if len(me.polygons) != len(part.faces):
            raise RuntimeError("%s: %d degenerate faces" % (part.name, len(part.faces) - len(me.polygons)))
        slots = []
        for k in part.col:
            if slot_of(k) not in slots:
                slots.append(slot_of(k))
        for s in slots:
            me.materials.append(material(s))
        me.polygons.foreach_set("material_index", [slots.index(slot_of(k)) for k in part.col])
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        me.set_sharp_from_angle(angle=math.radians(32))
        me.attributes.new("src", 'INT', 'FACE').data.foreach_set("value", part.src)
    part.obj = ob
    return ob


_DIRS = None


def bake(parts, spec, reach=1.7, rays=14, strength=0.85, floor=0.12):
    """Vertex AO over all parts of one LOD, then colour (with weathering), class and edge mask."""
    global _DIRS
    if _DIRS is None:
        _DIRS, g = [], math.pi * (3 - math.sqrt(5))
        for i in range(rays):
            z = 1 - (i + .5) / rays
            r = math.sqrt(1 - z * z)
            _DIRS.append(Vector((math.cos(i * g) * r, math.sin(i * g) * r, max(.08, z))).normalized())
    verts, polys = [], []
    for part in parts:
        base = len(verts)
        verts += part.verts
        polys += [[base + i for i in f] for f in part.faces]
    if not verts:
        return
    bvh = BVHTree.FromPolygons(verts, polys, all_triangles=False)
    for part in parts:
        me = part.obj.data
        P = [part.verts[i] for i in range(len(part.verts))]
        cols, uv = [], []
        cache = {}
        glow = [PALETTE[k][1] == CRYSTAL for k in part.col]
        for fi, f in enumerate(part.faces):
            nrm = Vector((0, 0, 0))
            for i in range(1, len(f) - 1):
                nrm += (P[f[i]] - P[f[0]]).cross(P[f[i + 1]] - P[f[0]])
            nrm = nrm.normalized() if nrm.length > 1e-9 else Vector((0, 1, 0))
            key, tint = part.col[fi], part.tint[fi]
            rgb0, cls = PALETTE[key]
            t = nrm.orthogonal().normalized()
            b = nrm.cross(t)
            nk = (round(nrm.x, 1), round(nrm.y, 1), round(nrm.z, 1))
            for vi in f[::-1]:                 # same corner order as the reversed mesh face
                p = P[vi]
                if glow[fi]:
                    ao = 1.0
                else:
                    ck = (round(p.x, 2), round(p.y, 2), round(p.z, 2), nk)
                    ao = cache.get(ck)
                    if ao is None:
                        hit, o = 0.0, p + nrm * 0.02
                        for d in _DIRS:
                            loc, _, _, dist = bvh.ray_cast(o, t * d.x + b * d.y + nrm * d.z, reach)
                            if loc is not None:
                                hit += 1 - dist / reach * .6
                        ao = max(floor, 1 - strength * hit / len(_DIRS))
                        cache[ck] = ao
                rgb = rgb0 if glow[fi] else weather(key, tuple(c * tint for c in rgb0), p, nrm, ao, spec)
                cols += (*(min(1.0, max(0.0, c)) for c in rgb), ao)
                uv += (cls + 1, part.lineno[fi] if glow[fi] else part.edge[fi])
        me.uv_layers.new(name="UVMap")
        attr = me.color_attributes.new(name="Col", type='BYTE_COLOR', domain='CORNER')
        attr.data.foreach_set("color_srgb", cols)
        me.color_attributes.active_color = attr
        me.color_attributes.render_color_index = 0
        s = me.uv_layers.new(name="Surface")
        s.data.foreach_set("uv", uv)
        me.uv_layers.active = me.uv_layers["UVMap"]


def material(name):
    """Review material: vertex colour x AO; the game replaces it by FieldFinish / FieldGlow (names PH_glow*)."""
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    if name.startswith("PH_glow"):
        nt.links.new(vc.outputs[0], bsdf.inputs["Base Color"])
        nt.links.new(vc.outputs[0], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 1.6
        return mat
    ao = nt.nodes.new("ShaderNodeMath")
    ao.operation = 'MULTIPLY_ADD'
    nt.links.new(vc.outputs[1], ao.inputs[0])
    ao.inputs[1].default_value, ao.inputs[2].default_value = 0.85, 0.15
    mul = nt.nodes.new("ShaderNodeMix")
    mul.data_type, mul.blend_type = 'RGBA', 'MULTIPLY'
    mul.inputs["Factor"].default_value = 1
    nt.links.new(vc.outputs[0], mul.inputs["A"])
    nt.links.new(ao.outputs[0], mul.inputs["B"])
    nt.links.new(mul.outputs["Result"], bsdf.inputs["Base Color"])
    uv = nt.nodes.new("ShaderNodeUVMap")
    uv.uv_map = "Surface"
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(uv.outputs[0], sep.inputs[0])
    cmp = nt.nodes.new("ShaderNodeMath")
    cmp.operation = 'COMPARE'
    nt.links.new(sep.outputs[0], cmp.inputs[0])
    cmp.inputs[1].default_value, cmp.inputs[2].default_value = BRASS + 1, 0.5
    sc = nt.nodes.new("ShaderNodeMath")
    sc.operation = 'MULTIPLY'
    nt.links.new(cmp.outputs[0], sc.inputs[0])
    sc.inputs[1].default_value = 0.55
    nt.links.new(sc.outputs[0], bsdf.inputs["Metallic"])
    bsdf.inputs["Roughness"].default_value = 0.62
    return mat


def clear_all():
    for coll in (bpy.data.objects, bpy.data.meshes, bpy.data.materials, bpy.data.cameras, bpy.data.lights, bpy.data.worlds):
        for item in list(coll):
            coll.remove(item)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    sc = bpy.context.scene
    sc.unit_settings.system = 'METRIC'
    sc.unit_settings.scale_length = 1.0
