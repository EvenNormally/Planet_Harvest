"""g28 Airhockey (Building_AirHockey): a working air hockey table for the crew, cell 2 x 4 m, table 1.3 x 2.4 m.

Unity space, metres, origin = footprint centre at the foot. Player A (orange) stands at +z, player B (blue) at -z.

Concept
    A mine blower with a table on top. Under the mint cabinet hangs a ventilation drum from the shaft, its hose feeds the holes of the
    playing surface. Cast end pieces in the colour of the side carry the goals: a notch in the rail with a dark pocket behind it, so the
    goal can be read from the far end too. A gallows from the long side (+x) holds an open frame over the middle of the table; the score
    of the game hangs in it as a sign (anchor Anzeige), orange edge towards A, blue edge towards B.

CONTRACT (the game reads names, places and sizes; it moves the parts by the rules of the game, there is no signal)
    Feld        anchor, middle of the playing surface (0, 0.82, 0); x across +-0.5, z along +-1.0; goals at z = +-1.0, 0.34 wide
    Puck        r 0.04, h 0.012, pivot = its middle on the surface, rest = middle of the field
    Schlaeger_A r 0.06, orange, rest (0, 0.82, +0.7);  Schlaeger_B the same in blue, rest (0, 0.82, -0.7)
    Seite_A/_B  where the players stand, (0, 0, +-1.75), +z of the anchor looks at the table (Seite_A is turned by 180 degrees)
    Anzeige     (0, 1.9, 0), middle of the open frame; clear opening 0.72 x 0.22 m
"""
import math

import g28_formen as F
from g28_formen import PRINT, SIDES, X, Y, Z, cut_rect

FURNITURE = True
NAME = "Building_AirHockey"
DESCRIPTION = ("Airhockey-Tisch 1,3 x 2,4 m auf Feld 2 x 4 m: Spielflaeche mit Luftduesen auf 0,82 m, Bande, Tore an beiden Stirnseiten, Geblaese "
               "unter dem Tisch, Galgen mit offenem Anzeigerahmen. Seite A orange (+z), Seite B blau (-z). Pivot = Boden.")
SIZE = 2.4
FOOTPRINT = (2.0, 4.0)
HEIGHT = 2.14
LEVELS = 1
PARTS = ("Puck", "Schlaeger_A", "Schlaeger_B")
ANCHORS = ("Feld", "Seite_A", "Seite_B", "Anzeige")
BUDGET = (12000, 4200, 960)
AO_REACH = 0.12
BAKE_APART = PARTS
UNCOVERED_OK = ("Galgen",)                  # its post has a collider, arm and frame hang over the players' heads

TOP = 0.82
HX, HZ, GOAL = 0.5, 1.0, 0.17               # half playing field, half goal
RAIL = 0.86
OX, OZ = 0.65, 1.2                          # half table
FLOOR = 0.745                               # floor of the goal pockets = top of the cabinet
POST = 0.76                                 # x of the gallows
BOARD = (0.36, 0.11, 1.9)                   # half opening of the score frame, height of its middle
REST = {"A": 0.7, "B": -0.7}

CLEAR = (
    ("play over the field", (-0.49, TOP + 0.001, -0.99), (0.49, 1.7, 0.99), PARTS),
    ("place of player A", (-0.6, 0.05, 1.25), (0.6, 2.0, 1.95), ()),
    ("place of player B", (-0.6, 0.05, -1.95), (0.6, 2.0, -1.25), ()),
    ("sign in the frame", (-0.35, 1.795, -0.2), (0.35, 2.005, 0.2), ()),
)
VIEWS = (
    ("vorne", (-2.6, 2.1, 3.3), (0.0, 0.85, 0.0), 36, (-1.3, 0, -0.6, 60)),
    ("spieler_a", (0.0, 1.55, 1.95), (0.0, 0.75, -0.1), 62, None),
    ("spieler_b", (0.0, 1.55, -1.95), (0.0, 0.75, 0.1), 62, None),
    ("oben", (0.001, 4.6, 0.0), (0.0, 0.8, 0.0), 40, None),
    ("rechts", (3.4, 1.2, 1.4), (0.0, 0.85, 0.0), 40, None),
    ("tor", (-0.55, 1.35, 1.75), (0.05, 0.8, 0.95), 42, None),
    ("unten", (-2.1, 0.55, 1.7), (0.0, 0.42, 0.0), 40, None),
)


def cabinet(r, b):
    p = F.pen(b)
    p.slab((-0.60, 0.60), (0.53, FLOOR), (-1.14, 1.14), "mint", 0.0, lv=2, foot=0.02, cuts=(0.575, 0.66))
    # carrying frame below the cabinet
    for s in (-1, 1):
        p.slab(sorted((s * 0.545, s * 0.615)), (0.485, 0.55), (-1.15, 1.15), "graphite", 0.006, lv=1)
        p.slab((-0.56, 0.56), (0.49, 0.545), sorted((s * 1.085, s * 1.155)), "graphite", 0.0, lv=1)
        for z in (-0.92, 0.92):
            F.leg(p, s * 0.5, z, 0.5, 0.055, SIDES["A" if z > 0 else "B"][0])
        p.slab((-0.46, 0.46), (0.185, 0.24), sorted((s * 0.895, s * 0.945)), "graphite", 0.0, lv=1)
    p.slab((-0.03, 0.03), (0.192, 0.233), (-0.91, 0.91), "graphite", 0.0, lv=1)
    # long sides: air intakes, name plate with the sign of the game, rivets
    for s in (-1, 1):
        f = F.side(b, s * 0.60, s)
        for z in (-0.62, 0.62):
            f.intake((z - 0.2, z + 0.2), (0.575, 0.695), 0.0, 4)
        f.plate(cut_rect(-0.2, 0.2, 0.575, 0.7, 0.025), -0.006, 0.012, "graphite", lv=1)
        f.turn_((0, 0.645, 0.008), Z, [(0.05, 0), (0.05, 0.012), (0.044, 0.016)], "hazard", (20, 10, 6))
        f.turn_((0, 0.645, 0.02), Z, [(0.03, 0), (0.03, 0.009)], "graphite", (16, 8, 6))
        for q, k in SIDES.items():
            z = k[2] * 0.105
            f.span(sorted((z - 0.045, z + 0.045)), (0.635, 0.655), (0.004, 0.019), k[0])
        for z in (-1.06, -0.36, 0.36, 1.06):
            for y in (0.59, 0.70):
                f.screw((z, y, 0.0), Z, 0.009, "steel_light")
    # playing surface with the holes for the air
    p.sheet((-HX - 0.012, HX + 0.012), (-HZ, HZ), TOP - PRINT, FLOOR - 0.012, 6, 12, "ice")


def marks(r, b):
    p = F.pen(b)
    y0, y1 = TOP - 0.008, TOP
    p.slab((-HX - 0.004, HX + 0.004), (y0, y1), (-0.009, 0.009), "ice_red", lv=2)
    for a in (0, 180):
        p.arc((0, 0), 0.158, 0.172, a + 4.5, a + 175.5, y0, y1, "ice_red", 24)
    for q, (light, dark, s) in SIDES.items():
        z = s * (HZ + 0.004)
        a = (180, 360) if s > 0 else (0, 180)
        p.arc((0, z), 0.0, 0.195, *a, y0, y1, light, 24, lv=1)
        p.arc((0, z), 0.226, 0.240, *a, y0, y1, light, 28)
        p.slab((-HX - 0.004, HX + 0.004), (y0, y1), (s * 0.5 - 0.006, s * 0.5 + 0.006), light, lv=1)
    if r.lod:
        return
    for i in range(10):
        for j in range(20):
            x, z = -0.45 + 0.1 * i, -0.95 + 0.1 * j
            d, g = math.hypot(x, z), math.hypot(x, abs(z) - HZ)
            if abs(d - 0.165) < 0.018 or g < 0.21 or abs(g - 0.233) < 0.018:
                continue
            h = 0.0052
            v = [(x - h, 0, z - h), (x + h, 0, z - h), (x + h, 0, z + h), (x - h, 0, z + h)]
            t = [(x + (q[0] - x) * 0.8, TOP - PRINT + 0.0013, z + (q[2] - z) * 0.8) for q in v]
            v = [(q[0], TOP - PRINT - 0.003, q[2]) for q in v]
            p.raw(v + t, [(4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], "ice_dot", lv=0)


def rails(r, b):
    p = F.pen(b)
    for s in (-1, 1):                                           # long rails: steel cushion strip on a dark body
        prof = [(HX, 0.735), (HX, RAIL - 0.006), (HX + 0.006, RAIL), (0.615, RAIL), (0.645, 0.832), (0.645, 0.735)] if r.lod == 0 else \
            [(HX, 0.735), (HX, RAIL), (0.625, RAIL), (0.645, 0.83), (0.645, 0.735)] if r.lod == 1 else [(HX, 0.735), (HX, RAIL), (0.645, RAIL), (0.645, 0.735)]
        p.loft([[(s * x, y, z) for x, y in prof] for z in ((-HZ - 0.02, -HZ + 0.06, HZ - 0.06, HZ + 0.02) if r.lod < 2 else (-HZ - 0.02, HZ + 0.02))], "graphite", lv=2)
        p.slab(sorted((s * 0.512, s * 0.532)), (RAIL - 0.01, RAIL + 0.004), (-HZ - 0.01, HZ + 0.01), "steel_light", 0.0, lv=1)
        for i in range(8):
            p.screw((s * 0.578, RAIL, -0.875 + 0.25 * i), Y, 0.012, "steel_light")
        for q, (light, dark, k) in SIDES.items():               # coloured half of the outer flank
            f = F.side(b, s * 0.645, s)
            f.span(sorted((k * 0.06, k * 0.96)), (0.762, 0.79), (-0.006, 0.006), light, lv=1)
    for q, (light, dark, s) in SIDES.items():
        for e in (-1, 1):                                       # cast end pieces left and right of the goal
            poly = [(e * GOAL, s * HZ), (e * OX, s * HZ), (e * OX, s * 1.1), (e * 0.56, s * OZ), (e * GOAL, s * OZ)]
            p.block(poly, 0.715, RAIL + 0.01, light, 0.012, lv=2, foot=0.012)
            for x, z in ((0.225, 1.155), (0.52, 1.155), (0.6, 1.05)):
                p.turn_((e * x, RAIL + 0.004, s * z), Y, [(0.022, 0), (0.022, 0.012), (0.018, 0.014)], "steel_mid", (12, 6, 6), lv=0)
                p.screw((e * x, RAIL + 0.018, s * z), Y, 0.012)
        # pocket: dark floor, bridge at its back with a light on it
        p.slab((-GOAL - 0.02, GOAL + 0.02), (0.72, FLOOR + 0.006), sorted((s * 0.97, s * 1.13)), "graphite_dark", 0.0, lv=1)
        p.slab((-GOAL - 0.01, GOAL + 0.01), (0.73, TOP - 0.006), sorted((s * 0.98, s * (HZ + 0.0065))), "graphite_dark", 0.0, lv=1)
        p.slab((-GOAL - 0.02, GOAL + 0.02), (0.70, RAIL - 0.002), sorted((s * 1.11, s * (OZ - 0.012))), "graphite", 0.008, lv=2)
        p.slab((-GOAL + 0.03, GOAL - 0.03), (RAIL - 0.01, RAIL + 0.005), sorted((s * 1.135, s * 1.16)), "glow_amber" if s > 0 else "glow_cyan", 0.0, lv=1)
        # below: hatch where the puck comes out again
        f = F.front(b, s * 1.14, s)
        f.frame((-0.17, 0.17), (0.565, 0.695), (-0.006, 0.05), 0.022, dark, lv=1)
        f.span((-0.16, 0.16), (0.575, 0.685), (-0.01, 0.008), "graphite_dark", lv=1)
        f.span((-0.155, 0.155), (0.580, 0.608), (0.0, 0.056), "steel_mid", lv=0)
        for x in (-0.36, 0.36):
            f.plate(cut_rect(x - 0.12, x + 0.12, 0.575, 0.695, 0.02), -0.006, 0.01, "steel_mid", lv=1)
            f.warn((x - 0.1, x + 0.1), (0.595, 0.625), 0.01, 5)
            for u in (-0.095, 0.095):
                f.screw((x + u, 0.67, 0.01), Z, 0.009)


def blower(r, b):
    """Ventilation drum from the mine, slung under the cabinet; its hose goes into the floor of the cabinet."""
    p = F.pen(b)
    p.turn_((0, 0.285, 0), Y, [(0.15, 0), (0.185, 0.02), (0.185, 0.17), (0.16, 0.2), (0.16, 0.26)], "steel_mid", (24, 12, 6), lv=2)
    p.shell((0, 0.355, 0), Y, [(0.18, 0), (0.194, 0), (0.194, 0.035), (0.18, 0.035)], "safety", 24, lv=1)
    p.solid((0, 0.262, 0), Y, [(0.13, 0), (0.13, 0.03)], "graphite_dark", 20, lv=0)
    for k in range(3):
        p.box((0, 0.262 - 0.002 * k, 0), (0.25, 0.012, 0.016), "steel_deep", rot=(0, 60 * k + 15, 0))
    for s in (-1, 1):
        p.slab((-0.05, 0.05), (0.42, 0.54), sorted((s * 0.17, s * 0.2)), "graphite", 0.0, lv=0)
        p.pipe_([(s * 0.13, 0.42, 0), (s * 0.3, 0.42, 0), (s * 0.3, 0.42, s * 0.42), (s * 0.3, 0.545, s * 0.42)], 0.034, "hose", 0.09, 8)
        p.turn_((s * 0.3, 0.5, s * 0.42), Y, [(0.045, 0), (0.045, 0.035)], "steel_light", (12, 6, 6), lv=0)
        p.turn_((s * 0.18, 0.42, 0), (s, 0, 0), [(0.045, 0), (0.045, 0.035)], "steel_light", (12, 6, 6), lv=0)


def gallows(r, b):
    g = F.pen(r.part("Galgen", (POST, 0, 0), b))
    w, h, y = BOARD
    g.slab((POST - 0.035, POST + 0.035), (0.02 if r.lod < 2 else 0.0, 2.105), (-0.035, 0.035), "graphite", 0.008, lv=2)
    g.slab((POST - 0.085, POST + 0.085), (0.0, 0.026), (-0.11, 0.11), "steel_deep", 0.006, lv=1)
    for z in (-0.08, 0.08):
        for x in (-0.055, 0.055):
            g.screw((POST + x, 0.026, z), Y, 0.011)
    f = F.front(g.p)
    f.plate([(POST - 0.02, 1.86), (POST - 0.02, 2.09), (POST - 0.25, 2.09)], -0.012, 0.012, "steel_mid", lv=1)
    g.slab((-0.44, POST + 0.05), (2.075, 2.135), (-0.027, 0.027), "graphite", 0.006, lv=2, foot=0.006)
    for y0 in (0.3, 1.2, 1.62):
        g.slab((POST - 0.041, POST + 0.041), (y0, y0 + 0.05), (-0.041, 0.041), "safety", 0.005, lv=1, foot=0.005)
    for y0 in (0.59, 0.77):                                     # clamps to the table
        g.slab((0.59, POST + 0.045), (y0, y0 + 0.035), (-0.045, 0.045), "steel_mid", 0.0, lv=0)
    # open frame for the score, orange towards A, blue towards B
    t = 0.045
    f.frame((-w - t, w + t), (y - h - t, y + h + t), (-0.022, 0.022), t, "graphite", cut=0.03, lv=2)
    for q, (light, dark, s) in SIDES.items():
        k = F.front(g.p, 0, s)
        k.frame((-w - t + 0.01, w + t - 0.01), (y - h - t + 0.01, y + h + t - 0.01), (0.012, 0.032), 0.024, light, cut=0.024, lv=1)
        for x in (-w - 0.0225, w + 0.0225):
            k.screw((x, y, 0.032), Z, 0.009, "steel_light")
    for x in (-0.28, 0.28):
        g.slab((x - 0.02, x + 0.02), (y + h + t - 0.01, 2.09), (-0.012, 0.012), "steel_mid", 0.0, lv=2)


def pieces(r, b):
    p = F.pen(r.part("Puck", (0, TOP, 0), b))
    p.turn_((0, TOP, 0), Y, [(0.0375, 0.0005), (0.04, 0.0025), (0.04, 0.009), (0.0385, 0.010)], "enamel_dark", (28, 14, 8), lv=2)
    p.turn_((0, TOP + 0.008, 0), Y, [(0.030, 0), (0.030, 0.0036)], "enamel_yellow", (24, 12, 8), lv=2)
    p.turn_((0, TOP + 0.0095, 0), Y, [(0.012, 0), (0.012, 0.0033)], "enamel_dark", (16, 8, 6), lv=0)
    for q in SIDES:
        z, light, dark = REST[q], "enamel_" + q.lower(), f"enamel_{q.lower()}_dark"
        p = F.pen(r.part("Schlaeger_" + q, (0, TOP, z), b))
        n = (28, 14, 8)
        if r.lod < 2:
            # felt foot, dished body with a rim, waist and knob; one body
            p.turn_((0, TOP, z), Y, [(0.054, 0.0005), (0.054, 0.004)], "enamel_dark", n, lv=1)
            p.turn_((0, TOP, z), Y, [(0.058, 0.0025), (0.06, 0.005), (0.06, 0.017), (0.057, 0.020), (0.052, 0.019), (0.045, 0.013), (0.021, 0.013), (0.0165, 0.019),
                                     (0.0165, 0.036), (0.022, 0.043), (0.0235, 0.050), (0.020, 0.057), (0.010, 0.060)] if r.lod == 0 else
                    [(0.06, 0.0025), (0.06, 0.020), (0.045, 0.013), (0.018, 0.013), (0.0165, 0.036), (0.0235, 0.050), (0.012, 0.060)], light, n, lv=1)
            p.turn_((0, TOP + 0.054, z), Y, [(0.0125, 0), (0.0125, 0.0085)], "steel_light", (14, 8, 6), lv=0)
            p.turn_((0, TOP, z), Y, [(0.0195, 0.024), (0.0195, 0.030)], dark, (20, 10, 6), lv=0)
        else:
            p.turn_((0, TOP, z), Y, [(0.06, 0.0005), (0.06, 0.018)], light, n, lv=2)
            p.turn_((0, TOP, z), Y, [(0.021, 0.014), (0.021, 0.060)], light, (6, 6, 6), lv=2)


def build(r):
    b = r.part("Rumpf")
    cabinet(r, b)
    marks(r, b)
    rails(r, b)
    blower(r, b)
    gallows(r, b)
    pieces(r, b)
    r.anchor("Feld", (0, TOP, 0), b)
    r.anchor("Seite_A", (0, 0, 1.75), b, yaw=180.0)
    r.anchor("Seite_B", (0, 0, -1.75), b)
    r.anchor("Anzeige", (0, BOARD[2], 0), b)
    r.collider("Tisch", (0, 0.655, 0), (2 * OX, 0.33, 2 * OZ))
    for i, (x, z) in enumerate(((0.5, 0.92), (-0.5, 0.92), (-0.5, -0.92), (0.5, -0.92))):
        r.collider(f"Bein{i}", (x, 0.25, z), (0.14, 0.5, 0.14))
    r.collider("Geblaese", (0, 0.38, 0), (0.42, 0.24, 0.42))
    r.collider("Galgen", (POST, 1.065, 0), (0.09, 2.13, 0.09))


# The game moves these three in the plane of the field, never by a signal (no row for manifest_to_cs.py). The audit takes each through its
# own reach: the puck over the whole field and into the pockets, a mallet over its half.
AUDIT_MOVES = (
    ("Puck", "slide", X, -(HX - 0.04), HX - 0.04), ("Puck", "slide", Z, -(HZ + 0.05), HZ + 0.05), ("Puck", "spin", Y, 0, 360),
    ("Schlaeger_A", "slide", X, -(HX - 0.062), HX - 0.062), ("Schlaeger_A", "slide", Z, 0.06 - REST["A"], HZ - 0.062 - REST["A"]),
    ("Schlaeger_B", "slide", X, -(HX - 0.062), HX - 0.062), ("Schlaeger_B", "slide", Z, 0.062 - HZ - REST["B"], -0.06 - REST["B"]),
)
AUDIT_ALLOW = (
    ("motion", "Schlaeger_*", "Puck", None, 0, "a mallet reaches the resting puck: the game pushes the puck away"),
)
AUDIT_GROUPS = (
    {"name": "Spiel", "parts": PARTS, "poses": (
        dict(name="Ecken", slides={"Puck": (0.46, 0, 0.96), "Schlaeger_A": (-0.44, 0, 0.24), "Schlaeger_B": (0.44, 0, -0.24)}),
        dict(name="Anstoss", slides={"Puck": (0, 0, 0.3), "Schlaeger_A": (0.1, 0, -0.2), "Schlaeger_B": (-0.44, 0, 0.6)}))},
)
