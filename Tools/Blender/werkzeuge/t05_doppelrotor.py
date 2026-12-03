"""05 Doppelrotor (TwinRotorDrill) after Werkzeuge/bilder_neu/05_Doppelrotor_*.png.

Two short, toothed cutter drums on their own spindles, two separately covered motors (cream hoods with vents),
orange frame with steel skids, wide rear stirrup handle (ribbed rubber), charge display with five cyan bars.

Unity space, metres, +Z = working direction, pivot = centre of the ribbed grip bar (top rear of the stirrup).
Dimensions are read off the side view (1 px = 0.000916 m, overall length 0.66 m) and the two oblique views.

Moving parts: Spindel_L / Spindel_R (cutter drums, counter-rotating about +Z, pivot on their axis) and
Ladeanzeige (glow bars, brightness driven by the game). Everything else is the static Gehaeuse.
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "TwinRotorDrill"
CATEGORY = "Drills"

AX = 0.090         # spindle offset from the centre line
AY = -0.102        # spindle height below the grip
SPINDLE_Z = 0.50   # pivot of the drums (front of the bearing collar)

# speeds of the animation (deg/s); the game uses the same values through RIG below
IDLE_SPEED = 180.0
WORK_SPEED = 1080.0

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
GAME_MODEL = "TwinRotorDrill"   # PlanetHarvest.Art.GameModel value this model belongs to
# Drive: spins up over spin_up s after a successful cut, stays at work while cuts keep coming (hold s after the
# last one), spins down over spin_down s. shot_*: envelope of a single use (here unused), mark_fall: scanner hits.
PROFILE = {"spin_up": 10 / 24, "spin_down": 1.0, "hold": 0.3, "shot_rise": 0.05, "shot_fall": 0.4}
# Pose in the player's hand (holder space, checked in play mode): the wide body sits lower with its nose raised so both
# hoods, the charge display and the cutter heads read from the eye.
HAND = {"scale": 0.74, "position": [0, -0.04, -0.05], "euler": [-12, 0, 0]}
# Part motions in the hand (Player/ToolRig.cs). value = base + pulse * sin(2*pi*(phase_accumulator + phase)), with
# base = lerp(idle, work, weight) and pulse = lerp(pulse_idle, pulse_work, weight); spin integrates idle/work as deg/s.
RIG = [
    {"part": "Spindel_L", "kind": "spin", "axis": [0, 0, 1], "idle": -IDLE_SPEED, "work": -WORK_SPEED},
    {"part": "Spindel_R", "kind": "spin", "axis": [0, 0, 1], "idle": IDLE_SPEED, "work": WORK_SPEED},
    {"part": "Ladeanzeige", "kind": "glow", "idle": 1.5, "work": 3.2, "pulse_idle": 0.6, "pulse_work": 0.0,
     "hz_idle": 0.5, "hz_work": 0.5},
]

SWAP_UVW = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))  # (u, v, w) -> (x=w, y=v, z=u)


def side_plate(part, poly_zy, x0, x1, color, bevel=0.003):
    """Plate drawn in the side view (z, y) and extruded across x from x0 to x1."""
    part.add(K.geo_prism(poly_zy, x0, x1), SWAP_UVW, color, bevel)


def bolt(part, pos, axis, radius=0.0062, height=0.004, color="steel"):
    m = K.axis_frame(pos, axis)
    part.lathe(m, [(0, -0.002), (radius, -0.002), (radius, height * 0.55), (radius * 0.72, height), (0, height)],
               color, n=12)


def drum(part, side):
    """Cutter drum of one spindle (side -1 = left, +1 = right); the right drum is the mirror image of the left one,
    so the helices and the lean of the picks are mirrored too."""
    c = Vector((side * AX, AY, 0.0))
    M = Matrix.Translation(c)
    # drive disc behind the drum (turns with it), drum body, front chamfer and polished cap
    part.lathe(M, [(0.020, 0.4900), (0.0740, 0.4900), (0.0770, 0.4935), (0.0770, 0.5000), (0.0740, 0.5040),
                   (0.020, 0.5040)], "steel_dark", n=36, closed=True)
    for k in range(8):
        a = 2 * math.pi * (k + 0.5) / 8
        bolt(part, c + Vector((math.cos(a) * 0.0690, math.sin(a) * 0.0690, 0.504)), (0, 0, 1), 0.0034, 0.0028,
             "steel")
    part.lathe(M, [(0, 0.503), (0.0650, 0.503), (0.0650, 0.590), (0.0600, 0.604), (0.0450, 0.6135), (0, 0.6135)],
               "gunmetal", n=36, bevel=0.0015)
    part.lathe(M, [(0, 0.611), (0.0330, 0.611), (0.0333, 0.6340), (0.0300, 0.6430), (0.0160, 0.6455), (0, 0.6455)],
               "steel", n=28, bevel=0.0012)
    part.ring(M, 0.0100, 0.0150, 0.6450, 0.6470, "steel_dark", n=20, bevel=0.0)
    # five helical flights (raised ridges) the teeth sit on
    hand = -side
    starts = 5
    turn = 0.36
    for s in range(starts):
        a0 = 2 * math.pi * s / starts + (0.30 if side > 0 else math.pi - 0.30)
        pts = []
        for i in range(13):
            t = i / 12
            z = 0.507 + t * 0.082
            a = a0 + hand * t * 2 * math.pi * turn
            pts.append(c + Vector((math.cos(a) * 0.0650, math.sin(a) * 0.0650, z)))
        part.sweep(pts, K.circle(0.0055, 8), "gunmetal_dark")
        # blocky teeth along the flight
        for j in range(4):
            t = 0.09 + j * 0.27
            z = 0.507 + t * 0.082
            a = a0 + hand * t * 2 * math.pi * turn
            tooth(part, c, a, 0.0640, z, hand)
    # front ring of teeth on the chamfer, pointing outwards and forwards
    for k in range(10):
        a = 2 * math.pi * k / 10 + (0.2 if side > 0 else math.pi - 0.2)
        tooth(part, c, a, 0.0505, 0.6050, hand, forward=0.70, scale=0.86)


def tooth(part, c, a, r, z, hand, forward=0.0, scale=1.0):
    """Blocky cutter tooth: a square holder block and a light, chamfered pyramidal cap leaning into the rotation,
    radially outwards (tilted forward by `forward` rad)."""
    radial = Vector((math.cos(a), math.sin(a), 0.0))
    up = (radial * math.cos(forward) + Vector((0, 0, 1)) * math.sin(forward)).normalized()
    tang = Vector((-math.sin(a), math.cos(a), 0.0)) * hand
    zed = tang.cross(up).normalized()
    m = Matrix((tang, up, zed)).transposed().to_4x4()
    m.translation = c + radial * r + Vector((0, 0, z))
    s = scale
    part.frustum(m, (0.0250 * s, 0.0220 * s), (0.0235 * s, 0.0205 * s), 0.0090 * s, "steel_dark", bevel=0.0013)
    top = m @ Matrix.Translation((0, 0.0085 * s, 0))
    part.frustum(top, (0.0225 * s, 0.0195 * s), (0.0150 * s, 0.0120 * s), 0.0120 * s, "carbide",
                 shift=(0.0030 * s, 0.0), bevel=0.0016)


def motor(part, side):
    c = Vector((side * AX, AY, 0.0))
    M = Matrix.Translation(c)
    # motor can: rear cap, plain rear section, slotted vent ring, finned front section
    part.lathe(M, [(0, 0.222), (0.044, 0.222), (0.0540, 0.2300), (0.0540, 0.4630), (0, 0.4630)], "motor", n=36,
               bevel=0.0012)
    part.ring(M, 0.052, 0.0575, 0.2300, 0.2810, "motor", n=36, bevel=0.0015)
    part.ring(M, 0.052, 0.0600, 0.2810, 0.2875, "steel_dark", n=36, bevel=0.0010)
    part.ring(M, 0.052, 0.0578, 0.2875, 0.3225, "gunmetal_dark", n=36, bevel=0.0010)
    for k in range(16):
        a = 2 * math.pi * (k + 0.5) / 16
        radial = Vector((math.cos(a), math.sin(a), 0))
        tang = Vector((-math.sin(a), math.cos(a), 0))
        m = Matrix((tang, radial, Vector((0, 0, 1)))).transposed().to_4x4()
        m.translation = c + radial * 0.0577 + Vector((0, 0, 0.3050))
        part.box((0, 0, 0), (0.0090, 0.0032, 0.0260), "vent", bevel=0.0010, matrix=m)
    part.ring(M, 0.052, 0.0600, 0.3225, 0.3290, "steel_dark", n=36, bevel=0.0010)
    for i in range(5):
        z = 0.3340 + i * 0.0135
        part.ring(M, 0.052, 0.0590, z, z + 0.0080, "gunmetal", n=36, bevel=0.0013)
    part.ring(M, 0.052, 0.0600, 0.4010, 0.4080, "steel_dark", n=36, bevel=0.0010)
    # static bearing collar in front of the motor
    part.lathe(M, [(0.050, 0.4600), (0.0730, 0.4600), (0.0760, 0.4640), (0.0760, 0.4850), (0.0735, 0.4890),
                   (0.050, 0.4890)], "steel", n=36, closed=True)
    part.ring(M, 0.0720, 0.0790, 0.4700, 0.4790, "steel_dark", n=36, bevel=0.0010)


HOOD_W = 0.0770    # half width of a hood
HOOD_H = 0.1270    # top of the hood above the spindle axis
HOOD_R = 0.0520    # shoulder radius
HOOD_T = 0.0105    # shell thickness
HOOD_BOTTOM = 0.055
HOOD_Z = (0.255, 0.4625)


def hood_profile():
    outer = []
    for cx, a0, a1 in ((HOOD_W - HOOD_R, 0, 90), (-HOOD_W + HOOD_R, 90, 180)):
        for i in range(9):
            a = math.radians(a0 + (a1 - a0) * i / 8)
            outer.append((cx + HOOD_R * math.cos(a), HOOD_H - HOOD_R + HOOD_R * math.sin(a)))
    ri = HOOD_R - HOOD_T
    inner = []
    for cx, a0, a1 in ((-HOOD_W + HOOD_R, 180, 90), (HOOD_W - HOOD_R, 90, 0)):
        for i in range(9):
            a = math.radians(a0 + (a1 - a0) * i / 8)
            inner.append((cx + ri * math.cos(a), HOOD_H - HOOD_R + ri * math.sin(a)))
    return [(HOOD_W, HOOD_BOTTOM)] + outer + [(-HOOD_W, HOOD_BOTTOM), (-HOOD_W + HOOD_T, HOOD_BOTTOM)] + inner + \
        [(HOOD_W - HOOD_T, HOOD_BOTTOM)]


# front cheek of a hood flank in the side view (z, y above the spindle axis), concave sweep up to the hood edge
CHEEK = [(0.4625, HOOD_BOTTOM + 0.006), (0.4625, -0.0250), (0.4560, -0.0340), (0.4060, -0.0340),
         (0.3990, -0.0260), (0.3960, 0.0000), (0.3880, 0.0260), (0.3740, 0.0440), (0.3580, HOOD_BOTTOM + 0.006)]


def hood(part, side):
    c = Vector((side * AX, AY, 0.0))
    M = Matrix.Translation(c)
    part.prism(M, hood_profile(), HOOD_Z[0], HOOD_Z[1], "cream", bevel=0.0040)
    for sx in (-1, 1):
        x = c.x + sx * (HOOD_W - HOOD_T / 2)
        part.add(K.geo_prism([(z, y + AY) for z, y in CHEEK], x - HOOD_T / 2, x + HOOD_T / 2), SWAP_UVW, "cream",
                 0.0030)
    # vent slots across the top, sunk into a darker frame
    part.box((c.x, c.y + HOOD_H + 0.0004, 0.3430), (0.050, 0.0030, 0.0880), "cream_dark", bevel=0.0013)
    for i in range(4):
        z = 0.3115 + i * 0.0210
        part.box((c.x, c.y + HOOD_H + 0.0018, z), (0.040, 0.0030, 0.0090), "vent", bevel=0.0010)
    # orange bracket on the front edge, screws on the flank and the cheek
    part.box((c.x - side * 0.040, c.y + 0.1080, 0.4700), (0.030, 0.030, 0.022), "orange", bevel=0.0040)
    for z, y in ((0.432, 0.040), (0.284, 0.085)):
        bolt(part, (c.x + side * HOOD_W, c.y + y, z), (side, 0, 0), 0.0055, 0.0030, "steel_dark")


# outer side plate in the side view (z, y): base band, triangle at the rear, strap up to the hood
PLATE = [(0.579, -0.2125), (0.579, -0.2043), (0.504, -0.1896), (0.453, -0.1438), (0.266, -0.1438),
         (0.218, -0.0943), (0.252, -0.0064), (0.225, -0.0027), (0.169, -0.1008), (0.133, -0.1832),
         (0.064, -0.2061), (0.064, -0.2125)]
# steel skid with the raised bolt plate in the middle
SKID = [(0.5850, -0.2125), (0.5910, -0.2220), (0.5880, -0.2360), (0.5780, -0.2446), (0.0700, -0.2446),
        (0.0610, -0.2360), (0.0610, -0.2125), (0.1760, -0.2125), (0.1830, -0.2015), (0.4400, -0.2015),
        (0.4470, -0.2125)]


def frame(part):
    for s in (-1, 1):
        x0, x1 = s * 0.1500, s * 0.1665
        side_plate(part, PLATE, min(x0, x1), max(x0, x1), "orange", 0.0035)
        for z, y in ((0.365, -0.190), (0.183, -0.147), (0.211, -0.071), (0.520, -0.200)):
            bolt(part, (s * 0.1665, y, z), (s, 0, 0))
        x0, x1 = s * 0.1330, s * 0.1700
        side_plate(part, SKID, min(x0, x1), max(x0, x1), "steel", 0.0030)
        for z in (0.426, 0.181):
            bolt(part, (s * 0.1700, -0.2270, z), (s, 0, 0), 0.0070, 0.0040, "steel_dark")
    # centre spine between the motors (orange rail between the hoods)
    spine = [(0.506, -0.205), (0.506, -0.080), (0.486, -0.050), (0.270, -0.012), (0.252, 0.016), (0.205, 0.016),
             (0.205, -0.205)]
    side_plate(part, spine, -0.0115, 0.0115, "orange", 0.003)
    bolt(part, (0.0, -0.128, 0.506), (0, 0, 1), 0.0085, 0.004, "steel_dark")
    # bottom pan between the plates (ends at the rear wall) and the front lip under the drums
    part.box((0, -0.2040, 0.385), (0.302, 0.017, 0.390), "orange_dark", bevel=0.004)
    # cross member behind the hoods; closed dark rear wall seen through the stirrup, with a vent grille
    part.box((0, -0.0040, 0.2300), (0.302, 0.0300, 0.0520), "orange", bevel=0.005)
    part.box((0, -0.1060, 0.1960), (0.302, 0.1900, 0.0160), "gunmetal_dark", bevel=0.004)
    for i in range(5):
        part.box((0, -0.065 - i * 0.020, 0.1875), (0.170, 0.0080, 0.0030), "vent", bevel=0.0010)


def display(body, glow):
    """Charge display on top at the rear, tilted towards the player; orange switch on its rear face below."""
    m = K.trs((0.0, 0.0170, 0.1670), (-10, 0, 0))
    body.box((0, -0.008, 0), (0.106, 0.058, 0.096), "frame_dark", bevel=0.007, matrix=m)
    body.box((0, 0.0215, 0.004), (0.088, 0.0030, 0.064), "screen", bevel=0.0012, matrix=m)
    for i in range(5):
        x = (i - 2) * 0.0165
        glow.box((x, 0.0237, 0.004), (0.0122, 0.0030, 0.034), "glow_cyan", bevel=0.0010, matrix=m)
    # grooved switch on the rear face of the display, towards the player
    sw = K.trs((0.0, 0.0050, 0.1110), (-10, 0, 0))
    body.box((0, 0, 0), (0.040, 0.030, 0.020), "orange", bevel=0.004, matrix=sw)
    for i in range(3):
        body.box((0, (i - 1) * 0.0075, -0.0102), (0.030, 0.0026, 0.0026), "orange_dark", bevel=0.0007, matrix=sw)


GRIP_SECTION = K.rounded_rect(0.050, 0.046, 0.016, 3)


def handle(part):
    """Wide, chunky rear stirrup: two D-shaped side loops (diagonal front leg), the ribbed grip bar across the top
    (pivot), a bottom bar and orange caps where the loops meet the body."""
    for s in (-1, 1):
        x = s * 0.1480
        corners = [(x, 0.0040, 0.215), (x, 0.0040, -0.0040), (x, -0.1900, -0.0040), (x, -0.1900, 0.140)]
        part.sweep(K.rounded_path(corners, 0.040, 6), GRIP_SECTION, "rubber", caps=True)
        part.sweep([(x, -0.176, 0.100), (x, -0.006, 0.152)], GRIP_SECTION, "rubber", caps=True)
        part.box((x, 0.0280, 0.1050), (0.054, 0.012, 0.044), "orange", bevel=0.004)
    # grip bar: chunky rounded-square rubber with eight wide ribs
    part.box((0, 0, 0), (0.300, 0.050, 0.054), "rubber", bevel=0.016, segments=4)
    for i in range(8):
        part.box(((i - 3.5) * 0.0330, 0, 0), (0.0190, 0.0570, 0.0610), "rubber_light", bevel=0.010, segments=3)
    part.sweep([(-0.150, -0.1900, 0.018), (0.150, -0.1900, 0.018)], GRIP_SECTION, "rubber", caps=True)


def build():
    t = K.Tool(NAME, CATEGORY, "Doppelrotor (T3) v3: zwei gezahnte Fraeskoepfe, Pivot = Griffstange, +Z. "
                               "Spindel_L/R drehen gegenlaeufig um Z, Ladeanzeige leuchtet.")
    body = t.part("Gehaeuse")
    for s in (-1, 1):
        motor(body, s)
        hood(body, s)
    frame(body)
    handle(body)
    glow = t.part("Ladeanzeige", (0.0, 0.040, 0.180))
    display(body, glow)
    for s, side in ((-1, "L"), (1, "R")):
        spindle = t.part("Spindel_" + side, (s * AX, AY, SPINDLE_Z))
        drum(spindle, s)
    t.build()
    animate(t)
    return t


def animate(t):
    """Idle 0-48 (slow, one turn), Anlauf 48-58, Betrieb 58-82 (three turns, loops), Auslauf 82-106."""
    fps = K.FPS
    angle = 0.0
    speeds = []
    for f in range(0, 107):
        if f < 48:
            v = IDLE_SPEED
        elif f < 58:
            x = (f - 48) / 10
            v = IDLE_SPEED + (WORK_SPEED - IDLE_SPEED) * x * x * (3 - 2 * x)
        elif f < 82:
            v = WORK_SPEED
        else:
            x = (f - 82) / 24
            v = WORK_SPEED + (IDLE_SPEED - WORK_SPEED) * (1 - (1 - x) ** 2)
        speeds.append(v)
    angles = [0.0]
    for f in range(1, 107):
        angle += (speeds[f - 1] + speeds[f]) / 2 / fps
        angles.append(angle)
    # snap the loops: idle exactly one turn, work exactly three turns
    angles = [a for a in angles]
    for f in range(0, 107):
        a = angles[f]
        if f <= 48:
            a = 360.0 * f / 48
        elif 58 <= f <= 82:
            a = angles[58] + 1080.0 * (f - 58) / 24
        elif f > 82:
            a = angles[f] - angles[82] + angles[58] + 1080.0
        # The kit's axis conversion mirrors, so a Blender key of -a is Unity AngleAxis(+a): the clip then turns like
        # the RIG (right head positive, left head negative).
        t.key_angle("Spindel_R", f, (0, 0, 1), -a)
        t.key_angle("Spindel_L", f, (0, 0, 1), a)
    t.section("Idle", 0, True)
    t.section("Anlauf", 48, False)
    t.section("Betrieb", 58, True)
    t.section("Auslauf", 82, False)
    t.end(106)
    t.name_actions("Doppelrotor")
