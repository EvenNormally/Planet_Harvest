"""Harbour town (Hafenstadt): eleven ruins at the old quay. Copper-green roofs, bronze hoods, mooring rings.

Every function builds one model in Unity space (metres, y up, front +z, origin on the ground line); see KIT_READY.md.
"""
import math
from contextlib import contextmanager

import st_kit as K
from st_kit import (BACK, BRONZE, BRONZE_D, COPPER, FRONT, LEFT, PATINA, RIGHT, STONE, STONE_D, STONE_DEEP, STONE_L, WOOD, WOOD_D, WOOD_P,
                    Opening, Vector, cur_lod, edges_of, model, outline_rect, ruin_top, trs, wall_frame)


def entry_step(m, hz, w=2.2, y=0.147, x=0.0, d=0.7):
    """Door step on its own footing (keeps the raster check happy and nothing hovers)."""
    m.main.box((x, (y - 3.05) / 2, hz + d / 2), (w, y + 3.05, d), K.STONE_L, keep=True)


# ------------------------------------------------------------------ room for the moving parts
def _below(body, n, d):
    """Convex body (points, [(point numbers, attributes)]) cut off at the plane n * x = d and closed again; None = nothing left."""
    pts, faces = body
    at = [n.dot(v) - d for v in pts]
    if max(at) <= 1e-6:
        return body
    if min(at) >= -1e-6:
        return None
    pts, made, out, after = list(pts), {}, [], {}

    def cut(a, b):
        if abs(at[a]) <= 1e-6:
            return a
        k = (min(a, b), max(a, b))
        if k not in made:
            made[k] = len(pts)
            pts.append(pts[a].lerp(pts[b], at[a] / (at[a] - at[b])))
        return made[k]
    for ids, look in faces:
        keep, leave, enter = [], None, None
        for a, b in zip(ids, ids[1:] + ids[:1]):
            if at[a] <= 1e-6:
                keep.append(a)
                if at[b] > 1e-6:
                    leave = cut(a, b)
                    keep.append(leave)
            elif at[b] <= 1e-6:
                enter = cut(b, a)
                keep.append(enter)
        keep = [q for i, q in enumerate(keep) if q != keep[i - 1]]
        if len(keep) > 2:
            out.append((keep, look))
            if leave is not None and enter is not None and leave != enter:
                after[enter] = leave
    look = faces[0][1]
    while after:
        a = next((q for q in after if q not in after.values()), next(iter(after)))
        loop = [a]
        while loop[-1] in after:
            loop.append(after.pop(loop[-1]))
        if loop[0] == loop[-1]:
            loop.pop()
        if len(loop) > 2:
            out.append((loop, (look[0], look[1] * .92, look[2], .3, look[4])))
    used = {q: i for i, q in enumerate(sorted({q for ids, _ in out for q in ids}))}
    return [pts[q] for q in sorted(used)], [([used[q] for q in ids], a) for ids, a in out]


def box_room(x0, x1, y0, y1, z0, z1):
    """Cutter for notch(): a box in model space."""
    return [(Vector(n), d) for n, d in (((0, 0, -1), -z0), ((0, 0, 1), z1), ((-1, 0, 0), -x0), ((1, 0, 0), x1), ((0, -1, 0), -y0), ((0, 1, 0), y1))]


@contextmanager
def notch(p, *cutters, largest=99.0):
    """Slots, rebates and sockets for a moving part: whatever is drawn into p inside the block loses the room of the cutters (convex, as
    planes (normal, distance)). For convex shapes, LOD 0 only. The pieces stay 2 mm apart and every shape is cut a little further back
    than the last: no two cut faces lie in one plane.
    Bodies longer than largest stay whole (a wall core is not convex)."""
    f0, v0 = len(p.faces), len(p.verts)
    yield
    if cur_lod():
        return
    root = {i: i for i in range(v0, len(p.verts))}

    def find(a):
        while root[a] != a:
            root[a] = root[root[a]]
            a = root[a]
        return a
    for f in p.faces[f0:]:
        for a in f[1:]:
            root[find(a)] = find(f[0])
    bodies, lists = {}, (p.col, p.tint, p.src, p.edge, p.lineno)
    for i in range(f0, len(p.faces)):
        bodies.setdefault(find(p.faces[i][0]), []).append((p.faces[i], tuple(q[i] for q in lists)))
    done = []
    for number, faces in enumerate(bodies.values()):
        ids = {q: i for i, q in enumerate(sorted({q for f, _ in faces for q in f}))}
        size = max(max(p.verts[q][i] for q in ids) - min(p.verts[q][i] for q in ids) for i in range(3))
        todo = [([p.verts[q] for q in ids], [([ids[q] for q in f], a) for f, a in faces])]
        for planes in cutters if size < largest else ():
            left = []
            for body in todo:
                rest, pieces = body, []
                for n, d in planes:
                    d += number * .7549 % 1 * .022
                    out = _below(rest, -n, -d - .002)
                    if out and min(max(v[i] for v in out[0]) - min(v[i] for v in out[0]) for i in range(3)) > .008:
                        pieces.append(out)
                    rest = _below(rest, n, d)
                    if rest is None:
                        break
                left += [body] if rest is None else pieces
            todo = left
        done += todo
    del p.verts[v0:], p.faces[f0:]
    for q in lists:
        del q[f0:]
    for pts, faces in done:
        base = len(p.verts)
        p.verts += pts
        for f, a in faces:
            p.faces.append([base + q for q in f])
            for q, value in zip(lists, a):
                q.append(value)


def hollow(p, rings, color, m=None, **kw):
    """Closed body round an open shaft: rings of equal point count, outside from the bottom up, inside down again."""
    n, k = len(rings[0]), len(rings)
    p.add(([q for r in rings for q in r], [(a * n + i, a * n + (i + 1) % n, (a + 1) % k * n + (i + 1) % n, (a + 1) % k * n + i) for a in range(k) for i in range(n)]),
          color, m, **kw)


def ring8(rx, y, rz=None):
    """Eight points at height y: round with one number, corners and middles of the sides of a rectangle with two."""
    c = 1 if rz else math.sqrt(.5)
    rz = rz or rx
    return [(x * (c if x and z else 1) * rx, y, z * (c if x and z else 1) * rz) for x, z in ((-1, 1), (0, 1), (1, 1), (1, 0), (1, -1), (0, -1), (-1, -1), (-1, 0))]


def flat_floor(y):
    """Warp for floor_slabs(): no slab stands higher than y (door leaves and grilles run clear of the floor)."""
    return lambda v: Vector((v.x, min(v.y, y), v.z))


def apart(p, move):
    """Warp for a block of similar shapes: move(place, number of the shape) -> place. A few millimetres keep ends and sides that meet at a
    joint out of one plane."""
    seen = [-1, -1]

    def fn(v):
        if len(p.verts) != seen[0]:
            seen[0], seen[1] = len(p.verts), seen[1] + 1
        return move(v, seen[1])
    return fn


def shifted_by(*offsets):
    """move for apart(): the shapes take turns with these offsets."""
    return lambda v, k: v + Vector(offsets[k % len(offsets)])


def hood(p, *args, cx=0.0, cz=0.0, **kw):
    """bronze_hood() whose ribs are turned against each other by a quarter of a degree: their sides do not flicker where they overlap."""
    c, s = math.cos(math.radians(.25)), math.sin(math.radians(.25))
    with p.warp(apart(p, lambda v, k: v if k % 2 else Vector((cx + (v.x - cx) * c + (v.z - cz) * s, v.y, cz + (v.z - cz) * c - (v.x - cx) * s)))):
        return K.bronze_hood(p, *args, **kw)


def far_roof(p):
    """Warp for a roof in LOD 1 and 2: the ends of its two slopes overlap at the ridge and must not share a plane."""
    return apart(p, shifted_by(*((.003 * k, 0, 0) for k in range(7))) if cur_lod() else lambda v, k: v)


def joints(p):
    """Warp for a frame of two rings of stones: their joints do not lie in one plane."""
    return apart(p, shifted_by(*((0, .0013 * k, 0) for k in range(7))))


def open_sill(o):
    """The same opening down to the ground, for the wall behind a door frame: no thin course under the threshold."""
    return Opening(o.x, 0, o.w, o.h + o.y, o.c)


@model("Harbor_House_A", size=(8, 7), height=8, bury=4.0, reveal=("rise", 1.5), interior=[(0, 2.2, 0, 5.8, 4.1, 4.6)])
def house_a(m):
    p, hx, hz, h = m.main, 3.62, 3.02, 5.0
    ol = outline_rect(hx, hz)
    door = Opening(-0.9, 0.12, 1.7, 2.75, 0.6)
    win = Opening(1.75, 1.35, 0.95, 1.35, 0.3)
    side = Opening(-0.4, 1.35, 1.0, 1.35, 0.3)
    top_r = ruin_top(-hz, hz, 5.3, 3.9, 4, 5, (1.6, 1.5, 2.6))
    top_b = lambda x: 9 if x > -1.9 else 2.7 + (x + 3.6) * 0.9
    lean = K.taper(0.012)
    K.foundation(p, ol, 0.12, seed=1)
    entry_step(m, hz, 2.3, x=-0.9)
    with p.warp(lean):
        fr = K.walls(p, ol, 0.0, h, {FRONT: [door, win], LEFT: [side]}, {RIGHT: top_r, BACK: top_b}, 0.55, seed=3, back_color="plaster")
        K.quoins(p, ol, -.06, h, seed=2, tops=[9, 9, 2.6, 9])
        K.gate_frame(p, fr[0][0], door, seed=1, depth=0.75)
        K.window(p, fr[0][0], win, dark=False, seed=2)
        K.window(p, fr[3][0], side, dark=False, seed=3)
        K.moulding(p, ol, h - 0.5, scale=.85, seed=2, skip=lambda i, x: (i == RIGHT and x > -0.6) or (i == BACK and x < -0.6))
        K.moulding(p, ol, 0.12, scale=0.8, seed=5, skip=lambda i, x: i == FRONT and abs(x + 0.9) < 1.5)
        for i in (RIGHT, LEFT):
            K.gable_wall(p, fr[i][0] @ trs((0, 0, -.014)), 2 * hz - 0.2, h, 2.3, seed=i, openings=[Opening(0, h + .55, .7, .8, .25)],
                         skip=(lambda x, y: x > 0.4 - (y - h) * .3) if i == RIGHT else None)
    K.water_ring(m, ol, 3.55, warp=lean, waves=(FRONT, LEFT), skip=lambda i, x: (i == RIGHT and x > -0.2) or (i == BACK and x < -1.6))
    # roof, torn open over the broken corner
    hole = lambda u, v: (u - 0.02) ** 2 / .16 + (v - .25) ** 2 / .5 < 1
    with notch(p, box_room(-2.349, -1.451, 5.3, 7.9, -.27, .27)), p.warp(far_roof(p)):
        K.gable_roof(p, hx, hz, h + (.05 if cur_lod() < 2 else -.03), 2.35, 0.3, rows=5, cols=9, skip_back=lambda u, v: hole(u, v), skip_front=lambda u, v: u > .84 and v > .55, seed=4)
    # stack that hides the vane: an open shaft, the vane rises through its mouth
    if cur_lod():
        p.box((-1.9, 6.6, 0), (0.95, 2.4, 0.95), STONE, keep=True)
        for y, s in ((6.95, 1.12), (7.72, 1.18)):
            p.box((-1.9, y, 0), (s, 0.2, s), STONE_L, keep=True)
    else:
        for y0, y1, s, ix, iz, ch, col in ((5.4, 7.8, .475, .435, .17, .03, STONE), (6.85, 7.05, .56, .455, .3, .04, STONE_L), (7.62, 7.82, .59, .455, .3, .04, STONE_L)):
            hollow(p, [ring8(a, y, b) for a, y, b in ((s, y0, s), (s, y1 - ch, s), (s - ch, y1, s - ch), (ix, y1, iz), (ix, y0, iz))], col, trs((-1.9, 0, 0)))
    rv = m.reveal((-1.9, 6.6, 0))
    rv.rod((-1.9, 5.6, 0), (-1.9, 7.0, 0), .06, BRONZE_D, 6)
    K.sun_sign(rv, trs((-1.9, 7.05, 0)), 0.42, glow=rv)
    # room
    K.floor_slabs(p, -hx + .5, hx - .5, -hz + .5, hz, 0.14, 1.3, seed=2)
    if cur_lod() < 2:
        p.box((2.2, .95, 1.9), (1.5, .12, .8), WOOD)
    else:                                              # end of the band at the broken corner
        p.box((3.375, 3.89, -2.8), (.22, 1.24, .09), STONE_L, keep=True)
    for x in (1.6, 2.55):
        p.box((x, .5, 1.9), (.12, .8, .7), WOOD_D)
    K.barrel(p, (-2.5, .14, -1.9))
    K.barrel(p, (-1.7, .14, -2.1), .3, .8)
    for x in (-1.2, 1.2):
        p.beam((x, h - .15, -hz + .3), (x, h - .15, hz - .3), .2, .26, WOOD_D)
    # overgrowth and debris
    K.rubble(p, (2.2, .1, -2.0), (1.3, .9), 12, .6, seed=3)
    F, L, R, Bk = (f[0] for f in fr)
    K.roots(p, fr[1][0], 1.2, 3.0, 2.8, .13, 3, 5)
    K.vines(p, fr[0][0], 0.4, 3.3, 4.7, 2.0, 1.0, .28, 9)
    K.vines(p, fr[3][0], 0.6, 2.9, 4.7, 3.2, 1.3, .28, 10)
    # collision
    m.col_walls(ol, 0, h, .55, {FRONT: [door]})
    m.col_box((0, -1.45, 0), (2 * hx, 3.2, 2 * hz))
    m.col_box((-.9, -1.45, hz + .35), (2.3, 3.2, .7))
    c = m.col()
    for s in (1, -1):
        c.add(K.geo_prism([(0, 0), (3.35, -2.35), (3.35, -2.6), (0, -.3)], -3.9, 3.9), STONE, K.frame((0, h + 2.4, 0), (0, 0, s), (0, 1, 0), (1, 0, 0)))


# ------------------------------------------------------------------ shared by several models
def railing(p, pts, h=1.0, color=BRONZE_D, every=1.6, gap=None, mid=True):
    """Bronze railing along points; gap(x, z) -> True leaves it out."""
    for a, b in zip(pts, pts[1:]):
        a, b = Vector(a), Vector(b)
        n = max(1, int(round((b - a).length / every)))
        for k in range(n):
            q, r = a.lerp(b, k / n), a.lerp(b, (k + 1) / n)
            c = (q + r) / 2
            if gap and gap(c.x, c.z):
                continue
            up = Vector((0, h, 0))
            p.beam(q, q + up * 1.08, .12, .12, color, keep=True)
            p.beam(q + up, r + up, .1, .1, BRONZE)
            if mid and cur_lod() == 0:
                p.beam(q + up * .5, r + up * .5, .06, .06, color)


def lantern(p, pos, s=.32, glow=None):
    """Hanging lamp: bronze cap and cage; glow = part that carries the lit core."""
    x, y, z = pos
    p.lathe([(s * .2, s * 1.5), (s * .75, s), (s * .75, s * .9), (0, s * .9)], BRONZE, pos, 6)
    p.lathe([(s * .6, -s * .1), (s * .6, 0), (0, 0)], BRONZE_D, pos, 6)
    if cur_lod() == 0:
        for k in range(4):
            a = math.pi / 4 + k * math.pi / 2
            d = Vector((math.cos(a) * s * .55, 0, math.sin(a) * s * .55))
            p.rod(Vector(pos) + d, Vector(pos) + d + Vector((0, s * .95, 0)), .02, BRONZE_D, 4)
    if glow is not None:
        glow.lathe([(s * .38, .02), (s * .38, s * .85)], "glow_amber", pos, 6, keep=True)


@model("Harbor_Lighthouse", size=(8, 8), height=24, bury=11.0, reveal=("rise", 2.3), interior=[(0, 2.6, 0, 4.0, 4.6, 4.0)], budget=16000)
def lighthouse(m):
    p, r, h = m.main, 3.5, 17.0
    ol = outline_rect(r, r, r * .586)
    door = Opening(0, .25, 1.7, 2.9, .62)
    lean = K.taper(.0235)
    K.foundation(p, outline_rect(3.72, 3.72, 1.6), .25, seed=1)
    breach = lambda x, y: (x / 1.17) ** 2 + ((y - 9.9) / 1.75) ** 2 < 1 + .3 * math.sin(x * 9 + y * 4)
    slit = lambda y: Opening(0, y, .62, 1.5, .2)
    ops = {0: [door, slit(8.2), slit(13.6)], 2: [slit(6.6), slit(11.9)], 4: [slit(9.2), slit(13.9)], 6: [slit(7.4), slit(12.4)], 7: [slit(10.4)]}
    with p.warp(lean):
        fr = edges_of(ol)
        for i, (f, w) in enumerate(fr):
            K.masonry(p, f, -w / 2, w / 2, .2, h, .6, ops.get(i, ()), skip=breach if i == 1 else None, course=.74, block=1.45, seed=20 + i if i not in (1, 4) else 43 + i,
                      back_color="plaster" if i in (0,) else STONE_DEEP)
        K.gate_frame(p, fr[0][0], door, .45, .2, .8, seed=1)
        if cur_lod() < 2:
            for i, os_ in ops.items():
                for o in os_:
                    if o is not door:
                        K.gate_frame(p, fr[i][0], o, .2, .1, .3, seed=int(o.y * 7), sill=cur_lod() == 0)
        K.moulding(p, ol, .25, scale=1.1, seed=1, skip=lambda i, x: i == 0 and abs(x) < 1.35)
        K.moulding(p, ol, 7.0, STONE_L, .9, seed=2, skip=lambda i, x: i == 1 and x > .2)
        for i, (f, w) in enumerate(fr):               # bronze belt
            if i != 1:
                K.bronze_strap(p, f @ trs((0, 0, .08 if cur_lod() < 2 else .045)), [(-w / 2 - .03, 12.7), (w / 2 + .03, 12.7)], .34, .07, studs=False, keep=True)
        K.moulding(p, ol, h - 1.14, STONE, 1.5, seed=3)
        K.moulding(p, ol, h - .5, STONE_L, 2.1, seed=4)
        K.wave_emblem(m, fr[0][0], 0, 4.05, 1.7, .3)
    K.water_ring(m, ol, 4.9, warp=lean, waves=(1, 7), skip=lambda i, x: i == 0)
    # gallery and lantern
    g = outline_rect(3.05, 3.05, 1.75)
    if cur_lod():
        p.plate(g, h + .3, h + .6, STONE_L, keep=True)
    else:                                              # round well for the light
        well = outline_rect(1.28, 1.28, 1.28 * .586)
        hollow(p, [[(x, y, z) for x, z in q] for q, y in ((g, h + .3), (g, h + .54), (outline_rect(2.99, 2.99, 1.725), h + .6), (well, h + .6), (well, h + .3))], STONE_L)
    R = 2.85 / math.cos(math.pi / 8)
    ring = [Vector((R * math.sin(math.radians(22.5 + 45 * k)), h + .6, R * math.cos(math.radians(22.5 + 45 * k)))) for k in range(9)]
    railing(p, ring, .95, every=2.4, gap=lambda x, z: x > 1.2 and -1.8 < z < 1.3)
    p.lathe([(2.0, 0), (2.0, .9), (2.14, 1.0), (2.14, 1.2), (1.55, 1.2), (1.55, .1)], STONE, (0, h + .6, 0), 8, closed=True, m=trs((0, 0, 0), (0, 22.5, 0)), keep=True)
    if cur_lod():
        p.lathe([(1.6, 0), (1.6, .16)], STONE_DEEP, (0, h + .6, 0), 8)
    else:
        p.lathe([(1.6, -.02), (1.6, .16), (1.4, .16), (1.4, -.02)], STONE_DEEP, (0, h + .6, 0), 8, closed=True, m=trs((0, 0, 0), (0, 22.5, 0)))
    for k in range(8):
        a = math.radians(22.5 + 45 * k)
        q = Vector((1.82 * math.sin(a), h + 1.8, 1.82 * math.cos(a)))
        if k == 1:                                     # snapped post
            p.beam(q, q + Vector((.12, 1.1, .05)), .2, .2, BRONZE_D, keep=True)
            continue
        p.beam(q, q + Vector((0, 2.1, 0)), .2, .2, BRONZE_D, up=(q.x, 0, q.z), keep=True)
    hood(p, 1.78, 1.78, h + 3.85, 2.25, .42, .95 * 1.05, top=.34, lip=.32)
    p.rod((0, h + 6.05, 0), (0, h + 6.9, 0), .07, BRONZE_D, 5, .03, keep=True)
    p.lathe([(0, -.22), (.2, 0), (0, .22)], BRONZE, (0, h + 6.55, 0), 8)
    # light: rises out of the parapet drum
    rv = m.reveal((0, h + .8, 0))
    rv.lathe([(1.15, 0), (1.15, .14), (.55, .2)], BRONZE, (0, h - 1.35, 0), 12)
    rv.lathe([(.55, .2), (.95, .55), (1.02, .95), (.95, 1.35), (.55, 1.7)], "glow_amber", (0, h - 1.35, 0), 12)
    for y, q in ((.52, 1.04), (.92, 1.13), (1.32, 1.04)):
        rv.torus((0, h - 1.35 + y, 0), (0, 1, 0), q, .05, BRONZE, 12, 4)
    for k in range(4):                                 # cage that carries the rings
        a = math.radians(45 + 90 * k)
        q = Vector((math.sin(a) * 1.07, h - 1.35, math.cos(a) * 1.07))
        rv.beam(q + Vector((0, .1, 0)), q + Vector((0, 1.4, 0)), .08, .07, BRONZE_D, up=(math.sin(a), 0, math.cos(a)))
    rv.lathe([(.6, 1.68), (.62, 1.8), (.2, 2.0), (0, 2.1)], BRONZE_D, (0, h - 1.35, 0), 12)
    rv.rod((0, h - 3.6, 0), (0, h - 1.3, 0), .22, BRONZE_D, 8)
    # room with the start of the stair, closed by a vault
    K.floor_slabs(p, -2.8, 2.8, -2.8, 3.3, .26, 1.4, seed=1, cut=lambda x, z: abs(x) + abs(z) > 4.1)
    p.lathe([(3.0, 0), (3.0, .3)], WOOD_D, (0, 5.35, 0), 8, m=trs((0, 0, 0), (0, 22.5, 0)), keep=True)
    if cur_lod() == 0:
        for k in range(11):
            a = 150 - k * 14
            d = Vector((math.sin(math.radians(a)), 0, math.cos(math.radians(a))))
            p.box(d * 2.35 + Vector((0, .42 + k * .27, 0)), (1.0, .2, .62), STONE_L, (0, a + 90, 0))
    K.barrel(p, (-1.7, .26, -1.5))
    # overgrowth
    with p.warp(lean):
        K.roots(p, fr[1][0], .1, 8.4 if cur_lod() == 0 else 8.75, 7.2, .2, 4, 4, z=.12 if cur_lod() == 0 else .34, over=.3, spread=.9)
        K.vines(p, fr[2][0], -1.3, 1.3, 7.35, 3.4, 1.1, .3, 4, leaf=.34)
        K.vines(p, fr[7][0], -1.2, .6, 16.4, 4.6, 1.0, .5, 5, leaf=.36)
        K.moss_edge(p, fr[7][0], -1.4, 1.4, 7.38, .1, .8, seed=1)
        K.moss_edge(p, fr[0][0], -1.4, 1.4, 7.38, .1, .6, seed=2)
        K.mooring_ring(p, fr[6][0], 0, 2.4, 1.0)
        K.mooring_ring(p, fr[2][0], 0, 2.4, 1.0)
    # collision: hollow foot, solid shaft, gallery
    body = m.col_walls(ol, 0, 5.4, .6, {0: [door]})
    m.col().add(K.geo_lathe([(3.4, 5.3), (3.3, 11.3)], 8), STONE, trs((0, 0, 0), (0, 22.5, 0)))
    m.col().add(K.geo_lathe([(2.95, 11.3), (2.45, h)], 8), STONE, trs((0, 0, 0), (0, 22.5, 0)))
    c = m.col()
    c.add(K.geo_lathe([(3.1, h), (3.1, h + .6)], 8), STONE, trs((0, 0, 0), (0, 22.5, 0)))
    c.add(K.geo_lathe([(2.0, h + .6), (2.0, h + 6)], 8), STONE, trs((0, 0, 0), (0, 22.5, 0)))
    m.col_box((0, -1.4, 0), (7.5, 3.3, 7.5), into=body[-1])


@model("Harbor_TowerHouse", size=(9, 9), height=15, bury=7.0, reveal=("rise", 1.5), interior=[(0, 2.6, 0, 5.8, 4.8, 5.8)], budget=14000)
def tower_house(m):
    """Relative of the two harbour towers of the reference: battered block, stepped gate, bronze hood that lifts."""
    p, r, h = m.main, 4.05, 11.6
    ol = outline_rect(r, r)
    lean = K.taper(.0262)
    gate = Opening(0, .2, 2.0, 3.2, .85)
    hole = Opening(0, .2, 2.44, 3.42, .95)
    win = lambda y, x=0.0: Opening(x, y, .95, 1.5, .32)
    crenel = lambda w: [Opening(x, 10.5, .7, .75, .1) for x in (-1.9, 1.9)]
    K.foundation(p, ol, .2, grow=.32, seed=2)
    K.stairs(p, wall_frame((0, 0, r + .38), (0, 0, 1)), 2.6, .2, .3, .2)
    with p.warp(lean):
        fr = K.walls(p, ol, 0, h, {FRONT: [hole] + crenel(0), LEFT: [win(6.4), *crenel(0)], RIGHT: [win(2.2, -1.2), win(6.4, .8), *crenel(0)],
                                   BACK: [win(6.9, -.9)] + crenel(0)}, {BACK: lambda x: 99 if x < 1.4 else 9.9 - (x - 1.4) * .9}, .7,
                     seed=6, course=.78, block=1.6)
        K.quoins(p, ol, -.06, h - 1.3, (1.05, .62), .78, seed=3, tops=[99, 99, 99, 8.2])
        K.gate_frame(p, fr[0][0], gate, .5, .24, .7, rings=2, seed=23)
        for i, w in ((LEFT, win(6.4)), (RIGHT, win(2.2, -1.2)), (RIGHT, win(6.4, .8)), (BACK, win(6.9, -.9))):
            K.window(p, fr[i][0], w, .7, dark=w.y > 5, seed=i)
        K.moulding(p, ol, .2, scale=1.15, seed=1, skip=lambda i, x: i == 0 and abs(x) < 1.8)
        K.moulding(p, ol, 5.55, scale=.8, seed=2)
        K.moulding(p, ol, h - .42, scale=.9, seed=4, skip=lambda i, x: i == BACK and x > 1.0)
        K.wave_emblem(m, fr[0][0] @ trs((0, 0, .03)), 0, 7.5, 2.7, .62)
        for f, _ in fr:                                # crenels stay dark until the hood lifts
            for x in (-1.9, 1.9):
                p.box((x, 10.9, -.125), (.8, .9, .05), "dark", m=f, keep=True)     # in front of the light
        for x, y in ((-2.75, 2.1), (2.75, 2.1), (2.75, 4.54)):
            K.mooring_ring(p, fr[0][0], x, y, 1.0)
        K.mooring_ring(p, fr[LEFT][0], 0, 2.6, 1.2)
        K.roots(p, fr[BACK][0], 2.4 if cur_lod() == 0 else 2.2, 9.0, 7.5, .19, 4, 9, z=.16 if cur_lod() == 0 else .24, spread=1.1)
        K.vines(p, fr[LEFT][0], -2.4, .6, 5.75, 3.4, 1.0, .31, 11, leaf=.32)
        K.vines(p, fr[RIGHT][0], .6, 3.2, 5.75, 4.2, 1.1, .31, 9, leaf=.32)
        K.vines(p, fr[FRONT][0], 1.7, 3.3, 5.75, 1.9, 1.1, .26, 10, leaf=.3)
        for i, a, b in ((0, -3.2, 3.2), (LEFT, -3, 1), (RIGHT, 0, 3.2)):
            K.moss_edge(p, fr[i][0], a, b, 5.88, .08, .6, seed=i)
    K.water_ring(m, ol, 4.35, warp=lean, waves=(LEFT, RIGHT), skip=lambda i, x: i == FRONT and abs(x) < 1.6)
    # hood = moving part, with a lit ring under its skirt
    s = 1 - .0262 * h
    hr = r * s
    rv = m.reveal((0, h, 0))
    hood(rv, hr, hr, h + .02, 2.64, .42, .75, top=.46, lip=.5)
    K.sun_sign(rv, trs((0, h + 2.98, 0)), .3, waves=False)
    rv.plate(outline_rect(hr - .65, hr - .65, .4), h - 1.35, h - .02, "glow_amber", keep=True)
    for i, (f, w) in enumerate(edges_of(outline_rect(hr - .65, hr - .65, .4))):      # cage in front of the light, inside the walls
        for k in range(5 if i % 2 == 0 else 1):
            x = (k - 2) * w / 5 if i % 2 == 0 else 0
            rv.beam(f @ Vector((x, h - 1.4, .04)), f @ Vector((x, h - .03, .04)), .12, .1, BRONZE_D, up=f.col[2].xyz)
        rv.beam(f @ Vector((-w / 2, h - .7, .05)), f @ Vector((w / 2, h - .7, .05)), .1, .12, BRONZE)
        rv.beam(f @ Vector((-w / 2, h - 1.4, .05)), f @ Vector((w / 2, h - 1.4, .05)), .14, .16, BRONZE)
    for x in (-1, 1):
        for z in (-1, 1):
            rv.beam((x * (hr - .7), h - 1.9, z * (hr - .7)), (x * (hr - .7), h, z * (hr - .7)), .3, .3, BRONZE_D)
    p.plate(outline_rect(hr - .35, hr - .35, 1.1), h - 1.68, h - 1.52, STONE_DEEP, keep=True)      # corners open for the posts of the cage
    # hall
    K.floor_slabs(p, -r + .6, r - .6, -r + .6, r - .1, .22, 1.5, seed=3)
    p.plate(outline_rect(r - .9, r - .9), 5.2, 5.4, WOOD_D, keep=True)
    for x in (-1.9, 0, 1.9):
        p.beam((x, 5.08, -r + .9), (x, 5.08, r - .9), .26, .3, WOOD)
    for x, z in ((-1.7, -1.6), (1.7, -1.6)):
        K.column(p, (x, .2, z), 4.75, .3, seed=int(x))
    K.crate(p, (-2.5, .22, .6), rot=12)
    K.crate(p, (-2.5, .22, -.6), (.7, .6, .7), rot=-8)
    K.barrel(p, (2.6, .22, 1.9))
    K.sand_drift(p, (.7, .12, r - .5), (2.8, .3, 1.8), 2)
    m.col_walls(ol, 0, 5.3, .8, {FRONT: [gate]})
    m.col_box((0, 8.2, 0), (6.9, 6.0, 6.9))
    m.col_box((0, 12.4, 0), (6.3, 2.0, 6.3))
    m.col_box((0, -1.4, 0), (8.4, 3.2, 8.7))
    c = m.col()
    for x in (-1.7, 1.7):
        m.col_box((x, 2.7, -1.6), (.8, 5, .8), into=c)


def truss(p, x, hz, y, ridge, color=WOOD, snapped=0):
    """Roof truss across z at x; snapped = -1 / 1: that rafter has broken off half way."""
    p.beam((x, y, -hz), (x, y, hz), .24, .28, color, keep=cur_lod() < 2)
    for s in (-1, 1):
        t = .45 if s == snapped else 1.0
        p.beam((x, y, s * hz), (x, y + ridge * t, s * hz * (1 - t)), .2, .24, color, keep=cur_lod() < 2)
    p.beam((x, y, 0), (x, y + ridge - .1, 0), .18, .18, WOOD_D)
    if cur_lod() == 0:
        for s in (-1, 1):
            p.beam((x, y + .1, 0), (x, y + ridge * .5, s * hz * .5), .14, .16, WOOD_D)
            p.box((x, y + .05, s * (hz - .3)), (.3, .4, .5), BRONZE_D)


@model("Harbor_Warehouse", size=(16, 10), height=8, bury=4.0, reveal=("turn", -100), budget=14500,
       interior=[(0, 2.1, -.3, 14, 3.9, 7.0)])
def warehouse(m):
    """Long store with buttresses, a cross gable with hoist over the bronze gate and a torn-open far end."""
    p, hx, hz, h, ridge = m.main, 7.45, 4.3, 4.35, 2.75
    ol = outline_rect(hx, hz)
    gate = Opening(0, .14, 3.2, 3.3, .9)
    slot = lambda x: Opening(x, 2.0, .9, 1.25, .3)
    fronts, backs = [slot(-5.3), slot(-3.55), slot(3.55), slot(5.3)], [slot(-5.3), slot(-1.8), slot(1.8)]
    ends = Opening(.4, .14, 1.8, 2.8, .6)
    K.foundation(p, ol, .14, seed=3)
    top_r = ruin_top(-hz, hz, 4.4, 2.6, 11, 5)
    top_b = lambda x: 9 if x > -3.6 else 4.3 + (x + 3.6) * .62      # back frame: +x of the model is -x here
    top_f = lambda x: 9 if x < 5.8 else 3.4
    fr = K.walls(p, ol, 0, h, {FRONT: [gate, Opening(1.72, .14, .28, 2.7, .02), Opening(1.24, 2.7, .72, .74, .02)] + fronts, BACK: backs, LEFT: [ends]}, {RIGHT: top_r, BACK: top_b, FRONT: top_f}, .6, seed=9,
                 course=.72, block=1.5, back_color="plaster")
    F, R, Bk, L = (f[0] for f in fr)
    K.quoins(p, ol, -.06, h, (.9, .55), .72, seed=5, proud=.13, tops=[9, 3.3, 2.2, 9])
    # rebate in the right jamb: the leaf folds into it when it stands open
    with notch(p, box_room(.68, 1.885, .1, 3.43, 3.0, 4.03) + [(Vector((1, 1, 0)), 4.66)]):
        K.gate_frame(p, F, gate, .5, .3, .9, seed=1)
    p.prism([(1.62, 2.55), (1.88, 2.55), (1.88, 4.14), (-.55, 4.14), (-.55, 3.7), (.55, 3.7)], -.235, -.085, STONE_D, F, keep=True)      # closes the rebate to the front
    K.gate_frame(p, L, ends, .4, .16, .75, seed=2)
    for f, ws in ((F, fronts), (Bk, backs)):
        for w in ws:
            K.window(p, f, w, .6, 2, dark=False, seed=int(w.x * 10))
    for f, xs in ((F, (-6.2, -4.42, -2.5, 2.5, 4.42)), (Bk, (6.2, 3.6, 0, -3.4)), (L, (-2.6, 3.2))):
        for x in xs:                                   # buttresses
            buttress(p, f, x, 3.7)
    K.moulding(p, ol, h - .6, scale=.7, seed=6, skip=lambda i, x: i == RIGHT or (i == BACK and x < -2.6) or (i == FRONT and (abs(x) < 2.4 or x > 5.6)))
    K.water_ring(m, ol, 3.42 - .9, waves=(LEFT,), skip=lambda i, x: (i == FRONT and x < 6.35) or (i == BACK and (x < 2.4 or x > 5.6 or 4.2 < x < 5.0)) or i in (RIGHT,) or (i == LEFT and abs(x - .4) < 1.5), spacing=.3)
    # cross gable over the gate with wave sign and hoist
    K.gable_wall(p, F @ trs((0, 0, .06)), 5.0, h - .25, 2.75, .55, STONE, 4, skip=lambda x, y: False, moss=0)
    if cur_lod() < 2:                                  # closes the steps, 15 mm above the foot of the gable
        p.prism([(-2.48, h - .235), (2.48, h - .235), (0, h + 2.5)], -.38, -.105, STONE_D, F, keep=True)
    K.wave_emblem(m, F @ trs((0, 0, .08)), 0, h + .22, 1.7, .36)
    for s in (1, -1):
        e = [(s * 2.75, h - .45, hz + .3), (s * 2.75, h - .45, .9), (0, h + 2.65, .9), (0, h + 2.65, hz + .3)]
        if s < 0:
            e = [e[1], e[0], e[3], e[2]]
        with p.warp(lambda v, s=s: v + Vector((0, 0, .013 + .0065 * s))):     # ends of the two slopes not in one plane
            K.sheet_roof(p, *e, 5, 4, seed=30 + s, skip=lambda u, v: False)      # no boards below: the plates get a back
    p.beam((0, h + 2.45, hz - 2.5), (0, h + 2.45, hz + .62), .26, .3, WOOD, keep=True)
    p.torus((0, h + 2.1, hz + .42), (1, 0, 0), .2, .06, BRONZE, 10, 4)
    K.chain(p, [(0, h + 1.9, hz + .42), (0, h + .1, hz + .42)], .035)
    K.crate(p, (0, h - .72, hz + .42), (.5, .5, .4), 0)
    # main roof: the right third has fallen in
    hole_f = lambda u, v: u > .79 + .1 * math.sin(v * 8) or (.12 < u < .2 and .35 < v < .75)
    hole_b = lambda u, v: u < .34 - .16 * v + .05 * math.sin(v * 11) or (.7 < u < .8 and v < .35)
    cross = lambda u, v: abs(u - .5) < .17 * (1 - v)
    with p.warp(far_roof(p)):
        K.gable_roof(p, hx, hz, h, ridge, .3, rows=6, cols=15, rafters=False, skip_front=lambda u, v: hole_f(u, v) or cross(u, v), skip_back=hole_b, seed=8)
    K.gable_wall(p, L, 2 * hz - .2, h, ridge, .5, seed=2, openings=[Opening(0, h + .7, .9, 1.0, .3)])
    for k, x in enumerate((-5.4, -2.9, 2.9, 5.0)):
        truss(p, x, hz - .35, h - .12, ridge - .12, snapped=0 if k < 3 else 1)
    # ridge vent with louvres
    p.box((-3.6, h + ridge + .1, 0), (2.6, .55, 1.0), BRONZE_D, keep=True)
    for x in (-4.6, -4.1, -3.6, -3.1, -2.6):
        p.box((x, h + ridge + .1, 0), (.1, .5, 1.1), BRONZE)
    p.plate(outline_rect(1.5, .72), 0, .1, COPPER, m=trs((-3.6, h + ridge + .37, 0)), keep=True)
    # gate leaves: the left one stands ajar for good, the right one swings open
    F2 = F @ trs((0, 0, -.35))
    K.bronze_leaf(p, F2 @ trs((-1.6, .16, 0), (0, 62, 0)), 1.56, 3.2, .85, side=-1)
    rv = m.reveal((1.6, .2, hz - .35))
    K.bronze_leaf(rv, F2 @ trs((.03, .16, 0)), 1.56, 3.2, .85, side=1)
    rv.torus((.32, 1.5, hz - .22), (0, .1, 1), .17, .04, BRONZE, 10, 4)
    K.sun_sign(rv, trs((.84, 2.25, hz - .28)), .36, waves=False)
    rv.rod((1.6, .17, hz - .38), (1.6, 2.5, hz - .38), .07, BRONZE, 6)
    # store
    with p.warp(flat_floor(.15)):
        K.floor_slabs(p, -hx + .55, hx - .55, -hz + .55, hz - .05, .15, 1.9, seed=4)
    for x, z, r, s in ((-6.0, -2.7, 5, 1.1), (-4.9, -2.9, -9, .9), (-5.9, -1.5, 12, .85), (3.4, -2.8, 20, 1.0), (-6.0, 2.6, 0, .9)):
        K.crate(p, (x, .16, z), (s, s * .85, s), r)
    K.crate(p, (-5.6, 1.1, -2.75), (.8, .7, .8), 30)
    for x, z in ((-2.6, -3.0), (-1.8, -3.1), (-2.2, -2.3), (1.9, -3.1)):
        K.barrel(p, (x, .16, z))
    K.barrel(p, (.6, .5, -2.9), axis=(1, 0, 0))
    K.rubble(p, (5.4, .13, -1.6), (1.5, 1.9), 16, .7, seed=7)
    K.broad_plant(p, (4.4, .15, .8), .9, seed=1)
    K.roots(p, Bk, -4.6, 3.6, 3.4, .16, 4, 2, spread=1.2)
    K.vines(p, F, 4.8, 6.6, 3.5, 2.2, 1.3, .18, 5)
    K.vines(p, Bk, 1.0, 5.0, 4.2, 2.4, 1.0, .25, 12, leaf=.34)
    m.col_walls(ol, 0, h, .6, {FRONT: [gate], LEFT: [ends]})
    m.col_box((0, -1.45, 0), (2 * hx, 3.2, 2 * hz))
    c = m.col()
    for s in (1, -1):
        c.add(K.geo_prism([(0, 0), (4.6, -2.95), (4.6, -3.2), (0, -.3)], -7.7, 3.4), STONE, K.frame((0, h + ridge + .1, 0), (0, 0, s), (0, 1, 0), (1, 0, 0)))
    c = m.col()
    m.col_box((-5.6, .75, -2.5), (2.0, 1.2, 1.9), into=c)
    m.col_box((5.5, .5, -1.6), (2.2, .8, 2.8), into=c)


def buttress(p, f, x, h, w=.62, d=.5, color=STONE_L):
    """Sloped buttress on a wall frame; stands on its own strip of footing."""
    rings = [(d, -3.05), (d, h * .35), (d * .66, h * .42), (d * .58, h * .82), (.02, h)]
    v = [(x + s * w / 2, y, z) for z, y in rings for s in (-1, 1)]
    n = len(rings)
    fs = [(2 * k, 2 * k + 1, 2 * k + 3, 2 * k + 2) for k in range(n - 1)]
    v += [(x - w / 2, y, -.1) for _, y in rings] + [(x + w / 2, y, -.1) for _, y in rings]
    fs.append((2 * n - 2, 2 * n - 1, 4 * n - 1, 3 * n - 1))
    for k in range(n - 1):
        a, b = 2 * n + k, 3 * n + k
        fs += [(a, 2 * k, 2 * k + 2, a + 1), (2 * k + 1, b, b + 1, 2 * k + 3)]
    p.add((v, fs), color, f, K.rng("butt", x).uniform(.9, 1.04), None, True, False)


@model("Harbor_MarketHall", size=(18, 12), height=9, bury=4.4, reveal=("rise", 1.9), budget=16000, interior=[(0, 2.2, 0, 14.6, 4.1, 8.8)])
def market_hall(m):
    """Open arcades all round, hipped copper roof, bronze belfry whose sun bell rises."""
    p, hx, hz, h = m.main, 8.25, 5.25, 4.9
    ol = outline_rect(hx, hz)
    K.foundation(p, outline_rect(hx + .28, hz + .28), .2, grow=.1, seed=4)
    span, rise, spring = 2.2, .95, 2.35
    xs, zs = [-6.4, -3.2, 0, 3.2, 6.4], [-3.4, 0, 3.4]
    arches = lambda cs: [K.arch_opening(span, spring, rise, c, .2) for c in cs]
    gone = lambda i, x: (i == BACK and x < -4.7) or (i == RIGHT and x > 1.6)
    top_b = lambda x: 9 if x > -4.9 else 1.3 + .5 * math.sin(x * 5)
    top_r = lambda x: 9 if x < 1.75 else 2.1 + .8 * math.sin(x * 4)
    fr = K.walls(p, ol, .2, h, {FRONT: arches(xs), BACK: arches(xs), RIGHT: arches(zs), LEFT: arches(zs)}, {BACK: top_b, RIGHT: top_r}, .7,
                 seed=11, course=.62, block=1.3, back_color=STONE)
    for i, cs in ((FRONT, xs), (BACK, xs), (RIGHT, zs), (LEFT, zs)):
        for k, c in enumerate(cs):
            if gone(i, c + (1.0 if i == BACK else -1.0)) or gone(i, c):
                continue
            if cur_lod() < 2:
                K.arch(p, fr[i][0] @ trs((c, .2 + K._step(fr[i][0]), 0)), span, spring, rise, .4, -.72, .17, 9, seed=i * 10 + k)
        w = fr[i][1]
        for x in [cs[0] - 1.6] + [c + 1.6 for c in cs]:           # piers: base and impost
            if gone(i, x):
                continue
            x = max(-w / 2 + .45, min(w / 2 - .45, x))
            p.box((x, .43 - K._step(fr[i][0]), -.3), (1.08, .54, 1.0), STONE_L, ch=.06, m=fr[i][0], keep=cur_lod() < 2)
            p.box((x, 2.5 - K._step(fr[i][0]), -.3), (1.06, .22, 1.03), STONE_L, m=fr[i][0], keep=cur_lod() < 2)
    K.moulding(p, ol, h - .36, scale=1.0, seed=9, skip=gone)
    K.water_ring(m, ol, 3.92, spacing=.26, waves=(FRONT,), amp=.06, skip=gone)
    if cur_lod() == 2:                                 # end of the band at the fallen corner
        p.box((8.24, 4.18, -5.12), (.23, 1.0, .235), STONE_L, keep=True)
    # hipped roof up to the belfry
    ex, ez, y0, y1, tx, tz = hx + .32, hz + .32, h - .02, 7.55, 2.2, 1.0
    A, Bq, C, D = (-ex, y0, ez), (ex, y0, ez), (ex, y0, -ez), (-ex, y0, -ez)
    a, b, c, d = (-tx, y1, tz), (tx, y1, tz), (tx, y1, -tz), (-tx, y1, -tz)
    fallen = lambda u, v: u + .55 * v < .42 + .06 * math.sin(v * 9)        # back slope, right corner
    fallen_r = lambda u, v: u - .5 * v > .42 + .08 * math.sin(v * 9)
    K.sheet_roof(p, A, Bq, b, a, 6, 14, seed=1, skip=lambda u, v: (u - .73) ** 2 + (v - .55) ** 2 * .3 < .004)
    K.sheet_roof(p, Bq, C, c, b, 6, 10, seed=2, skip=fallen_r)
    K.sheet_roof(p, C, D, d, c, 6, 14, seed=3, skip=fallen)
    K.sheet_roof(p, D, A, a, d, 6, 10, seed=5)
    if cur_lod() < 2:                                  # bronze lath over the middle joint of the left slope
        p.beam((-8.4, 5.041, 0), (-2.25, 7.619, 0), .12, .1, BRONZE)
    for q, t in ((A, a), (Bq, b), (D, d)):
        p.beam(Vector(q) + Vector((0, .135, 0)), Vector(t) + Vector((0, .15, 0)), .26, .18, BRONZE, keep=True)
    if cur_lod() < 2:
        for x in (7.6, 6.2, 4.8, 3.4):
            t = min(1, (8.3 - x) / 6)
            p.beam((x, h - .1, -hz), (x * .3 + 1.2, h + 2.3 * t, -1.2 - (1 - t) * 3.2), .16, .2, WOOD)
        p.beam((hx, h - .1, -hz), (tx, y1 - .15, -tz), .22, .26, WOOD)
        for z in (-1.4, .2):
            p.beam((hx, h - .1, z), (tx, y1 - .2, z * .3), .16, .2, WOOD)
    # belfry
    bx, bz = tx + .15, tz + .25
    if cur_lod():
        p.box((0, y1 + .05, 0), (2 * bx, .3, 2 * bz), STONE_L, keep=True)
    else:                                              # open well: the bell comes up through base and crown
        hollow(p, [ring8(a, y1 + y, b) for a, y, b in ((bx, -.1, bz), (bx, .15, bz), (bx - .05, .2, bz - .05))] + [ring8(.64, y1 + y) for y in (.2, -.1)], STONE_L)
    for x in (-1.0, 1.0):
        for z in (-.72, .72):
            p.box((x, y1 + .5, z), (.3, .7, .3), BRONZE_D, keep=True)
    lid = trs((0, y1 + .82, 0))
    if cur_lod():
        p.loft([[(x * s, y, z * s) for x, z in outline_rect(1.45, 1.1, .35)] for s, y in ((1, 0), (1, .16), (.55, .62), (.2, .7))], BRONZE, lid, keep=True)
    else:
        hollow(p, [ring8(1.45, 0, 1.1), ring8(1.45, .16, 1.1), ring8(.82, .56), ring8(.76, .7), ring8(.64, .7), ring8(.64, 0)], BRONZE, lid)
    rv = m.reveal((0, y1 + .2, 0))
    rv.rod((0, y1 - 1.7, 0), (0, y1 + 1.0, 0), .09, BRONZE_D, 6)
    rv.lathe([(.5, 0), (.56, .08), (.4, .22), (.34, .55), (.18, .72), (0, .76)], BRONZE, (0, y1 - .9, 0), 12)
    rv.lathe([(.16, -.12), (.16, .02), (0, .05)], "glow_amber", (0, y1 - .95, 0), 8, keep=True)
    K.sun_sign(rv, trs((0, y1 + 1.0, 0)), .42, waves=False, glow=rv)
    # floor, stalls, scales
    K.floor_slabs(p, -hx + .1, hx - .1, -hz + .1, hz - .1, .24, 2.0, seed=5)
    for x, z, r in ((-4.6, 1.2, 0), (-4.6, -1.8, 0), (3.6, 1.4, 90)):
        M = trs((x, .24, z), (0, r, 0))
        p.box((0, .42, 0), (2.4, .84, .8), STONE, ch=.05, m=M)
        p.box((0, .93, 0), (2.8, .16, 1.15), STONE_L, ch=.04, m=M)
        if cur_lod() == 0:
            for k in range(3):
                p.lathe([(.12, 0), (.2, .16), (.17, .3), (.1, .34)], (BRONZE, K.PATINA, "tile_red")[k], (-.8 + k * .7, 1.01, .1), 7, m=M)
    p.lathe([(1.25, 0), (1.25, .25), (1.0, .3), (1.0, .6), (.35, .7)], STONE_L, (0, .24, 0), 8, keep=True)
    p.lathe([(.3, .6), (.22, 1.6), (.3, 1.9)], BRONZE_D, (0, .24, 0), 8, keep=True)
    p.beam((-1.0, 2.2, 0), (1.0, 2.05, 0), .1, .14, BRONZE)
    for s, y in ((-1, 2.2), (1, 2.05)):
        K.chain(p, [(s * .95, y, 0), (s * .95, y - .83, 0)], .025)
        p.lathe([(0, 0), (.34, .1), (.3, .12), (0, .03)], BRONZE, (s * .95, y - .85, 0), 9)
    K.rubble(p, (6.7, .18, -3.7), (1.2, 1.1), 16, .7, seed=8)
    K.sand_drift(p, (-6.6, .15, 3.4), (2.8, .5, 2.6), 3)
    K.crate(p, (-6.9, .24, -3.6), rot=15)
    K.barrel(p, (-5.9, .24, -3.9))
    K.roots(p, fr[BACK][0], 1.6, 4.9, 4.5, .17, 4, 4, z=.14, spread=.8)
    K.roots(p, fr[LEFT][0], -1.7, 4.9, 4.6, .15, 3, 10, z=.14, spread=.5)
    K.vines(p, fr[FRONT][0], 2.6, 7.6, 4.85, 2.4, .8, .3, 3, leaf=.34)
    K.vines(p, fr[LEFT][0], .6, 4.6, 4.85, 3.0, .9, .3, 4, leaf=.34)
    K.broad_plant(p, (5.4, .24, -2.6), 1.0, seed=3)
    m.col_box((0, -1.4, 0), (17.0, 3.2, 11.0))
    cs = [m.col() for _ in range(4)]
    for i, (f, w) in enumerate(edges_of(ol)):
        cen = xs if i in (FRONT, BACK) else zs
        for x in [cen[0] - 1.6] + [q + 1.6 for q in cen]:
            hh = 1.2 if gone(i, x) else h
            p0 = max(-w / 2 + .5, min(w / 2 - .5, x))
            m.col_box(f @ Vector((p0, hh / 2, -.35)), (1.0, hh, 1.0), into=cs[i])
        if i in (FRONT, LEFT):
            cs[i].add(K.geo_box(), STONE, f @ trs((0, 4.2, -.35), (0, 0, 0), (w, 1.4, .7)))
    m.col().add(K.geo_loft([[(x, y0, z) for x, z in outline_rect(ex, ez)], [(x, y1, z) for x, z in outline_rect(tx, tz)]]), STONE)
    c = m.col()
    for x, z, a_, b_ in ((-4.6, 1.2, 2.8, 1.2), (-4.6, -1.8, 2.8, 1.2), (3.6, 1.4, 1.2, 2.8), (0, 0, 2.1, 2.1)):
        m.col_box((x, .7, z), (a_, 1.0, b_), into=c)


def shifted(dx=0.0, dy=0.0, dz=0.0):
    d = Vector((dx, dy, dz))
    return lambda v: v + d


def box_outline(x0, x1, z0, z1):
    return [(x0, z1), (x1, z1), (x1, z0), (x0, z0)]


@model("Harbor_House_B", size=(10, 7), height=10, bury=4.8, reveal=("turn", 82), budget=13500,
       interior=[(1.55, 1.75, 0, 4.7, 3.0, 4.6), (-3.0, 1.6, -.2, 2.4, 2.8, 3.6)])
def house_b(m):
    """Merchant's house: tall block with a stepped gable, lower wing with a roof terrace; the hoist jib swings out."""
    p, h, hw = m.main, 6.3, 3.4
    main, wing = box_outline(-1.4, 4.5, -3.0, 3.0), box_outline(-4.55, -1.3, -2.65, 2.3)
    K.foundation(p, main, .14, seed=6)
    K.foundation(p, wing, .13, seed=7)
    entry_step(m, 2.95, 2.4, x=.1, d=.62)
    cx = 1.55
    door, w0 = Opening(-1.45, .14, 1.7, 2.8, .6), Opening(1.45, 1.3, 1.1, 1.4, .35)
    load, up = Opening(0, 4.0, 1.4, 2.1, .45), [Opening(x, 4.35, .75, 1.35, .25) for x in (-1.85, 1.85)]
    inner = Opening(.2, .14, 1.6, 2.75, .5)
    top_b = lambda x: 9 if x > -1.2 else 4.3 + (x + 2.95) * .7
    with notch(p, box_room(-1.56, -.84, 4.4, 5.76, 2.92, 3.4), largest=1.8):
        fr = K.walls(p, main, 0, h, {FRONT: [door, w0, load] + up, LEFT: [open_sill(inner)], RIGHT: [Opening(-.9, 1.3, 1, 1.4, .3), Opening(1.0, 4.3, .8, 1.35, .25)],
                                     BACK: [Opening(.6, 1.35, 1, 1.35, .3), Opening(.6, 4.35, .8, 1.35, .25)]}, {BACK: top_b}, .55, seed=36, back_color="plaster")
    F, R, Bk, L = (f[0] for f in fr)
    with notch(p, box_room(-1.56, -.84, 4.4, 5.76, 2.92, 3.4), largest=1.8):    # niche for the lamp of the folded jib
        K.quoins(p, main, -.06, h + .012, seed=8, proud=.106, tops=[9, 9, 4.6, 9])
    K.gate_frame(p, F, door, .42, .16, .75, seed=3)
    with notch(p, box_room(.51, .73, 3.72, 4.3, 3.12, 3.5)):       # socket of the jib in the sill
        K.gate_frame(p, F, load, .34, .12, .5, seed=4)
    K.gate_frame(p, L, inner, .3, .06, .62, seed=5, sill=False)
    K.window(p, F, w0, dark=False, seed=6)
    for w in up:
        K.window(p, F, w, dark=True, bars=1, seed=int(w.x * 5))
    K.window(p, R, Opening(-.9, 1.3, 1, 1.4, .3), dark=False, seed=1)
    K.window(p, R, Opening(1.0, 4.3, .8, 1.35, .25), seed=2)
    K.window(p, Bk, Opening(.6, 1.35, 1, 1.35, .3), dark=False, seed=3)
    K.window(p, Bk, Opening(.6, 4.35, .8, 1.35, .25), seed=4)
    # loading door: one plank leaf left
    p.box((-.32, 5.0, -.32), (.6, 2.0, .1), WOOD, m=F, keep=cur_lod() < 2)
    p.box((0, 5.0, -.5), (1.5, 2.2, .06), "dark", m=F, keep=True)
    # stepped gable
    n, st = 5, .68
    half = lambda y: 2.95 * (1 - max(0, int((y - h + .02) / st)) / (n + .1))
    eye = Opening(0, h + .75, .9, .9, .3)
    K.masonry(p, F, -2.95, 2.95, h, h + n * st, .55, [eye], None, course=st, block=1.0, seed=33, clip=lambda a, b: (-half(a), half(a)))
    K.gate_frame(p, F, eye, .24, .12, .4, seed=8, sill=False)
    p.prism(eye.outline(.05), -.45, -.38, "dark", F, keep=True)
    for k in range(n):
        y, a, b = h + (k + 1) * st, half(h + k * st + .1), half(h + (k + 1) * st + .1) if k < n - 1 else 0
        for s in ((-1, 1) if b else (0,)):
            c, w = (s * (a + b) / 2, a - b + .22) if s else (0, 2 * a + .22)
            p.box((c, y + .06, -.155), (w, .16, .55), STONE_L, ch=.04, m=F, keep=cur_lod() < 2)
    K.sun_sign(p, F @ trs((0, h + n * st - .12, -.27), size=(.5, .5, .5)), .55, waves=False)
    K.gable_wall(p, Bk, 5.9, h, 3.1, .5, seed=5, skip=lambda x, y: x < -.4 - (y - h) * .2)
    with p.warp(shifted(cx, 0, -.35)):
        K.gable_roof(p, 2.95, 2.65, h + .03, 3.05, .28, "z", 7, 7, skip_front=lambda u, v: u + .2 * v > .74 + .05 * math.sin(v * 9), skip_back=lambda u, v: (u - .3) ** 2 + (v - .3) ** 2 < .014, seed=12)
    K.moulding(p, main, 3.42, scale=.75, seed=11, skip=lambda i, x: i == LEFT)
    K.water_ring(m, main, 2.58, spacing=.27, waves=(RIGHT,), amp=.07, skip=lambda i, x: i == LEFT or (i == FRONT and (abs(x + 1.45) < 1.5 or abs(x - 1.45) < .95)) or
                 (i == RIGHT and abs(x + .9) < .85) or (i == BACK and abs(x - .6) < .85))
    # wing with terrace
    we = edges_of(wing)
    top_w = lambda x: 9 if x > -1.0 else 2.2 + (x + 2.4) * .5
    for i in (FRONT, BACK, LEFT):
        f, w = we[i]
        os_ = {FRONT: [Opening(0, 1.25, 1.25, 1.45, .35)], BACK: [], LEFT: [Opening(-.8, 1.3, .9, 1.35, .3)]}[i]
        K.masonry(p, f, -w / 2, w / 2, 0, hw, .5, os_, top_w if i == LEFT else None, seed=40 + i, back_color="plaster")
        for o in os_:
            K.window(p, f, o, dark=False, seed=20 + i)
    K.quoins(p, wing, -.06, hw - (.12 if cur_lod() == 2 else 0), h=.65, seed=9, tops=[9, 0, 9, 9])
    K.moulding(p, wing, hw - .3, scale=.8, seed=12, skip=lambda i, x: i == RIGHT or (i == LEFT and x < -.9))
    WF, WL, WB = we[FRONT][0], we[LEFT][0], we[BACK][0]
    K.floor_slabs(p, -4.2, -1.4, -2.3, 2.0, hw + .02, 1.3, .3, seed=8, cut=lambda x, z: x < -3.2 and z < -.6)
    for x in (-4.35, -3.55, -2.75, -1.95):                 # balusters of the terrace
        p.box((x, hw + .43, 2.05), (.26, .84, .26), STONE_L, keep=cur_lod() < 2 or x in (-4.35, -1.95))
    p.box((-3.1, hw + .92, 2.05), (2.9, .16, .4), STONE_L, ch=.04, keep=True)
    for z in (1.2, .4):
        p.box((-4.3, hw + .43, z), (.26, .84, .26), STONE_L, keep=cur_lod() < 2 or z < 1)
    p.box((-4.3, hw + .914, 1.1), (.4, .16, 1.9), STONE_L, ch=.04, keep=True)
    for z in (-1.4, 0, 1.2) if cur_lod() < 2 else ():
        p.beam((-4.2, hw - .4, z), (-1.4, hw - .4, z), .18, .22, WOOD_D)
    # hoist jib = moving part, folded along the front wall
    y = 6.02
    rv = m.reveal((.62, 0, 3.24))
    rv.rod((.62, 3.75, 3.24), (.62, 6.5, 3.24), .09, BRONZE, 8)
    rv.beam((.55, y + .2, 3.24), (-1.55 + .2, y + .2, 3.24), .15, .2, BRONZE_D)
    rv.beam((.62, y - 1.1, 3.24), (-.85, y + .12, 3.24), .1, .13, BRONZE)
    rv.torus((-1.2, y - .02, 3.24), (0, 0, 1), .17, .05, BRONZE, 10, 4)
    K.chain(rv, [(-1.2, y - .15, 3.24), (-1.2, y - .75, 3.24)], .028)
    lantern(rv, (-1.2, y - 1.32, 3.24), .38, rv)
    for yy in (4.12, 6.4):                            # eyes the post turns in
        p.box((-.93, yy, .05), (.24, .13, .2), BRONZE_D, m=F)
        if cur_lod() == 0:
            p.lathe([(.17, -.05), (.17, .05), (.105, .05), (.105, -.05)], BRONZE_D, (-.93, yy, .24), 10, closed=True, m=F)
    # rooms
    K.floor_slabs(p, -.9, 4.0, -2.5, 2.95, .16, 1.3, seed=6)
    K.floor_slabs(p, -4.1, -1.47, -2.2, 1.8, .15, 1.3, seed=7)
    p.box((1.55, 3.45, 0), (4.9, .16, 5.0), WOOD_D, keep=True)
    for z in (-1.6, 0, 1.6) if cur_lod() < 2 else ():
        p.beam((-.9, 3.28, z), (4.0, 3.28, z), .2, .22, WOOD)
    p.box((3.4, .75, -1.6), (.9, .1, 1.7), WOOD)
    for z in (-2.3, -.9):
        p.box((3.4, .44, z), (.8, .56, .1), WOOD_D)
    K.barrel(p, (-3.7, .15, -1.7))
    K.crate(p, (-2.5, .15, -1.7), (.8, .7, .8), 8)
    K.rubble(p, (3.2, .15, 1.6), (.8, .8), 6, .45, seed=11)
    # overgrowth
    K.roots(p, Bk, -2.0, 4.8, 4.5, .16, 4, 13, z=.09, spread=.9)
    K.vines(p, WF, -1.5, .4, hw + .2, 2.2, 1.2, .3, 17)
    K.vines(p, WL, -.55, 2.1, hw + .1, 3.0, 1.2, .3, 18)
    K.vines(p, R, -.2, 2.8, 6.0, 2.8, 1.0, .17, 16, leaf=.32)
    K.broad_plant(p, (-2.2, hw - .02, .5), .8, seed=2)
    m.col_walls(main, 0, h, .55, {FRONT: [door], LEFT: [inner]})
    c = m.col()
    for i in (FRONT, BACK, LEFT):
        f, w = we[i]
        c.add(K.geo_box(), STONE, f @ trs((0, hw / 2, -.25), (0, 0, 0), (w, hw, .5)))
    m.col_box((-3.0, hw - .1, -.15), (2.9, .3, 4.6), into=c)
    c = m.col()
    m.col_box((1.55, -1.45, 0), (5.9, 3.2, 6.0), into=c)
    m.col_box((-2.95, -1.45, -.15), (3.2, 3.2, 4.9), into=c)
    m.col_box((.1, -1.45, 3.25), (2.4, 3.2, .62), into=c)
    c = m.col()
    m.col_box((1.55, 3.45, 0), (4.9, .2, 5.0), into=c)
    for s in (1, -1):
        c.add(K.geo_prism([(0, 0), (3.25, -3.4), (3.25, -3.65), (0, -.3)], -2.95, 2.95), STONE, K.frame((1.55, h + 3.2, 0), (s, 0, 0), (0, 1, 0), (0, 0, s)))


@model("Harbor_Quay", size=(14, 4), height=3, bury=1.5, site=False, budget=9000)
def quay(m):
    """Quay segment: tiles along x at +-7, top at 2.4 m, sunken steps, bollards and mooring rings on three levels."""
    p, t = m.main, 2.4
    ol = box_outline(-7, 7, -1.75, 1.75)
    K.foundation(p, ol, 0, grow=0, seed=9)
    n0, n1 = -5.4, -1.8                                    # niche of the steps
    F = wall_frame((0, 0, 1.75), (0, 0, 1))
    B = wall_frame((0, 0, -1.75), (0, 0, -1))
    for a, b, tp in ((-7, n0, None), (n1, 7, (lambda x: t + 1 if x < 5.6 else 1.75))):
        K.masonry(p, F, a, b, 0, t - .3, 1.1, (), tp, course=.7, block=1.6, back=None, seed=int(a * 10), proud=.07, chamfer=.07)
    N = wall_frame((0, 0, .65), (0, 0, 1))
    K.masonry(p, N, n0, n1, 0, t - .3, .6, course=.7, block=1.4, back=None, seed=5, color=K.STONE_D, alt=STONE)
    K.masonry(p, B, -7, 7, 0, t - .3, .6, course=.7, block=1.6, back=None, seed=6, proud=.07, chamfer=.07)
    for x, s in ((-7, -1), (7, 1)):
        E = wall_frame((x, 0, 0), (s, 0, 0))
        p.box((0, (t - .315) / 2 - .05, -.04), (3.36, t - .215, .08), STONE_D, m=E, keep=True)
    # steps run down along the wall
    K.stairs(p, K.frame((n0 + .02, 0, 1.2), (0, 0, 1), (0, 1, 0), (-1, 0, 0)), 1.1, t - .02, n1 - n0 - .3, .24)
    # coping of big slabs
    e = .008 if cur_lod() else 0                       # the coarse slabs end behind the walls below them
    K.floor_slabs(p, -7 + e, 7 - e, -1.75, .65, t, 1.7, .32, seed=6)
    K.floor_slabs(p, -7 + e, n0 - e, .65, 1.85, t + .04, 1.7, .36, seed=7)
    K.floor_slabs(p, n1 + e, 5.7, .65, 1.85, t + .04, 1.7, .36, seed=8)
    p.box((0, t - .45, -.55), (13.88, .5, 2.2), STONE_D, keep=True)
    p.box((-6.2, t - .46, .88), (1.43, .5, 1.54), STONE_D, keep=True)
    p.box((1.95, t - .46, .88), (7.4, .5, 1.54), STONE_D, keep=True)
    K.moulding(p, box_outline(-6.8, 6.8, -1.75, 1.75), .02, scale=.8, seed=13, skip=lambda i, x: i != FRONT or n0 - .1 < x < n1 + .1)
    K.water_lines(m, F, n1 + .1, 6.98, .98, .02, .3, .07, 1.7, .1, skip=lambda x: x > 5.4)
    K.water_lines(m, F, -6.98, n0 - .1, .98, .02, .3)
    for x in (-6.3, -.4, 4.6):
        K.bollard(p, (x, t + .02, 1.15), .78, .27)
    K.bollard(p, (5.0, t, -1.1), .7, .24)
    for x, y in ((.8, .72), (3.4, .72), (2.1, 1.95), (-6.2, .72), (.2, 1.95)):
        K.mooring_ring(p, F @ trs((0, 0, .1)), x, y, .72)
    K.chain(p, [(-.4, t + .5, 1.45 if cur_lod() == 0 else 1.38), (-.22, t + .1, 1.9), (-.14, 1.2, 1.99), (-.05, .1, 2.05)], .04)
    K.crate(p, (2.3, t, -.9), (.8, .52, .7), 14)
    K.rubble(p, (6.4, t - .5, 1.2), (.6, .5), 6, .4, seed=4, sediment=False)
    K.moss_edge(p, F, -1.6, 5.4, t + .05, 0, .55, .5, seed=2)
    K.moss_edge(p, B, -6.8, 6.8, t + .02, 0, .5, .5, seed=3)
    K.roots(p, B, 2.4, t, 2.3, .13, 4, 5, z=.08, spread=1.4)
    K.vines(p, F, 3.6, 5.4, t + .04, 1.7, 1.0, .21, 6)
    K.vines(p, B, -5.5, -2, t + .04, 2.0, 1.0, .12, 7)
    m.col_box((0, (t - 3) / 2, -.55), (14, t + 3, 2.4))
    m.col_box(((-7 + n0) / 2, (t - 3) / 2, 1.2), (n0 + 7, t + 3, 1.1))
    m.col_box(((7 + n1) / 2, (t - 3) / 2, 1.2), (7 - n1, t + 3, 1.1))
    K.stair_collider(m, K.frame((n0 + .02, 0, 1.2), (0, 0, 1), (0, 1, 0), (-1, 0, 0)), 1.1, t, n1 - n0 - .3, 2.0)


@model("Harbor_Crane", size=(6, 6), height=13, bury=5.6, reveal=("turn", 165), budget=12000, interior=[(0, 2.2, 0, 2.9, 4.0, 2.9)])
def crane(m):
    """Harbour crane with treadwheels: the whole head slews on its stone drum."""
    p, r, h = m.main, 2.6, 4.7
    ol = outline_rect(r, r, r * .586)
    door = Opening(0, .16, 1.6, 2.7, .55)
    lean = K.taper(.03)
    K.foundation(p, ol, .16, grow=.24, seed=10)
    with p.warp(lean):
        fr = K.walls(p, ol, 0, h, {0: [open_sill(door)], 2: [Opening(0, 1.7, .6, 1.3, .2)], 5: [Opening(0, 1.7, .6, 1.3, .2)]}, None, .55, seed=50, course=.66, block=1.1,
                     back_color="plaster")
        K.gate_frame(p, fr[0][0], door, .34, .16, .7, seed=1)
        for i in (2, 5):
            K.window(p, fr[i][0] @ trs((0, 0, -.009)), Opening(0, 1.7, .6, 1.3, .2), dark=False, bars=1, frame_band=.2, seed=i)
        K.moulding(p, ol, .16, scale=.8, seed=1, skip=lambda i, x: i == 0)
        K.moulding(p, ol, h - .5, scale=1.3, seed=2)
        K.mooring_ring(p, fr[1][0], 0, 2.0, .9)
        K.mooring_ring(p, fr[6][0], 0, 2.0, .9)
        K.vines(p, fr[7][0], -1, 1, 4.2, 3.0, 1.2, .3, 6)
        K.vines(p, fr[3][0], -.9, .9, 4.2, 2.2, 1.2, .3, 8)
        K.roots(p, fr[4][0], 0, 4.7, 4.4, .15, 4, 5, z=.11, spread=.9)
    K.water_ring(m, ol, 3.28, warp=lean, waves=(1, 7), spacing=.27, amp=.07)
    p.plate(outline_rect(2.78, 2.78, 1.6), h, h + .24, STONE_L, .05, keep=True)
    p.lathe([(1.95, 0), (1.95, .12), (1.7, .12)], BRONZE_D, (0, h + .24, 0), 20, keep=True)
    if cur_lod() == 0:
        for k in range(16):
            a = math.radians(k * 22.5)
            p.box((1.83 * math.sin(a), h + .4, 1.83 * math.cos(a)), (.16, .1, .16), BRONZE, (0, k * 22.5, 0))
            p.box((1.67 * math.sin(a), h + .372, 1.67 * math.cos(a)), (.12, .05, .2), BRONZE_D, (0, k * 22.5, 0))       # pads that carry the turntable
    for x, z in ((-2.25, 1.0), (-2.25, -1.0), (2.25, -1.0)):
        p.box((x, h + .62, z), (.3, .8, .3), STONE_L, ch=.04, keep=True)
    p.box((-2.25, h + 1.08, 0), (.4, .16, 2.5), STONE_L, ch=.04)
    K.floor_slabs(p, -2.0, 2.0, -2.0, 2.4, .17, 1.3, seed=2, cut=lambda x, z: abs(x) + abs(z) > 3.1)
    p.rod((0, .1, 0), (0, h, 0), .2, WOOD, 8, keep=cur_lod() < 2)
    K.barrel(p, (-1.2, .17, -1.0), .32, .8)
    # ---- head
    y = h + .4
    rv = m.reveal((0, y, 0))
    W, D = WOOD, WOOD_D
    rv.lathe([(1.72, 0), (1.72, .16), (0, .16)], BRONZE, (0, y, 0), 16)
    for s in (-1, 1):
        x = s * .62
        rv.beam((x, y + .28, -1.75), (x, y + .28, 1.55), .24, .26, D)
        rv.beam((x, y + .3, 1.2), (x, y + 3.6, -.35), .2, .24, W)
        rv.beam((x, y + .3, -1.5), (x, y + 3.6, -.35), .19, .24, W)
        rv.beam((x, y + 1.9, -.95), (x, y + 1.9, .45), .14, .18, D)
    rv.beam((-.8, y + 3.6, -.35), (.8, y + 3.6, -.35), .26, .26, BRONZE_D)
    rv.rod((-1.75, y + 1.95, -.35), (1.75, y + 1.95, -.35), .13, BRONZE, 8)
    rv.lathe([(.3, -.5), (.3, .5)], W, (0, y + 1.95, -.35), 10, axis=(1, 0, 0))
    for s in (-1, 1):                                      # treadwheels
        for x in (s * 1.02, s * 1.56):
            rv.lathe([(1.36, -.05), (1.52, -.05), (1.52, .05), (1.36, .05)], W, (x, y + 1.95, -.35), 16, closed=True, axis=(1, 0, 0))
            for k in range(3):
                a = math.radians(k * 60 + 15)
                d = Vector((0, math.sin(a) * 1.4, math.cos(a) * 1.4))
                c = Vector((x, y + 1.95, -.35))
                rv.beam(c - d, c + d, .09, .12, D, up=(1, 0, 0))
        for k in range(16):
            if s > 0 and k in (3, 4, 9):
                continue
            a = math.radians(k * 22.5)
            rv.beam((s * 1.02, y + 1.95 + math.sin(a) * 1.41, -.35 + math.cos(a) * 1.41), (s * 1.56, y + 1.95 + math.sin(a) * 1.41, -.35 + math.cos(a) * 1.41),
                    .3, .05, K.WOOD_P, up=(0, math.sin(a), math.cos(a)))
    foot, tip = Vector((0, y + .45, 1.25)), Vector((0, 12.75, -2.62))
    for s in (-1, 1):                                      # boom of two spars
        rv.beam(foot + Vector((s * .5, 0, 0)), tip + Vector((s * .13, 0, 0)), .17, .24, W)
    for k in range(1, 6):
        c = foot.lerp(tip, k / 6)
        w = .5 - .37 * k / 6
        rv.beam(c - Vector((w, 0, 0)), c + Vector((w, 0, 0)), .12, .12, D)
    rv.lathe([(.3, -.1), (.22, 0), (.3, .1)], BRONZE, tip + Vector((0, .02, -.02)), 12, axis=(1, 0, 0))
    rv.rod(tip - Vector((.3, 0, 0)), tip + Vector((.3, 0, 0)), .07, BRONZE_D, 6)
    rv.rod(tip, (0, y + 3.7, -.35), .035, BRONZE_D, 4)
    rv.rod((0, y + 3.64, -.27), (0, y + .4, 1.45), .035, BRONZE_D, 4)
    end = tip + Vector((0, -.3, -.24))
    K.chain(rv, [end, (end.x, 8.0, end.z)], .035, link=.34)
    rv.rod(tip + Vector((0, .02, -.245)), end - Vector((0, .1, 0)), .022, BRONZE_D, 4)          # rope off the sheave
    rv.torus((0, 7.8, end.z), (1, 0, 0), .2, .05, BRONZE, 8, 4)
    rv.rod((0, 7.38, end.z), (0, 7.63, end.z), .05, BRONZE_D, 6)
    rv.add(K.geo_chamfer_box((.62, .5, .62), .06), STONE_L, trs((0, 7.18, end.z + .02), (0, 20, 0)))
    rv.box((0, 7.18, end.z + .02), (.68, .1, .68), BRONZE_D, (0, 20, 0))
    lantern(rv, (0, y + 2.85, .62), .3, rv)
    rv.beam((0, y + 3.6, -.3), (0, y + 3.52, .66), .08, .1, BRONZE_D)          # arm the lamp hangs on
    rv.rod((0, y + 3.5, .62), (0, y + 3.28, .62), .02, BRONZE_D, 4)
    m.col_walls(ol, 0, h, .55, {0: [door]})
    m.col().add(K.geo_lathe([(2.95, h), (2.95, h + .26)], 8), STONE, trs((0, 0, 0), (0, 22.5, 0)))
    c = m.col()
    m.col_box((0, -1.45, 0), (5.3, 3.2, 5.3), into=c)
    m.col_box((0, h + 2.2, -.3), (3.2, 3.6, 2.8), into=c)


# ------------------------------------------------------------------ ship
def hull_shape(u, v):
    """Point of the hull skin (front side): u = -1 stern .. 1 bow, v = 0 keel .. 1 gunwale."""
    b = 2.15 * ((1 - max(0.0, u) ** 2.6) ** .72 if u > 0 else 1 - .34 * abs(u) ** 2.4)
    keel = .75 + 2.6 * max(0.0, u) ** 5 + .35 * max(0.0, -u) ** 3
    rail = 3.55 + 1.35 * max(0.0, u) ** 2.2 + .95 * max(0.0, -u) ** 2
    return Vector((8.35 * u, keel + (rail - keel) * v, .06 + b * (1 - (1 - v) ** 2.3) ** .62))


def hull_point(u, v, s, off=0.0):
    e = 1e-3
    q = hull_shape(u, v)
    du, dv = hull_shape(min(1, u + e), v) - hull_shape(u - e, v), hull_shape(u, min(1, v + e)) - hull_shape(u, max(0, v - e))
    n = du.cross(dv)
    n = n.normalized() if n.length > 1e-12 else Vector((0, 0, 1))
    q = q + n * off
    return Vector((q.x, q.y, q.z * s))


@model("Harbor_ShipHull", size=(18, 6), height=6, bury=3.0, reveal=("rise", 3.2), budget=15000, sediment=.35, interior=[(-.6, 2.1, 0, 9.0, 1.7, 2.0)])
def ship_hull(m):
    """Stranded trader in its old stone dock cradle: clinker planks, open ribs amidships, a telescoping signal mast."""
    p, W, D = m.main, WOOD, WOOD_D
    slab = outline_rect(8.55, 2.6, .9)
    K.foundation(p, slab, .22, grow=.1, seed=11)
    K.floor_slabs(p, -8.2, 8.2, -2.4, 2.4, .3, 1.9, .14, seed=9, cut=lambda x, z: abs(x) + abs(z) > 9.6)
    for k, x in enumerate((-6.2, -3.4, -.6, 2.2, 4.8)):      # keel blocks and shores
        p.box((x, .585, 0), (1.0 if x == -.6 else .8, .67, 1.3), STONE_L, ch=.06, keep=cur_lod() < 2)
        for s in (-1, 1):
            top = 1.55 + (.3 if x > 4 else 0)
            z0, z1 = (1.35, 2.45) if x < 4 else (1.0, 2.2)
            p.prism([(z0, .22), (z1, .22), (z1, top * .62), (z1 - .3, top), (z0, .95)], x - .36, x + .36, STONE, K.frame((0, 0, 0), (0, 0, s), (0, 1, 0), (1, 0, 0)), .05,
                    tint=.95 + .02 * k, keep=True)
    tilt = K.lean(rx=5, pivot=(0, .5, 0))
    US = [-1 + 2 * i / 18 for i in range(19)] if cur_lod() == 0 else [-1 + 2 * i / 10 for i in range(11)] if cur_lod() == 1 else [-1, -.5, 0, .45, .8, 1]
    rows = 8 if cur_lod() == 0 else 4 if cur_lod() == 1 else 3
    r = K.rng("ship")

    def lost(u, v, s):
        if s > 0:
            return ((u - .22) / .3) ** 2 + ((v - .72) / .33) ** 2 < 1 + .25 * math.sin(u * 31 + v * 17)
        return ((u + .42) / .2) ** 2 + ((v - .95) / .4) ** 2 < 1 + .3 * math.sin(u * 27)
    with p.warp(tilt):
        strips = []
        for s in (1, -1):
            for i in range(rows):                          # clinker: every course is one closed strip, broken where the skin is lost
                tone = r.uniform(.9, 1.1)
                v0, v1, o, back, strip = i / rows, (i + 1) / rows, *((.075, -.07) if cur_lod() == 0 else (.03, -.05 if cur_lod() == 1 else -.045)), None
                for j in range(len(US) - 1):
                    u0, u1 = US[j], US[j + 1]
                    if j % 3 == 0:
                        tone = r.uniform(.95, 1.3)
                    sec = lambda u: [hull_point(u, v0, s, o), hull_point(u, v1, s, .015), hull_point(u, v1, s, back), hull_point(u, v0, s, back)]
                    if lost((u0 + u1) / 2, (v0 + v1) / 2, s):
                        strip = None
                        continue
                    if strip is None:
                        strip = (sec(u0), [(0, 1, 2, 3)], [D], [.9])
                        strips.append(strip)
                    a = len(strip[0]) - 4
                    strip[0].extend(sec(u1))
                    strip[1].extend((a + e, a + e + 4, a + (e + 1) % 4 + 4, a + (e + 1) % 4) for e in range(4))
                    strip[2].extend((D if i < 1 else K.WOOD_P if (i * 7 + j // 3) % 6 == 0 else W, D, D, D))
                    strip[3].extend((tone, .9, .9, tone))
            while strips:
                v, fs, cs, ts = strips.pop()
                a = len(v) - 4
                p.add((v, fs + [(a + 3, a + 2, a + 1, a)]), cs + [D], None, ts + [.9], None, True)
            if cur_lod() < 2:                              # ribs, standing free where the skin is gone
                for k in range(1, 15 if cur_lod() == 0 else 8):
                    u = -.94 + 1.76 * k / (15 if cur_lod() == 0 else 8)
                    vs = (.02, .22, .5, .78, 1.0) if cur_lod() == 0 else (.02, .22, .6, 1.0)
                    end = .8 if (s > 0 and k == 9) else 1.0
                    pts = [hull_point(u, v * end, s, -.17 if cur_lod() == 0 else -.21) for v in vs]
                    pts.append(pts[-1] + Vector((0, .28 * (1 + r.random()), .02 * s)))
                    p.sweep(pts, [(-.09, -.1), (.09, -.1), (.09, .1), (-.09, .1)], W, up=(0, 0, s), tint=r.uniform(.9, 1.1), keep=True)
            for a, b in ((-.985, -.68), (-.19, .02), (.44, .98)) if s > 0 else ((-.985, -.62), (-.19, .98)):      # gunwale
                p.sweep([hull_point(u, 1, s, 0) for u in [a] + [u for u in US if a + .04 < u < b - .04] + [b]], [(-.16, -.08), (.16, -.08), (.16, .1), (-.16, .1)], BRONZE_D if a < -.9 else D, keep=True)
            if cur_lod() == 0:                             # wale
                p.sweep([hull_point(-.98 + 1.9 * t / 14, .36, s, .1) for t in range(15)], [(-.08, -.09), (.08, -.09), (.08, .09), (-.08, .09)], D, keep=True)
        # keel, stem with figurehead, transom, rudder
        ks = [Vector((q.x, q.y - .1, 0)) for q in (hull_shape(u, 0) for u in (-1, -.5, 0, .5, .72, .86, .95, 1))]
        p.sweep(ks + [Vector((8.55, 4.4, 0)), Vector((8.6, 5.15, 0))], [(-.14, -.16), (.14, -.16), (.14, .16), (-.14, .16)], D, keep=True)
        K.sun_sign(p, trs((8.53, 5.25, 0), (0, 90, 0)), .46, waves=False)
        n = 4 if cur_lod() < 2 else 1
        K.shell_grid(p, n, 1, {(i, 0): True for i in range(n)}, lambda i, k, up: hull_point(-1, i / n, 1 if k else -1) + Vector((-.05 if up else 0, 0, 0)),
                     lambda i, k: W if i % 2 else D, D, {(i, 0): 1.0 for i in range(n)})
        p.box((-8.42, 2.0, 0), (.3, 2.3, .16), W, keep=cur_lod() < 2)
        p.box((-8.3, 3.2, 0), (.14, .3, 1.4), BRONZE_D)
        for v in (.35, .8):
            p.beam(hull_point(-1, v, 1) + Vector((-.05, 0, 0)), hull_point(-1, v, -1) + Vector((-.05, 0, 0)), .08, .16, BRONZE)
        # decks fore and aft, thwarts in the open hold
        for a, b, v, k in ((-.99, -.52, .8, 7), (.5, .9, .78, 6)):
            deep = -.1
            for j in range(k if cur_lod() < 2 else 1):
                kk = k if cur_lod() < 2 else 1
                u0, u1 = a + (b - a) * j / kk, a + (b - a) * (j + 1) / kk
                if cur_lod() < 2 and (j, k) in ((6, 7), (0, 6), (4, 7)):
                    continue
                A, Bq, C, E = hull_point(u0, v, 1, deep), hull_point(u1, v, 1, deep), hull_point(u1, v, -1, deep), hull_point(u0, v, -1, deep)
                p.sheet(A, Bq, C, E, K.WOOD_P if j % 2 else W, .05, None, r.uniform(.85, 1.05))
        for u in (-.28, .06, .4):
            p.beam(hull_point(u, .6, 1, -.04), hull_point(u, .6, -1, -.04), .3, .1, W)
        # fallen yard, over the rail and against the mast, with rags of the sail
        ya, yb = Vector((-5.2, 4.12, 1.62)), Vector((1.6, 3.085, -.346))
        p.rod(ya, yb, .12, W, 6, keep=True)
        across = Vector((.278, 0, .96))
        for n_, (x0, x1, d) in enumerate(((-3.55, -2.62, 1.5), (-1.95, -1.12, 1.0)) if cur_lod() < 2 else ()):
            n, k = 4, 3

            def rag(i, j, up):
                q, e = j / n, i / k
                w = ya.lerp(yb, (x0 + (x1 - x0) * q - ya.x) / (yb.x - ya.x))
                return w + Vector((.05 * math.sin(e * 7 + q * 4) * e, -d * e * (1 - .35 * (j % 2)), 0)) + across * (.07 * e * math.sin(e * 3 + q * 9) + (-.012 if up else .012))
            K.shell_grid(p, k, n, {(i, j): True for i in range(k) for j in range(n)}, rag, "cloth", "cloth", {(i, j): .9 + .05 * j for i in range(k) for j in range(n)})
        # cargo and silt in the hold
        K.sand_drift(p, (-1.8, .95, 0), (7.5, .55, 2.4), 3)
        K.sand_drift(p, (3.2, 1.0, .2), (4.0, .5, 2.0), 5)
        K.crate(p, (-3.4, 1.35, .3), (.8, .7, .8), 20)
        K.crate(p, (-2.3, 1.3, -.4), (.65, .6, .65), -12)
        for x, z, ax in ((1.0, .4, (1, 0, .3)), (1.9, -.4, (0, 1, 0))):
            K.barrel(p, (x, 1.45 if ax[0] else 1.05, z), .3, .8, ax)
        K.broad_plant(p, (3.4, 1.35, .3), .85, seed=5)
        K.broad_plant(p, (.2, 1.05, -.3), .6, 6, seed=6)
        for s, u, v in ((1, -.72, .62), (1, -.5, .62), (1, .74, .6), (-1, .3, .62), (-1, .65, .62)):
            q, q2 = hull_point(u, v, s, .1 if cur_lod() == 0 else .04), hull_point(u, v, s, 1.1)
            K.mooring_ring(p, wall_frame(q, (q2 - q)), 0, 0, .7)
        # the three water levels run along the skin
        if cur_lod() == 0:
            for s in (1, -1):
                for row in range(3):
                    n = 40
                    for k in range(n):
                        u0, u1 = -.93 + 1.72 * k / n, -.93 + 1.72 * (k + 1) / n
                        if any(lost(u, .5 + row * .09, s) for u in (u0, u1, (u0 + u1) / 2)) :
                            continue
                        v = lambda u: .47 + row * .085 + .012 * math.sin(u * 40)
                        q = [hull_point(u0, v(u0) - .016, s, .1), hull_point(u1, v(u1) - .016, s, .1), hull_point(u1, v(u1) + .016, s, .1), hull_point(u0, v(u0) + .016, s, .1)]
                        m.lines.add((q if s > 0 else [q[1], q[0], q[3], q[2]], [(0, 1, 2, 3)]), "glow_lines", solid=False, keep=True, line=row * .5)
        # weed and roots over the rail
        for s, u, ln in ((-1, .05, 2.2), (1, -.62, 1.9), (-1, -.78, 1.6)):
            rail = hull_shape(u, 1).y

            def bulge(x, y, s=s):
                w = min(1, max(-1, x / 8.35))
                y0, y1 = hull_shape(w, 0).y, hull_shape(w, 1).y
                return s * hull_shape(w, min(1, max(.02, (y - y0) / (y1 - y0)))).z
            at = [-1, None]

            def skin(q):                               # the straight curtain follows the curve of the hull, far away leaf by leaf
                if cur_lod() == 0:
                    return q + Vector((0, 0, bulge(q.x, q.y)))
                if len(p.verts) != at[0]:
                    at[:] = len(p.verts), q.copy()
                o = at[1]
                a, b = bulge(o.x, o.y), bulge(o.x, o.y - .5)
                return q + Vector((0, 0, a + max(-.45, min(.45, (a - b) * 2)) * (q.y - o.y)))
            with p.warp(skin):
                K.vines(p, wall_frame((u * 8.35, 0, 0), (0, 0, s)), -.9, .9, rail, ln, 1.1, .19, 27 + int(u * 10), leaf=.32)
    # snapped wooden mast: upright around the bronze one, a real socket
    socket = lambda a, b, y0, y1, inner: [(a, y0), (b, y1), (inner, y1), (inner, y0)] if cur_lod() == 0 else [(a, y0), (b, y1), (0, y1)]
    p.lathe(socket(.42, .36, .8, 3.36, .19), D, (-.6, 0, 0), 9, closed=cur_lod() == 0, keep=True)
    p.lathe(socket(.44, .44, 3.04, 3.3, .3), BRONZE, (-.6, 0, 0), 9, closed=cur_lod() == 0, keep=True)
    if cur_lod() == 0:
        for k in range(5):
            a = math.radians(k * 72 + 20)
            d = Vector((math.cos(a), 0, math.sin(a)))
            p.beam(Vector((-.6, 3.3, 0)) + d * .28, Vector((-.6, 3.65 + .3 * ((k * 37) % 5) / 4, 0)) + d * .28, .18, .05, W, up=d)
    rv = m.reveal((-.6, 1.2, 0))
    rv.rod((-.6, 1.3, 0), (-.6, 4.9, 0), .15, BRONZE, 9, .11)
    for y in (3.75, 4.35):
        rv.lathe([(.2, -.06), (.24, 0), (.2, .06)], BRONZE_D, (-.6, y, 0), 9)
    rv.beam((-1.45, 4.55, 0), (.25, 4.55, 0), .09, .09, BRONZE_D)
    for x in (-1.35, .15):
        lantern(rv, (x, 3.98, 0), .3, rv)
        rv.rod((x, 4.38, 0), (x, 4.53, 0), .02, BRONZE_D, 4)
    K.sun_sign(rv, trs((-.6, 5.3, 0)), .5, waves=False, glow=rv)
    for x, z in ((8.1, -1.4), (-7.9, 2.0)):
        K.bollard(p, (x, .28, z), .75, .24)
    K.rubble(p, (-7.6, .25, -1.7), (.7, .6), 6, .45, seed=13)
    m.col_box((0, -1.4, 0), (17.0, 3.3, 5.1))
    for s in (1, -1):
        m.col_box((-1.2, 2.3, s * 1.75), (13.2, 2.8, .5), (0, 0, 0))
    m.col_box((-7.9, 2.6, 0), (.5, 3.4, 3.2))
    m.col_box((-1.0, .85, 0), (13.6, .5, 3.2))
    c = m.col()
    for s in (1, -1):
        m.col_box((6.6, 3.0, s * .95), (3.4, 3.0, .4), (0, s * 28, 0), into=c)
    m.col_box((-.6, 2.4, 0), (.8, 2.4, .8))


@model("Harbor_Gate", size=(12, 4), height=10, bury=4.6, reveal=("rise", 4.1), budget=15000, interior=[(0, 2.3, 0, 3.3, 4.2, 3.4)])
def gate(m):
    """Town gate: two battered towers, stepped passage, bronze portcullis whose sun crest climbs over the battlements."""
    p, tx, th, wh = m.main, 4.15, 8.0, 7.2
    K.foundation(p, outline_rect(5.6, 1.72), .12, grow=.16, seed=12)
    clear, cut = Opening(0, .14, 3.4, 4.6, 1.2), Opening(0, 0, 3.84, 4.96, 1.3)
    for z, n in ((1.32, (0, 0, 1)), (-1.32, (0, 0, -1))):
        f = wall_frame((0, 0, z), n)
        K.masonry(p, f, -2.7, 2.7, 0, wh, 1.09, [cut], course=.72, block=1.4, back=None, seed=60 + int(z))
        with p.warp(joints(p)):
            K.gate_frame(p, f, clear, .48, .2, .85, rings=2, seed=int(z * 3) + 1)
        K.wave_emblem(m, f, 0, 5.62, 2.3, .4)
        K.moulding(p, box_outline(-2.7, 2.7, -1.32, 1.32), wh - .5, scale=.9, seed=3, skip=lambda i, x: i in (RIGHT, LEFT)) if z > 0 else None
        for x in (-2.15, -.78, .78, 2.15):                 # battlements
            if (z > 0 and x == 2.15) or (z < 0 and x == -.78):
                continue
            p.box((x, wh + .5, -.28), (.82, .95, .5), STONE if x > 0 else STONE_L, ch=.06, m=f, keep=True)
    for s in (-1, 1):
        p.box((0, wh - .05, s * .77), (5.4, .2, 1.05), STONE_L, keep=True)      # between the two halves runs the slot of the portcullis
    # towers
    for s, top in ((1, None), (-1, lambda x: 6.2 + .5 * math.sin(x * 3) + x * .75)):
        ol = [(x + s * tx, z) for x, z in outline_rect(1.5, 1.72, 0)]
        with p.warp(K.taper(.028, 0, s * tx, 0)):
            ins = LEFT if s > 0 else RIGHT
            win = {FRONT: [Opening(0, 5.3, .6, 1.3, .2)], BACK: [Opening(0, 3.4, .6, 1.3, .2)], (RIGHT if s > 0 else LEFT): [Opening(0, 4.4, .6, 1.3, .2)]}
            fr = K.walls(p, ol, 0, th, win, None if top is None else {i: top for i in range(4)}, .5, seed=70 + s, course=.72, block=1.25, back_color=STONE_DEEP)
            K.quoins(p, ol, -.06, th, (.85, .5), .72, seed=14 + s, tops=None if top is None else [5.4, 6.6, 7.0, 5.0])
            for i, os_ in win.items():
                K.window(p, fr[i][0] @ trs((0, 0, -.007)), os_[0], .5, 1, .2, seed=i)
            K.moulding(p, ol, .12, scale=.95, seed=4 + s, skip=lambda i, x: i == ins)
            K.moulding(p, ol, 2.95, scale=.7, seed=6 + s, skip=lambda i, x: i == ins)
            if s > 0:
                K.moulding(p, ol, th - .45, scale=.8, seed=8)
            for i in (FRONT, BACK):
                K.mooring_ring(p, fr[i][0], 0, 1.75, 1.0)
            if s < 0:
                K.roots(p, fr[FRONT][0], .92, 6.95, 6.3, .15, 3, 13, z=.17, spread=.5, over=.4)
                K.roots(p, fr[LEFT][0], .95, 6.2, 5.6, .15, 3, 12, z=.08, spread=.5, over=.4)
                K.vines(p, fr[BACK][0], -1, 1.2, 6.2, 3.0, 1.2, .16, 10)
            else:
                K.vines(p, fr[RIGHT][0], -1.2, .8, th - .02, 3.8, 1.1, .2, 13)
                K.vines(p, fr[FRONT][0], .4, 1.4, 3.2, 2.2, 1.1, .2, 11)
        K.water_ring(m, ol, 2.02, warp=K.taper(.028, 0, s * tx, 0), waves=(FRONT, BACK), spacing=.27, amp=.06,
                     skip=lambda i, x: i == (LEFT if s > 0 else RIGHT) or (i in (FRONT, BACK) and abs(x) < .55))
        p.plate([(x * .8 + s * tx, z * .8) for x, z in outline_rect(1.32, 1.5)], 5.55 if s < 0 else th - .2, 5.75 if s < 0 else th - .05, STONE_DEEP, keep=True)
    k = 1 - .028 * th
    hood(p, 1.5 * k, 1.72 * k, th, 1.62, .3, .42, top=.4, lip=.32, m=trs((tx, 0, 0)), cx=tx)
    p.rod((tx, th + 1.6, 0), (tx, th + 2.2, 0), .06, BRONZE_D, 5, .02)
    # portcullis (moving part): slides up into the wall, the crest comes out on top
    rv = m.reveal((0, .2, 0))
    for i in range(7):
        x = -1.8 + i * .6
        rv.beam((x, .42, 0), (x, 5.3, 0), .13, .13, BRONZE_D)
        rv.add(K.geo_lathe([(0, 0), (.13, .3)], 4), BRONZE, trs((x, .16, 0)), keep=True)
    for y in (.75, 1.65, 2.55, 3.45, 4.35, 5.2):
        rv.beam((-1.95, y, 0), (1.95, y, 0), .16, .16, BRONZE)
    rv.lathe([(.5, -.1), (.5, .1)], BRONZE, (0, 2.55, 0), 12, axis=(0, 0, 1))
    K.sun_sign(rv, trs((0, 2.55, 0), size=(1, 1, 2.6)), .62, waves=False)
    rv.box((0, 5.42, 0), (2.4, .24, .2), BRONZE_D)
    K.sun_sign(rv, trs((0, 6.25, 0), size=(1, 1, 1.6)), .78, waves=False, glow=rv)
    for x in (-.8, .8):
        rv.beam((x * .72, 5.4, 0), (x * .53, 5.9, 0), .1, .1, BRONZE)
    # passage
    with p.warp(flat_floor(.15)):
        K.floor_slabs(p, -1.95, 1.95, -1.75, 1.75, .15, 1.2, seed=12)
    K.rubble(p, (-1.4, .15, -.95), (.55, .6), 7, .42, seed=14)
    K.sand_drift(p, (1.3, .1, .8), (1.3, .35, 1.5), 7)
    K.moss_edge(p, wall_frame((0, 0, 1.45), (0, 0, 1)), -2.4, 2.4, wh - .1, 0, .5, .5, seed=9)
    for s in (1, -1):
        hh = th if s > 0 else 6.2
        m.col_box((s * 3.85, hh / 2, 0), (3.6, hh, 3.3))
    m.col_box((0, 6.1, 0), (4.2, 2.5, 2.6))
    m.col_box((0, -1.45, 0), (11.2, 3.2, 3.5))
    c = m.col()
    for s in (1, -1):
        m.col_box((0, wh + .5, s * 1.04), (5.0, .95, .5), into=c)


# ------------------------------------------------------------------ workshop with the patched model boat
def model_boat(p, pos, L=1.35, rot=0.0):
    """The secret (ENTSCHEIDUNGEN #99): a toy trader, mended with love: bronze patch, cloth patch, new pale plank."""
    M = trs(pos, (0, rot, 0), (L / 2, L / 2, L / 2))

    def q(u, v, s):
        b = .3 * (1 - abs(u) ** 2.6) ** .7 if u > 0 else .3 * (1 - .4 * abs(u) ** 2.2)
        y = -.02 + .16 * max(0, u) ** 4 + v * (.3 + .13 * u * u)
        return Vector((u, y, s * b * (1 - (1 - v) ** 2.2) ** .6))
    n, rows = (9, 3) if cur_lod() == 0 else (4, 1)
    def skin(i, j, s, out):
        u, v = -1 + 2 * j / n, i / rows
        c = q(u, v, s)
        return M @ (c if out else Vector((c.x * .97, c.y + .03 * (1 - v), c.z * .9)))
    for s in (1, -1):
        def tone(i, j):
            j = j if s > 0 else n - 1 - j
            return BRONZE if (i, j, s) == (1, 3, 1) else "cloth" if (i, j, s) in ((1, 6, 1), (2, 2, -1)) else K.WOOD_P if (i, s) == (2, 1) and 3 < j < 8 else WOOD if i % 2 else WOOD_D
        cells = [(i, j) for i in range(rows) for j in range(n)]
        K.shell_grid(p, rows, n, dict.fromkeys(cells, True), lambda i, j, out: skin(i, j if s > 0 else n - j, s, out), tone, WOOD_D, dict.fromkeys(cells, 1.0))
    if cur_lod() < 2:
        for j in range(n):
            u0, u1 = -1 + 2 * j / n, -1 + 2 * (j + 1) / n
            if abs(q(u1, .7, 1).z) > .01 and abs(q(u0, .7, 1).z) > .01:
                p.sheet(q(u0 + .008, .7, 1), q(u1 - .008, .7, 1), q(u1 - .008, .7, -1), q(u0 + .008, .7, -1), K.WOOD_P, .03, M)
        p.sheet(q(-.99, .02, 1), q(-.99, 1, 1), q(-.99, 1, -1), q(-.99, .02, -1), WOOD_D, -.04, M)
        p.rod((.05, .1, 0), (.05, 1.25, 0), .028, WOOD_D, 5, m=M, keep=True)
        p.rod((.07, 1.1, -.36), (.07, 1.1, .36), .018, WOOD, 4, m=M, keep=True)
        p.sheet((.08, 1.09, -.34), (.08, 1.09, .34), (.16, .46, .36), (.16, .46, -.36), "plaster", .012, M)
        p.sheet((.112, .9, -.1), (.112, .9, .16), (.147, .64, .16), (.147, .64, -.1), "tile_red", .014, M @ trs((.012, 0, 0)))
        for u, v, s in ((-.3, .5, 1), (.42, .55, 1)):
            c = q(u, v, s)
            p.box(c + Vector((0, 0, .02 * s)), (.02, .22, .04), "rope", (0, 0, 35), m=M, keep=True)


@model("Harbor_Workshop", size=(10, 8), height=7, bury=3.5, reveal=("turn", 112), budget=15000, interior=[(0, 1.85, -.1, 7.6, 3.3, 5.6)])
def workshop(m):
    """Boat builder's workshop: wide double gate, forge chimney, and inside the stone tub with the patched model boat."""
    p, hx, hz, h, ridge = m.main, 4.5, 3.5, 3.7, 2.25
    ol = outline_rect(hx, hz)
    gate = Opening(-.95, .14, 3.0, 2.95, .8)
    win, side, back = Opening(2.55, 1.35, 1.5, 1.25, .35), Opening(.3, 1.35, 1.3, 1.3, .35), Opening(-1.4, 1.5, 1.2, 1.2, .3)
    K.foundation(p, ol, .14, seed=15)
    entry_step(m, hz + .02, 3.4, x=-.95, d=.42)
    lean = K.taper(.01)
    top_l = lambda x: 9 if x < 1.3 else 3.75 - (x - 1.3) * .95
    with p.warp(lean):
        fr = K.walls(p, ol, 0, h, {FRONT: [open_sill(gate), Opening(-2.64, 0, .44, 2.64, .02), Opening(-2.12, 2.5, .6, .59, .02), win], RIGHT: [side], BACK: [back]}, {LEFT: top_l}, .55, seed=82, course=.64, block=1.3, back_color="plaster")
        F, R, Bk, L = (f[0] for f in fr)
        K.quoins(p, ol, -.06, h, seed=17, proud=.095, tops=[1.9, 9, 9, 9])
        with notch(p, box_room(-2.72, -1.6, .1, 3.07, 2.5, 3.3) + [(Vector((-1, 1, 0)), 5.31)]):     # rebate for the open leaf
            K.gate_frame(p, F, gate, .44, .22, .8, seed=2)
        p.prism([(-2.88, 2.3), (-2.47, 2.3), (-1.73, 3.06), (-1.73, 3.14), (-2.88, 3.14)], -.125, -.07, STONE_D, F, keep=True)      # closes the rebate to the front
        for f, w in ((F, win), (R, side), (Bk, back)):
            K.window(p, f, w, dark=False, seed=int(w.x * 9))
        K.moulding(p, ol, .12, scale=.75, seed=18, skip=lambda i, x: i == FRONT and abs(x + .95) < 2.0)
        K.gable_wall(p, R, 6.7, h - .05, ridge, .5, seed=9)
        K.gable_wall(p, L, 6.7, h - .05, ridge, .5, seed=10, skip=lambda x, y: x > .55 - (y - h) * .3)
        K.wave_emblem(m, R, 0, h + .45, 1.5, .34)
        K.roots(p, L, 1.7, 3.3, 3.1, .15, 4, 3, z=.1, spread=.9)
        K.vines(p, F, 1.6, 4.1, h - .1, 1.5, 1.1, .19, 4)
        K.vines(p, R, -3, -.6, h - .1, 2.9, 1.1, .19, 5)
        K.vines(p, Bk, .2, 3.8, h - .1, 2.6, .9, .19, 6)
    K.water_ring(m, ol, 2.938, warp=lean, waves=(BACK, LEFT), spacing=.25, amp=.06,
                 skip=lambda i, x: (i == FRONT and abs(x + .95) < 2.35) or (i == LEFT and x > 1.2))
    with p.warp(far_roof(p)):
        K.gable_roof(p, hx, hz, h + .02, ridge, .3, rows=5, cols=10, seed=21, skip_front=lambda u, v: u + .35 * v < .2 + .05 * math.sin(v * 9),
                 skip_back=lambda u, v: u > .84 - .1 * v or ((u - .42) / .1) ** 2 + ((v - .5) / .28) ** 2 < 1)
    # forge chimney on the back wall
    with p.warp(K.taper(.03, 2.0, 2.9, -2.9)):
        p.box((2.9, 1.7, -2.86), (1.68, 3.4, .82), STONE, ch=.06, keep=True)
        p.box((2.91, 5.0, -2.85), (1.04, 3.4, .72), STONE_D, keep=True)        # flue behind the joints
        for k, y in enumerate((3.7, 4.35, 5.0, 5.65, 6.29)):
            p.box((2.9 + .02 * (k % 2), y, -2.85), (1.3 - .04 * k, .62, .9 - .02 * k), (STONE_L, STONE)[k % 2], ch=.05, keep=True)
    p.box((2.9, 6.72, -2.85), (1.36, .2, 1.1), STONE_L, ch=.05, keep=True)
    p.lathe([(.32, 0), (.32, .22), (.24, .22)], BRONZE_D, (2.9, 6.8, -2.85), 8)
    p.box((2.9, 1.0, -2.42), (1.1, .9, .1), "dark", keep=True)
    p.prism([(-.95, 1.5), (.95, 1.5), (.5, 2.4), (-.5, 2.4)], 0, .5, BRONZE_D, trs((2.9, .1, -2.45)), .03)
    p.box((2.9, .5, -2.2), (1.7, .16, .6), STONE_L, ch=.04)
    # double gate: one leaf fallen inwards, the other swings
    G = trs((-.95, 0, hz - .3))
    rv = m.reveal((-2.4, .2, hz - .3))
    K.bronze_leaf(rv, G @ trs((-1.46, .17, 0)), 1.42, 2.85, .74, side=-1)
    K.sun_sign(rv, trs((-1.62, 1.95, hz - .22)), .34, waves=False, glow=rv)
    rv.torus((-1.2, 1.2, hz - .245), (0, .1, 1), .16, .04, BRONZE, 10, 4)
    rv.rod((-2.4, .18, hz - .33), (-2.4, 2.3, hz - .33), .07, BRONZE, 6)
    K.bronze_leaf(p, trs((1.0, .3, hz - .75), (-84, 12, 0)) @ trs((-.7, -.1, 0)), 1.42, 2.4, .7, side=1)
    # floor and the secret
    with p.warp(flat_floor(.155)):
        K.floor_slabs(p, -hx + .5, hx - .5, -hz + .5, hz - .05, .155, 1.5, seed=13)
    T = (-1.75, .16, -1.35)
    p.lathe([(1.15, 0), (1.2, .62), (1.2, .74), (.94, .74), (.9, .3), (0, .3)], STONE_L, T, 8, m=trs((T[0] * -.38, 0, 0), size=(1.38, 1, 1)), keep=True)
    tub = trs((T[0] * 1.38 + T[0] * -.38, 0, 0))
    p.lathe([(1.02, .45), (1.02, .6), (0, .6)], K.PATINA, (0, .16, T[2]), 8, m=tub @ trs((0, 0, 0), size=(1.28, 1, 1)), keep=True)
    for a in (-60, 60, 180):
        d = Vector((math.sin(math.radians(a)) * 1.5, .5, math.cos(math.radians(a)) * 1.1))
        p.box(Vector((T[0], .1, T[2])) + d, (.34, .3, .14), BRONZE, (0, a, 0))
    model_boat(p, (T[0], .772, T[2]), 2.1, 24)
    # bench under the window with tools, sawhorses, oars, ribs of a boat never finished
    p.box((3.45, .98, .55), (.95, .14, 2.9), WOOD, keep=cur_lod() < 2)
    for z in (-.7, 1.8):
        p.box((3.45, .53, z), (.8, .76, .14), WOOD_D)
    p.box((3.4, 1.18, 1.2), (.35, .26, .3), BRONZE_D)
    p.rod((3.2, 1.1, .1), (3.6, 1.12, .5), .04, WOOD_P, 5)
    p.box((3.62, 1.16, .52), (.12, .14, .3), BRONZE, (0, 40, 0))
    p.lathe([(.12, 0), (.15, .2), (.12, .24)], PATINA, (3.5, 1.05, -.4), 7)
    for i in range(3):
        a, b = Vector((-3.5, .13, 1.0 + i * .28)), Vector((-3.77, 3.0, .7 + i * .3))
        p.beam(a, b, .07, .05, K.WOOD_P)
        p.beam(a.lerp(b, .78), a.lerp(b, 1.01), .2, .025, WOOD)
    p.box((.9, .45, -2.6), (1.3, .6, .5), WOOD_D)
    if cur_lod() == 0:
        for k in range(4):
            K.barrel(p, (.45 + .3 * k, .76, -2.6), .11, .3)
    for x in (-2.4, .9):
        p.beam((x, h - .1, -hz + .3), (x, h - .1, hz - .3), .22, .28, WOOD_D)
    K.chain(p, [(-1.2, h - .1, -1.0), (-1.2, 2.75, -1.0)], .025)
    p.beam((-2.4, h - .12, -1.0), (.9, h - .12, -1.0), .12, .14, WOOD_D)
    lantern(p, (-1.2, 2.3, -1.0), .34)
    if cur_lod() == 0:                                     # lights up with the water lines, right over the secret
        m.lines.lathe([(.14, .03), (.14, .29)], "glow_lines", (-1.2, 2.3, -1.0), 6, keep=True)
    K.rubble(p, (-3.5, .15, -2.4), (.7, .7), 9, .5, seed=17)
    K.broad_plant(p, (3.3, .2, 2.45), .5, seed=8)
    m.col_walls(ol, 0, h, .55, {FRONT: [gate]})
    c = m.col()
    m.col_box((0, -1.45, 0), (9.2, 3.2, 7.2), into=c)
    m.col_box((-.95, -1.45, hz + .2), (3.4, 3.2, .4), into=c)
    m.col_box((2.9, 3.4, -2.9), (1.7, 6.8, .95))
    c = m.col()
    m.col_box((T[0], .5, T[2]), (3.1, .75, 2.2), into=c)
    m.col_box((3.45, .6, .55), (.95, .9, 2.9), into=c)
