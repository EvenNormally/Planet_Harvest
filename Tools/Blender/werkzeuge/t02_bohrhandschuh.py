"""02 Bohrhandschuh (DrillGlove) after Werkzeuge/bilder_neu/02_Bohrhandschuh_*.png.

A right-hand armoured glove clenched to a fist: four jointed fingers (cream shells, dark joint drums, orange knuckle
caps and steel plates on the first links), a three-link thumb with an orange base block and a bolt on the -X side,
an orange drill housing on the back of the hand (display with three cyan bars on the -X flank, vents, hatch, rear
grille, two steel pipes down to the hand) carrying the stepped auger spindle above the knuckles, side armour with a
cream slotted panel, a ribbed wrist and the forearm cuff (orange shell, cream band, segmented orange rim, quilted
dark padding inside).

Unity space, metres, +Z = working direction (spindle / fingers), cuff towards -Z, thumb on the -X side (palm down).
Origin = centre of the palm inside the glove. Dimensions are read off the side view (1 px = 0.00056 m, overall
length 0.368 m, origin at px (400, 440)) and the two oblique views.

Moving parts: Spindel (auger, chuck and toothed collar, turns about +Z, pivot on its axis), Anzeige (glow bars),
the finger links <Finger>_1..3 (chains: link 2 hangs on link 1, link 3 on link 2, each pivot on its joint drum, hinge
axis X) and the thumb Daumen_1..3 (same, hinge axis X). Static: Gehaeuse (hand, housing, pipes, armour) and
Manschette (forearm cuff).
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "DrillGlove"
CATEGORY = "Tools"
GAME_MODEL = "DrillGlove"

S = 0.00056          # metres per pixel of the side reference
SPIN_Y = 0.098       # spindle axis height
SPIN_Z = -0.012      # spindle pivot (front of the static bearing collar)
BR_Y = 0.022         # axis height of the forearm cuff

# speeds of the animation (deg/s, Unity AngleAxis about +Z): the auger turns clockwise seen from the wearer
WORK_SPEED = -1080.0
IDLE_SPEED = 0.0
HZ = 0.5             # breathing of the finger links and the display while held

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
# Drive: a successful cut spins the auger up over spin_up s, it stays at work while cuts keep coming (one every 0.24 s,
# hold 0.4 s after the last one) and runs down over spin_down s. shot_*: the display flashes once per cut.
PROFILE = {"spin_up": 8 / 24, "spin_down": 0.75, "hold": 0.4, "shot_rise": 0.04, "shot_fall": 0.18}
# Old glove 1.2 x 0.367 m = 0.44 m; this model is 0.368 m long (1.2 x 0.368 = 0.44 m).
HAND = {"scale": 1.2}
# The reference sheets look at the glove from further round the -X flank (1) and almost along the cuff (3).
VIEWS = (("1_vorne-schraeg", 130.0, 34.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 15.0, 27.0))

FINGERS = (
    # name, x, MCP joint y, z, size
    ("Zeigefinger", -0.0600, 0.0360, 0.0300, 1.00),
    ("Mittelfinger", -0.0200, 0.0375, 0.0340, 1.00),
    ("Ringfinger", 0.0200, 0.0360, 0.0320, 0.97),
    ("Kleinfinger", 0.0585, 0.0330, 0.0250, 0.92),
)
# Closed fist: the first link leans forward-down, the second hangs down the front, the third points back and
# slightly up so the finger tips rest under the palm (rest direction of the links, degrees below +Z).
FINGER_ANGLES = (35.0, 115.0, 200.0)
FINGER_LENGTHS = (0.052, 0.054, 0.040)
FINGER_W, FINGER_H = 0.038, 0.044
GIVE = (2.0, 2.8, 3.5)                       # idle give per link (deg, swing pulse)
GRIP = (2.5, 2.5, 2.0)                       # tension pose while working (deg, positive = clench)

# Thumb: from its hinge on the -X side of the palm down and forward, then across the front underside of the fist in
# front of the index and middle finger (joint points; each link turns about a horizontal axis across it).
THUMB_POINTS = ((-0.0880, -0.0340, -0.0320), (-0.0840, -0.0800, 0.0120), (-0.0600, -0.0840, 0.0500),
                (-0.0220, -0.0820, 0.0700))
THUMB_W, THUMB_H = 0.036, 0.034
# small amplitudes: the thumb lies 3-4 mm under the front edge of the fist and must never touch it
THUMB_GIVE = (0.6, 0.8, 1.0)
THUMB_GRIP = (0.8, 0.8, 0.8)                   # positive = the tip turns down, away from the fist


def _phase(finger, link):
    return 0.11 * finger + 0.07 * link


def _link_channel(part, give, grip, phase):
    # idle base offsets the pulse so that t = 0 is exactly the modelled pose (sin term cancels at the start)
    return {"part": part, "kind": "swing", "axis": [1, 0, 0],
            "idle": round(-give * math.sin(2 * math.pi * phase), 4), "work": grip,
            "pulse_idle": give, "pulse_work": 0.0, "hz_idle": HZ, "hz_work": HZ, "phase": round(phase, 4)}


def _rig():
    rig = [{"part": "Spindel", "kind": "spin", "axis": [0, 0, 1], "idle": IDLE_SPEED, "work": WORK_SPEED},
           {"part": "Anzeige", "kind": "glow", "by": "shot", "idle": 1.6, "work": 3.8, "pulse_idle": 0.5,
            "pulse_work": 0.0, "hz_idle": HZ, "hz_work": HZ, "phase": 0.15}]
    for fi, (name, *_rest) in enumerate(FINGERS):
        for k in range(3):
            rig.append(_link_channel(f"{name}_{k + 1}", GIVE[k], GRIP[k], _phase(fi, k)))
    for k in range(3):
        ch = _link_channel(f"Daumen_{k + 1}", THUMB_GIVE[k], THUMB_GRIP[k], 0.5 + 0.08 * k)
        ch["axis"] = [round(c, 4) for c in thumb_axis(k)]
        rig.append(ch)
    return rig


def thumb_axis(k):
    """Hinge of thumb link k: horizontal, across the link (positive turns its tip down, away from the fist)."""
    a, b = THUMB_POINTS[k], THUMB_POINTS[k + 1]
    dx, dz = b[0] - a[0], b[2] - a[2]
    n = math.hypot(dx, dz)
    return (dz / n, 0.0, -dx / n)


# Part motions in the hand (Player/ToolRig.cs). value = base + pulse * sin(2*pi*(phase_accumulator + phase)), with
# base = lerp(idle, work, weight) and pulse = lerp(pulse_idle, pulse_work, weight); spin integrates idle/work as deg/s.
# Swing about +X with a positive angle curls a link (tip towards the palm).
RIG = _rig()

K.PALETTE["steel_warm"] = ((0.58, 0.54, 0.49), K.METAL)      # auger and chuck (warm, slightly bronze steel)
K.PALETTE["pad"] = ((0.30, 0.29, 0.29), K.JOINT)               # quilted cuff padding

SWAP_UVW = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))  # (u, v, w) -> (x=w, y=v, z=u)


def px(points):
    """Side reference pixels (x right = -Z, y down) -> (z, y) in metres."""
    return [((400 - x) * S, (440 - y) * S) for x, y in points]


def side_plate(part, poly_zy, x0, x1, color, bevel=0.002):
    """Plate drawn in the side view (z, y) and extruded across x from x0 to x1."""
    part.add(K.geo_prism(poly_zy, min(x0, x1), max(x0, x1)), SWAP_UVW, color, bevel)


def bolt(part, pos, axis, radius=0.0042, height=0.0028, color="steel"):
    m = K.axis_frame(pos, axis)
    part.lathe(m, [(0, -0.0015), (radius, -0.0015), (radius, height * 0.55), (radius * 0.72, height), (0, height)],
               color, n=10)


def geo_loft(sections):
    """Closed loft through cross sections [(z, [(x, y), ...]), ...] with equal point counts."""
    verts, faces, rings = [], [], []
    for z, pts in sections:
        ring = []
        for x, y in pts:
            verts.append((x, y, z))
            ring.append(len(verts) - 1)
        rings.append(ring)
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        faces += [(a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]) for k in range(n)]
    faces.append(tuple(reversed(rings[0])))
    faces.append(tuple(rings[-1]))
    return verts, faces


def octagon(w, top, bottom, c_top, c_bottom):
    return [(w, bottom + c_bottom), (w, top - c_top), (w - c_top, top), (-w + c_top, top), (-w, top - c_top),
            (-w, bottom + c_bottom), (-w + c_bottom, bottom), (w - c_bottom, bottom)]


def geo_helix_blade(z0, z1, turns, a0, r_core, r_out, thick, steps=60):
    """Raised spiral flight of the auger: a band from the core to the outer edge, wound about +Z. The angle falls as
    z rises (right-hand helix as seen in Unity). r_core / r_out / thick are functions of t in [0, 1]."""
    verts, faces = [], []
    for i in range(steps + 1):
        t = i / steps
        z = z0 + (z1 - z0) * t
        a = a0 - 2 * math.pi * turns * t
        c, s = math.cos(a), math.sin(a)
        rc, ro, th = r_core(t), r_out(t), thick(t)
        for r, dz in ((rc - 0.0008, -th / 2), (ro, -th * 0.18), (ro, th * 0.18), (rc - 0.0008, th / 2)):
            verts.append((r * c, r * s, z + dz))
    for i in range(steps):
        b0, b1 = 4 * i, 4 * (i + 1)
        faces += [(b0 + k, b0 + (k + 1) % 4, b1 + (k + 1) % 4, b1 + k) for k in range(4)]
    faces.append((3, 2, 1, 0))
    e = 4 * steps
    faces.append((e, e + 1, e + 2, e + 3))
    return verts, faces


def geo_pad(a0, a1, z0, z1, r_wall, bulge, nu=8, nv=6):
    """Quilted cushion lining the inside of a tube (axis +Z): pillow bulging inwards from the wall."""
    verts, faces = [], []

    def idx(layer, i, j):
        return layer * (nu + 1) * (nv + 1) + i * (nv + 1) + j

    for layer in (0, 1):
        for i in range(nu + 1):
            u = i / nu
            a = a0 + (a1 - a0) * u
            for j in range(nv + 1):
                v = j / nv
                b = bulge * math.sin(math.pi * u) ** 0.35 * math.sin(math.pi * v) ** 0.35 if layer == 0 else -0.002
                r = r_wall - b
                verts.append((r * math.cos(a), r * math.sin(a), z0 + (z1 - z0) * v))
    for layer in (0, 1):
        for i in range(nu):
            for j in range(nv):
                q = (idx(layer, i, j), idx(layer, i + 1, j), idx(layer, i + 1, j + 1), idx(layer, i, j + 1))
                faces.append(q if layer == 0 else tuple(reversed(q)))
    for i in range(nu):
        for j in (0, nv):
            faces.append((idx(0, i, j), idx(0, i + 1, j), idx(1, i + 1, j), idx(1, i, j)))
    for j in range(nv):
        for i in (0, nu):
            faces.append((idx(0, i, j), idx(0, i, j + 1), idx(1, i, j + 1), idx(1, i, j)))
    return verts, faces


def geo_band_sector(a0, a1, z0, z1, r_in, r_out, n=10):
    """Curved plate on a cylinder (axis +Z) between the angles a0 and a1."""
    verts, faces = [], []
    for i in range(n + 1):
        a = a0 + (a1 - a0) * i / n
        c, s = math.cos(a), math.sin(a)
        for r, z in ((r_in, z0), (r_out, z0), (r_out, z1), (r_in, z1)):
            verts.append((r * c, r * s, z))
    for i in range(n):
        b0, b1 = 4 * i, 4 * (i + 1)
        faces += [(b0 + k, b0 + (k + 1) % 4, b1 + (k + 1) % 4, b1 + k) for k in range(4)]
    faces.append((3, 2, 1, 0))
    e = 4 * n
    faces.append((e, e + 1, e + 2, e + 3))
    return verts, faces


def link_frame(pivot, theta):
    """Frame of a finger link: local x = model X (hinge), local y = back of the link, local z = along the link."""
    th = math.radians(theta)
    d = Vector((0, -math.sin(th), math.cos(th)))
    n = Vector((0, math.cos(th), math.sin(th)))
    m = Matrix((Vector((1, 0, 0)), n, d)).transposed().to_4x4()
    m.translation = Vector(pivot)
    return m, d


# ------------------------------------------------------------------ auger spindle
def spindle(part):
    M = Matrix.Translation((0, SPIN_Y, 0))
    # turning neck in the bearing, two grooves
    part.lathe(M, [(0, -0.0140), (0.0215, -0.0140), (0.0215, 0.0010), (0, 0.0010)], "steel", n=28, bevel=0.0008)
    for z in (-0.0095, -0.0045):
        part.ring(M, 0.0205, 0.0222, z, z + 0.0018, "steel_dark", n=28, bevel=0.0)
    # toothed collar (castellated drive ring)
    part.lathe(M, [(0.012, 0.0005), (0.0330, 0.0005), (0.0340, 0.0020), (0.0340, 0.0095), (0.0330, 0.0112),
                   (0.012, 0.0112)], "gunmetal_dark", n=36, closed=True)
    for k in range(12):
        a = 2 * math.pi * k / 12
        pos = (math.cos(a) * 0.0350, SPIN_Y + math.sin(a) * 0.0350, 0.0058)
        part.box(pos, (0.0085, 0.0080, 0.0104), "gunmetal", rot=(0, 0, math.degrees(a) - 90), bevel=0.0013)
    # chuck: stepped steel body with grooves and three jaw keys
    part.lathe(M, [(0, 0.0110), (0.0275, 0.0110), (0.0280, 0.0135), (0.0280, 0.0230), (0.0262, 0.0250),
                   (0.0255, 0.0330), (0.0225, 0.0365), (0, 0.0365)], "steel_warm", n=32, bevel=0.0008)
    part.ring(M, 0.0270, 0.0292, 0.0160, 0.0185, "steel_dark", n=32, bevel=0.0004)
    part.ring(M, 0.0250, 0.0266, 0.0285, 0.0300, "steel_dark", n=32, bevel=0.0)
    for k in range(3):
        a = 2 * math.pi * k / 3 + 0.5
        pos = (math.cos(a) * 0.0270, SPIN_Y + math.sin(a) * 0.0270, 0.0270)
        part.box(pos, (0.0060, 0.0040, 0.0120), "steel_dark", rot=(0, 0, math.degrees(a) - 90), bevel=0.0008)
    # auger: conical core, two spiral flights, pointed tip
    part.lathe(M, [(0, 0.0340), (0.0215, 0.0340), (0.0205, 0.0400), (0.0040, 0.1090), (0.0012, 0.1170),
                   (0, 0.1204)], "steel_dark", n=28)
    part.lathe(M, [(0, 0.1060), (0.0060, 0.1060), (0.0022, 0.1170), (0, 0.1215)], "steel_warm", n=16)

    def rc(t):
        return 0.0200 + (0.0042 - 0.0200) * t

    def ro(t):
        return 0.0262 + (0.0062 - 0.0262) * t ** 0.92

    def th(t):
        return 0.0150 + (0.0050 - 0.0150) * t

    for s in range(2):
        part.add(geo_helix_blade(0.0400, 0.1060, 2.0, math.pi * s, rc, ro, th), M, "steel_warm")


# ------------------------------------------------------------------ drill housing on the back of the hand
H_FRONT, H_REAR = -0.0224, -0.1344
H_W, H_TOP, H_BOT = 0.042, 0.1473, 0.0620


def housing(body, glow):
    secs = [(H_FRONT, octagon(H_W - 0.004, 0.1316, H_BOT + 0.002, 0.010, 0.005)),
            (-0.0364, octagon(H_W, H_TOP, H_BOT, 0.014, 0.006)),
            (-0.1176, octagon(H_W, H_TOP, H_BOT, 0.014, 0.006)),
            (H_REAR, octagon(H_W - 0.003, 0.1176, H_BOT + 0.001, 0.010, 0.005))]
    body.add(geo_loft(secs), None, "orange", 0.0022, angle=20)
    # orange front lip and a dark face plate with the static bearing collar
    body.box((0, 0.0975, H_FRONT + 0.0010), (0.0760, 0.0700, 0.0040), "gunmetal_dark", bevel=0.0012)
    M = Matrix.Translation((0, SPIN_Y, 0))
    body.lathe(M, [(0.018, -0.0230), (0.0290, -0.0230), (0.0300, -0.0215), (0.0300, -0.0140), (0.0285, -0.0125),
                   (0.018, -0.0125)], "steel", n=32, closed=True)
    body.ring(M, 0.0285, 0.0318, -0.0200, -0.0165, "steel_dark", n=32, bevel=0.0004)
    # base plinth under the housing
    body.box((0, H_BOT - 0.0030, -0.0790), (0.0720, 0.0090, 0.1180), "gunmetal_dark", bevel=0.0025)
    # vents on both upper chamfers (three slots each), hatch on top, grille on the rear face
    for s in (-1, 1):
        cx, cy = s * (H_W - 0.007), H_TOP - 0.007
        nrm = Vector((s, 1, 0)).normalized()
        frame_pos = Vector((cx, cy, -0.0640)) + nrm * 0.0006
        body.box(tuple(frame_pos), (0.0130, 0.0016, 0.0340), "gunmetal_dark", rot=(0, 0, -s * 45), bevel=0.0006)
        for i in range(3):
            p = Vector((cx, cy, -0.0530 - i * 0.0110)) + nrm * 0.0014
            body.box(tuple(p), (0.0094, 0.0016, 0.0058), "vent", rot=(0, 0, -s * 45), bevel=0.0005)
    body.box((0, H_TOP + 0.0012, -0.0850), (0.0360, 0.0030, 0.0400), "gunmetal_dark", bevel=0.0012)
    body.box((0, H_TOP + 0.0026, -0.0850), (0.0240, 0.0030, 0.0270), "steel_dark", bevel=0.0010)
    body.box((0, H_TOP + 0.0040, -0.0850), (0.0120, 0.0020, 0.0130), "gunmetal", bevel=0.0007)
    body.box((0, H_TOP + 0.0008, -0.0500), (0.0200, 0.0020, 0.0060), "gunmetal_dark", bevel=0.0007)
    body.box((0, 0.0990, H_REAR - 0.0008), (0.0640, 0.0300, 0.0030), "gunmetal_dark", bevel=0.0014)
    body.box((0, 0.0990, H_REAR - 0.0018), (0.0560, 0.0230, 0.0020), "vent", bevel=0.0008)
    for i in range(3):
        body.box((0, 0.0915 + i * 0.0075, H_REAR - 0.0030), (0.0540, 0.0042, 0.0030), "steel_dark", bevel=0.0009)
    # small cyan window on the front chamfer (part of the display)
    glow.box((0, 0.1405, -0.0284), (0.0220, 0.0030, 0.0070), "glow_cyan", rot=(48, 0, 0), bevel=0.0008)
    # display on the -X flank: dark frame, screen, three cyan bars (own part, glows)
    x = -H_W
    body.box((x - 0.0010, 0.1000, -0.0880), (0.0040, 0.0360, 0.0820), "frame_dark", bevel=0.0018)
    body.box((x - 0.0030, 0.1000, -0.0835), (0.0020, 0.0250, 0.0480), "screen", bevel=0.0008)
    body.box((x - 0.0030, 0.1000, -0.1140), (0.0022, 0.0180, 0.0080), "gunmetal", bevel=0.0007)
    for z in (-0.0700, -0.0829, -0.0963):
        glow.box((x - 0.0042, 0.1000, z), (0.0024, 0.0168, 0.0052), "glow_cyan", bevel=0.0009)
    for z, y in ((-0.0510, 0.1150), (-0.1250, 0.1150), (-0.0510, 0.0850), (-0.1250, 0.0850)):
        bolt(body, (x - 0.0028, y, z), (-1, 0, 0), 0.0022, 0.0016, "steel_dark")
    # +X flank: plain panel with a vent strip
    body.box((H_W + 0.0010, 0.1000, -0.0880), (0.0030, 0.0340, 0.0760), "orange_dark", bevel=0.0012)
    for i in range(4):
        body.box((H_W + 0.0026, 0.1000, -0.0700 - i * 0.0120), (0.0016, 0.0220, 0.0050), "vent", bevel=0.0005)
    # screws on the housing corners
    for s in (-1, 1):
        for z, y in ((-0.0300, 0.0720), (-0.1280, 0.0720), (-0.0300, 0.1320)):
            bolt(body, (s * (H_W - 0.0006), y, z), (s, 0, 0), 0.0028, 0.0018, "steel_dark")


def pipes(body):
    for s in (-1, 1):
        x0, x1 = s * 0.0300, s * 0.0500
        corners = [(x0, 0.1036, -0.1200), (x0, 0.1036, -0.1480), (x1, 0.0784, -0.1480), (x1, 0.0784, -0.0504),
                   (x1, 0.0520, -0.0504)]
        body.sweep(K.rounded_path(corners, 0.0110, 6), K.circle(0.0064, 14), "steel")
        # collars on the pipe and the hex socket on the armour
        for pos, axis in (((x1, 0.0784, -0.0620), (0, 0, 1)), ((x1, 0.0784, -0.1220), (0, 0, 1)),
                          ((s * 0.0360, 0.1036, -0.1400), (0, 0, 1))):
            body.cyl(K.axis_frame(pos, axis), 0.0080, -0.0035, 0.0035, "steel_dark", n=16, bevel=0.0007)
        hexm = K.axis_frame((x1, 0.0560, -0.0504), (0, 1, 0))
        body.lathe(hexm, [(0, 0.0), (0.0125, 0.0), (0.0125, 0.0050), (0.0105, 0.0065), (0, 0.0065)],
                   "gunmetal_dark", n=6, bevel=0.0008)
        body.ring(hexm, 0.0060, 0.0085, 0.0060, 0.0090, "steel_dark", n=16, bevel=0.0)


# ------------------------------------------------------------------ hand: back, palm, wrist, side armour
def hand(body):
    # palm core (dark) and back-of-hand armour (orange) with a front rim behind the knuckles
    # palm: upper block (the finger tips rest just below its front edge) and a lower heel towards the thumb
    body.box((0, 0.0160, -0.0120), (0.1360, 0.0400, 0.0560), "gunmetal_dark", bevel=0.008)
    body.box((0, -0.0150, -0.0250), (0.1300, 0.0300, 0.0380), "gunmetal_dark", bevel=0.008)
    # filler inside the curl of the fingers (clear of the links in every pose)
    body.box((0, -0.0050, 0.0330), (0.1500, 0.0100, 0.0140), "gunmetal_dark", bevel=0.003)
    body.box((0, 0.0400, -0.0120), (0.1480, 0.0200, 0.0720), "gunmetal_dark", bevel=0.005)
    # one orange plate per finger bone on the back of the hand (under the chuck, clear of the toothed collar)
    for name, x, y, z, sc in FINGERS:
        body.box((x, 0.0505, -0.0020), (FINGER_W * sc * 0.94, 0.0100, 0.0340), "orange", rot=(-6, 0, 0),
                 bevel=0.0035, segments=3)
        bolt(body, (x, 0.0556, -0.0120), (0, 1, 0), 0.0024, 0.0016, "steel_dark")
    # wrist: ribbed rubber bellows into the cuff
    M = Matrix.Translation((0, 0.0120, 0))
    prof = []
    for i in range(6):
        z = -0.0250 - i * 0.0110
        prof += [(0.0470, z), (0.0505, z - 0.0030), (0.0505, z - 0.0080), (0.0470, z - 0.0110)]
    body.lathe(M, [(0, prof[0][1])] + prof + [(0, prof[-1][1])], "rubber", n=32)
    # thumb hinge hub on the -X side of the palm
    hub = K.axis_frame(THUMB_POINTS[0], (1, 0, 0))
    body.cyl(hub, 0.0130, 0.0100, 0.0300, "gunmetal_dark", n=20, bevel=0.0010)
    # side armour: orange frame slab with a cream panel, three slanted slots and screws
    frame = px([(435, 338), (705, 338), (722, 355), (722, 448), (560, 448), (535, 462), (468, 462), (435, 432)])
    panel = px([(520, 350), (692, 350), (708, 364), (708, 440), (545, 440), (520, 416)])
    for s in (-1, 1):
        side_plate(body, frame, s * 0.0570, s * 0.0725, "orange", 0.0025)
        side_plate(body, px([(435, 345), (545, 345), (545, 455), (468, 455), (435, 428)]), s * 0.0460, s * 0.0600,
                   "gunmetal_dark", 0.0015)
        side_plate(body, panel, s * 0.0700, s * 0.0765, "cream", 0.0018)
        for i in range(3):
            xa = 622 + i * 19
            slot = px([(xa, 432), (xa + 8, 432), (xa + 22, 396), (xa + 14, 396)])
            side_plate(body, slot, s * 0.0752, s * 0.0774, "vent", 0.0006)
        for p in ((448, 352), (448, 420), (712, 360), (712, 438), (548, 454)):
            z, y = px([p])[0]
            bolt(body, (s * 0.0725, y, z), (s, 0, 0), 0.0030, 0.0020, "steel_dark")
        for p in ((532, 360), (684, 360), (692, 430), (556, 430)):
            z, y = px([p])[0]
            bolt(body, (s * 0.0765, y, z), (s, 0, 0), 0.0022, 0.0015, "steel_dark")
        # guard on the side of the first knuckle
        body.box((s * 0.0735, 0.0290, -0.0030), (0.0120, 0.0380, 0.0420), "orange", bevel=0.0045, segments=3)
        body.box((s * 0.0790, 0.0290, -0.0030), (0.0020, 0.0250, 0.0280), "orange_dark", bevel=0.0008)
        bolt(body, (s * 0.0800, 0.0290, -0.0030), (s, 0, 0), 0.0036, 0.0024, "steel")


# ------------------------------------------------------------------ forearm cuff
def cuff(part):
    M = Matrix.Translation((0, BR_Y, 0))
    # orange shell (open front onto the bellows, lined rear), groove, cream band, segmented orange rim
    part.lathe(M, [(0.0500, -0.0780), (0.0580, -0.0780), (0.0610, -0.0850), (0.0645, -0.1500), (0.0655, -0.1810),
                   (0.0630, -0.1810), (0.0630, -0.1250), (0.0500, -0.1250)], "orange", n=48, closed=True, bevel=0.002)
    part.ring(M, 0.0630, 0.0650, -0.1850, -0.1810, "steel_dark", n=48, bevel=0.0)
    part.lathe(M, [(0.0630, -0.1850), (0.0725, -0.1850), (0.0745, -0.1880), (0.0745, -0.2190), (0.0725, -0.2220),
                   (0.0630, -0.2220)], "cream", n=48, closed=True, bevel=0.0012)
    part.ring(M, 0.0630, 0.0715, -0.2245, -0.2220, "gunmetal_dark", n=48, bevel=0.0)
    part.lathe(M, [(0.0640, -0.2245), (0.0760, -0.2245), (0.0778, -0.2270), (0.0778, -0.2425), (0.0755, -0.2453),
                   (0.0675, -0.2453), (0.0640, -0.2420)], "orange", n=48, closed=True, bevel=0.0012)
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        c, s = math.cos(a), math.sin(a)
        part.box((c * 0.0776, BR_Y + s * 0.0776, -0.2350), (0.0030, 0.0022, 0.0225), "gunmetal_dark",
                 rot=(0, 0, math.degrees(a) - 90), bevel=0.0006)
        b = a + math.pi / 8
        bolt(part, (math.cos(b) * 0.0778, BR_Y + math.sin(b) * 0.0778, -0.2350), (math.cos(b), math.sin(b), 0),
             0.0026, 0.0018, "steel_dark")
    # rear face screws of the rim
    for k in range(8):
        a = 2 * math.pi * k / 8
        bolt(part, (math.cos(a) * 0.0712, BR_Y + math.sin(a) * 0.0712, -0.2453), (0, 0, -1), 0.0022, 0.0014,
             "steel_dark")
    # padding: lining, bulkhead and six quilted cushions
    part.ring(M, 0.0615, 0.0632, -0.2440, -0.1250, "vent", n=48, bevel=0.0)
    part.cyl(M, 0.0632, -0.1300, -0.1240, "vent", n=48, bevel=0.0)
    part.lathe(M, [(0, -0.1300), (0.0450, -0.1300), (0.0480, -0.1330), (0.0440, -0.1370), (0, -0.1395)], "pad",
               n=24)
    for k in range(6):
        a0 = 2 * math.pi * k / 6 + math.radians(2.5) + math.pi / 6
        a1 = 2 * math.pi * (k + 1) / 6 - math.radians(2.5) + math.pi / 6
        for z0, z1 in ((-0.2420, -0.1895), (-0.1875, -0.1340)):
            part.add(geo_pad(a0, a1, z0, z1, 0.0615, 0.0140, nu=10, nv=6), M, "pad", 0.0)
    # cream band: slotted vent on top, slatted windows on both flanks, small hatch
    part.box((0, BR_Y + 0.0752, -0.2035), (0.0420, 0.0024, 0.0200), "frame_dark", bevel=0.0008)
    for i in range(5):
        part.box(((i - 2) * 0.0074, BR_Y + 0.0760, -0.2035), (0.0046, 0.0020, 0.0150), "vent", bevel=0.0005)
    for s in (-1, 1):
        part.box((s * 0.0748, BR_Y - 0.0110, -0.2100), (0.0030, 0.0440, 0.0170), "frame_dark", bevel=0.0008)
        for i in range(5):
            part.box((s * 0.0760, BR_Y - 0.0270 + i * 0.0080, -0.2100), (0.0020, 0.0034, 0.0130), "steel_dark",
                     bevel=0.0006)
        part.box((s * 0.0560, BR_Y + 0.0500, -0.2040), (0.0040, 0.0070, 0.0140), "cream_dark",
                 rot=(0, 0, s * 45), bevel=0.0012)
    # orange shell details: raised strap, panel seam and screws, rubber grip pad underneath
    part.add(geo_band_sector(math.radians(35), math.radians(145), -0.1400, -0.1300, 0.0630, 0.0668, 16), M,
             "orange_dark", 0.0008)
    part.ring(M, 0.0638, 0.0660, -0.1060, -0.1048, "frame_dark", n=48, bevel=0.0)
    for a in (200, 340):
        r = math.radians(a)
        bolt(part, (math.cos(r) * 0.0650, BR_Y + math.sin(r) * 0.0650, -0.0960), (math.cos(r), math.sin(r), 0),
             0.0028, 0.0018, "steel_dark")
    part.add(geo_band_sector(math.radians(-145), math.radians(-35), -0.1780, -0.1060, 0.0630, 0.0680, 18), M,
             "rubber", 0.0012)
    for i in range(6):
        z = -0.1150 - i * 0.0110
        part.add(geo_band_sector(math.radians(-140), math.radians(-40), z - 0.0035, z, 0.0675, 0.0690, 14), M,
                 "rubber_light", 0.0)


# ------------------------------------------------------------------ fingers and thumb
def finger_link(part, M, link, length, w, h, sc):
    """One link in its frame (x hinge, y back of the link, z along). Joint drum at the pivot."""
    hinge = M @ K.axis_frame((0, 0, 0), (1, 0, 0))
    part.cyl(hinge, 0.40 * h, -0.40 * w, 0.40 * w, "gunmetal_dark", n=18, bevel=0.0010)
    part.cyl(hinge, 0.42 * h, -0.14 * w, 0.14 * w, "rubber_light", n=18, bevel=0.0006)
    tip = link == 3
    s0, s1 = 0.02 * h, length + (0.0 if tip else 0.22 * h)
    part.box((0, -0.20 * h, (s0 + s1) / 2), (0.84 * w, 0.40 * h, s1 - s0 - 0.004), "gunmetal_dark",
             bevel=0.0030 * sc, matrix=M)
    # cream shell: a rounded barrel (big bevel), slightly wider in the middle than at the joints
    mid = (s0 + s1) / 2
    part.box((0, 0.04 * h, mid), (w, 0.92 * h, s1 - s0), "cream",
             bevel=(0.0140 if tip else 0.0110) * sc, segments=4, matrix=M)
    part.box((0, 0.05 * h, mid), (w * 1.03, 0.84 * h, (s1 - s0) * 0.55), "cream",
             bevel=0.0090 * sc, segments=3, matrix=M)
    if link == 1:
        # orange knuckle cap over the joint and the steel plate on the back
        part.box((0, 0.40 * h, 0.20 * h), (1.02 * w, 0.40 * h, 0.80 * h), "orange", bevel=0.0060 * sc,
                 segments=4, matrix=M)
        part.box((0, 0.52 * h, 0.58 * length), (0.70 * w, 0.16 * h, 0.46 * length), "steel",
                 bevel=0.0016 * sc, matrix=M)
        part.box((0, 0.58 * h, 0.58 * length), (0.10 * w, 0.06 * h, 0.30 * length), "gunmetal_dark",
                 bevel=0.0005 * sc, matrix=M)
    elif link == 2:
        part.box((0, 0.50 * h, 0.78 * length), (0.34 * w, 0.06 * h, 0.12 * length), "vent", bevel=0.0006 * sc,
                 matrix=M)
        part.box((0, 0.50 * h, 0.30 * length), (0.80 * w, 0.04 * h, 0.04 * length), "cream_dark", bevel=0.0,
                 matrix=M)
    else:
        part.box((0, 0.50 * h, 0.40 * length), (0.30 * w, 0.06 * h, 0.14 * length), "vent", bevel=0.0006 * sc,
                 matrix=M)


def fingers(t):
    for name, x, y, z, sc in FINGERS:
        pivot = Vector((x, y, z))
        parent = None
        for k in range(3):
            M, d = link_frame(pivot, FINGER_ANGLES[k])
            p = t.part(f"{name}_{k + 1}", tuple(pivot), parent=parent)
            finger_link(p, M, k + 1, FINGER_LENGTHS[k] * sc, FINGER_W * sc, FINGER_H * sc, sc)
            parent = p
            pivot = pivot + d * FINGER_LENGTHS[k] * sc


def thumb_frame(k):
    """Frame of thumb link k: local x = its hinge (thumb_axis), local y = back of the link (up), z = along."""
    a, b = Vector(THUMB_POINTS[k]), Vector(THUMB_POINTS[k + 1])
    d = (b - a).normalized()
    x = Vector(thumb_axis(k))
    y = d.cross(x).normalized()
    m = Matrix((x, y, d)).transposed().to_4x4()
    m.translation = a
    return m, (b - a).length


def thumb(t):
    parent = None
    w, h = THUMB_W, THUMB_H
    for k in range(3):
        M, length = thumb_frame(k)
        p = t.part(f"Daumen_{k + 1}", THUMB_POINTS[k], parent=parent)
        if k == 0:
            # chunky orange base block around the hinge, big bolt outside, dark underside
            p.box((0, 0.002, 0.016), (w * 1.18, 0.044, 0.066), "orange", bevel=0.010, segments=4, matrix=M)
            p.box((0.004, -0.016, 0.020), (w * 0.95, 0.016, 0.052), "gunmetal_dark", bevel=0.004, matrix=M)
            bolt(p, tuple(M @ Vector((-w * 0.56, 0, 0))), (-1, 0, 0), 0.0085, 0.0040, "steel")
            p.ring(K.axis_frame(tuple(M @ Vector((-w * 0.56, 0, 0))), (-1, 0, 0)), 0.0085, 0.0110, -0.0010,
                   0.0012, "steel_dark", n=20)
            bolt(p, tuple(M @ Vector((0, 0.020, 0.030))), tuple(M.to_3x3() @ Vector((0, 1, 0))), 0.0024, 0.0016,
                 "steel_dark")
        else:
            finger_link(p, M, 2 if k == 1 else 3, length, w, h, 1.0)
        parent = p


# ------------------------------------------------------------------ build / animate
def build():
    t = K.Tool(NAME, CATEGORY, "Bohrhandschuh (T1/T2) v3: Faust mit Bohrspindel ueber den Knoecheln, Ursprung = "
                               "Handflaeche, +Z. Spindel dreht um Z, Fingerglieder (Ketten) schwingen um X, "
                               "Anzeige leuchtet.")
    body = t.part("Gehaeuse")
    hand(body)
    glow = t.part("Anzeige", (-H_W - 0.0042, 0.1000, -0.0830))
    housing(body, glow)
    pipes(body)
    sleeve = t.part("Manschette", (0, BR_Y, -0.1600))
    cuff(sleeve)
    spin = t.part("Spindel", (0, SPIN_Y, SPIN_Z))
    spindle(spin)
    fingers(t)
    thumb(t)
    t.build()
    animate(t)
    return t


def _ease(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def animate(t):
    """Idle 0-48 (fingers give, one full period), Anlauf 48-56 (first cut, spin up), Betrieb 56-80 (three turns,
    fingers in tension, loops), Auslauf 80-98 (spin down, fingers relax). Same envelope as Player/ToolRig.cs; the
    Blender keys carry the negated angle because the kit mirrors X (key_angle(-a) == Unity AngleAxis(a))."""
    fps = K.FPS
    first, up_end, work_end, last = 48, 56, 80, 98
    spin_up, spin_down = PROFILE["spin_up"], PROFILE["spin_down"]

    def drive_at(time):
        f = time * fps
        if f <= first:
            return 0.0
        if f <= work_end:
            return min(1.0, (time - first / fps) / spin_up)
        return max(0.0, 1.0 - (time - work_end / fps) / spin_down)

    # integrate the spindle angle on fine steps (Unity degrees)
    sub = 10
    angle, angles = 0.0, [0.0]
    for f in range(last):
        for i in range(sub):
            ta = (f + i / sub) / fps
            tb = (f + (i + 1) / sub) / fps
            va = IDLE_SPEED + (WORK_SPEED - IDLE_SPEED) * _ease(drive_at(ta))
            vb = IDLE_SPEED + (WORK_SPEED - IDLE_SPEED) * _ease(drive_at(tb))
            angle += (va + vb) / 2 * (tb - ta)
        angles.append(angle)
    # the work loop is exactly three turns (the speed is constant there); the run-down continues from its end
    shift = angles[up_end] + WORK_SPEED * (work_end - up_end) / fps - angles[work_end]
    for f in range(up_end, work_end + 1):
        angles[f] = angles[up_end] + WORK_SPEED * (f - up_end) / fps
    for f in range(work_end + 1, last + 1):
        angles[f] += shift
    links = [ch for ch in RIG if ch["kind"] == "swing"]
    for f in range(last + 1):
        time = f / fps
        w = _ease(drive_at(time))
        t.key_angle("Spindel", f, (0, 0, 1), -angles[f])
        for ch in links:
            base = ch["idle"] + (ch["work"] - ch["idle"]) * w
            pulse = ch["pulse_idle"] + (ch["pulse_work"] - ch["pulse_idle"]) * w
            value = base + pulse * math.sin(2 * math.pi * (HZ * time + ch["phase"]))
            t.key_angle(ch["part"], f, tuple(ch["axis"]), -value)
    t.section("Idle", 0, True)
    t.section("Anlauf", first, False)
    t.section("Betrieb", up_end, True)
    t.section("Auslauf", work_end, False)
    t.end(last)
    t.name_actions("Bohrhandschuh")
