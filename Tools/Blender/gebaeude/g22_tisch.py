"""g22 Tisch (Building_Table): workshop table to sit at, 1.4 x 0.9 m, top at 0.75 m, with a mug, a spanner and an unrolled map on it.

Unity space, metres, origin = middle of the base at the foot. Wooden planks in a riveted steel edge on four splayed legs.
"""
import math

import g20_formen as M
from g20_formen import X, Y, Z

NAME = "Building_Table"
DESCRIPTION = "Tisch 1,4 x 0,9 m, Platte bei 0,75 m: Holzplanken im genieteten Stahlrahmen, vier gespreizte Beine, darauf Becher, Schraubenschluessel und Karte."
FURNITURE = True
SIZE = 1.4
FOOTPRINT = (2.0, 2.0)
HEIGHT = 0.85                               # top of the mug
LEVELS = 1
PARTS = ("Koerper",)
BUDGET = (6000, 2100, 480)
AO_REACH = 0.22
SHADE = M.lift_buried
VIEWS = (
    ("vorne", (1.35, 1.65, 2.0), (0, 0.45, 0), 32, None),
    ("oben", (0.25, 1.9, 1.15), (0, 0.72, 0.05), 32, None),
    ("figur", (2.0, 1.6, 3.2), (0.2, 0.7, 0), 34, (1.05, 0, 0.0, 0)),
)
TOP = 0.75


def leg(p, sx, sz, lod):
    a, b = (sx * 0.655, 0.022, sz * 0.40), (sx * 0.545, 0.665, sz * 0.315)
    p.strut(a, b, 0.066, 0.066, "frame", up=(sx, 0, 0), lv=2)
    p.span((a[0] - 0.047, a[0] + 0.047), (0.0, 0.062), (a[2] - 0.047, a[2] + 0.047), "safety", 0.008, lv=1)


def spanner(p, u, v, turn, w):
    """Double ended spanner lying on the plane w."""
    f = p.sub(M.trs((u, v, 0), (0, 0, turn)))
    jaw = lambda s, k: [(s * x, k * y) for x, y in ((0.085, -0.011), (0.105, -0.028), (0.134, -0.030), (0.152, -0.016), (0.128, -0.011), (0.121, 0.0),  # noqa: E731
                                                  (0.128, 0.011), (0.152, 0.016), (0.134, 0.030), (0.105, 0.028), (0.085, 0.011))]
    f.plate(jaw(1, 1) + jaw(-1, -1), w - 0.004, w + 0.013, "chrome", 0.003)
    f.plate([(-0.062, -0.006), (0.062, -0.006), (0.062, 0.006), (-0.062, 0.006)], w + 0.006, w + 0.016, "safety")


def build(r):
    body = r.part("Koerper")
    p, lod = M.pen(body), r.lod
    for sx in (-1, 1):
        for sz in (-1, 1):
            leg(p, sx, sz, lod)
    if lod < 2:
        for sx in (-1, 1):                                                                 # trestle: cross bar with bolts, gussets
            p.span((sx * 0.623 - 0.021, sx * 0.623 + 0.021), (0.175, 0.225), (-0.385, 0.385), "steel_mid", 0.005, lv=1)
            for sz in (-1, 1):
                p.rivet((sx * 0.6585, 0.20, sz * 0.375), (sx, 0, 0), 0.013)
        p.tube((-0.62, 0.20, 0), (0.62, 0.20, 0), 0.020, "steel_mid", 10, lv=1)
        for sx in (-1, 1):
            p.tube((sx * 0.565, 0.20, 0), (sx * 0.606, 0.20, 0), 0.034, "safety", 12)
    plan = M.plan(body, 0.0)
    if lod < 2:
        # apron below the top
        plan.frame((-0.60, 0.60), (-0.365, 0.365), (0.63, 0.70), 0.045, "frame", 0.03, 0.0, lv=1)
        # steel edge with orange corners
        plan.frame((-0.70, 0.70), (-0.45, 0.45), (0.688, 0.742), 0.030, "steel_mid", 0.05, 0.006, lv=1)
        tones = ("wood", "wood_light", "wood_light", "wood", "wood_light")
        w = 0.852 / 5
        for i in range(5):
            v = -0.426 + w * (i + 0.5)
            cut = {0: "ab", 4: "cd"}.get(i, "")
            u = 0.676
            plan.plate(M.cut_rect(-u, u, v - w / 2 + 0.003, v + w / 2 - 0.003, 0.042 if cut else 0, cut or "a"), 0.692, TOP, tones[i], 0.005, lv=1)
        for sx in (-1, 1):
            for sz in (-1, 1):
                corner = [(sx * 0.706, sz * 0.33), (sx * 0.706, sz * 0.402), (sx * 0.652, sz * 0.456), (sx * 0.58, sz * 0.456)]
                plan.plate(corner, 0.681, 0.7475, "safety", 0.004)
            for v in (-0.22, 0.0, 0.22):
                p.rivet((sx * 0.70, 0.715, v), (sx, 0, 0), 0.011)
        for sz in (-1, 1):
            for u in (-0.42, -0.14, 0.14, 0.42):
                p.rivet((u, 0.715, sz * 0.45), (0, 0, sz), 0.011)
    else:
        p.span((-0.70, 0.70), (0.655, 0.742), (-0.45, 0.45), "steel_mid", lv=2)
        p.span((-0.67, 0.67), (0.70, TOP), (-0.42, 0.42), "wood", lv=2)

    # map: a sheet with two curled ends, one paper weight
    if lod < 2:
        m = plan.sub(M.trs((-0.27, 0.06, 0), (0, 0, 21)))
        sheet = [(u, v) for v, us in ((-0.165, (-0.235, -0.205, 0.205, 0.235)), (0.165, (0.235, 0.205, -0.205, -0.235))) for u in us]
        m.plate(sheet if lod == 0 else [sheet[0], sheet[3], sheet[4], sheet[7]], TOP - 0.004, TOP + 0.0035, "paper", lv=1)
        for s in (-1, 1):
            m.tube((s * 0.240, -0.166, TOP + 0.013), (s * 0.240, 0.166, TOP + 0.013), 0.0165, "paper", 10, chamfer=0)
        k = (TOP - 0.001, TOP + 0.0055)
        # contour rings, a dotted way and its cross
        for a, b, cu, cv in ((0.105, 0.078, -0.07, 0.03), (0.070, 0.050, -0.075, 0.035), (0.034, 0.024, -0.08, 0.04)):
            ell = lambda d: [(cu + (a - d) * math.cos(2 * math.pi * i / 14) * (1 + 0.10 * math.sin(i * 2.1)), cv + (b - d) * math.sin(2 * math.pi * i / 14)) for i in range(14)]  # noqa: E731,B023
            m.band(ell(0.0), ell(0.006), k[0], k[1], "ink")
        for i in range(5):
            m.box((0.03 + 0.030 * i, -0.095 + 0.028 * i + 0.012 * (i % 2), TOP + 0.002), (0.016, 0.006, 0.007), "ink_red", rot=(0, 0, 40))
        for t in (45, -45):
            m.box((0.185, 0.075, TOP + 0.002 + (0.0015 if t > 0 else 0)), (0.050, 0.010, 0.007), "ink_red", rot=(0, 0, t))
        m.lathe((-0.165, -0.115, TOP - 0.002), Z, [(0, 0), (0.030, 0), (0.030, 0.016), (0.018, 0.024), (0, 0.024)], "brass", 6)

    # enamel mug with an orange rim
    x, z = 0.33, 0.14
    mug = [(0.0, 0.0), (0.040, 0.0), (0.045, 0.007), (0.045, 0.094), (0.040, 0.094), (0.039, 0.068), (0.0, 0.068)]
    p.lathe((x, TOP + 0.001, z), Y, mug, "enamel", 18, lv=1)
    p.shell((x, TOP - 0.004, z), Y, [(0.0365, 0.088), (0.048, 0.088), (0.048, 0.1015), (0.0365, 0.1015)], "cloth_orange", 18)
    p.lathe((x, TOP - 0.004, z), Y, [(0, 0.062), (0.0415, 0.062), (0.0415, 0.084), (0, 0.084)], "coffee", 14)
    p.rod([(x + 0.040, TOP + 0.074, z), (x + 0.080, TOP + 0.074, z), (x + 0.080, TOP + 0.022, z), (x + 0.040, TOP + 0.022, z)], 0.0075, "enamel", 0.024, 6)
    p.lathe((x, TOP - 0.004, z), Y, [(0, 0.0), (0.062, 0.0), (0.066, 0.009), (0, 0.009)], "wood_dark", 16)
    spanner(plan, 0.33, -0.18, 24, TOP)
    for i, (u, v) in enumerate(((0.475, -0.02), (0.505, 0.035))):                          # two loose nuts
        p.shell((u, TOP - 0.004, v), Y, [(0.010, 0), (0.021, 0), (0.021, 0.019), (0.010, 0.019)], "steel_light", 6)

    r.collider("Platte", (0, 0.70, 0), (1.4, 0.10, 0.9))
    for i, sx in enumerate((-1, 1)):
        r.collider(f"Gestell{i}", (sx * 0.60, 0.325, 0), (0.16, 0.65, 0.84))
