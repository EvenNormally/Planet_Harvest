"""07 Plasma-Peitsche (AlienTool_PlasmaLash): alien whip, accent magenta (Art Bible "Alien-Tech").

A shell creature with a sting. The grip swings up into a body of four overlapping mother-of-pearl scales over a dark core;
their raised rear edges show the light underneath to the player. In front four petals open round the emitter, out of which
the plasma thread falls: twelve links like the scales, only of light, thinner towards the barb. Below, a horn curls round
the fingers.

Unity space, metres, +Z = working direction, pivot = middle of the grip. Names, pivots, axes and rest pose are those of the
previous model, the motion (PROFILE, RIG) is unchanged:
  Faden_01..Faden_12  joint chain, each link hangs on the previous one, pivot on the joint, swing about X
  Emitter_Kern        emitter core, glow only
  Leuchtadern         light under the scales, eye and pommel ring, glow only
The parts of Faden, Emitter_Kern and Leuchtadern hold nothing but light: the rig sets the glow of their whole renderer.
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K
from t06_resonanzgabel import add_blade, inner_vein, leaf, segment

NAME = "AlienTool_PlasmaLash"
CATEGORY = "AlienTech"
GAME_MODEL = "AlienPlasmaLash"
VIEWS = (("1_vorne-schraeg", 128.0, 22.0), ("2_seite", 90.0, 5.0), ("3_hinten-oben", 40.0, 40.0))

OLD_SIZE = (0.073, 0.224, 0.375)
SLOTS_MAX = 4
BUDGET = (25000, 8000, 2000)

K.PALETTE.update({
    "lash_shell": ((0.92, 0.86, 0.95), K.ALIEN),        # scales
    "lash_rose": ((0.93, 0.74, 0.87), K.ALIEN),         # belly, back of the grip
    "lash_violet": ((0.47, 0.28, 0.62), K.ALIEN),       # petals, horn
    "lash_inner": ((0.27, 0.13, 0.37), K.ALIEN),        # inner sides
    "lash_core": ((0.13, 0.07, 0.17), K.JOINT),
    "lash_grip": ((0.17, 0.11, 0.23), K.JOINT),
    "glow_magenta_deep": ((0.72, 0.10, 0.58), K.CRYSTAL),
    "glow_magenta_hot": ((1.00, 0.58, 0.90), K.CRYSTAL),
})
GLOW, DEEP, HOT = "glow_magenta", "glow_magenta_deep", "glow_magenta_hot"

EMIT = Vector((0.0, 0.0638, 0.23225))
VEINS = Vector((0.0, 0.050, 0.080))

# ------------------------------------------------------------------ thread: the contract of the rig
SEG, SUB = 12, 6
# resting S-curve (z, y): leaves the emitter, falls forward and down, hooks back under the body
THREAD = [(0.23265, 0.06325), (0.24970, 0.06215), (0.27060, 0.05830), (0.28710, 0.05225), (0.30140, 0.04345), (0.31185, 0.03025),
          (0.31680, 0.01650), (0.31515, 0.00220), (0.30800, -0.01155), (0.29590, -0.02365), (0.27775, -0.03410), (0.25300, -0.04290),
          (0.22550, -0.05005), (0.20075, -0.05830), (0.18150, -0.06875), (0.16830, -0.08030), (0.16390, -0.09020), (0.17270, -0.09625)]
JOINTS = [(0.06325, 0.23265), (0.06078, 0.25876), (0.05369, 0.28397), (0.03918, 0.30555), (0.01591, 0.31685), (-0.00891, 0.30984),
          (-0.02698, 0.29108), (-0.03819, 0.26740), (-0.04577, 0.24228), (-0.05261, 0.21694), (-0.06218, 0.19254), (-0.07721, 0.17113)]
BENDS = [-5.4, -10.31, -18.2, -30.18, -41.69, -30.29, -18.57, -8.56, -1.69, 6.32, 13.67, 59.62]

PIVOTS = {f"Faden_{i + 1:02d}": (0.0, y, z) for i, (y, z) in enumerate(JOINTS)}
PIVOTS.update({"Emitter_Kern": tuple(EMIT), "Leuchtadern": tuple(VEINS)})

IDLE_HZ = 0.5          # idle wave: one period = 2 s = the 48-frame Idle loop
WORK_HZ = 2.5          # ripple running down the extended thread
PHASE_STEP = 0.065     # phase lag per segment, the wave travels from the emitter to the tip
LASH_SCALE = 1.30      # the whole thread lashes out longer (uniform scale about the emitter)

PROFILE = {"shot_rise": 0.08, "shot_fall": 0.35}
HAND = {"scale": 1.15}


def _rig():
    rig = [
        {"part": "Emitter_Kern", "kind": "glow", "by": "shot", "idle": 2.4, "work": 4.2, "pulse_idle": 0.45,
         "pulse_work": 0.0, "hz_idle": IDLE_HZ, "hz_work": IDLE_HZ},
        {"part": "Leuchtadern", "kind": "glow", "by": "shot", "idle": 1.8, "work": 3.2, "pulse_idle": 0.35,
         "pulse_work": 0.0, "hz_idle": IDLE_HZ, "hz_work": IDLE_HZ, "phase": 0.25},
    ]
    for i in range(SEG):
        name = f"Faden_{i + 1:02d}"
        phase = round((-PHASE_STEP * i) % 1.0, 4)
        amp = round(1.6 + 0.30 * i, 2)
        # the idle base cancels the wave at accumulator 0, so the game starts (and the take's frame 0 is) exactly in
        # the modelled pose; the wave then wanders through it
        rig.append({"part": name, "kind": "swing", "by": "shot", "axis": [1, 0, 0],
                    "idle": round(-amp * math.sin(2 * math.pi * phase), 3), "work": BENDS[i],
                    "pulse_idle": amp, "pulse_work": 3.0,
                    "hz_idle": IDLE_HZ, "hz_work": WORK_HZ, "phase": phase})
        if i == 0:
            rig.append({"part": name, "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 1.0, "work": LASH_SCALE})
        rig.append({"part": name, "kind": "glow", "by": "shot", "idle": 2.4, "work": 3.8, "pulse_idle": 0.3,
                    "pulse_work": 0.0, "hz_idle": IDLE_HZ, "hz_work": IDLE_HZ, "phase": phase})
    return rig


RIG = _rig()

SHOTS = (
    ("einsatz_seite", dict(yaw=90.0, pitch=8.0, frame=50, fill=1.1)),
    ("einsatz_vorne", dict(yaw=125.0, pitch=18.0, frame=50, fill=1.1)),
    ("spieler", dict(yaw=8.0, pitch=24.0, fill=0.75, focus=(0.0, 0.03, 0.10))),
    ("nah_kopf", dict(yaw=140.0, pitch=18.0, fill=0.55, focus=(0.0, 0.06, 0.18))),
)

# ------------------------------------------------------------------ bodies
GRIP = (0.016, 0.030)
# one line from the pommel through the hand into the body and on to the emitter
SPINE = K.Tube([(0, -0.068, -0.047, 0.0150, 0.0160), (0, -0.050, -0.034, 0.0190, 0.0210), (0, -0.022, -0.0145, 0.0205, 0.0225),
                (0, 0.004, 0.001, 0.0200, 0.0215), (0, 0.034, 0.017, 0.0215, 0.0230), (0, 0.061, 0.043, 0.0250, 0.0285),
                (0, 0.0765, 0.080, 0.0282, 0.0330), (0, 0.0785, 0.120, 0.0275, 0.0300), (0, 0.0730, 0.158, 0.0240, 0.0235),
                (0, 0.0665, 0.192, 0.0180, 0.0175), (0, 0.0640, 0.216, 0.0125, 0.0125)])
HORN = K.Tube([(0, -0.060, -0.050, 0.0030, 0.0030), (0, -0.069, -0.049, 0.0125, 0.0105), (0, -0.081, -0.040, 0.0130, 0.0112), (0, -0.0890, -0.020, 0.0100, 0.0078),
               (0, -0.0875, 0.006, 0.0070, 0.0056), (0, -0.0740, 0.032, 0.0006, 0.0006)])
# petals round the emitter: upper, lower, right (left mirrored)
UPPER = K.Tube([(0, 0.082, 0.168, 0.0100, 0.0050), (0, 0.0985, 0.190, 0.0155, 0.0066), (0, 0.1025, 0.222, 0.0135, 0.0058),
                (0, 0.0850, 0.266, 0.0006, 0.0006)])
LOWER = K.Tube([(0, 0.052, 0.168, 0.0100, 0.0050), (0, 0.0345, 0.189, 0.0145, 0.0064), (0, 0.0300, 0.216, 0.0125, 0.0055),
                (0, 0.0415, 0.252, 0.0006, 0.0006)])
RIGHT = K.Tube([(0.0130, 0.066, 0.174, 0.0050, 0.0100), (0.0250, 0.065, 0.196, 0.0062, 0.0150), (0.0270, 0.064, 0.222, 0.0055, 0.0130),
                (0.0165, 0.064, 0.256, 0.0010, 0.0010)])


def chevron(q, peak):
    """Offset along the line of a scale's edge at q = -1..1 across: a point on the middle line, swept back."""
    return -peak * (1 - abs(q) ** 1.5)


def scale(tube, u0, u1, a0, a1, nu, na, thick, low, high, back, front, flank=0.55):
    """Floating scale: rear and front edge run out into points of depth `back` / `front`; it lies at `low` in front and rises
    to `high` behind, so the light under it shows to the player. `flank` = how much shorter it is at its two lower ends."""
    def fn(s, t):
        q = 2 * t - 1
        rear = u0 + chevron(q, back) + 0.10 * (u1 - u0) * abs(q) ** 6
        u = rear + (u1 + chevron(q, front) - flank * (u1 - u0) * abs(q) ** 4 - rear) * s
        deg = a0 + (a1 - a0) * t
        return tube.at(u, deg, low + (high - low) * (1 - s) ** 1.8), tube.normal(u, deg)
    return K.geo_plate(fn, nu, na, thick)


def grip(t, body, glow):
    body.add(SPINE.skin(t.pick(44, 20, 9), t.pick(24, 14, 8)), None, "lash_core")
    # small scales run down the back of the hand, bone knuckles between them
    for i in range(4):
        u = 0.085 + 0.066 * i
        body.add(scale(SPINE, u, u + 0.060, 38, 142, t.pick(8, 4, 2), t.pick(10, 5, 2), 0.0034, 0.0016, 0.0046, 0.018, 0.010), None,
                 "lash_rose", keep=True)
    for i in range(3):
        u = 0.125 + 0.068 * i
        body.add(SPINE.vein([(u + 0.022, -62), (u + 0.010, -15), (u, 25)], 0.0074, t.pick(8, 5, 3), t.pick(5, 2, 1), 0.0004, 0.6), None, "bone")
        body.add(SPINE.vein([(u + 0.022, 242), (u + 0.010, 195), (u, 155)], 0.0074, t.pick(8, 5, 3), t.pick(5, 2, 1), 0.0004, 0.6), None, "bone")
    # pommel: horn round the fingers, floating ring
    na = t.pick(16, 10, 5)
    body.add(HORN.skin(t.pick(22, 11, 5), na), None, "lash_violet", keep=True)
    c, f = SPINE.frame(0.025)[:2]
    glow.add(K.geo_torus(0.0235, 0.0021, t.pick(36, 18, 9), t.pick(8, 5, 3)), K.axis_frame(c, f), GLOW, keep=True)


def body_scales(t, body, glow):
    # (rear, front, rise of the rear edge, depth of the rear point, of the front point); the first one makes room for the eye
    rows = ((0.455, 0.560, 0.0075, -0.035, 0.030), (0.588, 0.682, 0.0085, 0.030, 0.030), (0.710, 0.792, 0.0080, 0.030, 0.028),
            (0.820, 0.892, 0.0070, 0.028, 0.0))
    for i, (u0, u1, high, back, front) in enumerate(rows):
        body.add(scale(SPINE, u0, u1, -52, 232, t.pick(9, 5, 2), t.pick(28, 14, 7), 0.0056, 0.0026, high, back, front), None,
                 "lash_shell", keep=True)
        if i:           # light in the gap behind the scale
            rowsv = [(u0 - 0.004 + chevron(2 * k / 8 - 1, back), -48 + 276 * k / 8) for k in range(9)]
            glow.add(SPINE.vein(rowsv, 0.0120, t.pick(7, 4, 3), t.pick(3, 1, 1), 0.0006, 0.45), None, GLOW, keep=True)
    # belly shell
    body.add(SPINE.plate(0.36, 0.90, 238, 302, t.pick(22, 11, 4), t.pick(8, 4, 2), 0.0044, 0.0030, leaf(0.9, 0.9)), None, "lash_rose")


def flower(t, body, glow):
    na = t.pick(18, 10, 6)
    nu = t.pick(16, 8, 4)
    for tube, flip in ((RIGHT, False), (RIGHT, True)):
        geo = segment(tube, 0.0, 0.985, nu, na, 0.55, 0.30, 0.0)
        add_blade(body, K.mirrored(geo) if flip else geo, na, "lash_violet", "lash_inner")
        vein = inner_vein(t, tube, 0.0, 0.985, 0.55, 0.30, 0.42, 0.90)
        glow.add(K.mirrored(vein) if flip else vein, None, GLOW)
    for tube in (UPPER, LOWER):
        body.add(tube.skin(nu, na), None, "lash_violet", keep=True)
    # bone ring that the petals stand round
    body.add(K.geo_torus(0.0165, 0.0036, t.pick(32, 16, 8), t.pick(8, 5, 3)), K.trs((EMIT.x, EMIT.y, 0.2130)), "bone")


def eye(t, body, glow):
    """Lens on the shoulder, looks back at the player."""
    body.add(scale(SPINE, 0.352, 0.452, 18, 162, t.pick(9, 5, 2), t.pick(18, 9, 4), 0.0044, 0.0020, 0.0046, 0.026, 0.0), None,
             "lash_rose", keep=True)
    m = SPINE.matrix(0.395, 90, 0.0052)
    body.add(K.geo_torus(0.0135, 0.0030, t.pick(32, 16, 8), t.pick(8, 5, 3)), m, "bone", keep=True)
    glow.add(K.geo_ellipsoid(0.0122, 0.0122, 0.0042, t.pick(24, 12, 8), t.pick(6, 4, 3)), m, DEEP, keep=True)
    glow.add(K.geo_ellipsoid(0.0062, 0.0062, 0.0058, t.pick(16, 8, 6), t.pick(6, 4, 3)), m, HOT)


def emitter(t, core):
    core.add(K.geo_gem(0.0112, 0.0150, 0.0130, 8, 0.003), Matrix.Translation(EMIT + Vector((0, 0, -0.004))), HOT, keep=True)
    core.add(K.geo_torus(0.0182, 0.0017, t.pick(36, 18, 10), t.pick(7, 4, 3)), Matrix.Translation(EMIT + Vector((0, 0, -0.002))), GLOW, keep=True)


def thread_radius(s):
    return 0.0066 * (1.0 - 0.42 * s)


def thread(t):
    """Twelve links of light: slim at the joints, full in the middle, a bright bead on every joint, a barb at the end."""
    path = [Vector((0.0, y, z)) for z, y in K.catmull(THREAD, 12)]
    dist = [0.0]
    for a, b in zip(path, path[1:]):
        dist.append(dist[-1] + (b - a).length)

    def nearest(p):
        i = min(range(len(path)), key=lambda k: (path[k] - p).length)
        return dist[i]

    # the barb is straight: its line is the one the rig stretches out
    end = Vector((0.0, JOINTS[-1][0], JOINTS[-1][1])).lerp(path[-1], 1.35)

    def at(d):
        i = next((k for k in range(len(dist) - 1) if dist[k + 1] >= d), len(dist) - 2)
        return path[i].lerp(path[i + 1], (d - dist[i]) / max(1e-9, dist[i + 1] - dist[i]))
    joints = [Vector((0.0, y, z)) for y, z in JOINTS]
    marks = [nearest(j) for j in joints] + [dist[-1]]
    parent, right = None, Vector((1, 0, 0))
    steps, sides = t.pick(9, 5, 2), t.pick(10, 6, 3)
    for i in range(SEG):
        link = t.part(f"Faden_{i + 1:02d}", tuple(joints[i]), parent=parent)
        link.keep = True
        last = i == SEG - 1
        r = thread_radius(i / (SEG - 1))
        rings = []
        for k in range(steps + 1):
            q = k / steps
            d = marks[i] + (marks[i + 1] - marks[i]) * q
            p = joints[i] if k == 0 else joints[i].lerp(end, q) if last else at(d)
            f = (end - joints[i] if last else at(min(dist[-1], d + 0.001)) - at(max(0.0, d - 0.001))).normalized()
            up = f.cross(right).normalized()
            full = (0.40 + 0.75 * math.sin(math.pi * min(1.0, q * (0.95 if not last else 1.0))) ** 1.2)
            if last:                # barb: broad behind, sharp in front
                full = 0.45 + 1.55 * math.sin(math.pi / 2 * q / 0.3) if q < 0.3 else 2.0 * (1 - (q - 0.3) / 0.7) + 0.03
            rings.append([p + right * (r * full * 1.05 * x) + up * (r * full * 0.95 * y) for x, y in K.circle(1, sides)])
        link.add(K.geo_loft(rings), None, GLOW)
        f = (at(marks[i] + 0.002) - at(max(0.0, marks[i] - 0.002))).normalized()
        link.add(K.geo_ellipsoid(r * 0.78, r * 0.78, r * 0.78, t.pick(10, 6, 4), t.pick(6, 4, 2)), K.axis_frame(joints[i], f), HOT)
        parent = link


def shape(t):
    body = t.part("Gehaeuse")
    glow = t.part("Leuchtadern", tuple(VEINS))
    grip(t, body, glow)
    body_scales(t, body, glow)
    flower(t, body, glow)
    eye(t, body, glow)
    emitter(t, t.part("Emitter_Kern", tuple(EMIT)))
    thread(t)


def build():
    t = K.Tool(NAME, CATEGORY, "Plasma-Peitsche v4: Perlmuttschuppen ueber dunklem Kern, vier Blaetter um den Emitter, Energiefaden aus "
                               "zwoelf Gliedern; Pivot = Griff, +Z. Faden_01..12 = Gelenkkette (Schwenk um X), Emitter_Kern und "
                               "Leuchtadern leuchten.")
    t.build_levels(shape, BUDGET)
    animate(t)
    return t


# ------------------------------------------------------------------ preview take (same maths as Player/ToolRig.cs)
def _ease(x):
    return x * x * (3 - 2 * x)


def _shot(tt):
    if tt is None:
        return 0.0
    rise, fall = PROFILE["shot_rise"], PROFILE["shot_fall"]
    if tt < rise:
        return _ease(tt / rise)
    return _ease(min(1.0, max(0.0, 1 - (tt - rise) / fall)))


def simulate(frames, strike_frame=None, fps=K.FPS, sub=8):
    """Steps the rig like ToolRig.Step (accumulators integrate the eased weight) -> values per frame and channel."""
    acc = [0.0] * len(RIG)
    out = []
    since = None
    dt = 1.0 / fps / sub
    for f in range(frames + 1):
        if strike_frame is not None and f == strike_frame:
            since = 0.0
        w = _shot(since)
        vals = []
        for c, ch in enumerate(RIG):
            pulse = ch.get("pulse_idle", 0) + (ch.get("pulse_work", 0) - ch.get("pulse_idle", 0)) * w
            base = ch["idle"] + (ch["work"] - ch["idle"]) * w
            vals.append(base + pulse * math.sin(2 * math.pi * (acc[c] + ch.get("phase", 0))))
        out.append(vals)
        for _ in range(sub):
            w0 = _shot(since)
            for c, ch in enumerate(RIG):
                hz = ch.get("hz_idle", 0) + (ch.get("hz_work", 0) - ch.get("hz_idle", 0)) * w0
                acc[c] = (acc[c] + hz * dt) % 1.0
            if since is not None:
                since += dt
    return out


def animate(t):
    """Idle 0-48 (one wave period, loops), Einsatz 48-62 (strike at 48: unfold, ripple, curl back)."""
    idle_end, end = 48, 62
    values = simulate(end, strike_frame=idle_end)
    for f in range(end + 1):
        vals = values[f]
        if f == idle_end:
            # the idle wave has run exactly one period: frame 48 equals frame 0
            vals = values[0]
        for c, ch in enumerate(RIG):
            if ch["kind"] == "swing":
                # Unity AngleAxis(v, X) is a Blender turn of -v about the mirrored axis (the kit maps points with
                # an improper transform), so the preview keys the negated angle to show the game's motion
                t.key_angle(ch["part"], f, ch["axis"], -vals[c])
            elif ch["kind"] == "scale":
                t.key_scale(ch["part"], f, vals[c])
    t.section("Idle", 0, True)
    t.section("Einsatz", idle_end, False)
    t.end(end)
    t.name_actions("PlasmaPeitsche")
