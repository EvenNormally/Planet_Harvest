"""08 Gravitationsgreifer (AlienTool_GravityGrapple), new design "Die gefangene Masse", accent violet.

IDEA    Gravity needs a mass that moves. The tool carries one: a heavy bead of light hangs free in the middle of three rings that
        turn inside each other like a gimbal, every ring with two mass beads of its own. Spin the rings up and the space in front of
        the tool bends towards it. Nothing hides this: the rings run in an open cage of four thin arches, and the player looks from
        behind through the cage at the bead and past it into a calyx of five leaves, the hand of the tool.
SHAPE   One stroke like a brush line: grip, neck, eye ring (Okular) towards the player, cage, hub, calyx. The outline is a globe with a
        flower in front of it, not a gun. Three concentric globes keep the rings apart (every ring stays between its two radii
        whatever its angle), so nothing can collide while they whirl.
STUFF   Deep violet mother-of-pearl for cage and leaf ribs, pale lilac leaves, champagne rings, night-dark grip, violet light.

MOTION  (input -> part)
  held       rings drift in opposite directions, the leaves breathe one after the other, light seeps from the eye to the hub
  mark       (loading, 0.8 s) rings whirl up until the beads draw circles; the bead in the middle swells; the counterweight climbs over
             the crest from the player to the hub and shows the load; the leaves spread towards the rock
  shot       (the hit) the five leaves and their claws snap into a fist round a whirl of light, the plug in small; while the
             rock flies in, the fist opens again, the whirl is reeled into the hub and the counterweight rolls home
  charge     (0 after the hit, 1 when ready again) the mass gives its light away: small and dark after the hit, then it fills up again

`mark` falls exactly as fast as `shot` rises, so parts that hold their place in both (counterweight, ring speed) pass from one to the
other without a jump.

PARTS   Gehaeuse (static) · Kardan_A > Kardan_B > Kardan_C, the nested rings, each with Perlen_A/B/C (light of its beads) · Masse ·
        Blatt_1..5 > Kralle_1..5 leaves and claws · Gegengewicht on the crest · Fangwirbel, the caught whirl · Ader_1/2/3 light from
        the eye to the hub.
Unity space, metres, +Z = working direction, origin = middle of the grip.
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K
from t08_formen import (Detail, curve, even, frame_m, geo_ball, geo_band, geo_inlay, geo_limb, geo_shard, geo_shell, geo_torus, hump, lin,
                        look_m, pick, play)

NAME = "AlienTool_GravityGrapple"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienGravityGrapple"

# ---- contract with the kit (KIT_READY.md)
OLD_SIZE = (0.312, 0.392, 0.560)     # this design; the one before was 0.364 x 0.377 x 0.508
SLOTS_MAX = 4
BUDGET = (35000, 8000, 2000)

K.PALETTE.update({
    "gg_blatt": ((0.86, 0.80, 0.97), K.ALIEN),
    "gg_blatt_tief": ((0.63, 0.53, 0.85), K.ALIEN),
    "gg_bogen": ((0.33, 0.24, 0.56), K.ALIEN),
    "gg_ring": ((0.95, 0.86, 0.78), K.ALIEN),
    "gg_nacht": ((0.11, 0.09, 0.17), K.JOINT),
    "glow_violet_hell": ((0.70, 0.50, 1.00), K.CRYSTAL),
    "glow_violet_mitte": ((0.52, 0.27, 0.97), K.CRYSTAL),
    "glow_violet_tief": ((0.34, 0.13, 0.74), K.CRYSTAL),
})

# ---- the globe
AY, CZ = 0.118, 0.155               # centre of the rings
C = Vector((0.0, AY, CZ))
R_CAGE = 0.116                      # middle line of the arches
R_A, R_B, R_C = 0.0920, 0.0745, 0.0575
X = Vector((1, 0, 0))
TILT_A, TILT_B, TILT_C = (math.radians(a) for a in (52.0, 38.0, 35.0))
A_X, A_Y = X, Vector((0, math.cos(TILT_A), math.sin(TILT_A)))
A_Z = A_X.cross(A_Y)
B_X, B_Y = A_Y, (A_X * math.cos(TILT_B) + A_Z * math.sin(TILT_B)).normalized()
B_Z = B_X.cross(B_Y)
C_X, C_Y = B_Y, (B_X * math.cos(TILT_C) + B_Z * math.sin(TILT_C)).normalized()
C_Z = C_X.cross(C_Y)

# ---- the calyx: (distance from the axis, z) of joints and lines
LEAVES = tuple(90.0 + 72.0 * i for i in range(5))
HUB_Z, HUB_R = CZ + 0.0985, 0.060
P0 = (0.0735, 0.2635)               # joint of a leaf at the hub
P1 = (0.1550, 0.4030)               # joint of the claw at the end of the leaf
LEAF = even([(0.0790, 0.2725), (0.0955, 0.2900), (0.1255, 0.3200), (0.1468, 0.3570), (0.1542, 0.3945)])
CLAW = even([(0.1552, 0.4115), (0.1540, 0.4360), (0.1468, 0.4640), (0.1315, 0.4940), (0.1120, 0.5160)])


def around(theta, r, z, s=0.0):
    """Point at distance r from the axis in the half plane theta (radians), s to the side."""
    return Vector((r * math.cos(theta) - s * math.sin(theta), AY + r * math.sin(theta) + s * math.cos(theta), z))


def tangent(theta_deg):
    """Joint axis of a leaf: a positive angle (Unity AngleAxis) opens the calyx."""
    a = math.radians(theta_deg)
    return [round(-math.sin(a), 5), round(math.cos(a), 5), 0.0]


PIVOTS = {}
for _i, _a in enumerate(LEAVES):
    PIVOTS[f"Blatt_{_i + 1}"] = tuple(around(math.radians(_a), *P0))
    PIVOTS[f"Kralle_{_i + 1}"] = tuple(around(math.radians(_a), *P1))

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
PROFILE = {"spin_up": 0.14, "spin_down": 0.9, "hold": 0.25, "shot_rise": 0.14, "shot_fall": 0.95, "mark_rise": 0.8, "mark_fall": 0.14}
HAND = {"scale": 0.80}
RECHARGE = 1.0                      # HandToolCatalog: Repeat of the grapple, for the preview take

SPREAD, SPREAD_CLAW = 13.0, 15.0    # degrees, loading
FIST, FIST_CLAW = -19.0, -16.0      # degrees, the hit
CLIMB = 104.0                       # degrees the counterweight travels over the crest
REEL = 0.132                        # metres the whirl stands in front of the hub at the hit
RIG = []
for _part, _axis, _idle, _load, _hit in (("Kardan_A", A_X, 30, 460, 640), ("Kardan_B", B_X, -30, -680, -900), ("Kardan_C", C_X, 60, 980, 1300)):
    _axis = [round(c, 5) for c in _axis]
    RIG += [{"part": _part, "kind": "spin", "by": "mark", "axis": _axis, "idle": _idle, "work": _load},
            {"part": _part, "kind": "spin", "by": "shot", "axis": _axis, "idle": 0, "work": _hit}]
for _i, _n in enumerate("ABC"):
    RIG.append({"part": f"Perlen_{_n}", "kind": "glow", "by": "drive", "idle": 1.9, "work": 4.2, "pulse_idle": 0.5, "pulse_work": 0.0,
                "hz_idle": 0.25, "hz_work": 0.25, "phase": round(_i / 3, 5)})
RIG += [
    {"part": "Masse", "kind": "scale", "by": "charge", "axis": [1, 1, 1], "idle": 0.62, "work": 1.0},
    {"part": "Masse", "kind": "scale", "by": "mark", "axis": [1, 1, 1], "idle": 1.0, "work": 1.18},
    {"part": "Masse", "kind": "glow", "by": "charge", "idle": 0.5, "work": 3.0, "pulse_idle": 0.0, "pulse_work": 0.5, "hz_idle": 0.5, "hz_work": 0.5},
]
for _i, _a in enumerate(LEAVES):
    _t, _ph = tangent(_a), round(_i / 5, 5)
    RIG += [{"part": f"Blatt_{_i + 1}", "kind": "swing", "by": "mark", "axis": _t, "idle": 0.0, "work": SPREAD, "pulse_idle": 1.3, "pulse_work": 0.4,
             "hz_idle": 0.25, "hz_work": 5.0, "phase": _ph},
            {"part": f"Blatt_{_i + 1}", "kind": "swing", "by": "shot", "axis": _t, "idle": 0.0, "work": FIST},
            {"part": f"Kralle_{_i + 1}", "kind": "swing", "by": "mark", "axis": _t, "idle": 0.0, "work": SPREAD_CLAW, "pulse_idle": 2.2, "pulse_work": 0.0,
             "hz_idle": 0.25, "hz_work": 0.25, "phase": round(_ph - 0.12, 5)},
            {"part": f"Kralle_{_i + 1}", "kind": "swing", "by": "shot", "axis": _t, "idle": 0.0, "work": FIST_CLAW}]
RIG += [
    # over the crest from the player to the hub: a positive turn about +X (Unity) tips the top forward
    {"part": "Gegengewicht", "kind": "swing", "by": "mark", "axis": [1, 0, 0], "idle": 0.0, "work": CLIMB, "pulse_idle": 1.5, "pulse_work": 0.0,
     "hz_idle": 0.25, "hz_work": 0.25},
    {"part": "Gegengewicht", "kind": "swing", "by": "shot", "axis": [1, 0, 0], "idle": 0.0, "work": CLIMB},
    {"part": "Fangwirbel", "kind": "slide", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": REEL},
    {"part": "Fangwirbel", "kind": "spin", "by": "shot", "axis": [0, 0, 1], "idle": 60, "work": 900},
    {"part": "Fangwirbel", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0},
    {"part": "Fangwirbel", "kind": "glow", "by": "shot", "idle": 2.0, "work": 4.0},
]
for _i in range(3):                 # light runs from the eye over the arches into the joints of the leaves
    RIG.append({"part": f"Ader_{_i + 1}", "kind": "glow", "by": "mark", "idle": 1.6, "work": 3.0, "pulse_idle": 0.7, "pulse_work": 1.4,
                "hz_idle": 0.25, "hz_work": 3.0, "phase": round(-0.2 * _i, 5)})

IDLE_FRAMES, AIM_FRAMES, AFTER_FRAMES = 288, 20, 34     # 12 s idle: whole turns of all rings, three breaths
STRIKE = 1 + IDLE_FRAMES + AIM_FRAMES
AUDIT_GROUPS = (
    {"name": "Laden und Schuss", "poses": tuple({"frame": f} for f in (1, 40, 80, 296, 300, 304, STRIKE, STRIKE + 1, STRIKE + 2, STRIKE + 3,
                                                                       STRIKE + 5, STRIKE + 8, STRIKE + 12, STRIKE + 16, STRIKE + 20, STRIKE + 25))},
)

# review cameras (tag, yaw, pitch)
VIEWS = (("1_vorne-schraeg", 142.0, 16.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 24.0, 26.0))
SHOTS = (("oben", dict(yaw=0, pitch=80, frame=1)), ("vorne", dict(yaw=180, pitch=4, frame=1)), ("hinten", dict(yaw=2, pitch=10, frame=1)),
         ("laden", dict(yaw=40, pitch=22, frame=STRIKE - 1)), ("schuss", dict(yaw=142, pitch=16, frame=STRIKE + 3)),
         ("schuss_hinten", dict(yaw=24, pitch=26, frame=STRIKE + 3)), ("einholen", dict(yaw=60, pitch=14, frame=STRIKE + 13)))


# ------------------------------------------------------------------ cage: eye ring, four arches, hub
def meridian(phi, side, r=R_CAGE):
    """Point on the globe: phi from the front pole (rad) to the back, side = direction away from the axis."""
    return C + Vector((0, 0, 1)) * (r * math.cos(phi)) + side * (r * math.sin(phi))


ARCHES = (Vector((0, 1, 0)), Vector((1, 0, 0)), Vector((-1, 0, 0)))
OKULAR_Z, OKULAR_R = CZ - 0.1125, 0.0285
PHI0, PHI1 = math.radians(33.0), math.radians(165.0)


def cage(body, light):
    for k, side in enumerate(ARCHES):
        crest = k == 0

        def path(t, side=side):
            return meridian(lin(PHI0, PHI1, t), side)

        def out(t):
            return Vector(path(t)) - C
        # the crest is a rail of even width for the counterweight, the side arches swell at the ring's bearings
        half = (lambda t: 0.0092) if crest else (lambda t: 0.0072 + 0.0050 * hump(t, 1.6))
        high = (lambda t: 0.0058) if crest else (lambda t: 0.0048 + 0.0012 * hump(t))
        body.add(geo_limb(path, out, half, high, rows=pick(24, 11, 7), n=pick(12, 6, 4), e0=0.02, e1=0.02, box=2.5), None, "gg_bogen")
        a, b = (0.06, 0.93) if crest else (0.05, 0.40)
        spans = ((a, b),) if crest else ((a, b), (0.62, 0.95))
        for u0, u1 in spans if Detail.lod < 2 else ():
            def line(t, s, h):
                u = lin(u0, u1, t)
                o = out(u).normalized()
                return path(u) + o * (high(u) + h) + o.cross(path(min(1.0, u + 0.01)) - path(max(0.0, u - 0.01))).normalized() * s
            light.add(geo_inlay(line, lambda t: 0.0008 + 0.0016 * hump(t, 0.6), pick(16, 7, 4)), None, "glow_violet_mitte")
    # lower arch: from the hub under the globe to the neck, it also guards the fingers
    under = even([meridian(math.radians(a), Vector((0, -1, 0))) for a in (33, 50, 70, 90, 108)] +
                 [Vector((0, 0.0230, 0.0830)), Vector((0, 0.0420, 0.0540)), Vector((0, 0.0640, 0.0300))])
    body.add(geo_limb(lambda t: curve(under, t), lambda t: Vector(curve(under, t)) - C, lambda t: 0.0058 + 0.0030 * hump(t), lambda t: 0.0050,
                      rows=pick(24, 11, 6), n=pick(12, 6, 4), e0=0.02, e1=0.02, box=2.4), None, "gg_bogen")
    # bearings of the outer ring: a shell with a drop of light
    for s in (-1, 1):
        m = look_m(C + X * (s * R_CAGE), X * s, (0, 0, 1))
        body.lathe(m, [(0.0, -0.0095), (0.0065, -0.0095), (0.0100, -0.0070), (0.0135, 0.0010), (0.0128, 0.0070), (0.0100, 0.0105), (0.0076, 0.0100),
                       (0.0060, 0.0075), (0.0, 0.0070)], "gg_blatt_tief", n=pick(20, 20, 16))
        light.add(geo_ball(0.0062, pick(14, 8, 5), pick(8, 4, 3), (1, 1, 0.8)), m @ Matrix.Translation((0, 0, 0.0080)), "glow_violet_hell")
    # hub: the ring that carries the calyx, waisted between the joints
    hub = Matrix.Translation((0, AY, HUB_Z)) @ Matrix.Rotation(math.pi / 2, 4, 'Z')
    body.add(geo_band(HUB_R, lambda a: 0.0062 + 0.0018 * math.cos(5 * a), lambda a: 0.0068 + 0.0012 * math.cos(5 * a), pick(45, 25, 15), pick(10, 5, 4), 2.5), hub,
             "gg_blatt_tief")
    if Detail.lod < 1:
        # electrodes: five thorns between the leaves bend from the hub to one point in front of the mass
        for a in LEAVES:
            th = math.radians(a + 36.0)
            line = [(0.0, around(th, 0.0580, HUB_Z + 0.0020)), (0.5, around(th, 0.0400, HUB_Z + 0.0110)), (1.0, around(th, 0.0215, HUB_Z + 0.0270))]
            body.add(geo_limb(lambda t: curve(line, t), lambda t: around(th, 1, 0) - around(th, 0, 0) + Vector((0, 0, 1)),
                              lambda t: 0.0044 * (1 - t) ** 0.7 + 0.0008, lambda t: 0.0036 * (1 - t) ** 0.7 + 0.0007, rows=pick(8, 5, 3), n=pick(8, 4, 4),
                              e0=0.04, e1=0.04), None, "gg_ring")


def okular(body, light):
    """The eye towards the player: one looks through it at the mass."""
    m = Matrix.Translation((0, AY, OKULAR_Z))
    body.add(geo_band(OKULAR_R, lambda a: 0.0070, lambda a: 0.0078, pick(40, 20, 10), pick(10, 6, 4), 2.4), m, "gg_blatt_tief")
    light.add(geo_torus(OKULAR_R - 0.0066, 0.0016, 0.0022, pick(40, 20, 10), pick(6, 4, 4)), m, "glow_violet_hell")
    if Detail.lod < 1:
        # shells lie round the rim like lashes
        for i in range(pick(8, 4, 0)):
            a = math.radians(22.5 + 45 * i * pick(1, 2, 1))
            o = Vector((math.cos(a), math.sin(a), 0))
            side = Vector((-o.y, o.x, 0))
            base = Vector((0, AY, OKULAR_Z - 0.0062)) + o * OKULAR_R
            body.add(geo_limb(lambda t: base + side * (0.0105 * (2 * t - 1)) + o * (0.0018 - 0.0022 * (2 * t - 1) ** 2), lambda t: Vector((0, 0, -1)),
                              lambda t: 0.0006 + 0.0042 * hump(0.04 + 0.92 * t, 0.7), lambda t: 0.0030, lambda t: 0.0024, rows=pick(8, 5, 3), n=pick(8, 4, 4),
                              e0=0.05, e1=0.05), None, "gg_blatt")


# ------------------------------------------------------------------ gimbal
def pin(part, axis, r0, r1, radius, color):
    """Bearing pins on both ends of an axis, from the ring outwards."""
    for s in (-1, 1):
        part.lathe(look_m(C, axis * s, C_Z), [(0.0, r0), (radius * 1.2, r0), (radius * 1.2, r0 + 0.35 * (r1 - r0)), (radius, r0 + 0.6 * (r1 - r0)),
                                              (radius, r1), (0.0, r1)], color, n=12)


def ring(part, beads, fx, fy, R, rad, axi, bead, at, size):
    """One ring in the plane fx-fy: broad at its bearings, slim where the beads sit; every bead of light is held by two collars."""
    m = frame_m(C, fx, fy, fx.cross(fy))
    part.add(geo_band(R, lambda a: rad, lambda a: axi * (0.70 + 0.30 * math.cos(4 * a)), pick(size, 24, 14), pick(10, 6, 4), 2.6),
             m, "gg_ring")
    if Detail.lod < 2:
        # a dark band on the outer face gives the turning ring something to read
        for q in range(pick(4, 2, 0)):
            a0 = math.pi / 2 * q

            def band(t, s, h):
                w = a0 + lin(-0.44, 0.44, t)
                return Vector(((R + rad + h) * math.cos(w), (R + rad + h) * math.sin(w), s))
            part.add(geo_inlay(band, lambda t: axi * (0.12 + 0.40 * hump(t, 0.8)), pick(12, 5, 3), 0.0010, 0.0016), m, "gg_bogen")
    for s in at:
        p = Vector((R * math.cos(s), R * math.sin(s), 0))
        t = Vector((-math.sin(s), math.cos(s), 0))
        beads.add(geo_ball(bead, pick(14, 8, 5), pick(9, 5, 3)), m @ look_m(p, t, (0, 0, 1)), "glow_violet_hell")
        if Detail.lod < 1:
            for d in (-1, 1):
                part.add(geo_torus(bead * 0.66, 0.0018, 0.0020, 16, 6), m @ look_m(p + t * (d * bead * 0.80), t, (0, 0, 1)), "gg_bogen")


def gimbal(t, body):
    a = t.part("Kardan_A", tuple(C))
    pa = t.part("Perlen_A", tuple(C), parent=a)
    b = t.part("Kardan_B", tuple(C), parent=a)
    pb = t.part("Perlen_B", tuple(C), parent=b)
    c = t.part("Kardan_C", tuple(C), parent=b)
    pc = t.part("Perlen_C", tuple(C), parent=c)
    masse = t.part("Masse", tuple(C))
    q = math.pi / 4
    ring(a, pa, A_X, A_Y, R_A, 0.0027, 0.0112, 0.0086, (q, q + math.pi), 60)
    pin(a, A_X, R_A, R_CAGE - 0.0060, 0.0036, "gg_bogen")
    ring(b, pb, B_X, B_Y, R_B, 0.0025, 0.0098, 0.0076, (-q, math.pi - q), 54)
    pin(b, B_X, R_B, R_A - 0.0020, 0.0030, "gg_bogen")
    ring(c, pc, C_X, C_Y, R_C, 0.0023, 0.0084, 0.0066, (q, q + math.pi), 48)
    pin(c, C_X, R_C, R_B - 0.0018, 0.0028, "gg_bogen")
    if Detail.lod < 2:
        # two thorns of the inner ring point at the mass, that is where it takes hold of it
        for s in (-1, 1):
            c.lathe(look_m(C + C_Y * (s * R_C), C_Y * -s, C_Z), [(0.0, 0.0), (0.0040, 0.0), (0.0034, 0.0060), (0.0016, 0.0130), (0.0006, 0.0170), (0.0, 0.0174)],
                    "gg_bogen", n=12)
    masse.add(geo_ball(0.0270, pick(26, 14, 7), pick(14, 8, 4)), Matrix.Translation(C), "glow_violet_hell")
    if Detail.lod < 2:
        # currents on its skin: three deep bands wind round the bead
        for k in range(3):
            def swirl(v, s, h, k=k):
                def on(v):
                    z = lin(-0.86, 0.86, v)
                    w, q = 2 * math.pi * (k / 3 + 0.62 * v), math.sqrt(1 - z * z)
                    return Vector((q * math.cos(w), z, q * math.sin(w)))
                n = on(v)
                return C + (n * 0.0270 + n.cross(on(v + 0.01) - on(v - 0.01)).normalized() * s).normalized() * (0.0270 + h)
            masse.add(geo_inlay(swirl, lambda v: 0.0010 + 0.0042 * hump(v, 0.8), pick(18, 8, 5), pick(0.0011, 0.0020, 0.0020), pick(0.0016, 0.0026, 0.0026)), None, "glow_violet_tief")


# ------------------------------------------------------------------ calyx
def leaf(blatt, joints, theta):
    out3 = around(theta, 1, 0) - around(theta, 0, 0)

    def at(v, s=0.0, lift=0.0):
        """Place on the leaf: v along it, s metres to the side, lift outwards."""
        p, d = curve(LEAF, v), curve(LEAF, min(1.0, v + 0.01)) - curve(LEAF, max(0.0, v - 0.01))
        d = d.normalized()
        n = Vector((d.y, -d.x))
        q = p + n * (lift - 8.0 * s * s)
        return around(theta, q.x, q.y, s), n

    def wide(v):
        return 0.0090 + 0.0385 * math.sin(math.pi * min(1.0, 0.05 + 0.82 * v)) ** 1.1

    def out(v):
        n = at(v)[1]
        return out3 * n.x + Vector((0, 0, n.y))

    flutes = 0.0 if Detail.lod == 2 else 0.0016

    def skin(u, v):
        x = 2 * u - 1
        s = x * wide(v)
        v2 = v + lin(0.045, 0.085, v) * (1 - 2 * v) * abs(x) ** 2.2                # rounded shoulders at both ends
        return at(v2, s, flutes * math.cos(5 * math.pi * x) * hump(v, 0.6) * (0.35 + 0.65 * abs(x)))[0]
    blatt.add(geo_shell(skin, pick(18, 6, 2), pick(12, 5, 4), lambda u, v: 0.0036 + 0.0012 * hump(v)), None, "gg_blatt")
    # rib on the back, light in its ridge
    if Detail.lod < 2:
        blatt.add(geo_limb(lambda v: at(lin(0.03, 0.965, v), 0, 0.0033)[0], lambda v: out(lin(0.03, 0.965, v)), lambda v: 0.0064 - 0.0020 * v, lambda v: 0.0064 - 0.0018 * v,
                       lambda v: 0.0030, rows=pick(14, 7, 4), n=pick(10, 5, 3), e0=0.05, e1=0.05, keel=0.35), None, "gg_bogen")
    if Detail.lod < 2:
        if Detail.lod < 1:
            blatt.add(geo_inlay(lambda t, s, h: at(lin(0.10, 0.90, t), s, 0.0097 - 0.0018 * lin(0.10, 0.90, t) + h)[0], lambda v: 0.0007 + 0.0011 * hump(v, 0.6),
                            pick(10, 6, 4), 0.0008, 0.0026), None, "glow_violet_mitte")
        # inner side: a dark tongue towards the mass, the face the rock sees
        blatt.add(geo_inlay(lambda t, s, h: at(lin(0.12, 0.90, t), s, -0.0022 - flutes - h)[0], lambda v: 0.0020 + 0.0095 * hump(v ** 0.8, 0.8), pick(11, 6, 4),
                            0.0012, 0.0014), None, "gg_blatt_tief")
    # joints: a drop of light at the hub (fixed) and one that carries the claw
    d = Vector((LEAF[1][1].x - P0[0], LEAF[1][1].y - P0[1])).normalized()
    axis = out3 * d.x + Vector((0, 0, d.y))
    joints.add(geo_ball(pick(0.0062, 0.0072, 0.0068), pick(14, 7, 4), pick(8, 4, 3)), look_m(around(theta, *P0), axis), "glow_violet_hell")
    blatt.add(geo_ball(0.0058, pick(14, 7, 4), pick(8, 4, 3)), look_m(around(theta, *P1), axis), "glow_violet_hell")


def claw(kralle, theta):
    out3 = around(theta, 1, 0) - around(theta, 0, 0)

    def at(v, lift=0.0):
        p, d = curve(CLAW, v), (curve(CLAW, min(1.0, v + 0.01)) - curve(CLAW, max(0.0, v - 0.01))).normalized()
        n = Vector((d.y, -d.x))
        q = p + n * lift
        return around(theta, q.x, q.y), out3 * n.x + Vector((0, 0, n.y))

    def half(v):
        return 0.0012 + 0.0158 * (1 - v) ** 0.85

    def high(v):
        return 0.0010 + 0.0086 * (1 - v) ** 0.8
    kralle.add(geo_limb(lambda v: at(v)[0], lambda v: at(v)[1], half, high, lambda v: high(v) * 0.62, rows=pick(14, 6, 4), n=pick(12, 6, 4), e0=0.10, e1=0.012,
                        box=2.1, keel=0.45), None, "gg_blatt")
    if Detail.lod < 1:
        # cutting edge of light on the inside
        kralle.add(geo_inlay(lambda t, s, h: at(lin(0.12, 0.86, t), -high(lin(0.12, 0.86, t)) * 0.62 - h)[0] + Vector(tangent(math.degrees(theta))) * s,
                             lambda v: half(lin(0.12, 0.86, v)) * 0.26, pick(9, 5, 4), 0.0009, 0.0015), None, "glow_violet_mitte")


# ------------------------------------------------------------------ what travels: counterweight and whirl
WEIGHT_PHI = math.radians(156.0)


def counterweight(part):
    """A bead that rides the crest: dark halves round a belt of light, two feet reach round the rail."""
    n = (meridian(WEIGHT_PHI, ARCHES[0]) - C).normalized()
    t = Vector((0, n.z, -n.y))                      # along the rail
    m = frame_m(C + n * (R_CAGE + 0.0166), X, n, t)
    part.add(geo_ball(1.0, pick(20, 10, 6), pick(12, 6, 4), (0.0115, 0.0085, 0.0150)), m, "gg_blatt_tief")
    part.add(geo_inlay(lambda v, s, h: m @ Vector(((0.0115 + h) * math.cos(math.pi * v), (0.0085 + h) * math.sin(math.pi * v), s)), lambda v: 0.0026,
                       pick(14, 8, 5), 0.0011, 0.0022), None, "glow_violet_hell")
    if Detail.lod < 2:
        for s in (-1, 1):
            foot = [(0.0, Vector((s * 0.0085, -0.0020, 0))), (0.45, Vector((s * 0.0130, -0.0085, 0))), (1.0, Vector((s * 0.0128, -0.0170, 0)))]
            part.add(geo_limb(lambda v: m @ curve(foot, v), lambda v: X * s, lambda v: 0.0052 * (1 - 0.55 * v), lambda v: 0.0018, rows=pick(8, 4, 3), n=pick(8, 4, 4),
                              e0=0.06, e1=0.12), None, "gg_blatt_tief")


WHIRL = Vector((0, AY, 0.3180))


def whirl(part):
    """The plug in small: arms of light wind round a globe with a hard bright core."""
    part.add(geo_shard(0.0315, 0.0315, 0.0125, 6, 1.0, 0.16, 0.4), Matrix.Translation(WHIRL), "glow_violet_hell")
    for k in range(pick(5, 5, 3)):
        def path(v, k=k):
            h = lin(-0.997, 0.997, v)
            w = 2 * math.pi * (k / pick(5, 5, 3) + 0.55 * v)
            r = math.sqrt(1 - h * h) * 0.0300
            return WHIRL + Vector((r * math.cos(w), r * math.sin(w), 0.0320 * h))
        part.add(geo_limb(path, lambda v: path(v) - WHIRL, lambda v: 0.0005 + 0.0048 * hump(v, 0.8), lambda v: 0.0005 + 0.0016 * hump(v), rows=pick(16, 6, 4),
                          n=pick(6, 4, 3), e0=0.02, e1=0.02), None, "glow_violet_mitte" if k % 2 else "glow_violet_hell")


# ------------------------------------------------------------------ grip
HANDLE = even([(0, 0.0960, 0.0385), (0, 0.0740, 0.0300), (0, 0.0480, 0.0165), (0, 0.0120, 0.0040), (0, -0.0350, -0.0075), (0, -0.0800, -0.0215)])


def grip(body, light):
    def path(t):
        return curve(HANDLE, t)

    def back(t):
        return Vector((0, 0.24, -1)).normalized()

    def swell(t):                   # slim neck, full in the hand
        return 0.50 + 0.50 * min(1.0, max(0.0, (t - 0.05) / 0.32)) ** 0.8 + 0.05 * math.sin(math.pi * t)

    def fingers(t):
        return 1 + 0.045 * math.cos(2 * math.pi * 4 * (t - 0.13)) * min(1.0, max(0.0, (t - 0.3) * 6))
    body.add(geo_limb(path, back, lambda t: 0.0205 * swell(t), lambda t: 0.0215 * swell(t), lambda t: 0.0235 * swell(t) * fingers(t), rows=pick(28, 10, 6),
                      n=pick(18, 8, 6), e0=0.03, e1=0.08, box=2.3), None, "gg_nacht")
    # vertebrae of shell run down the back of the hand line, each hovers a hair above the grip
    for i, (t0, t1) in enumerate(((0.10, 0.30), (0.32, 0.50), (0.52, 0.71), (0.73, 0.93))[:pick(4, 4, 2)]):
        def plate(u, v, a=t0, b=t1):
            x = 2 * u - 1
            t = lin(a, b, v + 0.10 * (1 - 2 * v) * x * x)
            w = x * 0.95 * (0.78 + 0.22 * hump(v))
            r = swell(t)
            lift = 0.0034 + 0.0014 * v
            return path(t) + X * (math.sin(w) * (0.0205 * r + lift)) + back(t) * (math.cos(w) * (0.0215 * r + lift))
        body.add(geo_shell(plate, pick(10, 4, 2), pick(6, 3, 2), 0.0032), None, "gg_blatt" if i % 2 == 0 else "gg_blatt_tief")
    # butt: the idea in small, a bead caught in a ring
    end = path(1.0)
    d = (path(1.0) - path(0.96)).normalized()
    ring_c = end + d * 0.0125
    m = frame_m(ring_c, d, X.cross(d) * -1, X)
    body.add(geo_band(0.0145, lambda a: 0.0042, lambda a: 0.0062 + 0.0010 * math.cos(a), pick(24, 12, 7), pick(8, 5, 3), 2.4), m, "gg_blatt_tief")
    light.add(geo_ball(0.0078, pick(14, 7, 5), pick(8, 4, 3)), m, "glow_violet_hell")


# ------------------------------------------------------------------ build / animate
def shape(t):
    Detail.lod = t.lod
    body = t.part("Gehaeuse")
    ader = [t.part(f"Ader_{i + 1}", p) for i, p in enumerate(((0, AY, OKULAR_Z), tuple(C), (0, AY, HUB_Z)))]
    cage(body, ader[1])
    okular(body, ader[0])
    grip(body, ader[0])
    gimbal(t, body)
    for i, a in enumerate(LEAVES):
        th = math.radians(a)
        blatt = t.part(f"Blatt_{i + 1}", PIVOTS[f"Blatt_{i + 1}"])
        kralle = t.part(f"Kralle_{i + 1}", PIVOTS[f"Kralle_{i + 1}"], parent=blatt)
        leaf(blatt, ader[2], th)
        claw(kralle, th)
    counterweight(t.part("Gegengewicht", tuple(C)))
    whirl(t.part("Fangwirbel", tuple(WHIRL)))


def build():
    t = K.Tool(NAME, CATEGORY, "Gravitationsgreifer (Alien) v5: gefangene Masse in drei ineinander drehenden Ringen, offener Kaefig aus vier Boegen, "
                               "Kelch aus fuenf Blaettern mit Krallen, Gegengewicht auf dem Scheitel. Pivot = Griffmitte, +Z = Feldachse.")
    t.build_levels(shape, BUDGET)
    animate(t)
    return t


def animate(t):
    play(t, RIG, PROFILE, RECHARGE, IDLE_FRAMES, AIM_FRAMES, AFTER_FRAMES, effects=("Fangwirbel",))
    t.name_actions("Gravitationsgreifer")
