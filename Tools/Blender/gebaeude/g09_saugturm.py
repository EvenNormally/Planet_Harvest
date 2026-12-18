"""g09 Saugturm (Building_SuctionTower): suction tower on a 6 x 6 m grid cell, rebuilt on the building kit.

Unity space, metres, +z = operating side, -z = water side. Drop-in replacement of Tools/Blender/pumpen/p03_saugturm.py:
same footprint, origin, height limit (10.5 m), anchors (Bedienpult, Port_Out, Saugpunkt) and every part PumpRig moves.

Layout: a slim lattice tower stands at the rear (axis x = 0, z = -1.4) inside a ring shaft cut into the plinth. Its jib
(Ausleger) yaws about the tower axis and carries the three part telescope (Saugrohr0..2) with the suction head (Saugkopf);
extended, the telescope drops through the ring shaft into the water below the plinth (6.3 m of travel, nozzle rest height
6.31 m like the old model). The ring shaft is closed only in the sector behind the tower (+z, +-50 degrees), which the jib
never reaches (PumpRig.JibLimit = 115 degrees), so the pipe can go down wherever the jib points. Nothing else stands
within 1.7 m of the tower axis. Machine house front left with an open four cylinder engine and flywheel on its roof,
standing tank with sight glass front right, turbine on the right, radiator on the left, service lift and ladder on the
tower, console, valves and gauges in front.

Moving parts: PumpRig drives Schwungrad0, Kolben0..3, Pleuel0..3, Turbine0, Kuehlluefter0/1, Regler, Reglerarm0/1,
Warnleuchte, Ventilrad0/1, Zeiger0..2, Fuellstand, Ausleger, Saugrohr0..2 and Saugkopf; everything declared with
r.moving(...) is in the motion table.
"""
import math

from mathutils import Matrix, Vector

import g_hilfe_pumpe as H
from g_hilfe_pumpe import G, K, Pen, X, Y, Z, beam, pipe

NAME = "Building_SuctionTower"
DESCRIPTION = ("Saugturm 6 x 6 m: Gitterturm im Ringschacht mit schwenkbarem Ausleger, Seiltrommel und Seilrollen, dreiteiliges "
               "Teleskop-Saugrohr mit drehendem Saugkopf, Serviceaufzug und Leiter; Maschinenhaus mit offener Vierzylinder-"
               "Maschine, Schwungrad und Fliehkraftregler auf dem Dach, Tank mit Schauglas und Pegelschwimmer, Turbine, Kuehler "
               "mit Luefter und Klappen, Pult, Ventile und Anzeigen.")
SIZE = 6.0
FOOTPRINT = (6.0, 6.0)
HEIGHT = 10.5
LEVELS = 2
PARTS = ("Schwungrad0", "Kolben0", "Kolben3", "Pleuel0", "Pleuel3", "Turbine0", "Kuehlluefter0", "Ventilrad0", "Ventilrad1",
         "Zeiger0", "Zeiger1", "Fuellstand", "Ausleger", "Saugrohr0", "Saugrohr1", "Saugrohr2", "Saugkopf")
ANCHORS = ("Saugpunkt",)
RIG = {"crank": 0.18, "rod": 0.7, "telescope": 2.1}
AO_REACH = 0.4

TA = (0.0, -1.4)                  # tower axis x, z
HALF = 0.55                       # half width of the lattice tower
TOP = 9.0                         # top of the lattice
JIB = 9.35                        # jib pivot height
TIP = 1.3                         # telescope distance from the tower axis
PIPE_TOP = 8.95                   # telescope pivot height
HEAD = 6.31                       # suction head pivot at rest
SHAFT = (0.92, 1.68)              # ring shaft radii
BRIDGE = 50                     # closed sector behind the tower (degrees each side of +z)
SH = (3.36, 0.85)                 # crankshaft y, z (even pistons rest at y 4.24 like the old model)
XS = (-2.0, -1.4, -0.8, -0.2)
FLY = (0.86, 0.7, 0.18)
ROOF = 2.95
HOUSE = (-2.8, 0.55, 0.4, 2.32)   # x0, x1, z0, z1
TANK = (1.95, 1.5, 0.8)           # x, z, radius
TURB = (2.4, -1.5)
LINE = (0.5, 0.2)                 # y, z of the low suction line from the tower to the turbine

CLEAR = (
    ("operator in front of the console", (0.55, 0.3, 2.86), (1.35, 2.0, 3.1), ()),
)
UNCOVERED_OK = ()

VIEWS = (
    ("vorne", (10.5, 7.5, 13.5), (0.0, 4.6, 0.0), 40, (1.6, 0, 3.25, 200)),
    ("hinten", (-9.0, 7.0, -12.0), (0.0, 4.0, -1.2), 42, (-2.5, 0, -3.4, 30)),
    ("links", (-16.0, 6.5, 4.0), (0.0, 4.4, -0.4), 42, (-3.3, 0, 1.6, 270)),
    ("oben", (5.0, 18.0, 8.0), (0.0, 3.0, 0.0), 40, (1.6, 0, 3.25, 200)),
    ("nah_maschine", (2.6, 5.8, 4.6), (-0.8, 4.1, 0.8), 48, None),
    ("nah_front", (2.2, 2.3, 6.2), (0.0, 1.3, 1.8), 46, (1.0, 0, 3.15, 190)),
    ("nah_ausleger", (3.2, 10.4, 1.6), (0.0, 9.0, -1.9), 46, None),
)
WORK_VIEWS = (
    ("vorne", (10.5, 7.5, 13.5), (0.0, 4.6, 0.0), 40, (1.6, 0, 3.25, 200)),
    ("hinten", (-9.0, 7.0, -12.0), (0.0, 4.0, -1.2), 42, None),
    ("nah_maschine", (2.6, 5.8, 4.6), (-0.8, 4.1, 0.8), 48, None),
)
WORK = {"power": 1, "working": 1, "swing": 0.7, "fill": 0.6, "door": 1}
WORK_SECONDS = 0.6

H.register(NAME, RIG, water=[(-40.0, 40.0, -40.0, -3.0, 0.0)],
           pose=lambda r: H.rig_pose(r, RIG, crank=70.0, fill=0.6, telescope=1.0, yaw=0.0))


def at(r_, deg):
    """Point at distance r_ from the tower axis in direction deg (0 = +x, 90 = +z)."""
    a = math.radians(deg)
    return (TA[0] + math.cos(a) * r_, TA[1] + math.sin(a) * r_)


# ------------------------------------------------------------------ plinth with the ring shaft
def _ray_to_outline(poly, ox, oz, a):
    dx, dz = math.cos(a), math.sin(a)
    best = None
    for (x0, z0), (x1, z1) in zip(poly, poly[1:] + poly[:1]):
        ex, ez = x1 - x0, z1 - z0
        den = dx * ez - dz * ex
        if abs(den) < 1e-9:
            continue
        t = ((x0 - ox) * ez - (z0 - oz) * ex) / den
        s = ((x0 - ox) * dz - (z0 - oz) * dx) / den
        if t > 0 and -1e-6 <= s <= 1 + 1e-6:
            best = t if best is None else min(best, t)
    return best


def plinth(r, b):
    plan = H.plan_pen(b)
    pen = Pen(b)
    poly = G.cut_rect(-2.95, 2.95, -2.95, 2.95, 0.25)
    ox, oz = TA
    ri, ro = SHAFT
    angles = sorted(set([i * 360 / 120 for i in range(120)] +
                        [round(math.degrees(math.atan2(z - oz, x - ox)) % 360, 6) for x, z in poly]))
    wedges = []
    for a0, a1 in zip(angles, angles[1:] + [angles[0] + 360]):
        r0, r1 = math.radians(a0), math.radians(a1)
        d0, d1 = _ray_to_outline(poly, ox, oz, r0), _ray_to_outline(poly, ox, oz, r1)
        mid = (a0 + a1) / 2
        bridge = abs(((mid - 90) + 180) % 360 - 180) <= BRIDGE
        inner = ri if bridge else ro
        if min(d0, d1) <= inner + 0.04:
            continue
        p = [(ox + math.cos(r0) * inner, oz + math.sin(r0) * inner), (ox + math.cos(r0) * d0, oz + math.sin(r0) * d0),
             (ox + math.cos(r1) * d1, oz + math.sin(r1) * d1), (ox + math.cos(r1) * inner, oz + math.sin(r1) * inner)]
        wedges.append((p, bridge, a0, a1))
    for p, bridge, a0, a1 in wedges:
        plan.plate(p, 0.0, 0.2, "graphite", 0.0, lv=2)
        plan.plate(p, 0.2, 0.24, "deck" if not bridge else "graphite_dark", 0.0, lv=2)
    # tower foundation disc
    pen.lathe((ox, 0, oz), Y, [(ri, 0), (ri, 0.24), (0, 0.24)], "graphite", 48, lv=2)
    pen.lathe((ox, 0.24, oz), Y, [(ri - 0.06, 0), (ri - 0.06, 0.02), (0, 0.02)], "graphite_dark", 48, lv=1)
    # yellow rim and hazard teeth around the open shaft
    for p, bridge, a0, a1 in wedges:
        if bridge:
            continue
        m0, m1 = math.radians(a0), math.radians(a1)
        q = [(ox + math.cos(m0) * ro, oz + math.sin(m0) * ro), (ox + math.cos(m0) * (ro + 0.08), oz + math.sin(m0) * (ro + 0.08)),
             (ox + math.cos(m1) * (ro + 0.08), oz + math.sin(m1) * (ro + 0.08)), (ox + math.cos(m1) * ro, oz + math.sin(m1) * ro)]
        plan.plate(q, 0.24, 0.255, "hazard" if int(a0 / 3) % 2 == 0 else "graphite_dark", 0.0, lv=1)
    # anchor bolts in the slab corners and front hazard band
    for sx in (-1, 1):
        pen.lathe((sx * 2.72, 0.24, 2.72), Y, [(0.05, 0), (0.05, 0.02), (0.03, 0.035), (0, 0.035)], "iron", 6, lv=0)
    pen.hazard((0, 0.11, 2.955), (5.3, 0.12, 0.012), 18, lv=1)
    # railing around the open shaft
    pts = []
    for k in range(-BRIDGE - 2, -360 + BRIDGE + 1, -10):
        a = 90 + k
        x, z = at(ro + 0.08, a)
        if _ray_to_outline(poly, ox, oz, math.radians(a)) > ro + 0.3:
            pts.append((x, 0.24, z))
        elif pts:
            break
    if len(pts) > 1:
        H.railing(pen, pts, 1.0, "safety", 0.75, lv=1)
    pts = []
    for k in range(BRIDGE + 2, 360 - BRIDGE - 1, 10):
        a = 90 + k
        x, z = at(ro + 0.08, a)
        if _ray_to_outline(poly, ox, oz, math.radians(a)) > ro + 0.3:
            pts.append((x, 0.24, z))
        elif pts:
            break
    if len(pts) > 1:
        H.railing(pen, pts, 1.0, "safety", 0.75, lv=1)


# ------------------------------------------------------------------ lattice tower, riser, lift, ladder
def tower(r, b):
    pen = Pen(b)
    ox, oz = TA
    corners = [(ox + sx * HALF, oz + sz * HALF) for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    for x, z in corners:
        pen.box((x, 0.27, z), (0.26, 0.06, 0.26), "graphite_dark", bevel=0.01, lv=1)
        pen.bolts([(x + dx, 0.3, z + dz) for dx in (-0.09, 0.09) for dz in (-0.09, 0.09)], Y, 0.018)
        pen.box((x, (0.24 + TOP) / 2, z), (0.12, TOP - 0.24, 0.12), "safety", bevel=0.015, lv=2)
    levels = [0.24 + k * (TOP - 0.24) / 8 for k in range(9)]
    for i, (a, c) in enumerate(zip(corners, corners[1:] + corners[:1])):
        for y0, y1 in zip(levels, levels[1:]):
            beam(pen, (a[0], y0 + 0.08, a[1]), (c[0], y1 - 0.08, c[1]), 0.045, 0.045, "graphite", lv=2 if i % 2 == 0 else 1)
            beam(pen, (c[0], y0 + 0.08, c[1]), (a[0], y1 - 0.08, a[1]), 0.045, 0.045, "graphite", lv=1)
        for y in levels[1:-1]:
            beam(pen, (a[0], y, a[1]), (c[0], y, c[1]), 0.07, 0.07, "graphite", lv=2)
    for y in levels[2:-1:2]:
        pen.box((ox, y + 0.045, oz), (2 * HALF - 0.04, 0.02, 2 * HALF - 0.04), "deck", bevel=0.0, lv=1)
    # top platform and slewing ring
    pen.box((ox, TOP + 0.04, oz), (2 * HALF + 0.26, 0.08, 2 * HALF + 0.26), "graphite", bevel=0.02, lv=2)
    pen.box((ox, TOP - 0.02, oz), (2 * HALF + 0.2, 0.05, 2 * HALF + 0.2), "safety", bevel=0.0, lv=1)
    pen.lathe((ox, TOP + 0.08, oz), Y, [(0.62, 0), (0.62, 0.05), (0.56, 0.07), (0.56, 0.08), (0, 0.08)], "graphite_dark", 40, lv=2)
    pen.ring((ox, TOP + 0.08, oz), Y, 0.6, 0.66, 0, 0.04, "hazard", 40, lv=1)
    # riser in the tower: from the slewing joint down to the low line under the lift
    pen.tube((ox, LINE[0], oz), (ox, TOP + 0.02, oz), 0.16, "aqua", 18, lv=2)
    for y in levels[1:-1]:
        H.collar(pen, (ox, y, oz), Y, 0.16, 0.05, "safety", lv=1)
        for s in (-1, 1):
            beam(pen, (ox + s * 0.16, y, oz), (ox + s * (HALF - 0.04), y, oz), 0.04, 0.04, "graphite_dark", lv=0)
    pipe(pen, [(ox, LINE[0], oz), (ox, LINE[0], LINE[1]), (TURB[0], LINE[0], LINE[1]), (TURB[0], LINE[0], TURB[1] + 0.56)], 0.13, "aqua",
         bend=0.26, flanges=True)
    pen.lathe((ox, LINE[0] - 0.2, oz), Y, [(0.0, 0), (0.22, 0), (0.22, 0.18), (0.16, 0.2), (0, 0.2)], "graphite", 18, lv=1)
    for x in (0.9, 1.65):
        pen.box((x, (0.24 + LINE[0] - 0.12) / 2, LINE[1]), (0.16, LINE[0] - 0.12 - 0.24, 0.2), "graphite", bevel=0.0, lv=1)
    # ladder with hoops on the +z face, service lift beside it
    fz = oz + HALF
    H.ladder(pen, (ox - 0.3, 0.24, fz + 0.06), TOP - 0.3, 0.3, axis=Z, hoops=True)
    for y in (2.0, 4.0, 6.0, 8.0):
        pen.box((ox - 0.3, y, fz + 0.03), (0.36, 0.04, 0.06), "graphite", bevel=0.0, lv=0)
    lx = ox + 0.22
    for s in (-1, 1):
        pen.box((lx + s * 0.26, (0.3 + TOP - 0.2) / 2, fz + 0.04), (0.04, TOP - 0.5, 0.05), "chrome", bevel=0.0, lv=1)
    pen.box((lx, TOP - 0.15, fz + 0.06), (0.62, 0.1, 0.1), "graphite", bevel=0.01, lv=1)
    pen.box((lx, 0.75, fz + 0.06), (0.62, 0.06, 0.1), "graphite", bevel=0.01, lv=1)
    lift = r.moving("Aufzug", (lx, 0.8, fz + 0.32), b, "Slide", Y, 6.4, "working", "service lift runs up the tower while the pump works")
    q = Pen(lift)
    q.box((lx, 0.82, fz + 0.32), (0.5, 0.04, 0.46), "graphite", bevel=0.01, lv=2)
    q.box((lx, 1.52, fz + 0.32), (0.5, 0.04, 0.46), "safety", bevel=0.01, lv=2)
    for sx in (-1, 1):
        for sz in (-1, 1):
            q.box((lx + sx * 0.23, 1.17, fz + 0.32 + sz * 0.21), (0.03, 0.68, 0.03), "safety", bevel=0.0, lv=1)
    q.box((lx, 1.0, fz + 0.545), (0.46, 0.03, 0.02), "hazard", bevel=0.0, lv=0)
    q.box((lx, 1.2, fz + 0.545), (0.46, 0.02, 0.02), "safety", bevel=0.0, lv=0)
    q.box((lx, 1.555, fz + 0.32), (0.08, 0.03, 0.08), "glow_amber", bevel=0.0, lv=0)
    for s in (-1, 1):
        q.box((lx + s * 0.26, 1.17, fz + 0.1), (0.05, 0.2, 0.06), "graphite_dark", bevel=0.0, lv=0)


# ------------------------------------------------------------------ jib with telescope and suction head
def jib(r, b):
    ox, oz = TA
    j = r.part("Ausleger", pivot=(ox, JIB, oz), parent=b)
    q = Pen(j)
    tz = oz - TIP
    # turntable
    q.lathe((ox, TOP + 0.165, oz), Y, [(0.0, 0), (0.6, 0), (0.6, 0.115), (0.5, 0.195), (0, 0.195)], "aqua", 36, lv=2)
    q.ring((ox, TOP + 0.24, oz), Y, 0.48, 0.52, 0, 0.04, "safety", 36, lv=1)
    q.tube((ox, TOP + 0.3, oz), (ox, JIB + 0.75, oz), 0.1, "safety", 14, lv=2)
    # main jib: two box girders to the tip, the pipe of the telescope runs between them
    for s in (-1, 1):
        beam(q, (ox + s * 0.18, JIB - 0.02, oz + 0.75), (ox + s * 0.18, JIB - 0.1, tz - 0.12), 0.08, 0.18, "safety")
        beam(q, (ox + s * 0.18, JIB + 0.72, oz), (ox + s * 0.18, JIB + 0.02, tz + 0.02), 0.05, 0.05, "graphite", lv=1)
        beam(q, (ox + s * 0.18, JIB + 0.72, oz), (ox + s * 0.18, JIB + 0.02, oz + 0.72), 0.05, 0.05, "graphite", lv=1)
    for zz in (oz - 0.45, oz - 0.9):
        q.box((ox, JIB - 0.04, zz), (0.42, 0.06, 0.06), "graphite", bevel=0.0, lv=1)
    # suction pipe of the jib: from the telescope sleeve over to the turntable
    pipe(q, [(ox, JIB - 0.03, tz), (ox, JIB + 0.08, tz + 0.1), (ox, JIB + 0.08, oz - 0.22), (ox, TOP + 0.36, oz)], 0.11, "aqua", bend=0.2,
         flanges=False)
    # telescope sleeve at the tip
    q.lathe((ox, PIPE_TOP - 0.02, tz), Y, [(0.29, 0), (0.29, 0.38), (0.25, 0.42), (0, 0.42)], "graphite", 28, lv=2)
    q.ring((ox, PIPE_TOP + 0.12, tz), Y, 0.28, 0.32, 0, 0.05, "safety", 28, lv=1)
    q.screws((ox, PIPE_TOP + 0.4, tz), Y, 0.2, 6, 0.014)
    # counter jib with counterweight and hoist drum
    cz = oz + 0.75
    q.box((ox, JIB + 0.05, cz - 0.1), (0.56, 0.4, 0.3), "graphite", bevel=0.04, lv=2)
    for k in range(3):
        q.box((ox, JIB - 0.08 + k * 0.13, cz + 0.08), (0.58, 0.1, 0.06), "hazard" if k % 2 == 0 else "graphite_dark", bevel=0.01, lv=1)
    dy, dz_ = JIB + 0.42, cz - 0.25
    for s in (-1, 1):
        q.box((ox + s * 0.3, (JIB + 0.25 + dy) / 2, dz_), (0.04, dy - JIB - 0.25 + 0.05, 0.16), "graphite", bevel=0.0, lv=1)
    drum = r.moving("Seiltrommel", (ox, dy, dz_), j, "Spin", X, 160, "working", "cable drum on the counter jib turns with the telescope")
    dq = Pen(drum)
    dq.tube((ox - 0.275, dy, dz_), (ox + 0.275, dy, dz_), 0.03, "chrome", 8, lv=0)
    dq.tube((ox - 0.25, dy, dz_), (ox + 0.25, dy, dz_), 0.09, "graphite_dark", 16, lv=1)
    for s in (-1, 1):
        dq.ring((ox + s * 0.24, dy, dz_), X, 0.03, 0.13, -0.015, 0.015, "safety", 18, lv=1)
    for k in range(5):
        dq.ring((ox - 0.18 + k * 0.09, dy, dz_), X, 0.08, 0.1, -0.04, 0.04, "hose", 16, lv=0)
    # guide rollers under the sleeve run on the outer telescope pipe
    for i, (dx, dz, axis) in enumerate(((0.3, 0.0, Z), (-0.3, 0.0, Z), (0.0, 0.3, X), (0.0, -0.3, X))):
        c = (ox + dx, PIPE_TOP - 0.12, tz + dz)
        side = Vector((dx, 0, dz)).normalized()
        for s_ in (-1, 1):
            o = Vector(axis) * s_ * 0.045
            q.box((c[0] + o.x + side.x * 0.02, PIPE_TOP - 0.06, c[2] + o.z + side.z * 0.02), (0.02 if axis == X else 0.07, 0.16, 0.07 if axis == X else 0.02),
                  "graphite", bevel=0.0, lv=1)
        roll = r.moving(f"Fuehrungsrolle{i}", c, j, "Spin", axis, 260 * (1 if i % 2 == 0 else -1), "working",
                        "guide roller under the telescope sleeve turns while the pipe moves")
        rq = Pen(roll)
        rq.ring(c, axis, 0.015, 0.06, -0.03, 0.03, "safety", 16, lv=1)
        rq.ring(c, axis, 0.04, 0.062, -0.012, 0.012, "graphite_dark", 16, lv=0)
    # beacon on the mast head (PumpRig: Warnleuchte) and anemometer on the counter jib
    H.beacon(r, j, (ox, JIB + 0.87, oz), cage=True)
    q.tube((ox + 0.22, JIB + 0.25, cz - 0.1), (ox + 0.22, JIB + 0.55, cz - 0.1), 0.015, "graphite", 6, lv=1)
    an = r.moving("Windmesser", (ox + 0.22, JIB + 0.55, cz - 0.1), j, "Spin", Y, 300, "always", "anemometer cups turn in the wind")
    aq = Pen(an)
    aq.tube((ox + 0.22, JIB + 0.555, cz - 0.1), (ox + 0.22, JIB + 0.62, cz - 0.1), 0.012, "chrome", 6, lv=0)
    for k in range(3):
        a = math.radians(k * 120)
        tip = (ox + 0.22 + math.cos(a) * 0.1, JIB + 0.6, cz - 0.1 + math.sin(a) * 0.1)
        aq.tube((ox + 0.22, JIB + 0.6, cz - 0.1), tip, 0.007, "chrome", 5, lv=0)
        aq.lathe(tip, (math.sin(a), 0, -math.cos(a)), [(0.0, -0.018), (0.03, -0.01), (0.03, 0.012), (0.0, 0.018)], "safety", 10, lv=0)
    # telescope (PumpRig: Saugrohr0..2 slide down by 2.1 m each, nested; Saugkopf turns about y)
    parent = j
    specs = (("Saugrohr0", 0.235, 2.4, "aqua", "safety"), ("Saugrohr1", 0.195, 2.52, "hull", "aqua"), ("Saugrohr2", 0.155, 2.64, "safety", "graphite"))
    for i, (name, rad, length, col, band) in enumerate(specs):
        p = r.part(name, pivot=(ox, PIPE_TOP, tz), parent=parent)
        if i:
            r.bright.add(name)
        pq = Pen(p)
        top = PIPE_TOP - 0.12 * i
        bot = PIPE_TOP - length
        pq.tube((ox, bot, tz), (ox, top, tz), rad, col, 24, lv=2)
        pq.ring((ox, bot, tz), Y, rad - 0.01, rad + 0.03, 0, 0.08, band, 24, lv=1)
        for k in range(3):
            y = bot + 0.5 + k * 0.7
            if y < top - 0.3:
                pq.ring((ox, y, tz), Y, rad - 0.005, rad + 0.012, 0, 0.05, band, 24, lv=0)
        if pq.lod == 0:
            for k in range(4):
                y = bot + 0.25 + k * 0.55
                pq.box((ox + rad + 0.004, y, tz), (0.012, 0.18, 0.04), "graphite_dark", bevel=0.0, lv=0)
        parent = p
    head = r.part("Saugkopf", pivot=(ox, HEAD, tz), parent=parent)
    hq = Pen(head)
    hq.lathe((ox, HEAD - 0.34, tz), Y, [(0.0, 0), (0.22, 0.0), (0.3, 0.05), (0.3, 0.26), (0.2, 0.32), (0.16, 0.34), (0, 0.34)], "graphite", 28, lv=2)
    hq.ring((ox, HEAD - 0.2, tz), Y, 0.29, 0.31, 0, 0.1, "glow_water", 28, lv=1)
    if hq.lod < 2:
        for k in range(12):
            a = math.radians(k * 30)
            hq.box((ox + math.cos(a) * 0.3, HEAD - 0.15, tz + math.sin(a) * 0.3), (0.05, 0.2, 0.025), "safety", rot=(0, -k * 30 + 90, 0),
                   bevel=0.0, lv=1)
    hq.lathe((ox, HEAD - 0.36, tz), Y, [(0.0, 0), (0.12, 0.0), (0.12, 0.02), (0, 0.02)], "glow_water", 16, lv=1)
    r.anchor("Saugpunkt", (ox, HEAD - 0.32, tz), head)


# ------------------------------------------------------------------ machine house with the engine on its roof (front left)
def house(r, b):
    pen = Pen(b)
    x0, x1, z0, z1 = HOUSE
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    pen.box((cx, (0.24 + ROOF) / 2, cz), (x1 - x0, ROOF - 0.24, z1 - z0), "hull", bevel=0.05, lv=2)
    pen.box((cx, 0.3, cz), (x1 - x0 + 0.06, 0.12, z1 - z0 + 0.06), "graphite", bevel=0.02, lv=1)
    pen.box((cx, ROOF - 0.04, cz), (x1 - x0 + 0.1, 0.1, z1 - z0 + 0.1), "graphite", bevel=0.03, lv=2)
    pen.box((cx, ROOF - 0.06, cz), (x1 - x0 + 0.12, 0.05, z1 - z0 + 0.12), "safety", bevel=0.01, lv=1)
    # corner posts, seams and a dark base band
    for x in (x0, x1):
        for z in (z0, z1):
            pen.box((x, (0.24 + ROOF - 0.08) / 2, z), (0.1, ROOF - 0.32, 0.1), "graphite", bevel=0.02, lv=1)
    for y in (1.0, 2.05):
        pen.box((cx, y, z1 + 0.003), (x1 - x0 - 0.1, 0.03, 0.01), "hull_shade", bevel=0.0, lv=0)
        pen.box((x0 - 0.003, y, cz), (0.01, 0.03, z1 - z0 - 0.1), "hull_shade", bevel=0.0, lv=0)
    for x in (-2.35, -0.85):
        pen.box((x, (0.36 + ROOF - 0.1) / 2, z1 + 0.003), (0.03, ROOF - 0.46, 0.01), "hull_shade", bevel=0.0, lv=0)
    pen.box((cx, 0.45, z1 + 0.006), (x1 - x0 - 0.1, 0.1, 0.012), "graphite_dark", bevel=0.0, lv=0)
    pen.box((x0 - 0.006, 0.45, cz), (0.012, 0.1, z1 - z0 - 0.1), "graphite_dark", bevel=0.0, lv=0)
    rp = H.Pen(b, H.bone_frame((x1 + 0.002, 0, 0), (0, 0, 1), Y, (1, 0, 0)))
    rp.louvre((1.0, 1.9), (0.9, 1.7), (0.0, 0.05), 6, lv=0)
    pen.box((x1 + 0.03, 2.3, 1.45), (0.06, 0.14, 0.4), "safety", bevel=0.01, lv=0)
    pen.box((cx, 1.3, z1 + 0.004), (x1 - x0 - 0.1, 0.08, 0.012), "petrol", bevel=0.0, lv=1)
    # front: gauge panel (PumpRig: Zeiger0 pressure, Zeiger1 fill, Zeiger2 speed), level marks, door
    pen.box((-1.6, 1.25, z1 + 0.012), (1.3, 0.5, 0.024), "graphite_dark", bevel=0.01, lv=1)
    for i, x in enumerate((-2.0, -1.2, -1.6)):
        c = (x, 1.25, z1 + 0.07)
        H.dial(pen, c, 0.17 if i < 2 else 0.12)
        H.needle(r, f"Zeiger{i}", c, 0.17 if i < 2 else 0.12, b)
    H.level_marks(r, b, (-1.75, 2.45, z1 + 0.04), LEVELS)
    dx0, dx1 = -0.1, 0.45
    pen.box(((dx0 + dx1) / 2, 1.18, z1 + 0.006), (dx1 - dx0 + 0.1, 1.98, 0.012), "graphite", bevel=0.0, lv=1)
    door = r.moving("Tuer", (dx1, 1.15, z1 + 0.03), b, "Turn", Y, 100, "door", "house door swings open when somebody comes close")
    dq = Pen(door)
    dq.box(((dx0 + dx1) / 2, 1.17, z1 + 0.03), (dx1 - dx0, 1.8, 0.04), "aqua", bevel=0.015, lv=2)
    dq.box(((dx0 + dx1) / 2, 1.6, z1 + 0.052), (dx1 - dx0 - 0.16, 0.5, 0.008), "screen", bevel=0.0, lv=1)
    dq.box((dx0 + 0.07, 1.1, z1 + 0.07), (0.03, 0.18, 0.04), "chrome", bevel=0.0, lv=0)
    dq.box(((dx0 + dx1) / 2, 0.6, z1 + 0.052), (dx1 - dx0 - 0.1, 0.06, 0.008), "hazard", bevel=0.0, lv=0)
    pen.box(((dx0 + dx1) / 2, 2.25, z1 + 0.05), (0.2, 0.1, 0.08), "graphite", bevel=0.01, lv=1)
    pen.box(((dx0 + dx1) / 2, 2.25, z1 + 0.09), (0.12, 0.05, 0.01), "glow_amber", bevel=0.0, lv=0)
    # side windows (left) and back vents
    sp = H.Pen(b, H.bone_frame((x0 - 0.002, 0, 0), (0, 0, -1), Y, (-1, 0, 0)))
    for z in (0.95, 1.85):
        sp.span((-z - 0.3, -z + 0.3), (1.45, 2.25), (0.0, 0.012), "graphite_dark", 0.0, lv=1)
        sp.span((-z - 0.26, -z + 0.26), (1.49, 2.21), (0.012, 0.02), "screen", 0.0, lv=1)
        sp.span((-z - 0.015, -z + 0.015), (1.49, 2.21), (0.02, 0.03), "graphite_dark", 0.0, lv=0)
    sp.span((-2.2, -0.6), (0.6, 0.66), (0.0, 0.014), "safety", 0.0, lv=1)
    bp = H.Pen(b, H.bone_frame((0, 0, z0 - 0.002), (-1, 0, 0), Y, (0, 0, -1)))
    for x in (-2.2, -1.2):
        bp.louvre((-x - 0.35, -x + 0.35), (0.6, 1.4), (0.0, 0.05), 5, lv=0)
    # roof: railing, ventilator, engine
    H.railing(pen, [(x0 + 0.08, ROOF + 0.01, z1 - 0.08), (x0 + 0.08, ROOF + 0.01, z0 + 0.08)], 0.8, "safety", 0.9, lv=1)
    H.railing(pen, [(x1 - 0.4, ROOF + 0.01, z1 - 0.08), (x0 + 0.25, ROOF + 0.01, z1 - 0.08)], 0.8, "safety", 0.9, lv=1)
    H.whirly(r, "Dachluefter", (-2.45, ROOF + 0.06, 1.75), b, 0.15, 0.22, "always", 160, "roof ventilator of the machine house")
    pen.tube((-2.45, ROOF, 1.75), (-2.45, ROOF + 0.065, 1.75), 0.09, "graphite", 12, lv=1)


def engine(r, b):
    sy, sz = SH
    pen = Pen(b)
    H.crank_engine(r, b, SH, XS, RIG["crank"], RIG["rod"], FLY, bore=0.17, cyl_color="aqua", ends=(-2.38, 0.2), floor=ROOF)
    fx, fr, fw = FLY
    # the flywheel turns beside the house: outer bearing on a pedestal from the plinth and a guard
    fw_part = next(p for p in r.parts if p.name == "Schwungrad0")
    Pen(fw_part).tube((fx + 0.1, sy, sz), (fx + 0.3, sy, sz), 0.06, "chrome", 12, lv=1)
    px = fx + 0.26
    pen.box((px, (0.24 + sy - 0.08) / 2, sz), (0.16, sy - 0.08 - 0.24, 0.3), "graphite", bevel=0.02, lv=2)
    pen.box((px, 0.3, sz), (0.34, 0.12, 0.46), "graphite_dark", bevel=0.01, lv=1)
    pen.ring((px - 0.055, sy, sz), X, 0.071, 0.12, 0, 0.11, "safety", 20, lv=1)
    for y in (1.0, 2.0):
        pen.box((px + 0.085, y, sz), (0.012, 0.12, 0.22), "hazard", bevel=0.0, lv=0)
    for k in range(9):
        a0, a1 = math.radians(200 + k * 16), math.radians(216 + k * 16)
        p0 = (fx, sy + (fr + 0.08) * math.sin(a0), sz + (fr + 0.08) * math.cos(a0))
        p1 = (fx, sy + (fr + 0.08) * math.sin(a1), sz + (fr + 0.08) * math.cos(a1))
        beam(pen, p0, p1, fw + 0.1, 0.03, "hazard" if k % 2 == 0 else "graphite_dark", lv=1 if k % 2 == 0 else 0)
    for s in (-1, 1):
        a = math.radians(270 + s * 72)
        e = (fx, sy + (fr + 0.08) * math.sin(a), sz + (fr + 0.08) * math.cos(a))
        pen.tube((fx, 0.24, e[2]), e, 0.03, "graphite", 8, lv=1)
        pen.box((fx, 0.27, e[2]), (0.14, 0.06, 0.14), "graphite_dark", bevel=0.0, lv=0)
    # discharge manifold in front of the cylinders, air dome, flow window, over to the tank
    my, mz = 4.84, sz + 0.45
    for x in XS:
        pipe(pen, [(x, my, sz + 0.17), (x, my, mz)], 0.06, "aqua", flanges=False, lv=1)
        H.flange(pen, (x, my, sz + 0.19), Z, 0.06)
    tx, tz, tr = TANK
    pipe(pen, [(-2.55, my, mz), (tx, my, mz), (tx, 3.55, mz)], 0.08, "aqua", bend=0.22, flanges=False)
    pen.lathe((-2.55, my, mz), X, [(0, 0), (0.1, 0), (0.1, -0.05), (0.06, -0.08), (0, -0.08)], "graphite", 14, lv=1)
    pen.tube((-1.1, my + 0.06, mz), (-1.1, my + 0.15, mz), 0.06, "graphite", 12, lv=1)
    pen.lathe((-1.1, my + 0.15, mz), Y, [(0, 0), (0.15, 0.02), (0.18, 0.12), (0.17, 0.24), (0.11, 0.31), (0, 0.34)], "brass", 18, lv=2)
    pen.ring((-1.1, my + 0.26, mz), Y, 0.175, 0.195, 0, 0.04, "graphite", 18, lv=0)
    H.flow_window(r, "Durchflussrad", b, (-0.5, my, mz), Z, 0.1, proud=0.11)
    # governor (PumpRig: Regler + Reglerarm0/1)
    pen.box((0.3, my + 0.1, mz), (0.16, 0.05, 0.16), "graphite", bevel=0.01, lv=1)
    H.governor(r, b, (0.3, my + 0.12, mz), height=0.45, arm=0.22)
    # suction header behind the cylinders, down the back of the house to the low line
    hy, hz = 4.57, sz - 0.44
    for x in XS:
        pipe(pen, [(x, hy, hz), (x, hy, sz - 0.17)], 0.055, "tank_shade", flanges=False, lv=1)
        H.flange(pen, (x, hy, sz - 0.18), (0, 0, -1), 0.055)
    pipe(pen, [(-2.55, hy, hz), (0.42, hy, hz), (0.42, LINE[0], hz), (0.42, LINE[0], LINE[1] + 0.12)], 0.065, "tank_shade", bend=0.18,
         flanges=False)
    pen.lathe((-2.55, hy, hz), X, [(0, 0), (0.08, 0), (0.08, -0.05), (0, -0.06)], "graphite", 12, lv=1)
    for y in (1.2, 2.2):
        pen.box((0.42, y, hz + 0.06), (0.1, 0.06, 0.12), "graphite", bevel=0.0, lv=0)
    for x in (-2.28, -1.7, -1.1, -0.5, 0.12):
        pen.lathe((x, sy + 0.115, sz), Y, [(0.012, 0), (0.035, 0.03), (0.045, 0.09), (0.0, 0.1)], "brass", 10, lv=0)


# ------------------------------------------------------------------ tank with sight glass, outlet, console (front right)
def tank(r, b):
    tx, tz, R = TANK
    pen = Pen(b)
    pen.lathe((tx, 0.24, tz), Y, [(R * 0.82, 0), (R * 0.82, 0.16), (R * 0.75, 0.2), (0, 0.2)], "graphite", 32, lv=2)
    prof = [(0, 0.42), (R * 0.7, 0.42), (R * 0.93, 0.47), (R, 0.58), (R, 3.1), (R * 0.97, 3.2), (R * 0.85, 3.34), (R * 0.6, 3.44),
            (R * 0.3, 3.5), (0, 3.51)]
    pen.lathe((tx, 0, tz), Y, prof, "tank", 56, lv=2)
    for y, keep in ((0.7, 1), (1.6, 2), (2.5, 1)):
        pen.ring((tx, y, tz), Y, R - 0.01, R + 0.03, 0, 0.08, "aqua", 56, lv=keep)
    pen.ring((tx, 3.1, tz), Y, R - 0.01, R + 0.02, 0, 0.04, "safety", 56, lv=1)
    pen.ring((tx, 1.95, tz), Y, R - 0.01, R + 0.012, 0, 0.36, "petrol", 56, lv=2)
    for k in range(12):
        a = math.radians(k * 30 + 15)
        for y0, y1 in ((0.82, 1.55), (2.36, 2.46), (2.62, 3.02)):
            pen.box((tx + math.cos(a) * (R + 0.012), (y0 + y1) / 2, tz + math.sin(a) * (R + 0.012)), (0.03, y1 - y0, 0.05), "tank_shade",
                    rot=(0, -math.degrees(a), 0), bevel=0.0, lv=0)
    a = math.radians(30)
    n = Vector((math.cos(a), 0, math.sin(a)))
    e = H.Pen(b, H.bone_frame((tx + n.x * (R + 0.012), 2.13, tz + n.z * (R + 0.012)), Vector((-math.sin(a), 0, math.cos(a))), Y, n))
    e.lathe((0, 0, 0), Z, [(0.0, 0.0), (0.22, 0.0), (0.22, 0.014), (0.0, 0.016)], "hull", 24, lv=1)
    e.ring((0, 0, 0), Z, 0.19, 0.22, 0.0, 0.022, "safety", 24, lv=1)
    drop = [(0.12 * math.sin(math.radians(t)), -0.03 - 0.12 * math.cos(math.radians(t))) for t in range(-110, 111, 20)] + [(0.0, 0.16)]
    e.plate(drop, 0.012, 0.024, "glow_water", 0.0, lv=1)
    # sight glass in front (PumpRig: Fuellstand), float marker beside it
    H.sight_glass(r, b, (tx, 0.8, tz + R + 0.16), 2.15, 0.058)
    for y in (0.85, 2.9):
        pen.tube((tx, y, tz + R + 0.04), (tx, y, tz + R - 0.05), 0.03, "chrome", 8, lv=1)
    fx, fz = tx + 0.2, tz + R + 0.08
    for y in (0.78, 3.0):
        pen.box((fx, y, fz - 0.05), (0.08, 0.04, 0.1), "graphite", bevel=0.0, lv=1)
    pen.tube((fx, 0.78, fz), (fx, 3.0, fz), 0.01, "chrome", 6, lv=1)
    fl = r.moving("Pegelschwimmer", (fx, 0.9, fz), b, "Slide", Y, 1.95, "fill", "float marker beside the sight glass rises with the fill")
    q = Pen(fl)
    q.box((fx, 0.9, fz), (0.06, 0.09, 0.06), "hazard", bevel=0.012, lv=1)
    q.lathe((fx, 0.9, fz + 0.03), Z, [(0.0, 0), (0.024, 0.0), (0.024, 0.012), (0, 0.02)], "glow_amber", 8, lv=0)
    # manhole and roof ladder
    m = Vector((tx - 0.3, 3.42, tz - 0.1))
    pen.lathe(tuple(m - Vector((0, 0.08, 0))), Y, [(0.16, 0), (0.16, 0.12), (0.18, 0.12), (0.18, 0.16), (0, 0.17)], "aqua_dark", 18, lv=1)
    H.ladder(pen, (tx + R + 0.16, 0.24, tz - 0.3), 3.1, 0.36, axis=X)
    for y in (1.2, 2.4):
        pen.box((tx + R + 0.08, y, tz - 0.3), (0.17, 0.04, 0.4), "graphite", bevel=0.0, lv=1)
    # outlet: tank -> booster -> nozzle on the right front (Port_Out)
    pipe(pen, [(tx + 0.4, 1.2, tz + 0.62), (2.62, 1.2, 2.45), (2.62, 1.2, 2.72), (2.9, 1.2, 2.72)], 0.08, "aqua", bend=0.16, flanges=False)
    pen.lathe((2.9, 1.2, 2.72), X, [(0.1, 0), (0.1, 0.04), (0.12, 0.04), (0.12, 0.1), (0.08, 0.12), (0, 0.12)], "graphite", 18, lv=2)
    pen.ring((2.95, 1.2, 2.72), X, 0.1, 0.125, 0, 0.03, "glow_water", 18, lv=1)
    for z in (2.5, 2.72):
        pen.box((2.62, (0.24 + 1.12) / 2, z), (0.06, 1.12 - 0.24, 0.06), "graphite", bevel=0.0, lv=1)
    r.anchor("Port_Out", (3.3, 1.2, 2.72), b)
    # console (Bedienpult) in front between house and tank
    H.console(r, b, (0.95, 0.95, 2.6), base=0.24, width=0.8)
    # status lamp on its post behind the tank
    H.status_lamp(r, b, (2.72, 4.2, 0.55), post_from=0.24, post_r=0.05)
    pen.box((2.72, 0.27, 0.55), (0.26, 0.06, 0.26), "graphite", bevel=0.01, lv=1)
    for y in (1.2, 2.6):
        H.collar(pen, (2.72, y, 0.55), Y, 0.05, 0.06, "safety", lv=1)


# ------------------------------------------------------------------ front valve line (PumpRig: Ventilrad0/1)
def valves(r, b):
    pen = Pen(b)
    z1 = HOUSE[3]
    pz = 2.52
    pipe(pen, [(-2.3, 0.62, z1), (-2.3, 0.62, pz), (-0.3, 0.62, pz), (-0.3, 0.62, z1)], 0.07, "tank_shade", bend=0.14, flanges=False)
    for x in (-2.3, -0.3):
        H.flange(pen, (x, 0.62, z1 + 0.03), Z, 0.07)
    for i, x in enumerate((-1.6, -0.75)):
        pen.box((x, 0.62, pz), (0.2, 0.22, 0.2), "graphite", bevel=0.02, lv=2)
        pen.box((x, 0.62, pz + 0.12), (0.12, 0.12, 0.06), "graphite_dark", bevel=0.01, lv=1)
        pen.tube((x, 0.62, pz + 0.15), (x, 0.62, 2.73), 0.025, "chrome", 8, lv=1)
        H.handwheel(r, f"Ventilrad{i}", (x, 0.62, 2.75), 0.2, b, Z, "red" if i == 0 else "safety")
        for s in (-1, 1):
            pen.box((x + s * 0.06, 0.37, pz), (0.05, 0.26, 0.12), "graphite", bevel=0.0, lv=0)
    H.flow_window(r, "Schauglas", b, (-1.18, 0.62, pz), Z, 0.08, proud=0.09, amount=420)


# ------------------------------------------------------------------ turbine (right) and radiator (left)
def turbine(r, b):
    tx, tz = TURB
    pen = Pen(b)
    pen.lathe((tx, 0.24, tz), Y, [(0.56, 0), (0.56, 0.08), (0.5, 0.12), (0.5, 1.0), (0.55, 1.04), (0.55, 1.1), (0.0, 1.1)], "aqua", 36, lv=2)
    pen.screws((tx, 0.32, tz), Y, 0.53, 12, 0.016)
    for y in (0.5, 1.0):
        pen.ring((tx, y, tz), Y, 0.49, 0.545, 0, 0.05, "graphite", 36, lv=1)
    top = 1.34
    pen.ring((tx, top - 0.06, tz), Y, 0.25, 0.55, 0, 0.06, "graphite", 36, lv=2)
    pen.ring((tx, top, tz), Y, 0.5, 0.57, 0, 0.3, "safety", 40, lv=2)
    pen.ring((tx, top + 0.15, tz), Y, 0.565, 0.578, 0, 0.05, "glow_water", 40, lv=1)
    pen.tube((tx, top - 0.06, tz), (tx, top - 0.02, tz), 0.1, "chrome", 14, lv=1)
    t = r.part("Turbine0", pivot=(tx, top + 0.1, tz), parent=b)
    q = Pen(t)
    q.fan((tx, top + 0.1, tz), Y, 0.47, 9, "hull", "aqua", 0.15, lv=2)
    q.lathe((tx, top + 0.17, tz), Y, [(0.13, 0), (0.13, 0.07), (0.09, 0.17), (0.04, 0.24), (0, 0.26)], "hull", 18, lv=2)
    q.lathe((tx, top + 0.43, tz), Y, [(0.0, 0), (0.03, 0.0), (0.0, 0.04)], "glow_water", 10, lv=1)
    # discharge to the tank
    pipe(pen, [(tx, 0.95, tz + 0.45), (tx, 0.95, 0.85)], 0.09, "aqua", flanges=True)


def radiator(r, b):
    pen = Pen(b)
    x0, x1, z0, z1, y1 = -2.83, -1.97, -2.45, -0.55, 1.45
    cx, cz = (x0 + x1) / 2, (z0 + z1) / 2
    pen.box((cx, (0.24 + y1) / 2, cz), (x1 - x0 - 0.04, y1 - 0.24, z1 - z0 - 0.04), "hull", bevel=0.05, lv=2)
    pen.box((cx, 0.3, cz), (x1 - x0, 0.12, z1 - z0), "graphite", bevel=0.02, lv=1)
    pen.box((cx, y1 - 0.02, cz), (x1 - x0, 0.06, z1 - z0), "safety", bevel=0.02, lv=1)
    for k in range(6):
        pen.box((cx, 0.5 + k * 0.13, z1 - 0.005), (x1 - x0 - 0.2, 0.06, 0.03), "graphite_dark", bevel=0, lv=0)
    # louvres on the outer face (-x): blades turn about z
    pen.box((x0 + 0.012, 0.85, cz), (0.012, 0.9, z1 - z0 - 0.2), "graphite_dark", bevel=0.0, lv=1)
    for s_ in (-1, 1):
        pen.box((x0 - 0.045, 0.85, cz + s_ * 0.82), (0.09, 0.94, 0.05), "graphite", bevel=0.0, lv=1)
    for k in range(4):
        y = 0.52 + k * 0.22
        part = r.moving(f"Kuehlklappe{k}", (x0 - 0.07, y, cz), b, "Turn", Z, 35, "working", "radiator louvre opens while the engine works")
        lq = Pen(part)
        lq.box((x0 - 0.07, y, cz), (0.018, 0.19, 1.54), "hull_shade", bevel=0.0, lv=1)
        lq.tube((x0 - 0.07, y, cz - 0.8), (x0 - 0.07, y, cz + 0.8), 0.012, "chrome", 6, lv=0)
    for k in range(5):
        pen.box((x1 + 0.005, 0.5 + k * 0.2, cz), (0.03, 0.06, z1 - z0 - 0.2), "graphite_dark", bevel=0, lv=0)
    # two fans on top (PumpRig: Kuehlluefter0/1 spin about y)
    for i, fz in enumerate((cz - 0.45, cz + 0.45)):
        pen.ring((cx, y1 + 0.01, fz), Y, 0.36, 0.4, 0, 0.12, "graphite", 32, lv=2)
        for k in range(4):
            a = math.radians(45 + k * 90)
            pen.tube((cx + math.cos(a) * 0.06, y1 + 0.115, fz + math.sin(a) * 0.06), (cx + math.cos(a) * 0.37, y1 + 0.115, fz + math.sin(a) * 0.37),
                     0.012, "graphite", 5, lv=0)
        pen.lathe((cx, y1 + 0.103, fz), Y, [(0.0, 0.0), (0.06, 0.0), (0.06, 0.025), (0.0, 0.025)], "graphite", 10, lv=0)
        fan = r.part(f"Kuehlluefter{i}", pivot=(cx, y1 + 0.045, fz), parent=b)
        Pen(fan).fan((cx, y1 + 0.045, fz), Y, 0.34, 7, "hull_shade", "safety", 0.06, lv=1)
    pen.hose([(x1 - 0.2, 0.6, z1), (x1 - 0.2, 0.6, 0.0), (-2.2, 0.6, HOUSE[2])], 0.045, "hose", 0.2, 8, lv=1)
    pen.hose([(x1 - 0.4, 1.0, z1), (x1 - 0.4, 1.0, 0.0), (-2.5, 1.0, HOUSE[2])], 0.04, "hose", 0.2, 8, lv=0)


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
    r.collider("Auslass", (2.65, 0.75, 2.55), (0.6, 1.0, 0.6))
    r.collider("Pult", (0.95, 1.05, 2.48), (0.85, 1.6, 0.66))
    r.collider("Ventile", (-1.3, 0.62, 2.6), (2.3, 0.75, 0.5))
    r.collider("Turbine", (2.4, 1.0, -1.15), (1.2, 1.7, 2.1))
    r.collider("Leitung", (1.2, 0.45, 0.2), (2.6, 0.5, 0.4))
    r.collider("Kuehler", (-2.4, 0.95, -1.05), (1.1, 1.5, 2.9))
    r.collider("Lampe", (2.72, 1.9, 0.55), (0.3, 3.3, 0.3))


def build(r):
    b = r.part("Rumpf")
    plinth(r, b)
    tower(r, b)
    jib(r, b)
    house(r, b)
    engine(r, b)
    tank(r, b)
    valves(r, b)
    turbine(r, b)
    radiator(r, b)
    colliders(r)
