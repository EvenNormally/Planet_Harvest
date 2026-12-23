"""g07 Uferpumpe (Building_ShorePump): the first pump, 4 x 4 m on the shore. Designed anew for the clean mesh pass (#315-#322).

CONCEPT
Silhouette  Three masses on one plinth: on the left an open crank engine built like a ship's engine (bed frame, A-columns, a table with two
            pump cylinders, big flywheel outside), on the right a standing steel tank with tall slit windows, at the back the suction
            boom on an A-frame tower. Everything in front is low (console, gauge board, tap, booster), so the engine stays in view.
Function    water -> telescoping suction pipe -> swivel joint in the tower -> suction header -> cylinders -> discharge manifold with air
            vessel and flow window -> tank -> booster -> Port_Out. Every pipe can be followed by eye.
Materials   worn dark steel (graphite, hull), petrol for the pump cylinders and pipes, orange for what moves or is touched, brass for
            governor and fittings, cyan for operating light, glowing water behind the tank windows.
State       from 15 m: flywheel with painted fields and beacon = running; water column in the tank windows and pointer on the
            staff = fill; boom out over the water with the pipe run out = pumping, boom upright and pipe drawn in = stopped.

ANIMATIONS
PumpRig     Schwungrad0 (with crankshaft, pins, counterweights), Kolben0/1 with crossheads in guides, Pleuel0/1 on the pins; Regler and
            Reglerarm0/1; Kuehlluefter0; Warnleuchte; Zeiger0 pressure, Zeiger1 tank, Zeiger2 speed; Ventilrad0 tap, Ventilrad1 outlet;
            Fuellstand (scale y); Saugarm (swings out by 24 degrees).
working     Saugteleskop0..2 run out 0.65 m each: the strainer dives 0.9 m below the foot of the building (the old boom ended in the air);
            Siebtrommel, Wasserwirbel, Laufrad, Durchflussrad, Kuehlklappe0..3, Generatorluefter, Fahrhebel
reach       Kipphebel0/1 (change-over levers of the valve chests), Scheinwerfer (sweeps over the water)
fill        Pegelschwimmer on the staff      power  Zapfring, Schirm, Schrankluefter      always  Dachluefter, Antenne

Unity space, metres, origin = footprint centre at the foot, +z = operating side (land), -z = water.
"""
import math

from mathutils import Matrix, Vector

import g07_teile as T
import g_hilfe_pumpe as H
from g07_teile import NX, NZ, X, Y, Z, Form, across, facing, front, plan

NAME = "Building_ShorePump"
DESCRIPTION = ("Uferpumpe 4 x 4 m: offene Kurbelmaschine mit zwei Pumpenzylindern auf einem Maschinentisch, Schwungrad, Fliehkraftregler, "
               "Saugausleger mit ausfahrendem Teleskoprohr und Siebkorb ueber der Wasserseite (-z), stehender Tank mit Sichtfenstern und "
               "Pegellatte, Booster mit Laufrad am Auslass, Zapfstelle, Kuehler, Schaltschrank, Pult und Anzeigetafel.")
SIZE = 4.0
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.4
LEVELS = 1
PARTS = ("Schwungrad0", "Kolben0", "Kolben1", "Pleuel0", "Pleuel1", "Ventilrad0", "Zeiger0", "Fuellstand", "Saugarm")
ANCHORS = ("Saugpunkt",)
RIG = {"crank": 0.16, "rod": 0.62}
AO_REACH = 0.3
BUDGET = (39000, 13650, 3120)

F = 0.24                          # top of the plinth
POST = F - 0.02                   # foot of posts, 8 mm deeper than the foot plates around them
SH = (0.86, -0.3)                 # crankshaft y, z
XS = (-0.95, -0.4)                # cylinders
FLY = (-1.62, 0.56, 0.15)         # flywheel x, radius, width
BEAR = (-1.27, -0.675, -0.1)      # main bearings and columns
TABLE = (1.8, 1.875)              # table under the cylinders
PIPE_Y = 2.12                     # suction header and discharge manifold
MANI_Z, SUCK_Z = 0.18, -0.74
TANK = (1.05, -0.66)
ARM = (-0.55, 2.3, -1.42)         # swivel joint of the suction boom (about x)
HANG = -1.92                      # z of the hanging suction pipe
DIVE = 0.65                       # stroke of each of the three telescope stages
BAY = (-0.75, -0.35)              # x range of the bay the strainer hangs in
BOOST = (1.3, 0.66, 0.75)         # booster pump centre (impeller axis z)

CLEAR = (
    ("operator in front of the console", (-1.0, 0.3, 1.82), (-0.2, 2.0, 2.4), ()),
    ("walkway along the front", (-1.9, 0.3, 2.04), (1.9, 2.2, 2.6), ()),
)
UNCOVERED_OK = ()

AUDIT_MOVES = T.crank_moves(2, RIG["crank"], RIG["rod"]) + (
    ("Regler", "spin", Y, 0, 360),
    ("Reglerarm0", "turn", Z, -46, 0),
    ("Reglerarm1", "turn", Z, 0, 46),
    ("Kuehlluefter0", "spin", Y, 0, 360),
    ("Warnleuchte", "spin", Y, 0, 360),
    ("Ventilrad0", "spin", Z, 0, 300),
    ("Ventilrad1", "spin", Z, -300, 0),
    ("Zeiger0", "turn", Z, -124, 124),
    ("Zeiger1", "turn", Z, -124, 124),
    ("Zeiger2", "turn", Z, -124, 124),
    ("Fuellstand", "stretch", Y, 0.02, 1.0),
    ("Saugarm", "turn", X, 0, 24),
)
RUN = {"power": 1, "working": 1, "swing": 0.7, "fill": 0.6}
AUDIT_GROUPS = (
    {"name": "Kurbeltrieb", "parts": ("Schwungrad0", "Kolben0", "Kolben1", "Pleuel0", "Pleuel1"),
     "poses": tuple(T.pose(RIG, f"kurbel{a}", crank=a) for a in range(0, 360, 30))},
    {"name": "Saugausleger", "parts": ("Saugarm", "Saugteleskop0", "Saugteleskop1", "Saugteleskop2", "Siebtrommel", "Wasserwirbel"),
     "poses": (dict(turns={"Saugarm": (X, 12)}, slides={f"Saugteleskop{i}": (0, -DIVE / 2, 0) for i in range(3)}),
               dict(turns={"Saugarm": (X, 24)}, slides={f"Saugteleskop{i}": (0, -DIVE, 0) for i in range(3)}),
               dict(turns={"Saugarm": (X, 0)}, slides={f"Saugteleskop{i}": (0, -DIVE * 0.4, 0) for i in range(3)}))},
    {"name": "Betrieb", "parts": ("Schwungrad0", "Kolben0", "Kolben1", "Pleuel0", "Pleuel1", "Regler", "Reglerarm0", "Reglerarm1", "Saugarm", "Saugteleskop2", "Fuellstand", "Pegelschwimmer"), "poses": (T.pose(RIG, "lauf", RUN, 0.4, crank=70, fill=0.6), T.pose(RIG, "voll", {**RUN, "fill": 1}, 0.9, crank=250, fill=1.0))},
)
AUDIT_ALLOW = T.CRANK_ALLOW + (
    ("motion", "Pleuel*", "Rumpf", None, 0, "the rod never swings by itself while its crosshead stands at a dead centre: every crank angle is checked in the group Kurbeltrieb"),
)

VIEWS = (
    ("vorne", (5.4, 3.3, 6.6), (0.0, 1.4, 0.0), 33, (-2.6, 0, 1.6, 200)),
    ("hinten", (-5.4, 3.4, -6.4), (0.0, 1.35, -0.2), 33, (2.7, 0, -0.9, 250)),
    ("links", (-6.6, 2.4, 3.6), (0.0, 1.4, -0.1), 32, None),
    ("rechts", (7.2, 2.6, -2.6), (0.0, 1.4, -0.1), 32, None),
    ("oben", (2.6, 8.4, 4.4), (0.0, 0.9, -0.1), 34, None),
    ("nah_maschine", (0.6, 2.2, 2.6), (-0.8, 1.4, -0.3), 44, None),
    ("nah_front", (0.4, 1.9, 3.9), (0.35, 1.15, 0.9), 44, None),
    ("nah_kurbel", (-2.9, 1.5, 1.5), (-0.95, 1.1, -0.3), 40, None),
)
WORK_VIEWS = (
    ("vorne", (5.4, 3.3, 6.6), (0.0, 1.4, 0.0), 33, (-0.6, 0, 2.3, 180)),
    ("hinten", (-5.6, 2.6, -7.2), (0.0, 0.95, -0.9), 36, None),
    ("rechts", (8.4, 2.2, -3.2), (0.0, 1.0, -0.8), 34, None),
    ("nah_maschine", (0.6, 2.2, 2.6), (-0.8, 1.4, -0.3), 44, None),
)
WORK = RUN
WORK_SECONDS = 0.6

H.register(NAME, RIG, water=[(-40.0, 40.0, -40.0, -2.12, 0.0)], pose=lambda r: H.rig_pose(r, RIG, crank=70.0, fill=0.6))


# ------------------------------------------------------------------ plinth
def plinth(r, b):
    f, p = Form(b), plan(b)
    # a bay in the water edge: the strainer runs down past the plinth
    (b0, b1), bz = BAY, -1.73
    def slab(e, cut, d):
        q = T.cut_rect(-e, e, -e, e, cut)              # starts at the low left corner, the second point lies on the water edge
        return q[:2] + [(b0 - d, -e), (b0 - d, bz + d), (b1 + d, bz + d), (b1 + d, -e)] + q[2:]
    p.plate(slab(1.95, 0.24, 0.0), 0.0, 0.17, "graphite", 0.02, lv=2)
    p.plate(slab(1.9, 0.23, 0.02), 0.15, F - 0.012, "graphite_dark", lv=2)
    # deck plates with seams between them, the pads of the machines stand on the slab below
    us, vs = (-1.89, -1.02, 0.18, 1.0, 1.89), (-1.89, -0.98, 0.42, 1.89)
    for i in range(4):
        for j in range(3):
            if (i, j) == (1, 0):                        # around the bay
                for u0, u1, v1 in ((us[1], BAY[0] - 0.03, vs[1]), (BAY[1] + 0.03, us[2], vs[1])):
                    p.plate(T.cut_rect(u0 + 0.008, u1 - 0.008, vs[0] + 0.008, v1 - 0.008), F - 0.03, F, "floor", lv=1)
                p.plate(T.cut_rect(BAY[0] - 0.03, BAY[1] + 0.03, -1.7, vs[1] - 0.008), F - 0.03, F, "floor", lv=1)
                continue
            c = "a" if (i, j) == (0, 0) else "b" if (i, j) == (3, 0) else "c" if (i, j) == (3, 2) else "d" if (i, j) == (0, 2) else ""
            p.plate(T.cut_rect(us[i] + 0.008, us[i + 1] - 0.008, vs[j] + 0.008, vs[j + 1] - 0.008, 0.22 if c else 0, c), F - 0.03, F, "floor" if (i + j) % 2 else "floor_dark",
                    lv=1)
    # warning edge at the front, light strip below it, anchor bolts, lifting eyes
    g = front(b, 1.95)
    T.hazard_edge(g, (-1.0, 1.0), (0.075, 0.145), (-0.012, 0.014), 12)
    for s in (-1, 1):
        g.glow((s * 1.38 - 0.2, s * 1.38 + 0.2), (0.095, 0.125), (-0.01, 0.014))
        for k in (-1, 1):
            f.lathe((s * 1.8, F - 0.014, k * 1.53 + 0.0), Y, [(0.05, 0), (0.05, 0.03), (0.026, 0.034), (0.026, 0.062)], "iron", 8)
            a = across(b, s * 1.95)
            a.span((k * 1.2 - 0.12, k * 1.2 + 0.12), (0.05, 0.13), (-0.012, 0.012), "iron")
            for e in (-1, 1):
                f.screw((s * 1.962, 0.09, k * 1.2 + e * 0.085), (s, 0, 0), 0.016)


# ------------------------------------------------------------------ engine
def engine(r, b):
    f = Form(b)
    sy, sz = SH
    # ---- bed frame around an oil pan
    f.span((-1.35, -0.02), (F - 0.02, F + 0.05), (sz - 0.27, sz + 0.27), "petrol_dark", lv=0)
    for s in (-1, 1):
        f.girder((-1.4, F + 0.115, sz + s * 0.32), (0.03, F + 0.115, sz + s * 0.32), Y, 0.26, 0.11, "graphite", 0.026, 0.03, lv=2)
        for x in BEAR:
            f.span((x - 0.075, x + 0.075), (F + 0.232, F + 0.262), (sz + s * 0.32 - 0.07, sz + s * 0.32 + 0.07), "graphite_dark")
    for x in BEAR:
        f.span((x - 0.065, x + 0.065), (F + 0.03, F + 0.22), (sz - 0.3, sz + 0.3), "graphite", lv=1)
        T.bearing(f, x, sy, sz, F + 0.2)
    T.crank_drive(r, b, sy, sz, XS, RIG["crank"], RIG["rod"], FLY, (-1.77, 0.0), 0.62)
    f.lathe((0.012, sy, sz), X, [(0.1, 0), (0.1, 0.02), (0.075, 0.045)], "safety", lv=0)
    f.span((-0.08, 0.02), (sy - 0.09, sy + 0.06), (sz - 0.08, sz + 0.08), "graphite")
    # ---- A-columns, table, braces at the back
    t0, t1 = TABLE
    for x in BEAR:
        for s in (-1, 1):
            f.girder((x, F + 0.24, sz + s * 0.325), (x, t0 + 0.02, sz + s * 0.235), Z, 0.085, 0.075, "hull_dark", 0.016, 0.018, lv=2)
            f.span((x - 0.055, x + 0.055), (t0 - 0.03, t0 + 0.01), (sz + s * 0.236 - 0.06, sz + s * 0.236 + 0.06), "graphite")
    def back(y):
        return sz - 0.325 + 0.09 * (y - F - 0.24) / (t0 - F - 0.22) - 0.03
    for a, c in ((BEAR[0], BEAR[1] - 0.07), (BEAR[2], BEAR[1] + 0.07)):
        f.strut((a, 0.62, back(0.62)), (c, 1.7, back(1.7)), 0.05, 0.016, "hull_dark", up=Z)
    f.span((-1.68, 0.04), (t0, t1), (sz - 0.3, sz + 0.3), "graphite", 0.012, lv=2)
    f.span((-1.7, 0.06), (t0 + 0.018, t1 - 0.018), (sz + 0.28, sz + 0.314), "safety", lv=1)
    f.span((-1.3, -0.06), (t0 + 0.03, t0 + 0.045), (sz + 0.30, sz + 0.32), "glow_cyan", lv=1)
    # ---- crosshead guides, glands
    for x in XS:
        for s in (-1, 1):
            f.span((x - 0.036, x + 0.036), (1.225, t0 + 0.02), (sz + s * 0.151 - 0.02, sz + s * 0.151 + 0.02), "chrome", lv=1)
            f.span((x - 0.012, x + 0.012), (1.26, t0 + 0.012), (sz + s * 0.165, sz + s * 0.2), "hull_dark")
        f.ring((x, 0, sz), Y, 0.046, 0.076, 1.778, t0 + 0.012, "brass", 14)
    # ---- drive of the governor: closed upright shaft from the first bearing, gear box on the table
    gx = -1.5
    f.tube((BEAR[0], sy + 0.08, sz), (BEAR[0], t0 + 0.02, sz), 0.036, "iron", lv=0)
    f.span((-1.6, BEAR[0] + 0.03), (t1 - 0.012, t1 + 0.09), (sz - 0.07, sz + 0.07), "hull_dark", lv=1)
    T.governor(r, b, (gx, t1 + 0.09, sz))
    # ---- cylinders with valve chest, cover, change-over lever
    py = PIPE_Y
    for i, x in enumerate(XS):
        f.lathe((x, t1 - 0.012, sz), Y, [(0.195, 0), (0.195, 0.042), (0.158, 0.055), (0.158, 0.44), (0.185, 0.453), (0.185, 0.5), (0.12, 0.545), (0.12, 0.575)], "petrol", lv=2)
        f.screws((x, t1 + 0.03, sz), Y, 0.176, 8, 0.013)
        f.screws((x, t1 + 0.488, sz), Y, 0.168, 8, 0.013)
        for y in (0.105, 0.36):
            T.collar(f, (x, t1 + y, sz), Y, 0.158, 0.03, "safety" if y > 0.2 else "graphite", lv=1 if y > 0.2 else 0)
        f.span((x - 0.09, x + 0.09), (py - 0.13, py + 0.17), (sz + 0.1, sz + 0.355), "petrol_dark", lv=1)
        f.frame((x - 0.098, x + 0.098), (py - 0.138, py + 0.178), (sz + 0.31, sz + 0.342), 0.022, "graphite")
        f.ring((x, py + 0.16, sz + 0.265), Y, 0.05, 0.068, 0.0, 0.1, "brass", 14)
        y = 2.6
        for s in (-1, 1):
            f.span((x + s * 0.034 - 0.009, x + s * 0.034 + 0.009), (t1 + 0.545, y + 0.03), (sz - 0.03, sz + 0.03), "graphite")
        k = r.moving(f"Kipphebel{i}", (x, y, sz), b, "Turn", X, 9 if i == 0 else -9, "swing", "change-over lever of the valve chest rocks and works its spindle")
        q = Form(k)
        q.tube((x - 0.05, y, sz), (x + 0.05, y, sz), 0.014, "chrome")
        side = [(sz - 0.17, y - 0.016), (sz - 0.02, y - 0.034), (sz + 0.282, y - 0.016), (sz + 0.289, y + 0.012), (sz + 0.02, y + 0.034), (sz - 0.17, y + 0.018)]
        across(k).plate(side, x - 0.019, x + 0.019, "safety", lv=1)
        q.tube((x, y - 0.19, sz + 0.265), (x, y + 0.03, sz + 0.265), 0.01, "chrome")
        q.lathe((x - 0.045, y, sz - 0.19), X, [(0.04, 0), (0.05, 0.012), (0.05, 0.078), (0.04, 0.09)], "graphite", 10)
        # branches
        T.pipe(f, [(x, py, sz + 0.13), (x, py, MANI_Z)], 0.056, "petrol", lv=2)
        T.flange(f, (x, py, sz + 0.355), Z, 0.056, "graphite", 6, 0.028)
        T.pipe(f, [(x, py, SUCK_Z), (x, py, sz - 0.12)], 0.056, "hull_dark", lv=1)
        T.flange(f, (x, py, sz - 0.19), NZ, 0.056, "graphite", 6, 0.028, 0.05)
    # ---- lubricator on the table: thin lines to the glands and bearings
    lx, lz = -0.12, sz + 0.13
    f.span((lx - 0.075, lx + 0.075), (t1 - 0.01, t1 + 0.13), (lz - 0.05, lz + 0.05), "brass", lv=0)
    f.span((lx - 0.085, lx + 0.085), (t1 + 0.12, t1 + 0.145), (lz - 0.06, lz + 0.06), "graphite")
    for k in range(3):
        f.lathe((lx - 0.045 + 0.045 * k, t1 + 0.14, lz), Y, [(0.013, 0), (0.013, 0.03), (0.02, 0.034), (0.02, 0.05)], "safety", 6)
    # ---- discharge manifold with air vessel and flow window, into the tank
    T.pipe(f, [(-1.12, py, MANI_Z), (0.13, py, MANI_Z), (0.13, py, -0.44), (0.462, py, -0.44)], 0.075, "petrol", 0.2, lv=2)
    T.flange(f, (-1.12, py, MANI_Z), NX, 0.075, "graphite", 6, 0.035, 0.03)
    T.joint(f, (-0.13, py, MANI_Z), X, 0.075)
    T.joint(f, (0.13, py, -0.1), Z, 0.075)
    T.flange(f, (0.375, py, -0.44), NX, 0.075, "graphite", 6, 0.03, 0.03)
    f.lathe((-0.675, py + 0.05, MANI_Z), Y, [(0.055, 0), (0.055, 0.1), (0.135, 0.15), (0.14, 0.2), (0.14, 0.4), (0.11, 0.48), (0.045, 0.53), (0.03, 0.535), (0.03, 0.57)], "brass", lv=2)
    T.collar(f, (-0.675, py + 0.36, MANI_Z), Y, 0.14, 0.035, "safety", lv=1)
    T.collar(f, (-0.675, py + 0.24, MANI_Z), Y, 0.14, 0.016, "graphite")
    T.flow_window(r, b, (-0.675, py, MANI_Z), 0.075, 0.1, 0.125)
    # ---- low guard rail around the flywheel
    T.railing(f, [(-1.5, F, 0.4), (-1.86, F, 0.4), (-1.86, F, -0.97), (-1.5, F, -0.97)], 0.72, "safety", 0.7)


# ------------------------------------------------------------------ suction side
def suction(r, b):
    f = Form(b)
    ax, ay, az = ARM
    py = PIPE_Y
    # ---- tower: two A-frames, swivel joint between them
    for s in (-1, 1):
        x = ax + s * 0.27
        for z0, z1 in ((-1.17, az + 0.055), (-1.72, az - 0.055)):
            f.girder((x, F + 0.008, z0), (x, ay - 0.06, z1), Z, 0.085, 0.07, "hull_dark", 0.016, 0.018, lv=2)
            f.span((x - 0.075, x + 0.075), (F - 0.012, F + 0.03), (z0 - 0.09, z0 + 0.09), "graphite_dark", lv=0)
            for e in (-1, 1):
                f.screw((x + e * 0.052, F + 0.03, z0 + 0.066), Y, 0.013)
        across(b).plate(T.outline((az, ay, 0.15), (az - 0.12, ay - 0.2), (az + 0.12, ay - 0.2), step=(24, 45, 90)[r.lod]), x - 0.045, x + 0.045, "graphite", 0.008, lv=1)
        f.tube((x, 0.98, -1.34), (x, 0.98, -1.58), 0.022, "hull_dark", lv=0)
        T.flange(f, (x + s * 0.045, ay, az), (s, 0, 0), 0.075, "safety", 6, 0.03)
    f.tube((ax - 0.27, 1.45, -1.271), (ax + 0.27, 1.45, -1.271), 0.024, "hull_dark", lv=0)
    f.tube((ax - 0.27, 0.62, -1.655), (ax + 0.27, 0.62, -1.655), 0.024, "hull_dark", lv=0)
    f.tube((ax - 0.3, ay, az), (ax + 0.36, ay, az), 0.075, "chrome", lv=2)
    f.lathe((ax + 0.34, ay, az), X, [(0.09, 0), (0.09, 0.03), (0.05, 0.06)], "graphite")
    # ---- header: from the swivel joint behind the cylinders
    T.pipe(f, [(ax - 0.28, ay, az), (-1.12, ay, az), (-1.12, py, SUCK_Z), (-0.2, py, SUCK_Z)], 0.07, "hull_dark", 0.2, lv=2)
    T.flange(f, (-0.2, py, SUCK_Z), X, 0.07, "graphite", 6, 0.035, 0.03)
    T.joint(f, (-0.68, py, SUCK_Z), X, 0.07)
    T.collar(f, (-1.12, (ay + py) / 2, (az + SUCK_Z) / 2), (0, py - ay, SUCK_Z - az), 0.07, 0.04, "safety", lv=0)
    # ---- the boom (PumpRig swings it out by 24 degrees)
    a = r.part("Saugarm", pivot=ARM, parent=b)
    q = Form(a)
    q.ring((ax, ay, az), X, 0.082, 0.142, -0.1, 0.1, "safety", (20, 12, 8)[r.lod], 0.008, lv=2)
    for s in (-1, 1):
        q.ring((ax + s * 0.1, ay, az), X, 0.084, 0.165, -0.018, 0.018, "graphite", (20, 12, 8)[r.lod], lv=0)
    q.line([(ax, ay, az - 0.11), (ax, ay, HANG), (ax, 0.78, HANG)], 0.1, "petrol", 0.2, lv=2)
    T.collar(q, (ax, ay, az - 0.2), Z, 0.1, 0.05, "graphite", lift=0.03)
    q.tube((ax, 0.77, HANG), (ax, 0.9, HANG), 0.125, "graphite", lv=1)
    T.collar(q, (ax, 1.6, HANG), Y, 0.1, 0.06, "safety", lv=1)
    T.collar(q, (ax, 1.25, HANG), Y, 0.1, 0.03, "graphite")
    # counterweight behind the joint, truss above the elbow
    q.span((ax - 0.045, ax + 0.045), (ay - 0.05, ay + 0.05), (az + 0.12, az + 0.36), "graphite", lv=2)
    q.span((ax - 0.13, ax + 0.13), (ay - 0.12, ay + 0.12), (az + 0.32, az + 0.54), "graphite", 0.012, lv=2)
    front(a, az + 0.54).span((ax - 0.105, ax + 0.105), (ay - 0.03, ay + 0.03), (-0.01, 0.012), "safety")
    q.tube((ax, ay + 0.12, az), (ax, ay + 0.34, az), 0.024, "iron", lv=1)
    q.tube((ax, ay + 0.32, az), (ax, ay + 0.06, HANG + 0.08), 0.013, "chrome", lv=1)
    q.tube((ax, ay + 0.32, az), (ax, ay + 0.1, az + 0.42), 0.013, "chrome", lv=1)
    # ---- telescope, strainer drum, inducer
    parent, y1 = a, 0.78
    for i, rad in enumerate((0.084, 0.068, 0.052)):
        p = r.moving(f"Saugteleskop{i}", (ax, 1.45 - 0.04 * i, HANG), parent, "Slide", Y, -DIVE, "working",
                     "telescope stage of the suction pipe runs out until the strainer hangs in the water", bright=True)
        low = y1 - 0.042 * (i + 1)
        w = Form(p)
        w.tube((ax, low, HANG), (ax, low + 0.79, HANG), rad * (1, 1, 0.68)[r.lod], "chrome", lv=2)
        w.tube((ax, low - 0.004, HANG), (ax, low + 0.034, HANG), rad + 0.02, "safety" if i == 1 else "graphite", lv=1)
        parent = p
    w = Form(parent)
    foot = y1 - 0.126
    w.lathe((ax, 0.0, HANG), Y, [(0.022, 0.36), (0.022, foot - 0.03), (0.1, foot - 0.018), (0.1, foot + 0.006)], "iron", lv=1)
    r.anchor("Saugpunkt", (ax, 0.56, HANG), parent)
    p = r.moving("Siebtrommel", (ax, 0.56, HANG), parent, "Spin", Y, 90, "working", "strainer drum turns and sheds weeds")
    q = Form(p)
    top, low = foot - 0.036, 0.41
    q.ring((ax, 0, HANG), Y, 0.044, 0.142, top - 0.028, top, "safety", lv=2)
    q.ring((ax, 0, HANG), Y, 0.044, 0.142, low, low + 0.028, "safety", lv=2)
    n = (14, 8, 0)[r.lod]
    if r.lod == 2:
        q.tube((ax, low + 0.015, HANG), (ax, top - 0.015, HANG), 0.11, "chrome", lv=2)
    for k in range(n):
        x, z = T.polar(ax, HANG, 0.128 if r.lod == 0 else 0.116, 360 * k / n)
        q.tube((x, low + 0.02, z), (x, top - 0.02, z), 0.0085 if r.lod == 0 else 0.0105, "chrome", 5, lv=1)
    q.ring((ax, 0, HANG), Y, 0.113, 0.143, 0.515, 0.531, "iron")
    p = r.moving("Wasserwirbel", (ax, 0.352, HANG), parent, "Spin", Y, -260, "working", "inducer below the strainer draws the water in")
    Form(p).rotor((ax, 0.352, HANG), Y, 0.13, 3, 0.036, 0.06, "glow_water", "graphite", lv=1)


# ------------------------------------------------------------------ tank
def tank(r, b):
    f = Form(b)
    tx, tz = TANK
    n = (24, 24, 12)[r.lod]
    m = n // 12
    f.lathe((tx, F - 0.012, tz), Y, [(0.6, 0), (0.6, 0.04), (0.57, 0.05), (0.57, 0.36)], "graphite", n, lv=2)
    s = f.sub(Matrix.Translation((tx, 0, tz)) @ Matrix.Rotation(math.radians(15), 4, 'Y'))
    w0, w1 = 0.86, 2.46
    s.shell((0, 0, 0), 0.6, 0.66, 0.54, 2.66, n, [(m, 2 * m, w0, w1), (3 * m, 4 * m, w0, w1), (8 * m, 9 * m, w0, w1)], "hull", lv=2)
    f.lathe((tx, 0.72, tz), Y, [(0.625, 0), (0.625, 0.092)], "graphite_dark", n, lv=1)
    p = r.part("Fuellstand", pivot=(tx, 0.8, tz), parent=b)
    Form(p).lathe((tx, 0.8, tz), Y, [(0.572, 0), (0.572, 1.7)], "glow_water", n, lv=2)
    for y, h, c, lv in ((0.6, 0.07, "graphite", 0), (0.8, 0.05, "safety", 1), (1.36, 0.036, "graphite", 1), (1.92, 0.036, "graphite", 1), (2.52, 0.06, "safety", 2)):
        f.ring((tx, y, tz), Y, 0.632, 0.688, -h / 2, h / 2, c, n, lv=lv)
    # frames at both sides of every window
    for a0 in (15, 75, 225):
        for a in (a0 - 2.4, a0 + 32.4):
            x, z = T.polar(tx, tz, 0.668, a)
            g = facing(b, (x, 0, z), (math.cos(math.radians(a)), 0, math.sin(math.radians(a))))
            g.span((-0.019, 0.019), (0.79, 2.53), (-0.03, 0.012), "graphite", lv=0)
    # ---- roof platform with rail, hatch, ventilator, beacon
    f.lathe((tx, 2.63, tz), Y, [(0.7, 0), (0.72, 0.02), (0.72, 0.08), (0.7, 0.095)], "graphite", n, lv=2)
    top = 2.725
    f.torus((tx, top + 0.4, tz), Y, 0.665, 0.02, "safety", (32, 16, 10)[r.lod], 6, lv=1)
    for k in range(8):
        x, z = T.polar(tx, tz, 0.665, 22.5 + 45 * k)
        f.tube((x, top - 0.012, z), (x, top + 0.4, z), 0.015, "graphite", 6, lv=0 if k % 2 else 1)
    f.lathe((tx - 0.3, top - 0.012, tz + 0.3), Y, [(0.17, 0), (0.17, 0.05), (0.15, 0.062)], "hull_dark", lv=0)
    f.line([(tx - 0.38, top + 0.03, tz + 0.3), (tx - 0.38, top + 0.09, tz + 0.3), (tx - 0.22, top + 0.09, tz + 0.3), (tx - 0.22, top + 0.03, tz + 0.3)], 0.011, "safety", 0.03, 5)
    f.tube((tx - 0.28, top - 0.01, tz - 0.22), (tx - 0.28, top + 0.05, tz - 0.22), 0.13, "graphite", lv=1)
    T.vent_head(r, "Dachluefter", (tx - 0.28, top + 0.05, tz - 0.22), b, 0.17, 0.26)
    T.beacon(r, b, (tx + 0.24, top + 0.2, tz + 0.12), top - 0.012)
    # ---- ladder
    z = tz - 0.3
    T.ladder(f, (tx + 0.8, F, z), 2.86, 0.36, X)
    for y in (0.95, 2.2):
        for s_ in (-1, 1):
            zz = z + s_ * 0.18
            f.tube((tx + 0.8, y, zz), (tx + math.sqrt(0.64 ** 2 - (zz - tz) ** 2) - 0.01, y, zz), 0.014, "iron", 6)
    # ---- staff with pointer
    sx, sz = 0.58, -0.075
    g = front(b, sz)
    g.span((sx - 0.055, sx + 0.055), (0.78, 2.54), (-0.03, 0.0), "graphite", lv=1)
    g.span((sx - 0.037, sx + 0.037), (0.8, 2.52), (-0.01, 0.0045), "hull", lv=1)
    for k in range(9):
        g.span((sx - 0.03, sx + (0.026 if k % 4 == 0 else 0.0)), (0.872 + k * 0.195 - 0.006, 0.872 + k * 0.195 + 0.006), (-0.004, 0.0075), "safety" if k % 4 == 0 else "graphite_dark")
    for y in (1.05, 2.27):
        f.tube((sx, y, sz - 0.02), (sx, y, sz - 0.16), 0.018, "iron", lv=0)
    p = r.moving("Pegelschwimmer", (sx, 0.872, sz), b, "Slide", Y, 1.56, "fill", "pointer on the staff rises with the water in the tank")
    q = front(p, sz)
    q.span((sx - 0.085, sx + 0.085), (0.846, 0.898), (0.012, 0.034), "safety", lv=1)
    for s_ in (-1, 1):
        q.span((sx + s_ * 0.075 - 0.012, sx + s_ * 0.075 + 0.012), (0.852, 0.892), (-0.022, 0.02), "graphite")
    q.plate([(sx + 0.075, 0.846), (sx + 0.14, 0.872), (sx + 0.075, 0.898)], 0.014, 0.032, "safety", lv=1)
    # overflow: from below the roof down into the deck, back to the water
    a = math.radians(292)
    dx, dz = math.cos(a), math.sin(a)
    f.line([(tx + dx * 0.63, 2.34, tz + dz * 0.63), (tx + dx * 0.79, 2.34, tz + dz * 0.79), (tx + dx * 0.79, F - 0.02, tz + dz * 0.79)], 0.045, "petrol", 0.1, lv=1)
    g = facing(b, (tx + dx * 0.655, 2.34, tz + dz * 0.655), (dx, 0, dz))
    g.lathe((0, 0, -0.02), Z, [(0.082, 0), (0.082, 0.036)], "graphite")
    f.lathe((tx + dx * 0.79, F - 0.013, tz + dz * 0.79), Y, [(0.085, 0), (0.085, 0.038)], "graphite")
    f.screws((tx + dx * 0.79, F + 0.025, tz + dz * 0.79), Y, 0.066, 6, 0.01)
    for y in (0.95, 1.7):
        f.strut((tx + dx * 0.64, y, tz + dz * 0.64), (tx + dx * 0.79, y, tz + dz * 0.79), 0.05, 0.02, "graphite", up=Y)
        T.collar(f, (tx + dx * 0.79, y, tz + dz * 0.79), Y, 0.045, 0.05, "graphite")
    # manhole with bolted cover, handle and hinge
    a = math.radians(322)
    g = facing(b, (tx + math.cos(a) * 0.655, 1.12, tz + math.sin(a) * 0.655), (math.cos(a), 0, math.sin(a)))
    g.lathe((0, 0, -0.042), Z, [(0.19, 0), (0.19, 0.067)], "graphite", lv=1)
    g.lathe((0, 0, 0.012), Z, [(0.205, 0), (0.205, 0.03), (0.15, 0.045)], "hull_dark", lv=0)
    g.screws((0, 0, 0.042), Z, 0.18, 10, 0.013)
    g.line([(-0.07, -0.02, 0.045), (-0.07, -0.02, 0.095), (0.07, -0.02, 0.095), (0.07, -0.02, 0.045)], 0.012, "safety", 0.03, 6)
    # rivet rows on the shell
    if r.lod == 0:
        for y in (0.69, 2.59):
            for k in range(24):
                a = math.radians(15 * k + 7.5)
                if y > 2 or not 280 < 15 * k + 7.5 < 300:
                    f.screw((tx + math.cos(a) * 0.654, y, tz + math.sin(a) * 0.654), (math.cos(a), 0, math.sin(a)), 0.012, "graphite")
    # booster suction pipe
    x, y, zb = BOOST
    T.pipe(f, [(x, y, tz + 0.55), (x, y, zb)], 0.095, "petrol", lv=1)
    T.flange(f, (x, y, 0.07), NZ, 0.095, "graphite", 6, 0.034)
    T.joint(f, (x, y, 0.34), Z, 0.095)


# ------------------------------------------------------------------ outlet and tap
def outlet(r, b):
    f = Form(b)
    x, y, z = BOOST
    f.span((x - 0.27, x + 0.3), (F - 0.012, F + 0.05), (z - 0.16, z + 0.16), "graphite_dark", lv=2)
    for s in (-1, 1):
        f.span((x + s * 0.16 - 0.03, x + s * 0.16 + 0.03), (F + 0.03, y - 0.1), (z - 0.085, z + 0.085), "graphite", lv=2)
    end, d, half = T.volute(b, (x, y, z), Z, 0.2, 0.3, 0.2, 0.26, "petrol", 30)
    T.flange(f, end, d, 0.085, "graphite", 6, 0.034, 0.02)
    px, _, pz = 2.3, 1.1, 0.75
    T.pipe(f, [(end[0], end[1] + (0.008 if r.lod < 2 else -0.04), z), (end[0], 1.1, z), (1.98, 1.1, pz)], 0.075, "petrol", 0.17, lv=2)
    # impeller behind three guard bars
    f.ring((x, y, z), Z, 0.155, 0.195, 0.085, 0.19, "safety", lv=1)
    f.lathe((x, y, z + 0.078), Z, [(0.165, 0), (0.165, 0.032)], "graphite_dark", lv=1)
    p = r.moving("Laufrad", (x, y, z + 0.145), b, "Spin", Z, -720, "working", "impeller of the booster pump, seen through its guard")
    Form(p).rotor((x, y, z + 0.145), Z, 0.14, 5, 0.034, 0.055, "hull", "brass", lv=1)
    for k in range(3):
        a = math.radians(90 + 120 * k)
        f.strut((x + 0.012 * math.cos(a), y + 0.012 * math.sin(a), z + 0.186), (x + 0.175 * math.cos(a), y + 0.175 * math.sin(a), z + 0.186), 0.014, 0.012, "graphite", up=Z)
    f.lathe((x, y, z + 0.178), Z, [(0.026, 0), (0.026, 0.02)], "graphite", 8)
    # valve and nozzle
    vx = 1.79
    T.valve(f, (vx, 1.1, pz), X, 0.075, "graphite", (0, 0, 0.255), lv=1)
    T.handwheel(r, "Ventilrad1", (vx, 1.1, pz + 0.285), 0.13, b)
    f.ring((1.955, 1.1, pz), X, 0.06, 0.12, 0, 0.032, "graphite", lv=1)
    f.ring((1.98, 1.1, pz), X, 0.05, 0.096, 0, 0.075, "safety", lv=2)
    f.tube((1.96, 1.1, pz), (1.995, 1.1, pz), 0.055, "water_dark", lv=0)
    f.tube((1.9, POST, pz), (1.9, 1.05, pz), 0.032, "graphite", lv=0)
    r.anchor("Port_Out", (2.3, 1.1, 0.75), b)
    tap(r, b, f)


def tap(r, b, f):
    x, z = 0.12, 0.78
    f.span((x - 0.2, x + 0.2), (F - 0.012, F + 0.04), (z - 0.36, z + 0.28), "graphite_dark", lv=1)
    f.span((x - 0.16, x + 0.16), (POST, 1.34), (z - 0.3, z), "hull", 0.02, lv=2)
    f.span((x - 0.175, x + 0.175), (1.3, 1.4), (z - 0.315, z + 0.03), "graphite", 0.012, lv=1)
    g = front(b, z)
    g.span((x - 0.125, x + 0.125), (0.42, 0.86), (-0.02, 0.006), "graphite_dark", lv=0)
    g.frame((x - 0.14, x + 0.14), (0.4, 0.88), (-0.014, 0.022), 0.022, "safety", lv=0)
    # drip tray with bars
    p = plan(b, F + 0.03)
    p.frame((x - 0.16, x + 0.16), (z + 0.01, z + 0.25), (0.0, 0.05), 0.02, "iron", lv=0)
    for k in range(5):
        f.span((x - 0.15, x + 0.15), (F + 0.05, F + 0.062), (z + 0.052 + k * 0.038, z + 0.064 + k * 0.038), "iron")
    # spout inside the lit ring
    y = 0.74
    f.line([(x, y, z - 0.03), (x, y, z + 0.15), (x, y - 0.13, z + 0.15)], 0.03, "chrome", 0.08, lv=0)
    f.lathe((x, y, z - 0.01), Z, [(0.058, 0), (0.058, 0.03)], "graphite")
    ring = r.moving("Zapfring", (x, y, z + 0.034), b, "Spin", Z, 90, "power", "lit ring around the spout: the tap is ready")
    q = front(ring, z + 0.034).shift(x, y)
    q.ring((0, 0, 0), Z, 0.074, 0.088, -0.009, 0.009, "graphite")
    for k in range(3):
        a0 = 120 * k + 10
        o, i_ = H.arc((0, 0), 0.1, a0, a0 + 80, 6), H.arc((0, 0), 0.084, a0 + 80, a0, 6)
        q.plate(o + i_, -0.006, 0.013, "glow_cyan", lv=0)
    # tap valve
    y = 1.08
    f.lathe((x, y, z - 0.012), Z, [(0.075, 0), (0.075, 0.032), (0.045, 0.045), (0.045, 0.095), (0.02, 0.1), (0.02, 0.135)], "graphite", lv=0)
    T.handwheel(r, "Ventilrad0", (x, y, z + 0.145), 0.125, b)
    g.glow((x - 0.1, x + 0.1), (1.235, 1.255), (-0.01, 0.012))
    # filling hose, coiled on its hook at the side
    for k in range(3):
        f.torus((x - 0.192 - 0.034 * k, 0.93 - 0.012 * k, z - 0.15), X, 0.13 - 0.006 * k, 0.0165, "hose", 20, 6, lv=1 if k == 1 else 0)
    f.tube((x - 0.15, 1.045, z - 0.15), (x - 0.3, 1.045, z - 0.15), 0.017, "iron", lv=1)
    f.tube((x - 0.292, 1.045, z - 0.15), (x - 0.304, 1.045, z - 0.15), 0.032, "safety", 8)
    # supply from the tank, support
    T.pipe(f, [(0.62, 0.52 + 0.1, -0.3), (0.3, 0.62, 0.05), (x, 0.62, 0.3), (x, 0.62, z - 0.28)], 0.045, "petrol", 0.12, lv=1)
    T.flange(f, (x, 0.62, z - 0.3), NZ, 0.045, "graphite", 6, 0.026)


# ------------------------------------------------------------------ radiator, cabinet
def radiator(r, b):
    f = Form(b)
    x0, x1, z0, z1, top = -1.88, -1.22, -1.88, -1.08, 1.17
    xm, zm = (x0 + x1) / 2, (z0 + z1) / 2
    for x in (x0 + 0.05, x1 - 0.05):
        for z in (z0 + 0.05, z1 - 0.05):
            f.span((x - 0.045, x + 0.045), (F - 0.012, top - 0.02), (z - 0.045, z + 0.045), "graphite", lv=1)
    f.span((x0 + 0.07, x1 - 0.03), (F + 0.1 if r.lod < 2 else POST, top - 0.03), (z0 + 0.03, z1 - 0.03), "graphite_dark", lv=2)
    # fins between the posts at the back and the front
    for s, z in ((-1, z0 + 0.03), (1, z1 - 0.03)):
        n = (13, 6, 0)[r.lod]
        for k in range(n):
            x = x0 + 0.13 + (x1 - x0 - 0.23) * k / (n - 1)
            f.span((x - 0.007, x + 0.007), (F + 0.14, top - 0.07), (z - 0.012, z + 0.02) if s > 0 else (z - 0.02, z + 0.012), "hull_dark", lv=1)
    g = plan(b, top)
    g.holed((x0, x1), (z0, z1), (-0.05, 0.03), (xm, zm), 0.27, "graphite", 28, lv=2)
    f.lathe((xm, top - 0.035, zm), Y, [(0.29, 0), (0.29, 0.02)], "graphite_dark", lv=1)
    f.ring((xm, top, zm), Y, 0.282, 0.312, 0.018, 0.12, "safety", (24, 14, 8)[r.lod], lv=1)
    p = r.part("Kuehlluefter0", pivot=(xm, top + 0.055, zm), parent=b)
    Form(p).rotor((xm, top + 0.055, zm), Y, 0.245, 6, 0.06, 0.08, "hull_shade", "graphite", (42, 26), (0.34, 0.5), lv=1)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        f.strut((xm + 0.02 * math.cos(a), top + 0.112, zm + 0.02 * math.sin(a)), (xm + 0.295 * math.cos(a), top + 0.112, zm + 0.295 * math.sin(a)), 0.016, 0.01, "graphite")
    f.torus((xm, top + 0.112, zm), Y, 0.15, 0.006, "graphite", 20, 4)
    f.lathe((xm, top + 0.102, zm), Y, [(0.04, 0), (0.04, 0.024)], "graphite", 8)
    # shutters on the outer side, axis z
    for k in range(4):
        y = F + 0.24 + 0.2 * k
        p = r.moving(f"Kuehlklappe{k}", (x0 + 0.035, y, zm), b, "Turn", Z, 35, "working", "shutter of the radiator opens while the engine runs")
        q = Form(p)
        q.span((x0 + 0.027, x0 + 0.043), (y - 0.085, y + 0.085), (z0 + 0.115, z1 - 0.115), "safety" if k == 3 else "hull", lv=1)
        q.tube((x0 + 0.035, y, z0 + 0.09), (x0 + 0.035, y, z1 - 0.09), 0.0135, "chrome", lv=0)
    # coolant lines to the engine bed
    for k, (y, col) in enumerate(((0.42, "hose"), (0.62, "red"))):
        zz = z1 - 0.18 - 0.16 * k
        f.line([(x1 - 0.06, y, zz), (x1 + 0.1 + 0.07 * k, y, zz), (x1 + 0.1 + 0.07 * k, y - 0.08, sz_bed())], 0.024, col, 0.12, lv=0)


def sz_bed():
    return SH[1] - 0.33


def cabinet(r, b):
    f = Form(b)
    x0, x1, z0, z1, top = -1.86, -1.14, 1.2, 1.68, 1.2
    f.span((x0 + 0.03, x1 - 0.03), (F - 0.012, F + 0.07), (z0 + 0.03, z1 - 0.03), "graphite_dark", lv=0)
    f.span((x0, x1), (F + 0.055 if r.lod < 2 else POST, top), (z0, z1), "hull" if r.lod == 2 else "hull_dark", 0.018, lv=2)
    f.span((x0 - 0.025, x1 + 0.025), (top - 0.02, top + 0.035), (z0 - 0.025, z1 + 0.035), "graphite", 0.012, lv=1)
    g = front(b, z1)
    xm = (x0 + x1) / 2
    for s in (-1, 1):
        u = (x0 + 0.035, xm - 0.006) if s < 0 else (xm + 0.006, x1 - 0.035)
        g.span(u, (F + 0.09, top - 0.05), (-0.01, 0.016), "hull", lv=1)
        g.span((xm + s * 0.045 - 0.011, xm + s * 0.045 + 0.011), (0.72, 0.88), (0.008, 0.036), "safety", lv=0)
        for y in (0.45, 1.02):
            e = u[0] if s < 0 else u[1]
            g.tube((e, y - 0.04, 0.012), (e, y + 0.04, 0.012), 0.013, "graphite", 6)
    g.vent((x0 + 0.08, xm - 0.06), (0.36, 0.62), (0.006, 0.034), 5)
    g.glow((xm + 0.07, x1 - 0.08), (0.98, 1.01), (0.006, 0.026), lv=1)
    g.plate([(xm + 0.19, 0.42), (xm + 0.25, 0.53), (xm + 0.13, 0.53)][::-1], 0.008, 0.022, "hazard", lv=0)
    # fan on the outer side (axis x)
    y, z = 0.95, (z0 + z1) / 2
    f.ring((x0, y, z), NX, 0.12, 0.15, -0.012, 0.055, "graphite", lv=1)
    f.lathe((x0 + 0.008, y, z), NX, [(0.13, 0), (0.13, 0.014)], "graphite_dark", lv=0)
    p = r.moving("Schrankluefter", (x0 - 0.028, y, z), b, "Spin", X, -300, "power", "fan of the switch cabinet runs while there is power")
    Form(p).rotor((x0 - 0.028, y, z), NX, 0.108, 5, 0.03, 0.03, "hull_shade", "safety", lv=0)
    # ---- radio mast on the roof
    ax, az = -1.5, 1.42
    f.lathe((ax, top + 0.02, az), Y, [(0.07, 0), (0.07, 0.035), (0.03, 0.05), (0.03, 0.28)], "graphite", lv=1)
    p = r.moving("Antenne", (ax, top + 0.306, az), b, "Spin", Y, 50, "always", "antenna turns and looks for the relay")
    q = Form(p)
    y = top + 0.306
    q.lathe((ax, y, az), Y, [(0.036, 0), (0.036, 0.05), (0.02, 0.056), (0.02, 0.2)], "iron", lv=1)
    q.lathe((ax, y + 0.13, az + 0.012), Z, [(0.03, 0), (0.05, 0.02), (0.13, 0.05), (0.14, 0.062), (0.125, 0.064), (0.03, 0.034)], "hull", lv=1)
    q.tube((ax, y + 0.13, az + 0.03), (ax, y + 0.13, az + 0.13), 0.007, "chrome", 5)
    q.box((ax, y + 0.13, az + 0.134), (0.028, 0.028, 0.02), "safety")


def generator(r, b):
    """Alternator on the free end of the crankshaft's bed: driven by the belt disc, fan faces the tank side (axis x)."""
    f = Form(b)
    x0, y, z = 0.02, 0.5, 0.17
    f.span((-0.66, -0.2), (F - 0.012, F + 0.1), (z - 0.05, z + 0.2), "graphite_dark", lv=1)
    c = (-0.6, 0.45, z + 0.08)
    f.lathe(c, X, [(0.11, 0), (0.135, 0.02), (0.135, 0.3), (0.11, 0.32)], "petrol_dark", lv=1)
    for k in range(5):
        T.collar(f, (c[0] + 0.07 + 0.045 * k, c[1], c[2]), X, 0.135, 0.014, "graphite", lift=0.01)
    f.ring((c[0] + 0.3, c[1], c[2]), X, 0.105, 0.132, 0, 0.08, "safety", lv=0)
    p = r.moving("Generatorluefter", (c[0] + 0.352, c[1], c[2]), b, "Spin", X, 720, "working", "cooling fan of the alternator")
    Form(p).rotor((c[0] + 0.352, c[1], c[2]), X, 0.094, 6, 0.026, 0.03, "hull_shade", "graphite", lv=0)
    f.span((c[0] + 0.08, c[0] + 0.22), (c[1] + 0.09, c[1] + 0.18), (c[2] - 0.05, c[2] + 0.05), "graphite", lv=0)
    f.line([(c[0] + 0.15, c[1] + 0.16, c[2] + 0.03), (c[0] + 0.15, c[1] + 0.16, c[2] + 0.19), (c[0] + 0.15, F + 0.02, c[2] + 0.19), (c[0] + 0.15, F + 0.02, 1.2)], 0.018, "hose", 0.08)


# ------------------------------------------------------------------ front: board, console, lamps
def board(r, b):
    f, g = Form(b), front(b, 1.46)
    x = 0.72
    for s in (-1, 1):
        f.girder((x + s * 0.32, POST, 1.42), (x + s * 0.32, 2.0, 1.42), X, 0.07, 0.055, "graphite", 0.014, 0.016, lv=2)
        f.span((x + s * 0.32 - 0.07, x + s * 0.32 + 0.07), (F - 0.012, F + 0.03), (1.36, 1.48), "graphite_dark", lv=0)
    g.plate(T.cut_rect(x - 0.43, x + 0.43, 0.97, 2.12, 0.09), -0.025, 0.02, "hull" if r.lod == 2 else "hull_dark", 0.01, lv=2)
    g.plate(T.cut_rect(x - 0.4, x + 0.4, 1.0, 2.09, 0.08), 0.005, 0.028, "hull", lv=0)
    # sheltering hood
    across(b).plate([(1.44, 2.1), (1.62, 2.06), (1.625, 2.082), (1.45, 2.14)], x - 0.41, x + 0.41, "safety", lv=1)
    T.dial(g, (x, 1.76, 0.062), 0.23, 0.05)
    T.needle(r, "Zeiger0", (x, 1.76, 1.522), 0.23, b)
    for i, s in ((1, -1), (2, 1)):
        c = (x + s * 0.28, 1.36)
        T.dial(g, (c[0], c[1], 0.062), 0.09, 0.05, "brass", 5)
        T.needle(r, f"Zeiger{i}", (c[0], c[1], 1.522), 0.09, b)
        for k in range(3):
            g.span((x + s * 0.28 - 0.06, x + s * 0.28 + 0.06), (1.07 + 0.045 * k, 1.095 + 0.045 * k), (0.02, 0.036), "glow_cyan" if k == 2 - (s > 0) else "graphite_dark")
    T.level_marks(r, b, (x, 1.17, 1.54), 1)
    f.line([(x - 0.22, 1.02, 1.425), (x - 0.22, 0.5, 1.425), (x - 0.3, F + 0.015, 1.3), (x - 0.3, F + 0.015, 0.9)], 0.014, "hose", 0.08)


def shore(r, b):
    """Floodlight mast, lifebuoy, bollard at the water's edge."""
    f = Form(b)
    x, z = 0.08, -1.78
    f.span((x - 0.1, x + 0.1), (F - 0.012, F + 0.03), (z - 0.1, z + 0.1), "graphite_dark", lv=0)
    f.tube((x, POST, z), (x, 2.3, z), 0.038, "hull_dark", lv=2)
    f.lathe((x, 2.26, z), Y, [(0.05, 0), (0.05, 0.05), (0.035, 0.06)], "graphite")
    p = r.moving("Scheinwerfer", (x, 2.326, z), b, "Turn", Y, 28, "swing", "floodlight sweeps over the water in front of the strainer")
    q = Form(p)
    q.lathe((x, 2.326, z), Y, [(0.04, 0), (0.04, 0.03)], "iron", lv=0)
    q.span((x - 0.115, x + 0.115), (2.348, 2.366), (z - 0.02, z + 0.02), "iron", lv=0)
    for s in (-1, 1):
        q.span((x + s * 0.11 - 0.007, x + s * 0.11 + 0.007), (2.357, 2.5), (z - 0.016, z + 0.016), "iron", lv=0)
    m = facing(p, (x, 2.5, z), Vector((0, -0.42, -1)))
    m.lathe((0, 0, -0.07), Z, [(0.05, 0), (0.095, 0.03), (0.1, 0.13), (0.112, 0.135), (0.112, 0.155)], "graphite", lv=1)
    m.lathe((0, 0, 0.07), Z, [(0.09, 0), (0.09, 0.024), (0.05, 0.034)], "glow_warm", lv=1)
    m.span((-0.118, 0.118), (-0.012, 0.012), (0.0, 0.02), "iron")
    # lifebuoy
    x, z = 1.7, -1.7
    f.tube((x, POST, z), (x, 1.4, z), 0.03, "graphite", lv=1)
    f.span((x - 0.07, x + 0.07), (F - 0.012, F + 0.026), (z - 0.07, z + 0.07), "graphite_dark")
    d = Vector((1, 0, -1)).normalized()
    c = Vector((x, 1.1, z)) + d * 0.09
    T.lifebuoy(f, tuple(c), tuple(d), 0.19, 0.045)
    f.tube((x, 1.29, z), tuple(Vector((x, 1.29, z)) + d * 0.1), 0.012, "iron", lv=1)
    T.bollard(f, (0.95, F, -1.76))


def build(r):
    b = r.part("Rumpf")
    plinth(r, b)
    engine(r, b)
    suction(r, b)
    tank(r, b)
    outlet(r, b)
    radiator(r, b)
    cabinet(r, b)
    generator(r, b)
    board(r, b)
    shore(r, b)
    T.console(r, b, (-0.6, 1.05, 1.65), F)
    T.status_lamp(r, b, (1.6, 3.0, 1.6), F)
    for name, pos, size in (
            ("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9)), ("Maschine", (-0.85, 1.48, -0.3), (2, 2.5, 1.32)), ("Kuehler", (-1.55, 0.78, -1.47), (0.86, 1.1, 1.02)),
            ("Saugturm", (-0.55, 1.37, -1.67), (0.96, 2.26, 0.86)), ("Tank", (1.08, 1.6, -0.6), (1.66, 2.75, 1.56)), ("Auslass", (1.5, 0.75, 0.72), (0.9, 1, 0.62)),
            ("Zapfstelle", (0.12, 0.85, 0.7), (0.42, 1.2, 0.72)), ("Pult", (-0.68, 1.12, 1.42), (1.12, 1.76, 0.66)), ("Tafel", (0.72, 1.2, 1.46), (1.1, 1.92, 0.22)),
            ("Lampe", (1.6, 1.6, 1.6), (0.3, 2.8, 0.3)), ("Zapfleitung", (0.38, 0.5, 0.25), (0.72, 0.28, 0.6)), ("Schrank", (-1.5, 0.98, 1.45), (0.84, 1.5, 0.6)),
            ("Rettungsring", (1.72, 0.9, -1.75), (0.36, 1.4, 0.36)), ("Scheinwerfer", (0.08, 1.4, -1.78), (0.3, 2.3, 0.3)), ("Poller", (0.95, 0.4, -1.78), (0.3, 0.4, 0.3))):
        r.collider(name, pos, size)
