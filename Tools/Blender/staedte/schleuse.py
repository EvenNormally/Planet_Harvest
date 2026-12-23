"""Lock town (Schleusenstadt): eleven ruins of the lock staircase. Hydraulic engineering in stone and bronze: sluices with
racks, gears, chains, hand wheels, bronze plate roofs and terraces with flat roofs.

Every function builds one model in Unity space (metres, y up, front +z, origin on the ground line); see KIT_READY.md.
Rules of the game code this module keeps to:
  * _Reveal: rest pose; "rise" along +y, "turn" about the vertical axis through the pivot, nothing else;
  * all water lines of a model lie in one height band (the animation lights them by height, in three steps);
  * COL_ bodies are single solid blocks (walls one by one), so the digging rules can read the masonry from them.
"""
import math

import st_kit as K
from st_kit import (BACK, BRONZE, BRONZE_D, FRONT, LEFT, PATINA, RIGHT, STONE, STONE_D, STONE_DEEP, STONE_L, STONE_W, WOOD, WOOD_D,
                    Matrix, Opening, Vector, cur_lod, edges_of, model, outline_rect, ruin_top, trs, wall_frame)

DEEP = -3.05
Z = (0, 0, 1)


# ------------------------------------------------------------------ helpers
def shift(ol, x=0.0, z=0.0):
    return [(a + x, b + z) for a, b in ol]


def rect(x0, x1, z0, z1):
    """Outline from absolute limits (edge order as outline_rect)."""
    return [(x0, z1), (x1, z1), (x1, z0), (x0, z0)]


def face(x, z, normal, y=0.0):
    return wall_frame((x, y, z), normal)


def solid(m, x0, x1, y0, y1, z0, z1, into=None):
    """Collision block from absolute limits."""
    return m.col_box(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2), (x1 - x0, y1 - y0, z1 - z0), into=into)


def room_colliders(m, x0, x1, z0, z1, h, t, door):
    """Five blocks round a room with one front door (door.x in model x): back, left, right, front pieces. Returns a sixth,
    loose body with the lintel; everything small goes in there (it collides, but is no masonry for the digging rules)."""
    solid(m, x0, x1, 0, h, z0, z0 + t)
    solid(m, x0, x0 + t, 0, h, z0, z1)
    solid(m, x1 - t, x1, 0, h, z0, z1)
    solid(m, x0, door.x - door.w / 2, 0, h, z1 - t, z1)
    solid(m, door.x + door.w / 2, x1, 0, h, z1 - t, z1)
    return solid(m, door.x - door.w / 2, door.x + door.w / 2, door.y + door.h, h, z1 - t, z1)


def stair_mass(m, S, width, rise, run, start=0.0, extra=0.0, into=None):
    """Collision body below a K.stairs() flight from `start` metres on, with a landing of `extra` metres at its head."""
    c = into or m.col()
    end = [(run + extra, 0), (run + extra, rise), (run, rise)] if extra else [(run, 0), (run, rise)]
    return c.add(K.geo_prism([(start, 0)] + end + ([(start, rise * start / run)] if start else []), -width / 2, width / 2), STONE,
                 S @ K.frame((0, 0, 0), (0, 0, -1), (0, 1, 0), (1, 0, 0)))


def low_ramp(S, width, rise, run, upto, c):
    """The foot of the same flight, kept in a loose body (stair_mass() must fill its bounds)."""
    c.add(K.geo_prism([(0, 0), (upto, 0), (upto, rise * upto / run)], -width / 2, width / 2), STONE,
          S @ K.frame((0, 0, 0), (0, 0, -1), (0, 1, 0), (1, 0, 0)))


def cutout(o):
    """The same opening for the wall behind a door: open down to the ground, so that no thin course is left under the sill
    (it would lie in the top of the footing)."""
    return Opening(o.x, 0, o.w, o.h + o.y, o.c)


def walls(p, ol, y0, y1, openings=None, tops=None, thick=0.6, seed=0, per=None, **kw):
    """K.walls() with own arguments for single edges: per = {edge: {argument of K.masonry(): value}}, also y0 and y1."""
    fr = edges_of(ol)
    for i, (m, w) in enumerate(fr):
        a = dict(kw, thick=thick, seed=seed * 17 + i, openings=(openings or {}).get(i, ()), top=(tops or {}).get(i), y0=y0, y1=y1)
        a.update((per or {}).get(i, {}))
        K.masonry(p, m, -w / 2, w / 2, **a)
    return fr


def quoins(p, ol, y0, y1, size=(0.75, 0.45), h=0.62, proud=0.09, seed=0, spans=None, gap=.028):
    """K.quoins(), every corner with its own range of heights: spans = {corner: (from, to)}, (0, 0) leaves the corner out. With
    the courses of the wall (same h) their joints lie in the joints of the stones."""
    n, rows, r = len(ol), max(1, int(round((y1 - y0) / h))), K.rng("quoin", seed)
    for i in range(n):
        q = Vector((ol[i][0], 0, ol[i][1]))
        dn = (Vector((ol[(i + 1) % n][0], 0, ol[(i + 1) % n][1])) - q).normalized()
        dp = (Vector((ol[i - 1][0], 0, ol[i - 1][1])) - q).normalized()
        lo, hi = (spans or {}).get(i, (y0, y1))
        if cur_lod():
            hi = min(hi, y1 - .03)                           # ends below the profile of the crown
            lo -= .02 if lo == y0 > .5 else 0                # not in one plane with the underside of an upper wall
            if hi - lo > .3:
                c = (size[0] + size[1]) / 2
                p.add(K.geo_box(), STONE_L, K.frame(q + (dn + dp) * (c / 2 - proud) + Vector((0, (lo + hi) / 2, 0)), dn * c, (0, hi - lo, 0), dp * c), 1.0, None, True)
            continue
        for k in range(rows):
            a, b = y0 + (y1 - y0) * k / rows, y0 + (y1 - y0) * (k + 1) / rows
            la, lb = (size[0], size[1]) if k % 2 else (size[1], size[0])
            pr, col, tn = proud * r.uniform(.7, 1.2), STONE_L if r.random() < .7 else STONE, r.uniform(.9, 1.08)
            if lo <= (a + b) / 2 <= hi:
                F = K.frame(q + dn * (la / 2 - pr) + dp * (lb / 2 - pr) + Vector((0, (a + b) / 2, 0)), dn, (0, 1, 0), dp)
                p.add(K.geo_box(), col, F @ Matrix.Diagonal((la, b - a - gap, lb, 1)), tn, [.5] * 6, True)


def frame_core(p, m, o, band, z0, z1, g=0.05):
    """Mortar core in the head of a K.gate_frame() that stands free: joins the single stones and closes their joints."""
    if cur_lod():
        return
    inn, out = o.outline(g)[1:5], o.outline(band - g)[1:5]
    v = [(*q, z) for a, b in zip(inn, out) for q, z in ((a, z0), (b, z0), (b, z1), (a, z1))]
    e = 4 * len(inn) - 4
    p.add((v, [(0, 1, 2, 3), (e + 3, e + 2, e + 1, e)] + [(i + s, i + 4 + s, i + 4 + (s + 1) % 4, i + (s + 1) % 4) for i in range(0, e, 4) for s in range(4)]),
          STONE_D, m, 1.0, None, True)


def gear(p, m, r, teeth=14, t=0.22, color=BRONZE, hub=BRONZE_D, spokes=5, phase=0.0, keep=True):
    """Spur gear in the xy plane of m, centred on its origin (axle = z)."""
    lod = cur_lod()
    if lod == 2:
        p.lathe([(r, -t / 2), (r, t / 2)], color, (0, 0, 0), 14, m=m, axis=Z, keep=keep)
        return
    ri, ro = r * 0.70, r * 0.90
    p.lathe([(ro, -t / 2), (ro, t / 2), (ri, t / 2), (ri, -t / 2)], color, (0, 0, 0), 16, closed=True, m=m, axis=Z, keep=keep)
    p.lathe([(r * .26, -t * .8), (r * .26, t * .55), (r * .15, t * .95)], hub, (0, 0, 0), 8, m=m, axis=Z, keep=keep)
    for k in range(spokes):
        a = 2 * math.pi * (k + phase) / spokes
        d = Vector((math.cos(a), math.sin(a), 0))
        p.beam(d * r * .15, d * r * .74, r * .16, t * .6, color, up=Z, m=m, keep=keep)
    for k in range(teeth if lod == 0 else 0):
        a = 2 * math.pi * (k + phase) / teeth
        w = math.pi * r / teeth * 0.5
        c, s = math.cos(a), math.sin(a)
        q = [(ro * .97, -w), (r * 1.06, -w * .55), (r * 1.06, w * .55), (ro * .97, w)]
        d = t * (.45 - .025 * (teeth % 5))                   # wheels that mesh have teeth of different thickness
        p.prism([(x * c - y * s, x * s + y * c) for x, y in q], -d, d, color, m, keep=keep, back=True)


def handwheel(p, m, r=0.45, out=0.35):
    """Hand wheel on a stub axle in front of a wall frame."""
    if cur_lod() == 2:
        return
    p.rod((0, 0, -.06), (0, 0, out + .06), r * .13, BRONZE_D, 6, m=m, keep=True)
    p.torus((0, 0, out), Z, r, r * .1, BRONZE, 12, 4, m=m)
    for k in range(4):
        a = math.pi * (k / 4 + .1)
        d = Vector((math.cos(a), math.sin(a), 0)) * r
        p.beam(Vector((0, 0, out)) - d, Vector((0, 0, out)) + d, r * .1, r * (.07 + .016 * k), BRONZE_D, up=Z, m=m)


def rack(p, m, x, y0, y1, z, w=0.22, side=1, color=BRONZE_D):
    """Toothed bar of a sluice, teeth towards `side`."""
    p.box((x, (y0 + y1) / 2, z), (w - .02, y1 - y0, w * .8), color, m=m, keep=True)
    if cur_lod() == 0:
        n = int((y1 - y0) / .24)
        for k in range(n):
            p.box((x + side * (w / 2 + .04), y0 + (k + .5) * (y1 - y0) / n, z), (.1, .11, w * .7), BRONZE, m=m)


def panel(p, m, w, h, c=0.0, t=0.14, rows=3, posts=2, brace=True, side=0, tone=WOOD, trim=BRONZE, post=0.03):
    """Sluice or gate panel, timber sheets (tone) in a riveted bronze frame, both sides ribbed: lower left corner at the origin of m, middle plane z = 0.
    c = chamfer of the upper corners (side -1 left, 1 right, 0 both); post = how much thicker the posts are than the rails."""
    poly = [(0, 0), (w, 0)] + ([(w, h - c), (w - c, h)] if c and side >= 0 else [(w, h)]) + \
           ([(c, h), (0, h - c)] if c and side <= 0 else [(0, h)])
    top = h - c
    if cur_lod() or rows < 2:
        p.prism(K.poly_inset(poly, .02), -t / 2, t / 2, tone, m, 0.02, 0.02, keep=True)
    else:                                                    # single sheets: every one weathers differently
        ro = K.rng("panel", round(w, 2), round(h, 2))
        cols = max(1, posts - 1)
        for i in range(cols):
            for k in range(rows):
                x0, x1, y0, y1 = max(.02, w * i / cols), min(w - .02, w * (i + 1) / cols), max(.02, top * k / rows), min(top - .02, top * (k + 1) / rows)
                alt = WOOD_D if tone == WOOD else BRONZE
                x0, x1, y0, y1 = x0 + .003, x1 - .003, y0 + .003, y1 - .003      # the joints lie under rails and posts
                p.prism([(x0, y0), (x1, y0), (x1, y1), (x0, y1)], -t / 2 + ro.uniform(0, .02), t / 2 - ro.uniform(0, .02), alt if ro.random() < .35 else tone, m,
                        tint=ro.uniform(.85, 1.2), keep=True)
        if c:
            p.prism([(min(w - .03, max(.03, x)), min(h - .03, max(y, top - .06))) for x, y in poly], -t / 2 + .024, t / 2 - .024, tone, m, tint=1.1, keep=True)
    if cur_lod() == 2:
        return
    b, d = 0.16, t + 0.16
    for k in range(rows + 1):
        y = b / 2 + (top - b) * k / rows
        p.box((w / 2, y, 0), (w + .02, b, d), trim, m=m, keep=True)
    for k in range(posts):
        x = b / 2 + (w - b) * k / max(1, posts - 1)
        p.box((x, top / 2, 0), (b, top - .02, d + post), trim, m=m, keep=True)
    if c:
        p.box((w / 2 + (-c / 2 if side > 0 else c / 2 if side < 0 else 0), h - b / 2, 0), (w - c * (1 if side else 2), b, d), trim, m=m)
        if side >= 0:
            p.beam((w - .06, top, 0), (w - c - .02, h - .07, 0), d - .016, b, trim, up=(1, 1, 0), m=m)
        if side <= 0:
            p.beam((.06, top, 0), (c + .02, h - .07, 0), d - .016, b, trim, up=(-1, 1, 0), m=m)
    if brace:
        for k in range(rows):
            y0, y1 = top * k / rows + .13, top * (k + 1) / rows - .13
            a, e = (.16, w - .16) if (k + (side > 0)) % 2 else (w - .16, .16)
            p.beam((a, y0, 0), (e, y1, 0), t + .08, .1, BRONZE_D, up=(0, 1, 0), m=m)
    if cur_lod() == 0:
        for k in range(rows + 1):
            y = b / 2 + (top - b) * k / rows
            for x in (b / 2, w - b / 2):
                for s in (1, -1):
                    p.lathe([(.065, -.03), (0, .05)], BRONZE, (x, y, s * (d / 2 + .012)), 4, m=m, axis=(0, 0, s))


def lock_post(p, pos, h=1.8, s=1.0, base_to=None, m=None, glass=True, seed=0):
    """The bronze-shouldered lamp post of the locks (reference 03): chamfered stone foot, bronze mantle with a dead lamp
    slit on every side, cut cap."""
    M = (m or Matrix.Identity(4)) @ Matrix.Translation(Vector(pos))
    a, c = s / 2, s * .16

    def ring(k, y, cc=c):
        return [(x, y, z) for x, z in reversed(outline_rect(a * k, a * k, cc * k))]
    if cur_lod() == 2:
        p.box((0, h * .38, 0), (s * .95, h * .76, s * .95), STONE_L, m=M, keep=True)
        p.loft([[(x * k, y, z * k) for x, z in ((-a, -a), (a, -a), (a, a), (-a, a))] for k, y in ((1.12, h * .74), (.7, h))], BRONZE, M, keep=True)
        return
    if base_to is not None:
        p.box((0, (base_to - pos[1]) / 2 + .02, 0), (s * 1.12, pos[1] - base_to, s * 1.12), STONE_D, m=M, keep=True)
    p.loft([ring(1.08, 0), ring(1.08, h * .1), ring(.92, h * .16), ring(.86, h * .55)], STONE_L, M, keep=True)
    p.loft([ring(1.0, h * .40), ring(1.0, h * .72), ring(.92, h * .78)], BRONZE_D, M, keep=True)
    p.loft([ring(1.18, h * .74), ring(1.18, h * .86), ring(.74, h)], BRONZE, M, keep=True)
    if cur_lod() == 0:
        for k in range(4):
            F = M @ trs((0, 0, 0), (0, 90 * k, 0))
            if glass:
                p.box((0, h * .46, a * 1.0), (s * .26, h * .44, .07), "glass", m=F)
            for x in (-1, 1):
                p.box((x * s * .19, h * .46, a * 1.0), (s * .09, h * .5, .13), BRONZE, m=F)
    elif glass:
        for k in range(4):
            x, y0, y1, z = s * .14, h * .26, h * .68, a + .02
            p.sheet((-x, y0, z), (x, y0, z), (x, y1, z), (-x, y1, z), "glass", .08, M @ trs((0, 0, 0), (0, 90 * k, 0)))


def railing(p, pts, h=0.95, gap=1.5, seed=0, lost=0.18):
    """Bronze railing along a polyline at floor height, posts and pieces of the hand rail are missing."""
    if cur_lod() == 2:
        return
    r = K.rng("rail", seed)
    for i, (a, b) in enumerate(zip(pts, pts[1:])):
        a, b = Vector(a), Vector(b)
        n = max(1, int(round((b - a).length / gap)))
        q = [a.lerp(b, k / n) for k in range(n + 1)]
        ok = [r.random() > lost for _ in q]
        if len(pts) > 2:                                     # shared corner posts stay
            ok[0] = ok[0] or i > 0
            ok[-1] = ok[-1] or i < len(pts) - 2
        for k, c in enumerate(q):
            if i and not k:
                continue
            top = h if ok[k] else h * r.uniform(.25, .7)
            p.box(c + Vector((0, top / 2, 0)), (.13, top, .13), BRONZE_D, (0, 0, 0 if ok[k] else r.uniform(-9, 9)))
            if ok[k] and cur_lod() == 0:
                p.box(c + Vector((0, h + .04, 0)), (.2, .1, .2), BRONZE)
        for k in range(n):
            if ok[k] and ok[k + 1]:
                up = Vector((0, h - .08 - .03 * (i % 2), 0))
                p.beam(q[k] + up, q[k + 1] + up, .08, .1, BRONZE)
                p.beam(q[k] + up * .5, q[k + 1] + up * .5, .05, .06, BRONZE_D)


def coping(p, m, x0, x1, y, depth=0.6, z=0.0, h=0.2, out=0.08, size=1.5, seed=0, skip=None, color=STONE_L, ch=0.0):
    """Row of cover stones on a wall crown (wall frame; z = outer face, depth = wall thickness below)."""
    r = K.rng("coping", seed, round(x0, 2), round(y, 2))
    n = max(1, int(round((x1 - x0) / size))) if cur_lod() < 2 or skip else 1
    cuts = [x0 + (x1 - x0) * k / n + (r.uniform(-.2, .2) * size if 0 < k < n else 0) for k in range(n + 1)]
    for a, b in zip(cuts, cuts[1:]):
        tilt, tn = r.uniform(-1, 1), r.uniform(.92, 1.07)
        if skip and skip((a + b) / 2):
            continue
        g = .02 if cur_lod() == 0 else .012
        p.box(((a + b) / 2, y + h / 2 - (K._step(m) if cur_lod() else 0), z - depth / 2), (b - a - g, h, depth + 2 * out), color, (0, 0, tilt if cur_lod() == 0 else 0), ch, m, tn, True)


def pipe(p, pts, r=0.28, color=BRONZE, flanges=(), n=8):
    p.tube(pts, r, r, color, n if cur_lod() < 2 else 5, keep=True)
    if cur_lod() < 2:
        for i, t in flanges:
            a, b = Vector(pts[i]), Vector(pts[i + 1])
            p.lathe([(r * 1.35, -.07), (r * 1.35, .07)], BRONZE_D, a.lerp(b, t), n, axis=b - a)


def sag(a, b, depth, n=6):
    a, b = Vector(a), Vector(b)
    return [a.lerp(b, k / n) - Vector((0, depth * 4 * (k / n) * (1 - k / n), 0)) for k in range(n + 1)]


def terrace(p, x0, x1, z0, z1, y, seed=0, size=1.5, cut=None, thick=0.4):
    """Flat roof: slab and paving, top at y."""
    g = .05 if cur_lod() == 0 else -.05                      # single slabs end inside the wall core, the far slab covers its crown
    x0, x1, z0, z1 = x0 + g, x1 - g, z0 + g, z1 - g
    p.plate(rect(x0, x1, z0, z1), y - thick, y - .06, STONE_D, keep=True)
    K.floor_slabs(p, x0, x1, z0, z1, y + .04, size, seed=seed, cut=cut)      # clear of the wall crowns below


def plate_roof(p, a, b, c, d, rows, cols, seed=0, skip=None, color=BRONZE_D, alt=PATINA, share=0.3):
    """K.sheet_roof() in bronze and patina; LOD 1 and 2 are thin, so that folded roofs show no slit along their ridges."""
    return K.sheet_roof(p, a, b, c, d, rows, cols, color, alt, share, .012 if cur_lod() else .07, skip=skip, seed=seed)


def plate_hood(p, r0, r1, rows, cols, skip=None, seed=0, ribs=True):
    """Faceted hood of bronze plates between two rings of points given as (outline, height), outline order front, right..."""
    (o0, y0), (o1, y1) = r0, r1
    n = len(o0)
    for i in range(n):
        j = (i + 1) % n
        a, b, c, d = (Vector((q[0], y, q[1])) for q, y in ((o0[i], y0), (o0[j], y0), (o1[j], y1), (o1[i], y1)))
        w = (b - a).length
        sk = (lambda u, v, i=i: skip(i, u, v)) if skip and any(skip(i, u, v) for u in (.2, .5, .8) for v in (.2, .5, .8)) else None
        if cur_lod() == 0:
            sk = sk or (lambda u, v: False)                  # closed plates: at the neck one looks on their upper ends
        plate_roof(p, a, b, c, d, rows, max(1, int(round(w / cols))), seed * 9 + i, sk)
        if ribs and cur_lod() < 2:
            e, up = (d - a).normalized(), Vector((a.x, 1.5, a.z))
            up = (up - e * up.dot(e)).normalized() * .01    # top above the plates, underside below their boards
            p.beam(a + e * .1 + up, d - e * .05 + up, .15, .24, BRONZE, up=up, keep=True)


def vault_roof(p, hx, hz, y, h, segs=8, cols=7, seed=0, skip=None, ribs=(), over=0.25):
    """Barrel roof of bronze plates along x; skip(u, strip) drops plates, ribs = x positions of the arches below."""
    if cur_lod() == 2:
        segs = 5

    def q(k, dx=0.0, g=0.0):
        a = math.pi * k / segs
        return Vector((dx, y + (h + g) * math.sin(a), (hz + g) * math.cos(a)))
    for k in range(segs):
        s = (lambda u, v, k=k: skip(u, k / segs + .5 / segs)) if skip else None
        L = hx + over - (.012 * (k % 2) if cur_lod() == 2 else 0)
        used = s and any(s((i + .5) / 9, .5) for i in range(9))
        plate_roof(p, q(k, -L), q(k, L), q(k + 1, L), q(k + 1, -L), 1, cols, seed * 11 + k, s if used else None)
    if cur_lod() < 2:
        for x in ribs:
            p.sweep([q(k / 8 * segs, x, -.12) for k in range(9)], [(-.1, -.12), (.1, -.12), (.1, .1), (-.1, .1)], BRONZE, up=(1, 0, 0), keep=True)


def course(p, ol, y, spans=None, scale=1.0, seed=0, piece=2.2):
    """Stone profile round an outline like K.moulding(), but interrupted alike in every LOD: spans = {edge: [(x0, x1), ...]},
    an empty list drops the edge."""
    spans = spans or {}
    K.moulding(p, ol, y, scale=scale, seed=seed, piece=piece, skip=lambda i, x: i in spans)
    ro = K.rng("course", seed, round(y, 2))
    prof = [(u * scale, v * scale) for u, v in K.STONE_PROFILE]
    for i, (f, w) in enumerate(edges_of(ol, y)):
        for a, b in spans.get(i, ()):
            o = .24 * scale - (.012 if cur_lod() else 0)              # far away: ends inside the strip of the next side
            a, b = a - (o if a <= -w / 2 + .01 else 0), b + (o if b >= w / 2 - .01 else 0)
            f = f @ trs((0, -.004 - K._step(f) + (.03 if cur_lod() == 2 else 0), 0))                 # tops of two sides never lie in one plane at the corner
            n = max(1, int(round((b - a) / piece))) if cur_lod() == 0 else 1
            for k in range(n):
                g = .012 if cur_lod() == 0 else 0
                p.prism(prof, -(a + (b - a) * (k + 1) / n) + g, -(a + (b - a) * k / n) - g, STONE_L,
                        f @ K.frame((0, 0, 0), (0, 0, 1), (0, 1, 0), (-1, 0, 0)), tint=ro.uniform(.92, 1.06), keep=True)


def ring(m, ol, y, spans=None, waves=(), warp=None, amp=.09, **kw):
    """The three water lines round an outline like K.water_ring(), interrupted alike in every LOD (spans as in course())."""
    spans = spans or {}

    def run():
        for i, (f, w) in enumerate(edges_of(ol)):
            for a, b in spans.get(i, [(-w / 2, w / 2)]):
                K.water_lines(m, f, a, b, y, amp=amp if i in waves else 0.0, **kw)
    if warp:
        with m.main.warp(warp):
            run()
    else:
        run()


def door_step(p, x, z, w=2.2, y=0.14, d=0.6):
    p.box((x, (y + DEEP) / 2, z + d / 2), (w, y - DEEP, d), STONE_L, keep=True)


# ------------------------------------------------------------------ lock chamber
@model("Lock_Chamber", size=(22, 10), height=7, bury=3.6, reveal=("rise", 1.7), budget=16000,
       interior=[(0, 2.55, 0, 18.4, 4.7, 5.2)])
def chamber(m):
    p, hx, hz, T, H = m.main, 10.7, 4.66, 1.8, 5.3
    zi = hz - T
    ol = outline_rect(hx, hz)
    F, Bk = face(0, hz, (0, 0, 1)), face(0, -hz, (0, 0, -1))
    door = Opening(0, .12, 2.3, 3.0, .75)
    cul = [Opening(s * 5.6, .65, 1.7, 1.8, .5) for s in (-1, 1)]
    K.foundation(p, ol, .12, seed=4)
    # breach in the back wall at model x = +4.4 (frame x = -model x)
    br = lambda x: 9.0 if abs(x + 4.4) > 2.5 else 1.5 + 3.6 * (abs(x + 4.4) / 2.5) ** 1.6
    big = dict(course=.88, block=2.1, back="stones")
    outer = Opening(0, .12, 2.3 + .44, 3.0 + .22, .85)
    # front wall in five lengths: behind the two paddles the stones stay behind the wall face, there the leaf runs past them
    wide = [Opening(o.x, o.y, o.w + .4, o.h + .2, o.c + .12) for o in cul]     # the frames lie in the wall
    cuts = [-hx, -6.8, -4.4, 4.4, 6.8, hx]
    for k, (a, b) in enumerate(zip(cuts, cuts[1:])):
        flat = dict(proud=-.08, recess=.11) if k % 2 else {}
        K.masonry(p, F, a, b, 0, H, T, [[], wide[:1], [outer], wide[1:], []][k], None, seed=18 + 40 * k, **big, **flat)
    for x in cuts[1:-1]:                                     # closes the joint behind the guide rails
        p.box((x + (.035 if x in (-6.8, 4.4) else -.035), H / 2 - .02, hz - T / 2), (.24, H - .1, T - .31), STONE_D, keep=True)
    K.masonry(p, Bk, -hx, hx, 0, H, T, [], br, seed=12, **big)
    for s in (1, -1):                                        # dressed ends of both walls
        for z in (hz - T / 2, -hz + T / 2):
            K.masonry(p, face(s * (hx + .03), z, (s, 0, 0)), -T / 2, T / 2, 0, H, .1, course=.88, block=1.3, back=None, color=STONE_L, alt=STONE, seed=20 + s)
    K.gate_frame(p, F, door, rings=2, depth=.7, seed=4)
    K.gate_frame(p, face(0, zi, (0, 0, -1)), outer, band=.36, depth=.5, seed=4)
    for o in cul:
        p.prism(o.outline(.26), -T + .35, -.45, "dark", F, keep=True)
        K.gate_frame(p, F, o, .2, -.05, .5, seed=5, sill=False)
        p.box((o.x, .53, hz - .16), (2.06, .2, .26), STONE_L, keep=True)
    # crown: profile outside, cover stones, pavement of the walkway comes from the wall tops
    notch = [(-hx, -5.86), (-5.34, 5.34), (5.86, hx)]        # the racks of the paddles rise through the cornice
    course(p, ol, H - .3, {LEFT: [], RIGHT: [], FRONT: notch, BACK: [(-hx, -7.0), (-1.8, hx)]}, seed=6)
    coping(p, face(0, zi, (0, 0, -1)), -hx + 1.9, hx - 1.9, H - .02, .55, .1, seed=1)
    coping(p, face(0, -zi, (0, 0, 1)), -hx + 1.9, hx - 1.9, H - .02, .55, .1, seed=2, skip=lambda x: abs(x - 4.4) < 2.7)
    ring(m, ol, 3.95, {LEFT: [], RIGHT: [], FRONT: [(-hx, -6.76), (-4.44, 4.44), (6.76, hx)], BACK: [(-hx, -7.0), (-1.9, hx)]}, (FRONT, BACK), step=.4)
    for z, n in ((zi, (0, 0, -1)), (-zi, (0, 0, 1))):       # the water stood here: plain lines inside the chamber
        K.water_lines(m, face(0, z, n), -7.4, 7.4, 3.95, .06, band=False, step=1.0, skip=lambda x, z=z: z < 0 and abs(x - 4.4) < 2.6)
    # corner posts
    for sx in (-1, 1):
        for sz in (-1, 1):
            lock_post(p, (sx * (hx - .95), H, sz * (hz - T / 2)), 1.75, 1.45, seed=sx + sz)
    # upstream gate: two leaves meet in a point towards -x, one of them ajar
    for s, tip in ((1, (-10.35, 0.0)), (-1, (-9.35, -.35))):
        a, b = Vector((-9.0, .12, s * (zi - .05))), Vector((tip[0], .12, tip[1]))
        d = b - a
        X = d.normalized()
        panel(p, K.frame(a, X, (0, 1, 0), X.cross(Vector((0, 1, 0)))), d.length, 4.5, rows=4, posts=3)
        p.rod((-9.0, .1, s * (zi - .08)), (-9.0, 4.95, s * (zi - .08)), .25, BRONZE, 8, keep=cur_lod() < 2)
        p.beam((-9.0, 4.75, s * (zi - .1)), (-10.6, 5.6, s * (zi + .9)), .16, .16, BRONZE_D)
    # downstream gate: one leaf folded into its recess, the other one lies in the chamber
    panel(p, K.frame((9.4, .12, zi - .27), (-1, 0, 0), (0, 1, 0), (0, 0, -1)), 2.9, 4.4, rows=3, posts=3)
    p.rod((9.45, .1, zi - .24), (9.45, 4.9, zi - .24), .2, BRONZE, 8, keep=cur_lod() < 2)
    panel(p, trs((3.4, .45, 2.45), (-84, 8, 5)), 2.9, 4.2, rows=3, posts=3)
    # stair from the floor to the walkway along the back wall
    S = wall_frame((-.6, .1, -zi + .72), (1, 0, 0))
    K.stairs(p, S, 1.4, H - .1, 6.6, seed=3, riser=.27)
    p.box((-7.7, H / 2 - .02, -zi + .72), (1.0, H, 1.36), STONE, keep=True)
    # winding gear over the two paddles
    rv = m.reveal((0, .6, hz))
    for s in (-1, 1):
        x = s * 5.6
        for e in (-1, 1):
            p.box((x + e * 1.16, 2.55, hz + .16), (.2, 4.9, .3), BRONZE_D, keep=cur_lod() < 2)
        panel(rv, trs((x - 1.02, .5, hz + .2)), 2.04, 2.15, rows=2, posts=3, brace=False, tone=BRONZE_D)
        rack(rv, None, x, 2.6, 6.1, hz + .22, side=-s)
        for e in (-1, 1):                                    # cross head: the rack runs through its slot
            p.box((x + e * .815, 4.98, hz + .22), (1.07, .3, .5), BRONZE, keep=cur_lod() < 2)
        p.box((x, 4.98, hz + .4), (.8, .24, .1), BRONZE, keep=cur_lod() < 2)
        g1, g2 = x - s * .88, x - s * 1.78                   # the big wheel clears the teeth of the rack
        gear(p, trs((g1, H + .72, hz + .2)), .62, 12, .2, phase=.3)
        gear(p, trs((g2, H + .5, hz + .2)), .36, 8, .2, BRONZE_D, spokes=4)
        for gx, gy in ((g1, H + .72), (g2, H + .5)):
            p.box((gx, H + .35, hz - .3), (.34, .9, .5), STONE_L, ch=.04, keep=True)
            p.rod((gx, gy, hz - .15), (gx, gy, hz + .22), .07, BRONZE_D, 6, keep=True)
        handwheel(p, trs((g2, H + .5, hz + .08)), .42, .42)
    # capstan on the front walkway, railing, mooring rings, pawl chain
    p.lathe([(.5, 0), (.5, .1), (.3, .2), (.24, .7), (.42, .8), (.42, .95), (0, 1.02)], BRONZE, (2.3, H, hz - .9), 10, keep=cur_lod() < 2)
    for k in range(4):
        d = Vector((math.cos(k * math.pi / 2 + .4), 0, math.sin(k * math.pi / 2 + .4)))
        p.beam(Vector((2.3, H + .87, hz - .9)) + d * .3, Vector((2.3, H + .87, hz - .9)) + d * 1.05, .09, .09, WOOD)
    railing(p, [(-8.4, H + .16, zi + .1), (-1.2, H + .16, zi + .1)], seed=5)
    railing(p, [(3.4, H + .16, zi + .1), (8.4, H + .16, zi + .1)], seed=8)
    for x in (-3.0, 3.0):
        K.mooring_ring(p, F, x, 2.0, .95)
    # floor, silt, debris, plants
    K.floor_slabs(p, -hx + .1, hx - .1, -zi, zi, .15, 2.7, seed=5)
    K.sand_drift(p, (-6.6, .05, 1.5), (5.2, .8, 2.6), 2)
    K.sand_drift(p, (8.9, .05, .4), (3.0, .5, 4.2), 4)
    K.rubble(p, (4.3, .15, -1.9), (2.3, .9), 15, .85, seed=6)
    K.roots(p, Bk, -1.7, H, 3.9, .17, 3, 4)
    K.roots(p, face(0, zi, (0, 0, -1)), -6.2, H, 3.0, .13, 3, 7)
    K.vines(p, F, 7.6, 9.6, H, 3.0, .8, .28, 3, leaf=.38)
    K.vines(p, F, -9.8, -8.6, H, 2.2, .8, .28, 6, leaf=.38)
    K.vines(p, Bk, 2.6, 5.4, H, 3.2, .7, .19, 9, leaf=.4)
    K.moss_edge(p, F, -9.5, 9.5, H + .12, -.2, .4, seed=3)
    K.broad_plant(p, (7.9, .15, 1.9), 1.0, 7, 3)
    K.broad_plant(p, (-7.6, .48, 1.6), .88, 6, 7)
    # collision
    solid(m, -hx, -1.15, 0, H, zi, hz)
    solid(m, 1.15, hx, 0, H, zi, hz)
    solid(m, -hx, 1.9, 0, H, -hz, -zi)
    solid(m, 6.9, hx, 0, H, -hz, -zi)
    solid(m, 1.9, 6.9, 0, 2.0, -hz, -zi)
    stair_mass(m, S, 1.4, H - .1, 6.6, 2.1, 1.0)
    c = solid(m, -9.6, -9.0, 0, 4.6, .9, zi)
    solid(m, -1.15, 1.15, 3.12, H, zi, hz, c)
    low_ramp(S, 1.4, H - .1, 6.6, 2.1, c)
    solid(m, -hx, hx, -.5, .15, -zi, zi, c)


# ------------------------------------------------------------------ lock gate
@model("Lock_Gate", size=(10, 3), height=8, bury=4.0, reveal=("rise", 3.0), interior=[(0, 2.4, 0, 4.4, 4.5, 2.2)])
def gate(m):
    p, hz, cx, a, H = m.main, 1.22, 3.55, 1.2, 6.3
    K.foundation(p, outline_rect(cx + a, hz), .1, seed=2)
    for s in (-1, 1):
        ol = shift(outline_rect(a, hz), s * cx)
        lean = K.taper(.012, 0, s * cx, 0)
        tops = {} if s < 0 else {RIGHT: ruin_top(-hz, hz, 5.7, 4.75, 5), FRONT: lambda x: 6.6 - max(0, x + .2) * 1.7, BACK: lambda x: 6.6 - max(0, -x + .1) * 2.0}
        with p.warp(lean):
            inner = RIGHT if s < 0 else LEFT                 # side of the slot: flat stones, the leaf runs past them
            thin = {} if s < 0 else {FRONT: dict(thick=.3), BACK: dict(thick=.3)}      # room for the tilted lamp post
            walls(p, ol, 0, H, None, tops, .5, seed=17 + s, course=.7, block=1.35, per={inner: dict(proud=.02, thick=.4 if s < 0 else .3), **thin})
            p.box((s * cx - (0 if s < 0 else .25), 2.5 if s > 0 else 3.1, 0), (1.5 if s < 0 else 1.1, 5.6 if s < 0 else 4.7, 1.6), STONE_D, keep=True)
            quoins(p, ol, 0, H, (.66, .47), .7, seed=s, spans={1: (5.75, 9), 2: (5.75, 9)} if s < 0 else {0: (5.75, 9), 1: (0, 4.8), 2: (0, 4.8), 3: (5.75, 9)})
            K.moulding(p, ol, .1, scale=.46, seed=4, skip=lambda i, x: i == inner)
            if s < 0:
                K.moulding(p, ol, H - .3, scale=.55, seed=3)
                p.plate(shift(outline_rect(a - .1, hz - .1), s * cx), H - .3, H - .02, STONE_L, keep=True)
        ring(m, ol, 3.85, {RIGHT if s < 0 else LEFT: []}, (FRONT, BACK), lean, .08)
    # head of the left pylon, the right one has lost its cap: it hangs over the breach
    lock_post(p, (-cx, H, 0), 1.72, 1.75)
    lock_post(p, (cx - .25, 5.15, 0), 1.5, 1.42, m=K.trs((cx, 5.15, 0), (0, 0, -16.5)) @ Matrix.Translation(Vector((-cx, -5.15, 0))))
    # chamfered frame in front of and behind the slot, machine deck above
    o = Opening(0, .1, 4.5, 5.0, 1.0)
    for z, n in ((hz, (0, 0, 1)), (-hz, (0, 0, -1))):
        K.gate_frame(p, face(0, z, n), o, band=.62, proud=.15, depth=.83, seed=int(z * 3))
        frame_core(p, face(0, z, n), o, .62, -.6, -.2)
        p.box((0, 5.995, z * .68), (5.1, .53, .7), STONE_L, ch=.05, keep=True)
    for sx in (-1, 1):                                       # guide rails of the slot
        for z in (-.31, .31):                                # 8 mm clear of the rivets of the leaf
            p.box((sx * 2.3, 2.96, z), (.22, 5.88, .16), BRONZE, keep=cur_lod() < 2)
    # lifting gear: two big wheels, pinion, shaft, chains to the gate
    for z in (.72, -.72):
        gear(p, trs((-1.0, 6.85, z)), .78, 16, .2, phase=.1)
        gear(p, trs((.42, 6.85, z)), .64, 13, .2, BRONZE_D, BRONZE, phase=.4)
        for x in (-1.0, .42):
            p.prism([(x - .35, 6.2), (x + .35, 6.2), (x + .2, 7.03), (x - .2, 7.03)], z * .72 - .07, z * .72 + .07, BRONZE_D)
    for x, r in ((-1.0, .2), (.42, .16)):                    # stub axles and chains on both sides, the leaf rises between them
        for q in (1, -1):
            p.rod((x, 6.85, q * .3), (x, 6.85, q * .95), r * .6, BRONZE_D, 8, keep=cur_lod() < 2)
            K.chain(p, [(x, 6.84, q * .365), (x, 4.9, q * .365)], .055, link=.32)
    handwheel(p, trs((1.55, 6.8, .55)), .5, .5)
    p.box((1.55, 6.5, .5), (.3, .9, .4), STONE_L, ch=.04)
    # the gate itself, wide bronze leaf with a sun crest
    rv = m.reveal((0, .15, 0))
    panel(rv, trs((-2.3, .15, 0)), 4.6, 4.6, c=.7, t=.16, rows=4, posts=5, post=-.02)
    for z in (.2, -.2):
        K.sun_sign(rv, trs((0, 2.95, z)), .85)
    # relics
    K.floor_slabs(p, -2.3, 2.3, -hz, hz, .12, 1.4, seed=5)
    K.mooring_ring(p, face(-cx, hz, (0, 0, 1)), 0, 2.2, .85)
    K.mooring_ring(p, face(cx, hz, (0, 0, 1)), -.1, 2.2, .85)
    F = face(0, hz, (0, 0, 1))
    K.vines(p, F, -4.6, -3.4, H, 2.6, 1.0, .12, 2, leaf=.32)
    K.vines(p, F, 1.2, 2.6, 6.24, 2.6, .8, .19, 3, leaf=.32)
    K.roots(p, face(cx + a, 0, (1, 0, 0)), .2, 4.9, 4.6, .13, 3, 5)
    K.roots(p, face(0, -hz, (0, 0, -1)), -3.6, 5.2, 4.3, .12, 3, 8)
    K.moss_edge(p, F, -2.4, 2.4, 6.27, -.35, .7, seed=6)
    K.rubble(p, (cx - 1.7, .1, -.86), (.7, .26), 6, .4, seed=2, sediment=False)
    K.sand_drift(p, (cx - 1.65, .08, -.84), (1.3, .22, .8), 3)      # behind the slot, clear of the leaf
    solid(m, -cx - a, -cx + a, 0, H, -hz, hz)
    solid(m, cx - a, cx + a, 0, 5.0, -hz, hz)
    solid(m, -2.4, 2.4, 5.1, 6.2, .45, hz)
    solid(m, -2.4, 2.4, 5.1, 6.2, -hz, -.45)
    solid(m, -2.4, 2.4, -.5, .13, -hz, hz)


# ------------------------------------------------------------------ control tower
@model("Lock_ControlTower", size=(7, 7), height=16, bury=7.0, reveal=("rise", 2.4),
       interior=[(0, 2.3, 0, 4.2, 4.2, 2.3), (0, 2.3, 0, 2.3, 4.2, 4.2)], budget=13000)
def control_tower(m):
    p, h0, ch, H = m.main, 2.75, .95, 10.4
    ol = outline_rect(h0, h0, ch)
    lean = K.taper(.012)
    door = Opening(0, .12, 1.7, 2.8, .6)
    big = Opening(0, .12, 1.7 + .44, 2.8 + .22, .7)
    F, FR, R, BR, Bk, BL, L, FL = range(8)
    lo, hi = Opening(0, 4.5, .85, 1.35, .3), Opening(0, 8.3, .95, 1.4, .3)
    K.foundation(p, outline_rect(3.2, 3.2, .85), .12, seed=7)
    with p.warp(lean):
        fr = K.walls(p, ol, 0, H, {F: [cutout(big), hi], R: [lo, hi], Bk: [lo, hi], L: [lo, hi]}, None, .55, seed=8, course=.8, block=1.5)
        K.gate_frame(p, fr[F][0], door, rings=2, depth=.7, seed=2)
        for i in (R, Bk, L):
            K.window(p, fr[i][0], lo, dark=False, frame_band=.24, seed=i) if cur_lod() < 2 else None
        for i in (F, R, Bk, L):
            if cur_lod() < 2:
                K.window(p, fr[i][0], hi, frame_band=.24, seed=i + 9)
            else:
                p.prism(hi.outline(.1), -.4, -.3, "dark", fr[i][0], keep=True, back=False)
        # battered buttresses on the cut corners
        for i in (FR, BR, BL, FL):
            M = fr[i][0]
            p.loft([[(-w, y, -.1), (w, y, -.1), (w * v, y, d), (-w * v, y, d)] for y, w, v, d in ((-.1, .74, .8, .62), (3.2, .69, .8, .42), (5.25, .66, .8 if cur_lod() else .94, .14), (5.4, .6, .8 if cur_lod() else .97, -.1))[::2 if cur_lod() == 2 else 1]], STONE_L, M, keep=True)
            if cur_lod() == 0:
                for y in (1.1, 2.3, 3.5):
                    b = lambda yy: (.74 - (yy + .1) * .05 / 3.3 + .035, .62 - (yy + .1) * .2 / 3.3 + .035)      # follows the slopes
                    p.loft([[(-w, yy, -.06), (w, yy, -.06), (w * .8 + .007, yy, d), (-w * .8 - .007, yy, d)] for yy in (y - .05, y + .05) for w, d in (b(yy),)], STONE, M)
        K.moulding(p, ol, 6.05, scale=.7, seed=5)
        K.moulding(p, ol, .12, scale=.7, seed=6, skip=lambda i, x: i == F or i % 2)
    ring(m, ol, 6.95, None, (F, R, Bk, L), lean, .08)
    # control gallery on a corbel, corner BL shattered
    g = 3.02
    olg, oli = outline_rect(g, g, 1.02), outline_rect(2.42, 2.42, .86)
    loop = lambda o, y: [(x, y, z) for x, z in reversed(o)]
    p.loft([loop(oli, 9.95), loop(outline_rect(g + .1, g + .1, 1.05), 10.75), loop(outline_rect(g + .1, g + .1, 1.05), 11.0)], STONE_L, keep=True)
    lost = {Bk: lambda x: 99 if x < -.2 else 11.5, BL: lambda x: 11.3, L: lambda x: 99 if x > .3 else 11.6}
    ops = {i: [Opening(0, 11.75, 2.5 if i % 2 == 0 else .85, 1.25, .3)] for i in range(8)}
    fg = K.walls(p, olg, 11.0, 13.35, ops, lost, .3, seed=1, course=.6, block=1.4, back_color=STONE)
    for i in range(8):
        if i in (BL,):
            continue
        M, o = fg[i][0], ops[i][0]
        if i not in (Bk, L) and cur_lod() < 2:
            K.gate_frame(p, M, Opening(o.x, o.y, o.w, o.h, .3), .15 if i % 2 else .2, .1, .4, seed=i)
            for k in ((-1, 0, 1) if i % 2 == 0 else ()):
                p.box((k * .62, 12.4, -.12), (.09, 1.25, .1), BRONZE, m=M)
            if cur_lod() < 2 and i % 2 == 0:
                p.box((-.93, 12.35, -.14), (.55, 1.1, .03), "glass", m=M)
                p.box((.31, 12.35, -.14), (.55, 1.1, .03), "glass", m=M)
    K.moulding(p, olg, 10.965, scale=.55, seed=8, skip=lambda i, x: i == BL)
    if cur_lod() < 2:
        p.box((-1.1, 11.5, 1.2), (1.1, 1.0, .5), BRONZE_D, (0, 45, 0), .04)      # lever desk
    # plate hood, torn open above the shattered corner
    eave, neck = outline_rect(3.32, 3.32, 1.12), outline_rect(1.17, 1.17, .42)
    p.plate(outline_rect(3.2, 3.2, 1.1), 13.3, 13.42, BRONZE, keep=True) if cur_lod() == 2 else None
    p.plate(outline_rect(2.93, 2.93, .98), 13.31, 13.52, WOOD_D, keep=True) if cur_lod() == 1 else None
    plate_hood(p, (eave, 13.3), (neck, 14.92), 4, .95, seed=3, skip=lambda i, u, v: (i == BL and v < .8) or (i == L and u > .55 and v < .55) or (i == Bk and u > .72 and v < .5))
    for i in range(8):
        a, b = eave[i], eave[(i + 1) % 8]
        if i != BL and cur_lod() < 2:
            a, b = Vector((a[0], 13.29, a[1])), Vector((b[0], 13.29, b[1]))
            e = (b - a).normalized() * .04
            p.beam(a - e, b + e, .16 - .006 * (i % 2), .26 - .006 * (i % 2), BRONZE, keep=True)
            q = outline_rect(2.88, 2.88, .97)                # wall plate: the hood rests on it
            p.beam((q[i][0], 13.43, q[i][1]), (q[(i + 1) % 8][0], 13.43, q[(i + 1) % 8][1]), .14 - .006 * (i % 2), .23 - .006 * (i % 2), WOOD_D, keep=True) if not cur_lod() else None
    # cap in two halves: the arms of the signal mast rise through the slit between them
    cap = [(1.3, 14.86), (1.3, 15.08), (.95, 15.3), (.62, 15.43)]
    if cur_lod() == 2:
        p.lathe(cap, BRONZE, n=10, keep=True)
    else:
        for s in (-1, 1):
            half = lambda r: [(r * math.cos(t), s * r * math.sin(t)) for t in (math.asin(.15 / r) + (math.pi - 2 * math.asin(.15 / r)) * k / 6 for k in range(7))]
            p.loft([[(x, y, z) for x, z in half(r)] for r, y in cap], BRONZE, keep=True)
    if cur_lod() == 0:                                       # shaft of the arms below the slit
        for s in (-1, 1):
            p.box((0, 14.5, s * .2), (2.24, .78, .04), BRONZE_D)
            p.box((s * 1.13, 14.5, 0), (.04, .76, .4), BRONZE_D)
    # signal mast: rests inside the hood with only its lamp showing, rises with two semaphore arms
    rv = m.reveal((0, 13.0, 0))
    rv.rod((0, 12.6, 0), (0, 15.6, 0), .13, BRONZE_D, 8)
    rv.lathe([(.4, 15.45), (.46, 15.6), (.46, 15.68), (.3, 15.72)], BRONZE, n=8)
    rv.lathe([(.28, 15.68), (.32, 15.85), (.28, 16.02)], "glow_amber", n=8)
    rv.lathe([(.4, 16.0), (.34, 16.12), (0, 16.35)], BRONZE, n=8)
    for s, y in ((1, 14.7), (-1, 14.2)):
        rv.beam((0, y, 0), (s * .74, y - .1, 0), .09, .28, BRONZE)
        rv.lathe([(.26, -.06), (.26, .06)], "glow_cyan", (s * .72, y - .1, 0), 10, axis=Z)
        rv.lathe([(.33, -.05), (.33, .05), (.25, .05), (.25, -.05)], BRONZE_D, (s * .72, y - .1, 0), 10, closed=True, axis=Z)
    # gate drive on the right side: wheels, chain and counterweight
    with p.warp(lean):
        W = fr[R][0]
        gear(p, W @ trs((-.95, 10.0, .3)), .62, 12, .2, phase=.2)
        gear(p, W @ trs((.35, 10.15, .3)), .74, 14, .2, BRONZE_D, BRONZE, phase=.2)
        for x in (-.95, .35):
            p.rod((x, 10.05, -.1), (x, 10.05, .42), .1, BRONZE_D, 6, m=W)
        for x, y in ((-1.52, 3.4), (1.02, 1.9)) if cur_lod() else ((-1.64, 3.4), (1.15, 1.9)):
            pts = [W @ Vector((x, 10.05, .32)), W @ Vector((x, y, .3))]
            K.chain(p, pts, .05, link=.62)
            p.box((x, y - .45, .3), (.42, .95, .36), BRONZE_D, ch=.05, m=W)
        handwheel(p, W @ trs((-.35, 1.5, 0)), .5, .3)
    door_step(p, 0, h0 + .1, 2.3)
    # room: floor, broken stair, lever stand, shelf
    K.floor_slabs(p, -2.2, 2.2, -2.2, 2.2, .14, 1.2, seed=4, cut=lambda x, z: abs(x) + abs(z) > 3.6)
    if cur_lod() < 2:                          # never seen from far away
        p.plate(outline_rect(2.3, 2.3, .75), 4.62, 4.8, STONE_DEEP, keep=True)
    for k in range(6):
        p.box((-1.9 + .05 * k, .35 + .32 * k, 1.1 - .42 * k), (.75, .12, .42), WOOD)
    for x in (-.24, .24) if cur_lod() < 2 else ():           # strings below the treads
        p.beam((-1.92 + x, .12, 1.26), (-1.62 + x, 2.02, -1.23), .08, .16, WOOD_D)
    p.box((1.3, .55, -1.35), (1.2, .85, .5), BRONZE_D, (0, -45, 0), .04)
    for k in range(4):
        p.beam((.95 + .23 * k, .95, -1.6 + .23 * k), (.8 + .23 * k, 1.65, -1.38 + .23 * k + (.15 if k == 2 else 0)), .05, .05, BRONZE, keep=False)
    K.barrel(p, (1.5, .14, 1.0))
    # growth
    with p.warp(lean):
        K.vines(p, fr[F][0], -1.7, -.9, 6.0, 3.0, 1.2, .3, 4, leaf=.32)
        K.vines(p, fr[FL][0], -.5, .6, 10.0, 4.0, 1.0, .1, 5, leaf=.34)
        K.roots(p, fr[Bk][0], .3, 6.3, 6.0, .16, 3, 2, over=.1)
        K.roots(p, fr[L][0], -.6, 4.4, 4.2, .12, 3, 1, over=.05)
    K.moss_edge(p, fg[R][0], -2, 2, 11.24, -.0, .5, seed=5)
    K.rubble(p, (-2.35, .1, -2.35), (.6, .6), 6, .5, seed=3)
    # collision
    t, w = .6, h0
    solid(m, -w, w, 0, 11, -w, -w + t)
    solid(m, -w, -w + t, 0, 11, -w, w)
    solid(m, w - t, w, 0, 11, -w, w)
    solid(m, -w, -.85, 0, 11, w - t, w)
    solid(m, .85, w, 0, 11, w - t, w)
    solid(m, -2.9, 2.9, 11, 13.6, -2.9, 2.9)
    c = solid(m, -3.1, 3.1, -.5, .14, -3.1, 3.3)
    solid(m, -.85, .85, 2.92, 11, w - t, w, c)
    solid(m, -w, w, 4.6, 4.8, -w, w, c)


# ------------------------------------------------------------------ aqueduct
@model("Lock_Aqueduct", size=(16, 4), height=12, bury=5.4, reveal=("rise", 1.6), budget=16000)
def aqueduct(m):
    p, half, a, zf = m.main, 8.0, 1.25, 1.35
    span, spring, rise, top = 2 * (half - 2 * a), 4.7, 4.1, 9.75
    F, Bk = face(0, zf, (0, 0, 1)), face(0, -zf, (0, 0, -1))
    for s in (-1, 1):
        c = s * (half - a)
        ol = shift(outline_rect(a, zf), c)
        K.foundation(p, shift(outline_rect(a - (.22 if cur_lod() else .2), 1.62), c), .1, seed=3 + s)
        K.walls(p, ol, 0, spring, None, None, .5, seed=6 + s, course=.68, block=1.4)
        # impost profile (flush at the joint to the next bay) and cutwaters
        for f, i in ((F, 0), (Bk, 0)):
            sx = c if f is F else -c
            coping(p, f, sx - a, sx + a, spring - .12, .6, 0, .3, .16, 1.3, seed=2 + s, ch=.05)
        for q in (1, -1):
            rings = [[(c - .95 * k, y, q * (zf - .05)), (c, y, q * (zf + .55 * k)), (c + .95 * k, y, q * (zf - .05))][::q] for y, k in ((DEEP, 1.02), (.1, 1.02), (2.5, .95), (3.25, .35))]
            p.loft(rings, STONE_L, keep=True)
            if cur_lod() == 0:
                for y in (.75, 1.5, 2.2):
                    p.loft([[(c - 1.02, y + d, q * (zf - .03)), (c, y + d, q * (zf + .59)), (c + 1.02, y + d, q * (zf - .03))][::q] for d in (0, .06)], STONE_D)
        p.box((c, 4.0, 0), (.6, .5, 2 * zf + .5), STONE_L, ch=.05)            # putlog stones
    # spandrels and arch
    hole = K.arch_opening(span, 0, rise, 0, spring)
    K.masonry(p, F, -half + .05, half - .05, spring, top, 2 * zf, [hole], None, course=.7, block=1.5, back="stones", seed=10)
    for s in (-1, 1):                                        # joint faces, seen at the end of the row
        K.masonry(p, face(s * (half - .05), 0, (s, 0, 0)), -zf, zf, spring, top, .1, course=.7, block=1.4, back=None, seed=40 + s)
    if cur_lod() == 0:
        K.arch(p, F, span, spring, rise, .68, -2 * zf - .1, .1, 16, seed=1)
    else:                                                    # far away: one closed ring, covers the stepped courses
        n, ro = (17, 9)[cur_lod() - 1], K.rng("ring", 4)
        q = lambda k, g: ((span / 2 + g) * math.cos(math.pi * (1 - k / n)), spring + .02 + (rise + g) * math.sin(math.pi * (1 - k / n)))
        v = [(*c, z) for k in range(n + 1) for c, z in ((q(k, 0), -2 * zf - .1), (q(k, .72), -2 * zf - .1), (q(k, .72), .1), (q(k, 0), .1))]
        tn = [ro.uniform(.92, 1.06) if cur_lod() == 1 else 1.0 for _ in range(n)]
        p.add((v, [(0, 1, 2, 3), (4 * n + 3, 4 * n + 2, 4 * n + 1, 4 * n)] + [(i + s, i + 4 + s, i + 4 + (s + 1) % 4, i + (s + 1) % 4) for i in range(0, 4 * n, 4) for s in range(4)]),
              STONE_L, F, [1.0, 1.0] + [t for t in tn for _ in range(4)], None, True)
    for f in (F, Bk):                                        # anchor plates of the wall ties
        for s in (-1, 1):
            p.lathe([(.34, 0), (.26, .1), (0, .14)], BRONZE, (s * 6.75, 8.1, 0), 8, m=f, axis=Z)
    # water channel: cornice, floor, two parapets, front one bitten off
    for f in (F, Bk):
        coping(p, f, -half, half, top - .02, .8, 0, .29, .2, 1.9, seed=5, ch=.06)
    p.box((0, top + .04, 0), (2 * half - .08, .4, 1.9), STONE_D, keep=True)
    fy, ty = top + .3, 11.25
    crown = lambda x: 99 if not .9 < x < 4.3 else fy + .35 + abs(x - 2.5) * .35
    crownb = lambda x: 99 if not 3.6 < x < 6.0 else fy + .5 + abs(x - 4.8) * .4
    K.masonry(p, F, -half, half, fy - .06, ty, .45, [], crown, course=.45, block=1.5, back="stones", seed=12)
    K.masonry(p, Bk, -half, half, fy - .06, ty, .45, [], crownb, course=.45, block=1.5, back="stones", seed=13)
    coping(p, F, -half, half, ty, .39, seed=7, h=.18, skip=lambda x: .5 < x < 4.6)
    coping(p, Bk, -half, half, ty, .39, seed=8, h=.18, skip=lambda x: 3.2 < x < 6.3)
    K.water_lines(m, F, -half, half, fy + .15, .07, .26, .05, 1.6, .1, step=.3, band=False, skip=lambda x: .8 < x < 4.4)
    K.water_lines(m, Bk, -half, half, fy + .15, .07, .26, .05, 1.6, .1, step=.3, band=False, skip=lambda x: 3.5 < x < 6.1)
    # sluice house over the crown of the arch
    for z in (-1.12, 1.12):
        p.box((0, 11.05, z * 1.018), (.7, 1.7, .53), STONE_L, ch=.07, keep=True)
        for x in (-.2, .2):
            p.box((x * 1.35, 10.95, z * .74), (.1, 1.9, .14), BRONZE_D)       # groove of the leaf
        p.box((0, 10.7, z * 1.2), (.9, .22, .2), BRONZE)
    p.prism([(-1.55, 11.8), (1.55, 11.8), (1.55, 12.05), (1.1, 12.3), (-1.1, 12.3), (-1.55, 12.05)], -.54, -.235, STONE_L, trs((0, 0, 0), (0, 90, 0)), .04, keep=True)
    p.prism([(-1.55, 11.8), (1.55, 11.8), (1.55, 12.05), (1.1, 12.3), (-1.1, 12.3), (-1.55, 12.05)], .235, .54, STONE_L, trs((0, 0, 0), (0, 90, 0)), .04, keep=True)
    gear(p, trs((0, 11.45, 1.46)), .56, 12, .16)
    gear(p, trs((.78, 11.1, 1.46)), .32, 8, .16, BRONZE_D, spokes=4)
    handwheel(p, trs((.78, 11.1, 1.4)), .4, .3)
    rv = m.reveal((0, fy, 0))
    S = trs((0, 0, 0), (0, 90, 0))
    panel(rv, S @ trs((-.82, fy, 0)), 1.64, 1.4, rows=2, posts=3, brace=False, t=.12, tone=BRONZE_D)
    rack(rv, S, 0, fy + 1.3, 12.4, 0, .16)
    K.sun_sign(rv, trs((0, 12.74, 0)), .42, waves=False, glow=rv)      # stands clear of the lintel, also at rest
    # maintenance ladder on the left pier, dead outlet pipe, growth
    c = half - a
    for x in (-.28, .28):
        p.box((-c + x - .55, 5.2, zf + .185), (.08, 9.0, .11), BRONZE_D)
    for k in range(20 if cur_lod() == 0 else 0):
        if k not in (6, 7, 13):
            p.box((-c - .55, .9 + k * .45, zf + .2), (.56, .06, .06), BRONZE)
    pipe(p, [(4.2, 10.24, zf - .2), (4.2, 10.24, zf + .45), (4.35, 9.7, zf + .55)], .16, flanges=[(0, .75)])
    K.vines(p, F, .9, 4.2, 9.9, 3.4, .9, .26, 3, leaf=.4)
    K.vines(p, F, -5.6, -3.6, 9.9, 2.2, .7, .26, 4, leaf=.36)
    K.vines(p, Bk, -2.2, 1.0, 9.9, 2.8, .7, .26, 6, leaf=.4)
    K.vines(p, Bk, 3.8, 5.6, 10.4, 4.0, .8, .26, 1, leaf=.4)
    K.roots(p, F, 6.9, spring + .2, 4.5, .17, 4, 4, z=.12, over=.0)
    K.roots(p, Bk, 6.4, 8.8, 5.4, .16, 4, 2, spread=.6, over=.0)
    K.moss_edge(p, F, -7.8, 7.8, top + .3, -.0, .5, .5, seed=8)
    K.moss_edge(p, Bk, -7.8, 7.8, top + .3, -.0, .5, .5, seed=9)
    K.broad_plant(p, (2.4, fy, .2), .9, 7, 2)
    for s in (-1, 1):
        solid(m, s * c - a, s * c + a, DEEP, 7.4, -zf, zf)
    solid(m, -half, half, 8.8, fy, -zf, zf)
    solid(m, -5.5, -3.4, 7.4, 8.8, -zf, zf)
    solid(m, 3.4, 5.5, 7.4, 8.8, -zf, zf)
    solid(m, -half, 1.2, fy, ty, zf - .45, zf)
    solid(m, -half, half, fy, ty, -zf, -zf + .45)


# ------------------------------------------------------------------ pump house
@model("Lock_PumpHouse", size=(10, 8), height=8, bury=4.0, reveal=("turn", 300), interior=[(0, 2.2, 0, 7.6, 4.0, 5.5)])
def pump_house(m):
    p, hx, hz, H, V = m.main, 4.45, 3.42, 4.3, 2.3
    ol = outline_rect(hx, hz)
    door = Opening(-1.7, .12, 2.0, 2.9, .65)
    big = Opening(-1.7, .12, 2.44, 3.12, .75)
    slot = Opening(1.9, 1.0, 1.3, 1.5, .4)
    K.foundation(p, ol, .12, seed=5)
    fr = K.walls(p, ol, 0, H, {FRONT: [cutout(big)], BACK: [slot]}, None, .6, seed=6, course=.66, block=1.35)
    K.gate_frame(p, fr[0][0], door, rings=2, depth=.7, seed=9)
    K.window(p, fr[2][0], slot, dark=False, seed=4)
    quoins(p, ol, 0, H, h=.66, seed=3)
    K.moulding(p, ol, H - .34 + (.035 if cur_lod() == 2 else 0), scale=.8, seed=4)
    course(p, ol, .1, {FRONT: [(-hx, -3.3), (-.1, hx)]}, .7, 5)
    ring(m, ol, 3.2, {FRONT: [(-hx, -3.35), (-.05, hx)]}, (FRONT, BACK), amp=.07, spacing=.24)
    # arched gables; the right one is broken through at the back
    curve = lambda yt: hz * math.sqrt(max(0, 1 - ((yt - H + .06) / V) ** 2)) - .05
    for i in (RIGHT, LEFT):
        eye = Opening(0, H + .45, 1.1, 1.1, .33)
        K.masonry(p, fr[i][0], -hz, hz, H, H + V, .5, [eye], None, course=V / 4, clip=lambda yb, yt: (-curve(yt), curve(yt)), seed=30 + i,
                  skip=(lambda x, y: x > .6 and y > H + 1.0 - x * .1) if i == RIGHT else None)
        K.gate_frame(p, fr[i][0], eye, .24, .1, .4, seed=i)
        if cur_lod() == 0:
            for a in (0, 60, 120):
                p.box((0, H + 1.0, -.2 - a / 12000), (.07, 1.2, .07), BRONZE_D, (0, 0, a), m=fr[i][0])      # 5 mm apart: they cross
    # barrel roof of bronze plates, torn open over the broken gable
    vault_roof(p, hx, hz + .12, H, V + .1, 8, 8, seed=6, ribs=(-3.0, -2.2, 0.35, 1.7, 2.9), skip=lambda u, v: v > .5 and u > .6 + abs(v - .72) * .9)
    # drum with the governor
    X = -.9
    p.lathe([(1.15, H + 1.7), (1.15, 6.95), (1.28, 7.0), (1.28, 7.16), (.7, 7.2)], STONE_L, (X, 0, 0), 12, keep=True)
    for k in range(6 if cur_lod() == 0 else 0):              # one on every second side of the drum
        a = 60 * k + 15
        p.box((X + 1.13 * math.sin(math.radians(a)), 6.88, 1.13 * math.cos(math.radians(a))), (.34, .36, .14), BRONZE_D, (0, a, 0))
    rv = m.reveal((X, 7.16, 0))
    C = K.frame((X, 7.34, 0), (1, 0, 0), (0, 0, -1), (0, 1, 0))
    gear(rv, C, 1.12, 18, .2, phase=.2)
    rv.rod((X, 7.2, 0), (X, 8.3, 0), .09, BRONZE_D, 8)
    rv.lathe([(.2, 8.2), (.27, 8.3), (.2, 8.42), (0, 8.5)], BRONZE, (X, 0, 0), 8)
    rv.lathe([(.2, 7.46), (.24, 7.62), (.2, 7.78)], "glow_cyan", (X, 0, 0), 8)
    for k in range(3):
        a = 2 * math.pi * k / 3 + .4
        d = Vector((math.sin(a), 0, math.cos(a)))
        o = Vector((X, 0, 0))
        rv.beam(o + Vector((0, 8.28, 0)), o + d * .82 + Vector((0, 7.86, 0)), .07, .07, BRONZE_D)
        rv.beam(o + Vector((0, 7.5, 0)), o + d * .82 + Vector((0, 7.86, 0)), .06, .06, BRONZE_D)
        rv.lathe([(0, -.2), (.17, -.12), (.21, 0), (.17, .12), (0, .2)], BRONZE, o + d * .86 + Vector((0, 7.86, 0)), 8)
    # pressure pipes out of the front wall into the ground, on their own block
    p.box((2.2, (DEEP + .42) / 2, hz + .4), (2.7, .42 - DEEP, 1.0), STONE_D, keep=True)
    for x, y in ((1.45, 2.6), (2.95, 2.1)):
        pipe(p, [(x, y, hz - .2), (x, y, hz + .2), (x, y - .1, hz + .42), (x, y - .4, hz + .5), (x, .2, hz + .5)], .27, flanges=[(0, .75), (3, .35), (3, .93)], n=9)
        if cur_lod() < 2:
            p.lathe([(.44, 0), (.44, .1), (.3, .16)], BRONZE_D, (x, y, hz - .02), 9, axis=Z)
    handwheel(p, trs((1.45, 1.45, hz + .72)), .34, .16)
    # flywheel with pinion on the right wall
    W = fr[RIGHT][0]
    p.box((.3, 1.85, .1), (.7, 1.5, .24), STONE_L, ch=.05, m=W, keep=True)
    gear(p, W @ trs((.3, 1.95, .38)), 1.15, 20, .2, spokes=6, phase=.3)
    gear(p, W @ trs((-1.22, 1.45, .38)), .5, 9, .2, BRONZE_D, BRONZE, 4, .5)
    p.box((-1.22, 1.45, .12), (.4, .7, .24), STONE_L, m=W, keep=True)
    for x, y in ((.3, 1.95), (-1.22, 1.45)):
        p.rod((x, y, .1), (x, y, .5), .09, BRONZE_D, 6, m=W, keep=True)
    # inside: two pump cylinders, header pipe, chest
    K.floor_slabs(p, -hx + .5, hx - .5, -hz + .5, hz, .14, 1.4, seed=6)
    for x in (.9, 2.6):
        p.box((x, .3, -1.6), (1.3, .4, 1.3), STONE, ch=.05)
        p.lathe([(.5, .5), (.5, 1.9), (.58, 1.95), (.58, 2.1), (.2, 2.25)], BRONZE, (x, 0, -1.6), 10, keep=cur_lod() < 2)
        p.rod((x, 2.2, -1.6), (x, 3.4, -1.6), .08, BRONZE_D, 6)
    if cur_lod() < 2:                                        # inside, never seen from far away
        pipe(p, [(.9, .8, -1.2), (.9, .8, -.1), (2.6, .8, -.1), (2.6, .8, -1.2)], .16)
        p.beam((.5, 3.45, -1.6), (3.1, 3.45, -1.6), .2, .28, WOOD_D)
    K.crate(p, (-3.2, .14, -2.1), rot=14)
    K.barrel(p, (-2.2, .14, -2.4))
    door_step(p, -1.7, hz + .1, 2.6, d=.55)
    # growth and debris
    K.rubble(p, (3.0, .1, 1.3), (1.0, 1.2), 9, .55, seed=4)
    K.vines(p, fr[0][0], -4.3, -3.2, H, 2.8, 1.1, .3, 1)
    K.vines(p, fr[0][0], .2, 1.2, H, 1.6, 1.0, .3, 1)
    K.vines(p, fr[2][0], -3.8, -1.8, H, 3.0, .9, .3, 8)
    K.roots(p, fr[LEFT][0], .8, H, 4.0, .15, 4, 5, z=.1, over=.3)
    K.roots(p, fr[BACK][0], 3.2, H, 3.8, .13, 3, 7, z=.1)
    K.moss_edge(p, fr[0][0], -4.4, 4.4, H + .02, .05, .5, seed=5)
    K.moss_edge(p, fr[2][0], -4.4, 4.4, H + .02, .05, .5, seed=6)
    c = room_colliders(m, -hx, hx, -hz, hz, H, .6, door)
    solid(m, .9, 3.5, 0, 2.6, hz, hz + .85)
    solid(m, -hx, hx, -.5, .14, -hz, hz + .6, c)
    for x in (.9, 2.6):
        solid(m, x - .6, x + .6, 0, 2.2, -2.2, -1.0, c)
    # the barrel roof as three slabs
    solid(m, -hx, hx, H + V - .5, H + V, -1.6, 1.6, c)
    for s in (-1, 1):
        c.add(K.geo_box(), STONE, trs((0, H + 1.05, s * 2.75), (s * 52, 0, 0), (2 * hx, .3, 2.3)))


# ------------------------------------------------------------------ maintenance stairs
@model("Lock_Stairs", size=(4, 10), height=6, bury=3.0, site=False)
def lock_stairs(m):
    p, hx, hz, t = m.main, 1.78, 4.72, .46
    w = 2 * (hx - t)
    base = .1
    K.foundation(p, outline_rect(hx, hz), base, seed=6)
    z0, z1, z2, z3 = 4.3, .55, -.45, -4.0                    # first flight z0..z1, landing, second flight z2..z3, head
    y1, y2 = base + 2.35, base + 4.75
    K.stairs(p, wall_frame((0, base, z0), Z), w, y1 - base, z0 - z1, seed=2)
    K.stairs(p, wall_frame((0, y1, z2), Z), w, y2 - y1, z2 - z3, seed=3)
    for a, b, y in ((z2, z1, y1), (-hz, z3, y2)):
        p.box((0, (y + base) / 2 - .09, (a + b) / 2), (w - .13, y - base, b - a - .06), STONE, keep=True)
        K.floor_slabs(p, -w / 2, w / 2, a, b, y, .9, seed=4)
    p.box((0, y1 / 2 - .005, (z2 + z3) / 2), (w - .03, y1, z2 - z3), STONE_D, keep=True)

    def ground(z):
        if z > z1:
            return base + (y1 - base) * min(1, max(0, (z0 - z) / (z0 - z1)))
        return y1 if z > z2 else y1 + (y2 - y1) * min(1, (z2 - z) / (z2 - z3))
    # cheek walls step with the stair; the right one is broken at the landing
    R, L, Bk = face(hx, 0, (1, 0, 0)), face(-hx, 0, (-1, 0, 0)), face(0, -hz, (0, 0, -1))
    hole = lambda z: 1.5 * max(0, 1 - abs(z + .9) / 1.3)
    kw = dict(course=.5, block=1.15, back="stones")
    K.masonry(p, R, -hz, hz - .05, 0, 5.7, t, [], lambda x: ground(-x) + .85 - hole(-x), seed=20, **kw)
    K.masonry(p, L, -hz + .05, hz, 0, 5.7, t, [], lambda x: ground(x) + .85, seed=15, **kw)
    K.masonry(p, Bk, -hx, hx, 0, y2 - .1, .3, [], None, course=.62, block=1.3, back=None, seed=7)
    # wave lines along both cheeks and the back, one height band
    for f in (R, L):
        K.water_lines(m, f, (.35 if f is R else -hz), (hz if f is R else -.35), 1.55, 0, .3, .07, 1.5, .09, step=.3)
    K.water_lines(m, Bk, -hx, hx, 1.55, 0, .3, .07, 1.5, .09)
    # lamp posts at foot and head, bronze hand rail along the left cheek
    for z, y in ((hz - .42, 0), (-hz + .42, y2 + .05)):
        for s in (-1, 1):
            if (s, y) != (1, 0):
                lock_post(p, (s * (hx - .12 - .25), y, z), 1.55 if y else 1.9, .75)
    p.box((hx - .3, .45, hz - .42), (.8, .9, .87), STONE_L, ch=.06, keep=True)            # snapped post
    p.lathe([(.3, .85), (.26, 1.2)], BRONZE_D, (hx - .3, 0, hz - .42), 8)
    if cur_lod() < 2:
        x = -hx + t + .1
        pts = [(x, ground(z) + 1.05, z) for z in (z0 - .2, z1, z2, z3 + .1, -hz + .5)]
        for k, (a, b) in enumerate(zip(pts, pts[1:])):
            p.beam(a, b, .09 - .006 * (k % 2), .1 - .006 * (k % 2), BRONZE, keep=True)
        for z in (3.4, 1.9, .5, -.6, -2.2, -3.8):
            p.beam((x - .16, ground(z) + .75, z), (x, ground(z) + 1.03, z), .07, .07, BRONZE_D)
    # overflow gutter with a sluice wheel on the right cheek
    K.mooring_ring(p, R, 3.3, 3.55, .7)
    handwheel(p, R @ trs((1.4, 2.52, 0)), .42, .26)
    pipe(p, [(hx - .1, .95, 1.0), (hx + .12, .95, 1.0), (hx + .16, .8, 1.0)], .15, flanges=[(0, .6)])
    K.vines(p, L, -3.4, -2.0, 4.35, 2.4, .9, .1, 2)
    K.vines(p, R, 3.2, 4.5, 5.4, 2.4, .9, .1, 5)
    K.roots(p, R, .9, 3.0, 2.8, .13, 4, 6, z=.05, over=.2, spread=.7)
    K.sand_drift(p, (.5, y1, .1), (1.6, .3, 1.0), 3)
    K.sand_drift(p, (-.6, .1, 3.9), (1.4, .35, .9), 5)
    K.rubble(p, (.75, y1, -.1), (.4, .4), 5, .4, seed=5, sediment=False)
    c = stair_mass(m, wall_frame((0, base, z0), Z), w, y1 - base, z0 - z1)
    stair_mass(m, wall_frame((0, y1, z2), Z), w, y2 - y1, z2 - z3, into=c)
    solid(m, -w / 2, w / 2, 0, y1, z3, z1)
    solid(m, -w / 2, w / 2, 0, y2, -hz, z3)
    for s in (-1, 1):
        x0, x1 = sorted((s * hx, s * (hx - t)))
        solid(m, x0, x1, 0, y1 + .75, z2, hz - 1.6)
        solid(m, x0, x1, 0, y2 + .3, -hz, z2 - 1.8)


# ------------------------------------------------------------------ terrace house A
@model("Lock_TerraceHouse_A", size=(8, 7), height=8, bury=3.6, reveal=("turn", -115), interior=[(-.7, 1.75, 0, 4.4, 3.2, 4.8)])
def terrace_a(m):
    p, H = m.main, 3.6
    X0, X1, X2, Z0, Z1 = -3.7, 2.2, 3.62, -3.05, 3.05
    cx = (X0 + X1) / 2
    ol = rect(X0, X1, Z0, Z1)
    K.foundation(p, rect(X0 - .03, X2, Z0, Z1), .1, grow=.25, seed=8)
    door, win = Opening(-.55, .12, 1.75, 2.75, .6), Opening(1.6, 1.0, .95, 1.15, .32)
    fr = K.walls(p, ol, 0, H, {FRONT: [cutout(door), win], LEFT: [Opening(.6, 1.0, 1.1, 1.15, .35)]}, None, .5, seed=9, block=1.2)
    K.gate_frame(p, fr[0][0], door, seed=2, depth=.7)
    K.window(p, fr[0][0], win, dark=False, seed=3)
    K.window(p, fr[3][0], Opening(.6, 1.0, 1.1, 1.15, .35), dark=False, seed=4)
    quoins(p, ol, 0, H - .38, (.64, .42), seed=5)
    terrace(p, X0 + .07, X1 - .07, Z0 + .07, Z1 - .07, H, 3, 1.4)
    K.moulding(p, ol, H - .36 + (.035 if cur_lod() == 2 else 0), scale=.85, seed=6)
    # the outer stair climbs along the right side
    w = X2 - X1
    S = wall_frame(((X1 + X2) / 2, .1, Z1 - .05), Z)         # collision; the steps end between the two walls
    K.stairs(p, wall_frame((X1 + w / 2 - .07, .1, Z1 - .09), Z), w - .06, H - (.16 if cur_lod() == 2 else .1), 4.6, seed=4)
    ze = Z1 - .05 - 4.6
    p.box(((X1 + X2) / 2 - .06, H / 2 - .02, (ze + Z0) / 2 + .015), (w - .2, H - .04, ze - Z0 - .1), STONE_D, keep=True)
    K.floor_slabs(p, X1 - (.02 if cur_lod() else .05), X2 - .07, Z0 + .12, ze + .03, H + .04, 1.2, seed=7)
    st = lambda x: .1 + (H - .1) * min(1, max(.02, (Z1 + x) / 4.6))
    R = face(X2 - .02, 0, (1, 0, 0))
    K.masonry(p, R, -Z1 + .045, -Z0, 0, H, .12, [], lambda x: st(x) - .1, course=.45, block=1.1, back=None, seed=4)
    K.masonry(p, face((X1 + X2) / 2, Z0, (0, 0, -1)), -w / 2 + .08, w / 2, 0, H - .06, .12, block=1.0, back=None, seed=15)
    railing(p, [(X2 - .12, .1 + (H - .1) * .12, Z1 - .6), (X2 - .12, H, ze), (X2 - .12, H, Z0 + .15), (X1 + .3, H, Z0 + .15)], seed=4, gap=1.3)
    # set-back upper storey with a pent roof of bronze plates
    U0, U1, V0, V1, T0, T1 = X0 + .05, .55, Z0 + .05, 1.15, 6.15, 7.35
    ou = rect(U0, U1, V0, V1)
    slope = lambda z: T0 + (T1 - T0) * (V1 - z) / (V1 - V0)
    wide, door2 = Opening(-.75, H + .75, 1.5, 1.45, .42), Opening(.55, H, 1.05, 2.07, .35)
    zc = (V0 + V1) / 2
    tops = {RIGHT: lambda x: slope(zc - x) - .42, LEFT: lambda x: slope(zc + x) - .42 if x > -1.2 else 5.4 + (x + 2.1) * .4, BACK: lambda x: T1 - .42 if x < .9 else 5.6 - (x - .9) * .5}
    # front wall ends below the plates; the frame of the wide window lies flush in it, so that the shutter can swing in front
    fu = walls(p, ou, H, T1, {FRONT: [Opening(wide.x, wide.y, wide.w + .5, wide.h + .25, wide.c + .15)], RIGHT: [door2]}, {FRONT: lambda x: 99, **tops}, .42, seed=22,
               per={FRONT: dict(y1=T0 - .1, proud=.02)}, course=.55, block=1.1)
    K.gate_frame(p, fu[0][0], wide, .26, -.01, .4, seed=5, sill=False)
    for s in (-1, 1):                                        # mortar behind the slanted stones, no light between frame and wall
        p.prism([(wide.x + s * x, y) for x, y in ((1.14, H + 1.8), (1.14, T0 - .13), (.38, T0 - .13), (.38, H + 2.33), (.85, H + 1.82))][::s], -.32, -.07, STONE_D, fu[0][0], keep=True)
    p.box((wide.x, H + .54, .02), (2.3, .13, .38), STONE_L, ch=.04, m=fu[0][0], keep=True)
    K.gate_frame(p, fu[1][0], door2, .24, .1, .45, seed=6)
    e = .3
    zf, zb = V1 + .45, V0 - .1
    A, B_ = Vector((U0 - e, slope(zf), zf)), Vector((U1 + e, slope(zf), zf))
    C, D = Vector((U1 + e, slope(zb), zb)), Vector((U0 - e, slope(zb), zb))
    skip = lambda u, v: u < .34 - (1 - v) * .3 and v > .3
    plate_roof(p, A, B_, C, D, 5, 5, 3, skip)
    if cur_lod() < 2:
        for k in range(5):
            x = U0 + .15 + (U1 - U0 - .3) * k / 4
            p.beam((x, slope(zf - .2) - .095, zf - .2), (x, slope(zb) - .095, zb + .1), .13, .1, WOOD)
        p.beam(A + Vector((-.02, -.03, 0)), B_ + Vector((.02, -.03, 0)), .12, .13, BRONZE, keep=True)
        for x, z0 in ((U1 - .3, V0 + .1), (U0 + .1, V0 + 1.2)):
            p.prism([(-V1 + .1, slope(V1) - .75), (-z0, slope(z0) - .75), (-z0, slope(z0) - .16), (-V1 + .1, slope(V1) - .16)], x, x + .2, STONE_D,
                    K.frame((0, 0, 0), (0, 0, -1), (0, 1, 0), (1, 0, 0)), keep=True)
    else:                                                    # carries the single plates
        p.beam((-1.33, slope(1.25) - .08, 1.25), (-1.33, slope(zb + .1) - .08, zb + .1), .2, .14, WOOD_D, keep=True)
    # wide window: light behind a bronze shutter that swings aside
    wx = (U0 + U1) / 2 - .75
    p.box((wx, H + 1.45, V1 - .3), (1.6, 1.5, .05), "glow_amber", keep=cur_lod() < 2)
    for x in (-.4, 0, .4):
        p.box((wx + x, H + 1.45, V1 - .22), (.08, 1.5, .08), BRONZE_D)
    rv = m.reveal((wx - .92, H + 1.45, V1 + .22))
    panel(rv, trs((wx - .92, H + .62, V1 + .22)), 1.84, 1.68, c=.42, t=.08, rows=2, posts=3, brace=False)
    K.sun_sign(rv, trs((wx, H + 1.6, V1 + .3)), .42, waves=False)
    for y0, y1, y in ((H + .46, H + .612, H + .5), (H + 2.05, H + 2.3, H + 2.22)):      # two pins on the axis of the shutter, above and below it
        p.rod((wx - .92, y0, V1 + .22), (wx - .92, y1, V1 + .22), .055, BRONZE, 6, keep=True)
        p.box((wx - (.92 if y < H + 1 else 1.08), y, V1 + .08), (.12 if y < H + 1 else .44, .07, .36), BRONZE_D, keep=True)
    # water lines right below the terrace
    for f, a, b in ((fr[3][0], -3.05, 3.05), (fr[2][0], -2.95, 2.95)):
        K.water_lines(m, f, a, b, 2.72, 0, .2, .0, 1.4, .08)
    K.water_lines(m, face((X1 + X2) / 2, Z0, (0, 0, -1)), -w / 2, w / 2, 2.72, 0, .2, 0, 1.4, .08)
    K.water_lines(m, fr[0][0], .95, 2.95, 2.72, 0, .2, .05, 1.0, .08)
    K.water_lines(m, fr[0][0], -2.95, -1.95, 2.72, 0, .2, .05, 1.0, .08)
    # terrace: parapet, pergola, planters, cistern pipe
    PF = face(cx, Z1 - .05, Z)
    K.masonry(p, PF, -2.95, 2.95, H, H + .56, .3, [], ruin_top(-3, 3, 5.0, 4.0, 8), course=.28, block=.95, back="stones", seed=17)
    for x, z in ((1.0, 2.65), (1.95, 2.65), (1.95, .9)):
        p.box((x, H + 1.15, z), (.15, 2.3, .15), WOOD)
    p.beam((.75, H + 2.3, 2.65), (2.2, H + 2.34, 2.65), .13, .17, WOOD_D)
    p.beam((1.95, H + 2.3, 2.9), (1.95, H + 2.4, .5), .13, .17, WOOD_D)
    for k in range(4):
        z = 2.4 - k * .5
        p.beam((.62, H + 2.42, z), (2.25, H + 2.46, z + (.12 if k == 2 else 0)), .09, .1, WOOD)
    for x, z, s in ((-.85, 2.25, 9), (.36, 2.3, 1)):         # clear of the swinging shutter
        p.lathe([(.28, 0), (.42, .3), (.4, .42)], "tile_red", (x, H, z), 8)
        K.broad_plant(p, (x, H + .4, z), .6, 6, s)
    pipe(p, [(.32, 6.1, 1.5), (.32, 5.8, 1.2), (.32, 3.95, 1.2), (.32, H + .15, 1.45)], .09, n=6)
    gear(p, fr[0][0] @ trs((-2.3, 1.75, .12)), .5, 11, .12)
    # room
    K.floor_slabs(p, X0 + .45, X1 - .45, Z0 + .45, Z1, .14, 1.3, seed=8)
    p.box((-3.0, .5, -1.6), (.9, .7, 2.0), STONE, ch=.05)
    p.box((-3.0, .9, -1.6), (.8, .14, 1.9), "cloth")
    if cur_lod() < 2:
        p.box((.9, .75, -2.1), (1.5, .1, .8), WOOD)
        p.box((.9, .41, -2.1), (.9, .64, .5), WOOD_D)
    K.barrel(p, (1.35, .14, -.8), .32, .85)
    door_step(p, cx - .55, Z1 + .08, 2.3, d=.5)
    K.vines(p, fr[0][0], 1.1, 2.9, H + .4, 2.0, 1.1, .3, 1)
    K.vines(p, fr[2][0], -2.4, .6, H, 2.6, .9, .3, 6)
    K.vines(p, fr[3][0], 1.2, 2.8, H + .3, 2.8, .9, .3, 9)
    K.roots(p, fr[3][0], -1.9, 5.4, 5.2, .15, 4, 1, z=.12, over=.1)
    K.rubble(p, (-2.7, H, -2.2), (.6, .6), 7, .45, seed=6)
    c = room_colliders(m, X0, X1, Z0, Z1, H, .5, Opening(cx - .55, .12, 1.75, 2.75))
    stair_mass(m, S, w, H - .1, 4.6, 1.5, 1.45)
    low_ramp(S, w, H - .1, 4.6, 1.5, c)
    solid(m, X0, X1, H - .4, H, Z0, Z1)
    solid(m, U0, U1, H, 6.3, V0, V1, c)
    solid(m, X0, X2, -.5, .13, Z0, Z1 + .5, c)


# ------------------------------------------------------------------ terrace house B
@model("Lock_TerraceHouse_B", size=(9, 8), height=11, bury=4.8, reveal=("rise", 1.5), interior=[(0, 1.85, 0, 6.8, 3.4, 5.6)], budget=13200)
def terrace_b(m):
    p = m.main
    X0, X1, Z0, Z1 = -4.15, 4.15, -3.5, 3.5
    H1, H2, H3 = 3.8, 7.0, 9.3
    t1, t2, t3 = rect(X0, X1, Z0, Z1), rect(X0 + .06, 1.5, Z0 + .06, 1.4), rect(X0 + .12, -.9, Z0 + .12, -.35)
    K.foundation(p, t1, .1, seed=9)
    door = Opening(1.6, .12, 1.8, 2.8, .62)
    win = Opening(-2.2, .95, 1.3, 1.3, .42)
    fr = K.walls(p, t1, 0, H1, {FRONT: [cutout(door), win], RIGHT: [Opening(-1.2, 1.05, 1.0, 1.2, .32)]}, {BACK: ruin_top(-4.2, 4.2, 4.6, 3.4, 3, 6, (-3.6, 1.2, 1.9)), RIGHT: lambda x: 99 if x < 2.0 else 2.4},
                 .5, seed=10, course=.7, block=1.5)
    K.gate_frame(p, fr[0][0], door, seed=2, depth=.7)
    K.window(p, fr[0][0], win, dark=False, seed=3)
    K.window(p, fr[1][0], Opening(-1.2, 1.05, 1.0, 1.2, .32), dark=False, seed=3)
    quoins(p, t1, 0, H1 - .38, h=.7, seed=2, spans={2: (0, 2.0)})
    gone = lambda x, z: x > 2.4 and z < -1.9
    p.plate([(X0 + .1, Z1 - .1), (X1 - .1, Z1 - .1), (X1 - .1, -1.7), (2.34, -2.0), (2.25, Z0 + .1), (X0 + .1, Z0 + .1)], H1 - .4, H1 - .06, STONE_D, keep=True)
    K.floor_slabs(p, X0 + .12, X1 - .12, Z0 + .12, Z1 - .12, H1 + .04, 1.9, seed=5, cut=gone)
    course(p, t1, H1 - .36 - (.02 if cur_lod() == 2 else 0), {RIGHT: [(-3.5, 1.9)], BACK: [(-2.1, 4.15)]}, .85, 7, 2.9)
    # second tier with a bronze bay over the front terrace
    bay = Opening(-.55, H1 + .75, 1.7, 1.5, .1)
    f2 = K.walls(p, t2, H1, H2, {FRONT: [bay], RIGHT: [Opening(-1.25, H1, 1.1, 2.12, .36)], LEFT: [Opening(.3, H1 + 1.0, 1.0, 1.2, .32)]}, None, .42, seed=11, course=.66, block=1.4)
    if cur_lod() < 2:
        K.gate_frame(p, f2[1][0], Opening(-1.25, H1, 1.1, 2.12, .36), .24, .1, .5, seed=4, sill=False)
    K.window(p, f2[3][0], Opening(.3, H1 + 1.0, 1.0, 1.2, .32), seed=5)
    quoins(p, t2, H1, H2 - .36, (.6, .36), h=.66, seed=8)
    G = f2[0][0] @ trs((-.55, 0, 0))
    y0, y1, d = H1 + .55, H1 + 2.4, .75
    prof = [(-1.05, 0), (-.62, d), (.62, d), (1.05, 0)]
    for y, h, k in ((y0 - .12, .2, 1.1), (y1 - .08, .2, 1.1)):
        p.plate([(x * k, z * k) for x, z in prof], y, y + h, BRONZE, m=G, keep=True)
    p.loft([[(x * .3, y0 - .55, z * .2) for x, z in prof[::-1]], [(x * 1.0, y0 - .1, z) for x, z in prof[::-1]]], STONE_L, G, keep=True)
    p.loft([[(x * 1.15, y1 + .1, z * 1.15) for x, z in prof[::-1]], [(x * .6, y1 + .55, z * .3) for x, z in prof[::-1]]], BRONZE_D, G, keep=True)
    for (xa, za), (xb, zb) in zip(prof, prof[1:]):
        p.beam((xa, (y0 + y1) / 2 - .7, za), (xb, (y0 + y1) / 2 - .7, zb), .1, .5, BRONZE_D, m=G, keep=cur_lod() < 2)
        if cur_lod() < 2:
            p.beam((xa * .97, y0 + 1.15, za * .97), (xb * .97, y0 + 1.15, zb * .97), .03, 1.1, "glass", m=G)
        p.box((xb, (y0 + y1) / 2, zb), (.13, y1 - y0, .13), BRONZE, m=G)
    terrace(p, t2[0][0] + .07, t2[1][0] - .07, t2[2][1] + .07, t2[0][1] - .07, H2, 2, 1.4)
    K.moulding(p, t2, H2 - .36 + (-.02 if cur_lod() == 2 else 0), scale=.8, seed=9, piece=2.9, skip=(lambda i, x: i == RIGHT and -.2 < x < 2.3) if cur_lod() == 0 else None)
    # third tier: chamfered hood room, one corner open
    f3 = K.walls(p, t3, H2, H3, {FRONT: [Opening(0, H2, 1.05, 1.77, .35)], RIGHT: [Opening(0, H2 + .6, .9, 1.0, .3)]}, {LEFT: lambda x: 99 if x > -.5 else 8.2, BACK: lambda x: 99 if x < .4 else 8.0}, .38, seed=12, course=.6, block=1.2)
    if cur_lod() < 2:
        K.gate_frame(p, f3[0][0], Opening(0, H2, 1.05, 1.77, .35), .22, .1, .4, seed=6, sill=False)
    K.window(p, f3[1][0], Opening(0, H2 + .6, .9, 1.0, .3), seed=7)
    a3, b3 = (t3[0][0] + t3[1][0]) / 2, (t3[0][1] + t3[2][1]) / 2
    ex, ez = (t3[1][0] - t3[0][0]) / 2, (t3[0][1] - t3[2][1]) / 2
    plate_hood(p, (shift(outline_rect(ex + .32, ez + .32, .6), a3, b3), H3 - .02), (shift(outline_rect(.62, .62, .2), a3, b3), H3 + 1.0), 4, .7, seed=4,
               skip=lambda i, u, v: (i == 5 and v < .7) or (i == 6 and u < .45 and v < .6) or (i == 4 and u > .7 and v < .5))
    p.lathe([(.74, H3 + .9), (.74, H3 + 1.09), (.66, H3 + 1.15), (.5, H3 + 1.15), (.5, H3 + .9)], BRONZE, (a3, 0, b3), 10, keep=True, closed=True)      # a ring: the lantern comes through
    # roof lantern: only its cap shows, then the light rises out of the hood
    rv = m.reveal((a3, H3, b3))
    y = H3 + 1.2
    rv.lathe([(.42, y - 1.55), (.42, y - 1.4)], BRONZE, (a3, 0, b3), 8)
    rv.lathe([(.32, y - 1.4), (.32, y - .02)], "glow_amber", (a3, 0, b3), 8)
    for k in range(4):
        a = math.pi * (k / 2 + .25)
        rv.box((a3 + .37 * math.sin(a), y - .72, b3 + .37 * math.cos(a)), (.09, 1.42, .09), BRONZE_D)
    rv.lathe([(.56, y - .04), (.6, y + .06), (.42, y + .26), (.12, y + .4), (.1, y + .55), (0, y + .62)], BRONZE, (a3, 0, b3), 10)
    # stair from the first to the second terrace, along the second tier
    S = wall_frame((2.12, H1, 2.9), Z)
    K.stairs(p, wall_frame((2.07, H1, 2.9), Z), 1.1, H2 - H1, 4.3, seed=6, riser=.27)
    p.box((2.08, (H1 + H2) / 2 - .05, -1.71), (.98, H2 - H1 - .04, .62), STONE, keep=True)
    for f, a, b, tp in ((face(2.7, 0, (1, 0, 0)), -2.9, 2.1, lambda x: H1 + (H2 - H1) * min(1, max(0, (x + 2.9) / 4.3)) - .1), (face(2.14, -2.12, (0, 0, -1)), -.48, .55, None)):
        K.masonry(p, f, a, b, H1, H2, .12, [], tp, course=.64, block=1.6, back=None, seed=31, moss=.2)
    railing(p, [(2.54, H1 + .3, 2.5), (2.54, H2, -1.4)], seed=5, gap=1.5, lost=.12)
    # water stair: gutters lead from basin to basin down the front
    for x0, x1, z, yy in ((-3.6, -2.7, 1.95, H1), (2.9, 3.9, 2.9, H1)):
        p.box(((x0 + x1) / 2, yy + .28, z), (x1 - x0, .56, .9), STONE_L, ch=.06)
    pipe(p, [(-3.15, H2 - .55, 1.2), (-3.15, H2 - .55, 1.75), (-3.15, H2 - .9, 1.92), (-3.15, H1 + .5, 1.95)], .13, flanges=[(0, .8), (2, .5)], n=7)
    pipe(p, [(3.4, H1 + .3, Z1 - .5), (3.4, H1 + .3, Z1 + .25), (3.4, H1 - .1, Z1 + .33), (3.4, .1, Z1 + .33)], .14, flanges=[(2, .3), (2, .8)], n=7)
    p.box((3.4, (DEEP + .3) / 2, Z1 + .3), (.8, .3 - DEEP, .6), STONE_D, keep=True)
    for y in (2.0, .98):                                     # axles
        if cur_lod() < 2:
            p.rod((-.35, y, -.1), (-.35, y, .12), .07, BRONZE_D, 6, m=fr[0][0], keep=True)
    near = .16 if cur_lod() < 2 else .07
    gear(p, fr[0][0] @ trs((-.35, 2.0, near)), .62, 13, .16, phase=.2)
    gear(p, fr[0][0] @ trs((-.35, .98, near)), .36, 7, .16, BRONZE_D, spokes=3)
    # parapets, railings, plants
    K.masonry(p, face(-1.6, Z1 - .04, Z), -2.5, 2.5, H1, H1 + .7, .3, [], ruin_top(-2.5, 2.5, 5.2, 4.1, 4), course=.35, block=1.0, back="stones", seed=18)
    railing(p, [(1.2, H1, Z1 - .2), (X1 - .2, H1, Z1 - .2), (X1 - .2, H1, -1.4)], seed=9, gap=1.35)
    railing(p, [(t2[0][0] + .25, H2, 1.2), (1.3, H2, 1.2)], seed=12, gap=1.3)
    for x, y, z, s in ((-3.4, H1 + .5, 1.95, 1), (3.5, H1 + .5, 2.9, 2), (.9, H2, .6, 3)):
        K.broad_plant(p, (x, y, z), .75, 6, s)
    # water lines on the first tier
    ring(m, t1, 2.86, {FRONT: [(-4.15, .25), (2.95, 4.15)], RIGHT: [(-3.5, 1.7)], BACK: [(-2.06, 4.15)]}, (FRONT,), amp=.05, spacing=.2, step=.42)
    if cur_lod() == 2:                                       # closes the band at the broken corner
        p.box((1.46, 3.06, -.085), (.52, .87, .2), STONE, m=fr[1][0], keep=True)
    # room
    K.floor_slabs(p, X0 + .45, X1 - .45, Z0 + .45, Z1, .14, 1.9, seed=9)
    if cur_lod() < 2:
        p.box((-3.0, .6, -2.3), (1.5, .9, .9), STONE, ch=.06)
        p.lathe([(.5, 1.05), (.62, 1.3), (.5, 1.3), (.4, 1.12)], BRONZE, (-3.0, 0, -2.3), 9, closed=True)
        p.box((-.6, .8, -2.2), (1.7, .12, .9), WOOD)
        for x in (-1.3, .1):
            p.box((x, .45, -2.2), (.12, .65, .8), WOOD_D)
        K.crate(p, (.3, .14, 2.2), rot=20)
    for x in (-2.0, 0.6) if cur_lod() < 2 else ():
        p.beam((x, H1 - .5, Z0 + .3), (x, H1 - .5, Z1 - .3), .22, .26, WOOD_D)
    door_step(p, 1.6, Z1 + .08, 2.4, d=.5)
    K.rubble(p, (2.9, .1, -2.3), (1.0, .9), 11, .6, seed=7)
    K.vines(p, fr[0][0], -4.0, -2.9, H1 + .4, 2.6, 1.1, .3, 4)
    K.vines(p, f2[3][0], -1.9, -.2, H2, 2.8, .8, .262, 5)
    K.vines(p, f2[0][0], 1.2, 2.6, H2, 2.2, 1.0, .28, 3)
    K.vines(p, fr[1][0], -.4, 1.2, H1, 2.6, .9, .28, 3)
    K.roots(p, fr[2][0], 1.4, H2, 6.6, .18, 3, 5, z=.14, over=-.05)
    K.roots(p, fr[3][0], -1.8, H1 + .1, 3.7, .14, 3, 1, z=.12)
    K.moss_edge(p, f2[0][0], -2.6, 2.6, H2, .05, .5, seed=4)
    c = room_colliders(m, X0, X1, Z0, Z1, H1, .5, door)
    solid(m, X0, 2.2, H1 - .4, H1, Z0, Z1)
    solid(m, t2[0][0], t2[1][0], H1, H2, t2[2][1], t2[0][1])
    stair_mass(m, S, 1.1, H2 - H1, 4.3, 0, .7, into=c)
    solid(m, X0, X1, -.5, .13, Z0, Z1 + .5, c)
    c.add(K.geo_box(), STONE, trs((a3, (H2 + H3) / 2, b3), (0, 0, 0), (2 * ex, H3 - H2, 2 * ez)))
    c.add(K.geo_box(), STONE, trs((3.0, H1 - .2, 1.2), (0, 0, 0), (2.2, .36, 4.6)))


# ------------------------------------------------------------------ retaining wall
@model("Lock_Wall", size=(12, 2.5), height=5, bury=2.5, site=False)
def lock_wall(m):
    p, hx, H = m.main, 6.0, 4.55
    batter = lambda q: Vector((q.x, q.y, q.z - .075 * max(0, q.y) * (1 if q.z > 0 else 0)))
    zf, zb = .92, -.98
    F, Bk = face(0, zf, Z), face(0, zb, (0, 0, -1))
    K.foundation(p, outline_rect(hx - .2, .98), .06, seed=11)
    drain = Opening(2.0, .55, 1.3, 1.3, .4)
    niche = Opening(-2.0, .75, 1.9, 2.3, .55)
    top = lambda x: 99 if not 2.6 < x < 5.2 else 3.1 + abs(x - 3.9) * .75
    with p.warp(batter):
        K.masonry(p, F, -hx, hx, 0, H, zf - zb, [drain, niche], top, course=.65, block=1.6, back="stones", seed=25)
        for o, dz in ((drain, .8), (niche, .38)):
            p.prism(o.outline(.03), -1.88, -dz, "dark" if o is drain else STONE_W, F, keep=True)
            K.gate_frame(p, F, o, .34, .14, .5, seed=int(o.w * 9))
        # counterforts, spacing 4 m also across the joint to the next piece
        for x in (-4, 0, 4):
            y1 = 3.9 if x != 4 else 2.75
            p.loft([[(x - w, y, -.13), (x + w, y, -.13), (x + w * .85, y, d), (x - w * .85, y, d)] for y, w, d in ((DEEP, .5, .24), (.1, .5, .24), (y1 - .5, .44, .24), (y1, .4, .04))], STONE_L, F, keep=True)
            if cur_lod() == 0:
                for y in (.9, 1.75, 2.5):
                    p.box((x, y, .14), (1.0, .08, .28), STONE, m=F)
        coping(p, F, -hx, hx, H - .02, zf - zb - .05, 0, .3, .12, 1.7, seed=4, skip=lambda x: 2.2 < x < 5.5, ch=.06)
        for k in range(4 if cur_lod() == 0 else 0):         # drain grille
            p.rod((1.55 + k * .3, .55, -.2), (1.55 + k * .3, 1.85, -.2), .05, BRONZE, 5, m=F)
        K.bronze_strap(p, F, [(1.35, 1.2), (2.65, 1.2)], .14, .05)
        # spout above the niche: bronze shell with a sun
        K.sun_sign(p, F @ trs((-2.0, 2.2, -.325)), .52, waves=False)
        p.lathe([(.18, 0), (.55, .18), (.62, .3), (.5, .3), (.2, .12)], BRONZE, (-2.0, .82, -.28), 10, m=F, closed=True)
        K.mooring_ring(p, F, 5.1, 1.7, .75)
        K.mooring_ring(p, F, -5.1, 1.7, .75)
    with p.warp(batter):
        for f, a, b in ((F, -hx, 2.55), (F, 5.15, hx), (Bk, -hx, -5.15), (Bk, -2.55, hx)):
            K.water_lines(m, f, a, b, 3.38, 0, .28, .07, 1.5, .09, step=.3)
        if cur_lod() == 2:                                   # closes the back of the band at the broken end
            p.box((5.51, 3.66, -.95), (.78, 1.04, 2.1), STONE, m=F, keep=True)
        # growth leans back with the face of the wall
        K.vines(p, F, -.9, 1.4, H, 2.6, .8, .2, 1, leaf=.34)
        K.vines(p, F, -5.8, -4.4, H, 1.8, .9, .2, 2, leaf=.32)
        K.roots(p, F, 4.7, 3.7, 3.5, .15, 4, 1, z=.05, over=.4)
        K.moss_edge(p, F @ trs((0, 0, .035)), -5.8, 2.0, H + .236, -.41, .5, seed=7)
    K.vines(p, Bk, -1.8, 1.5, H, 2.8, .7, .17, 7, leaf=.36)
    K.roots(p, Bk, 3.8, H, 4.3, .15, 4, 6, z=.05)
    solid(m, -hx, 2.6, 0, H, zb, zf - .2)
    solid(m, 5.2, hx, 0, H, zb, zf - .2)
    solid(m, 2.6, 5.2, 0, 3.0, zb, zf - .1)


# ------------------------------------------------------------------ portal
@model("Lock_Portal", size=(10, 4), height=11, bury=5.0, reveal=("turn", -90), interior=[(0, 2.6, 0, 3.8, 4.9, 3.0)])
def portal(m):
    p, hx, hz, H = m.main, 4.65, 1.65, 8.2
    ol = outline_rect(hx, hz)
    lean = K.taper(.012)
    door = Opening(0, .12, 4.1, 5.5, 1.35)
    big = Opening(0, .12, 4.1 + .88, 5.5 + .44, .5)          # high shoulders: the leaf swings through the back half
    F, Bk, R, L = face(0, hz, Z), face(0, -hz, (0, 0, -1)), face(hx, 0, (1, 0, 0)), face(-hx, 0, (-1, 0, 0))
    K.foundation(p, ol, .1, seed=12)
    crown = lambda x: 99 if x < 2.3 else 8.3 - (x - 2.3) * 1.0
    kw = dict(course=.74, block=1.6)
    with p.warp(lean):
        K.masonry(p, F, -hx, hx, 0, H, 2 * hz, [cutout(big)], crown, back="stones", seed=31, **kw)
        for s in (-1, 1):                                    # shoulders of the front half, behind the stepped frame
            p.prism([(s * 2.6, 4.36), (s * 2.6, 6.2), (s * .8, 6.2)][::s], -1.12, -.1, STONE, F, keep=True)
        for f, tp in ((R, lambda x: 5.8), (L, None)):
            K.masonry(p, f, -hz, hz, 0, H, .14, [], tp, back=None, seed=22, course=.74, block=1.4)
        quoins(p, ol, 0, H, (.8, .5), .74, seed=4, spans={1: (0, 5.9), 2: (0, 5.9)})
        for q in range(3):                                   # stepped back ring by ring like K.gate_frame(rings=3)
            g = .22 * (2 - q)
            o = Opening(0, .12 - .006 * q, 4.1 + 2 * g, 5.5 + g + .006 * q, 1.35 + (.6, .45, .6)[q] * g)
            K.gate_frame(p, F, o, .34 if q else .5, .2 - .34 * q, .7 if q == 2 else .5, seed=5 + q, color=STONE if q else STONE_L)
        K.gate_frame(p, Bk, big, .42, .16, .6, 1, seed=6)
        course(p, ol, H - .4, {RIGHT: [], FRONT: [(-hx, 2.25)], BACK: [(-2.25, hx)]}, seed=8)
        course(p, ol, .1, {i: [(-hx, -3.0), (3.0, hx)] for i in (FRONT, BACK)}, .8, 9)
    ring(m, ol, 4.35, {i: [(-hx, -3.05), (3.05, hx)] for i in (FRONT, BACK)}, (FRONT, BACK), lean)
    # attic: stepped pediment with the sun over the waves, merlons, machine wheels on both sides
    coping(p, face(0, 1.1, Z), -3.4, 2.35, 8.2, 2.2, 0, .55, .05, 1.5, seed=6, ch=.06)
    K.masonry(p, face(0, .55, Z), -2.7, 2.1, 8.74, 10.8, 1.1, [], lambda x: 99 if x < 1.0 else 10.2 - (x - 1.0) * .9, STONE_L, STONE, course=.7, block=1.5, back="stones", seed=33,
              clip=lambda yb, yt: (-2.7 + max(0, yb - 9.3) * .75, 2.1 - max(0, yb - 9.3) * .75))
    for z, q in ((.6, 0), (-.6, 180)):
        K.sun_sign(p, trs((-.15, 10.0, z), (0, q, 0)), .82)
    for x in (-4.1, -3.2):
        p.box((x, 8.53, hz - .55), (.62, .74, .6), STONE_L, ch=.06, keep=True)
        p.box((x, 8.53, -hz + .55), (.62, .74, .6), STONE_L, ch=.06, keep=True)
    lock_post(p, (-3.75, 8.18, 0), 2.3, 1.25)
    G = lean(Vector((0, 7.35, hz))).z
    gear(p, trs((-2.75, 7.2, G + .22)), .82, 16, .22, phase=.1)
    gear(p, trs((-1.42, 7.3, G + .22)), .5, 10, .22, BRONZE_D, BRONZE, 4, .5)
    gear(p, trs((1.55, 7.2, G + .22)), .62, 12, .22, phase=.2)
    for x, y in ((-2.75, 7.2), (-1.42, 7.3), (1.55, 7.2)):
        p.rod((x, y, G - .1), (x, y, 2.079), .1, BRONZE_D, 6, keep=True)
    K.chain(p, sag((-1.0, 7.1, G + .22), (1.1, 6.95, G + .22), .45, 8), .06, link=.3)
    # two bronze leaves behind the inner ring: the left one stands open, the right one is the moving part
    zd, w = -.02, 2.02
    leafL = K.frame((-2.06, .1, zd), Vector((math.cos(math.radians(80)), 0, -math.sin(math.radians(80)))), (0, 1, 0),
                    Vector((math.cos(math.radians(80)), 0, -math.sin(math.radians(80)))).cross(Vector((0, 1, 0))))
    panel(p, leafL, 1.6, 4.1, rows=4, posts=2)
    rv = m.reveal((2.04, .14, zd))
    panel(rv, trs((2.04 - w, .14, zd)), w, 5.4, c=1.3, side=1, rows=4, posts=3)
    rv.torus((.32, 2.4, zd + .28), Z, .26, .05, BRONZE, 12, 5)
    rv.box((.32, 2.62, zd + .19), (.13, .16, .22), BRONZE_D)     # lug that carries the ring
    rv.lathe([(.3, 0), (.24, .08)], BRONZE, (.95, 3.2, zd + .1), 10, axis=Z)
    for s in (-1, 1):                                        # posts in the reveals of the passage, clear of the swinging leaf
        p.rod((s * 2.4, .05, zd), (s * 2.4, 4.7, zd), .13, BRONZE, 8, keep=cur_lod() < 2)
        for y in (.75, 3.3) if s < 0 else (4.56,):
            p.box((s * 2.225, y, zd), (.33 if s < 0 else .44, .1, .16), BRONZE_D, keep=cur_lod() < 2)
    p.rod((2.04, 4.41, zd), (2.04, 4.6, zd), .05, BRONZE, 6)      # upper pin of the moving leaf, on its axis
    # threshold, silt, debris, growth
    K.floor_slabs(p, -2.4, 2.4, -hz, hz + .1, .108, 1.5, seed=12)
    K.sand_drift(p, (-1.4, .08, .8), (1.7, .7, 1.4), 3)
    K.rubble(p, (-1.3, .1, -1.0), (.7, .5), 6, .45, seed=8)     # not on the right: the moving leaf sweeps there
    with p.warp(lean):
        K.vines(p, F, 2.3, 4.2, 6.6, 3.2, .8, .12, 1, leaf=.38)
        K.vines(p, F, -4.5, -3.4, 7.9, 2.4, .8, .28, 5, leaf=.36)
        K.vines(p, Bk, -1.6, 2.4, 7.9, 3.0, .6, .28, 5, leaf=.4)
        K.roots(p, R, .3, 6.0, 5.8, .2, 4, 4, z=.08, over=.3)
        K.roots(p, Bk, -3.45, 6.6, 6.2, .18, 4, 8, z=.09, over=.2)
        K.moss_edge(p, F, -4.3, 2.0, H + .02, -.05, .5, .5, seed=9)
    solid(m, -hx, -2.05, 0, 8.2, -hz, hz)
    solid(m, 2.05, hx, 0, 7.0, -hz, hz)
    solid(m, -2.05, 2.05, 5.6, 8.8, -hz, hz)
    solid(m, -2.6, 2.3, 8.8, 10.7, -.55, .55)
    solid(m, -hx, hx, -.5, .13, -hz, hz)


# ------------------------------------------------------------------ basin
@model("Lock_Basin", size=(12, 12), height=4, bury=2.0, reveal=("rise", 1.5), interior=[(0, .9, 0, 7.4, 1.5, 7.4)])
def basin(m):
    p, h, ch, T, H = m.main, 5.65, 1.9, .75, 1.7
    ol = outline_rect(h, h, ch)
    F, FR, R, BR, Bk, BL, L, FL = range(8)
    K.foundation(p, ol, .1, seed=13)
    gap = Opening(0, 0, 2.6, 3.0, 0)
    tops = {BR: lambda x: 1.0 if x > -.3 else 99, Bk: lambda x: 99 if x > -2.2 else .75 + abs(x + 3.4) * .1}
    fr = walls(p, ol, 0, H, {F: [gap]}, tops, T, seed=26, per={F: dict(seed=442), FR: dict(seed=451)}, course=.56, block=1.35, back="stones")
    broken = lambda i, x: (i == F and abs(x) < 1.45) or (i == BR and x > -.5) or (i == Bk and x < -2.0)
    for i, (f, w) in enumerate(fr):
        up = i % 2                                           # every second side lies a little higher: no two covers in one plane at the corners
        coping(p, f, -w / 2 - .12, w / 2 + .12, H - .03 - .045 * up, T, 0, .25 + .085 * up, .12, 1.45, seed=30 + i, skip=lambda x, i=i: broken(i, x), ch=.05)
    course(p, ol, .08, {F: [(-h + ch, -2.3), (2.3, h - ch)]}, .7, 9)
    ring(m, ol, .62, {F: [(-h + ch, -2.3), (2.3, h - ch)], BR: [(-1.34, -.5)], Bk: [(-2.0, h - ch)]}, (F, R, Bk, L), amp=.06, spacing=.3, step=.25)
    # two inner steps, the lower one runs all round
    for r, y in ((4.75, .62), (4.2, .36)):
        for i, (f, w) in enumerate(edges_of(outline_rect(r, r, ch * r / h * .93))):
            if i == F:
                for s in (-1, 1):
                    p.box((s * (w / 4 + .72), y / 2 - K._step(f), -.28), (w / 2 - 1.44, y, .56), STONE_L, m=f, keep=cur_lod() < 2)
            else:
                p.box((0, y / 2 - K._step(f), -.28), (w, y, .56), STONE_L if i % 2 else STONE, m=f, keep=cur_lod() < 2)
    K.floor_slabs(p, -4.3, 4.3, -4.3, 4.3, .14, 1.5, seed=14, cut=lambda x, z: abs(x) + abs(z) > 6.6)
    # weir gate posts at the entrance
    for s in (-1, 1):
        lock_post(p, (s * 1.78, 0, h - .38), 2.9, .95)
    p.box((0, (DEEP + .14) / 2, h - .2), (2.7, .14 - DEEP, 1.0), STONE_L, keep=True)
    # four bronze spouts on the cut corners, fed by posts with gears
    for i in (FR, BR, BL, FL):
        f = fr[i][0]
        k = 1.0 if i != BR else .62
        p.box((0, 1.25 * k, -.38), (1.05, 2.5 * k, .95), STONE_L, ch=.08, m=f, keep=True)
        if i == BR:
            continue
        p.loft([[(x, y, z - .38) for x, z in reversed(outline_rect(a, a * .92, a * .3))] for y, a in ((2.45, .62), (2.68, .62), (3.0, .34))], BRONZE, f, keep=True)
        q = [f @ Vector(v) for v in ((0, 1.75, -.7), (0, 1.75, -1.25), (0, 1.62, -1.55), (0, 1.3, -1.68))]
        if cur_lod() < 2:
            pipe(p, q, .19, flanges=[(0, .6), (2, .95)])
        gear(p, f @ trs((0, 1.72, .16)), .42, 10, .14, phase=.2)
        handwheel(p, f @ trs((0, 1.72, .1)), .26, .22)
    # gauge column in the middle: stone shaft with three marks, the float ring and its crown rise
    for r, y0, y1 in ((1.72, .1, .5), (1.3, .5, .85)):
        p.plate(outline_rect(r, r, r * .42), y0, y1, STONE_L if r < 1.5 else STONE, .07, keep=True)
    p.lathe([(.62, .8), (.58, 1.0), (.42, 1.15), (.38, 2.75), (.52, 2.95), (.52, 3.12), (.3, 3.2)], STONE_L, n=8, keep=True)
    for y in (1.55, 1.95, 2.35):
        p.lathe([(.44, y - .06), (.47, y), (.44, y + .06)], BRONZE, n=8)
    rv = m.reveal((0, 1.0, 0))
    rv.torus((0, 1.12, 0), (0, 1, 0), 1.0, .15, BRONZE, 20, 6)
    rv.torus((0, 1.3, 0), (0, 1, 0), .99, .055, "glow_cyan", 20, 5)
    for k in range(4):
        a = math.pi * k / 2 + math.pi / 4
        d = Vector((math.sin(a), 0, math.cos(a)))
        rv.beam(d * .98 + Vector((0, 1.15, 0)), d * .62 + Vector((0, 3.28, 0)), .08, .08, BRONZE_D)
        rv.beam(d * .62 + Vector((0, 3.28, 0)), d * .16 + Vector((0, 3.36, 0)), .08, .08, BRONZE_D)
    rv.lathe([(.36, 3.26), (.4, 3.34), (.2, 3.46)], BRONZE, n=8)
    K.sun_sign(rv, trs((0, 3.78, 0)), .42, waves=False, glow=rv)
    # silt, plants, debris
    K.sand_drift(p, (-2.7, .1, -2.2), (3.6, .6, 3.0), 5)
    K.sand_drift(p, (2.5, .1, 2.2), (2.6, .35, 2.4), 6)
    K.rubble(p, (3.2, .12, -3.4), (1.2, 1.0), 13, .65, seed=9)
    for x, y, z, r, s in ((-3.0, .4, -2.6, 1.1, 1), (-2.0, .28, -1.6, .8, 2), (2.9, .32, 2.4, .9, 3), (3.4, .16, -2.3, .85, 4)):
        K.broad_plant(p, (x, y, z), r, 7, s)
    K.vines(p, fr[L][0], -2.6, .8, H + .1, 1.5, .9, .15, 4)
    K.vines(p, fr[R][0], .4, 3.0, H + .1, 1.4, .9, .15, 5)
    K.vines(p, fr[F][0], -3.6, -2.4, H + .1, 1.3, 1.0, .15, 6)
    K.roots(p, fr[Bk][0], .8, H + .2, 1.8, .15, 5, 5, spread=.6, z=.12, over=.7)
    K.moss_edge(p, fr[F][0], 1.6, 3.6, H + .2, -.3, .7, seed=7)
    K.moss_edge(p, fr[FR][0], -1.2, 1.2, H + .2, -.3, .5, seed=3)
    for s in (-1, 1):
        x0, x1 = sorted((s * 1.3, s * (h - ch)))
        solid(m, x0, x1, 0, H, h - T, h)
        x0, x1 = sorted((s * (h - T), s * h))
        solid(m, x0, x1, 0, H, -h + ch, h - ch)
    solid(m, -h + ch, h - ch, 0, H, -h, -h + T)
    solid(m, -.65, .65, 0, 2.9, -.65, .65)
    c = solid(m, -h, h, -.5, .14, -h, h)
    for i in (FR, FL, BL, BR):
        f, w = fr[i]
        c.add(K.geo_box(), STONE, f @ trs((0, .85, -T / 2), (0, 0, 0), (w, 1.7, T)))
