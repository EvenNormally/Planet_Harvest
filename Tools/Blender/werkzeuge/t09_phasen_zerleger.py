"""09 Phasen-Zerleger (AlienTool_PhaseSplitter), redesign after Docs/Art/ART_BIBLE.md "Alien-Tech", accent mint.

The tool shows what it does: its own pearl body is cut into slanted phase slices that hover apart, thinner and thinner
towards the front, with light standing in the cuts. A long nose crystal ends the row. Around the free axis three
lamellae reach forward: a pearl sickle each, and below it a row of floating crystal slats, all leaning towards the
target. Between them stands the cut field: a stack of triangular frames whose corners meet the lamellae.

Unity space, metres, +Z = working direction, origin = centre of the grip.

Moving parts (names, pivots and axes are a contract with Assets/_Game/Player/ToolRigs.cs):
  Lamelle_1..3   pearl sickles, swing about their tangential root axis
  Kristall_1..3  crystal slats (glow only), children of their Lamelle; glow pulses out of phase while held
  Kern           light in the cuts, nose, tail and butt crystals (glow only); flashes with every use
  Schnittfeld    cut field (glow only) between the lamellae around the free axis; scale 0 -> 1 per use
Everything else is the static Gehaeuse.

Rest pose (frame 0) is the modelled pose with the Schnittfeld at scale 1, because the game reads its rest scale from
the imported transform and multiplies the rig value onto it (Player/ToolRigBinding). Frame 0 hides the field for the
review renders (hide_render) and lies outside the clips; the preview clips start at frame 1 with the field at ~0.
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K
from t08_gravitationsgreifer import (Detail, curve, frame_m, geo_limb, geo_petal, geo_shard, geo_torus, lin, seg,
                                     spow)

NAME = "AlienTool_PhaseSplitter"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienPhaseSplitter"

# ---- contract with the kit (KIT_READY.md)
OLD_SIZE = (0.196, 0.273, 0.533)
SLOTS_MAX = 4
BUDGET = (25000, 8000, 2000)

# pearl shells, one dark grip tone, one accent (AlienToolFx.Accent: 0.45, 1.00, 0.74) in three depths
K.PALETTE.update({
    "ps_perl": ((0.84, 0.91, 0.91), K.ALIEN),
    "ps_perl_tief": ((0.62, 0.77, 0.79), K.ALIEN),
    "ps_schale": ((0.17, 0.25, 0.31), K.ALIEN),
    "ps_nacht": ((0.10, 0.13, 0.17), K.JOINT),
    "glow_mint_mitte": ((0.08, 0.70, 0.42), K.CRYSTAL),
    "glow_mint_hell": ((0.25, 0.90, 0.54), K.CRYSTAL),
    "glow_mint_tief": ((0.03, 0.45, 0.30), K.CRYSTAL),
})

AY = 0.076           # height of the free centre axis above the grip centre
Z_ROOT = 0.262       # pivots of the lamellae and of the cut field
ANGLES = (90.0, 225.0, 315.0)   # lamellae around the axis (deg from +X towards +Y)

PIVOTS = {"Kern": (0.0, AY, 0.200), "Schnittfeld": (0.0, AY, Z_ROOT)}
PIVOTS.update({f"Lamelle_{_i + 1}": (0.072 * math.cos(math.radians(_a)), AY + 0.072 * math.sin(math.radians(_a)), Z_ROOT)
               for _i, _a in enumerate(ANGLES)})

# ---- motion (the game uses the same numbers through RIG below)
HZ = 0.5             # out-of-phase breathing of the lamellae while held (one period = the 48-frame Idle loop)
SWING_PULSE = 1.4    # deg, idle breathing of each lamella
SWING_WORK = 3.0     # deg, lamellae open slightly and hold still (synchronised) while working

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
# drive: synchronises the lamellae after a successful cut and holds while the held button keeps cutting (cooldown
# 1.6 s < hold 1.9 s); shot: one cut field per use (rise 0.2 s, fall 1.0 s).
PROFILE = {"spin_up": 0.25, "spin_down": 0.6, "hold": 1.9, "shot_rise": 0.2, "shot_fall": 1.0}
HAND = {"scale": 0.96}
# review cameras (tag, yaw, pitch; Unity Euler(pitch, yaw, 0))
VIEWS = (("1_vorne-schraeg", 136.0, 14.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 28.0, 28.0))
SHOTS = (("einsatz", dict(yaw=136, pitch=14, frame=55)),)


def swing_axis(theta):
    """Tangential axis of a lamella root: a positive angle (Unity AngleAxis) moves the tip away from the axis."""
    a = math.radians(theta)
    return [round(-math.sin(a), 5), round(math.cos(a), 5), 0.0]


RIG = []
for _k, _theta in enumerate(ANGLES):
    RIG.append({"part": f"Lamelle_{_k + 1}", "kind": "swing", "by": "drive", "axis": swing_axis(_theta),
                "idle": 0.0, "work": SWING_WORK, "pulse_idle": SWING_PULSE, "pulse_work": 0.0,
                "hz_idle": HZ, "hz_work": HZ, "phase": round(_k / 3, 5)})
for _k in range(3):
    RIG.append({"part": f"Kristall_{_k + 1}", "kind": "glow", "by": "drive", "idle": 1.7, "work": 3.6,
                "pulse_idle": 0.7, "pulse_work": 0.0, "hz_idle": HZ, "hz_work": HZ, "phase": round(_k / 3, 5)})
RIG += [
    {"part": "Kern", "kind": "glow", "by": "shot", "idle": 1.9, "work": 3.8, "pulse_idle": 0.25, "pulse_work": 0.0,
     "hz_idle": HZ, "hz_work": HZ},
    {"part": "Schnittfeld", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0},
    {"part": "Schnittfeld", "kind": "glow", "by": "shot", "idle": 3.2, "work": 3.2, "pulse_idle": 0.0,
     "pulse_work": 0.5, "hz_idle": 4.0, "hz_work": 4.0},
]


# ------------------------------------------------------------------ the sliced body
# half width and half height of the uncut body along the axis
HULL = [(-0.074, Vector((0.010, 0.010))), (-0.060, Vector((0.027, 0.028))), (-0.030, Vector((0.042, 0.045))),
        (0.020, Vector((0.052, 0.058))), (0.070, Vector((0.055, 0.062))), (0.120, Vector((0.051, 0.058))),
        (0.160, Vector((0.043, 0.049))), (0.185, Vector((0.035, 0.040)))]
LEAN = math.tan(math.radians(24.0))      # the cuts lean forward at the top, parallel to the grip
SLICES = ((-0.068, -0.018), (-0.006, 0.037), (0.050, 0.082), (0.096, 0.120), (0.134, 0.150), (0.163, 0.172))


def hull_ring(z, scale, n, lean=1.0, dz=0.0):
    w = curve(HULL, z)
    out = []
    for k in range(n):
        a = 2 * math.pi * k / n
        x, y = w.x * scale * spow(math.cos(a), 2.3), w.y * scale * spow(math.sin(a), 2.3)
        out.append((x, AY + y, z + dz + LEAN * lean * y))
    return out


def geo_rings(rings):
    """Closed body from equally sized rings; a ring of length one is a pole."""
    verts, faces, idx = [], [], []
    for r in rings:
        idx.append(list(range(len(verts), len(verts) + len(r))))
        verts += [tuple(v) for v in r]
    for a, b in zip(idx, idx[1:]):
        n = max(len(a), len(b))
        if len(a) == 1:
            faces += [(a[0], b[(k + 1) % n], b[k]) for k in range(n)]
        elif len(b) == 1:
            faces += [(a[k], a[(k + 1) % n], b[0]) for k in range(n)]
        else:
            faces += [(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]) for k in range(n)]
    return verts, faces


def body_slices(body, kern):
    n = seg(44, 10)
    far = Detail.lod == 2
    for i, (z0, z1) in enumerate(SLICES):
        tail = i == 0
        rim = min(0.0046, (z1 - z0) * 0.42)
        rings = []
        if tail:
            rings.append([(0, AY, z0 - 0.002)])
            zs = [z0 + 0.0008, z0 + 0.0040, z0 + 0.0110, z0 + 0.0210, z0 + 0.0330]
            if Detail.lod:
                zs = zs[1::2]
            # the tail is a closed drop, the lean of the cuts fades in towards the first one
            rings += [hull_ring(z, 1.0, n, min(1.0, (z - z0) / 0.045)) for z in zs]
        else:
            rings.append([(0, AY, z0 + 0.0030)])
            if not far:
                rings += [hull_ring(z0, 0.70, n, 1, 0.0030), hull_ring(z0, 0.86, n)]
            rings.append(hull_ring(z0 + rim * 0.3, 0.955, n))
            rings.append(hull_ring(z0 + rim, 1.0, n))
            if z1 - z0 > 0.03 and not far:
                rings.append(hull_ring((z0 + z1) / 2, 1.0, n))
        rings += [hull_ring(z1 - rim, 1.0, n), hull_ring(z1 - rim * 0.3, 0.955, n)]
        if not far:
            rings += [hull_ring(z1, 0.86, n), hull_ring(z1, 0.70, n, 1, -0.0030)]
        rings.append([(0, AY, z1 - 0.0030)])
        body.add(geo_rings(rings), None, "ps_perl" if i % 2 == 0 else "ps_perl_tief")
        # light standing in the cut in front of this slice: a lens that touches neither side
        if i < len(SLICES) - 1:
            z = (z1 + SLICES[i + 1][0]) / 2
            inner = [[hull_ring(z, 0.62, n, 1, o)] for o in (-0.0046, 0.0046)] if not far else [[], []]
            kern.add(geo_rings([[(0, AY, z - 0.0052)]] + inner[0] + [hull_ring(z, 0.80, n)] + inner[1] +
                               [[(0, AY, z + 0.0052)]]), None, "glow_mint_mitte")
    # nose crystal on the free axis, tail crystal towards the player in a pearl calyx
    kern.add(geo_shard(0.0560, 0.0200, 0.0230, 6, 1.0, 0.12, 0.35), Matrix.Translation((0, AY, 0.2030)), "glow_mint_hell")
    tail = frame_m((0, AY, SLICES[0][0] - 0.001), (1, 0, 0), (0, -1, 0), (0, 0, -1))
    body.add(geo_torus(0.0135, 0.0055, 0.0065, seg(22, 8), seg(8, 4)), tail, "ps_perl_tief")
    kern.add(geo_shard(0.0110, 0.0100, 0.0112, 6), tail, "glow_mint_hell")


MANTLE = [(0.00, Vector((0, 0.1010, -0.0940))), (0.22, Vector((0, 0.1310, -0.0600))),
          (0.50, Vector((0, 0.1490, 0.0060))), (0.78, Vector((0, 0.1490, 0.0740))), (1.00, Vector((0, 0.1400, 0.1300)))]


def mantle(body):
    """A sickle hovering over the back: it carries the line of the upper lamella on to the tail."""
    def path(t):
        return curve(MANTLE, t)

    def up(t):
        d = curve(MANTLE, min(1.0, t + 0.01)) - curve(MANTLE, max(0.0, t - 0.01))
        return Vector((0, d.z, -d.y)).normalized()

    def swell(t):
        return max(0.0, math.sin(math.pi * min(1.0, 0.02 + 0.96 * t ** 0.85))) ** 0.8

    body.add(geo_limb(path, up, lambda t: 0.0014 + 0.0190 * swell(t), lambda t: 0.0014 + 0.0075 * swell(t),
                      lambda t: 0.0010 + 0.0030 * swell(t), seg(30, 9), seg(18, 5), 0.03, 0.03, 2.1, 0.45), None,
             "ps_perl_tief")


# ------------------------------------------------------------------ lamellae
# spine line (radius, z) of a sickle; REACH scales the bulge of the lower two, which carry the width of the tool
SPINE = [(0.00, Vector((0.066, 0.170))), (0.17, Vector((0.089, 0.202))), (0.34, Vector((0.102, 0.246))),
         (0.52, Vector((0.103, 0.300))), (0.70, Vector((0.088, 0.358))), (0.86, Vector((0.061, 0.411))),
         (1.00, Vector((0.027, 0.458)))]
REACH = (1.0, 1.14, 1.14)
SLATS = 8


def field_r(z):
    """Corner radius of the cut field: a slim cone that closes ahead of the tips."""
    return lin(0.043, 0.006, (z - 0.276) / 0.166)


def lamella(frame, crystal, k):
    theta = math.radians(ANGLES[k])
    radial = Vector((math.cos(theta), math.sin(theta), 0))
    side = Vector((-math.sin(theta), math.cos(theta), 0))

    def at(r, z, s=0.0):
        return Vector((0, AY, z)) + radial * r + side * s

    def spine(t):
        p = curve(SPINE, t)
        bulge = 1 + (REACH[k] - 1) * math.sin(math.pi * t) ** 0.7
        return p.x * bulge, p.y

    def path(t):
        return at(*spine(t))

    def out(t):
        (r0, z0), (r1, z1) = spine(max(0.0, t - 0.01)), spine(min(1.0, t + 0.01))
        return (radial * (z1 - z0) - Vector((0, 0, r1 - r0))).normalized()

    def half(t):
        return 0.0016 + 0.0135 * max(0.0, math.sin(math.pi * min(1.0, t * 0.96 + 0.02))) ** 0.8

    def high(t):
        return 0.0016 + 0.0085 * max(0.0, math.sin(math.pi * min(1.0, t * 0.96 + 0.02))) ** 0.7

    frame.add(geo_limb(path, out, half, high, lambda t: high(t) * 0.45, seg(36, 10), seg(20, 6), 0.04, 0.02, 2.1, 0.45),
              None, "ps_perl")
    # dark rail on the inside, the slats hover below it
    frame.add(geo_limb(lambda t: path(lin(0.14, 0.90, t)) - out(lin(0.14, 0.90, t)) * 0.0040, out,
                       lambda t: 0.0010 + 0.0062 * math.sin(math.pi * t) ** 0.6, lambda t: 0.002,
                       lambda t: 0.0008 + 0.0046 * math.sin(math.pi * t) ** 0.6, seg(16, 6), seg(8, 4), 0.1, 0.1, 2.0),
              None, "ps_schale")
    # slats: flat crystals from the rail towards the axis, leaning at the target, shorter and shorter
    count = SLATS if Detail.lod < 2 else 4
    for i in range(count):
        u = lin(0.24, 0.88, i / (count - 1))
        r, z = spine(u)
        o = out(u)
        head = at(r, z) - o * (0.0120 + 0.0015 * (1 - u))
        d = (-radial + Vector((0, 0, 0.62))).normalized()
        # every slat ends on the same cone, just outside the corner line of the cut field
        reach = max(0.016, (head - Vector((0, AY, z))).dot(radial) - field_r(z + 0.016) - 0.007) / -d.dot(radial)
        wide = lin(0.0098, 0.0066, i / (count - 1)) * SLATS / count
        m = frame_m(head + d * reach * 0.46, d.cross(side), side, d)
        crystal.add(geo_shard(reach * 0.54, reach * 0.46, wide, 6, 0.36, 0.60), m,
                    "glow_mint_mitte" if i % 2 else "glow_mint_hell")


# ------------------------------------------------------------------ cut field
def cut_field(field):
    """Triangular frames, corners towards the lamellae, closing on a point ahead; three edges tie them together."""
    apex = Vector((0, AY, 0.452))

    def corner(i, z):
        a = math.radians(ANGLES[i])
        r = field_r(z)
        return Vector((r * math.cos(a), AY + r * math.sin(a), z))

    def bar(a, b, w0, w1, color):
        field.add(geo_limb(lambda t: a.lerp(b, t), lambda t: Vector((0, 0.3, 1)), lambda t: lin(w0, w1, t),
                           lambda t: lin(w0, w1, t), rows=3, n=4 if Detail.lod else 6, e0=0.02, e1=0.02, box=2.0), None,
                  color)

    zs = (0.276, 0.306, 0.336, 0.366, 0.396, 0.424)
    for j, z in enumerate(zs if Detail.lod < 2 else zs[::2]):
        w = lin(0.0021, 0.0012, j / 5)
        for i in range(3):
            bar(corner(i, z), corner((i + 1) % 3, z), w, w, "glow_mint_hell" if j % 2 == 0 else "glow_mint_mitte")
    for i in range(3):
        bar(corner(i, 0.268), apex, 0.0013, 0.0008, "glow_mint_hell")
    field.add(geo_shard(0.020, 0.012, 0.0065, 6), Matrix.Translation((0, AY, 0.436)), "glow_mint_hell")


# ------------------------------------------------------------------ grip
HANDLE = [(0.0, Vector((0, 0.0560, 0.0140))), (0.35, Vector((0, 0.0120, 0.0000))), (0.70, Vector((0, -0.0400, -0.0190))),
        (1.0, Vector((0, -0.0800, -0.0380)))]


def grip(body, kern):
    def path(t):
        return curve(HANDLE, t)

    back = Vector((0, 0.36, -1)).normalized()

    def swell(t):
        return 1.0 + 0.08 * math.sin(math.pi * t)

    def wave(t):
        return 1 + 0.035 * math.cos(2 * math.pi * 4 * (t - 0.10))

    body.add(geo_limb(path, lambda t: back, lambda t: 0.0200 * swell(t), lambda t: 0.0215 * swell(t),
                      lambda t: 0.0225 * swell(t) * wave(t), seg(28, 8), seg(20, 8), 0.05, 0.10, 2.3), None, "ps_nacht")
    # back strap: pearl plates cut at the same angle as the body, light gaps between them are left dark on purpose
    for i, (t0, t1) in enumerate(((0.16, 0.40), (0.43, 0.67), (0.70, 0.95))):
        def surf(t, s, a=t0, b=t1):
            u = lin(a, b, t)
            w, d = 0.0200 * swell(u) + 0.0010, 0.0215 * swell(u) + 0.0010
            ang = s / d
            n = (Vector((1, 0, 0)) * math.sin(ang) + back * math.cos(ang)).normalized()
            return path(u) + Vector((1, 0, 0)) * (math.sin(ang) * w) + back * (math.cos(ang) * d), n
        body.add(geo_petal(surf, lambda t: 0.0165, lambda t: 0.0042, seg(9, 5), seg(12, 6), 0.25, 0.25, 3.4), None,
                 "ps_perl" if i != 1 else "ps_perl_tief")
    end = path(0.97)
    d = (path(1.0) - path(0.94)).normalized()
    m = frame_m(end, (1, 0, 0), d.cross(Vector((1, 0, 0))), d) @ Matrix.Diagonal((1.0, 1.10, 1.0, 1.0))
    body.lathe(m, [(0.0, -0.009), (0.0185, -0.011), (0.0240, -0.005), (0.0242, 0.001), (0.0200, 0.0075),
                   (0.0130, 0.0100), (0.0, 0.0100)], "ps_perl", n=24)
    kern.add(geo_shard(0.0100, 0.010, 0.0092, 6), frame_m(end + d * 0.0100, (1, 0, 0), d.cross(Vector((1, 0, 0))), d),
             "glow_mint_mitte")
    # guard: a free fang from below the second slice, its point hovers in front of the grip
    fang = [(0.0, Vector((0, 0.0200, 0.0500))), (0.35, Vector((0, -0.0040, 0.0560))), (0.7, Vector((0, -0.0300, 0.0480))),
            (1.0, Vector((0, -0.0520, 0.0270)))]
    body.add(geo_limb(lambda t: curve(fang, t), lambda t: Vector((0, -0.4, 1)),
                      lambda t: 0.0100 * (1 - t) ** 0.7 + 0.0024, lambda t: 0.0070 * (1 - t) ** 0.6 + 0.0020,
                      rows=seg(16, 6), n=seg(12, 6), e0=0.05, e1=0.08), None, "ps_perl")


# ------------------------------------------------------------------ assembly
def shape(t):
    Detail.lod = t.lod
    body = t.part("Gehaeuse")
    kern = t.part("Kern", (0.0, AY, 0.200))
    body_slices(body, kern)
    mantle(body)
    grip(body, kern)
    for k in range(3):
        pivot = PIVOTS[f"Lamelle_{k + 1}"]
        frame = t.part(f"Lamelle_{k + 1}", pivot)
        crystal = t.part(f"Kristall_{k + 1}", pivot, parent=frame)
        lamella(frame, crystal, k)
    field = t.part("Schnittfeld", (0.0, AY, Z_ROOT))
    cut_field(field)


def build():
    t = K.Tool(NAME, CATEGORY, "Phasen-Zerleger (Alien) v4: in schwebende Scheiben geschnittener Perlmuttkoerper, "
                               "Bugkristall auf der freien Achse, drei Lamellen mit schwebenden Kristallblaettern. "
                               "Pivot = Griffmitte, +Z. Lamellen pulsieren versetzt, Schnittfeld je Einsatz.")
    t.build_levels(shape, BUDGET)
    animate(t)
    return t


# ------------------------------------------------------------------ preview take (same formulas as Player/ToolRig.cs)
IDLE0, IDLE1, END = 1, 49, 109


def _ease(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def _weights(since):
    """(drive, shot) weights `since` seconds after one successful use (None = never used)."""
    if since is None:
        return 0.0, 0.0
    p = PROFILE
    if since <= p["hold"]:
        drive = min(1.0, since / p["spin_up"])
    else:
        drive = max(0.0, min(1.0, p["hold"] / p["spin_up"]) - (since - p["hold"]) / p["spin_down"])
    if since < p["shot_rise"]:
        shot = _ease(since / p["shot_rise"])
    else:
        shot = _ease(1 - (since - p["shot_rise"]) / p["shot_fall"])
    return _ease(drive), shot


def animate(t):
    """Frame 0 rest pose (outside the clips). Idle 1-49: the lamellae breathe a third of a period apart (one period,
    loops). Einsatz 49-109: one cut at frame 49: the lamellae synchronise and open slightly, the cut field grows
    (0.2 s) and fades (1.0 s), the lamellae fall back out of sync after the 1.9 s hold."""
    fps = K.FPS
    for k in range(3):
        t.key_angle(f"Lamelle_{k + 1}", 0, swing_axis(ANGLES[k]), 0.0)
    t.key_scale("Schnittfeld", 0, 1.0)
    field = t.obj("Schnittfeld")
    field.hide_render = True
    field.keyframe_insert("hide_render", frame=0)
    for f in range(IDLE0, END + 1):
        acc = HZ * (f - IDLE0) / fps
        since = None if f < IDLE1 else (f - IDLE1) / fps
        wd, ws = _weights(since)
        for k in range(3):
            v = SWING_WORK * wd + SWING_PULSE * (1 - wd) * math.sin(2 * math.pi * (acc + k / 3))
            # key_angle turns the other way round than Unity's AngleAxis (Unity <-> Blender is a mirror), hence -v
            t.key_angle(f"Lamelle_{k + 1}", f, swing_axis(ANGLES[k]), -v)
        t.key_scale("Schnittfeld", f, max(0.001, ws))
        field.hide_render = ws < 0.002
        field.keyframe_insert("hide_render", frame=f)
    t.section("Ruhe", 0, False)
    t.section("Idle", IDLE0, True)
    t.section("Einsatz", IDLE1, False)
    t.end(END)
    t.name_actions("PhasenZerleger")
