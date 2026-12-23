"""f02 heavy hover hauler (HoverHauler): a bull-nosed ore truck on four fat hover cushions.

Blunt bonnet with twin lamp eyes, grille and a massive orange bumper; an open driver's cab with a steel canopy on thick posts;
behind it a wide hopper whose bunker is open at the top, only two heavy grates (hinged on the centre spine) lie over it; a
tailgate that folds down as a ramp, two thrust nozzles with four petals each, four folding landing struts.
Bare worn steel and cast iron, orange only as accent, cyan light.
Stage parts: Seitenbunker_L/R (stage 1, more hold), Transferstrahl (stage 2, telescopic beam emitter on the hold front),
Booster (stage 3, speed: two rocket nacelles on the bunkers), Fangschale (stage 4, receiver dish for the beam throw).

Unity space, metres, z = driving direction, ground = y 0 (the cushions hover 0.33 m above it). Conventions: fahrzeug_kit.py.
The drawing helpers (Block: faceted hull with bent plates; Tool: rivets, girders, lamps) and the hover cushion come from
f01_hoverbike.py: one family of vehicles.

The game places the model under the rider: the crew figure stands upright in the origin, the first-person eye is at
(0, 1.85, 0) (VehicleBay: model = rider centre - 1.05 m). The seat is placed so that a SEATED rider of 1.8 m has his eyes
exactly there. In front of the eye everything stays below the line of sight, the canopy posts stand outside the picture.
"""
import math

from mathutils import Vector

from f01_hoverbike import Block, Tool, light_ring, mir, pod, rotor
from fahrzeug_kit import X, Y, Z, axis_frame, bone_frame, fan, patch, sector, shell, trs

NAME = "HoverHauler"
CATEGORY = "Vehicles"
DESCRIPTION = ("Schwerer Schwebe-Transporter: vier dicke Schwebekissen, Fahrerkanzel mit Dach und Steuerhorn, offener Bunker mit "
               "Gitterdeckeln und Heckklappe, zwei Schubduesen, Landestuetzen. Ausbau: Seitenbunker, Transferstrahl, Booster, "
               "Fangschale. Pivot = Boden.")
SIZE = 6.3
OLD_SIZE = (3.270, 2.220, 6.227)
AO_REACH = 0.34
PARTS = ("Gondel0", "Gondel1", "Gondel2", "Gondel3", "Schweber0", "Schweber1", "Schweber2", "Schweber3", "Ring0", "Ring1", "Ring2",
         "Ring3", "Steuerhorn", "Ladeklappe_L", "Ladeklappe_R", "Heckklappe", "Seitenbunker_L", "Seitenbunker_R", "Transferstrahl",
         "Booster", "Fangschale")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Hand_L", "Hand_R", "Fuss_L", "Fuss_R", "Schwebepunkt0", "Schwebepunkt1", "Schwebepunkt2",
           "Schwebepunkt3", "Schubpunkt_L", "Schubpunkt_R", "Strahlpunkt", "Fangpunkt", "Ladepunkt", "Lichtpunkt")

# ------------------------------------------------------------------ dimensions
PODS = (Vector((-1.15, 0.47, 2.05)), Vector((1.15, 0.47, 2.05)), Vector((-1.15, 0.47, -2.02)), Vector((1.15, 0.47, -2.02)))
PK, PH = 1.40, 1.80                                     # radial and axial scale of a cushion against the bike's
HUB = 0.655                                             # gimbal drum: this far inboard of the cushion's centre
STRUTS = (Vector((-0.70, 0.58, 1.00)), Vector((0.70, 0.58, 1.00)), Vector((-0.70, 0.58, -1.00)), Vector((0.70, 0.58, -1.00)))
STRUT_LEN = 0.573                                       # pivot to the sole, deployed: sole at y 0.007
JX, JY, JZ = 0.50, 0.74, -2.955                         # nozzles: x, y, hinge plane of the petals
PETAL_R = 0.190
LAMP = Vector((0.360, 1.000, 3.040))                    # right headlamp
LID_Z = 0.030
YOKE = Vector((0, 1.380, 0.380))                        # hub of the yoke
YOKE_AXIS = tuple(Vector((0, 0.110, -0.220)).normalized())
COLUMN = Vector((0, 1.240, 0.660))                      # where the column leaves the dash
DASH_N = Vector((0, 0.659, -0.753))                     # dash face normal (towards the eye)
DASH_V = Vector((0, 0.753, 0.659))                      # up along the dash face
DIAL = (Vector((-0.360, 1.392, 0.533)), Vector((0.360, 1.392, 0.533)))
GAUGE_AXIS = tuple(DASH_N)
GILL = Vector((0.845, 0.960, 1.640))                    # hinge of the right gill (front edge)
LID_HINGE = 0.035                                       # bunker grates: hinge x beside the spine
LID_Z0, LID_Z1 = -2.520, -1.420
FLAP = Vector((1.140, 1.550, -2.640))                   # hinge of the right air brake
GATE = Vector((0, 1.060, -3.110))                       # tailgate hinge
STEP = Vector((0.958, 0.800, -0.100))                   # hinge of the right step (top edge)
BEACON = Vector((0.880, 2.050, -0.990))
AERIAL = Vector((-0.880, 2.050, -0.990))
MAST = Vector((0, 2.080, -1.120))                       # stage 2: foot of the emitter mast
HEAD_DY, TRUN_DY = 0.120, 0.260                         # turret head and trunnion above the mast foot
DISH = Vector((0, 2.080, -2.810))                       # stage 4: foot of the receiver
BOOST_X, BOOST_Y = 1.240, 1.990

NOSE = Block([                                          # z, top, shoulder, lower, bottom, half widths
    (0.660, 1.430, 1.290, 0.900, 0.780, 0.620, 0.830, 0.810, 0.680), (0.960, 1.430, 1.290, 0.900, 0.780, 0.610, 0.820, 0.805, 0.670),
    (1.700, 1.410, 1.270, 0.900, 0.780, 0.580, 0.800, 0.790, 0.640), (1.820, 1.420, 1.280, 0.900, 0.785, 0.660, 0.930, 0.900, 0.660),
    (2.520, 1.350, 1.215, 0.900, 0.790, 0.620, 0.900, 0.870, 0.640), (2.960, 1.220, 1.115, 0.900, 0.800, 0.520, 0.740, 0.730, 0.580)])
HOLD = Block([
    (-3.080, 2.020, 1.880, 1.240, 1.062, 0.960, 1.060, 1.050, 0.800), (-3.000, 2.070, 1.900, 1.220, 1.040, 1.000, 1.110, 1.100, 0.800),
    (-2.540, 2.070, 1.900, 1.180, 0.905, 1.000, 1.110, 1.100, 0.800), (-1.400, 2.070, 1.900, 1.180, 0.905, 1.000, 1.110, 1.100, 0.800),
    (-0.910, 2.070, 1.900, 1.180, 0.880, 1.000, 1.110, 1.100, 0.800), (-0.840, 2.030, 1.880, 1.190, 0.890, 0.970, 1.070, 1.060, 0.780)])
WALL = (                                                # side wall of the cab
    (-0.860, 1.340, 1.270, 0.820, 0.720, 0.110, 0.160, 0.150, 0.100), (0.560, 1.340, 1.270, 0.820, 0.720, 0.110, 0.160, 0.150, 0.100),
    (0.700, 1.300, 1.240, 0.830, 0.740, 0.090, 0.135, 0.130, 0.090))
SILL = Block(WALL, 0.800)
BUNKER = (                                              # side bunker of stage 1
    (-2.440, 1.760, 1.680, 1.250, 1.150, 0.110, 0.150, 0.150, 0.090), (-2.380, 1.822, 1.720, 1.220, 1.110, 0.130, 0.175, 0.170, 0.110),
    (-1.320, 1.822, 1.720, 1.220, 1.110, 0.130, 0.175, 0.170, 0.110), (-1.260, 1.760, 1.680, 1.250, 1.150, 0.110, 0.150, 0.150, 0.090))


def side_frame(x, s=1):
    """Plates in the y-z plane: local x = z, local y = y, thickness along x (outwards for s = -1 too)."""
    return bone_frame((x, 0, 0), Z, Y, (s, 0, 0))


def rear_frame(z):
    return bone_frame((0, 0, z), X, Y, Z)


def studs(body, block, places, lift, r=0.024, lv=0):
    """Rivets on both sides of a block: places (z, t)."""
    for s in (-1, 1):
        for z, t in places:
            Tool(body, block.frame(z, t, lift, s)).rivet((0, 0, 0), Z, r, lv=lv)


# ------------------------------------------------------------------ front
def bonnet(r, body):
    """Blunt bonnet: thick plates over a cast iron block, scoop, radiator boxes behind the gills."""
    NOSE.core(body, "cast_dark")
    P = NOSE.panel
    P(body, 0.700, 1.700, 2.40, 4.60, "steel_plate", 0.030, both=False, gap=0.012, cut=0.090, bevel=0.014)
    P(body, 1.814, 2.900, 2.40, 4.60, "steel_plate", 0.030, both=False, gap=0.012, cut=0.090, bevel=0.014)
    P(body, 0.700, 1.225, 0.80, 2.34, "steel_shade", 0.026, gap=0.010, cut=0.060, bevel=0.012)
    P(body, 1.814, (2.780, 2.900), 0.80, 2.34, "steel_plate", 0.028, gap=0.010, cut=0.070, bevel=0.013)
    P(body, 1.250, 1.670, 1.62, 2.34, "steel_shade", 0.026, gap=0.004, cut=0.030, bevel=0.010, lv=1)
    studs(body, NOSE, ((0.780, 1.18), (1.145, 1.18), (0.780, 1.86), (1.145, 1.86), (1.900, 1.76), (2.780, 1.76)), 0.027)
    studs(body, NOSE, ((0.800, 3.10), (1.600, 3.10), (1.890, 3.10), (2.790, 3.12)), 0.031)
    b = Tool(body)
    for s in (-1, 1):
        Tool(body, NOSE.frame(2.300, 1.80, 0.028, s)).lamp((0, 0, 0), (0.620, 0.060, 0.012), rim=0.020)
        Tool(body, NOSE.frame(0.960, 1.52, 0.026, s)).lamp((0, 0, 0), (0.220, 0.060, 0.012), rim=0.020, lv=1)
        # radiator box, the gill is a part of its own
        b.box((s * 0.770, 0.960, 1.460), (0.120, 0.230, 0.390), "cast_dark", bevel=0.014, lv=2)
        for i in range(4):
            b.box((s * 0.829, 0.960, 1.338 + i * 0.082), (0.010, 0.150, 0.036), "glow_cyan", bevel=0, lv=0 if i in (0, 3) else 1)
    # armoured fenders: thick bent plates over the inner half of the front cushions
    for s in (-1, 1):
        rows = []
        for z, w in ((1.720, 0.82), (1.840, 1.0), (2.460, 1.0), (2.640, 0.80)):
            rows.append([(s * x, y, z) for x, y in ((0.840, 1.150), (0.840 + 0.420 * w, 1.105), (0.840 + 0.640 * w, 0.985), (0.840 + 0.640 * w, 0.880), (0.840 + 0.590 * w, 0.880),
                                                    (0.840 + 0.395 * w, 1.020), (0.840, 1.055))])
        b.loft(rows, "steel_plate", 0.014, 2, 25.0, lv=2)
        b.loft([[(s * (x + dx), y + dy, z) for x, y, dx, dy in ((1.260, 1.105, -0.020, -0.020), (1.480, 0.985, -0.030, -0.030), (1.480, 0.985, 0.012, 0.012), (1.260, 1.105, 0.008, 0.016))]
                for z in (1.900, 2.400)], "safety", 0.006, 2, 25.0, lv=1)
        for z in (1.940, 2.380):
            b.girder([(s * 0.850, 0.985, z, 0.070, 0.120), (s * 1.200, 1.020, z, 0.060, 0.060)], "cast", up=Y, lv=1)
            b.rivet((s * 1.080, 1.1240, z), (s * 0.107, 1, 0), 0.024)
    # scoop on the bonnet
    y0, y1 = NOSE.at(NOSE.s_of(2.250), 3.5).y, NOSE.at(NOSE.s_of(1.560), 3.5).y
    b.loft([[(-0.210, y1 - 0.020, 1.480), (0.210, y1 - 0.020, 1.480), (0.150, y1 + 0.050, 1.520), (-0.150, y1 + 0.050, 1.520)],
            [(-0.230, y0 - 0.020, 2.180), (0.230, y0 - 0.020, 2.180), (0.180, y0 + 0.140, 2.130), (-0.180, y0 + 0.140, 2.130)]], "safety", 0.016, 2, 25.0, lv=2)
    b.box((0, y0 + 0.072, 2.156), (0.330, 0.074, 0.040), "vent", (-9, 0, 0), 0, lv=1)
    for x in (-0.085, 0.085):
        b.box((x, y0 + 0.072, 2.166), (0.026, 0.084, 0.040), "cast", (-9, 0, 0), 0, lv=0)


def face(r, body):
    """Front: twin lamps in thick barrels, grille between them, bumper like a jaw."""
    b = Tool(body)
    b.loft([[(x * 1.0, y, 2.930) for x, y in ((-0.560, 0.830), (0.560, 0.830), (0.640, 0.920), (0.640, 1.080), (0.440, 1.180), (-0.440, 1.180), (-0.640, 1.080), (-0.640, 0.920))],
            [(x, y, 3.050) for x, y in ((-0.530, 0.840), (0.530, 0.840), (0.600, 0.920), (0.600, 1.060), (0.420, 1.150), (-0.420, 1.150), (-0.600, 1.060), (-0.600, 0.920))]], "cast_dark", 0.014, lv=2)
    for s in (-1, 1):
        c = mir(LAMP, s)
        b.tube(c + Vector((0, 0, -0.030)), c + Vector((0, 0, 0.070)), 0.142, "cast", 22, lv=2)
        b.ring(c, Z, 0.104, 0.134, 0.060, 0.096, "steel_plate", 22, 0.006, lv=1)
        b.lathe(c, Z, [(0.107, 0.050), (0.107, 0.080), (0.080, 0.104), (0, 0.116)] if r.lod < 2 else [(0.122, 0.060), (0.112, 0.090), (0, 0.112)], "glow_amber", 20, lv=2)
        for k in (0, 1, 3, 4):
            a = math.radians(-36 + 72 * k * 0.75)
            b.rivet(c + Vector((math.cos(a) * 0.119, math.sin(a) * 0.119 - 0.0, 0.094)), Z, 0.0095)
    # grille: four thick bars, cyan behind them
    b.box((0, 1.000, 3.045), (0.360, 0.230, 0.060), "cast", bevel=0.012, lv=1)
    b.box((0, 1.000, 3.062), (0.300, 0.180, 0.046), "glow_cyan", bevel=0, lv=2)
    for i in range(4):
        b.box((-0.112 + i * 0.0747, 1.000, 3.082), (0.036, 0.200, 0.040), "steel_shade", bevel=0.006, lv=1)
    # bumper: angular steel beam, orange armour on its nose and corners
    b.girder([(-0.980, 0.770, 2.740, 0.140, 0.200), (-0.860, 0.745, 2.980, 0.160, 0.220), (-0.500, 0.730, 3.140, 0.160, 0.220), (0.500, 0.730, 3.140, 0.160, 0.220),
              (0.860, 0.745, 2.980, 0.160, 0.220), (0.980, 0.770, 2.740, 0.140, 0.200)], "steel_plate")
    b.box((0, 0.730, 3.212), (0.560, 0.170, 0.050), "safety", bevel=0.014, seg=2, lv=1)
    Tool(body, rear_frame(3.240)).hazard((0, 0.730, 0), (0.400, 0.090, 0.012), 6)
    for s in (-1, 1):
        b.girder([(s * 0.600, 0.734, 3.1025, 0.190, 0.246), (s * 0.810, 0.742, 3.0025, 0.190, 0.246)], "safety", lv=1, bevel=0.010)
        b.rivet((s * 0.240, 0.730, 3.236), Z, 0.020)
        b.box((s * 0.600, 0.860, 2.860), (0.110, 0.140, 0.260), "cast", bevel=0.014, lv=1)
        b.box((s * 0.330, 0.612, 3.120), (0.070, 0.090, 0.110), "iron", bevel=0.012, lv=1)


# ------------------------------------------------------------------ cab
def dial_frame(s):
    return bone_frame(DIAL[0 if s < 0 else 1] + DASH_N * 0.002, X, DASH_V, DASH_N)


def cockpit(r, body):
    """Tub with thick side walls, dash with two big dials and a cargo display, low windscreen, consoles, seat."""
    b = Tool(body)
    for s in (-1, 1):
        Block(WALL, s * 0.800).core(body, "cast_dark")
    SILL.panel(body, -0.780, 0.540, 0.85, 2.30, "steel_plate", 0.024, gap=0.0, cut=0.060, bevel=0.012)
    SILL.panel(body, -0.800, 0.545, 2.42, 4.58, "safety", 0.020, gap=0.0, cut=0.030, bevel=0.010)
    for s in (-1, 1):
        for z in (-0.700, 0.460):
            for t in (1.16, 1.84):
                Tool(body, SILL.frame(z, t, 0.024, s)).rivet((0, 0, 0), Z, 0.022)
        Tool(body, SILL.frame(-0.120, 1.72, 0.024, s)).lamp((0, 0, 0), (0.520, 0.050, 0.010), rim=0.018, lv=1)
        # boarding handle in the side wall
        b.girder([(s * 0.965, 1.060, -0.420, 0.030, 0.030), (s * 1.035, 1.060, -0.390, 0.030, 0.030), (s * 1.035, 1.060, 0.150, 0.030, 0.030), (s * 0.965, 1.060, 0.180, 0.030, 0.030)], "safety", lv=1)
        # lever consoles on the side walls
        b.box((s * 0.700, 1.346, 0.180), (0.150, 0.050, 0.300), "cast", bevel=0.012, lv=1)
        b.box((s * 0.700, 1.370, 0.180), (0.050, 0.008, 0.210), "vent", bevel=0, lv=0)
        for i in range(2):
            b.tube((s * 0.752, 1.366, 0.080 + i * 0.050), (s * 0.752, 1.384, 0.080 + i * 0.050), 0.014, ("glow_cyan", "glow_red")[i], 10, chamfer=0, open=1, lv=0)
    # floor with grip ribs, resting on the keel
    b.box((0, 0.7985, -0.130), (1.340, 0.049, 1.420), "cast", bevel=0.008, lv=2)
    for i in range(6):
        b.box((0, 0.826, -0.560 + i * 0.190), (1.000, 0.018, 0.060), "cast_dark", bevel=0, lv=0)
    # dash: side profile extruded across, face tilted towards the eye
    dash = [(0.460, 1.310), (0.600, 1.470), (0.660, 1.500), (0.760, 1.470), (0.760, 1.060), (0.560, 1.060), (0.460, 1.180)]
    Tool(body, side_frame(0)).plate(dash, -0.690, 0.690, "cast", 0.016, 2, lv=2)
    for s in (-1, 1):
        g = Tool(body, dial_frame(s))
        g.ring((0, 0, -0.012), Z, 0.074, 0.098, 0, 0.032, "safety", 22, 0.005, lv=1)
        g.tube((0, 0, -0.010), (0, 0, 0.0100), 0.0760, "dial", 22, chamfer=0, open=1, lv=1)
        for k in range(9):
            a = math.radians(210 - 30 * k)
            m = trs((math.cos(a) * 0.060, math.sin(a) * 0.060, 0.0110), (0, 0, 210 - 30 * k))
            Tool(body, g.m @ m).box((0, 0, 0), (0.017, 0.006, 0.004), "glow_red" if k > 6 else "glow_cyan", bevel=0, lv=0)
        g.lamp((s * 0.178, 0, -0.003), (0.040, 0.100, 0.007), "glow_mint" if s < 0 else "glow_cyan", rim=0.012, lv=1)
    # cargo display above the column
    sc = Tool(body, bone_frame(Vector((0, 1.440, 0.578)) + DASH_N * 0.004, X, DASH_V, DASH_N))
    sc.box((0, 0, 0), (0.300, 0.082, 0.034), "cast_dark", bevel=0.006, lv=1)
    for i in range(6):
        sc.box((-0.108 + i * 0.0432, 0, 0.017), (0.030, 0.050, 0.006), "glow_cyan" if i < 4 else "cast", bevel=0, lv=0)
    b.tube(COLUMN, YOKE - Vector(YOKE_AXIS) * 0.055, 0.050, "cast_dark", 14, 0.042, lv=2)

    # windscreen: three flat panes in a steel frame, its top stays under the line of sight
    def pane(v):
        return [Vector((x * (1 - 0.04 * v), 1.440 + 0.165 * v, 0.770 - 0.050 * v + d)) for x, d in ((-0.700, -0.100), (-0.400, 0.0), (0.400, 0.0), (0.700, -0.100))]
    rows = []
    for v in (0.0, 0.88):
        p = pane(v)
        rows.append([tuple(q) for q in p] + [tuple(q + Vector((-math.copysign(0.018, q.x) if abs(q.x) > 0.5 else 0, 0, -0.014))) for q in p[::-1]])
    b.loft(rows, "visor", 0, 1, 30.0, 2)
    b.girder([tuple(p) + (0.040, 0.034) for p in pane(1.0)], "steel_plate", lv=1)
    for s in (-1, 1):
        p = pane(0.4)[0 if s < 0 else 3]
        b.box(p + Vector((s * 0.004, 0, 0)), (0.050, 0.200, 0.070), "cast", (-14, 0, 0), 0.010, lv=1)
        # mirror: thick block on an angular stalk
        b.girder([(s * 0.860, 1.270, 0.610, 0.036, 0.036), (s * 0.970, 1.450, 0.640, 0.034, 0.034), (s * 1.080, 1.560, 0.620, 0.034, 0.034)], "cast", up=Z, lv=1)
        m = Tool(body, axis_frame(Vector((s * 1.130, 1.610, 0.605)), Vector((-s * 0.18, 0.10, -1))))
        shape = [(-0.100, -0.060), (-0.070, -0.090), (0.070, -0.090), (0.100, -0.060), (0.100, 0.060), (0.070, 0.090), (-0.070, 0.090), (-0.100, 0.060)]
        m.plate(shape, -0.050, 0.012, "steel_shade", 0.010, lv=1)
        m.plate([(x * 0.80, y * 0.80) for x, y in shape], 0.006, 0.018, "chrome", 0, lv=0)
    seat(r, body)
    canopy(r, body)


def seat(r, body):
    """Bucket seat: thick cushions on a cast iron shell, wide enough for a crew figure with its pack."""
    b = Tool(body)
    b.box((0, 0.880, -0.240), (0.400, 0.170, 0.400), "cast_dark", bevel=0.014, lv=2)
    b.box((0, 0.985, -0.230), (0.560, 0.070, 0.560), "cast", bevel=0.016, seg=2, lv=2)
    for i in range(2):
        z = -0.370 + i * 0.262
        b.loft([[(-w, y, z + dz) for w, y in ((0.240, 1.006), (0.252, 1.080), (0.215, 1.136))] + [(w, y, z + dz) for w, y in ((0.215, 1.136), (0.252, 1.080), (0.240, 1.006))]
                for dz in (-0.122, 0.122)], "leather", 0.030, 2, 24.0, 2)
    # backrest, leaning back a little
    q = Tool(body, trs((0, 1.040, -0.480), (-8, 0, 0)))
    q.box((0, 0.350, -0.020), (0.600, 0.760, 0.080), "cast", bevel=0.022, seg=2, lv=2)
    for i in range(2):
        q.box((0, 0.225 + i * 0.255, 0.040), (0.430, 0.240, 0.090), "leather", bevel=0.030, seg=2, lv=2)
    q.box((0, 0.800, 0.020), (0.300, 0.180, 0.100), "leather_dark", bevel=0.030, seg=2, lv=1)
    q.box((0, 0.730, -0.030), (0.160, 0.120, 0.040), "cast_dark", bevel=0, lv=1)
    for s in (-1, 1):
        q.box((s * 0.262, 0.330, 0.040), (0.070, 0.560, 0.120), "safety", bevel=0.020, seg=2, lv=1)


def canopy(r, body):
    """Steel roof over the driver on four thick posts, work lamps on its brow."""
    b = Tool(body)
    roof = Block([(-0.640, 2.390, 2.350, 2.312, 2.300, 0.520, 0.700, 0.700, 0.640), (0.220, 2.420, 2.370, 2.322, 2.306, 0.520, 0.700, 0.700, 0.640),
                  (0.400, 2.380, 2.340, 2.310, 2.300, 0.460, 0.620, 0.620, 0.580)])
    roof.core(body, "cast", bevel=0.010)
    roof.panel(body, -0.600, 0.200, 2.10, 4.90, "steel_plate", 0.020, both=False, gap=0.0, cut=0.070, bevel=0.010)
    for x in (-0.260, 0.260):
        b.box((x, 2.432, -0.200), (0.070, 0.030, 0.660), "cast", (-2, 0, 0), 0.010, lv=1)
    b.girder([(-0.655, 2.352, 0.210, 0.060, 0.110), (-0.560, 2.352, 0.402, 0.060, 0.110), (0.560, 2.352, 0.402, 0.060, 0.110), (0.655, 2.352, 0.210, 0.060, 0.110)], "safety", bevel=0.008)
    for s in (-1, 1):
        b.girder([(s * 0.800, 1.280, 0.600, 0.090, 0.100), (s * 0.790, 1.450, 0.560, 0.090, 0.100), (s * 0.640, 2.330, 0.120, 0.080, 0.090)], "steel_shade", up=Z)
        b.girder([(s * 0.780, 1.280, -0.760, 0.110, 0.110), (s * 0.770, 1.900, -0.760, 0.110, 0.110), (s * 0.640, 2.330, -0.560, 0.090, 0.100)], "steel_shade", up=Z)
        b.box((s * 0.788, 1.420, 0.567), (0.120, 0.090, 0.130), "safety", (25, 0, 0), 0.012, lv=1)
        # work lamps
        c = Vector((s * 0.340, 2.352, 0.430))
        b.box(c, (0.190, 0.096, 0.080), "cast_dark", bevel=0.012, lv=1)
        b.box(c + Vector((0, 0, 0.038)), (0.150, 0.060, 0.020), "glow_amber", bevel=0, lv=1)
        for z in (-0.500, 0.080):
            Tool(body, roof.frame(z, 3.0 + 0.10, 0.020, s)).rivet((0, 0, 0), Z, 0.022)
    b.lamp((0, 2.352, 0.432), (0.300, 0.034, 0.010), rim=0.012, lv=1)


# ------------------------------------------------------------------ hopper
def hold(r, body):
    """Wide hopper: closed bow and stern with an open bunker between them, thick ribs, armour between the ribs."""
    b = Tool(body)
    HOLD.core(body, "cast_dark", k0=0, k1=2)
    HOLD.core(body, "cast_dark", k0=3, k1=5)
    # the open bunker: a U of thick walls, sloping towards the floor
    wall = [(0.800, 0.911), (1.095, 1.182), (1.105, 1.898), (0.998, 2.064), (0.900, 2.064), (0.870, 1.960), (0.560, 1.240)]
    Tool(body).plate(wall + [(-x, y) for x, y in wall[::-1]], -2.547, -1.393, "cast", 0, lv=2)
    for i in range(3):
        z = -2.250 + i * 0.280
        for s in (-1, 1):
            b.girder([(s * 0.905, 1.990, z, 0.070, 0.060), (s * 0.575, 1.225, z, 0.070, 0.060)], "steel_shade", up=Z, lv=1)
    b.box((0, 1.244, -1.970), (0.900, 0.030, 1.020), "steel_shade", bevel=0, lv=1)
    for s in (-1, 1):
        b.box((s * 0.500, 1.256, -1.970), (0.040, 0.040, 1.020), "glow_cyan", bevel=0, lv=1)
    P = HOLD.panel
    # bow and stern roof, coaming round the opening
    P(body, -1.312, -0.900, 2.20, 4.80, "steel_plate", 0.026, both=False, gap=0.0, cut=0.070, bevel=0.012)
    P(body, -3.010, -2.615, 2.20, 4.80, "steel_plate", 0.026, both=False, gap=0.0, cut=0.070, bevel=0.012)
    for z, e in ((-2.552, -1), (-1.388, 1)):
        q = Tool(body, side_frame(0))
        q.plate([(z - e * 0.036, 2.040), (z + e * 0.050, 2.040), (z + e * 0.080, 2.130), (z + e * 0.080, 2.200), (z + e * 0.020, 2.200), (z - e * 0.036, 2.110)][::e], -0.930, 0.930, "safety", 0.012, 2, lv=2)
    for s in (-1, 1):
        q = Tool(body, rear_frame(0))
        q.plate([(s * x, y) for x, y in ((0.945, 2.040), (1.010, 2.040), (1.060, 2.130), (1.060, 2.200), (1.000, 2.200), (0.945, 2.110))], -2.632, -1.308, "safety", 0.012, 2, lv=2)
        for z in (-2.400, -2.115, -1.825, -1.540):
            b.rivet((s * 1.060, 2.165, z), (s, 0, 0), 0.020)
    # flanks: armour between ribs
    for z0, z1 in ((-2.505, -2.040), (-1.900, -1.405), (-1.230, -0.920)):
        P(body, z0, z1, 1.03, 2.0, "steel_plate", 0.028, gap=0.0, cut=0.050, bevel=0.012)
        P(body, z0, z1, 0.10, 0.97, "steel_shade", 0.020, gap=0.0, cut=0.040, bevel=0.010, lv=1)
    P(body, -2.990, -2.680, 1.03, 2.0, "cast", 0.014, gap=0.0, cut=0.040, bevel=0.008, lv=1)
    for s in (-1, 1):
        for z in (-2.572, -1.970, -1.300):
            line = [HOLD.at(HOLD.s_of(z), t) for t in (0.12, 1.0, 2.0, 3.0)]
            b.girder([(s * p.x, p.y, p.z, 0.096, 0.100) for p in line], "cast", up=Z, cut=0.2, lv=2, bevel=0.008)
            for y in (1.300, 1.780):
                b.rivet((s * 1.153, y, z), (s, 0, 0), 0.026)
        for z0, z1 in ((-2.505, -2.040), (-1.900, -1.405)):
            for z in (z0 + 0.100, z1 - 0.100):
                for t in (1.14, 1.88):
                    Tool(body, HOLD.frame(z, t, 0.027, s)).rivet((0, 0, 0), Z, 0.022)
            Tool(body, HOLD.frame((z0 + z1) / 2, 1.80, 0.028, s)).box((0, 0, 0), (0.240, 0.090, 0.030), "safety", bevel=0.010, lv=1)
        # fill gauge beside the cab
        q = Tool(body, side_frame(s * 1.134, s))
        q.box((-1.075, 1.540, 0.000), (0.150, 0.560, 0.024), "cast_dark", bevel=0.006, lv=1)
        for i in range(5):
            q.box((-1.075, 1.340 + i * 0.100, 0.008), (0.090, 0.066, 0.020), "glow_cyan" if i < 4 else "cast", bevel=0, lv=1)
    # fenders over the rear cushions, below the side bunkers of stage 1
    for s in (-1, 1):
        rows = []
        for z, w in ((-2.600, 0.82), (-2.480, 1.0), (-1.740, 1.0), (-1.580, 0.82)):
            rows.append([(s * x, y, z) for x, y in ((0.940, 1.092), (0.940 + 0.340 * w, 1.072), (0.940 + 0.560 * w, 0.985), (0.940 + 0.560 * w, 0.880), (0.940 + 0.510 * w, 0.880),
                                                    (0.940 + 0.320 * w, 0.990), (0.940, 1.000))])
        b.loft(rows, "steel_plate", 0.012, 2, 25.0, lv=2)
        b.loft([[(s * (x + dx), y + dy, z) for x, y, dx, dy in ((1.310, 1.060, -0.020, -0.020), (1.470, 0.997, -0.030, -0.030), (1.470, 0.997, 0.005, 0.012), (1.310, 1.060, 0.005, 0.012))]
                for z in (-2.380, -1.840)], "safety", 0.005, 2, 25.0, lv=1)
    # wall behind the driver
    w = Tool(body, rear_frame(-0.840))
    w.box((0, 1.560, 0.010), (1.300, 0.700, 0.050), "steel_shade", bevel=0.016, seg=2, lv=2)
    w.hazard((0, 1.120, 0.004), (1.360, 0.100, 0.020), 12)
    for x in (-0.580, 0.580):
        for y in (1.280, 1.840):
            w.rivet((x, y, 0.034), Z, 0.022)
    w.lamp((-0.420, 1.660, 0.036), (0.260, 0.150, 0.010), rim=0.018, lv=1)
    w.box((0.430, 1.580, 0.040), (0.280, 0.420, 0.030), "cast", bevel=0.010, lv=1)
    w.box((0.340, 1.580, 0.060), (0.036, 0.150, 0.030), "safety", bevel=0.006, lv=1)
    # exhaust stacks behind the cab
    for s in (-1, 1):
        c = Vector((s * 0.985, 0, -0.745))
        b.tube(c + Vector((0, 1.250, 0)), c + Vector((0, 1.700, 0)), 0.086, "cast", 14, lv=2)
        b.tube(c + Vector((0, 1.690, 0)), c + Vector((0, 2.300, 0)), 0.066, "iron", 14, open=1, lv=2)
        b.ring(c, Y, 0.052, 0.082, 2.270, 2.360, "safety", 14, 0.006, lv=1)
        b.tube(c + Vector((0, 2.296, 0)), c + Vector((0, 2.316, 0)), 0.0535, "vent", 12, chamfer=0, open=1, lv=1)
        for k in range(3):
            b.box(c + Vector((s * 0.068, 1.840 + k * 0.110, 0)), (0.016, 0.060, 0.040), "vent", bevel=0, lv=0)
    # stern: lamps left and right of the tailgate
    q = Tool(body, rear_frame(-3.080))
    for s in (-1, 1):
        q.box((s * 0.985, 1.520, 0.000), (0.110, 0.620, 0.060), "cast", bevel=0.012, lv=1)
        for i in range(3):
            q.box((s * 0.985, 1.340 + i * 0.180, -0.028), (0.064, 0.130, 0.020), "glow_red" if i < 2 else "glow_amber", bevel=0, lv=1)
    # beacon and aerial on the front roof corners
    b.tube(BEACON - Vector((0, 0.090, 0)), BEACON + Vector((0, 0.052, 0)), 0.092, "cast", 16, lv=1)
    b.lathe(BEACON + Vector((0, 0.050, 0)), Y, [(0.054, -0.008), (0.054, 0.076), (0.036, 0.108), (0, 0.116)], "glow_amber", 16, lv=1)
    b.tube(AERIAL - Vector((0, 0.090, 0)), AERIAL + Vector((0, 0.040, 0)), 0.056, "cast", 14, open=1, lv=1)
    # cover plate where the emitter of stage 2 will stand
    b.tube((0, 2.070, -1.120), (0, 2.118, -1.120), 0.206, "cast", 8, lv=1)


def chassis(r, body):
    """Keel, cushion mounts, strut brackets, nozzle housings."""
    b = Tool(body)
    Block([(-2.640, 0.920, 0.860, 0.720, 0.660, 0.300, 0.400, 0.380, 0.260), (-2.300, 0.900, 0.820, 0.640, 0.560, 0.360, 0.440, 0.430, 0.330),
           (2.340, 0.820, 0.780, 0.640, 0.560, 0.360, 0.440, 0.430, 0.330), (2.860, 0.860, 0.820, 0.720, 0.660, 0.300, 0.400, 0.380, 0.260)]).core(body, "cast")
    for i, c in enumerate(PODS):
        s = 1 if c.x > 0 else -1
        hub = c - Vector((s * HUB, 0, 0))
        top = 0.800 if c.z > 0 else 0.900
        b.drum(hub, X, 0.136, 0.112, "safety", 18, 0, lv=1)
        b.girder([(s * 0.485, 0.400, c.z, 0.200, 0.100), (s * 0.485, 0.640, c.z, 0.340, 0.100), (s * 0.460, top, c.z, 0.460, 0.130)], "steel_plate", up=X, lv=2, bevel=0.010)
        b.rivet((s * 0.535, 0.660, c.z + 0.090), (s, 0, 0), 0.020)
        b.rivet((s * 0.535, 0.660, c.z - 0.090), (s, 0, 0), 0.020)
        b.hose([(s * 0.420, 0.700, c.z + 0.150), (s * 0.520, 0.690, c.z + 0.190), (s * 0.530, 0.560, c.z + 0.170), (s * 0.480, 0.480, c.z + 0.060)], 0.026, n=8, bend=0.05, lv=1)
    for c in STRUTS:
        s = 1 if c.x > 0 else -1
        b.box((s * 0.560, 0.640, c.z), (0.200, 0.130, 0.190), "cast_dark", bevel=0.014, lv=1)
    # battery cells along the keel
    for s in (-1, 1):
        for i in range(3):
            b.box((s * 0.440, 0.690, -0.420 + i * 0.420), (0.120, 0.150, 0.340), "steel_shade" if i != 1 else "safety", bevel=0.018, seg=2, lv=1)
        for i in range(3):
            b.box((s * 0.500, 0.690, -0.420 + i * 0.420), (0.012, 0.040, 0.220), "glow_cyan", bevel=0, lv=0)
        # nozzle housing under the stern
        c = Vector((s * JX, JY, 0))
        rows = [(0.130, 2.560, "cast_dark"), (0.200, 2.540, "cast"), (0.232, 2.620, "steel_plate"), (0.232, 2.860, "cast"), (0.212, 2.955, "cast_dark"), (0.156, 2.955, "vent"), (0.150, 2.900, "vent")]
        shell(body, c, (0, 0, -1), rows, 26)
        b.tube(Vector((s * JX, JY, -2.690)), Vector((s * JX, JY, -2.704)), 0.156, "vent", 20, chamfer=0, lv=2)
        for k in range(8):
            d = Vector((math.cos(math.radians(22.5 + 45 * k)), math.sin(math.radians(22.5 + 45 * k)), 0))
            b.rivet(c + d * 0.2275 + Vector((0, 0, -2.800)), d, 0.018)
        b.box((s * JX, 0.945, -2.740), (0.200, 0.090, 0.260), "cast", bevel=0.012, lv=1)


# ------------------------------------------------------------------ small moving parts
def strut(g, c, front):
    """Landing strut: folded flat under the side wall, swings down by 90 degrees; its sole faces the ground then."""
    b = Tool(g)
    s = 1 if c.x > 0 else -1
    d = Vector((0, 0, -1 if front else 1))
    b.drum(c, X, 0.066, 0.096, "safety", 14, 0)
    b.tube(c + Vector((s * 0.044, 0, 0)), c + Vector((s * 0.062, 0, 0)), 0.044, "cast", 8, open=1, lv=1)
    b.girder([tuple(c + d * 0.030) + (0.080, 0.084), tuple(c + d * 0.340) + (0.070, 0.074)], "steel_shade")
    b.tube(c + d * 0.320, c + d * 0.500, 0.028, "chrome", 12, open=3, lv=1)
    foot = c + d * (STRUT_LEN - 0.040)
    b.tube(c + d * 0.470, foot, 0.042, "cast", 14, 0.066, lv=1)
    b.tube(foot - d * 0.004, c + d * STRUT_LEN, 0.078, "rubber", 14, lv=1)


def step(g, s):
    """Folding step below the side wall: hangs down along the flank, swings out to horizontal when parked (tread up then)."""
    b = Tool(g)
    p = mir(STEP, s)
    b.tube(p + Vector((0, 0, -0.210)), p + Vector((0, 0, 0.210)), 0.022, "cast", 10, lv=1)
    b.box(p + Vector((s * 0.016, -0.088, 0)), (0.026, 0.164, 0.390), "safety", bevel=0.008, lv=1)
    for i in range(3):
        b.box(p + Vector((s * 0.032, -0.046 - i * 0.044, 0)), (0.012, 0.020, 0.330), "cast_dark", bevel=0, lv=0)


def yoke_frame():
    w = Vector(YOKE_AXIS)
    return bone_frame(YOKE, X, Vector((0, -w.z, w.y)), w)


def yoke(r, g):
    """Two-handed yoke with thick grips; it turns about the column axis."""
    f = yoke_frame()
    q = Tool(g, f)
    q.tube((0, 0, -0.060), (0, 0, 0.024), 0.062, "cast_dark", 16, lv=1)
    q.tube((0, 0, 0.020), (0, 0, 0.036), 0.044, "safety", 8, open=1, lv=1)
    q.box((0, -0.022, -0.006), (0.370, 0.056, 0.044), "steel_plate", bevel=0.012, lv=2)
    for s in (-1, 1):
        q.girder([(s * 0.150, -0.026, -0.006, 0.040, 0.036), (s * 0.206, -0.034, -0.006, 0.040, 0.036), (s * 0.212, 0.000, -0.006, 0.040, 0.036)], "steel_plate", up=Z, lv=1)
        prof = [(0.014, -0.040), (0.028, -0.036)] + [(0.028 - 0.004 * (i % 2), -0.024 + i * 0.022) for i in range(5)] + [(0.028, 0.092), (0.014, 0.096)]
        q.lathe((s * 0.212, 0.018, -0.006), Y, prof if r.lod == 0 else [(0.014, -0.040), (0.027, -0.040), (0.027, 0.096), (0.014, 0.096)], "rubber", 12, lv=1)
        q.tube((s * 0.212, 0.108, -0.006), (s * 0.212, 0.134, -0.006), 0.024, "safety", 10, lv=1)
        q.tube((s * 0.212, 0.130, -0.006), (s * 0.212, 0.142, -0.006), 0.013, "glow_cyan" if s > 0 else "glow_red", 8, chamfer=0, open=1, lv=0)


def lever(g, s):
    b = Tool(g)
    p = Vector((s * 0.700, 1.375, 0.180))
    b.tube(p + Vector((-0.036, 0, 0)), p + Vector((0.036, 0, 0)), 0.024, "iron", 10, lv=0)
    b.girder([(p.x, p.y - 0.004, p.z, 0.026, 0.030), (p.x, p.y + 0.150, p.z - 0.030, 0.022, 0.026)], "chrome", up=Z, lv=1)
    b.lathe((p.x, p.y + 0.150, p.z - 0.030), Y, [(0, -0.014), (0.030, -0.012), (0.038, 0.020), (0.026, 0.050), (0, 0.056)], "safety", 10, lv=1)


def pedal(g, s):
    p = Vector((s * 0.160, 0.840, 0.540))
    Tool(g).tube(p + Vector((-0.060, 0, 0)), p + Vector((0.060, 0, 0)), 0.0190, "iron", 8, lv=0)
    f = Tool(g, bone_frame(p, X, Vector((0, 0.94, -0.34)), Vector((0, 0.34, 0.94))))
    f.box((0, 0.094, -0.012), (0.130, 0.186, 0.022), "steel_shade", bevel=0.005, lv=1)
    for i in range(3):
        f.box((0, 0.046 + i * 0.048, 0.002), (0.104, 0.022, 0.010), "rubber", bevel=0, lv=0)


def needle(g, s):
    q = Tool(g, dial_frame(s))
    q.plate([(-0.0055, -0.016), (0.0055, -0.016), (0.0024, 0.056), (-0.0024, 0.056)], 0.0150, 0.0190, "glow_red", 0, lv=0)
    q.tube((0, 0, 0.0088), (0, 0, 0.0230), 0.0130, "safety", 10, chamfer=0.001, open=1, lv=0)


def lamp_lid(g, s):
    """Upper lamp lid: thick slice of a ball shell that turns about x through the lamp."""
    c = mir(LAMP, s) + Vector((0, 0, LID_Z))
    ro, ri, lo, hi = 0.182, 0.158, 36.0, 104.0

    def fn(u, v):
        th, ph = math.radians(20 + 140 * u), math.radians(lo + (hi - lo) * v)
        n = Vector((math.cos(th), math.sin(th) * math.sin(ph), math.sin(th) * math.cos(ph)))
        return c + n * (ro + ri) / 2, n
    patch(g, fn, 8, 3, ro - ri, "safety")
    for e in (-1, 1):
        Tool(g).tube(c + Vector((e * 0.138, 0, 0)), c + Vector((e * 0.176, 0, 0)), 0.040, "cast", 10, chamfer=0, lv=1)


def gill(g, s):
    """Radiator cover: thick steel frame with three slats, hinged at its front edge."""
    b = Tool(g)
    x, z0, z1, y0, y1 = s * GILL.x, 1.280, 1.632, 0.856, 1.064
    if g.tool.lod == 2:
        b.box((x - s * 0.010, 0.960, (z0 + z1) / 2), (0.040, y1 - y0, z1 - z0), "steel_plate", bevel=0, lv=2)
        return
    for y in (y0 + 0.020, y1 - 0.020):
        b.box((x, y, (z0 + z1) / 2), (0.024, 0.040, z1 - z0), "steel_plate", bevel=0.007, lv=1)
    for i in range(4):
        b.box((x, 0.960, z0 + 0.044 + i * 0.080), (0.016, 0.150, 0.062), "steel_shade", (0, s * 24, 0), 0.004, lv=1)
    b.tube((x, 0.872, GILL.z), (x, 1.048, GILL.z), 0.019, "safety", 10, lv=1)


def cargo_lid(g, s):
    """Grate over the open bunker, hinged on the centre spine: heavy frame, thick bars, the ore stays visible."""
    b = Tool(g)
    y, x0, x1 = 2.130, 0.075, 0.925
    z0, z1 = LID_Z0 + 0.030, LID_Z1 - 0.030
    for z in (z0 + 0.040, z1 - 0.040):
        b.box((s * (x0 + x1) / 2, y, z), (x1 - x0 - 0.008, 0.056, 0.080), "steel_plate", bevel=0.012, seg=2, lv=2)
    for x, w in ((x0 + 0.030, 0.070), (x1 - 0.045, 0.090)):
        b.box((s * x, y, (z0 + z1) / 2), (w, 0.050, z1 - z0 - 0.140), "steel_plate", bevel=0.012, seg=2, lv=2)
    for i in range(2):
        b.box((s * (0.355 + i * 0.265), y, (z0 + z1) / 2), (0.060, 0.036, z1 - z0 - 0.140), "cast", bevel=0.010, lv=1)
    b.box((s * 0.490, y + 0.004, (z0 + z1) / 2), (0.740, 0.040, 0.070), "cast", bevel=0.010, lv=1)
    for z in (z0 + 0.040, z1 - 0.040):
        b.box((s * (x1 - 0.045), y + 0.006, z), (0.120, 0.064, 0.110), "safety", bevel=0.012, lv=1)
        b.rivet((s * (x1 - 0.045), y + 0.038, z), Y, 0.022)
    for z in (LID_Z0 + 0.200, LID_Z1 - 0.200):
        b.tube((s * LID_HINGE, 2.125, z - 0.080), (s * LID_HINGE, 2.125, z + 0.080), 0.026, "safety", 10, lv=1)
        b.box((s * 0.070, 2.134, z), (0.060, 0.030, 0.120), "cast", bevel=0.006, lv=1)
    b.girder([(s * 0.840, y + 0.020, -2.090, 0.030, 0.024), (s * 0.840, y + 0.074, -2.060, 0.030, 0.024), (s * 0.840, y + 0.074, -1.880, 0.030, 0.024), (s * 0.840, y + 0.020, -1.850, 0.030, 0.024)],
             "safety", up=X, lv=0)


def spine(r, body):
    """Beam across the open bunker that carries the hinges of the grates."""
    b = Tool(body)
    b.box((0, 2.066, (LID_Z0 + LID_Z1) / 2), (0.110, 0.070, LID_Z1 - LID_Z0 + 0.010), "cast", bevel=0.012, lv=1)
    for z in (LID_Z0 + 0.045, (LID_Z0 + LID_Z1) / 2, LID_Z1 - 0.045):
        b.box((0, 2.108, z), (0.060, 0.050, 0.080), "steel_shade", bevel=0.008, lv=1)


def tailgate(g):
    """Thick ramp with ribs; its lower edge is the hinge."""
    q = Tool(g, rear_frame(GATE.z))
    edge = [(-0.900, 1.100), (-0.870, 1.070), (0.870, 1.070), (0.900, 1.100), (0.900, 1.860), (0.830, 1.940), (-0.830, 1.940), (-0.900, 1.860)]
    q.plate(edge, -0.030, 0.026, "cast", 0.012, 2, lv=2)
    for s in (-1, 1):
        q.plate([(s * 0.080, 1.170), (s * 0.830, 1.170), (s * 0.830, 1.820), (s * 0.780, 1.870), (s * 0.080, 1.870)], -0.052, -0.020, "steel_plate", 0.012, 2, lv=2)
        for x, y in ((0.160, 1.250), (0.750, 1.250), (0.160, 1.790), (0.750, 1.790)):
            q.rivet((s * x, y, -0.052), (0, 0, -1), 0.024)
        q.box((s * 0.455, 1.520, -0.058), (0.110, 0.620, 0.036), "safety", bevel=0.012, seg=2, lv=1)
        q.tube((s * 0.640 - 0.110, 1.074, -0.004), (s * 0.640 + 0.110, 1.074, -0.004), 0.036, "safety", 10, lv=1)
    q.lamp((0, 1.780, -0.030), (0.080, 0.090, 0.012), "glow_red", rot=(0, 180, 0), rim=0.014, lv=1)


def air_brake(g, s):
    q = Tool(g, side_frame(s * (FLAP.x + 0.004), s))
    q.plate([(-2.990, 1.340), (-2.950, 1.300), (-2.660, 1.300), (-2.660, 1.800), (-2.950, 1.800), (-2.990, 1.760)], -0.018, 0.018, "steel_shade", 0.009, 2, lv=1)
    q.box((-2.820, 1.550, 0.018), (0.180, 0.300, 0.024), "safety", bevel=0.008, lv=1)
    Tool(g).tube((s * FLAP.x, 1.320, FLAP.z), (s * FLAP.x, 1.780, FLAP.z), 0.030, "cast", 8, lv=1)


def petal_dir(k):
    """Direction of petal k seen from the nozzle axis (0 = top, then right, bottom, left)."""
    a = math.radians(90 + 90 * k)
    return Vector((-math.cos(a), math.sin(a), 0))


def petal_axis(k):
    d = petal_dir(k)
    return (round(d.y, 4) + 0.0, round(-d.x, 4) + 0.0, 0.0)


def petal(g, s, k):
    """One of four thick petals: iron leaf with a steel back plate and an orange lip."""
    a0, c, h, lod = 90 + 90 * k, Vector((s * JX, JY, 0)), -JZ, g.tool.lod
    n = (6, 12, 4)[lod]
    root = h - (0.005 if lod < 2 else -0.002)
    sector(g, c, (0, 0, -1), [(0.168, root), (0.203, root), (0.203, h + 0.080), (0.176, h + 0.172), (0.150, h + 0.172), (0.170, h + 0.080)], a0 - 42, a0 + 42, "cast", n, lv=2)
    sector(g, c, (0, 0, -1), [(0.192, h + 0.018), (0.216, h + 0.022), (0.215, h + 0.080), (0.199, h + 0.130), (0.180, h + 0.126), (0.192, h + 0.080)], a0 - 30, a0 + 30, "steel_plate", n, lv=1)
    sector(g, c, (0, 0, -1), [(0.170, h + 0.142), (0.194, h + 0.140), (0.184, h + 0.177), (0.146, h + 0.1775), (0.146, h + 0.162), (0.160, h + 0.160)], a0 - 43, a0 + 43, "safety", n, lv=1)


# ------------------------------------------------------------------ stage parts
def bunker(r, g, s):
    """Stage 1: side bunker on the flank of the hopper (more hold) with its own fill gauge."""
    Block(BUNKER, s * 1.290).core(g, "cast_dark", bevel=0.012)
    b = Tool(g)

    def plate(z0, z1, y0, y1, color, lift):
        q = Tool(g, side_frame(s * 1.462, s))
        c = 0.040
        q.plate([(z0 + c, y0), (z1 - c, y0), (z1, y0 + c), (z1, y1 - c), (z1 - c, y1), (z0 + c, y1), (z0, y1 - c), (z0, y0 + c)], -0.012, lift, color, 0.012, 2, lv=2)
    plate(-2.360, -1.880, 1.236, 1.700, "steel_plate", 0.030)
    plate(-1.820, -1.340, 1.236, 1.700, "steel_plate", 0.030)
    for z in (-2.300, -1.940, -1.760, -1.400):
        for y in (1.300, 1.640):
            b.rivet((s * 1.491, y, z), (s, 0, 0), 0.022)
    for z in (-2.250, -1.450):
        b.girder([(s * 1.440, 1.140, z, 0.080, 0.050), (s * 1.490, 1.216, z, 0.080, 0.050), (s * 1.490, 1.722, z, 0.080, 0.050), (s * 1.428, 1.830, z, 0.080, 0.050), (s * 1.180, 1.830, z, 0.080, 0.050)],
                 "safety", up=X, lv=1, bevel=0.008)
    q = Tool(g, side_frame(s * 1.492, s))
    q.lamp((-1.850, 1.468, 0), (0.070, 0.330, 0.012), rot=(0, 0, 0), rim=0.022, lv=1)
    b.hose([(s * 1.200, 1.160, -1.360), (s * 1.240, 1.060, -1.420), (s * 1.120, 1.000, -1.500), (s * 0.980, 1.080, -1.500)], 0.034, "hose", 0.06, 8, lv=1)


def booster(r, g):
    """Stage 3: two fat rocket nacelles sitting on the bunkers."""
    b = Tool(g)
    for s in (-1, 1):
        c = Vector((s * BOOST_X, BOOST_Y, -1.860))
        rows = [(0.098, 0.520, "safety"), (0.116, 0.566, "safety"), (0.132, 0.566, "safety"), (0.150, 0.510, "safety"), (0.150, 0.420, "steel_plate"), (0.150, -0.275, "cast"),
                (0.118, -0.420, "cast_dark"), (0.140, -0.550, "safety"), (0.116, -0.550, "vent"), (0.090, -0.420, "vent"), (0.096, 0.400, "cast_dark")]
        shell(g, c, Z, rows if r.lod < 2 else [rows[0], rows[2], rows[4], rows[5], rows[6], rows[7], rows[9]], 24)
        b.lathe(c, (0, 0, -1), [(0.100, 0.410), (0.086, 0.470), (0.050, 0.540), (0, 0.560)], "glow_cyan", 24, lv=2)
        b.tube(c + Vector((0, 0, 0.400)), c + Vector((0, 0, 0.410)), 0.0985, "vent", 18, chamfer=0, open=1, lv=1)
        for z in (-0.250, 0.250):
            b.band(c, Z, 0.150, 0.164, z, z + 0.070, "cast", 24, lv=1)
            b.box(c + Vector((0, -0.140, z + 0.035)), (0.200, 0.120, 0.120), "cast", bevel=0.014, lv=1)
        for a in (90, -20):
            d = Vector((math.cos(math.radians(a)) * s, math.sin(math.radians(a)), 0))
            Tool(g, bone_frame(c, d, (0, 0, 1), Vector((-d.y, d.x, 0)))).plate([(0.110, -0.130), (0.140, -0.180), (0.236, -0.360), (0.236, -0.480), (0.100, -0.420)], -0.013, 0.013, "safety", 0.006, lv=1)
        f = Tool(g, bone_frame(c + Vector((s * 0.1485, 0, 0.060)), Z, Y, (s, 0, 0)))
        f.hazard((0, 0, 0), (0.190, 0.070, 0.014), 4)
        b.hose([(s * 1.000, 1.990, -1.420), (s * 1.060, 2.070, -1.460), (s * 1.140, 2.060, -1.560)], 0.030, "iron", 0.04, 8, lv=1)


def booster_wheel(g, s):
    c = Vector((s * BOOST_X, BOOST_Y, -1.860 + 0.440))
    fan(g, c, Z, 0.024, 0.093, 9, (0.036, 0.062), (46, 30), "chrome", sweep=14 * s, thick=0.18, lv=1, fine=False)
    Tool(g).lathe(c, Z, [(0.030, -0.028), (0.032, 0.012), (0.020, 0.046), (0, 0.056)], "safety", 12, lv=1)


def transfer_base(r, g):
    """Stage 2: turret ring on the hold front; the telescopic mast rises out of it."""
    b = Tool(g)
    c = MAST
    b.lathe(c, Y, [(0.236, -0.030), (0.236, 0.034), (0.206, 0.064), (0.090, 0.064), (0.090, 0.020)], "steel_shade", 20, lv=2)
    b.band(c, Y, 0.236, 0.250, -0.006, 0.026, "safety", 20, lv=1)
    for k in range(6):
        a = math.radians(30 + 60 * k)
        b.rivet(c + Vector((math.cos(a) * 0.150, 0.064, math.sin(a) * 0.150)), Y, 0.018)


def mast(r, g):
    b = Tool(g)
    b.tube(MAST + Vector((0, -0.300, 0)), MAST + Vector((0, HEAD_DY + 0.010, 0)), 0.076, "chrome", 18, open=3, lv=2)


def emitter_head(r, g):
    """Turret head on the mast: thick disc with two cheeks for the emitter trunnion."""
    b = Tool(g)
    c, t = MAST + Vector((0, HEAD_DY, 0)), MAST + Vector((0, TRUN_DY, 0))
    b.tube(c + Vector((0, -0.010, 0)), c + Vector((0, 0.034, 0)), 0.178, "cast", 16, 0.160, chamfer=0.008, lv=2)
    for s in (-1, 1):
        side = Tool(g, side_frame(s * 0.128, s))
        side.plate([(c.z - 0.110, c.y + 0.020), (c.z + 0.110, c.y + 0.020), (c.z + 0.060, t.y + 0.040), (c.z + 0.030, t.y + 0.070), (c.z - 0.030, t.y + 0.070), (c.z - 0.060, t.y + 0.040)], -0.020, 0.020, "safety", 0.008, 2, lv=2)
        b.tube(Vector((s * 0.146, t.y, t.z)), Vector((s * 0.166, t.y, t.z)), 0.038, "cast", 8, open=1, lv=1)


def emitter(r, g):
    """Beam emitter: fat barrel on the trunnion, glowing lens at the muzzle (forward over the cab at rest)."""
    b = Tool(g)
    t = MAST + Vector((0, TRUN_DY, 0))
    b.tube(t + Vector((-0.104, 0, 0)), t + Vector((0.104, 0, 0)), 0.044, "cast", 12, lv=1)
    rows = [(0.040, -0.074, "cast"), (0.070, -0.056, "steel_plate"), (0.080, 0.190, "cast"), (0.062, 0.206, "cast_dark"), (0.062, 0.340, "safety"), (0.094, 0.356, "safety"), (0.094, 0.398, "cast"),
            (0.074, 0.420, "cast_dark"), (0.060, 0.384, "cast_dark")]
    shell(g, t, Z, rows if r.lod < 2 else [rows[0], rows[1], rows[2], rows[4], rows[6], rows[8]], 20)
    b.lathe(t, Z, [(0.066, 0.376), (0.050, 0.414), (0, 0.432)], "glow_cyan", 20, lv=2)
    b.box(t + Vector((0, 0.080, 0.050)), (0.060, 0.030, 0.180), "safety", bevel=0.008, lv=1)


def emitter_coil(r, g):
    b = Tool(g)
    t = MAST + Vector((0, TRUN_DY, 0))
    b.ring(t + Vector((0, 0, 0.275)), Z, 0.068, 0.098, -0.022, 0.022, "glow_cyan", 18, 0.004, lv=1)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        b.box(t + Vector((math.cos(a) * 0.090, math.sin(a) * 0.090, 0.275)), (0.036, 0.040, 0.104), "steel_plate", (0, 0, 120 * k), 0.007, lv=1)


def receiver(r, g):
    """Stage 4: receiver dish for the excavator's beam throw (passive intake while parked)."""
    b = Tool(g)
    c = DISH
    b.lathe(c, Y, [(0.170, -0.030), (0.170, 0.040), (0.130, 0.064), (0.060, 0.064)], "cast", 16, lv=2)
    b.tube(c + Vector((0, 0.050, 0)), c + Vector((0, 0.170, 0)), 0.072, "chrome", 14, open=3, lv=2)
    shell(g, c, Y, [(0.066, 0.140, "cast"), (0.180, 0.160, "steel_plate"), (0.270, 0.214, "safety"), (0.276, 0.262, "safety"), (0.248, 0.272, "steel_shade"), (0.160, 0.214, "cast_dark"), (0.066, 0.196, "cast_dark")], 24)
    b.lathe(c + Vector((0, 0.190, 0)), Y, [(0.078, -0.012), (0.074, 0.030), (0.046, 0.054), (0, 0.062)], "glow_cyan", 14, lv=2)
    for i in range(3):
        a = math.radians(30 + 120 * i)
        d = Vector((math.sin(a), 0, math.cos(a)))
        b.girder([tuple(c + d * 0.140 + Vector((0, 0.030, 0))) + (0.040, 0.030), tuple(c + d * 0.210 + Vector((0, 0.190, 0))) + (0.036, 0.026)], "steel_shade", up=tuple(d.cross(Vector(Y))), lv=1)


def receiver_crown(r, g):
    """Three collector prongs over the dish, turning while the hauler takes cargo."""
    b = Tool(g)
    c = DISH + Vector((0, 0.250, 0))
    b.tube(c + Vector((0, -0.016, 0)), c + Vector((0, 0.080, 0)), 0.030, "cast", 10, lv=1)
    b.tube(c + Vector((0, 0.056, 0)), c + Vector((0, 0.092, 0)), 0.050, "safety", 8, lv=1)
    for k in range(3):
        a = math.radians(120 * k)
        d = Vector((math.sin(a), 0, math.cos(a)))
        b.girder([tuple(c + Vector((0, 0.074, 0)) + d * 0.030) + (0.034, 0.024), tuple(c + Vector((0, 0.086, 0)) + d * 0.140) + (0.032, 0.024), tuple(c + Vector((0, 0.040, 0)) + d * 0.190) + (0.028, 0.022)], "steel_plate", lv=1)
        b.box(c + Vector((0, 0.034, 0)) + d * 0.192, (0.040, 0.050, 0.030), "glow_cyan", (0, 120 * k, 0), 0, lv=1)


def beacon_shutter(r, g):
    """Rotating shutter around the amber beacon: the light seems to sweep."""
    c = BEACON + Vector((0, 0.050, 0))
    for a in (0, 180):
        sector(g, c, Y, [(0.060, 0.004), (0.072, 0.004), (0.072, 0.076), (0.060, 0.076)], a - 50, a + 50, "cast", 4, lv=1)
    Tool(g).ring(c + Vector((0, 0.072, 0)), Y, 0.058, 0.076, 0, 0.014, "cast", 16, 0.002, lv=1)


# ------------------------------------------------------------------ assembly
def build(r):
    body = r.part("Rumpf", pivot=(0, 1.000, 0))
    bonnet(r, body), face(r, body), cockpit(r, body), hold(r, body), spine(r, body), chassis(r, body)

    for i, c in enumerate(PODS):
        s = 1 if c.x > 0 else -1
        g = r.part(f"Gondel{i}", c, body)
        pod(r, g, c, 90 * s, PK, PH, stub=(-s,), stub_to=0.4250)
        Tool(g).box(c + Vector((s * 0.4285 * PK, 0.010, 0)), (0.024, 0.070, 0.200), "glow_amber" if c.z > 0 else "glow_red", bevel=0, lv=1)
        rotor(r, r.part(f"Schweber{i}", c, g), c, 1 if i % 2 else -1, PK, PH, 7)
        light_ring(r, r.part(f"Ring{i}", c, g), c, PK, PH)
    for i, c in enumerate(STRUTS):
        strut(r.part(f"Stuetze{i}", c, body), c, c.z > 0)

    y = r.part("Steuerhorn", YOKE, body)
    yoke(r, y)
    for s, t in ((-1, "L"), (1, "R")):
        lever(r.part("Hebel_" + t, (s * 0.700, 1.375, 0.180), body), s)
        pedal(r.part("Pedal_" + t, (s * 0.160, 0.840, 0.540), body), s)
        needle(r.part(("Zeiger", "Drehzahl")[s > 0], DIAL[s > 0] + DASH_N * 0.002, body), s)
        lamp_lid(r.part("Lid_" + t, mir(LAMP, s) + Vector((0, 0, LID_Z)), body), s)
        gill(r.part("Kieme_" + t, mir(GILL, s), body), s)
        step(r.part("Trittstufe_" + t, mir(STEP, s), body), s)
        cargo_lid(r.part("Ladeklappe_" + t, (s * LID_HINGE, 2.125, (LID_Z0 + LID_Z1) / 2), body), s)
        air_brake(r.part("Bremsklappe_" + t, mir(FLAP, s), body), s)
        for k in range(4):
            petal(r.part(f"Schubklappe_{t}{k}", Vector((s * JX, JY, JZ)) + petal_dir(k) * PETAL_R, body), s, k)
        w = r.part("Schubrad_" + t, (s * JX, JY, -2.880), body)
        fan(w, (s * JX, JY, -2.880), (0, 0, -1), 0.040, 0.146, 13, (0.034, 0.052), (44, 28), "chrome", sweep=12, thick=0.14, lv=1, fine=False)
        Tool(w).lathe((s * JX, JY, -2.880), (0, 0, -1), [(0.046, -0.016), (0.046, 0.014), (0, 0.036)], "safety", 18, lv=1)
        j = r.part("Schubkern_" + t, (s * JX, JY, -2.920), body)
        Tool(j).lathe((s * JX, JY, -2.920), (0, 0, -1), [(0, 0.044), (0.042, 0.040), (0.060, 0.026), (0.062, 0.050), (0.040, 0.130), (0.014, 0.190), (0, 0.198)],
                     "glow_cyan", 22, lv=2)
    tailgate(r.part("Heckklappe", GATE, body))
    beacon_shutter(r, r.part("Rundumleuchte", BEACON + Vector((0, 0.050, 0)), body))
    a = r.part("Antenne0", AERIAL + Vector((0, 0.040, 0)), body)
    q = Tool(a)
    q.tube(AERIAL + Vector((0, 0.030, 0)), AERIAL + Vector((0, 0.080, 0)), 0.016, "safety", 12, 0.012, lv=1)
    q.tube(AERIAL + Vector((0, 0.078, 0)), AERIAL + Vector((0, 0.700, 0)), 0.0045, "graphite_dark", 6, 0.0025, open=3, lv=1)
    q.tube(AERIAL + Vector((0, 0.690, 0)), AERIAL + Vector((0, 0.730, 0)), 0.011, "safety", 10, lv=1)

    # stage parts
    for s, t in ((-1, "L"), (1, "R")):
        bunker(r, r.part("Seitenbunker_" + t, (s * 1.250, 1.490, -1.850), body, stage=1), s)
    tb = r.part("Transferstrahl", MAST, body, stage=2)
    transfer_base(r, tb)
    m = r.part("Strahlmast", MAST, tb)
    mast(r, m)
    h = r.part("Strahlkopf", MAST + Vector((0, HEAD_DY, 0)), m)
    emitter_head(r, h)
    e = r.part("Strahler", MAST + Vector((0, TRUN_DY, 0)), h)
    emitter(r, e)
    emitter_coil(r, r.part("Strahlspule", MAST + Vector((0, TRUN_DY, 0.275)), e))
    bo = r.part("Booster", (0, BOOST_Y, -1.860), body, stage=3)
    booster(r, bo)
    for s, t in ((-1, "L"), (1, "R")):
        booster_wheel(r.part("Boosterrad_" + t, (s * BOOST_X, BOOST_Y, -1.860 + 0.440), bo), s)
    fs = r.part("Fangschale", DISH, body, stage=4)
    receiver(r, fs)
    receiver_crown(r, r.part("Fangkrone", DISH + Vector((0, 0.250, 0)), fs))

    motions(r)
    r.anchor("Sitzpunkt", (0, 1.140, -0.230), body)
    r.anchor("Augpunkt", (0, 1.850, 0), body)
    f = yoke_frame()
    for s, t in ((-1, "L"), (1, "R")):
        r.anchor("Hand_" + t, tuple(f @ Vector((s * 0.212, 0.030, -0.004))), y)
        r.anchor("Fuss_" + t, (s * 0.160, 0.900, 0.480), body)
        r.anchor("Schubpunkt_" + t, (s * JX, JY, -3.140), body)
        r.anchor("Boosterpunkt_" + t, (s * BOOST_X, BOOST_Y, -2.420), bo)
    for i, c in enumerate(PODS):
        r.anchor(f"Schwebepunkt{i}", c - Vector((0, 0.130, 0)), f"Gondel{i}")
    r.anchor("Strahlpunkt", MAST + Vector((0, TRUN_DY, 0.420)), e)
    r.anchor("Fangpunkt", DISH + Vector((0, 0.300, 0)), fs)
    r.anchor("Ladepunkt", (0, 2.100, (LID_Z0 + LID_Z1) / 2), body)
    r.anchor("Lichtpunkt", (0, LAMP.y, 3.200), body)


# Signals of the game's vehicle rig (Vehicles/VehicleRig.cs: Always, Ridden, Parked, Speed, Steer, Throttle, Brake, Boost)
ALWAYS, RIDDEN, PARKED, SPEED, STEER, THROTTLE, BRAKE, BOOST = "Always", "Ridden", "Parked", "Speed", "Steer", "Throttle", "Brake", "Boost"


def motions(r):
    """Axis, range and hint per moving part, plus the suggested rows (move, amount, signal) for Vehicles/VehicleMotions.cs."""
    m = r.motion
    for i in range(4):
        front = i < 2
        m(f"Gondel{i}", "turn", X, -14, 14, ("front" if front else "rear") + " fan pod on its inboard gimbal, + tips its front edge down: forward on throttle, back on braking",
          [("Turn", 12 if front else 9, THROTTLE), ("Turn", -12 if front else -9, BRAKE), ("Sway", 1.5, ALWAYS)])
        m(f"Schweber{i}", "spin", Y, 0, 1400, "rotor; even numbers turn the other way (mirror row). The old code turns it 60 deg/s parked, 360 deg/s ridden",
          [("Spin", 90, ALWAYS), ("Spin", 380, RIDDEN), ("Spin", 800, SPEED)])
        m(f"Ring{i}", "spin", Y, -90, 90, "light ring below the duct, slowly against the rotor", [("Spin", -25, ALWAYS), ("Spin", -50, SPEED)])
    for i in range(4):
        front = i < 2
        m(f"Stuetze{i}", "turn", X, -90 if front else 0, 0 if front else 90, "landing strut: 0 = folded under the sill, "
          + ("-90" if front else "+90") + " = sole on the ground (y 0.007 of the model)", [("Turn", -90 if front else 90, PARKED)])
    m("Trittstufe_R", "turn", Z, 0, 90, "boarding step hanging below the sill, + swings it out to horizontal while parked", [("Turn", 90, PARKED)])
    m("Trittstufe_L", "turn", Z, -90, 0, "mirror image of Trittstufe_R", [("Turn", -90, PARKED)])
    m("Steuerhorn", "turn", YOKE_AXIS, -60, 60, "yoke, turns about the tilted column (axis points at the rider): + is clockwise for him = right turn",
      [("Turn", 60, STEER)])
    m("Hebel_R", "turn", X, -10, 30, "thrust lever on the right console, + pushes it forward", [("Turn", 28, THROTTLE), ("Turn", 8, BOOST)])
    m("Hebel_L", "turn", X, -30, 10, "lift lever on the left console, - pulls it back on braking", [("Turn", -26, BRAKE)])
    m("Pedal_R", "turn", X, 0, 18, "accelerator pedal, + presses it down", [("Turn", 16, THROTTLE)])
    m("Pedal_L", "turn", X, 0, 18, "brake pedal, + presses it down", [("Turn", 16, BRAKE)])
    m("Zeiger", "turn", GAUGE_AXIS, -120, 120, "speed needle (left dial), + is clockwise for the rider; rest = straight up, so zero needs the constant row",
      [("Turn", -120, ALWAYS), ("Turn", 200, SPEED), ("Turn", 40, BOOST)])
    m("Drehzahl", "turn", GAUGE_AXIS, -120, 120, "thrust needle (right dial), idles at a third while ridden", [("Turn", -120, ALWAYS), ("Turn", 70, RIDDEN), ("Turn", 160, THROTTLE),
                                                                                                         ("Sway", 3, RIDDEN)])
    for t in "LR":
        m("Lid_" + t, "turn", X, -15, 68, "lamp lid, + closes: half shut while parked, wide open on boost", [("Turn", 40, PARKED), ("Turn", -15, BOOST)])
    m("Kieme_R", "turn", Y, -35, 0, "radiator gill on the bonnet flank, - opens outwards with speed, flutters on boost", [("Turn", -28, SPEED), ("Sway", 4, BOOST)])
    m("Kieme_L", "turn", Y, 0, 35, "mirror image of Kieme_R", [("Turn", 28, SPEED), ("Sway", 4, BOOST)])
    m("Ladeklappe_R", "turn", Z, 0, 85, "gull-wing lid of the hold, hinged on the centre spine, + opens. No signal fits today (it wants 'cargo moves'); "
      "leave it shut until there is one")
    m("Ladeklappe_L", "turn", Z, -85, 0, "mirror image of Ladeklappe_R")
    m("Heckklappe", "turn", X, -95, 0, "tailgate, - lowers it backwards into a ramp. No signal fits today (cargo signal wanted)")
    m("Bremsklappe_R", "turn", Y, -55, 0, "air brake on the rear flank, - swings its rear edge out", [("Turn", -50, BRAKE)])
    m("Bremsklappe_L", "turn", Y, 0, 55, "mirror image of Bremsklappe_R", [("Turn", 50, BRAKE)])
    for t in "LR":
        for k in range(4):
            m(f"Schubklappe_{t}{k}", "turn", petal_axis(k), 0, 24, "nozzle petal (0 = top, 1 = right, 2 = bottom, 3 = left), + opens; every petal has its own axis",
              [("Turn", 3, RIDDEN), ("Turn", 8, THROTTLE), ("Turn", 14, BOOST)])
        m("Schubrad_" + t, "spin", Z, 0, 1800, "turbine wheel in the nozzle", [("Spin", 200 if t == "R" else -200, RIDDEN), ("Spin", 1200 if t == "R" else -1200, THROTTLE)])
        m("Schubkern_" + t, "slide", Z, -0.080, 0.040, "glowing flame core: - pushes it out of the nozzle, + draws it in (dark nozzle while parked)",
          [("Slide", 0.040, PARKED), ("Slide", -0.040, THROTTLE), ("Slide", -0.040, BOOST), ("Swell", 0.25, BOOST)])
    m("Rundumleuchte", "spin", Y, 0, 360, "shutter round the amber beacon: sweeps while ridden", [("Spin", 300, RIDDEN)])
    m("Antenne0", "turn", X, -18, 18, "whip aerial, - bends it back with speed, always trembling a little", [("Turn", -14, SPEED), ("Sway", 3, ALWAYS)])
    # stage parts
    m("Strahlmast", "slide", Y, 0, 0.300, "stage 2: telescopic mast of the transfer beam, + extends it while ridden (the beam works only ridden)",
      [("Slide", 0.260, RIDDEN)])
    m("Strahlkopf", "turn", Y, -60, 60, "stage 2: emitter turret, slews slowly to and fro while ridden, leans into curves", [("Sway", 35, RIDDEN), ("Turn", 20, STEER)])
    m("Strahler", "turn", X, -40, 0, "stage 2: emitter barrel, - raises the muzzle while ridden", [("Turn", -30, RIDDEN)])
    m("Strahlspule", "spin", Z, 0, 720, "stage 2: coil rings at the muzzle", [("Spin", 360, RIDDEN)])
    m("Boosterrad_R", "spin", Z, 0, 1800, "stage 3: compressor wheel of the right booster", [("Spin", 250, RIDDEN), ("Spin", 1300, SPEED)])
    m("Boosterrad_L", "spin", Z, -1800, 0, "stage 3: compressor wheel of the left booster", [("Spin", -250, RIDDEN), ("Spin", -1300, SPEED)])
    m("Fangkrone", "spin", Y, 0, 360, "stage 4: collector prongs over the receiver dish; turn while parked (passive intake works parked)",
      [("Spin", 60, PARKED), ("Spin", 20, ALWAYS)])


# ------------------------------------------------------------------ preview and checks
OPEN = {"Gondel0": 12, "Gondel1": 12, "Gondel2": 9, "Gondel3": 9, "Zeiger": 60, "Drehzahl": 20, "Lid_L": -15, "Lid_R": -15, "Kieme_R": -30, "Kieme_L": 30,
        "Bremsklappe_R": -50, "Bremsklappe_L": 50, "Antenne0": -12, "Steuerhorn": 30, "Hebel_R": 28, "Hebel_L": -26, "Pedal_R": 16, "Pedal_L": 16,
        "Ladeklappe_R": 80, "Ladeklappe_L": -80, "Heckklappe": -90, "Strahlkopf": 30, "Strahler": -30,
        **{f"Schubklappe_{t}{k}": 24 for t in "LR" for k in range(4)}}
PARKED_POSE = {"Stuetze0": -90, "Stuetze1": -90, "Stuetze2": 90, "Stuetze3": 90, "Trittstufe_R": 90, "Trittstufe_L": -90, "Lid_L": 45, "Lid_R": 45}
POSES = {
    "offen": dict(turns=OPEN, slides={"Strahlmast": (0, 0.26, 0), "Schubkern_L": (0, 0, -0.08), "Schubkern_R": (0, 0, -0.08)}),
    "bewegt": dict(turns={**OPEN, **PARKED_POSE, "Lid_L": -15, "Lid_R": -15}, slides={"Strahlmast": (0, 0.26, 0), "Schubkern_L": (0, 0, -0.08),
                                                                                     "Schubkern_R": (0, 0, -0.08)}),
    "gegen": dict(turns={"Gondel0": -14, "Gondel1": -14, "Gondel2": -14, "Gondel3": -14, "Steuerhorn": -60, "Lid_L": 68, "Lid_R": 68, "Strahlkopf": -60,
                         "Hebel_L": -30, "Hebel_R": 30, "Kieme_R": -35, "Kieme_L": 35, "Ladeklappe_R": 85, "Ladeklappe_L": -85, "Heckklappe": -95}),
    "geparkt": dict(turns=PARKED_POSE),
}
CLEAR = [(pose, part, others) for pose in ("offen", "gegen") for part, others in (
    ("Gondel0", ("Rumpf", "Stuetze0")), ("Gondel1", ("Rumpf", "Stuetze1")), ("Gondel2", ("Rumpf", "Seitenbunker_L", "Booster")),
    ("Gondel3", ("Rumpf", "Seitenbunker_R", "Booster")), ("Schweber0", ("Gondel0", "Ring0")), ("Schweber3", ("Gondel3", "Ring3")),
    ("Ladeklappe_R", ("Rumpf", "Booster", "Transferstrahl", "Fangschale", "Ladeklappe_L")), ("Ladeklappe_L", ("Booster", "Transferstrahl", "Fangschale")),
    ("Heckklappe", ("Rumpf", "Schubklappe_L0", "Schubklappe_R0", "Fangschale")), ("Steuerhorn", ("Rumpf",)), ("Hebel_R", ("Rumpf",)),
    ("Strahlkopf", ("Rumpf", "Transferstrahl")), ("Strahler", ("Rumpf", "Transferstrahl")), ("Kieme_R", ("Gondel1",)),
    ("Bremsklappe_R", ("Booster", "Seitenbunker_R", "Gondel3")), ("Lid_R", ("Rumpf",)))] + \
    [("geparkt", "Stuetze0", ("Gondel0", "Rumpf")), ("geparkt", "Stuetze2", ("Gondel2", "Rumpf")), ("geparkt", "Trittstufe_R", ("Rumpf", "Stuetze1"))]

# seated figure of 1.8 m (right side, mirrored for the left): eyes at the game's camera
RIDER = {"hip": (0, 1.205, -0.250), "chest": (0, 1.500, -0.135), "head": (0, 1.790, -0.050), "thigh": (0.110, 1.185, -0.220), "knee": (0.170, 1.250, 0.200),
         "ankle": (0.165, 0.900, 0.440), "toe": (0.165, 0.930, 0.560), "shoulder": (0.190, 1.560, -0.110), "elbow": (0.290, 1.330, 0.080),
         "hand": (0.212, 1.413, 0.395)}
MID = (0, 1.10, -0.05)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=18, distance=8.6, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=3, distance=8.6, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=20, distance=8.6, stage=0)),
    ("oben", dict(target=MID, yaw=90, pitch=80, distance=9.0, stage=0)),
    ("cockpit", dict(eye=(1.55, 2.55, 1.35), target=(0, 1.25, -0.05), fov=40, stage=0)),
    ("ich", dict(eye=(0, 1.85, 0.0), target=(0, 1.20, 1.0), fov=70, stage=0)),
    ("ich_bewegt", dict(eye=(0, 1.85, 0.0), target=(0, 1.20, 1.0), fov=70, stage=4, pose="offen")),
    ("ausbau", dict(target=MID, yaw=142, pitch=20, distance=8.6, stage=4)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=22, distance=8.6, stage=4)),
    ("bewegt", dict(target=MID, yaw=40, pitch=16, distance=8.6, stage=4, pose="bewegt")),
    ("bewegt_vorne", dict(target=MID, yaw=215, pitch=16, distance=8.6, stage=4, pose="bewegt")),
    ("geparkt", dict(target=MID, yaw=232, pitch=8, distance=8.6, stage=0, pose="geparkt")),
    ("fahrer", dict(target=(0, 1.20, 0.2), yaw=-112, pitch=10, distance=5.0, stage=1, dummy=True)),
    ("unten", dict(target=(0, 0.60, 0), eye=(3.6, 0.10, 4.8), fov=40, stage=0)),
    ("heck", dict(target=(0, 1.10, -2.9), yaw=20, pitch=12, distance=3.6, stage=0)),
    ("nase", dict(target=(0, 0.95, 2.6), yaw=205, pitch=10, distance=3.6, stage=0)),
    ("lod1", dict(target=MID, yaw=218, pitch=18, distance=8.6, stage=4, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=18, distance=8.6, stage=4, level=2)),
)
# Numbers the game needs besides the motion table
RIG = {"groundClearance": 0.33, "strutFootY": 0.007, "petals": 4, "nozzles": 2, "needleZero": -120, "needleFull": 120, "seat": [0, 1.14, -0.23],
       "eye": [0, 1.85, 0], "yokeAxis": [round(c, 4) for c in YOKE_AXIS], "dialAxis": [round(c, 4) for c in GAUGE_AXIS],
       "stages": {"1": "Seitenbunker_L/R: hold 4000 m3", "2": "Transferstrahl: beam 250 m3/s, 25 m", "3": "Booster: hold 12000 m3, speed x2.8",
                  "4": "Fangschale: hold 30000 m3, passive intake while parked"}}
