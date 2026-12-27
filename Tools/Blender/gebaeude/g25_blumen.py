"""g25 Leuchtblumen (Building_FlowerBed): planter box, 1.6 x 0.5 x 0.45 m, with glowing cyan and violet flowers up to about 0.9 m.

Unity space, metres, +z = front, origin = middle of the base at the foot. The blossoms are drawn in the light slot. Leaves, stems and
blossoms are a part of their own (Laub), only the box has a collider.
"""
import math
import random

import g20_formen as M
from g20_formen import X, Y, Z, Vector

NAME = "Building_FlowerBed"
DESCRIPTION = "Pflanzkasten 1,6 x 0,5 x 0,45 m aus Holz mit Stahlecken, darin Leuchtblumen mit cyan und violett leuchtenden Blueten bis 0,9 m."
FURNITURE = True
SIZE = 1.6
FOOTPRINT = (2.0, 2.0)
HEIGHT = 0.9
LEVELS = 1
PARTS = ("Koerper", "Laub")
UNCOVERED_OK = ("Laub",)
BUDGET = (8000, 2800, 640)
AO_REACH = 0.2
SHADE = M.lift_buried
AUDIT_ALLOW = tuple((kind, "Laub", "Laub", None, 0, "Blaetter und Bluetenblaetter wachsen aus einem Punkt und legen sich uebereinander") for kind in ("graze", "zfight", "near"))
VIEWS = (
    ("vorne", (1.2, 1.35, 2.3), (0, 0.45, 0), 34, None),
    ("oben", (0.35, 1.7, 1.1), (0, 0.55, 0), 36, None),
    ("figur", (2.0, 1.5, 3.4), (0.2, 0.7, 0), 34, (1.15, 0, 0.0, 0)),
)
HX, HZ, SOIL, LID = 0.80, 0.25, 0.385, 0.45
#          x, z, height of the blossom, size, colour, bend (x, z)
FLOWERS = ((-0.64, 0.02, 0.76, 0.100, "c", (-0.05, 0.05)), (-0.45, -0.09, 0.87, 0.115, "v", (-0.02, -0.03)), (-0.30, 0.09, 0.67, 0.088, "c", (0.02, 0.07)),
           (-0.10, -0.05, 0.84, 0.115, "c", (-0.03, 0.02)), (0.09, 0.09, 0.70, 0.095, "v", (0.02, 0.06)), (0.27, -0.09, 0.86, 0.110, "v", (0.03, -0.02)),
           (0.44, 0.07, 0.73, 0.100, "c", (0.03, 0.06)), (0.64, -0.03, 0.81, 0.108, "v", (0.05, 0.02)))


def box(p, lod):
    if lod == 2:
        p.span((-HX, HX), (0.0, SOIL), (-HZ, HZ), "wood", lv=2)
        p.span((-HX + 0.02, HX - 0.02), (0.37, SOIL + 0.012), (-HZ + 0.02, HZ - 0.02), "soil", lv=2)
        M.plan(p.p).frame((-HX - 0.006, HX + 0.006), (-HZ - 0.006, HZ + 0.006), (0.36, LID), 0.05, "wood_light", lv=2)
        return
    p.span((-0.762, 0.762), (0.05, 0.372), (-0.212, 0.212), "graphite_dark", lv=1)
    for k, half, ends in ((0, HZ, 0.735), (1, HX, 0.190), (2, HZ, 0.735), (3, HX, 0.190)):
        f = p.sub(M.trs((0, 0, 0), (0, 90 * k, 0))).sub(M.bone_frame((0, 0, half), X, Y, Z))
        for i, tone in enumerate(("wood", "wood_light", "wood")):
            a = 0.056 + 0.112 * i
            f.span((-ends, ends), (a, a + 0.105), (-0.042, -0.010), tone, 0.006, lv=1)
            for u in (-ends + 0.045, ends - 0.045):
                f.rivet((u, a + 0.0525, -0.010), Z, 0.0085, "steel_mid")
        if k % 2 == 0:                                                                      # steel band over the middle
            for u in (-0.27, 0.27):
                f.span((u - 0.024, u + 0.024), (0.036, 0.388), (-0.030, -0.001), "frame", 0.004, lv=1)
                for v in (0.10, 0.215, 0.33):
                    f.rivet((u, v, -0.001), Z, 0.010)
    for sx in (-1, 1):
        for sz in (-1, 1):                                                                  # steel corners on orange feet
            a, b, c, d = HX - 0.075, HX, HZ - 0.075, HZ
            q = [(a, d - 0.05), (a, d), (b - 0.014, d), (b, d - 0.014), (b, c), (b - 0.05, c)]
            M.plan(p.p).plate([(sx * u, sz * v) for u, v in q], 0.028, 0.395, "frame", 0.004, lv=1)
            p.span((sx * (HX - 0.045) - 0.043, sx * (HX - 0.045) + 0.043), (0.0, 0.042), (sz * (HZ - 0.045) - 0.043, sz * (HZ - 0.045) + 0.043), "safety", 0.007, lv=1)
            for v in (0.10, 0.32):
                p.rivet((sx * (HX - 0.042), v, sz * HZ), (0, 0, sz), 0.010)
    M.plan(p.p).frame((-HX - 0.010, HX + 0.010), (-HZ - 0.010, HZ + 0.010), (0.382, LID), 0.056, "wood_light", 0.03, 0.009, lv=1)
    f = M.front(p.p, HZ - 0.010)
    f.plate(M.cut_rect(-0.105, 0.105, 0.170, 0.262, 0.018), -0.006, 0.012, "mint", 0.003)
    for k in range(5):                                                                      # little flower on the plate
        a = math.radians(72 * k + 90)
        f.plate([(0.021 * math.cos(a) + 0.0125 * math.cos(w), 0.216 + 0.021 * math.sin(a) + 0.0125 * math.sin(w)) for w in (math.radians(60 * j) for j in range(6))], 0.008, 0.0165 + 0.0012 * (k % 2), "glow_cyan")
    f.plate([(0.011 * math.cos(math.radians(60 * j)), 0.216 + 0.011 * math.sin(math.radians(60 * j))) for j in range(6)], 0.010, 0.021, "safety")


def petal(base, way, up, length, width, cup):
    """Closed pointed petal that curves upwards."""
    way, up = Vector(way).normalized(), Vector(up)
    pts = [Vector(base), Vector(base) + way * length * 0.38 + up * cup * 0.10 * length, Vector(base) + way * length * 0.74 + up * cup * 0.42 * length, Vector(base) + way * length + up * cup * 1.0 * length]
    return M.blade(pts, [width * 0.34, width, width * 0.72], up, 0.0025, -0.12)


def flower(p, lod, x, z, top, size, kind, bend, rnd):
    main, light = {"c": ("glow_cyan", "glow_turquoise"), "v": ("glow_purple", "glow_magenta")}[kind]
    foot = Vector((x, SOIL - 0.01, z))
    head = Vector((x + bend[0], top - size * 0.42, z + bend[1]))
    mid = foot.lerp(head, 0.55) - Vector((bend[0], 0, bend[1])) * 0.35
    path = M.K.catmull([foot, mid, head], 4 if lod == 0 else 1)
    if lod < 2:
        p.rod(path, 0.0085, "green_dark", 0, 6, lv=1)
    else:
        p.put(M.blade([foot, head, head + Vector((0, 0.004, 0))], [0.026, 0.020], (0.3, 0, 1), 0.006, 0.4), p.m, "green_dark", lv=2)
    axis = (head - Vector(path[-2])).normalized() if lod < 2 else Vector((0, 1, 0))
    axis = (axis + Vector((bend[0] * 2.0, 0.25, bend[1] * 2.0 + 0.12))).normalized()           # the face turns a little to the front
    m = M.axis_frame(head, axis)
    u = m.to_3x3()
    ring = lambda deg: u @ Vector((math.cos(math.radians(deg)), math.sin(math.radians(deg)), 0))  # noqa: E731
    if lod == 2:
        p.lathe(tuple(head), tuple(axis), [(0, 0), (size * 0.98, size * 0.55), (0, size * 0.30)], main, 6, lv=2)
        return
    count = (6, 5)[lod]
    outer = [petal(head + ring(360 / count * i) * 0.008, ring(360 / count * i) + axis * 0.18, axis, size, size * 0.72, 0.42) for i in range(count)]
    p.put(M.merge(outer), p.m, main, lv=1)
    if lod == 0:
        inner = [petal(head + axis * 0.010 + ring(60 * i + 30) * 0.007, ring(60 * i + 30) + axis * 0.75, axis, size * 0.62, size * 0.42, 0.40) for i in range(6)]
        p.put(M.merge(inner), p.m, light)
        sepals = [M.chip(head - axis * 0.004 + ring(72 * i) * 0.004, ring(72 * i) + axis * 0.05, -axis, size * 0.50, size * 0.24, 0.25) for i in range(5)]
        p.put(M.merge(sepals), p.m, "green")
        for i in range(3):                                                                  # stamens
            d = ring(120 * i + 10) * 0.35 + axis
            a = head + axis * 0.008
            p.rod([tuple(a), tuple(a + d.normalized() * size * 0.50)], 0.0022, "green_lime", 0, 4)
            p.lathe(tuple(a + d.normalized() * size * 0.47), tuple(d), [(0, 0), (0.0062, 0.006), (0, 0.013)], "glow_amber", 5)
    p.lathe(tuple(head - axis * 0.016), tuple(axis), [(0, 0), (0.014, 0.006), (0.018, 0.022), (0, 0.034)], "green_lime", 8, lv=1)


def leaves(p, lod, x, z, seed):
    """Tuft of broad leaves round the foot of a stem."""
    rnd = random.Random(seed)
    count = {0: 6, 1: 4, 2: 2}[lod]
    for i in range(count):
        yaw = 360 / count * i + rnd.uniform(-25, 25) + seed * 40
        length = rnd.uniform(0.20, 0.29)
        curve = M.arc((x, SOIL - 0.012, z), yaw, length, rnd.uniform(62, 80), rnd.uniform(-35, 5), {0: 5, 1: 3, 2: 2}[lod])
        for q in curve:                                                                     # nothing grows out of the cell
            q.x, q.z = max(-0.93, min(0.93, q.x)), max(-0.40, min(0.40, q.z))
        w = rnd.uniform(0.066, 0.088)
        p.put(M.blade(curve, {0: [w * 0.35, w * 0.9, w, w * 0.86, w * 0.5], 1: [w * 0.4, w * 1.05, w * 0.7], 2: [w * 0.7, w]}[lod], (0, 1, 0), 0.004, 0.16), p.m,
              ("green", "green_dark", "green", "green_light")[(i + seed) % 4], lv=2)


def build(r):
    body = r.part("Koerper")
    p, lod = M.pen(body), r.lod
    box(p, lod)
    if lod < 2:
        M.plan(body, SOIL).soil((0, 0, 0), M.cut_rect(-0.754, 0.754, -0.204, 0.204, 0.02), 0.026, 9, 14)
    leaf = r.part("Laub", pivot=(0, SOIL, 0), parent=body)
    q = M.pen(leaf)
    rnd = random.Random(4)
    for i, (x, z, top, size, kind, bend) in enumerate(FLOWERS):
        flower(q, lod, x, z, top, size, kind, bend, rnd)
        leaves(q, lod, x, z, i)
    if lod == 0:                                                                            # buds and small glow mushrooms between them
        for i, (x, z) in enumerate(((-0.55, 0.13), (-0.20, 0.15), (0.17, -0.14), (0.34, 0.15), (0.56, 0.14), (-0.70, -0.13))):
            h = 0.055 + 0.02 * (i % 3)
            q.tube((x, SOIL - 0.01, z), (x, SOIL + 0.02 + h, z), 0.009, "cloth_cream", 6, r1=0.007, chamfer=0)
            q.lathe((x, SOIL + 0.012 + h, z), Y, [(0, 0.004), (0.026, 0), (0.030, 0.006), (0.022, 0.022), (0, 0.030)], "glow_turquoise" if i % 2 else "glow_violet", 8)
    r.collider("Kasten", (0, 0.225, 0), (1.62, 0.45, 0.52))
