"""11 Singularitaets-Werfer (AlienTool_SingularityLauncher) v5: a black moon that holds a star.

Idea: no barrel and no muzzle. A crescent of obsidian, open towards the front, keeps a black hole in its hollow. Three nested
gyro rings hold it there; at the throw the same three rings snap into one plane and run forward one through the other: for
half a second the cage IS the barrel, a telescope of light the sphere is thrown through. Then the empty cage hangs limp until
matter has rained in and the next sphere has condensed.

Silhouette: a crescent with rings in it, on a slim spine of ribs. Materials: polished obsidian, pearl rings, ribs and spine
scales, white light (AlienToolFx.Accent: white on black).

What moves, and what it follows (inputs of Player/ToolRig.cs):
  Reif_Aussen, _Mitte, _Innen   gyro rings. idle: they precess like spinning coins, each at its own pace, and turn about their
                                own axis; shot: tilt goes to zero exactly at the throw, then they run forward (0.05 / 0.11 / 0.17 m);
                                drive (sphere gone): they sag, all to the same side, and pick up their dance again as it ends
  Kugel, Photonenring           the singularity and the ring of light bent round it, turned to the player's eye. charge: size
  Akkretion                     tilted disc of broken arcs. charge: size, whirls while the sphere is young
  Einfall                       matter that spirals in while the next sphere condenses (charge), nothing left when it is ready
  Stoss                         shock ring that runs out through the rings with the sphere (shot), collapsed at rest
  Horn_Oben, _Unten             tips of the crescent, open like jaws for the throw (shot), stay ajar while empty (drive)
  Rippe_1..4                    ribs round the spine. shot: shoved back by the recoil, the last one most; drive: a swallowing
                                wave runs forward through them, the tool pumps energy into the cage
  Wendel                        double helix of light inside the ribs, an endless screw that carries light forward (drive, charge)
  Pupille                       charge display in the rear eye: a disc that grows until it fills the eye (charge)
  Leitung                       light lines on crescent, grip and joints (charge)

Unity space, metres, +Z = throw direction, pivot = middle of the grip.
"""
import math
import random

from mathutils import Matrix, Vector

import t10_formen as F
import werkzeug_kit as K

NAME = "AlienTool_SingularityLauncher"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienSingularityLauncher"

VIEWS = (("1_vorne-schraeg", 130.0, 18.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 35.0, 25.0))

K.PALETTE.update({
    "mond_obsidian": ((0.075, 0.070, 0.110), K.GLASS),      # crescent, horns, keel: polished
    "mond_griff": ((0.085, 0.080, 0.110), K.JOINT),
    "mond_perle": ((0.90, 0.88, 0.95), K.ALIEN),            # rings, ribs, scales
    "mond_leere": ((0.008, 0.008, 0.013), K.MATTE),         # the singularity, the eye
    "glow_white": ((0.98, 0.97, 1.00), K.CRYSTAL),
})
VIOLET, FROST = Vector((0.56, 0.52, 0.74)), Vector((0.95, 0.95, 0.96))

# ---- contract
OLD_SIZE = (0.293, 0.511, 0.710)
SLOTS_MAX = 4
BUDGET = (35000, 8000, 2000)
RECHARGE = 8.0

C = Vector((0.0, 0.200, 0.360))             # the singularity, centre of cage and crescent
AXIS = C.y                                  # height of the spine
EYE = Vector((0.0, AXIS, -0.092))           # rear eye
BALL = 0.060
TILT = Vector((0.26, 0.90, -0.35)).normalized()         # axis of the accretion disc
SIGHT = Vector((-0.55, 0.30, -0.78)).normalized()       # from the sphere to the eye of the player (first person)
# rings: mean radius, half height (radial), half width (axial), pearl pieces. Every ring sweeps a shell that fits into the next
RINGS = {"Reif_Innen": (0.1035, 0.0060, 0.0115, 3), "Reif_Mitte": (0.1215, 0.0062, 0.0130, 4), "Reif_Aussen": (0.1400, 0.0072, 0.0145, 5)}
RIBS = ((-0.046, 0.0365), (-0.004, 0.0425), (0.039, 0.0500), (0.083, 0.0590))
SMALL = 1 / 15                              # effects are drawn collapsed, inside the black sphere

# ------------------------------------------------------------------ game data (manifest -> gen_tool_rigs.py -> ToolRigs.cs)
# drive stops the dance of the rings before shot has pushed them forward: whatever phase they are in, they never touch each
# other. At the peak of the shot the sag (drive) and its counterpart (shot) cancel out, so the rings stand exactly in line
PROFILE = {"spin_up": 0.05, "spin_down": 3.9, "hold": 1.5, "shot_rise": 0.16, "shot_fall": 0.9}
HAND = {"scale": 0.66, "position": [0, 0.01, 0], "euler": [0, -6, 0]}
RIG = []
# name, tilt of the precession, its pace (turns/s), own spin (deg/s), sag, run forward, drop
for _n, _tilt, _hz, _spin, _sag, _run, _drop in (("Reif_Aussen", 30.0, 0.125, 20.0, 13.0, 0.050, 0.002), ("Reif_Mitte", 46.0, -0.1875, -35.0, 19.0, 0.110, 0.0035),
                                                 ("Reif_Innen", 62.0, 0.25, 60.0, 25.0, 0.170, 0.005)):
    _h = abs(_hz)
    RIG += [
        {"part": _n, "kind": "swing", "by": "drive", "axis": [1, 0, 0], "idle": 0.0, "work": _sag, "pulse_idle": _tilt, "pulse_work": 0.0,
         "hz_idle": _h, "hz_work": _h, "phase": {"Reif_Aussen": 0.05, "Reif_Mitte": 0.40, "Reif_Innen": 0.80}[_n]},
        {"part": _n, "kind": "swing", "by": "shot", "axis": [1, 0, 0], "idle": 0.0, "work": -_sag},
        {"part": _n, "kind": "swing", "by": "drive", "axis": [0, 1, 0], "idle": 0.0, "work": 0.0, "pulse_idle": _tilt if _hz > 0 else -_tilt, "pulse_work": 0.0,
         "hz_idle": _h, "hz_work": _h, "phase": {"Reif_Aussen": 0.30, "Reif_Mitte": 0.65, "Reif_Innen": 0.05}[_n]},
        {"part": _n, "kind": "spin", "by": "drive", "axis": [0, 0, 1], "idle": _spin, "work": _spin * 0.1},
        {"part": _n, "kind": "slide", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": _run},
        {"part": _n, "kind": "slide", "by": "drive", "axis": [0, -1, 0], "idle": 0.0, "work": _drop},
    ]
RIG += [
    {"part": "Kugel", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0, "pulse_idle": 0.0, "pulse_work": 0.025,
     "hz_idle": 0.5, "hz_work": 0.5},
    {"part": "Photonenring", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0, "pulse_idle": 0.0, "pulse_work": 0.030,
     "hz_idle": 0.5, "hz_work": 0.5},
    {"part": "Photonenring", "kind": "glow", "by": "charge", "idle": 4.5, "work": 2.6, "pulse_idle": 0.0, "pulse_work": 0.6, "hz_idle": 0.5, "hz_work": 0.5},
    {"part": "Akkretion", "kind": "spin", "by": "charge", "axis": [round(v, 5) for v in TILT], "idle": 720.0, "work": 90.0},
    {"part": "Akkretion", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0},
    {"part": "Akkretion", "kind": "glow", "by": "charge", "idle": 3.5, "work": 1.9, "pulse_idle": 0.0, "pulse_work": 0.4, "hz_idle": 0.25, "hz_work": 0.25},
    {"part": "Einfall", "kind": "spin", "by": "charge", "axis": [round(v, 5) for v in TILT], "idle": 540.0, "work": 120.0},
    {"part": "Einfall", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 2.0, "work": 0.0},
    {"part": "Stoss", "kind": "slide", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": 0.215},
    {"part": "Stoss", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": -3.0, "work": 15.0},
    {"part": "Horn_Oben", "kind": "swing", "by": "shot", "axis": [-1, 0, 0], "idle": 0.0, "work": 11.0},
    {"part": "Horn_Oben", "kind": "swing", "by": "drive", "axis": [-1, 0, 0], "idle": 0.0, "work": 5.0, "pulse_idle": 0.8, "pulse_work": 0.0, "hz_idle": 0.25,
     "hz_work": 0.25},
    {"part": "Horn_Unten", "kind": "swing", "by": "shot", "axis": [1, 0, 0], "idle": 0.0, "work": 11.0},
    {"part": "Horn_Unten", "kind": "swing", "by": "drive", "axis": [1, 0, 0], "idle": 0.0, "work": 5.0, "pulse_idle": 0.8, "pulse_work": 0.0, "hz_idle": 0.25,
     "hz_work": 0.25},
]
for _k in range(4):
    RIG += [{"part": f"Rippe_{_k + 1}", "kind": "slide", "by": "shot", "axis": [0, 0, -1], "idle": 0.0, "work": (0.0120, 0.0110, 0.0090, 0.0060)[_k]},
            {"part": f"Rippe_{_k + 1}", "kind": "slide", "by": "drive", "axis": [0, 0, 1], "idle": 0.0, "work": 0.0, "pulse_idle": 0.0010, "pulse_work": 0.0050,
             "hz_idle": 0.25, "hz_work": 1.1, "phase": round(1 - _k * 0.22, 3) % 1}]
RIG += [
    {"part": "Wendel", "kind": "spin", "by": "drive", "axis": [0, 0, 1], "idle": 60.0, "work": 540.0},
    {"part": "Wendel", "kind": "glow", "by": "charge", "idle": 1.0, "work": 2.1, "pulse_idle": 0.4, "pulse_work": 0.2, "hz_idle": 1.1, "hz_work": 0.25},
    {"part": "Pupille", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 0.30, "work": 1.0},
    {"part": "Pupille", "kind": "glow", "by": "charge", "idle": 1.4, "work": 2.3, "pulse_idle": 0.5, "pulse_work": 0.2, "hz_idle": 1.6, "hz_work": 0.35},
    {"part": "Leitung", "kind": "glow", "by": "charge", "idle": 0.4, "work": 2.0, "pulse_idle": 0.25, "pulse_work": 0.25, "hz_idle": 1.1, "hz_work": 0.25},
]


# ------------------------------------------------------------------ the crescent
def on(deg, r):
    """Point in the middle plane round the sphere: 0 = forward, 90 = up, 180 = back."""
    a = math.radians(deg)
    return C + Vector((0, math.sin(a), math.cos(a))) * r


HOLLOW = 0.1550                             # inner radius of the crescent; the outer ring sweeps 0.1480
MOON = F.track([(0.0155, 0.0190), (0.0215, 0.0255), (0.0330, 0.0340), (0.0425, 0.0405), (0.0460, 0.0430), (0.0425, 0.0405), (0.0330, 0.0340),
                (0.0215, 0.0255), (0.0155, 0.0190)], 64)       # (half height, half width) from the upper end to the lower one
ENDS = (110.0, 250.0)


def moon(deg):
    hh, hw = MOON((deg - ENDS[0]) / (ENDS[1] - ENDS[0]))
    return hh, hw


def skin(deg, across, lift=0.0, e=2.4):
    """Point on the crescent: across 0 = right flank, 90 = back edge, 270 = hollow side; and its normal."""
    hh, hw = moon(deg)
    a = math.radians(across)
    c, s = math.cos(a), math.sin(a)
    x, y = math.copysign(abs(c) ** (2 / e), c), math.copysign(abs(s) ** (2 / e), s)
    d = on(deg, 1.0) - C
    n = (Vector((1, 0, 0)) * (math.copysign(abs(x) ** (e - 1), x) / hw) + d * (math.copysign(abs(y) ** (e - 1), y) / hh)).normalized()
    return on(deg, HOLLOW + hh + hh * y) + Vector((hw * x, 0, 0)) + n * lift, n


def crescent(t, body, light):
    n = t.pick(46, 15, 9)
    rows = []
    for i in range(n + 1):
        deg = F.lerp(*ENDS, i / n)
        hh, hw = moon(deg)
        rows.append((*on(deg, HOLLOW + hh), hw, hh))
    body.add(F.limb(rows, n, t.pick(22, 11, 7), e=2.4, nose=t.pick(3, 1, 0)), None, "mond_obsidian", keep=True)
    # spine scales on the back edge, above and below the ribs, smaller towards the tips
    for sign in (1, -1):
        for a, b, half in t.pick(((160, 138, 46), (142, 123, 44), (126.5, 110, 42)), ((160, 138, 46), (142, 123, 44), (126.5, 110, 42)), ((158, 114, 42),)):
            def surf(u, v, a=a, b=b, half=half, sign=sign):
                w = half * (math.sin(math.pi * (0.16 + 0.80 * u)) ** 0.8)
                deg = F.lerp(a, b, u)
                p, m = skin(180 + sign * (deg - 180) if sign < 0 else deg, 90 + w * (2 * v - 1), 0.0045 + 0.0085 * (1 - u) ** 1.5)
                return p, m
            body.add(F.pillow(surf, 0.0062, t.pick(8, 3, 2), t.pick(8, 3, 1), rim=(0.07, 0.10), steps=t.pick(2, 1, 1),
                              relief=(lambda u, v: 0.0022 * math.exp(-((2 * v - 1) / 0.16) ** 2)) if t.lod == 0 else None), None, "mond_perle", keep=True)
    if t.lod == 2:
        return
    # light: a line along each flank, beads in the hollow that look at the sphere, a lens in each joint
    for x in (0, 180):
        pts = [skin(F.lerp(116, 244, i / 40), x, 0.0002)[0] for i in range(41)]
        light.add(F.limb([(*p, 0.0026, 0.0017) for p in pts], t.pick(28, 9, 0), t.pick(6, 4, 4), side=lambda s: on(F.lerp(116, 244, s), 1.0) - C, nose=1), None,
                  "glow_white", keep=True)
    for i in range(t.pick(7, 4, 0)):
        deg = F.lerp(124, 236, i / t.pick(6, 3, 1))
        p, m = skin(deg, 270)
        light.add(K.geo_ellipsoid(0.0150 * moon(deg)[1] / 0.043, 0.0036, 0.0030, t.pick(8, 6, 4), t.pick(5, 4, 2)), F.frame(p, (1, 0, 0), m.cross(Vector((1, 0, 0))), m),
                  "glow_white", keep=True)
    for deg in (103.0, 257.0):
        p = on(deg, HOLLOW + 0.0160)
        way = on(deg + 90, 1.0) - C
        light.add(K.geo_ellipsoid(0.0125, 0.0115, 0.0170, t.pick(14, 8, 5), t.pick(8, 6, 3)), F.look(p, way, (1, 0, 0)), "glow_white", keep=True)


JAW = [(88.0, None), (72.0, None)]
HINGE = {"Horn_Oben": on(103.0, HOLLOW + 0.0160), "Horn_Unten": on(257.0, HOLLOW + 0.0160)}


def horn(t, part, sign):
    def at(dz, dy):
        return (0.0, C.y + sign * dy, C.z + dz)
    rows = [(*at(-0.0030, 0.1715), 0.0195, 0.0160), (*at(0.0300, 0.1740), 0.0205, 0.0168), (*at(0.0750, 0.1725), 0.0180, 0.0145), (*at(0.1280, 0.1590), 0.0140, 0.0112),
            (*at(0.1850, 0.1290), 0.0092, 0.0076), (*at(0.2360, 0.0860), 0.0030, 0.0028)]
    line = F.track(rows)
    part.add(F.limb(rows, t.pick(24, 10, 4), t.pick(16, 8, 6), e=2.4, nose=t.pick(3, 1, 0)), None, "mond_obsidian", keep=True)
    if t.lod == 2:
        return

    def surf(u, v):                         # pearl blade on the outside
        p = line(F.lerp(0.05, 0.86, u))
        q = line(F.lerp(0.05, 0.86, u) + 0.02)
        way = (Vector(q[:3]) - Vector(p[:3])).normalized()
        out = way.cross(Vector((1, 0, 0)))
        out = out if out.y * sign > 0 else -out
        a = math.radians(52) * (2 * v - 1) * math.sin(math.pi * (0.16 + 0.78 * u)) ** 0.8
        m = Vector((math.sin(a) / p[3], 0, 0)) + out * (math.cos(a) / p[4])
        return Vector(p[:3]) + Vector((math.sin(a) * p[3], 0, 0)) + out * (math.cos(a) * p[4]) + m.normalized() * 0.0042, m
    part.add(F.pillow(surf, 0.0052, t.pick(12, 5, 2), t.pick(5, 2, 1), rim=(0.04, 0.16), steps=t.pick(2, 1, 1)), None, "mond_perle", keep=True)
    # line of light on the hollow side: the sphere leaves along it
    pts = []
    for i in range(23):
        p, q = line(0.10 + 0.76 * i / 22), line(0.12 + 0.76 * i / 22)
        way = (Vector(q[:3]) - Vector(p[:3])).normalized()
        out = way.cross(Vector((1, 0, 0)))
        out = out if out.y * sign > 0 else -out
        pts.append(Vector(p[:3]) - out * (p[4] + 0.0001))
    part.add(F.limb([(*p, 0.0030 * (1 - 0.6 * i / 22), 0.0014) for i, p in enumerate(pts)], t.pick(16, 8, 3), t.pick(6, 5, 4), nose=1), None, "glow_white", keep=True)


# ------------------------------------------------------------------ spine, eye, grip
def spine(t, body, light, screw):
    keel = [(0, 0.1620, -0.088, 0.0120, 0.0100), (0, 0.1500, -0.045, 0.0135, 0.0110), (0, 0.1460, 0.010, 0.0150, 0.0120), (0, 0.1470, 0.070, 0.0145, 0.0120),
            (0, 0.1560, 0.120, 0.0150, 0.0130), (0, 0.1700, 0.165, 0.0150, 0.0130)]
    body.add(F.limb(keel, t.pick(24, 9, 4), t.pick(16, 8, 5), e=2.4, nose=t.pick(2, 1, 0)), None, "mond_obsidian", keep=True)
    body.add(K.geo_lathe_z([(0, -0.080), (0.0085, -0.080), (0.0085, 0.150), (0, 0.150)], t.pick(14, 8, 5)), Matrix.Translation((0, AXIS, 0)), "mond_obsidian", keep=True)
    # double helix with a hoop at each end, all one body of light
    z0, z1, r, turns = -0.066, 0.108, 0.0205, 2.25
    if t.lod < 2:
        n = t.pick(60, 18, 0)
        for s in (0.0, 0.5):
            pts = []
            for i in range(n + 1):
                a = math.tau * (turns * i / n + s)
                pts.append((r * math.cos(a), AXIS + r * math.sin(a), F.lerp(z0, z1, i / n)))
            screw.add(K.geo_sweep(pts, K.circle(0.0032, t.pick(6, 4, 4))), None, "glow_white", keep=True)
        for z in (z0, z1):
            screw.add(K.geo_torus(r, 0.0060, t.pick(28, 14, 8), t.pick(8, 6, 4)), Matrix.Translation((0, AXIS, z)), "glow_white", keep=True)
    else:
        screw.add(K.geo_lathe_z([(0.013, z0), (0.018, z0), (0.018, z1), (0.013, z1)], 6, closed=True), Matrix.Translation((0, AXIS, 0)), "glow_white", keep=True)


def eye(t, body, light, pupil):
    m = K.axis_frame(EYE, (0, 0, -1))
    shell = [(0, -0.0250), (0.0190, -0.0235), (0.0320, -0.0140), (0.0395, 0.0000), (0.0418, 0.0075), (0.0405, 0.0115), (0.0370, 0.0120), (0.0350, 0.0080), (0, 0.0060)]
    body.add(K.geo_lathe_z(shell if t.lod == 0 else [shell[i] for i in t.pick((), (0, 2, 3, 5, 6, 8), (0, 3, 6, 8))], t.pick(36, 16, 8)), m, "mond_obsidian", keep=True)
    # a black sun; the corona grows out from behind it
    body.add(K.geo_lathe_z([(0, 0.0045), (0.0105, 0.0045), (0.0132, 0.0075), (0.0118, 0.0125), (0.0068, 0.0158), (0, 0.0168)] if t.lod < 2 else
                           [(0, 0.0045), (0.0125, 0.0045), (0, 0.0165)], t.pick(24, 12, 7)), m, "mond_leere", keep=True)
    rays = t.pick(20, 12, 5)
    star = []
    for i in range(rays * 2):
        a = math.pi * i / rays
        q = (0.0312 if i % 4 == 0 else 0.0262) if i % 2 == 0 else 0.0178
        star.append((q * math.cos(a), q * math.sin(a)))
    low = [(0.94 * x, 0.94 * y, 0.0078) for x, y in star]
    mid = [(x, y, 0.0088) for x, y in star]
    top = [(0.62 * x, 0.62 * y, 0.0112) for x, y in star]
    pupil.add(K.geo_loft([low, mid, top]), m, "glow_white", keep=True)
    # a small moon round the eye, the crescent once more
    body.add(F.arc_limb(EYE - Vector((0, 0, 0.0040)), (0, 0, 1), 0.0440, 125, 415, t.pick(40, 14, 6), t.pick(12, 6, 4), lambda s: 0.0030 + 0.0120 * math.sin(math.pi * s),
                        lambda s: 0.0020 + 0.0070 * math.sin(math.pi * s), e=2.3, ref=(1, 0, 0), nose=t.pick(2, 1, 0), lift=lambda s: 0.0030 * math.sin(math.pi * s)), None,
             "mond_perle", keep=True)
    if t.lod < 2:
        light.add(K.geo_torus(0.0372, 0.0014, t.pick(44, 20, 8), t.pick(6, 4, 4)), m @ Matrix.Translation((0, 0, 0.0118)), "glow_white", keep=True)


UP, FORE = Vector((0.0, 0.956, 0.294)), Vector((0.0, -0.294, 0.956))        # grip axis, its top leans forward


def grip(t, body, light):
    way = F.track([(0.150, 0.0235, 0.0300), (0.112, 0.0280, 0.0345), (0.075, 0.0295, 0.0365), (0.038, 0.0318, 0.0392), (0.0, 0.0300, 0.0370), (-0.038, 0.0314, 0.0388),
                   (-0.070, 0.0290, 0.0350), (-0.092, 0.0250, 0.0300)])
    n = t.pick(48, 10, 4)
    rows = []
    for i in range(n + 1):
        s = i / n
        k, w, h = way(s)
        fold = 0.0012 * math.cos(math.tau * 12 * s) * math.sin(math.pi * s) ** 0.5 if t.lod == 0 else 0.0
        rows.append((*(UP * k), w + fold, h + fold))
    body.add(F.limb(rows, n, t.pick(18, 10, 6), e=2.4, nose=t.pick(3, 1, 0)), None, "mond_griff", keep=True)

    def leaf(u, v):
        k, w, h = way(F.lerp(0.14, 0.92, u))
        a = math.radians(80) * (2 * v - 1) * math.sin(math.pi * (0.10 + 0.80 * u)) ** 0.75
        m = (Vector((math.sin(a) / w, 0, 0)) - FORE * (math.cos(a) / h)).normalized()
        return UP * k + Vector((math.sin(a) * w, 0, 0)) - FORE * (math.cos(a) * h) + m * 0.0028, m
    if t.lod < 2:
        body.add(F.pillow(leaf, 0.0085, t.pick(12, 5, 2), t.pick(8, 3, 1), rim=(0.05, 0.12), steps=t.pick(2, 1, 1)), None, "mond_obsidian", keep=True)
    # stirrup: a second, thin crescent from the pommel to the belly of the moon
    rows = [(0, -0.0860, -0.0300, 0.0230, 0.0095), (0, -0.0990, 0.0150, 0.0190, 0.0075), (0, -0.0930, 0.0750, 0.0135, 0.0065), (0, -0.0560, 0.1330, 0.0120, 0.0065),
            (0, 0.0020, 0.1770, 0.0135, 0.0075), (0, 0.0720, 0.2120, 0.0170, 0.0100)]
    body.add(F.limb(rows, t.pick(36, 12, 5), t.pick(14, 7, 5), e=2.3, nose=t.pick(2, 1, 0)), None, "mond_perle", keep=True)
    if t.lod == 2:
        return
    for x in (-1, 1):                       # light rises from the hand into the spine
        pts = []
        for i in range(25):
            k, w, h = way(0.10 + 0.52 * i / 24)
            pts.append(UP * k + Vector((x * (w + 0.0004), 0, 0)))
        light.add(F.limb([(*p, 0.0022 * (1 - 0.5 * i / 24), 0.0018) for i, p in enumerate(pts)], t.pick(14, 7, 3), t.pick(6, 4, 4), side=tuple(FORE), nose=1), None, "glow_white",
                  keep=True)


def rib(t, part, k):
    """Flared collar, open at the keel, with a crest on its back; every one a size larger than the one behind it."""
    z, r = RIBS[k]
    size = r / 0.059
    part.add(F.arc_limb((0, AXIS, z), (0, 0, 1), r, -52, 232, t.pick(36, 13, 6), t.pick(12, 6, 4), lambda s: (0.0050 + 0.0150 * math.sin(math.pi * s) ** 0.7) * (0.55 + 0.45 * size),
                        lambda s: 0.0030 + 0.0016 * math.sin(math.pi * s), e=2.2, ref=(1, 0, 0), nose=t.pick(2, 1, 0), tilt=24.0,
                        lift=lambda s: size * (0.0060 * math.exp(-((s - 0.5) / 0.09) ** 2) + 0.0040 * math.sin(math.pi * s)),
                        drift=lambda s: -0.0090 * size * math.sin(math.pi * s) ** 2), None, "mond_perle", keep=True)


# ------------------------------------------------------------------ cage and singularity
def ring(t, part, name):
    r, hh, hw, pieces = RINGS[name]
    if t.lod == 2:
        part.add(F.arc_limb(C, (0, 0, 1), r, 0, 360, 12, 4, hw, hh, ref=(0, 1, 0)), None, "mond_perle", keep=True)
        return
    part.add(F.arc_limb(C, (0, 0, 1), r, 0, 360, t.pick(48, 20, 0), t.pick(6, 4, 0), 0.0036, 0.0030, ref=(0, 1, 0)), None, "glow_white", keep=True)
    step = 360 / pieces
    for i in range(pieces):
        a = step * i + 6
        part.add(F.arc_limb(C, (0, 0, 1), r, a, a + step - 12, {3: t.pick(16, 6, 0), 4: t.pick(13, 4, 0), 5: t.pick(11, 3, 0)}[pieces], t.pick(12, 6, 0),
                            lambda s: hw * (0.62 + 0.38 * math.sin(math.pi * s) ** 0.7), lambda s: hh * (0.80 + 0.20 * math.sin(math.pi * s)), e=2.6, ref=(0, 1, 0),
                            nose=t.pick(2, 1, 0)), None, "mond_perle", keep=True)


def singularity(t, ball, photon, disc):
    n = t.pick(30, 16, 9)
    ball.add(K.geo_ellipsoid(BALL, BALL, BALL, n, n // 2), Matrix.Translation(C), "mond_leere", keep=True)
    photon.add(F.arc_limb(C, SIGHT, 0.0672, 0, 360, t.pick(48, 22, 10), t.pick(6, 4, 4), 0.0016, 0.0026), None, "glow_white", keep=True)
    if t.lod == 2:
        disc.add(F.arc_limb(C, TILT, 0.0830, 0, 360, 10, 4, 0.0012, 0.0060), None, "glow_white", keep=True)
        return
    # one band of three comets: the steps in its width make the turning visible

    def width(s):
        x = (3 * s) % 1.0
        return 0.0013 + 0.0078 * (1 - x) ** 0.8 * F.smooth(x / 0.09)
    disc.add(F.arc_limb(C, TILT, 0.0832, 0, 360, t.pick(78, 27, 0), t.pick(6, 4, 0), 0.0013, width), None, "glow_white", keep=True)


def debris(t, part):
    """Three arms of shards that spiral in; drawn at half their size, which keeps them inside the sphere."""
    rng = random.Random(5)
    x = TILT.orthogonal().normalized()
    y = TILT.cross(x)
    count = t.pick(16, 7, 0)
    for arm in range(3):
        for i in range(count):
            s = i / (count - 1)
            a = math.tau * (arm / 3 + 0.62 * s)
            r = F.lerp(0.024, 0.080, s)
            d = x * math.cos(a) + y * math.sin(a)
            size = F.lerp(0.0045, 0.0085, s) * rng.uniform(0.8, 1.2)
            m = Matrix.Translation(C) @ Matrix.Scale(0.5, 4) @ F.look(d * r + TILT * rng.uniform(-0.013, 0.013) * s, TILT.cross(d) - d * 0.5, TILT)
            part.add(K.geo_gem(size * 0.45, size * 1.1, size * 1.9, 4), m, "glow_white", keep=True)


def shock(t, part):
    m = Matrix.Translation(C) @ Matrix.Scale(SMALL, 4)
    part.add(K.geo_lathe_z([(0.066, -0.0050), (0.077, -0.0015), (0.085, 0.0040), (0.076, 0.0045)], t.pick(40, 20, 0), closed=True), m, "glow_white", keep=True)


# ------------------------------------------------------------------ build
def shape(t):
    body = t.part("Gehaeuse")
    light = t.part("Leitung", tuple(C))
    screw = t.part("Wendel", (0.0, AXIS, 0.022))
    pupil = t.part("Pupille", tuple(EYE - Vector((0, 0, 0.0088))))
    crescent(t, body, light)
    spine(t, body, light, screw)
    eye(t, body, light, pupil)
    grip(t, body, light)
    for name, sign in (("Horn_Oben", 1), ("Horn_Unten", -1)):
        horn(t, t.part(name, tuple(HINGE[name])), sign)
    for k in range(4):
        rib(t, t.part(f"Rippe_{k + 1}", (0.0, AXIS, RIBS[k][0])), k)
    for name in ("Reif_Aussen", "Reif_Mitte", "Reif_Innen"):
        ring(t, t.part(name, tuple(C)), name)
    singularity(t, t.part("Kugel", tuple(C)), t.part("Photonenring", tuple(C)), t.part("Akkretion", tuple(C)))
    if t.lod < 2:
        debris(t, t.part("Einfall", tuple(C)))
        shock(t, t.part("Stoss", tuple(C)))


# frame 192 = the throw, 24 frames a second
SHOTS = (("oben", dict(yaw=0.0, pitch=80.0, frame=30)), ("vorne", dict(yaw=180.0, pitch=4.0, frame=30)), ("hinten", dict(yaw=2.0, pitch=12.0, frame=30)),
         ("links", dict(yaw=90.0, pitch=4.0, frame=30)), ("rechts", dict(yaw=-90.0, pitch=4.0, frame=30)), ("unten", dict(yaw=60.0, pitch=-35.0, frame=30)),
         ("wurf_seite", dict(yaw=90.0, pitch=6.0, frame=196)), ("wurf_vorne", dict(yaw=145.0, pitch=16.0, frame=196)),
         ("leer", dict(yaw=55.0, pitch=16.0, frame=225)), ("laden", dict(yaw=55.0, pitch=16.0, frame=290)))
AUDIT_ALLOW = (
    ("float", "Einfall", "Einfall", None, 0, "free shards of matter on their way into the sphere, drawn inside it at rest"),
    ("motion", "Kugel", "Einfall", None, 0, "matter that rains into the sphere, light without a body"),
    ("motion", "Einfall", "*", None, 0, "matter that rains into the sphere and passes through it, light without a body, gone when the tool is loaded"),
    ("group", "Einfall", "*", None, 0, "matter that rains into the sphere through disc and rings, light without a body"),
    ("group", "Stoss", "*", None, 0, "shock ring of the throw, runs out through the rings, light without a body"),
    ("motion", "Stoss", "*", None, 0, "shock ring of the throw, runs out through the rings, light without a body"),
)
AUDIT_GROUPS = ({"name": "Takt", "poses": tuple({"frame": f} for f in (24, 48, 72, 96, 120, 144, 168, 193, 194, 195, 196, 198, 200, 203, 206, 210, 215, 222, 240, 260, 290, 330, 370))},)


def pearl_hue(p, n, c):
    f = 0.5 + 0.5 * math.sin(2.6 * n.x + 2.4 * n.y - 1.8 * n.z + 15 * p.z)
    return FROST.lerp(VIOLET, 0.34 * f * f)


def black_hue(p, n, c):
    f = 0.5 + 0.5 * math.sin(3.0 * n.y - 2.2 * n.x + 1.4 * n.z + 11 * p.y)
    return c.lerp(Vector((0.17, 0.10, 0.27)), 0.75 * f)


def build():
    t = K.Tool(NAME, CATEGORY, "Singularitaets-Werfer v5: Obsidiansichel um eine schwarze Kugel, drei Kreiselringe richten sich zum Wurf aus und fahren als "
                               "Lauf nach vorn, Rippen mit Lichtwendel, Ladeauge am Heck, Pivot = Griffmitte, +Z.")
    t.size = 0.7
    t.build_levels(shape, BUDGET)
    F.tint(t, {"mond_perle": pearl_hue, "mond_obsidian": black_hue})
    for name, rough, shine in (("mond_obsidian", 0.22, 0.5), ("mond_leere", 0.9, 0.05)):        # preview only
        node = t.material(name).node_tree.nodes["Principled BSDF"]
        node.inputs["Roughness"].default_value, node.inputs["Specular IOR Level"].default_value = rough, shine
    if not globals().get("NO_TAKE"):
        F.Rig(t, RIG, PROFILE, RECHARGE).take(192, 36, 192 + 200, "SingularitaetsWerfer")
    return t
