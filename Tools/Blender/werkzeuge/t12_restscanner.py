"""12 Restscanner (ResidueScanner) after Werkzeuge/bilder_neu/12_Restscanner_*.png.

Pistol-shaped scanner: cream sensor head with a glowing cyan window at the front, orange body with cream side panels,
a search dish on a turntable (yoke with a tilt hub, feed horn with a cyan ring) on the front half, a display with
contour rings and three buttons on top at the rear, a cream octagonal rear cap with a slotted boss and cyan lights,
steel guard pipes (U loop under the head, one rail on each flank) and a raked pistol grip (orange front strap,
ribbed rubber, orange base cap with a cream plate).

Unity space, metres, +Z = search direction (the dish looks forward and 35 degrees up), pivot = centre of the grip.
Dimensions are read off the side view (1 px = 0.0005 m) and the two oblique views.

Moving parts: Antenne (turntable collar, yoke, dish and feed horn; swings about the vertical axis of the turntable),
Sender (cyan ring of the feed horn, child of Antenne), Frontfenster (front window), Bildschirm (contour rings),
Suchlinie (search line sliding across the display), Suchimpuls (scan pulse sweeping over the display) and Zielmarke
(target mark on the display, shown on a hit). Everything else is the static Gehaeuse.
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "ResidueScanner"
CATEGORY = "Tools"
GAME_MODEL = "ResidueScanner"

K.PALETTE["cream_light"] = ((0.91, 0.84, 0.70), K.PAINTED)
K.PALETTE["glow_amber"] = ((1.00, 0.62, 0.16), K.CRYSTAL)
K.PALETTE["bronze_dark"] = ((0.33, 0.30, 0.27), K.PAINTED)
K.PALETTE["screen_teal"] = ((0.03, 0.17, 0.21), K.GLASS)

# review cameras matching the three reference images (tag, yaw, pitch)
VIEWS = (("1_vorne-schraeg", 132.0, 16.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 18.0, 32.0))

S = 0.0005            # metres per pixel of the side reference
GX, GY = 575, 591     # grip centre in the side reference (pixels)


def P(x, y):
    """Side reference pixel -> Unity (z, y); +Z is to the left in the side view."""
    return ((GX - x) * S, (GY - y) * S)


def PP(points):
    return [P(x, y) for x, y in points]


# turntable and dish
TT = Vector((0.0, 0.1415, 0.0885))          # top of the static light band = swing pivot of the Antenne
DISH_TILT = 35.0                            # dish axis above +Z (degrees)
DISH_C = Vector((0.0, 0.211, 0.120))        # centre of the rim plane
DISH_N = Vector((0.0, math.sin(math.radians(DISH_TILT)), math.cos(math.radians(DISH_TILT))))
DISH_R = 0.073                              # inner radius at the rim
DISH_D = 0.028                              # depth of the bowl
DISH_T = 0.004                              # shell thickness
HUB = Vector((0.0, 0.182, 0.0675))          # tilt hub of the yoke

# display: tilted towards the player (face normal up and back, -10 degrees about X)
DISPLAY_TILT = -10.0
DM = K.trs((0.0, 0.1500, -0.034), (DISPLAY_TILT, 0, 0))
SCREEN_Z = 0.007                            # screen centre along the display depth (local z)
SCREEN_W, SCREEN_L = 0.070, 0.058           # screen width (x) and depth (local z)
SCREEN_TOP = 0.0068                         # screen surface above the bezel origin (local y)

# animation (seconds, degrees, metres); the game uses the same values through RIG below
SWING = 14.0          # search sweep of the dish about the vertical axis
SWING_HZ = 0.25
LINE_SWEEP = 0.030    # search line travel to each side of the screen centre
LINE_HZ = 0.5
PULSE_TRAVEL = 0.050  # scan pulse from the near edge to the far edge of the screen
MARK_POS = (0.014, 0.011)  # target mark on the screen (local x, z)

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
# shot: a scan that actually ran (dish aligns fast, pulse runs out and its echo comes back); mark: the scan found
# residue (the target mark comes up after the pulse and stays for a while).
PROFILE = {"shot_rise": 0.15, "shot_fall": 1.3, "mark_rise": 0.45, "mark_fall": 1.2}
# longest dimension (height 0.345 m) x scale ~ 0.43 m like the old model in the hand
HAND = {"scale": 1.25}


def _pulse_axis():
    a = math.radians(DISPLAY_TILT)
    return [0.0, round(-math.sin(a), 4), round(math.cos(a), 4)]   # display depth (local +z) in model space


RIG = [
    # dish searches slowly left/right while held; a scan aligns it straight ahead
    {"part": "Antenne", "kind": "swing", "by": "shot", "axis": [0, 1, 0], "idle": 0.0, "work": 0.0,
     "pulse_idle": SWING, "pulse_work": 0.0, "hz_idle": SWING_HZ, "hz_work": SWING_HZ},
    {"part": "Sender", "kind": "glow", "by": "shot", "idle": 1.8, "work": 4.0, "pulse_idle": 0.6, "pulse_work": 0.0,
     "hz_idle": 0.5, "hz_work": 0.5},
    {"part": "Frontfenster", "kind": "glow", "by": "shot", "idle": 1.6, "work": 3.8},
    {"part": "Bildschirm", "kind": "glow", "by": "shot", "idle": 2.0, "work": 3.2, "pulse_idle": 0.3,
     "pulse_work": 0.0, "hz_idle": 0.5, "hz_work": 0.5},
    # search line sweeps across the display width; it parks and hides while the scan pulse runs
    {"part": "Suchlinie", "kind": "slide", "by": "shot", "axis": [1, 0, 0], "idle": 0.0, "work": 0.0,
     "pulse_idle": LINE_SWEEP, "pulse_work": 0.0, "hz_idle": LINE_HZ, "hz_work": LINE_HZ},
    {"part": "Suchlinie", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 1.0, "work": 0.0},
    # scan pulse: appears at the near edge, runs out to the far edge, the echo comes back and fades
    {"part": "Suchimpuls", "kind": "scale", "by": "shot", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0},
    {"part": "Suchimpuls", "kind": "slide", "by": "shot", "axis": _pulse_axis(), "idle": 0.0, "work": PULSE_TRAVEL},
    {"part": "Suchimpuls", "kind": "glow", "by": "shot", "idle": 3.4, "work": 3.4},
    # target mark on a hit: grows in after the pulse and beats while it is shown
    {"part": "Zielmarke", "kind": "scale", "by": "mark", "axis": [1, 1, 1], "idle": 0.0, "work": 1.0,
     "pulse_idle": 0.0, "pulse_work": 0.12, "hz_idle": 0.0, "hz_work": 3.0},
    {"part": "Zielmarke", "kind": "glow", "by": "mark", "idle": 2.4, "work": 3.6},
]

SWAP_UVW = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))  # (u, v, w) -> (x=w, y=v, z=u)
FLAT_UVW = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))  # (u, v, w) -> (x=u, y=w, z=v)


# ------------------------------------------------------------------ helpers
def side_plate(part, poly_zy, x0, x1, color, bevel=0.003):
    """Plate drawn in the side view (z, y) and extruded across x from x0 to x1."""
    part.add(K.geo_prism(poly_zy, x0, x1), SWAP_UVW, color, bevel)


def both_sides(part, poly_zy, inner, outer, color, bevel=0.002):
    for s in (-1, 1):
        a, b = s * inner, s * outer
        side_plate(part, poly_zy, min(a, b), max(a, b), color, bevel)


def bolt(part, pos, axis, radius=0.0036, height=0.0024, color="steel_dark"):
    m = K.axis_frame(pos, axis)
    part.lathe(m, [(0, -0.002), (radius, -0.002), (radius, height * 0.55), (radius * 0.72, height), (0, height)],
               color, n=10)


def octagon(w, h, c, cx=0.0, cy=0.0):
    """Rectangle with chamfered corners (counter-clockwise), centred on (cx, cy)."""
    x, y = w / 2, h / 2
    pts = [(x, -y + c), (x, y - c), (x - c, y), (-x + c, y), (-x, y - c), (-x, -y + c), (-x + c, -y), (x - c, -y)]
    return [(cx + a, cy + b) for a, b in pts]


def geo_frame(outer, inner, z0, z1):
    """Prism between two closed outlines with the same point count (a frame with a hole), along z."""
    n = len(outer)
    verts = [(u, v, z0) for u, v in outer] + [(u, v, z0) for u, v in inner] + \
            [(u, v, z1) for u, v in outer] + [(u, v, z1) for u, v in inner]
    oa, ia, ob, ib = 0, n, 2 * n, 3 * n
    faces = []
    for k in range(n):
        j = (k + 1) % n
        faces.append((oa + k, oa + j, ob + j, ob + k))      # outer wall
        faces.append((ia + j, ia + k, ib + k, ib + j))      # inner wall
        faces.append((oa + j, oa + k, ia + k, ia + j))      # back face
        faces.append((ob + k, ob + j, ib + j, ib + k))      # front face
    return verts, faces


def geo_wobble_ring(r, width, height, amp, phase, n=48, squash=0.85, shift=(0.0, 0.0)):
    """Flat, slightly irregular ring in the local x-z plane (a contour line), from y=0 to y=height."""
    verts, faces = [], []
    for k in range(n):
        a = 2 * math.pi * k / n
        rr = r * (1 + amp * math.sin(3 * a + phase) + amp * 0.5 * math.sin(5 * a + 2 * phase))
        c, s = math.cos(a), math.sin(a) * squash
        for rad, y in ((rr - width / 2, 0), (rr + width / 2, 0), (rr + width / 2, height), (rr - width / 2, height)):
            verts.append((shift[0] + rad * c, y, shift[1] + rad * s))
    for k in range(n):
        a, b = 4 * k, 4 * ((k + 1) % n)
        for i in range(4):
            j = (i + 1) % 4
            faces.append((a + i, a + j, b + j, b + i))
    return verts, faces


def dish_z(r):
    """Inner surface of the bowl (local z, 0 at the rim plane)."""
    return -DISH_D * (1 - (r / DISH_R) ** 2)


def D(local):
    """Point in the dish frame -> model space."""
    return DISH_F @ Vector(local)


DISH_F = K.axis_frame(DISH_C, DISH_N)


def L(local):
    """Point in the display frame -> model space."""
    return DM @ Vector(local)


# ------------------------------------------------------------------ static body
REAR_BODY = PP([(493, 352), (499, 337), (512, 329), (762, 329), (762, 462), (612, 462), (600, 470), (493, 470)])
FRONT_BODY = PP([(288, 352), (497, 352), (497, 484), (300, 486), (288, 474)])
SIDE_PANEL = PP([(335, 472), (358, 408), (378, 396), (508, 396), (524, 412), (524, 438), (448, 440), (428, 472)])
HOUSING = [(0.016, 0.126), (0.016, 0.132), (0.012, 0.136), (-0.087, 0.136), (-0.091, 0.132), (-0.091, 0.126)]


HW_R, HW_F = 0.046, 0.041   # half widths of the rear and the front shell


def body(part):
    # main shells
    side_plate(part, REAR_BODY, -HW_R, HW_R, "orange", 0.007)
    side_plate(part, FRONT_BODY, -HW_F, HW_F, "orange", 0.006)
    side_plate(part, HOUSING, -HW_R + 0.002, HW_R - 0.002, "orange", 0.004)
    # cream side panels and their dark seam
    both_sides(part, SIDE_PANEL, HW_F - 0.0018, HW_R + 0.0020, "cream", 0.0018)
    seam = PP([(340, 476), (432, 476), (452, 444), (528, 442), (528, 448), (456, 449), (436, 480), (338, 480)])
    both_sides(part, seam, HW_F - 0.0020, HW_F + 0.0005, "frame_dark", 0.0008)
    # diagonal slots behind the head
    for k in range(3):
        x0 = 303 + 13 * k
        slot = PP([(x0, 446), (x0 + 6, 446), (x0 + 31, 398), (x0 + 25, 398)])
        both_sides(part, slot, HW_F - 0.0015, HW_F + 0.0012, "vent", 0.0008)
    # rear flank: louvred vent with a dark frame
    vent = PP([(638, 360), (750, 360), (750, 414), (638, 414)])
    both_sides(part, vent, HW_R - 0.0015, HW_R + 0.0012, "frame_dark", 0.0015)
    for i in range(4):
        y = 363 + i * 15.5
        louvre = PP([(644, y), (744, y), (744, y + 5), (644, y + 5)])
        both_sides(part, louvre, HW_R - 0.0015, HW_R + 0.0022, "orange_dark", 0.0010)
    # vertical seam of the rear shell and the step of the front shell
    for s in (-1, 1):
        part.box((s * (HW_R + 0.0001), 0.097, -0.0135), (0.0016, 0.062, 0.0022), "frame_dark", bevel=0.0004)
        part.box((s * (HW_F + 0.0001), 0.088, 0.0395), (0.0016, 0.056, 0.0022), "frame_dark", bevel=0.0004)
    # screws on the flanks
    for x, y in ((306, 372), (306, 462), (372, 462), (480, 372), (528, 372), (528, 426), (612, 352), (742, 350),
                 (742, 440), (612, 440)):
        z, yy = P(x, y)
        for s in (-1, 1):
            off = HW_R + 0.0003 if 493 < x < 762 else HW_F + 0.0002
            if 335 < x < 524 and 396 < y < 472:
                off = HW_R + 0.0021
            bolt(part, (s * off, yy, z), (s, 0, 0))
    # bottom: dark keel between head and grip
    part.box((0, 0.0545, 0.090), (0.064, 0.006, 0.080), "gunmetal_dark", bevel=0.002)


def head(part, window):
    """Cream sensor head with a chamfered front bezel, dark recess and the glowing window."""
    z0, z1, zf = 0.139, 0.178, 0.1835
    cy = 0.0855
    outer = octagon(0.094, 0.069, 0.017, 0.0, cy)
    part.prism(Matrix.Identity(4), outer, z0, z1, "cream", bevel=0.003)
    inner = octagon(0.068, 0.042, 0.009, 0.0, cy)
    part.add(geo_frame(outer, inner, z1, zf), None, "cream", 0.0020)
    part.prism(Matrix.Identity(4), inner, z1 - 0.004, z1 + 0.0012, "frame_dark", bevel=0.0008)
    # seam collar behind the head
    part.prism(Matrix.Identity(4), octagon(0.086, 0.064, 0.013, 0.0, cy), 0.133, 0.140, "frame_dark", bevel=0.0012)
    # window: narrow - wide - narrow, in a dark frame
    part.box((0, cy, z1 + 0.0016), (0.052, 0.032, 0.0012), "screen", bevel=0.0004)
    for x, w in ((-0.0195, 0.0075), (0.0, 0.0240), (0.0195, 0.0075)):
        window.box((x, cy, z1 + 0.0026), (w, 0.024, 0.0016), "glow_cyan", bevel=0.0005)
    # side slots
    for s in (-1, 1):
        for i in range(3):
            part.box((s * 0.0470, cy - 0.002, 0.151 + i * 0.0085), (0.0030, 0.028, 0.0040), "vent", bevel=0.0008)
    # grille on top
    part.box((0, 0.1204, 0.1585), (0.046, 0.0030, 0.026), "frame_dark", bevel=0.0010)
    for i in range(4):
        part.box((0, 0.1218, 0.1500 + i * 0.0058), (0.040, 0.0022, 0.0028), "vent", bevel=0.0006)
    # screws in the bezel corners
    for x, y in ((-0.039, cy + 0.026), (0.039, cy + 0.026), (-0.039, cy - 0.026), (0.039, cy - 0.026)):
        bolt(part, (x, y, zf), (0, 0, 1), 0.0030, 0.0020)


def rear_cap(part):
    """Cream octagonal rear cap with a slotted round boss, a cyan bar above it and cyan side lights."""
    cy = 0.107
    z0, z1 = -0.116, -0.0905
    part.prism(Matrix.Identity(4), octagon(0.100, 0.093, 0.022, 0.0, cy), z0, z1, "cream", bevel=0.005)
    part.prism(Matrix.Identity(4), octagon(0.094, 0.087, 0.020, 0.0, cy), z1 - 0.001, z1 + 0.003, "frame_dark",
               bevel=0.0010)
    # boss with three vertical slots
    bc = Vector((0.0, 0.0985, z0))
    m = K.axis_frame(bc, (0, 0, -1))
    part.ring(m, 0.0300, 0.0335, -0.001, 0.0022, "frame_dark", n=36, bevel=0.0006)
    part.lathe(m, [(0, -0.001), (0.0300, -0.001), (0.0300, 0.0045), (0.0270, 0.0075), (0, 0.0075)], "cream", n=36,
               bevel=0.0)
    for x in (-0.0095, 0.0, 0.0095):
        part.box((x, bc.y, z0 - 0.0072), (0.0050, 0.030, 0.0020), "vent", bevel=0.0010)
    # cyan bar above the boss and side lights
    part.box((0, 0.1395, z0 - 0.0002), (0.034, 0.0105, 0.0030), "frame_dark", bevel=0.0010)
    part.box((0, 0.1395, z0 - 0.0012), (0.028, 0.0055, 0.0020), "glow_cyan", bevel=0.0008)
    for s in (-1, 1):
        part.box((s * 0.0500, 0.104, -0.1030), (0.0030, 0.028, 0.0090), "frame_dark", bevel=0.0010)
        part.box((s * 0.0511, 0.104, -0.1030), (0.0020, 0.022, 0.0050), "glow_cyan", bevel=0.0006)
        # matching strip on the rear face, beside the boss
        part.box((s * 0.0420, 0.0960, z0 - 0.0003), (0.0080, 0.0260, 0.0030), "frame_dark", bevel=0.0010)
        part.box((s * 0.0420, 0.0960, z0 - 0.0013), (0.0040, 0.0200, 0.0020), "glow_cyan", bevel=0.0006)
    # screws on the rear face
    for x, y in ((-0.038, 0.142), (0.038, 0.142), (-0.042, 0.072), (0.042, 0.072), (-0.043, 0.122), (0.043, 0.122)):
        bolt(part, (x, y, z0), (0, 0, -1), 0.0032, 0.0020)


def turntable(part):
    """Static lower disk and the light band the Antenne turns on."""
    m = K.axis_frame((0.0, 0.116, TT.z), (0, 1, 0))
    part.lathe(m, [(0, 0), (0.0460, 0), (0.0490, 0.003), (0.0490, 0.0105), (0.0465, 0.0140), (0, 0.0140)],
               "bronze_dark", n=48, bevel=0.0)
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        bolt(part, (math.cos(a) * 0.0445, 0.130, TT.z + math.sin(a) * 0.0445), (0, 1, 0), 0.0026, 0.0016, "steel")
    mb = K.axis_frame((0.0, 0.130, TT.z), (0, 1, 0))
    part.lathe(mb, [(0, 0), (0.0410, 0), (0.0410, 0.0115), (0, 0.0115)], "gunmetal", n=48, bevel=0.0008)
    # light windows around the band: pairs of a short and a long light
    for k in range(10):
        a = 2 * math.pi * k / 10
        radial = Vector((math.sin(a), 0.0, math.cos(a)))
        tang = Vector((math.cos(a), 0.0, -math.sin(a)))
        frame = Matrix((tang, Vector((0, 1, 0)), radial)).transposed().to_4x4()
        frame.translation = Vector((0.0, 0.1358, TT.z)) + radial * 0.0410
        w = 0.0065 if k % 2 else 0.0042
        part.box((0, 0, 0), (w, 0.0050, 0.0016), "glow_cyan", bevel=0.0004, matrix=frame)


GUARD_SECTION = K.circle(0.0040, 10)


def pipes(part):
    # U guard under the head
    corners = [(-0.036, 0.066, 0.146), (-0.036, 0.044, 0.160), (-0.036, 0.044, 0.177), (0.036, 0.044, 0.177),
               (0.036, 0.044, 0.160), (0.036, 0.066, 0.146)]
    part.sweep(K.rounded_path(corners, 0.011, 6), GUARD_SECTION, "steel", caps=True)
    # flank rails from the rear cap to the grip root
    for s in (-1, 1):
        x = s * 0.0545
        corners = [(x, 0.091, -0.094), (x, 0.083, -0.082), (x, 0.083, -0.014), (x, 0.069, 0.002)]
        part.sweep(K.rounded_path(corners, 0.010, 6), GUARD_SECTION, "steel", caps=True)
        part.box((s * 0.0475, 0.083, -0.086), (0.010, 0.012, 0.008), "steel_dark", bevel=0.0018)
        part.box((s * 0.0470, 0.0705, 0.0015), (0.011, 0.012, 0.010), "steel_dark", bevel=0.0018)


# ------------------------------------------------------------------ grip
# Grip side profile traced from the side reference (pixels, 1 px = 0.5 mm): raked back ~14 degrees, finger grooves on
# the front, bulged back strap; orange shell (top band, trigger hook, diagonal strap), raked base knob with a plate.
GRIP_FRONT = [(505, 470), (509, 540), (516, 558), (511, 574), (517, 590), (512, 606), (520, 622), (526, 638),
              (540, 656)]
GRIP_REAR = [(606, 468), (613, 490), (622, 520), (632, 555), (641, 590), (648, 622), (653, 652)]
GRIP = PP(GRIP_FRONT + list(reversed(GRIP_REAR)))
SHELL = PP([(468, 458), (608, 455), (610, 480), (534, 484), (538, 515), (544, 550), (552, 590), (562, 625),
            (575, 652), (552, 660), (540, 632), (528, 597), (516, 566), (503, 554), (486, 551), (474, 544),
            (471, 532), (484, 529), (494, 521), (496, 484), (468, 484)])
TRIGGER = PP([(459, 478), (475, 478), (477, 503), (481, 516), (495, 519), (496, 530), (477, 533), (466, 526),
              (461, 506)])
GUARD = PP([(470, 476), (500, 476), (500, 524), (482, 522), (472, 505)])
KNOB = PP([(524, 652), (664, 637), (671, 664), (669, 691), (658, 703), (548, 716), (532, 707), (524, 681)])
PLATE = PP([(540, 672), (660, 655), (662, 685), (548, 704)])
PAD = PP([(552, 712), (650, 700), (648, 717), (557, 729)])
RAKE = math.atan(((GRIP_REAR[-1][0] - GRIP_REAR[0][0]) * S) / ((GRIP_REAR[-1][1] - GRIP_REAR[0][1]) * S))


def _edge(points, y):
    """z of a grip edge (Unity (z, y) points, top to bottom) at height y."""
    for (z0, y0), (z1, y1) in zip(points, points[1:]):
        if y1 <= y <= y0:
            t = (y - y0) / (y1 - y0) if y1 != y0 else 0
            return z0 + (z1 - z0) * t
    return points[-1][0]


def grip(part):
    # dark rubber body, well rounded; orange shell on top of it
    part.add(K.geo_prism(GRIP, -0.0190, 0.0190), SWAP_UVW, "rubber", 0.0075, segments=3)
    side_plate(part, SHELL, -0.0215, 0.0215, "orange", 0.0040)
    side_plate(part, GUARD, -0.0110, 0.0110, "gunmetal_dark", 0.0025)
    side_plate(part, TRIGGER, -0.0050, 0.0050, "cream", 0.0018)
    side_plate(part, KNOB, -0.0235, 0.0235, "orange", 0.0050)
    both_sides(part, PLATE, 0.0200, 0.0252, "cream", 0.0014)
    side_plate(part, PAD, -0.0180, 0.0180, "rubber", 0.0025)
    for x, y, off in ((523, 472, 0.0218), (590, 468, 0.0218), (522, 541, 0.0218), (543, 515, 0.0193),
                      (585, 648, 0.0193), (556, 688, 0.0254), (650, 671, 0.0254)):
        z, yy = P(x, y)
        for s in (-1, 1):
            bolt(part, (s * off, yy, z), (s, 0, 0), 0.0028, 0.0018)
    # raised oval ribs on the flanks and cross ribs on the back strap, square to the raked grip axis
    front = PP(GRIP_FRONT)
    rear = PP(GRIP_REAR)
    for i in range(6):
        y = 0.030 - i * 0.0115
        zr = _edge(rear, y)
        zf = max(_edge(front, y) - 0.021, zr + 0.020)
        z1 = zr + 0.0090
        lift = (zf - z1) * math.tan(RAKE)
        for sx in (-1, 1):
            part.sweep([(sx * 0.0190, y, zf), (sx * 0.0190, y + lift, z1)], K.circle(0.0021, 8), "rubber_light")
        yb = y + (zf - zr) * math.tan(RAKE)
        part.sweep([(-0.0115, yb, zr + 0.0008), (0.0115, yb, zr + 0.0008)], K.circle(0.0020, 8), "rubber_light")


# ------------------------------------------------------------------ display
def display(part, rings, line, pulse, mark):
    """Tilted display module on the housing: dark bezel, screen with contour rings, three buttons behind it."""
    part.box((0, -0.010, -0.004), (0.090, 0.032, 0.090), "orange", bevel=0.0065, matrix=DM)
    part.box((0, 0.0040, SCREEN_Z), (SCREEN_W + 0.010, 0.0040, SCREEN_L + 0.010), "frame_dark", bevel=0.0015, matrix=DM)
    part.box((0, 0.0040, -0.0365), (0.076, 0.0040, 0.0150), "frame_dark", bevel=0.0015, matrix=DM)
    part.box((0, SCREEN_TOP - 0.0012, SCREEN_Z), (SCREEN_W, 0.0024, SCREEN_L), "screen_teal", bevel=0.0006, matrix=DM)
    # raised bezel rim around the screen
    w, l, t = SCREEN_W, SCREEN_L, 0.0045
    for x, z, sx, sz in ((0, SCREEN_Z + l / 2 + t / 2, w + 2 * t, t), (0, SCREEN_Z - l / 2 - t / 2, w + 2 * t, t),
                         (w / 2 + t / 2, SCREEN_Z, t, l), (-w / 2 - t / 2, SCREEN_Z, t, l)):
        part.box((x, 0.0080, z), (sx, 0.0040, sz), "frame_dark", bevel=0.0012, matrix=DM)
    # buttons: < - >
    for i, x in enumerate((-0.0240, 0.0, 0.0240)):
        part.box((x, 0.0085, -0.0365), (0.0205, 0.0055, 0.0115), "gunmetal_dark", bevel=0.0018, matrix=DM)
        top = DM @ Matrix.Translation((x, 0.0112, -0.0365))
        if i == 1:
            part.box((0, 0.0004, 0), (0.0070, 0.0010, 0.0018), "steel", bevel=0.0003, matrix=top)
        else:
            d = -1 if i == 0 else 1
            tri = [(d * 0.0035, 0.0), (-d * 0.0025, 0.0032), (-d * 0.0025, -0.0032)]
            if d < 0:
                tri.reverse()
            part.add(K.geo_prism(tri, 0.0, 0.0010), top @ FLAT_UVW, "steel", 0.0)
    # contour rings and the centre dot (player position)
    base = DM @ Matrix.Translation((0.0, SCREEN_TOP + 0.0002, SCREEN_Z))
    for k in range(8):
        r = 0.0045 + 0.0034 * k
        amp = 0.13 - 0.008 * k
        rings.add(geo_wobble_ring(r, 0.0008, 0.0004, amp, 0.5 + 0.9 * k, n=56, shift=(0.0005 * k, -0.0003 * k)),
                  base, "glow_cyan", 0.0)
    rings.add(K.geo_lathe_z([(0, 0), (0.0026, 0), (0.0026, 0.0006), (0, 0.0006)], 16),
              base @ K.trs((0, 0, 0), (-90, 0, 0)), "glow_cyan", 0.0)
    # search line across the screen depth (slides along x)
    line.box((0, 0, 0), (0.0012, 0.0006, SCREEN_L - 0.004), "glow_cyan", bevel=0.0002,
             matrix=DM @ Matrix.Translation((0.0, SCREEN_TOP + 0.0008, SCREEN_Z)))
    # scan pulse: a bright bar with a faint trail, across the screen width at its near edge
    pm = DM @ Matrix.Translation((0.0, SCREEN_TOP + 0.0011, SCREEN_Z - PULSE_TRAVEL / 2))
    pulse.box((0, 0, 0), (SCREEN_W - 0.003, 0.0006, 0.0026), "glow_cyan", bevel=0.0002, matrix=pm)
    pulse.box((0, 0, -0.0042), (SCREEN_W - 0.010, 0.0006, 0.0010), "glow_cyan", bevel=0.0002, matrix=pm)
    pulse.box((0, 0, -0.0072), (SCREEN_W - 0.018, 0.0006, 0.0006), "glow_cyan", bevel=0.0001, matrix=pm)
    # target mark: ring, four ticks and a dot
    mm = DM @ Matrix.Translation((MARK_POS[0], SCREEN_TOP + 0.0014, SCREEN_Z + MARK_POS[1]))
    mark.add(K.geo_ring_z(0.0064, 0.0082, 0.0, 0.0006, 32), mm @ K.trs((0, 0, 0), (-90, 0, 0)), "glow_amber", 0.0)
    mark.add(K.geo_lathe_z([(0, 0), (0.0022, 0), (0.0022, 0.0006), (0, 0.0006)], 12),
             mm @ K.trs((0, 0, 0), (-90, 0, 0)), "glow_amber", 0.0)
    for x, z, sx, sz in ((0.0112, 0, 0.0050, 0.0013), (-0.0112, 0, 0.0050, 0.0013), (0, 0.0112, 0.0013, 0.0050),
                         (0, -0.0112, 0.0013, 0.0050)):
        mark.box((x, 0.0003, z), (sx, 0.0006, sz), "glow_amber", bevel=0.0002, matrix=mm)


# ------------------------------------------------------------------ antenna (moving)
def antenna(part, sender):
    # turning collar on the light band
    m = K.axis_frame(TT, (0, 1, 0))
    part.lathe(m, [(0, 0), (0.0370, 0), (0.0370, 0.0060), (0.0345, 0.0090), (0, 0.0090)], "bronze_dark", n=48,
               bevel=0.0)
    for k in range(6):
        a = 2 * math.pi * (k + 0.5) / 6
        bolt(part, (math.cos(a) * 0.0300, TT.y + 0.0090, TT.z + math.sin(a) * 0.0300), (0, 1, 0), 0.0026, 0.0016,
             "steel")
    # yoke post (side profile) with the tilt hub
    post = [(0.108, 0.1495), (0.050, 0.1495), (0.046, 0.160), (0.048, 0.185), (0.058, 0.198), (0.077, 0.2005),
            (0.088, 0.192), (0.091, 0.173), (0.104, 0.160)]
    side_plate(part, post, -0.0110, 0.0110, "bronze_dark", 0.0035)
    rib = [(0.100, 0.1495), (0.062, 0.1495), (0.058, 0.168), (0.070, 0.170), (0.090, 0.160)]
    both_sides(part, rib, 0.0110, 0.0140, "gunmetal", 0.0012)
    hx = K.axis_frame(HUB, (1, 0, 0))
    part.lathe(hx, [(0, -0.0225), (0.0150, -0.0225), (0.0170, -0.0200), (0.0170, 0.0200), (0.0150, 0.0225),
                    (0, 0.0225)], "bronze_dark", n=32, bevel=0.0)
    for s in (-1, 1):
        cap = K.axis_frame(HUB + Vector((s * 0.0225, 0, 0)), (s, 0, 0))
        part.lathe(cap, [(0, -0.001), (0.0135, -0.001), (0.0135, 0.0020), (0.0115, 0.0040), (0, 0.0040)], "gunmetal",
                   n=28, bevel=0.0)
        part.box((0, 0, 0.0040), (0.0150, 0.0022, 0.0012), "frame_dark", bevel=0.0004, matrix=cap)
    # bracket from the hub to the back plate of the dish
    part.box((0, 0.004, -0.052), (0.026, 0.030, 0.018), "bronze_dark", bevel=0.0040, matrix=DISH_F)
    part.lathe(DISH_F, [(0, -0.0465), (0.0230, -0.0465), (0.0245, -0.0450), (0.0245, -0.0370), (0, -0.0370)],
               "gunmetal", n=32, bevel=0.0)
    for k in range(6):
        a = 2 * math.pi * (k + 0.5) / 6
        bolt(part, D((math.cos(a) * 0.0190, math.sin(a) * 0.0190, -0.0465)), -DISH_N, 0.0022, 0.0014, "steel")
    dish(part)
    horn(part, sender)


def back_z(r):
    """Back of the bowl: a shallow cone from the back plate to the rim (local z)."""
    return -0.040 + 0.034 * (r / DISH_R) ** 1.2


def dish(part):
    steps = 16
    radii = [DISH_R * i / steps for i in range(steps + 1)]
    inner = [(r, dish_z(r)) for r in radii]
    skin = [(r, dish_z(r) - 0.0015) for r in radii]
    # inner skin (light) and the conical back (cream), closed shells meeting at the rim lip
    part.lathe(DISH_F, inner + [(DISH_R, -0.0015)] + list(reversed(skin[:-1])), "cream_light", n=56, bevel=0.0)
    part.lathe(DISH_F, skin + [(DISH_R, back_z(DISH_R))] + [(r, back_z(r)) for r in reversed(radii[:-1])], "cream",
               n=56, bevel=0.0)
    # orange rim with bolts
    part.lathe(DISH_F, [(DISH_R - 0.0015, -0.0090), (0.0805, -0.0090), (0.0815, -0.0070), (0.0815, 0.0030),
                        (0.0795, 0.0055), (DISH_R - 0.0015, 0.0055)], "orange", n=56, closed=True, bevel=0.0)
    for k in range(12):
        a = 2 * math.pi * (k + 0.5) / 12
        bolt(part, D((math.cos(a) * 0.0772, math.sin(a) * 0.0772, 0.0055)), DISH_N, 0.0024, 0.0016, "steel_dark")
    # four clamps over the rim
    for k in range(4):
        a = 2 * math.pi * k / 4 + math.pi / 4
        radial = Vector((math.cos(a), math.sin(a), 0.0))
        tang = Vector((-math.sin(a), math.cos(a), 0.0))
        m = DISH_F @ Matrix((tang, radial, Vector((0, 0, 1)))).transposed().to_4x4()
        part.box((0, 0.0790, -0.0015), (0.0120, 0.0070, 0.0155), "orange_dark", bevel=0.0015, matrix=m)
    # inner panel seams: six radial ribs and a ring
    for k in range(6):
        a = 2 * math.pi * k / 6 + math.pi / 2
        pts = [D((math.cos(a) * r, math.sin(a) * r, dish_z(r) + 0.0010))
               for r in [0.016 + (0.070 - 0.016) * i / 7 for i in range(8)]]
        part.sweep([tuple(p) for p in pts], K.circle(0.0016, 6), "cream_dark")
    rr = 0.046
    part.lathe(DISH_F, [(rr - 0.0016, dish_z(rr - 0.0016) + 0.0002), (rr, dish_z(rr) + 0.0018),
                        (rr + 0.0016, dish_z(rr + 0.0016) + 0.0002)], "cream_dark", n=48, closed=True)
    # back: eight radial ribs and bolts between them
    for k in range(8):
        a = 2 * math.pi * k / 8 + math.pi / 8
        pts = [D((math.cos(a) * r, math.sin(a) * r, back_z(r) - 0.0010))
               for r in [0.026 + (0.071 - 0.026) * i / 6 for i in range(7)]]
        part.sweep([tuple(p) for p in pts], K.rounded_rect(0.0042, 0.0030, 0.0010, 1), "cream_dark")
        b = a + math.pi / 8
        r = 0.058
        bolt(part, D((math.cos(b) * r, math.sin(b) * r, back_z(r))), -DISH_N, 0.0024, 0.0016, "steel_dark")


HORN_FACE = 0.0250   # front face of the feed horn head (local z in the dish frame)


def horn(part, sender):
    """Feed horn on the dish axis: collar, stem, head with a dark centre and the cyan ring (Sender)."""
    z0 = dish_z(0.0)
    f = HORN_FACE
    part.lathe(DISH_F, [(0, z0 - 0.001), (0.0115, z0 - 0.001), (0.0115, z0 + 0.0040), (0.0080, z0 + 0.0075),
                        (0, z0 + 0.0075)], "gunmetal", n=24, bevel=0.0)
    part.lathe(DISH_F, [(0, z0 + 0.006), (0.0062, z0 + 0.006), (0.0062, f - 0.012), (0, f - 0.012)], "steel_dark",
               n=20, bevel=0.0)
    part.lathe(DISH_F, [(0, f - 0.0150), (0.0100, f - 0.0150), (0.0135, f - 0.0120), (0.0135, f - 0.0025),
                        (0.0100, f - 0.0025), (0.0100, f - 0.0012), (0, f - 0.0012)], "gunmetal_dark", n=32, bevel=0.0)
    part.lathe(DISH_F, [(0, f - 0.0016), (0.0060, f - 0.0016), (0.0060, f - 0.0006), (0, f - 0.0006)], "screen", n=20,
               bevel=0.0)
    # glowing ring on the face, wrapping over the edge of the head so it reads from the side too
    sender.lathe(DISH_F, [(0.0060, f - 0.0025), (0.0100, f - 0.0025), (0.0138, f - 0.0030), (0.0140, f - 0.0010),
                          (0.0125, f + 0.0004), (0.0060, f + 0.0004)], "glow_cyan", n=32, closed=True)


# ------------------------------------------------------------------ build
def build():
    t = K.Tool(NAME, CATEGORY, "Restscanner v3: Pistolenscanner mit Suchschuessel (Antenne) auf Drehteller, Display "
                               "zum Spieler. Pivot = Griff, +Z = Suchrichtung. Antenne schwenkt um Y, Suchlinie/"
                               "Suchimpuls/Zielmarke auf dem Display.")
    body_part = t.part("Gehaeuse")
    body(body_part)
    turntable(body_part)
    rear_cap(body_part)
    pipes(body_part)
    grip(body_part)
    window = t.part("Frontfenster", (0.0, 0.0855, 0.1800))
    head(body_part, window)
    centre = L((0.0, SCREEN_TOP, SCREEN_Z))
    rings = t.part("Bildschirm", tuple(centre))
    line = t.part("Suchlinie", tuple(L((0.0, SCREEN_TOP + 0.0008, SCREEN_Z))))
    pulse = t.part("Suchimpuls", tuple(L((0.0, SCREEN_TOP + 0.0011, SCREEN_Z - PULSE_TRAVEL / 2))))
    mark = t.part("Zielmarke", tuple(L((MARK_POS[0], SCREEN_TOP + 0.0014, SCREEN_Z + MARK_POS[1]))))
    display(body_part, rings, line, pulse, mark)
    ant = t.part("Antenne", tuple(TT))
    sender = t.part("Sender", tuple(D((0.0, 0.0, HORN_FACE))), parent=ant)
    antenna(ant, sender)
    t.build()
    animate(t)
    # parts that are hidden while held (rig idle scale 0) keep scale 1 in the rest pose for the game; keep them out
    # of the review renders
    for name in ("Suchimpuls", "Zielmarke"):
        t.obj(name).hide_render = True
    return t


# ------------------------------------------------------------------ preview take (same maths as Player/ToolRig.cs)
def _ease(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def _pulse(t, rise, fall):
    if t is None:
        return 0.0
    if t < rise:
        return _ease(t / rise)
    return _ease(1 - (t - rise) / fall) if fall > 0 else 0.0


IDLE_START, IDLE_FRAMES = 1, 96       # 4 s: one dish sweep, two line sweeps (seamless)
USE_FRAMES = 44                       # scan with a hit: pulse out and back, mark up and down


def animate(t):
    """Frame 0 = modelled pose (all parts visible, for the FBX rest pose). Idle 1-97 (loop), Einsatz 97-141: a scan
    that finds residue (Strike + Mark at frame 97)."""
    fps = K.FPS
    p = PROFILE
    acc = [0.0] * len(RIG)
    end = IDLE_START + IDLE_FRAMES + USE_FRAMES
    sub = 8
    for f in range(0, end + 1):
        if f == 0:
            values = None
        else:
            if f > IDLE_START:
                # integrate the accumulators over the last frame
                for k in range(sub):
                    tt = (f - 1 + (k + 0.5) / sub - IDLE_START - IDLE_FRAMES) / fps
                    for c, ch in enumerate(RIG):
                        w = _weight(ch, tt, p)
                        acc[c] += (ch.get("hz_idle", 0) + (ch.get("hz_work", 0) - ch.get("hz_idle", 0)) * w) / fps / sub
            tt = (f - IDLE_START - IDLE_FRAMES) / fps
            values = []
            for c, ch in enumerate(RIG):
                w = _weight(ch, tt, p)
                base = ch["idle"] + (ch["work"] - ch["idle"]) * w
                pulse = ch.get("pulse_idle", 0) + (ch.get("pulse_work", 0) - ch.get("pulse_idle", 0)) * w
                values.append(base + pulse * math.sin(2 * math.pi * (acc[c] + ch.get("phase", 0))))
        _key(t, f, values)
    t.section("Idle", IDLE_START, True)
    t.section("Einsatz", IDLE_START + IDLE_FRAMES, False)
    t.end(end)
    t.name_actions("Restscanner")


def _weight(ch, tt, p):
    if tt < 0:
        return 0.0
    if ch.get("by") == "mark":
        return _pulse(tt, p["mark_rise"], p["mark_fall"])
    return _pulse(tt, p["shot_rise"], p["shot_fall"])


def _key(t, f, values):
    swing, offs, scales = {}, {}, {}
    if values is not None:
        for ch, v in zip(RIG, values):
            name = ch["part"]
            if ch["kind"] == "swing":
                swing[name] = v
            elif ch["kind"] == "slide":
                ax = Vector(ch["axis"]).normalized()
                offs[name] = offs.get(name, Vector()) + ax * v
            elif ch["kind"] == "scale":
                scales[name] = scales.get(name, 1.0) * max(1e-4, v)
    # the kit mirrors Unity into Blender space: key_angle(theta) plays as AngleAxis(-theta) in Unity, so the clip
    # keys the negated rig angle to swing the same way as the game
    t.key_angle("Antenne", f, (0, 1, 0), -swing.get("Antenne", 0.0))
    for name in ("Suchlinie", "Suchimpuls"):
        t.key_offset(name, f, tuple(offs.get(name, Vector())))
    for name in ("Suchlinie", "Suchimpuls", "Zielmarke"):
        t.key_scale(name, f, scales.get(name, 1.0))
