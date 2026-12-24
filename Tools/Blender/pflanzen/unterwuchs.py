"""Planet Harvest · undergrowth: fern, broadleaf bush, blossom panicle, thorn thicket, glow pod, fallen log, sapling, reed.

One build function per species, see KIT_READY.md. The budget is 600 / 360 / 100 triangles, so the parts here are cheaper than
the ones of the kit: comb fronds (two triangles per leaflet), ribbons, thorns of three triangles, octahedral buds.
Odd variants form one family, even variants the other one; every variant exists at every LOD. L1 keeps the number of leaves of L0
and saves segments, because the game switches hard between the levels.
"""
import math

from mathutils import Vector, noise

import p_kit as K
from p_kit import GLOW, LEAF, UP, WOOD, Geo, bark, direction, lerp, mix, ramp

GOLDEN = 137.508


# ------------------------------------------------------------------ cheap parts
def facing(g, want):
    """Turns every face so that its normal points along want(face centre)."""
    out = []
    for q in g.f:
        a, b, c = g.v[q[0]], g.v[q[1]], g.v[q[2]]
        mid = (a + b + c) / 3
        out.append(q if (b - a).cross(c - a).dot(want(mid)) >= 0 else tuple(reversed(q)))
    g.f = out
    return g


def turned(g, want):
    """Like facing(), for a sheet with uniform winding: flips all faces or none, so folded parts stay consistent."""
    total = 0.0
    for q in g.f:
        a, b, c = g.v[q[0]], g.v[q[1]], g.v[q[2]]
        total += (b - a).cross(c - a).dot(Vector(want((a + b + c) / 3)).normalized())
    if total < 0:
        g.f = [tuple(reversed(q)) for q in g.f]
    return g


def rows_of(points, side):
    """(point, upper side, tangent) along a path whose leaf surface keeps one horizontal side direction."""
    pts = [Vector(p) for p in points]
    side = Vector(side)
    out = []
    for i, c in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        out.append((c, t.cross(side).normalized(), t))
    return out


def even(points, steps, start=0.0):
    """Path resampled in equal steps by length; `start` = share of the length before the second point (bare stalk)."""
    fine = K.spline(points, 48)
    run = [0.0]
    for a, b in zip(fine, fine[1:]):
        run.append(run[-1] + (b - a).length)
    out = []
    for s in ([0.0] + [lerp(start, 1.0, i / (steps - 1)) for i in range(steps)] if start else [i / steps for i in range(steps + 1)]):
        x = s * run[-1]
        i = next((j for j in range(1, len(run)) if run[j] >= x - 1e-9), len(run) - 1)
        out.append(fine[i - 1].lerp(fine[i], (x - run[i - 1]) / max(1e-9, run[i] - run[i - 1])))
    return out


def comb(points, side, reach, start=1, sweep=0.45, drop=0.3, rib=0.002, profile=(0.55, 1.0, 0.92, 0.7, 0.42, 0.2)):
    """Pinnate frond from triangles: leaflets sit alternately left and right on the path from point `start` on, each one
    spans two path steps, so the frond never pinches to a point. Folded along the rib; upper and lower side lie 2 * rib
    apart (no visible slit). 2 triangles a leaflet. t along the frond, k = 1 on the rib, 0.45 at the tips, 0 below."""
    fr = rows_of(points, side)
    side = Vector(side)
    g = Geo()
    n = len(fr) - 1
    for i, (c, up, _) in enumerate(fr):
        for h, k in ((rib, 1.0), (-rib, 0.0)):
            g.v.append(c + up * h)
            g.t.append(i / n)
            g.k.append(k)
    for i in range(start, n):
        e = min(i + 2, n)
        (a, up, t), (b, _, _) = fr[i], fr[e]
        s = (i - start) / max(1, n - 1 - start)
        ln = reach * K.sample(profile, s)
        tip = a.lerp(b, 0.6) + side * (ln if (i - start) % 2 else -ln) + t * ln * sweep * (1 + s) - up * ln * drop
        g.v.append(tip)
        g.t.append(e / n)
        g.k.append(0.45)
        for q, sign in (((2 * i, len(g.v) - 1, 2 * e), 1), ((2 * i + 1, len(g.v) - 1, 2 * e + 1), -1)):
            g.f += facing(Geo(g.v, [q]), lambda m: up * sign).f
    return g


def ribbon(points, side, width, profile=(0.6, 1.0, 0.8, 0.0), ridge=0.18, thick=0.05, shut=True):
    """Closed roof-shaped blade along a path (6 triangles a segment, 3 for the last one). The first row stays open and has to
    be buried. The upper side is tangent x side."""
    fr = rows_of(points, side)
    side = Vector(side)
    g = Geo()
    n = len(fr) - 1
    for i in range(1, n):                                        # a sharp kink: the section belongs to the part before it
        way = (fr[i][0] - fr[i - 1][0]).normalized()
        if way.dot(fr[i][2]) < 0.25:
            fr[i] = (fr[i][0], way.cross(side).normalized(), way)
    for i, (c, up, _) in enumerate(fr[:-1]):
        w = width * 0.5 * K.sample(list(profile), i / n)
        g.v += [c - side * w, c + up * (ridge * 2 * w + thick * width), c + side * w]
        g.t += [i / n] * 3
        g.k += [0.35, 1.0, 0.35]
    g.v.append(fr[-1][0])
    g.t.append(1.0)
    g.k.append(0.6)
    for i in range(n):
        a, b = 3 * i, 3 * i + 3
        for j in range(3):
            j2 = (j + 1) % 3
            g.f.append((a + j, a + j2, b + j2, b + j) if i < n - 1 else (a + j, a + j2, b))
    # the winding follows from the section, so it is the same for every segment, however sharp the bend
    mid = (g.v[0] + g.v[1] + g.v[2]) / 3
    first = turned(Geo(g.v, g.f[:3]), lambda m: m - mid)
    if first.f[0] != g.f[0]:
        g.f = [tuple(reversed(q)) for q in g.f]
    # a blade that kinks by more than a right angle: its tip lies on the near side of the last section, so the tip turns
    # inside out and the section shows; turn the three faces and close the section (1 triangle, shut = False saves it)
    a = 3 * (n - 1)
    flat = (g.v[a + 1] - g.v[a]).cross(g.v[a + 2] - g.v[a])
    if n > 1 and flat.dot(fr[n][0] - fr[n - 1][0]) * flat.dot(fr[n - 1][0] - fr[n - 2][0]) < 0:
        g.f[-3:] = [tuple(reversed(q)) for q in g.f[-3:]]
        cap = (a, a + 1, a + 2)
        if shut:
            g.f.append(cap if flat.dot(fr[n - 1][0] - fr[n - 2][0]) > 0 else tuple(reversed(cap)))
    return g


def thorn(base, along, length, r, shut=False):
    """Spike of four triangles; `shut` = False leaves the base open (3 triangles, for a buried base)."""
    along = Vector(along).normalized()
    x = along.orthogonal().normalized()
    y = along.cross(x)
    base = Vector(base)
    v = [base + (x * math.cos(a) + y * math.sin(a)) * r for a in (0, 2.094, 4.189)] + [base + along * length]
    return facing(Geo(v, [(0, 1, 3), (1, 2, 3), (2, 0, 3)] + ([(0, 1, 2)] if shut else []), [0, 0, 0, 1], [0.2, 0.5, 0.35, 1.0]), lambda m: m - base - along * length * 0.3)


def bud(centre, axis, r, h, n=4, spin=0.0):
    """Closed blossom knob: two pyramids on a ring (2n triangles). t = 0 below .. 1 on top."""
    m = K.place(centre, axis, spin)
    v = [m @ Vector((0, -h * 0.35, 0))] + [m @ Vector((math.sin(2 * math.pi * j / n) * r, h * 0.12, math.cos(2 * math.pi * j / n) * r))
                                           for j in range(n)] + [m @ Vector((0, h * 0.65, 0))]
    f = [(0, 1 + (j + 1) % n, 1 + j) for j in range(n)] + [(n + 1, 1 + j, 1 + (j + 1) % n) for j in range(n)]
    c = Vector(centre)
    return facing(Geo(v, f, [0.0] + [0.5] * n + [1.0], [0.0] + [0.55] * n + [1.0]), lambda q: q - c)


def star(centre, radii, rng, spike=1.3, dent=0.72, detail=1):
    """Spiky leaf mass (80 triangles): the corners of an icosahedron stick out, the edge middles sink in. k = 1 on tips."""
    v, f = K._ico(detail)
    m = K.place(centre, (rng.uniform(-0.3, 0.3), 1, rng.uniform(-0.3, 0.3)), rng.uniform(0, 360))
    g = Geo()
    for i, p in enumerate(v):
        out = i < 12
        r = (spike if out else dent) * (rng.uniform(0.85, 1.15) if detail else rng.uniform(0.82, 1.16))
        q = m @ Vector((p.x * radii[0] * r, p.y * radii[1] * r, p.z * radii[2] * r))
        g.v.append(q)
        g.t.append(1.0 if out else 0.0)
        g.k.append(K.clamp01((0.75 if out else 0.12) + 0.25 * p.y) if detail else 0.38 + 0.3 * p.y)
    g.f = list(f)
    return g


def pleated(g, up, length, amount=0.035):
    """Lateral veins for a leaf() of the kit: the margin zigzags up and down from row to row, every second row is lighter."""
    up = Vector(up).normalized()
    for i in range(0, len(g.v) - 1, 3):
        odd = (i // 3) % 2
        for j in (i, i + 2):
            g.v[j] = g.v[j] + up * length * amount * (-1 if odd else 1)
            g.k[j] = 0.12 if odd else 0.5
    return g


def gores(profile, count, share, m):
    """Pod skin split into wide husk gores and narrow glowing slits, returns (husk, slits). Closed at both ends."""
    out = []
    for part in (0, 1):
        g = Geo()
        for j in range(count):
            a0 = 360 / count * (j + (0 if part == 0 else share))
            a1 = a0 + 360 / count * (share if part == 0 else 1 - share)
            base = len(g.v)
            for i, (r, y) in enumerate(profile):
                for a in (a0, a1):
                    g.v.append(m @ (direction(a) * r + UP * y))
                    g.t.append(i / (len(profile) - 1))
                    g.k.append(0.35 + 0.3 * (i % 2))
            for i in range(len(profile) - 1):
                q = [base + 2 * i, base + 2 * i + 1, base + 2 * i + 3, base + 2 * i + 2]
                g.f.append(tuple(q))
        mid = m @ (UP * (profile[-1][1] * 0.5))
        out.append(facing(K.clean(g), lambda q: q - mid))
    return out


def shelf(m, r, thick, rng, n=6, full=True):
    """Shelf fungus: bulging half disc with a wavy rim (4n triangles, 2n when not full). Origin on the trunk, +z outwards.
    t = distance from the trunk, k = 1 on the upper side."""
    wave = [rng.uniform(0.86, 1.12) for _ in range(n + 1)]
    rows = [(0.72, thick * 0.55, 1.0)] if full else []
    rows.append((1.0, 0.0, 0.7))
    g = Geo([m @ Vector((0, thick, -r * 0.15)), m @ Vector((0, -thick * 1.3, -r * 0.15))], [], [0.0, 0.0], [1.0, 0.0])
    grid = []
    for s, y, k in rows:
        grid.append(len(g.v))
        for j in range(n + 1):
            a = math.radians(-100 + 200 * j / n)
            g.v.append(m @ Vector((math.sin(a) * r * s * wave[j], y - 0.06 * r * s, math.cos(a) * r * s * wave[j])))
            g.t.append(s)
            g.k.append(k)
    for j in range(n):
        g.f.append((0, grid[0] + j, grid[0] + j + 1))
        if full:
            g.f.append((grid[0] + j, grid[1] + j, grid[1] + j + 1, grid[0] + j + 1))
        g.f.append((1, grid[-1] + j + 1, grid[-1] + j))
    mid = m @ Vector((0, 0, r * 0.2))
    return facing(g, lambda q: q - mid)


def toad(p, foot, axis, h, r, n, tones, tag, anchor=None):
    """Small mushroom: 4n + 6 triangles."""
    m = K.place(foot, axis, p.rng(tag).uniform(0, 360))
    shade = ramp(*tones)
    if p.lod == 2:
        p.add(thorn(m @ Vector((0, -0.04, 0)), axis, h + r * 0.3, r * 0.35), "stem", LEAF, 0, anchor)
    else:
        p.add(K.tube([m @ Vector((0, -0.04, 0)), m @ Vector((0, h, 0))], [r * 0.3, r * 0.2], 3, tip=False), "stem", LEAF, 0, anchor)
    g = K.lathe([(0, h + r * 0.1), (r, h - r * 0.08), (r * 0.72, h + r * 0.42), (0, h + r * 0.62)], n, m)
    p.add(g, lambda v, t, k: rgbmix("gill", t, shade), LEAF, 0, anchor, 0.05, tag)


def rgbmix(under, t, shade):
    return K.rgb(under) if t < 0.2 else shade((t - 0.33) * 1.5)


# ------------------------------------------------------------------ giant fern
def fern_giant(p):
    """Shuttlecock of pinnate fronds on a woolly crown, with curled young fronds."""
    r = p.rng("form")
    H = p.H
    count = p.pick(8, 9, 8, 9, 9, 8)
    reach = p.pick(1.35, 1.55, 1.0, 1.3, 1.5, 1.25)       # how far the tips go out
    rise = p.pick(0.92, 0.62, 1.05, 0.8, 0.72, 0.9)       # height of the arch over H
    fall = p.pick(0.42, 0.5, 0.22, 0.45, 0.32, 0.5)       # how deep the tips hang below the arch
    broad = p.pick(0.34, 0.32, 0.29, 0.36, 0.38, 0.33)
    stump = p.pick(0.12, 0.10, 0.16, 0.62, 0.08, 0.2)
    crowns = [(Vector((0, 0, 0)), count)] if p.variant != 6 else [(Vector((-0.28, 0, 0.1)), 5), (Vector((0.42, 0, -0.18)), 3)]
    odd = p.variant % 2
    shade = ramp("teal_dark", "teal", "teal", "teal_light") if odd else ramp("leaf_dark", "leaf_mid", "leaf", "leaf_lime")
    under = mix("teal_dark", "teal", 0.35) if odd else mix("leaf_dark", "leaf_mid", 0.3)
    n = 0
    for ci, (at, fronds) in enumerate(crowns):
        size = 1.0 if ci == 0 else 0.8
        spin = r.uniform(0, 360)
        if p.lod < 2:
            p.add(K.tube([at - UP * 0.5, at + UP * stump * 0.6, at + UP * (stump + 0.12)], [0.17, 0.15, 0.09], p.q(6, 3, 3)),
                  bark("bark_dark", "bark", "ash", 4.0), WOOD)
        else:
            p.add(K.tube([at - UP * 0.5, at + UP * (stump + 0.05)], [0.17, 0.12], 3, tip=False), "bark", WOOD)
        outer = math.ceil(fronds * 0.62)
        for i in range(fronds):
            g = p.rng("frond%d" % n)
            inner = i >= outer                              # the last ones stand steeper in the middle
            a = spin + (360 * i / outer if not inner else 40 + 360 * (i - outer) / (fronds - outer)) + g.uniform(-14, 14)
            out = reach * size * g.uniform(0.85, 1.12) * (0.62 if inner else 1.0)
            top = H * rise * size * g.uniform(0.9, 1.05) * (1.12 if inner else 0.86)
            tipy = top * (1 - fall * g.uniform(0.7, 1.2) * (0.5 if inner else 1.0))
            sway, roll = g.uniform(-0.2, 0.2), g.uniform(-14, 14)
            d, side = direction(a), direction(a + 90, roll)
            foot = at + UP * stump
            keys = [foot, foot + d * out * 0.16 + UP * (top - stump) * 0.55, foot + d * out * 0.55 + UP * (top - stump),
                    foot + d * out * 0.9 + direction(a + 90) * sway * 0.6 + UP * (lerp(top, tipy, 0.55) - stump),
                    foot + d * out * 1.12 + direction(a + 90) * sway + UP * (tipy - stump)]
            colour = lambda v, t, k: under if k < 0.05 else shade(0.12 + 0.55 * k + 0.4 * t)   # noqa: E731
            tag = "frond%d" % n
            n += 1
            if p.lod == 2:
                pts = even(keys, 8)
                p.add(ribbon([pts[0], pts[4 if inner else 5], pts[8]], side, broad * p.pick(1.0, 0.95, 1.25, 0.9, 0.85, 0.95), (0.12, 1.0, 0.0), 0.14), colour, LEAF, 1.0,
                      None, 0.09, tag)
                continue
            w = broad * size * (0.85 if inner else 1.0) * p.q(1.0, 1.0, 0)
            # nearly horizontal leaflets with an own tooth each; the bare stalk is a thin tube
            pts = even(keys, p.q(26, 16, 0), 0.13)
            p.add(comb(pts, side, w * 1.06, 1, p.q(0.18, 0.2, 0), 0.24, 0.002, (0.42, 0.9, 1.0, 0.86, 0.6, 0.28)), colour, LEAF, 1.0, None, 0.09, tag)
            p.add(K.tube([pts[0] - UP * 0.05, pts[1]], [0.028, 0.02], 3, tip=False), "bark", LEAF)
        if p.lod == 0 and ci == 0:                          # fiddleheads
            for i in range(p.pick(2, 1, 3, 2, 1, 1)):
                g = p.rng("curl%d" % i)
                a, h, c = g.uniform(0, 360), H * g.uniform(0.3, 0.5), g.uniform(0.07, 0.1)
                d = direction(a)
                foot = at + d * 0.07 + UP * stump
                pts = [foot, foot + d * 0.1 + UP * h * 0.6]
                mid = foot + d * (0.1 + c) + UP * h
                pts += [mid + (-d * math.cos(x) + UP * math.sin(x)) * c * (1 - x / 7.5) for x in (0.0, 1.4, 2.8, 4.2)]
                p.add(K.tube(pts, [0.035, 0.035, 0.04, 0.045, 0.03], 3), ramp("bark", "leaf_lime", "moss_light")(0.6), LEAF, 0.3, None, 0.1)
    p.deform(("displace", 0.22, 0.9, p.species + str(p.variant)), ("bend", p.pick(6, 10, 4, 12, 8, 5), r.uniform(0, 360)),
             ("twist", r.uniform(-25, 25)))


# ------------------------------------------------------------------ broadleaf bush
def bush_broadleaf(p):
    """Dome of large folded leaves with raised midrib and pleated veins around a dark leafy core."""
    r = p.rng("form")
    H = p.H
    count = p.q(p.pick(27, 26, 25, 26, 36, 16), p.pick(27, 26, 25, 26, 36, 16), p.pick(20, 20, 20, 20, 20, 16))
    full = p.pick(27, 26, 25, 26, 36, 16)
    size = p.pick(0.80, 0.84, 0.76, 0.86, 0.64, 1.12)
    ratio = p.pick(0.62, 0.56, 0.60, 0.64, 0.66, 0.52)
    wide = p.pick(0.52, 0.70, 0.42, 0.54, 0.56, 0.42)
    lean = p.pick(0.0, 0.1, 0.05, 0.35, 0.0, 0.1)
    odd = p.variant % 2
    seg = p.q(p.pick(4, 4, 4, 4, 3, 6), 2 if p.variant != 6 else 4, 0)
    shade = ramp("leaf_mid", "leaf", "leaf", "leaf_lime") if odd else ramp("teal_dark", "teal", "teal_light", "teal_light")
    young = ramp("leaf", "leaf_lime", "leaf_lime", "moss_light") if odd else ramp("teal", "teal_light", "leaf_lime")
    ld = direction(r.uniform(0, 360)) * lean
    core = Vector((0, H * 0.27, 0)) + ld * 0.5
    heart = K.blob(core, (wide * 0.62, H * (0.36 if p.variant != 6 else 0.28), wide * 0.62), p.rng("core"), 0, 0.12)
    for v in heart.v:
        if v.y < core.y:
            v.x, v.y, v.z = v.x * 0.5, core.y - (core.y - v.y) * 1.6, v.z * 0.5
    p.add(heart,
          lambda v, t, k: mix("leaf_dark" if odd else "teal_dark", "leaf_mid" if odd else "teal", 0.55 * k), LEAF)
    for i in ((j + 1) * full // count - 1 for j in range(count)):    # the far LOD leaves some out, the others stay
        g = p.rng("leaf0.%d" % i)
        x = (i + 0.5) / full                               # 0 = skirt, 1 = top
        high = math.asin(min(1.0, x ** 0.9)) / (math.pi / 2)
        a = i * GOLDEN + g.uniform(-14, 14)
        pitch = lerp(-14, 80, high) + g.uniform(-10, 10)
        d = direction(a)
        s = size * g.uniform(0.85, 1.15) * lerp(1.05, 0.8, high)
        spot = core + ld * high * 0.8 + d * wide * 0.43 * math.cos(high * math.pi / 2) + UP * H * (0.36 * high - 0.08 * (1 - high))
        droop = lerp(0.40, 0.12, high) * g.uniform(0.8, 1.3)
        along, up = direction(a, pitch), direction(a + 180, 90 - pitch)
        tint = young if high > 0.72 else shade
        fresh = 0.25 * high + g.uniform(-0.05, 0.12)
        colour = lambda v, t, k: tint(fresh + 0.62 * k + 0.15 * t)   # noqa: E731
        if p.lod == 2:
            tip = along + up * 0.13 - UP * droop               # straight to the tip of the bent leaf
            leaf = K.flake(spot - along * s * 0.12, tip, up, s * 1.1 * tip.length, s * ratio * 1.35, 0.15)
        else:
            leaf = K.leaf(spot, along, up, s, s * ratio * p.q(1.0, 1.04, 0), seg, "broad", 0.16, droop, 0.17, 0.02)
            if p.lod == 0:
                leaf = pleated(leaf, up, s, 0.03 if seg < 6 else 0.02)
        p.add(leaf, colour, LEAF, 0.9, None, 0.07, "leaf%d" % i)
    if p.lod == 0 and p.variant in (3, 6):                  # fruit between the leaves
        for i in range(p.pick(0, 0, 5, 0, 0, 5)):
            g = p.rng("fruit%d" % i)
            a = i * 72 + g.uniform(-20, 20)
            at = core + direction(a, g.uniform(20, 55)) * wide * 1.05 + UP * H * 0.12
            p.add(bud(at, direction(a, 40), 0.075, 0.15), ramp("fruit_dark", "fruit")(0.8), LEAF, 0, None, 0.08)
    p.deform(("displace", 0.16, 0.7, p.species + str(p.variant)), ("taper", p.pick(0.0, -0.1, 0.15, 0.05, -0.05, 0.1)),
             ("twist", r.uniform(-20, 20)))


# ------------------------------------------------------------------ blossom panicle
def flower_panicle(p):
    """Tall stalks with knobbly pink blossom spikes over a rosette of folded leaves."""
    r = p.rng("form")
    H = p.H
    odd = p.variant % 2
    spikes = p.pick(4, 3, 3, 4, 5, 3)
    long = p.pick(0.46, 0.55, 0.52, 0.42, 0.38, 0.6)        # share of the stalk that carries blossoms
    thick = p.pick(0.17, 0.16, 0.20, 0.14, 0.14, 0.18)
    nod = p.pick(0.05, 0.42, 0.10, 0.5, 0.05, 0.3)
    spread = p.pick(0.32, 0.5, 0.25, 0.55, 0.42, 0.4)
    petals = ramp("blossom_dark", "blossom", "blossom", "blossom_light") if odd else ramp("blossom_dark", "blossom_dark", "cap_pink", "cap_pink_light")
    green = ramp("leaf_mid", "leaf", "leaf", "leaf_lime") if odd else ramp("leaf_dark", "leaf_mid", "leaf", "leaf")
    spin = r.uniform(0, 360)
    shown = spikes
    knobs = {3: 13, 4: 9, 5: 7}[spikes]
    for i in range(spikes):
        g = p.rng("spike%d" % i)
        a = spin + 360 * i / spikes + g.uniform(-22, 22)
        h = H * (1.0 if i == 0 else g.uniform(0.66, 0.9))
        out = spread * (0.35 if i == 0 else g.uniform(0.85, 1.2))
        fat = thick * g.uniform(0.88, 1.1) * (1.0 if i == 0 else 0.9)
        d = direction(a)
        if i >= shown:
            continue
        path = K.spline([d * 0.05 - UP * 0.5, d * out * 0.3 + UP * h * 0.33, d * out * 0.8 + UP * h * 0.72, d * (out + nod * h * 0.4) + UP * h * (1 - nod * 0.12)],
                        12)
        stalk = K.tube([path[k] for k in p.q((0, 3, 6, 9), (0, 8), (0, 8))], [0.035, 0.028, 0.02], 3, tip=False) if p.lod < 2 else \
            thorn(path[0], path[9] - path[0], (path[9] - path[0]).length, 0.05)
        p.add(stalk, ramp("vine", "leaf_mid")(0.5), LEAF)
        if p.lod == 1:
            p.add(thorn(path[8], path[12] - path[8], (path[12] - path[8]).length, 0.05), petals(0.3), LEAF, 0.3)
        first = int(12 * (1 - long))
        a0, tip = path[first], path[-1]
        axis = (tip - path[9]).normalized()
        fr = K.frames(path[first:])
        if p.lod == 0:
            p.add(K.tube([a0, path[(first + 12) // 2], tip], [fat * 0.2, fat * 0.4, fat * 0.1], 3), petals(0.3), LEAF, 0.3)
        # knobs in golden angle steps around the stalk, large below, single buds on top
        many = p.q(knobs, knobs, 2)
        for j in range(many):
            s = (j + 0.3) / many
            c, x, y, t = fr[min(len(fr) - 1, int(s * (len(fr) - 1) + 0.5))]
            b = math.radians(j * GOLDEN + g.uniform(-15, 15))
            o = x * math.cos(b) + y * math.sin(b)
            if p.lod < 2:                                   # three-sided knobs of L1 a little wider: same outline
                rad, off, tall = fat * lerp(0.86, 0.40, s ** 1.2) * p.q(1, 1.13, 0), fat * lerp(0.52, 0.12, s), 1.7
            else:                                           # two long knobs, tip to foot
                lo, hi = path[lerp(first, 12, j / 2).__trunc__()], path[lerp(first, 12, (j + 1) / 2).__trunc__()]
                c, t, o, off = lo.lerp(hi, 0.35), (hi - lo).normalized(), UP, 0.0
                rad = fat * (1.3 if j == 0 else 0.95) * 1.12
                tall = (hi - lo).length * 1.08 / rad
            p.add(bud(c + o * off, o * p.q(0.8, 0.8, 0) + t, rad, rad * tall, p.q(4, 3, 3), g.uniform(0, 90)),
                  lambda v, q, k: petals(0.22 + 0.42 * k + 0.4 * s), LEAF, 0.4, None, 0.08, "b%d.%d" % (i, j))
        if p.lod == 0:
            p.add(bud(tip, axis, fat * 0.26, fat * 0.9, 3), petals(0.95), LEAF, 0.5)
    leaves = p.pick(9, 8, 11, 7, 8, 9)
    shown = p.q(leaves, leaves, min(leaves, (98 - 15 * spikes) // 4))
    for i in (j * leaves // shown for j in range(shown)):
        g = p.rng("leaf%d" % i)
        a = i * GOLDEN + g.uniform(-12, 12)
        pitch = lerp(18, 66, i / leaves) + g.uniform(-6, 6)
        ln = H * p.pick(0.42, 0.40, 0.46, 0.42, 0.46, 0.38) * g.uniform(0.85, 1.15)
        along, up = direction(a, pitch), direction(a + 180, 90 - pitch)
        base = direction(a) * 0.05 - UP * 0.04
        colour = lambda v, t, k: green(0.62 * k + 0.4 * t)     # noqa: E731
        if p.lod == 2 or p.lod and leaves > 9:
            tip = along + up * 0.1 - UP * 0.38                 # straight to the tip of the bent leaf
            leaf = (K.flake if p.lod == 2 else K.chip)(base, tip, up, ln * tip.length, ln * 0.4, 0.2)
        elif p.lod:
            leaf = K.leaf(base, along, up, ln, ln * 0.4, 2 if i * 9 < 360 - p.geo.tris() + 9 * i - 6 * (leaves - i) - 3 else 1, "lance", 0.12, 0.38, 0.2, 0.02)
        else:
            leaf = K.leaf(base, along, up, ln, ln * 0.38, 3, "lance", 0.12, 0.38, 0.2, 0.02)
        p.add(leaf, colour, LEAF, 0.5, None, 0.07, "leaf%d" % i)
    p.deform(("displace", 0.14, 0.7, p.species + str(p.variant)), ("bend", p.pick(5, 14, 3, 18, 7, 10), r.uniform(0, 360)))


# ------------------------------------------------------------------ thorn thicket
def thicket_thorn(p):
    """Impassable bramble: thick arching canes with long pale thorns over a spiky dark leaf mass."""
    r = p.rng("form")
    H = p.H
    odd = p.variant % 2
    canes = p.pick(7, 7, 6, 7, 8, 6)
    wide = p.pick(1.25, 1.10, 1.40, 1.20, 1.15, 1.35)
    girth = p.pick(0.085, 0.10, 0.10, 0.085, 0.075, 0.115)
    wood = ramp("mauve_dark", "mauve", "mauve_light") if odd else ramp("bark_dark", "bark", "bark_light")
    mass = ramp("leaf_deep", "leaf_dark", "leaf_mid", "leaf_lime") if odd else ramp("olive_dark", "olive_dark", "olive", "olive_light")
    spike = ramp("cap_pink", "stem", "dots")
    a = r.uniform(0, 360)
    lumps = [(direction(a) * wide * 0.36 + UP * H * 0.31, wide * 0.62, H * 0.40), (direction(a + 180) * wide * 0.4 + UP * H * 0.23, wide * 0.58, H * 0.31)]
    for i, (c, rad, hh) in enumerate(lumps):
        g = p.rng("mass%d" % i)
        body = star(c, (rad, hh, rad), g, 1.28, 0.74, 1) if p.lod < 2 else star(c, (rad, hh, rad), g, 1.22, 0.74, 0)
        p.add(body, lambda v, t, k: mass(0.05 + 0.9 * k), LEAF, 0.3, None, 0.05, "mass%d" % i)
    shown = p.q(canes, canes, 4)
    spin = r.uniform(0, 360)
    for i in (j * canes // shown for j in range(shown)):   # the far LOD leaves canes out, the others stay
        g = p.rng("cane%d" % i)
        a = spin + 360 * i / canes + g.uniform(-20, 20)
        d, side = direction(a), direction(a + 90)
        top = H * (1.0 if i == 0 else g.uniform(0.62, 0.94))
        th = girth * g.uniform(0.85, 1.15)
        skew = g.uniform(-0.6, 0.6)
        if odd or i % 3 == 2:                               # hoop that comes down again on the far side
            keys = [-d * wide * 0.55 - UP * 0.5, -d * wide * 0.72 + side * skew * 0.3 + UP * top * 0.55, side * skew + UP * top,
                    d * wide * 0.75 + side * skew * 0.6 + UP * top * 0.62, d * wide * 1.06 - UP * 0.35]
            radii = [th * 1.35, th * 1.1, th, th * 0.8, th * 0.4]
        else:                                               # claw that rises from the middle and hooks outwards
            keys = [d * 0.16 - UP * 0.5, d * wide * 0.12 + side * skew * 0.2 + UP * top * 0.4, d * wide * 0.42 + side * skew * 0.5 + UP * top * 0.86,
                    d * wide * 0.82 + side * skew * 0.7 + UP * top, d * wide * 1.12 + side * skew * 0.8 + UP * top * 0.78]
            radii = [th * 1.5, th * 1.25, th, th * 0.75, th * 0.25]
        fine = K.spline(keys, 24)
        seg = p.q(6, 4 if canes < 8 else 3, 2)
        path = [fine[round(24 * j / seg)] for j in range(seg + 1)] if p.lod != 1 else [fine[j] for j in K.thin(fine, seg + 1)]
        tone = lambda v, t, k: wood(0.15 + 0.5 * k + 0.35 * t)      # noqa: E731
        if p.lod == 2:                                      # a ribbon keeps its side; a coarse tube would twist in the bend
            bend = K.thin(fine[1:24], 4)                       # the peak and the sharpest corner
            p.add(ribbon([fine[1 + j] for j in bend], side, th * 2.5, (1.0, 0.9, 0.7, 0.0), 0.8, shut=False), tone, WOOD, 0.25, None, 0.05,
                  "cane%d" % i)
            continue
        p.add(K.tube(path, [x * p.q(1, 1.1, 0) for x in radii], 3), tone, WOOD, 0.25, None, 0.05, "cane%d" % i)
        thorns = p.q(6 if canes < 7 else 5 if canes < 8 else 4, 2 if canes < 7 else 1 if canes > 7 or i < 3 else 0, 0)
        fr = K.frames(path)
        for j in range(thorns):
            s = (j + 0.7) / (thorns + 0.3) * 0.86 + 0.1
            x = s * seg
            q = min(int(x), seg - 1)
            c = path[q].lerp(path[q + 1], x - q)
            b = math.radians(j * 118 + g.uniform(-25, 25) + i * 40)
            o = fr[q][1] * math.cos(b) + fr[q][2] * math.sin(b)
            if o.y < -0.2 and c.y < H * 0.5:
                o = -o
            ln = g.uniform(0.24, 0.40) * (H / 2.5)
            p.add(thorn(c, o - fr[q][3] * 0.35, ln + th, th * p.q(0.62, 0.8, 0), p.lod == 0), lambda v, t, k: spike(0.15 + 0.85 * t), WOOD, 0, c.y)
    p.deform(("displace", 0.34, 0.8, p.species + str(p.variant)), ("twist", p.pick(35, -40, 20, 50, -30, -20)))
    p.collider(0, 0, wide * 0.72, H * 0.72)


# ------------------------------------------------------------------ glow pod
def pod_glow(p):
    """Seed capsules: violet husk petals around a glowing heart, on curved stalks over teal leaves."""
    r = p.rng("form")
    H = p.H
    odd = p.variant % 2
    pods = p.pick(3, 3, 1, 2, 3, 3)
    size = p.pick(0.17, 0.16, 0.30, 0.20, 0.15, 0.17)
    gape = p.pick(0.55, 0.35, 0.75, 0.3, 0.95, 0.5)          # how far the husk opens
    husk = ramp("cap_violet_dark", "cap_violet_dark", "cap_violet", "cap_violet_light") if odd else ramp("cap_violet_dark", "blossom_dark", "blossom", "blossom_light")
    green = ramp("teal_dark", "teal", "teal", "teal_light")
    spin = r.uniform(0, 360)
    for i in range(pods):
        g = p.rng("pod%d" % i)
        a = spin + 360 * i / pods + g.uniform(-25, 25)
        d, side = direction(a), direction(a + 90)
        big = i == 0
        R = size * (1.0 if big else g.uniform(0.72, 0.9))
        ph = R * 2.5
        out = (0.08 if pods == 1 else 0.28) if big else g.uniform(0.3, 0.45)
        bow = g.uniform(-0.1, 0.1)
        if odd:                                             # upright goblets
            top = (H - ph) * (1.0 if big else g.uniform(0.45, 0.75))
            keys = [d * 0.05 - UP * 0.5, d * out * 0.9 + side * bow + UP * top * 0.45, d * out + UP * top]
            axis = (UP + d * g.uniform(0.1, 0.35)).normalized()
        else:                                               # lanterns hanging from a crook
            top = H * (1.0 if big else g.uniform(0.68, 0.85))
            keys = [-d * 0.03 - UP * 0.5, d * out * 0.1 + side * bow + UP * top * 0.6, d * out * 0.55 + UP * top * 0.98, d * (out + 0.1) + UP * top * 0.86]
            axis = (-UP + d * g.uniform(0.15, 0.4)).normalized()
        path = K.spline(keys, p.q(6, 3, 0)) if p.lod < 2 else [keys[0], keys[2]] if odd else [keys[0], keys[2], keys[3]]
        stalk = K.join([thorn(a, b - a, (b - a).length, w) for a, b, w in ((keys[0], keys[2] + UP * 0.03, 0.075), (keys[3], keys[2], 0.045))]) \
            if p.lod == 2 and not odd else K.tube(path, [0.045, 0.035, 0.03, 0.035], p.q(4, 3, 3), tip=False)
        p.add(stalk, lambda v, t, k: mix("teal_dark", "cap_violet_dark", t), LEAF)
        m = K.place(path[-1] - axis * R * 0.1, axis, g.uniform(0, 360))
        tag = "pod%d" % i
        y = path[-1].y
        if p.lod < 2:
            heart = K.lathe([(0, 0.06 * ph), (R * 0.80, 0.36 * ph), (R * 0.66, 0.70 * ph), (0, 0.92 * ph)], p.q(5, 4, 0), m)
            p.add(heart, lambda v, t, k: mix("teal_light", "glow_cyan", 0.3 + t), GLOW, 0, y)
            q3 = m.to_3x3()
            seg3 = p.lod == 0 or pods < 3                   # three pods of L1: petals of two pieces
            for j in range(5):
                b = 72 * j + g.uniform(-5, 5)
                lip = gape * g.uniform(0.8, 1.2)
                o = direction(b)
                pts = [m @ q for q in (o * 0.02, o * R + UP * ph * 0.30, o * R * lerp(0.92, 1.12, lip) + UP * ph * 0.68,
                                       o * R * lerp(0.35, 1.7, lip) + UP * ph * lerp(1.12, 0.96, lip))]
                if not seg3:
                    pts = [pts[0], pts[1].lerp(pts[2], 0.5), pts[3]]
                p.add(ribbon(pts, q3 @ -direction(b + 90), R * 1.32, (0.35, 1.0, 0.8, 0.0) if seg3 else (0.35, 1.05, 0.0), 0.12, 0.03),
                      lambda v, t, k: husk(0.15 + 0.35 * k + 0.55 * t), LEAF, 0.2, y, 0.05, "%s.%d" % (tag, j))
        else:
            prof = [(0, 0), (R * 1.06, 0.34 * ph), (R * 0.9, 0.72 * ph), (0, 1.02 * ph)] if pods == 1 else [(0, 0), (R * 1.35, 0.5 * ph), (0, 1.08 * ph)]
            skin, slits = gores(prof, 3, 0.86, m)
            p.add(skin, lambda v, t, k: husk(0.15 + 0.7 * t), LEAF, 0, y, 0.05, tag)
            p.add(slits, "glow_cyan", GLOW, 0, y)
    leaves = p.pick(9, 8, 12, 11, 8, 8)
    shown = p.q(leaves, leaves, min(leaves, (98 - p.geo.tris()) // 4))
    for i in (j * leaves // shown for j in range(shown)):
        g = p.rng("leaf%d" % i)
        a = i * GOLDEN + g.uniform(-12, 12)
        pitch = lerp(12, 58, i / leaves) + g.uniform(-6, 6)
        ln = H * p.pick(0.58, 0.52, 0.60, 0.58, 0.64, 0.50) * g.uniform(0.85, 1.15)
        along, up = direction(a, pitch), direction(a + 180, 90 - pitch)
        base = direction(a) * 0.03 - UP * 0.03
        if p.lod == 2:
            tip = along + up * 0.13 - UP * 0.42
            leaf = K.flake(base, tip, up, ln * tip.length, ln * 0.54, 0.2)
        else:
            leaf = K.leaf(base, along, up, ln, ln * 0.42, p.q(3, 2, 0), "drop", 0.16, 0.42, 0.18, 0.02)
        p.add(leaf, lambda v, t, k: mix(green(0.6 * k + 0.35 * t), "cap_violet", 0.35 * max(0.0, t - 0.7)), LEAF, 0.4, None, 0.07, "leaf%d" % i)
    if p.lod == 0:
        for i in range(p.pick(0, 0, 6, 4, 0, 0)):           # tiny buds at the foot of the single and the twin pod
            g = p.rng("bulb%d" % i)
            a = i * 63 + g.uniform(-15, 15)
            c = direction(a) * g.uniform(0.2, 0.34)
            h = g.uniform(0.14, 0.26)
            p.add(K.tube([c - UP * 0.1, c + UP * h], [0.015, 0.012], 3, tip=False), "cap_violet_dark", LEAF)
            p.add(bud(c + UP * h, UP, 0.05, 0.13), husk(0.8), LEAF, 0, None, 0.08)
    p.deform(("displace", 0.09, 0.5, p.species + str(p.variant)), ("bend", p.pick(6, 8, 4, 10, 5, 12), r.uniform(0, 360)))


# ------------------------------------------------------------------ fallen log
def log_fallen(p):
    """Rotting trunk on the ground: jagged hollow end, root plate (odd) or snapped limb (even), moss, shelf fungi, sprouts."""
    r = p.rng("form")
    odd = p.variant % 2
    p.fit = False                                           # the length is the measure here, not the height
    L = p.pick(5.5, 4.8, 5.9, 5.4, 4.9, 4.2)
    R = p.pick(0.52, 0.56, 0.46, 0.50, 0.60, 0.64)
    bow = p.pick(0.25, -0.35, 0.5, 0.3, -0.2, 0.15)
    tilt = p.pick(0.16, 0.05, 0.30, 0.18, 0.05, 0.0)        # the root plate keeps one end off the ground
    lie = R * 0.62
    n, seg = p.q(9, 8, 5), p.q(7, 5, 2)
    keys = [Vector((-L / 2, lie + tilt, bow * 0.6)), Vector((-L / 6, lie + tilt * 0.5, -bow * 0.4)), Vector((L / 6, lie, -bow * 0.5)), Vector((L / 2, lie - 0.02, bow * 0.5))]
    path = K.spline(keys, seg)
    radii = [R * 1.12, R, R * 0.96, R * 0.86, R * 0.84] if odd else [R * 0.94, R, R * 1.02, R * 0.95, R * 0.92]
    wood = bark("bark_dark", "bark", "bark_light", 1.3) if odd else bark("mauve_dark", "mauve", "ash", 1.3)
    seed = Vector((r.uniform(0, 40), 0, r.uniform(0, 40)))

    def skin(v, t, k):
        c = wood(Vector((v.y * 1.5, v.x, v.z * 1.5)), t, k)
        m = noise.noise(v * 0.8 + seed) + 1.5 * (v.y - (lie + tilt * (0.5 - v.x / L))) / R - 0.62
        return mix(mix(c, "bark_light", 0.18), mix("leaf_mid", "moss", 0.5 + 0.5 * k), K.clamp01(m * 2.0))
    body = K.tube(path, radii, n, ridges=p.q(3, 0, 0), depth=0.07, twist=60, tip=False)
    p.add(body, skin, WOOD, 0, 0.0)

    def end(ring, centre, out, g, hollow):
        """Splintered end of the trunk; ring = positions of the open tube end."""
        m = len(ring)
        jag = [R * (g.uniform(0.35, 1.0) if g.random() < 0.38 else g.uniform(-0.05, 0.22)) for j in range(m)]
        if p.lod == 2:
            geo = Geo(ring + [centre + out * R * (0.02 if hollow else 0.25)], [(j, (j + 1) % m, m) for j in range(m)], [0.0] * m + [1.0])
            p.add(turned(geo, lambda q: out), lambda v, t, k: mix("ash", "bark_dark", t if hollow else 0), WOOD, 0, 0.0)
            return
        rim = [q + out * w for q, w in zip(ring, jag)]
        inner = [centre + (q - centre) * 0.70 + out * w * 0.7 for q, w in zip(ring, jag)]
        bark_ring = Geo(ring + rim, [(j, (j + 1) % m, m + (j + 1) % m, m + j) for j in range(m)], [0.5] * (2 * m), [0.4] * (2 * m))
        p.add(turned(bark_ring, lambda q: q - centre), skin, WOOD, 0, 0.0)
        face = Geo(rim + inner, [(j, (j + 1) % m, m + (j + 1) % m, m + j) for j in range(m)], [0.0] * m + [1.0] * m)
        p.add(turned(face, lambda q: out), lambda v, t, k: mix("ash", "bark_light", t), WOOD, 0, 0.0)
        if hollow and p.lod == 0:
            deep = [centre + (q - centre) * 0.52 - out * R * 1.1 for q in ring]
            wall = Geo(inner + deep, [(j, (j + 1) % m, m + (j + 1) % m, m + j) for j in range(m)], [0.0] * m + [1.0] * m)
            p.add(turned(wall, lambda q: centre - q), lambda v, t, k: mix("bark", "bark_dark", t), WOOD, 0, 0.0)
            geo = Geo(deep, [tuple(range(m))])
            p.add(turned(geo, lambda q: out), mix("bark_dark", (0.1, 0.05, 0.12), 0.6), WOOD, 0, 0.0)
        else:
            geo = Geo(inner + [centre - out * R * (0.35 if hollow else -0.1)], [(j, (j + 1) % m, m) for j in range(m)], [0.0] * m + [1.0])
            p.add(turned(geo, lambda q: out), lambda v, t, k: mix("bark_light", "bark_dark", t if hollow else 0.3), WOOD, 0, 0.0)

    end(body.v[-n:], path[-1], (path[-1] - path[-2]).normalized(), p.rng("end1"), True)
    back = (path[0] - path[1]).normalized()
    if not odd:
        end(body.v[:n], path[0], back, p.rng("end0"), False)
    else:                                                   # torn root plate
        arms = p.pick(6, 0, 6, 0, 6, 0)
        plate = path[0] + back * 0.10
        if p.lod == 0:
            hub = K.blob(plate, (R * 1.35, 0.26, R * 1.35), p.rng("hub"), 0, 0.2, 0, back)
            p.add(hub, lambda v, t, k: mix("bark_dark", "bark", k), WOOD, 0, 0.0)
        else:
            p.add(turned(Geo(body.v[:n] + [path[0] + back * 0.35], [(j, (j + 1) % n, n) for j in range(n)]), lambda q: back), "bark_dark", WOOD, 0, 0.0)
        for i in range(arms):
            g = p.rng("arm%d" % i)
            b = math.radians(360 * i / arms + g.uniform(-14, 14) + 12)
            o = Vector((0, math.cos(b), math.sin(b)))
            ln = R * g.uniform(1.6, 2.7) * (1.0 if o.y > -0.3 else 0.8)
            twist = Vector((0, -math.sin(b), math.cos(b))) * g.uniform(-0.35, 0.35) * ln
            pts = [plate + o * R * 0.35, plate + o * ln * 0.7 + back * 0.12 + twist * 0.4, plate + o * ln + back * g.uniform(-0.25, 0.5) + twist]
            if p.lod == 2:
                if i % 2 == 0:
                    p.add(thorn(pts[0], pts[2] - pts[0], (pts[2] - pts[0]).length, R * 0.34), "bark", WOOD, 0, 0.0)
                continue
            p.add(K.tube(pts, [R * 0.33, R * 0.2, R * 0.06], p.q(4, 3, 0)), bark("bark_dark", "bark", "bark_light", 3.0), WOOD, 0, 0.0)

    fr = K.frames(path)

    def spot(s):
        x = K.clamp01(s) * seg
        q = min(int(x), seg - 1)
        t = fr[q][3].lerp(fr[q + 1][3], x - q).normalized()
        return path[q].lerp(path[q + 1], x - q), K.sample(radii, s), t

    # moss blankets with scalloped edge that hang over the back of the log
    for i in range(p.q(2, 1, 0)):
        g = p.rng("moss%d" % i)
        s0 = (0.12, 0.52)[i] + g.uniform(0, 0.06)
        s1 = s0 + g.uniform(0.26, 0.36)
        side = g.uniform(-22, 22)
        nu, na = p.q(5, 3, 0), p.q(3, 3, 0)
        grid = Geo()
        for u in range(nu + 1):
            c, rad, t = spot(lerp(s0, s1, u / nu))
            z = t.cross(UP).normalized()
            up = z.cross(t).normalized()
            if up.y < 0:
                up = -up
            half = 0 if u in (0, nu) else (72 if u % 2 else 44) + g.uniform(-8, 8)
            for w in range(na + 1):
                b = math.radians(side + half * (2 * w / na - 1))
                edge = w in (0, na) or u in (0, nu)
                grid.v.append(c + (up * math.cos(b) + z * math.sin(b)) * rad * (0.90 if edge else 1.17))
                grid.t.append(0.0)
                grid.k.append(0.25 if edge else 1.0)
        for u in range(nu):
            for w in range(na):
                q = u * (na + 1) + w
                grid.f.append((q, q + 1, q + na + 2, q + na + 1))
        grid = K.clean(facing(grid, lambda m: UP + (m - path[seg // 2]) * 0.2))
        p.add(grid, lambda v, t, k: ramp("leaf_mid", "moss", "moss_light")(k), LEAF, 0, 0.0, 0.05, "moss%d" % i)

    # shelf fungi on the flanks
    shelves = p.pick(4, 4, 4, 4, 3, 5)
    tone = ("cap_orange_dark", "cap_orange", "cap_orange_light") if odd else ("cap_pink_dark", "cap_pink", "cap_pink_light")
    for i in range(p.q(shelves, shelves, 3 if odd else 2)):
        g = p.rng("shelf%d" % i)
        s = 0.30 + 0.52 * i / max(1, shelves - 1) + g.uniform(-0.03, 0.03)
        flank = (-1 if i % 4 != 3 else 1) * (1 if p.variant in (1, 2, 5) else -1)
        c, rad, t = spot(s)
        b = math.radians(g.uniform(-2, 38))
        o = Vector((0, math.sin(b), math.cos(b) * flank))
        m = K.Matrix.Translation(c + o * rad * 0.86) @ K.Matrix.Rotation(0 if flank > 0 else math.pi, 4, 'Y')
        g2 = shelf(m, g.uniform(0.24, 0.42) * (R / 0.46), 0.10, g, p.q(6, 4, 3), p.lod == 0)
        p.add(g2, lambda v, q, k: mix("gill", ramp(*tone)(0.15 + 0.6 * q), 1.0 if k > 0.3 else 0.0) if q < 0.95 else mix("dots", tone[2], 0.4), LEAF, 0, 0.0, 0.05, "shelf%d" % i)

    # toadstools on the back
    toads = p.pick(2, 3, 2, 3, 2, 2)
    for i in range(p.q(toads, toads if odd else 2, 1)):
        g = p.rng("toad%d" % i)
        c, rad, t = spot(p.pick(0.62, 0.3, 0.72, 0.36, 0.55, 0.5) + 0.055 * i + g.uniform(-0.01, 0.01))
        z = Vector((0, 0, 1)) * (0.35 * (i - 1) + g.uniform(-0.1, 0.1))
        axis = (UP + z).normalized()
        h = g.uniform(0.16, 0.30)
        toad(p, c + axis * rad * 0.93, axis, h, g.uniform(0.12, 0.2) * (1 if p.lod < 2 else 1.4), p.q(6, 5, 4), tone, "toad%d" % i, 0.0)

    # broken limb
    g = p.rng("limb")
    c, rad, t = spot(p.pick(0.42, 0.58, 0.5, 0.7, 0.3, 0.66))
    yaw = g.choice((-1, 1)) * g.uniform(0.3, 0.7)
    o = Vector((0.45, 1.0, yaw)).normalized()
    ln = p.pick(0.5, 0.9, 0.55, 1.05, 0.4, 0.75)
    if p.lod == 2 and odd:
        p.add(thorn(c + o * rad * 0.5, o, rad * 0.5 + ln, rad * 0.4), wood, WOOD, 0, 0.0)
    else:
        stub = [c + o * rad * 0.5, c + o * (rad + ln * 0.55), c + o * (rad + ln) + Vector((0.18, 0.02, 0))]
        p.add(K.tube(stub if p.lod == 0 else stub[::2], [rad * 0.36, rad * 0.24, rad * 0.16], p.q(5, 4, 3)), lambda v, t, k: mix(wood(v, t, k), "ash", 1.0 if t > 0.98 else 0), WOOD, 0, 0.0)

    # fern sprouts: the only part that moves in the wind
    for i in range(p.q(2, 1, 1)):
        c, rad, t = spot((0.2, 0.84)[i] + r.uniform(-0.03, 0.03))
        g = p.rng("sprout%d" % i)
        for j in range(p.q(3 if odd else 4, 1, 1)):
            d = direction(j * (120 if odd else 95) + g.uniform(-20, 20), g.uniform(35, 65))
            p.add((K.chip if p.lod < 2 else K.flake)(c + UP * rad * 0.9, d, UP, g.uniform(0.35, 0.55), 0.15), lambda v, t, k: ramp("leaf_mid", "leaf", "leaf_lime")(0.4 * k + 0.6 * t),
                  LEAF, 1.0, 0.0, 0.08, "sprout%d.%d" % (i, j))
    p.deform(("displace", 0.20, 1.1, p.species + str(p.variant)))
    steps = max(3, round(L / (R * 1.5)))
    for i in range(steps):
        c, rad, _ = spot((i + 0.5) / steps)
        p.collider(c.x, c.z, rad, c.y + rad)


# ------------------------------------------------------------------ sapling
def sapling(p):
    """Young umbrella tree: thin leaning stem, few layered crown pads, a skirt of shoots at the foot."""
    r = p.rng("form")
    H = p.H
    odd = p.variant % 2
    lean = p.pick(0.35, 0.12, 0.6, 0.25, 0.2, 0.5)
    girth = p.pick(0.085, 0.07, 0.10, 0.08, 0.075, 0.09)
    size = p.pick(0.78, 0.60, 0.85, 0.72, 0.66, 0.74)
    yaw = r.uniform(0, 360)
    d, side = direction(yaw), direction(yaw + 90)
    top = d * lean + UP * (H - 0.30)
    keys = [UP * -0.5, d * -0.05 + UP * 0.25, d * lean * 0.25 + side * 0.12 + UP * H * 0.45, top]
    path = K.spline(keys, 12)
    wood = bark("bark_dark", "bark", "bark_light", 2.5, 0.25)
    p.add(K.tube([path[i] for i in p.q((0, 2, 4, 6, 9, 12), (0, 3, 7, 12), (0, 6, 12))], [girth * 1.8, girth * 1.2, girth, girth * 0.8, girth * 0.5],
                 p.q(6, 4, 3), flare=(0.4, 0.7, 3, 1.0) if p.lod < 2 else None, tip=False), wood, WOOD)
    # (share of the height, distance from the stem, size)
    levels = {1: ((0.62, 0.55, 0.85), (0.74, 0.5, 0.75), (0.5, 0.42, 0.55)), 0: ((0.72, 0.22, 0.85), (0.5, 0.3, 0.7), (0.32, 0.26, 0.42))}[odd]
    pads = [(top, size * (1.0 if odd else 0.9), 0.36, yaw)]
    for i, (hh, out, s) in enumerate(levels[:p.pick(3, 3, 2, 3, 3, 2)]):
        g = p.rng("limb%d" % i)
        a = yaw + 90 + i * 150 + g.uniform(-25, 25)
        k = round(12 * lerp(0.15, 1.0, hh - 0.12))
        at = path[k]
        end = Vector((at.x, 0, at.z)) + direction(a) * out * H * 0.3 * g.uniform(0.9, 1.2) + UP * H * (hh + g.uniform(-0.03, 0.04))
        if p.lod < 2:
            p.add(K.tube([at, at.lerp(end, 0.55) - UP * 0.05, end + UP * 0.03], [girth * 0.5, girth * 0.38, girth * 0.22], p.q(4, 3, 0), tip=False)
                  if p.lod == 0 else K.tube([at, end + UP * 0.03], [girth * 0.5, girth * 0.25], 3, tip=False), wood, WOOD)
        else:                                               # from the straight pieces of the far stem, not from its real curve
            at = path[0].lerp(path[6], k / 6) if k < 6 else path[6].lerp(path[12], k / 6 - 1)
            p.add(thorn(at, end - at, (end - at).length, girth * 0.4), "bark", WOOD)
        pads.append((end, size * s, 0.28, a))
    for i, (c, rad, thick, a) in enumerate(pads):
        g = p.rng("pad%d" % i)
        shade = ramp(*g.choice((("leaf_dark", "leaf_mid", "leaf", "leaf_lime"), ("leaf_mid", "leaf", "leaf_lime", "moss_light"))))
        tilt = (UP + direction(a) * g.uniform(0.05, 0.22)).normalized()
        pad = K.Canopy(c - UP * 0.02, rad * 1.1, rad * 1.1 * g.uniform(0.8, 1.0), thick * p.q(1, 1, 1.15), g, 4 if i == 0 else 3, tilt, a,
                       p.q(0.13, 0.13, 0.0))
        n = p.q(18 if i == 0 else 16, 18 if i == 0 else 16, (7 if len(pads) > 3 else 9) if i == 0 else 5)
        p.add(pad.mesh("far" if p.lod == 2 else "near" if p.lod == 0 and i == 0 else "mid", n), lambda v, t, k: shade(k), LEAF, 0.35, c.y, 0.06, "pad%d" % i)
        if p.lod == 0 and (i == 0 or len(pads) < 4):
            p.add(pad.frill(0.76, 14 if i == 0 else 8), lambda v, t, k: shade(k), LEAF, 0.35, c.y, 0.06, "pad%d" % i)
    for i in range(p.q(5, 5, 1 if len(pads) < 4 else 0)):
        g = p.rng("shoot%d" % i)
        a = i * GOLDEN
        p.add((K.flake if p.lod else K.chip)(direction(a) * 0.04 - UP * 0.03, direction(a, g.uniform(25, 60)), UP, g.uniform(0.35, 0.6), 0.2), lambda v, t, k: ramp("leaf_mid", "leaf_lime")(k),
              LEAF, 0.3, None, 0.1, "shoot%d" % i)
    p.deform(("displace", 0.24, 1.1, p.species + str(p.variant)), ("bend", p.pick(5, 4, 10, 7, 3, 8), r.uniform(0, 360)), ("twist", r.uniform(-30, 30)))
    p.collider(0, 0, girth * 1.3, H * 0.6)


# ------------------------------------------------------------------ reed
def reed_clump(p):
    """Dense clump of arching blades with cattails (odd) or drooping feather plumes (even)."""
    r = p.rng("form")
    H = p.H
    odd = p.variant % 2
    blades = p.pick(32, 32, 26, 34, 34, 30)
    foot = p.pick(0.24, 0.20, 0.17, 0.30, 0.34, 0.22)
    out = p.pick(0.55, 0.75, 0.35, 0.8, 0.65, 0.95)
    wide = p.pick(0.085, 0.075, 0.105, 0.075, 0.07, 0.10)
    green = ramp("leaf_dark", "leaf_mid", "leaf", "leaf_lime") if odd else ramp("olive_dark", "olive", "olive_light", "moss_light")
    straw = ramp("olive", "olive_light", "ash")
    shown = p.q(blades, min(blades, 32 if odd else 30), 21 if odd else 20)
    for i in (j * blades // shown for j in range(shown)):  # the coarse LODs leave blades out, the others stay
        g = p.rng("blade%d" % i)
        x = (i + 0.5) / blades                             # inner blades stand tall, outer ones arch over
        a = i * GOLDEN + g.uniform(-15, 15)
        d, side = direction(a), direction(a + 90 + g.uniform(-35, 35))
        h = H * lerp(0.92, 0.55, x) * g.uniform(0.85, 1.05)
        go = out * (0.25 + 0.95 * x) * g.uniform(0.7, 1.25)
        kink = g.random() < 0.12
        at = d * foot * math.sqrt(x)
        w = wide * g.uniform(0.8, 1.2)
        tip = at + d * go + UP * h * (g.uniform(0.35, 0.5) if kink else lerp(1.0, 0.78, x))
        mid = at + d * go * (0.3 if kink else 0.36) + UP * h * (0.80 if kink else 0.68)
        tone = straw if kink or g.random() < 0.1 else green
        colour = lambda v, t, k: tone(0.05 + 0.6 * t + 0.35 * k)    # noqa: E731
        tag = "blade%d" % i
        if p.lod == 2:
            colour = lambda v, t, k: tone(0.12 + 0.36 * t + 0.12 * k)    # noqa: E731   the light tips are lost with the arch
            end = mid.lerp(tip, 0.45)                       # steep like the lower part of the blade, the thin arched tip is lost
            way = (end - at).normalized()
            low = at - way * 0.3 / max(0.5, way.y)              # leaves the ground where the blade of L0 does
            p.add(thorn(low, end - low, (end - low).length, w * 1.25), colour, LEAF, 0.8, None, 0.08, tag)
        elif p.lod == 1 or i % 3:
            p.add(ribbon([at - UP * 0.25, mid, tip], side, w * p.q(1, 0.98, 0), (0.8, 1.0, 0.0), 0.22), colour, LEAF, 0.8, None, 0.08, tag)
        else:
            low = at.lerp(mid, 0.5) - d * go * 0.05
            p.add(ribbon([at - UP * 0.25, low, mid, tip], side, w, (0.8, 1.0, 0.85, 0.0), 0.22), colour, LEAF, 0.8, None, 0.08, tag)
    heads = p.pick(4, 4, 5, 3, 4, 4)
    for i in range(p.q(heads, heads, min(heads, 4 if odd else 3))):
        g = p.rng("head%d" % i)
        a = i * 360 / heads + g.uniform(-30, 30)
        d = direction(a)
        h = H * (1.0 if i == 0 else g.uniform(0.72, 0.95))
        go = g.uniform(0.1, 0.3)
        c = d * (foot * 0.4 + go) + UP * h * (0.80 if odd else 0.78)
        base = d * foot * 0.4 - UP * 0.3
        axis = (c - base).normalized()
        p.add(K.tube([base, c], [0.018, 0.015], 3, tip=False) if p.lod == 0 else thorn(c, base - c, (base - c).length, 0.03), "olive", LEAF)
        if odd:                                             # cattail
            ln, rad = h * 0.15, p.pick(0.055, 0, 0.065, 0, 0.05, 0) * p.q(1, 1.15, 1.2)
            m = K.place(c, axis, 0)
            prof = p.q([(0, -0.01), (rad, 0.03), (rad, ln * 0.92), (0, ln)], [(0, 0), (rad, 0.04), (rad, ln * 0.92), (0, ln)], [(0, 0), (rad, ln * 0.4), (0, ln * 1.1)])
            p.add(K.lathe(prof, p.q(6, 3, 3), m), lambda v, t, k: mix("bark_dark", "bark", t), LEAF, 0.2)
            if p.lod == 0:
                p.add(thorn(c + axis * ln * 0.95, axis, h * 0.07, 0.014), "ash", LEAF, 0.3)
        else:                                               # feather plume that nods outwards
            ln = h * p.pick(0, 0.36, 0, 0.30, 0, 0.42)
            keys = [c, c + axis * ln * 0.45 + d * ln * 0.08, c + axis * ln * 0.72 + d * ln * 0.34, c + axis * ln * 0.62 + d * ln * 0.66]
            side = direction(a + 90)
            plume = ramp("stem_dark", "stem", "blossom_light", "dots")
            colour = lambda v, t, k: plume(0.35 * t + 0.6 * k)       # noqa: E731
            if p.lod == 2:
                p.add(ribbon([keys[0], keys[2], keys[3]], side, ln * 0.27, (0.3, 1.0, 0.0), 0.3), colour, LEAF, 1.0)
            else:
                p.add(comb(even(keys, p.q(18, 9, 0)), side, ln * 0.19, 0, 1.0, 0.5, 0.002, (0.45, 1.0, 0.95, 0.75, 0.45)), colour, LEAF, 1.0, None, 0.05, "plume%d" % i)
    p.deform(("displace", 0.14, 0.8, p.species + str(p.variant)), ("bend", p.pick(6, 12, 4, 9, 7, 14), r.uniform(0, 360)), ("twist", r.uniform(-15, 15)))


def spec(build, category, height, heights, radius, blocks=False):
    return dict(build=build, category=category, size="small", height=height, heights=heights, trunk_radius=radius, blocks=blocks)


SPECIES = {
    "Fern_Giant": spec(fern_giant, "bush", (1.5, 2.5), (1.8, 1.6, 2.4, 2.2, 1.5, 2.0), 0.2),
    "Bush_Broadleaf": spec(bush_broadleaf, "bush", (1.2, 2.0), (1.6, 1.25, 2.0, 1.7, 1.4, 1.85), 0.3),
    "Flower_Panicle": spec(flower_panicle, "bush", (1.5, 2.5), (2.0, 2.2, 2.5, 1.8, 1.6, 2.4), 0.2),
    "Thicket_Thorn": spec(thicket_thorn, "bush", (2.0, 3.0), (2.5, 2.7, 2.2, 3.0, 2.3, 2.4), 0.85, True),
    "Pod_Glow": spec(pod_glow, "bush", (0.8, 1.5), (1.2, 1.3, 1.0, 1.1, 0.85, 1.5), 0.15),
    "Log_Fallen": spec(log_fallen, "log", (0.7, 2.2), (1.2, 1.2, 1.2, 1.2, 1.2, 1.2), 0.5, True),
    "Sapling": spec(sapling, "tree", (2.0, 4.0), (2.8, 3.4, 2.2, 4.0, 2.5, 3.0), 0.1),
    "Reed_Clump": spec(reed_clump, "bush", (1.5, 2.5), (2.1, 2.2, 2.5, 1.8, 1.6, 2.3), 0.3),
}
