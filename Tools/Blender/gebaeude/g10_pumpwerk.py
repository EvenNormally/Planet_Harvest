"""g10 Pumpwerk (Building_PumpHub): 4 x 4 m booster station, the detailed successor of Tools/Blender/pumpen/p05_pumpwerk.py.

Unity space, metres, +z = operating side, origin = footprint centre at the foot. Drop-in replacement of the pump kit model:
same file name, footprint, height (3.6 m), anchors (Bedienpult, no Port_Out), collider names and every part that
Assets/_Game/Buildings/PumpRig.cs drives, with the same pivots and axes (pump_kit.py, MOTION CONTRACT):

  Schwungrad0         flywheel AND the whole crankshaft (webs, pins, pulley, governor drive): spins about x by the crank
                      angle. Because the crank pins ride on it, the rods really follow them.
  Kolben0..3          crossheads with piston rods, slide along y (RIG crank 0.15 m, rod 0.58 m); even ones rest at the top
  Pleuel0..3          connecting rods, children of their crosshead, pivot = crosshead pin, swing about x
  Regler              flyball governor spindle, spins about y; Reglerarm0 (-x) / Reglerarm1 (+x) swing out about z
  Ventilrad0          main valve wheel facing +z, turns about z
  Zeiger0..2          needles of the three big gauges facing +z, rest pointing up
  Statuslampe, Stufe1..2

Layout: open four-cylinder engine in the middle (flywheel and V-belt pulley left, governor right), two centrifugal
boosters under the air vessel at the back (impellers behind round windows), generator on the belt, radiator with
shutters and fan at the front right, gauge board above the distribution manifold at the front, control desk with a radar
screen at the front left, a gantry with beacon, floodlights and aerial along the back edge.

Every other moving part is declared with r.moving(...) for the movement table (gebaeude_kit: MOTION TABLE). The kit lists
the signals of the workshop; this module adds "fill" (BuildingRig.Fill) to that list for its own run.
"""
import math

from mathutils import Matrix, Quaternion, Vector

import gebaeude_kit as G
from gebaeude_kit import PLAN, Pen, X, Y, Z, axis_frame, bone_frame, cut_rect, gear_outline, outline, trs
import pump_kit as P

if "fill" not in G.SIGNALS:
    G.SIGNALS = G.SIGNALS + ("fill",)       # BuildingRig.Fill (0..1); the kit only lists the workshop's signals

NAME = "Building_PumpHub"
DESCRIPTION = ("Pumpwerk 4 x 4 m: offene Vierzylinder-Maschine mit sichtbarer Kurbelwelle, Schwungrad und Keilriemen zum Generator, "
               "Fliehkraftregler, Windkessel mit zwei Kreiselpumpen (Laufraeder hinter Rundfenstern), Kuehler mit Jalousie und "
               "Luefter, Verteiler mit Schiebern und Durchflussanzeigen, Tafel mit drei Manometern, Pult mit Radarschirm, "
               "Portal mit Rundumleuchte und Antenne. PumpRig-Teile siehe pump_kit (MOTION CONTRACT), weitere siehe moving.")
SIZE = 4.0
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.6
LEVELS = 2
NO_PORT = True
PARTS = ("Schwungrad0", "Kolben0", "Kolben1", "Kolben2", "Kolben3", "Pleuel0", "Pleuel1", "Pleuel2", "Pleuel3", "Regler",
         "Reglerarm0", "Reglerarm1", "Ventilrad0", "Zeiger0", "Zeiger1", "Zeiger2")
RIG = {"crank": 0.15, "rod": 0.58}
AO_REACH = 0.34

SY, SZ = 0.9, -0.25                         # crankshaft axis (along x)
CRANK, ROD = RIG["crank"], RIG["rod"]
XS = (-0.95, -0.4, 0.15, 0.7)               # cylinders
BEARINGS = (-1.225, -0.675, -0.125, 0.425, 0.975)
PIN_HIGH = SY + CRANK + ROD                 # crosshead pin at its top (even pistons rest here)
DECK = 1.84                                 # underside of the cylinder deck
ROD_TOP = 2.30                              # piston rod end at the top of the stroke (inside the cylinder)
FW_X, FW_R = -1.5, 0.6                      # flywheel
PULLEY_X = -1.86                            # plane of the V-belt
GEN = (-1.53, 0.62, -1.40)                  # generator axis centre (along x)
GOV = (1.4, 2.05, -0.25)                    # governor spindle foot (pivot of Regler)
HINGE_Y, ARM, BALL = 3.12, 0.42, 0.09
VESSEL = (2.42, -1.32, 0.42)                # y, z, radius of the air vessel (axis along x)
VOLUTES = (-0.5, 0.35)                      # x of the two boosters
VOL_Y, VOL_Z = 0.68, -1.72                  # centre height, front face (towards -z) of the volute bodies
DESK = (-1.85, -0.72, 1.1, 1.70)            # x0, x1, z0, z1 of the control desk
BOARD = (-0.5, 1.2, 1.35, 2.2, 1.30)        # x0, x1, y0, y1, back face z of the gauge board
HEADER = (0.78, 1.02)                       # y, z of the distribution manifold (along x)
COOLER = (1.3, 1.95, 0.45, 1.25)            # x0, x1, z0, z1 of the radiator

CLEAR = (
    ("place in front of the desk", (-1.78, 0.3, 1.86), (-0.7, 2.2, 2.2), ()),
    ("governor sweep", (0.82, 2.55, -0.82), (1.98, 3.2, 0.32), ("Regler", "Reglerarm0", "Reglerarm1")),
)
UNCOVERED_OK = ()

VIEWS = (
    ("vorne", (-5.6, 3.3, 7.4), (0.0, 1.45, 0.1), 36, (0.9, 0, 2.6, 200)),
    ("hinten", (6.0, 3.9, -7.0), (0.0, 1.5, -0.3), 36, (2.6, 0, -2.4, 30)),
    ("oben", (1.8, 10.5, 4.6), (0.0, 1.0, 0.0), 32, None),
    ("nah", (1.75, 2.55, 3.1), (-0.45, 1.35, -0.3), 48, None),
    ("rechts", (7.6, 2.6, 1.6), (0.0, 1.55, -0.2), 34, (2.65, 0, 0.8, 90)),
    ("triebwerk", (2.3, 3.3, 0.3), (-0.4, 1.1, -0.3), 44, None),
    ("links", (-7.4, 2.5, -1.8), (0.0, 1.45, -0.3), 34, (-2.7, 0, 0.6, 270)),
)
WORK_VIEWS = (
    ("vorne", (-5.6, 3.3, 7.4), (0.0, 1.45, 0.1), 36, (0.9, 0, 2.6, 200)),
    ("nah", (1.75, 2.55, 3.1), (-0.45, 1.35, -0.3), 48, None),
    ("hinten", (6.0, 3.9, -7.0), (0.0, 1.5, -0.3), 36, (2.6, 0, -2.4, 30)),
    ("triebwerk", (2.3, 3.3, 0.3), (-0.4, 1.1, -0.3), 44, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.6, "fill": 0.6}
WORK_SECONDS = 0.7


# ------------------------------------------------------------------ frames and small shapes (shared with g11_kugeltank)
def plan(part, y=0.0):
    """Pen with u = x, v = z, w = height above y."""
    return Pen(part, Matrix.Translation((0, y, 0)) @ PLAN)


def side(part, origin=(0, 0, 0)):
    """Pen with u = z, v = y, w = x (measured from origin)."""
    return Pen(part, bone_frame(origin, Z, Y, X))


def facing(part, c, axis):
    """Pen in the frame of axis_frame(c, axis): local z along axis, local y as close to up as possible."""
    return Pen(part, axis_frame(Vector(c), Vector(axis)))


def dial(b, c, r, axis=Z, rim="brass", face="dial", lv=1, body=True):
    """Gauge on `axis`: housing, face, bezel, scale from 210 (zero) to -30 degrees (full, red end) in the axis frame."""
    a = Vector(axis).normalized()
    c = Vector(c)
    if body:
        b.tube(c - a * r * 0.5, c, r * 1.1, "graphite", 24, lv=lv)
    b.tube(c - a * 0.002, c + a * r * 0.05, r, face, 24, chamfer=0, lv=lv)
    b.ring(c, a, r * 0.96, r * 1.16, 0.0, r * 0.18, rim, 24, lv=lv)
    rot = axis_frame(c, a).to_3x3()
    for k in range(9):
        ang = math.radians(210 - k * 30)
        d = rot @ Vector((math.cos(ang), math.sin(ang), 0))
        b.tube(c + d * r * (0.66 if k % 2 == 0 else 0.74) + a * r * 0.05, c + d * r * 0.88 + a * r * 0.05, r * 0.045,
               "red" if k >= 7 else "graphite_dark", 4, chamfer=0, lv=0)
    for k in range(3):                                          # coloured band under the scale: green, amber, red
        ang0, ang1 = math.radians(210 - k * 80), math.radians(130 - k * 80)
        pts = []
        for t in range(5):
            ang = ang0 + (ang1 - ang0) * t / 4
            pts.append((math.cos(ang), math.sin(ang)))
        poly = [(x * r * 0.9, y * r * 0.9) for x, y in pts] + [(x * r * 0.95, y * r * 0.95) for x, y in reversed(pts)]
        Pen(b.p, b.m @ axis_frame(c, a)).plate(poly, r * 0.05, r * 0.065, ("leaf", "hazard", "red")[k], 0, lv=0)


def needle(part, c, r, axis=Z, angle=90.0, colour="red"):
    """Needle of a dial on `axis`, pointing at `angle` (axis frame, 90 = up) in the rest pose; the pivot is c."""
    a = Vector(axis).normalized()
    m = axis_frame(Vector(c), a) @ Matrix.Rotation(math.radians(angle), 4, 'Z')
    f = Pen(part, m)
    f.plate([(-r * 0.22, -r * 0.05), (r * 0.82, -r * 0.012), (r * 0.86, 0.0), (r * 0.82, r * 0.012), (-r * 0.22, r * 0.05)],
            r * 0.08, r * 0.11, colour, 0, lv=1)
    f.lathe((0, 0, r * 0.06), Z, [(r * 0.13, 0), (r * 0.13, r * 0.08), (r * 0.06, r * 0.12), (0, r * 0.12)], "graphite_dark", 12, lv=1)


def wheel(f, c, axis, r, colour="safety", spokes=4, lv=1):
    """Hand wheel around `axis` (draw it into its own part, pivot = c): rim, hub, spokes, grip."""
    a = Vector(axis).normalized()
    c = Vector(c)
    f.ring(c - a * r * 0.09, a, r * 0.8, r, 0.0, r * 0.18, colour, 24, lv=lv)
    f.tube(c - a * r * 0.16, c + a * r * 0.16, r * 0.2, "graphite", 12, lv=lv)
    f.tube(c + a * r * 0.15, c + a * r * 0.2, r * 0.12, "chrome", 10, chamfer=0, lv=0)
    rot = axis_frame(c, a).to_3x3()
    for k in range(spokes):
        ang = math.pi / 4 + k * 2 * math.pi / spokes
        d = rot @ Vector((math.cos(ang), math.sin(ang), 0))
        f.tube(c + d * r * 0.18, c + d * r * 0.84, r * 0.065, colour, 6, chamfer=0, lv=lv)
    d = rot @ Vector((math.cos(math.pi / 4), math.sin(math.pi / 4), 0))
    f.tube(c + d * r * 0.9, c + d * r * 0.9 + a * r * 0.5, r * 0.07, "graphite_dark", 8, lv=0)


def impeller(f, c, axis, r, blades=7, colour="safety", lv=1):
    """Pump impeller on `axis` (own part, pivot = c): back plate, curved vanes, hub nose."""
    a = Vector(axis).normalized()
    m = axis_frame(Vector(c), a)
    q = Pen(f.p, f.m @ m)
    q.lathe((0, 0, 0), Z, [(0, -0.012), (r, -0.012), (r, 0.0), (r * 0.35, 0.006), (0, 0.006)], "graphite", 28, lv=lv)
    for i in range(blades):
        base = 2 * math.pi * i / blades
        pts_in, pts_out = [], []
        for t in range(6):
            s = t / 5
            rr = r * (0.3 + 0.66 * s)
            ang = base + 0.95 * s
            th = r * (0.045 - 0.02 * s)
            pts_in.append(((rr - 0.0) * math.cos(ang) - th * math.sin(ang) * 0, (rr) * math.sin(ang)))
            pts_out.append((rr * math.cos(ang + th / rr), rr * math.sin(ang + th / rr)))
        q.plate(pts_in + list(reversed(pts_out)), 0.0, r * 0.28, colour, 0, lv=lv)
    q.lathe((0, 0, 0), Z, [(r * 0.3, 0.0), (r * 0.3, r * 0.2), (r * 0.18, r * 0.42), (r * 0.06, r * 0.5), (0, r * 0.5)], "chrome", 18, lv=lv)


def paddles(f, c, axis, r, count=6, colour="safety"):
    """Paddle wheel of a flow indicator (own part, pivot = c)."""
    a = Vector(axis).normalized()
    q = Pen(f.p, f.m @ axis_frame(Vector(c), a))
    q.lathe((0, 0, 0), Z, [(0, -r * 0.2), (r * 0.25, -r * 0.2), (r * 0.25, r * 0.2), (0, r * 0.2)], "graphite", 12, lv=1)
    for k in range(count):
        q.sub(Matrix.Rotation(2 * math.pi * k / count, 4, 'Z')).box((r * 0.6, 0, 0), (r * 0.72, r * 0.09, r * 0.32),
                                                                       colour if k % 2 else "hazard", bevel=0, lv=1)


def beacon(r, body, name, foot, signal="working", speed=200, hint="beacon reflector turns while the station works"):
    """Rotating beacon on a foot: dark base, amber dome with a turning reflector inside (own part)."""
    x, y, z = foot
    b = Pen(body)
    b.lathe((x, y, z), Y, [(0.0, 0.0), (0.13, 0.0), (0.13, 0.05), (0.1, 0.07), (0.1, 0.09), (0, 0.09)], "graphite", 16, lv=1)
    b.ring((x, y, z), Y, 0.1, 0.135, 0.07, 0.1, "safety", 16, lv=0)
    for a in range(0, 360, 90):
        c, s = math.cos(math.radians(a + 45)), math.sin(math.radians(a + 45))
        b.hose([(x + 0.112 * c, y + 0.09, z + 0.112 * s), (x + 0.112 * c, y + 0.26, z + 0.112 * s), (x, y + 0.29, z)], 0.009, "graphite", 0.06, 5, lv=0)
    part = r.moving(name, (x, y + 0.09, z), body, "Spin", Y, speed, signal, hint)
    q = Pen(part)
    q.lathe((x, y + 0.09, z), Y, [(0.06, 0), (0.065, 0.16), (0.035, 0.19), (0, 0.195)], "glow_amber", 12, lv=2)
    arc = [(0.098 * math.cos(math.radians(a)), 0.098 * math.sin(math.radians(a))) for a in range(-75, 76, 25)]
    arc += [(0.085 * math.cos(math.radians(a)), 0.085 * math.sin(math.radians(a))) for a in range(75, -76, -25)]
    Pen(part, Matrix.Translation((x, y + 0.1, z)) @ PLAN).plate(arc, 0.0, 0.16, "chrome", 0, lv=1)
    return part


def pose_extra(r, turns, slides=None, scales=None):
    """Preview: adds rotations {part: (axis, degrees)} and offsets {part: (dx, dy, dz)} on top of the current pose."""
    for name, (axis, deg) in turns.items():
        o = r.obj(name)
        o.rotation_quaternion = o.rotation_quaternion @ Quaternion(P.K.B_axis(axis), math.radians(-deg))
    for name, d in (slides or {}).items():
        o = r.obj(name)
        o.location = o.location + P.K.B(d)
    for name, f in (scales or {}).items():
        r.obj(name).scale = (1, 1, f)
    import bpy
    bpy.context.view_layer.update()


# ------------------------------------------------------------------ plinth
def plinth(r, b):
    p = Pen(b)
    p.box((0, 0.1, 0), (3.9, 0.2, 3.9), "graphite", bevel=0.05, lv=2)
    xs = (-1.9, -1.27, -0.63, 0.0, 0.63, 1.27, 1.9)
    if r.lod == 2:
        p.box((0, 0.22, 0), (3.76, 0.04, 3.76), "deck", bevel=0, lv=2)
    else:
        for i, (x0, x1) in enumerate(zip(xs, xs[1:])):
            for k, (z0, z1) in enumerate(zip(xs, xs[1:])):
                verts, faces = P.K.geo_frustum((x1 - x0 - 0.02, z1 - z0 - 0.02), (x1 - x0 - 0.05, z1 - z0 - 0.05), 0.04)
                colour = "floor_dark" if z1 < 0.4 and -1.3 < x0 < 1.0 else "deck" if (i + k) % 2 else "floor"
                p.put((verts, faces), trs(((x0 + x1) / 2, 0.2, (z0 + z1) / 2)), colour, 0, lv=1)
    # hazard band on the front and the sides of the operating corner, anchor bolts, corner guards
    f = Pen(b, bone_frame((0, 0, 1.95), X, Y, Z))
    f.hazard((0.0, 0.1, 0.004), (3.3, 0.11, 0.012), 18, lv=1)
    for sx in (-1, 1):
        for sz in (-1, 1):
            p.box((sx * 1.88, 0.125, sz * 1.88), (0.16, 0.25, 0.16), "safety", bevel=0.03, lv=1)
            p.screw((sx * 1.88, 0.25, sz * 1.88), Y, 0.04)
    # drain grate and cable duct in the floor
    p.box((0.95, 0.242, 1.62), (0.6, 0.008, 0.24), "graphite_dark", bevel=0, lv=0)
    for i in range(7):
        p.box((0.71 + i * 0.08, 0.244, 1.62), (0.03, 0.008, 0.2), "iron", bevel=0, lv=0)
    p.box((-1.37, 0.243, 0.8), (0.14, 0.012, 1.5), "graphite_dark", bevel=0, lv=0)
    for i in range(6):
        p.box((-1.37, 0.245, 0.15 + i * 0.26), (0.15, 0.01, 0.03), "safety", bevel=0, lv=0)


# ------------------------------------------------------------------ engine
def engine(r, b):
    p = Pen(b)
    # bedplate with an oil sump and inspection covers
    p.box((-0.12, 0.395, -0.25), (2.4, 0.31, 0.94), "graphite", bevel=0.04, lv=2)
    p.box((-0.12, 0.56, -0.25), (2.44, 0.04, 0.98), "safety_dark", bevel=0.01, lv=1)
    for s in (-1, 1):
        f = Pen(b, bone_frame((0, 0, SZ + s * 0.47), (s, 0, 0) if s > 0 else (-1, 0, 0), Y, (0, 0, s)))
        for k, x in enumerate((-0.95, -0.4, 0.15, 0.7)):
            u = x * s
            f.panel((u - 0.2, u + 0.2), (0.3, 0.5), (-0.01, 0.02), "hull_dark", 0.04, bevel=0.008, lv=0)
            f.screws((u, 0.4, 0.02), Z, 0.16, 4, 0.016, phase=math.pi / 4)
        if s > 0:
            f.span((-1.24, -1.16), (0.32, 0.48), (0.0, 0.03), "glow_amber", 0, lv=0)
    # main bearing pedestals with orange caps
    for x in BEARINGS:
        p.box((x, 0.71, SZ), (0.12, 0.3, 0.3), "graphite", bevel=0.02, lv=1)
        p.tube((x - 0.065, SY, SZ), (x + 0.065, SY, SZ), 0.13, "safety", 20, lv=1)
        p.box((x, 0.83, SZ), (0.13, 0.08, 0.36), "safety", bevel=0.015, lv=1)
        for e in (-1, 1):
            p.tube((x, 0.87, SZ + e * 0.15), (x, 1.0, SZ + e * 0.15), 0.022, "iron", 6, lv=0)
            p.lathe((x, 1.0, SZ + e * 0.15), Y, [(0.035, 0), (0.035, 0.025), (0, 0.03)], "chrome", 6, lv=0)
    # outboard bearing for the flywheel shaft and the pulley
    p.box((-1.72, 0.57, SZ), (0.1, 0.66, 0.28), "graphite", bevel=0.02, lv=1)
    p.tube((-1.775, SY, SZ), (-1.665, SY, SZ), 0.12, "safety", 20, lv=1)
    p.box((-1.72, 0.25 + 0.02, SZ), (0.3, 0.04, 0.5), "graphite_dark", bevel=0.01, lv=0)
    # columns (A-frames), crosshead guides, deck, glands
    for x in XS:
        for s in (-1, 1):
            p.tube((x, 0.56, SZ + s * 0.42), (x, DECK, SZ + s * 0.33), 0.05, "petrol", 10, lv=1)
            p.box((x, 0.6, SZ + s * 0.42), (0.14, 0.08, 0.14), "graphite", bevel=0.01, lv=0)
            g0, g1 = 1.13, DECK
            p.tube((x, g0, SZ + s * 0.19), (x, g1, SZ + s * 0.19), 0.028, "chrome", 8, lv=0)
            for y in (g0 + 0.02, 1.48):
                p.box((x, y, SZ + s * 0.265), (0.05, 0.05, 0.13), "graphite", bevel=0, lv=0)
        p.lathe((x, DECK - 0.08, SZ), Y, [(0.045, 0), (0.075, 0.0), (0.075, 0.04), (0.11, 0.05), (0.11, 0.08), (0, 0.08)], "iron", 14, lv=0)
    for x in (XS[0] - 0.275,) + tuple(x + 0.275 for x in XS[:3]):
        y = DECK + 0.08
        p.lathe((x, y, SZ + 0.27), Y, [(0, 0), (0.04, 0.0), (0.04, 0.03), (0.03, 0.04), (0.03, 0.12), (0.04, 0.13), (0.04, 0.16), (0.012, 0.18),
                                       (0.012, 0.21), (0, 0.21)], "brass", 12, lv=0)
        p.ring((x, y, SZ + 0.27), Y, 0.026, 0.031, 0.05, 0.11, "glow_amber", 12, lv=0)
        p.tube((x, y + 0.03, SZ + 0.27), (x, y + 0.03, SZ + 0.15), 0.008, "brass", 5, chamfer=0, lv=0)
    deck = cut_rect(-1.28, 1.02, SZ - 0.36, SZ + 0.36, 0.12)
    plan(b).plate(deck, DECK, DECK + 0.08, "graphite", 0.02, lv=2)
    plan(b).plate(cut_rect(-1.3, 1.04, SZ - 0.38, SZ + 0.38, 0.13), DECK + 0.035, DECK + 0.06, "safety", 0.0, lv=1)
    # cylinders: barrel, fins, head with bolts, valve chests front (suction) and back (delivery)
    for i, x in enumerate(XS):
        y0 = DECK + 0.08
        p.lathe((x, y0, SZ), Y, [(0, 0), (0.205, 0), (0.205, 0.05), (0.168, 0.065), (0.168, 0.42), (0.205, 0.435), (0.205, 0.5),
                                  (0.175, 0.52), (0.12, 0.58), (0.05, 0.6), (0, 0.6)], "aqua", 32, lv=2)
        for k in range(4):
            p.ring((x, y0, SZ), Y, 0.165, 0.2, 0.11 + k * 0.075, 0.13 + k * 0.075, "aqua_dark", 32, lv=0)
        p.screws((x, y0 + 0.5, SZ), Y, 0.185, 8, 0.016)
        p.tube((x, y0 + 0.6, SZ), (x, y0 + 0.66, SZ), 0.04, "brass", 8, lv=0)
        for s, y_lo, y_hi, colour in ((1, 2.0, 2.26, "hull"), (-1, 2.04, 2.34, "hull_shade")):
            p.box((x, (y_lo + y_hi) / 2, SZ + s * 0.25), (0.17, y_hi - y_lo, 0.16), colour, bevel=0.02, lv=1)
            p.box((x, y_hi + 0.015, SZ + s * 0.25), (0.13, 0.03, 0.12), "graphite", bevel=0.005, lv=0)
        p.ring((x, y0, SZ), Y, 0.168, 0.172, 0.405, 0.42, "glow_cyan", 32, lv=0)
    # suction header in front (comes down at the right end towards the manifold), delivery header behind
    P.pipe(b, [(-1.12, 2.22, -0.62), (0.98, 2.22, -0.62)], 0.075, "aqua_dark", flanges=True)
    for x in (-0.55, 0.55):
        p.tube((x, 2.22, -0.62), (x, 2.22, -0.99), 0.06, "aqua_dark", 14, lv=1)
        p.ring((x, 2.22, -0.8), (0, 0, -1), 0.06, 0.09, -0.02, 0.02, "graphite", 14, lv=0)
    # flywheel guard: hazard arc over the top
    g = side(b, (FW_X, SY, SZ))
    for k in range(9):
        a0, a1 = math.radians(18 + k * 16), math.radians(34 + k * 16)
        ring = [(0.7 * math.cos(a0), 0.7 * math.sin(a0)), (0.7 * math.cos(a1), 0.7 * math.sin(a1)),
                (0.76 * math.cos(a1), 0.76 * math.sin(a1)), (0.76 * math.cos(a0), 0.76 * math.sin(a0))]
        g.plate(ring, -0.13, 0.13, "hazard" if k % 2 == 0 else "graphite_dark", 0, lv=1)
    for zz in (0.73 * math.cos(math.radians(18)), 0.73 * math.cos(math.radians(162))):
        p.tube((FW_X, 0.24, SZ + zz), (FW_X, SY + 0.73 * math.sin(math.radians(18)), SZ + zz), 0.03, "graphite", 8, lv=1)


def crankshaft(r, b):
    """Schwungrad0: flywheel, crank webs and pins, journals, pulley and the drive to the governor (all on the shaft axis)."""
    fw = r.part("Schwungrad0", pivot=(FW_X, SY, SZ), parent=b)
    q = Pen(fw)
    # flywheel
    q.ring((FW_X, SY, SZ), X, 0.49, FW_R, -0.08, 0.08, "safety", 56, lv=2)
    q.ring((FW_X, SY, SZ), X, 0.44, 0.5, -0.05, 0.05, "graphite", 36, lv=1)
    for s in (-1, 1):
        q.ring((FW_X + s * 0.081, SY, SZ), (s, 0, 0), 0.52, 0.57, -0.002, 0.006, "hazard", 56, lv=0)
    q.tube((FW_X - 0.11, SY, SZ), (FW_X + 0.11, SY, SZ), 0.12, "graphite", 20, lv=1)
    for s in (-1, 1):
        q.lathe((FW_X + s * 0.11, SY, SZ), (s, 0, 0), [(0.12, 0), (0.08, 0.02), (0.05, 0.02), (0.05, 0.05), (0, 0.06)], "chrome", 16, lv=0)
    f = side(fw, (FW_X, SY, SZ))
    for k in range(6):
        a = 2 * math.pi * k / 6 + math.pi / 6
        u, v = math.cos(a), math.sin(a)
        n = (-v, u)
        spoke = [(u * 0.1 + n[0] * 0.05, v * 0.1 + n[1] * 0.05), (u * 0.46 + n[0] * 0.035, v * 0.46 + n[1] * 0.035),
                 (u * 0.46 - n[0] * 0.035, v * 0.46 - n[1] * 0.035), (u * 0.1 - n[0] * 0.05, v * 0.1 - n[1] * 0.05)]
        f.plate(spoke, -0.035, 0.035, "graphite", 0.0, lv=1)
    q.screws((FW_X + 0.11, SY, SZ), X, 0.09, 6, 0.016)
    # journals: outboard end with the pulley, between the throws, to the governor gearbox
    q.tube((PULLEY_X - 0.05, SY, SZ), (FW_X - 0.11, SY, SZ), 0.065, "chrome", 14, lv=1)
    q.tube((FW_X + 0.11, SY, SZ), (XS[0] - 0.095, SY, SZ), 0.07, "chrome", 14, lv=1)
    for a, c in zip(XS, XS[1:]):
        q.tube((a + 0.095, SY, SZ), (c - 0.095, SY, SZ), 0.07, "chrome", 14, lv=1)
    q.tube((XS[-1] + 0.095, SY, SZ), (1.27, SY, SZ), 0.06, "chrome", 14, lv=1)
    # V-belt pulley (two grooves)
    q.lathe((PULLEY_X, SY, SZ), X, groove_profile(0.06, 0.15, 0.118), "iron", 28, lv=1)
    q.ring((PULLEY_X, SY, SZ), X, 0.06, 0.1, 0.044, 0.052, "safety", 16, lv=0)
    # crank throws: pin, two webs with counterweights
    for i, x in enumerate(XS):
        s = 1 if i % 2 == 0 else -1
        q.tube((x - 0.06, SY + s * CRANK, SZ), (x + 0.06, SY + s * CRANK, SZ), 0.05, "chrome", 14, lv=1)
        web = outline((0, 0, 0.1), (0, s * CRANK, 0.085), (0, -s * 0.06, 0.15), (0.0, -s * 0.13, 0.12), step=(20, 40, 60)[r.lod])
        for e in (-1, 1):
            w = Pen(fw, bone_frame((x, SY, SZ), Z, Y, X))
            w.plate(web, *sorted((e * 0.055, e * 0.095)), "iron", 0.008, lv=1)
            cw = [(0.12 * math.cos(math.radians(a)), -s * 0.12 * math.sin(math.radians(a)) - s * 0.06) for a in range(20, 161, 20)]
            w.plate(cw + [(0.0, -s * 0.02)], *sorted((e * 0.093, e * 0.1)), "safety", 0, lv=0)
    return fw


def pistons(r, b):
    for i, x in enumerate(XS):
        pin = PIN_HIGH - (0 if i % 2 == 0 else 2 * CRANK)
        k = r.part(f"Kolben{i}", pivot=(x, pin, SZ), parent=b)
        q = Pen(k)
        for e in (-1, 1):                                       # fork cheeks around the small end
            q.box((x + e * 0.068, pin - 0.01, SZ), (0.034, 0.15, 0.27), "safety", bevel=0.01, lv=1)
        q.box((x, pin + 0.072, SZ), (0.17, 0.035, 0.25), "safety", bevel=0.008, lv=1)
        for e in (-1, 1):                                       # slipper shoes against the guides
            q.box((x, pin, SZ + e * 0.143), (0.15, 0.14, 0.024), "chrome", bevel=0, lv=1)
            q.box((x, pin + 0.05, SZ + e * 0.143), (0.12, 0.02, 0.026), "graphite", bevel=0, lv=0)
        q.tube((x - 0.095, pin, SZ), (x + 0.095, pin, SZ), 0.026, "chrome", 10, lv=0)
        q.lathe((x, pin + 0.085, SZ), Y, [(0.06, 0), (0.06, 0.03), (0.042, 0.04), (0, 0.04)], "graphite", 12, lv=1)
        top = ROD_TOP - (PIN_HIGH - pin)
        q.tube((x, pin + 0.1, SZ), (x, top, SZ), 0.042, "chrome", 12, lv=1)
        c = r.part(f"Pleuel{i}", pivot=(x, pin, SZ), parent=k)
        q = Pen(c)
        big = pin - ROD
        q.ring((x, pin, SZ), X, 0.027, 0.05, -0.04, 0.04, "iron", 14, lv=1)
        q.ring((x, big, SZ), X, 0.051, 0.095, -0.042, 0.042, "iron", 20, lv=1)
        shank = [(-0.032, -0.03), (0.032, -0.03), (0.05, -ROD + 0.08), (-0.05, -ROD + 0.08)]
        g = side(c, (x, pin, SZ))
        g.plate(shank, -0.03, 0.03, "chrome", 0.0, lv=1)
        g.plate([(-0.012, -0.06), (0.012, -0.06), (0.018, -ROD + 0.1), (-0.018, -ROD + 0.1)], 0.029, 0.034, "petrol", 0, lv=0)
        g.plate([(-0.012, -0.06), (0.012, -0.06), (0.018, -ROD + 0.1), (-0.018, -ROD + 0.1)], -0.034, -0.029, "petrol", 0, lv=0)
        q.box((x, big - 0.115, SZ), (0.08, 0.04, 0.2), "safety", bevel=0.008, lv=1)
        for e in (-1, 1):
            q.tube((x, big - 0.13, SZ + e * 0.075), (x, big - 0.09, SZ + e * 0.075), 0.014, "iron", 6, chamfer=0, lv=0)


# ------------------------------------------------------------------ governor
def governor(r, b):
    gx, gy, gz = GOV
    p = Pen(b)
    p.box((gx, 0.9, gz), (0.38, 0.4, 0.38), "aqua_dark", bevel=0.04, lv=2)
    p.lathe((gx - 0.19, 0.9, gz), (-1, 0, 0), [(0.1, 0), (0.12, 0.01), (0.12, 0.06), (0.07, 0.08), (0, 0.08)], "safety", 16, lv=0)
    p.box((gx, 0.5, gz), (0.3, 0.52, 0.3), "graphite", bevel=0.03, lv=1)
    p.box((gx, 0.27, gz), (0.44, 0.06, 0.44), "graphite_dark", bevel=0.01, lv=0)
    p.tube((gx, 1.1, gz), (gx, gy, gz), 0.1, "hull", 18, lv=2)
    for y in (1.3, 1.65):
        p.ring((gx, y, gz), Y, 0.1, 0.13, 0.0, 0.06, "safety", 18, lv=0)
    p.lathe((gx, gy - 0.08, gz), Y, [(0.1, 0), (0.15, 0.0), (0.15, 0.06), (0.06, 0.09), (0, 0.09)], "graphite", 18, lv=1)
    p.ring((gx, 1.48, gz), Y, 0.1, 0.105, -0.1, 0.1, "glow_cyan", 18, lv=0)
    g = r.part("Regler", pivot=GOV, parent=b)
    q = Pen(g)
    q.tube((gx, gy - 0.05, gz), (gx, HINGE_Y + 0.08, gz), 0.034, "chrome", 10, lv=1)
    q.ring((gx, 2.42, gz), Y, 0.034, 0.065, -0.04, 0.04, "safety", 14, lv=1)
    q.ring((gx, 2.3, gz), Y, 0.034, 0.05, -0.012, 0.012, "graphite", 14, lv=0)
    q.box((gx, HINGE_Y, gz), (0.22, 0.05, 0.07), "graphite", bevel=0.01, lv=1)
    q.lathe((gx, HINGE_Y + 0.03, gz), Y, [(0.08, 0), (0.08, 0.05), (0.05, 0.12), (0.025, 0.2), (0, 0.2)], "safety", 16, lv=1)
    q.lathe((gx, HINGE_Y + 0.23, gz), Y, [(0, -0.05), (0.04, -0.035), (0.05, 0.0), (0.04, 0.035), (0, 0.05)], "brass", 12, lv=0)
    for i, s in enumerate((-1, 1)):
        hinge = (gx + s * 0.15, HINGE_Y, gz)
        for e in (-1, 1):
            q.box((gx + s * 0.14, HINGE_Y, gz + e * 0.032), (0.08, 0.06, 0.012), "graphite", bevel=0, lv=0)
        arm = r.part(f"Reglerarm{i}", pivot=hinge, parent=g)
        a = Pen(arm)
        a.tube((hinge[0], HINGE_Y, gz - 0.025), (hinge[0], HINGE_Y, gz + 0.025), 0.022, "iron", 8, chamfer=0, lv=0)
        a.tube(hinge, (hinge[0], HINGE_Y - ARM + 0.06, gz), 0.016, "chrome", 8, chamfer=0, lv=1)
        bc = (hinge[0], HINGE_Y - ARM - 0.02, gz)
        a.lathe(bc, Y, [(0, -BALL), (BALL * 0.6, -BALL * 0.8), (BALL * 0.92, -BALL * 0.38), (BALL, 0.0), (BALL * 0.92, BALL * 0.38),
                        (BALL * 0.6, BALL * 0.8), (0, BALL)], "brass", 16, lv=1)
        a.ring(bc, Y, BALL * 0.99, BALL * 1.06, -0.012, 0.012, "safety", 16, lv=0)


# ------------------------------------------------------------------ rear: air vessel, boosters, generator, gantry
def vessel(r, b):
    vy, vz, vr = VESSEL
    p = Pen(b)
    p.tube((-1.2, vy, vz), (1.2, vy, vz), vr, "tank", 48, chamfer=0, open=3, lv=2)
    for s in (-1, 1):
        p.lathe((s * 1.2, vy, vz), (s, 0, 0), [(vr, 0), (vr * 0.97, 0.06), (vr * 0.86, 0.13), (vr * 0.62, 0.19), (vr * 0.3, 0.225), (0, 0.23)], "tank", 48, lv=2)
        p.ring((s * 1.2, vy, vz), X, vr - 0.01, vr + 0.025, -0.03, 0.03, "aqua", 48, lv=1)
    for x in (-0.6, 0.6):
        p.ring((x, vy, vz), X, vr - 0.01, vr + 0.03, -0.05, 0.05, "aqua", 48, lv=1)
    p.ring((0.0, vy, vz), X, vr - 0.01, vr + 0.02, -0.16, 0.16, "petrol", 48, lv=2)
    p.ring((0.0, vy, vz), X, vr + 0.015, vr + 0.022, -0.02, 0.02, "glow_cyan", 48, lv=0)
    # rivet rows beside the bands and along the seams of the end domes
    for x in (-1.13, -0.68, -0.52, 0.52, 0.68, 1.13):
        for k in range(28):
            a = 2 * math.pi * k / 28
            n = Vector((0, math.sin(a), math.cos(a)))
            p.screw((x, vy + n.y * vr, vz + n.z * vr), tuple(n), 0.014, "aqua_dark")
    # name plate on the front of the vessel, facing the engine
    a = math.radians(40)
    n = Vector((0, math.sin(a), math.cos(a)))
    t = Pen(b, bone_frame(Vector((0, vy, vz)) + n * vr, X, Vector((0, math.cos(a), -math.sin(a))), n))
    t.span((-0.42, -0.2), (-0.1, 0.1), (-0.01, 0.012), "petrol", 0.01, lv=0)
    t.span((-0.39, -0.23), (0.02, 0.06), (0.012, 0.018), "glow_cyan", 0, lv=0)
    t.span((-0.39, -0.29), (-0.06, -0.02), (0.012, 0.018), "hull", 0, lv=0)
    t.span((0.2, 0.42), (-0.1, 0.1), (-0.01, 0.012), "petrol", 0.01, lv=0)
    for k in range(4):
        t.span((0.23 + k * 0.05, 0.26 + k * 0.05), (-0.07, -0.07 + (0.05, 0.11, 0.08, 0.13)[k]), (0.012, 0.018), "glow_amber" if k == 1 else "glow_cyan", 0, lv=0)
    # saddles on A-frames
    for x in (-0.95, 0.95):
        arc = [(vz + (vr + 0.005) * math.cos(math.radians(a)), vy + (vr + 0.005) * math.sin(math.radians(a))) for a in range(-35, -146, -10)]
        poly = [(vz - 0.36, 1.86), (vz + 0.36, 1.86), (vz + 0.36, arc[0][1])] + arc + [(vz - 0.36, arc[-1][1])]
        side(b, (x, 0, 0)).plate(poly, -0.06, 0.06, "safety", 0.015, lv=2)
        for s in (-1, 1):
            p.box((x, 1.055, vz + s * 0.3), (0.1, 1.63, 0.1), "graphite", bevel=0.02, lv=2)
            p.box((x, 0.28, vz + s * 0.3), (0.2, 0.08, 0.2), "graphite_dark", bevel=0.01, lv=0)
        p.tube((x, 0.4, vz - 0.27), (x, 1.75, vz + 0.27), 0.022, "hull_dark", 6, chamfer=0, lv=0)
        p.tube((x, 0.4, vz + 0.27), (x, 1.75, vz - 0.27), 0.022, "hull_dark", 6, chamfer=0, lv=0)
    # manhole on the back, safety valve and vent on top, sight glass
    p.tube((0.0, vy - 0.02, vz - vr + 0.08), (0.0, vy - 0.02, vz - vr - 0.07), 0.2, "graphite", 24, lv=1)
    p.tube((0.0, vy - 0.02, vz - vr - 0.07), (0.0, vy - 0.02, vz - vr - 0.1), 0.23, "safety", 24, lv=1)
    p.screws((0.0, vy - 0.02, vz - vr - 0.1), (0, 0, -1), 0.19, 10, 0.016)
    p.lathe((0.0, vy - 0.02, vz - vr - 0.1), (0, 0, -1), [(0.12, 0), (0.1, 0.03), (0, 0.035)], "hull", 16, lv=0)
    p.tube((0.0, vy - 0.02 + 0.11, vz - vr - 0.12), (0.0, vy - 0.02 - 0.11, vz - vr - 0.12), 0.018, "chrome", 6, chamfer=0, lv=0)
    sx = 0.62
    p.tube((sx, vy + vr - 0.05, vz), (sx, vy + vr + 0.12, vz), 0.055, "graphite", 12, lv=1)
    p.lathe((sx, vy + vr + 0.12, vz), Y, [(0.08, 0), (0.08, 0.04), (0.05, 0.07), (0.05, 0.16), (0.03, 0.2), (0, 0.2)], "red", 14, lv=1)
    p.tube((sx - 0.02, vy + vr + 0.27, vz), (sx - 0.26, vy + vr + 0.2, vz), 0.014, "chrome", 6, chamfer=0, lv=0)
    p.lathe((sx - 0.28, vy + vr + 0.2, vz), Y, [(0, -0.04), (0.04, -0.03), (0.045, 0), (0.04, 0.03), (0, 0.04)], "brass", 10, lv=0)
    p.tube((-0.62, vy + vr - 0.05, vz), (-0.62, vy + vr + 0.08, vz), 0.07, "graphite", 14, lv=1)
    p.lathe((-0.62, vy + vr + 0.08, vz), Y, [(0.1, 0), (0.1, 0.02), (0.06, 0.08), (0, 0.09)], "hull", 14, lv=1)
    # pressure gauge on the back (Manometer0) on a bracket
    gc = (-0.75, vy + 0.05, vz - vr - 0.12)
    p.box((gc[0], gc[1], vz - vr + 0.02), (0.06, 0.06, 0.3), "graphite", bevel=0, lv=0)
    dial(p, gc, 0.12, (0, 0, -1))
    m = r.moving("Manometer0", gc, b, "Turn", Z, 170, "working", "vessel pressure: needle rises from zero while the hub works")
    needle(m, gc, 0.12, (0, 0, -1), 210)


def booster(r, b, i, vx):
    """Centrifugal booster: volute facing -z with a round window, impeller (Laufrad{i}), motor behind, riser to the vessel."""
    p = Pen(b)
    cy, z0, z1 = VOL_Y, VOL_Z, -1.5
    spiral = [((0.26 + 0.12 * t / 36) * math.cos(math.radians(t * 10)), (0.26 + 0.12 * t / 36) * math.sin(math.radians(t * 10))) for t in range(37)]
    f = Pen(b, Matrix.Translation((vx, cy, 0)))
    f.plate(spiral, z0, z1, "aqua", 0.02, lv=2)
    f.box((0.32, 0.25, (z0 + z1) / 2), (0.13, 0.5, z1 - z0 - 0.04), "aqua", bevel=0.015, lv=2)
    f.ring((0, 0, 0), (0, 0, -1), 0.2, 0.31, -z0 - 0.0, -z0 + 0.07, "safety", 28, lv=1)
    f.ring((0, 0, 0), (0, 0, -1), 0.19, 0.205, -z0 + 0.0, -z0 + 0.06, "glow_cyan", 28, lv=0)
    f.screws((0, 0, z0 - 0.07), (0, 0, -1), 0.27, 8, 0.016)
    # feet
    p.box((vx, 0.33, (z0 + z1) / 2), (0.5, 0.18, 0.2), "graphite", bevel=0.02, lv=1)
    p.lathe((vx - 0.2, cy - 0.24, z0), (0, 0, -1), [(0.04, 0), (0.04, 0.02), (0.025, 0.03), (0, 0.03)], "brass", 8, lv=0)
    # motor behind the volute
    p.tube((vx, cy, z1), (vx, cy, -1.08), 0.19, "hull", 22, lv=2)
    for k in range(5):
        p.ring((vx, cy, z1), Z, 0.185, 0.215, 0.05 + k * 0.07, 0.075 + k * 0.07, "hull_shade", 22, lv=0)
    p.lathe((vx, cy, -1.08), Z, [(0.19, 0), (0.15, 0.04), (0.06, 0.06), (0, 0.06)], "graphite", 18, lv=1)
    p.box((vx, 0.37, -1.3), (0.34, 0.26, 0.3), "graphite", bevel=0.02, lv=1)
    p.box((vx + 0.2, cy + 0.12, -1.28), (0.1, 0.14, 0.18), "graphite_dark", bevel=0.01, lv=0)
    p.hose([(vx + 0.25, cy + 0.12, -1.28), (vx + 0.34, cy + 0.12, -1.28), (vx + 0.34, 0.25, -1.1)], 0.02, "hose", 0.08, 6)
    # riser to the vessel with a swing check valve
    rx = vx + 0.32
    p.tube((rx, 1.18, -1.61), (rx, 2.14, -1.61), 0.065, "aqua_dark", 14, lv=1)
    for y in (1.2, 1.88):
        p.ring((rx, y, -1.61), Y, 0.065, 0.095, -0.02, 0.02, "graphite", 14, lv=0)
    p.box((rx, 1.45, -1.61), (0.18, 0.24, 0.2), "safety_dark", bevel=0.03, lv=1)
    p.tube((rx + 0.08, 1.5, -1.61), (rx + 0.13, 1.5, -1.61), 0.035, "iron", 10, lv=0)
    lever = r.moving(f"Rueckschlag{i}", (rx + 0.12, 1.5, -1.61), b, "Turn", X, 32, "working",
                     "check valve lever: the counterweight lifts while water flows into the vessel")
    q = Pen(lever)
    q.tube((rx + 0.12, 1.5, -1.58), (rx + 0.12, 1.5, -1.84), 0.016, "chrome", 6, chamfer=0, lv=0)
    q.tube((rx + 0.1, 1.5, -1.61), (rx + 0.155, 1.5, -1.61), 0.03, "graphite", 10, chamfer=0, lv=0)
    q.tube((rx + 0.12, 1.5, -1.79), (rx + 0.12, 1.5, -1.87), 0.05, "red", 12, lv=0)
    wheel_part = r.moving(f"Laufrad{i}", (vx, cy, z0 - 0.035), b, "Spin", Z, 540 if i == 0 else -540, "working",
                          "booster impeller behind the window: spins while the hub pumps")
    impeller(Pen(wheel_part), (vx, cy, z0 - 0.035), (0, 0, -1), 0.18, 7, "safety" if i == 0 else "hazard")


def generator(r, b):
    gx, gy, gz = GEN
    p = Pen(b)
    x0, x1 = -1.74, -1.28
    p.tube((x0, gy, gz), (x1, gy, gz), 0.24, "petrol", 24, lv=2)
    for k in range(6):
        p.ring((x0, gy, gz), X, 0.235, 0.265, 0.06 + k * 0.07, 0.085 + k * 0.07, "petrol_dark", 24, lv=0)
    p.lathe((x0, gy, gz), (-1, 0, 0), [(0.24, 0), (0.18, 0.035), (0.06, 0.04), (0, 0.04)], "graphite", 20, lv=1)
    p.ring((x1, gy, gz), X, 0.17, 0.24, 0.0, 0.07, "graphite", 24, lv=1)
    p.box((-1.53, 0.31, gz), (0.44, 0.14, 0.44), "graphite", bevel=0.02, lv=1)
    p.box((-1.53, gy + 0.27, gz), (0.24, 0.12, 0.2), "safety", bevel=0.02, lv=1)
    p.box((-1.53, gy + 0.335, gz), (0.16, 0.012, 0.12), "glow_amber", bevel=0, lv=0)
    p.hose([(-1.45, gy + 0.3, gz), (-1.37, gy + 0.3, gz), (-1.37, 0.22, gz + 0.35), (-1.37, 0.22, 1.2)], 0.028, "hose", 0.15, 7)
    # grille in front of the fan, fan on the inner end, pulley outside
    p.ring((x1 + 0.07, gy, gz), X, 0.2, 0.24, 0.0, 0.05, "safety", 24, lv=0)
    for k in range(3):
        p.box((x1 + 0.115, gy, gz), (0.012, 0.42, 0.02), "iron", rot=(k * 60, 0, 0), bevel=0, lv=0)
    fan = r.moving("Generatorluefter", (x1 + 0.04, gy, gz), b, "Spin", X, 720, "working", "cooling fan on the generator shaft")
    Pen(fan).fan((x1 + 0.04, gy, gz), X, 0.16, 6, "hull_shade", "safety", 0.04, lv=1)
    pulley = r.moving("Riemenscheibe", (PULLEY_X, gy, gz), b, "Spin", X, 480, "working",
                      "generator pulley, driven by the V-belt from the crankshaft (1.45 times the crank speed)")
    q = Pen(pulley)
    q.tube((x0 - 0.06, gy, gz), (PULLEY_X + 0.04, gy, gz), 0.04, "chrome", 10, lv=0)
    q.lathe((PULLEY_X, gy, gz), X, groove_profile(0.04, 0.1, 0.075), "iron", 24, lv=1)
    for k in range(3):
        a = math.radians(k * 120)
        q.tube((PULLEY_X + 0.045, gy + 0.06 * math.sin(a), gz + 0.06 * math.cos(a)), (PULLEY_X + 0.05, gy + 0.06 * math.sin(a), gz + 0.06 * math.cos(a)),
               0.012, "safety", 6, chamfer=0, lv=0)
    belt(b)


def belt(b):
    """Two V-belts in the grooves: straight runs between the crank pulley and the generator pulley, arcs around both."""
    c1, r1 = Vector((SZ, SY)), 0.124
    c2, r2 = Vector((GEN[2], GEN[1])), 0.079
    d = c2 - c1
    L = d.length
    ang = math.atan2(d.y, d.x)
    beta = math.acos((r1 - r2) / L)
    f = side(b, (PULLEY_X, 0, 0))
    t = 0.017
    for off in (-0.022, 0.022):
        w0, w1 = off - 0.005, off + 0.005
        for sgn in (-1, 1):
            a = ang + sgn * beta
            n = Vector((math.cos(a), math.sin(a)))
            p1, p2 = c1 + n * r1, c2 + n * r2
            f.plate([tuple(p1), tuple(p2), tuple(p2 + n * t), tuple(p1 + n * t)], w0, w1, "hose", 0, lv=1)
        for c, rr, a0, a1 in ((c1, r1, ang + beta, ang + 2 * math.pi - beta), (c2, r2, ang - beta, ang + beta)):
            steps = 12
            outer = [(c.x + (rr + t) * math.cos(a0 + (a1 - a0) * k / steps), c.y + (rr + t) * math.sin(a0 + (a1 - a0) * k / steps)) for k in range(steps + 1)]
            inner = [(c.x + rr * math.cos(a0 + (a1 - a0) * k / steps), c.y + rr * math.sin(a0 + (a1 - a0) * k / steps)) for k in range(steps, -1, -1)]
            f.plate(outer + inner, w0, w1, "hose", 0, lv=1)


def gantry(r, b):
    p = Pen(b)
    top = 3.15
    for sx in (-1, 1):
        x = sx * 1.82
        p.box((x, (0.24 + top) / 2, -1.82), (0.14, top - 0.24, 0.14), "graphite", bevel=0.02, lv=2)
        p.box((x, 0.3, -1.82), (0.26, 0.12, 0.26), "graphite_dark", bevel=0.02, lv=1)
        for y in (0.62, 2.7):
            p.box((x, y, -1.82), (0.17, 0.12, 0.17), "safety", bevel=0.02, lv=1)
        p.tube((x - sx * 0.07, top - 0.45, -1.82), (x - sx * 0.42, top - 0.02, -1.82), 0.03, "graphite", 8, lv=0)
        p.box((x - sx * 0.01, 1.7, -1.745), (0.07, 1.2, 0.012), "glow_cyan", bevel=0, lv=0)
    p.box((0, top + 0.07, -1.82), (3.84, 0.14, 0.16), "safety", bevel=0.02, lv=2)
    p.box((0, top + 0.07, -1.735), (3.6, 0.06, 0.012), "graphite_dark", bevel=0, lv=0)
    for x in (-1.2, -0.4, 0.4, 1.2):
        p.box((x, top + 0.07, -1.73), (0.3, 0.035, 0.012), "hazard", bevel=0, lv=0)
    # floodlights under the beam, cable tray behind
    for x in (-0.9, 0.9):
        p.box((x, top - 0.08, -1.78), (0.36, 0.12, 0.16), "graphite", rot=(-25, 0, 0), bevel=0.02, lv=1)
        p.box((x, top - 0.115, -1.72), (0.3, 0.012, 0.11), "glow_warm", rot=(-25, 0, 0), bevel=0, lv=0)
        p.box((x, top - 0.005, -1.8), (0.06, 0.06, 0.06), "graphite", bevel=0, lv=0)
    for k, c in enumerate(("hose", "safety", "sky")):
        p.tube((-1.6, top + 0.154, -1.87 + k * 0.035), (1.6, top + 0.154, -1.87 + k * 0.035), 0.014, c, 6, chamfer=0, lv=0)
    for zz in (-1.7, -1.38):
        p.tube((1.84, 0.24, zz), (1.84, top, zz), 0.022, "safety", 8, lv=1)
    for k in range(10):
        y = 0.5 + k * 0.27
        p.tube((1.84, y, -1.7), (1.84, y, -1.38), 0.014, "graphite", 6, chamfer=0, lv=0)
    for y in (1.0, 2.2):
        p.tube((1.84, y, -1.7), (1.82, y, -1.75), 0.018, "graphite", 6, chamfer=0, lv=0)
    beacon(r, b, "Rundumleuchte", (-1.82, top + 0.14, -1.82))
    # aerial: yawing fork on the beam, nodding dish
    ax, az = 1.15, -1.82
    p.lathe((ax, top + 0.14, az), Y, [(0.1, 0), (0.1, 0.02), (0.06, 0.04), (0, 0.04)], "graphite", 14, lv=1)
    fork = r.moving("Antenne", (ax, top + 0.18, az), b, "Turn", Y, 70, "swing", "telemetry dish looks to and fro while the hub works")
    q = Pen(fork)
    q.tube((ax, top + 0.17, az), (ax, top + 0.21, az), 0.07, "hull_dark", 14, lv=1)
    for s in (-1, 1):
        q.box((ax + s * 0.12, top + 0.25, az), (0.025, 0.1, 0.06), "safety", bevel=0, lv=0)
    dish = r.moving("Antennenschuessel", (ax, top + 0.27, az), fork, "Turn", X, 14, "swing", "dish nods with its swing")
    q = Pen(dish, axis_frame(Vector((ax, top + 0.27, az)), Vector((0, 0.55, 0.84))))
    q.lathe((0, 0, 0), Z, [(0, -0.03), (0.04, -0.03), (0.1, 0.0), (0.12, 0.035), (0.11, 0.04), (0.08, 0.012), (0.03, -0.005), (0, -0.005)], "hull", 20, lv=1)
    q.ring((0, 0, 0), Z, 0.11, 0.125, 0.025, 0.04, "safety", 20, lv=0)
    q.tube((0, 0, -0.02), (0, 0, 0.09), 0.008, "chrome", 6, chamfer=0, lv=0)
    q.lathe((0, 0, 0.09), Z, [(0, 0), (0.02, 0.005), (0.02, 0.025), (0, 0.03)], "glow_cyan", 8, lv=0)
    q.tube((-0.11, 0, 0), (0.11, 0, 0), 0.012, "iron", 6, chamfer=0, lv=0)


# ------------------------------------------------------------------ front: manifold, board, radiator, desk
def manifold(r, b):
    hy, hz = HEADER
    p = Pen(b)
    # one pipe: suction header in front of the cylinders, down at the right end, forward, along the front, into the floor
    P.pipe(b, [(-1.12, 2.13, 0.14), (1.15, 2.13, 0.14), (1.15, hy, 0.14), (1.15, hy, hz), (-0.62, hy, hz), (-0.62, 0.24, hz)], 0.072, "aqua", bend=0.18)
    p.box((-0.62, 0.27, hz), (0.26, 0.06, 0.26), "graphite", bevel=0.01, lv=0)
    for x in (-0.45, 0.62):
        p.box((x, (0.24 + hy - 0.075) / 2, hz), (0.06, hy - 0.075 - 0.24, 0.1), "graphite", bevel=0.01, lv=1)
        p.box((x, 0.26, hz), (0.16, 0.04, 0.16), "graphite_dark", bevel=0.005, lv=0)
        p.ring((x, hy, hz), X, 0.072, 0.088, -0.025, 0.025, "safety", 14, lv=0)
    p.box((1.0, 0.5, hz), (0.12, 0.52, 0.12), "graphite", bevel=0.01, lv=1)
    p.box((1.0, hy - 0.06, hz), (0.2, 0.04, 0.2), "graphite", bevel=0, lv=0)
    # gate valves with hand wheels on top (Schieber0 on the header, Schieber1 on the riser from the engine)
    for i, (x, z) in enumerate(((-0.25, hz), (1.15, 0.6))):
        p.box((x, hy, z), (0.2, 0.22, 0.2), "safety_dark", bevel=0.03, lv=1)
        p.lathe((x, hy + 0.1, z), Y, [(0.07, 0), (0.07, 0.1), (0.05, 0.13), (0.05, 0.24), (0, 0.24)], "graphite", 12, lv=1)
        p.tube((x, hy + 0.34, z), (x, hy + 0.38, z), 0.018, "chrome", 6, chamfer=0, lv=0)
        w = r.moving(f"Schieber{i}", (x, hy + 0.36, z), b, "Turn", Y, 300 if i == 0 else -300, "working",
                     "gate valve wheel: turns open when the hub starts pumping, closed when it stops")
        wheel(Pen(w), (x, hy + 0.36, z), Y, 0.12, "red" if i == 0 else "safety", 5)
    # flow indicators: round housing with a recessed window, paddle wheel inside
    for i, x in enumerate((0.05, 0.75)):
        c = Vector((x, hy, hz))
        p.tube(c - Vector((0, 0, 0.04)), c + Vector((0, 0, 0.09)), 0.125, "hull", 22, lv=1)
        p.ring(c + Vector((0, 0, 0.09)), Z, 0.1, 0.14, 0.0, 0.08, "safety", 22, lv=0)
        p.ring(c + Vector((0, 0, 0.09)), Z, 0.096, 0.1, 0.0, 0.07, "glow_cyan", 22, lv=0)
        p.screws(c + Vector((0, 0, 0.17)), Z, 0.12, 6, 0.012)
        w = r.moving(f"Durchfluss{i}", tuple(c + Vector((0, 0, 0.13))), b, "Spin", Z, 260 if i == 0 else 340, "working",
                     "flow indicator: paddle wheel turns behind its window while water flows")
        paddles(Pen(w), c + Vector((0, 0, 0.13)), Z, 0.085)
    # main valve: body on the header, stem towards the front, Ventilrad0 (PumpRig)
    p.box((0.35, hy, hz), (0.26, 0.3, 0.26), "graphite", bevel=0.03, lv=1)
    p.box((0.35, hy, hz + 0.15), (0.2, 0.2, 0.05), "safety", bevel=0.01, lv=0)
    p.tube((0.35, hy, hz + 0.17), (0.35, hy, 1.34), 0.03, "chrome", 8, lv=0)
    vw = r.part("Ventilrad0", pivot=(0.35, hy, 1.38), parent=b)
    wheel(Pen(vw), (0.35, hy, 1.38), Z, 0.2, "safety", 4)
    # small gauge on the header (Manometer1)
    gc = (0.55, hy + 0.27, hz + 0.03)
    p.tube((0.55, hy + 0.07, hz), (0.55, hy + 0.2, hz), 0.016, "chrome", 6, chamfer=0, lv=0)
    dial(p, gc, 0.07, Z, rim="safety")
    m = r.moving("Manometer1", gc, b, "Turn", Z, -150, "working", "line pressure behind the main valve")
    needle(m, gc, 0.07, Z, 210)


def board(r, b):
    x0, x1, y0, y1, zb = BOARD
    p = Pen(b)
    f = Pen(b, bone_frame((0, 0, zb), X, Y, Z))
    for x in (x0 + 0.08, x1 - 0.08):
        p.box((x, (0.24 + y0) / 2 + 0.05, zb + 0.04), (0.1, y0 - 0.14, 0.1), "graphite", bevel=0.02, lv=2)
        p.box((x, 0.28, zb + 0.04), (0.22, 0.08, 0.22), "graphite_dark", bevel=0.01, lv=0)
    f.plate(cut_rect(x0, x1, y0, y1, 0.12, "cd"), 0.0, 0.08, "hull", 0.02, lv=2)
    f.plate(cut_rect(x0 - 0.03, x1 + 0.03, y1 - 0.02, y1 + 0.09, 0.05, "cd"), -0.02, 0.1, "safety", 0.015, lv=1)
    f.span((x0 + 0.1, x1 - 0.1), (y1 - 0.075, y1 - 0.045), (0.08, 0.095), "glow_cyan", 0, lv=0)
    f.span((x0, x1), (y0 - 0.03, y0 + 0.03), (-0.01, 0.09), "graphite", 0.01, lv=1)
    for i, x in enumerate((-0.2, 0.35, 0.9)):
        c = (x, 1.76, zb + 0.1)
        p.tube((x, 1.76, zb + 0.06), (x, 1.76, zb + 0.1), 0.255, "graphite", 24, lv=1)
        dial(p, c, 0.21, Z, body=False, lv=2)
        nd = r.part(f"Zeiger{i}", pivot=c, parent=b)
        needle(nd, c, 0.21, Z, 90)
        f.span((x - 0.16, x + 0.16), (1.43, 1.49), (0.08, 0.096), ("aqua", "safety", "leaf")[i], 0.004, lv=0)
        f.span((x - 0.1, x + 0.1), (1.445, 1.475), (0.095, 0.1), "graphite_dark", 0, lv=0)
    for u, v in ((x0 + 0.06, y0 + 0.08), (x1 - 0.06, y0 + 0.08), (x0 + 0.06, y1 - 0.14), (x1 - 0.06, y1 - 0.14)):
        f.screw((u, v, 0.08), Z, 0.016)


def cooler(r, b):
    """Radiator: core box, a shutter opening on +x with eight turning blades, grille in front, fan on top."""
    x0, x1, z0, z1 = COOLER
    xc = 1.81                                       # face of the core inside the shutter frame
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    oy0, oy1, oz0, oz1 = 0.5, 1.66, 0.53, 1.17     # shutter opening
    p = Pen(b)
    p.box(((x0 + xc) / 2, 1.05, cz), (xc - x0, 1.62, z1 - z0), "hull", bevel=0.04, lv=2)
    p.box((cx, 0.28, cz), (x1 - x0 + 0.02, 0.08, z1 - z0 + 0.04), "graphite", bevel=0.01, lv=1)
    p.box((cx, 1.89, cz), (x1 - x0 + 0.01, 0.06, z1 - z0 + 0.03), "safety", bevel=0.015, lv=2)
    # frame around the opening
    p.box(((xc + x1) / 2, (0.24 + oy0) / 2, cz), (x1 - xc, oy0 - 0.24, z1 - z0), "hull", bevel=0.02, lv=1)
    p.box(((xc + x1) / 2, (oy1 + 1.86) / 2, cz), (x1 - xc, 1.86 - oy1, z1 - z0), "hull", bevel=0.02, lv=1)
    for za, zb_ in ((z0, oz0), (oz1, z1)):
        p.box(((xc + x1) / 2, (oy0 + oy1) / 2, (za + zb_) / 2), (x1 - xc, oy1 - oy0, zb_ - za), "graphite", bevel=0.0, lv=1)
    p.box((xc - 0.002, (oy0 + oy1) / 2, cz), (0.01, oy1 - oy0, oz1 - oz0), "graphite_dark", bevel=0, lv=1)
    for k in range(9):
        z = oz0 + 0.04 + k * (oz1 - oz0 - 0.08) / 8
        p.box((xc + 0.004, (oy0 + oy1) / 2, z), (0.008, oy1 - oy0, 0.012), "iron", bevel=0, lv=0)
    p.box((x1 - 0.005, oy1 + 0.1, cz), (0.012, 0.05, oz1 - oz0), "glow_cyan", bevel=0, lv=0)
    for k in range(8):
        y = oy0 + 0.0725 + k * 0.145
        part = r.moving(f"Kuehlklappe{k}", (1.885, y, cz), b, "Turn", Z, -55, "power", "radiator shutters open when the station has power")
        q = Pen(part)
        q.box((1.885, y, cz), (0.016, 0.135, oz1 - oz0 - 0.02), "safety" if k % 2 == 0 else "hull_shade", bevel=0, lv=1)
        q.tube((1.885, y, oz0 - 0.01), (1.885, y, oz1 + 0.01), 0.01, "chrome", 6, chamfer=0, lv=0)
    # front grille and label strip
    fr = Pen(b, bone_frame((0, 0, z1), X, Y, Z))
    fr.louvre((x0 + 0.08, xc - 0.04), (0.45, 1.25), (-0.03, 0.01), 8)
    if r.lod == 2:
        fr.span((x0 + 0.08, xc - 0.04), (0.45, 1.25), (0.0, 0.01), "graphite_dark", 0, lv=2)
    fr.span((x0 + 0.1, xc - 0.06), (1.42, 1.5), (0.0, 0.015), "petrol", 0.005, lv=0)
    fr.span((x0 + 0.15, xc - 0.11), (1.45, 1.47), (0.01, 0.02), "glow_cyan", 0, lv=0)
    # fan on top: shroud, guard above, rotor
    c = (cx, 1.92, cz)
    p.ring(c, Y, 0.27, 0.31, 0.0, 0.12, "graphite", 28, lv=1)
    p.ring(c, Y, 0.29, 0.315, 0.1, 0.13, "safety", 28, lv=0)
    for rot in (0, 90):
        p.box((cx, 2.055, cz), (0.6, 0.012, 0.02), "iron", rot=(0, rot, 0), bevel=0, lv=0)
    p.ring((cx, 2.055, cz), Y, 0.14, 0.155, -0.006, 0.006, "iron", 20, lv=0)
    fan = r.moving("Ventilator0", (cx, 1.98, cz), b, "Spin", Y, -420, "power", "radiator fan")
    Pen(fan).fan((cx, 1.98, cz), Y, 0.25, 5, "hull_shade", "safety", 0.05, lv=1)
    # hoses to the engine
    p.hose([(x0, 1.5, 0.62), (1.02, 1.5, 0.62), (0.95, 1.86, 0.3), (0.95, 1.88, 0.18)], 0.035, "hose", 0.15, 8, lv=1)
    p.box((0.95, 1.88, 0.15), (0.1, 0.08, 0.06), "graphite", bevel=0.01, lv=0)
    p.hose([(x0, 0.45, 0.6), (1.0, 0.45, 0.6), (0.95, 0.45, 0.27)], 0.035, "hose", 0.12, 8, lv=1)
    p.box((0.95, 0.45, 0.245), (0.1, 0.1, 0.05), "graphite", bevel=0.01, lv=0)


def desk(r, b):
    x0, x1, z0, z1 = DESK
    cx = (x0 + x1) / 2
    w = x1 - x0
    s = side(b, (cx, 0, 0))
    body = [(z0, 0.24), (z1, 0.24), (z1, 0.36), (z1 + 0.04, 0.42), (z1 + 0.04, 0.88), (z1 - 0.3, 1.08), (z0, 1.12)]
    s.plate(body, -w / 2 + 0.04, w / 2 - 0.04, "hull", 0.025, lv=2)
    cheek = [(z0 - 0.02, 0.24), (z1 + 0.06, 0.24), (z1 + 0.06, 0.9), (z1 - 0.29, 1.13), (z0 - 0.02, 1.16)]
    for e in (-1, 1):
        s.plate(cheek, *sorted((e * (w / 2 - 0.045), e * w / 2)), "safety", 0.015, lv=1)
    front = Pen(b, bone_frame((0, 0, z1 + 0.04), X, Y, Z))
    front.panel((x0 + 0.08, x1 - 0.08), (0.68, 0.86), (-0.01, 0.012), "petrol", 0.05, bevel=0.006, lv=2)
    front.span((x0 + 0.2, x1 - 0.2), (0.76, 0.78), (0.0, 0.018), "glow_cyan", 0, lv=0)
    # slanted desk top: screen, buttons, two levers
    up = Vector((0, 0.2, -0.34)).normalized()
    n = Vector(X).cross(up)
    if n.y < 0:
        n = -n
    mid = Vector((cx, 0.98, z1 - 0.13))
    d = Pen(b, bone_frame(mid, X, up, n))
    d.span((-w / 2 + 0.06, w / 2 - 0.06), (-0.17, 0.17), (-0.01, 0.012), "graphite", 0.006, lv=1)
    d.span((-0.36, 0.02), (-0.12, 0.13), (0.008, 0.022), "screen", 0, lv=1)
    for k in range(6):
        h = (0.08, 0.15, 0.11, 0.2, 0.09, 0.13)[k]
        d.span((-0.33 + k * 0.055, -0.3 + k * 0.055), (-0.1, -0.1 + h), (0.02, 0.03), "glow_cyan" if k != 3 else "glow_amber", 0, lv=0)
    for k in range(8):
        d.box((0.1 + (k % 4) * 0.06, 0.08 - (k // 4) * 0.08, 0.02), (0.04, 0.05, 0.025), ("safety", "hull", "leaf", "hull", "red", "petrol", "hull", "hazard")[k], bevel=0.004, lv=0)
    for i, u in enumerate((0.38, 0.46)):
        pv = mid + Vector(X) * u - up * 0.08 + n * 0.012
        d.box((u, -0.08, 0.012), (0.05, 0.1, 0.012), "graphite_dark", bevel=0, lv=0)
        lever = r.moving(f"Schalthebel{i}", tuple(pv), b, "Turn", X, 28 if i == 0 else -22, "working",
                         "throttle levers on the desk: pushed over while the hub works")
        q = Pen(lever, bone_frame(pv, X, up, n))
        q.tube((0, 0, 0), (0, 0.0, 0.14), 0.01, "chrome", 6, chamfer=0, lv=0)
        q.lathe((0, 0, 0.14), Z, [(0, 0), (0.022, 0.005), (0.026, 0.03), (0.015, 0.05), (0, 0.052)], "red" if i == 0 else "hazard", 10, lv=0)
    # overhead screen on two posts with the radar sweep
    zs = z0 + 0.06
    for x in (x0 + 0.1, x1 - 0.1):
        Pen(b).box((x, 1.6, zs), (0.08, 1.0, 0.08), "graphite", bevel=0.01, lv=1)
    sc = Pen(b, bone_frame((0, 0, zs + 0.04), X, Y, Z))
    sc.plate(cut_rect(x0 + 0.04, x1 - 0.04, 1.52, 2.18, 0.08), -0.04, 0.03, "hull", 0.015, lv=2)
    sc.plate(cut_rect(x0 + 0.1, x1 - 0.1, 1.58, 2.12, 0.06), 0.02, 0.04, "screen", 0, lv=2)
    rx = x0 + 0.33
    rc = (rx, 1.85, zs + 0.09)
    sc.lathe((rx, 1.85, 0.04), Z, [(0.21, 0.0), (0.21, 0.004), (0.2, 0.004), (0.2, 0.0)], "glow_cyan", 28, lv=0)
    for rr in (0.07, 0.14):
        sc.lathe((rx, 1.85, 0.04), Z, [(rr + 0.005, 0.0), (rr + 0.005, 0.003), (rr - 0.005, 0.003), (rr - 0.005, 0.0)], "petrol", 24, lv=0)
    sc.span((rx - 0.2, rx + 0.2), (1.848, 1.852), (0.04, 0.043), "petrol", 0, lv=0)
    sc.span((rx - 0.002, rx + 0.002), (1.65, 2.05), (0.04, 0.043), "petrol", 0, lv=0)
    for k in range(5):
        h = (0.12, 0.22, 0.17, 0.28, 0.2)[k]
        sc.span((x0 + 0.62 + k * 0.07, x0 + 0.66 + k * 0.07), (1.66, 1.66 + h), (0.04, 0.046), "glow_amber" if k == 3 else "glow_cyan", 0, lv=0)
    sc.span((x0 + 0.62, x1 - 0.14), (2.02, 2.05), (0.04, 0.046), "glow_cyan", 0, lv=0)
    sweep = r.moving("Radarschirm", rc, b, "Spin", Z, -90, "power", "radar sweep on the desk screen")
    q = Pen(sweep, Matrix.Translation(rc))
    q.plate([(0.0, -0.008), (0.19, -0.004), (0.19, 0.004), (0.0, 0.008)], 0.0, 0.004, "glow_cyan", 0, lv=0)
    q.plate([(0.0, 0.0), (0.19, 0.004), (0.17, 0.06), (0.0, 0.012)], 0.0, 0.003, "petrol", 0, lv=0)
    q.lathe((0, 0, 0), Z, [(0.015, 0), (0.015, 0.006), (0, 0.008)], "glow_cyan", 8, lv=0)
    r.anchor("Bedienpult", (-1.2, 1.05, 1.68), b)
    P.level_marks(r, b, (-1.35, 0.5, 1.765), LEVELS)


def lamp_post(r, b):
    x, z = 1.65, 1.65
    p = Pen(b)
    p.box((x, 0.28, z), (0.24, 0.08, 0.24), "graphite", bevel=0.02, lv=1)
    p.tube((x, 0.3, z), (x, 2.85, z), 0.05, "graphite", 10, lv=2)
    for y in (0.9, 2.2):
        p.ring((x, y, z), Y, 0.05, 0.07, 0.0, 0.06, "safety", 12, lv=0)
    p.lathe((x, 2.85, z), Y, [(0.05, 0), (0.12, 0.04), (0.14, 0.06), (0.14, 0.08), (0, 0.08)], "graphite", 16, lv=1)
    p.box((x, 0.96, z + 0.07), (0.1, 0.06, 0.04), "graphite", bevel=0.005, lv=0)
    p.box((x, 0.56, z + 0.07), (0.1, 0.04, 0.04), "graphite", bevel=0.005, lv=0)
    ez = z + 0.155
    p.lathe((x, 0.5, ez), Y, [(0, 0), (0.06, 0.0), (0.065, 0.02), (0.065, 0.36), (0.05, 0.42), (0.02, 0.44), (0, 0.44)], "red", 16, lv=1)
    p.ring((x, 0.5, ez), Y, 0.064, 0.07, 0.25, 0.31, "hull", 16, lv=0)
    p.tube((x, 0.94, ez), (x, 0.99, ez), 0.018, "graphite", 8, chamfer=0, lv=0)
    p.box((x + 0.03, 1.0, ez), (0.09, 0.016, 0.025), "graphite", bevel=0, lv=0)
    p.hose([(x - 0.02, 0.97, ez + 0.01), (x - 0.06, 0.92, ez + 0.06), (x - 0.07, 0.7, ez + 0.07), (x - 0.06, 0.62, ez + 0.06)], 0.012, "hose", 0.05, 6, lv=0)
    p.lathe((x - 0.06, 0.62, ez + 0.06), (0, -1, 0), [(0.012, 0), (0.02, 0.01), (0.02, 0.05), (0, 0.06)], "graphite", 8, lv=0)
    lamp = r.part("Statuslampe", pivot=(x, 3.05, z), parent=b)
    Pen(lamp).lathe((x, 2.93, z), Y, [(0, 0), (0.13, 0.0), (0.135, 0.05), (0.13, 0.17), (0.08, 0.24), (0, 0.26)], "lamp", 18, lv=2)


def groove_profile(bore, rim, bottom):
    """Pulley with two V grooves (centres at +-0.022 along the axis) between rims of radius `rim`."""
    return [(bore, -0.05), (rim, -0.05), (rim, -0.042), (bottom, -0.026), (bottom, -0.018), (rim, -0.004), (rim, 0.004), (bottom, 0.018),
            (bottom, 0.026), (rim, 0.042), (rim, 0.05), (bore, 0.05)]


def build(r):
    b = r.part("Rumpf")
    plinth(r, b)
    engine(r, b)
    crankshaft(r, b)
    pistons(r, b)
    governor(r, b)
    vessel(r, b)
    for i, x in enumerate(VOLUTES):
        booster(r, b, i, x)
    generator(r, b)
    gantry(r, b)
    manifold(r, b)
    board(r, b)
    cooler(r, b)
    desk(r, b)
    lamp_post(r, b)
    colliders(r)


def colliders(r):
    vy, vz, vr = VESSEL
    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Maschine", (-0.4, 1.42, -0.2), (3.1, 2.36, 1.2))
    r.collider("Kessel", (0, 1.52, -1.42), (3.9, 2.56, 1.06))
    r.collider("Regler", (1.4, 1.15, -0.25), (0.5, 1.82, 0.5))
    r.collider("Tafel", (0.22, 1.22, 1.13), (2.05, 1.96, 0.57))
    r.collider("Leitung", (1.15, 0.92, 0.55), (0.3, 1.36, 0.7))
    r.collider("Pult", (-1.29, 1.27, 1.42), (1.18, 2.06, 0.72))
    r.collider("Kuehler", (1.61, 1.12, 0.85), (0.66, 1.76, 0.84))
    r.collider("Lampenmast", (1.65, 1.55, 1.65), (0.24, 2.6, 0.24))


def preview_rig(r, crank=70.0, effort=0.85, speed=1.0, fill=0.6):
    """Poses the parts PumpRig.cs drives (crank angle in degrees) on top of the current pose."""
    turns, slides = {"Schwungrad0": (X, crank)}, {}
    for i in range(4):
        th = math.radians(crank + 180 * (i % 2))
        side_ = CRANK * math.sin(th)
        rod = -math.degrees(math.asin(side_ / ROD))
        h = CRANK * math.cos(th) + math.sqrt(ROD * ROD - side_ * side_)
        slides[f"Kolben{i}"] = (0, h - ((CRANK if i % 2 == 0 else -CRANK) + ROD), 0)
        turns[f"Pleuel{i}"] = (X, rod)
    swing = 6 + 40 * min(1.0, effort * speed / 2.5 + effort * 0.45)
    turns.update({"Regler": (Y, 40.0), "Reglerarm0": (Z, -swing), "Reglerarm1": (Z, swing), "Ventilrad0": (Z, 300.0)})
    for i, v in enumerate((effort * 0.82, fill, min(1.0, speed / 2.5) * effort)):
        turns[f"Zeiger{i}"] = (Z, 120 - 240 * v)
    pose_extra(r, turns, slides)
