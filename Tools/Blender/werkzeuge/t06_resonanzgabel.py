"""06 Resonanzgabel (AlienTool_ResonanceFork) v5: "Die Glocke im Kelch". New design, not bound to the art bible.

IDEA  Two tuning forks, one inside the other and turned by 90 degrees, sit on one rod: a large low one (left, right) and a
small high one (above, below). The rod ends in a flower. In the closed flower waits a pearl of sound that rides on the rod:
the clapper. Every use can be read from cause to effect: the flower snaps open, the clapper shoots along the rod against the
yoke, both forks ring against each other, the standing wave between them swells and three wave rings run out ahead. The blow
has knocked the tuning weights off their place; they glide back while the tone dies away, the tuning ring round the neck
turns back until its mark stands on top again, the flower closes: in tune, ready. While the player takes aim the instrument
tunes itself: petals loosen, clapper lifts, weights creep forwards, light gathers in the nodes of the wave.

SILHOUETTE  dark grip with a scroll like that of a violin, bud of five petals, crossed forks tapering to four leaf points.
MATERIALS   petrol petals with a pale inside, champagne forks, ivory weights and dial, ink-blue grip, light turquoise.

ANIMATIONS (input of Player/ToolRig.cs)
  Bluete_1..5      petals, hinge at the foot        shot   snap open, close again; idle: they breathe; mark: open a little
  Kloeppel         clapper on the rod               shot   flies against the yoke, returns; glow; mark: lifts off its seat
  Zinke_L/R/O/U    tines, pivot in the yoke         drive  ring in counter phase and die away after the last use (0.9 s)
  Gewicht_L/R/O/U  weights, child of their tine     shot   knocked back towards the yoke, glide home to the tuned place; mark: creep forwards
  Stimmring        dial round the neck              shot   turned away with the weights, comes back to the mark; mark: tunes the other way
  Stehwelle        standing wave on the axis        drive  bellies swell sideways, turns faster; idle: slow breathing; mark: swells a little
  Wellenknoten     its five nodes, child of it      mark   light gathers in them, the strike sends it into the bellies
  Welle_1..3       wave rings (hidden at rest)      charge runs ahead and widens, shot = how strong it still is
  Taktperle        pearl in the scroll              charge dark after the use, bright when the next one is ready
  Adern            light channels, grip to flower   shot   flare; idle: slow pulse

Unity space, metres, +Z = working direction, origin = middle of the grip.
"""
import math

from mathutils import Matrix, Vector

import t06_formen as F
import werkzeug_kit as K

NAME = "AlienTool_ResonanceFork"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienResonanceFork"
VIEWS = (("1_vorne-schraeg", 125.0, 30.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 25.0, 32.0))

OLD_SIZE = (0.180, 0.202, 0.645)
SLOTS_MAX = 4
BUDGET = (35000, 8000, 2000)

K.PALETTE.update({
    "gabel_blatt": ((0.13, 0.42, 0.50), K.ALIEN),       # petals outside
    "gabel_innen": ((0.70, 0.94, 0.92), K.ALIEN),       # petals inside, dish
    "gabel_gold": ((0.98, 0.82, 0.58), K.METAL),        # forks, lips
    "gabel_elfen": ((0.95, 0.91, 0.84), K.ALIEN),       # dial, lips
    "gabel_eis": ((0.78, 0.89, 0.95), K.ALIEN),         # tines
    "gabel_tief": ((0.10, 0.22, 0.33), K.ALIEN),        # neck leaves, yoke hubs
    "gabel_griff": ((0.10, 0.12, 0.19), K.JOINT),
    "glow_turquoise_tief": ((0.10, 0.62, 0.66), K.CRYSTAL),
    "glow_turquoise_hell": ((0.72, 1.00, 0.97), K.CRYSTAL),
})
GLOW, DEEP, HOT = "glow_turquoise", "glow_turquoise_tief", "glow_turquoise_hell"
LEAF, INNER, GOLD, IVORY, ICE, NIGHT, DARK = ("gabel_blatt", "gabel_innen", "gabel_gold", "gabel_elfen", "gabel_eis", "gabel_tief",
                                               "gabel_griff")

AY = 0.030                              # the instrument's axis lies this far above the middle of the grip
AXIS = Vector((0, AY, 0))
PETALS = [90 + 72 * i for i in range(5)]
HINGE_R, HINGE_Z = 0.0395, 0.0980
CLAPPER_Z, CLAPPER_TRAVEL = 0.1410, 0.0580
RING_Z = 0.0800
OUT_X, OUT_Z = 0.0750, 0.2725           # pivots of the large tines
IN_Y, IN_Z = 0.0360, 0.3000             # pivots of the small tines (above / below the axis)
W_OUT, W_IN = 0.4300, 0.4050            # tuned places of the weights
KICK_OUT, KICK_IN = 0.1030, 0.0620
CREEP_OUT, CREEP_IN = 0.0180, 0.0180    # armed: forwards, up to where the leaf point begins to swell
WAVE_Z = 0.2790
SEED = 24.0
SCROLL = Vector((0, -0.0867, -0.0697))

# ------------------------------------------------------------------ motion
COOLDOWN = 0.6
PROFILE = {"shot_rise": 0.06, "shot_fall": 0.50, "spin_up": 0.05, "hold": 0.10, "spin_down": 0.90, "mark_rise": 0.35, "mark_fall": 0.06}
HAND = {"scale": 1.0}


def around(deg):
    a = math.radians(deg)
    return Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))


def _rig():
    c, rig = F.channel, []
    for i, deg in enumerate(PETALS):
        rig.append(c(f"Bluete_{i + 1}", "swing", "shot", around(deg)[1], 0, 37, (1.6, 0), (0.5, 0.5), i / 5))
        rig.append(c(f"Bluete_{i + 1}", "swing", "mark", around(deg)[1], 0, 11))
    rig += [c("Kloeppel", "slide", "mark", (0, 0, 1), 0, 0.007),
            c("Kloeppel", "slide", "shot", (0, 0, 1), 0, CLAPPER_TRAVEL),
            c("Kloeppel", "glow", "shot", None, 2.2, 4.4, (0.5, 0), (0.5, 0.5))]
    for name, axis in (("L", (0, 1, 0)), ("R", (0, -1, 0))):
        rig.append(c("Zinke_" + name, "swing", "drive", axis, 0, 0, (0.12, 1.9), (0.5, 11)))
    for name, axis in (("O", (1, 0, 0)), ("U", (-1, 0, 0))):
        rig.append(c("Zinke_" + name, "swing", "drive", axis, 0, 0, (0.12, 2.1), (1.0, 17)))
    for name, kick, creep in (("L", KICK_OUT, CREEP_OUT), ("R", KICK_OUT, CREEP_OUT), ("O", KICK_IN, CREEP_IN), ("U", KICK_IN, CREEP_IN)):
        rig += [c("Gewicht_" + name, "slide", "shot", (0, 0, 1), 0, -kick),
                c("Gewicht_" + name, "slide", "mark", (0, 0, 1), 0, creep)]
    rig += [c("Stimmring", "swing", "shot", (0, 0, 1), 0, 144),
            c("Stimmring", "swing", "mark", (0, 0, 1), 0, -24),
            c("Stehwelle", "spin", "drive", (0, 0, 1), 45, 540),
            c("Stehwelle", "scale", "drive", (1, 1, 0), 1, 1.75, (0.12, 0.22), (1.0, 11)),
            c("Stehwelle", "scale", "mark", (1, 1, 0), 1, 1.25),
            c("Stehwelle", "glow", "drive", None, 2.0, 4.2, (0.4, 0), (1.0, 1.0)),
            c("Wellenknoten", "glow", "mark", None, 2.0, 5.0, (0.4, 0), (1.0, 1.0))]     # one part shows one glow row only, so the nodes are a part
    for i, (far, wide) in enumerate(((0.38, 2.4), (0.62, 3.6), (0.90, 4.8))):
        name = f"Welle_{i + 1}"
        rig += [c(name, "slide", "charge", (0, 0, 1), 0, far),
                c(name, "scale", "charge", (1, 1, 1), 0.35, wide),
                c(name, "scale", "shot", (1, 1, 1), 0, SEED),
                c(name, "glow", "shot", None, 1.0, 4.0)]
    rig += [c("Taktperle", "scale", "charge", (1, 1, 1), 0.45, 1),
            c("Taktperle", "glow", "charge", None, 0.4, 3.0, (0, 0.5), (0.5, 0.5)),
            c("Adern", "glow", "shot", None, 1.7, 4.0, (0.6, 0), (0.5, 0.5))]
    return rig


RIG = _rig()
SEEDS = ("Welle_1", "Welle_2", "Welle_3")

AUDIT_ALLOW = (
    ("motion", "Welle_*", "*", None, 0, "energy ring without mass: starts at the yoke, runs out ahead between and over the tines"),
)
AUDIT_GROUPS = (
    {"name": "Einsatz", "poses": F.poses(RIG, PROFILE, COOLDOWN, (0.01, 0.02, 0.03, 0.04, 0.05, 0.06, 0.07, 0.08, 0.10, 0.12, 0.15, 0.18, 0.22, 0.26,
                                                             0.30, 0.34, 0.40, 0.46, 0.52, 0.60, 0.70, 0.85), SEEDS)},
    {"name": "Bereit und Schlag", "poses": F.poses(RIG, PROFILE, COOLDOWN, (-0.90, -0.80, -0.70, -0.50, -0.25, 0.0, 0.01, 0.02, 0.03, 0.04, 0.05, 0.06, 0.08), SEEDS,
                                                   "armed")},
    {"name": "Bereit gehalten", "poses": F.poses(RIG, PROFILE, COOLDOWN, (0.20, 0.30, 0.40, 0.50, 0.59, 0.61, 0.63, 0.65, 0.70, 0.90, 1.10, 1.21, 1.24, 1.40, 1.60, 1.70,
                                                                          1.80, 1.90, 2.00, 2.20), SEEDS, "held")},
    {"name": "Gewichte und Zinken", "parts": tuple(p + s for s in "LROU" for p in ("Zinke_", "Gewicht_"))},
)

SHOTS = (
    ("bereit", dict(yaw=25.0, pitch=32.0, frame=60, hide=SEEDS)),
    ("nah_bereit", dict(yaw=20.0, pitch=35.0, frame=60, fill=0.40, focus=(0.0, 0.03, 0.10), hide=SEEDS)),
    ("schlag_seite", dict(yaw=90.0, pitch=8.0, frame=62, hide=SEEDS)),
    ("schlag_vorne", dict(yaw=140.0, pitch=22.0, frame=62, hide=SEEDS)),
    ("ausklang", dict(yaw=25.0, pitch=32.0, frame=68, hide=SEEDS)),
    ("unten", dict(yaw=60.0, pitch=-30.0)),
    ("nah_kelch", dict(yaw=20.0, pitch=35.0, fill=0.40, focus=(0.0, 0.03, 0.10))),
    ("nah_kelch_offen", dict(yaw=140.0, pitch=25.0, frame=62, fill=0.42, focus=(0.0, 0.03, 0.15), hide=SEEDS)),
    ("nah_zinken", dict(yaw=65.0, pitch=25.0, fill=0.45, focus=(0.0, 0.03, 0.40))),
)

# ------------------------------------------------------------------ body line: scroll end of the grip -> neck -> flower
GRIP = (0.016, 0.030)
STEM = K.Tube([(0, -0.0700, -0.0840, 0.0140, 0.0140), (0, -0.0560, -0.0655, 0.0172, 0.0178), (0, -0.0340, -0.0400, 0.0205, 0.0215),
               (0, -0.0100, -0.0125, 0.0218, 0.0232), (0, 0.0085, 0.0140, 0.0210, 0.0225), (0, 0.0235, 0.0400, 0.0215, 0.0222),
               (0, 0.0295, 0.0620, 0.0252, 0.0252), (0, AY, 0.0800, 0.0288, 0.0288), (0, AY, 0.0960, 0.0300, 0.0300)])


def u_at(z):
    """Place on the stem that lies at z (the stem runs forward all the way)."""
    lo, hi = 0.0, 1.0
    for _ in range(40):
        m = (lo + hi) / 2
        lo, hi = (m, hi) if STEM.row(m)[2] < z else (lo, m)
    return (lo + hi) / 2


def grip(t, body, veins):
    body.add(STEM.skin(t.pick(22, 11, 6), t.pick(24, 12, 7)), None, DARK)
    # two light channels wind up the grip and come out on top of the neck, between the leaves; a champagne line on each side
    a, b = 0.06, u_at(0.0705)
    for end, turn in ((54, 125), (126, -125)):
        def path(off, u0, u1, k):
            return [(u0 + (u1 - u0) * i / k, end + off - turn * (1 - F.smooth((u0 + (u1 - u0) * i / k - a) / (u_at(0.040) - a))))
                    for i in range(k + 1)]
        veins.add(F.line_on(STEM, path(0, a, b, 10), 0.0034, t.pick(6, 3, 3), t.pick(4, 2, 1), t.pick(0.0002, 0.0004, 0.0012), t.pick(0.7, 0.9, 1.1)), None, GLOW, keep=True)
        if t.lod == 0:
            for off in (-15, 15):
                body.add(F.line_on(STEM, path(off, a + 0.02, u_at(0.022), 8), 0.0022, 5, 4, 0.0002, 0.9), None, GOLD, keep=True)
    # scales down the back of the grip, smaller and smaller, points towards the player
    top = u_at(0.0215)
    for i in range(5 if t.lod == 0 else 0):
        u1 = 0.10 + (top - 0.10) * (i + 1) / 5
        u0 = u1 - (top - 0.10) / 5 * 0.93
        body.add(STEM.plate(u0, u1, 90 - 17 - 2.6 * i, 90 + 17 + 2.6 * i, t.pick(7, 4, 2), t.pick(6, 3, 2), 0.0032, 0.0030,
                            lambda s: max(0.06, math.sin(math.pi / 2 * min(1, s * 1.3)) ** 0.9 * (1 - max(0, s - 0.80) * 1.8))), None, NIGHT, keep=True)
    # five leaves round the neck, points towards the player
    for deg in PETALS:
        body.add(STEM.plate(u_at(0.024 if deg == 90 else 0.028), u_at(0.0715), deg - 30, deg + 30, t.pick(8, 4, 2), t.pick(6, 3, 2), 0.0034, 0.0032,
                            lambda s: max(0.05, math.sin(math.pi / 2 * min(1, s * 1.25)) ** 0.9 * (1 - max(0, s - 0.86) * 1.6))), None, NIGHT, keep=True)
    # fixed mark of the dial: a drop on the top leaf
    m = STEM.matrix(u_at(0.0620), 90, 0.0048)
    body.add(K.geo_ellipsoid(0.0026, 0.0060, 0.0022, t.pick(10, 6, 5), t.pick(6, 4, 2)), m, HOT, keep=t.lod < 2)
    # lip where the scroll grows out of the grip
    c, f = STEM.frame(0.0)[:2]
    body.add(K.geo_torus(0.0128, 0.0032, t.pick(26, 12, 6), t.pick(8, 4, 3)), K.axis_frame(c, f), IVORY, keep=True)


def scroll(t, body, pearl):
    c, f = STEM.frame(0.0)[:2]
    run = -f                                        # the way the line leaves the grip
    n = SCROLL - c
    r0 = n.length
    n = n.normalized()
    rows = [(*(c - run * 0.004), 0.0098, 0.0098)]
    for i in range(12):
        s = i / 11
        a = math.radians(238 * s)
        r = r0 * (1 - 0.42 * s)
        p = SCROLL + (-n * math.cos(a) + run * math.sin(a)) * r
        w = 0.0098 * (1 - 0.62 * s ** 1.2)
        rows.append((*p, w * 1.05, w))
    line = K.Tube(rows, up=(1, 0, 0))
    body.add(line.skin(t.pick(24, 11, 6), t.pick(12, 6, 4)), None, GOLD, keep=True)
    tip = Vector(rows[-1][:3])
    body.add(K.geo_ellipsoid(0.0062, 0.0062, 0.0062, t.pick(12, 7, 5), t.pick(7, 4, 3)), Matrix.Translation(tip), GOLD, keep=t.lod < 2)
    pearl.add(K.geo_ellipsoid(0.0054, 0.0054, 0.0054, t.pick(16, 8, 5), t.pick(9, 5, 3)), Matrix.Translation(SCROLL), HOT, keep=True)


def dial(t, ring):
    """Tuning ring: floats round the neck, one long mark and nine short ones."""
    n = t.pick(40, 18, 10)
    prof = [(0, -0.0036), (0.0012, -0.0048), (0.0046, -0.0040), (0.0062, 0), (0.0046, 0.0040), (0.0012, 0.0048), (0, 0.0036)]
    ring.add(F.collar(0.0342, 0.0342, prof if t.lod < 2 else prof[1::2], n, (0, AY, RING_Z)), None, IVORY, keep=True)
    for i in range(10):
        deg = 90 + 36 * i
        out = around(deg)[0]
        m = K.axis_frame(Vector((0, AY, RING_Z)) + out * 0.0400, out)
        if i == 0 and t.lod < 2:
            ring.add(K.geo_ellipsoid(0.0030, 0.0030, 0.0036, t.pick(12, 7, 4), t.pick(8, 4, 2)), m, HOT, keep=True)
        elif t.lod == 0:
            ring.add(K.geo_ellipsoid(0.0012, 0.0028, 0.0016, 6, 4), m, GOLD, keep=True)


def cup(t, body):
    """Front of the neck: hinge ring with bearings, rippled dish, the rod."""
    n = t.pick(34, 16, 9)
    body.add(K.geo_torus(0.0310, 0.0040, n, t.pick(9, 5, 4)), K.trs((0, AY, 0.0980)), GOLD, keep=True)
    for deg in PETALS:
        k = t.pick(6, 3, 2)
        arc = [AXIS + around(deg + 36 - 13 + 26 * i / k)[0] * 0.0388 + Vector((0, 0, HINGE_Z)) for i in range(k + 1)]
        if t.lod < 2:
            body.add(F.cord(arc, lambda s: 0.0048 * (0.55 + 0.45 * math.sin(math.pi * s)), t.pick(7, 5, 4), ends=0.6), None, GOLD, keep=True)
    prof = [(0.0, 0.1000), (0.0070, 0.1002), (0.0092, 0.1016), (0.0125, 0.1004), (0.0160, 0.1020), (0.0195, 0.1004), (0.0230, 0.1018), (0.0278, 0.1002)]
    if t.lod == 0:
        prof = K.catmull(prof, 2)
        prof[0] = (0.0, prof[0][1])
    if t.lod == 2:
        prof = [prof[0], (0.0240, 0.1002)]
    body.add(K.geo_lathe_z([(0.0, 0.0940)] + [(prof[-1][0], 0.0940)] + list(reversed(prof)), n), K.trs(AXIS), INNER, keep=True)
    if t.lod < 2:
        for r in (0.0125, 0.0195):
            body.add(K.geo_torus(r, 0.0011, n, 4), K.trs((0, AY, 0.1006)), GLOW, keep=True)
    body.add(K.geo_cyl_z(0.0050, 0.0960, 0.2560, t.pick(18, 10, 5)), K.trs(AXIS), GOLD, keep=True)


PETAL = [(HINGE_R, 0.0995), (0.0472, 0.1130), (0.0560, 0.1400), (0.0520, 0.1690), (0.0385, 0.1950), (0.0235, 0.2125)]
PROF = K.catmull(PETAL, 8)


def petal_at(s, q, deg, lift=0.0):
    """Point of a petal: s = 0 foot .. 1 tip, q = -1..1 across; the middle rises into a soft keel."""
    x = min(max(s, 0.0), 1.0) * (len(PROF) - 1)
    i = min(int(x), len(PROF) - 2)
    r, z = (a + (b - a) * (x - i) for a, b in zip(PROF[i], PROF[i + 1]))
    half = 32.5 * F.keyed(((0, 0.36), (0.38, 0.97), (0.55, 1.0), (1, 0.86)), s) * max(0.09, (1 - max(0.0, (s - 0.55) / 0.45) ** 2.6)) ** 0.55
    keel = 0.0026 * (1 - abs(q)) ** 2 * math.sin(math.pi * min(1, s * 0.92 + 0.04))
    return AXIS + around(deg + half * q)[0] * (r + keel + lift) + Vector((0, 0, z))


def petal_normal(s, q, deg):
    e = 0.01
    a = petal_at(min(1, s + e), q, deg) - petal_at(max(0, s - e), q, deg)
    b = petal_at(s, min(1, q + 0.05), deg) - petal_at(s, max(-1, q - 0.05), deg)
    n = a.cross(b).normalized()
    return n if n.dot(around(deg)[0]) > 0 else -n


def petal(t, part, deg):
    nu, nv = t.pick(18, 7, 4), t.pick(10, 4, 2)

    def ease(u):                                    # rows closer together towards the round tip
        return 1 - (1 - u) ** 1.7

    def fn(u, v):
        s, q = 0.985 * ease(u), 2 * v - 1       # the lip runs round the tip a little further out
        return petal_at(s, q, deg), petal_normal(s, q, deg)
    F.two_sided(part, K.geo_plate(fn, nu, nv, lambda u, v: 0.0034 - 0.0010 * abs(2 * v - 1)), nu * nv, LEAF, INNER)
    # lip round the edge, foot to foot
    if t.lod < 2:
        k = nu
        edge = [petal_at(ease(i / k), -1, deg) for i in range(k + 1)] + [petal_at(ease(i / k), 1, deg) for i in reversed(range(k + 1))]
        ways = [petal_normal(ease(i / k), -1, deg) for i in range(k + 1)] + [petal_normal(ease(i / k), 1, deg) for i in reversed(range(k + 1))]
        part.add(F.cord(edge, t.pick(0.00135, 0.0015, 0.0015), t.pick(4, 3, 3), out=lambda i: ways[i], ends=1.0), None, GOLD, keep=True)
    # veins: one along the keel outside, a fan of three inside
    m, sides = t.pick(12, 6, 3), t.pick(5, 4, 3)
    if t.lod < 2:
        s_of = [0.07 + 0.85 * i / m for i in range(m + 1)]
        part.add(F.cord([petal_at(s, 0, deg) + petal_normal(s, 0, deg) * 0.0019 for s in s_of], lambda s: 0.0019 * max(0.6, math.sin(math.pi * (0.06 + 0.88 * s)) ** 0.6),
                        sides, 0.75, lambda i: petal_normal(s_of[i], 0, deg), ends=0.8), None, GLOW, keep=True)
        for q1 in (-0.62, 0, 0.62) if t.lod == 0 else ():
            rows = [(0.12 + (0.66 if q1 else 0.76) * i / m, q1 * F.smooth(i / m * 1.15)) for i in range(m + 1)]
            pts = [petal_at(s, q, deg) - petal_normal(s, q, deg) * (0.0019 - 0.0005 * abs(q)) for s, q in rows]
            if q1:                                  # the side veins start beside the middle one
                pts, rows = pts[t.pick(4, 2, 1):], rows[t.pick(4, 2, 1):]
            part.add(F.cord(pts, lambda s: 0.0015 * max(0.6, math.sin(math.pi * (0.06 + 0.88 * s)) ** 0.6), t.pick(5, 4, 3), 0.8,
                            lambda i, rows=rows: petal_normal(*rows[i], deg), ends=0.8), None, GLOW, keep=True)
    # foot: a roll that turns in the bearings of the hinge ring
    out, along = around(deg)
    c = AXIS + out * HINGE_R + Vector((0, 0, HINGE_Z))
    k = t.pick(5, 3, 2)
    part.add(F.cord([c + along * (0.0116 * (2 * i / k - 1)) for i in range(k + 1)], lambda s: t.pick(0.0039, 0.0044, 0.0042) * (0.72 + 0.28 * math.sin(math.pi * s)),
                    t.pick(8, 5, 4), ends=0.7), None, GOLD, keep=True)


def clapper(t, part):
    """Ring pearl on the rod: pure light."""
    n = t.pick(26, 14, 7)
    loop = [(0.0076, -0.0135), (0.0108, -0.0142), (0.0150, -0.0070), (0.0166, 0.0010), (0.0140, 0.0085), (0.0100, 0.0128), (0.0076, 0.0120)]
    if t.lod == 0:
        loop = K.catmull(loop, 2)
    if t.lod:
        loop = loop[0::2]
    m = K.trs((0, AY, CLAPPER_Z))
    part.add(K.geo_lathe_z(loop, n, closed=True), m, GLOW, keep=True)
    if t.lod < 2:
        for z, r in ((-0.0080, 0.0146), (0.0005, 0.0166), (0.0085, 0.0140))[t.pick(0, 1, 0):t.pick(3, 2, 0)]:
            part.add(K.geo_torus(r, 0.0015, n, 4), m @ K.trs((0, 0, z)), DEEP if z else HOT, keep=True)


# ------------------------------------------------------------------ the two forks
YOKE_OUT = K.Tube([(-OUT_X, AY, 0.2630, 0.0058, 0.0088), (-0.0738, AY, 0.2500, 0.0066, 0.0096), (-0.0610, AY, 0.2325, 0.0072, 0.0092),
                   (-0.0330, AY, 0.2255, 0.0066, 0.0078), (0, AY, 0.2250, 0.0066, 0.0078), (0.0330, AY, 0.2255, 0.0066, 0.0078),
                   (0.0610, AY, 0.2325, 0.0072, 0.0092), (0.0738, AY, 0.2500, 0.0066, 0.0096), (OUT_X, AY, 0.2630, 0.0058, 0.0088)])
YOKE_IN = K.Tube([(0, AY - IN_Y, 0.2905, 0.0044, 0.0066), (0, AY - 0.0350, 0.2790, 0.0050, 0.0072), (0, AY - 0.0260, 0.2610, 0.0052, 0.0068),
                  (0, AY, 0.2530, 0.0050, 0.0060), (0, AY + 0.0260, 0.2610, 0.0052, 0.0068), (0, AY + 0.0350, 0.2790, 0.0050, 0.0072),
                  (0, AY + IN_Y, 0.2905, 0.0044, 0.0066)], up=(1, 0, 0))


def yokes(t, body):
    n = t.pick(17, 8, 5)

    def hub(prof):
        prof = K.catmull(prof, t.pick(3, 1, 1))
        body.add(K.geo_lathe_z([(0, prof[0][1])] + prof + [(0, prof[-1][1])], n), K.trs(AXIS), NIGHT, keep=True)
    hub([(0.0090, 0.2166), (0.0128, 0.2200), (0.0136, 0.2250), (0.0112, 0.2310), (0.0078, 0.2345)])
    hub([(0.0072, 0.2450), (0.0100, 0.2482), (0.0104, 0.2530), (0.0086, 0.2580), (0.0052, 0.2612)])
    body.add(YOKE_OUT.skin(t.pick(28, 12, 8), t.pick(12, 7, 5)), None, LEAF, keep=True)
    body.add(YOKE_IN.skin(t.pick(22, 10, 6), t.pick(10, 6, 4)), None, GOLD, keep=True)
    # sockets: a lip and a lens of light the tine floats in front of
    prof = [(0.0022 * math.cos(a), 0.0026 * math.sin(a)) for a in (F.TAU * i / t.pick(6, 4, 4) for i in range(t.pick(6, 4, 4)))]
    for s in (-1, 1):
        k = t.pick(18, 9, 6)
        if t.lod == 2:
            break
        body.add(F.collar(0.0058, 0.0088, prof, k, (s * OUT_X, AY, 0.2630)), None, GOLD, keep=t.lod < 2)
        body.add(F.collar(0.0066, 0.0044, prof, k, (0, AY + s * IN_Y, 0.2905)), None, GOLD, keep=t.lod < 2)
        if t.lod == 0:
            body.add(K.geo_ellipsoid(0.0042, 0.0068, 0.0034, t.pick(12, 7, 6), t.pick(6, 4, 3)), K.trs((s * OUT_X, AY, 0.2630)), HOT, keep=True)
            body.add(K.geo_ellipsoid(0.0048, 0.0030, 0.0030, t.pick(12, 7, 6), t.pick(6, 4, 3)), K.trs((0, AY + s * IN_Y, 0.2905)), HOT, keep=True)


TINE_OUT = [(0.2700, 0.0750, 0.0026, 0.0044), (0.2724, 0.0750, 0.0060, 0.0098), (0.2800, 0.0750, 0.0072, 0.0126), (0.2940, 0.0750, 0.0062, 0.0120),
            (0.3080, 0.0750, 0.0051, 0.0106), (0.3600, 0.0750, 0.0049, 0.0104), (0.4200, 0.0750, 0.0049, 0.0104), (0.4600, 0.0750, 0.0049, 0.0104),
            (0.4720, 0.0750, 0.0054, 0.0124), (0.4860, 0.0745, 0.0058, 0.0156), (0.5060, 0.0732, 0.0050, 0.0134), (0.5290, 0.0712, 0.0031, 0.0068),
            (0.5450, 0.0693, 0.0008, 0.0014)]
TINE_IN = [(0.2965, 0.0360, 0.0026, 0.0018), (0.2985, 0.0360, 0.0070, 0.0046), (0.3050, 0.0360, 0.0084, 0.0054), (0.3150, 0.0360, 0.0070, 0.0044),
           (0.3260, 0.0360, 0.0058, 0.0036), (0.3600, 0.0360, 0.0056, 0.0035), (0.4000, 0.0360, 0.0056, 0.0035), (0.4290, 0.0360, 0.0056, 0.0035),
           (0.4400, 0.0358, 0.0066, 0.0040), (0.4520, 0.0350, 0.0074, 0.0042), (0.4660, 0.0336, 0.0052, 0.0032), (0.4760, 0.0322, 0.0008, 0.0006)]


def tine(t, part, way, big):
    """way = unit vector from the axis to the tine. The light runs along the inner side, short marks along the outer one."""
    rows = TINE_OUT if big else TINE_IN
    if t.lod == 2:
        rows = [rows[i] for i in (0, 2, 4, 7, 9, -1)]
    side = Vector((abs(way.y), abs(way.x), 0))
    n, body = t.pick(16, 8, 5), []
    for z, d, a, b in (K.catmull(rows, t.pick(2, 1, 1))):
        near, wide = (a, b) if big else (b, a)      # half thickness towards the axis / across
        near, wide = max(near, 4e-4), max(wide, 4e-4)
        body.append([AXIS + way * (d + x) + side * y + Vector((0, 0, z)) for x, y in F.oval(near, wide, n, 1.75)])
    part.add(K.geo_loft(body), None, ICE, keep=True)
    line = K.catmull(TINE_OUT if big else TINE_IN, 4)

    def surface(z, sign):
        i = next((k for k in range(len(line) - 2) if line[k + 1][0] >= z), len(line) - 2)
        f = min(1, max(0, (z - line[i][0]) / (line[i + 1][0] - line[i][0])))
        _, d, a, b = (p + (q - p) * f for p, q in zip(line[i], line[i + 1]))
        return AXIS + way * (d + sign * (a if big else b)) + Vector((0, 0, z))
    z0, z1 = (0.2840, 0.5260) if big else (0.3080, 0.4620)
    m = t.pick(20, 9, 4)
    part.add(F.cord([surface(z0 + (z1 - z0) * i / m, -1) for i in range(m + 1)], lambda s: (0.0024 if big else 0.0018) * max(0.62, math.sin(math.pi * (0.05 + 0.9 * s)) ** 0.45),
                    t.pick(5, 4, 3), 0.62 if big else 0.85, lambda i: way, ends=0.8), None, GLOW, keep=True)
    if big and t.lod < 2:                           # a drop of light on the outside of the leaf point
        m = t.pick(8, 4, 1)
        part.add(F.cord([surface(0.4760 + 0.0480 * i / m, 1) for i in range(m + 1)], lambda s: 0.0022 * max(0.6, math.sin(math.pi * (0.08 + 0.84 * s)) ** 0.6),
                        t.pick(5, 4, 3), 0.7, lambda i: way, ends=0.8), None, GLOW, keep=True)
    if t.lod == 0:
        first, count, step = (0.3200, 13, 0.0110) if big else (0.3340, 9, 0.0100)
        for i in range(count):
            p = surface(first + step * i, 1)
            wide = (0.0036 if i % 3 == 0 else 0.0022) * (1 if big else 0.8)
            part.add(F.cord([p + side * (wide * (j - 1)) + way * 0.0001 for j in range(3)], 0.0011, 4, 0.9, lambda i: way, ends=0.8), None, NIGHT, keep=True)


def weight(t, part, way, big):
    """Sliding weight: two ivory shells with a band of light between them, 2 mm of air to the tine."""
    a, b = (0.0070, 0.0123) if big else (0.0056, 0.0078)        # inner half axes: towards the axis, across
    hx, hy = (a, b) if abs(way.x) > 0.5 else (b, a)
    d, half = (0.0078, 0.0140) if big else (0.0058, 0.0105)
    at = AXIS + way * (OUT_X if big else IN_Y) + Vector((0, 0, W_OUT if big else W_IN))
    n = t.pick(24, 10, 6)
    for s in (-1, 1):
        prof = [(0.0, 0.0020), (d * 0.86, 0.0020), (d, 0.0036), (d * 0.90, half * 0.60), (d * 0.50, half), (0.0, half * 0.93)]
        if t.lod == 1:
            prof = [prof[i] for i in (0, 2, 4)]
        if t.lod == 2:
            continue
        part.add(F.collar(hx, hy, [(x, s * z) for x, z in prof], n, at), None, NIGHT if big else GOLD, keep=True)
        if t.lod == 0 and big:                      # champagne lip in front and behind
            part.add(F.collar(hx + d * 0.50, hy + d * 0.50, [(0.0014 * math.cos(q), 0.0014 * math.sin(q)) for q in (F.TAU * i / 5 for i in range(5))], n,
                              at + Vector((0, 0, s * half))), None, GOLD, keep=True)
    if t.lod == 2:
        part.add(F.collar(hx, hy, [(0.0, -half), (d, 0.0), (0.0, half)], n, at), None, NIGHT if big else GOLD, keep=True)
    else:
        part.add(F.collar(hx + d * 0.22, hy + d * 0.22, [(0, -0.0030), (d * 0.50, -0.0030), (d * 0.50, 0.0030), (0, 0.0030)], n, at), None, GLOW, keep=True)


def standing_wave(t, part, nodes):
    """Four bellies of a standing wave between five nodes: four thin lines each, every line ends in the pearl of a node."""
    z0, z1, wide = 0.2835, 0.4550, 0.0088
    step = (z1 - z0) / 4
    if t.lod == 2:
        part.add(K.geo_lathe_z([(0, z0)] + [p for i in range(4) for p in ((wide * 0.8, z0 + step * (i + 0.5)), (0.0012, z0 + step * (i + 1)))][:-1] + [(0, z1)], 4),
                 K.trs(AXIS), GLOW, keep=True)
        return
    k = t.pick(8, 4, 3)
    for i in range(5):
        nodes.add(K.geo_ellipsoid(0.0040, 0.0040, 0.0048, t.pick(9, 6, 5), t.pick(5, 4, 3)), K.trs((0, AY, z0 + step * i)), HOT, keep=True)
    for i in range(4):
        for q in range(4):
            way = around(90 * q)[0]
            pts = [AXIS + way * (0.0018 + wide * math.sin(math.pi * j / k)) + Vector((0, 0, z0 + step * i + 0.0012 + (step - 0.0024) * j / k)) for j in range(k + 1)]
            part.add(F.cord(pts, 0.00085, t.pick(4, 3, 3), ends=1.0), None, GLOW, keep=True)


def wave(t, part, i):
    """Wave ring at 1/SEED of its size; the rig blows it up and hides it at rest."""
    R, r = 0.070 / SEED, (0.0024 - 0.0003 * i) / SEED
    n = t.pick(36, 14, 6)
    pts = [part.pivot + around(360 * k / n)[0] * R for k in range(n)]
    part.add(F.cord(pts, r, 3, closed=True, out=lambda i: (0, 0, 1)), None, GLOW, keep=True)


def shape(t):
    body = t.part("Gehaeuse")
    veins = t.part("Adern", (0, 0, 0))
    grip(t, body, veins)
    scroll(t, body, t.part("Taktperle", tuple(SCROLL)))
    cup(t, body)
    yokes(t, body)
    dial(t, t.part("Stimmring", (0, AY, RING_Z)))
    for i, deg in enumerate(PETALS):
        petal(t, t.part(f"Bluete_{i + 1}", tuple(AXIS + around(deg)[0] * HINGE_R + Vector((0, 0, HINGE_Z)))), deg)
    clapper(t, t.part("Kloeppel", (0, AY, CLAPPER_Z)))
    for name, way, big in (("L", Vector((-1, 0, 0)), True), ("R", Vector((1, 0, 0)), True), ("O", Vector((0, 1, 0)), False), ("U", Vector((0, -1, 0)), False)):
        d, z, w = (OUT_X, OUT_Z, W_OUT) if big else (IN_Y, IN_Z, W_IN)
        arm = t.part("Zinke_" + name, tuple(AXIS + way * d + Vector((0, 0, z))))
        tine(t, arm, way, big)
        weight(t, t.part("Gewicht_" + name, tuple(AXIS + way * d + Vector((0, 0, w))), parent=arm), way, big)
    whole = t.part("Stehwelle", (0, AY, 0.2835))
    standing_wave(t, whole, t.part("Wellenknoten", (0, AY, 0.2835), parent=whole))
    for i in range(3):
        part = t.part(f"Welle_{i + 1}", (0, AY, 0.2650 + 0.0020 * i))
        part.pivot = Vector(part.pivot)
        wave(t, part, i)


def build():
    t = K.Tool(NAME, CATEGORY, "Resonanzgabel v5 'Die Glocke im Kelch': zwei gekreuzte Stimmgabeln auf einem Stab, Kloeppel in der Bluete, "
                               "gleitende Stimmgewichte, Stimmring, stehende Welle, drei Wellenringe; Pivot = Griff, +Z.")
    t.build_levels(shape, BUDGET)
    F.animate(t, RIG, PROFILE, COOLDOWN, 48, 60, 96, SEEDS, "Resonanzgabel")
    return t
