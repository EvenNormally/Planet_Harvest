"""g07 Uferpumpe (Building_ShorePump): the first pump, 4 x 4 m on the shore, rebuilt on the building kit.

Unity space, metres, +z = operating side (land), -z = water. Drop-in replacement of Tools/Blender/pumpen/p01_uferpumpe.py:
same footprint, origin, height limit, anchors (Bedienpult, Port_Out, Saugpunkt) and every part PumpRig moves.

Layout: open twin-cylinder engine at the back left with its crankshaft visible (drawn into Schwungrad0, the pins run under
the rods), flywheel outside on the left, radiator with fan and louvres in the rear left corner, suction boom on an A-frame
at the rear that swings out over the water, standing tank with sight glass, float rail, ladder and roof ventilator on the
right, booster pump with a visible impeller on the outlet, tap with valve, console, gauge board and status lamp in front.

Moving parts: PumpRig (pump_kit MOTION CONTRACT) drives Schwungrad0, Kolben0/1, Pleuel0/1, Regler, Reglerarm0/1,
Kuehlluefter0, Warnleuchte, Ventilrad0/1, Zeiger0..2, Fuellstand and Saugarm; everything declared with r.moving(...)
belongs to the building motion table (BuildingRig signals).
"""
import math

from mathutils import Matrix, Vector

import g_hilfe_pumpe as H
from g_hilfe_pumpe import K, Pen, X, Y, Z, axis_frame, beam, pipe, flange

NAME = "Building_ShorePump"
DESCRIPTION = ("Uferpumpe 4 x 4 m: offene Zweizylinder-Maschine mit sichtbarer Kurbelwelle und Schwungrad, Fliehkraftregler, "
               "Kuehler mit Luefter und Klappen, schwenkbarer Saugausleger ueber der Wasserseite (-z), stehender Tank mit "
               "Schauglas, Pegelschwimmer und Dachluefter, Booster mit Laufrad am Auslass, Zapfstelle, Pult und Anzeigetafel.")
SIZE = 4.0
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.4
LEVELS = 1
PARTS = ("Schwungrad0", "Kolben0", "Kolben1", "Pleuel0", "Pleuel1", "Ventilrad0", "Zeiger0", "Fuellstand", "Saugarm")
ANCHORS = ("Saugpunkt",)
RIG = {"crank": 0.16, "rod": 0.62}
AO_REACH = 0.3

SH = (0.86, -0.3)                 # crankshaft y, z
XS = (-0.95, -0.4)                # cylinders
FLY = (-1.62, 0.56, 0.16)         # flywheel x, radius, width
TANK = (1.0, -0.6)
TANK_R = 0.7
ARM = (-0.55, 2.35, -1.5)         # pivot of the suction boom (about x)
HANG = -1.92                      # z of the hanging suction pipe
BOOST = (1.35, 0.62, 0.78)        # booster pump centre (impeller axis z)
MANI = (2.28, 0.02)               # discharge manifold y, z
SUCK = (1.97, -0.64)              # suction header y, z

CLEAR = (
    ("operator in front of the console", (-1.0, 0.3, 1.82), (-0.2, 2.0, 2.4), ()),
    ("walkway along the front", (-1.9, 0.3, 2.04), (1.9, 2.2, 2.6), ()),
)
UNCOVERED_OK = ()

VIEWS = (
    ("vorne", (6.2, 3.6, 7.6), (0.0, 1.35, 0.0), 34, (-1.2, 0, 2.7, 200)),
    ("hinten", (-6.0, 3.9, -7.4), (0.0, 1.25, -0.2), 34, (2.7, 0, -0.9, 250)),
    ("links", (-8.2, 2.4, 1.5), (0.0, 1.3, -0.2), 32, (-2.7, 0, 2.3, 250)),
    ("oben", (3.0, 9.5, 5.0), (0.0, 0.9, -0.1), 38, (-1.2, 0, 2.7, 200)),
    ("nah_maschine", (1.5, 2.6, 2.6), (-0.75, 1.55, -0.3), 46, None),
    ("nah_front", (0.6, 1.7, 4.2), (0.4, 1.1, 0.9), 44, None),
)
WORK_VIEWS = (
    ("vorne", (6.2, 3.6, 7.6), (0.0, 1.35, 0.0), 34, (-1.2, 0, 2.7, 200)),
    ("hinten", (-5.5, 3.2, -7.8), (0.0, 1.2, -0.6), 36, (2.7, 0, -0.9, 250)),
    ("nah_maschine", (1.5, 2.6, 2.6), (-0.75, 1.55, -0.3), 46, None),
)
WORK = {"power": 1, "working": 1, "swing": 0.7, "fill": 0.6}
WORK_SECONDS = 0.6

H.register(NAME, RIG, water=[(-40.0, 40.0, -40.0, -2.12, 0.0)],
           pose=lambda r: H.rig_pose(r, RIG, crank=70.0, fill=0.6))


# ------------------------------------------------------------------ engine
def engine(r, b):
    sy, sz = SH
    pen = Pen(b)
    head, cyl1 = H.crank_engine(r, b, SH, XS, RIG["crank"], RIG["rod"], FLY, bore=0.17, ends=(-1.33, -0.02), floor=0.24)
    # flywheel guard: hazard striped arc on two posts
    fx, fr, fw = FLY
    for k in range(9):
        a0, a1 = math.radians(18 + k * 16), math.radians(34 + k * 16)
        p0 = (fx, sy + (fr + 0.08) * math.sin(a0), sz + (fr + 0.08) * math.cos(a0))
        p1 = (fx, sy + (fr + 0.08) * math.sin(a1), sz + (fr + 0.08) * math.cos(a1))
        beam(pen, p0, p1, fw + 0.1, 0.03, "hazard" if k % 2 == 0 else "graphite_dark", lv=1 if k % 2 == 0 else 0)
    for s in (-1, 1):
        a = math.radians(90 - s * 72)
        top = (fx, sy + (fr + 0.08) * math.sin(a), sz + (fr + 0.08) * math.cos(a))
        pen.tube((fx, 0.24, top[2]), top, 0.03, "graphite", 8, lv=1)
        pen.box((fx, 0.26, top[2]), (0.14, 0.04, 0.14), "graphite_dark", bevel=0.0, lv=0)
    # discharge manifold in front of the cylinders, air dome, flow window, into the tank
    my, mz = MANI
    for x in XS:
        pipe(pen, [(x, my, sz + 0.15), (x, my, mz)], 0.065, "aqua", flanges=False, lv=1)
        H.flange(pen, (x, my, sz + 0.17), Z, 0.065)
    pipe(pen, [(-1.12, my, mz), (0.2, my, mz), (0.67, my, mz)], 0.085, "aqua", flanges=False)
    pen.lathe((-1.12, my, mz), X, [(0, 0), (0.1, 0), (0.1, -0.05), (0.06, -0.08), (0, -0.08)], "graphite", 14, lv=1)
    H.flange(pen, (0.64, my, mz), (1, 0, 0), 0.085)
    pen.tube((-0.675, my + 0.07, mz), (-0.675, my + 0.16, mz), 0.06, "graphite", 12, lv=1)
    pen.lathe((-0.675, my + 0.16, mz), Y, [(0, 0), (0.15, 0.02), (0.18, 0.12), (0.17, 0.24), (0.11, 0.31), (0, 0.34)], "brass", 18, lv=2)
    pen.ring((-0.675, my + 0.27, mz), Y, 0.175, 0.195, 0, 0.04, "graphite", 18, lv=0)
    H.flow_window(r, "Durchflussrad", b, (0.36, my, mz), Z, 0.1, proud=0.12)
    # suction header behind the cylinders, fed from the rotary joint of the boom
    hy, hz = SUCK
    for x in XS:
        pipe(pen, [(x, hy, hz), (x, hy, sz - 0.17)], 0.06, "tank_shade", flanges=False, lv=1)
        H.flange(pen, (x, hy, sz - 0.18), (0, 0, -1), 0.06)
    pipe(pen, [(-1.15, hy, hz), (-0.22, hy, hz)], 0.075, "tank_shade", flanges=False)
    for x in (-1.15, -0.22):
        pen.lathe((x, hy, hz), X, [(0, 0), (0.09, 0), (0.09, 0.05 if x > 0 else -0.05), (0, 0.06 if x > 0 else -0.06)], "graphite", 12, lv=1)
    pipe(pen, [(-0.83, hy, hz), (-0.83, hy, -0.95), (-0.83, ARM[1], -0.95), (-0.83, ARM[1], ARM[2] + 0.17)], 0.07, "tank_shade", flanges=False)
    # governor on the manifold (PumpRig: Regler + Reglerarm0/1)
    pen.box((0.0, my + 0.1, mz), (0.16, 0.05, 0.16), "graphite", bevel=0.01, lv=1)
    H.governor(r, b, (0.0, my + 0.12, mz), height=0.5, arm=0.24)
    # generator at the free end of the crankshaft, fan wheel behind a grille
    gx0, gx1, gr = 0.0, 0.24, 0.13
    pen.lathe((gx0, sy, sz), X, [(0.07, 0), (gr, 0.02), (gr, gx1 - gx0 - 0.03), (gr * 0.85, gx1 - gx0)], "petrol", 18, lv=2)
    for k in range(6):
        a = math.radians(k * 60 + 30)
        pen.box((gx0 + 0.11, sy + math.sin(a) * gr, sz + math.cos(a) * gr), (0.16, 0.025, 0.025), "petrol_dark", rot=(-(k * 60 + 30), 0, 0), bevel=0, lv=0)
    pen.box((0.1, 0.24 + (sy - gr - 0.24) / 2, sz), (0.2, sy - gr - 0.24 + 0.02, 0.2), "graphite", bevel=0.01, lv=1)
    pen.ring((gx1, sy, sz), X, gr * 0.7, gr, 0, 0.02, "graphite", 18, lv=1)
    for k in range(3):
        pen.box((gx1 + 0.012, sy, sz), (0.008, gr * 1.5, 0.012), "graphite_dark", rot=(k * 60, 0, 0), bevel=0, lv=0)
    gf = r.moving("Generatorluefter", (gx1 - 0.035, sy, sz), b, "Spin", X, 720, "working", "cooling fan of the generator on the crankshaft end")
    Pen(gf).fan((gx1 - 0.035, sy, sz), X, gr * 0.62, 6, "hull_shade", "safety", 0.03, lv=0)


# ------------------------------------------------------------------ radiator with fan and louvres (rear left)
def radiator(r, b):
    pen = Pen(b)
    x0, x1, z0, z1, y1 = -1.92, -1.18, -1.95, -1.0, 1.2
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    pen.box((cx, (0.24 + y1) / 2, cz), (x1 - x0 - 0.04, y1 - 0.24, z1 - z0 - 0.04), "hull", bevel=0.05, lv=2)
    pen.box((cx, 0.3, cz), (x1 - x0, 0.12, z1 - z0), "graphite", bevel=0.02, lv=1)
    pen.box((cx, y1 - 0.02, cz), (x1 - x0, 0.06, z1 - z0), "safety", bevel=0.02, lv=1)
    # front grille towards the engine side (+z) and side panel ribs
    for k in range(6):
        pen.box((cx, 0.45 + k * 0.11, z1 - 0.005), (x1 - x0 - 0.18, 0.05, 0.03), "graphite_dark", bevel=0, lv=0)
    for k in range(2):
        pen.box((x1 + 0.005, 0.5 + k * 0.4, cz), (0.03, 0.06, z1 - z0 - 0.2), "safety_dark", bevel=0, lv=0)
    # louvres on the outer face (-x): blades turn about z
    pen.box((x0 + 0.012, 0.75, cz), (0.012, 0.82, z1 - z0 - 0.1), "graphite_dark", bevel=0.0, lv=1)
    for s in (-1, 1):
        pen.box((x0 - 0.04, 0.75, cz + s * 0.4), (0.07, 0.84, 0.05), "graphite", bevel=0.0, lv=1)
    for k in range(4):
        y = 0.45 + k * 0.2
        part = r.moving(f"Kuehlklappe{k}", (x0 - 0.055, y, cz), b, "Turn", Z, 35, "working", "radiator louvre opens while the engine works")
        q = Pen(part)
        q.box((x0 - 0.055, y, cz), (0.018, 0.17, 0.74), "hull_shade", bevel=0.0, lv=1)
        q.tube((x0 - 0.055, y, cz - 0.376), (x0 - 0.055, y, cz + 0.376), 0.012, "chrome", 6, lv=0)
    # fan shroud and fan (PumpRig: Kuehlluefter0 spins about y)
    pen.ring((cx, y1 + 0.01, cz), Y, 0.31, 0.35, 0, 0.12, "graphite", 32, lv=2)
    for k in range(4):
        a = math.radians(45 + k * 90)
        pen.tube((cx + math.cos(a) * 0.06, y1 + 0.115, cz + math.sin(a) * 0.06), (cx + math.cos(a) * 0.32, y1 + 0.115, cz + math.sin(a) * 0.32), 0.012, "graphite", 5, lv=0)
    pen.lathe((cx, y1 + 0.103, cz), Y, [(0.0, 0.0), (0.06, 0.0), (0.06, 0.025), (0.0, 0.025)], "graphite", 10, lv=0)
    fan = r.part("Kuehlluefter0", pivot=(cx, y1 + 0.045, cz), parent=b)
    Pen(fan).fan((cx, y1 + 0.045, cz), Y, 0.29, 7, "hull_shade", "safety", 0.06, lv=1)
    # coolant hoses to the engine bed
    pen.hose([(x1 - 0.1, 0.55, z1), (x1 - 0.1, 0.55, -0.75), (-1.3, 0.5, -0.6)], 0.04, "hose", 0.2, 8, lv=1)
    pen.hose([(x1 - 0.25, 0.95, z1), (x1 - 0.25, 0.95, -0.8), (-1.3, 0.62, -0.62)], 0.035, "hose", 0.2, 8, lv=0)


# ------------------------------------------------------------------ suction boom (rear)
def boom(r, b):
    ax, ay, az = ARM
    pen = Pen(b)
    # A-frame column
    top = ay - 0.2
    for s in (-1, 1):
        beam(pen, (ax + s * 0.36, 0.24, az), (ax + s * 0.12, top, az), 0.1, 0.12, "safety")
        pen.box((ax + s * 0.36, 0.27, az), (0.2, 0.06, 0.22), "graphite", bevel=0.01, lv=1)
    for y in (0.75, 1.45):
        t = (y - 0.24) / (top - 0.24)
        half = 0.36 + (0.12 - 0.36) * t
        beam(pen, (ax - half, y, az), (ax + half, y, az), 0.06, 0.08, "graphite")
    beam(pen, (ax - 0.33, 0.6, az), (ax + 0.18, 1.6, az), 0.04, 0.05, "graphite", lv=1)
    pen.box((ax, top + 0.02, az), (0.36, 0.1, 0.2), "graphite", bevel=0.02, lv=2)
    pen.box((ax + 0.27, 2.18, az), (0.07, 0.12, 0.16), "graphite", bevel=0.01, lv=1)
    # rotary joint: static drum on the left, boom bearing on the right
    pen.lathe((ax - 0.34, ay, az), X, [(0.0, 0), (0.13, 0), (0.13, 0.12), (0.1, 0.14), (0, 0.14)], "graphite", 18, lv=2)
    pen.ring((ax - 0.21, ay, az), X, 0.08, 0.14, 0, 0.03, "safety", 18, lv=1)
    pen.screws((ax - 0.34, ay, az), (-1, 0, 0), 0.09, 6, 0.014)
    pipe(pen, [(-0.83, ay, az + 0.125), (-0.83, ay, az + 0.17)], 0.07, "tank_shade", flanges=False, lv=1)
    pen.ring((ax + 0.235, ay, az), X, 0.058, 0.11, 0, 0.07, "safety", 18, lv=1)
    # beacon on top of the column
    pen.tube((ax, ay + 0.06, az + 0.16), (ax, ay + 0.44, az + 0.16), 0.03, "graphite", 8, lv=1)
    H.beacon(r, b, (ax, ay + 0.6, az + 0.16))
    # the boom (PumpRig: Saugarm pitches about x by up to +24 degrees; it swings the hanging pipe out over the water)
    arm = r.part("Saugarm", pivot=ARM, parent=b)
    q = Pen(arm)
    q.lathe((ax - 0.2, ay, az), X, [(0.0, 0), (0.12, 0), (0.12, 0.37), (0, 0.37)], "hull", 18, lv=2)
    q.tube((ax + 0.16, ay, az), (ax + 0.32, ay, az), 0.052, "chrome", 12, lv=1)
    q.ring((ax - 0.21, ay, az), X, 0.115, 0.135, 0, 0.03, "graphite", 18, lv=1)
    beam(q, (ax, ay + 0.02, az - 0.05), (ax, ay - 0.04, HANG + 0.02), 0.2, 0.18, "hull")
    beam(q, (ax, ay + 0.12, az - 0.05), (ax, ay + 0.06, HANG + 0.05), 0.08, 0.04, "safety", lv=1)
    pipe(q, [(ax, ay, az - 0.06), (ax, ay - 0.1, HANG + 0.1), (ax, ay - 0.35, HANG), (ax, 0.92, HANG)], 0.085, "aqua", bend=0.18, flanges=False)
    H.collar(q, (ax, 1.95, HANG), Y, 0.085, 0.08, "safety", lv=1)
    H.collar(q, (ax, 1.35, HANG), Y, 0.085, 0.08, "safety", lv=1)
    for s in (-1, 1):
        q.tube((ax + s * 0.12, ay - 0.12, HANG + 0.04), (ax + s * 0.1, 1.5, HANG + 0.02), 0.02, "chrome", 6, lv=1)
        q.box((ax + s * 0.1, 1.5, HANG + 0.02), (0.05, 0.08, 0.06), "graphite", bevel=0, lv=0)
    q.tube((ax, 1.45, HANG), (ax, 1.55, HANG), 0.11, "graphite", 12, lv=1)
    # strainer head on the end
    q.lathe((ax, 0.95, HANG), Y, [(0.09, 0), (0.16, -0.05), (0.16, -0.1), (0.0, -0.1)], "safety", 18, lv=2)
    drum = r.moving("Siebtrommel", (ax, 0.85, HANG), arm, "Spin", Y, 90, "working", "rotating strainer drum on the suction head")
    qd = Pen(drum)
    qd.ring((ax, 0.62, HANG), Y, 0.11, 0.15, 0, 0.22, "graphite", 16, lv=2)
    if qd.lod < 2:
        for k in range(10):
            a = math.radians(k * 36)
            qd.tube((ax + math.cos(a) * 0.15, 0.62, HANG + math.sin(a) * 0.15), (ax + math.cos(a) * 0.15, 0.84, HANG + math.sin(a) * 0.15), 0.014, "chrome", 5, lv=1)
    qd.ring((ax, 0.7, HANG), Y, 0.14, 0.165, 0, 0.04, "safety", 16, lv=1)
    qd.lathe((ax, 0.6, HANG), Y, [(0.0, 0), (0.15, 0), (0.15, 0.03), (0, 0.03)], "graphite", 16, lv=1)
    swirl = r.moving("Wasserwirbel", (ax, 0.585, HANG), arm, "Spin", Y, -260, "working", "glowing intake swirl under the strainer")
    qs = Pen(swirl)
    qs.ring((ax, 0.57, HANG), Y, 0.04, 0.13, 0, 0.012, "glow_water", 16, lv=1)
    for k in range(3):
        a = k * 120
        m = Matrix.Translation((ax, 0.565, HANG)) @ Matrix.Rotation(math.radians(-a), 4, 'Y')
        qs.put(K.geo_box(), m @ Matrix.Translation((0.08, 0, 0.02)) @ Matrix.Rotation(math.radians(30), 4, 'Y') @ Matrix.Diagonal((0.12, 0.01, 0.025, 1)), "glow_water", 0.0, lv=0)
    r.anchor("Saugpunkt", (ax, 0.56, HANG), arm)


# ------------------------------------------------------------------ tank (right)
def tank(r, b):
    tx, tz = TANK
    R = TANK_R
    pen = Pen(b)
    pen.lathe((tx, 0.24, tz), Y, [(R * 0.82, 0), (R * 0.82, 0.16), (R * 0.75, 0.2), (0, 0.2)], "graphite", 32, lv=2)
    for k in range(6):
        a = math.radians(k * 60 + 30)
        pen.box((tx + math.cos(a) * R * 0.84, 0.33, tz + math.sin(a) * R * 0.84), (0.12, 0.16, 0.06), "safety", rot=(0, -(k * 60 + 30), 0), bevel=0.0, lv=1)
    prof = [(0, 0.42), (R * 0.7, 0.42), (R * 0.93, 0.47), (R, 0.58), (R, 2.5), (R * 0.97, 2.6), (R * 0.85, 2.74), (R * 0.6, 2.84), (R * 0.3, 2.9), (0, 2.91)]
    pen.lathe((tx, 0, tz), Y, prof, "tank", 56, lv=2)
    for y, keep in ((0.66, 1), (1.45, 2), (2.25, 1)):
        pen.ring((tx, y, tz), Y, R - 0.01, R + 0.03, 0, 0.08, "aqua", 56, lv=keep)
    pen.ring((tx, 2.5, tz), Y, R - 0.01, R + 0.02, 0, 0.04, "safety", 56, lv=1)
    pen.ring((tx, 0.42, tz), Y, R * 0.7, R * 1.01, 0, 0.12, "petrol", 56, lv=1)
    pen.ring((tx, 1.0, tz), Y, R - 0.01, R + 0.012, 0, 0.3, "petrol", 56, lv=2)
    # guard rail on the dome, open towards the ladder (+x, -z)
    rr = 0.55
    arc = [math.radians(a) for a in range(25, 326, 25)]
    for a in arc:
        px, pz = tx + math.cos(a) * rr, tz + math.sin(a) * rr
        pen.tube((px, 2.74, pz), (px, 3.08, pz), 0.016, "graphite", 6, lv=1)
        pen.lathe((px, 2.745, pz), Y, [(0.04, 0), (0.04, 0.025), (0, 0.03)], "graphite_dark", 8, lv=0)
    for y, col, rad in ((3.08, "safety", 0.024), (2.92, "graphite", 0.016)):
        pts = [(tx + math.cos(a) * rr, y, tz + math.sin(a) * rr) for a in [math.radians(t) for t in range(25, 326, 10)]]
        pen.hose(pts, rad, col, 0.05, 8, lv=1)
    # sensor mast with a weather box on the dome
    sx_, sz_ = tx - 0.25, tz + 0.2
    pen.tube((sx_, 2.8, sz_), (sx_, 3.2, sz_), 0.022, "chrome", 8, lv=1)
    pen.box((sx_, 3.2, sz_), (0.16, 0.12, 0.1), "hull", bevel=0.02, lv=1)
    pen.box((sx_, 3.2, sz_ + 0.052), (0.1, 0.05, 0.006), "screen", bevel=0.0, lv=0)
    pen.lathe((sx_, 3.26, sz_), Y, [(0.02, 0), (0.02, 0.06), (0.035, 0.07), (0, 0.09)], "glow_amber", 8, lv=0)
    for k in range(12):
        a = math.radians(k * 30 + 15)
        for y0, y1 in ((0.76, 0.99), (1.32, 1.44), (1.54, 2.24)):
            pen.box((tx + math.cos(a) * (R + 0.012), (y0 + y1) / 2, tz + math.sin(a) * (R + 0.012)), (0.03, y1 - y0, 0.05), "tank_shade",
                    rot=(0, -math.degrees(a), 0), bevel=0.0, lv=0)
    # emblem on the front left: a water drop in a ring on the petrol band
    a = math.radians(140)
    n = Vector((math.cos(a), 0, math.sin(a)))
    t_ = Vector((-math.sin(a), 0, math.cos(a)))
    e = H.Pen(b, H.bone_frame((tx + n.x * (R + 0.012), 1.15, tz + n.z * (R + 0.012)), t_, Y, n))
    e.lathe((0, 0, 0), Z, [(0.0, 0.0), (0.2, 0.0), (0.2, 0.014), (0.0, 0.016)], "hull", 24, lv=1)
    e.ring((0, 0, 0), Z, 0.17, 0.2, 0.0, 0.022, "safety", 24, lv=1)
    drop = [(0.11 * math.sin(math.radians(t)), -0.03 - 0.11 * math.cos(math.radians(t))) for t in range(-110, 111, 20)] + [(0.0, 0.15)]
    e.plate(drop, 0.012, 0.024, "glow_water", 0.0, lv=1)
    # blind flanged nozzles low on the tank
    for ang in (200, 250):
        a = math.radians(ang)
        d_ = Vector((math.cos(a), 0, math.sin(a)))
        c_ = Vector((tx, 0.72, tz)) + d_ * (R - 0.05)
        pen.tube(tuple(c_), tuple(c_ + d_ * 0.16), 0.06, "tank_shade", 12, lv=1)
        pen.tube(tuple(c_ + d_ * 0.16), tuple(c_ + d_ * 0.2), 0.1, "graphite", 14, lv=1)
        pen.screws(tuple(c_ + d_ * 0.2), tuple(d_), 0.075, 6, 0.012)
    if pen.lod == 0:
        for k in range(16):
            a = math.radians(k * 22.5)
            pen.screw((tx + math.cos(a) * (R + 0.03), 1.49, tz + math.sin(a) * (R + 0.03)), (math.cos(a), 0, math.sin(a)), 0.014)
    # manhole on the dome, vent and roof ventilator
    m = Vector((tx + 0.36, 2.82, tz - 0.12))
    pen.lathe(tuple(m - Vector((0, 0.08, 0))), Y, [(0.16, 0), (0.16, 0.12), (0.18, 0.12), (0.18, 0.16), (0, 0.17)], "aqua_dark", 18, lv=1)
    pen.screws(tuple(m + Vector((0, 0.09, 0))), Y, 0.15, 8, 0.012)
    pen.tube((tx + 0.36, 2.95, tz - 0.27), (tx + 0.36, 2.95, tz + 0.03), 0.02, "chrome", 6, lv=0)
    pen.tube((tx, 2.88, tz), (tx, 2.98, tz), 0.09, "graphite", 12, lv=2)
    H.whirly(r, "Dachluefter", (tx, 2.98, tz), b, 0.16, 0.24, "always", 160, "tank ventilator turns in the breeze")
    # sight glass in front (PumpRig: Fuellstand)
    H.sight_glass(r, b, (tx, 0.68, tz + R + 0.1), 1.55, 0.05)
    # float rail on the right side (Pegelschwimmer slides with the fill)
    fz = tz + 0.35
    fx = tx + math.sqrt(R * R - 0.35 ** 2) + 0.12
    for y in (0.6, 2.42):
        pen.box((fx - 0.06, y, fz), (0.14, 0.05, 0.08), "graphite", bevel=0.0, lv=1)
    for s in (-1, 1):
        pen.tube((fx, 0.6, fz + s * 0.04), (fx, 2.42, fz + s * 0.04), 0.012, "chrome", 6, lv=1)
    if pen.lod == 0:
        for k in range(9):
            y = 0.72 + k * 0.18
            pen.box((fx - 0.065, y, fz), (0.04, 0.012, 0.1 if k % 2 else 0.16), "safety" if k in (0, 8) else "graphite_dark", bevel=0, lv=0)
    fl = r.moving("Pegelschwimmer", (fx, 0.72, fz), b, "Slide", Y, 1.56, "fill", "float marker on the tank rail rises with the fill")
    q = Pen(fl)
    q.box((fx, 0.72, fz), (0.07, 0.1, 0.13), "hazard", bevel=0.015, lv=1)
    q.box((fx + 0.05, 0.72, fz), (0.04, 0.03, 0.2), "safety", bevel=0.0, lv=0)
    q.lathe((fx + 0.07, 0.72, fz), X, [(0.0, 0), (0.035, 0.0), (0.035, 0.02), (0, 0.03)], "glow_amber", 10, lv=0)
    # ladder on the right side with a small landing at the manhole
    lz = tz - 0.32
    lx = tx + math.sqrt(R * R - 0.32 ** 2) + 0.16
    H.ladder(pen, (lx, 0.24, lz), 2.62, 0.38, axis=X)
    for y in (0.9, 1.8):
        pen.box((lx - 0.08, y, lz), (0.17, 0.04, 0.42), "graphite", bevel=0.0, lv=1)
    for s_ in (-1, 1):
        z_ = lz + s_ * 0.19
        pen.hose([(lx, 2.86, z_), (lx, 3.12, z_), (lx - 0.12, 3.2, z_), (lx - 0.26, 3.12, z_), (lx - 0.3, 2.82, z_)], 0.024, "safety", 0.08, 8, lv=1)
    pen.box((lx - 0.22, 2.6, lz), (0.2, 0.04, 0.46), "deck", bevel=0.01, lv=1)
    for s_ in (-1, 1):
        pen.box((lx - 0.15, 2.48, lz + s_ * 0.21), (0.05, 0.22, 0.04), "graphite", bevel=0.0, lv=0)


# ------------------------------------------------------------------ outlet: booster pump, valve, nozzle; tap with valve
def outlet(r, b):
    pen = Pen(b)
    tx, tz = TANK
    bx_, by, bz = BOOST
    # tank -> booster (axial inlet from behind)
    pipe(pen, [(bx_, by, tz + 0.59), (bx_, by, bz - 0.2)], 0.075, "aqua", flanges=True)
    # volute casing
    pen.lathe((bx_, by, bz - 0.2), Z, [(0.08, 0), (0.25, 0.03), (0.27, 0.08), (0.27, 0.19), (0.25, 0.22)], "aqua", 28, lv=2)
    pen.ring((bx_, by, bz + 0.01), Z, 0.2, 0.28, 0, 0.04, "graphite", 28, lv=2)
    pen.screws((bx_, by, bz + 0.05), Z, 0.245, 8, 0.014)
    for s in (-1, 1):
        pen.box((bx_ + s * 0.16, 0.3, bz - 0.1), (0.08, 0.13, 0.22), "graphite", bevel=0.01, lv=1)
    pen.box((bx_, 0.27, bz - 0.1), (0.42, 0.05, 0.3), "graphite_dark", bevel=0.01, lv=1)
    # grille in front of the impeller
    pen.ring((bx_, by, bz + 0.05), Z, 0.03, 0.06, 0, 0.03, "graphite", 10, lv=0)
    for k in range(4):
        pen.box((bx_, by, bz + 0.065), (0.42, 0.014, 0.014), "graphite_dark", rot=(0, 0, k * 45), bevel=0, lv=0)
    imp = r.moving("Laufrad", (bx_, by, bz - 0.02), b, "Spin", Z, -720, "working", "booster impeller turns behind its grille")
    q = Pen(imp)
    q.lathe((bx_, by, bz - 0.1), Z, [(0.19, 0), (0.19, 0.012), (0.05, 0.03), (0.05, 0.1), (0.0, 0.11)], "hull_shade", 24, lv=1)
    m = Matrix.Translation((bx_, by, bz - 0.06))
    for k in range(7):
        a = 2 * math.pi * k / 7
        pts = [(0.05 * math.cos(a + 0.2 * t) + (0.13 * t) * math.cos(a + 0.9 * t), 0.05 * math.sin(a + 0.2 * t) + (0.13 * t) * math.sin(a + 0.9 * t)) for t in (0, 0.5, 1.0)]
        for (u0, v0), (u1, v1) in zip(pts, pts[1:]):
            d = Vector((u1 - u0, v1 - v0))
            q.put(K.geo_box(), m @ Matrix.Translation(((u0 + u1) / 2, (v0 + v1) / 2, 0.02)) @ Matrix.Rotation(math.atan2(d.y, d.x), 4, 'Z') @ Matrix.Diagonal((d.length + 0.012, 0.012, 0.06, 1)),
                  "safety" if k % 2 else "hull", 0.0, lv=1)
    q.lathe((bx_, by, bz - 0.06), Z, [(0.05, 0), (0.05, 0.05), (0.02, 0.07), (0, 0.075)], "glow_water", 10, lv=0)
    # riser with valve and the nozzle towards the chain hopper (+x)
    rx, rz = bx_ + 0.2, 0.75
    pipe(pen, [(rx, by + 0.17, rz), (rx, 1.1, rz), (1.75, 1.1, rz)], 0.07, "aqua", bend=0.12, flanges=False)
    pen.box((rx, 0.97, rz), (0.18, 0.18, 0.18), "graphite", bevel=0.02, lv=2)
    pen.tube((rx, 0.97, rz + 0.09), (rx, 0.97, rz + 0.2), 0.022, "chrome", 8, lv=1)
    H.handwheel(r, "Ventilrad1", (rx, 0.97, rz + 0.21), 0.13, b, Z, "red")
    pen.lathe((1.75, 1.1, rz), X, [(0.0, 0), (0.1, 0), (0.1, 0.04), (0.13, 0.08), (0.17, 0.16), (0.17, 0.2), (0.13, 0.2)], "safety", 20, lv=2)
    pen.ring((1.9, 1.1, rz), X, 0.12, 0.15, 0, 0.02, "glow_water", 20, lv=1)
    pen.box((1.72, 0.66, rz), (0.08, 0.86, 0.1), "graphite", bevel=0.01, lv=1)
    pen.box((1.72, 0.27, rz), (0.2, 0.06, 0.2), "graphite_dark", bevel=0.0, lv=0)
    r.anchor("Port_Out", (2.3, 1.1, 0.75), b)
    # tap: tank -> front valve (Ventilrad0) -> spout with a glow ring
    pipe(pen, [(0.66, 0.52, tz + 0.58), (0.66, 0.52, 0.4), (0.1, 0.52, 0.4), (0.1, 0.52, 0.75)], 0.06, "tank_shade", bend=0.12, flanges=False)
    pen.box((0.1, 0.52, 0.75), (0.16, 0.16, 0.16), "graphite", bevel=0.02, lv=1)
    pipe(pen, [(0.1, 0.52, 0.75), (0.1, 0.9, 0.75)], 0.06, "tank_shade", flanges=False)
    pen.box((0.1, 0.9, 0.75), (0.24, 0.24, 0.26), "aqua_dark", bevel=0.03, lv=2)
    pen.tube((0.1, 0.9, 0.88), (0.1, 0.9, 0.97), 0.025, "chrome", 8, lv=1)
    H.handwheel(r, "Ventilrad0", (0.1, 0.9, 0.98), 0.17, b, Z, "safety")
    pipe(pen, [(0.1, 1.02, 0.75), (0.1, 1.25, 0.75), (0.1, 1.3, 0.95)], 0.05, "tank_shade", bend=0.1, flanges=False)
    pen.lathe((0.1, 1.3, 0.95), Z, [(0.0, 0), (0.07, 0), (0.07, 0.05), (0.06, 0.08), (0.0, 0.08)], "safety", 14, lv=1)
    ring = r.moving("Zapfring", (0.1, 1.3, 1.03), b, "Spin", Z, 90, "power", "light ring around the tap spout shows it is ready")
    qr = Pen(ring)
    qr.ring((0.1, 1.3, 1.02), Z, 0.075, 0.1, 0, 0.012, "glow_cyan", 16, lv=1)
    for k in range(3):
        a = math.radians(k * 120)
        qr.box((0.1 + math.cos(a) * 0.115, 1.3 + math.sin(a) * 0.115, 1.025), (0.03, 0.03, 0.012), "glow_cyan", rot=(0, 0, k * 120), bevel=0, lv=0)
    pen.box((0.1, 0.24 + 0.14, 0.75), (0.24, 0.28, 0.24), "graphite", bevel=0.02, lv=1)


# ------------------------------------------------------------------ front: console, gauge board, lamp
def front(r, b):
    pen = Pen(b)
    H.console(r, b, (-0.6, 0.95, 1.55), base=0.24, width=0.9)
    # aerial on the console
    ax_ = -0.12
    pen.tube((ax_, 0.95, 1.3), (ax_, 1.745, 1.3), 0.02, "graphite", 6, lv=1)
    ant = r.moving("Antenne", (ax_, 1.75, 1.3), b, "Spin", Y, 50, "always", "small radar dish of the pump keeps turning")
    q = Pen(ant)
    q.tube((ax_, 1.75, 1.3), (ax_, 1.82, 1.3), 0.03, "graphite", 8, lv=1)
    q.lathe((ax_, 1.84, 1.36), Z, [(0.0, 0.03), (0.05, 0.02), (0.09, 0.0), (0.1, -0.012), (0.0, 0.01)], "hull", 16, lv=1)
    q.tube((ax_, 1.84, 1.36), (ax_, 1.84, 1.44), 0.01, "chrome", 5, lv=0)
    q.lathe((ax_, 1.84, 1.44), Z, [(0.0, 0), (0.018, 0.0), (0.0, 0.025)], "glow_amber", 8, lv=0)
    # gauge board with three dials (PumpRig: Zeiger0 pressure, Zeiger1 fill, Zeiger2 speed) and the level mark
    gx, gy, gz = 0.72, 1.62, 1.52
    for s in (-1, 1):
        pen.box((gx + s * 0.42, 0.24 + (gy + 0.25 - 0.24) / 2, gz - 0.06), (0.08, gy + 0.25 - 0.24, 0.08), "graphite", bevel=0.015, lv=2)
        pen.box((gx + s * 0.42, 0.27, gz - 0.06), (0.18, 0.06, 0.18), "graphite_dark", bevel=0.0, lv=0)
    pen.box((gx, gy, gz - 0.02), (0.98, 0.5, 0.06), "hull", bevel=0.025, lv=2)
    pen.box((gx, gy + 0.235, gz), (0.98, 0.04, 0.1), "safety", bevel=0.01, lv=1)
    for i, dx in enumerate((-0.3, 0.0, 0.3)):
        c = (gx + dx, gy, gz + 0.06)
        H.dial(pen, c, 0.12)
        H.needle(r, f"Zeiger{i}", c, 0.12, b)
        pen.box((gx + dx, gy - 0.18, gz + 0.015), (0.16, 0.04, 0.01), ("aqua", "glow_water", "safety")[i], bevel=0, lv=0)
    H.level_marks(r, b, (gx, 1.17, gz + 0.02), LEVELS)
    pen.box((gx, 1.17, gz - 0.035), (0.84, 0.36, 0.04), "hull_shade", bevel=0.01, lv=1)
    # status lamp on its post
    H.status_lamp(r, b, (1.6, 3.0, 1.6), post_from=0.24)
    pen.box((1.6, 0.27, 1.6), (0.24, 0.06, 0.24), "graphite", bevel=0.01, lv=1)
    for y in (0.9, 1.1):
        pen.ring((1.6, y, 1.6), Y, 0.044, 0.065, 0, 0.12, "hazard" if y < 1 else "graphite_dark", 12, lv=0)


# ------------------------------------------------------------------ cabinet, lifebuoy, floodlight, bollard, conduits
def extras(r, b):
    pen = Pen(b)
    # recessed deck lights in the plinth faces
    for k in range(5):
        u = -1.2 + k * 0.6
        for s in (-1, 1):
            pen.box((s * 1.954, 0.115, u), (0.012, 0.05, 0.18), "glow_cyan", bevel=0.0, lv=0)
        pen.box((u, 0.115, -1.954), (0.18, 0.05, 0.012), "glow_cyan", bevel=0.0, lv=0)
    # switch cabinet in the front left corner, doors face +z
    cx, cz, w, h, d = -1.5, 1.45, 0.76, 1.42, 0.5
    y0 = 0.24
    pen.box((cx, y0 + 0.05, cz), (w + 0.04, 0.1, d + 0.04), "graphite", bevel=0.02, lv=2)
    pen.box((cx, y0 + 0.1 + h / 2, cz), (w, h, d), "hull", bevel=0.04, lv=2)
    pen.box((cx, y0 + 0.12 + h, cz), (w + 0.08, 0.05, d + 0.1), "safety", bevel=0.015, lv=1)
    f = H.front_pen(b, cz + d / 2)
    for i, (u0, u1) in enumerate(((-w / 2 + 0.04, -0.01), (0.01, w / 2 - 0.04))):
        f.panel((cx + u0, cx + u1), (y0 + 0.16, y0 + h + 0.04), (-0.01, 0.012), "hull_shade", cut=0.05, corners="bc" if i else "ad", bevel=0.01, lv=1)
        hx = cx + (u1 - 0.05 if i == 0 else u0 + 0.05)
        f.box((hx, y0 + 0.85, 0.03), (0.03, 0.18, 0.03), "graphite_dark", bevel=0.0, lv=0)
        f.louvre((cx + u0 + 0.06, cx + u1 - 0.06), (y0 + 0.24, y0 + 0.5), (0.0, 0.025), 4, lv=0)
    f.plate([(cx - 0.12, y0 + 1.05), (cx + 0.12, y0 + 1.05), (cx, y0 + 1.26)], 0.012, 0.022, "hazard", 0.0, lv=0)
    f.plate([(cx - 0.01, y0 + 1.22), (cx + 0.035, y0 + 1.16), (cx + 0.0, y0 + 1.15), (cx + 0.025, y0 + 1.09), (cx - 0.035, y0 + 1.16), (cx + 0.0, y0 + 1.17)], 0.022, 0.026, "graphite_dark", 0.0, lv=0)
    for k, col in enumerate(("glow_cyan", "glow_amber", "dial_green")):
        f.tube((cx - 0.2 + k * 0.07, y0 + 1.36, 0.012), (cx - 0.2 + k * 0.07, y0 + 1.36, 0.03), 0.018, col, 8, lv=0)
    sf = r.moving("Schrankluefter", (cx - w / 2 - 0.012, y0 + 1.0, cz), b, "Spin", X, -300, "power", "cooling fan in the side of the switch cabinet")
    pen.ring((cx - w / 2 - 0.0, y0 + 1.0, cz), (-1, 0, 0), 0.12, 0.15, 0, 0.03, "graphite", 20, lv=1)
    Pen(sf).fan((cx - w / 2 - 0.012, y0 + 1.0, cz), (-1, 0, 0), 0.11, 5, "graphite_dark", "safety", 0.02, lv=0)
    # conduits from the cabinet to the engine and the gauge board
    pen.hose([(cx + 0.22, 0.31, cz - 0.26), (cx + 0.22, 0.27, 0.85), (-1.15, 0.27, 0.6), (-1.15, 0.3, 0.38)], 0.035, "graphite_dark", 0.15, 8, lv=1)
    pen.hose([(cx + 0.3, y0 + 0.2, cz - 0.24), (cx + 0.3, 0.27, 0.95), (0.25, 0.27, 0.95), (0.25, 0.27, 1.4), (0.3, 0.4, 1.46)], 0.03, "graphite_dark", 0.12, 8, lv=1)
    # lifebuoy on a post at the water side
    lx, lz = 1.72, -1.75
    pen.box((lx, 0.27, lz), (0.22, 0.06, 0.22), "graphite_dark", bevel=0.0, lv=1)
    pen.tube((lx, 0.24, lz), (lx, 1.6, lz), 0.04, "graphite", 8, lv=2)
    pen.box((lx, 1.25, lz - 0.06), (0.06, 0.06, 0.1), "graphite", bevel=0, lv=0)
    c = Vector((lx, 1.05, lz - 0.12))
    prof = [(0.22 + 0.055 * math.cos(math.radians(a)), 0.055 * math.sin(math.radians(a))) for a in range(0, 360, (30, 60, 90)[pen.lod])]
    pen.put(K.geo_lathe_z(prof, (24, 14, 8)[pen.lod], closed=True), axis_frame(c, Vector((0, 0, -1))), "hull", 0.0, lv=1)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        pen.box((c.x + math.cos(a) * 0.22, c.y + math.sin(a) * 0.22, c.z), (0.075, 0.075, 0.125), "safety", rot=(0, 0, math.degrees(a)), bevel=0.0, lv=1)
    pen.lathe((lx, 1.6, lz), Y, [(0.06, 0), (0.06, 0.03), (0.0, 0.05)], "safety", 8, lv=0)
    # floodlight pole between boom and tank, its head sweeps over the water while the pump works
    fx, fz = 0.08, -1.78
    pen.box((fx, 0.27, fz), (0.24, 0.06, 0.24), "graphite_dark", bevel=0.0, lv=1)
    pen.tube((fx, 0.24, fz), (fx, 2.45, fz), 0.045, "graphite", 10, lv=2)
    pen.box((fx, 1.0, fz + 0.06), (0.14, 0.2, 0.06), "hull", bevel=0.01, lv=0)
    head = r.moving("Scheinwerfer", (fx, 2.5, fz), b, "Turn", Y, 28, "swing", "floodlight sweeps over the water while the pump works")
    q = Pen(head)
    q.tube((fx, 2.44, fz), (fx, 2.52, fz), 0.06, "graphite", 10, lv=1)
    q.box((fx, 2.6, fz), (0.3, 0.05, 0.1), "graphite", bevel=0.0, lv=1)
    m = Pen(head, Matrix.Translation((fx, 2.6, fz)) @ Matrix.Rotation(math.radians(-20), 4, 'X'))
    m.box((0, 0.0, -0.05), (0.32, 0.2, 0.16), "hull", bevel=0.02, lv=1)
    m.box((0, 0.0, -0.135), (0.27, 0.15, 0.012), "glow_warm", bevel=0.0, lv=1)
    m.box((0, 0.11, -0.12), (0.34, 0.02, 0.08), "graphite", bevel=0.0, lv=0)
    # mooring bollard at the rear edge
    pen.box((0.95, 0.27, -1.78), (0.26, 0.06, 0.22), "graphite_dark", bevel=0.0, lv=1)
    pen.lathe((0.95, 0.24, -1.78), Y, [(0.09, 0), (0.08, 0.24), (0.12, 0.28), (0.12, 0.32), (0.0, 0.33)], "hazard", 14, lv=1)
    pen.ring((0.95, 0.4, -1.78), Y, 0.08, 0.095, 0, 0.05, "graphite_dark", 14, lv=0)
    # engine guard rail and oil cups
    H.railing(pen, [(-1.3, 0.24, 0.34), (-0.15, 0.24, 0.34)], 0.85, "safety", 0.6, lv=1)
    for x in (-1.23, -0.675, -0.12):
        pen.lathe((x, SH[0] + 0.115, SH[1]), Y, [(0.012, 0), (0.035, 0.03), (0.045, 0.09), (0.0, 0.1)], "brass", 10, lv=0)


def colliders(r):
    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Maschine", (-0.85, 1.48, -0.3), (2.0, 2.5, 1.32))
    r.collider("Kuehler", (-1.55, 0.78, -1.47), (0.86, 1.1, 1.02))
    r.collider("Saugturm", (-0.55, 1.37, -1.67), (0.96, 2.26, 0.86))
    r.collider("Tank", (1.08, 1.6, -0.6), (1.66, 2.75, 1.56))
    r.collider("Auslass", (1.5, 0.75, 0.72), (0.9, 1.0, 0.62))
    r.collider("Zapfstelle", (0.12, 0.85, 0.7), (0.42, 1.2, 0.72))
    r.collider("Pult", (-0.68, 1.12, 1.42), (1.12, 1.76, 0.66))
    r.collider("Tafel", (0.72, 1.2, 1.46), (1.1, 1.92, 0.22))
    r.collider("Lampe", (1.6, 1.6, 1.6), (0.3, 2.8, 0.3))
    r.collider("Zapfleitung", (0.38, 0.5, 0.25), (0.72, 0.28, 0.6))
    r.collider("Schrank", (-1.5, 0.98, 1.45), (0.84, 1.5, 0.6))
    r.collider("Rettungsring", (1.72, 0.9, -1.75), (0.36, 1.4, 0.36))
    r.collider("Scheinwerfer", (0.08, 1.4, -1.78), (0.3, 2.3, 0.3))
    r.collider("Poller", (0.95, 0.4, -1.78), (0.3, 0.4, 0.3))


def build(r):
    b = r.part("Rumpf")
    H.plinth(r, b, 3.9, 3.9)
    engine(r, b)
    radiator(r, b)
    boom(r, b)
    tank(r, b)
    outlet(r, b)
    front(r, b)
    extras(r, b)
    colliders(r)
