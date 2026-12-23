"""08 Gravitationsgreifer (AlienGravityGrapple), redesign after Docs/Art/ART_BIBLE.md "Alien-Tech", accent violet.

An open claw: four pearl talons grow out of a scaled seed pod, bulge outwards and close in front of a gravity field.
Every talon is a chain of three floating shell segments; nothing but glowing crystal joints sits in the gaps, so the
light of a lift can run from the tips back to the grip. Between the talons four pearl crescents hover on a broken
ring, each pierced by a crystal that points at the field. The field itself is a vortex: a bright core, spiral arms
and a few caught shards. The pod ends in a dish with a lens (the palm of the claw), the dark grip hangs below its tail.

Unity space, metres, +Z = working direction (field axis), pivot = centre of the grip.

Moving parts (names, pivots and axes are a contract with Assets/_Game/Player/ToolRigs.cs):
  Feld              gravity vortex, pivot on the ring axis: slow spin, contracts and whirls on a lift
  Welle             glowing hoop at the claw mouth: on a lift it runs back into the palm and shrinks
  Strebenkristall_1/2/3, Kern
                    crystal joints (tips -> pod) and the pod lights: glow pulses that travel from the tips to the grip
  Ringkristalle     the four hovering crystals: drained by a lift, recharge over the cooldown
Everything else is the static Gehaeuse.
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "AlienTool_GravityGrapple"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienGravityGrapple"

# ---- contract with the kit (KIT_READY.md)
OLD_SIZE = (0.364, 0.377, 0.508)
SLOTS_MAX = 4
BUDGET = (25000, 8000, 2000)

# pearl shells, one dark grip tone, one accent (AlienToolFx.Accent: 0.70, 0.50, 1.00) in three depths
K.PALETTE.update({
    "gg_perl": ((0.86, 0.83, 0.95), K.ALIEN),
    "gg_perl_tief": ((0.60, 0.54, 0.78), K.ALIEN),
    "gg_schale": ((0.27, 0.22, 0.45), K.ALIEN),
    "gg_nacht": ((0.12, 0.11, 0.19), K.JOINT),
    "glow_violet_mitte": ((0.48, 0.22, 0.95), K.CRYSTAL),
    "glow_violet_hell": ((0.58, 0.35, 1.00), K.CRYSTAL),
    "glow_violet_tief": ((0.27, 0.10, 0.62), K.CRYSTAL),
})

AY = 0.078                 # height of the field axis above the grip centre
RING_Z = 0.451             # centre plane of field and ring crystals
RC = Vector((0.0, AY, RING_Z))
WAVE_Z = 0.469             # rest plane of the hoop
WAVE_R = 0.1165
PIVOTS = {"Ringkristalle": tuple(RC), "Feld": tuple(RC), "Welle": (0.0, AY, WAVE_Z), "Kern": (0.0, AY, 0.10),
          "Strebenkristall_1": (0.0, AY, 0.37), "Strebenkristall_2": (0.0, AY, 0.30), "Strebenkristall_3": (0.0, AY, 0.20)}

# field motion (the game uses the same values through RIG below)
IDLE_SPIN = 45.0           # deg/s, one full turn per 8 s idle loop
WORK_SPIN = 300.0
FIELD_SQUEEZE = 0.30       # field scale at the height of a lift
WAVE_BACK = 0.22           # how far the hoop runs back towards the grip (m)
WAVE_SQUEEZE = 0.28
SHOT_RISE, SHOT_FALL = 0.30, 1.10

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
# One lift every 2.0 s at most (held key repeats): every channel follows the single-use envelope `shot`, the ring
# crystals follow the recharge (`charge`, 0 right after a lift, full again after the cooldown).
PROFILE = {"shot_rise": SHOT_RISE, "shot_fall": SHOT_FALL}
HAND = {"scale": 0.80}
# review cameras (tag, yaw, pitch)
VIEWS = (("1_vorne-schraeg", 142.0, 16.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 24.0, 26.0))
SHOTS = (("einsatz", dict(yaw=142, pitch=16, frame=198)),)
_WAVE = {"kind": "glow", "by": "shot", "idle": 1.4, "work": 2.6, "pulse_idle": 0.35, "pulse_work": 1.3,
         "hz_idle": 0.25, "hz_work": 1.4}
RIG = [
    {"part": "Feld", "kind": "spin", "by": "shot", "axis": [0, 0, 1], "idle": IDLE_SPIN, "work": WORK_SPIN},
    {"part": "Feld", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 1.0, "work": FIELD_SQUEEZE},
    {"part": "Feld", "kind": "glow", "by": "shot", "idle": 1.8, "work": 3.6, "pulse_idle": 0.4, "pulse_work": 0.2,
     "hz_idle": 0.25, "hz_work": 0.25},
    {"part": "Welle", "kind": "slide", "by": "shot", "axis": [0, 0, 1], "idle": 0.0, "work": -WAVE_BACK},
    {"part": "Welle", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 1.0, "work": WAVE_SQUEEZE},
    {"part": "Welle", "kind": "glow", "by": "shot", "idle": 1.8, "work": 4.0, "pulse_idle": 0.3, "pulse_work": 0.0,
     "hz_idle": 0.25, "hz_work": 0.25},
    dict(_WAVE, part="Strebenkristall_1", phase=0.0),
    dict(_WAVE, part="Strebenkristall_2", phase=-0.12),
    dict(_WAVE, part="Strebenkristall_3", phase=-0.24),
    dict(_WAVE, part="Kern", phase=-0.36),
    {"part": "Ringkristalle", "kind": "glow", "by": "charge", "idle": 0.7, "work": 2.4},
]


# ------------------------------------------------------------------ geometry helpers (Unity space, shared with t09)
class Detail:
    """Segment counts per level of detail: seg(n) for full detail n, never below `low`."""
    lod = 0
    FACTOR = (1.0, 0.54, 0.26)

    @classmethod
    def seg(cls, n, low=3):
        return max(low, int(round(n * cls.FACTOR[cls.lod])))


seg = Detail.seg


def frame_m(origin, x, y, z):
    m = Matrix((Vector(x).normalized(), Vector(y).normalized(), Vector(z).normalized())).transposed().to_4x4()
    m.translation = Vector(origin)
    return m


def curve(table, x):
    """Catmull-Rom style interpolation through (x, value) or (x, Vector) samples, x ascending, clamped ends."""
    if x <= table[0][0]:
        return table[0][1]
    if x >= table[-1][0]:
        return table[-1][1]
    i = max(k for k in range(len(table) - 1) if table[k][0] <= x)

    def slope(k):
        a, b = max(0, k - 1), min(len(table) - 1, k + 1)
        return (table[b][1] - table[a][1]) * (1.0 / (table[b][0] - table[a][0]))

    h = table[i + 1][0] - table[i][0]
    s = (x - table[i][0]) / h
    return (table[i][1] * (2 * s ** 3 - 3 * s ** 2 + 1) + slope(i) * (h * (s ** 3 - 2 * s ** 2 + s)) +
            table[i + 1][1] * (3 * s ** 2 - 2 * s ** 3) + slope(i + 1) * (h * (s ** 3 - s ** 2)))


def spow(c, n):
    """Superellipse component: n = 2 circle, larger = boxier."""
    return math.copysign(abs(c) ** (2.0 / n), c)


def round_steps(count, e0, e1):
    """Parameters 0..1, denser inside the rounded ends (e0, e1 = share of the length each end takes)."""
    far = Detail.lod == 2
    ends = 1 if far else max(2, count // 3)
    mid = max(1, count - 2 * ends) if not far else 1 if count < 5 else 2 if count < 9 else 5
    out = [e0 * (1 - math.cos(math.pi / 2 * i / ends)) for i in range(ends)]
    out += [e0 + (1 - e0 - e1) * i / mid for i in range(mid)]
    out += [1 - e1 * (1 - math.sin(math.pi / 2 * i / ends)) for i in range(ends + 1)]
    return out


def end_round(t, e0, e1):
    """Radius factor of the rounded ends: 0 at the tips, 1 in between."""
    if t < e0:
        return math.sqrt(max(0.0, 1 - (1 - t / e0) ** 2))
    if t > 1 - e1:
        return math.sqrt(max(0.0, 1 - (1 - (1 - t) / e1) ** 2))
    return 1.0


def geo_limb(path, up, half, high, low=None, rows=12, n=12, e0=0.12, e1=0.12, box=2.4, keel=0.0):
    """Closed pebble-ended body along path(t), t in [0, 1]. up(t) is its outside direction, half(t) the half width
    across, high(t) / low(t) the height above / below the path. `keel` pinches the outside into a soft ridge."""
    low = low or high
    verts, faces, rings = [], [], []
    ts = round_steps(rows, e0, e1)
    for i, t in enumerate(ts):
        p = Vector(path(t))
        if i in (0, len(ts) - 1):
            verts.append(tuple(p))
            rings.append([len(verts) - 1])
            continue
        d = (Vector(path(min(1.0, t + 0.004))) - Vector(path(max(0.0, t - 0.004)))).normalized()
        o = Vector(up(t))
        o = (o - d * o.dot(d)).normalized()
        s = d.cross(o)
        f = end_round(t, e0, e1)
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            c, q = spow(math.cos(a), box), spow(math.sin(a), box)
            h = (high(t) if q > 0 else low(t)) * q
            if q > 0 and keel:
                h *= 1 - keel * abs(math.cos(a))
            verts.append(tuple(p + s * (half(t) * f * c) + o * (h * f)))
            ring.append(len(verts) - 1)
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        if len(a) == 1:
            faces += [(a[0], b[(k + 1) % n], b[k]) for k in range(n)]
        elif len(b) == 1:
            faces += [(a[k], a[(k + 1) % n], b[0]) for k in range(n)]
        else:
            faces += [(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]) for k in range(n)]
    return verts, faces


def geo_petal(surf, width, thick, rows=10, n=12, e0=0.3, e1=0.3, box=2.6):
    """Pillow-shaped plate lying on a surface: surf(t, s) -> (point, normal) with s the distance across, width(t) the
    half width, thick(t) the thickness above the surface (a third of it sinks in). Rounded rim all round."""
    verts, faces, rings = [], [], []
    ts = round_steps(rows, e0, e1)
    for i, t in enumerate(ts):
        if i in (0, len(ts) - 1):
            verts.append(tuple(surf(t, 0.0)[0]))
            rings.append([len(verts) - 1])
            continue
        f = end_round(t, e0, e1)
        ring = []
        for k in range(n):
            a = 2 * math.pi * k / n
            p, o = surf(t, width(t) * f * spow(math.cos(a), box))
            q = spow(math.sin(a), 2.0)
            verts.append(tuple(Vector(p) + Vector(o) * (thick(t) * (q if q > 0 else q * 0.35) * min(1.0, f * 1.3))))
            ring.append(len(verts) - 1)
        rings.append(ring)
    for a, b in zip(rings, rings[1:]):
        if len(a) == 1:
            faces += [(a[0], b[(k + 1) % n], b[k]) for k in range(n)]
        elif len(b) == 1:
            faces += [(a[k], a[(k + 1) % n], b[0]) for k in range(n)]
        else:
            faces += [(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]) for k in range(n)]
    return verts, faces


def geo_shard(front, back, radius, n=6, flat=1.0, waist=0.22, twist=0.0):
    """Cut crystal along local Z: a long point at +front, a shorter one at -back, a prism girdle of `waist` times the
    length in between. `flat` squeezes local Y."""
    span = front + back
    verts, faces = [(0, 0, front), (0, 0, -back)], []
    for z, r, turn in ((waist * span / 2, radius * 0.94, twist), (-waist * span / 2, radius, 0.0)):
        for k in range(n):
            a = 2 * math.pi * (k + 0.5) / n + turn
            verts.append((r * math.cos(a), r * math.sin(a) * flat, z))
    for k in range(n):
        k1 = (k + 1) % n
        a, b, c, d = 2 + k, 2 + k1, 2 + n + k, 2 + n + k1
        faces += [(0, a, b), (a, c, d, b), (1, d, c)]
    return verts, faces


def geo_torus(r0, rx, rz, n=40, m=8, box=2.0):
    prof = [(r0 + rx * spow(math.cos(2 * math.pi * k / m), box), rz * spow(math.sin(2 * math.pi * k / m), box))
            for k in range(m)]
    return K.geo_lathe_z(prof, n, closed=True)


def geo_ball(radius, n=20, m=10):
    prof = [(radius * math.sin(math.pi * k / m), -radius * math.cos(math.pi * k / m)) for k in range(m + 1)]
    prof[0], prof[-1] = (0.0, -radius), (0.0, radius)
    return K.geo_lathe_z(prof, n)


def lin(a, b, t):
    return a + (b - a) * t


# ------------------------------------------------------------------ pod: a seed of overlapping pearl scales
POD = [(-0.036, 0.0100), (-0.020, 0.0290), (0.005, 0.0430), (0.040, 0.0540), (0.080, 0.0590), (0.120, 0.0550),
       (0.155, 0.0460), (0.190, 0.0400)]


def pod_r(z):
    return curve(POD, z)


def pod_surf(z, phi, lift=0.0):
    r = pod_r(z) + lift
    n = Vector((math.cos(phi), math.sin(phi), 0.0))
    slope = (pod_r(z + 0.002) - pod_r(z - 0.002)) / 0.004
    return Vector((0, AY, z)) + n * r, (n - Vector((0, 0, slope))).normalized()


def scale_row(part, color, phis, z0, z1, half, flare, thick, shape=0.0):
    """One whorl of scales: rooted under the previous whorl at z0, the free front end at z1 lifts off by `flare`."""
    for phi in phis:
        def surf(t, s, phi=phi):
            z = lin(z0, z1, t)
            lift = 0.0015 + flare * t ** 2.2
            return pod_surf(z, phi + s / (pod_r(z) + lift), lift)

        def width(t):
            return half * (0.80 + 0.35 * math.sin(math.pi * min(1.0, t * 1.05))) * (1 - shape * t ** 3)
        part.add(geo_petal(surf, width, lambda t: thick * (1 - 0.25 * t), seg(13, 5), seg(16, 5), 0.35, 0.5), None,
                 color)


def pod(body, kern):
    m = Matrix.Translation((0, AY, 0))
    prof = [(0.0, -0.037)] + [(pod_r(z), z) for z in (-0.035, -0.029, -0.020, -0.008, 0.010, 0.035, 0.060, 0.085,
                                                       0.110, 0.135, 0.160, 0.180)]
    if Detail.lod == 2:
        prof = [(0.0, -0.037), (0.027, -0.022), (0.052, 0.035), (0.059, 0.085), (0.046, 0.155), (0.040, 0.180)]
    body.lathe(m, prof + [(0.0, 0.180)], "gg_schale", n=32)
    quarter = [math.radians(a) for a in (45, 135, 225, 315)]
    cross = [math.radians(a) for a in (90, 0, 180, 270)]
    # the front whorl continues into the talons, the middle one covers the gaps, the tail whorl closes the seed
    scale_row(body, "gg_perl", quarter, 0.075, 0.186, 0.0330, 0.0150, 0.0085, 0.35)
    scale_row(body, "gg_perl_tief", cross[:3], 0.020, 0.138, 0.0310, 0.0110, 0.0080, 0.30)
    scale_row(body, "gg_perl", quarter[:2], -0.034, 0.078, 0.0330, 0.0120, 0.0085, 0.25)
    # palm: a dish that looks at the field, with the lens the hoop runs into
    body.lathe(m, [(0.030, 0.166), (0.046, 0.170), (0.0545, 0.184), (0.0560, 0.197), (0.0520, 0.202), (0.0470, 0.198),
                   (0.0400, 0.188), (0.024, 0.182), (0.0, 0.181)], "gg_perl", n=36)
    body.lathe(m, [(0.0, 0.1835), (0.024, 0.1845), (0.0390, 0.1900), (0.0430, 0.1960), (0.0440, 0.1920),
                   (0.030, 0.178), (0.0, 0.176)], "gg_nacht", n=32)
    kern.lathe(m, [(0.0, 0.2080), (0.0110, 0.2060), (0.0200, 0.1990), (0.0240, 0.1890), (0.0220, 0.1820),
                   (0.0, 0.1800)], "glow_violet_hell", n=24)
    # tail light towards the player: a crystal in a pearl calyx
    tail = frame_m((0, AY, -0.0330), (1, 0, 0), (0, -1, 0), (0, 0, -1))
    body.add(geo_torus(0.0150, 0.0062, 0.0075, seg(24, 8), seg(8, 4)), tail, "gg_perl_tief")
    kern.add(geo_shard(0.0125, 0.0100, 0.0125, 6), tail, "glow_violet_hell")
    if Detail.lod < 2:
        # light seams that shine out from under the free edges of the whorls
        for phi in quarter:
            for z, half in ((0.147, 0.30),):
                ring_seam(kern, phi + math.pi / 4, z, half)
        for phi in cross[:1]:
            ring_seam(kern, phi, 0.146, 0.46)


def ring_seam(kern, phi, z, half):
    def path(t):
        return pod_surf(z - 0.010 * math.cos((t - 0.5) * math.pi), phi + half * (2 * t - 1), 0.0010)[0]

    kern.add(geo_limb(path, lambda t: pod_surf(z, phi + half * (2 * t - 1))[1], lambda t: 0.0032, lambda t: 0.0030,
                      rows=seg(10, 5), n=6, e0=0.4, e1=0.4), None, "glow_violet_mitte")


# ------------------------------------------------------------------ talons: three floating segments, crystal joints
TALON = [(0.00, Vector((0.054, 0.168))), (0.16, Vector((0.100, 0.208))), (0.34, Vector((0.152, 0.266))),
         (0.52, Vector((0.182, 0.336))), (0.68, Vector((0.186, 0.398))), (0.84, Vector((0.168, 0.454))),
         (1.00, Vector((0.112, 0.500)))]
TALON_ANGLES = (45.0, 135.0, 225.0, 315.0)
SEGMENTS = ((0.095, 0.348), (0.420, 0.655), (0.725, 1.000))
JOINTS = (0.690, 0.384, 0.070)       # Strebenkristall_1 (at the tip segment) .. _3 (at the pod)


def talon_pt(u, theta):
    p = curve(TALON, u)
    return Vector((p.x * math.cos(theta), AY + p.x * math.sin(theta), p.y))


def talon_out(u, theta):
    a, b = curve(TALON, max(0.0, u - 0.01)), curve(TALON, min(1.0, u + 0.01))
    d = (b - a).normalized()
    # rotate the tangent (r, z) by 90 degrees: away from the field axis
    return Vector((d.y * math.cos(theta), d.y * math.sin(theta), -d.x))


def talon(body, crystals, theta):
    for i, (u0, u1) in enumerate(SEGMENTS):
        tip = i == 2

        def path(t, a=u0, b=u1):
            return talon_pt(lin(a, b, t), theta)

        def out(t, a=u0, b=u1):
            return talon_out(lin(a, b, t), theta)

        # plates like armour: broad and high at the pod side, drawn out to a point that reaches over the next joint
        size = (1.12, 1.0, 0.92)[i]
        point = 0.0012 if tip else 0.0052

        def half(t):
            return size * 0.0245 * (1 - t) ** (0.80 if tip else 0.50) * (0.80 + 0.45 * t) + point

        def high(t):
            return size * 0.0165 * (1 - t) ** 0.55 * (0.72 + 0.55 * t) + point * 0.8
        ends = (0.22, 0.02 if tip else 0.05)
        # pearl shell outside, the darker flesh of the claw peeks out on the inside
        body.add(geo_limb(path, out, half, high, lambda t, h=high: h(t) * 0.42, seg(15, 6), seg(16, 6), ends[0],
                          ends[1], 2.1, 0.42), None, "gg_perl")
        if Detail.lod < 2:
            body.add(geo_limb(lambda t: path(0.05 + 0.88 * t) - out(0.05 + 0.88 * t).normalized() * 0.0035, out,
                              lambda t: half(0.05 + 0.88 * t) * 0.72, lambda t: 0.002,
                              lambda t: high(0.05 + 0.88 * t) * 0.80, seg(10, 4), seg(10, 4), 0.2,
                              0.2 if not tip else 0.03, 2.0), None, "gg_schale")
            # light vein in the ridge of the shell, part of the joint in front of it so the pulse runs through
            def ridge(t, p=path, o=out, h=high):
                s = lin(0.22, 0.80, t)
                return p(s) + o(s).normalized() * (h(s) * 0.99)
            crystals[2 - i].add(geo_limb(ridge, out, lambda t: 0.0006 + 0.0034 * math.sin(math.pi * t), lambda t: 0.0016,
                                         rows=seg(10, 5), n=6, e0=0.3, e1=0.3), None, "glow_violet_mitte")
    for k, u in enumerate(JOINTS):
        d = (talon_pt(u + 0.01, theta) - talon_pt(u - 0.01, theta)).normalized()
        o = talon_out(u, theta)
        length, r = ((0.054, 0.0125), (0.058, 0.0145), (0.046, 0.0150))[k]
        crystals[k].add(geo_shard(length * 0.55, length * 0.55, r, 6 if Detail.lod < 2 else 4, 0.86, 0.16), frame_m(
            talon_pt(u, theta), d.cross(o) * -1, o, d), "glow_violet_hell")


# ------------------------------------------------------------------ hovering crescents with the ring crystals
def crescent(body, gems, theta):
    span = math.radians(27.0)
    r0 = 0.1520

    def path(t):
        a = theta + span * (2 * t - 1)
        r = r0 + 0.004 * (2 * t - 1) ** 2
        return Vector((r * math.cos(a), AY + r * math.sin(a), RING_Z - 0.010 * (2 * t - 1) ** 2))

    def out(t):
        a = theta + span * (2 * t - 1)
        return Vector((math.cos(a), math.sin(a), 0))

    def swell(t):
        return max(0.0, math.sin(math.pi * t)) ** 0.75

    body.add(geo_limb(path, out, lambda t: 0.0022 + 0.0165 * swell(t), lambda t: 0.0018 + 0.0072 * swell(t),
                      lambda t: 0.0014 + 0.0050 * swell(t), seg(18, 7), seg(14, 6), 0.06, 0.06, 2.2, 0.2), None,
             "gg_perl")
    n = out(0.5)
    base = RC + n * r0
    side = Vector((-n.y, n.x, 0))
    if Detail.lod < 2:
        collar = frame_m(base + n * 0.0062, side, (0, 0, 1), n) @ Matrix.Diagonal((1.0, 1.0, 1.0, 1.0))
        body.add(geo_torus(0.0125, 0.0036, 0.0042, seg(20, 8), seg(8, 4)), collar, "gg_perl_tief")
    gems.add(geo_shard(0.0300, 0.0260, 0.0115, 6, 1.0, 0.20), frame_m(base, side, (0, 0, 1), n), "glow_violet_hell")


# ------------------------------------------------------------------ the gravity field
def field(feld, welle):
    core = Matrix.Translation(RC)
    feld.add(geo_ball(0.0330, seg(24, 8), seg(12, 5)), core, "glow_violet_hell")
    arms = 5
    for k in range(arms):
        a0 = 2 * math.pi * k / arms
        reach = (0.108, 0.092, 0.104, 0.088, 0.098)[k]

        def path(t, a0=a0, reach=reach):
            r = lin(0.0300, reach, t)
            a = a0 + 2.35 * t ** 0.8
            return RC + Vector((r * math.cos(a), r * math.sin(a), 0.020 * (t - 0.35) * t))

        feld.add(geo_limb(path, lambda t: Vector((0, 0, 1)), lambda t: 0.0105 * (1 - t) ** 0.7 + 0.0008,
                          lambda t: 0.0042 * (1 - t) ** 0.5 + 0.0006, rows=seg(22, 8), n=seg(8, 4), e0=0.05, e1=0.03,
                          box=2.0), None, "glow_violet_mitte" if k % 2 == 0 else "glow_violet_tief")
    # caught shards drifting between the arms
    for ang, r, z, size in ((20, 0.074, 0.022, 0.0085), (118, 0.088, -0.018, 0.0070), (196, 0.066, 0.026, 0.0065),
                            (265, 0.084, 0.012, 0.0090), (322, 0.070, -0.026, 0.0070)):
        a = math.radians(ang)
        pos = RC + Vector((r * math.cos(a), r * math.sin(a), z))
        axis = Vector((math.cos(a * 3 + 1), math.sin(a * 2), 0.7))
        feld.add(geo_shard(size * 1.3, size * 0.9, size * 0.62, 5, 0.9, 0.25), K.axis_frame(pos, axis), "glow_violet_hell")
    # the hoop swells between the crescents and thins out below the talons
    n, m = seg(64, 16), seg(8, 4)
    verts = []
    for i in range(n):
        a = 2 * math.pi * i / n
        r = 0.0024 + 0.0028 * abs(math.cos(2 * a)) ** 1.5
        for k in range(m):
            b = 2 * math.pi * k / m
            q = WAVE_R + r * math.cos(b)
            verts.append((q * math.cos(a), q * math.sin(a), r * math.sin(b)))
    faces = [(i * m + k, (i + 1) % n * m + k, (i + 1) % n * m + (k + 1) % m, i * m + (k + 1) % m)
             for i in range(n) for k in range(m)]
    welle.add((verts, faces), Matrix.Translation((0, AY, WAVE_Z)), "glow_violet_mitte")


# ------------------------------------------------------------------ grip
HANDLE = [(0.0, Vector((0, 0.0600, 0.0170))), (0.35, Vector((0, 0.0140, 0.0030))), (0.70, Vector((0, -0.0420, -0.0070))),
        (1.0, Vector((0, -0.0900, -0.0170)))]


def grip(body, kern):
    def path(t):
        return curve(HANDLE, t)

    def back(t):
        return Vector((0, 0.12, -1))

    def wave(t):               # soft finger swells
        return 1 + 0.035 * math.cos(2 * math.pi * 4 * (t - 0.10))

    def swell(t):
        return 1.0 + 0.10 * math.sin(math.pi * t) + 0.10 * max(0.0, 0.25 - t) * 4

    body.add(geo_limb(path, back, lambda t: 0.0245 * swell(t), lambda t: 0.0250 * swell(t),
                      lambda t: 0.0265 * swell(t) * wave(t), seg(30, 8), seg(20, 8), 0.05, 0.12, 2.3), None, "gg_nacht")
    # pearl scales run down the back of the grip like a spine
    for i, (t0, t1) in enumerate(((0.10, 0.44), (0.36, 0.69), (0.61, 0.97))):
        def surf(t, s, a=t0, b=t1, i=i):
            u = lin(a, b, t)
            c = path(u)
            w = 0.0245 * swell(u) + 0.0012
            d = 0.0250 * swell(u) + 0.0012 + 0.0040 * t ** 2
            ang = s / d
            n = Vector((math.sin(ang), 0.12 * math.cos(ang), -math.cos(ang)))
            return c + Vector((math.sin(ang) * w, 0, -math.cos(ang) * d)), n.normalized()
        body.add(geo_petal(surf, lambda t: 0.0200 * (1 - 0.35 * t), lambda t: 0.0050, seg(10, 5), seg(12, 6), 0.4, 0.5),
                 None, "gg_perl" if i != 1 else "gg_perl_tief")
    # butt: a pearl cup holding a crystal
    end = path(0.97)
    d = (path(1.0) - path(0.94)).normalized()
    cup = frame_m(end, (1, 0, 0), d.cross(Vector((1, 0, 0))), d) @ Matrix.Diagonal((1.0, 1.08, 1.0, 1.0))
    body.lathe(cup, [(0.0, -0.010), (0.0225, -0.012), (0.0285, -0.006), (0.0290, 0.001), (0.0245, 0.0085),
                     (0.0150, 0.0115), (0.0, 0.0115)], "gg_perl", n=24)
    kern.add(geo_shard(0.0110, 0.010, 0.0105, 6), frame_m(end + d * 0.0110, (1, 0, 0), d.cross(Vector((1, 0, 0))), d),
             "glow_violet_mitte")
    # guard: a free fang from the belly of the pod, its point hovers in front of the grip
    fang = [(0.0, Vector((0, 0.0250, 0.1080))), (0.35, Vector((0, -0.0080, 0.1010))), (0.7, Vector((0, -0.0420, 0.0820))),
            (1.0, Vector((0, -0.0680, 0.0520)))]
    body.add(geo_limb(lambda t: curve(fang, t), lambda t: Vector((0, -0.4, 1)),
                      lambda t: 0.0130 * (1 - t) ** 0.7 + 0.0030, lambda t: 0.0085 * (1 - t) ** 0.6 + 0.0025,
                      rows=seg(16, 6), n=seg(12, 6), e0=0.05, e1=0.08), None, "gg_perl")


# ------------------------------------------------------------------ build / animate
def shape(t):
    Detail.lod = t.lod
    body = t.part("Gehaeuse")
    ring_gems = t.part("Ringkristalle", tuple(RC))
    feld = t.part("Feld", tuple(RC))
    welle = t.part("Welle", (0.0, AY, WAVE_Z))
    crystals = [t.part("Strebenkristall_%d" % (i + 1), (0.0, AY, z)) for i, z in enumerate((0.37, 0.30, 0.20))]
    kern = t.part("Kern", (0.0, AY, 0.10))
    pod(body, kern)
    for a in TALON_ANGLES:
        talon(body, crystals, math.radians(a))
    for a in (0.0, 90.0, 180.0, 270.0):
        crescent(body, ring_gems, math.radians(a))
    field(feld, welle)
    grip(body, kern)


def build():
    t = K.Tool(NAME, CATEGORY, "Gravitationsgreifer (Alien) v4: offene Klaue aus vier Krallen mit je drei schwebenden "
                               "Perlmuttsegmenten und Kristallgelenken, vier schwebende Sicheln mit Ringkristallen, "
                               "Schwerefeld als Wirbel mit Kern. Pivot = Griffmitte, +Z = Feldachse.")
    t.build_levels(shape, BUDGET)
    animate(t)
    return t


def shot_weight(time):
    """Same envelope as Player/ToolRig.cs (smoothstep rise and fall)."""
    def ease(x):
        return x * x * (3 - 2 * x)
    if time < SHOT_RISE:
        return ease(time / SHOT_RISE)
    return ease(min(1.0, max(0.0, 1 - (time - SHOT_RISE) / SHOT_FALL)))


IDLE_FRAMES = 192          # 8 s: exactly one turn at 45 deg/s
USE_FRAMES = 36            # 1.5 s: rise 0.3 s, fall 1.1 s, rest


def animate(t):
    """Idle 0-192 (field turns once, loops), Einsatz 192-228 (field contracts and whirls, the hoop runs back)."""
    fps = K.FPS
    for f in range(IDLE_FRAMES + 1):
        # the kit's B() is a mirror: key_angle(theta) becomes AngleAxis(-theta) in Unity, so the take keys the
        # negated RIG angle to turn the same way as the game
        t.key_angle("Feld", f, (0, 0, 1), -IDLE_SPIN * f / fps)
        if f in (0, IDLE_FRAMES):
            t.key_scale("Feld", f, 1.0)
    for f in (0, IDLE_FRAMES):
        t.key_offset("Welle", f, (0, 0, 0))
        t.key_scale("Welle", f, 1.0)
    angle = IDLE_SPIN * IDLE_FRAMES / fps
    prev_w = 0.0
    for i in range(1, USE_FRAMES + 1):
        f = IDLE_FRAMES + i
        w = shot_weight(i / fps)
        # trapezoid integral of the spin speed, like the game's integration over the frame
        angle += (IDLE_SPIN + (WORK_SPIN - IDLE_SPIN) * (prev_w + w) / 2) / fps
        prev_w = w
        t.key_angle("Feld", f, (0, 0, 1), -angle)
        t.key_scale("Feld", f, 1 + (FIELD_SQUEEZE - 1) * w)
        t.key_offset("Welle", f, (0, 0, -WAVE_BACK * w))
        t.key_scale("Welle", f, 1 + (WAVE_SQUEEZE - 1) * w)
    t.section("Idle", 0, True)
    t.section("Einsatz", IDLE_FRAMES, False)
    t.end(IDLE_FRAMES + USE_FRAMES)
    t.name_actions("Gravitationsgreifer")
