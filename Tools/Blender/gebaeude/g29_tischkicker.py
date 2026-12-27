"""g29 Tischkicker (Building_Foosball): a working table football for the crew, cell 2 x 2 m, table 1.5 x 0.8 m.

Unity space, metres, origin = footprint centre at the foot. Player A (orange) stands at +z, player B (blue) at -z.

Concept
    A tool chest that became a football table: mint cabinet with riveted corners on four heavy legs, steel rods through brass bushings,
    grips in the colour of the player who holds them. The men are miners with helmet and pack, A looks to +x, B to -x. The goals are framed in
    the colour of the side that defends them and open at the top, so the ball is seen to drop in from both places. A bead counter at the +x end
    is only decoration; the score of the game hangs above it as a sign (anchor Anzeige).

CONTRACT (the game reads names, places and sizes; it moves the parts by the rules of the game, there is no signal)
    Feld        anchor, middle of the pitch (0, 0.80, 0); goal to goal along x +-0.6, across along z +-0.34; goals 0.20 wide
    Ball        r 0.02, pivot = its centre, rest (0, 0.82, 0)
    Stange_*    pivot on the axis of the rod at (x, 0.885, 0); the game slides a rod along z by +-TRAVEL and turns it about z. Rest: men hang
                upright, their feet 1 cm above the pitch. Grips of A at +z, of B at -z
    Seite_A/_B  where the players stand, (0, 0, +-0.80), +z of the anchor looks at the table (Seite_A is turned by 180 degrees)
    Anzeige     (0.85, 1.15, 0) above the bead counter
"""
import g28_formen as F
from g28_formen import PRINT, SIDES, X, Y, Z, cut_rect

FURNITURE = True
NAME = "Building_Foosball"
DESCRIPTION = ("Tischkicker 1,5 x 0,8 m auf Feld 2 x 2 m: Spielfeld auf 0,80 m, acht Stangen mit Bergleuten, Tore an den Stirnseiten (x), "
               "Schiebezaehler am +x-Ende. Seite A orange (+z), Seite B blau (-z). Pivot = Boden.")
SIZE = 1.5
FOOTPRINT = (2.0, 2.0)
HEIGHT = 1.06
LEVELS = 1
TOP, AXIS = 0.80, 0.885
HX, HZ, GOAL = 0.6, 0.34, 0.10              # half pitch, half goal
WALL = 0.92                                 # top of the long walls
FLOOR = 0.74                                # floor of the goal pockets = top of the cabinet
# rod: x, places of the men, travel along z
RODS = {
    "A1": (-0.525, (0.0,), 0.20), "A2": (-0.375, (-0.12, 0.12), 0.17), "B4": (-0.225, (-0.18, 0.0, 0.18), 0.13),
    "A3": (-0.075, (-0.24, -0.12, 0.0, 0.12, 0.24), 0.07), "B3": (0.075, (-0.24, -0.12, 0.0, 0.12, 0.24), 0.07),
    "A4": (0.225, (-0.18, 0.0, 0.18), 0.13), "B2": (0.375, (-0.12, 0.12), 0.17), "B1": (0.525, (0.0,), 0.20),
}
STICKS = tuple("Stange_" + n for n in RODS)
PARTS = ("Ball",) + STICKS
ANCHORS = ("Feld", "Seite_A", "Seite_B", "Anzeige")
BUDGET = (12000, 4200, 960)
AO_REACH = 0.1
BAKE_APART = PARTS
UNCOVERED_OK = STICKS + ("Zaehler",)        # rods, grips and the little counter: no collider
CLEAR = (
    ("place of player A", (-0.7, 0.05, 0.77), (0.7, 2.0, 0.99), ()),
    ("place of player B", (-0.7, 0.05, -0.99), (0.7, 2.0, -0.77), ()),
    ("sign above the counter", (0.7, 1.075, -0.2), (0.95, 1.3, 0.2), ()),
)
VIEWS = (
    ("vorne", (-1.75, 1.75, 1.95), (0.0, 0.68, 0.0), 34, (1.35, 0, -0.5, 290)),
    ("spieler_a", (0.0, 1.55, 0.95), (0.0, 0.78, 0.05), 66, None),
    ("spieler_b", (0.0, 1.55, -0.95), (0.0, 0.78, -0.05), 66, None),
    ("oben", (0.001, 2.75, 0.0), (0.0, 0.8, 0.0), 40, None),
    ("rechts", (2.1, 1.35, 1.25), (0.15, 0.72, 0.0), 36, None),
    ("tor", (-0.05, 1.15, 0.28), (-0.62, 0.84, 0.0), 40, None),
    ("figuren", (0.42, 1.0, 0.75), (0.0, 0.85, 0.0), 30, None),
)


def cabinet(r, b):
    p = F.pen(b)
    x, z, u, w = 0.735, 0.388, 0.635, 0.31                      # points beside the corner angles: the walls take their shade there
    wall = [(-x, -z), (-u, -z), (u, -z), (x, -z), (x, -w), (x, w), (x, z), (u, z), (-u, z), (-x, z), (-x, w), (-x, -w)] if r.lod < 2 else \
        [(-x, -z), (x, -z), (x, z), (-x, z)]
    p.block(wall, 0.52, FLOOR, "mint", cuts=(0.57, 0.67))
    for s in (-1, 1):
        p.slab((-0.745, 0.745), (0.485, 0.54), sorted((s * 0.335, s * 0.397)), "graphite", 0.006, lv=1)
        p.slab(sorted((s * 0.68, s * 0.742)), (0.49, 0.535), (-0.36, 0.36), "graphite", 0.0, lv=1)
        for e in (-1, 1):
            F.leg(p, s * 0.64, e * 0.3, 0.5, 0.05, SIDES["A" if e > 0 else "B"][0])
        p.slab(sorted((s * 0.62, s * 0.66)), (0.185, 0.235), (-0.27, 0.27), "graphite", 0.0, lv=1)
    p.slab((-0.63, 0.63), (0.19, 0.23), (-0.025, 0.025), "graphite", 0.0, lv=1)
    for q, (light, dark, s) in SIDES.items():
        f = F.front(b, s * 0.388, s)
        # coloured band of the side, ball tray in its middle
        f.span((-0.6, -0.17), (0.685, 0.708), (-0.006, 0.008), light, lv=1)
        f.span((0.17, 0.6), (0.685, 0.708), (-0.006, 0.008), light, lv=1)
        f.frame((-0.13, 0.13), (0.57, 0.705), (-0.006, 0.03), 0.02, dark, lv=1)
        f.span((-0.12, 0.12), (0.58, 0.695), (-0.01, 0.006), "graphite_dark", lv=1)
        f.span((-0.115, 0.115), (0.584, 0.604), (0.0, 0.038), "steel_mid", lv=0)
        for x in (-0.385, 0.385):
            f.plate(cut_rect(x - 0.12, x + 0.12, 0.565, 0.66, 0.018), -0.006, 0.008, "steel_mid", lv=1)
            f.warn((x - 0.098, x + 0.098), (0.578, 0.602), 0.008, 6)
            for u in (-0.1, 0.1):
                f.screw((x + u, 0.638, 0.008), Z, 0.008)
    # riveted corner angles
    for s in (-1, 1):
        for e in (-1, 1):
            p.slab(sorted((s * 0.655, s * 0.747)), (0.55, 0.725), sorted((e * 0.325, e * 0.4)), "steel_deep", 0.0, lv=1)
            for y in (0.585, 0.69):
                p.screw((s * 0.7, y, e * 0.4), (0, 0, e), 0.009, "steel_light")
                p.screw((s * 0.747, y, e * 0.362), (s, 0, 0), 0.009, "steel_light")
    f = F.side(b, -0.735, -1)
    f.intake((-0.2, 0.2), (0.575, 0.695), 0.0, 4)
    p.sheet((-HX, HX), (-HZ - 0.008, HZ + 0.008), TOP - PRINT, FLOOR - 0.012, 8, 4, "pitch", 0.04)


def marks(r, b):
    p = F.pen(b)
    y0, y1 = TOP - 0.008, TOP
    p.slab((-0.004, 0.004), (y0, y1), (-HZ - 0.004, HZ + 0.004), "chalk", lv=1)
    for a in (-90, 90):
        p.arc((0, 0), 0.093, 0.101, a + 5, a + 175, y0, y1, "chalk", 20)
    for s in (-1, 1):
        x0, x1 = 0.448, 0.456                                   # penalty area: one body, three sides of a frame
        a, w = 0.17, 0.008
        poly = [(HX + 0.004, -a), (x0, -a), (x0, a), (HX + 0.004, a), (HX + 0.004, a - w), (x1, a - w), (x1, -a + w), (HX + 0.004, -a + w)]
        F.F4.plan(b).plate([(s * x, z) for x, z in poly], y0, y1, "chalk", lv=1)
        p.arc((s * (x0 - 0.004), 0), 0.052, 0.060, *((92, 268) if s > 0 else (-88, 88)), y0, y1, "chalk", 14, lv=0)


def walls(r, b):
    p, lod = F.pen(b), r.lod
    for q, (light, dark, s) in SIDES.items():
        c = 0.007 if lod == 0 else 0.0
        prof = [(HZ, 0.725), (HZ, WALL - c), (HZ + c, WALL), (0.40 - c, WALL), (0.40, WALL - c), (0.40, 0.725)] if c else \
            [(HZ, 0.725), (HZ, WALL), (0.40, WALL), (0.40, 0.725)]
        p.loft([[(x, y, s * z) for z, y in prof] for x in (-0.75, 0.75)], "graphite", lv=2)
        p.slab((-0.7, 0.7), (WALL - 0.01, WALL + 0.004), sorted((s * 0.36, s * 0.38)), light, 0.0, lv=1)
        f = F.front(b, s * 0.40, s)
        for x in (-0.68, 0.68):
            for y in (0.765, 0.885):
                f.screw((x, y, 0.0), Z, 0.011, "steel_light")
        for n, (x, men, way) in RODS.items():                   # bushings on both faces of both walls
            p.turn_((x, AXIS, s * 0.396), (0, 0, s), [(0.02, 0), (0.02, 0.008), (0.0155, 0.0125)], "brass", (8, 6, 6), lv=0)
            p.turn_((x, AXIS, s * (HZ + 0.004)), (0, 0, -s), [(0.017, 0), (0.017, 0.007)], "brass", (8, 6, 6), lv=0)
    for q, s in (("A", -1), ("B", 1)):                          # end blocks and goal; A defends -x
        light, dark, _ = SIDES[q]
        for e in (-1, 1):
            # above the ball the face steps back, so the foot of the keeper turns past it
            prof = [(HX, 0.728), (HX, 0.862), (HX + 0.013, 0.874), (HX + 0.013, 0.906), (HX + 0.019, 0.912), (0.736, 0.912), (0.742, 0.906), (0.742, 0.728)] if lod == 0 else \
                [(HX, 0.728), (HX, 0.862), (HX + 0.013, 0.874), (HX + 0.013, 0.912), (0.742, 0.912), (0.742, 0.728)] if lod == 1 else \
                [(HX, 0.728), (HX, 0.912), (0.742, 0.912), (0.742, 0.728)]
            p.loft([[(s * x, y, e * z) for x, y in prof] for z in (GOAL, HZ + 0.01)], light, lv=2)
            for x in (0.645, 0.71):
                p.screw((s * x, 0.912, e * 0.22), Y, 0.011, "steel_light")
        # goal: dark pocket, bar across its mouth, net of thin rods over the top
        p.slab(sorted((s * (HX - 0.01), s * 0.73)), (0.72, FLOOR + 0.006), (-GOAL - 0.01, GOAL + 0.01), "graphite_dark", 0.0, lv=1)
        p.slab(sorted((s * (HX - 0.014), s * (HX + 0.005))), (0.73, TOP - 0.006), (-GOAL - 0.008, GOAL + 0.008), "graphite_dark", 0.0, lv=1)
        p.slab(sorted((s * 0.705, s * 0.737)), (0.7215, 0.907), (-GOAL - 0.01, GOAL + 0.01), "graphite", 0.0, lv=2)
        p.slab(sorted((s * (HX + 0.0155), s * (HX + 0.031))), (0.880, 0.905), (-GOAL - 0.01, GOAL + 0.01), "chalk", 0.0, lv=1)
        for i in range(5):
            z = -0.066 + 0.033 * i
            p.tube((s * (HX + 0.026), 0.8925, z), (s * 0.712, 0.8925, z), 0.0024, "steel_light", 6, lv=0)
        p.tube((s * 0.668, 0.8925, -GOAL - 0.008), (s * 0.668, 0.8925, GOAL + 0.008), 0.0026, "steel_light", 6, lv=0)


def miner(p, x, z, a, team):
    """One man on the rod at (x, z), height of the rod a; looks towards f (+1 = +x)."""
    f, light = 1 if team == "A" else -1, "enamel_" + team.lower()

    def ring(y, back, fore, half):
        u0, u1 = sorted((x - f * back, x + f * fore))
        return [(u0, a + y, z - half), (u1, a + y, z - half), (u1, a + y, z + half), (u0, a + y, z + half)]
    if p.lod == 2:
        p.loft([ring(-0.075, 0.009, 0.009, 0.013), ring(0.045, 0.011, 0.011, 0.013)], light, lv=2)
        return
    if p.lod == 1:
        p.loft([ring(-0.075, 0.009, 0.009, 0.015), ring(-0.025, 0.008, 0.008, 0.011), ring(0.024, 0.012, 0.012, 0.015)], light, lv=1)
        p.turn_((x, a, z), Y, [(0.009, 0.02), (0.0145, 0.040), (0.006, 0.054)], "enamel_white", (6, 6, 6), lv=1)
        return
    p.loft([ring(-0.075, 0.007, 0.007, 0.013), ring(-0.070, 0.0095, 0.0095, 0.015), ring(-0.054, 0.0085, 0.0085, 0.013)], "enamel_dark", lv=0)
    p.loft([ring(-0.058, 0.0065, 0.0065, 0.010), ring(-0.022, 0.0075, 0.0075, 0.0105), ring(-0.012, 0.0115, 0.0115, 0.014), ring(0.018, 0.0125, 0.0125, 0.015),
            ring(0.027, 0.007, 0.007, 0.009)], light, lv=0)
    p.slab(sorted((x - f * 0.020, x - f * 0.010)), (a - 0.006, a + 0.020), (z - 0.009, z + 0.009), "enamel_dark", 0.0, lv=0)
    p.turn_((x, a, z), Y, [(0.0105, 0.022), (0.0105, 0.040)], "enamel_face", (6, 6, 6), lv=0)
    p.turn_((x, a, z), Y, [(0.015, 0.0370), (0.015, 0.0398), (0.0112, 0.0435), (0.0055, 0.0535)], "enamel_white", (8, 6, 6), lv=0)


def rods(r, b):
    for n, (x, men, way) in RODS.items():
        light, dark, s = SIDES[n[0]]
        p = F.pen(r.part("Stange_" + n, (x, AXIS, 0), b))
        grip, far = 0.43 + way, 0.43 + way                      # both ends stay outside the walls over the whole travel
        c = (x, AXIS, 0)
        p.turn_(c, (0, 0, s), [(0.0075, -far), (0.0075, 0.03 - far), (0.0075, grip - 0.015), (0.0075, grip + 0.01)] if r.lod < 2 else
                [(0.0075, -far), (0.0075, grip + 0.01)], "steel_light", (8, 5, 3), lv=2)
        p.turn_(c, (0, 0, s), [(0.0085, -far - 0.008), (0.011, -far - 0.004), (0.011, -far + 0.012)], "hose", (6, 6, 6), lv=0)
        if r.lod < 2:
            p.turn_(c, (0, 0, s), [(0.011, grip), (0.0145, grip + 0.006), (0.0165, grip + 0.03), (0.0155, grip + 0.07), (0.017, grip + 0.094), (0.013, grip + 0.102)]
                    if r.lod == 0 else [(0.013, grip), (0.0165, grip + 0.03), (0.0155, grip + 0.102)], light, (8, 6, 6), lv=1)
            p.turn_(c, (0, 0, s), [(0.010, grip + 0.098), (0.010, grip + 0.108)], "steel_light", (8, 6, 6), lv=0)
        else:
            p.turn_(c, (0, 0, s), [(0.0175, grip), (0.0175, grip + 0.102)], light, (4, 4, 4), lv=2)
        if len(men) < 3:                                        # rubber stops: they meet the bushing at the end of the travel
            for e in (-1, 1):
                z = e * (HZ - 0.006 - way)
                p.turn_((x, AXIS, z), (0, 0, -e), [(0.0135, 0.0015), (0.0135, 0.0135)], "hose", (10, 6, 6), lv=0)
        for z in men:
            miner(p, x, z, AXIS, n[0])
    p = F.pen(r.part("Ball", (0, TOP + 0.02, 0), b))
    p.ball((0, TOP + 0.02, 0), 0.0199, "enamel_white", (12, 8, 6), (8, 5, 3))


def counter(r, b):
    """Bead counter on a small post at the +x end; both players see it from the side."""
    g = F.pen(r.part("Zaehler", (0.85, 0.70, 0), b))
    x0, x1, y0, y1 = 0.765, 0.935, 0.930, 1.045
    g.slab((0.72, 0.87), (0.765, 0.795), (-0.02, 0.02), "steel_mid", 0.004, lv=1)
    g.slab((0.838, 0.862), (0.752, y0 + 0.006), (-0.012, 0.012), "graphite", 0.0, lv=2)
    f = F.front(g.p)
    f.frame((x0, x1), (y0, y1), (-0.013, 0.013), 0.012, "graphite", cut=0.012, lv=2)
    for q, y in (("A", 1.008), ("B", 0.967)):
        light, dark, s = SIDES[q]
        g.tube((x0 + 0.006, y, 0), (x1 - 0.006, y, 0), 0.0028, "chrome", 6, lv=0)
        n = 6
        for i in range(n):
            x = x0 + 0.0135 + 0.0165 * i + (0.044 if i > 2 else 0.0)
            g.turn_((x, y, 0), X, [(0.0105, 0), (0.0145, 0.0075), (0.0105, 0.015)], light, (8, 6, 6), lv=0)
        if r.lod:
            g.slab((x0 + 0.006, x1 - 0.006), (y - 0.012, y + 0.012), (-0.008, 0.008), light, 0.0, lv=1)
    for s in (-1, 1):
        for x in (x0 + 0.006, x1 - 0.006):
            F.front(g.p, 0, s).screw((x, (y0 + y1) / 2, 0.013), Z, 0.0055, "steel_light")


def build(r):
    b = r.part("Rumpf")
    cabinet(r, b)
    marks(r, b)
    walls(r, b)
    counter(r, b)
    rods(r, b)
    r.anchor("Feld", (0, TOP, 0), b)
    r.anchor("Seite_A", (0, 0, 0.80), b, yaw=180.0)
    r.anchor("Seite_B", (0, 0, -0.80), b)
    r.anchor("Anzeige", (0.85, 1.15, 0), b)
    r.collider("Tisch", (0, 0.645, 0), (1.5, 0.31, 0.8))
    for s in (-1, 1):
        t = "A" if s > 0 else "B"
        r.collider(f"Bande_{t}", (0, 0.86, s * 0.37), (1.5, 0.12, 0.06))
        r.collider(f"Stirn_{'B' if s > 0 else 'A'}", (s * 0.675, 0.856, 0), (0.15, 0.112, 0.68))
    for i, (x, z) in enumerate(((0.64, 0.3), (-0.64, 0.3), (-0.64, -0.3), (0.64, -0.3))):
        r.collider(f"Bein{i}", (x, 0.25, z), (0.13, 0.5, 0.13))


# The game slides and turns the rods itself (no signal, no row for manifest_to_cs.py); the audit takes every rod through its whole travel and
# a full turn, the ball along the pitch into both goals.
AUDIT_MOVES = tuple(m for n, (x, men, way) in RODS.items() for m in (("Stange_" + n, "slide", Z, -way, way), ("Stange_" + n, "spin", Z, 0, 360))) + (
    ("Ball", "slide", Z, -(HZ - 0.021), HZ - 0.021), ("Ball", "spin", X, 0, 360))
AUDIT_ALLOW = ()


def _pose(name, share, turn):
    return dict(name=name, slides={"Stange_" + n: (0, 0, RODS[n][2] * share * k) for n, k in zip(RODS, (1, -1, 1, -1, 1, -1, 1, -1))},
                turns={"Stange_" + n: (Z, turn * k) for n, k in zip(RODS, (1, 1, -1, 1, -1, 1, -1, -1))})


AUDIT_GROUPS = (
    {"name": "Spiel", "parts": STICKS, "poses": (_pose("alle links", 1, 35), _pose("alle rechts", -1, -35), _pose("Schuss", 0.5, 60), _pose("Ausholen", -0.5, -60))},
)
