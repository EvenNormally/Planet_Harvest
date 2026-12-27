"""Stand-in planet: from the game's baked radii to the refined relief.

new = base + envelope * (reconstruction + detail), where the envelope is 0 on coastlines and protected places. The detail is a sum of
stylized forms, each with its own mask (biome, slope, height over the water) and only made of functions of the 3D position:

    cliffs    the baked staircase of a cliff line averaged along the line, then wide buttresses pushed in and out
    strata    ledges in the game's radial rock layers: 2.1 m on bare rock, 4.2 m on big cliffs, low, broken lips of dipping beds on green flanks
    flutes    rills running downhill on mountain flanks and cliffs
    blocks    chunky tilted rock blocks on RockField, high Highland and cliffs
    crisp     unsharp mask over the landform: sharper crests, clearer hollows
    roll      soft hummocks and rounded mounds on vegetated ground
    dunes     wind ripples on dry sand
    seabed    long ridges, ripples and scattered reefs on the sea floor
"""
import time

import numpy as np

import ep_noise as Z
from ep_grid import F4, parallel, smoothstep

MEADOW, HIGHLAND, MUSHROOM, ROCK, SHORE, CRYSTAL, MARSH, JUNGLE, SPORE, FOREST = range(10)
PLANTS = (MEADOW, HIGHLAND, MUSHROOM, CRYSTAL, MARSH, JUNGLE, SPORE, FOREST)

COAST_KEEP, COAST_BLEND = 0.5, 2.5                       # metres of height around a water level: untouched, then blended in
PLACE_KEEP, PLACE_BLEND, HOME_KEEP = 30.0, 15.0, 80.0    # metres of ground around structures and sites; spawn and cannon
PLANT_LIMIT, ROCK_LIMIT = 0.24, 2.9                      # largest |delta| on plantable and on bare ground
STEEP = 0.9                                              # rise per metre from which no plants stand


def log(text, t0=[time.time()]):
    print("[ersatzplanet] %6.1f s  %s" % (time.time() - t0[0], text), flush=True)


def reconstruct(g):
    """In-between samples by a cubic through the baked ones, held between their neighbours (+- 6 cm) so cliffs and coasts do not ring."""
    base = g.base
    even = base[:, ::2, ::2]

    def one(f):
        k = g.PAD
        a = g.pad(base, f)[k - 2:-(k - 2), k - 2:-(k - 2)][::2, ::2].astype(F4)      # baked grid with one neighbour ring

        def mid(p, q, r, s):
            m = (9 * (q + r) - (p + s)) / 16
            return np.clip(m, np.minimum(q, r) - 0.06, np.maximum(q, r) + 0.06)
        rows = mid(a[:-3], a[1:-2], a[2:-1], a[3:])                                   # between rows, all columns of the ring
        out = np.empty((g.side, g.side), F4)
        out[::2, ::2] = even[f]
        out[1::2, ::2] = rows[:, 1:-1]
        c = a[1:-1]
        out[::2, 1::2] = mid(c[:, :-3], c[:, 1:-2], c[:, 2:-1], c[:, 3:])
        out[1::2, 1::2] = mid(rows[:, :-3], rows[:, 1:-2], rows[:, 2:-1], rows[:, 3:])
        return out
    return g.snap(np.stack(parallel(one, range(6))))


def ground_distance(g, points):
    """Metres of ground from every sample to the nearest of the points (measured on the smaller of 340 m and the sample's own radius)."""
    p = np.asarray(points, np.float64)
    p = (p / np.linalg.norm(p, axis=1, keepdims=True)).T

    def one(f):
        best = np.empty(g.side * g.side)
        d = g.dirs[f].reshape(-1, 3)
        for a in range(0, len(d), 1 << 16):
            best[a:a + (1 << 16)] = (d[a:a + (1 << 16)] @ p).max(1)
        return (np.arccos(np.clip(best, -1, 1)).reshape(g.side, g.side) * np.minimum(g.base[f], g.R0)).astype(F4)
    return np.stack(parallel(one, range(6)))


def coast_gap(g):
    """Height between a sample and the level of its own water body (large where it has none)."""
    return np.where(g.level > 0, np.abs(g.base - g.level), F4(99))


def envelope(g):
    """0..1: how much detail a sample may take. Exactly 0 on coastlines and in protected places."""
    m = g.meta
    places = ground_distance(g, [s["position"] for s in m["structures"]] + [s["position"] for s in m["sites"]])
    home = ground_distance(g, [m["spawn"], m["cannon"]])
    g.places, g.home = places, home
    place = np.minimum(smoothstep(PLACE_KEEP + 0.5, PLACE_KEEP + PLACE_BLEND, places), smoothstep(HOME_KEEP + 0.5, HOME_KEEP + PLACE_BLEND, home))
    gap = coast_gap(g)
    coast = np.ones_like(g.base)
    for w in m["water"]:                                 # full weight inside the body's basin, fading out over a few metres beyond it
        own = (g.water == w["index"]).astype(F4)
        reach = np.maximum(own, g.blur(1 - g.shrink(1 - own, 2.4), 1.6))
        coast = np.minimum(coast, 1 - reach * (1 - smoothstep(COAST_KEEP, COAST_KEEP + COAST_BLEND, np.abs(g.base - F4(w["level"])))))
    out = (place * coast).astype(F4)
    out[(gap < COAST_KEEP) | (places < PLACE_KEEP) | (home < HOME_KEEP)] = 0
    return out


def limits(g, slope):
    """Largest |delta| per sample: a quarter metre where plants may stand, metres on bare rock, sand and sea floor."""
    plants = np.isin(g.biome, PLANTS).astype(F4)
    near = np.maximum(plants, g.blur(1 - g.shrink(1 - plants, 1.2), 1.2))      # 1 on every plantable sample, fading out beside it
    green = PLANT_LIMIT + (ROCK_LIMIT - PLANT_LIMIT) * smoothstep(STEEP + 0.02, STEEP + 0.45, slope)
    return (ROCK_LIMIT + near * (green - ROCK_LIMIT)).astype(F4)


def tread(s, riser):
    """Stair of slightly sloping treads and rounded risers minus the ramp it replaces, in steps (about -0.5..0.5)."""
    k = np.floor(s)
    f = s - k
    return smoothstep(1 - riser, 1, f) - f + F4(0.5 - 0.5 * riser)


def detail(g, rec):
    log("landform")
    r2, r5, r12 = g.blur(rec, 1.6), g.blur(rec, 4.5), g.blur(rec, 11)
    slope, _ = g.gradient(r2, 2)                         # local steepness
    broad, up5 = g.gradient(r5, 3)                       # steepness of the landform and its uphill line
    raw, _ = g.gradient(g.base, 2)                       # steepness of the baked grid itself
    limit = limits(g, raw)
    soft1, soft2 = g.blur(rec, 0.8), g.blur(rec, 1.5)    # without the dot pattern of the baked grid on slopes
    top, low = -g.shrink(-rec, 1.3), g.shrink(rec, 1.3)  # a cliff may move sideways but not grow over its own edge
    clean = g.along(g.along(rec, r2, 4.0, 11), r2, 2.6, 7)
    weight = {b: g.blur((g.biome == b).astype(F4), 1.6) for b in (HIGHLAND, ROCK, SHORE)}
    woods = g.blur(np.isin(g.biome, (MUSHROOM, MARSH, JUNGLE, SPORE, FOREST)).astype(F4), 2.5)
    log("detail")

    def one(f):
        p = (g.dirs[f] * g.R0).astype(F4)
        s, b = slope[f], broad[f]
        steep = smoothstep(0.75, 1.35, s)                # shows as rock in the game's shader
        face = smoothstep(0.9, 1.7, s)
        cliff = smoothstep(1.3, 2.6, s)
        bald = np.clip(weight[ROCK][f] + weight[SHORE][f], 0, 1)
        smooth = (soft1[f] - rec[f]) + bald * (soft2[f] - soft1[f])
        out = smooth * smoothstep(0.3, 0.6, s) * (1 - face) + (clean[f] - rec[f]) * face      # straight, clean cliff lines instead of the baked staircase
        h = rec[f] + out - F4(g.R0)
        q = (g.dirs[f] * (h + F4(g.R0))[..., None]).astype(F4)      # with the real height: structures vary up a cliff
        high, rock, shore = weight[HIGHLAND][f], weight[ROCK][f], weight[SHORE][f]
        level = np.where(g.water[f] == g.sea, 0, g.level[f] - F4(g.R0))
        wet = shore * smoothstep(0.3, 2.0, level - h) * (g.level[f] > 0)
        dry = 1 - wet
        sand = shore * dry * (1 - smoothstep(0.45, 0.8, s))
        flank = smoothstep(0.22, 0.55, np.maximum(b, 0.8 * s))
        green = np.clip(1 - rock - shore, 0, 1)
        big = Z.fbm(p, 34, 2, 1)
        mid = Z.fbm(p, 11, 2, 2)
        patch = smoothstep(-0.35, 0.35, big + 0.4 * mid)

        # crests and hollows of the landform
        crisp = (r2[f] - r5[f]) * 0.8 + (r5[f] - r12[f]) * 0.4
        out += crisp * smoothstep(0.12, 0.5, b) * (1 - 0.5 * wet) * (1 - face)

        # ledges: layers of the rock, gently warped so they never run like contour lines of a map
        even = (soft2[f] - F4(g.R0)) * (1 - face) + h * face
        layer = even + big * 1.6 + mid * 0.5
        dip = p @ np.array([0.05, -0.07, 0.05], F4)       # beds dip a little, so ledges cross the height lines and run out
        lips = tread((even + dip + Z.fbm(p, 60, 2, 25) * 4 + mid * 1.2) / F4(5.6), F4(0.34)) * F4(6.2)
        broken = smoothstep(-0.05, 0.30, Z.fbm(p, 24, 2, 26))
        fine = tread(layer / F4(2.1), F4(0.6)) * F4(2.1)
        wide = tread((layer + 0.6 * mid) / F4(4.2) + F4(0.3), F4(0.34)) * F4(4.2)
        bare = np.clip(steep + rock * smoothstep(0.3, 0.7, s), 0, 1)
        out += fine * 1.0 * flank * bare * (1 - np.clip(high + green, 0, 1) * (1 - face)) * (1 - 0.8 * cliff) * (0.6 + 0.4 * patch) * (1 - 0.35 * wet)
        out += lips * (0.20 * high + 0.12 * green) * smoothstep(0.3, 0.6, b) * (1 - face) * (0.15 + 0.85 * broken)
        out += wide * 0.7 * steep * smoothstep(0.7, 1.4, b) * (1 - 0.45 * wet)

        # rills: noise averaged along the downhill line
        rill = np.zeros_like(h)
        on = flank > 0.02
        if on.any():
            pu, gu = p[on], up5[f][on]
            total = 0
            for t in (-9.0, -6.0, -3.0, 0.0, 3.0, 6.0, 9.0):
                total = total + Z.noise(pu + gu * F4(t), 7.5, 3)
            v = total / 7
            rill[on] = np.clip(0.55 - np.abs(v) * 3.4, -0.6, 0.55)          # sharp crests, wide rounded rills
        out += rill * flank * (0.42 * high + 0.30 * green + 0.95 * steep * (1 - cliff) + 0.4 * rock) * (1 - 0.4 * wet)
        # buttresses: wide upright pillars that push whole pieces of a cliff in and out (a sideways shift, so it grows with the slope)
        if (cliff > 0.02).any():
            out += cliff * np.minimum(s, 3.5) * (0.85 * Z.noise(p, 11, 31) + 0.40 * np.clip(Z.noise(p, 5.5, 32) * 1.8, -0.8, 0.8))

        # chunky blocks: clustered slabs with tilted tops, big ones with a few smaller between
        craggy = np.clip(rock * (0.12 + 0.88 * patch) + 0.5 * steep * dry * (1 - 0.6 * cliff) + high * smoothstep(26, 38, h) * 0.5 * face + 0.4 * steep * wet, 0, 1)
        on = craggy > 0.02
        if on.any():
            c = craggy[on]
            warp = np.stack([Z.noise(q[on], 12, 21 + k) for k in range(3)], -1) * F4(4.0)
            top_, gap = Z.blocks(q[on] + warp, 13, 5, 1.0)
            small, crack = Z.blocks(q[on] + warp * F4(0.6), 5.2, 6, 0.9)
            some = smoothstep(-0.1, 0.35, Z.noise(p[on], 15, 23))
            slab = np.maximum(top_ + 0.10, 0) * smoothstep(0, 0.14, gap)
            chip = np.maximum(small, 0) * smoothstep(0, 0.16, crack)
            out[on] += c * (1.9 * slab + 0.75 * some * chip - 0.35)

        # a face stays between the lowest and highest ground right beside it: no teeth over a cliff's edge; open rock may rise
        spare = 0.35 + 2.5 * rock * (1 - face)
        out = np.clip(out, low[f] - rec[f] - spare, top[f] - rec[f] + spare - 0.3 * face)

        # vegetated ground: hummocks of a few centimetres that grow with the slope
        soft = green * (1 - steep)
        roll = Z.noise(p, 9.5, 8) * 0.6 + Z.noise(p, 4.4, 9) * 0.4
        out += roll * soft * (0.05 + 0.14 * smoothstep(0.15, 0.5, s))
        # rounded mounds with creases between them, under the woods and on the flanks
        mound = 0.5 - np.clip(np.abs(Z.noise(p, 6.2, 28)) * 1.5, 0, 1)
        out -= mound * soft * (woods[f] * (0.14 + 0.24 * smoothstep(0.10, 0.4, s)) + (1 - woods[f]) * 0.16 * smoothstep(0.2, 0.5, s))

        # sand: ripples across the wind, asymmetric crests
        phase = (p @ np.array([0.62, 0.35, 0.70], F4)) * F4(2 * np.pi / 6.4) + 5.5 * Z.noise(p, 21, 10) + 1.4 * Z.noise(p, 8, 11)
        wave = np.sin(phase + 0.55 * np.sin(phase))
        out += sand * (0.30 * wave * (0.45 + 0.55 * patch) + 0.55 * Z.noise(p, 15, 12))

        # sea floor: ridges, ripples in the shallows, reefs
        if (wet > 0).any():
            deep = smoothstep(1.5, 9, level - h)
            calm = 1 - smoothstep(0.5, 1.1, s)
            ridge = Z.ridged(p + (Z.noise(p, 30, 13) * 5)[..., None].astype(F4), 24, 2, 14) - 0.45
            reef = smoothstep(0.18, 0.42, Z.fbm(p, 26, 2, 15)) * deep
            out += wet * calm * (1.5 * ridge * deep + (0.18 - 0.07 * deep) * wave)
            on = reef * wet > 0.02
            if on.any():
                top_, gap = Z.blocks(p[on], 7.5, 16, 0.9)
                out[on] += (reef * wet)[on] * (1.7 * np.maximum(top_ + 0.15, 0) * smoothstep(0, 0.2, gap) + 0.15)
        return out
    raw_detail = np.stack(parallel(one, range(6))).astype(F4)
    return raw_detail, limit, dict(slope=raw, broad=broad)


def needles(g, delta, bound, over=0.18):
    """Pulls single samples that stick out over (or under) all four neighbours back to `over` metres."""
    k = g.PAD
    for _ in range(4):
        r = g.base + delta

        def one(f):
            a = g.pad(r, f)
            n = np.stack([a[k - 1:-k - 1, k:-k], a[k + 1:a.shape[0] - k + 1, k:-k], a[k:-k, k - 1:-k - 1], a[k:-k, k + 1:a.shape[1] - k + 1]])
            return np.clip(r[f], n.min(0) - F4(over), n.max(0) + F4(over)) - g.base[f]
        delta = g.snap(np.clip(np.stack(parallel(one, range(6))), -bound, bound))
    return delta


def refine(g):
    """Returns (refined radii, info with every mask the checks need)."""
    rec = reconstruct(g)
    env = envelope(g)
    shut = g.snap((env == 0).astype(F4)) > 0             # shut on one face means shut on all that share the sample
    g.snap(env)
    env[shut] = 0
    log("envelope")
    raw, limit, info = detail(g, rec)
    total = raw + (rec - g.base)
    delta = limit * np.tanh(total / limit) * env
    g.snap(delta)
    # never closer to the water line than 40 % of the baked distance: wet stays wet, dry stays dry
    gap = coast_gap(g)
    room = np.maximum(gap - COAST_KEEP, 0) * F4(0.6)
    delta = np.clip(delta, -room, room)
    delta = needles(g, delta, np.minimum(limit * env, room))
    out = g.base + delta
    out = g.snap(np.where((env == 0) | (delta == 0), g.base, out).astype(F4))
    info.update(env=env, limit=limit, rec=rec)
    log("relief done")
    return out, info
