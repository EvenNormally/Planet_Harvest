"""Planet Harvest · large plants: trees, giant mushrooms, mangrove, vine arch. One build function per species.

Every function reads its proportions per variant from p.pick(...) and its detail per LOD from p.q(...). Every variant exists
at every LOD; numbers have to be drawn from the random streams before the code branches on p.lod.
"""
import math

from mathutils import Vector

import p_kit as K
from p_kit import LEAF, MATTE, UP, WOOD, bark, direction, lerp, mix, ramp


# ------------------------------------------------------------------ umbrella tree
def tree_umbrella(p):
    """Acacia-like: leaning ridged trunk, forked limbs, flat layered crown pads on several levels, hanging vines."""
    r = p.rng("form")
    H = p.H
    fork = H * p.pick(0.42, 0.52, 0.34, 0.56, 0.38, 0.46)
    lean = p.pick(0.9, 0.3, 1.5, 0.7, 0.2, 1.9)
    yaw = r.uniform(0, 360)
    limbs = p.pick(4, 3, 5, 4, 6, 3)
    spread = p.pick(3.1, 2.6, 3.5, 2.6, 3.4, 3.1)
    size = p.pick(2.75, 3.0, 2.4, 2.7, 2.3, 3.2)
    girth = p.pick(0.62, 0.55, 0.72, 0.6, 0.76, 0.58)
    d, side = direction(yaw), direction(yaw + 90)
    top = d * lean + UP * fork
    path = K.spline([UP * -0.5, d * -0.12 + UP * 0.6, d * lean * 0.25 + side * 0.25 + UP * fork * 0.5, top], p.q(9, 5, 3))
    wood = bark(moss=2.6)
    p.add(K.tube(path, [girth * 1.25, girth, girth * 0.85, girth * 0.74, girth * 0.82], p.q(14, 8, 5), ridges=p.q(6, 4, 0), depth=0.13,
                 twist=70, flare=(1.5, 1.1, 4, 0.5)), wood, WOOD)
    if p.lod < 2:
        p.add(K.roots(4, girth * 0.42, 1.7, p.rng("roots"), p.q(5, 3, 0), p.q(3, 2, 0), 0.4), wood, WOOD)

    nodes, edges, pads = [(path[-1] - UP * 0.55, girth * 0.72), (top + UP * 0.1, girth * 0.78)], [(0, 1)], []
    crown = Vector((top.x * 0.7, H - 0.75, top.z * 0.7))
    nodes += [(top.lerp(crown, 0.5) + side * 0.3, girth * 0.36), (crown - UP * 0.1, girth * 0.2)]
    edges += [(1, 2), (2, 3)]
    pads.append((crown, size * 1.1, 1.05, 0))
    for i in range(limbs):
        a = yaw + 360 * i / limbs + r.uniform(-22, 22)
        out = spread * r.uniform(0.8, 1.15)
        high = lerp(fork, H, p.pick(0.5, 0.42, 0.55, 0.45, 0.38, 0.5) + 0.2 * (i % 2) + r.uniform(-0.05, 0.05)) - 0.4
        end = Vector((top.x * 0.6, 0, top.z * 0.6)) + direction(a) * out + UP * high
        mid = top.lerp(end, 0.5) + direction(a) * out * 0.16 - UP * 0.25
        n = len(nodes)
        nodes += [(mid, girth * 0.36), (end - UP * 0.05, girth * 0.17)]
        edges += [(1, n), (n, n + 1)]
        pads.append((end, size * r.uniform(0.8, 1.0), 0.85, a))
        if i % 2 == 0:                                        # lower side twig with a small pad
            b = a + r.choice((-1, 1)) * r.uniform(35, 60)
            tip = mid + direction(b) * out * 0.55 + UP * 0.35
            nodes.append((tip, girth * 0.12))
            edges.append((n, len(nodes) - 1))
            pads.append((tip if p.lod < 2 else tip.lerp(mid, 0.45), size * 0.5, 0.55, b))    # far: close enough to touch the limb
    if p.lod < 2:
        p.add(K.skin(nodes, edges, 1, p.q(480, 220, 0)), bark("bark_dark", "bark", "bark_light", 2.2), WOOD)
    else:
        limb = {j: i for i, j in edges}                       # straight limbs, the side twigs are left out
        for c, _, thick, _ in pads:
            if thick > 0.6:
                j = next(n for n, q in enumerate(nodes) if (q[0] - c).length < 0.2)
                p.add(K.tube([nodes[1][0] - UP * 0.45, nodes[j][0]], [nodes[limb[j]][1] * 1.5, nodes[j][1]], 3, tip=False), "bark", WOOD)

    few = limbs < 5
    for i, (c, rad, thick, a) in enumerate(pads):
        g = p.rng("pad%d" % i)
        tone = g.choice((("leaf_dark", "leaf_mid", "leaf", "leaf_lime"), ("leaf_dark", "leaf_mid", "leaf", "leaf_lime", "leaf_lime"),
                         ("leaf_deep", "leaf_mid", "leaf", "leaf")))
        shade = ramp(*tone)
        small = rad < size * 0.6
        tilt = (UP + direction(a) * g.uniform(0.02, 0.14)).normalized()
        rz = rad * g.uniform(0.82, 1.0)
        pad = K.Canopy(c, rad * 1.03, rz * 1.03, thick * (p.q(1, 1, 1.25) if not small else 1), g, 3 if small else 5, tilt, a, p.q(0.09, 0.09, 0.0))
        rim = (20, 28) if limbs > 5 else (24, 32) if limbs > 4 else (24, 42)
        n = p.q(rim[not small], rim[not small], 6 if small else 12 if few else 9)
        p.add(pad.mesh(p.pick("near", "mid", "far"), n), lambda v, t, k: shade(k), LEAF, 0.3, c.y, 0.05, "pad%d" % i)
        if not small:                                         # second, smaller dome on top
            up = K.place(c + tilt * thick * 0.55, tilt, a)
            off = up @ Vector((g.uniform(-0.2, 0.2) * rad, 0, g.uniform(-0.2, 0.2) * rad))
            dome = K.Canopy(off, rad * 0.62, rz * 0.62, thick * 0.85, g, 4, tilt, a + 40, 0.1)
            if p.lod < 2:
                p.add(dome.mesh("mid", p.q(20, 12, 0), False), lambda v, t, k: shade(0.25 + 0.8 * k), LEAF, 0.3, c.y, 0.05, "dome%d" % i)
        if p.lod == 0:                                        # a row of leaf tips on the pad, like shingles
            p.add(pad.frill(0.62 if small else 0.82, 16 if small else 36 if few else 26), lambda v, t, k: shade(k), LEAF, 0.3, c.y, 0.05, "frill%d" % i)
        if small or p.lod == 2:
            continue
        g = p.rng("under%d" % i)
        for j in range(p.q(5, 0, 0)):                         # twigs under the pad
            b = a + 72 * j + g.uniform(-20, 20)
            p.add(K.tube([c - tilt * 0.35, c + direction(b) * rad * 0.62 + tilt * thick * 0.14], [0.085, 0.035], 3), "bark", WOOD,
                  0, c.y)
        if i in (1, 2, 4):                                    # hanging vines
            g = p.rng("vine%d" % i)
            at = c + direction(a + g.uniform(-60, 60)) * rad * 0.55 + UP * 0.15
            p.add(K.tube(K.hang(at, g.uniform(1.2, 2.6), g, 0.12, p.q(3, 2, 0)), [0.05, 0.045, 0.02], 3), ramp("vine", "leaf_lime")(0.4), LEAF, 1.0,
                  c.y, 0.1, "vine%d" % i)
    p.deform(("displace", 0.5, 2.6, p.species + str(p.variant)), ("twist", r.uniform(-14, 14)))
    p.collider(0, 0, girth * 1.05, fork)


# ------------------------------------------------------------------ giant mushrooms
CAP_TONES = {"pink": ("cap_pink_dark", "cap_pink", "cap_pink_light"), "orange": ("cap_orange_dark", "cap_orange", "cap_orange_light"),
             "violet": ("cap_violet_dark", "cap_violet", "cap_violet_light")}


def stem_colour(moss=0.0, streak=1.8):
    return bark("stem_dark", "stem", "stem", streak, moss)


def far_cap(p, m, rad, kind, n, wobble, seed, lobes, rows, shade, under, anchor, tag, flex=0.3, jitter=0.04):
    """Cap of the far LOD with a plain underside: 4n triangles with three rows, 6n with four."""
    upper, below = K.cap(m, rad, kind, n, 0, 0.2, wobble, lobes, seed, rows, far=True)
    p.add(upper, lambda v, t, k: shade(t), MATTE, flex, anchor, jitter, tag)
    p.add(below, under, MATTE, flex, anchor, 0.04, tag)


def toadstool(p, tag, foot, height, rad, kind, tone, lean, thick, detail=1.0, ring=False, dots=0, lobes=0, moss=0.0):
    """One mushroom: ridged stem, optional collar, cap with lamellae and spots. detail scales the segment counts."""
    r = p.rng(tag)
    foot = Vector(foot)
    d = direction(r.uniform(0, 360))
    top = foot + d * lean + UP * height
    small = p.lod == 2 and detail < 1                          # far young ones: 26 triangles, so that all of them fit
    n = 3 if small else max(5, int(p.q(16, 10, 6) * (0.55 + 0.45 * detail)))
    path = K.spline([foot - UP * 0.5, foot - d * lean * 0.18 + UP * height * 0.28, foot + d * lean * 0.35 + UP * height * 0.68, top],
                    1 if small else max(2, int(p.q(10, 6, 3) * detail)))
    p.add(K.tube(path, [thick * 1.45, thick * 1.3, thick * 0.95, thick * 0.8, thick * 0.78, thick * 0.95], n, ridges=n // 2,
                 depth=p.q(0.07, 0, 0), twist=40, flare=(0.9 * height ** 0.3, 0.45, 5, r.uniform(0, 6)), tip=False),
          stem_colour(moss), MATTE)
    axis = (path[-1] - path[-2]).normalized()
    axis = (axis + d * r.uniform(-0.05, 0.12)).normalized()
    dark, mid, light = CAP_TONES[tone]
    shade = ramp(light, mid, mid, dark)
    m = K.place(top - axis * 0.06 * rad, axis, r.uniform(0, 360))
    seg = max(6, 2 * round(p.q(48, 30, 14) * detail / 2))
    if p.lod == 2:
        far_cap(p, m, rad * (1.06 if small else 1.03), kind, 5 if small else seg, 0.05, r.uniform(0, 50), lobes, 3 if small else None,
                lambda t: shade(t + 0.05), lambda v, t, k: mix(mix("gill_dark", "gill", 0.5), mid, 0.25 * t), top.y, tag)
        if ring:                                               # the collar as a plain skirt, its upper edge inside the stem
            at, rr = foot.lerp(top, 0.72) + d * lean * 0.04, thick * 0.8
            p.add(K.lathe([(0, 0.0), (rr * 2.1, -0.3 * rr), (0, 1.1 * rr)], 5, K.place(at, axis)), lambda v, t, k: mix("gill", "stem", t),
                  MATTE, 0.1, at.y)
        return top, m
    rows = p.q("fine", None, 0)
    upper, gills = K.cap(m, rad, kind, seg, p.q(seg, seg // 2, 0), thick / rad, 0.05, lobes, r.uniform(0, 50), rows)
    p.add(upper, lambda v, t, k: shade(t + 0.10 * (0.5 - k)), MATTE, 0.3, top.y, 0.04, tag)
    p.add(gills, lambda v, t, k: mix(mix("gill_dark", "gill", k), mid, 0.25 * t), MATTE, 0.3, top.y, 0.04, tag)
    if p.lod < 2 and dots:
        prof = r.uniform(0, 360)
        for i in range(dots):
            share = 0.88 * math.sqrt((i + 0.25) / dots)
            pos, nrm = K.cap_point(kind, rad, share, prof + i * 137.5 + r.uniform(-14, 14), rows)
            p.add(K.dot(m, pos, nrm, rad * r.uniform(0.075, 0.15), p.q(9, 5, 0)), "dots", MATTE, 0.3, top.y)
    if ring:
        at = foot.lerp(top, 0.72) + d * lean * 0.04
        rr = thick * 0.8
        g = K.lathe([(rr * 2.0, -0.32 * rr), (rr * 2.1, -0.26 * rr), (rr * 0.8, 0.5 * rr)], p.q(24, 14, 0), K.place(at, axis), 0.05, 6)
        under = K.lathe([(rr * 0.8, 0.12 * rr), (rr * 2.0, -0.32 * rr)], p.q(24, 14, 0), K.place(at, axis), 0.05, 6)
        p.add(K.join([g, under]), lambda v, t, k: mix("gill", "stem", t), MATTE, 0.1, at.y)
    return top, m


def shroom_giant(p):
    """One huge cap on a ridged stem, a few young ones around the foot."""
    r = p.rng("form")
    H = p.H
    kind = p.pick("dome", "flat", "bell", "dome", "bowl", "ball")
    tone = p.pick("pink", "orange", "pink", "violet", "orange", "pink")
    rad = p.pick(2.6, 3.0, 1.9, 2.9, 2.5, 1.9)
    lean = p.pick(0.5, 0.2, 0.9, 1.1, 0.3, 0.6)
    thick = p.pick(0.52, 0.46, 0.5, 0.6, 0.48, 0.56)
    p.sharp = 50.0
    rise = {"dome": 0.63, "flat": 0.30, "bell": 1.05, "bowl": 0.27, "ball": 0.93}[kind] * rad
    toadstool(p, "main", (0, 0, 0), H - rise, rad, kind, tone, lean, thick, 1.0, kind != "bowl", 13, 7 if kind in ("flat", "bowl") else 0,
              1.2)
    for i in range(p.pick(2, 3, 1, 2, 4, 3)):
        a = r.uniform(0, 80) + i * 360 / 3.3
        h = r.uniform(0.9, 2.3)
        toadstool(p, "young%d" % i, direction(a) * r.uniform(1.0, 1.7), h, h * r.uniform(0.32, 0.5), r.choice(("dome", "bell", "ball")),
                  tone, 0.25, 0.10 + h * 0.055, 0.5, False, 4, 0, 0.4)
    p.deform(("displace", 0.28, 1.8, p.species + str(p.variant)))
    p.collider(0, 0, thick * 1.2, H - rise)


# ------------------------------------------------------------------ tower mushroom
def shroom_tower(p):
    """Several caps on one winding stem like a pagoda, side mushrooms growing out of it."""
    r = p.rng("form")
    H = p.H
    tone = p.pick("orange", "pink", "orange", "violet", "pink", "orange")
    levels = p.pick(3, 4, 4, 5, 3, 5)
    big = p.pick(2.3, 1.9, 2.0, 1.8, 2.6, 1.6)
    lean = p.pick(0.5, 1.2, 0.8, 0.4, 0.3, 1.5)
    sway = p.pick(0.35, 0.25, 0.5, 0.3, 0.2, 0.45)
    thick = p.pick(0.5, 0.44, 0.48, 0.5, 0.56, 0.42)
    yaw = r.uniform(0, 360)
    d, e = direction(yaw), direction(yaw + 90)
    top = H * 0.9
    ctrl = [UP * -0.5] + [d * lean * s * s + e * sway * math.sin(s * 5.5) + UP * top * s for s in (0.12, 0.36, 0.6, 0.82, 1.0)]
    path = K.spline(ctrl, p.q(14, 9, 5))
    p.add(K.tube(path, [thick * 1.5, thick * 1.2, thick, thick * 0.85, thick * 0.65, thick * 0.4], p.q(14, 9, 5), ridges=p.q(6, 0, 0),
                 depth=0.07, twist=90, flare=(1.4, 0.5, 5, 1.0), tip=False), stem_colour(1.4), MATTE)
    curve = K.spline(ctrl, 40)
    shade = ramp(*reversed(CAP_TONES[tone]))
    for i in range(levels):
        c = p.rng("level%d" % i)
        s = lerp(0.42, 1.0, i / (levels - 1))
        rad = big * lerp(1.0, 0.52, i / (levels - 1)) * c.uniform(0.9, 1.1)
        j = min(39, int(1 + s * 39))
        at, axis = curve[j + 0], (curve[min(40, j + 1)] - curve[j - 1]).normalized()
        axis = (axis + direction(c.uniform(0, 360)) * c.uniform(0.02, 0.16)).normalized()
        last = i == levels - 1
        kind = "dome" if last else c.choice(("flat", "dome"))
        m = K.place(at, axis, c.uniform(0, 360))
        rows = p.q("fine", None, 4 if levels < 4 else 3)
        seg = p.q(36 if levels < 5 else 26, 20 if levels < 5 else 16, 10 if levels > 4 else 11 if levels < 4 else 12)
        if p.lod == 2:
            far_cap(p, m, rad * 1.04, kind, seg, 0.05, c.uniform(0, 50), 6 if kind == "flat" else 0, rows, lambda t: shade(t * 1.1),
                    lambda v, t, k: mix("gill_dark", "gill", 0.5), at.y, "cap%d" % i, jitter=0.06)
            continue
        upper, gills = K.cap(m, rad, kind, seg, p.q(seg, seg // 2, 0), thick * 0.8 / rad, 0.05, 6 if kind == "flat" else 0,
                             c.uniform(0, 50), rows)
        p.add(upper, lambda v, t, k: shade(t * 1.1), MATTE, 0.3, at.y, 0.06, "cap%d" % i)
        p.add(gills, lambda v, t, k: mix("gill_dark", "gill", k), MATTE, 0.3, at.y, 0.04, "cap%d" % i)
        if p.lod < 2:
            for q in range(6):
                pos, nrm = K.cap_point(kind, rad, 0.92 * math.sqrt((q + 0.6) / 6.4), q * 137.5 + c.uniform(-20, 20), rows)
                p.add(K.dot(m, pos, nrm, rad * c.uniform(0.07, 0.14), p.q(8, 4, 0)), "dots", MATTE, 0.3, at.y)
    sides = p.pick(3, 2, 2, 3, 4, 2)
    for i in range(min(sides, p.q(9, 9, (350 - p.geo.tris()) // 22))):   # side mushrooms curve out of the stem
        c = p.rng("side%d" % i)
        s = c.uniform(0.12, 0.34) + 0.05 * i
        at = curve[int(1 + s * 39)]
        out = direction(yaw + 90 + i * 130 + c.uniform(-25, 25))
        size = c.uniform(0.45, 0.75)
        end = at + out * c.uniform(0.9, 1.3) + UP * c.uniform(0.5, 0.9)
        arm = K.spline([at, at + out * 0.6 + UP * 0.05, end], p.q(4, 2, 1))
        p.add(K.tube(arm, [0.17, 0.12, 0.13], p.q(7, 5, 3), tip=False), stem_colour(), MATTE, 0.2, at.y)
        m = K.place(end - UP * 0.03, (UP + out * 0.15).normalized())
        if p.lod == 2:
            far_cap(p, m, size * 1.1, "dome", 4, 0.0, i, 0, 3, lambda t: shade(t * 1.1), lambda v, t, k: mix("gill_dark", "gill", 0.5), at.y,
                    "side%d" % i, 0.4, 0.06)
            continue
        upper, gills = K.cap(m, size, "dome", p.q(18, 12, 6), p.q(14, 4, 3), 0.22, 0.05, 0, i, p.q(None, 5, 3))
        p.add(upper, lambda v, t, k: shade(t * 1.1), MATTE, 0.4, at.y, 0.06, "side%d" % i)
        p.add(gills, lambda v, t, k: mix("gill_dark", "gill", k), MATTE, 0.4, at.y)
    p.deform(("displace", 0.22, 1.6, p.species + str(p.variant)))
    p.collider(0, 0, thick * 1.2, H * 0.4)


# ------------------------------------------------------------------ shelf fungus
def shroom_shelf(p):
    """Broken snags wrapped in banded shelf fungi. Odd variants: one stout stump, even: two or three thin leaning ones."""
    H = p.H
    r = p.rng("form")
    tone = p.pick("orange", "pink", "orange", "orange", "violet", "pink")
    dark, mid, light = CAP_TONES[tone]
    band = ramp(dark, dark, mid, light, mid, mid, light, "dots") if p.lod < 2 or p.variant % 2 else ramp(dark, mid, mid, light)
    stumps = p.pick(1, 2, 1, 3, 1, 2)                          # the odd variants are the single ones
    count = p.pick(8, 5, 7, 4, 9, 5)
    big = p.pick(1.05, 0.85, 1.2, 0.8, 0.95, 1.0)
    yaw = r.uniform(0, 360)
    for s in range(stumps):
        c = p.rng("stump%d" % s)
        h = H * (1.0 if s == 0 else c.uniform(0.5, 0.75))
        rad = (0.62 if stumps == 1 else 0.36) * c.uniform(0.9, 1.15) * (1 if s == 0 else 0.85)
        a = yaw + 360 * s / stumps
        foot = direction(a) * (0.0 if stumps == 1 else 0.5)
        lean = direction(a + c.uniform(-30, 30)) * (0.25 if stumps == 1 else c.uniform(0.4, 0.9))
        path = K.spline([foot - UP * 0.5, foot + UP * h * 0.3 + lean * 0.15, foot + lean * 0.55 + UP * h * 0.65, foot + lean + UP * h * 0.94],
                        p.q(7, 4, 2))
        n = p.q(12, 12, 6)
        g = K.tube(path, [rad * 1.35, rad, rad * 0.9, rad * 0.8], n, ridges=p.q(4, 4, 0), depth=0.09, twist=50,
                   flare=(0.8, 0.9, 4, c.uniform(0, 6)), tip=False)
        ring = list(range(len(g.v) - n, len(g.v)))
        jag = [c.uniform(-0.10, 0.07) for _ in range(6)]
        for j, q in enumerate(ring):                           # splintered break: six spikes at every level
            g.v[q] = g.v[q] + UP * h * (jag[j // (n // 6)] if n == 6 or j % 2 else -0.05)
        mid_p = sum((g.v[j] for j in ring), Vector()) / n
        g.v.append(mid_p - UP * rad * 0.9)
        g.t.append(1.0)
        g.k.append(0.0)
        g.f += [(ring[j], ring[(j + 1) % n], len(g.v) - 1) for j in range(n)]
        p.add(g, bark("bark_dark", "mauve", "ash", 2.2, H * 0.4), WOOD)
        if p.lod < 2 and s == 0:
            p.add(K.roots(3, rad * 0.4, rad * 2.6, c, p.q(5, 3, 0), p.q(3, 2, 0), 0.3), bark("bark_dark", "mauve", "ash", 2.2, 1.2), WOOD)
        # the far LOD leaves shelves out where the budget ends, the others stay where they are
        shown = min(count, p.q(99, 99, ((346 - 30 * stumps) // 25 + stumps - 1 - s) // stumps))
        for i in (j * count // shown for j in range(shown)):
            q = p.rng("shelf%d-%d" % (s, i))
            f = (i + 0.6) / count
            y = lerp(0.12, 0.86, f) * h
            at = K.sample([v.x for v in path], (y + 0.5) / (h * 0.94 + 0.5)), K.sample([v.z for v in path], (y + 0.5) / (h * 0.94 + 0.5))
            b = a + i * (137.5 if stumps == 1 else 75) + q.uniform(-25, 25)
            size = big * lerp(1.0, 0.5, f) * q.uniform(0.85, 1.2) * (count / shown) ** 0.3
            out = direction(b)
            pos = Vector((at[0], y, at[1])) + out * rad * 0.45
            m = K.frame_out(pos, out, q.uniform(-22, 4), q.uniform(-10, 10))
            geo = K.bracket(m, size, size * q.uniform(0.34, 0.46), q, p.q(20 if stumps == 1 else 16, 12 if stumps == 1 else 9 if stumps == 2 else 8, 5), p.q(5 if stumps == 1 else 4, 3, 2 if stumps == 1 else 1), 215, 0.1)
            p.add(geo, lambda v, t, k: band(t) if k > 0.5 else mix("gill_dark", "gill", t), MATTE, 0.25, y, 0.07, "s%d-%d" % (s, i))
        p.collider(foot.x, foot.z, rad * 1.15, h * 0.9)
    if p.lod < 2:                                              # small toadstools at the foot
        for i in range(p.pick(2, 3, 3, 2, 1, 4)):
            q = p.rng("tiny%d" % i)
            h = q.uniform(0.35, 0.7)
            toadstool(p, "tiny%d" % i, direction(yaw + 50 + i * 95) * q.uniform(0.95, 1.4), h, h * 0.42, q.choice(("dome", "bell")), tone,
                      0.08, 0.055, 0.35, False, 0, 0, 0.0)
    p.deform(("displace", 0.12, 0.9, p.species + str(p.variant)))


# ------------------------------------------------------------------ bulb tree
def far_rosette(at, axis, length, rays, spin):
    """Leaf rosette of the far LOD as one closed star (4 triangles a ray): tips hang down, the notches between the leaves
    lie where neighbours stop touching."""
    m = K.place(at, axis, spin)
    g = K.Geo([m @ (UP * 0.14 * length), m @ (UP * -0.06 * length)], [], [0.0, 0.0], [0.7, 0.0])
    for j in range(rays):
        for turn, out, high, t, k in ((0, 0.95, -0.12, 1.0, 0.6), (0.5, 0.42, 0.13, 0.5, 0.35)):
            g.v.append(m @ (direction(360 * (j + turn) / rays) * out * length + UP * high * length))
            g.t.append(t)
            g.k.append(k)
    n = 2 * rays
    for j in range(n):
        a, b = 2 + j, 2 + (j + 1) % n
        g.f += [(0, a, b), (1, b, a)]
    return g


def tree_bulb(p):
    """Bottle tree: swollen ridged trunk with knots, stubby arms ending in rosettes of broad teal leaves, hanging bulbs.
    Odd variants have one belly, even ones two."""
    r = p.rng("form")
    H = p.H
    girth = p.pick(1.05, 0.85, 1.25, 0.8, 1.1, 0.95)
    lean = p.pick(0.3, 0.9, 0.2, 0.6, 1.1, 0.4)
    arms = p.pick(5, 4, 6, 3, 4, 5)
    neck = H * p.pick(0.62, 0.66, 0.55, 0.70, 0.60, 0.62)
    yaw = r.uniform(0, 360)
    d = direction(yaw)
    top = d * lean + UP * neck
    belly = [0.72, 0.8, 1.0, 1.02, 0.85, 0.55, 0.36, 0.3] if p.variant % 2 else [0.75, 0.95, 0.95, 0.62, 0.5, 0.68, 0.62, 0.32]
    path = K.spline([UP * -0.5, UP * neck * 0.3 - d * lean * 0.12, UP * neck * 0.68 + d * lean * 0.4, top], p.q(12, 7, 5))
    wood = bark("mauve_dark", "mauve", "mauve_light", 1.4, 1.6)
    p.add(K.tube(path, [b * girth for b in belly], p.q(16, 10, 6), ridges=p.q(7, 5, 0), depth=0.07, twist=60,
                 flare=(1.5, 0.75, 5, r.uniform(0, 6)), tip=p.lod < 2), wood, WOOD)
    for i in range(p.q(5, 5, 0)):                              # swellings
        q = p.rng("knot%d" % i)
        s = q.uniform(0.2, 0.72)
        c = Vector([K.sample([v[n] for v in path], s) for n in range(3)])
        size = q.uniform(0.3, 0.46) * girth
        at = c + direction(q.uniform(0, 360)) * K.sample(belly, s) * girth * 0.8
        p.add(K.blob(at, (size, size * 1.15, size), q, p.q(1, 0, 0), 0.12), wood, WOOD)
    if p.lod < 2:
        p.add(K.roots(5, girth * 0.3, girth * 1.9, p.rng("roots"), p.q(5, 3, 0), p.q(3, 2, 0), 0.35), wood, WOOD)
    nodes, edges, ends = [(top - UP * 0.5, girth * 0.34), (top, girth * 0.33)], [(0, 1)], []
    for i in range(arms):
        a = yaw + 360 * i / arms + r.uniform(-18, 18)
        out = p.pick(1.3, 1.0, 1.7, 1.1, 1.5, 1.2) * r.uniform(0.8, 1.2)
        end = top + direction(a) * out + UP * (H - neck - 0.9) * r.uniform(0.35, 0.95)
        n = len(nodes)
        nodes += [(top.lerp(end, 0.5) + direction(a) * out * 0.22 - UP * 0.12, girth * 0.2), (end, girth * 0.17)]
        edges += [(1, n), (n, n + 1)]
        ends.append((end, (direction(a) * 0.45 + UP).normalized(), 1.0, n))
    if arms > 3:
        end = top + UP * (H - neck - 0.75) + d * 0.2
        nodes.append((end, girth * 0.17))
        edges.append((1, len(nodes) - 1))
        ends.append((end, UP, 1.1, len(nodes) - 1))
    if p.lod < 2:
        p.add(K.skin(nodes, edges, 1, p.q(400, 200, 0)), wood, WOOD)
    leaves = p.pick(8, 9, 7, 10, 8, 7)
    p.sharp = 55.0
    ln = p.pick(1.7, 1.9, 1.5, 2.1, 1.8, 1.6)
    shade = ramp("teal_dark", "teal", "teal", "teal_light")
    for i, (at, axis, size, _) in enumerate(ends):
        q = p.rng("crown%d" % i)
        spin = q.uniform(0, 360)
        drop = [(q.uniform(0.45, 0.75), q.uniform(0.17, 0.27)) for _ in range(2)]
        if p.lod == 2:
            p.add(K.tube([top - UP * 0.2, at], [girth * 0.25, girth * 0.12], 3, tip=False), "mauve", WOOD)
            room = (350 - 60) // len(ends) - 6
            rays = min(leaves, (room - 6) // 4)
            p.add(far_rosette(at, axis, ln * size, rays, spin), lambda v, t, k: shade(0.46 + 0.6 * k + 0.15 * t), LEAF, 0.8, at.y, 0.07,
                  "crown%d" % i)
            if room - 4 * rays >= 6 + 4 * 4:                   # the young leaves as a second star
                p.add(far_rosette(at + axis * 0.1 * ln * size, axis, ln * size * 0.7, min(leaves, (room - 4 * rays - 6) // 4), spin + 180 / leaves),
                      lambda v, t, k: shade(0.45 + 0.6 * k + 0.15 * t), LEAF, 0.8, at.y, 0.07, "crown%d" % i)
            hang = at + direction(spin) * 0.42 - UP * drop[0][0]
            p.add(K.lathe([(0, -1.25), (1.05, -0.2), (0, 0.95)], 3, K.place(hang, UP, 0, drop[0][1])), lambda v, t, k: mix("fruit", "fruit_dark", t),
                  MATTE, 0.5, at.y)
            continue
        # three layers: long hanging leaves, a second ring in the gaps above them, light young ones in the middle
        many = leaves * len(ends)
        for j, g in enumerate(K.rosette(at - axis * 0.05, axis, leaves, ln * size, ln * size * 0.42, p.rng("leaves%d" % i), 24,
                                        p.q(5 if many < 45 else 4, 3 if many < 41 else 2, 0), "broad", 0.16, 0.55, 0.16, 0.16, spin)):
            p.add(g, lambda v, t, k: shade(0.25 + 0.6 * k + 0.15 * t), LEAF, 0.8, at.y, 0.1, "leaf%d-%d" % (i, j))
        for j, g in enumerate(K.rosette(at, axis, leaves, ln * size * 0.8, ln * size * 0.36, p.rng("second%d" % i), 40, p.q(4 if many < 48 else 3, 2, 0), "broad", 0.16, 0.5,
                                        0.17, 0.14, spin + 180 / leaves)):
            p.add(g, lambda v, t, k: shade(0.38 + 0.6 * k + 0.12 * t), LEAF, 0.8, at.y, 0.1, "second%d-%d" % (i, j))
        for j, g in enumerate(K.rosette(at, axis, 5, ln * size * 0.6, ln * size * 0.28, p.rng("young%d" % i), 60, p.q(3, 1, 0), "broad", 0.1, 0.25,
                                        0.18, 0.2, spin + 30)):
            p.add(g, lambda v, t, k: mix("teal_light", "leaf_lime", 0.2 + 0.4 * k), LEAF, 0.8, at.y, 0.08, "young%d-%d" % (i, j))
        for j, (low, size2) in enumerate(drop):                # hanging bulbs
            hang = at + direction(spin + 170 * j) * 0.42 - UP * low
            if p.lod == 0:
                p.add(K.tube([at, hang], [0.035, 0.03], 3, tip=False), "mauve_dark", WOOD, 0.3, at.y)
                prof = [(0, -1.25), (0.42, -0.98), (0.82, -0.6), (1.0, -0.05), (0.8, 0.5), (0.38, 0.8), (0, 0.95)]
            else:
                prof = [(0, -1.25), (0.95, -0.3), (0.7, 0.6), (0, 0.95)]
            p.add(K.lathe(prof, p.q(8, 4, 0), K.place(hang, UP, 0, size2)), lambda v, t, k: mix("fruit", "fruit_dark", t), MATTE, 0.5, at.y)
    p.deform(("displace", 0.3, 1.9, p.species + str(p.variant)))
    p.collider(0, 0, girth * 1.05, neck)


# ------------------------------------------------------------------ spiral tree
def tree_spiral(p):
    """Corkscrew trunk that rolls up at the top like a young fern; lance leaves along the outer side, a wrapping vine."""
    r = p.rng("form")
    H = p.H
    turns = p.pick(1.1, 1.7, 0.7, 2.1, 1.4, 0.9)
    wide = p.pick(0.75, 0.6, 1.2, 0.55, 1.0, 1.4)
    girth = p.pick(0.42, 0.38, 0.48, 0.4, 0.46, 0.4)
    curl = p.pick(1.25, 1.0, 1.5, 0.9, 1.15, 1.6)              # radius of the crozier
    hand = p.pick(1, -1, 1, 1, -1, -1)
    yaw = r.uniform(0, 360)
    h = H - curl * 1.1
    pts = [UP * -0.5]
    for i in range(1, 25):
        s = i / 24
        a = math.radians(yaw) + hand * s * turns * 2 * math.pi
        w = wide * math.sin(math.pi * min(1, s * 0.94 + 0.02)) ** 0.8
        pts.append(Vector((math.sin(a) * w - math.sin(math.radians(yaw)) * 0, h * s, math.cos(a) * w)))
    # crozier: the heading turns ever faster while the steps get shorter
    fwd = pts[-1] - pts[-2]
    fwd.normalize()
    out = Vector((fwd.x, 0, fwd.z))
    out = out.normalized() if out.length > 0.05 else direction(yaw)
    angle, pos = math.asin(max(-1, min(1, fwd.y))), pts[-1]
    for i in range(20):
        step = curl * 0.42 * (0.9 ** i)
        angle -= math.radians(lerp(14, 34, i / 19))
        pos = pos + (out * math.cos(angle) + UP * math.sin(angle)) * step
        pts.append(pos)
    radii = [girth * 1.2, girth, girth * 0.85, girth * 0.7, girth * 0.55, girth * 0.38, girth * 0.22]
    if p.lod < 2:
        path = K.spline(pts, p.q(42, 24, 0))
    else:                                                      # segments where this variant winds and rolls up
        fine = K.spline(pts, 90)
        keep = K.thin(fine, 15)
        path, radii = [fine[i] for i in keep], [K.sample(radii, i / 90) * 1.12 for i in keep]
    m = len(path) - 1
    wood = bark("cap_violet_dark", "mauve", "mauve_light", 1.5, 1.8)
    p.add(K.tube(path, radii, p.q(10, 6, 3), ridges=p.q(3, 0, 0), depth=0.1, twist=420, flare=(1.1, 1.0, 3, 0.6)), wood, WOOD)
    if p.lod < 2:
        p.add(K.roots(4, girth * 0.4, 1.4, p.rng("roots"), p.q(5, 3, 0), p.q(3, 2, 0), 0.35), wood, WOOD)
    if p.lod == 0:
        fr = K.frames(path)                                    # thin vine around the trunk
        ring = []
        for i in range(0, 25):
            q, x, y, _ = fr[1 + i]
            rad = K.sample(radii, (1 + i) / m) * 1.12
            b = i * 0.75
            ring.append(q + x * math.cos(b) * rad + y * math.sin(b) * rad)
        p.add(K.tube(ring, [0.07, 0.06, 0.03], 3), lambda v, t, k: mix("vine", "leaf", t), LEAF)
    # leaves in pairs along the back of the curve
    shade = ramp("leaf_deep", "teal_dark", "teal", "teal_light", "leaf_lime")
    dense = K.spline(pts, 90)
    girths = [girth * 1.2, girth, girth * 0.85, girth * 0.7, girth * 0.55, girth * 0.38, girth * 0.22]
    fr = K.frames(dense)
    axis_y = [sum((dense[max(0, min(90, i + o))] for o in range(-8, 9)), Vector()) / 17 for i in range(91)]
    count = p.pick(34, 38, 36, 38, 34, 36)
    shown = p.q(count, count, 28)                              # the far LOD leaves pairs out, the others stay
    for i in (j * count // shown for j in range(shown)):
        s = lerp(0.24, 0.97, (i + 0.5) / count)
        q = p.rng("leaf%d" % i)
        j = int(s * 90)
        c, x, y, t = fr[j]
        back = c - axis_y[j]
        back = back - t * back.dot(t)
        back = back.normalized() if back.length > 0.02 else x
        side = t.cross(back)
        ln = p.pick(1.9, 1.7, 2.2, 1.6, 2.0, 2.3) * math.sin(math.pi * (0.18 + 0.78 * s)) ** 0.7
        rad = K.sample(girths, s) * p.q(0.7, 0.7, 0.3)
        for sgn in (-1, 1):
            along = (side * sgn * 0.9 + back * q.uniform(0.35, 0.75) + t * 0.35 + UP * 0.1).normalized()
            up, long = (back + UP * 0.5).normalized(), ln * q.uniform(0.85, 1.15)
            if p.lod < 2:
                g = K.leaf(c + along * rad, along, up, long, ln * 0.37, p.q(5, 3, 0), "lance", 0.12, 0.42, 0.15)
            else:
                tip = along + up * 0.1 - UP * 0.42              # straight to the tip of the bent leaf
                g = K.flake(c + along * rad, tip, up, long * tip.length, ln * 0.46, 0.15)
            p.add(g, lambda v, tt, k: shade(0.12 + 0.62 * s + 0.2 * k), LEAF, 0.9, c.y, 0.09, "l%d%d" % (i, sgn))
        along = (back + t * q.uniform(-0.2, 0.5) + side * q.uniform(-0.45, 0.45) + UP * 0.15).normalized()
        long = ln * q.uniform(0.6, 0.8)
        if p.lod < 2 and i % 2 == 0:                           # shorter ones on the ridge close the gap between the two rows
            g = K.leaf(c + along * rad, along, (t * -1 + UP * 0.6).normalized(), long, ln * 0.3, p.q(4, 1, 0), "lance", 0.12, 0.4, 0.15)
            p.add(g, lambda v, tt, k: shade(0.2 + 0.62 * s + 0.2 * k), LEAF, 0.9, c.y, 0.09, "ridge%d" % i)
    bud = path[-1]
    size = p.pick(0.34, 0.28, 0.4, 0.26, 0.32, 0.42)
    p.add(K.blob(bud, size, p.rng("bud"), p.q(2, 1, 0), 0.05) if p.lod < 2 else K.lathe([(0, -size), (size, 0), (0, size)], 4, K.place(bud)),
          lambda v, t, k: mix("fruit_dark", "fruit", k), MATTE, 0.2, bud.y)
    if p.lod == 2:
        for j in range(3):
            p.add(K.flake(UP * 0.2, direction(120 * j + yaw, 20), UP, 2.0, 0.9), ramp("teal_dark", "teal", "teal_light")(0.45), LEAF, 0.6, None,
                  0.1, "foot%d" % j)
    else:                                                      # rosette around the foot
        for j, g in enumerate(K.rosette(UP * 0.25, UP, 7, 2.3, 0.6, p.rng("foot"), 48, p.q(4, 2, 1), "lance", 0.1, 0.5, 0.15, 0.25)):
            p.add(g, lambda v, t, k: ramp("teal_dark", "teal", "teal_light")(0.2 * t + 0.6 * k), LEAF, 0.6, None, 0.1, "foot%d" % j)
    p.deform(("displace", 0.25, 2.0, p.species + str(p.variant)))
    p.collider(0, 0, girth * 1.2 + wide * 0.35, h * 0.6)


# ------------------------------------------------------------------ mangrove
def mangrove(p):
    """Trunk on high arched stilt roots, dense domed olive crown, aerial roots hanging from the limbs."""
    r = p.rng("form")
    H = p.H
    knee = p.pick(1.9, 1.5, 2.3, 1.7, 2.6, 1.4)
    stilts = p.pick(8, 7, 9, 6, 8, 10)
    reach = p.pick(1.9, 1.6, 2.2, 2.0, 1.7, 2.1)
    girth = p.pick(0.34, 0.38, 0.32, 0.40, 0.34, 0.42)
    lean = p.pick(0.4, 1.0, 0.2, 1.4, 0.6, 0.3)
    limbs = p.pick(4, 3, 5, 4, 3, 5)
    yaw = r.uniform(0, 360)
    d = direction(yaw)
    fork = lerp(knee, H, p.pick(0.38, 0.45, 0.3, 0.4, 0.42, 0.3))
    hub, top = UP * knee, d * lean * 0.8 + UP * fork
    wood = bark("bark_dark", "ash_dark", "ash", 2.0)

    def wet(v, t, k):
        """Roots darken and turn green towards the old waterline."""
        return mix(mix("olive_dark", "olive", k), wood(v, t, k), K.clamp01((v.y - 0.35) / 0.6))
    p.add(K.tube(K.spline([hub - UP * 0.35, hub.lerp(top, 0.5) + direction(yaw + 90) * 0.15, top + UP * 0.05], p.q(6, 3, 2)),
                 [girth * 0.8, girth * 1.15, girth * 0.9, girth * 0.85], p.q(10, 8, 5), ridges=p.q(5, 0, 0), depth=0.1, base=p.lod < 2, tip=p.lod < 2),
          wood, WOOD)
    shown = p.q(stilts, stilts, min(stilts, 8 if limbs > 4 else 9))
    for i in (j * stilts // shown for j in range(shown)):      # the far LOD leaves stilts out, the others stay
        q = p.rng("stilt%d" % i)
        a = yaw + 360 * i / stilts + q.uniform(-16, 16)
        o, s = direction(a), direction(a + 90) * q.uniform(-0.35, 0.35)
        out = reach * q.uniform(0.6, 1.15)
        start = hub + UP * q.uniform(-0.25, 0.75) + o * girth * 0.35
        thick = girth * q.uniform(0.34, 0.5) * (stilts / shown) ** 0.5
        pts = K.spline([start, start + o * out * 0.45 - UP * knee * 0.08, UP * knee * 0.45 + o * out * 0.86 + s * 0.6, o * out + s - UP * 0.5],
                       p.q(6, 4, 2))
        p.add(K.tube(pts, [thick * 1.25, thick, thick * 0.8, thick * 0.65], p.q(7, 4, 3), tip=False, base=p.lod == 0), wet, WOOD)
        if p.lod < 2 and i % 2 == 0:                          # second arch from the knee of the root
            b = a + q.choice((-1, 1)) * q.uniform(35, 60)
            c = pts[p.q(3, 2, 0)]
            p.add(K.tube(K.spline([c, c + direction(b) * 0.4 - UP * 0.15, direction(b) * 0.75 + Vector((c.x, -0.5, c.z))], p.q(3, 2, 0)),
                         [thick * 0.6, thick * 0.5, thick * 0.4], p.q(4, 3, 0), tip=False, base=p.lod == 0), wet, WOOD)
    nodes, edges, pads = [(top - UP * 0.3, girth * 0.75), (top + UP * 0.05, girth * 0.75)], [(0, 1)], []
    size = p.pick(1.75, 1.9, 1.6, 2.0, 1.6, 1.8)
    for i in range(limbs):
        a = yaw + 360 * i / limbs + r.uniform(-20, 20)
        out = p.pick(1.7, 1.5, 2.0, 1.9, 1.4, 2.1) * r.uniform(0.85, 1.15)
        end = top + direction(a) * out + UP * (H - fork - 1.3) * r.uniform(0.3, 0.75)
        n = len(nodes)
        nodes += [(top.lerp(end, 0.5) + direction(a) * out * 0.12 - UP * 0.1, girth * 0.42), (end, girth * 0.2)]
        edges += [(1, n), (n, n + 1)]
        pads.append((end - UP * 0.15, size * r.uniform(0.85, 1.05), 1.25, a))
    crown = top * 1.0 + UP * (H - fork - 1.35)
    nodes.append((crown, girth * 0.25))
    edges.append((1, len(nodes) - 1))
    pads.append((crown, size * 1.15, 1.4, yaw))
    if p.lod < 2:
        p.add(K.skin(nodes, edges, 1, p.q(360, 160, 0)), wood, WOOD)
    else:                                                      # the trunk has to reach the crown, wherever it leans
        p.add(K.tube([top - UP * 0.1, crown + UP * 0.3], [girth * 0.8, girth * 0.4], 3, tip=False), wood, WOOD)
    for i, (c, rad, thick, a) in enumerate(pads):
        g = p.rng("pad%d" % i)
        shade = ramp(*g.choice((("olive_dark", "olive", "olive_light"), ("leaf_deep", "olive", "olive_light"),
                                ("leaf_dark", "leaf_mid", "olive_light"))))
        few = limbs < 5
        tilt = (UP + direction(a) * 0.12).normalized()
        pad = K.Canopy(c, rad * 1.04, rad * 0.94, thick, g, 5, tilt, a, p.q(0.1, 0.1, 0.0), peak=0.1)
        p.add(pad.mesh(p.pick("near", "mid", "far"), p.q(38, 38, 13) if few else p.q(30, 30, 10)), lambda v, t, k: shade(k), LEAF, 0.3, c.y, 0.06, "pad%d" % i)
        dome = K.Canopy(c + tilt * thick * 0.55, rad * 0.66, rad * 0.6, thick * 0.66, g, 4, tilt, a + 30, 0.12, peak=0.1)
        if p.lod == 2:
            continue
        p.add(dome.mesh("mid", p.q(22, 12, 0), False), lambda v, t, k: shade(0.3 + 0.75 * k), LEAF, 0.3, c.y, 0.06, "dome%d" % i)
        if p.lod == 0:
            p.add(pad.frill(0.88, 36 if few else 30), lambda v, t, k: shade(k), LEAF, 0.3, c.y, 0.06, "frill%d" % i)
            if few:
                p.add(dome.frill(0.8, 24), lambda v, t, k: shade(0.3 + 0.75 * k), LEAF, 0.3, c.y, 0.06, "dome%d" % i)
            for j in range(5):                                 # leaves below, which break up the folds
                at = c + direction(72 * j + g.uniform(-25, 25)) * rad * g.uniform(0.35, 0.7) + UP * 0.1
                p.add(K.chip(at, direction(72 * j + g.uniform(-60, 60), g.uniform(-45, -15)), UP, rad * g.uniform(0.28, 0.4), rad * g.uniform(0.18, 0.24), 0.2),
                      lambda v, t, k: shade(0.12 + 0.35 * k), LEAF, 0.6, c.y, 0.1, "low%d.%d" % (i, j))
        g = p.rng("aerial%d" % i)
        for j in range(2 if few else 1):                       # aerial roots
            at = c + direction(a + g.uniform(-70, 70)) * rad * g.uniform(0.3, 0.6) + UP * 0.12
            p.add(K.tube(K.hang(at, g.uniform(0.9, 0.62 * c.y), g, 0.06, p.q(3, 2, 0)), [0.05, 0.04, 0.045, 0.02], 3), "ash_dark", WOOD, 1.0, c.y)
    p.deform(("displace", 0.32, 1.7, p.species + str(p.variant)))
    p.collider(0, 0, reach * 0.55, knee * 1.05)
    p.collider(0, 0, girth * 1.3, fork)


# ------------------------------------------------------------------ vine arch
def vine_arch(p):
    """Twisted woody vines growing over from one root to another, big enough to walk through; leaves, blossoms, curtains."""
    r = p.rng("form")
    H = p.H
    span = p.pick(4.6, 5.6, 4.0, 6.0, 5.0, 5.3)
    skew = p.pick(0.0, 0.7, -0.5, 0.4, -0.8, 0.2)              # the crest leans to one side
    bow = p.pick(0.4, -0.5, 0.8, 0.2, -0.7, 0.5)               # sideways swing
    strands = p.pick(3, 2, 3, 3, 2, 3)
    girth = p.pick(0.24, 0.32, 0.22, 0.26, 0.34, 0.25)
    half = span / 2
    crest = H - girth - 0.35
    spine = K.spline([Vector((-half, -0.5, 0)), Vector((-half * 0.98, crest * 0.4, bow * 0.3)), Vector((-half * 0.55 + skew * 0.5, crest * 0.86, bow)),
                      Vector((skew, crest, bow * 0.6)), Vector((half * 0.6 + skew * 0.4, crest * 0.84, -bow * 0.5)),
                      Vector((half * 0.97, crest * 0.4, -bow * 0.4)), Vector((half, -0.5, 0))], 48)
    fr = K.frames(spine)
    wood = bark("vine_dark", "bark", "ash", 2.0, 1.1)
    for i in range(strands):
        turns = p.pick(1.6, 1.2, 2.2, 1.4, 1.5, 1.9)
        steps = p.q(24, 12, 8)
        pts = []
        for j in range(steps + 1):
            c, x, y, _ = fr[round(48 * j / steps)]
            a = 2 * math.pi * (i / strands + turns * j / steps)
            w = girth * (1.0 + 0.9 * abs(2 * j / steps - 1) ** 4)
            pts.append(c + x * math.cos(a) * w + y * math.sin(a) * w)
        k0 = girth * (0.95 if i == 0 else 0.68)
        p.add(K.tube(pts, [k0 * 1.6, k0 * 1.05, k0 * 0.85, k0 * 0.75, k0 * 0.85, k0 * 1.05, k0 * 1.6], p.q(8, 5, 3 if i else 4), ridges=p.q(0, 0, 0), tip=False),
              wood, WOOD, 0.0)
        if p.lod == 2 and i == 1:
            break
    if p.lod < 2:
        for sx in (-1, 1):
            g = K.roots(4, girth * 0.7, 1.1, p.rng("roots%d" % sx), p.q(5, 3, 0), p.q(3, 2, 0), 0.4)
            p.add(g.move((sx * half, 0, 0)), wood, WOOD)
    shade = ramp("leaf_deep", "leaf_mid", "leaf", "leaf_lime")
    # leaves along the back: one leaf pair repeated by Array and bent over the arch by Curve
    q = p.rng("leaves")
    lines = p.q(3, 3, 2)
    for i in range(lines):
        off = [(-0.6, 0.35), (0.6, 0.35), (0.0, 0.8)][i]
        line = [c + UP * girth * (0.6 + off[1] if p.lod < 2 else 0.7) + (UP.cross(t).normalized() if abs(t.y) < 0.98 else Vector((0, 0, 1))) * off[0] * girth * 1.6
                for c, x, y, t in fr[5:44]]
        big = q.uniform(0.95, 1.2) * p.q(1, 1, 1.2)
        pair = K.join([K.leaf((0, 0, 0), (sx, 0.45 + 0.3 * sx * (i - 1), 0.5), UP, big, big * 0.6, p.q(4, 2, 0), "broad", 0.1, 0.5) if p.lod < 2 else
                       K.flake((0, 0, 0), (sx, 0.2 + 0.3 * sx * (i - 1), 0.5), UP, big * 0.95, big * 0.66, 0.15) for sx in (-1, 1)])
        p.add(K.along_curve(pair, line, p.q(16, 16, 12)), lambda v, t, k: shade(0.15 + 0.4 * k + 0.25 * t + 0.35 * (0.5 + 0.5 * math.sin(v.x * 5 + v.y * 3))),
              LEAF, 0.5, None, 0.06, "line%d" % i)
    for i in range(p.pick(6, 7, 5, 8, 6, 7) if p.lod < 2 else 0):    # curtains
        g = p.rng("curtain%d" % i)
        c = fr[int(lerp(12, 37, (i + g.uniform(0.2, 0.8)) / 8))][0]
        ln = g.uniform(0.9, 1.7) if i % 3 else g.uniform(0.5, 1.0)
        ln = min(ln, c.y - 1.2)
        if ln < 0.35:
            continue
        pts = K.hang(c + direction(g.uniform(0, 360)) * girth * 0.5, ln, g, 0.10, p.q(3, 1, 1))
        p.add(K.tube(pts, [0.045, 0.035, 0.015], 3), "vine", LEAF, 1.0, c.y)
        if p.lod < 2:
            for j in range(p.q(5, 5, 0)):
                at = pts[0].lerp(pts[-1], (j + 0.8) / 5.2)
                b = g.uniform(0, 360)
                p.add((K.flake if p.lod else K.chip)(at, direction(b, -35), UP, g.uniform(0.3, 0.45), 0.24), lambda v, t, k: shade(0.5 + 0.5 * k),
                      LEAF, 1.0, c.y, 0.1, "c%d-%d" % (i, j))
    blossoms = p.pick(6, 5, 8, 6, 9, 5)
    shown = p.q(blossoms, blossoms, 5)
    for i in (j * blossoms // shown for j in range(shown)):    # blossoms
        g = p.rng("blossom%d" % i)
        c, x, y, t = fr[int(lerp(7, 41, (i + g.uniform(0.1, 0.9)) / 9 * 1.0))]
        face = (UP * 0.8 + direction(g.uniform(0, 360))).normalized()
        at = c + face * girth * 1.9
        s = g.uniform(0.42, 0.62)
        if p.lod < 2:
            for j, b in enumerate(K.rosette(at, face, 5, s, s * 0.7, g, 20, p.q(3, 1, 0), "round", 0.05, 0.05, 0.2, 0.1)):
                p.add(b, lambda v, tt, k: mix("blossom", "blossom_light", tt), MATTE, 0.4, c.y, 0.05, "petal%d.%d" % (i, j))
            if p.lod == 0:
                p.add(K.blob(at + face * s * 0.12, s * 0.2, g, 1, 0), "fruit", MATTE, 0.2, c.y)
            else:
                p.add(K.lathe([(0, 0), (s * 0.2, s * 0.1), (0, s * 0.3)], 3, K.place(at, face)), "fruit", MATTE, 0.2, c.y)
        else:
            p.add(K.lathe([(0, -s * 0.1), (s, 0), (0, s * 0.35)], 4, K.place(at, face)), lambda v, tt, k: mix("blossom_dark", "blossom", 0.3 + 0.7 * tt), MATTE,
                  0.3, c.y)
    p.deform(("displace", 0.22, 1.1, p.species + str(p.variant)))
    for sx in (-1, 1):
        p.collider(sx * half, 0, girth * 2.0, crest * 0.55)


SPECIES = {
    "Tree_Umbrella": dict(build=tree_umbrella, category="tree", height=(9, 14), heights=(10.5, 12.5, 9.2, 14.0, 9.8, 11.6),
                          trunk_radius=0.62, blocks=True),
    "Tree_Bulb": dict(build=tree_bulb, category="tree", height=(6, 9), heights=(7.4, 8.4, 6.2, 9.0, 7.0, 7.8), trunk_radius=1.0, blocks=True),
    "Tree_Spiral": dict(build=tree_spiral, category="tree", height=(8, 12), heights=(9.4, 11.0, 8.2, 12.0, 10.0, 8.8), trunk_radius=0.55,
                        blocks=True),
    "Shroom_Giant": dict(build=shroom_giant, category="shroom", height=(5, 8), heights=(6.4, 5.4, 7.6, 7.0, 5.2, 6.0), trunk_radius=0.6,
                         blocks=True),
    "Shroom_Tower": dict(build=shroom_tower, category="shroom", height=(6, 10), heights=(7.0, 8.6, 9.2, 10.0, 6.2, 8.0), trunk_radius=0.55,
                         blocks=True),
    "Shroom_Shelf": dict(build=shroom_shelf, category="shroom", height=(2, 4), heights=(3.0, 3.4, 2.2, 4.0, 3.7, 2.6), trunk_radius=0.7,
                         blocks=True),
    "Mangrove": dict(build=mangrove, category="tree", height=(5, 7), heights=(6.0, 5.4, 7.0, 6.4, 6.8, 5.1), trunk_radius=1.0, blocks=True),
    "Vine_Arch": dict(build=vine_arch, category="vine", height=(3, 5), heights=(3.8, 4.4, 3.3, 5.0, 3.6, 4.1), trunk_radius=0.5, blocks=True),
}
