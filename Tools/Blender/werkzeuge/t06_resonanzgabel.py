"""06 Resonanzgabel (AlienTool_ResonanceFork): alien tuning fork, accent turquoise (Art Bible "Alien-Tech").

A lyre grown from mother-of-pearl. Two tines swing out of a seed-shaped body, bulge and close again; each is a chain of
three floating blades with a glowing vein along its inner edge. Between them hangs the resonance field: a crystal, three
sound rings that form a lens along the working axis, and a gyro ring. The body is a dark core under four pearl shells
that do not touch: the core glows in the seams. The grip is a dark stem with bone knuckles and ends in a pearl bud with
two floating rings (recharge).

Unity space, metres, +Z = working direction, pivot = middle of the grip. Names, pivots and axes are those of the previous
model, the motion (PROFILE, RIG) is unchanged:
  Zinke_L / Zinke_R   the tines, swing about Y in counter phase
  Resonanzfeld        glow field between the tines, pivot = field centre
  Feldring            gyro ring of the field (child of Resonanzfeld), spins about Y
  Wellenimpuls        sound pulse opening along +Z; a tiny seed at scale 1, blown up by the rig (idle 0, work SEED)
  Endring             rings on the end bud (recharge)
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "AlienTool_ResonanceFork"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienResonanceFork"
VIEWS = (("1_vorne-schraeg", 125.0, 42.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 0.0, 32.0))

OLD_SIZE = (0.18, 0.198, 0.649)
SLOTS_MAX = 4
BUDGET = (25000, 8000, 2000)

K.PALETTE.update({
    "fork_shell": ((0.72, 0.93, 0.90), K.ALIEN),       # carapace
    "fork_belly": ((0.86, 0.85, 0.96), K.ALIEN),       # lower shells, blades
    "fork_inner": ((0.36, 0.42, 0.66), K.ALIEN),       # inner edges, sockets
    "fork_core": ((0.09, 0.12, 0.19), K.JOINT),
    "fork_grip": ((0.13, 0.15, 0.23), K.JOINT),
    "glow_turquoise_deep": ((0.10, 0.62, 0.66), K.CRYSTAL),     # rim of the lenses
})
GLOW, DEEP = "glow_turquoise", "glow_turquoise_deep"

TINE_X = 0.058
TINE_PIVOT_Z = 0.262
FIELD = Vector((0.0, 0.0, 0.360))
SEED = 60.0             # Wellenimpuls: modelled at 1/SEED of its full size
END = Vector((0.0, -0.085, -0.090))

PIVOTS = {"Endring": tuple(END), "Zinke_L": (-TINE_X, 0, TINE_PIVOT_Z), "Zinke_R": (TINE_X, 0, TINE_PIVOT_Z),
          "Resonanzfeld": tuple(FIELD), "Feldring": tuple(FIELD), "Wellenimpuls": tuple(FIELD)}

# ------------------------------------------------------------------ motion (same envelopes as ToolRig)
SHOT_RISE, SHOT_FALL = 0.06, 0.50
TINE_HZ = (2.0, 7.0)
TINE_AMP = (0.35, 3.0)          # degrees
FIELD_HZ = 1.0
FIELD_SCALE = (1.0, 0.85)
FIELD_PULSE = (0.04, 0.0)
GYRO_SPEED = (180.0, 900.0)     # deg/s

PROFILE = {"shot_rise": SHOT_RISE, "shot_fall": SHOT_FALL, "spin_up": 0.1, "spin_down": 0.6, "hold": 0.3}
HAND = {"scale": 1.0}


def _tine_rig(part, axis):
    return {"part": part, "kind": "swing", "by": "shot", "axis": axis, "idle": 0, "work": 0, "pulse_idle": TINE_AMP[0],
            "pulse_work": TINE_AMP[1], "hz_idle": TINE_HZ[0], "hz_work": TINE_HZ[1]}


def _field_glow(part):
    return {"part": part, "kind": "glow", "by": "shot", "idle": 2.0, "work": 4.0, "pulse_idle": 0.6, "pulse_work": 0.2,
            "hz_idle": FIELD_HZ, "hz_work": FIELD_HZ}


RIG = [
    _tine_rig("Zinke_L", [0, 1, 0]),
    _tine_rig("Zinke_R", [0, -1, 0]),
    _field_glow("Resonanzfeld"),
    {"part": "Resonanzfeld", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": FIELD_SCALE[0], "work": FIELD_SCALE[1],
     "pulse_idle": FIELD_PULSE[0], "pulse_work": FIELD_PULSE[1], "hz_idle": FIELD_HZ, "hz_work": FIELD_HZ},
    {"part": "Feldring", "kind": "spin", "by": "shot", "axis": [0, 1, 0], "idle": GYRO_SPEED[0], "work": GYRO_SPEED[1]},
    _field_glow("Feldring"),
    {"part": "Wellenimpuls", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 0, "work": SEED},
    {"part": "Wellenimpuls", "kind": "glow", "by": "shot", "idle": 1.0, "work": 4.0},
    {"part": "Endring", "kind": "glow", "by": "charge", "idle": 0.6, "work": 2.4, "pulse_idle": 0.0, "pulse_work": 0.3,
     "hz_idle": 0.5, "hz_work": 0.5},
]

SHOTS = (
    ("einsatz_oben", dict(yaw=0.0, pitch=72.0, frame=50)),
    ("einsatz_vorne", dict(yaw=140.0, pitch=22.0, frame=50, hide=("Wellenimpuls",))),
    ("unten", dict(yaw=60.0, pitch=-30.0)),
    ("nah_kopf", dict(yaw=150.0, pitch=30.0, fill=0.45, focus=(0.0, 0.0, 0.20))),
    ("nah_zinke", dict(yaw=75.0, pitch=20.0, fill=0.45, focus=(0.0, 0.0, 0.38))),
)

# ------------------------------------------------------------------ bodies
GRIP = (0.016, 0.030)
STEM = K.Tube([(0, 0.022, 0.066, 0.026, 0.026), (0, 0.012, 0.040, 0.0215, 0.0225), (0, 0.001, 0.006, 0.0215, 0.0230),
               (0, -0.018, -0.028, 0.0225, 0.0235), (0, -0.045, -0.057, 0.0205, 0.0210), (0, -0.070, -0.078, 0.0165, 0.0165),
               (0, -0.085, -0.090, 0.0130, 0.0130)])
BODY = K.Tube([(0, 0.024, 0.044, 0.0100, 0.0100), (0, 0.023, 0.060, 0.0260, 0.0280), (0, 0.018, 0.095, 0.0375, 0.0390),
               (0, 0.011, 0.140, 0.0400, 0.0380), (0, 0.004, 0.185, 0.0330, 0.0290), (0, 0.000, 0.222, 0.0220, 0.0200),
               (0, 0.000, 0.240, 0.0120, 0.0110)])
# right arm, root to socket, and right tine: out of the body, bulging, closing again
ARM = K.Tube([(0.012, 0.004, 0.160, 0.0110, 0.0180), (0.034, 0.003, 0.188, 0.0150, 0.0240), (0.050, 0.001, 0.218, 0.0150, 0.0275),
              (0.0595, 0.000, 0.246, 0.0125, 0.0265)])
TINE = K.Tube([(0.0610, 0.000, 0.254, 0.0100, 0.0250), (0.0705, 0.000, 0.286, 0.0130, 0.0275), (0.0770, 0.001, 0.328, 0.0135, 0.0255),
               (0.0775, 0.003, 0.375, 0.0125, 0.0215), (0.0710, 0.006, 0.425, 0.0108, 0.0170), (0.0585, 0.011, 0.478, 0.0082, 0.0120),
               (0.0440, 0.018, 0.528, 0.0030, 0.0040)])


def leaf(front=1.0, back=1.0, least=0.10):
    """Pointed oval: full width in the middle, `front` / `back` say how blunt the ends are (0 = square)."""
    def f(s):
        d = 2 * s - 1
        k = front if d > 0 else back
        return max(least, (1 - abs(d) ** 2.2) ** (0.62 * k)) if k else 1.0
    return f


def grip(t, body):
    body.add(STEM.skin(t.pick(22, 11, 6), t.pick(24, 14, 8)), None, "fork_grip")
    # pearl spine along the back of the hand, floating bone knuckles across it
    body.add(STEM.plate(0.17, 0.84, 52, 128, t.pick(22, 9, 4), t.pick(8, 4, 2), 0.0036, 0.0028, leaf(0.8, 0.8)), None, "fork_shell")
    for u, r in ((0.27, 0.0052), (0.44, 0.0052), (0.61, 0.0048)):
        body.add(STEM.vein([(u + 0.040, -35), (u + 0.010, 15), (u - 0.016, 62), (u - 0.022, 90), (u - 0.016, 118), (u + 0.010, 165),
                            (u + 0.040, 215)], lambda s, r=r: 2 * r * (0.55 + 0.45 * math.sin(math.pi * s)), t.pick(8, 5, 3), t.pick(3, 2, 1),
                           0.0032, 0.60), None, "bone")
    # pearl bud that holds the end crystal
    m = K.axis_frame(END, STEM.frame(1.0)[1] * -1)
    body.lathe(m, [(0.0, -0.032), (0.0060, -0.0315), (0.0150, -0.028), (0.0205, -0.020), (0.0218, -0.010), (0.0185, 0.001), (0.0150, 0.0045),
                   (0.0, 0.0055)][::t.pick(1, 1, 2)] if t.lod < 2 else [(0.0, -0.032), (0.0195, -0.022), (0.0205, -0.004), (0.0, 0.0055)],
               "fork_belly", n=26)


def endring(t, part):
    axis = STEM.frame(1.0)[1]
    part.add(K.geo_torus(0.0268, 0.0022, t.pick(40, 20, 10), t.pick(8, 5, 3)), K.axis_frame(END + axis * 0.008, axis), GLOW, keep=True)
    part.add(K.geo_torus(0.0150, 0.0019, t.pick(30, 16, 8), t.pick(8, 5, 3)), K.axis_frame(END + axis * 0.0285, axis), GLOW)


def pod(t, body):
    body.add(BODY.skin(t.pick(22, 11, 6), t.pick(24, 14, 8)), None, "fork_core")
    # carapace with a swept tail over the hand; two flank shells, one belly shell. The seams stay open.
    def lift(s, _):
        return 0.0052 + 0.030 * max(0.0, 0.34 - s) ** 1.3 * 1.9
    body.add(BODY.plate(0.0, 0.93, 28, 152, t.pick(26, 13, 6), t.pick(12, 7, 4), 0.0062, lift, leaf(1.0, 0.85)), None, "fork_shell")
    for a in (-8, 188):
        d = -1 if a < 90 else 1
        body.add(BODY.plate(0.10, 0.84, a - 27, a + 27, t.pick(22, 11, 5), t.pick(8, 4, 2), 0.0056, 0.0042, leaf(1.0, 1.0),
                            lambda s, d=d: d * -10 * (s - 0.5)), None, "fork_belly")
    body.add(BODY.plate(0.06, 0.90, 222, 318, t.pick(24, 12, 5), t.pick(10, 6, 3), 0.0060, 0.0046, leaf(1.0, 0.8)), None, "fork_belly")
    # light in the seams
    for a in (24, 156, 222, 318):
        d = 1 if a in (24, 222) else -1
        body.add(BODY.vein([(0.10, a - d * 4), (0.35, a), (0.62, a - d * 1), (0.86, a - d * 8)], 0.0048, t.pick(6, 4, 3), t.pick(7, 3, 1), 0.0006), None, GLOW)
    # eye in the carapace: a long lens in a bone rim, faces the player
    m = BODY.matrix(0.40, 90, 0.0068)
    along = BODY.frame(0.40)[1]
    z = m.to_3x3() @ Vector((0, 0, 1))
    y = (along - z * along.dot(z)).normalized()
    m = Matrix((y.cross(z), y, z)).transposed().to_4x4()
    m.translation = BODY.at(0.40, 90, 0.0066)
    almond = [(0.0150 * math.copysign(abs(math.cos(a)) ** 1.25, math.cos(a)), 0.0330 * math.sin(a)) for a in
              (2 * math.pi * k / t.pick(32, 16, 8) for k in range(t.pick(32, 16, 8)))]
    body.add(K.geo_sweep([tuple(m @ Vector((x, q, 0.0008 - 7.0 * x * x))) for x, q in almond], K.circle(0.0030, t.pick(8, 5, 3)), caps=False,
                         closed=True), None, "bone", keep=True)
    body.add(K.geo_ellipsoid(0.0138, 0.0305, 0.0052, t.pick(28, 14, 8), t.pick(8, 4, 3)), m @ K.trs((0, 0, -0.0012)), DEEP)
    body.add(K.geo_ellipsoid(0.0078, 0.0205, 0.0060, t.pick(20, 10, 6), t.pick(8, 4, 3)), m @ K.trs((0, 0, 0.0005)), GLOW)
    # collar floating round the neck
    m = K.axis_frame((0, 0.0205, 0.046), (0, 0.28, 1))
    body.add(K.geo_torus(0.0370, 0.0042, t.pick(40, 20, 10), t.pick(8, 5, 3), 0.8), m, "bone", keep=True)
    # lens at the mouth, looks into the field
    c = Vector((0, 0, 0.240))
    body.add(K.geo_torus(0.0195, 0.0038, t.pick(32, 16, 8), t.pick(9, 5, 3), 0.9), K.trs(c), "bone")
    body.add(K.geo_ellipsoid(0.0165, 0.0165, 0.0075, t.pick(22, 12, 8), t.pick(6, 4, 3)), K.trs(c), DEEP)
    body.add(K.geo_gem(0.0095, 0.0125, 0.004, 6), K.trs(c), GLOW, keep=t.lod < 2)


NOTCH = 0.022           # how far the ridge of a segment runs ahead of its edges (share of the tine)


def swell(s, head, tail):
    """Outline of a segment along its length: 1 where it is full, running out at the rounded ends."""
    a = max(0.0, 1 - s / tail) if tail else 0.0
    b = max(0.0, (s - 1 + head) / head) if head else 0.0
    return max(0.06, ((1 - a ** 2.0) * (1 - b ** 1.7)) ** 0.62)


def inner_vein(t, tube, u0, u1, head, tail, s0=0.14, s1=0.86):
    """Light along the inner side of a segment, sunk into it, thin at both ends."""
    n, m = t.pick(12, 6, 3), t.pick(8, 4, 3)
    rings = []
    for i in range(n + 1):
        q = i / n
        s = s0 + (s1 - s0) * q
        c, _, right, up, w, h = tube.frame(u0 + (u1 - u0) * s)
        k = swell(s, head, tail)
        r = max(0.08, math.sin(math.pi * q) ** 0.55)
        c = c - right * (w * k * 0.55 - 0.0004)
        rings.append([c + right * (0.0018 * r * x) + up * (0.0042 * r * y) for x, y in K.circle(1, m)])
    return K.geo_loft(rings)


def segment(tube, u0, u1, nu, na, head, tail, notch=NOTCH):
    """Floating blade on a tube: ridge outside, slim edges, arrow-shaped front and a matching notch behind."""
    rows = []
    for i in range(nu + 1):
        s = i / nu
        k = swell(s, head, tail)
        ring = []
        for q in range(na):
            ang = 2 * math.pi * q / na
            x, y = math.cos(ang), math.sin(ang)
            r = (abs(x) ** 1.5 + abs(y) ** 1.5) ** (-1 / 1.5)
            x, y = x * r, y * r
            c, _, right, up, w, h = tube.frame(u0 + (u1 - u0) * s + notch * k * (0.5 - abs(y)))
            ring.append(c + right * (w * k * x * (1.0 if x > 0 else 0.55)) + up * (h * k * y))
        rows.append(ring)
    return K.geo_loft(rows)


def add_blade(part, geo, na, outer, inner):
    """Segment with an inner side of its own colour."""
    start = len(part.bm.faces)
    part.add(geo, None, outer, keep=True)
    slot = part._slot(inner)
    part.bm.faces.ensure_lookup_table()
    for i in range(start, len(part.bm.faces) - 2):
        if math.cos(2 * math.pi * ((i - start) % na + 0.5) / na) < -0.05:
            part.bm.faces[i].material_index = slot


def arm(t, body, side):
    put = (lambda g: g) if side > 0 else K.mirrored
    na = t.pick(20, 12, 6)
    add_blade(body, put(segment(ARM, 0.0, 0.92, t.pick(18, 9, 4), na, 0.40, 0, 0.12)), na, "fork_belly", "fork_inner")
    body.add(put(inner_vein(t, ARM, 0.0, 0.92, 0.40, 0, 0.40, 0.90)), None, GLOW)
    bead(t, body, put, ARM, 1.0, 0.0050, 0.0095)


def bead(t, part, put, tube, u, across, tall):
    """Drop of light in the gap between two segments."""
    c, f = tube.frame(u)[:2]
    m = K.axis_frame(c, f)
    verts, faces = K.geo_ellipsoid(across, tall, 0.0070, t.pick(12, 8, 5), t.pick(8, 4, 3))
    part.add(put(([tuple(m @ Vector(v)) for v in verts], faces)), None, GLOW, keep=True)


def tine(t, part, side):
    put = (lambda g: g) if side > 0 else K.mirrored
    part.keep = True
    na = t.pick(20, 12, 6)
    add_blade(part, put(segment(TINE, 0.020, 0.365, t.pick(16, 8, 4), na, 0.62, 0.36)), na, "fork_shell", "fork_inner")
    add_blade(part, put(segment(TINE, 0.350, 0.720, t.pick(16, 8, 4), na, 0.62, 0.34)), na, "fork_shell", "fork_inner")
    add_blade(part, put(segment(TINE, 0.705, 0.985, t.pick(14, 7, 4), na, 0.80, 0.36)), na, "fork_belly", "fork_inner")
    for u0, u1, head, tail in ((0.020, 0.365, 0.62, 0.36), (0.350, 0.720, 0.62, 0.34), (0.705, 0.985, 0.80, 0.36)):
        part.add(put(inner_vein(t, TINE, u0, u1, head, tail)), None, GLOW)
    for u in (0.360, 0.715):
        w, h = TINE.frame(u)[4:]
        bead(t, part, put, TINE, u, w * 0.50, h * 0.42)


def field(t, fld, gyro):
    """Crystal and three sound rings facing the working direction (small, large, small: a lens), gyro ring across."""
    fld.add(K.geo_gem(0.0085, 0.021, 0.021, 6), Matrix.Translation(FIELD), GLOW, keep=True)
    for z, R in ((-0.032, 0.0200), (0.0, 0.0330), (0.032, 0.0200)):
        fld.add(K.geo_torus(R, 0.0017, t.pick(44, 22, 12), t.pick(6, 4, 3)), Matrix.Translation(FIELD + Vector((0, 0, z))), GLOW, keep=True)
    gyro.add(K.geo_torus(0.0420, 0.0018, t.pick(48, 24, 12), t.pick(6, 4, 3)), K.axis_frame(FIELD, (1, 0, 0)), GLOW, keep=True)


def wave(t, part):
    """Three rippled hoops opening along +Z at 1/SEED of their size (0.20 / 0.29 / 0.40 m in front of the field, cone half
    angle about 12 degrees like the cut)."""
    n = t.pick(48, 24, 10)
    for i, d in enumerate((0.20, 0.29, 0.40)):
        R, r = 0.21 * d, 0.0024 - 0.0003 * i
        pts = []
        for k in range(n):
            a = 2 * math.pi * k / n
            rr = R * (1 + 0.025 * math.sin(10 * a + i))
            pts.append(tuple(FIELD + Vector((rr * math.cos(a), rr * math.sin(a), d)) / SEED))
        part.add(K.geo_sweep(pts, K.circle(r / SEED, t.pick(5, 4, 3)), caps=False, closed=True), None, GLOW, keep=True)


def shape(t):
    body = t.part("Gehaeuse")
    grip(t, body)
    pod(t, body)
    for s in (-1, 1):
        arm(t, body, s)
    endring(t, t.part("Endring", tuple(END)))
    for s, name in ((-1, "L"), (1, "R")):
        tine(t, t.part("Zinke_" + name, (s * TINE_X, 0.0, TINE_PIVOT_Z)), s)
    fld = t.part("Resonanzfeld", tuple(FIELD))
    field(t, fld, t.part("Feldring", tuple(FIELD), parent=fld))
    wave(t, t.part("Wellenimpuls", tuple(FIELD)))


def build():
    t = K.Tool(NAME, CATEGORY, "Resonanzgabel v4: Leier aus Perlmuttschalen, schwebende Zinkensegmente, Resonanzfeld; Pivot = Griff, "
                               "+Z. Zinke_L/R schwingen gegenphasig um Y, Resonanzfeld pulsiert, Feldring dreht um Y, Wellenimpuls "
                               "oeffnet sich entlang +Z, Endring leuchtet.")
    t.build_levels(shape, BUDGET)
    animate(t)
    return t


# ------------------------------------------------------------------ preview take
def ease(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def shot_weight(t):
    if t < 0:
        return 0.0
    return ease(t / SHOT_RISE) if t < SHOT_RISE else ease(1 - (t - SHOT_RISE) / SHOT_FALL)


def animate(t):
    """Idle 0-48 (2 s: tines 4 periods, field 2 periods, gyro ring one turn), Einsatz 48-72 (one use, 1 s)."""
    fps, idle_end, end, sub = K.FPS, 48, 72, 24
    acc_t = acc_f = gyro = 0.0
    for f in range(0, end + 1):
        if f > 0:
            for k in range(sub):
                tt = (f - 1 + (k + 0.5) / sub) / fps - idle_end / fps
                w = shot_weight(tt) if f > idle_end else 0.0
                dt = 1 / fps / sub
                acc_t += (TINE_HZ[0] + (TINE_HZ[1] - TINE_HZ[0]) * w) * dt
                acc_f += FIELD_HZ * dt
                gyro += (GYRO_SPEED[0] + (GYRO_SPEED[1] - GYRO_SPEED[0]) * w) * dt
        if f <= idle_end:   # exact loop
            acc_t, acc_f, gyro = TINE_HZ[0] * f / fps, FIELD_HZ * f / fps, GYRO_SPEED[0] * f / fps
        w = shot_weight((f - idle_end) / fps) if f > idle_end else 0.0
        swing = (TINE_AMP[0] + (TINE_AMP[1] - TINE_AMP[0]) * w) * math.sin(2 * math.pi * acc_t)
        # the kit's B() is a mirror: key_angle(theta) is AngleAxis(-theta) in Unity, so the take keys -RIG angle
        t.key_angle("Zinke_L", f, (0, 1, 0), -swing)
        t.key_angle("Zinke_R", f, (0, -1, 0), -swing)
        sc = FIELD_SCALE[0] + (FIELD_SCALE[1] - FIELD_SCALE[0]) * w
        sc += (FIELD_PULSE[0] + (FIELD_PULSE[1] - FIELD_PULSE[0]) * w) * math.sin(2 * math.pi * acc_f)
        t.key_scale("Resonanzfeld", f, sc)
        t.key_angle("Feldring", f, (0, 1, 0), -gyro)
        # rest scale 1 = the tiny seed (invisible); the game hides it completely through the rig (idle 0)
        t.key_scale("Wellenimpuls", f, max(1.0, SEED * w))
    t.section("Idle", 0, True)
    t.section("Einsatz", idle_end, False)
    t.end(end)
    t.name_actions("Resonanzgabel")
