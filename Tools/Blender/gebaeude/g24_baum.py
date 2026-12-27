"""g24 Baeumchen (Building_PlantTree): square steel planter, 0.8 m, with a small tree up to about 2.6 m.

Unity space, metres, origin = middle of the base at the foot. Faceted leaf clumps on a bent trunk; the crown stays inside the cell. Leaves
and trunk are a part of their own (Laub), only the planter has a collider.
"""
import math
import random

import g20_formen as M
from g20_formen import X, Y, Z, Vector

NAME = "Building_PlantTree"
DESCRIPTION = "Pflanzkasten 0,8 x 0,8 m, 0,5 m hoch, aus genietetem Stahl mit Holzfuellung, darin ein Baeumchen mit gebogenem Stamm und facettierter Krone bis 2,6 m."
FURNITURE = True
SIZE = 2.6
FOOTPRINT = (2.0, 2.0)
HEIGHT = 2.6
LEVELS = 1
PARTS = ("Koerper", "Laub")
UNCOVERED_OK = ("Laub",)
BUDGET = (8000, 2800, 640)
AO_REACH = 0.35
SHADE = M.lift_buried
AUDIT_ALLOW = tuple((kind, "Laub", "Laub", None, 0, "Blaetter und Laubballen wachsen ineinander, gleiche Blattfarben") for kind in ("graze", "zfight", "near"))
VIEWS = (
    ("vorne", (2.0, 2.0, 4.2), (0, 1.3, 0), 36, None),
    ("krone", (1.3, 2.6, 2.3), (0, 1.95, 0), 36, None),
    ("kasten", (1.0, 1.1, 1.7), (0, 0.35, 0), 32, None),
    ("figur", (2.6, 1.7, 5.0), (0.3, 1.3, 0), 36, (1.15, 0, 0.0, 0)),
)
HALF, SOIL, LID = 0.40, 0.44, 0.50
#         centre, radii, tone (0 dark .. 2 light)
CLUMPS = (((0.02, 2.22, 0.00), (0.40, 0.32, 0.38), 2), ((0.40, 1.92, 0.16), (0.35, 0.27, 0.33), 1), ((-0.42, 1.97, 0.08), (0.35, 0.28, 0.33), 1),
          ((0.05, 1.86, 0.42), (0.35, 0.26, 0.32), 1), ((0.03, 1.93, -0.42), (0.36, 0.28, 0.32), 1), ((-0.27, 1.68, -0.22), (0.29, 0.21, 0.27), 0),
          ((0.30, 1.66, -0.21), (0.27, 0.20, 0.27), 0))
TRUNK = [(0.0, 0.435, 0.0), (0.03, 0.62, 0.02), (0.08, 0.90, 0.03), (0.04, 1.20, 0.0), (-0.03, 1.48, -0.01), (0.0, 1.78, 0.0), (0.02, 2.05, 0.0)]


def planter(p, lod):
    if lod == 2:
        p.span((-HALF, HALF), (0.0, SOIL), (-HALF, HALF), "wood", lv=2)
        p.span((-0.345, 0.345), (0.375, SOIL + 0.02), (-0.345, 0.345), "soil", lv=2)
        M.plan(p.p).frame((-HALF - 0.01, HALF + 0.01), (-HALF - 0.01, HALF + 0.01), (0.40, LID), 0.07, "frame", lv=2)
        return
    p.span((-0.352, 0.352), (0.05, 0.405), (-0.352, 0.352), "graphite_dark", lv=1)
    top = M.plan(p.p)
    top.frame((-HALF - 0.008, HALF + 0.008), (-HALF - 0.008, HALF + 0.008), (0.425, LID), 0.066, "frame", 0.05, 0.008, lv=1)
    top.frame((-HALF + 0.004, HALF - 0.004), (-HALF + 0.004, HALF - 0.004), (0.045, 0.105), 0.055, "frame", 0.05, 0.006, lv=1)
    for k in range(4):
        f = p.sub(M.trs((0, 0, 0), (0, 90 * k, 0))).sub(M.bone_frame((0, 0, 0.352), X, Y, Z))
        for i, tone in enumerate(("wood", "wood_light", "wood")):
            a = 0.112 + 0.105 * i
            f.span((-0.325, 0.325), (a, a + 0.098), (-0.010, 0.022), tone, 0.006, lv=1)
        for u in (-0.29, 0.29):
            f.rivet((u, 0.462, 0.056), Z, 0.013)
        f.rivet((0, 0.462, 0.056), Z, 0.013)
        for v in (0.162, 0.267, 0.372):
            for u in (-0.255, 0.255):
                f.rivet((u, v, 0.022), Z, 0.0085, "steel_mid")
    for sx in (-1, 1):                                                                      # corner posts and feet
        for sz in (-1, 1):
            x, z = sx * 0.352, sz * 0.352
            top.plate(M.cut_rect(x - 0.040, x + 0.040, z - 0.040, z + 0.040, 0.016), 0.03, 0.430, "steel_mid", 0.0, lv=1)
            p.lathe((x, 0, z), Y, [(0, 0), (0.046, 0), (0.054, 0.012), (0.054, 0.042), (0.044, 0.056), (0, 0.056)], "safety", 12, lv=1)
    f = M.front(p.p, 0.374)
    f.plate(M.cut_rect(-0.085, 0.085, 0.206, 0.328, 0.022), -0.008, 0.012, "mint", 0.003)
    f.plate([(0, 0.226), (0.030, 0.250), (0.034, 0.284), (0.0, 0.314), (-0.034, 0.284), (-0.030, 0.250)], 0.008, 0.0175, "green_lime")
    f.plate([(-0.004, 0.214), (0.004, 0.214), (0.004, 0.290), (-0.004, 0.290)], 0.010, 0.021, "wood_dark")


def tree(p, lod):
    rnd = random.Random(7)
    pts = TRUNK if lod == 2 else M.K.catmull(TRUNK, 3 if lod == 0 else 1)
    n = {0: 9, 1: 6, 2: 4}[lod]
    count = len(pts)
    rings = []
    for i, q in enumerate(pts):
        s = i / (count - 1)
        rad = 0.066 * (1 - 0.55 * s) + 0.045 * max(0.0, 1 - s * 7) ** 1.6
        t = (Vector(pts[min(i + 1, count - 1)]) - Vector(pts[max(i - 1, 0)])).normalized()
        m = M.axis_frame(q, t)
        rings.append([m @ Vector((rad * math.cos(2 * math.pi * (k + 0.37 * i) / n) * (1 + 0.10 * math.sin(3 * k + i)), rad * math.sin(2 * math.pi * (k + 0.37 * i) / n), 0)) for k in range(n)])
    p.put(M.K.geo_loft(rings), p.m, "bark", lv=2)
    if lod < 2:
        for a, b, c, w in (((0.045, 1.17, 0.0), (0.20, 1.45, 0.07), (0.40, 1.85, 0.16), 0.030), ((-0.02, 1.38, -0.005), (-0.18, 1.62, 0.04), (-0.42, 1.92, 0.08), 0.029),
                           ((0.0, 1.45, 0.0), (0.03, 1.62, 0.19), (0.05, 1.80, 0.40), 0.026), ((-0.02, 1.50, 0.0), (0.02, 1.68, -0.20), (0.03, 1.85, -0.40), 0.026)):
            path = M.K.catmull([a, b, c], 3 if lod == 0 else 1)
            rings = []
            for i, q in enumerate(path):
                t = Vector(path[min(i + 1, len(path) - 1)]) - Vector(path[max(i - 1, 0)])
                rad = w * (1 - 0.5 * i / (len(path) - 1))
                m = M.axis_frame(q, t)
                k = 6 if lod == 0 else 4
                rings.append([m @ Vector((rad * math.cos(2 * math.pi * j / k), rad * math.sin(2 * math.pi * j / k), 0)) for j in range(k)])
            p.put(M.K.geo_loft(rings), p.m, "bark", lv=1)
    tones = (("green_deep", "green_dark", "green"), ("green_dark", "green_dark", "green"), ("green_dark", "green", "green_light"))
    for i, (c, rad, tone) in enumerate(CLUMPS):
        inner, low, high = tones[tone]
        k = {0: 0.88, 1: 0.97, 2: 1.10}[lod]
        p.put(M.blob(c, [q * k for q in rad], 20 + i, 0.13 if lod == 0 else 0.10, lod == 0), p.m, inner if lod == 0 else low, lv=2)
        if lod == 2:
            continue
        leaves = {}
        number = (100, 26)[lod]
        for j in range(number):                                                             # leaves like shingles, tips down and outwards
            y = 1 - 1.78 * (j + 0.5) / number
            a = j * 2.39996 + i
            q = math.sqrt(1 - y * y)
            n_ = Vector((q * math.cos(a), y, q * math.sin(a)))
            at = Vector(c) + Vector(n_[d] * rad[d] * 0.70 for d in range(3))
            if any(sum(((at[d] - o[d]) / (s_[d] * 0.84)) ** 2 for d in range(3)) < 1 for m, (o, s_, _) in enumerate(CLUMPS) if m != i):
                continue                                                                    # inside a neighbour
            normal = Vector(n_[d] / rad[d] for d in range(3)).normalized()
            down = Vector((0, -1, 0)) - normal * -normal.y
            if down.length < 0.25:
                down = Vector((math.cos(a), 0, math.sin(a)))
            way = down.normalized() * 0.85 + normal * rnd.uniform(0.35, 0.70) + Vector((rnd.uniform(-0.3, 0.3), 0, rnd.uniform(-0.3, 0.3)))
            size = rnd.uniform(0.185, 0.23) * (1.0, 1.75)[lod]
            color = high if n_.y > 0.25 + rnd.uniform(-0.35, 0.35) else low
            if color == high and rnd.random() < (0.0, 0.35, 0.40)[tone]:
                color = ("green", "green_light", "green_lime")[tone]
            leaves.setdefault(color, []).append((M.chip if lod == 0 else M.flake)(at, way, normal, size, size * 0.62, 0.20))
        for color, geos in leaves.items():
            p.put(M.merge(geos), p.m, color, lv=1)
    if lod == 0:                                                                            # a few glowing fruits
        for x, y, z in ((0.34, 1.62, 0.30), (-0.50, 1.68, 0.24), (0.12, 1.57, 0.56), (0.55, 1.66, -0.06), (-0.22, 1.50, -0.30)):
            p.rod([(x * 0.96, y + 0.14, z * 0.96), (x, y + 0.03, z)], 0.004, "bark_dark", 0, 4)
            p.lathe((x, y - 0.036, z), Y, [(0, 0), (0.024, 0.010), (0.036, 0.034), (0.026, 0.060), (0, 0.070)], "glow_amber", 8)


def build(r):
    body = r.part("Koerper")
    p, lod = M.pen(body), r.lod
    planter(p, lod)
    if lod < 2:
        M.plan(body, SOIL).soil((0, 0, 0), M.cut_rect(-0.346, 0.346, -0.346, 0.346, 0.03), 0.035, 14, 8)
    leaf = r.part("Laub", pivot=(0, SOIL, 0), parent=body)
    tree(M.pen(leaf), lod)
    r.collider("Kuebel", (0, 0.25, 0), (0.80, 0.50, 0.80))
