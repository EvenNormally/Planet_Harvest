"""g09 Saugturm (Building_SuctionTower): the big pump for deep water on a 6 x 6 m grid cell, new design on the building kit.

Unity space, metres, +z = operating side, -z = water side. Footprint, plinth with the ring shaft, height limit (10.5 m), anchors
(Bedienpult, Port_Out, Saugpunkt), level marks and every part that PumpRig.cs moves are the contract; the shapes are new.

CONCEPT
  Silhouette   a tapered pipe derrick (four round legs, node sleeves, crossed bars) in a ring shaft, a slewing crane head with
               an A-frame, a goose neck and a four stage suction string on top; in front of it an open engine shed instead of a
               closed house: flywheel, crankshaft, rods and crossheads run at eye level under a portal with three large dials;
               a tall day tank with a full height sight window; booster turbine and radiator with two fans in the back corners.
  Water way    suction head -> string -> goose neck -> riser in the derrick -> low line -> booster turbine -> tank, and low line
               -> suction header -> four cylinders -> discharge header -> air vessel -> check valve -> flow eye -> tank -> outlet.
  Materials    bare and dark steel (graphite, hull_dark, iron), painted sheet only as panels, orange for what one holds, turns
               or must not touch, cyan for water and instruments, yellow stripes at the open shaft.

  Animations and what drives them
    PumpRig    crank angle: Schwungrad0 (flywheel with crankshaft), Kolben0..3 (crossheads), Pleuel0..3 (rods); effort: Turbine0,
               Kuehlluefter0/1, Regler + Reglerarm0/1, Warnleuchte, Ventilrad0/1, Zeiger0 pressure, Zeiger2 speed; fill: Zeiger1,
               Fuellstand; water line: Saugrohr0..2 and Saugkopf; intake: Ausleger
    working    Aufzug, Seiltrommel, Seilrolle0/1, Fuehrungsrolle0..3, Durchflussrad, Schauglas, Rueckschlagklappe, Abgasklappe,
               Auslassrad, Auslassklappe, Kuehlklappe0..3, Fahrhebel
    swing      Kipphebel0..3 (valve rockers)       fill    Pegelschwimmer
    power      Schirm                              door    Tuer         always  Windmesser, Dachluefter

The outermost stage of the suction string is fixed to the jib: PumpRig slides Saugrohr0 down by 2.1 m like the others, so without
a fixed guide tube its upper end would hang free in the air below the jib.
"""
import math

from mathutils import Matrix, Vector

import g09_bauteile as T
import g_hilfe_pumpe as H
from g09_bauteile import GAP, SINK, G, K, Pen, X, Y, Z, beam, joint, pipe, shell, sleeve, solid, strut

NAME = "Building_SuctionTower"
DESCRIPTION = ("Saugturm 6 x 6 m: konischer Rohrgitterturm im Ringschacht mit Drehkran, Schwanenhals und vierstufigem Saugrohr samt "
               "drehendem Saugkorb, Aufzug, Leiter und Wartungsbuehne; offener Maschinenstand mit Schwungrad, Kurbelwelle, vier "
               "Zylindern und grossen Anzeigen am Portal, Windkessel, Tagestank mit Sichtfenster ueber die ganze Hoehe, "
               "Vorpumpenturbine, Kuehler mit zwei Lueftern, Pult, Ventilstrecke und Auslass.")
SIZE = 6.0
FOOTPRINT = (6.0, 6.0)
HEIGHT = 10.5
LEVELS = 2
PARTS = ("Schwungrad0", "Kolben0", "Kolben1", "Kolben2", "Kolben3", "Pleuel0", "Pleuel1", "Pleuel2", "Pleuel3", "Turbine0", "Kuehlluefter0",
         "Kuehlluefter1", "Ventilrad0", "Ventilrad1", "Zeiger0", "Zeiger1", "Zeiger2", "Fuellstand", "Ausleger", "Saugrohr0", "Saugrohr1",
         "Saugrohr2", "Saugkopf", "Warnleuchte", "Regler", "Reglerarm0", "Reglerarm1")
ANCHORS = ("Saugpunkt",)
RIG = {"crank": 0.18, "rod": 0.7, "telescope": 2.1}
AO_REACH = 0.4
BUDGET = (65000, 22750, 5200)

BASE = 0.24                                 # top of the plinth
TA = (0.0, -1.4)                            # tower axis x, z
SHAFT = (0.92, 1.68)                        # ring shaft radii
BRIDGE = 50                                 # closed sector of the shaft behind the tower (degrees each side of +z)
LEG = (0.56, 0.36)                          # half width of the derrick at its foot and at the crown
CROWN = 8.76                                # y of the upper ends of the legs
BAYS = (0.24, 1.66, 3.02, 4.32, 5.56, 6.72, 7.78, 8.76)
JIB = 9.35                                  # jib pivot height
TIP = 1.3                                   # suction string distance from the tower axis (anchor Saugpunkt)
PIPE_TOP = 8.95                             # pivot of the sliding pipes
HEAD = 6.31                                 # pivot of the suction head at rest
STRING = ((0.246, 0.222), (0.206, 0.182), (0.166, 0.142))       # outer and inner radius of Saugrohr0..2
LINE = (0.5, 0.2)                           # y, z of the low suction line
GALLERY = 7.2                               # floor of the service gallery (= floor of the lift at its top)

SY, SZ = 1.32, 1.3                          # crankshaft
XS = (-1.16, -0.66, -0.16, 0.34)            # cylinders
PLANES = (-1.41, -0.91, -0.41, 0.09, 0.59)  # bearings and columns between them
BED = SY - 0.30                             # top of the bed
CYL0, CYL1 = SY + 1.15, SY + 1.62           # cylinders
FLY = (-1.68, 0.76, 0.15)                   # flywheel x, radius, width
CABIN = (-2.85, -1.96, 0.42, 2.28, 3.34)    # x0, x1, z0, z1, top
SHED = (-1.88, 0.58, 0.50, 2.20)            # portal posts x0, x1, z0, z1
BEAM = 3.24                                 # lower edge of the portal beams
VESSEL = (1.0, 0.64, 0.25)                  # air vessel x, z, radius
TANK = (1.95, 1.5, 0.8)                     # x, z, radius
TURB = (2.36, -1.5)
RAD_X, RAD_Z, RAD_TOP = (-2.83, -1.97), (-2.45, -0.55), 1.42
ARC = 0.262                                 # sweep radius of a crank throw

CLEAR = (
    ("operator in front of the console", (0.5, 0.3, 2.86), (1.4, 2.0, 3.1), ()),
    ("ring shaft left", (-1.55, 0.0, -1.5), (-1.05, 0.9, -1.3), ()),
    ("ring shaft right", (1.05, 0.0, -1.5), (1.55, 0.9, -1.3), ()),
)
UNCOVERED_OK = ()

VIEWS = (
    ("vorne", (10.5, 7.0, 13.5), (0.0, 4.7, 0.0), 40, (1.0, 0, 3.4, 190)),
    ("hinten", (-9.0, 7.0, -12.0), (0.0, 4.4, -0.8), 42, (-2.5, 0, -3.5, 30)),
    ("links", (-16.0, 6.5, 4.0), (0.0, 4.7, -0.4), 40, (-3.4, 0, 1.6, 270)),
    ("rechts", (16.0, 6.0, -3.0), (0.0, 4.7, -0.2), 40, (3.5, 0, 0.4, 90)),
    ("oben", (5.0, 18.0, 8.0), (0.0, 3.0, 0.0), 40, None),
    ("nah_maschine", (-1.0, 2.0, 6.0), (-0.7, 2.1, 1.2), 46, None),
    ("nah_tank", (3.2, 2.4, 6.2), (1.4, 1.9, 1.8), 46, (0.95, 0, 3.15, 180)),
    ("nah_ausleger", (3.4, 10.8, 1.4), (0.0, 9.1, -1.8), 44, None),
    ("nah_fuss", (4.6, 3.2, -4.6), (0.9, 1.0, -0.9), 46, None),
    ("spieler", (-3.0, 1.75, 8.5), (0.0, 2.4, 0.0), 52, None),
)
WORK_VIEWS = (
    ("vorne", (10.5, 7.0, 13.5), (0.0, 4.7, 0.0), 40, None),
    ("hinten", (-9.0, 7.0, -12.0), (0.0, 4.4, -0.8), 42, None),
    ("nah_maschine", (-1.0, 2.0, 6.0), (-0.7, 2.1, 1.2), 46, None),
    ("nah_kurbel", (-2.4, 2.3, 3.6), (-0.9, 1.6, 1.3), 46, None),
)
WORK = {"power": 1, "working": 1, "swing": 0.7, "fill": 0.6, "door": 1}
WORK_SECONDS = 0.6

H.register(NAME, RIG, water=[(-40.0, 40.0, -40.0, -3.0, 0.0)],
           pose=lambda r: H.rig_pose(r, RIG, crank=70.0, fill=0.6, telescope=1.0, yaw=-35.0))


# ------------------------------------------------------------------ what the game moves by code, for the audit
def _crank(deg):
    def pose(r):
        r.pose({}), r.slide({})
        T.pose_rig(r, *T.crank_pose(RIG, len(XS), deg))
        T.pose_rig(r, {f"Kipphebel{i}": (X, (9 if i % 2 == 0 else -9) * math.sin(math.radians(deg))) for i in range(len(XS))})
    return T.named(f"Kurbel {deg}", pose)


def _string(yaw, out):
    def pose(r):
        r.pose({}), r.slide({})
        T.pose_rig(r, {"Ausleger": (Y, yaw), "Saugkopf": (Y, yaw * 1.7)}, {f"Saugrohr{i}": (0, -RIG["telescope"] * out, 0) for i in range(3)})
    return T.named(f"Ausleger {yaw} Saugrohr {out:.0%}", pose)


def _balls(spin, swing):
    def pose(r):
        r.pose({}), r.slide({})
        T.pose_rig(r, {"Regler": (Y, spin), "Reglerarm0": (Z, -swing), "Reglerarm1": (Z, swing)})
    return T.named(f"Regler {spin}/{swing}", pose)


AUDIT_MOVES = (
    ("Schwungrad0", "spin", X, 0, 360), ("Turbine0", "spin", Y, 0, 360), ("Kuehlluefter0", "spin", Y, 0, 360), ("Kuehlluefter1", "spin", Y, 0, 360),
    ("Warnleuchte", "spin", Y, 0, 360), ("Saugkopf", "spin", Y, 0, 360), ("Regler", "spin", Y, 0, 360),
    ("Ventilrad0", "turn", Z, 0, 300), ("Ventilrad1", "turn", Z, -300, 0),
    ("Zeiger0", "turn", Z, -124, 124), ("Zeiger1", "turn", Z, -124, 124), ("Zeiger2", "turn", Z, -124, 124),
    ("Reglerarm0", "turn", Z, -46, 0), ("Reglerarm1", "turn", Z, 0, 46), ("Fuellstand", "stretch", Y, 0.02, 1.0),
    ("Ausleger", "turn", Y, -115, 115), ("Saugrohr0", "slide", Y, -2.1, 0), ("Saugrohr1", "slide", Y, -2.1, 0), ("Saugrohr2", "slide", Y, -2.1, 0),
)
AUDIT_GROUPS = (
    {"name": "Kurbeltrieb", "parts": ("Schwungrad0",) + tuple(f"Kolben{i}" for i in range(4)) + tuple(f"Kipphebel{i}" for i in range(4)),
     "poses": tuple(_crank(d) for d in range(15, 360, 15))},
    {"name": "Saugstrang", "parts": ("Ausleger",), "poses": tuple(_string(y, o) for y in (-115, -80, -40, 0, 40, 80, 115) for o in (0.35, 0.7, 1.0))},
    {"name": "Regler", "parts": ("Regler",), "poses": tuple(_balls(s, w) for s in range(0, 180, 45) for w in (6, 26, 46))},
    {"name": "Betrieb", "poses": (dict(signals=WORK, seconds=0.35), dict(signals=dict(WORK, swing=-1, fill=1), seconds=1.1))},
)
_PINS = "the crank pin sits in the big end of the rod; the sweep turns the shaft alone, the group Kurbeltrieb checks the linkage at 23 angles"
AUDIT_ALLOW = tuple(("motion", "Schwungrad0", f"Pleuel{i}", None, 0, _PINS) for i in range(4))


def at(r_, deg):
    return T.polar(TA, r_, deg)


def leg_half(y):
    return LEG[0] + (LEG[1] - LEG[0]) * (y - BASE) / (CROWN - BASE)


# ------------------------------------------------------------------ plinth: one C shaped slab around the ring shaft
def _slab(inset, step):
    """Outline of the plinth: cut square, open ring shaft (breaks through the rear edge), bridge and tower foundation."""
    ox, oz = TA
    h, ri, ro = 2.95 - inset, SHAFT[0] - inset, SHAFT[1] + inset
    rear = math.degrees(math.asin((-h - oz) / ro))                       # where the shaft meets the rear edge (right side)
    cut = 0.25
    pts = [(at(ro, rear)[0], -h), (h - cut, -h), (h, -h + cut), (h, h - cut), (h - cut, h), (-h + cut, h), (-h, h - cut), (-h, -h + cut), (-h + cut, -h),
           (-at(ro, rear)[0], -h)]
    a_out, a_in = 90 + BRIDGE - math.degrees(inset / ro), 90 + BRIDGE - math.degrees(inset / ri)
    n = max(3, round((180 - rear - a_out) / step))
    pts += [at(ro, 180 - rear + (a_out - 180 + rear) * k / n) for k in range(1, n + 1)]
    m = max(6, round((360 - 2 * (a_in - 90)) / step))
    pts += [at(ri, a_in + (540 - 2 * a_in) * k / m) for k in range(m + 1)]
    pts += [at(ro, 180 - a_out + (rear - 180 + a_out) * k / n) for k in range(n)]
    return pts


def plinth(r, b):
    plan, pen = H.plan_pen(b), Pen(b)
    step = (7.5, 15, 24)[r.lod]
    plan.plate(_slab(0.0, step), 0.0, 0.19, "graphite", 0.0, lv=2)
    plan.plate(_slab(0.05, step), 0.16, BASE, "deck", 0.0, lv=2)
    ox, oz = TA
    # kerb of the open shaft with warning blocks
    for a0, a1 in ((-60, 90 - BRIDGE - 3), (90 + BRIDGE + 3, 240)):
        n = 10
        arc = [a0 + (a1 - a0) * k / n for k in range(n + 1)]
        plan.plate([at(SHAFT[1] + 0.07, a) for a in arc] + [at(SHAFT[1] + 0.20, a) for a in reversed(arc)], BASE - SINK, BASE + 0.035, "graphite_dark", 0, lv=1)
        for k in range(12):
            t0 = a0 + 1.5 + (a1 - a0 - 3) * k / 12
            t1 = t0 + (a1 - a0 - 3) / 24
            plan.plate([at(SHAFT[1] + 0.085, t0), at(SHAFT[1] + 0.185, t0 + 1.6), at(SHAFT[1] + 0.185, t1 + 1.6), at(SHAFT[1] + 0.085, t1)], BASE, BASE + 0.045,
                       "hazard", 0, lv=0)
    # floor plates of the aisles with seams, drain grate
    for u0, u1, v0, v1 in ((0.52, 1.24, 1.86, 2.84), (-0.12, 0.46, 2.66, 2.84), (1.5, 2.1, 2.5, 2.84), (-2.72, -1.92, 2.42, 2.84),
                           (-2.72, -2.0, -0.45, 0.32), (1.72, 2.78, -0.36, 0.0), (1.72, 2.78, 0.4, 0.62)):
        pen.box(((u0 + u1) / 2, BASE - 0.004, (v0 + v1) / 2), (u1 - u0, 0.024, v1 - v0), "floor_dark", bevel=0.004, lv=0)
    pen.box((0.3, BASE, 0.0), (0.5, 0.02, 0.2), "graphite_dark", bevel=0, lv=0)
    for k in range(6):
        pen.box((0.1 + k * 0.08, BASE + 0.006, 0.0), (0.03, 0.024, 0.17), "iron", bevel=0, lv=0)
    for sx in (-1, 1):
        solid(pen, (sx * 2.68, BASE - SINK, 2.68), Y, [(0.06, 0), (0.06, SINK + 0.02), (0.035, SINK + 0.045)], "iron", 6, lv=0)
    T.stripes(T.wall(b, (0, 0, 2.95), Z), (-2.6, 2.6), (0.04, 0.15), 0.0, 20, lv=1)
    # guard rails of the shaft (the rear stays open: there the string goes into the water)
    for a0, a1 in ((-50, 90 - BRIDGE - 8), (90 + BRIDGE + 8, 232)):
        n = (7, 4, 4)[r.lod]
        pts = [at(SHAFT[1] + 0.135, a0 + (a1 - a0) * k / n) for k in range(n + 1)]
        T.railing(pen, [(x, BASE + 0.035, z) for x, z in pts], 0.95, posts=0.85)


# ------------------------------------------------------------------ derrick, riser, ladder, lift, gallery
def derrick(r, b):
    pen = Pen(b)
    ox, oz = TA

    def node(k, y):
        sx, sz = ((-1, -1), (1, -1), (1, 1), (-1, 1))[k % 4]
        return Vector((ox + sx * leg_half(y), y, oz + sz * leg_half(y)))
    for k in range(4):
        a, c = node(k, BASE - 0.03), node(k, CROWN)
        pen.tube(tuple(a), tuple(c), 0.058, "hull_dark", 12, chamfer=0, lv=2)
        d = (c - a).normalized()
        out = Vector((a.x - ox, 0, a.z - oz)).normalized()
        solid(pen, tuple(node(k, BASE) - Vector((0, SINK, 0))), Y, [(0.128, 0), (0.128, SINK + 0.025), (0.078, SINK + 0.025), (0.072, SINK + 0.10)], "graphite", 12, lv=1)
        pen.screws(tuple(node(k, BASE) + Vector((0, 0.025, 0))), Y, 0.1, 6, 0.012)
        for i, y in enumerate(BAYS[1:-1]):
            q = node(k, y)
            solid(pen, tuple(q - d * 0.085), tuple(d), [(0.066, 0), (0.08, 0.014), (0.08, 0.156), (0.066, 0.17)], "safety" if i % 2 == 0 else "graphite", 8, lv=1)
            if i % 2 == 0:
                pen.screw(tuple(q + out * 0.076), tuple(out), 0.016)
    for i, (y0, y1) in enumerate(zip(BAYS, BAYS[1:])):
        for k in range(4):
            if y1 < CROWN:
                strut(pen, node(k, y1), node(k + 1, y1), 0.034, "graphite", lv=2, n=8)
            front = k == 2
            if front and i == 0:
                continue                                    # the low line leaves through the first bay on +z
            low, top = y0 + 0.07, y1 - 0.05
            strut(pen, node(k, low), node(k + 1, top), 0.024, "graphite", lv=2 if (i + k) % 2 == 0 else 1)
            strut(pen, node(k + 1, low), node(k, top), 0.016, "graphite", lv=1 if (i + k) % 2 == 0 else 2)
    # riser with flanges, held by three arms on every second level
    pen.tube((ox, LINE[0] + 0.335, oz), (ox, 9.03, oz), 0.135, "aqua", 16, chamfer=0, lv=2)
    for i, y in enumerate(BAYS[1:-1]):
        joint(pen, (ox, y + 0.22, oz), Y, 0.135, lv=1, bolts=6, wide=1.4)
        for k in range(4 if i % 2 == 0 else 0):
            mid = (node(k, y) + node(k + 1, y)) / 2
            strut(pen, (ox, y, oz), mid, 0.02, "graphite", lv=0)
    for y in (2.35, 5.0, 7.3):
        shell(pen, (ox, y, oz), Y, [(0.125, 0), (0.15, 0), (0.15, 0.07), (0.125, 0.07)], "glow_water", 16, lv=0)
    # low line: riser foot -> aisle -> booster turbine
    pipe(pen, [(ox, LINE[0] + 0.325, oz), (ox, LINE[0], oz), (ox, LINE[0], LINE[1]), (TURB[0], LINE[0], LINE[1]), (TURB[0], LINE[0], TURB[1] + 0.25)], 0.13, "aqua", 0.24)
    joint(pen, (ox, LINE[0] + 0.33, oz), Y, 0.13, bolts=6, wide=1.45, lv=2)
    for x in (0.62, 1.5):
        joint(pen, (x, LINE[0], LINE[1]), X, 0.13, bolts=6, wide=1.45)
        T.support(pen, (x + 0.2, BASE, LINE[1]), (x + 0.2, LINE[0], LINE[1]), X, 0.13, lv=1)
    joint(pen, (ox, LINE[0], -0.35), Z, 0.13, bolts=6, wide=1.45)
    T.support(pen, (ox, BASE, -0.62), (ox, LINE[0], -0.62), Z, 0.13, lv=1)
    # ladder on the front face, climbs through the gallery
    lx, lz = -0.36, -0.74
    T.ladder(pen, (lx, BASE, lz), GALLERY + 1.0 - BASE, 0.32, hoops=[2.3 + 0.8 * k for k in range(6)])
    for y in BAYS[1:6]:
        beam(pen, (lx, y, oz + leg_half(y)), (lx, y, lz - 0.006), 0.05, 0.04, "graphite", lv=0)
        pen.box((lx, y, lz), (0.35, 0.036, 0.022), "graphite", bevel=0, lv=0)
    # lift: two upright guide rails with brackets, head block with sheave, buffer
    fx, fz = 0.22, -0.74
    for s in (-1, 1):
        pen.box((fx + s * 0.27, (0.62 + 8.3) / 2, fz), (0.036, 8.3 - 0.62, 0.05), "chrome", bevel=0, lv=1)
    for y in BAYS[1:-1]:
        for s in (-1, 1):
            beam(pen, (fx + s * 0.27, y + 0.05, fz), (fx + s * (0.27 - 0.27 * 0.35), y + 0.05, oz + leg_half(y)), 0.03, 0.05, "graphite", lv=0)
        pen.box((fx, y + 0.05, oz + leg_half(y) - 0.01), (0.45, 0.045, 0.06), "graphite", bevel=0, lv=0)
    pen.box((fx, 8.28, fz - 0.02), (0.64, 0.14, 0.12), "graphite", bevel=0.012, lv=1)
    beam(pen, (fx, 8.3, fz - 0.02), (fx, 8.3, oz + leg_half(8.3) - 0.02), 0.09, 0.08, "graphite", lv=1)
    pen.box((fx, 0.66, fz - 0.01), (0.66, 0.07, 0.09), "graphite", bevel=0.01, lv=1)
    for s in (-1, 1):
        pen.box((fx + s * 0.27, 0.443, fz - 0.005), (0.06, 0.434, 0.06), "graphite", bevel=0, lv=1)
    lift = r.moving("Aufzug", (fx, 0.8, fz + 0.26), b, "Slide", Y, GALLERY - 0.8, "working", "service lift climbs to the gallery while the pump works")
    q = Pen(lift)
    z0, z1 = fz + 0.06, fz + 0.47
    q.box((fx, 0.8, (z0 + z1) / 2), (0.48, 0.04, z1 - z0), "graphite", bevel=0.008, lv=1)
    q.box((fx, 1.58, (z0 + z1) / 2), (0.47, 0.03, z1 - z0 - 0.008), "safety", bevel=0, lv=1)
    for sx in (-1, 1):
        for zz in (z0 + 0.025, z1 - 0.025):
            q.box((fx + sx * 0.215, 1.19, zz), (0.03, 0.78, 0.03), "safety", bevel=0, lv=1)
        q.box((fx + sx * 0.215, 1.2, (z0 + z1) / 2), (0.018, 0.03, z1 - z0 - 0.06), "hull_dark", bevel=0, lv=0)
        for y in (0.9, 1.5):                                # guide shoes: a fork that runs clear around the rail
            q.box((fx + sx * 0.232, y, fz + 0.044), (0.016, 0.08, 0.05), "iron", bevel=0, lv=0)
    q.box((fx, 1.2, z1 - 0.02), (0.44, 0.03, 0.018), "hull_dark", bevel=0, lv=0)
    q.box((fx - 0.08, 0.93, (z0 + z1) / 2), (0.2, 0.24, 0.24), "hull_shade", bevel=0.012, lv=1)          # tool case and grease can
    q.box((fx - 0.08, 0.93, (z0 + z1) / 2), (0.21, 0.03, 0.25), "safety", bevel=0, lv=0)
    solid(q, (fx + 0.11, 0.81, (z0 + z1) / 2), Y, [(0.055, 0), (0.055, 0.17), (0.025, 0.2)], "hazard", 10, lv=0)
    q.box((fx, 1.60, (z0 + z1) / 2), (0.08, 0.03, 0.08), "glow_amber", bevel=0, lv=0)
    # gallery beside the lift: floor with a hatch for the ladder, brackets, rails
    x0, x1, g0, g1 = -0.98, -0.10, -0.48, 0.12
    y = GALLERY
    H.plan_pen(b).plate([(x0, g0), (lx - 0.24, g0), (lx - 0.24, -0.34), (x1, -0.34), (x1, g1), (x0, g1)], y - 0.04, y, "deck", 0, lv=1)
    pen.box(((x0 + x1) / 2, y - 0.045, g1 - 0.03), (x1 - x0 + 0.02, 0.07, 0.05), "graphite", bevel=0.008, lv=1)
    pen.box((x0 + 0.03, y - 0.05, (g0 + g1) / 2 - 0.01), (0.05, 0.075, g1 - g0 - 0.06), "graphite", bevel=0, lv=1)
    for xx in (x0 + 0.1, x1 - 0.06):
        inner = max(-leg_half(y - 0.05), min(leg_half(y - 0.05), xx))
        beam(pen, (inner, y - 0.075, oz + leg_half(y)), (xx, y - 0.055, g1 - 0.03), 0.045, 0.06, "graphite", lv=1)
        strut(pen, (inner, y - 0.62, oz + leg_half(y - 0.6)), (xx, y - 0.06, g1 - 0.06), 0.02, "graphite", lv=1)
    T.railing(pen, [(x0 + 0.03, y, g0 + 0.02), (x0 + 0.03, y, g1 - 0.03), (x1 - 0.03, y, g1 - 0.03)], 0.95, posts=0.6)
    # crown: flared platform, slewing ring, aircraft lights
    solid(pen, (ox, CROWN - 0.10, oz), Y, [(0.50, 0), (0.72, 0.12), (0.72, 0.235), (0.70, 0.25)], "graphite", 8, lv=2)
    solid(pen, (ox, CROWN + 0.09, oz), Y, [(0.735, 0), (0.735, 0.035)], "safety", 8, lv=0)
    solid(pen, (ox, CROWN + 0.13, oz), Y, [(0.55, 0), (0.55, 0.10), (0.51, 0.125), (0.51, 0.145)], "hull_dark", 36, lv=1)
    pen.screws((ox, CROWN + 0.15, oz), Y, 0.60, 16, 0.014, phase=math.pi / 16)
    for k in range(4):
        x, z = at(0.605, 45 + 90 * k)
        solid(pen, (x, CROWN + 0.12, z), Y, [(0.034, 0), (0.034, 0.05), (0.026, 0.055), (0.026, 0.11), (0.012, 0.125)], "glow_amber", 8, lv=0)


def _rope(x, drum, sheave, lug):
    """Path (z, y in the plane x) that leaves the drum on its upper side, bends over the sheave and runs down to the lug."""
    D, S, L = (Vector(p) for p in (drum, sheave, lug))

    def up(d):
        n = Vector((-d.y, d.x)).normalized()
        return n if n.y > 0 else -n
    n0, n1 = up(D - S), up(L - S)
    a0, a1 = math.atan2(n0.y, n0.x), math.atan2(n1.y, n1.x)
    pts = [D + n0 * 0.102] + [S + Vector((math.cos(a), math.sin(a))) * 0.082 for a in [a0 + (a1 - a0) * k / 4 for k in range(5)]] + [L]
    return [(x, p.y, p.x) for p in pts]


# ------------------------------------------------------------------ slewing jib with goose neck and suction string
def jib(r, b):
    ox, oz = TA
    j = r.part("Ausleger", pivot=(ox, JIB, oz), parent=b)
    q = Pen(j)
    tz = oz - TIP
    y0 = CROWN + 0.285                                       # 1 cm above the slewing ring
    solid(q, (ox, y0, oz), Y, [(0.56, 0), (0.56, 0.05), (0.50, 0.09), (0.50, 0.13), (0.30, 0.17)], "graphite", 32, lv=2)
    shell(q, (ox, y0 + 0.012, oz), Y, [(0.54, 0), (0.572, 0), (0.572, 0.026), (0.54, 0.026)], "safety", 32, lv=1)
    # two girders carry the guide tube at the tip and the counterweight at the back
    gy = y0 + 0.17
    for s in (-1, 1):
        x = ox + s * 0.27
        q.box((x, gy, oz - 0.33), (0.07, 0.15, 2.0), "safety", bevel=0.012, lv=2)
        q.box((x, gy, oz - 0.33), (0.082, 0.05, 1.9), "graphite", bevel=0, lv=0)
        for k in range(5):
            q.screw((x + s * 0.041, gy, oz - 1.15 + k * 0.42), (s, 0, 0), 0.014)
    for zz in (oz - 0.56, oz - 0.93):
        q.box((ox, gy - 0.02, zz), (0.5, 0.06, 0.07), "graphite", bevel=0, lv=1)
    # A-frame with the head axle; the goose neck runs between its legs
    top = 9.95
    for s in (-1, 1):
        x = ox + s * 0.27
        beam(q, (x, gy + 0.02, oz - 0.34), (x + s * 0.004, top, oz - 0.012), 0.05, 0.06, "hull_dark", lv=2)
        beam(q, (x, gy + 0.02, oz + 0.42), (x - s * 0.004, top, oz + 0.012), 0.044, 0.06, "hull_dark", lv=2)
        solid(q, (x - s * 0.035, top, oz), (s, 0, 0), [(0.05, 0), (0.05, 0.075)], "graphite", 12, lv=1)
    q.tube((ox - 0.26, top, oz), (ox + 0.26, top, oz), 0.022, "chrome", 8, chamfer=0, lv=1)
    pipe(q, [(ox, y0 + 0.08, oz), (ox, 9.72, oz), (ox, 9.72, tz), (ox, 9.32, tz)], 0.115, "aqua", 0.3)
    joint(q, (ox, y0 + 0.27, oz), Y, 0.115, bolts=6)
    joint(q, (ox, 9.72, oz - 0.46), Z, 0.115, bolts=6)
    q.box((ox, 9.60, oz - 0.93), (0.05, 0.34, 0.05), "graphite", bevel=0, lv=0)
    sleeve(q, (ox, 9.72, oz - 0.93), Z, 0.115, 0.06, "graphite", lv=0)
    # guide tube (fixed outer stage of the suction string): head, long tube, lower collar
    solid(q, (ox, 9.24, tz), Y, [(0.32, 0), (0.32, 0.07), (0.26, 0.10), (0.16, 0.17)], "graphite", 24, lv=1)
    q.screws((ox, 9.31, tz), Y, 0.29, 10, 0.013)
    shell(q, (ox, 0, tz), Y, [(0.262, 6.68), (0.29, 6.68), (0.29, 9.28), (0.262, 9.28)], "hull_dark", 24, lv=2)
    shell(q, (ox, 0, tz), Y, [(0.27, 6.672), (0.315, 6.672), (0.315, 6.78), (0.27, 6.78)], "safety", 24, lv=1)
    shell(q, (ox, 0, tz), Y, [(0.27, gy - 0.05), (0.335, gy - 0.05), (0.335, gy + 0.05), (0.27, gy + 0.05)], "graphite", 24, lv=1)
    for y in (7.42, 8.16):
        shell(q, (ox, 0, tz), Y, [(0.275, y), (0.305, y), (0.305, y + 0.05), (0.275, y + 0.05)], "graphite", 24, lv=0)
    # stays from the girders down to the guide tube keep it from swinging
    for s in (-1, 1):
        strut(q, (ox + s * 0.27, gy - 0.05, oz - 0.52), (ox + s * 0.18, 8.18, tz + 0.21), 0.02, "graphite", lv=1)
        strut(q, (ox + s * 0.18, 8.185, tz + 0.21), (ox + s * 0.02, gy - 0.03, oz - 0.57), 0.013, "graphite", lv=0)
    # four guide rollers in forks below the collar run on the first sliding pipe
    ry, rr = 6.6, 0.045
    for i, (dx, dz, axis) in enumerate(((1, 0, Z), (-1, 0, Z), (0, 1, X), (0, -1, X))):
        d, w = Vector((dx, 0, dz)), Vector(axis)
        c = Vector((ox, ry, tz)) + d * (STRING[0][0] + 0.004 + rr)
        for s in (-1, 1):
            o = c + w * s * 0.038
            lo, hi = o - d * 0.018 - w * 0.006 + Vector((0, -0.02, 0)), o + d * 0.022 + w * 0.006 + Vector((0, 0.13, 0))
            q.box(tuple((lo + hi) / 2), tuple(abs(v) for v in (hi - lo)), "graphite", bevel=0, lv=0)
        roll = r.moving(f"Fuehrungsrolle{i}", tuple(c), j, "Spin", axis, 260 * (1 if i % 2 == 0 else -1), "working",
                        "guide roller below the guide tube turns while the suction string moves")
        rq = Pen(roll)
        solid(rq, tuple(c - w * 0.026), axis, [(rr * 0.8, 0), (rr, 0.008), (rr, 0.044), (rr * 0.8, 0.052)], "safety", 12, lv=1)
        for k in range(4):
            rq.screw(tuple(c + w * 0.026 + (Matrix.Rotation(math.radians(90 * k), 3, axis) @ d) * rr * 0.5), axis, 0.005)
    # counterweight and hoist: drum, two ropes over the sheaves on the head axle to lugs at the tip
    cz = oz + 0.62
    q.box((ox, gy + 0.07, cz), (0.70, 0.34, 0.22), "graphite", bevel=0.025, lv=2)
    for k in range(3):
        q.box((ox, gy - 0.03 + k * 0.1, cz + 0.02), (0.66, 0.075, 0.22), "hazard" if k % 2 == 0 else "graphite_dark", bevel=0.008, lv=1)
    dy, dz_ = gy + 0.33, oz + 0.45
    for s in (-1, 1):
        q.box((ox + s * 0.2865, gy + 0.2, dz_), (0.029, 0.34, 0.15), "graphite", bevel=0, lv=1)
        solid(q, (ox + s * 0.28, dy, dz_), (s, 0, 0), [(0.05, 0), (0.05, 0.045), (0.03, 0.055)], "iron", 10, lv=0)
    drum = Pen(r.moving("Seiltrommel", (ox, dy, dz_), j, "Spin", X, 160, "working", "hoist drum on the counter jib turns with the suction string"))
    drum.tube((ox - 0.267, dy, dz_), (ox + 0.267, dy, dz_), 0.07, "graphite_dark", 14, chamfer=0, lv=1)
    for x in (-0.255, -0.15, 0.15, 0.255):
        solid(drum, (ox + x - 0.007, dy, dz_), X, [(0.115, 0), (0.115, 0.014)], "safety", 16, lv=1)
    for s in (-1, 1):
        for k in range(4):
            solid(drum, (ox + s * 0.2 - 0.036 + k * 0.019, dy, dz_), X, [(0.082, 0), (0.09, 0.0045), (0.09, 0.0095), (0.082, 0.014)], "iron", 14, lv=0)
    drum.box((ox, dy, dz_), (0.27, 0.166, 0.02), "safety", bevel=0, lv=0)
    for i, s in enumerate((-1, 1)):
        x = ox + s * 0.2
        w = Pen(r.moving(f"Seilrolle{i}", (x, top, oz), j, "Spin", X, 300, "working", "rope sheave on the head axle turns with the hoist drum"))
        shell(w, (x, top, oz), X, [(0.028, -0.02), (0.085, -0.02), (0.07, -0.006), (0.07, 0.006), (0.085, 0.02), (0.028, 0.02)], "safety", 18, lv=1)
        for k in range(3):
            c = Vector((x, top, oz)) + Matrix.Rotation(math.radians(120 * k), 3, 'X') @ Vector((0, 0.05, 0))
            solid(w, (x - 0.024, c.y, c.z), X, [(0.009, 0), (0.009, 0.048)], "graphite_dark", 6, lv=0)
        # one rope from the drum over the sheave to the lug: it follows both with 1 cm of air, so that they turn free below it
        q.put(K.geo_sweep(_rope(x, (dz_, dy), (oz, top), (tz + 0.40, gy + 0.09)), K.circle(0.007, 5)), q.m, "chrome", lv=0)
        q.box((x, gy + 0.09, tz + 0.40), (0.05, 0.08, 0.10), "graphite", bevel=0, lv=0)
    # mast head: cross plate, warning light, wind gauge
    q.box((ox, top + 0.115, oz), (0.36, 0.03, 0.16), "graphite", bevel=0, lv=1)
    for s in (-1, 1):
        q.box((ox + s * 0.266, top + 0.06, oz), (0.024, 0.14, 0.08), "graphite", bevel=0, lv=1)
        q.box((ox + s * 0.225, top + 0.115, oz), (0.10, 0.022, 0.07), "graphite", bevel=0, lv=1)
    T.beacon(r, j, "Warnleuchte", (ox, top + 0.195, oz), R=0.068, h=0.19)
    ax, ay, az = ox + 0.26, gy + 0.24, cz + 0.02
    strut(q, (ax, ay - 0.05, az), (ax, ay + 0.30, az), 0.012, "iron", lv=0)
    an = Pen(r.moving("Windmesser", (ax, ay + 0.306, az), j, "Spin", Y, 300, "always", "anemometer cups turn in the wind"))
    solid(an, (ax, ay + 0.306, az), Y, [(0.018, 0), (0.018, 0.03), (0.01, 0.045)], "graphite", 8, lv=0)
    for k in range(3):
        a = math.radians(120 * k)
        d = Vector((math.cos(a), 0, math.sin(a)))
        c = Vector((ax, ay + 0.32, az)) + d * 0.09
        strut(an, (ax, ay + 0.32, az), c, 0.005, "chrome", lv=0)
        solid(an, tuple(c - Vector((d.z, 0, -d.x)) * 0.012), (d.z, 0, -d.x), [(0.012, 0), (0.028, 0.014), (0.028, 0.026)], "safety", 8, lv=0)
    # sliding stages, hollow: they run in each other with 16 mm play and never touch
    parent = j
    for i, ((ro, ri), length, col) in enumerate(zip(STRING, (2.40, 2.52, 2.64), ("aqua", "hull", "aqua"))):
        name = f"Saugrohr{i}"
        p = r.part(name, pivot=(ox, PIPE_TOP, tz), parent=parent)
        if i:
            r.bright.add(name)
        pq = Pen(p)
        bot = PIPE_TOP - length
        shell(pq, (ox, bot, tz), Y, [(ri, 0), (ro, 0), (ro, length - 0.04), (ri, length - 0.04)], col, 20, lv=2)
        if i:                                                # lower collar, always below the stage above
            shell(pq, (ox, bot, tz), Y, [(ri + 0.008, -0.004), (ro + 0.026, -0.004), (ro + 0.026, 0.07), (ri + 0.008, 0.07)], ("", "safety", "graphite")[i], 20, lv=1)
        for k in range(4):                                   # depth marks, 5 mm proud
            y = bot + 0.36 + k * 0.52
            shell(pq, (ox, y, tz), Y, [(ro - 0.008, 0), (ro + 0.005, 0), (ro + 0.005, 0.045), (ro - 0.008, 0.045)], "safety" if k % 2 == 0 else "graphite_dark", 20, lv=0)
        parent = p
    # suction head: neck, strainer cage around a glowing core, foot ring with teeth
    hq = Pen(r.part("Saugkopf", pivot=(ox, HEAD, tz), parent=parent))
    solid(hq, (ox, HEAD, tz), Y, [(0.0, -0.012), (0.15, -0.012), (0.17, -0.03), (0.27, -0.075), (0.27, -0.115)], "graphite", 20, lv=2)
    solid(hq, (ox, HEAD - 0.305, tz), Y, [(0.17, 0), (0.28, 0.02), (0.28, 0.06), (0.24, 0.07)], "graphite", 20, lv=2)
    solid(hq, (ox, HEAD - 0.26, tz), Y, [(0.19, 0), (0.19, 0.16)], "glow_water", 16, lv=2)
    for k in range(14):
        a = 360 * k / 14
        dx, dz = T.polar((0, 0), 0.224, a)
        hq.box((ox + dx, HEAD - 0.175, tz + dz), (0.035, 0.15, 0.022), "safety" if k % 7 == 0 else "iron", (0, -a, 0), 0, lv=1)
        if k % 2 == 0:
            dx, dz = T.polar((0, 0), 0.215, a)
            hq.box((ox + dx, HEAD - 0.315, tz + dz), (0.07, 0.045, 0.03), "tooth", (0, -a, 0), 0, lv=0)
    r.anchor("Saugpunkt", (ox, HEAD - 0.32, tz), hq.p)


# ------------------------------------------------------------------ control cabin beside the engine (front left)
def cabin(r, b):
    pen = Pen(b)
    x0, x1, z0, z1, top = CABIN
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    plan = H.plan_pen(b)
    plan.plate(G.cut_rect(x0 + 0.03, x1 - 0.03, z0 + 0.03, z1 - 0.03, 0.1), BASE - SINK, top, "hull_dark", 0, lv=2)
    plan.plate(G.cut_rect(x0, x1, z0, z1, 0.12), BASE - SINK * 1.5, BASE + 0.16, "graphite", 0.012, lv=1)
    plan.plate(G.cut_rect(x0 - 0.02, x1 + 0.02, z0 - 0.03, z1 + 0.05, 0.13), top - 0.05, top + 0.07, "graphite", 0.015, lv=2)
    plan.plate(G.cut_rect(x0 + 0.08, x1 - 0.08, z0 + 0.08, z1 - 0.08, 0.1), top + 0.05, top + 0.10, "roofing", 0, lv=0)
    # front: door in a frame, lamp above it
    f = T.wall(b, (0, 0, z1 - 0.03), Z)
    dx0, dx1 = -2.70, -2.08
    f.span((dx0 - 0.06, dx0), (0.38, 2.36), (-SINK, 0.03), "graphite", 0, lv=1)
    f.span((dx1, dx1 + 0.06), (0.38, 2.36), (-SINK, 0.03), "graphite", 0, lv=1)
    f.span((dx0 - 0.065, dx1 + 0.065), (2.30, 2.38), (-SINK - 0.004, 0.036), "graphite", 0, lv=1)
    f.span((dx0 - 0.02, dx1 + 0.02), (0.36, 2.34), (-SINK + 0.004, 0.004), "graphite_dark", 0, lv=1)
    door = Pen(r.moving("Tuer", (dx1 - 0.008, 1.34, z1 + 0.018), b, "Turn", Y, 100, "door", "cabin door swings open when somebody comes close"),
               Matrix.Translation((0, 0, z1 - 0.03)))
    door.span((dx0 + 0.008, dx1 - 0.008), (0.42, 2.29), (0.01, 0.042), "hull_shade", 0.006, lv=1)
    door.span((dx0 + 0.11, dx1 - 0.11), (1.45, 2.1), (0.03, 0.05), "screen", 0, lv=1)
    door.span((dx0 + 0.09, dx1 - 0.09), (1.41, 1.45), (0.03, 0.054), "graphite", 0, lv=0)
    door.span((dx0 + 0.09, dx1 - 0.09), (2.1, 2.14), (0.03, 0.054), "graphite", 0, lv=0)
    door.span((dx0 + 0.1, dx1 - 0.1), (0.52, 0.62), (0.03, 0.05), "hazard", 0, lv=0)
    door.span((dx0 + 0.1, dx1 - 0.1), (0.78, 1.28), (0.03, 0.049), "hull_dark", 0.004, lv=0)
    door.tube((dx0 + 0.06, 1.18, 0.075), (dx0 + 0.06, 1.42, 0.075), 0.010, "chrome", 6, chamfer=0, lv=0)
    for y in (1.2, 1.4):
        door.tube((dx0 + 0.06, y, 0.035), (dx0 + 0.06, y, 0.075), 0.007, "chrome", 6, chamfer=0, lv=0)
    for y in (0.7, 1.95):
        door.tube((dx1 - 0.008, y - 0.06, 0.048), (dx1 - 0.008, y + 0.06, 0.048), 0.012, "iron", 6, chamfer=0, lv=0)
    f.span((-2.55, -2.23), (2.5, 2.62), (-SINK, 0.06), "graphite", 0.008, lv=1)
    f.span((-2.52, -2.26), (2.52, 2.585), (0.04, 0.072), "glow_warm", 0, lv=0)
    f.span((-2.72, -2.06), (2.78, 3.16), (-SINK, 0.014), "hull_shade", 0.006, lv=1)
    f.span((-2.66, -2.12), (2.94, 3.0), (0, 0.022), "safety", 0, lv=1)
    # left face: window strip with warm light behind it, grille, flap
    s = T.wall(b, (x0 + 0.03, 0, 0), (-1, 0, 0))
    for u0, u1 in ((0.62, 1.28), (1.40, 2.06)):
        a, c = sorted((-u0, -u1)) if s.turn.col[0].z < 0 else (u0, u1)
        s.span((a - 0.04, c + 0.04), (1.66, 2.42), (-SINK, 0.022), "graphite", 0.006, lv=1)
        s.span((a, c), (1.70, 2.38), (0, 0.028), "screen", 0, lv=1)
        s.span(((a + c) / 2 - 0.014, (a + c) / 2 + 0.014), (1.69, 2.39), (0.01, 0.04), "graphite", 0, lv=0)
        s.span((a + 0.05, a + 0.12), (1.78, 2.30), (0.01, 0.033), "glow_warm", 0, lv=0)
        s.span((a - 0.03, c + 0.03), (2.62, 3.12), (-SINK, 0.014), "hull_shade", 0.006, lv=1)
    a, c = (0.62, 1.28) if s.turn.col[0].z > 0 else (-1.28, -0.62)
    T.grille(s, (a, c), (0.62, 1.42), 0.0, 6)
    a, c = (1.42, 2.04) if s.turn.col[0].z > 0 else (-2.04, -1.42)
    T.flap_frame(s, (a, c), (0.62, 1.42), 0.0, "hull_shade")
    # back face: switch box and cables
    k = T.wall(b, (0, 0, z0 + 0.03), (0, 0, -1))
    sg = 1 if k.turn.col[0].x > 0 else -1
    a, c = sorted((sg * -2.62, sg * -2.2))
    k.span((a, c), (1.2, 1.9), (-SINK, 0.12), "graphite", 0.01, lv=1)
    k.span((a + 0.04, c - 0.04), (1.26, 1.84), (0.1, 0.13), "hull_shade", 0.005, lv=0)
    k.span((a + 0.08, a + 0.14), (1.68, 1.76), (0.12, 0.14), "glow_cyan", 0, lv=0)
    k.span((a - 0.05, c + 0.05), (2.3, 2.9), (-SINK, 0.014), "hull_shade", 0.006, lv=1)
    for x in (-2.52, -2.42):
        pen.hose([(x, 1.22, z0 - 0.04), (x, 0.42, z0 - 0.04), (x, 0.42, -0.62)], 0.018, "hose", 0.12, 6, lv=0)
    # roof: ventilator, exhaust stack with rain flap
    T.ventilator(r, "Dachluefter", (-2.42, top + 0.10, 1.78), b, b)
    sx, sz = -2.46, 0.86
    solid(pen, (sx, top + 0.07, sz), Y, [(0.15, 0), (0.15, 0.06), (0.10, 0.12), (0.10, 0.18)], "graphite", 14, lv=1)
    pen.tube((sx, top + 0.03, sz), (sx, 4.86, sz), 0.075, "iron", 14, chamfer=0, lv=2)
    shell(pen, (sx, 3.95, sz), Y, [(0.06, 0), (0.14, 0), (0.15, 0.05), (0.15, 0.45), (0.14, 0.5), (0.06, 0.5)], "hull_dark", 14, lv=2)
    for y in (4.08, 4.32):
        sleeve(pen, (sx, y, sz), Y, 0.15, 0.03, "graphite", lv=0)
    shell(pen, (sx, 4.78, sz), Y, [(0.066, 0), (0.092, 0), (0.092, 0.10), (0.066, 0.10)], "graphite", 14, lv=1)
    pen.box((sx + 0.10, 4.875, sz), (0.05, 0.03, 0.05), "graphite", bevel=0, lv=0)
    fl = Pen(r.moving("Abgasklappe", (sx + 0.105, 4.905, sz), b, "Turn", Z, -62, "working", "rain flap of the exhaust stack is blown open while the engine runs"))
    solid(fl, (sx, 4.888, sz), Y, [(0.096, 0), (0.096, 0.012), (0.05, 0.022)], "safety", 14, lv=1)
    fl.box((sx + 0.075, 4.905, sz), (0.09, 0.014, 0.03), "graphite", bevel=0, lv=0)
    fl.tube((sx + 0.105, 4.905, sz - 0.04), (sx + 0.105, 4.905, sz + 0.04), 0.010, "chrome", 6, chamfer=0, lv=0)


# ------------------------------------------------------------------ open engine shed: bed, crankshaft, cylinders, portal
def engine(r, b):
    pen, crank, rod = Pen(b), RIG["crank"], RIG["rod"]
    xa, xb = PLANES[0] - 0.10, PLANES[-1] + 0.08
    xm, ln = (xa + xb) / 2, xb - xa
    # ---- bed: hollow looking box girder with flaps, drip rail, oil tray
    pen.box((xm, (BASE - SINK + BED - 0.05) / 2, SZ), (ln - 0.06, BED - 0.05 - BASE + SINK, 0.80), "hull_dark", bevel=0.02, lv=2)
    pen.box((xm, BED - 0.05, SZ), (ln, 0.10, 0.88), "graphite", bevel=0.015, lv=2)
    pen.box((xm, BASE + 0.055, SZ), (ln + 0.02, 0.13, 0.9), "graphite", bevel=0.015, lv=1)
    pen.box((xm, BED, SZ), (ln - 0.12, 0.014, 0.5), "graphite_dark", bevel=0, lv=1)
    for s in (-1, 1):
        pen.box((xm, BED + 0.004, SZ + s * 0.415), (ln - 0.02, 0.04, 0.024), "safety", bevel=0, lv=1)
        f = T.wall(b, (0, 0, SZ + s * 0.40), (0, 0, s))
        g = 1 if f.turn.col[0].x > 0 else -1
        for x in XS:
            u = sorted((g * (x - 0.19), g * (x + 0.19)))
            T.flap_frame(f, u, (0.46, 0.86), 0.0, "hull_shade" if s > 0 else "hull_dark", lv=0)
    # ---- main bearings and columns between the throws, entablature on top
    for i, x in enumerate(PLANES):
        pen.box((x, (BED + SY - 0.066) / 2 - 0.01, SZ), (0.09, SY - 0.066 - BED + 0.02, 0.24), "graphite", bevel=0.01, lv=1)
        shell(pen, (x - 0.045, SY, SZ), X, [(0.056, -0.004), (0.10, -0.004), (0.10, 0.094), (0.056, 0.094)], "safety", 16, lv=1)
        for s in (-1, 1):
            pen.box((x, SY - 0.02, SZ + s * 0.105), (0.07, 0.05, 0.05), "graphite", bevel=0, lv=0)
            pen.screw((x, SY + 0.005, SZ + s * 0.112), Y, 0.012)
            pen.tube((x, BED - SINK, SZ + s * 0.31), (x, CYL0 - 0.02, SZ + s * 0.31), 0.034, "hull_dark", 10, chamfer=0, lv=2 if i in (0, 2, 4) else 1)
            solid(pen, (x, BED - 0.01, SZ + s * 0.31), Y, [(0.06, 0), (0.06, 0.03), (0.045, 0.05)], "graphite", 10, lv=0)
            solid(pen, (x, CYL0 - 0.11, SZ + s * 0.31), Y, [(0.045, 0), (0.056, 0.02), (0.056, 0.05)], "graphite", 10, lv=0)
        solid(pen, (x, SY + 0.092, SZ), Y, [(0.012, 0), (0.012, 0.03), (0.026, 0.04), (0.026, 0.085), (0.01, 0.095)], "brass", 8, lv=0)
    pen.box((xm, CYL0 - 0.035, SZ), (ln, 0.07, 0.74), "graphite", bevel=0.012, lv=2)
    pen.box((xm, CYL0 - 0.035, SZ), (ln + 0.016, 0.026, 0.756), "safety", bevel=0, lv=0)
    # guide rails of the crossheads hang from the entablature, held below by two long ties
    for s in (-1, 1):
        pen.box((xm, SY + 0.375, SZ + s * 0.172), (ln - 0.10, 0.04, 0.03), "graphite", bevel=0, lv=1)
        for x in PLANES:
            beam(pen, (x, SY + 0.375, SZ + s * 0.168), (x, SY + 0.375, SZ + s * 0.31), 0.03, 0.03, "graphite", lv=0)
        for x in XS:
            pen.box((x, (SY + 0.36 + CYL0 - 0.05) / 2, SZ + s * 0.149), (0.06, CYL0 - 0.05 - SY - 0.36, 0.026), "chrome", bevel=0, lv=1)
    # ---- cylinders (hollow, so that the piston rods run free), valve chest, heads, rockers
    bore = 0.145
    for i, x in enumerate(XS):
        shell(pen, (x, 0, SZ), Y, [(0.036, CYL0 - 0.05), (bore * 1.22, CYL0 - 0.05), (bore * 1.22, CYL0 + 0.035), (bore, CYL0 + 0.05), (bore, CYL1 - 0.04),
                                  (bore * 1.16, CYL1 - 0.03), (bore * 1.16, CYL1), (0.036, CYL1)], "aqua" if i % 2 == 0 else "hull_dark", 16, lv=2)
        for k in range(4):
            y = CYL0 + 0.12 + k * 0.085
            shell(pen, (x, y, SZ), Y, [(bore - 0.01, 0), (bore * 1.17, 0.004), (bore * 1.17, 0.018), (bore - 0.01, 0.022)], "hull_shade", 16, lv=0)
        solid(pen, (x, CYL1 - 0.02, SZ), Y, [(bore * 1.24, 0), (bore * 1.24, 0.07), (bore * 1.02, 0.07), (bore, 0.10)], "graphite", 20, lv=1)
        pen.screws((x, CYL1 + 0.05, SZ), Y, bore * 1.125, 6, 0.009)
        shell(pen, (x, CYL0 - 0.10, SZ), Y, [(0.035, 0), (0.062, 0.006), (0.062, 0.06), (0.035, 0.06)], "brass", 12, lv=0)
        # rocker stand, valve springs
        hy = CYL1 + 0.08
        for s in (-1, 1):
            pen.box((x + s * 0.045, hy + 0.05, SZ), (0.018, 0.14, 0.05), "graphite", bevel=0, lv=0)
            solid(pen, (x, hy - SINK, SZ + s * 0.115), Y, [(0.026, 0), (0.026, SINK + 0.018), (0.014, SINK + 0.022), (0.014, SINK + 0.055)], "iron", 8, lv=0)
        py = hy + 0.10
        k = Pen(r.moving(f"Kipphebel{i}", (x, py, SZ), b, "Turn", X, 9 if i % 2 == 0 else -9, "swing", "valve rocker on the cylinder head nods with the stroke"))
        k.tube((x - 0.032, py, SZ), (x + 0.032, py, SZ), 0.022, "chrome", 8, chamfer=0, lv=0)
        k.box((x, py + 0.012, SZ), (0.034, 0.036, 0.30), "safety", bevel=0.005, lv=1)
        for s in (-1, 1):
            solid(k, (x, py + 0.02, SZ + s * 0.115), (0, -1, 0), [(0.015, 0), (0.015, 0.038), (0.009, 0.046)], "iron", 8, lv=0)
        # ports at the back: suction below, discharge above
        for y, rad, col, zz in ((CYL0 + 0.13, 0.05, "aqua_dark", 0.72), (CYL1 - 0.10, 0.045, "aqua", 0.80)):
            pen.tube((x, y, SZ - bore * 0.8), (x, y, zz), rad, col, 12, chamfer=0, lv=1)
            joint(pen, (x, y, SZ - bore - 0.06), Z, rad, bolts=5)
    # ---- crossheads and rods (PumpRig)
    top, low = SY + crank + rod, SY - crank + rod
    for i, x in enumerate(XS):
        pin = top if i % 2 == 0 else low
        k = r.part(f"Kolben{i}", pivot=(x, pin, SZ), parent=b)
        q = Pen(k)
        for s in (-1, 1):
            q.box((x + s * 0.07, pin + 0.01, SZ), (0.032, 0.19, 0.17), "safety", bevel=0.008, lv=1)
            q.box((x, pin + 0.11, SZ + s * 0.112), (0.07, 0.07, 0.036), "brass", bevel=0, lv=0)                     # slippers
        q.box((x, pin + 0.11, SZ), (0.165, 0.05, 0.20), "safety", bevel=0.008, lv=1)
        q.tube((x - 0.095, pin, SZ), (x + 0.095, pin, SZ), 0.025, "chrome", 10, chamfer=0, lv=0)
        q.tube((x, pin + 0.10, SZ), (x, pin + 0.66, SZ), 0.029, "chrome", 10, chamfer=0, lv=1)
        solid(q, (x, pin + 0.125, SZ), Y, [(0.05, 0), (0.05, 0.02), (0.036, 0.035)], "graphite", 10, lv=0)
        c = Pen(r.part(f"Pleuel{i}", pivot=(x, pin, SZ), parent=k))
        shell(c, (x, pin, SZ), X, [(0.029, -0.036), (0.056, -0.036), (0.056, 0.036), (0.029, 0.036)], "iron", 14, lv=1)
        shell(c, (x, pin - rod, SZ), X, [(0.049, -0.038), (0.086, -0.038), (0.086, 0.038), (0.049, 0.038)], "iron", 16, lv=1)
        side = H.side_pen(c.p, x)
        web = [(SZ - 0.026, pin - 0.04), (SZ + 0.026, pin - 0.04), (SZ + 0.042, pin - rod + 0.07), (SZ - 0.042, pin - rod + 0.07)]
        side.plate(web, -0.02, 0.02, "chrome", 0, lv=1)
        rim = [(SZ - 0.012, pin - 0.07), (SZ + 0.012, pin - 0.07), (SZ + 0.024, pin - rod + 0.10), (SZ - 0.024, pin - rod + 0.10)]
        side.plate(rim, -0.029, 0.029, "graphite", 0, lv=0)
        for s in (-1, 1):
            c.box((x, pin - rod, SZ + s * 0.089), (0.05, 0.07, 0.03), "graphite", bevel=0, lv=0)
            c.tube((x, pin - rod - 0.05, SZ + s * 0.092), (x, pin - rod + 0.05, SZ + s * 0.092), 0.008, "chrome", 6, chamfer=0, lv=0)
    # ---- crankshaft and flywheel turn as one part, the pins stay under the big ends
    fx, fr, fw = FLY
    q = Pen(r.part("Schwungrad0", pivot=(fx, SY, SZ), parent=b))
    edges = [CABIN[1] + 0.03] + [v for x in XS for v in (x - 0.075, x + 0.075)] + [0.74]
    for k in range(0, len(edges), 2):
        q.tube((edges[k], SY, SZ), (edges[k + 1], SY, SZ), 0.05, "chrome", 12, chamfer=0, lv=1)
    web = H.side_pen(q.p)
    for i, x in enumerate(XS):
        s = 1 if i % 2 == 0 else -1
        heavy = [(0.20 * math.sin(math.radians(a)), -s * 0.20 * math.cos(math.radians(a))) for a in range(-52, 53, (13, 26, 52)[q.lod])]
        shape = T.outline((0, 0, 0.088), (0, s * crank, 0.072), *heavy, step=(24, 40, 60)[q.lod])
        shape = [(u + SZ, v + SY) for u, v in shape]
        for a, c in ((-0.105, -0.056), (0.056, 0.105)):
            web.plate(shape, x + a, x + c, "graphite" if i % 2 == 0 else "iron", 0, lv=1)
        q.tube((x - 0.07, SY + s * crank, SZ), (x + 0.07, SY + s * crank, SZ), 0.044, "chrome", 12, chamfer=0, lv=1)
        for e in (-1, 1):
            q.screw((x + e * 0.105, SY - s * 0.13, SZ), (e, 0, 0), 0.018)
    shell(q, (fx, SY, SZ), X, [(fr * 0.82, -fw / 2), (fr - 0.012, -fw / 2), (fr, -fw / 2 + 0.012), (fr, fw / 2 - 0.012), (fr - 0.012, fw / 2), (fr * 0.82, fw / 2)],
          "safety", 40, lv=2)
    shell(q, (fx, SY, SZ), X, [(fr * 0.75, -fw * 0.3), (fr * 0.84, -fw * 0.3), (fr * 0.84, fw * 0.3), (fr * 0.75, fw * 0.3)], "graphite", 40, lv=1)
    solid(q, (fx - fw * 0.85, SY, SZ), X, [(0.10, 0), (0.13, 0.02), (0.13, fw * 1.7 - 0.02), (0.10, fw * 1.7)], "graphite", 16, lv=1)
    for s in (-1, 1):
        shell(q, (fx, SY, SZ), X, sorted_ring(fr * 0.875, fr * 0.915, s * (fw / 2 - 0.01), s * (fw / 2 + 0.004)), "glow_cyan", 40, lv=0)
        for k in range(8):
            a = math.radians(45 * k + 22.5)
            q.put(K.geo_box(), T.axis_frame((fx + s * fw / 2, SY + math.sin(a) * fr * 0.955, SZ + math.cos(a) * fr * 0.955), X) @
                  Matrix.Rotation(math.atan2(math.sin(a), -math.cos(a)), 4, 'Z') @ Matrix.Diagonal((0.05, 0.05, 0.012, 1)), "hazard", 0, lv=0)
    for k in range(6):
        a = math.radians(60 * k + 30)
        d = Vector((0, math.sin(a), math.cos(a)))
        c = Vector((fx, SY, SZ))
        beam(q, c + d * 0.09, c + d * fr * 0.79, 0.05, 0.075, "graphite", lv=1)
    pen.box((CABIN[1] - 0.01, SY - 0.02, SZ), (0.04, 0.42, 0.34), "graphite", bevel=0.008, lv=1)            # outer bearing on the cabin wall
    shell(pen, (CABIN[1], SY, SZ), X, [(0.056, 0.0), (0.12, 0.0), (0.12, 0.045), (0.09, 0.07), (0.056, 0.07)], "safety", 16, lv=1)
    pen.screws((CABIN[1] + 0.045, SY, SZ), X, 0.105, 6, 0.010)
    # ---- governor on a gear box at the free end of the shaft (PumpRig)
    gx = 0.80
    pen.box((gx, (BASE + 0.98) / 2 - 0.01, SZ), (0.14, 0.98 - BASE + SINK, 0.20), "graphite", bevel=0.01, lv=1)
    shell(pen, (gx - 0.10, SY, SZ), X, [(0.056, 0), (0.13, 0), (0.15, 0.02), (0.15, 0.20), (0.056, 0.20)], "hull_dark", 18, lv=1)
    pen.box((gx, 1.08, SZ), (0.17, 0.26, 0.17), "hull_dark", bevel=0.01, lv=1)
    solid(pen, (gx + 0.08, SY, SZ), X, [(0.10, 0), (0.10, 0.03), (0.05, 0.045)], "graphite", 14, lv=0)
    solid(pen, (gx, SY + 0.12, SZ), Y, [(0.06, 0), (0.06, 0.07)], "graphite", 12, lv=1)
    T.governor(r, b, (gx, SY + 0.19, SZ), 0.44, 0.18)


def sorted_ring(r0, r1, a, c):
    lo, hi = min(a, c), max(a, c)
    return [(r0, lo), (r1, lo), (r1, hi), (r0, hi)]


def shed(r, b):
    pen = Pen(b)
    x0, x1, z0, z1 = SHED
    xm = (x0 + x1) / 2
    t = 0.11
    for x in (x0, x1):
        for z in (z0, z1):
            pen.box((x, (BASE - SINK + BEAM + 0.1) / 2, z), (t, BEAM + 0.1 - BASE + SINK, t), "graphite", bevel=0.014, lv=2)
            pen.box((x, BASE + 0.008, z), (0.21, 0.05, 0.21), "graphite_dark", bevel=0, lv=0)
            pen.box((x, 0.62, z), (t + 0.02, 0.10, t + 0.02), "safety", bevel=0, lv=1)
            for dx in (-0.08, 0.08):
                for dz in (-0.08, 0.08):
                    pen.screw((x + dx, BASE + 0.033, z + dz), Y, 0.011)
        pen.box((x, BEAM + 0.09, (z0 + z1) / 2), (t - 0.02, 0.18, z1 - z0), "graphite", bevel=0, lv=1)
    pen.box((xm, BEAM + 0.10, z0), (x1 - x0 + 0.08, 0.20, t - 0.012), "graphite", bevel=0.01, lv=2)
    # knee braces
    for x, d in ((x0, 1), (x1, -1)):
        for z in (z0, z1):
            beam(pen, (x, BEAM - 0.30, z), (x + d * 0.30, BEAM + 0.03, z), 0.05, 0.05, "safety", lv=1)
    # portal with the instrument board (PumpRig: Zeiger0 pressure, Zeiger1 fill, Zeiger2 speed) and the level marks
    pen.box((xm, BEAM + 0.25, z1), (x1 - x0 + 0.10, 0.50, 0.15), "graphite", bevel=0.02, lv=2)
    f = T.wall(b, (0, 0, z1 + 0.075), Z)
    f.plate(G.cut_rect(x0 + 0.03, x1 - 0.03, BEAM + 0.03, BEAM + 0.47, 0.06), -SINK, 0.02, "hull_dark", 0.006, lv=1)
    f.span((x0 + 0.12, x1 - 0.12), (BEAM + 0.485, BEAM + 0.515), (-0.05, 0.012), "safety", 0, lv=1)
    y = BEAM + 0.25
    for i, x in enumerate((-1.50, -1.00, -0.55)):
        R = 0.185 if i < 2 else 0.135
        c = (x, y, z1 + 0.13)
        T.dial(pen, c, R)
        T.needle(r, f"Zeiger{i}", c, R, b)
        if i < 2:
            f.span((x + 0.215, x + 0.235), (y - 0.13, y + 0.13), (0, 0.03), ("safety", "glow_water")[i], 0, lv=0)
    T.level_marks(r, b, (-0.16, y, z1 + 0.13), LEVELS, 0.29)
    pen.box((-0.015, y, z1 + 0.09), (0.5, 0.24, 0.05), "graphite", bevel=0, lv=1)
    f.span((0.30, 0.50), (y - 0.13, y + 0.13), (0, 0.03), "graphite_dark", 0, lv=1)
    drop = [(0.40 + 0.055 * math.sin(math.radians(q)), y - 0.035 - 0.055 * math.cos(math.radians(q))) for q in range(-110, 111, 22)] + [(0.40, y + 0.10)]
    f.plate(drop, 0.02, 0.04, "glow_water", 0, lv=0)
    # roof sheet, falls to the back: ribs, eaves, skylight
    a = math.degrees(math.atan2(0.26, z1 - z0))
    m = Pen(b, Matrix.Translation((xm, BEAM + 0.43, (z0 + z1) / 2 - 0.03)) @ Matrix.Rotation(math.radians(-a), 4, 'X'))
    hw, hd = (x1 - x0) / 2 + 0.05, (z1 - z0) / 2 + 0.13
    m.span((-hw, hw), (0, 0.035), (-hd, hd), "roofing", 0, lv=2)
    for k in range(9):
        u = -hw + 0.10 + (2 * hw - 0.20) * k / 8
        m.span((u - 0.03, u + 0.03), (0.02, 0.06), (-hd + 0.02, hd - 0.02), "hull_dark", 0, lv=0)
    m.span((-hw - 0.012, hw + 0.012), (-0.03, 0.05), (hd - 0.03, hd + 0.02), "safety", 0, lv=1)
    m.span((-hw - 0.012, hw + 0.012), (-0.03, 0.05), (-hd - 0.02, -hd + 0.03), "graphite", 0, lv=1)
    for x in (x0, xm, x1):                                   # roof struts: high ones on the portal, short ones at the back
        pen.box((x, BEAM + 0.2025, z0 + 0.02), (0.07, 0.245, 0.05), "graphite", bevel=0, lv=2)
        pen.box((x, BEAM + 0.52, z1 - 0.02), (0.07, 0.12, 0.05), "graphite", bevel=0, lv=1)
    # guard rail in front of the engine, half wall with cross bars at the back
    T.railing(pen, [(x0 + 0.10, BASE, z1), (x1 - 0.10, BASE, z1)], 0.98, posts=0.75)
    pen.box((xm, (BASE + 0.98) / 2 - 0.005, z0), (x1 - x0, 0.97 - BASE + SINK, 0.05), "hull_dark", bevel=0, lv=2)
    pen.box((xm, 0.99, z0), (x1 - x0 - 0.02, 0.06, 0.08), "graphite", bevel=0, lv=1)
    k = T.wall(b, (0, 0, z0 - 0.025), (0, 0, -1))
    g = 1 if k.turn.col[0].x > 0 else -1
    for x in (-1.46, -0.92, -0.38):
        T.grille(k, sorted((g * (x - 0.23), g * (x + 0.23))), (0.42, 0.90), 0.0, 5)
    strut(pen, (x0, 1.06, z0), (x1, BEAM + 0.02, z0), 0.022, "graphite", lv=1)
    strut(pen, (x1, 1.06, z0), (x0, BEAM + 0.02, z0), 0.015, "graphite", lv=1)
    # work lights under the beams
    for x in (-1.1, 0.0):
        pen.box((x, BEAM - 0.02, z1 - 0.02), (0.34, 0.06, 0.08), "graphite", bevel=0, lv=0)
        pen.box((x, BEAM - 0.045, z1 - 0.02), (0.30, 0.025, 0.05), "glow_warm", bevel=0, lv=0)


# ------------------------------------------------------------------ headers, air vessel, check valve, way to the tank
def pipework(r, b):
    pen = Pen(b)
    vx, vz, vr = VESSEL
    tx, tz, _ = TANK
    ys, yd = CYL0 + 0.13, CYL1 - 0.10
    # suction header with its down pipe to the low line
    pipe(pen, [(XS[0] - 0.24, ys, 0.72), (0.40, ys, 0.72), (0.40, LINE[0], 0.72), (0.40, LINE[0], LINE[1])], 0.07, "aqua_dark", 0.16)
    solid(pen, (XS[0] - 0.25, ys, 0.72), X, [(0.095, -0.025), (0.105, 0), (0.105, 0.03)], "graphite", 14, lv=1)
    joint(pen, (0.40, 1.75, 0.72), Y, 0.07)
    joint(pen, (0.40, LINE[0], 0.42), Z, 0.07)
    # discharge header into the air vessel
    pipe(pen, [(XS[0] - 0.24, yd, 0.80), (0.60, yd, 0.80), (vx, yd, vz)], 0.062, "aqua", 0.12)
    solid(pen, (XS[0] - 0.25, yd, 0.80), X, [(0.085, -0.025), (0.095, 0), (0.095, 0.03)], "graphite", 14, lv=1)
    joint(pen, (0.44, yd, 0.80), X, 0.062)
    # air vessel on three legs
    solid(pen, (vx, 0, vz), Y, [(0.10, 0.80), (vr * 0.7, 0.84), (vr, 0.98), (vr, 2.98), (vr * 0.7, 3.12), (0.10, 3.17)], "hull_shade", 24, lv=2)
    for y in (1.05, 1.95, 2.88):
        sleeve(pen, (vx, y, vz), Y, vr, 0.07, "graphite", lv=1, n=24)
    for k in range(3):
        a = 30 + 120 * k
        lx, lz = T.polar((vx, vz), vr * 0.98, a)
        pen.box((lx, (BASE - SINK + 1.14) / 2, lz), (0.09, 1.14 - BASE + SINK, 0.08), "graphite", (0, -a, 0), 0, lv=1)
        pen.box((lx, BASE + 0.006, lz), (0.13, 0.034, 0.13), "graphite_dark", (0, -a, 0), 0, lv=0)
    w = T.wall(b, (vx, 1.5, vz + vr * 0.985), Z)
    w.box((0, 0, 0), (0.17, 0.22, 0.03), "graphite", bevel=0, lv=0)
    w.box((0, 0.03, 0.012), (0.13, 0.05, 0.02), "hazard", bevel=0, lv=0)
    # over the check valve and the flow eye into the tank dome
    y = 3.88
    pipe(pen, [(vx, 3.1, vz), (vx, y, vz), (vx, y, tz), (tx, y, tz), (tx, 3.42, tz)], 0.085, "aqua", 0.2)
    joint(pen, (vx, 3.32, vz), Y, 0.085)
    cz = 1.06
    solid(pen, (vx, y, cz - 0.13), Z, [(0.10, 0), (0.15, 0.04), (0.15, 0.22), (0.10, 0.26)], "hull_dark", 16, lv=1)
    for s in (-1, 1):
        joint(pen, (vx, y, cz + s * 0.145), Z, 0.085, bolts=6)
    solid(pen, (vx, y + 0.10, cz), Y, [(0.08, 0), (0.08, 0.075), (0.05, 0.085)], "graphite", 12, lv=0)
    solid(pen, (vx - 0.12, y, cz), (-1, 0, 0), [(0.045, 0), (0.045, 0.055), (0.018, 0.06), (0.018, 0.075)], "graphite", 10, lv=0)
    ax = vx - 0.212
    lever = Pen(r.moving("Rueckschlagklappe", (ax, y, cz), b, "Turn", X, -38, "working", "weighted lever of the check valve is lifted by the flow"))
    solid(lever, (ax - 0.011, y, cz), X, [(0.034, 0), (0.034, 0.022)], "iron", 10, lv=0)
    beam(lever, (ax, y, cz), (ax, y - 0.02, cz + 0.30), 0.016, 0.03, "safety", lv=1)
    solid(lever, (ax - 0.045, y - 0.018, cz + 0.27), X, [(0.055, 0), (0.055, 0.09)], "graphite", 12, lv=1)
    T.flow_eye(r, "Durchflussrad", b, (1.44, y, tz), Z, 0.12, 0.13, 540, "flow eye in the discharge line: the paddle wheel turns with the water")
    for x in (1.24, 1.64):
        joint(pen, (x, y, tz), X, 0.085)
    solid(pen, (tx, 3.40, tz), Y, [(0.15, 0), (0.15, 0.10), (0.11, 0.12)], "graphite", 16, lv=1)
    pen.screws((tx, 3.5, tz), Y, 0.13, 8, 0.011)


# ------------------------------------------------------------------ day tank with the tall sight window, outlet (front right)
def tank(r, b):
    tx, tz, R = TANK
    pen = Pen(b)
    solid(pen, (tx, 0, tz), Y, [(0.30, 0.50), (R * 0.88, 0.62), (R, 0.74), (R, 3.02), (R * 0.93, 3.16), (R * 0.68, 3.32), (R * 0.32, 3.42)], "hull", 40, lv=2)
    for k in range(6):                                       # legs with foot plates
        a = 30 + 60 * k
        lx, lz = T.polar((tx, tz), R * 0.86, a)
        pen.box((lx, (BASE - SINK + 0.86) / 2, lz), (0.10, 0.86 - BASE + SINK, 0.12), "graphite", (0, -a, 0), 0.01, lv=1)
        pen.box((lx, BASE + 0.006, lz), (0.19, 0.035, 0.19), "graphite_dark", (0, -a, 0), 0, lv=0)
    if r.lod == 2:
        solid(pen, (tx, BASE - SINK, tz), Y, [(R * 0.8, 0), (R * 0.8, 0.5)], "graphite_dark", 24, lv=2)
    for y, w, col, lv in ((0.76, 0.09, "graphite", 1), (1.44, 0.05, "graphite", 0), (2.12, 0.05, "graphite", 0), (2.96, 0.09, "safety", 1)):
        shell(pen, (tx, y, tz), Y, [(R - 0.02, 0), (R + 0.022, 0), (R + 0.022, w), (R - 0.02, w)], col, 40, lv=lv)
    for k in range(11):                                      # stiffeners leave the window sector free
        a = 90 + 28 + (360 - 56) * k / 10
        for y0, y1 in ((0.88, 1.41), (1.52, 2.09), (2.20, 2.93))[:2 if k == 1 else 3]:       # the emblem sits on the second one
            x, z = T.polar((tx, tz), R + 0.004, a)
            pen.box((x, (y0 + y1) / 2, z), (0.04, y1 - y0, 0.035), "hull_shade", (0, -a, 0), 0, lv=0)
    # sight window over the whole height (PumpRig: Fuellstand), marker on a rail beside it (fill)
    y0, travel = 0.90, 1.95
    m = Matrix.Translation((tx, y0, tz + R + 0.035))
    water = r.part("Fuellstand", pivot=(tx, y0, tz + R + 0.035), parent=b)
    T.level_slot(b, water, m, travel, 0.115)
    for y in (1.2, 2.4):
        pen.box((tx, y, tz + R - 0.02), (0.22, 0.09, 0.10), "graphite", bevel=0, lv=1)
    fx, fz = tx + 0.245, tz + R + 0.07
    for y in (y0 - 0.07, y0 + travel + 0.07):
        pen.box((fx, y, fz - 0.05), (0.07, 0.035, 0.19), "graphite", bevel=0, lv=1)
    strut(pen, (fx, y0 - 0.08, fz), (fx, y0 + travel + 0.08, fz), 0.010, "chrome", lv=1, n=8)
    q = Pen(r.moving("Pegelschwimmer", (fx, y0, fz), b, "Slide", Y, travel, "fill", "marker on the rail beside the sight window rides at the water level"))
    shell(q, (fx, y0 - 0.045, fz), Y, [(0.014, 0), (0.034, 0.008), (0.034, 0.082), (0.014, 0.09)], "hazard", 12, lv=1)
    H.front_pen(q.p, fz).plate([(fx - 0.028, y0 + 0.018), (fx - 0.028, y0 - 0.018), (fx - 0.052, y0)], -0.008, 0.008, "red", 0, lv=0)
    # emblem on the left front, manhole on the dome, crown rail, ladder on the right
    n = Vector((math.cos(math.radians(142)), 0, math.sin(math.radians(142))))
    e = T.wall(b, (tx + n.x * R, 2.52, tz + n.z * R), n)
    solid(e, (0, 0, -0.05), Z, [(0.19, 0), (0.19, 0.075)], "graphite", 20, lv=1)
    drop = [(0.10 * math.sin(math.radians(t)), -0.03 - 0.10 * math.cos(math.radians(t))) for t in range(-110, 111, 20)] + [(0.0, 0.14)]
    e.plate(drop, 0.01, 0.04, "glow_water", 0, lv=1)
    mx, mz = tx + 0.36, tz - 0.30
    solid(pen, (mx, 3.14, mz), Y, [(0.17, 0), (0.17, 0.16), (0.205, 0.165), (0.205, 0.20), (0.15, 0.20), (0.14, 0.225)], "hull_dark", 18, lv=1)
    pen.screws((mx, 3.34, mz), Y, 0.178, 8, 0.012)
    pen.tube((mx - 0.07, 3.40, mz), (mx + 0.07, 3.40, mz), 0.010, "chrome", 6, chamfer=0, lv=0)
    for s in (-1, 1):
        strut(pen, (mx + s * 0.07, 3.34, mz), (mx + s * 0.07, 3.403, mz), 0.008, "chrome", lv=0)
    T.ladder(pen, (tx + R + 0.11, BASE, tz - 0.32), 3.55, 0.34, axis=X)
    for y in (1.1, 2.6):
        for s in (-1, 1):
            strut(pen, (tx + R + 0.11, y, tz - 0.32 + s * 0.17), (tx + R - 0.10, y, tz - 0.32 + s * 0.15), 0.014, "graphite", lv=0)
    # outlet: tank -> gate valve -> nozzle with flap (Port_Out)
    oy, oz = 1.2, 2.66
    pipe(pen, [(2.36, oy, tz + 0.5), (2.36, oy, oz), (2.86, oy, oz)], 0.075, "aqua", 0.12)
    T.gate_valve(r, b, "Auslassrad", (2.66, oy, oz), X, 0.075, 0.105, axis=Y, stem=0.10, color="safety",
                 moving=("Turn", Y, 300, "working", "outlet valve opens while water flows out"))
    solid(pen, (2.82, oy, oz), X, [(0.095, 0), (0.115, 0.02), (0.115, 0.06), (0.10, 0.075)], "graphite", 16, lv=1)
    shell(pen, (2.82, oy, oz), X, [(0.075, 0.05), (0.105, 0.05), (0.105, 0.09), (0.075, 0.09)], "glow_water", 16, lv=0)
    T.support(pen, (2.36, BASE, 2.47), (2.36, oy, 2.47), Z, 0.075)
    pen.box((2.875, oy + 0.135, oz), (0.05, 0.06, 0.05), "graphite", bevel=0, lv=0)
    hx = 2.93
    flap = Pen(r.moving("Auslassklappe", (hx, oy + 0.145, oz), b, "Turn", Z, 58, "working", "outlet flap swings up while water flows out"))
    flap.tube((hx, oy + 0.145, oz - 0.05), (hx, oy + 0.145, oz + 0.05), 0.012, "chrome", 6, chamfer=0, lv=0)
    solid(flap, (hx - 0.008, oy, oz), X, [(0.115, 0), (0.115, 0.014), (0.074, 0.014), (0.068, 0.024)], "safety", 16, lv=1)
    flap.box((hx + 0.003, oy + 0.10, oz), (0.012, 0.10, 0.05), "graphite", bevel=0, lv=0)
    for s in (-1, 1):
        pen.box((hx - 0.03, oy + 0.145, oz + s * 0.064), (0.09, 0.035, 0.012), "graphite", bevel=0, lv=0)
    pen.box((hx - 0.062, oy + 0.145, oz), (0.03, 0.045, 0.135), "graphite", bevel=0, lv=0)
    r.anchor("Port_Out", (3.3, 1.2, 2.72), b)
    # status lamp on its mast
    px, pz = 2.72, 0.55
    solid(pen, (px, BASE - SINK, pz), Y, [(0.13, 0), (0.13, SINK + 0.03), (0.07, SINK + 0.09)], "graphite", 12, lv=1)
    pen.tube((px, BASE, pz), (px, 4.0, pz), 0.045, "hull_dark", 10, chamfer=0, lv=2)
    for y in (1.0, 2.6):
        sleeve(pen, (px, y, pz), Y, 0.045, 0.07, "safety", lv=0)
    pen.box((px - 0.10, 3.4, pz + 0.0), (0.16, 0.045, 0.045), "graphite", bevel=0, lv=0)
    pen.box((px - 0.22, 3.38, pz), (0.14, 0.09, 0.12), "graphite", bevel=0.01, lv=0)                          # flood light on the mast
    pen.box((px - 0.29, 3.375, pz), (0.016, 0.07, 0.10), "glow_warm", bevel=0, lv=0)
    T.status_lamp(r, b, (px, 4.2, pz))


# ------------------------------------------------------------------ front valve line (PumpRig: Ventilrad0/1) and console
def valves(r, b):
    pen = Pen(b)
    y, z = 0.62, 2.52
    pipe(pen, [(-1.42, y, SZ + 0.3), (-1.42, y, z), (-0.02, y, z), (-0.02, y, SZ + 0.3)], 0.06, "aqua_dark", 0.13)
    for x in (-1.42, -0.02):
        joint(pen, (x, y, SZ + 0.50), Z, 0.06)
    for i, x in enumerate((-1.08, -0.36)):
        T.gate_valve(r, b, f"Ventilrad{i}", (x, y, z), X, 0.06, 0.17, stem=0.06, color="red" if i == 0 else "safety")
    for x in (-1.26, -0.16):
        T.support(pen, (x, BASE, z), (x, y, z), X, 0.06, lv=1, width=0.05)
    T.flow_eye(r, "Schauglas", b, (-0.72, y, z), Z, 0.085, 0.10, 420, "flow eye in the test line: the paddle wheel turns with the water")
    T.console(r, b, (0.95, 1.05, 2.7), BASE, width=0.78)


# ------------------------------------------------------------------ booster turbine (rear right)
def turbine(r, b):
    tx, tz = TURB
    pen = Pen(b)
    solid(pen, (tx, BASE - SINK, tz), Y, [(0.46, 0), (0.46, SINK + 0.05), (0.36, SINK + 0.08), (0.34, SINK + 0.2)], "graphite", 28, lv=1)
    pen.screws((tx, BASE + 0.05, tz), Y, 0.42, 10, 0.014)
    # spiral casing: a tube that grows round the axis and runs out towards the tank
    n = (22, 12, 7)[r.lod]
    pts, rads = [], []
    for k in range(n + 1):
        t = k / n
        a = math.radians(-20 - 290 * (1 - t))
        rad = 0.10 + 0.085 * t
        pts.append(Vector((tx + math.cos(a) * 0.33, 0.95, tz + math.sin(a) * 0.33)))
        rads.append(rad)
    rings = []
    count = (12, 8, 6)[r.lod]
    for k, (p, rad) in enumerate(zip(pts, rads)):
        d = Vector((p.x - tx, 0, p.z - tz)).normalized()
        rings.append([tuple(p + d * math.cos(2 * math.pi * i / count) * rad + Vector((0, math.sin(2 * math.pi * i / count) * rad, 0))) for i in range(count)])
    pen.put(K.geo_loft(rings), pen.m, "aqua", lv=2)
    end, out = pts[-1], (pts[-1] - pts[-2]).normalized()
    pipe(pen, [tuple(end - out * 0.06), tuple(end + out * 0.24), (tx, 0.95, -0.5), (tx, 0.95, TANK[1] - 0.42)], 0.105, "aqua", 0.16)
    joint(pen, (tx, 0.95, 0.42), Z, 0.105, bolts=6)
    solid(pen, (tx, 0, tz), Y, [(0.33, 0.36), (0.30, 0.74), (0.30, 1.12), (0.34, 1.18), (0.34, 1.22)], "hull_dark", 28, lv=2)
    for k in range(8):
        a = 45 * k
        x, z = T.polar((tx, tz), 0.36, a)
        pen.box((x, 0.55, z), (0.12, 0.42, 0.024), "graphite", (0, -a, 0), 0, lv=0)
    # bell mouth: guard ring on struts, the rotor runs open inside it
    solid(pen, (tx, 1.19, tz), Y, [(0.47, 0), (0.50, 0.02), (0.50, 0.05), (0.47, 0.06)], "graphite", 32, lv=1)
    shell(pen, (tx, 1.42, tz), Y, [(0.475, 0), (0.525, 0), (0.55, 0.03), (0.55, 0.12), (0.525, 0.15), (0.475, 0.15)], "safety", 32, lv=2)
    shell(pen, (tx, 1.475, tz), Y, [(0.54, 0), (0.558, 0), (0.558, 0.04), (0.54, 0.04)], "glow_water", 32, lv=0)
    for k in range(8):
        x, z = T.polar((tx, tz), 0.49, 22.5 + 45 * k)
        strut(pen, (x, 1.21, z), (x, 1.45, z), 0.018, "iron", lv=1)
    pen.tube((tx, 1.2, tz), (tx, 1.285, tz), 0.05, "chrome", 12, chamfer=0, lv=0)
    y = 1.43
    q = Pen(r.part("Turbine0", pivot=(tx, y, tz), parent=b))
    solid(q, (tx, 1.292, tz), Y, [(0.11, 0), (0.13, 0.03), (0.13, 0.22), (0.10, 0.31), (0.05, 0.37)], "hull", 18, lv=1)
    solid(q, (tx, 1.65, tz), Y, [(0.03, 0), (0.03, 0.03), (0.012, 0.045)], "glow_water", 10, lv=0)
    for k in range(9):
        f = q.sub(Matrix.Translation((tx, y, tz)) @ Matrix.Rotation(math.radians(40 * k), 4, 'Y') @ T.axis_frame((0, 0, 0), Y))
        secs = []
        for rr, half, turn in ((0.10, 0.075, 46), (0.27, 0.095, 34), (0.45, 0.10, 24)):
            t = math.radians(turn)
            du, dw, nu, nw = math.cos(t) * half, math.sin(t) * half, -math.sin(t) * 0.008, math.cos(t) * 0.008
            secs.append([(rr, -du - nu, dw - nw), (rr, du - nu, -dw - nw), (rr, du + nu, -dw + nw), (rr, -du + nu, dw + nw)])
        f.loft(secs, "hull_shade" if k % 3 else "safety", 0, lv=1)
    if r.lod == 2:
        solid(q, (tx, y - 0.02, tz), Y, [(0.44, 0), (0.44, 0.04)], "hull_shade", 16, lv=2)


# ------------------------------------------------------------------ radiator (rear left)
def radiator(r, b):
    pen = Pen(b)
    (x0, x1), (z0, z1), y1 = RAD_X, RAD_Z, RAD_TOP
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    pen.box((cx, (BASE - 0.008 + y1) / 2, cz), (x1 - x0 - 0.10, y1 - BASE + 0.008, z1 - z0 - 0.08), "graphite_dark", bevel=0, lv=2)
    for z in (z0 + 0.04, z1 - 0.04):                         # corner posts and frames
        for x in (x0 + 0.04, x1 - 0.04):
            pen.box((x, (BASE - SINK + y1 + 0.02) / 2, z), (0.08, y1 + 0.02 - BASE + SINK, 0.08), "graphite", bevel=0.01, lv=1)
    pen.box((cx, BASE + 0.06, cz), (x1 - x0 + 0.01, 0.13, z1 - z0 + 0.01), "graphite", bevel=0.012, lv=1)
    pen.box((cx, y1 + 0.005, cz), (x1 - x0 + 0.012, 0.10, z1 - z0 + 0.012), "hull_dark", bevel=0.015, lv=2)
    # tube bundle behind the louvres (left) and open cooling fins on the inner side (right)
    for k in range(9):
        y = BASE + 0.21 + k * 0.103
        pen.box((x1 - 0.05, y, cz), (0.05, 0.022, z1 - z0 - 0.14), "iron", bevel=0, lv=0)
        strut(pen, (x0 + 0.05, y, z0 + 0.06), (x0 + 0.05, y, z1 - 0.06), 0.016, "brass", lv=0)
    for s in (-1, 1):
        f = T.wall(b, (cx, 0, cz + s * ((z1 - z0) / 2 - 0.04)), (0, 0, s))
        f.span((-0.33, 0.33), (0.46, 1.28), (-SINK, 0.03), "hull_shade", 0.008, lv=1)
        T.stripes(f, (-0.28, 0.28), (0.52, 0.60), 0.03, 6, lv=0)
        for k in range(4):
            f.span((-0.25, 0.25), (0.75 + k * 0.1, 0.80 + k * 0.1), (0.02, 0.037), "graphite_dark", 0, lv=0)
    for k in range(4):
        y = 0.52 + k * 0.22
        c = (x0 - 0.07, y, cz)
        q = Pen(r.moving(f"Kuehlklappe{k}", c, b, "Turn", Z, 35, "working", "radiator louvre opens while the engine works"))
        q.box((c[0], y, cz), (0.016, 0.20, z1 - z0 - 0.22), "hull_shade", bevel=0, lv=1)
        q.box((c[0], y, cz), (0.026, 0.03, z1 - z0 - 0.23), "graphite", bevel=0, lv=0)
        q.tube((c[0], y, z0 + 0.085), (c[0], y, z1 - 0.085), 0.017, "chrome", 6, chamfer=0, lv=0)
        for zz in (z0 + 0.045, z1 - 0.045):                  # bearing lugs with a free bore side: the axle ends between them
            pen.box((x0 - 0.035, y, zz), (0.10, 0.05, 0.05), "graphite", bevel=0, lv=0)
    for i, fz in enumerate((cz - 0.46, cz + 0.46)):
        top = y1 + 0.055
        shell(pen, (cx, top - 0.02, fz), Y, [(0.355, 0), (0.41, 0), (0.41, 0.06), (0.385, 0.19), (0.355, 0.19)], "graphite", 24, lv=1)
        shell(pen, (cx, top + 0.135, fz), Y, [(0.375, 0), (0.402, 0), (0.402, 0.025), (0.375, 0.025)], "safety", 24, lv=0)
        solid(pen, (cx, top - 0.01, fz), Y, [(0.07, 0), (0.07, 0.03), (0.05, 0.04)], "graphite", 12, lv=0)
        fan = r.part(f"Kuehlluefter{i}", pivot=(cx, top + 0.09, fz), parent=b)
        q = Pen(fan)
        solid(q, (cx, top + 0.04, fz), Y, [(0.065, 0), (0.065, 0.07), (0.04, 0.10)], "safety", 12, lv=1)
        for k in range(7):
            f = q.sub(Matrix.Translation((cx, top + 0.075, fz)) @ Matrix.Rotation(math.radians(360 * k / 7), 4, 'Y') @ T.axis_frame((0, 0, 0), Y))
            secs = []
            for rr, half, turn in ((0.05, 0.035, 38), (0.2, 0.075, 24), (0.335, 0.085, 15)):
                t = math.radians(turn)
                du, dw, nu, nw = math.cos(t) * half, math.sin(t) * half, -math.sin(t) * 0.005, math.cos(t) * 0.005
                secs.append([(rr, -du - nu, dw - nw), (rr, du - nu, -dw - nw), (rr, du + nu, -dw + nw), (rr, -du + nu, dw + nw)])
            f.loft(secs, "hull_shade", 0, lv=1)
        for k in range(3):                                   # finger guard above the blades
            torus_y = top + 0.158
            T.torus(pen, (cx, torus_y, fz), Y, 0.10 + 0.09 * k, 0.006, "iron", 20, 4, lv=0)
        for k in range(2):
            (xa, za), (xb, zb) = T.polar((cx, fz), 0.375, 45 + 90 * k), T.polar((cx, fz), 0.375, 225 + 90 * k)
            strut(pen, (xa, top + 0.158, za), (xb, top + 0.158, zb), (0.0095, 0.012)[k], "iron", lv=0)
    # coolant hoses to the cabin
    for x, y, rad in ((-2.18, 0.62, 0.045), (-2.32, 0.98, 0.036)):
        pipe(pen, [(x, y, z1 - 0.08), (x, y, CABIN[2] + 0.08)], rad, "hose", lv=1, n=10)
        for z in (z1 + 0.02, CABIN[2] - 0.02):
            sleeve(pen, (x, y, z), Z, rad, 0.05, "iron", lv=0)


def colliders(r):
    ox, oz = TA
    r.collider("Sockel", (0, 0.12, 0), (5.9, 0.24, 5.9))
    r.collider("Turm", (ox, 4.7, oz), (1.4, 9.0, 1.4))
    r.collider("Schacht", (ox, 0.75, -1.45), (3.7, 1.1, 3.1))
    r.collider("Aufzug", (0.2, 1.3, -0.55), (0.75, 2.2, 0.75))
    r.collider("Haus", (-1.12, 1.6, 1.36), (3.46, 2.75, 2.0))
    r.collider("Maschine", (-0.95, 4.1, 0.85), (3.4, 2.4, 1.5))
    r.collider("Lager", (1.0, 1.8, 0.85), (0.7, 3.2, 1.75))
    r.collider("Tank", (1.95, 1.85, 1.5), (1.9, 3.3, 1.9))
    r.collider("Glas", (2.05, 1.9, 2.42), (0.5, 2.3, 0.3))
    r.collider("Auslass", (2.65, 0.92, 2.55), (0.6, 1.36, 0.6))
    r.collider("Pult", (0.95, 1.05, 2.48), (0.85, 1.6, 0.66))
    r.collider("Ventile", (-0.72, 0.62, 2.5), (1.7, 0.75, 0.6))
    r.collider("Turbine", (2.4, 1.0, -0.75), (1.2, 1.7, 2.9))
    r.collider("Leitung", (1.2, 0.45, 0.2), (2.6, 0.5, 0.4))
    r.collider("Kuehler", (-2.4, 0.95, -1.05), (1.1, 1.5, 2.9))
    r.collider("Lampe", (2.72, 1.9, 0.55), (0.3, 3.3, 0.3))


def build(r):
    b = r.part("Rumpf")
    plinth(r, b)
    derrick(r, b)
    jib(r, b)
    cabin(r, b)
    engine(r, b)
    shed(r, b)
    pipework(r, b)
    tank(r, b)
    valves(r, b)
    turbine(r, b)
    radiator(r, b)
    colliders(r)
