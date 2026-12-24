"""Seabed landmarks, part A (Meeresgrund): the skeleton of a leviathan, a colossal shell with a glowing pearl and a field of
hydrothermal vents. They stand on the floor of seas and lakes and are found by draining them; nothing is buried or dug free
(site=False, no reveal). Built like everything here in Unity space (metres, y up, front +z), see KIT_READY.md.

The shapes are organic, therefore this module brings its own tools: skin() closes rows of points to one body, melt() turns a
distance field into one body without inner faces (skull), Path carries a frame along a curve. Colours are own keys
("sa_*", "glow_*") next to those of the kit; the _Lines part holds glowing polyps.
"""
import math
import re

import bmesh
import bpy
import numpy as np

import st_kit as K
from st_kit import Matrix, Vector, cur_lod, frame, model, noise, rng, trs

DEEP, DEEPER = -3.3, -4.4             # foot of every body below the ground line; the long skeleton crosses more uneven ground

# names this module in the audit reports (otherwise findings carry no line)
if "meeresgrund_a" not in K.SOURCES.modules.pattern:
    K.SOURCES.modules = re.compile(K.SOURCES.modules.pattern + r"|^meeresgrund_a\.py$")

K.PALETTE.update({
    "sa_bone": ((0.86, 0.80, 0.68), K.MATTE),
    "sa_bone_light": ((0.95, 0.91, 0.81), K.MATTE),
    "sa_bone_dark": ((0.62, 0.53, 0.46), K.MATTE),
    "sa_marrow": ((0.38, 0.27, 0.27), K.MATTE),
    "sa_rock": ((0.46, 0.41, 0.52), K.MATTE),
    "sa_rock_dark": ((0.31, 0.27, 0.38), K.MATTE),
    "sa_sand": ((0.83, 0.68, 0.50), K.MATTE),
    "sa_shell": ((0.84, 0.72, 0.70), K.MATTE),
    "sa_shell_light": ((0.95, 0.88, 0.82), K.MATTE),
    "sa_shell_dark": ((0.58, 0.44, 0.52), K.MATTE),
    "sa_nacre": ((0.93, 0.88, 0.91), K.PAINTED),
    "sa_nacre_rose": ((0.93, 0.80, 0.87), K.PAINTED),
    "sa_nacre_teal": ((0.78, 0.89, 0.92), K.PAINTED),
    "sa_coral": ((0.96, 0.42, 0.36), K.MATTE),
    "sa_coral_tip": ((1.00, 0.72, 0.58), K.MATTE),
    "sa_violet": ((0.60, 0.36, 0.76), K.MATTE),
    "sa_violet_tip": ((0.84, 0.66, 0.96), K.MATTE),
    "sa_teal": ((0.12, 0.56, 0.60), K.MATTE),
    "sa_teal_light": ((0.26, 0.78, 0.74), K.MATTE),
    "sa_soot": ((0.20, 0.18, 0.23), K.MATTE),
    "sa_crust": ((0.36, 0.29, 0.31), K.MATTE),
    "sa_rust": ((0.66, 0.34, 0.18), K.MATTE),
    "sa_ochre": ((0.88, 0.62, 0.24), K.MATTE),
    "sa_sulphur": ((0.96, 0.86, 0.42), K.MATTE),
    "sa_chalk": ((0.90, 0.87, 0.82), K.MATTE),
    "sa_worm": ((0.90, 0.86, 0.80), K.MATTE),
    "sa_plume": ((0.88, 0.14, 0.18), K.MATTE),
    "glow_pearl_0": ((0.72, 0.44, 0.62), K.CRYSTAL),
    "glow_pearl_1": ((0.82, 0.55, 0.68), K.CRYSTAL),
    "glow_pearl_2": ((0.91, 0.67, 0.74), K.CRYSTAL),
    "glow_pearl_3": ((0.97, 0.79, 0.79), K.CRYSTAL),
    "glow_pearl": ((1.00, 0.89, 0.84), K.CRYSTAL),
    "glow_vent": ((1.00, 0.46, 0.12), K.CRYSTAL),
    "glow_vent_hot": ((1.00, 0.78, 0.30), K.CRYSTAL),
})

# these take part in the automatic weathering of the kit (soft patches, damp and sediment near the ground)
K.STONES += tuple(k for k in ("sa_bone", "sa_bone_light", "sa_bone_dark", "sa_rock", "sa_rock_dark", "sa_shell", "sa_soot", "sa_crust", "sa_rust", "sa_ochre", "sa_sulphur", "sa_chalk", "sa_nacre", "sa_nacre_rose",
                                     "sa_nacre_teal") if k not in K.STONES)


# ------------------------------------------------------------------ helpers of this module
def _n(x, y=0.0, z=0.0):
    return noise.noise(Vector((x, y, z)))


def q(n, least=3):
    """Number of steps of a grid in this level of detail."""
    return max(least, int(round(n * (1.0, 0.60, 0.32)[cur_lod()])))


def mix(a, b, t):
    return a + (b - a) * t


def ease(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def paint(verts, faces, fn):
    """fn(middle, normal, face number) -> (colour key, tint) for every face."""
    cols, tints = [], []
    for i, f in enumerate(faces):
        p = [Vector(verts[k]) for k in f]
        n = sum(((p[j] - p[0]).cross(p[j + 1] - p[0]) for j in range(1, len(p) - 1)), Vector())
        c, t = fn(sum(p, Vector()) / len(p), n.normalized() if n.length > 1e-12 else Vector((0, 1, 0)), i)
        cols.append(c)
        tints.append(t)
    return cols, tints


def wind(verts, faces):
    """Turns a closed body the right way round (paint() needs outward normals)."""
    c = sum(verts, Vector()) / len(verts)
    vol = sum((verts[f[0]] - c).dot((verts[f[i]] - c).cross(verts[f[i + 1]] - c)) for f in faces for i in range(1, len(f) - 1))
    return [f[::-1] for f in faces] if vol < 0 else faces


def skin(part, rows, colour, tip=False, tail=False, keep=True, m=None, loop=False):
    """One closed body over rows of equally many points. colour = key, or fn(row, column, middle, normal) -> (key, tint)
    (column -1 = cap). tip / tail: the last / first row runs into one point (True = its mean) instead of a flat cap.
    loop: the last row joins the first (rings)."""
    self = part                                             # noqa: F841  drawing pen: findings name the line that called skin()
    n = len(rows[0])
    verts = [(m @ Vector(p)) if m is not None else Vector(p) for r in rows for p in r]
    faces, where = [], []
    for i in range(len(rows) if loop else len(rows) - 1):
        a, b = i * n, ((i + 1) % len(rows)) * n
        for k in range(n):
            faces.append((a + k, a + (k + 1) % n, b + (k + 1) % n, b + k))
            where.append((i, k))
    if not loop:
        for end, row, point in ((0, 0, tail), (1, len(rows) - 1, tip)):
            ring = [row * n + k for k in range(n)]
            if point:
                mean = sum((verts[k] for k in ring), Vector()) / n
                verts.append(mean if point is True else m @ Vector(point) if m is not None else Vector(point))
                for k in range(n):
                    a, b = ring[k], ring[(k + 1) % n]
                    faces.append((a, b, len(verts) - 1) if end else (b, a, len(verts) - 1))
                    where.append((row, k))
            else:
                faces.append(tuple(ring) if end else tuple(ring[::-1]))
                where.append((row, -1))
    faces = wind(verts, faces)
    if isinstance(colour, str):
        cols, tints = colour, 1.0
    else:
        cols, tints = paint(verts, faces, lambda c, nn, i: colour(where[i][0], where[i][1], c, nn))
    part.add((verts, faces), cols, None, tints, None, keep)


class Path:
    """Smooth curve through control points by arc length, with a frame that follows `up` (y = up, z = along)."""

    def __init__(self, ctrl, up=(0, 1, 0)):
        c = [Vector(p) for p in ctrl]
        c = [c[0] * 2 - c[1]] + c + [c[-1] * 2 - c[-2]]
        self.p = []
        for i in range(1, len(c) - 2):
            a, b, d, e = c[i - 1:i + 3]
            for j in range(24):
                t = j / 24
                self.p.append(0.5 * ((2 * b) + (d - a) * t + (2 * a - 5 * b + 4 * d - e) * t * t + (3 * b - a - 3 * d + e) * t ** 3))
        self.p.append(c[-2])
        self.up = Vector(up)
        self.measure()

    def measure(self):
        self.s = [0.0]
        for a, b in zip(self.p, self.p[1:]):
            self.s.append(self.s[-1] + (b - a).length)
        self.length = self.s[-1]

    def at(self, s):
        s = min(max(s, 0.0), self.length)
        i = min(int(np.searchsorted(self.s, s, side="right")) - 1, len(self.p) - 2)
        return self.p[i].lerp(self.p[i + 1], (s - self.s[i]) / max(1e-9, self.s[i + 1] - self.s[i]))

    def along(self, s, d=0.12):
        return (self.at(min(s + d, self.length)) - self.at(max(s - d, 0.0))).normalized()

    def frame(self, s):
        z = self.along(s)
        x = self.up.cross(z).normalized()
        return frame(self.at(s), x, z.cross(x), z)

    def height(self, y):
        """Arc length at which the curve comes down to height y for the last time."""
        for i in range(len(self.p) - 1, 0, -1):
            if self.p[i - 1].y >= y:
                return self.s[i - 1]
        return self.length


# ------------------------------------------------------------------ distance fields -> one body
def smin(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)


def smax(a, b, k):
    return -smin(-a, -b, k)


def f_ball(P, c, r):
    """Ellipsoid (approximate distance)."""
    r = np.asarray(r, dtype=float)
    d = (P - np.asarray(c, dtype=float)) / r
    k0 = np.sqrt((d * d).sum(-1)) + 1e-9
    k1 = np.sqrt(((d / r) ** 2).sum(-1)) + 1e-9
    return k0 * (k0 - 1) / k1


def f_bone(P, a, b, ra, rb, wide=1.0):
    """Tapered rod from a to b; wide > 1 stretches it across z."""
    a, b = np.asarray(a, dtype=float), np.asarray(b, dtype=float)
    ab = b - a
    t = np.clip(((P - a) @ ab) / (ab @ ab), 0, 1)
    d = (P - (a + t[..., None] * ab)) * np.array([1, 1, 1 / wide])
    return np.sqrt((d * d).sum(-1)) - (ra + (rb - ra) * t)


def f_chain(P, pts, radii, k=0.12, wide=1.0):
    out = None
    for i in range(len(pts) - 1):
        d = f_bone(P, pts[i], pts[i + 1], radii[i], radii[i + 1], wide)
        out = d if out is None else smin(out, d, k)
    return out


def f_noise(P, scale, seed=0.0):
    """Cheap smooth noise -1..1 (turned sines)."""
    x, y, z = (P[..., i] * scale for i in range(3))
    return (np.sin(x + 1.7 * y + seed) * np.cos(1.3 * z - 0.6 * y + seed * 2.1) + np.sin(2.1 * z + 0.9 * x - seed)
            * np.cos(1.9 * y - 0.7 * x + 1.1 + seed)) * 0.5


def _plain(F):
    """Fills samples that touch only across a diagonal: such a cell would tie two sheets of the surface to one point."""
    for _ in range(40):
        I, add = F < 0, np.zeros(F.shape, dtype=bool)
        for u, v in ((0, 1), (0, 2), (1, 2)):
            for su, sv in ((1, 1), (1, -1)):
                a = np.roll(I, -su, u)                      # neighbours along u, along v and across
                b, c = np.roll(I, -sv, v), np.roll(np.roll(I, -su, u), -sv, v)
                add |= ~I & a & b & ~c
        for su, sv in ((1, 1), (1, -1), (-1, 1), (-1, -1)):     # two solid corners across a cell with nothing between them
            c = np.roll(I, (-su, -sv, -1), (0, 1, 2))
            a, b, d = np.roll(I, -su, 0), np.roll(I, -sv, 1), np.roll(I, -1, 2)
            ab, ad, bd = np.roll(I, (-su, -sv), (0, 1)), np.roll(I, (-su, -1), (0, 2)), np.roll(I, (-sv, -1), (1, 2))
            lone = I & c & ~a & ~b & ~d & ~ab & ~ad & ~bd
            add |= np.roll(lone, su, 0)
            hole = ~I & ~c & a & b & d & ab & ad & bd
            add |= hole
        if not add.any():
            return F
        F = np.where(add, -1e-3, F)
    return F


def _nets(F, lo, h):
    """Surface nets over the samples F (negative inside): (points, quads) of a closed surface."""
    nx, ny, nz = F.shape
    inside = F < 0
    total, count = np.zeros((nx - 1, ny - 1, nz - 1, 3)), np.zeros((nx - 1, ny - 1, nz - 1))

    def cut(A, c):
        return A[c[0]:nx - 1 + c[0], c[1]:ny - 1 + c[1], c[2]:nz - 1 + c[2]]
    for a in [(i, j, k) for i in (0, 1) for j in (0, 1) for k in (0, 1)]:
        for ax in range(3):
            if a[ax]:
                continue
            b = tuple(1 if i == ax else a[i] for i in range(3))
            fa, fb = cut(F, a), cut(F, b)
            on = cut(inside, a) != cut(inside, b)
            t = np.where(on, fa / np.where(on, fa - fb, 1), 0)
            for i in range(3):
                total[..., i] += np.where(on, a[i] + (t if i == ax else 0), 0)
            count += on
    ids = np.full(count.shape, -1, dtype=int)
    live = count > 0
    ids[live] = np.arange(live.sum())
    pts = (np.argwhere(live) + total[live] / count[live][:, None]) * h + np.asarray(lo)
    quads = []
    for ax in range(3):
        u, v = (ax + 1) % 3, (ax + 2) % 3
        near, far = [slice(1, -1)] * 3, [slice(1, -1)] * 3
        near[ax], far[ax] = slice(0, -1), slice(1, None)
        s0, s1 = inside[tuple(near)], inside[tuple(far)]
        for at in np.argwhere(s0 != s1):
            c = [int(x) + 1 for x in at]
            c[ax] -= 1
            ring = []
            for du, dv in ((-1, -1), (0, -1), (0, 0), (-1, 0)):
                e = list(c)
                e[u] += du
                e[v] += dv
                ring.append(int(ids[tuple(e)]))
            quads.append(ring if s0[tuple(at)] else ring[::-1])
    return pts, quads


_MELT = {}


def melt(name, field, lo, hi, h, tris, smooth=2):
    """Mesh of field(P) < 0 inside the box lo..hi, thinned to about `tris` triangles: (verts, faces), kept for the run."""
    key = (name, tris)
    if key in _MELT:
        return _MELT[key]
    if name not in _MELT:
        ax = [np.arange(lo[i], hi[i] + h, h) for i in range(3)]
        F = field(np.stack(np.meshgrid(*ax, indexing="ij"), -1))
        for i in range(3):                              # always closed at the edge of the box
            for e in (0, -1):
                s = [slice(None)] * 3
                s[i] = e
                F[tuple(s)] = np.maximum(F[tuple(s)], 1e-3)
        _MELT[name] = _nets(_plain(F), lo, h)
    pts, quads = _MELT[name]
    me = bpy.data.meshes.new("melt")
    me.from_pydata([tuple(p) for p in pts], [], quads)
    bm = bmesh.new()
    bm.from_mesh(me)
    for _ in range(smooth):
        bmesh.ops.smooth_vert(bm, verts=bm.verts[:], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bad = sum(len(e.link_faces) != 2 for e in bm.edges)
    if bad:
        raise RuntimeError("melt %s: %d edges are not between two faces" % (name, bad))
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    count = len(bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("melt", me)
    bpy.context.scene.collection.objects.link(ob)
    mod = ob.modifiers.new("thin", 'DECIMATE')
    mod.ratio = min(1.0, tris / count)
    bpy.context.view_layer.update()
    done = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
    out = done.to_mesh()
    geo = ([tuple(v.co) for v in out.vertices], [tuple(p.vertices) for p in out.polygons])
    done.to_mesh_clear()
    seen = {}
    for f in geo[1]:
        seen.setdefault(frozenset(f), []).append(f)
    faces = [v[0] for v in seen.values() if len(v) == 1]        # thinned to nothing: two faces back to back
    edges = {}
    for f in faces:
        for a, b in zip(f, f[1:] + f[:1]):
            edges[frozenset((a, b))] = edges.get(frozenset((a, b)), 0) + 1
    used = {i: n for n, i in enumerate(sorted({i for f in faces for i in f}))}
    geo = ([geo[0][i] for i in used], [tuple(used[i] for i in f) for f in faces])
    print("[meeresgrund] melt %s: %d of %d triangles, %d bad edges" % (name, len(faces), count, sum(n != 2 for n in edges.values())))
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(me)
    _MELT[key] = geo
    return geo


class Surface:
    """Ray target for things that grow on a body: always the finest mesh, so every level of detail agrees."""

    def __init__(self, geo, m=None):
        self.v = [(m @ Vector(p)) if m is not None else Vector(p) for p in geo[0]]
        self.tree = K.BVHTree.FromPolygons(self.v, geo[1])

    def hit(self, eye, target):
        """(point, outward normal) where the ray from eye towards target meets the body, or None."""
        d = (Vector(target) - Vector(eye)).normalized()
        p, n, _, _ = self.tree.ray_cast(Vector(eye), d)
        return None if p is None else (p, n if n.dot(d) < 0 else -n)


# ------------------------------------------------------------------ growth on bones and rocks
def barnacle(part, p, n, r, seed=0):
    """Barnacle: ribbed cone with a small mouth, its foot sunk in the body it sits on."""
    if cur_lod():
        return
    ro = rng("barnacle", seed, round(p[0], 2), round(p[2], 2))
    M = K.axis_frame(p, n)
    k, tall, a0, t = 7, ro.uniform(1.0, 1.7), ro.uniform(0, 6.28), ro.uniform(0.9, 1.06)
    rows = []
    for i, (s, y) in enumerate(((1.0, -0.4), (0.80, 0.35 * tall), (0.42, tall), (0.20, 0.72 * tall))):
        f = [r * s * (1 + 0.24 * _n(j * 1.7, seed) * (i < 3)) for j in range(k)]
        rows.append([(f[j] * math.cos(a0 + math.tau * j / k), r * y, f[j] * math.sin(a0 + math.tau * j / k)) for j in range(k)])
    skin(part, rows, lambda i, j, c, nn: (("sa_shell_dark", "sa_shell_light", "sa_shell_dark", "sa_shell_dark")[i], t), keep=False, m=M)


def colony(part, p, n, r, count, seed=0, find=None):
    """Barnacles side by side: a big one and smaller ones round it. find(point) -> (point, normal) puts them back on the surface."""
    ro, n = rng("colony", seed), Vector(n)
    x = n.orthogonal().normalized()
    y = n.cross(x)
    barnacle(part, p, n, r, seed)
    a0 = ro.uniform(0, 6.28)
    for i in range(count - 1):
        a, k = a0 + math.tau * i / max(3, count - 1), r * ro.uniform(0.45, 0.72)
        c = Vector(p) + (x * math.cos(a) + y * math.sin(a)) * (r + k) * 1.12
        at = find(c, n) if find else (c, n)
        if at:
            barnacle(part, at[0], at[1], k, seed * 7 + i)


def weed(part, p, ln, w, seed=0, colour="sa_teal"):
    """Ribbon of sea weed hanging straight down from p (its root lies inside the body it hangs from)."""
    lod = cur_lod()
    if lod == 2:
        return
    ro = rng("weed", seed)
    n, a, twist, rows = (6, 4)[lod], ro.uniform(0, 6.28), ro.uniform(-1.2, 1.2), []
    sway = Vector((math.cos(a * 3), 0, math.sin(a * 3))) * ln * .10
    for i in range(n + 1):
        t = i / n
        c = Vector(p) - Vector((0, ln * t, 0)) + sway * math.sin(t * 4.2) * t
        ww, b = w * (.45 + .9 * math.sin(3.0 * min(1, t * .9 + .12))) * (1 + (.16 if i % 2 else -.10)), a + twist * t
        d, e = Vector((math.cos(b), 0, math.sin(b))) * ww, Vector((-math.sin(b), 0, math.cos(b))) * .022
        rows.append([c + d, c + e, c - d, c - e])
    t0 = ro.uniform(.85, 1.1)
    skin(part, rows, lambda i, k, c, nn: (colour if i < n - 2 else "sa_teal_light", t0 + .03 * i), tip=rows[-1][1] - Vector((0, w, 0)))


def antler(part, pos, h, seed=0, colour="sa_coral", tip="sa_coral_tip", arms=6, up=(0, 1, 0), r=0.085):
    """Branching coral: a stem and arms that leave it steeply, pale tips."""
    if cur_lod() == 2:
        return
    ro = rng("antler", seed, round(pos[0], 2), round(pos[2], 2))
    M = K.axis_frame(pos, up) @ trs((0, 0, 0), (0, ro.uniform(0, 360), 0))
    n = 6 if cur_lod() == 0 else 4

    def branch(a, d, ln, r0, bend):
        d = d.normalized()
        pts = [a, a + d * ln * 0.45, a + d * ln * 0.85 + bend * ln * 0.25]
        pts.append(pts[-1] + (pts[-1] - pts[-2]).normalized() * r0 * 1.1)
        x = d.cross(Vector((0, 1, 0))).normalized()         # an edge, never a face, looks sideways: arm and stem share no plane
        y = d.cross(x)
        rows = [[p + (x * math.cos(math.tau * k / n) + y * math.sin(math.tau * k / n)) * r0 * f for k in range(n)]
                for p, f in zip(pts, (1.0, 0.86, 0.80, 0.42))]
        skin(part, rows, lambda i, j, c, nn: (tip if i > 1 or i == 1 and j < 0 else colour, 0.92 + 0.06 * i), m=M)
        return pts
    r = r * h
    main = branch(Vector((0, -0.12, 0)), Vector((ro.uniform(-.12, .12), 1, ro.uniform(-.12, .12))), h, r,
                  Vector((ro.uniform(-.25, .25), 0, ro.uniform(-.25, .25))))
    arms = arms if cur_lod() == 0 else max(2, arms // 2)
    for i in range(arms):
        a = 2.4 * i + ro.uniform(-.25, .25)
        t = mix(0.25, 0.82, i / max(1, arms - 1))
        p = main[0].lerp(main[1], t / 0.5) if t < 0.5 else main[1].lerp(main[2], (t - 0.5) / 0.5)
        branch(p, Vector((math.cos(a), 0.9, math.sin(a))), h * ro.uniform(0.42, 0.62) * (1.15 - 0.5 * t), r * 0.56, Vector((0, 1, 0)))


def polyps(m, spots, r=0.07, seed=0):
    """Glowing polyps: small beads in the _Lines part, sunk into the surface below."""
    if cur_lod():
        return
    for i, (p, n) in enumerate(spots):
        ro = rng("polyp", seed, i)
        k = r * ro.uniform(0.6, 1.3)
        M = K.axis_frame(p, n) @ trs((0, 0, 0), (0, ro.uniform(0, 90), 0))
        geo = K.geo_lathe([(k * 0.9, -k * 0.4), (k * 0.85, k * 0.5), (0, k * 1.1)], 6)
        m.lines.add(geo, "glow_lines", M, keep=True, line=(i % 3) * 0.5)


def cliff(ang, radius, pos=(0, 0), deep=DEEP, seed=0, rough=.045):
    """Rows of the foot of a rock from `deep` up to just below the ground line: broken strata that step outwards on the way down.
    On sloping ground a side of it shows."""
    lod = cur_lod()
    cuts = ((0, .24, .48, .70, .88), (0, .40, .75), (0,))[lod]
    span, rows = -.16 - deep, []
    for j, t in enumerate(cuts):
        for e, y in ((0, t), (1, (cuts[j + 1] if j + 1 < len(cuts) else 1) - (.02, .05, .05)[lod])):
            k = 1.085 - .055 * t - .018 * e
            rows.append([(pos[0] + math.sin(a) * radius(a) * f, deep + span * y + (.10 * _n(math.sin(a) * 3, math.cos(a) * 3, j + seed) if y else 0),
                          pos[1] + math.cos(a) * radius(a) * f) for a in ang
                         for f in [k + rough * _n(math.sin(a) * 3.2 + j * 2.7, math.cos(a) * 3.2, seed) + rough * .6 * _n(math.sin(a) * 9, math.cos(a) * 9, j * 1.9 + seed) * (lod == 0)]])
    return rows


def mound(part, pos, radius, top, rings, n, colour, seed=0, rim=0.0, deep=DEEP, rough=.045):
    """Hump of the sea floor with a rocky foot down to `deep`. radius(angle) -> metres (angle 0 = +z, 90 degrees = +x),
    top(share, angle) -> height, share 0 = rim, 1 = middle."""
    cx, cz = pos
    low = (0, 0, .07)[cur_lod()]                             # coarse bodies on it sag, so does the hump
    n, rings, rows = q(n, 7), q(rings, 2), []
    ang = [math.tau * i / n for i in range(n)]

    def ring(k, y):
        return [(cx + math.sin(a) * radius(a) * k(a), y(a), cz + math.cos(a) * radius(a) * k(a)) for a in ang]
    rows += cliff(ang, radius, pos, deep, seed, rough)
    rows.append(ring(lambda a: 1.0, lambda a: rim))
    for j in range(1, rings):
        s = j / rings
        rows.append(ring(lambda a: 1 - s, lambda a: top(s, a) - low))
    skin(part, rows, colour, tip=(cx, top(1.0, 0.0) - low, cz))


def col_beam(c, a, b, w, h):
    """Slanted box from a to b in the collision body c."""
    a, b = Vector(a), Vector(b)
    z = (b - a).normalized()
    ref = Vector((1, 0, 0)) if abs(z.x) < .9 else Vector((0, 1, 0))
    x = (ref - z * ref.dot(z)).normalized()
    c.add(K.geo_box(), K.STONE, frame((a + b) / 2, x, z.cross(x), z) @ Matrix.Diagonal((w, h, (b - a).length + .1, 1)))


# ------------------------------------------------------------------ leviathan
def bone_tone(i, k, c, n):
    """Weathered bone: paler where it looks up."""
    return "sa_bone_light" if n.y > 0.45 else "sa_bone", 1.0 + 0.06 * _n(c.x * 0.45 + 9, c.y * 0.45, c.z * 0.45)


# section of a rib, outside = +y, with the groove real ribs carry there
RIB = ((-1, 0), (-.76, .74), (-.38, .98), (-.14, .72), (.14, .72), (.38, .98), (.76, .74), (1, 0), (.86, -.55), (.45, -.92), (-.45, -.92), (-.86, -.55))
RIB_MID = ((-1, 0), (-.55, .9), (.55, .9), (1, 0), (.6, -.9), (-.6, -.9))
RIB_FAR = ((-1, 0), (0, 1), (1, 0), (0, -1))


class Rib:
    def __init__(self, x, y, w, side, seed, size, sway):
        self.seed, self.size, self.side = seed, size, side
        foot = 0.86 * w
        self.path = Path([(x, y + .05, .30), (x - .06, y + .42, 1.5), (x - .22, y * .90, w * .70), (x - .42, y * .60, w * .985),
                          (x - .50, y * .30, w * .96), (x - .50, .75, foot + .06), (x - .50, -.4, foot), (x - .50, DEEPER, foot)])
        self.path.p = [Vector((v.x, v.y, side * v.z + sway * ease(1.0, 5.0, v.y))) for v in self.path.p]
        self.path.measure()
        self.ground = self.path.height(0.0)

    def frame(self, s):
        """Place, x across the blade (along the spine), y outwards, z along the rib."""
        t = self.path.along(s)
        a = (Vector((1, 0, 0)) - t * t.x).normalized()
        return self.path.at(s), a, a.cross(t) * -self.side, t

    def half(self, s):
        """Half width along the spine, half thickness."""
        u = s / self.ground
        w = mix(.30, .50, ease(0, .30, u)) * mix(1, .86, ease(.6, 1, u)) * (1 + .12 * _n(s * .8, self.seed))
        return w * self.size, mix(.30, .26, u) * (1 + .14 * _n(s * .9, self.seed + 5)) * self.size

    def ring(self, s, sec, jag=0.0):
        p, a, b, t = self.frame(s)
        w, d = self.half(s)
        ro = rng("jag", self.seed, round(s, 2))
        return [p + a * (u * w) + b * (v * d) + t * (jag * ro.uniform(-1, 1)) for u, v in sec]

    def draw(self, part, s0, s1, step):
        lod = cur_lod()
        sec = (RIB, RIB_MID, RIB_FAR)[lod]
        total = self.path.length
        end = min(s1, self.ground + .5)
        n = max(3, int(round((end - s0) / (step * (1, 1.6, 3.4)[lod]))))
        rows = [self.ring(mix(s0, end, i / n), sec) for i in range(n + 1)]
        if s1 >= total:                                     # runs on straight to the depth of the footing
            rows.append(self.ring(total, sec))
        first, last = 0, len(rows) - 2
        if s0 > 0.01:                                       # broken end: ragged rim, hollow marrow
            p, _, _, t = self.frame(s0)
            rows[0] = self.ring(s0, sec, .16)
            rows = [[v.lerp(p, .5) + t * .22 for v in rows[0]], [v.lerp(p, .42) for v in rows[0]]] + rows
            first, last = 2, last + 2
        if s1 < total:
            p, _, _, t = self.frame(s1)
            rows[-1] = self.ring(s1, sec, .16)
            rows += [[v.lerp(p, .42) for v in rows[-1]], [v.lerp(p, .5) - t * .22 for v in rows[-1]]]

        def tone(i, k, c, nn):
            if i < first or i > last:
                return ("sa_marrow" if s0 > .01 and i < first or s1 < total else "sa_bone_dark"), 1.0
            key, tn = bone_tone(i, k, c, nn)
            return ("sa_bone_dark", tn + .08) if sec is RIB and k == 3 else (key, tn)
        skin(part, rows, tone)

    def spot(self, s, facet, f=.5):
        """Place and normal in the middle of a long face of the blade: 0 / 6 flank towards tail / head, 1 / 5 outside, 9 inside."""
        p, a, b, t = self.frame(s)
        w, d = self.half(s)
        (u0, v0), (u1, v1) = RIB[facet], RIB[(facet + 1) % len(RIB)]
        n = a * (-(v1 - v0) * d) + b * ((u1 - u0) * w)
        return p + a * (mix(u0, u1, f) * w) + b * (mix(v0, v1, f) * d), n.normalized()


def vertebra(part, F, r, ln, spine, wing, seed=0):
    """Drum with flared rims, a swept blade on top and two wings; F: x across, y up, z along the spine (towards the head)."""
    lod, ro = cur_lod(), rng("vertebra", seed)
    n = (11, 7, 5)[lod]
    prof = (((-.5, .80), (-.46, 1.0), (-.30, .97), (0, .76), (.30, .97), (.46, 1.0), (.5, .80)), ((-.5, 1.0), (0, .78), (.5, 1.0)), ((-.5, .95), (.5, .95)))[lod]
    skin(part, [[(math.sin(math.tau * k / n) * r * f, math.cos(math.tau * k / n) * r * f * (1 + .04 * _n(k * 11 / n, seed)), z * ln) for k in range(n)]
                for z, f in prof], bone_tone, m=F)
    if spine > .12:                             # neural spine: a blade leaning back, thick at the root, knobbly at the crown
        w, t, back, tilt = ln * .36, r * .20, -.42 * spine, ro.uniform(-.05, .05)
        lv = [(.55 * r, 1.25, 1.5, 0), (r + .25 * spine, .86, 1.0, .22), (r + .72 * spine, .80, .72, .70), (r + .93 * spine, 1.0, 1.05, .92), (r + spine, .72, .7, 1.0)]
        lv = lv if lod == 0 else [lv[0], lv[2], lv[4]] if lod == 1 else [lv[0], lv[4]]
        sec = ((0, 1), (1, .5), (1, -.5), (0, -1), (-1, -.5), (-1, .5)) if lod == 0 else ((0, 1), (1, 0), (0, -1), (-1, 0))
        skin(part, [[(sx * t * b + tilt * y, y, sz * w * a + back * k) for sx, sz in sec] for y, a, b, k in lv], bone_tone, m=F)
    if wing > .12 and lod < 2:
        for s in (-1, 1):
            pts = [(s * r * .45, r * .30, 0, 1.0), (s * (r + wing * .35), r * .42, -.05 * ln, .72), (s * (r + wing * .86), r * .42 + wing * .22, -.18 * ln, .70),
                   (s * (r + wing), r * .44 + wing * .28, -.22 * ln, .45)]
            pts = pts if lod == 0 else [pts[0], pts[3]]
            sec = ((1, 0), (.45, 1), (-.45, 1), (-1, 0), (-.45, -1), (.45, -1)) if lod == 0 else ((1, 0), (0, 1), (-1, 0), (0, -1))
            skin(part, [[(x, y + r * .24 * k * v, z + ln * .27 * k * u) for u, v in sec] for x, y, z, k in pts], bone_tone, m=F)


def f_skull(P):
    """Skull and lower jaw, lying along +x (0 = back of the head, 8 = snout)."""
    S = np.stack([P[..., 0], P[..., 1], np.abs(P[..., 2])], -1)         # both sides alike
    d = f_ball(S, (1.55, 1.05, 0), (1.95, 1.12, 1.42))
    d = smin(d, f_chain(S, [(2.0, .95, 0), (4.6, .62, 0), (7.35, .26, 0)], [.96, .68, .46], .3, 1.35), .35)                                 # snout
    d = smin(d, f_chain(S, [(.5, 1.75, .95), (2.0, 1.86, 1.12), (3.35, 1.42, 1.02), (4.6, 1.02, .55)], [.20, .30, .27, .16], .1), .16)     # brow
    d = smin(d, f_chain(S, [(-.35, .55, 1.62), (1.1, .12, 1.88), (2.7, .02, 1.72), (4.3, .18, 1.05)], [.36, .25, .27, .22], .12), .12)     # cheek arch
    d = smin(d, f_chain(S, [(-.75, 1.75, 0), (.6, 2.18, 0), (2.4, 1.98, 0), (4.3, 1.30, 0)], [.16, .20, .16, .12], .1), .22)               # crest
    d = smin(d, f_chain(S, [(-.55, 1.6, .25), (-.35, 1.0, 1.35)], [.22, .30], .1), .16)                                                     # back rim
    d = smin(d, f_chain(S, [(3.6, .05, 1.02), (5.6, -.05, .80), (7.2, -.12, .42), (7.62, -.12, 0)], [.22, .21, .21, .22], .1), .12)         # tooth ridge
    d = smin(d, f_ball(S, (7.3, .40, .22), (.55, .34, .34)), .15)
    d = smax(d, -f_ball(S, (2.95, .92, 1.42), (.74, .58, .80)), .07)                                                                        # eye
    d = smax(d, -f_ball(S, (.95, 1.02, 1.62), (.80, .50, .72)), .08)                                                                        # temple
    d = smax(d, -f_ball(S, (4.55, .55, 1.02), (.62, .24, .36)), .06)
    d = smax(d, -f_ball(S, (6.55, .82, .30), (.46, .34, .17)), .05)                                                                         # nostril
    d = smax(d, -f_ball(S, (4.4, -.52, 0), (2.9, .62, .62)), .12)                                                                           # palate
    d = smax(d, -f_ball(S, (.2, .1, 0), (1.5, .85, .95)), .12)                                                                              # throat
    jaw = f_chain(S, [(.15, -.25, 1.72), (.9, -.95, 1.66), (3.2, -1.42, 1.32), (5.6, -1.62, .78), (7.0, -1.62, .30), (7.3, -1.60, 0)], [.34, .42, .36, .30, .30, .32], .12)
    jaw = smin(jaw, f_chain(S, [(1.0, -.9, 1.60), (1.55, -.30, 1.50)], [.32, .16], .1), .14)
    jaw = smax(jaw, -f_ball(S, (2.4, -1.20, 1.78), (.85, .22, .30)), .08)
    return smin(d, jaw, .06) + .035 * f_noise(P, 1.9, .7) + .018 * f_noise(P, 5.1, 2.0)


SKULL = trs((9.95, 2.30, .15), (0, 4, -3.0))


def skull(m, tris):
    p, lod = m.main, cur_lod()
    box = ((-1.4, -2.4, -2.55), (8.4, 2.8, 2.55), .085)
    geo = melt("skull", f_skull, *box, int(tris * (1, .38, .15)[lod]))

    def tone(c, n, i):
        eye = ((c.x - 2.95) / .80) ** 2 + ((c.y - .92) / .64) ** 2 < 1 or ((c.x - .95) / .86) ** 2 + ((c.y - 1.02) / .56) ** 2 < 1
        nose = ((c.x - 6.55) / .5) ** 2 + ((abs(c.z) - .3) / .22) ** 2 < 1 and .35 < c.y < .70
        return ("sa_marrow", 1.0) if eye and abs(c.z) < 1.30 and c.y < 1.6 or nose else bone_tone(0, 0, SKULL @ c, n)
    cols, tints = paint(*geo, tone)
    p.add(geo, cols, SKULL, tints, None, True)
    if lod < 2:
        ro = rng("teeth")
        upper = Path([(3.7, 0, 1.02), (5.6, -.08, .80), (7.0, -.14, .46), (7.55, -.14, .16)])
        lower = Path([(3.3, -1.30, 1.20), (5.6, -1.50, .66), (6.9, -1.52, .26), (7.2, -1.52, .10)])
        for s in (-1, 1):
            for d, line, count in ((-1, upper, 9), (1, lower, 8)):
                for k in range(count):
                    gone, grow, pale = ro.random() < .12, ro.uniform(.85, 1.1), ro.random() < .7
                    if gone:
                        continue
                    c = line.at(line.length * (k + (.5 if d > 0 else .12)) / count)
                    size = (.62 + .34 * math.sin(3.1 * (k + 1) / count) + (.25 if k == count - 2 else 0)) * grow
                    foot, out = Vector((c.x, c.y, s * c.z)), Vector((.10, 0, s * (.18 if d < 0 else 0)))
                    r, n, rows = .125 * size ** .5, 6 if lod == 0 else 4, []
                    for f, rr in ((0, 1.0), (.35, .92), (.72, .55)) if lod == 0 else ((0, 1.0), (.5, .75)):
                        o = foot + Vector((-.12 * f * f * size, d * size * f, 0)) + out * f
                        rows.append([o + Vector((math.cos(math.tau * j / n), 0, math.sin(math.tau * j / n))) * r * rr for j in range(n)])
                    skin(p, rows, "sa_bone_light" if pale else "sa_bone", tip=foot + Vector((-.16 * size, d * size, 0)) + out, m=SKULL)
    return Surface(melt("skull", f_skull, *box, int(tris)), SKULL)


@model("Sea_LeviathanRibs", size=(36, 14), height=9, bury=3.6, site=False, budget=40000, moss=0.0, sediment=0.8)
def leviathan(m):
    p, lod = m.main, cur_lod()
    back = Path([(-17.2, -.75, .9), (-15.6, .85, 1.0), (-13.2, 2.75, .8), (-10.4, 4.65, .35), (-7.0, 6.30, 0), (-3.4, 7.10, -.15), (.2, 7.22, 0), (3.4, 6.65, .2),
                 (6.4, 5.35, .3), (8.4, 4.05, .25), (10.3, 3.15, .15)])

    def size(s):
        return mix(.20, .66, ease(0, 13.5, s)) * mix(1, .88, ease(24, 31, s))
    n, k = (8, 5, 3)[lod], q(28, 8)                         # the cord carries all vertebrae
    rows = []
    for i in range(k + 1):
        at = back.length * i / k
        rows.append([back.frame(at) @ (Vector((math.sin(math.tau * j / n), math.cos(math.tau * j / n), 0)) * size(at) * .55) for j in range(n)])
    skin(p, rows, "sa_marrow")
    s, k = .9, 0
    while s < back.length - 1.0:
        r = size(s)
        ln, u = 1.08 * r + .22, s / back.length
        crown = (1.6 * ease(.12, .50, u) * mix(1, .45, ease(.72, 1, u)) + .15) * (.55 if k % 7 == 4 else 1)
        free = min(abs(back.at(s).x - (-9.9 + 2.28 * i)) for i in range(8)) > .62      # a rib takes the place of the wing
        vertebra(p, back.frame(s), r, ln, crown, free * .75 * ease(.05, .3, u) * mix(1, .6, ease(.7, 1, u)), k)
        s += ln + .16
        k += 1
    ribs = []                                               # (rib, None or (upper part ends, stump begins) as shares of its height)
    for i, w in enumerate((4.3, 5.4, 6.1, 6.45, 6.45, 6.1, 5.4, 4.3)):
        x = -9.9 + 2.28 * i
        c = min((back.at(back.length * j / 399) for j in range(400)), key=lambda v: abs(v.x - x))
        for side in (-1, 1):
            rib = Rib(x, c.y, w, side, i * 2 + (side > 0), .86 + .2 * math.sin(math.pi * (i + .7) / 8.4), c.z)
            broken = {(1, 1): (.40, .74), (4, -1): (.34, .70), (6, 1): (.52, None)}.get((i, side))
            if broken:
                rib.draw(p, 0, rib.ground * broken[0], .62)
                if broken[1]:
                    rib.draw(p, rib.ground * broken[1], rib.path.length, .62)
            else:
                rib.draw(p, 0, rib.path.length, .62)
            ribs.append((rib, broken))
    fine = skull(m, 5400)

    def sand(i, k, c, nn):
        return "sa_sand" if c.y > -.14 else "sa_rock" if nn.y > .5 or c.y > -1.2 else "sa_rock_dark", .96 + .12 * _n(c.x * .6, c.z * .6)
    # the head lies in a hump of sediment, the tail dives into another one
    mound(p, (13.6, .1), lambda a: 1 / math.hypot(math.sin(a) / 4.25, math.cos(a) / 2.85) * (1 + .07 * _n(math.sin(a) * 1.6, math.cos(a) * 1.6, 3)),
          lambda s, a: .36 * ease(0, .55, s) + .08 * _n(math.sin(a) * 2 * (1 - s), math.cos(a) * 2 * (1 - s), 8) * ease(0, .3, s), 7, 40, sand, 3, deep=DEEPER)
    mound(p, (-15.9, .95), lambda a: 1 / math.hypot(math.sin(a) / 2.0, math.cos(a) / 1.7) * (1 + .12 * _n(math.sin(a) * 1.6, math.cos(a) * 1.6, 5)),
          lambda s, a: .60 * ease(0, .8, s), 4, 24, sand, 5, deep=DEEPER)
    dress_leviathan(m, ribs, fine, sand)
    # colliders: ribs, spine, head, floor
    c = m.col()
    for rib, broken in ribs:
        for a, b in ((0, .2), (.2, .42), (.42, .7), (.7, 1.0)):
            if broken and b > broken[0] + .1 and (broken[1] is None or a < broken[1] - .1):
                continue
            col_beam(c, rib.path.at(rib.ground * a), rib.path.at(rib.ground * b), .84 * rib.size, .5)
        if not (broken and broken[1] is None):
            foot = rib.path.at(rib.ground)
            c.add(K.geo_lathe([(1.0, DEEPER + .1), (.92, -.05), (.45, .32)], 7), K.STONE, Matrix.Translation((foot.x, 0, foot.z)) @ Matrix.Diagonal((rib.size, 1, rib.size, 1)))
    c = m.col()
    for i in range(12):
        r = size(back.length * (i + .5) / 12)
        col_beam(c, back.at(back.length * i / 12), back.at(back.length * (i + 1) / 12), 2 * r, 2 * r)
    c = m.col()
    c.add(K.geo_box(), K.STONE, SKULL @ trs((1.5, 1.05, 0), (0, 0, 0), (3.4, 2.0, 2.6)))
    c.add(K.geo_box(), K.STONE, SKULL @ trs((5.3, .45, 0), (0, 0, -7), (4.6, .95, 1.7)))
    for s in (-1, 1):
        col_beam(c, SKULL @ Vector((.4, -.7, 1.68 * s)), SKULL @ Vector((7.1, -1.6, .25 * s)), .6, .7)
    for x, z, rx, rz, top in ((13.6, .1, 4.3, 2.9, .24), (-15.9, .95, 2.05, 1.75, .30)):
        m.col().add(K.geo_lathe([(1.0, DEEPER + .1), (1.0, -.05), (.72, top)], 12), K.STONE, Matrix.Translation((x, 0, z)) @ Matrix.Diagonal((rx, 1, rz, 1)))


def dress_leviathan(m, ribs, fine, sand):
    p, ro = m.main, rng("dress-leviathan")
    glows = []

    def on_skull(c, n):
        return fine.hit(c + n * .6, c)
    for i, (rib, broken) in enumerate(ribs):
        whole = not (broken and broken[1] is None)
        low = broken[1] if broken else 0.0
        if whole:
            foot = rib.path.at(rib.ground)
            w = .95 * rib.size * (1 + .15 * _n(i * 1.7))
            mound(p, (foot.x, foot.z), lambda a: w * (1 + .16 * math.sin(2 * a + i) + .2 * _n(math.sin(a) * 1.3, math.cos(a) * 1.3, i)),
                  lambda s, a: .40 * ease(0, .8, s), 2, 11, sand, i, deep=DEEPER, rough=.13)
            for k in range(2 if i % 3 else 3):
                c, nn = rib.spot(rib.ground * (max(.73, low + .07) + .085 * k + ro.uniform(0, .03)), (0, 6, 9)[(k + i) % 3], ro.uniform(.4, .6))
                colony(p, c, nn, ro.uniform(.10, .16), ro.choice((2, 3, 3)), i * 10 + k)
        if not broken and i % 3 == 0:
            for k in range(7):
                glows.append(rib.spot(rib.ground * (.45 + .037 * k), 6 if i % 2 else 0, ro.uniform(.35, .65)))
        for k in range(1 + i % 2):                           # weed under the arch
            u = .13 + .13 * k + ro.uniform(0, .05)
            c, _, b, _ = rib.frame(rib.ground * u)
            weed(p, c + Vector((ro.uniform(-.12, .12), -.05, 0)), ro.uniform(.9, 2.4), ro.uniform(.07, .12), i * 5 + k)
    for i, (x, z, r) in enumerate(((11.3, .9, .16), (12.5, -.75, .15), (10.7, -1.0, .16), (14.4, .55, .16), (15.7, -.30, .15), (14.0, -.65, .14))):
        h = fine.hit((x, 6, z), (x, 0, z))
        colony(p, *h, r, 4, 300 + i, on_skull)
    for a in range(9):                                       # ring of light round the eye sockets
        t = math.tau * a / 9
        for s in (-1, 1):
            c = SKULL @ Vector((2.95 + .92 * math.cos(t), .92 + .74 * math.sin(t), 0))
            h = fine.hit((c.x, c.y, 6 * s), (c.x, c.y, 0))
            if h:
                glows.append(h)
    polyps(m, glows, .062, 1)
    for i, (x, z, h) in enumerate(((10.9, 2.35, 1.25), (15.9, -1.75, 1.0), (17.05, 1.0, .75), (-14.6, 1.55, 1.0), (-16.4, .1, .9), (12.2, -2.2, 1.3), (11.5, 2.3, .7))):
        antler(p, (x, .10, z), h, i, *(("sa_coral", "sa_coral_tip") if i % 2 == 0 else ("sa_violet", "sa_violet_tip")))
    for i in (2, 5, 10, 15):
        c, nn = ribs[i][0].spot(ribs[i][0].ground * .93, 5 if i % 2 else 1)
        antler(p, c - nn * .05, .8, 20 + i, *(("sa_violet", "sa_violet_tip") if i % 2 else ("sa_coral", "sa_coral_tip")), arms=5, up=nn + Vector((0, .7, 0)))


# ------------------------------------------------------------------ pearl shell
FOLDS, WIDE = 9, math.radians(84)


class Valve:
    """One half of the shell. up = +1 upper, -1 lower half; M places it (origin = hinge, x along the hinge, y = normal of the
    plane in which both halves meet, z towards the lip). across -1..1, v = 0 beak .. 1 lip."""

    def __init__(self, up, M):
        self.up, self.M = up, M

    def middle(self, u, v, wave=1.0):
        a = u * WIDE
        r = (5.75 - .85 * u * u) * v * (1 + .035 * math.cos(u * math.pi * FOLDS) * v ** 3)
        dome = 1.75 * math.cos(a) ** .7 * math.sin(math.pi * min(1, v) ** .62) ** .9
        fold = wave * .40 * v ** 2.2 * math.cos(u * math.pi * FOLDS) * (1 - .35 * u * u)
        return Vector((math.sin(a) * r, self.up * dome + fold, math.cos(a) * r))

    def normal(self, u, v):
        """Outward normal (away from the other half)."""
        e = .004
        du = self.middle(min(1, u + e), v) - self.middle(max(-1, u - e), v)
        dv = self.middle(u, min(1, v + e)) - self.middle(u, max(.001, v - e))
        n = dv.cross(du).normalized()
        return n if n.y * self.up > 0 else -n

    def point(self, u, v, off):
        return self.M @ (self.middle(u, v) + self.normal(u, v) * off)

    def inside(self, u, v, off=0.0):
        """Place on the mother-of-pearl side and its normal (into the shell)."""
        n = -(self.M.to_3x3() @ self.normal(u, v)).normalized()
        return self.point(u, v, -self.thick(v)) + n * off, n

    @staticmethod
    def thick(v):
        return .04 + .15 * ease(.02, .5, v) - .04 * ease(.9, 1, v)

    def draw(self, part):
        lod = cur_lod()
        per = (8, 6, 4)[lod]
        us = [-1 + 2 * i / (FOLDS * per) for i in range(FOLDS * per + 1)]
        if lod < 2:                                         # growth steps: every layer ends in a small ledge
            vs, cuts = [(.02, 0), (.05, 0), (.10, .02)], 9
            for k in range(cuts):
                a, b = mix(.12, .985, k / cuts), mix(.12, .985, (k + 1) / cuts)
                h = .10 * ease(0, .5, b)
                vs += [(a + .012, .0), (mix(a, b, .55), h * .45), (b, h)] if lod == 0 else [(a + .012, .0), (b, h)]
            vs.append((1.0, .02))
        else:
            vs = [(v, .03) for v in (.02, .14, .38, .70, 1.0)]
        n, k = len(us), len(vs)
        verts = [self.point(u, v, h) for v, h in vs for u in us] + [self.point(u, v, -self.thick(v)) for v, h in vs for u in us]
        faces, where = [], []
        for j in range(k - 1):
            for i in range(n - 1):
                a, b = j * n + i, (j + 1) * n + i
                faces += [(a, a + 1, b + 1, b), (n * k + b, n * k + b + 1, n * k + a + 1, n * k + a)]
                where += [("out", i, j), ("in", i, j)]
        for i in range(n - 1):
            a, b = (k - 1) * n + i, n * k + i
            faces += [(a, a + 1, n * k + a + 1, n * k + a), (n * k + i, n * k + i + 1, i + 1, i)]
            where += [("lip", i, 0), ("beak", i, 0)]
        for j in range(k - 1):
            for i, turn in ((0, 1), (n - 1, 0)):
                a, b = j * n + i, (j + 1) * n + i
                f = (a, b, n * k + b, n * k + a)
                faces.append(f if turn else f[::-1])
                where.append(("side", i, j))

        def tone(c, nn, f):
            what, i, j = where[f]
            if what == "in":
                v = (vs[j][0] + vs[j + 1][0]) / 2
                b = math.sin(v * 11 + 1.2)
                return ("sa_nacre_teal" if b < -.45 else "sa_nacre_rose" if b > .55 else "sa_nacre"), 1.0
            if what != "out":
                return "sa_shell_light", 1.0
            if lod < 2 and vs[j + 1][0] - vs[j][0] < .02:
                return "sa_shell_dark", .95
            crest = math.cos((i + .5) / per * math.tau / 2 * 1.0 - math.pi * FOLDS) * self.up
            return ("sa_shell_light" if crest > .3 else "sa_shell"), 1.0 - .10 * (j % 3 == 1) + .05 * _n(i * .4, j * .7)
        faces = wind(verts, faces)
        cols, tints = paint(verts, faces, tone)
        part.add((verts, faces), cols, None, tints, None, True)


def ball(part, pos, r, colour, level=3, squash=(1, 1, 1), m=None, lump=0.0, seed=0, tint=1.0, keep=True, turn=0.0):
    """Even sphere (icosphere); level 1 = 80, 2 = 320, 3 = 1280 triangles, two levels of detail coarser each time. lump = share of noise (boulders)."""
    level = max(1, level - cur_lod())
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=level + 1 if level > 1 else 2, radius=1.0)
    F = Matrix.Translation(Vector(pos)) @ trs((0, 0, 0), (0, turn, 0))
    F = m @ F if m is not None else F
    v = []
    for x in bm.verts:
        c = x.co * (1 + lump * _n(x.co.x * 1.3 + seed, x.co.y * 1.3, x.co.z * 1.3) + lump * .4 * _n(x.co.x * 3 + seed, x.co.y * 3, x.co.z * 3))
        v.append(F @ Vector((c.x * squash[0] * r, c.y * squash[1] * r, c.z * squash[2] * r)))
    bm.verts.index_update()
    f = [tuple(x.index for x in y.verts) for y in bm.faces]
    bm.free()
    f = wind(v, f)
    cols, tints = (colour, tint) if isinstance(colour, str) else paint(v, f, colour)
    part.add((v, f), cols, None, tints, None, keep)


def tube(part, pts, radii, n, colour, tip=True, squash=1.0, ref=(0, 1, 0)):
    """Soft tube through points with a radius each; squash < 1 flattens it along `ref`."""
    pts, rows = [Vector(p) for p in pts], []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        x = d.cross(Vector(ref)).normalized()
        y = x.cross(d)
        rows.append([p + (x * math.cos(math.tau * (k + .5) / n) + y * math.sin(math.tau * (k + .5) / n) * squash) * radii[i] for k in range(n)])
    skin(part, rows, colour, tip=tip)
    return rows


def anemone(part, pos, r, seed=0, colour="sa_violet", tip="sa_violet_tip"):
    """Sea anemone: a stout foot and a crown of tentacles that lean outwards."""
    if cur_lod() == 2:
        return
    ro, P = rng("anemone", seed), Vector(pos)
    n = 10 if cur_lod() == 0 else 6
    prof = ((1.0, -.25), (.80, .35), (.86, .75), (.50, .95), (.30, .72))
    skin(part, [[P + Vector((math.sin(math.tau * k / n) * r * f, y * r, math.cos(math.tau * k / n) * r * f)) for k in range(n)] for f, y in prof],
         lambda i, k, c, nn: ((colour, colour, tip, "sa_marrow", "sa_marrow")[i], 1.0))
    if cur_lod():
        return
    for k in range(11):
        a = math.tau * (k + ro.uniform(-.15, .15)) / 11
        d = Vector((math.sin(a), 0, math.cos(a)))
        ln = r * ro.uniform(.9, 1.3)
        foot = P + d * r * .66 + Vector((0, r * .72, 0))
        tube(part, [foot, foot + d * ln * .35 + Vector((0, ln * .55, 0)), foot + d * ln * .85 + Vector((0, ln * .80, 0))], (r * .13, r * .11, r * .07), 5,
             lambda i, j, c, nn: (colour if i == 0 else tip, 1.0))


def starfish(part, p, n, r, seed=0, colour="sa_coral"):
    if cur_lod():
        return
    M, a0 = K.axis_frame(p, n), rng("star", seed).uniform(0, 6)
    rows = []
    for f, y in ((1.0, -.06), (1.0, .07), (.55, .20)):
        rows.append([(math.sin(a0 + math.tau * k / 20) * r * f * w, y * r, math.cos(a0 + math.tau * k / 20) * r * f * w)
                     for k in range(20) for w in [(1.0, .62, .36, .62)[k % 4] if f == 1 else (1.0, .66, .52, .66)[k % 4]]])
    skin(part, rows, lambda i, k, c, nn: (colour if i < 2 else "sa_coral_tip", 1.0), tip=(0, .26 * r, 0), m=M)


HINGE = Vector((0, 2.05, -3.35))


@model("Sea_PearlShell", size=(12, 10), height=7, bury=2.8, site=False, budget=40000, moss=0.0, sediment=0.5)
def pearl_shell(m):
    p, lod = m.main, cur_lod()
    lower = Valve(-1, Matrix.Translation(HINGE) @ trs((0, 0, 0), (6, 0, 0)))
    upper = Valve(1, Matrix.Translation(HINGE) @ trs((0, 0, 0), (-53, 0, 0)))
    lower.draw(p)
    upper.draw(p)
    k = q(24, 4)                                            # ligament along the hinge
    tube(p, [HINGE + Vector((mix(-2.9, 2.9, i / k), -.02 + .05 * _n(i * 9 / k, 4), .10 - .10 * math.cos(mix(-1.5, 1.5, i / k)))) for i in range(k + 1)],
         [.03 + .36 * math.cos(mix(-1.5, 1.5, i / k)) ** .6 for i in range(k + 1)], (10, 6, 4)[lod], "sa_shell_dark", tip=False)
    # rock: two ledges, hollow below the shell
    def radius(a):
        return 1 / (abs(math.sin(a) / 5.75) ** 2.4 + abs(math.cos(a) / 4.75) ** 2.4) ** (1 / 2.4) * (1 + .05 * _n(math.sin(a) * 2.2, math.cos(a) * 2.2, 2))
    n = q(90, 16)
    ang = [math.tau * i / n for i in range(n)]
    rough = (.10, .08, .05)[lod]
    if "valve" not in _ONCE:                                # the rock closes round the shell at this height
        us = [-1 + i / 60 for i in range(121)]
        _ONCE["valve"] = Surface(([lower.point(u, v / 24, .03) for v in range(1, 25) for u in us],
                                  [(j * 121 + i, j * 121 + i + 1, j * 121 + i + 122, j * 121 + i + 121) for j in range(23) for i in range(120)]))

    def contact(a):
        return math.hypot(*(_ONCE["valve"].hit((9 * math.sin(a), .93, 9 * math.cos(a)), (0, .93, 0))[0].xz)) / radius(a)
    meet = [contact(a) for a in ang]
    levels = [(1.0, -.02), (.985, .16), (.978, .19), (.970, .36), (.955, .42), (.90, .43), (.875, .45), (.862, .60), (.852, .63), (.842, .80),
              (.82, .87), (.775, .88)]
    levels = [levels[i] for i in (range(12), (0, 3, 4, 6, 9, 10), (0, 4, 6, 10))[lod]]
    rows = cliff(ang, radius, seed=4)
    base = len(rows)
    for f, y in levels:
        row = []
        for a in ang:
            step = 1 + (.045 * _n(math.sin(a) * 5, math.cos(a) * 5, 1 + (y > .44) * 7) + .035 * _n(math.sin(a) * 11, math.cos(a) * 11, y * 4) * (lod == 0)) * (y > -.02)
            h = y + (rough * _n(math.sin(a) * 6 * f, math.cos(a) * 6 * f, 5) if y > .1 else 0)
            row.append((math.sin(a) * radius(a) * f * step, h, math.cos(a) * radius(a) * f * step))
        rows.append(row)
    for t, y in ((.5, .86), (1.0, .93), (1.18, .15), (None, -.75)) if lod < 2 else ((1.0, .93), (1.25, .10), (None, -.75)):
        fs = [.3 if t is None else mix(.80, g, t) if t <= 1 else g * (2 - t) for g in meet]
        rows.append([(math.sin(a) * radius(a) * f, y + (.05 * _n(math.sin(a) * 7 * f, math.cos(a) * 7 * f, 9) if t == .5 else 0), math.cos(a) * radius(a) * f) for a, f in zip(ang, fs)])

    def stone(i, k, c, nn):
        return ("sa_rock_dark" if i < base and nn.y < .5 or 0 <= i - base < len(levels) - 1 and levels[i - base + 1][1] - levels[i - base][1] > 5 * (levels[i - base][0] - levels[i - base + 1][0]) else "sa_rock"), 1.05
    skin(p, rows, stone)
    ground = _once("shell-rock", rows)
    # soft body: mantle along the lip, cushion under the pearl
    def soft(u, v):
        return lower.M @ (lower.middle(u, v, .62) + Vector((0, (.13, .20, .16)[lod] + lower.thick(v), 0)))
    k = FOLDS * (10, 4, 2)[lod]
    us = [mix(-.95, .95, i / k) for i in range(k + 1)]
    pts = [soft(u, .85) for u in us]
    lip = tube(p, pts, [.05 + .24 * math.cos(u * 1.55) ** .35 * (1 + .10 * math.cos(u * math.pi * FOLDS * 4)) for u in us], (12, 6, 4)[lod],
         lambda i, j, c, nn: ("sa_teal_light" if nn.y > .55 else "sa_teal", 1.0 + .06 * (i % 4 < 2)), tip=False, squash=.85)
    lip = _once("mantle", lip)
    bed, _ = lower.inside(0, .50)
    n, folds = q(42, 14), 14
    prof = ((.95, -1.0), (1.0, -.12), (.98, .10), (.84, .26), (.62, .30), (.40, .18)) if lod == 0 else ((.95, -1.0), (1.0, .02), (.80, .25), (.40, .18))
    skin(p, [[bed + Vector((math.sin(a) * 2.35 * f * (1 + .07 * math.cos(folds * a) * f), y + .30 + .05 * math.cos(folds * a) * (f > .5), math.cos(a) * 1.5 * f * (1 + .07 * math.cos(folds * a) * f)))
              for a in [math.tau * i / n for i in range(n)]] for f, y in prof], lambda i, k, c, nn: (("sa_violet", "sa_violet", "sa_violet_tip", "sa_violet_tip", "sa_violet", "sa_violet")[min(i, 5)], 1.0))
    pearl = bed + Vector((0, 1.62, .05))
    n, k = q(36, 10), q(20, 7)
    skin(p, [[pearl + Vector((math.sin(math.tau * i / n) * math.sin(b), -math.cos(b), math.cos(math.tau * i / n) * math.sin(b))) * 1.28 for i in range(n)]
             for b in [math.pi * j / k for j in range(1, k)]], lambda i, j, c, nn: ("glow_pearl" + ("_0", "_1", "_2", "_3", "")[min(4, int((nn.y + 1) * 2.7))], 1.0),
         tip=pearl + Vector((0, 1.28, 0)), tail=pearl - Vector((0, 1.28, 0)))
    # dress
    glows = []
    for i in range(38):
        c = soft(mix(-.86, .86, i / 37), .855 if i % 2 else .845)
        glows.append(lip.hit((c.x, 9, c.z), c))
    polyps(m, [g for g in glows if g], .06, 4)
    for i, (u, v, r) in enumerate(((-.42, .62, .20), (.50, .60, .16), (.38, .68, .11), (-.58, .55, .12))):
        c, nn = lower.inside(u, v)
        ball(p, c + nn * r * .8, r, "glow_pearl", 2, keep=False)
    down = lambda x, z: ground.hit((x, 9, z), (x, 0, z))
    for i, (x, z, h) in enumerate(((-4.9, 1.9, 1.3), (-4.2, 2.8, .9), (4.95, 1.4, 1.1), (2.9, 3.75, .7), (-5.35, -.6, .9), (5.0, -2.2, 1.4), (-3.9, -3.4, 1.2), (1.3, -4.35, 1.0), (-5.0, -2.0, .8), (3.6, -3.6, .8))):
        antler(p, down(x, z)[0], h, 40 + i, *(("sa_coral", "sa_coral_tip") if i % 3 != 1 else ("sa_violet", "sa_violet_tip")), arms=8)
    for i, (x, z, r) in enumerate(((4.3, 2.65, .30), (3.75, 3.05, .20), (-2.45, 3.82, .26), (-5.2, .75, .22), (5.35, -.4, .28))):
        anemone(p, down(x, z)[0], r, i, *(("sa_coral", "sa_coral_tip") if i % 2 else ("sa_violet", "sa_violet_tip")))
    for i, (x, z) in enumerate(((.5, 4.0), (-1.4, 4.15), (1.7, 3.75), (5.2, .5))):
        starfish(p, *down(x, z), (.30, .20, .24, .22)[i], i)
    for i, (u, v, r) in enumerate(((-.30, .52, .17), (.18, .44, .16), (.52, .62, .15), (-.62, .66, .14), (.02, .72, .15), (.35, .82, .13), (-.13, .70, .12))):
        nn = (upper.M.to_3x3() @ upper.normal(u, v)).normalized()
        colony(p, upper.point(u, v, .03), nn, r, 3, 60 + i, lambda c, n_: _onto(upper, c))
    for i, (x, z, w) in enumerate(((-3.3, 3.75, .42), (5.0, 2.4, .46), (-5.45, -1.5, .36), (2.6, -4.25, .50), (-1.75, -4.5, .38))):
        boulder(p, down(x, z)[0] + Vector((0, w * .2, 0)), w, 30 + i, "sa_rock")
    for i, (x, z) in enumerate(((2.35, 3.35), (-.5, 3.3), (-3.6, 2.75), (4.55, -.9), (-4.6, -1.2), (.2, -4.1))):
        c, nn = down(x, z)
        colony(p, c, nn, (.15, .11, .16, .13, .15, .16)[i], 4, 90 + i, lambda c_, n_: ground.hit(c_ + n_, c_))
    # colliders
    c = m.col()
    for v in (lower, upper):
        for i in range(8):
            for a, b in ((.10, .45), (.45, .75), (.75, 1.0)):
                u0, u1 = -1 + i / 4, -1 + (i + 1) / 4
                quad = [v.middle(u, w, 0) for u, w in ((u0, a), (u1, a), (u1, b), (u0, b))]
                nn = (quad[2] - quad[0]).cross(quad[3] - quad[1]).normalized() * .16
                c.add(K.geo_loft([[tuple(x - nn) for x in quad], [tuple(x + nn) for x in quad]]), K.STONE, v.M)
    c = m.col()
    c.add(K.geo_lathe([(1.0, -1.1), (1.0, 1.1)], 8), K.STONE, Matrix.Translation(pearl) @ Matrix.Diagonal((1.2, 1, 1.2, 1)))
    c = m.col()
    ring = [math.tau * i / 16 for i in range(17)]
    for f0, f1, low, y in ((1.02, .70, DEEP + .1, .40), (.85, None, 0, .86)):
        for a, b in zip(ring, ring[1:]):
            f2, f3 = (f1, f1) if f1 else (contact(b) - .01, contact(a) - .01)
            quad = [(math.sin(t) * radius(t) * f, 0, math.cos(t) * radius(t) * f) for t, f in ((a, f0), (b, f0), (b, f2), (a, f3))]
            c.add(K.geo_loft([[(x, low, z) for x, _, z in quad], [(x, y, z) for x, _, z in quad]]), K.STONE)
    m.col_box((0, -1.95, 0), (8.0, 2.6, 6.6))


_ONCE = {}


def _once(name, rows):
    """Ray target of a body made of rows, from its finest level."""
    if name not in _ONCE:
        n = len(rows[0])
        verts = [v for r in rows for v in r] + [sum((Vector(v) for v in rows[-1]), Vector()) / n]
        lid = [(len(verts) - 1 - n + k, len(verts) - 1 - n + (k + 1) % n, len(verts) - 1) for k in range(n)]
        _ONCE[name] = Surface((verts, lid + [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for i in range(len(rows) - 1) for k in range(n)]))
    return _ONCE[name]


def _onto(valve, p):
    """Nearest place on the outer side of a valve."""
    q0 = valve.M.inverted() @ Vector(p)
    a, r = math.atan2(q0.x, q0.z), math.hypot(q0.x, q0.z)
    u = min(1, max(-1, a / WIDE))
    v = min(.97, r / (5.75 - .85 * u * u))
    return valve.point(u, v, .03), (valve.M.to_3x3() @ valve.normal(u, v)).normalized()


# ------------------------------------------------------------------ vent field
STEPS = ((1.0, .10), (.90, .52), (.70, .98), (.50, 1.42), (.33, 1.80))     # terraces: share of the radius, height of the tread


def field_radius(a):
    return 7.55 * (1 + .07 * _n(math.sin(a) * 1.7, math.cos(a) * 1.7, 11))


def terraces(part):
    """Mineral terraces: flat basins with raised, scalloped rims, one body down to the foot."""
    lod = cur_lod()
    n = q(90, 20)
    ang = [math.tau * i / n for i in range(n)]
    rows, kinds = [], []

    def ring(f, y, step, kind, bump=0.0):
        row = []
        for a in ang:
            x, z = math.sin(a), math.cos(a)
            w = 1 + (.10 * _n(x * 2.3, z * 2.3, step * 5.0) + .035 * abs(_n(x * 7, z * 7, step * 3 + .5)) * (lod < 2)) * (step > 0)
            row.append((x * field_radius(a) * f * w, y + bump * _n(x * 5 * f, z * 5 * f, step + 20), z * field_radius(a) * f * w))
        rows.append(row)
        kinds.append(kind)
    rows += cliff(ang, field_radius, seed=7)
    kinds += ["sa_rock_dark", "sa_rock"] * (len(rows) // 2)
    ring(1.0, -.02, 0, "sa_crust")
    for j in range(1, len(STEPS)):
        (f0, y0), (f1, y1) = STEPS[j - 1], STEPS[j]
        if lod == 2:
            ring(f1 + .035, y0 + .04, j, "sa_rust")
            ring(f1, y1, j, "sa_ochre" if j < 4 else "sa_crust")
            continue
        ring(f1 + .040, y0 + .03, j, "sa_rust")             # foot of the riser
        if lod == 0:
            ring(f1 + .024, mix(y0, y1, .42), j, "sa_rust")
            ring(f1 + .022, mix(y0, y1, .60), j, "sa_ochre")
        ring(f1 + .004, y1 + .07, j, "sa_sulphur")          # rim of the basin
        ring(f1 - .012, y1 + .07, j, "sa_chalk")
        ring(f1 - .026, y1 - .03, j, ("sa_ochre", "sa_crust")[j % 2])
        if lod == 0:
            ring(mix(f1, STEPS[j + 1][0] if j < 4 else 0, .5), y1 - .02, 0, ("sa_crust", "sa_ochre")[j % 2], .10)
    skin(part, rows, lambda i, k, c, nn: (kinds[i], 1.0), tip=(0, STEPS[-1][1], 0))
    return _once("terraces", rows)


def chimney(part, pos, h, r, seed=0, m=None, bend=(0, 0), glow=True, layers=1.0, foot=.35):
    """Black smoker: a stack of overhanging crusts, three glowing cracks, an open hot mouth."""
    lod = cur_lod()
    B_ = (m or Matrix.Identity(4)) @ Matrix.Translation(Vector(pos))
    phase = [_n(seed * 1.7 + k, 3) * 5 for k in range(4)]
    between = (3, 1, 0)[lod]                                # columns between two cracks
    count = max(3, int(round(h / (.58 * (r ** .35)) * layers)))
    hot = [rng("crack", seed, k).uniform(.55, 1.0) for k in range(3)]

    def crack(k, t):
        """0..1: how wide crack k is open at share t of the height."""
        return hot[k] * ease(.02, .10, t) * (1 - ease(hot[k] - .12, hot[k], t)) * (.75 + .5 * _n(t * h * .8, k, seed)) if glow else 0.0
    rows, kinds = [], []

    def ring(t, f, kind, dy=0.0, wave=0.0, shelf=None):
        """shelf = (direction, how far): a crust that juts out on one side only."""
        y = t * h + dy
        base = r * (mix(1.0, .46, t ** .85) + (.75, .75, .30)[lod] * math.exp(-max(0, y + foot) / (.38 * r + .15)) * (h > 1.5)) * f
        cx = bend[0] * t * t + .16 * r * _n(y * .5, seed, 1)
        cz = bend[1] * t * t + .16 * r * _n(y * .5, seed, 7)
        row = []

        def at(a, deep=0.0):
            lobe = 1 + .14 * math.sin(3 * a + phase[0] + y * .25) + .30 * _n(math.sin(a) * 1.4, y * .50 / max(r, .5) + seed, math.cos(a) * 1.4)
            if shelf:
                lobe += shelf[1] * max(0.0, math.cos(a - shelf[0])) ** 2
            rad = base * lobe - deep
            up = y + (lod < 2) * wave * _n(math.sin(a) * 1.5 + seed, t * 4, math.cos(a) * 1.5) * 2
            row.append(B_ @ Vector((cx + math.sin(a) * rad, up, cz + math.cos(a) * rad)))
        for k in range(3):
            a0 = math.tau * k / 3 + phase[1] + .30 * _n(y * .55 / max(.5, r), k * 3, seed)
            a1 = math.tau * (k + 1) / 3 + phase[1] + .30 * _n(y * .55 / max(.5, r), ((k + 1) % 3) * 3, seed)
            o = crack(k, t)
            w = (.05 + .11 * o) * (1, .9, .7)[lod]
            if lod == 0:
                at(a0 - w)
                at(a0 - w * .45, .12 * r * o)
                at(a0 + w * .45, .12 * r * o)
                at(a0 + w)
            else:
                at(a0 - w)
                at(a0 + w)
            for i in range(between):
                at(mix(a0 + w, a1 - .10, (i + 1) / (between + 1)))
        rows.append(row)
        kinds.append((kind, t))
    ring(0, 1.0, "sa_rust", -foot)
    cuts = [0.0]
    for i in range(count):
        cuts.append(cuts[-1] + rng("layer", seed, i, "h").uniform(.65, 1.35) * (1.25 - .5 * i / count))
    cuts = [c / cuts[-1] for c in cuts]
    for i, (t0, t1) in enumerate(zip(cuts, cuts[1:])):
        if lod == 2 and i % 2 and i < count - 1:
            continue
        ro = rng("layer", seed, i)
        out, low = ro.uniform(1.02, 1.16), "sa_rust" if t0 < .16 + .08 * _n(i * 1.3, seed) else "sa_crust" if t0 < .55 + .2 * _n(i * 1.7, seed) else "sa_soot"
        rim = "sa_ochre" if t0 < .3 else ro.choice(("sa_ochre", "sa_sulphur", low, "sa_chalk", low, low))
        shelf = (ro.uniform(0, 6.28), ro.uniform(.30, .62)) if ro.random() < .34 and .08 < t0 < .85 else None
        w = .10 * min(1.0, r) * (i > 0)
        if lod == 0:
            ring(mix(t0, t1, .16), .94, low, 0, w)
            ring(mix(t0, t1, .60), out - .05, low, 0, w, shelf and (shelf[0], shelf[1] * .45))
            ring(mix(t0, t1, .80), out, rim, 0, w, shelf)
            ring(mix(t0, t1, .93), out - .12, low, 0, w, shelf and (shelf[0], shelf[1] * .75))
        elif lod == 1:
            ring(mix(t0, t1, .16), .94, low, 0, w)
            ring(mix(t0, t1, .78), out, rim, 0, w, shelf)
            ring(mix(t0, t1, .95), out - .12, low, 0, w, shelf and (shelf[0], shelf[1] * .75))
        else:
            ring(mix(t0, t1, .2), .95, low)
            ring(mix(t0, t1, .9), 1.06, low)
    ring(1.0, .98, "sa_soot", .20 * min(1.0, r), .18 * min(1.0, r))
    if lod < 2:
        ring(1.0, .66, "glow_vent" if glow else "sa_marrow", .20 * min(1.0, r), .18 * min(1.0, r))
        ring(1.0, .50, "glow_vent_hot" if glow else "sa_marrow", -.55 * r)
    size = len(rows[0]) // 3

    def tone(i, k, c, nn):
        kind, t = kinds[i]
        if k < 0:
            return ("glow_vent_hot" if glow and i else "sa_soot"), 1.0
        if i < len(rows) - 3 and (k % size == (1 if lod == 0 else 0)):
            o = crack(k // size, t)
            if o > (.22 if lod == 0 else .30):
                return ("glow_vent_hot" if o > .62 else "glow_vent"), 1.0
        if lod == 0 and k % size in (0, 2) and i < len(rows) - 3 and crack(k // size, t) > .15:
            return "sa_soot", 1.0
        return kind, 1.0
    skin(part, rows, tone)
    return rows


def spout(part, stack, t, a, h, r, seed):
    """Young chimney growing out of the flank of an old one (stack = (pos, h, r, bend))."""
    if cur_lod() == 2 and h < 1.8:
        return
    (x, y, z), H, R, bend = stack
    out = Vector((math.sin(a), 1.25, math.cos(a))).normalized()
    rad = R * mix(1.0, .46, t ** .85)
    c = Vector((x + bend[0] * t * t + math.sin(a) * rad * .55, y + t * H, z + bend[1] * t * t + math.cos(a) * rad * .55))
    chimney(part, (0, 0, 0), h, r, seed, K.axis_frame(c, out), foot=.0, layers=.9)


def worms(part, ground, x, z, spread, n, h, seed=0):
    """Tuft of tube worms: pale tubes leaning outwards, red plumes."""
    lod = cur_lod()
    if lod == 2:
        return
    ro = rng("worms", seed)
    n_ = n if lod == 0 else max(3, n // 3)
    ring = [Vector((math.sin(b), 0, math.cos(b))) * .14 for b in (0, 1.6, 3.1, 4.7)]
    for i in range(n_):
        a, d = i * 2.39996 + ro.uniform(-.2, .2), spread * math.sqrt((i + .4) / n_)
        ln, r = h * ro.uniform(.65, 1.15) * (1.1 - .45 * d / spread), ro.uniform(.050, .072) * (1.5 if lod else 1)
        hit = ground.hit((x + math.sin(a) * d, 9, z + math.cos(a) * d), (x + math.sin(a) * d, 0, z + math.cos(a) * d))
        near = [ground.hit((x + math.sin(a) * d + b.x, 9, z + math.cos(a) * d + b.z), (x + math.sin(a) * d + b.x, 0, z + math.cos(a) * d + b.z)) for b in ring]
        if not hit or not all(near) or max(abs(b[0].y - hit[0].y) for b in near) > .13:      # never on the edge of a terrace
            continue
        o, lean = hit[0], Vector((math.sin(a), 0, math.cos(a))) * (.12 + .42 * d / spread)
        pts = [o - Vector((0, .15, 0)), o + Vector((0, ln * .4, 0)) + lean * ln * .22, o + Vector((0, ln * .75, 0)) + lean * ln * .55, o + Vector((0, ln, 0)) + lean * ln * .85]
        if lod:
            pts = [pts[0], pts[3]]
        k = (5, 4)[lod]
        tube(part, pts, [r * 1.1, r, r * .95, r * 1.12][:len(pts)], k, "sa_worm", tip=False)
        d_ = (pts[-1] - pts[-2]).normalized()
        M = K.axis_frame(pts[-1], d_)
        prof, star = (((.62, -.04), (1.35, .20), (2.0, .46)), (1.0, .55)) if lod == 0 else (((.62, -.04), (1.6, .3)), (1.0, 1.0))
        k, grow = (6, 4)[lod], ro.uniform(.75, 1.2)         # plume: a feathered cup, open to the top
        skin(part, [[(math.sin(math.tau * j / k) * r * f * star[j % 2], y * h * .8 * grow, math.cos(math.tau * j / k) * r * f * star[j % 2]) for j in range(k)] for f, y in prof],
             lambda i, j, c, nn: ("sa_plume", (.80, 1.0, 1.15)[i]), tip=(0, h * (.30 if lod == 0 else .42) * grow, 0), m=M)


def boulder(part, pos, r, seed=0, colour="sa_crust", squash=.75):
    if cur_lod() == 2 and r < .6:
        return
    ball(part, pos, r, lambda c, nn, i: (colour, 1.0), 2, (1, squash, 1.1), lump=.28, seed=seed, turn=seed * 57, keep=False)


@model("Sea_VentField", size=(16, 16), height=12, bury=4.8, site=False, budget=40000, moss=0.0, sediment=0.35)
def vent_field(m):
    p = m.main
    ground = terraces(p)

    def at(x, z):
        h = ground.hit((x, 9, z), (x, 0, z))
        return h[0], h[1]
    stacks = []
    for i, (x, z, h, r, bend) in enumerate(((0, -.7, 9.9, 1.18, (.55, .25)), (-2.66, 1.50, 6.9, .92, (-.7, .3)), (2.75, .85, 5.4, .84, (.6, .35)), (1.35, -3.65, 6.3, .86, (.2, -.6)),
                                            (-3.42, -2.95, 4.2, .72, (-.4, -.3)), (4.75, -2.35, 3.0, .58, (.35, -.1)), (-.35, 4.25, 2.5, .52, (0, .3)), (4.3, 3.6, 1.9, .44, (.15, .2)),
                                            (-5.35, .6, 2.2, .46, (-.2, .1)), (-1.35, -5.3, 1.7, .42, (0, -.2)))):
        g = at(x, z)[0]
        chimney(p, tuple(g), h, r, i + 1, bend=bend)
        stacks.append((tuple(g), h, r, bend))
    for j, (i, t, a, h, r) in enumerate(((0, .37, 1.75, 1.9, .34), (0, .47, 3.3, 1.7, .30), (0, .68, 5.6, 1.2, .24), (1, .42, 4.6, 1.5, .28), (1, .62, 1.0, 1.1, .22), (2, .45, 1.9, 1.3, .26),
                                         (3, .40, 2.6, 1.5, .27), (3, .62, 4.9, 1.0, .21), (4, .45, 4.0, 1.0, .22))):
        spout(p, stacks[i], t, a, h, r, 40 + j)
    tufts = ((1.25, 1.95, .60, 17, 1.05), (-1.2, 2.75, .60, 18, .95), (-4.75, 2.7, .55, 16, .85), (3.15, 2.45, .45, 11, .8), (3.25, -1.0, .45, 12, .95), (-1.9, -3.55, .5, 14, 1.0),
                                         (5.6, 1.1, .5, 12, .75), (-5.2, -1.9, .45, 11, .75), (3.55, -4.5, .45, 11, .8), (1.7, 5.3, .5, 12, .75))
    for i, (x, z, w, n, h) in enumerate(tufts):
        worms(p, ground, x, z, w, n, h, i)
    for i, (x, z, r) in enumerate(((5.9, 3.0, .48), (6.35, -1.2, .62), (-6.3, 2.3, .55), (-4.15, 4.95, .66), (-4.4, -4.9, .60), (.6, 6.3, .50), (2.6, -6.0, .52), (-6.6, -1.1, .42), (-3.3, 5.35, .34), (5.4, -4.1, .40))):
        g = at(x, z)[0]
        boulder(p, g + Vector((0, r * .25, 0)), r, i, "sa_crust" if i % 3 else "sa_soot")
    glows = []
    for i in range(54):                                     # mats of glowing microbes on the rims
        j, a = 1 + i % 3, i * 2.39996
        for f in (STEPS[j][0] - .06,):
            x, z = math.sin(a) * field_radius(a) * f, math.cos(a) * field_radius(a) * f
            glows.append(at(x, z))
    polyps(m, [g for g in glows if g[1].y > .9 and all(math.hypot(g[0].x - t[0], g[0].z - t[1]) > t[2] + .35 for t in tufts)], .075, 6)
    # colliders: terraces as gentle steps, chimneys
    c = m.col()
    ring = [math.tau * i / 16 for i in range(17)]
    for j in range(len(STEPS)):
        f0, f1, y = (1.02, .97, .10) if j == 0 else (STEPS[j][0] + .06, STEPS[j][0] - .01, STEPS[j][1])
        lowest = [(math.sin(a) * field_radius(a) * f0, -.6, math.cos(a) * field_radius(a) * f0) for a in ring[:-1]]
        lowest = [(x, DEEP + .1 if j == 0 else y, z) for x, y, z in lowest]
        upper = [(math.sin(a) * field_radius(a) * f1, y, math.cos(a) * field_radius(a) * f1) for a in ring[:-1]]
        foot = [(x, STEPS[j - 1][1] if j else -.02, z) for x, _, z in lowest]
        c.add(K.geo_loft([lowest, foot, upper]), K.STONE)
    c = m.col()
    for i, (g, h, r, bend) in enumerate(stacks):
        rows = []
        for t in (0, .35, .7, 1.0):
            rad = r * mix(1.05, .46, t ** .85) * 1.05
            rows.append([(g[0] + bend[0] * t * t + math.sin(math.tau * k / 8) * rad, g[1] - .3 * (t == 0) + t * h, g[2] + bend[1] * t * t + math.cos(math.tau * k / 8) * rad) for k in range(8)])
        c.add(K.geo_loft(rows), K.STONE)
    m.col_box((0, -1.85, 0), (10.0, 2.6, 10.0))
