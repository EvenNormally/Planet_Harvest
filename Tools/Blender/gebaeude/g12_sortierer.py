"""g12 Sortierer (Building_Sorter): 4 x 4 m, splits one chain into the outlets A, B and C (ENTSCHEIDUNGEN.md #238).

Unity space, metres, +z = operating side, origin = footprint centre at the foot. Replaces Tools/Blender/logistics/l02_sortierer
(same file name, footprint, ports, code-driven parts). The incoming beam ends above the inlet lens on top (Port_In); the
material falls through the hopper into the sorting chamber. Through its window band one sees the selector head (Waehlkopf)
turn its chute to the outlet that hands out. Three spouts with knife gates (Klappe0..2, lifted while open) and turning beam
lenses lead to the ports: A on -x (orange), B on -z (cyan), C on +x (green), matching Buildings/BuildingModels.OutletColor.

Code-driven parts (LogisticsRig, see g_hilfe_logistik): Waehlkopf (yaw about y, rest = A, B = -90, C = 180), Klappe0..2
(slide +y by RIG["gate"]), Warnleuchte (spin y), Fuellstand (scale y), Zeiger0 (+120 empty .. -120 full about z).
Every other moving part is declared with r.moving(...) for the motion table.
"""
import math

from mathutils import Matrix, Vector

from gebaeude_kit import Pen, X, Y, Z, axis_frame, bone_frame, cut_rect
import g_hilfe_logistik as L
from g_hilfe_logistik import coded, plan, polar, sector

NAME = "Building_Sorter"
DESCRIPTION = ("Sortierer 4 x 4 m: Einlasslinse und Trichter oben, Sortierkammer mit Fensterband und drehbarem Waehlkopf, drei "
               "Auslaesse mit Messerschiebern (Klappe0..2) und Strahllinsen zu Port_Out_A (-x), Port_Out_B (-z), Port_Out_C (+x), "
               "Scannerring, Probenkarussell, Pult mit Hologramm. Bewegte Teile siehe moving, Code-Teile siehe logistics_rig.")
SIZE = 4.2
FOOTPRINT = (4.0, 4.0)
HEIGHT = 3.8
LEVELS = 1
PARTS = ("Waehlkopf", "Klappe0", "Klappe1", "Klappe2", "Fuellstand", "Zeiger0", "Warnleuchte")
ANCHORS = ("Port_In", "Port_Out_A", "Port_Out_B", "Port_Out_C")
NO_PORT = True
RIG = {"gate": 0.32, "clamp": 0.0, "arm": 0.0, "flap": 0.0}
AO_REACH = 0.3

DECK = 0.24
BASE_R = 1.26              # base drum
LOW = (0.8, 1.22)          # lower chamber ring (the spouts leave it)
BAND = (1.22, 1.82)        # window band, the head turns inside
UP = (1.82, 2.3)           # upper chamber with the scanner ring
CH_R = 1.1
HEAD = (0.0, 1.45, 0.0)    # pivot of the selector head (as before)
SPOUT_Y = 1.0
GATE_R = 1.35              # radial place of the knife gates (pivot of Klappe i, as before)
LENS_R = 1.9               # face of the outlet lenses
# outlet: angle (degrees from +x towards +z), colour, port, pips
OUTLETS = ((180, "outlet_a", "Port_Out_A", 1), (270, "outlet_b", "Port_Out_B", 2), (0, "outlet_c", "Port_Out_C", 3))
CAROUSEL = (-1.45, -1.45)
MAST = (1.65, -1.65)

CLEAR = (
    ("beam into the inlet lens", (-0.2, 3.66, -0.2), (0.2, 4.6, 0.2), ()),
    ("beam out of A", (-2.4, 0.9, -0.08), (-1.92, 1.1, 0.08), ()),
    ("beam out of B", (-0.08, 0.9, -2.4), (0.08, 1.1, -1.92), ()),
    ("beam out of C", (1.92, 0.9, -0.08), (2.4, 1.1, 0.08), ()),
    ("place in front of the console", (-0.6, DECK + 0.05, 2.05), (0.6, 2.0, 2.6), ()),
)
# The hologram is light, not a body.
UNCOVERED_OK = ("Hologramm",)

VIEWS = (
    ("vorne", (-5.2, 3.3, 6.6), (0.0, 1.55, 0.2), 36, (1.55, 0, 2.75, 205)),
    ("hinten", (5.6, 3.9, -6.2), (0.0, 1.55, -0.1), 36, (-2.4, 0, -2.3, 30)),
    ("oben", (-2.6, 10.5, 4.4), (0.0, 1.2, 0.0), 56, None),
    ("nah", (-3.3, 2.15, 2.0), (-0.95, 1.35, -0.1), 38, None),
    ("seite", (7.2, 2.6, 1.2), (0.0, 1.6, 0.0), 34, (2.6, 0, 1.4, 250)),
)
WORK_VIEWS = (("vorne", (-5.2, 3.3, 6.6), (0.0, 1.55, 0.2), 36, (1.55, 0, 2.75, 205)),)
WORK = {"power": 1, "working": 1, "progress": 0.5, "swing": 0.7, "fill": 0.6}
WORK_SECONDS = 1.1


def d2(a):
    return math.cos(math.radians(a)), math.sin(math.radians(a))


# ------------------------------------------------------------------ chamber
def chamber(r, b):
    p = Pen(b)
    # base drum with armour between ribs, orange collar
    p.lathe((0, DECK, 0), Y, [(0, 0), (1.36, 0), (1.36, 0.05), (BASE_R + 0.02, 0.08), (BASE_R, 0.1), (BASE_R, 0.46), (BASE_R - 0.06, 0.5),
                              (CH_R + 0.02, 0.5), (0, 0.5)], "sort_dark", 64, lv=2)
    p.ring((0, DECK, 0), Y, 1.3, 1.37, 0.0, 0.06, "graphite", 64, 0.01, lv=1)
    for k in range(8):
        a0 = 22.5 + 45 * k
        sector(b, BASE_R - 0.02, BASE_R + 0.035, a0 + 4, a0 + 41, DECK + 0.1, DECK + 0.44, "hull" if k % 2 else "hull_shade", 0.012, lv=1)
        sector(b, BASE_R - 0.02, BASE_R + 0.05, a0 - 1.5, a0 + 1.5, DECK + 0.06, DECK + 0.48, "graphite", 0.0, lv=1)
        x, z = d2(a0)
        p.screw((x * (BASE_R + 0.05), DECK + 0.38, z * (BASE_R + 0.05)), (x, 0, z), 0.02)
        p.screw((x * (BASE_R + 0.05), DECK + 0.16, z * (BASE_R + 0.05)), (x, 0, z), 0.02)
    # light dashes on the armour between the spouts
    for a in (45, 135, 225, 315):
        x, z = d2(a)
        f = Pen(b, L.radial_frame((x * (BASE_R + 0.035), 0, z * (BASE_R + 0.035)), (x, 0, z)))
        f.span((-0.22, 0.22), (DECK + 0.25, DECK + 0.29), (-0.01, 0.012), "glow_violet", 0, lv=0)
    p.ring((0, 0.74, 0), Y, CH_R - 0.02, 1.3, 0.0, 0.07, "safety", 64, 0.01, lv=1)
    for k in range(24):
        if min(abs(((7.5 + 15 * k) - a + 180) % 360 - 180) for a, *_ in OUTLETS) < 14:
            continue
        x, z = d2(7.5 + 15 * k)
        p.screw((x * 1.22, 0.81, z * 1.22), Y, 0.018)
    # lower chamber ring, window band, upper chamber
    p.lathe((0, LOW[0], 0), Y, [(CH_R, 0.0), (CH_R, LOW[1] - LOW[0] - 0.03), (CH_R - 0.03, LOW[1] - LOW[0]), (0, LOW[1] - LOW[0])], "sort", 64, lv=2)
    for k in range(8):
        a0 = 22.5 + 45 * k
        if k % 2 == 0:
            sector(b, CH_R - 0.02, CH_R + 0.03, a0 + 6, a0 + 39, LOW[0] + 0.08, LOW[1] - 0.08, "sort_light", 0.0, lv=0)
    # floor of the chamber: throats over the outlets, bearing of the head
    p.ring((0, BAND[0], 0), Y, 0.1, 0.2, 0.0, 0.05, "graphite", 20, 0, lv=1)
    for a, colour, _, _ in OUTLETS:
        x, z = d2(a)
        c = (x * 0.8, BAND[0], z * 0.8)
        p.ring(c, Y, 0.17, 0.215, 0.0, 0.014, colour, 20, 0, lv=1)
        p.lathe(c, Y, [(0, 0.004), (0.17, 0.004)], "graphite_dark", 20, lv=1)
    for a in (45, 135, 225, 315):
        x, z = d2(a)
        f = Pen(b, bone_frame((0, 0, 0), (x, 0, z), Y, (-z, 0, x)))
        f.plate([(0.42, BAND[0]), (0.86, BAND[0]), (0.86, BAND[0] + 0.03), (0.5, BAND[0] + 0.045)], -0.02, 0.02, "graphite", 0.0, lv=0)
        f.box((0.66, BAND[0] + 0.036, 0), (0.24, 0.012, 0.012), "glow_violet", bevel=0, lv=0)
    # sill and lintel of the window band, eight posts with light strips
    p.ring((0, BAND[0], 0), Y, CH_R - 0.06, CH_R + 0.05, 0.0, 0.07, "graphite", 64, 0.006, lv=1)
    p.ring((0, BAND[1] - 0.07, 0), Y, CH_R - 0.06, CH_R + 0.05, 0.0, 0.07, "graphite", 64, 0.006, lv=1)
    for k in range(8):
        a = 22.5 + 45 * k
        x, z = d2(a)
        f = Pen(b, L.radial_frame((x * (CH_R - 0.02), 0, z * (CH_R - 0.02)), (x, 0, z)))
        f.plate(cut_rect(-0.085, 0.085, BAND[0] + 0.06, BAND[1] - 0.06, 0.0), -0.04, 0.07, "graphite", 0.012, lv=1)
        f.span((-0.025, 0.025), (BAND[0] + 0.14, BAND[1] - 0.14), (0.06, 0.085), "glow_violet", 0, lv=0)
        f.screw((0, BAND[0] + 0.1, 0.07), Z, 0.016)
        f.screw((0, BAND[1] - 0.1, 0.07), Z, 0.016)
    # inner back of each window: thin glints at the posts read as glass edges
    p.lathe((0, UP[0], 0), Y, [(0, 0), (CH_R, 0), (CH_R + 0.02, 0.03), (CH_R + 0.02, UP[1] - UP[0] - 0.06), (CH_R - 0.05, UP[1] - UP[0]),
                               (0, UP[1] - UP[0])], "sort", 64, lv=2)
    for k in range(8):
        a0 = 22.5 + 45 * k
        sector(b, CH_R, CH_R + 0.05, a0 + 3, a0 + 42, UP[0] + 0.06, UP[0] + 0.2, "hull" if k % 2 else "hull_shade", 0.0, lv=1)
        sector(b, CH_R, CH_R + 0.05, a0 + 3, a0 + 42, UP[1] - 0.14, UP[1] - 0.05, "hull_shade" if k % 2 else "hull", 0.0, lv=1)
    p.ring((0, UP[0] + 0.26, 0), Y, CH_R - 0.01, CH_R + 0.06, 0.0, 0.04, "graphite", 64, 0, lv=1)       # rail of the scanner ring
    # inlet pipe down to the head
    p.tube((0, UP[0] + 0.02, 0), (0, 1.7, 0), 0.14, "graphite", 16, lv=1)
    p.ring((0, 1.7, 0), Y, 0.1, 0.165, 0.0, 0.05, "safety", 16, 0, lv=0)
    # shoulder and neck
    p.lathe((0, UP[1], 0), Y, [(CH_R - 0.05, 0), (0.95, 0.12), (0.62, 0.2), (0.44, 0.22), (0, 0.22)], "sort_dark", 64, lv=2)
    p.ring((0, UP[1] + 0.2, 0), Y, 0.4, 0.5, 0.0, 0.05, "safety", 28, 0, lv=1)
    for k in range(6):
        a = 30 + 60 * k
        x, z = d2(a)
        f = Pen(b, L.radial_frame((x * 0.8, 0, z * 0.8), (x, 0, z)))
        f.box((0, UP[1] + 0.1, 0.0), (0.07, 0.16, 0.42), "graphite", bevel=0.0, lv=0)


def hopper(r, b):
    p = Pen(b)
    y0 = UP[1] + 0.2

    def cone(z):
        return 0.42 + 0.56 * z / 0.6
    p.lathe((0, y0, 0), Y, [(0, 0), (0.42, 0), (cone(0.3), 0.3)], "sort", 56, lv=2)
    p.lathe((0, y0, 0), Y, [(cone(0.3), 0.3), (0.98, 0.6), (1.03, 0.66), (1.0, 0.72), (0.93, 0.72)], "hull", 56, lv=2)
    p.lathe((0, y0, 0), Y, [(0.93, 0.72), (0.36, 0.12), (0, 0.12)], "sort_dark", 56, lv=2)
    # proud bands on the cone: orange at the seam, graphite under the lip
    for z0, z1, colour in ((0.27, 0.33, "safety"), (0.52, 0.58, "graphite")):
        p.lathe((0, y0, 0), Y, [(cone(z0) - 0.004, z0), (cone(z0) + 0.016, z0 + 0.008), (cone(z1) + 0.016, z1 - 0.008), (cone(z1) - 0.004, z1)], colour, 56, lv=1)
    p.ring((0, y0 + 0.72, 0), Y, 0.94, 0.995, 0.0, 0.016, "glow_cyan", 56, 0, lv=1)
    p.ring((0, y0 + 0.125, 0), Y, 0.3, 0.38, 0.0, 0.012, "glow_cyan", 24, 0, lv=0)
    for k in range(12):
        x, z = d2(15 + 30 * k)
        p.screw((x * 1.015, y0 + 0.69, z * 1.015), (x * 0.7, 0.7, z * 0.7), 0.02)
    # the inner funnel: guide ribs down to the throat
    for k in range(6):
        x, z = d2(30 + 60 * k)
        f = Pen(b, bone_frame((0, 0, 0), (x, 0, z), Y, (-z, 0, x)))
        f.plate([(0.4, y0 + 0.13), (0.46, y0 + 0.13), (0.9, y0 + 0.69), (0.84, y0 + 0.69)], -0.018, 0.018, "graphite", 0.0, lv=0)
    for k in range(6):
        a = 60 * k
        x, z = d2(a)
        f = Pen(b, bone_frame((0, 0, 0), (x, 0, z), Y, (-z, 0, x)))
        f.plate([(0.44, y0 + 0.02), (0.62, y0 + 0.02), (1.06, y0 + 0.58), (1.0, y0 + 0.6)], -0.03, 0.03, "graphite", 0.0, lv=1)
    for k in range(6):
        a = 60 * k
        x, z = d2(a)
        for zz in (0.36, 0.5):
            p.screw((x * (cone(zz) + 0.045), y0 + zz, z * (cone(zz) + 0.045)), (x * 0.7, -0.7, z * 0.7), 0.016)
    # distributor star in the throat: spreads the falling material while it runs
    star = r.moving("Verteilerstern", (0, y0 + 0.14, 0), b, "Spin", Y, 160, "working", "distributor star in the hopper throat turns while material falls in")
    q = Pen(star)
    q.lathe((0, y0 + 0.14, 0), Y, [(0, 0), (0.09, 0.0), (0.09, 0.04), (0.06, 0.09), (0.02, 0.12), (0, 0.12)], "safety", 16, lv=1)
    q.ring((0, y0 + 0.17, 0), Y, 0.088, 0.1, 0.0, 0.02, "glow_cyan", 16, 0, lv=0)
    for k in range(6):
        a = 60 * k + 15
        x, z = d2(a)
        f = Pen(star, bone_frame((0, 0, 0), (x, 0, z), Y, (-z, 0, x)))
        f.plate([(0.08, y0 + 0.145), (0.3, y0 + 0.145), (0.3, y0 + 0.17), (0.25, y0 + 0.2), (0.08, y0 + 0.21)], -0.014, 0.014, "hull", 0.0, lv=1)
    # feed lines from the upper chamber up the shoulder
    for a, colour in ((120, "safety"), (300, "chrome")):
        x, z = d2(a)
        p.hose([(x * 1.08, UP[1] - 0.1, z * 1.08), (x * 1.08, UP[1] + 0.06, z * 1.08), (x * 0.72, y0 + 0.1, z * 0.72), (x * 0.6, y0 + 0.2, z * 0.6)],
               0.035, colour, 0.1, 8, lv=0)
        p.ring((x * 1.08, UP[1] - 0.06, z * 1.08), Y, 0.034, 0.055, 0.0, 0.04, "graphite", 10, 0, lv=0)
    # crown with the inlet lens (Port_In above it)
    top = y0 + 0.72
    lens_c = (0.0, 3.62, 0.0)
    for k in range(3):
        a = 90 + 120 * k
        x, z = d2(a)
        p.tube((x * 0.98, top - 0.02, z * 0.98), (x * 0.36, lens_c[1] - 0.12, z * 0.36), 0.035, "graphite", 8, lv=1)
        p.box((x * 0.98, top + 0.01, z * 0.98), (0.12, 0.05, 0.12), "safety", rot=(0, -a, 0), bevel=0.0, lv=0)
    L.lens(r, b, "Einlasslinse", lens_c, Y, 0.3, "sort", "working", 90, "inlet lens turns while the incoming beam delivers", glow="glow_cyan", closed=False)
    r.anchor("Port_In", (0, HEIGHT + 0.6, 0), b)


# ------------------------------------------------------------------ selector head
def head(r, b):
    w = coded(r, "Waehlkopf", HEAD, b)
    q = Pen(w)
    hx, hy, hz = HEAD
    q.tube((0, BAND[0] + 0.03, 0), (0, 1.37, 0), 0.085, "chrome", 12, lv=1)
    q.lathe((0, 1.36, 0), Y, [(0, 0), (0.28, 0), (0.32, 0.03), (0.32, 0.2), (0.29, 0.24), (0.2, 0.24), (0.18, 0.22), (0.12, 0.22), (0, 0.18)], "safety", 28, lv=2)
    q.ring((0, 1.42, 0), Y, 0.315, 0.335, 0.0, 0.06, "graphite", 28, 0, lv=0)
    # chute towards outlet A (-x), sloping down
    o = Vector((-0.26, 1.56, 0))
    d = Vector((-0.94, -0.33, 0)).normalized()
    up = Vector((0, 0, 1)).cross(d).normalized()
    if up.y < 0:
        up = -up
    f = Pen(w, bone_frame(tuple(o), d, up, Z))
    length = 0.7
    f.box((length / 2, -0.02, 0), (length, 0.04, 0.34), "graphite", bevel=0.0, lv=2)
    for s in (-1, 1):
        f.plate([(0.0, -0.03), (length, -0.03), (length + 0.02, 0.125), (length - 0.03, 0.17), (0.06, 0.17), (0.0, 0.16)], *sorted((s * 0.17, s * 0.205)), "safety", 0.0, lv=1)
        f.box((length * 0.5, 0.06, s * 0.21), (length * 0.6, 0.03, 0.012), "glow_cyan", bevel=0, lv=0)
    f.box((length / 2, 0.003, 0), (length * 0.8, 0.008, 0.08), "glow_cyan", bevel=0, lv=0)
    f.box((length - 0.02, 0.03, 0), (0.04, 0.1, 0.36), "safety_dark", bevel=0.0, lv=1)
    # counterweight with the sensor eye
    q.box((0.43, 1.48, 0), (0.3, 0.18, 0.3), "graphite", bevel=0.03, lv=1)
    q.box((0.43, 1.575, 0), (0.24, 0.02, 0.24), "sort", bevel=0.0, lv=0)
    q.box((0.585, 1.48, 0), (0.02, 0.06, 0.2), "glow_violet", bevel=0, lv=0)
    q.tube((0.32, 1.6, 0.0), (0.32, 1.66, 0.0), 0.04, "graphite_dark", 10, lv=0)
    q.lathe((0.32, 1.66, 0.0), Y, [(0.04, 0), (0.03, 0.02), (0, 0.025)], "glow_cyan", 10, lv=0)
    # deflector at the end of the chute
    tip = o + d * length
    flap = r.moving("Weiche", tuple(tip + up * 0.125), w, "Turn", Z, 22, "working", "deflector at the chute's end dips while material runs")
    g = Pen(flap, bone_frame(tuple(tip + up * 0.125), d, up, Z))
    g.tube((0, 0, -0.166), (0, 0, 0.166), 0.02, "iron", 8, lv=0)
    g.plate([(0.035, -0.02), (0.08, -0.045), (0.098, -0.1), (0.07, -0.11), (0.05, -0.06), (0.035, -0.04)], -0.16, 0.16, "outlet_a", 0.0, lv=1)
    for z_ in (-0.1, 0.1):
        g.box((0.022, -0.015, z_), (0.04, 0.03, 0.03), "iron", bevel=0, lv=0)
    # ring on the hub: turns against the head around the inlet
    ring = r.moving("Kopfring", (0, 1.603, 0), w, "Spin", Y, -120, "working", "light ring on the head turns against it while material runs")
    k = Pen(ring)
    k.ring((0, 1.603, 0), Y, 0.135, 0.28, 0.0, 0.035, "graphite", 24, 0, lv=1)
    for i in range(6):
        a = 60 * i
        x, z = d2(a)
        k.box((x * 0.21, 1.64, z * 0.21), (0.06, 0.012, 0.1), "glow_cyan" if i % 2 else "glow_violet", rot=(0, -a, 0), bevel=0, lv=0)


# ------------------------------------------------------------------ outlets
def outlet(r, b, i, a, colour, port, count):
    x, z = d2(a)
    D = Vector((x, 0, z))
    T = Vector((-z, 0, x))
    y = SPOUT_Y
    p = Pen(b)
    # inner pipe, valve body, outer pipe
    p.tube(tuple(D * 1.02 + Vector((0, y, 0))), tuple(D * 1.27 + Vector((0, y, 0))), 0.17, "sort_dark", 20, lv=2)
    p.ring(tuple(D * 1.2 + Vector((0, y, 0))), D, 0.165, 0.215, 0.0, 0.06, "graphite", 20, 0, lv=1)
    p.tube(tuple(D * 1.43 + Vector((0, y, 0))), tuple(D * 1.74 + Vector((0, y, 0))), 0.17, "sort_dark", 20, lv=2)
    p.ring(tuple(D * 1.43 + Vector((0, y, 0))), D, 0.165, 0.215, 0.0, 0.06, "graphite", 20, 0, lv=1)
    p.ring(tuple(D * 1.56 + Vector((0, y, 0))), D, 0.168, 0.19, 0.0, 0.05, colour, 20, 0, lv=0)
    m = axis_frame(tuple(D * 1.49 + Vector((0, y, 0))), D)
    m2 = axis_frame(tuple(D * 1.26 + Vector((0, y, 0))), D)
    for k in range(8):
        ang = 2 * math.pi * (k + 0.5) / 8
        for mm, dz in ((m, 0.0), (m2, 0.0)):
            pos = mm @ Vector((math.cos(ang) * 0.19, math.sin(ang) * 0.19, dz))
            p.screw(tuple(pos), tuple(D if mm is m else -D), 0.016)
    f = Pen(b, bone_frame((0, 0, 0), T, Y, D))                    # u = tangent, v = up, w = radial
    for w0, w1 in ((1.27, 1.315), (1.385, 1.43)):
        f.span((-0.3, 0.3), (0.7, 1.24), (w0, w1), "graphite", 0.012, lv=2)
        f.span((-0.2, 0.2), (1.12, 1.16), (w0 - 0.004, w1 + 0.004), colour, 0.0, lv=0)
    for s in (-1, 1):
        f.span((s * 0.27, s * 0.33), (0.7, 1.24), (1.315, 1.385), "graphite", 0.0, lv=1)
        # guides above the body (the one on the cylinder side is split: the gate's lug runs in the slot)
        if s < 0:
            f.span((s * 0.27, s * 0.33), (1.24, 1.84), (1.315, 1.385), "safety", 0.008, lv=1)
        else:
            for w0, w1 in ((1.315, 1.333), (1.367, 1.385)):
                f.span((0.27, 0.33), (1.24, 1.84), (w0, w1), "safety", 0.0, lv=1)
    f.span((-0.37, 0.37), (1.84, 1.9), (1.3, 1.4), "graphite", 0.01, lv=1)
    f.span((-0.3, 0.3), (0.66, 0.7), (1.26, 1.44), "graphite_dark", 0.0, lv=1)
    f.ring((0.4, 0.78, 1.35), Y, 0.03, 0.045, 0.0, 0.58, "chrome", 10, 0, lv=1)
    f.ring((0.4, 0.78, 1.35), Y, 0.0, 0.031, 0.0, 0.2, "graphite_dark", 10, 0, lv=0)
    f.ring((0.4, 0.78, 1.35), Y, 0.044, 0.06, 0.0, 0.05, "graphite", 10, 0, lv=0)
    f.ring((0.4, 1.3, 1.35), Y, 0.044, 0.06, 0.0, 0.06, colour, 10, 0, lv=0)
    f.box((0.37, 0.75, 1.35), (0.12, 0.05, 0.1), "graphite", bevel=0, lv=0)
    f.hose([(0.4, 0.84, 1.395), (0.4, 0.84, 1.5), (0.4, 0.4, 1.55), (0.25, 0.27, 1.55)], 0.016, "hose", 0.08, 6, lv=0)
    for s in (-1, 1):
        f.screw((s * 0.22, 0.78, 1.43), Z, 0.018)
        f.screw((s * 0.22, 1.18, 1.43), Z, 0.018)
    # knife gate (code: lifts by RIG["gate"] while its outlet hands out)
    gate = coded(r, f"Klappe{i}", tuple(D * GATE_R + Vector((0, 1.05, 0))), b)
    g = Pen(gate, bone_frame((0, 0, 0), T, Y, D))
    g.span((-0.26, 0.26), (0.74, 1.36), (1.322, 1.378), colour, 0.0, lv=2)
    g.span((-0.26, 0.26), (1.27, 1.36), (1.318, 1.382), "hazard", 0.0, lv=1)
    g.span((-0.24, 0.24), (1.29, 1.34), (1.316, 1.384), "graphite_dark", 0.0, lv=0)
    for k in range(5):
        g.span((-0.22 + k * 0.1, -0.2 + k * 0.1), (1.29, 1.34), (1.314, 1.386), "hazard", 0.0, lv=0)
    g.span((0.22, 0.43), (1.37, 1.42), (1.338, 1.362), "graphite", 0.0, lv=0)          # lug over the cylinder, runs in the guide slot
    g.span((0.2, 0.26), (1.3, 1.42), (1.33, 1.37), "graphite", 0.0, lv=0)
    g.tube((0.4, 1.0, 1.35), (0.4, 1.37, 1.35), 0.022, "chrome", 8, lv=0)
    g.lathe((0, 1.36, 1.35), Y, [(0.05, 0), (0.05, 0.03), (0, 0.04)], "graphite", 10, lv=0)
    # signal light on the yoke: turns while the sorter works
    c = D * GATE_R + Vector((0, 1.9, 0))
    p.lathe(tuple(c), Y, [(0.07, 0), (0.07, 0.03), (0, 0.035)], "graphite", 12, lv=0)
    sig = r.moving(f"Signalleuchte{i}", tuple(c + Vector((0, 0.035, 0))), b, "Spin", Y, 240, "working", "signal light on the gate yoke turns while the sorter works")
    s_ = Pen(sig)
    s_.lathe(tuple(c + Vector((0, 0.035, 0))), Y, [(0.05, 0), (0.052, 0.09), (0.03, 0.11), (0, 0.115)], L.GLOW_OF[colour], 10, lv=1)
    s_.box(tuple(c + Vector((0, 0.08, 0)) + T * 0.0 + D * 0.045), (0.06, 0.07, 0.01) if abs(z) > 0.5 else (0.01, 0.07, 0.06), "chrome", bevel=0, lv=0)
    # lens at the end, pips sign, support leg
    L.lens(r, b, f"Linse{i}", tuple(D * LENS_R + Vector((0, y, 0))), tuple(D), 0.22, colour, "working", 140,
           f"lens ring of outlet {'ABC'[i]} turns while the sorter works")
    L.pips(b, tuple(D * 1.62 + Vector((0, 1.48, 0))), tuple(D), count, colour)
    p.tube(tuple(D * 1.62 + Vector((0, 1.18, 0))), tuple(D * 1.62 + Vector((0, 1.3, 0))), 0.03, "graphite", 8, lv=0)
    p.tube(tuple(D * 1.6 + Vector((0, DECK, 0))), tuple(D * 1.6 + Vector((0, y - 0.15, 0))), 0.06, "graphite", 12, lv=1)
    f.span((-0.14, 0.14), (y - 0.2, y - 0.14), (1.5, 1.7), "graphite", 0.0, lv=1)
    f.span((-0.16, 0.16), (DECK, DECK + 0.04), (1.48, 1.72), "graphite_dark", 0.0, lv=1)
    r.anchor(port, tuple(D * 2.3 + Vector((0, y, 0))), b)


# ------------------------------------------------------------------ corners
def carousel(r, b):
    cx, cz = CAROUSEL
    p = Pen(b)
    p.lathe((cx, DECK, cz), Y, [(0, 0), (0.4, 0), (0.4, 0.06), (0.3, 0.12), (0.12, 0.14), (0, 0.14)], "graphite", 24, lv=2)
    p.ring((cx, DECK + 0.04, cz), Y, 0.395, 0.42, 0.0, 0.03, "hazard", 24, 0, lv=0)
    p.tube((cx, DECK + 0.1, cz), (cx, 2.42, cz), 0.07, "chrome", 12, lv=1)
    p.lathe((cx, 2.38, cz), Y, [(0.07, 0), (0.12, 0.02), (0.12, 0.06), (0, 0.08)], "graphite", 12, lv=1)
    part = r.moving("Probenkarussell", (cx, 0.384, cz), b, "Spin", Y, 25, "working", "sample carousel turns its canisters past the scanner while the sorter works")
    q = Pen(part)
    q.ring((cx, 0.384, cz), Y, 0.085, 0.13, 0.0, 1.26, "sort_dark", 14, 0.008, lv=1)
    colours = ("outlet_a", "sky", "outlet_c", "red", "hazard", "violet")
    for k, y in enumerate((0.42, 1.0)):
        q.ring((cx, y, cz), Y, 0.135, 0.4, 0.0, 0.045, "safety" if k == 0 else "hull", 6, 0, lv=1)
        q.ring((cx, y + 0.045, cz), Y, 0.36, 0.385, 0.0, 0.05, "graphite", 18, 0, lv=0)
        for j in range(6):
            a = 30 + 60 * j
            x, z = cx + 0.26 * math.cos(math.radians(a)), cz + 0.26 * math.sin(math.radians(a))
            q.lathe((x, y + 0.045, z), Y, [(0.065, 0), (0.065, 0.24), (0.045, 0.27), (0.045, 0.3), (0, 0.3)], colours[(j + k) % 6], 10, lv=0)
            q.ring((x, y + 0.2, z), Y, 0.064, 0.072, 0.0, 0.025, "chrome", 10, 0, lv=0)
    q.lathe((cx, 1.6, cz), Y, [(0.13, 0), (0.24, 0.03), (0.24, 0.07), (0.13, 0.09), (0.13, 0)], "sort", 18, lv=1)
    q.ring((cx, 1.65, cz), Y, 0.24, 0.255, 0.0, 0.02, "glow_violet", 18, 0, lv=0)
    for j in range(3):
        a = 60 * j * 2
        x, z = cx + 0.36 * math.cos(math.radians(a)), cz + 0.36 * math.sin(math.radians(a))
        q.tube((x, 0.46, z), (x, 1.0, z), 0.015, "iron", 6, chamfer=0, lv=0)
    # sample probe: an arm off the column reaches over the upper canisters and dips its needle in and out
    p.ring((cx, 1.96, cz), Y, 0.068, 0.11, 0.0, 0.12, "graphite", 14, 0.006, lv=1)
    d = Vector((1, 0, 1)).normalized()
    t = Vector((-1, 0, 1)).normalized()
    arm = Pen(b, bone_frame((cx, 0, cz), d, Y, t))
    arm.span((0.1, 0.25), (1.98, 2.06), (-0.04, 0.04), "sort", 0.01, lv=1)
    arm.span((0.12, 0.24), (2.06, 2.07), (-0.02, 0.02), "glow_cyan", 0, lv=0)
    tip = Vector((cx, 0, cz)) + d * 0.29
    p.ring((tip.x, 1.86, tip.z), Y, 0.021, 0.05, 0.0, 0.26, "graphite", 12, 0.006, lv=1)
    p.ring((tip.x, 2.06, tip.z), Y, 0.049, 0.056, 0.0, 0.03, "safety", 12, 0, lv=0)
    probe = r.moving("Probennadel", (tip.x, 1.88, tip.z), b, "Slide", Y, -0.08, "swing", "sample needle dips towards the canisters and back while the sorter works")
    q = Pen(probe)
    q.tube((tip.x, 1.5, tip.z), (tip.x, 1.9, tip.z), 0.016, "chrome", 8, lv=1)
    q.lathe((tip.x, 1.45, tip.z), Y, [(0, 0), (0.006, 0.0), (0.03, 0.05), (0.03, 0.07), (0.016, 0.075)], "safety", 8, lv=0)
    q.ring((tip.x, 1.66, tip.z), Y, 0.015, 0.035, 0.0, 0.03, "graphite", 8, 0, lv=0)
    L.lamp(r, b, (cx, 2.6, cz))


def mast_corner(r, b):
    mx, mz = MAST
    p = Pen(b)
    # radiator box with the fan
    q = plan(b)
    q.plate(cut_rect(0.98, 1.78, -1.78, -0.98, 0.2, "b"), DECK, 0.6, "hull_shade", 0.02, lv=2)
    q.plate(cut_rect(0.96, 1.8, -1.8, -0.96, 0.21, "b"), 0.56, 0.62, "graphite", 0.0, lv=1)
    f = Pen(b, bone_frame((0.98, 0, -1.38), (0, 0, 1), Y, (-1, 0, 0)))
    f.louvre((-0.26, 0.26), (0.3, 0.52), (-0.02, 0.012), 4)
    f = Pen(b, bone_frame((1.38, 0, -0.98), (1, 0, 0), Y, (0, 0, 1)))
    f.louvre((-0.26, 0.26), (0.3, 0.52), (-0.02, 0.012), 4)
    L.fan(r, b, "Luefter0", (1.3, 0.69, -1.3), Y, 0.2, "power", 420, "radiator fan of the sorter")
    # coolant lines from the radiator into the drum
    for k, colour in enumerate(("hose", "petrol")):
        p.hose([(1.05 + 0.12 * k, 0.5, -0.98 - 0.0 * k), (1.05 + 0.12 * k, 0.5, -0.88), (0.96 + 0.1 * k, 0.42, -0.84 - 0.1 * k)], 0.028, colour, 0.08, 6, lv=0)
    for k in range(6):
        p.box((1.2 + (k % 3) * 0.2, 0.625, -1.6 + (k // 3) * 0.12), (0.14, 0.01, 0.06), "graphite_dark", bevel=0, lv=0)
    L.mast(b, (mx, 0.62, mz), 3.22, 0.06)
    L.beacon(r, b, (mx, 3.3, mz))
    # dish on an arm off the mast
    p.tube((mx, 2.5, mz), (1.3, 2.5, -1.3), 0.035, "graphite", 8, lv=1)
    p.box((1.28, 2.5, -1.28), (0.16, 0.06, 0.16), "graphite", rot=(0, 45, 0), bevel=0.0, lv=1)
    L.dish(r, b, (1.28, 2.53, -1.28), 0.26)
    # cable from the mast into the base
    p.hose([(mx - 0.06, 1.2, mz + 0.06), (1.2, 1.0, -1.2), (0.95, 0.55, -0.95)], 0.025, "hose", 0.12, 7, lv=0)


def front(r, b):
    p = Pen(b)
    L.console(r, b, 0.0, 1.88, 0.9, 0.95, "the sorter's three outlets turn as a hologram over the desk", "sort", (0, 1.05, 1.7))
    L.sight_glass(r, b, (-1.2, 0.3, 1.5), 1.7)
    p.box((-1.2, 0.27, 1.38), (0.34, 0.06, 0.3), "graphite", bevel=0.0, lv=1)
    # instrument post: fill dial (code) and pressure dial (power)
    p.box((1.2, 1.0, 1.54), (0.1, 1.52, 0.1), "graphite", bevel=0.01, lv=1)
    p.box((1.2, 1.25, 1.6), (0.46, 0.86, 0.06), "hull", bevel=0.02, lv=1)
    p.box((1.2, 1.7, 1.6), (0.48, 0.06, 0.08), "sort", bevel=0.0, lv=0)
    p.box((1.2, 0.8, 1.6), (0.48, 0.05, 0.08), "sort", bevel=0.0, lv=0)
    L.gauge(r, b, (1.2, 1.45, 1.67), 0.15)
    L.gauge(r, b, (1.2, 1.03, 1.67), 0.11, "Messzeiger0", "power", -150, "pressure dial: the sorter's air builds up when it is switched on")
    p.box((1.2, 0.26, 1.54), (0.3, 0.04, 0.3), "graphite_dark", bevel=0.0, lv=0)
    L.marks(r, b, (0.0, 0.44, 1.955), LEVELS)
    # hose from the console into the base
    p.hose([(-0.3, 0.3, 1.44), (-0.3, 0.3, 1.3), (-0.5, 0.3, 1.15)], 0.03, "hose", 0.1, 7, lv=0)
    for x in (-1.62, 1.62):
        L.bumper(b, x, 1.72)
    # floor grating at the desk, tie-down eyes
    for k in range(7):
        p.box((0.75, DECK + 0.006, 1.22 + k * 0.08), (0.46, 0.012, 0.03), "iron", bevel=0, lv=0)
    p.box((0.75, DECK + 0.002, 1.46), (0.52, 0.006, 0.58), "graphite_dark", bevel=0, lv=0)
    for x, z in ((-1.75, -0.75), (1.75, 0.65), (-0.7, -1.75), (0.7, -1.75)):
        p.ring((x, DECK + 0.03, z), X if abs(z) > 1 else Z, 0.03, 0.05, -0.012, 0.012, "safety", 10, 0, lv=0)
        p.box((x, DECK + 0.01, z), (0.1, 0.02, 0.1), "graphite", bevel=0, lv=0)
    # tread plate on the walkways
    for (x0, x1, z0, z1) in ((0.28, 0.9, -1.86, -1.48), (-0.95, -0.6, 1.36, 1.86), (-1.86, -1.5, -0.9, 0.5), (1.5, 1.86, -0.62, 0.5)):
        nx, nz = int((x1 - x0) / 0.07), int((z1 - z0) / 0.07)
        for i in range(nx):
            for j in range(nz):
                rot = 45 if (i + j) % 2 else -45
                if x1 < -1.4 and abs(z0 + (j + 0.5) * (z1 - z0) / nz) < 0.2:
                    continue
                p.box((x0 + (i + 0.5) * (x1 - x0) / nx, DECK + 0.004, z0 + (j + 0.5) * (z1 - z0) / nz), (0.04, 0.008, 0.012), "hull_shade",
                      rot=(0, rot, 0), bevel=0, lv=0)
    # floor hatch at the rear
    p.box((-0.62, DECK + 0.006, -1.66), (0.56, 0.012, 0.4), "graphite", bevel=0.0, lv=1)
    p.box((-0.62, DECK + 0.014, -1.66), (0.5, 0.012, 0.34), "hull_shade", bevel=0.0, lv=0)
    for x in (-0.76, -0.48):
        p.tube((x, DECK + 0.02, -1.58), (x, DECK + 0.05, -1.58), 0.012, "iron", 6, lv=0)
        p.tube((x, DECK + 0.05, -1.58), (x, DECK + 0.05, -1.66), 0.012, "iron", 6, lv=0)
    for k in range(4):
        p.screw((-0.62 + (-0.24 if k % 2 else 0.24), DECK + 0.02, -1.66 + (-0.15 if k // 2 else 0.15)), Y, 0.014)
    # reserve bottles at the front left
    for k, (z, colour) in enumerate(((0.72, "outlet_b"), (1.04, "outlet_c"))):
        x = -1.64
        p.lathe((x, DECK, z), Y, [(0, 0), (0.12, 0), (0.135, 0.02), (0.135, 0.62), (0.09, 0.72), (0.045, 0.76), (0.045, 0.82), (0, 0.82)], colour, 16, lv=1)
        p.ring((x, DECK + 0.4, z), Y, 0.132, 0.145, 0.0, 0.05, "hull", 16, 0, lv=0)
        p.tube((x - 0.05, DECK + 0.86, z), (x + 0.05, DECK + 0.86, z), 0.02, "brass", 8, lv=0)
        p.ring((x, DECK + 0.87, z), Y, 0.03, 0.05, 0.0, 0.016, "red", 10, 0, lv=0)
    p.box((-1.64, DECK + 0.55, 0.88), (0.06, 0.05, 0.66), "graphite", bevel=0, lv=0)
    p.box((-1.64, DECK + 0.03, 0.88), (0.36, 0.06, 0.68), "graphite", bevel=0.01, lv=1)
    p.hose([(-1.64, DECK + 0.88, 0.72), (-1.64, DECK + 1.0, 0.6), (-1.36, 0.95, 0.42), (-1.2, 0.7, 0.48)], 0.018, "safety", 0.1, 6, lv=0)
    # junction box at the front right with its cables
    p.box((1.62, 0.62, 0.78), (0.34, 0.7, 0.42), "hull", bevel=0.03, lv=1)
    p.box((1.62, 0.62, 0.78), (0.36, 0.08, 0.44), "sort", bevel=0.0, lv=0)
    p.box((1.62, 0.26, 0.78), (0.4, 0.04, 0.48), "graphite", bevel=0.0, lv=1)
    p.box((1.45, 0.8, 0.78), (0.02, 0.16, 0.2), "screen", bevel=0, lv=0)
    for k in range(3):
        p.box((1.44, 0.75 + k * 0.045, 0.73 + k * 0.02), (0.012, 0.02, 0.08 + k * 0.03), "glow_cyan" if k != 1 else "glow_amber", bevel=0, lv=0)
    for k, colour in enumerate(("hose", "safety", "hose")):
        z = 0.66 + k * 0.12
        p.hose([(1.6, 0.97, z), (1.6, 1.1, z), (1.3, 1.1, z * 0.8), (1.15, 0.95, z * 0.7)], 0.022, colour, 0.08, 6, lv=0)


def scanner(r, b):
    y = UP[0] + 0.3
    part = r.moving("Scannerring", (0, y, 0), b, "Spin", Y, 30, "power", "scanner ring circles the chamber while the sorter has power")
    q = Pen(part)
    q.ring((0, y, 0), Y, CH_R + 0.07, CH_R + 0.13, 0.0, 0.1, "hull_dark", 64, 0.006, lv=1)
    q.ring((0, y + 0.035, 0), Y, CH_R + 0.125, CH_R + 0.14, 0.0, 0.03, "glow_violet", 64, 0, lv=0)
    for k in range(3):
        a = 60 + 120 * k
        x, z = d2(a)
        f = Pen(part, L.radial_frame((x * (CH_R + 0.13), 0, z * (CH_R + 0.13)), (x, 0, z)))
        f.box((0, y + 0.05, 0.05), (0.22, 0.13, 0.12), "sort", bevel=0.02, lv=1)
        f.box((0, y + 0.05, 0.115), (0.12, 0.05, 0.012), "glow_cyan", bevel=0, lv=0)
        f.box((0, y + 0.125, 0.05), (0.08, 0.02, 0.06), "graphite", bevel=0, lv=0)


def colliders(r):
    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Kammer", (0, 1.37, 0), (2.62, 2.26, 2.62))
    r.collider("Pult", (0.0, 0.72, 1.66), (1.1, 0.96, 0.52))
    r.collider("AuslassA", (-1.62, 1.07, 0), (0.62, 1.66, 0.84))
    r.collider("AuslassB", (0, 1.07, -1.62), (0.84, 1.66, 0.62))
    r.collider("AuslassC", (1.62, 1.07, 0), (0.62, 1.66, 0.84))
    r.collider("Karussell", (CAROUSEL[0], 1.32, CAROUSEL[1]), (0.84, 2.16, 0.84))
    r.collider("Mast", (1.42, 1.42, -1.42), (0.76, 2.36, 0.76))
    r.collider("Schauglas", (-1.2, 1.15, 1.48), (0.34, 1.82, 0.34))
    r.collider("Instrumente", (1.2, 1.02, 1.6), (0.52, 1.56, 0.26))
    for i, x in enumerate((-1.62, 1.62)):
        r.collider(f"Poller{i}", (x, 0.37, 1.72), (0.26, 0.26, 0.26))
    r.collider("Flaschen", (-1.64, 0.68, 0.88), (0.36, 0.9, 0.7))
    r.collider("Verteiler", (1.62, 0.62, 0.78), (0.4, 0.76, 0.48))


def build(r):
    r.rig = RIG
    b = r.part("Rumpf")
    L.deck(r, b, 3.9, 3.9)
    chamber(r, b)
    hopper(r, b)
    head(r, b)
    for i, (a, colour, port, count) in enumerate(OUTLETS):
        outlet(r, b, i, a, colour, port, count)
    scanner(r, b)
    carousel(r, b)
    mast_corner(r, b)
    front(r, b)
    colliders(r)


def logistics_pose(r, outlet=1, fill=0.6, t=1.0):
    """What LogisticsRig shows while outlet `outlet` hands out (preview only)."""
    turns = {"Waehlkopf": (Y, (0, -90, 180)[outlet]), "Warnleuchte": (Y, 220 * t), "Zeiger0": (Z, 120 - 240 * fill)}
    shifts = {f"Klappe{outlet}": (0, RIG["gate"], 0)}
    return turns, shifts, {"Fuellstand": fill}


# scratch checks (clash sweep): every outlet, and the head at the angles it passes while turning between them
CLASH_OUTLETS = [dict(outlet=0), dict(outlet=1), dict(outlet=2)]


def CLASH_EXTRA(t):
    return [{"Waehlkopf": (Y, a)} for a in (-30, -60, -120, -150, 30, 60, 90, 120, 150)] if t > 4 else [{}]
