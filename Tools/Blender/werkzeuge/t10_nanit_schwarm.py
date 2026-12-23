"""10 Nanit-Schwarm (AlienTool_NaniteHive) v5: a chambered nautilus that breeds a swarm.

Idea: the hive is a cut-open spiral shell. Every chamber of the spiral holds one brood comb of glowing hexagonal cells, so the
flank the player looks at is the charge gauge: after a release all chambers are empty, then the brood grows back chamber by
chamber, from the oldest one at the hub to the youngest at the mouth. Nothing covers the works: septa, combs, the queen in the
hub and the comb in the throat are all in plain sight.

Silhouette: a spiral wheel, carried in a two-armed fork that grows out of the grip, with a tulip of five lips at the mouth
(+Z). Materials: ivory skeleton (septa, rails, fork, collar), nacre scales that run from ivory to deep petrol, a dark grip,
lime light (AlienToolFx.Accent).

What moves, and what it follows (inputs of Player/ToolRig.cs):
  Schuppe_1..6      scales over the chambers, hinged at their older edge. shot: all fly open and let the brood out;
                    drive (swarm is away): they fan like bees that air the hive; idle: a slow breath runs round the spiral
  Brut_1..6         brood combs, one per chamber. charge: scale from 0, one chamber after the other; a wave of light runs
                    from the hub to the mouth all the time
  Lippe_1..5        lips of the mouth. shot: open like a flower; drive: stay ajar and taste the air
  Koenigin          the queen crystal in the hub. charge: small, dim and beating fast while she breeds, calm and bright when ready
  Waechter_L/_R     guard rings round the queen, one per flank, against each other. drive: race while the swarm is out
  Schwarm_A/_B      the swarm: two clouds that leave the mouth and whirl against each other (shot), collapsed at rest
  Wabe              light of the comb in the throat (charge)
  Ader              light lines in the fork, from the hand to the queen (drive)

Unity space, metres, +Z = working direction, pivot = centre of the grip.
"""
import math
import random

from mathutils import Matrix, Vector

import t10_formen as F
import werkzeug_kit as K

NAME = "AlienTool_NaniteHive"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienNaniteHive"

VIEWS = (("1_vorne-schraeg", 130.0, 20.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 40.0, 28.0))

K.PALETTE.update({
    "stock_schuppe": ((0.90, 0.87, 0.78), K.ALIEN),         # scales, painted by scale_hue
    "stock_perle": ((0.93, 0.89, 0.80), K.ALIEN),           # skeleton: septa, rails, fork, collar, lips
    "stock_spindel": ((0.80, 0.80, 0.74), K.ALIEN),         # the inner whorls
    "stock_griff": ((0.075, 0.095, 0.105), K.JOINT),
    "stock_tief": ((0.10, 0.27, 0.27), K.ALIEN),            # back of the comb in the throat
    "glow_lime": ((0.80, 1.00, 0.30), K.CRYSTAL),
    "glow_lime_tief": ((0.42, 0.68, 0.08), K.CRYSTAL),
})
PETROL, IVORY, ROSE = Vector((0.07, 0.25, 0.27)), Vector((0.93, 0.89, 0.80)), Vector((0.93, 0.76, 0.70))

# ---- contract
OLD_SIZE = (0.206, 0.374, 0.372)
SLOTS_MAX = 4
BUDGET = (35000, 8000, 2000)
RECHARGE = 45.0

# ------------------------------------------------------------------ the spiral
HUB = Vector((0.0, 0.125, 0.150))
R0, GROWTH, W0 = 0.118, 2.9, 0.066          # outer radius at the top, growth per turn, half width there
RATE = math.log(GROWTH) / 360
MOUTH = -38.0                               # the body chamber runs straight on for 38 "degrees" beyond the top
AHEAD = 0.0017                              # metres per degree there
CHAMBERS = ((2, 42), (42, 82), (82, 116), (148, 190), (190, 232), (232, 276))      # degrees back from the top; 1 = youngest


def spoke(u):
    """(origin, outward direction, direction towards the mouth) at u degrees back from the top."""
    if u < 0:
        return HUB + Vector((0, 0, -u * AHEAD)), Vector((0, 1, 0)), Vector((0, 0, 1))
    a = math.radians(u)
    return HUB, Vector((0, math.cos(a), -math.sin(a))), Vector((0, math.sin(a), math.cos(a)))


def outer(u):
    return R0 * math.exp(-RATE * u) if u >= 0 else R0 + 0.006 * F.smooth(-u / 38)


def inner(u):
    return outer(u) / GROWTH if u >= 0 else R0 / GROWTH - 0.008 * F.smooth(-u / 9) - 0.014 * F.smooth(-u / 38)


def wide(u):
    return W0 * (outer(u) / R0) ** 0.75 if u >= 0 else W0 + 0.008 * F.smooth(-u / 38)


def wall(u, deg, lift=0.0, e=2.3):
    """Point on the shell tube (0 = right flank, 90 = outside) and its normal."""
    o, d, _ = spoke(u)
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)
    x, y = math.copysign(abs(c) ** (2 / e), c), math.copysign(abs(s) ** (2 / e), s)
    w, h, r = wide(u), (outer(u) - inner(u)) / 2, (outer(u) + inner(u)) / 2
    n = (Vector((1, 0, 0)) * (math.copysign(abs(x) ** (e - 1), x) / w) + d * (math.copysign(abs(y) ** (e - 1), y) / h)).normalized()
    return o + Vector((w * x, 0, 0)) + d * (r + h * y) + n * lift, n


SHARE = ((0.0, 0.60), (0.25, 0.86), (0.5, 0.97), (0.75, 0.90), (1.0, 0.60))


def share(b):
    """Half width of a chamber at height b (0 = inner whorl, 1 = outside)."""
    for (b0, s0), (b1, s1) in zip(SHARE, SHARE[1:]):
        if b <= b1:
            return F.lerp(s0, s1, F.smooth((b - b0) / (b1 - b0)) * 0.5 + (b - b0) / (b1 - b0) * 0.5)
    return SHARE[-1][1]


def hinge(k):
    """Pivot of a scale: on the outside of its older septum."""
    u = CHAMBERS[k][1] - 1.5
    o, d, _ = spoke(u)
    return o + d * (outer(u) + 0.004)


MID = Vector((0.0, HUB.y + (outer(MOUTH) + inner(MOUTH)) / 2, HUB.z - MOUTH * AHEAD))       # middle of the mouth
MW, MH = wide(MOUTH), (outer(MOUTH) - inner(MOUTH)) / 2
LIPS = (90.0, 162.0, 234.0, 306.0, 18.0)


def lip_at(deg, grow=1.0, z=0.0):
    a = math.radians(deg)
    return MID + Vector((MW * grow * math.cos(a), MH * grow * math.sin(a), z))


def lip_axis(deg):
    """Tangent of the mouth: a positive turn (Unity) opens the lip outwards."""
    a = math.radians(deg)
    return Vector((-MW * math.sin(a), MH * math.cos(a), 0)).normalized()


SWARM = MID + Vector((0, 0, 0.034))
SMALL = 1 / 15                              # the swarm is drawn collapsed

# ------------------------------------------------------------------ game data (manifest -> gen_tool_rigs.py -> ToolRigs.cs)
PROFILE = {"spin_up": 0.3, "spin_down": 3.0, "hold": 6.0, "shot_rise": 0.25, "shot_fall": 1.3}
HAND = {"scale": 1.06, "position": [0, 0.025, 0], "euler": [0, -9, 0]}
OPEN = (34.0, 32.0, 28.0, 15.0, 26.0, 26.0)
START = (0.62, 0.48, 0.34, 0.20, 0.09, 0.0)     # share of the charge at which a chamber begins to fill
RIG = []
for _k in range(6):
    _n = f"Schuppe_{_k + 1}"
    RIG += [{"part": _n, "kind": "swing", "by": "shot", "axis": [-1, 0, 0], "idle": 0.0, "work": OPEN[_k]},
            {"part": _n, "kind": "swing", "by": "drive", "axis": [-1, 0, 0], "idle": 0.0, "work": 5.0, "pulse_idle": 1.2,
             "pulse_work": 3.5, "hz_idle": 0.25, "hz_work": 1.5, "phase": round(_k / 6, 4)}]
for _k in range(6):
    RIG += [{"part": f"Brut_{_k + 1}", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": round(-START[_k] / (1 - START[_k]), 4),
             "work": 1.0},
            # second factor of the size: a comb is almost full long before the charge is, x * (2.4 - 1.4 x) instead of x
            {"part": f"Brut_{_k + 1}", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": round(2.4 + 1.4 * START[_k] / (1 - START[_k]), 4),
             "work": 1.0},
            {"part": f"Brut_{_k + 1}", "kind": "glow", "by": "drive", "idle": 1.7, "work": 2.2, "pulse_idle": 0.5, "pulse_work": 0.8,
             "hz_idle": 0.4, "hz_work": 1.2, "phase": round(_k / 6, 4)}]
for _k, _a in enumerate(LIPS):
    _x = [round(c, 5) for c in lip_axis(_a)]
    RIG += [{"part": f"Lippe_{_k + 1}", "kind": "swing", "by": "shot", "axis": _x, "idle": 0.0, "work": 34.0},
            {"part": f"Lippe_{_k + 1}", "kind": "swing", "by": "drive", "axis": _x, "idle": 0.0, "work": 14.0, "pulse_idle": 0.9,
             "pulse_work": 3.0, "hz_idle": 0.25, "hz_work": 0.7, "phase": round(_k / 5, 4)}]
RIG += [
    {"part": "Koenigin", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 0.80, "work": 1.0, "pulse_idle": 0.07,
     "pulse_work": 0.03, "hz_idle": 1.7, "hz_work": 0.5},
    {"part": "Koenigin", "kind": "spin", "by": "drive", "axis": [1, 0, 0], "idle": 30.0, "work": 120.0},
    {"part": "Koenigin", "kind": "glow", "by": "charge", "idle": 0.6, "work": 2.3, "pulse_idle": 0.5, "pulse_work": 0.3,
     "hz_idle": 1.7, "hz_work": 0.5},
    {"part": "Waechter_L", "kind": "spin", "by": "drive", "axis": [1, 0, 0], "idle": 45.0, "work": 420.0},
    {"part": "Waechter_R", "kind": "spin", "by": "drive", "axis": [1, 0, 0], "idle": -45.0, "work": -420.0},
    # the clouds only show beyond the lips (scale 0 up to a weight of 0.35) and dissolve out there
    {"part": "Schwarm_A", "kind": "slide", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": 0.34},
    {"part": "Schwarm_A", "kind": "spin", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": 420.0},
    {"part": "Schwarm_A", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": -8.0, "work": 15.0},
    {"part": "Schwarm_B", "kind": "slide", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": 0.24},
    {"part": "Schwarm_B", "kind": "spin", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": -300.0},
    {"part": "Schwarm_B", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": -8.0, "work": 13.0},
    {"part": "Wabe", "kind": "glow", "by": "charge", "idle": 0.25, "work": 1.7, "pulse_idle": 0.1, "pulse_work": 0.3, "hz_idle": 0.5,
     "hz_work": 0.4},
    {"part": "Ader", "kind": "glow", "by": "drive", "idle": 1.5, "work": 2.6, "pulse_idle": 0.4, "pulse_work": 0.9, "hz_idle": 0.4,
     "hz_work": 1.2},
]


# ------------------------------------------------------------------ static body
def coil(t, body):
    """The older whorls: one solid spiral with growth ribs that runs into the hub."""
    a, b = CHAMBERS[-1][1], 800
    n, m = t.pick(76, 30, 16), t.pick(14, 8, 6)
    rings = []
    for i in range(n + 1):
        u = F.lerp(a, b, i / n)
        rib = 0.020 * outer(u) * (0.5 + 0.5 * math.cos(math.radians(u * 20))) if t.lod == 0 else 0.0
        o, d, _ = spoke(u)
        w, lo, hi = wide(u) * 0.97, inner(u) * 0.90, outer(u) * 0.985
        ring = []
        for x, y in F.outline(m, 2.3):
            out = max(0.0, y) + 0.35 * abs(x)
            ring.append(tuple(o + Vector((x * (w + rib * 0.6), 0, 0)) + d * ((lo + hi) / 2 + (hi - lo) / 2 * y + rib * min(1.0, out) * (y > -0.2))))
        rings.append(ring)
    body.add(K.geo_loft(rings), None, "stock_spindel", keep=True)


def septa(t, body):
    """Walls between the chambers, hollow towards the mouth like those of a nautilus."""
    for u in t.pick((42, 82, 116, 148, 190, 232), (42, 82, 116, 148, 190, 232), (42, 82, 190, 232)):
        lo, hi = inner(u) * 0.93, outer(u) * 0.955

        def surf(s, b, u=u, lo=lo, hi=hi):
            r = F.lerp(lo, hi, b)
            x = 2 * s - 1
            back = 0.115 * outer(u) * (1 - x * x * 0.85) * math.sin(math.pi * min(1.0, 0.12 + 0.88 * b))
            o, d, f = spoke(u + math.degrees(back / r))
            return o + Vector((x * wide(u) * 0.985 * share(b), 0, 0)) + d * r, f
        body.add(F.pillow(surf, 0.0042, t.pick(9, 4, 2), t.pick(6, 2, 1), rim=(0.035, 0.05), steps=1), None, "stock_perle",
                 keep=True)


def rails(t, body):
    """Two spiral rails tie the septa together at the shoulders."""
    if t.lod == 2:
        return
    for side in (21, 159):
        pts = [wall(F.lerp(t.pick(0, 10, 10), 300, i / t.pick(40, 14, 0)), side, -0.0016)[0] for i in range(t.pick(40, 14, 0) + 1)]
        body.add(K.geo_sweep(pts, K.circle(0.0027, t.pick(6, 5, 4))), None, "stock_perle", keep=True)


def throat(t, body, light):
    """Body chamber: a pearl tube with a thick rolled lip, the comb with its glowing cells inside."""
    m = t.pick(44, 18, 9)
    # growth folds: every one a little further out than the last, like the lip of a shell that moved on
    out = t.pick([(8, 0.0020)] + [p for i in range(5) for p in ((3 - 8 * i, 0.0062 if i else 0.0036), (0.5 - 8 * i, 0.0040 if i else 0.0032), (-3 - 8 * i, 0.0028))], ((6, 0.004), (-10, 0.004), (-28, 0.004), (-35, 0.004)),
                 ((6, 0.004), (-34, 0.004)))
    rings = [[tuple(wall(u, 360 * k / m, grow)[0]) for k in range(m)] for u, grow in out]
    for grow, u in t.pick(((0.0085, -38.5), (0.0095, -41.5), (0.0070, -44.5), (0.0015, -46), (-0.0035, -44.5)), ((0.0085, -39), (0.005, -45), (-0.0035, -44)),
                          ((0.006, -44),)):
        rings.append([tuple(wall(max(u, MOUTH), 360 * k / m, grow)[0] + Vector((0, 0, max(0.0, MOUTH - u) * AHEAD))) for k in range(m)])
    rings += [[tuple(wall(u, 360 * k / m, -0.0040)[0]) for k in range(m)] for u in t.pick((-36, -24, -10, 4), (-34, -10, 4), (-30, 4))]
    body.add(K.geo_loft(rings, closed=True), None, "stock_perle", keep=True)
    if t.lod < 2:                       # gills: light behind the mouth, three to a side
        for side in (0, 180):
            for i, deg in enumerate((-26, 0, 26)):
                pts = [wall(F.lerp(-3, -33 + 5 * abs(i - 1), s / 10), side + (deg if side == 0 else -deg) * F.lerp(0.75, 1.0, s / 10), 0.0050)[0] for s in range(11)]
                light.add(F.limb([(*p, 0.0032 * math.sin(math.pi * (0.08 + 0.84 * s / 10)) ** 0.6, 0.0030) for s, p in enumerate(pts)], t.pick(10, 4, 3), t.pick(6, 5, 4), side=(0, 1, 0),
                                 nose=t.pick(1, 0, 0)), None, "glow_lime", keep=True)
    # the comb: a dark plate, cell walls on it, light in the cells
    z, y0 = HUB.z + 24 * AHEAD, HUB.y + (outer(-24) + inner(-24)) / 2
    w, h = wide(-24) - 0.001, (outer(-24) - inner(-24)) / 2 - 0.001
    plate = [[tuple(Vector(wall(-24, 360 * k / m, -0.0008)[0]) + Vector((0, 0, dz))) for k in range(m)] for dz in (-0.006, 0.0)]
    body.add(K.geo_loft(plate), None, "stock_tief", keep=True)
    r = 0.0100
    if t.lod == 2:
        light.add(K.geo_loft([[(x * w * f, y0 + y * h * f, zz) for x, y in F.outline(8, 2.3)] for f, zz in ((0.7, z - 0.004), (0.7, z + 0.003))]), None,
                  "glow_lime_tief", keep=True)
        return
    for i in range(-3, 4):
        for j in range(-2, 3):
            x, y = (i + (j % 2) / 2) * r * 1.80, j * r * 1.56
            if (x / (w - 0.011)) ** 2 + (y / (h - 0.010)) ** 2 > 1:
                continue
            at = Matrix.Translation((x, y0 + y, z)) @ Matrix.Rotation(math.radians(30), 4, 'Z')
            tall = 0.010 * (1 - 0.45 * ((x / w) ** 2 + (y / h) ** 2))
            ring = [(r * 0.62, -0.003), (r * 0.88, -0.003), (r * 0.88, tall * 0.8), (r * 0.80, tall), (r * 0.68, tall), (r * 0.62, tall * 0.8)]
            if t.lod == 1:
                light.add(K.geo_lathe_z([(0, -0.002), (r * 0.80, -0.002), (r * 0.66, tall * 0.7), (0, tall * 0.8)], 6, offset=0), at, "glow_lime", keep=True)
                continue
            body.add(K.geo_lathe_z([ring[0], ring[1], ring[2], ring[3], ring[5]], 6, offset=0, closed=True), at, "stock_perle", keep=True)
            light.add(K.geo_lathe_z([(0, -0.002), (r * 0.55, -0.002), (r * 0.55, tall * 0.30), (r * 0.30, tall * 0.62), (0, tall * 0.70)], 6, offset=0),
                      at, "glow_lime", keep=True)


GRIP = (0.012, 0.045)


def grip(t, body, veins):
    """Dark grip, a pearl spine along its back and the fork that carries the wheel at its hub."""
    rows = [(0, 0.052, 0.026, 0.0190, 0.0215), (0, 0.034, 0.0150, 0.0205, 0.0240), (0, 0.014, 0.0045, 0.0212, 0.0262), (0, -0.004, -0.0020, 0.0202, 0.0246),
            (0, -0.024, -0.0085, 0.0210, 0.0258), (0, -0.046, -0.0170, 0.0196, 0.0238), (0, -0.064, -0.0260, 0.0186, 0.0225), (0, -0.081, -0.0370, 0.0165, 0.0195)]
    way = F.track(rows)
    n = t.pick(54, 10, 4)
    folded = []
    for i in range(n + 1):              # soft folds where the fingers lie, smooth at both ends
        s = i / n
        fold = 0.0009 * math.cos(math.tau * 13.5 * s) * math.sin(math.pi * s) if t.lod == 0 else 0.0
        x, y, z, w, h = way(s)
        folded.append((x, y, z, w + fold, h + fold))
    body.add(F.limb(folded, n, t.pick(16, 11, 6), e=2.3, nose=t.pick(3, 1, 0)), None, "stock_griff", keep=True)

    def spine(u, v):
        x, y, z, w, h = way(F.lerp(0.10, 0.97, u))
        a = math.radians(80) * (2 * v - 1) * math.sin(math.pi * (0.10 + 0.80 * u)) ** 0.75
        n = Vector((math.sin(a) / w, 0.34 * math.cos(a) / h, -0.94 * math.cos(a) / h)).normalized()
        return Vector((math.sin(a) * w, y + 0.34 * math.cos(a) * h, z - 0.94 * math.cos(a) * h)) + n * t.pick(0.0016, 0.0016, 0.0036), n
    body.add(F.pillow(spine, 0.0062, t.pick(12, 6, 3), t.pick(8, 4, 2), rim=(0.05, 0.12), steps=t.pick(2, 1, 1)), None, "stock_perle", keep=True)
    # pommel: the last whorl of a small shell, a cap the grip grows out of
    end, before = Vector(way(1.0)[:3]), Vector(way(0.9)[:3])
    m = K.axis_frame(end, end - before) @ Matrix.Diagonal((0.90, 1.05, 1.0, 1.0))
    prof = [(0, -0.0030), (0.0170, -0.0030), (0.0212, -0.0012), (0.0222, 0.0022), (0.0204, 0.0054), (0.0176, 0.0066), (0.0186, 0.0086), (0.0182, 0.0112), (0.0150, 0.0136),
            (0.0122, 0.0144), (0.0126, 0.0160), (0.0112, 0.0186), (0.0070, 0.0208), (0, 0.0216)]
    body.add(K.geo_lathe_z(prof if t.lod == 0 else [prof[i] for i in t.pick((), (0, 2, 4, 8, 11, 13), (0, 3, 13))], t.pick(22, 10, 6)), m, "stock_perle", keep=True)
    # neck: from the grip into the coil, between the septa at 116 and 148 degrees
    body.add(F.limb([(0, 0.036, 0.015, 0.0150, 0.0165), (0, 0.056, 0.047, 0.0220, 0.0140), (0, 0.078, 0.088, 0.0300, 0.0115), (0, 0.112, 0.134, 0.0200, 0.0100)],
                    t.pick(12, 6, 3), t.pick(16, 8, 6), e=2.3, blunt=(False, False)), None, "stock_griff", keep=True)
    for x in (-1, 1):
        arm = [(x * 0.0120, 0.030, 0.018, 0.0080, 0.0085), (x * 0.0360, 0.046, 0.040, 0.0085, 0.0110), (x * 0.0600, 0.070, 0.078, 0.0060, 0.0110),
               (x * 0.0655, 0.090, 0.108, 0.0048, 0.0085), (x * 0.0575, 0.1010, 0.1250, 0.0042, 0.0055)]
        if t.lod < 2:                   # tendon: the arm goes on along the flank of the grip into the pommel
            low = []
            for i in range(9):
                gx, gy, gz, gw, gh = way(0.17 + 0.80 * i / 8)
                low.append((x * (gw + 0.0002), gy, gz + 0.0080 * (1 - i / 8), 0.0026 * (1 - 0.45 * i / 8), 0.0052 * (1 - 0.55 * i / 8)))
            body.add(F.limb(low, t.pick(18, 5, 4), t.pick(8, 5, 5), e=2.0, nose=t.pick(2, 1, 0)), None, "stock_perle", keep=True)
        body.add(F.limb(arm, t.pick(20, 7, 4), t.pick(14, 6, 5), e=2.2, nose=t.pick(2, 1, 0)), None, "stock_perle", keep=True)
        body.add(F.arc_limb((x * 0.0560, HUB.y, HUB.z), (1, 0, 0), 0.0330, 0, 360, t.pick(32, 14, 8), t.pick(8, 4, 4), 0.0036, 0.0036, e=2.4), None,
                 "stock_perle", keep=True)
        if t.lod < 2:                   # line of light on the outside of the arm, from the hand to the queen
            c = F.curve(arm, 40)
            pts = []
            for i in range(10, 39):
                w = (Vector(c[i + 1][:3]) - Vector(c[i - 1][:3])).normalized()
                pts.append(Vector(c[i][:3]) + (Vector((x, 0, 0)) - w * (w.x * x)).normalized() * (c[i][3] + 0.0002))
            veins.add(F.limb([(*p, 0.0016 - 0.0006 * i / 28, 0.0014) for i, p in enumerate(pts)], t.pick(20, 9, 4), t.pick(6, 5, 4),
                             side=lambda s: (0, 0.8, -0.6), nose=1), None, "glow_lime", keep=True)


# ------------------------------------------------------------------ moving parts
def scale(t, part, k):
    a, b = CHAMBERS[k]
    a, b = a + 1.2, b - 1.0

    def surf(u, v):
        s = 2 * v - 1
        front = 5.0 * (1 - abs(s) ** 1.7) - 2.5             # the free edge runs out in the middle
        at = F.lerp(a + 2.5 - front, b, u)
        half = 71 * (1 - 0.06 * u - 0.12 * (1 - u) ** 3)
        size = outer(at) / R0
        lift = (0.0050 + 0.0036 * (1 - u) ** 2) * (0.45 + 0.55 * size)
        return wall(at, 90 + half * s, lift)

    def ribs(u, v):
        s = abs(2 * v - 1)
        keel = 0.0030 * math.exp(-(s / 0.10) ** 2) * (1 - 0.6 * u)
        folds = 0.0011 * (0.5 + 0.5 * math.cos(math.tau * 5 * s)) * (1 - u) ** 0.7
        return (keel + folds) * outer(a) / R0
    part.add(F.pillow(surf, lambda u, v: 0.0056 * (0.5 + 0.5 * outer(a) / R0), t.pick(8, 3, 1), t.pick(20, 8, 3), rim=(0.05, 0.03), steps=t.pick(2, 1, 1),
                      relief=ribs if t.lod == 0 else None), None, "stock_schuppe", keep=True)


def brood_middle(k):
    a, b = CHAMBERS[k]
    u = (a + b) / 2 + 3.5
    o, d, _ = spoke(u)
    return o + d * F.lerp(inner(u), outer(u), 0.50)


def brood(t, part, k):
    """Seven comb cells side by side, axis across the shell: their ends are the picture on both flanks."""
    a, b = CHAMBERS[k]
    u = (a + b) / 2 + 3.5
    size = outer(u) / R0
    r = (0.0088 if k < 3 else 0.0080) * t.pick(1.0, 0.80, 0.92) * size * min(1.0, (b - a) / 38)
    mid = brood_middle(k)
    _, d, f = spoke(u)
    spots = [(0, 0)] + [(math.cos(math.radians(60 * i + 30)), math.sin(math.radians(60 * i + 30))) for i in range(6)]
    if t.lod == 2:
        part.add(K.geo_cyl_z(r * 2.3, -wide(u) * 0.80, wide(u) * 0.80, 6), F.frame(mid, f, d, (1, 0, 0)), "glow_lime", keep=True)
        return
    for i, (x, y) in enumerate(spots):
        at = mid + (f * x + d * y) * (r * 1.83)
        half = wide(u) * share(0.5 + 0.21 * y) * (0.93 if i == 0 else 0.86)
        before = len(part.bm.faces)
        part.add(F.cell(r, -half, half, bevel=0.20, dimple=0.0022 * size) if t.lod == 0 else K.geo_cyl_z(r, -half, half, 6), F.frame(at, f, d, (1, 0, 0)), "glow_lime", keep=True)
        slot = part._slot("glow_lime_tief")
        part.bm.faces.ensure_lookup_table()
        part.bm.normal_update()
        for face in part.bm.faces[before:]:
            if abs(face.normal.x) < 0.3 or (t.lod == 0 and abs(face.normal.x) < 0.9 and abs(face.calc_center_median().x) < half - r * 0.12):
                face.material_index = slot


BUD = F.track((1.10, 1.27, 1.33, 1.22, 0.94, 0.60))


def lip(t, part, deg):
    def surf(u, v):
        s = 2 * v - 1
        grow = BUD(u)
        z = 0.0105 + 0.088 * u - 0.012 * abs(s) ** 2 * u
        half = 32.5 * (1 - 0.10 * u - 0.55 * u ** 5) * (1 + 0.10 * math.sin(math.pi * u))
        a = deg + half * s
        p = lip_at(a, grow, z)
        q, r = lip_at(a, grow + 0.02, z), math.radians(a)
        n = Vector((math.cos(r) / MW, math.sin(r) / MH, 0)).normalized()
        slope = F.lerp(-0.7, 1.7, u)
        return p, n + Vector((0, 0, slope))
    part.add(F.pillow(surf, lambda u, v: 0.0062 - 0.0022 * u, t.pick(11, 5, 2), t.pick(10, 4, 1), rim=(0.05, 0.10), steps=t.pick(2, 1, 1),
                      relief=(lambda u, v: 0.0024 * (0.5 + 0.5 * math.cos(math.tau * 1.5 * (2 * v - 1))) * math.sin(math.pi * min(1, u * 1.05))) if t.lod == 0 else None),
             None, "stock_schuppe", keep=True)


def queen(t, part):
    """Cut crystal along the axle, its points look out of both flanks."""
    n = t.pick(10, 8, 6)
    prof = [(0, -0.0540), (0.0090, -0.0440), (0.0160, -0.0310), (0.0075, -0.0190), (0.0075, 0.0190), (0.0160, 0.0310), (0.0090, 0.0440), (0, 0.0540)]
    if t.lod == 2:
        prof = [prof[i] for i in (0, 2, 3, 4, 5, 7)]
    part.add(K.geo_lathe_z(prof, n), K.axis_frame(HUB, (1, 0, 0)), "glow_lime", keep=True)


def guard(t, part, side):
    c = (side * 0.0560, HUB.y, HUB.z)
    part.add(F.arc_limb(c, (1, 0, 0), 0.0232, 0, 360, t.pick(30, 14, 8), t.pick(6, 4, 4), 0.0016, 0.0016, ref=(0, 1, 0)), None, "stock_perle", keep=True)
    for i in range(3):
        a = math.radians(120 * i + 30)
        d = Vector((0, math.cos(a), math.sin(a)))
        at = Vector(c) + d * 0.0232
        part.add(K.geo_gem(0.0036, 0.0085, 0.0050, 6), F.look(at, d.cross(Vector((1, 0, 0))), d), "glow_lime", keep=True)


def swarm(t, part, seed, count, radius):
    """Nanites: darts with a tail, all heading round the axis; drawn at 1/15 of their size in the hollow of the lips."""
    rng = random.Random(seed)
    for i in range(count):
        a, q = math.tau * (i * 0.618034), math.sqrt((i + 0.5) / count)
        d = Vector((math.cos(a), math.sin(a), 0))
        at = d * (radius * q) + Vector((0, 0, rng.uniform(-0.35, 0.35) * radius * (1.2 - q)))
        way = d.cross(Vector((0, 0, 1))) * (1 if seed % 2 else -1) + Vector((0, 0, 0.6))
        s = rng.uniform(0.0055, 0.0090)
        m = Matrix.Translation(SWARM) @ Matrix.Scale(SMALL, 4) @ F.look(at, way, d)
        part.add(K.geo_gem(s * 0.42, s * 0.9, s * 2.4, 4), m, "glow_lime" if i % 3 else "glow_lime_tief", keep=True)


# ------------------------------------------------------------------ build
def shape(t):
    body = t.part("Gehaeuse")
    veins = t.part("Ader", tuple(HUB))
    comb = t.part("Wabe", tuple(MID))
    coil(t, body)
    septa(t, body)
    rails(t, body)
    throat(t, body, comb)
    grip(t, body, veins)
    for k in range(6):
        scale(t, t.part(f"Schuppe_{k + 1}", tuple(hinge(k))), k)
        brood(t, t.part(f"Brut_{k + 1}", tuple(brood_middle(k))), k)
    for k, deg in enumerate(LIPS):
        lip(t, t.part(f"Lippe_{k + 1}", tuple(lip_at(deg, 1.10, 0.0105))), deg)
    queen(t, t.part("Koenigin", tuple(HUB)))
    for side, name in ((-1, "Waechter_L"), (1, "Waechter_R")):
        if t.lod < 2:
            guard(t, t.part(name, (side * 0.0560, HUB.y, HUB.z)), side)
    if t.lod < 2:
        swarm(t, t.part("Schwarm_A", tuple(SWARM)), 3, t.pick(46, 14, 0), 0.105)
        swarm(t, t.part("Schwarm_B", tuple(SWARM)), 8, t.pick(34, 10, 0), 0.075)


# frame 192 = the swarm leaves, 24 frames a second
SHOTS = (("oben", dict(yaw=0.0, pitch=80.0)), ("vorne", dict(yaw=180.0, pitch=4.0)), ("hinten", dict(yaw=2.0, pitch=12.0)), ("links", dict(yaw=90.0, pitch=4.0)),
         ("rechts", dict(yaw=-90.0, pitch=4.0)), ("unten", dict(yaw=60.0, pitch=-35.0)),
         ("schwarm_vorne", dict(yaw=150.0, pitch=16.0, frame=198)), ("schwarm_seite", dict(yaw=70.0, pitch=10.0, frame=198)),
         ("schwarm_hinten", dict(yaw=35.0, pitch=25.0, frame=198)), ("laden", dict(yaw=60.0, pitch=16.0, frame=300)))
AUDIT_ALLOW = (
    ("motion", "Brut_*", "*", None, 0, "one factor of a product: the combs never grow beyond 1.03 of their size, checked with the frames in AUDIT_GROUPS"),
    ("motion", "Schwarm_*", "*", None, 0, "the swarm leaves the mouth between the open lips, seen only beyond them; an effect, not a body"),
)
AUDIT_ALLOW += (("group", "Schwarm_A", "Schwarm_B", None, 0, "two clouds of darts that whirl through each other on purpose"),)
AUDIT_GROUPS = ({"name": "Takt", "poses": tuple({"frame": f} for f in (24, 60, 100, 140, 194, 196, 198, 202, 210, 220, 240, 280, 340, 420))},)


def scale_hue(p, n, c):
    """Ivory at the older edge, petrol towards the free one, in flames; the lips end in petrol tips."""
    if p.z > MID.z + 0.004 and p.y > HUB.y:
        f = F.smooth((p.z - MID.z - 0.020) / 0.070)
        return IVORY.lerp(PETROL, f * 0.95)
    u = math.degrees(math.atan2(-(p.z - HUB.z), p.y - HUB.y)) % 360
    if u > 330:
        u -= 360
    for a, b in CHAMBERS:
        if a - 4 <= u <= b:
            s = (u - a) / (b - a)
            side = p.x / wide(max(0, u))
            flame = 0.17 * math.cos(side * 9.5)
            f = 1 - F.smooth((s - 0.10 + flame) / 0.62)
            return IVORY.lerp(PETROL, f * 0.95)
    return IVORY


def pearl_hue(p, n, c):
    f = 0.5 + 0.5 * math.sin(3.0 * n.x + 2.2 * n.z - 1.7 * n.y + 21 * p.y)
    return c.lerp(ROSE, 0.30 * f)


def coil_hue(p, n, c):
    r = Vector((p.y - HUB.y, p.z - HUB.z)).length
    return IVORY.lerp(PETROL * 1.4, F.smooth((0.058 - r) / 0.045) * 0.75)


def build():
    t = K.Tool(NAME, CATEGORY, "Nanit-Schwarm v5: aufgeschnittenes Nautilus-Gehaeuse, sechs Brutkammern fuellen sich nacheinander, Schuppen und Lippen "
                               "oeffnen sich fuer den Schwarm, Koenigin in der Nabe, Pivot = Griffmitte, +Z.")
    t.size = 0.4
    t.build_levels(shape, BUDGET)
    F.tint(t, {"stock_schuppe": scale_hue, "stock_perle": pearl_hue, "stock_spindel": coil_hue})
    if not globals().get("NO_TAKE"):
        F.Rig(t, RIG, PROFILE, RECHARGE).take(192, 40, 192 + 40 + 220, "NanitSchwarm")
    return t
