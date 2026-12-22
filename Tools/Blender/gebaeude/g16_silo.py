"""g16 Materialsilo (Building_Silo): 2 x 2 cells (4 x 4 m), 9 m tall, stores ONE material (plan LOGISTIKNETZ, #297).

Unity space, metres, +z = front (console, status lamp, fill gauge, dial), origin = footprint centre at the foot. The points the
game looks up (Buildings/BuildingModels): "Port_In" (0, 9.4, 0) over the intake funnel on the roof deck (StorageRules: two
inlets, both beams end there), "Port_Out" = outlet A (2.3, 1.0, 0) in front of the +x lens (BuildingModels.StoreOutlet(Silo, 0)),
"Port_Out_B" (-2.3, 1.0, 0) in front of the -x lens (not read by the game yet, AddLogisticsPorts puts its own point there),
"Bedienpult" in front of the console, status lamp on a post at the front left corner, level marks Stufe1..3.

A tall armoured drum (four tiers of panels between twelve ribs, orange collars) stands on four legs with cross bracing; its
hopper cone feeds a cellular wheel and a twin screw housing that leads to the beam outlets on +x (A) and -x (B). Outlet B comes
with level 2: its housing and lens hang below "Stufe2" (shown from level 2 on); below level 2 the -x end of the screw housing is
a blind flange. On the roof: shoulder, deck with rail, intake funnel (agitator, beam catcher ring), beacon, two vent fans.
Front: telescoping fill gauge in an armour channel, dial, material sign. Back: ladder with cage up to the deck, hatch.

Rest pose = empty, idle and closed. Moving parts: see r.moving(...) (gebaeude_kit MOTION TABLE, "fill" = BuildingRig.Fill).
"""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import PLAN, Pen, X, Y, Z, bone_frame, cut_rect
import g_hilfe_logistik as L
import g_hilfe_lager as S
from g_hilfe_lager import at, normal, tangent, surf, arc
import pump_kit as P

NAME = "Building_Silo"
DESCRIPTION = ("Materialsilo 4 x 4 m, 9 m hoch, fuer EIN Material: gepanzerte Trommel auf vier Beinen mit Auslauftrichter, Zellenrad "
               "und Schneckengehaeuse zu den Auslaessen A (+x, Port_Out) und B (-x, ab Stufe 2), Einlauftrichter oben (Port_In) mit "
               "Ruehrwerk und Strahlring, Teleskop-Fuellstand und Zeiger vorn, Leiter mit Korb, Luke, Warnleuchte, Luefter. "
               "Bewegte Teile siehe moving.")
SIZE = 9.0
FOOTPRINT = (4.0, 4.0)
HEIGHT = 9.0
LEVELS = 3
PARTS = ("Silo", "Unterbau", "Auslass", "AuslassB", "Trichter")
ANCHORS = ("Port_In", "Port_Out_B")
AO_REACH = 0.4

FL = 0.24                     # plinth top
R = 1.5                       # drum core radius
RA = 1.58                     # outside of the armour panels
SKIRT = 2.45                  # bottom of the drum
TIERS = ((2.55, 3.85), (3.91, 5.21), (5.27, 6.57), (6.63, 7.83))
TOP = 7.95                    # top of the drum = start of the shoulder
DECK = 8.35                   # roof deck
DECK_R = 1.2
CONE_Y, CONE_R = 1.66, 0.36   # bottom of the hopper cone
LEG = 1.1                     # legs at (+-LEG, +-LEG)
OUT_Y = 1.0
FACE_X = 1.54                 # outlet housings start here (lens face at 2.0, port at 2.3)
GAUGE_A = 0.0
GAPS = ((GAUGE_A, 6.0),)
CONSOLE_Z = 1.92
LAMP = (-1.62, 2.35, 1.62)
PORT_IN_Y = 9.4

CLEAR = (
    ("beam to Port_Out", (2.04, 0.8, -0.2), (2.6, 1.2, 0.2), ()),
    ("beam to Port_Out_B", (-2.6, 0.8, -0.2), (-2.04, 1.2, 0.2), ()),
    ("beam to Port_In", (-0.4, 8.98, -0.4), (0.4, 9.6, 0.4), ()),
    ("place in front of the console", (-0.55, FL + 0.05, 2.02), (0.55, 2.0, 2.6), ()),
)
# The hologram is light, not a body.
UNCOVERED_OK = ("Hologramm",)

VIEWS = (
    ("vorne", (-8.4, 6.2, 11.0), (0.1, 4.2, 0.2), 40, (-1.2, 0, 2.7, 200)),
    ("hinten", (9.0, 7.0, -9.6), (0.0, 4.3, 0.0), 40, (2.2, 0, -2.4, 30)),
    ("oben", (-4.6, 15.5, 6.2), (0.0, 6.2, -0.2), 36, None),
    ("unten", (5.2, 1.7, 5.6), (0.0, 1.5, 0.0), 44, (2.9, 0, -1.7, 250)),
    ("pult", (2.4, 2.0, 5.0), (0.0, 1.2, 1.4), 42, None),
)
WORK_VIEWS = (
    ("vorne", (-8.4, 6.2, 11.0), (0.1, 4.2, 0.2), 40, (-1.2, 0, 2.7, 200)),
    ("unten", (5.2, 1.7, 5.6), (0.0, 1.5, 0.0), 44, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.6, "fill": 0.8}
WORK_SECONDS = 0.35


def plan(part, y=0.0):
    return Pen(part, Matrix.Translation((0, y, 0)) @ PLAN)


def cone_r(y):
    """Radius of the hopper cone at height y."""
    return CONE_R + (R + 0.02 - CONE_R) * (y - CONE_Y) / (SKIRT - CONE_Y)


# ------------------------------------------------------------------ base: plinth, legs, cone
def base(r):
    p = r.part("Unterbau")
    L.deck(r, p, 3.9, 3.9, h=FL, cut=0.3)
    b = Pen(p)
    # four legs: square columns with a foot plate and a knee plate under the skirt
    for sx in (-1, 1):
        for sz in (-1, 1):
            x, z = sx * LEG, sz * LEG
            b.box((x, FL + 0.02, z), (0.46, 0.04, 0.46), "graphite_dark", bevel=0.01, lv=1)
            for k in range(4):
                b.screw((x + (0.17 if k % 2 else -0.17), FL + 0.04, z + (0.17 if k // 2 else -0.17)), Y, 0.025)
            b.box((x, (FL + SKIRT) / 2 + 0.03, z), (0.26, SKIRT - FL - 0.02, 0.26), "violet", bevel=0.025, lv=2)
            b.box((x, 0.62, z), (0.3, 0.1, 0.3), "safety", bevel=0.01, lv=1)
            b.box((x, SKIRT - 0.08, z), (0.32, 0.16, 0.32), "graphite", bevel=0.015, lv=1)
            # hazard sleeve at the foot
            f = Pen(p, bone_frame((x, 0, z), tangent(math.degrees(math.atan2(x, z))), Y, normal(math.degrees(math.atan2(x, z)))))
            f.hazard((0, 0.42, 0.131), (0.24, 0.2, 0.01), 3, lv=0)
    # bracing: crosses front and back, tie beams on the outlet sides (above the screw housing)
    for sz in (-1, 1):
        z = sz * LEG
        for x0, x1 in ((-LEG + 0.12, LEG - 0.12), (LEG - 0.12, -LEG + 0.12)):
            b.tube((x0, 0.72, z), (x1, 2.2, z), 0.04, "graphite", 8, lv=1)
        b.box((0, 2.28, z), (2 * LEG, 0.12, 0.12), "graphite", bevel=0.01, lv=1)
    for sx in (-1, 1):
        b.box((sx * LEG, 2.28, 0), (0.12, 0.12, 2 * LEG), "graphite", bevel=0.01, lv=1)
        b.box((sx * LEG, 0.68, 0), (0.1, 0.1, 2 * LEG), "graphite", bevel=0.0, lv=1)
    # hopper cone, neck and the cellular wheel housing
    b.lathe((0, CONE_Y, 0), Y, [(0, -0.02), (CONE_R, -0.02), (CONE_R, 0.0), (R + 0.02, SKIRT - CONE_Y), (0, SKIRT - CONE_Y)], "hull_shade", 40, lv=2)
    for k in range(8):
        a = 22.5 + 45 * k
        g = Pen(p, bone_frame((0, 0, 0), normal(a), Y, tangent(a)))
        g.plate([(CONE_R + 0.02, CONE_Y), (CONE_R + 0.07, CONE_Y), (R + 0.06, SKIRT - 0.02), (R - 0.02, SKIRT - 0.02)], -0.02, 0.02, "graphite", 0, lv=1)
    b.ring((0, CONE_Y + 0.25, 0), Y, cone_r(CONE_Y + 0.25) - 0.01, cone_r(CONE_Y + 0.25) + 0.03, 0, 0.06, "safety", 24, 0, lv=1)
    b.tube((0, 1.5, 0), (0, CONE_Y, 0), 0.3, "graphite", 20, lv=1)
    b.ring((0, CONE_Y - 0.06, 0), Y, 0.29, 0.36, 0, 0.06, "graphite_dark", 20, 0, lv=1)
    # vibrator on the cone (front left)
    a, y = -45, 2.02
    f = surf(p, a, cone_r(y) - 0.02, 0.0)
    f.plate(cut_rect(-0.16, 0.16, y - 0.18, y + 0.18, 0.05), 0.0, 0.06, "graphite", 0.01, lv=1)
    f.span((-0.11, 0.11), (y - 0.1, y + 0.1), (0.06, 0.22), "violet", 0.02, lv=1)
    f.span((-0.115, 0.115), (y + 0.02, y + 0.05), (0.06, 0.222), "safety", 0, lv=0)
    c = Vector(at(a, cone_r(y) + 0.26, y))
    part = r.moving("Ruettler", tuple(c), p, "Spin", normal(a), 360, "working", "unbalanced vibrator on the hopper cone shakes material loose while the outlets work")
    P.flywheel(part, tuple(c), 0.12, 0.05, spokes=4, rim="safety", axis=normal(a))
    return p


# ------------------------------------------------------------------ screw housing and outlets
def screw_housing(r, under):
    p = r.part("Auslass", parent=under)
    b = Pen(p)
    # twin screw tube along x, flanges, the drive in the middle
    b.tube((-FACE_X + 0.02, OUT_Y, 0), (FACE_X - 0.02, OUT_Y, 0), 0.24, "hull", 28, lv=2)
    for x in (-1.25, -0.42, 0.42, 1.25):
        b.ring((x, OUT_Y, 0), X, 0.235, 0.29, -0.03, 0.03, "graphite", 24, 0, lv=1)
        if b.lod == 0:
            for k in range(6):
                aa = 2 * math.pi * (k + 0.5) / 6
                b.screw((x + 0.03, OUT_Y + 0.265 * math.cos(aa), 0.265 * math.sin(aa)), X, 0.014)
    for s in (-1, 1):
        b.ring((s * 0.84, OUT_Y, 0), X, 0.238, 0.25, -0.12, 0.12, "violet", 24, 0, lv=1)
        b.ring((s * 0.84, OUT_Y, 0), X, 0.248, 0.252, -0.02, 0.02, "glow_violet", 24, 0, lv=0)
        # support saddles on the plinth
        b.box((s * 1.25, (FL + OUT_Y - 0.2) / 2, 0), (0.12, OUT_Y - 0.2 - FL, 0.36), "graphite", bevel=0.01, lv=1)
        b.box((s * 1.25, FL + 0.02, 0), (0.26, 0.04, 0.5), "graphite_dark", bevel=0.0, lv=1)
    # cellular wheel between cone neck and tube (axis z), as on the buffer store
    for s in (-1, 1):
        b.tube((0, 1.32, s * 0.33), (0, 1.32, s * 0.39), 0.2, "graphite", 20, lv=1)
        b.tube((0, 1.32, s * 0.39), (0, 1.32, s * 0.42), 0.07, "safety", 12, lv=0)
    b.box((0, 1.2, 0), (0.42, 0.1, 0.7), "graphite", bevel=0.01, lv=1)
    wheel = r.moving("Zellenrad", (0, 1.32, 0), p, "Spin", Z, 120, "working", "cellular wheel under the hopper cone feeds the screws while an outlet works")
    w = Pen(wheel)
    w.tube((0, 1.32, -0.33), (0, 1.32, 0.33), 0.05, "chrome", 12, lv=1)
    for k in range(8):
        aa = math.radians(22.5 + 45 * k)
        c, s = math.cos(aa), math.sin(aa)
        w.box((0.1 * c, 1.32 + 0.1 * s, 0), (0.11, 0.022, 0.64), "safety" if k % 2 else "graphite", rot=(0, 0, math.degrees(aa)), bevel=0, lv=1)
    # drive motor on the front of the tube, its fan turns with the screws
    b.box((0.42, OUT_Y, 0.42), (0.42, 0.34, 0.34), "violet", bevel=0.03, lv=1)
    b.tube((0.42, OUT_Y, 0.24), (0.42, OUT_Y, 0.27), 0.12, "graphite", 14, lv=1)
    for k in range(5):
        b.box((0.24 + k * 0.09, OUT_Y + 0.17, 0.42), (0.03, 0.02, 0.3), "graphite", bevel=0, lv=0)
    b.tube((0.42, OUT_Y, 0.59), (0.42, OUT_Y, 0.63), 0.13, "graphite", 16, lv=1)
    fan = r.moving("Antrieb", (0.42, OUT_Y, 0.66), p, "Spin", Z, 420, "working", "cooling fan of the screw drive turns while an outlet works")
    Pen(fan).fan((0.42, OUT_Y, 0.66), Z, 0.11, 5, color="graphite_dark", tip="safety", depth=0.03, lv=1)
    b.ring((0.42, OUT_Y, 0.63), Z, 0.12, 0.14, 0, 0.06, "safety", 16, 0, lv=0)
    # outlet A (+x) on the main body, blind flange at -x (outlet B comes with level 2)
    S.outlet(r, p, 0, (FACE_X, OUT_Y, 0), X, "outlet_a", "Port_Out", hint="lens ring of outlet A turns while it hands out")
    b.lathe((-FACE_X, OUT_Y, 0), (-1, 0, 0), [(0, 0), (0.3, 0), (0.3, 0.05), (0.26, 0.08), (0, 0.08)], "graphite", 24, lv=1)
    b.screws((-FACE_X - 0.05, OUT_Y, 0), (-1, 0, 0), 0.27, 8, 0.016)
    b.lathe((-FACE_X - 0.08, OUT_Y, 0), (-1, 0, 0), [(0, 0), (0.12, 0), (0.1, 0.02), (0, 0.02)], "violet", 12, lv=0)
    for s in (-1, 1):
        b.tube((s * 1.75, FL, 0), (s * 1.75, OUT_Y - 0.42, 0), 0.05, "graphite", 10, lv=1)
    return p


def outlet_b(r):
    mark = next(q for q in r.parts if q.name == "Stufe2")
    p = r.part("AuslassB", pivot=(-FACE_X, OUT_Y, 0), parent=mark)
    S.outlet(r, p, 1, (-FACE_X, OUT_Y, 0), (-1, 0, 0), "outlet_b", "Port_Out_B",
             hint="lens ring of outlet B turns while it hands out (outlet B comes with level 2)")


# ------------------------------------------------------------------ drum
def silo(r):
    p = r.part("Silo")
    b = Pen(p)

    def colour(t, k):
        if t == 2 and k % 3 == 0:
            return "violet"
        return "hull_shade" if t == 0 else "hull"
    S.drum(b, (0, 0), R, RA, SKIRT, TOP, TIERS, colour, GAPS, 12, 15.0,
           collars=((SKIRT, TIERS[0][0], "safety", 0.08), (3.85, 3.91, "graphite_dark", 0.025), (5.21, 5.27, "graphite_dark", 0.025),
                    (6.57, 6.63, "graphite_dark", 0.025), (TIERS[-1][1], TOP, "safety", 0.06)),
           far_bands=((SKIRT, 2.55, "safety"), (5.27, 6.57, "violet"), (7.83, TOP, "safety")))
    # violet glow bands in the violet panels: one per level (static, the marks show the level)
    for k in range(0, 12, 3):
        a0 = 15 + 30 * k
        for p0, p1 in S.free(a0 - 26, a0 - 4, GAPS):
            arc(b, RA - 0.004, RA + 0.008, p0, p1, 5.9, 5.96, "glow_violet", lv=0)
    # vent louvres on the second tier at the back and the sides
    for a in (90, 150, 210, 270):
        g = surf(p, a, RA)
        g.plate(cut_rect(-0.24, 0.24, 4.3, 4.72, 0.05), -0.01, 0.012, "graphite_dark", 0, lv=1)
        g.louvre((-0.2, 0.2), (4.34, 4.68), (0.0, 0.03), 5, lv=0)
    shoulder(r, p)
    S.gauge_column(r, p, GAUGE_A, R, RA, 0, 2.6, 1.1, 0.95, 4)
    # dial and material sign on the front
    a, y = 30, 4.45
    f = surf(p, a, RA)
    f.plate(cut_rect(-0.3, 0.3, y - 0.33, y + 0.31, 0.1), -0.02, 0.08, "hull", 0.015, lv=1)
    f.plate(cut_rect(-0.27, 0.27, y - 0.3, y + 0.28, 0.08), 0.08, 0.09, "graphite_dark", 0, lv=1)
    L.gauge(r, p, tuple(Vector(at(a, RA + 0.1, y))), 0.2, "Zeiger", "fill", -240, "fill dial needle: empty = up left, full = right", axis=normal(a))
    f.span((-0.16, 0.16), (y - 0.27, y - 0.23), (0.09, 0.1), "glow_violet", 0, lv=0)
    a, y = -30, 6.0
    f = surf(p, a, RA + 0.01)
    f.plate(cut_rect(-0.36, 0.36, y - 0.4, y + 0.4, 0.1), 0.0, 0.03, "graphite_dark", 0.008, lv=1)
    # one big hexagon (one material) with a ring of small cells
    hx = [(0.24 * math.cos(math.radians(60 * h + 30)), y + 0.24 * math.sin(math.radians(60 * h + 30))) for h in range(6)]
    f.plate(hx, 0.02, 0.04, "violet", 0, lv=1)
    hx = [(0.15 * math.cos(math.radians(60 * h + 30)), y + 0.15 * math.sin(math.radians(60 * h + 30))) for h in range(6)]
    f.plate(hx, 0.04, 0.05, "glow_violet", 0, lv=0)
    f.span((-0.3, 0.3), (y - 0.36, y - 0.32), (0.02, 0.035), "safety", 0, lv=0)
    f.span((-0.3, 0.3), (y + 0.32, y + 0.36), (0.02, 0.035), "safety", 0, lv=0)
    # sensor line and cable riser
    for a, c in ((60, "hose"), (-70, "safety")):
        b.tube(at(a, RA + 0.05, SKIRT + 0.1), at(a, RA + 0.05, TOP - 0.1), 0.025, c, 8, lv=0)
        for y in (3.2, 4.6, 6.0, 7.3):
            b.box(at(a, RA + 0.03, y), (0.07, 0.06, 0.07), "graphite", rot=(0, a, 0), bevel=0, lv=0)
    hatch(r, p)
    return p


def shoulder(r, p):
    b = Pen(p)
    b.lathe((0, TOP, 0), Y, [(0, 0), (RA + 0.02, 0), (RA, 0.06), (1.44, 0.2), (DECK_R + 0.06, 0.36), (DECK_R, DECK - TOP), (0, DECK - TOP)], "hull", 48, lv=2)
    for k in range(12):
        a = k * 30
        f = Pen(p, bone_frame(at(a, 0, TOP), normal(a), Y, tangent(a)))
        f.plate([(DECK_R, DECK - TOP), (DECK_R + 0.06, 0.36), (1.44, 0.2), (RA, 0.06), (RA + 0.02, 0.0), (RA + 0.02, 0.04), (1.47, 0.23),
                 (DECK_R + 0.09, 0.39), (DECK_R + 0.02, DECK - TOP + 0.02)], -0.025, 0.025, "graphite", 0.0, lv=1)
    b.ring((0, TOP + 0.13, 0), Y, 1.48, 1.52, 0, 0.03, "glow_violet", 48, 0, lv=1)
    for k in range(24):
        a = 7.5 + 15 * k
        b.screw(at(a, RA + 0.06, TOP - 0.07), normal(a), 0.02)
    b.lathe((0, DECK - 0.02, 0), Y, [(0, 0), (DECK_R - 0.02, 0), (DECK_R - 0.02, 0.04), (0, 0.04)], "deck", 40, lv=1)
    for k in range(20):
        a0 = k * 18
        arc(b, DECK_R - 0.14, DECK_R - 0.04, a0 + 1, a0 + 9, DECK + 0.02, DECK + 0.026, "hazard", lv=0)
        arc(b, DECK_R - 0.14, DECK_R - 0.04, a0 + 9, a0 + 17, DECK + 0.02, DECK + 0.026, "graphite_dark", lv=0)


def hatch(r, p):
    a, y0, y1 = -150, 2.75, 3.55
    f = surf(p, a, RA)
    f.plate(cut_rect(-0.3, 0.3, y0 - 0.05, y1 + 0.05, 0.1), -0.06, 0.05, "graphite", 0.012, lv=1)
    f.plate(cut_rect(-0.26, 0.26, y0 - 0.01, y1 + 0.01, 0.08), 0.05, 0.06, "graphite_dark", 0, lv=0)
    hinge = surf(p, a, RA).at((-0.27, (y0 + y1) / 2, 0.07))
    for v in (y0 + 0.1, y1 - 0.1):
        f.tube((-0.28, v - 0.05, 0.07), (-0.28, v + 0.05, 0.07), 0.025, "chrome", 8, lv=0)
    part = r.moving("Wartungsluke", tuple(hinge), p, "Turn", Y, -100, "door", "maintenance hatch on the back swings open on its side hinge")
    q = surf(part, a, RA)
    q.plate(cut_rect(-0.25, 0.25, y0, y1, 0.08), 0.06, 0.1, "hull", 0.012, lv=1)
    q.plate(cut_rect(-0.19, 0.19, y0 + 0.06, y1 - 0.06, 0.05), 0.1, 0.11, "violet", 0, lv=0)
    q.span((0.12, 0.2), (y0 + 0.32, y0 + 0.44), (0.1, 0.14), "safety", 0.005, lv=0)
    q.hazard((0.0, y1 - 0.12, 0.11), (0.32, 0.08, 0.006), 3, lv=0)


# ------------------------------------------------------------------ roof deck
def roof(r, silo_part):
    p = r.part("Trichter", parent=silo_part)
    S.funnel(r, p, (0, 0), DECK + 0.02, PORT_IN_Y, scale=0.72)
    b = Pen(silo_part)
    S.round_rail(b, DECK_R - 0.06, DECK, -150, 150, height=0.3)
    # beacon on the front right
    x, _, z = at(55, 0.92)
    b.lathe((x, DECK, z), Y, [(0.13, 0), (0.13, 0.03), (0.1, 0.05), (0.08, 0.1), (0.1, 0.12)], "safety", 16, lv=1)
    part = r.moving("Warnleuchte", (x, DECK + 0.12, z), silo_part, "Spin", Y, 220, "working", "warning beacon reflector turns while the silo works")
    q = Pen(part)
    q.lathe((x, DECK + 0.12, z), Y, [(0.085, 0), (0.09, 0.12), (0.05, 0.16), (0, 0.17)], "glow_amber", 14, lv=1)
    arcp = [(0.07 * math.cos(math.radians(a)), 0.07 * math.sin(math.radians(a))) for a in range(-70, 71, 20)]
    arcp += [(0.056 * math.cos(math.radians(a)), 0.056 * math.sin(math.radians(a))) for a in range(70, -71, -20)]
    Pen(part, Matrix.Translation((x, DECK + 0.14, z)) @ PLAN).plate(arcp, 0.0, 0.1, "chrome", 0, lv=1)
    # two vent fans
    for i, a in enumerate((-60, 125)):
        x, _, z = at(a, 0.92)
        b.lathe((x, DECK, z), Y, [(0.17, 0), (0.17, 0.16), (0.155, 0.18), (0.14, 0.18), (0.14, 0.05), (0, 0.05)], "graphite", 20, lv=1)
        b.ring((x, DECK + 0.07, z), Y, 0.168, 0.18, 0, 0.04, "safety", 20, 0, lv=0)
        fan = r.moving(f"Luefter{i}", (x, DECK + 0.12, z), silo_part, "Spin", Y, 280 if i else -280, "power", "vent fan in the roof deck")
        Pen(fan).fan((x, DECK + 0.12, z), Y, 0.13, 5, color="graphite_dark", tip="safety", depth=0.03, lv=1)
        for k in range(4):
            b.box((x, DECK + 0.17, z - 0.09 + k * 0.06), (0.26, 0.012, 0.014), "chrome", bevel=0, lv=0)


def ladder(silo_part):
    b = Pen(silo_part)
    z = -1.72
    S.ladder(b, 0.0, z, -RA + 0.02, FL, DECK + 0.2, cage_from=2.6, colour="safety", wall_from=SKIRT + 0.3)
    for s in (-1, 1):
        x = s * 0.22
        b.hose([(x, DECK + 0.2, z), (x, DECK + 0.32, z + 0.06), (x, DECK + 0.3, -1.3), (x, DECK + 0.02, -1.12)], 0.026, "safety", 0.1, 8, lv=1)
        # stand-offs to the back brace below the drum
        b.tube((x, 1.1, z), (x, 1.1, -LEG - 0.06), 0.018, "graphite", 6, chamfer=0, lv=0)


# ------------------------------------------------------------------ front: console, lamp, marks
def front(r, under):
    L.console(r, under, 0.0, CONSOLE_Z, 1.0, 0.95, "the silo turns as a hologram over the desk", "violet", (0.0, 1.05, CONSOLE_Z + 0.1), holo="glow_violet")
    b = Pen(under)
    # sign plate with the level marks on the front brace
    b.box((0.0, 1.98, LEG + 0.09), (1.1, 0.4, 0.04), "graphite", bevel=0.01, lv=1)
    b.box((0.0, 2.2, LEG + 0.1), (1.14, 0.04, 0.06), "safety", bevel=0.0, lv=0)
    L.marks(r, under, (-0.3, 1.98, LEG + 0.135), LEVELS)
    L.lamp(r, under, LAMP, post_from=FL)
    b.hose([(0.32, FL + 0.02, 1.5), (0.5, FL + 0.02, 1.2), (0.42, FL + 0.02, 0.6), (0.42, OUT_Y - 0.15, 0.48)], 0.03, "hose", 0.12, 7, lv=0)
    # junction box at the back right foot
    c = (1.55, FL, -1.55)
    b.box((c[0], FL + 0.24, c[2]), (0.3, 0.48, 0.3), "hull", rot=(0, 45, 0), bevel=0.03, lv=1)
    b.box((c[0], FL + 0.5, c[2]), (0.34, 0.05, 0.34), "safety", rot=(0, 45, 0), bevel=0.01, lv=1)
    b.hose([(c[0] - 0.1, FL + 0.38, c[2] + 0.1), (1.25, FL + 0.38, -1.25), (LEG + 0.14, 0.9, -LEG - 0.14)], 0.035, "hose", 0.1, 8, lv=0)


# ------------------------------------------------------------------ build
def build(r):
    under = base(r)
    screw_housing(r, under)
    s = silo(r)
    roof(r, s)
    ladder(s)
    front(r, under)
    outlet_b(r)
    colliders(r)


def colliders(r):
    r.collider("Sockel", (0, FL / 2, 0), (3.9, FL, 3.9))
    r.collider("Unterbau", (0, (FL + SKIRT) / 2, 0), (2.62, SKIRT - FL, 2.62))
    r.collider("Silo", (0, (SKIRT + DECK) / 2, 0), (3.24, DECK - SKIRT, 3.24))
    r.collider("Dach", (0, DECK + 0.3, 0), (2.5, 0.6, 2.5))
    r.collider("AuslassA", (1.78, 1.07, 0), (0.52, 1.66, 0.84))
    r.collider("AuslassB", (-1.78, 1.07, 0), (0.52, 1.66, 0.84))
    r.collider("Pult", (0.0, 0.72, CONSOLE_Z - 0.18), (1.12, 0.96, 0.56))
    r.collider("Lampe", (LAMP[0], 1.2, LAMP[2]), (0.34, 2.0, 0.34))
    r.collider("Leiter", (0.0, (FL + DECK) / 2 + 0.1, -1.72), (0.66, DECK - FL + 0.2, 0.7))
    r.collider("Kasten", (1.55, FL + 0.27, -1.55), (0.46, 0.54, 0.46))
