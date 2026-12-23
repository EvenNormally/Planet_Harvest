"""g04 Roboterdepot (Building_Depot): 6 x 6 m service hall for the mining robots, three open bays facing the front.

Unity space, metres, +z = front. The depot raises the number of robots a crew may run and "works" as long as robots are out: the
hall gets their spares, batteries and tools ready. Floor top at 0.1 m, walls at x -2.85 / -0.95 / 0.95 / 2.85, back wall at
z -2.75, roof plate at 4.08 m over the whole hall with a canopy to z 2.0; console at (2.35, 0.1, 2.5).

Silhouette   steel portal frame: I section posts, girders that carry the canopy on slanted struts, a deep front beam with the bay
             numbers, on the roof two big fans, a smoke vent with flaps, solar panels, a turning dish and the status lamp.
Materials    bare steel (steel_light, steel_mid, steel_deep), cast iron (graphite); orange for the canopy edge, moving parts and warnings;
             cyan = operating light; the robot hologram is mint.

Moving parts (signal of BuildingRig)
  Door    Rolltor{bay}_0..2 grille gate of three telescoping leaves: rises into the front beam for a player nearby;
          Pultklappe cover of the console
  Work    Drehteller* turntables; Ladearm* with Ladekopf* come down from the ceiling (charging plug, tool revolver, inspection head);
          Kabeltrommel*; Warnleuchte*; Dockklammer* let go of the service drones; Dachklappe* smoke vent opens
  Reach   Scanbalken* scan gantries under the ceiling; Dockroboter* service drones hover in their docks, Dockauge* look around;
          Solarpaneel* follow the light
  Power   Luefter*, Antenne, Hologrammring, Roboterhologramm

Rest pose = gates down, arms folded under the ceiling, drones clamped.
"""
import math

from mathutils import Matrix, Vector

from g04_formen import (Form, X, Y, Z, back, beacon, bone_frame, cut_rect, fan, front, lamp, level_marks, move, pen, plan, side)

NAME = "Building_Depot"
DESCRIPTION = ("Roboterdepot 6 x 6 m: Stahlhalle mit drei Wartungsbuchten; Gittertore, Drehteller, Deckenarme mit Ladestecker, "
               "Werkzeugrevolver und Pruefkopf, Scanbalken, Kabeltrommeln, angedockte Servicedrohnen; Dach mit Lueftern, Rauchklappen, "
               "Solarpaneelen und Antenne; Pult mit Roboterhologramm. Bewegte Teile siehe moving.")
SIZE = 6.0
FOOTPRINT = (6.0, 6.0)
HEIGHT = 4.8
LEVELS = 3
PARTS = ()
NO_PORT = True
ANCHORS = ()
AO_REACH = 0.4
BUDGET = (50000, 17500, 4000)

FL = 0.1                                    # floor top
CEIL, PLATE, ROOF = 3.74, 3.97, 4.08        # underside of the roof, underside and top of the roof plate
WALLS = (-2.85, -0.95, 0.95, 2.85)          # wall centres
BAYS = (-1.9, 0.0, 1.9)
POSTS = (1.38, 0.1, -1.2, -2.42)            # z of the posts in the side walls
ARM_Y, ARM_Z, ELBOW = 3.2, -2.3, -0.9       # hinge and elbow of the ceiling arms
TABLE_Z = -0.5                              # turntable centre
GATE = ((1.18, 1.75), (0.66, 1.23), (0.14, 0.71))      # y range of the three gate leaves
LIFT, STEP = 2.2, 0.52                     # way of the upper leaf, further way of each lower leaf
DOCK_Y, DOCK_Z = 1.6, -2.585                # service drone
LAMP = (-2.6, 4.55, 1.7)
CONSOLE = (2.35, 2.5)
GATES = tuple(f"Rolltor{i}_{k}" for i in range(3) for k in range(3))

CLEAR = tuple(
    (f"way into bay {i}", (bx - 0.68, FL + 0.035, -2.4), (bx + 0.68, 2.1, 1.95), GATES) for i, bx in enumerate(BAYS)
) + (
    ("apron in front of the bays", (-2.9, FL + 0.035, 2.05), (1.8, 2.2, 2.95), ()),
    ("player at the console", (1.95, FL + 0.035, 2.86), (2.75, 2.0, 3.0), ()),
)
UNCOVERED_OK = ("Roboterhologramm", "Hologrammring", "Pultklappe") + GATES

VIEWS = (
    ("vorne", (7.4, 4.4, 9.4), (0.0, 1.9, -0.2), 40, (2.6, 0, 3.6, 200)),
    ("vorne2", (-7.0, 3.0, 9.0), (0.0, 1.9, -0.2), 40, None),
    ("hinten", (-7.8, 5.2, -8.2), (0.0, 2.2, -0.4), 40, (-3.6, 0, -3.4, 20)),
    ("rechts", (9.4, 3.4, -4.4), (0.0, 2.0, -0.4), 40, None),
    ("dach", (4.6, 11.0, 6.0), (0.0, 3.6, -0.6), 42, None),
    ("pult", (1.4, 2.1, 4.4), (2.35, 1.1, 2.45), 46, None),
)
WORK_VIEWS = (
    ("vorne", (7.4, 4.4, 9.4), (0.0, 1.9, -0.2), 40, (2.6, 0, 3.6, 200)),
    ("bucht", (0.4, 1.9, 4.2), (0.0, 1.8, -1.4), 52, (0.0, FL, 0.6, 180)),
    ("decke", (0.45, 1.3, 1.1), (0.0, 3.0, -1.5), 60, None),
    ("dock", (-1.6, 1.8, -0.6), (-1.9, 1.5, -2.6), 56, None),
    ("dach", (4.6, 9.0, 4.0), (0.0, 3.8, -0.8), 42, None),
    ("pult", (1.4, 2.1, 4.4), (2.35, 1.1, 2.45), 46, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.7, "fill": 0}
WORK_SECONDS = 0.35

AUDIT_GROUPS = (
    {"name": "Betrieb", "poses": tuple(
        dict(name=f"Tor {d} Schwung {s} {t} s", signals={"power": 1, "working": w, "door": d, "swing": s}, seconds=t)
        for d, s, t, w in ((0, 0, 0.3, 1), (0.5, -1, 0.8, 1), (1, 1, 1.4, 1), (1, -1, 2.2, 1), (0, 1, 2.9, 0.5), (1, 0.5, 3.7, 1)))},
)


def half(i):
    """Half the depth of the posts: outer walls 0.24 m, inner walls 0.2 m."""
    return 0.12 if i in (0, 3) else 0.1


# ------------------------------------------------------------------ floor
def floor(r):
    p = r.part("Boden")
    q = plan(p)
    q.plate(cut_rect(-2.98, 2.98, -2.98, 2.98, 0.14), 0.0, 0.055, "graphite_dark", 0.015, lv=2)
    for i, bx in enumerate(BAYS):
        if r.lod < 2:
            q.holed((bx - 0.79, bx + 0.79), (-2.5, 1.47), (0.045, FL), (bx, TABLE_Z), 0.725, "steel_deep", 40, lv=1)
        else:
            q.span((bx - 0.79, bx + 0.79), (-2.5, 1.47), (0.045, FL), "steel_deep", lv=2)
        for s in (-1, 1):                                       # guide lights towards the turntable, wheel tracks
            q.span(sorted((bx + s * 0.6, bx + s * 0.64)), (0.35, 1.36), (FL - 0.006, FL + 0.01), "glow_cyan", lv=1)
            q.span(sorted((bx + s * 0.6, bx + s * 0.64)), (-2.3, -1.36), (FL - 0.006, FL + 0.01), "safety")
        for k in range(3):
            q.chevron((bx, 0.62 + k * 0.24), 0.13, (FL - 0.005, FL + 0.008), "hazard" if k == 0 else "steel_light", down=True)
        for sx in (-1, 1):
            for z in (-2.42, 1.4):
                q.solid((bx + sx * 0.72, z, FL - 0.006), Z, [(0.022, 0), (0.022, 0.012), (0.014, 0.018)], "iron", 6)
    # apron: plates with a drain in between and a warning line in front of the gates
    edges = (-2.9, -1.0, 0.94, 2.9)
    for a, b in zip(edges, edges[1:]):
        q.plate(cut_rect(a + 0.012, b - 0.012, 1.93, 2.9, 0.06), 0.045, FL, "steel_deep", 0.006, lv=2)
        if b < 2:
            for k in range(3):
                q.span((a + 0.25, b - 0.25), (2.2 + k * 0.17, 2.225 + k * 0.17), (FL - 0.006, FL + 0.007), "steel_mid")
    q.span((-2.9, 2.9), (1.53, 1.9), (0.045, FL - 0.006), "graphite", lv=1)
    for i, bx in enumerate(BAYS):
        q.warn((bx - 0.74, bx + 0.74), (1.58, 1.7), FL - 0.006, 11)
        q.span((bx - 0.7, bx + 0.7), (1.745, 1.865), (0.08, FL + 0.002), "graphite_dark", lv=0)
        for k in range(18):
            q.span((bx - 0.68 + k * 0.077, bx - 0.644 + k * 0.077), (1.755, 1.855), (FL - 0.006, FL + 0.01), "steel_mid")
    f = front(p, 2.98)
    f.light((-2.6, -0.2), (0.016, 0.034), 0.0, rim=0.008, lv=1, glow_lv=1)
    f.light((0.2, 2.6), (0.016, 0.034), 0.0, rim=0.008, lv=1, glow_lv=1)
    return p


def turntables(r, h):
    for i, bx in enumerate(BAYS):
        t = move(r, f"Drehteller{i}", (bx, 0.05, TABLE_Z), h, "Spin", Y, 20 if i != 1 else -20, "working", "turntable in the floor of the bay", 1)
        b = pen(t)
        b.solid((bx, 0.066, TABLE_Z), Y, [(0.7, 0), (0.7, 0.03), (0.69, 0.038)], "graphite", 40, lv=1)
        b.shell((bx, 0.066, TABLE_Z), Y, [(0.62, 0.03), (0.665, 0.03), (0.665, 0.048), (0.62, 0.048)], "safety", 40, lv=1)
        b.solid((bx, 0.066, TABLE_Z), Y, [(0.16, 0.03), (0.16, 0.05), (0.14, 0.056)], "steel_mid", 16, lv=1)
        b.solid((bx, 0.066, TABLE_Z), Y, [(0.06, 0.05), (0.06, 0.062)], "glow_cyan", 12, lv=1)
        for k in range(8):
            f = Form(t, Matrix.Translation((bx, 0.066, TABLE_Z)) @ Matrix.Rotation(math.radians(45 * k), 4, 'Y'))
            f.span((0.2, 0.59), (0.032, 0.049), (-0.035, 0.035), "steel_mid", lv=1 if k % 2 == 0 else 0)
            f.span((0.3, 0.42), (0.045, 0.055), (-0.02, 0.02), "steel_deep")
            g = f.sub(Matrix.Rotation(math.radians(22.5), 4, 'Y'))
            g.span((0.3, 0.55), (0.032, 0.046), (-0.012, 0.012), "steel_light")


# ------------------------------------------------------------------ hall
def post(b, a, c, h, w, up):
    """Upright of the frame: I section, on level 2 a plain bar."""
    if b.lod < 2:
        b.girder(a, c, h, w, "graphite", up=up, lv=1)
    else:
        b.strut(a, c, w, h, "graphite", up=up, lv=2)


def side_walls(r, p):
    b = pen(p)
    for i, x in enumerate(WALLS):
        h = half(i)
        b.box((x, 0.145, -0.5), (2 * h + 0.04, 0.21, 4.0), "graphite", bevel=0.012, lv=2)
        b.box((x, 3.64, -0.29), (2 * h + 0.04, 0.23, 4.4), "graphite", bevel=0.012, lv=2)       # carries the canopy
        for z in POSTS:
            post(b, (x, 0.2, z), (x, 3.6, z), 2 * h, 0.18, X)
        b.strut((x, 2.78, 1.42), (x, 3.58, 1.84), 0.09, 0.09, "safety", up=X, lv=2)
        b.box((x, 2.8, 1.44), (0.13, 0.2, 0.09), "graphite", bevel=0.008, lv=1)
        for z0, z1 in zip(POSTS[1:], POSTS):
            b.span((x - 0.045, x + 0.045), (0.22, 3.57), (z0 + 0.02, z1 - 0.02), "steel_mid", lv=2)
        b.span((x - 0.052, x + 0.052), (0.21, 3.56), (-2.62, -2.43), "steel_deep", lv=2)            # joint to the back wall
        for s in (-1, 1):
            outside = (i == 0 and s < 0) or (i == 3 and s > 0)
            f = side(p, x, s)
            for j, (z0, z1) in enumerate(zip(POSTS[1:], POSTS)):
                u0, u1 = z0 + 0.12, z1 - 0.12
                if not (outside and j == 1):
                    door = i == 3 and outside and j == 2         # the service door stands there
                    if not door:
                        f.plate(cut_rect(u0, u1, 0.31, 1.0, 0.05), 0.038, 0.066, "steel_mid" if outside else "steel_light", 0.006, lv=1)
                    f.plate(cut_rect(u0, u1, 2.24, 3.44, 0.05), 0.038, 0.062, "steel_mid" if outside else "steel_light", 0.006, lv=1)
                    for u in (u0 + 0.07, u1 - 0.07):
                        for v in (2.31, 3.37) if door else (0.38, 0.93, 2.31, 3.37):
                            f.screw((u, v, 0.066 if v < 1 else 0.062), Z, 0.014)
                # stiffening rib between the plates
                if outside and j == 1:                          # the cross brace runs there
                    continue
                f.span((z0 + 0.04, z1 - 0.04), (2.1, 2.17), (0.03, h - 0.045), "graphite", lv=1)
                f.span((z0 + 0.04, z1 - 0.04), (1.06, 1.12), (0.03, h - 0.045), "graphite", lv=0)
            for z in POSTS:                                     # foot plates with bolts
                if z == POSTS[0] and not outside:               # the gate runs there
                    continue
                f.span((z - 0.075, z + 0.075), (0.26, 0.4), (h - 0.012, h + 0.012), "safety", lv=0)
                for u in (-0.045, 0.045):
                    f.screw((z + u, 0.33, h + 0.012), Z, 0.014)
    for i, bx in enumerate(BAYS):
        gate_guides(r, p, i, bx)
        bay_side(r, p, i, bx)
    outer_faces(r, p)


def gate_guides(r, p, i, bx):
    """Channels of the grille gate on both sides of the bay mouth, up into the front beam."""
    for s in (-1, 1):
        lo, hi = 0.735, (0.95 - half(i + (s > 0)) + 0.008)
        q = plan(p)
        x0, x1 = bx + s * lo, bx + s * hi
        m = bx + s * (lo + 0.05)
        poly = [(x0, 1.325), (x1, 1.325), (x1, 1.525), (x0, 1.525), (x0, 1.505), (m, 1.505), (m, 1.345), (x0, 1.345)]
        q.plate(poly, FL - 0.006, PLATE + 0.01, "steel_deep", lv=1)
        f = front(p, 1.525)
        f.light(sorted((bx + s * (lo + 0.022), bx + s * (lo + 0.04))), (0.5, 1.9), 0.0, rim=0.01, lv=1, glow_lv=1)


def gates(r, h):
    for i, bx in enumerate(BAYS):
        parent = h
        for k, (y0, y1) in enumerate(GATE):
            z = 1.372 + k * 0.045
            g = move(r, f"Rolltor{i}_{k}", (bx, y1, z), parent, "Slide", Y, LIFT if k == 0 else STEP, "door",
                     "upper leaf of the grille gate rises into the front beam for a player nearby" if k == 0 else
                     f"leaf {k + 1} of the grille gate, runs {STEP} m further than the leaf above", 3, bright=True)
            f = front(g, z)
            f.frame((bx - 0.765, bx + 0.765), (y0, y1), (0.0, 0.032), 0.04, "safety" if k == 0 else "steel_mid", lv=2)
            for n in range(9):
                u = bx - 0.64 + n * 0.16
                f.span((u - 0.011, u + 0.011), (y0 + 0.03, y1 - 0.03), (0.006, 0.024), "steel_light", lv=1 if n % 2 == 0 else 0)
            if k == 1:
                f.span((bx - 0.3, bx + 0.3), (y0 + 0.17, y1 - 0.17), (0.002, 0.029), "graphite", lv=1)
                f.warn((bx - 0.26, bx + 0.26), (y0 + 0.21, y1 - 0.21), 0.023, 6, lift=0.004)
            parent = g


def bay_side(r, p, i, bx):
    """Equipment on the side walls of a bay: cable reel on the right (+x), tool rack on the left, stays 0.7 m clear of the middle."""
    x, y, z = bx + 0.815, 1.42, -1.81
    wall_x = WALLS[i + 1]
    f = side(p, wall_x, -1)                                     # u = z, v = y, w = into the bay
    d = wall_x - x                                              # distance of the reel's middle from the wall centre
    f.plate(cut_rect(z - 0.17, z + 0.17, 1.16, 2.0, 0.04), 0.035, 0.062, "graphite", lv=1)
    f.solid((z, y, 0.05), Z, [(0.05, 0), (0.05, d + 0.075 - 0.05)], "steel_light", 10, lv=1)
    f.solid((z, y, d + 0.07), Z, [(0.034, 0), (0.034, 0.02)], "safety", 8)
    # hose guide below the reel with the plug in its holster
    f.span((z + 0.2, z + 0.28), (1.17, 1.25), (0.035, d + 0.03), "graphite", lv=1)
    f.hose([(z + 0.24, 1.21, d + 0.026), (z + 0.24, 1.21, d + 0.045), (z + 0.24, 0.9, d + 0.045), (z + 0.1, 0.55, d - 0.005), (z - 0.02, 0.8, d - 0.005)], 0.018, "hose", 0.09, 6)
    f.solid((z - 0.02, 0.78, d - 0.005), Y, [(0.03, 0), (0.03, 0.1), (0.022, 0.15)], "safety", 8)
    f.span((z - 0.07, z + 0.03), (0.84, 0.87), (0.055, d + 0.03), "graphite")
    t = move(r, f"Kabeltrommel{i}", (x, y, z), p, "Spin", (-1, 0, 0), 90, "working", "cable reel winds the charging cable", 1)
    g = side(t, wall_x, -1)
    for w in (d - 0.052, d + 0.036):
        g.shell((z, y, w), Z, [(0.06, 0), (0.185, 0), (0.185, 0.014), (0.06, 0.014)], "safety", 20, lv=1)
    g.shell((z, y, d), Z, [(0.058, -0.045), (0.1, -0.045), (0.1, 0.043), (0.058, 0.043)], "steel_mid", 16, lv=1)
    for k in range(3):
        g.torus((z, y, d - 0.022 + k * 0.022), Z, 0.132 + 0.012 * (k == 1), 0.0125, "hose", 20, 6, lv=0)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        g.solid((z + 0.1 * math.cos(a), y + 0.1 * math.sin(a), d + 0.044), Z, [(0.016, 0), (0.016, 0.012)], "graphite", 6)
    # left wall: rack with drill heads and a gas bottle, control box with lamps
    f = side(p, WALLS[i], 1)
    f.plate(cut_rect(-2.22, -1.4, 1.2, 2.04, 0.05), 0.035, 0.066, "graphite", 0.005, lv=1)
    for v in (1.3, 1.66):
        f.span((-2.18, -1.44), (v, v + 0.025), (0.055, 0.215), "steel_deep", lv=1)
        f.span((-2.18, -1.44), (v + 0.02, v + 0.055), (0.195, 0.212), "safety")
    for k in range(4):
        u = -2.08 + k * 0.18
        f.solid((u, 1.32, 0.135), Y, [(0.05, 0), (0.05, 0.05), (0.036, 0.06), (0.036, 0.1), (0.006, 0.24)], ("steel_light", "chrome", "safety", "steel_light")[(k + i) % 4], 8, lv=0)
        if (k + i) % 4 != 3:
            f.span((u - 0.055, u + 0.055), (1.68, 1.86 - 0.03 * (k % 2)), (0.075, 0.18), ("teal", "steel_mid", "safety", "teal")[(k + 2 * i) % 4], 0.008)
            f.span((u - 0.03, u + 0.03), (1.75, 1.765), (0.176, 0.186), "glow_cyan")
    f.span((-0.75, -0.35), (1.25, 1.85), (0.035, 0.15), "steel_mid", 0.01, lv=1)
    f.span((-0.71, -0.39), (1.5, 1.8), (0.14, 0.158), "graphite_dark")
    for k in range(3):
        f.span((-0.68, -0.44 - 0.05 * ((k + i) % 3)), (1.56 + k * 0.075, 1.59 + k * 0.075), (0.152, 0.166), ("glow_cyan", "glow_mint", "glow_amber")[(k + i) % 3])
    for k in range(3):
        f.solid((-0.65 + k * 0.1, 1.38, 0.145), Z, [(0.022, 0), (0.022, 0.022)], ("red", "safety", "steel_light")[k], 8)
    f.hose([(-0.55, 1.84, 0.09), (-0.55, 3.56, 0.09)], 0.018, "hose", 0.05, 6)
    # extinguisher next to the gate
    f.solid((0.55, 1.18, 0.125), Y, [(0.055, 0), (0.062, 0.02), (0.062, 0.36), (0.03, 0.43), (0.022, 0.475)], "red", 10, lv=1)
    f.span((0.49, 0.61), (1.33, 1.37), (0.035, 0.13), "graphite", lv=1)
    f.span((0.5, 0.6), (1.638, 1.67), (0.098, 0.152), "graphite")


def outer_faces(r, p):
    # left: ladder to the roof and an intake louvre; right: pipes, service door; braces on both
    for i, s in ((0, -1), (3, 1)):
        f = side(p, WALLS[i], s)
        z0, z1 = POSTS[2] + 0.1, POSTS[1] - 0.1
        for k, (a, b) in enumerate((((z0, 0.36), (z1, 3.4)), ((z0, 3.4), (z1, 0.36)))):
            f.strut((a[0], a[1], 0.062 + k * 0.026), (b[0], b[1], 0.062 + k * 0.026), 0.024, 0.09, "safety", up=(0, 1, 0), lv=1)
        f.solid(((z0 + z1) / 2, 1.88, 0.044), Z, [(0.13, 0), (0.13, 0.072), (0.1, 0.081)], "graphite", 12, lv=1)
        f.vent((0.38, 1.12), (1.24, 1.98), (0.04, 0.1), 7, lv=0)
    f = side(p, WALLS[0], -1)
    for u in (-2.02, -1.6):
        f.hose([(u, 0.12, 0.175), (u, ROOF + 0.3, 0.175), (u, ROOF + 0.42, 0.06), (u, ROOF + 0.3, -0.1), (u, ROOF - 0.01, -0.1)], 0.021, "safety", 0.1, 6, lv=1)
        for v in (0.7, 1.7, 2.7, 3.4):
            f.span((u - 0.014, u + 0.014), (v - 0.02, v + 0.02), (0.035, 0.17), "graphite")
    for k in range(13):
        f.tube((-2.02, 0.36 + k * 0.29, 0.175), (-1.6, 0.36 + k * 0.29, 0.175), 0.013, "steel_light", 6)
    f = side(p, WALLS[3], 1)
    f.frame((-2.2, -1.42), (0.27, 2.06), (0.04, 0.12), 0.05, "graphite", lv=1)
    f.plate(cut_rect(-2.17, -1.45, 0.3, 2.03, 0.02), 0.035, 0.09, "steel_light", lv=1)
    f.warn((-2.08, -1.54), (0.45, 0.56), 0.09, 5)
    f.span((-2.05, -1.57), (1.45, 1.8), (0.082, 0.102), "graphite_dark")
    f.span((-2.02, -1.6), (1.6, 1.625), (0.096, 0.112), "glow_cyan")
    f.span((-1.56, -1.52), (1.0, 1.2), (0.08, 0.13), "safety")
    for k, u in enumerate((0.5, 0.62, 0.74)):
        f.tube((u, 2.3, 0.115), (u, 3.76, 0.115), (0.036, 0.028, 0.036)[k], ("steel_light", "safety", "steel_light")[k], 8)
    f.span((0.42, 0.82), (2.55, 2.61), (0.05, 0.165), "graphite")
    f.span((0.42, 0.82), (3.2, 3.26), (0.05, 0.165), "graphite")
    f.span((0.4, 0.84), (2.225, 2.36), (0.05, 0.17), "steel_deep", 0.01, lv=1)


def back_wall(r, p):
    b = pen(p)
    b.box((0, 0.145, -2.76), (5.94, 0.21, 0.4), "graphite", bevel=0.012, lv=2)
    b.box((0, 3.64, -2.76), (5.94, 0.23, 0.37), "graphite", bevel=0.012, lv=2)
    for x in WALLS:
        post(b, (x * 0.996, 0.2, -2.745), (x * 0.996, 3.6, -2.745), 0.35, 0.22, Z)
    for i, bx in enumerate(BAYS):
        b.span((WALLS[i] + 0.02, WALLS[i + 1] - 0.02), (0.22, 3.57), (-2.81, -2.72), "steel_mid", lv=2)
        dock(r, p, i, bx)
        # outside: louvre above, armour plates and cable conduit below
        q = back(p, -2.81)
        c = -bx
        q.vent((c - 0.62, c + 0.62), (2.3, 3.36), (-0.008, 0.08), 8, lv=0)
        if r.lod:
            q.span((c - 0.66, c + 0.66), (2.26, 3.4), (-0.006, 0.02), "graphite_dark", lv=1)
        for u0, u1 in ((c - 0.7, c - 0.02), (c + 0.02, c + 0.7)):
            q.plate(cut_rect(u0, u1, 0.32, 2.1, 0.06), -0.008, 0.024, "steel_mid", 0.006, lv=1)
            for u in (u0 + 0.08, u1 - 0.08):
                for v in (0.42, 1.21, 2.0):
                    q.screw((u, v, 0.024), Z, 0.016)
        if i == 1:                                              # switchgear box in the middle, conduits to the roof
            q.span((-0.42, 0.42), (0.55, 1.62), (-0.01, 0.19), "steel_light", 0.014, lv=2)
            q.vent((-0.32, 0.02), (0.68, 1.02), (0.182, 0.222), 4)
            q.warn((-0.34, 0.34), (1.45, 1.55), 0.19, 6)
            q.span((0.12, 0.34), (0.7, 1.35), (0.18, 0.205), "steel_mid")
            q.span((0.15, 0.31), (1.2, 1.23), (0.2, 0.214), "glow_amber")
            q.span((0.14, 0.17), (0.92, 1.06), (0.2, 0.226), "safety")
            for u in (-0.25, 0.0, 0.25):
                q.hose([(u, 1.6, 0.13), (u, 4.01, 0.13)], 0.026, "hose" if u else "safety", 0.05, 6, lv=1)
            for v in (2.18, 3.44):
                q.span((-0.34, 0.34), (v - 0.025, v + 0.025), (-0.006, 0.17), "graphite", lv=1)


def dock(r, p, i, bx):
    """Back of the bay: battery cabinet and above it the dock of a small service drone."""
    f = front(p, 0.0)
    f.span((bx - 0.55, bx + 0.55), (0.2, 1.03), (-2.73, -2.47), "steel_mid", 0.014, lv=2)
    for s in (-1, 1):
        f.plate(cut_rect(*sorted((bx + s * 0.02, bx + s * 0.5)), 0.32, 0.97, 0.04), -2.478, -2.452, "steel_light", 0.005, lv=1)
        f.span(sorted((bx + s * 0.06, bx + s * 0.09)), (0.56, 0.74), (-2.46, -2.43), "safety")
        for k in range(4):                                      # charge of the batteries behind the doors
            f.span(sorted((bx + s * 0.18, bx + s * 0.42)), (0.42 + k * 0.1, 0.48 + k * 0.1), (-2.458, -2.442), "graphite_dark" if k == 3 and i == 2 else "glow_cyan" if k < 3 else "glow_mint")
    f.frame((bx - 0.52, bx + 0.52), (1.13, 2.1), (-2.73, -2.5), 0.06, "graphite", 0.1, 0.008, lv=1)
    f.span((bx - 0.5, bx + 0.5), (1.15, 2.08), (-2.725, -2.7), "graphite_dark", lv=1)
    for s in (-1, 1):
        f.span(sorted((bx + s * 0.425, bx + s * 0.445)), (1.3, 1.92), (-2.71, -2.68), "glow_cyan", lv=1)
        f.solid((bx + s * 0.38, DOCK_Y, -2.71), Z, [(0.05, 0), (0.05, 0.05), (0.024, 0.056), (0.024, 0.13)], "steel_mid", 10)
        c = move(r, f"Dockklammer{2 * i + (s > 0)}", (bx + s * 0.38, DOCK_Y, -2.6), p, "Turn", Z, -s * 42, "working",
                 "clamp of the drone dock opens while the depot works", 3)
        g = front(c, 0.0)
        g.shell((bx + s * 0.38, DOCK_Y, -2.64), Z, [(0.018, 0), (0.042, 0), (0.042, 0.045), (0.018, 0.045)], "safety", 10)
        x0, x1 = bx + s * 0.35, bx + s * 0.235
        g.plate([(x0, DOCK_Y - 0.022), (x1, DOCK_Y - 0.03), (x1, DOCK_Y + 0.03), (x0, DOCK_Y + 0.022)][::s], -2.632, -2.602, "safety", lv=1)
        g.plate([(bx + s * 0.24, DOCK_Y - 0.075), (bx + s * 0.24, DOCK_Y + 0.075), (bx + s * 0.219, DOCK_Y + 0.05), (bx + s * 0.216, DOCK_Y), (bx + s * 0.219, DOCK_Y - 0.05)][::-s], -2.65, -2.584, "hose", lv=1)
    # the drone: round body, tail fins above, gripper below, eye in front
    d = move(r, f"Dockroboter{i}", (bx, DOCK_Y, DOCK_Z), p, "Slide", Y, 0.065, "swing", "service drone hovers in its dock while the depot works")
    g = front(d, 0.0)
    g.solid((bx, DOCK_Y, -2.68), Z, [(0.1, 0), (0.17, 0.02), (0.2, 0.05), (0.2, 0.12), (0.175, 0.155), (0.12, 0.18)], ("safety", "teal", "steel_light")[i], 20, lv=1)
    g.shell((bx, DOCK_Y, -2.53), Z, [(0.07, 0), (0.115, 0), (0.115, 0.045), (0.09, 0.055), (0.07, 0.055)], "graphite", 16, lv=1)
    g.shell((bx, DOCK_Y, -2.68), Z, [(0.19, 0.075), (0.207, 0.075), (0.207, 0.095), (0.19, 0.095)], "graphite", 20)
    for s in (-1, 1):
        g.plate([(bx + s * 0.05, DOCK_Y + 0.15), (bx + s * 0.14, DOCK_Y + 0.12), (bx + s * 0.15, DOCK_Y + 0.25), (bx + s * 0.1, DOCK_Y + 0.27)][::s], -2.63, -2.6, "graphite", lv=1)
        g.strut((bx + s * 0.055, DOCK_Y - 0.14, -2.61), (bx + s * 0.1, DOCK_Y - 0.225, -2.585), 0.025, 0.025, "steel_light", lv=0)
        g.strut((bx + s * 0.1, DOCK_Y - 0.215, -2.585), (bx + s * 0.045, DOCK_Y - 0.275, -2.57), 0.02, 0.02, "graphite", lv=0)
        g.span(sorted((bx + s * 0.125, bx + s * 0.155)), (DOCK_Y - 0.03, DOCK_Y + 0.03), (-2.54, -2.518), "glow_mint")
    e = move(r, f"Dockauge{i}", (bx, DOCK_Y, -2.5), d, "Turn", Y, 28, "swing", "eye of the service drone looks around")
    h = front(e, -2.5)
    h.solid((bx, DOCK_Y, 0), Z, [(0.03, -0.045), (0.05, -0.022), (0.056, 0.0), (0.05, 0.026), (0.036, 0.042)], "graphite_dark", 12, lv=1)
    h.solid((bx, DOCK_Y, 0.038), Z, [(0.03, 0), (0.026, 0.014), (0.01, 0.02)], "glow_cyan", 10, lv=1)
    # sign of the bay above the dock, risers left and right
    f.span((bx - 0.3, bx + 0.3), (2.2, 2.42), (-2.73, -2.62), "graphite_dark", 0.01, lv=1)
    for k in range(i + 1):
        u = bx + (k - i / 2) * 0.13
        f.span((u - 0.035, u + 0.035), (2.25, 2.37), (-2.626, -2.604), "glow_cyan", lv=1)
    for s in (-1, 1):
        f.tube((bx + s * 0.65, 0.22, -2.66), (bx + s * 0.65, 3.58, -2.66), 0.034, "steel_light" if s > 0 else "safety", 8, lv=1)
        for v in (0.62, 1.6, 2.6):
            f.span(sorted((bx + s * 0.59, bx + s * 0.71)), (v - 0.022, v + 0.022), (-2.73, -2.61), "graphite")


# ------------------------------------------------------------------ ceiling tools
def ceiling(r, p):
    b = pen(p)
    for i, bx in enumerate(BAYS):
        # light strips, cross beams, the two rails of the scan gantry
        for z in (-1.75, 0.85):
            b.span((bx - 0.8, bx + 0.8), (3.645, 3.75), (z - 0.05, z + 0.05), "graphite", lv=1)
        for s in (-1, 1):
            b.span(sorted((bx + s * 0.3, bx + s * 0.38)), (3.71, 3.75), (-1.5, 0.6), "graphite_dark", lv=1)
            b.span(sorted((bx + s * 0.32, bx + s * 0.36)), (3.694, 3.72), (-1.46, 0.56), "glow_cyan", lv=1)
            b.girder((bx + s * 0.72, 3.63, -1.85), (bx + s * 0.72, 3.63, 0.95), 0.08, 0.05, "steel_light", up=Y, lv=1)
            for z in (-1.75, 0.85):
                b.span(sorted((bx + s * 0.69, bx + s * 0.75)), (3.575, 3.68), (z - 0.03, z + 0.03), "safety", lv=0)
        gantry(r, p, i, bx)
        arm(r, p, i, bx)


def gantry(r, p, i, bx):
    g = move(r, f"Scanbalken{i}", (bx, 3.45, -0.6), p, "Slide", Z, 0.9, "swing", "scan gantry runs along the ceiling rails")
    b = pen(g)
    b.span((bx - 0.755, bx + 0.755), (3.42, 3.5), (-0.65, -0.55), "graphite", 0.008, lv=1)
    b.span((bx - 0.62, bx + 0.62), (3.406, 3.43), (-0.625, -0.575), "glow_cyan", lv=1)
    b.span((bx - 0.16, bx + 0.16), (3.4, 3.53), (-0.7, -0.5), "safety", 0.01, lv=1)
    b.solid((bx, 3.41, -0.6), (0, -1, 0), [(0.06, 0), (0.06, 0.03), (0.035, 0.05)], "glow_mint", 12)
    for s in (-1, 1):                                          # carriages hang on the rails, wheels outside of the web
        b.span(sorted((bx + s * 0.675, bx + s * 0.768)), (3.48, 3.572), (-0.7, -0.5), "steel_mid", lv=1)
        for z in (-0.675, -0.525):
            b.span(sorted((bx + s * 0.672, bx + s * 0.684)), (3.55, 3.67), (z - 0.02, z + 0.02), "graphite")
            b.tube((bx + s * 0.674, 3.625, z), (bx + s * 0.698, 3.625, z), 0.02, "chrome", 8, chamfer=0)
        b.span(sorted((bx + s * 0.3, bx + s * 0.42)), (3.49, 3.54), (-0.63, -0.57), "steel_deep")


def arm(r, p, i, bx):
    """Ceiling arm: hinge on the back wall, elbow at z -0.9; each bay carries another tool."""
    b = pen(p)
    f = side(p, bx, 1)                                         # u = z, v = y, w = x - bx
    for s in (-1, 1):
        f.plate([(-2.74, 2.96), (-2.62, 2.96), (-2.2, 3.1), (-2.2, 3.3), (-2.26, 3.36), (-2.74, 3.4)], *sorted((s * 0.15, s * 0.185)), "graphite", 0.006, lv=1)
        f.solid((ARM_Z, ARM_Y, s * 0.18), (0, 0, s), [(0.075, 0), (0.075, 0.06), (0.05, 0.075)], "safety", 12, lv=1)
    f.span((-2.74, -2.6), (3.06, 3.3), (-0.155, 0.155), "steel_deep", lv=1)
    a = move(r, f"Ladearm{i}", (bx, ARM_Y, ARM_Z), p, "Turn", X, 22, "working", "ceiling arm lowers its tool into the bay", 2)
    g = side(a, bx, 1)
    g.tube((ARM_Z, ARM_Y, -0.14), (ARM_Z, ARM_Y, 0.14), 0.085, "steel_mid", 12, lv=1)
    g.plate([(-2.27, 3.13), (-1.55, 3.12), (-1.05, 3.145), (-1.05, 3.255), (-1.55, 3.29), (-2.27, 3.27)], -0.06, 0.06, "steel_light", 0.01, lv=2)
    for s in (-1, 1):
        g.plate([(-1.35, 3.15), (-0.92, 3.13), (-0.84, 3.17), (-0.84, 3.23), (-0.92, 3.27), (-1.35, 3.25)], *sorted((s * 0.085, s * 0.115)), "safety", lv=1)
        g.span((-1.32, -1.12), (3.17, 3.23), sorted((s * 0.05, s * 0.095)), "graphite", lv=1)
        g.solid((ELBOW, ARM_Y, s * 0.108), (0, 0, s), [(0.045, 0), (0.045, 0.03), (0.03, 0.04)], "graphite", 10)
        g.plate([(-2.05, 3.17), (-1.6, 3.165), (-1.6, 3.235), (-2.05, 3.235)], *sorted((s * 0.055, s * 0.072)), "steel_deep")
        g.span((-1.95, -1.7), (3.19, 3.21), sorted((s * 0.068, s * 0.08)), "glow_cyan")
    g.hose([(-2.2, 3.262, 0.03), (-2.12, 3.315, 0.03), (-1.5, 3.32, 0.03), (-1.16, 3.29, 0.03), (-1.1, 3.235, 0.03)], 0.014, "hose", 0.05, 6)
    h = move(r, f"Ladekopf{i}", (bx, ARM_Y, ELBOW), a, "Turn", X, -22, "working", ("charging plug", "tool revolver", "inspection head")[i] + " stays level while the arm comes down", 2)
    k = side(h, bx, 1)
    k.tube((ELBOW, ARM_Y, -0.074), (ELBOW, ARM_Y, 0.074), 0.062, "graphite", 12, lv=1)
    v = pen(h)
    v.solid((bx, 3.16, ELBOW), (0, -1, 0), [(0.045, 0), (0.045, 0.1)], "chrome", 10, lv=1)
    if i == 0:                                                 # charging plug
        v.box((bx, 3.0, ELBOW), (0.26, 0.14, 0.2), "safety", bevel=0.014, lv=1)
        v.solid((bx, 2.935, ELBOW), (0, -1, 0), [(0.085, 0), (0.085, 0.09), (0.07, 0.1)], "graphite", 12, lv=1)
        v.shell((bx, 2.89, ELBOW), Y, [(0.08, -0.012), (0.096, -0.012), (0.096, 0.012), (0.08, 0.012)], "glow_cyan", 12, lv=0)
        for q in range(3):
            c = math.radians(120 * q + 30)
            v.tube((bx + 0.042 * math.cos(c), 2.84, ELBOW + 0.042 * math.sin(c)), (bx + 0.042 * math.cos(c), 2.765, ELBOW + 0.042 * math.sin(c)), 0.012, "chrome", 6, lv=0)
        for s in (-1, 1):
            v.span(sorted((bx + s * 0.12, bx + s * 0.143)), (2.95, 3.05), (ELBOW - 0.06, ELBOW + 0.06), "graphite")
    elif i == 1:                                               # tool revolver: four drills round a drum
        w = front(h, ELBOW)
        w.span((bx - 0.07, bx + 0.07), (2.93, 3.07), (-0.1, 0.1), "steel_mid", 0.01, lv=1)
        w.solid((bx, 2.96, 0.09), Z, [(0.1, 0), (0.1, 0.1), (0.08, 0.115)], "safety", 16, lv=1)
        w.solid((bx, 2.96, 0.2), Z, [(0.04, 0), (0.04, 0.022)], "glow_cyan", 10)
        for q in range(4):
            c = math.radians(45 + 90 * q)
            e = Vector((math.cos(c), math.sin(c), 0))
            o = Vector((bx, 2.96, 0.14))
            w.solid(o + e * 0.09, e, [(0.03, 0), (0.03, 0.04), (0.018, 0.045), (0.018, 0.07), (0.004, 0.11)], ("chrome", "steel_light")[q % 2], 8, lv=1)
    else:                                                      # inspection head: ring light with a lens
        v.box((bx, 3.01, ELBOW), (0.16, 0.12, 0.16), "steel_mid", bevel=0.012, lv=1)
        v.solid((bx, 2.965, ELBOW), (0, -1, 0), [(0.13, 0), (0.15, 0.03), (0.15, 0.075)], "safety", 16, lv=1)
        v.shell((bx, 2.965, ELBOW), (0, -1, 0), [(0.095, 0.065), (0.14, 0.065), (0.14, 0.09), (0.095, 0.09)], "glow_mint", 16, lv=0)
        v.solid((bx, 2.965, ELBOW), (0, -1, 0), [(0.07, 0.06), (0.07, 0.12), (0.045, 0.14)], "graphite", 12, lv=1)
        v.solid((bx, 2.965, ELBOW), (0, -1, 0), [(0.04, 0.13), (0.03, 0.152)], "glow_cyan", 10)


# ------------------------------------------------------------------ roof
def roof(r, p):
    q = plan(p)
    q.span((-2.95, 2.95), (-2.96, 1.27), (CEIL, PLATE + 0.02), "steel_deep", lv=2)
    q.plate(cut_rect(-2.99, 2.99, -2.99, 1.97, 0.12), PLATE, ROOF, "steel_mid", 0.012, lv=2)
    q.frame((-3.02, 3.02), (-3.02, 2.0), (PLATE - 0.03, ROOF + 0.065), 0.09, "safety", 0.15, 0.012, lv=2)
    # front beam above the bays: hollow behind its face, the gates disappear in it
    f = front(p, 0.0)
    f.span((-2.955, 2.955), (3.35, 3.99), (1.89, 1.965), "graphite", 0.012, lv=2)
    for s in (-1, 1):
        f.span(sorted((s * 2.87, s * 2.95)), (3.5, 3.985), (1.255, 1.9), "graphite", lv=1)
    for x in WALLS[1:3]:
        f.span((x - 0.04, x + 0.04), (3.52, 3.985), (1.255, 1.9), "graphite", lv=0)
    g = front(p, 1.965)
    for i, bx in enumerate(BAYS):
        g.plate(cut_rect(bx - 0.78, bx + 0.78, 3.42, 3.86, 0.07), -0.008, 0.022, "steel_light", 0.006, lv=2)
        g.plate(cut_rect(bx - 0.24, bx + 0.24, 3.47, 3.81, 0.05), 0.014, 0.036, "graphite_dark", lv=1)
        for k in range(i + 1):
            u = bx + (k - i / 2) * 0.12
            g.plate([(u - 0.045, 3.53), (u - 0.005, 3.53), (u + 0.045, 3.75), (u + 0.005, 3.75)], 0.03 if r.lod < 2 else 0.01, 0.05, "glow_cyan", lv=2)
        for s in (-1, 1):
            g.warn(sorted((bx + s * 0.32, bx + s * 0.72)), (3.45, 3.52), 0.022, 4)
            g.vent(sorted((bx + s * 0.34, bx + s * 0.7)), (3.58, 3.8), (0.016, 0.05), 3, bar=0.03)
            for v in (3.77, 3.5):
                g.screw((bx + s * 0.745, v, 0.022), Z, 0.014)
        # lamps under the front beam
        h = plan(p, 3.35)
        h.span((bx - 0.5, bx + 0.5), (1.905, 1.95), (-0.018, 0.01), "glow_cyan", lv=1)
        beacon(r, p, f"Warnleuchte{i}", (bx, ROOF, 1.74))
    # seams of the roof plate and a tread walkway from the ladder to the front
    for z in (-0.95, 1.1):
        q.span((-1.3, 2.86), (z - 0.03, z + 0.03), (ROOF - 0.006, ROOF + 0.014), "steel_deep", lv=1)
    q.span((2.07, 2.13), (-0.9, 1.05), (ROOF - 0.006, ROOF + 0.014), "steel_deep", lv=1)
    for k in range(3):
        z0 = -0.82 + k * 0.62
        q.plate(cut_rect(2.24, 2.82, z0, z0 + 0.56, 0.05), ROOF - 0.006, ROOF + 0.018, "steel_light", 0.004, lv=1)
        for j in range(5):
            q.span((2.32, 2.74), (z0 + 0.09 + j * 0.095, z0 + 0.105 + j * 0.095), (ROOF + 0.012, ROOF + 0.028), "steel_mid")
    for k in range(3):
        x0 = -1.3 + k * 0.62
        q.plate(cut_rect(x0, x0 + 0.56, 1.16, 1.5, 0.05), ROOF - 0.006, ROOF + 0.018, "steel_light", 0.004, lv=1)
        for j in range(6):
            q.span((x0 + 0.08 + j * 0.076, x0 + 0.095 + j * 0.076), (1.21, 1.45), (ROOF + 0.012, ROOF + 0.028), "steel_mid")
    # lamp on its foot
    b = pen(p)
    x, y, z = LAMP
    b.solid((x, ROOF - 0.01, z), Y, [(0.12, 0), (0.12, 0.04), (0.07, 0.06), (0.07, y - 0.27 - ROOF + 0.03)], "graphite", 12, lv=2)
    lamp(r, p, LAMP)
    for i, (fx, speed) in enumerate(((-1.75, 200), (0.05, 240))):
        fan(r, p, f"Luefter{i}", (fx, ROOF, -1.85), 0.46, 0.3, 7, speed, hint="exhaust fan of the hall")
        b.box((fx, ROOF + 0.02, -1.85), (1.34, 0.06, 1.34), "steel_deep", bevel=0.01, lv=1)
    emblem(p)
    vent_box(r, p)
    solar(r, p)
    dish(r, p)
    unit(p)


def emblem(p):
    """Sign on the front edge of the roof: a mining robot, tells the building from afar."""
    x, z = 0.95, 1.8
    f = front(p, z)
    f.plate(cut_rect(x - 0.52, x + 0.52, 4.14, 4.8, 0.09), 0.0, 0.05, "graphite_dark", lv=2)
    f.frame((x - 0.545, x + 0.545), (4.115, 4.825), (-0.012, 0.068), 0.045, "safety", 0.1, 0.006, lv=1)
    b = pen(p)
    for s in (-1, 1):
        b.strut((x + s * 0.36, ROOF - 0.01, z - 0.3), (x + s * 0.36, 4.55, z + 0.02), 0.04, 0.04, "graphite", lv=1)
        b.span(sorted((x + s * 0.3, x + s * 0.42)), (ROOF - 0.01, ROOF + 0.03), (z - 0.38, z - 0.2), "steel_deep", lv=0)
        b.span(sorted((x + s * 0.24, x + s * 0.34)), (ROOF - 0.01, 4.2), (z - 0.004, z + 0.044), "graphite", lv=2)
    w = (0.044, 0.064)
    c = "glow_mint"
    f.plate([(x - 0.2, 4.2), (x + 0.2, 4.2), (x + 0.26, 4.25), (x + 0.2, 4.3), (x - 0.2, 4.3), (x - 0.26, 4.25)], *w, c, lv=2)      # tracks
    f.plate(cut_rect(x - 0.17, x + 0.17, 4.325, 4.5, 0.03), *w, c, lv=2)                                                            # body
    f.plate(cut_rect(x - 0.11, x + 0.11, 4.525, 4.66, 0.03), *w, c, lv=2)                                                           # head
    f.span((x - 0.07, x + 0.07), (4.58, 4.615), (0.058, 0.072), "graphite_dark", lv=1)                                              # visor
    for s in (-1, 1):                                                                                                               # arms
        f.plate([(x + s * 0.195, 4.47), (x + s * 0.195, 4.42), (x + s * 0.27, 4.35), (x + s * 0.33, 4.38), (x + s * 0.25, 4.47)][::s], *w, c, lv=1)
    f.span((x - 0.006, x + 0.006), (4.655, 4.71), w, c, lv=0)


def vent_box(r, p):
    """Smoke vent: two flaps on a curb, open while the depot works."""
    x, z = 1.5, -1.85
    q = plan(p).shift(x, z, 0)
    q.frame((-0.46, 0.46), (-0.5, 0.5), (ROOF - 0.01, ROOF + 0.17), 0.05, "graphite", 0, 0.008, lv=2)
    q.span((-0.42, 0.42), (-0.46, 0.46), (ROOF - 0.006, ROOF + 0.02), "graphite_dark", lv=1)
    for k in range(4):
        q.span((-0.42, 0.42), (-0.32 + k * 0.2, -0.3 + k * 0.2), (ROOF + 0.05, ROOF + 0.1), "steel_mid")
    for i, s in enumerate((-1, 1)):
        y, hz = ROOF + 0.196, z + s * 0.455
        c = move(r, f"Dachklappe{i}", (x, y, hz), p, "Turn", X, s * 62, "working", "flap of the smoke vent opens while the depot works", 2)
        g = pen(c)
        g.span((x - 0.44, x + 0.44), (y - 0.012, y + 0.012), sorted((z + s * 0.012, z + s * 0.455)), "steel_light", 0.004, lv=2)
        g.tube((x - 0.42, y, hz), (x + 0.42, y, hz), 0.019, "chrome", 8)
        for u in (-0.25, 0.25):
            g.span((x + u - 0.02, x + u + 0.02), (y + 0.006, y + 0.032), sorted((z + s * 0.05, z + s * 0.42)), "steel_deep")
        g.span((x - 0.16, x + 0.16), (y + 0.006, y + 0.022), sorted((z + s * 0.06, z + s * 0.12)), "safety")


def solar(r, p):
    b = pen(p)
    for i, x in enumerate((-0.45, 1.15)):
        y, z = 4.46, 0.35
        b.box((x, ROOF + 0.015, z), (0.9, 0.05, 0.3), "graphite", bevel=0.008, lv=2)
        for s in (-1, 1):
            f = side(p, x + s * 0.36, s)
            f.plate([(z - 0.12, ROOF + 0.03), (z + 0.12, ROOF + 0.03), (z + 0.045, y + 0.03), (z - 0.045, y + 0.03)], -0.015, 0.015, "steel_deep", lv=2)
        c = move(r, f"Solarpaneel{i}", (x, y, z), p, "Turn", X, 12, "swing", "solar panel follows the light")
        g = plan(c, y).shift(x, z, 0)
        pen(c).tube((x - 0.33, y, z), (x + 0.33, y, z), 0.03, "chrome", 8, lv=1)
        g.span((-0.3, 0.3), (-0.05, 0.05), (0.0, 0.055), "graphite", lv=2)
        g.span((-0.7, 0.7), (-0.5, 0.5), (0.048, 0.072), "graphite_dark", lv=2)
        g.frame((-0.73, 0.73), (-0.53, 0.53), (0.04, 0.092), 0.04, "steel_light", 0, 0.005, lv=1)
        for a in range(4):
            for e in range(3):
                g.span((-0.672 + a * 0.34, -0.348 + a * 0.34), (-0.475 + e * 0.322, -0.169 + e * 0.322), (0.066, 0.08), "solar", lv=1)


def dish(r, p):
    x, z, y = 2.45, -2.3, 4.36
    b = pen(p)
    b.solid((x, ROOF - 0.01, z), Y, [(0.2, 0), (0.2, 0.05), (0.1, 0.08), (0.08, 0.26)], "graphite", 14, lv=2)
    b.screws((x, ROOF + 0.03, z), Y, 0.165, 6, 0.013)
    a = move(r, "Antenne", (x, y, z), p, "Spin", Y, 50, "power", "dish that keeps contact with the robots", 1)
    g = pen(a)
    g.solid((x, 4.325, z), Y, [(0.055, 0), (0.095, 0.015), (0.095, 0.07), (0.05, 0.085)], "safety", 12, lv=1)
    g.tube((x, 4.38, z), (x, 4.6, z), 0.032, "steel_light", 8, lv=1)
    tilt = Vector((0, math.sin(math.radians(28)), math.cos(math.radians(28))))
    o = Vector((x, 4.56, z))
    g.shell(o, tilt, [(0.02, 0.035), (0.05, 0.03), (0.17, 0.075), (0.25, 0.15), (0.26, 0.142), (0.18, 0.055), (0.06, 0.0), (0.02, 0.0)], "steel_light", 20, lv=1)
    g.tube(o + tilt * 0.01, o + tilt * 0.2, 0.012, "graphite", 6, lv=1)
    g.solid(o + tilt * 0.19, tilt, [(0.028, 0), (0.028, 0.03), (0.012, 0.045)], "glow_cyan", 8)
    g.box((x, 4.5, z - 0.085), (0.1, 0.12, 0.13), "graphite", bevel=0.008, lv=1)


def unit(p):
    """Cooling unit, conduits and the hatch above the ladder."""
    b = pen(p)
    x, z = -1.95, 0.15
    b.box((x, ROOF + 0.19, z), (0.8, 0.4, 1.1), "steel_mid", bevel=0.018, lv=2)
    f = front(p, z + 0.55)
    f.vent((x - 0.32, x + 0.32), (ROOF + 0.05, ROOF + 0.33), (-0.008, 0.04), 4)
    g = side(p, x + 0.4, 1)
    g.vent((z - 0.42, z + 0.05), (ROOF + 0.05, ROOF + 0.33), (-0.008, 0.035), 4)
    g.warn((z + 0.14, z + 0.44), (ROOF + 0.08, ROOF + 0.15), 0.0, 3)
    q = plan(p, ROOF + 0.39)
    q.plate(cut_rect(x - 0.33, x + 0.33, z - 0.48, z + 0.48, 0.05), -0.008, 0.02, "steel_light", 0.005, lv=1)
    q.solid((x, z, 0.015), Z, [(0.22, 0), (0.22, 0.03), (0.2, 0.036)], "graphite", 16)
    for k in range(4):
        q.span((x - 0.19, x + 0.19), (z - 0.128 + k * 0.08, z - 0.112 + k * 0.08), (0.045, 0.062), "steel_mid")
    for k, c in enumerate(("steel_light", "hose", "safety")):   # conduits along the back edge
        zz = -2.62 - 0.075 * k
        b.hose([(-2.6, ROOF + 0.05, zz), (1.95, ROOF + 0.05, zz)], 0.022, c, 0.05, 6, lv=1 if k == 0 else 0)
    for x1 in (-2.5, -1.2, 0.1, 1.4):
        b.box((x1, ROOF + 0.03, -2.695), (0.07, 0.1, 0.27), "graphite", lv=1)
    b.hose([(-1.95, ROOF + 0.16, -0.36), (-1.95, ROOF + 0.16, -0.62), (-1.95, ROOF - 0.02, -0.62)], 0.06, "steel_light", 0.12, 8)


# ------------------------------------------------------------------ console
def console(r):
    p = r.part("Pult")
    cx, cz = CONSOLE
    f = side(p, cx, 1)                                         # u = z, v = y, w = x - cx
    f.plate([(2.24, FL - 0.008), (2.7, FL - 0.008), (2.7, 0.2), (2.66, 0.26), (2.66, 0.9), (2.76, 0.97), (2.76, 1.02), (2.53, 1.13), (2.53, 1.2), (2.24, 1.2)],
            -0.36, 0.36, "steel_mid", 0.012, lv=2)
    for s in (-1, 1):
        f.plate([(2.215, FL - 0.005), (2.725, FL - 0.005), (2.725, 0.21), (2.685, 0.27), (2.685, 0.885), (2.785, 0.955), (2.785, 1.045), (2.55, 1.155), (2.55, 1.235), (2.215, 1.235)],
                *sorted((s * 0.345, s * 0.4)), "graphite", 0.01, lv=2)
        f.plate([(2.28, 0.32), (2.62, 0.32), (2.62, 0.82), (2.5, 1.0), (2.28, 1.0)], *sorted((s * 0.392, s * 0.412)), "steel_light", lv=0)
        f.span((2.33, 2.47), (0.88, 0.9), sorted((s * 0.408, s * 0.422)), "glow_cyan")
    level_marks(r, p, (cx, 0.72, 2.68), 0.215, (0.16, 0.135), depth=0.03)
    g = front(p, 2.66)
    g.vent((cx - 0.26, cx + 0.26), (0.32, 0.54), (-0.008, 0.03), 4)
    front(p, 2.7).warn((cx - 0.3, cx + 0.3), (0.12, 0.18), 0.0, 6)
    # desk
    up = Vector((0, 1.13 - 1.02, 2.53 - 2.76)).normalized()
    n = Vector((0, -up.z, up.y))
    mid = Vector((cx, 1.075, 2.645))
    d = Form(p, bone_frame(mid, X, up, n))
    d.span((-0.33, 0.33), (-0.108, 0.108), (-0.01, 0.01), "graphite_dark", lv=1)
    d.span((-0.06, 0.305), (-0.085, 0.085), (0.004, 0.018), "screen", lv=0)
    for k in range(5):                                         # robots at work, one bar each
        d.span((0.255 - k * 0.062, 0.295 - k * 0.062), (-0.068, -0.03 + (0.06, 0.09, 0.03, 0.08, 0.05)[k]), (0.012, 0.024), "glow_amber" if k == 2 else "glow_cyan")
    for i in range(3):
        for j in range(2):
            d.span((-0.125 - i * 0.075, -0.075 - i * 0.075), (0.02 - j * 0.085, 0.07 - j * 0.085), (0.004, 0.024), ("steel_light", "safety", "steel_light", "graphite", "steel_light", "red")[i * 2 + j])
    # cover
    hinge = Vector((cx, 1.178, 2.585))
    c = move(r, "Pultklappe", hinge, p, "Turn", X, -100, "door", "cover of the console swings up for a player nearby and shows the read-out", 4)
    e = Form(c, bone_frame(hinge, X, -up, n))
    e.plate(cut_rect(-0.33, 0.33, -0.006, 0.245, 0.035, "cd"), -0.01, 0.01, "steel_light", 0.004, lv=1)
    e.span((-0.27, 0.27), (0.035, 0.205), (-0.02, -0.005), "screen", lv=0)
    for k in range(3):
        e.span((-0.23, 0.23 - k * 0.1), (0.055 + k * 0.05, 0.078 + k * 0.05), (-0.027, -0.014), ("glow_cyan", "glow_mint", "glow_amber")[k])
    e.tube((-0.31, 0, 0), (0.31, 0, 0), 0.016, "chrome", 8)
    e.span((-0.12, 0.12), (0.19, 0.225), (0.005, 0.022), "safety")
    # projector with the robot hologram
    hz = 2.375
    b = pen(p)
    b.solid((cx, 1.19, hz), Y, [(0.145, 0), (0.145, 0.05), (0.12, 0.065)], "graphite", 20, lv=1)
    b.solid((cx, 1.25, hz), Y, [(0.075, 0), (0.05, 0.025)], "glow_mint", 14, lv=1)
    for s in (-1, 1):
        b.span(sorted((cx + s * 0.24, cx + s * 0.32)), (1.19, 1.215), (hz - 0.1, hz + 0.1), "graphite_dark")
        for k in range(3):
            b.span(sorted((cx + s * 0.26, cx + s * 0.3)), (1.208, 1.224), (hz - 0.075 + k * 0.055, hz - 0.045 + k * 0.055), ("glow_cyan", "glow_green", "glow_amber")[k])
    ring = move(r, "Hologrammring", (cx, 1.36, hz), p, "Spin", Y, -45, "power", "projector ring floats above its base", 1)
    q = pen(ring)
    q.torus((cx, 1.345, hz), Y, 0.135, 0.009, "glow_cyan", 24, 5, lv=1)
    for k in range(3):
        h = q.sub(Matrix.Translation((cx, 1.345, hz)) @ Matrix.Rotation(math.radians(120 * k), 4, 'Y'))
        h.span((0.12, 0.158), (-0.018, 0.018), (-0.02, 0.02), "safety")
    robot = move(r, "Roboterhologramm", (cx, 1.4, hz), p, "Spin", Y, 25, "power", "hologram of a mining robot", 1)
    m = pen(robot)
    c0 = "glow_mint"
    for s in (-1, 1):                                          # tracks, body, head, drill
        side(robot, cx + s * 0.07, s).plate([(hz - 0.085, 1.42), (hz + 0.075, 1.42), (hz + 0.1, 1.445), (hz + 0.085, 1.475), (hz - 0.085, 1.475), (hz - 0.1, 1.445)], -0.016, 0.02, c0, lv=1)
    m.box((cx, 1.495, hz - 0.01), (0.12, 0.07, 0.14), c0, bevel=0.012, lv=1)
    m.box((cx, 1.56, hz - 0.025), (0.08, 0.075, 0.08), c0, bevel=0.01, lv=0)
    m.solid((cx, 1.565, hz + 0.01), Z, [(0.02, 0), (0.016, 0.018)], "glow_cyan", 8)
    m.solid((cx, 1.485, hz + 0.052), Z, [(0.034, 0), (0.034, 0.02), (0.004, 0.085)], c0, 8, lv=1)
    m.tube((cx - 0.025, 1.59, hz - 0.04), (cx - 0.025, 1.65, hz - 0.04), 0.005, c0, 5)
    r.anchor("Bedienpult", (cx, FL, cz), p)


# ------------------------------------------------------------------ build
def build(r):
    floor(r)
    h = r.part("Halle")
    side_walls(r, h)
    back_wall(r, h)
    roof(r, h)
    turntables(r, h)
    ceiling(r, h)
    gates(r, h)
    console(r)
    colliders(r)


def colliders(r):
    # the proxies of the old model, unchanged
    r.collider("Boden", (0, -0.2, 0), (6.0, 0.6, 6.0))
    r.collider("Dach", (0, 3.92, -0.5), (6.0, 0.36, 5.0))
    r.collider("Pult", (2.35, 0.75, 2.5), (0.9, 1.3, 0.6))
    r.collider("Rueckwand", (0, 1.9, -2.75), (5.9, 3.8, 0.4))
    for i, x in enumerate(WALLS):
        r.collider(f"Wand{i}", (x, 1.9, -0.55), (0.3, 3.8, 4.0))
