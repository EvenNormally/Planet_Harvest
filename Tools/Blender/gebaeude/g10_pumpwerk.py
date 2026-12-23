"""g10 Pumpwerk (Building_PumpHub): the central pump house of the water network, 4 x 4 m, 3.6 m tall.

Unity space, metres, +z = operating side, origin = footprint centre at the foot.

Concept
    An open machine hall. Four box columns carry a steel roof with a glazed lantern, and under it the machine that gives every pump
    of the water network its pressure works in plain sight: a four throw crankshaft with an orange flywheel (1.4 m) on the left edge,
    connecting rods that ride on the crank pins, crossheads, four blue pump cylinders on a deck, a flyball governor at the right
    end. The hub multiplies the rate of all pumps and runs as hard as the busiest of them (PumpRules), so everything that turns
    here follows that effort.
    Way of the water, readable from outside: distribution main along the front from edge to edge -> riser -> suction rail ->
    cylinders -> delivery main -> air vessel under the roof -> turbine with its scroll in the rear right corner -> outlet at the
    back. Two booster pumps feed the vessel from below.

Silhouette
    stepped factory roof (columns, fascia, lantern with two cooling fans, beacons, aerial, railing), flywheel standing out on the
    left, turbine dome and ladder on the right.

Materials
    bare and dark steel for frame and machine; orange for flywheel, crossheads, collars and valve wheels; blue only for water
    carrying parts; cyan = operating light, warm white = light of the hall.

Animations (all rest without rotation)
    PumpRig.cs, code (effort and crank angle of the hub):
        Schwungrad0 (+ whole crankshaft), Kolben0..3, Pleuel0..3 (children of Kolben), Regler with Reglerarm0/1 (balls swing out with
        speed), Turbine0 (NEW), Kuehlluefter0/1 (NEW, roof lantern), Warnleuchte (NEW), Ventilrad0 (main valve), Zeiger0..2
    BuildingRig signals, movement table:
        working   Manometer0/1, Rueckschlag0/1 (levers of the check valves), Laufrad0/1 (impellers), Generatorluefter, Riemenscheibe,
                  Rundumleuchte, Schieber0/1, Durchfluss0/1 (flow windows), Schalthebel0/1
        power     Kuehlklappe0..7 (radiator shutters), Ventilator0, Radarschirm (sweep of the pressure screen)
        swing     Antenne, Antennenschuessel
        door      Pultklappe (NEW: cover of the console screen)
"""
import math

from mathutils import Matrix, Vector

import g10_formen as F
import g10_maschine as M
from g10_formen import X, Y, Z, coded, cut_rect, move

NAME = "Building_PumpHub"
DESCRIPTION = ("Pumpwerk 4 x 4 m: offene Maschinenhalle mit Schwungrad, Kurbeltrieb und vier Pumpenzylindern unter einem Dach mit Laterne, "
               "Druckkessel, Zusatzpumpen, Turbine, Verteilerleitung, Kuehler, Messtafel und Bedienpult. +z = Bedienseite, Pivot = Boden.")
SIZE = 4.0
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.6
LEVELS = 2
NO_PORT = True
PARTS = ("Schwungrad0", "Kolben0", "Kolben1", "Kolben2", "Kolben3", "Pleuel0", "Pleuel1", "Pleuel2", "Pleuel3", "Regler",
         "Reglerarm0", "Reglerarm1", "Ventilrad0", "Zeiger0", "Zeiger1", "Zeiger2", "Turbine0", "Kuehlluefter0", "Kuehlluefter1", "Warnleuchte")
RIG = M.RIG
BUDGET = (56000, 19600, 4480)
AO_REACH = 0.3

MAIN = (0.62, 1.08, 0.1)                    # y, z, radius of the distribution main (along x)
RISER_X = 1.04
VALVE = (1.42, 0.62, 1.6)                   # centre of the main valve wheel
VESSEL = (2.34, -1.32, 0.36, -1.15, 1.0)    # y, z, radius, x from, x to
BOOST = (-0.55, 0.35)                       # x of the two boosters
BOOST_Y = 0.72
TURBINE = (1.35, 1.0, -1.33)
BOARD = (-0.52, 1.02, 0.44, 1.2)            # x and y range of the gauge board, front face z = 1.55
DIALS = ((-0.26, 0.94), (0.25, 0.94), (0.76, 0.94))
COOLER = (1.34, 1.86, 0.06, 0.86)           # x0, x1, z0, z1 of the radiator
ROOF = 2.975                                # top of the roof deck
COLUMNS = ((-1.8, 1.55), (1.8, 1.55), (-1.8, -1.8), (1.8, -1.8))

CLEAR = (
    ("place in front of the desk", (-1.78, 0.3, 1.86), (-0.7, 2.2, 2.2), ()),
    ("governor sweep", (1.0, 2.2, -0.55), (1.72, 2.6, 0.04), ("Regler", "Reglerarm0", "Reglerarm1")),
)
UNCOVERED_OK = ()

VIEWS = (
    ("vorne", (-4.6, 2.9, 7.4), (0.0, 1.6, 0.0), 34, (0.75, 0, 2.5, 200)),
    ("hinten", (5.2, 3.4, -6.8), (0.0, 1.6, -0.2), 34, (2.6, 0, -2.3, 30)),
    ("links", (-7.6, 2.2, -0.9), (0.0, 1.6, -0.1), 32, (-2.7, 0, 0.9, 270)),
    ("rechts", (7.4, 2.5, 1.9), (0.0, 1.6, -0.1), 32, (2.65, 0, 0.6, 90)),
    ("oben", (2.4, 9.6, 5.4), (0.0, 1.2, 0.0), 32, None),
    ("front", (0.1, 1.75, 5.4), (0.0, 1.55, 0.0), 44, None),
    ("triebwerk", (-2.2, 1.9, 2.4), (-0.4, 1.3, -0.3), 50, None),
    ("pult", (-1.0, 1.75, 3.1), (-0.9, 1.0, 1.4), 40, None),
    ("rueck", (0.3, 1.7, -4.6), (0.1, 1.3, -1.0), 46, None),
)
WORK_VIEWS = tuple(v for v in VIEWS if v[0] in ("vorne", "hinten", "triebwerk", "pult", "links"))
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.6, "fill": 0.0}
WORK_SECONDS = 0.7


# ------------------------------------------------------------------ rear: vessel, boosters, turbine
def outlet(p, c, axis, rad, colour="aqua"):
    """End of a pipe at the edge of the plinth: flange pair, orange coupling ring, dark mouth."""
    c, a = Vector(c), Vector(axis)
    p.solid(c, a, [(rad * 1.55, -0.06), (rad * 1.55, 0.004), (rad * 1.3, 0.004), (rad * 1.3, 0.03)],
            "graphite", 18, lv=1)
    p.shell(c, a, [(rad * 1.2, 0.0), (rad * 1.42, 0.012), (rad * 1.42, 0.034), (rad * 1.0, 0.038), (rad * 0.86, 0.012)], "safety", 18, lv=1)
    p.solid(c, a, [(rad * 0.95, 0.02), (rad * 0.95, 0.032)], "graphite_dark", 14)
    p.screws(c - a * 0.06, -a, rad * 1.3, 6, 0.011)


def vessel(r, b):
    y, z, R, x0, x1 = VESSEL
    p = F.pen(b)
    L = x1 - x0
    p.solid((x0, y, z), X, [(0, 0), (R * 0.45, 0.025), (R * 0.8, 0.09), (R, 0.2), (R, L - 0.2), (R * 0.8, L - 0.09), (R * 0.45, L - 0.025), (0, L)], "steel_light", 28, lv=2)
    for x in (x0 + 0.21, (x0 + x1) / 2, x1 - 0.21):
        p.hoop((x, y, z), X, R - 0.02, R + 0.014, -0.03, 0.03, "aqua", 28, lv=1, e=0.006)
    for x in (-1.02, 0.84):                                     # two trestles with saddles
        for e in (-1, 1):
            p.girder((x, 0.236, z + e * 0.3), (x, 1.98, z + e * 0.3), 0.09, 0.07, "steel_deep", up=X, lv=2)
            p.box((x, 0.25, z + e * 0.3), (0.13, 0.036, 0.15), "graphite")
        p.strut((x, 0.5, z - 0.3), (x, 1.5, z + 0.3), 0.024, 0.05, "graphite", up=X, lv=1)
        F.side(b, x).plate([(z - 0.36, 1.93), (z + 0.36, 1.93)] + F.arc(R - 0.012, -26, -154, 8, (z, y)), -0.036, 0.036, "graphite", lv=2)
    for x in (-0.4, 0.55):                                      # links from the delivery main of the cylinders
        p.pipe([(x, M.DELIVERY[0], M.DELIVERY[1] - 0.02), (x, M.DELIVERY[0], z + R - 0.06)], 0.05, "aqua_dark", lv=1)
        p.flange((x, M.DELIVERY[0], -0.83), Z, 0.05, "graphite", 0.02, 6, lv=0)
    # manhole, safety valve and pressure gauge on the back
    k = F.back(b, z - R)
    k.solid((0.1, y, 0), Z, [(0.13, -0.05), (0.13, 0.012), (0.155, 0.014), (0.155, 0.034), (0.1, 0.046)], "graphite", 20, lv=1)
    k.screws((0.1, y, 0.034), Z, 0.135, 8, 0.013)
    k.hose([(0.05, y - 0.03, 0.036), (0.05, y - 0.03, 0.075), (0.05, y + 0.03, 0.075), (0.05, y + 0.03, 0.036)], 0.009, "safety", 0.02, 5)
    c = (-0.72, y + 0.05, z - R - 0.08)
    p.rod((c[0], c[1], z - R + 0.03), (c[0], c[1], c[2] + 0.03), 0.02, "brass", 8, lv=1)
    F.dial(b, c, 0.085, (0, 0, -1))
    n = move(r, "Manometer0", c, b, "Turn", Z, 170, "working", "pressure gauge of the air vessel rises while the hub works", 1.2)
    F.needle(n, c, 0.085, (0, 0, -1), 210)


def boosters(r, b):
    """Two centrifugal pumps: scroll with a guarded eye (impeller Laufrad{i}), motor behind it, riser with check valve to the vessel."""
    p = F.pen(b)
    y = BOOST_Y
    zf = -1.64                                                  # front face of the scrolls (seen from the back)
    for i, vx in enumerate(BOOST):
        k = F.back(b, zf)
        u0 = -vx
        spiral = [(u0 + (0.27 + 0.075 * a / 330) * math.cos(math.radians(-a + 160)), y + (0.27 + 0.075 * a / 330) * math.sin(math.radians(-a + 160)))
                  for a in range(0, 331, (15, 30, 55)[r.lod])]
        k.plate(spiral[::-1], -0.2, 0.0, "aqua", 0.02, lv=2)
        k.shell((u0, y, 0), Z, [(0.172, -0.03), (0.236, -0.03), (0.236, 0.02), (0.225, 0.075), (0.172, 0.075)], "graphite", 28, lv=1)
        k.shell((u0, y, 0), Z, [(0.166, 0.05), (0.206, 0.05), (0.206, 0.092), (0.182, 0.098), (0.166, 0.088)], "safety", 28, lv=1)
        k.solid((u0, y, 0), Z, [(0.18, -0.006), (0.18, 0.008)], "graphite_dark", 24)
        k.screws((u0, y, 0.0), Z, 0.2485, 8, 0.009)
        for q in (-1, 1):
            k.rod((u0 - 0.18, y + q * 0.06, 0.07 + q * 0.003), (u0 + 0.18, y + q * 0.06, 0.07 + q * 0.003), 0.006, "chrome", 5)
        w = move(r, f"Laufrad{i}", (vx, y, zf - 0.02), b, "Spin", Z, 540 if i == 0 else -540, "working", "impeller of the booster pump behind its guard")
        h = F.back(w, zf)
        c = (u0, y, 0)
        h.solid(c, Z, [(0.155, 0.013), (0.155, 0.022), (0.06, 0.022), (0.046, 0.054), (0.02, 0.062)], "steel_mid", 24, lv=1)
        for a in range(6):
            g = h.sub(Matrix.Translation(c) @ Matrix.Rotation(math.pi / 3 * a, 4, 'Z'))
            out = [(0.04 + 0.104 * t / 5, 0.0) for t in range(6)]
            arc = [(q[0] * math.cos(0.9 * t / 5 * (1 if i else -1)), q[0] * math.sin(0.9 * t / 5 * (1 if i else -1))) for t, q in enumerate(out)]
            arm = [((q[0]) * math.cos(0.9 * t / 5 * (1 if i else -1) + 0.012 / q[0]), q[0] * math.sin(0.9 * t / 5 * (1 if i else -1) + 0.012 / q[0])) for t, q in enumerate(out)]
            poly = arc + arm[::-1]
            g.plate(poly if i else poly, 0.016, 0.046, "safety")
        # suction box with the inlet from the back edge
        p.box((vx, 0.355, zf + 0.1), (0.5, 0.25, 0.26), "steel_deep", bevel=0.015, lv=2)
        p.pipe([(vx - 0.13, 0.37, zf + 0.02), (vx - 0.13, 0.37, -1.86)], 0.06, "aqua_dark", lv=1)
        outlet(p, (vx - 0.13, 0.37, -1.895), (0, 0, -1), 0.06)
        # motor: finned drum on feet
        p.solid((vx, y, zf + 0.18), Z, [(0.17, 0), (0.17, 0.42), (0.13, 0.47), (0.13, 0.52)], "steel_mid", 22, lv=1)
        for t in range(5):
            p.shell((vx, y, zf + 0.26 + t * 0.06), Z, [(0.16, -0.006), (0.192, -0.005), (0.192, 0.005), (0.16, 0.006)], "steel_deep", 22)
        p.box((vx, 0.427, zf + 0.44), (0.24, 0.386, 0.2), "graphite", lv=1)
        p.box((vx, y + 0.18, zf + 0.42), (0.13, 0.09, 0.16), "graphite", lv=0)
        # riser and check valve, its lever with counterweight outside
        x = vx + 0.17
        p.pipe([(x, y + 0.16, zf + 0.1), (x, 2.06, zf + 0.1)], 0.062, "aqua", lv=1)
        zr = zf + 0.1
        p.flange((x, 1.14, zr), Y, 0.062, "graphite", 0.022, 6, lv=0)
        p.flange((x, 1.86, zr), Y, 0.062, "graphite", 0.022, 6, lv=0)
        p.solid((x, 1.38, zr), Y, [(0.075, 0), (0.105, 0.04), (0.112, 0.12), (0.105, 0.2), (0.075, 0.24)], "safety_dark", 18, lv=1)
        p.rod((x, 1.5, zr), (x + 0.15, 1.5, zr), 0.034, "graphite", 10)
        v = move(r, f"Rueckschlag{i}", (x + 0.172, 1.5, zr), b, "Turn", X, 32, "working", "lever of the check valve lifts while water flows", 3)
        q = F.pen(v)
        q.solid((x + 0.172, 1.5, zr), X, [(0.03, -0.014), (0.03, 0.014)], "steel_light", 12, lv=1)
        q.rod((x + 0.144, 1.5, zr), (x + 0.17, 1.5, zr), 0.014, "chrome", 8)
        q.box((x + 0.172, 1.5, zr - 0.12), (0.014, 0.026, 0.22), "steel_light", lv=1)
        q.solid((x + 0.172, 1.5, zr - 0.2), X, [(0.045, -0.026), (0.045, 0.026)], "safety", 14, lv=1)


def turbine(r, b):
    tx, ty, tz = TURBINE
    p = F.pen(b)
    # scroll with the outlet to the back edge
    p.torus((tx, 0.5, tz), Y, 0.3, 0.125, "aqua", 32, 10, lv=2)
    p.solid((tx, 0.234, tz), Y, [(0.3, 0), (0.3, 0.04), (0.2, 0.06), (0.2, 0.36)], "graphite", 24, lv=2)
    for k in range(4):
        x, z = F.d2(45 + 90 * k)
        p.box((tx + x * 0.36, 0.3, tz + z * 0.36), (0.07, 0.14, 0.07), "steel_deep", rot=(0, 45, 0), lv=1)
    p.pipe([(tx, 0.5, tz - 0.3), (tx, 0.5, -1.86)], 0.1, "aqua", lv=1)
    outlet(p, (tx, 0.5, -1.895), (0, 0, -1), 0.1)
    # cage: two rings and six posts, the runner turns free inside
    p.solid((tx, 0.585, tz), Y, [(0.33, 0), (0.345, 0.012), (0.345, 0.06), (0.31, 0.075)], "graphite", 28, lv=2)
    p.solid((tx, 1.33, tz), Y, [(0.31, 0), (0.345, 0.014), (0.345, 0.062), (0.33, 0.08)], "safety", 28, lv=2)
    for k in range(6):
        x, z = F.d2(30 + 60 * k)
        p.rod((tx + x * 0.315, 0.64, tz + z * 0.315), (tx + x * 0.315, 1.345, tz + z * 0.315), 0.018, "steel_light", 8, lv=1 if k % 2 else 2)
    p.solid((tx, 0.655, tz), Y, [(0.08, 0), (0.08, 0.05), (0.05, 0.07)], "graphite", 14)
    p.solid((tx, 1.338, tz), (0, -1, 0), [(0.08, 0), (0.08, 0.05), (0.05, 0.07)], "graphite", 14)
    p.shell((tx, 1.2, tz), Y, [(0.325, 0), (0.342, 0), (0.342, 0.03), (0.325, 0.03)], "glow_cyan", 28)
    t = coded(r, "Turbine0", TURBINE, b)
    q = F.pen(t)
    q.rod((tx, 0.7, tz), (tx, 1.295, tz), 0.032, "chrome", 12, lv=1)
    q.solid((tx, 0.76, tz), Y, [(0.27, 0), (0.27, 0.02), (0.12, 0.05), (0.08, 0.2), (0.08, 0.32), (0.12, 0.42), (0.12, 0.45)], "steel_mid", 28, lv=1)
    n = (10, 10, 6)[r.lod]
    for k in range(n):
        g = F.radial(t, 360 / n * k, 0.0, (tx, tz))
        secs = []
        for yy, lean, a, e in ((0.77, 0.05, 0.09, 0.265), (0.95, 0.0, 0.074, 0.255), (1.14, -0.045, 0.074, 0.225), (1.2, -0.06, 0.1, 0.2)):
            secs.append([(lean - 0.007, yy, a), (lean + 0.007, yy, a), (lean + 0.007 + 0.02, yy, e), (lean - 0.007 + 0.02, yy, e)])
        g.loft(secs, "safety" if k % 2 else "steel_light", lv=1)
    # generator dome with ribs, terminal box, inlet from the vessel
    p.solid((tx, 1.4, tz), Y, [(0.27, 0), (0.27, 0.05), (0.24, 0.08), (0.24, 0.3), (0.2, 0.38), (0.12, 0.42), (0.12, 0.47)], "steel_mid", 28, lv=2)
    for k in range(12 if r.lod == 0 else 0):
        F.radial(b, 30 * k + 15, 0.232, (tx, tz)).box((0, 1.6, 0.012), (0.016, 0.2, 0.04), "steel_deep")
    p.shell((tx, 1.445, tz), Y, [(0.26, -0.016), (0.284, -0.016), (0.284, 0.016), (0.26, 0.016)], "safety", 28)
    y, z, R, x0, x1 = VESSEL
    p.pipe([(x1 - 0.06, y, z), (tx, y, z), (tx, 1.84, z)], 0.075, "aqua", 0.14, lv=1)
    p.flange((x1 + 0.07, y, z), X, 0.075, "graphite", 0.022, 8, lv=0)
    p.flange((tx, 2.02, z), Y, 0.075, "graphite", 0.022, 8, lv=0)


# ------------------------------------------------------------------ front: main, valves, board, console
def manifold(r, b):
    y, z, R = MAIN
    p = F.pen(b)
    p.pipe([(-1.86, y, z), (1.86, y, z)], R, "aqua", lv=2)
    for s in (-1, 1):
        outlet(p, (s * 1.895, y, z), (s, 0, 0), R)
    for x in (-1.45, -0.72, 0.14, 0.9):
        F.side(b, x).plate([(z - 0.13, 0.234), (z + 0.13, 0.234), (z + 0.1, y - 0.01), (z - 0.1, y - 0.01)], -0.03, 0.03, "graphite", lv=2)
        p.hoop((x, y, z), X, R - 0.01, R + 0.014, -0.026, 0.026, "steel_deep", 18, lv=0)
    # gate valves with horizontal wheels
    for i, x in enumerate((-0.3, 0.5)):
        c = F.valve(b, (x, y, z), X, Y, R, 0.66)
        v = move(r, f"Schieber{i}", c, b, "Turn", Y, 300 if i == 0 else -300, "working", "gate valve opens while the hub works", 1.5)
        F.wheel(v, c, Y, 0.13)
    # riser to the suction rail, gauge on it
    sy, sz, sr = M.SUCTION
    p.pipe([(RISER_X, y, z), (RISER_X, sy, z), (RISER_X, sy, sz)], 0.062, "aqua", 0.16, lv=2)
    p.solid((RISER_X, y + 0.06, z), Y, [(0.1, 0), (0.1, 0.05), (0.075, 0.08)], "graphite", 16)
    p.flange((RISER_X, 1.12, z), Y, 0.062, "graphite", 0.022, 6, lv=0)
    p.flange((RISER_X, sy, 0.62), Z, 0.062, "graphite", 0.022, 6, lv=0)
    p.solid((RISER_X, sy, sz), Z, [(0.075, -0.075), (0.082, -0.05), (0.082, 0.06), (0.075, 0.08)], "aqua_dark", 16)
    c = (RISER_X, 1.5, z + 0.14)
    p.rod((RISER_X, 1.5, z + 0.05), (RISER_X, 1.5, z + 0.11), 0.018, "brass", 8, lv=1)
    F.dial(b, c, 0.08)
    n = move(r, "Manometer1", c, b, "Turn", Z, -150, "working", "pressure gauge of the riser", 1.5)
    F.needle(n, c, 0.08, Z, 210)
    # main valve, its wheel faces the operator
    vx, vy, vz = VALVE
    c = F.valve(b, (vx, vy, z), X, Z, R, vz - z)
    w = coded(r, "Ventilrad0", c, b)
    F.wheel(w, c, Z, 0.19, spokes=5)
    F.side(b, vx).plate([(1.38, 0.234), (1.5, 0.234), (1.46, vy + 0.03), (1.42, vy + 0.03)], -0.02, 0.02, "graphite", lv=1)
    p.shell((vx, vy, 1.44), Z, [(0.04, -0.03), (0.062, -0.03), (0.062, 0.03), (0.04, 0.03)], "safety", 14)


def board(r, b):
    """Gauge board: three dials (Zeiger0 pressure, 1 fill, 2 speed) and two flow windows below them."""
    x0, x1, y0, y1 = BOARD
    p = F.pen(b)
    f = F.front(b, 1.55)
    f.plate(cut_rect(x0, x1, y0, y1, 0.07), -0.09, 0.0, "steel_deep", 0.012, lv=2)
    f.frame((x0 + 0.03, x1 - 0.03), (y0 + 0.03, y1 - 0.03), (-0.006, 0.012), 0.016, "safety")
    p.box(((x0 + x1) / 2, y1 + 0.016, 1.53), (x1 - x0 - 0.1, 0.05, 0.16), "graphite", bevel=0.01, lv=1)
    p.box(((x0 + x1) / 2, y1 - 0.012, 1.595), (x1 - x0 - 0.2, 0.018, 0.02), "glow_warm")
    for x in (x0 + 0.14, x1 - 0.14):
        p.box((x, 0.36, 1.5), (0.09, 0.26, 0.07), "graphite", lv=2)
        p.box((x, 0.252, 1.5), (0.17, 0.04, 0.17), "graphite", lv=0)
        for e in (-1, 1):
            p.screw((x + 0.06, 0.272, 1.5 + e * 0.06), Y, 0.013)
    # stiffening back with cable trunk
    k = F.back(b, 1.46)
    k.span((-x1 + 0.12, -x0 - 0.12), (0.8, 0.92), (-0.01, 0.05), "graphite", lv=1)
    for i, (x, y) in enumerate(DIALS):
        c = (x, y, 1.6)
        F.dial(b, c, 0.165, Z, "steel_light", 7 if i != 1 else 9, face_lv=2)
        n = coded(r, f"Zeiger{i}", c, b)
        F.needle(n, c, 0.165)
        f.span((x - 0.07, x + 0.07), (y - 0.262, y - 0.226), (-0.006, 0.012), "graphite_dark")
        f.span((x - 0.06, x + 0.06), (y - 0.255, y - 0.233), (0.004, 0.018), ("aqua", "glow_cyan", "safety")[i])
    for i, x in enumerate((0.0, 0.5)):
        c = Vector((x, 0.59, 1.55))
        f.shell((x, 0.59, 0), Z, [(0.062, -0.01), (0.092, -0.01), (0.092, 0.03), (0.082, 0.042), (0.062, 0.042)], "steel_light", 22, lv=1)
        f.solid((x, 0.59, 0), Z, [(0.07, -0.006), (0.07, 0.006)], "aqua_dark", 18)
        w = move(r, f"Durchfluss{i}", (x, 0.59, 1.572), b, "Spin", Z, (260, 340)[i], "working", "paddle wheel in the flow window")
        g = F.on(w, (x, 0.59, 1.572), Z)
        g.solid((0, 0, 0), Z, [(0.014, -0.012), (0.014, 0.016)], "graphite", 10)
        for a in range(6):
            g.sub(Matrix.Rotation(math.pi / 3 * a, 4, 'Z')).box((0.03, 0, 0), (0.05, 0.007, 0.018), "hazard" if a % 2 else "safety")
        p.hose([(x + 0.1, 0.535, 1.47), (x + 0.1, 0.535, 1.3), (x + 0.1, MAIN[0] - 0.06, 1.16)], 0.014, "brass", 0.05, 6)


def desk(r, b):
    cx, z1 = -1.2, 1.7
    panel = F.console(r, b, cx, z1, 0.94, "safety", (-1.2, 1.05, 1.68), columns=2)
    F.marks(r, b, (cx, 0.62), 2, z1)
    p = F.pen(b)
    # round screen on a post, the sweep turns on it
    p.box((cx, 1.2, 1.31), (0.07, 0.32, 0.05), "graphite", lv=2)
    m = F.front(b, 1.36)
    m.solid((cx, 1.5, 0), Z, [(0.13, -0.1), (0.175, -0.07), (0.175, 0.0)], "graphite", 28, lv=2)
    m.shell((cx, 1.5, 0), Z, [(0.148, -0.02), (0.19, -0.02), (0.19, 0.012), (0.175, 0.024), (0.148, 0.024)], "safety", 28, lv=1)
    m.solid((cx, 1.5, 0), Z, [(0.155, -0.008), (0.155, 0.008)], "screen", 24, lv=1)
    for R in (0.055, 0.105):
        m.torus((cx, 1.5, 0.008), Z, R, 0.0035, "petrol", 24, 4, fine=True)
    s = F.front(move(r, "Radarschirm", (cx, 1.5, 1.36), b, "Spin", Z, -90, "power", "sweep of the pressure screen"), 1.36)
    s.plate([(cx, 1.5)] + F.arc(0.138, 62, 90, 4, (cx, 1.5)), 0.013, 0.02, "glow_cyan", lv=1)
    s.solid((cx, 1.5, 0), Z, [(0.012, 0.004), (0.012, 0.026)], "glow_cyan", 8)
    # two levers at the right edge of the panel
    for i, u in enumerate((0.325, 0.4)):
        x, y, z = cx + u, 0.9284, 1.6116
        panel.span((u - 0.02, u + 0.02), (0.065, 0.185), (-0.004, 0.022), "graphite_dark")
        v = F.pen(move(r, f"Schalthebel{i}", (x, y + 0.012, z), b, "Turn", X, (28, -22)[i], "working", "lever of the desk", 6))
        v.solid((x, y + 0.012, z), X, [(0.016, -0.012), (0.016, 0.012)], "steel_light", 10)
        v.rod((x, y + 0.014, z), (x, y + 0.1, z), 0.007, "chrome", 6)
        v.solid((x, y + 0.09, z), Y, [(0.01, 0), (0.019, 0.01), (0.019, 0.026), (0.01, 0.036)], "safety", 10)


def cooler(r, b):
    """Radiator with eight shutters (facing +x) and a fan on top."""
    x0, x1, z0, z1 = COOLER
    p, q = F.pen(b), F.plan(b)
    xm, zm = (x0 + x1) / 2, (z0 + z1) / 2
    ya, yb = 0.3, 1.66
    q.plate(cut_rect(x0, x1, z0, z1, 0.05), 0.234, ya, "graphite", 0.01, lv=2)
    p.box((xm - 0.05, (ya + yb) / 2, zm), (x1 - x0 - 0.14, yb - ya + 0.02, z1 - z0 - 0.06), "graphite_dark", lv=2)
    for x in (x0 + 0.03, x1 - 0.035):
        for z in (z0 + 0.041, z1 - 0.041):
            p.box((x, (ya + yb) / 2, z), (0.06, yb - ya + 0.034, 0.07), "steel_deep", lv=2 if x > xm else 1)
    q.plate(cut_rect(x0 - 0.01, x1 + 0.01, z0 - 0.01, z1 + 0.01, 0.05), yb, yb + 0.07, "steel_deep", 0.012, lv=2)
    for f, s in ((F.front(b, z1 - 0.03), 1), (F.back(b, z0 + 0.03), -1)):
        u = sorted((s * (x0 + 0.09), s * (x1 - 0.094)))
        f.vent(u, (0.94, 1.6), (0.0, 0.034), 9)
        f.flap((u[0] + 0.02, u[1] - 0.02), (0.38, 0.86), 0.0, "steel_mid")
    n = 8
    h = (yb - ya - 0.1) / n
    for z in (z0 + 0.075, z1 - 0.075):
        p.box((x1 - 0.012, (ya + yb) / 2, z), (0.03, yb - ya, 0.024), "safety", lv=1)
    for k in range(n):
        y = ya + 0.05 + h * (k + 0.5)
        c = (x1 - 0.025, y, zm)
        v = F.pen(move(r, f"Kuehlklappe{k}", c, b, "Turn", Z, -55, "power", "shutter of the radiator opens while there is power", 2))
        v.box(c, (0.012, h - 0.016, z1 - z0 - 0.19), "steel_light", lv=2 if k % 2 == 0 or r.lod < 2 else 1)
        v.rod((c[0], y, z0 + 0.076), (c[0], y, z1 - 0.076), 0.009, "iron", 6)
    c = (xm, yb + 0.15, zm)
    fan = move(r, "Ventilator0", c, b, "Spin", Y, -420, "power", "fan of the radiator")
    F.fan(r, b, fan, c, Y, 0.165, 7, 0.16)
    # coolant lines to the bedplate
    for i, (y, z) in enumerate(((1.44, 0.24), (0.42, 0.34))):
        x = 1.24 - i * 0.02
        e = 0.42 - i * 0.07
        p.pipe([(x0 + 0.04, y, z), (x, y, z), (x, e, z), (x, e, -0.02 + i * 0.0), (1.08, e, -0.02)] if i == 0 else
               [(x0 + 0.04, y, z), (x - 0.06, y, z), (x - 0.06, e, z), (x - 0.06, e, 0.1), (1.08, e, 0.1)], 0.026, ("red", "aqua")[i], 0.06, 8, lv=0)
        p.flange((x0 - 0.02, y, z), X, 0.026, "graphite", 0.012, 0, lv=0, wide=1.8)


# ------------------------------------------------------------------ hall
def hall(r, b):
    p, q = F.pen(b), F.plan(b)
    for x, z in COLUMNS:
        F.column(b, x, z, 0.24, 2.8, 0.17, 0.14, 0.56, "steel_mid", lights=((0, 1),) if z > 0 else ((0, -1),))
        sx, sz = -1 if x > 0 else 1, -1 if z > 0 else 1
        for dx, dz in ((sx, 0), (0, sz)):                       # knee braces
            p.strut((x + dx * 0.05, 2.3, z + dz * 0.05), (x + dx * 0.46, 2.8, z + dz * 0.46), 0.05, 0.07, "graphite", lv=1)
    # roof: ring beam, orange cap, deck with a square opening under the lantern
    q.band(cut_rect(-1.92, 1.92, -1.92, 1.7, 0.24), cut_rect(-1.7, 1.7, -1.7, 1.48, 0.14), 2.78, 2.94, "steel_mid", 0.0, lv=2)
    q.band(cut_rect(-1.94, 1.94, -1.94, 1.72, 0.25), cut_rect(-1.86, 1.86, -1.86, 1.64, 0.22), 2.9, 3.0, "safety", 0.0, lv=2)
    q.band(cut_rect(-1.88, 1.88, -1.88, 1.66, 0.23), cut_rect(-1.2, 1.2, -0.8, 0.4, 0.02), 2.9, ROOF, "graphite", 0.0, lv=2)
    for x in (-1.27, -0.45, 0.45, 1.27):
        p.girder((x, 2.845, -1.75), (x, 2.845, 1.53), 0.1, 0.09, "steel_deep", up=Y, lv=1)
    for k, z in enumerate((-1.62, -1.32, -1.02, 0.62, 0.92, 1.22)):
        for s in (-1, 1) if k != 1 else ():                     # switch cabinet and aerial stand there
            p.box((s * 0.85, ROOF + 0.006, z), (1.2, 0.03, 0.05), "steel_mid", lv=0)
    # ring beam: splice plates, junction boxes and a conduit
    for f, w, us in ((F.front(b, 1.7), 0, (-1.35, 1.35)), (F.back(b, -1.92), 1, (-1.3, -0.45, 0.45, 1.3)), (F.side(b, 1.92), 2, (0.2, 1.05)), (F.side(b, -1.92, -1), 3, (-1.2, -0.35, 0.5, 1.1))):
        for u in us:
            f.span((u - 0.11, u + 0.11), (2.795, 2.888), (-0.006, 0.014), "steel_deep", lv=1)
            for d in (-0.08, 0.08):
                f.screw((u + d, 2.842, 0.014), Z, 0.013)
        for a, e in zip(us, us[1:]):
            if w and e - a > 0.7:
                f.light((a + 0.24, e - 0.24), (2.826, 2.852), 0.0, "glow_cyan" if w != 3 else "glow_warm", rim=0.012)
    # lantern
    lx, z0, z1, y0, y1 = 1.24, -0.84, 0.44, 2.96, 3.27
    for f, u in ((F.front(b, z1), (-lx - 0.012, lx + 0.012)), (F.back(b, z0), (-lx - 0.012, lx + 0.012)), (F.side(b, lx), (z0 + 0.05, z1 - 0.05)), (F.side(b, -lx, -1), (z0 + 0.05, z1 - 0.05))):
        long = u[1] - u[0] > 2
        f.span(u, (y0, y1) if long else (y0 + 0.006, y1 - 0.004), (-0.06, 0.0), "steel_mid", lv=2)
        n = 4 if long else 2
        w = (u[1] - u[0] - 0.16) / n
        for k in range(n):
            a = u[0] + 0.08 + w * k
            f.frame((a + 0.03, a + w - 0.03), (3.04, 3.21), (-0.008, 0.024), 0.024, "graphite")
            f.span((a + 0.045, a + w - 0.045), (3.055, 3.195), (-0.004, 0.008), "glow_warm" if long else "glow_cyan", lv=1)
            f.span((a + w / 2 - 0.01, a + w / 2 + 0.01), (3.06, 3.19), (0.002, 0.018), "graphite")
    q.plate(cut_rect(-lx - 0.05, lx + 0.05, z0 - 0.05, z1 + 0.05, 0.1), y1 - 0.01, y1 + 0.05, "steel_deep", 0.012, lv=2)
    q.plate(cut_rect(-lx - 0.03, lx + 0.03, z0 - 0.03, z1 + 0.03, 0.09), y1 + 0.044, y1 + 0.056, "graphite", lv=0)
    for i, x in enumerate((-0.62, 0.62)):
        c = (x, y1 + 0.118, -0.2)
        F.fan(r, b, coded(r, f"Kuehlluefter{i}", c, b), c, Y, 0.27, 7, 0.14)
    # sign with a drop of water over the front
    f = F.front(b, 1.72)
    f.plate(cut_rect(-0.62, 0.62, 2.74, 3.12, 0.06), -0.014, 0.05, "graphite", 0.01, lv=2)
    f.frame((-0.58, 0.58), (2.78, 3.08), (0.042, 0.062), 0.014, "safety")
    f.plate([(0, 3.05), (-0.055, 2.94)] + F.arc(0.075, 190, 350, 8, (0, 2.895)) + [(0.055, 2.94)], 0.044, 0.066, "glow_cyan", lv=2)
    for s in (-1, 1):
        for k in range(3):
            w = []
            for t in range(9):
                w.append((s * (0.16 + 0.35 * t / 8), 2.85 + k * 0.07 + 0.012 * math.sin(math.pi * t / 2)))
            poly = [(u, v - 0.011) for u, v in w] + [(u, v + 0.011) for u, v in w[::-1]]
            f.plate(poly if s > 0 else poly[::-1], 0.044, 0.062, "aqua" if k % 2 else "steel_light")
    # lights under the ring beam
    for x in (-1.0, 0.0, 1.0):
        p.box((x, 2.772, 1.59), (0.5, 0.03, 0.07), "graphite_dark")
        p.box((x, 2.757, 1.59), (0.44, 0.018, 0.04), "glow_warm")
        p.box((x, 2.772, -1.81), (0.5, 0.03, 0.07), "graphite_dark")
        p.box((x, 2.757, -1.81), (0.44, 0.018, 0.04), "glow_warm")


def rail(p, pts, y0, h):
    """Low roof railing: posts, hand rail, middle rail."""
    for k, (x, z) in enumerate(pts):
        p.rod((x, y0 - 0.008, z), (x, y0 + h, z), 0.013, "safety", 6, lv=1)
    for f, rr, lv in ((1.0, 0.016, 1), (0.5, 0.009, 0)):
        p.pipe([(x, y0 + h * f, z) for x, z in pts], rr, "safety", 0.03, 6, lv=lv)


def roof_kit(r, b):
    p = F.pen(b)
    F.lamp(r, b, (1.5, ROOF, 1.28))
    F.beacon(r, b, (-1.5, ROOF, 1.28), "Warnleuchte", code=True)
    F.beacon(r, b, (-1.5, ROOF, -1.5), "Rundumleuchte")
    F.dish(r, b, (1.4, ROOF, -1.4), 0.16, 70, 14, 0.27)
    rail(p, [(-1.0, -1.78), (-0.35, -1.78), (0.35, -1.78), (1.0, -1.78)], ROOF, 0.36)
    rail(p, [(-1.78, -1.0), (-1.78, -0.3), (-1.78, 0.4), (-1.78, 0.9)], ROOF, 0.36)
    rail(p, [(1.78, -0.2), (1.78, 0.35), (1.78, 0.9)], ROOF, 0.36)
    # switch cabinet with cable duct down the rear left column
    p.box((-0.5, ROOF + 0.12, -1.38), (0.6, 0.26, 0.3), "steel_mid", bevel=0.015, lv=1)
    F.back(b, -1.53).vent((0.26, 0.74), (ROOF + 0.04, ROOF + 0.21), (0.0, 0.026), 4)
    p.box((-0.5, ROOF + 0.258, -1.38), (0.66, 0.03, 0.36), "graphite", lv=1)
    p.pipe([(-0.78, ROOF + 0.08, -1.38), (-1.15, ROOF + 0.08, -1.38), (-1.15, ROOF - 0.03, -1.38)], 0.025, "hose", 0.06, 6, lv=0)
    # ladder on the right side, bracketed to plinth, column line and roof edge
    F.ladder(b, 1.985, -0.72, -0.38, 0.1, 3.36)
    for y, x in ((0.13, 1.93), (2.95, 1.92)):
        for z in (-0.72, -0.38):
            p.box(((x + 1.992) / 2, y, z), (1.992 - x, 0.05, 0.05), "graphite", lv=1)
    # guard rail in front of flywheel and belt
    for z in (-1.62, 0.62):
        p.rod((-1.9, 0.232, z), (-1.9, 1.16, z), 0.022, "safety", 8, lv=1)
        p.solid((-1.9, 0.236, z), Y, [(0.045, 0), (0.045, 0.02), (0.03, 0.03)], "graphite", 10)
    for y, rr in ((0.62, 0.013), (1.14, 0.016)):
        p.rod((-1.93, y, -1.66), (-1.93, y, 0.66), rr, "safety", 8, lv=1)
    # cable tray from the generator to the roof on the rear left column
    p.box((-1.62, 1.55, -1.79), (0.07, 2.62, 0.04), "graphite_dark", lv=1)
    for i, d in enumerate((-0.018, 0.0, 0.018)):
        p.pipe([(-1.62 + d, 0.3, -1.758), (-1.62 + d, 2.82, -1.758)], 0.0075, ("safety", "hose", "aqua")[i], 0.02, 5, lv=0)
    for k in range(5):
        p.box((-1.62, 0.5 + k * 0.52, -1.762), (0.08, 0.02, 0.036), "steel_mid")
    for y in (0.62, 2.5):
        p.box((-1.7, y, -1.79), (0.12, 0.05, 0.03), "graphite")


# ------------------------------------------------------------------ assembly
def build(r):
    r.rig, r.rig_key, r.rig_pose = RIG, "pump_rig", rig_pose
    b = r.part("Rumpf")
    F.deck(r, b)
    M.build(r, b)
    vessel(r, b)
    boosters(r, b)
    turbine(r, b)
    manifold(r, b)
    board(r, b)
    desk(r, b)
    cooler(r, b)
    hall(r, b)
    roof_kit(r, b)
    colliders(r)


def colliders(r):
    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Maschine", (-0.36, 1.42, -0.23), (3.08, 2.36, 1.14))
    r.collider("Kessel", (-0.22, 1.47, -1.36), (3.36, 2.46, 0.96))
    r.collider("Turbine", (1.42, 1.32, -1.36), (0.86, 2.16, 0.98))
    r.collider("Regler", (1.36, 1.42, -0.25), (0.36, 2.36, 0.36))
    r.collider("Leitung", (-0.02, 0.5, 1.08), (3.8, 0.52, 0.3))
    r.collider("Schieber", (0.1, 1.0, 1.08), (1.1, 0.7, 0.3))
    r.collider("Gelaender", (-1.91, 0.72, -0.5), (0.08, 0.96, 2.36))
    r.collider("Steigrohr", (1.04, 1.32, 1.08), (0.2, 1.2, 0.2))
    r.collider("Tafel", (0.25, 0.75, 1.53), (1.6, 1.02, 0.24))
    r.collider("Hauptventil", (1.42, 0.6, 1.45), (0.44, 0.72, 0.4))
    r.collider("Pult", (-1.2, 0.97, 1.48), (0.98, 1.46, 0.48))
    r.collider("Kuehler", (1.6, 1.12, 0.46), (0.56, 1.76, 0.84))
    r.collider("Leiter", (1.97, 1.7, -0.55), (0.1, 3.2, 0.42))
    for i, (x, z) in enumerate(COLUMNS):
        r.collider(f"Stuetze{i}", (x, 1.52, z), (0.18, 2.56, 0.18))
    r.collider("Dach", (0, 2.89, -0.11), (3.88, 0.22, 3.66))


# ------------------------------------------------------------------ poses of the parts PumpRig.cs drives
def rig_pose(values, seconds, crank=68.0):
    """Hub at 85 % effort; crank angle in degrees."""
    effort = 0.85 if values.get("working") else 0.0
    turns, slides = M.crank_pose(crank)
    swing = 6 + 40 * effort
    turns.update({"Regler": (Y, 40.0), "Reglerarm0": (Z, -swing), "Reglerarm1": (Z, swing), "Ventilrad0": (Z, 250.0), "Turbine0": (Y, crank * 3.2),
                  "Kuehlluefter0": (Y, -crank * 1.7), "Kuehlluefter1": (Y, -crank * 1.7), "Warnleuchte": (Y, crank * 0.5)})
    for i, v in enumerate((effort * 0.82, 0.0, effort)):
        turns[f"Zeiger{i}"] = (Z, 120 - 240 * v)
    return turns, slides, {}


def _crank(theta):
    turns, slides = M.crank_pose(theta)
    swing = 6 + 40 * (theta % 90) / 90
    turns.update({"Regler": (Y, theta * 0.6), "Reglerarm0": (Z, -swing), "Reglerarm1": (Z, swing)})
    return dict(name=f"Kurbel {theta}", turns=turns, slides=slides)


AUDIT_MOVES = (
    ("Regler", "spin", Y, 0, 360), ("Reglerarm0", "turn", Z, -46, 0), ("Reglerarm1", "turn", Z, 0, 46),
    ("Turbine0", "spin", Y, 0, 360), ("Kuehlluefter0", "spin", Y, 0, 360), ("Kuehlluefter1", "spin", Y, 0, 360),
    ("Warnleuchte", "spin", Y, 0, 360), ("Ventilrad0", "turn", Z, 0, 300),
    ("Zeiger0", "turn", Z, -124, 124), ("Zeiger1", "turn", Z, -124, 124), ("Zeiger2", "turn", Z, -124, 124),
)
AUDIT_GROUPS = (
    {"name": "Kurbeltrieb", "parts": ("Schwungrad0", "Regler", "Reglerarm0", "Reglerarm1") + tuple(f"Kolben{i}" for i in range(4)) + tuple(f"Pleuel{i}" for i in range(4)),
     "poses": tuple(_crank(t) for t in range(15, 361, 15))},
    {"name": "Betrieb", "poses": (dict(signals=WORK, seconds=0.7), dict(signals=dict(WORK, door=0, swing=-1), seconds=0.25))},
)
AUDIT_ALLOW = ()
