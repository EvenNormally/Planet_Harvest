"""s04 Schwebetrichter (HoverHopper): the hopper that floats over its anchor, beam core at 1.25 m. A hovering water chain uses
the same model as its "Saugmast".

Drop-in for Assets/_Game/Art/Models/Logistics/HoverHopper.fbx. Origin = the anchor point on the ground, +z = front.

CONCEPT  The Sammeltrichter without legs: a round bowl (the one on legs is octagonal), carried by the four ducted lift pods
of the Schwebeknoten, which sit below the bowl, so it reads as a hovering dish. Iris in the throat, swallowing pot, two rings
running against each other on the nozzle, field cushion on the ground, clear air under everything. Over the mouth the same
gimbal with the beam core as on the Sammeltrichter. Materials: worn steel bowl and ducts, cast iron pot, orange bands on the
pods and shoes on the lip; cyan = working light; band lamp and lip are white and get their colour from the game.

WHAT MOVES                       signal      why
    Triebwerk0..3  Sway radial   always      lift pods trim about their arms: it visibly balances
    Hubrotor0..3   Spin y        always      rotors, neighbours against each other
    Gegenring      Spin y        always      stabiliser ring, -90 deg/s against the Ring the game turns (+90)
    Feld           Spin y        always      field cushion on the ground turns
    Irisblatt0..7  Turn y        working     iris in the throat opens and swallows the lumps (shut = nothing flows / jammed)
    Wirbel         Spin y        working     vortex disc below the iris
    Fokusring0     Bob z         working     focus ring of the emitter pumps
    Fangklaue0..2  Turn          working     claws on the receiving side open
    Fuellzeiger    Turn          fill        large tilted dial in front: store of the hopper, last third orange
    Ring           code          -           stabiliser ring, 90 deg/s about y (BeamNetwork)
    Strahlkern     code          -           scaled 0.88 .. 1.67
    Statusleuchte  code          -           band lamp under the lip: port colour, mint, amber = blocked
    Kennring       code          -           lip of the mouth: water blue or amber
    Schwenkring    code (new)    -           yaws towards the next node, 0 = +z
    Strahlkopf     code (new)    -           pitches towards the next node, -60 .. 60 degrees

The game looks up Strahlkern (pivot exactly (0, 1.25, 0) = BeamNetwork.HopperHeight), Ring, Statusleuchte, Kennring and
Schale_LOD0 (HoverNodePlayTests; the body, its levels are Schale_LOD0__L1 / __L2). Anchor Einlass = centre of the mouth.
"""
import math

from mathutils import Vector

import s01_formen as F
import s_hilfe as S
from s01_formen import Stift, X, Y, Z, at, cut_rect, schlicht

NAME = "HoverHopper"
DESCRIPTION = ("Schwebetrichter (auch schwebender Saugmast): Anker am Ursprung, Strahlkern bei 1,25 m (BeamNetwork.HopperHeight). Runde Schale auf vier "
               "Mantelhubrotoren, Irisblende, Wirbelscheibe, gegenlaeufige Ringe, Feldkissen, Bandleuchte, Kennring, Fuellstandsuhr, Kardanring mit Strahlkopf.")
DEVICE = True
CATEGORY = "Logistics"
SIZE = 1.9
FOOTPRINT = (1.8, 1.8)
HEIGHT = 1.5
LEVELS = 0
PARTS = ("Schale_LOD0", "Strahlkern", "Ring", "Statusleuchte", "Feld", "Kennring", "Schwenkring", "Strahlkopf")
ANCHORS = ("Einlass",)
CORE = (0.0, 1.25, 0.0)
PIVOTS = {"Strahlkern": CORE, "Strahlkopf": CORE, "Schwenkring": CORE, "Schale_LOD0": (0.0, 0.7, 0.0), "Feld": (0.0, 0.0, 0.0),
          "Einlass": (0.0, 1.0, 0.0), "Kennring": (0.0, 1.0, 0.0)}
BOUNDS = ((-0.96, 0.0, -0.96), (0.96, 1.5, 0.96))
BUDGET = (12000, 15365)             # s_hilfe: least and most of level 0 (125 % of the old 12292)
LEVEL_BUDGET = (15365, 5377, 1229)
AO_REACH = 0.15
CLEAR = (("emitter crystal", (-0.12, 1.12, -0.12), (0.12, 1.38, 0.12), ("Strahlkern",)),
         ("throwing from the front", (-0.45, 1.05, 0.48), (0.45, 1.6, 0.96), ()))
CODE_NAMES = {"Strahlkern": "BeamNetworkViews.SpawnLook/Animate (Core: scale; Orb(0) = anchor + 1.25 m)", "Ring": "BeamNetworkViews (Ring: Rotate y 90 deg/s)",
              "Statusleuchte": "BeamNetworkViews.RefreshLook (tint, all levels)", "Schale_LOD0": "HoverNodePlayTests (model shown)", "Feld": "kept name of the field",
              "Kennring": "BeamNetworkViews.SpawnLook (tint water blue / amber)", "Schwenkring": "new: yaw towards the next node (local y, 0 = +z)",
              "Strahlkopf": "new: pitch towards the next node (local x, positive = down)"}
REPLACES = "HoverHopper.fbx of ENTSCHEIDUNGEN #249"

IRIS = [f"Irisblatt{i}" for i in range(8)]
KLAUEN = [f"Fangklaue{i}" for i in range(3)]
AUDIT_MOVES = (
    ("Ring", "spin", Y, 0, 360),
    ("Strahlkern", "scale", (1, 1, 1), 0.88, F.FLASH),
    ("Schwenkring", "spin", Y, 0, 360),
    ("Strahlkopf", "turn", X, -60.0, 60.0),
)
AUDIT_GROUPS = (
    {"name": "Zielen und foerdern", "poses": tuple(
        dict(name=f"kippen {k} gieren {g}", turns={"Strahlkopf": (X, k), "Schwenkring": (Y, g), "Ring": (Y, g), "Gegenring": -g, "Wirbel": 77,
                                                    **{n: 34 * o for n in KLAUEN}, **{n: 54 * o for n in IRIS}, **{f"Triebwerk{i}": 5 * s for i in range(4)}},
             slides={"Fokusring0": (0, 0, 0.008 * s)}, scales={"Strahlkern": (F.FLASH,) * 3})
        for k, g, o, s in ((60, 40, 1.0, 1), (-60, 200, 1.0, -1), (30, 95, 0.5, 1), (-30, 300, 0.25, -1)))},
)

VIEWS = (
    ("vorne", (2.5, 1.85, 3.1), (0, 0.72, 0), 40, (1.55, 0, -0.1, 240)),
    ("seite", (4.3, 0.8, 0.0), (0, 0.72, 0), 34, (0.0, 0, 1.45, 90)),
    ("oben", (0.95, 2.45, 1.45), (0, 0.85, 0), 46, None),
    ("hinten", (-2.3, 1.5, -2.8), (0, 0.65, 0), 40, None),
    ("front", (0.35, 0.95, 2.3), (0, 0.55, 0), 40, None),
    ("unten", (1.6, 0.2, 1.7), (0, 0.5, 0), 44, None),
)
WORK_VIEWS = (
    ("oben", (0.95, 2.45, 1.45), (0, 0.85, 0), 46, None),
    ("vorne", (2.5, 1.85, 3.1), (0, 0.72, 0), 40, None),
)
WORK = {"power": 1, "working": 1, "fill": 0.7}
WORK_SECONDS = 0.3

POD_R, POD_Y = 0.655, 0.405


def schale(r, p):
    b = Stift(p)
    b.reif((0, 0, 0), Y, [(0.300, 0.500), (0.560, 0.690), (0.845, 0.905), (0.845, 0.985), (0.780, 0.985), (0.520, 0.750), (0.245, 0.555), (0.245, 0.500)] if b.lod < 2 else
           [(0.300, 0.500), (0.845, 0.905), (0.845, 0.985), (0.780, 0.985), (0.245, 0.555), (0.245, 0.500)], "hull_shade", 40, lv=2)
    b.reif((0, 0, 0), Y, schlicht(0.224, 0.262, 0.545, 0.572), "glow_cyan", 28, lv=1)
    # ribs outside, guide vanes inside
    for i, a, rad, tan in S.around(8, 22.5):
        f = b.frame((0, 0, 0), rad, Y, tan)
        f.plate([(0.350, 0.555), (0.372, 0.530), (0.590, 0.690), (0.780, 0.834), (0.760, 0.860), (0.560, 0.715)], -0.011, 0.011, "graphite", 0, lv=0)
    for i, a, rad, tan in S.around(6, 0):
        t = math.radians(16)
        u = Vector(rad) * math.cos(t) + Vector(tan) * math.sin(t)
        g = b.frame(at(rad, 0.500, 0), u, Y, Vector(Y).cross(u))
        g.plate([(-0.170, 0.590), (0.020, 0.700), (0.170, 0.850), (0.170, 0.898), (0.135, 0.908), (0.000, 0.800), (-0.130, 0.700), (-0.170, 0.655)], -0.007, 0.007, "safety", 0, lv=1)
    lip = r.part("Kennring", pivot=(0, 1.0, 0), parent=p)
    q = Stift(lip)
    q.reif((0, 0, 0), Y, [(0.765, 0.975), (0.905, 0.975), (0.905, 1.018), (0.890, 1.032), (0.780, 1.032), (0.765, 1.018)] if q.lod == 0 else
           schlicht(0.765, 0.905, 0.975, 1.032), "white", 40, lv=2)
    r.anchor("Einlass", (0, 1.0, 0), p)
    lamp = r.part("Statusleuchte", pivot=(0, 0.945, 0), parent=p)
    Stift(lamp).reif((0, 0, 0), Y, schlicht(0.825, 0.872, 0.922, 0.966), "lamp", 40, lv=2)
    b.reif((0, 0, 0), Y, schlicht(0.815, 0.880, 0.902, 0.926), "graphite", 40, lv=1)
    for i, a, rad, tan in S.around(8, 0):
        if i == 6:
            continue
        f = b.frame((0, 0, 0), rad, Y, tan)
        f.plate([(0.842, 0.908), (0.918, 0.908), (0.918, 1.000), (0.842, 1.000)], -0.022, 0.022, "graphite", 0.004, lv=0)


def triebwerk(r, p):
    b = Stift(p)
    pot = [(0, 0.262), (0.200, 0.262), (0.385, 0.340)]
    b.lathe((0, 0, 0), Y, pot + ([(0.385, 0.506), (0.347, 0.506), (0.347, 0.322), (0, 0.322)] if b.lod < 2 else [(0.385, 0.512), (0, 0.512)]), "graphite", 32, lv=2)
    b.reif((0, 0, 0), Y, schlicht(0.258, 0.412, 0.496, 0.520), "hull_dark", 32, lv=1)
    F.irisblende(r, p, 0.4155, 8, 0.292, 0.226, 0.334, 54, 0.0092)
    F.wirbelscheibe(r, p, 0.333)
    for i, a, rad, tan in S.around(4, 45):
        f = b.frame(at(rad, 0, POD_Y), rad, Y, tan)
        f.tube((0.365, 0, 0), (0.425, 0, 0), 0.034, "chrome", 8, chamfer=0, lv=1)
        f.tube((0.372, 0, 0), (0.396, 0, 0), 0.062, "graphite", 10, chamfer=0, lv=0)
        F.hubtriebwerk(r, p, i, rad, tan, POD_R, POD_Y, 0.176, 0.220, 0.402)
    # nozzle column with the two stabiliser rings
    b.tube((0, 0.275, 0), (0, 0.098, 0), 0.066, "graphite", 14, chamfer=0, lv=2)
    b.lathe((0, 0.100, 0), (0, -1, 0), [(0, 0), (0.050, 0), (0.030, 0.010), (0, 0.012)], "glow_cyan", 12, lv=0)
    ring = r.part("Ring", pivot=(0, 0.205, 0), parent=p)
    F.speichenring(Stift(ring), 0.205, 0.300, 0.365, 0.026, 0.112, 4)
    gegen = F.move(r, "Gegenring", (0, 0.138, 0), p, "Spin", Y, -90, "always", "stabiliser ring runs against the Ring above it")
    F.speichenring(Stift(gegen), 0.138, 0.205, 0.262, 0.022, 0.106, 3, lv=1)


def anbauten(r, p):
    b = Stift(p)
    ax = Vector((0, 0.34, 0.94)).normalized()
    c = Vector((0, 0.650, 0.705))
    f = b.frame(c, X, ax.cross(Vector(X)), ax)
    f.box((0, 0, -0.100), (0.100, 0.100, 0.120), "graphite_dark", bevel=0.008, lv=1)
    F.rundinstrument(b, c, ax, 0.112)
    F.zeiger(r, p, c, tuple(round(v, 5) for v in ax), 0.112, "needle of the fill dial: 0 = empty (lower left), 240 degrees = full (lower right, orange marks)")
    # power pack at the back of the bowl with hazard plate and charging socket
    h = b.frame((0, 0.640, -0.560), (-1, 0, 0), Y, (0, 0, -1))
    h.plate(cut_rect(-0.120, 0.120, -0.085, 0.085, 0.022), -0.060, 0.050, "hull_dark", 0.006, lv=1)
    h.hazard((0, 0.044, 0.050), (0.180, 0.036, 0.006), 5, lv=0)
    for u in (-0.050, 0.050):
        h.tube((u, -0.030, 0.044), (u, -0.030, 0.074), 0.024, "graphite", 12, chamfer=0, lv=0)
        h.reif((u, -0.030, 0.070), Z, schlicht(0.013, 0.028, 0, 0.010), "safety", 12, lv=0)
    for s in (-1, 1):
        b.hose([(s * 0.085, 0.600, -0.570), (s * 0.120, 0.505, -0.560), (s * 0.150, 0.440, -0.440), (s * 0.130, 0.440, -0.350)], 0.013, "hose", 0.05, 5, lv=0)


def build(r):
    S.setup(r, __import__(__name__))
    p = r.part("Schale_LOD0", pivot=(0, 0.7, 0))
    schale(r, p)
    triebwerk(r, p)
    anbauten(r, p)
    F.feldkissen(r, p, 0.100, 0.062, 0.420, 0.018, 110)
    F.kardan(r, p, CORE, [(30, 0.012), (150, 0.012), (270, 0.012)], kamera=False, fein=0.8)
