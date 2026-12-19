"""g05 Drohnenhangar (Building_Hangar): 6 x 6 m grid building, 3.1 m tall, the home of the salvage drones (TowDrone).

Unity space, metres, +z = front (service door, console, status lamp). Everything the code looks up keeps the place of the old
model (Tools/Blender/buildings/models_buildings.py): anchor "Start" (0, 2.7, 0) over the launch well, "Bedienpult"
(2.1, 0, 2.55), status lamp at (-2.1, 1.9, 2.5), level marks Stufe1..3 on the console, colliders Kuppel / Sockel / Pult.

A 5 x 5 m hall with chamfered corners on a 5.84 m plinth. In its middle a launch well of 3.3 x 3.3 m: a lift platform (pad
3.16 m, landing target, four foot clamps) rests at the bottom and rises to the roof (top 2.50 m) when a drone starts or lands;
the docked TowDrone hovers 1.2 m above it (its centre at 3.70 m). The well is closed by four telescoping hatch leaves that
slide into two housings on the roof. Around them: two refuelling arms with telescopic nozzles, rotating beacon, radar,
wind vane with anemometer, landing lights. Walls: service door with two sliding leaves, two charging coils on the sides,
a fan and battery banks at the back, console with level marks at the front right, status lamp at the front left corner.

Rest pose = hatches closed, platform down, arms parked along the roof edges, door closed. Every moving part is declared
with r.moving(...): move kind, axis, amount and the signal that suits it (gebaeude_kit: MOTION TABLE).
"""
import math

from mathutils import Matrix, Vector

from gebaeude_kit import (PLAN, Pen, X, Y, Z, K, axis_frame, bone_frame, cut_rect, outline, trs, wall_pen)
import pump_kit as P

NAME = "Building_Hangar"
DESCRIPTION = ("Drohnenhangar 6 x 6 m: Startschacht 3,3 x 3,3 m mit Hebebuehne (Landefeld 3,16 m, vier Fussklammern), vier "
               "Teleskop-Dachluken, zwei Tankarme mit Teleskopduese, Rundumleuchte, Radar, Windfahne, Ladespulen, Luefter, "
               "Servicetuer. Start ueber dem Schacht (TowDrone dockt 1,2 m ueber der gehobenen Buehne). Bewegte Teile siehe moving.")
SIZE = 6.0
FOOTPRINT = (6.0, 6.0)
HEIGHT = 3.1
LEVELS = 3
PARTS = ()
NO_PORT = True
ANCHORS = ("Start",)
AO_REACH = 0.4

FL = 0.30                     # plinth top = hall floor
HW = 2.5                      # half width of the hall (old collider "Kuppel")
CUT = 0.45                    # chamfer of the hall corners
RT, DT = 2.40, 2.52           # roof slab: bottom (= top of the walls) and deck top
OP = 1.65                     # half width of the launch well
PAD, PAD_T = 1.58, 0.20       # half size and thickness of the lift platform
PAD_REST, PAD_UP = 0.62, 2.50  # top of the platform at rest and raised
LIFT = PAD_UP - PAD_REST
LEAF = 0.85                   # travel of each hatch leaf (two per side, telescoping)
LOW = (DT + 0.012, DT + 0.068)    # inner leaf, below
HIGH = (DT + 0.08, DT + 0.136)    # outer leaf, above
HOUSE = (1.62, 2.66)          # x of the leaf housings (both sides)
SLOT = DT + 0.16              # top of the slot the leaves slide into
HZ = 1.86                     # half length of the housings along z
DOOR = (-0.6, 0.6, 2.02)      # service door: x from, x to, top
LAMP = (-2.1, 1.9, 2.5)
CONSOLE = (2.1, 2.55)
DOCK = PAD_UP + 1.2           # centre of a docked TowDrone

CLEAR = (
    ("lift path (x band)", (-1.6, PAD_REST + 0.01, -1.3), (1.6, RT - 0.01, 1.3), ("Hebebuehne",) + tuple(f"Klammer{i}" for i in range(4))),
    ("lift path (z band)", (-1.3, PAD_REST + 0.01, -1.6), (1.3, RT - 0.01, 1.6), ("Hebebuehne",) + tuple(f"Klammer{i}" for i in range(4))),
    ("docked drone", (-1.6, SLOT, -1.6), (1.6, DOCK + 0.6, 1.6), ()),
    ("door", (DOOR[0] + 0.01, FL + 0.02, 2.62), (DOOR[1] - 0.01, DOOR[2] - 0.01, 2.95), ()),
)
UNCOVERED_OK = ("Tuer_L", "Tuer_R")

VIEWS = (
    ("vorne", (-8.6, 5.6, 10.6), (0.1, 1.35, 0.2), 34, (-0.9, 0, 3.6, 200)),
    ("hinten", (9.4, 6.0, -9.6), (0.0, 1.35, 0.0), 34, (3.6, 0, -2.6, 30)),
    ("oben", (-5.2, 12.5, 7.4), (0.0, 1.8, 0.0), 36, (-2.2, 0, 3.6, 200)),
    ("links", (-11.5, 3.2, 2.0), (0, 1.4, 0), 32, (-3.6, 0, 1.2, 250)),
    ("pult", (4.2, 2.1, 6.6), (1.3, 1.3, 1.9), 40, (0.6, 0, 3.5, 170)),
)
WORK_VIEWS = (
    ("vorne", (-8.6, 6.4, 10.6), (0.1, 1.6, 0.2), 34, (-0.9, 0, 3.6, 200)),
    ("oben", (-5.2, 12.5, 7.4), (0.0, 1.8, 0.0), 36, None),
    ("schacht", (-3.4, 6.3, 4.6), (0.2, 1.4, -0.2), 46, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.6}
WORK_SECONDS = 1.3


def plan(part, y=0.0, inside=False):
    """Pen with u = x, v = z, w = height above y."""
    return Pen(part, Matrix.Translation((0, y, 0)) @ PLAN, inside)


def side(part, x=0.0, inside=False):
    """Pen with u = z, v = y, w = x measured from x."""
    return Pen(part, bone_frame((x, 0, 0), Z, Y, X), inside)


def chamfer_square(h, c):
    return cut_rect(-h, h, -h, h, c)


# ------------------------------------------------------------------ plinth
def plinth(r):
    p = r.part("Sockel")
    q = plan(p)
    q.plate(chamfer_square(2.92, 0.36), 0.0, 0.17, "graphite_dark", 0.04, lv=2)
    q.plate(chamfer_square(2.85, 0.32), 0.17, FL, "deck", 0.03, lv=2)
    b = Pen(p)
    # hazard edge on the front and anchor bolts
    for s in (-1, 1):
        for k in range(9):
            x = -2.35 + k * 0.29 if s > 0 else -2.35 + k * 0.29
            q.plate([(x - 0.08, s * 2.72), (x + 0.06, s * 2.72), (x + 0.16, s * 2.84), (x + 0.02, s * 2.84)], FL - 0.004, FL + 0.006, "hazard", 0, lv=1)
    for sx in (-1, 1):
        for sz in (-1, 1):
            for e in ((0.0, 0.32), (0.32, 0.0)):
                b.screw((sx * (2.66 - e[0]), FL, sz * (2.66 - e[1])), Y, 0.045)
            # corner bumpers
            q.plate([(sx * u, sz * v) for u, v in ((2.6, 2.25), (2.86, 2.25), (2.86, 2.5), (2.5, 2.86), (2.25, 2.86), (2.25, 2.6))], 0.05, FL + 0.04, "safety", 0.02, lv=1)
    # low light bollards on the front corners of the plinth
    for sx in (-1, 1):
        x, z = sx * 2.66, 2.66
        b.lathe((x, FL, z), Y, [(0.09, 0), (0.09, 0.08), (0.075, 0.1), (0.075, 0.16), (0.08, 0.18), (0, 0.19)], "graphite", 14, lv=0)
        b.ring((x, FL + 0.1, z), Y, 0.072, 0.078, 0, 0.05, "glow_cyan", 14, 0, lv=0)
        b.ring((x, FL + 0.03, z), Y, 0.088, 0.094, 0, 0.03, "safety", 14, 0, lv=0)
    # step in front of the service door
    q.plate(cut_rect(-0.75, 0.75, 2.84, 2.98, 0.05, "bc"), 0.0, 0.15, "graphite", 0.02, lv=1)
    q.plate(cut_rect(-0.7, 0.7, 2.87, 2.95, 0.03, "bc"), 0.15, 0.17, "deck", 0.0, lv=0)
    for k in range(6):
        x = -0.6 + k * 0.24
        q.plate([(x - 0.05, 2.88), (x + 0.03, 2.88), (x + 0.08, 2.94), (x, 2.94)], 0.165, 0.175, "hazard", 0, lv=0)
    # light line round the hall foot
    for sd in ("front", "back", "left", "right"):
        f = wall_pen(p, sd, 2.62)
        f.span((-1.7, 1.7), (FL, FL + 0.012), (-0.05, 0.0), "glow_cyan", 0, lv=1)
    # drainage grates at the sides
    for s in (-1, 1):
        for k in range(6):
            b.box((s * 2.7, FL + 0.004, -0.55 + k * 0.22), (0.18, 0.01, 0.12), "graphite_dark", bevel=0, lv=0)
    return p


# ------------------------------------------------------------------ hall walls
def pilaster(b, u, top=RT):
    b.plate(cut_rect(u - 0.15, u + 0.15, FL, top, 0.0), -0.1, 0.04, "graphite", 0.03, lv=2)
    b.span((u - 0.2, u + 0.2), (FL, 0.72), (-0.1, 0.06), "graphite_dark", 0.025, lv=1)
    b.span((u - 0.18, u + 0.18), (0.78, 0.92), (-0.1, 0.058), "safety", 0.02, lv=1)
    b.span((u - 0.18, u + 0.18), (2.06, 2.2), (-0.1, 0.058), "safety", 0.02, lv=1)
    b.span((u - 0.05, u + 0.05), (1.1, 1.9), (0.03, 0.05), "graphite_dark", 0.005, lv=0)
    b.span((u - 0.025, u + 0.025), (1.14, 1.86), (0.04, 0.06), "glow_cyan", 0, lv=1)
    b.bolts([(u + s * 0.1, 1.0, 0.04) for s in (-1, 1)] + [(u + s * 0.1, 2.3, 0.04) for s in (-1, 1)], Z, 0.018)


def skirt(b, u0, u1, stripes=False):
    b.panel((u0, u1), (FL, 0.74), (-0.1, -0.005), "graphite", bevel=0.025, lv=1)
    if stripes:
        b.hazard(((u0 + u1) / 2, 0.52, -0.004), (u1 - u0 - 0.24, 0.18, 0.02), max(2, int((u1 - u0) / 0.26)), lv=0)
    else:
        b.span((u0 + 0.1, u1 - 0.1), (0.6, 0.64), (-0.02, 0.006), "safety", 0.0, lv=0)


def bay(b, u0, u1, kind=0):
    """Wall bay: dark foot, armour, band under the eave with a feature."""
    skirt(b, u0, u1, kind == 2)
    b.panel((u0, u1), (0.74, 1.62), (-0.1, -0.02), "hull", 0.1, "ab", rivets=True, lv=1)
    b.panel((u0, u1), (1.62, 2.04), (-0.1, -0.03), "hull_shade", lv=1)
    b.panel((u0, u1), (2.04, RT), (-0.1, -0.02), "hull", 0.1, "cd", lv=1)
    mid, w = (u0 + u1) / 2, u1 - u0
    if kind == 0:
        b.louvre((mid - w * 0.3, mid + w * 0.3), (1.68, 1.98), (-0.04, 0.0), 5)
    elif kind == 1:
        b.panel((mid - w * 0.36, mid + w * 0.36), (1.7, 1.96), (-0.035, 0.0), "petrol", 0.06, bevel=0.01, lv=0)
        b.span((mid - w * 0.24, mid + w * 0.24), (1.81, 1.85), (-0.01, 0.008), "glow_cyan", 0, lv=0)
    else:
        for i in range(3):
            b.span((mid - w * 0.34, mid + w * 0.34), (1.69 + i * 0.1, 1.75 + i * 0.1), (-0.035, -0.006), "safety" if i == 1 else "hull_dark", 0.008, lv=0)
    b.span((mid - w * 0.3, mid + w * 0.3), (1.06, 1.3), (-0.035, -0.012), "hull_shade", 0.01, lv=0)
    b.span((mid - 0.16, mid + 0.16), (1.15, 1.21), (-0.016, 0.0), "safety", 0.008, lv=0)


NICHE = (1.52, 2.3)            # height of the lamp niche in the front left corner column


def corner(p, sx, sz):
    """Chamfered corner column: graphite with orange collars, cyan strip on the diagonal face. The front left one has a
    niche for the status lamp (the lamp keeps the place of the old model)."""
    def poly(d):
        pts = [(1.95, 2.28 - d), (1.95, 2.56 + d), (2.12 + d, 2.56 + d), (2.56 + d, 2.12 + d), (2.56 + d, 1.95), (2.28 - d, 1.95)]
        return [(sx * x, sz * z) for x, z in pts]
    q = plan(p)
    niche = sx < 0 < sz
    if niche:
        q.plate(poly(0.0), FL, NICHE[0], "graphite", 0.03, lv=2)
        q.plate(poly(0.0), NICHE[1], RT + 0.26, "graphite", 0.03, lv=2)
        q.plate([(sx * x, sz * z) for x, z in ((1.95, 1.95), (1.95, 2.3), (2.3, 1.95))], NICHE[0], NICHE[1], "graphite_dark", 0, lv=1)
        q.plate(poly(0.012), NICHE[0] - 0.06, NICHE[0], "safety", 0.015, lv=1)
        q.plate(poly(0.012), NICHE[1], NICHE[1] + 0.06, "safety", 0.015, lv=1)
        q.plate([(sx * x, sz * z) for x, z in ((1.98, 2.02), (1.98, 2.24), (2.2, 2.02))], NICHE[1] - 0.03, NICHE[1], "glow_warm", 0, lv=0)
    else:
        q.plate(poly(0.0), FL, RT + 0.26, "graphite", 0.03, lv=2)
    q.plate(poly(0.025), FL, 0.74, "graphite_dark", 0.03, lv=1)
    for y0, y1 in ((0.78, 0.92), (2.06, 2.2)):
        if not (niche and NICHE[0] < y1 and y0 < NICHE[1] + 0.06):
            q.plate(poly(0.02), y0, y1, "safety", 0.02, lv=1)
    q.plate(poly(0.015), RT + 0.26, RT + 0.32, "safety", 0.02, lv=1)
    c = Vector((sx * 2.36, 0, sz * 2.36))
    f = Pen(p, axis_frame(c, (sx, 0, sz)))
    if not niche:
        f.box((0, 1.5, 0.02), (0.2, 0.82, 0.04), "graphite_dark", bevel=0.01, lv=1)
        f.box((0, 1.5, 0.045), (0.06, 0.74, 0.02), "glow_cyan", bevel=0, lv=1)
    else:
        f.box((0, 1.05, 0.02), (0.2, 0.34, 0.04), "graphite_dark", bevel=0.01, lv=1)
        f.box((0, 1.05, 0.045), (0.06, 0.28, 0.02), "glow_cyan", bevel=0, lv=1)
    for y in (1.0, 2.36):
        f.screw((0, y, 0.0), Z, 0.022)


def hall(r):
    p = r.part("Halle")
    slab, skin = ((-0.22, -0.01), "hull") if r.lod == 2 else ((-0.22, -0.08), "graphite_dark")
    half = 1.98
    # ---- front: lamp corner, panel bay, door portal, bay behind the console
    b = wall_pen(p, "front", HW)
    x0, x1, top = DOOR
    b.core((-half, half), (FL, RT), slab, [(x0, x1, FL - 0.1, top)], skin)
    bay(b, -1.95, -0.92, 1)
    bay(b, 0.92, 1.95, 0)
    arch = [(-0.92, FL), (x0 - 0.015, FL), (x0 - 0.015, top + 0.015), (x1 + 0.015, top + 0.015), (x1 + 0.015, FL), (0.92, FL), (0.92, 2.2), (0.72, RT), (-0.72, RT), (-0.92, 2.2)]
    b.plate(arch, -0.2, 0.02, "hull", 0.03, lv=2)
    lip = [(x0 - 0.13, FL), (x0, FL), (x0, top), (x1, top), (x1, FL), (x1 + 0.13, FL), (x1 + 0.13, top + 0.02), (x1 + 0.02, top + 0.13), (x0 - 0.02, top + 0.13), (x0 - 0.13, top + 0.02)]
    b.plate(lip, -0.22, 0.05, "safety", 0.012, lv=1)
    for s in (-1, 1):
        c = s * 0.8
        b.hazard((c, 0.62, 0.032), (0.6, 0.15, 0.02), 4, rot=(0, 0, 90), lv=0)
        b.span((c - 0.04, c + 0.04), (1.05, 1.85), (0.02, 0.042), "graphite_dark", 0.008, lv=0)
        b.span((c - 0.018, c + 0.018), (1.09, 1.81), (0.03, 0.052), "glow_warm", 0, lv=0)
    # drone emblem over the door: body, four rotor rings, arms
    g = b.sub(Matrix.Translation((0, 2.24, 0.02)))
    g.plate(cut_rect(-0.5, 0.5, -0.12, 0.12, 0.06), 0.0, 0.025, "petrol", 0.006, lv=1)
    g.plate(cut_rect(-0.16, 0.16, -0.06, 0.06, 0.03), 0.02, 0.04, "hull", 0, lv=0)
    for s in (-1, 1):
        g.ring((s * 0.31, 0, 0.02), Z, 0.05, 0.075, 0.0, 0.016, "glow_cyan", 16, 0, lv=0)
        g.span(sorted((s * 0.12, s * 0.25)), (-0.012, 0.012), (0.02, 0.034), "hull", 0, lv=0)
    # key pad beside the door
    b.span((0.66, 0.84), (1.2, 1.52), (-0.02, 0.04), "graphite", 0.02, lv=0)
    b.span((0.69, 0.81), (1.4, 1.48), (0.03, 0.05), "glow_cyan", 0, lv=0)
    for i in range(4):
        b.box((0.71 + (i % 2) * 0.06, 1.26 + (i // 2) * 0.06, 0.045), (0.04, 0.04, 0.02), "safety" if i == 0 else "hull_shade", bevel=0, lv=0)

    # ---- sides: charging coil in the middle
    for sd in ("left", "right"):
        b = wall_pen(p, sd, HW)
        coil = (-0.75, 0.75, 0.62, 2.12)
        b.core((-half, half), (FL, RT), slab, [coil], skin)
        bay(b, -1.95, -0.86, 0 if sd == "left" else 2)
        bay(b, 0.86, 1.95, 1 if sd == "left" else 0)
        b.panel((-0.86, 0.86), (FL, 0.62), (-0.1, -0.005), "graphite", bevel=0.025, lv=1)
        b.panel((-0.86, 0.86), (2.12, RT), (-0.1, -0.02), "petrol", 0.1, "cd", lv=1)
        b.span((-0.5, 0.5), (2.22, 2.26), (-0.02, 0.0), "glow_cyan", 0, lv=0)
        for w0, w1, c in ((-0.22, -0.18, "graphite_dark"), (-0.1, -0.02, "hull")):
            b.holed((-0.86, 0.86), (0.62, 2.12), (w0, w1), (0, 1.37), 0.66, c, 32, lv=1)
        b.ring((0, 1.37, 0), Z, 0.66, 0.76, -0.2, 0.05, "safety", 32, lv=1)
        b.ring((0, 1.37, 0), Z, 0.6, 0.66, -0.2, 0.0, "graphite", 32, lv=1)
        b.span((-0.66, 0.66), (1.37 - 0.66, 1.37 + 0.66), (-0.2, -0.17), "graphite_dark", 0, lv=1)
        for a in range(0, 360, 45):
            m = b.sub(Matrix.Translation((0, 1.37, 0)) @ Matrix.Rotation(math.radians(a), 4, 'Z'))
            m.box((0.71, 0, 0.055), (0.07, 0.05, 0.02), "glow_cyan" if a % 90 else "graphite_dark", bevel=0, lv=0)
        for u in (-0.86, 0.86):
            pilaster(b, u)
        # cable from the coil down into the plinth, conduit under the eave
        b.hose([(0.4, 0.66, -0.03), (0.4, 0.45, 0.02), (1.1, 0.45, 0.02)], 0.03, "hose", 0.1, 7, lv=0)
        for k, c in enumerate(("chrome", "safety")):
            b.tube((-1.9, 2.0 - k * 0.07, 0.03), (1.9, 2.0 - k * 0.07, 0.03), 0.026, c, 8, lv=0)
        for u in (-1.5, -0.95, 0.95, 1.5):
            b.box((u, 1.965, 0.02), (0.06, 0.16, 0.05), "graphite", bevel=0, lv=0)
            b.screw((u, 2.02, 0.045), Z, 0.014)

    # ---- back: fan in the middle, battery banks either side
    b = wall_pen(p, "back", HW)
    fan = (-0.7, 0.7, 0.66, 2.06)
    b.core((-half, half), (FL, RT), slab, [fan], skin)
    for u0, u1 in ((-1.95, -0.86), (0.86, 1.95)):
        skirt(b, u0, u1, True)
        b.panel((u0, u1), (0.74, RT), (-0.1, -0.03), "hull_shade", lv=1)
        b.panel((u0, u1), (2.04, RT), (-0.1, -0.02), "hull", 0.1, "cd", lv=1)
    b.panel((-0.86, 0.86), (FL, 0.66), (-0.1, -0.005), "graphite", bevel=0.025, lv=1)
    b.panel((-0.86, 0.86), (2.06, RT), (-0.1, -0.02), "hull", 0.08, "cd", lv=1)
    for w0, w1, c in ((-0.22, -0.18, "graphite_dark"), (-0.1, -0.02, "hull")):
        b.holed((-0.86, 0.86), (0.66, 2.06), (w0, w1), (0, 1.36), 0.6, c, 32, lv=1)
    b.ring((0, 1.36, 0), Z, 0.6, 0.69, -0.22, 0.04, "safety", 32, lv=1)
    for k in range(3):
        b.ring((0, 1.36, 0), Z, 0.16 + k * 0.15, 0.176 + k * 0.15, 0.0, 0.014, "iron", 14, 0, lv=0)
    for k in range(3):
        b.box((0, 1.36, 0.0), (1.26, 0.026, 0.016), "iron", rot=(0, 0, 30 + k * 60), bevel=0, lv=0)
    for u in (-0.86, 0.86):
        pilaster(b, u)
    for s in (-1, 1):
        batteries(b, s * 1.4)
    for sx in (-1, 1):
        for sz in (-1, 1):
            corner(p, sx, sz)
    return p


def batteries(b, u):
    """Bank of three energy cells standing in front of the back wall (w = outward)."""
    b.span((u - 0.55, u + 0.55), (FL, 0.42), (0.0, 0.36), "graphite", 0.03, lv=1)
    b.span((u - 0.55, u + 0.55), (1.92, 2.04), (-0.02, 0.36), "graphite", 0.02, lv=1)
    b.span((u - 0.5, u + 0.5), (2.04, 2.07), (0.02, 0.32), "safety", 0, lv=0)
    for k in range(3):
        c = u - 0.34 + k * 0.34
        b.lathe((c, 0.42, 0.18), Y, [(0.14, 0), (0.15, 0.03), (0.15, 1.46), (0.14, 1.5)], ("sky", "petrol", "sky")[k], 18, lv=1)
        for y in (0.6, 1.2, 1.7):
            b.ring((c, y, 0.18), Y, 0.148, 0.162, 0, 0.05, "safety" if y == 1.2 else "graphite", 18, lv=0)
        b.ring((c, 0.9, 0.18), Y, 0.149, 0.156, 0, 0.18, "glow_cyan", 18, 0, lv=0)
        b.tube((c, 1.92, 0.18), (c, 1.98, 0.18), 0.05, "graphite_dark", 10, lv=0)
        b.hose([(c, 2.04, 0.12), (c, 2.2, 0.06), (c, 2.2, -0.01)], 0.024, "hose", 0.06, 6, lv=0)
    b.span((u - 0.06, u + 0.06), (0.1, 0.4), (0.36, 0.38), "glow_amber", 0, lv=0)


def door_leaves(r, hall):
    x0, x1, top = DOOR
    mid = (x0 + x1) / 2
    for name, s in (("Tuer_L", -1), ("Tuer_R", 1)):
        part = r.moving(name, (mid + s * 0.3, FL, HW - 0.05), hall, "Slide", X, s * 0.6, "door",
                        "service door leaf slides into the wall when somebody comes near")
        b = Pen(part)
        a, c = sorted((mid + s * 0.004, mid + s * 0.615))
        b.span((a, c), (FL + 0.005, top + 0.01), (HW - 0.09, HW - 0.02), "petrol", 0.01, lv=2)
        o, e = sorted((mid + s * 0.09, mid + s * 0.52))
        b.span((o, e), (0.5, 1.12), (HW - 0.03, HW - 0.008), "hull", 0.006, lv=0)
        b.span((o, e), (1.2, 1.28), (HW - 0.03, HW - 0.006), "safety", 0.004, lv=0)
        b.span((o, e), (1.38, 1.9), (HW - 0.03, HW - 0.01), "graphite_dark", 0.006, lv=1)
        b.span((o + 0.05, e - 0.05), (1.44, 1.84), (HW - 0.014, HW - 0.004), "glass", 0, lv=0)
        b.plate([(o + 0.08, 1.52), (o + 0.12, 1.52), (o + 0.26, 1.78), (o + 0.22, 1.78)], HW - 0.006, HW - 0.002, "glint", 0, lv=0)
        u = mid + s * 0.04
        b.span((u - 0.016, u + 0.016), (0.9, 1.6), (HW - 0.03, HW - 0.004), "glow_cyan", 0, lv=0)
        b.hazard(((o + e) / 2, FL + 0.12, HW - 0.016), (e - o, 0.14, 0.02), 3, lv=0)
    # niche behind the door: lit shelf with spare cells
    b = Pen(hall)
    b.span((x0, x1), (FL, top), (HW - 0.52, HW - 0.48), "lining", 0, lv=1)
    for s in (-1, 1):
        b.span(sorted((s * 0.6, s * 0.64)), (FL, top), (HW - 0.52, HW - 0.1), "lining_shade", 0, lv=1)
    b.span((x0, x1), (top - 0.04, top + 0.02), (HW - 0.52, HW - 0.1), "lining_shade", 0, lv=1)
    b.span((-0.4, 0.4), (top - 0.07, top - 0.04), (HW - 0.4, HW - 0.3), "glow_warm", 0, lv=0)
    b.span((x0, x1), (FL, FL + 0.02), (HW - 0.52, HW - 0.1), "floor_dark", 0, lv=1)
    for y in (0.9, 1.45):
        b.span((-0.55, 0.55), (y, y + 0.04), (HW - 0.5, HW - 0.26), "safety", 0.005, lv=0)
        for k in range(4):
            x = -0.4 + k * 0.27
            b.lathe((x, y + 0.04, HW - 0.38), Y, [(0.07, 0), (0.07, 0.3), (0.04, 0.34), (0, 0.34)], ("sky", "petrol", "sky", "hazard")[k], 12, lv=0)
            b.ring((x, y + 0.2, HW - 0.38), Y, 0.068, 0.074, 0, 0.04, "glow_cyan", 12, 0, lv=0)


def charging_coils(r, hall):
    for i, s in enumerate((-1, 1)):
        x = s * (HW - 0.12)
        part = r.moving(f"Ladespule{i}", (x, 1.37, 0), hall, "Spin", X, 45 * s, "power",
                        "induction coil turns slowly while the hangar has power (charges the drones)")
        f = Pen(part, axis_frame((x, 1.37, 0), (s, 0, 0)))
        f.lathe((0, 0, -0.06), Z, [(0.56, 0), (0.58, 0.02), (0.58, 0.08), (0.5, 0.1), (0.3, 0.1)], "graphite", 32, lv=2)
        for k in range(5):
            f.ring((0, 0, 0.04), Z, 0.32 + k * 0.045, 0.345 + k * 0.045, 0.0, 0.06, "brass" if k % 2 else "safety_dark", 32, 0, lv=1)
        for k in range(6):
            f.sub(Matrix.Rotation(2 * math.pi * k / 6, 4, 'Z')).box((0.42, 0, 0.11), (0.3, 0.06, 0.03), "graphite_dark", bevel=0, lv=0)
        f.lathe((0, 0, 0.02), Z, [(0.3, 0.0), (0.3, 0.07), (0.22, 0.1), (0.12, 0.1)], "hull", 24, lv=1)
        f.lathe((0, 0, 0.1), Z, [(0.12, 0.0), (0.1, 0.03), (0, 0.035)], "glow_cyan", 16, lv=1)
        f.ring((0, 0, 0.1), Z, 0.14, 0.18, -0.01, 0.015, "safety", 20, lv=0)


def wall_fan(r, hall):
    part = r.moving("Luefter0", (0, 1.36, -HW + 0.02), hall, "Spin", Z, 300, "power", "cooling fan in the back wall")
    Pen(part).fan((0, 1.36, -HW + 0.02), (0, 0, -1), 0.56, 7, "hull_shade", "safety", 0.1)


# ------------------------------------------------------------------ status lamp and console
def lamp(r, hall):
    x, y, z = LAMP
    b = Pen(hall)
    # the lamp stands on the shelf of its niche in the front left corner column
    b.tube((x, NICHE[0], z), (x, y - 0.24, z), 0.05, "graphite", 10, lv=0)
    b.lathe((x, y - 0.26, z), Y, [(0, 0), (0.12, 0), (0.15, 0.05), (0.15, 0.1), (0.13, 0.12)], "safety", 16, lv=1)
    b.ring((x, y - 0.14, z), Y, 0.15, 0.17, -0.01, 0.02, "graphite", 16, lv=0)
    for a in (0, 120, 240):
        c, s = math.cos(math.radians(a + 30)), math.sin(math.radians(a + 30))
        b.hose([(x + 0.15 * c, y - 0.13, z + 0.15 * s), (x + 0.15 * c, y + 0.16, z + 0.15 * s), (x, y + 0.2, z)], 0.008, "graphite", 0.05, 5, lv=0)
    p = r.part("Statuslampe", pivot=LAMP, parent=hall)
    Pen(p).lathe((x, y - 0.14, z), Y, [(0.13, 0), (0.145, 0.06), (0.145, 0.2), (0.11, 0.28), (0, 0.31)], "lamp", 18, lv=2)
    b.lathe((x, y + 0.17, z), Y, [(0.06, 0), (0.06, 0.02), (0, 0.03)], "graphite", 10, lv=0)


def console(r, hall):
    p = r.part("Pult")
    cx, cz = CONSOLE
    f = side(p, cx)
    # pedestal standing on the plinth in front of the wall, slanted desk on top
    body = [(2.6, FL), (2.84, FL), (2.84, 0.4), (2.8, 0.46), (2.8, 0.98), (2.92, 1.1), (2.6, 1.22)]
    f.plate(body, -0.3, 0.3, "hull", 0.02, lv=2)
    for s in (-1, 1):
        f.plate([(2.58, FL), (2.86, FL), (2.86, 0.98), (2.95, 1.08), (2.62, 1.26), (2.58, 1.26)], *sorted((s * 0.3, s * 0.36)), "safety", 0.015, lv=1)
    up = Vector((0, 0.94, 0.34)).normalized()
    d = Pen(p, bone_frame((cx, 1.17, 2.76), X, Vector((0, 0.34, -0.94)).normalized(), up))
    d.span((-0.34, 0.34), (-0.15, 0.15), (-0.005, 0.012), "graphite", 0.005, lv=1)
    d.span((-0.3, 0.06), (-0.12, 0.12), (0.01, 0.022), "screen", 0, lv=0)
    for k in range(5):
        h = (0.08, 0.15, 0.11, 0.18, 0.06)[k]
        d.span((-0.27 + k * 0.06, -0.23 + k * 0.06), (-0.1, -0.1 + h), (0.02, 0.03), "glow_cyan", 0, lv=0)
    for k in range(6):
        d.box((0.13 + (k % 3) * 0.07, 0.06 - (k // 3) * 0.08, 0.02), (0.05, 0.05, 0.03), ("safety", "hull", "petrol", "hull", "hazard", "red")[k], bevel=0.006, lv=0)
    # screen post with the drone radar picture
    b = Pen(p)
    b.box((cx + 0.36, 1.5, 2.63), (0.06, 0.6, 0.06), "graphite", bevel=0.01, lv=1)
    s = Pen(p, Matrix.Translation((cx + 0.1, 1.72, 2.66)) @ Matrix.Rotation(math.radians(-8), 4, 'X'))
    s.plate(cut_rect(-0.32, 0.32, -0.16, 0.16, 0.05), -0.03, 0.03, "hull", 0.01, lv=1)
    s.plate(cut_rect(-0.28, 0.28, -0.12, 0.12, 0.04), 0.025, 0.035, "screen", 0, lv=0)
    s.ring((-0.12, 0, 0.03), Z, 0.07, 0.085, 0, 0.012, "glow_cyan", 16, 0, lv=0)
    s.ring((-0.12, 0, 0.03), Z, 0.025, 0.035, 0, 0.012, "glow_cyan", 12, 0, lv=0)
    for k in range(4):
        s.span((0.02, 0.1 + 0.04 * k), (0.07 - k * 0.05, 0.09 - k * 0.05), (0.03, 0.042), "glow_amber" if k == 1 else "glow_cyan", 0, lv=0)
    P.level_marks(r, p, (1.84, 0.65, 2.86), 3, 0.26)
    r.anchor("Bedienpult", (cx, 0.0, cz), p)
    return p


# ------------------------------------------------------------------ launch well and lift
def well(r, hall):
    p = r.part("Schacht")
    b = Pen(p, None, True)
    for sd in ("front", "back", "left", "right"):
        f = wall_pen(p, sd, OP, True)
        # inner faces: w < 0 lies outside the well, the lining faces the well (w from -0.12 to 0)
        f.span((-OP - 0.1, OP + 0.1), (FL, RT), (0.0, 0.12), "lining_shade", 0, lv=2)
        f.span((-OP + 0.25, OP - 0.25), (FL, 0.95), (-0.012, 0.0), "petrol", 0, lv=1)
        f.span((-OP + 0.25, OP - 0.25), (0.95, 1.0), (-0.02, 0.0), "safety", 0, lv=1)
        f.span((-OP + 0.25, OP - 0.25), (2.18, 2.22), (-0.016, 0.0), "glow_cyan", 0, lv=1)
        for k in range(4):
            u = -0.9 + k * 0.6
            f.span((u - 0.03, u + 0.03), (1.05, 2.1), (-0.02, 0.0), "lining", 0, lv=0)
        for y in (1.35, 1.85):
            f.span((-1.0, 1.0), (y, y + 0.03), (-0.01, 0.0), "lining", 0, lv=0)
        f.hazard((0, 0.7, -0.006), (1.6, 0.12, 0.012), 7, lv=0)
    # corner guide rails (in the chamfer of the platform)
    for sx in (-1, 1):
        for sz in (-1, 1):
            q = plan(p, 0, True)
            q.plate([(sx * x, sz * z) for x, z in ((OP, 1.35), (OP, OP), (1.35, OP), (1.35, 1.52), (1.52, 1.35))], FL, RT, "graphite", 0, lv=1)
            q.plate([(sx * x, sz * z) for x, z in ((1.5, 1.4), (1.4, 1.5), (1.44, 1.54), (1.54, 1.44))], FL, RT, "safety", 0, lv=1)
            b.box((sx * 1.46, FL + 0.06, sz * 1.46), (0.2, 0.12, 0.2), "hose", bevel=0, lv=0)
            b.box((sx * 1.46, RT - 0.06, sz * 1.46), (0.24, 0.1, 0.24), "graphite_dark", bevel=0, lv=0)
    # service ladder on the back wall, lamps and cable runs on the side walls (all within the 7 cm beside the platform)
    f = wall_pen(p, "back", OP, True)
    for e in (-1, 1):
        f.tube((0.95 + e * 0.2, FL + 0.02, -0.026), (0.95 + e * 0.2, RT - 0.02, -0.026), 0.018, "safety", 8, lv=0)
        for y in (0.7, 1.6, 2.2):
            f.box((0.95 + e * 0.2, y, -0.014), (0.05, 0.05, 0.028), "graphite", bevel=0, lv=0)
    for k in range(7):
        f.tube((0.75, 0.55 + k * 0.27, -0.026), (1.15, 0.55 + k * 0.27, -0.026), 0.012, "chrome", 6, chamfer=0, lv=0)
    for sd in ("left", "right"):
        f = wall_pen(p, sd, OP, True)
        for u in (-0.9, 0.9):
            f.box((u, 2.05, -0.022), (0.3, 0.08, 0.044), "graphite", bevel=0, lv=0)
            f.box((u, 2.05, -0.046), (0.24, 0.04, 0.006), "glow_warm", bevel=0, lv=0)
        for k, c in enumerate(("hose", "safety", "sky")):
            f.tube((-1.4, 1.55 + k * 0.045, -0.024), (1.4, 1.55 + k * 0.045, -0.024), 0.016, c, 6, chamfer=0, lv=0)
        for u in (-1.1, -0.3, 0.5, 1.3):
            f.box((u, 1.6, -0.02), (0.04, 0.18, 0.04), "iron", bevel=0, lv=0)
    # floor of the well: grate, hazard border, buffers
    q = plan(p, 0, True)
    q.plate(chamfer_square(OP, 0.3), FL - 0.02, FL + 0.01, "floor_dark", 0, lv=2)
    for k in range(9):
        b.box((-0.8 + k * 0.2, FL + 0.016, 0), (0.06, 0.012, 1.6), "graphite", bevel=0, lv=0)
    for sx in (-1, 1):
        for sz in (-1, 1):
            b.lathe((sx * 1.0, FL, sz * 1.0), Y, [(0.09, 0), (0.09, 0.07), (0.06, 0.1), (0, 0.1)], "safety", 12, lv=0)
    # roof slab around the well
    # (the corner columns cover the corners)
    for x0, x1, z0, z1 in ((-HW + 0.05, -OP - 0.1, -1.96, 1.96), (OP + 0.1, HW - 0.05, -1.96, 1.96),
                           (-1.96, 1.96, -HW + 0.05, -OP - 0.1), (-1.96, 1.96, OP + 0.1, HW - 0.05)):
        b.span((x0, x1), (RT, DT - 0.04), (z0, z1), "lining_shade", 0, lv=2)
    return p


def lift(r, well_part):
    part = r.moving("Hebebuehne", (0, PAD_REST, 0), well_part, "Slide", Y, LIFT, "gate",
                    "lift platform rises from the bottom of the well to the roof (top 2.50 m) when a drone starts or lands; "
                    "start it a little after the hatch leaves (they clear its edge at 92 % of their travel)")
    q = plan(part)
    y0, y1 = PAD_REST - PAD_T, PAD_REST
    q.plate(chamfer_square(PAD, 0.3), y0, y1 - 0.04, "graphite", 0.03, lv=2)
    q.plate(chamfer_square(PAD - 0.04, 0.28), y1 - 0.04, y1, "floor", 0.0, lv=2)
    b = Pen(part)
    # landing target: hazard border, ring, petrol disc, drone silhouette, chevrons
    for k in range(4):
        m = q.sub(Matrix.Rotation(math.radians(90 * k), 4, 'Z'))
        for i in range(6):
            u = -1.05 + i * 0.42
            m.plate([(u, 1.38), (u + 0.2, 1.38), (u + 0.34, 1.5), (u + 0.14, 1.5)], y1 - 0.004, y1 + 0.006, "hazard", 0, lv=1)
    b.ring((0, y1 - 0.004, 0), Y, 1.18, 1.26, 0, 0.012, "glow_cyan", 48, 0, lv=1)
    b.ring((0, y1 - 0.004, 0), Y, 1.27, 1.31, 0, 0.01, "safety", 48, 0, lv=1)
    b.lathe((0, y1 - 0.004, 0), Y, [(1.0, 0.0), (1.0, 0.01), (0, 0.01)], "petrol", 40, lv=1)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        c = Vector((math.cos(a) * 0.48, 0, math.sin(a) * 0.48))
        b.ring((c.x, y1 + 0.005, c.z), Y, 0.18, 0.24, 0, 0.008, "hull", 24, 0, lv=0)
        b.sub(trs((c.x / 2, y1 + 0.009, c.z / 2), (0, -45 - 90 * k, 0))).box((0, 0, 0), (0.5, 0.008, 0.07), "hull", bevel=0, lv=0)
    b.box((0, y1 + 0.009, 0), (0.24, 0.01, 0.34), "hull", bevel=0, lv=0)
    for k in range(4):
        m = q.sub(Matrix.Rotation(math.radians(90 * k), 4, 'Z'))
        m.plate([(-0.12, 1.06), (0.0, 1.16), (0.12, 1.06), (0.12, 1.12), (0.0, 1.22), (-0.12, 1.12)], y1 - 0.004, y1 + 0.009, "safety", 0, lv=0)
    # corner landing lamps and guide shoes
    for sx in (-1, 1):
        for sz in (-1, 1):
            b.lathe((sx * 1.3, y1 - 0.01, sz * 1.3), Y, [(0.07, 0), (0.07, 0.02), (0.05, 0.04), (0, 0.045)], "glow_amber", 12, lv=0)
            m = Pen(part, axis_frame(Vector((sx * 1.37, y0 + 0.1, sz * 1.37)), (sx, 0, sz)))
            m.box((0, 0, 0.02), (0.22, 0.16, 0.1), "safety", bevel=0.01, lv=1)
            m.tube((0, 0, 0.06), (0, 0, 0.1), 0.05, "iron", 10, lv=0)
    # underside: two drive beams
    for s in (-1, 1):
        b.box((0, y0 - 0.06, s * 0.7), (2.6, 0.12, 0.16), "graphite_dark", bevel=0.02, lv=1)
    for i, (sx, sz) in enumerate(((-1, 1), (1, 1), (1, -1), (-1, -1))):
        clamp(r, part, i, sx, sz, y1)
    r.anchor("Landeplatz", (0, y1, 0), part)


def clamp(r, pad, i, sx, sz, top):
    """Foot clamp on the diagonal of the pad: hinge outside, jaw lying flat towards the middle."""
    hinge = Vector((sx * 1.06, top + 0.035, sz * 1.06))
    axis = Vector((sz, 0, -sx)).normalized()          # tangent: turning lifts the jaw
    b = Pen(pad)
    m = Pen(pad, axis_frame(hinge, (sx, 0, sz)))
    for s in (-1, 1):
        b.box(tuple(hinge + axis * s * 0.09 + Vector((0, -0.01, 0))), (0.06, 0.07, 0.06), "graphite", bevel=0, lv=0)
    part = r.moving(f"Klammer{i}", tuple(hinge), pad, "Turn", tuple(round(c, 6) for c in axis), -65, "working",
                    "foot clamp folds up against the docked drone's foot (the four are mirrored by their axis)")
    f = Pen(part, bone_frame(hinge, -Vector((sx, 0, sz)).normalized(), Y, axis))
    f.tube((0, 0, -0.07), (0, 0, 0.07), 0.03, "iron", 10, lv=0)
    f.box((0.12, 0, 0), (0.26, 0.05, 0.1), "safety", bevel=0.012, lv=0)
    f.box((0.25, 0.03, 0), (0.05, 0.08, 0.12), "graphite", bevel=0.01, lv=0)
    f.box((0.1, 0.028, 0), (0.12, 0.008, 0.04), "hazard", bevel=0, lv=0)


# ------------------------------------------------------------------ roof: housings, hatch leaves, coaming
def roof(r, hall):
    p = r.part("Dach")
    b = Pen(p)
    q = plan(p)
    # deck plates around the well
    if r.lod == 2:
        for x0, x1, z0, z1 in ((-HW + 0.05, -OP, -1.96, 1.96), (OP, HW - 0.05, -1.96, 1.96),
                               (-1.96, 1.96, -HW + 0.05, -OP), (-1.96, 1.96, OP, HW - 0.05)):
            b.span((x0, x1), (DT - 0.04, DT), (z0, z1), "roofing", 0, lv=2)
    else:
        for z0, z1 in ((OP + 0.02, HW - 0.06), (-HW + 0.06, -OP - 0.02)):
            xs = (-1.96, -1.3, -0.65, 0.0, 0.65, 1.3, 1.96)
            for i, (a, c) in enumerate(zip(xs, xs[1:])):
                verts, faces = K.geo_frustum((c - a, z1 - z0), (c - a - 0.04, z1 - z0 - 0.04), 0.045)
                b.put((verts, faces), trs(((a + c) / 2, DT - 0.045, (z0 + z1) / 2)), "roofing" if i % 2 else "hull_dark", 0, lv=1)
        for s in (-1, 1):
            verts, faces = K.geo_frustum((HW - OP - 0.08, 3.9), (HW - OP - 0.12, 3.86), 0.045)
            b.put((verts, faces), trs((s * (OP + HW) / 2, DT - 0.045, 0)), "roofing", 0, lv=1)
    # coaming round the well: graphite frame, hazard top on front and back, light line
    for s in (-1, 1):
        b.span((-OP - 0.04, OP + 0.04), (RT + 0.02, DT + 0.006), sorted((s * OP, s * (OP + 0.14))), "graphite", 0.01, lv=1)
        for k in range(11):
            x = -1.5 + k * 0.3
            q.plate([(x - 0.1, s * (OP + 0.02)), (x + 0.04, s * (OP + 0.02)), (x + 0.12, s * (OP + 0.12)), (x - 0.02, s * (OP + 0.12))], DT + 0.004, DT + 0.01, "hazard", 0, lv=0)
        b.span((-OP + 0.1, OP - 0.1), (RT + 0.04, RT + 0.08), sorted((s * (OP - 0.01), s * (OP + 0.012))), "glow_cyan", 0, lv=1)
    # parapet round the roof edge
    for sd in ("front", "back", "left", "right"):
        f = wall_pen(p, sd, HW)
        f.span((-1.95, 1.95), (RT - 0.04, DT + 0.1), (-0.12, 0.04), "hull", 0.02, lv=2)
        f.span((-1.95, 1.95), (RT - 0.06, RT + 0.02), (-0.1, 0.055), "safety", 0.015, lv=1)
        f.span((-1.6, 1.6), (DT + 0.03, DT + 0.06), (0.02, 0.05), "graphite_dark", 0, lv=0)
    for s in (-1, 1):
        housing(r, p, s)
        leaves(r, hall, s)
    # landing lights on the coaming, front and back
    for sz in (-1, 1):
        for x in (-1.2, -0.4, 0.4, 1.2):
            b.box((x, DT + 0.03, sz * (OP + 0.07)), (0.14, 0.05, 0.08), "graphite", bevel=0.01, lv=0)
            b.lathe((x, DT + 0.05, sz * (OP + 0.07)), Y, [(0.04, 0), (0.035, 0.03), (0, 0.04)], "glow_amber" if abs(x) > 1 else "glow_cyan", 10, lv=0)
    r.anchor("Start", (0, 2.7, 0), p)
    r.anchor("Andockpunkt", (0, DOCK, 0), p)
    return p


def housing(r, p, s):
    """Leaf housing on the roof at side s (x = s * 1.62 .. s * 2.66): a hollow cowl the four leaves slide into."""
    b = Pen(p)
    xa, xb = HOUSE
    # cowl: profile in x-y, drawn along z; the slot under it stays open towards the well
    prof = [(xa, SLOT), (xa, SLOT + 0.07), (xa + 0.1, SLOT + 0.15), (xa + 0.3, SLOT + 0.19), (xb - 0.3, SLOT + 0.19), (xb - 0.06, SLOT + 0.12),
            (xb, SLOT + 0.04), (xb, DT - 0.03), (xb - 0.08, DT - 0.03), (xb - 0.08, SLOT)]
    b.plate([(s * x, y) for x, y in prof], -HZ, HZ, "hull", 0.02, lv=2)
    for e in (-1, 1):
        b.plate([(s * x, y) for x, y in ((xa, SLOT), (xa, SLOT + 0.07), (xa + 0.1, SLOT + 0.15), (xa + 0.3, SLOT + 0.19), (xb - 0.3, SLOT + 0.19),
                                         (xb - 0.06, SLOT + 0.12), (xb, SLOT + 0.04), (xb, DT - 0.03), (xa, DT - 0.03))],
                *sorted((e * (HZ - 0.08), e * (HZ + 0.02))), "hull_shade", 0.015, lv=2)
    lo, hi = sorted((s * (xa + 0.32), s * (xb - 0.32)))
    b.span((lo, hi), (SLOT + 0.185, SLOT + 0.2), (-HZ + 0.25, HZ - 0.25), "petrol", 0.005, lv=1)
    lo2, hi2 = sorted((s * (xa + 0.5), s * (xa + 0.55)))
    b.span((lo2, hi2), (SLOT + 0.195, SLOT + 0.21), (-HZ + 0.4, HZ - 0.4), "glow_cyan", 0, lv=1)
    # orange edge on the lip, hazard chevrons below it
    f = side(p, 0)
    f.plate([(-HZ + 0.06, SLOT + 0.07), (HZ - 0.06, SLOT + 0.07), (HZ - 0.06, SLOT + 0.11), (-HZ + 0.06, SLOT + 0.11)],
            *sorted((s * (xa - 0.012), s * (xa + 0.06))), "safety", 0.006, lv=1)
    for k in range(9):
        z = -1.6 + k * 0.4
        f.plate([(z - 0.14, SLOT + 0.004), (z, SLOT + 0.004), (z + 0.05, SLOT + 0.066), (z - 0.09, SLOT + 0.066)],
                *sorted((s * (xa - 0.01), s * (xa - 0.002))), "hazard", 0, lv=0)
    b.span(sorted((s * (xa - 0.004), s * (xa + 0.01))), (SLOT, SLOT + 0.07), (-HZ + 0.1, HZ - 0.1), "graphite_dark", 0, lv=1)
    for e in (-1, 1):
        g = Pen(p, bone_frame((s * (xb - 0.2), SLOT + 0.155, e * 1.3), (0, 0, 1), (s * 0.34, 0.94, 0), (s * 0.94, -0.34, 0)))
        g.louvre((-0.3, 0.3), (-0.07, 0.07), (-0.01, 0.02), 3, lv=0)
        # landing light on the inner corner
        b.box((s * (xa + 0.16), SLOT + 0.19, e * (HZ - 0.16)), (0.16, 0.05, 0.16), "graphite", bevel=0.01, lv=0)
        b.lathe((s * (xa + 0.16), SLOT + 0.21, e * (HZ - 0.16)), Y, [(0.055, 0), (0.05, 0.04), (0, 0.05)], "glow_amber", 10, lv=0)
    for k in range(4):
        b.screw((s * (xb - 0.12), SLOT + 0.135, -1.5 + k), (s * 0.5, 0.86, 0), 0.022)
    # foot of the cowl on the parapet: graphite rail with bolts
    b.span(sorted((s * (xb - 0.1), s * (xb + 0.02))), (RT - 0.02, DT - 0.02), (-HZ + 0.1, HZ - 0.1), "graphite", 0.01, lv=1)


def landing_ring(part, s, x0, x1, y):
    """The part of the painted landing ring (and the centre cross) that lies on a leaf spanning |x| = x0 .. x1 on side s."""
    q = plan(part)
    n = 64
    for k in range(n):
        a0, a1 = 2 * math.pi * k / n, 2 * math.pi * (k + 1) / n
        mid = (a0 + a1) / 2
        x = math.cos(mid) * 1.24
        if x * s <= 0 or not x0 <= abs(x) < x1:
            continue
        for r0, r1, colour in ((1.16, 1.32, "safety"), (0.98, 1.02, "hull")):
            if colour == "hull" and k % 2:
                continue
            pts = [(math.cos(a0) * r0, math.sin(a0) * r0), (math.cos(a0) * r1, math.sin(a0) * r1), (math.cos(a1) * r1, math.sin(a1) * r1), (math.cos(a1) * r0, math.sin(a1) * r0)]
            q.plate(pts, y - 0.003, y + 0.005, colour, 0, lv=1 if colour == "safety" else 0)
    if x0 < 0.1:
        lo, hi = sorted((s * 0.008, s * 0.07))
        q.plate([(lo, -0.5), (hi, -0.5), (hi, 0.5), (lo, 0.5)], y - 0.003, y + 0.005, "hull", 0, lv=1)
        lo, hi = sorted((s * 0.07, s * 0.5))
        q.plate([(lo, -0.06), (hi, -0.06), (hi, 0.06), (lo, 0.06)], y - 0.003, y + 0.005, "hull", 0, lv=1)


def leaves(r, hall, s):
    """Two hatch leaves on side s: the outer (upper) one hangs in the hall, the inner (lower) one in the outer leaf.
    Each slides LEAF metres outwards, so the inner one travels twice as far and both end up inside the housing."""
    outer = r.moving(f"Luke{'L' if s < 0 else 'R'}0", (s * 1.28, HIGH[0], 0), hall, "Slide", X, s * LEAF, "gate",
                     "outer hatch leaf slides into its housing when a drone starts or lands")
    b = Pen(outer)
    lo, hi = sorted((s * 0.83, s * 1.71))
    b.span((lo, hi), HIGH, (-1.7, 1.7), "hull_shade", 0.012, lv=2)
    for z in (-1.52, 1.52):
        b.span((lo + 0.05, hi - 0.05), (HIGH[1], HIGH[1] + 0.016), (z - 0.05, z + 0.05), "graphite", 0.004, lv=0)
    q = plan(outer)
    for z in (-0.32, 0.0, 0.32):
        q.plate([(s * 0.9, z - 0.1), (s * 1.06, z), (s * 0.9, z + 0.1), (s * 0.95, z)], HIGH[1] - 0.004, HIGH[1] + 0.006, "safety", 0, lv=0)
    b.span(sorted((s * 0.83, s * 0.87)), (HIGH[0] - 0.006, HIGH[1] + 0.004), (-1.7, 1.7), "graphite_dark", 0, lv=1)
    landing_ring(outer, s, 0.85, 2.0, HIGH[1])
    inner = r.moving(f"Luke{'L' if s < 0 else 'R'}1", (s * 0.44, LOW[0], 0), outer, "Slide", X, s * LEAF, "gate",
                     "inner hatch leaf rides in the outer one and slides the same way (twice the travel in total)")
    b = Pen(inner)
    lo, hi = sorted((s * 0.004, s * 0.88))
    b.span((lo, hi), LOW, (-1.7, 1.7), "hull", 0.012, lv=2)
    e0, e1 = sorted((s * 0.004, s * 0.03))
    b.span((e0, e1), (LOW[0] - 0.004, LOW[1] + 0.004), (-1.7, 1.7), "hose", 0, lv=1)
    for z in (-1.45, 1.45):
        b.hazard((s * 0.36, LOW[1] + 0.002, z), (0.6, 0.18, 0.012), 3, rot=(-90, 0, 0), lv=0)
    for z in (-1.52, 1.52):
        b.span(sorted((s * 0.7, s * 0.8)), (LOW[1], LOW[1] + 0.012), (z - 0.12, z + 0.12), "graphite", 0, lv=0)
    landing_ring(inner, s, 0.0, 0.85, LOW[1])


# ------------------------------------------------------------------ roof machines
CAP = RT + 0.32                # top of the corner columns: beacon, radar, wind vane and aerial stand on them
TOWER = 2.24                   # x and z of their centre


def foot(b, x, z, r=0.17):
    """Round foot plate on a column cap with four bolts."""
    b.lathe((x, CAP, z), Y, [(r, 0), (r, 0.025), (r - 0.03, 0.04), (0, 0.04)], "graphite", 18, lv=1)
    b.screws((x, CAP + 0.04, z), Y, r - 0.05, 4, 0.016, phase=math.pi / 4)


def beacon(r, roof_part):
    x, z = -TOWER, TOWER
    b = Pen(roof_part)
    foot(b, x, z)
    b.tube((x, CAP + 0.04, z), (x, CAP + 0.1, z), 0.06, "graphite", 12, lv=0)
    b.lathe((x, CAP + 0.08, z), Y, [(0.12, 0), (0.14, 0.03), (0.14, 0.06), (0.11, 0.08)], "safety", 16, lv=1)
    part = r.moving("Rundumleuchte", (x, CAP + 0.16, z), roof_part, "Spin", Y, 200, "gate", "beacon reflector turns while a drone starts or lands")
    q = Pen(part)
    q.lathe((x, CAP + 0.15, z), Y, [(0.095, 0), (0.1, 0.13), (0.055, 0.17), (0, 0.18)], "glow_amber", 14, lv=2)
    arc = [(0.08 * math.cos(math.radians(a)), 0.08 * math.sin(math.radians(a))) for a in range(-70, 71, 20)]
    arc += [(0.065 * math.cos(math.radians(a)), 0.065 * math.sin(math.radians(a))) for a in range(70, -71, -20)]
    Pen(part, Matrix.Translation((x, CAP + 0.17, z)) @ PLAN).plate(arc, 0.0, 0.12, "chrome", 0, lv=1)
    for a in range(0, 360, 90):
        c, s = math.cos(math.radians(a + 45)), math.sin(math.radians(a + 45))
        b.hose([(x + 0.125 * c, CAP + 0.15, z + 0.125 * s), (x + 0.115 * c, CAP + 0.31, z + 0.115 * s), (x, CAP + 0.34, z)], 0.009, "graphite", 0.05, 5, lv=0)


def radar(r, roof_part):
    x, z = TOWER, -TOWER
    b = Pen(roof_part)
    foot(b, x, z)
    b.lathe((x, CAP + 0.04, z), Y, [(0.13, 0), (0.1, 0.06), (0.07, 0.09), (0.07, 0.13), (0, 0.13)], "hull", 16, lv=1)
    part = r.moving("Radar", (x, CAP + 0.17, z), roof_part, "Spin", Y, 60, "always", "search radar")
    q = Pen(part)
    q.tube((x, CAP + 0.16, z), (x, CAP + 0.21, z), 0.065, "safety", 14, lv=1)
    m = q.sub(Matrix.Translation((x, CAP + 0.27, z)) @ Matrix.Rotation(math.radians(45), 4, 'Y'))
    m.plate([(-0.36, -0.055), (0.36, -0.055), (0.4, 0.0), (0.36, 0.055), (-0.36, 0.055), (-0.4, 0.0)], -0.035, 0.045, "hull", 0.012, lv=1)
    m.box((0, 0, 0.05), (0.64, 0.07, 0.012), "graphite_dark", bevel=0, lv=0)
    m.box((0, 0, 0.058), (0.52, 0.02, 0.008), "glow_cyan", bevel=0, lv=0)
    m.box((0, -0.03, -0.06), (0.2, 0.06, 0.07), "safety", bevel=0.012, lv=0)


def wind_vane(r, roof_part):
    x, z = -TOWER, -TOWER
    b = Pen(roof_part)
    foot(b, x, z, 0.14)
    b.tube((x, CAP + 0.04, z), (x, CAP + 0.2, z), 0.03, "chrome", 10, lv=1)
    b.ring((x, CAP + 0.04, z), Y, 0.025, 0.06, 0, 0.04, "safety", 12, lv=0)
    vane = r.moving("Windfahne", (x, CAP + 0.2, z), roof_part, "Turn", Y, 35, "swing", "wind sensor vane wanders to and fro while drones fly")
    q = Pen(vane)
    q.tube((x, CAP + 0.19, z), (x, CAP + 0.26, z), 0.035, "graphite", 10, lv=0)
    q.tube((x - 0.3, CAP + 0.235, z), (x + 0.2, CAP + 0.235, z), 0.012, "chrome", 6, lv=0)
    Pen(vane, bone_frame((x - 0.28, CAP + 0.235, z), X, Y, Z)).plate([(-0.02, 0), (-0.15, 0.09), (-0.11, 0), (-0.15, -0.07)], -0.007, 0.007, "safety", 0, lv=0)
    q.lathe((x + 0.2, CAP + 0.235, z), X, [(0.022, 0), (0, 0.06)], "safety", 8, lv=0)
    cups = r.moving("Anemometer", (x, CAP + 0.26, z), vane, "Spin", Y, 240, "always", "anemometer cups always turn")
    q = Pen(cups)
    q.tube((x, CAP + 0.26, z), (x, CAP + 0.31, z), 0.016, "chrome", 8, lv=0)
    for k in range(3):
        a = math.radians(120 * k)
        c = Vector((x + 0.13 * math.cos(a), CAP + 0.31, z + 0.13 * math.sin(a)))
        q.tube((x, CAP + 0.31, z), tuple(c), 0.007, "chrome", 5, lv=0)
        q.lathe(tuple(c), (-math.sin(a), 0, math.cos(a)), [(0, -0.028), (0.032, -0.01), (0.036, 0.018), (0.031, 0.018), (0.027, -0.005), (0, -0.018)], "hull", 10, lv=0)


def fuel_arm(r, roof_part, i):
    """Refuelling arm on the roof strip in front of (i = 0) / behind (i = 1) the well. Parked along the strip, it swings
    over the pad edge when working and pushes its nozzle out."""
    s = 1 if i == 0 else -1
    bx, bz = -s * 1.15, s * 2.12
    d = s                                            # parked direction along x
    b = Pen(roof_part)
    b.lathe((bx, DT, bz), Y, [(0.2, 0), (0.2, 0.04), (0.16, 0.08), (0.14, 0.18), (0, 0.18)], "graphite", 18, lv=1)
    b.ring((bx, DT, bz), Y, 0.14, 0.16, 0.1, 0.14, "hazard", 18, lv=0)
    # fuel tank beside the base (the corner beyond it carries the beacon / the radar)
    tx, tz = bx - d * 0.5, bz + s * 0.1
    b.lathe((tx, DT, tz), Y, [(0.12, 0), (0.13, 0.03), (0.13, 0.26), (0.09, 0.31), (0.04, 0.33), (0, 0.33)], "red", 16, lv=1)
    b.ring((tx, DT + 0.15, tz), Y, 0.128, 0.14, 0, 0.04, "hull", 16, lv=0)
    b.tube((tx, DT + 0.33, tz), (tx, DT + 0.37, tz), 0.03, "brass", 8, lv=0)
    b.hose([(bx - d * 0.12, DT + 0.07, bz + s * 0.12), (bx - d * 0.3, DT + 0.12, bz + s * 0.14), (tx + d * 0.1, DT + 0.12, tz)], 0.025, "hose", 0.06, 7, lv=0)
    arm = r.moving(f"Tankarm{i}", (bx, DT + 0.18, bz), roof_part, "Turn", Y, 45, "working",
                   "refuelling arm swings from its parking place over the edge of the raised platform")
    q = Pen(arm)
    q.lathe((bx, DT + 0.18, bz), Y, [(0.15, 0), (0.15, 0.06), (0.12, 0.1), (0, 0.1)], "safety", 18, lv=1)
    a, c = Vector((bx, DT + 0.3, bz)), Vector((bx + d * 1.0, DT + 0.3, bz))
    q.box(tuple((a + c) / 2 + Vector((0, 0.0, 0))), (1.06, 0.12, 0.14), "hull", bevel=0.02, lv=1)
    q.box(tuple((a + c) / 2 + Vector((0, 0.065, 0))), (0.8, 0.012, 0.05), "graphite_dark", bevel=0, lv=0)
    q.box(tuple((a + c) / 2 + Vector((0, 0.072, 0))), (0.7, 0.008, 0.02), "glow_cyan", bevel=0, lv=0)
    q.tube((bx, DT + 0.2, bz), (bx, DT + 0.37, bz), 0.075, "graphite", 14, lv=0)
    q.hose([(bx + d * 0.1, DT + 0.24, bz - s * 0.08), (bx + d * 0.55, DT + 0.22, bz - s * 0.09), (bx + d * 0.95, DT + 0.24, bz - s * 0.08)], 0.022, "red", 0.1, 6, lv=0)
    q.box((bx + d * 1.02, DT + 0.3, bz), (0.12, 0.17, 0.18), "safety", bevel=0.02, lv=0)
    noz = r.moving(f"Tankduese{i}", (bx + d * 1.0, DT + 0.3, bz), arm, "Slide", X, d * 0.34, "working",
                   "telescopic nozzle pushes out of the arm towards the docked drone", bright=True)
    q = Pen(noz)
    q.tube((bx + d * 0.62, DT + 0.3, bz), (bx + d * 1.18, DT + 0.3, bz), 0.035, "chrome", 10, lv=0)
    q.tube((bx + d * 1.16, DT + 0.3, bz), (bx + d * 1.22, DT + 0.3, bz), 0.05, "graphite", 10, lv=0)
    q.lathe((bx + d * 1.22, DT + 0.3, bz), (d, 0, 0), [(0.045, 0), (0.03, 0.06), (0.018, 0.08), (0, 0.08)], "safety", 10, lv=0)
    q.lathe((bx + d * 1.22, DT + 0.3, bz), (d, 0, 0), [(0.012, 0.08), (0, 0.09)], "glow_amber", 6, lv=0)


def roof_extras(r, roof_part):
    b = Pen(roof_part)
    # front right column: aerial with a red light
    x, z = TOWER, TOWER
    foot(b, x, z, 0.13)
    b.tube((x, CAP + 0.04, z), (x, CAP + 0.32, z), 0.025, "chrome", 8, lv=0)
    b.ring((x, CAP + 0.04, z), Y, 0.02, 0.055, 0, 0.05, "safety", 12, lv=0)
    b.lathe((x, CAP + 0.32, z), Y, [(0.035, 0), (0.035, 0.025), (0, 0.05)], "glow_red", 8, lv=0)
    for k in range(3):
        b.tube((x, CAP + 0.12 + k * 0.07, z), (x - 0.08, CAP + 0.12 + k * 0.07, z - 0.08), 0.007, "chrome", 5, lv=0)
    # cable trays along the strips
    for s in (-1, 1):
        b.box((0.55 * s, DT + 0.02, s * 2.36), (0.7, 0.04, 0.12), "graphite", bevel=0, lv=0)
        for k in range(2):
            b.tube((0.2 * s, DT + 0.03, s * 2.33 + k * 0.05), (0.9 * s, DT + 0.03, s * 2.33 + k * 0.05), 0.016, ("hose", "safety")[k], 6, lv=0)


def build(r):
    plinth(r)
    hall_part = hall(r)
    door_leaves(r, hall_part)
    charging_coils(r, hall_part)
    wall_fan(r, hall_part)
    lamp(r, hall_part)
    console(r, hall_part)
    w = well(r, hall_part)
    lift(r, w)
    top = roof(r, hall_part)
    beacon(r, top)
    radar(r, top)
    wind_vane(r, top)
    fuel_arm(r, top, 0)
    fuel_arm(r, top, 1)
    roof_extras(r, top)
    colliders(r)


def colliders(r):
    # ---- the old proxies, unchanged
    r.collider("Kuppel", (0, 1.2, 0), (5.0, 2.4, 5.0))
    r.collider("Sockel", (0, 0.25, 0), (5.7, 0.5, 5.7))
    r.collider("Pult", (2.1, 0.65, 2.55), (0.9, 1.3, 0.6))
    # ---- new: battery banks at the back, status lamp in its corner niche, screen over the console
    r.collider("Akkus", (0, 1.15, -2.68), (3.9, 1.7, 0.36))
    r.collider("Lampe", (-2.1, 1.85, 2.5), (0.4, 0.66, 0.4))
    r.collider("Pultschirm", (2.18, 1.62, 2.64), (0.78, 0.62, 0.24))
