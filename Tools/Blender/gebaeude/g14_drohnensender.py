"""g14 Drohnensender (Building_DroneSender): 6 x 6 m, 4.2 m tall. Courier drones pick material up here.

Concept. A loading tower: solid dark walls between four columns, a round pad on top, and in the front a tall opening in which the
goods float up a rod of light to the pad. Everything points up and out: the arrow board over the desk, the chevrons on the pad,
the riser ducts on the back. Orange is the colour of the sender (the receiver is green and open, its goods sink).

    silhouette   closed tower · beam inlet with hood high on the left (Port_In, 2.2 m) · round pad with four device heads
    front        desk with hologram, fill column, dials, level marks, arrow board, goods lift in its opening
    right        two fans, ladder to the pad      back   three riser ducts, transformer, maintenance flap
    pad          hook well with turning lift lens, docking arms, beam projector, landing lights, compass that shows the target

    movement                                                        signal
    Landeklammer0..3   docking arms rise and hold the drone         LogisticsRig, docked (55 degrees)
    Ladearm            beam projector lowers towards the hook       LogisticsRig, docked (28 degrees)
    Warnleuchte        turns slowly, fast while a drone is docked   LogisticsRig
    Fuellstand, Zeiger0  store level                                LogisticsRig, fill
    Ladehelix          goods rise in the lift                       Work     content changes
    Einlasslinse, Hubstrahllinse   beam lenses turn                 Work
    Landelicht0..3     landing lights rise                          Power
    Luefter0/1, Radar, Messzeiger0, Hologramm                       Power
    Antenne, Antennenschuessel, Windsack                            Reach    sway while the station works
    Zielweiser         compass needle to the chosen receiver        Turn     (-1 .. 1 = bearing / 180; the game does not set it yet)
    Landelichtring     ring of light round the well                 Always

A courier stands with its centre 1.2 m over Start and rises 0.4 m while it is loaded; its hook reaches into the well.
Shared geometry: g14_station; helpers: g05_formen.
"""
import math

from mathutils import Matrix, Vector

import g05_formen as F
import g14_station as S
from g05_formen import Form, X, Y, Z, at, bone_frame, cut_rect, moving, wall
from g14_station import (AUDIT_GROUPS, AUDIT_MOVES, RIG, UNCOVERED_OK, VIEWS, WORK, WORK_SECONDS, WORK_VIEWS)  # noqa: F401

NAME = "Building_DroneSender"
DESCRIPTION = ("Drohnensender 6 x 6 m: Verladeturm mit rundem Landeplatz (Start), Hakenschacht mit Hubstrahllinse, vier Andockarmen "
               "(Landeklammer0..3), Strahlprojektor (Ladearm), Gueteraufzug (Ladehelix), Zielweiser, Warnleuchte, Landelichtern, Radar, "
               "Windsack, Antenne, Einlasslinse auf -x (Port_In), Pult mit Hologramm. Bewegte Teile siehe moving, Code-Teile siehe logistics_rig.")
SIZE = 6.2
FOOTPRINT = (6.0, 6.0)
HEIGHT = 4.2
LEVELS = 3
PARTS = S.CODED
ANCHORS = ("Port_In", "Start")
NO_PORT = True
AO_REACH = 0.35
BUDGET = (34000, 11900, 2720)
CLEAR = S.CLEAR + (("beam into the inlet lens", (-3.05, 2.1, -0.08), (-2.76, 2.3, 0.08), ()),)
AUDIT_ALLOW = ()

LIFT = (1.02, 1.86)            # axis of the goods lift: x, z
OPEN = (0.50, 1.54, 0.78, 2.92)


def tower(r, b, s):
    for k, side in enumerate(("front", "back", "left")):
        f = wall(b.p, side, 0)
        f.sheet((-2.10, 2.10), (F_LOW - 0.003 * k, 3.12), (2.16, 2.26), [OPEN] if side == "front" else [], "steel_dark", lv=2)
        if side == "front":
            f.span((-2.04, 2.04), (S.FL - 0.015, 0.68), (2.24, 2.36), "graphite", 0.015, lv=1)
        else:
            f.span((-2.04, 2.04), (S.FL - 0.015, 0.66), (2.24, 2.36), "graphite", 0.015, lv=1)
    f = wall(b.p, "front", 0)
    f.armour((-1.96, -0.74), (0.72, 1.56), (2.24, 2.32), "steel", 0.0, bolts=False)
    f.armour((-0.66, 0.36), (0.72, 1.94), (2.24, 2.32), "steel", 0.07, lv=2)
    f.vent((-0.50, 0.20), (1.40, 1.80), (2.30, 2.35), 5)
    f.armour((-0.66, 0.36), (2.44, 3.02), (2.24, 2.32), "steel_dark", 0.07)
    f.span((-0.44, 0.14), (2.70, 2.74), (2.30, 2.335), s.glow, lv=1)
    f.span((-0.60, 0.40), (2.02, 2.38), (2.24, 2.425), "graphite", lv=1)          # carrier of the level marks
    f.armour((1.68, 2.00), (0.72, 3.02), (2.24, 2.32), "steel", 0.0, lv=1)
    S.sign(b, s, 2.25)


def goods_lift(r, b, s):
    """Niche with the goods lift: beam rings above and below, a rod of light, lumps on a rising helix, guard bars."""
    x, z = LIFT
    u0, u1, v0, v1 = OPEN
    q = Form(b.p, None, True)
    q.span((u0 - 0.06, u1 + 0.06), (v0 - 0.05, v1 + 0.05), (1.36, 1.42), "graphite_dark", lv=2)
    for e, u in ((-1, u0), (1, u1)):
        q.span(sorted((u - e * 0.008, u + e * 0.055)), (v0 - 0.045, v1 + 0.045), (1.40, 2.20), "steel_dark", lv=2)
        q.span(sorted((u - e * 0.028, u)), (v0 + 0.20, v1 - 0.20), (1.55, 1.60), s.glow, lv=0)
        for k in range(4):
            q.span(sorted((u - e * 0.022, u)), (v0 + 0.32 + 0.42 * k, v0 + 0.36 + 0.42 * k), (1.64, 2.12), "graphite")
    q.span((u0 - 0.05, u1 + 0.05), (v0 - 0.055, v0 + 0.008), (1.39, 2.21), "steel_dark", lv=1)
    q.span((u0 - 0.05, u1 + 0.05), (v1 - 0.008, v1 + 0.055), (1.39, 2.21), "steel_dark", lv=1)
    for y, t in ((v0 + 0.008, 1), (v1 - 0.008, -1)):
        c = at(b.p, (x, y, z)).sub(Matrix.Rotation(0 if t > 0 else math.pi, 4, 'X'))
        c.drum((0, 0, 0), Y, [(0.36, 0), (0.36, 0.05), (0.31, 0.09), (0.24, 0.09), (0.20, 0.05), (0, 0.05)], "graphite", 24, lv=1)
        c.ring((0, 0, 0), Y, 0.255, 0.295, 0.075, 0.105, s.glow, 24, lv=1)
        c.ring((0, 0, 0), Y, 0.345, 0.385, 0.012, 0.04, s.main, 24)
    f = wall(b.p, "front", 0)
    f.frame((u0 - 0.07, u1 + 0.07), (v0 - 0.07, v1 + 0.07), (2.24, 2.355), 0.085, s.main, 0.01, lv=2)
    for v in (1.08, 1.32):
        f.tube((u0 - 0.03, v, 2.31), (u1 + 0.03, v, 2.31), 0.016, "chrome", 8, lv=0)
    S.helix(r, b, "Ladehelix", LIFT, v0 + 0.07, v1 - 0.07, 0.205, 13, 2.25, s, False, -70, "working", "goods float up the lift to the pad while content moves", 0.088)


def inlet(r, b, s):
    """Beam inlet on the left: octagonal hood, lens, conduits up to the pad."""
    f = wall(b.p, "left", 0)
    c = f.shift(0, 2.2, 0)
    c.pierced(F.square(0.50, 0.17), 0.445, 2.23, 2.58, "steel", 28, bevel=0.014, lv=2)
    c.annulus(F.square(0.53, 0.18), F.square(0.47, 0.16), 2.46, 2.53, s.main, lv=2)
    c.lathe((0, 0, 0), Z, [(0.47, 2.24), (0.47, 2.29), (0, 2.29)], "graphite_dark", 28, lv=2)
    F.wave_lens(r, b.p, "Einlasslinse", (-2.74, 2.2, 0), (-1, 0, 0), 0.355, s.main, 90, "inlet lens turns while chains deliver", glow=s.glow, back=0.468)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        c.screw((0.535 * math.cos(a), 0.535 * math.sin(a), 2.58), Z, 0.02)
    for e in (-1, 1):
        # side panels and the coils that feed the lens
        f.armour(sorted((e * 0.66, e * 1.96)), (0.72, 1.60), (2.24, 2.32), "steel", 0.08, lv=2)
        f.armour(sorted((e * 0.66, e * 1.96)), (1.68, 3.02), (2.24, 2.31), "steel_dark", 0.08, bolts=False)
        f.span(sorted((e * 0.88, e * 1.74)), (1.10, 1.16), (2.30, 2.335), s.main, lv=0)
        for j in range(3):
            u = e * (0.86 + 0.26 * j)
            f.tube((u, 1.90, 2.40), (u, 2.72, 2.40), 0.075, "steel", 14, lv=1)
            for v in (1.98, 2.14, 2.30, 2.46, 2.62):
                f.ring((u, v, 2.40), Y, 0.066, 0.094, -0.028, 0.028, "brass", 14)
            f.tube((u, 2.70, 2.40), (u, 2.785, 2.40), 0.04, "graphite", 10)
        f.span(sorted((e * 0.74, e * 1.50)), (1.82, 1.92), (2.29, 2.50), "graphite", lv=1)
        f.span(sorted((e * 0.74, e * 1.50)), (2.74, 2.80), (2.29, 2.47), "graphite", lv=1)
        f.line([(e * 0.80, 1.86, 2.44), (e * 0.62, 1.86, 2.44), (e * 0.50, 1.96, 2.44)], 0.024, "hose", 0.06)
    f.span((-0.50, 0.50), (0.74, 1.56), (2.24, 2.33), "graphite", 0.01, lv=1)
    for k in range(3):
        # chevrons that run up to the lens
        v = 0.86 + 0.21 * k
        f.plate([(-0.26, v), (0, v + 0.17), (0.26, v), (0.26, v + 0.09), (0, v + 0.26), (-0.26, v + 0.09)], 2.32, 2.345, s.main if k < 2 else "hull", lv=1)
    r.anchor("Port_In", (-2.9, 2.2, 0), b.p)


def back(r, b, s):
    """Riser ducts to the pad, transformer and flap."""
    f = wall(b.p, "back", 0)
    for j, u in enumerate((-0.62, 0.0, 0.62)):
        f.tube((u, 0.66, 2.42), (u, 3.10, 2.42), 0.17 if r.lod < 2 else 0.19, "steel", 20, lv=2)
        for v in (0.98, 1.72, 2.46):
            f.ring((u, v, 2.42), Y, 0.155, 0.20, -0.045, 0.045, s.main if v > 1.5 else "graphite", 20, lv=1)
            f.span((u - 0.05, u + 0.05), (v - 0.035, v + 0.035), (2.20, 2.30), "graphite")
        for v in (1.26, 2.0):
            f.span((u - 0.035, u + 0.035), (v - 0.10, v + 0.24), (2.565, 2.597), s.glow, lv=1)
    f.span((-0.90, 0.90), (S.FL - 0.02, 0.80), (2.26, 2.68), "graphite", 0.02, lv=1)
    f.vent((-0.72, 0.72), (0.36, 0.70), (2.66, 2.70), 4)
    f.span((-0.88, 0.88), (2.90, 3.06), (2.22, 2.63), "graphite", 0.015, lv=1)
    # transformer on the ladder side of the wall
    f.armour((-1.96, -0.96), (0.72, 3.02), (2.24, 2.31), "steel_dark", 0.08, bolts=False)
    f.span((-1.82, -1.10), (0.92, 1.86), (2.29, 2.52), "steel", 0.015, lv=1)
    for k in range(6):
        f.box((-1.76 + 0.12 * k, 1.39, 2.545), (0.045, 0.80, 0.07), "steel_dark")
    for k in range(3):
        u = -1.70 + 0.24 * k
        f.lathe((u, 1.85, 2.41), Y, [(0.05, 0), (0.05, 0.04), (0.03, 0.05), (0.045, 0.08), (0.03, 0.11), (0.045, 0.14), (0.02, 0.17), (0, 0.17)], "hull", 10)
        f.line([(u, 2.0, 2.41), (u, 2.16, 2.41), (u, 2.30, 2.36), (u, 2.36, 2.29)], 0.014, "hose", 0.06)
    f.stripes((-1.82, -1.10), (2.52, 2.66), (2.29, 2.33), 5)
    # maintenance flap
    f.armour((0.96, 1.96), (0.72, 3.02), (2.24, 2.31), "steel_dark", 0.08, bolts=False)
    f.plate(cut_rect(1.10, 1.82, 0.92, 2.20, 0.08), 2.30, 2.345, s.main, lv=1)
    f.plate(cut_rect(1.15, 1.77, 0.97, 2.15, 0.07), 2.32, 2.36, "steel", 0.008, lv=1)
    f.vent((1.26, 1.66), (1.72, 2.04), (2.35, 2.39), 4)
    f.box((1.24, 1.44, 2.375), (0.035, 0.20, 0.04), "chrome")
    for v in (1.12, 1.98):
        f.box((1.80, v, 2.35), (0.07, 0.10, 0.045), "iron")
    f.span((1.22, 1.70), (2.60, 2.64), (2.30, 2.33), s.glow, lv=1)


def compass(r, b, s):
    """Zielweiser: needle over a compass rose on the rim of the pad, turns to the receiver the courier flies to."""
    x, z = 1.22, 1.87
    b.drum((x, S.PAD, z), Y, [(0.17, 0), (0.17, 0.03), (0.09, 0.06), (0.07, 0.20), (0.19, 0.25), (0.19, 0.30), (0, 0.30)], "graphite", 20, lv=1)
    b.ring((x, S.PAD + 0.25, z), Y, 0.18, 0.205, 0.005, 0.045, "brass", 20)
    for k in range(8):
        a = math.radians(45 * k)
        b.box((x + 0.155 * math.cos(a), S.PAD + 0.301, z + 0.155 * math.sin(a)), (0.04, 0.012, 0.014), s.glow if k % 2 == 0 else "hull", (0, -45 * k, 0))
    p = moving(r, "Zielweiser", (x, S.PAD + 0.33, z), b.p, "Turn", Y, 180, "turn", "needle turns to the receiver the couriers fly to", 2)
    f = at(p, (x, S.PAD + 0.33, z))
    f.lathe((0, 0, 0), Y, [(0, -0.018), (0.035, -0.018), (0.035, 0.03), (0.02, 0.045), (0, 0.045)], "steel", 12, lv=1)
    f.sub(F.PLAN).plate([(-0.03, -0.11), (0.03, -0.11), (0.03, 0.06), (0.075, 0.06), (0, 0.18), (-0.075, 0.06), (-0.03, 0.06)], -0.004, 0.022, s.main, lv=1)


F_LOW = S.FL - 0.02


def build(r):
    s = S.SEND
    b = S.frame(r, s)
    tower(r, b, s)
    goods_lift(r, b, s)
    inlet(r, b, s)
    back(r, b, s)
    compass(r, b, s)
    r.collider("Einlass", (-2.64, 2.2, 0.0), (0.5, 1.0, 1.0))
    r.collider("Steigrohre", (0, 1.6, -2.57), (1.9, 2.8, 0.30))
    r.collider("Zielweiser", (1.22, 3.66, 1.87), (0.40, 0.36, 0.40))
