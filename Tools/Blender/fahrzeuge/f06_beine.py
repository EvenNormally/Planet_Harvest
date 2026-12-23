"""f06 walking geode: the eight legs (Bein = thigh, Knie = shin, Fuss = crystal point).

Long stilts that radiate from the core. Thigh and shin are one language: plated opal shell over an ink core, light in the seam.
The hip is a ball that floats in a cup of the hull, the knee a ball of light between two leaves that run out in a point. The foot touches nothing: its ball
hovers in the open cup at the end of the shin, below it a crystal point with a halo that reads the ground.
Frame of a leg: `o` metres outwards from the hip, `u` metres above it, in the leg plane; side axis = leg normal.
"""
import math

from f06_mass import LEGS, UP, Strand, bloom, cord, dart, fork, globe, hub, leg, leg_frame, leg_joints, plates, spun

STOUT = (1.06, 0.98, 0.98, 1.06)                          # outer rows carry a little more


def plane(i):
    hip, d, n = leg_frame(i)
    return hip, d, n, lambda o, u: hip + d * o + UP * u


def thigh(g, i):
    hip, d, n, at = plane(i)
    k = STOUT[leg(i)[1]]
    globe(g, hip, 0.2125, "plum", (16, 9, 6), d + UP * 1.1, (8, 5, 3), band="glow_pink")
    s = Strand([(at(0.08, 0.10), .080, .080, .080), (at(0.22, 0.29), .100 * k, .105 * k, .110), (at(0.39, 0.61), .155 * k, .225 * k, .165), (at(0.60, 0.94), .165 * k, .250 * k, .160),
                (at(0.78, 1.11), .145, .175, .125), (at(0.875, 1.165), .105, .105, .090)], UP - d * 0.55)
    s.sheath(g, plates(g, 0.19, 0.95, 3, 0.036, (4, 1, 1), (0.0, 0.13), (1.0,)), {"a": lambda t: bloom(0.25 + 1.3 * t), "b": lambda t: bloom(1.1 * t), "d": "ink", "g": "glow_pink"}, sweep=0.10)
    fork(g, leg_joints(i)[1], n, d * 0.90 + UP * 0.42, 1.0)


def shin(g, i):
    hip, d, n, at = plane(i)
    k = STOUT[leg(i)[1]]
    _, knee, ankle, _ = leg_joints(i)
    e = (ankle - knee).normalized()
    out = n.cross(e)
    out = out if out.dot(d) > 0 else -out
    hub(g, knee, n, 1.0)

    def p(a, b):
        return knee + e * a + out * b
    keys = [(p(0.08, 0), .070, .085, .085), (p(0.24, .020), .085, .120, .105), (p(0.44, .085), .125 * k, .235 * k, .125), (p(0.74, .150), .138 * k, .285 * k, .140), (p(1.15, .140), .112 * k, .205 * k, .125),
            (p(1.65, .070), .082, .120, .098), (p(2.14, .012), .060, .074, .070), (p(2.42, 0), .046, .050, .050)]
    s = Strand(keys, out)
    s.sheath(g, plates(g, 0.150, 0.90, 6, 0.028, (3, 0, 1), (0.0, 0.09), (0.955, 1.0)), {"a": lambda t: bloom(1.35 - 1.25 * t), "b": lambda t: bloom(0.95 - 0.95 * t), "d": "ink", "g": "glow_pink"}, sweep=0.12)
    # cup of the foot, open downwards
    spun(g, ankle, e, [(0.020, -0.37, "opal_rose"), (0.078, -0.27, "opal_rose", "01"), (0.124, -0.145, "opal"), (0.150, -0.02, "opal", "0"), (0.154, 0.028, "opal_rose"), (0.136, 0.040, "glow_pink", "0"),
                       (0.122, 0.018, "void"), (0.104, -0.070, "void", "01"), (0.060, -0.118, "void", "0"), (0, -0.132, "void")], (14, 8, 5))


def foot(g, i):
    _, d, n, _ = plane(i)
    _, _, ankle, tip = leg_joints(i)
    lod = g.tool.lod
    f = (tip - ankle).normalized()
    globe(g, ankle, 0.092, "glow_pink", (12, 6, 0), f, (6, 4, 0))
    if lod == 2:
        dart(g, ankle - f * 0.05, tip, [(0.0, 0.05), (0.46, 0.13)], i, 4)
        return
    rows = [(0.06, 0.040), (0.15, 0.046), (0.24, 0.112), (0.44, 0.138), (0.68, 0.082)] if lod == 0 else [(0.06, 0.040), (0.16, 0.05), (0.40, 0.138)]
    dart(g, ankle, tip, rows, i, (6, 5, 4)[lod])
    c = ankle + f * 0.40
    spun(g, c, f, [(0.215, -0.018, "glow_pink"), (0.226, -0.034, "opal_dim", "0"), (0.262, -0.022, "opal"), (0.268, 0.004, "opal", "0"), (0.236, 0.036, "opal_rose"), (0.215, 0.018, "glow_pink", "0")], (22, 10, 0), loop=True)
    for q in range(3):
        a = math.radians(90 + 120 * q)
        s = n * math.cos(a) + n.cross(f) * math.sin(a)
        cord(g, [c + s * 0.095 - f * 0.04, c + s * 0.238], [0.024, 0.013], "ink", (5, 3, 0), (1, 1, 1), f)


def build(r, b):
    for i in range(LEGS):
        hip, knee, ankle, tip = leg_joints(i)
        g = r.part(f"Bein{i}", hip, b)
        thigh(g, i)
        g = r.part(f"Knie{i}", knee, g)
        shin(g, i)
        g = r.part(f"Fuss{i}", ankle, g)
        foot(g, i)
        r.anchor(f"Krallenpunkt{i}", tip, g)
