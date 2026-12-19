"""g14 Drohnensender (Building_DroneSender): 6 x 6 m hall with a landing pad on its roof (ENTSCHEIDUNGEN.md #240).

Unity space, metres, +z = operating side, origin = footprint centre at the foot. Replaces Tools/Blender/logistics/l03_drohnensender
(same file name, footprint, anchors, code-driven parts). Chains deliver into the beam lens on the -x wall (Port_In); courier
drones (TowDrone, hovers 1.2 m above "Start" while docked) start and land over the pad. Four docking guides
(Landeklammer0..3) rise from the pad while a drone is docked, the loading arm (Ladearm) on the front right corner lowers its
emitter over it, the beacon (Warnleuchte) turns.

The station is shared with g15_drohnenempfaenger (build_station(r, receiver)): the receiver differs in colour and has an
outlet lens (Linse0, Port_Out) instead of the inlet lens (Einlasslinse, Port_In).

Code-driven parts (LogisticsRig, see g_hilfe_logistik): Landeklammer0..3 (turn RIG["clamp"] about cross(up, radial), the
inward arm rises), Ladearm (turn RIG["arm"] about (-1, 0, 1)/sqrt 2, the arm towards the pad lowers), Warnleuchte (spin y),
Fuellstand (scale y), Zeiger0 (+120 empty .. -120 full about z).
"""
import math

from mathutils import Vector

from gebaeude_kit import Pen, X, Y, Z, bone_frame, cut_rect
import g_hilfe_logistik as L
from g_hilfe_logistik import coded, plan

NAME = "Building_DroneSender"
DESCRIPTION = ("Drohnensender 6 x 6 m: Halle mit Landeplatz auf dem Dach (Start), vier Andockfuehrungen (Landeklammer0..3), Ladearm, "
               "Hubstrahllinse, Lauflichtring, Landelichter, Leuchtfeuer, Radar, Windsack, Antenne, Einlasslinse auf -x (Port_In), "
               "Pult mit Hologramm. Bewegte Teile siehe moving, Code-Teile siehe logistics_rig.")
SIZE = 6.2
FOOTPRINT = (6.0, 6.0)
HEIGHT = 4.2
LEVELS = 3
PARTS = ("Landeklammer0", "Landeklammer1", "Landeklammer2", "Landeklammer3", "Ladearm", "Warnleuchte", "Fuellstand", "Zeiger0")
ANCHORS = ("Port_In", "Start")
NO_PORT = True
RIG = {"gate": 0.0, "clamp": 55.0, "arm": 28.0, "flap": 0.0}
AO_REACH = 0.35

DECK = 0.24
HW = 2.4                   # half width of the hall
ROOF = (3.22, 3.5)         # roof slab, top = pad
CLAMP_R = 1.9              # radial place of the docking guide hinges
CLAMP_Y = 3.54
ARM_PIVOT = (2.2, 3.85, 2.2)
ARM_AXIS = Vector((-1, 0, 1)).normalized()
ARM_ELEV = 18.0            # rest elevation of the loading arm (lowered by RIG["arm"] while a drone is docked)
ARM_LEN = 0.85
BEACON = (-2.2, -2.2)
RADAR = (-2.2, 2.2)
SOCK = (2.2, -2.2)
DISH = (-1.1, -1.85)
CONSOLE_Z = 2.88
STYLES = {
    False: {"main": "send", "dark": "send_dark", "light": "send_light", "accent": "petrol", "glow": "glow_orange"},
    True: {"main": "receive", "dark": "receive_dark", "light": "receive_light", "accent": "safety", "glow": "glow_green"},
}

CLEAR = (
    ("docked drone over the pad", (-1.3, 3.56, -1.3), (1.3, 4.6, 1.3), ()),
    ("beam into the inlet lens", (-3.0, 2.1, -0.08), (-2.78, 2.3, 0.08), ()),
)
# The hologram is light, not a body.
UNCOVERED_OK = ("Hologramm",)

VIEWS = (
    ("vorne", (-7.6, 5.0, 9.4), (0.0, 2.0, 0.3), 36, (0.4, 0, 3.6, 200)),
    ("hinten", (8.4, 5.6, -8.8), (0.0, 2.0, -0.2), 36, (-3.4, 0, -3.0, 30)),
    ("oben", (-3.4, 14.5, 6.0), (0.0, 2.0, 0.0), 40, None),
    ("nah", (4.2, 6.2, 4.4), (0.6, 3.6, 0.6), 40, None),
    ("seite", (-9.6, 3.2, 2.0), (0.0, 2.0, 0.0), 34, (-3.5, 0, 1.6, 100)),
)
WORK_VIEWS = (("vorne", (-7.6, 5.0, 9.4), (0.0, 2.0, 0.3), 36, (0.4, 0, 3.6, 200)),)
WORK = {"power": 1, "working": 1, "progress": 0.5, "swing": 0.7, "fill": 0.6}
WORK_SECONDS = 1.1


def d2(a):
    return math.cos(math.radians(a)), math.sin(math.radians(a))


def wall(b, n):
    """Pen on the wall facing n: u along the wall, v up, w outwards (w = HW is the wall face)."""
    n = Vector(n)
    t = Vector((0, 1, 0)).cross(n)
    return Pen(b, bone_frame((0, 0, 0), tuple(t), Y, tuple(n)))


# ------------------------------------------------------------------ hall
BAYS = ((-2.06, -0.76), (-0.64, 0.64), (0.76, 2.06))
PILASTERS = (-2.12, -0.7, 0.7, 2.12)


def clad(f, s, u0, u1, hole=None, colour=None):
    """Cladding of one bay from the plinth to the frieze, leaving a rectangular hole (u0, u1, v0, v1) open."""
    colour = colour or s["main"]
    v_lo, v_hi = 0.56, 2.94
    if hole is None:
        f.panel((u0, u1), (v_lo, v_hi), (HW - 0.01, HW + 0.035), colour, cut=0.08, bevel=0.012, lv=2)
        f.span((u0 + 0.12, u1 - 0.12), (1.66, 1.72), (HW + 0.035, HW + 0.045), s["light"], 0.0, lv=0)
        return
    hu0, hu1, hv0, hv1 = hole
    f.panel((u0, u1), (v_lo, hv0), (HW - 0.01, HW + 0.035), colour, cut=0.06, corners="ab", bevel=0.012, lv=2)
    f.panel((u0, u1), (hv1, v_hi), (HW - 0.01, HW + 0.035), colour, cut=0.06, corners="cd", bevel=0.012, lv=2)
    if hu0 > u0 + 0.02:
        f.panel((u0, hu0), (hv0, hv1), (HW - 0.01, HW + 0.035), colour, bevel=0.012, lv=2, gap=0.0)
    if hu1 < u1 - 0.02:
        f.panel((hu1, u1), (hv0, hv1), (HW - 0.01, HW + 0.035), colour, bevel=0.012, lv=2, gap=0.0)


def window(f, u0, u1, v0, v1, s):
    f.span((u0 + 0.06, u1 - 0.06), (v0 + 0.06, v1 - 0.06), (HW - 0.02, HW - 0.005), "glass", 0.0, lv=1)
    f.window((u0, u1), (v0, v1), (HW - 0.03, HW + 0.06), cols=2, frame="graphite", lip=s["accent"], bar=0.07, cut=0.12)


def hall(r, b, s, receiver):
    q = plan(b)
    q.plate(cut_rect(-HW, HW, -HW, HW, 0.3), DECK, ROOF[0], "hull_shade", 0.0, lv=2)
    # plinth and frieze all round
    q.plate(cut_rect(-HW - 0.07, HW + 0.07, -HW - 0.07, HW + 0.07, 0.33), DECK, 0.56, s["dark"], 0.02, lv=2)
    q.plate(cut_rect(-HW - 0.05, HW + 0.05, -HW - 0.05, HW + 0.05, 0.32), 2.94, 3.22, "hull", 0.015, lv=2)
    q.plate(cut_rect(-HW - 0.065, HW + 0.065, -HW - 0.065, HW + 0.065, 0.33), 3.02, 3.08, s["accent"], 0.0, lv=1)
    # corner pillars
    for sx in (-1, 1):
        for sz in (-1, 1):
            p = Pen(b)
            p.tube((sx * 2.29, DECK, sz * 2.29), (sx * 2.29, ROOF[0], sz * 2.29), 0.17, "graphite", 16, lv=2)
            for y in (0.9, 2.0):
                p.ring((sx * 2.29, y, sz * 2.29), Y, 0.165, 0.2, 0.0, 0.08, s["accent"], 16, 0, lv=0)
    for n in ((0, 0, 1), (0, 0, -1), (1, 0, 0), (-1, 0, 0)):
        f = wall(b, n)
        for u in PILASTERS:
            f.span((u - 0.06, u + 0.06), (0.5, 2.96), (HW - 0.01, HW + 0.09), "graphite", 0.012, lv=1)
            f.screw((u, 0.7, HW + 0.09), Z, 0.018)
            f.screw((u, 2.75, HW + 0.09), Z, 0.018)
        # light strip in the frieze
        f.span((-1.9, 1.9), (3.12, 3.15), (HW + 0.05, HW + 0.062), s["glow"], 0.0, lv=0)
        for k in range(12):
            f.screw((-2.0 + k * 4.0 / 11, 2.99, HW + 0.05), Z, 0.014)
    # front: console bay, door, window
    f = wall(b, (0, 0, 1))
    clad(f, s, *BAYS[0])
    clad(f, s, *BAYS[1], hole=(-0.6, 0.6, 0.56, 2.02))
    door(f, s)
    clad(f, s, *BAYS[2], hole=(0.86, 1.96, 1.38, 2.5))
    window(f, 0.86, 1.96, 1.38, 2.5, s)
    # rear: roll door in the middle, windows left and right
    f = wall(b, (0, 0, -1))
    for u0, u1 in (BAYS[0], BAYS[2]):
        clad(f, s, u0, u1, hole=(u0 + 0.12, u1 - 0.12, 1.38, 2.5))
        window(f, u0 + 0.12, u1 - 0.12, 1.38, 2.5, s)
    clad(f, s, *BAYS[1], hole=(-0.6, 0.6, 0.56, 2.5))
    roll_door(f, s)
    # +x: fans in the side bays, ladder in the middle
    f = wall(b, (1, 0, 0))
    clad(f, s, *BAYS[0])
    clad(f, s, *BAYS[2])
    clad(f, s, *BAYS[1], colour=s["light"])
    # -x: windows left and right, the port in the middle
    f = wall(b, (-1, 0, 0))
    for u0, u1 in (BAYS[0], BAYS[2]):
        clad(f, s, u0, u1, hole=(u0 + 0.12, u1 - 0.12, 1.38, 2.5))
        window(f, u0 + 0.12, u1 - 0.12, 1.38, 2.5, s)
    clad(f, s, *BAYS[1], colour=s["light"])


def door(f, s):
    f.span((-0.6, 0.6), (0.56, 2.02), (HW - 0.06, HW - 0.04), "graphite_dark", 0.0, lv=1)
    for side in (-1, 1):
        u0, u1 = sorted((side * 0.02, side * 0.52))
        f.panel((u0, u1), (0.58, 1.96), (HW - 0.05, HW + 0.0), "hull", bevel=0.01, lv=1)
        f.span((u0 + 0.1, u1 - 0.1), (1.4, 1.85), (HW, HW + 0.006), "glass", 0.0, lv=0)
        f.span((side * 0.08 - 0.015, side * 0.08 + 0.015), (1.05, 1.3), (HW, HW + 0.03), "chrome", 0.0, lv=0)
    f.span((-0.66, 0.66), (2.02, 2.08), (HW - 0.01, HW + 0.07), "graphite", 0.0, lv=1)
    for side in (-1, 1):
        f.span(tuple(sorted((side * 0.6, side * 0.66))), (0.56, 2.02), (HW - 0.01, HW + 0.07), s["accent"], 0.0, lv=1)
    f.hazard((0, 0.5, HW + 0.02), (1.2, 0.08, 0.02), 6, lv=0)


def roll_door(f, s):
    f.span((-0.6, 0.6), (0.56, 2.5), (HW - 0.06, HW - 0.04), "graphite_dark", 0.0, lv=1)
    for k in range(13):
        v0 = 0.6 + k * 0.145
        f.span((-0.56, 0.56), (v0, v0 + 0.13), (HW - 0.045, HW - 0.015), "hull" if k % 2 else "hull_shade", 0.006, lv=1)
    f.span((-0.7, 0.7), (2.5, 2.7), (HW - 0.01, HW + 0.12), s["dark"], 0.02, lv=1)
    for side in (-1, 1):
        f.span(tuple(sorted((side * 0.6, side * 0.7))), (0.56, 2.5), (HW - 0.01, HW + 0.1), "graphite", 0.0, lv=1)
    f.hazard((0, 0.6, HW + 0.08), (1.2, 0.08, 0.02), 6, lv=0)
    f.span((-0.2, 0.2), (2.56, 2.64), (HW + 0.12, HW + 0.13), "glow_amber", 0.0, lv=0)


def ladder(b, s):
    """Ladder on +x up to the roof, with stand-off brackets and a hoop cage near the top."""
    p = Pen(b)
    x = HW + 0.2
    for z in (-0.22, 0.22):
        p.tube((x, DECK, z), (x, ROOF[1] + 0.62, z), 0.025, "chrome", 8, lv=1)
    for k in range(1, 12):
        y = DECK + k * 0.29
        p.tube((x, y, -0.22), (x, y, 0.22), 0.018, "chrome", 6, chamfer=0, lv=0)
    for y in (0.7, 1.9, 3.1):
        for z in (-0.22, 0.22):
            p.tube((HW + 0.09, y, z), (x - 0.02, y, z), 0.02, "graphite", 6, lv=0)
    for y in (2.4, 3.0):
        pts = []
        for k in range(9):
            a = math.radians(-90 + 180 * k / 8)
            pts.append((x + 0.3 * math.cos(a) * 0.9 + 0.0, y, 0.3 * math.sin(a)))
        for a, c in zip(pts, pts[1:]):
            p.tube(a, c, 0.014, s["accent"], 6, chamfer=0, lv=0)
    # grab handles over the roof edge
    for z in (-0.22, 0.22):
        p.tube((x, ROOF[1] + 0.62, z), (HW - 0.1, ROOF[1] + 0.62, z), 0.025, "chrome", 8, lv=1)
        p.tube((HW - 0.1, ROOF[1] + 0.62, z), (HW - 0.1, ROOF[1], z), 0.025, "chrome", 8, lv=1)


# ------------------------------------------------------------------ roof pad
def roof(r, b, s):
    q = plan(b)
    q.plate(cut_rect(-HW - 0.08, HW + 0.08, -HW - 0.08, HW + 0.08, 0.36), ROOF[0], ROOF[1] - 0.08, "graphite", 0.03, lv=2)
    # pad plate in five pieces: the middle one is holed for the lift beam lens (the TowDrone's hook hangs into it)
    w = (ROOF[1] - 0.08, ROOF[1])
    q.holed((-1.0, 1.0), (-1.0, 1.0), w, (0, 0), 0.31, "pad", lv=2)
    q.plate(cut_rect(-HW, HW, 1.0, HW, 0.3, "cd"), w[0], w[1], "pad", 0.0, lv=2)
    q.plate(cut_rect(-HW, HW, -HW, -1.0, 0.3, "ab"), w[0], w[1], "pad", 0.0, lv=2)
    q.plate(cut_rect(-HW, -1.0, -1.0, 1.0, 0.0), w[0], w[1], "pad", 0.0, lv=2)
    q.plate(cut_rect(1.0, HW, -1.0, 1.0, 0.0), w[0], w[1], "pad", 0.0, lv=2)
    # curb round the pad, broken at the ladder
    for n in ((0, 0, 1), (0, 0, -1), (1, 0, 0), (-1, 0, 0)):
        f = wall(b, n)
        spans = ((-2.05, -0.35), (0.35, 2.05)) if n == (1, 0, 0) else ((-2.05, 2.05),)
        for u0, u1 in spans:
            f.span((u0, u1), (ROOF[1], ROOF[1] + 0.08), (HW - 0.12, HW + 0.02), s["accent"], 0.012, lv=1)
            f.span((u0 + 0.08, u1 - 0.08), (ROOF[1] + 0.03, ROOF[1] + 0.05), (HW + 0.02, HW + 0.028), "glow_amber", 0.0, lv=0)
    # markings: feet ring, chevrons on the diagonals, glide strips to the clamps
    p = Pen(b)
    p.ring((0, ROOF[1], 0), Y, 0.98, 1.08, 0.0, 0.005, "hazard", 64, 0, lv=1)
    p.ring((0, ROOF[1], 0), Y, 1.58, 1.64, 0.0, 0.005, "hull", 64, 0, lv=0)
    for k in range(4):
        a = 45 + 90 * k
        x, z = d2(a)
        f = Pen(b, bone_frame((0, 0, 0), (-z, 0, x), (x, 0, z), Y))
        f.plate([(-0.14, 1.36), (0.0, 1.5), (0.14, 1.36), (0.14, 1.44), (0.0, 1.58), (-0.14, 1.44)], ROOF[1], ROOF[1] + 0.005, "hazard", 0.0, lv=0)
    for k in range(4):
        a = 90 * k
        x, z = d2(a)
        f = Pen(b, bone_frame((0, 0, 0), (-z, 0, x), (x, 0, z), Y))
        for sgn in (-1, 1):
            f.plate([(sgn * 0.2 - 0.02, 1.14), (sgn * 0.2 + 0.02, 1.14), (sgn * 0.2 + 0.02, 1.26), (sgn * 0.2 - 0.02, 1.26)], ROOF[1], ROOF[1] + 0.005, "hull", 0.0, lv=0)
    # running light ring in its groove (always on: guides the drones in)
    p.ring((0, ROOF[1], 0), Y, 1.1, 1.26, 0.0, 0.006, "graphite_dark", 64, 0, lv=1)
    ring = r.moving("Landelichtring", (0, ROOF[1] + 0.008, 0), b, "Spin", Y, 45, "always", "running lights in the pad ring circle to guide the drones in")
    g = Pen(ring)
    g.ring((0, ROOF[1] + 0.008, 0), Y, 1.125, 1.235, 0.0, 0.012, "graphite", 64, 0, lv=1)
    for k in range(16):
        a = 22.5 * k
        x, z = d2(a)
        f = Pen(ring, L.radial_frame((x * 1.18, 0, z * 1.18), (x, 0, z)))
        f.box((0, ROOF[1] + 0.023, 0), (0.1, 0.006, 0.05), "glow_cyan" if k % 4 else "glow_amber", bevel=0, lv=0)
    # lift beam lens in the middle (the TowDrone's hook hangs over it)
    L.lens(r, b, "Hubstrahllinse", (0, ROOF[1] + 0.03, 0), Y, 0.42, s["main"], "working", 60, "lift beam lens in the pad turns while the station works",
           depth=0.14, glow="glow_cyan")
    r.anchor("Start", (0, ROOF[1], 0), b)
    # docking guides (code: rise inwards by RIG["clamp"] while a drone is docked)
    for i, (x, z) in enumerate(((0, 1), (1, 0), (0, -1), (-1, 0))):
        clamp(r, b, s, i, Vector((x, 0, z)))
    # pop-up landing lights on the diagonals
    for i in range(4):
        x, z = d2(45 + 90 * i)
        c = Vector((x * 2.05, ROOF[1], z * 2.05))
        p.ring(tuple(c), Y, 0.066, 0.1, 0.0, 0.06, "graphite", 14, 0.006, lv=1)
        p.ring(tuple(c + Vector((0, 0.045, 0))), Y, 0.098, 0.11, 0.0, 0.02, s["accent"], 14, 0, lv=0)
        light = r.moving(f"Landelicht{i}", tuple(c + Vector((0, 0.006, 0))), b, "Slide", Y, 0.12, "power",
                         f"landing light {i} rises from its collar when the station gets power")
        g = Pen(light)
        g.tube(tuple(c + Vector((0, 0.006, 0))), tuple(c + Vector((0, 0.11, 0))), 0.058, "graphite_dark", 12, chamfer=0, lv=1)
        g.lathe(tuple(c + Vector((0, 0.11, 0))), Y, [(0, 0), (0.06, 0), (0.055, 0.04), (0.03, 0.06), (0, 0.065)], "glow_amber" if i % 2 else "glow_cyan", 12, lv=1)


def clamp(r, b, s, i, D):
    """Docking guide i: lies flat on the pad pointing inwards, hinged at CLAMP_R (LogisticsRig: Landeklammer{i})."""
    T = Vector((0, 1, 0)).cross(D)
    f = Pen(b, bone_frame((0, 0, 0), tuple(T), Y, tuple(D)))
    # hinge knuckles and a small hydraulic block behind the hinge
    for sgn in (-1, 1):
        f.span(tuple(sorted((sgn * 0.15, sgn * 0.2))), (ROOF[1], CLAMP_Y + 0.045), (CLAMP_R - 0.05, CLAMP_R + 0.06), "graphite", 0.008, lv=1)
    f.span((-0.22, 0.22), (ROOF[1], ROOF[1] + 0.05), (CLAMP_R + 0.07, CLAMP_R + 0.22), s["dark"], 0.01, lv=1)
    f.span((-0.14, 0.14), (ROOF[1] + 0.05, ROOF[1] + 0.056), (CLAMP_R + 0.1, CLAMP_R + 0.19), "glow_amber", 0.0, lv=0)
    part = coded(r, f"Landeklammer{i}", tuple(D * CLAMP_R + Vector((0, CLAMP_Y, 0))), b)
    g = Pen(part, bone_frame((0, 0, 0), tuple(T), Y, tuple(D)))
    g.tube((-0.14, CLAMP_Y, CLAMP_R), (0.14, CLAMP_Y, CLAMP_R), 0.032, "chrome", 10, lv=1)
    g.span((-0.12, 0.12), (ROOF[1] + 0.008, ROOF[1] + 0.058), (1.34, CLAMP_R - 0.04), s["main"], 0.01, lv=2)
    g.span((-0.1, 0.1), (ROOF[1] + 0.008, ROOF[1] + 0.09), (1.3, 1.38), "graphite", 0.012, lv=1)
    g.span((-0.06, 0.06), (ROOF[1] + 0.058, ROOF[1] + 0.064), (1.45, 1.8), s["accent"], 0.0, lv=0)
    g.span((-0.03, 0.03), (ROOF[1] + 0.09, ROOF[1] + 0.096), (1.31, 1.37), "glow_cyan", 0.0, lv=0)
    for w in (1.5, 1.7):
        g.screw((0.09, ROOF[1] + 0.058, w), Y, 0.012)
        g.screw((-0.09, ROOF[1] + 0.058, w), Y, 0.012)


def loading_arm(r, b, s):
    """Loading arm on the front right corner (LogisticsRig: Ladearm, lowers by RIG["arm"] about (-1, 0, 1)/sqrt 2)."""
    pv = Vector(ARM_PIVOT)
    out = Vector((1, 0, 1)).normalized()
    p = Pen(b)
    post = pv + out * 0.2
    p.lathe((post.x, ROOF[1], post.z), Y, [(0, 0), (0.17, 0), (0.17, 0.04), (0.1, 0.08), (0, 0.08)], "graphite", 16, lv=1)
    p.tube((post.x, ROOF[1], post.z), (post.x, pv.y - 0.08, post.z), 0.075, s["dark"], 14, lv=2)
    p.ring((post.x, ROOF[1] + 0.15, post.z), Y, 0.074, 0.095, 0.0, 0.05, s["accent"], 14, 0, lv=0)
    # yoke: a block on the post, two cheeks across the hinge axis
    f = Pen(b, bone_frame(tuple(pv), tuple(ARM_AXIS), Y, tuple(out)))      # u = hinge axis, v = up, w = outwards
    f.span((-0.24, 0.24), (-0.14, -0.08), (-0.08, 0.3), "graphite", 0.01, lv=1)
    for sgn in (-1, 1):
        f.span(tuple(sorted((sgn * 0.17, sgn * 0.22))), (-0.1, 0.08), (-0.08, 0.12), s["main"], 0.01, lv=1)
        f.tube((sgn * 0.22, 0, 0), (sgn * 0.25, 0, 0), 0.045, "chrome", 10, lv=0)
    arm = coded(r, "Ladearm", tuple(pv), b)
    e = math.radians(ARM_ELEV)
    d = -out * math.cos(e) + Vector((0, 1, 0)) * math.sin(e)
    up = ARM_AXIS.cross(d).normalized()
    if up.y < 0:
        up = -up
    g = Pen(arm, bone_frame(tuple(pv), tuple(ARM_AXIS), tuple(up), tuple(d)))   # u = hinge axis, v = arm's up, w = along the arm
    g.tube((-0.165, 0, 0), (0.165, 0, 0), 0.06, "graphite", 14, lv=1)
    g.span((-0.08, 0.08), (-0.06, 0.06), (0.0, ARM_LEN - 0.1), s["light"], 0.02, lv=2)
    g.span((-0.085, 0.085), (0.04, 0.065), (0.1, ARM_LEN - 0.16), s["accent"], 0.0, lv=0)
    g.span((-0.03, 0.03), (0.065, 0.071), (0.16, ARM_LEN - 0.22), s["glow"], 0.0, lv=0)
    # counterweight behind the hinge
    g.span((-0.1, 0.1), (0.0, 0.11), (-0.17, -0.07), "graphite_dark", 0.015, lv=1)
    # emitter head at the tip, looking down at the drone
    tip = (ARM_LEN - 0.04)
    g.span((-0.11, 0.11), (-0.1, 0.07), (tip - 0.12, tip + 0.04), "graphite", 0.02, lv=1)
    g.lathe((0, -0.1, tip - 0.04), (0, -1, 0), [(0, 0), (0.08, 0), (0.07, 0.04), (0.04, 0.06), (0, 0.06)], "chrome", 14, lv=1)
    g.ring((0, -0.12, tip - 0.04), (0, -1, 0), 0.03, 0.06, 0.0, 0.03, "glow_cyan", 14, 0, lv=0)
    g.hose([(0.0, 0.07, 0.05), (0.0, 0.13, 0.3), (0.0, 0.09, tip - 0.1)], 0.018, "hose", 0.06, 6, lv=0)


def roof_corners(r, b, s):
    p = Pen(b)
    # beacon on the rear left corner
    x, z = BEACON
    L.mast(b, (x, ROOF[1], z), 3.9, 0.06)
    L.beacon(r, b, (x, 4.02, z), cage=0.235)     # low cage: the top stays under 4.28 m
    # radar on the front left corner
    x, z = RADAR
    L.mast(b, (x, ROOF[1], z), 3.82, 0.06)
    p.lathe((x, 3.8, z), Y, [(0, 0), (0.12, 0), (0.12, 0.05), (0.08, 0.08), (0, 0.08)], "graphite", 14, lv=1)
    radar = r.moving("Radar", (x, 3.88, z), b, "Spin", Y, 50, "power", "radar bar sweeps round while the station has power")
    g = Pen(radar)
    g.tube((x, 3.88, z), (x, 3.96, z), 0.04, "graphite", 10, lv=1)
    rp = Pen(radar, bone_frame((x, 0, z), X, Y, Z))
    rp.span((-0.34, 0.34), (3.96, 4.08), (-0.05, 0.01), s["light"], 0.015, lv=1)
    rp.span((-0.3, 0.3), (3.99, 4.05), (0.01, 0.02), "graphite_dark", 0.0, lv=0)
    for k in range(6):
        rp.span((-0.27 + k * 0.1, -0.23 + k * 0.1), (4.0, 4.04), (0.02, 0.026), "glow_cyan", 0.0, lv=0)
    rp.span((-0.06, 0.06), (3.96, 4.0), (-0.12, -0.05), "graphite", 0.0, lv=0)
    # windsock on the rear right corner
    x, z = SOCK
    L.mast(b, (x, ROOF[1], z), 4.12, 0.045, collars=False)
    p.lathe((x, 4.12, z), Y, [(0, 0), (0.06, 0.0), (0.04, 0.04), (0, 0.05)], "safety", 10, lv=0)
    sock = r.moving("Windsack", (x, 4.0, z), b, "Turn", Y, 70, "swing", "windsock swings round its mast as the air moves over the busy pad")
    g = Pen(sock)
    g.ring((x, 3.97, z), Y, 0.053, 0.075, 0.0, 0.06, "graphite", 12, 0, lv=1)
    d = Vector((-1, 0, 0))
    base = Vector((x - 0.07, 4.0, z))
    for k in range(4):
        z0, z1 = k * 0.13, (k + 1) * 0.13
        g.lathe(tuple(base + d * z0), tuple(d), [(0.1 - 0.012 * k, 0), (0.1 - 0.012 * (k + 1), 0.13), (0.09 - 0.012 * (k + 1), 0.13), (0.09 - 0.012 * k, 0)],
                "safety" if k % 2 == 0 else "hull", 14, lv=1)
    g.tube((x - 0.045, 4.0, z), (x - 0.07, 4.0, z), 0.02, "graphite", 6, lv=0)
    # dish on the rear edge
    L.dish(r, b, (DISH[0], ROOF[1], DISH[1]), 0.24)


# ------------------------------------------------------------------ ports
def inlet_port(r, b, s):
    f = wall(b, (-1, 0, 0))
    f.span((-0.48, 0.48), (1.72, 2.68), (HW - 0.01, HW + 0.18), s["dark"], 0.03, lv=2)
    f.span((-0.5, 0.5), (1.68, 1.74), (HW, HW + 0.2), "graphite", 0.0, lv=1)
    for sgn in (-1, 1):
        f.span(tuple(sorted((sgn * 0.42, sgn * 0.46))), (1.8, 2.6), (HW + 0.18, HW + 0.19), s["glow"], 0.0, lv=0)
    f.hazard((0, 1.6, HW + 0.08), (0.9, 0.1, 0.02), 5, lv=0)
    L.lens(r, b, "Einlasslinse", (-HW - 0.34, 2.2, 0), (-1, 0, 0), 0.28, s["main"], "working", 90, "inlet lens turns while chains deliver",
           glow="glow_cyan", closed=True)
    r.anchor("Port_In", (-2.9, 2.2, 0), b)


def outlet_port(r, b, s):
    f = wall(b, (-1, 0, 0))
    f.span((-0.44, 0.44), (0.6, 1.42), (HW - 0.01, HW + 0.12), s["dark"], 0.03, lv=2)
    p = Pen(b)
    p.tube((-HW - 0.1, 1.0, 0), (-HW - 0.22, 1.0, 0), 0.2, s["dark"], 20, lv=2)
    p.ring((-HW - 0.12, 1.0, 0), (-1, 0, 0), 0.195, 0.24, 0.0, 0.05, "graphite", 20, 0, lv=1)
    L.lens(r, b, "Linse0", (-HW - 0.36, 1.0, 0), (-1, 0, 0), 0.24, s["main"], "working", 140, "lens ring of the outlet turns while the receiver hands out",
           depth=0.14)
    L.pips(b, (-HW - 0.13, 1.62, 0), (-1, 0, 0), 1, s["main"])
    p.tube((-HW - 0.02, 1.62, 0), (-HW - 0.105, 1.62, 0), 0.04, "graphite", 8, lv=0)
    f.hazard((0, 0.52, HW + 0.08), (0.8, 0.1, 0.02), 4, lv=0)
    r.anchor("Port_Out", (-3.0, 1.0, 0), b)


# ------------------------------------------------------------------ ground level
def walls_machinery(r, b, s):
    p = Pen(b)
    for i, z in enumerate((1.4, -1.4)):
        c = (HW + 0.14, 1.7, z)
        f = wall(b, (1, 0, 0))
        f.span((-z - 0.44, -z + 0.44), (1.26, 2.14), (HW + 0.035, HW + 0.06), "graphite", 0.02, lv=1)
        L.fan(r, b, f"Luefter{i}", c, X, 0.32, "power", 360 + 60 * i, f"wall fan {i} of the hall")
        f.louvre((-z - 0.4, -z + 0.4), (0.7, 1.08), (HW + 0.035, HW + 0.07), 4)
    # cable trays and pipes along the +x plinth
    p.tube((HW + 0.12, 0.62, -2.0), (HW + 0.12, 0.62, 2.0), 0.05, s["dark"], 10, lv=1)
    for z in (-1.8, -0.9, 0.9, 1.8):
        p.box((HW + 0.1, 0.62, z), (0.12, 0.14, 0.08), "graphite", bevel=0.0, lv=0)


def front(r, b, s):
    p = Pen(b)
    L.console(r, b, -1.2, CONSOLE_Z, 1.0, 0.95, "a courier drone circles the station as a hologram over the desk", s["main"], (-1.2, 1.05, 2.82))
    L.sight_glass(r, b, (-2.15, 0.3, 2.7), 1.6)
    p.box((-2.15, 0.27, 2.58), (0.34, 0.06, 0.3), "graphite", bevel=0.0, lv=1)
    p.box((2.3, 1.0, 2.66), (0.1, 1.52, 0.1), "graphite", bevel=0.01, lv=1)
    p.box((2.3, 1.25, 2.74), (0.46, 0.86, 0.06), "hull", bevel=0.02, lv=1)
    p.box((2.3, 1.7, 2.74), (0.48, 0.06, 0.08), s["main"], bevel=0.0, lv=0)
    p.box((2.3, 0.8, 2.74), (0.48, 0.05, 0.08), s["main"], bevel=0.0, lv=0)
    L.gauge(r, b, (2.3, 1.45, 2.81), 0.15)
    L.gauge(r, b, (2.3, 1.03, 2.81), 0.11, "Messzeiger0", "power", -150, "pressure dial: the pad's lift beam builds up when the station gets power")
    p.box((2.3, 0.26, 2.66), (0.3, 0.04, 0.3), "graphite_dark", bevel=0.0, lv=0)
    L.marks(r, b, (-0.4, 2.2, 2.47), LEVELS)
    L.lamp(r, b, (2.75, 2.0, 2.75), post_from=DECK)
    L.bumper(b, -2.7, 2.7)
    p.hose([(-1.5, 0.3, 2.5), (-1.7, 0.3, 2.44), (-2.0, 0.34, 2.46)], 0.03, "hose", 0.1, 7, lv=0)
    for (x0, x1, z0, z1) in ((-0.6, 0.6, 2.5, 2.86), (0.6, 2.0, 2.5, 2.86), (-0.6, 0.6, -2.86, -2.5), (2.5, 2.86, -2.0, -0.4), (-2.86, -2.5, 0.5, 2.0)):
        nx, nz = int((x1 - x0) / 0.08), int((z1 - z0) / 0.08)
        for i in range(nx):
            for j in range(nz):
                p.box((x0 + (i + 0.5) * (x1 - x0) / nx, DECK + 0.004, z0 + (j + 0.5) * (z1 - z0) / nz), (0.045, 0.008, 0.013), "hull_shade",
                      rot=(0, 45 if (i + j) % 2 else -45, 0), bevel=0, lv=0)
    for x, z in ((2.75, 0.0), (-2.75, -1.2), (0.0, -2.75), (-2.75, 1.4)):
        p.ring((x, DECK + 0.03, z), X if abs(z) > 2 else Z, 0.03, 0.05, -0.012, 0.012, "safety", 10, 0, lv=0)
        p.box((x, DECK + 0.01, z), (0.1, 0.02, 0.1), "graphite", bevel=0, lv=0)


def colliders(r, receiver):
    r.collider("Sockel", (0, 0.12, 0), (5.9, 0.24, 5.9))
    r.collider("Halle", (0, 1.87, 0), (5.0, 3.26, 5.0))
    r.collider("Pult", (-1.2, 0.72, 2.66), (1.12, 0.96, 0.52))
    r.collider("Schauglas", (-2.15, 1.08, 2.66), (0.34, 1.7, 0.34))
    r.collider("Instrumente", (2.3, 1.02, 2.72), (0.52, 1.56, 0.26))
    r.collider("Lampe", (2.75, 1.2, 2.75), (0.34, 1.96, 0.34))
    r.collider("Poller", (-2.7, 0.37, 2.7), (0.26, 0.26, 0.26))
    r.collider("Leiter", (HW + 0.2, 1.9, 0), (0.42, 3.3, 0.56))
    r.collider("Luefter", (HW + 0.14, 1.7, 0), (0.28, 1.0, 3.7))
    if receiver:
        r.collider("Auslass", (-HW - 0.24, 1.0, 0), (0.5, 0.86, 0.9))
    else:
        r.collider("Einlass", (-HW - 0.24, 2.2, 0), (0.5, 1.0, 1.0))
    r.collider("Ladearm", (1.9, 3.85, 1.9), (0.9, 0.6, 0.9))
    r.collider("Leuchtfeuer", (BEACON[0], 3.82, BEACON[1]), (0.34, 0.64, 0.34))
    r.collider("Radar", (RADAR[0], 3.8, RADAR[1]), (0.4, 0.6, 0.4))
    r.collider("Windsack", (SOCK[0], 3.8, SOCK[1]), (0.3, 0.64, 0.3))
    r.collider("Antenne", (DISH[0], 3.8, DISH[1]), (0.8, 0.6, 0.5))


def build_station(r, receiver):
    s = STYLES[receiver]
    r.rig = RIG
    b = r.part("Rumpf")
    L.deck(r, b, 5.9, 5.9)
    hall(r, b, s, receiver)
    ladder(b, s)
    roof(r, b, s)
    loading_arm(r, b, s)
    roof_corners(r, b, s)
    if receiver:
        outlet_port(r, b, s)
    else:
        inlet_port(r, b, s)
    walls_machinery(r, b, s)
    front(r, b, s)
    colliders(r, receiver)


def build(r):
    build_station(r, False)


def logistics_pose(r, docked=1.0, fill=0.6, t=1.0):
    """What LogisticsRig shows while a drone is docked (preview only)."""
    turns = {"Ladearm": (tuple(ARM_AXIS), RIG["arm"] * docked), "Warnleuchte": (Y, 220 * t), "Zeiger0": (Z, 120 - 240 * fill)}
    for i in range(4):
        turns[f"Landeklammer{i}"] = (L.hinge(r, f"Landeklammer{i}"), RIG["clamp"] * docked)
    return turns, {}, {"Fuellstand": fill}


# scratch checks (clash sweep): docked, half way, undocked
CLASH_OUTLETS = [dict(docked=1.0), dict(docked=0.5), dict(docked=0.0)]
