"""f02 heavy hover hauler (HoverHauler): petrol bonnet and hold roof, light armour panels, graphite chassis, orange joints.

A long-nosed hover truck: four ducted fans on outriggers (each pod tilts on an inboard gimbal), an open cockpit in the middle
with a bucket seat, a yoke on a tilted column, two side levers and two pedals, a big cargo hold behind it with two gull-wing
lids hinged on the centre spine and a tailgate, two thrust nozzles with four petals each, four folding landing struts.
Stage parts: Seitenbunker_L/R (stage 1, more hold), Transferstrahl (stage 2, telescopic beam emitter on the hold front),
Booster (stage 3, speed: two rocket nacelles on the bunkers), Fangschale (stage 4, receiver dish for the beam throw).

Unity space, metres, z = driving direction, ground = y 0 (the fan pods hover 0.33 m above it). Conventions: fahrzeug_kit.py.

The game places the model under the rider: the crew figure stands upright in the origin, the first-person eye is at
(0, 1.85, 0) (VehicleBay: model = rider centre - 1.05 m). The seat is placed so that a SEATED rider of 1.8 m has his eyes
exactly there; everything in front of the eye stays below the line of sight.
"""
import math
from functools import partial

from mathutils import Vector
from mathutils.bvhtree import BVHTree

from fahrzeug_kit import (K, X, Y, Z, Hull, Pen, axis_frame, ball, bone_frame, circle, fan, limb, outline, patch,  # noqa: F401
                          rounded_rect, sector, shell, trs, turned, add_open)

NAME = "HoverHauler"
CATEGORY = "Vehicles"
DESCRIPTION = ("Schwerer Schwebe-Transporter: vier kippbare Mantelschrauben an Auslegern, offenes Cockpit mit Steuerhorn, "
               "Laderaum mit Fluegeldeckeln und Heckklappe, zwei Schubduesen, Landestuetzen. Ausbau: Seitenbunker, "
               "Transferstrahl, Booster, Fangschale. Pivot = Boden.")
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
PK, PH = 1.20, 1.35                                     # radial and axial scale of a pod against the bike's fan
RK, RH = PK / 1.05, PH / 1.25                           # the same against the numbers written below (drawn for 1.05 / 1.25)
HUB = 0.500 * RK                                        # gimbal drum: this far inboard of the pod centre
STRUTS = (Vector((-0.70, 0.58, 1.00)), Vector((0.70, 0.58, 1.00)), Vector((-0.70, 0.58, -1.00)), Vector((0.70, 0.58, -1.00)))
STRUT_LEN = 0.573                                       # pivot to the sole, deployed: sole at y 0.007
JX, JY, JZ = 0.50, 0.74, -2.955                         # nozzles: x, y, hinge plane of the petals
PETAL_R = 0.190
LAMP = Vector((0.360, 1.000, 3.040))                    # right headlamp
LAMP_R = 0.100
LID_Z = 0.030
YOKE = Vector((0, 1.380, 0.380))                        # hub of the yoke
YOKE_AXIS = tuple(Vector((0, 0.110, -0.220)).normalized())
COLUMN = Vector((0, 1.240, 0.660))                      # where the column leaves the dash
DASH_N = Vector((0, 0.659, -0.753))                     # dash face normal (towards the eye)
DASH_V = Vector((0, 0.753, 0.659))                      # up along the dash face
DIAL = (Vector((-0.360, 1.392, 0.533)), Vector((0.360, 1.392, 0.533)))
GILL = Vector((0.845, 0.960, 1.640))                    # hinge of the right gill (front edge)
LID_HINGE = 0.035                                       # cargo lids: hinge x beside the spine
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

NOSE = Hull([                                           # z, top, waist, bottom, half width, exponents
    (0.60, 1.45, 0.96, 0.66, 0.88, 3.0, 4.0), (0.95, 1.44, 0.95, 0.64, 0.86, 3.0, 4.0), (1.50, 1.40, 0.93, 0.62, 0.80, 2.9, 4.0),
    (2.10, 1.34, 0.92, 0.61, 0.75, 2.8, 4.0), (2.65, 1.27, 0.91, 0.61, 0.69, 2.7, 3.8), (2.95, 1.20, 0.90, 0.63, 0.61, 2.6, 3.5),
    (3.08, 1.12, 0.90, 0.67, 0.50, 2.5, 3.2), (3.13, 1.04, 0.90, 0.72, 0.34, 2.4, 3.0)])
KEEL = Hull([
    (2.80, 0.84, 0.76, 0.68, 0.36, 3.5, 3), (2.50, 0.86, 0.72, 0.58, 0.52, 4, 3), (1.20, 0.82, 0.70, 0.56, 0.60, 4, 3),
    (-1.20, 0.82, 0.70, 0.56, 0.60, 4, 3), (-2.25, 0.92, 0.74, 0.58, 0.58, 4, 3), (-2.58, 0.94, 0.80, 0.68, 0.40, 4, 3)])
SILLS = [Hull([(0.76, 1.30, 1.02, 0.72, 0.13, 2.4, 4, s * 0.81), (0.60, 1.34, 1.02, 0.70, 0.15, 2.6, 4, s * 0.80),
               (-0.70, 1.34, 1.02, 0.70, 0.15, 2.6, 4, s * 0.80), (-0.90, 1.34, 1.02, 0.70, 0.15, 2.6, 4, s * 0.80)]) for s in (-1, 1)]
HOLD = Hull([
    (-3.08, 2.02, 1.48, 0.945, 1.06, 6, 8), (-3.02, 2.08, 1.48, 0.88, 1.12, 6, 6), (-0.90, 2.08, 1.48, 0.88, 1.12, 6, 6),
    (-0.84, 2.02, 1.48, 0.92, 1.06, 6, 6)])
SEAT = Hull([
    (0.02, 1.10, 1.04, 0.96, 0.17, 2.2, 3), (-0.04, 1.13, 1.04, 0.95, 0.23, 2.6, 3), (-0.28, 1.14, 1.04, 0.95, 0.25, 2.8, 3),
    (-0.42, 1.14, 1.04, 0.95, 0.24, 2.8, 3), (-0.48, 1.12, 1.04, 0.96, 0.20, 2.6, 3)])
BUNKERS = [Hull([(-1.28, 1.80, 1.49, 1.18, 0.12, 4, 4, s * 1.24), (-1.34, 1.86, 1.49, 1.13, 0.155, 4.5, 4.5, s * 1.25),
                 (-2.36, 1.86, 1.49, 1.13, 0.155, 4.5, 4.5, s * 1.25), (-2.42, 1.80, 1.49, 1.18, 0.12, 4, 4, s * 1.24)]) for s in (-1, 1)]


SINK = (0.006, 0.040, 0.070)                            # hidden rim of a panel below the surface, per level: coarse bodies sag


def mir(v, s):
    return Vector((v[0] * s, v[1], v[2]))


def side_frame(x, s=1):
    """Plates in the y-z plane: local x = z, local y = y, thickness along x (outwards for s = -1 too)."""
    return bone_frame((x, 0, 0), Z, Y, (s, 0, 0))


def top_frame(y):
    """Plates in the x-z plane: local x = x, local y = z, thickness along y."""
    return bone_frame((0, y, 0), X, Z, Y)


def rear_frame(z):
    return bone_frame((0, 0, z), X, Y, Z)


# ------------------------------------------------------------------ body: shells
def bulk(part, hull, stations, off, color, na):
    """Closed body like Hull.core, with its sections at given places: close together where the hull changes, none where it runs
    straight. Every level of detail so keeps the same outline, and the skins find the body right below them."""
    verts, faces = [], []
    for z in stations:
        for k in range(na):
            p = hull.at(z, 360.0 * k / na, off)
            verts.append((p.x, p.y, z))
    n = len(stations) - 1
    for i in range(n):
        for k in range(na):
            j = (k + 1) % na
            faces.append((i * na + k, i * na + j, (i + 1) * na + j, (i + 1) * na + k))
    faces += [tuple(range(na))[::-1], tuple(range(n * na, (n + 1) * na))]
    part.add((verts, faces), None, color, keep=True)
    part.tool.__dict__.setdefault("hull_cores", {}).setdefault((id(hull), part.tool.lod), []).append(
        BVHTree.FromPolygons([Vector(v) for v in verts], faces, all_triangles=False, epsilon=0.0))


def core(r, body):
    # coarse skins sag between their few points: the big bodies below them step back there
    nose = (range(13), (0, 2, 4, 6, 8, 10, 11, 12), (0, 5.17, 8.49, 11.48, 12))[r.lod]      # level 2: in the gaps between the panels
    bulk(body, NOSE, [0.60 + 2.53 * k / 12 for k in nose], (-0.004, -0.004, -0.020)[r.lod], "graphite_dark", (30, 16, 10)[r.lod])
    keel = ((0, 1, 2, 3, 4, 5, 12, 13, 14, 15, 16, 17, 18), (0, 2, 4, 5, 12, 14, 16), (0, 2, 5, 12, 16))[r.lod]      # levels 1 and 2: no flat run-out
    bulk(body, KEEL, [-2.58 + 5.38 * k / 18 for k in keel], 0.0, "graphite_dark", (18, 10, 8)[r.lod])
    bulk(body, HOLD, (-3.08, -2.80, -1.12, -0.84), (-0.004, -0.012, -0.030)[r.lod], "graphite", (52, 28, 16)[r.lod])
    for h in SILLS:
        bulk(body, h, (-0.90, 0.483, 0.76), (-0.004, -0.014, -0.004)[r.lod], "graphite_dark", (20, 10, 8)[r.lod])


def hoop(part, hull, z, half, a0, a1, lift, sink, color):
    """Narrow raised band round the flank of a hull, on both sides. Its points sit close together where the section bends and
    far apart where it is flat, so it never sags into the panels it crosses (a skin spreads them evenly)."""
    lod = part.tool.lod
    if lod > 1:
        return
    sag, steps = 0.0030, 240
    line = [hull.raw(z, a0 + (a1 - a0) * i / steps) for i in range(steps + 1)]

    def bow(i, j):
        d = (line[j] - line[i]).normalized()
        return max(((p - line[i]) - d * (p - line[i]).dot(d)).length for p in line[i:j + 1])
    rows = [0]
    while rows[-1] < steps:
        j = steps
        while j - rows[-1] > 1 and bow(rows[-1], j) > sag:
            j -= 1
        rows.append(j)
    b = 0.005 if lod == 0 else 0.0
    sec = [(-half, -sink), (-half, lift - b), (-half + b, lift), (half - b, lift), (half, lift - b), (half, -sink)]
    if not b:
        sec = [sec[0], sec[1], sec[4], sec[5]]
    m = len(sec)
    for flip in (False, True):
        verts, faces = [], []
        for i in rows:
            a = a0 + (a1 - a0) * i / steps
            for dz, off in sec:
                p = hull._seated(part, z + dz, a, off, lift, flip) if off < 0 else hull.at(z + dz, a, off)
                verts.append(Vector((-p.x, p.y, p.z)) if flip and off >= 0 else p)
        for k in range(len(rows) - 1):
            faces += [(k * m + i, k * m + i + 1, (k + 1) * m + i + 1, (k + 1) * m + i) for i in range(m - 1)]
        e = (len(rows) - 1) * m
        faces += [tuple(range(m))[::-1], tuple(range(e, e + m))]
        mid = ((len(rows) - 1) // 2) * (m - 1) + (m - 1) // 2
        n = hull.normal(z, (a0 + a1) / 2)
        add_open(part, verts, faces, color, mid, Vector((-n.x, n.y, n.z)) if flip else n)


def bonnet(r, body):
    """Long nose: petrol top, light flanks, orange seams, gills, vents."""
    S = partial(NOSE.skin, sink=SINK[r.lod])
    # top: three petrol plates with a raised spine between them
    S(body, 2.42, 3.02, 32, 88.5, "petrol", 0.016, corner=0.06, slant=(0.0, -0.06), res=0.10)
    S(body, 1.72, 2.36, 32, 88.5, "petrol", 0.016, corner=0.06, res=0.10)
    S(body, 0.66, 1.66, 34, 88.5, "petrol", 0.016, corner=0.06, slant=(0.05, 0.0), res=0.10)
    S(body, 0.70, 3.00, 88.8, 91.2, "graphite", 0.010, corner=0.006, mirror=False, res=0.08, lv=1)
    # flanks: light plates around the gill, orange waist band
    S(body, 1.74, 2.92, -22, 27, "hull", 0.015, corner=0.05, slant=(0.0, -0.05), res=0.09)
    S(body, 0.66, 1.18, -22, 27, "hull", 0.015, corner=0.05, res=0.09)
    S(body, 1.22, 1.70, 16, 27, "hull", 0.015, corner=0.03, res=0.072)
    S(body, 0.66, 2.96, 27.8, 30.8, "safety", 0.012, corner=0.008, res=0.10, lv=1)
    S(body, 0.70, 2.90, -38, -26, "graphite", 0.012, corner=0.02, res=0.10, lv=1)
    # light lines along the flank
    for z0, z1 in ((1.90, 2.70), (0.75, 1.08)):
        S(body, z0 - 0.012, z1 + 0.012, -2 - 4.5, -2 + 4.5, "graphite_dark", 0.0165, corner=0.010, bevel=0.0, res=0.08, lv=0)
        S(body, z0, z1, -2 - 2.5, -2 + 2.5, "glow_cyan", 0.0190, corner=0.006, bevel=0.0, res=0.08, lv=2)
    b = Pen(body)
    for s in (-1, 1):
        # gill housing: radiator box standing out of the flank, the gill is a part of its own
        b.box((s * 0.790, 0.960, 1.460), (0.090, 0.200, 0.360), "graphite", bevel=0.010, lv=2)
        for i in range(6):
            b.box((s * 0.8342, 0.960, 1.320 + i * 0.056), (0.006, 0.150, 0.018), "glow_cyan" if i % 2 else "iron", bevel=0, lv=0)
        # screws on the plates
        for z, a in ((0.80, 12), (1.10, 12), (1.82, 10), (2.40, 8), (2.82, 4), (1.00, 60), (1.55, 60), (1.85, 60), (2.25, 60), (2.55, 58), (2.92, 52)):
            q = Pen(body, NOSE.frame(z, a if s > 0 else 180 - a, 0.0150 if z < 2.8 else 0.0130))    # the nose bends, its panels sag
            q.screw((0, 0, 0), Z, 0.0085)
        # hazard plate and vent slots on the bonnet shoulders
        q = Pen(body, NOSE.frame(2.66, 70 if s > 0 else 110, 0.0175))
        for i in range(5):
            q.box((-0.10 + i * 0.05, 0, 0.002), (0.022, 0.12, 0.006), "graphite_dark", bevel=0.002, lv=0)
        q = Pen(body, NOSE.frame(1.20, 70 if s > 0 else 110, 0.0175))
        q.hazard((0, 0, 0.001), (0.200, 0.040, 0.005), 6)
        # tow eye at the front flank
        q = Pen(body, NOSE.frame(2.80, -10 if s > 0 else 190, 0.016))
        q.box((0, 0, 0.010), (0.080, 0.060, 0.020), "safety", bevel=0.006, lv=1)
    # air scoop on the bonnet
    yf, yr = NOSE.at(2.30, 90).y, NOSE.at(1.80, 90).y
    b.loft([[(-0.17, yf - 0.010, 2.300), (0.17, yf - 0.010, 2.300), (0.14, yf + 0.055, 2.270), (-0.14, yf + 0.055, 2.270)],
            [(-0.21, yr - 0.020, 1.800), (0.21, yr - 0.020, 1.800), (0.17, yr + 0.090, 1.830), (-0.17, yr + 0.090, 1.830)]], "petrol", 0.012, lv=2)
    b.box((0, yf + 0.022, 2.290), (0.240, 0.044, 0.024), "vent", bevel=0, lv=1)
    for i in range(3):
        b.box((-0.070 + i * 0.070, yf + 0.022, 2.296), (0.012, 0.040, 0.022), "graphite", bevel=0, lv=0)
    slope = math.degrees(math.atan2((yr + 0.090) - (yf + 0.055), 2.270 - 1.830))
    b.box((0, (yf + yr) / 2 + 0.078, 2.050), (0.040, 0.012, 0.400), "safety", (slope, 0, 0), 0.004, lv=1)


def face(r, body):
    """Front: twin lamps in petrol pods, grille, bumper with hazard stripes."""
    b = Pen(body)
    for s in (-1, 1):
        c = mir(LAMP, s)
        b.tube(c + Vector((0, 0, -0.120)), c + Vector((0, 0, 0.040)), LAMP_R + 0.024, "petrol", 30, open=1, lv=2)
        b.ring(c, Z, LAMP_R - 0.006, LAMP_R + 0.026, 0.030, 0.060, "safety", 30, 0.004, lv=1)
        b.lathe(c, Z, [(LAMP_R - 0.002, 0.036), (LAMP_R - 0.008, 0.062), (0.060, 0.078), (0.025, 0.086), (0, 0.087)], "glow_amber", 28, lv=2)
        b.ring(c, Z, 0.026, 0.034, 0.070, 0.090, "graphite", 20, 0.001, lv=0)
        b.screws(c + Vector((0, 0, 0.060)), Z, LAMP_R + 0.012, 6, 0.0055)
        # indicator on the outer side of the lamp pod
        b.box(c + Vector((s * 0.130, -0.075, -0.040)), (0.030, 0.050, 0.100), "graphite", bevel=0.006, lv=1)
        b.box(c + Vector((s * 0.146, -0.075, -0.040)), (0.006, 0.030, 0.080), "glow_amber", bevel=0.002, lv=1)
    # grille between the lamps
    b.box((0, 0.890, 3.130), (0.300, 0.200, 0.080), "graphite", bevel=0.012, lv=2)
    b.box((0, 0.890, 3.160), (0.260, 0.164, 0.040), "vent", bevel=0.002, lv=1)
    for i in range(5):
        b.box((0, 0.822 + i * 0.034, 3.174), (0.250, 0.010, 0.022), "chrome", (20, 0, 0), 0, lv=0)
    b.box((0, 1.000, 3.166), (0.090, 0.024, 0.024), "safety", bevel=0.004, lv=1)
    # bumper: graphite beam with an orange nose and hazard plate, tow hook
    limb(body, [(-0.700, 0.720, 2.960, 0.110, 0.120), (-0.540, 0.700, 3.120, 0.110, 0.130), (0.0, 0.700, 3.165, 0.110, 0.140),
                (0.540, 0.700, 3.120, 0.110, 0.130), (0.700, 0.720, 2.960, 0.110, 0.120)], "graphite", 3, 2, 0.35, up=Y)
    Pen(body, rear_frame(3.219)).hazard((0, 0.700, 0), (0.300, 0.070, 0.006), 6)
    for s in (-1, 1):
        b.box((s * 0.560, 0.700, 3.140), (0.110, 0.150, 0.060), "safety", (0, s * 22, 0), 0.012, lv=1)
        b.screw((s * 0.580, 0.740, 3.1645), (s * 0.4, 0, 1), 0.007)
        b.screw((s * 0.580, 0.660, 3.1645), (s * 0.4, 0, 1), 0.007)
    b.tube((0, 0.620, 3.170), (0, 0.620, 3.205), 0.026, "iron", 14, lv=1)
    b.ring((0, 0.620, 3.220), X, 0.016, 0.030, -0.008, 0.008, "safety", 18, lv=0)
    # chin plate
    b.box((0, 0.645, 2.950), (0.500, 0.040, 0.300), "graphite_dark", (13, 0, 0), 0.010, lv=1)


def cockpit(r, body):
    """Floor, dash with two dials and a screen, low windscreen, mirrors, consoles, bucket seat."""
    b = Pen(body)
    for i, h in enumerate(SILLS):
        s = (-1, 1)[i]
        h.skin(body, -0.86, 0.72, 50, 130, "petrol", 0.014, corner=0.05, mirror=False, res=0.076)     # two spans over the crest
        h.skin(body, -0.80, 0.66, -40 if s > 0 else 180 + 40, 30 if s > 0 else 180 - 30, "hull", 0.013, corner=0.05, mirror=False, res=0.14)
        h.skin(body, -0.10, 0.25, 128 if s > 0 else 12, 172 if s > 0 else 52, "rubber", 0.020, corner=0.03, mirror=False, res=0.08, lv=1)
        h.skin(body, -0.84, 0.70, 31 if s > 0 else 149, 35 if s > 0 else 145, "safety", 0.010, corner=0.006, mirror=False, res=0.08, lv=1)
        for z in (-0.70, -0.30, 0.10, 0.50):
            q = Pen(body, h.frame(z, 8 if s > 0 else 172, 0.013))
            q.screw((0, 0, 0), Z, 0.008)
        q = Pen(body, h.frame(0.20, -10 if s > 0 else 190, 0.0135))
        q.hazard((0, 0, 0.001), (0.240, 0.040, 0.005), 6)
        # grab handle on the outer side
        b.bar([(s * 0.952, 1.140, -0.520), (s * 0.990, 1.150, -0.500), (s * 0.990, 1.150, -0.220), (s * 0.952, 1.140, -0.200)], 0.012, "safety", 0.03, 8, lv=1)
    # floor with grip ribs
    b.box((0, 0.8015, -0.113), (1.350, 0.043, 1.446), "graphite", bevel=0.006, lv=2)     # 3 mm above the keel, its sides in the sills
    for i in range(9):
        b.box((0, 0.822, -0.700 + i * 0.140), (1.100, 0.016, 0.030), "graphite_dark", bevel=0, lv=0)
    # dash: side profile extruded across, face tilted towards the eye
    dash = [(0.460, 1.310), (0.600, 1.470), (0.660, 1.495), (0.720, 1.470), (0.720, 1.060), (0.540, 1.060), (0.460, 1.180)]
    Pen(body, side_frame(0)).plate(dash, -0.660, 0.660, "graphite", 0.012, 2, lv=2)
    Pen(body, side_frame(0)).plate([(0.600, 1.474), (0.660, 1.499), (0.700, 1.4825), (0.640, 1.466)], -0.620, 0.620, "safety", 0.003, lv=1)
    f = Pen(body, bone_frame(Vector((0, 1.390, 0.530)) + DASH_N * 0.001, X, DASH_V, DASH_N))
    f.box((0, 0, 0.004), (1.180, 0.170, 0.006), "graphite_dark", bevel=0.003, lv=1)
    for s in (-1, 1):
        g = Pen(body, dial_frame(s))
        g.tube((0, 0, -0.004), (0, 0, 0.012), 0.070, "graphite", 30, open=3, lv=1)
        g.ring((0, 0, 0.006), Z, 0.060, 0.072, 0, 0.016, "chrome", 30, 0.002, lv=1)
        g.tube((0, 0, 0.008), (0, 0, 0.0145), 0.061, "dial", 30, chamfer=0, open=1, lv=1)
        for k in range(11):
            a = math.radians(210 - 24 * k)
            m = trs((math.cos(a) * 0.050, math.sin(a) * 0.050, 0.0158), (0, 0, 210 - 24 * k))
            Pen(body, g.m @ m).box((0, 0, 0), (0.011, 0.0032, 0.0016), "glow_red" if k > 8 else "glow_cyan", bevel=0, lv=0)
        # switch row and small display beside the dial
        for i in range(3):
            g.tube((s * 0.110, 0.040 - i * 0.035, -0.004), (s * 0.110, 0.040 - i * 0.035, 0.010), 0.008, ("safety", "hazard", "glow_mint")[i], 10, chamfer=0.001, open=1, lv=0)
        g.box((s * 0.195, 0.0, 0.004), (0.090, 0.100, 0.012), "graphite_dark", bevel=0.003, lv=1)
        for i in range(4):
            h = (0.016, 0.030, 0.046, 0.060)[i if s > 0 else 3 - i]
            g.box((s * 0.195 - 0.030 + i * 0.020, -0.034 + h / 2, 0.0115), (0.012, h, 0.002), "glow_cyan" if s > 0 else "glow_mint", bevel=0, lv=0)
    # centre screen above the column: cargo display
    sc = Pen(body, bone_frame(Vector((0, 1.448, 0.590)) + DASH_N * 0.0125, X, DASH_V, DASH_N))      # its frame lies on the dash plate
    sc.box((0, 0, 0), (0.230, 0.070, 0.012), "graphite", bevel=0.004, lv=1)
    sc.box((0, 0, 0.0055), (0.200, 0.052, 0.005), "dial", bevel=0.001, lv=0)
    for i in range(8):
        sc.box((-0.084 + i * 0.024, -0.006, 0.0095), (0.016, 0.026, 0.002), "glow_cyan" if i < 5 else "graphite_dark", bevel=0, lv=0)
    # steering column, straight out of the dash
    b.tube(COLUMN, YOKE - Vector(YOKE_AXIS) * 0.045, 0.038, "graphite", 18, 0.032, lv=2)
    # windscreen: curved dark glass in front of the dash, its top stays under the line of sight
    def glass(u, v):
        e = 2 * u - 1
        p = Vector((0.600 * e, 1.468 + 0.110 * v, 0.700 - 0.090 * e * e - 0.035 * v))
        n = Vector((0.30 * e, 0.29, 1)).normalized()
        return p, n
    patch(body, glass, 16, 3, 0.008, "visor")
    edge = [tuple(glass(u / 16, 1)[0] + Vector((0, 0.004, 0))) for u in range(17)]
    turn = math.radians(-16)                             # a corner of the edge bar points along the slope of the glass
    rim = [(0.008 * math.cos(turn + math.pi * k / 3), 0.008 * math.sin(turn + math.pi * k / 3)) for k in range(6)] if r.lod == 0 else circle(0.008, 4)
    edge[0], edge[-1] = (edge[0][0] - 0.004,) + edge[0][1:], (edge[-1][0] + 0.004,) + edge[-1][1:]      # past the ends of the glass
    if r.lod < 2:
        body.add(K.geo_sweep(edge if r.lod == 0 else edge[::2], rim), None, "safety", keep=True)
    for s in (-1, 1):
        p = glass(0.5 + 0.5 * s, 0.4)[0]
        b.box(p + Vector((s * 0.010, 0, 0)), (0.034, 0.110, 0.050), "graphite", bevel=0.008, lv=1)
        # mirror on a stalk at the front corner of the sill, its foot 3 cm inside
        b.hose([(s * 0.870, 1.285, 0.590), (s * 0.960, 1.420, 0.620), (s * 1.060, 1.560, 0.600)], 0.010, "graphite", 0.05, 7, lv=1)
        m = Pen(body, axis_frame(Vector((s * 1.090, 1.580, 0.590)), Vector((-s * 0.18, 0.10, -1))))
        m.plate(outline((-0.060, 0.0, 0.044), (0.060, 0.0, 0.044), step=20), -0.020, 0.006, "petrol", 0.006, lv=1)
        m.plate(outline((-0.060, 0.0, 0.037), (0.060, 0.0, 0.037), step=20), 0.005, 0.0075, "chrome", 0.001, lv=0)
        # lever consoles on the sills
        b.box((s * 0.700, 1.355, 0.180), (0.140, 0.040, 0.220), "graphite", bevel=0.010, lv=1)
        b.box((s * 0.700, 1.377, 0.180), (0.060, 0.006, 0.170), "vent", bevel=0, lv=0)
        for i in range(3):
            b.tube((s * 0.745, 1.372, 0.110 + i * 0.030), (s * 0.745, 1.382, 0.110 + i * 0.030), 0.008, ("glow_cyan", "safety", "glow_red")[i], 10, chamfer=0.001, open=1, lv=0)
    seat(r, body)


def dial_frame(s):
    return bone_frame(DIAL[0 if s < 0 else 1] + DASH_N * 0.002, X, DASH_V, DASH_N)


GAUGE_AXIS = tuple(DASH_N)


def seat(r, body):
    """Bucket seat: cushion bands, backrest and headrest as curved pads on a graphite shell, pedestal on rails."""
    b = Pen(body)
    SEAT.core(body, -0.475, 0.015, -0.006 if r.lod < 2 else -0.018, "aubergine_dark", 10, 18)
    bands = [(-0.470, -0.385), (-0.372, -0.282), (-0.274, -0.184), (-0.176, -0.086), (-0.078, 0.010)]
    for z0, z1 in bands:
        SEAT.skin(body, z0, z1, 25, 155, "aubergine", 0.012, 0.004, 0.020, 0.007, mirror=False, res=0.08, lv=2)
    if r.lod == 0:
        for s in (-1, 1):
            a = 23.5 if s > 0 else 156.5
            line = [tuple(SEAT.at(-0.465 + 0.470 * i / 15, a, 0.007)) for i in range(16)]
            body.add(K.geo_sweep(line, circle(0.0055, 4)), None, "safety", keep=True)
    b.box((0, 0.890, -0.230), (0.360, 0.160, 0.380), "graphite", bevel=0.012, lv=2)
    for s in (-1, 1):
        b.box((s * 0.150, 0.8325, -0.230), (0.040, 0.035, 0.560), "chrome", bevel=0.006, lv=1)
    def back(depth, width, y0, y1, lift):
        def fn(u, v):
            x = (u - 0.5) * width
            y = y0 + (y1 - y0) * v
            z = -0.470 + 0.100 * (y - 1.10) / 0.62 + 0.25 * x * x + lift
            n = Vector((-0.5 * x, -0.16, 1)).normalized()
            return Vector((x, y, z)), n
        return fn
    patch(body, back(0, 0.500, 1.100, 1.740, 0.0), 10, 8, 0.080, "graphite")
    patch(body, back(0, 0.400, 1.150, 1.690, 0.055), 8, 8, 0.050, "aubergine")
    low, fwd = (1.760, 0.085) if r.lod < 2 else (1.730, 0.070)          # level 2 has no posts: the headrest sits on the backrest
    patch(body, back(0, 0.300, low, 1.910, fwd), 6, 3, 0.070, "aubergine")
    for s in (-1, 1):
        b.tube((s * 0.100, 1.700, -0.330), (s * 0.100, 1.790, -0.302), 0.012, "chrome", 10, lv=1)
        # side bolsters of the backrest
        limb(body, [(s * 0.245, 1.120, -0.420, 0.050, 0.070), (s * 0.262, 1.400, -0.380, 0.050, 0.075), (s * 0.245, 1.700, -0.350, 0.050, 0.065)],
             "safety", 3, 2, 0.45, up=Z, lv=1)
    # belt straps over the backrest
    for s in (-1, 1):
        b.box((s * 0.120, 1.430, -0.330), (0.040, 0.500, 0.008), "graphite_dark", (9, 0, 0), 0.002, lv=0)
        b.box((s * 0.120, 1.200, -0.366), (0.050, 0.040, 0.014), "chrome", (9, 0, 0), 0.003, lv=0)


def hold(r, body):
    """Cargo hold: panelled flanks, petrol roof corners, dark opening under the lids, centre spine, rear face, front wall."""
    S = partial(HOLD.skin, sink=SINK[r.lod])
    b = Pen(body)
    segs = ((-2.560, -1.940), (-1.880, -1.260), (-1.200, -0.910))
    for z0, z1 in segs:
        S(body, z0, z1, -26, 26, "hull", 0.016, corner=0.06, res=0.12)
    S(body, -3.000, -2.610, -26, 26, "graphite_dark", 0.006, corner=0.03, res=0.15)
    for z0, z1 in ((-3.000, -2.580), (-1.400, -0.910 if r.lod < 2 else -0.900)):
        S(body, z0, z1, 32, 87, "petrol", 0.015, corner=0.05, res=0.14 if r.lod != 1 else 0.10)
    S(body, -2.540, -1.400, 32, 56, "petrol", 0.015, corner=0.05, res=0.14)
    S(body, -3.000, -0.910, -60, -30, "graphite_dark", 0.012, corner=0.04, res=0.15)
    for z in (-2.590, -1.910, -1.230):
        hoop(body, HOLD, z, 0.024, -58, 58, 0.022, 0.006, "safety")
    S(body, -2.520, -0.960, -31.5, -28.5, "glow_cyan", 0.016, corner=0.004, bevel=0, res=0.15, lv=1)
    # dark opening below the lids with cross ribs
    S(body, LID_Z0 + 0.010, LID_Z1 - 0.010, 57, 123, "graphite_dark", 0.006, corner=0.02, mirror=False, res=0.15)
    for i in range(6):
        z = LID_Z0 + 0.12 + i * 0.17
        b.box((0, 2.086, z), (1.200, 0.010, 0.030), "hull_dark", bevel=0, lv=0)
    # centre spine: the lids hinge on it
    b.box((0, 2.095, (LID_Z0 + LID_Z1) / 2), (0.050, 0.050, LID_Z1 - LID_Z0 + 0.060), "graphite", bevel=0.010, lv=2)
    for z in (LID_Z0 + 0.06, (LID_Z0 + LID_Z1) / 2, LID_Z1 - 0.06):
        b.box((0, 2.124, z), (0.040, 0.012, 0.080), "safety", bevel=0.003, lv=0)
    for s in (-1, 1):
        q = Pen(body, side_frame(s * 1.136, s))
        # fill gauge near the front of the flank
        q.box((-1.050, 1.490, 0.004), (0.090, 0.380, 0.008), "graphite_dark", bevel=0.003, lv=1)
        for i in range(6):
            q.box((-1.050, 1.340 + i * 0.060, 0.008), (0.060, 0.040, 0.008), "glow_mint" if i < 4 else "hull_dark", bevel=0.002, lv=0 if i else 1)
        # number plate
        q.box((-2.250, 1.620, 0.004), (0.300, 0.110, 0.008), "plate", bevel=0.003, lv=1)
        for i, (w, h) in enumerate(((0.020, 0.060), (0.036, 0.020), (0.014, 0.060), (0.030, 0.040), (0.036, 0.060))):
            q.box((-2.330 + i * 0.040, 1.620, 0.009), (w * 0.8, h, 0.004), "graphite_dark" if i != 3 else "safety", bevel=0, lv=0)
        q.box((-2.250, 1.548, 0.009), (0.260, 0.008, 0.004), "petrol", bevel=0, lv=0)
        for z0, z1 in segs:
            for y in (1.300, 1.700):
                for e in (z0 + 0.07, z1 - 0.07):
                    q.screw((e, y, 0.0005), Z, 0.009)
    # ladder on the front right corner, above the sill
    for k in range(3):
        y = 1.460 + k * 0.200
        b.bar([(0.900, y, -0.845), (0.900, y, -0.790), (1.030, y, -0.790), (1.030, y, -0.845)], 0.013, "safety", 0.02, 6, lv=1)
    # front wall (behind the seat)
    w = Pen(body, rear_frame(-0.836))
    w.box((0, 1.520, 0), (1.700, 0.800, 0.012), "hull", bevel=0.010, lv=2)
    w.hazard((0, 1.075, 0.002), (1.500, 0.070, 0.008), 18)
    w.box((0, 0.870, -0.012), (1.300, 0.120, 0.030), "graphite", bevel=0.006, lv=1)
    for x in (-0.780, 0.780):
        for y in (1.180, 1.860):
            w.screw((x, y, 0.006), Z, 0.009)
    # cargo display on the left
    w.box((-0.470, 1.640, 0.010), (0.460, 0.300, 0.012), "graphite", bevel=0.008, lv=1)
    w.box((-0.470, 1.650, 0.016), (0.400, 0.220, 0.006), "dial", bevel=0.002, lv=1)
    for i in range(6):
        w.box((-0.620 + i * 0.060, 1.630, 0.0195), (0.040, 0.020 + 0.026 * min(i, 4), 0.003), "glow_mint" if i < 4 else "hull_dark", bevel=0, lv=0)
    w.box((-0.470, 1.520, 0.017), (0.300, 0.026, 0.006), "petrol", bevel=0.001, lv=0)
    w.box((-0.290, 1.745, 0.0195), (0.040, 0.012, 0.003), "glow_red", bevel=0, lv=0)
    # service hatch on the right
    w.box((0.470, 1.480, 0.009), (0.440, 0.560, 0.010), "graphite_dark", bevel=0.004, lv=1)
    w.box((0.470, 1.480, 0.016), (0.400, 0.520, 0.008), "hull_shade", bevel=0.006, lv=1)
    w.box((0.470, 1.640, 0.021), (0.180, 0.090, 0.004), "visor", bevel=0.002, lv=0)
    w.bar([(0.330, 1.420, 0.018), (0.330, 1.420, 0.050), (0.330, 1.300, 0.050), (0.330, 1.300, 0.018)], 0.011, "safety", 0.015, 6, lv=1)
    w.hazard((0.470, 1.270, 0.020), (0.360, 0.040, 0.006), 6)
    for x in (0.290, 0.650):
        for y in (1.230, 1.730):
            w.screw((x, y, 0.020), Z, 0.008)
    # two pipes and a junction box between them
    for x in (-0.110, 0.110):
        w.tube((x, 1.130, 0.040), (x, 1.960, 0.040), 0.022, "chrome", 12, lv=1)
        for y in (1.250, 1.800):
            w.box((x, y, 0.024), (0.060, 0.030, 0.040), "graphite", bevel=0.005, lv=1)
    w.box((0, 1.540, 0.040), (0.170, 0.200, 0.060), "safety", bevel=0.010, lv=1)
    w.box((0, 1.540, 0.071), (0.110, 0.140, 0.004), "graphite_dark", bevel=0.002, lv=0)
    w.tube((0.040, 1.590, 0.070), (0.040, 1.590, 0.080), 0.010, "glow_cyan", 10, chamfer=0, open=1, lv=0)
    w.tube((-0.040, 1.590, 0.070), (-0.040, 1.590, 0.080), 0.010, "glow_amber", 10, chamfer=0, open=1, lv=0)
    # tool box and extinguisher on the floor behind the seat
    b.box((0.450, 0.925, -0.660), (0.300, 0.230, 0.240), "graphite", bevel=0.012, lv=1)
    b.box((0.450, 1.050, -0.660), (0.310, 0.030, 0.250), "safety", bevel=0.008, lv=1)
    b.bar([(0.380, 1.064, -0.660), (0.380, 1.100, -0.660), (0.520, 1.100, -0.660), (0.520, 1.064, -0.660)], 0.009, "graphite_dark", 0.015, 6, lv=0)
    for x in (0.330, 0.570):
        b.box((x, 0.990, -0.535), (0.040, 0.030, 0.012), "chrome", bevel=0.002, lv=0)
    b.tube((-0.450, 0.812, -0.720), (-0.450, 1.180, -0.720), 0.060, "safety", 18, lv=1)
    b.lathe((-0.450, 1.180, -0.720), Y, [(0.055, -0.006), (0.050, 0.030), (0.024, 0.050), (0.024, 0.080), (0, 0.082)], "chrome", 16, lv=1)
    b.hose([(-0.430, 1.250, -0.720), (-0.380, 1.230, -0.700), (-0.390, 1.050, -0.660)], 0.010, "hose", 0.03, 6, lv=0)
    b.band((-0.450, 0, -0.720), Y, 0.060, 0.066, 1.000, 1.030, "graphite", 18, lv=0)
    b.box((-0.450, 1.015, -0.786), (0.060, 0.040, 0.030), "graphite", bevel=0.004, lv=0)
    # rear face: lamps and a hazard band below the tailgate
    q = Pen(body, rear_frame(-3.080))
    q.hazard((0, 1.020, -0.003), (1.800, 0.060, 0.008), 20, (0, 180, 0))
    for s in (-1, 1):
        q.box((s * 0.960, 1.500, -0.006), (0.060, 0.700, 0.014), "graphite_dark", bevel=0.004, lv=1)
        for i in range(3):
            q.box((s * 0.960, 1.320 + i * 0.180, -0.012), (0.040, 0.120, 0.010), "glow_red" if i < 2 else "glow_amber", bevel=0.002, lv=1)
    # beacon socket and aerial socket on the front roof corners
    b.tube(BEACON - Vector((0, 0.090, 0)), BEACON + Vector((0, 0.050, 0)), 0.075, "graphite", 22, open=1, lv=1)
    b.lathe(BEACON + Vector((0, 0.050, 0)), Y, [(0.052, -0.008), (0.052, 0.070), (0.040, 0.100), (0, 0.108)], "glow_amber", 20, lv=1)
    b.tube(AERIAL - Vector((0, 0.090, 0)), AERIAL + Vector((0, 0.040, 0)), 0.045, "graphite", 18, open=1, lv=1)
    # roof grips on the fixed roof
    for z in (-2.900, -2.700, -1.320, -1.000):
        for s in (-1, 1):
            b.box((s * 0.560, 2.100, z), (0.300, 0.014, 0.060), "graphite_dark", bevel=0.003, lv=0)
    # stage-0 cover where the stage-2 emitter will stand
    b.tube((0, 2.070, -1.120), (0, 2.115, -1.120), 0.200, "graphite", 28, lv=1)
    b.screws((0, 2.115, -1.120), Y, 0.170, 8, 0.008)


def chassis(r, body):
    """Outriggers with gimbal drums, strut brackets, keel ribs, battery cells, nozzle housings."""
    b = Pen(body)
    for i, c in enumerate(PODS):
        s = 1 if c.x > 0 else -1
        z, front = c.z, c.z > 0
        hub = c - Vector((s * HUB, 0, 0))
        y0 = 0.78 if front else 0.86
        limb(body, [(s * 0.260, y0, z, 0.180, 0.160), (s * 0.400, y0 - 0.070, z, 0.170, 0.150), (s * 0.520, 0.580, z, 0.150, 0.140),
                    (hub.x, hub.y + 0.034, z, 0.140, 0.126)], "hull", 3, 2, 0.36)
        limb(body, [(s * 0.330, y0 + 0.042, z, 0.054, 0.020), (s * 0.450, y0 - 0.011, z, 0.050, 0.020), (s * 0.530, 0.644, z, 0.044, 0.020)],
             "safety", 3, 1, 0.3, lv=1)
        b.drum(hub, X, 0.085, 0.110, "safety", 24, 1)
        b.hose([(s * 0.300, y0 + 0.020, z + 0.100), (s * 0.440, y0 - 0.050, z + 0.105), (s * 0.540, 0.570, z + 0.100), (s * 0.580, 0.510, z + 0.075)],
               0.015, n=7, bend=0.04, lv=1)
        b.hose([(s * 0.300, y0 - 0.020, z - 0.100), (s * 0.460, y0 - 0.090, z - 0.105), (s * 0.540, 0.560, z - 0.095)], 0.011, "safety", 0.04, 6, lv=0)
    for c in STRUTS:
        s = 1 if c.x > 0 else -1
        b.box((s * 0.600, 0.620, c.z), (0.120, 0.090, 0.140), "graphite", bevel=0.010, lv=1)
        b.box((s * 0.600, 0.640, c.z), (0.124, 0.030, 0.100), "safety", bevel=0.004, lv=0)
    # keel ribs, battery cells and cable trunks
    for z in (-1.70, -1.40, -0.70, 0.40, 1.40, 2.30):
        KEEL.skin(body, z - 0.030, z + 0.030, -150, -30, "graphite", 0.012, corner=0.004, bevel=0, mirror=False, res=0.10, lv=0)
    for s in (-1, 1):
        for i in range(4):
            z = -0.55 + i * 0.32
            KEEL.skin(body, z - 0.11, z + 0.11, 4 if s > 0 else 136, 40 if s > 0 else 176, "hazard" if i == 1 else "hull_dark", 0.014,
                      corner=0.02, bevel=0.0, mirror=False, res=0.10, lv=1)
        b.hose([(s * 0.560, 0.740, -1.700), (s * 0.640, 0.700, -1.400), (s * 0.640, 0.700, 0.200), (s * 0.636, 0.732, 0.660)], 0.020, "hose", 0.2, 8, lv=1)
    # nozzle housings under the rear of the hold
    for s in (-1, 1):
        c = Vector((s * JX, JY, 0))
        shell(body, c, (0, 0, -1), [(0.126, 2.600, "graphite"), (0.205, 2.600, "graphite"), (0.218, 2.630, "safety"), (0.218, 2.700, "safety"),
                                    (0.222, 2.705, "hull"), (0.222, 2.860, "hull"), (0.216, 2.900, "graphite"), (0.205, 2.955, "graphite_dark"),
                                    (0.168 if r.lod < 2 else 0.150, 2.955, "graphite_dark"), (0.150, 2.900, "vent")], 40)
        b.tube(Vector((s * JX, JY, -2.700)), Vector((s * JX, JY, -2.712)), 0.150, "vent", 28, chamfer=0, lv=2)
        b.box((s * JX, 0.934, -2.780), (0.140, 0.052, 0.300), "graphite", bevel=0.010, lv=1)
        b.box((s * (JX + 0.1663), 0.8708, -2.780), (0.090, 0.085, 0.200), "graphite_dark", (0, 0, s * -30), 0.008, lv=1)
        b.band(c, (0, 0, -1), 0.222, 0.230, 2.770, 2.800, "graphite", 40, lv=0)
        for k in range(12 if r.lod == 0 else 0):
            a = math.radians(15 + 30 * k)
            d = Vector((math.cos(a), math.sin(a), 0))
            b.screw(Vector((s * JX, JY, -2.920)) + d * 0.2105, d + Vector((0, 0, -0.2)), 0.0075)
        f = Pen(body, bone_frame(Vector((s * (JX + 0.222), JY, -2.780)), Z, Y, (s, 0, 0)))
        f.hazard((0, 0, -0.0005), (0.140, 0.050, 0.006), 4)              # below the strap round the housing


# ------------------------------------------------------------------ pods (one per corner)
def pod(r, g, c, s):
    """Fan pod: duct with light armour, stator with the motor, inboard gimbal stub, outboard marker lamp."""
    b = Pen(g)
    k, kh = PK, PH
    shell(g, c, Y, [(0.3150 * k, -0.086 * kh, "graphite_dark"), (0.3660 * k, -0.088 * kh, "graphite"), (0.3860 * k, -0.070 * kh, "safety"),
                    (0.3925 * k, -0.056 * kh, "hull"), (0.3990 * k, -0.020 * kh, "hull"), (0.3990 * k, 0.022 * kh, "hull"),
                    (0.3910 * k, 0.050 * kh, "petrol"), (0.3760 * k, 0.076 * kh, "petrol"), (0.3540 * k, 0.090 * kh, "petrol"),
                    (0.3300 * k, 0.087 * kh, "petrol"), (0.3120 * k, 0.068 * kh, "graphite_dark"), (0.3030 * k, 0.020 * kh, "graphite_dark")], 48)
    lip = [(0.3970 * k, -0.062 * kh), (0.4055 * k, -0.030 * kh), (0.4055 * k, 0.026 * kh), (0.3960 * k, 0.056 * kh), (0.3790 * k, 0.082 * kh),
           (0.3550 * k, 0.0965 * kh), (0.3500 * k, 0.0860 * kh), (0.3900 * k, 0.0)]
    for a in (45, 135, 225, 315):
        sector(g, c, Y, lip, a - 5, a + 5, "graphite", 2, lv=1)
        sector(g, c, Y, [(0.404 * k, -0.012 * kh), (0.4085 * k, -0.010 * kh), (0.4085 * k, 0.010 * kh), (0.404 * k, 0.012 * kh)], a - 2.6, a + 2.6,
               "glow_amber", 1, lv=0)
        for e in (-3.0, 3.0):
            d = Vector((math.sin(math.radians(a + e)), 0, math.cos(math.radians(a + e))))
            b.screw(c + d * 0.366 * k + Vector((0, 0.0905 * kh, 0)), Vector((d.x * 0.5, 1, d.z * 0.5)), 0.0075)
    mid = 90 if s > 0 else 270
    for i in range(5):
        sector(g, c, Y, [(0.3960 * k, -0.030 * kh), (0.4022 * k, -0.028 * kh), (0.4022 * k, 0.014 * kh), (0.3960 * k, 0.016 * kh)],
               mid - 20 + i * 8, mid - 20 + (i + 1) * 8, "hazard" if i % 2 else "graphite_dark", 1, lv=0)
    for a in (mid + 64, mid - 64, mid + 112, mid - 112, mid + 180):
        sector(g, c, Y, [(0.3920 * k, -0.054 * kh), (0.4002 * k, -0.020 * kh), (0.4002 * k, 0.022 * kh), (0.3920 * k, 0.050 * kh)], a - 0.45, a + 0.45,
               "graphite_dark", 1, lv=0)
    # gimbal stub towards the hub, marker lamp outside
    b.tube(c + Vector((-s * 0.400 * RK, 0, 0)), c + Vector((-s * 0.455 * RK, 0, 0)), 0.056, "graphite", 20, open=3, lv=1)
    b.box(c + Vector((-s * 0.410 * RK, 0, 0)), (0.030, 0.120, 0.180), "graphite", bevel=0.008, lv=1)
    b.box(c + Vector((s * (0.427 * RK - 0.0035), 0, 0)), (0.033, 0.080, 0.150), "graphite", bevel=0.008, lv=1)
    b.box(c + Vector((s * (0.427 * RK + 0.015), 0, 0)), (0.008, 0.040, 0.116), "glow_amber" if c.z > 0 else "glow_red", bevel=0.002, lv=1)
    # stator and motor below the rotor
    for i in range(4):
        a = math.radians(45 + 90 * i)
        d = Vector((math.sin(a), 0, math.cos(a)))
        limb(g, [tuple(c + d * 0.070 * RK + Vector((0, -0.050 * RH, 0))) + (0.044, 0.032), tuple(c + d * 0.200 * RK + Vector((0, -0.058 * RH, 0))) + (0.030, 0.026),
                 tuple(c + d * 0.326 * RK + Vector((0, -0.055 * RH, 0))) + (0.044, 0.034)], "graphite", 2, 1, lv=1)
    b.lathe(c, Y, [(0, -0.115 * RH), (0.036 * RK, -0.115 * RH), (0.062 * RK, -0.098 * RH), (0.086 * RK, -0.066 * RH), (0.086 * RK, -0.020 * RH), (0, -0.020 * RH)],
            "hull_dark", 26, lv=2)
    b.lathe(c, Y, [(0, -0.1165 * RH), (0.024 * RK, -0.1165 * RH), (0.028 * RK, -0.1130 * RH)], "glow_cyan", 14, lv=0)
    b.band(c, Y, 0.085 * RK, 0.092 * RK, -0.055 * RH, -0.033 * RH, "safety", 26, lv=0)


def rotor(r, g, c, turn):
    b = Pen(g)
    fan(g, c + Vector((0, 0.018 * RH, 0)), Y, 0.068 * RK, 0.306 * RK, 8, (0.104 * RK, 0.132 * RK), (40 * turn, 20 * turn), "chrome", "safety", sweep=-16 * turn,
        thick=0.11)
    foot = [(0.076 * RK, -0.027 * RH), (0.083 * RK, -0.005 * RH)] if r.lod < 2 else [(0.083 * RK, -0.027 * RH)]
    b.lathe(c, Y, foot + [(0.083 * RK, 0.036 * RH), (0.072 * RK, 0.060 * RH), (0.046 * RK, 0.080 * RH),
                   (0, 0.089 * RH)], "petrol", 28, lv=2)
    b.band(c, Y, 0.082 * RK, 0.087 * RK, 0.002 * RH, 0.016 * RH, "safety", 28, lv=0)
    b.tube(c + Vector((0, 0.084 * RH, 0)), c + Vector((0, 0.098 * RH, 0)), 0.021, "chrome", 12, open=1, lv=0)
    for k in range(3 if r.lod == 0 else 0):
        a = math.radians(120 * k)
        d = Vector((math.sin(a), 0, math.cos(a)))
        b.screw(c + d * 0.066 * RK + Vector((0, 0.0638 * RH, 0)), Vector((d.x, 1.37, d.z)), 0.0110, "safety")


def light_ring(r, g, c):
    k, kh = PK, PH
    shell(g, c, Y, [(0.3250 * k, -0.0850 * kh, "graphite_dark"), (0.3270 * k, -0.0980 * kh, "graphite_dark"), (0.3620 * k, -0.0980 * kh, "graphite_dark"),
                    (0.3640 * k, -0.0850 * kh, "graphite_dark")], 48, lv=1)
    if r.lod == 2:
        shell(g, c, Y, [(0.330 * k, -0.088 * kh, "glow_cyan"), (0.330 * k, -0.103 * kh, "glow_cyan"), (0.359 * k, -0.103 * kh, "glow_cyan"),
                        (0.359 * k, -0.088 * kh, "glow_cyan")], 12)
        return
    for i in range(8):
        sector(g, c, Y, [(0.3300 * k, -0.0960 * kh), (0.3330 * k, -0.1040 * kh), (0.3560 * k, -0.1040 * kh), (0.3590 * k, -0.0960 * kh)],
               i * 45 - 17, i * 45 + 17, "glow_cyan", 3, lv=1)


# ------------------------------------------------------------------ small moving parts
def strut(g, c, front):
    """Landing strut: folded flat under the sill, swings down by 90 degrees; its sole faces the ground then."""
    b = Pen(g)
    s = 1 if c.x > 0 else -1
    d = Vector((0, 0, -1 if front else 1))
    b.drum(c, X, 0.050, 0.080, "safety", 20, 0)
    b.cap(c + Vector((s * 0.040, 0, 0)), (s, 0, 0), 0.030, "graphite", 0.008, 14, 0)
    limb(g, [tuple(c + d * 0.030) + (0.060, 0.070), tuple(c + d * 0.200) + (0.056, 0.062), tuple(c + d * 0.330) + (0.050, 0.054)], "hull", 2, 2, 0.35,
         up=Y)
    b.tube(c + d * 0.320, c + d * 0.470, 0.022, "chrome", 14, open=1, lv=1)
    b.tube(c + d * 0.300, c + d * 0.345, 0.032, "graphite", 16, lv=1)
    foot = c + d * (STRUT_LEN - 0.040)
    b.tube(c + d * 0.460, foot, 0.034, "graphite", 18, 0.050, lv=1)
    b.tube(foot, c + d * STRUT_LEN, 0.064, "rubber", 20, lv=1)
    b.box(c + d * 0.200 + Vector((s * 0.031, 0, 0)), (0.006, 0.040, 0.180), "hazard", bevel=0.001, lv=0)


def step(g, s):
    """Folding step below the sill: hangs down along the flank, swings out to horizontal when parked (tread faces up then)."""
    b = Pen(g)
    p = mir(STEP, s)
    b.tube(p + Vector((0, 0, -0.200)), p + Vector((0, 0, 0.200)), 0.016, "graphite", 12, lv=1)
    b.box(p + Vector((s * 0.012, -0.085, 0)), (0.016, 0.160, 0.380), "safety", bevel=0.005, lv=1)
    for i in range(4):
        b.box(p + Vector((s * 0.023, -0.030 - i * 0.036, 0)), (0.008, 0.012, 0.340), "graphite_dark", bevel=0, lv=0)


def yoke(r, g):
    """Two-handed yoke; it turns about the column axis."""
    f = yoke_frame()
    q = Pen(g, f)
    q.tube((0, 0, -0.050), (0, 0, 0.020), 0.050, "graphite", 22, lv=1)
    q.tube((0, 0, 0.018), (0, 0, 0.030), 0.044, "safety", 22, lv=1)
    q.tube((0, 0, 0.026), (0, 0, 0.034), 0.036, "dial", 20, chamfer=0, open=1, lv=0)
    q.box((0, 0.006, 0.0345), (0.040, 0.016, 0.002), "glow_cyan", bevel=0, lv=0)
    q.box((0, -0.020, -0.004), (0.360, 0.042, 0.034), "graphite", bevel=0.010, lv=2)
    q.box((0, -0.045, -0.004), (0.200, 0.014, 0.030), "safety", bevel=0.003, lv=0)
    for s in (-1, 1):
        # the horn thins out inside the grip and stays in its middle
        pts = [(s * 0.160, -0.030, 0.034, 0.030), (s * 0.204, -0.040, 0.034, 0.030), (s * 0.210, 0.020, 0.026, 0.026), (s * 0.210, 0.110, 0.026, 0.026)]
        limb(g, [tuple(f @ Vector((p[0], p[1], -0.004))) + p[2:] for p in pts], "graphite", 3, 2, 0.4, up=tuple(f.to_3x3() @ Vector((0, 0, 1))))
        prof = [(0.017, -0.050), (0.021, -0.046)] + [(0.021 - 0.003 * (i % 2), -0.036 + i * 0.022) for i in range(5)] + [(0.021, 0.056), (0.017, 0.060)]
        q.lathe((s * 0.210, 0.030, -0.004), Y, [(0.012, -0.053)] + (prof if r.lod == 0 else [(0.020, -0.050), (0.020, 0.056)]) + [(0.012, 0.062)],
                "rubber", 14, lv=1)
        q.tube((s * 0.210, 0.106, -0.004), (s * 0.210, 0.126, -0.004), 0.018, "safety", 12, lv=1)
        q.tube((s * 0.210, 0.120, -0.004), (s * 0.210, 0.133, -0.004), 0.010, "glow_cyan" if s > 0 else "glow_red", 10, chamfer=0, open=1, lv=0)
        q.box((s * 0.120, -0.010, 0.014), (0.036, 0.020, 0.008), "hull", bevel=0.002, lv=0)


def yoke_frame():
    w = Vector(YOKE_AXIS)
    v = Vector((0, -w.z, w.y))
    return bone_frame(YOKE, X, v, w)


def lever(g, s):
    b = Pen(g)
    p = Vector((s * 0.700, 1.375, 0.180))
    b.tube(p + Vector((-0.033, 0, 0)), p + Vector((0.033, 0, 0)), 0.018, "iron", 12, lv=0)
    limb(g, [(p.x, p.y, p.z, 0.020, 0.024), (p.x, p.y + 0.080, p.z - 0.010, 0.018, 0.022), (p.x, p.y + 0.150, p.z - 0.030, 0.016, 0.020)], "chrome", 2, 1, 0.3, up=Z, lv=1)
    Pen(g).lathe((p.x, p.y + 0.150, p.z - 0.030), Y, [(0.0, -0.010), (0.024, -0.008), (0.030, 0.016), (0.022, 0.040), (0, 0.046)],
                 "safety" if s > 0 else "hazard", 16, lv=1)


def pedal(g, s):
    b = Pen(g)
    p = Vector((s * 0.160, 0.840, 0.540))
    b.tube(p + Vector((-0.055, 0, 0)), p + Vector((0.055, 0, 0)), 0.0185, "iron", 10, lv=0)       # rests on the floor
    f = Pen(g, bone_frame(p, X, Vector((0, 0.94, -0.34)), Vector((0, 0.34, 0.94))))
    f.box((0, 0.0875, -0.012), (0.100, 0.185, 0.016), "graphite", bevel=0.004, lv=1)
    for i in range(4):
        f.box((0, 0.030 + i * 0.038, -0.002), (0.090, 0.012, 0.006), "rubber" if s < 0 else "safety", bevel=0, lv=0)


def needle(g, s):
    q = Pen(g, dial_frame(s))
    q.plate([(-0.0030, -0.010), (0.0030, -0.010), (0.0014, 0.048), (-0.0014, 0.048)], 0.0186, 0.0206, "glow_red", 0, lv=0)
    q.tube((0, 0, 0.0120), (0, 0, 0.0230), 0.0075, "safety", 12, chamfer=0.001, open=1, lv=0)


def lamp_lid(g, s):
    """Upper lamp lid: slice of a ball shell that turns about x through the lamp."""
    c = mir(LAMP, s) + Vector((0, 0, LID_Z))
    ro, ri, lo, hi = 0.140, 0.132, 34.0, 94.0

    def fn(u, v):
        th, ph = math.radians(16 + 148 * u), math.radians(lo + (hi - lo) * v)
        n = Vector((math.cos(th), math.sin(th) * math.sin(ph), math.sin(th) * math.cos(ph)))
        return c + n * (ro + ri) / 2, n
    patch(g, fn, 10, 4, ro - ri, "petrol")
    for e in (-1, 1):
        Pen(g).tube(c + Vector((e * (ro - 0.012), 0, 0)), c + Vector((e * (ro + 0.006), 0, 0)), 0.020, "safety", 12, chamfer=0, lv=0)


def gill(g, s):
    """Radiator cover with five slats, hinged at its front edge."""
    b = Pen(g)
    x = s * GILL.x
    side = Pen(g, side_frame(x))
    z0, z1, y0, y1 = 1.290, 1.630, 0.870, 1.050
    w = (-0.006, 0.006)
    if g.tool.lod == 2:
        side.plate([(z0, y0), (z1, y0), (z1, y1), (z0, y1)], *w, "hull", 0, lv=2)
        return
    # frame round the slats: one body, its front edge reaches into the hinge
    zh = z1 + 0.004
    rim = [(z0, y0), (z1 - 0.016, y0), (zh, y0 + 0.016), (zh, y1 - 0.016), (z1 - 0.016, y1), (z0, y1)]
    hole = [(z0 + 0.030, y0 + 0.030), (z1 - 0.030, y0 + 0.030), (z1 - 0.030, y1 - 0.030), (z0 + 0.030, y1 - 0.030)]
    pts = [(u, v, h) for h in w for u, v in rim + hole]
    flat = [(0, 1, 7, 6), (1, 2, 7), (2, 3, 8, 7), (3, 4, 8), (4, 5, 9, 8), (5, 0, 6, 9)]
    faces = [q[::-1] for q in flat] + [tuple(10 + k for k in q) for q in flat]
    faces += [(i, (i + 1) % 6, 10 + (i + 1) % 6, 10 + i) for i in range(6)]
    faces += [(6 + (i + 1) % 4, 6 + i, 16 + i, 16 + (i + 1) % 4) for i in range(4)]
    side.put((pts, faces), side.m, "hull", lv=1)
    for i in range(5):
        b.box((x + s * 0.004, (y0 + y1) / 2, z0 + 0.065 + i * 0.053), (0.005, 0.124, 0.040), "petrol", (0, s * 28, 0), 0, lv=1)
    b.tube((x, y0 + 0.010, GILL.z), (x, y1 - 0.010, GILL.z), 0.0095, "graphite", 10, lv=0)
    b.box((x + s * 0.007, y0 + 0.030, z0 + 0.040), (0.004, 0.016, 0.046), "safety", bevel=0.001, lv=0)


def cargo_lid(g, s):
    """Gull-wing lid of the hold: curved plate over the roof, hinged on the centre spine."""
    def fn(u, v):
        a = 88.0 - 48.0 * u
        a = a if s > 0 else 180 - a
        z = LID_Z0 + (LID_Z1 - LID_Z0) * v
        return HOLD.at(z, a, 0.032), HOLD.normal(z, a)
    patch(g, fn, 13, 5, 0.030, "petrol")
    b = Pen(g)
    # ribs, hinge knuckles, handles and a light strip on the lid
    for i in range(3):
        z = LID_Z0 + (0.16, 0.80, 0.96)[i]
        line = [tuple(HOLD.at(z, (87.6 - 45.6 * t / 6) if s > 0 else 180 - (87.6 - 45.6 * t / 6), 0.050)) for t in range(7)]
        if g.tool.lod < 2:
            g.add(K.geo_sweep(line, [(0.025, 0.01), (-0.025, 0.01), (-0.025, -0.01), (0.025, -0.01)]),
                  None, "hull", keep=True)
    for z in (LID_Z0 + 0.20, LID_Z1 - 0.20):
        b.tube((s * 0.040, 2.125, z - 0.070), (s * 0.040, 2.125, z + 0.070), 0.018, "graphite", 12, lv=1)
    p = HOLD.at((LID_Z0 + LID_Z1) / 2, 46 if s > 0 else 134, 0.050)
    b.bar([(p.x, p.y - 0.004, p.z - 0.120), (p.x + s * 0.010, p.y + 0.036, p.z - 0.100), (p.x + s * 0.010, p.y + 0.036, p.z + 0.100), (p.x, p.y - 0.004, p.z + 0.120)],
          0.011, "safety", 0.02, 7, lv=1)
    q = Pen(g, HOLD.frame((LID_Z0 + LID_Z1) / 2, 70 if s > 0 else 110, 0.047))
    q.hazard((0, 0, 0), (0.400, 0.050, 0.006), 7, (0, 0, 90))


def tailgate(g):
    q = Pen(g, rear_frame(GATE.z))
    q.box((0, 1.500, 0.001), (1.800, 0.860, 0.052), "petrol", bevel=0.014, lv=2)
    q.box((0, 1.500, -0.027), (1.560, 0.680, 0.012), "hull", bevel=0.008, lv=1)
    for x in (-0.520, 0, 0.520):
        q.box((x, 1.500, -0.035), (0.050, 0.680, 0.012), "safety", bevel=0.004, lv=1)
    for x in (-0.780, -0.260, 0.260, 0.780):
        q.box((x, 1.760, -0.031), (0.120, 0.030, 0.016), "graphite_dark", bevel=0.002, lv=0)
    q.box((0, 1.880, -0.031), (0.300, 0.050, 0.016), "graphite", bevel=0.005, lv=1)
    q.box((0, 1.880, -0.041), (0.260, 0.020, 0.006), "glow_red", bevel=0.001, lv=1)
    for x in (-0.700, 0.700):
        q.tube((x - 0.080, 1.090, -0.004), (x + 0.080, 1.090, -0.004), 0.026, "graphite", 14, lv=1)
    for x in (-0.700, -0.350, 0.350, 0.700):
        for y in (1.200, 1.800):
            q.screw((x, y, -0.033), (0, 0, -1), 0.009)


def air_brake(g, s):
    q = Pen(g, side_frame(s * (FLAP.x + 0.004), s))
    poly = [(-2.990, 1.300), (-2.660, 1.300), (-2.650, 1.320), (-2.650, 1.780), (-2.660, 1.800), (-2.990, 1.800)]
    q.plate(poly, -0.012, 0.012, "petrol", 0.006, 2, lv=2)
    q.plate([(-2.960, 1.340), (-2.700, 1.340), (-2.700, 1.360), (-2.960, 1.360)], 0.010, 0.016, "hazard", 0, lv=0)
    q.plate([(-2.960, 1.740), (-2.700, 1.740), (-2.700, 1.760), (-2.960, 1.760)], 0.010, 0.016, "hazard", 0, lv=0)
    Pen(g).tube((s * FLAP.x, 1.320, FLAP.z), (s * FLAP.x, 1.780, FLAP.z), 0.014, "graphite", 12, lv=1)
    for y in (1.420, 1.680):
        Pen(g).screw((s * (FLAP.x + 0.017), y, -2.800), (s, 0, 0), 0.009)


def petal_dir(k):
    """Direction of petal k seen from the nozzle axis (0 = top, then right, bottom, left)."""
    a = math.radians(90 + 90 * k)
    return Vector((-math.cos(a), math.sin(a), 0))


def petal_axis(k):
    d = petal_dir(k)
    return (round(d.y, 4) + 0.0, round(-d.x, 4) + 0.0, 0.0)


def petal(g, s, k):
    a0 = 90 + 90 * k
    c = Vector((s * JX, JY, 0))
    h = -JZ
    root = h - (0.004 if g.tool.lod < 2 else 0.016)      # the few facets of level 2 reach further into the housing
    prof = [(0.172, root), (0.200, root), (0.199, h + 0.070), (0.182, h + 0.130), (0.164, h + 0.168), (0.154, h + 0.168), (0.168, h + 0.125),
            (0.178, h + 0.070)]
    sector(g, c, (0, 0, -1), prof, a0 - 42, a0 + 42, "graphite", 5, lv=2)
    sector(g, c, (0, 0, -1), [(0.199, h + 0.018), (0.207, h + 0.020), (0.202, h + 0.075), (0.193, h + 0.110), (0.186, h + 0.110), (0.192, h + 0.075)],
           a0 - 32, a0 + 32, "hull", 6, lv=1)
    sector(g, c, (0, 0, -1), [(0.163, h + 0.150), (0.167, h + 0.150), (0.1605, h + 0.171), (0.1555, h + 0.171)], a0 - 41.2, a0 + 41.2, "safety", 5, lv=1)
    d = petal_dir(k)
    t = Vector((d.y, -d.x, 0))
    hp = Vector((s * JX, JY, JZ))
    b = Pen(g)
    b.tube(hp + d * 0.186 - t * 0.040, hp + d * 0.186 + t * 0.040, 0.009, "safety", 10, chamfer=0, open=3, lv=0)
    for e in (-1, 1):
        o = d * math.cos(math.radians(16)) + t * e * math.sin(math.radians(16))
        b.screw(hp + o * 0.2037 + Vector((0, 0, -0.045)), o + Vector((0, 0, -0.09)), 0.0065)


# ------------------------------------------------------------------ stage parts
def bunker(r, g, s):
    """Stage 1: side bunker on the hold flank (more hold); its lid strip, fill lights and latches."""
    h = BUNKERS[0 if s < 0 else 1]
    bulk(g, h, (-2.42, -2.192, -1.508, -1.28), -0.004, "graphite", (22, 14, 8)[r.lod])
    out = (lambda a: a) if s > 0 else (lambda a: 180 - a)
    skin = partial(h.skin, sink=SINK[r.lod])
    skin(g, -2.38, -1.32, out(48), out(132), "petrol", 0.014, corner=0.05, mirror=False, res=0.09)
    skin(g, -2.36, -1.90, out(-36), out(36), "hull", 0.014, corner=0.05, mirror=False, res=0.12)
    skin(g, -1.84, -1.34, out(-36), out(36), "hull", 0.014, corner=0.05, mirror=False, res=0.12)
    skin(g, -2.38, -1.32, out(39), out(45), "safety", 0.012, corner=0.008, mirror=False, res=0.08, lv=1)
    skin(g, -2.38, -1.32, out(-60), out(-40), "graphite_dark", 0.012, corner=0.02, mirror=False, res=0.08, lv=1)
    q = Pen(g, side_frame(s * 1.419, s))
    q.box((-1.600, 1.480, 0.002), (0.120, 0.330, 0.008), "graphite_dark", bevel=0.003, lv=1)
    for i in range(5):
        q.box((-1.600, 1.360 + i * 0.060, 0.006), (0.090, 0.040, 0.008), "glow_cyan" if i < 3 else "hull_dark", bevel=0.002, lv=0 if i else 1)
    q.hazard((-2.120, 1.240, 0.002), (0.380, 0.050, 0.008), 7)
    for z in (-2.300, -1.950):
        q.screw((z, 1.320, 0.0005), Z, 0.009)
        q.screw((z, 1.680, 0.0005), Z, 0.009)
    b = Pen(g)
    for z in (-2.000, -1.700):
        b.box((s * 1.405, 1.860, z), (0.060, 0.040, 0.050), "graphite", bevel=0.008, lv=1)
        b.box((s * 1.426, 1.810, z), (0.014, 0.090, 0.036), "chrome", bevel=0.003, lv=0)
    for z in (-2.300, -1.400):
        b.box((s * 1.100, 1.840, z), (0.080, 0.060, 0.100), "graphite", bevel=0.010, lv=1)
        b.box((s * 1.100, 1.160, z), (0.080, 0.060, 0.100), "graphite", bevel=0.010, lv=1)
    b.hose([(s * 1.150, 1.150, -1.420), (s * 1.170, 1.060, -1.500), (s * 1.100, 1.000, -1.700)], 0.020, "hose", 0.04, 8, lv=1)


def booster(r, g):
    """Stage 3: two rocket nacelles sitting on the bunkers."""
    b = Pen(g)
    for s in (-1, 1):
        c = Vector((s * BOOST_X, BOOST_Y, -1.860))
        shell(g, c, Z, [(0.096, 0.500, "graphite"), (0.106, 0.525, "safety"), (0.120, 0.525, "safety"), (0.130, 0.495, "safety"), (0.134, 0.440, "hull"),
                        (0.136, 0.150, "hull"), (0.134, -0.050, "petrol"), (0.126, -0.260, "petrol"), (0.112, -0.420, "graphite"), (0.098, -0.520, "graphite"),
                        (0.088, -0.540, "graphite_dark"), (0.080, -0.480, "graphite_dark"), (0.092, 0.400, "graphite_dark")], 26)
        b.lathe(c, (0, 0, -1), [(0.095, 0.466), (0.062, 0.500), (0.028, 0.530), (0, 0.536)], "glow_cyan", 20 if r.lod < 2 else 27, lv=2)
        b.tube(c + Vector((0, 0, 0.410)), c + Vector((0, 0, 0.400)), 0.098, "vent", 22, chamfer=0, open=2, lv=1)
        for z, seat_r in ((0.300, 0.134), (-0.010, 0.134), (-0.300, 0.122)):                   # the tail is slimmer
            b.band(c, Z, seat_r, 0.142, z, z + 0.034, "graphite", 32, lv=1)
        for k in range(8 if r.lod == 0 else 0):                                              # screws on the front strap
            d = Vector((math.cos(math.radians(45 * k)), math.sin(math.radians(45 * k)), 0))
            b.screw(c + d * 0.1403 + Vector((0, 0, 0.317)), d, 0.0055)
        f = Pen(g, bone_frame(c + Vector((s * 0.136, 0, 0.180)), Z, Y, (s, 0, 0)))
        f.hazard((0, 0, 0.001), (0.200, 0.040, 0.006), 5)
        # saddles onto the bunker and a feed pipe out of the hold roof
        for z, top in ((-0.300, -0.094), (0.250, -0.104)):                                    # they end inside the wall of the nacelle
            b.box(c + Vector((0, (top - 0.150) / 2, z)), (0.130, top + 0.150, 0.100), "graphite", bevel=0, lv=1)
        b.hose([(s * 1.060, 1.950, -1.420), (s * 1.140, 2.040, -1.500), (s * 1.200, 2.060, -1.620)], 0.022, "chrome", 0.04, 8, lv=1)
        # fins: one on top, one low on the outside
        for a in (90, -30):
            d = Vector((math.cos(math.radians(a)) * s, math.sin(math.radians(a)), 0))
            n = Vector((-d.y, d.x, 0))
            o = Pen(g, bone_frame(c, d, (0, 0, 1), n))
            o.plate([(0.125, -0.300), (0.190, -0.420), (0.190, -0.520), (0.120, -0.500)], -0.006, 0.006, "petrol", 0.002, lv=1)
            o.plate([(0.170, -0.400), (0.192, -0.430), (0.192, -0.500), (0.170, -0.480)], -0.008, 0.008, "safety", 0.001, lv=0)


def booster_wheel(g, s):
    c = Vector((s * BOOST_X, BOOST_Y, -1.860 + 0.440))
    fan(g, c, Z, 0.022, 0.088, 11, (0.030, 0.050), (46, 30), "chrome", sweep=14 * s, thick=0.16, lv=1, fine=False)
    Pen(g).lathe(c, Z, [(0.026, -0.020), (0.028, 0.010), (0.018, 0.034), (0, 0.046)], "safety", 16, lv=1)


def transfer_base(r, g):
    """Stage 2: turret ring on the hold front; the telescopic mast rises out of it."""
    b = Pen(g)
    c = MAST
    b.lathe(c, Y, [(0.215, -0.060), (0.222, 0.010), (0.222, 0.040), (0.200, 0.062), (0.110, 0.066), (0.064, 0.060)], "graphite", 32, lv=2)
    b.ring(c + Vector((0, 0.058, 0)), Y, 0.072, 0.114, 0, 0.010, "graphite_dark", 28, lv=1)
    b.band(c, Y, 0.221, 0.228, 0.010, 0.032, "safety", 32, lv=1)
    b.screws(c + Vector((0, 0.064, 0)), Y, 0.160, 8, 0.008)
    for s in (-1, 1):
        b.box(c + Vector((s * 0.200, 0.010, -0.140)), (0.080, 0.040, 0.120), "graphite_dark", bevel=0.008, lv=1)
        b.hose([tuple(c + Vector((s * 0.215, 0.010, -0.160))), tuple(c + Vector((s * 0.280, 0.010, -0.220))), tuple(c + Vector((s * 0.320, -0.020, -0.280)))],
               0.016, "hose", 0.03, 7, lv=1)
    f = Pen(g, bone_frame(c + Vector((0, 0.025, 0.222)), (-1, 0, 0), Y, Z))
    f.hazard((0, 0, 0.001), (0.200, 0.030, 0.006), 5)


def mast(r, g):
    b = Pen(g)
    c = MAST
    b.tube(c + Vector((0, -0.300, 0)), c + Vector((0, HEAD_DY + 0.010, 0)), 0.068, "chrome", 22, open=3, lv=2)
    b.band(c, Y, 0.068, 0.078, 0.075, 0.100, "graphite", 22, lv=1)


def emitter_head(r, g):
    """Turret head on the mast: round platform with two cheeks for the emitter trunnion."""
    b = Pen(g)
    c = MAST + Vector((0, HEAD_DY, 0))
    t = MAST + Vector((0, TRUN_DY, 0))
    b.lathe(c, Y, [(0.060, 0.000), (0.160, 0.004), (0.166, 0.020), (0.160, 0.036), (0.120, 0.040), (0, 0.040)], "hull", 30, lv=2)
    b.band(c, Y, 0.162, 0.168, 0.012, 0.026, "safety", 30, lv=0)
    for s in (-1, 1):
        side = Pen(g, side_frame(s * 0.125, s))
        side.plate(outline((c.z - 0.100, c.y + 0.030), (c.z + 0.100, c.y + 0.030), (c.z, t.y, 0.058), step=20), -0.014, 0.014, "safety", 0.006, lv=2)
        b.cap(Vector((s * 0.139, t.y, t.z)), (s, 0, 0), 0.036, "graphite", 0.010, 16, 4)
    b.box(c + Vector((0, 0.060, -0.120)), (0.120, 0.040, 0.050), "graphite", bevel=0.008, lv=1)
    b.box(c + Vector((0, 0.060, -0.146)), (0.080, 0.020, 0.004), "glow_cyan", bevel=0.001, lv=0)


def emitter(r, g):
    """Beam emitter: barrel on the trunnion, glowing lens at the muzzle (forward over the cockpit at rest)."""
    b = Pen(g)
    t = MAST + Vector((0, TRUN_DY, 0))
    b.tube(t + Vector((-0.113, 0, 0)), t + Vector((0.113, 0, 0)), 0.034, "graphite", 16, lv=1)
    if r.lod == 2:                      # own rows: every second one of the full list would fold the wall flat at the tail
        shell(g, t, Z, [(0.036, -0.072, "hull"), (0.062, -0.060, "hull"), (0.060, 0.207, "petrol"), (0.058, 0.335, "safety"), (0.078, 0.385, "graphite"),
                        (0.052, 0.405, "graphite_dark")], 28)
    shell(g, t, Z, [(0.040, -0.075, "graphite_dark"), (0.060, -0.068, "hull"), (0.062, 0.200, "hull"), (0.058, 0.215, "petrol"), (0.058, 0.330, "petrol"),
                    (0.072, 0.345, "safety"), (0.078, 0.380, "safety"), (0.078, 0.400, "graphite"), (0.060, 0.410, "graphite_dark"), (0.050, 0.380, "graphite_dark")], 28, lv=1)
    b.lathe(t, Z, [(0.062, 0.381), (0.040, 0.404), (0.020, 0.414), (0, 0.416)], "glow_cyan", 20, lv=2)
    b.box(t + Vector((0, 0.061, 0.080)), (0.050, 0.010, 0.140), "hazard", bevel=0.002, lv=0)
    for s in (-1, 1):
        b.hose([tuple(t + Vector((s * 0.058, 0.020, -0.030))), tuple(t + Vector((s * 0.072, 0.020, 0.100))), tuple(t + Vector((s * 0.060, 0.010, 0.200)))],
               0.010, "hose", 0.02, 6, lv=0)


def emitter_coil(r, g):
    b = Pen(g)
    t = MAST + Vector((0, TRUN_DY, 0))
    for z in (0.240, 0.275, 0.310):
        b.ring(t + Vector((0, 0, z)), Z, 0.064, 0.088, -0.009, 0.009, "glow_cyan" if z == 0.275 else "safety", 22, 0.002, lv=1)
    for k in range(3):
        b.box(t + Vector((0, 0, 0.275)) + Vector((math.cos(math.radians(90 + 120 * k)), math.sin(math.radians(90 + 120 * k)), 0)) * 0.090,
              (0.020, 0.020, 0.090), "graphite", (0, 0, 120 * k), 0.004, lv=1)


def receiver(r, g):
    """Stage 4: receiver dish for the excavator's beam throw (passive intake while parked)."""
    b = Pen(g)
    c = DISH
    k = 0.90
    b.lathe(c, Y, [(0.150, -0.060), (0.150, 0.030), (0.100, 0.050), (0.055, 0.062)], "graphite", 28, lv=2)
    b.tube(c + Vector((0, 0.040, 0)), c + Vector((0, 0.165, 0)), 0.062, "chrome", 20, open=3, lv=2)
    b.band(c, Y, 0.062, 0.072, 0.090, 0.110, "safety", 20, lv=1)
    shell(g, c, Y, [(0.070, 0.150, "graphite"), (0.180 * k, 0.175, "graphite"), (0.280 * k, 0.220, "hull"), (0.300 * k, 0.250, "safety"), (0.306 * k, 0.268, "safety"),
                    (0.290 * k, 0.272, "petrol"), (0.180 * k, 0.230, "petrol"), (0.080, 0.205, "graphite_dark"), (0.060, 0.190, "graphite_dark")], 40)
    for i in range(8 if r.lod == 0 else 0):
        a = math.radians(22.5 + 45 * i)
        d = Vector((math.sin(a), 0, math.cos(a)))
        b.screw(c + d * 0.292 * k + Vector((0, 0.270, 0)), Y, 0.008)
    for i in range(3):
        a = math.radians(30 + 120 * i)
        d = Vector((math.sin(a), 0, math.cos(a)))
        b.hose([tuple(c + d * 0.130 + Vector((0, 0.010, 0))), tuple(c + d * 0.190 + Vector((0, 0.080, 0))), tuple(c + d * 0.215 + Vector((0, 0.190, 0)))],
               0.012, "graphite", 0.03, 6, lv=1)
    b.lathe(c + Vector((0, 0.205, 0)), Y, [(0.066, -0.022), (0.062, 0.020), (0.040, 0.040), (0, 0.046)], "glow_mint", 20 if r.lod < 2 else 27, lv=2)
    b.box(c + Vector((0, 0.020, 0.170)), (0.140, 0.050, 0.060), "graphite_dark", bevel=0.006, lv=1)
    b.box(c + Vector((0, 0.020, 0.201)), (0.100, 0.020, 0.004), "glow_mint", bevel=0.001, lv=0)


def receiver_crown(r, g):
    """Three collector prongs over the dish, turning while the hauler takes cargo."""
    b = Pen(g)
    c = DISH + Vector((0, 0.250, 0))
    b.tube(c, c + Vector((0, 0.090, 0)), 0.026, "graphite", 14, lv=1)
    b.ring(c + Vector((0, 0.090, 0)), Y, 0.026, 0.044, -0.012, 0.012, "safety", 20, lv=1)
    for k in range(3):
        a = math.radians(120 * k)
        d = Vector((math.sin(a), 0, math.cos(a)))
        limb(g, [tuple(c + Vector((0, 0.088, 0)) + d * 0.030) + (0.020, 0.016), tuple(c + Vector((0, 0.110, 0)) + d * 0.120) + (0.018, 0.016),
                 tuple(c + Vector((0, 0.080, 0)) + d * 0.180) + (0.016, 0.014)], "hull", 3, 1, 0.4, lv=1)
        ball(g, c + Vector((0, 0.078, 0)) + d * 0.186, 0.020, "glow_mint", 10, lv=1)


def beacon_shutter(r, g):
    """Rotating shutter around the amber beacon: the light seems to sweep."""
    c = BEACON + Vector((0, 0.050, 0))
    sector(g, c, Y, [(0.058, 0.004), (0.064, 0.004), (0.064, 0.070), (0.058, 0.070)], -60, 60, "graphite", 6, lv=1)
    sector(g, c, Y, [(0.058, 0.004), (0.064, 0.004), (0.064, 0.070), (0.058, 0.070)], 120, 240, "graphite", 6, lv=1)
    Pen(g).ring(c + Vector((0, 0.070, 0)), Y, 0.054, 0.066, 0, 0.008, "graphite", 20, lv=1)


# ------------------------------------------------------------------ assembly
def build(r):
    body = r.part("Rumpf", pivot=(0, 1.000, 0))
    core(r, body), bonnet(r, body), face(r, body), cockpit(r, body), hold(r, body), chassis(r, body)

    for i, c in enumerate(PODS):
        s = 1 if c.x > 0 else -1
        g = r.part(f"Gondel{i}", c, body)
        pod(r, g, c, s)
        rotor(r, r.part(f"Schweber{i}", c, g), c, 1 if i % 2 else -1)
        light_ring(r, r.part(f"Ring{i}", c, g), c)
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
        Pen(w).lathe((s * JX, JY, -2.880), (0, 0, -1), [(0.046, -0.016), (0.046, 0.014), (0, 0.036)], "safety", 18, lv=1)
        j = r.part("Schubkern_" + t, (s * JX, JY, -2.920), body)
        Pen(j).lathe((s * JX, JY, -2.920), (0, 0, -1), [(0, 0.044), (0.042, 0.040), (0.060, 0.026), (0.062, 0.050), (0.040, 0.130), (0.014, 0.190), (0, 0.198)],
                     "glow_cyan", 22, lv=2)
    tailgate(r.part("Heckklappe", GATE, body))
    beacon_shutter(r, r.part("Rundumleuchte", BEACON + Vector((0, 0.050, 0)), body))
    a = r.part("Antenne0", AERIAL + Vector((0, 0.040, 0)), body)
    q = Pen(a)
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
