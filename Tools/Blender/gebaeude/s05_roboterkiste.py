"""s05 Roboterkiste (RobotBox): the box every placed mining robot fills (ENTSCHEIDUNGEN.md #237); beam chains draw from it.

NEW model (today Machines/MiningRobotFleet.BuildBox draws the box from Unity primitives: Korpus, Band, Deckel, Auslass,
Leuchte, Skala and a gauge root "Fuellstand" with a column, all scaled by RobotBox.Scale). Built at UNIT size in the same
local coordinates as that code, so the game spawns it and scales the root by RobotBox.Scale(class) (1.2 / 1.7 / 2.4):
    origin = foot centre, +z = towards the robot (the box root looks at the robot), edge 1 m, body top at 0.64 m
    Leuchte        lamp, tinted by ShowBox (mint drawn, amber full, violet not drawn, grey idle); white
    anchor Auslass the outlet where the beam leaves = (0.32, RobotBox.OutletHeight 1.1, -0.32), the lamp's centre
    Fuellstand     fill column on the +x side, pivot at its foot: scale y = fill 0..1 (rest pose = full); replaces the
                   code's gauge root (which scales y by fill x 0.5 x k because its column is 1 unit tall)
    collider       the code's BoxCollider (centre y 0.36, 1.04 x 0.72 x 1.04) still fits the body
Motion: see move() calls (signals: power = robot placed, working = robot delivers or a chain draws, fill = hopper fill).

Look: the robots' armour (light grey shell, orange corner bumpers, graphite frame, petrol band), a two-leaf lid that opens
when the robot unloads, latches in front, fan on the -x side, fill window on +x, and a little emitter tower with a spinning
ring and the caged lamp at the back right where the beam leaves.
"""
import math

from mathutils import Matrix, Vector

import s_hilfe as S
from s_hilfe import Pen, X, Y, Z, around, at, move  # noqa: F401
from gebaeude_kit import PLAN


def rounded_rect(w, d, radius, steps):
    """Rectangle w x d (centred) with round corners, counter clockwise."""
    pts = []
    for cx, cz, a0 in ((w / 2 - radius, d / 2 - radius, 0), (-w / 2 + radius, d / 2 - radius, 90),
                       (-w / 2 + radius, -d / 2 + radius, 180), (w / 2 - radius, -d / 2 + radius, 270)):
        for k in range(steps + 1):
            a = math.radians(a0 + 90 * k / steps)
            pts.append((cx + radius * math.cos(a), cz + radius * math.sin(a)))
    return pts

NAME = "RobotBox"
DESCRIPTION = ("Roboterkiste in Einheitsgroesse (Spiel skaliert mit RobotBox.Scale 1,2 / 1,7 / 2,4): Korpus 1 x 0,64 x 1 m, "
               "Deckel mit zwei Klappen, Riegel, Luefter, Fuellstandsfenster, Auslassturm mit Ring und Leuchte bei (0,32 | 1,1 | -0,32).")
DEVICE = True
CATEGORY = "Machines"
SIZE = 1.25
FOOTPRINT = (1.04, 1.04)
HEIGHT = 1.25
LEVELS = 0
PARTS = ("Korpus", "Leuchte", "Fuellstand")
ANCHORS = ("Auslass",)
OUTLET = (0.32, 1.1, -0.32)
PIVOTS = {"Auslass": OUTLET, "Leuchte": OUTLET}
BOUNDS = ((-0.53, 0.0, -0.53), (0.53, 1.26, 0.53))
BUDGET = (8000, 15000)
AO_REACH = 0.1
CLEAR = (("outlet lamp", (0.27, 1.05, -0.37), (0.37, 1.15, -0.27), ("Leuchte",)),)
CODE_NAMES = {"Leuchte": "MiningRobotFleet.BuildBox/ShowBox (unit.BoxLamp tint)", "Fuellstand": "MiningRobotFleet.ShowBox (unit.BoxFill: scale y)",
              "Auslass": "MiningRobotFleet.OutletOf (0.32, OutletHeight, -0.32) x Scale", "Korpus": "body (old primitive name)"}
REPLACES = "no FBX before: MiningRobotFleet.BuildBox primitives (Korpus, Band, Deckel, Auslass, Leuchte, Skala, Fuellstand/Saeule)"

TOP = 0.6                              # lid plane
HINGE = 0.455

VIEWS = (
    ("vorne", (1.75, 1.35, 2.25), (0, 0.5, 0), 40, (-1.25, 0, 0.6, 140)),
    ("seite", (2.9, 0.85, 0.4), (0, 0.55, 0), 34, (0.1, 0, 1.55, 90)),
    ("hinten", (-1.7, 1.45, -2.0), (0.05, 0.55, 0), 40, None),
    ("auslass", (1.05, 1.45, 0.25), (0.25, 0.95, -0.3), 42, None),
)
WORK_VIEWS = (
    ("vorne", (1.75, 1.35, 2.25), (0, 0.5, 0), 40, (-1.25, 0, 0.6, 140)),
    ("seite", (2.9, 0.85, 0.4), (0, 0.55, 0), 34, (0.1, 0, 1.55, 90)),
)
WORK = {"power": 1, "working": 1, "fill": 0.55, "swing": 0.6}
WORK_SECONDS = 0.3


def plan(part, y=0.0):
    return Pen(part, Matrix.Translation((0, y, 0)) @ PLAN)


def body(r):
    p = r.part("Korpus")
    b, top = Pen(p), plan(p)
    # feet, skirt, shell, petrol band, lid rim
    for sx in (-1, 1):
        for sz in (-1, 1):
            b.box((sx * 0.39, 0.025, sz * 0.39), (0.16, 0.05, 0.16), "graphite", bevel=0.012, lv=1)
    top.plate(rounded_rect(0.95, 0.95, 0.08, 3 if r.lod == 0 else 1), 0.045, 0.11, "graphite_dark", 0.01, lv=2)
    top.plate(rounded_rect(0.93, 0.93, 0.09, 4 if r.lod == 0 else 1), 0.1, 0.565, "hull", 0.02, lv=2)
    top.plate(rounded_rect(0.95, 0.95, 0.1, 4 if r.lod == 0 else 1), 0.44, 0.5, "petrol", 0.008, lv=1)
    top.plate(rounded_rect(0.97, 0.97, 0.1, 4 if r.lod == 0 else 1), 0.555, TOP, "graphite", 0.01, lv=2)
    # orange corner bumpers
    for sx in (-1, 1):
        for sz in (-1, 1):
            c = (sx * 0.44, 0, sz * 0.44)
            b.tube((c[0], 0.07, c[2]), (c[0], 0.58, c[2]), 0.058, "safety", 20, lv=1)
            for y in (0.07, 0.58):
                b.lathe((c[0], y, c[2]), Y, [(0, -0.015), (0.062, -0.012), (0.066, 0), (0.062, 0.012), (0, 0.015)], "graphite", 16, lv=0)
            b.ring((c[0], 0.0, c[2]), Y, 0.055, 0.064, 0.3, 0.34, "graphite", 16, lv=0)
    # side panels with screws (front: hazard foot strip, chevron and a small display)
    for side, (o, u, w) in {"front": ((0, 0, 0.465), X, Z), "back": ((0, 0, -0.465), (-1, 0, 0), (0, 0, -1)),
                            "right": ((0.465, 0, 0), (0, 0, -1), X), "left": ((-0.465, 0, 0), Z, (-1, 0, 0))}.items():
        f = b.sub(S.bone_frame(o, u, Y, w))
        f.plate(S.cut_rect(-0.3, 0.3, 0.15, 0.41, 0.04), 0.0, 0.012, "hull_shade", 0.004, lv=1)
        for uu in (-0.27, 0.27):
            for vv in (0.18, 0.38):
                f.screw((uu, vv, 0.012), Z, 0.011)
        if side in ("left", "right"):
            f.hose([(-0.13, 0.5, 0.012), (-0.11, 0.515, 0.045), (0.11, 0.515, 0.045), (0.13, 0.5, 0.012)], 0.015, "graphite", 0.3, 8, lv=0)
            for uu in (-0.13, 0.13):
                f.lathe((uu, 0.5, 0.0), Z, [(0, 0.024), (0.026, 0.024), (0.03, 0.012), (0.03, 0.0)], "safety", 12, lv=0)
        if side == "front":
            f.hazard((0, 0.075, 0.006), (0.62, 0.045, 0.01), 7, lv=0)
            f.plate([(-0.09, 0.34), (0.0, 0.25), (0.09, 0.34), (0.09, 0.39), (0.0, 0.3), (-0.09, 0.39)], 0.012, 0.02, "safety", 0, lv=0)
            f.plate(S.cut_rect(0.13, 0.26, 0.2, 0.28, 0.012), 0.012, 0.024, "window", 0, lv=0)
            f.span((0.145, 0.245), (0.215, 0.265), (0.024, 0.028), "glow_cyan", 0, lv=0)
            for k in range(4):
                f.lathe((0.15 + k * 0.03, 0.18, 0.012), Z, [(0, 0.012), (0.009, 0.009), (0.011, 0.0)], "glow_mint" if k < 3 else "glow_amber", 8, lv=0)
            f.plate(S.cut_rect(-0.27, -0.13, 0.2, 0.26, 0.01), 0.012, 0.018, "petrol", 0, lv=0)
        if side == "back":
            for uu in (-0.15, 0.15):
                f.tube((uu, 0.27, 0.0), (uu, 0.27, 0.035), 0.04, "graphite", 12, lv=0)
                f.ring((uu, 0.27, 0.035), Z, 0.022, 0.045, -0.012, 0.0, "safety", 12, lv=0)
    # interior under the lid: dark opening with a light rim (seen when the leaves are open)
    top.plate(S.cut_rect(-0.42, 0.42, -0.12, 0.42, 0.06), TOP, TOP + 0.004, "graphite_dark", 0, lv=0)
    top.plate(S.cut_rect(-0.43, 0.43, -0.13, 0.43, 0.06), TOP - 0.003, TOP + 0.002, "glow_cyan", 0, lv=0)
    # rear deck that carries the outlet tower and the antenna
    top.plate(S.cut_rect(-0.47, 0.47, -0.47, -0.15, 0.05), TOP, TOP + 0.03, "hull_dark", 0.008, lv=1)
    # hinge barrels along both sides
    for s in (-1, 1):
        for z0, z1 in ((-0.13, 0.0), (0.16, 0.3)):
            b.tube((s * HINGE, TOP + 0.022, z0), (s * HINGE, TOP + 0.022, z1), 0.02, "graphite", 10, lv=0)
    return p


def lid(r, p):
    for i, s in enumerate((-1, 1)):
        hinge = (s * HINGE, TOP + 0.022, 0.15)
        leaf = move(r, f"Deckelklappe{i}", hinge, p, "Turn", Z, -s * 72, "working", "lid leaf opens while the robot unloads into the box")
        q = plan(leaf)
        x0, x1 = sorted((s * (HINGE - 0.005), s * 0.006))
        q.plate(S.cut_rect(x0, x1, -0.135, 0.445, 0.03), TOP + 0.002, TOP + 0.042, "hull", 0.01, lv=2)
        q.plate(S.cut_rect(x0 + 0.06, x1 - 0.06, -0.08, 0.39, 0.02), TOP + 0.042, TOP + 0.05, "petrol", 0, lv=1)
        q.plate(S.cut_rect(min(x0, x1) + (0.0 if s > 0 else 0.4), max(x0, x1) - (0.4 if s > 0 else 0.0), 0.0, 0.3, 0.012), TOP + 0.042, TOP + 0.055,
                "safety", 0, lv=0)
        for k in range(3):
            z = 0.02 + k * 0.13
            q.plate(S.cut_rect(x0 + 0.03, x1 - 0.03, z - 0.012, z + 0.012, 0.008), TOP + 0.05, TOP + 0.062, "hull_shade", 0.004, lv=0)
        q.plate(S.cut_rect(x0 + 0.02, x1 - 0.02, 0.405, 0.43, 0.006), TOP + 0.042, TOP + 0.05, "glow_cyan", 0, lv=0)
        lp = Pen(leaf)
        mid = s * 0.23
        lp.hose([(mid - 0.07, TOP + 0.042, 0.445), (mid - 0.06, TOP + 0.075, 0.47), (mid + 0.06, TOP + 0.075, 0.47), (mid + 0.07, TOP + 0.042, 0.445)],
                0.012, "graphite", 0.3, 8, lv=0)
        for u in (x0 + 0.03, x1 - 0.03):
            for z in (-0.1, 0.4):
                lp.screw((u, TOP + 0.042, z), Y, 0.009)
        Pen(leaf).tube((s * HINGE, TOP + 0.022, 0.0), (s * HINGE, TOP + 0.022, 0.16), 0.019, "safety", 10, lv=0)
        # latch lever in front of each leaf
        piv = (s * 0.22, TOP - 0.035, 0.476)
        latch = move(r, f"Riegel{i}", piv, p, "Turn", Z, s * 80, "working", "latch flips up before the leaf opens")
        lq = Pen(latch)
        lq.tube((piv[0], piv[1], 0.468), (piv[0], piv[1], 0.49), 0.018, "graphite", 10, lv=0)
        lq.box((piv[0] + s * 0.045, piv[1], 0.488), (0.11, 0.026, 0.016), "safety", bevel=0.004, lv=0)


def sides(r, p):
    b = Pen(p)
    # fan on -x
    b.tube((-0.465, 0.3, 0), (-0.495, 0.3, 0), 0.13, "graphite", 24, lv=1)
    b.ring((-0.495, 0.3, 0), (-1, 0, 0), 0.105, 0.135, 0.0, 0.012, "safety", 24, lv=1)
    b.lathe((-0.48, 0.3, 0), (-1, 0, 0), [(0, 0), (0.106, 0), (0.106, 0.004)], "graphite_dark", 20, lv=0)
    for k in range(2):
        b.box((-0.512, 0.3, 0), (0.01, 0.22, 0.012), "iron", rot=(45 + 90 * k, 0, 0), bevel=0, lv=0)
    for rr in (0.05, 0.085):
        b.torus((-0.512, 0.3, 0), X, rr, 0.005, "iron", 24, 4, lv=0)
    fan = move(r, "Luefter", (-0.5, 0.3, 0), p, "Spin", X, 380, "power", "cooling fan runs while the robot is placed")
    Pen(fan).fan((-0.5, 0.3, 0), (-1, 0, 0), 0.095, 5, "hull_shade", "safety", 0.03, lv=0)
    # fill window on +x
    f = b.sub(S.bone_frame((0.465, 0, 0), (0, 0, -1), Y, X))
    f.plate(S.cut_rect(-0.085, 0.085, 0.08, 0.44, 0.025), 0.0, 0.03, "graphite", 0.006, lv=1)
    f.plate(S.cut_rect(-0.055, 0.055, 0.105, 0.415, 0.012), 0.03, 0.034, "window", 0, lv=1)
    for k in range(5):
        v = 0.12 + k * 0.07
        f.span((0.058, 0.078), (v - 0.004, v + 0.004), (0.03, 0.036), "dial" if k < 4 else "safety", 0, lv=0)
    col = move(r, "Fuellstand", (0.5, 0.12, 0), p, "Stretch", Y, 1, "fill",
               "fill column: scale y = box fill 0..1, rest = full; the box code sets it (unit.BoxFill), not PartMotion")
    Pen(col).box((0.502, 0.26, 0), (0.008, 0.28, 0.08), "glow_amber", bevel=0, lv=1)


def outlet(r, p):
    b = Pen(p)
    x, z = OUTLET[0], OUTLET[2]
    b.lathe((x, 0, z), Y, [(0.125, TOP + 0.03), (0.125, TOP + 0.06), (0.105, TOP + 0.12), (0.085, TOP + 0.2), (0.07, TOP + 0.24), (0, TOP + 0.24)], "hull_dark", 32, lv=2)
    b.ring((x, 0, z), Y, 0.1, 0.122, TOP + 0.075, TOP + 0.1, "safety", 24, lv=1)
    b.tube((x, TOP + 0.23, z), (x, 0.95, z), 0.045, "graphite", 14, lv=1)
    b.hose([(x + 0.06, TOP + 0.06, z - 0.08), (x + 0.1, TOP + 0.02, z - 0.13), (x + 0.12, 0.45, -0.468), (x + 0.12, 0.2, -0.468)], 0.016, "hose", 0.15, 8, lv=0)
    b.hose([(x - 0.1, TOP + 0.05, z + 0.1), (x - 0.2, TOP + 0.05, z + 0.12), (x - 0.24, 0.6, z + 0.2)], 0.018, "hose", 0.05, 6, lv=0)
    ring = move(r, "Auslassring", (x, 0.97, z), p, "Spin", Y, 220, "working", "outlet ring spins while a chain draws from the box")
    q = Pen(ring)
    q.ring((x, 0.95, z), Y, 0.06, 0.105, 0.0, 0.035, "graphite_dark", 24, lv=1)
    for i, a, rad, tan in around(3, 0):
        q.box(tuple(Vector((x, 0.968, z)) + Vector(rad) * 0.11), (0.04, 0.02, 0.026), "safety", rot=(0, -math.degrees(a), 0), bevel=0, lv=0)
    q.ring((x, 0.95, z), Y, 0.085, 0.095, 0.035, 0.04, "glow_cyan", 24, lv=0)
    # cage around the lamp, cap with a beacon stub
    b.lathe((x, 0, z), Y, [(0.05, 0.985), (0.075, 0.99), (0.08, 1.0), (0.05, 1.005)], "graphite", 16, lv=1)
    for i, a, rad, tan in around(3, 60):
        b.hose([tuple(Vector((x, 0.99, z)) + Vector(rad) * 0.075), tuple(Vector((x, 1.1, z)) + Vector(rad) * 0.105),
                tuple(Vector((x, 1.2, z)) + Vector(rad) * 0.06)], 0.009, "graphite", 0.05, 6, lv=0)
    b.lathe((x, 0, z), Y, [(0, 1.195), (0.07, 1.195), (0.075, 1.21), (0.05, 1.225), (0, 1.228)], "safety", 16, lv=1)
    lamp = r.part("Leuchte", pivot=OUTLET, parent=p)
    Pen(lamp).ball(OUTLET, 0.078, "lamp", 24, lv=2)
    r.anchor("Auslass", OUTLET, p)
    # antenna on the rear deck, left
    b.tube((-0.38, TOP + 0.03, -0.38), (-0.38, TOP + 0.08, -0.38), 0.025, "safety", 10, lv=0)
    ant = move(r, "Antenne", (-0.38, TOP + 0.08, -0.38), p, "Sway", X, 7, "always", "whip antenna sways a little", rate=0.5)
    a = Pen(ant)
    a.tube((-0.38, TOP + 0.08, -0.38), (-0.38, 1.18, -0.38), 0.006, "iron", 6, r1=0.004, lv=0)
    a.ball((-0.38, 1.19, -0.38), 0.016, "safety", 8, lv=0)


def build(r):
    S.setup(r, __import__(__name__))
    p = body(r)
    lid(r, p)
    sides(r, p)
    outlet(r, p)
