"""f01 hover bike (HoverBike): petrol fairing with light armour panels on a graphite frame, orange joints, cyan light.

Two ducted hover fans stand in for the wheels: the front one hangs in a telescopic fork that steers, the rear one in a swing arm
with two coil springs; both tilt on gimbals. Twin lamp eyes with lids, a visor with dashboard behind it, a jet with six petals.
Stage parts: Turbo (stage 1), Satteltasche_L/R (stage 2), Sprintmodul (stage 3).

Unity space, metres, z = driving direction, ground = y 0 (the hover fans stay 0.39 m above it). Conventions: fahrzeug_kit.py.

The game has no rider pose: the crew figure stands upright in the origin and the first-person eye is at (0, 1.85, 0)
(VehicleBay: model = rider centre - 1.05 m; camera 0.8 m above that centre). The saddle is placed so that a SEATED rider of
1.8 m has his eyes exactly there.
"""
import math

from mathutils import Vector

from fahrzeug_kit import (K, X, Y, Z, Hull, Pen, axis_frame, add_faces, ball, bone_frame, circle, fan, helix, limb, outline, patch,  # noqa: F401
                          rounded_rect, sector, shell, smooth, trs, turned)

NAME = "HoverBike"
CATEGORY = "Vehicles"
DESCRIPTION = "Schwebe-Bike: zwei Mantelschrauben in Federgabel und Schwinge, Schubduese mit sechs Klappen, Satteltaschen, Turbo. Pivot = Boden."
SIZE = 2.7
OLD_SIZE = (0.998, 1.120, 2.570)
AO_REACH = 0.22
PARTS = ("Schweber0", "Schweber1", "Lenker", "Lenkgabel", "Satteltasche_L", "Satteltasche_R", "Turbo", "Sprintmodul")
ANCHORS = ("Sitzpunkt", "Hand_L", "Hand_R", "Fuss_L", "Fuss_R", "Schubpunkt", "Schwebepunkt0", "Schwebepunkt1")

# ------------------------------------------------------------------ dimensions
STEER = Vector((0, 0.800, 0.440))                       # steering axis (vertical)
HEAD = Vector((0, 1.215, 0.440))                        # handlebar clamp, on the same axis
FRONT, REAR = Vector((0, 0.490, 0.800)), Vector((0, 0.490, -0.790))
POD = 0.400                                             # outer radius of a hover fan
AX = 0.458                                              # gimbal joints left and right
ARM = Vector((0, 0.610, -0.270))                        # pivot of the swing arm
JET = Vector((0, 0.935, -1.085))                        # hinge plane of the jet petals
PETAL_R = 0.122
GRIP = Vector((0.365, 1.270, 0.330))                    # centre of the right grip
EYE = Vector((0.088, 0.945, 0.930))                     # right lamp
LID_Z = 0.032                                           # turning axis of the lids in front of EYE
PEG = Vector((0.200, 0.520, -0.150))
STAND = Vector((0.185, 0.440, 0.150))
SHOCK = (0.232, 0.860, -0.425)                          # upper eye of the right spring
FLAP = Vector((0.240, 1.052, -1.030))
BAG = Vector((0.335, 0.920, -0.735))
NACELLE = Vector((0.292, 0.955, 0.560))
GILL = Vector((0.196, 0.610, 0.335))

BODY = Hull([                                           # z, top, waist, bottom, half width, exponents
    (1.000, 1.010, 0.945, 0.895, 0.095, 2.4, 2.4), (0.930, 1.040, 0.945, 0.868, 0.150, 2.4, 2.4), (0.800, 1.076, 0.940, 0.842, 0.188, 2.4, 2.3),
    (0.600, 1.118, 0.935, 0.822, 0.212, 2.4, 2.3), (0.400, 1.160, 0.930, 0.800, 0.224, 2.4, 2.3), (0.220, 1.180, 0.925, 0.780, 0.220, 2.4, 2.3),
    (0.070, 1.140, 0.915, 0.765, 0.196, 2.4, 2.3), (-0.080, 1.052, 0.905, 0.765, 0.166, 2.5, 2.3), (-0.300, 1.016, 0.905, 0.775, 0.154, 2.6, 2.4),
    (-0.550, 1.024, 0.915, 0.790, 0.160, 2.6, 2.4), (-0.800, 1.062, 0.930, 0.805, 0.162, 2.5, 2.3), (-0.985, 1.066, 0.935, 0.802, 0.140, 2.2, 2.2)])
BELLY = Hull([
    (0.350, 0.700, 0.590, 0.480, 0.125, 4, 4), (0.310, 0.725, 0.590, 0.452, 0.160, 4, 4), (0.150, 0.770, 0.590, 0.436, 0.182, 4.5, 4),
    (-0.120, 0.780, 0.590, 0.436, 0.182, 4.5, 4), (-0.270, 0.760, 0.600, 0.470, 0.168, 4, 4), (-0.335, 0.720, 0.600, 0.500, 0.140, 4, 4)])
SEAT = Hull([
    (0.085, 1.158, 1.125, 1.085, 0.060, 2.2, 2.5), (0.030, 1.152, 1.095, 1.020, 0.104, 2.3, 2.5), (-0.060, 1.118, 1.050, 0.980, 0.128, 2.5, 3),
    (-0.200, 1.098, 1.035, 0.975, 0.164, 2.8, 3), (-0.340, 1.104, 1.040, 0.980, 0.180, 2.9, 3), (-0.480, 1.140, 1.055, 0.985, 0.172, 2.8, 3),
    (-0.580, 1.186, 1.075, 0.995, 0.152, 2.6, 3), (-0.640, 1.192, 1.095, 1.005, 0.128, 2.4, 3)])


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


# ------------------------------------------------------------------ body
def core(r, body):
    BODY.core(body, -0.985, 0.985, (-0.004, -0.004, -0.008)[r.lod], "graphite_dark", (12, 22, 17)[r.lod], 16)     # coarse levels: enough rows for the panels to sit on
    BELLY.core(body, -0.335, 0.350, 0.0, "graphite", 8, 24)


def fairing(r, body):
    b = Pen(body)
    S = BODY.skin
    # tank and nose: petrol back, light flanks, orange waist band between them
    S(body, 0.105, 0.485, 25, 88.5, "petrol", 0.016, corner=0.05, slant=(0.0, 0.05), res=0.036)
    S(body, 0.500, 0.800, 40, 140, "petrol", (0.013, 0.008, 0.013)[r.lod], corner=0.035, slant=(0.0, 0.0), mirror=False, res=0.040)
    S(body, 0.812, 0.945, 48, 132, "hull", 0.014, corner=0.03, mirror=False, res=0.036)
    S(body, 0.545, 0.925, -30, 34, "hull", 0.014, corner=0.04, slant=(-0.07, -0.05), res=0.040)
    S(body, 0.175, 0.470, -32, 20, "hull", 0.014, corner=0.045, slant=(0.05, -0.055), res=0.040)
    S(body, -0.065, 0.160, -34, 12, "petrol", 0.013, corner=0.035, slant=(-0.02, 0.05), res=0.040)
    S(body, 0.495, 0.530, -34, 30, "safety", 0.010, corner=0.006, slant=(-0.07, -0.07), res=0.030, lv=1)
    # tail: light flank, petrol shoulder, deck plate
    S(body, -0.640, -0.095, -26, 24, "hull", 0.013, corner=0.04, slant=(-0.03, 0.0), res=0.050)
    S(body, -0.955, -0.690, -28, 44, "petrol", 0.014, corner=0.04, slant=(0.02, -0.045), res=0.044)
    S(body, -0.965, -0.672, 54, 126, "hull", 0.012, corner=0.03, mirror=False, res=0.042)
    S(body, -0.680, -0.652, -24, 40, "safety", 0.010, corner=0.005, slant=(-0.03, -0.04), res=0.030, lv=1)
    # keel: graphite ribs below
    for z in (0.760, 0.640, -0.500, -0.620, -0.740):
        S(body, z - 0.022, z + 0.022, -142, -38, "graphite", 0.010, corner=0.004, bevel=0.0, mirror=False, res=0.09, lv=0)
    # light lines along the flank (old bike: cyan side rails)
    for z0, z1, a, w, res in ((0.580, 0.860, 4, 4.5, 0.045), (0.215, 0.425, -4, 4.5, 0.07), (-0.590, -0.150, 1, 5.5, 0.07)):
        S(body, z0 - 0.012, z1 + 0.012, a - w, a + w, "graphite_dark", 0.0162, corner=0.010, bevel=0.0, res=res, lv=0)
        S(body, z0, z1, a - w * 0.55, a + w * 0.55, "glow_cyan", 0.0188, corner=0.006, bevel=0.0, res=res, lv=2)
    # tank spine with filler cap
    S(body, 0.120, 0.470, (86.5, 88.4)[r.lod > 0], (93.5, 91.6)[r.lod > 0], "graphite", 0.012, corner=0.006, mirror=False, lv=1)
    f = Pen(body, BODY.frame(0.270, 90, 0.010))
    f.tube((0, 0, -0.004), (0, 0, 0.010), 0.0465, "graphite", 24, chamfer=0.0015, open=1, lv=1)
    f.ring((0, 0, 0.006), Z, 0.026, 0.038, 0, 0.008, "safety", 24, lv=1)
    f.tube((0, 0, 0.008), (0, 0, 0.0155), 0.025, "chrome", 20, open=1, lv=0)
    f.box((0, 0, 0.018), (0.040, 0.009, 0.007), "graphite_dark", bevel=0.002, lv=0)
    f.screws((0, 0, 0.0095), Z, 0.0412, 6, 0.0026)
    # knee pads
    for s in (-1, 1):
        k = Pen(body, BODY.frame(0.050, 2 if s > 0 else 178, 0.013))
        for i in range(4):
            k.box((-0.045 + i * 0.030, 0.004, 0.003), (0.017, 0.085 - abs(i - 1.5) * 0.012, 0.010), "rubber", bevel=0, lv=0)
        # screws and stickers of the panels
        for z, a, off in ((0.234, 13, 0.014), (0.406, 13, 0.014), (0.560, 27, 0.014), (0.820, 26, 0.014), (0.600, -23, 0.014), (-0.120, 17, 0.013),
                          (-0.600, 17, 0.013), (-0.600, -18, 0.013), (-0.120, -18, 0.013), (-0.7105, -20, 0.014), (-0.925, 33, 0.014), (-0.925, -20, 0.014)):
            q = Pen(body, BODY.frame(z, a if s > 0 else 180 - a, off))
            q.screw((0, 0, 0.0005), Z, 0.0066)
        q = Pen(body, BODY.frame(0.330, 180 + 24 if s < 0 else -24, 0.0142))
        q.box((0, 0, 0), (0.060, 0.030, 0.003), "safety", bevel=0.001, lv=0)
        q.box((0.0, 0, 0.0008), (0.040, 0.006, 0.0035), "hull", bevel=0, lv=0)
        # vent slots in the rear flank
        for i in range(4):
            q = Pen(body, BODY.frame(-0.900 + i * 0.030, 14 if s > 0 else 166, 0.0138))
            q.box((0, 0, 0), (0.015, 0.062, 0.004), "graphite_dark", (0, 0, 14 * s), 0.0015, lv=0)
        # warning stripes at the jet
        q = Pen(body, BODY.frame(-0.8075, -17 if s > 0 else 197, 0.0150))
        q.hazard((0, 0, 0), (0.170, 0.026, 0.004), 6)


def nose(r, body):
    """Dark face with the twin lamps, intake and chin."""
    b = Pen(body)
    face = lambda k, z: [(x * k, 0.945 + (y - 0.945) * k, z) for x, y in outline((-0.088, 0.948, 0.070), (0.088, 0.948, 0.070), (-0.05, 0.895, 0.026), (0.05, 0.895, 0.026), step=20)]
    b.loft([face(1.0, 0.900), face(1.0, 0.958), face(0.90, 0.982)], "graphite", 0.004, lv=2)
    for s in (-1, 1):
        c = mir(EYE, s)
        b.tube(c + Vector((0, 0, 0.010)), c + Vector((0, 0, 0.066)), 0.0585, "graphite_dark", 26, 0.0575, open=1, lv=1)
        b.ring(c, Z, 0.044, 0.0615, 0.045, 0.072, "safety", 28, 0.003, lv=1)
        b.lathe(c, Z, [(0.0455, 0.045), (0.0440, 0.068), (0.030, 0.078), (0.012, 0.083), (0, 0.084)], "glow_amber", 24, lv=2)
        b.ring(c, Z, 0.0185, 0.0225, 0.070, 0.0815, "graphite", 20, 0.001, lv=0)
    b.box((0, 0.948, 0.984), (0.018, 0.062, 0.010), "hull", bevel=0.004, lv=1)
    b.box((0, 0.948, 0.990), (0.008, 0.044, 0.005), "glow_cyan", bevel=0, lv=0)
    for i in range(3):
        b.box((0, 0.908 - i * 0.012, 0.972 - i * 0.004), (0.105 - i * 0.018, 0.006, 0.016), "hull_dark", (12, 0, 0), 0.002, lv=0)


def cockpit(r, body):
    """Visor, dashboard with gauge, two displays and the hologram projector."""
    b = Pen(body)
    # binnacle on the nose
    g = Pen(body, gauge_frame())
    g.plate(rounded_rect(0.270, 0.112, 0.040, (6, 6, 3)[r.lod]), -0.060, -0.004, "graphite", 0.006, 2, lv=2)
    g.plate(rounded_rect(0.282, 0.124, 0.046, 6), -0.018, -0.008, "safety", 0.002, lv=1)
    g.tube((0, 0, -0.006), (0, 0, 0.0055), (0.050, 0.047, 0.047)[r.lod], "graphite_dark", 28, open=3, lv=1)        # ends inside the chrome ring
    g.ring((0, 0, 0.004), Z, 0.0425, 0.051, 0, 0.013, "chrome", 30, 0.002, lv=1)
    g.tube((0, 0, 0.011), (0, 0, 0.0128), 0.043, "dial", 28, chamfer=0, open=1, lv=1)
    for k in range(11):
        a = math.radians(210 - 24 * k)
        c, s = math.cos(a), math.sin(a)
        m = trs((c * 0.036, s * 0.036, 0.0134), (0, 0, 210 - 24 * k))
        Pen(body, g.m @ m).box((0, 0, 0), (0.008, 0.0024, 0.0014), "glow_red" if k > 8 else "glow_cyan", bevel=0, lv=0)
    for s in (-1, 1):
        g.box((s * 0.092, 0.006, 0.000), (0.062, 0.058, 0.012), "graphite_dark", bevel=0.003, lv=1)
        g.box((s * 0.092, 0.006, 0.006), (0.052, 0.046, 0.004), "dial", bevel=0.001, lv=0)
        for i in range(4):
            h = (0.008, 0.014, 0.022, 0.030)[i if s > 0 else 3 - i]
            g.box((s * 0.092 - 0.0165 + i * 0.011, -0.013 + h / 2, 0.0085), (0.007, h, 0.002), "glow_mint" if s < 0 else "glow_cyan", bevel=0, lv=0)
        for i in range(3):
            g.tube((s * 0.092 + (i - 1) * 0.017, -0.036, -0.006), (s * 0.092 + (i - 1) * 0.017, -0.036, 0.004), 0.0055,
                   ("safety", "hazard", "glow_cyan")[i], 10, chamfer=0.001, open=1, lv=0)
    # visor: curved dark glass with a light rim, standing on a graphite foot
    def glass(inset, lift):
        def fn(u, v):
            a = math.radians((u - 0.5) * 2 * (62 - inset * 60))
            vv = inset + v * (1 - 2 * inset)
            rad = 0.205 - 0.055 * vv
            top = 1.100 + (0.255 - 0.060 * abs(math.sin(a)) ** 2.2) * vv
            n = Vector((math.sin(a), 0.62, math.cos(a))).normalized()
            p = Vector((rad * math.sin(a), top, 0.600 + rad * math.cos(a) * 0.92 - 0.115 * vv))
            return p + n * lift, n
        return fn
    patch(body, glass(0.0, 0.0), 14, 4, 0.007, "visor")
    edge = [tuple(glass(0.0, 0.0)(0, max(0.06, v / 6))[0]) for v in range(7)] + [tuple(glass(0, 0)(u / 14, 1)[0]) for u in range(1, 14)] + \
           [tuple(glass(0, 0)(1, max(0.06, 1 - v / 6))[0]) for v in range(7)]
    if r.lod < 2:
        if r.lod:                       # on the points of the coarser glass
            edge = [tuple(glass(0, 0)(u, v)[0]) for u, v in [(0, 0.06), (0, 0.5)] + [(k / 7, 1) for k in range(8)] + [(1, 0.5), (1, 0.06)]]
        body.add(K.geo_sweep(edge, circle(0.0065, 5) if r.lod == 0 else circle(0.0085, 4)), None, "safety", keep=True)
    for s in (-1, 1):
        p = glass(0, 0)(0.5 + 0.5 * s, 0.12)[0]
        b.box(p - Vector((s * 0.004, 0.008, 0)), (0.026, 0.052, 0.046), "graphite", bevel=0.007, lv=1)
        b.screw(p + Vector((s * 0.009, 0.002, 0)), (s, 0, 0), 0.008)
    # steering head: socket in the tank for the column
    b.tube((0, 1.120, STEER.z), (0, 1.186, STEER.z), 0.0486, "graphite", 24, 0.040, open=1, lv=1)
    Pen(body, BODY.frame(STEER.z, 90, 0.016)).ring((0, 0, 0), Z, 0.040, 0.052, -0.010, 0.004, "safety", 24, lv=0)        # lies on the tank, square to it
    for s in (-1, 1):
        # cables from the steering head into the fairing, below everything that turns with the handlebar
        b.hose([(s * 0.050, 1.125, 0.522), (s * 0.054, 1.178, 0.508), (s * 0.026, 1.176, 0.458)], 0.006, n=6, lv=0)


def gauge_frame():
    """Dashboard frame: x = rider's right, y = up the panel, z = out of the panel towards his eyes."""
    c = Vector((0, 1.205, 0.590))
    w = (Vector((0, 1.85, 0.0)) - c).normalized()
    u = Vector((1, 0, 0))
    v = Vector((0, w.z * -1, w.y))
    return bone_frame(c, u, v, w)


GAUGE_AXIS = tuple((Vector((0, 1.85, 0.0)) - Vector((0, 1.205, 0.590))).normalized())


def saddle(r, body):
    SEAT.core(body, -0.635, 0.080, (-0.006, -0.006, -0.018)[r.lod], "aubergine_dark", 10, 16)
    bands = [(-0.628, -0.508), (-0.500, -0.392), (-0.384, -0.276), (-0.268, -0.160), (-0.152, -0.044), (-0.036, 0.066)]
    for i, (z0, z1) in enumerate(bands):
        SEAT.skin(body, z0, z1, 22, 158, "aubergine", 0.010, 0.004, 0.018, 0.007, mirror=False, res=0.052, lv=2)
        for s in (-1, 1):
            SEAT.skin(body, z0, z1, 1, 17, "aubergine", 0.007, 0.004, 0.010, 0.0025, mirror=False, res=0.08, lv=0) if s > 0 else \
                SEAT.skin(body, z0, z1, 163, 179, "aubergine", 0.007, 0.004, 0.010, 0.0025, mirror=False, res=0.08, lv=0)
    if r.lod == 0:
        # piping and stitches on both sides
        for s in (-1, 1):
            a = 19.5 if s > 0 else 160.5
            line = [tuple(SEAT.at(-0.625 + 0.690 * i / 17, a, 0.006)) for i in range(18)]
            body.add(K.geo_sweep(line, circle(0.0045, 4)), None, "safety", keep=True)
            for i in range(19):
                z = -0.612 + 0.664 * i / 18
                p = Pen(body, SEAT.frame(z, a + 8 * s, 0.0100))
                p.box((0, 0, 0), (0.012, 0.0032, 0.0034), "thread", bevel=0, lv=0)
    # bump stop with grab rail
    b = Pen(body)
    limb(body, [(-0.128, 1.040, -0.600, 0.022, 0.026), (-0.132, 1.130, -0.655, 0.022, 0.026), (-0.090, 1.205, -0.685, 0.024, 0.030), (0, 1.222, -0.692, 0.026, 0.034),
                (0.090, 1.205, -0.685, 0.024, 0.030), (0.132, 1.130, -0.655, 0.022, 0.026), (0.128, 1.040, -0.600, 0.022, 0.026)], "safety", 3, 2, 0.45, up=Z, lv=1)


def engine(r, body):
    """Power unit between the fans: battery cells, round covers, radiator cores behind the gills, pegs, hoses."""
    b = Pen(body)
    # neck between engine and fairing
    b.box((0, 0.785, 0.020), (0.200, 0.070, 0.560), "graphite_dark", bevel=0.010, lv=2)
    for i in range(6 if r.lod == 0 else 0):
        b.box((0, 0.785, -0.200 + i * 0.088), (0.232, 0.052, 0.020), "graphite", bevel=0, lv=0)
    BELLY.skin(body, -0.215, 0.120, -146, -34, "graphite_dark", 0.008, corner=0.03, mirror=False, res=0.07, lv=0)
    b.box((0, 0.590, 0.349), (0.200, 0.170, 0.018), "safety", bevel=0.006, lv=1)
    b.box((0, 0.590, 0.355), (0.176, 0.146, 0.014), "graphite_dark", bevel=0.003, lv=1)
    for i in range(6):
        b.box((0, 0.532 + i * 0.0235, 0.362), (0.164, 0.0125, 0.012), "hull_dark", (28, 0, 0), 0, lv=0)
    b.box((0, 0.590, 0.366), (0.014, 0.146, 0.010), "graphite", bevel=0.002, lv=0)
    b.box((0, 0.610, -0.334), (0.190, 0.130, 0.018), "hull_dark", bevel=0.006, lv=1)
    b.box((0, 0.610, -0.342), (0.150, 0.022, 0.010), "glow_amber", bevel=0, lv=1)
    for i in (-2, -1, 1, 2):
        b.box((0, 0.610 + i * 0.022, -0.343), (0.150, 0.010, 0.008), "graphite_dark", bevel=0, lv=0)
    for s in (-1, 1):
        b.hose([(s * 0.070, 0.560, -0.335), (s * 0.070, 0.500, -0.352), (s * 0.085, 0.452, -0.300), (s * 0.085, 0.440, -0.220)], 0.016, "chrome", 0.04, 8, lv=1)
        # round cover
        c = Vector((s * 0.180, 0.605, 0.015))
        b.tube(c - Vector((s * 0.020, 0, 0)), c + Vector((s * 0.018, 0, 0)), 0.112, "hull_dark", 32, 0.108, open=1, lv=2)
        b.ring(c, (s, 0, 0), 0.082, 0.104, 0.010, 0.030, "petrol", 32, 0.004, lv=1)
        b.lathe(c, (s, 0, 0), [(0.083, 0.017), (0.078, 0.022), (0.058, 0.022), (0.052, 0.016)], "hull_shade", 28, lv=0)
        b.lathe(c, (s, 0, 0), [(0.053, 0.015), (0.053, 0.026), (0.046, 0.032), (0, 0.034)], "glow_cyan", 24, lv=2)
        for k in range(3):
            a = math.radians(90 + 60 * k)
            d = Vector((0, math.sin(a), math.cos(a))) * 0.056
            o = c + Vector((s * 0.0355, 0, 0))
            b.tube(o - d, o + d, 0.0055, "graphite", 6, chamfer=0, lv=0)
        b.tube(c + Vector((s * 0.030, 0, 0)), c + Vector((s * 0.043, 0, 0)), 0.017, "safety", 14, open=1, lv=0)
        b.screws(c + Vector((s * 0.0295, 0, 0)), (s, 0, 0), 0.093, 6, 0.0070)
        # battery cells behind the cover
        for i in range(3):
            z = -0.140 - i * 0.046
            BELLY.skin(body, z - 0.018, z + 0.018, 12 if s > 0 else 132, 48 if s > 0 else 168, "hazard" if i == 1 else "hull_dark", 0.010, corner=0.006, bevel=0.0, mirror=False, res=0.08, lv=0)
        # radiator core behind the gill
        b.box((s * 0.176, 0.610, 0.245), (0.024, 0.150, 0.160), "graphite_dark", bevel=0.004, lv=1)
        for i in range(6):
            b.box((s * 0.1885, 0.610, 0.182 + i * 0.0255), (0.006, 0.134, 0.0085), "glow_cyan" if i % 2 else "iron", bevel=0, lv=0)
        # hoses
        b.hose([(s * 0.120, 0.720, 0.240), (s * 0.185, 0.760, 0.250), (s * 0.190, 0.800, 0.300), (s * 0.150, 0.850, 0.330)], 0.015, n=7, bend=0.03, lv=1)
        b.hose([(s * 0.150, 0.700, -0.200), (s * 0.196, 0.735, -0.200), (s * 0.196, 0.760, -0.110), (s * 0.196, 0.738, 0.000), (s * 0.150, 0.700, 0.030)], 0.0095, n=5, bend=0.03, lv=0)
        # peg bracket
        b.box((s * 0.178, 0.520, PEG.z), (0.040, 0.066, 0.072), "safety", bevel=0.007, lv=1)
        b.screw((s * 0.1975, 0.5415, PEG.z - 0.0245), (s, 0, 0), 0.0044)
        b.screw((s * 0.1975, 0.5415, PEG.z + 0.0245), (s, 0, 0), 0.0044)
        # stand bracket
        b.box((s * 0.166, 0.452, STAND.z), (0.030, 0.056, 0.066), "graphite_dark", bevel=0.006, lv=1)
        # swing arm bearing
        b.tube((s * 0.130, ARM.y, ARM.z), (s * 0.1885, ARM.y, ARM.z), 0.052, "graphite_dark", 20, open=1, lv=1)
        # spring tower: upper eye and the damper tube
        x, y, z = SHOCK
        b.tube((s * 0.120, y + 0.014, z), (s * (x + 0.022), y + 0.014, z), 0.022, "graphite", 16, lv=1)
        b.cap((s * (x + 0.022), y + 0.014, z), (s, 0, 0), 0.018, "safety", 0.006, 14, 0)
        b.tube((s * x, y + 0.012, z), (s * x, y - 0.012, z), 0.036, "safety", 18, lv=1)
        b.tube((s * x, y - 0.010, z), (s * x, y - 0.120, z), 0.0195, "hull_dark", 14, open=1, lv=1)
        # mounting rail of the saddlebags
        b.bar([(s * 0.140, 1.000, -0.560), (s * 0.183, 1.000, -0.580), (s * 0.183, 1.000, -0.860), (s * 0.140, 1.000, -0.890)], 0.0080, "chrome", 0.03, 6, lv=1)
        b.box((s * 0.1545, 0.872, -0.720), (0.030, 0.034, 0.100), "graphite", bevel=0.006, lv=1)


def tail(r, body):
    """Jet housing, winglets, tail light."""
    b = Pen(body)
    c = Vector((0, JET.y, 0))
    q = lambda z: Vector((0, JET.y, z))
    shell(body, q(0), (0, 0, -1), [(0.100, 0.960, "graphite"), (0.139, 0.960, "graphite"), (0.146, 0.975, "graphite"), (0.146, 1.004, "safety"), (0.150, 1.008, "safety"),
                                   (0.150, 1.030, "safety"), (0.146, 1.034, "graphite"), (0.143, 1.060, "graphite"), (0.133, 1.078, "graphite_dark"), (0.108, 1.078, "graphite_dark"), (0.100, 1.040, "vent")], 36)
    b.tube(q(-1.000), q(-1.012), 0.104, "vent", 24, chamfer=0, open=1, lv=2)
    for k in range(12 if r.lod == 0 else 0):
        a = math.radians(15 + 30 * k)
        b.screw(q(-1.045) + Vector((math.cos(a), math.sin(a), 0)) * 0.1435, (math.cos(a), math.sin(a), 0), 0.0060)
    for s in (-1, 1):
        # winglet: fixed plane with an upright tip, the flap behind it is a part of its own
        plane = [(s * 0.092, -0.925), (s * 0.370, -0.952), (s * 0.370, -1.010), (s * 0.160, -1.010), (s * 0.092, -0.990)]        # root inside the jet housing
        top = Pen(body, bone_frame((0, 1.052, 0), X, Z, Y))
        top.plate(plane, -0.011, 0.011, "hull", 0.005, 1, lv=2)
        top.plate([(s * 0.180, -0.945), (s * 0.350, -0.963), (s * 0.350, -0.976), (s * 0.180, -0.960)], 0.009, 0.0130, "safety", 0, lv=0)
        for x in (0.175, 0.345):
            b.box((s * x, 1.052, -1.012), (0.018, 0.026, 0.030), "graphite", bevel=0.004, lv=0)
        side = Pen(body, bone_frame((s * 0.378, 0, 0), Z, Y, X))
        fin = [(-0.944, 1.012), (-0.934, 1.040), (-0.992, 1.235), (-1.010, 1.262), (-1.085, 1.262), (-1.105, 1.240), (-1.075, 1.060), (-1.060, 1.012), (-1.030, 0.985), (-0.965, 0.985)]
        side.plate(fin, -0.010, 0.010, "safety", 0.006, 2, lv=2)
        side.plate([(-1.000, 1.170), (-1.012, 1.205), (-1.083, 1.205), (-1.078, 1.170)], -0.0122, 0.0122, "hull", 0.001, lv=0)
        side.plate([(-1.020, 1.080), (-1.030, 1.145), (-1.072, 1.145), (-1.064, 1.080)], -0.0122, 0.0122, "graphite", 0.001, lv=0)
        b.box((s * 0.378, 1.072, -0.9435), (0.026, 0.066, 0.014), "glow_red" if s < 0 else "glow_mint", (-16, 0, 0), 0.004, lv=1)
    # tail light bar over the jet
    f = Pen(body, BODY.frame(-0.945, 90, 0.016))
    f.box((-0.012, 0, 0.006), (0.034, 0.180, 0.022), "graphite", bevel=0.006, lv=1)
    f.box((-0.030, 0, 0.007), (0.006, 0.160, 0.010), "glow_red", bevel=0.001, lv=1)
    # rails for the sprint module on the deck
    for s in (-1, 1):
        b.box((s * 0.052, 1.076, -0.790), (0.016, 0.014, 0.190), "graphite", (9.0, 0, 0), 0.004, lv=1)
        rail = Pen(body, trs((s * 0.052, 1.076, -0.790), (9.0, 0, 0)))
        for z in (0.065, -0.065):
            rail.screw((0, 0.0065, z), Y, 0.0060)
    # aerial socket
    b.tube((-0.112, 0.995, -0.690), (-0.112, 1.072, -0.690), 0.0175, "graphite", 14, 0.012, open=1, lv=1)


# ------------------------------------------------------------------ chassis
def fork(r, g):
    """Steering column with the arch over the front fan; the fan hangs in the sliders."""
    b = Pen(g)
    b.tube((0, 0.690, STEER.z), (0, 0.840, STEER.z), (0.050, 0.050, 0.056)[r.lod], "graphite", 24, open=2, lv=2)
    b.ring((0, 0.752, STEER.z), Y, 0.049, 0.060, 0, 0.030, "safety", 24, 0.004, lv=1)
    for s in (-1, 1):
        limb(g, [(s * 0.020, 0.722, STEER.z, 0.090, 0.056), (s * 0.160, 0.722, 0.455, 0.092, 0.054), (s * 0.320, 0.718, 0.512, 0.082, 0.050), (s * 0.428, 0.706, 0.640, 0.066, 0.048),
                 (s * 0.456, 0.692, 0.740, 0.062, 0.050), (s * AX, 0.690, 0.800, 0.060, 0.050)], "hull", 2, 2, 0.36)
        limb(g, [(s * 0.200, 0.744, 0.468, 0.030, 0.016), (s * 0.325, 0.741, 0.520, 0.028, 0.016), (s * 0.426, 0.728, 0.640, 0.024, 0.016), (s * 0.452, 0.717, 0.735, 0.022, 0.016)], "safety", 4, 1, lv=1)
        b.tube((s * AX, 0.660, FRONT.z), (s * AX, 0.728, FRONT.z), 0.041, "graphite", 22, lv=2)
        b.cap((s * AX, 0.728, FRONT.z), Y, 0.030, "safety", 0.008, 18, 5)
        b.tube((s * AX, 0.560, FRONT.z), (s * AX, 0.664, FRONT.z), 0.021, "chrome", 16, open=3, lv=2)
        b.hose([(s * 0.110, 0.752, 0.462), (s * 0.300, 0.775, 0.470), (s * 0.440, 0.765, 0.640), (s * 0.498, 0.700, 0.738), (s * 0.460, 0.505, 0.747)], 0.0065, n=5, lv=0)


def slider(r, g):
    b = Pen(g)
    for s in (-1, 1):
        b.tube((s * AX, 0.470, FRONT.z), (s * AX, 0.602, FRONT.z), 0.033, "hull", 20, 0.030, lv=2)
        b.band((s * AX, 0, FRONT.z), Y, 0.030, 0.0365, 0.578, 0.598, "safety", 20, lv=1)
        b.drum((s * AX, FRONT.y, FRONT.z), X, 0.052, 0.078, "safety", 26, 0)
        b.cap((s * (AX + 0.039), FRONT.y, FRONT.z), (s, 0, 0), 0.038, "graphite", 0.009, 20, 5)
        b.box((s * AX, 0.505, FRONT.z - 0.052), (0.050, 0.072, 0.030), "graphite", bevel=0.006, lv=1)
        b.box((s * AX, 0.515, FRONT.z + 0.0525), (0.030, 0.052, 0.010), "graphite_dark", bevel=0.003, lv=0)
        b.box((s * AX, 0.515, FRONT.z + (0.058 if r.lod == 0 else 0.053)), (0.015, 0.036, 0.005 if r.lod == 0 else 0.015), "glow_amber", bevel=0.001, lv=1)      # without its frame it sits on the drum


def swing(r, g):
    """Rear swing arm with the hoop behind the fan: number plate, stop lights."""
    b = Pen(g)
    for s in (-1, 1):
        b.drum((s * (0.212 if r.lod < 2 else 0.194), ARM.y, ARM.z), X, 0.058, 0.052 if r.lod < 2 else 0.088, "safety", 26, 0)       # last level: no bearing, the drum reaches the engine
        b.cap((s * 0.238, ARM.y, ARM.z), (s, 0, 0), 0.043, "graphite", 0.009, 20, 6)
        limb(g, [(s * 0.214, 0.608, -0.292, 0.044, 0.074), (s * 0.244, 0.598, -0.385, 0.048, 0.070), (s * 0.318, 0.574, -0.490, 0.050, 0.064), (s * 0.408, 0.532, -0.605, 0.050, 0.060),
                 (s * 0.452, 0.503, -0.700, 0.048, 0.060), (s * AX, 0.492, -0.790, 0.048, 0.062)], "hull", 2, 2, 0.36)
        up = 0.0 if r.lod == 0 else 0.0015                  # the coarser arm sags less than its stripe
        limb(g, [(s * 0.300, 0.611 + up, -0.462, 0.024, 0.014), (s * 0.388, 0.574 + up, -0.578, 0.024, 0.014), (s * 0.440, 0.540 + up, -0.672, 0.022, 0.014)], "safety", 4, 1, lv=1)
        b.drum((s * AX, REAR.y, REAR.z), X, 0.052, 0.078, "safety", 26, 0)
        b.cap((s * (AX + 0.039), REAR.y, REAR.z), (s, 0, 0), 0.038, "graphite", 0.009, 20, 5)
        # lower spring seat, rod into the damper tube
        x, y, z = SHOCK
        b.box((s * (x + 0.004), 0.618, z), (0.052, 0.036, 0.060), "graphite", bevel=0.007, lv=1)
        b.ring((s * x, 0.630, z), Y, 0.0375, 0.0420, 0, 0.040, "safety", 18, lv=1)
        b.tube((s * x, 0.633, z), (s * x, 0.640, z), 0.0395, "graphite_dark", 18, chamfer=0, lv=1)
        b.tube((s * x, 0.636, z), (s * x, 0.757, z), 0.0095, "chrome", 12, 0.0060, open=1, lv=0)
    hoop = []
    for i in range(19):
        a = math.radians(-8 + 196 * i / 18)
        hoop.append((AX * math.cos(a), REAR.y - 0.002, REAR.z - 0.040 - 0.425 * max(0.0, math.sin(a)) ** 0.9))
    if r.lod < 2:
        g.add(K.geo_sweep(hoop[::2] + [hoop[-1]] if r.lod == 0 else hoop[::3], circle(0.0145, 8 if r.lod == 0 else 5)), None, "graphite", keep=True)
    z = REAR.z - 0.465
    b.box((0, 0.500 if r.lod == 0 else 0.506, z - 0.004), (0.250, 0.058 if r.lod == 0 else 0.046, 0.026), "graphite", bevel=0.008, lv=1)
    b.box((0, 0.452, z - 0.012), (0.190, 0.084, 0.008), "graphite_dark", (8, 0, 0), 0.003, lv=1)
    b.box((0, 0.452, z - 0.0165), (0.176, 0.070, 0.005), "plate", (8, 0, 0), 0.002, lv=1)
    p = Pen(g, trs((0, 0.452, z - 0.0195), (8, 0, 0)))
    for i, (w, h) in enumerate(((0.012, 0.036), (0.022, 0.012), (0.008, 0.036), (0.016, 0.022), (0.022, 0.036), (0.008, 0.016))):
        p.box((-0.054 + i * 0.0215, 0.003 if i % 2 == 0 else -0.004, 0), (w * 0.8, h, 0.0022), "graphite_dark" if i != 3 else "safety", bevel=0, lv=0)
    p.box((0, -0.027, 0), (0.130, 0.0045, 0.0022), "petrol", bevel=0, lv=0)
    for s in (-1, 1):
        b.screw((s * 0.078, 0.452, z - 0.019), (0, 0, -1), 0.0050)
        b.box((s * 0.092, 0.503, z - 0.018), (0.048, 0.030, 0.010), "graphite_dark", bevel=0.003, lv=0)
        b.box((s * 0.092, 0.503, z - 0.0225), (0.038, 0.020, 0.006), "glow_red", bevel=0.002, lv=1)


def pod(r, g, c, front):
    """Hover fan: duct with light armour, stator with the motor, gimbal stubs. The rotor and the light ring are parts of their own."""
    b = Pen(g)
    shell(g, c, Y, [(0.3150, -0.086, "graphite_dark"), (0.3660, -0.088, "graphite"), (0.3860, -0.070, "safety"), (0.3925, -0.056, "hull"), (0.3990, -0.020, "hull"),
                    (0.3990, 0.022, "hull"), (0.3910, 0.050, "petrol"), (0.3760, 0.076, "petrol"), (0.3540, 0.090, "petrol"), (0.3300, 0.087, "petrol"), (0.3120, 0.068, "graphite_dark"),
                    (0.3030, 0.020, "graphite_dark")], 58)
    lip = [(0.3970, -0.062), (0.4055, -0.030), (0.4055, 0.026), (0.3960, 0.056), (0.3790, 0.082), (0.3550, 0.0965), (0.3500, 0.0860), (0.3900, 0.0)]
    for a in (45, 135, 225, 315):
        sector(g, c, Y, lip, a - 5, a + 5, "graphite", 2, lv=1)
        sector(g, c, Y, [(0.404, -0.012), (0.4085, -0.010), (0.4085, 0.010), (0.404, 0.012)], a - 2.6, a + 2.6, "glow_amber", 1, lv=0)
        d = Vector((math.sin(math.radians(a)), 0, math.cos(math.radians(a))))
        for e in (-3.3, 3.3):
            d = Vector((math.sin(math.radians(a + e)), 0, math.cos(math.radians(a + e))))
            b.screw(c + d * 0.366 + Vector((0, 0.0905, 0)), Vector((d.x * 0.5, 1, d.z * 0.5)), 0.0055)
    # hazard stripes at the outer end, panel joints in between
    mid = 0 if front else 180
    for k in range(7):
        sector(g, c, Y, [(0.3960, -0.030), (0.4022, -0.028), (0.4022, 0.014), (0.3960, 0.016)], mid - 23.4 + k * 6.7, mid - 23.4 + k * 6.7 + (6.7 if k < 6 else 6.7), "hazard" if k % 2 else "graphite_dark", 1, lv=0)
    for a in (mid + 64, mid - 64, mid + 112, mid - 112):
        sector(g, c, Y, [(0.3885, -0.056), (0.3943, -0.056), (0.4008, -0.020), (0.4008, 0.022), (0.3930, 0.050), (0.3870, 0.050)], a - 0.45, a + 0.45, "graphite_dark", 1, lv=0)
    # gimbal stubs
    for s in (-1, 1):
        b.tube(c + Vector((s * 0.385, 0, 0)), c + Vector((s * 0.4225, 0, 0)), 0.036, "graphite", 20, open=3, lv=1)
        b.box(c + Vector((s * 0.393, 0, 0)), (0.022, 0.090, 0.120), "graphite", bevel=0.008, lv=1)
    # stator and motor below the rotor
    for k in range(3):
        a = math.radians(60 + 120 * k)
        d = Vector((math.sin(a), 0, math.cos(a)))
        limb(g, [tuple(c + d * 0.060 + Vector((0, -0.040, 0))) + (0.034, 0.024), tuple(c + d * 0.190 + Vector((0, -0.046, 0))) + (0.024, 0.020), tuple(c + d * 0.312 + Vector((0, -0.044, 0))) + (0.034, 0.026)],
             "graphite", 2, 1, lv=1)
    b.lathe(c, Y, [(0, -0.092), (0.030, -0.092), (0.052, -0.078), (0.074, -0.052), (0.074, -0.016), (0, -0.016)], "hull_dark", 24, lv=2)
    b.lathe(c, Y, [(0, -0.0935), (0.020, -0.0935), (0.024, -0.0905)], "glow_cyan", 14, lv=0)
    b.band(c, Y, 0.073, 0.079, -0.044, -0.026, "safety", 24, lv=0)


def rotor(r, g, c, turn):
    b = Pen(g)
    fan(g, c + Vector((0, 0.014, 0)), Y, 0.058, 0.292, 7, (0.092, 0.120), (40 * turn, 20 * turn), "chrome", "safety", sweep=-16 * turn, thick=0.11)
    b.lathe(c, Y, [(0.045, -0.0125), (0.0705, -0.0115), (0.072, 0.030), (0.062, 0.050), (0.040, 0.066), (0, 0.074)], "petrol", 28, lv=2)
    b.band(c, Y, 0.071, 0.0755, 0.002, 0.014, "safety", 28, lv=0)
    b.tube(c + Vector((0, 0.070, 0)), c + Vector((0, 0.080, 0)), 0.016, "chrome", 12, open=1, lv=0)
    for k in range(3 if r.lod == 0 else 0):        # marks on the dome: the turning can be seen
        a = math.radians(120 * k)
        d = Vector((math.sin(a), 0, math.cos(a)))
        b.screw(c + d * 0.050 + Vector((0, 0.0590, 0)), Vector((d.x, 1.1, d.z)), 0.0085, "safety")


def light_ring(r, g, c):
    """Glowing ring under the duct: twelve lenses in a dark carrier."""
    shell(g, c, Y, [(0.3250, -0.0850, "graphite_dark"), (0.3270, -0.0980, "graphite_dark"), (0.3620, -0.0980, "graphite_dark"), (0.3640, -0.0850, "graphite_dark")], 44, lv=1)
    if r.lod == 2:
        shell(g, c, Y, [(0.336, -0.072, "glow_cyan"), (0.336, -0.103, "glow_cyan"), (0.362, -0.103, "glow_cyan"), (0.362, -0.072, "glow_cyan")], 12)
        return
    for k in range(12):
        sector(g, c, Y, [(0.3300, -0.0960), (0.3330, -0.1040), (0.3542, -0.1040), (0.3570, -0.0960)], k * 30 - 11.5, k * 30 + 11.5, "glow_cyan", 3, lv=1)


# ------------------------------------------------------------------ rider's controls
def handlebar(r, g):
    b = Pen(g)
    b.tube((0, (1.168, 1.168, 1.135)[r.lod], HEAD.z), (0, 1.222, HEAD.z), (0.030, 0.0275, 0.0275)[r.lod], "graphite", 20, open=1, lv=2)
    b.box((0, 1.232, HEAD.z - 0.004), (0.120, 0.034, 0.066), "hull", bevel=0.010, lv=2)
    b.box((0, 1.250, HEAD.z - 0.004), (0.040, 0.008, 0.040), "safety", bevel=0.003, lv=0)
    for s in (-1, 1):
        b.screw((s * 0.042, 1.249, HEAD.z + 0.012), Y, 0.0065)
        b.screw((s * 0.042, 1.249, HEAD.z - 0.020), Y, 0.0065)
        bar = [(s * 0.030, 1.230, HEAD.z - 0.006), (s * 0.125, 1.244, HEAD.z - 0.012), (s * 0.215, GRIP.y, GRIP.z + 0.030), (s * 0.290, GRIP.y, GRIP.z), (s * 0.446, GRIP.y, GRIP.z)]
        b.bar(bar if r.lod < 2 else [bar[0], bar[1], bar[3], bar[4]], 0.0135, "chrome", 0.05, 9, lv=2)
        # switch block
        b.box((s * 0.283, GRIP.y, GRIP.z), (0.036, 0.046, 0.044), "graphite", bevel=0.008, lv=1)
        for i in range(2):
            b.tube((s * 0.275 + s * 0.016 * i, GRIP.y + 0.012, GRIP.z - 0.010), (s * 0.275 + s * 0.016 * i, GRIP.y + 0.0275, GRIP.z - 0.010), 0.0058,
                   ("safety", "glow_cyan")[i], 10, chamfer=0.001, open=1, lv=0)
        b.box((s * 0.276, GRIP.y + 0.004, GRIP.z + 0.026), (0.034, 0.026, 0.020), "graphite_dark", bevel=0.004, lv=0)
        # hand guard
        limb(g, [(s * 0.300, GRIP.y - 0.004, GRIP.z + 0.062, 0.010, 0.030), (s * 0.370, GRIP.y, GRIP.z + 0.088, 0.010, 0.056), (s * 0.440, GRIP.y - 0.002, GRIP.z + 0.066, 0.010, 0.046),
                 (s * 0.470, GRIP.y - 0.002, GRIP.z + 0.012, 0.010, 0.026)], "petrol", 3, 2, 0.45, lv=1)
        b.tube((s * 0.437, GRIP.y, GRIP.z), (s * 0.4760, GRIP.y, GRIP.z), 0.0165, "safety", 14, open=1, lv=1)
        # mirror on a stalk
        b.hose([(s * 0.250, GRIP.y + 0.006, GRIP.z + 0.015), (s * 0.270, 1.360, GRIP.z + 0.050), (s * 0.330, 1.410, GRIP.z + 0.045)], 0.0062, "graphite", 0.04, 7, lv=1)
        m = Pen(g, axis_frame(Vector((s * 0.362, 1.420, GRIP.z + 0.040)), Vector((-s * 0.12, 0.10, -1))))
        m.plate(outline((-0.030, 0.0, 0.034), (0.030, 0.0, 0.034), step=20), -0.012, 0.006, "petrol", 0.004, lv=1)
        m.plate(outline((-0.030, 0.0, 0.028), (0.030, 0.0, 0.028), step=20), 0.005, 0.0075, "chrome", 0.001, lv=0)
        # cables to the steering head
        b.hose([(s * 0.262, GRIP.y - 0.010, GRIP.z + 0.030), (s * 0.200, 1.225, GRIP.z + 0.120), (s * 0.090, 1.205, HEAD.z + 0.030), (s * 0.026, 1.196, HEAD.z + 0.006)], 0.0050, n=6, lv=0)
    # left grip is fixed, the right one is the throttle
    grip(b, -1)


def grip(b, s):
    prof = [(0.0215, 0.0), (0.0215, 0.006)]
    for i in range(5):
        z = 0.014 + i * 0.0235
        prof += [(0.0195, z), (0.0178, z + 0.004), (0.0178, z + 0.009), (0.0195, z + 0.013)]
    prof += [(0.0215, 0.130), (0.0215, 0.136), (0.0105, 0.136)]
    b.lathe((s * 0.303, GRIP.y, GRIP.z), (s, 0, 0), [(0.0105, 0.0)] + (prof if b.lod == 0 else [(0.0200, 0.0), (0.0200, 0.136), (0.0105, 0.136)]), "rubber", 16, lv=1)


def lever(g, s):
    p = Vector((s * 0.290, GRIP.y, GRIP.z + 0.036))
    b = Pen(g)
    b.tube(p + Vector((0, -0.012, 0)), p + Vector((0, 0.014, 0)), 0.0105, "iron", 12, lv=0)
    limb(g, [(p.x, p.y, p.z - (0.020 if b.lod else 0.0), 0.012, 0.011), (s * 0.335, p.y, p.z + 0.019, 0.010, 0.011), (s * 0.385, p.y, p.z + 0.0245, 0.010, 0.011), (s * 0.418, p.y, p.z + 0.0235, 0.010, 0.011)], "chrome", 2, 1, 0.3, lv=1)


def lid(g, s):
    """Upper lamp lid: slice of a ball shell that turns about x through the lamp."""
    c = mir(EYE, s) + Vector((0, 0, LID_Z))
    ro, ri, lo, hi = 0.0800, 0.0755, 34.0, 140.0

    def fn(u, v):
        th, ph = math.radians(16 + 148 * u), math.radians(lo + (hi - lo) * v)
        n = Vector((math.cos(th), math.sin(th) * math.sin(ph), math.sin(th) * math.cos(ph)))
        return c + n * (ro + ri) / 2, n
    patch(g, fn, 10, 5, ro - ri, "petrol")
    for e in (-1, 1):
        Pen(g).tube(c + Vector((e * 0.066, 0, 0)), c + Vector((e * 0.079, 0, 0)), 0.0165, "safety", 10, chamfer=0, lv=0)


def gill(g, s):
    """Radiator cover with four slots, hinged at its front edge."""
    b = Pen(g)
    x = s * GILL.x
    side = Pen(g, bone_frame((x, 0, 0), Z, Y, X))
    z0, z1 = 0.166, 0.326
    w = (-0.005, 0.005)
    if g.tool.lod == 2:
        side.plate([(z0, 0.530), (z1, 0.530), (z1, 0.692), (z0, 0.692)], *((-0.030, 0.005) if s > 0 else (-0.005, 0.030)), "hull", 0, lv=2)          # stands in for the radiator core too
        return
    # frame in one piece: outline and opening, front and back
    rim = [(z0, 0.530), (z1 - 0.012, 0.530), (z1, 0.542), (z1, 0.680), (z1 - 0.012, 0.692), (z0, 0.692)]
    hole = [(z0 + 0.020, 0.556), (z1 - 0.022, 0.556), (z1 - 0.022, 0.664), (z0 + 0.020, 0.664)]
    verts = [side.at((u, v, h)) for h in w for u, v in rim + hole]
    front = [(0, 1, 7, 6), (1, 2, 7), (2, 3, 8, 7), (3, 4, 8), (4, 5, 9, 8), (5, 0, 6, 9)]
    faces = [tuple(i + 10 for i in f) for f in front] + [f[::-1] for f in front]
    faces += [(i, (i + 1) % 6, (i + 1) % 6 + 10, i + 10) for i in range(6)] + [(6 + (i + 1) % 4, 6 + i, 16 + i, 16 + (i + 1) % 4) for i in range(4)]
    add_faces(g, verts, faces, ["hull"] * len(faces))
    for i in range(4):
        b.box((x + s * 0.003, 0.610, 0.201 + i * 0.0300), (0.004, 0.105, 0.026), "petrol", (0, s * 28, 0), 0, lv=1)
    b.tube((x, 0.545, z1 + 0.008), (x, 0.677, z1 + 0.008), 0.0075, "graphite", 10, lv=0)
    b.box((x + s * 0.0055, 0.540, z0 + 0.030), (0.004, 0.012, 0.034), "safety", bevel=0.001, lv=0)


def stand(g, s):
    b = Pen(g)
    p = mir(STAND, s)
    b.drum(p, X, 0.028, 0.034, "safety", 20, 0)
    b.cap(p + Vector((s * 0.017, 0, 0)), (s, 0, 0), 0.020, "graphite", 0.006, 14, 0)
    foot = Vector((s * 0.262, p.y - 0.008, p.z - 0.415))
    limb(g, [(p.x, p.y, p.z - 0.010, 0.022, 0.034), (s * 0.206, p.y - 0.001, p.z - 0.120, 0.028, 0.030), (s * 0.236, p.y - 0.005, p.z - 0.270, 0.025, 0.026), (foot.x, foot.y, foot.z, 0.024, 0.024)], "hull", 3, 2, 0.35)
    limb(g, [(s * 0.212, p.y + 0.013, p.z - 0.140, 0.010, 0.006), (s * 0.238, p.y + 0.0085, p.z - 0.275, 0.010, 0.006)], "safety", 1, 1, lv=0)
    # foot plate: faces the ground when the leg is down
    b.tube(foot + Vector((0, 0, 0.012)), foot + Vector((0, 0, -0.009)), 0.030, "graphite", 18, 0.040, open=2, lv=1)
    b.tube(foot + Vector((0, 0, -0.006)), foot + Vector((0, 0, -0.018)), 0.042, "rubber", 18, lv=1)
    Pen(g).tube(p + Vector((-s * 0.004, 0.024, -0.030)), Vector((s * 0.196, p.y + 0.021, p.z - 0.105)), 0.0065, "iron", 7, chamfer=0, lv=0)


def peg(g, s):
    b = Pen(g)
    p = mir(PEG, s)
    b.drum(p + Vector((s * 0.004, 0, 0)), Z, 0.017, 0.044, "graphite", 16, 0, lv=1)
    b.box(p + Vector((s * 0.078, 0.002, 0)), (0.108, 0.018, 0.040), "iron", bevel=0.005, lv=1)
    for i in range(5):
        b.box(p + Vector((s * (0.036 + i * 0.0205), 0.0125, 0)), (0.012, 0.010, 0.044), "rubber", bevel=0.003, lv=0)
    b.box(p + Vector((s * 0.132, 0.004, 0)), (0.010, 0.026, 0.046), "safety", bevel=0.003, lv=1)


# ------------------------------------------------------------------ jet
def petal(g, k):
    a0 = 90 + 60 * k
    c = Vector((0, JET.y, 0))
    z = -JET.z
    lod = g.tool.lod
    prof = [(0.1180, z - (0.004, 0.004, 0.0065)[lod]), (0.1320, z + (0.0015, 0.0015, -0.0065)[lod]), (0.1290, z + 0.060), (0.1180, z + 0.125), (0.1050, z + 0.168), (0.0990, z + 0.168), (0.1090, z + 0.120), (0.1170, z + 0.060)]
    # axis -z: the angle of the slice runs the other way round, the middle of the first one is on top
    sector(g, c, (0, 0, -1), prof, a0 - 27.5, a0 + 27.5, "graphite", 6, lv=2, bevel=0.0)
    plate = [(0.1290, z + 0.014), (0.1350, z + 0.016), (0.1325, z + 0.056), (0.1270, z + 0.092), (0.1215, z + 0.092), (0.1250, z + 0.056)]
    sector(g, c, (0, 0, -1), plate, a0 - 20, a0 + 20, "hull", 4, lv=1)
    tip = [(0.1090, z + 0.146), (0.1150, z + 0.140), (0.1070, z + 0.1685), (0.1010, z + 0.1705)]
    sector(g, c, (0, 0, -1), tip, a0 - 28.6, a0 + 28.6, "safety", 6, lv=1)        # wraps the sides of the petal
    d = petal_dir(k)
    b = Pen(g)
    t = Vector((d.y, -d.x, 0))
    h = Vector((0, JET.y, JET.z - 0.0055)) + d * 0.1315            # knuckle stays clear of the jet rim up to 24 degrees
    b.tube(h - t * 0.024, h + t * 0.024, 0.0075, "safety", 8, chamfer=0, lv=0)
    for e in (-1, 1):
        n = d * math.cos(math.radians(12.9)) + t * e * math.sin(math.radians(12.9))        # on the curved plate, not on its tangent
        b.screw(Vector((0, JET.y, JET.z - 0.034)) + n * 0.1333, n, 0.0050)


def petal_dir(k):
    """Direction of petal k seen from the jet axis (0 = top)."""
    a = math.radians(90 + 60 * k)
    return Vector((-math.cos(a), math.sin(a), 0))       # axis_frame of -z has its x axis at -x


def petal_axis(k):
    d = petal_dir(k)
    return (d.y, -d.x, 0)


# ------------------------------------------------------------------ stage parts
def turbo(r, g):
    """Stage 1: two turbines at the shoulders."""
    b = Pen(g)
    for s in (-1, 1):
        c = mir(NACELLE, s)
        shell(g, c, Z, [(0.054, 0.190, "graphite"), (0.060, 0.204, "safety"), (0.068, 0.204, "safety"), (0.0755, 0.188, "safety"), (0.0775, 0.160, "hull"), (0.0800, 0.085, "hull"),
                        (0.0790, 0.010, "petrol"), (0.0740, -0.060, "petrol"), (0.0660, -0.110, "graphite"), (0.0560, -0.160, "graphite"), (0.0490, -0.168, "graphite_dark"),
                        (0.0450, -0.140, "graphite_dark"), (0.0530, 0.120, "graphite_dark")], 30)
        b.lathe(c, (0, 0, -1), [(0.0555, 0.1045), (0.036, 0.140), (0.016, 0.158), (0, 0.162)], "glow_cyan", 18, lv=2)
        b.tube(c + Vector((0, 0, 0.124)), c + Vector((0, 0, 0.130)), 0.0535, "vent", 18, chamfer=0, open=1, lv=1)
        b.band(c, Z, 0.078, 0.0862, -0.004, 0.020, "graphite", 30, lv=1)
        b.band(c, Z, 0.066, 0.0790, -0.092, -0.078, "safety", 26, lv=0)
        b.screws(c + Vector((0, 0, 0.0195)), Z, 0.0800, 6, 0.0036)
        # struts into the shoulder
        for z in (-0.045, 0.110):
            b.loft([[(s * 0.235, c.y - 0.034, c.z + z - 0.026), (s * 0.235, c.y + 0.034, c.z + z - 0.026), (s * 0.235, c.y + 0.034, c.z + z + 0.026), (s * 0.235, c.y - 0.034, c.z + z + 0.026)],
                    [(s * 0.196, c.y - 0.040, c.z + z - 0.034), (s * 0.196, c.y + 0.040, c.z + z - 0.034), (s * 0.196, c.y + 0.040, c.z + z + 0.034), (s * 0.196, c.y - 0.040, c.z + z + 0.034)]], "graphite", 0, lv=1)
        # feed pipe and oil line
        b.hose([(s * 0.290, c.y - 0.070, c.z + 0.040), (s * 0.285, c.y - 0.112, c.z + 0.020), (s * 0.235, c.y - 0.126, c.z - 0.030), (s * 0.170, c.y - 0.100, c.z - 0.060)], 0.0150, "chrome", 0.04, 8, lv=1)
        b.hose([(s * 0.330, c.y + 0.066, c.z - 0.010), (s * 0.300, c.y + 0.096, c.z - 0.060), (s * 0.225, c.y + 0.086, c.z - 0.090), (s * 0.175, c.y + 0.060, c.z - 0.100)], 0.0060, "safety", 0.03, 6, lv=0)
        f = Pen(g, bone_frame(c + Vector((s * 0.0795, 0, 0.085)), Z, Y, X))
        f.hazard((0, 0, 0), (0.090, 0.022, 0.004), 5)


def turbo_wheel(g, s):
    c = mir(NACELLE, s) + Vector((0, 0, 0.160))
    fan(g, c, Z, 0.014, 0.0505, 9, (0.018, 0.030), (46, 30), "chrome", sweep=14, thick=0.16, lv=1, fine=False)
    Pen(g).lathe(c, Z, [(0.016, -0.033), (0.017, 0.006), (0.011, 0.022), (0, 0.030)], "safety", 14, lv=1)


BAG_HULL = Hull([                                       # cross section of the right case, x centre in the last column
    (-0.918, 0.985, 0.890, 0.800, 0.085, 4, 3.4, 0.325), (-0.890, 1.018, 0.890, 0.770, 0.112, 4.5, 3.6, 0.328), (-0.740, 1.030, 0.890, 0.752, 0.122, 5, 3.8, 0.332),
    (-0.580, 1.024, 0.890, 0.758, 0.118, 5, 3.8, 0.330), (-0.545, 0.992, 0.890, 0.790, 0.092, 4, 3.4, 0.326)])
LID_Y = 0.968


def bag(r, g, s):
    """Stage 2: hard case; the lid is a part of its own."""
    b = Pen(g)
    cut(g, BAG_HULL, s, -1, LID_Y - 0.003, "hull")
    cut(g, BAG_HULL, s, -1, 0.800, "graphite", grow=0.005, z0=-0.895, z1=-0.570)
    b.box((s * 0.330, 0.9645, -0.733), (0.205, 0.010, 0.310), "vent", bevel=0, lv=1)
    x = s * 0.452
    for z in (-0.655, -0.815):
        # straps with buckles
        b.box((s * 0.4545, 0.865, z), (0.010, 0.150, 0.030), "safety", (0, 0, 0), 0.003, lv=1)
        b.box((s * 0.4610, 0.900, z), (0.010, 0.036, 0.042), "graphite", bevel=0.003, lv=0)
        b.box((s * 0.4665, 0.900, z), (0.004, 0.018, 0.024), "chrome", bevel=0.001, lv=0)
    # fill gauge window
    b.box((s * 0.4545, 0.880, -0.735), (0.008, 0.092, 0.040), "graphite_dark", bevel=0.003, lv=0)
    for i in range(4):
        b.box((s * (0.4590 if r.lod == 0 else 0.4545), 0.850 + i * 0.020, -0.735), (0.003 if r.lod == 0 else 0.012, 0.013, 0.026), "glow_cyan", bevel=0, lv=1 if i == 0 else 0)
    # reflector, rear lamp and bracket to the rail
    b.box((s * 0.330, 0.880, -0.9235), (0.110, 0.030, 0.010), "graphite", bevel=0.003, lv=0)
    b.box((s * 0.330, 0.880, -0.9280 if r.lod == 0 else -0.9215), (0.096, 0.018, 0.006 if r.lod == 0 else 0.019), "glow_red", bevel=0.001, lv=1)
    for z in (-0.650, -0.820):
        b.box((s * 0.200, 0.985, z), (0.040, 0.030, 0.030), "graphite", bevel=0.005, lv=1)
    b.box((s * 0.196, 0.872, -0.720), (0.056, 0.030, 0.070), "graphite", bevel=0.005, lv=1)
    b.hazard((s * 0.330, 0.905, -0.5445), (0.120, 0.024, 0.004), 5)


def bag_lid(r, g, s):
    b = Pen(g)
    cut(g, BAG_HULL, s, 1, LID_Y + 0.001, "petrol", grow=0.006)
    for z in (-0.655, -0.815):
        b.box((s * 0.330, 1.0355, z), (0.170, 0.008, 0.030), "safety", bevel=0.003, lv=1)
        b.box((s * 0.4570, 0.9875, z), (0.012, 0.033, 0.026), "graphite", bevel=0.003, lv=0)
        b.tube((s * 0.219, 1.000, z - 0.022), (s * 0.219, 1.000, z + 0.022), 0.010, "graphite", 10, lv=0)
    b.bar([(s * 0.330, 1.030, -0.700), (s * 0.330, 1.054, -0.706), (s * 0.330, 1.054, -0.764), (s * 0.330, 1.030, -0.770)], 0.0065, "graphite", 0.012, 7, lv=0)


def cut(g, hull, s, side, y, color, grow=0.0, z0=None, z1=None):
    """Upper (side 1) or lower (-1) part of a hull cut at height y, closed."""
    lod = g.tool.lod
    nz, na = ((9, 12), (4, 6), (2, 4))[lod]
    z0, z1 = hull.z0 if z0 is None else z0, hull.z1 if z1 is None else z1
    verts, faces = [], []
    for i in range(nz + 1):
        t = i / nz
        t = 0.5 - 0.5 * math.cos(math.pi * t) if lod < 2 else (0.08, 0.5, 0.92)[i]
        z = z0 + (z1 - z0) * t
        # angles where the section crosses y
        def cross(a0, a1):
            for _ in range(24):
                m = (a0 + a1) / 2
                if (hull.raw(z, m).y - y) * (hull.raw(z, a0).y - y) > 0:
                    a0 = m
                else:
                    a1 = m
            return (a0 + a1) / 2
        right, left = cross(-89, 89), 180 - cross(-89, 89)
        a, e = (right, left) if side > 0 else (left - 360, right)
        grown = Vector((0, 0, (-grow if i == 0 else grow if i == nz else 0)))
        for k in range(na + 1):
            p = hull.at(z, a + (e - a) * k / na, grow) + grown
            if k in (0, na):
                p.y = y
            verts.append((p.x * s, p.y, p.z))
    w = na + 1
    for i in range(nz):
        for k in range(na):
            faces.append((i * w + k, i * w + k + 1, (i + 1) * w + k + 1, (i + 1) * w + k))
        faces.append((i * w + na, i * w, (i + 1) * w, (i + 1) * w + na))
    faces += [tuple(range(w))[::-1], tuple(range(nz * w, (nz + 1) * w))]
    g.add((verts, faces), None, color, keep=True)


def sprint(r, g):
    """Stage 3: twin booster on the tail deck."""
    b = Pen(g)
    cy = 1.168
    low = 0.0 if r.lod < 2 else 0.015                   # no rails on the last level: the foot reaches the deck
    b.loft([[(-0.066, 1.079 - low, -0.705), (0.066, 1.079 - low, -0.705), (0.050, 1.125, -0.715), (-0.050, 1.125, -0.715)],
            [(-0.066, 1.094 - low, -0.885), (0.066, 1.094 - low, -0.885), (0.050, 1.135, -0.880), (-0.050, 1.135, -0.880)]], "graphite", 0.005, lv=2)
    for s in (-1, 1):
        c = Vector((s * 0.072, cy, -0.900))
        shell(g, c, (0, 0, -1), [(0.030, -0.170, "hull"), (0.047, -0.158, "hull"), (0.060, -0.130, "hull"), (0.0645, -0.090, "hull"), (0.0645, 0.030, "safety"), (0.0645, 0.062, "graphite"),
                                 (0.0560, 0.094, "graphite"), (0.0480, 0.110, "graphite_dark"), (0.0560, 0.160, "graphite_dark"), (0.0600, 0.182, "safety"), (0.0555, 0.186, "vent"), (0.0300, 0.100, "vent")], 28)
        b.lathe(c, Z, [(0.032, 0.166), (0.024, 0.186), (0.012, 0.196), (0, 0.198)], "safety", 18, lv=1)
        b.lathe(c, (0, 0, -1), [(0.043, 0.118), (0.032, 0.142), (0.014, 0.168), (0, 0.176)] if r.lod < 2 else [(0, 0.118), (0.052, 0.118), (0.032, 0.142), (0, 0.176)], "glow_cyan", 18, lv=2)
        b.band(c, Z, 0.0640, 0.0690, 0.052, 0.068, "graphite", 28, lv=1)
        b.band(c, Z, 0.0640, 0.0690, -0.024, -0.008, "graphite", 28, lv=1)
        f = Pen(g, bone_frame(c + Vector((s * 0.0640, 0, 0.022)), Z, Y, X))
        f.hazard((0, 0, 0), (0.050, 0.030, 0.004), 3)
        # fins
        side = axis_frame(c, Z)
        for a in (20, 70) if s > 0 else (110, 160):
            d = Vector((math.cos(math.radians(a)), math.sin(math.radians(a)), 0))
            n = Vector((-d.y, d.x, 0))
            o = Pen(g, bone_frame(c, d, (0, 0, 1), n))
            o.plate([(0.060, 0.000), (0.086, -0.050), (0.086, -0.092), (0.056, -0.080)], -0.0035, 0.0035, "petrol", 0.0015, lv=0)
        b.hose([(s * 0.060, cy - 0.060, -0.780), (s * 0.084, cy - 0.100, -0.745), (s * 0.088, cy - 0.120, -0.720)], 0.0070, "hose", 0.02, 7, lv=0)
    b.box((0, cy + 0.030, -0.860), (0.052, 0.030, 0.130), "graphite", bevel=0.007, lv=1)
    b.box((0, cy + 0.0465, -0.860), (0.022, 0.005, 0.090), "glow_amber", bevel=0.001, lv=0)


# ------------------------------------------------------------------ assembly
def build(r):
    body = r.part("Rumpf", pivot=(0, 0.900, 0))
    core(r, body), fairing(r, body), nose(r, body), cockpit(r, body), saddle(r, body), engine(r, body), tail(r, body)

    fk = r.part("Lenkgabel", STEER, body)
    fork(r, fk)
    sl = r.part("Tauchgabel", (0, 0.690, FRONT.z), fk)
    slider(r, sl)
    g0 = r.part("Gondel0", FRONT, sl)
    pod(r, g0, FRONT, True)
    rotor(r, r.part("Schweber0", FRONT, g0), FRONT, 1)
    light_ring(r, r.part("Ring0", FRONT, g0), FRONT)
    sw = r.part("Schwinge", ARM, body)
    swing(r, sw)
    g1 = r.part("Gondel1", REAR, sw)
    pod(r, g1, REAR, False)
    rotor(r, r.part("Schweber1", REAR, g1), REAR, 1)
    light_ring(r, r.part("Ring1", REAR, g1), REAR)
    x, y, z = SHOCK
    for s, t in ((-1, "L"), (1, "R")):
        sp = r.part("Feder_" + t, (s * x, y - 0.012, z), body)
        helix(sp, (s * x, y - 0.012, z), (s * x, 0.646, z), 0.0290, 0.0052, 4.5, "hazard", 8)

    bar = r.part("Lenker", HEAD, body)
    handlebar(r, bar)
    th = r.part("Gasgriff", GRIP, bar)
    grip(Pen(th), 1)
    for s, t in ((-1, "L"), (1, "R")):
        lever(r.part("Hebel_" + t, (s * 0.290, GRIP.y, GRIP.z + 0.036), bar), s)
    n = r.part("Zeiger", gauge_frame().translation, body)
    q = Pen(n, gauge_frame())
    q.plate([(-0.0022, -0.008), (0.0022, -0.008), (0.0011, 0.034), (-0.0011, 0.034)], 0.0150, 0.0170, "glow_red", 0, lv=0)
    q.tube((0, 0, 0.0125), (0, 0, 0.0185), 0.0058, "safety", 12, chamfer=0.001, open=1, lv=0)

    for s, t in ((-1, "L"), (1, "R")):
        lid(r.part("Lid_" + t, mir(EYE, s) + Vector((0, 0, LID_Z)), body), s)
        gill(r.part("Kieme_" + t, (s * GILL.x, GILL.y, GILL.z), body), s)
        stand(r.part("Staender_" + t, mir(STAND, s), body), s)
        peg(r.part("Fussraste_" + t, mir(PEG, s), body), s)
        f = r.part("Bremsklappe_" + t, mir(FLAP, s), body)
        top = Pen(f, bone_frame((0, FLAP.y, 0), X, Z, Y))
        front = -1.034 if r.lod < 2 else -1.006              # without the hinge it starts in the winglet
        top.plate([(s * 0.180, front), (s * 0.360, front), (s * 0.360, -1.150), (s * 0.195, -1.118)], -0.0085, 0.0085, "petrol", 0.004, lv=2)
        top.plate([(s * 0.200, -1.098), (s * 0.350, -1.126), (s * 0.350, -1.140), (s * 0.200, -1.110)], 0.0070, 0.0105, "hazard", 0, lv=0)
        Pen(f).tube((s * 0.188, FLAP.y, FLAP.z), (s * 0.332, FLAP.y, FLAP.z), 0.0105, "graphite", 12, lv=1)

    for k in range(6):
        d = petal_dir(k)
        petal(r.part(f"Schubklappe{k}", Vector((0, JET.y, JET.z)) + d * PETAL_R, body), k)
    w = r.part("Schubrad", (0, JET.y, -1.050), body)
    fan(w, (0, JET.y, -1.050), (0, 0, -1), 0.030, 0.0970, 11, (0.026, 0.040), (44, 28), "chrome", sweep=12, thick=0.14, lv=1, fine=False)
    Pen(w).lathe((0, JET.y, -1.050), (0, 0, -1), [(0.034, -0.0405), (0.034, 0.010), (0.026, 0.028), (0, 0.029)], "safety", 18, lv=1)
    j = r.part("Schubkern", (0, JET.y, -1.081), body)
    Pen(j).lathe((0, JET.y, -1.081), (0, 0, -1), [(0, 0.032), (0.036, 0.030), (0.040, 0.012), (0.042, 0.034), (0.028, 0.090), (0.010, 0.130), (0, 0.136)], "glow_cyan", 20, lv=2)

    a = r.part("Antenne0", (-0.112, 1.072, -0.690), body)
    q = Pen(a)
    q.tube((-0.112, 1.066, -0.690), (-0.112, 1.100, -0.690), 0.0085, "safety", 10, 0.005, lv=1)
    q.tube((-0.112, 1.098, -0.690), (-0.112, 1.500, -0.690), 0.0032, "graphite_dark", 6, 0.0018, open=3, lv=1)
    q.tube((-0.112, 1.488, -0.690), (-0.112, 1.520, -0.690), 0.0080, "safety", 10, lv=1)

    tb = r.part("Turbo", (0, NACELLE.y, NACELLE.z), body, stage=1)
    turbo(r, tb)
    for s, t in ((-1, "L"), (1, "R")):
        turbo_wheel(r.part("Turborad_" + t, mir(NACELLE, s) + Vector((0, 0, 0.160)), tb), s)
        bg = r.part("Satteltasche_" + t, (s * 0.200, LID_Y, -0.733), body, stage=2)
        bag(r, bg, s)
        bag_lid(r, r.part("Taschendeckel_" + t, (s * 0.219, 1.000, -0.733), bg), s)
    sprint(r, r.part("Sprintmodul", (0, 1.080, -0.790), body, stage=3))

    motions(r)
    r.anchor("Sitzpunkt", (0, 1.112, -0.230), body)
    for s, t in ((-1, "L"), (1, "R")):
        r.anchor("Hand_" + t, (s * GRIP.x, GRIP.y, GRIP.z), bar)
        r.anchor("Fuss_" + t, (s * (PEG.x + 0.075), PEG.y + 0.018, PEG.z), body)
        r.anchor("Turbopunkt_" + t, (s * NACELLE.x, NACELLE.y, NACELLE.z - 0.170), tb)
        r.anchor("Sprintpunkt_" + t, (s * 0.072, 1.168, -1.090), "Sprintmodul")
    r.anchor("Augpunkt", (0, 1.850, 0), body)
    r.anchor("Schubpunkt", (0, JET.y, JET.z - 0.170), body)
    r.anchor("Schwebepunkt0", FRONT - Vector((0, 0.104, 0)), g0)
    r.anchor("Schwebepunkt1", REAR - Vector((0, 0.104, 0)), g1)
    r.anchor("Lichtpunkt", (0, EYE.y, EYE.z + 0.090), body)


# Signals of the game's vehicle rig (Vehicles/VehicleRig.cs)
ALWAYS, RIDDEN, PARKED, SPEED, STEERING, THROTTLE, BRAKE, SPRINT = "always", "ridden", "parked", "speed", "steering", "throttle", "brake", "sprint"


def motions(r):
    """Axis, range and hint per moving part, plus the suggested rows (move, amount, signal) for Vehicles/VehicleMotions.cs."""
    m = r.motion
    m("Lenker", "turn", Y, -22, 22, "handlebar, + steers to the right", [("Turn", 22, STEERING)])
    m("Lenkgabel", "turn", Y, -22, 22, "fork with the front fan, follows the handlebar a little slower (ease 3 instead of 6)", [("Turn", 22, STEERING)])
    m("Tauchgabel", "slide", Y, -0.030, 0.030, "front suspension, + pushes the fan up into the fork: dives on braking, floats a little while riding",
      [("Slide", 0.025, BRAKE), ("Slide", -0.012, THROTTLE), ("Bob", 0.006, RIDDEN)])
    m("Gondel0", "turn", X, -14, 14, "front fan on its gimbal, + tips its front edge down: forward on throttle, back on braking",
      [("Turn", 12, THROTTLE), ("Turn", -12, BRAKE), ("Sway", 1.5, ALWAYS)])
    m("Gondel1", "turn", X, -14, 14, "rear fan, like Gondel0 with about 70 % of its angle", [("Turn", 9, THROTTLE), ("Turn", -9, BRAKE), ("Sway", 1.5, ALWAYS)])
    for i in (0, 1):
        m(f"Schweber{i}", "spin", Y, 0, 1400, "rotor; the old code turns it 60 deg/s parked and 360 deg/s ridden, faster looks better",
          [("Spin", 90, ALWAYS), ("Spin", 420, RIDDEN), ("Spin", 900, SPEED)])
        m(f"Ring{i}", "spin", Y, -90, 90, "light ring below the duct, slowly against the rotor (the old code turns it with the rotor)", [("Spin", -25, ALWAYS), ("Spin", -50, SPEED)])
    m("Schwinge", "turn", X, -5, 5, "rear suspension, + lifts the rear fan towards the body (spring compressed): squats on throttle",
      [("Turn", 3.5, THROTTLE), ("Turn", -3, BRAKE), ("Sway", 0.6, RIDDEN)])
    for t in "LR":
        m("Feder_" + t, "scale", Y, 0.93, 1.07, "coil spring, pivot = upper eye. No row needed: unscaled its lower end stays hidden in the cup of the swing arm. "
          "Exact: scale y = 1 - 0.0134 x Schwinge angle in degrees")
    m("Gasgriff", "turn", X, -40, 0, "throttle grip, - turns towards the rider", [("Turn", -40, THROTTLE)])
    m("Hebel_R", "turn", Y, 0, 14, "brake lever, + pulls it to the grip", [("Turn", 14, BRAKE)])
    m("Hebel_L", "turn", Y, -14, 0, "left lever, - pulls it to the grip", [("Turn", -14, BRAKE)])
    m("Zeiger", "turn", GAUGE_AXIS, -120, 120, "speed needle, + is clockwise for the rider; rest = straight up, so zero needs the constant row",
      [("Turn", -120, ALWAYS), ("Turn", 200, SPEED), ("Turn", 40, SPRINT)])
    for t in "LR":
        m("Lid_" + t, "turn", X, -15, 68, "lamp lid, + closes: half shut while parked, wide open on sprint (a blink would need a pulse signal)",
          [("Turn", 40, PARKED), ("Turn", -15, SPRINT)])
    m("Kieme_R", "turn", Y, -32, 0, "radiator gill, - opens outwards with speed, flutters on sprint", [("Turn", -26, SPEED), ("Sway", 4, SPRINT)])
    m("Kieme_L", "turn", Y, 0, 32, "mirror image of Kieme_R", [("Turn", 26, SPEED), ("Sway", 4, SPRINT)])
    for t in "LR":
        m("Staender_" + t, "turn", X, -90, 0, "stand leg: 0 = folded under the engine, -90 = foot on the ground (y 0.007 of the model)", [("Turn", -90, PARKED)])
    m("Fussraste_R", "turn", Z, 0, 50, "foot peg, + folds up while parked", [("Turn", 50, PARKED)])
    m("Fussraste_L", "turn", Z, -50, 0, "mirror image of Fussraste_R", [("Turn", -50, PARKED)])
    m("Bremsklappe_R", "turn", X, -25, 45, "air brake behind the winglet, + lifts its rear edge: both up on braking, against each other in curves",
      [("Turn", 45, BRAKE), ("Turn", 12, STEERING)])
    m("Bremsklappe_L", "turn", X, -25, 45, "like Bremsklappe_R, the steering part the other way", [("Turn", 45, BRAKE), ("Turn", -12, STEERING)])
    for k in range(6):
        m(f"Schubklappe{k}", "turn", petal_axis(k), 0, 24, "jet petal (0 = top, clockwise seen from behind), + opens; every petal has its own axis",
          [("Turn", 3, RIDDEN), ("Turn", 7, THROTTLE), ("Turn", 14, SPRINT)])
    m("Schubrad", "spin", Z, 0, 1800, "turbine wheel in the jet", [("Spin", 200, RIDDEN), ("Spin", 1400, THROTTLE)])
    m("Schubkern", "slide", Z, -0.075, 0.030, "glowing flame core: - pushes it out of the jet, + draws it in (dark jet while parked)",
      [("Slide", 0.030, PARKED), ("Slide", -0.035, THROTTLE), ("Slide", -0.040, SPRINT), ("Swell", 0.25, SPRINT)])
    m("Antenne0", "turn", X, -18, 18, "whip aerial, - bends it back: with speed, always trembling a little (a second Sway about z looks livelier)",
      [("Turn", -14, SPEED), ("Sway", 3, ALWAYS)])
    for t in "LR":
        m("Turborad_" + t, "spin", Z, 0, 1800, "compressor wheel of the turbo (stage 1)", [("Spin", 250, RIDDEN), ("Spin", 1300, SPEED)])
    m("Taschendeckel_R", "turn", Z, 0, 75, "lid of the case (stage 2), + opens. None of today's signals fits (it wants 'cargo is being moved'); leave it shut until there is one")
    m("Taschendeckel_L", "turn", Z, -75, 0, "mirror image of Taschendeckel_R")


# ------------------------------------------------------------------ preview and checks
OPEN = {"Lenkgabel": 20, "Lenker": 20, "Gondel0": 12, "Gondel1": 9, "Schwinge": 4, "Zeiger": 70, "Lid_L": -15, "Lid_R": -15, "Kieme_R": -30, "Kieme_L": 30, "Bremsklappe_L": 40,
        "Bremsklappe_R": 40, "Antenne0": -12, "Gasgriff": -30, "Taschendeckel_R": 70, "Taschendeckel_L": -70, **{f"Schubklappe{k}": 24 for k in range(6)}}
PARKED = {"Staender_L": -90, "Staender_R": -90, "Fussraste_R": 50, "Fussraste_L": -50, "Lid_L": 45, "Lid_R": 45}
POSES = {
    "offen": dict(turns=OPEN, slides={"Tauchgabel": (0, -0.02, 0), "Schubkern": (0, 0, -0.07)}),
    "bewegt": dict(turns={**OPEN, "Staender_L": -90, "Staender_R": -90}, slides={"Schubkern": (0, 0, -0.07)}),
    "gegen": dict(turns={"Lenkgabel": -22, "Lenker": -22, "Gondel0": -14, "Gondel1": -14, "Schwinge": -5, "Bremsklappe_L": -25, "Bremsklappe_R": -25, "Lid_L": 68, "Lid_R": 68}, slides={"Tauchgabel": (0, 0.03, 0)}),
    "geparkt": dict(turns=PARKED),
}
FIXED = ("Rumpf", "Lenkgabel", "Schwinge", "Turbo", "Satteltasche_L", "Satteltasche_R")
CLEAR = [(pose, part, others) for pose in ("offen", "gegen") for part, others in (
    ("Gondel0", ("Rumpf", "Lenkgabel", "Staender_L", "Staender_R", "Turbo")), ("Gondel1", ("Rumpf", "Satteltasche_L", "Satteltasche_R", "Staender_L", "Staender_R", "Schubklappe3")),
    ("Schweber0", ("Gondel0", "Ring0")), ("Schweber1", ("Gondel1", "Ring1")), ("Lenkgabel", ("Rumpf", "Turbo")), ("Lenker", ("Turbo", "Rumpf")), ("Schwinge", ("Satteltasche_L", "Satteltasche_R")),
    ("Bremsklappe_L", ("Schubklappe1", "Schubklappe2", "Schubklappe4", "Schubklappe5", "Sprintmodul", "Satteltasche_L")), ("Schubkern", ("Schubrad",)),
    ("Taschendeckel_R", ("Rumpf", "Sprintmodul")), ("Taschendeckel_L", ("Rumpf", "Sprintmodul")), ("Lid_R", ("Rumpf",)), ("Kieme_R", ("Lenkgabel",)),
    ("Schubklappe0", ("Sprintmodul", "Schubklappe1", "Schubklappe5")), ("Antenne0", ("Sprintmodul",)))] + \
    [("geparkt", "Staender_R", ("Gondel0", "Gondel1", "Schwinge")), ("geparkt", "Fussraste_R", ("Rumpf",))]

# Contacts that are the mechanism itself (fahrzeug_audit.py)
AUDIT_ALLOW = (
    ("motion", "Tauchgabel", "Lenkgabel", None, 0, "telescopic fork: the rod slides in its sleeve and its lower end dips into the closed joint drum, the brake hose into its box, out of sight"),
    ("motion", "Feder_?", "Schwinge", None, 0, "the coil only stretches together with the swing arm; alone its lower end sinks into the spring cup"),
    ("motion", "Schwinge", "Feder_?", None, 0, "the swing arm lifts the spring cup over the lower end of the coil, which stays hidden in the cup (see the hint of Feder_L/R)"),
)

# seated figure of 1.8 m (right side, mirrored for the left): eyes at the game's camera
RIDER = {"hip": (0, 1.205, -0.250), "chest": (0, 1.500, -0.135), "head": (0, 1.790, -0.050), "thigh": (0.105, 1.185, -0.220), "knee": (0.262, 1.010, 0.165), "ankle": (0.292, 0.610, -0.160),
         "toe": (0.300, 0.575, -0.020), "shoulder": (0.190, 1.560, -0.110), "elbow": (0.345, 1.340, 0.060), "hand": (0.365, 1.285, 0.320)}
MID = (0, 0.86, -0.02)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=16, distance=3.75, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=3, distance=3.75, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=20, distance=3.75, stage=0)),
    ("oben", dict(target=MID, yaw=90, pitch=78, distance=4.0, stage=0)),
    ("cockpit", dict(target=(0, 1.18, 0.42), yaw=24, pitch=38, distance=1.75, stage=0)),
    ("ausbau", dict(target=MID, yaw=142, pitch=18, distance=3.75, stage=3)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=20, distance=3.75, stage=3)),
    ("bewegt", dict(target=MID, yaw=40, pitch=14, distance=3.75, stage=3, pose="bewegt")),
    ("bewegt_vorne", dict(target=MID, yaw=215, pitch=14, distance=3.75, stage=3, pose="bewegt")),
    ("geparkt", dict(target=MID, yaw=232, pitch=10, distance=3.75, stage=0, pose="geparkt")),
    ("fahrer", dict(target=(0, 1.02, 0), yaw=-112, pitch=8, distance=4.3, stage=1, dummy=True)),
    ("ich", dict(eye=(0, 1.85, 0.0), target=(0, 1.15, 1.0), fov=70, stage=1)),
    ("ich_bewegt", dict(eye=(0, 1.85, 0.0), target=(0, 1.15, 1.0), fov=70, stage=3, pose="offen")),
    ("unten", dict(target=(0, 0.75, 0), eye=(1.9, 0.12, 2.6), fov=32, stage=0)),
    ("duese", dict(target=(0, 0.95, -0.95), yaw=28, pitch=12, distance=1.9, stage=0)),
    ("nase", dict(target=(0, 0.85, 0.85), yaw=205, pitch=10, distance=2.0, stage=0)),
    ("lod1", dict(target=MID, yaw=218, pitch=16, distance=3.75, stage=3, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=16, distance=3.75, stage=3, level=2)),
)
# Numbers the game needs besides the motion table
RIG = {"groundClearance": 0.386, "standFootY": 0.007, "springPerDegree": -0.0134, "petals": 6, "needleZero": -120, "needleFull": 120, "seat": [0, 1.112, -0.230], "eye": [0, 1.85, 0]}
