"""s03 Schwebeknoten (HoverNode): the Mk IV mast that floats in place, emitter at 3.2 m above its anchor.

Drop-in for Assets/_Game/Art/Models/Logistics/HoverNode.fbx. Origin = the node's anchor point (where a normal mast would
stand; a hovering node may hang in the air), +z = front (the node's yaw). Nothing is drawn below 0.95 m.
The game looks up (Logistics/BeamNetwork.cs, Tests/PlayMode/HoverNodePlayTests.cs):
    Strahlkern     beam emitter, pivot exactly at (0, 3.2, 0) = BeamNetwork.OrbHeight; scaled by the game
    Ring           turned about its local y by the game
    Schale_LOD0    the shell (the play test checks that it exists); it is the body here, its simpler levels are the
                   kit's Schale_LOD0__L1 / __L2 (the old Schale_LOD1 / _LOD2 objects are gone)
    Feld           the tractor field from the shell down towards the anchor (kept name)

Look: Mk IV, sleeker than the masts but of the same family: pearl shell split by a window band in which the crystal floats,
violet bands, four stabiliser fins, a crown of three lens petals on the dome, a field ring under the nozzle and a ladder of
halo rings down to the anchor. No hazard stripes.
"""
import math

from mathutils import Vector

import s_hilfe as S
from s_hilfe import Pen, X, Y, Z, around, at, move  # noqa: F401

NAME = "HoverNode"
DESCRIPTION = ("Schwebeknoten Mk IV: Anker am Ursprung, Strahlkern bei 3,2 m (BeamNetwork.OrbHeight). Perlmuttschale mit Fensterband, "
               "vier Stabilisatorflossen, Linsenkrone mit drei Blenden, Feldring, Haloleiter bis 1 m ueber dem Anker.")
DEVICE = True
CATEGORY = "Logistics"
SIZE = 3.1
FOOTPRINT = (1.2, 1.2)
HEIGHT = 4.0
LEVELS = 0
PARTS = ("Schale_LOD0", "Strahlkern", "Ring", "Feld")
ANCHORS = ()
CORE = (0.0, 3.2, 0.0)
PIVOTS = {"Strahlkern": CORE, "Schale_LOD0": CORE, "Feld": (0.0, 0.0, 0.0)}
BOUNDS = ((-0.86, 0.95, -0.86), (0.86, 4.02, 0.86))
BUDGET = (8000, 15000)
AO_REACH = 0.18
CLEAR = (("emitter crystal", (-0.1, 3.06, -0.1), (0.1, 3.34, 0.1), ("Strahlkern",)),
         ("below the field", (-0.9, -0.5, -0.9), (0.9, 0.95, 0.9), ()))
CODE_NAMES = {"Strahlkern": "BeamNetwork.BuildProps (Cores: scale; Orb = anchor + 3.2 m)", "Ring": "BeamNetwork.BuildProps (Rings: Rotate y)",
              "Schale_LOD0": "HoverNodePlayTests (model shown)", "Feld": "old field name"}
REPLACES = "HoverNode.fbx of logistics/models_hover_node.py: Schale_LOD0..2, Ring, Strahlkern, Feld under the root HoverNode"

WIN = (3.07, 3.345)                # window band: the crystal floats in it, the beam leaves through it
CROWN = 3.86

VIEWS = (
    ("vorne", (3.4, 3.7, 4.6), (0, 2.6, 0), 42, (1.25, 0, 0.7, 210)),
    ("seite", (6.2, 2.5, 0.0), (0, 2.3, 0), 40, (0.0, 0, 1.3, 90)),
    ("nah", (1.3, 3.6, 1.6), (0, 3.28, 0), 44, None),
    ("unten", (1.7, 1.7, 1.9), (0, 2.75, 0), 50, None),
)
WORK_VIEWS = (
    ("nah", (1.3, 3.6, 1.6), (0, 3.28, 0), 44, None),
    ("vorne", (3.4, 3.7, 4.6), (0, 2.6, 0), 42, (1.25, 0, 0.7, 210)),
)
WORK = {"power": 1, "working": 1, "fill": 0.6, "swing": 0.6}
WORK_SECONDS = 0.3


def shell(r):
    p = r.part("Schale_LOD0", pivot=CORE)
    b = Pen(p)
    # lower bowl
    b.lathe((0, 0, 0), Y, [(0.07, 2.47), (0.15, 2.505), (0.27, 2.6), (0.42, 2.735), (0.55, 2.87), (0.622, 2.97), (0.646, 3.025),
                           (0.64, 3.055), (0.6, 3.07), (0.3, 3.075), (0.22, 3.072), (0.19, 3.035), (0, 3.035)], "pearl", 48, lv=2)
    b.ring((0, 0, 0), Y, 0.618, 0.652, 2.94, 2.99, "violet", 48, lv=1)
    b.ring((0, 0, 0), Y, 0.634, 0.652, 3.03, 3.044, "glow_violet", 48, lv=0)
    b.ring((0, 0, 0), Y, 0.36, 0.38, 2.668, 2.69, "pearl_shade", 40, lv=0)
    # nozzle under the bowl
    b.lathe((0, 0, 0), Y, [(0, 2.37), (0.065, 2.372), (0.1, 2.4), (0.125, 2.45), (0.12, 2.5)], "graphite", 24, lv=1)
    b.ring((0, 0, 0), Y, 0.04, 0.07, 2.36, 2.375, "glow_cyan", 20, lv=1)
    # window posts with light strips, pedestal of the crystal
    for i, a, rad, tan in around(3, 30):
        yaw = (0, -math.degrees(a), 0)
        b.box(at(rad, 0.585, (WIN[0] + WIN[1]) / 2), (0.06, WIN[1] - WIN[0] + 0.02, 0.06), "violet_dark", rot=yaw, bevel=0.012, lv=1)
        b.box(at(rad, 0.617, (WIN[0] + WIN[1]) / 2), (0.01, WIN[1] - WIN[0] - 0.06, 0.022), "glow_violet", rot=yaw, bevel=0, lv=0)
    b.lathe((0, 0, 0), Y, [(0.21, 3.076), (0.19, 3.04), (0.12, 3.036), (0.1, 3.03), (0, 3.03)], "graphite", 28, lv=1)
    b.ring((0, 0, 0), Y, 0.175, 0.19, 3.045, 3.06, "glow_violet", 24, lv=0)
    b.lathe((0, 0, 0), Y, [(0, 3.375), (0.12, 3.375), (0.19, 3.37), (0.21, 3.342)], "graphite", 28, lv=1)
    # upper dome
    b.lathe((0, 0, 0), Y, [(0, 3.38), (0.19, 3.38), (0.22, 3.345), (0.58, 3.345), (0.636, 3.36), (0.648, 3.395), (0.61, 3.49), (0.52, 3.6), (0.39, 3.7), (0.25, 3.775),
                           (0.16, 3.805), (0.15, 3.82), (0, 3.82)], "pearl", 48, lv=2)
    b.ring((0, 0, 0), Y, 0.63, 0.654, 3.345, 3.39, "violet", 48, lv=1)
    for i, a, rad, tan in around(4, 0):
        slope, normal = Vector(rad) * -0.633 + Vector((0, 0.774, 0)), Vector(rad) * 0.774 + Vector((0, 0.633, 0))
        e = b.sub(S.bone_frame(at(rad, 0.565, 3.555), tan, tuple(slope), tuple(normal)))
        e.plate(S.cut_rect(-0.07, 0.07, -0.03, 0.03, 0.02), -0.01, 0.018, "violet_dark", 0.004, lv=0)
        e.plate(S.cut_rect(-0.05, 0.05, -0.012, 0.012, 0.008), 0.018, 0.024, "glow_mint", 0, lv=0)
    # crown socket with its lens
    b.lathe((0, 0, 0), Y, [(0.17, 3.8), (0.185, 3.83), (0.175, 3.86), (0.14, 3.87), (0.08, 3.87), (0, 3.87)], "violet_dark", 28, lv=1)
    b.ring((0, 0, 0), Y, 0.175, 0.19, 3.815, 3.835, "safety", 28, lv=0)
    b.lathe((0, 0, 0), Y, [(0, 3.86), (0.1, 3.86), (0.075, 3.9), (0, 3.915)], "glow_violet", 16, lv=1)
    return p


def crown(r, p):
    for i, a, rad, tan in around(3, 90):
        hinge = at(rad, 0.15, 3.865)
        blade = move(r, f"Blende{i}", hinge, p, "Turn", tan, 55, "working", "crown petal opens outwards while cargo runs through the beam")
        Pen(blade).leaf(hinge, rad, 0.17, 0.23, -28, "pearl", tip="violet", glow=None, thick=0.016, bow=0.02, curl=0.02, lv=1)


def fins(r, p):
    for i, a, rad, tan in around(4, 0):
        root = at(rad, 0.46, 2.79)
        fin = move(r, f"Flosse{i}", root, p, "Sway", tan, 7, "always", "stabiliser fin trims to and fro; neighbours a quarter cycle apart",
                   rate=0.25, delay=0.25)
        q = Pen(fin)
        q.fin(root, rad, [(-0.12, -0.16), (-0.03, 0.08), (0.08, 0.1), (0.32, -0.1), (0.38, -0.24), (0.32, -0.28), (0.1, -0.22)], 0.034, "violet",
              edge="glow_mint", lv=1)
        q.fin(root, rad, [(0.05, -0.04), (0.2, -0.1), (0.24, -0.18), (0.08, -0.12)], 0.05, "pearl_shade", lv=0)
        q.drum(root, tan, 0.035, 0.07, "graphite", 12, 0, lv=1)


def field(r, p):
    ring = move(r, "Feldring", (0, 2.44, 0), p, "Spin", Y, -120, "power", "field ring under the nozzle turns while the chain is linked")
    q = Pen(ring)
    q.ring((0, 2.42, 0), Y, 0.13, 0.215, 0.0, 0.04, "graphite_dark", 32, lv=1)
    for i, a, rad, tan in around(6, 0):
        q.box(at(rad, 0.172, 2.463), (0.05, 0.008, 0.03), "glow_mint", rot=(0, -math.degrees(a), 0), bevel=0, lv=0)
    f = move(r, "Feld", (0, 0, 0), p, "Spin", Y, 40, "always", "tractor field: halo rings down to the anchor turn slowly")
    q = Pen(f)
    q.tube((0, 1.0, 0), (0, 2.38, 0), 0.012, "glow_cyan", 8, r1=0.022, lv=2)
    for k, (y, rr) in enumerate(((2.2, 0.16), (1.86, 0.14), (1.52, 0.12), (1.18, 0.1))):
        q.torus((0, y, 0), Y, rr, 0.011, "glow_cyan", 24, 4, lv=1 if k < 3 else 0)
        for i, a, rad, tan in around(3, 40 * k):
            q.bead(at(rad, rr, y), 0.022, "glow_white", lv=0)


def emitter(r, p):
    ring = move(r, "Ring", CORE, p, "Spin", Y, 90, "always", "halo ring floats around the window band; BeamNetwork turns it today (Rings)")
    q = Pen(ring)
    q.lathe((0, 0, 0), Y, [(0.74, 3.18), (0.79, 3.182), (0.802, 3.195), (0.802, 3.205), (0.79, 3.218), (0.74, 3.22), (0.728, 3.2)], "pearl", 48, lv=2)
    q.ring((0, 0, 0), Y, 0.724, 0.736, 3.188, 3.212, "glow_violet", 48, lv=1)
    for i, a, rad, tan in around(3, 30):
        q.lathe(at(rad, 0.77, 3.2), Y, [(0, -0.05), (0.03, -0.045), (0.045, 0), (0.03, 0.045), (0, 0.05)], "violet", 12, lv=1)
        q.ring(at(rad, 0.77, 3.2), Y, 0.04, 0.05, -0.008, 0.008, "glow_mint", 12, lv=0)
    core = move(r, "Strahlkern", CORE, p, "Swell", (1, 1, 1), 0.55, "working",
                "the game scales the crystal: breathing 12 % always, flash up to +55 % when a packet passes (BeamNetwork.Flash)")
    c = Pen(core)
    c.gem(CORE, 0.135, "glow_violet", 10, 1.05, lv=2)
    c.ring(CORE, Y, 0.11, 0.14, -0.012, 0.012, "glow_white", 20, lv=1)


def build(r):
    S.setup(r, __import__(__name__))
    p = shell(r)
    crown(r, p)
    fins(r, p)
    field(r, p)
    emitter(r, p)
