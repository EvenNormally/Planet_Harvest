"""g21 Sessel (Building_Armchair): wide padded armchair in a riveted steel tub, 0.9 x 0.85 m, one looks to +z.

Unity space, metres, origin = middle of the base at the foot. Everything one touches is mint cloth with an orange welt, the arms carry a
wooden rest, the steel shell shows at the sides and at the back.
"""
import math

import g20_formen as M
from g20_formen import X, Y, Z

NAME = "Building_Armchair"
DESCRIPTION = "Sessel 0,9 x 0,85 m: gepolsterte Schale aus genietetem Stahl, Armlehnen mit Holzauflage, Nackenrolle. Anker Sitz1 (+z = Blickrichtung)."
FURNITURE = True
SIZE = 1.0
FOOTPRINT = (2.0, 2.0)
HEIGHT = 1.0
LEVELS = 1
PARTS = ("Koerper",)
ANCHORS = ("Sitz1",)
BUDGET = (6000, 2100, 480)
AO_REACH = 0.22
SHADE = M.lift_buried
VIEWS = (
    ("vorne", (1.25, 1.35, 2.0), (0, 0.45, 0), 32, None),
    ("hinten", (-1.35, 1.2, -1.9), (0, 0.45, 0), 32, None),
    ("figur", (1.9, 1.5, 3.0), (0.3, 0.75, 0), 34, (0.95, 0, 0.0, 0)),
)
SEAT, LEAN = 0.45, 12
BACK = [(-0.283, 0.0), (0.283, 0.0), (0.283, 0.39), (0.37, 0.445), (0.37, 0.685), (0.285, 0.775), (-0.285, 0.775), (-0.37, 0.685), (-0.37, 0.445), (-0.283, 0.39)]
ARM = 0.365                                 # middle of an arm


def build(r):
    body = r.part("Koerper")
    p, lod = M.pen(body), r.lod
    # skid frame and feet
    for s in (-1, 1):
        for z in (0.30, -0.29):
            p.tube((s * 0.33, 0.0, z), (s * 0.33, 0.10, z), 0.040, "safety", 12, r1=0.034, lv=1)
            p.ring((s * 0.33, 0.0, z), Y, 0.030, 0.050, 0.0, 0.018, "graphite_dark", 12)
    # tub: dark base, painted flanks with rounded shoulders
    if lod < 2:
        p.span((-0.40, 0.40), (0.085, 0.262), (-0.345, 0.372), "frame", 0.016, lv=1)
    else:
        p.span((-0.40, 0.40), (0.0, 0.262), (-0.345, 0.372), "frame", lv=2)
    front = M.front(body)
    if lod < 2:                                                                            # apron with ribs
        front.plate(M.cut_rect(-0.265, 0.265, 0.115, 0.238, 0.03), 0.364, 0.386, "mint", 0.006, lv=1)
        for u in (-0.225, 0.225):
            for v in (0.146, 0.207):
                front.rivet((u, v, 0.386), Z, 0.010)
        front.span((-0.12, 0.12), (0.168, 0.185), (0.380, 0.394), "safety", 0.003)
    shoulder = [(0.385, 0.10), (0.385, 0.475)] + [(0.285 + 0.10 * math.cos(math.radians(a)), 0.475 + 0.10 * math.sin(math.radians(a))) for a in (22, 45, 68, 90)]
    shoulder += [(-0.30, 0.575), (-0.36, 0.52), (-0.36, 0.10)]
    if lod == 1:
        shoulder = [(0.385, 0.10), (0.385, 0.475), (0.355, 0.545), (0.285, 0.575), (-0.30, 0.575), (-0.36, 0.52), (-0.36, 0.10)]
    elif lod == 2:
        shoulder = [(0.385, 0.10), (0.385, 0.575), (-0.36, 0.575), (-0.36, 0.10)]
    for s in (-1, 1):
        f = M.side(body, s * ARM, s)
        f.plate(shoulder, -0.072, 0.050, "cloth_deep", 0.016, 2, lv=2)
        f.plate([(0.355, 0.118), (0.355, 0.46), (0.30, 0.515), (-0.295, 0.515), (-0.332, 0.48), (-0.332, 0.118)], 0.044, 0.068, "frame", 0.006, lv=1)
        f.plate([(0.30, 0.175), (0.30, 0.42), (0.265, 0.455), (-0.24, 0.455), (-0.275, 0.42), (-0.275, 0.175)], 0.062, 0.078, "mint", 0.005, lv=1)
        for u, v in ((0.328, 0.150), (0.328, 0.44), (-0.305, 0.150), (-0.305, 0.455), (0.01, 0.146), (0.01, 0.485)):
            f.rivet((u, v, 0.068), Z, 0.011)
        f.plate([(-0.10, 0.24), (0.06, 0.24), (0.12, 0.30), (-0.04, 0.30)], 0.074, 0.084, "safety", 0.002)      # slanted accent
        # wooden arm rest
        t = M.plan(body, 0.565)
        oval = [(s * ARM + u, 0.03 + v) for u, v in M.K.rounded_rect(0.150, 0.52, 0.055, 3 if lod == 0 else 1)]
        t.plate(oval, 0.0, 0.040, "wood_light", 0.010, 2, lv=1)
        for v in (-0.16, 0.22):
            t.rivet((s * ARM, v, 0.040), Z, 0.010, "steel_mid")
        # round caps on the front of the arms
        x = s * (ARM - 0.011)
        p.lathe((x, 0.468, 0.379), Z, [(0, 0), (0.050, 0), (0.050, 0.014), (0.044, 0.020), (0, 0.020)], "frame", 18)
        p.lathe((x, 0.468, 0.392), Z, [(0, 0), (0.034, 0), (0.034, 0.012), (0.028, 0.017), (0, 0.017)], "safety", 16)
        p.rivet((x, 0.468, 0.409), Z, 0.012)
        p.span((x - 0.010, x + 0.010), (0.16, 0.375), (0.380, 0.390), "cloth_orange", 0.003)
    # seat cushion: its middle is SEAT
    c = M.plan(body, 0.255)
    c.cushion((0, 0.120, 0), (0.575, 0.56, SEAT - 0.255), "cloth", 0.06, 0.028, "cloth_orange", lv=2)
    for u in (-0.13, 0.13):
        for v in (0.0, 0.24):
            c.button((u, v, SEAT - 0.2625))
    # back: steel shell, two stacked cushions, neck roll
    q = M.lean(body, 0.225, -0.215, LEAN)
    if lod < 2:
        q.plate(BACK, -0.062, -0.012, "frame", 0.012, lv=1)
    else:
        q.plate(BACK, -0.060, 0.090, "cloth", lv=2)
    q.plate(M.cut_rect(-0.30, 0.30, 0.445, 0.715, 0.075, "cd"), -0.078, -0.055, "mint", 0.006, lv=1)
    for u, v in ((-0.335, 0.47), (0.335, 0.47), (-0.335, 0.62), (0.335, 0.62), (-0.17, 0.742), (0.17, 0.742), (-0.24, 0.30), (0.24, 0.30)):
        q.rivet((u, v, -0.062), (0, 0, -1), 0.011)
    for k in range(3):                                                                     # vents in the back plate
        q.box((0, 0.515 + 0.055 * k, -0.079), (0.26 - 0.05 * k, 0.018, 0.012), "graphite_dark")
    if lod < 2:
        q.cushion((0, 0.335, -0.020), (0.59, 0.40, 0.125), "cloth", 0.06, 0.030, "cloth_orange", lv=1)
        q.cushion((0, 0.645, -0.020), (0.67, 0.225, 0.112), "cloth", 0.07, 0.028, "cloth_orange", lv=1)
    for u in (-0.15, 0.15):
        q.button((u, 0.355, 0.0975))
    if lod == 0:                                                                           # neck roll on two straps
        n = 14
        q.lathe((-0.20, 0.70, 0.098), X, [(0, 0.0), (0.030, 0.0), (0.048, 0.014), (0.053, 0.05), (0.053, 0.35), (0.048, 0.386), (0.030, 0.40), (0, 0.40)], "cloth_orange", n)
        for u in (-0.12, 0.12):
            q.shell((u, 0.70, 0.098), X, [(0.040, -0.013), (0.058, -0.013), (0.058, 0.013), (0.040, 0.013)], "cloth_cream", n)
    elif lod == 1:
        q.tube((-0.20, 0.70, 0.098), (0.20, 0.70, 0.098), 0.052, "cloth_orange", 12, lv=1)

    r.anchor("Sitz1", (0, SEAT, 0.05), body)
    r.collider("Sitz", (0, 0.225, 0.0), (0.88, 0.45, 0.78))
    r.collider("Lehne", (0, 0.72, -0.35), (0.76, 0.54, 0.15))
    for i, s in enumerate((-1, 1)):
        r.collider(f"Arm{i}", (s * ARM, 0.527, 0.01), (0.15, 0.154, 0.74))
