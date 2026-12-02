"""Küstenplanet · Hafenstadt (harbour city) kit (01.12.2026).

Quay modules, mooring rings, the ring wall with three historic water levels, the two harbour towers with chamfered
walk-through gates, the old dry pier, a tipped-over ship hull, store houses, free stairs and small props.
Built with the shared kit in coast_common.py (stone palette, gate_frame, wave_lines, block_wall, stairs, colliders).

Conventions: Unity space (metres, +Y up, +Z = seaward side, +X right). Pivot = walkable standing surface at y = 0.
Every model stores its joints / anchor points in m.anchors (written to manifest_CoastHarbor.json).
Build:  blender --background --factory-startup --python build_coast.py -- CoastHarbor models_coast_harbor
"""
import math
import os
import random

import ph_lib
from ph_lib import Model, model, trs, geo_box, geo_prism, geo_torus, geo_lathe, geo_ico
from mathutils import Vector

import coast_common as cc
import ph_kit2 as kit
from coast_common import STONE, STONE_L, STONE_D, STONE_DEEP, BRONZE, BRONZE_D, PATINA

CAT = "CoastHarbor"
MOSS, SED, SED_D, WOOD = "moss", "sediment", "sediment_dark", "hull_wood"


# ====================================================================== geometry helpers (module local)

def done(m):
    """Builds the model. COL_ proxies are excluded from the preview render (they stay in FBX and .blend) unless the
    environment variable PH_SHOW_COL=1 is set for collider checks."""
    m.build()
    if os.environ.get("PH_SHOW_COL") != "1":
        for g in m.groups:
            if g.name.startswith("COL_") and g.obj is not None:
                g.obj.hide_render = True
    return m


def geo_tprism(poly, hd0, hd1, y0, y1):
    """Prism of a front polygon (x, y) whose depth tapers linearly with y: half depth hd0 at y0, hd1 at y1.
    Front face at +Z, back face at -Z (both lean inwards for hd1 < hd0)."""
    def hd(y):
        return hd0 + (hd1 - hd0) * (y - y0) / (y1 - y0)
    n = len(poly)
    verts = [(x, y, -hd(y)) for x, y in poly] + [(x, y, hd(y)) for x, y in poly]
    faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))]
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, n + j, n + i))
    return verts, faces


def geo_loft(rings):
    """Loft of chamfered rectangles: rings = [(half_x, half_z, y, chamfer), ...] bottom to top, closed caps."""
    verts, faces, idx = [], [], []
    for hx, hz, y, ch in rings:
        ch = min(ch, hx * 0.9, hz * 0.9)
        pts = [(-hx + ch, -hz), (hx - ch, -hz), (hx, -hz + ch), (hx, hz - ch),
               (hx - ch, hz), (-hx + ch, hz), (-hx, hz - ch), (-hx, -hz + ch)]
        ring = []
        for x, z in pts:
            verts.append((x, y, z))
            ring.append(len(verts) - 1)
        idx.append(ring)
    n = 8
    for a, b in zip(idx, idx[1:]):
        for k in range(n):
            faces.append((a[k], a[(k + 1) % n], b[(k + 1) % n], b[k]))
    faces.append(tuple(reversed(idx[0])))
    faces.append(tuple(idx[-1]))
    return verts, faces


def geo_hexa(p):
    """Closed hexahedron from 8 corner points: p[0..3] one quad, p[4..7] the opposite quad (same order)."""
    faces = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
    return [tuple(v) for v in p], faces


def moss(g, pos, size, seed=0, color=MOSS):
    """Flat moss clump (squashed jittered ico)."""
    g.ico(pos, size, color, jitter=0.25, seed=seed)


def moss_strip(g, x0, x1, y, z, seed=0, rot_face=None, thick=0.25, color=MOSS):
    """Row of moss clumps along x at height y on a face at z (face normal +Z)."""
    rnd = random.Random(seed)
    x = x0
    while x < x1:
        w = rnd.uniform(0.5, 1.2)
        moss(g, (min(x + w / 2, x1 - w / 2), y + rnd.uniform(-0.12, 0.12), z), (w, rnd.uniform(0.18, 0.4), thick), seed + int(x * 10), color)
        x += w * rnd.uniform(0.7, 1.4)


def mooring_ring(g_ring, g_plate, pos, d=0.8, rot=(0, 0, 0), plate=True, patina=True, seed=0):
    """Bronze mooring ring on a stone wall plate. pos = back of the plate (wall face), ring faces local +Z.
    The ring hangs from a staple at local y = +0.3 d; ring spans roughly y -0.55 d .. +0.3 d."""
    M = trs(pos, rot)
    pt = 0.16 * d / 0.8
    if plate:
        g_plate.add(geo_box(), M @ trs((0, -0.12 * d, pt / 2), (0, 0, 0), (d * 1.15, d * 1.35, pt)), STONE_D, 0.04)
    # staple: bronze block with a pin
    g_ring.add(geo_box(), M @ trs((0, 0.32 * d, pt + 0.07 * d), (0, 0, 0), (0.34 * d, 0.24 * d, 0.16 * d)), BRONZE_D, 0.02)
    g_ring.add(ph_lib.geo_cylinder(16), M @ trs((0, 0.32 * d, pt + 0.14 * d), (0, 0, 90), (0.1 * d, 0.46 * d, 0.1 * d)), BRONZE, 0.0)
    thick = 0.15 * d
    minor = thick / d / 2
    cy = 0.32 * d - d / 2 + thick / 2
    g_ring.add(geo_torus(28, 12, minor), M @ trs((0, cy, pt + 0.16 * d), (100, 0, 0), (d, d, d)), BRONZE, 0.0)
    if patina:
        rnd = random.Random(seed)
        for k in range(3):
            a = math.radians(rnd.uniform(200, 340))
            r = d / 2 - thick / 2
            g_ring.add(geo_ico(2, 0.2, seed + k), M @ trs((math.cos(a) * r, cy + math.sin(a) * r, pt + 0.16 * d), (0, 0, 0),
                                                       (thick * 1.25, thick * 1.1, thick * 1.25)), PATINA, 0.0)
        if plate:
            # patina streak running down the plate
            g_ring.add(geo_box(), M @ trs((0.05 * d, -0.42 * d, pt + 0.005), (0, 0, 0), (0.12 * d, 0.5 * d, 0.02)), PATINA, 0.0)
    return g_ring


def bollard(g, pos, h=0.85, r=0.3):
    """Bronze mooring bollard on a stone foot."""
    x, y, z = pos
    g.lathe([(0, 0), (r * 1.35, 0), (r * 1.35, 0.12), (0, 0.12)], (x, y, z), STONE_D, n=8)
    g.lathe([(0, 0.12), (r, 0.12), (r * 0.78, h * 0.55), (r * 0.82, h * 0.7), (r * 1.12, h * 0.84), (r * 1.12, h * 0.92),
             (r * 0.9, h), (0, h)], (x, y, z), BRONZE, n=8)
    g.torus((x, y + h * 0.62, z), r * 1.75, r * 0.18, BRONZE_D)
    g.ico((x + r * 0.7, y + h * 0.4, z + r * 0.5), (0.12, 0.2, 0.1), PATINA, seed=3)


def prism_collider(m, name, poly, pos, depth, rot=(0, 0, 0)):
    g = m.group("COL_" + name)
    g.add(geo_prism(poly), trs(pos, rot, (1, 1, depth)), "dark", 0)
    return g


def stair_ramp(m, name, start, rise, run, width, rot=(0, 0, 0), riser=0.25):
    """COL ramp aligned with the stair nosings (cc.ramp_collider lies one riser below the nosings at the front edges):
    the ramp line is shifted one tread towards the bottom, plus a flat box over the last tread."""
    n = max(1, int(round(rise / riser)))
    tread = run / n
    M = trs(start, rot)
    shifted = tuple(M @ Vector((0, 0, -tread)))
    cc.ramp_collider(m, name, shifted, rise, run, width, rot)
    g = m.group("COL_" + name + "Top")
    g.add(geo_box(), M @ trs((0, rise - 0.2, run - tread / 2), (0, 0, 0), (width, 0.4, tread)), "dark", 0)


def paving(g, x0, x1, z0, z1, nx, nz, y=0.0, t=0.22, seed=0, skip=()):
    """Paving of individually chiselled slabs on a core: tops 2-3.5 cm above y (the walking collider stays at y, the
    terrain under the quays lies exactly at y), real gaps between the slabs."""
    rnd = random.Random(seed)
    dx, dz = (x1 - x0) / nx, (z1 - z0) / nz
    for i in range(nx):
        for k in range(nz):
            if (i, k) in skip:
                continue
            col = STONE_L if rnd.random() < 0.65 else STONE
            cx, cz = x0 + (i + 0.5) * dx, z0 + (k + 0.5) * dz
            if rnd.random() < 0.45:
                # some cells are two smaller slabs
                for half in (-1, 1):
                    kit.stone(g, (cx + half * dx / 4, y + 0.035 - t / 2 - rnd.uniform(0, 0.015), cz), (dx / 2 - 0.07, t, dz - 0.07), col,
                              rot=(0, rnd.uniform(-1.2, 1.2), 0), chip=0.05, seed=seed * 977 + i * 31 + k * 7 + half)
            else:
                kit.stone(g, (cx, y + 0.035 - t / 2 - rnd.uniform(0, 0.015), cz), (dx - 0.07, t, dz - 0.07), col,
                          rot=(0, rnd.uniform(-1.0, 1.0), 0), chip=0.06, seed=seed * 977 + i * 31 + k * 7)


def crate(g, pos, s=0.9, yaw=0.0, color=WOOD):
    x, y, z = pos
    g.box((x, y + s / 2, z), (s, s, s), color, rot=(0, yaw, 0), bevel=0.04)
    M = trs((x, y, z), (0, yaw, 0))
    for yy in (0.18 * s, 0.82 * s):
        g.add(geo_box(), M @ trs((0, yy, 0), (0, 0, 0), (s + 0.04, 0.08, s + 0.04)), BRONZE_D, 0.01)


# ====================================================================== quay modules

def quay_core(m, x0, x1, z0, z1, depth=6.0):
    core = m.group("Kaimauer")
    core.box(((x0 + x1) / 2, -depth / 2 - 0.11, (z0 + z1) / 2), (x1 - x0, depth - 0.22, z1 - z0), STONE_D, bevel=0.05)
    return core


def quay_face(m, g, x0, x1, zface, seed=0, rot=(0, 0, 0), centre=None):
    """Seaward ashlar face of a quay: light upper courses, dark wet lower band, moss at the waterline (y -1.0)."""
    w = x1 - x0
    cx = (x0 + x1) / 2
    if centre is None:
        centre = (cx, 0, zface - 0.5)
    M = trs(centre, rot)

    def P(x, y, z):
        return tuple(M @ Vector((x, y, z)))
    cc.block_wall(g, P(0, -1.25, 0), (w, 0.9, 1.0), color=STONE, rot=rot, seed=seed)
    cc.block_wall(g, P(0, -6.0, 0), (w, 4.75, 1.0), color=STONE_D, joint=STONE_DEEP, rot=rot, seed=seed + 1, course=0.95)
    # coping (edge stones) flush with the walking surface, slight overhang
    n = int(round(w / 2))
    for i in range(n):
        x = -w / 2 + (i + 0.5) * w / n
        g.add(geo_box(), M @ trs((x, -0.19, 0.1), (0, 0, 0), (w / n - 0.06, 0.38, 1.2)), STONE_L, 0.05)
    mg = m.group("Moos") if not any(gr.name == "Moos" for gr in m.groups) else [gr for gr in m.groups if gr.name == "Moos"][0]
    rnd = random.Random(seed)
    x = -w / 2 + 0.2
    while x < w / 2 - 0.2:
        s = rnd.uniform(0.6, 1.3)
        mg.add(geo_ico(2, 0.25, seed + int(x * 7)), M @ trs((min(x + s / 2, w / 2 - s / 2), -1.15 + rnd.uniform(-0.1, 0.1), 0.58), (0, 0, 0),
                                                            (s, rnd.uniform(0.25, 0.45), 0.22)), MOSS, 0)
        x += s * rnd.uniform(0.9, 1.6)


@model(CAT)
def Harbor_QuayStraight():
    m = Model("Harbor_QuayStraight", CAT,
              "Kaimodul gerade, 8 m (x -4..4) x 6 m (z -3..3), Oberkante y=0, Seeseite +Z mit Quaderwand bis y=-6, "
              "nasses dunkles Unterband und Moos an der Wasserlinie (y=-1.0), Bronzepoller, zwei Bronzeringe an der Wand. "
              "Stoesse bei x=-4 und x=+4 (2-m-Raster). Wasserlinie ~1.0 m unter der Kaikante.")
    quay_core(m, -4, 4, -3, 2.6)
    face = m.group("Quaderwand")
    quay_face(m, face, -4, 4, 3.0, seed=2)
    top = m.group("Pflaster")
    paving(top, -4, 4, -3, 2.0, 4, 3, seed=4)
    props = m.group("Poller")
    bollard(props, (2.0, 0, 1.6))
    rings = m.group("Ringe")
    for i, x in enumerate((-2.0, 2.0)):
        mooring_ring(rings, face, (x, -0.75, 3.07), 0.8, seed=i)
    cc.box_collider(m, "Kai", (0, -3, 0), (8, 6, 6))
    m.anchors = {"joint_left": [-4, 0, 0], "joint_right": [4, 0, 0], "sea_face": [0, 0, 3], "water_line": [0, -1.0, 3],
                 "bollard": [2.0, 0, 1.6], "ring_0": [-2.0, -0.75, 3.07], "ring_1": [2.0, -0.75, 3.07]}
    return done(m)


@model(CAT)
def Harbor_QuayCorner():
    m = Model("Harbor_QuayCorner", CAT,
              "Kai-Aussenecke 90 Grad, Oberseite 6 x 6 m (x -3..3, z -3..3), y=0, Seeseiten +Z und +X (Quaderwand bis y=-6, "
              "Eckquader). Stoesse: joint_west x=-3 (gerades Kaimodul unrotiert, Mitte bei x=-7), joint_south z=-3 "
              "(gerades Kaimodul mit Y-Rotation +90, Mitte bei z=-7, Seeseite dann +X).")
    quay_core(m, -3, 2.6, -3, 2.6)
    face = m.group("Quaderwand")
    quay_face(m, face, -3, 3, 3.0, seed=5)
    # +X face: wall along z, rotated so its local +Z points to +X
    quay_face(m, face, -3, 3, 3.0, seed=7, rot=(0, 90, 0), centre=(2.5, 0, 0))
    # corner quoins
    for i in range(7):
        y = -6 + i * 0.86
        big = i % 2 == 0
        face.box((2.75 + (0.05 if big else 0), y + 0.43, 2.75 + (0.05 if big else 0)), (0.9 if big else 0.7, 0.8, 0.9 if big else 0.7),
                 STONE if y > -1.3 else STONE_D, bevel=0.05)
    top = m.group("Pflaster")
    paving(top, -3, 2.0, -3, 2.0, 3, 3, seed=6)
    props = m.group("Poller")
    bollard(props, (1.7, 0, 1.7), h=1.0, r=0.36)
    rings = m.group("Ringe")
    mooring_ring(rings, face, (-1.0, -0.75, 3.07), 0.8, seed=3)
    mooring_ring(rings, face, (3.07, -0.75, -1.0), 0.8, rot=(0, 90, 0), seed=4)
    cc.box_collider(m, "Kai", (0, -3, 0), (6, 6, 6))
    m.anchors = {"joint_west": [-3, 0, 0], "joint_south": [0, 0, -3], "corner": [3, 0, 3], "water_line": [3, -1.0, 3],
                 "bollard": [1.7, 0, 1.7]}
    return done(m)


@model(CAT)
def Harbor_QuayStairs():
    m = Model("Harbor_QuayStairs", CAT,
              "Kaimodul 8 m mit den unteren Kaistufen: landseitiger Gehweg (z -3..-0.5, y=0, 2.5 m breit), seeseitig 3.5 m breite "
              "Treppe (z -0.5..3) parallel zur Kaikante, steigt von x=+4 (y=-4.5, im Wasser) nach x=-3.6 (y=0), 18 Stufen "
              "0.25/0.4 m. Stoesse x=-4 (volle Hoehe) und x=+4 (Gehweg y=0, Treppenfuss y=-4.5). Wasser ab y~-1.0.")
    core = m.group("Kaimauer")
    core.box((0, -3.11, -1.75), (8, 5.78, 2.5), STONE_D, bevel=0.05)                       # land part
    core.box((-3.8, -3.11, 1.25), (0.4, 5.78, 3.5), STONE_D, bevel=0.03)                   # top landing core
    core.box((0, -5.25, 1.25), (8, 1.5, 3.5), STONE_D, bevel=0.05)                         # under the stairs
    face = m.group("Quaderwand")
    # cheek wall facing the stairs (z = -0.5)
    cc.block_wall(face, (0, -6.0, -1.0), (8, 5.6, 1.0), color=STONE, rot=(0, 0, 0), seed=3)
    for i in range(4):
        face.box((-3 + i * 2, -0.19, -0.45), (1.94, 0.38, 1.1), STONE_L, bevel=0.05)
    # seaward face below the stairs
    cc.block_wall(face, (0, -6.0, 2.5), (8, 1.45, 1.0), color=STONE_D, joint=STONE_DEEP, seed=9)
    # landing coping at the top
    face.box((-3.8, -0.19, 1.25), (0.42, 0.38, 3.5), STONE_L, bevel=0.04)
    steps = m.group("Stufen")
    start = (3.6, -4.5, 1.25)
    cc.stairs(steps, start, 3.5, 5.6, 3.5, color=STONE_D, rot=(0, -90, 0))                # wet, below the water line
    steps.box((-2.8, -2.75, 1.25), (1.6, 3.5, 3.5), STONE_D, bevel=0.03)                   # fill under the dry steps
    cc.stairs(steps, (-2.0, -1.0, 1.25), 1.0, 1.6, 3.5, color=STONE_L, rot=(0, -90, 0))    # dry steps
    mg = m.group("Moos")
    rnd = random.Random(12)
    for i in range(10):
        x = -2.2 + i * 0.55 + rnd.uniform(-0.1, 0.1)
        y = -1.0 - (x + 2.0) * 0.625 + 0.02
        mg.ico((x, y, rnd.uniform(-0.2, 2.8)), (rnd.uniform(0.4, 0.9), 0.12, rnd.uniform(0.4, 1.0)), MOSS, jitter=0.3, seed=i)
    moss_strip(mg, -4, 4, -1.1, 0.08, seed=2)
    top = m.group("Pflaster")
    paving(top, -4, 4, -3, -1.0, 4, 1, seed=8)
    props = m.group("Poller")
    bollard(props, (-3.0, 0, -2.2))
    rings = m.group("Ringe")
    mooring_ring(rings, face, (1.0, -1.6, -0.43), 0.8, seed=6)
    mooring_ring(rings, face, (-1.5, -0.6, -0.43), 0.8, seed=7)
    cc.box_collider(m, "Gehweg", (0, -3, -1.75), (8, 6, 2.5))
    cc.box_collider(m, "Absatz", (-3.8, -3, 1.25), (0.4, 6, 3.5))
    cc.box_collider(m, "Treppenfuss", (3.8, -5.25, 1.25), (0.4, 1.5, 3.5))
    stair_ramp(m, "Kaistufen", start, 4.5, 7.2, 3.5, rot=(0, -90, 0))
    m.anchors = {"joint_left": [-4, 0, 0], "joint_right": [4, 0, 0], "stairs_top": [-3.6, 0, 1.25],
                 "stairs_bottom": [3.6, -4.5, 1.25], "water_line": [0, -1.0, 3]}
    return done(m)


@model(CAT)
def Harbor_MooringRing():
    m = Model("Harbor_MooringRing", CAT,
              "Verwitterter Bronze-Festmachring (0.8 m aussen) an steinerner Wandplatte mit Patina. Pivot = Rueckseite der "
              "Platte (Wandmontage), Ring zeigt nach +Z. Ring haengt von y=+0.26 bis y=-0.44.")
    rings = m.group("Ring")
    plate = m.group("Platte")
    mooring_ring(rings, plate, (0, 0, 0), 0.8, seed=11)
    m.anchors = {"mount": [0, 0, 0], "ring_centre": [0, -0.08, 0.3]}
    return done(m)


@model(CAT)
def Harbor_RingWall():
    m = Model("Harbor_RingWall", CAT,
              "Stuetzmauer 8 m (x -4..4) x 6.5 m hoch, 2 m tief (z -2..0), Sichtseite +Z. Drei Reihen Bronzeringe bei y=1.0, "
              "3.2 und 5.4 (alte Wasserstaende, je mit dunklem Feuchtband), oben die drei eingeritzten Wellenlinien. Oberseite "
              "begehbar (y=6.5). Pivot = Mauerfuss. Stoesse x=+-4.")
    wall = m.group("Mauer")
    wall.box((0, 3.25, -1.0), (8, 6.5, 2.0), STONE_D, bevel=0.05)
    cc.block_wall(wall, (0, 0, -0.5), (8, 6.1, 1.0), color=STONE, seed=1, course=0.92)
    # wet bands below each historic water level, darker the lower
    for y, col in ((1.0, STONE_DEEP), (3.2, STONE_D), (5.4, STONE_D)):
        wall.box((0, y - 0.45, 0.06), (8.0, 0.12, 0.08), col, bevel=0.01)
    # foot course and coping
    wall.box((0, 0.2, 0.15), (8.0, 0.4, 0.5), STONE_D, bevel=0.05)
    for i in range(4):
        wall.box((-3 + i * 2, 6.3, -0.9), (1.94, 0.4, 2.4), STONE_L, bevel=0.05)
    rings = m.group("Ringe")
    for r, y in enumerate((1.0, 3.2, 5.4)):
        for k, x in enumerate((-2.0, 2.0)):
            mooring_ring(rings, wall, (x, y, 0.08), 0.8, seed=r * 3 + k, patina=True)
    emblem = m.group("Wellenlinien")
    emblem.box((0, 5.3, 0.1), (2.4, 1.15, 0.1), STONE_L, bevel=0.03)
    cc.wave_lines(emblem, (0, 4.95, 0.16), 2.0, amplitude=0.08, spacing=0.32, waves=3, depth=0.05)
    mg = m.group("Moos")
    moss_strip(mg, -4, 4, 6.5, -0.0, seed=4)
    moss_strip(mg, -4, 4, 0.45, 0.25, seed=8, thick=0.3)
    cc.box_collider(m, "Mauer", (0, 3.25, -1.0), (8, 6.5, 2.0))
    m.anchors = {"joint_left": [-4, 0, 0], "joint_right": [4, 0, 0], "top_left": [-4, 6.5, -1], "top_right": [4, 6.5, -1],
                 "ring_row_1": [0, 1.0, 0], "ring_row_2": [0, 3.2, 0], "ring_row_3": [0, 5.4, 0]}
    return done(m)


# ====================================================================== towers

def portal_ring(g, M, w, h, c, t, z0, z1, color):
    """One ring of the chamfered gate reveal (same outline rules as cc.gate_frame) spanning local z0..z1, built from
    chiselled voussoirs so the reveal reads as cut stone with real joints."""
    d, zc = z1 - z0, (z0 + z1) / 2
    kit.outline_stones(g, M @ trs((0, 0, zc)), kit.chamfer_outline(w + t, h + t / 2, c + t * 0.3), t, d, color,
                       length=0.8, seed=int(w * 37 + zc * 11), chip=0.06)


def tower(m, *, gate_w, gate_h, chamfer, floor, base_hw, base_hd, body_top, top_hw, top_hd, plinth, neck, cap,
          emblem_w, emblem_sp, ring_y, ring_d, side_ring_d, steps=3, step_t=0.45, frame_out=0.5, seed=0):
    """Massive tapering harbour tower with a chamfered walk-through gate along Z.
    floor = gate floor height (raised plinth, stairs front and back), body from floor to body_top."""
    body = m.group("Turm")
    rnd = random.Random(seed)
    y0, y1 = floor, body_top

    def W(y):
        return base_hw + (top_hw - base_hw) * (y - y0) / (y1 - y0)

    def HD(y):
        return base_hd + (top_hd - base_hd) * (y - y0) / (y1 - y0)

    tilt = -math.degrees(math.atan((base_hd - top_hd) / (y1 - y0)))
    # stepped recess: rings k = 0..steps-1 around the clear opening; the body opening is the outermost outline
    ow = gate_w + 2 * steps * step_t
    oh = gate_h + steps * step_t
    oc = chamfer + steps * step_t * 0.7
    h_out = floor + oh + 0.32 + frame_out            # top of the outer gate_frame

    def piece_polys(g, h, c):
        return [
            [(-W(y0), y0), (-g, y0), (-g, h - c), (-W(h - c), h - c)],
            [(-W(h - c), h - c), (-g, h - c), (-g + c, h), (-W(h), h)],
            [(W(y0), y0), (W(h - c), h - c), (g, h - c), (g, y0)],
            [(W(h - c), h - c), (W(h), h), (g - c, h), (g, h - c)],
            [(-W(h), h), (W(h), h), (W(y1), y1), (-W(y1), y1)],
        ]
    pieces = piece_polys(ow / 2, floor + oh, oc)
    col_pieces = piece_polys(gate_w / 2, floor + gate_h, chamfer)
    g = ow / 2 + 0.32 + frame_out
    for poly in pieces:
        body.add(geo_tprism(poly, base_hd, top_hd, y0, y1), trs(), STONE_D, 0.05)
    # plinth (two courses), its top is the gate floor
    pl = plinth
    body.add(geo_loft([(pl[0], pl[1], -1.5, 0.3), (pl[0], pl[1], floor - 0.35, 0.3)]), trs(), STONE_D, 0.05)
    body.add(geo_loft([(pl[0] - 0.1, pl[1] - 0.1, floor - 0.35, 0.25), (pl[0] - 0.1, pl[1] - 0.1, floor, 0.25)]), trs(), STONE_L, 0.04)
    # band courses above the gate
    emblem_y = h_out + 0.5
    panel_top = emblem_y + 2 * emblem_sp + 0.75
    for yb in ((y1 - 0.75,) if y1 - 0.75 > panel_top + 0.1 else ()):
        body.add(geo_loft([(W(yb) + 0.06, HD(yb) + 0.06, yb, 0.1), (W(yb + 0.16) + 0.06, HD(yb + 0.16) + 0.06, yb + 0.16, 0.1)]),
                 trs(), STONE_D, 0.02)
    # masonry: every face of the leaning body is laid with chiselled ashlar courses (openings left free)
    slope = math.cos(math.radians(tilt))
    tilt_side = -math.degrees(math.atan((base_hw - top_hw) / (y1 - y0)))
    slope_side = math.cos(math.radians(tilt_side))
    gate_top = h_out + 0.2
    for side in (1, -1):
        M = trs((0, y0, side * base_hd), (tilt, 0 if side > 0 else 180, 0))
        kit.ashlar(body, M, -base_hw, base_hw, 0, (y1 - y0 - 0.05) / slope, STONE, alt=STONE_L, course=0.82, block=1.45,
                   depth=0.34, protrude=0.09, seed=seed * 10 + (1 if side > 0 else 2),
                   span=lambda yl: (-W(y0 + yl * slope) + 0.02, W(y0 + yl * slope) - 0.02),
                   skip=lambda xc, yc, hw: abs(xc) - hw < g + 0.12 and y0 + yc * slope < gate_top)
    for sx in (1, -1):
        M = trs((sx * base_hw, y0, 0), (tilt_side, 90 * sx, 0))
        kit.ashlar(body, M, -base_hd, base_hd, 0, (y1 - y0 - 0.05) / slope_side, STONE, alt=STONE_L, course=0.82,
                   block=1.45, depth=0.34, protrude=0.09, seed=seed * 10 + (3 if sx > 0 else 4),
                   span=lambda yl: (-HD(y0 + yl * slope_side) + 0.02, HD(y0 + yl * slope_side) - 0.02))
    # shoulder ledge, neck with notches, bronze cap
    ledge_y = y1
    body.add(geo_loft([(top_hw + 0.35, top_hd + 0.35, ledge_y, 0.2), (top_hw + 0.45, top_hd + 0.45, ledge_y + 0.35, 0.25)]),
             trs(), STONE_L, 0.04)
    n_hw, n_hd, n_top = neck
    body.add(geo_loft([(n_hw, n_hd, ledge_y + 0.35, 0.15), (n_hw * 0.95, n_hd * 0.95, n_top, 0.15)]), trs(), STONE, 0.05)
    for side in (1, -1):
        for sx in (-1, 1):
            body.box((sx * n_hw * 0.6, n_top - 0.8, side * (n_hd * 0.95 - 0.01)), (n_hw * 0.3, 1.1, 0.06), STONE_DEEP, bevel=0.0)
            body.box((sx * (n_hw * 0.95 - 0.01), n_top - 0.8, side * n_hd * 0.45), (0.06, 1.1, n_hd * 0.3), STONE_DEEP, bevel=0.0)
    capg = m.group("Bronzehaube")
    capg.add(geo_loft(cap), trs(), BRONZE, 0.03)
    # facet seams on the cap
    hx0, hz0, yc0, c0 = cap[2]
    hx1, hz1, yc1, c1 = cap[-2]
    for sx in (-1, 1):
        for sz in (-1, 1):
            capg.tube([(sx * (hx0 - c0 / 2), yc0 + 0.02, sz * (hz0 - c0 / 2)), (sx * (hx1 - c1 / 2), yc1, sz * (hz1 - c1 / 2))],
                      0.08, BRONZE_D, sides=4)
    tx, tz, ty, tc = cap[-1]
    capg.add(geo_loft([(tx * 0.8, tz * 0.8, ty - 0.02, tc), (tx * 0.7, tz * 0.7, ty + 0.18, tc * 0.8)]), trs(), BRONZE_D, 0.02)
    capg.add(geo_loft([(cap[0][0] - 0.05, cap[0][1] - 0.05, cap[0][2] - 0.18, 0.2), (cap[0][0], cap[0][1], cap[0][2] + 0.02, 0.2)]),
             trs(), BRONZE_D, 0.02)
    # gate: recessed stepped rings (inner deepest) + the shared cc.gate_frame as outer frame, leaning with the face
    gates = m.group("Tor")
    ring_cols = [STONE_D, STONE_D, STONE, STONE]
    for side in (1, -1):
        rot = (tilt, 0 if side > 0 else 180, 0)
        M = trs((0, floor, side * HD(floor)), rot)
        for k in range(steps):
            recess = (steps - k) * 0.3
            z_back = -(HD(floor) + 0.3) if k == 0 else -(recess + 1.0)
            portal_ring(gates, M, gate_w + 2 * k * step_t, gate_h + k * step_t, chamfer + k * step_t * 0.7, step_t,
                        z_back, -recess, ring_cols[k])
        cc.gate_frame(gates, (0, floor, side * (HD(floor) + 0.02)), ow, oh, 0.5, chamfer=oc, frame=frame_out, steps=1,
                      color=STONE, inner=STONE_L, rot=rot)
    gates.box((0, floor + gate_h + 0.05, 0), (gate_w - 2 * chamfer + 0.1, 0.1, 2 * HD(floor) - 0.4), STONE_DEEP, bevel=0.01)
    gates.box((0, floor - 0.04, 0), (gate_w + 0.2, 0.1, 2 * base_hd + 0.3), STONE_L, bevel=0.02)
    # wave emblem (front only, like the concept) on a raised panel
    em = m.group("Wellenzeichen")
    fz = HD(emblem_y) + 0.01
    ph = 2 * emblem_sp + 1.0
    em.add(geo_box(), trs((0, emblem_y + ph / 2 - 0.25, fz), (tilt, 0, 0), (emblem_w + 0.9, ph, 0.16)), STONE_L, 0.04)
    cc.wave_lines(em, (0, emblem_y + 0.25, fz + 0.04), emblem_w, rot=(tilt, 0, 0), amplitude=emblem_sp * 0.3,
                  spacing=emblem_sp, waves=2, depth=0.13)
    # stairs up to the gate plinth, front and back
    st = m.group("Treppen")
    n = int(round(floor / 0.25))
    run = n * 0.45
    sw = ow + 0.6
    for side in (1, -1):
        z0 = side * (pl[1] + run)
        rot = (0, 0 if side < 0 else 180, 0)
        # stair rises towards the tower: front stair goes up along -Z (rot 180), back stair along +Z
        cc.stairs(st, (0, 0, z0), floor, run, sw, color=STONE_L, rot=rot)
        for sx in (-1, 1):
            cheek = [(0, 0), (run, 0), (run, floor + 0.35), (0, 0.35)]
            # cheek blocks beside the stair (local: z along run)
            M = trs((sx * (sw / 2 + 0.25), 0, z0), rot)
            st.add(geo_prism([(zz, yy) for zz, yy in cheek]), M @ trs((0, 0, 0), (0, -90, 0), (1, 1, 0.5)), STONE, 0.03)
        stair_ramp(m, "Treppe" + ("Vorn" if side > 0 else "Hinten"), (0, 0, z0), floor, run, sw, rot=rot)
    # bronze rings: front and back piers, sides
    rings = m.group("Ringe")
    rx = (g + W(ring_y)) / 2
    for side in (1, -1):
        for sx in (-1, 1):
            mooring_ring(rings, body, (sx * rx, ring_y, side * (HD(ring_y) - 0.02)), ring_d,
                         rot=(tilt, 0 if side > 0 else 180, 0), seed=int(sx + 3 * side + 7))
    for sx in (-1, 1):
        for zr in (-1.4, 1.4):
            mooring_ring(rings, body, (sx * (W(ring_y + 1.4) - 0.02), ring_y + 1.4, zr), side_ring_d, rot=(0, sx * 90, 0),
                         seed=int(sx + 20 + zr))
    # moss on ledges
    mg = m.group("Moos")
    for k in range(8):
        a = rnd.uniform(0, 2 * math.pi)
        px, pz = pl[0] - 0.4, pl[1] - 0.4
        x, z = rnd.uniform(-px, px), rnd.choice((-1, 1)) * pz
        if abs(x) < sw / 2 + 0.6:
            x = math.copysign(sw / 2 + 0.8 + rnd.uniform(0, 0.6), x)
        moss(mg, (x, floor + 0.02, z), (rnd.uniform(0.8, 1.6), 0.22, rnd.uniform(0.4, 0.8)), seed=k)
    for k in range(7):
        x = rnd.uniform(-top_hw, top_hw)
        z = rnd.choice((-1, 1)) * (top_hd + 0.35)
        moss(mg, (x, ledge_y + 0.37, z), (rnd.uniform(0.8, 1.8), 0.25, 0.5), seed=40 + k)
    # colliders: body pieces (same polygons), plinth, upper mass
    for i, poly in enumerate(col_pieces):
        cg = m.group("COL_Turm%d" % i)
        cg.add(geo_tprism(poly, base_hd, top_hd, y0, y1), trs(), "dark", 0)
    cc.box_collider(m, "Sockel", (0, (floor - 1.5) / 2, 0), (2 * pl[0], floor + 1.5, 2 * pl[1]))
    cc.box_collider(m, "Kopf", (0, (ledge_y + n_top) / 2, 0), (2 * (top_hw + 0.4), n_top - ledge_y, 2 * (top_hd + 0.4)))
    return {"gate_floor": floor, "gate_top": floor + gate_h, "body_top": y1, "front_z": base_hd, "stair_z": pl[1] + run}


@model(CAT)
def Harbor_TowerA():
    m = Model("Harbor_TowerA", CAT,
              "Grosser Hafenturm (ca. 16 m): massiver, sich verjuengender Steinkoerper auf Sockel, Bronzehaube mit Facetten, "
              "Wellenzeichen vorne, gestuftes Kantentor (lichte Weite 3.2 x 4.6 m) als Durchgang entlang Z, Torboden y=1.0 "
              "ueber je 4 Stufen vorne (+Z) und hinten (-Z), Bronzeringe an allen Seiten. Pivot = Gelaende vor dem Turm.")
    info = tower(m, gate_w=3.2, gate_h=4.6, chamfer=0.95, floor=1.0, base_hw=5.6, base_hd=4.4, body_top=11.4, top_hw=3.7,
                 top_hd=3.1, plinth=(6.3, 5.0), neck=(3.4, 2.85, 13.2),
                 cap=[(4.15, 3.6, 13.2, 0.5), (4.35, 3.8, 13.55, 0.55), (4.35, 3.8, 13.8, 0.55), (2.7, 2.2, 15.5, 0.5),
                      (1.6, 1.15, 16.05, 0.35)],
                 emblem_w=3.4, emblem_sp=0.55, ring_y=3.0, ring_d=1.15, side_ring_d=1.4, steps=3, step_t=0.45,
                 frame_out=0.5, seed=3)
    m.anchors = {"gate_front": [0, 1.0, info["front_z"]], "gate_back": [0, 1.0, -info["front_z"]],
                 "stair_front_foot": [0, 0, info["stair_z"]], "stair_back_foot": [0, 0, -info["stair_z"]],
                 "gate_centre": [0, 1.0, 0], "cap_top": [0, 16.05, 0]}
    return done(m)


@model(CAT)
def Harbor_TowerB():
    m = Model("Harbor_TowerB", CAT,
              "Zweiter Hafenturm (ca. 12.5 m), schmaler, gleiche Formensprache: Kantentor 2.6 x 3.8 m entlang Z, Torboden "
              "y=0.75 ueber je 3 Stufen, steilere Bronzehaube mit Spitze, Wellenzeichen vorne. Wird versetzt zu TowerA platziert.")
    info = tower(m, gate_w=2.6, gate_h=3.8, chamfer=0.8, floor=0.75, base_hw=4.2, base_hd=3.5, body_top=8.7, top_hw=2.7,
                 top_hd=2.4, plinth=(4.8, 4.0), neck=(2.5, 2.2, 10.2),
                 cap=[(3.0, 2.7, 10.2, 0.45), (3.15, 2.85, 10.5, 0.5), (3.15, 2.85, 10.7, 0.5), (1.5, 1.25, 12.0, 0.35),
                      (0.55, 0.45, 12.5, 0.15)],
                 emblem_w=2.4, emblem_sp=0.42, ring_y=2.5, ring_d=0.8, side_ring_d=1.1, steps=2, step_t=0.4,
                 frame_out=0.4, seed=8)
    capg = [g for g in m.groups if g.name == "Bronzehaube"][0]
    capg.lathe([(0, 12.45), (0.28, 12.45), (0.18, 12.9), (0.3, 13.0), (0, 13.3)], (0, 0, 0), BRONZE_D, n=6)
    m.anchors = {"gate_front": [0, 0.75, info["front_z"]], "gate_back": [0, 0.75, -info["front_z"]],
                 "stair_front_foot": [0, 0, info["stair_z"]], "stair_back_foot": [0, 0, -info["stair_z"]],
                 "gate_centre": [0, 0.75, 0], "cap_top": [0, 13.3, 0]}
    return done(m)


# ====================================================================== pier, hull

@model(CAT)
def Harbor_OldPier():
    m = Model("Harbor_OldPier", CAT,
              "Alter trockener Anleger: Steinpier 4 m breit (x -2..2), 14 m lang entlang +Z (z 0..14), Oberkante y=0, "
              "Unterseite/Gelaende bei y=-3. Poller, Ringe an den Seiten (alte Wasserlinie y=-1.2), abgebrochenes Ende "
              "ab z~12 mit herabgefallenen Quadern. Landanschluss bei z=0.")
    core = m.group("Pier")
    core.box((0, -1.61, 6.0), (4, 2.78, 12.0), STONE_D, bevel=0.05)
    for sx in (-1, 1):
        cc.block_wall(core, (sx * 1.5, -3.0, 6.0), (12, 2.6, 1.0), color=STONE, rot=(0, sx * 90, 0), seed=2 + sx, course=0.87)
        for k in range(6):
            core.box((sx * 1.85, -0.19, 1.0 + k * 2.0), (0.6, 0.38, 1.94), STONE_L, bevel=0.04)
    top = m.group("Pflaster")
    paving(top, -1.55, 1.55, 0, 12.0, 2, 8, seed=3, skip={(1, 7), (0, 6)})
    top.box((0.8, -0.32, 9.75), (1.5, 0.22, 1.4), STONE_D, rot=(6, 14, -4))   # sunken loose slab
    # broken end: jagged masonry, slab fragments, fallen blocks on the dry ground (y=-3)
    br = m.group("Bruchkante")
    br.box((-1.1, -1.75, 12.6), (1.8, 2.5, 1.4), STONE_D, rot=(0, 4, 0))
    br.box((1.0, -1.3, 12.4), (2.0, 3.4, 0.9), STONE, rot=(0, -3, 0))
    br.box((-1.2, -0.45, 12.3), (1.5, 0.55, 0.8), STONE_L, rot=(4, 6, -6))
    br.box((0.2, -2.4, 13.3), (3.6, 1.2, 1.6), STONE_D, rot=(0, 2, 0))
    rnd = random.Random(9)
    for k in range(7):
        s = rnd.uniform(0.6, 1.3)
        br.box((rnd.uniform(-2.8, 2.8), -3 + s * 0.35, rnd.uniform(13.6, 16.5)), (s * 1.3, s * 0.8, s), rnd.choice((STONE, STONE_D, STONE_L)),
               rot=(rnd.uniform(-15, 15), rnd.uniform(0, 90), rnd.uniform(-20, 20)))
    sed = m.group("Sediment")
    for k in range(6):
        sed.ico((rnd.uniform(-1.3, 1.3), 0.0, rnd.uniform(1, 11)), (rnd.uniform(0.8, 1.6), 0.12, rnd.uniform(0.6, 1.4)), SED,
                jitter=0.3, seed=k)
    for sx in (-1, 1):
        sed.ico((sx * 2.3, -3.0, 6.0 + sx), (1.1, 0.9, 6.0), SED_D, jitter=0.2, seed=11 + sx)
    props = m.group("Poller")
    for x, z in ((1.45, 2.5), (-1.45, 6.0), (1.45, 9.5)):
        bollard(props, (x, 0, z), h=0.75, r=0.26)
    rings = m.group("Ringe")
    for sx in (-1, 1):
        for z in (4.0, 8.0):
            mooring_ring(rings, core, (sx * 2.07, -1.2, z), 0.7, rot=(0, sx * 90, 0), seed=int(z + sx))
    mg = m.group("Moos")
    for sx in (-1, 1):
        rr = random.Random(20 + sx)
        z = 0.3
        while z < 11.5:
            w = rr.uniform(0.6, 1.3)
            mg.ico((sx * 2.1, -1.45 + rr.uniform(-0.1, 0.1), z + w / 2), (0.22, rr.uniform(0.2, 0.4), w), MOSS, jitter=0.25,
                   seed=int(z * 10))
            z += w * rr.uniform(1.0, 1.8)
    cc.box_collider(m, "Pier", (0, -1.5, 6.0), (4, 3, 12.0))
    cc.box_collider(m, "Bruch1", (0, -1.75, 12.5), (4, 2.5, 1.0))
    cc.box_collider(m, "Bruch2", (0.2, -2.4, 13.3), (3.6, 1.2, 1.6))
    m.anchors = {"land_joint": [0, 0, 0], "broken_end": [0, -0.5, 12.3], "ground_level": [0, -3, 14]}
    return done(m)


@model(CAT)
def Harbor_ShipHull():
    m = Model("Harbor_ShipHull", CAT,
              "Umgekipptes altes Schiff im trockenen Sediment: Rumpf ca. 14 m (Bug +Z), um 25 Grad auf die -X-Seite gerollt, "
              "bis y=-1.5 eingesunken. Gebrochene Planken, sichtbare Spanten, Mastsumpf, Bronzebeschlaege. Pivot = Bodenmitte "
              "(y=0 = Sedimentoberflaeche). Begehbar ueber die tiefe Bordwand (-X).")
    L, Bm, D0 = 7.0, 2.5, 3.0
    roll = 25.0

    def b(z):
        u = z / L
        if u >= 0:
            return max(0.12, Bm * max(0.0, 1 - u ** 2.2) ** 0.7)
        return Bm * (1 - 0.55 * abs(u) ** 2.5)

    def keel(z):
        u = z / L
        return 0.6 * max(0.0, u) ** 3

    def depth(z):
        u = z / L
        return D0 + 0.55 * u * u

    def P(z, phi):
        bb, k, d = b(z), keel(z), depth(z)
        return Vector((bb * math.sin(phi), k + (d - k) * (1 - math.cos(phi)), z))

    def N(z, phi):
        bb, k, d = b(z), keel(z), depth(z)
        t = Vector((bb * math.cos(phi), (d - k) * math.sin(phi), 0))
        n = Vector((-t.y, t.x, 0))
        return n.normalized() if n.length > 1e-6 else Vector((0, 1, 0))

    stations = [-L + i * 2 * L / 14 for i in range(15)]
    phis = [math.radians(-90 + k * 18) for k in range(11)]
    R = trs((0, 0, 0), (0, 0, roll))
    low = min((R @ P(z, ph)).y for z in stations for ph in phis)
    M = trs((0.4, -1.5 - low, 0), (0, 0, roll))

    hull = m.group("Rumpf")
    rnd = random.Random(4)
    for i in range(len(stations) - 1):
        za, zb = stations[i], stations[i + 1]
        for k in range(len(phis) - 1):
            pa, pb = phis[k], phis[k + 1]
            broken = (4 <= i <= 7 and 6 <= k <= 9) or (k >= 6 and rnd.random() < 0.16) or (i == 12 and k in (8, 9))
            if broken:
                continue
            quad = [P(za, pa), P(za, pb), P(zb, pb), P(zb, pa)]
            c = sum(quad, Vector()) / 4
            quad = [q.lerp(c, 0.025) for q in quad]
            nrm = [N(za, pa), N(za, pb), N(zb, pb), N(zb, pa)]
            inner = [q + n * 0.12 for q, n in zip(quad, nrm)]
            col = WOOD if (k + i) % 5 else "bark"
            if k <= 2:
                col = SED_D if k <= 1 else WOOD       # crusted lower side
            hull.add(geo_hexa([M @ q for q in quad] + [M @ q for q in inner]), None, col, 0, world=True)
    # transom at the stern
    poly = [(P(stations[0], ph).x, P(stations[0], ph).y) for ph in phis]
    hull.add(geo_prism(poly), M @ trs((0, 0, stations[0] + 0.06), (0, 0, 0), (1, 1, 0.14)), "bark", 0)
    ribs = m.group("Spanten")
    for i in range(1, len(stations) - 1):
        z = stations[i]
        pts = [M @ (P(z, ph) + N(z, ph) * 0.2) for ph in phis]
        if 4 <= i <= 7 and i % 2:
            pts = pts[:8]                                   # broken rib ends inside the hole
        ribs.tube([tuple(p) for p in pts], 0.09, "bark", sides=4)
    ribs.tube([tuple(M @ (P(z, 0) + Vector((0, -0.12, 0)))) for z in stations] +
              [tuple(M @ Vector((0, keel(L) + 1.9, L + 0.6)))], 0.17, "soil_dark", sides=4)            # keel + stem
    for sx in (-1, 1):
        ribs.tube([tuple(M @ P(z, sx * math.pi / 2)) for z in stations if not (sx > 0 and 0.5 < z < 3.5)], 0.11, "soil_dark", sides=4)
    for z, frac in ((-4.0, 1.0), (2.0, 0.55), (4.0, 1.0)):
        a = M @ P(z, -math.pi / 2)
        bpt = M @ P(z, math.pi / 2)
        ribs.tube([tuple(a), tuple(a.lerp(bpt, frac))], 0.1, "bark", sides=4)                           # deck beams
    # broken mast stump
    base = M @ P(1.0, 0)
    up = (M.to_3x3() @ Vector((0, 1, 0))).normalized()
    ribs.tube([tuple(base), tuple(base + up * 2.6)], 0.22, WOOD, sides=6)
    tip = base + up * 2.6
    ribs.add(ph_lib.geo_cylinder(8, 0.0), trs(tuple(tip + up * 0.25), (0, 0, roll + 12), (0.4, 0.5, 0.35)), WOOD, 0)
    br = m.group("Beschlaege")
    for z in (-6.0, -2.0, 2.5, 5.0):
        for sx in (-1, 1):
            if sx > 0 and 0.5 < z < 3.5:
                continue
            p = M @ (P(z, sx * math.pi / 2) + Vector((0, 0.12, 0)))
            br.add(geo_box(), trs(tuple(p), (0, 0, roll), (0.3, 0.16, 0.5)), BRONZE_D, 0.02)
    for t in (0.0, 0.5, 1.0):
        p = M @ Vector((0, keel(L) + 0.6 + t * 1.2, L - 0.15 + t * 0.6))
        br.add(geo_box(), trs(tuple(p), (-25, 0, roll), (0.42, 0.14, 0.42)), BRONZE, 0.02)
    ring_pos = M @ (P(-6.4, math.pi / 2) + Vector((0.15, -0.5, 0)))
    br.add(geo_torus(24, 12, 0.08), trs(tuple(ring_pos), (0, 0, roll + 90), (0.6, 0.6, 0.6)), BRONZE, 0)
    br.ico(tuple(ring_pos + Vector((0, -0.25, 0))), (0.12, 0.1, 0.12), PATINA)
    sed = m.group("Sediment")
    rr = random.Random(2)
    for k, z in enumerate((-5.0, -1.2, 2.8, 6.0)):
        sed.ico((-2.9 + rr.uniform(-0.3, 0.3), -0.15, z), (2.4, 0.9, rr.uniform(3.2, 4.2)), SED if k % 2 else SED_D,
                jitter=0.12, seed=k)
    for k, z in enumerate((-4.0, 1.5, 5.5)):
        sed.ico((2.3 + rr.uniform(-0.2, 0.2), -0.1, z), (1.6, 0.6, rr.uniform(2.6, 3.4)), SED_D if k % 2 else SED, jitter=0.12,
                seed=30 + k)
    for k in range(3):
        sed.ico((rr.uniform(-0.6, 0.6), -0.05, -4 + k * 4), (1.3, 0.35, 1.8), SED, jitter=0.15, seed=60 + k)
    # colliders: inner floor, high side wall, low side wall (all rolled with the hull)
    for name, pos, size in (("Boden", (0, 0.3, -0.5), (2.6, 0.4, 9.5)),
                            ("BordHoch", (1.95, 1.4, -0.8), (0.35, 2.4, 8.4)),
                            ("BordTief", (-1.95, 1.2, -0.8), (0.35, 2.0, 8.4))):
        g = m.group("COL_" + name)
        g.add(geo_box(), M @ trs(pos, (0, 0, 0), size), "dark", 0)
    low_gw = M @ P(0, -math.pi / 2)
    high_gw = M @ P(0, math.pi / 2)
    m.anchors = {"centre": [0, 0, 0], "bow": [round(c, 2) for c in (M @ P(L, 0))],
                 "low_gunwale": [round(c, 2) for c in low_gw], "high_gunwale": [round(c, 2) for c in high_gw]}
    return done(m)


# ====================================================================== store houses

def store_house(m, hw, hd, wall_h, roof_t=0.3, parapet=0.5, t=0.5, door_w=1.8, door_h=2.9, gap=None, seed=0):
    """Enterable stone store house, door on +Z. Floor y=0, roof top y = wall_h + roof_t (walkable)."""
    W = m.group("Mauern")
    fz = hd - t / 2
    bot = -0.4
    hgt = wall_h - bot
    yc = bot + hgt / 2
    dw = door_w / 2
    c = 0.45
    W.box((-hw + t / 2, yc, 0), (t, hgt, 2 * hd), STONE, bevel=0.05)
    W.box((hw - t / 2, yc, 0), (t, hgt, 2 * hd), STONE, bevel=0.05)
    W.box((0, yc, -hd + t / 2), (2 * hw - 2 * t, hgt, t), STONE, bevel=0.05)
    lw = hw - dw
    for sx in (-1, 1):
        W.box((sx * (dw + lw / 2), yc, fz), (lw, hgt, t), STONE, bevel=0.05)
        tri = [(sx * dw, door_h - c), (sx * dw, door_h), (sx * (dw - c), door_h)]
        if sx > 0:
            tri = list(reversed(tri))
        W.prism(tri, (0, 0, fz), t, STONE)
    W.box((0, (door_h + wall_h) / 2, fz), (door_w, wall_h - door_h, t), STONE, bevel=0.03)
    # course lines (dark grooves) and corner quoins
    for y in (1.0, 2.1):
        for sx in (-1, 1):
            W.box((sx * (hw + 0.01), y, 0), (0.04, 0.06, 2 * hd - 0.3), STONE_D, bevel=0.0)
        W.box((0, y, -hd - 0.01), (2 * hw - 0.3, 0.06, 0.04), STONE_D, bevel=0.0)
    for k in range(int(wall_h / 0.8)):
        for sx in (-1, 1):
            for sz in (-1, 1):
                big = (k + (sx > 0)) % 2 == 0
                W.box((sx * (hw - 0.25 + 0.04), 0.4 + k * 0.8, sz * (hd - 0.25 + 0.04)), (0.62 if big else 0.55, 0.74, 0.55 if big else 0.62),
                      STONE_L, bevel=0.04)
    # roof slab + parapet
    roof_y = wall_h + roof_t
    W.box((0, wall_h + roof_t / 2, 0), (2 * hw + 0.2, roof_t, 2 * hd + 0.2), STONE_D, bevel=0.04)
    paving(W, -hw + 0.25, hw - 0.25, -hd + 0.25, hd - 0.25, max(1, int(hw)), max(1, int(hd)), y=roof_y + 0.02, t=0.08, seed=seed)
    pt = 0.35
    par = []
    par.append(((0, -hd - 0.1 + pt / 2), (2 * hw + 0.2, pt)))
    par.append(((0, hd + 0.1 - pt / 2), (2 * hw + 0.2, pt)))
    par.append(((-hw - 0.1 + pt / 2, 0), (pt, 2 * hd + 0.2 - 2 * pt)))
    if gap:
        z0, z1 = gap
        za, zb = -hd - 0.1 + pt, hd + 0.1 - pt
        for a, b_ in ((za, z0), (z1, zb)):
            if b_ - a > 0.1:
                par.append(((hw + 0.1 - pt / 2, (a + b_) / 2), (pt, b_ - a)))
    else:
        par.append(((hw + 0.1 - pt / 2, 0), (pt, 2 * hd + 0.2 - 2 * pt)))
    for (x, z), (sx, sz) in par:
        W.box((x, roof_y + parapet / 2, z), (sx, parapet, sz), STONE_L, bevel=0.04)
    # floor
    W.box((0, -0.15, 0), (2 * hw - 2 * t + 0.02, 0.3, 2 * hd - 2 * t + 0.02), STONE_L, bevel=0.02)
    W.box((0, -0.06, fz), (door_w + 0.02, 0.12, t + 0.3), STONE_L, bevel=0.02)                      # threshold
    # gate profile around the door + small wave plaque
    det = m.group("Tuer")
    cc.gate_frame(det, (0, 0, hd - 0.05), door_w, door_h, 0.3, chamfer=c, frame=0.3, steps=1)
    det.box((0, door_h + 0.68, hd + 0.04), (1.5, 0.55, 0.1), STONE_L, bevel=0.02)
    cc.wave_lines(det, (0, door_h + 0.5, hd + 0.1), 1.2, amplitude=0.05, spacing=0.15, waves=2, depth=0.035)
    # half-open bronze door leaf against the inside wall
    det.box((dw + 0.55, door_h / 2 + 0.02, hd - t - 0.06), (1.0, door_h - 0.1, 0.08), BRONZE_D, rot=(0, 20, 0), bevel=0.02)
    det.box((dw + 0.55, door_h / 2 + 0.02, hd - t - 0.02), (0.12, door_h - 0.3, 0.06), BRONZE, rot=(0, 20, 0), bevel=0.01)
    # slit windows (dark recesses) on the sides and rain spouts
    for sx in (-1, 1):
        det.box((sx * (hw + 0.005), 2.3, -0.2), (0.06, 1.0, 0.3), STONE_DEEP, bevel=0.0)
        det.cyl((sx * (hw + 0.25), roof_y + 0.12, hd - 0.6), (0.14, 0.5, 0.14), BRONZE, rot=(0, 0, 90))
    mg = m.group("Moos")
    rnd = random.Random(seed)
    for k in range(5):
        x = rnd.uniform(-hw, hw)
        moss(mg, (x, roof_y + parapet + 0.02, rnd.choice((-1, 1)) * (hd + 0.1 - pt / 2)), (rnd.uniform(0.5, 1.2), 0.16, 0.4), seed=k)
    for k in range(4):
        moss(mg, (rnd.choice((-1, 1)) * (hw + 0.05), 0.05, rnd.uniform(-hd, hd)), (0.5, 0.3, rnd.uniform(0.8, 1.5)), seed=10 + k)
    # colliders
    cc.box_collider(m, "Boden", (0, -0.2, 0), (2 * hw, 0.4, 2 * hd))
    cc.box_collider(m, "WandLinks", (-hw + t / 2, yc, 0), (t, hgt, 2 * hd))
    cc.box_collider(m, "WandRechts", (hw - t / 2, yc, 0), (t, hgt, 2 * hd))
    cc.box_collider(m, "WandHinten", (0, yc, -hd + t / 2), (2 * hw, hgt, t))
    for sx in (-1, 1):
        cc.box_collider(m, "WandVorn" + ("R" if sx > 0 else "L"), (sx * (dw + lw / 2), yc, fz), (lw, hgt, t))
    cc.box_collider(m, "Sturz", (0, (door_h + wall_h) / 2, fz), (door_w, wall_h - door_h, t))
    cc.box_collider(m, "Dach", (0, wall_h + roof_t / 2, 0), (2 * hw + 0.2, roof_t, 2 * hd + 0.2))
    for i, ((x, z), (sx, sz)) in enumerate(par):
        cc.box_collider(m, "Bruestung%d" % i, (x, roof_y + parapet / 2, z), (sx, parapet, sz))
    return {"roof_y": roof_y, "door_z": hd}


@model(CAT)
def Harbor_Warehouse():
    m = Model("Harbor_Warehouse", CAT,
              "Kleines Lagerhaus 6 x 5 m (x -3..3, z -2.5..2.5), 4.5 m hoch, begehbar: Kantentuer vorne (+Z) lichte Weite "
              "1.8 x 2.9 m, innen Regal mit Kisten (lichte Raumhoehe 3.7 m), flaches Steindach (y=4.0) mit Bruestung.")
    info = store_house(m, 3.0, 2.5, 3.7, seed=1)
    inv = m.group("Regal")
    for x in (-2.3, -0.2, 1.9):
        inv.box((x, 1.3, -1.6), (0.12, 2.6, 0.7), "bark", bevel=0.02)
    for y in (0.35, 1.25, 2.15):
        inv.box((-0.2, y, -1.6), (4.4, 0.08, 0.72), WOOD, bevel=0.02)
    crate(inv, (-1.6, 0.39, -1.6), 0.6, 8)
    crate(inv, (-0.8, 1.29, -1.6), 0.55, -6)
    crate(inv, (1.2, 0.39, -1.6), 0.6, 4)
    inv.lathe([(0, 0), (0.18, 0), (0.28, 0.25), (0.22, 0.55), (0.1, 0.62), (0.12, 0.7), (0, 0.7)], (0.5, 1.29, -1.6), "ochre", n=8)
    crate(inv, (1.7, 0, -0.2), 0.9, 12)
    crate(inv, (1.75, 0.9, -0.25), 0.7, -10)
    crate(inv, (-1.9, 0, 0.6), 0.8, 30)
    cc.box_collider(m, "Regal", (-0.2, 1.3, -1.6), (4.6, 2.6, 0.75))
    cc.box_collider(m, "Kisten", (1.7, 0.8, -0.2), (0.95, 1.6, 0.95))
    cc.box_collider(m, "Kiste2", (-1.9, 0.4, 0.6), (0.9, 0.8, 0.9))
    m.anchors = {"door": [0, 0, info["door_z"]], "roof": [0, round(info["roof_y"], 3), 0]}
    return done(m)


@model(CAT)
def Harbor_WarehouseSmall():
    m = Model("Harbor_WarehouseSmall", CAT,
              "Kleines Lagerhaus 4 x 4 m (x -2..2, z -2..2), begehbar (Kantentuer 1.8 x 2.9 m vorne), Dach y=3.7 mit "
              "Bruestung. Aussentreppe an der +X-Seite (x 2.0..3.6, 1.6 m breit) vom Boden bei z=+4.0 hinauf nach z=-2.0, "
              "Lucke in der Bruestung (z -2..-0.4) zum Dach.")
    info = store_house(m, 2.0, 2.0, 3.4, gap=(-2.0, -0.4), seed=2)
    st = m.group("Aussentreppe")
    start = (2.8, 0, 4.0)
    rise, run = 3.7, 6.0
    cc.stairs(st, start, rise, run, 1.6, color=STONE_L, rot=(0, 180, 0))
    # outer cheek wall following the stair
    cheek = [(0, 0), (run, 0), (run, rise + 0.7), (0.4, 0.7)]
    M = trs((3.75, 0, 4.0), (0, 180, 0))
    st.add(geo_prism(cheek), M @ trs((0, 0, 0), (0, -90, 0), (1, 1, 0.3)), STONE, 0.03)
    stair_ramp(m, "Aussentreppe", start, rise, run, 1.6, rot=(0, 180, 0))
    prism_collider(m, "Treppenwange", [(-zz, yy) for zz, yy in [(0, 0), (run, 0), (run, rise + 0.7), (0.4, 0.7)]],
                   (3.75, 0, 4.0), 0.3, rot=(0, -90, 0))
    inv = m.group("Kisten")
    crate(inv, (-1.0, 0, -0.9), 0.8, 10)
    crate(inv, (-1.0, 0.8, -0.95), 0.6, -15)
    crate(inv, (0.7, 0, -1.0), 0.7, 3)
    cc.box_collider(m, "Kisten", (-1.0, 0.7, -0.9), (0.85, 1.4, 0.85))
    m.anchors = {"door": [0, 0, info["door_z"]], "roof": [0, round(info["roof_y"], 3), 0], "stair_foot": [2.8, 0, 4.0],
                 "stair_top": [2.8, rise, -2.0]}
    return done(m)


# ====================================================================== stairs, props

@model(CAT)
def Harbor_Steps():
    m = Model("Harbor_Steps", CAT,
              "Freistehende Gelaendetreppe 3 m breit, steigt 2 m auf 4 m Lauf in +Z (8 Stufen 0.25/0.5 m), seitliche Wangen. "
              "Fuss bei z=0 (y=0), Austritt bei z=4 (y=2).")
    st = m.group("Stufen")
    cc.stairs(st, (0, 0, 0), 2.0, 4.0, 3.0, color=STONE_L)
    st.box((0, -0.4, 2.0), (3.0, 0.8, 4.0), STONE_D, bevel=0.03)                         # foundation in the terrain
    for sx in (-1, 1):
        cheek = [(0, -0.8), (4.0, -0.8), (4.0, 2.6), (3.6, 2.6), (0, 0.6), (0, -0.8)][:5]
        st.prism([(z, y) for z, y in cheek], (sx * 1.7, 0, 0), 0.4, STONE, rot=(0, -90, 0), bevel=0.03)
        st.box((sx * 1.7, 2.68, 3.8), (0.5, 0.16, 0.5), STONE_L, bevel=0.03)
    mg = m.group("Moos")
    for k, (x, y, z) in enumerate(((-1.2, 0.27, 0.3), (1.0, 1.02, 1.8), (-0.6, 1.52, 2.8))):
        moss(mg, (x, y, z), (0.7, 0.08, 0.35), seed=k)
    stair_ramp(m, "Treppe", (0, 0, 0), 2.0, 4.0, 3.0)
    for sx in (-1, 1):
        prism_collider(m, "Wange" + ("R" if sx > 0 else "L"), [(z, y) for z, y in [(0, -0.8), (4.0, -0.8), (4.0, 2.6), (3.6, 2.6), (0, 0.6)]],
                       (sx * 1.7, 0, 0), 0.4, rot=(0, -90, 0))
    m.anchors = {"foot": [0, 0, 0], "top": [0, 2.0, 4.0]}
    return done(m)


@model(CAT)
def Harbor_Bollard():
    m = Model("Harbor_Bollard", CAT, "Bronzepoller auf Steinfuss (0.85 m hoch). Pivot = Boden.")
    g = m.group("Poller")
    bollard(g, (0, 0, 0))
    cc.box_collider(m, "Poller", (0, 0.42, 0), (0.6, 0.85, 0.6))
    m.anchors = {"base": [0, 0, 0]}
    return done(m)


@model(CAT)
def Harbor_Crates():
    m = Model("Harbor_Crates", CAT, "Stapel alter Holzkisten mit Bronzebaendern und Amphore (ca. 1.8 x 1.5 m). Pivot = Boden.")
    g = m.group("Kisten")
    crate(g, (-0.45, 0, 0), 0.9, 6)
    crate(g, (0.5, 0, 0.1), 0.8, -12)
    crate(g, (-0.35, 0.9, 0.05), 0.65, 20)
    g.lathe([(0, 0), (0.16, 0), (0.26, 0.22), (0.2, 0.5), (0.09, 0.58), (0.11, 0.66), (0, 0.66)], (0.75, 0, -0.75), "ochre", n=8)
    cc.box_collider(m, "Kisten", (0, 0.45, 0.05), (1.8, 0.9, 0.95))
    cc.box_collider(m, "KisteOben", (-0.35, 1.22, 0.05), (0.7, 0.65, 0.7))
    m.anchors = {"base": [0, 0, 0]}
    return done(m)
