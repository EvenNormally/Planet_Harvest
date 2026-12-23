"""07 Plasma-Peitsche (AlienTool_PlasmaLash) v5: "Die Farnspirale". New design, not bound to the art bible.

IDEA  The whip is a spine that sleeps rolled up like the tip of a fern. Fourteen vertebrae lie coiled between two reels on top
of the tool. A use unrolls them forwards between two guide horns; while they fly out the vertebrae part from each other and
bare the plasma thread that runs through all of them. The reservoir over the hand, right in front of the player's eyes, gives
its light into the thread and fills again while the spine rolls itself up: tip first, foot last. What you see is what is left.
While the player takes aim the coil loosens: it opens a little, the horns part, the reels give thread, the reservoir glows up.

SILHOUETTE  a snail on the bow of a ship: upright grip, coil on top, two horns sweeping forwards and up.
MATERIALS   porcelain vertebrae turning orchid towards the sting, plum body, copper-rose reels and lips, light magenta.

ANIMATIONS (input of Player/ToolRig.cs)
  Wirbel_01..14   vertebrae, each hangs on the one before; the foot opens with drive (fast out, late home), the tip with shot
                  (later out, first home), in between both share: unrolls and rolls up like a frond. Slide: they part and
                  show the thread. A ripple runs through them, the sting flicks at the end; idle: the coil breathes; mark: it loosens
  Haspel_L/R      reels beside the coil          drive  turn with the unrolling thread and back again; mark: give a little
  Schiene_L/R     guide horns                    shot   spread and let the thread out, close again; mark: part slightly
  Fuellung        light in the reservoir         drive  shrinks towards the thread, fills again; mark: glows up, the
                                                        strike takes the light into the thread
  Pressring       ring that rides on its end     drive  slides along with it
  Bannring_1..3   containment rings (hidden)     charge run along the thread and off its end, shot = how strong they are
  Adern           light channels, grip to throat shot   flare; idle: slow pulse

Unity space, metres, +Z = working direction, origin = middle of the grip. The coil unrolls in the plane x = 0: nothing leaves
that plane, nothing comes back behind the reservoir.
"""
import math

from mathutils import Matrix, Vector

import t06_formen as F
import werkzeug_kit as K

NAME = "AlienTool_PlasmaLash"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienPlasmaLash"
VIEWS = (("1_vorne-schraeg", 128.0, 22.0), ("2_seite", 90.0, 5.0), ("3_hinten-oben", 35.0, 35.0))

OLD_SIZE = (0.067, 0.255, 0.371)
SLOTS_MAX = 4
BUDGET = (35000, 8000, 2000)

K.PALETTE.update({
    "peitsche_bein": ((0.95, 0.91, 0.94), K.ALIEN),         # porcelain
    "peitsche_rosig": ((0.93, 0.78, 0.89), K.ALIEN),
    "peitsche_orchidee": ((0.80, 0.52, 0.80), K.ALIEN),
    "peitsche_pflaume": ((0.27, 0.12, 0.36), K.ALIEN),      # body
    "peitsche_kupfer": ((0.97, 0.66, 0.60), K.METAL),       # reels, lips
    "peitsche_griff": ((0.14, 0.08, 0.18), K.JOINT),
    "glow_magenta_tief": ((0.72, 0.10, 0.58), K.CRYSTAL),
    "glow_magenta_hell": ((1.00, 0.70, 0.93), K.CRYSTAL),
})
GLOW, DEEP, HOT = "glow_magenta", "glow_magenta_tief", "glow_magenta_hell"
BONE, ROSE, ORCHID, PLUM, COPPER, DARK = ("peitsche_bein", "peitsche_rosig", "peitsche_orchidee", "peitsche_pflaume", "peitsche_kupfer",
                                         "peitsche_griff")

# ------------------------------------------------------------------ the coil: curvature grows towards the tip, so the thread
# never crosses itself, neither rolled up nor on the way out
LINKS = 14
FOOT = Vector((0, 0.0660, 0.1180))


def _coil():
    lengths = [0.0285 - 0.0145 * i / (LINKS - 1) for i in range(LINKS)]
    bends = [4.0] + [27.0 + 20.0 * (i - 1) / (LINKS - 2) for i in range(1, LINKS)]
    joints, ways, turn = [FOOT], [], 0.0
    for l, b in zip(lengths, bends):
        turn += math.radians(b)
        ways.append(Vector((0, math.sin(turn), math.cos(turn))))
        joints.append(joints[-1] + ways[-1] * l)
    return lengths, bends, joints, ways


LENGTH, BEND, JOINT, WAY = _coil()
_ROUND = [(JOINT[i] + JOINT[i + 1]) / 2 for i in range(9)]
HUB = Vector((0, (min(p.y for p in _ROUND) + max(p.y for p in _ROUND)) / 2, (min(p.z for p in _ROUND) + max(p.z for p in _ROUND)) / 2))   # middle of the coil
PART_LEAST, PART_MOST = 0.09, 0.36              # how far the vertebrae part: share of the length, tip .. foot


def parting(i):
    """Metres joint i slides out of the vertebra before it."""
    return 0.0 if i == 0 else LENGTH[i - 1] * (PART_MOST + (PART_LEAST - PART_MOST) * i / (LINKS - 1))


# reservoir: parallel to Z, the rig can only stretch along an axis of the model
TANK_Y, TANK_0, TANK_1 = 0.0925, 0.0050, 0.0700
EMPTY = 0.14
REEL_X = 0.0178
HORN_PIVOT = Vector((0.0195, 0.0560, 0.0960))

# ------------------------------------------------------------------ motion
COOLDOWN = 1.0
SUSTAIN = 1.0                                   # the sweep: the game holds the hit pose for this long (ToolRig.Sustain)
LOOSE = 0.12                                    # share of every bend that opens while aiming
PROFILE = {"shot_rise": 0.13, "shot_fall": 0.55, "spin_up": 0.08, "hold": 0.30, "spin_down": 0.50, "mark_rise": 0.45, "mark_fall": 0.13}
HAND = {"scale": 1.15}
SEED = 24.0


def _rig():
    c, rig = F.channel, []
    for i in range(LINKS):
        name, s = f"Wirbel_{i + 1:02d}", i / (LINKS - 1)
        tip = F.smooth(s * 1.1 - 0.05)                  # share of the bend that follows shot, the rest follows drive
        if i:
            rig += [c(name, "slide", "shot", WAY[i - 1], 0, round(parting(i), 5)),
                    c(name, "slide", "mark", WAY[i - 1], 0, round(parting(i) * 0.22, 5))]
        flick = 1.0 + 1.2 * s + (7.0 * (s - 0.8) / 0.2 if s > 0.8 else 0.0)
        rig.append(c(name, "swing", "shot", (1, 0, 0), 0, round(BEND[i] * tip, 3), (0.45, round(flick, 2)), (0.5, 8.0), -0.09 * i))
        if tip < 0.999:
            rig.append(c(name, "swing", "drive", (1, 0, 0), 0, round(BEND[i] * (1 - tip), 3)))
        rig.append(c(name, "swing", "mark", (1, 0, 0), 0, round(BEND[i] * LOOSE, 3)))
    rig += [c("Haspel_L", "swing", "drive", (1, 0, 0), 0, 480), c("Haspel_R", "swing", "drive", (1, 0, 0), 0, 480),
            c("Haspel_L", "swing", "mark", (1, 0, 0), 0, 40), c("Haspel_R", "swing", "mark", (1, 0, 0), 0, 40),
            c("Schiene_L", "swing", "shot", (0, -1, 0), 0, 6.5, (0.35, 0), (0.5, 0.5)),
            c("Schiene_R", "swing", "shot", (0, 1, 0), 0, 6.5, (0.35, 0), (0.5, 0.5)),
            c("Schiene_L", "swing", "mark", (0, -1, 0), 0, 2.5), c("Schiene_R", "swing", "mark", (0, 1, 0), 0, 2.5),
            c("Fuellung", "scale", "drive", (0, 0, 1), 1, EMPTY),
            c("Fuellung", "glow", "mark", None, 2.6, 4.8, (0.5, 0), (0.5, 0.5)),
            c("Pressring", "slide", "drive", (0, 0, 1), 0, round((TANK_1 - TANK_0 - 0.003) * (1 - EMPTY), 5))]
    for i, far in enumerate((0.85, 1.20, 1.65)):
        name = f"Bannring_{i + 1}"
        rig += [c(name, "slide", "charge", (0, 0, 1), 0, far),
                c(name, "scale", "shot", (1, 1, 1), 0, SEED),
                c(name, "glow", "shot", None, 1.0, 4.0)]
    rig.append(c("Adern", "glow", "shot", None, 1.7, 4.0, (0.6, 0), (0.5, 0.5)))
    return rig


RIG = _rig()
SEEDS = ("Bannring_1", "Bannring_2", "Bannring_3")

AUDIT_ALLOW = (
    ("motion", "Wirbel_*", "*", None, 0, "no joint moves alone, all follow the same use: the real poses are checked in the group 'Peitschen'"),
)
AUDIT_GROUPS = (
    {"name": "Peitschen", "poses": F.poses(RIG, PROFILE, COOLDOWN, (0.01, 0.02, 0.03, 0.04, 0.05, 0.06, 0.07, 0.08, 0.09, 0.10, 0.12, 0.14, 0.17, 0.20,
                                                                  0.24, 0.28, 0.32, 0.36, 0.40, 0.44, 0.48, 0.52, 0.56, 0.60, 0.64, 0.68, 0.72, 0.76, 0.80,
                                                                  0.85, 0.90, 1.00, 1.05, 1.10, 1.15, 1.20, 1.25, 1.30, 1.35, 1.40, 1.45, 1.50, 1.60, 1.70), SEEDS,
                                           sustain=SUSTAIN)},
    {"name": "Bereit und Schlag", "poses": F.poses(RIG, PROFILE, COOLDOWN, (-0.90, -0.80, -0.70, -0.60, -0.45, -0.25, 0.0, 0.01, 0.02, 0.03, 0.04, 0.05, 0.06, 0.07, 0.08,
                                                                            0.10, 0.12, 0.14), SEEDS, "armed", SUSTAIN)},
    {"name": "Bereit gehalten", "poses": F.poses(RIG, PROFILE, COOLDOWN, (0.98, 1.02, 1.08, 2.02, 2.90, 3.00, 3.05, 3.10, 3.15, 3.20, 3.25, 3.30, 3.35, 3.40, 3.45, 3.50, 3.55,
                                                                          3.60, 3.70, 3.90), SEEDS, "held", SUSTAIN)},
    {"name": "Vorrat", "parts": ("Fuellung", "Pressring")},
)

SHOTS = (
    ("bereit", dict(yaw=60.0, pitch=15.0, frame=60, hide=SEEDS)),
    ("nah_bereit", dict(yaw=65.0, pitch=15.0, frame=60, fill=0.50, focus=(0.0, 0.10, 0.13), hide=SEEDS)),
    ("peitschen_seite", dict(yaw=90.0, pitch=6.0, frame=64, hide=SEEDS, fill=1.25)),
    ("peitschen_vorne", dict(yaw=130.0, pitch=20.0, frame=64, hide=SEEDS, fill=1.25)),
    ("ausrollen", dict(yaw=60.0, pitch=15.0, frame=61, hide=SEEDS, fill=1.1)),
    ("einrollen", dict(yaw=60.0, pitch=15.0, frame=93, hide=SEEDS, fill=1.1)),
    ("nah_spirale", dict(yaw=65.0, pitch=15.0, fill=0.50, focus=(0.0, 0.10, 0.13))),
    ("nah_vorrat", dict(yaw=25.0, pitch=38.0, fill=0.50, focus=(0.0, 0.07, 0.05))),
    ("unten", dict(yaw=60.0, pitch=-30.0)),
)

# ------------------------------------------------------------------ body line: end of the grip -> hand -> throat
GRIP = (0.015, 0.030)
SPINE = K.Tube([(0, -0.0720, -0.0385, 0.0150, 0.0165), (0, -0.0540, -0.0295, 0.0185, 0.0212), (0, -0.0280, -0.0155, 0.0200, 0.0228),
                (0, 0.0000, -0.0010, 0.0192, 0.0216), (0, 0.0240, 0.0110, 0.0196, 0.0212), (0, 0.0430, 0.0290, 0.0205, 0.0220),
                (0, 0.0535, 0.0540, 0.0200, 0.0200), (0, 0.0600, 0.0800, 0.0176, 0.0168), (0, 0.0645, 0.1020, 0.0140, 0.0136)])


def grip(t, body, veins):
    body.add(SPINE.skin(t.pick(28, 13, 7), t.pick(26, 13, 7)), None, DARK)
    # the back of the grip carries the same bones as the whip, growing towards the thumb
    first, last = 0.05, 0.490
    count = t.pick(6, 6, 3)
    for i in range(count):
        a = first + (last - first) * i / count
        b = a + (last - first) / count * 0.90
        half = 30 + 12 * i / count
        body.add(SPINE.plate(a, b, 90 - half, 90 + half, t.pick(6, 3, 1), t.pick(8, 4, 2), 0.0036, 0.0032,
                            lambda s: 0.72 + 0.28 * math.sin(math.pi * (0.15 + 0.7 * s))), None, BONE, keep=True)
    # finger side: soft ridges
    if t.lod == 0:
        for i in range(5):
            u = 0.10 + 0.075 * i
            body.add(F.line_on(SPINE, [(u + 0.012 * abs(k / 3 - 1), 270 - 48 + 32 * k) for k in range(4)], 0.0040, 5, 3, 0.0, 0.7), None, PLUM, keep=True)
    # cloak of the neck: two plum flanks and a belly shell
    for a0, a1, u0 in ((-34, 34, 0.50), (146, 214, 0.50), (226, 314, 0.56)):
        body.add(SPINE.plate(u0, 0.955, a0, a1, t.pick(12, 6, 3), t.pick(6, 3, 2), 0.0036, 0.0032,
                             lambda s: max(0.06, math.sin(math.pi / 2 * min(1, s * 1.5)) ** 0.8)), None, PLUM, keep=True)
    # light channels between back and flanks, from the end ring to the throat
    for d in (1, -1):
        rows = [(0.035, 90 - d * 62), (0.25, 90 - d * 64), (0.45, 90 - d * 62), (0.62, 90 - d * 46), (0.80, 90 - d * 44), (0.965, 90 - d * 44)]
        veins.add(F.line_on(SPINE, rows, 0.0036, t.pick(6, 3, 3), t.pick(6, 3, 1), t.pick(0.0002, 0.0005, 0.0014), t.pick(0.7, 0.9, 1.1)), None, GLOW, keep=True)
    # end of the grip: copper lip, porcelain bud, ring of light
    c, f = SPINE.frame(0.0)[:2]
    m = K.axis_frame(c, -f)
    body.add(K.geo_torus(0.0150, 0.0034, t.pick(28, 14, 7), t.pick(8, 4, 3)), m, COPPER, keep=True)
    prof = [(0.0118, -0.0020), (0.0128, 0.0035), (0.0108, 0.0085), (0.0062, 0.0118)]
    if t.lod == 0:
        prof = K.catmull(prof, 2)
    body.add(K.geo_lathe_z([(0, -0.0020)] + prof + [(0, prof[-1][1] + 0.0008)], t.pick(24, 12, 6)), m, BONE, keep=True)
    # throat: copper lip and the lens the thread comes out of
    c, f = SPINE.frame(1.0)[:2]
    m = K.axis_frame(c, f)
    body.add(K.geo_torus(0.0132, 0.0036, t.pick(30, 15, 8), t.pick(8, 5, 3)), m, COPPER, keep=True)
    body.add(K.geo_ellipsoid(0.0104, 0.0104, 0.0056, t.pick(20, 10, 6), t.pick(8, 4, 3)), m, HOT, keep=True)


def tank(t, body, fill, ring):
    """Reservoir: two copper caps, three ribs, a thin rod; the light on the rod is a part of its own."""
    n = t.pick(28, 13, 7)
    for z, s in ((TANK_0, -1), (TANK_1, 1)):
        prof = [(0.0146, 0.0), (0.0166, 0.0024), (0.0150, 0.0058), (0.0080, 0.0088)]
        if t.lod == 0:
            prof = K.catmull(prof, 2)
        if t.lod == 2:
            prof = prof[1::2]
        body.add(K.geo_lathe_z([(0, prof[0][1])] + prof + [(0, prof[-1][1] + 0.0008)], n), K.axis_frame((0, TANK_Y, z), (0, 0, s)), COPPER, keep=True)
    for deg in (28, 90, 152):
        k = t.pick(12, 6, 2)
        way = Vector((math.cos(math.radians(deg)), math.sin(math.radians(deg)), 0))
        pts = [Vector((0, TANK_Y, TANK_0 - 0.0025 + (TANK_1 - TANK_0 + 0.005) * i / k)) + way * (0.0152 + 0.0022 * math.sin(math.pi * i / k)) for i in range(k + 1)]
        body.add(F.cord(pts, lambda s: 0.0020 + 0.0008 * abs(2 * s - 1) ** 3, t.pick(7, 4, 3), 0.7, lambda i, w=way: w, ends=1.0), None, BONE, keep=True)
    body.add(K.geo_cyl_z(0.0020, TANK_0 - 0.001, TANK_1 + 0.001, t.pick(8, 5, 3)), K.trs((0, TANK_Y, 0)), BONE, keep=t.lod < 2)
    # the horn over the thumb carries the rear cap, a neck the front one
    tail = K.Tube([(0, 0.0340, 0.0140, 0.0074, 0.0052), (0, 0.0500, -0.0075, 0.0094, 0.0056), (0, 0.0670, -0.0135, 0.0082, 0.0052),
                   (0, 0.0840, -0.0110, 0.0072, 0.0056), (0, 0.0920, -0.0020, 0.0064, 0.0058)], up=(0, 0, -1))
    body.add(tail.skin(t.pick(16, 8, 4), t.pick(14, 7, 4)), None, PLUM, keep=True)
    neck = K.Tube([(0, 0.0600, 0.0680, 0.0085, 0.0070), (0, 0.0760, 0.0775, 0.0078, 0.0058), (0, 0.0905, 0.0790, 0.0070, 0.0046)], up=(0, 0, -1))
    body.add(neck.skin(t.pick(10, 5, 2), t.pick(14, 7, 4)), None, PLUM, keep=True)
    # light: pivot in front, it shrinks towards the thread
    a, b = TANK_0 + 0.0030, TANK_1 - 0.0010
    fill.add(K.geo_lathe_z([(0, a), (0.0084, a), (0.0104, a + 0.0018), (0.0104, b - 0.0018), (0.0084, b), (0, b)], t.pick(24, 12, 6)), K.trs((0, TANK_Y, 0)), GLOW, keep=True)
    prof = [(0.0113, -0.0018), (0.0127, -0.0024), (0.0133, 0.0), (0.0127, 0.0024), (0.0113, 0.0018)]
    ring.add(K.geo_lathe_z(prof if t.lod < 2 else prof[1:4], n, closed=True), K.trs((0, TANK_Y, a + 0.0030)), COPPER, keep=True)


def bearings(t, body):
    """Two arms from the front cap of the reservoir to the middle of the reels, each ends in an eye."""
    y, z = HUB.y, HUB.z
    arm = K.Tube([(0.0030, 0.0940, 0.0775, 0.0046, 0.0056), (0.0140, 0.0955, 0.0840, 0.0042, 0.0058), (0.0225, 0.0985, 0.0990, 0.0034, 0.0058),
                  (0.0252, y - 0.0030, z - 0.0250, 0.0030, 0.0054), (0.0254, y - 0.0006, z - 0.0080, 0.0030, 0.0058), (0.0254, y, z, 0.0030, 0.0058)])
    geo = arm.skin(t.pick(22, 10, 5), t.pick(12, 6, 4))
    n = t.pick(26, 12, 7)
    for s in (1, -1):
        body.add(geo if s > 0 else K.mirrored(geo), None, PLUM, keep=True)
        m = K.axis_frame((s * 0.0264, HUB.y, HUB.z), (s, 0, 0))
        body.add(K.geo_torus(0.0092, 0.0030, n, t.pick(8, 5, 3)), m, COPPER, keep=True)
        body.add(K.geo_ellipsoid(0.0080, 0.0080, 0.0066, t.pick(20, 9, 6), t.pick(10, 5, 3)), m, GLOW, keep=True)


def reel(t, part, s):
    """Reel: a hoop, a hub and seven swept spokes; stands clear of the vertebrae and of the arm outside."""
    m = K.axis_frame((s * REEL_X, HUB.y, HUB.z), (s, 0, 0))
    n = t.pick(44, 18, 9)
    part.add(K.geo_torus(0.0245, 0.0018, n, t.pick(7, 4, 3)), m, COPPER, keep=True)
    part.add(K.geo_ellipsoid(0.0062, 0.0062, 0.0024, t.pick(16, 8, 6), t.pick(6, 4, 2)), m, COPPER, keep=True)
    k = t.pick(8, 4, 1)
    for i in range(t.pick(7, 7, 3)):
        pts = []
        for j in range(k + 1):
            q = j / k
            a = F.TAU * i / t.pick(7, 7, 3) + s * 0.95 * q ** 1.4
            r = 0.0045 + 0.0200 * q
            pts.append(m @ Vector((r * math.cos(a), r * math.sin(a), 0)))
        part.add(F.cord(pts, lambda q: 0.0018 - 0.0007 * q, t.pick(5, 3, 3), 0.7, lambda i: (s, 0, 0), ends=1.0), None, ROSE, keep=True)
    if t.lod == 0:
        for i in range(7):                      # pearls of light on the hoop show how it turns
            a = F.TAU * (i + 0.5) / 7
            part.add(K.geo_ellipsoid(0.0024, 0.0024, 0.0024, 7, 5), m @ K.trs((0.0245 * math.cos(a), 0.0245 * math.sin(a), 0)), GLOW, keep=True)


HORN = K.Tube([(0.0195, 0.0560, 0.0960, 0.0048, 0.0060), (0.0238, 0.0520, 0.1160, 0.0052, 0.0090), (0.0272, 0.0480, 0.1500, 0.0050, 0.0104),
               (0.0274, 0.0475, 0.1900, 0.0044, 0.0094), (0.0252, 0.0525, 0.2300, 0.0038, 0.0078), (0.0222, 0.0640, 0.2680, 0.0031, 0.0066),
               (0.0205, 0.0800, 0.2980, 0.0022, 0.0042), (0.0205, 0.0935, 0.3150, 0.0005, 0.0008)])


def horn(t, part, s):
    """Guide horn beside the way of the thread: porcelain, copper edge on top, three lenses towards the thread."""
    side = (lambda g: g) if s > 0 else K.mirrored
    na, first = t.pick(16, 8, 5), len(part.bm.faces)
    part.add(side(HORN.skin(t.pick(30, 13, 7), na)), None, BONE, keep=True)
    under = part._slot(PLUM)                        # dark keel
    part.bm.faces.ensure_lookup_table()
    for i in range(first, len(part.bm.faces) - 2):
        if math.sin(F.TAU * ((i - first) % na + 0.5) / na) < -0.25:
            part.bm.faces[i].material_index = under
    if t.lod < 2:
        part.add(K.geo_ellipsoid(0.0072, 0.0072, 0.0072, t.pick(16, 8, 5), t.pick(10, 5, 3)), Matrix.Translation(Vector((s * HORN_PIVOT.x, HORN_PIVOT.y, HORN_PIVOT.z))), COPPER, keep=True)
    if t.lod < 2:
        part.add(side(F.line_on(HORN, [(0.12, 90), (0.35, 90), (0.60, 90), (0.93, 90)], 0.0030, t.pick(6, 4, 3), t.pick(8, 4, 1), 0.0004, 1.0)), None, COPPER, keep=True)
        part.add(side(F.line_on(HORN, [(0.16, 8), (0.36, 4), (0.56, 4), (0.76, 6)], 0.0040, t.pick(6, 4, 3), t.pick(6, 3, 1), 0.0002, 0.6)), None, GLOW, keep=True)
    for u, size in ((0.27, 1.0), (0.44, 0.88), (0.60, 0.76)):
        verts, faces = K.geo_ellipsoid(0.0046 * size, 0.0062 * size, 0.0020, t.pick(14, 7, 4), t.pick(6, 3, 2))
        m = HORN.matrix(u, 180, -0.0002)
        part.add(side(([tuple(m @ Vector(v)) for v in verts], faces)), None, HOT, keep=t.lod < 2)


# ------------------------------------------------------------------ vertebrae
def girth(i):
    """Half width and half height of vertebra i."""
    s = i / (LINKS - 1)
    return 0.0152 - 0.0084 * s ** 0.9, 0.0128 - 0.0069 * s


def vertebra(t, part, i):
    w, h = girth(i)
    l, way, at = LENGTH[i], WAY[i], JOINT[i]
    inside = Vector((0, way.z, -way.y))             # towards the middle of the coil
    last = i == LINKS - 1
    before = math.tan(math.radians(BEND[i] / 2))
    after = 0.0 if last else math.tan(math.radians(BEND[i + 1] / 2))
    gap = 0.0021 - 0.0005 * i / (LINKS - 1)

    def put(x, n, d):
        return at + Vector((x, 0, 0)) + inside * n + way * d
    na = t.pick(18, 8, 4)
    rows = ((0.0, 0.80), (0.05, 0.94), (0.16, 1.0), (0.34, 0.95), (0.58, 0.80), (0.80, 0.66), (0.93, 0.60), (1.0, 0.50))      # a bell, open side to the hand
    rows = t.pick(rows, (rows[0], rows[2], rows[7]), ((0.0, 0.95), (1.0, 0.55)))
    front = l * 0.52 if last else l - gap
    ring = []
    for s, k in rows:
        r = []
        for x, y in F.oval(w * k, h * k, na, 2.3):
            back = gap + max(0.0, y) * before
            r.append(put(x, y, back + (front - max(0.0, y) * after - back) * s))
        ring.append(r)
    shade = BONE if i < 6 else ROSE if i < 10 else ORCHID
    part.add(K.geo_loft(ring), None, shade, keep=True)
    if t.lod == 0:                                  # copper rim round the mouth of the bell
        mid = sum(ring[2], Vector()) / na
        part.add(F.cord([p + (p - mid).normalized() * 0.0001 for p in ring[2]], 0.0010 - 0.0003 * i / (LINKS - 1), 4, closed=True,
                        out=lambda k: ring[2][k] - mid), None, COPPER, keep=True)
    # crest on the outer side, swept back; copper cheeks with a drop of light
    if t.lod < 2:
        crest = []
        for s, k, up in ((0.10, 0.60, 0.13), (0.18, 0.9, 0.17), (0.34, 1.0, 0.14), (0.55, 0.8, 0.00), (0.74, 0.55, -0.15)):
            d = gap + (front - gap) * s
            crest.append([put(x, y, d) for x, y in ((w * 0.22 * k, -h * 0.58), (0.0, -h * (1.0 + up)), (-w * 0.22 * k, -h * 0.58), (0.0, -h * 0.50))])
        part.add(K.geo_loft(crest[::t.pick(1, 2, 1)]), None, COPPER, keep=True)
    if t.lod == 0:
        for q in (1, -1):                           # a fin and a drop of light on each flank
            fin = []
            for s, out, k in ((0.12, 1.02, 0.6), (0.24, 1.17, 1.0), (0.44, 1.10, 0.9), (0.70, 0.76, 0.4)):
                d = gap + (front - gap) * s
                fin.append([put(q * x, y, d) for x, y in ((w * 0.45, h * 0.19 * k), (w * out, 0.0), (w * 0.45, -h * 0.19 * k), (w * 0.35, 0.0))])
            part.add(K.geo_loft(fin), None, COPPER, keep=True)
            # one long drop of light above the fin, on the side that lies free when the spine is stretched
            pts = []
            for j in range(5):
                f = 0.27 + 0.40 * j / 4
                k = F.keyed(rows, f)
                a = math.radians(40)
                e = (math.cos(a) ** 2.3 + math.sin(a) ** 2.3) ** (-1 / 2.3)
                y = h * k * e * math.sin(a)
                back = gap + y * before
                pts.append(put(q * w * k * e * math.cos(a), y, back + (front - y * after - back) * f))
            part.add(F.cord(pts, lambda u: h * 0.15 * (0.55 + 0.45 * math.sin(math.pi * u)), 6, 0.8, lambda i, q=q: Vector((q * 0.75, 0, 0)) + inside * 0.65,
                            ends=0.7), None, GLOW, keep=True)
    # the thread: a pearl in the joint and the piece that hides in the vertebra before
    r = 0.0042 - 0.0016 * i / (LINKS - 1)
    part.add(K.geo_ellipsoid(r, r, r, t.pick(10, 6, 4), t.pick(6, 4, 2)), K.axis_frame(at, way), HOT, keep=t.lod < 2)
    behind = 0.0110 if i == 0 else parting(i) + gap + 0.0002
    part.add(F.cord([put(0, 0, d) for d in (-behind, 0.0, gap + 0.0035)], lambda s: 0.0021 - 0.0008 * i / (LINKS - 1), t.pick(7, 4, 3), ends=0.9), None, GLOW, keep=True)
    if last:
        sting(t, part, put, w, h, l, front)


def sting(t, part, put, w, h, l, front):
    """Tip: a lance of light held by three orchid sepals."""
    n = t.pick(10, 6, 4)
    rows = ((front - 0.0015, 0.0022), (front + 0.0030, 0.0036), (front + 0.0070, 0.0024), (l + 0.0070, 0.0003))
    part.add(K.geo_loft([[put(x, y, d) for x, y in K.circle(r, n)] for d, r in rows]), None, HOT, keep=True)
    if t.lod < 2:
        for a in (90, 210, 330):
            c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
            pts = [put(c * q, s * q, d) for q, d in ((0.0030, front - 0.0012), (0.0056, front + 0.0020), (0.0056, front + 0.0052), (0.0040, front + 0.0084))]
            part.add(F.cord(pts, lambda q: 0.0013 * (1 - 0.55 * q), t.pick(5, 3, 3), ends=0.8), None, COPPER, keep=True)


def ban_ring(t, part, i):
    """Containment ring at 1/SEED of its size, asleep in the first pearl; the rig blows it up and hides it at rest."""
    n = t.pick(36, 14, 6)
    R, r = 0.0186 / SEED, 0.0014 / SEED
    c = FOOT + Vector((0, 0, (i - 1) * 0.0005))
    part.add(F.cord([c + Vector((math.cos(F.TAU * k / n), math.sin(F.TAU * k / n), 0)) * R for k in range(n)], r, t.pick(4, 3, 3), closed=True,
                    out=lambda i: (0, 0, 1)), None, GLOW, keep=True)


def shape(t):
    body = t.part("Gehaeuse")
    veins = t.part("Adern")
    grip(t, body, veins)
    tank(t, body, t.part("Fuellung", (0, TANK_Y, TANK_1 - 0.0010)), t.part("Pressring", (0, TANK_Y, TANK_0 + 0.0060)))
    bearings(t, body)
    for s, name in ((-1, "L"), (1, "R")):
        reel(t, t.part("Haspel_" + name, (s * REEL_X, HUB.y, HUB.z)), s)
        horn(t, t.part("Schiene_" + name, (s * HORN_PIVOT.x, HORN_PIVOT.y, HORN_PIVOT.z)), s)
    before = None
    for i in range(LINKS):
        before = t.part(f"Wirbel_{i + 1:02d}", tuple(JOINT[i]), parent=before)
        vertebra(t, before, i)
    for i in range(3):
        ban_ring(t, t.part(f"Bannring_{i + 1}", (0, FOOT.y, FOOT.z + (i - 1) * 0.0005)), i)


def build():
    t = K.Tool(NAME, CATEGORY, "Plasma-Peitsche v5 'Die Farnspirale': vierzehn Wirbel, eingerollt zwischen zwei Haspeln, rollen sich zwischen zwei "
                               "Fuehrungshoernern aus und zeigen den Plasmafaden; Vorrat ueber der Hand; Pivot = Griff, +Z.")
    t.build_levels(shape, BUDGET)
    F.animate(t, RIG, PROFILE, COOLDOWN, 48, 60, 102, SEEDS, "PlasmaPeitsche", SUSTAIN)
    return t
