"""s02 Strahltrichter (BeamHopper): the first node of every chain, 1.8 m footprint, emitter at 1.25 m. Also the water
"Saugmast": a water chain (BeamLine.Water) spawns the same model.

Drop-in for Assets/_Game/Art/Models/BeamHopper.fbx. Origin = foot centre on the ground, +z = front (the node's yaw).
The game (Logistics/BeamNetwork.cs BuildProps/Render) looks up:
    Strahlkern     beam emitter, pivot exactly at (0, 1.25, 0) = BeamNetwork.HopperHeight; scaled by the game
    Ring           turned about its local y by the game
    Statusleuchte  tinted every frame (port material colour, mint, amber); white band lamp around the drum
New, optional for the game:
    Kennring       white lip of the intake: tint it water blue for a Saugmast, the beam violet (or the port colour) else.
                   Today the Saugmast is NOT told apart: same model, only the beam colour differs (BeamNetwork.WaterBlue).
    anchor Einlass where packets are drawn in (centre of the intake at rim height)
The BoxCollider (1.7 x 1.2 x 1.7 m, centre y 0.6) is added by BeamNetwork; the model stays inside it except the petals and
the emitter above.

Look: graphite foot with orange pads, light grey drum with a band status light, sight glass with a fill marker in front,
louvre and hose connectors, a petrol intake bowl with six petals and a white lip, an impeller in the throat and the
code-driven emitter ring with three claws around the floating crystal.
"""
import math

from mathutils import Vector

import s_hilfe as S
from s_hilfe import Pen, X, Y, Z, around, at, move  # noqa: F401

NAME = "BeamHopper"
DESCRIPTION = ("Strahltrichter (auch Saugmast): Fuss 1,8 m, Strahlkern bei 1,25 m (BeamNetwork.HopperHeight). Trommel mit Bandleuchte, "
               "Schauglas mit Fuellmarke, Einlassschale mit sechs Blaettern und Kennring, Wirbelrad im Schlund, Strahlring mit Klauen.")
DEVICE = True
CATEGORY = ""                       # Assets/_Game/Art/Models/BeamHopper.fbx
SIZE = 1.9
FOOTPRINT = (1.8, 1.8)
HEIGHT = 1.6
LEVELS = 0
PARTS = ("Trichter", "Strahlkern", "Ring", "Statusleuchte", "Kennring")
ANCHORS = ("Einlass",)
CORE = (0.0, 1.25, 0.0)
PIVOTS = {"Strahlkern": CORE}
BOUNDS = ((-0.96, 0.0, -0.96), (0.96, 1.6, 0.96))
BUDGET = (10000, 18000)
AO_REACH = 0.16
CLEAR = (("emitter crystal", (-0.12, 1.12, -0.12), (0.12, 1.38, 0.12), ("Strahlkern",)),)
CODE_NAMES = {"Strahlkern": "BeamNetwork.BuildProps (Cores: scale; Orb(0) = foot + 1.25 m)", "Ring": "BeamNetwork.BuildProps (Rings: Rotate y)",
              "Statusleuchte": "BeamNetwork.Render (line.Status tint)", "Trichter": "old body name",
              "Kennring": "new: tint for Saugmast (water) vs material hopper"}
REPLACES = "BeamHopper.fbx of BlenderExports v2: Trichter, Strahlkern, Statusleuchte under the root BeamHopper"

RIM = 1.0
RING_Y = 1.06
PETALS = 6

VIEWS = (
    ("vorne", (2.5, 1.85, 3.1), (0, 0.72, 0), 40, (1.55, 0, -0.1, 240)),
    ("seite", (4.3, 1.1, 0.0), (0, 0.72, 0), 34, (0.0, 0, 1.45, 90)),
    ("oben", (0.95, 2.25, 1.35), (0, 0.95, 0), 46, None),
    ("hinten", (-2.3, 1.5, -2.8), (0, 0.65, 0), 40, None),
)
WORK_VIEWS = (
    ("oben", (0.95, 2.25, 1.35), (0, 0.95, 0), 46, None),
    ("vorne", (2.5, 1.85, 3.1), (0, 0.72, 0), 40, (1.55, 0, -0.1, 240)),
)
WORK = {"power": 1, "working": 1, "fill": 0.7, "swing": 0.6}
WORK_SECONDS = 0.3


def base(r, p):
    b = Pen(p)
    b.lathe((0, 0, 0), Y, [(0, 0), (0.86, 0), (0.88, 0.02), (0.88, 0.075), (0.85, 0.1), (0, 0.1)], "graphite", 48, lv=2)
    b.ring((0, 0, 0), Y, 0.79, 0.84, 0.09, 0.107, "hazard", 48, lv=1)
    for i, a, rad, tan in around(4, 45):
        yaw = (0, -math.degrees(a), 0)
        b.box(at(rad, 0.8, 0.055), (0.2, 0.09, 0.2), "safety", rot=yaw, bevel=0.02, lv=1)
        b.box(at(rad, 0.8, 0.106), (0.12, 0.012, 0.12), "graphite_dark", rot=yaw, bevel=0, lv=0)
        for s in (-1, 1):
            b.screw(tuple(Vector(at(rad, 0.8, 0.1)) + Vector(tan) * s * 0.06), Y, 0.014)
    b.lathe((0, 0, 0), Y, [(0.72, 0.095), (0.73, 0.11), (0.73, 0.165), (0.7, 0.175)], "graphite_dark", 48, lv=1)
    # drum
    b.lathe((0, 0, 0), Y, [(0.69, 0.165), (0.705, 0.185), (0.705, 0.55), (0.69, 0.585), (0.63, 0.615), (0, 0.62)], "hull", 48, lv=2)
    for i, a, rad, tan in around(12, 15):
        if i in (3, 6, 0):              # front glass, louvre and lamp side stay clean
            continue
        b.box(at(rad, 0.705, 0.36), (0.012, 0.3, 0.01), "hull_shade", rot=(0, -math.degrees(a), 0), bevel=0, lv=0)
    b.ring((0, 0, 0), Y, 0.7, 0.716, 0.19, 0.23, "petrol", 48, lv=1)
    b.ring((0, 0, 0), Y, 0.698, 0.712, 0.525, 0.545, "graphite", 48, lv=0)
    # status light: a band around the whole drum, readable from every side
    lamp = r.part("Statusleuchte", pivot=(0, 0.47, 0), parent=p)
    Pen(lamp).lathe((0, 0, 0), Y, [(0.7, 0.43), (0.722, 0.437), (0.73, 0.455), (0.73, 0.485), (0.722, 0.503), (0.7, 0.51)], "lamp", 48, lv=2)
    for y in (0.425, 0.515):
        b.ring((0, 0, 0), Y, 0.698, 0.728, y - 0.006, y + 0.006, "graphite_dark", 48, lv=1)


def front(r, p):
    """Sight glass with the fill marker (+z) and a little display."""
    b = Pen(p)
    m = b.sub(S.bone_frame((0, 0, 0.69), X, Y, Z))
    m.plate(S.cut_rect(-0.11, 0.11, 0.2, 0.42, 0.03), 0.0, 0.045, "graphite", 0.008, lv=1)
    m.plate(S.cut_rect(-0.055, 0.055, 0.215, 0.405, 0.015), 0.045, 0.05, "window", 0, lv=1)
    for k in range(6):
        y = 0.235 + k * 0.032
        m.span((0.062, 0.09 if k % 2 == 0 else 0.078), (y - 0.004, y + 0.004), (0.045, 0.052), "dial" if k < 5 else "safety", 0, lv=0)
    for u, v in ((-0.09, 0.22), (0.09, 0.22), (-0.09, 0.4), (0.09, 0.4)):
        m.screw((u, v, 0.045), Z, 0.008)
    mark = move(r, "Fuellmarke", (0, 0.24, 0.742), p, "Slide", Y, 0.15, "fill", "fill marker rises in the sight glass with the hopper store")
    q = Pen(mark)
    q.box((0, 0.24, 0.742), (0.1, 0.022, 0.012), "glow_amber", bevel=0, lv=1)
    q.box((0, 0.24, 0.736), (0.11, 0.03, 0.008), "graphite_dark", bevel=0, lv=1)
    # display under the lamp band, left of the glass
    d = b.sub(S.bone_frame(at(Vector((math.cos(math.radians(110)), 0, math.sin(math.radians(110)))), 0.7, 0), (-math.sin(math.radians(110)), 0, math.cos(math.radians(110))), Y, (math.cos(math.radians(110)), 0, math.sin(math.radians(110)))))
    d.plate(S.cut_rect(-0.08, 0.08, 0.26, 0.38, 0.02), 0.0, 0.03, "graphite", 0.006, lv=0)
    d.span((-0.06, 0.06), (0.28, 0.36), (0.03, 0.034), "glow_cyan", 0, lv=0)
    d.span((-0.045, 0.02), (0.31, 0.33), (0.034, 0.037), "window", 0, lv=0)


def sides(r, p):
    b = Pen(p)
    # louvre on -x
    v = b.sub(S.bone_frame((-0.69, 0, 0), (0, 0, -1), Y, (-1, 0, 0)))
    v.plate(S.cut_rect(-0.15, 0.15, 0.22, 0.4, 0.03), -0.01, 0.03, "graphite", 0.008, lv=1)
    for k in range(4):
        v.box((0, 0.245 + k * 0.04, 0.032), (0.26, 0.016, 0.012), "graphite_dark", rot=(30, 0, 0), bevel=0, lv=0)
    # hose connectors on -z
    for s in (-1, 1):
        x = s * 0.16
        b.tube((x, 0.33, -0.69), (x, 0.33, -0.76), 0.045, "graphite", 14, lv=1)
        b.ring((x, 0.33, -0.76), (0, 0, -1), 0.03, 0.06, 0.0, 0.02, "safety", 14, lv=0)
        b.hose([(x, 0.33, -0.76), (x, 0.33, -0.8), (x * 1.6, 0.16, -0.8), (x * 1.6, 0.1, -0.8)], 0.032, "hose", 0.06, 8, lv=1)
    b.box((0, 0.33, -0.705), (0.5, 0.12, 0.03), "hull_dark", bevel=0.008, lv=1)
    b.hazard((0, 0.14, -0.73), (0.46, 0.05, 0.01), 5, rot=(0, 180, 0), lv=0)
    # four orange struts from the foot pads up under the bowl (the mast's language)
    for i, a, rad, tan in around(4, 45):
        low, top = Vector(at(rad, 0.79, 0.13)), Vector(at(rad, 0.765, 0.79))
        b.drum(tuple(low), tan, 0.036, 0.07, "safety", 14, 1, lv=1)
        b.cap(tuple(low + Vector(tan) * 0.035), tan, 0.024, "graphite", 0.006, 10, 3, lv=0)
        b.cap(tuple(low - Vector(tan) * 0.035), tuple(-Vector(tan)), 0.024, "graphite", 0.006, 10, 3, lv=0)
        b.tube(tuple(low), tuple(top), 0.026, "safety", 12, lv=1)
        b.tube(tuple(low + (top - low) * 0.15), tuple(low + (top - low) * 0.32), 0.033, "graphite", 12, lv=0)
        b.box(tuple(top + Vector((0, 0.02, 0)) - Vector(rad) * 0.01), (0.07, 0.07, 0.08), "graphite", rot=(0, -math.degrees(a), 0), bevel=0.01, lv=1)
    # small antenna on the foot ring at the back left (below the overhang of the bowl)
    rad = Vector((math.cos(math.radians(160)), 0, math.sin(math.radians(160))))
    b.box(at(rad, 0.8, 0.12), (0.08, 0.05, 0.08), "graphite", rot=(0, -160, 0), bevel=0.008, lv=0)
    b.tube(at(rad, 0.8, 0.14), at(rad, 0.8, 0.2), 0.02, "safety", 10, lv=0)
    ant = move(r, "Antenne", at(rad, 0.8, 0.2), p, "Sway", (0, 0, 1), 6, "always", "whip antenna sways a little", rate=0.4)
    q = Pen(ant)
    q.tube(at(rad, 0.8, 0.2), at(rad, 0.8, 0.78), 0.006, "iron", 6, r1=0.004, lv=0)
    q.ball(at(rad, 0.8, 0.79), 0.014, "safety", 8, lv=0)


def bowl(r, p):
    b = Pen(p)
    b.lathe((0, 0, 0), Y, [(0.6, 0.58), (0.64, 0.66), (0.72, 0.78), (0.79, 0.89), (0.825, 0.96), (0.83, 0.985),
                           (0.79, 0.99), (0.7, 0.93), (0.52, 0.84), (0.33, 0.77), (0.215, 0.735), (0.205, 0.69), (0.12, 0.665), (0, 0.665)],
           "petrol", 48, lv=2)
    b.lathe((0, 0, 0), Y, [(0.78, 0.985), (0.7, 0.935), (0.52, 0.845), (0.335, 0.775), (0.22, 0.74)], "graphite", 48, lv=1)
    b.ring((0, 0, 0), Y, 0.205, 0.225, 0.72, 0.745, "glow_cyan", 32, lv=1)
    b.torus((0, 0.857, 0), Y, 0.535, 0.008, "glow_cyan", 40, 4, lv=0)
    for i, a, rad, tan in around(PETALS, 0):
        rad = Vector(rad)
        yaw = (0, -math.degrees(a), 0)
        b.tube(at(rad, 0.66, 0.69), at(rad, 0.835, 0.965), 0.012, "safety", 8, lv=0)
        b.tube(at(rad.copy() if False else Vector((math.cos(a + math.pi / PETALS), 0, math.sin(a + math.pi / PETALS))), 0.33, 0.788),
               at(Vector((math.cos(a + math.pi / PETALS), 0, math.sin(a + math.pi / PETALS))), 0.75, 0.99), 0.014, "petrol_dark", 8, lv=0)
        for s in (-1, 1):
            b.box(tuple(Vector(at(rad, 0.8, 1.035)) + Vector(tan) * s * 0.07), (0.05, 0.05, 0.024), "graphite", rot=yaw, bevel=0.005, lv=0)
    lip = r.part("Kennring", pivot=(0, RIM, 0), parent=p)
    Pen(lip).ring((0, 0, 0), Y, 0.79, 0.9, 0.975, 1.035, "white", 48, 0.01, lv=2)
    r.anchor("Einlass", (0, RIM, 0), p)
    for i, a, rad, tan in around(PETALS, 0):
        hinge = at(rad, 0.8, 1.035)
        leaf = move(r, f"Einlassblatt{i}", hinge, p, "Turn", tan, 30, "working", "intake petal opens outwards while the hopper draws cargo")
        q = Pen(leaf)
        q.drum(hinge, tan, 0.02, 0.09, "safety", 12, 0, lv=0)
        q.leaf(hinge, rad, 0.3, 0.27, 16, "hull", tip="safety", glow="glow_cyan", thick=0.02, bow=0.035, curl=-0.05, lv=1)
    # throat: impeller around the spindle
    w = move(r, "Wirbel", (0, 0.705, 0), p, "Spin", Y, 300, "working", "impeller in the throat swirls the packets in")
    Pen(w).fan((0, 0.705, 0), Y, 0.19, 5, "hull_shade", "safety", 0.05, lv=1)
    b.tube((0, 0.66, 0), (0, 1.0, 0), 0.036, "graphite", 14, lv=1)
    b.lathe((0, 0.97, 0), Y, [(0.03, 0), (0.1, 0.045), (0.12, 0.065), (0.1, 0.075), (0.05, 0.07), (0, 0.07)], "hull_dark", 24, lv=1)
    b.ring((0, 0.97, 0), Y, 0.07, 0.08, 0.068, 0.078, "glow_violet", 20, lv=0)


def emitter(r, p):
    ring = move(r, "Ring", (0, RING_Y, 0), p, "Spin", Y, 90, "always", "emitter ring with claws; BeamNetwork turns it today (Rings)")
    q = Pen(ring)
    q.lathe((0, 0, 0), Y, [(0.2, 1.04), (0.27, 1.041), (0.285, 1.055), (0.285, 1.075), (0.27, 1.09), (0.2, 1.09)], "hull", 36, lv=2)
    q.ring((0, 0, 0), Y, 0.195, 0.205, 1.045, 1.09, "violet_dark", 36, lv=1)
    q.ring((0, 0, 0), Y, 0.205, 0.215, 1.088, 1.096, "glow_violet", 36, lv=0)
    for i, a, rad, tan in around(3, 90):
        q.box(at(rad, 0.25, 1.09), (0.06, 0.05, 0.06), "graphite", rot=(0, -math.degrees(a), 0), bevel=0.008, lv=1)
        q.claw(at(rad, 0.25, 1.1), rad, 0.33, 0.1, 0.018, "graphite", "safety", lv=1)
    for i, a, rad, tan in around(3, 30):
        q.box(at(rad, 0.255, 1.08), (0.05, 0.04, 0.03), "safety", rot=(0, -math.degrees(a), 0), bevel=0, lv=0)
    core = move(r, "Strahlkern", CORE, p, "Swell", (1, 1, 1), 0.55, "working",
                "the game scales the crystal: breathing 12 % always, flash up to +55 % when a packet passes (BeamNetwork.Flash)")
    c = Pen(core)
    c.gem(CORE, 0.15, "glow_violet", 10, 1.3, lv=2)
    c.ring(CORE, Y, 0.12, 0.155, -0.014, 0.014, "glow_white", 20, lv=1)


def build(r):
    S.setup(r, __import__(__name__))
    p = r.part("Trichter")
    base(r, p)
    front(r, p)
    sides(r, p)
    bowl(r, p)
    emitter(r, p)
