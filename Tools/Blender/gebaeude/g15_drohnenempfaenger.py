"""g15 Drohnenempfaenger (Building_DroneReceiver): 6 x 6 m, 4.2 m tall. Courier drones are emptied here, in plain view.

Concept. The same open, low drone yard as the sender (g14) with the flow turned round, in green: the arm sucks the goods out of the
crate, a blower on the ground pushes them up into a silo on stilts, and below the silo a dosing drum hands them out, portion by
portion, through a gate into the beam chain. Drum and gate stand in the open, so one sees the goods leave. The silo is the
silhouette of the receiver: it grows by one section per level, where the sender grows a perch.

    part                              purpose                                                     moved by
    deck with steps (anchor Start)    the drone stands at eye level, one can walk up to it
    Landeklammer0..3                  forks that hold the feet while unloading                    LogisticsRig, docked (90 degrees)
    Ladearm (anchor Kupplung)         slews to the crate and sucks it empty                       LogisticsRig, docked (50 degrees)
    Strom                             light in the bells of the coupling: goods are running       LogisticsRig, flow
    blower, pipe, riser               makes the suction, lifts the goods into the silo
    silo, Fuellstand                  store of 120 m3, strip of light = level                     LogisticsRig, fill
    Stufe1..3                         size plate of the silo; Stufe2 and Stufe3 are the sections
                                      that enlarge the store to 400 and 800 m3
    filter caps                       let the air of the blower out of the silo
    Trommel                           cell wheel below the silo: doses the goods to the outlet    LogisticsRig, works
    Auslassschieber                   gate before the outlet, its stem shows from afar: open      Work
    Linse0 (anchor Port_Out)          outlet lens, here the beam chain starts                     Work
    mast: Warnleuchte                 warns while a drone is near or docked                       LogisticsRig
          Statuslampe, approach light state of the station, where to fly to
    Landelicht0..3                    edge lights of the deck, sunk without power                 Power
    desk (anchor Bedienpult)          opens the device window

Yard, clamps, arm, mast, desk and the rig contract (arm pivot and angle, Kupplung): g14_station; helpers: g05_formen.
"""
import math

from mathutils import Matrix, Vector

import g05_formen as F
import g14_station as S
from g05_formen import X, Y, Z, at, bone_frame, moving, plan
from g14_station import (AUDIT_GROUPS, CLEAR, FL, RIG, WORK, WORK_SECONDS, WORK_VIEWS)  # noqa: F401
from g_hilfe_logistik import coded

NAME = "Building_DroneReceiver"
DESCRIPTION = ("Drohnenempfaenger 6 x 6 m: offener, niedriger Drohnenhof. Landedeck mit Tritten (Start), vier Fussklammern (Landeklammer0..3), "
               "Saugarm (Ladearm, Kupplung), Geblaese und Steigleitung, Silo auf Stelzen mit Schaurohr (Fuellstand) und zwei Aufsaetzen "
               "(Stufe2/3), darunter Dosiertrommel (Trommel), Auslassschieber und Auslasslinse auf -x (Port_Out), Leitmast mit Warnleuchte und "
               "Statuslampe, Pult. Code-Teile siehe logistics_rig, uebrige moving.")
SIZE = 6.2
FOOTPRINT = (6.0, 6.0)
HEIGHT = 4.2
LEVELS = 3
PARTS = S.CODED + ("Trommel", "Auslassschieber", "Linse0")
ANCHORS = ("Port_Out", "Start", "Kupplung")
NO_PORT = True
AO_REACH = 0.35
BUDGET = (34000, 11900, 2720)
AUDIT_ALLOW = ()
AUDIT_MOVES = S.AUDIT_MOVES + (("Trommel", "spin", (0, 1, 0), 0, 360),)
# The gate rises in front of the lens, and a section that is not built yet must not stop anybody.
UNCOVERED_OK = S.UNCOVERED_OK + ("Auslassschieber",)
# Sections are missing on the lower levels and must not leave their shade on the dome below; drum and gate leave their rest place.
BAKE_APART = ("Stufe2", "Stufe3", "Trommel", "Auslassschieber")
VIEWS = S.VIEWS + (("auslass", (-6.0, 1.7, 2.3), (-2.5, 1.35, -0.1), 40, None),)

SILO_X, SILO_R = -2.30, 0.47
RACK = 0.40                                # half side of the two plates of the cradle
# Posts of the cradle. None stands in the corner next to the arm: the end of the pipe passes there, 2.46 m round ARM_PIVOT.
POSTS = ((-0.34, 0.34), (0.34, 0.34), (-0.34, -0.34), (0.0, -0.355))
SHELF, NECK = (0.60, 0.66), (1.33, 1.39)   # plates below and above the drum: bottom, top
DRUM_R, DRUM_Y = 0.27, (0.69, 1.30)
SEAT = (1.68, 1.74)                        # plate the silo stands on
SECTION = (2.50, 3.12, 3.74)               # top of the shell on level 1, 2, 3
LEVEL_Y = (1.50, 2.44)
OUT_Y = 1.0                                # Port_Out
PIPE_X, RISER_Z, INLET_Y = -2.66, -0.58, 2.14
BLOWER = (-2.46, -2.10)                    # x, z
GATE_X, LIFT = -2.963, 0.66


def dome(g, s, top):
    """Shoulder of a shell that ends at `top`, and the filter cap that lets the air of the blower out."""
    g.drum((0, top + 0.18, 0), Y, [(0.10, 0), (0.10, 0.04), (0.155, 0.04), (0.155, 0.085), (0.07, 0.12), (0, 0.12)], "graphite", 16, lv=1)
    g.ring((0, top + 0.18, 0), Y, 0.09, 0.112, 0.004, 0.030, s.main, 16)


def size_plate(r, b, s, k, y):
    """Plate with k + 1 bars on the shell, turned to the steps: size of the store."""
    d = Vector((1, 0, 1)).normalized()
    c = Vector((SILO_X, 0, 0))
    p = r.part(f"Stufe{k + 1}", tuple(c + d * SILO_R + Vector((0, y, 0))), b.p)
    m = F.Form(p, bone_frame(tuple(c), Vector(Y).cross(d), Y, d))
    m.plate(F.cut_rect(-0.135, 0.135, y - 0.12, y + 0.12, 0.03), SILO_R - 0.05, SILO_R + 0.022, s.dark, lv=1)
    for i in range(k + 1):
        u = (i - k / 2) * 0.070
        m.span((u - 0.020, u + 0.020), (y - 0.075, y + 0.075), (SILO_R, SILO_R + 0.034), s.glow, lv=1)
    return p


def silo(r, b, s):
    """Cradle, hopper and the store of level 1; its sections of level 2 and 3 are drawn into Stufe2 and Stufe3."""
    g = at(b.p, (SILO_X, 0, 0))
    q = plan(b.p).sub(Matrix.Translation((SILO_X, 0, 0)))
    for a, c in POSTS:
        q.plate([(a + u, c + v) for u, v in F.square(0.035, 0)], FL - 0.03, SEAT[0] + 0.02, "graphite", lv=2)
        q.plate([(a + u, c + v) for u, v in F.square(0.075, 0.02)], FL - 0.02, FL + 0.03, "graphite")
    for (y0, y1), colour in ((SHELF, "graphite"), (NECK, "graphite"), (SEAT, s.main)):
        q.plate(F.square(RACK, 0.05), y0, y1, colour, lv=1)
    g.lathe((0, 0, 0), Y, [(0, NECK[1] - 0.02), (0.22, NECK[1] - 0.02), (0.22, NECK[1] + 0.03), (0.385, SEAT[0] + 0.03), (0, SEAT[0] + 0.03)], "steel_dark", 24, lv=1)
    top = SECTION[0]
    g.lathe((0, 0, 0), Y, [(0, SEAT[1] - 0.02), (SILO_R, SEAT[1] - 0.02), (SILO_R, top), (0.28, top + 0.18), (0, top + 0.20)], "steel", 28, lv=2)
    g.ring((0, 1.80, 0), Y, SILO_R - 0.02, SILO_R + 0.022, 0, 0.08, s.main, 28, lv=1)
    dome(g, s, top)
    S.sight(r, b, s, SILO_X, SILO_R, *LEVEL_Y)
    size_plate(r, b, s, 0, 2.14)
    for k in (1, 2):
        low, top = SECTION[k - 1], SECTION[k]
        h = at(size_plate(r, b, s, k, (low + top) / 2 + 0.06), (SILO_X, 0, 0))
        h.lathe((0, 0, 0), Y, [(0, low + 0.07), (SILO_R, low + 0.07), (SILO_R, top), (0.28, top + 0.18), (0, top + 0.20)], "steel", 28, lv=2)
        h.ring((0, low - 0.05, 0), Y, SILO_R - 0.03, SILO_R + 0.034, 0, 0.15, s.main, 28, lv=1)         # flange over the joint
        for i in range(8):
            a = math.radians(11.25 + 45 * i)
            h.screw((math.cos(a) * (SILO_R + 0.030), low + 0.025, math.sin(a) * (SILO_R + 0.030)), (math.cos(a), 0, math.sin(a)), 0.018)
        dome(h, s, top)


def drum(r, b, s):
    """Trommel: cell wheel on an upright axis in the open cradle; its drive stands below the shelf."""
    g = at(b.p, (SILO_X, 0, 0))
    g.drum((0, FL, 0), Y, [(0.25, 0), (0.25, 0.04), (0.19, 0.04), (0.19, 0.36), (0.11, 0.41), (0.11, SHELF[0] - FL + 0.02), (0, SHELF[0] - FL + 0.02)], "steel_dark", 18, lv=1)
    g.ring((0, 0.34, 0), Y, 0.18, 0.205, 0, 0.05, s.main, 18)
    y0, y1 = DRUM_Y
    p = coded(r, "Trommel", (SILO_X, y0, 0), b.p)
    f = at(p, (SILO_X, 0, 0))
    f.tube((0, SHELF[1] - 0.015, 0), (0, NECK[0] + 0.015, 0), 0.075, "graphite", 14, lv=1)
    f.ring((0, 0, 0), Y, 0.07, 0.088, y0 + 0.10, y1 - 0.10, s.glow, 14)                                  # lights the cells from inside
    f.ring((0, 0, 0), Y, 0.065, DRUM_R, y0, y0 + 0.035, s.main, 24, lv=1)
    f.ring((0, 0, 0), Y, 0.19, DRUM_R, y1 - 0.035, y1, s.main, 24, lv=1)                                 # open above: the goods fall in
    for k in range(6):
        a = math.radians(60 * k)
        m = f.sub(bone_frame((0, 0, 0), (math.cos(a), 0, math.sin(a)), Y, Vector((math.cos(a), 0, math.sin(a))).cross(Vector(Y))))
        m.span((0.05, DRUM_R - (0.012 if r.lod == 0 else 0.035)), (y0 + 0.02, y1 - 0.02), (-0.012, 0.012), s.light if k % 2 else "steel", lv=1)


def outlet(r, b, s):
    """Chute from the drum to the beam lens, and the gate before it: a plate in two rails, lifted by its stem."""
    q = plan(b.p)
    arc = [(SILO_X + 0.30 * math.cos(math.radians(a)), 0.30 * math.sin(math.radians(a))) for a in range(130, 231, 20)]
    q.plate([(-2.50, 0.34), *arc, (-2.50, -0.34), (-2.745, -0.34), (-2.745, 0.34)], SHELF[1] - 0.02, NECK[0] + 0.02, "steel_dark", lv=2)
    S.port(r, b, s, "Port_Out", (-3.0, OUT_Y, 0), "Linse0", "outlet lens turns while goods leave into the chain")
    f = F.wall(b.p, "left", 0)                                                                           # u = z, v = up, w = -x
    w = -GATE_X
    for e in (-1, 1):
        f.span(sorted((e * 0.310, e * 0.352)), (0.60, 2.04), (w - 0.020, w + 0.022), "graphite", lv=1)
        f.span(sorted((e * 0.278, e * 0.345)), (0.62, 2.02), (w + 0.020, w + 0.032), "steel_dark")       # lip that holds the plate
        for v, end in ((0.628, 2.66), (2.025, 2.62)):                                                    # stays to shelf and shell
            f.beam((e * 0.25, v, w), (e * 0.25, v, end), 0.045, 0.045, "graphite", lv=1)
    f.span((-0.345, 0.345), (0.604, 0.652), (w - 0.016, w + 0.016), "graphite", lv=1)
    f.span((-0.37, 0.37), (2.00, 2.056), (w - 0.026, w + 0.026), s.main, lv=1)
    f.span((-0.075, 0.075), (2.04, 2.17), (w - 0.060, w + 0.060), "graphite", lv=1)                      # drive of the stem
    p = moving(r, "Auslassschieber", (GATE_X, 0.67, 0), b.p, "Slide", Y, LIFT, "working", "gate before the outlet lens rises while goods leave", 3)
    g = F.wall(p, "left", 0)
    g.span((-0.30, 0.30), (0.67, 1.33), (w - 0.011, w + 0.011), "steel", lv=1)
    g.stripes((-0.25, 0.25), (0.70, 0.80), (w + 0.004, w + 0.016), 4)
    g.span((-0.25, 0.25), (1.24, 1.30), (w + 0.004, w + 0.016), s.main, lv=0)
    g.tube((0, 1.30, w), (0, 2.24, w), 0.014, "chrome", 8, lv=1)
    g.tube((0, 2.215, w), (0, 2.265, w), 0.034, s.main, 10, lv=1)


def feed(r, b, s):
    """Column of the arm -> blower -> riser -> silo."""
    x, z = BLOWER
    y = S.PIPE_Y
    b.drum((x, FL, z), Y, [(0.32, 0), (0.32, 0.03), (0.28, 0.03), (0.28, 0.32), (0.24, 0.35), (0, 0.35)], "steel_dark", 22, lv=1)
    b.ring((x, FL + 0.24, z), Y, 0.27, 0.300, 0, 0.05, s.main, 22)
    b.drum((x, FL + 0.35, z), Y, [(0.15, 0), (0.15, 0.22), (0.10, 0.27), (0, 0.27)], "graphite", 16, lv=1)        # motor
    for k in range(3):
        b.ring((x, FL + 0.39 + 0.06 * k, z), Y, 0.14, 0.168, 0, 0.022, "steel_dark", 16)                         # cooling fins
    b.tube((S.ARM_PIVOT[0], y, z), (x, y, z), 0.072, "steel", 12, lv=1)
    b.line([(PIPE_X, y, z + 0.10), (PIPE_X, y, RISER_Z), (PIPE_X, INLET_Y, RISER_Z), (SILO_X - 0.10, INLET_Y, -0.20)], 0.072, "steel", 0.20, 12, lv=1)
    for c, way in (((-0.72, y, z), X), ((-1.95, y, z), X), ((PIPE_X, y, -1.62), Z), ((PIPE_X, y, -0.92), Z), ((PIPE_X, 0.62, RISER_Z), Y), ((PIPE_X, 1.86, RISER_Z), Y)):
        b.ring(c, way, 0.06, 0.098, -0.03, 0.03, s.main, 14)
    for c, size in (((PIPE_X, 0.15, -1.27), (0.20, 0.10, 0.10)), ((-1.35, 0.15, z), (0.10, 0.10, 0.20))):
        b.box(c, size, "graphite")
    b.beam((PIPE_X, 1.71, RISER_Z), (PIPE_X + 0.06, 1.71, -0.36), 0.05, 0.035, "graphite")                       # clip to the seat


def build(r):
    s = S.RECEIVE
    r.rig = RIG
    b = F.Form(r.part("Rumpf"))
    S.yard(r, b, s)
    S.deck_lights(r, b, s)
    for i in range(4):
        S.clamp(r, b, s, i)
    silo(r, b, s)
    drum(r, b, s)
    outlet(r, b, s)
    feed(r, b, s)
    S.loading_arm(r, b, s)
    S.mast(r, b, s, perches=False)
    S.desk(r, b, s)
    S.colliders(r, store=False)
    box = r.collider
    top = SECTION[0] + 0.20
    box("Trommelgestell", (SILO_X, (FL + NECK[1]) / 2, 0), (2 * RACK, NECK[1] - FL, 2 * RACK))
    box("Silo", (SILO_X, (NECK[1] + top) / 2, 0.03), (0.98, top - NECK[1], 1.04))
    box("Auslass", (-2.84, 1.33, 0), (0.32, 1.46, 0.74))
    box("Geblaese", (BLOWER[0], 0.43, BLOWER[1]), (0.60, 0.62, 0.60))
    box("LeitungTank", (PIPE_X, 0.215, -1.22), (0.20, 0.19, 1.30))
    box("LeitungArm", (-1.34, 0.215, BLOWER[1]), (1.68, 0.19, 0.20))
    box("Steigleitung", (PIPE_X, 1.17, -0.55), (0.20, 2.10, 0.28))
    S.install_pose(r, drums=("Trommel",))
