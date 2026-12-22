"""g19 Sammeldrohnenstation (Building_CollectorStation): 3 x 3 cells (6 x 6 m), 4.2 m tall, three levels (plan LOGISTIKNETZ §11.5,
#306): collection drones fly out to robot boxes, come back and lower their load through the hatch in the roof pad.

Unity space, metres, +z = front (console, door, status lamp, level marks, fill gauge), origin = footprint centre at the foot.
Points the game looks up (Buildings/BuildingModels.AddLogisticsPorts): "Start" (0, 3.3, 0) in the middle of the roof pad (a
docked drone hovers 1.2 m above it, CourierViews), "Port_Out" = outlet A (3.3, 1, 0) on +x, "Port_Out_B" (-3.3, 1, 0) on -x
(where the game puts its own point B; it reads only Port_Out from the model so far), "Bedienpult" in front of the console,
status lamp on a post at the front right corner, level marks Stufe1..3. The station has no inlet (no Port_In).

An octagonal hall in the drone sender's family (cyan cladding, graphite pilasters, orange accents) carries the landing pad:
running light ring, hazard ring, four pop-up landing lights, and in the middle the unloading hatch whose two leaves slide apart
while a drone lowers its pod (Lukenklappe0/1). On the pad corners: the crate locator (Kistenpeiler, a turning directional
array), the beacon, a dish and a windsock. Outlet A (orange, pips 1) on +x; outlet B (cyan, pips 2) on -x comes with level 2
(drawn below "Stufe2"; a blind panel before). Ladder to the pad at the back.

Rest pose = idle, hatch closed. Moving parts: see r.moving(...) (gebaeude_kit MOTION TABLE, "fill" = BuildingRig.Fill).
"""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import K, PLAN, Pen, X, Y, Z, bone_frame, cut_rect
import g_hilfe_logistik as L
import g_hilfe_lager as S
import pump_kit as P

K.PALETTE.update({
    "collect": (P.hexc("#4FB6E0"), K.PAINTED),
    "collect_dark": (P.hexc("#2C7EA6"), K.PAINTED),
    "collect_light": (P.hexc("#9AD8F0"), K.PAINTED),
})

NAME = "Building_CollectorStation"
DESCRIPTION = ("Sammeldrohnenstation 6 x 6 m, 4.2 m hoch: achteckige Halle mit Landeplatz auf dem Dach (Start), Entladeluke mit "
               "zwei Schiebeklappen, Lauflichtring, Landelichtern, Kistenpeiler, Leuchtfeuer, Antenne, Windsack, Auslass A auf +x "
               "(Port_Out) und B auf -x (Port_Out_B, ab Stufe 2), Pult mit Hologramm, Fuellstand, Leiter. Bewegte Teile siehe moving.")
SIZE = 6.0
FOOTPRINT = (6.0, 6.0)
HEIGHT = 4.2
LEVELS = 3
PARTS = ("Rumpf", "AuslassB", "Lukenklappe0", "Lukenklappe1")
ANCHORS = ("Start", "Port_Out_B")
AO_REACH = 0.35

DECK = 0.24
HW = 2.35                  # half width of the hall
CUT = 0.6                  # cut corners of the octagon
EAVE = 2.95                # top of the walls
PAD = 3.3                  # pad surface (Start)
HATCH_R = 0.46
OUT_FACE = 2.36            # outlet housings start at the wall (lens at 3.0, port at 3.3)
OUT_DEPTH = 0.44
CONSOLE_X = -1.05
LAMP = (2.62, 2.05, 2.62)
LOCATOR = (-2.0, -2.0)
BEACON = (2.0, -2.0)
DISH = (-2.0, 2.0)
SOCK = (2.0, 2.0)

CLEAR = (
    ("docked drone over the pad", (-1.3, PAD + 0.06, -1.3), (1.3, 4.6, 1.3), ()),
    ("beam to Port_Out", (3.04, 0.8, -0.2), (3.6, 1.2, 0.2), ()),
    ("beam to Port_Out_B", (-3.6, 0.8, -0.2), (-3.04, 1.2, 0.2), ()),
    ("place in front of the console", (CONSOLE_X - 0.55, DECK + 0.05, 2.98), (CONSOLE_X + 0.55, 2.0, 3.5), ()),
)
UNCOVERED_OK = ("Hologramm",)

VIEWS = (
    ("vorne", (-7.6, 5.0, 9.4), (0.0, 2.0, 0.3), 36, (0.5, 0, 3.6, 200)),
    ("hinten", (8.4, 5.6, -8.8), (0.0, 2.0, -0.2), 36, (-1.2, 0, -3.6, 30)),
    ("oben", (-3.4, 14.5, 6.0), (0.0, 2.0, 0.0), 40, None),
    ("nah", (3.6, 6.0, 4.0), (0.0, 3.3, 0.0), 42, None),
    ("seite", (9.6, 3.0, 2.4), (0.0, 1.8, 0.0), 34, (3.6, 0, -1.6, 260)),
)
WORK_VIEWS = (("nah", (3.6, 6.0, 4.0), (0.0, 3.3, 0.0), 42, None), ("vorne", (-7.6, 5.0, 9.4), (0.0, 2.0, 0.3), 36, None))
WORK = {"power": 1, "working": 1, "door": 1, "progress": 0.5, "swing": 0.7, "fill": 0.6}
WORK_SECONDS = 1.1


def plan(part, y=0.0):
    return Pen(part, Matrix.Translation((0, y, 0)) @ PLAN)


def d2(a):
    return math.cos(math.radians(a)), math.sin(math.radians(a))


def wall(part, n, at=HW):
    """Pen on the wall facing n: u along the wall, v up, w outwards (w = at is the wall face)."""
    n = Vector(n).normalized()
    t = Vector((0, 1, 0)).cross(n)
    return Pen(part, bone_frame((0, 0, 0), tuple(t), Y, tuple(n)))


SIDES = {"front": (0, 0, 1), "back": (0, 0, -1), "right": (1, 0, 0), "left": (-1, 0, 0)}
DIAG = 0.7071 * (HW + HW - CUT)            # distance of the cut corner faces from the centre
GAUGE_A = 135                              # cut corner face (front left) with the fill gauge
EDGE = HW - CUT                            # straight walls run from -EDGE to EDGE


# ------------------------------------------------------------------ hall
def hall(r, b):
    q = plan(b)
    q.plate(cut_rect(-HW + 0.03, HW - 0.03, -HW + 0.03, HW - 0.03, CUT), DECK, EAVE, "hull_shade", 0.0, lv=2)
    q.plate(cut_rect(-HW - 0.07, HW + 0.07, -HW - 0.07, HW + 0.07, CUT + 0.03), DECK, 0.52, "collect_dark", 0.02, lv=2)
    q.plate(cut_rect(-HW - 0.05, HW + 0.05, -HW - 0.05, HW + 0.05, CUT + 0.02), EAVE - 0.26, EAVE + 0.02, "hull", 0.015, lv=2)
    q.plate(cut_rect(-HW - 0.065, HW + 0.065, -HW - 0.065, HW + 0.065, CUT + 0.03), EAVE - 0.18, EAVE - 0.12, "safety", 0.0, lv=1)
    holes = {"front": [(-0.25, 0.75, 0.52, 2.2), (0.95, 1.65, 1.3, 2.3)], "back": [(0.65, 1.45, 1.3, 2.3)],
             "right": [(-0.42, 0.42, 0.55, 1.45)], "left": [(-0.42, 0.42, 0.55, 1.45)]}
    for side, n in SIDES.items():
        f = wall(b, n)
        f.core((-EDGE, EDGE), (0.52, EAVE - 0.26), (HW - 0.02, HW + 0.035), [(h[0], h[1], h[2], h[3]) for h in holes[side]], "collect", lv=2)
        for u in (-EDGE + 0.06, EDGE - 0.06):
            f.span((u - 0.06, u + 0.06), (0.48, EAVE - 0.24), (HW - 0.01, HW + 0.09), "graphite", 0.012, lv=1)
            f.screw((u, 0.7, HW + 0.09), Z, 0.018)
            f.screw((u, EAVE - 0.45, HW + 0.09), Z, 0.018)
        pieces = [(-EDGE + 0.15, EDGE - 0.15)]
        for h in holes[side]:
            if h[2] < 1.76 and h[3] > 1.64:
                pieces = [qq for p in pieces for qq in ((p[0], min(p[1], h[0] - 0.08)), (max(p[0], h[1] + 0.08), p[1])) if qq[1] - qq[0] > 0.12]
        for a, c in pieces:
            f.span((a, c), (1.64, 1.72), (HW + 0.035, HW + 0.045), "collect_light", 0.0, lv=0)
        f.span((-EDGE + 0.1, EDGE - 0.1), (EAVE - 0.08, EAVE - 0.05), (HW + 0.05, HW + 0.062), "glow_cyan", 0.0, lv=0)
    # cut corner faces: dark ribbed panels with a vertical light
    for k in range(4):
        a = 45 + 90 * k
        x, z = d2(a)
        n = Vector((x, 0, z))
        t = Vector((0, 1, 0)).cross(n)
        f = Pen(b, bone_frame(tuple(n * DIAG), tuple(t), Y, tuple(n)))
        half = CUT * 0.7071 - 0.02
        f.span((-half, half), (0.52, EAVE - 0.26), (-0.02, 0.03), "graphite", 0.0, lv=2)
        if a == GAUGE_A:
            continue                       # the fill gauge stands on this face
        for j in range(4):
            u = -half + (j + 0.5) * 2 * half / 4
            f.span((u - 0.04, u + 0.04), (0.6, EAVE - 0.34), (0.03, 0.07), "collect_dark", 0.0, lv=1)
        f.span((-0.02, 0.02), (0.8, 2.4), (0.07, 0.08), "glow_cyan", 0.0, lv=0)
    # front: door, window; back: window
    f = wall(b, SIDES["front"])
    f.span((-0.25, 0.75), (0.52, 2.2), (HW - 0.06, HW - 0.04), "graphite_dark", 0.0, lv=1)
    for u0, u1 in ((-0.23, 0.24), (0.26, 0.73)):
        f.panel((u0, u1), (0.54, 2.16), (HW - 0.05, HW), "hull", bevel=0.01, lv=1)
        f.span((u0 + 0.08, u1 - 0.08), (1.5, 2.0), (HW, HW + 0.006), "glass", 0.0, lv=0)
    f.span((0.19, 0.22), (1.15, 1.4), (HW, HW + 0.03), "chrome", 0.0, lv=0)
    f.span((0.28, 0.31), (1.15, 1.4), (HW, HW + 0.03), "chrome", 0.0, lv=0)
    f.span((-0.31, 0.81), (2.2, 2.27), (HW - 0.01, HW + 0.08), "graphite", 0.0, lv=1)
    f.hazard((0.25, 0.47, HW + 0.03), (1.0, 0.08, 0.02), 5, lv=0)
    window(f, 0.95, 1.65, 1.3, 2.3)
    f = wall(b, SIDES["back"])
    window(f, 0.65, 1.45, 1.3, 2.3)
    # side walls: louvres beside the outlets
    for side in ("right", "left"):
        f = wall(b, SIDES[side])
        for u in (-1.05, 1.05):
            f.louvre((u - 0.3, u + 0.3), (1.9, 2.5), (HW - 0.01, HW + 0.05), 4, lv=0)
            f.louvre((u - 0.3, u + 0.3), (0.7, 1.3), (HW - 0.01, HW + 0.05), 4, lv=0)


def window(f, u0, u1, v0, v1):
    f.span((u0 + 0.06, u1 - 0.06), (v0 + 0.06, v1 - 0.06), (HW - 0.03, HW - 0.015), "glass", 0.0, lv=1)
    f.window((u0, u1), (v0, v1), (HW - 0.04, HW + 0.06), cols=2, frame="graphite", lip="safety", bar=0.07, cut=0.12)


# ------------------------------------------------------------------ roof pad
def pad(r, b):
    q = plan(b)
    q.plate(cut_rect(-HW - 0.09, HW + 0.09, -HW - 0.09, HW + 0.09, CUT + 0.04), EAVE + 0.02, PAD - 0.07, "graphite", 0.03, lv=2)
    # pad plate in five pieces around the hatch
    w = (PAD - 0.07, PAD)
    q.holed((-0.9, 0.9), (-0.9, 0.9), w, (0, 0), HATCH_R + 0.04, "pad", lv=2)
    q.plate(cut_rect(-HW, HW, 0.9, HW, CUT, "cd"), w[0], w[1], "pad", 0.0, lv=2)
    q.plate(cut_rect(-HW, HW, -HW, -0.9, CUT, "ab"), w[0], w[1], "pad", 0.0, lv=2)
    q.plate(cut_rect(-HW, -0.9, -0.9, 0.9, 0.0), w[0], w[1], "pad", 0.0, lv=2)
    q.plate(cut_rect(0.9, HW, -0.9, 0.9, 0.0), w[0], w[1], "pad", 0.0, lv=2)
    # curb round the pad, broken at the ladder (back)
    for side, n in SIDES.items():
        f = wall(b, n)
        spans = ((-EDGE, -0.35), (0.35, EDGE)) if side == "back" else ((-EDGE, EDGE),)
        for u0, u1 in spans:
            f.span((u0, u1), (PAD, PAD + 0.08), (HW - 0.12, HW + 0.02), "safety", 0.012, lv=1)
            f.span((u0 + 0.08, u1 - 0.08), (PAD + 0.03, PAD + 0.05), (HW + 0.02, HW + 0.028), "glow_cyan", 0.0, lv=0)
    for k in range(4):
        a = 45 + 90 * k
        x, z = d2(a)
        n = Vector((x, 0, z))
        t = Vector((0, 1, 0)).cross(n)
        f = Pen(b, bone_frame(tuple(n * (DIAG + 0.02)), tuple(t), Y, tuple(n)))
        half = CUT * 0.7071 - 0.02
        f.span((-half, half), (PAD, PAD + 0.08), (-0.12, 0.02), "safety", 0.0, lv=1)
    # markings: hazard ring round the hatch, landing circle, crosshair strips
    p = Pen(b)
    p.ring((0, PAD, 0), Y, HATCH_R + 0.05, HATCH_R + 0.16, 0.0, 0.005, "hazard", 48, 0, lv=1)
    p.ring((0, PAD, 0), Y, 1.48, 1.54, 0.0, 0.005, "hull", 64, 0, lv=0)
    for k in range(4):
        a = 90 * k
        x, z = d2(a)
        f = Pen(b, bone_frame((0, 0, 0), (-z, 0, x), (x, 0, z), Y))
        f.plate([(-0.035, 0.72), (0.035, 0.72), (0.035, 0.94), (-0.035, 0.94)], PAD, PAD + 0.005, "collect_light", 0.0, lv=0)
        f.plate([(-0.14, 1.84), (0.0, 1.98), (0.14, 1.84), (0.14, 1.92), (0.0, 2.06), (-0.14, 1.92)], PAD, PAD + 0.005, "hazard", 0.0, lv=0)
    # running light ring in its groove (always on: guides the drones home)
    p.ring((0, PAD, 0), Y, 1.08, 1.24, 0.0, 0.006, "graphite_dark", 64, 0, lv=1)
    ring = r.moving("Landelichtring", (0, PAD + 0.008, 0), b, "Spin", Y, -45, "always", "running lights in the pad ring circle to guide the drones home")
    g = Pen(ring)
    g.ring((0, PAD + 0.008, 0), Y, 1.105, 1.215, 0.0, 0.012, "graphite", 64, 0, lv=1)
    for k in range(16):
        a = 22.5 * k
        x, z = d2(a)
        f = Pen(ring, L.radial_frame((x * 1.16, 0, z * 1.16), (x, 0, z)))
        f.box((0, PAD + 0.023, 0), (0.1, 0.006, 0.05), "glow_cyan" if k % 4 else "glow_amber", bevel=0, lv=0)
    r.anchor("Start", (0, PAD, 0), b)
    hatch(r, b)
    # pop-up landing lights on the axes, outside the drone's place
    for i in range(4):
        x, z = d2(90 * i)
        c = Vector((x * 1.64, PAD, z * 1.64))
        p.ring(tuple(c), Y, 0.066, 0.1, 0.0, 0.06, "graphite", 14, 0.006, lv=1)
        p.ring(tuple(c + Vector((0, 0.045, 0))), Y, 0.098, 0.11, 0.0, 0.02, "safety", 14, 0, lv=0)
        light = r.moving(f"Landelicht{i}", tuple(c + Vector((0, 0.006, 0))), b, "Slide", Y, 0.12, "power",
                         f"landing light {i} rises from its collar when the station gets power")
        g = Pen(light)
        g.tube(tuple(c + Vector((0, 0.006, 0))), tuple(c + Vector((0, 0.11, 0))), 0.058, "graphite_dark", 12, chamfer=0, lv=1)
        g.lathe(tuple(c + Vector((0, 0.11, 0))), Y, [(0, 0), (0.06, 0), (0.055, 0.04), (0.03, 0.06), (0, 0.065)], "glow_amber" if i % 2 else "glow_cyan", 12, lv=1)


def hatch(r, b):
    """Unloading hatch in the middle of the pad: funnel below, two leaves that slide apart while a drone lowers its pod."""
    p = Pen(b)
    p.lathe((0, PAD - 0.62, 0), Y, [(0, 0), (0.18, 0), (HATCH_R + 0.02, 0.5), (HATCH_R + 0.02, 0.62), (HATCH_R - 0.02, 0.62), (HATCH_R - 0.02, 0.52),
                                     (0.14, 0.04), (0, 0.04)], "graphite_dark", 28, lv=1)
    p.ring((0, PAD - 0.3, 0), Y, 0.3, 0.34, 0, 0.02, "glow_cyan", 24, 0, lv=0)
    p.ring((0, PAD - 0.05, 0), Y, HATCH_R, HATCH_R + 0.06, 0.0, 0.065, "safety", 28, 0, lv=1)
    for s in (-1, 1):
        # guide rails under the leaves
        p.box((s * 0.75, PAD + 0.005, 0), (0.6, 0.01, HATCH_R * 2 + 0.16), "graphite", bevel=0, lv=0)
    for i, s in enumerate((-1, 1)):
        leaf = r.moving(f"Lukenklappe{i}", (s * 0.01, PAD + 0.02, 0), b, "Slide", X, s * 0.52, "working",
                        "hatch leaf slides aside while a drone lowers its load into the station")
        g = plan(leaf)
        half = [(s * 0.005, -HATCH_R - 0.06)] + [(s * (HATCH_R + 0.06) * math.sin(math.radians(a)), -(HATCH_R + 0.06) * math.cos(math.radians(a)))
                                                for a in range(15, 166, 15)] + [(s * 0.005, HATCH_R + 0.06)]
        if s < 0:
            half = half[::-1]
        g.plate(half, PAD + 0.01, PAD + 0.05, "collect_light", 0.0, lv=2)
        g.plate([(s * 0.005, -0.3), (s * 0.06, -0.3), (s * 0.06, 0.3), (s * 0.005, 0.3)], PAD + 0.05, PAD + 0.056, "hazard", 0.0, lv=0)
        g.plate([(s * 0.18, -0.05), (s * 0.34, -0.05), (s * 0.34, 0.05), (s * 0.18, 0.05)], PAD + 0.05, PAD + 0.058, "graphite", 0.0, lv=0)


# ------------------------------------------------------------------ pad corners
def corners(r, b):
    p = Pen(b)
    # crate locator: directional array that turns round while the station has power
    x, z = LOCATOR
    L.mast(b, (x, PAD, z), 3.78, 0.06)
    p.lathe((x, 3.76, z), Y, [(0, 0), (0.13, 0), (0.13, 0.05), (0.09, 0.08), (0, 0.08)], "graphite", 14, lv=1)
    loc = r.moving("Kistenpeiler", (x, 3.84, z), b, "Spin", Y, 40, "power", "crate locator array sweeps round, listening for the robot boxes")
    g = Pen(loc)
    g.tube((x, 3.84, z), (x, 3.92, z), 0.045, "graphite", 10, lv=1)
    boom = Pen(loc, bone_frame((x, 3.98, z), X, Y, Z))
    boom.span((-0.42, 0.42), (-0.03, 0.03), (-0.03, 0.03), "collect_dark", 0.0, lv=1)
    for k in range(6):
        u = -0.36 + k * 0.144
        half = 0.2 - k * 0.022
        boom.span((u - 0.012, u + 0.012), (-0.012, 0.012), (-half, half), "chrome", 0.0, lv=0)
    boom.span((0.38, 0.46), (-0.06, 0.06), (-0.06, 0.06), "safety", 0.0, lv=1)
    boom.span((0.462, 0.47), (-0.035, 0.035), (-0.035, 0.035), "glow_cyan", 0.0, lv=0)
    boom.span((-0.5, -0.4), (-0.07, 0.07), (-0.07, 0.07), "graphite_dark", 0.0, lv=1)
    # beacon on the back right
    x, z = BEACON
    L.mast(b, (x, PAD, z), 3.72, 0.06)
    L.beacon(r, b, (x, 3.84, z), name="Warnleuchte", code=False, hint="beacon turns while the station works", cage=0.235)
    # dish on the front left, windsock on the front right
    L.dish(r, b, (DISH[0], PAD, DISH[1]), 0.24, "dish looks to and fro while drones are out")
    x, z = SOCK
    L.mast(b, (x, PAD, z), 3.98, 0.045, collars=False)
    p.lathe((x, 3.98, z), Y, [(0, 0), (0.06, 0.0), (0.04, 0.04), (0, 0.05)], "safety", 10, lv=0)
    sock = r.moving("Windsack", (x, 3.86, z), b, "Turn", Y, 70, "swing", "windsock swings round its mast as the drones come and go")
    g = Pen(sock)
    g.ring((x, 3.83, z), Y, 0.053, 0.075, 0.0, 0.06, "graphite", 12, 0, lv=1)
    d = Vector((-1, 0, 0))
    base = Vector((x - 0.07, 3.86, z))
    for k in range(4):
        g.lathe(tuple(base + d * k * 0.12), tuple(d), [(0.09 - 0.011 * k, 0), (0.09 - 0.011 * (k + 1), 0.12), (0.08 - 0.011 * (k + 1), 0.12), (0.08 - 0.011 * k, 0)],
                "safety" if k % 2 == 0 else "hull", 14, lv=1)
    g.tube((x - 0.045, 3.86, z), (x - 0.07, 3.86, z), 0.02, "graphite", 6, lv=0)


# ------------------------------------------------------------------ outlets, ladder, front
def outlets(r, b):
    S.outlet(r, b, 0, (OUT_FACE, 1.0, 0), X, "outlet_a", "Port_Out", wide=0.74, high=0.8, depth=OUT_DEPTH)
    p = Pen(b)
    p.tube((2.62, DECK, 0), (2.62, 0.58, 0), 0.05, "graphite", 10, lv=1)
    # -x: blind panel until level 2 brings outlet B
    f = wall(b, SIDES["left"])
    f.plate(cut_rect(-0.36, 0.36, 0.6, 1.4, 0.08), HW + 0.03, HW + 0.08, "collect_dark", 0.01, lv=1)
    for k in range(4):
        f.screw((-0.26 + (k % 2) * 0.52, 0.7 + (k // 2) * 0.6, HW + 0.08), Z, 0.018)
    f.span((-0.2, 0.2), (0.96, 1.04), (HW + 0.08, HW + 0.09), "outlet_b", 0.0, lv=0)


def outlet_b(r):
    mark = next(q for q in r.parts if q.name == "Stufe2")
    p = r.part("AuslassB", pivot=(-OUT_FACE, 1.0, 0), parent=mark)
    S.outlet(r, p, 1, (-OUT_FACE, 1.0, 0), (-1, 0, 0), "outlet_b", "Port_Out_B", wide=0.74, high=0.8, depth=OUT_DEPTH,
             hint="lens ring of outlet B turns while it hands out (outlet B comes with level 2)")
    Pen(p).tube((-2.62, DECK, 0), (-2.62, 0.58, 0), 0.05, "graphite", 10, lv=1)


def ladder(b):
    p = Pen(b)
    S.ladder(p, 0.0, -HW - 0.2, -HW, DECK, PAD + 0.62, cage_from=2.0, colour="chrome", wall_from=0.7, cage_r=0.3)
    for s in (-1, 1):
        x = s * 0.22
        p.tube((x, PAD + 0.62, -HW - 0.2), (x, PAD + 0.62, -HW + 0.1), 0.025, "chrome", 8, lv=1)
        p.tube((x, PAD + 0.62, -HW + 0.1), (x, PAD, -HW + 0.1), 0.025, "chrome", 8, lv=1)


def front(r, b):
    p = Pen(b)
    z = HW + 0.5
    L.console(r, b, CONSOLE_X, z, 1.0, 0.95, "a collection drone circles the station as a hologram over the desk", "collect", (CONSOLE_X, 1.05, z + 0.12))
    f = wall(b, SIDES["front"])
    L.marks(r, b, (CONSOLE_X - 0.3, 2.45, HW + 0.075), LEVELS)
    f.plate(cut_rect(CONSOLE_X - 0.5, CONSOLE_X + 0.5, 2.27, 2.63, 0.05), HW + 0.02, HW + 0.05, "graphite", 0.008, lv=1)
    # fill gauge: telescoping column in a housing on the front left cut corner face
    gx, gz = d2(GAUGE_A)
    gn = Vector((gx, 0, gz))
    gframe = bone_frame(tuple(gn * (DIAG - 0.04)), tuple(Vector((0, 1, 0)).cross(gn)), Y, tuple(gn))
    fp = Pen(b, gframe)
    fp.plate(cut_rect(-0.16, 0.16, 0.52, 2.62, 0.05), 0.04, 0.16, "graphite", 0.01, lv=1)
    fp.span((-0.1, 0.1), (0.62, 2.52), (0.16, 0.17), "collect_dark", 0.0, lv=1)
    for k in range(9):
        y = 0.75 + k * 0.2
        fp.span((0.06, 0.13), (y - 0.008, y + 0.008), (0.16, 0.18), "safety" if k % 4 == 0 else "hull", 0.0, lv=0)
    parent = b
    for k in range(3):
        half = 0.07 - k * 0.012
        depth = (0.17 + k * 0.006, 0.24 - k * 0.006)
        piv = tuple(fp.at((0, 1.25, (depth[0] + depth[1]) / 2)))
        seg = r.moving(f"Pegel0_{k}", piv, parent, "Slide", Y, 0.4, "fill", f"fill gauge segment {k + 1} of 3: rises 0.4 m at full fill", bright=True)
        q = Pen(seg, gframe)
        q.span((-half, half), (0.6, 1.25), depth, "graphite", 0.006, lv=1)
        q.span((-half + 0.012, half - 0.012), (0.64, 1.2), (depth[1] - 0.004, depth[1] + 0.004), "glow_cyan", 0.0, lv=1)
        q.span((-half - 0.006, half + 0.006), (1.21, 1.25), (depth[0] - 0.004, depth[1] + 0.004), "safety", 0.0, lv=1)
        parent = seg
    fp.span((-0.16, 0.16), (2.56, 2.64), (0.0, 0.2), "safety", 0.0, lv=1)
    L.gauge(r, b, (1.3, 1.0, HW + 0.08), 0.15, "Zeiger", "fill", -240, "fill dial of the station's store: empty = up left, full = right", axis=Z)
    f.plate(cut_rect(1.05, 1.55, 0.75, 1.25, 0.05), HW + 0.02, HW + 0.05, "hull", 0.008, lv=1)
    L.lamp(r, b, LAMP, post_from=DECK)
    L.bumper(b, -2.7, 2.7)
    L.bumper(b, 2.7, -2.7)
    p.hose([(CONSOLE_X + 0.3, 0.3, HW + 0.1), (CONSOLE_X + 0.55, 0.3, HW + 0.16), (CONSOLE_X + 0.7, 0.34, HW + 0.08)], 0.03, "hose", 0.1, 7, lv=0)


# ------------------------------------------------------------------ build
def build(r):
    b = r.part("Rumpf")
    L.deck(r, b, 5.9, 5.9)
    hall(r, b)
    pad(r, b)
    corners(r, b)
    outlets(r, b)
    ladder(b)
    front(r, b)
    outlet_b(r)
    colliders(r)


def colliders(r):
    r.collider("Sockel", (0, DECK / 2, 0), (5.9, DECK, 5.9))
    r.collider("Halle", (0, (DECK + PAD) / 2, 0), (2 * HW + 0.2, PAD - DECK, 2 * HW + 0.2))
    r.collider("Pult", (CONSOLE_X, 0.72, HW + 0.28), (1.12, 0.96, 0.56))
    r.collider("Pegel", (-1.72, 1.6, 1.72), (0.5, 2.2, 0.5))
    r.collider("Lampe", (LAMP[0], 1.15, LAMP[2]), (0.34, 1.9, 0.34))
    r.collider("Poller", (-2.7, 0.37, 2.7), (0.26, 0.26, 0.26))
    r.collider("Poller2", (2.7, 0.37, -2.7), (0.26, 0.26, 0.26))
    r.collider("AuslassA", (2.68, 1.07, 0), (0.66, 1.66, 0.84))
    r.collider("AuslassB", (-2.68, 1.07, 0), (0.66, 1.66, 0.84))
    r.collider("Leiter", (0, (DECK + PAD + 0.62) / 2, -HW - 0.22), (0.66, PAD + 0.62 - DECK, 0.66))
    r.collider("Peiler", (LOCATOR[0], 3.7, LOCATOR[1]), (0.5, 0.8, 0.5))
    r.collider("Leuchtfeuer", (BEACON[0], 3.7, BEACON[1]), (0.34, 0.8, 0.34))
    r.collider("Antenne", (DISH[0], 3.6, DISH[1]), (0.8, 0.6, 0.5))
    r.collider("Windsack", (SOCK[0], 3.65, SOCK[1]), (0.3, 0.7, 0.3))
