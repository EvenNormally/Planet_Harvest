"""11 Singularitaets-Werfer (AlienTool_SingularityLauncher) v4: a heavy two-handed thrower that carries a black hole.

Alien-Tech after the Art Bible (organic, crystalline, nothing bolted, one accent: white on black = AlienToolFx.Accent).
An obsidian body of overlapping scales, like the back of an armadillo, hovers around a white light core that shines
through every gap. Three pearl tusks reach forward out of a floating collar and hold a cage of three nested rings
without touching it; in its middle hangs a black ball with a bright halo and a tilted disc of light. A crescent keel
sweeps from the pommel to the collar and carries the second grip. The rear ends in an eye that repeats the motif
(black ball, white ring): the charge display the player looks at.

Unity space, metres, +Z = throw direction, pivot = middle of the grip axis. Moving parts, pivots, axes and channels are
those of v3 (the game reads them from ToolRigs.cs), all on the cage centre unless noted:
  Ring_Aussen   horizontal ring, rolls about +Z
  Ring_Mitte    front-facing ring, child of Ring_Aussen, tumbles about X
  Ring_Innen    side ring, child of Ring_Mitte, tumbles about Y
  Kugel         black singularity (scale: gone at the throw, grows back over the cooldown)
  Kugel_Halo    inverted glow shell behind the ball = white rim from every side, plus the disc of light (scale + glow)
  Ladering      floating petals in front of the emitter (pivot on the emitter axis), spin while recharging
  Ladering_Licht  glow dashes between the petals (child), charge lights
  Ladeleuchten  static charge lights: light core below the scales, emitter lens, rear eye, beads in the tusks
"""
import math

import bmesh
from mathutils import Matrix, Vector

import werkzeug_kit as K
from t10_nanit_schwarm import add, frame_from, pillow, round_profile, shimmer, spline

NAME = "AlienTool_SingularityLauncher"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienSingularityLauncher"

VIEWS = (("1_vorne-schraeg", 130.0, 18.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 25.0, 25.0))

ALIEN = getattr(K, "ALIEN", 10)
K.PALETTE.update({
    "werfer_perle": ((0.96, 0.93, 0.92), ALIEN),            # tusks, rings, keel
    "werfer_schwarz": ((0.105, 0.095, 0.150), K.GLASS),     # obsidian scales: polished
    "werfer_griff": ((0.085, 0.080, 0.115), K.JOINT),       # grips
    "werfer_leere": ((0.010, 0.010, 0.016), K.MATTE),       # the singularity, emitter dish, rear eye
    "glow_white": ((0.98, 0.97, 1.00), K.CRYSTAL),
})

# ---- contract (v3)
OLD_SIZE = (0.295, 0.463, 0.776)
SLOTS_MAX = 4
BUDGET = (25000, 8000, 2000)
CAGE = Vector((0.0, 0.165, 0.520))     # centre of the cage and the singularity
EMIT = Vector((0.0, 0.165, 0.347))     # pivot of the Ladering on the emitter axis
CAP = Vector((0.0, 0.183, -0.080))     # rear eye
PIVOTS = {"Ladeleuchten": tuple(CAP), "Ladering": tuple(EMIT), "Ladering_Licht": tuple(EMIT)}
PIVOTS.update({n: tuple(CAGE) for n in ("Ring_Aussen", "Ring_Mitte", "Ring_Innen", "Kugel", "Kugel_Halo")})

BALL_R, HALO_R = 0.050, 0.0600
DISC = (0.0625, 0.0740)
# nested rings (inner radius, outer radius, width): each sweeps a ball that fits into the next one
INNEN = (0.0800, 0.0915, 0.0180)
MITTE = (0.0955, 0.1080, 0.0240)
AUSSEN = (0.1120, 0.1300, 0.0340)
SHOTS = (("wurf_ringe", dict(yaw=125, pitch=15, frame=292)), ("laden", dict(yaw=125, pitch=15, frame=360)))

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
RECHARGE = 8.0                          # MiningTools: Singularitaets-Werfer cooldown (charge source runs over it)
# shot: the rings snap into one plane right at the throw (0.12 s) and fall back into their tumble over 0.8 s
PROFILE = {"spin_up": 0.4, "spin_down": 1.0, "hold": 0.3, "shot_rise": 0.12, "shot_fall": 0.8}
# longest dimension 0.775 m -> 0.44 m in the hand like the old model
HAND = {"scale": 0.567}
IDLE_SPIN = 30.0                        # deg/s roll of the outer ring while held (one turn per idle loop)
RIG = [
    # outer ring rolls slowly about the throw axis and stops while the shot envelope is up
    {"part": "Ring_Aussen", "kind": "spin", "by": "shot", "axis": [0, 0, 1], "idle": IDLE_SPIN, "work": 0.0},
    # middle and inner ring tumble about their hinges; at the throw they swing into the outer ring's plane
    {"part": "Ring_Mitte", "kind": "swing", "by": "shot", "axis": [1, 0, 0], "idle": 0.0, "work": 90.0,
     "pulse_idle": 55.0, "pulse_work": 0.0, "hz_idle": 1 / 6, "hz_work": 1 / 6},
    {"part": "Ring_Innen", "kind": "swing", "by": "shot", "axis": [0, 1, 0], "idle": 0.0, "work": 90.0,
     "pulse_idle": 70.0, "pulse_work": 0.0, "hz_idle": 0.25, "hz_work": 0.25},
    # the singularity is there when loaded, vanishes at the throw and grows back over the cooldown, breathing a little
    {"part": "Kugel", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0,
     "pulse_idle": 0.0, "pulse_work": 0.035, "hz_idle": 0.75, "hz_work": 0.75},
    {"part": "Kugel_Halo", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0,
     "pulse_idle": 0.0, "pulse_work": 0.06, "hz_idle": 0.75, "hz_work": 0.75},
    {"part": "Kugel_Halo", "kind": "glow", "by": "charge", "idle": 4.0, "work": 2.6, "pulse_idle": 0.0,
     "pulse_work": 0.5, "hz_idle": 0.75, "hz_work": 0.75},
    # holder in charge mode: the emitter ring whirls right after the throw and slows down as the charge fills,
    # the charge lights go dark at the throw and glow up (flickering) until the next singularity is ready
    {"part": "Ladering", "kind": "spin", "by": "charge", "axis": [0, 0, 1], "idle": 300.0, "work": 15.0},
    {"part": "Ladering_Licht", "kind": "glow", "by": "charge", "idle": 0.5, "work": 2.4, "pulse_idle": 0.4,
     "pulse_work": 0.25, "hz_idle": 1.6, "hz_work": 0.35},
    {"part": "Ladeleuchten", "kind": "glow", "by": "charge", "idle": 0.5, "work": 2.4, "pulse_idle": 0.4,
     "pulse_work": 0.25, "hz_idle": 1.6, "hz_work": 0.35},
]



# ------------------------------------------------------------------ the body
HULL = [(-0.100, 0.1850, 0.055), (-0.060, 0.1835, 0.069), (0.000, 0.1820, 0.082), (0.080, 0.1790, 0.095),
        (0.170, 0.1730, 0.107), (0.250, 0.1685, 0.112), (0.330, 0.1650, 0.105)]
TALL = 1.10                              # the hull is a little higher than wide


def hull(z):
    """(centre height, radius) of the hull at z."""
    z = min(HULL[-1][0], max(HULL[0][0], z))
    for (z0, y0, r0), (z1, y1, r1) in zip(HULL, HULL[1:]):
        if z <= z1:
            f = (z - z0) / (z1 - z0)
            f = f * f * (3 - 2 * f) * 0.35 + f * 0.65
            return y0 + (y1 - y0) * f, r0 + (r1 - r0) * f
    return HULL[-1][1:]


def on_hull(z, deg, lift=0.0):
    """Point on the hull at azimuth deg (0 = right, 90 = top) and its outward normal."""
    y, r = hull(z)
    a = math.radians(deg)
    d = Vector((math.cos(a), math.sin(a) * TALL, 0))
    slope = (hull(z + 0.004)[1] - hull(z - 0.004)[1]) / 0.008
    n = Vector((math.cos(a), math.sin(a) / TALL, -slope)).normalized()
    return Vector((0, y, z)) + d * r + n * lift, n


def light_core(t, lights):
    """White core below the scales; only the gaps show it."""
    zs = t.pick([-0.044, -0.02, 0.03, 0.09, 0.17, 0.262], [-0.044, 0.02, 0.12, 0.262], [-0.044, 0.262])
    n = t.pick(24, 14, 8)
    rings = [[tuple(on_hull(z, 360 * k / n, -0.0150)[0]) for k in range(n)] for z in zs]
    add(lights, K.geo_loft(rings), None, "glow_white", keep=True)


# rear end and front end of a scale (z), the lift of its rear edge over the next one
TIERS = ((0.190, 0.335, 0.0170), (0.066, 0.214, 0.0160), (-0.058, 0.090, 0.0130))


def scales(t, body):
    """Three tiers of obsidian scales: a back plate with a pointed rear edge and two flank plates each. Every tier lifts
    its rear edge over the next one, so the light core shows from behind."""
    for i, (z0, z1, lift) in enumerate(TIERS):
        for mid, half, point in ((90, 50, 0.034), (-10, 46, 0.018), (190, 46, 0.018)):
            def surf(u, v, z0=z0, z1=z1, lift=lift, mid=mid, half=half, point=point):
                s = 2 * v - 1
                rear = z0 - point * (1 - abs(s) ** 1.6) + 0.008
                z = z1 + (rear - z1) * u
                wide = half * (1 - 0.05 * u ** 3)
                p, n = on_hull(z, mid + wide * s, 0.001 + lift * u ** 1.5)
                return p, n + Vector((0, 0, -0.35 * u * lift / 0.013))
            ridge = 0.0055 if mid == 90 else 0.0
            pillow(body, surf, 0.0115, t.pick(6, 3, 2), t.pick(8, 4, 2) if mid == 90 else t.pick(6, 3, 2), "werfer_schwarz",
                   rim=(0.07, 0.07), steps=t.pick(2, 1, 1), keep=True,
                   relief=lambda u, v, ridge=ridge: ridge * math.exp(-((v - 0.5) / 0.05) ** 2) * u)
        if i == 0:                                               # one long belly plate, the grips grow through it
            pillow(body, lambda u, v: on_hull(0.325 - 0.375 * u, 270 + 64 * (v - 0.5) * (1 - 0.25 * u * u), 0.0), 0.0100,
                   t.pick(5, 3, 2), t.pick(4, 2, 1), "werfer_schwarz", rim=(0.04, 0.12), steps=t.pick(2, 1, 1), keep=True)
        # pearl drop riding on the back, larger towards the front
        size = (1.0, 0.86, 0.72)[i]

        def drop(u, v, z0=z0, z1=z1, size=size, lift=lift):
            s = 2 * v - 1
            w = 21 * size * math.sin(math.pi * min(1.0, 0.10 + 0.86 * u ** 0.75)) ** 0.9
            z = z1 - 0.030 - 0.086 * size * u
            p, n = on_hull(z, 90 + w * s, 0.0145 + lift * ((z1 - z) / (z1 - z0)) ** 1.5 + 0.007 * u)
            return p, n
        pillow(body, drop, 0.0110, t.pick(6, 3, 2), t.pick(3, 2, 1), "werfer_perle", rim=(0.10, 0.20), steps=t.pick(2, 1, 1),
               keep=True)


def emitter(t, body, lights, ring, light):
    """Concave black dish with a white lens, in front of it the floating petals of the Ladering."""
    m = Matrix.Translation((0, EMIT.y, 0))
    prof = [(0.0, 0.2960), (0.030, 0.2985), (0.055, 0.3060), (0.078, 0.3180), (0.092, 0.3310), (0.098, 0.3390), (0.1035, 0.3400),
            (0.1060, 0.3340), (0.1060, 0.3000), (0.0, 0.2700)]
    if t.lod == 2:
        prof = [prof[k] for k in (0, 3, 5, 7, 8, 9)]
    add(body, K.geo_lathe_z(prof, t.pick(40, 20, 10)), m, "werfer_leere", keep=True)
    add(lights, K.geo_lathe_z([(0, 0.290), (0.026, 0.2985), (0.021, 0.3060), (0.012, 0.3100), (0, 0.3112)], t.pick(24, 14, 8)), m,
        "glow_white", keep=True)
    if t.lod == 2:                                               # far away: one ring instead of petals
        add(ring, K.geo_lathe_z([(0.0745, 0.341), (0.0945, 0.348), (0.0880, 0.354), (0.0745, 0.349)], 12, closed=True), m,
            "werfer_perle", keep=True)
    for k in range(6):
        mid = 60 * k + 30

        def petal(u, v, mid=mid):
            a = math.radians(mid + (u - 0.5) * 47)
            d = Vector((math.cos(a), math.sin(a), 0))
            r = 0.0745 + 0.0200 * v
            return Vector((0, EMIT.y, EMIT.z - 0.006 + 0.010 * v + 0.004 * (u - 0.5))) + d * r, Vector((0, 0, 1)) - d * 0.5
        if t.lod < 2:
            pillow(ring, petal, 0.0080, t.pick(4, 2, 2), 1, "werfer_perle", rim=(0.12, 0.30), steps=t.pick(2, 1, 1),
                   keep=True)
        a = math.radians(60 * k)
        d = Vector((math.cos(a), math.sin(a), 0))
        add(light, K.geo_ellipsoid(0.0026, 0.0095, 0.0026, t.pick(8, 5, 3), t.pick(6, 4, 2)),
            frame_from(Vector((0, EMIT.y, EMIT.z)) + d * 0.0850, d.cross(Vector((0, 0, -1))), d, (0, 0, 1)), "glow_white", keep=True)


def rear_eye(t, body, lights):
    """Charge display at the back: a black ball in a white ring inside a floating pearl iris."""
    m = K.axis_frame((CAP.x, CAP.y + 0.0018, 0.0), (0, 0, -1)) @ Matrix.Diagonal((1.0, TALL, 1.0, 1.0))
    add(body, K.geo_lathe_z([(0, 0.060), (0.0600, 0.060), (0.0600, 0.0850), (0.0500, 0.0905), (0, 0.0905)], t.pick(36, 20, 10)), m,
        "werfer_leere", keep=True)
    n = t.pick(30, 18, 10)
    add(lights, K.geo_lathe_z(round_profile([(0.0340, 0.088), (0.0425, 0.088), (0.0425, 0.0955), (0.0340, 0.0955)], 0.003,
                                            t.pick(3, 1, 1)) if t.lod < 2 else [(0.0340, 0.090), (0.0425, 0.090), (0.0380, 0.0960)], n, closed=True), m, "glow_white", keep=True)
    r = 0.0270
    k = t.pick(8, 5, 3)
    add(body, K.geo_lathe_z([(0, 0.0860), (r, 0.0880)] + [(r * math.cos(math.pi / 2 * i / k), 0.0880 + 0.0190 * math.sin(math.pi / 2 * i / k))
                                                          for i in range(1, k)] + [(0, 0.1070)], n), m, "werfer_leere", keep=True)
    for i in range(3):                                           # iris in three pieces, gaps where the tusks sit in front
        mid = 90 + 120 * i

        def iris(u, v, mid=mid):
            a = math.radians(mid + (u - 0.5) * 108)
            d = Vector((math.cos(a), math.sin(a) * TALL, 0))
            return Vector((0, CAP.y + 0.0018, -0.0790 - 0.0110 * (1 - v))) + d * (0.0530 + 0.0190 * v), \
                Vector((0, 0, -1)) + d * 0.75
        pillow(body, iris, 0.0110, t.pick(9, 5, 3), 1, "werfer_perle", rim=(0.06, 0.32), steps=t.pick(2, 1, 1),
               keep=True)


# ------------------------------------------------------------------ collar and tusks
def blade(t, part, path, width, thick, n, sides, color, e=2.2, side=(1, 0, 0)):
    """Rounded blade along `path`: width along `side`, thickness across; both are lists over the control points. The ends
    close in a round nose."""
    line = spline(path, n)
    prof = spline([Vector((w, h, 0)) for w, h in zip(width, thick)], n)
    side = Vector(side).normalized()
    rings = []
    for i, p in enumerate(line):
        tan = (line[min(i + 1, n)] - line[max(i - 1, 0)]).normalized()
        a = (side - tan * side.dot(tan)).normalized()
        b = tan.cross(a)
        hw, hh = max(1e-4, prof[i].x), max(1e-4, prof[i].y)
        ends = ((1.0, 0.0),)
        nose = t.pick((0.38, 0.82), (0.65,), ())
        reach = min(hw, hh)
        if i == 0:
            ends = tuple((f, -reach * math.sqrt(1 - f * f)) for f in nose) + ends
        elif i == n:
            ends = ends + tuple((f, reach * math.sqrt(1 - f * f)) for f in reversed(nose))
        if t.lod == 2 and i in (0, n):                           # no round nose: a longer, slightly drawn-in end
            ends = ((0.85, reach * (-0.7 if i == 0 else 0.7)),)
        for f, along in ends:
            ring = []
            for k in range(sides):
                w = 2 * math.pi * k / sides
                c, s = math.cos(w), math.sin(w)
                ring.append(p + tan * along + a * (hw * f * math.copysign(abs(c) ** (2 / e), c))
                            + b * (hh * f * math.copysign(abs(s) ** (2 / e), s)))
            rings.append(ring)
    add(part, K.geo_loft(rings), None, color, keep=True)


# (distance from the axis, z) of a tusk; it keeps clear of the ball the outer ring sweeps (0.135 m around the cage)
TUSK = [(0.1180, 0.2820), (0.1420, 0.3260), (0.1580, 0.3800), (0.1600, 0.4600), (0.1520, 0.5260), (0.1350, 0.5820),
        (0.1080, 0.6260)]


def tusks(t, body, lights):
    for deg in (90, 210, 330):
        a = math.radians(deg)
        d = Vector((math.cos(a), math.sin(a), 0))
        across = Vector((-math.sin(a), math.cos(a), 0))
        at = [Vector((0, CAGE.y, z)) + d * r for r, z in TUSK]
        blade(t, body, at[:3], [0.0150, 0.0230, 0.0200], [0.0100, 0.0140, 0.0125], t.pick(6, 3, 2), t.pick(14, 8, 5), "werfer_perle",
              side=across)
        rest = [at[2] + (at[3] - at[2]) * 0.30] + at[3:]
        blade(t, body, rest, [0.0190, 0.0175, 0.0140, 0.0095, 0.0022], [0.0120, 0.0110, 0.0090, 0.0065, 0.0020],
              t.pick(14, 7, 3), t.pick(14, 8, 5), "werfer_perle", side=across)
        # bead of light floating in the joint
        gap = at[2] + (at[3] - at[2]) * 0.03
        gap = (gap + rest[0]) / 2 + Vector((0, 0, 0.002))
        add(lights, K.geo_ellipsoid(0.0145, 0.0085, 0.0050, t.pick(14, 8, 5), t.pick(8, 5, 3)), frame_from(gap, across, d, (0, 0, 1)),
            "glow_white", keep=True)
    # the lower tusks run out over the flanks in a long swoosh
    for sign in (-1, 1):
        ctrl = [(0.250, -27, 0.0190), (0.200, -17, 0.0230), (0.140, -7, 0.0200), (0.075, 2, 0.0190), (0.005, 9, 0.0160)]
        pts, out = [], []
        for z, deg, lift in ctrl:
            p, n = on_hull(z, deg if sign > 0 else 180 - deg, lift)
            pts.append(p)
            out.append(n)
        blade(t, body, pts, [0.0030, 0.0140, 0.0125, 0.0080, 0.0015], [0.0030, 0.0070, 0.0070, 0.0050, 0.0015], t.pick(12, 6, 3),
              t.pick(12, 7, 4), "werfer_perle", side=out[2].cross(Vector((0, 0, 1))))
    # collar: three floating arcs between the tusks
    for mid in (30, 150, 270):
        def arc(u, v, mid=mid):
            a = math.radians(mid + (u - 0.5) * 92)
            d = Vector((math.cos(a), math.sin(a) * 1.04, 0))
            w = (v - 0.5) * (0.0300 + 0.0140 * math.sin(math.pi * u))
            return Vector((0, CAGE.y, 0.3430 + w)) + d * (0.1200 + 0.10 * w), d + Vector((0, 0, 0.10))
        pillow(body, arc, 0.0150, t.pick(10, 5, 3), t.pick(2, 1, 1), "werfer_perle", rim=(0.07, 0.28), steps=t.pick(2, 1, 1),
               keep=True)


# ------------------------------------------------------------------ grips and keel
GRIP_U = Vector((0.0, 0.956, 0.294))     # up along the grip axis (top leans forward)
GRIP_F = Vector((0.0, -0.294, 0.956))    # forward, perpendicular to the axis


def grips(t, body):
    # main grip through the origin
    ts = [0.100, 0.075, 0.045, 0.015, -0.015, -0.045, -0.068, -0.082]
    hw = [0.0340, 0.0310, 0.0300, 0.0320, 0.0300, 0.0318, 0.0300, 0.0250]
    hd = [0.0460, 0.0390, 0.0370, 0.0400, 0.0370, 0.0395, 0.0370, 0.0310]
    blade(t, body, [GRIP_U * k for k in ts], hw, hd, t.pick(20, 8, 3), t.pick(18, 10, 6), "werfer_griff", e=2.4)

    def strap(u, v):
        k = 0.066 - 0.134 * u
        a = math.radians(62) * (2 * v - 1) * (0.70 + 0.30 * math.sin(math.pi * (0.2 + 0.7 * u)))
        d = Vector((math.sin(a) * 0.0385, 0, 0)) - GRIP_F * (math.cos(a) * 0.0475)
        return GRIP_U * k + d, Vector((math.sin(a) / 0.0385, 0, 0)) - GRIP_F * (math.cos(a) / 0.0475)
    pillow(body, strap, 0.0085, t.pick(7, 3, 2), t.pick(6, 4, 2), "werfer_perle", rim=(0.07, 0.14), steps=t.pick(2, 1, 1), keep=True)
    # keel: pommel crescent, second grip, front crescent that points at the collar
    yz = [(-0.0960, -0.0300), (-0.1040, 0.0150), (-0.1000, 0.0650), (-0.0800, 0.1080), (-0.0640, 0.1300)]
    blade(t, body, [Vector((0, y, z)) for y, z in yz], [0.0260, 0.0230, 0.0180, 0.0165, 0.0190], [0.0100, 0.0110, 0.0100, 0.0110, 0.0150],
          t.pick(13, 7, 3), t.pick(14, 8, 5), "werfer_perle")
    yz = [(-0.0510, 0.1470), (-0.0360, 0.1650), (-0.0200, 0.1840), (-0.0040, 0.2030), (0.0120, 0.2220), (0.0260, 0.2380)]
    blade(t, body, [Vector((0, y, z)) for y, z in yz], [0.0220, 0.0260, 0.0245, 0.0265, 0.0250, 0.0210],
          [0.0230, 0.0275, 0.0255, 0.0275, 0.0260, 0.0220], t.pick(16, 7, 3), t.pick(18, 10, 6), "werfer_griff", e=2.3)
    yz = [(0.0370, 0.2540), (0.0400, 0.2800), (0.0330, 0.3150), (0.0150, 0.3520), (-0.0080, 0.3800)]
    blade(t, body, [Vector((0, y, z)) for y, z in yz], [0.0200, 0.0180, 0.0140, 0.0090, 0.0020], [0.0150, 0.0120, 0.0095, 0.0070, 0.0020],
          t.pick(11, 6, 3), t.pick(14, 8, 5), "werfer_perle")
    # touch lens for the throw, under the index finger
    p = GRIP_U * 0.050 + GRIP_F * 0.0375
    add(body, K.geo_ellipsoid(0.0095, 0.0150, 0.0055, t.pick(16, 10, 6), t.pick(8, 5, 3)), frame_from(p, (1, 0, 0), GRIP_U, GRIP_F),
        "glow_white", keep=t.lod < 2)


# ------------------------------------------------------------------ the cage
def arc_ring(t, part, axis, spec, color, pieces, gap, n, bulge=0.0, line=0.0):
    """Ring round `axis` in `pieces` arcs with `gap` degrees between them; bulge = how much an arc swells in its middle,
    line = width of a line of light on the outside."""
    r0, r1, width = spec
    m = K.axis_frame(CAGE, axis)
    steps = t.pick(3, 1, 1)
    span = 360 / pieces - gap
    mid, hr, hw = (r0 + r1) / 2, (r1 - r0) / 2, width / 2
    if gap <= 0:
        prof = round_profile([(r0, -hw), (r1, -hw), (r1, hw), (r0, hw)], hr * 0.8, t.pick(2, 1, 1))
        add(part, K.geo_lathe_z(prof if t.lod < 2 else [(r0, -hw), (r1, -hw), (r1, hw), (r0, hw)], t.pick(56, 28, 14), closed=True), m, color, keep=True)
    else:
        cut = round_profile([(-hr, -hw), (hr, -hw), (hr, hw), (-hr, hw)], hr * 0.8, t.pick(2, 1, 1))
        if t.lod == 2:
            cut = [(-hr, -hw), (hr, -hw), (hr, hw), (-hr, hw)]
        for i in range(pieces):
            c0 = 360 / pieces * (i + 0.5)
            stations = [(j / n, 1.0) for j in range(n + 1)]
            nose = [(math.sin(math.pi / 2 * k / steps), 1 - math.cos(math.pi / 2 * k / steps)) for k in range(steps)]
            tip = math.degrees(hr / mid)
            rings = []
            for u, f, off in [(0.0, max(0.12, s), -tip * (1 - c)) for s, c in nose] + [(u, f, 0.0) for u, f in stations] + \
                    [(1.0, max(0.12, s), tip * (1 - c)) for s, c in reversed(nose)]:
                a = math.radians(c0 + (u - 0.5) * (span - 2 * tip) + (-tip + -off if u == 0.0 and f < 1 else tip - off if u == 1.0 and f < 1 else 0))
                w = 1 + bulge * (math.sin(math.pi * u) - 0.5)
                rings.append([m @ Vector(((mid + x * f) * math.cos(a), (mid + x * f) * math.sin(a), y * f * w)) for x, y in cut])
            add(part, K.geo_loft(rings), None, color, keep=True)
    if line > 0:
        add(part, K.geo_lathe_z([(r1 - 0.0012, -line / 2), (r1 + 0.0012, 0.0), (r1 - 0.0012, line / 2)],
                                t.pick(56, 28, 14), closed=True), m, "glow_white", keep=True)


def cage(t, aussen, mitte, innen):
    arc_ring(t, aussen, (0, 1, 0), AUSSEN, "werfer_perle", 4, 14, t.pick(9, 4, 2), bulge=0.30)
    m = K.axis_frame(CAGE, (0, 1, 0))
    for k in range(4):                                           # beads of light in the gaps
        a = math.radians(90 * k)
        d = m.to_3x3() @ Vector((math.cos(a), math.sin(a), 0))
        add(aussen, K.geo_ellipsoid(0.0055, 0.0070, 0.0100, t.pick(8, 5, 4), t.pick(6, 4, 2)),
            frame_from(CAGE + d * 0.1210, d.cross(Vector((0, 1, 0))), d, (0, 1, 0)), "glow_white", keep=True)
    arc_ring(t, mitte, (0, 0, 1), MITTE, "werfer_schwarz", 1, 0, 0, line=0.0060)
    arc_ring(t, innen, (1, 0, 0), INNEN, "werfer_perle", 2, 16, t.pick(17, 8, 4), bulge=0.50)


def ball(t, radius, n, rings):
    return K.geo_ellipsoid(radius, radius, radius, t.pick(n, n * 5 // 8, 10), t.pick(rings, rings * 5 // 8, 5))


def singularity(t, kugel, halo):
    m = Matrix.Translation(CAGE)
    add(kugel, ball(t, BALL_R, 32, 16), m, "werfer_leere", keep=True)
    # inside-out shell: only its far half renders (Unity culls back faces), a white rim around the ball from every side
    add(halo, ball(t, HALO_R, 32, 14), m, "glow_white", keep=True)
    bmesh.ops.reverse_faces(halo.bm, faces=list(halo.bm.faces))
    tilt = K.axis_frame(CAGE, (0.30, 0.88, -0.36))
    mid = (DISC[0] + DISC[1]) / 2
    add(halo, K.geo_lathe_z([(DISC[0], 0.0), (mid - 0.002, -0.0011), (DISC[1], 0.0), (mid - 0.002, 0.0011)], t.pick(40, 20, 10), closed=True),
        tilt, "glow_white", keep=True)


# ------------------------------------------------------------------ build
def shape(t):
    body = t.part("Gehaeuse")
    lights = t.part("Ladeleuchten", tuple(CAP))
    ring = t.part("Ladering", tuple(EMIT))
    ring_light = t.part("Ladering_Licht", tuple(EMIT), parent=ring)
    light_core(t, lights)
    scales(t, body)
    emitter(t, body, lights, ring, ring_light)
    rear_eye(t, body, lights)
    tusks(t, body, lights)
    grips(t, body)
    aussen = t.part("Ring_Aussen", tuple(CAGE))
    mitte = t.part("Ring_Mitte", tuple(CAGE), parent=aussen)
    innen = t.part("Ring_Innen", tuple(CAGE), parent=mitte)
    cage(t, aussen, mitte, innen)
    singularity(t, t.part("Kugel", tuple(CAGE)), t.part("Kugel_Halo", tuple(CAGE)))


def build():
    t = K.Tool(NAME, CATEGORY, "Singularitaets-Werfer v4: schwebende Obsidianschuppen um einen weissen Lichtkern, drei Stosszaehne "
                               "halten den Ringkaefig um die schwarze Kugel, zweiter Griff im Kiel, Pivot = Griffmitte, +Z.")
    t.size = 0.7
    t.build_levels(shape)
    shimmer(t, {"werfer_perle": (((0.93, 0.78, 0.92), 0.50), ((0.76, 0.90, 0.92), 0.45)),
                "werfer_schwarz": (((0.20, 0.10, 0.27), 0.75), ((0.07, 0.14, 0.25), 0.75))})
    for name, rough, shine in (("werfer_schwarz", 0.22, 0.5), ("werfer_leere", 0.9, 0.05)):        # preview only
        node = t.material(name).node_tree.nodes["Principled BSDF"]
        node.inputs["Roughness"].default_value, node.inputs["Specular IOR Level"].default_value = rough, shine
    cull_preview(t.material("glow_white"))
    animate(t)
    return t


def cull_preview(mat):
    """Preview only: hide back faces like Unity does, or the inside-out halo would cover the black ball."""
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    side, clear, mix = (nodes.new(k) for k in ("ShaderNodeNewGeometry", "ShaderNodeBsdfTransparent", "ShaderNodeMixShader"))
    links.new(side.outputs["Backfacing"], mix.inputs[0])
    links.new(nodes["Principled BSDF"].outputs[0], mix.inputs[1])
    links.new(clear.outputs[0], mix.inputs[2])
    links.new(mix.outputs[0], nodes["Material Output"].inputs["Surface"])


# ------------------------------------------------------------------ animation: the game's rig, sampled per frame
def _ease(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3 - 2 * x)


def _weight(by, t, strike):
    since = t - strike if strike is not None and t >= strike else None
    if by == "charge":
        return 1.0 if since is None else _ease(since / RECHARGE)
    if by == "shot":
        if since is None:
            return 0.0
        rise, fall = PROFILE["shot_rise"], PROFILE["shot_fall"]
        return _ease(since / rise) if since < rise else _ease(1 - (since - rise) / fall)
    return 0.0


def simulate(frames, strike_frame):
    """Values of every RIG channel per frame, exactly like Player/ToolRig.cs (one throw at strike_frame)."""
    fps = K.FPS
    strike = strike_frame / fps
    acc = [0.0] * len(RIG)
    sub = 12
    h = 1.0 / (fps * sub)
    out = []
    for f in range(frames + 1):
        t = f / fps
        vals = []
        for c, ch in enumerate(RIG):
            if ch["kind"] == "spin":
                vals.append(acc[c])
                continue
            w = _weight(ch["by"], t, strike)
            base = ch.get("idle", 0) + (ch.get("work", 0) - ch.get("idle", 0)) * w
            pulse = ch.get("pulse_idle", 0) + (ch.get("pulse_work", 0) - ch.get("pulse_idle", 0)) * w
            vals.append(base + pulse * math.sin(2 * math.pi * (acc[c] + ch.get("phase", 0))))
        out.append(vals)
        for k in range(sub):
            tt = t + (k + 0.5) * h
            for c, ch in enumerate(RIG):
                w = _weight(ch["by"], tt, strike)
                if ch["kind"] == "spin":
                    acc[c] += (ch["idle"] + (ch["work"] - ch["idle"]) * w) * h
                else:
                    acc[c] += (ch.get("hz_idle", 0) + (ch.get("hz_work", 0) - ch.get("hz_idle", 0)) * w) * h
    return out


IDLE_END = 288              # 12 s: one roll of the outer ring, 2 / 3 tumbles of middle / inner ring, 9 breaths
THROW = IDLE_END + 1        # the throw event falls on the first frame after the loop, so Idle ends as it began
LADEN = IDLE_END + 24       # the shot envelope is over after 0.92 s
END = THROW + int(RECHARGE * K.FPS)


def animate(t):
    """Idle 0-288 (loop, frame 0 = modelled rest pose), Einsatz 288-312 (throw at 289: rings align, ball gone), Laden
    312-481 (ball grows back). The kit mirrors Unity into Blender, so key_angle(theta) shows up in Unity as
    AngleAxis(-theta): the take keys the negated rig angle, so clip and game turn the same way."""
    vals = simulate(END, THROW)
    index = {(ch["part"], ch["kind"]): c for c, ch in enumerate(RIG)}
    for f, v in enumerate(vals):
        for part, kind, axis in (("Ring_Aussen", "spin", (0, 0, 1)), ("Ring_Mitte", "swing", (1, 0, 0)),
                                 ("Ring_Innen", "swing", (0, 1, 0)), ("Ladering", "spin", (0, 0, 1))):
            t.key_angle(part, f, axis, -v[index[part, kind]])
        for part in ("Kugel", "Kugel_Halo"):
            # never exactly 0: a zero scale breaks the FBX matrix bake (Unity's rig clamps to 1e-4 as well)
            t.key_scale(part, f, max(0.002, v[index[part, "scale"]]))
    t.section("Idle", 0, True)
    t.section("Einsatz", IDLE_END, False)
    t.section("Laden", LADEN, False)
    t.end(END)
    t.name_actions("SingularitaetsWerfer")
