"""s01 Traktormast (TractorMast): the beam mast of every chain, 1 x 1 m foot, beam core at 3.2 m.

Drop-in for Assets/_Game/Art/Models/TractorMast.fbx. Origin = foot centre on the ground, +z = front (the yaw of the node).

CONCEPT  A surveying instrument on a signal post: four outriggers with screw jacks, an octagonal cast housing, a square steel
post with cladding, a coil under a lifting jacket, a flywheel, and on top a fork that carries the emitter ring around the
beam core. Silhouette from 20 m: wide cross foot, thin post, thick coil, disc, open ring with a barrel to the front.
Materials: cast iron and worn steel; orange = jacks, jacket band, bearing caps, emitter bezel, claw tips; cyan = working light;
violet = beam core only.

WHAT MOVES                      signal      why
    Luefter       Spin z        power       cooling fan of the housing runs while the chain is linked
    Signalfluegel Turn z        power       semaphore arm: hangs down = not linked, raised = linked (readable from far)
    Spulenmantel  Slide -y      working     jacket sinks and bares the glowing coil windings: throughput
    Fokusring0..2 Bob z         working     focus rings pump along the beam one after the other
    Fangklaue0..2 Turn          working     catch claws on the receiving side open
    Ring          code          -           flywheel under the fork, 90 deg/s about y (BeamNetwork)
    Strahlkern    code          -           scaled 0.88 .. 1.67 (breathing, cargo flash)
    Schwenkgabel  code (new)    -           yaws towards the next node of the chain, 0 = +z
    Strahlkopf    code (new)    -           pitches towards the next node, -60 .. 60 degrees
    Statusleuchte code (new)    -           white band lamp around the post, ready for the state tint (the mast has none today)
States: idle/not linked = arm down, jacket up, claws shut; linked = arm up, fan on; carrying = coil bare, rings pumping, claws
open; blocked = arm up, but jacket up and claws shut again.

The game looks up Strahlkern (pivot exactly (0, 3.2, 0) = BeamNetwork.OrbHeight, also GravLift and ModelLibraryTests) and Ring.
"""
import math

from mathutils import Vector

import s01_formen as F
import s_hilfe as S
from s01_formen import Stift, X, Y, Z, at, cut_rect, move, schlicht

NAME = "TractorMast"
DESCRIPTION = ("Traktormast: Fuss 1 x 1 m, Strahlkern bei 3,2 m (BeamNetwork.OrbHeight). Vier Ausleger mit Schraubfuessen, Achteckgehaeuse mit "
               "Luefter, Stahlpfosten mit Signalfluegel und Bandleuchte, Spule unter Hubmantel, Schwungring, Schwenkgabel mit kippbarem Strahlkopf.")
DEVICE = True
CATEGORY = ""                       # Assets/_Game/Art/Models/TractorMast.fbx
SIZE = 3.6
FOOTPRINT = (1.0, 1.0)
HEIGHT = 3.6
LEVELS = 0
PARTS = ("Mast", "Strahlkern", "Ring", "Statusleuchte", "Schwenkgabel", "Strahlkopf")
ANCHORS = ()
CORE = (0.0, 3.2, 0.0)
PIVOTS = {"Strahlkern": CORE, "Strahlkopf": CORE, "Schwenkgabel": (0.0, 2.66, 0.0)}
BOUNDS = ((-0.56, 0.0, -0.56), (0.56, 3.6, 0.56))
BUDGET = (8000, 14682)              # s_hilfe: least and most of level 0 (125 % of the old 11746)
LEVEL_BUDGET = (14682, 5138, 1174)
AO_REACH = 0.2
CLEAR = (("emitter crystal", (-0.15, 3.05, -0.15), (0.15, 3.35, 0.15), ("Strahlkern",)),)
CODE_NAMES = {"Strahlkern": "BeamNetworkViews.SpawnLook/Animate (Core: scale 0.88..1.67), GravLift (core.position), ModelLibraryTests (y = 3.2)",
              "Ring": "BeamNetworkViews.SpawnLook/Animate (Ring: Rotate y 90 deg/s)",
              "Schwenkgabel": "new: yaw towards the next node (local y, 0 = +z)", "Strahlkopf": "new: pitch towards the next node (local x, positive = down)",
              "Statusleuchte": "new use: tint by the state of the chain (hoppers only today)"}
REPLACES = "TractorMast.fbx of ENTSCHEIDUNGEN #249"

AUDIT_MOVES = (
    ("Ring", "spin", Y, 0, 360),
    ("Strahlkern", "scale", (1, 1, 1), 0.88, F.FLASH),
    ("Schwenkgabel", "spin", Y, 0, 360),
    ("Strahlkopf", "turn", X, -60.0, 60.0),
)
AUDIT_GROUPS = (
    {"name": "Zielen und foerdern", "poses": (
        dict(name="tief", turns={"Strahlkopf": (X, 60), "Schwenkgabel": (Y, 40), "Fangklaue0": 34, "Fangklaue1": 34, "Fangklaue2": 34},
             slides={"Fokusring0": (0, 0, 0.01), "Fokusring1": (0, 0, -0.01), "Fokusring2": (0, 0, 0.01), "Spulenmantel": (0, -0.3, 0)},
             scales={"Strahlkern": (F.FLASH,) * 3}),
        dict(name="hoch", turns={"Strahlkopf": (X, -60), "Schwenkgabel": (Y, 200), "Fangklaue0": 34, "Fangklaue1": 34, "Fangklaue2": 34},
             slides={"Fokusring0": (0, 0, -0.01), "Fokusring1": (0, 0, 0.01), "Fokusring2": (0, 0, -0.01), "Spulenmantel": (0, -0.3, 0)},
             scales={"Strahlkern": (F.FLASH,) * 3}),
        dict(name="halb", turns={"Strahlkopf": (X, 25), "Schwenkgabel": (Y, 95), "Fangklaue0": 17, "Fangklaue1": 17, "Fangklaue2": 17, "Signalfluegel": 40},
             slides={"Spulenmantel": (0, -0.15, 0)}),
    )},
)

VIEWS = (
    ("vorne", (3.3, 2.5, 4.6), (0, 1.75, 0), 42, (1.05, 0, 0.75, 210)),
    ("hinten", (-3.0, 2.2, -4.6), (0, 1.75, 0), 42, None),
    ("kopf", (1.05, 3.65, 1.25), (0, 3.0, 0), 42, None),
    ("kopfh", (-1.15, 3.35, -1.25), (0, 3.0, 0), 42, None),
    ("fuss", (1.25, 1.0, 1.45), (0, 0.42, 0), 42, None),
    ("mitte", (0.95, 1.9, 1.5), (0, 1.75, 0), 46, None),
)
WORK_VIEWS = (("kopf", (1.05, 3.65, 1.25), (0, 3.0, 0), 42, None), ("vorne", (3.3, 2.5, 4.6), (0, 1.75, 0), 42, (1.05, 0, 0.75, 210)),
              ("mitte", (0.95, 1.9, 1.5), (0, 1.75, 0), 46, None))
WORK = {"power": 1, "working": 1}
WORK_SECONDS = 0.35


def fuss(r, p):
    b = Stift(p)
    b.eck((0, 0, 0), Y, [(0, 0), (0.29, 0), (0.29, 0.045), (0.265, 0.07), (0, 0.07)], "graphite", lv=2)
    b.eck((0, 0, 0), Y, [(0, 0.05), (0.215, 0.05), (0.215, 0.40), (0.175, 0.475), (0, 0.475)], "hull_shade", lv=2)
    b.eck((0, 0, 0), Y, schlicht(0.19, 0.232, 0.085, 0.125), "graphite_dark", lv=1, closed=True)
    b.eck((0, 0, 0), Y, schlicht(0.19, 0.226, 0.365, 0.388), "graphite_dark", lv=0, closed=True)
    for i, a, rad, tan in S.around(4, 45):
        f = b.frame((0, 0, 0), rad, Y, tan)
        # outrigger: web between two straps, sloped towards the screw jack
        f.plate([(0.14, 0.055), (0.505, 0.055), (0.505, 0.150), (0.44, 0.165), (0.17, 0.335), (0.14, 0.335)], -0.020, 0.020, "hull_dark", 0.004, lv=2)
        f.plate([(0.18, 0.040), (0.50, 0.040), (0.50, 0.064), (0.18, 0.064)], -0.043, 0.043, "graphite", 0.005, lv=1)
        f.plate([(0.172, 0.320), (0.440, 0.151), (0.502, 0.137), (0.502, 0.159), (0.449, 0.171), (0.185, 0.340)], -0.043, 0.043, "graphite", 0, lv=0)
        for u, v in ((0.24, 0.200), (0.32, 0.115)):
            for w in (-1, 1):
                f.screw((u, v, w * 0.020), (0, 0, w), 0.010)
        # screw jack with its foot
        f.tube((0.545, 0.045, 0), (0.545, 0.185, 0), 0.044, "safety", 12, chamfer=0.006, lv=2)
        f.stab((0.545, 0.175, 0), (0.545, 0.262, 0), 0.016, "chrome", 10, lv=1)
        f.stab((0.500, 0.250, 0), (0.590, 0.250, 0), 0.008, "graphite", 6)
        f.lathe((0.545, 0, 0), Y, [(0, 0), (0.084, 0), (0.084, 0.022), (0.056, 0.036), (0.052, 0.052), (0, 0.052)] if b.lod < 2 else
                [(0, 0), (0.084, 0), (0.070, 0.045), (0, 0.045)], "graphite", 16, lv=2)
    # fan housing in front
    c = Vector((0, 0.245, 0))
    b.tube((0, 0.245, 0.15), (0, 0.245, 0.224), 0.092, "graphite", 24, chamfer=0.004, lv=1)
    b.reif((0, 0.245, 0), Z, F.profil(b, 0.074, 0.100, 0.214, 0.256, 0.005, F.aussen), "hull_dark", 24, lv=1)
    for k in range(3):
        d = Vector((math.cos(math.pi * k / 3), math.sin(math.pi * k / 3), 0))
        b.stab(c - d * 0.080 + Vector((0, 0, 0.2495)), c + d * 0.080 + Vector((0, 0, 0.2495)), 0.0045, "iron", 6)
    b.tube((0, 0.245, 0.244), (0, 0.245, 0.259), 0.016, "safety", 10, chamfer=0, lv=0)
    fan = move(r, "Luefter", (0, 0.245, 0.234), p, "Spin", Z, 420, "power", "cooling fan of the housing: runs while the chain is linked")
    q = Stift(fan)
    q.tube((0, 0.245, 0.227), (0, 0.245, 0.240), 0.018, "graphite_dark", 10, chamfer=0, lv=0)
    for i, a, rad, tan in F.rund_z(5, 90):
        f = q.sub(S.bone_frame(tuple(c + Vector((0, 0, 0.2335)) + rad * 0.041), tuple(rad), tan, Z))
        f.box((0, 0, 0), (0.052, 0.026, 0.004), "chrome", rot=(14, 0, 0), bevel=0, lv=0)
    # service door at the back, louvres on both sides
    h = b.frame((0, 0.235, -0.1985), (-1, 0, 0), Y, (0, 0, -1))
    h.plate(cut_rect(-0.066, 0.066, -0.092, 0.110, 0.018), -0.010, 0.012, "hull_dark", 0.004, lv=1)
    for v in (-0.055, 0.070):
        h.tube((-0.070, v - 0.016, 0.010), (-0.070, v + 0.016, 0.010), 0.008, "graphite", 8, chamfer=0, lv=0)
    h.box((0.042, 0.005, 0.016), (0.014, 0.050, 0.014), "safety", bevel=0.003, lv=0)
    h.span((-0.040, 0.026), (0.062, 0.074), (0.008, 0.016), "glow_cyan", 0, lv=0)
    h.plate([(-0.030, -0.050), (0.018, -0.050), (-0.006, -0.008)], 0.008, 0.0155, "hazard", 0, lv=0)
    for s in (-1, 1):
        v = b.frame((s * 0.1985, 0.235, 0), (0, 0, s), Y, (s, 0, 0))
        v.plate(cut_rect(-0.062, 0.062, -0.085, 0.100, 0.014), -0.010, 0.007, "graphite_dark", 0.002, lv=1)
        for k in range(5):
            v.box((0, -0.058 + k * 0.033, 0.010), (0.100, 0.022, 0.006), "hull_dark", rot=(-28, 0, 0), bevel=0, lv=0)


def pfosten(r, p):
    b = Stift(p)
    e = 0.075
    b.plan = b.frame((0, 0, 0), X, Z, Y)
    b.plan.plate(cut_rect(-e, e, -e, e, 0.020), 0.44, 2.03, "graphite", 0, lv=2)
    for y, h, rr, col in ((0.468, 0.060, 0.135, "graphite_dark"), (1.235, 0.050, 0.122, "safety"), (1.690, 0.030, 0.122, "graphite_dark")):
        k = 0.008
        b.eck((0, y, 0), Y, [(0.055, 0), (rr - k, 0), (rr, k), (rr, h - k), (rr - k, h), (0.055, h)] if b.lod == 0 else schlicht(0.055, rr, 0, h), col, lv=1, closed=True)
    # steel cladding, bolted on all four sides, working light in the sides
    for n, (u, w) in enumerate(((X, Z), ((0, 0, -1), X), ((-1, 0, 0), (0, 0, -1)), (Z, (-1, 0, 0)))):
        f = b.frame((0, 0, 0), u, Y, w)
        for v0, v1 in ((0.545, 1.215), (1.305, 1.465)):
            f.plate(cut_rect(-0.049, 0.049, v0, v1, 0.014), e - 0.010, e + 0.011, "hull_shade", 0.003 if v0 < 1 else 0, lv=1)
            for u0 in (-0.036, 0.036):
                for v in (v0 + 0.030, v1 - 0.030)[:2 if v0 < 1 else 0]:
                    f.screw((u0, v, e + 0.011), Z, 0.007)
        if n % 2:
            f.plate(cut_rect(-0.016, 0.016, 0.640, 1.120, 0.010), e + 0.006, e + 0.015, "graphite_dark", 0, lv=0)
            f.span((-0.008, 0.008), (0.655, 1.105), (e + 0.010, e + 0.019), "glow_cyan", 0, lv=1)
    # control box in front
    m = b.frame((0, 0.960, e + 0.008), X, Y, Z)
    m.plate(cut_rect(-0.072, 0.072, -0.105, 0.105, 0.022), 0.0, 0.055, "hull_dark", 0.008, lv=1)
    m.plate(cut_rect(-0.052, 0.052, 0.000, 0.078, 0.010), 0.050, 0.0615, "window", 0, lv=0)
    for k, w in enumerate((0.070, 0.045, 0.058)):
        m.span((-0.040, -0.040 + w), (0.014 + k * 0.020, 0.022 + k * 0.020), (0.058, 0.066), "glow_cyan", 0, lv=0)
    for k, col in enumerate(("safety", "hazard", "graphite_dark")):
        m.tube((-0.034 + k * 0.034, -0.042, 0.050), (-0.034 + k * 0.034, -0.042, 0.066), 0.011, col, 8, chamfer=0, lv=0)
    m.span((-0.050, 0.050), (-0.088, -0.070), (0.050, 0.0615), "graphite", 0, lv=0)
    # cable from the housing up the back
    b.hose([(0.0, 0.395, -0.150), (0.0, 0.500, -0.170), (0.0, 0.600, -0.108), (0.0, 1.640, -0.108), (0.0, 1.660, -0.040)], 0.013, "hose", 0.06, 8, lv=1)
    for y in (0.72, 1.02, 1.40, 1.60):
        b.box((0, y, -0.098), (0.046, 0.024, 0.050), "graphite_dark", bevel=0.003, lv=0)
    # band lamp
    lamp = r.part("Statusleuchte", pivot=(0, 1.590, 0), parent=p)
    Stift(lamp).eck((0, 0, 0), Y, schlicht(0.070, 0.112, 1.535, 1.645), "lamp", lv=2, closed=True)
    for y in (1.515, 1.645):
        b.eck((0, y, 0), Y, schlicht(0.060, 0.122, 0, 0.020), "graphite_dark", lv=0, closed=True)


def signal(r, p):
    """Semaphore arm on the +x side: hangs along the post, rises when the chain is linked."""
    b = Stift(p)
    piv = Vector((0.172, 1.385, 0))
    b.box((0.105, 1.385, 0), (0.100, 0.060, 0.050), "graphite", bevel=0.006, lv=1)
    for w in (-1, 1):
        b.box((0.166, 1.385, w * 0.026), (0.050, 0.050, 0.014), "graphite", bevel=0.003, lv=0)
    arm = move(r, "Signalfluegel", tuple(piv), p, "Turn", Z, 82, "power", "semaphore arm rises while the chain is linked and hangs down when it is not", ease=3)
    q = Stift(arm).frame(piv, X, Y, Z)
    q.tube((0, 0, -0.016), (0, 0, 0.016), 0.024, "iron", 12, chamfer=0.003, lv=1)
    q.plate([(-0.016, 0.0), (-0.016, -0.265), (0.016, -0.265), (0.016, 0.0)], -0.008, 0.008, "safety", 0.002, lv=2)
    q.tube((0, -0.300, -0.011), (0, -0.300, 0.011), 0.058, "safety", 16, chamfer=0.003, lv=2)
    for w in (-1, 1):
        q.tube((0, -0.300, w * 0.008), (0, -0.300, w * 0.0155), 0.042, "white", 16, chamfer=0, lv=1)
        q.tube((0, -0.300, w * 0.012), (0, -0.300, w * 0.0205), 0.022, "glow_cyan", 10, chamfer=0, lv=0)


def spule(r, p):
    b = Stift(p)
    b.lathe((0, 0, 0), Y, [(0, 1.990), (0.110, 1.990), (0.110, 2.016), (0.092, 2.026), (0, 2.026)], "graphite", 24, lv=1)
    b.tube((0, 2.02, 0), (0, 2.37, 0), 0.080, "graphite_dark", 24, chamfer=0, lv=2)
    for k in range(5):
        b.torus((0, 2.060 + k * 0.058, 0), Y, 0.098, 0.022, "glow_cyan", 18, 6, lv=0)
    if b.lod == 1:
        b.reif((0, 0, 0), Y, schlicht(0.070, 0.116, 2.045, 2.310), "glow_cyan", 24, lv=1)
    b.lathe((0, 0, 0), Y, [(0, 2.345), (0.150, 2.345), (0.172, 2.360), (0.172, 2.380), (0.110, 2.412), (0, 2.412)], "graphite", 28, lv=2)
    b.tube((0, 2.40, 0), (0, 2.594, 0), 0.055, "iron", 16, chamfer=0, lv=2)
    jacket = move(r, "Spulenmantel", (0, 2.180, 0), p, "Slide", Y, -0.30, "working", "coil jacket sinks and bares the glowing windings while cargo runs", ease=3)
    q = Stift(jacket)
    q.reif((0, 0, 0), Y, F.profil(q, 0.146, 0.166, 2.032, 2.328, 0.006, F.aussen), "hull_shade", 28, lv=2)
    q.reif((0, 0, 0), Y, schlicht(0.156, 0.176, 2.050, 2.090), "safety", 28, lv=1)
    q.reif((0, 0, 0), Y, schlicht(0.156, 0.174, 2.288, 2.308), "graphite_dark", 28, lv=0)
    for i, a, rad, tan in S.around(8, 22.5):
        f = q.frame(at(rad, 0.162, 0), tan, Y, rad)
        f.box((0, 2.189, 0.002), (0.020, 0.180, 0.018), "graphite", bevel=0, lv=0)
    for i, a, rad, tan in S.around(4, 45):
        f = q.frame(at(rad, 0.135, 0), tan, Y, rad)
        f.box((0, 2.310, 0.002), (0.026, 0.024, 0.036), "chrome", bevel=0, lv=0)


def schwungring(r, p):
    ring = r.part("Ring", pivot=(0, 2.500, 0), parent=p)
    q = Stift(ring)
    c = (0, 2.500, 0)
    q.reif(c, Y, F.profil(q, 0.074, 0.112, -0.050, 0.050, 0.006, F.aussen), "graphite", 16, lv=1)
    q.reif(c, Y, F.profil(q, 0.268, 0.310, -0.034, 0.034, 0.008, F.aussen), "hull_shade", 36, lv=2)
    q.reif(c, Y, schlicht(0.300, 0.3155, -0.010, 0.010), "glow_cyan", 36, lv=0)
    for i, a, rad, tan in S.around(6, 0):
        f = q.frame(c, rad, Y, tan)
        f.plate([(0.100, -0.030), (0.280, -0.016), (0.280, 0.016), (0.100, 0.030)], -0.010, 0.010, "hull_dark", 0.003, lv=2 if i % 2 == 0 else 1)
        f = q.frame(c, *[Vector(v) for v in (S.around(6, 30)[i][2], Y, S.around(6, 30)[i][3])])
        f.box((0.300, 0, 0), (0.044, 0.082, 0.062), "safety" if i % 2 else "graphite", bevel=0.006, lv=1)


def build(r):
    S.setup(r, __import__(__name__))
    p = r.part("Mast")
    fuss(r, p)
    pfosten(r, p)
    signal(r, p)
    spule(r, p)
    schwungring(r, p)
    fork = F.schwenkgabel(r, p, CORE, 2.66, 0.415)
    head = F.strahlkopf(r, fork, CORE, ring=(0.230, 0.300, 0.058),
                        linsen=((0.192, 0.158, 0.212, 0.032), (0.256, 0.146, 0.200, 0.032), (0.318, 0.134, 0.188, 0.030)),
                        maul=(0.350, 0.374, 0.180, 0.264), stangen=(0.249, 0.011), klauen=(0.268, -0.074, 0.235, 27, 34), zapfen=(0.290, 0.328, 0.040))
    F.strahlkern(r, head, CORE, 0.112)
