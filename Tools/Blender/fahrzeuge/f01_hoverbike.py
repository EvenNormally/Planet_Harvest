"""f01 hover bike (HoverBike): a long, low cafe racer slung between two hover cushions.

Concept
  Silhouette  A welded steel tube frame carries everything and stays visible: the round-finned V-twin hangs in it, the short
              tank and the racing hump sit on it, a wedge nose with two barrel lamps is bolted to the steering head. Air between
              the volumes (neck, engine bay, below the hump) instead of one slab. The rear end is an exposed jet barrel with a
              V-tail above it. Two fork legs stand up beside the nose, open coil springs over chrome stanchions carry the
              front cushion; a coil-over with a gas bottle leans on the right arm of the swing arm.
  Materials   bare steel on the armour, cast iron on engine, fork and cushions, dark iron tubes; orange only on lids, valve
              covers, buffers, grips and edges one must not touch; amber lamps, red tail light, cyan wherever power flows
              (coil gaps of the cushions, light rings, crank case eye, jet).
  Family      f01_familie.py: the cushion, the barrel lamp and the nozzle are shared with f02_hoverhauler.py.

Animations and their signals (Vehicles/VehicleRig.cs)
  Always      rotors and light rings turn slowly, aerial trembles
  Travel0/1   suspension: the fork slides into its springs, the swing arm works against its shock, the rear cushion stays level
  Ridden      rotors spin up, crank wheel idles, radiator fan runs, fork breathes, petals crack open
  Parked      stands swing down, pegs fold up, lamp lids droop, flame core drawn into the jet
  Speed       radiator shutters open, windscreen rises on its two posts, needle, aerial bends, turbo wheels
  Steer       handlebar leads, fork follows; nose vanes and tail flaps bank against each other
  Throttle    both cushions tip forward, intake butterflies open, crank wheel and turbine race, petals open
  Brake       cushions tip back, both levers, tail flaps up as air brakes, nose vanes down, blow-off valves (stage 1)
  Boost       petals wide, flame core out, lids wide open, windscreen fully up, booster caps flip up (stage 3)
  Unload      lids of the saddlebags (stage 2) (VehicleBay: the hold shrinks)
Stage parts: Turbo (1), Satteltasche_L/R (2), Sprintmodul (3).

Unity space, metres, z = driving direction, ground = y 0 (the cushions stay 0.38 m above it). Conventions: fahrzeug_kit.py.
The game has no rider pose: the crew figure stands upright in the origin and the first-person eye is at (0, 1.85, 0). The
saddle is placed so that a SEATED rider has his eyes near there; RIDER_CLEAR keeps the room of the seated figure free.
"""
import math

from mathutils import Vector

from f01_familie import (Tool, barrel_lamp, barrel_lid, coil_over, cushion, feel, level_frame, light_ring, mir, petal, petal_axis, petal_dir, rider_joints, rotor, side_frame)
from fahrzeug_kit import Hull, X, Y, Z, axis_frame, bone_frame, fan, monotone, patch, shell, trs

NAME = "HoverBike"
CATEGORY = "Vehicles"
DESCRIPTION = "Schwebe-Bike: Rohrrahmen mit V-Zweizylinder zwischen zwei Spulenkissen, Keilnase mit Walzenscheinwerfern, offene Schubduese mit V-Leitwerk. Ausbau: Turbo, Satteltaschen, Sprintmodul. Pivot = Boden."
SIZE = 2.7
OLD_SIZE = (0.998, 1.120, 2.570)
BUDGET = (38500, 13400, 3050)
AO_REACH = 0.20
PARTS = ("Schweber0", "Schweber1", "Lenker", "Lenkgabel", "Satteltasche_L", "Satteltasche_R", "Turbo", "Sprintmodul")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Hand_L", "Hand_R", "Fuss_L", "Fuss_R", "Schubpunkt", "Schwebepunkt0", "Schwebepunkt1", "Lichtpunkt",
           "Turbopunkt_L", "Turbopunkt_R", "Sprintpunkt_L", "Sprintpunkt_R")

# ------------------------------------------------------------------ dimensions
STEER = Vector((0, 0.800, 0.440))                       # steering axis (vertical)
HEAD = Vector((0, 1.215, 0.440))                        # handlebar clamp, on the same axis
FRONT, REAR = Vector((0, 0.490, 0.800)), Vector((0, 0.490, -0.790))
AX = 0.480                                              # gimbal joints left and right
YOKE_Y = 0.798                                          # middle of the fork bridge
DIVE = (0.080, 0.060)                                   # travel of either cushion, in and out
PLAY = 0.004                                            # breathing of the fork on top of that
LEG = (0.945, 0.535)                                    # strut of a fork leg: height of its joints
ARM = Vector((0, 0.610, -0.270))                        # pivot of the swing arm
JET = Vector((0, 0.935, -1.085))                        # hinge plane of the jet petals
PETAL_R = 0.114
GRIP = Vector((0.365, 1.270, 0.330))                    # middle of the right grip
EYE = Vector((0.092, 0.945, 0.952))                     # right barrel lamp, its lid turns about the same axis
PEG = Vector((0.200, 0.520, -0.150))
STAND = Vector((0.176, 0.452, 0.120))
SQUAT = (8.8, -6.6)                                     # swing arm for the same travel at the rear cushion (degrees)
SHOCK = Vector((0.300, 0.930, -0.430)), Vector((0.405, 0.602, -0.555))      # rear shock: joint on the frame, joint on the right arm
GILL = Vector((0.176, 0.610, 0.318))                    # front edge of the radiator shutter
CRANK = Vector((0, 0.556, -0.010))
BELL = Vector((0.118, 0.862, 0.0))                      # butterfly in the intake bell
VANE = Vector((0.188, 0.905, 0.800))                    # nose vane
NACELLE = Vector((0.292, 0.955, 0.560))
SCREEN = Vector((0, 1.112, 0.716))                      # windscreen, slides along SCREEN_D
SCREEN_D = Vector((0, 0.860, -0.510)).normalized()
AERIAL = Vector((-0.136, 1.090, -0.650))
FIN_A = 50.0                                            # the V-tail stands this steep
FIN = Vector((0.112, 1.085, -1.030))                    # foot of the right fin at the flap hinge
BOOST = Vector((0.072, 1.168, -0.900))                  # right booster of stage 3

# z, top, waist, bottom, half width, exponent above and below the waist
TANK = Hull([(-0.070, 1.078, 1.030, 0.990, 0.050, 2.2, 2.2), (0.010, 1.116, 1.042, 0.972, 0.100, 2.4, 2.4), (0.120, 1.166, 1.058, 0.956, 0.172, 2.8, 2.6),
             (0.230, 1.190, 1.068, 0.952, 0.202, 3.0, 2.6), (0.320, 1.180, 1.068, 0.956, 0.188, 2.8, 2.6), (0.378, 1.146, 1.060, 0.968, 0.146, 2.6, 2.4)])
NOSE = Hull([(0.500, 1.112, 1.000, 0.900, 0.112, 2.8, 2.6), (0.580, 1.128, 0.996, 0.862, 0.160, 3.0, 2.8), (0.720, 1.092, 0.978, 0.842, 0.182, 3.2, 3.0),
             (0.840, 1.036, 0.958, 0.846, 0.178, 3.4, 3.0), (0.880, 1.014, 0.950, 0.852, 0.172, 3.4, 3.0)])
TAIL = Hull([(-1.010, 1.108, 1.058, 1.010, 0.112, 4.0, 3.0), (-0.880, 1.106, 1.052, 0.985, 0.146, 4.0, 3.0), (-0.640, 1.096, 1.042, 0.975, 0.156, 4.0, 3.0),
             (-0.420, 1.060, 1.014, 0.962, 0.138, 3.4, 3.0), (-0.330, 1.030, 1.000, 0.968, 0.106, 3.0, 3.0)])
HUMP = Hull([(-0.716, 1.112, 1.088, 1.060, 0.060, 2.4, 2.4), (-0.660, 1.176, 1.090, 1.050, 0.100, 2.6, 2.4), (-0.570, 1.222, 1.090, 1.040, 0.128, 2.8, 2.4),
             (-0.480, 1.214, 1.086, 1.030, 0.134, 2.8, 2.4), (-0.430, 1.170, 1.080, 1.030, 0.120, 2.8, 2.4)])


def on(hull, z, a, off=0.0, s=1):
    """Local frame on a hull: u = forward, v = round the section, w = outward; s = -1: the left side."""
    m = hull.frame(z, a, off)
    if s > 0:
        return m
    f = lambda w: Vector((-w.x, w.y, w.z))
    return bone_frame(f(m.translation), f(m.col[0].to_3d()), f(m.col[1].to_3d()), f(m.col[2].to_3d()))


# ================================================================== frame and body
def frame(r, body):
    """Tube frame: steering head, two upper and two lower tubes with their diagonals, seat stays."""
    b = Tool(body)
    b.tube((0, 0.858, STEER.z), (0, 1.176, STEER.z), 0.050, "cast", 18, chamfer=0, lv=2)
    b.ring((0, 0, STEER.z), Y, 0.0470, 0.0560, 0.830, 0.880, "steel_shade", 20, 0.0, lv=0)
    b.band((0, 0, STEER.z), Y, 0.050, 0.061, 1.140, 1.164, "steel_shade", 20, lv=0)
    b.band((0, 0, STEER.z), Y, 0.050, 0.0545, 0.975, 0.990, "safety", 20, lv=0)
    r1, r2 = 0.0160, 0.0115
    for s in (-1, 1):
        b.pipe([(s * 0.030, 1.010, 0.430), (s * 0.158, 0.930, 0.262), (s * 0.166, 0.914, -0.020), (s * 0.138, 0.970, -0.330), (s * 0.090, 1.020, -0.430)], r1, "iron", 0.06, 7, lv=2, steps=2)
        b.pipe([(s * 0.030, 0.868, 0.430), (s * 0.166, 0.770, 0.246), (s * 0.178, 0.690, -0.020), (s * 0.168, 0.619, -0.248)], r1, "iron", 0.06, 7, lv=2, steps=2)
        for a, c in (((0.158, 0.930, 0.262), (0.1735, 0.724, 0.092)), ((0.1737, 0.720, 0.072), (0.165, 0.919, -0.018)), ((0.163, 0.921, -0.050), (0.1735, 0.655, -0.146)),
                     ((0.1725, 0.646, -0.172), (0.148, 0.955, -0.236)), ((0.176, 0.625, -0.262), (0.132, 0.988, -0.402))):
            b.pipe([mir(a, s), mir(c, s)], r2, "iron", n=6, lv=1)
        # welded gussets at the steering head
        b.girder([(s * 0.036, 0.938, 0.418, 0.012, 0.150), (s * 0.086, 0.868, 0.350, 0.012, 0.060)], "cast", up=Y, lv=1)
    for y, z, w in ((0.927, -0.092, 0.318), (0.766, 0.230, 0.326)):
        b.tube((-w / 2, y, z), (w / 2, y, z), r2, "iron", 8, lv=0)
    # swing arm bearing across the frame, engine carriers
    b.tube((-0.1915, ARM.y, ARM.z), (0.1915, ARM.y, ARM.z), 0.037, "cast_dark", 16, lv=2)
    for s in (-1, 1):
        b.band((0, ARM.y, ARM.z), (s, 0, 0), 0.037, 0.050, 0.150, 0.187, "cast", 16, lv=0)


def tank(r, body):
    """Short tank: steel shoulders round a dark core, orange spine with filler cap, rubber where the knees grip."""
    TANK.core(body, 0.012, 0.378, 0.0, "cast_dark" if r.lod < 2 else "steel_plate", 7, 16 if r.lod < 1 else 26)
    skin = TANK.skin
    skin(body, 0.020, 0.346, 66, 114, "safety", 0.015, corner=0.034, slant=(0.0, 0.0), mirror=False, res=0.08)
    skin(body, 0.030, 0.352, 3, 60, "steel_plate", (0.013, 0.020, 0)[r.lod], corner=0.040, slant=(-0.030, -0.020), res=(0.075, 0.034, 0)[r.lod], lv=1)
    skin(body, 0.040, 0.300, -54, -6, "steel_shade", 0.015, corner=0.030, res=0.08, lv=0)
    b = Tool(body)
    for s in (-1, 1):
        # knee pad: three rubber ribs on a dark plate
        for i in range(4):
            Tool(body, on(TANK, 0.090 + i * 0.032, 20 - 1.5 * i, 0.0125, s)).box((0, 0, 0.002), (0.018, 0.084, 0.012), "rubber", bevel=0.003, lv=0)
        Tool(body, on(TANK, 0.268, 24, 0.0130, s)).lamp((0, 0, 0), (0.070, 0.020, 0.006), rim=0.007, lv=0)
        for z, a in ((0.062, 50), (0.320, 50), (0.326, 9)):
            Tool(body, on(TANK, z, a, 0.0125, s)).rivet((0, 0, 0), Z, 0.0085)
    f = Tool(body, on(TANK, 0.205, 90, 0.0105))
    f.lathe((0, 0, 0), Z, [(0.050, -0.022), (0.050, 0.006), (0.044, 0.012), (0.036, 0.012), (0.034, 0.007), (0, 0.007)], "cast", 20, lv=0)
    f.box((0, 0, 0.013), (0.054, 0.012, 0.012), "steel_plate", bevel=0.003, lv=0)


def nose(r, body):
    """Wedge nose on the steering head: steel hood, two cheeks reaching past the barrel lamps, a jaw below."""
    b = Tool(body)
    b.box((0, 0.985, 0.498), (0.070, 0.180, 0.070), "cast", bevel=0.010, lv=2)
    NOSE.core(body, 0.500, 0.880, 0.0, "cast_dark" if r.lod < 2 else "steel_plate", 7, 16)
    skin = NOSE.skin
    skin(body, 0.530, 0.866, 98.5, 150, "steel_plate", 0.016 if r.lod == 0 else 0.022, 0.014 if r.lod == 0 else 0.026, corner=0.030, slant=(0.0, 0.0), res=0.075, lv=1)
    skin(body, 0.526, 0.758, -34, 24, "steel_shade", 0.012, corner=0.034, slant=(0.030, 0.0), res=0.08, lv=0)
    for s in (-1, 1):
        side = Tool(body, side_frame(s * 0.178, s))
        # cheek: thick plate with a window, reaches forward beside the lamp
        side.plate([(0.780, 0.866), (0.772, 0.990), (0.846, 1.030), (0.930, 1.018), (0.996, 0.968), (1.006, 0.926), (0.964, 0.866)], -0.018 if r.lod < 2 else -0.034, 0.008, "steel_plate", 0.007, 2, lv=2)
        side.box((0.900, 0.996, 0.010), (0.080, 0.014, 0.008), "glow_cyan", (0, 0, -9), 0, lv=1)
        for z, y in ((0.800, 0.978), (0.952, 0.884)):
            side.nut((z, y, 0.007), Z, 0.0095)
        for i in range(3):
            Tool(body, on(NOSE, 0.612 + i * 0.044, 1, 0.011, s)).box((0, 0, 0), (0.016, 0.088, 0.014), "vent", (0, 0, -14), 0.0, lv=0)
        Tool(body, on(NOSE, 0.600, 60, 0.0100, s)).rivet((0, 0, 0), Z, 0.0085)
        Tool(body, on(NOSE, 0.836, 50, 0.012, s)).rivet((0, 0, 0), Z, 0.0085)
        barrel_lamp(b, mir(EYE, s), 0.118, 0.050)
    # bone between the lamps, jaw
    bone = Tool(body, side_frame(0))
    bone.plate([(0.850, 0.878), (0.850, 1.028), (0.918, 1.040), (0.990, 1.006), (1.026, 0.950), (1.014, 0.900), (0.970, 0.872)], -0.019, 0.019, "steel_shade", 0.007, 2, lv=2)
    b.box((0, 0.952, 1.0235), (0.014, 0.070, 0.012), "glow_cyan", (-6, 0, 0), 0, lv=1)
    b.girder([(-0.172, 0.862, 0.892, 0.030, 0.040), (-0.128, 0.858, 0.972, 0.030, 0.040), (-0.070, 0.854, 1.014, 0.032, 0.042), (0.070, 0.854, 1.014, 0.032, 0.042),
              (0.128, 0.858, 0.972, 0.030, 0.040), (0.172, 0.862, 0.892, 0.030, 0.040)], "safety", lv=2, bevel=0.005)
    for x in (-0.045, 0.045):
        b.nut((x, 0.854, 1.029), Z, 0.0085)


GAUGE_AXIS = tuple((Vector((0, 1.85, 0.0)) - Vector((0, 1.205, 0.590))).normalized())


def gauge_frame():
    """Dashboard frame: x = rider's right, y = up the panel, z = out of the panel towards his eyes."""
    w = Vector(GAUGE_AXIS)
    return bone_frame((0, 1.205, 0.590), (1, 0, 0), (0, -w.z, w.y), w)


def cockpit(r, body):
    """Instrument tower behind the screen: one big dial, two display strips, toggles; the posts of the windscreen."""
    b = Tool(body)
    g = Tool(body, gauge_frame())
    b.girder([(0, 1.090, 0.600, 0.090, 0.060), (0, 1.170, 0.622, 0.074, 0.050)], "cast", up=Z, lv=1)
    g.lathe((0, 0, 0), Z, [(0, -0.062), (0.040, -0.062), (0.066, -0.040), (0.072, -0.014), (0.072, 0.016), (0.066, 0.022), (0.057, 0.022), (0.055, 0.006)], "cast", 26, lv=1)
    g.lathe((0, 0, 0), Z, [(0.0562, 0.0085), (0, 0.0085)], "dial", 26, lv=1)
    g.torus((0, 0, 0.0215), Z, 0.0615, 0.0042, "safety", 24, 4, lv=0)
    for k in range(9):
        a = math.radians(210 - 30 * k)
        g.sub(trs((math.cos(a) * 0.045, math.sin(a) * 0.045, 0.0095), (0, 0, 210 - 30 * k))).box((0, 0, 0), (0.012, 0.0045, 0.004), "glow_red" if k > 6 else "glow_cyan", bevel=0, lv=0)
    for s in (-1, 1):
        wing = [(s * x, y) for x, y in ((0.060, -0.034), (0.128, -0.030), (0.142, -0.014), (0.138, 0.026), (0.122, 0.040), (0.060, 0.044))]
        g.plate(wing, -0.030, 0.002, "cast_dark", 0.005, 2, lv=1)
        for i in range(4):
            g.box((s * 0.104, -0.014 + i * 0.0125, 0.003), (0.040 - 0.004 * i, 0.007, 0.005), ("glow_cyan" if i < 3 else "glow_amber") if s > 0 else "glow_mint", bevel=0, lv=0)
        # posts of the windscreen with their feet on the hood
        foot = Vector((s * 0.098, SCREEN.y, SCREEN.z - 0.022))
        b.tube(foot - SCREEN_D * 0.060, foot + SCREEN_D * 0.170, 0.0085, "chrome", 10, open=1, lv=1)
        b.tube(foot - SCREEN_D * 0.050, foot - SCREEN_D * 0.004, 0.017, "cast", 12, lv=0)
        b.hose([(s * 0.040, 1.150, 0.628), (s * 0.052, 1.120, 0.590), (s * 0.046, 1.080, 0.552)], 0.0070, n=6, lv=0)


def windscreen(r, g):
    """Smoked screen in a steel shoe; two sleeves ride on the posts."""
    b = Tool(g)
    side, n = Vector((1, 0, 0)), Vector((0, -SCREEN_D.z, SCREEN_D.y))

    def fn(u, v):
        x = (u - 0.5) * (0.330 - 0.090 * v * v)
        p = SCREEN + n * (0.020 - 2.3 * x * x) + side * x + SCREEN_D * (0.002 + 0.215 * v)
        return p, (n + side * 4.6 * x).normalized()
    patch(g, fn, 10, 4, 0.0065, "visor")
    for v0, v1, t, color, lv in ((-0.03, 0.10, 0.0190, "steel_plate", 1), (0.965, 1.02, 0.0125, "safety", 1)):
        patch(g, lambda u, v, v0=v0, v1=v1: fn(-0.012 + 1.024 * u, v0 + (v1 - v0) * v), 10, 1, t, color, lv=lv)
    for s in (-1, 1):
        foot = Vector((s * 0.098, SCREEN.y, SCREEN.z - 0.022))
        m = foot + SCREEN_D * 0.052
        b.ring(m, SCREEN_D, 0.0108, 0.0185, -0.020, 0.020, "steel_shade", 8, 0.0, lv=0)
        b.box(m + n * 0.016, (0.016, 0.020, 0.018), "steel_shade", (30.7, 0, 0), 0, lv=0)


SEAT = ((-0.432, 1.142, 0.142), (-0.340, 1.117, 0.130), (-0.230, 1.107, 0.104), (-0.060, 1.106, 0.092), (0.034, 1.120, 0.086))      # z, top, half width


def saddle(r, body):
    """Tuck-and-roll seat on a dark pan, racing hump with an orange stripe behind it."""
    b, lod = Tool(body), r.lod
    b.girder([(0, 1.004, -0.370, 0.150, 0.050), (0, 0.990, -0.120, 0.120, 0.050), (0, 1.006, 0.016, 0.100, 0.050)], "cast_dark", lv=1)      # pan
    # one cushion quilted into rolls: every roll is three sections, valley - crown - crown
    line, rolls = monotone(SEAT), (8, 5, 1)[lod]
    shape = ((0.70, -0.100), (1.0, -0.050), (0.90, -0.020), (0.56, -0.004), (0.0, 0.0)) if lod == 0 else ((0.94, -0.095), (0.90, -0.018), (0.45, 0.0)) if lod == 1 else ((0.94, -0.095), (0.70, 0.0))
    sections, z0, z1 = [], SEAT[0][0], SEAT[-1][0]
    for i in range(rolls * 3 + 1) if lod < 2 else (0, 1, 3):
        z = z0 + (z1 - z0) * i / (rolls * 3)
        top, w = line(z)
        dent = 0.0085 if i % 3 == 0 and lod < 2 else 0.0
        right = [(w * u - dent * 0.55 * min(1, 1.4 * u), top + h - dent * (1 - u * 0.6)) for u, h in shape]
        sections.append([(x, y, z) for x, y in right] + [(-x, y, z) for x, y in reversed(right) if x > 1e-6])
    b.loft(sections, "leather", 0, lv=2)
    HUMP.core(body, -0.716, -0.430, 0.0, "steel_plate", 8, 18)
    HUMP.skin(body, -0.680, -0.500, 70, 110, "safety", 0.011, corner=0.016, bevel=0.003, mirror=False, res=0.07, lv=0)
    for s in (-1, 1):                                   # side light and grab rail
        Tool(body, on(HUMP, -0.560, 26, 0.0, s)).lamp((0, 0, 0.001), (0.090, 0.016, 0.006), rim=0.006, lv=0)
        b.pipe([(s * 0.130, 1.050, -0.470), (s * 0.186, 1.086, -0.500), (s * 0.186, 1.110, -0.640), (s * 0.132, 1.076, -0.690)], 0.0105, "safety", 0.04, 6, lv=1, steps=2)
    b.box((0, 1.150, -0.432), (0.190, 0.080, 0.030), "leather", (-14, 0, 0), 0.010, 2, lv=1)        # back pad


# ================================================================== engine
def engine(r, body):
    """V-twin with round fins hanging in the tubes: crank case, two cylinders, intake bells, exhausts into the jet."""
    b, lod = Tool(body), r.lod
    side = Tool(body, side_frame(0))
    case = [(-0.246, 0.560), (-0.214, 0.496), (-0.150, 0.462), (0.120, 0.462), (0.192, 0.506), (0.200, 0.600), (0.140, 0.668), (-0.170, 0.668), (-0.246, 0.622)]
    side.plate(case, -0.108, 0.108, "cast", 0.012, 2, lv=2)
    side.plate([(z * 0.86 - 0.002, 0.566 + (y - 0.566) * 0.84) for z, y in case], -0.121, 0.121, "cast_dark", 0.006, 1, lv=1)
    for i in range(5):                                  # ribs of the oil pan
        b.box((0, 0.457, -0.128 + i * 0.054), (0.170, 0.024, 0.018), "cast_dark", bevel=0.004, lv=0)
    b.nut((0, 0.462, -0.101), (0, -1, 0), 0.012)
    for t, sign in ((32, 1), (-32, -1)):
        c = Tool(body, trs((0, 0.600, sign * 0.065), (t, 0, 0)))
        fins = [(0.066, 0.040)]
        for i in range(4):
            y = 0.096 + i * 0.0320
            fins += [(0.066, y), (0.0935 - 0.0015 * i, y + 0.003), (0.0935 - 0.0015 * i, y + 0.012), (0.066, y + 0.015)]
        c.lathe((0, 0, 0), Y, fins + [(0.066, 0.232)] if lod == 0 else [(0.088, 0.004), (0.090, 0.232), (0, 0.232)] if lod == 1 else [(0.088, 0.004), (0.090, 0.270), (0, 0.270)], "steel_shade", 16, lv=2)
        c.box((0, 0.248, 0), (0.186, 0.050, 0.136), "steel_plate", bevel=0.010, lv=1)
        c.box((0, 0.290, 0), (0.164, 0.044, 0.112), "safety", bevel=0.013, seg=2, lv=2)
        for i in range(2):
            c.box((0, 0.313, -0.018 + i * 0.036), (0.118, 0.010, 0.010), "cast_dark", bevel=0.002, lv=0)
        for sx in (-1, 1):
            for z in (-0.050, 0.050):
                c.nut((sx * 0.077, 0.272, z), Y, 0.0085)
    # crank wheel housing on both sides, open ring with three arms
    for s in (-1, 1):
        e = (s, 0, 0)
        b.lathe(CRANK, e, [(0.093, 0.100), (0.096, 0.134), (0.091, 0.146), (0.076, 0.146), (0.072, 0.112)], "steel_plate", 24, lv=1)
        b.lathe(CRANK, e, [(0.082, 0.1235), (0.0, 0.1235)], "vent", 26, lv=1)
        b.ring(CRANK, e, 0.052, 0.060, 0.118, 0.1275, "glow_cyan", 24, 0.0, lv=0)
        for k in range(4):
            a = math.radians(45 + 90 * k)
            b.nut(CRANK + Vector((s * 0.1455, math.sin(a) * 0.0845, math.cos(a) * 0.0845)), e, 0.0068)
        # carriers: engine to frame, foot peg, stand
        b.box((s * 0.148, 0.520, PEG.z), (0.088, 0.060, 0.070), "cast_dark", bevel=0.010, lv=1)
        b.box((s * 0.130, 0.480, STAND.z), (0.074, 0.056, 0.070), "cast_dark", bevel=0.008, lv=1)
        b.box((s * 0.142, 0.676, 0.080), (0.080, 0.028, 0.050), "cast", (0, 0, s * 12), 0.006, lv=0)
        # intake bell from the air box between the heads
        c = (s * 1.0, 0, 0)
        o = Vector((0, BELL.y, BELL.z))
        b.lathe(o, c, [(0.046, 0.048), (0.046, 0.086), (0.060, 0.136), (0.054, 0.136), (0.041, 0.096), (0.041, 0.072)], "chrome", 18, lv=1)
        b.lathe(o, c, [(0.0435, 0.0740), (0.0, 0.0740)], "vent", 18, lv=1)
        # exhausts: front cylinder round the outside, rear one straight into the jet
        b.pipe([(s * 0.089, 0.800, 0.196), (s * 0.128, 0.796, 0.186), (s * 0.1315, 0.732, 0.086), (s * 0.1315, 0.716, -0.110), (s * 0.128, 0.790, -0.300), (s * 0.086, 0.905, -0.520), (s * 0.070, 0.915, -0.660)],
               0.0190, "chrome", 0.06, 7, lv=1, steps=2)
        b.pipe([(s * 0.040, 0.790, -0.215), (s * 0.052, 0.800, -0.330), (s * 0.046, 0.870, -0.500), (s * 0.036, 0.900, -0.660)], 0.0190, "chrome", 0.06, 7, lv=1, steps=2)
        b.band((s * 0.1315, 0.7242, -0.010), (0, -0.0816, -1), 0.0190, 0.0240, -0.007, 0.007, "cast", 12, lv=0)
        # plug leads
        b.hose([(s * 0.100, 0.812, 0.196 + 0.006), (s * 0.122, 0.850, 0.150), (s * 0.090, 0.876, 0.060)], 0.0060, n=5, lv=0)
    b.box((0, BELL.y, 0), (0.114, 0.104, 0.104), "cast", bevel=0.012, lv=1)
    b.box((0, BELL.y + 0.0515, 0), (0.060, 0.013, 0.060), "steel_shade", bevel=0, lv=0)
    for z in (-1, 1):                                   # manifolds from the air box down to the heads
        b.tube((0, 0.850, z * 0.036), (0, 0.808, z * 0.140), 0.026, "cast", 12, open=3, lv=1)
    # radiator in front of the crank case
    b.box((0, 0.612, 0.238), (0.300, 0.206, 0.090), "cast_dark", bevel=0.010, lv=2)
    for s in (-1, 1):
        b.box((s * 0.160, 0.612, 0.252), (0.036, 0.214, 0.078), "steel_shade", bevel=0.010, seg=2, lv=1)
        b.box((s * 0.060, 0.690, 0.205), (0.040, 0.030, 0.070), "cast", bevel=0.006, lv=1)
        for i in range(4):
            b.box((s * 0.118, 0.546 + i * 0.044, 0.285), (0.046, 0.020, 0.012), "glow_cyan" if i in (1, 2) else "vent", bevel=0, lv=0)
        b.hose([(s * 0.100, 0.520, 0.236), (s * 0.104, 0.492, 0.216), (s * 0.090, 0.500, 0.160)], 0.014, n=6, lv=0)
    b.ring((0, 0.612, 0.282), Z, 0.080, 0.092, -0.006, 0.026, "steel_shade", 24, 0.0, lv=1)
    b.lathe((0, 0.612, 0.282), Z, [(0.083, 0.0025), (0, 0.0025)], "vent", 26, lv=1)


# ================================================================== tail
def tail(r, body):
    """Exposed jet barrel under a thin tail, fuel ring, straps, V-tail, tail light."""
    b = Tool(body)
    c = Vector((0, JET.y, 0))
    rows = [(0.098, 0.630, "cast_dark"), (0.122, 0.640, "cast"), (0.128, 0.660, "steel_plate"), (0.128, 0.770, "cast"), (0.138, 0.782, "cast"), (0.138, 0.800, "cast_dark"), (0.130, 0.808, "steel_shade"),
            (0.130, 0.960, "cast"), (0.142, 0.978, "cast"), (0.142, 1.064, "cast_dark"), (0.134, 1.070, "cast_dark"), (0.106, 1.070, "vent"), (0.102, 0.980, "vent")]
    shell(body, c, (0, 0, -1), [rows, [rows[i] for i in (0, 1, 2, 3, 6, 7, 8, 9, 11)], [rows[i] for i in (0, 2, 7, 8, 10, 11)]][r.lod], 32)
    b.lathe(c, Z, [(0.106, -0.640), (0.096, -0.606), (0.060, -0.584), (0, -0.578)], "cast", 24, lv=2)
    b.lathe(c, (0, 0, -1), [(0.112, 1.004), (0, 1.004)], "vent", 24, lv=2)
    b.torus(Vector((0, JET.y, -0.725)), Z, 0.1340, 0.0085, "chrome", 26, 4, lv=0)
    for k in range(8 if r.lod == 0 else 0):
        a = math.radians(-157.5 + 45 * k)
        d = Vector((math.cos(a), math.sin(a), 0))
        if d.y > 0.9:
            continue
        b.tube(c + d * 0.1330 + Vector((0, 0, -0.722)), c + d * 0.1290 + Vector((0, 0, -0.774)), 0.0070, "safety", 6, lv=0)
        b.nut(c + d * 0.1415 + Vector((0, 0, -1.020)), d, 0.0080)
        m = bone_frame(c + d * 0.1295 + Vector((0, 0, -0.884)), Vector((-d.y, d.x, 0)), Z, d)
        Tool(body, m).box((0, 0, 0), (0.026, 0.096, 0.010), "vent", bevel=0, lv=0)
    for s in (-1, 1):                                   # carriers of the barrel
        b.pipe([(s * 0.176, 0.625, -0.262), (s * 0.150, 0.780, -0.480), (s * 0.112, 0.880, -0.690)], 0.0125, "iron", 0.05, 6, lv=0)
    # tail: dark core, steel flanks, deck
    TAIL.core(body, -1.010, -0.330, 0.0, "cast_dark" if r.lod < 2 else "steel_plate", 6, 16)
    TAIL.skin(body, -0.960, -0.430, -14, 44, "steel_plate", 0.010, 0.014 if r.lod == 0 else 0.026, corner=0.022, slant=(0.0, -0.030), res=0.09, lv=1)
    b.box((0, 1.103, -0.870), (0.170, 0.016, 0.230), "cast", bevel=0.005, lv=1)
    for s in (-1, 1):
        b.box((s * 0.050, 1.108, -0.870), (0.026, 0.018, 0.200), "steel_shade", bevel=0.004, lv=1)     # rails of the sprint module
        for z in (-0.900, -0.500):
            Tool(body, on(TAIL, z, 14, 0.0070, s)).rivet((0, 0, 0), Z, 0.0085)
        Tool(body, on(TAIL, -0.700, 16, 0.0100, s)).lamp((0, 0, 0), (0.200, 0.018, 0.006), rim=0.007, lv=1)
        # fixed fin of the V-tail
        f = Tool(body, fin_frame(s))
        f.plate([(0.170, -0.010), (0.160, 0.020), (0.052, 0.262), (0.010, 0.262), (0.010, -0.010)], -0.010, 0.010, "steel_plate", 0.005, 1, lv=2)
        f.plate([(0.050, 0.232), (0.066, 0.268), (0.006, 0.268), (0.006, 0.232)], -0.0150, 0.0150, "safety", 0.004, 1, lv=1)
        f.box((0.080, 0.090, 0), (0.030, 0.090, 0.0280), "cast_dark", (0, 0, 24), 0.004, lv=0)
        f.box((0.080, 0.090, 0), (0.012, 0.070, 0.0320), "glow_cyan", (0, 0, 24), 0, lv=0)
        for v in (0.030, 0.130, 0.225):
            f.tube((0, v, 0), (0, v + 0.022, 0), 0.0115, "cast", 10, lv=0)
    b.box((0, 1.0890, -1.004), (0.150, 0.020, 0.030), "cast_dark", bevel=0, lv=1)
    b.box((0, 1.0890, -1.014), (0.126, 0.012, 0.022), "glow_red", bevel=0, lv=1)
    b.tube(AERIAL - Vector((0, 0.030, 0)), AERIAL + Vector((0, 0.006, 0)), 0.0165, "cast", 12, 0.014, open=1, lv=1)


def fin_dir(s):
    a = math.radians(FIN_A)
    return Vector((s * math.cos(a), math.sin(a), 0))


def fin_frame(s):
    """x = forward from the hinge line, y = up the fin, z = its outer face."""
    d = fin_dir(s)
    return bone_frame(mir(FIN, s), Z, d, Vector((d.y * s, -d.x * s, 0)))


# ================================================================== running gear
def fork(r, g):
    """Steering stem, bridge over the front cushion, two legs whose stanchions run in the sliders of the Tauchgabel."""
    b = Tool(g)
    b.tube((0, 0.790, STEER.z), (0, 0.866, STEER.z), 0.0420, "cast_dark", 18, open=1, lv=1)
    b.box((0, YOKE_Y + 0.002, 0.446), (0.150, 0.044, 0.120), "cast", bevel=0.012, seg=2, lv=2)
    for s in (-1, 1):
        b.girder([(s * 0.050, YOKE_Y, 0.446, 0.090, 0.032), (s * 0.200, YOKE_Y, 0.466, 0.084, 0.040), (s * 0.392, YOKE_Y, 0.640, 0.074, 0.040), (s * AX, YOKE_Y, 0.770, 0.066, 0.040)], "steel_plate")
        b.girder([(s * 0.206, YOKE_Y + 0.016, 0.472, 0.040, 0.016), (s * 0.372, YOKE_Y + 0.016, 0.622, 0.036, 0.016)], "cast_dark", lv=0)
        for u in (0.25, 0.75):
            b.nut((s * (0.206 + 0.166 * u), YOKE_Y + 0.0235, 0.472 + 0.150 * u), Y, 0.0100, 0.005)
        c = Vector((s * AX, 0, FRONT.z))
        # clamp and leg: ribbed upper tube with an orange cap; the strut comes out below
        b.tube(c + Vector((0, 0.768, 0)), c + Vector((0, 0.830, 0)), 0.050, "cast", 18, chamfer=0.006, lv=1)
        ribs = [(0.034, 0.818)]
        for i in range(3):
            y = 0.844 + i * 0.024
            ribs += [(0.034, y), (0.040, y + 0.003), (0.034, y + 0.012)]
        b.lathe(c, Y, ribs + [(0.034, 0.930)] if r.lod == 0 else [(0.037, 0.818), (0.037, 0.930)] if r.lod == 1 else [(0, 0.690), (0.037, 0.690), (0.037, 0.950), (0, 0.956)], "steel_shade", 18, lv=2)
        b.lathe(c, Y, [(0.030, 0.920), (0.041, 0.926), (0.041, 0.946), (0.034, 0.956), (0, 0.956)], "safety", 18, lv=1)
        b.nut(c + Vector((0, 0.955, 0)), Y, 0.012)


def axle(b, s, c):
    """Gimbal joint of a cushion: orange drum, nut."""
    b.drum((s * AX, c.y, c.z), X, 0.052, 0.056, "safety", 18, 0)
    b.nut((s * (AX + 0.027), c.y, c.z), (s, 0, 0), 0.026, 0.014, lv=0)


def slider(r, g):
    """Lower fork legs: axle drums and the sockets that hold the chrome stanchions."""
    b = Tool(g)
    for s in (-1, 1):
        c = Vector((s * AX, 0, FRONT.z))
        b.lathe(c, Y, [(0.0220, 0.496), (0.0360, 0.518), (0.0360, 0.553), (0.0300, 0.562), (0, 0.562)], "steel_shade", 16, lv=1)
        axle(b, s, FRONT)
        if r.lod == 2:
            b.tube((c.x, 0.500, c.z), (c.x, 0.790, c.z), 0.030, "safety", 14, open=3, lv=2)


def fork_legs(r):
    """Struts 0 (left) and 1 (right): chrome stanchion in a dark tube, open coil spring round both."""
    for n, s in enumerate((-1, 1)):
        coil_over(r, n, "Lenkgabel", "Tauchgabel", (s * AX, LEG[0], FRONT.z), (s * AX, LEG[1], FRONT.z), (DIVE[0] + PLAY, DIVE[1] + PLAY), 0.0270, 0.0185, 0.0400, 0.0085, 5.4,
                  perch=(round(LEG[0] - 0.756, 4), 0.036), reach=(LEG[0] - 0.700, 0.320))


def swing(r, g):
    """Rear swing arm: two boxed arms with recessed fields, cross tube, clevis of the shock on the right one."""
    b = Tool(g)
    b.tube((-0.224, 0.600, -0.322), (0.224, 0.600, -0.322), 0.0160, "iron", 10, open=3, lv=1)
    clevis(b, SHOCK[1], -1, 0.034)
    for s in (-1, 1):
        b.drum((s * 0.224, ARM.y, ARM.z), X, 0.050, 0.060, "safety", 18, 0)
        b.nut((s * 0.2535, ARM.y, ARM.z), (s, 0, 0), 0.024, 0.012, lv=0)
        arm = [(s * 0.224, 0.606, -0.285, 0.046, 0.070), (s * 0.234, 0.596, -0.400, 0.046, 0.080), (s * 0.398, 0.548, -0.545, 0.044, 0.070), (s * AX, 0.500, -0.690, 0.044, 0.068), (s * AX, 0.490, -0.800, 0.044, 0.068)]
        b.girder(arm, "steel_plate", bevel=0.004)
        for a, c in ((Vector(arm[1][:3]), Vector(arm[2][:3])), (Vector(arm[2][:3]), Vector(arm[3][:3]))):    # recessed fields on the outer face
            d = (c - a).normalized()
            out = d.cross(Vector((0, 1, 0))).normalized() * -s
            if out.x * s < 0:
                out = -out
            up = out.cross(d) if out.cross(d).y > 0 else d.cross(out)
            m = Tool(g, bone_frame((a + c) / 2 + out * 0.0225, d, up, out))
            L = (c - a).length
            m.box((0, 0, 0), (L * 0.62, 0.030, 0.006), "cast_dark", bevel=0.002, lv=0)
        axle(b, s, REAR)


def clevis(b, p, side, foot):
    """Fork of two cheeks for a strut eye at p (bolt along x); foot = how far they reach from the bolt, side = 1 up, -1 down."""
    for e in (-1, 1):
        x = p.x + e * 0.0270
        Tool(b.p, side_frame(x)).plate([(p.z - 0.027, p.y + side * foot), (p.z - 0.023, p.y - side * 0.016), (p.z - 0.010, p.y - side * 0.027), (p.z + 0.010, p.y - side * 0.027), (p.z + 0.023, p.y - side * 0.016), (p.z + 0.027, p.y + side * foot)],
                                       -0.0055, 0.0055, "steel_shade", 0, lv=1)
        b.nut((x + e * 0.005, p.y, p.z), (e, 0, 0), 0.0130, 0.008)


def shock_mount(r, body):
    """Upper bearing of the shock: clevis on an arm welded to the tail, stay down to the frame."""
    b, p = Tool(body), SHOCK[0]
    b.box((p.x, p.y + 0.044, p.z), (0.074, 0.020, 0.060), "cast", bevel=0.004, lv=1)
    clevis(b, p, 1, 0.040)
    b.girder([(0.112, 0.996, -0.422, 0.056, 0.036), (p.x - 0.010, p.y + 0.045, p.z, 0.048, 0.026)], "cast", up=Z, lv=1)
    b.pipe([(p.x - 0.022, p.y + 0.040, p.z + 0.016), (0.170, 0.760, -0.262), (0.172, 0.640, -0.215)], 0.0110, "iron", 0.04, 6, lv=1, steps=2)


def shock_way(deg):
    """How much shorter the shock is when the swing arm stands at this angle."""
    a, b = SHOCK
    v, t = b - ARM, math.radians(deg)
    q = ARM + Vector((v.x, v.y * math.cos(t) - v.z * math.sin(t), v.y * math.sin(t) + v.z * math.cos(t)))
    return (b - a).length - (q - a).length


def shock(r):
    """Strut 2: the rear coil-over with its gas bottle, on the right where it can be seen past the cushion."""
    a, b = SHOCK
    d = (b - a).normalized()
    out = Vector((0.40, 0, 0.92))
    out = (out - d * d.dot(out)).normalized()                  # the bottle stands beside the spring in the side view, not before it
    stroke = round(shock_way(SQUAT[0] + 0.4) + 0.0005, 3), round(-shock_way(SQUAT[1] - 0.4) + 0.0005, 3)
    coil_over(r, 2, "Rumpf", "Schwinge", a, b, stroke, 0.0240, 0.0130, 0.0390, 0.0088, 5.4, perch=(0.078, 0.058), reach=(0.225, 0.220), eyes=0.040, can=(out * 0.074, 0.046, 0.178, 0.0195))


# ================================================================== controls
def handlebar(r, g):
    b = Tool(g)
    b.tube((0, 1.178, HEAD.z), (0, 1.222, HEAD.z), 0.028, "chrome", 16, open=2, lv=1)
    top = Tool(g, level_frame(1.212))
    top.plate([(-0.030, 0.398), (0.030, 0.398), (0.082, 0.418), (0.092, 0.446), (0.060, 0.478), (-0.060, 0.478), (-0.092, 0.446), (-0.082, 0.418)], 0.0, 0.022, "steel_plate", 0.005, 2, lv=2)
    b.nut((0, 1.234, HEAD.z + 0.008), Y, 0.017, lv=0)
    half = [(0.120, 1.250, HEAD.z - 0.012), (0.226, GRIP.y, GRIP.z + 0.020), (0.284, GRIP.y, GRIP.z), (0.450, GRIP.y, GRIP.z)]
    b.pipe([mir(p, -1) for p in reversed(half)] + half, 0.0135, "iron", 0.05, 6, lv=2, steps=2)
    for s in (-1, 1):
        b.box((s * 0.058, 1.243, HEAD.z - 0.008), (0.030, 0.034, 0.040), "cast", bevel=0.006, lv=1)
        # switch box
        b.box((s * 0.272, GRIP.y, GRIP.z), (0.036, 0.048, 0.050), "cast", bevel=0.009, seg=2, lv=1)
        b.box((s * 0.272, GRIP.y + 0.026, GRIP.z - 0.006), (0.020, 0.010, 0.026), "steel_shade", bevel=0.002, lv=0)
        b.tube((s * 0.272, GRIP.y + 0.002, GRIP.z - 0.022), (s * 0.272, GRIP.y + 0.004, GRIP.z - 0.033), 0.0085, "glow_cyan" if s > 0 else "glow_red", 10, chamfer=0, open=1, lv=0)
        b.tube((s * 0.4285, GRIP.y, GRIP.z), (s * 0.472, GRIP.y, GRIP.z), 0.0205, "safety", 14, lv=1)
        # hand guard: bent shell on two stays
        def fn(u, v, s=s):
            x = 0.262 + 0.226 * u
            z = 0.098 - 0.062 * u ** 3.2 - 0.030 * (1 - u) ** 4
            h = (v - 0.5) * (0.052 + 0.044 * math.sin(math.pi * min(1.0, 0.25 + 0.75 * u)))
            return Vector((s * x, GRIP.y + h + 0.006, GRIP.z + z - 9.0 * h * h)), Vector((s * (0.10 + 0.95 * u ** 3), 0.35 * (v - 0.5), 1))
        patch(g, fn, 7, 3, 0.0090, "steel_plate", lv=1)
        b.tube((s * 0.276, GRIP.y + 0.012, GRIP.z + 0.020), (s * 0.300, GRIP.y + 0.029, GRIP.z + 0.073), 0.0080, "cast", 8, open=1, lv=1)
        b.tube((s * 0.458, GRIP.y, GRIP.z), (s * 0.470, GRIP.y + 0.004, GRIP.z + 0.050), 0.0080, "cast", 8, open=3, lv=0)
        b.box((s * 0.372, GRIP.y + 0.010, GRIP.z + 0.0985), (0.088, 0.010, 0.012), "glow_cyan", (0, s * 3, 0), 0, lv=1)
        # mirror on a round stalk
        b.pipe([(s * 0.262, GRIP.y + 0.016, GRIP.z + 0.010), (s * 0.290, 1.370, GRIP.z + 0.060), (s * 0.345, 1.418, GRIP.z + 0.076)], 0.0070, "iron", 0.03, 6, lv=1)
        m = Tool(g, axis_frame(Vector((s * 0.388, 1.432, GRIP.z + 0.076)), Vector((-s * 0.14, 0.12, -1))))
        shape = [(-0.050, -0.026), (-0.026, -0.036), (0.040, -0.034), (0.060, -0.012), (0.056, 0.018), (0.030, 0.034), (-0.036, 0.032)]
        shape = [(-x * s, y) for x, y in shape]
        m.plate(shape, -0.020, 0.006, "steel_shade", 0.006, 1, lv=1)
        m.plate([(x * 0.84, y * 0.82) for x, y in shape], 0.003, 0.0085, "chrome", 0, lv=0)
        b.hose([(s * 0.250, GRIP.y - 0.006, GRIP.z + 0.018), (s * 0.196, 1.232, GRIP.z + 0.080), (s * 0.110, 1.222, HEAD.z + 0.010), (s * 0.060, 1.222, HEAD.z + 0.014)], 0.0062, n=4, lv=0)
    grip(b, -1)                                         # the left grip is fixed, the right one is the throttle


def grip(b, s):
    prof = [(0.0115, 0.0), (0.0275, 0.0), (0.0275, 0.007)]
    for i in range(3):
        z = 0.024 + i * 0.0370
        prof += [(0.0250, z), (0.0222, z + 0.009), (0.0250, z + 0.018)]
    prof += [(0.0265, 0.133), (0.0265, 0.140), (0.0115, 0.140)]
    b.lathe((s * 0.2895, GRIP.y, GRIP.z), (s, 0, 0), prof if b.lod == 0 else [(0.0115, 0.0), (0.0250, 0.0), (0.0250, 0.140), (0.0115, 0.140)], "rubber", 10, lv=1)


def lever(g, s):
    p = Vector((s * 0.290, GRIP.y, GRIP.z + 0.046))
    b = Tool(g)
    b.tube(p + Vector((0, -0.014, 0)), p + Vector((0, 0.014, 0)), 0.0100, "iron", 10, lv=0)
    b.girder([(p.x - s * 0.002, p.y, p.z, 0.013, 0.013), (s * 0.330, p.y, p.z + 0.022, 0.011, 0.012), (s * 0.420, p.y, p.z + 0.026, 0.010, 0.012), (s * 0.432, p.y, p.z + 0.030, 0.014, 0.014)], "chrome", lv=0)


# ================================================================== small moving parts
def crank(r, g):
    """Fly wheels on both ends of the crank shaft."""
    b = Tool(g)
    for s in (-1, 1):
        e = (s, 0, 0)
        b.ring(CRANK, e, 0.0445, 0.0625, 0.1300, 0.1420, "chrome", 26, 0.0, lv=1)
        for k in range(3 if r.lod == 0 else 1):
            a = math.radians(120 * k)
            d = Vector((0, math.sin(a), math.cos(a)))
            b.girder([tuple(CRANK + Vector((s * 0.136, 0, 0)) + d * 0.006) + (0.018, 0.0085), tuple(CRANK + Vector((s * 0.136, 0, 0)) + d * 0.050) + (0.013, 0.0085)], "chrome", up=X, lv=1)
        b.lathe(CRANK, e, [(0, 0.1270), (0.0175, 0.1270), (0.0175, 0.1460), (0.0130, 0.1510), (0, 0.1510)], "safety", 14, lv=1)


def shutter(g, s):
    """Radiator shutter: steel frame with four slats, hinged at its front edge."""
    b = Tool(g)
    x, z0, z1, y0, y1 = s * (GILL.x + 0.016), 0.186, 0.308, 0.522, 0.698
    f = Tool(g, side_frame(x, s))
    f.window([(z0, y0 + 0.016), (z0 + 0.016, y0), (z1, y0), (z1, y1), (z0 + 0.016, y1), (z0, y1 - 0.016)],
             [(z0 + 0.018, y0 + 0.024), (z0 + 0.024, y0 + 0.018), (z1 - 0.016, y0 + 0.018), (z1 - 0.016, y1 - 0.018), (z0 + 0.024, y1 - 0.018), (z0 + 0.018, y1 - 0.024)], -0.007, 0.007, "steel_plate", 0.003, lv=1)
    for i in range(4):
        b.box((x, 0.558 + i * 0.0347, (z0 + z1) / 2 + 0.001), (0.0060, 0.0300, z1 - z0 - 0.028), "steel_shade", (0, 0, s * 26), 0.0, lv=1)
    b.tube((s * GILL.x + s * 0.010, y0 + 0.014, GILL.z), (s * GILL.x + s * 0.010, y1 - 0.014, GILL.z), 0.0100, "safety", 10, lv=1)


def stand(g, s):
    """Folding leg: forged arm, spring, rubber foot. Rest = folded back under the engine."""
    b, p = Tool(g), mir(STAND, s)
    b.drum(p + Vector((s * 0.012, 0, 0)), X, 0.027, 0.034, "safety", 14, 0, lv=2)
    b.nut(p + Vector((s * 0.029, 0, 0)), (s, 0, 0), 0.012)
    foot = Vector((s * 0.250, p.y - 0.006, p.z - 0.427))
    b.girder([(p.x + s * 0.012, p.y, p.z - 0.010, 0.022, 0.034), (s * 0.204, p.y - 0.001, p.z - 0.150, 0.022, 0.030), (foot.x, foot.y, foot.z, 0.020, 0.022)], "steel_shade")
    b.tube(foot + Vector((0, 0, 0.012)), foot + Vector((0, 0, -0.006)), 0.022, "cast", 14, 0.033, open=2, lv=1)
    b.tube(foot + Vector((0, 0, -0.005)), foot + Vector((0, 0, -0.018)), 0.041, "rubber", 14, lv=1)


def peg(g, s):
    b, p = Tool(g), mir(PEG, s)
    b.drum(p, Z, 0.0180, 0.056, "safety", 12, 0, lv=1)
    b.box(p + Vector((s * 0.076, 0, 0)), (0.126, 0.016, 0.066), "cast", bevel=0.005, lv=1)
    for i in range(4):
        b.box(p + Vector((s * (0.040 + i * 0.026), 0.009, 0)), (0.012, 0.012, 0.070), "rubber", bevel=0.002, lv=0)


def vane(g, s):
    """Small wing beside the nose."""
    f = Tool(g, level_frame(VANE.y))
    f.plate([(s * 0.196, 0.826), (s * 0.196, 0.768), (s * 0.246, 0.762), (s * 0.252, 0.772), (s * 0.252, 0.800)], -0.0055, 0.0055, "safety", 0.003, 1, lv=1)
    Tool(g).tube((s * 0.180, VANE.y, VANE.z), (s * 0.206, VANE.y, VANE.z), 0.0110, "cast", 10, lv=0)


def tail_flap(g, s):
    f = Tool(g, fin_frame(s))
    f.plate([(-0.006, 0.026), (-0.006, 0.248), (-0.070, 0.262), (-0.096, 0.240), (-0.078, 0.050), (-0.060, 0.026)], -0.0070, 0.0070, "steel_shade", 0.004, 1, lv=2)
    f.plate([(-0.054, 0.238), (-0.066, 0.2545), (-0.090, 0.236), (-0.072, 0.070), (-0.056, 0.070)], -0.0100, 0.0100, "safety", 0.003, 1, lv=1)
    for v in (0.054, 0.154):
        f.tube((0, v, 0), (0, v + 0.070, 0), 0.0100, "steel_shade", 10, lv=0)


def throttle_valve(g, s):
    b = Tool(g)
    c = mir(BELL, s)
    b.tube(c - Vector((0.0020, 0, 0)), c + Vector((0.0020, 0, 0)), 0.0350, "safety", 18, chamfer=0, lv=0)
    b.tube(c - Vector((0, 0.0360, 0)), c + Vector((0, 0.0360, 0)), 0.0040, "iron", 6, lv=0)


# ================================================================== stage parts
def turbo(r, g):
    """Stage 1: two turbines on pylons beside the tank, their pressure pipes run to the intake bells."""
    b = Tool(g)
    for s in (-1, 1):
        c = mir(NACELLE, s)
        rows = [(0.054, 0.176, "safety"), (0.064, 0.196, "safety"), (0.076, 0.194, "safety"), (0.085, 0.168, "safety"), (0.085, 0.120, "steel_plate"), (0.085, -0.030, "cast"), (0.066, -0.112, "cast"), (0.058, -0.160, "cast_dark"), (0.046, -0.156, "vent"), (0.052, 0.090, "cast_dark")]
        shell(g, c, Z, [rows, [rows[i] for i in (0, 2, 3, 4, 5, 7, 8, 9)], [rows[i] for i in (0, 4, 5, 7)]][r.lod], (24, 24, 20)[r.lod])
        b.lathe(c, (0, 0, -1), [(0.0510 if r.lod < 2 else 0.0670, 0.100), (0.048, 0.140), (0.028, 0.162), (0, 0.168)], "glow_cyan", 14, lv=2)
        b.lathe(c, Z, [(0.0600, 0.108), (0, 0.108)], "vent", 18, lv=1)
        b.band(c, Z, 0.085, 0.0915, -0.016, 0.004, "cast", 24, lv=0)
        for i in range(4):                              # cooling fins on top
            Tool(g, bone_frame(c + Vector((0, 0.080, 0)), X, Z, Y)).box(((i - 1.5) * 0.018, 0.034, 0.008), (0.006, 0.052, 0.024), "cast_dark", bevel=0, lv=0)
        b.girder([(s * 0.214, c.y + 0.004, c.z + 0.052, 0.090, 0.040), (s * 0.166, c.y + 0.010, c.z + 0.066, 0.090, 0.044)], "cast", lv=2)
        b.pipe([(s * 0.268, c.y - 0.060, c.z - 0.018), (s * 0.252, c.y - 0.098, c.z - 0.060), (s * 0.236, c.y - 0.100, c.z - 0.230), (s * 0.206, c.y - 0.092, c.z - 0.310)], 0.0200, "chrome", 0.05, 7, lv=1, steps=2)
        b.band(Vector((s * 0.2435, c.y - 0.0990, c.z - 0.150)), Vector((s * -0.09, -0.012, -1)), 0.0200, 0.0250, -0.010, 0.010, "safety", 12, lv=0)
        b.tube(c + Vector((s * 0.076, 0.030, 0.030)), c + Vector((s * 0.098, 0.040, 0.030)), 0.0160, "cast", 12, lv=0)
    return


def turbo_wheel(g, s):
    c = mir(NACELLE, s) + Vector((0, 0, 0.144))
    fan(g, c, Z, 0.013, 0.0505, 8, (0.020, 0.034), (46, 30), "chrome", sweep=14, thick=0.18, lv=1, fine=False)
    Tool(g).lathe(c, Z, [(0.0165, -0.028), (0.018, 0.008), (0.011, 0.028), (0, 0.034)], "safety", 12, lv=1)


def blow_off(g, s):
    """Blow-off flap on the outside of a turbo: small lid hinged at its front edge."""
    c = mir(NACELLE, s) + Vector((s * 0.0985, 0.040, 0.030))
    b = Tool(g)
    b.tube(c + Vector((s * 0.002, 0, 0)), c + Vector((s * 0.009, 0, 0)), 0.0190, "safety", 14, chamfer=0.002, lv=0)
    b.tube(c + Vector((s * 0.0055, -0.013, 0.0200)), c + Vector((s * 0.0055, 0.013, 0.0200)), 0.0045, "iron", 8, lv=0)


def case(b, s, rows, y0, y1, color, bevel, low=0.0, high=0.0, lv=2):
    """Box of a saddlebag: rows (z, inner x, outer x), corners cut below or above."""
    out = []
    for z, xi, xo in rows:
        sec = [(xi, y0), (xo - low, y0), (xo, y0 + low), (xo, y1 - high), (xo - high, y1), (xi, y1)]
        pts = [p for i, p in enumerate(sec) if (Vector(p) - Vector(sec[i - 1])).length > 1e-5]
        out.append([(s * x, y, z) for x, y in pts])
    b.loft(out, color, bevel, 1, 32.0, lv)


def bag(r, g, s):
    """Stage 2: ribbed steel case with straps; the lid is a part of its own."""
    b = Tool(g)
    case(b, s, [(-0.905, 0.216, 0.404), (-0.884, 0.210, 0.424), (-0.584, 0.210, 0.424), (-0.563, 0.216, 0.404)], 0.774, 0.962, "steel_plate", 0.007, low=0.040)
    for z in (-0.796, -0.673):
        case(b, s, [(z - 0.017, 0.290, 0.4355), (z + 0.017, 0.290, 0.4355)], 0.762, 0.936, "leather", 0.003, low=0.042, lv=1)
        b.box((s * 0.437, 0.912, z), (0.012, 0.030, 0.044), "chrome", bevel=0.003, lv=0)
    b.box((s * 0.320, 0.872, -0.904), (0.110, 0.026, 0.014), "glow_red", bevel=0, lv=1)
    Tool(g, bone_frame((s * 0.424, 0.858, -0.7345), Z, Y, (s, 0, 0))).box((0, 0, 0.003), (0.012, 0.060, 0.014), "glow_cyan", bevel=0, lv=1)
    for z in (-0.830, -0.640):
        b.box((s * 0.172, 0.985, z), (0.074, 0.024, 0.028), "cast", bevel=0, lv=1)
        b.box((s * 0.2045, 0.950, z), (0.022, 0.092, 0.036), "cast", bevel=0.005, lv=1)


def bag_lid(r, g, s):
    b = Tool(g)
    case(b, s, [(-0.909, 0.236, 0.408), (-0.886, 0.230, 0.430), (-0.582, 0.230, 0.430), (-0.559, 0.236, 0.408)], 0.969, 1.030, "steel_shade", 0.007, high=0.030)
    for z in (-0.796, -0.673):
        case(b, s, [(z - 0.017, 0.250, 0.4365), (z + 0.017, 0.250, 0.4365)], 0.973, 1.036, "leather", 0.003, high=0.034, lv=1)
        b.tube((s * 0.226, 1.004, z - 0.030), (s * 0.226, 1.004, z + 0.030), 0.0110, "safety", 10, lv=1)
    b.pipe([(s * 0.330, 1.022, -0.7345 - 0.036), (s * 0.330, 1.056, -0.7345 - 0.026), (s * 0.330, 1.056, -0.7345 + 0.026), (s * 0.330, 1.022, -0.7345 + 0.036)], 0.0060, "iron", 0.02, 6, lv=0)


def sprint(r, g):
    """Stage 3: twin rocket on the tail rails."""
    b = Tool(g)
    y = BOOST.y
    b.box((0, 1.124, -0.860), (0.150 if r.lod == 0 else 0.070, 0.022, 0.190), "cast", bevel=0.005, lv=2)
    for s in (-1, 1):
        c = mir(BOOST, s)
        rows = [(0.022, -0.164, "safety"), (0.044, -0.150, "safety"), (0.058, -0.112, "steel_plate"), (0.062, -0.070, "steel_plate"), (0.062, 0.060, "cast"), (0.044, 0.096, "cast_dark"), (0.054, 0.152, "cast"),
                (0.047, 0.152, "vent"), (0.036, 0.098, "vent"), (0.022, 0.040, "vent")]
        shell(g, c, (0, 0, -1), [rows, [rows[i] for i in (0, 2, 3, 4, 5, 6, 7, 8)], [rows[i] for i in (0, 2, 6)]][r.lod], (22, 22, 20)[r.lod])
        b.lathe(c, Z, [(0.026, 0.156), (0.020, 0.170), (0, 0.176)], "cast", 12, lv=0)
        b.lathe(c, (0, 0, -1), [(0.0375, 0.094), (0.034, 0.118), (0.018, 0.134), (0, 0.138)], "glow_cyan", 14, lv=1)
        b.band(c, (0, 0, -1), 0.062, 0.0675, -0.020, 0.004, "cast", 22, lv=0)
        for z in (-0.060, 0.030):
            b.box((s * 0.072, y - 0.058, c.z - z - 0.008), (0.050, 0.030, 0.022), "cast", bevel=0.004, lv=0)
        b.pipe([(s * 0.040, y + 0.036, c.z + 0.110), (s * 0.022, y + 0.062, c.z + 0.060), (s * 0.010, y + 0.040, c.z + 0.010)], 0.0070, "chrome", 0.03, 6, lv=0)
        for e in (-1, 1):
            b.box((s * 0.072 + e * 0.017, y + 0.052, -1.040), (0.007, 0.016, 0.040), "cast", bevel=0, lv=0)
    b.box((0, y + 0.010, -0.905), (0.030, 0.052, 0.150), "cast_dark", bevel=0.006, lv=1)
    b.box((0, y + 0.036, -0.905), (0.014, 0.010, 0.110), "glow_cyan", bevel=0, lv=1)


CAP = Vector((0.072, BOOST.y + 0.0600, -1.0595))         # hinge of the right booster cap


def booster_cap(g, s):
    b, c = Tool(g), mir(CAP, s)
    b.tube((c.x, BOOST.y, c.z - 0.002), (c.x, BOOST.y, c.z - 0.011), 0.0520, "safety", 18, chamfer=0.002, lv=1)
    b.tube((c.x, BOOST.y, c.z - 0.0105), (c.x, BOOST.y, c.z - 0.0145), 0.0300, "cast", 14, chamfer=0, open=1, lv=0)
    b.box((c.x, c.y - 0.008, c.z - 0.0065), (0.022, 0.024, 0.014), "safety", bevel=0, lv=0)
    b.tube((c.x - 0.013, c.y, c.z), (c.x + 0.013, c.y, c.z), 0.0062, "iron", 8, lv=0)


# ================================================================== assembly
def build(r):
    body = r.part("Rumpf", pivot=(0, 0.900, 0))
    frame(r, body), tank(r, body), nose(r, body), cockpit(r, body), saddle(r, body), engine(r, body), tail(r, body), shock_mount(r, body)

    fk = r.part("Lenkgabel", STEER, body)
    fork(r, fk)
    sl = r.part("Tauchgabel", (0, 0.690, FRONT.z), fk)
    slider(r, sl)
    g0 = r.part("Gondel0", FRONT, sl)
    cushion(r, g0, FRONT, 0, light="glow_amber")
    rotor(r, r.part("Schweber0", FRONT, g0), FRONT, 1)
    light_ring(r, r.part("Ring0", FRONT, g0), FRONT)
    sw = r.part("Schwinge", ARM, body)
    swing(r, sw)
    g1 = r.part("Gondel1", REAR, sw)
    cushion(r, g1, REAR, 180, light="glow_red")
    rotor(r, r.part("Schweber1", REAR, g1), REAR, -1)
    light_ring(r, r.part("Ring1", REAR, g1), REAR)

    bar = r.part("Lenker", HEAD, body)
    handlebar(r, bar)
    grip(Tool(r.part("Gasgriff", GRIP, bar)), 1)
    q = Tool(r.part("Zeiger", gauge_frame().translation, body), gauge_frame())
    q.plate([(-0.0040, -0.012), (0.0040, -0.012), (0.0018, 0.041), (-0.0018, 0.041)], 0.0130, 0.0160, "glow_red", 0, lv=0)
    q.tube((0, 0, 0.0105), (0, 0, 0.0185), 0.0095, "safety", 10, lv=0)
    windscreen(r, r.part("Windschild", SCREEN, body))
    crank(r, r.part("Kurbelrad", CRANK, body))
    w = r.part("Kuehlluefter", (0, 0.612, 0.294), body)
    fan(w, (0, 0.612, 0.2965), Z, 0.016, 0.0770, 7, (0.032, 0.046), (40, 26), "steel_shade", sweep=-16, thick=0.12, lv=1, fine=False)
    Tool(w).lathe((0, 0.612, 0.294), Z, [(0, -0.006), (0.022, -0.006), (0.022, 0.012), (0.014, 0.018), (0, 0.018)], "safety", 14, lv=1)

    for s, t in ((-1, "L"), (1, "R")):
        lever(r.part("Hebel_" + t, (s * 0.290, GRIP.y, GRIP.z + 0.046), bar), s)
        barrel_lid(r.part("Lid_" + t, mir(EYE, s), body), mir(EYE, s), 0.112, 0.050)
        shutter(r.part("Kieme_" + t, mir(GILL, s) + Vector((s * 0.010, 0, 0)), body), s)
        stand(r.part("Staender_" + t, mir(STAND, s), body), s)
        peg(r.part("Fussraste_" + t, mir(PEG, s), body), s)
        vane(r.part("Bugfinne_" + t, mir(VANE, s), body), s)
        throttle_valve(r.part("Drosselklappe_" + t, mir(BELL, s), body), s)
        tail_flap(r.part("Bremsklappe_" + t, mir(FIN, s), body), s)

    for k in range(6):
        petal(r.part(f"Schubklappe{k}", Vector((0, JET.y, JET.z)) + petal_dir(k, 6) * PETAL_R, body), JET, JET.z, 6, k, 0.106, 0.158, 0.019)
    w = r.part("Schubrad", (0, JET.y, -1.045), body)
    fan(w, (0, JET.y, -1.045), (0, 0, -1), 0.030, 0.0970, 11, (0.026, 0.042), (44, 28), "chrome", sweep=12, thick=0.16, lv=1, fine=False)
    Tool(w).lathe((0, JET.y, -1.045), (0, 0, -1), [(0.034, -0.030), (0.034, 0.008), (0, 0.016)], "safety", 14, lv=1)
    j = r.part("Schubkern", (0, JET.y, -1.081), body)
    Tool(j).lathe((0, JET.y, -1.081), (0, 0, -1), [(0, 0.024), (0.048, 0.026), (0.054, 0.044), (0.032, 0.098), (0, 0.136)], "glow_cyan", 14, lv=2)

    q = Tool(r.part("Antenne0", AERIAL, body))
    q.tube(AERIAL, AERIAL + Vector((0, 0.040, 0)), 0.0100, "safety", 10, 0.0060, lv=0)
    q.tube(AERIAL, AERIAL + Vector((0, 0.400, 0)), 0.0042, "cast_dark", 6, 0.0026, open=3, lv=1)
    q.tube(AERIAL + Vector((0, 0.392, 0)), AERIAL + Vector((0, 0.420, 0)), 0.0090, "safety", 8, lv=1)

    tb = r.part("Turbo", (0, NACELLE.y, NACELLE.z), body, stage=1)
    turbo(r, tb)
    for s, t in ((-1, "L"), (1, "R")):
        turbo_wheel(r.part("Turborad_" + t, mir(NACELLE, s) + Vector((0, 0, 0.144)), tb), s)
        blow_off(r.part("Abblasklappe_" + t, mir(NACELLE, s) + Vector((s * 0.1040, 0.040, 0.0500)), tb), s)
        bg = r.part("Satteltasche_" + t, (s * 0.200, 0.968, -0.733), body, stage=2)
        bag(r, bg, s)
        bag_lid(r, r.part("Taschendeckel_" + t, (s * 0.226, 1.004, -0.7345), bg), s)
    sp = r.part("Sprintmodul", (0, 1.108, -0.860), body, stage=3)
    sprint(r, sp)
    for s, t in ((-1, "L"), (1, "R")):
        booster_cap(r.part("Sprintklappe_" + t, mir(CAP, s), sp), s)

    fork_legs(r), shock(r)
    for i, c in enumerate((FRONT, REAR)):
        r.station(i, c - Vector((0, 0.1105, 0)), DIVE, hint=("front", "rear")[i] + " cushion, middle of its underside")

    motions(r), feel(r)
    r.anchor("Sitzpunkt", (0, 1.112, -0.230), body)
    for s, t in ((-1, "L"), (1, "R")):
        r.anchor("Hand_" + t, mir(GRIP, s), bar)
        r.anchor("Fuss_" + t, (s * 0.275, 0.538, -0.150), body)
        r.anchor("Turbopunkt_" + t, (s * 0.292, 0.955, 0.390), tb)
        r.anchor("Sprintpunkt_" + t, (s * 0.072, 1.168, -1.090), sp)
    r.anchor("Augpunkt", (0, 1.850, 0), body)
    r.anchor("Schubpunkt", (0, 0.935, -1.255), body)
    r.anchor("Schwebepunkt0", FRONT - Vector((0, 0.104, 0)), g0)
    r.anchor("Schwebepunkt1", REAR - Vector((0, 0.104, 0)), g1)
    r.anchor("Lichtpunkt", (0, 0.945, 1.020), body)


ALWAYS, RIDDEN, PARKED, SPEED, STEERING, THROTTLE, BRAKE, SPRINT, UNLOAD = "Always", "Ridden", "Parked", "Speed", "Steer", "Throttle", "Brake", "Boost", "Unload"


def motions(r):
    """Axis, range and hint per moving part, plus the rows (move, amount, signal) for Vehicles/VehicleMotions.cs."""
    m = r.motion
    m("Lenker", "turn", Y, -22, 22, "handlebar, + steers to the right", [("Turn", 22, STEERING)])
    m("Lenkgabel", "turn", Y, -22, 22, "fork with the front cushion, follows the handlebar a little slower", [("Turn", 22, STEERING)])
    m("Tauchgabel", "slide", Y, -DIVE[1] - PLAY, DIVE[0] + PLAY, "front suspension, + pushes the cushion up into the fork: the stanchions slide, the springs shorten",
      [("Slide", DIVE[0], "Travel0"), ("Bob", PLAY, RIDDEN)])
    m("Gondel0", "turn", X, -14, 14, "front cushion on its gimbal, + tips its front edge down: forward on throttle, back on braking",
      [("Turn", 12, THROTTLE), ("Turn", -12, BRAKE), ("Sway", 1.5, ALWAYS)])
    m("Gondel1", "turn", X, -19, 17, "rear cushion, like Gondel0 with about 70 % of its angle; turns back what the swing arm turns, so it stays level over its travel",
      [("Turn", 9, THROTTLE), ("Turn", -9, BRAKE), ("Turn", -SQUAT[0], "Travel1"), ("Sway", 1.5, ALWAYS)])
    for i in (0, 1):
        m(f"Schweber{i}", "spin", Y, 0, 1400, "rotor, the two turn against each other (mirror row)", [("Spin", 90, ALWAYS), ("Spin", 420, RIDDEN), ("Spin", 900, SPEED)])
        m(f"Ring{i}", "spin", Y, -90, 90, "light ring below the cushion", [("Spin", -25, ALWAYS), ("Spin", -50, SPEED)])
    m("Schwinge", "turn", X, round(SQUAT[1] - 0.4, 2), round(SQUAT[0] + 0.4, 2), "rear suspension, + lifts the cushion towards the body and shortens the shock (8.8 degrees = 0.080 m at the cushion)",
      [("Turn", SQUAT[0], "Travel1"), ("Sway", 0.4, RIDDEN)])
    m("Gasgriff", "turn", X, -40, 0, "throttle grip, - turns towards the rider", [("Turn", -40, THROTTLE)])
    m("Hebel_R", "turn", Y, 0, 14, "brake lever, + pulls it to the grip", [("Turn", 14, BRAKE)])
    m("Hebel_L", "turn", Y, -14, 0, "left lever, - pulls it to the grip", [("Turn", -14, BRAKE)])
    m("Zeiger", "turn", GAUGE_AXIS, -120, 120, "speed needle, + is clockwise for the rider; rest = straight up, so zero needs the constant row",
      [("Turn", -120, ALWAYS), ("Turn", 200, SPEED), ("Turn", 40, SPRINT)])
    m("Windschild", "slide", SCREEN_D, 0, 0.045, "windscreen, + slides up its posts with speed", [("Slide", 0.030, SPEED), ("Slide", 0.015, SPRINT)])
    m("Kurbelrad", "spin", X, 0, 1600, "fly wheels on both ends of the crank shaft", [("Spin", 260, RIDDEN), ("Spin", 1300, THROTTLE)])
    m("Kuehlluefter", "spin", Z, 0, 900, "radiator fan", [("Spin", 420, RIDDEN), ("Spin", 480, SPEED)])
    for s, t in ((-1, "L"), (1, "R")):
        m("Lid_" + t, "turn", X, -15, 68, "lamp lid, + closes: half shut while parked, wide open on sprint", [("Turn", 40, PARKED), ("Turn", -15, SPRINT)])
        m("Kieme_" + t, "turn", Y, *sorted((0, -s * 32)), "radiator shutter, opens outwards with speed, flutters on sprint", [("Turn", -s * 24, SPEED), ("Turn", -s * 4, SPRINT), ("Sway", 4, SPRINT)])
        m("Staender_" + t, "turn", X, -90, 0, "stand leg: 0 = folded under the engine, -90 = foot on the ground", [("Turn", -90, PARKED)])
        m("Fussraste_" + t, "turn", Z, *sorted((0, s * 50)), "foot peg, folds up while parked", [("Turn", s * 50, PARKED)])
        m("Bugfinne_" + t, "turn", X, -14, 26, "nose vane, + tips its leading edge down: banks into curves, both down on braking", [("Turn", 16, BRAKE), ("Turn", s * 10, STEERING)])
        m("Drosselklappe_" + t, "turn", Y, 0, 75, "butterfly in the intake bell, + opens", [("Turn", 12, RIDDEN), ("Turn", 60, THROTTLE)])
        m("Bremsklappe_" + t, "turn", (math.cos(math.radians(FIN_A)), s * math.sin(math.radians(FIN_A)), 0), -57, 12, "flap of the V-tail, - swings its rear edge outwards: both spread on braking, against each other in curves",
          [("Turn", -45, BRAKE), ("Turn", s * 12, STEERING)])
    for k in range(6):
        m(f"Schubklappe{k}", "turn", petal_axis(k, 6), 0, 24, "jet petal (0 = top, clockwise seen from behind), + opens; every petal has its own axis",
          [("Turn", 3, RIDDEN), ("Turn", 7, THROTTLE), ("Turn", 14, SPRINT)])
    m("Schubrad", "spin", Z, 0, 1800, "turbine wheel in the jet", [("Spin", 200, RIDDEN), ("Spin", 1400, THROTTLE)])
    m("Schubkern", "slide", Z, -0.075, 0.030, "glowing flame core: - pushes it out of the jet, + draws it in (dark jet while parked)",
      [("Slide", 0.030, PARKED), ("Slide", -0.035, THROTTLE), ("Slide", -0.040, SPRINT), ("Swell", 0.25, SPRINT)])
    m("Antenne0", "turn", X, -18, 18, "whip aerial on a spring foot, - bends it back with speed, always trembling a little", [("Turn", -14, SPEED), ("Sway", 3, ALWAYS)])
    for s, t in ((-1, "L"), (1, "R")):
        m("Turborad_" + t, "spin", Z, *sorted((0, -s * 1800)), "stage 1: compressor wheel, the two turn against each other", [("Spin", s * -250, RIDDEN), ("Spin", s * -1300, SPEED)])
        m("Abblasklappe_" + t, "turn", Y, *sorted((0, -s * 50)), "stage 1: blow-off flap, opens outwards when the rider brakes", [("Turn", -s * 50, BRAKE)])
        m("Taschendeckel_" + t, "turn", Z, *sorted((0, s * 75)), "stage 2: lid of the case, opens while its cargo is unloaded", [("Turn", s * 72, UNLOAD)])
        m("Sprintklappe_" + t, "turn", X, 0, 105, "stage 3: cap over the booster nozzle, + flips up on sprint", [("Turn", 105, SPRINT)])


# ================================================================== preview and checks
PETALS = {f"Schubklappe{k}": 24 for k in range(6)}
RUN = {"Lenkgabel": 20, "Lenker": 20, "Gondel0": 12, "Gondel1": 1.5, "Schwinge": 9, "Zeiger": 70, "Lid_L": -15, "Lid_R": -15, "Kieme_R": -30, "Kieme_L": 30, "Bremsklappe_L": -11, "Bremsklappe_R": 12,
       "Antenne0": -17, "Gasgriff": -30, "Hebel_L": -8, "Hebel_R": 8, "Bugfinne_L": -10, "Bugfinne_R": 26, "Drosselklappe_L": 72, "Drosselklappe_R": 72, "Taschendeckel_R": 72, "Taschendeckel_L": -72, "Abblasklappe_L": 50,
       "Abblasklappe_R": -50, "Sprintklappe_L": 105, "Sprintklappe_R": 105, **PETALS}
STOP = {"Lenkgabel": -22, "Lenker": -22, "Gondel0": -14, "Gondel1": -5, "Schwinge": -7, "Bremsklappe_L": -33, "Bremsklappe_R": -57, "Bugfinne_L": 26, "Bugfinne_R": 6, "Lid_L": 68, "Lid_R": 68, "Hebel_L": -14, "Hebel_R": 14}
PARK = {"Staender_L": -90, "Staender_R": -90, "Fussraste_R": 50, "Fussraste_L": -50, "Lid_L": 40, "Lid_R": 40, "Zeiger": -120}


def screen(d):
    return tuple(SCREEN_D * d)


POSES = {
    "fahrt": dict(turns=RUN, slides={"Tauchgabel": (0, -0.064, 0), "Schubkern": (0, 0, -0.075), "Windschild": screen(0.045)}),
    "bremst": dict(turns=STOP, slides={"Tauchgabel": (0, 0.084, 0)}),
    "steigt": dict(turns={**STOP, "Lenkgabel": 22, "Lenker": 22, "Gondel0": 14, "Gondel1": 5, "Schwinge": 9.2}, slides={"Tauchgabel": (0, 0.084, 0)}),
    "feder_ein": dict(turns={"Schwinge": SQUAT[0], "Gondel1": -SQUAT[0]}, slides={"Tauchgabel": (0, DIVE[0], 0)}),
    "feder_aus": dict(turns={"Schwinge": SQUAT[1], "Gondel1": -SQUAT[1]}, slides={"Tauchgabel": (0, -DIVE[1], 0)}),
    "geparkt": dict(turns=PARK, slides={"Schubkern": (0, 0, 0.03)}),
}
# the hands follow the handlebar, the figure of the check does not: it gets the same ride without steering
POSES["geradeaus"] = {**POSES["fahrt"], "turns": {**RUN, "Lenkgabel": 0, "Lenker": 0}}
MOVING = tuple(sorted({n for p in POSES.values() for part in ("turns", "slides") for n in p[part]}))
FORWARD = ("Rumpf", "Turbo", "Bugfinne_L", "Bugfinne_R", "Kieme_L", "Kieme_R", "Staender_L", "Staender_R", "Windschild")
CLEAR = [(pose, part, others) for pose in ("fahrt", "bremst", "steigt", "feder_ein", "feder_aus") for part, others in (
    ("Gondel0", FORWARD + ("Lenkgabel",)), ("Tauchgabel", FORWARD + ("Turborad_L", "Turborad_R")), ("Lenkgabel", FORWARD),
    ("Lenker", ("Rumpf", "Windschild", "Turbo", "Zeiger")), ("Hebel_L", ("Lenker", "Gasgriff")), ("Hebel_R", ("Lenker", "Gasgriff")),
    ("Gondel1", ("Rumpf", "Satteltasche_L", "Satteltasche_R", "Staender_L", "Staender_R", "Schubklappe2", "Schubklappe3", "Schubklappe4", "Schwinge")),
    ("Schwinge", ("Rumpf", "Satteltasche_L", "Satteltasche_R", "Fussraste_L", "Fussraste_R")), ("Schweber0", ("Gondel0", "Ring0")), ("Schweber1", ("Gondel1", "Ring1")),
    ("Bremsklappe_L", ("Schubklappe0", "Schubklappe5", "Sprintmodul", "Sprintklappe_L", "Satteltasche_L", "Taschendeckel_L")),
    ("Bremsklappe_R", ("Schubklappe0", "Schubklappe1", "Sprintmodul", "Sprintklappe_R", "Satteltasche_R", "Taschendeckel_R")),
    ("Schubkern", ("Schubrad",) + tuple(PETALS)), ("Taschendeckel_R", ("Rumpf", "Sprintmodul")), ("Taschendeckel_L", ("Rumpf", "Sprintmodul", "Antenne0")),
    ("Schubklappe0", ("Sprintmodul", "Schubklappe1", "Schubklappe5", "Sprintklappe_L")), ("Antenne0", ("Sprintmodul", "Rumpf")))] + \
    [("geparkt", "Staender_R", ("Gondel0", "Gondel1", "Schwinge", "Fussraste_R")), ("geparkt", "Fussraste_R", ("Rumpf",))]
AUDIT_GROUPS = ({"name": "Zusammenspiel", "poses": ("fahrt", "bremst", "steigt", "feder_ein", "feder_aus", "geparkt"), "parts": MOVING},)

AUDIT_ALLOW = ()

RIDER = rider_joints((0, 1.112, -0.230), (0.365, 1.290, 0.318), (0.285, 0.538, -0.150), 0.120, 14, (0.62, 0.35, 0.9), heel=0.01)
RIDER_CLEAR = {"figure": "Yellow", "joints": RIDER, "poses": ("geradeaus",)}
MID = (0, 0.86, -0.02)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=16, distance=3.75, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=3, distance=3.75, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=20, distance=3.75, stage=0)),
    ("oben", dict(target=MID, yaw=90, pitch=78, distance=4.0, stage=0)),
    ("bug", dict(target=(0, 0.80, 0.4), yaw=180, pitch=6, distance=3.2, stage=0)),
    ("motor", dict(target=(0, 0.72, -0.02), yaw=-68, pitch=6, distance=1.7, stage=0)),
    ("cockpit", dict(target=(0, 1.18, 0.42), yaw=24, pitch=38, distance=1.75, stage=0)),
    ("nase", dict(target=(0, 0.88, 0.85), yaw=212, pitch=14, distance=1.9, stage=0)),
    ("duese", dict(target=(0, 1.00, -0.90), yaw=28, pitch=14, distance=1.9, stage=0)),
    ("ausbau", dict(target=MID, yaw=142, pitch=18, distance=3.75, stage=3)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=20, distance=3.75, stage=3)),
    ("fahrt", dict(target=MID, yaw=40, pitch=14, distance=3.75, stage=3, pose="fahrt")),
    ("fahrt_vorne", dict(target=MID, yaw=215, pitch=14, distance=3.75, stage=3, pose="fahrt")),
    ("bremst", dict(target=MID, yaw=-60, pitch=10, distance=3.75, stage=3, pose="bremst")),
    ("geparkt", dict(target=MID, yaw=232, pitch=10, distance=3.75, stage=0, pose="geparkt")),
    ("fahrer", dict(target=(0, 1.12, 0), yaw=-112, pitch=8, distance=4.5, stage=1, dummy=True)),
    ("ich", dict(eye=(0, 1.85, 0.0), target=(0, 1.15, 1.0), fov=70, stage=1)),
    ("unten", dict(target=(0, 0.75, 0), eye=(1.9, 0.12, 2.6), fov=32, stage=0)),
    ) + tuple((f"feder_{place}_{state}", dict(view, stage=0, pose=pose)) for state, pose in (("ruhe", None), ("ein", "feder_ein"), ("aus", "feder_aus")) for place, view in (
        ("seite", dict(target=MID, yaw=-90, pitch=3, distance=3.75)),
        ("vorn", dict(target=(0.30, 0.70, 0.80), yaw=-125, pitch=8, distance=1.7)),
        ("hinten", dict(target=(0.30, 0.74, -0.52), yaw=-52, pitch=10, distance=1.5)),
        ("fern", dict(target=MID, yaw=-52, pitch=10, distance=8.0, fov=24)))) + (
    ("lod1", dict(target=MID, yaw=142, pitch=18, distance=3.75, stage=3, level=1)),
    ("lod2", dict(target=MID, yaw=142, pitch=18, distance=3.75, stage=3, level=2)),
    ("lod1_hinten", dict(target=MID, yaw=38, pitch=20, distance=3.75, stage=3, level=1)),
    ("lod2_seite", dict(target=MID, yaw=-90, pitch=6, distance=3.75, stage=0, level=2)),
)
# The sprung body: light and lively
SUSPENSION = dict(frequency=2.0, damping=0.32, heave=0.055, pitch=4.0, roll=5.0, dive=2.6, lean=7.0)
# Numbers the game needs besides the motion table
RIG = {"groundClearance": 0.380, "standFootY": 0.007, "petals": 6, "needleZero": -120, "needleFull": 120, "seat": [0, 1.112, -0.230], "eye": [0, 1.85, 0],
       "screenAxis": [round(c, 4) for c in SCREEN_D]}
