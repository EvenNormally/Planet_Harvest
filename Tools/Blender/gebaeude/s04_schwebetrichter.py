"""s04 Schwebetrichter (HoverHopper): the Mk IV hopper that floats over its anchor, emitter at 1.25 m. A Mk IV water chain
uses it as its Saugmast as well.

Drop-in for Assets/_Game/Art/Models/Logistics/HoverHopper.fbx. Origin = the anchor point on the ground, +z = front.
The game looks up (Logistics/BeamNetwork.cs, Tests/PlayMode/HoverNodePlayTests.cs):
    Strahlkern     beam emitter, pivot exactly at (0, 1.25, 0) = BeamNetwork.HopperHeight; scaled by the game
    Ring           turned about its local y by the game
    Statusleuchte  tinted every frame by the game: a white band lamp around the bowl
    Schale_LOD0    the shell (the play test checks that it exists); body of the model, levels Schale_LOD0__L1 / __L2
    Feld           the tractor cushion under the bowl (kept name)
New, optional for the game:
    Kennring       white lip of the intake, to be tinted water blue for a Saugmast (today nothing tells it apart)
    anchor Einlass where packets are drawn in

Look: the hover node's family: pearl bowl with violet bands, four intake petals, impeller in the throat, the emitter ring
with claws, a slanted sight strip with a fill marker in front, three stabiliser fins and three small thrusters below, halo
rings as the cushion field.
"""
import math

from mathutils import Vector

import s_hilfe as S
from s_hilfe import Pen, X, Y, Z, around, at, move  # noqa: F401

NAME = "HoverHopper"
DESCRIPTION = ("Schwebetrichter Mk IV (auch Saugmast Mk IV): Anker am Ursprung, Strahlkern bei 1,25 m (BeamNetwork.HopperHeight). "
               "Perlmuttschale mit Bandleuchte, vier Einlassblaetter, Kennring, Wirbelrad, Schaustreifen mit Fuellmarke, drei Flossen, Haloringe.")
DEVICE = True
CATEGORY = "Logistics"
SIZE = 1.9
FOOTPRINT = (1.8, 1.8)
HEIGHT = 1.5
LEVELS = 0
PARTS = ("Schale_LOD0", "Strahlkern", "Ring", "Statusleuchte", "Feld", "Kennring")
ANCHORS = ("Einlass",)
CORE = (0.0, 1.25, 0.0)
PIVOTS = {"Strahlkern": CORE, "Schale_LOD0": (0.0, 0.7, 0.0), "Feld": (0.0, 0.0, 0.0)}
BOUNDS = ((-0.96, 0.0, -0.96), (0.96, 1.5, 0.96))
BUDGET = (12000, 20000)
AO_REACH = 0.15
CLEAR = (("emitter crystal", (-0.11, 1.12, -0.11), (0.11, 1.38, 0.11), ("Strahlkern",)),)
CODE_NAMES = {"Strahlkern": "BeamNetwork.BuildProps (Cores: scale; Orb(0) = anchor + 1.25 m)", "Ring": "BeamNetwork.BuildProps (Rings: Rotate y)",
              "Statusleuchte": "BeamNetwork.Render (line.Status tint)", "Schale_LOD0": "HoverNodePlayTests (model shown)",
              "Feld": "old field name", "Kennring": "new: tint for Saugmast (water) vs material hopper"}
REPLACES = "HoverHopper.fbx of logistics/models_hover_node.py: Schale_LOD0..2, Ring, Strahlkern, Statusleuchte, Feld under the root HoverHopper"

RIM = 1.0
RING_Y = 1.06
GAUGE = (Vector((0, 0.45, 0.45)), Vector((0, 0.74, 0.79)))     # sight strip along the bowl, front

VIEWS = (
    ("vorne", (2.6, 1.9, 3.2), (0, 0.72, 0), 40, (1.6, 0, -0.1, 240)),
    ("seite", (4.3, 1.0, 0.0), (0, 0.72, 0), 34, (0.0, 0, 1.45, 90)),
    ("oben", (0.95, 2.25, 1.35), (0, 0.95, 0), 46, None),
    ("unten", (1.9, 0.3, 2.0), (0, 0.55, 0), 44, None),
)
WORK_VIEWS = (
    ("oben", (0.95, 2.25, 1.35), (0, 0.95, 0), 46, None),
    ("vorne", (2.6, 1.9, 3.2), (0, 0.72, 0), 40, (1.6, 0, -0.1, 240)),
)
WORK = {"power": 1, "working": 1, "fill": 0.7, "swing": 0.6}
WORK_SECONDS = 0.3


def shell(r):
    p = r.part("Schale_LOD0", pivot=(0, 0.7, 0))
    b = Pen(p)
    b.lathe((0, 0, 0), Y, [(0.08, 0.3), (0.2, 0.33), (0.4, 0.42), (0.6, 0.56), (0.75, 0.71), (0.84, 0.85), (0.872, 0.935), (0.87, 0.985),
                           (0.8, 0.99), (0.66, 0.92), (0.45, 0.82), (0.26, 0.75), (0.18, 0.705), (0.17, 0.645), (0, 0.645)], "pearl", 48, lv=2)
    b.lathe((0, 0, 0), Y, [(0.795, 0.988), (0.66, 0.925), (0.45, 0.825), (0.265, 0.755), (0.18, 0.712)], "violet_dark", 48, lv=1)
    b.ring((0, 0, 0), Y, 0.18, 0.2, 0.69, 0.715, "glow_cyan", 32, lv=1)
    b.torus((0, 0.83, 0), Y, 0.47, 0.008, "glow_violet", 40, 4, lv=0)
    for y, rr, col in ((0.79, 0.81, "violet"), (0.47, 0.5, "pearl_shade")):
        b.ring((0, 0, 0), Y, rr - 0.02, rr + 0.012, y - 0.022, y + 0.022, col, 48, lv=1)
    # ribs under the lamp, vents above it, screws on the rim
    for i, a, rad, tan in around(8, 22.5):
        rad = Vector(rad)
        b.hose([at(rad, 0.3, 0.37), at(rad, 0.455, 0.452), at(rad, 0.605, 0.56)], 0.014, "pearl_shade", 0.05, 6, lv=0)
        slope, normal = rad * 0.541 + Vector((0, 0.841, 0)), rad * 0.841 - Vector((0, 0.541, 0))
        v = b.sub(S.bone_frame(at(rad, 0.785, 0.76), tan, tuple(slope), tuple(normal)))
        v.plate(S.cut_rect(-0.07, 0.07, -0.03, 0.03, 0.015), -0.006, 0.012, "violet_dark", 0.004, lv=0)
        for k in (-1, 0, 1):
            v.span((-0.05, 0.05), (k * 0.016 - 0.004, k * 0.016 + 0.004), (0.012, 0.016), "glow_mint" if k == 0 else "graphite_dark", 0, lv=0)
    for i, a, rad, tan in around(16, 11.25):
        b.screw(at(rad, 0.845, 1.035), Y, 0.012)
    # band lamp around the bowl (tinted by the game)
    lamp = r.part("Statusleuchte", pivot=(0, 0.61, 0), parent=p)
    Pen(lamp).ring((0, 0, 0), Y, 0.6, 0.708, 0.585, 0.642, "lamp", 48, 0.012, lv=2)
    # nozzle and three thrusters below
    b.lathe((0, 0, 0), Y, [(0, 0.24), (0.07, 0.242), (0.12, 0.27), (0.15, 0.31), (0.14, 0.34)], "graphite", 24, lv=1)
    b.ring((0, 0, 0), Y, 0.045, 0.08, 0.23, 0.245, "glow_cyan", 20, lv=1)
    for i, a, rad, tan in around(3, 90):
        c = Vector(at(rad, 0.38, 0.3))
        b.lathe(tuple(c), Y, [(0, 0.12), (0.07, 0.11), (0.085, 0.06), (0.08, -0.02), (0.06, -0.05)], "violet", 16, lv=1)
        b.ring(tuple(c), Y, 0.035, 0.062, -0.065, -0.045, "glow_mint", 16, lv=0)
        b.lathe(tuple(c), Y, [(0.06, -0.05), (0.035, -0.05), (0.03, -0.03), (0, -0.03)], "graphite", 12, lv=0)
    # slanted sight strip with the fill marker
    lo, hi = GAUGE
    d = (hi - lo).normalized()
    g = b.sub(S.bone_frame(tuple(lo), X, tuple(d), tuple(Vector((0, -d.z, d.y)))))
    length = (hi - lo).length
    g.plate(S.cut_rect(-0.075, 0.075, -0.03, length + 0.03, 0.03), -0.02, 0.03, "violet_dark", 0.006, lv=1)
    g.plate(S.cut_rect(-0.04, 0.04, 0.0, length, 0.012), 0.03, 0.036, "window", 0, lv=1)
    for k in range(5):
        g.span((0.046, 0.066), (length * (0.1 + 0.2 * k) - 0.004, length * (0.1 + 0.2 * k) + 0.004), (0.03, 0.036), "pearl" if k < 4 else "safety", 0, lv=0)
    mark = move(r, "Fuellmarke", tuple(lo + d * 0.04 + Vector((0, -d.z, d.y)) * 0.042), p, "Slide", tuple(round(c, 5) for c in d), round(length - 0.08, 3),
                "fill", "fill marker runs up the sight strip with the hopper store")
    m = Pen(mark, S.bone_frame(tuple(lo + d * 0.04 + Vector((0, -d.z, d.y)) * 0.042), X, tuple(d), tuple(Vector((0, -d.z, d.y)))))
    m.box((0, 0, 0), (0.07, 0.022, 0.01), "glow_amber", bevel=0, lv=1)
    # intake lip (tintable) and the anchor
    lip = r.part("Kennring", pivot=(0, RIM, 0), parent=p)
    Pen(lip).ring((0, 0, 0), Y, 0.79, 0.9, 0.975, 1.035, "white", 48, 0.01, lv=2)
    r.anchor("Einlass", (0, RIM, 0), p)
    return p


def petals(r, p):
    b = Pen(p)
    for i, a, rad, tan in around(4, 45):
        hinge = at(rad, 0.82, 1.035)
        for s in (-1, 1):
            b.box(tuple(Vector(hinge) + Vector(tan) * s * 0.08), (0.05, 0.05, 0.024), "violet_dark", rot=(0, -math.degrees(a), 0), bevel=0.005, lv=0)
        leaf = move(r, f"Einlassblatt{i}", hinge, p, "Turn", tan, 30, "working", "intake petal opens outwards while the hopper draws cargo")
        q = Pen(leaf)
        q.drum(hinge, tan, 0.02, 0.11, "violet", 12, 0, lv=0)
        q.leaf(hinge, rad, 0.32, 0.32, 14, "pearl", tip="violet", glow="glow_violet", thick=0.02, bow=0.04, curl=-0.05, lv=1)
    w = move(r, "Wirbel", (0, 0.68, 0), p, "Spin", Y, 300, "working", "impeller in the throat swirls the packets in")
    Pen(w).fan((0, 0.68, 0), Y, 0.16, 5, "pearl_shade", "violet", 0.045, lv=1)
    b.tube((0, 0.64, 0), (0, 1.0, 0), 0.034, "graphite", 14, lv=1)
    b.lathe((0, 0.97, 0), Y, [(0.03, 0), (0.1, 0.045), (0.12, 0.065), (0.1, 0.075), (0.05, 0.07), (0, 0.07)], "violet_dark", 24, lv=1)
    b.ring((0, 0.97, 0), Y, 0.07, 0.08, 0.068, 0.078, "glow_violet", 20, lv=0)


def fins(r, p):
    for i, a, rad, tan in around(3, 30):
        root = at(rad, 0.42, 0.43)
        fin = move(r, f"Flosse{i}", root, p, "Sway", tan, 7, "always", "stabiliser fin trims to and fro; neighbours a third of a cycle apart",
                   rate=0.3, delay=0.33)
        q = Pen(fin)
        q.fin(root, rad, [(-0.1, 0.05), (0.02, 0.1), (0.24, -0.02), (0.38, -0.2), (0.33, -0.26), (0.12, -0.17), (-0.08, -0.08)], 0.03, "violet",
              edge="glow_mint", lv=1)
        q.drum(root, tan, 0.03, 0.06, "graphite", 12, 0, lv=1)


def field(r, p):
    f = move(r, "Feld", (0, 0, 0), p, "Spin", Y, 40, "always", "cushion field under the bowl: halo rings turn slowly")
    q = Pen(f)
    q.tube((0, 0.02, 0), (0, 0.23, 0), 0.02, "glow_cyan", 8, r1=0.035, lv=2)
    for k, (y, rr) in enumerate(((0.18, 0.42), (0.1, 0.32), (0.03, 0.22))):
        q.torus((0, y, 0), Y, rr, 0.012, "glow_cyan", 32, 4, lv=1)
        for i, a, rad, tan in around(4, 45 * k):
            q.bead(at(rad, rr, y), 0.024, "glow_white", lv=0)


def emitter(r, p):
    ring = move(r, "Ring", (0, RING_Y, 0), p, "Spin", Y, 90, "always", "emitter ring with claws; BeamNetwork turns it today (Rings)")
    q = Pen(ring)
    q.lathe((0, 0, 0), Y, [(0.2, 1.04), (0.27, 1.041), (0.285, 1.055), (0.285, 1.075), (0.27, 1.09), (0.2, 1.09)], "pearl", 36, lv=2)
    q.ring((0, 0, 0), Y, 0.195, 0.205, 1.045, 1.09, "violet_dark", 36, lv=1)
    q.ring((0, 0, 0), Y, 0.205, 0.215, 1.088, 1.096, "glow_violet", 36, lv=0)
    for i, a, rad, tan in around(3, 90):
        q.box(at(rad, 0.25, 1.09), (0.06, 0.05, 0.06), "violet", rot=(0, -math.degrees(a), 0), bevel=0.008, lv=1)
        q.claw(at(rad, 0.25, 1.1), rad, 0.33, 0.1, 0.018, "violet_dark", "glow_mint", lv=1)
    core = move(r, "Strahlkern", CORE, p, "Swell", (1, 1, 1), 0.55, "working",
                "the game scales the crystal: breathing 12 % always, flash up to +55 % when a packet passes (BeamNetwork.Flash)")
    c = Pen(core)
    c.gem(CORE, 0.14, "glow_violet", 10, 1.3, lv=2)
    c.ring(CORE, Y, 0.11, 0.145, -0.013, 0.013, "glow_white", 20, lv=1)


def build(r):
    S.setup(r, __import__(__name__))
    p = shell(r)
    petals(r, p)
    fins(r, p)
    field(r, p)
    emitter(r, p)
