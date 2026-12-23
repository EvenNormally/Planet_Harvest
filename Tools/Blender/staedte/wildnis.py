"""Wilderness finds (Wildnis): six single ruins scattered through the jungle. Older and more overgrown than the cities:
strangler roots, creepers, moss, fallen drums and torn roofs.

Every function builds one model in Unity space (metres, y up, front +z, origin on the ground line); see KIT_READY.md.
The game derives the masonry from the collision bodies: solid parts are single boxes that fill their bounds, rooms stay
free, everything thin or slanted shares one last body. Reveals only rise along +y or turn about +y.
"""
import math

import st_kit as K
from st_kit import (BACK, BRONZE, BRONZE_D, COPPER, FRONT, LEAF, LEFT, MOSS, PATINA, RIGHT, ROOT, STONE, STONE_D, STONE_DEEP, STONE_L, TEAL,
                    WOOD, WOOD_D, Opening, Vector, cur_lod, edges_of, frame, model, noise, outline_ngon, outline_rect, rng,
                    ruin_top, trs)

DEEP = -3.05


# ------------------------------------------------------------------ helpers of this module
def _n(*v):
    return noise.noise(Vector(v))


def catmull(ctrl, step=0.45):
    """Smooth dense polyline through control points (coarser in the far LODs)."""
    step *= (1.0, 2.0, 4.5)[cur_lod()]
    c = [Vector(p) for p in ctrl]
    c = [c[0] * 2 - c[1]] + c + [c[-1] * 2 - c[-2]]
    out = []
    for i in range(1, len(c) - 2):
        a, b, d, e = c[i - 1:i + 3]
        k = max(1, int(round((d - b).length / step)))
        for j in range(k):
            t = j / k
            out.append(0.5 * ((2 * b) + (d - a) * t + (2 * a - 5 * b + 4 * d - e) * t * t + (3 * b - a - 3 * d + e) * t ** 3))
    return out + [c[-2]]


def limb(part, pts, r0, r1, seed=0, n=7, color=ROOT, tint=1.0, power=0.8, far=0.2):
    """Knobbly root or trunk through dense points, thinning from r0 to r1. In LOD2 only limbs of at least `far` stay."""
    lod = cur_lod()
    if lod == 2 and r0 < far or lod == 1 and r0 < 0.07:
        return
    n = max(4, n - 2 * lod) if lod else n
    pts = [Vector(p) for p in pts]
    pts = [p for i, p in enumerate(pts) if i == 0 or (p - pts[i - 1]).length > 0.03]
    if lod == 2 and len(pts) > 3:
        pts = pts[:-1:2] + pts[-1:]
    if len(pts) < 2:
        return
    dirs = [(pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(len(pts))]
    x = dirs[0].orthogonal().normalized()
    verts, faces, last = [], [], len(pts) - 1
    for i, (p, d) in enumerate(zip(pts, dirs)):
        x = (x - d * x.dot(d)).normalized()             # carried along, therefore never twists
        y = d.cross(x)
        r = (r0 + (r1 - r0) * (i / last) ** power) * (1 + 0.28 * _n(p.x * 1.3 + seed, p.y * 1.3, p.z * 1.3))
        for k in range(n):
            a = 2 * math.pi * k / n
            q = r * (1 + 0.22 * _n(k * 1.7, i * 0.35 + seed, seed * 0.7))
            verts.append(p + x * (math.cos(a) * q) + y * (math.sin(a) * q))
    for i in range(last):
        faces += [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for k in range(n)]
    faces += [tuple(range(n - 1, -1, -1)), tuple(range(last * n, last * n + n))]
    part.add((verts, faces), color, None, tint, None, True)


class Wrap:
    """Surface of a (warped) tower wall for roots: s = edge index + share along the edge, y = height."""

    def __init__(self, outline, warp=None):
        self.o, self.warp, self.n = [Vector((x, 0, z)) for x, z in outline], warp, len(outline)
        self.nr = [(self.o[(i + 1) % self.n] - self.o[i]).normalized().cross(Vector((0, 1, 0))) for i in range(self.n)]

    def at(self, s, y, off=0.0):
        s %= self.n
        i = int(s)
        a, b = self.o[i], self.o[(i + 1) % self.n]
        f, ln = s - i, (b - a).length
        nn = self.nr[i]
        for near, j in ((f * ln, i - 1), ((1 - f) * ln, (i + 1) % self.n)):
            if near < 0.3:
                bis = (self.nr[i] + self.nr[j]).normalized()
                bis /= max(0.5, bis.dot(nn))
                nn = nn.lerp(bis, 1 - near / 0.3)
        p = a.lerp(b, f)
        p.y = y
        return (self.warp(p) if self.warp else p) + nn * off

    def path(self, ctrl, off=0.1, seed=0, step=0.42, wild=0.12):
        """Points over the wall through controls (s, y); corners are always met exactly."""
        step *= (1.0, 2.0, 3.0)[cur_lod()]
        c = [Vector((s, y, 0)) for s, y in ctrl]
        c = [c[0] * 2 - c[1]] + c + [c[-1] * 2 - c[-2]]
        dense = []
        for i in range(1, len(c) - 2):
            a, b, d, e = c[i - 1:i + 3]
            k = max(1, int(round((self.at(d.x, d.y) - self.at(b.x, b.y)).length / step)))
            for j in range(k):
                t = j / k
                dense.append(0.5 * ((2 * b) + (d - a) * t + (2 * a - 5 * b + 4 * d - e) * t * t + (3 * b - a - 3 * d + e) * t ** 3))
        dense.append(c[-2])
        out = []
        for i, q in enumerate(dense):
            if i:
                p = dense[i - 1]
                lo, hi = sorted((p.x, q.x))
                cross = [k for k in range(math.ceil(lo + .04), math.floor(hi - .04) + 1)]
                for k in (cross if q.x > p.x else cross[::-1]):
                    t = (k - p.x) / (q.x - p.x)
                    out.append(self.at(k, p.y + (q.y - p.y) * t, off))
            w = wild if 0 < i < len(dense) - 1 else 0
            v = self.at(q.x, q.y + w * _n(q.y * .9, q.x * 2, seed + .5), off * (1 + .4 * _n(q.y, q.x * 3, seed)))
            out.append(v)
        return out


def creeper(part, W, ctrl, r0, r1, seed=0, off=None, shoots=3, color=ROOT, head=(), tail=(), n=7, lift=0.0):
    """Strangler root over a wall: main limb (head / tail = extra points before and after) and thinner side roots that
    leave it and run to the ground, `lift` further out than half their thickness (over dressed bands)."""
    ro = rng("creeper", seed)
    off = r0 * 0.45 if off is None else off
    mid = W.path(ctrl, off, seed)
    pts = (catmull(list(head) + [mid[0]])[:-1] if head else []) + mid + (catmull([mid[-1]] + list(tail))[1:] if tail else [])
    limb(part, pts, r0, r1, seed, n, color)
    for k in range(shoots):
        t = ro.uniform(0.12, 0.7)
        i = min(int(t * (len(ctrl) - 1)), len(ctrl) - 2)
        f = t * (len(ctrl) - 1) - i
        s, y = (ctrl[i][j] + (ctrl[i + 1][j] - ctrl[i][j]) * f for j in (0, 1))
        side = ro.choice((-1, 1)) * ro.uniform(.18, .4) * (4 / W.n if W.n > 4 else 1) ** .5
        end = max(-0.2, y - ro.uniform(1.8, 4.2))
        r = (r0 + (r1 - r0) * t) * ro.uniform(.38, .6)
        q = W.path([(s, y), (s + side * .75, y - (y - end) * .35), (s + side * .9, y - (y - end) * .7), (s + side * 1.25, end)], r * .5 + lift, seed + k, wild=.2)
        limb(part, q, r, r * .3, seed + 9 * k, 5, color if ro.random() < .6 else "root_dark", ro.uniform(.9, 1.1))


def clump(part, pos, r, seed=0, leaves=22, color=LEAF, squash=0.75, inner="leaf"):
    """Leafy bush: dark lump with folded leaves standing off all round."""
    lod = cur_lod()
    if lod == 2 and r < 0.6:
        return
    ro = rng("clump", seed, round(pos[0], 2), round(pos[2], 2))
    k = r * (.86 if lod == 0 else 1.0)          # reaches the feet of the leaves
    v, f = K.geo_lathe([(0, -.8), (.75, -.45), (1.0, .1), (.7, .7), (0, 1.0)], (7, 6, 5)[lod])
    v = [tuple(c * (1 + .3 * _n(a * 2 + seed, b * 2, d * 2)) for c in (a, b, d)) for a, b, d in v]
    part.add((v, f), inner, trs(pos, (0, ro.uniform(0, 360), 0), (k, k * squash, k)), 0.72 if lod == 0 else .9, None, True)
    if lod:
        return
    P, g = Vector(pos), math.pi * (3 - math.sqrt(5))
    for i in range(leaves):
        y = 1 - (i + .5) / leaves * 1.55
        q = math.sqrt(max(0, 1 - y * y))
        a = i * g + ro.uniform(-.3, .3)
        d = Vector((math.cos(a) * q, y, math.sin(a) * q))
        side = d.cross(Vector((0, 1, 0))).normalized()
        out = (d + Vector((0, .15, 0))).normalized()
        tip = (out * .75 + Vector((0, -.55, 0))).normalized()
        z = side.cross(tip).normalized()
        z = z if z.dot(out) > 0 else -z
        M = frame(P + Vector((d.x * r * .72, d.y * r * .72 * squash, d.z * r * .72)), tip.cross(z), tip, z)
        s = r * ro.uniform(.55, .85)
        w = s * .3
        foot = M.inverted() @ (P + Vector((d.x, d.y * squash, d.z)) * r * .42)      # rooted in the lump, also where it is thin
        lf = [tuple(foot), (w, s * .45, 0), (0, s, 0), (-w, s * .45, 0), (0, s * .5, s * .16)]
        part.add((lf, [(4, 0, 1), (4, 1, 2), (4, 2, 3), (4, 3, 0), (3, 2, 1, 0)]), color if ro.random() < .75 else MOSS, M, ro.uniform(.82, 1.18), None, True)


def vines(part, m, x0, x1, y, length, density, z, seed, leaf, grip):
    """K.vines for intact walls and ledges: every tendril grows out of the stone `grip` below y and bends down at once."""
    lod = cur_lod()
    if lod == 2:
        return
    ro = rng("vines", seed, round(x0, 2), round(y, 2))
    n = max(1, int(round((x1 - x0) * 2.2 * density)))
    for k in range(n):
        x, ln = x0 + (x1 - x0) * (k + .15 + .7 * ro.random()) / n, length * ro.uniform(0.3, 1.0)
        steps = max(2, int(ln / (leaf * 0.8)))
        px, pts, zk = x, [], z + .03 * (k % 3)                  # neighbours never hang in one plane
        for s in range(steps + 1):
            pts.append(Vector((px, y + 0.08 - ln * s / steps, zk + ro.uniform(0, 0.05))))
            px += ro.uniform(-0.09, 0.09)
        for s in range(1, steps, 2):                             # every second leaf sits on the straight piece of the stem
            pts[s] = (pts[s - 1] + pts[s + 1]) / 2
        root = Vector((x, y - grip, -.1))
        if lod:                                                  # a garland of long leaves, each starts in the tip of the last
            knots = [root] + [q + Vector((.1 if j % 2 else -.1, 0, 0)) for j, q in enumerate(pts[1::3])]
            for q, q2 in zip(knots, knots[1:]):
                d = q2 - q
                side = Vector((-d.y, d.x, 0)).normalized() * leaf * ro.uniform(.45, .7)
                back = side.cross(d).normalized() * .025
                back = back if back.z > 0 else -back
                part.add(([q, q + d * .5 + side - back, q2 + d.normalized() * .06, q + d * .5 - side - back], [(0, 2, 1), (0, 3, 2), (0, 1, 3), (2, 3, 1)]),
                         LEAF if ro.random() < .8 else MOSS, m, ro.uniform(.82, 1.15), None, True)
            continue
        stem = [root] + [q - Vector((0, 0, .012)) for q in pts[::2] + ([pts[-1]] if len(pts) % 2 == 0 else [])]
        part.sweep(stem, K.circle(1.0, 3), "root_dark", up=(1, 0, 0), scales=[(.022 - .01 * i / (len(stem) - 1),) * 2 for i in range(len(stem))], m=m, keep=True)      # never twists
        for s, p in enumerate(pts):
            sz = leaf * (1.1 - 0.5 * s / steps) * ro.uniform(0.8, 1.25)
            a = ro.uniform(0.35, 1.0) * (1 if s % 2 else -1)
            K._leaf(part, m, p, (math.sin(a), -math.cos(a), 0.12), (math.cos(a), math.sin(a), 0), sz, LEAF if ro.random() < .8 else MOSS, ro.uniform(.82, 1.15))


def hang(part, m, x0, x1, y, length, density=1.0, leaf=0.3, seed=0, z=0.1, grip=.12):
    vines(part, m, x0, x1, y, length, density, z, seed, leaf, grip)


def column(part, pos, h, r, n, broken=False, **kw):
    """K.column with a collar whose rims are sunk into the shaft."""
    K.column(part, pos, h, r, n, collar=False, broken=broken, **kw)
    if not broken:
        top = h - r * 1.3
        part.lathe([(r * .75, top - .25), (r * 1.13, top - .2), (r * 1.13, top - .06), (r * .75, top - .04)], BRONZE, pos, n)


def bar(part, m, x0, x1, y0, y1, z0, z1, color, t0=0.0, t1=0.0, gap=.01, ch=0.0, tint=1.0, keep=False):
    """Beam or coping stone along x of a wall frame, its ends cut to the mitre: t0, t1 = tangent of half the turn at a corner."""
    part.plate([(x0 - z0 * t0 + gap, z0), (x1 + z0 * t1 - gap, z0), (x1 + z1 * t1 - gap, z1), (x0 - z1 * t0 + gap, z1)], y0, y1, color, ch, tint, m, keep)


def fern(part, pos, r=0.7, seed=0, color=LEAF, leaves=8):
    K.broad_plant(part, pos, r, leaves, seed, color)


def shroom(part, pos, h, r, seed=0, color="cloth"):
    """Coral cap of the reference forest."""
    lod = cur_lod()
    if lod and (lod == 2 or math.hypot(2 * r, 2 * r, .16 * h + .42 * r) < .55):      # stem and cap come and go together
        return
    ro = rng("shroom", seed, round(pos[0], 2))
    M = trs(pos, (ro.uniform(-10, 10), ro.uniform(0, 90), ro.uniform(-10, 10)))
    part.lathe([(r * .3, -.12), (r * .17, h * .5), (r * .22, h * .92)], "plaster", n=6, m=M, keep=True)
    part.lathe([(r * .3, h * .86), (r, h * .84), (r * .92, h * .98), (r * .55, h + r * .32), (0, h + r * .42)], color, n=9, m=M, tint=ro.uniform(.92, 1.12), keep=True)


def shrooms(part, pos, n, h, r, spread=0.35, seed=0, color="cloth"):
    ro = rng("shrooms", seed)
    for k in range(n):
        a = 2 * math.pi * k / n + ro.random()
        q = 1.15 - .62 * k / max(1, n - 1) + ro.uniform(-.03, .03)      # one step lower each: the caps overlap, they never graze
        shroom(part, (pos[0] + math.cos(a) * spread * (k > 0), pos[1], pos[2] + math.sin(a) * spread * (k > 0)), h * q, r * q, seed + k, color)


def slab_deck(part, half, y, t, cells=6, cut=None, seed=0, color=STONE_L):
    """Square gallery floor of thick slabs (closed bodies, seen from below as well)."""
    lod = cur_lod()
    if lod == 2:
        cells, cut2 = 2, None
    else:
        cut2 = cut
    r, w = rng("deck", seed), 2 * half / cells
    for i in range(cells):
        for j in range(cells):
            x, z, tn = -half + w * (i + .5), -half + w * (j + .5), r.uniform(.9, 1.08)
            if cut2 and cut2(x, z):
                continue
            part.box((x, y - t / 2, z), (w - .02, t, w - .02), color if r.random() < .7 else STONE, tint=tn, keep=True)


def tower_cols(m, hx, h, door, thick, front=None):
    """Room of a square tower as five wall boxes (left, right, back, two door jambs); returns the shared rest body."""
    zf = hx - thick / 2
    m.col_box((-zf, h / 2, 0), (thick, h, 2 * hx))
    m.col_box((zf, h / 2, 0), (thick, h, 2 * hx))
    m.col_box((0, h / 2, -zf), (2 * hx, h, thick))
    a = door.w / 2
    for s in (-1, 1):
        m.col_box((s * (a + hx) / 2, h / 2, zf), (hx - a, h, thick))
    rest = m.col()
    t = door.y + door.h
    m.col_box((0, (t + h) / 2, zf), (door.w, h - t, thick), into=rest)
    return rest


def flight(m, rest, a, b, width, side, seed=0):
    """Inner stair flight from a to b (points on the walking line), carried by the wall; side = towards the wall."""
    p = m.main
    a, b, side = Vector(a), Vector(b), Vector(side)
    run = Vector((b.x - a.x, 0, b.z - a.z))
    d, ln, rise = run.normalized(), run.length, b.y - a.y
    n = max(1, int(round(rise / .245)))
    F = frame(a, d.cross(Vector((0, 1, 0))), (0, 1, 0), d)
    ro = rng("flight", seed)
    if cur_lod() == 0:
        for i in range(n):
            y1, z0, z1 = rise * (i + 1) / n, ln * i / n, ln * (i + 1) / n
            p.box((0, y1 - .19, (z0 + z1) / 2 + .02), (width - .02 * (i * 2 % 5), .38, z1 - z0 + .05), STONE_L if ro.random() < .6 else STONE, m=F, tint=ro.uniform(.9, 1.06), keep=True)
    elif cur_lod() == 1:
        p.add(K.geo_prism([(0, 0), (0, -.35), (ln, rise - .35), (ln, rise)], -width / 2, width / 2), STONE_L, F @ frame((0, 0, 0), (0, 0, 1), (0, 1, 0), (-1, 0, 0)), keep=True)
    rest.add(K.geo_prism([(0, 0), (0, -.3), (ln, rise - .3), (ln, rise)], -width / 2, width / 2), STONE, F @ frame((0, 0, 0), (0, 0, 1), (0, 1, 0), (-1, 0, 0)))


# ------------------------------------------------------------------ watchtower
@model("Wild_Watchtower", size=(6, 6), height=14, bury=6.6, reveal=("turn", 150), interior=[(0, 4.5, 0, 3.2, 8.4, 3.2)], moss=0.95, sediment=0.5, budget=13000)
def watchtower(m):
    p, hx, h, th, lod = m.main, 2.45, 8.7, 0.5, cur_lod()
    ol, base = outline_rect(hx, hx), outline_rect(2.72, 2.72)
    warp = K.taper(0.013)
    W = Wrap(ol, warp)
    door = Opening(0, 0.12, 1.65, 2.82, 0.55)
    slit = lambda x, y: Opening(x, y, 0.62, 1.4, 0.24)
    breach = lambda x, y: ((x - .55) / 1.05) ** 2 + ((y - 3.9) / 1.75) ** 2 < 1                      # right wall, shows the stair
    top_r = lambda x: 9 if x < .7 else 8.7 - (x - .7) * 1.25                                         # broken corner back right
    top_b = lambda x: 9 if x > -.9 else 8.7 - (-.9 - x) * 1.35
    K.foundation(p, base, 0.12, seed=11)
    with p.warp(warp):
        F = [f for f, _ in edges_of(ol)]
        for i, (ops, top, gap) in enumerate((([door, slit(0, 4.55)], None, None), ([], top_r, breach), ([slit(.4, 3.2)], top_b, None), ([slit(.3, 3.9)], None, None))):
            K.masonry(p, F[i], -hx, hx, 0, h, th, ops, top, seed=(357, 358, 362, 360)[i], skip=gap, course=.7, block=1.45, moss=.45)
        K.quoins(p, ol, -.12, h, seed=12, tops=[9, 9, 6.6, 9], h=.72)
        K.gate_frame(p, F[FRONT], door, seed=13, depth=.72, proud=.2)
        for f, o in ((FRONT, slit(0, 4.55)), (LEFT, slit(.3, 3.9)), (BACK, slit(.4, 3.2))):
            if lod < 2:
                K.gate_frame(p, F[f], o, .2, .1, .35, seed=f)
        K.moulding(p, ol, .12, scale=.95, seed=3, skip=lambda i, x: i == FRONT and abs(x) < 1.25)
        if lod < 2:
            K.moulding(p, ol, 5.72 + 1.75, scale=.7, seed=5, skip=lambda i, x: (i == RIGHT and x > 1.1) or (i == BACK and x < -1.1))
    K.water_ring(m, ol, 6.42, warp=warp, waves=(FRONT,), skip=lambda i, x: (i == RIGHT and x > 1.5) or (i == BACK and x < -1.5))
    # corbels and gallery
    half, dy = 2.62, 9.0
    for i, (f, w) in enumerate(edges_of(outline_rect(2.16, 2.16))):
        for x in (-1.72, -.6, .6, 1.72):
            if (i == RIGHT and x > 1) or (i == BACK and x < -1):
                continue
            p.prism([(0, 0), (.16, 0), (.46, .3), (.46, .52), (0, .52)], -.17, .17, STONE_L if abs(x) < 1 else STONE, f @ frame((x, dy - .76, -.02), (0, 0, 1), (0, 1, 0), (-1, 0, 0)), .03)
    gone = lambda x, z: (x > 1.0 and z < -1.0 and x - z > 2.7)
    hole = lambda x, z: -1.75 < x < -.85 and -.9 < z < 1.0
    slab_deck(p, half, dy, .24, 6, lambda x, z: gone(x, z) or hole(x, z), 7)
    # parapet: chamfered merlons on a low wall, open in the middle of the front for the spyglass
    ro = rng("wt-parapet")
    for i, (f, w) in enumerate(edges_of(outline_rect(half, half))):
        for k, x in enumerate((-1.62, 0, 1.62)):
            tn = ro.uniform(.92, 1.08)
            if (i == RIGHT and k == 2) or (i == BACK and k == 0) or (i == FRONT and k == 1):
                continue
            p.box((x, dy + .24, -.2), (1.5, .5, .34), STONE, m=f, ch=.04, tint=tn, keep=lod < 2)
            if k != 1:
                p.prism([(x - .5, dy + .48), (x + .5, dy + .48), (x + .34, dy + .92), (x - .34, dy + .92)], -.36, -.05, STONE_L, f, .035, tint=tn)
    # corner posts and roof, torn open over the fallen corner
    eave, c = 11.35, 2.28
    for x, z in ((-c, c), (c, c), (-c, -c)):
        p.box((x, (dy + eave) / 2, z), (.46, eave - dy, .46), STONE_L, ch=.06, keep=True)
        p.box((x, dy + .15, z), (.6, .34, .6), STONE, ch=.05)
        p.box((x, eave - .32, z), (.62, .2, .62), BRONZE, ch=.03)
    p.box((c, dy - .1, -c + .9), (.5, .5, .5), STONE, (8, 20, 4), ch=.06)
    for a, b in (((-c, c), (c, c)), ((-c, -c), (-c, c)), ((c, c), (c, -.7)), ((-c, -c), (.6, -c))):
        y, hh = (eave - .08, .3) if lod < 2 else (eave + .1, .5)      # far away there are no rafters: the beams carry the roof
        p.beam((a[0], y, a[1]), (b[0], y, b[1]), .3, hh, WOOD_D, ch=.03, keep=True)
    R, apex = 2.86, (0, 13.55, 0)
    corners = [(-R, eave, R), (R, eave, R), (R, eave, -R), (-R, eave, -R)]
    skips = {RIGHT: lambda u, v: u > .52 - v * .1 and v < .8, BACK: lambda u, v: u < .5 + v * .1 and v < .8}
    for i in range(4):
        a, b = Vector(corners[i]), Vector(corners[(i + 1) % 4])       # the tip stays 6 cm wide below the finial
        K.sheet_roof(p, a, b, Vector(apex) + (b - a) * .005, Vector(apex) - (b - a) * .005, 5, 5, COPPER, MOSS, .1,
                     skip=skips.get(i) or ((lambda u, v: False) if lod == 0 else None), seed=30 + i, under=WOOD_D)      # near by every plate is a closed body
        if lod == 0 and i not in skips:                               # boards below the whole slopes
            n = (b - a).cross(Vector(apex) - a).normalized()
            q = [a, b, Vector(apex) + (b - a) * .005, Vector(apex) - (b - a) * .005]
            p.loft([[tuple(v - n * g) for v in q] for g in (.09, .046)], WOOD_D, keep=True)
    if lod < 2:
        for a in ((c, -c), (c, -.7), (c, .9), (-.7, -c), (.9, -c)):
            q = Vector((a[0] * 1.105, eave - .02, a[1] * 1.105))
            p.beam(q, Vector(apex).lerp(q, .06) - Vector((0, .15, 0)), .13, .17, WOOD, keep=True)
        for i in (0, 1, 3):
            p.beam(Vector(corners[i]) + Vector((0, .07, 0)), Vector(apex).lerp(Vector(corners[i]), .035) + Vector((0, .05, 0)), .2, .14, BRONZE_D, up=(corners[i][0], 3, corners[i][2]), keep=True)
    p.lathe([(.34, 0), (.4, .12), (.2, .24), (.1, .42), (.17, .5), (.1, .6), (0, .72)], BRONZE, (0, 13.4, 0), 8, keep=True)
    # reveal: the great spyglass sleeps across the gallery and turns its eye to the front
    piv = Vector((0, 10.35, 1.15))
    p.lathe([(.42, 0), (.42, .12), (.2, .24), (.15, 1.0), (.24, 1.105)], BRONZE_D, (piv.x, dy, piv.z), 9, keep=True)
    rv = m.reveal(piv)
    A = trs(piv, (0, -150, 0)) @ trs((0, 0, 0), (7, 0, 0))                       # +z of A = line of sight, 7 degrees down
    rv.lathe([(.27, -.24), (.3, -.1), (.12, .02)], BRONZE, piv, 9)
    for s in (-1, 1):
        rv.box((s * .3, .05, 0), (.09, .5, .3), BRONZE_D, m=A, ch=.02)
    rv.lathe([(.16, -1.35), (.2, -1.3), (.2, -.62), (.25, -.6), (.25, .55), (.31, .58), (.31, 1.05), (.46, 1.42), (.5, 1.42), (.5, 1.56), (.4, 1.56), (.34, 1.4)],
             BRONZE, (0, .16, 0), 12, m=A, axis=(0, 0, 1))
    for z, r in ((-1.32, .24), (-.6, .29), (.0, .29), (.57, .35)):
        rv.lathe([(r - .05, z - .06), (r, z - .03), (r, z + .03), (r - .05, z + .06)], BRONZE_D, (0, .16, 0), 12, m=A, axis=(0, 0, 1))
    rv.lathe([(.39, 1.47), (.24, 1.56), (0, 1.6)], "glow_amber", (0, .16, 0), 12, m=A, axis=(0, 0, 1))
    rv.torus((0, .16, -.3), (1, 0, 0), .36, .035, BRONZE_D, 12, 4, m=A)
    # stair round the inner walls, five flights up to the gallery
    K.floor_slabs(p, -hx + th - .03, hx - th + .03, -hx + th, hx, .14, 1.2, seed=14, missing=.06)
    p.box((0, (.13 + DEEP) / 2, 2.62), (2.1, .13 - DEEP, .5), STONE_L, keep=True)
    rest = tower_cols(m, hx, h, door, th)
    w, y = .82, .14
    plan = [(LEFT, .14), (BACK, 1.91), (RIGHT, 3.68), (FRONT, 5.45), (LEFT, 7.22)]
    dirs = {LEFT: ((-1, 1), (-1, -1)), BACK: ((-1, -1), (1, -1)), RIGHT: ((1, -1), (1, 1)), FRONT: ((1, 1), (-1, 1))}
    for i, (sd, y0) in enumerate(plan):
        y1 = y0 + 1.77
        ha, hb = (hx * (1 - .013 * yy) - th for yy in (y0, y1 + .4))
        q, e = min(ha, hb), w / 2 + .02
        (ax, az), (bx, bz) = dirs[sd]
        along = Vector((bx - ax, 0, bz - az)).normalized()
        cen = lambda sx, sz: Vector((sx * (q - e), 0, sz * (q - e)))
        a, b = cen(ax, az) + along * e, cen(bx, bz) - along * e
        a.y, b.y = y0, y1
        flight(m, rest, a, b, w, (0, 0, 0), 40 + i)
        if i < 4:
            o = cen(bx, bz)
            p.box((o.x, y1 - .157, o.z), (w + .1, .3, w + .1), STONE_L, ch=.04, keep=lod < 2)
            m.col_box((o.x, y1 - .15, o.z), (w + .1, .3, w + .1), into=rest)
    # overgrowth: a strangler sits on the broken corner and holds the tower
    creeper(p, W, [(2.02, 7.2), (1.8, 5.6), (1.45, 5.75), (1.12, 4.3), (.95, 2.9), (.78, 1.4), (.7, .15)], .3, .13, 3, shoots=3,
            head=[(1.2, 9.0, -1.5), (1.7, 8.3, -1.9)], tail=[W.at(.68, -.4, .12)])
    creeper(p, W, [(2.1, 6.9), (2.3, 5.2), (2.2, 3.4), (2.42, 1.6), (2.4, -.2)], .27, .16, 5, shoots=2, head=[(1.3, 8.6, -1.5)])
    creeper(p, W, [(1.93, 6.7), (1.86, 4.4), (1.95, 2.2), (1.84, -.2)], .2, .12, 6, shoots=1, head=[(1.5, 8.2, -1.6)])
    limb(p, catmull([(1.2, 8.7, -1.4), (1.5, 9.7, -1.7), (1.9, 10.6, -2.0), (2.05, 11.3, -2.15)]), .26, .1, 4)
    limb(p, catmull([(1.65, 10.0, -1.85), (1.3, 10.7, -2.2), (1.2, 11.1, -2.3)]), .12, .06, 5)
    clump(p, (1.95, 11.55, -2.05), .9, 1, 22)
    clump(p, (1.1, 11.2, -2.2), .55, 2, 16)
    clump(p, (1.95, 9.7, -1.5), .5, 3, 12)
    with p.warp(warp):
        hang(p, F[FRONT], -2.1, -1.0, 8.6, 3.4, 1.0, .3, 4, .26)
        hang(p, F[LEFT], -1.6, .4, 8.6, 2.4, .7, .32, 8, .26)
        hang(p, F[RIGHT], -1.9, -.6, 8.5, 2.0, .7, .32, 9, .26)
    K.moss_edge(p, edges_of(outline_rect(half, half))[LEFT][0], -2.2, 2.2, dy + .475, -.2, .6, .4, 3)
    K.rubble(p, (1.0, .12, -.9), (.75, .7), 9, .5, seed=5)
    shrooms(p, (2.76, .1, 1.5), 3, .5, .2, .13, 3)
    # collision: gallery, posts and roof share the last body
    p2 = 2.62
    for pos, size in (((.9, dy - .12, .85), (3.4, .24, 3.5)), ((-2.2, dy - .12, 0), (.85, .24, 5.2)), ((-.3, dy - .12, -1.75), (3.0, .24, 1.7)),
                      ((-1.3, dy - .12, 1.8), (1.0, .24, 1.6))):
        m.col_box(pos, size, into=rest)
    for x, z, sx, sz in ((-p2 + .2, 0, .36, 5.2), (p2 - .2, 1.0, .36, 3.2), (-1.0, -p2 + .2, 3.2, .36), (-1.65, p2 - .2, 1.9, .36), (1.65, p2 - .2, 1.9, .36)):
        m.col_box((x, dy + .4, z), (sx, .8, sz), into=rest)
    for x, z in ((-c, c), (c, c), (-c, -c)):
        m.col_box((x, (dy + eave) / 2, z), (.46, eave - dy, .46), into=rest)
    rest.add(([(-R, eave, R), (R, eave, R), (R, eave, -R), (-R, eave, -R), apex], [(0, 1, 4), (1, 2, 4), (2, 3, 4), (3, 0, 4), (3, 2, 1, 0)]), STONE)
    m.col_box((0, -1.46, 0), (5.44, 3.2, 5.44))


# ------------------------------------------------------------------ shrine
@model("Wild_Shrine", size=(8, 8), height=7, bury=3.6, reveal=("turn", -100), interior=[(0, 2.4, 0, 3.8, 4.4, 3.8)], moss=0.95, sediment=0.55, budget=13000)
def shrine(m):
    p, r, h, th = m.main, 2.85, 4.75, 0.5
    lod = cur_lod()
    ol, base = outline_ngon(r, 8), outline_rect(3.72, 3.72, .5)
    warp = K.taper(0.014)
    W = Wrap(ol, warp)
    door = Opening(0, .1, 1.62, 3.01, .55)
    porch = Opening(0, .1, 1.90, 3.15, .57)                      # the leaf swings out in front of the door stop
    # edges: 0 front, 1 front right, 2 right, 3 back right, 4 back, 5 back left, 6 left, 7 front left
    tops = {5: lambda x: 1.9 + abs(x + .2) * 1.5}
    K.foundation(p, base, .1, seed=3)
    K.floor_slabs(p, -3.73, 3.73, -3.73, 3.73, .15, 1.25, t=.2, seed=4, missing=.05, cut=lambda x, z: abs(x) + abs(z) > 6.9)
    small = [Opening(0, 2.1, .62, 1.1, .24)]
    with p.warp(warp):
        fr = K.walls(p, ol, 0, h, {0: [porch], 2: small, 6: small}, tops, th, seed=8, block=1.3, course=.68)
        F = [f[0] for f in fr]
        K.gate_frame(p, F[0], door, band=.35, proud=-.15, depth=.41, seed=2)       # stop behind the leaf
        K.gate_frame(p, F[0], porch, band=.31, proud=.24, depth=.44, seed=3)       # surround, 12 cm wider: room for the hinge
        for e in (2,):
            K.window(p, F[e], small[0], th, 1, .2, seed=e, dark=False)
        if lod < 2:
            K.moulding(p, ol, .15, scale=.8, seed=1, skip=lambda i, x: i == 0)
        K.moulding(p, ol, h - .12, scale=1.15, seed=2, skip=lambda i, x: i == 5)
    K.water_ring(m, ol, 3.78, spacing=.3, warp=warp, waves=(0, 1, 7), wavelength=1.18, amp=.075,
                 skip=lambda i, x: i == 5)
    # bronze dome, torn open where the strangler grew out of the room
    dy, dr, dh = h + .28, 2.62, 1.55
    torn = lambda a, v: (185 < a < 292 and v < .98 - abs(a - 238) / 150) or (52 < a < 98 and .22 < v < .72) or (330 < a < 352 and v < .5)
    a0, a1 = (-78, 192) if lod < 2 else (-90, 180)                # far away in step with the facets of the dome
    p.lathe([(dr - .1, 0), (dr + .16, 0), (dr + .2, .16), (dr + .05, .32)], STONE_L, (0, h + .1, 0), 16, a0=a0, a1=a1, closed=True, keep=True)
    K.dome(p, dr, dy, dh, 16, 4, BRONZE, 8, skip=torn, thick=.14)
    p.lathe([(.4, -.14) if lod < 2 else (.5, -.35), (.5, 0), (.56, .14), (.3, .26), (.16, .42), (.26, .56), (.16, .7), (0, .78)], BRONZE_D, (0, dy + dh - .1, 0), 8, keep=True)
    # four flying buttresses with offering bowls, the one at the back right has fallen
    cy = 3.55
    for sx, sz in ((1, 1), (-1, 1), (1, -1), (-1, -1)):
        x, z = 3.18 * sx, 3.18 * sz
        if (sx, sz) == (1, -1):
            column(p, (x, .19, z), 1.46, .29, 8, broken=True, seed=3, base_to=DEEP)
            continue
        column(p, (x, .19, z), cy - .04, .29, 8, seed=sx + 2 * sz, base_to=DEEP)     # plinth clear above the paving
        p.beam((x * 1.02, cy + .32, z * 1.02), (1.86 * sx, cy + .62, 1.86 * sz), .4, .36, STONE_L, ch=.05, keep=True)
        p.lathe([(.12, 0), (.16, .1), (.42, .34), (.46, .46), (.36, .44), (0, .3)], BRONZE, (x, cy + .5, z), 9, keep=lod < 2)
    # drums and lintel of the fallen buttress
    p.lathe([(.27, -.48), (.29, -.44), (.28, .44), (.25, .48)], STONE_L, (3.3, .385, -1.75), 8, axis=(.3, .05, 1), keep=lod < 2)
    p.lathe([(.28, -.42), (.26, .42)], STONE, (2.35, .42, -3.3), 8, axis=(1, .08, .25))
    p.box((3.42, .4, .1), (.42, .42, 1.6), STONE_L, (6, 14, 12), ch=.05)
    # reveal: bronze door with the sun over the three waves, hinge on the left
    zf, hin = r + .02, -door.w / 2 + .04
    rv = m.reveal((hin, 1.6, zf))
    L = trs((hin, .18, zf))
    K.bronze_leaf(rv, L, door.w - .08, door.h - .05, door.c - .02, .13, 0, BRONZE_D, BRONZE, 2)
    K.sun_sign(rv, L @ trs((door.w / 2 - .04, 1.86, .07)), .56, glow=rv)
    rv.torus((door.w - .32, 1.25, .1), (0, .2, 1), .13, .03, BRONZE, 10, 4, m=L)
    for y in (.45, 2.2):
        rv.rod((0, y, -.02), (0, y + .3, -.02), .07, BRONZE, 5, m=L)
    # the keeper of the water in the room
    p.box((0, .5, -1.05), (1.7, .72, .95), STONE_L, ch=.07, keep=lod < 2)
    p.box((0, .9, -1.05), (1.9, .14, 1.1), STONE, ch=.04)
    S = trs((0, .96, -1.2))
    p.lathe([(.42, 0), (.4, .12), (.27, .8), (.3, 1.05), (.36, 1.2), (.2, 1.38), (.12, 1.44), (.12, 1.49)], STONE_L, m=S, n=9)
    for s in (-1, 1):
        p.beam((s * .33, 1.16, 0), (s * .34, .78, .28), .15, .15, STONE_L, m=S, keep=lod == 0)
        p.beam((s * .34, .8, .26), (s * .12, .82, .5), .13, .13, STONE_L, m=S, keep=lod == 0)
    p.lathe([(.08, 0), (.3, .16), (.34, .24), (.26, .22), (0, .14)], BRONZE, (0, .82, .5), 9, m=S)
    p.lathe([(.25, 0), (.14, .16), (0, .3)], "glow_amber", (0, .98, .5), 7, m=S)
    p.torus((0, 1.78, 0), (0, 0, 1), .3, .06, BRONZE, 12, 5, m=S)
    p.lathe([(.2, -.05), (.24, 0), (.2, .05)], BRONZE_D, (0, 1.78, 0), 10, m=S, axis=(0, 0, 1))
    for x, z in ((1.4, -.35),):
        p.lathe([(.2, 0), (.26, .3), (.16, .5), (.19, .6)], "tile_red", (x, .07, z), 8)
    # strangler: stem out of the torn dome, roots down over wall, dome and platform
    D = lambda a, v, g=.1: Vector(((dr + g) * math.cos(v * math.pi / 2) * math.sin(math.radians(a)), dy + (dh + g) * math.sin(v * math.pi / 2),
                                   (dr + g) * math.cos(v * math.pi / 2) * math.cos(math.radians(a))))
    heart = Vector((-1.35, 4.9, -.95))
    limb(p, catmull([(-1.5, 3.0, -1.2), heart, (-1.15, 5.8, -.8), (-1.4, 6.35, -1.0), (-1.8, 6.7, -1.2)]), .46, .18, 1, 8)
    limb(p, catmull([(-1.2, 5.8, -.8), (-.75, 6.3, -1.0), (-.45, 6.65, -1.1)]), .22, .1, 2, 6)
    clump(p, (-1.85, 6.7, -1.2), .85, 4, 28)
    clump(p, (-.45, 6.72, -1.1), .62, 5, 20)
    clump(p, (-2.3, 6.1, -.35), .58, 6, 15)
    clump(p, (2.35, 5.3, 1.1), .42, 7, 14)
    creeper(p, W, [(5.5, 2.6), (5.6, 1.5), (5.45, .5), (5.5, .17)], .32, .2, 11, off=.17, shoots=2, head=[heart, (-1.75, 4.0, -1.5)], tail=[(-2.7, .2, -2.7), (-3.2, -.25, -3.3)])
    creeper(p, W, [(6.2, 3.3), (6.45, 2.0), (6.3, .9), (6.5, .1)], .24, .13, 12, shoots=2, head=[heart, (-2.1, 4.5, -.9)], tail=[(-3.3, .14, .15), (-3.6, -.3, .3)])
    creeper(p, W, [(4.75, 3.5), (4.5, 2.2), (4.62, 1.0), (4.5, .2)], .22, .12, 13, off=.125, shoots=2, head=[heart, (-1.0, 4.6, -1.9)], tail=[(-.4, .14, -3.2), (-.2, -.25, -3.6)])
    limb(p, catmull([heart + Vector((0, .6, .1)), D(290, .55), D(318, .35), D(332, .06), W.at(7.35, 4.55, .3), W.at(7.45, 3.6, .1), W.at(7.7, 2.4, .1), W.at(7.62, 1.0, .1),
                     (-1.75, .15, 2.75), (-1.95, -.2, 3.4)], .38), .2, .09, 14, 6)
    limb(p, catmull([heart + Vector((.1, .7, 0)), D(230, .9), D(120, .92), D(95, .6), D(88, .3), D(86, .04), W.at(2.6, 4.5, .3), W.at(2.7, 3.4, .08), W.at(2.8, 2.0, .08), W.at(2.75, .3, .08)], .5), .19, .09, 15, 5)
    limb(p, catmull([heart + Vector((.3, .8, .2)), D(300, .93), D(40, .85), D(34, .5), D(30, .2), D(30, .03), W.at(1.35, 4.6, .3), W.at(1.45, 3.5, .1), W.at(1.62, 2.4, .1), W.at(1.5, 1.2, .1), W.at(1.58, .2, .1)], .4), .24, .1, 16, 6)
    hang(p, F[7], -.9, .9, 4.6, 2.4, .9, .28, 3)
    hang(p, F[1], -.2, .95, 4.6, 1.8, .9, .28, 4)
    hang(p, F[0], -1.05, -.2, 4.7, 1.3, 1.0, .26, 6, .2)
    hang(p, F[3], -.9, .6, 4.6, 2.6, .9, .28, 5)
    K.rubble(p, (-1.55, .15, -2.0), (.9, .7), 8, .5, seed=8)
    fern(p, (2.9, .12, 1.9), .75, 1)
    fern(p, (-3.2, .12, 1.6), .7, 2, TEAL)
    fern(p, (.9, .12, -3.35), .6, 3)
    shrooms(p, (2.45, .13, 3.3), 4, .55, .3, .3, 7)
    shrooms(p, (-3.35, .13, -1.6), 3, .7, .36, .3, 9, "sediment")
    K.moss_pad(p, (3.42, .58, .1), (.6, .16, 1.2), 4)
    # collision
    m.col_box((0, -1.46, 0), (7.44, 3.22, 7.44))
    m.col_box((r - th / 2, h / 2, 0), (th, h, 2.3))
    m.col_box((-r + th / 2, h / 2, 0), (th, h, 2.3))
    m.col_box((0, h / 2, -r + th / 2), (2.3, h, th))
    m.col_box((0, .56, -1.05), (1.8, .84, 1.0))
    rest = m.col()
    for e in (1, 3, 5, 7):
        f, w = edges_of(ol)[e]
        t = 2.2 if e == 5 else h
        rest.add(K.geo_box(), STONE, f @ trs((0, t / 2, -th / 2), (0, 0, 0), (w, t, th)))
    m.col_box((0, 3.95, r - th / 2), (2.3, 1.6, th), into=rest)
    for s in (-1, 1):
        m.col_box((s * 1.0, 1.6, r - th / 2), (.38, 3.2, th), into=rest)
    for sx, sz, t in ((1, 1, cy), (-1, 1, cy), (-1, -1, cy), (1, -1, 1.5)):
        m.col_box((3.18 * sx, .15 + t / 2, 3.18 * sz), (.62, t, .62), into=rest)
    rest.add(K.geo_lathe([(dr, dy), (dr * .72, dy + dh * .7), (0, dy + dh)], 8, 292, 545), STONE)


# ------------------------------------------------------------------ aqueduct
@model("Wild_AqueductRuin", size=(14, 4), height=10, bury=4.6, reveal=("rise", 1.2), moss=0.95, sediment=0.5, budget=13000)
def aqueduct(m):
    p, lod = m.main, cur_lod()
    hx, hz, h = 6.75, 1.4, 7.95
    batter = lambda q: Vector((q.x, q.y, q.z * (1 + .022 * max(0, 8.0 - max(0, q.y)))))
    ol = outline_rect(hx, hz)
    ground = outline_rect(6.8, 1.72)
    span, spring, rise = 3.5, 4.7, 1.75
    a1, a2 = K.arch_opening(span, spring, rise, -2.85), K.arch_opening(span, spring, rise, 2.85)
    crown = ruin_top(4.4, 6.9, 6.3, 4.9, 5, 3)
    top = lambda x: 9 if x < 1.9 else (8.2 - (x - 1.9) * 2.9 if x < 2.75 else (0 if x < 4.45 else crown(x)))
    K.foundation(p, ground, .02, seed=6)
    with p.warp(batter):
        fr = edges_of(ol)
        FF, BB = fr[FRONT][0], fr[BACK][0]
        K.masonry(p, FF, -hx, 2.55, 0, h, 2 * hz, [a1, a2], top, back="stones", seed=5, course=.7, block=1.5)
        K.masonry(p, FF, 4.6, hx, 0, h, 2 * hz, (), top, back="stones", seed=8, course=.7, block=1.3)
        for i in (0, 1):
            K.arch(p, FF @ trs(((-2.85, 2.85)[i], 0, 0)), span, spring, rise, .48, -2 * hz - .1, .12, 11, seed=i, broken=(.36, 1.1) if i else None)
        # imposts at the springing and dressed feet, pier by pier
        for k, (x, w) in enumerate(((-5.68, 2.16), (0, 2.2), (5.68, 2.16))):
            po = [(x + a * (w / 2 + .0), b * hz) for a, b in ((-1, 1), (1, 1), (1, -1), (-1, -1))]
            K.moulding(p, po, .0, scale=.9, seed=k)
            for e in (RIGHT, LEFT):                                # dressed cheeks, the core stays behind them
                t = spring - .4 if k < 2 else 4.85
                K.masonry(p, edges_of(po, 0, -.045)[e][0], -hz + .02, hz - .02, 0, t, .1, seed=60 + 4 * k + e, back=None, course=.7, block=1.5, recess=.03)
            for a, b in po:                                        # corner stones hide the joint between face and cheek
                sx, sz = (1 if a > x else -1), (1 if b > 0 else -1)
                t = spring - .34 if k < 2 else 4.85                # ends inside the impost, stands proud of every dressed stone
                p.box((a + sx * .02, t / 2, b - sz * .025), (.2, t, .2), STONE)
            if k < 2:
                K.moulding(p, po, spring - .42, scale=.8, seed=9 + k)
        # cornice below the channel
        K.moulding(p, [(-hx, hz), (1.9, hz), (1.9, -hz), (-hx, -hz)], h - .12, scale=1.05, seed=4, skip=lambda i, x: i == RIGHT)
        # channel: bed, two side walls with coping, broken end over the gap
        K.floor_slabs(p, -hx + .025, 1.95, -.96, .96, h + .1, 1.2, .16, STONE_D, seed=3)
        for s in (1, -1):
            f = FF if s > 0 else BB
            x0, x1 = (-hx, 2.05) if s > 0 else (-1.6, hx)
            for a, b in ((x0, -.1), (.1, x1)):                     # open slot at the sluice: the plate rises between the ends
                K.masonry(p, f @ trs((0, 0, -.01)), a, b, h, h + .85, .42, top=(lambda x: 10 if x < 1.3 else 8.8) if s > 0 else (lambda x: 10 if -.9 < x < 4.4 or x > 5.4 else 8.8),
                          back="stones", seed=20 + s, course=.42, block=1.0)
            ro = rng("coping", s)
            x = x0
            while x < x1 - .3:
                w = min(ro.uniform(1.1, 1.6), x1 - x)
                xc = x + w / 2
                ok = xc < 1.2 if s > 0 else (-.8 < xc < 4.3 or xc > 5.6)
                if ok:
                    tn = ro.uniform(.92, 1.07)
                    for a, b in ((x + .015, min(x + w - .015, -.12)), (max(x + .015, .12), x + w - .015)):
                        if b - a > .1:
                            p.box(((a + b) / 2, h + .95, -.21), (b - a, .22, .62), STONE_L, m=f, ch=.05, tint=tn, keep=lod < 2)
                x += w
    for k, x in enumerate((-5.68, 0, 5.68)):                      # the old water levels run round every pier
        po = [(x + a * 1.08, b * hz) for a, b in ((-1, 1), (1, 1), (1, -1), (-1, -1))]
        if k == 1:
            po = [(x + a * 1.1, b * hz) for a, b in ((-1, 1), (1, 1), (1, -1), (-1, -1))]
        K.water_ring(m, po, 3.1, warp=batter, waves=(FRONT, BACK), wavelength=1.08)
    # sluice over the middle pier: bronze frame, plate with the sun sign rises
    for s in (-1, 1):
        p.box((0, h + .95, s * 1.22), (.36, 1.95, .3), BRONZE_D, ch=.04, keep=True)
        p.box((0, h + .3, s * 1.3), (.6, .5, .4), STONE_L, ch=.05)
        p.beam((-.75, h + .15, s * 1.24), (-.1, h + 1.45, s * 1.24), .14, .14, BRONZE)
    for s in (-1, 1):                                             # double crossbeam, the plate slides through the slot
        p.box((s * .18, h + 1.9, 0), (.13, .26, 2.95), BRONZE, ch=.03, keep=True)
    for s in (-1, 1):
        p.lathe([(.12, 0), (.16, .08), (0, .2)], BRONZE_D, (0, h + 2.02, s * 1.25), 6)
    rv = m.reveal((0, h + 1, 0))
    rv.box((0, h + .72, 0), (.13, 1.2, 2.06), PATINA, ch=.03)
    for z in (-.86, 0, .86):
        rv.box((0, h + .72, z), (.17, 1.17, .14), BRONZE_D)
    for y in (.22, 1.22):
        rv.box((0, h + y, 0), (.21, .14, 2.1), BRONZE)
    rv.box((0, h + 1.7, 0), (.14, 1.0, .14), BRONZE)
    K.sun_sign(rv, trs((0, h + 2.5, 0)), .5, waves=False, glow=rv)
    rv.box((0, h + 2.2, 0), (.126, .4, .122), BRONZE_D)
    # fallen piece of the second arch between the piers, still in one block
    C = trs((3.15, .55, .1), (4, 14, 24))
    p.box((0, .1, 0), (1.71, 1.27, 2.27) if lod < 2 else (1.75, 1.3, 2.3), STONE_D, m=C, keep=True)
    if lod < 2:
        CF = C @ frame((0, -.55, 1.16), (1, 0, 0), (0, 1, 0), (0, 0, 1))
        CB = C @ frame((0, -.55, -1.16), (-1, 0, 0), (0, 1, 0), (0, 0, -1))
        for f in (CF, CB):
            K.masonry(p, f, -.88, .88, 0, 1.3, .3, seed=33, back=None, course=.62, block=.95)
    for k in range(4):
        p.box((-.72 + k * .48, .87, 0), (.45, .3, 2.5), STONE_L, (0, 0, (k - 1.5) * -7), .05, m=C, tint=1 - .04 * (k % 2), keep=lod < 2)
    p.box((4.05, .32, 1.05), (.95, .6, .7), STONE_L, (12, 38, -14), .07, keep=lod < 2)
    p.box((1.7, .28, 1.15), (.8, .55, .6), STONE, (-8, 60, 10), .07)
    K.rubble(p, (3.0, .0, -.95), (1.2, .6), 9, .5, seed=2)
    K.rubble(p, (-2.7, .03, -.5), (1.0, .7), 6, .42, seed=4, sediment=False)
    rk = rng("aq-crown")
    for x, y, z in ((5.1, 5.4, -.6), (5.5, 5.5, .7), (2.62, 7.35, .85), (2.7, 6.88, .15), (2.6, 7.5, -.45), (2.66, 6.92, -.95), (2.55, 7.05, .7)):   # loose blocks on the broken crowns
        p.rock((x, y, z), (.85, .62, .8), STONE if rk.random() < .6 else STONE_L, (rk.uniform(-14, 14), rk.uniform(0, 90), rk.uniform(-14, 14)), 7)
    # strangler on the left pier, a hanging root curtain at the broken end
    W1 = Wrap([(-5.68 - 1.08, hz), (-5.68 + 1.08, hz), (-5.68 + 1.08, -hz), (-5.68 - 1.08, -hz)], batter)
    creeper(p, W1, [(.35, 7.6), (.55, 6.1), (.8, 4.6), (1.13, 3.0), (1.3, 1.4), (1.25, -.1)], .3, .17, 21, off=.19, lift=.08, shoots=3, head=[(-5.0, 8.8, -.1), (-5.6, 9.05, .9)])
    creeper(p, W1, [(.2, 7.7), (.12, 5.9), (-.12, 4.0), (.1, 2.2), (.22, -.1)], .22, .13, 22, off=.13, shoots=2, head=[(-5.2, 8.8, .1), (-6.1, 9.0, .9)])
    limb(p, catmull([(-4.6, 8.1, 0), (-5.1, 8.8, .05), (-5.35, 9.5, -.1), (-5.0, 9.95, -.25)]), .28, .12, 3)
    clump(p, (-5.0, 10.0, -.25), .78, 1, 26)
    clump(p, (-5.8, 9.4, .3), .6, 2, 18)
    clump(p, (-4.7, 9.0, .25), .42, 3, 14)
    W2 = Wrap([(-1.1, hz), (1.1, hz), (1.1, -hz), (-1.1, -hz)], batter)
    creeper(p, W2, [(1.4, 7.0), (1.2, 5.2), (.9, 3.8), (.75, 2.4), (.85, .9), (.83, -.1)], .2, .1, 23, off=.15, lift=.05, shoots=2, head=[(1.2, 8.35, -.2), (1.75, 7.9, -.1)])
    for k, (x, z, y) in enumerate(((1.95, .7, 5.6), (1.8, .1, 4.8), (2.1, -.6, 5.3), (1.6, 1.0, 6.2))):
        limb(p, catmull([(1.2, h + .15, z), (x, h + .1, z), (x + .22, h - .7, z + .05), (x + .15, y, z + .1 * k - .1)], .5), .085, .03, 30 + k, 5)
    clump(p, (1.75, h + .35, -.55), .42, 5, 14)
    with p.warp(batter):
        hang(p, FF, -4.4, -1.4, 7.75, 2.6, .8, .3, 2, z=.27)
        hang(p, BB, .6, 4.2, 7.75, 3.0, .7, .3, 3, z=.27)
    hang(p, fr[LEFT][0], -1.1, .6, 7.7, 3.6, .9, .3, 7, z=.25)
    hang(p, K.wall_frame((5.6, 0, hz * 1.09), (0, 0, 1)), -.8, .6, 5.1, 2.4, .9, .28, 6, z=.18)
    clump(p, (5.9, 5.75, -.3), .55, 7, 16)
    fern(p, (5.1, 5.2, .5), .55, 4)
    fern(p, (-3.7, .02, 1.25), .7, 5, TEAL)
    fern(p, (4.3, .02, -1.2), .7, 6)
    shrooms(p, (-1.55, .02, 1.3), 4, .6, .32, .28, 5)
    # collision: three piers and the channel as boxes
    m.col_box((0, -1.5, 0), (13.6, 3.04, 3.44))
    m.col_box((-5.68, 3.97, 0), (2.16, 7.96, 3.0))
    m.col_box((0, 3.97, 0), (2.2, 7.96, 3.0))
    m.col_box((5.68, 2.55, 0), (2.16, 5.1, 3.1))
    m.col_box((-2.4, 7.2, 0), (8.7, 1.5, 2.8))
    m.col_box((3.15, .55, .1), (1.75, 1.35, 2.35), (4, 14, 24))
    rest = m.col()
    for s, x, w in ((1, -2.8, 7.9), (-1, -2.4, 6.6)):
        m.col_box((x, h + .5, s * 1.2), (w, 1.05, .42), into=rest)
    m.col_box((0, h + 1.9, 0), (.44, .26, 2.95), into=rest)


# ------------------------------------------------------------------ waystone
@model("Wild_Waystone", size=(3, 3), height=5, bury=2.4, reveal=("turn", 270), moss=0.9, sediment=0.5)
def waystone(m):
    p, lod = m.main, cur_lod()
    base = outline_rect(1.28, 1.28, .3)
    K.foundation(p, base, .1, seed=2)
    ro = rng("waystone")
    # two worn steps of single stones
    for (e, w), k in zip(edges_of(outline_rect(1.24, 1.24)), range(4)):
        for a, b in ((-1.24, -.3 + .2 * (k % 2)), (-.3 + .2 * (k % 2), .8)):
            p.box(((a + b) / 2, .2, -.22), (b - a - .02, .34 + ro.uniform(-.04, .04), .44), STONE_L if ro.random() < .6 else STONE, (0, ro.uniform(-2, 2), 0), .06, m=e, tint=ro.uniform(.9, 1.08), keep=True)
    p.plate([(x * .8, z * .8) for x, z in outline_rect(1.15, 1.15, .3)][::-1], -.06, .612, STONE, .08, keep=True)
    # slab with battered faces, laid in three heavy blocks; the upper third opens into a chamfered window
    prof = lambda y: (.84 - .045 * (y - .6), .37 - .02 * (y - .6))

    def ring(y, g=0.0, c=.1):
        a, b = prof(y)
        return [(x, y, z) for x, z in reversed(outline_rect(a - g, b - g, c))]
    for y0, y1, col, tn in ((.55, 1.06, STONE_L, .97), (1.06, 2.06, STONE, 1.0), (2.06, 2.93, STONE, 1.06)):
        p.loft([ring(y0, .05), ring(y0 + .05), ring(y1 - .05), ring(y1, .05)] if lod == 0 else [ring(y0), ring(y1)], col, tint=tn, keep=True)
    for s in (-1, 1):
        a0, b0 = prof(2.93)
        a1, b1 = prof(4.3)
        for t0, t1, col in ((0, .52, STONE_L if s > 0 else STONE), (.52, 1, STONE if s > 0 else STONE_L)):
            sec = lambda t, g: [(q[0], 2.93 + 1.37 * t, q[1]) for q in ((s * (.47 + g), b0 + (b1 - b0) * t - g), (s * (a0 + (a1 - a0) * t - g), b0 + (b1 - b0) * t - g),
                                                                         (s * (a0 + (a1 - a0) * t - g), -b0 - (b1 - b0) * t + g), (s * (.47 + g), -b0 - (b1 - b0) * t + g))]
            t2 = t1 if t1 < 1 else 1.02                             # sunk into the cap; far away also into the block below, 6 mm behind its face
            p.loft([sec(t0, .025), sec(t0 + .03, 0), sec(t1 - .03, 0), sec(t2, .025)] if lod == 0 else [sec(t0 if t0 else -.03, .006), sec(t2, .006)], col, keep=True)
        p.prism([(s * .49, 2.95), (s * .49, 3.2), (s * .25, 2.94)], -b0 + .04, b0 - .04, STONE_L, keep=lod < 2)
        p.prism([(s * .49, 4.33), (s * .49, 4.0), (s * .2, 4.33)], -b1 + .02, b1 - .02, STONE_L, keep=lod < 2)
        for y in (2.2, 2.34, 2.48):                                # tally notches on the narrow sides
            e = prof(y)[0]
            p.box((s * e, y, 0), (.03, .06, .4 - (y - 2.2) * .5), BRONZE_D, keep=lod == 0)
    # cap stone, one shoulder knocked off
    p.prism([(-.86, 4.305), (.86, 4.305), (.86, 4.5), (.6, 4.82), (.1, 4.98), (-.18, 4.86), (-.36, 4.9), (-.46, 4.62), (-.86, 4.55)], -.4, .4, STONE_L, None, .07, .07, keep=True)
    p.box((0, 4.3, .42), (1.0, .1, .06), BRONZE)
    # three places of the old map on bronze plaques: lighthouse, lock gate, observatory (front and back)
    for turn in (0, 180):
        I = trs((0, 0, 0), (0, turn, 0)) @ trs((0, 2.45, prof(2.45)[1]), (-1.2, 0, 0))
        for k, x in enumerate((-.5, 0, .5)):
            p.lathe([(.225, -.03), (.225, .03), (.2, .05)], BRONZE, (x, 0, 0), 10, m=I, axis=(0, 0, 1), keep=lod < 2)
            if lod:
                continue
            p.torus((x, 0, .05), (0, 0, 1), .205, .022, BRONZE_D, 10, 4, m=I)
            z0, z1, q = .03, .085, STONE_DEEP
            if k == 0:
                p.prism([(x - .07, -.14), (x + .07, -.14), (x + .035, .04), (x - .035, .04)], z0, z1, q, I)
                p.prism([(x - .06, .06), (x + .06, .06), (x, .15)], z0, z1, q, I)
            elif k == 1:
                for s in (-1, 1):
                    p.prism([(x + s * .12, -.1), (x + s * .12, .12), (x + s * .015, .06), (x + s * .015, -.14)], z0, z1, q, I)
            else:
                p.prism([(x + .13 * math.cos(t * math.pi / 6), -.04 + .15 * math.sin(t * math.pi / 6)) for t in range(7)], z0, z1, q, I)
                p.box((x, -.09, .055), (.26, .05, .06), q, m=I)
    # the three water levels round the stone
    slab = lambda q: Vector((q.x * (1 - .054 * (q.y - .6)), q.y, q.z * (1 - .056 * (q.y - .6))))
    K.water_ring(m, outline_rect(.84, .37), 1.33, spacing=.23, warp=slab, waves=(FRONT, BACK), amp=.05, wavelength=.56, width=.07, step=.07)
    # reveal: ring with three pointing hands on four brackets, sun disc in the window, one common axis
    y = 2.98
    for x, z in ((.78, 0), (-.78, 0), (0, .36), (0, -.36)):
        d = Vector((x, 0, z)).normalized()
        e, low = d * .98, .145                                     # the ring runs 5 mm above the upper edge of the bracket
        for _ in range(4):
            run, up = .98 - math.hypot(x, z) * .9, .42 - low
            low = .095 + .05 * run / math.hypot(run, up)
        p.beam((x * .9, y - .42, z * .9), (e.x, y - low, e.z), .11, .1, BRONZE_D, keep=lod < 2)
    p.lathe([(.1, -.06), (.085, .07), (.042, .07), (.042, .013), (0, .013)], BRONZE_D, (0, y, 0), 8)      # socket and upper bearing of the axle
    p.lathe([(.042, 4.24), (.09, 4.25), (.1, 4.32), (.042, 4.32)], BRONZE_D, (0, 0, 0), 8, closed=True)
    rv = m.reveal((0, y, 0))
    rv.lathe([(.93, -.09), (1.08, -.09), (1.13, 0), (1.08, .09), (.93, .09), (.9, 0)], BRONZE, (0, y, 0), 20, closed=True)
    for k, a in enumerate((20, 130, 262)):
        F = trs((0, y, 0), (0, a, 0))
        rv.prism([(-.17, 1.04), (.17, 1.04), (.12, 1.22), (.2, 1.22), (0, 1.46), (-.2, 1.22), (-.12, 1.22)], -.045, .045, BRONZE_D,
                 F @ frame((0, 0, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)))
        rv.lathe([(.09, 0), (.06, .06)], "glow_amber", (0, .04, 1.14), 6, m=F)
    for k in range(12):
        a = math.radians(k * 30 + 5)
        rv.box((math.sin(a) * .98, y + .1, math.cos(a) * .98), (.07, .06, .07), BRONZE_D, (0, k * 30 + 5, 0))
    D = trs((0, 3.68, 0), (0, 90, 0))                              # at rest edge-on, faces the front after 270 degrees
    rv.rod((0, 3.0, 0), (0, 4.3, 0), .035, BRONZE_D, 6)
    K.sun_sign(rv, D, .45, waves=False, glow=rv)
    # overgrowth: a root embraces the slab from behind and grips the steps
    limb(p, catmull([(1.3, -.1, -.5), (1.12, .42, -.5), (.98, .8, -.38), (.95, 1.25, -.2), (.6, 1.6, -.52), (0, 1.95, -.52), (-.6, 2.3, -.5), (-.95, 2.55, -.1), (-.88, 2.75, .3)], .16), .15, .05, 5, 8)
    limb(p, catmull([(.95, 1.05, -.3), (.5, .95, -.55), (-.1, .8, -.6), (-.7, .85, -.62), (-1.0, .5, -.8), (-1.3, .0, -.95)], .16), .11, .08, 6, 7)
    limb(p, catmull([(-.95, 1.2, -.35), (-1.0, .85, .0), (-.95, .72, .4), (-.75, .7, .62), (-.6, .42, .95), (-.7, .0, 1.32)], .16), .1, .07, 7, 7)
    limb(p, catmull([(.95, 1.0, -.2), (.98, .78, .15), (.9, .7, .5), (1.05, .4, .8), (1.3, .0, .85)], .16), .1, .06, 8, 7)
    limb(p, catmull([(-.05, 1.98, -.5), (-.1, 1.5, -.52), (.1, 1.1, -.5), (.0, .85, -.6), (.15, .45, -1.0), (.1, .0, -1.32)], .16), .08, .06, 9, 6)
    clump(p, (-.75, 4.75, -.1), .3, 1, 14)
    fern(p, (-.95, .36, -.35), .55, 2, TEAL, 7)
    fern(p, (.95, .36, .75), .42, 3)
    shrooms(p, (-.95, .36, .95), 3, .4, .2, .16, 9)
    K.moss_pad(p, (.45, 4.72, 0), (.75, .2, .8), 3)
    K.moss_pad(p, (-.55, 4.52, .05), (.5, .15, .8), 5)
    hang(p, K.wall_frame((0, 0, .4), (0, 0, 1)), .45, .85, 4.6, 1.5, 1.6, .2, 4, .05)
    hang(p, K.wall_frame((0, 0, -.4), (0, 0, -1)), -.8, -.2, 4.6, 1.5, 1.6, .2, 5, .05)
    # collision
    m.col_box((0, -1.35, 0), (2.56, 3.4, 2.56))
    m.col_box((0, 1.75, 0), (1.56, 2.5, .68))
    rest = m.col()
    for s in (-1, 1):
        m.col_box((s * .58, 3.6, 0), (.24, 1.4, .6), into=rest)
    m.col_box((0, 4.6, 0), (1.5, .6, .8), into=rest)


# ------------------------------------------------------------------ signal tower
@model("Wild_SignalTower", size=(5, 5), height=18, bury=8.2, reveal=("rise", 1.75), interior=[(0, 1.95, 0, 2.9, 3.5, 2.9)], moss=0.9, sediment=0.5, budget=13000)
def signal_tower(m):
    p, lod = m.main, cur_lod()
    hx, th, hb = 2.08, .5, 3.9
    ol, base = outline_rect(hx, hx), outline_rect(2.28, 2.28)
    door = Opening(0, .12, 1.62, 2.82, .52)
    w0 = K.taper(.02)
    K.foundation(p, base, .12, seed=5)
    K.floor_slabs(p, -hx + th, hx - th, -hx + th, hx, .17, 1.1, seed=5)
    p.box((0, (.13 + DEEP) / 2, 2.2), (2.0, .13 - DEEP, .5), STONE_L, keep=True)
    with p.warp(w0):
        fr = K.walls(p, ol, 0, hb, {FRONT: [door]}, None, th, seed=31, block=1.1)
        F = [f[0] for f in fr]
        K.quoins(p, ol, -.12, hb, seed=8, size=(.68, .42))
        K.gate_frame(p, F[FRONT], door, band=.34, proud=.2, depth=.72, seed=4)
        K.moulding(p, ol, .12, scale=.8, seed=2, skip=lambda i, x: i == FRONT and abs(x) < 1.2)
        K.moulding(p, ol, hb - .2, scale=1.0, seed=3)
    # shoulders: square foot turns into the octagonal shaft
    y0, r0, k = 4.9, 1.5, .02
    sq = [Vector((x, 0, z)) for x, z in reversed(outline_rect(1.98, 1.98, .28))]
    oc = [Vector((x, 0, z)) for x, z in reversed(outline_rect(1.56, 1.56, .66))]
    p.loft([[(v.x, hb + .12, v.z) for v in sq], [(v.x, hb + .32, v.z) for v in sq], [(v.x, y0 + .05, v.z) for v in oc]], STONE, keep=True)
    p.quad((-1.55, hb - .02, -1.55), (1.55, hb - .02, -1.55), (1.55, hb - .02, 1.55), (-1.55, hb - .02, 1.55), STONE_DEEP)
    # shaft
    top = 13.2
    warp = K.taper(k, y0)
    so = outline_ngon(r0, 8)
    W = Wrap(so, warp)
    hollow = lambda x, y: ((x) / .75) ** 2 + ((y - 11.0) / 1.05) ** 2 < 1
    with p.warp(warp):
        for i, (f, w) in enumerate(edges_of(so)):
            op = [Opening(0, 6.0, .42, 1.15, .16)] if i in (0, 4) else ([Opening(0, 10.6, .42, 1.15, .16)] if i in (0, 2, 6) else [])
            K.masonry(p, f, -w / 2, w / 2, y0, top, .4, op, seed=50 + i, course=.6, block=1.15, back_color=STONE_DEEP, skip=hollow if i == 3 else None)
            for o in op:
                if lod < 2:
                    K.gate_frame(p, f, o, .17, .1, .3, seed=i)
                p.prism(o.outline(.08), -.36, -.3, "dark", f, keep=lod < 2)
        if lod < 2:
            K.moulding(p, so, y0 - .02, scale=.85, seed=5)
        if lod < 2:
            K.moulding(p, so, 10.05, scale=.7, seed=6, skip=lambda i, x: i == 3)
        # bronze hoops hold the shaft together
        for y in (7.55, 12.55):
            for i, (f, w) in enumerate(edges_of(so)):
                p.prism([(-w / 2 - .03, y), (w / 2 + .03, y), (w / 2 + .03, y + .24), (-w / 2 - .03, y + .24)], -.05, .1, BRONZE, f @ trs((0, K._step(f), 0)), .02, keep=True)
                if lod == 0:
                    p.lathe([(.07, 0), (.045, .05)], BRONZE_D, (0, y + .12, .1), 5, m=f, axis=(0, 0, 1))
    K.water_ring(m, so, 8.5, warp=warp, waves=range(8), wavelength=1.243, amp=.08)
    # crown: stone calyx, bronze gallery, eight claws round the signal fire
    rt = r0 * (1 - k * (top - y0))
    calyx = lambda R, y: [(x, y, z) for x, z in reversed(outline_ngon(R, 8))]
    yb = top + 1.3
    cup = [calyx(rt + .02, top - .02), calyx(rt + .16, top + .12), calyx(rt + .16, top + .3), calyx(1.62, top + .85), calyx(1.72, top + .95), calyx(1.72, top + 1.2)]
    oct8 = 13 if lod == 1 else 8                                   # stays an octagon in LOD 1, too: the moving part has eight sides
    if lod < 2:                                                    # open well: the stem and the cradle of the fire sleep in it without touching it
        p.loft([calyx(.31, yb - 1.73), calyx(.31, yb - 1.36)] + cup + [calyx(1.0, top + 1.2), calyx(.52, yb - .3), calyx(.27, yb - .34), calyx(.27, yb - 1.69)], STONE_L, keep=True)
        p.lathe([(1.0, 0), (1.5, 0), (1.9, .02), (1.98, .12), (1.9, .24), (1.55, .28), (1.0, .28)], BRONZE, (0, top + 1.12, 0), oct8, a0=22.5, a1=382.5, closed=True, keep=True)
        p.lathe([(1.2, 0), (1.32, .5), (1.4, .85), (1.28, .85), (1.12, .4), (.74, .16), (.45, -.12), (.45, -.36), (.62, -.36)], BRONZE_D, (0, yb, 0), 12, closed=True, keep=True)
    else:
        p.loft(cup[::5], STONE_L, keep=True)
        p.lathe([(1.5, 0), (1.9, .02), (1.98, .12), (1.9, .24), (1.55, .28)], BRONZE, (0, top + 1.12, 0), 8, a0=22.5, a1=382.5, keep=True)
        p.lathe([(1.2, 0), (1.4, .85), (0, .8)], BRONZE_D, (0, yb, 0), 12, keep=True)
    claw = [(1.62, 0), (2.1, .55), (2.32, 1.3), (2.2, 2.05), (1.75, 2.75), (1.15, 3.2), (.78, 3.5)]
    for i in range(8):
        a = math.radians(45 * i + 22.5)
        d, sd = Vector((math.sin(a), 0, math.cos(a))), Vector((math.cos(a), 0, -math.sin(a)))
        pts = claw
        if i == 3:
            pts = claw[:3]                                     # snapped
        elif i == 6:
            pts = claw[:4] + [(2.0, 2.6), (2.05, 3.0)]            # bent outwards
        P = [d * r + Vector((0, yb + y, 0)) for r, y in pts]
        n = len(P)
        P = P if lod < 2 else P[::2] + ([P[-1]] if n % 2 == 0 else [])
        n = len(P)
        sec = [(-.24, -.09), (.24, -.09), (.17, .1), (0, .17), (-.17, .1)] if lod < 2 else [(-.24, -.09), (.24, -.09), (0, .17)]
        sc = [(1 - .72 * (j / 6 if n < 5 else j / (n - 1)) ** 1.3,) * 2 for j in range(n)]
        p.sweep(P, sec, BRONZE, up=d, scales=sc, tint=.94 + .04 * (i % 4), keep=True)
        p.box(d * 1.72 + Vector((0, yb + .06, 0)), (.62, .36, .42), BRONZE_D, (0, math.degrees(a), 0), ch=.05)
        if lod == 0:
            p.lathe([(.13, 0), (.09, .07)], PATINA, d * 2.16 + Vector((0, yb + .52, 0)), 6, axis=d + Vector((0, -.35, 0)))
    p.torus((0, yb + 1.95, 0), (0, 1, 0), 2.14, .07, BRONZE_D, 16, 5, a0=-95, a1=130, keep=lod < 2)
    # reveal: the fire, a faceted crystal in a bronze cradle
    oy = yb + .85
    rv = m.reveal((0, oy, 0))
    rv.lathe([(0, -.72), (.55, -.42), (.8, .06), (.62, .56), (0, 1.02)], "glow_amber", (0, oy, 0), 7)
    for i in range(4):
        a = 45 + 90 * i
        d = Vector((math.sin(math.radians(a)), 0, math.cos(math.radians(a))))
        rv.sweep([d * r + Vector((0, oy + y, 0)) for r, y in ((.1, -.98), (.55, -.68), (.88, -.12), (.86, .3), (.74, .55))],
                 [(-.07, -.05), (.07, -.05), (.07, .05), (-.07, .05)], BRONZE, up=d, scales=[(1, 1), (1, 1), (1, 1), (.8, .8), (.3, .4)])
    rv.torus((0, oy + .02, 0), (0, 1, 0), .9, .055, BRONZE, 14, 5)
    rv.lathe([(.22, -2.5), (.22, -1.1), (.34, -1.0), (.2, -.85), (.09, -.6)], BRONZE_D, (0, oy, 0), 8)
    # overgrowth: roots climb half the shaft, creepers hang from the crown
    B = Wrap(ol, w0)
    creeper(p, W, [(3.9, 10.4), (3.2, 9.3), (2.5, 8.0), (1.8, 6.8), (1.3, 5.7), (1.05, 5.0)], .22, .2, 51, off=.13, shoots=1, head=[(.55, 11.2, -.55), (.75, 10.8, -1.05)],
            tail=[B.at(.8, 4.3, .25), B.at(.86, 3.4, .12), B.at(.95, 2.2, .1), B.at(.84, 1.0, .1), B.at(.88, -.1, .12)])
    creeper(p, W, [(3.6, 10.2), (4.3, 8.8), (4.9, 7.5), (5.5, 6.2), (5.7, 5.05)], .24, .22, 52, shoots=1, head=[(.5, 11.0, -.5)],
            tail=[B.at(2.85, 4.35, .25), B.at(3.05, 3.2, .1), B.at(3.25, 2.0, .1), B.at(3.2, .9, .1), B.at(3.35, -.1, .12)])
    creeper(p, W, [(3.45, 10.0), (3.55, 8.2), (3.3, 6.6), (3.5, 5.0)], .2, .15, 53, shoots=1, head=[(.55, 10.8, -.5)],
            tail=[B.at(2.1, 4.35, .25), B.at(2.1, 3.3, .13), B.at(2.2, 1.8, .13), B.at(2.16, -.1, .12)])
    limb(p, catmull([(.4, 10.6, -.4), (.85, 11.2, -1.0), (1.25, 11.8, -1.45), (1.3, 12.3, -1.6)]), .2, .08, 54, 6)
    clump(p, (1.3, 12.2, -1.6), .62, 1, 20)
    clump(p, (1.35, 11.1, -1.15), .42, 2, 14)
    clump(p, (-1.75, 4.75, 1.3), .5, 3, 16)
    clump(p, (1.55, 4.7, -1.5), .55, 4, 16)
    for i, s in ((7, 1), (1, 2), (5, 4)):
        f, w = edges_of(outline_ngon(1.72, 8))[i]
        hang(p, f, -w / 2 + .1, w / 2 - .1, top + 1.1, 3.4, 1.0, .32, s)
    hang(p, F[LEFT], -1.6, 1.2, hb + .1, 2.4, .8, .3, 7, z=.2)
    hang(p, F[FRONT], .95, 1.9, hb + .1, 2.6, 1.0, .3, 8, z=.2)
    K.crate(p, (-1.05, .14, -1.0), (.8, .7, .7), 12)
    K.barrel(p, (.95, .14, -1.15))
    K.rubble(p, (1.0, .12, .2), (.45, .5), 5, .4, seed=5)
    shrooms(p, (2.36, .1, 1.35), 3, .5, .2, .13, 4)
    # collision
    rest = tower_cols(m, hx, hb, door, th)
    m.col_box((0, 8.6, 0), (2.62, 9.4, 2.62))                      # shaft (closed)
    m.col_box((0, -1.46, 0), (4.56, 3.2, 4.56))
    m.col_box((0, hb + .4, 0), (3.6, .8, 3.6), into=rest)
    m.col_box((0, top + 1.0, 0), (3.2, 1.1, 3.2), into=rest)
    for i in range(8):
        a = math.radians(45 * i + 22.5)
        m.col_box((math.sin(a) * 2.15, yb + 1.1, math.cos(a) * 2.15), (.4, 2.2, .3), (0, 45 * i + 22.5, 0), into=rest)


# ------------------------------------------------------------------ cistern
@model("Wild_Cistern", size=(10, 10), height=4, bury=2.0, reveal=("rise", 1.35), moss=0.95, sediment=0.45, budget=13000)
def cistern(m):
    p, lod = m.main, cur_lod()
    base = outline_rect(4.72, 4.72, 1.75)
    ol = outline_rect(4.35, 4.35, 1.6)                            # 0 front, 1 fr, 2 right, 3 br, 4 back, 5 bl, 6 left, 7 fl
    h, th = 1.55, .62
    K.foundation(p, base, .08, seed=4)
    K.floor_slabs(p, -4.0, 4.0, -4.0, 4.0, .12, 1.3, .16, STONE, STONE_L, seed=6, missing=.07, cut=lambda x, z: abs(x) + abs(z) > 5.9 or math.hypot(x, z) < 1.1)
    tops = {0: lambda x: 0, 3: lambda x: .5 + .28 * math.sin(x * 3 + 1), 2: lambda x: 9 if x < .35 else .95}
    fr = K.walls(p, ol, -.11, h, None, tops, th, seed=61, back="stones", course=.78, block=1.4)
    F = [f[0] for f in fr]
    for a, b in ((-2.75, -1.4), (1.4, 2.75)):
        K.masonry(p, F[0], a, b, -.02, h, th, seed=66, back="stones", course=.78, block=1.4)
    broken = lambda i, x: i == 3 or (i == 2 and x > .3) or (i == 0 and abs(x) < 1.5)
    # coping stones that overhang on both sides
    ro = rng("cist-coping")
    mit = math.tan(math.pi / 8)
    for i, (f, w) in enumerate(fr):
        if lod == 2:
            for a, b in ((-w / 2, -1.4), (1.4, w / 2)) if i == 0 else () if i == 3 else ((-w / 2, .35 if i == 2 else w / 2),):
                bar(p, f, a, b, h - .03, h + .21, -th - .12, .12, STONE_L, mit * (a == -w / 2), mit * (b == w / 2), keep=True)
            continue
        n = max(1, int(round(w / 1.25)))
        for k in range(n):
            x, tn = -w / 2 + w * (k + .5) / n, ro.uniform(.92, 1.08)
            if broken(i, x):
                continue
            tilt = trs((x, h + .09, -th / 2), (ro.uniform(-1.5, 1.5), 0, ro.uniform(-1, 1))) @ trs((-x, 0, th / 2))
            bar(p, f @ tilt, x - w / n / 2, x + w / n / 2, -.12, .12, -th - .12, .12, STONE_L, mit * (k == 0), mit * (k == n - 1), ch=.06, tint=tn, keep=True)
    K.moulding(p, ol, .08, scale=.75, seed=7, skip=lambda i, x: i == 0)
    K.water_ring(m, ol, .62, spacing=.27, waves=(0, 1, 5, 6, 7, 4), skip=lambda i, x: i in (0, 2) or broken(i, x), amp=.065, wavelength=1.3, width=.085)
    K.water_lines(m, F[2], -fr[2][1] / 2, .35 if lod < 2 else -.05, .62, 0, .27, 0, 1.3, .085)       # right wall: only as far as it stands
    for s in (-1, 1):                                            # front cheeks beside the entrance
        a, b = sorted((s * 1.7, s * 2.75))
        K.water_lines(m, F[0], a, b, .62, 0, .27, .065, 1.3, .085)
        p.box(((a + b) / 2, .24, .06), (b - a + (.1 if lod < 2 else -.1), .3, .3), STONE_L, m=F[0], ch=.05, keep=True)
    # entrance posts with bronze caps
    for s in (-1, 1):
        p.box((s * 1.42, .95, 4.05), (.56, 1.9, .86), STONE_L, ch=.07, keep=True)
        p.loft([[(s * 1.42 + a * q, y, 4.05 + b * q * 1.45) for a, b in ((-1, 1), (1, 1), (1, -1), (-1, -1))] for q, y in ((.33, 1.88), (.36, 2.02), (.16, 2.3))], BRONZE, keep=True)
    # rotunda: columns on the corners of the wall, lintels where both neighbours still stand
    ci = [Vector((x * .925, 0, z * .925)) for x, z in ol]
    cy, ch = h + .2, 1.85
    broke = {2: .0, 3: 1.08, 4: 1.15}                            # corner index -> height of the stump
    for i, c in enumerate(ci):
        if i in broke:
            if broke[i]:
                column(p, (c.x, cy if i != 3 else .72, c.z), broke[i], .25, 8, broken=True, seed=i)
            continue
        column(p, (c.x, cy, c.z), ch, .24, 8, seed=i)
    for i in range(8):
        a, b = ci[i], ci[(i + 1) % 8]
        if i in broke or (i + 1) % 8 in broke:
            continue
        d = (b - a).normalized()
        half, y = (b - a).length / 2, cy + ch
        t0, t1 = (0 if j % 8 in broke else mit for j in (i - 1, i + 2))      # mitred over the columns, square at the open ends
        bar(p, K.wall_frame((a + b) / 2, a + b), -half - .16 * (t0 == 0), half + .16 * (t1 == 0), y - .01, y + .375 - .025 * (i % 2 == 0), -.23, .23,
            STONE_L if i % 2 else STONE, t0, t1, ch=.05, keep=True)
        if lod < 2:
            n = d.cross(Vector((0, 1, 0)))
            mid = (a + b) / 2 + Vector((0, cy + ch + .17, 0))
            p.beam(mid - d * .55 + n * .22, mid + d * .55 + n * .22, .06, .16, BRONZE)
    # a lintel that slid from column 1 into the basin, a second one on the floor
    p.beam((ci[1].x - .1, 2.9, ci[1].z - .25), (2.55, .32, .45), .44, .36, STONE_L, ch=.05, keep=True)
    p.beam((2.0, .28, -3.1), (3.5, .36, -1.6), .46, .38, STONE, ch=.05, keep=lod < 2)
    p.lathe([(.23, -.5), (.25, -.45), (.24, .45), (.21, .5)], STONE_L, (1.0, .38, -3.0), 8, axis=(1, .03, .35), keep=lod < 2)
    p.lathe([(.23, -.4), (.25, -.36), (.24, .36), (.21, .4)], STONE, (2.9, .38, -.55), 8, axis=(.2, .06, 1))
    # well head in the middle: solid drum, bronze lid on top
    wo = outline_ngon(1.32, 8)
    wh = 1.15
    for i, (f, w) in enumerate(edges_of(wo)):
        K.masonry(p, f, -w / 2, w / 2, -.1, wh, .3, seed=70 + i, course=.55, block=1.1, back=None)
        if i % 2 == 0 and lod < 2:                                # spouts
            p.box((0, .72, .06), (.42, .42, .14), BRONZE_D, m=f, ch=.03)
            p.lathe([(.1, 0), (.12, .3), (.15, .34), (.1, .34), (.07, .2)], BRONZE, (0, .72, .1), 7, m=f, axis=(0, -.25, 1))
    K.moulding(p, wo, .1, scale=.6, seed=8, inset=.03)
    oct8 = 13 if lod == 1 else 8                                   # an octagon in LOD 1, too, like the lid
    # the rim is hollowed after the plug of the lid and falls away below its rings; the stem stands in an open bronze socket
    p.lathe([(1.06, 0), (1.5, 0), (1.62, .1), (1.62, .19), (1.27, .24), (1.24, .3), (1.2, .3), (1.06, .2)], STONE_L, (0, wh - .02, 0), oct8, a0=22.5, a1=382.5, closed=True, keep=True)
    p.lathe([(1.12, -.1), (1.12, 0), (.25, .01), (.25, -.1)], "glow_cyan", (0, wh + .1, 0), oct8, a0=22.5, a1=382.5, closed=True, keep=lod < 2)
    p.lathe([(.29, .05), (.29, 1.27), (.27, 1.3), (.216, 1.3), (.216, .14), (0, .14)], BRONZE_D, (0, 0, 0), oct8)
    ly = wh + .3
    rv = m.reveal((0, ly, 0))
    rv.lathe([(1.0, -.14), (1.2, 0), (1.5, 0), (1.54, .1), (1.46, .2), (1.12, .42), (.62, .62), (.3, .68), (0, .68)], BRONZE, (0, ly, 0), 8, a0=22.5, a1=382.5)
    for i in range(8):
        a = math.radians(45 * i + 22.5)
        d = Vector((math.sin(a), 0, math.cos(a)))
        rv.sweep([d * r + Vector((0, ly + y, 0)) for r, y in ((1.6, .1), (1.52, .22), (1.18, .45), (.66, .66), (.34, .72))], [(-.06, -.05), (.06, -.05), (.06, .05), (-.06, .05)], BRONZE_D, up=(0, 1, 0))
        if i % 2 == 0:
            K.mooring_ring(rv, trs(d * 1.2 + Vector((0, ly + .18, 0)), (0, 45 * i + 22.5, 0)) @ trs((0, 0, .12)), 0, 0, .34, False)
    rv.lathe([(.34, .66), (.36, .8), (.2, .9), (.14, 1.1), (.24, 1.22), (.14, 1.36), (0, 1.42)], PATINA, (0, ly, 0), 8)
    rv.lathe([(.16, 1.16), (.27, 1.22), (.16, 1.3)], "glow_amber", (0, ly, 0), 8)
    rv.lathe([(.2, -1.3), (.2, -.1), (.34, .0)], BRONZE_D, (0, ly, 0), 8)
    # overgrowth: a root like a fallen trunk comes over the wall and drinks from the well
    limb(p, catmull([(-4.55, -.3, -1.1), (-4.5, .7, -1.0), (-4.15, 1.85, -.85), (-3.4, 1.75, -.6), (-2.6, .75, -.35), (-2.0, .72, -.2), (-1.66, 1.0, -.2), (-1.53, 1.2, -.27)]), .36, .13, 1, 8)
    limb(p, catmull([(-3.0, 1.2, -.5), (-2.7, .5, .3), (-2.2, .3, 1.2), (-1.5, .3, 2.0), (-.6, .15, 2.5)]), .2, .07, 2, 6)
    limb(p, catmull([(-2.7, .8, -.4), (-2.5, .35, -1.2), (-1.7, .3, -2.0), (-1.5, .1, -2.9)]), .18, .07, 3, 6)
    limb(p, catmull([(-4.2, 1.85, -.9), (-4.05, 1.9, -1.9), (-3.95, 1.4, -2.5), (-4.4, .7, -2.3), (-4.55, -.1, -2.4)]), .2, .1, 4, 6)
    limb(p, catmull([(-4.2, 1.8, -.8), (-4.42, 1.88, .2), (-4.58, 1.1, .9), (-4.62, .3, 1.0), (-4.6, -.2, 1.3)]), .18, .09, 5, 6)
    creeper(p, Wrap(ol), [(4.5, 1.4), (4.62, .9), (4.55, .4), (4.6, -.1)], .17, .1, 61, off=.12, shoots=1, head=[(-.4, .4, -3.1), (-.55, 1.5, -3.55), (-.3, 1.95, -4.05)])
    clump(p, (-3.9, 2.05, -1.5), .6, 1, 22)
    clump(p, (-4.15, 1.95, .45), .42, 2, 14)
    clump(p, (3.75, 1.1, -2.7), .62, 3, 20)
    clump(p, (.6, 1.9, -4.0), .4, 4, 14)
    for i in (5, 6, 7, 0):
        a, b = ci[i], ci[(i + 1) % 8]
        f = K.wall_frame((a + b) / 2 + (a + b).normalized() * .24, a + b)
        w = (b - a).length
        hang(p, f, -w / 2 + .3, w / 2 - .3 - (.6 if i == 0 else 0), cy + ch + .3, 1.5, .62, .29, i)
    fern(p, (2.2, .12, 2.5), .85, 9, TEAL, 8)
    fern(p, (-2.6, .12, 2.6), .7, 2)
    fern(p, (1.7, .12, -2.3), .65, 3)
    fern(p, (-.3, .12, -2.5), .6, 4, TEAL)
    shrooms(p, (3.35, .12, 1.4), 4, .6, .32, .32, 8)
    shrooms(p, (-3.3, .12, 1.3), 3, .5, .28, .25, 6, "sediment")
    K.rubble(p, (3.1, .1, -2.7), (.8, .8), 9, .5, seed=6)
    out = trs((0, 0, .07))                                         # moss hangs in front of the coping, not in its face
    K.moss_edge(p, F[7] @ out, -1.0, 1.0, h + .2, -.37, .7, .3, 2)
    K.moss_edge(p, F[1] @ out, -1.0, 1.0, h + .2, -.37, .6, .3, 3)
    K.moss_edge(p, F[4] @ out, -1.2, 1.2, h + .2, -.37, .6, .3, 4)
    # collision
    m.col_box((0, -1.47, 0), (9.0, 3.2, 9.0))
    zc = 4.35 - th / 2
    m.col_box((-zc, h / 2 + .05, 0), (th, h + .2, 5.5))
    m.col_box((0, h / 2 + .05, -zc), (5.5, h + .2, th))
    m.col_box((zc, h / 2 + .05, .9), (th, h + .2, 3.7))
    m.col_box((0, .75, 0), (2.7, 1.5, 2.7))
    rest = m.col()
    for i in (1, 5, 7):
        f, w = fr[i]
        rest.add(K.geo_box(), STONE, f @ trs((0, h / 2 + .05, -th / 2), (0, 0, 0), (w, h + .2, th)))
    for s in (-1, 1):
        m.col_box((s * 1.95, h / 2 + .05, zc), (1.6, h + .2, th), into=rest)
    for i, c in enumerate(ci):
        if i not in broke:
            m.col_box((c.x, cy + ch / 2, c.z), (.5, ch, .5), into=rest)
