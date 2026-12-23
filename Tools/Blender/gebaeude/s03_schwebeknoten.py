"""s03 Schwebeknoten (HoverNode): the beam mast that floats in place, beam core 3.2 m above its anchor.

Drop-in for Assets/_Game/Art/Models/Logistics/HoverNode.fbx. Origin = the node's anchor point (where a mast would stand; the
node may hang over water or in the air), +z = front (the node's yaw). Nothing is drawn below 0.95 m.

CONCEPT  The mast's head without the mast: fork and emitter ring sit on an octagonal engine block that four ducted lift pods
carry. Below the block two rings run against each other, a big one and a small one, then the field nozzle, from which the
field vortex reaches down towards the anchor. Silhouette from 20 m: the ring in its fork as on the mast, four round pods in
a cross, a cone pointing to the ground, air below. Materials: worn steel ducts, cast iron block, orange bands on the pods so
that the cross is seen from every side, cyan = working light, the white band lamp shares its place with the mast.

WHAT MOVES                      signal      why
    Triebwerk0..3 Sway radial   always      lift pods trim about their arms, a quarter cycle apart: it visibly balances
    Hubrotor0..3  Spin y        always      rotors, neighbours against each other
    Gegenring     Spin y        always      stabiliser ring, -90 deg/s against the Ring the game turns (+90)
    Feld          Spin y        always      field vortex: helical strands seem to stream down
    Klappe0..3    Turn          power       cooling flaps of the engine block open when the chain is linked
    Gondel        Slide y       working     the field nozzle sinks and bares the glowing coil while cargo runs
    Fokusring0..2 Bob z         working     focus rings pump along the beam, a wave from the core outwards
    Fangklaue0..2 Turn          working     claws on the receiving side open
    Ring          code          -           stabiliser ring, 90 deg/s about y (BeamNetwork)
    Strahlkern    code          -           scaled 0.88 .. 1.67
    Schwenkgabel  code (new)    -           yaws towards the next node, 0 = +z
    Strahlkopf    code (new)    -           pitches towards the next node, -60 .. 60 degrees

The game looks up Strahlkern (pivot exactly (0, 3.2, 0) = BeamNetwork.OrbHeight), Ring, Schale_LOD0 (HoverNodePlayTests; the
body of the model, its levels are Schale_LOD0__L1 / __L2).
"""
from mathutils import Vector

import s01_formen as F
import s_hilfe as S
from s01_formen import Stift, X, Y, Z, at, cut_rect, move, schlicht

NAME = "HoverNode"
DESCRIPTION = ("Schwebeknoten: Anker am Ursprung, Strahlkern bei 3,2 m (BeamNetwork.OrbHeight). Achteckiger Triebwerksblock mit vier "
               "Mantelhubrotoren, Schwenkgabel und Strahlkopf wie der Traktormast, zwei gegenlaeufige Ringe, Feldduese mit Spule, Feldwirbel bis 1 m ueber dem Anker.")
DEVICE = True
CATEGORY = "Logistics"
SIZE = 3.1
FOOTPRINT = (1.2, 1.2)
HEIGHT = 4.0
LEVELS = 0
PARTS = ("Schale_LOD0", "Strahlkern", "Ring", "Feld", "Schwenkgabel", "Strahlkopf", "Statusleuchte")
ANCHORS = ()
CORE = (0.0, 3.2, 0.0)
PIVOTS = {"Strahlkern": CORE, "Strahlkopf": CORE, "Schale_LOD0": CORE, "Feld": (0.0, 0.0, 0.0), "Schwenkgabel": (0.0, 2.66, 0.0)}
BOUNDS = ((-0.86, 0.95, -0.86), (0.86, 4.02, 0.86))
BUDGET = (8000, 12810)              # s_hilfe: least and most of level 0 (125 % of the old 10248)
LEVEL_BUDGET = (12810, 4483, 1024)
AO_REACH = 0.18
CLEAR = (("emitter crystal", (-0.15, 3.05, -0.15), (0.15, 3.35, 0.15), ("Strahlkern",)),
         ("below the field", (-0.9, -0.5, -0.9), (0.9, 0.95, 0.9), ()))
CODE_NAMES = {"Strahlkern": "BeamNetworkViews.SpawnLook/Animate (Core: scale; Orb = anchor + 3.2 m)", "Ring": "BeamNetworkViews (Ring: Rotate y 90 deg/s)",
              "Schale_LOD0": "HoverNodePlayTests (model shown)", "Feld": "kept name of the field",
              "Schwenkgabel": "new: yaw towards the next node (local y, 0 = +z)", "Strahlkopf": "new: pitch towards the next node (local x, positive = down)",
              "Statusleuchte": "new use: tint by the state of the chain (hoppers only today)"}
REPLACES = "HoverNode.fbx of ENTSCHEIDUNGEN #249"

AUDIT_MOVES = (
    ("Ring", "spin", Y, 0, 360),
    ("Strahlkern", "scale", (1, 1, 1), 0.88, F.FLASH),
    ("Schwenkgabel", "spin", Y, 0, 360),
    ("Strahlkopf", "turn", X, -60.0, 60.0),
)
KLAUEN = [f"Fangklaue{i}" for i in range(3)]
AUDIT_GROUPS = (
    {"name": "Zielen und foerdern", "poses": tuple(
        dict(name=f"kippen {k} gieren {g}", turns={"Strahlkopf": (X, k), "Schwenkgabel": (Y, g), "Ring": (Y, g), "Gegenring": -g, **{n: 34 * o for n in KLAUEN},
                                                    **{f"Klappe{i}": 38 for i in range(4)}, **{f"Triebwerk{i}": 5 * s for i in range(4)}},
             slides={"Fokusring0": (0, 0, 0.01 * s), "Fokusring1": (0, 0, -0.01 * s), "Fokusring2": (0, 0, 0.01 * s), "Gondel": (0, -0.1 * o, 0)},
             scales={"Strahlkern": (F.FLASH,) * 3})
        for k, g, o, s in ((60, 40, 1.0, 1), (-60, 200, 1.0, -1), (60, 135, 0.5, -1), (25, 95, 0.25, 1)))},
)

VIEWS = (
    ("vorne", (3.0, 3.3, 4.1), (0, 2.25, 0), 42, (-1.5, 0, 0.3, 160)),
    ("hinten", (-2.7, 2.9, -3.9), (0, 2.25, 0), 42, None),
    ("nah", (1.15, 3.35, 1.55), (0, 2.75, 0), 46, None),
    ("unten", (1.5, 1.15, 1.8), (0, 2.1, 0), 46, None),
    ("oben", (0.9, 4.4, 1.6), (0, 2.6, 0), 42, None),
)
WORK_VIEWS = (
    ("vorne", (3.0, 3.3, 4.1), (0, 2.25, 0), 42, (-1.5, 0, 0.3, 160)),
    ("unten", (1.5, 1.15, 1.8), (0, 2.1, 0), 46, None),
)
WORK = {"power": 1, "working": 1}
WORK_SECONDS = 0.3

POD_R, POD_Y = 0.610, 2.330


def block(r, p):
    b = Stift(p)
    # engine block with the seat of the fork, column of the rings below
    b.eck((0, 0, 0), Y, [(0, 2.125), (0.215, 2.125), (0.300, 2.200), (0.300, 2.460), (0.235, 2.525), (0.115, 2.525), (0.095, 2.545), (0.095, 2.618), (0, 2.618)], "hull_dark", lv=2)
    b.eck((0, 0, 0), Y, schlicht(0.105, 0.150, 2.515, 2.550), "safety", lv=0, closed=True)
    b.eck((0, 0, 0), Y, schlicht(0.285, 0.312, 2.430, 2.452), "graphite", lv=0, closed=True)
    b.tube((0, 2.135, 0), (0, 1.700, 0), 0.066, "graphite", 14, chamfer=0, lv=2)
    lamp = r.part("Statusleuchte", pivot=(0, 2.215, 0), parent=p)
    Stift(lamp).eck((0, 0, 0), Y, schlicht(0.270, 0.316, 2.196, 2.234), "lamp", lv=2, closed=True)
    for i, a, rad, tan in S.around(4, 45):
        # arm with cuff, supply line on top of it
        f = b.frame(at(rad, 0, POD_Y), rad, Y, tan)
        f.tube((0.265, 0, 0), (0.368, 0, 0), 0.034, "chrome", 8, chamfer=0, lv=1)
        f.tube((0.270, 0, 0), (0.300, 0, 0), 0.062, "graphite", 10, chamfer=0, lv=0)
        b.hose([tuple(f.at(q)) for q in ((0.238, 0.088, 0.030), (0.335, 0.122, 0.030), (0.352, 0.026, 0.006))], 0.010, "hose", 0.03, 4, lv=0)
    for i, a, rad, tan in S.around(4, 0):
        # cooling bays on the four main faces; the flap hangs on the upper edge and lifts outwards
        face = 0.300 * F.C8
        f = b.frame(at(rad, face, 0), tan, Y, rad)
        f.plate(cut_rect(-0.092, 0.092, 2.252, 2.422, 0.014), -0.010, 0.005, "graphite_dark", 0, lv=0)
        for k in range(2):
            f.span((-0.072, 0.072), (2.282 + k * 0.058, 2.306 + k * 0.058), (0.002, 0.009), "glow_cyan", 0, lv=0)
        hinge = f.at((0, 2.408, 0.018))
        axis = tuple(round(c, 5) + 0.0 for c in Vector(rad).cross(Vector(Y)) * -1)
        flap = move(r, f"Klappe{i}", tuple(hinge), p, "Turn", tuple(-c + 0.0 for c in axis), 38, "power", "cooling flap of the engine block opens when the chain is linked", ease=2.5)
        q = Stift(flap).frame(at(rad, face, 0), tan, Y, rad)
        q.plate(cut_rect(-0.080, 0.080, 2.262, 2.402, 0.012), 0.013, 0.023, "hull_shade", 0.003, lv=1)
        q.tube((-0.074, 2.408, 0.018), (0.074, 2.408, 0.018), 0.0085, "safety", 8, chamfer=0, lv=0)
        q.span((-0.050, 0.050), (2.284, 2.296), (0.021, 0.027), "graphite", 0, lv=0)
        q.span((-0.050, 0.050), (2.308, 2.320), (0.021, 0.027), "graphite", 0, lv=0)
    # sensor eye in front below the fork
    f = b.frame((0, 2.492, 0.235), X, Y, Z)
    f.box((0, 0, 0.010), (0.090, 0.050, 0.070), "graphite", bevel=0.006, lv=1)
    f.tube((0, 0, 0.040), (0, 0, 0.062), 0.019, "iron", 12, chamfer=0, lv=0)
    f.lathe((0, 0, 0.060), Z, [(0, 0), (0.013, 0), (0.008, 0.006), (0, 0.007)], "glow_cyan", 10, lv=0)


def ringe(r, p):
    ring = r.part("Ring", pivot=(0, 2.030, 0), parent=p)
    F.speichenring(Stift(ring), 2.030, 0.300, 0.365, 0.030, 0.112, 4, 45)
    gegen = move(r, "Gegenring", (0, 1.935, 0), p, "Spin", Y, -90, "always", "stabiliser ring runs against the Ring above it")
    F.speichenring(Stift(gegen), 1.935, 0.205, 0.262, 0.026, 0.106, 3)
    # coil on the column and the nozzle that covers it
    b = Stift(p)
    for k in range(3):
        b.torus((0, 1.850 - k * 0.046, 0), Y, 0.066, 0.019, "glow_cyan", 12, 5, lv=0)
    g = move(r, "Gondel", (0, 1.760, 0), p, "Slide", Y, -0.100, "working", "field nozzle sinks and bares the glowing coil while cargo runs", ease=3)
    q = Stift(g)
    q.lathe((0, 0, 0), Y, [(0, 1.655), (0.062, 1.655), (0.070, 1.620), (0.100, 1.620), (0.158, 1.700), (0.158, 1.868), (0.150, 1.876), (0.112, 1.876), (0.112, 1.690), (0, 1.690)]
            if q.lod < 2 else [(0, 1.620), (0.100, 1.620), (0.158, 1.700), (0.158, 1.876), (0, 1.876)], "hull_dark", 18, lv=2)
    q.reif((0, 0, 0), Y, schlicht(0.150, 0.166, 1.805, 1.835), "safety", 18, lv=1)
    q.lathe((0, 0, 0), Y, [(0, 1.646), (0.050, 1.646), (0.050, 1.660), (0, 1.660)], "glow_cyan", 16, lv=0)
    q.tube((0, 1.680, 0), (0, 1.850, 0), 0.026, "chrome", 10, chamfer=0, lv=0)
    for i, a, rad, tan in S.around(6, 30):
        f = q.frame((0, 0, 0), rad, Y, tan)
        f.box((0.158, 1.752, 0), (0.016, 0.070, 0.022), "graphite", bevel=0, lv=0)


def build(r):
    S.setup(r, __import__(__name__))
    p = r.part("Schale_LOD0", pivot=CORE)
    block(r, p)
    for i, a, rad, tan in S.around(4, 45):
        F.hubtriebwerk(r, p, i, rad, tan, POD_R, POD_Y, 0.186, 0.232, 0.340)
    ringe(r, p)
    F.feldwirbel(r, p, 0.985, 1.470, 0.170, 420)
    fork = F.schwenkgabel(r, p, CORE, 2.66, 0.415, kabel=False)
    head = F.strahlkopf(r, fork, CORE, ring=(0.230, 0.300, 0.058),
                        linsen=((0.192, 0.158, 0.212, 0.032), (0.256, 0.146, 0.200, 0.032), (0.318, 0.134, 0.188, 0.030)),
                        maul=(0.350, 0.374, 0.180, 0.264), stangen=(0.249, 0.011), klauen=(0.268, -0.074, 0.235, 27, 34), zapfen=(0.290, 0.328, 0.040), fein=0.75)
    F.strahlkern(r, head, CORE, 0.112)
