"""Planet Harvest · large plants of the seabed: giant kelp, fan coral, organ-pipe coral.

They are found when a sea is drained, so every shape carries itself: stiff arching blades on thick stalks, no form that needs
the water. Same rules as baeume.py (p.pick per variant, p.q per LOD, random numbers drawn before the code branches on p.lod).
Everything is a closed body; luminous parts (GLOW) are bodies of their own, because the class must not blend inside a triangle.
"""
import heapq
import math

from mathutils import Matrix, Vector, geometry, noise
from mathutils.bvhtree import BVHTree

import p_kit as K
from p_kit import GLOW, LEAF, MATTE, UP, WOOD, bark, clamp01, direction, lerp, mix, ramp

for _name, _hex in {
    "kelp_stalk_dark": "#5A2F48", "kelp_stalk": "#9C5444", "kelp_stalk_light": "#E09A5A",
    "kelp_deep": "#A05A20", "kelp": "#D98E22", "kelp_gold": "#F7BE3C", "kelp_light": "#FFEC94",
    "kelp_glow": "#34DDA2", "kelp_glow_light": "#B8FFD8",
    "fan_red_dark": "#8E1F3C", "fan_red": "#E5383F", "fan_red_light": "#FF8A4E", "fan_tip": "#FFEDB4",
    "fan_mag_dark": "#7A1D6B", "fan_mag": "#D9378F", "fan_mag_light": "#FF86B8",
    "fan_org_dark": "#A83A1E", "fan_org": "#F47A24", "fan_org_light": "#FFC24A",
    "fan_vio_dark": "#43268A", "fan_vio": "#7B4BDC", "fan_vio_light": "#BE9EFF",
    "organ_dark": "#46296E", "organ": "#8347B4", "organ_light": "#C68AE6", "organ_rim": "#FFD3E4",
    "organ_red_dark": "#6A2048", "organ_red": "#B83A6C", "organ_red_light": "#F088A0",
    "organ_blue_dark": "#243A86", "organ_blue": "#3F68CC", "organ_blue_light": "#8FBBF6",
    "crust": "#8C7F9C", "crust_light": "#D6C3B4", "crust_dark": "#54486A",
    "organ_glow": "#35DDF2", "organ_glow_light": "#C4FFFA",
}.items():
    K.PALETTE.setdefault(_name, K.hexc(_hex))


# ------------------------------------------------------------------ helpers
def loft(rings, start=None, end=None):
    """Closed skin over rings of (position, t, k) with the same count, wound like K.tube. start / end = (position, t, k) of
    the closing points."""
    g = K.Geo()

    def put(q):
        g.v.append(Vector(q[0]))
        g.t.append(q[1])
        g.k.append(clamp01(q[2]))
        return len(g.v) - 1
    idx = [[put(q) for q in ring] for ring in rings]
    n = len(idx[0])
    for a, b in zip(idx, idx[1:]):
        g.f += [(a[j], a[(j + 1) % n], b[(j + 1) % n], b[j]) for j in range(n)]
    if start:
        e = put(start)
        g.f += [(idx[0][(j + 1) % n], idx[0][j], e) for j in range(n)]
    if end:
        e = put(end)
        g.f += [(idx[-1][j], idx[-1][(j + 1) % n], e) for j in range(n)]
    return g


def spindle(at, axis, r, low, high, n=4, spin=0.0):
    """Smallest closed bud (2n triangles): a double cone from -low to +high along the axis."""
    return K.lathe([(0, -low), (r, 0), (0, high)], n, K.place(at, axis, spin))


def pear(at, axis, r, length, n, rows, spin=0.0):
    """Gas bladder: closed, starts at `at` and ends `length` further along the axis, widest in the upper half."""
    if rows < 3:
        prof = [(0, 0), (r, length * 0.55), (0, length)]
    else:
        prof = [(0, 0)]
        for i in range(1, rows):
            s = i / rows
            prof.append((r * math.sin(math.pi * s ** 1.25) ** 0.72, length * s))
        prof.append((0, length))
    return K.lathe(prof, n, K.place(at, axis, spin))


FROND = [0.30, 0.72, 1.0, 1.0, 0.92, 0.80, 0.62, 0.36, 0.0]


def frond(base, along, up, length, width, seg, level, lift, droop, sway, ruffle, phase):
    """Thick kelp blade with a raised midrib, a waved and notched margin. level 0: six points a section (12 triangles a
    segment), 1: four (8), 2: three (6). The wave has its crests on every second row of level 0 = every row of level 1,
    so both levels have the same margin."""
    along = Vector(along).normalized()
    up = Vector(up)
    up = (up - along * up.dot(along)).normalized()
    side = along.cross(up)
    base = Vector(base)

    def at(s):
        return (base + along * (length * s) + up * (lift * length * math.sin(math.pi * 0.75 * s))
                + side * (sway * length * s * s) - UP * (droop * length * s * s))
    rings, waves = [], []
    for i in range(seg):
        s = i / seg
        c = at(s)
        tan = (at(s + 0.02) - at(s - 0.02)).normalized()
        sd = (side - tan * side.dot(tan)).normalized()       # not from `up`: a hanging tip runs against it
        u = sd.cross(tan).normalized()
        w = width * 0.5 * K.sample(FROND, s)
        x = s * 12                                            # twelve rows of level 0
        wave = math.cos(math.pi * x / 2 + phase * math.pi)
        grow = min(1.0, s * 4)
        a, b = ruffle * width * wave * grow, -ruffle * width * wave * grow
        notch = 0.07 * wave * grow
        wl, wr = w * (1 + notch), w * (1 - notch)
        cup = 0.07 * w
        waves.append(a)                                       # height of the left margin; the right one is its negative
        l, r = c - sd * wl + u * (a + cup), c + sd * wr + u * (b + cup)
        th = 0.085 * width * (1 - 0.4 * s)
        if level == 0:
            ring = [(l, s, 0.72 + 0.2 * wave), (c - u * th, s, 0.1), (r, s, 0.72 - 0.2 * wave),
                    (c + sd * wr * 0.42 + u * (th * 0.30 + (b + cup) * 0.42), s, 0.34), (c + u * th * 1.5, s, 1.0),
                    (c - sd * wl * 0.42 + u * (th * 0.30 + (a + cup) * 0.42), s, 0.34)]
        elif level == 1:
            ring = [(l, s, 0.62), (c - u * th, s, 0.1), (r, s, 0.62), (c + u * th * 1.5, s, 0.8)]
        else:
            ring = [(l, s, 0.48), (r, s, 0.48), (c + u * th * 1.6, s, 0.62)]
        rings.append(ring[::-1])
    tip = at(1.0)
    margin = ((3, 5), (1, 3), (1, 2))[level]

    def split(g):
        """Cuts the twisted faces on both sides of the margin along the same diagonal, otherwise the upper side dips through
        the lower one."""
        n, out = len(rings[0]), []
        for q in g.f:
            if len(q) < 4:
                out.append(q)
                continue
            a, b, c, d = q                                    # a, b: this row, c, d: the next one
            first = a % n in margin
            if first and b % n in margin:                     # flat underside of level 2: the diagonal that bulges down
                first = waves[c // n] - waves[a // n] < 0
            out += [(a, b, c), (a, c, d)] if first else [(a, b, d), (b, c, d)]
        g.f = out
        return g
    first = rings[0]
    mid = sum((q[0] for q in first), Vector()) / len(first)
    if level == 2:
        g = loft(rings, None, (tip, 1.0, 0.5))
        g.f.append((2, 1, 0))
        return split(g)
    return split(loft(rings, (mid - along * width * 0.05, 0.0, 0.2), (tip, 1.0, 0.5)))


def walk(points, s):
    """(position, tangent) at the share s of a dense polyline."""
    x = clamp01(s) * (len(points) - 1)
    i = min(int(x), len(points) - 2)
    return points[i].lerp(points[i + 1], x - i), (points[i + 1] - points[i]).normalized()


# ------------------------------------------------------------------ giant kelp
def kelp_claws(p, foot, stalk, girth, count, reach, tag, wood, shown):
    """Holdfast: arms that leave the stalk, arch outwards and dig in like claws; every second one starts lower and is short."""
    foot = Vector(foot)

    def inside(y):                                            # middle of the stalk at the height y
        return next((a.lerp(b, (y - a.y) / (b.y - a.y)) for a, b in zip(stalk, stalk[1:]) if a.y <= y < b.y), foot)
    for i in range(count):
        r = p.rng("%s%d" % (tag, i))
        a = 360 * i / count + r.uniform(-12, 12)
        far = reach * (1.0 if i % 2 == 0 else 0.66) * r.uniform(0.88, 1.12)
        high = (1.25 if i % 2 == 0 else 0.7) * r.uniform(0.85, 1.15) * (girth / 0.42) ** 0.5
        d, e = direction(a), direction(a + 90) * r.uniform(-0.22, 0.22) * far
        thick = girth * (0.44 if i % 2 == 0 else 0.34)
        fork = r.choice((-1, 1))
        if p.lod == 2 and i not in shown:
            continue
        hip = inside(high)
        hip = Vector((hip.x - foot.x, 0, hip.z - foot.z))
        ctrl = [foot + hip + UP * (high + 0.12), foot + hip * 0.8 + d * (girth * 0.9 + far * 0.18) + UP * high * 0.98,
                foot + d * far * 0.74 + e * 0.6 + UP * high * 0.42, foot + d * far + e - UP * 0.5]
        path = K.spline(ctrl, p.q(5, 4, 2))
        p.add(K.tube(path, [thick * 0.9, thick, thick * 0.72, thick * 0.45, thick * 0.2], p.q(6, 4, 3), ridges=p.q(3, 0, 0), depth=0.1, base=p.lod == 0 and p.variant != 4), wood,
              WOOD)
        if p.lod == 0 and i % 2 == 0:                                        # side toe
            at, tan = walk(path, 0.55)
            q = at + (d * 0.55 + direction(a + 90) * fork) * far * 0.34
            p.add(K.tube(K.spline([at - tan * 0.05, at.lerp(q, 0.55) + UP * 0.05, Vector((q.x, -0.4, q.z))], 3),
                         [thick * 0.5, thick * 0.42, thick * 0.12], 4), wood, WOOD)


def kelp_giant(p):
    """Stalks with a claw holdfast; every blade hangs on its own luminous gas bladder."""
    r = p.rng("form")
    H, v = p.H, p.variant
    p.sharp = 72.0
    yaw = r.uniform(0, 360)
    d, e = direction(yaw), direction(yaw + 90)
    wood = bark("kelp_stalk_dark", "kelp_stalk", "kelp_stalk_light", 1.5)
    stalks = []                                               # (control points, girth, claws, reach, blades)
    # a blade: (share of the stalk, yaw, length, width, pitch, droop, size of the bladder)
    if v == 1:                                                # one tall stalk in a slow S, blades in a spiral all the way
        ctrl = [UP * -0.5, d * 0.35 + UP * H * 0.22, d * -0.35 + e * 0.3 + UP * H * 0.5, d * 0.45 + UP * H * 0.72, d * 0.1 + UP * H * 0.88]
        blades = [(lerp(0.25, 0.97, i / 14), yaw + i * 137.5, lerp(5.3, 3.2, i / 14), lerp(1.40, 1.05, i / 14), lerp(26, 60, i / 14),
                   lerp(0.92, 0.50, i / 14), lerp(0.38, 0.27, i / 14)) for i in range(15)]
        stalks.append((ctrl, 0.38, 8, 1.75, blades))
    elif v == 2:                                              # two stalks wound around each other
        for k in (0, 1):
            top = H * (0.86 if k == 0 else 0.70)
            ctrl = [direction(yaw + 180 * k + 250 * s) * (0.72 - 0.30 * s) + UP * (top * s - 0.5 * (1 - s)) for s in (j / 7 for j in range(8))]
            n = 8 if k == 0 else 7
            blades = [(lerp(0.34, 0.97, i / (n - 1)), yaw + 180 * k + 250 * lerp(0.34, 0.97, i / (n - 1)) + (-42 if i % 2 else 42),
                       lerp(4.5, 2.8, i / (n - 1)), lerp(1.3, 1.0, i / (n - 1)), lerp(28, 62, i / (n - 1)), lerp(0.90, 0.42, i / (n - 1)), 0.31)
                      for i in range(n)]
            stalks.append((ctrl, 0.31, 5, 1.7, blades))
    elif v == 3:                                              # bull kelp: one huge float on top, long blades pour out of it
        ctrl = [UP * -0.5, d * 0.18 + UP * H * 0.25, d * 0.1 - e * 0.15 + UP * H * 0.5, UP * H * 0.70]
        blades = [(0.36 + 0.13 * i, yaw + 70 + i * 150, 2.6, 0.95, 30, 0.5, 0.27) for i in range(3)]
        stalks.append((ctrl, 0.44, 10, 1.9, blades))
    elif v == 4:                                              # grove of three, stepped in height
        for k, (h, out, n) in enumerate(((0.89, 0.35, 7), (0.63, 0.95, 5), (0.40, 1.0, 4))):
            q = direction(yaw + 125 * k)
            ctrl = [q * out * 0.55 - UP * 0.5, q * out * 0.85 + UP * H * h * 0.3, q * out * 1.0 + UP * H * h * 0.65, q * out * 1.75 + UP * H * h]
            blades = [(lerp(0.40, 0.97, i / (n - 1)), yaw + 125 * k + i * 137.5, lerp(5.4, 3.4, i / (n - 1)) * (0.7 if k == 2 else 0.88 if k else 1),
                       lerp(1.45, 1.1, i / (n - 1)), lerp(25, 60, i / (n - 1)), lerp(0.90, 0.45, i / (n - 1)), 0.34) for i in range(n)]
            stalks.append((ctrl, 0.36 - 0.05 * k, 4, 1.45, blades))
    elif v == 5:                                              # crook: the stalk bows over, blades hang from it like a mane
        yaw = 75.0
        d, e = direction(yaw), direction(yaw + 90)
        ctrl = [UP * -0.5 - d * 1.2, UP * H * 0.28 - d * 1.55, UP * H * 0.62 - d * 1.15, UP * H * 0.88 + d * 0.0, UP * H * 0.95 + d * 1.5,
                UP * H * 0.83 + d * 2.7]
        blades = [(lerp(0.36, 0.985, i / 14), yaw + (72 if i % 2 else -72) * (1.12 if i // 2 % 2 else 0.8) + (180 if i in (2, 5) else 0),
                   lerp(2.8, 4.0, math.sin(i / 14 * 3.0)), 1.2, lerp(36, -4, i / 14) + (20 if i // 2 % 2 else 0), 0.78, 0.31) for i in range(15)]
        stalks.append((ctrl, 0.40, 8, 1.8, blades))
    else:                                                     # storeys: whorls of blades like a pagoda
        ctrl = [UP * -0.5, e * 0.12 + UP * H * 0.3, d * 0.15 + UP * H * 0.62, UP * H * 0.88]
        blades = []
        for k in range(4):
            n = (5, 5, 4, 3)[k]
            blades += [((0.36, 0.58, 0.78, 0.96)[k], yaw + 360 * i / n + 36 * k, (4.1, 3.5, 2.9, 2.2)[k], (1.5, 1.35, 1.2, 0.95)[k],
                        (20, 24, 30, 58)[k], (0.42, 0.40, 0.36, 0.14)[k], (0.38, 0.35, 0.31, 0.26)[k]) for i in range(n)]
        stalks.append((ctrl, 0.38, 8, 1.7, blades))

    shade = ramp("kelp_deep", "kelp", "kelp_gold", "kelp_light")
    glow = ramp("kelp_glow", "kelp_glow", "kelp_glow_light")
    total = sum(len(q[4]) for q in stalks) + (11 if v == 3 else len(stalks))
    if p.lod < 2:
        p.add(K.blob(d * (-1.2 if v == 5 else 0.0) - UP * 0.12, (1.0, 0.5, 1.0), p.rng("mound"), p.q(1, 0, 0), 0.16), bark("crust_dark", "crust", "crust_light", 1.1), MATTE)
    full = total < 17                                         # with many blades every part gets a little less
    floats = 0                                                # bladders the far level can pay for

    def blade(tag, at, yw, length, width, pitch, droop, size, seat, number):
        """Stem, bladder and blade in one line. seat = radius of the stalk there."""
        q = p.rng(tag)
        yw += q.uniform(-9, 9)
        length *= q.uniform(0.92, 1.1)
        droop *= q.uniform(0.9, 1.12)
        sway, phase, spin = q.uniform(-0.16, 0.16), q.choice((0, 1)), q.uniform(0, 360)
        out = direction(yw, pitch)
        neck = at + direction(yw, pitch * 0.5) * (seat + size * 0.55)
        body = 1.75 * size
        many = len([None for q in stalks for _ in q[4]])
        bare = p.lod == 2 and number * floats // many == (number + 1) * floats // many
        if p.lod < 2:                                         # stem with a cup that holds the bladder
            p.add(cup(at, neck, out, size, p.q(5 if full else 4, 4 if full else 3, 0), p.lod), wood, WOOD, 0.1, at.y)
        if not bare:
            root = neck if p.lod < 2 else at                  # the far level has no stem: the bladder sits on the stalk
            line2 = neck + out * body - root
            p.add(pear(root, line2, size * p.q(1, 1.04, 1.25), line2.length, p.q(8 if full else 7, 5, 3), p.q(5, 3, 2), spin),
                  lambda w, t, k: glow(t), GLOW, 0.15, at.y)
        up = direction(yw + 180, 90 - pitch)
        start = neck + out * body * (0.80 if p.lod < 2 else 0.55)
        if bare:
            start, length = at, length + (start - at).length * 0.8
        p.add(frond(start, out, up, length, width, p.q(12 if full and v != 2 else 10 if v == 2 else 8, 6, 2), 2 if p.lod and not full else p.lod, 0.16, droop, sway, 0.11, phase),
              lambda w, t, k: shade(0.24 + 0.46 * k + 0.32 * t), LEAF, 0.8, at.y, 0.07, tag)

    def cup(at, neck, out, size, n, lod):
        """Stem from the stalk that opens into a calyx around the lower third of the bladder. Closed."""
        fr = K.frames([at, at.lerp(neck, 0.55) - UP * size * 0.10, neck + out * size * 0.10, neck + out * size * 0.46])
        rad = [0.32, 0.25, 0.46, 0.80]
        rings = []
        for i, (c, x, y, t) in enumerate(fr):
            if lod and i in (1, 2):
                continue
            ring = []
            for j in range(n):
                a = 2 * math.pi * j / n
                k = 0.85 if j % 2 else 0.35
                pt = c + (x * math.cos(a) + y * math.sin(a)) * size * rad[i]
                if i == 3 and lod == 0 and j % 2 == 0:
                    pt += t * size * 0.30                     # pointed sepals
                ring.append((pt, i / 3, k))
            rings.append(ring)
        c, x, y, t = fr[-1]
        return loft(rings, (at - (neck - at).normalized() * size * 0.1, 0.0, 0.4), (c - t * size * 0.15, 1.0, 0.1))

    if p.lod == 2:                                            # what is left after stalks, claws and blades
        used = {1: 32 + 48 + 16, 2: 2 * (30 + 32), 3: 0, 4: 3 * (18 + 3 + 16), 5: 40 + 48 + 16, 6: 32 + 48 + 16}[v]
        floats = min(total, (336 - used - 10 * total) // 6) if v != 3 else 3
    for s, (ctrl, girth, claws, reach, blades) in enumerate(stalks):
        fine = K.spline(ctrl, 48)
        segs = p.q((13, 13, 10, 7, 13, 13)[v - 1], (8, 8, 6, 4, 8, 7)[v - 1], (4, 5, 3, 3, 5, 4)[v - 1])
        path = K.spline(ctrl, segs)
        radii = [girth * x for x in ((1.25, 1.0, 0.86, 0.8, 0.86, 1.0) if v == 3 else (1.25, 1.0, 0.86, 0.74, 0.6, 0.42))]
        one = len(stalks) == 1
        n = p.q(12 if one and v in (1, 5) else 14 if one else 10, 8 if one else 5, 4 if one else 3)
        p.add(K.tube(path, radii, n, ridges=p.q(n // 2, n // 2, 0), depth=p.q(0.14, 0.10, 0.0), twist=150, flare=(1.3, 0.55, 5, s), base=p.lod < 2),
              wood, WOOD)
        line = fine if p.lod < 2 else [path[i // 12].lerp(path[min(segs, i // 12 + 1)], i % 12 / 12) for i in range(12 * segs + 1)]
        kelp_claws(p, ctrl[0] * 1.0 + UP * 0.5, line, girth, claws, reach, "claw%d-" % s, wood, [(2 * round(j * claws / 6) + 2 * s) % claws for j in range(3)] if one else (0, 2) if v == 2 else (2 * s % 4,))
        for i, (share, yw, length, width, pitch, droop, size) in enumerate(blades):
            at, axis = walk(line, share)
            before = sum(len(q[4]) for q in stalks[:s])
            blade("blade%d-%d" % (s, i), at, yw, length, width, pitch, droop, size, K.sample(radii, share) * 0.8, before + i)
        if v != 3:                                            # the growing tip: a last bladder and an upright young blade
            at, axis = walk(line, 1.0)
            q = p.rng("top%d" % s)
            size = girth * 0.85
            p.add(pear(at - axis * size * 0.3, axis, size, size * 2.4, p.q(8, 5, 3), p.q(5, 3, 2)), lambda w, t, k: glow(t), GLOW, 0.1, at.y)
            p.add(frond(at + axis * size * 1.7, axis, direction(yaw + 200, 5), H * 0.16, 0.85, p.q(8, 4, 2), 2 if p.lod and not full else p.lod, 0.10,
                        0.05, 0.12, 0.10, 0), lambda w, t, k: shade(0.24 + 0.46 * k + 0.32 * t), LEAF, 0.8, at.y, 0.07, "top%d" % s)
        k0 = ctrl[1]
        p.collider(ctrl[0].x * 0.6 + k0.x * 0.4, ctrl[0].z * 0.6 + k0.z * 0.4, girth * 1.25, min(H * 0.5, ctrl[-1].y * 0.7))
    if v == 3:                                                # the float and its blades
        at, axis = walk(K.spline(ctrl, 48), 1.0)
        big = 1.12
        p.add(pear(at - UP * 0.35, UP, big, big * 2.05, p.q(18, 12, 6), p.q(9, 6, 3)), lambda w, t, k: glow(t * 0.8), GLOW, 0.1, at.y)
        rib = p.q(9, 9, 0)
        for i in range(rib):                                  # dark ribs that hold the float, up to the seats of the blades
            a = yaw + 360 * i / 9
            pts = [at - UP * 0.35 + direction(a) * big * o + UP * big * 2.05 * h
                   for o, h in ((0.22, -0.02), (0.72, 0.2), (0.99, 0.45), (0.93, 0.7), (0.62, 0.9))]
            p.add(K.tube(K.spline(pts, p.q(6, 4, 0)), [0.10, 0.075, 0.075, 0.10], p.q(5, 3, 0), base=True), wood, WOOD, 0.1, at.y)
        for i in range(11):
            ring = i % 2
            a = yaw + 360 * i / 11
            share = 0.88 if ring else 0.72
            seat = at - UP * 0.35 + UP * big * 2.05 * share + direction(a) * big * (0.45 if ring else 0.78) * p.q(1, 1, 0.75)
            q = p.rng("stream%d" % i)
            ln = (4.1 if ring else 4.6) * q.uniform(0.9, 1.08)
            pitch = 52 if ring else 30
            p.add(frond(seat, direction(a, pitch), direction(a + 180, 90 - pitch), ln * 0.9, 1.35, p.q(12, 6, 2), p.lod, 0.14,
                        q.uniform(0.95, 1.15), q.uniform(-0.12, 0.12), 0.12, q.choice((0, 1))),
                  lambda w, t, k: shade(0.24 + 0.46 * k + 0.32 * t), LEAF, 0.9, at.y, 0.07, "stream%d" % i)
    p.deform(("displace", 0.22, 2.4, p.species + str(p.variant)))


# ------------------------------------------------------------------ fan coral
def kids_of(before):
    return sorted(set(before.values()))


def fan_net(rng, outline, cell, inner, link):
    """Planar branch network of a sea fan in its own plane (x to the side, y up, root at the origin): edges of a Voronoi
    diagram inside the outline, like the veins of a leaf. Returns nodes [x, y], edges, flow per node (how many tips hang on it)
    and the share of the reach (0 root .. 1 rim). link = share of the cross links that stay; without them the net is a tree."""
    reach = max(outline(a) for a in (math.radians(x) for x in range(-180, 180, 3)))
    sites, j = [], 0
    rho = inner * 0.4
    while rho < reach + 2.5 * cell:
        n = max(5, round(2 * math.pi * rho / (0.84 * cell)))
        for i in range(n):
            a = 2 * math.pi * (i + 0.5 * (j % 2)) / n + rng.uniform(-0.28, 0.28) * cell / max(rho, 0.3)
            q = rho + rng.uniform(-0.25, 0.25) * cell
            sites.append(Vector((math.sin(a) * q, math.cos(a) * q)))
        rho += cell * 1.5
        j += 1
    pts, _, tris, *_ = geometry.delaunay_2d_cdt(sites, [], [], 0, 1e-7)
    centre, side = [], {}
    for i, (a, b, c) in enumerate(tris):
        a2, b2, c2 = pts[a], pts[b], pts[c]
        det = 2 * (a2.x * (b2.y - c2.y) + b2.x * (c2.y - a2.y) + c2.x * (a2.y - b2.y))
        if abs(det) < 1e-9:
            centre.append(Vector((999, 999)))
        else:
            la, lb, lc = a2.length_squared, b2.length_squared, c2.length_squared
            centre.append(Vector(((la * (b2.y - c2.y) + lb * (c2.y - a2.y) + lc * (a2.y - b2.y)) / det,
                                  (la * (c2.x - b2.x) + lb * (a2.x - c2.x) + lc * (b2.x - a2.x)) / det)))
        for x, y in ((a, b), (b, c), (c, a)):
            side.setdefault((min(x, y), max(x, y)), []).append(i)

    def where(q):                                             # -1 at the root, 0 inside, 1 beyond the rim
        if q.length < inner:
            return -1
        return 0 if q.length < outline(math.atan2(q.x, q.y)) else 1
    zone = [where(c) for c in centre]
    nodes, number, edges = [Vector((0, 0))], {}, set()

    def node(i):
        if i not in number:
            number[i] = len(nodes)
            nodes.append(centre[i].copy())
        return number[i]
    for two in side.values():
        if len(two) != 2:
            continue
        a, b = two
        if zone[b] == 0 and zone[a] != 0:
            a, b = b, a
        if zone[a] != 0:
            continue
        if zone[b] == 0:
            edges.add((node(a), node(b)))
        elif zone[b] == -1:
            if centre[a].y > -0.2 * inner:
                edges.add((0, node(a)))
        else:                                                 # cut at the rim: a free tip
            lo, hi = 0.0, 1.0
            for _ in range(12):
                m = (lo + hi) / 2
                lo, hi = (m, hi) if where(centre[a].lerp(centre[b], m)) == 0 else (lo, m)
            tip = centre[a].lerp(centre[b], lo)
            if (tip - centre[a]).length > 0.38 * cell:
                nodes.append(tip)
                edges.add((node(a), len(nodes) - 1))
    # short edges become one node
    alias = list(range(len(nodes)))

    def top(i):
        while alias[i] != i:
            i = alias[i]
        return i
    for a, b in sorted(edges, key=lambda q: (nodes[q[0]] - nodes[q[1]]).length):
        a, b = top(a), top(b)
        if a != b and (nodes[a] - nodes[b]).length < 0.34 * cell:
            a, b = min(a, b), max(a, b)
            alias[b] = a
            if a:
                nodes[a] = (nodes[a] + nodes[b]) / 2
    edges = {tuple(sorted((top(a), top(b)))) for a, b in edges}
    edges = sorted(q for q in edges if q[0] != q[1])
    near = {}
    for a, b in edges:
        near.setdefault(a, []).append(b)
        near.setdefault(b, []).append(a)
    # veins: shortest ways from the root, straight outwards is cheap
    cost, before, order, heap = {0: 0.0}, {}, [], [(0.0, 0)]
    while heap:
        c, i = heapq.heappop(heap)
        if c > cost[i]:
            continue
        order.append(i)
        for k in near.get(i, ()):
            d = nodes[k] - nodes[i]
            out = nodes[k].normalized().dot(d.normalized())
            x = c + d.length * (1.7 - 0.9 * out)
            if x < cost.get(k, 1e9) - 1e-9:
                cost[k], before[k] = x, i
                heapq.heappush(heap, (x, k))
    flow = {i: 0.0 for i in order}
    kids = set(before.values())
    for i in reversed(order):
        if i not in kids:
            flow[i] += 1
        if i in before:
            flow[before[i]] += flow[i]
    main = {}                                                 # the branches flow: every node moves towards the line of its vein
    for i in kids_of(before):
        main[i] = max((k for k, q in before.items() if q == i), key=lambda k: flow[k])
    first = [q.copy() for q in nodes]
    for _ in range(4):
        for i in order[1:]:
            if i in main:
                nodes[i] = nodes[i].lerp((nodes[before[i]] + nodes[main[i]]) / 2, 0.32)
    for _ in range(4):                                        # two veins side by side: the longer one leaves the shorter one later
        for i in order[1:]:
            kids = sorted((k for k, q in before.items() if q == i), key=lambda k: (nodes[k] - nodes[i]).length)
            for m, k in enumerate(kids):
                for o in kids[:m]:
                    if before[o] == i and (nodes[k] - nodes[i]).normalized().dot((nodes[o] - nodes[i]).normalized()) > 0.80:
                        before[k] = o
                        flow[o] += flow[k]
                        break
    for turn in range(12):                                    # veins never cross: first undo the smoothing there, then cut
        hits = []
        pairs = sorted(before.items())
        for m, (k, i) in enumerate(pairs):
            for o, j in pairs[:m]:
                if not {k, i} & {o, j} and geometry.intersect_line_line_2d(nodes[k], nodes[i], nodes[o], nodes[j]):
                    hits.append((k, i, o, j))
        if not hits:
            break
        for k, i, o, j in hits:
            if turn < 5:
                for x in (k, i, o, j):
                    nodes[x] = nodes[x].lerp(first[x], 0.5)
            else:
                gone = [k if flow[k] <= flow[o] else o]
                while gone:
                    x = gone.pop()
                    if x in before:
                        del before[x]
                        flow.pop(x, None)
                    gone += [y for y, z in before.items() if z == x]
    edges = [q for q in edges if q[0] in flow and q[1] in flow]
    vein = {(min(k, q), max(k, q)) for k, q in before.items()}
    keep = sorted(vein)
    for q in edges:                                           # cross links: as many as wanted, never through or along a branch
        x = rng.random()
        if q in vein or x >= link:
            continue
        a, b = (nodes[i] for i in q)
        clear = True
        for m, n in keep:
            c, d = nodes[m], nodes[n]
            same = {m, n} & set(q)
            if same:
                i = same.pop()
                u = nodes[q[1] if q[0] == i else q[0]] - nodes[i]
                w = nodes[n if m == i else m] - nodes[i]
                clear = u.normalized().dot(w.normalized()) < 0.80
            elif geometry.intersect_line_line_2d(a, b, c, d):
                clear = False
            if not clear:
                break
        if clear:
            keep.append(q)
    used = sorted({i for q in keep for i in q})
    new = {i: n for n, i in enumerate(used)}
    share = [min(1.0, nodes[i].length / outline(math.atan2(nodes[i].x, nodes[i].y))) for i in used]
    vein = [q in vein for q in keep]
    return [nodes[i] for i in used], [(new[a], new[b]) for a, b in keep], [flow[i] for i in used], share, vein


def fan_skin(p, tag, *args):
    """fan_mesh, repeated with thinner branches wherever the skin would cut itself."""
    thin = {}
    for _ in range(16):
        g, spots, owner = fan_mesh(*args, p.lod, p.rng(tag), thin)
        tree = BVHTree.FromPolygons(g.v, g.f)
        touched = set()
        for a, b in tree.overlap(tree):
            if a < b and not set(g.f[a]) & set(g.f[b]):
                touched |= {owner[i] for i in g.f[a] + g.f[b]}
        if not touched:
            break
        for i in touched:
            thin[i] = thin.get(i, 1.0) * 0.86
    return g, spots


def fan_mesh(nodes, edges, vein, rad, share, lay, level, rng, thin):
    """Welded, closed skin around a planar network. Every node has a front and a back point, every corner between two branches
    one point (level 1: four-sided branches, 8 triangles) or two (level 0: six-sided, 12 triangles); level 2 has a flat back.
    lay(x, y) -> (position, normal) puts the plane into space."""
    nodes, rad, share, edges = list(nodes), list(rad), list(share), list(edges)
    if level == 0:                                            # one more node in every vein: bent and a little thinner
        fine = []
        for (a, b), v in zip(edges, vein):
            d = nodes[b] - nodes[a]
            perp = Vector((-d.y, d.x)) * rng.uniform(-0.06, 0.06)
            if not v:
                fine.append((a, b))
                continue
            nodes.append((nodes[a] + nodes[b]) / 2 + perp)
            rad.append((rad[a] + rad[b]) / 2 * 0.86)
            share.append((share[a] + share[b]) / 2)
            fine += [(a, len(nodes) - 1), (len(nodes) - 1, b)]
        edges = fine
    rad = [x * thin.get(i, 1.0) for i, x in enumerate(rad)]
    near = [[] for _ in nodes]
    for a, b in edges:
        near[a].append(b)
        near[b].append(a)
    g, owner = K.Geo(), []                                    # owner: the node every point belongs to

    def put(q, t, k):
        owner.append(i)
        g.v.append(q)
        g.t.append(t)
        g.k.append(k)
        return len(g.v) - 1
    pockets = []
    front, back, after, prior = [], [], {}, {}                # corner behind (counter-clockwise) and before each branch
    spots = []                                                # (middle, normal, half thickness) of every node, seats for polyps
    for i, q in enumerate(nodes):
        at, nrm = lay(q.x, q.y)
        thick = rad[i] * (0.95, 1.0, 1.35)[level]
        spots.append((at, nrm, thick))
        front.append(put(at + nrm * thick, share[i], 1.0))
        back.append(put(at - nrm * thick, share[i], 0.9) if level < 2 else None)
        ang = sorted((math.atan2(nodes[j].y - q.y, nodes[j].x - q.x), j) for j in near[i])

        def corner(yaw, size):
            c = q + Vector((math.cos(yaw), math.sin(yaw))) * size
            pos, nm = lay(c.x, c.y)
            if level == 0:
                low = rad[i] * 0.42
                return put(pos + nm * low, share[i], 0.35), put(pos - nm * low, share[i], 0.3)
            if level == 2:                                    # flat back, behind the middle: long branches cross a curved fan as chords
                pos = pos - nm * rad[i] * 0.4
            return (put(pos, share[i], 0.3),) * 2
        if len(ang) == 1:                                     # free tip: a blunt club
            a, j = ang[0]
            l, r = corner(a + 1.9, rad[i]), corner(a - 1.9, rad[i])
            after[i, j], prior[i, j] = l, r
            row = [l, corner(a + math.pi, rad[i] * 1.25), r] if level < 2 else [l, r]
            for x, y in zip(row, row[1:]):
                g.f.append((front[i], x[0], y[0]))
                if level < 2:
                    g.f.append((back[i], y[1], x[1]))
                if level == 0:
                    g.f.append((x[0], x[1], y[1], y[0]))
            continue
        for m, (a, j) in enumerate(ang):
            b, j2 = ang[(m + 1) % len(ang)]
            wedge = b - a if m + 1 < len(ang) else b - a + 2 * math.pi
            half = wedge / 2
            size = min(rad[i] / max(0.22, math.sin(half)), rad[i] * 1.4 if half > math.pi / 2 else 9)
            if math.cos(half) > 0.05:                         # inside a mesh: stay clear of the next corner
                size = min(size, 0.42 * min((nodes[j] - q).length, (nodes[j2] - q).length) / math.cos(half))
            one = corner(a + half, size)
            after[i, j] = one
            prior[i, j2] = one
            if len(ang) > 1:
                pockets.append((one, (j, i), (j2, i)))
    for _ in range(5):                                        # narrow pocket between two branches: fill it a little, thin the branches
        for one, l, r in pockets:
            c = g.v[one[0]]
            pl, pr = prior[l], after[r]
            x, y = g.v[pl[0]] - c, g.v[pr[0]] - c
            if x.normalized().dot(y.normalized()) > 0.985:
                step = (x if x.length < y.length else y) * 0.25
                for n in set(one):
                    g.v[n] = g.v[n] + step
                for wall, i in ((pl, l[0]), (pr, r[0])):
                    for n in set(wall):
                        g.v[n] = g.v[n].lerp(spots[i][0] + (g.v[n] - (g.v[wall[0]] + g.v[wall[-1]]) / 2), 0.14)
    for a, b in edges:
        for i, j in ((a, b), (b, a)):
            ci, cj = after[i, j], prior[j, i]
            g.f.append((front[i], front[j], cj[0], ci[0]))
            if level < 2:
                g.f.append((back[i], ci[1], cj[1], back[j]))
            if level == 0:
                g.f.append((ci[0], cj[0], cj[1], ci[1]))
    if level == 2:                                            # flat back: a strip along each branch, a polygon at each node
        for a, b in edges:
            quad = (after[a, b][0], prior[a, b][0], after[b, a][0], prior[b, a][0])
            u = [x for n, x in enumerate(quad) if x not in quad[:n]]
            if len(u) > 2:
                g.f.append(tuple(reversed(u)))
        for i, q in enumerate(nodes):
            if len(near[i]) > 2:
                ang = sorted((math.atan2(nodes[j].y - q.y, nodes[j].x - q.x), j) for j in near[i])
                g.f.append(tuple(after[i, j][0] for _, j in reversed(ang)))
    return g, spots, owner


FAN_TONES = {"red": ("fan_red_dark", "fan_red", "fan_red", "fan_red_light", "fan_tip"),
             "magenta": ("fan_mag_dark", "fan_mag", "fan_mag", "fan_mag_light", "fan_tip"),
             "violet": ("fan_vio_dark", "fan_vio", "fan_vio", "fan_vio_light", "fan_tip"),
             "orange": ("fan_org_dark", "fan_org", "fan_org", "fan_org_light", "fan_tip")}


def coral_fan(p):
    """Lattice fan with veins on a stout ribbed trunk."""
    r = p.rng("form")
    H, v = p.H, p.variant
    p.sharp = 75.0
    p.ao = (0.9, 0.8)
    yaw = r.uniform(-18, 18)
    tone = FAN_TONES[p.pick("red", "magenta", "orange", "violet", "red", "orange")]
    shade = ramp(*tone)
    wood = bark(tone[0], mix(tone[0], tone[1], 0.6), tone[1], 1.6)
    stem = H * p.pick(0.17, 0.15, 0.16, 0.14, 0.12, 0.13)
    girth = p.pick(0.36, 0.34, 0.34, 0.38, 0.36, 0.40)
    lobes = r.uniform(0, 6.28)

    def disc(high, wide, span, wave=0.09, skew=0.0, notch=0.0):
        """Outline around the root: reach at the angle a from the vertical; wide = half width over height."""
        def f(a):
            x = abs(a)
            limit = math.radians(span)
            c, s = math.cos(a) , math.sin(a)
            # circle-like body that starts at the root, widened
            body = (1.0 if x < 0.02 else 1 / math.hypot(c, s / (wide * 1.35)))
            fall = clamp01((limit - x) / math.radians(26)) ** 0.6
            q = high * body * (0.10 + 0.90 * fall) * (1 + skew * math.sin(a))
            q *= 1 + wave * math.cos(7 * a + lobes) + wave * 0.5 * math.cos(13 * a + 2 * lobes)
            return q * (1 - notch * math.exp(-(a / 0.17) ** 2))
        return f
    top = H - stem
    # (yaw, tilt back, sideways lean, height, outline, share of the branches, curl, link, side offset)
    fans = {1: [(0, 4, 0, top, disc(top, 0.74, 100), 1.0, 0.10, 0.80)],
            2: [(-24, 10, -10, top, disc(top, 0.62, 92), 0.58, 0.16, 0.75), (62, 16, 14, top * 0.74, disc(top * 0.74, 0.74, 94), 0.42, 0.16, 0.75)],
            3: [(0, 3, 0, top, disc(top, 0.47, 66, 0.12), 1.0, 0.10, 0.20)],
            4: [(0, 6, 0, top, disc(top, 0.90, 106), 1.0, 0.85, 0.85)],
            5: [(20 + 120 * k, -20, 0, top * h, disc(top * h, 0.52, 80), s, 0.50, 0.70) for k, (h, s) in enumerate(((1.0, 0.38), (0.86, 0.33), (0.74, 0.29)))],
            6: [(0, 2, 16, top, disc(top, 0.98, 100, 0.08, 0.30, 0.34), 1.0, 0.14, 0.62)]}[v]

    ctrl = [UP * -0.5, UP * stem * 0.35 + direction(yaw + 90) * 0.05, UP * (stem + 0.20)]
    p.add(K.tube(K.spline(ctrl, p.q(9, 5, 2)), [girth * 1.35, girth, girth * 0.92, girth * 0.95, girth * 0.62], p.q(18, 10, 5), ridges=p.q(6, 5, 0), depth=0.12,
                 twist=50, flare=(0.9, 0.9, 5, lobes), base=True), wood, MATTE)
    for i in range(p.pick(5, 6, 5, 6, 7, 6)):                 # toes and crust at the foot
        q = p.rng("toe%d" % i)
        a, far, size = 360 * i / 6 + q.uniform(-18, 18), girth * q.uniform(1.35, 1.95), q.uniform(0.22, 0.36)
        if p.lod < 2:
            p.add(K.blob(direction(a) * far + UP * size * 0.12, (size * 1.25, size * 0.8, size * 1.1), q, p.q(1, 0, 0), 0.2),
                  bark("crust_dark", mix("crust", tone[1], 0.35), "crust_light", 2.0), MATTE)
    done, seats = [], []
    count = p.q(172, 172, 45) if len(fans) < 3 else p.q(162, 162, 42)
    for f, (turn, tilt, lean, high, outline, part, curl, link) in enumerate(fans):
        want = count * part
        cell = high * p.q(0.12, 0.12, 0.3)
        for _ in range(14):                                   # the mesh width that gives the wanted number of branches
            net = fan_net(p.rng("net%d" % f if v != 2 else "web%d" % f), outline, cell, max(0.42, cell * 0.8), link)
            if abs(len(net[1]) - want) < want * 0.02:
                break
            cell *= (max(1, len(net[1])) / want) ** 0.45
        while len(net[1]) > want * 1.02:
            cell *= 1.015
            net = fan_net(p.rng("net%d" % f if v != 2 else "web%d" % f), outline, cell, max(0.42, cell * 0.8), link)
        nodes, edges, flow, share, vein = net
        least = high * p.q(0.0078, 0.0078, 0.0125) * (1.1 if v == 3 else 1.0) + 0.006
        most = girth * (0.70 if len(fans) == 1 else 0.55)
        peak = max(flow)
        rad = [min(most, least * (1 + (most / least - 1) * (x / peak) ** 0.70)) for x in flow]
        ends = [0] * len(nodes)
        for a, b in edges:
            ends[a] += 1
            ends[b] += 1
        rad = [x * (1.45 if e == 1 else 1.0) for x, e in zip(rad, ends)]
        for i, q in enumerate(nodes):                         # room between neighbours: branches side by side stay apart
            for a, b in edges:
                if i not in (a, b):
                    c, x = geometry.intersect_point_line(q, nodes[a], nodes[b])
                    c = nodes[a] if x < 0 else nodes[b] if x > 1 else c
                    rad[i] = max(least * 0.7, min(rad[i], 0.40 * (Vector((c[0], c[1])) - q).length))
        share = [p.q(1.22, 1.22, 1.0) if e == 1 else x for x, e in zip(share, ends)]
        out = K.place((0, stem - 0.05, 0), UP, yaw + turn) @ Matrix.Rotation(math.radians(-tilt), 4, 'X') @ Matrix.Rotation(math.radians(lean), 4, 'Z')
        seed = p.rng("ripple%d" % f).uniform(0, 50)
        bend = curl / high * 2.2

        def raw(x, y):
            ang = x * bend
            rip = 0.10 * high * noise.noise(Vector((x / high * 2.6 + seed, y / high * 2.2, 0))) * clamp01(math.hypot(x, y) / high * 2)
            return Vector((math.sin(ang) / bend, y, -(1 - math.cos(ang)) / bend + rip))

        def lay(x, y, raw=raw, out=out):
            c = raw(x, y)
            nrm = (raw(x + 0.01, y) - c).cross(raw(x, y + 0.01) - c).normalized()
            return out @ c, (out.to_3x3() @ nrm).normalized()
        g, spots = fan_skin(p, "bow%d" % f, nodes, edges, vein, rad, share, lay)
        p.add(g, lambda w, t, k: shade(0.05 + 0.74 * t ** 1.15 + 0.22 * (k - 0.45)), MATTE, 0.45, None, 0.03, "fan%d" % f)
        done.append((spots, high))
        seats.append((lay, high))
    for f, (spots, high) in enumerate(done if p.lod == 0 else ()):
        q = p.rng("polyp%d" % f)                              # open polyps on the branches, on both sides
        room = (4990 - p.geo.tris()) // (len(done) - f)
        picks = spots[1:]
        q.shuffle(picks)
        for pos, nrm, thick in picks[:max(0, room // 10)]:
            nrm = nrm * q.choice((-1, 1))
            size = q.uniform(0.06, 0.10) * (high / 5) ** 0.5
            p.add(spindle(pos + nrm * thick * 0.92, nrm, size, size * 0.8, size * 1.7, 5, q.uniform(0, 90)),
                  lambda w2, t, k: mix("fan_tip", tone[3], 0.5 - 0.5 * t), MATTE, 0.2, pos.y)
    p.collider(0, 0, girth * 1.15, stem + 0.3)
    for lay, high in seats:                                   # the lattice blocks as well: capsules that follow its curve
        wide = p.pick(0.42, 0, 0.18, 0.50, 0, 0.45)
        for x in (-1, 1) if wide else (0,):
            c = lay(high * wide * x, high * 0.4)[0]
            p.collider(c.x, c.z, 0.3, stem + high * (0.72 if wide else 0.6))
    p.deform(("displace", 0.10, 1.4, p.species + str(p.variant)))


# ------------------------------------------------------------------ organ-pipe coral
def pipe_rows(level, storeys, flare):
    """Section of one tube from the foot to the bottom of its mouth: (share of the length, offset in radii, radius, t, k).
    Every storey is a former mouth: it widens upwards and the next one starts narrower inside it."""
    rows = [(0.0, 0.0, 1.0, 0.0, 0.3)]
    for i in range(storeys):
        a, b = i / storeys, (i + 1) / storeys
        w = lerp(1.0, 0.92, a)
        if i:
            rows.append((a, 0.02, w * 0.88, a, 0.0))
        if level == 0:
            rows.append((lerp(a, b, 0.55), 0, w * 0.93, lerp(a, b, 0.55), 0.45))
        if i < storeys - 1:
            rows.append((b, -0.06, w * 1.10, b, 1.0))
    end = [(1.0, -0.42, 0.98, 0.93, 0.6), (1.0, -0.08, lerp(1.0, flare, 0.8), 0.98, 0.9), (1.0, 0.05, flare, 1.0, 1.0),
           (1.0, 0.07, flare * 0.86, 1.02, 0.9), (1.0, -0.16, 0.80, 1.06, 0.4), (1.0, -0.62, 0.66, 1.12, 0.1)]
    if level:
        end = [end[0], end[2], end[4], end[5]]
    return rows + end


def far_rows(flare):
    return [(0.0, 0.0, 1.0, 0.0, 0.3), (1.0, -0.5, 0.94, 0.92, 0.6), (1.0, 0.05, flare, 1.0, 0.9)]


def pipe(path, r, n, rows, floor, ribs, depth, wavy, seed):
    """Ribbed tube with a hollow mouth, one closed body. path = dense centre line."""
    fr = K.frames(path)
    rings = []
    for s, off, rad, t, k in rows:
        x = s * (len(fr) - 1)
        i = min(int(x), len(fr) - 2)
        u = x - i
        c = fr[i][0].lerp(fr[i + 1][0], u)
        ax, ay, tan = (fr[i][m].lerp(fr[i + 1][m], u).normalized() for m in (1, 2, 3))
        ring = []
        for j in range(n):
            a = 2 * math.pi * j / n
            rib = math.cos(ribs * a) if ribs else 0.0
            mouth = clamp01((t - 0.9) / 0.1)
            rr = r * rad * (1 + depth * rib * (1 - 0.5 * mouth)) * (1 + 0.05 * math.sin(3 * a + seed + t * 4))
            lift = wavy * r * mouth * math.cos(5 * a + seed)
            ring.append((c + (ax * math.cos(a) + ay * math.sin(a)) * rr + tan * (off * r + lift), t, clamp01(k * 0.6 + 0.2 + 0.25 * rib)))
        rings.append(ring)
    c, _, _, tan = fr[-1]
    foot, _, _, t0 = fr[0]
    return loft(rings, (foot - t0 * r * 0.2, 0.0, 0.0), (c + tan * floor * r, 1.15, 0.0))


def coral_organ(p):
    """Cluster of ribbed tubes on a crust; luminous polyps look out of the mouths."""
    r = p.rng("form")
    H, v = p.H, p.variant
    p.sharp = 62.0
    p.ao = (1.2, 0.85)
    yaw = r.uniform(0, 360)
    dark, mid, light = (q % p.pick("", "", "_red", "_blue", "", "_red") for q in ("organ%s_dark", "organ%s", "organ%s_light"))
    body = ramp(dark, mid, mid, light, "organ_rim")
    pipes = []                                                # (foot x, z, height, radius, lean x, z, storeys, flare)
    if v == 1:                                                # the classic bundle, highest in the middle
        pipes.append((0, 0, H, 0.42, 0.1, 0.0, 4, 1.34))
        for i in range(6):
            q, a = p.rng("pipe%d" % i), yaw + 60 * i
            h = (0.80, 0.52, 0.68, 0.40, 0.62, 0.32)[i]
            c, o = direction(a) * q.uniform(0.74, 0.86), direction(a) * (0.28 + 0.3 * (1 - h))
            pipes.append((c.x, c.z, H * h, lerp(0.27, 0.37, h), o.x, o.z, max(1, round(4 * h)), 1.36))
        for i in range(3):
            c = direction(yaw + 25 + 120 * i) * 1.4
            pipes.append((c.x, c.z, H * (0.2, 0.15, 0.24)[i], 0.22, c.x * 0.25, c.z * 0.25, 1, 1.4))
    elif v == 2:                                              # winding stair
        for i in range(10):
            a, s = yaw + 41 * i, i / 9
            c = direction(a) * lerp(1.25, 0.42, s)
            pipes.append((c.x, c.z, H * lerp(0.17, 1.0, s ** 1.15), lerp(0.24, 0.40, s), c.x * 0.12, c.z * 0.12, max(1, round(4 * s)), 1.36))
    elif v == 3:                                              # low bouquet that opens to all sides
        for i in range(13):
            q = p.rng("pipe%d" % i)
            a, s = yaw + 137.5 * i, math.sqrt((i + 0.3) / 13)
            c = direction(a) * 1.15 * s
            pipes.append((c.x, c.z, H * lerp(1.0, 0.5, s) * (q.uniform(0.88, 1.0) if i else 1), lerp(0.30, 0.23, s), c.x * 0.85, c.z * 0.85,
                          2, 1.45))
    elif v == 4:                                              # three mighty pipes, children at their feet
        for i, (h, w) in enumerate(((1.0, 0.56), (0.74, 0.50), (0.50, 0.46))):
            c = direction(yaw + 120 * i) * 0.62
            pipes.append((c.x, c.z, H * h, w, c.x * 0.35, c.z * 0.35, (5, 4, 3)[i], 1.30))
        for i in range(5):
            q = p.rng("pipe%d" % i)
            c = direction(yaw + 60 + 72 * i + q.uniform(-10, 10)) * q.uniform(1.25, 1.5)
            pipes.append((c.x, c.z, H * (0.22, 0.13, 0.17, 0.11, 0.19)[i], 0.22, c.x * 0.2, c.z * 0.2, 1, 1.4))
    elif v == 5:                                              # organ front: a curved row, two towers and a low middle
        for i in range(9):
            x = (i - 4) / 4
            h = (0.42, 0.72, 1.0, 0.70, 0.50, 0.60, 0.88, 0.62, 0.34)[i]
            c = direction(yaw) * x * 2.05 + direction(yaw + 90) * (0.55 * x * x - 0.2)
            o = direction(yaw) * x * 0.25
            pipes.append((c.x, c.z, H * h, lerp(0.25, 0.36, h), o.x, o.z, max(1, round(4 * h)), 1.32))
    else:                                                     # trumpets: wide mouths, strongly bent stems
        for i in range(7):
            q, a = p.rng("pipe%d" % i), yaw + 51.4 * i
            h = (1.0, 0.55, 0.82, 0.42, 0.68, 0.36, 0.6)[i]
            c, o = direction(a) * 0.60, direction(a + q.uniform(-15, 15)) * q.uniform(0.7, 1.2)
            pipes.append((c.x, c.z, H * h, lerp(0.24, 0.32, h), o.x, o.z, max(1, round(4 * h)), 1.95))

    wide = max(math.hypot(q[0], q[1]) for q in pipes) + 0.42
    crust = bark("crust_dark", mix("crust", mid, 0.25), "crust_light", 1.7)
    if v == 5:
        for i, x in enumerate((-1.3, 0, 1.3)):
            c = direction(yaw) * x + direction(yaw + 90) * (0.14 if i != 1 else -0.2)
            p.add(K.blob(c - UP * 0.05, (1.05, 0.46, 0.95), p.rng("base%d" % i), p.q(1, 0, 0), 0.15), crust, MATTE)
    else:
        p.add(K.blob(UP * -0.05, (wide, 0.50, wide), p.rng("base"), p.q(1, 1, 0), 0.14), crust, MATTE)
    for i in range(p.q(9, 6, 0)):                             # lumps and barnacles on the crust
        q = p.rng("lump%d" % i)
        a, far, size = yaw + 40 * i + q.uniform(-14, 14), wide * q.uniform(0.80, 0.97), q.uniform(0.18, 0.30)
        c = direction(a) * far
        if v == 5:
            c = direction(yaw) * c.x * 1.15 + direction(yaw + 90) * c.z * 0.45
        p.add(K.blob(c + UP * size * 0.25, (size * 1.2, size * 0.85, size), q, 0, 0.2), crust, MATTE)

    glow = ramp("organ_glow", "organ_glow", "organ_glow_light")
    pipes.sort(key=lambda q: -q[2])
    if p.lod == 2:                                            # the smallest tubes are left out where the budget ends
        shown = min(len(pipes), 10)
        pipes = [pipes[j * len(pipes) // shown] for j in range(shown)]
    arms = [6 if q[2] > H * 0.45 else 5 for q in pipes]
    room = p.budget - 8 - p.geo.tris()
    shapes = [pipe_rows(p.lod, q[6], q[7]) if p.lod < 2 else far_rows(q[7]) for q in pipes]
    if p.lod == 0:
        room -= sum(24 + 14 * a for a in arms) + 8 * 3 * sum(q[6] - 1 for q in pipes)
    elif p.lod == 1:
        room -= sum(12 + 4 * a for a in arms)
    else:
        room -= sum(8 for _ in pipes)

    def sides(unit):
        out = []
        for q in pipes:
            n = max(p.q(8, 6, 4), int(unit * (0.35 + q[3] / 0.42 * 0.65)))
            out.append(n - n % 2 if p.lod < 2 else n)
        return out
    unit = p.q(30, 16, 7)
    while unit > 4 and sum(2 * n * len(s) for n, s in zip(sides(unit), shapes)) > room:
        unit -= 0.5
    for i, ((x, z, h, w, lx, lz, storeys, flare), rows, n, arm) in enumerate(zip(pipes, shapes, sides(unit), arms)):
        q = p.rng("tube%d" % i)
        seed, tone, spin = q.uniform(0, 6.28), q.uniform(-0.06, 0.06), q.uniform(0, 360)
        foot = Vector((x, -0.35, z))
        lean = Vector((lx, 0, lz))
        side = Vector((-lz, 0, lx)) * q.uniform(-0.25, 0.25)
        ctrl = [foot, foot + lean * 0.12 + side + UP * h * 0.38, foot + lean * 0.45 + side * 1.3 + UP * h * 0.72, foot + lean + UP * (h + 0.35)]
        path = K.spline(ctrl, 24)
        p.add(pipe(path, w, n, rows, -0.66 if p.lod < 2 else -0.25, n // 2 if p.lod < 2 else 0, p.q(0.11, 0.07, 0), 0.10, seed),
              lambda c, t, k: mix(dark, mid, (1.15 - t) * 2) if t > 1.04 else body(0.08 + tone + 0.46 * t * (0.55 + 0.45 * k) + 0.42 * (k - 0.35) + max(0, t - 0.92) * 4.5),
              MATTE, 0.15, None, 0.05, "tube%d" % i)
        top, axis = path[-1], (path[-1] - path[-2]).normalized()
        core = w * (0.60 if p.lod < 2 else 0.72)
        if p.lod == 2:
            p.add(spindle(top - axis * w * 0.18, axis, core, w * 0.14, w * 0.83, 4, spin), lambda c, t, k: glow(t), GLOW, 0.2, top.y)
            continue
        m = K.place(top - axis * w * 0.62, axis, spin)        # the polyp: a dome and arms that bend over the lip
        prof = [(0, -0.02), (core, 0.06 * w), (core * 0.86, 0.36 * w), (0, 0.62 * w)] if p.lod == 0 else [(0, -0.02), (core, 0.1 * w), (0, 0.6 * w)]
        p.add(K.lathe(prof, p.q(6, 6, 0), m), lambda c, t, k: glow(t * 0.8), GLOW, 0.2, top.y)
        for j in range(arm):
            a = 360 * j / arm + q.uniform(-8, 8)
            ln = w * q.uniform(1.25, 1.6)
            o = direction(a)
            pts = [m @ (o * core * 0.55 + UP * 0.28 * w), m @ (o * core * 0.95 + UP * (0.62 * w + ln * 0.42)), m @ (o * (core * 0.95 + ln * 0.62) + UP * (0.62 * w + ln * 0.62))]
            if p.lod == 0:
                p.add(arm_geo(pts, w), lambda c, t, k: glow(0.2 + 0.8 * t), GLOW, 0.5, top.y)
            else:
                p.add(K.flake(pts[0], pts[2] - pts[0], m.to_3x3() @ UP, (pts[2] - pts[0]).length, w * 0.36, 0.3), lambda c, t, k: glow(0.2 + 0.8 * t), GLOW, 0.5, top.y)
        if p.lod == 0:                                        # luminous pores under every collar
            for s in range(1, storeys):
                for j in range(3):
                    c = path[round(24 * s / storeys)]
                    tan = (path[min(24, round(24 * s / storeys) + 1)] - path[round(24 * s / storeys) - 1]).normalized()
                    o = K.place((0, 0, 0), tan, spin + 120 * j + 60 * (s % 2)) @ Vector((0, 0, 1))
                    wall = w * lerp(1.0, 0.92, s / storeys)
                    p.add(spindle(c + o * wall * 0.885 + tan * w * 0.55, tan, w * 0.16, w * 0.40, w * 0.22, 4), lambda c2, t, k: glow(0.4 + 0.4 * t), GLOW, 0.0, c.y)
    for x, z, h, w, lx, lz, *_ in pipes:
        if h > H * 0.3:
            p.collider(x + lx * 0.25, z + lz * 0.25, w * 1.1, h * 0.95)
    p.deform(("displace", 0.10, 1.5, p.species + str(p.variant)))


def arm_geo(pts, w):
    """Tentacle: three-sided, bent once, closed (14 triangles)."""
    fr = K.frames(pts)
    rings = []
    for (c, x, y, _), rad, t in zip(fr[:2], (0.15, 0.13), (0.0, 0.5)):
        rings.append([(c + (x * math.cos(a) + y * math.sin(a)) * w * rad, t, 0.5) for a in (0, 2.094, 4.189)])
    mid = loft(rings, (pts[0] - (pts[1] - pts[0]).normalized() * w * 0.05, 0.0, 0.5), (pts[2], 1.0, 0.7))
    return mid


SPECIES = {
    "Kelp_Giant": dict(build=kelp_giant, category="tree", height=(9, 15), heights=(12.4, 11.2, 9.2, 15.0, 10.2, 13.4), trunk_radius=0.5,
                       blocks=True),
    "Coral_Fan": dict(build=coral_fan, category="tree", height=(4, 7), heights=(5.6, 6.2, 7.0, 4.8, 5.2, 4.2), trunk_radius=0.45, blocks=True),
    "Coral_Organ": dict(build=coral_organ, category="tree", height=(3, 6), heights=(4.8, 5.4, 3.1, 6.0, 4.4, 3.8), trunk_radius=1.2, blocks=True),
}
