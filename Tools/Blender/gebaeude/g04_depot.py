"""g04 Roboterdepot (Building_Depot): 6 x 6 m robot depot with three open service bays facing the front.

Unity space, metres, +z = front. Drop-in replacement of the old model (Tools/Blender/buildings/models_buildings.py):
floor slab with its top at 0.1 m, four walls at x -2.85 / -0.95 / 0.95 / 2.85 from z -2.55 to 1.45 and a back wall at
z -2.75, all 3.8 m high under a 5 m deep roof (3.74 .. 4.1 m) that overhangs the bay mouths to z 2.0. Bays at x -1.9, 0, 1.9.
Console at (2.35, 0.1, 2.5) with the anchor "Bedienpult", level marks Stufe1..3 at (2.09 / 2.35 / 2.61, 0.75, 2.75), status
lamp at (-2.6, 4.55, 1.7) on the roof. The old collider boxes stay exactly as they were; top below 4.8 m.

Each bay: a turntable in the floor, a charging arm folded under the ceiling (old part name Ladearm, same pivot) with a
charging head on its elbow, a diagnosis bar that scans along the ceiling rails, a cable reel on the wall, a charging cabinet
on the back wall and a warning beacon above the bay mouth. Roof: two big fans, solar panels that follow the sun, a turning
radar, cable trays, a ladder on the left wall.

Rest pose = arms folded up, everything else idle. Robots drive into the bays from the front: the bays stay open.
"""
import math

from mathutils import Matrix, Vector

import pump_kit as P
from gebaeude_kit import Pen, X, Y, Z, bone_frame, cut_rect, trs
from g_hilfe_vtd import (ball, beacon, fan_unit, level_marks, moving, plan, plaque, screen_bars, side, status_lamp,  # noqa: F401
                         torus)

NAME = "Building_Depot"
DESCRIPTION = ("Roboterdepot 6 x 6 m: drei offene Wartungsbuchten mit Drehteller, Ladearm mit Ladekopf, Diagnosebalken, "
               "Kabeltrommel, Ladeschrank und Warnleuchte; Dach mit zwei Luefter, Solarpaneelen, Radar und Leiter; Pult mit "
               "Roboterhologramm. Bewegte Teile siehe moving.")
SIZE = 6.0
FOOTPRINT = (6.0, 6.0)
HEIGHT = 4.8
LEVELS = 3
PARTS = ()
NO_PORT = True
ANCHORS = ()
AO_REACH = 0.4

FL = 0.1                                    # floor top
CEIL, ROOF = 3.74, 4.1                      # underside and top of the roof slab
WALLS = (-2.85, -0.95, 0.95, 2.85)          # wall centres
ZB, ZF = -2.55, 1.45                        # inner face of the back wall, front end of the walls
BAYS = (-1.9, 0.0, 1.9)
ARM_Y, ARM_Z = 3.2, -2.3                    # pivot of the charging arms (old model)
TABLE_Z = -0.5                              # turntable centre
CONSOLE = (2.35, 2.5)


def half(i):
    """Wall thickness: outer walls 0.24, inner walls 0.2."""
    return 0.12 if i in (0, 3) else 0.1


def bay_edges(i):
    """Inner faces of the walls left and right of bay i."""
    return WALLS[i] + half(i), WALLS[i + 1] - half(i + 1)


CLEAR = tuple(
    (f"robot in bay {i}", (bx - 0.68, FL + 0.035, -2.4), (bx + 0.68, 2.1, 1.95), ()) for i, bx in enumerate(BAYS)
) + (
    ("apron in front of the bays", (-2.9, FL + 0.035, 2.05), (1.8, 2.2, 2.95), ()),
    ("player at the console", (1.95, FL + 0.035, 2.86), (2.75, 2.0, 3.0), ()),
)
UNCOVERED_OK = ("Roboterhologramm", "Hologrammring")

VIEWS = (
    ("vorne", (7.6, 4.2, 9.6), (0.0, 1.9, -0.2), 40, (2.6, 0, 3.6, 200)),
    ("hinten", (-7.8, 5.2, -8.2), (0.0, 2.2, -0.4), 40, (-3.6, 0, -3.4, 20)),
    ("links", (-9.6, 3.2, 2.2), (0.0, 2.0, -0.4), 40, None),
    ("dach", (4.6, 11.0, 6.0), (0.0, 3.6, -0.6), 42, None),
    ("bucht", (0.4, 1.9, 4.2), (0.0, 1.8, -1.4), 52, (0.0, FL, 0.6, 180)),
    ("decke", (1.0, 1.2, 1.4), (0.0, 3.3, -1.6), 56, None),
    ("pult", (1.4, 2.1, 4.4), (2.35, 1.1, 2.45), 46, None),
)
WORK_VIEWS = (
    ("vorne", (7.6, 4.2, 9.6), (0.0, 1.9, -0.2), 40, (2.6, 0, 3.6, 200)),
    ("bucht", (0.4, 1.9, 4.2), (0.0, 1.8, -1.4), 52, None),
)


# ------------------------------------------------------------------ floor
def floor(r):
    p = r.part("Boden")
    b, top = Pen(p), plan(p)
    top.plate(cut_rect(-2.98, 2.98, -2.98, 2.98, 0.1), 0.0, 0.045, "graphite", 0.015, lv=2)
    if r.lod == 2:
        top.plate(cut_rect(-2.95, 2.95, -2.95, 2.95, 0.08), 0.04, FL, "floor", 0, lv=2)
        return p
    # bay floors with the turntable pits
    for i, bx in enumerate(BAYS):
        x0, x1 = bay_edges(i)
        top.holed((x0, x1), (-2.55, 1.45), (0.04, FL), (bx, TABLE_Z), 0.72, "floor_dark", 48, lv=1)
        b.lathe((bx, 0.045, TABLE_Z), Y, [(0.72, 0), (0.72, 0.002), (0, 0.002)], "graphite_dark", 32, lv=1)
        b.ring((bx, FL, TABLE_Z), Y, 0.72, 0.78, -0.004, 0.006, "hazard", 48, 0, lv=0)
        for k in range(8):
            a = math.radians(k * 45 + 22.5)
            b.screw((bx + 0.75 * math.cos(a), FL + 0.006, TABLE_Z + 0.75 * math.sin(a)), Y, 0.014)
        # guide lines from the mouth to the table
        for s in (-1, 1):
            b.box((bx + s * 0.55, FL + 0.002, 0.9), (0.05, 0.004, 1.0), "glow_cyan", bevel=0, lv=0)
            b.box((bx + s * 0.55, FL + 0.002, -1.75), (0.05, 0.004, 0.9), "safety", bevel=0, lv=0)
        # hazard band across the mouth
        for k in range(8):
            u = x0 + 0.1 + k * (x1 - x0 - 0.2) / 7.5
            top.plate([(u, 1.55), (u + 0.09, 1.55), (u + 0.2, 1.7), (u + 0.11, 1.7)], FL, FL + 0.006, "hazard", 0, lv=0)
    # wall footings and the floor under the walls / back wall
    for i, x in enumerate(WALLS):
        b.box((x, 0.07, -0.55), (2 * half(i) + 0.02, 0.06, 4.0), "graphite", bevel=0.01, lv=1)
    b.box((0, 0.07, -2.75), (5.94, 0.06, 0.42), "graphite", bevel=0.01, lv=1)
    # apron in front of the bays: tiles, glow edge, drain grates
    xs = (-2.95, -1.95, -0.95, 0.05, 1.05, 2.05, 2.95)
    for x0, x1 in zip(xs, xs[1:]):
        for z0, z1 in ((1.45, 2.2), (2.2, 2.95)):
            verts, faces = P.K.geo_frustum((x1 - x0 - 0.02, z1 - z0 - 0.02), (x1 - x0 - 0.05, z1 - z0 - 0.05), 0.055)
            b.put((verts, faces), trs(((x0 + x1) / 2, 0.045, (z0 + z1) / 2)), "floor_light" if z0 > 2 else "floor", 0, lv=1)
    b.box((0, FL + 0.002, 2.96), (5.9, 0.004, 0.03), "glow_cyan", bevel=0, lv=0)
    for k in range(3):
        bx = BAYS[k]
        top.span((bx - 0.5, bx + 0.5), (2.12, 2.28), (FL - 0.004, FL + 0.003), "graphite_dark", 0, lv=0)
        for j in range(9):
            top.span((bx - 0.46 + j * 0.11, bx - 0.42 + j * 0.11), (2.14, 2.26), (FL, FL + 0.005), "iron", 0, lv=0)
    # bevelled edge strip with bolts around the slab
    for s in range(4):
        m = Matrix.Rotation(math.radians(90 * s), 4, 'Y')
        f = Pen(p, m @ bone_frame((0, 0, 2.98), X, Y, Z))
        f.span((-2.8, 2.8), (0.015, 0.035), (-0.004, 0.006), "safety", 0, lv=0)
        if s != 0:                                               # the front edge is covered by the apron tiles
            for u in range(-5, 6):
                f.screw((u * 0.5, 0.072, 0.0), Z, 0.014)
    return p


# ------------------------------------------------------------------ hall
def hall(r):
    p = r.part("Halle")
    b = Pen(p)
    lod2 = r.lod == 2
    # walls, back wall, roof slab
    for i, x in enumerate(WALLS):
        b.span((x - half(i), x + half(i)), (FL, CEIL), (ZB, ZF - (0 if lod2 else 0.12)), "hull", 0.02, lv=2)
    b.span((-2.97, 2.97), (FL, CEIL), (-2.95, ZB), "hull", 0.03, lv=2)
    b.span((-3.0, 3.0), (CEIL, ROOF), (-3.0, 2.0), "graphite", 0.04, lv=2)
    if lod2:
        b.hazard((0, 3.92, 2.003), (5.9, 0.28, 0.012), 18, lv=2)
        for i, x in enumerate(WALLS):
            b.tube((x, FL, ZF - 0.12), (x, CEIL, ZF - 0.12), half(i) + 0.02, "safety", 8, lv=2)
        top = plan(p, ROOF)                                      # parapet: carries the beacons and the lamp
        top.span((-3.0, 3.0), (1.88, 2.0), (0.0, 0.12), "hull_dark", 0, lv=2)
        for x in BAYS:
            b.box((x, ROOF + 0.17, 1.94), (0.2, 0.1, 0.12), "graphite", bevel=0, lv=2)
        b.box((-2.6, ROOF + 0.22, 1.7), (0.1, 0.44, 0.1), "graphite", bevel=0, lv=2)
        return p
    # roof edge: hazard fascia at the front, glow line under the overhang
    b.hazard((0, 3.92, 2.003), (5.9, 0.28, 0.012), 18, lv=2)
    b.box((0, CEIL - 0.012, 1.94), (5.8, 0.025, 0.06), "glow_cyan", bevel=0, lv=0)
    for s in (-1, 1):
        b.box((s * 2.99, 3.92, -0.5), (0.03, 0.3, 4.9), "safety", bevel=0.01, lv=1)
    b.box((0, 3.92, -2.99), (5.9, 0.3, 0.03), "safety", bevel=0.01, lv=1)
    # rounded orange pillars at the front ends of the walls with bumpers
    for i, x in enumerate(WALLS):
        zc = ZF - 0.12
        b.tube((x, FL, zc), (x, CEIL, zc), half(i) + 0.02, "safety", 20, lv=2)
        for yy in (0.4, 0.9):
            b.ring((x, yy, zc), Y, half(i) + 0.01, half(i) + 0.05, -0.05, 0.05, "graphite_dark", 20, lv=0)
        b.hazard((x, 0.65, zc + half(i) + 0.03), (2 * half(i) - 0.04, 0.16, 0.01), 3, lv=0)
        b.ring((x, 3.4, zc), Y, half(i) + 0.01, half(i) + 0.04, -0.03, 0.03, "glow_cyan", 20, 0, lv=0)
        b.lathe((x, FL, zc), Y, [(half(i) + 0.08, 0), (half(i) + 0.08, 0.05), (half(i) + 0.03, 0.08), (0, 0.08)], "graphite", 20, lv=1)
    # bay headers with numbers and roller shutter boxes (open)
    for i, bx in enumerate(BAYS):
        x0, x1 = bay_edges(i)
        b.span((x0, x1), (3.3, CEIL), (1.12, 1.45), "hull_shade", 0.02, lv=1)
        b.tube((x0, 3.48, 1.28), (x1, 3.48, 1.28), 0.12, "hull_dark", 20, lv=0)
        for x in (x0 + 0.04, x1 - 0.04):
            b.lathe((x, 3.48, 1.28), (1 if x < bx else -1, 0, 0), [(0.15, 0), (0.15, 0.03), (0, 0.03)], "graphite", 20, lv=0)
        f = Pen(p, bone_frame((0, 0, 1.45), X, Y, Z))
        plaque(f, (bx - 0.3, bx + 0.3), (3.5, 3.68), 0.0, "petrol", "glow_cyan", lv=0)
        for k in range(i + 1):
            f.lathe((bx - 0.07 * i + 0.14 * k, 3.4, 0.0), Z, [(0.03, 0), (0.03, 0.012), (0, 0.016)], "glow_amber", 10, lv=0)
        f.span((x0 + 0.05, x1 - 0.05), (3.3, 3.33), (0.0, 0.012), "glow_cyan", 0, lv=0)
    # ceiling: light panels and cable trays in every bay
    for i, bx in enumerate(BAYS):
        x0, x1 = bay_edges(i)
        for z0, z1 in ((-2.2, -1.4), (-1.1, -0.3), (0.0, 0.8)):
            b.span((bx - 0.25, bx + 0.25), (CEIL - 0.04, CEIL), (z0, z1), "graphite", 0.01, lv=0)
            b.span((bx - 0.2, bx + 0.2), (CEIL - 0.05, CEIL - 0.035), (z0 + 0.04, z1 - 0.04), "glow_mint", 0, lv=0)
        for x in (x0 + 0.12, x1 - 0.12):
            b.span((x - 0.07, x + 0.07), (CEIL - 0.06, CEIL), (-2.5, 1.1), "hull_dark", 0.005, lv=0)
            for k, c in enumerate(("hose", "safety", "sky")):
                b.tube((x - 0.04 + k * 0.04, CEIL - 0.075, -2.5), (x - 0.04 + k * 0.04, CEIL - 0.075, 1.1), 0.014, c, 6, lv=0)
        # rails of the diagnosis bar on both walls
        for x, s in ((x0, 1), (x1, -1)):
            b.span(sorted((x, x + s * 0.05)), (3.4, 3.5), (-2.3, 1.05), "graphite", 0.008, lv=0)
            b.span(sorted((x + s * 0.05, x + s * 0.06)), (3.43, 3.47), (-2.25, 1.0), "chrome", 0, lv=0)
    return p


def wall_details(r, p):
    """Panels, tool boards and signs on the bay faces of the walls, outside cladding, back wall outside, ladder."""
    for i, x in enumerate(WALLS):
        for s in (-1, 1):
            face = x + s * half(i)
            if (i == 0 and s < 0) or (i == 3 and s > 0):
                continue
            f = Pen(p, bone_frame((face, 0, 0), (0, 0, -s), Y, (s, 0, 0)))      # u = -s * z, w = into the bay
            uz = lambda z: -s * z  # noqa: E731
            u0, u1 = sorted((uz(ZB + 0.05), uz(ZF - 0.3)))
            f.panel((u0, u1), (FL, 0.5), (0.0, 0.015), "graphite_dark", lv=0)
            for z0, z1 in ((-2.5, -1.3), (-1.3, -0.1), (-0.1, 1.1)):
                a0, a1 = sorted((uz(z0), uz(z1)))
                f.panel((a0, a1), (0.5, 2.3), (0.0, 0.012), "hull_shade", 0.06, lv=0, rivets=True)
                f.panel((a0, a1), (2.3, 3.3), (0.0, 0.01), "hull", lv=0)
            f.span(sorted((uz(-2.5), uz(1.1))), (2.28, 2.32), (0.0, 0.02), "glow_cyan", 0, lv=0)
            f.span(sorted((uz(-2.5), uz(1.1))), (0.48, 0.52), (0.0, 0.02), "safety", 0, lv=0)
            # tool board with a few tools (shallow)
            a0, a1 = sorted((uz(0.0), uz(0.9)))
            f.span((a0, a1), (1.0, 1.7), (0.012, 0.03), "petrol", 0.006, lv=0)
            for k in range(5):
                u = a0 + 0.12 + k * (a1 - a0 - 0.24) / 4
                f.box((u, 1.42, 0.05), (0.04, 0.3, 0.03), ("chrome", "safety", "chrome", "hazard", "chrome")[k], bevel=0.008, lv=0)
                f.box((u, 1.6, 0.05), (0.09, 0.05, 0.03), "graphite", bevel=0.008, lv=0)
            for k in range(3):
                f.box((a0 + 0.2 + k * 0.25, 1.12, 0.05), (0.18, 0.1, 0.04), ("red", "hull", "leaf")[k], bevel=0.01, lv=0)
            plaque(f, sorted((uz(-0.9), uz(-0.3))), (2.5, 2.7), 0.012, "graphite", "glow_amber", lv=0)
    # outside of the outer walls
    for x, s in ((-2.97, -1), (2.97, 1)):
        f = Pen(p, bone_frame((x, 0, 0), (0, 0, -s), Y, (s, 0, 0)))
        uz = lambda z, s=s: -s * z  # noqa: E731
        for z0, z1 in ((-2.95, -1.6), (-1.6, -0.2), (-0.2, 1.33)):
            a0, a1 = sorted((uz(z0), uz(z1)))
            f.panel((a0, a1), (FL, 0.6), (0.0, 0.015), "graphite_dark", lv=0)
            f.panel((a0, a1), (0.6, 2.6), (0.0, 0.02), "hull_shade", 0.08, lv=0, rivets=True)
            f.panel((a0, a1), (2.6, CEIL), (0.0, 0.015), "hull", lv=0)
        a0, a1 = sorted((uz(-1.3), uz(-0.5)))
        f.louvre((a0, a1), (2.8, 3.4), (0.0, 0.05), 6)
        f.span(sorted((uz(-2.9), uz(1.3))), (2.58, 2.62), (0.0, 0.035), "glow_cyan", 0, lv=0)
        plaque(f, sorted((uz(0.0), uz(1.0))), (1.2, 1.5), 0.02, "petrol", "glow_cyan", lv=0)
        f.hazard((uz(0.5), 0.35, 0.02), (0.9, 0.14, 0.01), 5, lv=0)
    # service door on the right outer wall, robot emblem on the left one
    f = Pen(p, bone_frame((2.97, 0, 0), (0, 0, -1), Y, (1, 0, 0)))
    f.span((-0.05, 0.95), (FL, 2.3), (0.0, 0.03), "graphite", 0.01, lv=0)
    f.panel((0.0, 0.9), (FL + 0.02, 2.24), (0.0, 0.045), "safety", 0.12, "cd", lv=0)
    f.span((0.2, 0.7), (1.45, 1.95), (0.04, 0.05), "graphite_dark", 0.01, lv=0)
    f.span((0.24, 0.66), (1.49, 1.91), (0.045, 0.055), "glass", 0, lv=0)
    f.box((0.78, 1.1, 0.06), (0.04, 0.22, 0.03), "chrome", bevel=0.008, lv=0)
    f.span((0.1, 0.8), (0.3, 0.42), (0.04, 0.052), "hazard", 0, lv=0)
    f.span((-0.05, 0.95), (2.34, 2.4), (0.0, 0.05), "glow_cyan", 0, lv=0)
    g = Pen(p, bone_frame((-2.97, 1.6, -0.2), (0, 0, 1), Y, (-1, 0, 0)))
    g.plate(cut_rect(-0.45, 0.45, -0.38, 0.38, 0.14), 0.02, 0.04, "petrol", 0.01, lv=0)
    g.plate(cut_rect(-0.28, 0.28, -0.2, 0.18, 0.08), 0.04, 0.055, "hull", 0.008, lv=0)                # robot head
    for u in (-0.12, 0.12):
        g.lathe((u, 0.0, 0.055), Z, [(0.05, 0), (0.05, 0.006), (0, 0.008)], "glow_cyan", 12, lv=0)
    g.span((-0.1, 0.1), (-0.13, -0.1), (0.055, 0.06), "graphite_dark", 0, lv=0)
    g.span((-0.015, 0.015), (0.18, 0.3), (0.04, 0.05), "graphite", 0, lv=0)
    g.lathe((0, 0.31, 0.04), Z, [(0.035, 0), (0.035, 0.012), (0, 0.016)], "glow_amber", 10, lv=0)
    # back wall outside: panels, louvres, conduit
    f = Pen(p, bone_frame((0, 0, -2.95), (-1, 0, 0), Y, (0, 0, -1)))
    for u0, u1 in ((-2.9, -1.0), (-1.0, 1.0), (1.0, 2.9)):
        f.panel((u0, u1), (FL, 0.6), (0.0, 0.015), "graphite_dark", lv=0)
        f.panel((u0, u1), (0.6, 2.6), (0.0, 0.02), "hull_shade", 0.08, lv=0, rivets=True)
        f.panel((u0, u1), (2.6, CEIL), (0.0, 0.015), "hull", lv=0)
        f.louvre((u0 + 0.3, u1 - 0.3), (2.75, 3.45), (0.0, 0.05), 7)
    for k, c in enumerate(("safety", "hose", "sky")):
        f.hose([(-2.6, 0.2 + k * 0.07, 0.06), (2.6, 0.2 + k * 0.07, 0.06)], 0.03, c, 0.05, 8, lv=0)
    for u in (-2.2, -0.6, 0.6, 2.2):
        f.box((u, 0.27, 0.07), (0.08, 0.26, 0.1), "graphite", bevel=0.01, lv=0)
    plaque(f, (-0.6, 0.6), (1.3, 1.6), 0.02, "petrol", "glow_violet", lv=0)
    for u in (-1.9, 0.0, 1.9):                                  # vertical conduits from the cabinets to the roof
        for du, c in ((-0.08, "safety"), (0.08, "hose")):
            f.tube((u + du, 0.45, 0.06), (u + du, 3.6, 0.06), 0.035, c, 10, lv=0)
        for y in (0.9, 1.9, 2.9):
            f.box((u, y, 0.05), (0.32, 0.06, 0.06), "graphite", bevel=0.01, lv=0)
        f.lathe((u, 3.62, 0.04), Z, [(0.14, 0), (0.14, 0.06), (0.1, 0.08), (0, 0.08)], "graphite", 16, lv=0)
    # ladder on the left outer wall up to the roof
    b = Pen(p)
    for z in (-1.55, -1.05):
        b.tube((-3.04, FL, z), (-3.04, ROOF + 0.55, z), 0.022, "safety", 10, lv=1)
        for y in (0.6, 1.8, 3.0):
            b.box((-3.0, y, z), (0.08, 0.04, 0.04), "graphite", bevel=0, lv=0)
    for k in range(13):
        y = 0.4 + k * 0.29
        b.tube((-3.04, y, -1.55), (-3.04, y, -1.05), 0.016, "chrome", 8, lv=0)
    b.hose([(-3.04, ROOF + 0.55, -1.55), (-3.04, ROOF + 0.65, -1.4), (-2.8, ROOF + 0.55, -1.3), (-2.6, ROOF + 0.1, -1.3)], 0.022, "safety", 0.1, 6, lv=0)


# ------------------------------------------------------------------ bays
def bay(r, hall_part, i):
    bx = BAYS[i]
    x0, x1 = bay_edges(i)
    b = Pen(hall_part)
    # turntable
    tt = moving(r, f"Drehteller{i}", (bx, 0.05, TABLE_Z), hall_part, "Spin", Y, 20 if i != 1 else -20, "working",
                "turntable turns the robot for the service")
    q = Pen(tt)
    q.lathe((bx, 0.05, TABLE_Z), Y, [(0.7, 0), (0.7, 0.045), (0.69, 0.05), (0, 0.05)], "petrol", 48, lv=1)
    q.ring((bx, FL, TABLE_Z), Y, 0.6, 0.66, 0.0, 0.004, "glow_cyan", 48, 0, lv=0)
    q.ring((bx, FL, TABLE_Z), Y, 0.18, 0.22, 0.0, 0.004, "safety", 24, 0, lv=0)
    for k in range(12):
        a = k * 30
        m = q.sub(trs((bx, FL, TABLE_Z), (0, -a, 0)))
        m.box((0.4, 0.003, 0), (0.3, 0.006, 0.04), "floor_light", bevel=0, lv=0)
    for k in range(4):
        a = math.radians(k * 90 + 45)
        c = (bx + 0.5 * math.cos(a), FL, TABLE_Z + 0.5 * math.sin(a))
        q.lathe(c, Y, [(0.05, 0), (0.05, 0.015), (0.03, 0.03), (0, 0.03)], "hazard", 12, lv=0)
    q.screws((bx, FL, TABLE_Z), Y, 0.3, 8, 0.014)
    # charging cabinet on the back wall (shallow: stays within the wall's collider)
    f = Pen(hall_part, bone_frame((0, 0, ZB), X, Y, Z))
    f.span((bx - 0.6, bx + 0.6), (0.3, 2.35), (0.0, 0.06), "hull_dark", 0.02, lv=1)
    f.span((bx - 0.55, bx + 0.55), (1.75, 2.25), (0.06, 0.075), "graphite", 0.005, lv=0)
    f.span((bx - 0.5, bx + 0.5), (1.8, 2.2), (0.075, 0.08), "screen", 0, lv=0)
    screen_bars(f, bx - 0.45, 1.84, 0.08, 8, (("glow_cyan", "glow_mint"), ("glow_amber", "glow_cyan"), ("glow_violet", "glow_cyan"))[i], 0.07, 0.045, 0.3)
    for k in range(4):                                           # battery slots with charge lights
        u = bx - 0.42 + k * 0.28
        f.span((u - 0.11, u + 0.11), (0.55, 1.45), (0.06, 0.08), "graphite", 0.008, lv=0)
        f.span((u - 0.08, u + 0.08), (0.6, 1.4), (0.08, 0.1), ("safety", "teal", "safety", "teal")[k], 0.01, lv=0)
        for j in range(4):
            lit = j < (k + i) % 4 + 1
            f.span((u - 0.05, u + 0.05), (0.7 + j * 0.16, 0.8 + j * 0.16), (0.1, 0.106), "glow_green" if lit else "graphite_dark", 0, lv=0)
    for k, c in enumerate(("glow_green", "glow_amber", "red")):
        f.lathe((bx - 0.4 + k * 0.1, 1.6, 0.06), Z, [(0.03, 0), (0.03, 0.02), (0, 0.025)], c, 10, lv=0)
    f.hazard((bx, 0.4, 0.07), (1.1, 0.12, 0.01), 7, lv=0)
    # bracket of the charging arm under the ceiling
    b.span((bx - 0.2, bx + 0.2), (3.0, CEIL), (ZB, ARM_Z - 0.15), "graphite", 0.02, lv=1)
    b.span((bx - 0.17, bx + 0.17), (3.36, CEIL), (ARM_Z - 0.15, ARM_Z + 0.16), "graphite", 0.01, lv=1)
    for s in (-1, 1):
        b.span(sorted((bx + s * 0.11, bx + s * 0.15)), (3.02, 3.38), (ARM_Z - 0.16, ARM_Z + 0.16), "safety", 0.01, lv=1)
        b.lathe((bx + s * 0.15, ARM_Y, ARM_Z), (s, 0, 0), [(0.07, 0), (0.07, 0.02), (0.04, 0.03), (0, 0.03)], "chrome", 14, lv=0)
    # charging arm: folded under the ceiling, swings down while a robot charges
    arm = moving(r, f"Ladearm{i}", (bx, ARM_Y, ARM_Z), hall_part, "Turn", X, 22, "working", "charging arm swings down onto the robot")
    q = Pen(arm)
    q.tube((bx - 0.105, ARM_Y, ARM_Z), (bx + 0.105, ARM_Y, ARM_Z), 0.13, "hull_dark", 20, lv=1)
    ez = -0.9
    q.span((bx - 0.07, bx + 0.07), (ARM_Y - 0.08, ARM_Y + 0.08), (ARM_Z + 0.08, ez - 0.1), "hull", 0.03, lv=2)
    q.span((bx - 0.075, bx + 0.075), (ARM_Y + 0.02, ARM_Y + 0.05), (ARM_Z + 0.2, ez - 0.14), "safety", 0.005, lv=0)
    for s in (-1, 1):
        q.span(sorted((bx + s * 0.07, bx + s * 0.1)), (ARM_Y - 0.09, ARM_Y + 0.09), (ez - 0.12, ez + 0.12), "graphite", 0.01, lv=1)
    q.hose([(bx + 0.08, ARM_Y + 0.02, ARM_Z + 0.1), (bx + 0.09, ARM_Y + 0.03, -1.5), (bx + 0.12, ARM_Y - 0.02, ez - 0.02)], 0.018, "hose", 0.06, 6, lv=0)
    for zz in (-1.75, -1.25):
        q.box((bx, ARM_Y - 0.1, zz), (0.1, 0.04, 0.3), "graphite_dark", bevel=0.008, lv=0)
        q.box((bx, ARM_Y - 0.12, zz), (0.06, 0.01, 0.2), "glow_cyan", bevel=0, lv=0)
    head = moving(r, f"Ladekopf{i}", (bx, ARM_Y, ez), arm, "Turn", X, -22, "working", "charging head stays upright while the arm swings")
    q = Pen(head)
    q.tube((bx - 0.068, ARM_Y, ez), (bx + 0.068, ARM_Y, ez), 0.075, "chrome", 16, lv=1)
    q.span((bx - 0.05, bx + 0.05), (2.84, ARM_Y - 0.05), (ez - 0.05, ez + 0.05), "hull_shade", 0.015, lv=1)
    q.lathe((bx, 2.84, ez), (0, -1, 0), [(0.1, 0), (0.12, 0.04), (0.12, 0.12), (0.09, 0.16), (0.05, 0.16), (0.05, 0.2), (0, 0.2)], "safety", 20, lv=2)
    q.ring((bx, 2.74, ez), Y, 0.1, 0.125, -0.012, 0.012, "glow_cyan", 20, 0, lv=0)
    q.lathe((bx, 2.64, ez), (0, -1, 0), [(0.035, 0), (0.035, 0.03), (0, 0.04)], "glow_cyan", 12, lv=0)
    for k in range(3):
        a = math.radians(k * 120 + 30)
        q.tube((bx + 0.07 * math.cos(a), 2.67, ez + 0.07 * math.sin(a)), (bx + 0.07 * math.cos(a), 2.6, ez + 0.07 * math.sin(a)), 0.012, "chrome", 6, lv=0)
    # diagnosis bar running along the ceiling rails
    w = (x0 + 0.062, x1 - 0.062)
    bar = moving(r, f"Scanbalken{i}", (bx, 3.45, -0.6), hall_part, "Slide", Z, 0.9, "swing", "diagnosis bar scans the robot from front to back")
    q = Pen(bar)
    q.span(w, (3.4, 3.5), (-0.68, -0.52), "hull", 0.02, lv=1)
    q.span((w[0] + 0.05, w[1] - 0.05), (3.37, 3.4), (-0.64, -0.56), "graphite", 0.005, lv=0)
    q.span((w[0] + 0.08, w[1] - 0.08), (3.355, 3.37), (-0.62, -0.58), "glow_violet", 0, lv=0)
    for x in w:
        q.span((x + 0.002, x + 0.07) if x < bx else (x - 0.07, x - 0.002), (3.39, 3.51), (-0.72, -0.48), "safety", 0.01, lv=0)
    q.span((bx - 0.12, bx + 0.12), (3.5, 3.56), (-0.66, -0.54), "graphite", 0.01, lv=0)
    # cable reel on the right wall of the bay
    rx = x1
    Pen(hall_part).lathe((rx, 1.35, -1.85), (-1, 0, 0), [(0.08, 0), (0.08, 0.02), (0.05, 0.03), (0, 0.03)], "graphite", 14, lv=0)
    reel = moving(r, f"Kabeltrommel{i}", (rx - 0.035, 1.35, -1.85), hall_part, "Spin", (-1, 0, 0), 90, "working", "cable reel pays out the charging cable")
    q = Pen(reel)
    q.lathe((rx - 0.035, 1.35, -1.85), (-1, 0, 0), [(0.05, 0), (0.24, 0), (0.24, 0.012), (0.1, 0.014), (0.1, 0.086), (0.24, 0.088), (0.24, 0.1), (0.05, 0.1), (0, 0.1)], "safety", 28, lv=1)
    for k in range(4):
        q.ring((rx - 0.045 - k * 0.018, 1.35, -1.85), (-1, 0, 0), 0.1, 0.12 + 0.004 * (k % 2), -0.008, 0.008, "hose", 20, 0, lv=0)
    for k in range(3):
        a = math.radians(k * 120)
        q.box((rx - 0.135, 1.35 + 0.17 * math.cos(a), -1.85 + 0.17 * math.sin(a)), (0.006, 0.06, 0.06), "graphite", bevel=0, lv=0)
    # warning beacon on the roof edge above the bay mouth
    beacon(r, hall_part, f"Warnleuchte{i}", (bx, ROOF + 0.12, 1.94), "working", 220, "glow_amber")


# ------------------------------------------------------------------ roof
def roof(r, hall_part):
    b = Pen(hall_part)
    top = plan(hall_part, ROOF)
    # parapet and deck
    for z0, z1 in ((-3.0, -2.88), (1.88, 2.0)):
        top.span((-3.0, 3.0), (z0, z1), (0.0, 0.12), "hull_dark", 0.02, lv=1)
    for x0, x1 in ((-3.0, -2.88), (2.88, 3.0)):
        top.span((x0, x1), (-2.88, 1.88), (0.0, 0.12), "hull_dark", 0.02, lv=1)
    for k in range(6):
        for j in range(5):
            x, z = -2.4 + k * 0.96, -2.4 + j * 0.96
            top.span((x - 0.46, x + 0.46), (z - 0.46, z + 0.46), (0.0, 0.015), "floor_dark" if (k, j) in ((2, 4), (3, 4), (2, 3), (3, 3)) else "floor", 0.004, lv=0)
    # two fans in raised housings
    for i, (x, z) in enumerate(((-1.6, -1.7), (0.3, -1.7))):
        b.lathe((x, ROOF, z), Y, [(0.62, 0), (0.62, 0.18), (0.58, 0.22), (0.52, 0.22), (0.52, 0.05), (0.0, 0.05)], "hull", 40, lv=2)
        torus(b, (x, ROOF + 0.22, z), Y, 0.56, 0.025, "safety", 48, 6, lv=0)
        fan_unit(r, hall_part, f"Luefter{i}", (x, ROOF + 0.12, z), (0, 1, 0), 0.46, 7, "power", 200 + 40 * i, 0.1, "roof fan")
        for k in range(6):
            a = math.radians(k * 60)
            b.box((x + 0.6 * math.cos(a), ROOF + 0.09, z + 0.6 * math.sin(a)), (0.06, 0.16, 0.06), "graphite", rot=(0, -k * 60, 0), bevel=0.01, lv=0)
    # cable tray from the fans to the solar field
    top.span((-1.0, -0.9), (-1.6, 1.3), (0.015, 0.08), "graphite", 0.005, lv=0)
    for k, c in enumerate(("hose", "safety", "sky")):
        b.tube((-0.98 + k * 0.03, ROOF + 0.095, -1.55), (-0.98 + k * 0.03, ROOF + 0.095, 1.25), 0.012, c, 6, lv=0)
    # solar panels on a common axle (they follow the sun)
    for i, x in enumerate((-0.2, 1.3)):
        for s in (-1, 1):
            b.box((x + s * 0.62, ROOF + 0.18, 0.6), (0.06, 0.36, 0.12), "graphite", bevel=0.01, lv=2)
        b.tube((x - 0.65, ROOF + 0.36, 0.6), (x + 0.65, ROOF + 0.36, 0.6), 0.03, "chrome", 10, lv=0)
        sp = moving(r, f"Solarpaneel{i}", (x, ROOF + 0.36, 0.6), hall_part, "Turn", X, 12, "swing", "solar panel follows the sun")
        q = Pen(sp, trs((x, ROOF + 0.36, 0.6), (-20, 0, 0)))
        q.box((0, 0.045, 0), (1.1, 0.04, 0.9), "graphite", bevel=0.015, lv=2)
        q.box((0, 0.068, 0), (1.04, 0.008, 0.84), "navy", bevel=0, lv=0)
        for k in range(1, 4):
            q.box((-0.52 + k * 0.26, 0.074, 0), (0.012, 0.006, 0.84), "chrome", bevel=0, lv=0)
        for k in range(1, 3):
            q.box((0, 0.074, -0.42 + k * 0.28), (1.04, 0.006, 0.012), "chrome", bevel=0, lv=0)
        q.box((0, 0.0, 0), (0.2, 0.06, 0.12), "safety", bevel=0.01, lv=0)
    # radar on the back right
    rx, rz = 2.2, -2.2
    b.lathe((rx, ROOF, rz), Y, [(0.2, 0), (0.2, 0.06), (0.12, 0.1), (0.08, 0.1), (0.08, 0.45), (0, 0.45)], "hull_dark", 20, lv=1)
    b.ring((rx, ROOF + 0.3, rz), Y, 0.07, 0.1, 0, 0.04, "safety", 16, lv=0)
    rad = moving(r, "Antenne", (rx, ROOF + 0.45, rz), hall_part, "Spin", Y, 50, "power", "radar of the depot turns")
    q = Pen(rad)
    q.tube((rx, ROOF + 0.45, rz), (rx, ROOF + 0.55, rz), 0.06, "safety", 14, lv=1)
    m = q.sub(Matrix.Translation((rx, ROOF + 0.6, rz)))
    m.box((0, 0, 0), (0.9, 0.1, 0.1), "hull", bevel=0.03, lv=1)
    m.box((0, 0, 0.052), (0.8, 0.05, 0.006), "glow_cyan", bevel=0, lv=0)
    for s in (-1, 1):
        m.box((s * 0.47, 0, 0), (0.06, 0.13, 0.13), "graphite", bevel=0.015, lv=0)
    # battery pack and junction box on the roof
    for k in range(3):
        top.span((1.3 + k * 0.4, 1.62 + k * 0.4), (-1.2, -0.6), (0.0, 0.32), ("teal", "hull", "teal")[k], 0.03, lv=1)
        top.span((1.36 + k * 0.4, 1.56 + k * 0.4), (-1.21, -1.19), (0.1, 0.26), "glow_green", 0, lv=0)
    # status lamp on a bracket at the front left corner
    status_lamp(r, hall_part, (-2.6, 4.55, 1.7), post_from=ROOF)
    b.box((-2.6, ROOF + 0.04, 1.7), (0.3, 0.08, 0.3), "graphite", bevel=0.02, lv=1)


# ------------------------------------------------------------------ console
def console(r):
    p = r.part("Pult")
    x0, zc = CONSOLE
    f = side(p, x0, False)
    zb, zf = 2.22, 2.72
    body = [(zb + 0.02, FL), (zf - 0.02, FL), (zf - 0.02, 0.22), (zf - 0.04, 0.98), (zf - 0.1, 1.06), (zb + 0.12, 1.34), (zb + 0.04, 1.34), (zb + 0.02, 1.22)]
    f.plate(body, -0.4, 0.4, "hull", 0.025, lv=2)
    cheek = [(zb - 0.02, FL), (zf + 0.02, FL), (zf + 0.02, 1.0), (zf - 0.06, 1.1), (zb + 0.12, 1.4), (zb - 0.02, 1.4)]
    for s in (-1, 1):
        f.plate(cheek, *sorted((s * 0.38, s * 0.45)), "safety", 0.02, lv=1)
        f.plate([(zb, FL), (zf, FL), (zf, 0.22), (zb, 0.22)], *sorted((s * 0.37, s * 0.455)), "graphite_dark", 0.01, lv=1)
    fr = Pen(p, bone_frame((x0, 0, zf - 0.02), X, Y, Z))
    fr.panel((-0.37, 0.37), (0.24, 0.62), (-0.01, 0.012), "petrol", 0.05, bevel=0.006, lv=0)
    fr.span((-0.37, 0.37), (FL, 0.22), (-0.05, -0.02), "graphite_dark", 0, lv=0)
    fr.louvre((-0.3, 0.3), (0.3, 0.56), (0.0, 0.02), 5)
    level_marks(r, p, (x0, 0.75, 2.75), 0.26)
    # desk with the service list, buttons and a joystick
    up = Vector((0, 0.28, -0.44)).normalized()
    n = Vector(X).cross(up)
    n = n if n.y > 0 else -n
    d = Pen(p, bone_frame((x0, 1.2, 2.44), X, up, n))
    d.span((-0.39, 0.39), (-0.27, 0.27), (-0.005, 0.012), "graphite", 0.005, lv=1)
    d.span((-0.33, 0.13), (-0.2, 0.2), (0.01, 0.026), "graphite_dark", 0.005, lv=0)
    d.span((-0.31, 0.11), (-0.18, 0.18), (0.024, 0.032), "screen", 0, lv=0)
    for k in range(4):                                           # service list: robot rows with charge bars
        v = 0.12 - k * 0.09
        d.span((-0.28, -0.22), (v - 0.025, v + 0.025), (0.031, 0.036), ("glow_cyan", "glow_amber", "glow_cyan", "glow_violet")[k], 0, lv=0)
        d.span((-0.18, -0.18 + 0.06 * (k + 2)), (v - 0.015, v + 0.015), (0.031, 0.036), "glow_green", 0, lv=0)
    for k in range(6):
        d.box((0.2 + (k % 2) * 0.1, 0.15 - (k // 2) * 0.09, 0.02), (0.07, 0.06, 0.03), ("safety", "petrol", "hull", "red", "hazard", "hull")[k], bevel=0.006, lv=0)
    d.tube((0.3, -0.18, 0.01), (0.3, -0.18, 0.04), 0.035, "graphite", 12, lv=0)
    d.tube((0.3, -0.18, 0.04), (0.3, -0.18, 0.12), 0.012, "chrome", 6, lv=0)
    ball(d, (0.3, -0.18, 0.135), 0.028, "safety", 10, lv=0)
    # hologram of a robot above the projector at the back of the desk
    hx, hz = x0, 2.32
    pb = Pen(p)
    pb.lathe((hx, 1.34, hz), Y, [(0.17, -0.04), (0.18, 0.02), (0.14, 0.07), (0, 0.07)], "graphite", 24, lv=1)
    pb.ring((hx, 1.34, hz), Y, 0.1, 0.14, 0.05, 0.08, "glow_cyan", 24, 0, lv=0)
    ring = moving(r, "Hologrammring", (hx, 1.5, hz), p, "Spin", Y, -45, "power", "light ring turns around the robot hologram")
    q = Pen(ring)
    q.ring((hx, 1.5, hz), Y, 0.2, 0.21, -0.004, 0.004, "glow_cyan", 40, 0, lv=1)
    for k in range(8):
        a = math.radians(k * 45)
        q.box((hx + 0.225 * math.cos(a), 1.5, hz + 0.225 * math.sin(a)), (0.03, 0.008, 0.03), "glow_cyan", bevel=0, lv=0)
    holo = moving(r, "Roboterhologramm", (hx, 1.48, hz), p, "Spin", Y, 25, "power", "hologram of the robot in service turns")
    q = Pen(holo)
    q.box((hx, 1.6, hz), (0.16, 0.12, 0.12), "glow_mint", bevel=0.02, lv=1)                   # body
    q.box((hx, 1.71, hz + 0.01), (0.1, 0.07, 0.08), "glow_cyan", bevel=0.015, lv=0)           # head
    ball(q, (hx + 0.025, 1.72, hz + 0.05), 0.012, "glow_amber", 8, lv=0)
    ball(q, (hx - 0.025, 1.72, hz + 0.05), 0.012, "glow_amber", 8, lv=0)
    for s in (-1, 1):
        q.box((hx + s * 0.11, 1.6, hz), (0.04, 0.1, 0.05), "glow_cyan", bevel=0.01, lv=0)      # arms
        q.box((hx + s * 0.05, 1.51, hz), (0.05, 0.07, 0.06), "glow_cyan", bevel=0.01, lv=0)    # legs
    q.tube((hx, 1.75, hz), (hx, 1.81, hz), 0.005, "glow_amber", 6, lv=0)
    ball(q, (hx, 1.82, hz), 0.014, "glow_amber", 8, lv=0)
    r.anchor("Bedienpult", (x0, FL, zc), p)
    return p


def build(r):
    floor(r)
    h = hall(r)
    if r.lod < 2:
        wall_details(r, h)
    for i in range(3):
        bay(r, h, i)
    roof(r, h)
    console(r)
    colliders(r)


def colliders(r):
    # the old proxies, unchanged
    r.collider("Boden", (0, -0.2, 0), (6.0, 0.6, 6.0))
    r.collider("Dach", (0, 3.92, -0.5), (6.0, 0.36, 5.0))
    r.collider("Pult", (2.35, 0.75, 2.5), (0.9, 1.3, 0.6))
    r.collider("Rueckwand", (0, 1.9, -2.75), (5.9, 3.8, 0.4))
    for i, x in enumerate(WALLS):
        r.collider(f"Wand{i}", (x, 1.9, -0.55), (0.3, 3.8, 4.0))


# Working picture: arms down, tables and reels turning, the bars scanning (gebaeude_kit: MOTION TABLE).
WORK = {"power": 1, "working": 1, "door": 1, "gate": 0, "progress": 0.5, "swing": 0.8}
WORK_SECONDS = 2.0
