"""f02 heavy hover hauler (HoverHauler): a cargo catamaran on four steered hover cushions.

Concept
  Silhouette  Two long booms carry everything: solid domes over the four cushions, a welded tube trellis between them. The
              slim nose, the open cab under its tube cage and the glazed ore bunker sit on cross beams between the booms, with
              daylight on both sides of the nose. Every cushion hangs in a fork like the bike's front wheel and steers. Each boom
              end is cut open over its cushion: a heavy coil-over stands in the gap between the fork and the strut tower.
  Materials   bare steel plates over cast iron blocks, dark iron tubes; orange only on domes, lids, levers, grab rails and
              boom ends; amber lamps in front, red ones behind, cyan where power flows. Brown ore behind the bunker windows.
  Family      f01_familie.py: cushion, coil-over, barrel lamp and nozzle are the bike's, 1.25 times as large.

Animations and their signals (Vehicles/VehicleRig.cs)
  Always      rotors and light rings turn slowly, aerial trembles
  Travel0-3   suspension: every fork slides up and down on its king pin and squeezes the spring in the boom above it
  Ridden      rotors spin up, nose fan runs, beacon sweeps, needles idle, forks breathe, stage 2 mast extends
  Parked      four landing legs swing down from the booms, boarding steps fold out, lamp lids droop, the receiver opens (stage 4)
  Steer       yoke turns, front forks steer into the curve, rear forks against it, search light looks into the curve
  Throttle    cushions tip forward, lever and pedal, bonnet flaps lift, turbines race, petals open
  Brake       cushions tip back, lever and pedal, air brakes swing out
  Speed       radiator shutters open, bonnet flaps rise further, needle, aerial bends
  Boost       petals wide, flame cores out, lamp lids wide open, booster caps flip up (stage 3)
  Load        ore heap rises behind the windows, gauges at the tail and on the dash climb, forks sag under the weight
  Unload      tailgate folds down, the two grates over the bunker swing up
  Load is the share of the hold, Unload is on while the hold shrinks (VehicleBay.HoldShare and HoldWatch.Emptying).
Stage parts: Seitenbunker_L/R (1), Transferstrahl (2), Booster (3), Fangschale (4).

Unity space, metres, z = driving direction, ground = y 0. Conventions: fahrzeug_kit.py. The game places the model under the
rider: the first-person eye is at (0, 1.85, 0). The posts of the cage stand beside the picture, the screen stays below it.
"""
import math

from mathutils import Vector

from f01_familie import (Tool, around, barrel_lamp, barrel_lid, coil_over, cushion, feel, front_frame, level_frame, light_ring, mir, petal, petal_axis, petal_dir, rider_joints, rotor,
                         side_frame, slab)
from fahrzeug_kit import Hull, X, Y, Z, add_faces, axis_frame, bone_frame, fan, patch, shell, trs

NAME = "HoverHauler"
CATEGORY = "Vehicles"
DESCRIPTION = ("Schwerer Schwebe-Transporter: Katamaran aus zwei Rohrtraegern auf vier lenkbaren Spulenkissen, schmale Nase, offene Kanzel im Rohrkaefig, "
               "verglaster Erzbunker mit Gitterdeckeln und Heckklappe, zwei Schubduesen. Ausbau: Seitenbunker, Transferstrahl, Booster, Fangschale. Pivot = Boden.")
SIZE = 6.3
OLD_SIZE = (3.270, 2.220, 6.227)
BUDGET = (61500, 21500, 4900)
AO_REACH = 0.34
PARTS = ("Gondel0", "Gondel1", "Gondel2", "Gondel3", "Schweber0", "Schweber1", "Schweber2", "Schweber3", "Ring0", "Ring1", "Ring2",
         "Ring3", "Steuerhorn", "Ladeklappe_L", "Ladeklappe_R", "Heckklappe", "Ladung", "Ladung_Mitte", "Seitenbunker_L", "Seitenbunker_R", "Transferstrahl",
         "Booster", "Fangschale")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Hand_L", "Hand_R", "Fuss_L", "Fuss_R", "Schwebepunkt0", "Schwebepunkt1", "Schwebepunkt2",
           "Schwebepunkt3", "Schubpunkt_L", "Schubpunkt_R", "Strahlpunkt", "Fangpunkt", "Ladepunkt", "Lichtpunkt")

# ------------------------------------------------------------------ dimensions
PODS = (Vector((-1.15, 0.47, 2.05)), Vector((1.15, 0.47, 2.05)), Vector((-1.15, 0.47, -2.02)), Vector((1.15, 0.47, -2.02)))
PK, PH = 1.25, 1.60                                     # radial and axial scale of a cushion against the bike's
AX = 0.470 * PK                                         # gimbal joints beside the centre of a cushion
BRIDGE = 0.768                                          # middle of the fork bridge
DIVE = (0.100, 0.080)                                   # travel of every cushion, in and out
SAGGED, PLAY = 0.020, 0.006                             # what the load and the idle breathing add to it
LEG = (1.195, 0.800)                                    # strut in a boom end: height of its joints, both on the steering axis
SEATS = (1.106, 0.840)                                  # height of the two spring seats
BOOM = 1.150                                            # middle of a boom
STRUTS = (Vector((-BOOM, 0.900, 1.00)), Vector((BOOM, 0.900, 1.00)), Vector((-BOOM, 0.900, -1.00)), Vector((BOOM, 0.900, -1.00)))
STRUT_LEN = 0.893                                       # pivot to the sole, deployed: sole at y 0.007
JX, JY, JZ = 0.500, 0.740, -2.955                       # nozzles: x, y, hinge plane of the petals
PETAL_R = 0.172
LAMP = Vector((0.360, 1.000, 3.070))                    # right barrel lamp, its lid turns about the same axis
LAMP_R = 0.105
YOKE = Vector((0, 1.380, 0.380))                        # hub of the yoke
YOKE_AXIS = tuple(Vector((0, 0.110, -0.220)).normalized())
COLUMN = Vector((0, 1.240, 0.660))                      # where the column leaves the dash
DASH_N = Vector((0, 0.659, -0.753)).normalized()        # dash face normal (towards the eye)
DASH_V = Vector((0, 0.753, 0.659)).normalized()         # up along the dash face
DIAL = (Vector((-0.360, 1.392, 0.533)), Vector((0.360, 1.392, 0.533)))
GAUGE_AXIS = tuple(DASH_N)
CARGO = Vector((0, 1.440, 0.576))                       # middle of the cargo display on the dash
GILL = Vector((0.712, 0.960, 1.430))                    # hinge of the right radiator shutter (front edge)
BONNET = Vector((0.200, 1.322, 2.120))                  # hinge of the right bonnet flap (front edge)
LID_HINGE = 0.035                                       # bunker grates: hinge x beside the spine
LID_Z0, LID_Z1 = -2.500, -1.420
FLAP = Vector((1.062, 1.550, -2.640))                   # hinge of the right air brake
GATE = Vector((0, 1.060, -3.110))                       # tailgate hinge
STEP = Vector((1.328, 0.946, -0.280))                   # hinge of the right boarding step (top edge)
SEARCH = Vector((0, 2.566, 0.250))                      # search light on the roof
BEACON = Vector((0.880, 2.050, -0.990))
AERIAL = Vector((-0.880, 2.050, -0.990))
MAST = Vector((0, 2.080, -1.120))                       # stage 2: foot of the emitter mast
HEAD_DY, TRUN_DY = 0.120, 0.260                         # turret head and trunnion above the mast foot
DISH = Vector((0, 2.080, -2.810))                       # stage 4: foot of the receiver
BOOST = Vector((1.240, 1.990, -1.860))
CAP = BOOST + Vector((0, 0.146, -0.580))                # hinge of the right booster cap
HOLD_X, HOLD_Z0, HOLD_Z1 = 0.960, -3.060, -0.860        # middle of the bunker's side walls, rear and front end
ORE_Z1 = -1.235                                         # wall between the ore and the machine room behind the cab (the mast of stage 2 stands in it)

# z, top, waist, bottom, half width, exponent above and below the waist
NOSE = Hull([(0.720, 1.420, 1.120, 0.770, 0.640, 4.5, 4.0), (1.020, 1.400, 1.110, 0.770, 0.560, 4.5, 4.0), (1.400, 1.372, 1.090, 0.775, 0.455, 4.5, 4.0),
             (2.100, 1.318, 1.060, 0.785, 0.450, 4.5, 4.0), (2.700, 1.246, 1.030, 0.800, 0.445, 4.5, 4.0), (2.900, 1.212, 1.020, 0.810, 0.440, 4.5, 4.0)])


def on(hull, z, a, off=0.0, s=1):
    """Local frame on a hull: u = forward, v = round the section, w = outward; s = -1: the left side."""
    m = hull.frame(z, a, off)
    if s > 0:
        return m
    f = lambda w: Vector((-w.x, w.y, w.z))
    return bone_frame(f(m.translation), f(m.col[0].to_3d()), f(m.col[1].to_3d()), f(m.col[2].to_3d()))


def bar(b, x, z, w, h, y0, y1, color, bevel=0.0, lv=2):
    """Upright box: middle (x, z), width w along x, h along z."""
    b.box((x, (y0 + y1) / 2, z), (w, y1 - y0, h), color, bevel=bevel, lv=lv)


# ================================================================== booms
def boom(r, body, s):
    """One boom: two solid ends with the domes of the forks, a tube trellis between them, a tread plate beside the cab."""
    b, x = Tool(body), s * BOOM

    def sec(z, w, y0, y1, c=0.040):
        if r.lod == 2:
            return [(x + u, y, z) for u, y in ((w, y0 + 0.012), (w, y1 - 0.012), (-w, y1 - 0.012), (-w, y0 + 0.012))]
        return [(x + u, y, z) for u, y in ((w - c, y0), (w, y0 + c), (w, y1 - c), (w - c, y1), (c - w, y1), (-w, y1 - c), (-w, y0 + c), (c - w, y0))]
    for e, top in ((1, 1.236), (-1, 1.222)):
        # the end is cut in two over the cushion; the strut tower joins both halves and leaves the spring in the open
        zc = 2.05 if e > 0 else 2.02
        cut = lambda k: [(px, py, pz - e * k * (0.235 - 0.24 * (py - 0.976))) for px, py, pz in sec(e * zc, 0.150, 0.976, top)]
        for part in ([sec(e * 1.430, 0.118, 0.974, 1.214), sec(e * 1.560, 0.150, 0.976, top), cut(1)], [cut(-1), sec(e * 2.500, 0.150, 0.976, top), sec(e * 2.720, 0.105, 0.996, 1.170)]):
            b.loft(part if e > 0 else part[::-1], "steel_plate", 0.012, 1, 30.0, lv=2)
        tower(b, Vector((x, 0, e * zc)), top - 0.012)
        rows = [(2.700, 0.112, 0.988, 1.178), (2.780, 0.104, 0.996, 1.170), (2.812, 0.074, 1.026, 1.140)]
        rows = [(2.690, 0.122, 0.970, 1.190), rows[2]] if r.lod == 2 else rows
        b.loft([sec(e * z, w, y0, y1, 0.034) for z, w, y0, y1 in (rows if e > 0 else rows[::-1])], "safety", 0.008, 1, 30.0, lv=2)
        b.box((x, 1.083, e * 2.812), (0.090, 0.034, 0.014), "glow_amber" if e > 0 else "glow_red", bevel=0, lv=1)
        # inspection lid on the outer flank
        f = Tool(body, side_frame(x + s * 0.150, s))
        zc = e * 2.425
        f.plate([(zc - 0.085, 1.030), (zc + 0.085, 1.030), (zc + 0.085, 1.160), (zc + 0.060, 1.185), (zc - 0.060, 1.185), (zc - 0.085, 1.160)], -0.010, 0.010, "steel_shade", 0.005, 1, lv=0)
        for u in (-0.062, 0.062):
            f.nut((zc + u, 1.055, 0.009), Z, 0.013)
        f.lamp((e * 1.655, 1.106, 0.000), (0.200, 0.036, 0.010), rim=0.014, lv=1)
        # dome over the strut
        c = Vector((x, 0, 2.05 if e > 0 else -2.02))
        if e > 0:
            b.lathe(c, Y, [(0, 1.216), (0.176, 1.216), (0.176, 1.262), (0.158, 1.284), (0.120, 1.284)], "cast", 24, lv=1)
            b.lathe(c, Y, [(0, 1.270 if r.lod < 2 else 1.225), (0.124, 1.270 if r.lod < 2 else 1.225), (0.124, 1.322), (0.106, 1.350), (0.060, 1.366), (0, 1.366)], "safety", 24, lv=2)
            b.nut(c + Vector((0, 1.366, 0)), Y, 0.034)
            for k in range(6):
                b.nut(around(c, 60 * k + 30, 0.141, 1.284), Y, 0.011)
        else:
            b.lathe(c, Y, [(0, 1.205), (0.140, 1.205), (0.140, 1.246), (0.130, 1.256), (0, 1.256)], "safety", 24, lv=1)
    # trellis: four chords, zigzag on both sides, rungs
    z0, z1, w, lo, hi = -1.480, 1.480, 0.078, 1.010, 1.180
    for u in (-w, w):
        for y in (lo, hi):
            b.tube((x + u, y, z0), (x + u, y, z1), 0.0240, "iron", 8, open=3, lv=2)
        n = 7
        for i in range(n):
            a, c = z0 + 0.060 + (z1 - z0 - 0.120) * i / n, z0 + 0.060 + (z1 - z0 - 0.120) * (i + 1) / n
            y0, y1 = (lo, hi) if i % 2 == (u * s > 0) else (hi, lo)
            b.tube((x + u, y0, a + 0.014), (x + u, y1, c - 0.014), 0.0135, "iron", 6, open=3, lv=1)
    for z in (-1.300, 1.300):
        for y in (lo, hi):
            b.tube((x - w, y, z), (x + w, y, z), 0.0135, "iron", 6, open=3, lv=0)
    # tread plate with ribs, orange grip edge
    b.box((x, 1.2165, -0.280), (0.230, 0.034, 0.760), "cast", bevel=0.006, lv=2)
    for i in range(7):
        b.box((x, 1.2370, -0.580 + i * 0.100), (0.170, 0.012, 0.034), "cast_dark", bevel=0, lv=0)
    # carrier of the boarding step and of the landing legs
    bar(b, x + s * 0.120, -0.280, 0.164, 0.300, 0.978, 1.047, "cast", 0.008, 1)
    for z in (-0.208, 0.208):
        bar(b, x + s * 0.178, -0.280 + z, 0.044, 0.014, 0.922, 0.990, "cast", 0, 0)
    for z in (-1.0, 1.0):
        bar(b, x, z, 0.226, 0.180, 0.945, 1.055, "cast", 0.010, 2)
        for u in (-0.078, 0.078):
            bar(b, x + u, z, 0.032, 0.130, 0.852, 0.960, "cast", 0.006, 1)
    # supply line of the front fork
    b.hose([(x - s * 0.030, 1.095, -1.440), (x - s * 0.030, 1.095, -0.500), (x + s * 0.020, 1.110, 0.500), (x + s * 0.020, 1.095, 1.450)], 0.021, "hose", 0.10, 6, lv=0)


def tower(b, c, top):
    """Strut tower in a boom end: cast deck with the hole for the damper, rubber bearing below it."""
    y, w, h = 1.142, 0.146, 0.080
    if b.lod == 2:
        b.box((c.x, (y + top - 0.008) / 2, c.z), (0.260, top - 0.008 - y, 0.440), "cast", bevel=0, lv=2)
        return
    # both tongues are narrower than the boom: they end inside its chamfered edges
    half = [(w, -0.130), (w, 0), (w, 0.130), (0.100, 0.230), (0, 0.230), (-0.100, 0.230)]
    outer = [(c.x + u, c.z + v) for u, v in half] + [(c.x - u, c.z - v) for u, v in half]
    inner = [(c.x + h * math.cos(math.radians(a)), c.z + h * math.sin(math.radians(a))) for a in range(-30, 330, 30)]
    Tool(b.p, level_frame(0)).window(outer, inner, y, top, "cast", 0, lv=1)
    b.ring(c, Y, 0.0560, 0.1260, SEATS[0] + 0.012, y + 0.004, "rubber", 22, 0.003, lv=1)


def frame(r, body):
    """Cross beams between the booms, keel, hangers of the engine."""
    b = Tool(body)
    boom(r, body, -1), boom(r, body, 1)
    for z, y, h in ((2.360, 1.086, 0.110), (0.900, 1.095, 0.130), (-0.806, 1.095, 0.110)):
        for s in (-1, 1):
            b.girder([(s * 0.300, y, z, 0.130, h), (s * 1.120, y, z, 0.110, h)], "cast", lv=2)
    for s in (-1, 1):
        # saddles: bunker on the booms
        for z in (-2.470, -1.560):
            b.box((s * 1.046, 1.245, z), (0.150, 0.092, 0.150), "cast", bevel=0.008, lv=1)
        # bracing between nose and booms
        b.tube((s * 0.420, 1.190, 1.560), (s * 1.060, 1.120, 1.720), 0.024, "iron", 8, open=3, lv=1)
    b.girder([(0, 0.735, 1.500, 0.300, 0.100), (0, 0.715, 0.900, 0.420, 0.110), (0, 0.715, -1.000, 0.420, 0.110)], "cast_dark", lv=2)


# ================================================================== nose
def nose(r, body):
    NOSE.core(body, 0.720, 2.900, 0.0, "cast_dark" if r.lod < 2 else "steel_plate", 10, 20)
    skin = NOSE.skin
    skin(body, 2.150, 2.830, 98, 158, "steel_plate", 0.028, 0.020, corner=0.070, bevel=0.010, res=0.14, lv=1)
    skin(body, 0.930, 1.560, 98, 158, "steel_plate", 0.028, 0.020, corner=0.070, bevel=0.010, res=0.14, lv=1)
    skin(body, 1.500, 2.760, -20, 14, "steel_shade", 0.024, 0.018, corner=0.060, bevel=0.009, slant=(0.090, -0.060), res=0.16, lv=1)
    b = Tool(body)
    # cooler under the bonnet flaps: glowing fins in a dark well
    b.box((0, 1.327, 1.850), (0.720, 0.052, 0.460), "vent", (5.0, 0, 0), 0, lv=1)
    for i in range(5):
        b.box((0, 1.3560 - 0.0066 * i, 1.700 + 0.075 * i), (0.640, 0.024, 0.016), "glow_cyan", (5.0, 0, 0), 0, lv=0)
    for s in (-1, 1):
        for z in (2.240, 2.740, 1.040, 1.460):
            Tool(body, on(NOSE, z, 52, 0.020, s)).rivet((0, 0, 0), Z, 0.017)
        for i in range(4):
            Tool(body, on(NOSE, 1.780 + i * 0.090, -3, 0.022, s)).box((0, 0, 0), (0.036, 0.120, 0.026), "vent", (0, 0, -14), 0, lv=0)
        Tool(body, on(NOSE, 2.440, -2, 0.020, s)).lamp((0, 0, 0), (0.280, 0.044, 0.012), rim=0.016, lv=1)
        # radiator beside the bulkhead, the shutter is a part of its own
        b.box((s * 0.580, 0.960, 1.240), (0.220, 0.250, 0.350), "cast_dark", bevel=0.012, lv=2)
        b.box((s * 0.560, 0.960, 1.240), (0.200, 0.286, 0.270), "steel_shade", bevel=0.012, lv=1)
        for i in range(4):
            b.box((s * 0.692, 0.960, 1.130 + i * 0.076), (0.014, 0.180, 0.030), "glow_cyan" if i in (1, 2) else "vent", bevel=0, lv=0)
        b.hose([(s * 0.560, 1.090, 1.170), (s * 0.560, 1.190, 1.150), (s * 0.500, 1.220, 1.080)], 0.030, n=8, lv=0)
        # mask: cheek outside the lamp, bone inside
        cheek = Tool(body, side_frame(s * 0.500, s))
        cheek.plate([(2.700, 0.812), (2.680, 1.090), (2.830, 1.200), (3.040, 1.182), (3.168, 1.096), (3.200, 0.985), (3.140, 0.830)], -0.030 if r.lod < 2 else -0.075, 0.018, "steel_plate", 0.012, 2, lv=2)
        cheek.lamp((2.900, 1.106, 0.016), (0.200, 0.030, 0.010), rot=(0, 0, -12), rim=0.013, lv=1)
        for z, y in ((2.760, 0.900), (3.060, 0.888), (2.760, 1.060)):
            cheek.nut((z, y, 0.016), Z, 0.020)
        bone = Tool(body, side_frame(s * 0.204, s))
        bone.plate([(2.920, 0.850), (2.920, 1.200), (3.040, 1.190), (3.160, 1.110), (3.196, 1.000), (3.160, 0.880), (3.080, 0.840)], -0.022, 0.022, "steel_shade", 0.010, 1, lv=2)
        barrel_lamp(b, mir(LAMP, s), 0.262, LAMP_R)
    # duct of the nose fan, brow, jaw
    b.box((0, 0.998, 2.900), (0.400, 0.338, 0.090), "cast_dark", bevel=0, lv=2)
    b.ring((0, 1.000, 2.930), Z, 0.146, 0.184, 0, 0.130, "steel_shade", 26, 0.005, lv=1)
    b.lathe((0, 1.000, 2.930), Z, [(0.156, 0.024), (0, 0.024)], "vent", 26, lv=1)
    b.box((0, 1.180, 3.030), (0.376, 0.048, 0.190), "steel_plate", (10, 0, 0), 0.008, lv=1)
    b.box((0, 1.170, 3.126), (0.280, 0.022, 0.020), "glow_cyan", (10, 0, 0), 0, lv=1)
    jaw = [(0.490, 0.822, 2.840, 0.070, 0.090), (0.420, 0.812, 3.080, 0.070, 0.090), (0.240, 0.806, 3.176, 0.070, 0.090)]
    b.girder([(-x, y, z, w, h) for x, y, z, w, h in jaw] + jaw[::-1], "safety", lv=2, bevel=0.008)
    for x in (-0.160, 0, 0.160):
        b.nut((x, 0.806, 3.211), Z, 0.020)
    for s in (-1, 1):                                   # towing eyes
        b.ring((s * 0.330, 0.760, 3.060), X, 0.024, 0.046, -0.014, 0.014, "cast", 14, 0, lv=0)


# ================================================================== cab
def dial_frame(s):
    return bone_frame(DIAL[0 if s < 0 else 1] + DASH_N * 0.002, X, DASH_V, DASH_N)


def cab(r, body):
    """Open tub with a boarding gap in each wall, dash, low screen, seat with room for the backpack, tube cage with a roof."""
    b = Tool(body)
    b.box((0, 0.785, -0.030), (1.540, 0.064, 1.496), "cast", bevel=0.010, lv=2)
    for i in range(6):
        b.box((0, 0.820, -0.620 + i * 0.170), (1.100, 0.018, 0.060), "cast_dark", bevel=0, lv=0)
    for s in (-1, 1):
        w = Tool(body, side_frame(s * 0.790, s))
        # a loft instead of a plate: the kit's cull of buried faces misjudges plates with a concave outline
        b.loft([[(s * x, y, z) for x, y in ((0.758, 0.745), (0.814, 0.745), (0.814, top), (0.758, top))] for z, top in ((-0.790, 1.240), (-0.620, 1.240), (-0.510, 1.010), (-0.050, 1.010), (0.060, 1.240), (0.740, 1.240))],
               "cast_dark", 0, lv=2)
        w.plate([(0.100, 0.800), (0.690, 0.800), (0.690, 1.196), (0.106, 1.196), (0.010, 0.990), (0.010, 0.900)], 0.010, 0.040, "steel_plate", 0.008, 2, lv=1)
        w.plate([(-0.750, 0.800), (-0.560, 0.800), (-0.560, 0.990), (-0.650, 1.196), (-0.750, 1.196)], 0.010, 0.040, "steel_plate", 0.008, 2, lv=1)
        w.plate([(-0.500, 0.800), (-0.050, 0.800), (-0.050, 0.950), (-0.500, 0.950)], 0.010, 0.036, "steel_shade", 0.006, 1, lv=0)
        w.lamp((0.400, 1.120, 0.036), (0.300, 0.036, 0.010), rim=0.014, lv=1)
        for z, y in ((0.160, 0.850), (0.640, 0.850), (0.640, 1.150), (-0.700, 0.850), (-0.700, 1.150)):
            w.rivet((z, y, 0.039), Z, 0.017)
        # orange grip along the boarding gap
        b.pipe([(s * 0.788, 1.222, 0.160), (s * 0.788, 1.276, 0.150), (s * 0.788, 1.276, 0.036), (s * 0.788, 1.046, -0.074), (s * 0.788, 1.046, -0.486), (s * 0.788, 1.180, -0.550), (s * 0.788, 1.180, -0.650)], 0.0180, "safety", 0.06, 8, lv=1, steps=3)
        # lever consoles
        b.box((s * 0.700, 1.290, 0.200), (0.150, 0.116, 0.330), "cast", bevel=0.012, lv=1)
        b.box((s * 0.700, 1.346, 0.190), (0.050, 0.012, 0.220), "vent", bevel=0, lv=0)
        for i in range(3):
            b.tube((s * 0.750, 1.344, 0.080 + i * 0.044), (s * 0.750, 1.360, 0.080 + i * 0.044), 0.013, ("glow_cyan", "glow_red", "glow_amber")[i], 8, open=1, lv=0)
        # carriers of the pedals
        b.box((s * 0.160, 0.826, 0.545), (0.170, 0.036, 0.060), "cast", bevel=0, lv=0)
    dash(r, body)
    seat(r, body)
    cage(r, body)


def dash(r, body):
    """Dash with two round dials and the cargo display, cowl and curved low screen in front of it."""
    b = Tool(body)
    side = [(0.4256, 1.270), (0.600, 1.470), (0.660, 1.500), (0.780, 1.470), (0.780, 1.060), (0.560, 1.060), (0.460, 1.180)]
    Tool(body, side_frame(0)).plate(side, -0.640, 0.640, "cast", 0.014, 2, lv=2)
    for s in (-1, 1):
        Tool(body, side_frame(s * 0.640, s)).plate([(0.404, 1.260), (0.592, 1.488), (0.660, 1.522), (0.800, 1.488), (0.800, 1.044), (0.550, 1.044), (0.430, 1.172)], -0.020, 0.016, "steel_shade", 0.008, 1, lv=1)
        g = Tool(body, dial_frame(s))
        g.lathe((0, 0, 0), Z, [(0, -0.020), (0.100, -0.020), (0.100, 0.022), (0.092, 0.032), (0.078, 0.032), (0.076, 0.006)], "cast_dark", 26, lv=1)
        g.torus((0, 0, 0.031), Z, 0.0850, 0.0065, "safety", 26, 4, lv=0)
        g.lathe((0, 0, 0), Z, [(0.0790, 0.0100), (0, 0.0100)], "dial", 26, lv=1)
        for k in range(9):
            a = math.radians(210 - 30 * k)
            g.sub(trs((math.cos(a) * 0.060, math.sin(a) * 0.060, 0.0105), (0, 0, 210 - 30 * k))).box((0, 0, 0), (0.017, 0.006, 0.005), "glow_red" if k > 6 else "glow_cyan", bevel=0, lv=0)
        g.lamp((s * 0.180, 0, -0.003), (0.050, 0.110, 0.008), "glow_mint" if s < 0 else "glow_cyan", rim=0.012, lv=1)
        g.lamp((-s * 0.150, -0.004, -0.003), (0.030, 0.090, 0.008), "glow_amber", rim=0.010, lv=0)
        for i in range(4):                              # switches below the dials
            g.tube((-0.060 + i * 0.040, -0.122, -0.010), (-0.060 + i * 0.040, -0.122, 0.014), 0.010, ("glow_cyan", "steel_plate", "steel_plate", "glow_red")[i], 8, open=1, lv=0)
    # cargo display: a frame with a scale, its slider is the part Ladeanzeige
    sc = Tool(body, bone_frame(CARGO, X, DASH_V, DASH_N))
    sc.box((0, 0, 0), (0.200, 0.120, 0.030), "cast_dark", bevel=0, lv=1)
    sc.box((-0.026, 0, 0.014), (0.100, 0.096, 0.006), "vent", bevel=0, lv=0)
    for i in range(5):
        sc.box((0.062, -0.040 + 0.020 * i, 0.015), (0.044 - 0.006 * (i % 2), 0.007, 0.006), "glow_amber" if i == 4 else "glow_cyan", bevel=0, lv=0)
    b.tube(COLUMN, YOKE - Vector(YOKE_AXIS) * 0.066, 0.050, "cast_dark", 14, 0.042, open=1, lv=2)
    # cowl over the bulkhead
    def cowl(u, v):
        t = 2 * u - 1
        z = 0.200 * v * (1 - 0.42 * t * t)
        return Vector((t * 0.605, 1.484 - 0.30 * z - 1.35 * z * z - 0.190 * t ** 4 * (0.30 + v), 0.788 + z)), Vector((1.25 * t ** 3 * (0.30 + v), 1, 0.30 + 2.7 * z))
    patch(body, cowl, 12, 4, 0.028, "steel_plate", lv=1)

    # screen: one curved pane in a steel shoe, orange upper edge below the line of sight
    def pane(u, v):
        t = 2 * u - 1
        return Vector((t * (0.620 - 0.040 * v), 1.480 + 0.160 * v - 0.026 * t ** 4, 0.850 - 0.200 * t * t - 0.090 * v)), Vector((0.62 * t, 0.42, 1))
    patch(body, pane, 12, 2, 0.012, "visor")
    patch(body, lambda u, v: pane(-0.006 + 1.012 * u, -0.24 + 0.36 * v), 12, 1, 0.036, "steel_shade", lv=1)
    patch(body, lambda u, v: pane(-0.006 + 1.012 * u, 0.95 + 0.10 * v), 12, 1, 0.026, "safety", lv=1)
    for s in (-1, 1):
        # mirrors on bent stalks
        b.pipe([(s * 0.790, 1.235, 0.560), (s * 0.880, 1.420, 0.600), (s * 1.010, 1.560, 0.600)], 0.0150, "iron", 0.06, 6, lv=1)
        m = Tool(body, axis_frame(Vector((s * 1.070, 1.600, 0.596)), Vector((-s * 0.20, 0.10, -1))))
        shape = [(-0.110, -0.050), (-0.070, -0.086), (0.080, -0.080), (0.110, -0.030), (0.100, 0.050), (0.060, 0.082), (-0.070, 0.076), (-0.112, 0.040)]
        shape = [(-x * s, y) for x, y in shape]
        m.plate(shape, -0.044, 0.010, "steel_shade", 0.012, 2, lv=1)
        m.plate([(x * 0.84, y * 0.82) for x, y in shape], 0.004, 0.0150, "chrome", 0, lv=0)


def seat(r, body):
    """Suspension seat: thick cushion, lumbar pad and a hoop that leaves room for the backpack."""
    b = Tool(body)
    b.box((0, 0.830, -0.250), (0.420, 0.050, 0.420), "cast", bevel=0.008, lv=1)
    b.lathe((0, 0, -0.250), Y, [(0.150, 0.850), (0.100, 0.880), (0.100, 0.905), (0.128, 0.920), (0.100, 0.935), (0.100, 0.960), (0.150, 0.990)], "rubber", 18, lv=1)
    if r.lod == 2:
        b.box((0, 0.905, -0.250), (0.240, 0.200, 0.240), "cast_dark", bevel=0, lv=2)
    b.box((0, 1.005, -0.240), (0.560, 0.044, 0.520), "cast", bevel=0.012, lv=2)
    rolls, rows = (4, 2, 1)[r.lod], []
    for i in range(rolls * 3 + 1) if r.lod < 2 else (0, 1, 3):
        z = -0.490 + 0.480 * i / (rolls * 3)
        dent = 0.014 if i % 3 == 0 and r.lod < 2 else 0.0
        top = 1.132 - max(0.0, 0.27 * (z + 0.230)) - dent
        half = [(0.235, 1.012), (0.262 - dent * 0.6, 1.028), (0.255 - dent * 0.6, top - 0.022), (0.215, top)]
        rows.append([(x, y, z) for x, y in half] + [(-x, y, z) for x, y in reversed(half)])
    b.loft(rows, "leather", 0, lv=2)
    q = Tool(body, trs((0, 1.120, -0.500), (-6, 0, 0)))
    q.box((0, 0.110, -0.004), (0.440, 0.200, 0.070), "leather", bevel=0.024, seg=2, lv=2)
    q.box((0, 0.100, -0.056), (0.500, 0.240, 0.050), "cast", bevel=0.012, lv=1)
    hoop = [(0.300, 0.030, -0.060), (0.335, 0.360, -0.070), (0.315, 0.760, -0.110), (0.200, 0.860, -0.130)]
    q.pipe([mir(p, -1) for p in hoop] + hoop[::-1], 0.024, "iron", 0.08, 8, lv=1)
    q.box((0, 0.860, -0.110), (0.300, 0.110, 0.070), "leather_dark", bevel=0.022, seg=2, lv=1)
    for s in (-1, 1):
        q.box((s * 0.264, 0.056, -0.060), (0.080, 0.036, 0.030), "cast", bevel=0, lv=1)
        b.box((s * 0.310, 1.080, -0.300), (0.040, 0.050, 0.260), "safety", bevel=0.010, lv=1)       # side bolsters
        b.box((s * 0.290, 1.030, -0.300), (0.060, 0.040, 0.080), "cast", bevel=0, lv=1)


def cage(r, body):
    """Tube cage with a curved roof, rear net bars and light bars; the posts stand outside the first-person picture."""
    b = Tool(body)
    for s in (-1, 1):
        b.pipe([(s * 0.787, 1.244, 0.360), (s * 0.760, 2.130, 0.330), (s * 0.660, 2.425, 0.250), (s * 0.660, 2.425, -0.500), (s * 0.740, 2.160, -0.690), (s * 0.785, 1.244, -0.700)], 0.0290, "iron", 0.12, 9, lv=2)
        b.pipe([(s * 0.773, 1.740, 0.343), (s * 0.750, 2.060, 0.070), (s * 0.660, 2.425, -0.180)], 0.0160, "iron", 0.08, 6, lv=1)
        for z, y in ((0.360, 1.262), (-0.700, 1.262)):
            b.tube((s * 0.7885, y - 0.035, z), (s * 0.7870, y + 0.030, z), 0.046, "cast", 12, lv=1)
        # grab handle on the front post
        b.pipe([(s * 0.786, 1.420, 0.352), (s * 0.850, 1.450, 0.350), (s * 0.842, 1.700, 0.342), (s * 0.774, 1.730, 0.342)], 0.0130, "safety", 0.03, 6, lv=0)
    for z in (0.150, -0.420):
        b.tube((-0.660, 2.425, z), (0.660, 2.425, z), 0.0220, "iron", 8, open=3, lv=1)
        for x in (-0.640, -0.220, 0.220, 0.640):
            b.box((x, 2.470 if abs(x) < 0.5 else 2.455, z), (0.050, 0.070, 0.056), "cast", bevel=0, lv=1 if abs(x) > 0.5 else 0)
    for y, x in ((1.500, 0.766), (1.900, 0.750)):
        b.tube((-x, y, -0.700), (x, y, -0.700), 0.0160, "iron", 6, open=3, lv=1)

    def roof(u, v):
        x, z = (u - 0.5) * 1.440, -0.570 + 0.940 * v
        t = 2 * u - 1
        return Vector((x, 2.532 - 0.060 * t ** 4 - 0.010 * (2 * v - 1) ** 2, z)), Vector((0.33 * t ** 3, 1, 0.04 * (2 * v - 1)))
    patch(body, roof, 10, 4, 0.034, "steel_plate")
    patch(body, lambda u, v: roof(0.02 + 0.96 * u, 0.955 + 0.075 * v), 10, 1, 0.050, "safety", lv=1)
    for s in (-1, 1):
        # stiffening ribs, lamps under the front edge
        patch(body, lambda u, v, s=s: tuple(q + Vector((0, 0.022, 0)) if i == 0 else q for i, q in enumerate(roof(0.5 + s * (0.215 + 0.030 * u), 0.10 + 0.72 * v))), 1, 4, 0.030, "steel_shade", lv=0)
        Tool(body, trs((s * 0.390, 2.474, 0.372), (0, 0, 0))).lamp((0, 0, 0), (0.300, 0.036, 0.016), "glow_amber", rim=0.012, lv=1)
    b.lathe((0, 0, SEARCH.z), Y, [(0, 2.530), (0.090, 2.530), (0.090, 2.553), (0, 2.553)], "cast", 20, lv=1)


# ================================================================== bunker
def hold(r, body):
    """Glazed ore bunker: thick side walls with two windows each, hopper floor, decks in front and behind, spine for the grates."""
    b = Tool(body)
    panes = ((-2.560, -1.980), (-1.800, -1.320))
    for s in (-1, 1):
        w = Tool(body, side_frame(s * HOLD_X, s))
        for (z0, z1), (a, c) in zip(panes, ((HOLD_Z0, -1.890), (-1.890, -1.210))):
            if r.lod < 2:
                k = 0.060
                w.window([(a, 1.280), (c, 1.280), (c, 1.281), (c, 2.039), (c, 2.040), (a, 2.040), (a, 2.039), (a, 1.281)],
                         [(z0 + k, 1.470), (z1 - k, 1.470), (z1, 1.470 + k), (z1, 1.850 - k), (z1 - k, 1.850), (z0 + k, 1.850), (z0, 1.850 - k), (z0, 1.470 + k)], -0.060, 0.060, "steel_plate", 0, lv=1)
                w.plate([(z0 - 0.020, 1.450), (z1 + 0.020, 1.450), (z1 + 0.020, 1.870), (z0 - 0.020, 1.870)], -0.006, 0.006, "visor", 0, lv=1)
                for i in range(2):
                    w.tube((z0 - 0.010, 1.596 + i * 0.128, 0.034), (z1 + 0.010, 1.596 + i * 0.128, 0.034), 0.0150, "iron", 6, open=3, lv=1)
            else:
                w.plate([(a, 1.280), (c, 1.280), (c, 2.040), (a, 2.040)], -0.060, 0.060, "steel_plate", 0, lv=2)
                w.plate([(z0, 1.470), (z1, 1.470), (z1, 1.850), (z0, 1.850)], 0.040, 0.066, "visor", 0, lv=2)
        # machine room behind the cab: louvred door
        w.plate([(-1.210, 1.280), (HOLD_Z1, 1.280), (HOLD_Z1, 2.040), (-1.210, 2.040)], -0.060, 0.050, "cast", 0, lv=2)
        w.plate([(-1.130, 1.330), (-0.900, 1.330), (-0.900, 1.990), (-1.130, 1.990)], 0.040, 0.064, "steel_shade", 0.008, 1, lv=1)
        for i in range(6):
            w.box((-1.015, 1.440 + i * 0.066, 0.066), (0.160, 0.040, 0.012), "vent", bevel=0, lv=0)
        w.lamp((-1.015, 1.900, 0.062), (0.130, 0.036, 0.010), rim=0.012, lv=1)
        # posts, belts, top rail
        for z, h in ((-1.890, 0.100), (-1.200, 0.090)):
            w.plate([(z - h / 2, 1.300), (z + h / 2, 1.300), (z + h / 2, 2.020), (z - h / 2, 2.020)], 0.040, 0.084, "cast", 0.008, 1, lv=1)
        w.plate([(-2.990, 1.310), (-2.620, 1.310), (-2.620, 2.010), (-2.990, 2.010)], 0.040, 0.072, "steel_shade", 0.008, 1, lv=1)
        w.box(((HOLD_Z0 + HOLD_Z1) / 2, 2.056, 0), (HOLD_Z1 - HOLD_Z0 - 0.060, 0.044, 0.140), "safety", bevel=0.010, lv=2)
        for z in (-1.890, -1.200):
            for y in (1.360, 1.940):
                w.nut((z, y, 0.083), Z, 0.0140)
        for z0, z1 in panes:
            for u in (0.10, 0.90):
                w.rivet((z0 + (z1 - z0) * u, 1.380, 0.060), Z, 0.016)
                w.rivet((z0 + (z1 - z0) * u, 1.940, 0.060), Z, 0.016)
        # lower wall down to the floor, drawn in between the booms
        b.loft([[(s * x, y, z) for x, y in ((0.885, 1.310), (0.885, 1.034), (0.905, 1.034), (0.945, 1.080), (0.945, 1.240), (0.990, 1.296))] for z in (HOLD_Z0 + 0.004, HOLD_Z1 - 0.010)], "cast_dark", 0, lv=2)
        for z in (-2.560, -1.300):
            b.box((s * 0.935, 1.130, z), (0.050, 0.190, 0.070), "steel_shade", bevel=0, lv=1)
        for i in range(5):
            b.box((s * 0.946, 1.160, -2.440 + i * 0.250), (0.016, 0.110, 0.120), "cast", bevel=0, lv=0)
        # rear post: tail light, scale of the cargo gauge
        p = Tool(body, bone_frame((s * HOLD_X, 0, HOLD_Z0), (-1, 0, 0), Y, (0, 0, -1)))
        p.box((0, 1.640, 0.010), (0.100, 0.660, 0.050), "cast", bevel=0.008, lv=1)
        p.lamp((0, 1.372, 0.032), (0.060, 0.070, 0.012), "glow_red", rim=0.012, lv=1)
        p.box((0, 1.700, 0.034), (0.026, 0.500, 0.008), "vent", bevel=0, lv=0)
        for i in range(5):
            p.box((-0.032, 1.480 + i * 0.110, 0.035), (0.016, 0.012, 0.010), "glow_amber" if i == 4 else "glow_cyan", bevel=0, lv=0)
    b.box((0, 1.040, (HOLD_Z0 + HOLD_Z1) / 2 + 0.030), (1.784, 0.036, HOLD_Z1 - HOLD_Z0 - 0.110), "cast_dark", bevel=0, lv=2)
    b.box((0, 1.660, -0.900), (1.810, 0.770, 0.076), "cast", bevel=0, lv=2)                                           # front wall
    b.box((0, 1.540, ORE_Z1), (1.810, 0.960, 0.040), "cast_dark", bevel=0, lv=1)
    b.box((0, 1.560, -0.858), (0.560, 0.420, 0.028), "steel_plate", bevel=0.010, lv=1)
    for i in range(4):
        b.box((0, 1.440 + i * 0.080, -0.842), (0.420, 0.040, 0.014), "vent", bevel=0, lv=0)
    b.box((0, 1.910, -0.852), (1.240, 0.130, 0.034), "steel_shade", bevel=0.010, lv=1)
    Tool(body, front_frame(-0.835)).lamp((0, 1.910, 0), (0.560, 0.040, 0.010), "glow_amber", rim=0.014, lv=1)
    for s in (-1, 1):
        # pressure bottles of the cushion hydraulics, line down to the frame
        c = Vector((s * 0.520, 0, -0.796))
        b.lathe(c, Y, [(0, 1.400), (0.044, 1.404), (0.058, 1.440), (0.058, 1.730), (0.040, 1.776), (0.022, 1.784), (0.022, 1.812), (0, 1.812)], "steel_plate", 14, lv=1)
        for y in (1.480, 1.670):
            b.band(c, Y, 0.058, 0.066, y - 0.016, y + 0.016, "safety", 14, lv=0)
            b.box(c + Vector((0, y, -0.052)), (0.040, 0.026, 0.040), "cast", bevel=0, lv=0)
        b.hose([c + Vector((0, 1.404, 0)), c + Vector((0, 1.330, 0)), c + Vector((s * 0.120, 1.250, -0.010)), c + Vector((s * 0.120, 1.130, -0.010))], 0.016, "hose", 0.05, 6, lv=0)
        b.box((s * 0.760, 1.620, -0.856), (0.180, 0.420, 0.024), "steel_plate", bevel=0.008, lv=1)
        for y in (1.450, 1.790):
            b.rivet((s * 0.760, y, -0.845), Z, 0.016)
    b.box((0, 1.165, -0.890), (1.790, 0.280, 0.050), "cast_dark", bevel=0, lv=2)
    b.box((0, 1.036, -3.011), (1.800, 0.060, 0.080), "cast", bevel=0, lv=1)                                            # sill of the gate
    for z in (-2.560, -1.300):
        b.box((0, 1.012, z), (1.830, 0.044, 0.070), "steel_shade", bevel=0, lv=1)
    b.box((0, 1.200, (HOLD_Z0 + ORE_Z1) / 2 + 0.030), (1.728, 0.282, ORE_Z1 - HOLD_Z0 - 0.180), "rubble_dark", bevel=0, lv=2)     # what never leaves the hopper
    for z0, z1 in ((HOLD_Z0 - 0.018, LID_Z0 - 0.022), (LID_Z1 + 0.022, HOLD_Z1 - 0.004)):
        b.box((0, 2.034, (z0 + z1) / 2), (1.790, 0.050, z1 - z0), "steel_plate", bevel=0, lv=2)
    for s in (-1, 1):
        for z in (-0.900, -1.360):
            b.rivet((s * 0.830, 2.058, z), Y, 0.018)
        b.box((s * 0.440, 2.060, -2.700), (0.200, 0.022, 0.110), "cast_dark", bevel=0, lv=0)
        for i in range(4):                              # tread on the front deck
            b.box((s * 0.560, 2.061, -1.010 - i * 0.080), (0.460, 0.012, 0.034), "cast_dark", bevel=0, lv=0)
        b.pipe([(s * 0.480, 2.050, -0.915), (s * 0.480, 2.120, -0.915), (s * 0.660, 2.120, -0.915), (s * 0.660, 2.050, -0.915)], 0.0140, "safety", 0.03, 6, lv=0)
    # spine with the hinge blocks
    b.box((0, 2.060, (LID_Z0 + LID_Z1) / 2), (0.110, 0.074, LID_Z1 - LID_Z0 + 0.080), "cast", bevel=0.010, lv=1)
    # beacon
    b.lathe(BEACON, Y, [(0, -0.030), (0.090, -0.030), (0.090, 0.030), (0.078, 0.040), (0, 0.040)], "cast", 18, lv=1)
    b.lathe(BEACON, Y, [(0.052, 0.030), (0.052, 0.110), (0.036, 0.132), (0, 0.138)], "glow_amber", 16, lv=1)
    b.lathe(AERIAL, Y, [(0, -0.030), (0.050, -0.030), (0.050, 0.026), (0.036, 0.040), (0, 0.040)], "cast", 14, lv=1)


HEAP = 0.520                                            # the ore climbs this far when the bunker is full


def ore(r, g):
    """The load: a heap that fills the bunker from wall to wall; empty = a rest of rubble on the hopper floor."""
    lod = r.lod
    nx, nz = ((10, 14), (6, 8), (2, 3))[lod]
    x0, z0, z1 = 0.874, -2.960, -1.280
    height = lambda i, j: 0.0 if i in (0, nx) or j in (0, nz) else 0.030 + 0.034 * math.sin(i * 2.3 + j * 1.7) * math.cos(j * 2.9 - i) + 0.052 * math.sin(math.pi * i / nx) * math.sin(math.pi * j / nz)
    verts, faces, colors = [], [], []
    for j in range(nz + 1):
        for i in range(nx + 1):
            jig = 0.0 if i in (0, nx) or j in (0, nz) else 1.0
            verts.append((-x0 + 2 * x0 * i / nx + jig * 0.030 * math.sin(j * 4.1 + i), 1.352 + height(i, j), z0 + (z1 - z0) * j / nz + jig * 0.030 * math.cos(i * 3.7 + j)))
    w = nx + 1
    for j in range(nz):
        for i in range(nx):
            a, b, c, d = j * w + i, j * w + i + 1, (j + 1) * w + i + 1, (j + 1) * w + i
            dark = (i * 7 + j * 5) % 3 == 0
            faces += [(a, d, c), (a, c, b)]
            colors += ["rubble_dark" if dark else "rubble", "rubble"]
    # flanks go straight down: the layer below (Ladung_Mitte) closes the gap when the heap has risen
    rim = [i for i in range(w)] + [j * w + nx for j in range(1, nz + 1)] + [nz * w + i for i in reversed(range(nx))] + [j * w for j in reversed(range(1, nz))]
    cur = rim
    for y, k, kz in ((1.070, 1.0, 1.0),):
        base = len(verts)
        for i in rim:
            p = verts[i]
            verts.append((p[0] * k, y, (p[2] + 2.12) * kz - 2.12))
        new = list(range(base, base + len(rim)))
        n = len(rim)
        faces += [(cur[q], cur[(q + 1) % n], new[(q + 1) % n], new[q]) for q in range(n)]
        colors += ["rubble_dark"] * n
        cur = new
    faces.append(tuple(reversed(cur)))
    colors.append("rubble_dark")
    add_faces(g, verts, faces, colors)
    if lod == 0:                                        # single lumps on top
        b = Tool(g)
        for x, z, q, a in ((-0.52, -2.26, 0.11, 24), (0.32, -2.05, 0.13, 50), (-0.28, -1.76, 0.10, 75), (0.56, -1.66, 0.12, 16), (0.24, -2.36, 0.09, 40), (-0.62, -1.56, 0.10, 65), (0.62, -2.34, 0.09, 30)):
            b.box((x, 1.436, z), (q, q * 0.8, q * 1.1), "rubble" if a > 35 else "rubble_dark", (a, a * 2, 18), 0, lv=0)
        for x, y, q, a in ((-0.66, 1.250, 0.12, 25), (-0.30, 1.170, 0.10, 55), (0.02, 1.270, 0.13, 70), (0.38, 1.180, 0.11, 35), (0.70, 1.260, 0.12, 62)):
            b.box((x, y, -2.945), (q * 1.4, q, 0.070), "rubble" if a > 30 else "rubble_dark", (12, 18, a), 0, lv=0)          # rough face behind the tailgate


# ================================================================== engine
def drive(r, body):
    """Reactor block under the bunker with two jet barrels."""
    b = Tool(body)
    b.box((0, 0.800, -1.560), (0.520, 0.330, 1.180), "cast", bevel=0.022, seg=2, lv=2)
    for z in (-1.960, -1.160):
        b.box((0, 0.995, z), (0.380, 0.090, 0.110), "cast_dark", bevel=0, lv=1)
    b.box((0, 0.625, -1.560), (0.400, 0.070, 1.040), "cast_dark", bevel=0.012, lv=1)
    for s in (-1, 1):
        for i in range(7):                              # cooling ribs
            b.box((s * 0.264, 0.810, -2.040 + i * 0.066), (0.030, 0.250, 0.024), "steel_shade", bevel=0, lv=0)
        b.lathe((0, 0.800, -1.220), (s, 0, 0), [(0.128, 0.250), (0.128, 0.282), (0.112, 0.294), (0.092, 0.294), (0.088, 0.272)], "steel_plate", 24, lv=1)
        b.lathe((0, 0.800, -1.220), (s, 0, 0), [(0.094, 0.2750), (0, 0.2750)], "glow_cyan", 24, lv=1)
        for k in range(3):
            a = math.radians(60 * k)
            d = Vector((0, math.sin(a), math.cos(a)))
            c = Vector((s * 0.284, 0.800, -1.220))
            b.girder([tuple(c - d * 0.100) + (0.014, 0.014), tuple(c + d * 0.100) + (0.014, 0.014)], "cast_dark", up=X, lv=0)
        c = Vector((s * JX, JY, 0))
        rows = [(0.120, 2.270, "cast"), (0.176, 2.310, "cast"), (0.176, 2.380, "cast"), (0.192, 2.396, "steel_plate"), (0.192, 2.640, "cast"), (0.206, 2.656, "cast"), (0.206, 2.880, "cast_dark"), (0.196, 2.930, "cast_dark"),
                (0.164, 2.930, "vent"), (0.160, 2.800, "vent")]
        shell(body, c, (0, 0, -1), [rows, [rows[i] for i in (0, 1, 3, 4, 6, 8, 9)], [rows[i] for i in (0, 1, 6, 8)]][r.lod], 28)
        b.lathe(c, Z, ([(0, -2.290)] if r.lod == 2 else []) + [(0.130, -2.290), (0.096, -2.240), (0, -2.226)], "cast_dark", 20, lv=2)
        b.lathe(c, (0, 0, -1), [(0.176, 2.830), (0, 2.830)], "vent", 24, lv=2)
        b.pipe([(s * 0.480, 0.760, -2.330), (s * 0.420, 0.780, -2.225), (s * 0.200, 0.800, -2.060)], 0.062, "chrome", 0.08, 10, lv=2, steps=2)
        for z in (-2.470, -2.780):
            b.box((s * JX, 0.978, z), (0.150, 0.126, 0.090), "cast", bevel=0.008, lv=1)
        for k in range(8 if r.lod == 0 else 0):
            a = math.radians(22.5 + 45 * k)
            d = Vector((math.cos(a), math.sin(a), 0))
            Tool(body, bone_frame(c + d * 0.1905 + Vector((0, 0, -2.520)), Vector((-d.y, d.x, 0)), Z, d)).box((0, 0, 0), (0.038, 0.150, 0.016), "vent", bevel=0, lv=0)
            b.nut(c + d * 0.2045 + Vector((0, 0, -2.770)), d, 0.013)
        b.torus(c + Vector((0, 0, -2.348)), Z, 0.182, 0.013, "safety", 28, 4, lv=0)
        # hoses from the block to the rear forks
        b.hose([(s * 0.200, 0.900, -1.780), (s * 0.420, 0.880, -1.700), (s * 0.780, 0.940, -1.640), (s * 1.060, 1.080, -1.600)], 0.024, n=7, lv=0)


# ================================================================== running gear
def carrier(r, g, c):
    """Fork over a cushion: foot of the strut on the steering axis, bridge, two legs with the gimbal joints."""
    b = Tool(g)
    b.lathe((c.x, 0, c.z), Y, [(0, 0.742), (0.092, 0.742), (0.092, 0.812), (0.080, 0.826), (0, 0.826)], "cast", 18, lv=1)
    if r.lod == 2:                                      # the strut itself ends at level 1
        b.tube((c.x, 0.760, c.z), (c.x, 1.128, c.z), 0.085, "safety", 14, chamfer=0, lv=2)
    arch = [(AX, 0.640), (AX, 0.716), (AX - 0.070, BRIDGE), (0, BRIDGE)]
    pts = [(c.x - u, y, c.z, 0.046 if i < 1 else 0.066, 0.110) for i, (u, y) in enumerate(arch)] + [(c.x + u, y, c.z, 0.046 if i == 2 else 0.066, 0.110) for i, (u, y) in enumerate(arch[-2::-1])]
    b.girder(pts, "steel_plate", up=Z)
    for s in (-1, 1):
        x = c.x + s * AX
        b.girder([(x, 0.666, c.z, 0.120, 0.044), (x, 0.470, c.z, 0.086, 0.044)], "steel_shade", up=X)
        b.drum((x, c.y, c.z), X, 0.066, 0.050, "safety", 18, 0) if r.lod < 2 else b.box((x, c.y, c.z), (0.050, 0.110, 0.110), "safety", bevel=0, lv=2)
        b.nut((x + s * 0.024, c.y, c.z), (s, 0, 0), 0.032, 0.012, lv=0)
        Tool(g, side_frame(x + s * 0.022, s)).box((c.z, 0.602, 0), (0.050, 0.096, 0.012), "cast_dark", bevel=0, lv=0)
        b.box((c.x + s * 0.300, BRIDGE + 0.034, c.z), (0.240, 0.014, 0.056), "cast_dark", bevel=0, lv=0)
        for u in (0.215, 0.385):
            b.nut((c.x + s * u, BRIDGE + 0.041, c.z), Y, 0.0135)


def suspension(r):
    """Struts 0-3, one per Traeger, upright on the steering axis: they do not sway when the fork steers."""
    for i, c in enumerate(PODS):
        coil_over(r, i, "Rumpf", f"Traeger{i}", (c.x, LEG[0], c.z), (c.x, LEG[1], c.z), (round(DIVE[0] + SAGGED + PLAY, 4), round(DIVE[1] + PLAY, 4)), 0.0480, 0.0310, 0.0930, 0.0170, 4.6,
                  perch=(round(LEG[0] - SEATS[0], 4), round(SEATS[1] - LEG[1], 4)), reach=(LEG[0] - 0.972, 0.268), sides=18)
        r.station(i, c - Vector((0, 0.1105 * PH, 0)), DIVE, hint=("front left", "front right", "rear left", "rear right")[i] + " cushion, middle of its underside")


def strut(g, c, front):
    """Landing leg under a boom: folded flat, swings down by 90 degrees; its sole faces the ground then."""
    b = Tool(g)
    d = Vector((0, 0, -1 if front else 1))
    b.drum(c, X, 0.058, 0.110, "safety", 16, 0, lv=1)
    for s in (-1, 1):
        b.nut(c + Vector((s * 0.053, 0, 0)), (s, 0, 0), 0.028, 0.006, lv=0)
    b.girder([tuple(c + d * 0.020) + (0.086, 0.070), tuple(c + d * 0.300) + (0.080, 0.070), tuple(c + d * 0.560) + (0.066, 0.060)], "steel_shade")
    b.tube(c + d * 0.540, c + d * 0.800, 0.024, "chrome", 12, open=3 if b.lod < 2 else 0, lv=2)
    b.tube(c + d * 0.545, c + d * 0.585, 0.040, "cast", 14, lv=0)
    b.tube(c + d * 0.770, c + d * (STRUT_LEN - 0.024), 0.030, "cast", 16, 0.074, open=2, lv=1)
    b.tube(c + d * (STRUT_LEN - 0.030), c + d * STRUT_LEN, 0.082, "rubber", 16, chamfer=0.006, lv=1)


def step(g, s):
    """Boarding step on the boom: hangs down along the flank, swings out to horizontal when parked."""
    b, p = Tool(g), mir(STEP, s)
    b.tube(p + Vector((0, 0, -0.218)), p + Vector((0, 0, 0.218)), 0.0180, "cast", 10, lv=1)
    f = Tool(g, side_frame(p.x, s))
    k = 0.020
    f.window([(p.z - 0.172, p.y - 0.190), (p.z + 0.172, p.y - 0.190), (p.z + 0.192, p.y - 0.170), (p.z + 0.192, p.y - 0.010), (p.z - 0.192, p.y - 0.010), (p.z - 0.192, p.y - 0.170)],
             [(p.z - 0.172 + k, p.y - 0.160), (p.z + 0.172 - k, p.y - 0.160), (p.z + 0.162, p.y - 0.150), (p.z + 0.162, p.y - 0.034), (p.z - 0.162, p.y - 0.034), (p.z - 0.162, p.y - 0.150)], -0.011, 0.011, "safety", 0.005, lv=1)
    for i in range(3):
        f.box((p.z, p.y - 0.062 - i * 0.036, 0), (0.340, 0.016, 0.016), "cast_dark", bevel=0, lv=0)


# ================================================================== controls
def yoke_frame():
    w = Vector(YOKE_AXIS)
    return bone_frame(YOKE, X, Vector((0, -w.z, w.y)), w)


def yoke(r, g):
    """Two-handed yoke; it turns about the column axis."""
    q = Tool(g, yoke_frame())
    q.tube((0, 0, -0.058), (0, 0, 0.022), 0.060, "cast_dark", 16, lv=2)
    q.tube((0, 0, 0.018), (0, 0, 0.032), 0.040, "safety", 14, open=1, lv=1)
    half = [(0.040, -0.016, -0.006, 0.044, 0.046), (0.150, -0.038, -0.006, 0.040, 0.040), (0.212, -0.030, -0.006, 0.038, 0.036), (0.212, 0.010, -0.006, 0.034, 0.034)]
    for s in (-1, 1):
        q.girder([(s * x, y, z, a, h) for x, y, z, a, h in half], "steel_plate", up=Z, lv=2)
        prof = [(0.014, -0.010), (0.028, -0.006)] + [(0.028 - 0.005 * (i % 2), 0.008 + i * 0.020) for i in range(5)] + [(0.028, 0.100), (0.014, 0.104)]
        q.lathe((s * 0.212, 0.006, -0.006), Y, prof if r.lod == 0 else [(0.014, -0.010), (0.027, -0.010), (0.027, 0.104), (0.014, 0.104)], "rubber", 12, lv=1)
        q.tube((s * 0.212, 0.104, -0.006), (s * 0.212, 0.130, -0.006), 0.024, "safety", 10, lv=1)
        q.tube((s * 0.212, 0.126, -0.006), (s * 0.212, 0.138, -0.006), 0.013, "glow_cyan" if s > 0 else "glow_red", 8, open=1, lv=0)
        q.box((s * 0.100, -0.022, 0.018), (0.040, 0.018, 0.012), "glow_cyan", (0, 0, -s * 11), 0, lv=0)


def lever(g, s):
    b, p = Tool(g), Vector((s * 0.700, 1.375, 0.180))
    b.tube(p + Vector((-0.034, 0, 0)), p + Vector((0.034, 0, 0)), 0.021, "iron", 10, lv=0)
    b.girder([(p.x, p.y - 0.002, p.z, 0.024, 0.028), (p.x, p.y + 0.150, p.z - 0.030, 0.020, 0.022)], "chrome", up=Z, lv=1)
    b.lathe((p.x, p.y + 0.146, p.z - 0.030), Y, [(0, -0.014), (0.028, -0.012), (0.036, 0.020), (0.026, 0.050), (0, 0.056)], "safety", 12, lv=1)


def pedal(g, s):
    p = Vector((s * 0.160, 0.840, 0.540))
    Tool(g).tube(p + Vector((-0.060, 0, 0)), p + Vector((0.060, 0, 0)), 0.0175, "iron", 8, lv=0)
    f = Tool(g, bone_frame(p, X, Vector((0, 0.94, -0.34)).normalized(), Vector((0, 0.34, 0.94)).normalized()))
    f.box((0, 0.094, -0.012), (0.130, 0.186, 0.022), "steel_shade", bevel=0.005, lv=1)
    for i in range(3):
        f.box((0, 0.048 + i * 0.046, 0.002), (0.104, 0.020, 0.012), "rubber", bevel=0, lv=0)


def needle(g, s):
    q = Tool(g, dial_frame(s))
    q.plate([(-0.0055, -0.016), (0.0055, -0.016), (0.0024, 0.056), (-0.0024, 0.056)], 0.0165, 0.0205, "glow_red", 0, lv=0)
    q.tube((0, 0, 0.0125), (0, 0, 0.0245), 0.0130, "safety", 10, lv=0)


def shutter(g, s):
    """Radiator shutter: steel frame with four slats, hinged at its front edge."""
    b = Tool(g)
    x, z0, z1, y0, y1 = s * (GILL.x + 0.014), 1.090, 1.414, 0.846, 1.074
    f = Tool(g, side_frame(x, s))
    if g.tool.lod == 2:
        f.plate([(z0, y0), (z1, y0), (z1, y1), (z0, y1)], -0.010, 0.010, "steel_plate", 0, lv=2)
        return
    f.window([(z0, y0 + 0.030), (z0 + 0.030, y0), (z1, y0), (z1, y1), (z0 + 0.030, y1), (z0, y1 - 0.030)],
             [(z0 + 0.034, y0 + 0.044), (z0 + 0.044, y0 + 0.034), (z1 - 0.030, y0 + 0.034), (z1 - 0.030, y1 - 0.034), (z0 + 0.044, y1 - 0.034), (z0 + 0.034, y1 - 0.044)], -0.012, 0.012, "steel_plate", 0.005, lv=1)
    for i in range(4):
        b.box((x, 0.8905 + i * 0.0465, (z0 + z1) / 2 + 0.002), (0.010, 0.042, z1 - z0 - 0.052), "steel_shade", (0, 0, s * 28), 0, lv=1)
    b.tube((x, y0 + 0.024, GILL.z), (x, y1 - 0.024, GILL.z), 0.0180, "safety", 10, lv=1)


def bonnet_flap(g, s):
    """Louvred flap over the cooler, hinged at its front edge; the rear edge lifts."""
    m = Tool(g, bone_frame(mir(BONNET, s), X, Vector((0, 0.0750, -1)).normalized(), Vector((0, 1, 0.0750)).normalized()))
    x0, x1, L = -0.176, 0.176, 0.490
    m.window([(x0 + 0.030, 0.010), (x1 - 0.030, 0.010), (x1, 0.040), (x1, L), (x0, L), (x0, 0.040)],
             [(x0 + 0.060, 0.056), (x1 - 0.060, 0.056), (x1 - 0.040, 0.076), (x1 - 0.040, L - 0.044), (x0 + 0.040, L - 0.044), (x0 + 0.040, 0.076)], 0.030, 0.054, "steel_plate", 0.006, lv=1)
    for i in range(5):
        m.box((0, 0.108 + i * 0.074, 0.042), (0.282, 0.066, 0.009), "steel_shade", (20, 0, 0), 0, lv=1)
    m.box((0, L - 0.016, 0.052), (0.150, 0.024, 0.026), "safety", bevel=0, lv=0)
    for u in (-0.120, 0.120):
        m.tube((u - 0.034, 0, 0.036), (u + 0.034, 0, 0.036), 0.0150, "safety", 10, lv=1)
    if g.tool.lod == 2:
        m.box((0, L / 2, 0.036), (0.350, L - 0.020, 0.030), "steel_shade", bevel=0, lv=2)


def search_light(r, g):
    """Search light on the roof that looks into the curve."""
    b = Tool(g)
    b.tube(SEARCH - Vector((0, 0.010, 0)), SEARCH + Vector((0, 0.016, 0)), 0.062, "steel_shade", 16, lv=1)
    c = SEARCH + Vector((0, 0.072, 0.010))
    if r.lod == 2:
        b.box(SEARCH + Vector((0, 0.020, 0)), (0.090, 0.090, 0.060), "cast", bevel=0, lv=2)
    for s in (-1, 1):
        b.girder([(s * 0.040, SEARCH.y + 0.012, SEARCH.z, 0.050, 0.014), (s * 0.128, SEARCH.y + 0.018, SEARCH.z, 0.050, 0.014), (s * 0.138, c.y, c.z, 0.040, 0.014)], "steel_shade", up=Z, lv=1)
    barrel_lamp(b, c, 0.220, 0.050)
    if r.lod == 0:
        b.arc(c, [(0.054, -0.110), (0.062, -0.110), (0.062, 0.110), (0.054, 0.110)], 40, 220, "steel_plate", 8, lv=0)


def beacon_shutter(r, g):
    """Rotating shutter round the amber beacon: the light seems to sweep."""
    c = BEACON + Vector((0, 0.046, 0))
    for a in (0, 180):
        slab(g, c, [(0.062, 0.000), (0.074, 0.000), (0.074, 0.078), (0.062, 0.078)], a - 50, a + 50, "cast", 4, lv=1)
    Tool(g).ring(c + Vector((0, 0.072, 0)), Y, 0.058, 0.078, 0, 0.014, "safety", 16, 0, lv=1)


def grate(g, s):
    """Grate over the open bunker, hinged on the spine: heavy frame, bars, the ore stays visible."""
    b, lod = Tool(g), g.tool.lod
    y, x0, x1, z0, z1 = 2.122, 0.078, 0.980, LID_Z0 + 0.010, LID_Z1 - 0.010
    f = Tool(g, level_frame(0))
    out = [(x0, z0), (x1 - 0.060, z0), (x1, z0 + 0.060), (x1, z1 - 0.060), (x1 - 0.060, z1), (x0, z1)]
    inn = [(x0 + 0.070, z0 + 0.080), (x1 - 0.110, z0 + 0.080), (x1 - 0.080, z0 + 0.110), (x1 - 0.080, z1 - 0.110), (x1 - 0.110, z1 - 0.080), (x0 + 0.070, z1 - 0.080)]
    if s < 0:
        out, inn = [(-x, z) for x, z in out], [(-x, z) for x, z in inn]
    f.window(out, inn, y - 0.022, y + 0.022, "steel_plate", 0.009, lv=2)
    for i in range(4):
        x = 0.280 + i * 0.155
        b.box((s * x, y, (z0 + z1) / 2), (0.034, 0.030, z1 - z0 - 0.140), "cast", bevel=0, lv=1)
    for z in (-2.150, -1.790):
        b.box((s * (x0 + x1) / 2, y - 0.004, z), (x1 - x0 - 0.120, 0.016, 0.040), "cast", bevel=0, lv=0 if lod else 1)
    for z in (LID_Z0 + 0.220, LID_Z1 - 0.220):
        b.tube((s * LID_HINGE, 2.125, z - 0.080), (s * LID_HINGE, 2.125, z + 0.080), 0.024, "safety", 10, lv=1)
        b.box((s * 0.082, 2.130, z), (0.080, 0.024, 0.110), "cast", bevel=0, lv=1)
    for z in (z0 + 0.120, z1 - 0.120):
        b.box((s * (x1 - 0.034), y, z), (0.080, 0.062, 0.100), "safety", bevel=0.008, lv=1)
    b.pipe([(s * 0.940, y + 0.014, -2.080), (s * 0.940, y + 0.066, -2.060), (s * 0.940, y + 0.066, -1.880), (s * 0.940, y + 0.014, -1.860)], 0.0130, "safety", 0.03, 6, lv=0)


def tailgate(r, g):
    """Thick ramp with grip ribs inside and pressed fields outside; its lower edge is the hinge."""
    q = Tool(g, front_frame(GATE.z))
    q.plate([(-0.880, 1.100), (-0.860, 1.076), (0.860, 1.076), (0.880, 1.100), (0.880, 1.900), (0.810, 1.970), (-0.810, 1.970), (-0.880, 1.900)], -0.026, 0.022, "steel_plate", 0.010, 2, lv=2)
    for s in (-1, 1):
        f = [(0.110, 1.170), (0.800, 1.170), (0.800, 1.480), (0.110, 1.480)]
        h = [(0.110, 1.560), (0.800, 1.560), (0.800, 1.850), (0.750, 1.900), (0.110, 1.900)]
        for poly in (f, h):
            q.plate([(s * x, y) for x, y in poly][:: s], -0.046, -0.016, "steel_shade", 0.008, 1, lv=1)
        for x, y in ((0.150, 1.210), (0.760, 1.210), (0.150, 1.440), (0.760, 1.440), (0.150, 1.600), (0.150, 1.860)):
            q.rivet((s * x, y, -0.045), (0, 0, -1), 0.015)
        for i in range(2):
            q.box((s * 0.455, 1.280 + i * 0.090, -0.048), (0.460, 0.040, 0.018), "cast_dark", bevel=0, lv=0)
        q.box((s * 0.640, 1.715, -0.054), (0.130, 0.200, 0.036), "safety", bevel=0.010, seg=2, lv=1)
        q.tube((s * 0.600 - 0.120, 1.060, 0), (s * 0.600 + 0.120, 1.060, 0), 0.030, "safety", 12, lv=1)
    for i in range(7):                                  # grip ribs of the ramp
        q.box((0, 1.200 + i * 0.105, 0.024), (1.560, 0.030, 0.020), "cast_dark", bevel=0, lv=0)
    q.sub(trs((0, 1.705, -0.024), (0, 180, 0))).lamp((0, 0, 0), (0.060, 0.260, 0.014), "glow_red", rim=0.014, lv=1)


def air_brake(g, s):
    q = Tool(g, side_frame(s * (FLAP.x + 0.004), s))
    q.plate([(-2.990, 1.400), (-2.950, 1.350), (-2.656, 1.350), (-2.656, 1.770), (-2.950, 1.770), (-2.990, 1.720)], -0.012, 0.014, "steel_shade", 0.007, 1, lv=1)
    q.plate([(-2.972, 1.420), (-2.942, 1.385), (-2.900, 1.385), (-2.900, 1.735), (-2.942, 1.735), (-2.972, 1.700)], 0.008, 0.022, "safety", 0, lv=1)
    for i in range(3):
        q.box((-2.775, 1.450 + i * 0.110, 0.014), (0.170, 0.040, 0.014), "cast_dark", bevel=0, lv=0)
    for y in (1.440, 1.680):
        q.tube((-2.640, y - 0.050, 0), (-2.640, y + 0.050, 0), 0.0190, "safety", 10, lv=1)


# ================================================================== stage parts
def side_bunker(r, g, s):
    """Stage 1: ribbed ore box on the boom beside the bunker, with a level window and a screw lid."""
    b = Tool(g)

    def sec(z, xi, xo, y0, y1, c):
        return [(s * x, y, z) for x, y in ((xi, y0), (xo - c, y0), (xo, y0 + c), (xo, y1 - c), (xo - c, y1), (xi, y1))]
    b.loft([sec(z, 1.056, xo, y0, y1, 0.060) for z, xo, y0, y1 in ((-2.440, 1.390, 1.330, 1.780), (-2.390, 1.430, 1.296, 1.814), (-1.330, 1.430, 1.296, 1.814), (-1.280, 1.390, 1.330, 1.780))], "steel_plate", 0.012, 2, 24.0, lv=2)
    for z in (-2.230, -1.860, -1.490):
        b.loft([sec(z + dz, 1.200, 1.444, 1.284, 1.826, 0.064) for dz in (-0.026, 0.026)], "cast", 0, 1, 24.0, lv=1)
    for z in (-2.045, -1.675):
        f = Tool(g, side_frame(s * 1.430, s))
        f.lamp((z, 1.560, 0), (0.090, 0.260, 0.008), "glow_cyan", rim=0.018, lv=1)
        for i in range(3):
            f.box((z, 1.490 + i * 0.070, 0.010), (0.110, 0.012, 0.014), "cast_dark", bevel=0, lv=0)
        b.lathe((s * 1.240, 1.808, z), Y, [(0.076, 0), (0.076, 0.016), (0.064, 0.024), (0, 0.024)], "safety", 16, lv=1)
    for e in (-1, 1):
        b.box((s * 1.250, 1.560, -1.860 + e * 0.584), (0.180, 0.200, 0.020), "steel_shade", bevel=0, lv=0)
        b.pipe([(s * 1.190, 1.500, -1.860 + e * 0.580), (s * 1.190, 1.500, -1.860 + e * 0.624), (s * 1.310, 1.500, -1.860 + e * 0.624), (s * 1.310, 1.500, -1.860 + e * 0.580)], 0.0120, "safety", 0.02, 6, lv=0)


def booster(r, g):
    """Stage 3: two rocket nacelles beside the bunker rail."""
    b = Tool(g)
    for s in (-1, 1):
        c = mir(BOOST, s)
        rows = [(0.098, 0.520, "safety"), (0.114, 0.560, "safety"), (0.134, 0.556, "safety"), (0.150, 0.500, "safety"), (0.150, 0.400, "steel_plate"), (0.150, -0.275, "cast"), (0.118, -0.420, "cast_dark"), (0.140, -0.550, "cast"),
                (0.116, -0.550, "vent"), (0.090, -0.420, "vent"), (0.096, 0.380, "cast_dark")]
        shell(g, c, Z, [rows, [rows[i] for i in (0, 2, 4, 5, 6, 7, 8, 10)], [rows[i] for i in (0, 4, 5, 7, 9)]][r.lod], 28)
        b.lathe(c, (0, 0, -1), [((0.100, 0.115, 0.120)[r.lod], 0.410), (0.082, 0.450), (0.040, 0.510), (0, 0.522)], "glow_cyan", 16, lv=2)
        b.lathe(c, Z, [((0.106, 0.106, 0.128)[r.lod], 0.390), (0, 0.390)], "vent", 20, lv=2)
        for z in (-0.230, 0.250):
            b.girder([(s * 1.128, c.y + 0.010, c.z + z + 0.025, 0.090, 0.070), (s * 0.990, 2.052, c.z + z + 0.025, 0.090, 0.060)], "cast", lv=1 if z < 0 else 2)
        Tool(g, side_frame(s * (BOOST.x + 0.150), s)).lamp((c.z + 0.030, c.y, 0), (0.260, 0.034, 0.008), rim=0.014, lv=1)
        for e in (-1, 1):
            b.box(c + Vector((e * 0.034, 0.140, -0.556)), (0.014, 0.034, 0.080), "cast", bevel=0, lv=0)
        b.pipe([(s * 1.180, c.y + 0.120, c.z + 0.180), (s * 1.120, c.y + 0.190, c.z + 0.120), (s * 1.120, c.y + 0.190, c.z - 0.080), (s * 1.180, c.y + 0.120, c.z - 0.140)], 0.0180, "chrome", 0.05, 7, lv=0)


def booster_wheel(g, s):
    c = mir(BOOST, s) + Vector((0, 0, 0.440))
    fan(g, c, Z, 0.024, 0.0900, 9, (0.036, 0.060), (46, 30), "chrome", sweep=14 * s, thick=0.18, lv=1, fine=False)
    Tool(g).lathe(c, Z, [(0, -0.028), (0.030, -0.028), (0.032, 0.012), (0.020, 0.046), (0, 0.056)], "safety", 12, lv=1)


def booster_cap(g, s):
    b, c = Tool(g), mir(CAP, s)
    b.tube((c.x, BOOST.y, c.z + 0.024), (c.x, BOOST.y, c.z + 0.002), 0.1340, "safety", 22, chamfer=0.004, lv=1)
    b.tube((c.x, BOOST.y, c.z + 0.004), (c.x, BOOST.y, c.z - 0.008), 0.0800, "cast", 18, chamfer=0, open=1, lv=0)
    b.box((c.x, c.y - 0.019, c.z + 0.010), (0.046, 0.046, 0.036), "safety", bevel=0, lv=0)
    b.tube((c.x - 0.026, c.y, c.z), (c.x + 0.026, c.y, c.z), 0.0130, "iron", 8, lv=0)


def transfer_base(r, g):
    """Stage 2: turret ring on the front deck; the telescopic mast rises out of it."""
    b, c = Tool(g), MAST
    b.lathe(c, Y, [(0.230, -0.030), (0.230, 0.024), (0.200, 0.052), (0.096, 0.052), (0.096, 0.010)], "steel_shade", 26, lv=2)
    b.band(c, Y, 0.230, 0.244, -0.010, 0.016, "safety", 26, lv=1)
    b.torus(c + Vector((0, 0.0520, 0)), Y, 0.110, 0.0075, "glow_cyan", 24, 4, lv=0)
    for k in range(6):
        b.nut(around(c, 60 * k, 0.160, 0.052), Y, 0.016)


def mast(r, g):
    b = Tool(g)
    b.tube(MAST + Vector((0, -0.300, 0)), MAST + Vector((0, HEAD_DY + 0.006, 0)), 0.072, "chrome", 18, open=3 if r.lod < 2 else 2, lv=2)


def emitter_head(r, g):
    """Turret head on the mast: disc with two cheeks for the emitter."""
    b = Tool(g)
    c, t = MAST + Vector((0, HEAD_DY, 0)), MAST + Vector((0, TRUN_DY, 0))
    b.lathe(c, Y, [(0, -0.036), (0.120, -0.036), (0.176, -0.012), (0.176, 0.016), (0.160, 0.030), (0, 0.030)], "cast", 22, lv=2)
    for s in (-1, 1):
        side = Tool(g, side_frame(s * 0.128, s))
        side.plate([(c.z - 0.110, c.y + 0.016), (c.z + 0.110, c.y + 0.016), (c.z + 0.060, t.y + 0.034), (c.z + 0.030, t.y + 0.064), (c.z - 0.030, t.y + 0.064), (c.z - 0.060, t.y + 0.034)], -0.018, 0.018, "safety", 0.008, 2, lv=2)
        b.nut(Vector((s * 0.146, t.y, t.z)), (s, 0, 0), 0.030, 0.012, lv=0)


def emitter(r, g):
    """Beam emitter: barrel on the trunnion, glowing lens at the muzzle (forward over the cab at rest)."""
    b, t = Tool(g), MAST + Vector((0, TRUN_DY, 0))
    b.tube(t + Vector((-0.116, 0, 0)), t + Vector((0.116, 0, 0)), 0.040, "cast", 14, lv=1)
    rows = [(0.040, -0.074, "cast"), (0.068, -0.056, "steel_plate"), (0.080, 0.180, "cast"), (0.062, 0.196, "cast_dark"), (0.062, 0.340, "safety"), (0.092, 0.352, "safety"), (0.094, 0.396, "cast"), (0.074, 0.420, "cast_dark"),
            (0.056, 0.384, "cast_dark")]
    shell(g, t, Z, rows if r.lod < 2 else [rows[0], rows[2], rows[4], rows[6], rows[8]], 22)
    b.lathe(t, Z, [(0.066, 0.374), (0.050, 0.412), (0, 0.428)], "glow_cyan", 18, lv=2)
    b.lathe(t, Z, [(0, -0.082), (0.034, -0.078), (0.046, -0.062), (0, -0.062)], "cast_dark", 18, lv=1)
    b.box(t + Vector((0, 0.078, 0.060)), (0.060, 0.034, 0.170), "safety", bevel=0.006, lv=1)


def emitter_coil(r, g):
    b, t = Tool(g), MAST + Vector((0, TRUN_DY, 0))
    b.ring(t + Vector((0, 0, 0.275)), Z, 0.068, 0.096, -0.022, 0.022, "glow_cyan", 20, 0.0, lv=1)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        b.box(t + Vector((math.cos(a) * 0.090, math.sin(a) * 0.090, 0.275)), (0.036, 0.040, 0.100), "steel_plate", (0, 0, 120 * k), 0, lv=1)


LEAF_R, LEAF_Y = 0.126, 0.176                           # receiver: hinge circle and height of the four leaves


def leaf_dir(k):
    a = math.radians(45 + 90 * k)
    return Vector((math.sin(a), 0, math.cos(a)))


def leaf_axis(k):
    d = leaf_dir(k)
    return (round(d.z, 4) + 0.0, 0.0, round(-d.x, 4) + 0.0)


def receiver(r, g):
    """Stage 4: foot and lens of the receiver for the excavator's beam throw."""
    b, c = Tool(g), DISH
    b.lathe(c, Y, [(0, -0.030), (0.180, -0.030), (0.180, 0.040), (0.170, 0.050), (0, 0.050)], "cast", 20, lv=2)
    b.lathe(c, Y, [(0.076, 0.040), (0.076, 0.130), (0.108, 0.150), (0.108, 0.190), (0.098, 0.198), (0.060 if r.lod < 2 else 0, 0.198)], "steel_shade", 20, lv=2)
    b.lathe(c, Y, [(0.078, 0.186), (0.070, 0.220), (0.044, 0.238), (0, 0.244)], "glow_cyan", 16, lv=1)
    for k in range(4):
        b.nut(around(c, 90 * k, 0.138, 0.050), Y, 0.015)
        d = leaf_dir(k)
        t = Vector((d.z, 0, -d.x))
        for u in (-0.046, 0.046):                       # hinge lugs
            p = c + Vector((0, LEAF_Y, 0)) + t * u
            b.girder([tuple(p + d * 0.090) + (0.014, 0.026), tuple(p + d * (LEAF_R + 0.018)) + (0.014, 0.020)], "cast", lv=0)


def receiver_leaf(g, k):
    """One of four dish leaves, flat out at rest; - folds it up over the lens."""
    b, d = Tool(g), leaf_dir(k)
    t = Vector((d.z, 0, -d.x))
    c = DISH + Vector((0, LEAF_Y, 0))

    def fn(u, v):
        a, rad = math.radians((u - 0.5) * 62), 0.150 + 0.136 * v
        p = c + (d * math.cos(a) + t * math.sin(a)) * rad + Vector((0, 0.012 + 0.030 * v * v, 0))
        return p, Vector((0, 1, 0)) - (d * math.cos(a) + t * math.sin(a)) * 0.44 * v
    patch(g, fn, 4, 3, 0.014, "steel_plate")
    patch(g, lambda u, v: fn(-0.01 + 1.02 * u, 0.90 + 0.12 * v), 4, 1, 0.022, "safety", lv=1)
    b.tube(c + d * LEAF_R - t * 0.047, c + d * LEAF_R + t * 0.047, 0.0130, "safety", 8, lv=1)
    b.girder([tuple(c + d * LEAF_R + Vector((0, -0.002, 0))) + (0.056, 0.016), tuple(c + d * 0.190 + Vector((0, 0.008, 0))) + (0.050, 0.016)], "cast", lv=1)


def receiver_crown(r, g):
    """Three collector prongs over the lens; they turn while the hauler takes cargo."""
    b, c = Tool(g), DISH + Vector((0, 0.250, 0))
    b.lathe(c, Y, [(0, -0.012), (0.026, -0.012), (0.026, 0.040), (0.044, 0.048), (0.044, 0.070), (0.030, 0.080), (0, 0.080)], "safety", 14, lv=1)
    for k in range(3):
        d = around((0, 0, 0), 120 * k, 1)
        b.girder([tuple(c + Vector((0, 0.058, 0)) + d * 0.030) + (0.026, 0.018), tuple(c + Vector((0, 0.066, 0)) + d * 0.074) + (0.024, 0.018), tuple(c + Vector((0, 0.030, 0)) + d * 0.104) + (0.020, 0.016)], "steel_plate", lv=1)
        b.box(c + Vector((0, 0.022, 0)) + d * 0.104, (0.030, 0.034, 0.024), "glow_cyan", (0, 120 * k, 0), 0, lv=1)


# ================================================================== assembly
def build(r):
    body = r.part("Rumpf", pivot=(0, 1.000, 0))
    frame(r, body), nose(r, body), cab(r, body), hold(r, body), drive(r, body)

    for i, c in enumerate(PODS):
        front = i < 2
        t = r.part(f"Traeger{i}", c + Vector((0, BRIDGE - c.y, 0)), body)
        carrier(r, t, c)
        g = r.part(f"Gondel{i}", c, t)
        cushion(r, g, c, 0 if front else 180, PK, PH, light="glow_amber" if front else "glow_red")
        rotor(r, r.part(f"Schweber{i}", c, g), c, -1 if i % 2 else 1, PK, PH)
        light_ring(r, r.part(f"Ring{i}", c, g), c, PK, PH, shoes=0)
    for i, c in enumerate(STRUTS):
        strut(r.part(f"Stuetze{i}", c, body), c, c.z > 0)

    y = r.part("Steuerhorn", YOKE, body)
    yoke(r, y)
    w = r.part("Kuehlluefter", (0, 1.000, 3.000), body)
    fan(w, (0, 1.000, 3.004), Z, 0.036, 0.138, 7, (0.058, 0.084), (40, 26), "steel_shade", sweep=-16, thick=0.12, lv=1, fine=False)
    Tool(w).lathe((0, 1.000, 3.000), Z, [(0, -0.014), (0.044, -0.014), (0.044, 0.026), (0.030, 0.042), (0, 0.046)], "safety", 16, lv=1)
    search_light(r, r.part("Suchscheinwerfer", SEARCH, body))
    ore(r, r.part("Ladung", (0, 1.352, -2.120), body))
    mid = r.part("Ladung_Mitte", (0, 1.346, -2.120), body)
    Tool(mid).box((0, 1.212, -2.120), (1.738, 0.268, 1.670), "rubble_dark", bevel=0, lv=2)
    sl = r.part("Ladeanzeige", CARGO - DASH_V * 0.040, body)
    q = Tool(sl, bone_frame(CARGO - DASH_V * 0.040 - Vector((0.026, 0, 0)), X, DASH_V, DASH_N))
    q.box((0, 0, 0.0245), (0.090, 0.010, 0.012), "glow_amber", bevel=0, lv=0)
    for s, t in ((-1, "L"), (1, "R")):
        lever(r.part("Hebel_" + t, (s * 0.700, 1.375, 0.180), body), s)
        pedal(r.part("Pedal_" + t, (s * 0.160, 0.840, 0.540), body), s)
        needle(r.part(("Zeiger", "Drehzahl")[s > 0], DIAL[s > 0] + DASH_N * 0.002, body), s)
        barrel_lid(r.part("Lid_" + t, mir(LAMP, s), body), mir(LAMP, s), 0.208, LAMP_R)
        shutter(r.part("Kieme_" + t, mir(GILL, s) + Vector((s * 0.014, 0, 0)), body), s)
        bonnet_flap(r.part("Haubenklappe_" + t, mir(BONNET, s) + Vector((0, 0.036, 0)), body), s)
        step(r.part("Trittstufe_" + t, mir(STEP, s), body), s)
        grate(r.part("Ladeklappe_" + t, (s * LID_HINGE, 2.125, (LID_Z0 + LID_Z1) / 2), body), s)
        air_brake(r.part("Bremsklappe_" + t, mir(FLAP, s) + Vector((s * 0.004, 0, 0)), body), s)
        gauge = r.part("Fuellpegel_" + t, (s * HOLD_X, 1.480, HOLD_Z0 - 0.050), body)
        Tool(gauge).box((s * HOLD_X, 1.480, HOLD_Z0 - 0.050), (0.080, 0.022, 0.018), "safety", bevel=0, lv=1)
        for k in range(4):
            petal(r.part(f"Schubklappe_{t}{k}", Vector((s * JX, JY, JZ)) + petal_dir(k, 4) * PETAL_R, body), (s * JX, JY, JZ), JZ, 4, k, 0.160, 0.176, 0.026, rib_lv=0)
        w = r.part("Schubrad_" + t, (s * JX, JY, -2.880), body)
        fan(w, (s * JX, JY, -2.880), (0, 0, -1), 0.040, 0.150, 13 if r.lod < 1 else 7, (0.034, 0.052), (44, 28), "chrome", sweep=12, thick=0.14, lv=1, fine=False)
        Tool(w).lathe((s * JX, JY, -2.880), (0, 0, -1), [(0, -0.040), (0.046, -0.040), (0.046, 0.010), (0, 0.030)], "safety", 16, lv=1)
        j = r.part("Schubkern_" + t, (s * JX, JY, -2.920), body)
        Tool(j).lathe((s * JX, JY, -2.920), (0, 0, -1), [(0, 0.034), (0.070, 0.036), (0.078, 0.060), (0.048, 0.130), (0.016, 0.180), (0, 0.186)], "glow_cyan", 18, lv=2)
    tailgate(r, r.part("Heckklappe", GATE, body))
    beacon_shutter(r, r.part("Rundumleuchte", BEACON + Vector((0, 0.050, 0)), body))
    q = Tool(r.part("Antenne0", AERIAL + Vector((0, 0.040, 0)), body))
    q.tube(AERIAL + Vector((0, 0.038, 0)), AERIAL + Vector((0, 0.120, 0)), 0.020, "safety", 10, 0.010, lv=1)
    q.tube(AERIAL + Vector((0, 0.110, 0)), AERIAL + Vector((0, 0.700, 0)), 0.0065, "cast_dark", 6, 0.0040, open=3, lv=1)
    q.tube(AERIAL + Vector((0, 0.690, 0)), AERIAL + Vector((0, 0.735, 0)), 0.014, "safety", 8, lv=1)

    # stage parts
    for s, t in ((-1, "L"), (1, "R")):
        side_bunker(r, r.part("Seitenbunker_" + t, (s * 1.250, 1.490, -1.850), body, stage=1), s)
    tb = r.part("Transferstrahl", MAST, body, stage=2)
    transfer_base(r, tb)
    m = r.part("Strahlmast", MAST, tb)
    mast(r, m)
    h = r.part("Strahlkopf", MAST + Vector((0, HEAD_DY, 0)), m)
    emitter_head(r, h)
    e = r.part("Strahler", MAST + Vector((0, TRUN_DY, 0)), h)
    emitter(r, e)
    emitter_coil(r, r.part("Strahlspule", MAST + Vector((0, TRUN_DY, 0.275)), e))
    bo = r.part("Booster", (0, BOOST.y, BOOST.z), body, stage=3)
    booster(r, bo)
    for s, t in ((-1, "L"), (1, "R")):
        booster_wheel(r.part("Boosterrad_" + t, mir(BOOST, s) + Vector((0, 0, 0.440)), bo), s)
        booster_cap(r.part("Boosterklappe_" + t, mir(CAP, s), bo), s)
    fs = r.part("Fangschale", DISH, body, stage=4)
    receiver(r, fs)
    receiver_crown(r, r.part("Fangkrone", DISH + Vector((0, 0.250, 0)), fs))
    for k in range(4):
        receiver_leaf(r.part(f"Fangblatt{k}", DISH + leaf_dir(k) * LEAF_R + Vector((0, LEAF_Y, 0)), fs), k)

    suspension(r)
    motions(r), feel(r)
    r.anchor("Sitzpunkt", (0, 1.140, -0.230), body)
    r.anchor("Augpunkt", (0, 1.850, 0), body)
    f = yoke_frame()
    for s, t in ((-1, "L"), (1, "R")):
        r.anchor("Hand_" + t, tuple(f @ Vector((s * 0.212, 0.030, -0.004))), y)
        r.anchor("Fuss_" + t, (s * 0.160, 0.900, 0.480), body)
        r.anchor("Schubpunkt_" + t, (s * JX, JY, -3.140), body)
        r.anchor("Boosterpunkt_" + t, (s * BOOST.x, BOOST.y, -2.420), bo)
    for i, c in enumerate(PODS):
        r.anchor(f"Schwebepunkt{i}", c - Vector((0, 0.130, 0)), f"Gondel{i}")
    r.anchor("Strahlpunkt", MAST + Vector((0, TRUN_DY, 0.420)), e)
    r.anchor("Fangpunkt", DISH + Vector((0, 0.300, 0)), fs)
    r.anchor("Ladepunkt", (0, 2.100, -1.970), body)
    r.anchor("Lichtpunkt", (0, 1.000, 3.200), body)


ALWAYS, RIDDEN, PARKED, SPEED, STEER, THROTTLE, BRAKE, SPRINT, LOAD, UNLOAD = "Always", "Ridden", "Parked", "Speed", "Steer", "Throttle", "Brake", "Boost", "Load", "Unload"


def motions(r):
    """Axis, range and hint per moving part, plus the rows (move, amount, signal) for Vehicles/VehicleMotions.cs."""
    m = r.motion
    for i in range(4):
        front = i < 2
        m(f"Traeger{i}", "turn", Y, *((-16, 16) if front else (-9, 9)), "fork of the " + ("front" if front else "rear") + " cushion, turns about its king pin: " + ("+ into a right curve" if front else "against the front ones")
          + f"; it also slides on its king pin and squeezes strut {i} (-0.086 .. 0.126 m: suspension -0.080 .. 0.100, load 0.020, breathing 0.006)",
          [("Turn", 14 if front else -8, STEER), ("Slide", DIVE[0], f"Travel{i}"), ("Slide", SAGGED, LOAD), ("Bob", PLAY, RIDDEN)])
        m(f"Gondel{i}", "turn", X, -14, 14, ("front" if front else "rear") + " cushion on its gimbal, + tips its front edge down: forward on throttle, back on braking",
          [("Turn", 12 if front else 9, THROTTLE), ("Turn", -12 if front else -9, BRAKE), ("Sway", 1.5, ALWAYS)])
        m(f"Schweber{i}", "spin", Y, 0, 1400, "rotor; even numbers turn the other way (mirror row)", [("Spin", 90, ALWAYS), ("Spin", 380, RIDDEN), ("Spin", 800, SPEED)])
        m(f"Ring{i}", "spin", Y, -90, 90, "light ring below the cushion, slowly against the rotor", [("Spin", -25, ALWAYS), ("Spin", -50, SPEED)])
        m(f"Stuetze{i}", "turn", X, -90 if front else 0, 0 if front else 90, "landing leg: 0 = folded under the boom, " + ("-90" if front else "+90") + " = sole on the ground (y 0.007 of the model)",
          [("Turn", -90 if front else 90, PARKED)])
    m("Steuerhorn", "turn", YOKE_AXIS, -60, 60, "yoke, turns about the tilted column (axis points at the rider): + is clockwise for him = right turn", [("Turn", 60, STEER)])
    m("Hebel_R", "turn", X, -10, 30, "thrust lever on the right console, + pushes it forward", [("Turn", 22, THROTTLE), ("Turn", 8, SPRINT)])
    m("Hebel_L", "turn", X, -30, 10, "lift lever on the left console, - pulls it back on braking", [("Turn", -26, BRAKE)])
    m("Pedal_R", "turn", X, 0, 18, "accelerator pedal, + presses it down", [("Turn", 16, THROTTLE)])
    m("Pedal_L", "turn", X, 0, 18, "brake pedal, + presses it down", [("Turn", 16, BRAKE)])
    m("Zeiger", "turn", GAUGE_AXIS, -120, 120, "speed needle (left dial), + is clockwise for the rider; rest = straight up, so zero needs the constant row",
      [("Turn", -120, ALWAYS), ("Turn", 200, SPEED), ("Turn", 40, SPRINT)])
    m("Drehzahl", "turn", GAUGE_AXIS, -120, 120, "thrust needle (right dial), idles at a third while ridden", [("Turn", -120, ALWAYS), ("Turn", 70, RIDDEN), ("Turn", 160, THROTTLE), ("Sway", 3, RIDDEN)])
    m("Kuehlluefter", "spin", Z, 0, 900, "fan in the nose", [("Spin", 320, RIDDEN), ("Spin", 480, SPEED)])
    m("Suchscheinwerfer", "turn", Y, -28, 28, "search light on the roof, looks into the curve", [("Turn", 26, STEER)])
    m("Ladung", "slide", Y, 0, HEAP, "ore in the bunker, + rises with the cargo (0 = a rest on the hopper floor)", [("Slide", HEAP, LOAD)])
    m("Ladung_Mitte", "slide", Y, 0, HEAP / 2, "layer of ore below the heap, rises half as far: the load has no hollow under it when the tailgate opens", [("Slide", HEAP / 2, LOAD)])
    m("Ladeanzeige", "slide", tuple(DASH_V), 0, 0.080, "slider of the cargo display on the dash", [("Slide", 0.080, LOAD)])
    for s, t in ((-1, "L"), (1, "R")):
        m("Fuellpegel_" + t, "slide", Y, 0, 0.440, "marker of the cargo gauge on the rear post", [("Slide", 0.440, LOAD)])
        m("Trittstufe_" + t, "turn", Z, *sorted((0, s * 90)), "boarding step under the boom edge, swings out to horizontal while parked", [("Turn", s * 90, PARKED)])
        m("Lid_" + t, "turn", X, -15, 68, "lamp lid, + closes: half shut while parked, wide open on boost", [("Turn", 40, PARKED), ("Turn", -15, SPRINT)])
        m("Kieme_" + t, "turn", Y, *sorted((0, -s * 35)), "radiator shutter, opens outwards with speed, flutters on boost", [("Turn", -s * 26, SPEED), ("Turn", -s * 4, SPRINT), ("Sway", 4, SPRINT)])
        m("Haubenklappe_" + t, "turn", X, 0, 30, "louvred flap over the cooler, + lifts its rear edge", [("Turn", 1.5, RIDDEN), ("Turn", 13, THROTTLE), ("Turn", 13, SPEED), ("Sway", 1.5, RIDDEN)])
        m("Ladeklappe_" + t, "turn", Z, *sorted((0, s * 85)), "grate over the bunker, hinged on the spine: opens while cargo is unloaded", [("Turn", s * 80, UNLOAD)])
        m("Bremsklappe_" + t, "turn", Y, *sorted((0, -s * 55)), "air brake on the rear flank, swings its rear edge out", [("Turn", -s * 50, BRAKE)])
        for k in range(4):
            m(f"Schubklappe_{t}{k}", "turn", petal_axis(k, 4), 0, 24, "nozzle petal (0 = top, 1 = right, 2 = bottom, 3 = left), + opens; every petal has its own axis",
              [("Turn", 3, RIDDEN), ("Turn", 7, THROTTLE), ("Turn", 14, SPRINT)])
        m("Schubrad_" + t, "spin", Z, *sorted((0, s * 1800)), "turbine wheel in the nozzle", [("Spin", s * 200, RIDDEN), ("Spin", s * 1200, THROTTLE)])
        m("Schubkern_" + t, "slide", Z, -0.080, 0.034, "glowing flame core: - pushes it out of the nozzle, + draws it in (dark nozzle while parked)",
          [("Slide", 0.034, PARKED), ("Slide", -0.040, THROTTLE), ("Slide", -0.040, SPRINT), ("Swell", 0.25, SPRINT)])
    m("Heckklappe", "turn", X, -86, 0, "tailgate, - lowers it backwards into a ramp while cargo is unloaded", [("Turn", -86, UNLOAD)])
    m("Rundumleuchte", "spin", Y, 0, 360, "shutter round the amber beacon: sweeps while ridden", [("Spin", 300, RIDDEN)])
    m("Antenne0", "turn", X, -18, 18, "whip aerial, - bends it back with speed, always trembling a little", [("Turn", -14, SPEED), ("Sway", 3, ALWAYS)])
    # stage parts
    m("Strahlmast", "slide", Y, 0, 0.300, "stage 2: telescopic mast of the transfer beam, + extends it while ridden (the beam works only ridden)", [("Slide", 0.260, RIDDEN)])
    m("Strahlkopf", "turn", Y, -60, 60, "stage 2: emitter turret, slews slowly to and fro while ridden, leans into curves", [("Sway", 35, RIDDEN), ("Turn", 20, STEER)])
    m("Strahler", "turn", X, -40, 0, "stage 2: emitter barrel, - raises the muzzle while ridden", [("Turn", -30, RIDDEN)])
    m("Strahlspule", "spin", Z, 0, 720, "stage 2: coil rings at the muzzle", [("Spin", 360, RIDDEN)])
    for s, t in ((-1, "L"), (1, "R")):
        m("Boosterrad_" + t, "spin", Z, *sorted((0, s * 1800)), "stage 3: compressor wheel of the booster", [("Spin", s * 250, RIDDEN), ("Spin", s * 1300, SPEED)])
        m("Boosterklappe_" + t, "turn", X, 0, 105, "stage 3: cap over the booster nozzle, + flips up on boost", [("Turn", 105, SPRINT)])
    m("Fangkrone", "spin", Y, 0, 360, "stage 4: collector prongs over the lens; turn while parked (passive intake works parked)", [("Spin", 60, PARKED), ("Spin", 20, ALWAYS)])
    for k in range(4):
        m(f"Fangblatt{k}", "turn", leaf_axis(k), -48, 0, "stage 4: dish leaf, 0 = open (parked, taking cargo), - folds it up over the lens while ridden; every leaf has its own axis", [("Turn", -46, RIDDEN)])


# ================================================================== preview and checks
def up(v):
    return (0, v, 0)


PETALS = {f"Schubklappe_{t}{k}": 24 for t in "LR" for k in range(4)}
CORES = {"Schubkern_L": (0, 0, -0.080), "Schubkern_R": (0, 0, -0.080)}
FULL = {"Ladung": up(HEAP), "Ladung_Mitte": up(HEAP / 2), "Fuellpegel_L": up(0.440), "Fuellpegel_R": up(0.440), "Ladeanzeige": tuple(DASH_V * 0.080)}
LEAVES = {f"Fangblatt{k}": -46 for k in range(4)}
OUT = {"Ladeklappe_R": 85, "Ladeklappe_L": -85, "Heckklappe": -86}
RUN = {"Gondel0": 12, "Gondel1": 12, "Gondel2": 9, "Gondel3": 9, "Traeger0": 14, "Traeger1": 14, "Traeger2": -8, "Traeger3": -8, "Zeiger": 60, "Drehzahl": 20, "Lid_L": -15, "Lid_R": -15, "Kieme_R": -30, "Kieme_L": 30,
       "Antenne0": -14, "Steuerhorn": 50, "Hebel_R": 28, "Pedal_R": 16, "Haubenklappe_L": 28, "Haubenklappe_R": 28, "Suchscheinwerfer": 26, "Strahlkopf": 40, "Strahler": -30, "Boosterklappe_L": 105, "Boosterklappe_R": 105, **PETALS, **LEAVES}
STOP = {"Gondel0": -14, "Gondel1": -14, "Gondel2": -14, "Gondel3": -14, "Traeger0": -16, "Traeger1": -16, "Traeger2": 9, "Traeger3": 9, "Steuerhorn": -60, "Lid_L": 68, "Lid_R": 68, "Strahlkopf": -60, "Hebel_L": -30, "Hebel_R": -10,
        "Pedal_L": 18, "Kieme_R": -35, "Kieme_L": 35, "Bremsklappe_R": -55, "Bremsklappe_L": 55, "Suchscheinwerfer": -28, "Zeiger": -60, "Drehzahl": -90}
PARK = {"Stuetze0": -90, "Stuetze1": -90, "Stuetze2": 90, "Stuetze3": 90, "Trittstufe_R": 90, "Trittstufe_L": -90, "Lid_L": 40, "Lid_R": 40, "Zeiger": -120, "Drehzahl": -120}
SAG = {f"Traeger{i}": up(DIVE[0] + SAGGED + PLAY) for i in range(4)}                    # everything that can add up
REBOUND = {f"Traeger{i}": up(-DIVE[1] - PLAY) for i in range(4)}
POSES = {
    "fahrt": dict(turns=RUN, slides={**CORES, **SAG, "Ladung": up(0.42), "Ladung_Mitte": up(0.21), "Fuellpegel_L": up(0.33), "Fuellpegel_R": up(0.33), "Strahlmast": up(0.26), "Ladeanzeige": tuple(DASH_V * 0.060)}),
    "bremst": dict(turns={**STOP, **LEAVES}, slides={**FULL, **SAG, "Strahlmast": up(0.26)}),
    "ausgefedert": dict(turns={**STOP, "Gondel0": 14, "Gondel1": 14, "Gondel2": 14, "Gondel3": 14}, slides=REBOUND),
    "laedt_ab": dict(turns={**PARK, **OUT, "Gondel0": 14, "Gondel1": -14, "Gondel2": 14, "Gondel3": -14}, slides={**FULL, **SAG}),
    "feder_ein": dict(turns={}, slides={f"Traeger{i}": up(DIVE[0]) for i in range(4)}),
    "feder_aus": dict(turns={}, slides={f"Traeger{i}": up(-DIVE[1]) for i in range(4)}),
    "geparkt": dict(turns=PARK, slides={"Schubkern_L": (0, 0, 0.034), "Schubkern_R": (0, 0, 0.034)}),
}
MOVING = tuple(sorted({n for p in POSES.values() for part in ("turns", "slides") for n in p[part]}))
CLEAR = [(pose, part, others) for pose in ("fahrt", "bremst", "ausgefedert", "laedt_ab", "feder_ein", "feder_aus") for part, others in (
    [(f"Gondel{i}", ("Rumpf", f"Traeger{i}", f"Stuetze{i}")) for i in range(4)] + [("Traeger0", ("Stuetze0", "Kieme_L")), ("Traeger1", ("Stuetze1", "Kieme_R")), ("Traeger2", ("Stuetze2", "Seitenbunker_L")), ("Traeger3", ("Stuetze3", "Seitenbunker_R"))]
    + [("Ladung", ("Rumpf", "Ladeklappe_L", "Ladeklappe_R", "Heckklappe", "Strahlmast")), ("Heckklappe", ("Rumpf", "Schubklappe_L0", "Schubklappe_R0", "Fuellpegel_L", "Fuellpegel_R")),
       ("Ladeklappe_R", ("Rumpf", "Booster", "Transferstrahl", "Strahlkopf", "Strahler", "Fangblatt0", "Fangblatt3", "Ladeklappe_L")), ("Strahler", ("Rumpf", "Transferstrahl")), ("Steuerhorn", ("Rumpf", "Zeiger", "Drehzahl"))])]
AUDIT_GROUPS = ({"name": "Zusammenspiel", "poses": ("fahrt", "bremst", "ausgefedert", "laedt_ab", "feder_ein", "feder_aus", "geparkt"), "parts": MOVING},)
AUDIT_ALLOW = (
    ("motion", "Ladung", "Ladung_Mitte", None, 0, "nested layers of one ore heap: the lower one slides out of the upper one like a drawer"),
    ("motion", "Ladung_Mitte", "Ladung", None, 0, "nested layers of one ore heap: the lower one slides out of the upper one like a drawer"),
    ("group", "Ladung", "Ladung_Mitte", None, 0, "nested layers of one ore heap: the lower one slides out of the upper one like a drawer"),
)

RIDER = rider_joints((0, 1.140, -0.230), (0.212, 1.413, 0.395), (0.160, 0.900, 0.480), 0.110, 8, (0.25, 1.0, 0.4), heel=-0.04)
RIDER_CLEAR = {"figure": "Yellow", "ignore": ("Pedal_*",)}
MID = (0, 1.25, -0.02)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=16, distance=9.0, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=3, distance=9.0, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=20, distance=9.0, stage=0)),
    ("oben", dict(target=MID, yaw=90, pitch=80, distance=9.4, stage=0)),
    ("bug", dict(target=MID, yaw=180, pitch=5, distance=9.0, stage=0)),
    ("cockpit", dict(eye=(1.75, 2.35, 1.75), target=(0, 1.45, -0.10), fov=42, stage=0)),
    ("ich", dict(eye=(0, 1.85, 0.0), target=(0, 1.20, 1.0), fov=70, stage=0)),
    ("nase", dict(target=(0, 0.98, 2.4), yaw=208, pitch=12, distance=4.2, stage=0)),
    ("heck", dict(target=(0, 1.20, -2.7), yaw=26, pitch=12, distance=4.4, stage=0)),
    ("traeger", dict(target=(1.15, 0.85, 1.9), yaw=-70, pitch=8, distance=3.0, stage=0)),
    ("bunker", dict(target=(0.4, 1.70, -1.9), yaw=-60, pitch=34, distance=4.4, stage=0)),
    ("ausbau", dict(target=MID, yaw=142, pitch=18, distance=9.0, stage=4)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=22, distance=9.0, stage=4)),
    ("fahrt", dict(target=MID, yaw=215, pitch=16, distance=9.0, stage=4, pose="fahrt")),
    ("laedt_ab", dict(target=MID, yaw=36, pitch=22, distance=9.4, stage=1, pose="laedt_ab")),
    ("bremst", dict(target=MID, yaw=-60, pitch=14, distance=9.0, stage=4, pose="bremst")),
    ("geparkt", dict(target=MID, yaw=232, pitch=8, distance=9.0, stage=0, pose="geparkt")),
    ("fahrer", dict(target=(0, 1.55, 0.0), yaw=-118, pitch=10, distance=5.4, stage=0, dummy=True)),
    ("unten", dict(target=(0, 0.80, 0), eye=(3.8, 0.12, 4.8), fov=40, stage=0)),
    ) + tuple((f"feder_{place}_{state}", dict(view, stage=0, pose=pose)) for state, pose in (("ruhe", None), ("ein", "feder_ein"), ("aus", "feder_aus")) for place, view in (
        ("seite", dict(target=MID, yaw=-90, pitch=3, distance=9.0)),
        ("vorn", dict(target=(1.15, 0.85, 2.05), yaw=-118, pitch=5, distance=2.7)),
        ("hinten", dict(target=(1.15, 0.85, -2.02), yaw=-62, pitch=8, distance=2.7)),
        ("fern", dict(target=MID, yaw=-130, pitch=8, distance=11.0)))) + (
    ("feder_lenkt", dict(target=(1.15, 0.85, 2.05), yaw=-118, pitch=5, distance=2.7, stage=0, pose="bremst")),
    ("lod1", dict(target=MID, yaw=142, pitch=18, distance=9.0, stage=4, level=1)),
    ("lod2", dict(target=MID, yaw=142, pitch=18, distance=9.0, stage=4, level=2)),
    ("lod1_hinten", dict(target=MID, yaw=38, pitch=20, distance=9.0, stage=4, level=1)),
    ("lod2_seite", dict(target=MID, yaw=-90, pitch=6, distance=9.0, stage=0, level=2)),
)
# The sprung body: heavy, a slow swing that dies soon
SUSPENSION = dict(frequency=1.4, damping=0.40, heave=0.070, pitch=2.0, roll=2.6, dive=1.3, lean=1.8)
# Numbers the game needs besides the motion table
RIG = {"groundClearance": 0.293, "strutFootY": 0.007, "petals": 4, "nozzles": 2, "needleZero": -120, "needleFull": 120, "seat": [0, 1.14, -0.23], "eye": [0, 1.85, 0],
       "yokeAxis": [round(c, 4) for c in YOKE_AXIS], "dialAxis": [round(c, 4) for c in GAUGE_AXIS], "oreRise": HEAP,
       "stages": {"1": "Seitenbunker_L/R: more hold", "2": "Transferstrahl: beam", "3": "Booster: hold and speed", "4": "Fangschale: passive intake while parked"}}
