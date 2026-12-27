"""g26 Stehlampe (Building_Lamp): lantern on a heavy foot, light at about 2.2 m.

Unity space, metres, origin = middle of the base at the foot. A warm glass body in a steel cage under a mint hood; a second small ring of
light sits at the foot. The anchor Licht is the middle of the glass body, for a light source of the game.
"""
import math

import g20_formen as M
from g20_formen import X, Y, Z

NAME = "Building_Lamp"
DESCRIPTION = "Stehlampe 2,45 m: schwerer genieteter Fuss mit Schalter, Mast mit Kabel, Laterne mit warmem Leuchtkoerper im Korb unter einer Haube. Anker Licht."
FURNITURE = True
SIZE = 2.45
FOOTPRINT = (2.0, 2.0)
HEIGHT = 2.45
LEVELS = 1
PARTS = ("Koerper",)
ANCHORS = ("Licht",)
UNCOVERED_OK = ()
BUDGET = (6000, 2100, 480)
AO_REACH = 0.2
SHADE = M.lift_buried
VIEWS = (
    ("vorne", (1.9, 1.9, 3.6), (0, 1.2, 0), 40, None),
    ("kopf", (0.75, 2.45, 1.35), (0, 2.12, 0), 36, None),
    ("fuss", (0.75, 0.9, 1.25), (0, 0.22, 0), 34, None),
    ("figur", (2.4, 1.6, 4.6), (0.3, 1.2, 0), 36, (0.9, 0, 0.0, 0)),
)
GLOW = (1.965, 2.265)                       # foot and top of the glass body


def build(r):
    body = r.part("Koerper")
    p, lod = M.pen(body), r.lod
    # foot: weight plate, orange ring, cone
    if lod < 2:
        p.lathe((0, 0, 0), Y, [(0, 0), (0.285, 0), (0.300, 0.015), (0.300, 0.060), (0.280, 0.082), (0, 0.082)], "frame", 28, lv=1)
        p.lathe((0, 0.070, 0), Y, [(0, 0), (0.215, 0), (0.215, 0.034), (0.130, 0.105), (0.080, 0.215), (0, 0.215)], "steel_mid", 24, lv=1)
    else:
        p.lathe((0, 0, 0), Y, [(0, 0), (0.30, 0), (0.30, 0.075), (0.06, 0.20), (0, 0.20)], "frame", 28, lv=2)
    p.shell((0, 0.064, 0), Y, [(0.205, 0.0), (0.232, 0.0), (0.232, 0.032), (0.205, 0.032)], "glow_warm", 28)
    p.shell((0, 0, 0), Y, [(0.290, 0.022), (0.309, 0.022), (0.309, 0.050), (0.290, 0.050)], "safety", 28, lv=1)
    for i in range(8):
        a = math.radians(45 * i + 22.5)
        p.rivet((0.257 * math.cos(a), 0.082, 0.257 * math.sin(a)), Y, 0.014)
    # mast with collars
    p.tube((0, 0.20, 0), (0, 1.86, 0), 0.047, "frame", 16, r1=0.040, chamfer=0, lv=2)
    for y, h, rad, c in ((0.262, 0.055, 0.068, "safety"), (0.93, 0.085, 0.058, "safety"), (1.70, 0.045, 0.054, "steel_mid")):
        p.lathe((0, y, 0), Y, [(0, 0), (rad - 0.006, 0), (rad, 0.006), (rad, h - 0.006), (rad - 0.006, h), (0, h)], c, 14, lv=1)
    for s in (0, 1):
        p.rivet((0, 0.967, 0.058 if s else -0.058), (0, 0, 1 if s else -1), 0.012)
    # switch box with its lever, cable to the lantern
    p.box((0, 1.16, 0.052), (0.100, 0.150, 0.054), "mint", bevel=0.008, lv=1)
    p.box((0, 1.16, -0.046), (0.094, 0.050, 0.024), "steel_mid", bevel=0.004)
    p.box((0, 1.172, 0.080), (0.032, 0.050, 0.010), "graphite_dark", bevel=0.002)
    p.box((0, 1.185, 0.090), (0.015, 0.034, 0.018), "safety", bevel=0.003, rot=(-18, 0, 0))
    p.lathe((0.028, 1.112, 0.076), Z, [(0, 0), (0.009, 0), (0.009, 0.007), (0.005, 0.011), (0, 0.011)], "glow_warm", 8)
    p.rod([(0.030, 1.225, 0.048), (0.030, 1.30, 0.048), (0.050, 1.38, 0.016), (0.051, 1.60, 0.010), (0.049, 1.78, 0.012), (0.072, 1.876, 0.012)], 0.010, "hose", 0.05, 6)
    for y in (1.44, 1.62):
        p.shell((0, y, 0), Y, [(0.032, 0), (0.0645, 0), (0.0645, 0.016), (0.032, 0.016)], "steel_mid", 12)
    # lantern: dish, glass body, cage, hood
    dish = [(0, 0), (0.054, 0), (0.074, 0.035), (0.183, 0.075), (0.197, 0.088), (0.197, 0.120), (0.183, 0.130), (0, 0.130)]
    p.lathe((0, 1.845, 0), Y, dish if lod == 0 else [(0, 0), (0.06, 0), (0.195, 0.085), (0.195, 0.13), (0, 0.13)], "frame", 24, lv=2)
    a, b = GLOW
    glass = [(0, 0), (0.112, 0), (0.136, 0.03), (0.149, 0.10), (0.149, 0.20), (0.134, 0.27), (0.11, b - a), (0, b - a)] if lod == 0 else [(0, 0), (0.14, 0), (0.14, b - a), (0, b - a)]
    p.lathe((0, a, 0), Y, glass, "glow_warm", 20, lv=2)
    for k in range(6 if lod < 2 else 0):
        t = math.radians(60 * k + 30)
        c, s = math.cos(t), math.sin(t)
        p.rod([(0.178 * c, 1.965, 0.178 * s), (0.195 * c, 2.02, 0.195 * s), (0.195 * c, 2.20, 0.195 * s), (0.178 * c, 2.262, 0.178 * s)], 0.010, "steel_mid", 0.04, 6, lv=1)
    p.shell((0, 2.105, 0), Y, [(0.187, 0), (0.206, 0), (0.206, 0.018), (0.187, 0.018)], "steel_mid", 24)
    hood = [(0, 0), (0.225, 0), (0.262, -0.022), (0.276, -0.016), (0.276, 0.006), (0.246, 0.036), (0.146, 0.098), (0.070, 0.122), (0.060, 0.150), (0, 0.150)]
    p.lathe((0, 2.255, 0), Y, hood if lod == 0 else [(0, 0), (0.274, 0), (0.146, 0.098), (0.066, 0.125), (0.06, 0.150), (0, 0.150)] if lod == 1 else
            [(0, 0), (0.274, 0), (0.066, 0.14), (0, 0.14)], "mint", 28, lv=2)
    p.shell((0, 2.255, 0), Y, [(0.241, 0.020), (0.252, 0.014), (0.270, 0.024), (0.243, 0.054)], "safety", 28)
    p.lathe((0, 2.395, 0), Y, [(0, 0), (0.036, 0), (0.046, 0.010), (0.046, 0.026), (0.026, 0.046), (0, 0.050)], "safety", 14, lv=1)
    for i in range(6):
        t = math.radians(60 * i)
        n = (math.cos(t) * 0.527, 0.85, math.sin(t) * 0.527)
        p.rivet((0.196 * math.cos(t), 2.3215, 0.196 * math.sin(t)), n, 0.012)

    r.anchor("Licht", (0, 2.115, 0), body)
    r.collider("Fuss", (0, 0.05, 0), (0.50, 0.10, 0.50))
    r.collider("Mast", (0, 1.225, 0), (0.16, 2.25, 0.16))
