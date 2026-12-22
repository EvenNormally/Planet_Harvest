"""g18 Frachtdock (Building_CargoDock): 4 x 4 cells (8 x 8 m), 6 m tall, three levels (plan LOGISTIKNETZ §11.4, #305).

Unity space, metres, +z = front (console, door, status lamp, level marks), origin = footprint centre at the foot. The catalogue
keeps a free 4 x 4 cell pad on the LEFT (-x) of the footprint (BuildingCatalog "dock", Reserved): the vehicle parks there. The
model stays inside its own 8 x 8 m in every pose: the loading gantry on the -x strip of the footprint faces the pad, its
bridge travels at most to the footprint edge.

Points the game looks up (Buildings/BuildingModels.AddLogisticsPorts): "Port_In" (1.44, 6.4, 0) over the inlet lens on the roof
buffer drum, "Port_Out" = outlet A (4.3, 1, 2) and "Port_Out_B" (4.3, 1, -2) on the right side, "Port_Out_C" (0, 1, -4.3) at
the back (B and C exactly where the game puts its own points; it reads only Port_Out from the model so far), "Bedienpult" in
front of the console, status lamp on a post at the front right corner, level marks Stufe1..3 on the front wall.

A loading hall (mustard cladding between graphite pilasters) with a roll gate on the pad side (four telescoping slats, rubber
bumpers, dock lights), a buffer drum with the inlet lens on the roof, three beam outlets (A orange, B cyan, C lime). In front
of the gate the gantry: two legs at the footprint's left corners, girders to the hall roof, a travelling bridge
(Kranbruecke, slides towards the pad while working), a trolley (Laufkatze, swings along z) and a telescoping loading chute
(Ruessel0..2, lowers while working). Ladder to the roof on +x, dish, vent fans, beacon and flood lights on the gantry.

Rest pose = idle, gate closed, bridge at the hall, chute up. Moving parts: see r.moving(...) (gebaeude_kit MOTION TABLE).
"""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import K, PLAN, Pen, X, Y, Z, bone_frame, cut_rect
import g_hilfe_logistik as L
import g_hilfe_lager as S
import pump_kit as P

K.PALETTE.update({
    "dock": (P.hexc("#D99A2E"), K.PAINTED),
    "dock_dark": (P.hexc("#9C6A1C"), K.PAINTED),
    "dock_light": (P.hexc("#F0C46A"), K.PAINTED),
})

NAME = "Building_CargoDock"
DESCRIPTION = ("Frachtdock 8 x 8 m, 6 m hoch, freie Abstellflaeche links (-x): Ladehalle mit Rolltor zur Flaeche, Prallpuffern und "
               "Docklichtern, Ladeportal mit verfahrbarer Bruecke, Laufkatze und Teleskop-Ladeduese, Puffertrommel mit Einlasslinse "
               "auf dem Dach (Port_In), Auslaesse A und B rechts (Port_Out, Port_Out_B), C hinten (Port_Out_C), Pult, Leiter, "
               "Antenne, Luefter, Warnleuchte. Bewegte Teile siehe moving.")
SIZE = 8.0
FOOTPRINT = (8.0, 8.0)
HEIGHT = 6.0
LEVELS = 3
PARTS = ("Rumpf", "Portal", "Kranbruecke", "Laufkatze", "Ruessel0", "Ruessel1", "Ruessel2")
ANCHORS = ("Port_In", "Port_Out_B", "Port_Out_C")
AO_REACH = 0.45

DECK = 0.24
HX0, HX1 = -1.7, 3.55          # hall x
ZB, ZF = -3.55, 3.3            # hall z (back, front)
EAVE, ROOF = 4.0, 4.26         # top of the walls, top of the roof slab
GATE = (-1.75, 1.75, 3.42)     # roll gate z0, z1, top
RECESS = 0.55                  # depth of the gate recess
GX, GZ = -3.62, 3.5            # gantry legs
GIRDER = (4.86, 5.2)
BRIDGE_X = -2.45               # bridge at rest
BRIDGE_RUN = -0.9              # bridge travel while working (stays inside the footprint)
DRUM = (1.44, 0.0)
DRUM_R, DRUM_RA = 1.22, 1.3
DRUM_TOP = 5.18
LENS_Y = 5.66
OUTLETS = ((0, (3.54, 1.0, 2.0), (1, 0, 0), "outlet_a", "Port_Out"), (1, (3.54, 1.0, -2.0), (1, 0, 0), "outlet_b", "Port_Out_B"),
           (2, (0.0, 1.0, -3.54), (0, 0, -1), "outlet_c", "Port_Out_C"))
LADDER = (3.74, 0.0)
LAMP = (3.62, 2.25, 3.66)
CONSOLE_X = 0.55

CLEAR = (
    ("beam to Port_Out", (4.04, 0.8, 1.8), (4.6, 1.2, 2.2), ()),
    ("beam to Port_Out_B", (4.04, 0.8, -2.2), (4.6, 1.2, -1.8), ()),
    ("beam to Port_Out_C", (-0.2, 0.8, -4.6), (0.2, 1.2, -4.04), ()),
    ("beam to Port_In", (DRUM[0] - 0.3, 5.86, -0.3), (DRUM[0] + 0.3, 6.6, 0.3), ()),
    ("place in front of the console", (CONSOLE_X - 0.6, DECK + 0.05, 3.96), (CONSOLE_X + 0.6, 2.0, 4.6), ()),
    ("vehicle lane in front of the gate", (-3.95, DECK + 0.02, -1.6), (HX0 - 0.35, 3.3, 1.6), ("Ruessel2",)),
)
UNCOVERED_OK = ("Hologramm",)

VIEWS = (
    ("vorne", (-10.5, 6.4, 12.4), (0.0, 2.6, 0.3), 40, (-0.6, 0, 4.6, 200)),
    ("hinten", (11.6, 7.0, -11.2), (0.2, 2.6, 0.0), 40, (2.4, 0, -4.6, 30)),
    ("oben", (-5.6, 17.0, 7.6), (0.0, 3.0, 0.0), 42, None),
    ("rampe", (-11.6, 3.4, 3.4), (-1.6, 2.6, 0.0), 40, (-5.0, 0, 1.6, 90)),
    ("auslass", (10.4, 3.0, 4.6), (2.0, 1.8, 0.0), 40, (4.7, 0, -0.9, 260)),
)
WORK_VIEWS = (
    ("rampe", (-11.6, 3.4, 3.4), (-1.6, 2.6, 0.0), 40, (-5.0, 0, 1.6, 90)),
    ("vorne", (-10.5, 6.4, 12.4), (0.0, 2.6, 0.3), 40, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.6, "fill": 0.6}
WORK_SECONDS = 0.35


def plan(part, y=0.0):
    return Pen(part, Matrix.Translation((0, y, 0)) @ PLAN)


def wall(part, side):
    """Pen on a hall wall: u along it (world x on front, -x on back, -z on right, +z on left), v up, w outwards (0 = face)."""
    o, d = {"front": ((0, 0, ZF), (0, 0, 1)), "back": ((0, 0, ZB), (0, 0, -1)), "right": ((HX1, 0, 0), (1, 0, 0)),
            "left": ((HX0, 0, 0), (-1, 0, 0))}[side]
    D = Vector(d)
    return Pen(part, bone_frame(o, tuple(Vector((0, 1, 0)).cross(D)), Y, tuple(D)))


# ------------------------------------------------------------------ hall
def clad(f, u0, u1, holes, v0=0.5, v1=EAVE - 0.3, colour="dock"):
    """Cladding slab of a wall from u0 to u1 with rectangular openings (u0, u1, v0, v1); light band at 1.7 m."""
    f.core((u0, u1), (v0, v1), (-0.02, 0.04), holes, colour, lv=2)
    pieces = [(u0 + 0.1, u1 - 0.1)]
    for h in holes:
        if h[2] < 1.76 and h[3] > 1.64:
            pieces = [q for p in pieces for q in ((p[0], min(p[1], h[0] - 0.08)), (max(p[0], h[1] + 0.08), p[1])) if q[1] - q[0] > 0.15]
    for a, b in pieces:
        f.span((a, b), (1.64, 1.72), (0.04, 0.05), "dock_light", 0.0, lv=0)


def hall(r, b):
    q = plan(b)
    # inner block (the gate recess stays open), plinth band, frieze, roof slab
    q.plate(cut_rect(HX0 + RECESS, HX1 - 0.02, ZB + 0.02, ZF - 0.02, 0.0), DECK, EAVE, "hull_shade", 0.0, lv=2)
    q.plate(cut_rect(HX0 - 0.06, HX1 + 0.06, ZB - 0.06, ZF + 0.06, 0.3, "bc"), DECK, 0.5, "dock_dark", 0.02, lv=2)
    q.plate(cut_rect(HX0 - 0.05, HX1 + 0.05, ZB - 0.05, ZF + 0.05, 0.3, "bc"), EAVE - 0.3, EAVE, "hull", 0.015, lv=2)
    q.plate(cut_rect(HX0 - 0.065, HX1 + 0.065, ZB - 0.065, ZF + 0.065, 0.31, "bc"), EAVE - 0.22, EAVE - 0.16, "petrol", 0.0, lv=1)
    q.plate(cut_rect(HX0 - 0.1, HX1 + 0.1, ZB - 0.1, ZF + 0.1, 0.34, "bc"), EAVE, ROOF, "graphite", 0.03, lv=2)
    # walls
    f = wall(b, "front")
    clad(f, HX0, HX1, [(1.9, 2.9, 0.5, 2.6), (-1.2, 0.0, 1.4, 2.6)])
    f = wall(b, "back")
    clad(f, -HX1, -HX0, [(-0.5, 0.5, 0.5, 1.5), (-2.9, -1.6, 1.4, 2.6)])
    f = wall(b, "right")
    clad(f, -ZF, -ZB, [(-2.45, -1.55, 0.5, 1.5), (1.55, 2.45, 0.5, 1.5), (-0.6, 0.6, 0.5, 3.6)])
    f = wall(b, "left")
    clad(f, ZB, ZF, [(GATE[0], GATE[1], 0.5, GATE[2])])
    # pilasters and frieze lights on every wall
    for side, us in (("front", (HX0 + 0.08, 1.1, 1.82, 2.98, HX1 - 0.08)), ("back", (-HX1 + 0.08, -1.35, -0.62, 0.62, -HX0 - 0.08)),
                     ("right", (-ZF + 0.08, -1.0, 1.0, -ZB - 0.08)), ("left", (ZB + 0.08, -2.6, GATE[0] - 0.1, GATE[1] + 0.1, 2.6, ZF - 0.08))):
        f = wall(b, side)
        for u in us:
            f.span((u - 0.07, u + 0.07), (0.46, EAVE - 0.28), (-0.01, 0.1), "graphite", 0.012, lv=1)
            f.screw((u, 0.7, 0.1), Z, 0.018)
            f.screw((u, EAVE - 0.5, 0.1), Z, 0.018)
        lo, hi = min(us), max(us)
        f.span((lo + 0.2, hi - 0.2), (EAVE - 0.12, EAVE - 0.08), (0.05, 0.062), "glow_amber", 0.0, lv=0)
    # windows
    f = wall(b, "front")
    window(f, -1.2, 0.0, 1.4, 2.6)
    f = wall(b, "back")
    window(f, -2.9, -1.6, 1.4, 2.6)
    # door at the front right
    f = wall(b, "front")
    f.span((1.9, 2.9), (0.5, 2.6), (-0.06, -0.04), "graphite_dark", 0.0, lv=1)
    for u0, u1 in ((1.92, 2.39), (2.41, 2.88)):
        f.panel((u0, u1), (0.52, 2.56), (-0.05, 0.0), "hull", bevel=0.01, lv=1)
        f.span((u0 + 0.1, u1 - 0.1), (1.9, 2.4), (0.0, 0.006), "glass", 0.0, lv=0)
    f.span((2.33, 2.36), (1.3, 1.55), (0.0, 0.03), "chrome", 0.0, lv=0)
    f.span((2.44, 2.47), (1.3, 1.55), (0.0, 0.03), "chrome", 0.0, lv=0)
    f.span((1.84, 2.96), (2.6, 2.68), (-0.01, 0.08), "graphite", 0.0, lv=1)
    f.hazard((2.4, 0.42, 0.03), (1.0, 0.08, 0.02), 5, lv=0)
    # right wall: louvres, the ladder bay
    f = wall(b, "right")
    for u in (-2.0, 2.0):
        f.louvre((u - 0.4, u + 0.4), (2.2, 3.0), (-0.01, 0.04), 5, lv=0)
    f.span((-0.6, 0.6), (0.5, 3.6), (-0.02, 0.0), "dock_dark", 0.0, lv=1)
    # back: a hatch behind outlet C
    f = wall(b, "back")
    f.span((-0.5, 0.5), (0.5, 1.5), (-0.02, 0.0), "dock_dark", 0.0, lv=1)
    roof_edge(b)


def window(f, u0, u1, v0, v1):
    f.span((u0 + 0.06, u1 - 0.06), (v0 + 0.06, v1 - 0.06), (-0.03, -0.015), "glass", 0.0, lv=1)
    f.window((u0, u1), (v0, v1), (-0.04, 0.06), cols=2, frame="graphite", lip="petrol", bar=0.07, cut=0.12)


def roof_edge(b):
    p = Pen(b)
    q = plan(b)
    # curb round the roof
    for x0, x1, z0, z1 in ((HX0 - 0.1, HX1 + 0.1, ZF - 0.04, ZF + 0.1), (HX0 - 0.1, HX1 + 0.1, ZB - 0.1, ZB + 0.04),
                           (HX0 - 0.1, HX0 + 0.04, ZB - 0.1, ZF + 0.1), (HX1 - 0.04, HX1 + 0.1, ZB - 0.1, ZF + 0.1)):
        q.plate(cut_rect(x0, x1, z0, z1), ROOF, ROOF + 0.14, "dock_dark", 0.0, lv=1)
    # roof deck plates
    if p.lod == 0:
        for i in range(5):
            for k in range(6):
                x0 = HX0 + 0.1 + i * (HX1 - HX0 - 0.2) / 5
                z0 = ZB + 0.1 + k * (ZF - ZB - 0.2) / 6
                q.plate(cut_rect(x0 + 0.015, x0 + (HX1 - HX0 - 0.2) / 5 - 0.015, z0 + 0.015, z0 + (ZF - ZB - 0.2) / 6 - 0.015), ROOF, ROOF + 0.012,
                        "roofing", 0.0, lv=0)


# ------------------------------------------------------------------ roll gate on the pad side
def gate(r, b):
    f = wall(b, "left")
    z0, z1, top = GATE
    # recess: dark back wall, jambs, lintel with the roll housing
    back = Pen(b, bone_frame((HX0 + RECESS, 0, 0), (0, 0, 1), Y, (-1, 0, 0)))
    back.span((z0, z1), (DECK, top), (-0.02, 0.0), "graphite_dark", 0.0, lv=2)
    for zz in (z0, z1):
        b_ = Pen(b)
        b_.box((HX0 + RECESS / 2, (DECK + top) / 2, zz), (RECESS, top - DECK, 0.06), "hull_shade", bevel=0.0, lv=2)
    f.span((z0 - 0.14, z1 + 0.14), (top, top + 0.36), (-0.02, 0.2), "dock_dark", 0.02, lv=2)
    f.span((z0 - 0.15, z1 + 0.15), (top + 0.14, top + 0.2), (0.2, 0.21), "glow_amber", 0.0, lv=0)
    for s, zz in ((-1, z0), (1, z1)):
        f.span(tuple(sorted((zz, zz + s * 0.14))), (DECK, top), (-0.02, 0.16), "graphite", 0.01, lv=1)
        f.span(tuple(sorted((zz + s * 0.14, zz + s * 0.18))), (DECK + 0.05, top - 0.05), (0.0, 0.17), "safety", 0.0, lv=1)
    # telescoping slats: the lowest travels furthest, all end stacked under the lintel
    n = 4
    h = (top - DECK - 0.04) / n
    for k in range(n):
        y0 = DECK + 0.02 + k * h
        rise = (n - 1 - k) * h
        w = (0.02 + k * 0.025, 0.04 + k * 0.025)
        if rise > 0:
            part = r.moving(f"Tor{k}", (HX0 - (w[0] + w[1]) / 2, y0, 0), b, "Slide", Y, round(rise, 4), "gate",
                            f"gate slat {k + 1} of {n} rises {rise:.2f} m (telescoping roll gate, the lowest travels furthest)")
        else:
            part = b
        g = wall(part, "left")
        g.span((z0 + 0.02, z1 - 0.02), (y0, y0 + h - 0.01), w, "hull" if k % 2 else "hull_shade", 0.006, lv=2)
        for j in range(3):
            g.span((z0 + 0.06, z1 - 0.06), (y0 + h * (j + 1) / 4 - 0.01, y0 + h * (j + 1) / 4 + 0.01), (w[1], w[1] + 0.006), "graphite", 0.0, lv=0)
        if k == 0:
            g.hazard(((z0 + z1) / 2, y0 + 0.12, w[1] + 0.01), (z1 - z0 - 0.1, 0.12, 0.012), 10, lv=0)
            g.span((-0.15, 0.15), (y0 + 0.3, y0 + 0.36), (w[1], w[1] + 0.03), "chrome", 0.0, lv=0)
    # rubber bumpers and dock lights beside the gate
    p = Pen(b)
    for zz in (z0 - 0.42, z1 + 0.42):
        p.box((HX0 - 0.12, 0.85, zz), (0.24, 0.6, 0.3), "graphite_dark", bevel=0.04, lv=1)
        p.box((HX0 - 0.03, 0.85, zz), (0.06, 0.7, 0.36), "graphite", bevel=0.0, lv=1)
        for k in range(3):
            p.box((HX0 - 0.245, 0.65 + k * 0.2, zz), (0.012, 0.06, 0.26), "hazard", bevel=0, lv=0)
    for s, zz in ((-1, z0 - 0.55), (1, z1 + 0.55)):
        p.box((HX0 - 0.08, 2.7, zz), (0.16, 0.12, 0.12), "graphite", bevel=0.0, lv=1)
        p.tube((HX0 - 0.12, 2.7, zz), (HX0 - 0.34, 2.62, zz - s * 0.12), 0.03, "graphite", 8, lv=0)
        p.box((HX0 - 0.38, 2.6, zz - s * 0.14), (0.14, 0.14, 0.2), "dock_dark", rot=(0, 0, -20), bevel=0.01, lv=1)
        p.box((HX0 - 0.452, 2.58, zz - s * 0.14), (0.01, 0.1, 0.15), "glow_warm", rot=(0, 0, -20), bevel=0, lv=0)
    # traffic lights above the bumpers
    for zz in (z0 - 0.42, z1 + 0.42):
        p.box((HX0 - 0.06, 1.75, zz), (0.12, 0.42, 0.2), "graphite", bevel=0.01, lv=1)
        p.lathe((HX0 - 0.12, 1.86, zz), (-1, 0, 0), [(0.06, 0), (0.05, 0.02), (0, 0.025)], "glow_red", 10, lv=0)
        p.lathe((HX0 - 0.12, 1.64, zz), (-1, 0, 0), [(0.06, 0), (0.05, 0.02), (0, 0.025)], "glow_green", 10, lv=0)


# ------------------------------------------------------------------ apron and gantry
def apron(b):
    p = Pen(b)
    q = plan(b)
    # hazard stripes on the edges of the vehicle lane, a loading cross on its middle
    for z in (-1.7, 1.7):
        for k in range(8):
            x = -3.85 + k * 0.27
            q.plate([(x, z - 0.06), (x + 0.12, z - 0.06), (x + 0.2, z + 0.06), (x + 0.08, z + 0.06)], DECK - 0.004, DECK + 0.005, "hazard", 0.0, lv=0)
    for k in range(2):
        a = math.radians(45 + 90 * k)
        q.plate([(-2.9 + 0.9 * math.cos(a) - 0.04 * math.sin(a), 0.9 * math.sin(a) + 0.04 * math.cos(a)),
                 (-2.9 - 0.9 * math.cos(a) - 0.04 * math.sin(a), -0.9 * math.sin(a) + 0.04 * math.cos(a)),
                 (-2.9 - 0.9 * math.cos(a) + 0.04 * math.sin(a), -0.9 * math.sin(a) - 0.04 * math.cos(a)),
                 (-2.9 + 0.9 * math.cos(a) + 0.04 * math.sin(a), 0.9 * math.sin(a) - 0.04 * math.cos(a))], DECK - 0.004, DECK + 0.005, "dock_light", 0.0, lv=0)
    p.ring((-2.9, DECK, 0), Y, 0.95, 1.02, -0.004, 0.005, "dock_light", 40, 0, lv=0)
    # wheel guides at the pad edge
    for z in (-1.9, 1.9):
        p.box((-3.6, DECK + 0.06, z), (0.5, 0.12, 0.1), "safety", bevel=0.01, lv=0)


def portal(r, rumpf):
    p = r.part("Portal", parent=rumpf)
    b = Pen(p)
    top = GIRDER[1]
    for s in (-1, 1):
        z = s * GZ
        # leg: column with a foot plate, hazard sleeve and a flood light
        b.box((GX, DECK + 0.03, z), (0.6, 0.06, 0.6), "graphite_dark", bevel=0.01, lv=1)
        for k in range(4):
            b.screw((GX + (0.22 if k % 2 else -0.22), DECK + 0.06, z + (0.22 if k // 2 else -0.22)), Y, 0.025)
        b.box((GX, (DECK + top) / 2, z), (0.32, top - DECK, 0.32), "dock_dark", bevel=0.03, lv=2)
        b.box((GX, (DECK + top) / 2, z), (0.36, top - DECK - 0.5, 0.12), "graphite", bevel=0.0, lv=1)
        for face in (-1, 1):
            f = Pen(p, bone_frame((GX + face * 0.165, 0, z), (0, 0, -face), Y, (face, 0, 0)))
            f.hazard((0, 0.75, 0.0), (0.3, 0.9, 0.01), 4, lv=0)
        b.box((GX, top + 0.04, z), (0.46, 0.08, 0.46), "graphite", bevel=0.01, lv=1)
        # girder from the leg to the hall roof, rail on top
        x0, x1 = -3.86, HX0 + 0.55
        b.box(((x0 + x1) / 2, (GIRDER[0] + GIRDER[1]) / 2, z), (x1 - x0, GIRDER[1] - GIRDER[0], 0.3), "dock", bevel=0.03, lv=2)
        b.box(((x0 + x1) / 2, GIRDER[1] + 0.03, z - s * 0.06), (x1 - x0 - 0.1, 0.06, 0.06), "chrome", bevel=0.0, lv=1)
        b.box(((x0 + x1) / 2, (GIRDER[0] + GIRDER[1]) / 2, z + s * 0.152), (x1 - x0 - 0.3, 0.1, 0.01), "graphite_dark", bevel=0, lv=0)
        for k in range(6):
            xx = x0 + 0.2 + k * (x1 - x0 - 0.4) / 5
            b.screw((xx, (GIRDER[0] + GIRDER[1]) / 2, z + s * 0.155), (0, 0, s), 0.02)
        # posts onto the roof and a knee brace at the leg
        for xx in (HX0 + 0.25,):
            b.box((xx, (ROOF + GIRDER[0]) / 2, z), (0.22, GIRDER[0] - ROOF, 0.22), "graphite", bevel=0.01, lv=1)
        b.tube((GX + 0.1, 3.9, z), (GX + 0.9, GIRDER[0] - 0.02, z), 0.05, "graphite", 8, lv=1)
        # end stop and flood light
        b.box((HX0 + 0.3, top + 0.1, z), (0.12, 0.16, 0.26), "safety", bevel=0.01, lv=0)
        b.box((GX + 0.24, 3.4, z - s * 0.0), (0.18, 0.16, 0.18), "graphite", bevel=0.01, lv=1)
        b.box((GX + 0.34, 3.36, z), (0.1, 0.22, 0.3), "dock_dark", rot=(0, 0, 25), bevel=0.01, lv=1)
        b.box((GX + 0.39, 3.33, z), (0.01, 0.16, 0.24), "glow_warm", rot=(0, 0, 25), bevel=0, lv=0)
    # end beam on the leg heads (also the bridge's end stop), beacon in its middle
    ex = -3.8
    b.box((ex, top + 0.19, 0), (0.22, 0.3, 2 * GZ + 0.3), "dock_dark", bevel=0.02, lv=2)
    b.hazard((ex - 0.115, top + 0.19, 0), (2 * GZ - 0.6, 0.2, 0.01), 18, rot=(0, -90, 0), lv=0)
    b.lathe((ex, top + 0.34, 0), Y, [(0, 0), (0.17, 0), (0.17, 0.06), (0, 0.06)], "graphite", 16, lv=1)
    L.beacon(r, p, (ex, top + 0.52, 0), name="Warnleuchte", code=False, hint="beacon on the gantry turns while the dock loads", cage=0.235)
    crane(r, p)
    return p


def crane(r, portal_part):
    # travelling bridge between the girders
    x = BRIDGE_X
    bridge = r.moving("Kranbruecke", (x, GIRDER[1], 0), portal_part, "Slide", X, BRIDGE_RUN, "working",
                      "loading bridge travels from the hall towards the pad while the dock loads (stays inside the footprint)")
    q = Pen(bridge)
    q.box((x, 5.12, 0), (0.36, 0.3, 2 * GZ - 0.32), "dock_light", bevel=0.03, lv=2)
    q.box((x, 5.29, 0), (0.4, 0.04, 2 * GZ - 0.36), "graphite", bevel=0.0, lv=1)
    for s in (-1, 1):
        q.box((x, GIRDER[1] + 0.13, s * GZ), (0.56, 0.2, 0.36), "graphite", bevel=0.02, lv=1)
        for e in (-1, 1):
            q.tube((x + e * 0.18, GIRDER[1] + 0.09, s * GZ - 0.19), (x + e * 0.18, GIRDER[1] + 0.09, s * GZ + 0.19), 0.07, "chrome", 12, lv=0)
        q.box((x, GIRDER[1] + 0.13, s * (GZ - 0.2)), (0.5, 0.1, 0.02), "hazard", bevel=0, lv=0)
    q.box((x - 0.19, 5.12, 0), (0.01, 0.08, 2 * GZ - 1.0), "glow_amber", bevel=0, lv=0)
    # trolley under the bridge: hoist drum and the chute sleeve
    trolley = r.moving("Laufkatze", (x, 4.97, 0), bridge, "Slide", Z, 1.6, "swing", "trolley runs along the bridge to and fro while the chute fills the vehicle")
    t = Pen(trolley)
    t.box((x, 4.83, 0), (0.62, 0.26, 0.72), "dock_dark", bevel=0.03, lv=2)
    t.tube((x, 4.83, -0.42), (x, 4.83, 0.42), 0.13, "graphite", 14, lv=1)
    t.ring((x, 4.83, 0.36), Z, 0.12, 0.15, 0, 0.06, "safety", 14, 0, lv=0)
    t.box((x, 4.98, 0), (0.5, 0.04, 0.5), "graphite", bevel=0.0, lv=1)
    t.tube((x, 3.94, 0), (x, 4.72, 0), 0.31, "graphite", 20, lv=2)
    t.ring((x, 3.94, 0), Y, 0.3, 0.36, 0, 0.08, "safety", 20, 0, lv=1)
    t.ring((x, 4.5, 0), Y, 0.3, 0.34, 0, 0.05, "dock", 20, 0, lv=0)
    t.hose([(x + 0.25, 4.9, 0.3), (x + 0.4, 4.7, 0.3), (x + 0.32, 4.3, 0.24)], 0.025, "hose", 0.08, 6, lv=0)
    # telescoping chute: three nested tubes, the lowest with the spout and its glow ring
    parent = trolley
    for k, (rr, y0, y1) in enumerate(((0.27, 3.72, 4.62), (0.23, 3.5, 4.4), (0.19, 3.28, 4.18))):
        seg = r.moving(f"Ruessel{k}", (x, y0, 0), parent, "Slide", Y, -0.7, "working",
                       f"loading chute segment {k + 1} of 3 lowers 0.7 m into the vehicle while the dock loads", bright=True)
        g = Pen(seg)
        g.tube((x, y0, 0), (x, y1, 0), rr, "hull" if k % 2 else "dock_light", 18, lv=2)
        g.ring((x, y0, 0), Y, rr - 0.01, rr + 0.035, 0, 0.07, "graphite" if k < 2 else "safety", 18, 0, lv=1)
        if k == 2:
            g.lathe((x, y0, 0), (0, -1, 0), [(0.0, 0.0), (0.2, 0.0), (0.27, 0.16), (0.24, 0.18), (0.16, 0.04), (0, 0.04)], "dock_dark", 18, lv=1)
            g.ring((x, y0 - 0.17, 0), Y, 0.18, 0.25, 0, 0.02, "glow_cyan", 18, 0, lv=0)
        parent = seg


# ------------------------------------------------------------------ roof: buffer drum, lens, gear
def roof(r, b):
    cx, cz = DRUM
    p = Pen(b)
    p.lathe((cx, ROOF, cz), Y, [(0, 0), (DRUM_RA + 0.12, 0), (DRUM_RA + 0.12, 0.1), (DRUM_RA, 0.14), (0, 0.14)], "graphite", 40, lv=2)

    def colour(t, k):
        return "dock_light" if k % 3 == 0 else "hull"
    S.drum(p, (cx, cz), DRUM_R, DRUM_RA, ROOF + 0.14, DRUM_TOP, ((ROOF + 0.24, DRUM_TOP - 0.1),), colour, ((180.0, 7.0),), 10, 18.0,
           collars=((ROOF + 0.14, ROOF + 0.24, "safety", 0.06), (DRUM_TOP - 0.1, DRUM_TOP, "safety", 0.05)), step=5.0, bevel=0.0,
           far_bands=((ROOF + 0.14, ROOF + 0.24, "safety"),))
    p.lathe((cx, DRUM_TOP, cz), Y, [(0, 0), (DRUM_RA + 0.02, 0), (DRUM_RA, 0.05), (1.0, 0.2), (0.42, 0.32), (0, 0.32)], "hull", 40, lv=2)
    for k in range(10):
        a = 18 + 36 * k
        f = Pen(b, bone_frame(S.at(a, 0, DRUM_TOP, (cx, cz)), S.normal(a), Y, S.tangent(a)))
        f.plate([(0.42, 0.32), (1.0, 0.2), (DRUM_RA, 0.05), (DRUM_RA + 0.02, 0.0), (DRUM_RA + 0.02, 0.035), (1.02, 0.23), (0.44, 0.35)], -0.025, 0.025, "graphite", 0.0, lv=1)
    p.ring((cx, DRUM_TOP + 0.08, cz), Y, 1.18, 1.21, 0, 0.025, "glow_amber", 40, 0, lv=0)
    # inlet lens on top, Port_In above it
    p.tube((cx, DRUM_TOP + 0.3, cz), (cx, LENS_Y - 0.12, cz), 0.2, "graphite", 14, lv=1)
    L.lens(r, b, "Einlasslinse", (cx, LENS_Y, cz), Y, 0.28, "dock", "working", 90, "inlet lens on the buffer drum turns while beams deliver", depth=0.14, closed=False)
    r.anchor("Port_In", (cx, 6.4, cz), b)
    # fill gauge on the back of the drum and a dial on the front wall (below)
    S.gauge_column(r, b, 180.0, DRUM_R, DRUM_RA, 0, ROOF + 0.24, 0.2, 0.08, 4, c=(cx, cz), top=DRUM_TOP - 0.12, glow="glow_amber", channel="dock_dark")
    # vent fans, dish and a junction on the roof
    for i, (x, z) in enumerate(((-0.6, 2.4), (-0.6, -2.4))):
        p.lathe((x, ROOF, z), Y, [(0.24, 0), (0.24, 0.2), (0.225, 0.22), (0.2, 0.22), (0.2, 0.08), (0, 0.08)], "graphite", 20, lv=1)
        p.ring((x, ROOF + 0.1, z), Y, 0.238, 0.252, 0, 0.04, "safety", 20, 0, lv=0)
        fan = r.moving(f"Luefter{i}", (x, ROOF + 0.15, z), b, "Spin", Y, 300 if i else -300, "power", "roof vent fan of the hall")
        Pen(fan).fan((x, ROOF + 0.15, z), Y, 0.18, 5, color="graphite_dark", tip="safety", depth=0.03, lv=1)
        for k in range(4):
            p.box((x, ROOF + 0.21, z - 0.13 + k * 0.085), (0.38, 0.012, 0.016), "chrome", bevel=0, lv=0)
    L.dish(r, b, (2.9, ROOF + 0.14, -2.9), 0.3, "dish on the roof looks to and fro while the dock works")
    p.box((2.9, ROOF + 0.07, -2.9), (0.5, 0.14, 0.5), "graphite", bevel=0.01, lv=1)
    p.box((3.0, ROOF + 0.3, 2.8), (0.6, 0.6, 0.5), "hull", bevel=0.03, lv=1)
    p.box((3.0, ROOF + 0.62, 2.8), (0.64, 0.05, 0.54), "safety", bevel=0.0, lv=1)
    f = Pen(b, bone_frame((3.0, 0, 3.05), X, Y, Z))
    f.louvre((-0.22, 0.22), (ROOF + 0.12, ROOF + 0.5), (0.0, 0.03), 4, lv=0)
    p.hose([(2.7, ROOF + 0.3, 2.8), (2.3, ROOF + 0.18, 2.4), (cx + 0.9, ROOF + 0.4, 0.9)], 0.04, "hose", 0.1, 8, lv=0)


# ------------------------------------------------------------------ outlets, ladder, front
def outlets(r, b):
    p = Pen(b)
    for i, face, d, colour, port in OUTLETS:
        S.outlet(r, b, i, face, d, colour, port, wide=0.74, high=0.8, depth=0.26)
        D = Vector(d)
        foot = Vector(face) + D * 0.24
        p.tube((foot.x, DECK, foot.z), (foot.x, 0.58, foot.z), 0.05, "graphite", 10, lv=1)


def ladder(r, b):
    p = Pen(b)
    x, z = LADDER
    S.ladder(p, x, z, 0.19, DECK, ROOF + 0.95, cage_from=2.3, colour="safety", d=(1, 0, 0), wall_from=0.7, cage_r=0.24)
    for s in (-1, 1):
        p.hose([(x, ROOF + 0.95, s * 0.22), (x - 0.12, ROOF + 1.05, s * 0.22), (HX1 - 0.2, ROOF + 0.95, s * 0.22), (HX1 - 0.2, ROOF + 0.14, s * 0.22)],
               0.026, "safety", 0.08, 8, lv=1)


def front(r, b):
    p = Pen(b)
    L.console(r, b, CONSOLE_X, ZF + 0.5, 1.1, 0.95, "the dock and a vehicle turn as a hologram over the desk", "dock", (CONSOLE_X, 1.05, ZF + 0.62))
    f = wall(b, "front")
    f.plate(cut_rect(-1.35, -0.25, 2.78, 3.58, 0.06), 0.0, 0.05, "graphite", 0.01, lv=1)
    L.marks(r, b, (-1.1, 3.18, ZF + 0.075), LEVELS)
    f.plate(cut_rect(0.55, 1.45, 1.5, 2.4, 0.08), 0.0, 0.05, "hull", 0.01, lv=1)
    L.gauge(r, b, (1.0, 1.95, ZF + 0.12), 0.24, "Zeiger", "fill", -240, "fill dial of the dock's buffer: empty = up left, full = right", axis=Z)
    L.lamp(r, b, LAMP, post_from=DECK)
    L.bumper(b, 3.7, -3.7)
    # cable duct from the console into the wall
    p.box((CONSOLE_X, 0.36, ZF + 0.08), (0.3, 0.24, 0.16), "graphite", bevel=0.01, lv=1)


# ------------------------------------------------------------------ build
def build(r):
    b = r.part("Rumpf")
    L.deck(r, b, 7.9, 7.9, h=DECK, cut=0.3)
    hall(r, b)
    gate(r, b)
    apron(b)
    portal(r, b)
    roof(r, b)
    outlets(r, b)
    ladder(r, b)
    front(r, b)
    colliders(r)


def colliders(r):
    r.collider("Boden", (0, DECK / 2, 0), (7.9, DECK, 7.9))
    r.collider("Halle", ((HX0 + HX1) / 2, (DECK + ROOF) / 2 + 0.05, (ZB + ZF) / 2), (HX1 - HX0 + 0.2, ROOF - DECK + 0.1, ZF - ZB + 0.2))
    r.collider("Puffer", (DRUM[0], (ROOF + DRUM_TOP + 0.3) / 2, DRUM[1]), (2 * DRUM_RA + 0.2, DRUM_TOP + 0.3 - ROOF, 2 * DRUM_RA + 0.2))
    for s in (-1, 1):
        r.collider(f"Bein{'HV'[s > 0]}", (GX, (DECK + GIRDER[1]) / 2, s * GZ), (0.6, GIRDER[1] - DECK, 0.6))
        r.collider(f"Traeger{'HV'[s > 0]}", ((-3.86 + HX0 + 0.55) / 2, (GIRDER[0] + GIRDER[1]) / 2 + 0.05, s * GZ), (HX0 + 0.55 + 3.86, 0.5, 0.36))
    r.collider("Bruecke", (BRIDGE_X, 5.1, 0), (0.6, 0.5, 2 * GZ))
    r.collider("Prallpuffer", (HX0 - 0.13, 1.05, 0), (0.3, 1.5, GATE[1] - GATE[0] + 1.2))
    for i, face, d, _, _ in OUTLETS:
        D = Vector(d)
        c = Vector(face) + D * 0.24
        size = (0.52, 1.66, 0.84) if abs(D.x) > 0.5 else (0.84, 1.66, 0.52)
        r.collider(f"Auslass{'ABC'[i]}", (c.x, 1.07, c.z), size)
    r.collider("Leiter", (LADDER[0], (DECK + ROOF + 0.95) / 2, 0), (0.46, ROOF + 0.95 - DECK, 0.62))
    r.collider("Pult", (CONSOLE_X, 0.72, ZF + 0.28), (1.22, 0.96, 0.6))
    r.collider("Lampe", (LAMP[0], 1.2, LAMP[2]), (0.34, 2.0, 0.34))
    r.collider("Poller", (3.7, DECK + 0.13, -3.7), (0.26, 0.26, 0.26))
    r.collider("Endtraeger", (-3.8, GIRDER[1] + 0.3, 0), (0.4, 0.6, 2 * GZ + 0.3))
