"""Stand-in planet: the hard constraints, measured on the finished radii. Every entry carries `ok` and the numbers behind it."""
import numpy as np

import ep_relief as Rl
from ep_grid import F4


def spread(d):
    a = np.abs(d.ravel())
    if not len(a):
        return None
    p = np.percentile(a, [50, 95, 99])
    return dict(samples=int(len(a)), mean=float(a.mean()), meanSigned=float(d.mean()), p50=float(p[0]), p95=float(p[1]), p99=float(p[2]), max=float(a.max()))


def steps(r):
    """Differences between neighbouring samples along both grid axes: largest, and share above 5 m."""
    a, b = np.abs(np.diff(r, axis=1)), np.abs(np.diff(r, axis=2))
    return dict(max=float(max(a.max(), b.max())), p999=float(np.percentile(np.concatenate([a[:, ::4].ravel(), b[..., ::4].ravel()]), 99.9)), above5m=int((a > 5).sum() + (b > 5).sum()))


def spikes(r):
    """How far a sample sticks out over (or under) all four neighbours: a lone needle; metres."""
    c = r[:, 1:-1, 1:-1]
    n = np.stack([r[:, :-2, 1:-1], r[:, 2:, 1:-1], r[:, 1:-1, :-2], r[:, 1:-1, 2:]])
    return float(max((c - n.max(0)).max(), (n.min(0) - c).max()))


def run(g, out, info):
    base = g.base
    d = out - base
    gap = Rl.coast_gap(g)
    res = {}
    differ, worst = g.seam_error(out)
    res["1_seams"] = dict(ok=differ == 0, groups=int(len(g.seam_count)), edgePairs=int((g.seam_count == 2).sum()), corners=int((g.seam_count == 3).sum()),
                          differing=differ, largest=worst,
                          differingInBaseFiles=g.raw_differing,
                          baseSamplesUnified=g.raw_change[0], largestUnification=g.raw_change[1], seamGroupsWithOtherBiomeOrWater=g.class_seams)
    near = gap < Rl.COAST_KEEP
    wet0, wet1 = base < g.level, out < g.level
    res["2_coast"] = dict(ok=bool((d[near] == 0).all() and (wet0 == wet1).all()), samplesNearLevel=int(near.sum()), changedNearLevel=int((d[near] != 0).sum()),
                          wetSamples=int(wet0.sum()), classificationChanged=int((wet0 != wet1).sum()), maxDeltaBetween05and1m=float(np.abs(d[(gap >= 0.5) & (gap < 1)]).max()))
    kept = (g.places < Rl.PLACE_KEEP) | (g.home < Rl.HOME_KEEP)
    ring = ~kept & ((g.places < 45) | (g.home < 95))
    res["3_places"] = dict(ok=bool((d[kept] == 0).all()), places=len(g.meta["structures"]) + len(g.meta["sites"]), samples=int(kept.sum()), changed=int((d[kept] != 0).sum()),
                           maxDeltaInFalloff=float(np.abs(d[ring]).max()))
    plants = np.isin(g.biome, Rl.PLANTS)
    soft = plants & (info["slope"] <= Rl.STEEP)
    res["4_plants"] = dict(ok=bool(np.abs(d[soft]).max() <= 0.25 and np.abs(d).max() <= 3.0), plantableSamples=int(soft.sum()), maxDeltaPlantable=float(np.abs(d[soft]).max()),
                           maxDeltaElsewhere=float(np.abs(d[~soft]).max()))
    ev = np.zeros(base.shape, bool)
    ev[:, ::2, ::2] = True
    gentle = plants & (info["slope"] <= 0.3)
    res["5_delta"] = dict(overall=spread(d), evenGentle=spread(d[ev & gentle]), evenGentleAllBiomes=spread(d[ev & (info["slope"] <= 0.3)]),
                          unchangedShare=float((d == 0).mean()),
                          perBiome={n: spread(d[g.biome == k]) for k, n in enumerate(g.meta["biomes"])},
                          dryShore=spread(d[(g.biome == Rl.SHORE) & ~wet0]), underWater=spread(d[wet0]))
    s0, s1 = steps(base), steps(out)
    fine = bool(np.isfinite(out).all())
    res["6_sane"] = dict(ok=bool(fine and out.min() >= 250 and out.max() <= 420 and s1["max"] <= s0["max"] * 1.25 and spikes(out) <= 0.4), finite=fine, min=float(out.min()), max=float(out.max()),
                         minBase=float(base.min()), maxBase=float(base.max()), neighbourStep=s1, neighbourStepBase=s0, needle=spikes(out), needleBase=spikes(base))
    return res


def failed(res):
    return [k for k, v in res.items() if v.get("ok") is False]
