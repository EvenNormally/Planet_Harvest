"""Stand-in planet: the stylized cloud layer (chunky cumulus groups with flat undersides).

Each cloud is a smooth union of flattened balls, cut flat at its base, meshed with surface nets, thinned in Blender and shaded with the
gradient of its own distance field. Local frame of a cloud: x, z along the ground, y up, bent around the planet.
File format and winding: see `write`.
"""
import json
import math
import os

import bpy
import numpy as np

import ep_noise as Z
from ep_grid import F4, F8, parallel, smoothstep

SEED = 71
BASE = (396.0, 419.0)                                    # radius of the undersides
COVER = 0.215                                            # share of the sphere
AIR = 5.0                                                # metres kept between ground and underside
CELL = 1.35                                              # surface-net cell before thinning
TARGET = 570_000                                         # triangles in total
CHUNKS = 60
CLEAR = 120.0                                            # thinner ground radius around the cannon
FACING = 1.2                                             # smallest (cosine x 3) between a triangle and the sum of its vertex normals


def frame(d):
    """Tangent axes (east-like x, z) at a direction, right-handed numbers with y = up."""
    x = np.cross((0, 1, 0) if abs(d[1]) < 0.95 else (0, 0, 1), d)
    x /= np.linalg.norm(x)
    return x, np.cross(x, d)


def recipe(rng, length):
    """Balls (x, y, z, r, flattening) of a cloud about `length` metres long: a wandering spine, big in the middle, small at the rim."""
    width = length * rng.uniform(0.42, 0.68)
    thick = np.clip(4.6 + length * 0.145 + rng.uniform(-0.8, 1.2), 7.5, 17)
    balls = []
    bend = rng.uniform(-0.25, 0.25) * length
    lobes = int(np.clip(round(length / 13), 2, 6))
    for k in range(lobes):                               # body
        t = (k + 0.5) / lobes * 2 - 1
        fall = 1 - 0.55 * abs(t) ** 1.8
        r = width * 0.44 * fall * rng.uniform(0.88, 1.1)
        cx = t * (length / 2 - r * 0.9)
        cz = bend * (t * t - 0.4) + rng.uniform(-0.1, 0.1) * width
        flat = min(1.0, thick * fall * rng.uniform(0.55, 0.78) / r)
        balls.append((cx, 0.0, cz, r, flat))
        # towers on the body
        turn, towers = rng.uniform(0, 2 * math.pi), int(np.clip(round(r / 4.5), 2, 5))
        for m in range(towers):
            a, q = turn + m * 2 * math.pi / towers + rng.uniform(-0.4, 0.4), r * rng.uniform(0.30, 0.68)
            pr = np.clip(thick * fall * rng.uniform(0.36, 0.62), 2.6, 9.5)
            balls.append((cx + q * math.cos(a), thick * fall * rng.uniform(0.82, 1.06) - pr, cz + q * math.sin(a), pr, 0.92))
    rim = int(np.clip(length / 4.2, 6, 20))
    for k in range(rim):                                 # puffs around the edge
        a = (k + rng.uniform(-0.3, 0.3)) / rim * 2 * math.pi
        t = math.cos(a)
        cx = t * length * 0.40
        cz = math.sin(a) * width * 0.40 * (1 - 0.25 * t * t) + bend * (t * t * 0.64 - 0.4)
        pr = np.clip(width * rng.uniform(0.13, 0.25), 2.6, 8.5)
        balls.append((cx, pr * rng.uniform(0.05, 0.4), cz, pr, 0.88))
    b = np.array(balls, F8)
    a = rng.uniform(0, 2 * math.pi)
    x, z = b[:, 0].copy(), b[:, 2].copy()
    b[:, 0], b[:, 2] = x * math.cos(a) - z * math.sin(a), x * math.sin(a) + z * math.cos(a)
    return b


def field(p, b):
    """Signed distance (negative inside) of the merged balls with the flat underside at y = 0."""
    out = None
    for x, y, z, r, flat in b:
        dy = (p[..., 1] - y) / flat
        q = np.sqrt((p[..., 0] - x) ** 2 + dy * dy + (p[..., 2] - z) ** 2)
        d = (q - r) * (flat + (1 - flat) * np.clip(np.sqrt((p[..., 0] - x) ** 2 + (p[..., 2] - z) ** 2) / r, 0, 1))
        if out is None:
            out = d
        else:                                            # narrow blend: puffs stay readable, creases stay soft
            k = 2.0
            h = np.maximum(k - np.abs(out - d), 0) / k
            out = np.minimum(out, d) - h * h * k * 0.25
    under = -p[..., 1]
    k = 1.6
    h = np.maximum(k - np.abs(out - under), 0) / k
    return np.maximum(out, under) + h * h * k * 0.25


def surface(b, cell):
    """Surface nets of a recipe: (vertices, triangles with cross(b - a, c - a) pointing out of the cloud)."""
    lo = np.array([(b[:, 0] - b[:, 3]).min(), 0, (b[:, 2] - b[:, 3]).min()]) - 1.6 * cell
    hi = np.array([(b[:, 0] + b[:, 3]).max(), (b[:, 1] + b[:, 3] * b[:, 4]).max(), (b[:, 2] + b[:, 3]).max()]) + 1.6 * cell
    n = np.ceil((hi - lo) / cell).astype(int) + 1
    ax = [lo[k] + np.arange(n[k]) * cell for k in range(3)]
    p = np.stack(np.meshgrid(*ax, indexing="ij"), -1)
    v = field(p, b)
    inside = v < 0
    c = tuple(slice(0, m - 1) for m in n)
    corners = [(i, j, k) for i in (0, 1) for j in (0, 1) for k in (0, 1)]
    at = lambda a, o: a[tuple(slice(o[k], n[k] - 1 + o[k]) for k in range(3))]  # noqa: E731
    count = sum(at(inside, o).astype(np.int8) for o in corners)
    act = (count > 0) & (count < 8)
    idx = np.full(act.shape, -1, np.int64)
    idx[act] = np.arange(act.sum())
    acc, num = np.zeros((act.sum(), 3)), np.zeros(act.sum())
    for e in range(3):
        for o in corners:
            if o[e]:
                continue
            o2 = tuple(1 if k == e else o[k] for k in range(3))
            a, d = at(v, o)[act], at(v, o2)[act]
            cut = (a < 0) != (d < 0)
            t = a[cut] / (a[cut] - d[cut])
            pt = np.tile(np.array(o, F8), (cut.sum(), 1))
            pt[:, e] = t
            acc[cut] += pt
            num[cut] += 1
    base = np.argwhere(act)
    verts = lo + (base + acc / num[:, None]) * cell
    tris = []
    for e in range(3):
        u, w = (e + 1) % 3, (e + 2) % 3
        s0 = [slice(1, m - 1) for m in n]
        s0[e] = slice(0, n[e] - 1)
        s1 = list(s0)
        s1[e] = slice(1, n[e])
        a, d = inside[tuple(s0)], inside[tuple(s1)]
        for flip, m in ((False, a & ~d), (True, ~a & d)):
            g = np.argwhere(m) + np.array([s.start for s in s0])
            if not len(g):
                continue

            def cellof(du, dw):
                q = g.copy()
                q[:, u] -= du
                q[:, w] -= dw
                return idx[q[:, 0], q[:, 1], q[:, 2]]
            q = [cellof(1, 1), cellof(0, 1), cellof(0, 0), cellof(1, 0)]
            if flip:
                q = q[::-1]
            tris += [np.stack([q[0], q[1], q[2]], 1), np.stack([q[0], q[2], q[3]], 1)]
    return verts, np.concatenate(tris)


def gradient(p, b):
    e = 0.05
    g = np.stack([field(p + np.eye(3)[k] * e, b) - field(p - np.eye(3)[k] * e, b) for k in range(3)], -1)
    return g / np.maximum(np.linalg.norm(g, axis=1, keepdims=True), 1e-9)


def thin(verts, tris, ratio):
    """Blender's collapse decimation; flat undersides give up their triangles first."""
    me = bpy.data.meshes.new("EP_Thin")
    me.from_pydata(verts.tolist(), [], tris.tolist())
    o = bpy.data.objects.new("EP_Thin", me)
    bpy.context.scene.collection.objects.link(o)
    m = o.modifiers.new("d", 'DECIMATE')
    m.ratio = ratio
    m.use_collapse_triangulate = True
    ev = o.evaluated_get(bpy.context.evaluated_depsgraph_get())
    r = ev.to_mesh()
    r.calc_loop_triangles()
    v = np.empty(len(r.vertices) * 3, F4)
    r.vertices.foreach_get("co", v)
    t = np.empty(len(r.loop_triangles) * 3, np.int32)
    r.loop_triangles.foreach_get("vertices", t)
    ev.to_mesh_clear()
    bpy.data.objects.remove(o)
    bpy.data.meshes.remove(me)
    return v.reshape(-1, 3).astype(F8), t.reshape(-1, 3).astype(np.int64)


def sag(v, r0, way):
    """Drops (way -1) or lifts back (+1) the far ends of a cloud by the planet's curvature, so flat undersides keep enough corners."""
    v = v.copy()
    v[:, 1] += way * (v[:, 0] ** 2 + v[:, 2] ** 2) / (2 * r0)
    return v


def corners(v, t):
    w = sag(v, 408.0, -1)
    return np.cross(w[t[:, 1]] - w[t[:, 0]], w[t[:, 2]] - w[t[:, 0]])


def shade(v, t, b):
    """Vertex normals: the gradient of the distance field; in the few creases narrower than the mesh the mean of the faces around."""
    n = gradient(v, b)
    c = corners(v, t)
    if np.einsum("ij,ij->i", c, n[t].sum(1)).sum() < 0:
        c = -c
    mean = np.zeros_like(v)
    for k in range(3):
        np.add.at(mean, t[:, k], c)
    mean /= np.maximum(np.linalg.norm(mean, axis=1, keepdims=True), 1e-12)
    patched = np.zeros(len(v), bool)
    for _ in range(6):
        bad = np.einsum("ij,ij->i", c, n[t].sum(1)) <= FACING * np.linalg.norm(c, axis=1)
        if not bad.any():
            break
        patched[t[bad]] = True
        n[patched] = mean[patched]
        mean[patched] = np.nan_to_num(mean[patched])
    return n, int(patched.sum()), int(bad.sum())


def relax(v, t):
    """Moves the corners of edges folded by more than about 85 degrees towards their neighbours, in place; number of such edges."""
    c = corners(v, t)
    c /= np.maximum(np.linalg.norm(c, axis=1, keepdims=True), 1e-12)
    e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]])
    face = np.tile(np.arange(len(t)), 3)
    key = np.sort(e, 1) @ np.array([len(v), 1])
    order = np.argsort(key, kind="stable")
    key, face, pair = key[order], face[order], e[order]
    k = np.flatnonzero(key[1:] == key[:-1])
    k = k[np.einsum("ij,ij->i", c[face[k]], c[face[k + 1]]) < 0.08]
    if len(k):
        total, count = np.zeros_like(v), np.zeros(len(v))
        np.add.at(total, e[:, 0], v[e[:, 1]])
        np.add.at(count, e[:, 0], 1)
        at = np.unique(pair[k])
        v[at] = 0.4 * v[at] + 0.6 * total[at] / count[at][:, None]
    return len(k)


def finish(v, t, b):
    """Shades a cloud and collapses the shortest edge of every triangle that still faces against its normals: (v, t, n, patched, left)."""
    for _ in range(40):
        folds = relax(v, t)
        n, patched, left = shade(v, t, b)
        c = corners(v, t)
        longest = np.max([np.linalg.norm(v[t[:, k]] - v[t[:, k - 1]], axis=1) for k in range(3)], 0)
        needle = np.linalg.norm(c, axis=1) < 0.14 * longest          # thinner than 14 cm: shades as a dark slit
        if not folds and not left and not needle.any():
            break
        s = np.einsum("ij,ij->i", c, n[t].sum(1)) * np.sign(np.einsum("ij,ij->i", c, n[t].sum(1)).sum())
        to = np.arange(len(v))
        used = np.zeros(len(v), bool)
        for q in t[needle | (s <= FACING * np.linalg.norm(c, axis=1))]:
            e = [(np.linalg.norm(v[q[i]] - v[q[(i + 1) % 3]]), q[i], q[(i + 1) % 3]) for i in range(3)]
            _, i, j = min(e)
            if used[q].any():
                continue
            used[q] = True
            v[i] = (v[i] + v[j]) / 2
            to[j] = i
        t = to[t]
        t = t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 2] != t[:, 0])]
        # a collapse can leave two triangles back to back: both go
        _, group, count = np.unique(np.sort(t, 1), axis=0, return_inverse=True, return_counts=True)
        t = t[count[group.ravel()] == 1]
    keep, inv = np.unique(t, return_inverse=True)
    return v[keep], inv.reshape(t.shape), n[keep], patched, left


def bend(p, d, r0):
    """Local cloud point -> planet metres: x, z become arcs, y the height over the underside. Also returns the turned frame."""
    ex, ez = frame(d)
    ax, az = p[:, 0] / r0, p[:, 2] / r0
    up = d + ex * np.tan(ax)[:, None] + ez * np.tan(az)[:, None]
    up /= np.linalg.norm(up, axis=1, keepdims=True)
    tx = ex - up * (up @ ex)[:, None]
    tx /= np.linalg.norm(tx, axis=1, keepdims=True)
    s = np.sign(np.dot(np.cross(d, ex), ez))
    tz = np.cross(up, tx) * s
    return up * (r0 + p[:, 1])[:, None], tx, up, tz


# ------------------------------------------------------------------ where they stand
def fibonacci(n):
    k = np.arange(n) + 0.5
    y = 1 - 2 * k / n
    a = np.pi * (1 + 5 ** 0.5) * k
    r = np.sqrt(1 - y * y)
    return np.stack([r * np.cos(a), y, r * np.sin(a)], 1)


def density(d):
    """0..1: loose bands around a tilted axis, broken up by large clear areas."""
    axis = np.array([0.35, 0.9, 0.25])
    axis = axis / np.linalg.norm(axis)
    p = (d * 340).astype(F4)
    band = 0.5 + 0.5 * np.cos((np.arcsin(np.clip(d @ axis, -1, 1)) + 0.22 * Z.noise(p, 240, 60)) * 5.2)
    group = smoothstep(-0.12, 0.36, Z.fbm(p, 210, 2, 61))
    return 0.03 + 0.97 * (0.35 + 0.65 * band) * group


def footprint(points, d, r0, b, pad=0.0):
    """Which unit directions lie under a cloud."""
    out = np.zeros(len(points), bool)
    reach = np.sqrt(b[:, 0] ** 2 + b[:, 2] ** 2) + b[:, 3] + pad
    near = np.flatnonzero(points @ d > math.cos(min(1.4, reach.max() / r0)))
    ex, ez = frame(d)
    q = points[near]
    w = q @ d
    x, z = np.arctan(q @ ex / w) * r0, np.arctan(q @ ez / w) * r0
    hit = np.zeros(len(near), bool)
    for bx, by, bz, r, flat in b:
        ry = np.clip(1 - (by / (r * flat)) ** 2, 0, 1) if by < 0 else 1.0
        hit |= (x - bx) ** 2 + (z - bz) ** 2 < (r * math.sqrt(ry) + pad) ** 2
    out[near[hit]] = True
    return out


def scatter(g, highest):
    """List of (direction, underside radius, recipe)."""
    rng = np.random.default_rng(SEED)
    probe = fibonacci(120_000)
    ground = g.sample(highest, probe)
    covered = np.zeros(len(probe), bool)
    cannon = np.array(g.meta["cannon"], F8)
    cannon /= np.linalg.norm(cannon)
    clouds, dropped = [], 0

    def put(d, length, base, gapless):
        nonlocal dropped
        b = recipe(rng, length)
        under = footprint(probe, d, base, b, 3.0)
        if not under.any():
            return False
        if (covered & under).sum() > gapless * under.sum():
            return False
        need = ground[under].max() + AIR
        base = max(base, need)
        if base > 420:
            dropped += 1
            return False
        clouds.append((d, base, b))
        covered[footprint(probe, d, base, b)] = True
        return True

    # hand-placed around the barrel (ground distance, bearing, length, underside): it pokes through the first two
    ex, ez = frame(cannon)
    for dist, bear, length, base in ((9, 40, 44, 400), (13, 215, 34, 413), (47, 120, 40, 406), (60, 300, 50, 398), (88, 15, 44, 409), (97, 190, 54, 402), (100, 255, 32, 412), (92, 80, 36, 397)):
        a, t = math.radians(bear), dist / 340
        d = cannon * math.cos(t) + (ex * math.cos(a) + ez * math.sin(a)) * math.sin(t)
        assert put(d, length, base, 1.0), "cloud at the cannon does not fit"
    fixed = len(clouds)
    tries = 0
    while covered.mean() < COVER and tries < 40000:
        tries += 1
        d = rng.normal(size=3)
        d /= np.linalg.norm(d)
        if rng.random() > density(d[None])[0] ** 1.8 or math.acos(np.clip(d @ cannon, -1, 1)) * 340 < CLEAR + 10:
            continue
        length = float(np.clip(rng.lognormal(math.log(54), 0.36), 26, 92))
        if put(d, length, rng.uniform(*BASE), 0.15):
            # small companions make groups
            ex, ez = frame(d)
            for _ in range(rng.integers(0, 2)):
                a, t = rng.uniform(0, 2 * math.pi), (length * 0.55 + rng.uniform(8, 20)) / 400
                e = d * math.cos(t) + (ex * math.cos(a) + ez * math.sin(a)) * math.sin(t)
                if math.acos(np.clip(e @ cannon, -1, 1)) * 340 > CLEAR + 10:
                    put(e, rng.uniform(24, 38), clouds[-1][1] + rng.uniform(-4, 4) if BASE[0] + 4 < clouds[-1][1] < BASE[1] - 4 else clouds[-1][1], 0.10)
    ring = probe[np.arccos(np.clip(probe @ cannon, -1, 1)) * 340 < CLEAR]
    near = covered[np.arccos(np.clip(probe @ cannon, -1, 1)) * 340 < CLEAR]
    return clouds, dict(coverage=float(covered.mean()), coverageNearCannon=float(near.mean()), cannonClouds=fixed, droppedOverMountains=dropped, probes=len(probe), probesNearCannon=len(ring))


# ------------------------------------------------------------------ build
def one(args):
    d, r0, b = args
    v, t = surface(b, CELL)
    return v, t


def build(g, refined, folder, render=None, views=None):
    import ep_relief as Rl
    highest = np.maximum(refined, g.base)
    clouds, info = scatter(g, highest)
    Rl.log("%d clouds, coverage %.1f %%" % (len(clouds), 100 * info["coverage"]))
    raw = parallel(one, clouds)
    total = sum(len(t) for _, t in raw)
    ratio = min(1.0, TARGET / total)
    parts = []
    cannon = np.array(g.meta["cannon"], F8)
    cannon /= np.linalg.norm(cannon)
    size, thick, creases = [], [], np.zeros(2, int)
    clearance = 1e9
    for (d, r0, b), (v, t) in zip(clouds, raw):
        near = d @ cannon > math.cos((CLEAR + 15) / 340)          # the orbit dive passes the clouds at the cannon: finer
        v, t = thin(sag(v, r0, -1), t, min(1.0, ratio * (2.4 if near else 1.0)))
        v = sag(v, r0, 1)
        v, t, n, patched, left = finish(v, t, b)
        creases += np.array([patched, left])
        size.append(max(np.ptp(v[:, 0]), np.ptp(v[:, 2])))
        thick.append(np.ptp(v[:, 1]))
        pos, tx, up, tz = bend(v, d, r0)
        nrm = tx * n[:, :1] + up * n[:, 1:2] + tz * n[:, 2:]
        area = np.cross(pos[t[:, 1]] - pos[t[:, 0]], pos[t[:, 2]] - pos[t[:, 0]])
        t = t[np.linalg.norm(area, axis=1) > 1e-6]
        face = np.cross(pos[t[:, 1]] - pos[t[:, 0]], pos[t[:, 2]] - pos[t[:, 0]])
        wrong = np.einsum("ij,ij->i", face, nrm[t].sum(1)) < 0
        if wrong.mean() > 0.5:                           # the local frame may be mirrored: the whole cloud turns at once
            t = t[:, ::-1]
        r = np.linalg.norm(pos, axis=1)
        clearance = min(clearance, float((r - g.sample(highest, pos / r[:, None])).min()))
        parts.append((d, pos, nrm, t))
    Rl.log("meshed, %d -> %d triangles" % (total, sum(len(p[3]) for p in parts)))
    chunks = chunked(parts)
    report = write(folder, chunks)
    report.update(clouds=len(parts), length=[round(float(x), 1) for x in np.percentile(size, [0, 50, 100])], thickness=[round(float(x), 1) for x in np.percentile(thick, [0, 50, 100])],
                  creaseNormals=int(creases[0]), creasesLeft=int(creases[1]), smallestGapToGround=round(clearance, 2), undersides=[round(min(c[1] for c in clouds), 1), round(max(c[1] for c in clouds), 1)], **{k: round(v, 4) if isinstance(v, float) else v for k, v in info.items()})
    print(json.dumps({k: v for k, v in report.items() if k != "chunks"}, indent=1), flush=True)
    fresh = os.path.join(folder, "wolken.bin.neu")
    if report["windingAgainstNormals"]["disagreeing"] or report["openEdges"] or clearance <= 2:
        os.remove(fresh)
        raise SystemExit("[ersatzplanet] cloud checks FAILED, wolken.bin left as it was")
    os.replace(fresh, os.path.join(folder, "wolken.bin"))
    with open(os.path.join(folder, "wolken.json"), "w", encoding="utf-8") as fh:
        json.dump(report, fh, indent=1)
    if render:
        pictures(g, refined, os.path.join(folder, "wolken.bin"), render, views)


def chunked(parts):
    seeds = fibonacci(CHUNKS)
    near = np.array([int(np.argmax(seeds @ p[0])) for p in parts])
    out = []
    for k in range(CHUNKS):
        mine = [parts[i] for i in np.flatnonzero(near == k)]
        if not mine:
            continue
        at = np.cumsum([0] + [len(p[1]) for p in mine])
        out.append((np.concatenate([p[1] for p in mine]).astype("<f4"), np.concatenate([p[2] for p in mine]).astype("<f4"),
                    np.concatenate([p[3] + a for p, a in zip(mine, at)]).astype("<u4")))
    return out


def write(folder, chunks):
    """Per chunk: int32 vertices, int32 indices, float32 positions, float32 normals, uint32 indices. Unity axes, planet-local metres.

    Winding: Unity draws the side from which a, b, c run clockwise. In its left-handed frame that is the side cross(b - a, c - a)
    points to (Mesh.RecalculateNormals and Planets/WaterSurfaces.cs rely on the same rule), so the product points OUT of the cloud.
    """
    os.makedirs(folder, exist_ok=True)
    meta, bad, holes, tris, verts = [], 0, 0, 0, 0
    worst = 1.0
    with open(os.path.join(folder, "wolken.bin.neu"), "wb") as fh:
        for p, n, t in chunks:
            np.array([len(p), t.size], "<i4").tofile(fh)
            p.tofile(fh)
            n.tofile(fh)
            t.tofile(fh)
            e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]).astype(np.int64)
            _, sides = np.unique(np.sort(e, 1) @ np.array([1 << 32, 1]), return_counts=True)
            holes += int((sides % 2).sum())
            c = np.cross((p[t[:, 1]] - p[t[:, 0]]).astype(F8), (p[t[:, 2]] - p[t[:, 0]]).astype(F8))
            m = n[t].sum(1).astype(F8)
            dot = np.einsum("ij,ij->i", c, m) / np.maximum(np.linalg.norm(c, axis=1) * np.linalg.norm(m, axis=1), 1e-12)
            bad += int((dot <= 0).sum())
            worst = min(worst, float(dot.min()))
            centre = (p.min(0).astype(F8) + p.max(0)) / 2
            meta.append(dict(vertices=len(p), indices=int(t.size), centre=[round(float(x), 2) for x in centre],
                             radius=round(float(np.linalg.norm(p - centre, axis=1).max()), 2)))
            tris += len(t)
            verts += len(p)
    p, n, t = chunks[0]
    a, b, c = p[t[0]].astype(F8)
    return dict(format="per chunk: int32 vertexCount, int32 indexCount, float32 positions[3v], float32 normals[3v], uint32 indices[i]; little-endian; Unity axes, planet-local metres",
                chunkCount=len(chunks), vertices=verts, triangles=tris,
                winding="clockwise front faces seen from outside (Unity): cross(b - a, c - a) points OUT of the cloud, along the vertex normals",
                windingAgainstNormals=dict(checked=tris, disagreeing=bad, smallestCosine=round(worst, 4)),
                openEdges=holes,
                example=dict(a=a.round(3).tolist(), b=b.round(3).tolist(), c=c.round(3).tolist(), cross=np.cross(b - a, c - a).round(4).tolist(), normalOfA=n[t[0, 0]].astype(F8).round(4).tolist()),
                chunks=meta)


def read(path):
    raw = np.fromfile(path, np.uint8)
    at, out = 0, []
    while at < len(raw):
        nv, ni = np.frombuffer(raw, "<i4", 2, at)
        at += 8
        p = np.frombuffer(raw, "<f4", nv * 3, at).reshape(-1, 3)
        n = np.frombuffer(raw, "<f4", nv * 3, at + nv * 12).reshape(-1, 3)
        t = np.frombuffer(raw, "<u4", ni, at + nv * 24).reshape(-1, 3)
        at += int(nv) * 24 + int(ni) * 4
        out.append((p, n, t))
    return out


# ------------------------------------------------------------------ pictures
def pictures(g, refined, path, folder, views=None):
    """Reads the finished file back, so the pictures show what Unity gets. Back faces are painted magenta:
    a picture without magenta proves the clockwise winding by eye."""
    import ep_render as Rn
    os.makedirs(folder, exist_ok=True)
    want = lambda n: not views or any(n.startswith(o) for o in views)  # noqa: E731
    sun, cam = Rn.setup()
    m = bpy.data.materials.new("EP_Cloud")
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.70, 0.73, 0.80, 1)
    b.inputs["Roughness"].default_value = 1
    geo, mix, red = nt.nodes.new("ShaderNodeNewGeometry"), nt.nodes.new("ShaderNodeMixShader"), nt.nodes.new("ShaderNodeEmission")
    red.inputs[0].default_value = (1, 0, 1, 1)
    nt.links.new(geo.outputs["Backfacing"], mix.inputs[0])
    nt.links.new(b.outputs[0], mix.inputs[1])
    nt.links.new(red.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], nt.nodes["Material Output"].inputs[0])
    for k, (p, n, t) in enumerate(read(path)):
        # the axis change keeps the look, so Unity's clockwise front faces are still clockwise here; Blender wants them the other way
        o = Rn.mesh("EP_Clouds_%d" % k, Rn.to_blender(p), t[:, ::-1].astype(np.int32), material=m)
        o.data.normals_split_custom_set_from_vertices(Rn.to_blender(n).tolist())
    cannon = Rn.unit(g.meta["cannon"])
    ground = float(g.sample(refined, cannon[None])[0])
    bpy.ops.mesh.primitive_cylinder_add(radius=3.4, depth=84, location=Rn.B(cannon * (ground + 42)))
    c = bpy.context.active_object
    c.rotation_euler = Rn.B(cannon).to_track_quat('Z', 'Y').to_euler()
    dark = bpy.data.materials.new("EP_Cannon")
    dark.use_nodes = True
    dark.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.05, 0.07, 0.16, 1)
    c.data.materials.append(dark)
    obs = Rn.terrain(g, refined, step=4) + Rn.water(g, refined, 4)
    for name, d in (("wolken_orbit_a", (0.25, 0.75, -0.62)), ("wolken_orbit_b", (-0.55, -0.10, 0.80))):
        if want(name):
            d = Rn.unit(d)
            Rn.light(sun, Rn.sun_for(d, d * 2 + np.array([0.3, 0.2, 0.1])))
            Rn.aim(cam, d * 1150, (0, 0, 0), (0, 1, 0), 60)
            Rn.shoot(os.path.join(folder, name + ".png"))
    if want("wolken_kanone"):
        Rn.clear(obs)
        obs = Rn.terrain(g, refined, cannon, full=110, reach=400) + Rn.water(g, refined, 4)
        side = Rn.tangent(cannon, np.array([-0.4, 0.1, -0.9]))
        eye = cannon * (ground + 58) + side * 150
        Rn.light(sun, Rn.sun_for(cannon, eye))
        Rn.aim(cam, eye, cannon * (ground + 46), cannon, 62)
        Rn.shoot(os.path.join(folder, "wolken_kanone.png"))
