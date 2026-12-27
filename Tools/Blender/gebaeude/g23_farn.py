"""g23 Farn (Building_PlantPot): round riveted tub, 0.6 m across, with a lush fern up to about 1.1 m.

Unity space, metres, origin = middle of the base at the foot. The leaves are a part of their own (Laub); only the tub has a collider, one
brushes through the fronds.
"""
import math
import random

import g20_formen as M
from g20_formen import X, Y, Z, Vector

NAME = "Building_PlantPot"
DESCRIPTION = "Kuebel, 0,6 m Durchmesser und 0,45 m hoch, genietet, mit orangem Ring und Fuesschen, darin ein ueppiger Farn bis 1,1 m."
FURNITURE = True
SIZE = 1.2
FOOTPRINT = (2.0, 2.0)
HEIGHT = 1.1
LEVELS = 1
PARTS = ("Koerper", "Laub")
UNCOVERED_OK = ("Laub",)
BUDGET = (8000, 2800, 640)
AO_REACH = 0.22
SHADE = M.lift_buried
AUDIT_ALLOW = (
    ("graze", "Laub", "Laub", None, 0, "Wedel wachsen aus einem Herz und legen sich uebereinander, gleiche Blattfarben"),
    ("zfight", "Laub", "Laub", None, 0, "einzelne Fiederblaetter zweier Wedel kreuzen sich zufaellig flach, gleiche Blattfarben"),
    ("near", "Laub", "Laub", None, 0, "einzelne Fiederblaetter zweier Wedel kreuzen sich zufaellig flach, gleiche Blattfarben"),
)
VIEWS = (
    ("vorne", (1.1, 1.35, 2.0), (0, 0.55, 0), 34, None),
    ("oben", (0.5, 2.1, 1.2), (0, 0.6, 0), 34, None),
    ("figur", (1.8, 1.6, 3.2), (0.3, 0.8, 0), 34, (0.95, 0, 0.0, 0)),
)
SOIL = 0.40


def tub(p, lod):
    if lod == 2:
        p.lathe((0, 0, 0), Y, [(0, 0.0), (0.235, 0.0), (0.30, 0.45), (0.265, 0.45), (0.255, 0.38), (0, 0.38)], "mint", 26, lv=2)
        return
    wall = [(0, 0.035), (0.222, 0.035), (0.236, 0.05), (0.282, 0.385), (0.264, 0.385), (0.260, 0.36), (0, 0.36)]
    p.lathe((0, 0, 0), Y, wall, "mint", 28, lv=1)
    rim = [(0.238, 0.372), (0.290, 0.372), (0.300, 0.382), (0.300, 0.440), (0.290, 0.450), (0.252, 0.450), (0.238, 0.436)]
    p.shell((0, 0, 0), Y, rim if lod == 0 else [(0.240, 0.372), (0.30, 0.372), (0.30, 0.450), (0.240, 0.450)], "frame", 28, lv=1)
    p.shell((0, 0, 0), Y, [(0.236, 0.098), (0.2535, 0.098), (0.2605, 0.150), (0.243, 0.150)], "safety", 28, lv=1)
    for i in range(12):
        a = math.radians(30 * i)
        n = (math.cos(a), 0, math.sin(a))
        p.rivet((n[0] * 0.300, 0.411, n[2] * 0.300), n, 0.011)
    for i in range(3 if lod == 0 else 0):                                                   # upright ribs, one every 120 degrees
        a = 120 * i + 30
        f = p.sub(M.trs((0, 0, 0), (0, -a, 0)))
        f.plate([(0.232, 0.045), (0.2475, 0.045), (0.2925, 0.376), (0.272, 0.376)], -0.022, 0.022, "frame", 0.004)
    for i in range(4):
        a = math.radians(90 * i + 45)
        p.lathe((0.175 * math.cos(a), 0, 0.175 * math.sin(a)), Y, [(0, 0), (0.036, 0), (0.044, 0.012), (0.044, 0.045), (0, 0.045)], "graphite_dark", 10, lv=1)
    front = M.front(p.p, 0.0).sub(M.trs((0, 0.27, 0.271), (-7.8, 0, 0)))                     # name plate with a leaf on it
    front.plate(M.cut_rect(-0.060, 0.060, -0.044, 0.044, 0.014), -0.022, 0.008, "steel_light", 0.002)
    front.plate([(-0.040, -0.020), (-0.010, -0.026), (0.026, -0.008), (0.042, 0.022), (0.008, 0.026), (-0.026, 0.008)], 0.004, 0.0125, "green")


def frond(yaw, length, p0, p1, width, pairs, tone, tip, lod, base, rnd):
    """One fern leaf: midrib and leaflets; returns [(geometry, colour), ...]."""
    steps = (7, 4, 3)[lod]
    curve = M.arc(base, yaw, length, p0, p1, steps, 1.15)
    side = Vector((-math.sin(math.radians(yaw)), 0, math.cos(math.radians(yaw))))
    if lod == 2:
        return [(M.blade(curve, [0.03, width * 1.25, width * 0.95], (0, 1, 0), 0.004, 0.16), tone)]
    thick = [0.0075 * (1 - 0.72 * i / steps) for i in range(steps + 1)]
    ribs = []
    for i, q in enumerate(curve):
        t = (curve[min(i + 1, steps)] - curve[max(i - 1, 0)]).normalized()
        up = side.cross(t).normalized()
        if up.y < 0 and i < 2:
            up = -up
        ribs.append([q - side * thick[i], q + up * thick[i] * 1.2, q + side * thick[i]])
    verts, faces = M.K.geo_loft(ribs)
    out = [((verts, faces), "green_dark")]
    near, far = [], []
    leaflet = M.chip if lod == 0 else M.flake
    s0 = 0.17
    for i in range(pairs):
        s = s0 + (0.985 - s0) * (i + 0.5) / pairs
        q, t = M.along(curve, s)
        up = side.cross(t).normalized()
        if up.dot(Vector((0, 1, 0))) < 0 and s < 0.3:
            up = -up
        shape = math.sin(math.pi * min(1.0, (s - s0 + 0.10) / 0.72) ** 0.8) if s < 0.42 else (1 - (s - 0.42) / 0.60) ** 0.55
        span = max(0.018, width * 0.5 * shape)
        gap = length * (0.985 - s0) / pairs
        for k in (-1, 1):
            way = side * k * 0.90 + t * 0.42 - up * (0.10 + rnd.uniform(0, 0.12))
            (far if s > 0.62 else near).append(leaflet(q + up * 0.001, way, up, span, min(gap * (0.97 if lod == 0 else 1.05), span * 0.62), 0.14))
    if near:
        out.append((M.merge(near), tone))
    far.append(leaflet(curve[-1] - (curve[-1] - curve[-2]).normalized() * 0.006, curve[-1] - curve[-2], side.cross(curve[-1] - curve[-2]), 0.032, 0.016, 0.16))
    out.append((M.merge(far), tip))
    return out


def fern(p, lod, base, scale, seed):
    rnd = random.Random(seed)
    rows = []
    #        count, length, first pitch, last pitch, width, pairs
    for count, length, a, b, width, pairs, spin in ((9, 0.74, 66, -50, 0.300, 11, 0), (9, 0.80, 82, -26, 0.290, 11, 20), (7, 0.76, 90, 22, 0.235, 10, 50), (6, 0.52, 44, -58, 0.270, 8, 32)):
        for i in range(count):
            rows.append((spin + 360 / count * i + rnd.uniform(-11, 11), length * rnd.uniform(0.88, 1.08), a + rnd.uniform(-5, 4), b + rnd.uniform(-10, 10), width * rnd.uniform(0.9, 1.1), pairs,
                         ("green", "green_dark", "green", "green", "green_light", "green", "green_dark")[(i * 3 + count) % 7]))
    for i, (yaw, length, a, b, width, pairs, tone) in enumerate(rows):
        if lod and i % (3 if lod == 1 else 2) == (2 if lod == 1 else 1):
            continue
        turn = math.radians(yaw)
        foot = Vector(base) + Vector((math.cos(turn), 0, math.sin(turn))) * 0.030
        tip = {"green_dark": "green", "green": "green_light", "green_light": "green_light"}[tone]
        for geo, color in frond(yaw, length * scale, a, b, width * scale * (1.0, 1.12, 1.25)[lod], (pairs, 6, 0)[lod], tone, tip, lod, foot, rnd):
            p.put(geo, p.m, color, lv=2)
    if lod == 0:                                                                            # young leaves still rolled up
        for i in range(4):
            t = math.radians(90 * i + 30)
            c, s = math.cos(t), math.sin(t)
            q = Vector(base) + Vector((c * 0.05, 0, s * 0.05))
            path = [q, q + Vector((c * 0.02, 0.09, s * 0.02)), q + Vector((c * 0.045, 0.165, s * 0.045))]
            hub = path[-1] + Vector((c * 0.024, 0.004, s * 0.024))
            path += [hub + Vector((c * math.cos(w) * d, math.sin(w) * d, s * math.cos(w) * d)) for w, d in ((2.2, 0.024), (1.0, 0.022), (-0.2, 0.019), (-1.5, 0.015), (-2.8, 0.011))]
            p.rod(path, 0.0075, "green_lime", 0, 5)


def build(r):
    body = r.part("Koerper")
    p, lod = M.pen(body), r.lod
    tub(p, lod)
    n = {0: 20, 1: 10, 2: 0}[lod]
    if n:
        M.plan(body, SOIL).soil((0, 0, 0), [(0.254 * math.cos(2 * math.pi * i / n), 0.254 * math.sin(2 * math.pi * i / n)) for i in range(n)], 0.028, 5)
    leaf = r.part("Laub", pivot=(0, SOIL, 0), parent=body)
    q = M.pen(leaf)
    if lod < 2:                                                                             # root stock
        q.lathe((0, SOIL + 0.008, 0), Y, [(0, 0), (0.075, 0), (0.062, 0.045), (0.030, 0.064), (0, 0.068)], "bark_dark", 9, lv=1)
    fern(q, lod, (0, SOIL + (0.035 if lod < 2 else -0.03), 0), 1.0, 11)
    r.collider("Kuebel", (0, 0.225, 0), (0.54, 0.45, 0.54))
