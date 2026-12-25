"""f06 walking geode: the eight legs (Bein = thigh, Knie = shin, Fuss = crystal point).

Long stilts that radiate from the core. Thigh and shin are one language: plated opal shell over an ink core, light in the seam.
The hip is a ball that floats in a cup of the hull, the knee a ball of light between two leaves that run out in a point. The foot touches nothing: its ball
hovers in the open cup at the end of the shin, below it a crystal point with a halo that reads the ground.
In the crook of the knee works a piston (Federbein0..7): an opal sleeve that hangs in a cup of the thigh, out of it grows a rod of crystal that
stands in a cup of the shin. A leg that bends swallows the crystal, a leg that stretches lets it grow.
Frame of a leg: `o` metres outwards from the hip, `u` metres above it, in the leg plane; side axis = leg normal.
"""
import math

from f06_mass import (FACETS, KNEE_RANGE, LEGS, UP, Strand, bloom, cord, dart, fork, globe, hub, leg, leg_frame, leg_joints, piston_joints, piston_length,
                      piston_stroke, plates, socket, spun)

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


CUP = 0.43                                                # size of the two cups against the one of the hip (f06_mass.socket)


def spurs(thigh_part, shin_part, i):
    """The cups the piston hangs and stands in, each on a short spur of its limb."""
    a, b = piston_joints(i)
    hip, d, n, at = plane(i)
    _, knee, ankle, _ = leg_joints(i)
    way = (b - a).normalized()
    e = (ankle - knee).normalized()
    if thigh_part.tool.lod == 2:
        return
    cord(thigh_part, [at(0.665, 0.975), a - way * 0.143], [0.070, 0.050], "ink", (8, 5, 0), (1, 1, 1), n)
    socket(thigh_part, a, way, CUP, (14, 8, 0))
    cord(shin_part, [knee + e * 1.40, b + way * 0.143], [0.060, 0.048], "ink", (8, 5, 0), (1, 1, 1), n)
    socket(shin_part, b, -way, CUP, (14, 8, 0))


def piston(sleeve, rod, i):
    """Sleeve from the thigh towards the shin, crystal rod the other way. Lengths follow from the shortest and the longest way between the joints."""
    a, b = piston_joints(i)
    d = (b - a).normalized()
    short, far = piston_length(i, -KNEE_RANGE), piston_length(i, KNEE_RANGE)
    mouth = short - 0.185                                  # end of the sleeve: stays clear of the lower cup when the leg is bent deep
    tip = short - 0.110                                    # length of the rod: ends below the neck of the sleeve when the leg is bent deep
    if tip + mouth < far + 0.060:
        raise ValueError(f"Federbein{i}: the crystal leaves its sleeve when the leg is stretched ({tip + mouth - far:.3f} m left in it)")
    if sleeve.tool.lod == 2:
        spun(sleeve, a, d, [(0.062, 0.0, "opal_dim"), (0.076, mouth, "ink")], (0, 0, 4))
        spun(rod, b, -d, [(0.044, 0.0, "glow_pink"), (0.044, tip, "glow_pink")], (0, 0, 3))
        return
    n = (12, 8, 0)
    spun(sleeve, a, d, [(0, -0.105, "plum"), (0.074, -0.074, "plum", "0"), (0.105, 0.0, "glow_pink"), (0.080, 0.064, "ink"), (0.056, 0.106, "ink", "0"), (0.076, 0.126, "opal_rose"), (0.099, mouth * 0.42, "opal"),
                        (0.091, mouth * 0.62, "opal", "0"), (0.079, mouth * 0.66, "glow_pink", "0"), (0.081, mouth * 0.71, "opal_dim", "0"), (0.103, mouth * 0.92, "opal_rose"), (0.096, mouth, "glow_pink"),
                        (0.070, mouth - 0.007, "void", "0"), (0.063, mouth - 0.060, "void", "0"), (0, mouth - 0.062, "void", "0")], n)
    # the rod: a six-sided crystal, its facets in the shades of the claws
    spun(rod, b, -d, [(0, -0.105, "glow_deep"), (0.105, 0.0, "opal_rose"), (0.060, 0.082, "opal", "0"), (0.068, 0.100, "opal"), (0.050, 0.114, "glow_pink")], n)
    spun(rod, b, -d, [(0.034, 0.070, "glow_deep"), (0.053, 0.145, lambda k: FACETS[(k + i) % 6]), (0.053, tip, "glow_rose")], (6, 5, 0))


def build(r, b):
    for i in range(LEGS):
        hip, knee, ankle, tip = leg_joints(i)
        g = upper = r.part(f"Bein{i}", hip, b)
        thigh(g, i)
        g = lower = r.part(f"Knie{i}", knee, g)
        shin(g, i)
        spurs(upper, lower, i)
        sleeve, rod, _ = r.strut(i, upper, lower, *piston_joints(i), piston_stroke(i), spring=False)
        piston(sleeve, rod, i)
        g = r.part(f"Fuss{i}", ankle, g)
        foot(g, i)
        r.anchor(f"Krallenpunkt{i}", tip, g)
