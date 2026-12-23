"""High town (Hochstadt): ten ruins on the hill above the spore lake. Learned and solemn: tile roofs, bronze domes, pale
columns, star signs and instruments. Same civilisation as harbour and locks (stone profile, chamfered gate, water lines).

Every function builds one model in Unity space (metres, y up, front +z, origin on the ground line); see KIT_READY.md.
Collision: walls are single box-shaped bodies (the game derives the masonry of a dig site from bodies that fill their
bounding box), rooms stay open. Moving parts either rise or turn about the vertical axis.
"""
import math

import st_kit as K
from st_kit import (BACK, BRONZE, BRONZE_D, COPPER, FRONT, LEFT, PATINA, RIGHT, STONE, STONE_D, STONE_DEEP, STONE_L, STONE_W, WOOD,
                    WOOD_D, WOOD_P, Matrix, Opening, Vector, cur_lod, edges_of, frame, model, outline_ngon, outline_rect, ruin_top, trs,
                    wall_frame)

TILE, TILE_D, AMBER = "tile_red", "tile_dark", "glow_amber"


# ------------------------------------------------------------------ helpers of this town
def polar(r, a, y=0.0):
    """Point at angle a (degrees, 0 = front, 90 = right)."""
    a = math.radians(a)
    return Vector((r * math.sin(a), y, r * math.cos(a)))


def out_frame(r, a, y=0.0):
    """Wall frame at angle a, looking outwards."""
    return wall_frame(polar(r, a, y), polar(1, a))


def turned(amount, pivot=(0, 0, 0)):
    """Warp that takes a part from its END pose (as modelled) back to the rest pose of a `turn` reveal."""
    c = Vector(pivot)
    rot = Matrix.Rotation(-math.radians(amount), 3, 'Y')
    return lambda p: rot @ (p - c) + c


def rect_at(x0, x1, z0, z1):
    """Footprint outline of a rectangle anywhere (edge order front, right, back, left)."""
    return [(x0, z1), (x1, z1), (x1, z0), (x0, z0)]


def ring(part, r0, r1, y0, y1, color, n=12, keep=True, tint=1.0, r2=None):
    """n-gon ring (inner radii as in outline_ngon), r2 = outer radius at the top."""
    s = 1 / math.cos(math.pi / n)
    prof = [(r0 * s, y0), (r1 * s, y0), ((r2 or r1) * s, y1), (r0 * s, y1)]
    part.add(K.geo_lathe(prof, n, closed=True), color, trs((0, 0, 0), (0, 180 / n, 0)), tint, None, keep)


def bodies(part, first=0):
    """Connected bodies among the faces from index `first` on: lists of face numbers."""
    root = {}

    def find(a):
        while root.setdefault(a, a) != a:
            a = root[a]
        return a
    for f in part.faces[first:]:
        for v in f[1:]:
            root[find(v)] = find(f[0])
    out = {}
    for i in range(first, len(part.faces)):
        out.setdefault(find(part.faces[i][0]), []).append(i)
    return list(out.values())


def close_bands(part, first, where):
    """Gives bodies without a back (bands of the water lines, LOD 2) one, where where(middle) says that it can be seen."""
    for body in bodies(part, first):
        pts = {v for i in body for v in part.faces[i]}
        if not where(sum((part.verts[v] for v in pts), Vector()) / len(pts)):
            continue
        half = {(f[k - 1], f[k]) for f in (part.faces[i] for i in body) for k in range(len(f))}
        rim = {b: a for a, b in half if (b, a) not in half}         # the missing face runs the other way round
        if rim:
            loop = [next(iter(rim))]
            while rim[loop[-1]] != loop[0]:
                loop.append(rim[loop[-1]])
            for name in ("col", "tint", "src", "edge", "lineno"):
                getattr(part, name).append(getattr(part, name)[body[0]])
            part.faces.append(loop)


def pierce(part, first, cx, cz, r, hidden, low, n=8):
    """Cuts an n-sided shaft (inner radius r, upright axis at cx, cz) through all closed convex bodies drawn since face `first`
    that reach above `low`; the cuts are closed. Leftovers within the radius `hidden` (wall of the drum) are dropped."""
    planes = [(Vector((math.sin(a), 0, math.cos(a))), r) for a in (2 * math.pi * k / n for k in range(n))]
    axis = Vector((cx, 0, cz))

    def clip(polys, d, q, side):
        """Part of a convex body with side * (d . p - q) >= 0: [(points, attributes)]."""
        out, rim = [], []
        for pts, att in polys:
            h, new = [side * (d.dot(p - axis) - q) for p in pts], []
            for k, p in enumerate(pts):
                if h[k - 1] * h[k] < 0:
                    c = pts[k - 1].lerp(p, h[k - 1] / (h[k - 1] - h[k]))
                    new.append(c)
                    rim.append(c)
                if h[k] >= 0:
                    new.append(p)
            if len(new) > 2:
                out.append((new, att))
        if rim and out:
            mid, x, y = sum(rim, Vector()) / len(rim), d.cross(Vector((0, 1, 0))), Vector((0, 1, 0))
            cap = []
            for p in sorted(rim, key=lambda p: math.atan2((p - mid).dot(y), (p - mid).dot(x))):
                if not cap or (p - cap[-1]).length > 1e-5 and (p - cap[0]).length > 1e-5:
                    cap.append(p)
            if len(cap) > 2:
                turn = sum(((cap[k - 1] - mid).cross(cap[k] - mid) for k in range(len(cap))), Vector()).dot(d) * side
                out.append((cap[::-1] if turn > 0 else cap, out[0][1]))
        return out

    def volume(polys):
        o = polys[0][0][0]
        return sum((p[0] - o).dot((p[k] - o).cross(p[k + 1] - o)) for p, _ in polys for k in range(1, len(p) - 1)) / 6
    names, dead, fresh = ("col", "tint", "src", "edge", "lineno"), set(), []
    for number, body in enumerate(bodies(part, first)):
        pts = [part.verts[v] for i in body for v in part.faces[i]]
        if max(p.y for p in pts) < low or any(min(d.dot(p - axis) for p in pts) >= q for d, q in planes):
            continue
        rest = [([part.verts[v] for v in part.faces[i]], [getattr(part, name)[i] for name in names]) for i in body]
        dead.update(body)
        mid = sum(pts, Vector()) / len(pts) - axis
        for d, q in sorted(planes, key=lambda e: -e[0].dot(mid)):       # the side it lies on first: one piece where possible
            q += .003 * (number * 5 % 17)                # the cuts of two shapes never in one plane
            piece = clip(rest, d, q, 1)
            if any(e.dot(p - axis) > hidden for p_, _ in piece for p in p_ for e, _ in planes):
                fresh.append(piece)
            rest = clip(rest, d, q - .004, -1)           # two pieces of one shape do not touch
            if not rest:
                break
    for name in ("faces",) + names:
        setattr(part, name, [v for i, v in enumerate(getattr(part, name)) if i not in dead])
    for polys in fresh:
        if len(polys) < 4 or abs(volume(polys)) < 2e-5:
            continue
        index = {}
        for pts, att in polys:
            f = []
            for p in pts:
                k = tuple(round(c, 5) for c in p)
                if k not in index:
                    index[k] = len(part.verts)
                    part.verts.append(p.copy())
                if index[k] not in f:
                    f.append(index[k])
            if len(f) > 2:
                part.faces.append(f)
                for name, a in zip(names, att):
                    getattr(part, name).append(a)
    used = sorted({v for f in part.faces for v in f})
    number = {v: i for i, v in enumerate(used)}
    part.verts, part.faces = [part.verts[v] for v in used], [[number[v] for v in f] for f in part.faces]


def square_ends(part, first, start, end):
    """Far LODs of K.moulding(): the strip drawn since vertex `first` ends square before the corner, not on the mitre.
    start, end = (frame, width) of its first and last edge."""
    q = 6 if cur_lod() == 1 else 4
    for (f, w), side, ring in ((start, -1, range(first, first + q)), (end, 1, range(len(part.verts) - q, len(part.verts)))):
        for i in ring if cur_lod() else ():
            v = f.inverted() @ part.verts[i]
            part.verts[i] = f @ Vector((side * (w / 2 - .03), v.y, v.z))


class Grown(K.Part):
    """View of a part for K.vines(): tendrils turn over the edge in two bends instead of folding back on themselves, the far
    garlands get a real thickness, nothing reaches much further than `front` from the wall."""

    def __init__(self, part, front=9.0):
        self.__dict__ = dict(part.__dict__)
        self.front = front

    def tube(self, points, *a, **kw):
        q, p = points[0], points[1]
        return super().tube([q, Vector((q.x + .3 * (p.x - q.x), p.y - .02, q.z + .3 * (p.z - q.z)))] + points[1:], *a, **kw)

    def add(self, geo, color, m=None, *a, **kw):
        v = [Vector(p) for p in geo[0]]
        if cur_lod() == 1 and len(v) == 4:
            for k in (1, 3):
                v[k].z -= .07
        a0 = self.front - .06                            # the last centimetres are squeezed, leaves keep their fold
        return super().add(([(p.x, p.y, p.z if p.z < a0 else a0 + (p.z - a0) * .5) for p in v], geo[1]), color, m, *a, **kw)


class Socketed(K.Part):
    """View of a part for K.foundation(): the footing has an open shaft (radius, depth) in the middle for a sunk moving part."""

    def __init__(self, part, r, depth):
        self.__dict__ = dict(part.__dict__)
        self.shaft = r, depth

    def plate(self, poly, y0, y1, color, *a, **kw):
        n, (r, depth) = len(poly), self.shaft
        R = max(math.hypot(x, z) for x, z in poly)
        return self.lathe([(0, y0), (R, y0), (R, y1), (r, y1), (r, -depth), (0, -depth)], color, m=trs((0, 0, 0), (0, 180 / n, 0)), n=n, keep=True) \
            if cur_lod() == 0 else super().plate(poly, y0, y1, color, *a, **kw)


def dome_ribs(p, r, y, h, rings, pos=(0, 0), ribs=8, top=.8, g=.03, low=-.06, color=BRONZE_D):
    """Ribs of a K.dome() drawn with ribs=0: they end before they meet at the crown."""
    if cur_lod() == 2:
        return
    rings = rings if cur_lod() == 0 else 3
    for k in range(ribs):
        a = 2 * math.pi * k / ribs
        pts = []
        for v in range(rings + 1):
            w = min(v / rings, top) * math.pi / 2
            q = (r + g) * math.cos(w)
            pts.append((pos[0] + q * math.sin(a), y + (h + g) * math.sin(w), pos[1] + q * math.cos(a)))
            if v / rings >= top:
                break
        p.sweep(pts, [(-.09, low), (.09, low), (.09, .07), (-.09, .07)], color, up=(math.sin(a), .3, math.cos(a)), keep=True)


def star(part, m, r, n=8, t=0.09, color=BRONZE, inner=0.42, keep=False, two=True, tint=1.0, root=None):
    """Faceted star in the xy plane of m, readable from both sides (4n triangles). root: the back is a cone that deep, so that
    the star is held by what is behind it."""
    if cur_lod() == 2 and part.name.endswith("__L2"):
        n = 4
    v = [(0, 0, t), (0, 0, -(root or t) if two else 0)]
    for k in range(2 * n):
        a, q = math.pi * k / n, (r * (1.0 if k % 4 == 0 else 0.78) if n == 8 else r) if k % 2 == 0 else r * inner
        v.append((q * math.sin(a), q * math.cos(a), 0))
    f = []
    for k in range(2 * n):
        a, b = 2 + k, 2 + (k + 1) % (2 * n)
        f += [(0, a, b), (1, b, a)]
    part.add((v, f), color, m, tint, [0.6] * len(f), keep)


SIGNS = {   # constellations of the high town: points (-1..1) and links
    "lyre": ([(-.7, .6), (-.35, -.1), (-.5, -.8), (.3, -.9), (.45, -.15), (.75, .75), (0, .2)], [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5), (1, 6), (6, 4)]),
    "ship": ([(-.95, .1), (-.5, -.55), (.35, -.6), (.95, .05), (0, -.05), (.05, .9), (.55, .25)], [(0, 1), (1, 2), (2, 3), (4, 5), (5, 6), (4, 6), (0, 4)]),
    "fish": ([(-.95, .4), (-.55, 0), (-.95, -.45), (0, .45), (.6, .3), (.95, -.05), (.2, -.4)], [(0, 1), (1, 2), (1, 3), (3, 4), (4, 5), (5, 6), (6, 1)]),
    "crown": ([(-.9, .55), (-.55, -.45), (0, .75), (.55, -.45), (.9, .55), (0, -.6)], [(0, 1), (1, 2), (2, 3), (3, 4), (1, 5), (5, 3)]),
    "wave": ([(-.95, -.2), (-.5, .5), (0, -.1), (.45, -.65), (.95, .15), (.5, .8)], [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5)]),
}


def sign(part, m, name, s, color=BRONZE, z=0.05, big=0.16, glow=None):
    """Star sign on a wall frame: small four-pointed stars joined by thin bronze bars. glow = part for one lit star."""
    if cur_lod():
        return
    pts, links = SIGNS[name]
    for i, (x, y) in enumerate(pts):
        if glow is not None and i == 0:
            star(glow, m @ trs((x * s, y * s, z)), big * 1.25, 4, .05, AMBER, .36, True, root=z + .09)
        else:
            star(part, m @ trs((x * s, y * s, z)), big * (1.2 if i % 3 == 0 else .85), 4, .05, color, .36, True, root=z + .09)
    for k, (a, b) in enumerate(links):                       # the bars end inside the stars, before they meet each other
        h = z - .02 + .005 * (k % 4)
        a, b = Vector((pts[a][0] * s, pts[a][1] * s, h)), Vector((pts[b][0] * s, pts[b][1] * s, h))
        e = (b - a).normalized() * min(.042, .2 * (b - a).length)
        part.beam(a + e, b - e, .035, .035, BRONZE_D, up=(0, 0, 1), m=m, keep=True)


def star_disc(part, m, r, disc=STONE_DEEP, z=0.0, rays=8, studs=12, keep=True):
    """Round star dial on a wall frame: dark disc, bronze rim, hour studs and a large star."""
    part.lathe([(r, 0), (r, .1), (0, .1)], disc, (0, 0, z), 20, m=m, axis=(0, 0, 1), keep=keep)
    part.torus((0, 0, z + .1), (0, 0, 1), r, r * .075, BRONZE, 20, 5, m=m, keep=keep)
    star(part, m @ trs((0, 0, z + .13)), r * .72, rays, r * .13, BRONZE, keep=keep)
    if cur_lod() == 0:
        for k in range(studs):
            a = 2 * math.pi * k / studs
            star(part, m @ trs((math.sin(a) * r * .84, math.cos(a) * r * .84, z + .11)), r * (.1 if k % 3 == 0 else .065), 4, .04, BRONZE_D if k % 3 else PATINA, .4, True, False)


def armillary(part, c, r, color=BRONZE, core=None, thick=0.05, tilt=23, n=18):
    """Armillary sphere: horizon, meridian, tilted ecliptic, axis and a (lit) core."""
    c = Vector(c)
    ax = Vector((math.sin(math.radians(tilt)), math.cos(math.radians(tilt)), 0))
    part.torus(c, (0, 1, 0), r, thick, color, n, 4, keep=True)
    part.torus(c, (0, 0, 1), r * .97, thick, BRONZE_D, n, 4, keep=True)
    part.torus(c, (ax.y, -ax.x, 0), r * .92, thick * .8, PATINA, n, 4, keep=True)
    part.torus(c, ax, r * .82, thick * 1.5, color, n, 4, keep=True)
    part.rod(c - ax * r * 1.12, c + ax * r * 1.12, thick * .6, BRONZE_D, 5, keep=True)
    (core or part).lathe([(0, -r * .3), (r * .21, -r * .21), (r * .3, 0), (r * .21, r * .21), (0, r * .3)], AMBER if core else color, c, 8, keep=True)


def post(p, pos, h, r=0.34, broken=False, base_to=None, seed=0, collar=True, square=True, color=STONE_L):
    """Column of the high town, cheaper than K.column: chamfered foot, two or three drums, bronze collar, capital with
    abacus. broken = snapped shaft."""
    x, y, z = pos
    lod = cur_lod()
    n = (8, 6, 4)[lod]
    ro = K.rng("post", seed, round(x, 2), round(z, 2))
    b = r * 1.45
    M = trs((x, y, z), (0, 180 / n, 0))
    if base_to is not None:
        p.box((x, (y + base_to) / 2, z), (b * 2.2, y - base_to, b * 2.2), STONE_D, keep=True)
    if lod < 2:
        p.add(K.geo_lathe([(b, 0), (b, r * .45), (r * 1.1, r * .9)], n), color, M, .95, None, True)
    top = h - (r * 1.25 if not broken and lod < 2 else 0)
    k = 1 if lod or broken and h < 2.6 else max(2, int(round(h / 2.5)))
    y0 = r * .85 if lod < 2 else 0
    for i in range(k):
        a, c = y0 + (top - y0) * i / k, y0 + (top - y0) * (i + 1) / k
        ra, rc = r * (1.06 - .14 * i / k), r * (1.06 - .14 * (i + 1) / k)
        if lod == 0:
            geo = K.geo_lathe([(ra - .03, a), (ra, a + .035), (rc, c - .035), (rc - .03, c)], n)
            if broken and i == k - 1:
                sl = ro.uniform(.25, .6)
                geo = ([(q[0], q[1] + (q[0] / r * sl + ro.uniform(-.12, .12) if q[1] > c - .06 else 0), q[2]) for q in geo[0]], geo[1])
            j = trs((x + ro.uniform(-.025, .025), y, z + ro.uniform(-.025, .025)), (0, 180 / n + ro.uniform(-5, 5), 0))
        else:
            geo, j = K.geo_lathe([(ra, a), (rc, c)], n), M
        p.add(geo, color, j, ro.uniform(.88, 1.06), None, True)
    if broken:
        return
    if lod < 2:
        p.add(K.geo_lathe([(r * .93, top), (b, top + r * .55)], n), color, M, 1.0, None, True)
        if collar:
            p.add(K.geo_lathe([(r * 1.06 + .02, top - .22), (r * 1.1 + .02, top - .05)], n), BRONZE, M, 1.0, None, lod == 0)
    if square and lod < 2:                    # far away the shaft itself reaches the beam
        p.box((x, y + h - r * .35, z), (b * 2.1, r * .7, b * 2.1), color, keep=True)


def radial_floor(p, r0, r1, y, n, seed=0, color=STONE_L, alt=STONE, skip=None):
    """One ring of wedge slabs around the axis, top at y."""
    ro = K.rng("radial", seed, round(r0, 2))
    if cur_lod():
        return
    for k in range(n):
        a, b = 360 * k / n, 360 * (k + 1) / n
        tn, dy, col = ro.uniform(.88, 1.08), ro.uniform(-.015, .02), alt if ro.random() < .35 else color
        if skip and skip((a + b) / 2):
            continue
        g, c, t = .014, .046, .13                           # flat chamfers cut upright faces at an angle that does not flicker

        def q(r, ang, h, s):
            return tuple(polar(r, ang, h) + polar(1, ang + 90) * s)
        lo = [q(r1 - g, a, y - t, g), q(r1 - g, b, y - t, -g), q(r0 + g, b, y - t, -g), q(r0 + g, a, y - t, g)]
        hi = [q(r1 - g - c, a, y + dy, g + c), q(r1 - g - c, b, y + dy, -g - c), q(r0 + g + c, b, y + dy, -g - c), q(r0 + g + c, a, y + dy, g + c)]
        p.add((lo + hi, [(4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7), (3, 2, 1, 0)]), col, None, tn, [.1, .6, .6, .6, .6, 0], True)


class Round(Opening):
    """Round window for masonry(): the stones end behind ring_frame()."""

    def __init__(self, x, y, r, hide=0.2):
        super().__init__(x, y - r - hide, 2 * (r + hide), 2 * (r + hide), .1)
        self.r, self.mid = r + hide, y

    def half(self, y):
        if y < self.y - 1e-4 or y >= self.y + self.h - 1e-4:
            return 0.0
        d = min(abs(y - self.mid), abs(y + .3 - self.mid)) * .85
        return math.sqrt(max(0.0, self.r ** 2 - d * d))


def ring_frame(p, m, x, y, r, band=0.42, z0=-0.5, z1=0.16, n=14, seed=0, color=STONE_L):
    """Round window surround of single voussoirs."""
    ro = K.rng("ringframe", seed)
    n = (n, 10, 6)[cur_lod()]
    for k in range(n):
        g = .01 if cur_lod() == 0 else 0
        a, b = 2 * math.pi * k / n + g, 2 * math.pi * (k + 1) / n - g
        poly = [(x + q * math.sin(w), y + q * math.cos(w)) for q, w in ((r, a), (r, b), (r + band, b), (r + band, a))]
        p.prism(poly, z0, z1 + ro.uniform(-.03, .03) + (.05 if k % 7 == 0 else 0), color, m, .04, tint=ro.uniform(.9, 1.07), keep=True)


def star_finial(part, pos, s=0.45, yaw=0.0, rod=0.5, foot=0.0):
    """Small bronze star on a rod: the sign on roofs and posts. foot: what it stands on is that much lower in LOD 2."""
    x, y, z = pos
    if cur_lod() == 2:                                   # far away: a three-sided pin that reaches into the star
        part.add(K.geo_lathe([(.06, -foot), (.045, rod - s * .02)], 3), BRONZE_D, trs(pos), 1.0, None, True)
    else:
        part.rod((x, y, z), (x, y + rod, z), .05, BRONZE_D, 5, .035, keep=True)
    part.lathe([(0, 0), (.1, .1), (0, .2)], BRONZE, (x, y + rod * .3, z), 6)
    star(part, trs((x, y + rod + s * .85, z), (0, yaw, 0)), s, 8, s * .16, BRONZE, keep=True)


def roof_skin(p, lo, up, rows, cols, here, high, low, color, seed=0):
    """Closed skin over all slopes between two outlines: neighbouring slopes share their corners instead of cutting each other.
    here(side, u, v) = plate present, cols = plates per slope."""
    n = len(lo)
    nor = [(lo[(i + 1) % n] - lo[i]).cross(up[i] - lo[i]).normalized() for i in range(n)]
    out = [(nor[i - 1] + nor[i]) / (1 + nor[i - 1].dot(nor[i])) for i in range(n)]
    ro = K.rng("skin", seed)

    def point(i, k, top):
        a, u, v = k // cols % n, (k % cols) / cols + (edge.get(k % (n * cols), 0) if high > .05 else 0), i / rows
        if u < 0:
            a, u = (a - 1) % n, 1 + u
        b = (a + 1) % n
        return lo[a].lerp(up[a], v).lerp(lo[b].lerp(up[b], v), u) + out[a].lerp(out[b], u) * (high if top else low)
    cells = [(i, k) for i in range(rows) for k in range(n * cols)]
    on = {(i, k): here(k // cols, (k % cols + .5) / cols, (i + .5) / rows) for i, k in cells}
    for i, k in cells:                                   # plates that touch only at a corner get a neighbour
        q = (k + 1) % (n * cols)
        if i + 1 < rows and on[i, k] == on[i + 1, q] != on[i, q] == on[i + 1, k]:
            on[i, k] = on[i, q] = True
    edge = {}                                            # a skin that ends at a hip stays clear of the corner of the wall behind
    for k in range(n * cols):
        ends = {(on[i, k - 1 if k else n * cols - 1], on[i, k]) for i in range(rows)}
        if ends in ({(False, True)}, {(True, False)}):
            edge[k] = .04 if ends == {(False, True)} else -.04
    cols_, tints = {}, {}
    for c in cells:
        cols_[c], tints[c] = TILE_D if color == TILE and ro.random() < .2 else color, ro.uniform(.86, 1.1) if color == TILE else 1.0
    K.shell_grid(p, rows, n * cols, on, point, lambda i, k: cols_[i, k], WOOD_D, tints, True)


def tile_poly(p, lower, upper, rows, cols, seed=0, skip=None, trim=0.0, color=TILE, **kw):
    """Tiles between two outlines with the same number of corners ([(x, z)], y): hipped roofs, ring roofs. trim: the tiles end
    that far before the hips (steep roofs, there they would cut each other)."""
    (lo, yl), (up, yu) = lower, upper
    n, lod = len(lo), cur_lod()
    lo = [(Vector((x, yl, z))) for x, z in lo]
    up = [(Vector((x, yu, z))) for x, z in up]
    lost = [bool(skip) and any(skip(i, u / 6, v / 6) for u in range(7) for v in range(7)) for i in range(n)]
    if lod:
        wide = 1 if lod == 2 else max(1, int(round(max((lo[(i + 1) % n] - lo[i]).length for i in range(n)) * cols)) // 2)
        return roof_skin(p, lo, up, 2 if lod == 2 and any(lost) else rows, wide, lambda i, u, v: not (skip and skip(i, u, v)), .08, -.05, color, seed)
    roof_skin(p, [u.lerp(q, .03) for u, q in zip(lo, up)], [u.lerp(q, .025) for u, q in zip(up, lo)], 1, 1, lambda i, u, v: not lost[i], .008, -.05, WOOD_D)      # boards in one piece, tiles closed all round
    for i in range(n):
        a, b, c, d = lo[i], lo[(i + 1) % n], up[(i + 1) % n], up[i]
        w = (b - a).length
        e = (b - a) / w * trim
        K.sheet_roof(p, a + e, b - e, c - e, d + e, rows, max(1, int(round(w * cols))), color, alt=TILE_D, alt_share=.2, seed=seed + i,
                     skip=lambda u, v, i=i: lost[i] and skip(i, u, v), t=.08, **kw)


def ridge_beam(p, a, b, w=0.24, h=0.2, color=TILE_D, k=1):
    """Hip and ridge tiles as short bars."""
    a, b = Vector(a), Vector(b)
    k = k if cur_lod() == 0 else 1
    for i in range(k):
        p.beam(a.lerp(b, i / k), a.lerp(b, (i + 1) / k - (.012 if k > 1 else 0)), w, h, color, keep=True)


def scroll_rack(p, m, w, h, d=0.5, cols=4, rows=4, seed=0):
    """Shelf with rolled scripts on a wall frame (stands in front of z = 0)."""
    ro = K.rng("rack", seed)
    p.box((0, h / 2, .04), (w, h, .06), WOOD_D, m=m)
    for i in range(rows + 1):
        p.box((0, .05 + (h - .1) * i / rows, d / 2 - .012), (w - .02, .07, d), WOOD, m=m)
    for i in (0, cols // 2, cols):
        p.box((-w / 2 + w * i / cols, h / 2, d / 2), (.07, h - .008, d - .006), WOOD_D, m=m)
    if cur_lod():
        return
    for i in range(rows):
        y = .09 + (h - .1) * i / rows
        x = -w / 2 + .12
        while x < w / 2 - .16:
            r = ro.uniform(.06, .1)
            if ro.random() < .62:
                e = ro.uniform(-.05, .1)
                p.rod((x + r, y + r, .1), (x + r, y + r, d + (e if abs(e + .008) > .012 else .03)), r, ro.choice(("plaster", "plaster", WOOD_P, "cloth")), 5, m=m, keep=True)
            x += 2 * r + .04


def cornice(p, outline, y, scale=1.0, seed=0, skip=None, **kw):
    """K.moulding() that also respects breaks in the coarse LODs (there the kit decides per whole edge)."""
    if cur_lod() == 0:
        return K.moulding(p, outline, y, scale=scale, seed=seed, skip=skip, **kw)
    for i, (f, w) in enumerate(edges_of(outline, y)):
        n = max(2, int(round(w / .4)))
        keep = [not skip(i, -w / 2 + w * (k + .5) / n) for k in range(n)]
        a = 0
        while a < n:
            b = a
            while b < n and keep[b] == keep[a]:
                b += 1
            if keep[a]:
                xa, xb = -w / 2 + w * a / n - (.2 * scale if a == 0 else 0), -w / 2 + w * b / n + (.2 * scale if b == n else 0)
                p.box(((xa + xb) / 2, .21 * scale - K._step(f), .08 * scale), (xb - xa, .42 * scale, .28 * scale), STONE_L, m=f, keep=True)
            a = b


def blind(p, m, o, z=-0.45, color="dark"):
    """Closed pane in a window without a room behind it, solid from both sides."""
    p.prism(o.outline(.08), z - .03, z, color, m, keep=True)


def slab_walls(m, outline, y0, y1, thick, doors=None, tops=None, join=()):
    """One collision body per wall (box-shaped, so the game can use it as masonry). doors: edge -> Opening."""
    for i, (f, w) in enumerate(edges_of(outline)):
        c = m.col()
        t = (tops or {}).get(i, y1)
        o = (doors or {}).get(i)
        if not o:
            c.add(K.geo_box(), STONE, f @ trs((0, (y0 + t) / 2, -thick / 2), (0, 0, 0), (w, t - y0, thick)))
            continue
        for a, b in ((-w / 2, o.x - o.w / 2), (o.x + o.w / 2, w / 2)):
            c.add(K.geo_box(), STONE, f @ trs(((a + b) / 2, (y0 + t) / 2, -thick / 2), (0, 0, 0), (b - a, t - y0, thick)))
        h = o.y + o.h
        c.add(K.geo_box(), STONE, f @ trs((o.x, (h + t) / 2, -thick / 2), (0, 0, 0), (o.w, t - h, thick)))


# ------------------------------------------------------------------ observatory
def slit_dome(part, r, y, w, n=22, rings=6, skip=None):
    """Bronze dome with a parallel slit |x| < w from the base over the front to the crown."""
    vm = math.acos(w / r)
    ro = K.rng("slitdome")

    def pt(v, t, g=0.0):                       # t = k / n: the ribs lie on the joints of the plates
        a_s = math.asin(min(1.0, w / (r * math.cos(v))))
        a = a_s + (2 * math.pi - 2 * a_s) * t
        q = (r + g) * math.cos(v)
        return (q * math.sin(a), y + (r + g) * math.sin(v), q * math.cos(a))
    here, tints, cols = {}, {}, {}
    for i in range(rings):
        for k in range(n):
            tints[i, k], cols[i, k] = ro.uniform(.88, 1.08), COPPER if ro.random() < .1 else BRONZE
            here[i, k] = not (skip and skip((k + .5) / n, (i + .5) / rings))
            if here[i, k]:
                ro.random()                    # keeps the patina on the plates where it always was
    K.shell_grid(part, rings, n, here, lambda i, k, up: pt(vm * i / rings, k / n, .0175 if up else -.12), lambda i, k: cols[i, k], STONE_DEEP, tints)
    rim = [pt(vm * .992, k / 12, .08) for k in range(13)] + [(0, y + r + .08, 0)]    # crown: half a disc, closed, lies on the plates
    low = [pt(vm * .992, k / 12, -.2) for k in range(13)] + [(0, y + r - .2, 0)]
    fan = [(13, k, k + 1) for k in range(12)]
    part.add((rim + low, fan + [tuple(14 + q for q in f[::-1]) for f in fan] + [(14 + k, 14 + (k + 1) % 14, (k + 1) % 14, k) for k in range(14)]),
             [BRONZE] * 12 + [STONE_DEEP] * 12 + [BRONZE] * 14, None, 1.0, None, True)
    # cheeks of the slit, ribs and running ring
    for t in (0, 1):
        way = [Vector(pt(vm * k / rings, t, .04)) for k in range(rings + 1)]
        way[0] = way[0].lerp(way[1], .05)                # starts inside the running ring
        part.sweep(way, [(-.1, -.12), (.16, -.12), (.16, .13), (-.1, .13)], BRONZE_D, up=(1, 0, 0), keep=True)
    for k in (3, 6, 9, 13, 16, 19):
        a = 2 * math.pi * k / n
        way = [Vector(pt(vm * q / rings, k / n, .04)) for q in range(rings + 1)]
        way[0], way[-1] = way[0].lerp(way[1], .05), way[-2].lerp(way[-1], .85)
        part.sweep(way, [(-.08, -.1), (.08, -.1), (.08, .08), (-.08, .08)], BRONZE_D, up=(math.sin(a), .4, math.cos(a)), keep=True)
    part.lathe([(r - .22, .005), (r + .16, .005), (r + .16, .2), (r - .22, .2)], BRONZE_D, (0, y, 0), 24, closed=True, keep=True)      # clear of the cornice
    return pt


@model("High_Observatory", size=(14, 14), height=14, bury=7.0, reveal=("turn", 140), interior=[(0, 3.6, 0, 6.0, 6.8, 6.0)], budget=16000)
def observatory(m):
    """Round star house: drum behind a ring colonnade, bronze slit dome with the great telescope. The dome turns until slit and
    telescope look over the gate at the tongue of land (+z). The pan in the floor carries the relief of the old coast: the
    game lays its own relief (from the height map, disc r 1.5 m at y = 0.2 -0.11 .. +0.08) over the simple one modelled here."""
    p = m.main
    N, rd, rc, h, yd = 12, 4.9, 6.12, 7.3, 7.5
    drum = outline_ngon(rd, N)
    base = outline_ngon(6.62, N)
    gate = Opening(0, .2, 1.8, 3.5, .62)
    K.foundation(p, base, .05, grow=.2, seed=1)
    ring(p, 1.78, 6.72, .03, .2, STONE_L)
    # walls
    slit = lambda y, w=.6: Opening(0, y, w, 1.5, .2)
    ops = {0: [gate], 2: [slit(2.2)], 4: [slit(2.2)], 8: [slit(2.2)], 10: [slit(2.2)]}
    top5 = lambda x: 6.6 if x > .3 else 5.75
    fr = K.walls(p, drum, .1955, h, ops, {5: top5}, .6, seed=11, course=.72, block=1.5, back_color="plaster")
    K.gate_frame(p, fr[0][0], gate, .38, .2, .85, seed=1, sill=False)
    if cur_lod() < 2:
        for i in (2, 4, 8, 10):
            K.window(p, fr[i][0], slit(2.2), .6, bars=1, frame_band=.2, dark=False, seed=i)
    for y, scale, seed, gap in ((h - .15, 1.0, 2, 5), (.2, .8, 3, 0)):
        first = len(p.verts)
        K.moulding(p, drum, y, scale=scale, seed=seed, piece=3, skip=lambda i, x: i == gap)
        square_ends(p, first, fr[(gap + 1) % N], fr[gap - 1])
    K.water_ring(m, drum, 6.2, waves=(0, 1, 11), skip=lambda i, x: i == 5)
    # colonnade with a tiled ring roof, broken at the back right
    gone = {4, 5}
    for k in range(N):
        a = 15 + 30 * k
        q = polar(rc, a, .2)
        if k in gone:
            post(p, q, (1.5, 2.5)[k - 4], .3, True, seed=k)
        else:
            post(p, q, 4.15, .3, seed=k)
    for k in range(N):
        if k in (4, 5):
            continue
        a, b = (polar(rc, 30 * k + q, 4.6 - .006 * (k % 2)) for q in (-15, 15))
        p.beam(a, b, .62, .5, STONE_L, ch=.05, tint=.95 + .08 * (k % 2), keep=True)
        if cur_lod() == 0 and k % 2 == 0:
            star(p, out_frame(rc * math.cos(math.radians(15)) + .32, 30 * k, 4.6), .19, 4, .06, BRONZE, two=False)
    s = 1 / math.cos(math.pi / N)
    tile_poly(p, (outline_ngon(6.55, N), 4.78), (outline_ngon(rd - .1, N), 5.7), (2, 1, 1)[cur_lod()], 1.0, seed=5,
              skip=lambda i, u, v: i in (4, 5) or (i == 3 and u + v * .4 > .62) or (i == 6 and u < .3 and v < .5))
    if cur_lod() == 0:
        for k in (3, 4, 5, 6):
            for t in (-9, 3) if k != 3 else (-9, -4, 3):
                a = 30 * k + t
                if k == 4 and t < 0:
                    continue
                p.beam(polar(rd - .1, a, 5.56), polar(6.3 if k != 5 else 5.8, a, 4.78 if k != 5 else 5.03), .12, .15, WOOD)
        for k in range(N):
            if k not in (3, 4, 5):
                ridge_beam(p, polar(6.65 * s, 30 * k + 15, 4.835), polar((rd + .02) * s, 30 * k + 15, 5.75), .2, .14)
    # dome and telescope: modelled looking at +z, resting 140 degrees away
    rv = m.reveal((0, yd, 0))
    amount = 140
    with rv.warp(turned(amount)):
        r = 4.92
        pt = slit_dome(rv, r, yd + .08, .95, skip=lambda t, v: (.3 < t < .43 and .15 < v < .55) or (.36 < t < .4 and v < .75) or (.8 < t < .86 and .5 < v < .7))
        el = math.radians(40)
        d = Vector((0, math.sin(el), math.cos(el)))
        c = Vector((0, yd + .55, -1.0))
        F = K.axis_frame(c, d)
        tube = lambda prof, col, n=10: rv.add(K.geo_lathe(prof, n), col, F, 1.0, None, True)
        tube([(.3, -1.5), (.42, -1.4), (.42, 1.2)], BRONZE_D)
        tube([(.5, 1.2), (.5, 5.9)], PATINA)
        tube([(.62, 5.9), (.7, 7.8), (.6, 7.8), (.52, 7.4)], BRONZE)
        for y in (1.2, 3.2, 5.85, 7.75):
            tube([(.5, y - .1), (.6 if y < 6 else .78, y - .08), (.6 if y < 6 else .78, y + .08), (.5, y + .1)], BRONZE)
        tube([(.17, -2.3), (.2, -1.5)], BRONZE, 6)
        rv.lathe([(.5, 0), (0, .06)], AMBER, m=F @ trs((0, 7.42, 0)), n=8, keep=True)
        rv.torus(c, (1, 0, 0), 1.25, .09, BRONZE, 18, 5, keep=True)
        for x in (-.7, .7):
            rv.beam((x, yd + .1, -1.0), (x, yd + .75, -1.0), .2, .5, BRONZE_D, up=(0, 0, 1), keep=True)
            rv.beam((x, yd + .05, -4.74), (x, yd + .05, 4.74), .22, .22, BRONZE_D, keep=True)      # ends in the running ring
        rv.beam((-4.68, yd + .05, -1.0), (4.68, yd + .05, -1.0), .25, .25, BRONZE_D, keep=True)
        for k, (t, v) in enumerate(((.2, .3), (.24, .5), (.31, .62), (.5, .35), (.55, .55), (.47, .66), (.62, .3), (.68, .5), (.75, .38), (.7, .72), (.88, .4), (.12, .55))):
            q = Vector(pt(v * 1.35, t, -.2))
            star(rv, wall_frame(q, Vector((0, yd, 0)) - q), .16 + .06 * (k % 3), 4, .05, AMBER, .36, True)
    star_finial(rv, (0, yd + r + .05, 0), .5, -amount, .55)
    # floor: pan with the simple coast relief, bronze ring, hour marks
    p.torus((0, .2, 0), (0, 1, 0), 1.86, .09, BRONZE, 20, 4, keep=cur_lod() < 2)
    radial_floor(p, 2.02, 3.1, .25, 10, 1)
    radial_floor(p, 3.12, 4.3, .24, 20, 3)
    if cur_lod() == 0:
        p.lathe([(1.8, 0), (1.8, .055), (0, .056)], PATINA, n=20, keep=True)
        spit = [((-1.35, -1.1), .62), ((-.75, -1.25), .55), ((0, -.7), .5), ((.05, -.1), .3), ((0, .45), .2), ((-.06, .95), .13), ((-.12, 1.25), .05)]
        for g, hh, col in ((1.0, .060, "sediment"), (.78, .0735, STONE_L), (.45, .087, STONE)):      # old coast with the tongue of land
            way = [(Vector((x, z)), w * g) for (x, z), w in spit[2:]]
            sides = ([], [])                                 # the tongue of land: one closed strip
            for k, (c, w) in enumerate(way):
                e = (way[min(k + 1, len(way) - 1)][0] - way[max(k - 1, 0)][0]).normalized()
                if k in (0, len(way) - 1):
                    c = c + e * (.05 - .04 * g) * (1 if k else -1)      # ends of the three layers not in one plane
                for side, q in zip(sides, (w, -w)):
                    side.append((c.x + e.y * q, c.y - e.x * q))
            p.loft([[(x, y, z) for x, z in sides[0] + sides[1][::-1]] for y in (hh - .03, hh)], col, keep=True)
            p.lathe([(.95 * g, hh - .06), (.95 * g, hh + .0070), (0, hh + .0080)], col, (-.22, 0, -.8), 9, keep=True)
        for k in range(12):
            star(p, frame(polar(2.55, 30 * k + 15, .275), polar(1, 30 * k + 105), polar(1, 30 * k + 15), (0, 1, 0)), .2 if k % 3 else .3, 4, .03, BRONZE, .3, True, root=.07)
        p.prism([(-.14, 0), (.14, 0), (0, .5)], 0, .03, BRONZE, frame((0, .26, 2.05), (1, 0, 0), (0, 0, 1), (0, 1, 0)), keep=True)
    if cur_lod() < 2:                                   # benches, chart table, globe
        for k in (2, 3, 4, 8, 9, 10):
            f = fr[k][0]
            p.box((0, .5 - .006 * (k % 2), -.6 - .28), (2.1, .14, .55), STONE_L, m=f)
            p.box((0, .33, -.6 - .24), (1.86, .3, .35), STONE_D, m=f)
        for k, nm in ((3, "lyre"), (9, "ship"), (6, "crown")):
            sign(p, fr[k][0] @ trs((0, 3.9, -.62), (0, 180, 0)), nm, .95)
        p.box((-2.6, .95, -2.2), (1.7, .1, .95), WOOD, (0, 38, 0))
        for s_ in (-.6, .6):
            p.box((-2.6 + s_ * .78, .57, -2.2 - s_ * .61), (.12, .7, .7), WOOD_D, (0, 38, 0))
        p.rod((-2.9, 1.0, -2.0), (-2.3, 1.02, -2.45), .06, "plaster", 5)
        p.lathe([(.28, .2), (.1, .3), (.08, .9)], BRONZE_D, (2.7, 0, -2.3), 7)
        armillary(p, (2.7, 1.4, -2.3), .5, thick=.035, n=12) if cur_lod() == 0 else None
    # decay
    K.rubble(p, (4.6, .2, -3.6), (1.28, 1.1), 10, .62, seed=4)
    K.rubble(p, (3.0, .2, -5.3), (.9, .8), 6, .5, seed=5, sediment=False)
    K.sand_drift(p, (-1.5, .15, -3.2), (3.0, .35, 1.8), 3)
    up_ = .13 if cur_lod() else 0                       # the far garlands start lower: into the ring beam
    K.vines(Grown(p), out_frame(6.4, 270), -1.4, 1.4, 4.85 + up_, 2.6, 1.0, .05, 8, leaf=.34)
    K.vines(Grown(p), out_frame(6.4, 60), -1.2, .6, 4.85 + up_, 1.9, .9, .05, 9, leaf=.32)
    K.roots(p, fr[5][0], .2, 5.8, 5.4, .17, 4, 9, spread=1.0, z=.05 if cur_lod() == 0 else .08)
    for x, w in ((-.7, .8), (.35, 1.0)):       # on the cornice, clear of the turning dome
        K.moss_pad(p, (x, 7.46, .33), (w, .15, .18), 3, m=fr[7][0])
    K.broad_plant(p, (-5.2, .2, 3.3), .8, seed=2)
    # collision
    m.col().add(K.geo_prism(outline_ngon(6.8, N), -3, .2), STONE, frame((0, 0, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0)))
    diag = None
    for i, (f, w) in enumerate(edges_of(drum)):
        if i % 3 == 0:
            c = m.col()
            if i == 0:
                for s_ in (-1, 1):
                    c.add(K.geo_box(), STONE, f @ trs((s_ * 1.13, 3.75, -.3), (0, 0, 0), (.46, 7.5, .6)))
                c.add(K.geo_box(), STONE, f @ trs((0, 5.6, -.3), (0, 0, 0), (1.8, 3.8, .6)))
            else:
                c.add(K.geo_box(), STONE, f @ trs((0, 3.75, -.3), (0, 0, 0), (w, 7.5, .6)))
        else:
            diag = diag or m.col()
            diag.add(K.geo_box(), STONE, f @ trs((0, 3.75 if i != 5 else 3.0, -.3), (0, 0, 0), (w, 7.5 if i != 5 else 6.0, .6)))
    for k in range(N):
        t = (1.5, 2.5)[k - 4] if k in gone else 4.4
        diag.add(K.geo_box(), STONE, trs(polar(rc, 15 + 30 * k, .2 + t / 2), (0, 15 + 30 * k, 0), (.6, t, .6)))
    m.col().add(K.geo_lathe([(5.15, 7.3), (5.15, 7.9), (4.4, 9.9), (2.7, 11.8), (.9, 12.55)], 12), STONE)
    m.col().add(K.geo_lathe([(6.7, 4.45), (6.7, 4.8), (5.0, 5.85), (5.0, 5.3)], 12, closed=True), STONE, trs((0, 0, 0), (0, 15, 0)))


# ------------------------------------------------------------------ temple
@model("High_Temple", size=(16, 12), height=12, bury=5.5, reveal=("rise", 1.7), interior=[(0, 2.8, -1.5, 9.6, 5.2, 5.6)], budget=16000)
def temple(m):
    """Temple of the eternal light: portico with a star pediment, tiled roof torn open at the back right, and a lantern on the
    ridge. Its bronze cupola rests on the drum and lifts off the light when the temple wakes."""
    p = m.main
    ex, z0, z1 = 7.1, -5.25, 5.25                       # entablature outline
    base = outline_rect(7.6, 5.75)
    ent = outline_rect(ex, z1)
    cella = rect_at(-5.45, 5.45, -4.9, 2.0)
    door = Opening(0, .2, 2.2, 3.9, .75)
    hole = Opening(0, .2, 2.64, 4.12, .85)
    ye, yr = 5.0, 6.35                                  # underside of the entablature, eaves
    ridge = 2.75
    K.foundation(p, base, .2, grow=.12, seed=1)
    top_b = lambda x: 9 if x > -1.6 else 4.6 + (x + 5.4) * .35
    top_r = lambda x: 9 if x < .6 else 5.0 - (x - .6) * .75
    fr = K.walls(p, cella, .1955, 6.2, {FRONT: [hole]}, {BACK: top_b, RIGHT: top_r}, .6, seed=21, course=.75, block=1.6, back_color="plaster")
    K.gate_frame(p, fr[0][0], door, .5, .24, .7, rings=2, seed=2, sill=False)
    K.moulding(p, cella, .2, scale=.9, seed=3, skip=lambda i, x: i == 0 and abs(x) < 1.8)
    # columns: six in front, three more on each side
    cols = [(x, 4.75, 0) for x in (-6.55, -4.1, -1.75, 1.75, 4.1, 6.55)] + [(s * 6.55, z, 0) for s in (-1, 1) for z in (2.0, -1.0, -4.6)]
    snapped = {(6.55, -1.0): 2.3, (6.55, -4.6): 1.1}
    for x, z, _ in cols:
        b = snapped.get((x, z))
        post(p, (x, .2, z), b or ye - .2, .4, bool(b), seed=5)
    # entablature: beams on the columns, with the water lines all round
    parts = [((-ex, 4.75), (ex, 4.75)), ((-6.55, z1 - 1), (-6.55, z0)), ((6.55, z1 - 1), (6.55, 1.3))]
    for (xa, za), (xb, zb) in parts:
        n = max(1, int(round(math.dist((xa, za), (xb, zb)) / 2.4))) if cur_lod() == 0 else 1
        for k in range(n):
            a, b = Vector((xa, 0, za)).lerp(Vector((xb, 0, zb)), k / n), Vector((xa, 0, za)).lerp(Vector((xb, 0, zb)), (k + 1) / n)
            p.beam(a + Vector((0, ye + .62, 0)), b + Vector((0, ye + .62, 0)), .96, 1.22, STONE, keep=True, tint=.95 + .1 * (k % 2))
    lost = lambda i, x: (i == RIGHT and x > -3.4) or i == BACK and x < 0
    K.water_ring(m, ent, ye + .28, waves=(FRONT,), skip=lambda i, x: lost(i, x) or i == BACK)
    first = len(p.faces)
    K.water_lines(m, fr[BACK][0], -1.3, 5.43, ye + .28)
    if cur_lod() == 2:                                   # the wall behind it is broken
        close_bands(p, first, lambda q: True)
    K.moulding(p, ent, yr - .2, scale=1.0, seed=4, piece=2.6, skip=lambda i, x: lost(i, x) or i == BACK)
    cornice(p, rect_at(-ex, ex, -5.05, z1), yr - .208, 1.0, 5, lambda i, x: i != BACK or x < -.8, piece=2.6)
    # pediment
    F = wall_frame((0, 0, z1 - .25), (0, 0, 1))
    w = 2 * ex
    p.prism([(-ex - .1, yr + .2), (ex + .1, yr + .2), (0, yr + .15 + ridge)], -.55, -.02, STONE, F, keep=True)
    if cur_lod() == 0:
        sl = ridge / (ex + .1)
        for s_ in (-1, 1):                               # facing slabs of the tympanum
            for k in range(4):
                a, b = 1.35 + k * 1.4, 1.35 + (k + 1) * 1.4
                top = lambda x: yr + .02 + ridge - x * sl
                p.prism([(s_ * (a + .02), yr + .24), (s_ * (b - .02), yr + .24), (s_ * (b - .02), max(yr + .3, top(b))), (s_ * (a + .02), top(a))], -.05, .05,
                        STONE_L if k % 2 else STONE, F, tint=.94 + .04 * k, keep=True)
    for s_ in (-1, 1):
        p.beam(F @ Vector((s_ * (ex + .35), yr + .16, .06)), F @ Vector((0, yr + .3 + ridge, .06)), .5, .32, STONE_L, keep=True)
    star_disc(p, F @ trs((0, yr + 1.35, 0)), .95, z=-.02, keep=True)
    sign(p, F @ trs((-3.15, yr + .92, .05)), "ship", .72)
    sign(p, F @ trs((3.15, yr + .92, .05)), "fish", .72)
    for s_ in (-1, 1):                                   # corner acroteria
        if s_ < 0:
            star_finial(p, (s_ * (ex + .05), yr + .3, z1 - .3), .42, 0, .4, .13)
    star_finial(p, (0, yr + ridge + .35, z1 - .3), .55, 0, .35, .1)
    # roof
    skr = lambda u, v: (u - .84) ** 2 / .1 + (v - .15) ** 2 / .5 < 1 or (abs(u - .45) < .05 and .5 < v < .7)
    skl = lambda u, v: (abs(u - .3) < .07 and .28 < v < .5) or (u < .1 and v < .2)
    first = len(p.faces)
    K.gable_roof(p, ex, z1 - .35, yr + .25, ridge, .3, "z", rows=6, cols=8, color=TILE, alt=TILE_D, alt_share=.2, skip_front=skr, skip_back=skl, seed=6,
                 ridge_cap=TILE_D, rafters=False)
    if cur_lod() < 2:
        for z in (-.6, -1.8, -3.0, -4.2, -5.0):
            p.beam((ex if z > -1 else ex - 1.4 + z * .25, yr + .1 + (0 if z > -1 else (1.4 - z * .25) * ridge / ex), z), (0, yr + .05 + ridge, z), .16, .22, WOOD, keep=True)
        for z in (1.6, -1.6, -4.4):
            p.beam((-5.2, 6.15, z), (5.2, 6.15, z), .3, .36, WOOD_D, keep=True)
    # lantern drum on the ridge and cupola
    zc, yl = -.7, yr + ridge
    if cur_lod() == 0:                                   # open shaft in the roof: the light rests in it and lifts out
        pierce(p, first, 0, zc, 1.25, 1.38, yl - 1.4)
    oct_ = trs((0, 0, zc), (0, 22.5, 0))
    p.add(K.geo_lathe([(1.5, yl - .9), (1.5, yl + .35), (1.72, yl + .5), (1.72, yl + .72), (1.25, yl + .72), (1.25, yl - .9)], 8, closed=True), STONE_L, oct_, 1, None, True)
    if cur_lod() == 0:
        for k in range(8):
            star(p, trs((0, 0, zc)) @ out_frame(1.5 * math.cos(math.pi / 8) + .02, 45 * k, yl + .02), .24, 8, .06, two=False)
    rv = m.reveal((0, yl + .72, zc))
    C = (0, zc)
    yb = yl + .72
    rv.add(K.geo_lathe([(1.2, yb + .004), (1.8, yb + .02), (1.8, yb + .2), (1.55, yb + .28)], 16), BRONZE_D, trs((0, 0, zc)), 1, None, True)
    K.dome(rv, 1.55, yb + .25, 1.5, 16, 4, BRONZE, 8, pos=C, thick=.08)
    star_finial(rv, (0, yb + 1.72, zc), .4, 0, .3)
    rv.lathe([(0, -2.15), (.5, -2.0), (.8, -1.55), (.85, -1.1), (.7, -.6), (.35, -.3), (.12, -.04)], AMBER, (0, yb + .12, zc), 12, keep=True)
    for k in range(4):
        q = polar(1.0, 45 + 90 * k)
        rv.beam((q.x, yb - 2.05, zc + q.z), (q.x, yb + .1, zc + q.z), .16, .16, BRONZE_D, up=(q.x, 0, q.z), keep=True)
    rv.torus((0, yb - 1.95, zc), (0, 1, 0), .99, .1, BRONZE, 16, 5, keep=True)
    rv.torus((0, yb - 1.0, zc), (0, 1, 0), .98, .05, BRONZE, 16, 4, keep=True)
    # inside: floor, altar with star bowl, light shaft mark
    if cur_lod() < 2:
        K.floor_slabs(p, -7.4, 7.4, 2.4, 5.6, .22, 1.7, seed=5)
        K.floor_slabs(p, -4.85, 4.85, -4.3, 1.9, .22, 1.6, seed=6)
        A = trs((0, 0, 0), (0, 22.5, 0))
        for rr, a, b in ((1.7, .2, .4), (1.35, .4, .6)):
            p.add(K.geo_lathe([(rr, a), (rr, b)], 8), STONE_L, trs((0, 0, -2.4)) @ A, 1, None, True)
        p.add(K.geo_lathe([(.7, .6), (.5, .8), (.42, 1.3), (.75, 1.55), (.75, 1.7)], 8), STONE, trs((0, 0, -2.4)) @ A, 1, None, True)
        p.lathe([(.3, 1.7), (.75, 1.95), (.82, 2.05), (.7, 2.02), (0, 1.85)], BRONZE, (0, 0, -2.4), 12, keep=True)
        star_disc(p, fr[BACK][0] @ trs((0, 3.6, -.6), (0, 180, 0)), 1.1, z=0, keep=True)
        for x in (-3.4, 3.4):
            p.box((x, .55, -2.2), (.6, .7, 2.6), STONE_L, ch=.05)
    if cur_lod() == 0:
        sign(p, fr[LEFT][0] @ trs((0, 3.2, -.6), (0, 180, 0)), "crown", 1.2)
    # decay
    K.rubble(p, (5.9, .2, -2.9), (1.3, 1.9), 14, .75, seed=7)
    K.rubble(p, (3.6, .2, -3.4), (1.2, .9), 7, .6, seed=8, sediment=False)
    if cur_lod() == 0:                                   # fallen drums
        for q, yaw in (((6.7, .55, .3), 20), ((5.1, .5, -5.49), 90)):
            p.add(K.geo_lathe([(.38, -.6), (.41, -.56), (.38, .56), (.35, .6)], 8), STONE_L, trs(q, (90, yaw, 0)), 1, None, True)
    L = wall_frame((-ex - .1, 0, 0), (-1, 0, 0))
    K.vines(Grown(p), L, -3.6, .8, 6.4, 2.6, 1.0, .2, 3, leaf=.36)
    K.vines(Grown(p), wall_frame((0, 0, z1 + .1), (0, 0, 1)), 4.2, 6.9, 6.4, 2.6, 1.0, .2, 4, leaf=.36)
    K.roots(p, fr[BACK][0], -1.8, 4.9, 4.4, .18, 4, 5, spread=1.12, z=.05 if cur_lod() == 0 else .08)
    K.moss_edge(p, L, -4.5, 4.5, yr + .2, .1, .5, seed=2)
    K.broad_plant(p, (-6.7, .2, .5), .8, seed=3)
    # collision: floor, four cella walls, entablature with columns, roof, lantern
    m.col_box((0, -1.42, 0), (15.3, 3.24, 11.6))
    slab_walls(m, cella, .2, 6.2, .6, {FRONT: door}, {BACK: 5.6, RIGHT: 5.2})
    c = m.col()
    m.col_box((0, 5.6, 4.75), (14.2, 1.25, .96), into=c)
    m.col_box((-6.55, 5.6, -.5), (.96, 1.25, 9.6), into=c)
    for x, z, _ in cols:
        t = snapped.get((x, z), 4.8)
        m.col_box((x, .2 + t / 2, z), (.85, t, .85), into=c)
    c = m.col()
    for s_, a, b in ((-1, -5.2, 5.2), (1, -.9, 5.2)):
        c.add(K.geo_prism([(0, 0), (7.5, -2.9), (7.5, -3.2), (0, -.35)], a, b), STONE,
              frame((0, yr + .3 + ridge, 0), (s_, 0, 0), (0, 1, 0), (0, 0, 1)))
    c.add(K.geo_lathe([(1.7, yl - .8), (1.7, yl + 1.6), (.8, yl + 2.6)], 8), STONE, oct_)


# ------------------------------------------------------------------ star tower
@model("High_Tower", size=(7, 7), height=20, bury=9.5, reveal=("rise", 2.3), interior=[(0, 2.7, 0, 4.2, 5.0, 4.2)], budget=13000)
def tower(m):
    """Signal tower of the star readers: battered square foot, octagonal shaft with the remains of an outer stair, open belfry
    and a tiled spire whose armillary sphere rises out of the collar."""
    p = m.main
    hb, r1, yb, yt = 2.95, 2.25, 5.9, 13.2
    ol = outline_rect(hb, hb)
    lean = K.taper(.02)
    door = Opening(0, .2, 1.7, 2.9, .6)
    K.foundation(p, ol, .2, grow=.3, seed=1)
    with p.warp(lean):
        win = Opening(0, 2.3, .8, 1.5, .26)
        fr = K.walls(p, ol, 0, yb, {FRONT: [door], LEFT: [win]}, None, .75, seed=31, course=.85, block=1.75, back_color="plaster")
        K.quoins(p, ol, 0, yb, (1.0, .6), .75, seed=2)
        K.gate_frame(p, fr[0][0], door, .45, .2, .95, seed=1, sill=False)
        K.window(p, fr[LEFT][0], win, .7, dark=False, seed=3)
        K.moulding(p, ol, .2, scale=1.1, seed=1, skip=lambda i, x: i == 0 and abs(x) < 1.4)
        K.moulding(p, ol, yb - .3, scale=1.15, seed=2)
    K.water_ring(m, ol, 4.3, warp=lean, waves=(FRONT, LEFT))
    # corner spurs from square to octagon
    s = 1 - .02 * yb
    p.plate(outline_rect(hb * s - .1, hb * s - .1), yb - .1, yb + .1, STONE_L, keep=True)
    p.loft([[(x, yb + .1, z) for x, z in outline_rect(hb * s, hb * s, .75)][::-1], [(x, yb + 1.1, z) for x, z in outline_rect(r1 + .02, r1 + .02, r1 * .586)][::-1]],
           STONE_L, keep=True)
    # shaft
    oc = outline_rect(r1, r1, r1 * .586)
    lean2 = K.taper(.014, yb)
    slit = lambda y: Opening(0, y, .5, 1.3, .16)
    breach = lambda x, y: (x / .95) ** 2 + ((y - 10.6) / 1.3) ** 2 < 1 + .3 * math.sin(x * 8 + y * 5)
    with p.warp(lean2):
        f8 = edges_of(oc)
        for i, (f, w) in enumerate(f8):
            ops = {0: (), 2: (slit(8.3),), 6: (slit(9.6),), 4: (slit(7.6),)}.get(i, ())
            K.masonry(p, f, -w / 2, w / 2, yb + .9, yt, .5, ops, skip=breach if i == 3 else None, course=.9, block=1.5, seed=40 + i, back_color=STONE_DEEP)
            for o in ops:
                if cur_lod() == 0:
                    K.gate_frame(p, f, o, .18, .1, .3, seed=i, sill=True)
        for i, (f, w) in enumerate(f8):
            K.bronze_strap(p, f @ trs((0, 0, .05 if cur_lod() == 0 else -.01)), [(-w / 2 - .03, 12.0), (w / 2 + .03, 12.0)], .26 - .014 * (i % 2), .07, studs=False, keep=True)
        if cur_lod() == 0:                               # backs the joint at the corner beside the star
            p.beam((-.9, yb + 1, 2.16), (-.9, yt - .2, 2.16), .14, .14, STONE_D)
        star_disc(p, f8[0][0] @ trs((0, 9.6, .02)), .82, keep=True)
        for i, nm in ((1, "lyre"), (7, "wave"), (5, "crown")):
            sign(p, f8[i][0] @ trs((0, 9.7, .05)), nm, .62)
        # outer stair: single slabs held by the wall, half of them gone
        for k in range(16):
            a = -78 - k * 17
            if k in (3, 7, 8, 9, 12) or cur_lod() == 2:         # the wall that held the ninth is gone
                continue
            q = polar(r1 + .38, a, yb + 1.017 + k * .36)
            p.box(q, (.62, .2, 1.1), STONE_L, (0, a, 3 if k % 2 else -2), tint=.92 + .02 * (k % 5), keep=True)
    # gallery
    ry = r1 * (1 - .014 * (yt - yb))
    g = outline_rect(ry + .62, ry + .62, (ry + .62) * .586)
    p.loft([[(x, yt - .75, z) for x, z in outline_rect(ry, ry, ry * .586)][::-1], [(x, yt - .1, z) for x, z in outline_rect(ry + .55, ry + .55, (ry + .55) * .586)][::-1]],
           STONE, keep=True)
    p.plate(g, yt - .1, yt + .16, STONE_L, .05, keep=True)
    R8 = (ry + .5) / math.cos(math.pi / 8)
    for k in range(8):
        a, b = polar(R8, 22.5 + 45 * k, yt + .16), polar(R8, 67.5 + 45 * k, yt + .16)
        if k in (2, 3):
            continue
        p.box((a + b) / 2 + Vector((0, .36, 0)), ((b - a).length * .98, .72, .24), STONE, (0, 45 * (k + 1), 0), tint=.93 + .03 * (k % 4), keep=True)
        if cur_lod() == 0:
            p.box((a + b) / 2 + Vector((0, .76 - .006 * (k % 2), 0)), ((b - a).length, .12, .36), STONE_L, (0, 45 * (k + 1), 0), keep=True)
    # belfry: posts, arches as chamfered lintels, bell
    rb = 1.62
    hz = yt + 3.0
    for k in range(8):
        a = 22.5 + 45 * k
        if k == 2:
            post(p, polar(rb, a, yt + .16), 1.3, .21, True, seed=k)
            continue
        post(p, polar(rb, a, yt + .16), 2.75, .21, seed=k)
    for k in range(8):
        a, b = (polar(rb, q + 45 * k, hz + .12 - .006 * (k % 2)) for q in (22.5, 67.5))      # tops of two neighbours not in one plane
        p.beam(a, b, .46, .45, STONE_L, keep=True)
        if cur_lod() < 2 or k % 2 == 0:                      # wall plate: the spire rests on it (it hung 20 cm above the beams)
            a, b = (polar(1.6 / math.cos(math.pi / 8), q + 45 * k, hz + .55 - .006 * (k % 2)) for q in (22.5, 67.5))
            p.beam(a, b, .14, .5, WOOD, keep=True)
    # spire
    e = outline_ngon(2.15, 8)
    c_ = outline_ngon(.86, 8)
    mid = outline_ngon(1.35, 8)
    y1, y2, y3 = hz + .22, hz + 1.35, hz + 3.0
    skl = lambda i, u, v: i == 2 and v < .75 or (i == 3 and u < .45 and v < .5)
    tile_poly(p, (e, y1), (mid, y2), (2, 1, 1)[cur_lod()], 1.3, seed=5, skip=skl, trim=.035)
    tile_poly(p, (mid, y2), (c_, y3), (2, 1, 1)[cur_lod()], 1.4, seed=9, skip=lambda i, u, v: i == 2 and v < .35, trim=.035)
    if cur_lod() < 2:
        for k in range(8):
            ridge_beam(p, polar(2.23 / math.cos(math.pi / 8), 22.5 + 45 * k, y1 + .04), polar(1.41 / math.cos(math.pi / 8), 22.5 + 45 * k, y2 + .09), .16, .14)
            ridge_beam(p, polar(1.38 / math.cos(math.pi / 8), 22.5 + 45 * k, y2 + .06), polar(.88 / math.cos(math.pi / 8), 22.5 + 45 * k, y3 + .06), .14, .12)
    p.lathe([(.92, y3 - .1), (1.08, y3), (1.08, y3 + .26), (.84, y3 + .26), (.84, y3 - .1)], BRONZE, n=16, closed=True, keep=True)
    # armillary sphere = moving part
    rv = m.reveal((0, y3, 0))
    yc = y3 - .62
    armillary(rv, (0, yc, 0), .76, core=rv, thick=.055)
    rv.rod((0, yc - 2.9, 0), (0, yc - .72, 0), .13, BRONZE_D, 8, .09, keep=True)
    rv.rod((0, yc + .8, 0), (0, yc + 1.25, 0), .06, BRONZE_D, 6, keep=True)
    star(rv, trs((0, yc + 1.62, 0)), .5, 8, .09, BRONZE, keep=True)
    rv.lathe([(.25, -.12), (.32, 0), (.25, .12)], BRONZE, (0, yc - 1.2, 0), 8, keep=True)
    # room
    if cur_lod() < 2:
        K.floor_slabs(p, -2.2, 2.2, -2.2, 2.9, .232, 1.3, seed=4)
        p.plate(outline_rect(2.15, 2.15), yb - .35, yb - .15, WOOD_D, keep=True)
        for x in (-1.2, 0, 1.2):
            p.beam((x, yb - .45, -2.1), (x, yb - .45, 2.1), .22, .24, WOOD, keep=True)
        scroll_rack(p, wall_frame((2.1, .22, -.4), (-1, 0, 0)), 2.0, 1.7, .42, 4, 3, 2)
        p.beam((-1.5, .22, -1.9), (-1.0, yb - .4, -1.7), .1, .14, WOOD_P)
        p.beam((-.9, .22, -1.9), (-.4, yb - .4, -1.7), .1, .14, WOOD_P)
        if cur_lod() == 0:
            for k in range(1, 9):
                t = k / 9
                p.beam((-1.5 + .5 * t, .22 + 5.2 * t, -1.9 + .2 * t), (-.9 + .5 * t, .22 + 5.2 * t, -1.9 + .2 * t), .07, .07, WOOD_P, keep=True)
    # decay
    with p.warp(lean2):
        K.roots(p, f8[3][0], 0, 9.5, 4.2, .15, 3, 4, spread=.7, over=.3)
        K.vines(Grown(p), f8[1][0], -.8, .7, 12.6, 2.8, 1.0, .2, 4, leaf=.36)
    with p.warp(lean):
        K.vines(Grown(p), fr[RIGHT][0], -1.6, .8, 5.75, 3.0, 1.0, .3, 6, leaf=.36)
        K.moss_edge(p, fr[FRONT][0], -2.6, 2.6, 6.05, .1, .5, seed=5)
        K.moss_edge(p, fr[BACK][0], -2.6, 2.6, 6.05, .1, .7, seed=6)
    K.rubble(p, (1.5, .2, 1.5), (.6, .5), 5, .42, seed=9)
    # collision
    m.col_box((0, -1.4, 0), (6.5, 3.2, 6.5))
    slab_walls(m, outline_rect(hb - .1, hb - .1), .2, yb, .75, {FRONT: door})
    m.col_box((0, (yb + yt) / 2 + .1, 0), (3.95, yt - yb + .2, 3.95))
    m.col().add(K.geo_lathe([(2.75, yt - .1), (2.75, yt + .16)], 8), STONE, trs((0, 0, 0), (0, 22.5, 0)))
    m.col().add(K.geo_lathe([(1.7, yt + .16), (1.7, hz), (2.2, hz + .2), (.9, y3 + .2)], 8), STONE, trs((0, 0, 0), (0, 22.5, 0)))


# ------------------------------------------------------------------ dwellings
@model("High_House_A", size=(8, 7), height=7, bury=3.5, reveal=("turn", 150), interior=[(0, 1.8, 0, 5.8, 3.0, 4.6)])
def house_a(m):
    """House of a scholar: gabled study on the left, roof terrace with a star glass on the right."""
    p, hx, hz, h = m.main, 3.55, 3.0, 3.75
    xs = .35                                            # study x < xs, terrace x > xs
    ol = outline_rect(hx, hz)
    door = Opening(-1.6, .14, 1.7, 2.75, .6)
    win = Opening(1.75, 1.2, 1.0, 1.35, .3)
    side = Opening(-.6, 1.25, .95, 1.3, .3)
    back = Opening(1.3, 1.25, .95, 1.3, .3)
    K.foundation(p, ol, .09, grow=.18, seed=1)
    p.box((-1.6, -1.45, hz + .3), (2.3, 3.2, .62), STONE_L, keep=True)
    lean = K.taper(.012)
    tr = lambda x: 9 if x < .3 else 2.6 + abs(x - 1.9) * .35
    with p.warp(lean):
        fr = K.walls(p, ol, 0, h, {FRONT: [door, win], RIGHT: [side], BACK: [back]}, {RIGHT: tr}, .55, seed=51, course=.62, block=1.35, back_color="plaster")
        K.quoins(p, ol, 0, h, seed=2, tops=[9, 9, 2.7, 9])
        K.gate_frame(p, fr[0][0], door, .4, .17, .75, seed=1, sill=False)
        for f, o in ((fr[0][0], win), (fr[RIGHT][0], side), (fr[BACK][0], back)):
            K.window(p, f, o, dark=False, seed=int(o.x * 5))
        K.moulding(p, ol, .12, scale=.8, seed=5, skip=lambda i, x: i == FRONT and abs(x + 1.6) < 1.3)
        cornice(p, ol, h - .12, .85, 6, skip=lambda i, x: i == RIGHT and x > .2)
        K.vines(Grown(p), fr[LEFT][0], -2.4, .4, 3.7, 2.8, 1.0, .25, 5, leaf=.32)
        K.roots(p, fr[RIGHT][0], 1.9, 2.8, 2.6, .13, 3, 7, spread=.8)
    skl = lambda i, x: (i == RIGHT and x > .1) or (i == FRONT and -2.75 < x < -.45)
    K.water_ring(m, ol, 2.62, warp=lean, waves=(FRONT, LEFT), skip=skl, spacing=.3)
    # study: low knee wall, gable to the front with a star window
    yk, zr = 4.35, 2.25
    x0, xm, w = -hx + .1, (-hx + .1 + xs) / 2, xs + hx - .1
    st = rect_at(x0, xs, -hz + .12, hz - .12)
    fs = K.walls(p, st, h, yk, None, None, .5, seed=52, course=.6, block=1.3)
    eye = Round(0, yk + .62, .42, .12)
    for i in (FRONT, BACK):
        K.gable_wall(p, fs[i][0], w - (.1, .1, .5)[cur_lod()], yk, zr - (.12, .12, .4)[cur_lod()], .45, seed=i, openings=[eye] if i == FRONT else (), skip=lambda x, y: False, moss=0)
    if cur_lod() == 2:                                   # LOD 2: the few big steps stay below the slopes, a plain gable behind them
        for i in (FRONT, BACK):
            p.prism([(-w / 2 + .08, yk - .02), (w / 2 - .08, yk - .02), (0, yk + zr - .14)], -.43, -.345, STONE, fs[i][0], keep=True)
    else:                                                # closes the steps under the roof; starts inside the knee wall
        p.prism([(-w / 2 + .05, yk - .02), (w / 2 - .05, yk - .02), (0, yk + zr - .12)], -.36, -.135, STONE_D, fs[BACK][0], keep=True)
    ring_frame(p, fs[FRONT][0], 0, yk + .62, .42, .26, -.4, .14, 10, seed=3)
    p.lathe([(.5, -.06), (.5, 0), (0, .02)], AMBER, (0, yk + .62, -.3), 10, m=fs[FRONT][0], axis=(0, 0, 1), keep=True)
    star(p, fs[FRONT][0] @ trs((0, yk + .62, -.16)), .42, 8, .06, BRONZE_D, keep=cur_lod() < 2)
    R = trs((xm, 0, 0))
    ov, sl = .32, zr / (w / 2)
    ye = yk - ov * sl
    hole = lambda u, v: (u - .1) ** 2 / .05 + (v - .3) ** 2 / .12 < 1
    zl, half = hz + .15, w / 2 + ov
    for s_, sk in ((1, None), (-1, hole)):
        z = zl - (.004 if s_ > 0 else 0)                 # the ends of the two slopes not in one plane
        a, b = R @ Vector((s_ * half, ye + .04, s_ * z)), R @ Vector((s_ * half, ye + .04, -s_ * z))
        c, d = R @ Vector((0, yk + zr, -s_ * z)), R @ Vector((0, yk + zr, s_ * z))
        if not sk and cur_lod() == 0:                    # closed tiles on boards of their own
            n = (b - a).cross(d - a).normalized()
            p.sheet(*(q + n * .008 for q in (a, b, c.lerp(b, .025), d.lerp(a, .025))), WOOD_D, .058)
            sk = lambda u, v: False
        K.sheet_roof(p, a, b, c, d, 4, 6, TILE, TILE_D, .22, seed=7 + s_, skip=sk)
    if cur_lod() < 2:
        for z in (-2.7, -1.6, -.5, .6):
            for s_ in (-1, 1) if z < -2 else (-1,):
                p.beam(R @ Vector((s_ * (half - .1), ye + .04 + .1 * sl - .2, -z if s_ < 0 else z)), R @ Vector((0, yk + zr - .2, -z if s_ < 0 else z)), .13, .16, WOOD)      # just below the tiles
    ridge_beam(p, R @ Vector((0, yk + zr + .08, -zl - .02)), R @ Vector((0, yk + zr + .08, zl + .02)), .34, .2, TILE_D, 5)
    star_finial(p, R @ Vector((0, yk + zr - .1, zl - .1)), .26, 0, .22)
    # terrace with parapet and the star glass on its pier
    p.plate(rect_at(xs, hx - .29, -hz + .27, hz - .27), h - .3, h + .02, STONE_D, keep=True)
    K.floor_slabs(p, xs + .05, hx - .3, -hz + .3, hz - .3, h + .1, 1.0, seed=8)
    for x, z in ((hx - .27, hz - .27), (hx - .27, -hz + .27)):
        p.box((x, h + .5, z), (.52, .8, .52), STONE_L, ch=.05, keep=True)
        p.box((x, h + .95, z), (.64, .14, .64), STONE, ch=.04, keep=cur_lod() < 2)
    pr = [((xs + .1, hz - .25), (hx - .5, hz - .25)), ((hx - .25, hz - .5), (hx - .25, .3)), ((hx - .25, -1.9), (hx - .25, -hz + .5)), ((hx - .5, -hz + .25), (xs + .1, -hz + .25))]
    for k, ((ax, az), (bx, bz)) in enumerate(pr):
        y = h - .006 * (k % 2)
        p.beam((ax, y + .42, az), (bx, y + .42, bz), .3, .6, STONE, keep=True)
        e = Vector((bx - ax, 0, bz - az)).normalized() * .02      # the coping stands over at the ends
        p.beam(Vector((ax, y + .78, az)) - e, Vector((bx, y + .78, bz)) + e, .42, .14, STONE_L, keep=cur_lod() < 2)
    c = Vector((1.9, h + .1, .3))
    p.add(K.geo_lathe([(.62, 0), (.62, .16), (.4, .26), (.3, .95), (.42, 1.05), (.42, 1.15)], 8), STONE_L, trs(c), 1, None, True)
    rv = m.reveal((c.x, c.y + 1.15, c.z))
    o = c + Vector((0, 1.15, 0))
    with rv.warp(turned(150, o)):
        rv.lathe([(.36, 0), (.36, .1), (.12, .16), (.1, .42)], BRONZE_D, o, 10)
        for s_ in (-1, 1):
            rv.beam(o + Vector((s_ * .06, .3, 0)), o + Vector((s_ * .27, .62, 0)), .07, .16, BRONZE_D, up=(0, 0, 1))
        el = math.radians(28)
        d = Vector((0, math.sin(el), math.cos(el)))
        F = K.axis_frame(o + Vector((0, .66, 0)), d)
        for prof, col, n in (([(.1, -1.15), (.1, -.7)], BRONZE, 8), ([(.17, -.7), (.17, .5)], BRONZE_D, 10), ([(.21, .5), (.23, 1.35), (.18, 1.35), (.16, 1.2)], PATINA, 10),
                             ([(.2, -.72), (.24, -.68), (.24, -.58), (.2, -.54)], BRONZE, 10), ([(.2, .42), (.27, .46), (.27, .56), (.2, .6)], BRONZE, 10),
                             ([(.24, 1.28), (.29, 1.31), (.29, 1.4), (.2, 1.4)], BRONZE, 10), ([(.17, 1.3), (0, 1.32)], AMBER, 10)):
            rv.add(K.geo_lathe(prof, n), col, F, 1, None, True)
        rv.torus(o + Vector((.25, .66, 0)), (1, 0, 0), .42, .035, BRONZE, 16, 4)
        star(rv, trs(o + Vector((.285, .66, 0)), (0, 90, 0)), .26, 8, .05, BRONZE, root=.15)
    # room
    if cur_lod() < 2:
        K.floor_slabs(p, -hx + .5, hx - .5, -hz + .5, hz, .14 if cur_lod() == 0 else .148, 1.2, seed=2)
        scroll_rack(p, wall_frame((-1.5, .14, -hz + .57), (0, 0, 1)), 2.1, 2.2, .42, 4, 4, 5)
        p.box((2.1, .92, -.9), (.9, .1, 1.7), WOOD)
        for z in (-1.6, -.3):
            p.box((2.1, .5, z), (.75, .75, .12), WOOD_D)
        for x in (-1.2, 1.3):
            p.beam((x, h - .42, -hz + .5), (x, h - .42, hz - .5), .2, .24, WOOD_D)
        p.rod((1.95, 1.02, -1.3), (2.2, 1.02, -.7), .07, "plaster", 5, keep=True)
        K.crate(p, (1.0, .14, 1.9), (.7, .55, .6), 14)
    K.rubble(p, (2.4, .1, -1.95), (.85, .7), 9, .5, seed=3)
    K.broad_plant(p, (3.0, h + .1, -2.2), .7, seed=6)
    K.moss_edge(p, fr[FRONT][0], 1.2, 3.3, h + .22, .02, .5, .22, seed=4)
    # collision
    m.col_box((0, -1.42, .15), (7.2, 3.2, 6.7))
    slab_walls(m, ol, .12, h, .55, {FRONT: door}, {RIGHT: 3.3})
    m.col_box(((xs + hx) / 2, h - .1, 0), (hx - xs, .4, 2 * hz - .1), into=(t := m.col()))
    m.col_box((c.x, h + .7, c.z), (.7, 1.2, .7), into=t)
    m.col().add(K.geo_prism([(-w / 2, h), (w / 2, h), (w / 2, yk), (0, yk + zr), (-w / 2, yk)], -hz + .1, hz - .1), STONE, R)


@model("High_House_B", size=(9, 8), height=9, bury=4.5, reveal=("turn", 112), interior=[(0, 2.6, -.35, 6.0, 4.7, 4.6)])
def house_b(m):
    """Council house: chamfered block of two storeys under a hipped roof with a bronze lantern dome; porch with a balcony, behind it
    the star window whose bronze leaf swings open."""
    p, hx, hz, ch, h, dz = m.main, 4.1, 3.35, 1.05, 5.5, -.45
    ol = [(x, z + dz) for x, z in outline_rect(hx, hz, ch)]
    zf = hz + dz                                        # front face
    door = Opening(0, .16, 1.8, 2.75, .62)
    star_w = Opening(0, 3.72, 1.45, 1.6, .42)
    win = lambda x, y=1.25: Opening(x, y, .9, 1.3, .28)
    K.foundation(p, ol, .11, grow=.16, seed=1)
    lean = K.taper(.008)
    breach = lambda x: 99 if x < .1 else 4.0 + (2.3 - x) * .55
    ops = {0: [door, star_w, win(-2.2), win(2.2)], 2: [win(0), win(0, 3.7)], 6: [win(0), win(0, 3.7)], 4: [win(-1.5)]}
    with p.warp(lean):
        fr = K.walls(p, ol, 0, h, ops, {4: breach, 5: lambda x: 3.7}, .55, seed=61, course=.68, block=1.5, back_color="plaster")
        K.gate_frame(p, fr[0][0], door, .42, .18, .75, seed=1, sill=False)
        K.gate_frame(p, fr[0][0], star_w, .3, .15, .5, seed=2, sill=False)
        for i, os_ in ops.items():
            for o in os_:
                if o is not door and o is not star_w and cur_lod() < 2:
                    K.window(p, fr[i][0], o, .55, dark=False, seed=i + int(o.y) + (31 if i == 6 else 0))
                if o is not door and o is not star_w and o.y > 3:
                    blind(p, fr[i][0], o)
        K.moulding(p, ol, .14, scale=.85, seed=3, skip=lambda i, x: i == 0 and abs(x) < 1.45)
        cornice(p, ol, h - .42, 1.1, 4, skip=lambda i, x: i == 5 or (i == 4 and x > 0))
        for i in (1, 7, 3):
            sign(p, fr[i][0] @ trs((0, 1.9, .05)), ("lyre", "fish", "wave")[i // 3], .55)
        K.roots(p, fr[5][0], 0, 3.6, 3.4, .15, 3, 5, spread=.7)
        K.vines(Grown(p), fr[6][0], -2.0, .8, 5.2, 3.2, 1.0, .3, 5, leaf=.34)
    first = len(p.faces)
    K.water_ring(m, ol, 3.0, warp=lean, waves=(1, 7), spacing=.26,
                 skip=lambda i, x: i == 0 and abs(x) < 1.9 or i == 5 or (i == 4 and x > .3))
    if cur_lod() == 2:                                   # the upper side windows look down behind the bands
        close_bands(p, first, lambda q: abs(q.x) > 3.7 and abs(q.z - dz) < 1)
    # star window: lit pane and bronze star behind the leaf
    W = fr[0][0]
    for z, col in ((-.4, AMBER), (-.45, "dark")):        # straight panes behind the frame, not cut into it
        p.box((0, 4.52, z - .015), (1.6, 1.75, .03), col, m=W, keep=True)
    star(p, W @ trs((0, 4.52, -.2)), .68, 8, .08, BRONZE_D, keep=cur_lod() < 2, root=.215)
    # leaf in front of the frame, closed at rest; hinge on the +x side so that it swings outwards over the balcony
    hinge = (.78, 3.72, zf + .33)
    rv = m.reveal(hinge)
    L = frame((-.78, 3.72, zf + .34), (1, 0, 0), (0, 1, 0), (0, 0, 1))
    rv.prism([(0, 0), (1.56, 0), (1.56, 1.22), (1.14, 1.64), (.42, 1.64), (0, 1.22)], -.1, 0, BRONZE_D, L, .02, .02, keep=True)
    for y in (.12, 1.2):
        rv.box((.78, y, .02), (1.5, .13, .08), BRONZE, m=L)
    for x in (.09, 1.47):
        rv.box((x, .66, .012), (.13, .94, .08), BRONZE, m=L)
    star(rv, L @ trs((.78, .72, .03)), .5, 8, .1, BRONZE)
    for y in (.25, 1.05):
        rv.rod((.78, 3.72 + y - .1, zf + .33), (.78, 3.72 + y + .1, zf + .33), .07, BRONZE, 7)
        rv.rod((.05, y, -.1), (1.4, y, -.1), .03, BRONZE, 4, m=L)
    # porch with balcony
    zp = zf + .72
    p.box((0, -1.45, zf + .5), (4.3, 3.2, 1.2), STONE_L, keep=True)
    for s_ in (-1, 1):
        post(p, (s_ * 1.75, .15, zp - .05), 3.0, .25, seed=s_)
    p.box((0, 3.28, zf + .5), (4.3, .28, 1.15), STONE_L, ch=.05, keep=True)
    for x in (-1.75, 1.75):
        p.box((x, 3.65, zp + .22), (.3, .5, .3), STONE, keep=cur_lod() < 2)
        star_finial(p, (x, 3.85, zp + .22), .17, 0, .1, .5)
    if cur_lod() < 2:
        # railing broken off where the leaf passes (its tip reaches from x = -0.75 to 1.4)
        p.beam((-1.75, 3.98, zp + .22), (-.92, 3.98, zp + .22), .1, .09, BRONZE, keep=True)
        for k, yt in enumerate((3.98, 3.98, 3.62, 3.55, 3.66)):
            p.beam((-1.45 + k * .5, 3.4, zp + .22), (-1.45 + k * .5 + (.05 if yt < 3.9 else 0), yt, zp + .22), .05, .05, BRONZE_D)
    # hipped roof and lantern
    s = 1 - .008 * h
    e = [(x * s * 1.09, (z - dz) * s * 1.1 + dz) for x, z in ol]
    u8 = [(x + 0, z + dz) for x, z in outline_ngon(1.25, 8)]
    ye, yu = h - .02, 7.05
    # outline_ngon starts with the front edge like outline_rect(ch)
    hole = lambda i, u, v: (i == 5 and v < .7) or (i == 4 and u > .55 and v < .75 and u - .3 > v * .3) or (i == 1 and .3 < u < .7 and .3 < v < .6)
    tile_poly(p, (e, ye), (u8, yu), (4, 2, 1)[cur_lod()], 1.0, seed=3, skip=hole, trim=.09)
    lo, up = [Vector((x, ye + .1, z)) for x, z in e], [Vector((x, yu + .1, z)) for x, z in u8]
    if cur_lod() < 2:
        for k in range(8):
            ridge_beam(p, lo[k], up[k], .22, .16)
        for a, b in ((Vector((-.9, ye - .08, -hz + dz)), Vector((-.4, yu - .22, -1.18 + dz))), (Vector((-2.0, ye - .08, -hz + dz)), Vector((-.7, yu - .22, -1.0 + dz))),
                     (Vector((-3.0, ye - .08, -hz + dz + .4)), Vector((-.8, yu - .22, -.8 + dz)))):
            p.beam(a, b, .15, .18, WOOD, keep=True)
    C = trs((0, 0, dz), (0, 22.5, 0))
    p.add(K.geo_lathe([(1.3, yu - .5), (1.3, yu + .45), (1.46, yu + .55), (1.46, yu + .72)] if cur_lod() < 2 else [(1.3, yu - .5), (1.46, yu + .72)], 8 if cur_lod() < 2 else 6), STONE_L, C, 1, None, True)
    if cur_lod() < 2:
        for k in range(8):
            f = trs((0, 0, dz)) @ out_frame(1.3 * math.cos(math.pi / 8), 45 * k, 0)
            p.box((0, yu + .16, .02), (.42, .42, .06), "dark", m=f, keep=True)
            p.box((0, yu + .16, .04), (.06, .39, .06), BRONZE_D, m=f)
    K.dome(p, 1.38, yu + .72, 1.05, 16, 3, BRONZE, 8, pos=(0, dz), thick=.06, skip=lambda a, v: 200 < a < 225 and v < .6)
    star_finial(p, (0, yu + 1.74, dz), .28, 0, .2)
    # council room: round table, benches, floor above
    if cur_lod() < 2:
        K.floor_slabs(p, -hx + .55, hx - .55, -hz + dz + .55, zf - .57, .16 if cur_lod() == 0 else .168, 1.4, seed=2, cut=lambda x, z: abs(x) + abs(z - dz) > 5.9)
        p.box((0, .071, zf - .24), (1.86, .203, .72), STONE_L, ch=.03, keep=True)      # door sill in one piece
        p.lathe([(.25, .15), (.2, .75), (1.15, .85), (1.15, .98)], WOOD, (0, 0, dz - .3), 12, keep=True)
        star(p, frame((0, 1.0, dz - .3), (1, 0, 0), (0, 0, 1), (0, 1, 0)), .8, 8, .03, BRONZE, two=False)
        for k in range(6):
            if k != 4:
                q = polar(1.85, 60 * k + 30)
                p.box((q.x, .38, dz - .3 + q.z), (.95, .46, .4), STONE_L, (0, 60 * k + 30, 0), ch=.04)
        for x in (-2.2, 0, 2.2):
            p.beam((x, 3.15, -hz + dz + .5), (x, 3.15, zf - .5), .2, .26, WOOD_D, keep=True)
        p.box((1.3, 3.33, dz + .2), (4.2, .12, 5.2), WOOD, keep=True)
    K.rubble(p, (-2.6, .1, -2.7), (.98, .75), 10, .55, seed=3)
    K.moss_edge(p, wall_frame((0, 0, zp + .35), (0, 0, 1)), -1.5, 1.6, 3.42, -.2, .5, .2, seed=2)
    # collision
    m.col_box((0, -1.42, dz), (8.4, 3.2, 6.9))
    m.col_box((0, -1.45, zf + .5), (4.3, 3.2, 1.2))
    corners = m.col()
    for i, (f, w) in enumerate(edges_of(ol)):
        if i % 2:
            corners.add(
                K.geo_box(), STONE, f @ trs((0, 2.75 if i != 5 else 1.9, -.28), (0, 0, 0), (w, 5.5 if i != 5 else 3.6, .55)))
            continue
        c = m.col()
        o = door if i == 0 else None
        if o:
            for s_ in (-1, 1):
                c.add(K.geo_box(), STONE, f @ trs((s_ * (w / 2 + .9) / 2, h / 2, -.28), (0, 0, 0), (w / 2 - .9, h, .55)))
            c.add(K.geo_box(), STONE, f @ trs((0, (2.91 + h) / 2, -.28), (0, 0, 0), (1.8, h - 2.91, .55)))
        else:
            c.add(K.geo_box(), STONE, f @ trs((0, h / 2, -.28), (0, 0, 0), (w, h, .55)))
    m.col_box((0, 3.28, zf + .5), (4.3, .28, 1.15), into=corners)
    for s_ in (-1, 1):
        m.col_box((s_ * 1.75, 1.6, zp - .05), (.55, 3.2, .55), into=corners)
    r = m.col()
    r.add(K.geo_loft([[(x, ye - .1, z) for x, z in e][::-1], [(x, yu, z) for x, z in u8][::-1]]), STONE)
    r.add(K.geo_lathe([(1.4, yu - .1), (1.4, yu + .9), (.7, yu + 1.7)], 8), STONE, C)


# ------------------------------------------------------------------ ring wall and stair
@model("High_RingWall", size=(12, 2.5), height=6, bury=3.0, site=False)
def ring_wall(m):
    """Segment of the ring wall, 12.8 m long so that the pieces nearly touch; outside = +z, wall walk on the inside."""
    p, hx, yw = m.main, 6.35, 4.35
    zf, t = .72, 1.55                                   # outer face, thickness
    K.foundation(p, rect_at(-hx, hx, -.95, .95), .1, grow=.02, seed=1)
    F, Bk = wall_frame((0, 0, zf), (0, 0, 1)), wall_frame((0, 0, zf - t), (0, 0, -1))
    crown = lambda x: 9 if x < 1.0 or x > 4.7 else yw - .75 - .75 * max(0, 1 - ((x - 3.0) / 1.5) ** 2)
    niche = Opening(-3.1, .55, 1.7, 2.35, .6)
    lean = lambda q: Vector((q.x, q.y, q.z * (1 - .018 * max(0, q.y))))
    with p.warp(lean):
        K.masonry(p, F, -hx, hx, 0, yw, t, [], crown, back="stones", seed=71, course=.62, block=1.4)
        K.moulding(p, rect_at(-hx, hx, zf - t, zf), .08, scale=.9, seed=2, skip=lambda i, x: i in (1, 3))
        cornice(p, rect_at(-hx, hx, zf - t, zf), yw - .3, .8, 3, skip=lambda i, x: i in (1, 3) or (x if i == 0 else -x) > .9)
        # blind niche with the star sign
        K.gate_frame(p, F, niche, .36, .22, .3, seed=2, sill=True)
        p.prism(niche.outline(.02), -.04, .09, STONE_DEEP, F, keep=True, back=False)
        if cur_lod() < 2:
            star_disc(p, F @ trs((-3.1, 1.85, .06)), .56, "stone_deep", keep=True)
        for s_ in (-1, 1):                               # dressed ends
            p.box((s_ * (hx - .02), (yw - .1) / 2, zf - t / 2), (.08, yw - .1, t - .04), STONE, keep=True)
        # parapet with merlons
        P = wall_frame((0, 0, zf - .02), (0, 0, 1))
        cren = [Opening(x, 5.15, .72, .75, .1) for x in (-5.0, -3.1, -1.2)]
        K.masonry(p, P, -hx, .7, yw, 5.9, .48, cren, lambda x: 9 if x < -.9 else 5.0, back="stones", seed=72, course=.52, block=1.0)
        for a, b in ((-hx, -5.36), (-4.64, -3.46), (-2.74, -1.56)):
            p.box(((a + b) / 2, 5.95, zf - .26), (b - a + .16, .18, .66), STONE_L, ch=.04, keep=cur_lod() < 2)
            if cur_lod() == 0:                           # core: nothing to look through between the facing stones
                p.box(((a + b) / 2, 5.5, zf - .26), (b - a + .03, .78, .36), STONE_D, keep=True)
        # buttress
        p.prism([(0, 0), (.62, 0), (.36, 3.6), (0, 4.0)], -.45, .45, STONE, frame((.55, 0, zf - .02), (0, 0, 1), (0, 1, 0), (-1, 0, 0)), .06, keep=True)
        if cur_lod() == 0:
            star(p, F @ trs((.55, 2.6, .422), (-4, 0, 0)), .24, 8, .07, root=.05)
        K.roots(p, F, 3.0, 3.1, 2.9, .15, 4, 3, spread=1.0)
        K.vines(Grown(p), F, 4.6, 6.04, 4.2, 2.8, 1.0, .195, 4, leaf=.34)
        K.vines(Grown(p), Bk, 1.0, 3.6, 4.25, 2.65, .9, .2, 5, leaf=.34)
        K.moss_edge(p, F, -5.8, .2, yw + .06, .12, .55, seed=2)
    fallen = lambda x: .75 < x < 4.9
    for f, s_ in ((F, 1), (Bk, -1)):
        with m.main.warp(lean):                          # bends the lines as well
            K.water_lines(m, f, -hx, hx, 3.25, spacing=.27, amp=.07 if s_ > 0 else 0, skip=(lambda x, s_=s_: fallen(x * s_) or (s_ > 0 and abs(x - .55) < .45)))
    K.floor_slabs(p, -hx + .004, .95, zf - t + .12, zf - .5, yw + .06, 1.1, seed=4)
    K.rubble(p, (3.1, .1, -.86), (1.0, .06), 5, .36, seed=6, sediment=False)
    # collision
    m.col_box((0, -1.45, 0), (2 * hx, 3.1, 1.9))
    m.col_box(((-hx + 1.3) / 2, yw / 2, zf - t / 2 - .02), (hx + 1.3, yw, t - .1))
    m.col_box(((1.3 + 4.75) / 2, 1.55, zf - t / 2 - .02), (3.45, 3.1, t - .1))
    m.col_box(((4.75 + hx) / 2, 2.1, zf - t / 2 - .02), (hx - 4.75, 4.2, t - .1))
    m.col_box(((-hx - .9) / 2, 5.1, zf - .3), (hx - .9, 1.5, .45))


@model("High_Stair", size=(5, 10), height=5, bury=2.5, site=False)
def stair(m):
    """Stair alley: climbs 4 m from the front (+z, foot) to the back between stepped cheek walls; pieces can follow each other."""
    p, hx, hz = m.main, 2.4, 4.85
    w, rise = 3.3, 4.0
    K.foundation(p, outline_rect(hx, hz), .02, grow=.03, seed=1)
    F = wall_frame((0, 0, hz - .2), (0, 0, 1))
    n0 = 8
    run1, land = 4.0, 1.5
    run2 = 2 * hz - .2 - run1 - land
    K.stairs(p, F, w, rise / 2, run1, .25, seed=1)
    p.box((0, rise / 4 - .02, hz - .2 - run1 - land / 2), (w - .02, rise / 2 - .02, land), STONE_D, keep=True)
    K.floor_slabs(p, -w / 2, w / 2, hz - .2 - run1 - land, hz - .2 - run1, rise / 2, .85, seed=2)
    F2 = wall_frame((0, 0, hz - .2 - run1 - land), (0, 0, 1))
    p.box((0, rise / 4 - .05, -hz + run2 / 2 + .015), (w - .02, rise / 2 - .1, run2 - .03), STONE_D, keep=cur_lod() < 2)
    K.stairs(p, F2 @ trs((0, rise / 2, 0)), w, rise / 2, run2, .25, seed=2)
    # cheek walls in four steps
    zs = [hz, 2.6, .35, -2.1, -hz]
    tops = [.95, 2.05, 2.95, 4.35]
    for s_ in (-1, 1):
        E = wall_frame((s_ * hx, 0, 0), (s_, 0, 0))      # outer face; frame x runs along -s_ * z
        for k in range(4):
            a, b, top = zs[k + 1], zs[k], tops[k]
            if s_ > 0 and k == 2:
                top -= .75                               # broken step
            xa, xb = sorted((E.inverted() @ Vector((s_ * hx, 0, z))).x for z in (a, b))
            K.masonry(p, E, xa, xb, 0, top, .74, (), None, back="stones", seed=81 + k + 7 * s_, course=.55, block=1.25)
            if s_ > 0 and k == 2:
                K.moss_pad(p, (s_ * (hx - .37), top - .02, (a + b) / 2 + .4), (.6, .2, .9), 3)
                continue
            p.box((s_ * (hx - .37), top + .09, (a + b) / 2), (.92, .2, b - a + .08), STONE_L, ch=.05, keep=True)
            lo = tops[k - 1] + .1 if k else 0
            p.box((s_ * (hx - .37), (lo + top) / 2, b - .03), (.72, top - lo, .1), STONE, keep=True)
            if k == 3:
                p.box((s_ * (hx - .37), top / 2, a + .03), (.72, top, .1), STONE, keep=True)
        # foot and landing pillars with stars
        for z, y, hgt in ((hz - .42, .95, .75), (-hz + .42, 4.35, .55)):
            p.box((s_ * (hx - .4), y + .18 + hgt / 2, z), (.78, hgt, .78), STONE, ch=.05, keep=True)
            p.box((s_ * (hx - .4), y + .24 + hgt, z), (.96, .16, .96), STONE_L, ch=.04, keep=True)
        if s_ < 0:
            star_finial(p, (s_ * (hx - .4), .95 + 1.0, hz - .42), .3, 0, .2, .1)
        sign(p, E @ trs(((E.inverted() @ Vector((s_ * hx, 0, -.9))).x, 1.65, .05)), "wave" if s_ < 0 else "fish", .8)
        # water lines at the high end
        xa, xb = sorted((E.inverted() @ Vector((s_ * hx, 0, z))).x for z in (-2.06, -hz))
        K.water_lines(m, E, xa, xb, 2.95, amp=.08, spacing=.32)
        K.vines(Grown(p, .24), E, xa, xa + 1.5, 4.3, 2.3, .9, .18, 6 + s_, leaf=.305)
    B_ = wall_frame((0, 0, -hz), (0, 0, -1))
    K.masonry(p, B_, -w / 2, w / 2, 0, rise - .06, .13, back=None, seed=90, course=.55, block=1.25)
    K.water_lines(m, B_, -w / 2, w / 2, 2.95, spacing=.32)
    # lantern bowls on the landing, moss, drift
    K.sand_drift(p, (.7, .1, hz - .5), (1.8, .28, .5), 3)
    K.roots(p, wall_frame((hx, 0, 0), (1, 0, 0)), .9, 2.2, 2.0, .12, 3, 5, spread=.74, z=.05)
    if cur_lod() < 2:
        K.broad_plant(p, (1.2, rise / 2, hz - .2 - run1 - land + .35), .55, seed=2)
        for z, y, k in ((2.9, 1.0, 9), (-2.1, 2.75, -5), (.1, 2.0, 0)):      # on the treads
            K.moss_pad(p, (-1.2, y - .02, z), (.8, .12, .42), k)
    # collision
    m.col_box((0, -1.5, 0), (2 * hx, 3.05, 2 * hz))
    K.stair_collider(m, F, w, rise / 2, run1)
    m.col_box((0, rise / 4, -hz + (run2 + land) / 2), (w, rise / 2, run2 + land))
    K.stair_collider(m, F2 @ trs((0, rise / 2, 0)), w, rise / 2, run2)
    for s_ in (-1, 1):
        c, d = m.col(), m.col()
        m.col_box((s_ * (hx - .37), .5, (zs[0] + zs[1]) / 2), (.74, 1.0, zs[0] - zs[1]), into=c)
        m.col_box((s_ * (hx - .37), 1.0, (zs[1] + zs[2]) / 2), (.74, 2.1, zs[1] - zs[2]), into=c)
        m.col_box((s_ * (hx - .37), 1.3, (zs[2] + zs[3]) / 2), (.74, 2.6, zs[2] - zs[3]), into=d)
        m.col_box((s_ * (hx - .37), 2.2, (zs[3] + zs[4]) / 2), (.74, 4.4, zs[3] - zs[4]), into=d)


# ------------------------------------------------------------------ plaza of the sundial
@model("High_Plaza", size=(12, 12), height=4, bury=2.0, reveal=("rise", 2.6))
def plaza(m):
    """Round square with the great sundial: twelve hour stones round a dial drum, an exedra with the water lines behind it and
    eight star posts, half of them fallen. The bronze needle of the dial rises out of its socket."""
    p, N = m.main, 16
    base = outline_ngon(5.7, N)
    K.foundation(Socketed(p, .5, 1.9), base, .02, grow=.12, seed=1)      # open shaft: the needle rests in it
    ring(p, .5, 5.6, 0, .16, STONE_L, N)
    ro = K.rng("plaza")
    out = {5, 11}
    for (a, b, n, s_) in ((2.75, 3.85, 18, 1), (3.88, 5.5, 24, 2)):
        radial_floor(p, a, b, .2, n, s_, skip=lambda w, n=n: n == 24 and 205 < w < 232)
    if cur_lod() == 0:                                   # earth where slabs are missing
        p.lathe([(.7, -.04), (.62, .03), (.35, .07), (0, .08)], "sediment_dark", polar(4.6, 218, .16), 8)
        K.broad_plant(p, polar(4.6, 218, .2), .7, seed=3)
    # dial drum in two tiers
    p.lathe([(2.72, .1), (2.72, .5), (2.62, .58), (2.3, .6), (.62, .6), (.62, .1)], STONE, n=24, closed=True, keep=True)
    p.lathe([(2.3, .55), (2.3, .82), (2.22, .9), (.5, .98), (.5, .55)], STONE_L, n=24, closed=True, keep=True)
    p.torus((0, .9, 0), (0, 1, 0), 2.16, .06, BRONZE, 24, 4, keep=cur_lod() < 2)
    p.torus((0, .98, 0), (0, 1, 0), .56, .1, BRONZE, 14, 5, keep=cur_lod() < 2)
    up = lambda q, a: frame(q, polar(1, a + 90), polar(1, a), (0, 1, 0))
    for k in range(12):
        a = 30 * k
        if cur_lod() == 0:
            star(p, up(polar(1.82, a, .925), a), .24 if k % 3 == 0 else .15, 8 if k % 3 == 0 else 4, .05, BRONZE, .4, True, False)
            p.prism([(-.02, .75), (.02, .75), (.035, 1.5), (-.035, 1.5)], .92, .985, BRONZE_D, frame((0, 0, 0), polar(1, a + 90), polar(1, a), (0, 1, 0)))
        # hour stones on the ring
        if k in (4, 7):
            continue
        q = polar(3.3, a + 15, .2)
        big = k % 3 == 0
        p.box(q + Vector((0, .22, 0)), (.62, .5, .42), STONE if not big else STONE_L, (ro.uniform(-4, 4), a + 15, ro.uniform(-4, 4)), ch=.07, keep=cur_lod() < 2)
        if cur_lod() == 0:
            star(p, out_frame(3.3, a + 15, .42) @ trs((0, 0, .215)), .14, 4, .05, two=False)
    # star posts; the three at the back carry a piece of architrave
    rp = 5.15
    angs = [22.5 + 45 * k for k in range(8)]
    hp = 3.0
    broken = {1: 1.5, 2: .7, 6: 2.2}
    for k, a in enumerate(angs):
        t, d = broken.get(k), .03 if cur_lod() else 0     # far away there are no slabs: they stand on the ring
        q = polar(rp, a, .18 - d)
        post(p, q, (t or (hp - .18)) + d, .29, bool(t), seed=k)
        if not t and k in (0, 7):
            star_finial(p, (q.x, hp, q.z), .36, a, .22, .5)
    for a0, a1, d in ((112.5 + 45, 202.5, 0), (202.5, 247.5, .006)):
        a, b = polar(rp, a0, hp + .22 - d), polar(rp, a1, hp + .22 - d)
        p.beam(a, b, .56, .44, STONE_L, ch=.05, keep=True)
        e = (b - a).normalized() * .02 + Vector((0, .28, 0))
        p.beam(a - e + Vector((0, .56, 0)), b + e, .74, .14, STONE, keep=cur_lod() < 2)
    if cur_lod() == 0:
        for a, nm in ((180, "crown"), (225, "ship")):
            star(p, out_frame(rp * math.cos(math.radians(22.5)), a, hp + .22) @ trs((0, 0, .3)), .2, 8, .06, two=False)
            star(p, wall_frame(polar(rp * math.cos(math.radians(22.5)) - .28, a, hp + .22), -polar(1, a)), .2, 8, .06, two=False)
    q = polar(rp, 202.5, hp + .57)
    star_finial(p, (q.x, q.y, q.z), .34, 202.5, .1, .2)
    # exedra: curved bench wall at the back with the three water lines
    oc = outline_ngon(4.62, N)
    fr = edges_of(oc)
    for i in range(5, 12):                               # inner face looks at the dial
        f, w = fr[i]
        inn = f @ trs((0, 0, -.02), (0, 180, 0))
        top = {5: .95, 11: 1.35}.get(i, 1.72)
        ww = w * 5.04 / 4.62
        M = f @ trs((0, 0, .42))

        def wedge(q, M=M, I=M.inverted()):               # walls of a round: narrower inside, so that they meet in the corner
            q = I @ q
            return M @ Vector((q.x * (5.04 + q.z) / 5.04, q.y, q.z))
        with p.warp(wedge):
            K.masonry(p, M, -ww / 2, ww / 2, .1, top, .46, back="stones", seed=101 + i, course=.52, block=1.1)
        if cur_lod() < 2:
            with p.warp(wedge):
                p.box((0, .52 - .006 * (i % 2), .3), (ww - .08, .14, .56), STONE_L, m=inn, keep=True)
                p.box((0, .3, .24), (ww - .3, .34, .36), STONE_D, m=inn)
        if i not in (5, 11):
            with p.warp(wedge):
                K.water_lines(m, f @ trs((0, 0, -.04), (0, 180, 0)), -ww / 2, ww / 2, .88, 0, .27, .05, ww / 2)
                K.water_lines(m, M, -ww / 2, ww / 2, .72, 0, .3, band=cur_lod() < 2)
                if cur_lod() < 2:
                    p.box((0, top + .07 - .006 * (i % 2), .19), (ww, .16, .66), STONE_L, m=f, ch=.04, keep=True)
    # needle of the dial (moving part): rests in its socket, the star just looks out
    rv = m.reveal((0, .95, 0))
    n4 = trs((0, 0, 0), (0, 45, 0))
    rv.add(K.geo_lathe([(.34, -1.75), (.13, .92), (0, 1.12)], 4), BRONZE, n4, 1, None, True)
    for y, q in ((-1.55, .4), (-.75, .32), (.05, .25)):
        rv.add(K.geo_lathe([(q, y), (q + .03, y + .04), (q - .01, y + .16)], 4), BRONZE_D, n4, 1, None, True)
    star(rv, trs((0, 1.42, 0)), .42, 8, .1, BRONZE, keep=True)
    rv.torus((0, 1.42, 0), (0, 0, 1), .5, .04, PATINA, 18, 4, keep=True)
    rv.lathe([(.1, -.12), (.1, .12)], AMBER, (0, 1.42, 0), 8, axis=(0, 0, 1), keep=True)
    for y in (-1.2, -.4):
        for k in range(4):
            star(rv, trs((0, 0, 0), (0, 90 * k, 0)) @ trs((0, y, .23 - (y + 1.2) * .045 + .02)), .13, 4, .04, AMBER, .4, True, False)
    # decay
    if cur_lod() == 0:
        for q, yaw in ((polar(4.55, 52, .5), 35), (polar(4.4, 78, .48), 110), (polar(4.5, 100, .48), 70)):
            p.add(K.geo_lathe([(.27, -.55), (.3, -.51), (.27, .5), (.24, .55)], 8), STONE_L, trs(q, (90, yaw, 0)), 1, None, True)
    K.rubble(p, tuple(polar(4.7, 118, .16)), (.72, .62), 9, .48, seed=4)
    K.sand_drift(p, tuple(polar(4.7, 330, .12)), (1.6, .3, 1.2), 2)
    K.vines(Grown(p), fr[8][0] @ trs((0, 0, .59)), -1.0, .9, 1.7, 1.4, 1.2, .05, 5, leaf=.28)
    K.vines(Grown(p), out_frame(rp * math.cos(math.radians(22.5)) + .3, 225), -1.4, .6, hp + .5, 1.5, 1.0, .1, 6, leaf=.3)
    for a in (200, 158, 28):
        K.moss_pad(p, tuple(polar(4.0, a, .2 if cur_lod() == 0 else .15)), (.8, .09, .6), a)
    # collision
    m.col().add(K.geo_prism(outline_ngon(5.8, N), -3, .18), STONE, frame((0, 0, 0), (1, 0, 0), (0, 0, 1), (0, 1, 0)))
    m.col().add(K.geo_lathe([(2.72, .1), (2.72, .56), (2.25, .6), (2.25, .92)], 16), STONE)
    c = m.col()
    for k, a in enumerate(angs):
        t = broken.get(k, hp)
        c.add(K.geo_box(), STONE, trs(polar(rp, a, .18 + t / 2), (0, a, 0), (.6, t, .6)))
    e = None
    for i in range(5, 12):
        f, w = fr[i]
        t = {5: .95, 11: 1.35}.get(i, 1.8)
        b = m.col() if i == 8 else (e := e or m.col())
        b.add(K.geo_box(), STONE, f @ trs((0, t / 2 + .05, .19), (0, 0, 0), (w + .1, t, .46)))


# ------------------------------------------------------------------ archive
def vault_roof(p, x0, x1, zm, hz, y, rise, bands, cols, skip, seed=0):
    """Tiled barrel vault along x: `bands` flat strips over the half ellipse, skip(u, t) with u along x and t 0..1 from the
    front eaves over the crown to the back."""
    pt = lambda t, g=0.0: ((rise + g) * math.sin(math.pi * t) + y, zm + (hz + g) * math.cos(math.pi * t))
    bands = (bands, bands, 6)[cur_lod()]
    ro = K.rng("vault", seed)
    for b in range(bands):
        t0, t1 = b / bands, (b + 1) / bands
        front = (t0 + t1) / 2 < .5
        ta, tb = (t0, t1) if front else (t1, t0)          # tiles overlap downhill on both sides
        s_ = 1 if front else -1
        n = (cols, cols // 2, 3)[cur_lod()]
        off = .5 / n if b % 2 and cur_lod() == 0 else 0
        us = [0] + [(k + 1) / n - off for k in range(n)] + ([1] if off else [])
        for u0, u1 in zip(us, us[1:]):
            tn, col = ro.uniform(.86, 1.1), TILE_D if ro.random() < .2 else TILE
            if u1 - u0 < 1e-3 or skip((u0 + u1) / 2, (t0 + t1) / 2):
                continue
            xa, xb = (x0 + (x1 - x0) * u for u in (u0, u1))
            if cur_lod():                                # ends of two bands that lap over each other not in one plane
                xa, xb = xa + (.006 * (b % 2) if u0 <= 0 else 0), xb - (.006 * (b % 2) if u1 >= 1 else 0)
            if s_ < 0:
                xa, xb = xb, xa
            g = (.012 + .005 * (b % 3)) * s_ if cur_lod() == 0 else 0
            (ya, za), (yb, zb) = pt(ta, .1 + ro.uniform(0, .05)), pt(tb, .03)
            (yc, zc), (yd, zd) = pt(ta, -.03), pt(tb, -.05)
            if abs(tb - .5) < .01:                       # joint along the crown
                zb, zd = zb + s_ * .005, zd + s_ * .005
            elif ta * s_ > 0:                            # lap below the next band
                dy, dz = yb - ya, zb - za
                yb, zb = yb + dy * .12, zb + dz * .12
            v = [(xa + g, ya, za), (xb - g, ya, za), (xb - g, yb, zb), (xa + g, yb, zb), (xa + g, yc, zc), (xb - g, yc, zc), (xb - g, yd, zd), (xa + g, yd, zd)]
            p.add((v, [(0, 1, 2, 3), (4, 5, 1, 0), (7, 6, 5, 4), (5, 6, 2, 1), (6, 7, 3, 2), (7, 4, 0, 3)]), [col, col, WOOD_D, col, col, col], None, tn,
                  [.2, .9, 0, .5, .5, .5], True)


@model("High_Archive", size=(12, 9), height=9, bury=4.5, reveal=("turn", 78), interior=[(0, 2.8, -.75, 9.4, 5.2, 5.6)], budget=13200)
def archive(m):
    """Archive of the star books: long hall under a tiled barrel vault with buttresses, projecting front with a stepped gate and
    the great round star window. The window disc hangs on a vertical axle and swings open."""
    p, hx, zb, zf, h = m.main, 5.35, -4.0, 2.75, 4.7
    ol = rect_at(-hx, hx, zb, zf)
    zm, hz = (zb + zf) / 2, (zf - zb) / 2
    rise = 3.0
    bay = rect_at(-2.05, 2.05, zf - .3, zf + 1.0)
    zy = zf + 1.0
    door = Opening(0, .16, 1.9, 2.8, .66)
    hole = Opening(0, .16, 2.34, 3.02, .76)
    eye = Round(0, 5.2, 1.08)
    win = lambda x: Opening(x, 1.3, .95, 1.5, .3)
    K.foundation(p, ol, .11, grow=.16, seed=1)
    K.foundation(p, rect_at(-2.05, 2.05, zf, zy), .1, grow=.16, seed=2)
    top_b = lambda x: 9 if x < 1.2 else 3.2 + (5.3 - x) * .28
    fr = K.walls(p, ol, 0, h, {FRONT: [Opening(0, 0, 3.6, 4.7, .01), win(-3.6), win(3.6)], BACK: [win(-2.6)]}, {BACK: top_b}, .6, seed=111, course=.78, block=1.8,
                 back_color="plaster")
    # projecting front
    fb = edges_of(bay)
    F = fb[FRONT][0]
    K.masonry(p, F, -2.05, 2.05, 0, 6.6, .6, [hole, eye], seed=121, course=.62, block=1.25, back_color="plaster")
    for i in (LEFT, RIGHT):
        K.masonry(p, fb[i][0], -.65, .65, 0, 6.6, .5, seed=122 + i, course=.7, block=1.3, back_color="plaster")
    for s_ in (-1, 1):                                   # cheeks and flat roof between front and vault
        p.box((s_ * 1.79, 5.65, zf - .85), (.5, 1.9, 1.5), STONE, keep=True)
    p.box((0, 6.7, zf - .45), (4.0, .22, 2.2), STONE_D, keep=True)
    K.quoins(p, bay, 0, 6.54, (.74, .42), .66, seed=3, tops=[99, 99, -1, -1])
    K.gate_frame(p, F, door, .42, .22, .6, rings=2, seed=9, sill=False)
    ring_frame(p, F, 0, 5.2, 1.12, .28, -.5, .2, 16, seed=2)         # wide enough for the disc to turn
    if cur_lod() == 0:                                   # closes the steps of the wall behind the ring
        for s_ in (-1, 1):
            p.box((s_ * .92, 6.415, -.27), (.76, .39, .07), STONE_D, m=F, keep=True)
    # stepped crown of the front
    for k, (w, y0, y1) in enumerate(((4.5, 6.6, 6.88), (3.3, 6.88, 7.45), (2.1, 7.45, 8.0), (1.0, 8.0, 8.4))):
        p.box((0, (y0 + y1) / 2, zy - .32), (w, y1 - y0, .78 if k == 0 else .62), STONE_L if k % 2 == 0 else STONE, ch=.06, keep=True)
    star_finial(p, (0, 8.35, zy - .32), .36, 0, .1)
    sign(p, F @ trs((0, 7.42, 0)), "lyre", .3)
    K.moulding(p, ol, .14, scale=.9, seed=4, skip=lambda i, x: i == 0 and abs(x) < 2.2)
    K.moulding(p, bay, .14, scale=.8, seed=5, skip=lambda i, x: i == BACK or (i == 0 and abs(x) < 1.8))
    cornice(p, ol, h - .34, 1.0, 6, skip=lambda i, x: (i == 0 and abs(x) < 2.2) or (i == BACK and x > .8))
    for i, o in ((FRONT, win(-3.6)), (FRONT, win(3.6)), (BACK, win(-2.6))):
        if cur_lod() < 2:
            K.window(p, fr[i][0], o, dark=False, seed=int(o.x))
    lost = lambda i, x: (i == 0 and abs(x) < 2.1) or (i == BACK and x > .9)
    K.water_ring(m, ol, 3.28, waves=(LEFT, RIGHT), skip=lost, spacing=.3)
    # end walls under the vault
    for i in (LEFT, RIGHT):
        def clip(ya, yb):
            t = min(1, (yb - h + (.06, .06, .2)[cur_lod()]) / rise)      # LOD 2: the vault has few bands, the steps stay below
            q = (hz, hz, hz - .1)[cur_lod()] * math.sqrt(max(0, 1 - t * t))
            return -q, q
        side = lambda x, y, i=i: i == LEFT and y > h + 1.2 and x < -.2       # broken towards the back left
        K.masonry(p, fr[i][0], -hz, hz, h, h + rise - .05, .5, [Opening(0, h + .5, .8, 1.2, .25)], None, seed=131 + i, course=.6, block=1.3, clip=clip,
                  skip=side if i == LEFT else None, back_color="plaster")
    # vault: tiles, ribs, hole at the back left
    gone = lambda u, t: ((u - .2) / .2) ** 2 + ((t - .82) / .2) ** 2 < 1 or (.7 < u < .78 and .3 < t < .42) or (abs(u - .5) < .15 and t < .2) or (u < .1 and t > .65)
    vault_roof(p, -hx - .28, hx + .28, zm, hz + .2, h + .05, rise, 10, 8, gone, 3)
    if cur_lod() < 2:
        arc = lambda x, g, k0, k1, n: [(x, h + .02 + (rise + g) * math.sin(math.pi * (k0 + (k1 - k0) * k / n)), zm + (hz + g) * math.cos(math.pi * (k0 + (k1 - k0) * k / n)))
                                       for k in range(n + 1)]
        for x in (-4.3, -3.2, -2.45, -.4, 2.6):
            p.sweep(arc(x, -.08, .02, .98, 10), [(-.1, -.1), (.1, -.1), (.1, .1), (-.1, .1)], WOOD, up=(1, 0, 0), keep=x < -1)
        p.beam((-hx, h + rise - .25, zm), (hx, h + rise - .25, zm), .2, .24, WOOD_D, keep=True)
        for t in (.72, .86):
            y, z = h + (rise - .1) * math.sin(math.pi * t), zm + (hz - .1) * math.cos(math.pi * t)
            p.beam((-hx, y, z), (-1, y, z), .12, .14, WOOD, keep=True)
    k = (6, 3, 1)[cur_lod()]
    for j in range(k):
        a, b = -hx - .3 + (2 * hx + .6) * j / k, -hx - .3 + (2 * hx + .6) * (j + 1) / k
        p.beam((a + .01, h + rise + .16, zm), (b - .01, h + rise + .16, zm), .46, .2, TILE_D, keep=True)
    # buttresses with star caps
    for i, xs in ((FRONT, (-5.0, 5.0)), (BACK, (-4.9, -1.6, 1.0, 4.9))):
        for x in xs:
            f = fr[i][0] @ trs((x if i == FRONT else -x, 0, 0))
            short = i == BACK and x == -4.9
            p.prism([(0, -3.05), (.62, -3.05), (.62, 1.9 if not short else 1.2), (.0, 2.75 if not short else 1.7)], -.32, .32, STONE_L if not short else STONE,
                    f @ frame((0, 0, -.03), (0, 0, 1), (0, 1, 0), (-1, 0, 0)), .05, keep=True)
    # star window: disc on a vertical axle
    piv = (0, 5.2, zy - .22)
    rv = m.reveal(piv)
    W = trs(piv)
    rv.lathe([(1.02, -.06), (1.02, .06)], "glass", (0, 0, 0), 24, m=W, axis=(0, 0, 1), keep=True)
    rv.torus((0, 0, 0), (0, 0, 1), .98, .1, BRONZE, 24, 5, m=W, keep=True)
    rv.torus((0, 0, 0), (0, 0, 1), .5, .06, BRONZE_D, 18, 4, m=W, keep=True)
    star(rv, W, .92, 8, .16, BRONZE)
    rv.lathe([(.17, -.2), (.17, .2)], AMBER, (0, 0, 0), 10, m=W, axis=(0, 0, 1), keep=True)
    for j in range(8):
        a = math.pi / 8 + j * math.pi / 4
        star(rv, W @ trs((.74 * math.sin(a), .74 * math.cos(a), 0)), .12, 4, .1, AMBER, .4, True)
    for y in (4.12, 6.03):                               # axle: ends in the ring, does not run through the star
        rv.rod((0, y, piv[2]), (0, y + .25, piv[2]), .05, BRONZE_D, 6)
    for y0, y1 in ((4.0, 4.114), (6.286, 6.4)):          # its bearings in the ring
        p.rod((0, y0, piv[2]), (0, y1, piv[2]), .085, BRONZE_D, 8)
    # hall: shelves, reading table, ladder
    if cur_lod() < 2:
        K.floor_slabs(p, -hx + .6, hx - .6, zb + .6, zf - .6, .16, 1.7, seed=3)
        K.floor_slabs(p, -1.5, 1.5, zf - .6, zy, .17, 1.2, seed=4)
        for x, s_ in ((-3.5, 1), (-1.1, 2), (1.3, 3), (3.7, 4)):
            if s_ == 1 and cur_lod() == 0:               # toppled shelf below the breach
                scroll_rack(p, trs((x, .42, zb + 1.5), (62, 180, 6)) @ trs((0, 0, 0), (0, 180, 0)), 1.7, 2.1, .42, 3, 3, s_)
                continue
            scroll_rack(p, wall_frame((x, .16, zb + .62), (0, 0, 1)), 1.9, 2.9 if s_ != 3 else 2.4, .45, 4, 4, s_)
        p.box((2.6, .92, .2), (2.6, .12, 1.1), WOOD, (0, 6, 0))
        for x in (1.6, 3.6):
            p.box((x, .5, .2), (.14, .76, .9), WOOD_D, (0, 6, 0))
        p.lathe([(.22, 0), (.07, .08), (.05, .5)], BRONZE_D, (3.3, .98, .2), 7)
        if cur_lod() == 0:
            armillary(p, (3.3, 1.72, .15), .3, thick=.025, n=12)
        p.rod((2.0, 1.03, .0), (2.5, 1.03, .35), .06, "plaster", 5, keep=True)
        p.rod((1.8, 1.03, .35), (2.3, 1.03, .5), .05, "cloth", 5, keep=True)
    # decay
    K.rubble(p, (-3.4, .12, -2.6), (1.43, .85), 13, .6, seed=5)
    K.roots(p, fr[BACK][0], 2.7, 3.7, 3.5, .16, 4, 7, spread=1.1)
    K.vines(Grown(p), fr[RIGHT][0], -1.8, .6, 4.5, 2.6, 1.0, .25, 6, leaf=.36)
    K.vines(Grown(p), F, 1.1, 2.0, 6.6, 3.0, 1.2, .2, 7, leaf=.32)
    K.moss_edge(p, fr[FRONT][0], -5.0, -2.4, h + .1, .05, .6, .25, seed=3)
    K.moss_edge(p, fr[FRONT][0], 2.6, 5.0, h + .1, .05, .5, .25, seed=4)
    # collision
    m.col_box((0, -1.42, zm), (11.0, 3.16, 7.1))
    for f_, x0, x1 in ((fr[BACK][0], -hx, hx), (fr[LEFT][0], -hz, hz), (fr[RIGHT][0], -hz, hz)):
        m.col().add(K.geo_box(), STONE, f_ @ trs((0, h / 2, -.3), (0, 0, 0), (x1 - x0, h, .6)))
    for s_ in (-1, 1):
        m.col_box((s_ * (hx + 1.8) / 2, h / 2, zf - .3), (hx - 1.8, h, .6))
    c = m.col()
    m.col_box((0, -1.42, zf + .55), (4.3, 3.16, 1.2), into=c)
    for s_ in (-1, 1):
        m.col_box((s_ * 1.5, 3.3, zy - .3), (1.1, 6.6, .6), into=c)
        m.col_box((s_ * 1.8, 3.3, zy - .65), (.5, 6.6, 1.3), into=c)
    m.col_box((0, 3.55, zy - .3), (1.9, 1.15, .6), into=c)
    m.col_box((0, 7.0, zy - .3), (3.2, 1.6, .6), into=c)
    c = m.col()                                          # shell of the vault
    arc = [[(zm + (hz + g) * math.cos(math.pi * k / 8), h + (rise + g) * math.sin(math.pi * k / 8)) for k in range(9)] for g in (.25, -.05)]
    for k in range(8):
        c.add(K.geo_prism([arc[0][k], arc[0][k + 1], arc[1][k + 1], arc[1][k]], -hx - .2, hx + .2), STONE, frame((0, 0, 0), (0, 0, 1), (0, 1, 0), (-1, 0, 0)))


# ------------------------------------------------------------------ gate
@model("High_Gate", size=(10, 4), height=10, bury=5.0, reveal=("turn", 82))
def gate(m):
    """Gate of the high town: two battered pylons, round arch with the great star above it; the left bronze leaf still hangs on its
    hinge and swings open, the right one lies broken against the pylon."""
    p = m.main
    x0, x1, hz = 2.05, 4.55, 1.55
    hl, hr = 7.2, 5.6                                   # left (+x is right seen from behind): whole, broken
    span, spring, rise = 3.96, 2.9, 2.05                # the arch stands proud of the corner stones it springs from
    lean = K.taper(.012)
    K.foundation(p, outline_rect(x1 + .1, hz + .1), .1, grow=.16, seed=1)
    pyl = {-1: rect_at(-x1, -x0, -hz, hz), 1: rect_at(x0, x1, -hz, hz)}
    # pylons
    for s_, ol in pyl.items():
        top = hl if s_ < 0 else 6.9
        lk = K.taper(.022, 0, s_ * (x0 + x1) / 2)
        crumble = {i: K.ruin_top(-1.6, 1.6, 6.6, 4.9, 140 + i, 4) for i in range(4)} if s_ > 0 else None
        with p.warp(lk):
            fr = K.walls(p, ol, 0, top, None, crumble, .7, seed=141 + s_, course=.68, block=1.35)
            ends = [5.6, 5.1, 6.0, 5.4] if s_ > 0 else [top] * 4
            K.quoins(p, ol, -.04, top, (.85, .5), .68, seed=4 + 5 * s_, tops=[min(e, spring) if (i in (0, 3)) == (s_ > 0) else e for i, e in enumerate(ends)])
            rows, ro = max(1, int(round(top / .68))), K.rng("quoins above the arch", s_)
            for i in (0, 3) if s_ > 0 else (1, 2):       # above the springing the corner stones end before the arch
                (x, z), d = ol[i], 1 if ol[i][1] > 0 else -1
                for k in range(rows):
                    a, b = top * k / rows, top * (k + 1) / rows
                    if spring < (a + b) / 2 < ends[i] if cur_lod() == 0 else k == 0:
                        a, b = (a + .025, b - .025) if cur_lod() == 0 else (spring - .1, ends[i] + .01)
                        w, j = ((.85, .5)[k % 2], .09 * ro.uniform(.7, 1.2)) if cur_lod() == 0 else (.67, .1)
                        p.box((x + s_ * (w / 2 - j), (a + b) / 2, z - d * (.13 - j / 2)), (w, b - a, .26 + j), STONE_L if ro.random() < .7 else STONE, tint=ro.uniform(.9, 1.08), keep=True)
            K.moulding(p, ol, .1, scale=1.1, seed=5, piece=2.6, skip=lambda i, x: s_ < 0 and i == RIGHT)
            if s_ < 0:
                # flat plinth where the leaf swings past the pylon
                K.moulding(p, ol, .1, scale=1.1, seed=5, piece=2.6, profile=[(0, 0), (.028, 0), (.028, .42), (0, .42)], skip=lambda i, x: i != RIGHT)
                K.moulding(p, ol, top - .25, scale=1.2, seed=6)
            f = fr[FRONT][0]
            star_disc(p, f @ trs((0, 2.55, .04)), .68, keep=True)
            sign(p, fr[BACK][0] @ trs((0, 2.6, .05)), "lyre" if s_ < 0 else "ship", .75)
            sign(p, fr[LEFT if s_ < 0 else RIGHT][0] @ trs((0, 2.6, .05)), "crown" if s_ < 0 else "wave", .85)
            if s_ > 0:
                K.roots(p, fr[RIGHT][0], .2, 5.3, 4.8, .17, 4, 9, spread=1.0, z=.06)
                p.plate(rect_at(x0 + .3, x1 - .3, -hz + .3, hz - .3), 4.6, 4.8, STONE_D, keep=True)
            else:
                K.vines(Grown(p), fr[LEFT][0], -1.3, 1.2, top - .1, 3.2, 1.0, .3, 6, leaf=.34)
                K.vines(Grown(p), f, -1.1, .1, top - .1, 1.9, 1.1, .3, 7, leaf=.34)
        K.water_ring(m, ol, 3.95, warp=lk, waves=(FRONT, BACK), amp=.08, skip=lambda i, x, s_=s_: i == (RIGHT if s_ < 0 else LEFT))
    # bronze cupola with a star on the whole pylon
    cx = -(x0 + x1) / 2
    sc = 1 - .022 * hl
    p.plate([(cx + x, z) for x, z in outline_rect(1.25 * sc, hz * sc, .3)], hl, hl + .45, STONE_L, .05, keep=True)
    K.dome(p, 1.05, hl + .45, 1.0, 16, 3, BRONZE, 0, pos=(cx, 0), thick=.06)
    dome_ribs(p, 1.05, hl + .45, 1.0, 3, (cx, 0))
    star_finial(p, (cx, hl + 1.42, 0), .34, 0, .22, .1)
    # arch and attic
    A = wall_frame((0, 0, 1.0), (0, 0, 1))
    A2 = wall_frame((0, 0, -1.0), (0, 0, -1))
    for f, seed in ((A, 2), (A2, 3)):
        if cur_lod() == 1:                               # one closed band and the keystone
            q = [[((span / 2 + g) * math.cos(math.pi * k / 13), spring + (rise + g) * math.sin(math.pi * k / 13)) for k in range(14)] for g in (0, .55)]
            v = [(*c, z) for a, b in zip(*q) for c, z in ((a, -.55), (b, -.55), (b, .22), (a, .22))]
            p.add((v, [(0, 1, 2, 3), (55, 54, 53, 52)] + [(i + s_, i + 4 + s_, i + 4 + (s_ + 1) % 4, i + (s_ + 1) % 4) for i in range(0, 52, 4) for s_ in range(4)]),
                  STONE_L, f, 1.0, None, True)
            p.prism([(-.24, spring + rise + .01), (.24, spring + rise + .01), (.3, spring + rise + .68), (-.3, spring + rise + .68)], -.5, .3, STONE_L, f, keep=True)
        else:
            K.arch(p, f, span, spring, rise, .55, -.55, .22, 13, seed=seed)
    if cur_lod() < 2:                                    # barrel between the two rings
        n = 13                                           # like the stones, a little behind their inner edge
        for k in range(n):
            a, b = math.pi * k / n, math.pi * (k + 1) / n
            q = [((span / 2 + .025) * math.cos(w), spring + .035 + (rise - .005) * math.sin(w)) for w in (a, b)]
            p.sheet((q[0][0], q[0][1], -.5), (q[0][0], q[0][1], .5), (q[1][0], q[1][1], .5), (q[1][0], q[1][1], -.5), STONE_D, .06)
    op = K.arch_opening(4.6, spring, rise + .25)
    crown = lambda x: 9 if x < .95 else 6.75 - (x - .95) * .75
    K.masonry(p, A, -x0 - .25, x0 + .25, spring, 6.9, 1.97, [op], crown, back="stones", seed=151, course=.6, block=1.25)
    cornice(p, rect_at(-x0 - .1, x0, -1.0, 1.0), 6.65, .9, 7, skip=lambda i, x: i in (1, 3) or (x if i == 0 else -x) > .7)
    # great star on the attic
    p.box((-.35, 7.2, 0), (1.9, .62, 1.0), STONE_L, ch=.06, keep=True)
    p.box((-.35, 7.6, 0), (1.3, .3, .8), STONE, ch=.05, keep=True)
    S = trs((-.35, 8.85, 0))
    star(p, S, 1.05, 8, .2, BRONZE, keep=True)
    p.torus((0, 0, 0), (0, 0, 1), .84, .07, BRONZE_D, 20, 5, m=S, keep=True)
    p.lathe([(.2, -.24), (.2, .24)], AMBER, (0, 0, 0), 10, m=S, axis=(0, 0, 1), keep=True)
    p.beam((-.35, 7.6, 0), (-.35, 8.1, 0), .24, .2, BRONZE_D, keep=True)
    # paving and threshold
    K.floor_slabs(p, -x0 - .05, x0 + .05, -hz, hz, .15, 1.2, seed=6)
    # fixed fan light in the arch: the leaves end below it, otherwise they could not turn under the barrel
    p.beam((-x0 - .15, 2.98, .1), (x0 + .15, 2.98, .1), .2, .2, BRONZE, keep=True)
    if cur_lod() < 2:
        for a, q in ((22, 1), (45, 1), (68, 1), (90, 1), (112, .62), (135, .38), (158, 1)):
            w = math.radians(180 - a)
            e = (span / 2 * math.cos(w) * q, spring + (rise + .04) * math.sin(w) * q, .1)
            p.beam((.45 * math.cos(w), spring + .45 * math.sin(w), .1), e, .08, .08, BRONZE_D, keep=True)
        half = [(.45 * math.cos(math.pi * k / 6), 3.06 + .45 * math.sin(math.pi * k / 6)) for k in range(7)]
        p.prism(half, .03, .17, BRONZE, keep=True)

    # leaves; the left one is the moving part, hinge at its outer edge
    def leaf(part, M, w=1.86, hh=2.62):
        part.prism([(0, 0), (w, 0), (w, hh), (0, hh)], -.09, .09, BRONZE_D, M, .02, .02, keep=True)
        for z in (-.1, .1):
            for y in (.14, 1.32, 2.5):
                part.box((w / 2, y, z), (w - .04, .17, .07), BRONZE, m=M)
            for x in (.1, w - .1):
                part.box((x, 1.32, z * .95), (.15, 2.2, .07), BRONZE, m=M)
            star(part, M @ trs((w * .5, 1.92, z), (0, 0 if z > 0 else 180, 0)), .5, 8, .1, BRONZE, two=False)
            star(part, M @ trs((w * .5, .74, z), (0, 0 if z > 0 else 180, 0)), .3, 4, .07, BRONZE, two=False)
    piv = (-x0 + .18, .2, .1)
    rv = m.reveal(piv)
    leaf(rv, trs(piv))
    for y in (.5, 2.2):
        rv.rod((piv[0], y, piv[2]), (piv[0], y + .3, piv[2]), .13, BRONZE, 8)
    if cur_lod() < 2:                                    # fallen leaf leaning against the right pylon
        leaf(p, trs((x0 - .41, .14, -hz + .25), (0, -90, 0)) @ trs((0, 0, 0), (-5, 0, 0))) if cur_lod() == 0 else \
            p.box((x0 - .3, 1.44, -.4), (.2, 2.6, 1.86), BRONZE_D, (0, 0, -5), keep=True)
    # decay
    K.rubble(p, (3.3, 4.75, .2) if cur_lod() != 1 else (3.3, 4.6, .2), (.8, .8), 7, .5, seed=5, sediment=False)
    K.rubble(p, (1.55, .12, 1.15), (.4, .4), 4, .36, seed=6, sediment=False)
    K.vines(Grown(p), A, -1.6, .8, 6.75, 1.5, 1.0, .25, 8, leaf=.32)
    K.moss_edge(p, A, -1.8, .7, 7.0, -.2, .6, .25, seed=6)
    # collision
    m.col_box((0, -1.45, 0), (9.6, 3.15, 3.6))
    m.col_box((-(x0 + x1) / 2, hl / 2, 0), (x1 - x0 - .1, hl, 2 * hz - .1))
    m.col_box(((x0 + x1) / 2, 2.7, 0), (x1 - x0 - .1, 5.4, 2 * hz - .1))
    c = m.col()
    m.col_box((0, 5.95, 0), (2 * x0, 1.7, 2.0), into=c)
    d = m.col()
    for s_ in (-1, 1):
        d.add(K.geo_prism([(0, 0), (0, 1.25), (-1.25, 1.25)], -1.0, 1.0), STONE, trs((s_ * x0, 3.9, 0), (0, 0 if s_ > 0 else 180, 0)))
    m.col().add(K.geo_lathe([(1.2, hl), (1.2, hl + .5), (.7, hl + 1.3)], 8), STONE, trs((cx, 0, 0)))
