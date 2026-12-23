"""s02 Strahltrichter (BeamHopper), in play "Sammeltrichter": players throw material in by hand; 1.8 m footprint, beam core at
1.25 m. Also the water "Saugmast": a water chain (BeamLine.Water) spawns the same model.

Drop-in for Assets/_Game/Art/Models/BeamHopper.fbx. Origin = foot centre on the ground, +z = front (the node's yaw).

CONCEPT  An ore hopper on a stand: four splayed legs carry a wide octagonal funnel, its throat is an iris, below hang the
swallowing pot and the vortex ring. Over the mouth a gimbal (three struts, hoop, yaw ring, emitter ring) holds the beam core
like an astrolabe; between the struts the mouth stays open for throwing. Silhouette from 20 m: wide dark octagon with a
coloured lip on four legs, a ring standing in it. Materials: worn steel funnel, cast iron stand, orange = shoes, knockers,
arrows that point into the mouth; cyan = working light; the lip and the band lamp are white and get their colour from the game.

WHAT MOVES                      signal      why
    Irisblatt0..7 Turn y        working     iris in the throat opens and swallows the lumps (shut = nothing flows / jammed)
    Wirbel        Spin y        working     vortex disc below the iris
    Klopfer0..1   Bob           working     knockers on the funnel shake the material loose
    Fokusring0    Bob z         working     focus ring of the emitter pumps
    Fangklaue0..2 Turn          working     claws on the receiving side open
    Fuellzeiger   Turn z        fill        large dial in front: store of the hopper, last third orange
    Ring          code          -           vortex ring under the pot, 90 deg/s about y (BeamNetwork)
    Strahlkern    code          -           scaled 0.88 .. 1.67
    Statusleuchte code          -           band lamp around the funnel: port colour, mint, amber = blocked
    Kennring      code          -           lip of the mouth: water blue or amber
    Schwenkring   code (new)    -           yaws towards the next node, 0 = +z
    Strahlkopf    code (new)    -           pitches towards the next node, -60 .. 60 degrees

The game looks up Strahlkern (pivot exactly (0, 1.25, 0) = BeamNetwork.HopperHeight), Ring, Statusleuchte, Kennring. The
BoxCollider (1.7 x 1.2 x 1.7 m, centre y 0.6) is added by BeamNetwork. Anchor Einlass = centre of the mouth at rim height.
"""
import math

from mathutils import Vector

import s01_formen as F
import s_hilfe as S
from s01_formen import C8, Stift, X, Y, Z, at, cut_rect, move, schlicht

NAME = "BeamHopper"
DESCRIPTION = ("Strahltrichter / Sammeltrichter (auch Saugmast): Fuss 1,8 m, Strahlkern bei 1,25 m (BeamNetwork.HopperHeight). Achteckiger Trichter auf "
               "vier Beinen, Irisblende im Schlund, Wirbelscheibe und Wirbelring darunter, Bandleuchte, Kennring, Fuellstandsuhr, Kardanring mit Strahlkopf.")
DEVICE = True
CATEGORY = ""                       # Assets/_Game/Art/Models/BeamHopper.fbx
SIZE = 1.9
FOOTPRINT = (1.8, 1.8)
HEIGHT = 1.6
LEVELS = 0
PARTS = ("Trichter", "Strahlkern", "Ring", "Statusleuchte", "Kennring", "Schwenkring", "Strahlkopf")
ANCHORS = ("Einlass",)
CORE = (0.0, 1.25, 0.0)
PIVOTS = {"Strahlkern": CORE, "Strahlkopf": CORE, "Schwenkring": CORE, "Einlass": (0.0, 1.0, 0.0), "Kennring": (0.0, 1.0, 0.0)}
BOUNDS = ((-0.96, 0.0, -0.96), (0.96, 1.6, 0.96))
BUDGET = (10000, 19620)             # s_hilfe: least and most of level 0 (125 % of the old 15696)
LEVEL_BUDGET = (19620, 6867, 1569)
AO_REACH = 0.16
CLEAR = (("emitter crystal", (-0.12, 1.12, -0.12), (0.12, 1.38, 0.12), ("Strahlkern",)),
         ("throwing from the front", (-0.45, 1.05, 0.48), (0.45, 1.6, 0.96), ()))
CODE_NAMES = {"Strahlkern": "BeamNetworkViews.SpawnLook/Animate (Core: scale; Orb(0) = foot + 1.25 m)", "Ring": "BeamNetworkViews (Ring: Rotate y 90 deg/s)",
              "Statusleuchte": "BeamNetworkViews.RefreshLook (tint, all levels)", "Kennring": "BeamNetworkViews.SpawnLook (tint water blue / amber)",
              "Schwenkring": "new: yaw towards the next node (local y, 0 = +z)", "Strahlkopf": "new: pitch towards the next node (local x, positive = down)"}
REPLACES = "BeamHopper.fbx of ENTSCHEIDUNGEN #249"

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
        dict(name=f"kippen {k} gieren {g}", turns={"Strahlkopf": (X, k), "Schwenkring": (Y, g), "Wirbel": 77, **{n: 34 * o for n in KLAUEN}, **{n: 54 * o for n in IRIS}},
             slides={"Fokusring0": (0, 0, 0.008 * s)}, scales={"Strahlkern": (F.FLASH,) * 3})
        for k, g, o, s in ((60, 40, 1.0, 1), (-60, 200, 1.0, -1), (30, 95, 0.5, 1), (-30, 300, 0.25, -1)))},
)

VIEWS = (
    ("vorne", (2.5, 1.85, 3.1), (0, 0.72, 0), 40, (1.55, 0, -0.1, 240)),
    ("seite", (4.3, 1.1, 0.0), (0, 0.72, 0), 34, (0.0, 0, 1.45, 90)),
    ("oben", (0.95, 2.45, 1.45), (0, 0.85, 0), 46, None),
    ("hinten", (-2.3, 1.5, -2.8), (0, 0.65, 0), 40, None),
    ("front", (0.35, 0.75, 2.2), (0, 0.55, 0), 40, None),
    ("steil", (0.25, 2.9, 0.55), (0, 0.7, 0), 40, None),
)
WORK_VIEWS = (
    ("oben", (0.95, 2.45, 1.45), (0, 0.85, 0), 46, None),
    ("vorne", (2.5, 1.85, 3.1), (0, 0.72, 0), 40, None),
    ("steil", (0.25, 2.9, 0.55), (0, 0.7, 0), 40, None),
)
WORK = {"power": 1, "working": 1, "fill": 0.7}
WORK_SECONDS = 0.3

# funnel in (corner radius, height)
OUT0, OUT1, IN0, IN1 = (0.300, 0.500), (0.870, 0.940), (0.245, 0.555), (0.800, 0.985)
LEGS = 45.0


def aussen_r(y):
    """Corner radius of the outer funnel wall at a height."""
    return OUT0[0] + (OUT1[0] - OUT0[0]) * (y - OUT0[1]) / (OUT1[1] - OUT0[1])


def gestell(r, p):
    b = Stift(p)
    # pedestal of the pot with cross beams to the feet
    b.eck((0, 0, 0), Y, [(0, 0), (0.255, 0), (0.255, 0.050), (0.225, 0.075), (0, 0.075)], "graphite", lv=2)
    b.eck((0, 0, 0), Y, [(0, 0.06), (0.150, 0.06), (0.120, 0.150), (0.120, 0.215), (0, 0.215)], "graphite_dark", lv=1)
    b.eck((0, 0, 0), Y, schlicht(0.110, 0.138, 0.160, 0.184), "safety", lv=0, closed=True)
    for i, a, rad, tan in S.around(4, LEGS):
        f = b.frame((0, 0, 0), rad, Y, tan)
        f.plate([(0.18, 0.018), (0.80, 0.018), (0.80, 0.066), (0.18, 0.066)], -0.040, 0.040, "graphite", 0.006, lv=1)
        # foot plate, leg box, gusset at the rim
        f.plate([(0.735, 0.0), (0.935, 0.0), (0.935, 0.018), (0.905, 0.034), (0.765, 0.034), (0.735, 0.018)], -0.095, 0.095, "graphite", 0.006, lv=2)
        f.plate([(0.800, 0.022), (0.876, 0.022), (0.846, 0.930), (0.776, 0.930)], -0.036, 0.036, "hull_dark", 0.007, lv=2)
        f.plate([(0.792, 0.030), (0.888, 0.030), (0.881, 0.205), (0.794, 0.205)], -0.046, 0.046, "safety", 0.006, lv=1)
        f.plate([(0.872, 0.300), (0.8635, 0.560), (0.8505, 0.560), (0.859, 0.300)], -0.020, 0.020, "graphite_dark", 0, lv=0)
        f.plate([(0.876, 0.320), (0.8685, 0.540), (0.8605, 0.540), (0.868, 0.320)], -0.010, 0.010, "glow_cyan", 0, lv=1)
        for w in (-1, 1):
            f.screw((0.776, 0.034, w * 0.072), Y, 0.012)
            f.screw((0.892, 0.034, w * 0.072), Y, 0.012)
            f.screw((0.842, 0.070, w * 0.046), (0, 0, w), 0.012)
            f.screw((0.838, 0.165, w * 0.046), (0, 0, w), 0.012)
        # brace from the leg to the pot flange
        f.stab((0.835, 0.300, 0), (0.392, 0.508, 0), 0.015, "chrome", 8, lv=1)
        f.box((0.812, 0.310, 0), (0.060, 0.050, 0.060), "graphite", bevel=0.006, lv=0)
    # supply cable from the back left foot to the pedestal
    b.hose([(0.0, 0.110, -0.115), (0.0, 0.090, -0.330), (-0.400, 0.030, -0.420), (-0.520, 0.070, -0.520)], 0.018, "hose", 0.10, 7, lv=0)


def trichter(r, p):
    b = Stift(p)
    b.eck((0, 0, 0), Y, [OUT0, OUT1, (0.870, 0.985), IN1, IN0, (0.245, 0.500)], "hull_shade", lv=2, closed=True)
    b.eck((0, 0, 0), Y, schlicht(0.800, 0.892, 0.905, 0.940), "graphite", lv=1, closed=True)
    # ribs outside along the corners, guide vanes inside; the vanes stand askew and make the lumps swirl
    for i, a, rad, tan in S.around(8, 22.5):
        f = b.frame((0, 0, 0), rad, Y, tan)
        f.plate([(aussen_r(0.545) - 0.02, 0.545), (aussen_r(0.565) + 0.028, 0.548), (aussen_r(0.90) + 0.020, 0.902), (aussen_r(0.90) - 0.02, 0.902)], -0.011, 0.011, "graphite", 0, lv=1)
        t = math.radians(13)
        u = Vector(rad) * math.cos(t) + Vector(tan) * math.sin(t)
        g = b.frame(at(rad, 0.500, 0), u, Y, Vector(Y).cross(u))
        g.plate([(-0.170, 0.590), (0.170, 0.860), (0.170, 0.905), (0.135, 0.915), (-0.130, 0.712), (-0.170, 0.665)], -0.007, 0.007, "graphite", 0, lv=1)
    # arrows into the mouth on the four main faces
    lo, hi = Vector((IN0[0] * C8, IN0[1])), Vector((IN1[0] * C8, IN1[1]))
    d = (hi - lo).normalized()
    for i, a, rad, tan in S.around(4, 0):
        rad = Vector(rad)
        o = rad * (lo.x + (hi.x - lo.x) * 0.62) + Vector((0, lo.y + (hi.y - lo.y) * 0.62, 0))
        f = b.frame(o, tan, rad * d.x + Vector((0, d.y, 0)), rad * -d.y + Vector((0, d.x, 0)))
        for k in range(2):
            v = 0.040 - k * 0.095
            f.plate([(-0.085, v + 0.062), (0.0, v), (0.085, v + 0.062), (0.085, v + 0.098), (0.0, v + 0.036), (-0.085, v + 0.098)], -0.004, 0.005, "safety", 0, lv=0)
    b.eck((0, 0, 0), Y, schlicht(0.226, 0.262, 0.545, 0.572), "glow_cyan", lv=1, closed=True)
    lip = r.part("Kennring", pivot=(0, 1.0, 0), parent=p)
    q = Stift(lip)
    q.eck((0, 0, 0), Y, [(0.782, 0.975), (0.905, 0.975), (0.915, 0.985), (0.915, 1.020), (0.900, 1.032), (0.795, 1.032), (0.782, 1.020)] if q.lod == 0 else
          schlicht(0.782, 0.915, 0.975, 1.032), "white", lv=2, closed=True)
    r.anchor("Einlass", (0, 1.0, 0), p)
    # clamps that hold the lip
    for i, a, rad, tan in S.around(8, 0):
        if i in (2, 6):
            continue
        f = b.frame((0, 0, 0), rad, Y, tan)
        f.plate([(0.800, 0.915), (0.862, 0.915), (0.862, 1.044), (0.780, 1.044), (0.780, 1.026), (0.842, 1.026)], -0.028, 0.028, "graphite", 0.004, lv=0)
    # band lamp around the funnel
    lamp = r.part("Statusleuchte", pivot=(0, 0.690, 0), parent=p)
    Stift(lamp).eck((0, 0, 0), Y, schlicht(0.480, 0.640, 0.662, 0.722), "lamp", lv=2, closed=True)
    for y in (0.642, 0.720):
        b.eck((0, y, 0), Y, schlicht(aussen_r(y) - 0.04, 0.652, 0, 0.022), "graphite_dark", lv=0, closed=True)


    # corner brackets hold the lamp, bolts along the rim band
    for i, a, rad, tan in S.around(8, 22.5):
        f = b.frame((0, 0, 0), rad, Y, tan)
        f.plate([(0.560, 0.628), (0.652, 0.628), (0.668, 0.644), (0.668, 0.742), (0.652, 0.756), (0.600, 0.756)], -0.020, 0.020, "graphite", 0.004, lv=0)
    for i, a, rad, tan in S.around(8, 0):
        f = b.frame((0, 0, 0), tan, Y, rad)
        for u in (-0.200, 0.200):
            f.screw((u, 0.9225, 0.892 * C8), Z, 0.011)


def schlund(r, p):
    b = Stift(p)
    # iris motor with its pinion housing on the right, grease line around the pot
    b.torus((0, 0.462, 0), Y, 0.391, 0.010, "brass", 32, 6, lv=0)
    m = b.frame((0.385, 0.455, 0), Y, Z, X)
    m.box((0, 0, 0.022), (0.082, 0.110, 0.064), "hull_dark", bevel=0.007, lv=1)
    m.tube((-0.135, 0, 0.026), (-0.036, 0, 0.026), 0.034, "graphite", 14, chamfer=0.005, lv=0)
    m.tube((-0.112, 0, 0.026), (-0.094, 0, 0.026), 0.038, "safety", 14, chamfer=0, lv=0)
    pot = [(0, 0.200), (0.160, 0.200), (0.285, 0.262), (0.385, 0.330)]
    b.lathe((0, 0, 0), Y, pot + ([(0.385, 0.506), (0.347, 0.506), (0.347, 0.322), (0, 0.322)] if b.lod < 2 else [(0.385, 0.512), (0, 0.512)]), "graphite", 32, lv=2)
    b.reif((0, 0, 0), Y, schlicht(0.258, 0.412, 0.496, 0.520), "hull_dark", 32, lv=1)
    b.reif((0, 0, 0), Y, schlicht(0.375, 0.398, 0.385, 0.425), "petrol", 32, lv=0)
    b.screws((0, 0.520, 0), Y, 0.397, 16, 0.010, "iron", math.radians(11.25))
    F.irisblende(r, p, 0.4155, 8, 0.292, 0.226, 0.334, 54, 0.0092)
    F.wirbelscheibe(r, p, 0.333)
    # vortex ring below the pot (turned by the game)
    ring = r.part("Ring", pivot=(0, 0.225, 0), parent=p)
    q = Stift(ring)
    c = (0, 0.225, 0)
    q.reif(c, Y, F.profil(q, 0.440, 0.502, -0.036, 0.036, 0.010), "hull_shade", 40, lv=2)
    q.reif(c, Y, schlicht(0.492, 0.509, -0.011, 0.011), "glow_cyan", 40, lv=1)
    for i, a, rad, tan in S.around(12, 0):
        f = q.frame(c, rad, Y, tan)
        g = f.sub(S.trs((0.400, 0, 0), (24, 0, 0)))
        g.plate([(-0.060, -0.018), (0.052, -0.026), (0.052, 0.026), (-0.060, 0.012)], -0.004, 0.004, "chrome", 0, lv=0)
        if i % 3 == 0:
            f.box((0.478, 0, 0), (0.066, 0.092, 0.080), "safety", bevel=0.008, lv=1)


def anbauten(r, p):
    b = Stift(p)
    # fill dial in front
    c = Vector((0, 0.438, 0.520))
    b.box((0, 0.438, 0.420), (0.110, 0.110, 0.130), "graphite_dark", bevel=0.010, lv=1)
    F.rundinstrument(b, c, Z, 0.118)
    F.zeiger(r, p, c, Z, 0.118, "needle of the fill dial: 0 = empty (lower left), 240 degrees = full (lower right, orange marks)")
    # knockers left and right on the funnel wall
    nx, ny = (OUT1[1] - OUT0[1]), (OUT1[0] - OUT0[0]) * C8
    l = math.hypot(nx, ny)
    for i, s in enumerate((-1, 1)):
        n = Vector((s * nx / l, -ny / l, 0))
        foot = Vector((s * aussen_r(0.835) * C8, 0.835, 0))
        up = Vector((s * -n.y, abs(n.x), 0))
        f = b.frame(foot, Z, up, n)
        f.plate(cut_rect(-0.075, 0.075, -0.045, 0.045, 0.016), -0.010, 0.014, "graphite", 0.004, lv=1)
        f.tube((0, 0, 0.008), (0, 0, 0.066), 0.036, "hull_dark", 16, chamfer=0.004, lv=1)
        for u in (-0.058, 0.058):
            f.screw((u, 0, 0.014), Z, 0.010)
        piv = tuple(foot + n * 0.070)
        k = move(r, f"Klopfer{i}", piv, p, "Bob", tuple(round(v, 5) for v in n), 0.010, "working", "knocker shakes the material loose while cargo runs", ease=6, rate=5, delay=0.5)
        q = Stift(k).frame(piv, Z, up, n)
        q.tube((0, 0, -0.024), (0, 0, 0.022), 0.018, "chrome", 10, chamfer=0, lv=0)
        q.tube((0, 0, 0.012), (0, 0, 0.036), 0.031, "safety", 14, chamfer=0.004, lv=1)
    # hazard plate at the back, supply socket below it
    h = b.frame((0, 0.412, -0.380), (-1, 0, 0), Y, (0, 0, -1))
    h.plate(cut_rect(-0.085, 0.085, -0.070, 0.066, 0.018), -0.020, 0.026, "hull_dark", 0.005, lv=1)
    h.hazard((0, 0.034, 0.026), (0.130, 0.034, 0.006), 4, lv=0)
    for u in (-0.036, 0.036):
        h.tube((u, -0.028, 0.020), (u, -0.028, 0.052), 0.022, "graphite", 12, chamfer=0, lv=0)
        h.reif((u, -0.028, 0.048), Z, schlicht(0.012, 0.026, 0, 0.010), "safety", 12, lv=0)


def kardan(r, p):
    # the lip is an octagon: the strut at the back stands in the middle of a flat side, the two in front near a corner
    F.kardan(r, p, CORE, [(w, 0.845 / math.cos(math.radians(off)) - 0.875) for w, off in ((30, 15), (150, 15), (270, 0))])


def build(r):
    S.setup(r, __import__(__name__))
    p = r.part("Trichter")
    gestell(r, p)
    trichter(r, p)
    schlund(r, p)
    anbauten(r, p)
    kardan(r, p)
