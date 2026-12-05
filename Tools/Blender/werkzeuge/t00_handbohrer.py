"""00 Handbohrer (HandDrill) after Werkzeuge/bilder_neu/00_Handbohrer_*.png.

Starter tool: a chunky pistol drill. Round orange motor housing with cream side panels, rear vent cap and side
louvres, steel carry handle on top, motor display (three cyan bars) on the upper left shoulder, dark gearbox in front
with the mode dial (orange knob) on its left side, a thick right-hand auger bit with a three-sided carbide tip, cream
raked pistol grip (rubber core, cream shell, ribbed back), orange trigger, battery pack below with its own charge bars.

Unity space, metres, +Z = working direction, pivot = centre of the pistol grip. Dimensions are read off the side view
(1 px = 0.0007 m, origin at px (688, 440), overall length 0.49 m) and the two oblique views.

Moving parts: Gehaeuse (motor housing, buzzes by a fraction of a millimetre; the grip is NOT part of it),
Spindel (auger bit and chuck collar, child of Gehaeuse, turns about +Z), Motoranzeige (glow bars, child of Gehaeuse),
Abzug (trigger, pulled while drilling). Griff (grip + battery) is static.
"""
import math

from mathutils import Matrix, Vector

import werkzeug_kit as K

NAME = "HandDrill"
CATEGORY = ""
# The reference views of the hand drill look more from the side (1) and more from behind (3) than the 05 set.
VIEWS = (("1_vorne-schraeg", 134.0, 24.0), ("2_seite", 90.0, 2.0), ("3_hinten-oben", 22.0, 27.0))

K.PALETTE["bit"] = ((0.48, 0.45, 0.42), K.PAINTED)      # brownish auger steel (satin: facing flights must not mirror each other)
K.PALETTE["bit_dark"] = ((0.34, 0.32, 0.30), K.METAL)
K.PALETTE["brass"] = ((0.74, 0.63, 0.44), K.METAL)      # carbide tip with a warm tint
K.PALETTE["handle_metal"] = ((0.50, 0.45, 0.40), K.METAL)  # warm dark metal of the carry handle

AY = 0.120          # spindle axis height above the grip centre
CY = 0.1315         # centre of the housing section
HW, HH = 0.068, 0.0715   # half width / half height of the housing
R_SEC = 0.038      # corner radius of the round housing section
R_END = 0.019      # rounding of the rear end
SPINDLE_Z = 0.203   # pivot of the spindle (front face of the gearbox)

# spindle speed (deg/s, negative = clockwise seen from the grip, the auger is right-handed and conveys backwards)
WORK_SPEED = -1440.0
# housing buzz (metres, Hz); the game uses the same values through RIG below
BUZZ_IDLE, BUZZ_WORK, BUZZ_HZ = 0.0004, 0.0009, 8.0
TRIGGER_PULL = 0.005

# ---- game data (manifest -> gen_tool_rigs.py -> Assets/_Game/Player/ToolRigs.cs)
GAME_MODEL = "HandDrill"
# A cut lands every 0.65 s while the button is held: hold 0.85 s keeps the drive in work between cuts.
PROFILE = {"spin_up": 10 / 24, "spin_down": 1.0, "hold": 0.85, "shot_rise": 0.05, "shot_fall": 0.4}
# 0.84 x 0.487 m = 0.41 m, as large in the hand as the old hand drill.
HAND = {"scale": 0.84}
RIG = [
    {"part": "Spindel", "kind": "spin", "axis": [0, 0, 1], "idle": 0.0, "work": WORK_SPEED},
    {"part": "Gehaeuse", "kind": "slide", "axis": [0, 1, 0], "idle": 0.0, "work": 0.0,
     "pulse_idle": BUZZ_IDLE, "pulse_work": BUZZ_WORK, "hz_idle": BUZZ_HZ, "hz_work": BUZZ_HZ},
    {"part": "Gehaeuse", "kind": "slide", "axis": [1, 0, 0], "idle": 0.0, "work": 0.0,
     "pulse_idle": round(BUZZ_IDLE * 0.7, 6), "pulse_work": round(BUZZ_WORK * 0.7, 6), "hz_idle": BUZZ_HZ, "hz_work": BUZZ_HZ,
     "phase": 0.25},
    {"part": "Motoranzeige", "kind": "glow", "idle": 1.6, "work": 3.0, "pulse_idle": 0.35, "pulse_work": 0.15,
     "hz_idle": 0.6, "hz_work": 2.0},
    {"part": "Abzug", "kind": "slide", "axis": [0, 0, -1], "idle": 0.0, "work": TRIGGER_PULL},
]

SWAP_UVW = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))  # (u, v, w) -> (x=w, y=v, z=u)


# ------------------------------------------------------------------ local geometry helpers
def side_plate(part, poly_zy, x0, x1, color, bevel=0.003):
    """Plate drawn in the side view (z, y) and extruded across x from x0 to x1."""
    part.add(K.geo_prism(poly_zy, x0, x1), SWAP_UVW, color, bevel)


def bolt(part, pos, axis, radius=0.0042, height=0.0030, color="steel"):
    m = K.axis_frame(pos, axis)
    part.lathe(m, [(0, -0.002), (radius, -0.002), (radius, height * 0.55), (radius * 0.72, height), (0, height)],
               color, n=12)


def round_poly(pts, r, steps=2):
    """Closed polygon with every corner rounded (quadratic Bezier, like K.rounded_path)."""
    out = []
    n = len(pts)
    for i in range(n):
        a, p, b = Vector(pts[i - 1]), Vector(pts[i]), Vector(pts[(i + 1) % n])
        da, db = (a - p).normalized(), (b - p).normalized()
        rr = min(r, (a - p).length * 0.45, (b - p).length * 0.45)
        s, e = p + da * rr, p + db * rr
        for k in range(steps + 1):
            t = k / steps
            q = (1 - t) ** 2 * s + 2 * (1 - t) * t * p + t * t * e
            out.append((q.x, q.y))
    return out


def octagon(hw, hh, ct, cb, r=0.013):
    """Housing section (x, y) around the origin, counter-clockwise; ct / cb = top / bottom chamfers."""
    pts = [(hw, -hh + cb), (hw, hh - ct), (hw - ct, hh), (-hw + ct, hh), (-hw, hh - ct), (-hw, -hh + cb),
           (-hw + cb, -hh), (hw - cb, -hh)]
    return round_poly(pts, r)


def geo_loft(stations):
    """stations = [(z, [(x, y), ...]), ...], equal point counts; quads between them, n-gon caps at both ends."""
    verts, faces = [], []
    n = len(stations[0][1])
    for z, poly in stations:
        verts += [(x, y, z) for x, y in poly]
    for s in range(len(stations) - 1):
        a, b = s * n, (s + 1) * n
        faces += [(a + k, a + (k + 1) % n, b + (k + 1) % n, b + k) for k in range(n)]
    faces.append(tuple(reversed(range(n))))
    last = (len(stations) - 1) * n
    faces.append(tuple(range(last, last + n)))
    return verts, faces


def geo_flight(z0, z1, turns, a0, r_in, r_out, h_in, h_out, rim=0.004, sweep=0.0, steps_per_turn=44, arc=6):
    """Helical auger flight around local Z. r_out(t), h_out(t) (t = 0..1 along the flight) give the outer radius and
    the half thickness at the rim; the section tapers from the core (r_in, h_in) to a flat outer band with
    rounded corners (radius `rim`), so the flights read as broad blades rather than a coil. `sweep` pushes the blade back
    by that many metres per metre of radius: the flights become shallow cones (stacked, slanted discs).
    Right-handed: the angle falls as z grows."""
    steps = max(8, int(steps_per_turn * turns))
    verts, faces = [], []
    sec = None
    for i in range(steps + 1):
        t = i / steps
        ro, ho = r_out(t), h_out(t)
        hi = max(h_in, ho)
        c = min(rim, ho)
        section = [(r_in, -hi)]
        for k in range(arc // 2 + 1):   # lower rim corner, flat outer band, upper rim corner
            ang = -math.pi / 2 + (math.pi / 2) * k / (arc // 2)
            section.append((ro - c + c * math.cos(ang), -ho + c + c * math.sin(ang)))
        for k in range(arc // 2 + 1):
            ang = (math.pi / 2) * k / (arc // 2)
            section.append((ro - c + c * math.cos(ang), ho - c + c * math.sin(ang)))
        section.append((r_in, hi))
        sec = len(section)
        a = a0 - 2 * math.pi * turns * t
        zc = z0 + (z1 - z0) * t
        ca, sa = math.cos(a), math.sin(a)
        verts += [(r * ca, r * sa, zc + dz - sweep * (r - r_in)) for r, dz in section]
    for i in range(steps):
        a, b = i * sec, (i + 1) * sec
        faces += [(a + k, a + (k + 1) % sec, b + (k + 1) % sec, b + k) for k in range(sec)]
    faces.append(tuple(reversed(range(sec))))
    faces.append(tuple(range(steps * sec, steps * sec + sec)))
    return verts, faces


def geo_tri_tip(z0, z1, z_apex, r, rot=0.0):
    """Three-sided carbide tip: a short triangular block from z0 to z1 and a pyramid up to the apex."""
    tri = [(r * math.cos(rot + 2 * math.pi * k / 3), r * math.sin(rot + 2 * math.pi * k / 3)) for k in range(3)]
    verts = [(x, y, z0) for x, y in tri] + [(x, y, z1) for x, y in tri] + [(0.0, 0.0, z_apex)]
    faces = [(2, 1, 0), (0, 1, 4, 3), (1, 2, 5, 4), (2, 0, 3, 5), (3, 4, 6), (4, 5, 6), (5, 3, 6)]
    return verts, faces


# ------------------------------------------------------------------ assemblies
def section(d=0.0):
    """Round housing section (x, y) around the origin, shrunk by d; 36 points."""
    return K.rounded_rect(2 * (HW - d), 2 * (HH - d), max(0.012, R_SEC - d), 8)


def housing(part):
    """Orange motor housing: round-cornered barrel with a large rounding at the rear end."""
    stations = []
    for k in range(9):
        a = math.radians(90 * (8 - k) / 8)
        stations.append((-0.080 - R_END * math.sin(a), R_END * (1 - math.cos(a))))
    stations += [(0.128, 0.0), (0.136, 0.0012), (0.142, 0.0035)]
    part.add(geo_loft([(z, [(x, CY + y) for x, y in section(d)]) for z, d in stations]), None, "orange", 0.0)
    # seam grooves around the shell
    for z in (-0.066, 0.122):
        ring = [(x * 1.006, CY + y * 1.006) for x, y in section()]
        part.add(geo_loft([(z, ring), (z + 0.0025, ring)]), None, "orange_dark", 0.0)
    # rear: round orange_dark frame around the cream octagonal vent grille, four screws in the frame
    R = Matrix.Translation((0, CY, 0))
    part.lathe(R, [(0.0400, -0.1000), (0.0505, -0.1000), (0.0520, -0.1030), (0.0520, -0.1075), (0.0495, -0.1105),
                   (0.0400, -0.1105)], "orange_dark", n=48, closed=True)
    cap = octagon(0.0420, 0.0440, 0.0160, 0.0140, 0.004)
    part.add(K.geo_prism([(x, y + CY) for x, y in cap], -0.1175, -0.1000), None, "cream", 0.0024)
    part.box((0, CY, -0.1178), (0.054, 0.050, 0.002), "cream_dark", bevel=0.0008)
    for i in range(5):
        part.box((0, CY + (i - 2) * 0.0095, -0.1188), (0.048, 0.0048, 0.0022), "vent", bevel=0.0008)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        bolt(part, (math.cos(a) * 0.0460, CY + math.sin(a) * 0.0460, -0.1100), (0, 0, -1), 0.0034, 0.0022,
             "steel")
    part.box((0, CY + 0.0500, -0.1075), (0.016, 0.008, 0.010), "gunmetal_dark", bevel=0.002)
    for s in (-1, 1):
        part.box((s * 0.0500, CY - 0.008, -0.1075), (0.008, 0.016, 0.010), "gunmetal_dark", bevel=0.002)
    # top: raised ribbed plate in front of the handle and segmented plates between the handle feet
    part.box((0, CY + HH + 0.003, 0.096), (0.046, 0.008, 0.046), "orange", bevel=0.003)
    for i in range(3):
        part.box((0, CY + HH + 0.0072, 0.083 + i * 0.013), (0.038, 0.0025, 0.0040), "orange_dark", bevel=0.0008)
    for i in range(4):
        part.box((0, CY + HH + 0.0025, -0.048 + i * 0.026), (0.048, 0.0070, 0.0225), "orange", bevel=0.0022)
    # bottom pan where the grip joins
    part.box((0, CY - HH - 0.001, 0.000), (0.060, 0.006, 0.150), "gunmetal_dark", bevel=0.002)


PANEL = [(0.1176, 0.1484), (-0.0084, 0.1526), (-0.0259, 0.1330), (-0.0259, 0.0980), (-0.0084, 0.0784),
         (0.0896, 0.0720), (0.1176, 0.0826)]


def side_details(part, s):
    """Cream side panel with three slanted slots, orange louvres at the rear, screws (s = -1 left, +1 right)."""
    x_out = s * (HW + 0.0025)
    side_plate(part, round_poly(PANEL, 0.006), min(s * 0.054, x_out), max(s * 0.054, x_out), "cream", 0.0022)
    for i in range(3):
        z = 0.048 - i * 0.0150
        m = K.trs((s * (HW + 0.0026), 0.116, z), (30, 0, 0))
        part.box((0, 0, 0), (0.0030, 0.0320, 0.0068), "vent", bevel=0.0012, matrix=m)
    for z, y in ((0.079, 0.1435), (0.100, 0.0875), (-0.016, 0.0890), (-0.016, 0.1420)):
        bolt(part, (x_out, y, z), (s, 0, 0), 0.0040, 0.0026)
    # louvres: dark recess with five orange slats
    part.box((s * (HW - 0.0005), 0.1105, -0.055), (0.0050, 0.034, 0.048), "frame_dark", bevel=0.0012)
    for i in range(5):
        part.box((s * (HW + 0.0012), 0.0975 + i * 0.0065, -0.055), (0.0030, 0.0030, 0.044), "orange",
                 bevel=0.0009)
    for z, y, x in ((-0.086, 0.1480, 0.0645), (-0.086, 0.1080, 0.0645), (0.112, 0.1540, HW)):
        bolt(part, (s * x, y, z), (s, 0, 0), 0.0038, 0.0024, "steel_dark")


def gearbox(part):
    """Dark gearbox in front of the housing: cream collar arc on top, segmented bearing ring at the front."""
    M = Matrix.Translation((0, AY, 0))
    part.lathe(M, [(0, 0.118), (0.058, 0.118), (0.0625, 0.124), (0.0625, 0.192), (0.0600, 0.198), (0.0560, 0.201),
                   (0, 0.201)], "gunmetal_dark", n=40)
    part.ring(M, 0.0600, 0.0640, 0.172, 0.178, "steel_dark", n=40, bevel=0.0008)
    # front face: segmented light ring, dark recess inside
    part.ring(M, 0.0395, 0.0545, 0.200, 0.2105, "steel", n=40, bevel=0.0012)
    for k in range(8):
        a = 2 * math.pi * k / 8 + math.pi / 8
        part.box((math.cos(a) * 0.047, AY + math.sin(a) * 0.047, 0.2095), (0.0040, 0.0040, 0.0040), "vent",
                 rot=(0, 0, math.degrees(a)), bevel=0.0008)
    part.ring(M, 0.0545, 0.0590, 0.198, 0.2065, "gunmetal", n=40, bevel=0.0010)
    # cream collar arc over the top of the gearbox
    arc = []
    for i in range(13):
        a = math.radians(22 + 136 * i / 12)
        arc.append((0.0700 * math.cos(a), AY + 0.0700 * math.sin(a)))
    for i in range(13):
        a = math.radians(158 - 136 * i / 12)
        arc.append((0.0615 * math.cos(a), AY + 0.0615 * math.sin(a)))
    part.add(K.geo_prism(arc, 0.150, 0.197), None, "cream", 0.0025)
    part.add(K.geo_prism([(x * 1.02, AY + (y - AY) * 1.02) for x, y in arc[:13]] +
                         [(x * 0.98, AY + (y - AY) * 0.98) for x, y in arc[:13]][::-1], 0.1495, 0.1525),
             None, "cream_dark", 0.0)
    # dark lower block joining the gearbox to the housing bottom
    part.box((0, 0.075, 0.138), (0.090, 0.030, 0.050), "gunmetal_dark", bevel=0.006)


def mode_dial(part):
    """Mode dial on the left side of the gearbox (Mulde / Tunnel / Scheibe): orange knob with a lever and markers."""
    c = Vector((0.0, AY, 0.158))
    out = (-1, 0, 0)

    def at(x):
        return K.axis_frame((x, AY, 0.158), out)   # local +Z points to -X

    part.lathe(at(-0.030), [(0, 0.0), (0.052, 0.0), (0.054, 0.004), (0.054, 0.036), (0, 0.036)], "gunmetal_dark",
               n=40)
    part.ring(at(-0.030), 0.045, 0.0555, 0.036, 0.0415, "gunmetal", n=40, bevel=0.0010)
    part.lathe(at(-0.030), [(0, 0.035), (0.046, 0.035), (0.046, 0.0395), (0, 0.0395)], "gunmetal_dark", n=40)
    part.ring(at(-0.030), 0.0225, 0.0245, 0.0390, 0.0400, "frame_dark", n=32, bevel=0.0)
    # markers around the face: cream studs, one orange arrow
    for k in range(7):
        a = math.radians(30 + k * 42)
        p = c + Vector((-0.0695, math.sin(a) * 0.0365, math.cos(a) * 0.0365))
        bolt(part, p, out, 0.0034, 0.0018, "cream")
    m = K.axis_frame((-0.0695, AY - 0.026, 0.158 - 0.026), out)
    part.add(K.geo_prism([(-0.0045, -0.0035), (0.0045, -0.0035), (0.0, 0.0055)], 0.0, 0.0018), m, "orange", 0.0)
    # knob and lever
    part.lathe(at(-0.0690), [(0, 0.0), (0.0200, 0.0), (0.0200, 0.0035), (0.0185, 0.0050), (0, 0.0050)],
               "orange_dark", n=32, bevel=0.0)
    lever = K.trs((-0.0790, AY, 0.158), (45, 0, 0))
    part.box((0, 0, 0), (0.0120, 0.0520, 0.0135), "orange", bevel=0.0034, matrix=lever)
    part.box((-0.0062, 0.016, 0), (0.0012, 0.0140, 0.0040), "orange_dark", bevel=0.0004, matrix=lever)
    # plain bearing cap on the right side
    rc = K.axis_frame(c + Vector((0.030, 0, 0)), (1, 0, 0))
    part.lathe(rc, [(0, 0.0), (0.044, 0.0), (0.046, 0.004), (0.046, 0.034), (0.042, 0.038), (0, 0.038)],
               "gunmetal_dark", n=36)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        bolt(part, c + Vector((0.068, math.sin(a) * 0.032, math.cos(a) * 0.032)), (1, 0, 0), 0.0034, 0.0020)


def carry_handle(part):
    top = CY + HH
    corners = [(0, top + 0.002, 0.066), (0, 0.250, 0.056), (0, 0.250, -0.068), (0, top + 0.002, -0.078)]
    part.sweep(K.rounded_path(corners, 0.020, 8), K.rounded_rect(0.0150, 0.0125, 0.0060, 4), "handle_metal")
    for z in (0.064, -0.077):
        part.box((0, top + 0.004, z), (0.030, 0.010, 0.026), "steel_dark", bevel=0.0025)
        bolt(part, (0, top + 0.009, z - 0.007 if z > 0 else z + 0.007), (0, 1, 0), 0.0042, 0.0028, "steel")


DISPLAY = K.trs((-(HW - R_SEC) - R_SEC * 0.7071, CY + (HH - R_SEC) + R_SEC * 0.7071, -0.014), (0, 0, 45))


def display(body, glow):
    """Motor display on the upper left chamfer (three cyan bars)."""
    # the frame reaches into the curved shoulder so its edges sit on the shell
    body.box((0, -0.0010, 0), (0.034, 0.0100, 0.068), "frame_dark", bevel=0.0025, matrix=DISPLAY)
    body.box((0, 0.0042, 0), (0.024, 0.0020, 0.052), "screen", bevel=0.0008, matrix=DISPLAY)
    for i in range(3):
        glow.box((0, 0.0052, (i - 1) * 0.0155), (0.018, 0.0020, 0.0105), "glow_cyan", bevel=0.0008, matrix=DISPLAY)


def spindle(part):
    """Stepped dark chuck (three steps), strong core, broad right-handed auger flight (2 turns) and the
    three-sided carbide tip."""
    M = Matrix.Translation((0, AY, 0))
    part.lathe(M, [(0, SPINDLE_Z), (0.0400, SPINDLE_Z), (0.0418, 0.2060), (0.0418, 0.2140), (0.0398, 0.2165),
                   (0.0348, 0.2165), (0.0348, 0.2262), (0.0330, 0.2282), (0.0292, 0.2282), (0.0292, 0.2365),
                   (0.0272, 0.2385), (0, 0.2385)], "gunmetal", n=40)
    part.ring(M, 0.0410, 0.0426, 0.2090, 0.2112, "steel_dark", n=40, bevel=0.0)
    part.ring(M, 0.0340, 0.0356, 0.2205, 0.2225, "steel_dark", n=40, bevel=0.0)
    for k in range(6):
        a = 2 * math.pi * k / 6
        bolt(part, (math.cos(a) * 0.0372, AY + math.sin(a) * 0.0372, 0.2165), (0, 0, 1), 0.0019, 0.0013,
             "steel_dark")
    part.lathe(M, [(0, 0.2360), (0.0210, 0.2360), (0.0195, 0.3000), (0.0160, 0.3200), (0, 0.3200)], "bit",
               n=32)
    z0, z1 = 0.2480, 0.3180
    turns = 2.0

    def r_out(t):
        r = 0.0460 + (0.0310 - 0.0460) * t
        if t < 0.05:
            r = 0.030 + (r - 0.030) * (t / 0.05)
        if t > 0.88:
            r = r + (0.020 - r) * ((t - 0.88) / 0.12) ** 1.5
        return r

    def h_out(t):
        return 0.0072 + (0.0058 - 0.0072) * t

    # broad blade: 12-14 mm thick at the rim (reads as a solid screw like the reference, not a spring),
    # 15-25 mm flank from the core, flat outer band with rounded corners, slightly conical
    flight = geo_flight(z0, z1, turns, math.radians(70), 0.0170, r_out, 0.0090, h_out, rim=0.0030,
                        sweep=0.35, steps_per_turn=56, arc=6)
    part.add(flight, M, "bit", 0.0)
    # tip: three-sided carbide pyramid with a screw on every face
    part.add(geo_tri_tip(0.3140, 0.3230, 0.3670, 0.0310, math.radians(90)), M, "brass", 0.0018, angle=30)
    for k in range(3):
        a = math.radians(90 + 60 + 120 * k)
        rc = 0.0310 * 0.5   # inradius: distance of a face's base edge from the axis
        p = Vector((math.cos(a) * rc * 0.71, AY + math.sin(a) * rc * 0.71, 0.3365))
        n = Vector((math.cos(a) * 0.044, math.sin(a) * 0.044, 0.0155)).normalized()
        bolt(part, p, n, 0.0032, 0.0016, "steel_dark")


GRIP_RAKE = 16.0   # the grip leans back by this angle (side view)
# dark rubber core of the grip in the side view (z, y): finger grooves in front, palm swell at the back
GRIP = [(0.068, 0.080), (0.068, 0.055), (0.071, 0.012), (0.063, -0.006), (0.065, -0.019), (0.057, -0.032),
        (0.059, -0.044), (0.052, -0.060), (-0.051, -0.060), (-0.056, -0.036), (-0.054, -0.012), (-0.044, 0.020),
        (-0.0294, 0.0595), (-0.026, 0.080)]
BACK = [(-0.051, -0.060), (-0.056, -0.036), (-0.054, -0.012), (-0.044, 0.020), (-0.0294, 0.0595)]
# cream shell: frame under the housing and the S-shaped band running down the side to the collar
SHELL = [(0.066, 0.0720), (0.066, 0.0560), (0.046, 0.0504), (0.044, 0.028), (0.039, 0.000), (0.0336, -0.021),
         (0.0266, -0.042), (0.023, -0.060), (0.0115, -0.060), (0.014, -0.042), (0.0196, -0.021), (0.0266, 0.000),
         (0.0315, 0.028), (0.030, 0.0504), (-0.032, 0.0504), (-0.034, 0.0720)]


def back_z(y):
    """z of the grip's back edge at height y (linear along BACK)."""
    for (za, ya), (zb, yb) in zip(BACK, BACK[1:]):
        if ya <= y <= yb:
            return za + (zb - za) * (y - ya) / (yb - ya)
    return BACK[0][0] if y < BACK[0][1] else BACK[-1][0]


def grip(part):
    """Raked pistol grip: dark rubber core with finger grooves and palm swell, cream shell (frame under the
    housing, S-band down each side), raised side pads, cross ribs on the back, cream collar on the battery."""
    side_plate(part, round_poly(GRIP, 0.007, 3), -0.0250, 0.0250, "rubber", 0.0060)
    for s in (-1, 1):
        x0, x1 = s * 0.0215, s * 0.0285
        side_plate(part, round_poly(SHELL, 0.004, 2), min(x0, x1), max(x0, x1), "cream", 0.0018)
    part.box((0, 0.0620, 0.0600), (0.057, 0.0220, 0.0150), "cream", bevel=0.0040)
    # raised rubber pads on the side panel (they wrap the grip, so they show on both sides)
    for z, y, h, d in ((0.000, 0.038, 0.018, 0.040), (-0.019, 0.004, 0.034, 0.034), (-0.030, -0.031, 0.024, 0.030)):
        part.box((0, y, z), (0.0550, h, d), "rubber_light", rot=(GRIP_RAKE, 0, 0), bevel=0.0040)
    # cross ribs on the back
    for y in (0.040, 0.026, 0.012, -0.002, -0.016, -0.030, -0.044):
        part.box((0, y, back_z(y) + 0.0010), (0.0400, 0.0055, 0.0080), "rubber_light", rot=(GRIP_RAKE, 0, 0),
                 bevel=0.0020)
    # cream collar on the battery
    collar = [(0.072, -0.050), (0.074, -0.082), (-0.058, -0.082), (-0.056, -0.050)]
    side_plate(part, round_poly(collar, 0.006), -0.046, 0.046, "cream", 0.0040)
    for s in (-1, 1):
        for z in (0.055, -0.042):
            bolt(part, (s * 0.046, -0.067, z), (s, 0, 0), 0.0038, 0.0024)
    # screws in the cream frame where the grip meets the housing
    for s in (-1, 1):
        bolt(part, (s * 0.0285, 0.0610, 0.0560), (s, 0, 0), 0.0034, 0.0022)


BATTERY = [(0.122, -0.0735), (0.1410, -0.0920), (0.1410, -0.1390), (-0.0720, -0.1390), (-0.0740, -0.0920),
           (-0.0580, -0.0735)]
BASE = [(0.1370, -0.1360), (0.1370, -0.1620), (0.1200, -0.1770), (-0.0580, -0.1770), (-0.0720, -0.1640),
        (-0.0720, -0.1360)]


def battery(part):
    side_plate(part, BATTERY, -0.0610, 0.0610, "orange", 0.0060)
    side_plate(part, BASE, -0.0590, 0.0590, "gunmetal_dark", 0.0050)
    # front: four vertical slots in the dark base, orange chamfer plate above
    for i in range(4):
        part.box(((i - 1.5) * 0.0170, -0.1580, 0.1376), (0.0060, 0.0220, 0.0030), "vent", bevel=0.0010)
    # latch: grooved dark button and an orange block on the front top
    latch = K.trs((0, -0.0720, 0.112), (-8, 0, 0))
    part.box((0, 0, 0), (0.050, 0.018, 0.040), "gunmetal", bevel=0.004, matrix=latch)
    for i in range(4):
        part.box((0, 0.0092, (i - 1.5) * 0.0085), (0.040, 0.0016, 0.0035), "vent", bevel=0.0006, matrix=latch)
    part.box((0, -0.0660, 0.080), (0.044, 0.018, 0.024), "orange", bevel=0.004)
    for s in (-1, 1):
        # side inset: charge bars and slanted vents
        part.box((s * 0.0605, -0.1310, 0.021), (0.0040, 0.0400, 0.1440), "frame_dark", bevel=0.0030)
        part.box((s * 0.0625, -0.1290, 0.064), (0.0020, 0.0220, 0.0440), "screen", bevel=0.0008)
        for k in range(3):
            part.box((s * 0.0632, -0.1290, 0.078 - k * 0.0140), (0.0020, 0.0150, 0.0090), "glow_cyan",
                     bevel=0.0008)
        for k in range(4):
            m = K.trs((s * 0.0630, -0.1300, 0.0010 - k * 0.0125), (-25, 0, 0))
            part.box((0, 0, 0), (0.0030, 0.0270, 0.0045), "vent", bevel=0.0009, matrix=m)
        for z, y in ((0.125, -0.0960), (-0.060, -0.0960), (0.125, -0.1640), (-0.058, -0.1640)):
            bolt(part, (s * (0.0610 if y > -0.14 else 0.0590), y, z), (s, 0, 0), 0.0038, 0.0024,
                 "steel" if y > -0.14 else "steel_dark")


TRIGGER = [(0.0640, 0.0520), (0.0960, 0.0520), (0.1030, 0.0380), (0.0990, 0.0180), (0.0860, 0.0020),
           (0.0710, -0.0020), (0.0600, 0.0060)]


def trigger(part):
    side_plate(part, round_poly(TRIGGER, 0.005, 3), -0.0140, 0.0140, "orange", 0.0040)
    for i in range(3):
        m = K.trs((0.0, 0.0300 - i * 0.0100, 0.1000 - i * 0.0025), (0, 0, 0))
        part.box((0, 0, 0), (0.0240, 0.0030, 0.0040), "orange_dark", bevel=0.0008, matrix=m)


def build():
    t = K.Tool(NAME, CATEGORY, "Handbohrer (T0) v3: Pistolenbohrer mit Schneckenbohrer, Pivot = Griffmitte, +Z. "
                               "Spindel dreht um Z, Gehaeuse brummt, Motoranzeige pulsiert, Abzug wird gezogen.")
    griff = t.part("Griff")
    grip(griff)
    battery(griff)
    body = t.part("Gehaeuse", (0.0, CY, 0.0))
    housing(body)
    for s in (-1, 1):
        side_details(body, s)
    gearbox(body)
    mode_dial(body)
    carry_handle(body)
    glow = t.part("Motoranzeige", tuple(DISPLAY.translation), parent=body)
    display(body, glow)
    bit = t.part("Spindel", (0.0, AY, SPINDLE_Z), parent=body)
    spindle(bit)
    abzug = t.part("Abzug", (0.0, 0.028, 0.075))
    trigger(abzug)
    t.build()
    animate(t)
    return t


def smooth(x):
    x = min(1.0, max(0.0, x))
    return x * x * (3 - 2 * x)


def animate(t):
    """Idle 0-48 (spindle still, housing buzz), Anlauf 48-58, Betrieb 58-82 (four turns, loops), Auslauf 82-106.
    Same envelope as Player/ToolRig: drive rises linearly over spin_up, falls over spin_down, smoothstep eased."""
    fps = K.FPS
    up, down = 10, 24
    weights = []
    for f in range(0, 107):
        if f <= 48:
            w = 0.0
        elif f < 58:
            w = smooth((f - 48) / up)
        elif f <= 82:
            w = 1.0
        else:
            w = smooth(1 - (f - 82) / down)
        weights.append(w)
    angle = 0.0
    for f in range(0, 107):
        if f > 0:
            angle += (weights[f - 1] + weights[f]) / 2 * WORK_SPEED / fps
        # Betrieb (w = 1) covers exactly four turns, so the loop is seamless. The kit's B() is a mirror:
        # key_angle(theta) ends up as AngleAxis(-theta) in Unity, so the take keys the negated RIG angle.
        t.key_angle("Spindel", f, (0, 0, 1), -angle)
        w = weights[f]
        amp = BUZZ_IDLE + (BUZZ_WORK - BUZZ_IDLE) * w
        ph = BUZZ_HZ * f / fps
        t.key_offset("Gehaeuse", f, (amp * 0.7 * math.sin(2 * math.pi * (ph + 0.25)),
                                     amp * math.sin(2 * math.pi * ph), 0.0))
        t.key_offset("Abzug", f, (0.0, 0.0, -TRIGGER_PULL * w))
    t.section("Idle", 0, True)
    t.section("Anlauf", 48, False)
    t.section("Betrieb", 58, True)
    t.section("Auslauf", 82, False)
    t.end(106)
    t.name_actions("Handbohrer")
