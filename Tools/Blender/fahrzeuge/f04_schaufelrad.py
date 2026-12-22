"""f04 bucket wheel excavator (BucketWheelDrill, VehicleKind.BucketWheel): tracked strip miner with a slewing machine house.

Light armour on a graphite frame, petrol roof, orange joints and girders, cyan light (style of the hover bike and f03).
Undercarriage ("Unterwagen"): two robot-style crawler tracks (sprocket behind, idler in front, six dual road wheels, two
return rollers per side), car body with the slewing ring, four outrigger jacks that press down while digging, a cable reel.
Superstructure ("Oberbau", slews about its pivot in the game): turntable deck, machine house ("Rumpf") with roof fans and
side louvres, the operator cab at the front right, the counterweight, an A-frame mast with radar and beacons, a small
discharge boom with a chute on the left. Boom ("Ausleger", luffs about its hinge in the game): lattice girder with a
conveyor belt, walkway, king post with stays, the wheel fork with the gearbox. Wheel ("Schaufelrad", turns about x in
the game): twelve buckets with teeth on a spoked drum.
Stage parts: Schwenkantrieb (1, slew drives), Zusatzbunker (2, 12000 m3), Grossrad (3, child of the wheel: lips and
cutters), Strahlwerfer (4, discharge beam).

Code-facing names (Vehicles/BucketWheelRig.cs, VehicleBay.cs, Tests BucketWheelModelTests): Unterwagen (pivot = vehicle
origin), Oberbau (pivot on the slew axis), Ausleger (pivot = boom hinge), Schaufelrad (pivot = hub, in +z of the hinge),
BW_Seat (rider's feet in the cab), BW_Cam (camera pivot behind the mast). The rig poses those three parts absolutely:
they have no table rows.

Unity space, metres, z = driving direction, ground = y 0. Built at the size the game shows (12 x 15 x 30 m spec, the old
model came out at 10.6 x 15.05 x 29.76 m). Helpers come from f03_riesenbohrer.
"""
import math

from mathutils import Vector
from mathutils.bvhtree import BVHTree

import f03_riesenbohrer as F
from f03_riesenbohrer import HPen, Track, beacon, ladder, rail, side_tag, track_parts
from fahrzeug_kit import K, X, Y, Z, Hull, add_faces, axis_frame, bone_frame, circle, fan, limb, sector, shell, trs

NAME = "BucketWheelDrill"
CATEGORY = "Machines"
DESCRIPTION = ("Schaufelradbagger: Raupenunterwagen mit Pratzen und Kabeltrommel, drehbarer Oberbau mit Maschinenhaus, "
               "Kabine, Gegengewicht, A-Mast und Abwurfausleger, Gitterausleger mit Band, Schaufelrad mit zwoelf Schaufeln. "
               "Pivot = Boden unter der Drehachse.")
SIZE = 30.0
OLD_SIZE = (10.6, 15.05, 29.76)
AO_REACH = 0.9
PARTS = ("Unterwagen", "Oberbau", "Ausleger", "Schaufelrad", "Kettenrad_L", "Kettenrad_R", "Statusleuchte",
         "Schwenkantrieb", "Zusatzbunker", "Grossrad", "Strahlwerfer")
ANCHORS = ("BW_Seat", "BW_Cam")

# ====================================================================== layout
TRACK_X = 3.4
TRACK = [Track(s * TRACK_X, -5.13, 27, 9, 0.38, 0.24, 2.0) for s in (-1, 1)]
ROAD_Z = (-4.2, -2.52, -0.84, 0.84, 2.52, 4.2)
ROAD_R = 0.44
ROLLERS = (-2.0, 2.0)
ROLLER_R = 0.2
JACKS = {"VL": (-1, 6.80), "VR": (1, 6.80), "HL": (-1, -6.80), "HR": (1, -6.80)}
JACK_X = 1.55
JACK_DROP = 0.56
REEL = Vector((0, 1.62, -7.55))
REEL_R = 0.78

SLEW = Vector((0, 3.05, 0))                 # pivot of the superstructure (slew axis)
DECK = (3.35, 3.95)                         # deck plate, y
HOUSE = Hull([                              # machine house: z, top, waist, bottom, half width, exponents
    (-5.95, 7.95, 6.1, 3.92, 3.05, 4.0, 6.0), (-5.80, 8.38, 6.1, 3.90, 3.40, 5.0, 6.0), (-5.40, 8.50, 6.1, 3.90, 3.50, 6.0, 6.0),
    (1.80, 8.50, 6.1, 3.90, 3.50, 6.0, 6.0), (2.20, 8.38, 6.1, 3.90, 3.40, 5.0, 6.0), (2.35, 7.95, 6.1, 3.92, 3.05, 4.0, 6.0)])
CAB_X = 4.58
CAB = Hull([
    (-0.20, 8.30, 7.30, 6.30, 0.80, 4.0, 5.0, CAB_X), (-0.05, 8.52, 7.30, 6.28, 0.94, 5.0, 6.0, CAB_X),
    (2.40, 8.56, 7.30, 6.28, 0.97, 5.0, 6.0, CAB_X), (2.75, 8.40, 7.30, 6.30, 0.92, 4.0, 5.0, CAB_X), (2.90, 8.05, 7.30, 6.34, 0.80, 4.0, 4.0, CAB_X)])
CWEIGHT = Hull([
    (-8.55, 6.55, 5.3, 4.05, 2.55, 4.0, 4.0), (-8.38, 6.88, 5.3, 3.75, 2.95, 5.0, 5.0), (-6.00, 6.90, 5.3, 3.72, 3.00, 6.0, 6.0),
    (-5.70, 6.80, 5.3, 3.80, 2.90, 5.0, 5.0)])
APEX = Vector((0, 13.95, -2.25))
FANS = (Vector((-1.75, 8.62, -4.30)), Vector((1.75, 8.62, -4.30)), Vector((0.0, 8.62, -2.05)))
FAN_R = 0.78
DOOR = Vector((CAB_X + 0.955, 6.42, 0.30))  # cab door hinge foot (rear edge, outer face)
SEAT = Vector((CAB_X, 6.40, 1.55))          # rider's feet in the cab (old model: 4.6, 6.4, 1.8)
CAM = Vector((0, 12.5, -3.0))               # camera pivot of the game (old model)

HINGE = Vector((0, 6.2, 3.0))               # boom hinge (old model)
HUB = Vector((0, 5.4, 16.0))                # wheel hub, 16 m in front of the slew axis (VehicleUpgrades.ExcavatorBoom)
_d = (HUB - HINGE).normalized()
BOOM_D = _d                                 # along the boom
BOOM_U = Vector((0, _d.z, -_d.y))           # boom up
BOOM_LEN = (HUB - HINGE).length
WHEEL_R = 3.55                              # bucket floor
BUCKETS = 12
DRIVE = 3.0                                 # m/s at Speed 1 (VehicleUpgrades: BucketWheel drive 3)


def boom_frame():
    """Boom space: x = vehicle x, y = boom up, z = along the boom from the hinge."""
    return bone_frame(HINGE, X, BOOM_U, BOOM_D)


def ring_x(part, c, r0, r1, h0, h1, color, n=64, lv=2):
    shell(part, Vector(c), X, [(r0, h0, color), (r1, h0, color), (r1, h1, color), (r0, h1, color)], n, lv)


def seat(r):
    """How deep the hidden rim of a hull panel reaches: the coarser the body below it is drawn, the deeper."""
    return (0.30, 0.40, 0.90)[r.lod]


def core(hull, part, z0, z1, a, b, rear, front, off, color, na=28):
    """Hull.core for bodies that are straight in the middle and bend only at their ends: end caps at z0 and z1, rings
    where the panels begin and end (a, b; not on level 2) and where the panels of the level have their second row of points
    (rear, front; one value per level). Body and panels so cut the bent ends the same way and never cross. The panels of
    this level seat their hidden rims in this body (list "hull_cores" of the kit)."""
    lod = part.tool.lod
    off, na = off * (1.0, 1.7, 2.7)[lod], (na, na * 4 // 7, 8)[lod]
    zs = sorted({z0, rear[lod], front[lod], z1} | ({a, b} if lod < 2 else set()))
    verts = [(p.x, p.y, z) for z in zs for p in (hull.at(z, 360.0 * k / na, off) for k in range(na))]
    faces = [(i * na + k, i * na + (k + 1) % na, (i + 1) * na + (k + 1) % na, (i + 1) * na + k) for i in range(len(zs) - 1) for k in range(na)]
    faces += [tuple(range(na))[::-1], tuple(range((len(zs) - 1) * na, len(zs) * na))]
    part.add((verts, faces), None, color, keep=True)
    part.tool.__dict__.setdefault("hull_cores", {}).setdefault((id(hull), lod), []).append(
        BVHTree.FromPolygons([Vector(v) for v in verts], faces, all_triangles=False, epsilon=0.0))


def stripes(pen, pos, size, count, rot=(0, 0, 0)):
    """Slanted warning stripes on a dark plate, like HPen.hazard; the stripes stand clear of the plate (10 mm)."""
    w, h, t = size
    f = HPen(pen.p, pen.m @ trs(pos, rot))
    f.box((0, 0, 0), (w, h, t), "graphite_dark", bevel=min(0.01, t * 0.3), lv=1)
    step = (w - h * 0.5) / count
    for i in range(count):
        x = -w / 2 + step * (i + 0.28)
        f.plate([(x, -h * 0.44), (x + step * 0.52, -h * 0.44), (x + step * 0.52 + h * 0.5, h * 0.44), (x + h * 0.5, h * 0.44)],
                0.0, t * 0.5 + 0.010, "hazard", 0, lv=1)


def tooth(pen, base, out, along, size):
    """Digging tooth: tapered block with a chisel tip, one closed body in two colours (shape of F.wedge_tooth)."""
    if pen.lod > 1:
        return
    out, along = Vector(out).normalized(), Vector(along).normalized()
    m = bone_frame(base, along.cross(out).normalized(), out, along)
    w, h = size * 0.5, size
    verts = [m @ Vector(p) for a, y, lo, hi in ((0.5, 0, 0.6, 0.6), (0.42, h * 0.6, 0.45, 0.35), (0.10, h, 0.05, 0.05))
             for p in ((-w * a, y, -w * lo), (w * a, y, -w * lo), (w * a, y, w * hi), (-w * a, y, w * hi))]
    faces = [(3, 2, 1, 0), (8, 9, 10, 11)] + [(o + k, o + (k + 1) % 4, o + 4 + (k + 1) % 4, o + 4 + k) for o in (0, 4) for k in range(4)]
    add_faces(pen.p, verts, faces, ["tooth", "chrome"] + ["tooth"] * 4 + ["chrome"] * 4)


# ====================================================================== undercarriage
def undercarriage(r, u):
    b = HPen(u)
    # car body between the tracks
    body = Hull([(-3.40, 2.55, 1.85, 1.05, 1.55, 4.0, 4.0), (-3.05, 2.85, 1.85, 0.95, 2.05, 5.0, 5.0),
                 (3.05, 2.85, 1.85, 0.95, 2.05, 5.0, 5.0), (3.40, 2.55, 1.85, 1.05, 1.55, 4.0, 4.0)])
    core(body, u, -3.40, 3.40, -3.0, 3.0, (-2.65, -2.25, -1.8), (2.65, 2.25, 1.8), -0.012, "graphite")
    body.skin(u, -3.0, 3.0, 20, 70, "hull_shade", 0.02, seat(r), corner=0.10, bevel=0.012, res=0.2)
    body.skin(u, -3.0, 3.0, 74, 78, "safety", 0.024, seat(r), corner=0.02, bevel=0.006, res=0.25, lv=1)
    body.skin(u, -2.2, 2.2, -10, 14, "petrol", 0.02, seat(r), corner=0.08, bevel=0.01, res=0.2)
    # lower race of the slewing ring with its gear rim
    b.ring((0, 2.80, 0), Y, 1.55, 2.62, 0, 0.23, "graphite", 72, chamfer=0.03, lv=2)
    b.ring((0, 2.84, 0), Y, 2.60, 2.78, 0, 0.18, "safety", 72, chamfer=0.02, lv=1)
    for k in range(60 if r.lod == 0 else 0):
        a = 2 * math.pi * k / 60
        b.box((math.sin(a) * 2.81, 2.93, math.cos(a) * 2.81), (0.09, 0.16, 0.10), "iron", (0, math.degrees(a), 0), 0.0)
    # cross beams to the track frames, front and rear beams for the jacks and the reel
    for z in (-2.45, 2.45):
        low = (1.15, 1.15, 1.21)[r.lod]              # the coarse car body bulges less: the beam ends inside it
        b.box((0, (low + 2.25) / 2, z), (4.70, 2.25 - low, 0.90), "graphite", bevel=0.06, lv=2)
        b.box((0, 2.27, z), (4.40, 0.04, 0.70), "safety", bevel=0.01, lv=1)
    for e in (-1, 1):
        b.box((0, 1.62, e * 5.0), (1.10, 0.78, 3.6), "graphite", bevel=0.06, lv=2)
        b.box((0, 2.02, e * 5.0), (0.70, 0.04, 3.2), "hazard", bevel=0.0, lv=1)
        b.box((0, 1.62, e * 6.80), (3.90, 0.70, 0.64), "hull_dark", bevel=0.06, lv=2)
        stripes(b, (0, 1.62, e * 7.125), (2.2, 0.40, 0.02), 9, rot=(0, 0 if e > 0 else 180, 0))
        for s in (-1, 1):
            b.box((s * 1.95, 1.62, e * 6.80), (0.06, 0.74, 0.70), "safety", bevel=0.01, lv=1)
    # track frames with axle stubs, wheel brackets, idler tensioner
    for s in (-1, 1):
        tr = TRACK[0 if s < 0 else 1]
        fx = s * (TRACK_X - tr.w / 2 - 0.16)
        b.box((fx, 1.25, 0), (0.30, 1.00, 10.6), "graphite", bevel=0.06, lv=2)
        b.box((fx - s * 0.16, 1.70, 0), (0.04, 0.12, 10.0), "safety", bevel=0.01, lv=1)
        for i in range(9 if r.lod < 2 else 0):
            b.box((fx - s * 0.16, 1.05, -4.4 + i * 1.1), (0.03, 0.40, 0.06), "graphite_dark", bevel=0.0, lv=1)
        yr = tr.yc - tr.rc + tr.t / 2 + ROAD_R
        for z in ROAD_Z:
            b.box((fx, yr + 0.30, z), (0.36, 0.52, 0.34), "safety", bevel=0.04, lv=1)
            b.tube((fx, yr, z), (s * (TRACK_X - tr.w * 0.10), yr, z), 0.09, "iron", 12, lv=1)
        yt = tr.yc + tr.rc - tr.t / 2 - ROLLER_R
        for z in ROLLERS:
            b.tube((fx, yt, z), (s * (TRACK_X - tr.w * 0.10), yt, z), 0.08, "iron", 10, lv=1)
            b.box((fx, yt - 0.2, z), (0.28, 0.40, 0.22), "graphite", bevel=0.03, lv=1)
        for z in (tr.z0, tr.z1):
            b.box((fx, tr.yc, z), (0.34, 0.66, 0.66), "graphite", bevel=0.06, lv=1)
            b.tube((fx, tr.yc, z), (s * (TRACK_X - tr.w * 0.12), tr.yc, z), 0.16, "iron", 14, lv=1)
        b.tube((fx, tr.yc + 0.1, tr.z1 - 0.40), (fx, tr.yc + 0.1, tr.z1 - 1.6), 0.08, "chrome", 12, lv=1)
        F.V.helix(u, (fx, tr.yc + 0.1, tr.z1 - 0.5), (fx, tr.yc + 0.1, tr.z1 - 1.4), 0.13, 0.028, 6, "hazard", 10)
        # mud guards over the ends of the tracks
        for e in (-1, 1):
            zc = tr.z1 if e > 0 else tr.z0
            lo, hi = sorted((-s * (tr.w / 2 + 0.08), s * (tr.w / 2 + 0.02)))         # the inner edge lies on its bracket
            sector(u, (tr.x, tr.yc, zc), X, [(tr.rc + 0.18, lo), (tr.rc + 0.26, lo), (tr.rc + 0.26, hi), (tr.rc + 0.18, hi)],
                   90 if e > 0 else 40, 140 if e > 0 else 90, "hull_shade", 6, lv=1)
            b.box((s * 2.31, (1.40 + 2.51) / 2, zc + e * 0.12), (0.10, 2.51 - 1.40, 0.16), "graphite", bevel=0.01, lv=1)      # on the wheel mount
    # jack housings (the moving foot is a part)
    for key, (s, z) in JACKS.items():
        c = Vector((s * JACK_X, 0, z))
        b.tube(c + Vector((0, 0.82, 0)), c + Vector((0, 2.30, 0)), 0.34, "safety", 28, chamfer=0.03, lv=2)
        b.ring(c + Vector((0, 2.195, 0)), Y, 0.30, 0.40, 0, 0.12, "graphite", 28, lv=1)
        b.ring(c + Vector((0, 0.80, 0)), Y, 0.22, 0.40, 0, 0.10, "graphite", 28, lv=1)
        b.tube(c + Vector((0, 2.30, 0)), c + Vector((0, 2.42, 0)), 0.22, "graphite_dark", 20, lv=1)
        e = 1 if z > 0 else -1                   # towards the middle of the vehicle, never through the housing
        b.hose([(c.x + s * 0.30, 2.1, z - e * 0.10), (c.x + s * 0.45, 2.3, z - e * 0.5), (c.x * 0.6, 2.05, z - e * 0.9)], 0.035, "hose", 0.2, 8, lv=1)
    # cable reel frame (the drum is a part) and the trailing cable
    for e in (-1, 1):
        x = e * 0.82
        side = HPen(u, bone_frame((x, 0, 0), Z, Y, X))
        side.plate([(-6.50, 1.30), (-6.50, 2.00), (REEL.z + 0.20, 2.62), (REEL.z - 0.35, 2.62), (REEL.z - 0.55, 1.60), (REEL.z - 0.20, 0.72), (-6.50, 0.98)],
                   -0.06, 0.06, "graphite", 0.02, 2, lv=2)
        side.plate([(REEL.z + 0.12, 1.50), (REEL.z + 0.12, 1.74), (REEL.z - 0.12, 1.74), (REEL.z - 0.12, 1.50)], 0.06, 0.08, "safety", 0.0, lv=1)
    b.tube((-0.92, REEL.y, REEL.z), (0.92, REEL.y, REEL.z), 0.16, "iron", 14, lv=1)
    b.hose([(0.0, REEL.y - REEL_R + 0.02, REEL.z + 0.05), (0.0, 0.40, REEL.z - 0.35), (0.10, 0.09, REEL.z - 1.1), (0.4, 0.08, REEL.z - 1.4)], 0.07, "hose", 0.35, 8, lv=1)
    # headlights on the front beam
    for s in (-1, 1):
        c = Vector((s * 0.80, 1.72, 7.13))
        b.tube(c - Vector((0, 0, 0.06)), c + Vector((0, 0, 0.06)), 0.14, "graphite", 20, lv=1)
        b.lathe(c + Vector((0, 0, 0.06)), Z, [(0.11, -0.01), (0.09, 0.03), (0.04, 0.045), (0, 0.048)], "glow_amber", 20, lv=1)


def jacks(r, u):
    for key, (s, z) in JACKS.items():
        c = Vector((s * JACK_X, 0.62, z))
        p = r.part("Pratze_" + key, c, u)
        b = HPen(p)
        b.tube(c - Vector((0, 0.15, 0)), c + Vector((0, 1.60, 0)), 0.20, "chrome", 20, open=1, lv=2)
        b.tube(c - Vector((0, 0.04, 0)), c + Vector((0, 0.14, 0)), 0.26, "graphite", 20, lv=1)
        b.tube(c - Vector((0, 0.58, 0)), c - Vector((0, 0.12, 0)), 0.56, "safety", 32, r1=0.44, chamfer=0.04, lv=2)
        b.tube(c - Vector((0, 0.62, 0)), c - Vector((0, 0.56, 0)), 0.58, "rubber", 32, chamfer=0.02, lv=1)
        b.screws(c - Vector((0, 0.12, 0)), Y, 0.34, 8, 0.03)


def reel(r, u):
    p = r.part("Kabeltrommel", REEL, u)
    b = HPen(p)
    b.tube(REEL - Vector((0.70, 0, 0)), REEL + Vector((0.70, 0, 0)), REEL_R - 0.10, "hose", 40, chamfer=0.0, lv=2)
    for e in (-1, 1):
        x = e * 0.70
        b.ring(REEL + Vector((x - e * 0.03, 0, 0)), (e, 0, 0), 0.20, REEL_R, 0, 0.06, "petrol", 48, chamfer=0.01, lv=2)
        for k in range(6):
            a = 2 * math.pi * k / 6
            d = Vector((0, math.sin(a), math.cos(a)))
            b.box(REEL + Vector((x + e * 0.05, 0, 0)) + d * 0.45, (0.04, 0.10, 0.52), "safety", (math.degrees(-a), 0, 0), 0.01, lv=1)
    if r.lod == 0:
        for k in range(14):
            x = -0.62 + k * 0.095
            b.ring(REEL + Vector((x, 0, 0)), X, REEL_R - 0.12, REEL_R - 0.06, -0.035, 0.035, "hose", 40, lv=0)


# ====================================================================== superstructure
def deck(r, ob):
    b = HPen(ob)
    f = HPen(ob, bone_frame((0, 0, 0), X, (0, 0, -1), Y))
    poly = [(x, -z) for x, z in F.rounded_rect(8.6, 9.5, 0.9, (4, 3, 1)[r.lod])]
    off = -1.85                                  # deck centre z
    f.plate([(x, y - off) for x, y in poly], DECK[0], DECK[1], "graphite", 0.05, 2, lv=2)
    f.plate([(x * 1.008, y * 1.006 - off) for x, y in poly], 3.62, 3.76, "safety", 0.02, lv=1)
    # upper race of the slewing ring
    b.ring((0, 3.06, 0), Y, 1.55, 2.62, 0, 0.30, "safety", 72, chamfer=0.03, lv=2)
    b.screws((0, 3.36, 0), Y, 2.2, 32, 0.035)
    # deck plating with gratings around the house
    for s in (-1, 1):
        b.box((s * 3.92, 3.95, -1.8), (0.64, 0.06, 8.0), "hull_dark", bevel=0.01, lv=1)
        for i in range(18 if r.lod == 0 else 0):
            b.box((s * 3.92, 3.985, -5.4 + i * 0.42), (0.62, 0.012, 0.05), "graphite_dark", bevel=0.0)
    b.box((0, 3.95, 2.62), (6.6, 0.06, 0.46), "hull_dark", bevel=0.01, lv=1)
    # railing round the deck
    for s in (-1, 1):
        pts = [(s * 4.18, 4.95, -5.90), (s * 4.18, 4.95, -1.6), (s * 4.18, 4.95, 2.20)]
        rail(b, pts, 0.035, "safety", posts=False)
        for z in (-5.90, -4.6, -2.95, -1.08, 0.35, 2.20):
            b.tube((s * 4.18, 3.93, z), (s * 4.18, 4.95, z), 0.03, "graphite", 8, open=1, lv=1)
        b.tube((s * 4.18, 4.45, -5.90), (s * 4.18, 4.45, 2.20), 0.022, "graphite", 8, lv=1)
    # front: hinge lugs of the boom, rope guides
    for s in (-1, 1):
        side = HPen(ob, bone_frame((0, 0, 0), Z, Y, X))
        lug = [(1.40, 3.89), (1.40, 7.10), (2.40, 7.35), (3.30, 7.05), (3.72, 6.20), (3.30, 5.25), (2.85, 3.89)]
        side.plate(lug, s * 1.36 - 0.11, s * 1.36 + 0.11, "safety", 0.04, 2, lv=2)
        b.tube((s * 1.235, HINGE.y, HINGE.z), (s * 1.58, HINGE.y, HINGE.z), 0.58, "graphite", 32, lv=2)
        b.cap((s * 1.58, HINGE.y, HINGE.z), (s, 0, 0), 0.40, "safety", 0.06, 24, 6, lv=1)
        b.box((s * 1.36, 5.0, 2.6), (0.30, 1.3, 1.4), "graphite_dark", bevel=0.04, lv=1)
    # cab platform with struts and ladder
    b.box((CAB_X, 6.07, 1.30), (2.50, 0.40, 3.60), "graphite", bevel=0.05, lv=2)
    b.box((CAB_X, 6.07, -0.505), (2.40, 0.26, 0.03), "safety", bevel=0.0, lv=1)
    for z in (-0.2, 2.8):
        b.bar([(3.70, 3.96, z), (3.70, 4.40, z), (5.45, 5.86, z)], 0.10, "safety", 0.3, 10, lv=1)
    ladder(b, (3.95, 6.25, -0.72), (3.95, 3.96, -0.72), 0.48, 7, across=X)
    rail(b, [(5.80, 6.27, -0.45), (5.80, 7.25, -0.45), (5.80, 7.25, 0.15)], 0.03, "safety", posts=False)
    b.tube((5.80, 6.27, 0.15), (5.80, 7.25, 0.15), 0.025, "graphite", 8, lv=1)


def house(r, h):
    b = HPen(h)
    core(HOUSE, h, -5.95, 2.35, -5.75, 2.20, (-5.35, -4.87, -4.42), (1.77, 1.32, 0.87), -0.038, "graphite_dark")
    S = HOUSE.skin
    for z0, z1 in ((-5.75, -3.45), (-3.37, -1.07), (-0.99, 2.20)):
        S(h, z0, z1, -42, 34, "hull", 0.03, seat(r), corner=0.14, bevel=0.015, res=0.22)
    S(h, -5.75, 2.20, 40, 140, "petrol", 0.03, seat(r), corner=0.12, bevel=0.015, mirror=False, res=0.24)
    S(h, -5.80, 2.23, 35, 39, "safety", 0.040, seat(r), corner=0.02, bevel=0.008, res=0.26, lv=1)
    S(h, -5.80, 2.23, -48, -44, "safety", 0.040, seat(r), corner=0.02, bevel=0.008, res=0.26, lv=1)
    for z0, z1 in ((-5.4, -3.8), (-3.0, -1.5), (-0.6, 1.8)):
        S(h, z0 - 0.04, z1 + 0.04, 14, 20, "graphite_dark", 0.040, seat(r), corner=0.02, bevel=0.0, res=0.3, lv=0)
        S(h, z0, z1, 15.5, 18.5, "glow_cyan", 0.050, seat(r), corner=0.012, bevel=0.0, res=0.3, lv=2)
    # front wall: panel, hazard band, lamps
    fz = 2.36
    b.box((0, 6.3, fz - 0.01), (5.6, 3.6, 0.08), "hull", bevel=0.03, lv=2)
    stripes(b, (0, 4.45, fz + 0.04), (5.2, 0.32, 0.02), 18)
    for x in (-2.2, 2.2):
        c = Vector((x, 7.65, fz + 0.04))
        b.tube(c, c + Vector((0, 0, 0.14)), 0.22, "graphite", 24, lv=1)
        b.lathe(c + Vector((0, 0, 0.14)), Z, [(0.18, -0.01), (0.15, 0.04), (0.06, 0.06), (0, 0.062)], "glow_amber", 24, lv=1)
    b.box((0, 7.65, fz + 0.04), (1.6, 0.5, 0.04), "graphite_dark", bevel=0.01, lv=1)
    b.box((0, 7.65, fz + 0.065), (1.4, 0.06, 0.02), "glow_cyan", bevel=0.0, lv=1)
    # doors on the left flank, walkway hatch on the right
    side = HPen(h, bone_frame((-3.52, 0, 0), (0, 0, -1), Y, (-1, 0, 0)))
    for z in (0.4, -1.9):
        side.plate([(-z - 0.55, 4.05), (-z + 0.55, 4.05), (-z + 0.55, 6.25), (-z - 0.55, 6.25)], 0.0, 0.05, "hull_shade", 0.02, lv=1)
        side.plate([(-z - 0.40, 5.55), (-z + 0.40, 5.55), (-z + 0.40, 6.05), (-z - 0.40, 6.05)], 0.04, 0.07, "visor", 0.0, lv=1)
        side.box((-z + 0.40, 5.0, 0.08), (0.06, 0.22, 0.05), "chrome", bevel=0.01, lv=0)
    # roof: walkway plates, a roof rail
    for x in (-2.7, 2.7):
        b.box((x, 8.4925, -1.8), (0.62, 0.095, 7.4), "hull_dark", bevel=0.01, lv=1)
    rail(b, [(-3.2, 8.08, -5.4), (-3.2, 9.4, -5.4), (-3.2, 9.4, 1.6), (-3.2, 8.08, 1.6)], 0.03, "safety", posts=False)
    rail(b, [(3.2, 8.08, -5.4), (3.2, 9.4, -5.4), (3.2, 9.4, -0.6), (3.2, 8.08, -0.6)], 0.03, "safety", posts=False)
    # louvre frame on the left flank (the slats are parts)
    b.box((-3.56, 5.45, -3.55), (0.10, 2.10, 2.40), "graphite", bevel=0.03, lv=2)
    b.box((-3.62, 5.45, -3.55), (0.04, 1.90, 2.20), "vent", bevel=0.0, lv=1)
    # roof fans
    for i, c in enumerate(FANS):
        b.ring(c - Vector((0, 0.14, 0)), Y, FAN_R * 1.10, FAN_R * 1.32, 0, 0.14, "graphite", 48, chamfer=0.02, lv=2)


def roof_fan(r, h, name, c):
    """Fan in its collar on the roof (look of F.fan_unit): the blades run between the roof panels and the guard."""
    b, R = HPen(h), FAN_R
    g = c + Vector((0, R * 0.10, 0))
    if r.lod < 2:
        for rr in (0.30, 0.55, 0.80, 1.04):
            ring = [tuple(axis_frame(g, Y) @ Vector((math.cos(2 * math.pi * i / 36) * R * rr, math.sin(2 * math.pi * i / 36) * R * rr, 0))) for i in range(36)]
            h.add(K.geo_sweep(ring, circle(R * 0.018, 6 if r.lod == 0 else 4), caps=False, closed=True), None, "graphite_dark", keep=True)
        for k in range(4):                            # spokes lie on the rings
            d = Vector((math.cos(math.pi / 4 + k * math.pi / 2), 0, math.sin(math.pi / 4 + k * math.pi / 2)))
            q = g + Vector((0, 0.012, 0))
            b.tube(q + d * R * 0.28, q + d * R * 1.06, R * 0.02, "graphite_dark", 6, chamfer=0, lv=1)
    b.lathe(g, Y, [(0, 0.004), (R * 0.30, 0.004), (R * 0.30, -0.002), (0, -0.002)], "graphite", 24, lv=1)
    b.lathe(g, Y, [(0, R * 0.012), (R * 0.12, R * 0.012), (R * 0.10, R * 0.03), (0, R * 0.035)], "glow_cyan", 16, lv=1)
    p = r.part(name, c, h)
    q = c - Vector((0, 0.013, 0))
    fan(p, q, Y, R * 0.24, R * 0.97, 7, (R * 0.30, R * 0.40), (34, 22), "hull", "safety", sweep=-18, thick=0.10)
    HPen(p).lathe(q, Y, [(R * 0.26, -R * 0.14), (R * 0.27, R * 0.06), (R * 0.18, R * 0.10), (0, R * 0.11)], "petrol", 28, lv=2)     # its foot turns in the roof


def cab(r, h):
    b = HPen(h)
    core(CAB, h, -0.20, 2.82, -0.15, 2.80, (0.10, 0.34, 0.59), (2.55, 2.31, 2.06), -0.015, "graphite_dark")
    S = CAB.skin
    S(h, -0.15, 2.80, 60, 120, "hull", 0.022, 0.6 * seat(r), corner=0.10, bevel=0.01, mirror=False, res=0.14)
    S(h, -0.15, 2.80, 54, 58, "safety", 0.024, 0.6 * seat(r), corner=0.02, bevel=0.005, mirror=False, res=0.2, lv=1)
    S(h, 1.10, 2.62, -22, 48, "visor", 0.016, 0.6 * seat(r), corner=0.06, bevel=0.0, mirror=False, res=0.14)
    S(h, -0.10, 1.00, -27.5, 50, "petrol", 0.012, 0.6 * seat(r), corner=0.04, bevel=0.0, mirror=False, res=0.14, lv=1)
    S(h, -0.15, 2.80, -60, -28, "hull", 0.022, 0.6 * seat(r), corner=0.06, bevel=0.01, mirror=False, res=0.14)
    S(h, 0.4, 2.5, 128, 178, "visor", 0.016, 0.6 * seat(r), corner=0.06, bevel=0.0, mirror=False, res=0.14)
    # windscreen, frame and sun visor
    g = Vector((CAB_X, 7.42, 2.915))
    b.box(g, (1.62, 1.18, 0.05), "visor", (-8, 0, 0), 0.0, lv=2)
    b.box(g + Vector((0, 0, -0.01)), (1.76, 1.32, 0.05), "safety", (-8, 0, 0), 0.02, lv=1)
    wedge = HPen(h, bone_frame((0, 0, 0), Z, Y, X))      # closes the gap between the flat front of the cab and the tilted frame
    wedge.plate([(2.79, 6.78), (2.990, 6.78), (2.814, 8.03), (2.79, 8.03)], CAB_X - 0.80, CAB_X + 0.80, "graphite_dark", 0.0, lv=1)
    b.box((CAB_X, 8.20, 3.00), (1.9, 0.06, 0.42), "graphite", (-8, 0, 0), 0.02, lv=1)
    b.box((CAB_X, 6.62, 2.88), (1.6, 0.36, 0.16), "hull_shade", bevel=0.02, lv=1)
    for x in (-0.50, -0.17, 0.17, 0.50):
        b.tube((CAB_X + x, 8.30, 2.70), (CAB_X + x, 8.30, 2.86), 0.07, "graphite", 14, lv=1)
        b.tube((CAB_X + x, 8.30, 2.86), (CAB_X + x, 8.30, 2.87), 0.055, "glow_amber", 14, chamfer=0, lv=1)
    # roof: AC unit, horn
    b.box((CAB_X, 8.62, 0.70), (1.10, 0.22, 0.90), "hull_shade", bevel=0.05, lv=1)
    for k in range(5 if r.lod == 0 else 0):
        b.box((CAB_X - 0.4 + k * 0.2, 8.735, 0.70), (0.08, 0.012, 0.7), "vent", bevel=0.0)
    b.tube((CAB_X + 0.6, 8.62, 2.0), (CAB_X + 0.6, 8.62, 2.35), 0.07, "chrome", 12, r1=0.12, lv=0)


def counterweight(r, h):
    b = HPen(h)
    core(CWEIGHT, h, -8.55, -5.70, -8.45, -5.95, (-8.03, -7.62, -7.20), (-6.37, -6.78, -7.20), -0.030, "graphite_dark")
    S = CWEIGHT.skin
    S(h, -8.45, -5.95, -50, 40, "petrol", 0.03, seat(r), corner=0.12, bevel=0.015, res=0.24)
    S(h, -8.45, -5.95, 46, 134, "hull_shade", 0.03, seat(r), corner=0.12, bevel=0.015, mirror=False, res=0.24)
    S(h, -8.45, -5.95, 41, 45, "safety", 0.034, seat(r), corner=0.02, bevel=0.008, res=0.3, lv=1)
    stripes(b, (0, 5.25, -8.575), (4.6, 0.55, 0.03), 14, rot=(0, 180, 0))
    for x in (-2.2, 2.2):
        c = Vector((x, 6.25, -8.57))
        b.tube(c, c - Vector((0, 0, 0.10)), 0.16, "graphite", 20, lv=1)
        b.lathe(c - Vector((0, 0, 0.10)), (0, 0, -1), [(0.13, -0.01), (0.10, 0.03), (0, 0.04)], "glow_red", 20, lv=1)
    for x in (-1.2, 0, 1.2):
        b.tube((x, 6.88, -7.2), (x, 7.02, -7.2), 0.14, "iron", 14, lv=1)
        b.ring((x, 7.02, -7.2), Y, 0.06, 0.14, 0, 0.12, "safety", 14, lv=1)


def mast(r, h):
    """A-frame: front legs from the house roof, back legs to the counterweight; crosshead with sheaves at the apex."""
    a = APEX
    for s in (-1, 1):
        limb(h, [(s * 2.40, 8.40, 0.60, 0.42, 0.42), (s * 1.40, 11.2, -0.85, 0.36, 0.36), (s * 0.55, a.y - 0.15, a.z + 0.1, 0.32, 0.32)], "safety", 3, 2, lv=2)
        limb(h, [(s * 2.20, 6.85, -7.55, 0.40, 0.40), (s * 1.30, 10.4, -4.9, 0.34, 0.34), (s * 0.55, a.y - 0.15, a.z - 0.1, 0.30, 0.30)], "safety", 3, 2, lv=2)
        b = HPen(h)
        b.box((s * 2.40, 8.55, 0.60), (0.70, 0.18, 0.70), "graphite", bevel=0.03, lv=1)
        b.box((s * 2.20, 6.98, -7.55), (0.70, 0.18, 0.70), "graphite", bevel=0.03, lv=1)
        # lacing between the legs
        for t in (0.35, 0.65):
            p = Vector((s * 2.40, 8.40, 0.60)).lerp(Vector((s * 0.55, a.y, a.z)), t)
            q = Vector((s * 2.20, 6.85, -7.55)).lerp(Vector((s * 0.55, a.y, a.z)), t)
            b.tube(p, q, 0.08, "graphite", 10, lv=1)
        # guy wires to the lugs
        b.tube((s * 0.66, a.y - 0.25, a.z + 0.35), (s * 1.36, 7.25, 2.45), 0.025, "graphite_dark", 6, chamfer=0, lv=1)
        b.tube((s * 1.36, 7.10, 2.40), (s * 1.36, 7.40, 2.50), 0.07, "graphite", 10, lv=1)
    b = HPen(h)
    b.box((0, a.y + 0.05, a.z), (1.60, 0.42, 1.00), "graphite", bevel=0.06, lv=2)
    b.box((0, a.y + 0.28, a.z), (1.66, 0.05, 1.06), "safety", bevel=0.01, lv=1)
    for s in (-1, 1):
        b.tube((s * 0.62, a.y - 0.25, a.z + 0.35), (s * 0.815, a.y - 0.25, a.z + 0.35), 0.32, "petrol", 28, lv=1)
        b.cap((s * 0.815, a.y - 0.25, a.z + 0.35), (s, 0, 0), 0.20, "safety", 0.04, 16, 5, lv=0)
    b.tube((0, a.y + 0.30, a.z), (0, a.y + 0.42, a.z), 0.20, "graphite_dark", 20, lv=1)
    b.tube((-0.55, a.y + 0.30, a.z - 0.3), (-0.55, a.y + 0.40, a.z - 0.3), 0.10, "graphite", 14, lv=1)


def louvres(r, h):
    for i in range(6):
        y = 6.34 - i * 0.32
        p = r.part(f"Lamelle{i}", (-3.66, y, -3.55), h)
        HPen(p).box((-3.675, y - 0.155, -3.55), (0.022, 0.29, 2.14), "hull_shade", bevel=0.008, lv=1)
        HPen(p).box((-3.69, y - 0.28, -3.55), (0.016, 0.03, 2.08), "safety", bevel=0.0, lv=0)


def door(r, h):
    p = r.part("Kabinentuer", DOOR, h)
    b = HPen(p)
    x, y, z = DOOR
    side = HPen(p, bone_frame((x, 0, 0), Z, Y, X))
    side.plate([(z + 0.04, y + 0.04), (z + 0.86, y + 0.04), (z + 0.86, y + 1.70), (z + 0.80, y + 1.80), (z + 0.04, y + 1.80)], 0.0, 0.05, "petrol", 0.015, 2, lv=2)
    side.plate([(z + 0.16, y + 0.95), (z + 0.74, y + 0.95), (z + 0.74, y + 1.66), (z + 0.16, y + 1.66)], 0.04, 0.06, "visor", 0.0, lv=1)
    side.plate([(z + 0.10, y + 0.16), (z + 0.80, y + 0.16), (z + 0.80, y + 0.22), (z + 0.10, y + 0.22)], 0.04, 0.06, "safety", 0.0, lv=1)
    b.bar([(x + 0.05, y + 0.86, z + 0.78), (x + 0.12, y + 0.86, z + 0.76), (x + 0.12, y + 0.86, z + 0.56), (x + 0.05, y + 0.86, z + 0.54)], 0.02, "chrome", 0.03, 6, lv=0)
    for yy in (y + 0.25, y + 1.45):
        b.tube((x + 0.03, yy, z), (x + 0.03, yy + 0.16, z), 0.035, "graphite", 10, lv=0)


def wiper(r, h):
    base = Vector((CAB_X - 0.70, 6.90, 2.99))
    up = Vector((0, math.cos(math.radians(8)), -math.sin(math.radians(8))))
    n = Vector((0, math.sin(math.radians(8)), math.cos(math.radians(8))))
    p = r.part("Wischer", base, h)
    b = HPen(p)
    b.tube(base - n * 0.03, base + n * 0.04, 0.045, "graphite", 10, lv=1)
    b.tube(base + n * 0.035, base + n * 0.035 + up * 0.93, 0.018, "graphite_dark", 6, chamfer=0, lv=1)
    f = HPen(p, bone_frame(base + n * 0.055 + up * 0.62, X, up, n))
    f.box((0, 0, 0), (0.04, 0.66, 0.03), "rubber", bevel=0.0, lv=1)
    return n


def discharge(r, ob):
    """Short discharge boom on the left of the house (sways while digging) with a chute at its end."""
    piv = Vector((-3.56, 6.70, -5.10))
    b = HPen(ob)
    b.box(piv + Vector((0.06, 0, 0)), (0.16, 0.90, 0.90), "graphite", bevel=0.04, lv=1)
    p = r.part("Abwurfausleger", piv, ob)
    a = HPen(p)
    a.tube(piv - Vector((0, 0.42, 0)), piv + Vector((0, 0.42, 0)), 0.26, "safety", 24, lv=2)
    end = Vector((-5.25, 6.55, -5.10))
    limb(p, [(piv.x - 0.15, piv.y, piv.z, 0.60, 0.52), (end.x + 0.3, end.y, end.z, 0.50, 0.44)], "petrol", 2, 2, up=Y, lv=2)
    a.box(((piv.x + end.x) / 2, piv.y + 0.29, piv.z), (1.5, 0.05, 0.40), "rubber", bevel=0.0, lv=1)
    for e in (-1, 1):
        a.box(((piv.x + end.x) / 2, piv.y + 0.33, piv.z + e * 0.23), (1.5, 0.14, 0.04), "safety", bevel=0.01, lv=1)
    a.tube((end.x + 0.25, end.y, end.z - 0.3), (end.x + 0.25, end.y, end.z + 0.3), 0.17, "graphite", 16, lv=2)
    a.box((end.x + 0.05, end.y + 0.02, end.z), (0.30, 0.66, 0.66), "graphite", bevel=0.04, lv=2)
    a.box((-4.38, 6.376, piv.z), (1.1, 0.02, 0.08), "glow_cyan", (0, 0, 5.1), 0.0, lv=1)     # light strip along the sloping underside
    cp = end + Vector((-0.12, -0.30, 0))
    c = r.part("Abwurfrutsche", cp, p)
    q = HPen(c)
    q.loft([[(cp.x - 0.30, cp.y, cp.z - 0.30), (cp.x + 0.30, cp.y, cp.z - 0.30), (cp.x + 0.30, cp.y, cp.z + 0.30), (cp.x - 0.30, cp.y, cp.z + 0.30)],
            [(cp.x - 0.30, cp.y - 1.10, cp.z - 0.22), (cp.x + 0.16, cp.y - 1.10, cp.z - 0.22), (cp.x + 0.16, cp.y - 1.10, cp.z + 0.22), (cp.x - 0.30, cp.y - 1.10, cp.z + 0.22)]],
           "safety", 0.03, lv=2)
    q.box((cp.x - 0.07, cp.y - 1.12, cp.z), (0.40, 0.03, 0.38), "graphite_dark", bevel=0.0, lv=1)
    q.tube((cp.x, cp.y, cp.z - 0.34), (cp.x, cp.y, cp.z + 0.34), 0.07, "graphite", 10, lv=1)


def status_lamp(r, h):
    p = r.part("Statusleuchte", (0.55, APEX.y + 0.42, APEX.z + 0.30), h)
    b = HPen(p)
    c = Vector((0.55, APEX.y + 0.30, APEX.z + 0.30))
    b.tube(c, c + Vector((0, 0.12, 0)), 0.10, "graphite", 14, lv=1)
    b.lathe(c + Vector((0, 0.12, 0)), Y, [(0.08, -0.01), (0.08, 0.10), (0.05, 0.15), (0, 0.16)], "lamp", 16, lv=1)


def radar(r, h):
    """The bar turns above both lamps and inside the aerial, also while that leans to its limit; nothing rises above the
    tip of the aerial."""
    c = Vector((0, APEX.y + 0.42, APEX.z))
    p = r.part("Radar", c, h)
    b = HPen(p)
    b.tube(c, c + Vector((0, 0.10, 0)), 0.12, "graphite", 16, lv=1)
    b.tube(c - Vector((0, 0.18, 0)), c + Vector((0, 0.45, 0)), 0.06, "graphite", 12, open=3, lv=2)
    f = HPen(p, bone_frame(c + Vector((0, 0.484, 0)), X, Y, Z))
    f.box((0, 0, 0), (1.04, 0.14, 0.12), "hull", bevel=0.03, lv=2)
    f.box((0, 0.0, 0.065), (0.96, 0.08, 0.01), "glow_cyan", bevel=0.0, lv=1)
    f.box((0, 0.054, -0.03), (0.20, 0.08, 0.16), "safety", bevel=0.02, lv=1)


def aerial(r, h):
    c = Vector((-0.55, APEX.y + 0.40, APEX.z - 0.3))
    p = r.part("Antenne0", c, h)
    b = HPen(p)
    b.tube(c - Vector((0, 0.02, 0)), c + Vector((0, 0.56, 0)), 0.015, "graphite_dark", 6, 0.008, open=3, lv=1)      # top stays under 15 m (game fit)
    b.tube(c + Vector((0, 0.54, 0)), c + Vector((0, 0.60, 0)), 0.035, "safety", 8, lv=1)


# ====================================================================== boom and wheel
def boom(r, a):
    M = boom_frame()
    b = HPen(a, M)
    L = BOOM_LEN
    # hinge tube and root plates
    b.tube((-1.22, 0, 0), (1.22, 0, 0), 0.44, "safety", 32, chamfer=0.03, lv=2)
    for s in (-1, 1):
        side = HPen(a, M @ bone_frame((0, 0, 0), Z, Y, X))
        side.plate([(-0.40, -0.40), (-0.30, 0.42), (1.10, 0.95), (1.40, 0.95), (1.40, -0.95), (0.80, -0.95)], s * 0.98 - 0.10, s * 0.98 + 0.10, "petrol", 0.03, 2, lv=2)
    # lattice girder
    z0, z1, hw, hh = 1.30, 7.40, 0.90, 0.85
    corners = [(sx * hw, sy * hh) for sx in (-1, 1) for sy in (-1, 1)]
    for x, y in corners:
        b.tube((x, y, z0 - 0.08), (x, y, z1), 0.11, "safety" if y > 0 else "hull_shade", 12, lv=2)
    panels = 7
    step = (z1 - z0) / panels
    for i in range(panels + 1):
        z = z0 + i * step
        for (xa, ya), (xb, yb) in (((-hw, -hh), (hw, -hh)), ((-hw, hh), (hw, hh)), ((-hw, -hh), (-hw, hh)), ((hw, -hh), (hw, hh))):
            ex, ey = (0.05 if xa != xb else 0.0), (0.05 if ya != yb else 0.0)       # the ends stay inside the chords
            b.tube((xa + ex, ya + ey, z), (xb - ex, yb - ey, z), 0.065, "graphite", 8, open=3,
                   lv=2 if i == 0 and ya == yb == hh else 1)               # the first one carries the king post on every level
        if i == panels:
            break
        zn = z + step
        sgn = 1 if i % 2 == 0 else -1
        for x in (-hw, hw):
            b.tube((x, -hh * sgn, z), (x, hh * sgn, zn), 0.055, "graphite", 8, open=3, lv=1)
        b.tube((-hw * sgn, -hh, z), (hw * sgn, -hh, zn), 0.05, "graphite_dark", 8, open=3, lv=1)
    # light strip under the girder, held by a dark rail that runs into the cross tubes
    b.box((0, -hh - 0.13, (z0 + z1) / 2), (0.08, 0.03, z1 - z0 - 0.4), "glow_cyan", bevel=0.0, lv=1)
    b.box((0, -hh - 0.0825, (z0 + z1) / 2), (0.05, 0.085, z1 - z0 - 0.5), "graphite_dark", bevel=0.0, lv=1)
    # end frame towards the fork
    b.box((0, 0, z1 + 0.05), (2.70, 1.90, 0.30), "graphite", bevel=0.05, lv=2)
    b.box((0, 0, z1 + 0.21), (2.0, 0.22, 0.03), "hazard", bevel=0.0, lv=1)
    # conveyor: belt, skirts, idlers under the belt (drums are parts)
    bl = (0.60, 7.10)
    b.box((0, 1.04, (bl[0] + bl[1]) / 2), (1.40, 0.06, bl[1] - bl[0]), "rubber", bevel=0.0, lv=2)
    for e in (-1, 1):
        b.box((e * 0.74, 1.16, (bl[0] + bl[1]) / 2 + 0.3), (0.05, 0.28, bl[1] - bl[0] - 0.6), "safety", bevel=0.01, lv=1)
    for i in range(10 if r.lod < 2 else 0):
        z = 1.2 + i * 0.6
        b.tube((-0.66, 0.92, z), (0.66, 0.92, z), 0.07, "iron", 10, lv=1)
    # walkway on the right with a handrail
    wz = (1.6, 6.5)
    b.box((1.24, 0.70, (wz[0] + wz[1]) / 2), (0.62, 0.05, wz[1] - wz[0]), "hull_dark", bevel=0.01, lv=1)
    for i in range(int((wz[1] - wz[0]) / 0.25) if r.lod == 0 else 0):
        b.box((1.24, 0.73, wz[0] + 0.12 + i * 0.25), (0.56, 0.012, 0.04), "graphite_dark", bevel=0.0)
    for z in (wz[0] + 0.1, (wz[0] + wz[1]) / 2, wz[1] - 0.1):
        b.tube((1.52, 0.70, z), (1.52, 1.70, z), 0.03, "graphite", 8, lv=1)
        b.tube((0.92, 0.675, z), (1.52, 0.675, z), 0.035, "graphite", 8, lv=1)
    b.tube((1.52, 1.70, wz[0] + 0.1), (1.52, 1.70, wz[1] - 0.1), 0.035, "safety", 8, lv=1)
    b.tube((1.52, 1.20, wz[0] + 0.1), (1.52, 1.20, wz[1] - 0.1), 0.025, "graphite", 8, lv=1)
    # king post with its stays to the fork
    kp = Vector((0, hh, 1.30))
    b.box(kp + Vector((0, 1.65, 0)), (0.36, 3.30, 0.36), "safety", bevel=0.04, lv=2)
    b.box(kp + Vector((0, 3.30, 0)), (2.30, 0.24, 0.30), "graphite", bevel=0.03, lv=2)
    b.tube(kp + Vector((0, 3.42, 0)), kp + Vector((0, 3.60, 0)), 0.10, "graphite_dark", 12, lv=1)
    for s in (-1, 1):
        b.tube(kp + Vector((s * 1.05, 3.30, 0)), (s * 1.26, 1.55, 10.2), 0.035, "graphite_dark", 6, chamfer=0, lv=1)
        b.tube(kp + Vector((s * 0.95, 3.30, 0)), kp + Vector((s * 1.165, 3.30, 0)), 0.08, "safety", 10, lv=1)
    # fork round the wheel, hub axle, bearings, gearbox
    for s in (-1, 1):
        side = HPen(a, M @ bone_frame((0, 0, 0), Z, Y, X))
        fork = [(7.00, -0.80), (7.00, 1.00), (10.0, 1.70), (12.4, 1.30), (13.9, 0.55), (13.95, -0.45), (13.1, -1.05), (10.0, -1.00)]
        side.plate(fork, s * 1.26 - 0.11, s * 1.26 + 0.11, "safety" if s > 0 else "petrol", 0.04, 2, lv=2)
        side.plate([(8.0, 1.10), (11.2, 1.48), (11.2, 1.56), (8.0, 1.18)], s * 1.26 - 0.13 if s < 0 else s * 1.26 + 0.11, s * 1.26 - 0.11 if s < 0 else s * 1.26 + 0.13,
                   "glow_cyan", 0.0, lv=1)
        stripes(b, (s * 1.38, 0.0, 8.6), (1.4, 0.35, 0.02), 6, rot=(0, 90 * s, 0))
    b.tube((-1.55, 0, L), (1.55, 0, L), 0.42, "iron", 24, lv=2)
    b.tube((-1.85, 0, L), (-1.36, 0, L), 0.80, "graphite", 32, chamfer=0.04, lv=2)
    b.cap((-1.85, 0, L), (-1, 0, 0), 0.55, "safety", 0.08, 24, 8, lv=1)
    b.tube((1.36, 0, L), (2.25, 0, L), 1.02, "petrol", 40, chamfer=0.05, lv=2)
    b.ring((2.20, 0, L), X, 0.62, 1.06, 0, 0.06, "safety", 40, lv=1)
    b.screws((2.26, 0, L), X, 0.84, 16, 0.04)
    b.box((1.80, 0.85, L - 1.40), (0.84, 0.90, 1.60), "hull", bevel=0.08, lv=2)
    b.box((1.80, 1.31, L - 1.40), (0.70, 0.04, 1.30), "vent", bevel=0.0, lv=1)
    b.tube((1.80, 0.85, L - 2.20), (1.80, 0.85, L - 2.35), 0.30, "graphite", 20, lv=1)
    b.hose([(1.80, 0.40, L - 2.0), (1.95, -0.4, L - 1.6), (2.1, -0.6, L - 0.8)], 0.05, "hose", 0.2, 8, lv=1)


def boom_parts(r, a):
    M = boom_frame()
    L = BOOM_LEN
    for i, z in enumerate((0.70, 7.00)):
        c = M @ Vector((0, 0.80, z))
        p = r.part(f"Bandtrommel{i}", c, a)
        b = HPen(p, M)
        b.tube((-0.72, 0.80, z), (0.72, 0.80, z), 0.19, "graphite", 24, lv=1)
        for e in (-1, 1):
            b.lathe((e * 0.72, 0.80, z), (e, 0, 0), [(0.178, -0.008), (0.155, 0.03), (0, 0.035)], "safety", 20, lv=1)
            for k in range(3 if r.lod == 0 else 0):
                ang = 2 * math.pi * k / 3
                b.box((e * 0.75, 0.80 + math.sin(ang) * 0.09, z + math.cos(ang) * 0.09), (0.02, 0.05, 0.05), "graphite_dark", bevel=0.0)
    # wheel drive: coupling disc on the gearbox
    c = M @ Vector((2.25, 0, L))
    p = r.part("Radantrieb", c, a)
    b = HPen(p, M)
    b.tube((2.25, 0, L), (2.45, 0, L), 0.62, "graphite", 32, chamfer=0.03, lv=2)
    for k in range(6):
        ang = 2 * math.pi * k / 6
        b.box((2.47, math.sin(ang) * 0.42, L + math.cos(ang) * 0.42), (0.06, 0.14, 0.14), "safety", (math.degrees(-ang), 0, 0), 0.02, lv=1)
    b.tube((2.45, 0, L), (2.55, 0, L), 0.20, "glow_cyan", 20, lv=1)
    beacon(r, a, "Warnleuchte3", M @ Vector((1.80, 1.30, L - 0.55)), 1.5)


def wheel(r, w):
    """Spoked drum with two rims and twelve buckets; buckets open towards +t (the game turns the wheel by +x)."""
    hub = HUB
    b = HPen(w)
    b.tube(hub - Vector((1.066, 0, 0)), hub + Vector((1.066, 0, 0)), 0.80, "graphite", 40, chamfer=0.04, lv=2)
    for e in (-1, 1):
        b.ring(hub + Vector((e * 1.08 - (0.06 if e > 0 else 0), 0, 0)), X, 0.45, 0.86, 0, 0.06, "safety", 40, lv=1)
        b.screws(hub + Vector((e * 1.078, 0, 0)), (e, 0, 0), 0.65, 12, 0.04)
    # drum and rims
    ring_x(w, hub, WHEEL_R - 0.15, WHEEL_R, -0.80, 0.80, "hull", 72)
    for e in (-1, 1):
        lo, hi = (0.80, 0.96) if e > 0 else (-0.96, -0.80)
        ring_x(w, hub, WHEEL_R - 0.40, WHEEL_R + 0.22, lo, hi, "safety", 72)
        ring_x(w, hub, 1.80, 2.05, lo + 0.02, hi - 0.02, "petrol", 48)
        lo2, hi2 = (0.96, 0.97) if e > 0 else (-0.97, -0.96)
        ring_x(w, hub, WHEEL_R - 0.10, WHEEL_R + 0.0, lo2, hi2, "glow_cyan", 72, lv=1)
        for k in range(8):
            ang = 2 * math.pi * (k + 0.5) / 8
            o = Vector((0, math.cos(ang), math.sin(ang)))
            t = Vector((0, -math.sin(ang), math.cos(ang)))
            mid = hub + Vector((e * 0.88, 0, 0)) + o * ((0.80 + WHEEL_R - 0.35) / 2)
            f = HPen(w, bone_frame(mid, X, o, t))
            f.box((0, 0, 0), (0.14, WHEEL_R - 1.15, 0.34), "hull_shade", bevel=0.03, lv=2)
            f.box((e * 0.075, 0, 0), (0.02, WHEEL_R - 1.5, 0.12), "safety", bevel=0.0, lv=1)
        b.screws(hub + Vector((e * 0.957, 0, 0)), (e, 0, 0), WHEEL_R - 0.25, 24, 0.035)
    for k in range(BUCKETS):
        bucket(r, w, 2 * math.pi * k / BUCKETS)


def _sec(xh, y0, y1, z, c=0.10):
    return [(-xh + c, y0, z), (xh - c, y0, z), (xh, y0 + c, z), (xh, y1 - c, z), (xh - c, y1, z), (-xh + c, y1, z), (-xh, y1 - c, z), (-xh, y0 + c, z)]


def bucket(r, w, ang):
    o = Vector((0, math.cos(ang), math.sin(ang)))
    t = Vector((0, -math.sin(ang), math.cos(ang)))
    M = bone_frame(HUB, X, o, t)
    f = HPen(w, M)
    R = WHEEL_R - 0.02
    f.loft([_sec(0.56, R, R + 0.38, -0.70, 0.08), _sec(0.70, R, R + 0.70, -0.25, 0.10), _sec(0.76, R, R + 0.92, 0.45, 0.12)], "hull", 0.03, lv=2)
    f.loft([_sec(0.80, R + 0.02, R + 0.96, 0.40, 0.12), _sec(0.80, R + 0.02, R + 0.96, 0.58, 0.12)], "safety", 0.02, lv=2)
    f.box((0, R + 0.48, 0.585), (1.30, 0.70, 0.02), "graphite_dark", bevel=0.0, lv=1)
    f.box((0, R + 0.30, 0.10), (1.56, 0.05, 0.55), "petrol", bevel=0.01, lv=1)
    for x in (-0.54, -0.18, 0.18, 0.54):
        base = M @ Vector((x, R + 0.90, 0.56))
        out = (M.to_3x3() @ Vector((0, 0.35, 1))).normalized()
        tooth(f, base, out, X, 0.24)


def big_wheel(r, g):
    """Stage 3 (wheel diameter 13 m in the rules): extension lips with long teeth on every bucket, cutters between them."""
    for k in range(BUCKETS):
        ang = 2 * math.pi * k / BUCKETS
        o = Vector((0, math.cos(ang), math.sin(ang)))
        t = Vector((0, -math.sin(ang), math.cos(ang)))
        M = bone_frame(HUB, X, o, t)
        f = HPen(g, M)
        R = WHEEL_R - 0.02
        f.loft([_sec(0.80, R + 0.90, R + 1.06, 0.20, 0.05), _sec(0.80, R + 0.90, R + 1.30, 0.56, 0.06)], "hazard", 0.02, lv=2)
        for x in (-0.48, 0.0, 0.48):
            base = M @ Vector((x, R + 1.24, 0.56))
            out = (M.to_3x3() @ Vector((0, 0.5, 1))).normalized()
            tooth(f, base, out, X, 0.36)
        # cutter between two buckets on each rim
        a2 = ang + math.pi / BUCKETS
        o2 = Vector((0, math.cos(a2), math.sin(a2)))
        t2 = Vector((0, -math.sin(a2), math.cos(a2)))
        for e in (-1, 1):
            base = HUB + Vector((e * 0.88, 0, 0)) + o2 * (WHEEL_R + 0.18)
            HPen(g, bone_frame(base, X, o2, t2)).box((0, 0.10, 0), (0.18, 0.30, 0.40), "graphite", bevel=0.03, lv=1)
            tooth(HPen(g), base + o2 * 0.25, (o2 + t2 * 0.6).normalized(), X, 0.34)


# ====================================================================== stage parts
def slew_drives(r, p):
    b = HPen(p)
    for c in ((-2.30, 2.64), (2.30, 2.64), (-3.985, 0.70), (3.92, -1.40)):
        base = Vector((c[0], DECK[1], c[1]))
        b.tube(base - Vector((0, 0.015, 0)), base + Vector((0, 0.18, 0)), 0.36, "graphite", 28, lv=2)
        b.tube(base + Vector((0, 0.18, 0)), base + Vector((0, 1.05, 0)), 0.30, "safety", 28, chamfer=0.03, lv=2)
        for k in range(8 if r.lod == 0 else 0):
            a = 2 * math.pi * k / 8
            if c[1] > 2 and k in (5, 6, 7):          # these ribs lie in the front wall of the house
                continue
            b.box(base + Vector((math.cos(a) * 0.30, 0.62, math.sin(a) * 0.30)), (0.04, 0.70, 0.04), "graphite_dark", bevel=0.0)
        b.tube(base + Vector((0, 1.05, 0)), base + Vector((0, 1.15, 0)), 0.22, "graphite_dark", 20, lv=1)
        b.band(base, Y, 0.30, 0.315, 0.86, 0.92, "glow_mint", 28, lv=1)


def hopper(r, p):
    b = HPen(p)
    hb = Hull([(-8.30, 8.30, 7.6, 6.90, 2.00, 4.0, 4.0), (-8.10, 8.55, 7.6, 6.88, 2.40, 5.0, 5.0), (-6.20, 8.55, 7.6, 6.88, 2.40, 5.0, 5.0),
               (-6.00, 8.30, 7.6, 6.90, 2.00, 4.0, 4.0)])
    core(hb, p, -8.30, -6.00, -8.15, -6.15, (-7.75, -7.48, -7.15), (-6.55, -6.82, -7.15), -0.020, "hull_shade")
    hb.skin(p, -8.15, -6.15, -30, 30, "safety", 0.02, seat(r), corner=0.08, bevel=0.01, res=0.24)
    hb.skin(p, -8.15, -6.15, 60, 120, "petrol", 0.02, seat(r), corner=0.08, bevel=0.01, mirror=False, res=0.24)
    b.ring((0, 8.55, -7.15), Y, 0.50, 0.70, 0, 0.08, "graphite", 32, lv=1)
    b.tube((0, 8.56, -7.15), (0, 8.62, -7.15), 0.52, "hull", 32, lv=1)


def beam_thrower(r, p):
    b = HPen(p)
    base = Vector((-2.10, 8.50, 0.40))
    b.tube(base - Vector((0, 0.14, 0)), base + Vector((0, 0.30, 0)), 0.70, "graphite", 32, open=1, lv=2)     # reaches down to the curved roof
    b.tube(base + Vector((0, 0.30, 0)), base + Vector((0, 1.10, 0)), (0.385, 0.385, 0.41)[r.lod], "hull", 28, lv=2)
    head = base + Vector((0, 1.35, 0.20))
    b.tube(head - Vector((0, 0, 0.60)), head + Vector((0, 0, 0.30)), 0.50, "petrol", 32, chamfer=0.04, lv=2)
    b.ring(head + Vector((0, 0, 0.30)), Z, 0.32, 0.56, 0, 0.12, "safety", 32, lv=1)
    b.tube(head + Vector((0, 0, 0.30)), head + Vector((0, 0, 0.36)), 0.32, "glow_magenta", 28, lv=1)
    c = head - Vector((0, 0, 0.15))
    q = r.part("Strahlspule", c, p)
    qq = HPen(q)
    for z in (-0.32, -0.06, 0.20):
        qq.ring(c + Vector((0, 0, z)), Z, 0.46, 0.60, 0, 0.10, "glow_magenta" if z == -0.06 else "safety", 32, lv=1)


# ====================================================================== assembly
def build(r):
    r.detail = 2.5
    u = r.part("Unterwagen", (0, 0, 0))
    undercarriage(r, u)
    names = []
    for tr, s in zip(TRACK, (-1, 1)):
        n, _, _ = track_parts(r, u, tr, side_tag(s), len(ROAD_Z), ROAD_Z, ROAD_R, ROLLERS, ROLLER_R)
        names += n
    r.wheel_names = names
    jacks(r, u)
    reel(r, u)

    ob = r.part("Oberbau", SLEW, u)
    deck(r, ob)
    h = r.part("Rumpf", SLEW, ob)
    house(r, h)
    cab(r, h)
    counterweight(r, h)
    mast(r, h)
    for i, c in enumerate(FANS):
        roof_fan(r, h, f"Luefter{i}", c)
    louvres(r, h)
    door(r, h)
    r.screen_normal = wiper(r, h)
    discharge(r, ob)
    status_lamp(r, h)
    radar(r, h)
    aerial(r, h)
    beacon(r, h, "Warnleuchte0", (-0.55, APEX.y + 0.27, APEX.z + 0.30), 1.4)
    beacon(r, h, "Warnleuchte1", (CAB_X - 0.55, 8.56, 2.05), 1.2)
    beacon(r, h, "Warnleuchte2", (-2.30, 6.90, -8.05), 1.4)

    a = r.part("Ausleger", HINGE, ob)
    boom(r, a)
    boom_parts(r, a)
    w = r.part("Schaufelrad", HUB, a)
    wheel(r, w)

    slew_drives(r, r.part("Schwenkantrieb", SLEW, ob, stage=1))
    hopper(r, r.part("Zusatzbunker", (0, 6.9, -7.15), h, stage=2))
    big_wheel(r, r.part("Grossrad", HUB, w, stage=3))
    beam_thrower(r, r.part("Strahlwerfer", (-2.10, 8.50, 0.40), h, stage=4))

    motions(r)
    r.anchor("BW_Seat", SEAT, ob)
    r.anchor("BW_Cam", CAM, ob)
    r.anchor("Radnabe", HUB, "Schaufelrad")


ALWAYS, RIDDEN, PARKED, SPEED, STEER, THROTTLE, BRAKE, BOOST, DIG = "Always", "Ridden", "Parked", "Speed", "Steer", "Throttle", "Brake", "Boost", "Dig"


def motions(r):
    m = r.motion
    tr = TRACK[0]
    big = tr.rc - tr.t / 2

    def radius(n):
        return big if n.startswith(("Kettenrad", "Leitrad")) else ROAD_R if n.startswith("Laufrad") else ROLLER_R
    F.track_motions(r, tr, r.wheel_names, radius, DRIVE)
    m("Oberbau", "turn", Y, -50, 50, "moved by code (BucketWheelRig: slew about the vertical through this pivot); no table rows")
    m("Ausleger", "turn", X, -30, 30, "moved by code (BucketWheelRig: luff about the hinge, - raises the wheel); no table rows")
    m("Schaufelrad", "spin", X, 0, 40, "moved by code (BucketWheelRig: 40 deg/s about x while digging or slewing); buckets open towards +spin; no table rows")
    for key, (s, z) in JACKS.items():
        m("Pratze_" + key, "slide", Y, -JACK_DROP, 0, "outrigger jack: the foot presses down onto the ground while digging", [("Slide", -JACK_DROP, DIG)])
    m("Kabeltrommel", "spin", X, -120, 120, "cable reel at the rear: pays out with speed, winds slowly while digging", [("Spin", -70, SPEED), ("Spin", 8, DIG)])
    for i in range(3):
        sg = 1 if i % 2 == 0 else -1
        m(f"Luefter{i}", "spin", Y, -600, 600, "roof fan of the machine house", [("Spin", 90 * sg, ALWAYS), ("Spin", 260 * sg, RIDDEN), ("Spin", 300 * sg, DIG)])
    for i in range(6):
        m(f"Lamelle{i}", "turn", Z, -55, 0, "louvre on the left flank, - opens (lower edge out): while digging (table: 'Lamelle*', delay 0.1)",
          [("Turn", -45, DIG), ("Turn", -15, RIDDEN)])
    m("Kabinentuer", "turn", Y, 0, 85, "cab door (hinge at its rear edge), + swings it open: open while parked", [("Turn", 80, PARKED)])
    m("Wischer", "turn", tuple(r.screen_normal), -60, 60, "windscreen wiper, axis = normal of the glass: sweeps while digging", [("Sway", 55, DIG)])
    for i in range(4):
        m(f"Warnleuchte{i}", "spin", Y, 0, 540, "rotating beacon", [("Spin", 400, DIG), ("Spin", 140, RIDDEN)])
    m("Radar", "spin", Y, 0, 120, "radar bar on the mast", [("Spin", 45, ALWAYS), ("Spin", 45, RIDDEN)])
    m("Antenne0", "turn", X, -15, 15, "whip aerial on the mast", [("Sway", 3, ALWAYS), ("Sway", 6, DIG), ("Turn", -8, SPEED)])
    m("Abwurfausleger", "turn", Y, -14, 14, "discharge boom: swings to and fro while digging", [("Sway", 12, DIG)])
    m("Abwurfrutsche", "turn", Z, -20, 20, "chute at the end of the discharge boom: rocks while digging", [("Sway", 10, DIG), ("Turn", -6, DIG)])
    for i in range(2):
        m(f"Bandtrommel{i}", "spin", X, -400, 0, "conveyor drum of the boom belt (runs towards the house)", [("Spin", -300, DIG), ("Spin", -20, RIDDEN)])
    m("Radantrieb", "spin", X, 0, 400, "coupling of the wheel gearbox (fast while the wheel turns)", [("Spin", 280, DIG)])
    m("Strahlspule", "spin", Z, 0, 360, "coils of the discharge beam (stage 4)", [("Spin", 260, DIG), ("Spin", 20, ALWAYS)])


# ------------------------------------------------------------------ preview and checks
def dig_pose():
    turns = {"Oberbau": ((0, 1, 0), 22), "Ausleger": ((1, 0, 0), 9), "Schaufelrad": 12}
    turns.update({f"Lamelle{i}": -45 for i in range(6)})
    turns.update({"Abwurfausleger": 10, "Abwurfrutsche": -12, "Wischer": 40, "Warnleuchte0": 30, "Warnleuchte1": 100, "Warnleuchte2": 200,
                  "Warnleuchte3": 300, "Radar": 70})
    slides = {"Pratze_" + k: (0, -JACK_DROP, 0) for k in JACKS}
    return dict(turns=turns, slides=slides)


POSES = {
    "graben": dig_pose(),
    "geparkt": dict(turns={"Kabinentuer": 80}),
    "schwenk": dict(turns={"Oberbau": ((0, 1, 0), 50), "Ausleger": ((1, 0, 0), -30)}),
    "senken": dict(turns={"Oberbau": ((0, 1, 0), -50), "Ausleger": ((1, 0, 0), 30)}),
}
CLEAR = [("graben", "Pratze_" + k, ("Unterwagen",)) for k in JACKS] + \
        [("graben", "Abwurfausleger", ("Rumpf", "Oberbau")), ("graben", "Lamelle0", ("Rumpf", "Lamelle1")), ("geparkt", "Kabinentuer", ("Rumpf", "Oberbau")),
         ("schwenk", "Ausleger", ("Oberbau", "Rumpf")), ("senken", "Ausleger", ("Oberbau", "Rumpf")),
         ("schwenk", "Schaufelrad", ("Unterwagen", "Oberbau")), ("senken", "Oberbau", ("Unterwagen", "Kabeltrommel", "Pratze_HL", "Pratze_HR")),
         ("schwenk", "Rumpf", ("Unterwagen", "Kabeltrommel", "Warnleuchte2"))]

# Findings of the audit that are right by design (fahrzeug_audit.py).
AUDIT_ALLOW = (
    ("motion", "Kette*", "Kette*", None, 0.0, "chain: the game scrolls all four pieces of a track together by less than one link and jumps back; the audit "
     "moves one piece alone into its neighbour"),
    ("float", "Kette*", "*", None, 0.0, "track shoes lie one by one with a gap of a tenth of the pitch, the pins between them are not modelled; "
     "the chain runs clear of the wheels"),
    ("motion", "Warnleuchte*", "Rumpf", None, 0.0, "beacon lens turns on its foot (round contact face, bearing)"),
    ("motion", "Warnleuchte*", "Ausleger", None, 0.0, "beacon lens turns on its foot (round contact face, bearing)"),
)

# Scale figure on the deck in front of the house (the rider proper stands in the closed cab at BW_Seat, as in the old model).
_F = DECK[1]
_P = (-3.88, -0.6)
RIDER = {"hip": (_P[0], _F + 0.95, _P[1]), "chest": (_P[0], _F + 1.30, _P[1] + 0.02), "head": (_P[0], _F + 1.62, _P[1] + 0.04),
         "thigh": (_P[0] + 0.10, _F + 0.92, _P[1]), "knee": (_P[0] + 0.11, _F + 0.50, _P[1] + 0.04), "ankle": (_P[0] + 0.11, _F + 0.08, _P[1]),
         "toe": (_P[0] + 0.12, _F + 0.03, _P[1] + 0.15), "shoulder": (_P[0] + 0.20, _F + 1.46, _P[1]), "elbow": (_P[0] + 0.30, _F + 1.18, _P[1] + 0.10),
         "hand": (_P[0] + 0.34, _F + 0.98, _P[1] + 0.28)}
MID = (0, 6.5, 6.0)
SHOTS = (
    ("vorne", dict(target=MID, yaw=218, pitch=16, distance=52, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=3, distance=50, stage=0)),
    ("hinten", dict(target=MID, yaw=38, pitch=20, distance=52, stage=0)),
    ("oben", dict(target=MID, yaw=90, pitch=78, distance=52, stage=0)),
    ("cockpit", dict(eye=tuple(CAM), target=tuple(HUB), fov=70, stage=0)),
    ("ausbau", dict(target=MID, yaw=142, pitch=18, distance=52, stage=4)),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=22, distance=52, stage=4)),
    ("graben", dict(target=MID, yaw=245, pitch=14, distance=54, stage=4, pose="graben")),
    ("graben_hinten", dict(target=MID, yaw=40, pitch=16, distance=54, stage=0, pose="graben")),
    ("geparkt", dict(target=(CAB_X, 7.0, 1.2), yaw=-60, pitch=18, distance=14, stage=0, pose="geparkt")),
    ("fahrer", dict(target=(-3.6, 5.2, -0.6), yaw=115, pitch=10, distance=17, stage=1, dummy=True)),
    ("rad", dict(target=(0, 5.4, 15.0), yaw=230, pitch=10, distance=20, stage=0)),
    ("kette", dict(target=(3.4, 1.4, 0.0), yaw=-70, pitch=8, distance=17, stage=0)),
    ("schwenk", dict(target=MID, yaw=200, pitch=20, distance=56, stage=0, pose="schwenk")),
    ("lod1", dict(target=MID, yaw=218, pitch=16, distance=52, stage=4, level=1)),
    ("lod2", dict(target=MID, yaw=218, pitch=16, distance=52, stage=4, level=2)),
)
RIG = {"leans": False, "driveSpeed": DRIVE, "slewPivot": list(SLEW), "boomHinge": list(HINGE), "hub": list(HUB), "wheelRadius": WHEEL_R + 0.98,
       "seat": [round(c, 3) for c in SEAT], "camera": list(CAM), "jackDrop": JACK_DROP}
