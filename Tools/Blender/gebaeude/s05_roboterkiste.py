"""s05 Roboterkiste (RobotBox): the box at the edge of a robot's zone. The robot unloads what it digs into it, beam chains
draw from it (ENTSCHEIDUNGEN #237, #252). It holds the material of the robot, not the robot itself: a drill robot is 1.9 m
wide, the box beside it 1.2 m.

Built at UNIT size in the local coordinates of Machines/MiningRobotFleet.BuildBox; the game spawns it and scales the root by
RobotBox.Scale(class) (1.2 / 1.7 / 2.4):
    origin = foot centre, +z = towards the robot, edge 1 m, lid at 0.62 m
    Leuchte        lamp, tinted by ShowBox (mint drawn, amber full, violet not drawn, grey idle); white
    anchor Auslass the outlet where the beam leaves = (0.32, RobotBox.OutletHeight 1.1, -0.32), the lamp's centre
    Fuellstand     fill column on the +x side, pivot at its foot: scale y = fill 0..1 (rest pose = full), set by ShowBox
    collider       the code's BoxCollider (centre y 0.36, 1.04 x 0.72 x 1.04)

CONCEPT  A small freight container: corner posts with orange castings, corrugated steel walls, stencils on the front, a
double folding lid, behind it the deck with the outlet tower. Silhouette from 20 m: low ribbed box with orange corners and
one lamp on a stalk; with the lid open two roofs stand on its edges. Materials: worn steel frame, dark corrugated walls,
cast iron deck, orange = castings, clamps, hinges; cyan = hold light and socket; the lamp is white for the game's tint.

WHAT MOVES                       signal      why
    Riegel0..1       Turn x      working     clamps on the front let go and fold forward
    Deckelklappe0..1 Turn z      working     outer lid leaves swing up on the side walls
    Deckelblatt0..1  Turn z      working     inner leaves fold down against them: the mouth is free, nothing sweeps outwards
    Hubboden         Slide y     working     the tray with the ore rises on four guide rods up to the mouth
    Auslassklaue0..2 Turn        working     cage around the lamp opens where the beam leaves
    Auslassring      Spin y      working     coil ring of the outlet spins while a chain draws
    Luefter          Spin x      power       cooling fan runs while the robot is placed
    Fuellstand       code        fill        scale y (MiningRobotFleet.ShowBox)
    Leuchte          code        -           tint
"""
import math

from mathutils import Vector

import s01_formen as F
import s_hilfe as S
from s01_formen import Stift, X, Y, Z, at, cut_rect, move, schlicht

NAME = "RobotBox"
DESCRIPTION = ("Roboterkiste in Einheitsgroesse (Spiel skaliert mit RobotBox.Scale 1,2 / 1,7 / 2,4): Frachtkiste mit Eckbeschlaegen und Wellblech, "
               "zweimal zwei Faltdeckel, Riegel, Hubboden mit Ladung, Fuellstandsfenster, Luefter, Ladebuchse, Auslassturm mit Leuchte bei (0,32 | 1,1 | -0,32).")
DEVICE = True
CATEGORY = "Machines"
SIZE = 1.25
FOOTPRINT = (1.04, 1.04)
HEIGHT = 1.25
LEVELS = 0
PARTS = ("Korpus", "Leuchte", "Fuellstand")
ANCHORS = ("Auslass",)
OUTLET = (0.32, 1.1, -0.32)
PIVOTS = {"Auslass": OUTLET, "Leuchte": OUTLET, "Fuellstand": (0.5, 0.12, 0.0)}
BOUNDS = ((-0.53, 0.0, -0.53), (0.53, 1.26, 0.53))
BUDGET = (8000, 10010)              # s_hilfe: least and most of level 0 (125 % of the old 8008)
LEVEL_BUDGET = (10010, 3503, 800)
AO_REACH = 0.1
CLEAR = (("outlet lamp", (0.27, 1.05, -0.37), (0.37, 1.15, -0.27), ("Leuchte",)),
         ("cargo room under the closed lid", (-0.33, 0.375, -0.08), (0.33, 0.590, 0.37), ()))
CODE_NAMES = {"Leuchte": "MiningRobotFleet.BuildBox/ShowBox (unit.BoxLamp tint, all levels)", "Fuellstand": "MiningRobotFleet.ShowBox (unit.BoxFill: scale y)",
              "Auslass": "MiningRobotFleet.OutletOf (0.32, OutletHeight, -0.32) x Scale", "Korpus": "body (old primitive name)"}
REPLACES = "RobotBox.fbx of ENTSCHEIDUNGEN #252"

AUDIT_MOVES = (("Fuellstand", "stretch", Y, 0.001, 1.0),)
KLAUEN = [f"Auslassklaue{i}" for i in range(3)]
AUDIT_GROUPS = (
    {"name": "Oeffnen", "poses": tuple(
        dict(name=f"offen {o}", turns={"Deckelklappe0": 80 * o, "Deckelklappe1": -80 * o, "Deckelblatt0": -150 * o, "Deckelblatt1": 150 * o,
                                       "Riegel0": 110 * o, "Riegel1": 110 * o, **{n: 32 * o for n in KLAUEN}},
             slides={"Hubboden": (0, 0.19 * o, 0)})
        for o in (0.02, 0.04, 0.07, 0.1, 0.15, 0.2, 0.35, 0.5, 0.75, 1.0))},
)

VIEWS = (
    ("vorne", (1.75, 1.35, 2.25), (0, 0.5, 0), 40, (-1.35, 0, 0.3, 140)),
    ("hinten", (-1.7, 1.45, -2.0), (0.05, 0.55, 0), 40, None),
    ("links", (-2.1, 1.0, 1.5), (0, 0.5, 0), 38, None),
    ("rechts", (2.3, 0.9, -0.5), (0, 0.5, 0), 38, None),
    ("auslass", (1.05, 1.45, 0.25), (0.25, 0.95, -0.3), 42, None),
    ("front", (0.1, 0.65, 2.0), (0, 0.42, 0), 38, None),
)
WORK_VIEWS = (
    ("vorne", (1.75, 1.35, 2.25), (0, 0.5, 0), 40, (-1.35, 0, 0.3, 140)),
    ("innen", (0.35, 1.9, 1.35), (0, 0.45, 0.1), 40, None),
    ("links", (-2.1, 1.0, 1.5), (0, 0.5, 0), 38, None),
)
WORK = {"power": 1, "working": 1, "fill": 0.55}
WORK_SECONDS = 0.3

DECK, HINGE, PIV_Y = 0.605, 0.432, 0.628          # top of the frame; lid hinges
SIDES = {"front": ((0, 0, 1), (-1, 0, 0)), "back": ((0, 0, -1), (1, 0, 0)), "right": ((1, 0, 0), (0, 0, 1)), "left": ((-1, 0, 0), (0, 0, -1))}


def rahmen(part, aussen, innen, y0, y1, color, e=0.0, lv=None):
    """Closed frame around y: outline `aussen` and opening `innen` (same number of points (x, z)), chamfer e on the outer edges."""
    if lv is not None and part.tool.lod > lv:
        return
    n = len(aussen)
    k = [max(abs(x) for x, _ in aussen), max(abs(z) for _, z in aussen)]
    small = [(x * (1 - e / k[0]), z * (1 - e / k[1])) for x, z in aussen]
    rows = [(small, y0), (aussen, y0 + e), (aussen, y1 - e), (small, y1), (innen, y1), (innen, y0)] if e and part.tool.lod == 0 else [(aussen, y0), (aussen, y1), (innen, y1), (innen, y0)]
    verts = [(x, y, z) for pts, y in rows for x, z in pts]
    faces = []
    for r in range(len(rows)):
        s = (r + 1) % len(rows)
        for i in range(n):
            j = (i + 1) % n
            faces.append((r * n + i, r * n + j, s * n + j, s * n + i))
    top = faces[(len(rows) - 3) * n]
    a, b, c = (Vector(verts[i]) for i in top[:3])
    if (b - a).cross(c - a).y < 0:
        faces = [f[::-1] for f in faces]
    part.add((verts, faces), None, color, keep=True)


def eckig(x0, x1, z0, z1, c):
    """Eight cornered rectangle."""
    return [(x0 + c, z0), (x1 - c, z0), (x1, z0 + c), (x1, z1 - c), (x1 - c, z1), (x0 + c, z1), (x0, z1 - c), (x0, z0 + c)]


def seite(b, name):
    """Frame on a side: u to the right seen from outside, v up, w outwards."""
    w, left = (Vector(v) for v in SIDES[name])
    return b.frame((0, 0, 0), -left, Y, w)


def korpus(r):
    p = r.part("Korpus")
    b = Stift(p)
    # floor, posts, top frame with the mouth of the hold
    rahmen(p, eckig(-0.500, 0.500, -0.500, 0.500, 0.030), eckig(-0.300, 0.300, -0.300, 0.300, 0.030), 0.040, 0.105, "hull_shade", 0.008, lv=2)
    b.box((0, 0.082, 0), (0.900, 0.030, 0.900), "graphite_dark", bevel=0, lv=1)
    rahmen(p, eckig(-0.502, 0.502, -0.502, 0.502, 0.030), eckig(-0.405, 0.405, -0.115, 0.410, 0.020), 0.552, DECK, "hull_shade", 0.008, lv=2)
    for sx in (-1, 1):
        for sz in (-1, 1):
            b.box((sx * 0.456, 0.330, sz * 0.456), (0.080, 0.480, 0.080), "hull_shade", bevel=0.008, lv=1)
            for y0, y1 in ((0.0, 0.082), (0.545, 0.618)):
                c = Vector((sx * 0.479, (y0 + y1) / 2, sz * 0.479))
                b.box(tuple(c), (0.088, y1 - y0, 0.088), "safety", bevel=0.008, lv=2)
                for w, u in (((sx, 0, 0), Z), ((0, 0, sz), X)):
                    f = b.frame(c + Vector(w) * 0.044, u, Y, w)
                    f.plate(cut_rect(-0.022, 0.022, -0.013, 0.013, 0.009), -0.003, 0.002, "graphite_dark", 0, lv=0)
    # corrugated walls
    for name in SIDES:
        w, left = (Vector(v) for v in SIDES[name])
        f = b.frame((0, 0, 0), left, w, Y)
        if b.lod == 0:
            pts = [(-0.435, 0.428), (0.435, 0.428)]
            for k in range(7):
                m = 0.360 - k * 0.120
                pts += [(m + 0.045, 0.450), (m + 0.028, 0.476), (m - 0.028, 0.476), (m - 0.045, 0.450)]
        else:
            pts = [(-0.435, 0.428), (0.435, 0.428), (0.435, 0.470), (-0.435, 0.470)]
        f.plate(pts, 0.095, 0.562, "hull_dark", 0, lv=2)
    # bulkhead between hold and machine room, light strips below the mouth
    b.box((0, 0.330, -0.140), (0.870, 0.480, 0.024), "graphite", bevel=0, lv=1)
    b.box((0, 0.520, -0.126), (0.640, 0.016, 0.012), "glow_cyan", bevel=0, lv=1)
    for s in (-1, 1):
        b.box((s * 0.426, 0.520, 0.150), (0.012, 0.016, 0.380), "glow_cyan", bevel=0, lv=1)
    for x in (-0.386, 0.386):
        for z in (-0.050, 0.350):
            b.stab((x, 0.090, z), (x, 0.575, z), 0.011, "chrome", 8, lv=0)
    for x in (-0.420, 0.420):
        for z in (0.075, 0.230):
            b.box((x, 0.300, z), (0.024, 0.400, 0.026), "graphite", bevel=0, lv=0)
    # bolts along the frames, lashing eyes on the posts
    for name in SIDES:
        f = seite(b, name)
        for u in (-0.300, -0.100, 0.100, 0.300):
            if name != "front" or abs(u) < 0.2:
                f.screw((u, 0.5785, 0.502), Z, 0.009)
        for u in (-0.390, 0.390):
            f.screw((u, 0.0725, 0.500), Z, 0.009)
    for name in ("left", "right"):
        f = seite(b, name)
        for u in (-0.456, 0.456):
            f.box((u, 0.300, 0.498), (0.030, 0.040, 0.012), "graphite", bevel=0, lv=0)
            f.torus((u, 0.282, 0.507), Z, 0.020, 0.0055, "safety", 14, 6, lv=0)
    return p


def schilder(r, p):
    b = Stift(p)
    # front: stencil plate with "this side up", bar field and hazard strip
    f = seite(b, "front")
    f.plate(cut_rect(-0.300, 0.300, 0.165, 0.440, 0.030), 0.468, 0.486, "hull_shade", 0.004, lv=1)
    for u, v in ((-0.278, 0.200), (0.278, 0.200), (-0.278, 0.405), (0.278, 0.405)):
        f.screw((u, v, 0.486), Z, 0.009)
    for u in (-0.200, -0.105):
        f.plate([(u - 0.012, 0.250), (u + 0.012, 0.250), (u + 0.012, 0.330), (u + 0.036, 0.330), (u, 0.390), (u - 0.036, 0.330), (u - 0.012, 0.330)], 0.483, 0.4885, "safety", 0, lv=1)
    f.span((-0.240, -0.065), (0.215, 0.232), (0.483, 0.4885), "safety", 0, lv=0)
    for k, (u, w) in enumerate(((0.000, 0.014), (0.026, 0.006), (0.044, 0.020), (0.074, 0.006), (0.092, 0.010), (0.116, 0.022), (0.150, 0.006), (0.168, 0.014))):
        f.span((u, u + w), (0.215, 0.290), (0.483, 0.4880), "graphite_dark", 0, lv=0)
    f.plate(cut_rect(0.000, 0.182, 0.316, 0.390, 0.012), 0.483, 0.492, "graphite", 0, lv=0)
    f.span((0.014, 0.110), (0.332, 0.374), (0.489, 0.4945), "glow_cyan", 0, lv=0)
    for k in range(2):
        f.tube((0.136 + k * 0.026, 0.353, 0.489), (0.136 + k * 0.026, 0.353, 0.496), 0.008, "glow_amber" if k else "glow_mint", 8, chamfer=0, lv=0)
    f.hazard((0, 0.128, 0.478), (0.700, 0.034, 0.022), 9, lv=1)
    # fork pockets in the floor frame, front and back
    for name in ("front", "back"):
        g = seite(b, name)
        for u in (-0.210, 0.210):
            g.plate(cut_rect(u - 0.080, u + 0.080, 0.050, 0.095, 0.010), 0.490, 0.5045, "graphite_dark", 0, lv=0)
    # back: service hatch, charging sockets
    g = seite(b, "back")
    g.plate(cut_rect(-0.200, 0.200, 0.190, 0.430, 0.026), 0.468, 0.486, "hull_shade", 0.004, lv=1)
    for u in (-0.175, 0.175):
        for v in (0.215, 0.405):
            g.screw((u, v, 0.486), Z, 0.009)
    for k in range(4):
        g.span((-0.130, 0.040), (0.262 + k * 0.032, 0.276 + k * 0.032), (0.483, 0.490), "graphite_dark", 0, lv=0)
    g.tube((0.110, 0.320, 0.480), (0.110, 0.320, 0.500), 0.040, "graphite", 16, chamfer=0.003, lv=0)
    g.reif((0.110, 0.320, 0), Z, schlicht(0.024, 0.036, 0.497, 0.507), "safety", 16, lv=0)
    g.tube((0.110, 0.320, 0.495), (0.110, 0.320, 0.503), 0.012, "glow_cyan", 8, chamfer=0, lv=0)
    g.hose([(0.110, 0.345, 0.488), (0.110, 0.385, 0.512), (0.150, 0.470, 0.512), (0.150, 0.560, 0.495)], 0.011, "hose", 0.03, 6, lv=0)
    # grab rails left and right
    for name, u0 in (("left", 0.250), ("right", -0.250)):
        g = seite(b, name)
        g.hose([(u0 - 0.080, 0.480, 0.462), (u0 - 0.080, 0.480, 0.505), (u0 + 0.080, 0.480, 0.505), (u0 + 0.080, 0.480, 0.462)], 0.010, "safety", 0.02, 6, lv=0)


def deckel(r, p):
    b = Stift(p)
    for i, s in enumerate((-1, 1)):
        for z0, z1 in ((-0.100, -0.050), (0.120, 0.180), (0.350, 0.400)):
            b.tube((s * HINGE, PIV_Y, z0), (s * HINGE, PIV_Y, z1), 0.0145, "graphite", 8, chamfer=0, lv=0)
            b.box((s * (HINGE + 0.004), 0.610, (z0 + z1) / 2), (0.030, 0.024, z1 - z0 - 0.008), "graphite", bevel=0, lv=0)
        leaf = move(r, f"Deckelklappe{i}", (s * HINGE, PIV_Y, 0.150), p, "Turn", Z, -s * 80, "working", "outer lid leaf swings up on the side wall while robot or chain work", ease=3)
        q = Stift(leaf)
        q.box((s * 0.3235, 0.6225, 0.150), (0.200, 0.025, 0.566), "hull_shade", bevel=0.005, lv=2)
        for z in (-0.080, 0.035, 0.265, 0.380):
            q.box((s * 0.325, 0.6365, z), (0.150, 0.010, 0.032), "graphite", bevel=0, lv=0)
        q.box((s * 0.325, 0.6365, 0.150), (0.120, 0.010, 0.130), "petrol", bevel=0, lv=1)
        for x in (0.240, 0.405):
            for z in (-0.112, 0.412):
                q.screw((s * x, 0.635, z), Y, 0.008)
        for z0, z1 in ((-0.046, 0.116), (0.184, 0.346)):
            q.tube((s * HINGE, PIV_Y, z0), (s * HINGE, PIV_Y, z1), 0.0125, "safety", 8, chamfer=0, lv=0)
            q.box((s * 0.4225, PIV_Y - 0.002, (z0 + z1) / 2), (0.018, 0.014, z1 - z0 - 0.012), "safety", bevel=0, lv=0)
        inner = move(r, f"Deckelblatt{i}", (s * 0.2180, 0.6095, 0.150), leaf, "Turn", Z, s * 150, "working", "inner lid leaf folds down against the outer one: the mouth is free", ease=3)
        q = Stift(inner)
        q.box((s * 0.1080, 0.6225, 0.150), (0.208, 0.025, 0.566), "hull_shade", bevel=0.005, lv=2)
        for z in (-0.080, 0.035, 0.265, 0.380):
            q.box((s * 0.115, 0.6365, z), (0.140, 0.010, 0.032), "graphite", bevel=0, lv=0)
        q.box((s * 0.0250, 0.6365, 0.150), (0.026, 0.010, 0.500), "safety", bevel=0, lv=1)
        q.hose([(s * 0.080, 0.626, 0.385), (s * 0.080, 0.662, 0.385), (s * 0.150, 0.662, 0.385), (s * 0.150, 0.626, 0.385)], 0.0065, "safety", 0.012, 6, lv=0)
        for x in (0.030, 0.185):
            for z in (-0.112, 0.412):
                q.screw((s * x, 0.635, z), Y, 0.008)
        for z in (0.000, 0.300):
            q.box((s * 0.1950, 0.6385, z), (0.026, 0.014, 0.050), "graphite", bevel=0, lv=0)
        # clamp in front: lever on a bearing block, hook over the leaf
        piv = (s * 0.330, 0.572, 0.518)
        for k in (-1, 1):
            b.box((piv[0] + k * 0.027, 0.572, 0.507), (0.012, 0.036, 0.040), "graphite", bevel=0.003, lv=0)
        clamp = move(r, f"Riegel{i}", piv, p, "Turn", X, 110, "working", "clamp lets go of the lid and folds forward; same ease as the lid, so the hook also clears the leaf while closing", ease=3)
        q = Stift(clamp)
        q.tube((piv[0] - 0.036, piv[1], piv[2]), (piv[0] + 0.036, piv[1], piv[2]), 0.0055, "chrome", 8, chamfer=0, lv=0)
        f = q.frame((piv[0], 0, 0), (0, 0, -1), Y, X)          # u = -z, v = y
        f.plate([(-0.523, 0.560), (-0.513, 0.560), (-0.509, 0.570), (-0.508, 0.632), (-0.492, 0.645), (-0.418, 0.645), (-0.418, 0.656), (-0.496, 0.657), (-0.527, 0.638), (-0.527, 0.570)], -0.017, 0.017, "safety", 0.003, lv=1)


def ladung(r, p):
    tray = move(r, "Hubboden", (0, 0.175, 0.150), p, "Slide", Y, 0.190, "working", "tray with the ore rises on the guide rods up to the mouth", ease=2.5)
    b = Stift(tray)
    b.box((0, 0.175, 0.150), (0.700, 0.020, 0.470), "graphite", bevel=0, lv=1)
    rahmen(tray, eckig(-0.358, 0.358, -0.093, 0.393, 0.020), eckig(-0.338, 0.338, -0.073, 0.373, 0.014), 0.160, 0.215, "hull_shade", 0.004, lv=0)
    for x in (-1, 1):
        for z in (-0.050, 0.350):
            b.box((x * 0.378, 0.188, z), (0.050, 0.046, 0.044), "safety", bevel=0.004, lv=0)
    # ore: the biggest lumps in the middle, all sunk into the floor of the tray
    for x, z, rr, c, a in ((-0.235, 0.040, 0.085, "iron", 10), (-0.060, 0.090, 0.098, "brass", 40), (0.130, 0.030, 0.082, "graphite_dark", 70), (0.255, 0.145, 0.074, "iron", 25),
                           (0.080, 0.215, 0.100, "iron", 55), (-0.110, 0.275, 0.086, "graphite_dark", 15), (-0.260, 0.215, 0.070, "brass", 80), (0.225, 0.300, 0.064, "brass", 5)):
        t = math.radians(a)
        q = b.frame((x, 0.178 + rr * 0.55, z), (math.cos(t), 0.18, math.sin(t)), (0, 1, 0), (-math.sin(t), 0, math.cos(t)))
        q.lathe((0, 0, 0), Y, [(0, -rr * 0.62), (rr * 0.72, -rr * 0.50), (rr, rr * 0.10), (rr * 0.66, rr * 0.72), (0, rr * 0.90)], c, 7, lv=0 if rr < 0.08 else 1)


def seiten(r, p):
    b = Stift(p)
    # fan on the left wall
    c = Vector((-0.468, 0.300, -0.060))
    out = Vector((-1, 0, 0))
    b.reif(tuple(c), out, F.profil(b, 0.108, 0.136, -0.020, 0.040, 0.005, F.aussen), "graphite", 28, lv=1)
    b.tube(tuple(c - out * 0.010), tuple(c + out * 0.012), 0.114, "graphite_dark", 20, chamfer=0, lv=1)
    b.reif(tuple(c), out, schlicht(0.112, 0.126, 0.036, 0.045), "safety", 28, lv=0)
    for k in range(3):
        a = math.radians(30 + 60 * k)
        d = Vector((0, math.cos(a), math.sin(a)))
        b.stab(c + out * 0.043 - d * 0.115, c + out * 0.043 + d * 0.115, 0.0035, "iron", 6)
    fan = move(r, "Luefter", tuple(c + out * 0.024), p, "Spin", X, 380, "power", "cooling fan runs while the robot is placed")
    q = Stift(fan)
    q.tube(tuple(c + out * 0.014), tuple(c + out * 0.034), 0.026, "safety", 10, chamfer=0, lv=0)
    for k in range(6):
        a = math.radians(60 * k)
        d = Vector((0, math.cos(a), math.sin(a)))
        g = q.frame(c + out * 0.024, d, out.cross(d), out)
        g.loft([[(u, -h, -t - 0.0012), (u, h, t - 0.0012), (u, h, t + 0.0012), (u, -h, -t + 0.0012)] for u, h, t in ((0.020, 0.012, 0.006), (0.065, 0.024, 0.006), (0.100, 0.026, 0.004))],
               "hull_shade", 0, lv=0)
    # fill window on the right wall
    f = seite(b, "right")
    f.plate(cut_rect(-0.085, 0.085, 0.088, 0.442, 0.020), 0.440, 0.484, "graphite", 0.004, lv=1)
    f.plate(cut_rect(-0.050, 0.050, 0.108, 0.422, 0.010), 0.480, 0.4885, "window", 0, lv=1)
    for s in (-1, 1):
        f.box((s * 0.068, 0.265, 0.493), (0.022, 0.340, 0.028), "hull_shade", bevel=0.004, lv=0)
        f.box((0, 0.265 + s * 0.163, 0.493), (0.112, 0.016, 0.024), "hull_shade", bevel=0, lv=0)
    for k in range(5):
        v = 0.135 + k * 0.0625
        f.box((0.074, v, 0.507), (0.026, 0.007, 0.006), "white" if k < 4 else "safety", bevel=0, lv=0)
    col = move(r, "Fuellstand", (0.5, 0.12, 0), p, "Stretch", Y, 1, "fill", "fill column: scale y = box fill 0..1, rest = full; the box code sets it (unit.BoxFill), not PartMotion")
    Stift(col).box((0.4985, 0.2625, 0), (0.013, 0.285, 0.078), "glow_amber", bevel=0, lv=1)


def auslass(r, p):
    b = Stift(p)
    x, z = OUTLET[0], OUTLET[2]
    # deck with tread bars, tower, supply lines
    rahmen(p, eckig(-0.440, 0.440, -0.440, -0.150, 0.030), eckig(-0.040, 0.040, -0.300, -0.290, 0.002), 0.590, 0.622, "hull_dark", 0.005, lv=1)
    for k in range(4):
        b.box((-0.340 + k * 0.105, 0.623, -0.295), (0.050, 0.010, 0.210), "graphite", bevel=0, lv=0)
    b.eck((x, 0, z), Y, [(0, 0.595), (0.128, 0.595), (0.128, 0.655), (0.092, 0.700), (0.064, 0.720), (0.064, 0.900), (0, 0.900)] if b.lod < 2 else
          [(0, 0.595), (0.120, 0.595), (0.064, 0.720), (0.050, 1.044), (0, 1.044)], "hull_dark", lv=2)
    b.eck((x, 0, z), Y, schlicht(0.110, 0.134, 0.622, 0.644), "safety", lv=1, closed=True)
    for i, a, rad, tan in S.around(4, 0):
        f = b.frame(Vector((x, 0, z)), rad, Y, tan)
        f.plate([(0.052, 0.705), (0.100, 0.690), (0.066, 0.860), (0.052, 0.880)], -0.008, 0.008, "graphite", 0, lv=0)
    b.screws((x, 0.655, z), Y, 0.111, 8, 0.009, "iron", math.pi / 8)
    b.torus((x, 0.885, z), Y, 0.066, 0.010, "brass", 20, 6, lv=0)
    b.tube((x, 0.890, z), (x, 1.000, z), 0.036, "chrome", 12, chamfer=0, lv=1)
    b.lathe((x, 0, z), Y, [(0, 0.985), (0.062, 0.985), (0.080, 0.997), (0.080, 1.008), (0.052, 1.020), (0.046, 1.044), (0, 1.044)], "graphite", 20, lv=1)
    b.hose([(x - 0.070, 0.660, z + 0.020), (x - 0.160, 0.680, z + 0.050), (x - 0.215, 0.650, z + 0.070), (x - 0.220, 0.600, z + 0.070)], 0.013, "hose", 0.05, 6, lv=0)
    b.tube((x - 0.220, 0.612, z + 0.070), (x - 0.220, 0.636, z + 0.070), 0.021, "safety", 10, chamfer=0, lv=0)
    ring = move(r, "Auslassring", (x, 0.940, z), p, "Spin", Y, 220, "working", "coil ring of the outlet spins while a chain draws from the box")
    q = Stift(ring)
    c = (x, 0.940, z)
    q.reif(c, Y, F.profil(q, 0.046, 0.098, -0.022, 0.022, 0.006, F.aussen), "graphite_dark", 24, lv=1)
    q.reif(c, Y, schlicht(0.092, 0.103, -0.008, 0.008), "glow_cyan", 24, lv=1)
    for i, a, rad, tan in S.around(3, 0):
        f = q.frame(c, rad, Y, tan)
        f.box((0.086, 0, 0), (0.044, 0.056, 0.040), "safety", bevel=0.004, lv=0)
    # cage of three claws around the lamp
    for i, a, rad, tan in S.around(3, 60):
        rad = Vector(rad)
        hinge = Vector((x, 1.003, z)) + rad * 0.084
        t = tuple(round(v, 5) + 0.0 for v in rad.cross(Vector(Y)) * -1)
        claw = move(r, f"Auslassklaue{i}", tuple(hinge), p, "Turn", t, 32, "working", "claw of the lamp cage opens where the beam leaves the box", ease=4)
        f = Stift(claw).frame((x, 0, z), rad, Y, rad.cross(Vector(Y)))
        f.tube((0.084, 1.003, -0.016), (0.084, 1.003, 0.016), 0.012, "safety", 8, chamfer=0, lv=0)
        f.plate([(0.080, 1.006), (0.093, 1.004), (0.122, 1.060), (0.128, 1.120), (0.104, 1.190), (0.060, 1.232), (0.054, 1.224), (0.092, 1.182), (0.113, 1.118), (0.108, 1.066)],
                -0.010, 0.010, "hull_shade", 0.002, lv=1)
        f.plate([(0.087, 1.177), (0.112, 1.188), (0.062, 1.242), (0.046, 1.222)], -0.013, 0.013, "safety", 0, lv=0)
    lamp = r.part("Leuchte", pivot=OUTLET, parent=p)
    q = Stift(lamp)
    q.lathe(OUTLET, Y, [(0, -0.068), (0.036, -0.062), (0.060, -0.036), (0.070, 0), (0.060, 0.036), (0.036, 0.062), (0, 0.070)] if q.lod == 0 else
            [(0, -0.068), (0.060, -0.036), (0.060, 0.036), (0, 0.070)], "lamp", 24, lv=2)
    r.anchor("Auslass", OUTLET, p)


def build(r):
    S.setup(r, __import__(__name__))
    p = korpus(r)
    schilder(r, p)
    deckel(r, p)
    ladung(r, p)
    seiten(r, p)
    auslass(r, p)
