"""g08 Schwimmpumpe (Building_FloatPump): pump raft, 6 x 6 m, floats on the lake and sinks with it. Designed anew for the clean mesh pass
(#315-#322).

CONCEPT
Silhouette  A work raft: two steel pontoons with raked bows, dark below the water line, tyre fenders and draught marks; on the deck a lattice
            tower over the well in the middle (turbine column), left a triplex crank engine between cast frames with a flywheel outside,
            right a framed box tank whose windows show the water, at the stern the hose reel, a davit with the anchor and a beacon mast.
            In front a boarding stair down to the water and a folding gangway: this is where the crew comes aboard.
Function    strainer basket below the raft -> turbine column with guide vanes -> suction header -> triplex engine -> valve block -> flow
            window -> tank -> valve -> Port_Out; the tractor beam starts at the emitter mast.
Materials   worn steel, pontoons in faded warning paint with a petrol boot top, orange for what moves or is touched, brass fittings, cyan
            operating light, glowing water in the tank and behind the guide vanes.
State       from 15 m: rotor on the tower, flywheel and beacon = running; water in the tank windows and pointer = fill; outriggers folded up =
            afloat, turned down with the hose run off the reel = aground, the water body is empty.

ANIMATIONS
PumpRig     Turbine0 (rotor on the column), Schwungrad0 with crankshaft, Kolben0..2, Pleuel0..2, Regler, Reglerarm0/1, Zeiger0 pressure, Zeiger1 tank,
            Zeiger2 speed, Ventilrad0, Fuellstand, Stelze0..3 (swing down outside the deck when aground), Schlauchtrommel, Warnleuchte.
working     Propeller0/1 hold the position, Saugkorb, Lamelle0..5 open the guide vanes, Durchflussrad, Emitterring1, Fahrhebel, Haken (lowers the anchor)
reach       Kipphebel0..2, Schlauchfuehrung (lays the hose, carries its hanging end), Davit
fill        Pegelschwimmer      power  Emitterring0, Schirm, Schrankluefter      always  Windmesser, Radar
door        Wartungsluke, Gangway (folds down when somebody comes near)

Unity space, metres, origin = footprint centre at the foot of the pontoons, +z = operating side; water line at y 0.35 (PumpRules.FloatDraft).
"""
import math

from mathutils import Matrix, Vector

import g07_teile as T
import g_hilfe_pumpe as H
from g07_teile import NX, NY, NZ, X, Y, Z, Form, across, facing, front, plan

NAME = "Building_FloatPump"
DESCRIPTION = ("Schwimmpumpe 6 x 6 m: Arbeitsfloss auf zwei Stahlpontons mit Strahlrudern und Reifenfendern, Gitterturm ueber der Turbinensaeule mit "
               "Leitschaufeln und Saugkorb, offene Dreizylinder-Maschine zwischen Gussrahmen, Kastentank mit Sichtfenstern, Schlauchtrommel mit "
               "Fuehrung, vier klappbare Stelzen, Davit mit Anker, Einstiegstreppe und Klappgangway, Strahl-Emitter, Warnmast mit Radar, Pult.")
SIZE = 6.0
FOOTPRINT = (6.0, 6.0)
HEIGHT = 3.8
LEVELS = 2
PARTS = ("Turbine0", "Kolben0", "Kolben1", "Kolben2", "Schlauchtrommel", "Warnleuchte", "Stelze0", "Stelze1", "Stelze2", "Stelze3",
         "Zeiger0", "Ventilrad0", "Fuellstand", "Emitter")
ANCHORS = ("Saugpunkt",)
RIG = {"crank": 0.14, "rod": 0.6}
AO_REACH = 0.35
BUDGET = (53000, 18550, 4240)

F = 1.33                          # deck top
POST = F - 0.02
WATER = 0.35                      # PumpRules.FloatDraft
PX, PW = 2.15, 0.6                # pontoon axis and half width
HW, HD = 2.6, 2.45                # half deck
SH = (1.77, 0.95)                 # crankshaft y, z
XS = (-1.8, -1.3, -0.8)           # cylinders
FLY = (-2.29, 0.4, 0.13)          # flywheel x, radius, width
BEAR = (-2.09, -1.55, -1.05, -0.52)
TABLE = (2.665, 2.735)
HEAD_Y = 2.95                     # suction header and valve block
WELL = (0.0, -0.45)               # turbine column x, z
TANK = (0.92, 2.12, -1.9, 0.52)   # box tank x0, x1, z0, z1
REEL = (-0.15, 2.0, -2.0)         # hose reel pivot (axis x)
LEGS = ((-1.15, 2.6), (1.15, 2.6), (-1.15, -2.6), (1.15, -2.6))
LEG_Y = 1.3
DAVIT = (-1.95, 2.62, -2.12)

CLEAR = (
    ("operator in front of the console", (-0.5, 1.45, 2.2), (0.5, 3.0, 2.45), ()),
    ("way from the gangway to the console", (0.62, 1.45, 1.75), (1.5, 3.0, 2.25), ()),
)
UNCOVERED_OK = ("Stelze0", "Stelze1", "Stelze2", "Stelze3", "Gangway", "Haken")

AUDIT_MOVES = T.crank_moves(3, RIG["crank"], RIG["rod"]) + (
    ("Turbine0", "spin", Y, 0, 360),
    ("Regler", "spin", Y, 0, 360),
    ("Reglerarm0", "turn", Z, -46, 0),
    ("Reglerarm1", "turn", Z, 0, 46),
    ("Warnleuchte", "spin", Y, 0, 360),
    ("Ventilrad0", "spin", Z, 0, 300),
    ("Zeiger0", "turn", Z, -124, 124),
    ("Zeiger1", "turn", Z, -124, 124),
    ("Zeiger2", "turn", Z, -124, 124),
    ("Fuellstand", "stretch", Y, 0.02, 1.0),
    ("Stelze0", "turn", X, 0, 180),
    ("Stelze1", "turn", X, 0, 180),
    ("Stelze2", "turn", X, -180, 0),
    ("Stelze3", "turn", X, -180, 0),
    ("Schlauchtrommel", "turn", X, -223, 3),
)
RUN = {"power": 1, "working": 1, "swing": 0.7, "fill": 0.6, "door": 1}
MOVERS = ("Schwungrad0", "Kolben0", "Kolben1", "Kolben2", "Pleuel0", "Pleuel1", "Pleuel2")
AUDIT_GROUPS = (
    {"name": "Kurbeltrieb", "parts": MOVERS, "poses": tuple(T.pose(RIG, f"kurbel{a}", crank=a) for a in range(0, 360, 30))},
    {"name": "Betrieb", "parts": MOVERS + ("Turbine0", "Regler", "Reglerarm0", "Reglerarm1", "Davit", "Haken", "Schlauchfuehrung", "Schlauchtrommel", "Gangway",
                                           "Stelze0", "Stelze1", "Stelze2", "Stelze3"),
     "poses": (T.pose(RIG, "schwimmt", RUN, 0.4, crank=70, fill=0.6), T.pose(RIG, "gegenschwung", {**RUN, "swing": -1}, 0.9, crank=250, fill=1.0),
               T.pose(RIG, "setzt_auf", {**RUN, "swing": 1}, 0.2, crank=20, fill=0.3, legs=0.5), T.pose(RIG, "steht", {**RUN, "swing": -1}, 0.2, crank=20, fill=0.3, legs=1.0))},
)
AUDIT_ALLOW = T.CRANK_ALLOW

VIEWS = (
    ("vorne", (7.6, 4.8, 9.2), (0.0, 1.75, 0.0), 34, (0.0, F, 2.36, 180)),
    ("hinten", (-7.4, 4.8, -9.2), (0.0, 1.7, -0.2), 34, None),
    ("links", (-9.6, 3.4, 4.4), (0.0, 1.75, 0.0), 33, (0.0, F, 2.36, 180)),
    ("rechts", (10.4, 3.4, -3.2), (0.0, 1.75, 0.0), 32, None),
    ("oben", (3.4, 11.6, 5.8), (0.0, 1.3, 0.0), 36, None),
    ("nah_maschine", (-4.4, 3.5, 3.6), (-1.35, 2.35, 0.9), 40, None),
    ("nah_vorn", (1.9, 3.5, 5.2), (0.2, 2.1, 1.0), 44, None),
    ("nah_heck", (-1.8, 3.3, -5.4), (-0.3, 1.9, -1.8), 44, None),
    ("nah_rechts", (5.2, 2.9, 3.0), (1.6, 1.95, 0.1), 44, None),
    ("unten", (4.8, 0.5, -6.4), (0.0, 0.7, -0.6), 36, None),
)
WORK_VIEWS = (
    ("vorne", (7.6, 4.8, 9.2), (0.0, 1.6, 0.3), 36, None),
    ("hinten", (-7.4, 4.8, -9.2), (0.0, 1.5, -0.4), 36, None),
    ("nah_maschine", (-4.4, 3.5, 3.6), (-1.35, 2.35, 0.9), 40, None),
)
WORK = RUN
WORK_SECONDS = 0.6

H.register(NAME, RIG, water=[(-40.0, 40.0, -40.0, 40.0, WATER)], pose=lambda r: H.rig_pose(r, RIG, crank=70.0, fill=0.6, legs=1.0))


# ------------------------------------------------------------------ raft: pontoons, deck, stair, gangway
def pontoon(f, s):
    x = s * PX

    def ribs(grow, y1, rows):
        """Closed hull: cross sections (z, how far the keel is lifted, share of the width, height of the chine) from stern to bow."""
        out = []
        for z, lift, w, chine in rows:
            g = grow
            pts = [(-0.3 * w - g * 0.4, lift - g if lift > 0.01 else 0.0), (0.3 * w + g * 0.4, lift - g if lift > 0.01 else 0.0), (PW * w + g, chine - g * 0.6),
                   (PW * w + g, y1), (-PW * w - g, y1), (-PW * w - g, chine - g * 0.6)]
            out.append([(x + u, v, z + (g if z > 0 else -g)) for u, v in pts])
        return out
    rows = ((-2.62, 0.5, 0.82, 0.62), (-2.2, 0.0, 1.0, 0.27), (2.05, 0.0, 1.0, 0.27), (2.72, 0.56, 0.7, 0.68))
    f.loft(ribs(0.0, 1.1, rows), "pontoon", 0.0, lv=2)
    if f.lod < 2:
        f.loft(ribs(0.02, 0.45, ((-2.397, 0.235, 0.9154, 0.4345), (-2.2, 0.0, 1.0, 0.27), (2.05, 0.0, 1.0, 0.27), (2.319, 0.2246, 0.8797, 0.4345))), "petrol_dark", 0.0, lv=1)
    o = s                                               # outboard side
    side = across(f.p, x + o * PW)
    if s < 0:
        side = Form(f.p, T.bone_frame((x - PW, 0, 0), Z, Y, NX))
    side.span((-2.18, 2.0), (0.9, 0.98), (-0.02, 0.05), "graphite", lv=1)           # rubbing strake
    for z in (-1.95, -0.65, 0.65, 1.85):                                           # frames of the hull
        side.span((z - 0.035, z + 0.035), (0.46, 0.89), (-0.02, 0.018), "pontoon_dark", lv=0)
    for z in (-1.3, 0.0, 1.25):                                                    # tyre fenders on chains
        c = (x + o * (PW + 0.058), 0.6, z)
        f.torus(c, X, 0.18, 0.07, "hose", (20, 12, 8)[f.lod], 8, lv=1)
        for d in (-0.1, 0.1):
            f.torn(((c[0], 0.73, z + d * 0.6), (c[0] - o * 0.01, 1.12, z + d)), 0.016, "iron", 7)
    f.tube((x - 0.4, 1.0, 2.66), (x + 0.4, 1.0, 2.66), 0.075, "hose", 10, lv=1)
    for d in (-0.26, 0.26):
        f.ring((x + d, 1.0, 2.66), X, 0.06, 0.088, -0.02, 0.02, "graphite", 10)
    # inspection covers on the inner side, draught marks at the bow
    inner = Form(f.p, T.bone_frame((x - o * PW, 0, 0), Z, Y, (-o, 0, 0)))
    for z in (-1.3, 1.25):
        inner.lathe((z, 0.75, -0.012), Z, [(0.13, 0), (0.13, 0.03), (0.1, 0.038)], "pontoon_dark", 14)
        inner.screws((z, 0.75, 0.022), Z, 0.115, 6, 0.012)
    for k in range(5):
        side.span((1.62, 1.62 + (0.12 if k % 2 == 0 else 0.07)), (0.5 + 0.07 * k, 0.525 + 0.07 * k), (-0.01, 0.007), "hull")


def raft(r, b):
    f, p = Form(b), plan(b)
    for s in (-1, 1):
        pontoon(f, s)
    p.plate(T.cut_rect(-HW, HW, -HD, HD, 0.32), 1.06, F - 0.04, "graphite", 0.02, lv=2)
    p.plate(T.cut_rect(-HW + 0.05, HW - 0.05, -HD + 0.05, HD - 0.05, 0.3), F - 0.06, F - 0.012, "graphite_dark", lv=2)
    us, vs = (-2.54, -1.68, -0.84, 0.0, 0.84, 1.68, 2.54), (-2.39, -1.5, -0.4, 0.55, 1.5, 2.39)
    for i in range(6):
        for j in range(5):
            c = {(0, 0): "a", (5, 0): "b", (5, 4): "c", (0, 4): "d"}.get((i, j), "")
            p.plate(T.cut_rect(us[i] + 0.009, us[i + 1] - 0.009, vs[j] + 0.009, vs[j + 1] - 0.009, 0.28 if c else 0, c), F - 0.03, F, "floor" if (i + j) % 2 else "floor_dark", lv=1)
    # edges: warning bands front and back, light strips on the sides
    for z, d in ((HD, Z), (-HD, NZ)):
        g = facing(b, (0, 0, z), d)
        for u in ((-2.2, -1.4), (1.4, 2.2)):
            T.hazard_edge(g, u, (1.12, 1.24), (-0.014, 0.014), 6)
    for s in (-1, 1):
        g = facing(b, (s * HW, 0, 0), (s, 0, 0))
        for k in range(5):
            g.glow((-1.86 + k * 0.84, -1.5 + k * 0.84), (1.16, 1.2), (-0.012, 0.014), lv=0 if k % 2 else 1)
    # beams between the pontoons
    for z in (-1.9, 0.75, 1.75):
        f.girder((-1.6, 0.94, z), (1.6, 0.94, z), Y, 0.26, 0.16, "hull_dark", 0.024, 0.026, lv=1)
    for s in (-1, 1):
        f.tube((s * 1.6, 0.62, 1.75), (s * 0.9, 1.08, 1.75), 0.035, "hull_dark", lv=0)
        f.tube((s * 1.6, 0.62, -1.9), (s * 0.9, 1.08, -1.9), 0.035, "hull_dark", lv=0)
    # ---- boarding stair down to the water
    for s in (-1, 1):
        a = across(b, s * 0.45)
        a.plate([(2.4, 1.085), (2.4, 1.28), (2.5, 1.28), (3.03, 0.46), (3.03, 0.3), (2.94, 0.3)], -0.02, 0.02, "graphite", 0.006, lv=2)
        f.line([(s * 0.45, 1.24, 2.5), (s * 0.45, 2.1, 2.5), (s * 0.45, 1.26, 3.0), (s * 0.45, 0.42, 3.0)], 0.02, "safety", 0.12, 7, 1)
    for k in range(3):
        y, z = 1.05 - 0.3 * k, 2.56 + 0.19 * k
        f.span((-0.44, 0.44), (y - 0.035, y), (z - 0.095, z + 0.095), "floor", lv=2)
        f.span((-0.42, 0.42), (y - 0.045, y + 0.006), (z + 0.08, z + 0.104), "hazard", lv=1)
    # ---- folding gangway: stands upright at the edge, folds out over the water when somebody comes near
    gx, gz = 1.82, 2.58
    for s in (-1, 1):
        across(b, gx + s * 0.33).plate([(2.4, 1.1), (2.4, 1.3), (2.6, 1.42), (2.64, 1.36), (2.64, 1.3), (2.52, 1.1)], -0.02, 0.02, "graphite", lv=1)
        f.tube((gx + s * 0.29, 1.36, gz), (gx + s * 0.352, 1.36, gz), 0.03, "iron")
    q = r.moving("Gangway", (gx, 1.36, gz), b, "Turn", X, 82, "door", "gangway folds out over the water when somebody comes near, upright otherwise")
    g = front(q, gz).shift(gx, 1.36)
    g.tube((-0.285, 0, 0), (0.285, 0, 0), 0.024, "chrome", lv=0)
    for s in (-1, 1):
        g.span((s * 0.25 - 0.022, s * 0.25 + 0.022), (-0.03, 1.55), (-0.045, 0.04), "safety", lv=2)
    g.span((-0.24, 0.24), (0.04, 1.54), (-0.018, 0.004), "floor", lv=2)
    for k in range(9):
        g.span((-0.235, 0.235), (0.16 + 0.155 * k, 0.185 + 0.155 * k), (-0.03, -0.012), "hull_dark", lv=0)
    for k in range(3):
        g.span((-0.235, 0.235), (0.2 + 0.52 * k, 0.24 + 0.52 * k), (-0.004, 0.026), "graphite", lv=0)
    g.tube((-0.27, 1.55, 0), (0.27, 1.55, 0), 0.03, "hose", lv=0)


# ------------------------------------------------------------------ outriggers, thrusters, mooring
def outriggers(r, b):
    f = Form(b)
    for i, (x, z) in enumerate(LEGS):
        s = 1 if z > 0 else -1
        d = (0, 0, s)
        g = facing(b, (x, 0, s * HD), d)
        g.span((-0.17, 0.17), (1.09, 1.31), (-0.012, 0.03), "graphite", lv=1)
        for e in (-1, 1):
            across(b, x + e * 0.13).plate([(s * (HD + 0.01), 1.12), (s * (HD + 0.01), 1.42), (s * (HD + 0.2), 1.38), (s * (HD + 0.23), LEG_Y), (s * (HD + 0.2), 1.22)],
                                          -0.022, 0.022, "safety", lv=1)
            f.tube((x + e * 0.14, LEG_Y, z), (x + e * 0.182, LEG_Y, z), 0.036, "iron")
            g.screw((e * 0.075, 1.15, 0.03), Z, 0.018)
        p = r.part(f"Stelze{i}", pivot=(x, LEG_Y, z), parent=b)
        q = Form(p)
        q.tube((x - 0.1, LEG_Y, z), (x + 0.1, LEG_Y, z), 0.06, "graphite", lv=1)
        q.span((x - 0.062, x + 0.062), (LEG_Y + 0.02, 2.05), (z - 0.062, z + 0.062), "pontoon", lv=2)
        for y in (1.52, 1.92):
            q.span((x - 0.074, x + 0.074), (y - 0.03, y + 0.03), (z - 0.074, z + 0.074), "graphite" if y < 1.7 else "safety", lv=0)
        q.tube((x, 1.98, z), (x, 2.54, z), 0.042, "chrome", lv=2)
        q.lathe((x, 2.44, z), Y, [(0.05, 0), (0.075, 0.03), (0.075, 0.07), (0.15, 0.1), (0.15, 0.158)], "graphite", (14, 9, 6)[r.lod], lv=2)
        for e in (-1, 1):
            q.tube((x + e * 0.084, 1.5, z), (x + e * 0.084, 2.46, z), 0.013, "iron", 6)
            q.span((x + e * 0.066 - 0.02, x + e * 0.066 + 0.02), (1.94, 1.99), (z - 0.02, z + 0.02), "iron")


def thrusters(r, b):
    f = Form(b)
    for i, s in enumerate((-1, 1)):
        x, y, z = s * PX, 0.3, -2.86
        f.lathe((x, y, -2.36), NZ, [(0.12, 0), (0.12, 0.29), (0.055, 0.39), (0.055, 0.43)], "graphite", lv=1)
        f.ring((x, y, z), Z, 0.215, 0.25, -0.12, 0.08, "safety", (24, 14, 8)[r.lod], lv=1)
        for k in range(3):
            a = math.radians(90 + 120 * k)
            f.strut((x + 0.04 * math.cos(a), y + 0.04 * math.sin(a), -2.768), (x + 0.23 * math.cos(a), y + 0.23 * math.sin(a), -2.768), 0.045, 0.014, "graphite", up=Z, lv=0)
        p = r.moving(f"Propeller{i}", (x, y, z), b, "Spin", Z, -540 if i == 0 else 540, "working", "thruster holds the raft in place while it pumps")
        Form(p).rotor((x, y, z - 0.01), NZ, 0.195, 4, 0.048, 0.09, "brass", "graphite", (55, 32), (0.36, 0.6), lv=1)


def mooring(r, b):
    f = Form(b)
    for x, z in ((-2.3, -2.12), (1.9, -2.14), (-2.33, 2.16), (2.34, 1.78)):
        T.bollard(f, (x, F, z), 0.24, 0.05)
    # line from the stern bollard over the edge to the eye of the pontoon
    for s in (-1,):
        f.line([(s * 2.32, F + 0.1, -2.1), (s * 2.42, F + 0.07, -2.0), (s * 2.63, F + 0.03, -1.86), (s * 2.66, 1.1, -1.72), (s * 2.79, 0.8, -1.52)], 0.018, "wood", 0.08, 6)
        f.torus((s * 2.79, 0.8, -1.52), Z, 0.036, 0.012, "iron", 10, 5)
        f.span((s * 2.77 - 0.03, s * 2.77 + 0.03), (0.73, 0.775), (-1.535, -1.505), "iron")
    # ---- davit with the anchor
    x, y, z = DAVIT
    f.span((x - 0.15, x + 0.15), (F - 0.012, F + 0.035), (z - 0.15, z + 0.15), "graphite_dark", lv=0)
    f.tube((x, POST, z), (x, y - 0.02, z), 0.062, "graphite", lv=2)
    f.ring((x, y - 0.12, z), Y, 0.05, 0.095, 0, 0.09, "iron", lv=0)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        f.strut((x + 0.05 * math.cos(a), F + 0.2, z + 0.05 * math.sin(a)), (x + 0.125 * math.cos(a), F + 0.02, z + 0.125 * math.sin(a)), 0.02, 0.05, "graphite", up=(-math.sin(a), 0, math.cos(a)))
    d = r.moving("Davit", (x, y, z), b, "Turn", Y, 25, "swing", "davit swings slowly with the anchor")
    q = Form(d)
    q.lathe((x, y - 0.015, z), Y, [(0.085, 0), (0.085, 0.16), (0.06, 0.2)], "safety", lv=1)
    end = -2.86
    q.girder((x, y + 0.1, z + 0.18), (x, y + 0.1, end - 0.03), Y, 0.11, 0.08, "safety", 0.016, 0.018, lv=2)
    q.tube((x, y + 0.02, z - 0.05), (x, y + 0.36, z), 0.022, "iron", lv=0)
    q.tube((x, y + 0.34, z), (x, y + 0.147, end + 0.12), 0.012, "chrome", lv=0)
    q.span((x - 0.09, x + 0.09), (y + 0.02, y + 0.2), (z + 0.14, z + 0.3), "graphite", lv=1)
    q.lathe((x - 0.115, y + 0.11, z + 0.22), X, [(0.05, 0), (0.05, 0.23)], "iron", 10)
    for e in (-1, 1):
        q.span((x + e * 0.036 - 0.009, x + e * 0.036 + 0.009), (y - 0.055, y + 0.06), (end - 0.045, end + 0.045), "graphite")
    q.lathe((x - 0.04, y - 0.02, end), X, [(0.022, 0), (0.022, 0.08)], "iron", 8)
    h = r.moving("Haken", (x, y - 0.06, end), d, "Slide", Y, -0.25, "working", "the anchor is let down while the raft pumps")
    w = Form(h)
    w.tube((x, y - 0.1, end), (x, y + 0.02, end), 0.011, "iron", lv=0)
    w.torn(((x, y - 0.09, end), (x, y - 0.42, end)), 0.022, "iron", 6)
    ay = y - 0.42
    w.torus((x, ay - 0.035, end), X, 0.045, 0.013, "iron", 12, 6)
    w.tube((x, ay - 0.62, end), (x, ay - 0.07, end), 0.03, "graphite", lv=1)
    w.tube((x - 0.15, ay - 0.14, end), (x + 0.15, ay - 0.14, end), 0.018, "graphite", lv=0)
    for e in (-1, 1):
        w.line([(x, ay - 0.6, end), (x + e * 0.1, ay - 0.58, end), (x + e * 0.17, ay - 0.42, end)], 0.026, "graphite", 0.06, 7, 1)
        front(h, end).plate([(x + e * 0.12, ay - 0.44), (x + e * 0.185, ay - 0.33), (x + e * 0.205, ay - 0.47)], -0.045, 0.045, "safety", lv=1)


# ------------------------------------------------------------------ turbine column in its tower
def turbine(r, b):
    f = Form(b)
    x, z = WELL
    n = (28, 16, 8)[r.lod]
    # below the raft
    f.tube((x, 0.4, z), (x, 1.1, z), 0.17, "petrol", lv=2)
    T.flange(f, (x, 1.06, z), NY, 0.17, "graphite", 8, 0.04, 0.03, 1)
    T.collar(f, (x, 0.62, z), Y, 0.17, 0.05, "safety", lv=0)
    r.anchor("Saugpunkt", (0, 0.1, -0.45), b)
    p = r.moving("Saugkorb", (x, 0.25, z), b, "Spin", Y, 120, "working", "strainer basket turns and sheds weeds")
    q = Form(p)
    q.ring((x, 0, z), Y, 0.178, 0.225, 0.4, 0.44, "safety", lv=1)
    q.lathe((x, 0.03, z), Y, [(0.06, 0), (0.2, 0.05), (0.225, 0.08), (0.225, 0.1)], "safety", lv=2)
    m = (18, 9, 0)[r.lod]
    for k in range(m):
        u, w = T.polar(x, z, 0.203 if r.lod == 0 else 0.192, 360 * k / m)
        q.tube((u, 0.11, w), (u, 0.415, w), 0.009 if r.lod == 0 else 0.012, "chrome", 5, lv=1)
    q.ring((x, 0, z), Y, 0.186, 0.22, 0.262, 0.28, "iron", lv=0)
    if r.lod == 2:
        q.tube((x, 0.1, z), (x, 0.38, z), 0.2, "chrome", 6, lv=2)
    # ---- casing with guide vanes around the rising water
    f.lathe((x, POST, z), Y, [(0.66, 0), (0.66, 0.06), (0.56, 0.061), (0.56, 0.25)], "graphite", n, lv=2)
    f.ring((x, F, z), Y, 0.54, 0.6, 0.17, 0.215, "safety", n, lv=0)
    f.screws((x, F + 0.04, z), Y, 0.61, 12, 0.018)
    f.tube((x, F + 0.2, z), (x, 2.2, z), 0.32, "glow_water", (20, 12, 8)[r.lod], lv=2)
    f.lathe((x, 2.17, z), Y, [(0.6, 0), (0.62, 0.02), (0.62, 0.08), (0.36, 0.13), (0.36, 0.28), (0.3, 0.32)], "graphite", n, lv=2)
    f.ring((x, 2.2, z), Y, 0.6, 0.635, 0.0, 0.035, "safety", n, lv=1)
    for k in range(6):
        u, w = T.polar(x, z, 0.5, 60 * k)
        f.tube((u, F + 0.2, w), (u, 2.2, w), 0.024, "chrome", lv=0)
        a = 30 + 60 * k
        u, w = T.polar(x, z, 0.47, a)
        c = (u, 1.88, w)
        v = r.moving(f"Lamelle{k}", c, b, "Turn", Y, 55, "working", "guide vane of the turbine opens while the pump runs")
        d = Vector((-math.sin(math.radians(a)), 0, math.cos(math.radians(a))))
        q = Form(v)
        q.strut((u, 1.605, w), (u, 2.145, w), 0.36, 0.022, "hull", up=(math.cos(math.radians(a)), 0, math.sin(math.radians(a))), lv=1)
        q.tube((u, 1.59, w), (u, 2.16, w), 0.02, "iron", lv=0)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        q = facing(b, (x + 0.352 * math.cos(a), 2.375, z + 0.352 * math.sin(a)), (math.cos(a), 0, math.sin(a)))
        q.vent((-0.12, 0.12), (-0.055, 0.055), (-0.03, 0.024), 3)
    # ---- open rotor on the drive
    f.tube((x, 2.46, z), (x, 2.53, z), 0.11, "iron", lv=1)
    p = r.part("Turbine0", pivot=(x, 2.61, z), parent=b)
    q = Form(p)
    q.rotor((x, 2.61, z), Y, 0.43, 7, 0.13, 0.14, "hull", "safety", (40, 24), (0.36, 0.5), 0.016, lv=2)
    q.ring((x, 2.61, z), Y, 0.412, 0.456, -0.078, 0.078, "safety", (28, 16, 8)[r.lod], lv=1)
    f.torus((x, 2.62, z), Y, 0.5, 0.016, "graphite", (28, 14, 8)[r.lod], 6, lv=0)
    for k in range(4):
        a = math.radians(90 * k)
        f.line([(x + 0.54 * math.cos(a), 2.2, z + 0.54 * math.sin(a)), (x + 0.54 * math.cos(a), 2.4, z + 0.54 * math.sin(a)), (x + 0.5 * math.cos(a), 2.62, z + 0.5 * math.sin(a))], 0.014, "graphite", 0.05, 6)
    tower(r, b, f)


def tower(r, b, f):
    """Lattice tower over the well with crown block: the pump can be lifted out with it."""
    x, z = WELL
    y1, a, c = 3.42, 0.76, 0.43

    def at(sx, sz, y):
        t = (y - F) / (y1 - F)
        e = a + (c - a) * t
        return (x + sx * e, y, z + sz * e)
    for sx in (-1, 1):
        for sz in (-1, 1):
            f.section(T.cut_rect(-0.032, 0.032, -0.032, 0.032), at(sx, sz, F + 0.008 if r.lod < 2 else POST), at(sx, sz, y1), (sx, 0, 0), "hull_dark", lv=2)
            p = at(sx, sz, F)
            f.span((p[0] - 0.08, p[0] + 0.08), (F - 0.012, F + 0.035), (p[2] - 0.08, p[2] + 0.08), "graphite_dark", lv=0)
            for e in (-1, 1):
                f.screw((p[0] + e * 0.055, F + 0.035, p[2] - e * 0.055), Y, 0.016)
    for y, lv in ((2.02, 0), (2.86, 1)):
        for s in (-1, 1):
            f.strut(at(-1, s, y), at(1, s, y), 0.034, 0.034, "hull_dark", lv=lv)
            f.strut(at(s, -1, y + 0.05), at(s, 1, y + 0.05), 0.034, 0.034, "hull_dark", lv=lv)
    for s in (-1, 1):
        f.strut(at(s, -s, 2.99), at(s, s, 3.34), 0.026, 0.026, "hull_dark")
        f.strut(at(-s, s, 2.94), at(s, s, 3.33), 0.026, 0.026, "hull_dark")
        f.strut(at(s, -s, 1.46), at(s, s, 2.0), 0.026, 0.026, "hull_dark")
        f.strut(at(-1, -s, 2.06) if s > 0 else at(1, 1, 2.06), at(1, -s, 2.82) if s > 0 else at(-1, 1, 2.82), 0.026, 0.026, "hull_dark")
    p = plan(b, y1)
    p.frame((x - c - 0.06, x + c + 0.06), (z - c - 0.06, z + c + 0.06), (-0.05, 0.04), 0.1, "graphite", lv=2)
    for s in (-1, 1):
        g = facing(b, (x, 0, z + s * (c + 0.06)), (0, 0, s))
        g.span((-0.3, 0.3), (y1 - 0.034, y1 + 0.024), (-0.012, 0.012), "safety", lv=1)
        f.span((x + s * 0.075 - 0.016, x + s * 0.075 + 0.016), (y1 - 0.03, y1 + 0.07), (z - c + 0.02, z + c - 0.02), "graphite", lv=1)
    f.lathe((x - 0.055, y1 + 0.02, z), X, [(0.12, 0), (0.12, 0.018), (0.095, 0.034), (0.095, 0.076), (0.12, 0.092), (0.12, 0.11)], "safety", 18, lv=1)
    f.tube((x - 0.1, y1 + 0.02, z), (x + 0.1, y1 + 0.02, z), 0.02, "iron")
    for s in (-1, 1):
        f.tube((x, 3.0, z + s * 0.095), (x, y1 + 0.02, z + s * 0.095), 0.009, "chrome", 5)
    f.span((x - 0.045, x + 0.045), (2.9, 3.03), (z - 0.115, z + 0.115), "safety", lv=0)
    f.line([(x, 2.92, z), (x, 2.84, z), (x, 2.8, z + 0.045), (x, 2.84, z + 0.08)], 0.013, "iron", 0.04, 6)
    # wind gauge on the corner of the crown
    wx, wz = x + c, z - c
    f.lathe((wx, y1 + 0.03, wz), Y, [(0.034, 0), (0.034, 0.03), (0.016, 0.04), (0.016, 0.2)], "graphite", 8, lv=0)
    w = r.moving("Windmesser", (wx, y1 + 0.236, wz), b, "Spin", Y, 300, "always", "wind gauge on the tower")
    q = Form(w)
    q.lathe((wx, y1 + 0.236, wz), Y, [(0.024, 0), (0.024, 0.04), (0.012, 0.055)], "safety", 8, lv=0)
    for k in range(3):
        a = math.radians(120 * k)
        d, t = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
        e = Vector((wx, y1 + 0.258, wz)) + d * 0.12
        q.tube((wx, y1 + 0.258, wz), tuple(e), 0.006, "chrome", 5)
        q.lathe(tuple(e - t * 0.012), tuple(t), [(0.012, 0), (0.032, 0.016), (0.036, 0.036)], "safety", 8, lv=0)


# ------------------------------------------------------------------ triplex engine
def engine(r, b):
    f = Form(b)
    sy, sz = SH
    crank, rod = RIG["crank"], RIG["rod"]
    t0, t1 = TABLE
    # ---- bed: two rails, oil pan, cross beams with the bearings
    for s in (-1, 1):
        f.span((-2.18, -0.42), (F - 0.012, 1.485), (sz + s * 0.34 - 0.06, sz + s * 0.34 + 0.06), "graphite", 0.01, lv=2)
        for k in range(6):
            f.screw((-1.9 + k * 0.16 + (0.18 if k > 1 else 0) + (0.18 if k > 3 else 0), 1.485, sz + s * 0.365), Y, 0.016)
    f.span((-2.13, -0.47), (F - 0.02, F + 0.05), (sz - 0.3, sz + 0.3), "petrol_dark", lv=1)
    step = (24, 45, 90)[r.lod]
    for x in BEAR:
        f.span((x - 0.055, x + 0.055), (F + 0.03, 1.465), (sz - 0.3, sz + 0.3), "graphite", lv=1)
        T.bearing(f, x, sy, sz, 1.45, 0.155, 0.09)
        # cast frame: a window as high as the crank needs, feet on the rails, shoulders under the table
        outer = [(sz - 0.41, 1.475), (sz + 0.41, 1.475), (sz + 0.385, 1.66), (sz + 0.27, 2.5), (sz + 0.3, t0 + 0.012), (sz - 0.3, t0 + 0.012), (sz - 0.27, 2.5), (sz - 0.385, 1.66)]
        inner = [(sz - 0.29, 1.53), (sz + 0.29, 1.53), (sz + 0.29, 1.68), (sz + 0.195, 2.46), (sz + 0.14, 2.6), (sz - 0.14, 2.6), (sz - 0.195, 2.46), (sz - 0.29, 1.68)]
        across(b, x).annulus(outer, inner, -0.034, 0.034, "hull_dark", 0.008 if r.lod == 0 else 0.0, lv=2)
        for s in (-1, 1):
            f.span((x - 0.05, x + 0.05), (1.47, 1.505), (sz + s * 0.36 - 0.07, sz + s * 0.36 + 0.07), "graphite", lv=0)
    T.crank_drive(r, b, sy, sz, XS, crank, rod, FLY, (-2.41, -0.44), 0.6)
    f.lathe((-0.426, sy, sz), X, [(0.1, 0), (0.1, 0.02), (0.07, 0.05)], "safety", lv=0)
    f.span((-0.5, -0.415), (sy - 0.09, sy + 0.06), (sz - 0.075, sz + 0.075), "graphite")
    # ---- table with guides and glands
    f.span((-2.47, -0.36), (t0, t1), (sz - 0.29, sz + 0.29), "graphite", 0.012, lv=2)
    f.span((-2.49, -0.34), (t0 + 0.016, t1 - 0.016), (sz + 0.27, sz + 0.304), "safety", lv=1)
    f.span((-2.1, -0.55), (t0 + 0.028, t0 + 0.043), (sz + 0.29, sz + 0.31), "glow_cyan", lv=1)
    low = sy - crank + rod
    for x in XS:
        for s in (-1, 1):
            f.span((x - 0.034, x + 0.034), (low - 0.095, t0 + 0.02), (sz + s * 0.151 - 0.02, sz + s * 0.151 + 0.02), "chrome", lv=1)
            f.span((x - 0.011, x + 0.011), (low - 0.06, t0 + 0.012), (sz + s * 0.165, sz + s * 0.195), "hull_dark")
        f.ring((x, 0, sz), Y, 0.046, 0.072, t0 - 0.017, t0 + 0.012, "brass", 14)
    # ---- finned cylinders, one valve block in front, suction header behind
    hy, bz = HEAD_Y, sz + 0.3
    f.span((-2.0, -0.6), (hy - 0.1, hy + 0.1), (bz - 0.085, bz + 0.085), "petrol", 0.014, lv=2)
    for u in (-2.0, -0.6):
        f.span((u - 0.022, u + 0.022), (hy - 0.115, hy + 0.115), (bz - 0.1, bz + 0.1), "graphite", lv=0)
    g = front(b, bz + 0.085)
    for x in XS:
        g.lathe((x, hy, -0.012), Z, [(0.07, 0), (0.07, 0.03), (0.046, 0.031), (0.04, 0.042)], "graphite", 12, lv=0)
        g.screws((x, hy, 0.018), Z, 0.058, 6, 0.009)
    for x in (-1.55, -1.05):
        g.glow((x - 0.09, x + 0.09), (hy - 0.012, hy + 0.012), (-0.01, 0.014))
    T.pipe(f, [(-2.02, hy, 0.53), (-0.46, hy, 0.53), (-0.46, 1.47, 0.53), (-0.28, 1.47, 0.0)], 0.07, "hull_dark", 0.18, lv=2)
    T.flange(f, (-2.02, hy, 0.53), NX, 0.07, "graphite", 6, 0.03, 0.03)
    T.joint(f, (-0.46, 2.3, 0.53), Y, 0.07)
    T.collar(f, (-0.46, 1.9, 0.53), Y, 0.07, 0.05, "safety", lv=0)
    ry = 3.4
    for i, x in enumerate(XS):
        prof = [(0.17, 0), (0.17, 0.036), (0.135, 0.044)]
        for k in range(4 if r.lod == 0 else 0):
            y = 0.075 + 0.075 * k
            prof += [(0.135, y), (0.165, y + 0.008), (0.165, y + 0.022), (0.135, y + 0.03)]
        prof += [(0.135, 0.38), (0.168, 0.388), (0.168, 0.43), (0.125, 0.431), (0.1, 0.475), (0.1, 0.5)]
        f.lathe((x, t1 - 0.012, sz), Y, prof, "hull_shade", (20, 12, 7)[r.lod], lv=2)
        f.screws((x, t1 + 0.418, sz), Y, 0.15, 8, 0.012)
        T.collar(f, (x, t1 + 0.355, sz), Y, 0.135, 0.02, "safety", lv=1, lift=0.02)
        f.span((x - 0.07, x + 0.07), (hy - 0.06, hy + 0.06), (sz + 0.1, bz), "petrol", lv=0)
        T.pipe(f, [(x, hy, 0.53), (x, hy, sz - 0.1)], 0.052, "hull_dark", lv=2)
        T.flange(f, (x, hy, sz - 0.16), NZ, 0.052, "graphite", 6, 0.026, 0.05)
        f.ring((x, hy + 0.09, bz), Y, 0.05, 0.068, 0.0, 0.1, "brass", 14)
        for s in (-1, 1):
            f.span((x + s * 0.034 - 0.009, x + s * 0.034 + 0.009), (t1 + 0.47, ry + 0.03), (sz - 0.028, sz + 0.028), "graphite")
        k = r.moving(f"Kipphebel{i}", (x, ry, sz), b, "Turn", X, -9 if i == 1 else 9, "swing", "change-over lever of the valve block rocks and works its spindle")
        q = Form(k)
        q.tube((x - 0.05, ry, sz), (x + 0.05, ry, sz), 0.014, "chrome")
        side = [(sz - 0.16, ry - 0.016), (sz - 0.02, ry - 0.032), (bz + 0.017, ry - 0.016), (bz + 0.024, ry + 0.012), (sz + 0.02, ry + 0.032), (sz - 0.16, ry + 0.018)]
        across(k).plate(side, x - 0.019, x + 0.019, "safety", lv=1)
        q.tube((x, hy + 0.17, bz), (x, ry + 0.028, bz), 0.01, "chrome")
        q.lathe((x - 0.042, ry, sz - 0.175), X, [(0.036, 0), (0.046, 0.012), (0.046, 0.072), (0.036, 0.084)], "graphite", 10)
    # ---- discharge: over the raft into the roof of the tank, with flow window
    py = hy
    T.pipe(f, [(-0.64, py, bz), (-0.33, py, bz), (-0.33, py, 0.22), (1.35, py, 0.22), (1.35, 2.62, 0.22)], 0.07, "petrol", 0.18, lv=2)
    T.flange(f, (-0.58, py, bz), X, 0.07, "graphite", 6, 0.03, 0.02)
    T.joint(f, (0.42, py, 0.22), X, 0.07)
    T.flange(f, (1.35, 2.71, 0.22), Y, 0.07, "graphite", 6, 0.03, 0.03)
    T.flow_window(r, b, (0.06, py, 0.22), 0.07, 0.1, 0.12)
    f.lathe((-0.33, py + 0.05, 0.72), Y, [(0.05, 0), (0.05, 0.07), (0.115, 0.11), (0.12, 0.15), (0.12, 0.3), (0.09, 0.37), (0.035, 0.41), (0.026, 0.415), (0.026, 0.445)], "brass", lv=2)
    T.collar(f, (-0.33, py + 0.27, 0.72), Y, 0.12, 0.03, "safety", lv=1)
    # governor at the flywheel end
    f.tube((BEAR[0], sy + 0.08, sz), (BEAR[0], t0 + 0.02, sz), 0.034, "iron", lv=0)
    f.span((-2.38, BEAR[0] + 0.02), (t1 - 0.012, t1 + 0.07), (sz - 0.065, sz + 0.065), "hull_dark", lv=1)
    T.governor(r, b, (-2.27, t1 + 0.07, sz), 0.36, 0.15, 0.042)
    # guard rail around the flywheel
    T.railing(f, [(-2.44, F, 0.45), (-2.44, F, 1.45)], 0.82, "safety", 0.5)


# ------------------------------------------------------------------ box tank, outlet
def tank(r, b):
    f = Form(b)
    x0, x1, z0, z1 = TANK
    y0, y1 = 1.47, 2.62
    w0, w1 = 1.66, 2.5
    for z in (z0 + 0.2, (z0 + z1) / 2, z1 - 0.2):
        f.span((x0 + 0.03, x1 - 0.03), (F - 0.012, y0 + 0.02), (z - 0.07, z + 0.07), "graphite", lv=1 if r.lod < 2 else 2)
    f.span((x0 + 0.02, x1 - 0.02), (y0, y0 + 0.07), (z0 + 0.02, z1 - 0.02), "graphite", lv=2)
    # walls with window openings, each one body; the corner posts cover their joints
    mid = (z0 + z1) / 2
    cols = (z0 + 0.24, z0 + 0.62, mid - 0.19, mid + 0.19, z1 - 0.62, z1 - 0.24)
    for x, sgn in ((x1, 1), (x0, -1)):
        g = across(b, x) if sgn > 0 else Form(b, T.bone_frame((x, 0, 0), Z, Y, NX))
        holes = [(cols[k], cols[k + 1], w0, w1) for k in (0, 2, 4)]
        g.sheet((z0 + 0.03, z1 - 0.03), (y0 + 0.03, y1), (-0.05, 0.0), holes, "hull", lv=2)
        for k in (0, 2, 4):
            g.frame((cols[k] - 0.035, cols[k + 1] + 0.035), (w0 - 0.035, w1 + 0.035), (-0.03, 0.022), 0.045, "graphite", lv=1)
            for v in (1.94, 2.22):
                g.span((cols[k] - 0.01, cols[k + 1] + 0.01), (v - 0.012, v + 0.012), (-0.026, 0.006), "graphite", lv=0)
        for q in (z0 + 0.79, z1 - 0.79):                                           # stiffeners pressed on the shell
            g.plate([(q - 0.1, y0 + 0.06), (q + 0.1, y0 + 0.06), (q + 0.1, 2.53), (q - 0.1, 2.53)], -0.01, 0.034, "hull_shade", 0.0, lv=1)
            g.span((q - 0.05, q + 0.05), (y0 + 0.1, 2.49), (0.02, 0.062), "hull_shade", lv=0)
        for q in (z0 + 0.13, z1 - 0.13):
            for v in (1.62, 1.9, 2.18, 2.46):
                g.screw((q, v, 0.0), Z, 0.016, "graphite")
        g.span((z0 + 0.06, z1 - 0.06), (2.56, 2.6), (-0.012, 0.024), "safety", lv=1)
    for z, d in ((z1, Z), (z0, NZ)):
        s = d[2]
        g = facing(b, ((x0 + x1) / 2, 0, z), d)
        u = (0.04, 0.42) if s > 0 else (-0.2, 0.2)
        v0 = 1.74 if s > 0 else w0
        g.sheet((-0.57, 0.57), (y0 + 0.03, y1), (-0.05, 0.0), [(u[0], u[1], v0, w1)], "hull", lv=2)
        g.frame((u[0] - 0.035, u[1] + 0.035), (v0 - 0.035, w1 + 0.035), (-0.03, 0.022), 0.045, "graphite", lv=1)
        for v in (1.94, 2.22):
            g.span((u[0] - 0.01, u[1] + 0.01), (v - 0.012, v + 0.012), (-0.026, 0.006), "graphite", lv=0)
        if s < 0:                                                                  # manhole beside the window
            g.lathe((-0.4, 1.86, -0.03), Z, [(0.13, 0), (0.13, 0.055), (0.1, 0.066)], "hull_dark", 16, lv=0)
            g.screws((-0.4, 1.86, 0.025), Z, 0.115, 8, 0.012)
            g.line([(-0.45, 1.86, 0.02), (-0.45, 1.86, 0.08), (-0.35, 1.86, 0.08), (-0.35, 1.86, 0.02)], 0.011, "safety", 0.03, 6)
    for x in (x0 + 0.02, x1 - 0.02):
        for z in (z0 + 0.02, z1 - 0.02):
            f.span((x - 0.045, x + 0.045), (F + 0.008 if r.lod < 2 else POST, y1 + 0.03), (z - 0.045, z + 0.045), "graphite", lv=2)
            f.span((x - 0.07, x + 0.07), (F - 0.012, F + 0.03), (z - 0.07, z + 0.07), "graphite_dark", lv=0)
    f.span((x0 - 0.035, x1 + 0.035), (y1 - 0.025, y1 + 0.05), (z0 - 0.035, z1 + 0.035), "graphite", 0.012, lv=2)
    p = r.part("Fuellstand", pivot=(1.52, y0 + 0.055, (z0 + z1) / 2), parent=b)
    Form(p).span((x0 + 0.085, x1 - 0.085), (y0 + 0.055, w1 + 0.03), (z0 + 0.085, z1 - 0.085), "glow_water", lv=2)
    # ---- roof: hatch, vent, low rail
    top = y1 + 0.05
    f.span((1.24, 1.8), (top - 0.012, top + 0.045), (-1.0, -0.44), "hull_dark", 0.01, lv=1)
    f.line([(1.4, top + 0.03, -0.72), (1.4, top + 0.1, -0.72), (1.64, top + 0.1, -0.72), (1.64, top + 0.03, -0.72)], 0.012, "safety", 0.03, 6)
    for x in (1.3, 1.74):
        for z in (-0.94, -0.5):
            f.screw((x, top + 0.045, z), Y, 0.018)
    f.line([(1.62, top - 0.02, -1.5), (1.62, top + 0.2, -1.5), (1.78, top + 0.2, -1.5), (1.78, top + 0.08, -1.5)], 0.045, "graphite", 0.12, lv=1)
    T.railing(f, [(x1 - 0.03, top, z0 + 0.03), (x1 - 0.03, top, z1 - 0.03)], 0.3, "safety", 0.62, 1, False)
    # ---- staff with pointer at the front
    sx, sz = 1.16, z1 + 0.075
    g = front(b, sz)
    g.span((sx - 0.05, sx + 0.05), (1.56, 2.58), (-0.028, 0.0), "graphite", lv=1)
    g.span((sx - 0.034, sx + 0.034), (1.58, 2.56), (-0.01, 0.0045), "hull", lv=1)
    for k in range(9):
        g.span((sx - 0.028, sx + (0.024 if k % 4 == 0 else 0.0)), (1.66 + k * 0.1025 - 0.005, 1.66 + k * 0.1025 + 0.005), (-0.004, 0.0075), "safety" if k % 4 == 0 else "graphite_dark")
    for y in (1.7, 2.44):
        f.tube((sx, y, sz - 0.018), (sx, y, z1 - 0.02), 0.016, "iron", lv=1)
    p = r.moving("Pegelschwimmer", (sx, 1.66, sz), b, "Slide", Y, 0.82, "fill", "pointer on the staff rises with the water in the tank")
    q = front(p, sz)
    q.span((sx - 0.08, sx + 0.08), (1.637, 1.683), (0.012, 0.032), "safety", lv=1)
    for s in (-1, 1):
        q.span((sx + s * 0.066 - 0.011, sx + s * 0.066 + 0.011), (1.642, 1.678), (-0.02, 0.018), "graphite")
    q.plate([(sx + 0.07, 1.637), (sx + 0.13, 1.66), (sx + 0.07, 1.683)], 0.014, 0.03, "safety", lv=1)
    # ---- outlet
    py, pz = 1.8, 1.55
    T.pipe(f, [(1.78, 1.56, z1 - 0.03), (1.78, 1.56, 0.86), (1.78, py, 1.12), (1.78, py, pz), (2.915, py, pz)], 0.08, "petrol", 0.17, lv=2)
    T.flange(f, (1.78, 1.56, z1 + 0.012), Z, 0.08, "graphite", 6, 0.03, 0.03)
    T.valve(f, (2.22, py, pz), X, 0.08, "graphite", (0, 0, 0.23), lv=1)
    T.handwheel(r, "Ventilrad0", (2.22, py, pz + 0.258), 0.14, b)
    T.flange(f, (2.86, py, pz), X, 0.08, "graphite", 8, 0.034)
    f.ring((2.9, py, pz), X, 0.052, 0.1, 0, 0.085, "safety", lv=2)
    f.tube((2.88, py, pz), (2.93, py, pz), 0.058, "water_dark", lv=0)
    for x in (1.78, 2.5):
        f.tube((x, POST, pz), (x, py - 0.04, pz), 0.034, "graphite", lv=1)
        f.span((x - 0.07, x + 0.07), (F - 0.012, F + 0.026), (pz - 0.07, pz + 0.07), "graphite_dark")
    r.anchor("Port_Out", (3.3, 1.8, 1.55), b)


# ------------------------------------------------------------------ hose reel
def reel(r, b):
    f = Form(b)
    x, y, z = REEL
    for s in (-1, 1):
        a = across(b, x + s * 0.6)
        a.plate(T.outline((z, y, 0.1), (z - 0.34, F + 0.02), (z + 0.36, F + 0.02), step=(30, 45, 90)[r.lod]), -0.02, 0.02, "graphite", 0.006, lv=1)
        f.span((x + s * 0.6 - 0.05, x + s * 0.6 + 0.05), (F - 0.012, F + 0.035), (z - 0.365, z + 0.42), "graphite_dark", lv=1 if r.lod < 2 else 2)
        f.lathe((x + s * 0.61, y, z), (s, 0, 0), [(0.085, 0), (0.085, 0.03), (0.05, 0.05)], "safety", 12, lv=0)
        # arm that carries the rods of the hose guide
        a.plate([(z - 0.2, 1.56), (z - 0.2, 1.72), (z - 0.56, 1.7), (z - 0.62, 1.66), (z - 0.62, 1.54), (z - 0.56, 1.5)], -s * 0.034, -s * 0.008, "safety", lv=0)
    f.span((x - 0.58, x + 0.58), (F + 0.005, F + 0.024), (z + 0.3, z + 0.34), "graphite")
    p = r.part("Schlauchtrommel", pivot=REEL, parent=b)
    q = Form(p)
    n = (28, 16, 9)[r.lod]
    q.tube((x - 0.57, y, z), (x + 0.57, y, z), 0.05, "chrome", lv=1)
    q.tube((x - 0.49, y, z), (x + 0.49, y, z), 0.32, "graphite_dark", (20, 12, 8)[r.lod], lv=1)
    for s in (-1, 1):
        if r.lod < 2:
            q.ring((x + s * 0.5, y, z), X, 0.5, 0.565, -0.024, 0.024, "safety", n, 0.008, lv=2)
        else:
            q.tube((x + s * 0.5 - 0.024, y, z), (x + s * 0.5 + 0.024, y, z), 0.565, "safety", n, lv=2)
        q.lathe((x + s * 0.5 - 0.03, y, z), X, [(0.13, 0), (0.13, 0.06)], "safety", 12, lv=1)
        for k in range(6):
            a = math.radians(60 * k)
            d = Vector((0, math.sin(a), math.cos(a)))
            q.strut(tuple(Vector((x + s * 0.5, y, z)) + d * 0.1), tuple(Vector((x + s * 0.5, y, z)) + d * 0.52), 0.05, 0.026, "safety", up=X, lv=1)
    if r.lod == 0:
        for k in range(10):
            q.torus((x - 0.4275 + 0.095 * k, y, z), X, 0.36, 0.05, "hose", 24, 8, lv=0)
    else:
        q.tube((x - 0.483, y, z), (x + 0.483, y, z), 0.405, "hose", n, lv=2)
    # ---- guide: runs to and fro, lays the hose and carries the end that hangs into the water
    gz = z - 0.6
    for dy in (-0.045, 0.045):
        f.tube((x - 0.6, 1.62 + dy, gz + 0.03), (x + 0.6, 1.62 + dy, gz + 0.03), 0.013, "chrome", lv=0)
    g = r.moving("Schlauchfuehrung", (x, 1.62, gz), b, "Slide", X, 0.28, "swing", "hose guide runs to and fro and lays the hose on the reel")
    q = Form(g)
    for dy in (-0.045, 0.045):
        for s in (-1, 1):
            q.ring((x + s * 0.088, 1.62 + dy, gz + 0.03), X, 0.019, 0.034, -0.016, 0.016, "iron", 8)
    for s in (-1, 1):
        q.span((x + s * 0.088 - 0.0135, x + s * 0.088 + 0.0135), (1.53, 1.71), (gz - 0.075, gz + 0.006), "safety", lv=1)
    q.span((x - 0.09, x + 0.09), (1.535, 1.56), (gz - 0.095, gz - 0.068), "safety", lv=1)
    q.span((x - 0.09, x + 0.09), (1.68, 1.705), (gz - 0.095, gz - 0.068), "safety", lv=1)
    R0 = 0.47
    pts = [(x, y + R0 * math.sin(math.radians(a)), z - R0 * math.cos(math.radians(a))) for a in ((60, 45, 30, 15, 0) if r.lod == 0 else (50, 20, 0))]
    q.line(pts + [(x, 1.8, z - 0.5), (x, 1.62, gz - 0.02), (x, 1.3, gz - 0.03), (x, 0.1, gz - 0.03)], 0.045, "hose", 0.1, lv=1 if r.lod < 2 else 2)
    q.lathe((x, 0.03, gz - 0.03), Y, [(0.05, 0), (0.068, 0.02), (0.068, 0.14), (0.05, 0.16)], "graphite", lv=1)


# ------------------------------------------------------------------ cabinet, chest
def stern(r, b):
    f = Form(b)
    x0, x1, z0, z1, top = -2.28, -1.64, -1.55, -0.87, 2.42
    f.span((x0 + 0.03, x1 - 0.03), (F - 0.012, F + 0.08), (z0 + 0.03, z1 - 0.03), "graphite_dark", lv=0)
    f.span((x0, x1), (F + 0.06 if r.lod < 1 else POST, top), (z0, z1), "hull" if r.lod == 2 else "hull_dark", 0.018, lv=2)
    f.span((x0 - 0.03, x1 + 0.04), (top - 0.02, top + 0.035), (z0 - 0.03, z1 + 0.03), "graphite", 0.012, lv=1)
    zm = (z0 + z1) / 2
    g = facing(b, (x1, 0, zm), X)
    for s in (-1, 1):
        u = (-0.31, -0.006) if s < 0 else (0.006, 0.31)
        g.span(u, (F + 0.1, top - 0.05), (-0.01, 0.016), "hull", lv=1)
        g.span((s * 0.045 - 0.011, s * 0.045 + 0.011), (1.95, 2.12), (0.008, 0.036), "safety", lv=0)
    g.glow((0.06, 0.25), (2.26, 2.29), (0.006, 0.026), lv=1)
    g.vent((-0.27, -0.05), (1.5, 1.72), (0.006, 0.034), 4)
    y, u = 1.68, 0.16
    c = g.m @ Vector((u, y, 0.03))
    g.lathe((u, y, 0.004), Z, [(0.115, 0), (0.115, 0.014)], "graphite_dark", lv=0)
    g.ring((u, y, 0), Z, 0.105, 0.13, 0.006, 0.066, "graphite", lv=0)
    p = r.moving("Schrankluefter", tuple(c + Vector((0.013, 0, 0))), b, "Spin", X, -300, "power", "fan of the switch cabinet runs while there is power")
    Form(p).rotor(tuple(c + Vector((0.013, 0, 0))), X, 0.094, 5, 0.028, 0.03, "hull_shade", "safety", lv=0)
    # cable to the well
    f.line([(x1 - 0.03, F + 0.13, -1.3), (x1 + 0.1, F + 0.13, -1.3), (x1 + 0.12, F + 0.022, -1.2), (-0.9, F + 0.022, -1.2), (-0.5, F + 0.1, -0.72)], 0.022, "hose", 0.1, lv=0)
    # sea chest with latches, jerry cans on it
    x, z = -1.28, -0.66
    f.span((x - 0.29, x + 0.29), (F - 0.012, F + 0.34), (z - 0.2, z + 0.2), "pontoon_dark", 0.014, lv=1 if r.lod < 2 else 2)
    f.span((x - 0.31, x + 0.31), (F + 0.32, F + 0.4), (z - 0.22, z + 0.22), "pontoon", 0.012, lv=1)
    g = front(b, z + 0.2)
    for s in (-1, 1):
        g.span((x + s * 0.17 - 0.03, x + s * 0.17 + 0.03), (F + 0.24, F + 0.36), (-0.012, 0.034), "graphite")
    g.line([(x - 0.08, F + 0.17, -0.01), (x - 0.08, F + 0.17, 0.04), (x + 0.08, F + 0.17, 0.04), (x + 0.08, F + 0.17, -0.01)], 0.011, "iron", 0.03, 6)
    for k, col in enumerate(("red", "petrol")):
        cx = x - 0.14 + 0.27 * k
        f.span((cx - 0.09, cx + 0.09), (F + 0.392, F + 0.6), (z - 0.05, z + 0.05), col, lv=0)
        f.lathe((cx + 0.05, F + 0.59, z), Y, [(0.022, 0), (0.022, 0.035)], "graphite", 8)
        f.line([(cx - 0.07, F + 0.59, z), (cx - 0.07, F + 0.635, z), (cx + 0.01, F + 0.635, z), (cx + 0.01, F + 0.59, z)], 0.01, "graphite", 0.02, 5)


# ------------------------------------------------------------------ masts, console, board, rails
def beacon_mast(r, b):
    f = Form(b)
    x, z = 2.25, -2.05
    f.span((x - 0.12, x + 0.12), (F - 0.012, F + 0.035), (z - 0.12, z + 0.12), "graphite_dark", lv=0)
    f.tube((x, POST, z), (x, 2.99, z), 0.05, "graphite", lv=2)
    f.lathe((x, F + 0.02, z), Y, [(0.085, 0), (0.085, 0.06), (0.05, 0.14)], "graphite", lv=0)
    for k in range(5):
        for s in (-1, 1):
            f.tube((x, 1.6 + 0.26 * k, z), (x + s * 0.13, 1.6 + 0.26 * k, z), 0.011, "iron", 5)
    T.beacon(r, b, (x, 3.07, z), 2.94)
    # radar above the beacon, carried by a bow around it
    f.line([(x, 2.9, z), (x, 2.9, z + 0.2), (x, 3.36, z + 0.2), (x, 3.36, z)], 0.017, "graphite", 0.06, 7, 1)
    f.lathe((x, 3.335, z), Y, [(0.045, 0), (0.045, 0.06)], "graphite", 10, lv=1)
    p = r.moving("Radar", (x, 3.402, z), b, "Spin", Y, 70, "always", "radar scans the shore")
    q = Form(p)
    q.lathe((x, 3.402, z), Y, [(0.05, 0), (0.05, 0.05), (0.03, 0.07)], "iron", 10, lv=1)
    q.span((x - 0.26, x + 0.26), (3.455, 3.525), (z - 0.032, z + 0.032), "hull", lv=1)
    q.span((x - 0.24, x + 0.24), (3.47, 3.51), (z + 0.02, z + 0.041), "safety", lv=0)


def emitter(r, b):
    """Start of the tractor beam: cup with coil and lit core on a mast, two rings turn around it."""
    f = Form(b)
    x, z = -2.15, 1.85
    f.span((x - 0.15, x + 0.15), (F - 0.012, F + 0.035), (z - 0.15, z + 0.15), "graphite_dark", lv=0)
    f.lathe((x, POST, z), Y, [(0.11, 0), (0.11, 0.1), (0.075, 0.18), (0.06, 1.5), (0.09, 1.56), (0.09, 1.72)], "graphite", lv=2)
    for y in (1.8, 2.3):
        T.collar(f, (x, y, z), Y, 0.068, 0.04, "safety", lv=0)
    f.line([(x + 0.05, 2.7, z), (x + 0.12, 2.7, z), (x + 0.12, F + 0.02, z), (x + 0.4, F + 0.02, z - 0.02)], 0.016, "hose", 0.06)
    p = r.part("Emitter", pivot=(x, 3.05, z), parent=b)
    q = Form(p)
    q.lathe((x, 3.034, z), Y, [(0.075, 0), (0.105, 0.03), (0.2, 0.15), (0.2, 0.19), (0.075, 0.21), (0.075, 0.3)], "graphite", (20, 12, 8)[r.lod], lv=2)
    q.ring((x, 3.034, z), Y, 0.185, 0.222, 0.15, 0.182, "safety", (20, 12, 8)[r.lod], lv=1)
    q.lathe((x, 3.32, z), Y, [(0.055, 0), (0.075, 0.05), (0.06, 0.12), (0, 0.17)], "glow_cyan", (12, 8, 6)[r.lod], lv=2)
    r.anchor("Emitter", (x, 3.45, z), p)
    for i, (y, R0, spd, sig, n) in enumerate(((3.36, 0.135, 90, "power", 3), (3.265, 0.175, -200, "working", 4))):
        c = (x, y, z)
        g = r.moving(f"Emitterring{i}", c, p, "Spin", Y, spd, sig, "ring of the beam emitter turns")
        w = Form(g)
        w.ring(c, Y, R0 - 0.022, R0, -0.012, 0.012, "graphite", (20, 12, 8)[r.lod], lv=1)
        for k in range(n):
            a = 360 * k / n
            u, v = T.polar(x, z, R0, a)
            w.sub(T.axis_frame((u, y, v), (math.cos(math.radians(a)), 0, math.sin(math.radians(a))))).span((-0.03, 0.03), (-0.018, 0.018), (-0.014, 0.014), "glow_cyan" if i else "safety", lv=0)


def board(r, b):
    f, g = Form(b), front(b, 0.66)
    x = 0.68
    for s in (-1, 1):
        f.girder((x + s * 0.22, POST, 0.62), (x + s * 0.22, 2.9, 0.62), X, 0.06, 0.05, "graphite", 0.013, 0.015, lv=2)
        f.span((x + s * 0.22 - 0.045, x + s * 0.22 + 0.045), (F - 0.012, F + 0.03), (0.581, 0.665), "graphite_dark", lv=0)
    g.plate(T.cut_rect(x - 0.32, x + 0.32, 2.03, 3.02, 0.08), -0.025, 0.02, "hull" if r.lod == 2 else "hull_dark", 0.01, lv=2)
    g.plate(T.cut_rect(x - 0.295, x + 0.295, 2.055, 2.995, 0.07), 0.005, 0.028, "hull", lv=0)
    across(b).plate([(0.64, 3.0), (0.79, 2.965), (0.795, 2.985), (0.65, 3.04)], x - 0.31, x + 0.31, "safety", lv=1)
    T.dial(g, (x, 2.7, 0.062), 0.2, 0.05)
    T.needle(r, "Zeiger0", (x, 2.7, 0.722), 0.2, b)
    for i, s in ((1, -1), (2, 1)):
        T.dial(g, (x + s * 0.145, 2.3, 0.062), 0.095, 0.05, "brass", 5)
        T.needle(r, f"Zeiger{i}", (x + s * 0.145, 2.3, 0.722), 0.095, b)
    g.glow((x - 0.2, x + 0.2), (2.105, 2.13), (0.01, 0.04))


def fore(r, b):
    f = Form(b)
    T.console(r, b, (0.0, 2.35, 2.1), F)
    T.level_marks(r, b, (-0.15, 1.75, 2.04), 2, 0.3, 0.1)
    T.status_lamp(r, b, (2.3, 3.45, 2.1), F)
    # deck hatch: opens when somebody comes near, light and rungs below
    x, z = 1.05, 1.18
    p = plan(b, F)
    p.frame((x - 0.28, x + 0.28), (z - 0.03, z + 0.45), (-0.012, 0.03), 0.045, "graphite", lv=1)
    p.span((x - 0.24, x + 0.24), (z + 0.01, z + 0.41), (-0.01, 0.006), "graphite_dark", lv=1)
    for k in range(3):
        p.span((x - 0.12, x + 0.12), (z + 0.1 + 0.11 * k, z + 0.125 + 0.11 * k), (0.0, 0.012), "glow_warm")
    for s in (-1, 1):
        f.span((x + s * 0.17 - 0.028, x + s * 0.17 + 0.028), (F + 0.02, F + 0.062), (z - 0.055, z - 0.022), "iron")
    q = r.moving("Wartungsluke", (x, F + 0.05, z), b, "Turn", X, -100, "door", "deck hatch opens when somebody comes near")
    g = plan(q, F + 0.036)
    g.plate(T.cut_rect(x - 0.265, x + 0.265, z + 0.004, z + 0.435, 0.03), 0.0, 0.026, "floor_light", lv=1)
    g.span((x - 0.2, x + 0.2), (z + 0.05, z + 0.38), (0.015, 0.034), "hazard", lv=0)
    g.span((x - 0.18, x + 0.18), (z + 0.07, z + 0.36), (0.02, 0.041), "floor_dark", lv=0)
    Form(q).line([(x - 0.06, F + 0.055, z + 0.41), (x - 0.06, F + 0.1, z + 0.41), (x + 0.06, F + 0.1, z + 0.41), (x + 0.06, F + 0.055, z + 0.41)], 0.01, "safety", 0.02, 5)
    # ---- rails
    e, h = 2.38, 0.92
    T.railing(f, [(-0.6, F, e), (-0.93, F, e)], h, "safety", 0.6)
    T.railing(f, [(-1.38, F, e), (-2.36, F, e), (-2.47, F, 2.27), (-2.47, F, 1.62)], h, "safety", 0.8)
    T.railing(f, [(0.6, F, e), (0.93, F, e)], h, "safety", 0.6)
    T.railing(f, [(2.24, F, e), (2.36, F, e), (2.47, F, 2.27), (2.47, F, 1.86)], h, "safety", 0.8)
    T.railing(f, [(2.47, F, 0.95), (2.47, F, -1.72)], h, "safety", 0.85)
    T.railing(f, [(-2.47, F, 0.3), (-2.47, F, -1.78)], h, "safety", 0.7)
    T.railing(f, [(1.38, F, -e), (2.05, F, -e)], h, "safety", 0.6)
    T.railing(f, [(0.62, F, -e), (0.93, F, -e)], h, "safety", 0.6)
    T.lifebuoy(f, (1.72, F + 0.725, -e - 0.075), NZ, 0.19, 0.045)
    f.tube((1.72, F + 0.915, -e), (1.72, F + 0.915, -e - 0.1), 0.012, "iron", lv=1)


def build(r):
    b = r.part("Rumpf")
    raft(r, b)
    outriggers(r, b)
    thrusters(r, b)
    mooring(r, b)
    turbine(r, b)
    engine(r, b)
    tank(r, b)
    reel(r, b)
    stern(r, b)
    beacon_mast(r, b)
    emitter(r, b)
    board(r, b)
    fore(r, b)
    boxes = [("Deck", (0, 1.1, 0), (5.3, 0.46, 5.0)), ("PontonL", (-PX, 0.6, -0.1), (1.24, 1.2, 5.75)), ("PontonR", (PX, 0.6, -0.1), (1.24, 1.2, 5.75)),
             ("Kolben", (-1.35, 2.4, 0.95), (2.2, 2.2, 1.1)), ("Turbine", (0.0, 2.2, -0.45), (1.62, 1.8, 1.62)), ("Saugrohr", (0.0, 0.55, -0.45), (0.44, 1.0, 0.44)),
             ("Tank", (1.5, 2.05, -0.65), (1.5, 1.5, 3.0)), ("Auslass", (2.28, 1.85, 1.26), (1.36, 0.8, 1.02)), ("Trommel", (-0.1, 1.85, -2.05), (1.75, 1.1, 1.2)),
             ("Schlauch", (-0.15, 0.85, -2.62), (0.24, 1.3, 0.36)), ("Pult", (0.0, 1.85, 1.98), (1.0, 1.05, 0.6)), ("Tafel", (0.3, 1.75, 0.55), (0.9, 0.95, 0.2)),
             ("Glas", (1.15, 2.05, 0.85), (0.4, 1.1, 0.4)), ("Emitter", (-2.15, 1.85, 1.95), (0.5, 1.1, 0.6)), ("Mast", (2.25, 1.85, -2.05), (0.3, 1.1, 0.3)),
             ("Lampe", (2.3, 1.85, 2.1), (0.3, 1.1, 0.3)), ("RelingVorne", (0.0, 1.8, 2.38), (4.95, 0.95, 0.12)), ("RelingHinten", (1.3, 1.8, -2.4), (1.4, 0.95, 0.2)),
             ("RelingRechts", (2.48, 1.8, -0.5), (0.12, 0.95, 2.3)), ("Schrank", (-1.95, 1.95, -1.2), (0.72, 1.3, 0.74)), ("Kisten", (-1.3, 1.6, -0.75), (0.62, 0.6, 0.55)),
             ("Davit", (-1.95, 1.9, -2.12), (0.36, 1.2, 0.36)), ("RelingLinks", (-2.48, 1.8, -0.95), (0.12, 0.95, 2.6))]
    boxes += [(f"Lager{i}", (x, 1.27, z - (0.05 if z > 0 else -0.05)), (0.4, 0.34, 0.4)) for i, (x, z) in enumerate(LEGS)]
    boxes += [("PollerLH", (-2.3, F + 0.14, -2.12), (0.26, 0.28, 0.22)), ("PollerRH", (1.9, F + 0.14, -2.14), (0.26, 0.28, 0.22)),
              ("PollerLV", (-2.3, F + 0.14, 2.12), (0.26, 0.28, 0.22)), ("PollerRV", (2.34, F + 0.14, 1.78), (0.26, 0.28, 0.22))]
    boxes += [(f"Einstieg{k}", (0, 1.05 - 0.3 * k - 0.1, 2.56 + 0.19 * k), (0.86, 0.2, 0.19)) for k in range(3)]
    boxes += [("Gangway", (1.82, 1.29, 2.55), (0.74, 0.26, 0.24)), ("EinstiegL", (-0.45, 1.2, 2.75), (0.05, 1.8, 0.5)), ("EinstiegR", (0.45, 1.2, 2.75), (0.05, 1.8, 0.5))]
    for name, pos, size in boxes:
        r.collider(name, pos, size)
