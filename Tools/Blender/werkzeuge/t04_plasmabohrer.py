"""04 Plasmabohrer (PlasmaDrill) after Werkzeuge/bilder_neu/04_Plasmabohrer_*.png.

Pistol-shaped plasma drill: a thick, slotted orange front cuff holds a big conical copper coil and two short, inward
bent claws (top and bottom, the "tips") round a short emitter rod with a small plasma point; a round barrel body
(domed cream top shell, orange and cream side plates) carries two cyan coil tubes per side in an open channel, a
three-bar side display, a display hump on top and a round rear cap with a cyan ring; below sits a long, raked rubber
pistol grip with finger grooves, cream back straps and an orange pommel with a cream cap.

Unity space, metres, +Z = working direction, pivot = centre of the pistol grip. Dimensions are read off the side view
(1 px = 0.0006 m, grip centre at pixel (700, 490)) and checked against the two oblique views.

Moving parts: Spindel (both claws and the emitter rod; the claws close in a little on every cut), Plasma (glowing point between
the claws: flickers, swells with every cut), Spule_1 / Spule_2 (upper / lower coil tubes, light up in turn),
Ring_Hinten (rear glow ring, first in the sequence) and Anzeige (side displays and top strip). Everything else is the
static Gehaeuse.
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "PlasmaDrill"
CATEGORY = "Drills"
GAME_MODEL = "PlasmaDrill"   # PlanetHarvest.Art.GameModel value this model belongs to

K.PALETTE["copper"] = ((0.86, 0.48, 0.22), K.METAL)
K.PALETTE["copper_bright"] = ((0.95, 0.58, 0.30), K.METAL)
K.PALETTE["glass_cyan"] = ((0.40, 0.80, 0.88), K.GLASS)
K.PALETTE["glow_tube"] = ((0.04, 0.78, 0.92), K.CRYSTAL)
K.PALETTE["copper_dark"] = ((0.55, 0.27, 0.13), K.METAL)
K.PALETTE["glow_plasma"] = ((0.62, 0.90, 1.00), K.CRYSTAL)

PX = 0.0006                 # metres per reference pixel (side view)
HY = 0.131                  # height of the head axis (shroud, coil, claws, plasma)
BY = 0.144                  # height of the barrel axis (body, rear cap)
RY = BY
SPINDLE_Z = 0.244           # pivot of the claw head (on the axis, at the shroud mouth)
PLASMA_Z = 0.306            # plasma point between the claw tips
CLAW_ANGLES = (90.0, 270.0)   # top and bottom (side view and front view agree on two jaws)

# ---- motion (the Blender take uses the same values as the game rig below)
SQUEEZE = 0.93              # radial scale of the claw head at the peak of a cut (claws close round the plasma)
CUT_PERIOD = 4              # frames between cuts in the preview (the game cuts every 0.18 s)

# Drive: up over spin_up after a successful cut, held while cuts come within `hold`, down over spin_down.
# Shot: one swell of the plasma per cut (rise / fall), short enough for the 0.18 s cut rhythm.
PROFILE = {"spin_up": 0.15, "spin_down": 0.6, "hold": 0.35, "shot_rise": 0.03, "shot_fall": 0.14}
# Longest dimension 0.425 m; x 1.25 = 0.53 m like the old model in the hand.
HAND = {"scale": 1.25}
SEQ_HZ = 1 / 0.18           # coil sequence runs once per cut while working
RIG = [
    # claws close in round the plasma with every cut (radial scale of the head about its axis)
    {"part": "Spindel", "kind": "scale", "by": "shot", "axis": [0, 1, 0], "idle": 1.0, "work": SQUEEZE},
    # plasma point: quick flicker while held, grows while working, swells on every cut
    {"part": "Plasma", "kind": "scale", "by": "drive", "axis": [1, 1, 1], "idle": 1.0, "work": 1.15,
     "pulse_idle": 0.12, "pulse_work": 0.10, "hz_idle": 6.0, "hz_work": 9.0},
    {"part": "Plasma", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 1.0, "work": 1.25},
    {"part": "Plasma", "kind": "glow", "by": "shot", "idle": 2.6, "work": 4.2, "pulse_idle": 0.6, "pulse_work": 0.3,
     "hz_idle": 13.0, "hz_work": 17.0},
    # coils light up one after the other, rear to front: rear ring -> upper tubes -> lower tubes -> plasma
    {"part": "Ring_Hinten", "kind": "glow", "by": "drive", "idle": 1.6, "work": 2.8, "pulse_idle": 0.25,
     "pulse_work": 1.0, "hz_idle": 0.5, "hz_work": SEQ_HZ, "phase": 0.667},
    {"part": "Spule_1", "kind": "glow", "by": "drive", "idle": 1.6, "work": 3.0, "pulse_idle": 0.25,
     "pulse_work": 1.1, "hz_idle": 0.5, "hz_work": SEQ_HZ, "phase": 0.333},
    {"part": "Spule_2", "kind": "glow", "by": "drive", "idle": 1.6, "work": 3.0, "pulse_idle": 0.25,
     "pulse_work": 1.1, "hz_idle": 0.5, "hz_work": SEQ_HZ, "phase": 0.0},
    {"part": "Anzeige", "kind": "glow", "by": "drive", "idle": 1.8, "work": 2.8, "pulse_idle": 0.3,
     "pulse_work": 0.0, "hz_idle": 0.5, "hz_work": 0.5},
]

# camera angles matching the three reference images (the front view looks more from the side and lower than the
# 05 set, the rear view more along the barrel)
VIEWS = (("1_vorne-schraeg", 140.0, 8.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 30.0, 34.0))

SWAP_UVW = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))  # (u, v, w) -> (x=w, y=v, z=u)


def P(px, py):
    """Side-view pixel -> (z, y) in Unity space."""
    return ((700 - px) * PX, (490 - py) * PX)


def PP(points):
    return [P(px, py) for px, py in points]


def side_plate(part, poly_zy, x0, x1, color, bevel=0.003):
    """Plate drawn in the side view (z, y), extruded across x from x0 to x1."""
    part.add(K.geo_prism(poly_zy, x0, x1), SWAP_UVW, color, bevel)


def both_sides(part, poly_zy, x0, x1, color, bevel=0.003):
    """The same plate on the left (-x) and the right (+x) side; x0 < x1 are the inner and outer face."""
    side_plate(part, poly_zy, x0, x1, color, bevel)
    side_plate(part, poly_zy, -x1, -x0, color, bevel)


def bolt(part, pos, axis, radius=0.0042, height=0.003, color="steel"):
    m = K.axis_frame(pos, axis)
    part.lathe(m, [(0, -0.002), (radius, -0.002), (radius, height * 0.55), (radius * 0.72, height), (0, height)],
               color, n=10)


def clip(poly, a, b, c):
    """Keeps the part of a convex polygon (x, y) with a*x + b*y <= c."""
    out = []
    for i, p in enumerate(poly):
        q = poly[(i + 1) % len(poly)]
        dp, dq = a * p[0] + b * p[1] - c, a * q[0] + b * q[1] - c
        if dp <= 0:
            out.append(p)
        if (dp < 0) != (dq < 0) and dp != dq:
            t = dp / (dp - dq)
            out.append((p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t))
    return out


def body_section(half_w, top, bottom, r, steps=6):
    cy = (top + bottom) / 2
    return [(x, y + cy) for x, y in K.rounded_rect(2 * half_w, top - bottom, r, steps)]


def geo_sleeve(r_in, r_out, z_front, z_back, n=48):
    """Tube around local Z whose rear edge z_back(angle) may be slanted; front edge flat at z_front."""
    verts, faces = [], []
    for k in range(n):
        a = 2 * math.pi * k / n
        c, s = math.cos(a), math.sin(a)
        zb = z_back(a)
        verts += [(r_out * c, r_out * s, z_front), (r_out * c, r_out * s, zb), (r_in * c, r_in * s, zb),
                  (r_in * c, r_in * s, z_front)]
    for k in range(n):
        a, b = 4 * k, 4 * ((k + 1) % n)
        for i in range(4):
            j = (i + 1) % 4
            faces.append((a + i, b + i, b + j, a + j))
    return verts, faces


def radial_frame(center, a, z, r):
    """Frame on a cylinder around `center` (x, y): X = tangential, Y = radial outwards, Z = +z."""
    u = Vector((math.cos(a), math.sin(a), 0.0))
    t = Vector((-math.sin(a), math.cos(a), 0.0))
    m = Matrix((t, u, Vector((0, 0, 1)))).transposed().to_4x4()
    m.translation = Vector((center[0], center[1], 0.0)) + u * r + Vector((0, 0, z))
    return m


# ------------------------------------------------------------------ head
def shroud(part):
    """Thick, slotted orange front cuff round the coil: slanted rear edge, heavy front rim, dark ring, top vent block."""
    M = Matrix.Translation((0, HY, 0))
    part.add(geo_sleeve(0.0600, 0.0720, 0.2300, lambda a: 0.158 + 0.022 * math.sin(a)), M, "orange", 0.003)
    # heavy front rim, dark recessed ring and a steel ring round the coil seat
    part.lathe(M, [(0.0580, 0.2260), (0.0738, 0.2260), (0.0758, 0.2300), (0.0758, 0.2390), (0.0728, 0.2440),
                   (0.0600, 0.2440), (0.0580, 0.2410)], "orange", n=48, closed=True)
    part.lathe(M, [(0.0570, 0.2200), (0.0605, 0.2200), (0.0605, 0.2380), (0.0570, 0.2380)], "frame_dark", n=48,
               closed=True)
    part.lathe(M, [(0.0300, 0.2140), (0.0390, 0.2140), (0.0390, 0.2200), (0.0370, 0.2220), (0.0300, 0.2220)],
               "steel_dark", n=40, closed=True)
    # four slanted slots on each flank, stacked round the cuff
    for s in (-1, 1):
        for i, e in enumerate((18, 2, -14, -30)):
            a = math.radians(180 - e) if s < 0 else math.radians(e)
            m = radial_frame((0, HY), a, 0.196 - 0.004 * i, 0.0715)
            tilt = Matrix.Rotation(math.radians(-34 * s), 4, 'Y')
            part.box((0, 0, 0), (0.0085, 0.0050, 0.0320), "vent", bevel=0.0012, matrix=m @ tilt)
        for e, z in ((32, 0.216), (-42, 0.208)):
            a = math.radians(180 - e) if s < 0 else math.radians(e)
            m = radial_frame((0, HY), a, z, 0.0722)
            bolt(part, tuple(m.translation), tuple(m.col[1].xyz), 0.0040, 0.0025, "steel_dark")
    # raised vent block on top of the cuff
    part.box((0, HY + 0.0725, 0.2140), (0.050, 0.010, 0.034), "orange", bevel=0.0035)
    for i in range(3):
        part.box((0, HY + 0.0775, 0.2035 + i * 0.0105), (0.036, 0.0030, 0.0055), "vent", bevel=0.0009)
    # backing disk inside the cuff
    part.lathe(M, [(0, 0.1500), (0.0600, 0.1500), (0.0600, 0.2120), (0.0480, 0.2140), (0, 0.2140)], "frame_dark",
               n=40)
    part.ring(M, 0.0120, 0.0300, 0.2130, 0.2210, "steel_dark", n=36, bevel=0.0012)


COIL = (0.2190, 0.2580, 0.0500, 0.0260, 5.0, 0.0045)   # z0, z1, r0, r1, turns, wire radius (sunk in the cuff)


def coil_radius(z):
    z0, z1, r0, r1 = COIL[:4]
    return r0 + (r1 - r0) * min(1.0, max(0.0, (z - z0) / (z1 - z0)))


def coil(part):
    """Big conical copper coil (static): five thick turns filling the cuff opening, sunk into the cuff with the front
    turn just ahead of the rim."""
    z0, z1, r0, r1, turns, wire = COIL
    pts = []
    steps = 200
    for i in range(steps + 1):
        t = i / steps
        a = 2 * math.pi * turns * t + math.pi / 2
        z = z0 + (z1 - z0) * t
        r = coil_radius(z)
        pts.append((math.cos(a) * r, HY + math.sin(a) * r, z))
    part.sweep(pts, K.circle(wire, 10), "copper_bright")
    # insulating core the emitter rod runs through
    M = Matrix.Translation((0, HY, 0))
    part.lathe(M, [(0.0090, 0.2140), (0.0140, 0.2140), (0.0140, 0.2500), (0.0110, 0.2540), (0.0090, 0.2540)],
               "gunmetal_dark", n=20, closed=True)


def claw(part, a, tip_color):
    """One claw at angle `a` (deg) round the head axis, reaching about 0.08 m ahead of the cuff: a dark knuckle on the
    rim, a broad cream finger running forward, a dark joint and a tip block (own colour) bent inwards next to the
    plasma point. Profiles drawn in (z, radius), extruded tangentially."""
    a = math.radians(a)
    u = Vector((math.cos(a), math.sin(a), 0.0))
    t = Vector((-math.sin(a), math.cos(a), 0.0))
    m = Matrix((Vector((0, 0, 1)), u, t)).transposed().to_4x4()   # (z, r, tang) -> model
    m.translation = Vector((0, HY, 0))
    finger = [(0.2520, 0.0460), (0.2520, 0.0700), (0.2700, 0.0705), (0.2990, 0.0650), (0.3010, 0.0430),
              (0.2700, 0.0445)]
    part.add(K.geo_prism(finger, -0.0170, 0.0170), m, "cream", 0.0035)
    tip = [(0.2960, 0.0655), (0.3060, 0.0640), (0.3180, 0.0490), (0.3240, 0.0310), (0.3230, 0.0160),
           (0.3150, 0.0130), (0.3090, 0.0220), (0.3010, 0.0370), (0.2950, 0.0430)]
    part.add(K.geo_prism(tip, -0.0160, 0.0160), m, tip_color, 0.0030)
    # dark joint between finger and tip, dark knuckle on the cuff rim
    joint = Matrix((Vector((0, 0, 1)), u, t)).transposed().to_4x4()
    joint.translation = Vector((0, HY, 0.2985)) + u * 0.0560
    part.add(K.geo_cyl_z(0.0072, -0.0185, 0.0185, 16), joint, "gunmetal_dark", 0.0012)
    part.box((0, 0, 0), (0.0300, 0.0150, 0.0140), "gunmetal", bevel=0.0030,
             matrix=radial_frame((0, HY), a, 0.2500, 0.0630))
    for side in (-1, 1):
        p = Vector((0, HY, 0.2760)) + u * 0.0590 + t * (side * 0.0172)
        bolt(part, tuple(p), tuple(t * side), 0.0038, 0.0022, "steel_dark")
        p = Vector((0, HY, 0.2985)) + u * 0.0560 + t * (side * 0.0187)
        bolt(part, tuple(p), tuple(t * side), 0.0034, 0.0020, "steel")


def spindle_head(part):
    """Both claws, the emitter rod and the dark spike carrying the plasma (one part, pivot on the axis)."""
    M = Matrix.Translation((0, HY, 0))
    for a in CLAW_ANGLES:
        claw(part, a, "cream" if a < 180 else "gunmetal_dark")
    part.lathe(M, [(0, 0.2100), (0.0055, 0.2100), (0.0055, 0.2570), (0, 0.2570)], "steel", n=16)
    part.lathe(M, [(0.0040, 0.2520), (0.0095, 0.2520), (0.0095, 0.2580), (0.0075, 0.2610), (0.0040, 0.2610)],
               "gunmetal", n=16, closed=True)
    part.lathe(M, [(0, 0.2560), (0.0065, 0.2560), (0.0058, 0.2720), (0.0032, 0.2960), (0.0015, 0.3010), (0, 0.3020)],
               "frame_dark", n=16)


def plasma(part):
    M = Matrix.Translation((0, HY, PLASMA_Z))
    prof = [(0, -0.0080)] + [(0.0080 * math.sin(math.pi * i / 10), -0.0080 * math.cos(math.pi * i / 10))
                             for i in range(1, 10)] + [(0, 0.0080)]
    part.lathe(M, prof, "glow_plasma", n=20)


# ------------------------------------------------------------------ body
SHELL_R = 0.0660


def geo_arc_shell(r_in, r_out, a0, a1, z0, z1, n=18):
    """Curved shell round a local Z axis between the angles a0..a1 (deg, 0 = +x, 90 = up), extruded z0..z1."""
    outer = [(r_out * math.cos(math.radians(a0 + (a1 - a0) * i / n)),
              r_out * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]
    inner = [(r_in * math.cos(math.radians(a1 - (a1 - a0) * i / n)),
              r_in * math.sin(math.radians(a1 - (a1 - a0) * i / n))) for i in range(n + 1)]
    return K.geo_prism(outer + inner, z0, z1)


def body(part):
    M = Matrix.Translation((0, BY, 0))
    # round dark barrel core (floor of the tube channels) and a filler down to the grip
    part.lathe(M, [(0, -0.0560), (0.0560, -0.0560), (0.0560, 0.1600), (0, 0.1600)], "frame_dark", n=40)
    part.box((0, 0.1000, 0.0520), (0.092, 0.072, 0.216), "frame_dark", bevel=0.004)
    # domed cream top shell with a raised centre plate
    part.add(geo_arc_shell(0.0520, SHELL_R, 22, 158, -0.0570, 0.1980, 24), M, "cream", 0.0035)
    part.add(geo_arc_shell(0.0600, SHELL_R + 0.0025, 68, 112, -0.0420, 0.1700, 8), M, "cream", 0.0015)
    for z in (0.155, 0.100, -0.030):
        for x in (-0.016, 0.016):
            y = math.sqrt((SHELL_R + 0.0025) ** 2 - x * x)
            bolt(part, (x, BY + y - 0.0005, z), (x, y, 0), 0.0038, 0.0025, "steel_dark")
    # four vents on each upper flank of the dome
    th = math.radians(40)
    for i in range(4):
        z = 0.0220 - i * 0.0160
        for s in (-1, 1):
            pos = (s * SHELL_R * math.cos(th), BY + SHELL_R * math.sin(th), z)
            m = K.trs(pos, (-24, 0, s * 40))
            part.box((0, 0, 0), (0.0040, 0.0230, 0.0070), "vent", bevel=0.0010, matrix=m)
    mid = PP([(655, 220), (800, 220), (800, 293), (640, 301), (598, 301)])
    both_sides(part, mid, 0.048, 0.0650, "orange", 0.0030)
    rail = PP([(330, 348), (545, 343), (640, 300), (800, 292), (800, 322), (650, 332), (560, 372), (345, 402),
               (328, 385)])
    both_sides(part, rail, 0.048, 0.0675, "cream", 0.0035)
    strip = PP([(445, 314), (575, 314), (548, 342), (445, 344)])
    both_sides(part, strip, 0.046, 0.0600, "orange", 0.0025)
    for s in (-1, 1):
        for (px, py), x in (((610, 316), 0.0675), ((783, 307), 0.0675), ((380, 370), 0.0675), ((470, 385), 0.0675),
                            ((690, 238), 0.0650), ((785, 272), 0.0650)):
            z, y = P(px, py)
            bolt(part, (s * x, y, z), (s, 0, 0), 0.0045, 0.0028, "steel_dark")
    # side display frames (bars are the Anzeige part)
    for s in (-1, 1):
        part.box((s * 0.0655, 0.1500, -0.0340), (0.0050, 0.0300, 0.0580), "frame_dark", bevel=0.0035)
        part.box((s * 0.0675, 0.1500, -0.0330), (0.0020, 0.0250, 0.0500), "screen", bevel=0.0008)
    # bottom pan under the body
    part.box((0, 0.0660, 0.0500), (0.096, 0.010, 0.200), "orange_dark", bevel=0.003)


def tubes(body_part, spule1, spule2):
    """Two coil tubes per side in the open channel: steel end collars, copper rings and cyan glass ends on the body,
    the glowing filling in the Spule parts."""
    for part, y, z0, z1 in ((spule1, 0.1520, 0.0520, 0.1500), (spule2, 0.1190, 0.0880, 0.1500)):
        for s in (-1, 1):
            m = K.axis_frame((s * 0.0575, y, 0), (0, 0, 1))
            part.cyl(m, 0.0066, z0 + 0.0190, z1 - 0.0190, "glow_tube", n=18, bevel=0.0)
            for za, zb, col, r in ((z0, z0 + 0.0070, "steel", 0.0095), (z0 + 0.0070, z0 + 0.0125, "copper", 0.0088),
                                   (z1 - 0.0125, z1 - 0.0070, "copper", 0.0088), (z1 - 0.0070, z1, "steel", 0.0095)):
                body_part.cyl(m, r, za, zb, col, n=18, bevel=0.0010)
            # tinted glass at both ends of the filling
            for za, zb in ((z0 + 0.0125, z0 + 0.0195), (z1 - 0.0195, z1 - 0.0125)):
                body_part.cyl(m, 0.0076, za, zb, "glass_cyan", n=18, bevel=0.0008)
            # thin copper wire along the glass and brackets to the channel floor
            body_part.add(K.geo_cyl_z(0.0016, z0 + 0.006, z1 - 0.006, 6),
                          K.axis_frame((s * 0.0575, y + 0.0082, 0), (0, 0, 1)), "copper_dark", 0.0)
            for z in (z0 + 0.0035, z1 - 0.0035):
                body_part.box((s * 0.0520, y, z), (0.0090, 0.0060, 0.0050), "gunmetal", bevel=0.0012)


def hump(body_part, glow):
    """Display hump on top: orange housing, dark side windows and ribbed rear insert, cyan strip on top (glow)."""
    poly = PP([(598, 172), (612, 122), (632, 106), (735, 106), (752, 122), (768, 172)])
    side_plate(body_part, poly, -0.0300, 0.0300, "orange", 0.0040)
    win = PP([(628, 124), (640, 113), (712, 113), (722, 124), (712, 138), (632, 138)])
    both_sides(body_part, win, 0.0260, 0.0312, "frame_dark", 0.0012)
    for i in range(3):
        z = -0.0060 - i * 0.0075
        body_part.box((0, 0.2265, z), (0.040, 0.0080, 0.0045), "frame_dark", bevel=0.0012)
    body_part.box((0, 0.2300, 0.0230), (0.0360, 0.0040, 0.0400), "frame_dark", bevel=0.0015)
    glow.box((0, 0.2330, 0.0230), (0.0300, 0.0030, 0.0340), "glow_cyan", bevel=0.0012)


def display_bars(glow):
    for s in (-1, 1):
        for px in (728, 752, 776):
            z, _ = P(px, 0)
            glow.box((s * 0.0688, 0.1500, z), (0.0018, 0.0220, 0.0055), "glow_cyan", bevel=0.0008)


def rear(part, ring):
    """Rear cap: orange bumper ring, dark slotted grille with four cream clamps, dome with a cyan glow ring."""
    M = Matrix.Translation((0, RY, 0))
    part.lathe(M, [(0.0440, -0.0450), (0.0560, -0.0450), (0.0600, -0.0510), (0.0600, -0.0720), (0.0560, -0.0775),
                   (0.0440, -0.0775)], "orange", n=48, closed=True)
    part.ring(M, 0.0380, 0.0490, -0.0960, -0.0760, "gunmetal_dark", n=40, bevel=0.0015)
    for k in range(20):
        a = 2 * math.pi * (k + 0.5) / 20
        if any(abs(((math.degrees(a) - c + 180) % 360) - 180) < 14 for c in (45, 135, 225, 315)):
            continue
        m = radial_frame((0, RY), a, -0.0860, 0.0485)
        part.box((0, 0, 0), (0.0045, 0.0030, 0.0150), "vent", bevel=0.0008, matrix=m)
    for c in (45, 135, 225, 315):
        m = radial_frame((0, RY), math.radians(c), -0.0830, 0.0490)
        part.box((0, 0, 0), (0.0200, 0.0150, 0.0320), "cream", bevel=0.0035, matrix=m)
        bolt(part, tuple(m @ Vector((0, 0.0075, 0))), tuple(m.col[1].xyz), 0.0030, 0.0020, "steel_dark")
    part.lathe(M, [(0.0000, -0.1000), (0.0350, -0.1000), (0.0390, -0.0970), (0.0400, -0.0910), (0.0400, -0.0760),
                   (0, -0.0760)], "gunmetal", n=48, bevel=0.0)
    part.ring(M, 0.0230, 0.0260, -0.1008, -0.0995, "frame_dark", n=40, bevel=0.0)
    part.ring(M, 0.0320, 0.0345, -0.1008, -0.0995, "frame_dark", n=40, bevel=0.0)
    ring.ring(M, 0.0260, 0.0320, -0.1015, -0.0990, "glow_cyan", n=48, bevel=0.0)


# ------------------------------------------------------------------ grip
GRIP_RAKE = 18.0   # deg, the grip leans back towards its end


def grip(part):
    receiver = PP([(470, 386), (560, 372), (650, 334), (770, 322), (765, 360), (740, 370), (665, 375), (655, 470),
                   (620, 472), (600, 402), (480, 404)])
    side_plate(part, receiver, -0.0420, 0.0420, "orange", 0.0050)
    # long raked rubber core, the curved front with four finger grooves
    core = PP([(660, 372), (738, 368), (752, 420), (770, 480), (788, 540), (806, 590), (700, 612), (694, 578),
               (677, 552), (684, 530), (663, 508), (669, 486), (648, 464), (655, 442), (634, 420), (648, 388)])
    side_plate(part, core, -0.0240, 0.0240, "rubber", 0.0060)
    # ribs on both flanks, square to the grip axis
    for i in range(6):
        py = 448 + i * 22
        z, y = P(718 + math.tan(math.radians(GRIP_RAKE)) * (py - 480), py)
        for s in (-1, 1):
            part.box((s * 0.0242, y, z), (0.0030, 0.0065, 0.0400), "rubber_light", rot=(GRIP_RAKE, 0, 0),
                     bevel=0.0012)
    # ribs on the back face
    (z0, y0), (z1, y1) = P(758, 430), P(800, 572)
    ang = math.degrees(math.atan2(z0 - z1, y0 - y1))
    for i in range(6):
        t = (i + 0.5) / 6
        part.box((0, y0 + (y1 - y0) * t, z0 + (z1 - z0) * t - 0.002), (0.032, 0.0055, 0.0060), "rubber_light",
                 rot=(-ang, 0, 0), bevel=0.0018)
    strap = PP([(726, 362), (752, 360), (768, 420), (786, 480), (804, 540), (822, 590), (800, 596), (782, 546),
                (764, 486), (746, 426)])
    both_sides(part, strap, 0.0150, 0.0270, "cream", 0.0035)
    for s in (-1, 1):
        z, y = P(754, 424)
        bolt(part, (s * 0.0270, y, z), (s, 0, 0), 0.0040, 0.0025, "steel_dark")
    # pommel: orange body, cream toe cap in front and a cream band on top
    pommel = PP([(690, 606), (806, 584), (826, 594), (834, 656), (820, 670), (712, 692), (692, 680)])
    side_plate(part, pommel, -0.0300, 0.0300, "orange", 0.0055)
    cap = PP([(682, 608), (714, 602), (724, 694), (694, 686)])
    side_plate(part, cap, -0.0315, 0.0315, "cream", 0.0050)
    band = PP([(712, 596), (808, 578), (818, 592), (720, 612)])
    side_plate(part, band, -0.0312, 0.0312, "cream", 0.0030)
    for s in (-1, 1):
        z, y = P(774, 648)
        part.box((s * 0.0305, y, z), (0.0030, 0.0080, 0.0400), "vent", rot=(10, 0, 0), bevel=0.0010)
        for px, py in ((740, 668), (814, 606)):
            z, y = P(px, py)
            bolt(part, (s * 0.0315, y, z), (s, 0, 0), 0.0040, 0.0025, "steel_dark")
    # trigger
    trig = PP([(548, 392), (600, 394), (606, 440), (592, 462), (566, 458), (552, 425)])
    side_plate(part, trig, -0.0100, 0.0100, "gunmetal_dark", 0.0030)
    for i in range(3):
        z, y = P(560 + i * 3, 410 + i * 14)
        part.box((0, y, z), (0.0205, 0.0030, 0.0080), "rubber", bevel=0.0008)


def build():
    t = K.Tool(NAME, CATEGORY, "Plasmabohrer (T3) v3: Pistolenform, zwei Klauen um den Plasmapunkt, Kupferspule, "
                               "Spulenroehren. Pivot = Griffmitte, +Z. Spindel-Klauen schliessen pro Schnitt, "
                               "Plasma pulsiert, Ring_Hinten und Spule_1/2 leuchten nacheinander.")
    body_part = t.part("Gehaeuse")
    shroud(body_part)
    coil(body_part)
    body(body_part)
    grip(body_part)
    s1 = t.part("Spule_1", (0, 0.1520, 0.1010))
    s2 = t.part("Spule_2", (0, 0.1190, 0.1190))
    tubes(body_part, s1, s2)
    anz = t.part("Anzeige", (0, 0.1900, -0.0300))
    hump(body_part, anz)
    display_bars(anz)
    ring = t.part("Ring_Hinten", (0, RY, -0.1000))
    rear(body_part, ring)
    spindle = t.part("Spindel", (0, HY, SPINDLE_Z))
    spindle_head(spindle)
    pl = t.part("Plasma", (0, HY, PLASMA_Z))
    plasma(pl)
    t.build()
    animate(t)
    return t


# ------------------------------------------------------------------ preview take (same envelopes as Player/ToolRig)
def ease(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def pulse(t, rise, fall):
    if t is None:
        return 0.0
    if t < rise:
        return ease(t / rise)
    return ease(1 - (t - rise) / fall)


IDLE_END, RUN_START, RUN_END, END = 24, 28, 52, 72


def key_radial_scale(t, name, frame, factor):
    """Scales a part along Unity y about its pivot (Unity y -> Blender Z): the top and bottom claw close in."""
    obj = t.obj(name)
    obj.scale = (1.0, 1.0, factor)
    obj.keyframe_insert("scale", frame=frame)


def animate(t):
    """Idle 0-24 (flicker loop), Anlauf 24-28, Betrieb 28-52 (a cut every 4 frames, loops), Auslauf 52-72.
    Simulates the game rig frame by frame: drive and shot envelopes, flicker accumulator; the plasma swells and the
    claws close in on every cut."""
    p = PROFILE
    dt = 1.0 / K.FPS
    strikes = list(range(IDLE_END, RUN_END - CUT_PERIOD + 1, CUT_PERIOD))   # 24, 28, ..., 48
    flicker, swell = RIG[1], RIG[2]
    drive, acc = 0.0, 0.0
    for f in range(0, END + 1):
        if f > 0:
            # step from f-1 to f (rectangle rule on the frame; close to ToolRig at 24 fps)
            last = max((s for s in strikes if s <= f - 1), default=None)
            working = last is not None and (f - 1 - last) * dt < p["hold"]
            drive = min(1.0, drive + dt / p["spin_up"]) if working else max(0.0, drive - dt / p["spin_down"])
            w = ease(drive)
            acc = (acc + (flicker["hz_idle"] + (flicker["hz_work"] - flicker["hz_idle"]) * w) * dt) % 1.0
        w = ease(drive)
        last = max((s for s in strikes if s <= f), default=None)
        shot = pulse(None if last is None else (f - last) * dt, p["shot_rise"], p["shot_fall"])
        if f == RUN_END:
            shot = 0.0      # seam of the loop: the next cut fires here
        base = flicker["idle"] + (flicker["work"] - flicker["idle"]) * w
        amp = flicker["pulse_idle"] + (flicker["pulse_work"] - flicker["pulse_idle"]) * w
        s = (base + amp * math.sin(2 * math.pi * acc)) * (1.0 + (swell["work"] - 1.0) * shot)
        t.key_scale("Plasma", f, s)
        key_radial_scale(t, "Spindel", f, 1.0 + (SQUEEZE - 1.0) * shot)
    t.section("Idle", 0, True)
    t.section("Anlauf", IDLE_END, False)
    t.section("Betrieb", RUN_START, True)
    t.section("Auslauf", RUN_END, False)
    t.end(END)
    t.name_actions("Plasmabohrer")
