"""s01 Traktormast (TractorMast): the beam mast of every chain, 1 x 1 m foot, emitter at 3.2 m.

Drop-in for Assets/_Game/Art/Models/TractorMast.fbx. Origin = foot centre on the ground, +z = front (the yaw of the node).
The game (Logistics/BeamNetwork.cs, Logistics/GravLift.cs, Tests/EditMode/ModelLibraryTests.cs) looks up:
    Strahlkern     beam emitter, pivot exactly at (0, 3.2, 0) = BeamNetwork.OrbHeight; the game scales it (breathing, flash)
    Ring           turned about its local y by the game (90 deg/s near the viewer)
    Statusleuchte  not tinted on the mast today; white so a tint shows
Rest pose = lens petals half open, everything else at rest. Motion: see move() calls (s_hilfe: MOTION, signals).

Look: robot family (light grey armour, orange joints, graphite frame, cyan lines) around a violet emitter: three struts
with joint drums on a round foot, a base housing with a cooling fan, a graphite column with light strips and a cable
conduit, a band status light, a spinning coil collar, a bell head with a counter-turning focus ring and the code-driven
emitter ring with three claws and three lens petals around the floating crystal.
"""
import math

from mathutils import Vector

import s_hilfe as S
from s_hilfe import Pen, X, Y, Z, around, at, move  # noqa: F401

NAME = "TractorMast"
DESCRIPTION = ("Traktormast: Fuss 1 x 1 m, Strahlkern bei 3,2 m (BeamNetwork.OrbHeight). Drei Streben mit Gelenktrommeln, Sockel mit "
               "Luefter, Saeule mit Lichtleisten, Bandleuchte, Spule, Glockenkopf mit Fokusring, Strahlring mit Klauen und drei Blenden.")
DEVICE = True
CATEGORY = ""                       # Assets/_Game/Art/Models/TractorMast.fbx
SIZE = 3.6
FOOTPRINT = (1.0, 1.0)
HEIGHT = 3.6
LEVELS = 0
PARTS = ("Mast", "Strahlkern", "Ring", "Statusleuchte")
ANCHORS = ()
CORE = (0.0, 3.2, 0.0)
PIVOTS = {"Strahlkern": CORE}
BOUNDS = ((-0.56, 0.0, -0.56), (0.56, 3.6, 0.56))
BUDGET = (6000, 12000)
AO_REACH = 0.2
CLEAR = (("emitter crystal", (-0.15, 3.05, -0.15), (0.15, 3.35, 0.15), ("Strahlkern",)),)
CODE_NAMES = {"Strahlkern": "BeamNetwork.BuildProps (Cores: scale), GravLift (core.position), ModelLibraryTests (y = 3.2)",
              "Ring": "BeamNetwork.BuildProps (Rings: Rotate y 90 deg/s)", "Statusleuchte": "kept for tinting (hopper only today)",
              "Mast": "old body name"}
REPLACES = "TractorMast.fbx of build_models/BlenderExports v2: Mast, Ring, Statusleuchte, Strahlkern under the root TractorMast"

RING_Y, HEAD_Y = 2.9, 2.84
STRUTS = (30.0, 150.0, 270.0)       # degrees from +x towards +z: two in front, one behind; the fan looks out between the front two

VIEWS = (
    ("vorne", (3.3, 2.5, 4.6), (0, 1.75, 0), 42, (1.05, 0, 0.75, 210)),
    ("seite", (6.2, 1.9, 0.0), (0, 1.8, 0), 38, (0.0, 0, 1.25, 90)),
    ("kopf", (1.05, 3.65, 1.25), (0, 3.05, 0), 40, None),
    ("fuss", (1.25, 1.0, 1.45), (0, 0.42, 0), 42, None),
)
WORK_VIEWS = (
    ("kopf", (1.05, 3.65, 1.25), (0, 3.05, 0), 40, None),
    ("vorne", (3.3, 2.5, 4.6), (0, 1.75, 0), 42, (1.05, 0, 0.75, 210)),
)
WORK = {"power": 1, "working": 1, "fill": 0.6, "swing": 0.6}
WORK_SECONDS = 0.35


def foot(r, p):
    b = Pen(p)
    b.lathe((0, 0, 0), Y, [(0, 0), (0.5, 0), (0.5, 0.045), (0.478, 0.072), (0.44, 0.084), (0, 0.084)], "graphite", 40, lv=2)
    b.ring((0, 0, 0), Y, 0.43, 0.47, 0.06, 0.092, "safety", 40, lv=1)
    b.screws((0, 0.084, 0), Y, 0.385, 6, 0.016, "iron", math.radians(30))
    # base housing with a petrol band, cooling fan port in front, service hatch at the back
    b.lathe((0, 0, 0), Y, [(0.27, 0.08), (0.285, 0.1), (0.285, 0.4), (0.262, 0.47), (0.2, 0.53), (0.12, 0.56), (0, 0.562)], "hull", 32, lv=2)
    b.ring((0, 0, 0), Y, 0.282, 0.296, 0.19, 0.27, "petrol", 32, lv=1)
    b.ring((0, 0, 0), Y, 0.282, 0.292, 0.33, 0.345, "graphite", 32, lv=0)
    b.tube((0, 0.31, 0.2), (0, 0.31, 0.318), 0.125, "graphite", 24, lv=1)
    b.ring((0, 0.31, 0.318), Z, 0.1, 0.13, -0.01, 0.012, "safety", 24, lv=1)
    b.lathe((0, 0.31, 0.29), Z, [(0, 0), (0.1, 0), (0.1, 0.004)], "graphite_dark", 20, lv=0)
    for k in range(2):
        b.box((0, 0.31, 0.336), (0.2, 0.012, 0.012), "iron", rot=(0, 0, 45 + 90 * k), bevel=0, lv=0)
    b.lathe((0, 0.31, 0.334), Z, [(0, 0), (0.024, 0), (0.016, 0.01), (0, 0.012)], "iron", 10, lv=0)
    fan = move(r, "Luefter", (0, 0.31, 0.3), p, "Spin", Z, 420, "power", "cooling fan of the base: runs while the chain is linked")
    Pen(fan).fan((0, 0.31, 0.3), Z, 0.092, 5, "hull_shade", "safety", 0.03, lv=0)
    h = b.sub(S.bone_frame((0, 0.3, -0.282), (-1, 0, 0), Y, (0, 0, -1)))
    h.plate(S.cut_rect(-0.1, 0.1, -0.11, 0.11, 0.03), -0.01, 0.018, "graphite", 0.006, lv=1)
    h.span((-0.06, 0.06), (0.05, 0.068), (0.015, 0.024), "glow_cyan", 0, lv=0)
    h.span((-0.06, -0.02), (-0.07, -0.04), (0.015, 0.024), "safety", 0, lv=0)
    h.span((0.0, 0.06), (-0.07, -0.04), (0.015, 0.024), "hazard", 0, lv=0)
    for u in (-0.08, 0.08):
        h.screw((u, 0.09, 0.018), Z, 0.008)
        h.screw((u, -0.09, 0.018), Z, 0.008)
    # side vents
    for s in (-1, 1):
        v = b.sub(S.bone_frame((s * 0.283, 0.3, 0), (0, 0, s), Y, (s, 0, 0)))
        for k in range(4):
            v.box((0, -0.07 + k * 0.045, 0.006), (0.14, 0.014, 0.014), "graphite_dark", bevel=0, lv=0)
    # three struts: orange joint drum on the foot, bar up to a clamp on the column
    for i, a, rad, tan in around(3, STRUTS[0]):
        tan = Vector(tan)
        low, top = Vector(at(rad, 0.41, 0.13)), Vector(at(rad, 0.1, 1.06))
        yaw = (0, -math.degrees(a), 0)
        b.box(at(rad, 0.41, 0.1), (0.1, 0.04, 0.12), "graphite", rot=yaw, bevel=0.01, lv=1)
        for s in (-1, 1):
            b.box(tuple(low + tan * s * 0.05 + Vector((0, -0.005, 0))), (0.07, 0.08, 0.022), "graphite", rot=yaw, bevel=0.004, lv=1)
        b.drum(tuple(low), tuple(tan), 0.04, 0.078, "safety", 16, 1, lv=1)
        b.cap(tuple(low + tan * 0.039), tuple(tan), 0.026, "graphite", 0.006, 10, 3, lv=0)
        b.cap(tuple(low - tan * 0.039), tuple(-tan), 0.026, "graphite", 0.006, 10, 3, lv=0)
        b.tube(tuple(low), tuple(top), 0.027, "safety", 14, lv=1)
        b.tube(tuple(low + (top - low) * 0.12), tuple(low + (top - low) * 0.3), 0.034, "graphite", 14, lv=0)
        b.tube(tuple(top - (top - low) * 0.05), tuple(top + rad * 0.03), 0.035, "graphite", 14, lv=1)


def column(r, p):
    b = Pen(p)
    b.tube((0, 0.5, 0), (0, 2.46, 0), 0.094, "graphite", 24, r1=0.078, lv=2)
    for y, h, rr, col in ((0.56, 0.07, 0.115, "hull_dark"), (1.03, 0.1, 0.122, "hull"), (1.52, 0.05, 0.11, "safety"),
                          (1.91, 0.04, 0.11, "graphite_dark"), (2.07, 0.04, 0.108, "graphite_dark")):
        b.lathe((0, y, 0), Y, [(rr - 0.01, 0), (rr, 0.008), (rr, h - 0.008), (rr - 0.01, h)], col, 24, lv=1)
    for s in (-1, 1):                     # light strips on both sides
        for y0, y1 in ((0.66, 0.98), (1.17, 1.48), (1.6, 1.88)):
            rr = 0.094 - 0.016 * ((y0 + y1) / 2 - 0.5) / 1.96
            b.box((s * (rr + 0.002), (y0 + y1) / 2, 0), (0.014, y1 - y0, 0.022), "glow_cyan", bevel=0, lv=0)
    # control box on the front: screen, two buttons, a grip
    m = b.sub(S.bone_frame((0, 1.33, 0.085), X, Y, Z))
    m.plate(S.cut_rect(-0.085, 0.085, -0.12, 0.12, 0.03), 0.0, 0.07, "hull", 0.012, lv=1)
    m.plate(S.cut_rect(-0.065, 0.065, -0.02, 0.09, 0.015), 0.07, 0.078, "window", 0, lv=0)
    m.span((-0.05, 0.05), (0.02, 0.07), (0.074, 0.082), "glow_cyan", 0, lv=0)
    m.tube((-0.035, -0.07, 0.07), (-0.035, -0.07, 0.085), 0.014, "safety", 8, lv=0)
    m.tube((0.0, -0.07, 0.07), (0.0, -0.07, 0.085), 0.014, "hazard", 8, lv=0)
    m.tube((0.035, -0.07, 0.07), (0.035, -0.07, 0.085), 0.014, "glow_mint", 8, lv=0)
    m.span((-0.07, 0.07), (-0.125, -0.105), (0.0, 0.05), "graphite", 0, lv=0)
    # cable conduit up the back with clamps
    b.hose([(0, 0.47, -0.23), (0, 0.6, -0.13), (0, 2.3, -0.118), (0, 2.46, -0.2), (0, 2.56, -0.2)], 0.022, "hose", 0.08, 8, lv=1)
    for y in (0.86, 1.3, 1.74, 2.2):
        b.box((0, y, -0.105), (0.07, 0.035, 0.05), "graphite_dark", bevel=0, lv=0)
    # small antenna on a bracket half way up
    rad = Vector((math.cos(math.radians(210)), 0, math.sin(math.radians(210))))
    b.tube(at(rad, 0.08, 1.54), at(rad, 0.19, 1.54), 0.016, "graphite", 8, lv=0)
    b.tube(at(rad, 0.19, 1.5), at(rad, 0.19, 1.58), 0.026, "safety", 10, lv=0)
    ant = move(r, "Antenne", at(rad, 0.19, 1.58), p, "Sway", (0, 0, 1), 7, "always", "whip antenna sways a little in the wind",
               rate=0.45)
    q = Pen(ant)
    q.tube(at(rad, 0.19, 1.58), at(rad, 0.19, 2.06), 0.007, "iron", 6, r1=0.004, lv=0)
    q.ball(at(rad, 0.19, 2.07), 0.016, "safety", 8, lv=0)


def lamp(r, p):
    lamp = r.part("Statusleuchte", pivot=(0, 2.0, 0), parent=p)
    Pen(lamp).lathe((0, 0, 0), Y, [(0.088, 1.948), (0.118, 1.952), (0.134, 1.97), (0.14, 2.0), (0.134, 2.03), (0.118, 2.048), (0.088, 2.052)], "lamp", 28, lv=2)


def coil(r, p):
    c = move(r, "Spule", (0, 2.3, 0), p, "Spin", Y, 240, "working", "coil collar winds up while cargo runs through the beam")
    q = Pen(c)
    q.lathe((0, 0, 0), Y, [(0.08, 2.205), (0.13, 2.215), (0.135, 2.24), (0.135, 2.36), (0.13, 2.385), (0.08, 2.395)], "graphite", 24, lv=2)
    for i, a, rad, tan in around(6, 15):
        q.box(at(rad, 0.185, 2.3), (0.13, 0.13, 0.034), "safety", rot=(0, -math.degrees(a), 0), bevel=0.012, lv=1)
        q.box(at(rad, 0.185, 2.3), (0.09, 0.016, 0.042), "glow_cyan", rot=(0, -math.degrees(a), 0), bevel=0, lv=0)
    q.torus((0, 2.3, 0), Y, 0.245, 0.011, "graphite_dark", 24, 4, lv=0)


def head(r, p):
    b = Pen(p)
    b.lathe((0, 0, 0), Y, [(0.078, 2.42), (0.11, 2.47), (0.18, 2.57), (0.25, 2.68), (0.292, 2.75), (0.3, 2.79), (0.28, 2.815), (0.2, 2.83),
                           (0.07, 2.84), (0, 2.84)], "hull", 36, lv=2)
    b.ring((0, 0, 0), Y, 0.285, 0.312, 2.745, 2.79, "safety", 36, lv=1)
    b.ring((0, 0, 0), Y, 0.17, 0.205, 2.555, 2.585, "graphite", 28, lv=0)
    b.ring((0, 0, 0), Y, 0.235, 0.262, 2.645, 2.67, "petrol", 28, lv=0)
    for i, a, rad, tan in around(6, 0):
        b.screw(at(rad, 0.295, 2.79), (0, 1, 0), 0.01)
    # pedestal the crystal floats over
    b.tube((0, 2.83, 0), (0, 2.97, 0), 0.05, "graphite", 16, r1=0.042, lv=1)
    b.lathe((0, 2.96, 0), Y, [(0.04, 0), (0.085, 0.03), (0.092, 0.05), (0.07, 0.052), (0.06, 0.042), (0, 0.042)], "hull_dark", 20, lv=1)
    b.ring((0, 2.96, 0), Y, 0.06, 0.07, 0.04, 0.054, "glow_violet", 20, lv=0)
    # counter-turning focus ring on the bell
    f = move(r, "Fokusring", (0, HEAD_Y, 0), p, "Spin", Y, -150, "working", "focus ring turns against the emitter ring while the beam carries cargo")
    q = Pen(f)
    q.ring((0, HEAD_Y, 0), Y, 0.17, 0.25, 0.0, 0.03, "graphite_dark", 36, lv=1)
    for i, a, rad, tan in around(8, 0):
        q.box(at(rad, 0.215, HEAD_Y + 0.034), (0.05, 0.01, 0.03), "glow_violet", rot=(0, -math.degrees(a), 0), bevel=0, lv=0)


def emitter(r, p):
    ring = move(r, "Ring", (0, RING_Y, 0), p, "Spin", Y, 90, "always", "emitter ring with claws and petals; BeamNetwork turns it today (Rings)")
    q = Pen(ring)
    q.lathe((0, 0, 0), Y, [(0.255, 2.875), (0.33, 2.876), (0.352, 2.89), (0.356, 2.915), (0.34, 2.945), (0.3, 2.952), (0.255, 2.95)], "hull", 40, lv=2)
    q.ring((0, 0, 0), Y, 0.25, 0.262, 2.88, 2.95, "violet_dark", 40, lv=1)
    q.ring((0, 0, 0), Y, 0.262, 0.272, 2.948, 2.958, "glow_violet", 40, lv=0)
    for i, a, rad, tan in around(3, 90):
        q.box(at(rad, 0.315, 2.94), (0.07, 0.06, 0.07), "graphite", rot=(0, -math.degrees(a), 0), bevel=0.01, lv=1)
        q.claw(at(rad, 0.315, 2.96), rad, 0.47, 0.14, 0.02, "graphite", "safety", lv=1)
    for i, a, rad, tan in around(3, 30):
        hinge = at(rad, 0.305, 2.955)
        q.drum(at(rad, 0.305, 2.95), tan, 0.022, 0.09, "safety", 12, 0, lv=0)
        blade = move(r, f"Blende{i}", hinge, ring, "Turn", tan, 40, "working",
                     "lens petal opens outwards while cargo runs through the beam (rides on the emitter ring)")
        Pen(blade).leaf(hinge, rad, 0.4, 0.21, 10, "hull", tip="safety", glow="glow_violet", thick=0.02, bow=0.03, curl=0.07, lv=1)
    core = move(r, "Strahlkern", CORE, p, "Swell", (1, 1, 1), 0.55, "working",
                "the game scales the crystal: breathing 12 % always, flash up to +55 % when a packet passes (BeamNetwork.Flash)")
    c = Pen(core)
    c.gem(CORE, 0.125, "glow_violet", 10, 1.35, lv=2)
    c.ring(CORE, Y, 0.1, 0.13, -0.012, 0.012, "glow_white", 20, lv=1)


def build(r):
    S.setup(r, __import__(__name__))
    p = r.part("Mast")
    foot(r, p)
    column(r, p)
    lamp(r, p)
    coil(r, p)
    head(r, p)
    emitter(r, p)
