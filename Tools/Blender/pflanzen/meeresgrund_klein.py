"""Planet Harvest · small life of the seabed: giant anemone, vase sponge, tube worms, turret shells.

They are found when a sea is drained, so every form is stiff and carries itself: it has to look right under water and dry.
Everything here is drawn as rows of points (`skin`), neighbouring bands of one body share their edge exactly and `weld` joins
them after the bake: a body may change its colour or class (GLOW) at an edge and is still one closed mesh.
Budget 600 / 360 / 100 triangles. All six variants keep their parts, angles and random numbers in every level.
"""
import math

import bmesh
from mathutils import Vector

import p_kit as K
from p_kit import GLOW, MATTE, UP, Geo, direction, lerp, mix, ramp

GOLDEN = 137.508

for _name, _hex in {
    "sea_coral_dark": "#A62F4B", "sea_coral": "#F0605A", "sea_coral_light": "#FFB48E",
    "sea_magenta_dark": "#7C1E62", "sea_magenta": "#D83A8C", "sea_magenta_light": "#FFA0CE",
    "sea_ochre_dark": "#B8602A", "sea_ochre": "#F5A833", "sea_ochre_light": "#FFDD80",
    "sea_violet_dark": "#43267A", "sea_violet": "#8C58D0", "sea_violet_light": "#CDA8FA",
    "sea_chalk_dark": "#B08C7C", "sea_chalk": "#F2DEC4", "sea_chalk_light": "#FFF8E8",
    "sea_rust": "#A94A30", "sea_rock_dark": "#4A3D5C", "sea_rock": "#8F7A98", "sea_rock_light": "#D0B9C2",
    "sea_glow_gold": "#FFE27A", "sea_glow_aqua": "#7DF7E2", "sea_glow_pink": "#FF9AE0",
}.items():
    K.PALETTE.setdefault(_name, K.hexc(_hex))


# ------------------------------------------------------------------ rows of points
def ring(c, r, n, t=0.0, k=0.5, rib=0.0, spin=0.0, lift=0.0, frame=None):
    """One row: n points (point, t, k) around c. rib: every second point is pushed out / in by this share and gets a light /
    dark k; lift raises every second point (metres). frame = (x, y) of a plane, default the horizontal one."""
    x, y = frame or (Vector((0, 0, 1)), Vector((1, 0, 0)))
    out = []
    for j in range(n):
        a = 2 * math.pi * j / n + spin
        s = (1 if j % 2 == 0 else -1) if rib or lift else 0
        rr = r * (1 + rib * s)
        up = x.cross(y) * (lift * s)
        out.append((Vector(c) + x * (math.cos(a) * rr) + y * (math.sin(a) * rr) + up, t, K.clamp01(k + (0.32 * s if rib else 0))))
    return out


def dot(c, t=1.0, k=0.5):
    """A row of one point: closes a body."""
    return [(Vector(c), t, k)]


def skin(rows, lo=0, hi=None, holes=()):
    """Faces between the rows lo..hi (from the foot upwards seen from outside, then down again on the inside).
    holes = {(row, column)} leaves quads out for pores()."""
    g, ids = Geo(), []
    rows = rows[lo:] if hi is None else rows[lo:hi + 1]
    for row in rows:
        ids.append(list(range(len(g.v), len(g.v) + len(row))))
        for v, t, k in row:
            g.v.append(v)
            g.t.append(t)
            g.k.append(k)
    for i, (a, b) in enumerate(zip(ids, ids[1:])):
        faces = K.stitch(a, b)
        g.f += [q for j, q in enumerate(faces) if (i + lo, j) not in holes]
    return g


def pore(rows, i, j, size=0.62, deep=0.03):
    """(frame, pit) for the quad (i, j) left out by skin(): a sunken diamond with its own colour, 10 instead of 2 triangles."""
    n = len(rows[i])
    q = [rows[i][j], rows[i][(j + 1) % n], rows[i + 1][(j + 1) % n], rows[i + 1][j]]
    c = sum((v for v, _, _ in q), Vector()) / 4
    nrm = (q[2][0] - q[0][0]).cross(q[3][0] - q[1][0]).normalized()
    half = min((q[1][0] - q[0][0]).length, (q[2][0] - q[3][0]).length) * 0.5
    inner = []
    for e in range(4):                                          # a point towards the middle of every side, never longer than 1.5 widths
        way = (q[e][0] + q[(e + 1) % 4][0]) / 2 - c
        inner.append((c + way.normalized() * min(way.length, half * 1.5) * size - nrm * deep, (q[e][1] + q[(e + 1) % 4][1]) / 2, 0.0))
    v = [x for x, _, _ in q + inner]
    f = [(e, (e + 1) % 4, e + 4) for e in range(4)] + [((e + 1) % 4, (e + 1) % 4 + 4, e + 4) for e in range(4)]
    frame = Geo(v, f, [t for _, t, _ in q + inner], [k for _, _, k in q] + [0.15] * 4)
    return frame, Geo(v[4:], [(0, 1, 2, 3)], [t for _, t, _ in inner], [0.0] * 4)


def limb(path, radii, n, spin=0.0):
    """Rows of a tube along a path; radii has one value per point."""
    m = len(path) - 1
    return [ring(p, r, n, i / m, 0.5, spin=spin, frame=(x, y)) for i, ((p, x, y, _), r) in enumerate(zip(K.frames(path), radii))]


def lit(rows):
    """Sets k of every point to how far it lies on the upper side of its row."""
    out = []
    for row in rows:
        c = sum((v for v, _, _ in row), Vector()) / len(row)
        out.append([(v, t, 0.5 + 0.5 * (v - c).normalized().y if (v - c).length > 1e-6 else k) for v, t, k in row])
    return out


def weld(ob, sharp):
    """Joins the bands of a body along their common edges. Colour, class and UV stay per face corner; bend weight and
    occlusion are levelled, so nothing tears in the wind."""
    me = ob.data
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=2e-5)
    uv, col = bm.loops.layers.uv["Surface"], bm.loops.layers.color.get("Col")
    for v in bm.verts:
        loops = v.link_loops
        if not loops:
            continue
        w = sum(q[uv].uv.y for q in loops) / len(loops)
        a = sum(q[col][3] for q in loops) / len(loops) if col else 0
        for q in loops:
            q[uv].uv.y = w
            if col:
                q[col][3] = a
    bm.to_mesh(me)
    bm.free()
    for e in me.edges:
        e.use_edge_sharp = False
    me.set_sharp_from_angle(angle=math.radians(sharp))
    me.color_attributes.active_color = me.color_attributes["Col"]
    return ob


def welded(build):
    """Species function whose mesh is welded after the bake."""
    def run(p):
        build(p)
        finish = p.finish
        p.finish = lambda: weld(finish(), p.sharp)
    run.__doc__ = build.__doc__
    return run


# ------------------------------------------------------------------ giant anemone
FLESH = {
    "coral": (("sea_magenta_dark", "sea_coral_dark", "sea_coral", "sea_coral_light"), ("sea_coral", "sea_coral_light", "sea_ochre_light"), "sea_glow_gold"),
    "violet": (("sea_violet_dark", "sea_violet_dark", "sea_violet", "sea_violet_light"), ("sea_violet", "sea_magenta", "sea_magenta_light"), "sea_glow_aqua"),
    "ochre": (("sea_rust", "sea_ochre_dark", "sea_ochre", "sea_ochre_light"), ("sea_coral_dark", "sea_coral", "sea_coral_light"), "sea_glow_pink"),
}


def arm(at, yaw, pitch, end, length, swirl, power=1.0, steps=12):
    """Fine path of a tentacle: its pitch runs from `pitch` to `end` degrees, swirl turns it sideways."""
    pts = [Vector(at)]
    for i in range(steps):
        s = (i + 0.5) / steps
        pts.append(pts[-1] + direction(yaw + swirl * s, lerp(pitch, end, s ** power)) * (length / steps))
    return pts


def polyp(p, tag, foot, hc, R, tones, count, far, detail, reach, pose, lean):
    """One animal: ribbed column with a flared foot, thick collar, sunken mouth disc and the crown of tentacles.
    pose = (outer pitch, outer end pitch, inner pitch, inner end pitch, swirl)."""
    g = p.rng(tag)
    body, arms, glow = tones
    flesh, limbs = ramp(*body), ramp(*arms)
    n, arm_n, arm_seg = detail
    way = direction(g.uniform(0, 360)) * lean
    at = lambda s: foot + way * s * s + UP * hc * s            # noqa: E731
    rib = p.q(0.085, 0.0, 0.0)
    spin = g.uniform(0, 6.28)
    table = p.q([(-0.22, 1.05, 0.2, 1), (0.035, 1.42, 0.35, 1), (0.13, 1.02, 0.35, 1), (0.45, 0.80, 0.45, 1), (0.80, 0.92, 0.6, 1),
                 (0.95, 1.24, 0.95, 0.4), (1.02, 1.10, 0.9, 0), (0.93, 0.55, 0.3, 0)],
                [(-0.22, 1.05, 0.2, 0), (0.035, 1.42, 0.35, 0), (0.16, 0.98, 0.45, 0), (0.66, 0.84, 0.55, 0), (0.97, 1.24, 0.95, 0)],
                [(-0.22, 1.3, 0.3, 0), (0.30, 0.90, 0.5, 0), (0.95, 1.22, 0.9, 0)])
    rows = [ring(at(s), r * R, n, max(0.0, s), k, rib * w, spin) for s, r, k, w in table]
    skinc = lambda v, t, k: flesh(0.16 + 0.42 * t + 0.42 * k)    # noqa: E731
    top = at(0.98)
    p.add(skin(rows + ([] if p.lod == 0 else [dot(top, 1, 0.1)])), skinc, MATTE, 0, None, 0.03, tag)
    if p.lod == 0:                                              # glowing mouth in the middle of the disc
        p.add(skin([rows[-1], dot(at(0.97), 1, 0.4)]), glow, GLOW, 0, None, 0, tag)
    shown = p.q(count, count, far)
    p0, p1, q0, q1, swirl = pose
    for i in (j * count // shown for j in range(shown)):
        h = p.rng("%s.arm%d" % (tag, i))
        inner = i % 3 == 2                                      # two long ones outside, one short upright one inside
        yaw = math.degrees(spin) + 360 * i / count + h.uniform(-7, 7)
        ln = reach * h.uniform(0.86, 1.14) * (0.72 if inner else 1.0)
        a, b = (q0, q1) if inner else (p0, p1)
        a, b = a + h.uniform(-8, 8), b + h.uniform(-14, 14)
        root = at(0.96) + direction(yaw) * R * (0.52 if inner else p.q(0.76, 0.74, 0.68) * (0.86 if hc < R * 2 else 1)) - (direction(yaw, a) * 0.42 + UP * 0.24 * math.cos(math.radians(a))) * R * min(1.0, hc / R / 2.7)
        fine = arm(root, yaw, a, b, ln + R * 0.3, swirl + h.uniform(-14, 14))
        fat = R * h.uniform(0.25, 0.30) * (0.88 if inner else 1.0) * p.q(1.0, 1.0, 1.12)
        turn = h.uniform(0, 6)
        name = "%s.%d" % (tag, i)                                 # the root lies inside the collar
        colour = lambda v, t, k: limbs(0.05 + 0.75 * t + 0.22 * k)   # noqa: E731
        if p.lod == 2:
            path, radii, neck = [fine[0], fine[9], fine[12]], [fat, fat * 0.85], 1
        else:
            keep = [0, 3, 7, 10] if arm_seg == 3 else [0, 5, 10]
            path = [fine[j] for j in keep] + [fine[11].lerp(fine[12], 0.1), fine[12]]
            radii = [fat * lerp(1.15, 0.52, j / 10) for j in keep] + [fat * 0.98]
            neck = len(keep) - 1
        rows = lit(limb(path, radii + [0.01], arm_n, turn)[:-1]) + [dot(path[-1] + (path[-1] - path[-2]) * p.q(0.1, 0.1, 0), 1, 0.7)]
        p.add(skin(rows, 0, neck), colour, MATTE, 0.6, None, 0.04, name)
        p.add(skin(rows, neck), lambda v, t, k, t0=neck / (len(rows) - 1): mix(limbs(1.0), glow, 0.45 + 1.1 * (t - t0) / (1 - t0)), GLOW, 0.6, None, 0, name)


@welded
def anemone_giant(p):
    """Giant anemone: ribbed fleshy column, thick collar, crown of fat tentacles with glowing club tips."""
    H = p.H
    p.sharp = 130.0                                             # soft flesh: no hard edges on the three-sided arms
    p.ao = (1.2, 0.7)
    r = p.rng("form")
    tones = FLESH[p.pick("coral", "violet", "ochre", "coral", "violet", "ochre")]
    count = p.pick(14, 13, 14, 7, 14, 12)
    share = p.pick(0.52, 0.70, 0.40, 0.60, 0.44, 0.58)          # column : height
    R = H * p.pick(0.17, 0.115, 0.25, 0.155, 0.17, 0.16)
    reach = H * p.pick(0.58, 0.50, 0.50, 0.42, 0.72, 0.60)
    # outer pitch, end, inner pitch, end, swirl: fountain, palm, fingers, twins, whirl, cage
    pose = p.pick((35, 62, 72, 85, 0), (50, -50, 78, 20, 10), (52, 84, 78, 92, 0), (30, 70, 70, 88, 15), (38, 60, 60, 84, 80), (22, 142, 62, 112, 25))
    lean = H * p.pick(0.05, 0.14, 0.02, 0.10, 0.04, 0.03)
    if p.variant == 4:                                          # two animals that share a foot
        a = r.uniform(0, 360)
        fine = (p.q(8, 6, 4), 3, p.q(3, 2, 0))
        polyp(p, "a", direction(a) * R * 0.95, H * share, R, tones, count, 4, fine, reach, pose, lean)
        polyp(p, "b", direction(a + 180) * R * 1.05, H * share * 0.56, R * 0.86, tones, 5, 2, fine, reach * 0.8, pose, lean)
    else:
        polyp(p, "a", Vector(), H * share, R, tones, count, 8, (p.q(14 if count < 13 else 12, 6 if count > 13 else 8, 5), 3, p.q(3, 2, 0)),
              reach, pose, lean)


# ------------------------------------------------------------------ vase sponge
# outer wall (height, radius, k) from the foot to the lip; mouth radius 1
VASES = {
    "trumpet": [(-0.16, 0.42), (0.04, 0.50), (0.32, 0.46), (0.62, 0.62), (0.86, 0.86), (0.97, 1.04)],
    "barrel": [(-0.16, 0.80), (0.04, 0.92), (0.30, 1.16), (0.60, 1.22), (0.84, 1.08), (0.97, 1.02)],
    "urn": [(-0.16, 0.52), (0.04, 0.62), (0.30, 1.08), (0.56, 1.12), (0.80, 0.78), (0.97, 1.04)],
    "pipe": [(-0.16, 0.74), (0.04, 0.82), (0.32, 0.86), (0.62, 0.96), (0.86, 1.02), (0.97, 1.12)],
}
SPONGE = {
    "ochre": (("sea_rust", "sea_ochre_dark", "sea_ochre", "sea_ochre_light"), "sea_magenta_dark"),
    "violet": (("sea_violet_dark", "sea_violet", "sea_violet", "sea_violet_light"), "sea_violet_dark"),
    "coral": (("sea_magenta_dark", "sea_coral_dark", "sea_coral", "sea_coral_light"), "sea_magenta_dark"),
}


def vase(p, tag, foot, h, R, kind, n, fine, lean, tones):
    """One open sponge: ribbed outer wall, fat scalloped rim, inner wall down to a closed floor. Returns (rows, wall, draw):
    draw(pits) adds the faces, pits = number of sunken pores."""
    g = p.rng(tag)
    skinr, deep = ramp(*tones[0]), tones[1]
    prof = VASES[kind]
    spin, twist = g.uniform(0, 6.28), p.pick(0, 0.9, 0.5, -0.7, 1.1, 0)   # ribs may wind around the wall
    at = lambda s: foot + lean * s * abs(s) + UP * h * s         # noqa: E731
    keep = p.q(range(6) if fine else (0, 2, 3, 4, 5), {"trumpet": (0, 2, 4, 5), "urn": (0, 2, 3, 4, 5)}.get(kind, (0, 2, 3, 5)),
               {"trumpet": (0, 2, 5), "urn": (0, 3, 4, 5)}.get(kind, (0, 3, 5)))
    rib = 0.10 if p.lod == 0 or p.lod == 1 and n >= 8 else 0.0
    rows = [ring(at(prof[i][0]), prof[i][1] * R, n, max(0.0, prof[i][0]), 0.5 if i < 5 else 0.8, rib * (0.45 if i in (0, 5) else 1), spin + twist * prof[i][0],
                 R * 0.05 if i == 5 and rib else 0) for i in keep]
    wall = len(rows) - 1
    rim = p.q([(1.02, 0.88, 1.0), (0.95, 0.72, 0.6)] if fine else [(1.01, 0.80, 1.0)], [(1.0, 0.80, 1.0)], [])
    rows += [ring(at(s), q * R, n, 1.0, k, 0, spin + twist) for s, q, k in rim]
    lip = len(rows) - 1
    if fine and p.lod == 0:
        rows.append(ring(at(0.62), min(min(q for s, q in prof if s > 0.4) * 0.80, 0.74) * R, n, 0.5, 0.2, 0, spin + twist))
    rows.append(dot(at(0.84 if kind == "urn" and p.lod == 2 else 0.38), 0.0, 0.0))   # above the narrow neck of the far urn
    outside = lambda v, t, k: skinr(0.12 + 0.40 * t + 0.46 * k)  # noqa: E731
    inside = lambda v, t, k: mix(deep, skinr(0.8), t * 0.6)      # noqa: E731

    def draw(pits):
        holes = []
        r = p.rng(tag + ".pits")
        first = r.uniform(0, 1)
        for e in range(200):                                    # golden spiral over the wall: the same places in every level
            if len(holes) >= pits:
                break
            u, s = (first + e * GOLDEN / 360) % 1.0, 0.12 + 0.76 * ((e * 0.7549 + first) % 1.0)
            j = int(((u * 2 * math.pi - spin - twist * s) / (2 * math.pi) % 1.0) * n)
            i = max(q for q in range(wall) if prof[keep[q]][0] <= s)
            near = {(i, (j + d) % n) for d in (-1, 0, 1)}
            if prof[keep[i]][0] < (0.8 if fine else 0.6) and not near & set(holes):    # the wall is too thin next to the lip
                holes.append((i, j))
        p.add(skin(rows, 0, lip, holes), outside, MATTE, 0, None, 0.04, tag)
        p.add(skin(rows, lip), inside, MATTE, 0, None, 0.04, tag)
        for i, j in holes:
            frame, pit = pore(rows, i, j, 0.66, R * 0.09)
            p.add(frame, outside, MATTE, 0, None, 0.04, tag)
            p.add(pit, deep, MATTE, 0, None, 0.04, tag)
        return len(holes)
    return skin(rows).tris(), draw


@welded
def sponge_vase(p):
    """Vase sponges: a family of open ribbed vases with thick rims, pitted walls and a dark inside."""
    H = p.H
    p.sharp = 50.0
    p.ao = (1.2, 0.7)
    r = p.rng("form")
    tones = SPONGE[p.pick("ochre", "violet", "coral", "ochre", "violet", "coral")]
    kind = p.pick("trumpet", "barrel", "pipe", "urn", "trumpet", "barrel")
    count = p.pick(3, 3, 5, 3, 4, 4)
    wide = p.pick(0.27, 0.30, 0.115, 0.24, 0.20, 0.21) * H      # mouth radius of the largest one
    main = p.q(*((12, 10, 6), (14, 10, 6), (10, 8, 4), (14, 8, 5), (12, 8, 5), (12, 8, 5))[p.variant - 1])
    rest = p.q(*((10, 8, 5), (8, 8, 5), (8, 6, 4), (8, 8, 4), (8, 6, 4), (8, 6, 4))[p.variant - 1])
    spin = r.uniform(0, 360)
    parts = []
    for i in range(count):
        g = p.rng("vase%d" % i)
        s = 1.0 if i == 0 else p.pick(0.62, 0.50, 0.84, 0.60, 0.70, 0.62) * g.uniform(0.86, 1.08) * (1 - 0.06 * i)
        d = direction(spin + 360 * i / max(2, count - 1) + g.uniform(-14, 14))
        R = wide * (1.0 if i == 0 else lerp(s, 1.0, 0.35) if kind == "pipe" else s * 1.05)
        gap = 0.0 if i == 0 else (wide + R) * p.pick(0.46, 0.98, 0.88, 0.86, 0.50, 0.94)
        lean = d * H * (0.03 if i == 0 else p.pick(0.30, 0.05, 0.12, 0.08, 0.30, 0.06))
        parts.append(vase(p, "vase%d" % i, d * gap, H * s, R, kind, main if i == 0 else rest, i == 0, lean, tones))
    left = (p.budget - sum(n for n, _ in parts)) // 8 if p.lod < 2 else 0   # the triangles left over become pits
    left = min(left, p.q(30, 10, 0))
    side = int(left * 0.45 / (count - 1))
    for i, (_, draw) in enumerate(parts[1:]):
        left -= draw(side)
    parts[0][1](left)


# ------------------------------------------------------------------ tube worms
PLUMES = {
    "crimson": (("sea_magenta_dark", "sea_coral_dark", "sea_coral", "sea_coral_light"), "sea_glow_gold"),
    "magenta": (("sea_violet_dark", "sea_magenta_dark", "sea_magenta", "sea_magenta_light"), "sea_glow_aqua"),
    "amber": (("sea_rust", "sea_coral", "sea_ochre", "sea_ochre_light"), "sea_glow_pink"),
}


def fan(p, m, r, h, tips, tones, tag, y, tiers, bell):
    """Feather crown: pleated funnel with a toothed rim, closed on the inside; the heart glows. m = place at the mouth,
    bell = curved wall (4 more triangles per tip)."""
    shade, glow = ramp(*tones[0]), tones[1]
    colour = lambda v, t, k: shade(0.14 + 0.46 * t + 0.34 * k)   # noqa: E731
    for q in range(tiers):
        size = 1 - 0.30 * q
        low, high = h * 0.62 * q, h * (0.62 * q + (1.0 if tiers == 1 else 0.86))
        n = p.q(tips * 2, tips * 2, max(4, (tips + 2) // 2) if tiers == 1 else 4 - q)
        rr = r * size
        near = p.lod < 2
        rows = [dot((0, low - h * (0.32 if q else 0.22), 0), 0, 0.1)]
        if bell:
            rows.append(ring((0, lerp(low, high, 0.42), 0), rr * 0.50, n, 0.45, 0.42, 0.22, 0.4 * q))
        rows.append(ring((0, high, 0), rr, n, 1.0, 0.6, 0.19 if near else 0, 0.4 * q, h * 0.15 if near else 0))
        rim = len(rows) - 1
        rows.append(dot((0, lerp(low, high, 0.50), 0), 0.2, 0.2))
        for row in rows:
            row[:] = [(m @ v, t, k) for v, t, k in row]
        name = "%s.%d" % (tag, q)
        p.add(skin(rows, 0, rim), colour, MATTE, 0.5, y, 0.05, name)
        last = q == tiers - 1
        p.add(skin(rows, rim), (lambda v, t, k: mix(glow, shade(0.72), t * 0.85)) if last else colour, GLOW if last else MATTE, 0.5, y, 0, name)


@welded
def tubeworm_cluster(p):
    """Tube worms: pale chalk pipes with flared mouths, each with a bright toothed feather crown and a glowing heart."""
    H = p.H
    p.sharp = 75.0
    p.ao = (1.0, 0.65)
    r = p.rng("form")
    tones = PLUMES[p.pick("crimson", "magenta", "amber", "magenta", "crimson", "amber")]
    count = p.pick(6, 5, 8, 5, 7, 5)
    tiers = p.pick(1, 2, 1, 1, 1, 2)                           # two tiers: spiral "tree" crowns
    tips = p.pick(9, 6, 6, 10, 6, 5)
    girth = H * p.pick(0.048, 0.048, 0.036, 0.060, 0.050, 0.046)
    crown = H * p.pick(0.165, 0.140, 0.105, 0.215, 0.125, 0.125)
    tall = H * p.pick(0.180, 0.155, 0.150, 0.115, 0.215, 0.140)
    splay = H * p.pick(0.26, 0.20, 0.13, 0.30, 0.42, 0.16)
    chalk = ramp("sea_rock", "sea_chalk_dark", "sea_chalk", "sea_chalk_light")
    spin = r.uniform(0, 360)
    # the budget decides how many pipes get the round version: bell crowns at L0, four sides at L1
    plain = p.q(45, 21, 0) + 4 * tips * tiers
    extra = int((p.budget - 1 - plain * count) // p.q(4 * tips * tiers, 7, 1))
    for i in range(count) if p.lod < 2 else range(min(count, 7)):
        g = p.rng("worm%d" % i)
        a = spin + (0 if i == 0 else 360 * i / (count - 1) + g.uniform(-16, 16))
        d, side = direction(a), direction(a + 90)
        s = 1.0 if i == 0 else g.uniform(0.80, 0.92) if i % 2 else g.uniform(0.46, 0.68)
        far = 0.12 if i == 0 else g.uniform(0.75, 1.1)
        size = lerp(1.0, s, 0.55)
        top = H * s - tall * size * (1.0 if tiers == 1 else 1.5)
        foot = d * girth * (0.2 if i == 0 else 2.3) - UP * 0.35
        bow = side * g.uniform(-0.09, 0.09) * H
        fine = K.spline([foot, d * (girth * 2.3 + splay * far * 0.12) + bow + UP * top * 0.42, d * (girth * 2 + splay * far) * (0.3 if i == 0 else 1) + UP * top], 12)
        n = p.q(5, 4 if i < extra else 3, 3)
        th = girth * size * (1.12 if n == 3 else 1)
        path = [fine[j] for j in p.q((0, 5, 9, 12), (0, 6, 12), (0, 12))]
        axis = (fine[12] - fine[10]).normalized()
        radii = p.q((1.30, 0.92, 1.16, 0.94), (1.15, 1.0, 1.0), (1.35, 1.05))
        rows = limb(path, [th * q for q in radii], n, g.uniform(0, 6))
        for row, k in zip(rows, p.q((0.1, 0.35, 0.95, 0.25), (0.1, 0.6, 0.4), (0.15, 0.7))):   # swollen pale growth rings
            row[:] = [(v, t, k) for v, t, _ in row]
        m = K.place(path[-1], axis, g.uniform(0, 360))
        tag = "worm%d" % i
        if p.lod < 2:                                           # flared mouth with a dark throat
            c = path[-1] + axis * th * p.q(0.38, 0.10, 0)                     # flat, so that the steep crown cuts it cleanly
            rows.append([(c + (v - path[-1]).normalized() * th * 1.6, 1.0, 1.0) for v, _, _ in rows[-1]])
            rows.append(dot(path[-1] + axis * th * p.q(0.12, -0.05, 0), 1.0, 0.0))
        tube = lambda v, t, k: chalk(0.12 + 0.55 * k + 0.33 * t) if k > 0.01 else K.rgb("sea_magenta_dark")   # noqa: E731
        if p.lod == 2:                                          # the open end hides between the walls of the crown
            thin = min(1.0, crown * size * 0.30 / (th * 1.05))
            rows[-1] = [(path[-1].lerp(v, thin) + axis * tall * size * 0.38, t, k) for v, t, k in rows[-1]]
        p.add(skin(rows), tube, MATTE, 0, None, 0.05, tag)
        fan(p, m, crown * size, tall * size, tips, tones, tag, path[-1].y, tiers, p.lod == 0 and i < extra)


# ------------------------------------------------------------------ turret shells
SHELLS = {
    "ivory": (("sea_rust", "sea_chalk_dark", "sea_chalk", "sea_chalk_light"), "sea_glow_aqua"),
    "rose": (("sea_magenta_dark", "sea_coral", "sea_coral_light", "sea_chalk_light"), "sea_glow_gold"),
    "violet": (("sea_violet_dark", "sea_violet", "sea_violet_light", "sea_chalk_light"), "sea_glow_pink"),
}


def tip_scale(whorls):
    return 0.62 ** whorls


def screw(p, tag, m, length, R, whorls, n, tones, mouth, knobs, full):
    """A real screw: one strip winds up the cone, its upper seam is the lower seam of the next turn. Local +y = tip, the
    mouth is a flared glowing trumpet on the first turn (local +z). knobs pushes every second point of the keel out, full =
    round turns (one more row)."""
    shade, glow = ramp(*tones[0]), tones[1]
    end = tip_scale(whorls)
    size = lambda j: end ** (j / (n * whorls))                   # noqa: E731  shrinks evenly per step
    y = lambda j: length * (1 - size(j)) / (1 - end)             # noqa: E731
    last = n * whorls

    def point(j, r, up, k):
        a = 2 * math.pi * j / n
        q = R * r * size(j + n * up)
        return m @ Vector((math.sin(a) * q, lerp(y(j), y(j + n), up), math.cos(a) * q)), j / last, k
    lines = [[point(j, 0.74, 0, 0.0) for j in range(last + 1)]]
    bump = lambda j: 1 + (knobs if j % 2 == 0 else -knobs * 0.4)  # noqa: E731
    for r, up, k in ((1.13, 0.26, 0.62), (1.17, 0.66, 1.0)) if full else ((1.24, 0.42, 0.85),):
        peak = up > 0.3
        lines.append([point(j, r * (bump(j) if peak else 1), up, k) for j in range(last - n + 1)])
    pts, at = [], []
    for line in lines:
        at.append(len(pts))
        pts += line
    foot, top = len(pts), len(pts) + 1
    pts += [(m @ Vector((0, -length * 0.14, 0)), 0, 0.2), (m @ Vector((0, length + R * end * 2.2, 0)), 1, 0.6)]
    f = []
    for j in range(last - n):
        way = [q + j for q in at] + [j + n]                      # from the lower seam over the belly to the upper seam
        f += [(a, a + 1, b + 1, b) for a, b in zip(way, way[1:])]
    f += [(foot, j + 1, j) for j in range(n)] + [(last - n + j, last - n + j + 1, top) for j in range(n)]
    e = last - n
    f += [tuple(at) + (n,), (last,) + tuple(q + e for q in reversed(at)), (0, n, foot), (last, e, top)]     # the two ends of the strip
    g = Geo([v for v, _, _ in pts], f, [t for _, t, _ in pts], [k for _, _, k in pts])
    colour = lambda v, t, k: shade(0.02 + 0.78 * k + 0.16 * t)   # noqa: E731
    p.add(g, colour, MATTE, 0, None, 0.05, tag)
    if mouth:
        trumpet(p, tag, m, R, y(n), colour, shade, glow, p.q(8 if full and whorls > 3 else 6, 6 if whorls > 3 else 5 if R > 0.2 else 4, 4))


def trumpet(p, tag, m, R, turn_height, colour, shade, glow, n):
    """The opening: a flared lip that leaves the first turn along its tangent, with a glowing floor."""
    big = min(turn_height * 0.46, R * 0.62)
    c = Vector((R * p.q(0.15, 0.15, 0.30), turn_height * 0.48, R * p.q(0.70, 0.70, 0.60)))
    squat = R > turn_height * 0.8                               # wide first turn: the mouth looks further out and is shorter
    way = Vector((-0.90, 0.10, 0.75 if squat else 0.42)).normalized()
    path = [c + way * R * q * (0.84 if squat else 1) for q in (-0.45, 0.12, 0.62, 0.92)]
    up = (UP - way * way.y).normalized()
    side = up.cross(way)

    def lip(c, size, k):                                        # upright drop: narrow above, round below
        out = []
        for j in range(n):
            a = 2 * math.pi * (j + 0.5 * (n % 4 != 0)) / n
            out.append((c + (side * (math.cos(a) * (0.84 - 0.20 * math.sin(a))) + up * (math.sin(a) * 1.08)) * size * big, 0.1, k))
        return out
    rows = [dot(path[0], 0.1, 0.4)] + p.q([lip(path[1], 0.76, 0.4), lip(path[2], 0.92, 0.5)], [lip(path[2], 0.92, 0.5)], []) + [lip(path[3], 1.24, 1.0)]
    if p.lod < 2:
        rows.append(lip(path[3] - way * R * 0.03, 0.92, 0.9))
    rim = len(rows) - 1
    rows.append(dot(path[2] - way * R * p.q(0.18, 0.18, -0.20), 1, 0.5))
    for row in rows:
        row[:] = [(m @ v, t, k) for v, t, k in row]
    p.add(skin(rows, 0, rim), colour, MATTE, 0, None, 0.05, tag)
    p.add(skin(rows, rim), lambda v, t, k: K.rgb(glow) if t > 0.5 else mix(glow, shade(0.45), 0.6), GLOW)


def far_screw(p, tag, m, length, R, turns, n, tones, mouth, whorls):
    """Shell of the far level: the same cone as a lathe with `turns` keels."""
    shade, glow = ramp(*tones[0]), tones[1]
    end = tip_scale(whorls)
    y = lambda w: length * (1 - end ** (w / whorls)) / (1 - end)   # noqa: E731   height after w turns
    rows = [ring((0, -length * 0.14, 0), R * 0.50, n, 0, 0.3)]
    for i in range(turns):
        w = i * whorls / turns
        rows.append(ring((0, y(w + 0.45), 0), R * 1.2 * end ** ((w + 0.45) / whorls), n, w / whorls, 0.85))
        if i < turns - 1:
            w = (i + 1) * whorls / turns
            rows.append(ring((0, y(w), 0), R * 0.84 * end ** (w / whorls), n, w / whorls, 0.2))
    rows.append(dot((0, length + R * end * 2.2, 0), 1, 0.6))
    for row in rows:
        row[:] = [(m @ v, t, k) for v, t, k in row]
    colour = lambda v, t, k: shade(0.02 + 0.70 * k + 0.16 * t)   # noqa: E731
    p.add(skin(rows), colour, MATTE, 0, None, 0.05, tag)
    if mouth:
        trumpet(p, tag, m, R, y(1), colour, shade, glow, 4)


@welded
def shell_spire(p):
    """Turret shells grown onto a rock: screw-wound cones with keels, some with a glowing mouth."""
    H = p.H
    p.sharp = 48.0
    p.ao = (1.0, 0.65)
    r = p.rng("form")
    tones = SHELLS[p.pick("ivory", "rose", "violet", "rose", "ivory", "violet")]
    count = p.pick(3, 3, 4, 3, 4, 3)
    # length, radius (shares of H), turns, knobs
    ln, rad, turns, knobs = p.pick((0.86, 0.185, 6, 0), (0.86, 0.32, 4, 0.16), (0.84, 0.16, 6, 0), (0.80, 0.40, 4, 0), (0.88, 0.13, 6, 0.12), (0.92, 0.21, 5, 0.14))
    mouths = p.pick((0,), (0, 1), (0, 2), (0, 1), (0,), (0, 1))
    limpets = p.pick(5, 2, 0, 2, 3, 4)
    face = 180 + r.uniform(-35, 35)                             # where the mouth of the large shell looks
    # the rock: a squat boulder
    g = p.rng("rock")
    rx, rh = H * p.pick(0.31, 0.40, 0.36, 0.44, 0.32, 0.31), H * p.pick(0.20, 0.16, 0.20, 0.18, 0.18, 0.24)
    n = p.q(p.pick(8, 7, 6, 7, 8, 8), 6 if count > 3 else 7, 5)
    wild = [g.uniform(0.80, 1.20) for _ in range(8)]
    rough = lambda row, up: [(Vector((v.x * w, v.y + (w - 1) * rh * 0.8 * up, v.z * w)), t, k + (w - 1) * 0.6 * up)   # noqa: E731
                             for j, (v, t, k) in enumerate(row) for w in (K.sample(wild + wild[:1], j / len(row)),)]
    rock = [ring((0, -0.3, 0), rx * 0.95, n, 0, 0.15), ring((0, rh * 0.45, 0), rx, n, 0.4, 0.4), ring((0, rh, 0), rx * 0.62, n, 0.8, 0.8)]
    if p.lod == 2:
        rock = [rock[0], ring((0, rh * 0.75, 0), rx * 0.90, n, 0.5, 0.6)]
    rock = [rough(row, float(i > 0)) for i, row in enumerate(rock)] + [dot((0, rh * 1.12, 0), 1, 0.9)]
    stone = ramp("sea_rock_dark", "sea_rock", "sea_rock_light")
    p.add(skin(rock), lambda v, t, k: stone(0.10 + 0.85 * k), MATTE, 0, None, 0.05, "rock")
    shade = ramp(*tones[0])
    for i in range(limpets if p.lod < 2 else 0):                # small cones that sit on the flank of the rock
        q = p.rng("limpet%d" % i)
        a = face + 360 * (i + 0.5) / limpets + q.uniform(-18, 18)
        w = K.sample(wild + wild[:1], (a / 360) % 1.0)
        at = direction(a) * rx * w * 0.77 + UP * rh * 0.72
        z = H * q.uniform(0.045, 0.07)
        m = K.place(at, direction(a, 52), q.uniform(0, 360))
        rows = [[(m @ v, t, k) for v, t, k in row] for row in (ring((0, -z * 1.0, 0), z * 1.4, 5, 0, 0.3), dot((0, z * 0.95, 0), 1, 0.9))]
        p.add(skin(rows), lambda v, t, k: shade(0.3 + 0.6 * k), MATTE, 0, None, 0.06, "limpet%d" % i)
    for i in range(count):
        q = p.rng("shell%d" % i)
        a = face + (0 if i == 0 else 360 * (i - 0.5) / (count - 1) + q.uniform(-12, 12))
        d = direction(a)
        s = 1.0 if i == 0 else p.pick(0.50, 0.52, 0.64, 0.50, 0.62, 0.46) * q.uniform(0.86, 1.12)
        tilt = q.uniform(4, 9) if i == 0 else p.pick(38, 32, 26, 42, 24, 46) + q.uniform(-6, 6)
        L, R = H * ln * s, H * rad * s
        root = d * (0 if i == 0 else rx * 0.62) + UP * rh * (0.95 if i == 0 else 0.72) - UP * L * (0.04 if i == 0 else 0)
        # the open side of the trumpet is local -x: the large one looks at `face`, the others upwards
        m = K.place(root, direction(a, 90 - tilt), a + (66 if i == 0 else 180))
        tag = "shell%d" % i
        if p.lod == 2:
            far_screw(p, tag, m, L, R, 3 if i == 0 else 1, (4 if count > 3 else 5) if i == 0 else 3, tones, i == 0, turns if i == 0 else 3)
            continue
        slim = turns > 4
        sides = p.q((8 if slim else 10) if i == 0 else 6 if slim else 8, (6 if slim else 8) if i == 0 else 4 if slim else 5, 0)
        screw(p, tag, m, L, R, turns if i == 0 else 3, sides, tones, i in mouths, knobs, p.lod == 0 and (i == 0 or count < 4))
    p.deform(("displace", 0.04, 0.6, p.species + str(p.variant)))
    p.collider(0, 0, max(rx * 0.95, 0.2), H * 0.85)


def spec(build, height, heights, radius, blocks=False):
    return dict(build=build, category="bush", size="small", height=height, heights=heights, trunk_radius=radius, blocks=blocks)


SPECIES = {
    "Anemone_Giant": spec(anemone_giant, (1.2, 2.2), (1.7, 2.2, 1.25, 1.9, 1.45, 2.0), 0.3),
    "Sponge_Vase": spec(sponge_vase, (1.0, 2.0), (1.6, 1.2, 2.0, 1.4, 1.8, 1.05), 0.35),
    "Tubeworm_Cluster": spec(tubeworm_cluster, (1.0, 2.0), (1.6, 1.8, 2.0, 1.2, 1.05, 1.45), 0.25),
    "Shell_Spire": spec(shell_spire, (0.8, 1.6), (1.4, 1.1, 1.3, 0.85, 1.2, 1.6), 0.35, True),
}
