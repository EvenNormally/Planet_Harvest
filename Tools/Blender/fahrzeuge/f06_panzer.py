"""f06 crystal crab: body, vent shells, crystal ridge, saddle, gills, tail and the three upgrade stages.

The body is three things: UNDER, the dark trunk between the legs; the carapace, a broad vault on the BODY hull that overhangs the
legs like the shell of a real crab, its edge arched over every thigh; and on it the pearl: six big ribbed scallops (the vent
plates) either side of a dark spine, a fringe of smaller scallops that hang down between the legs, a visor over the face.
Light stands in the seams. The crystals form one ridge: six bunches on the vent shells, the crown behind the rider.
"""
import math

from mathutils import Vector

from fahrzeug_kit import X, Y, Z, Hull, add_faces, axis_frame, monotone, smooth
from f06_mass import (BODY, CROWN, CROWN_TIP, FIELD_ARM, FIELD_WHEEL, GILL, GRIP, HEART, LEGS, PLATES, POD, SEAT, SIDES, TAIL, TAIL_CRYSTAL, UP, WREATH, WREATH_R, YOKE,
                      Limb, cluster_base, gem, gill_pivot, ground, horn, leaf, leg_frame, lens, lerp, line, mir, on_hull, orb, plane_frame, plate_pivot, puff, tapered, turn)

# ------------------------------------------------------------------ trunk and carapace
UNDER = Hull([(2.05, 2.36, 2.10, 1.74, 0.88, 2.2, 2.2), (1.70, 2.60, 2.10, 1.52, 1.52, 2.4, 2.4), (1.05, 2.78, 2.10, 1.33, 1.80, 2.6, 2.6),
              (0.30, 2.84, 2.10, 1.25, 1.96, 2.6, 2.6), (-0.46, 2.84, 2.10, 1.25, 1.90, 2.6, 2.6), (-1.22, 2.76, 2.10, 1.30, 1.70, 2.5, 2.5),
              (-1.75, 2.70, 2.09, 1.36, 1.76, 2.3, 2.3), (-2.35, 2.55, 2.08, 1.51, 1.31, 2.2, 2.2), (-2.85, 2.40, 2.05, 1.77, 0.74, 2.1, 2.1)])
# Lower edge of the carapace: angle on BODY along z. Arches where the thighs swing (measured over all gaits), low between them.
EDGE = monotone([(-2.80, 47.0), (-2.62, 39.5), (-2.40, 35.0), (-2.05, 30.0), (-1.70, 26.5), (-1.50, 26.5), (-1.36, 29.5), (-1.22, 31.0), (-1.08, 28.5), (-0.97, 22.5), (-0.84, 18.0),
                 (-0.74, 23.0), (-0.65, 30.0), (-0.55, 34.8), (-0.46, 36.0), (-0.37, 34.8), (-0.27, 30.0), (-0.18, 23.0), (-0.08, 18.0), (0.02, 22.0), (0.11, 28.0), (0.20, 32.8), (0.30, 34.0),
                 (0.40, 33.0), (0.49, 29.0), (0.57, 23.5), (0.66, 20.0), (0.75, 25.5), (0.84, 32.0), (0.94, 35.8), (1.04, 36.6), (1.15, 36.4), (1.24, 34.2), (1.34, 27.5), (1.45, 20.5), (1.70, 21.0),
                 (1.90, 25.0), (2.03, 35.0)])
SHELL_Z = (-2.80, 2.03)
BAY = (1.12, -1.86, 75.0)                                 # z front, z rear, inner angle of the sunken bays
OUTER = monotone([(SHELL_Z[0], 32.5), (-1.86, 33.6), (-0.60, 39.4), (1.12, 40.0), (SHELL_Z[1], 40.0)])      # their outer angle along z
WALL = (0.03, 0.8)                                        # width of their walls along z and in degrees
SPINE = 77.4                                              # the spine between this angle and its mirror image is sunken as well
RAIL = 76.0                                               # pearl rails beside the spine, hinge line of the vent plates


def brow(z, a):
    """The front edge of the carapace rises to a brow above the field housing."""
    t = min(max((z - 1.84) / (SHELL_Z[1] - 1.84), 0.0), 1.0)
    return 0.17 * t * t * (3 - 2 * t) * max(0.0, math.sin(math.radians(a))) ** 6


ROWS = ((SHELL_Z[0], -2.50, -2.20, BAY[1] - WALL[0], BAY[1], -1.50, -1.36, -1.22, -1.08, -0.97, -0.84, -0.65, -0.55, -0.37, -0.27, -0.08, 0.11, 0.20, 0.40, 0.49, 0.66, 0.84, 0.94,
         BAY[0], BAY[0] + WALL[0], 1.30, 1.45, 1.66, 1.88, SHELL_Z[1]),
        (SHELL_Z[0], -2.45, -2.15, BAY[1] - WALL[0], BAY[1], -1.62, -1.40, -1.08, -0.84, -0.60, -0.32, -0.08, 0.15, 0.45, 0.66, 0.88, BAY[0], BAY[0] + WALL[0], 1.45, 1.75, SHELL_Z[1]),
        (SHELL_Z[0], -1.8, -1.22, -0.84, -0.46, -0.08, 0.30, 0.66, 1.09, 1.45, SHELL_Z[1]))          # stations of the carapace per level


def rim(z, lod=0):
    """Highest edge of the carapace close to z, as this level draws it: shells above it stay on the vault where the edge is steep."""
    z0, z1 = next(((a, b) for a, b in zip(ROWS[lod], ROWS[lod][1:]) if z <= b), ROWS[lod][-2:])
    drawn = lerp(EDGE(z0)[0], EDGE(z1)[0], (z - z0) / (z1 - z0))
    return max([EDGE(z + e)[0] for e in (-0.07, -0.035, 0, 0.035, 0.07)] + [drawn])


def shell_at(z, a, off=0.0):
    return BODY.at(z, a, off) + UP * brow(z, a)


def carapace(b):
    """Closed vault: dark, everything pearl lies on it. Bays under the vent shells and the spine are sunken."""
    lod = b.tool.lod
    z1, z0, a1 = BAY
    rows = ROWS[lod]
    cols = [47, 56, 66, a1, a1 + 0.5, SPINE - 0.7, SPINE, 90]
    margin = (0.0, 0.5)
    if lod == 1:
        cols, margin = [50, 63, a1, a1 + 0.5, SPINE - 0.7, SPINE, 90], (0.0,)
    if lod == 2:
        cols, margin = [64, 90], (0.0,)

    def off(z, a, a0):
        if lod == 2 or not z0 - 1e-6 <= z <= z1 + 1e-6:
            return -0.06 if lod == 2 and 40 < a < 85 and z0 < z < z1 else 0.0
        return -0.14 if a0 - 1e-6 <= a <= a1 + 1e-6 else -0.075 if a >= SPINE - 1e-6 else 0.0
    verts, faces, colors, count = [], [], [], 0
    for i, z in enumerate(rows):
        e, a0 = EDGE(z)[0], OUTER(z)[0]
        half = cols if lod == 2 else [a0 - WALL[1], a0] + cols
        if e + 2 > half[0]:                                 # the ends are narrower
            half = [90 - (90 - c) * (88 - e) / (90 - half[0]) for c in half]
        half = [lerp(e, half[0], m) for m in margin] + half
        right = [shell_at(z, a, off(z, a, a0)) for a in half]
        ring = right + [mir(p, -1) for p in reversed(right[:-1])]
        lip = ring[0]
        ring += [Vector((-lip.x * 0.60, lip.y - 0.03, z)), Vector((lip.x * 0.60, lip.y - 0.03, z))]
        count = len(ring)
        verts += [(p.x, p.y, z) for p in ring]
        if i:
            zm = (z + rows[i - 1]) / 2
            for k in range(count):
                j = (k + 1) % count
                faces.append(((i - 1) * count + k, (i - 1) * count + j, i * count + j, i * count + k))
                h = min(k, 2 * (len(half) - 1) - 1 - k)      # column seen from its own side
                am = (half[h] + half[h + 1]) / 2 if 0 <= h < len(half) - 1 else 0
                sunk = z0 - WALL[0] < zm < z1 + WALL[0] and a0 - WALL[1] < am < a1 + 0.5
                colors.append("shell_night" if sunk and lod < 2 or h < 0 or k >= count - 3 else "shell_deep" if am > SPINE - 0.7 else "pearl_shade")
    faces += [tuple(range(count))[::-1], tuple(range((len(rows) - 1) * count, len(rows) * count))]
    add_faces(b, verts, faces, colors + ["shell_night", "shell_night"])
    ground(b, verts, faces)


LOBES = ((-1.62, -1.24, -1.99), (-0.84, -0.48, -1.20), (-0.08, 0.28, -0.44), (0.66, 1.02, 0.32), (1.47, 1.87, 1.06))      # middle, front and rear end along z


def fringe(b):
    """Scallops along the edge: one hangs down between every pair of legs, with a crystal spike; the arches over the thighs stay free."""
    lod = b.tool.lod
    for q, (zm, z1, z0) in enumerate(LOBES):
        if lod == 2:                                        # three faces along z: only the hanging middle of the lobe
            z0, z1 = zm - 0.22, zm + 0.22
        for s, _ in SIDES:
            def at(x, y, o, s=s, z0=z0, z1=z1):
                z = lerp(z0, z1, (x + 1) / 2)
                u = (y + 1) / 2
                a = lerp(rim(z, lod) + 2.6, min(OUTER(z)[0], 41) - (1.2, 1.2, -0.5)[lod] if z < 1.2 else (36.0, 36.0, 33.0)[lod], u)
                return mir(shell_at(z, a, 0.045 * (1 - u) + o), s)
            puff(b, at, 9, 5, "pearl", "pearl_shade", 0.050, 0.030, 0.11, (5, 0.034, "x"), sink=0.05, soft=0.30)
            z, a = zm, EDGE(zm)[0] + 8.0
            out = BODY.normal(z, a)
            out = Vector((out.x, 0.55 + 0.08 * q, 0.10 + 0.12 * q)).normalized()
            horn(b, mir(BODY.at(z, a, 0.085), s), mir(out, s), (0.085, 0.085, 0.095, 0.105, 0.105)[q], (0.26, 0.28, 0.32, 0.38, 0.42)[q], "pearl", mir((-0.05, 0.05, 0.10), s), 8, 1, "glow_pink", 0.10)


def trunk(b):
    UNDER.core(b, -2.85, 2.05, 0.0, "shell_deep", 14, 22)
    b.tool.crab_ground = {(b.name, b.tool.lod): list(b.tool.hull_cores[(id(UNDER), b.tool.lod)])}
    # hip sockets: a pearl cup that opens outwards and upwards, where the thigh swings, on a stout root out of the trunk
    for i in range(LEGS):
        hip, d, _ = leg_frame(i)
        way = (d * 0.50 + UP * 0.87).normalized()
        tapered(b, [(*(hip - d * 0.95 + UP * 0.02), 0.34), (*(hip - d * 0.52 - UP * 0.14), 0.315), (*(hip - d * 0.20 - UP * 0.26), 0.20)], "shell_deep", 10, 2, lv=1)
        turn(b, hip, way, [(0.15, -0.44, "pearl_shade"), (0.30, -0.33, "pearl"), (0.368, -0.17, "pearl"), (0.372, -0.09, "pearl"), (0.350, -0.055, "pearl_rose"), (0.326, -0.07, "shell_night"),
                           (0.27, -0.20, "shell_night"), (0, -0.345, "shell_night")], 16 if b.tool.lod else 20, 1, (1, 4, 6))
    # belly: pearl bands, broken round the heart
    for z0, z1, c in ((-2.70, -2.10, "pearl_rose"), (-2.02, -1.44, "pearl"), (-1.36, -0.80, "pearl"), (0.62, 1.12, "pearl"), (1.20, 1.62, "pearl_rose")):
        puff(b, on_hull(UNDER.at, z0, z1, -140, -40), 3, 9, c, "pearl_shade", 0.040, 0.015, 0.12, (2, 0.018, "x"), sink=0.03, soft=0.30, lv=1)
    for s in (-1, 1):
        puff(b, on_hull(UNDER.at, -0.70, 0.52, -70, -40, s), 5, 4, "pearl", "pearl_shade", 0.036, 0.012, 0.12, sink=0.03, soft=0.40, lv=1)
    floor = Vector((0, UNDER.at(HEART.z, -90).y, HEART.z))
    turn(b, floor, -UP, [(0.60, -0.05, "pearl"), (0.70, 0.05, "pearl"), (0.68, 0.12, "pearl"), (0.58, 0.15, "pearl_rose"), (0.50, 0.08, "shell_night"), (0.51, -0.05, "shell_night")], 32, 2, ring=True)
    for z in (-2.06, -1.40, 1.16):
        line(b, [UNDER.at(z, a, 0.010) for a in (-126, -108, -90, -72, -54)], 0.024, steps=1, lv=0)


def stern(b):
    """Collar the tail comes out of, the two rear shells over it, the skirt above the gills, socket of the rear crystal."""
    m, lod = Vector((0, TAIL[0].y, -2.80)), b.tool.lod
    turn(b, m, -Vector(Z), [(0.46, -0.12, "pearl_shade"), (0.60, 0.02, "pearl"), (0.60, 0.09, "pearl"), (0.545, 0.13, "pearl_rose"), (0.49, 0.07, "shell_night")], 28, 2, (2,), (1.0, 0.62))
    for s in (-1, 1):
        puff(b, on_hull(shell_at, -2.66, -1.96, lambda z: max(47.0, EDGE(z)[0] + 6), 78, s), 6, 9, "pearl", "pearl_shade", 0.050, 0.030, 0.10, (4, 0.032, "y"), sink=0.05, soft=0.40)
        puff(b, on_hull(shell_at, -2.55, -2.04, lambda z: rim(z, lod) + 2.4, lambda z: max(45.0, rim(z, lod) + 5.0), s), 9, 3, "pearl_rose", "pearl_shade", 0.045, 0.015, 0.12, (4, 0.020, "x"), sink=0.05, soft=0.40, lv=1)
        line(b, [mir(BODY.at(z, a, 0.010), s) for z, a in ((-1.93, 74), (-1.93, 62), (-1.95, 50), (-2.02, 46), (-2.30, 46), (-2.56, 48))], 0.028)
    turn(b, TAIL_CRYSTAL, BODY.normal(TAIL_CRYSTAL.z, 90), [(0.16, -0.05, "pearl"), (0.225, 0.02, "pearl"), (0.215, 0.085, "pearl"), (0.165, 0.105, "pearl_rose"), (0.13, 0.05, "shell_night"), (0, 0.04, "shell_night")], 18, 1, (2,))


def back(b):
    """Visor, front shoulders, spine, light under the vent shells and beside the spine, socket of the crown."""
    lod = b.tool.lod
    puff(b, on_hull(shell_at, 1.22, 1.96, 66, 114), 6, 10, "pearl", "pearl_shade", 0.055, 0.035, 0.09, (5, 0.034, "y"), sink=0.05, soft=0.45)
    for s in (-1, 1):
        puff(b, on_hull(shell_at, 1.21, 1.90, 40, 57, s), 6, 7, "pearl_rose", "pearl_shade", 0.050, 0.025, 0.10, (3, 0.028, "y"), sink=0.05, soft=0.45, lv=1)
        line(b, [mir(BODY.at(z, 79.3, -0.062), s) for z in (1.10, 0.75, 0.35, -0.05, -0.45, -0.85, -1.12)], 0.026, "glow_pink", 1, 5)
        line(b, [mir(shell_at(z, a, 0.010), s) for z, a in ((1.17, 74), (1.17, 62), (1.17, 50), (1.17, 42))], 0.026, steps=1)
        for k in range(6 if lod == 0 else 0):               # gills of light under the vent shells
            z = 0.86 - k * 0.50
            line(b, [mir(BODY.at(z, a, -0.125), s) for a in (44, 54, 64, 73)], 0.026, "glow_pink", 1, 4, lv=0)
    for z, half in ((-0.72, 0.14), (-0.98, 0.10)):          # vertebrae between saddle and crown
        puff(b, on_hull(BODY.at, z - half, z + half, 81, 99, raise_=-0.075), 2, 4, "pearl", "pearl_shade", 0.065, 0.02, 0.16, sink=0.03, soft=0.6, lv=0)
    c = Vector((CROWN.x, 0, CROWN.z))
    turn(b, c, UP, [(0.46, 2.76, "pearl_shade"), (0.56, 2.92, "pearl"), (0.55, 3.06, "pearl"), (0.47, 3.16, "glow_pink"), (0.415, 3.17, "glow_pink"), (0.365, 3.12, "shell_night"), (0.365, 2.76, "shell_night")], 30, 2, (2, 5), ring=True)
    for k in range(6):                                      # calyx of the crown
        a = math.radians(30 + 60 * k)
        d = Vector((math.cos(a), 0, math.sin(a)))
        tall = 0.10 if k in (1, 4) else 0.0                 # front and rear leaf are the tallest
        leaf(b, [(c + d * 0.515 + UP * 2.98, 0.17, d), (c + d * 0.590 + UP * 3.16, 0.20, d), (c + d * 0.585 + UP * (3.34 + tall * 0.5), 0.13, d), (c + d * 0.520 + UP * (3.52 + tall), 0.0, d)],
             "pearl", "pearl_rose", None, 0.055, -0.28, 6, 7, 1)


def saddle(b):
    """Violet kneeling cushion in a flower of pearl: two side leaves, a high one behind the feet, a low one towards the yoke."""
    turn(b, (0, 0, 0.02), UP, [(0.30, 2.98, "shell_deep"), (0.30, 3.20, "shell_deep"), (0.40, 3.33, "shell_plum"), (0.44, 3.41, "shell_plum"), (0.42, 3.46, "shell_plum")], 26, 2, (1,), (0.94, 1.16))
    for e, z0, z1 in ((0, -0.415, 0.005), (1, 0.035, 0.455)):
        def at(x, y, o, z0=z0, z1=z1):
            return Vector((0.385 * x, SEAT.y - 0.075 + o, lerp(z0, z1, (y + 1) / 2)))
        puff(b, at, 5, 3, "cushion", "cushion", 0.066, 0.010, 0.14, sink=0.03, soft=0.45)
    leaf(b, [((0, 3.18, -0.34), 0.24, (0, 0.2, -1)), ((0, 3.42, -0.555), 0.40, (0, 0.2, -1)), ((0, 3.64, -0.610), 0.34, (0, 0.2, -1)), ((0, 3.84, -0.660), 0.0, (0, 0.2, -1))],
         "pearl", "pearl_rose", None, 0.085, -0.22, 8, 10)
    leaf(b, [((0, 3.12, 0.36), 0.20, (0, 0.5, 1)), ((0, 3.30, 0.585), 0.30, (0, 0.5, 1)), ((0, 3.44, 0.640), 0.20, (0, 0.5, 1)), ((0, 3.55, 0.665), 0.0, (0, 0.3, 1))], "pearl", "pearl_rose", None, 0.065, -0.22, 6, 8, 1)
    for s in (-1, 1):
        leaf(b, [((s * 0.25, 3.10, 0.02), 0.26, (s, 0.2, 0)), ((s * 0.475, 3.28, 0.02), 0.44, (s, -0.3, 0)), ((s * 0.560, 3.46, 0.01), 0.36, (s, -0.3, 0)), ((s * 0.600, 3.62, -0.02), 0.0, (s, -0.1, 0))],
             "pearl", "pearl_rose", None, 0.075, -0.16, 8, 9)
    turn(b, (YOKE.x, 0, YOKE.z), UP, [(0.23, 2.96, "pearl_shade"), (0.225, 3.10, "pearl"), (0.185, 3.215, "pearl"), (0.140, 3.235, "glow_pink"), (0.115, 3.20, "glow_pink"), (0, 3.17, "shell_night")], 22, 2, (1,))


# ------------------------------------------------------------------ vent shells and crystals
RIBS = 4


def plate_at(k, s):
    """Vent shell k: a scallop, hinged beside the spine, that rises to the rear over the next one; its outer edge is waved by the ribs."""
    z0, z1 = PLATES[k][0], PLATES[k][1] - (0.12 if k < 2 else 0.06)

    def at(x, y, o):
        u, v = (x + 1) / 2, (y + 1) / 2
        wave = abs(math.sin(math.pi * RIBS * u)) ** 0.7
        z = lerp(z0, z1, u)
        z = lerp(z, (z0 + z1) / 2, 0.34 * v)                # the ribs run together towards the hinge
        vault = (0.190, 0.190, 0.085)[k] * (1 - x * x) * (1 - (2 * v - 1) ** 2)
        return mir(BODY.at(z, lerp(OUTER(z)[0] + 3.0 - 1.8 * wave, 74.2, v), lerp(0.010, 0.130 if k < 2 else 0.080, u) + vault + o), s)
    return at


def plate_spot(k, s):
    """Point of shell k under its crystals and the normal of the shell there."""
    at = plate_at(k, s)
    foot, _ = cluster_base(k, s)
    best = min(((at(i / 14, j / 14, 0) - foot).length, i / 14, j / 14) for i in range(-9, 10) for j in range(-9, 10))
    _, x, y = best
    n = (at(x + 0.03, y, 0) - at(x - 0.03, y, 0)).cross(at(x, y + 0.03, 0) - at(x, y - 0.03, 0)).normalized()
    return at(x, y, 0), n if n.y > 0 else -n


def plate(g, k, s):
    puff(g, plate_at(k, s), 12, 7, "pearl", "pearl_rose", 0.034, 0.0, 0.07, (RIBS, 0.042, "x"), thick=0.040, soft=0.22, back="shell_plum", fine=True)
    p, n = plate_spot(k, s)
    turn(g, p, n, [(0.19, -0.01, "pearl_shade"), (0.262, 0.035, "pearl_rose"), (0.250, 0.085, "pearl_rose"), (0.185, 0.100, "glow_pink"), (0.150, 0.060, "glow_pink"), (0, 0.055, "shell_night")], 18, 1, (2,))


CLUSTERS = (                                               # along u (outwards), along v (forwards), lean u, lean v, radius, height, level
    ((0.0, 0.0, 0.0, 0.0, 0.128, 0.92, 2), (0.145, -0.07, 0.54, -0.20, 0.084, 0.60, 1), (-0.07, 0.13, -0.26, 0.42, 0.080, 0.50, 1), (-0.08, -0.09, -0.28, -0.34, 0.066, 0.38, 0)),
    ((0.0, 0.0, 0.05, -0.05, 0.138, 1.04, 2), (0.09, 0.08, 0.40, 0.24, 0.096, 0.66, 1), (-0.09, 0.06, -0.28, 0.24, 0.078, 0.48, 1), (0.03, -0.11, 0.12, -0.44, 0.076, 0.46, 0)),
    ((0.0, 0.0, 0.08, -0.12, 0.120, 0.84, 2), (0.10, 0.05, 0.46, 0.14, 0.086, 0.56, 1), (-0.05, -0.10, -0.10, -0.42, 0.080, 0.48, 1), (-0.08, 0.09, -0.24, 0.34, 0.064, 0.34, 0)))


def bunch(g, foot, n, lead, crystals, sink=0.05):
    """Crystals out of one foot point; n = normal of the ground, lead = direction of the tallest one."""
    n, lead = Vector(n).normalized(), Vector(lead).normalized()
    u = n.cross(Vector(Z)).normalized()
    v = u.cross(n)
    for i, (pu, pv, lu, lv_, r, h, level) in enumerate(crystals):
        gem(g, Vector(foot) + u * pu + v * pv, lead + u * lu + v * lv_, r, h, i, level, sink=sink + 0.004 * i)


def cluster(g, k, s):
    _, lead = cluster_base(k, s)
    p, n = plate_spot(k, s)
    # u = n x z points to +x on both sides: the left bunch is the mirrored right one
    bunch(g, p + n * 0.055, n, lead, [(s * pu, pv, s * lu, lv_, r, h, level) for pu, pv, lu, lv_, r, h, level in CLUSTERS[k]], 0.03)


def crown(g):
    foot = CROWN - UP * 0.30
    gem(g, foot, UP, 0.250, CROWN_TIP - foot.y, 3, 2, 6)
    turn(g, CROWN, UP, [(0, -0.36, "shell_deep"), (0.315, -0.36, "shell_deep"), (0.325, 0.06, "shell_deep"), (0.27, 0.16, "glow_pink"), (0, 0.16, "glow_pink")], 20, 1)
    for k, (deg, lean, r, h, level) in enumerate(((15, 0.27, 0.115, 1.00, 1), (88, 0.40, 0.095, 0.72, 1), (150, 0.24, 0.108, 1.14, 1), (222, 0.38, 0.090, 0.66, 0), (290, 0.30, 0.100, 0.88, 1))):
        a = math.radians(deg)
        d = Vector((math.cos(a), 0, math.sin(a)))
        gem(g, CROWN + d * 0.185 + UP * 0.10, d * lean + UP, r, h - 0.08, k + 1, level)


# ------------------------------------------------------------------ yoke, gills, heart, tail
def yoke(g):
    """Stem of floating pearl drops, two swan-necked grips, a lens the rider looks at."""
    orb(g, YOKE, 0.120, "shell_deep", 16)
    stem = [(0, 3.33, 0.92), (0, 3.62, 1.00), (0, 3.92, 0.98), (0, 4.13, 0.86)]
    tapered(g, [(*p, w) for p, w in zip(stem, (0.050, 0.044, 0.040, 0.040))], "glow_pink", 7, 3)
    for q, (a, b, w) in enumerate((((0, 3.40, 0.945), (0, 3.68, 1.005), 0.108), ((0, 3.70, 1.006), (0, 3.95, 0.968), 0.096), ((0, 3.965, 0.962), (0, 4.13, 0.862), 0.080))):
        p, d = Vector(a), Vector(b) - Vector(a)
        h = d.length
        turn(g, p, d, [(0, 0.0, "pearl_shade"), (w * 0.80, h * 0.16, "pearl"), (w, h * 0.42, "pearl"), (w * 0.72, h * 0.80, "pearl_rose"), (0, h * 0.97, "pearl_rose")], 14, 1, (1,))
    for s in (-1, 1):
        bar = [(s * 0.03, 4.12, 0.86, 0.052), (s * 0.15, 4.225, 0.770, 0.056), (s * 0.25, 4.315, 0.605, 0.042), (s * 0.34, 4.33, 0.53, 0.030), (s * 0.45, 4.325, 0.487, 0.030)]
        tapered(g, bar, "pearl", 10, 3)
        tapered(g, [(s * 0.268, 4.322, 0.585, 0.046), (s * 0.34, 4.331, 0.530, 0.049), (s * 0.435, 4.326, 0.492, 0.046)], "cushion", 10, 3, lv=1)
        orb(g, (s * 0.462, 4.325, 0.482), 0.058, "pearl", 12, lv=1)
    lens(g, Vector((0, 4.170, 0.850)), (0, 0.75, -0.65), 0.118, 0.040, 18)
    leaf(g, [((0, 4.10, 0.935), 0.09, (0, 0.2, 1)), ((0, 4.23, 0.985), 0.125, (0, 0.2, 1)), ((0, 4.34, 0.965), 0.08, (0, 0.4, 1)), ((0, 4.43, 0.905), 0.0, (0, 0.8, 1))], "pearl", "pearl_rose", None, 0.040, -0.25, 6, 8, 1)


def gill(g, j, s):
    z, a = GILL[j]
    long, high = (0.27, 0.25, 0.24)[j], (17.0, 17.0, 16.0)[j]

    def at(x, y, o):
        u = (x + 1) / 2
        return mir(BODY.at(z - long * u + 0.05 * y * y, a - 10 + y * (high - 4.0 * u), 0.020 + 0.090 * u * (1 - 0.5 * y * y) + o), s)
    puff(g, at, 2, 4, "pearl_rose", "pearl", 0.016, 0.012, 0.14, thick=0.018, soft=0.75, back="shell_plum", lv=1)
    line(g, [mir(BODY.at(z + 0.05 * d * d, a - 10 + d * high, 0.004), s) for d in (-0.72, 0, 0.72)], 0.030, "shell_plum", 1, 4, lv=0)


def heart(g):
    turn(g, HEART, -UP, [(0, -0.16, "glow_pink"), (0.29, -0.10, "glow_pink"), (0.37, 0.0, "rose_quartz"), (0.32, 0.09, "glow_pink"), (0.21, 0.155, "glow_rose"), (0, 0.18, "glow_rose")], 9, 2, (1, 3), (1.0, 1.0))


TAIL_SIZE = ((0.42, 0.150), (0.38, 0.140), (0.29, 0.115), (0.13, 0.065))


def tail(g, i):
    a, b = TAIL[i], TAIL[i + 1]
    d = (b - a).normalized()
    up = Vector(X).cross(d)                                 # away from the curl
    up = up if up.y > 0 or i == 2 and up.z < 0 else -up
    m, n = plane_frame(a, d, X, up), (b - a).length
    (w0, h0), (w1, h1) = TAIL_SIZE[i], TAIL_SIZE[i + 1]
    lens(g, a, X, h0 * 1.12, w0 * 0.86, 18, lv=2)
    lod = g.tool.lod
    core = Limb([(0.02, 0, 0, 0.02, w0 * .66, h0 * .62, h0 * .62, 2.2), (n * 0.5, 0, .02, n * 0.5, (w0 + w1) * .36, (h0 + h1) * .31, (h0 + h1) * .31, 2.2), (n * (1.0 if i < 2 else 0.96), 0, 0, n * (1.0 if i < 2 else 0.96), w1 * (.62 if i < 2 else .8), h1 * (.62 if i < 2 else .95), h1 * (.62 if i < 2 else .95), 2.2)], m)
    core.core(g, 3, 12, "shell_deep", lv=1, off=-0.015 if lod else 0.0)
    form = Limb([(h0 * 0.5, 0, .01, h0 * 0.5, w0 * .93, h0 * 1.02, h0, 2.3), (n * 0.55, 0, .035, n * 0.55, (w0 + w1) * .52, (h0 + h1) * .55, (h0 + h1) * .5, 2.3), (n * 1.02, 0, .02, n * 1.02, w1 * 1.08, h1 * 1.12, h1, 2.3)], m)
    if lod == 2:
        form.core(g, 3, 6, "pearl")
    puff(g, form.patch(h0 * (1.15 if i == 0 else 1.0), n * (0.84 if i == 2 else 0.82 if lod else 0.99), *((3, 177) if lod == 0 else (10, 170)), 0.0, 0.040), 6, 9, "pearl", "pearl_shade", 0.034, 0.016, 0.10, (2, 0.032, "x"), sink=0.07, soft=0.30, lv=1)
    puff(g, form.patch(n * 0.34, n * 0.82, 215, 325), 3, 5, "pearl_rose", "pearl_shade", 0.020, 0.010, 0.14, sink=0.07, soft=0.5, lv=0)
    if i == 2:                                              # fan of pearl feathers round a crystal
        for k in (-2, -1, 1, 2):
            c = math.radians(30 * k)
            out = (d * math.cos(c) + Vector(X) * math.sin(c)).normalized()
            root = b - d * 0.10 + Vector((0.042 * k, 0, 0)) + up * 0.022 * (1 if k % 2 else -1)
            long, wide = (0.42, 0.34)[abs(k) - 1], (0.105, 0.090)[abs(k) - 1]
            leaf(g, [(root, 0.035, up), (root + out * long * 0.40 + up * 0.02, wide, up), (root + out * long * 0.75 + up * 0.05, wide * 0.8, up), (root + out * long + up * 0.09, 0.0, up)],
                 "pearl" if k % 2 else "pearl_rose", "pearl_shade", None, 0.034, -0.15, 4, 7, 2 if k % 2 else 1)
        gem(g, b - d * 0.02, d + up * 0.1, 0.060, 0.38, 1, 2)


# ------------------------------------------------------------------ stage 1: storage pods beside the tail
SAC = Vector((0, -0.12, -0.10))                            # middle of the pod from its pivot


def storage(st, s):
    """Five long sepals hold the pod like the calyx of a lantern flower, two pearl branches carry them."""
    c = mir(POD, s) + SAC
    top, low = c + UP * 0.57, c - UP * 0.57
    turn(st, top, UP, [(0.10, -0.110, "pearl_shade"), (0.20, -0.080, "pearl"), (0.185, 0.0, "pearl"), (0.09, 0.055, "pearl"), (0, 0.065, "pearl")], 18, 2, (2,))
    turn(st, low, -UP, [(0.08, -0.06, "pearl_shade"), (0.17, -0.045, "pearl"), (0.14, 0.015, "pearl"), (0, 0.07, "pearl")], 18, 1)
    for k in range(5):
        if st.tool.lod == 2 and k % 2:
            continue
        a = math.radians(90 - 90 * s + s * (18 + 72 * k))
        d = Vector((math.cos(a), 0, math.sin(a)))
        leaf(st, [(c + d * 0.08 + UP * 0.500, 0.050, d), (c + d * 0.300 + UP * 0.435, 0.095, d), (c + d * 0.410 + UP * 0.25, 0.125, d), (c + d * 0.440 + UP * 0.0, 0.135, d), (c + d * 0.385 - UP * 0.31, 0.105, d), (c + d * 0.250 - UP * 0.48, 0.070, d), (c + d * 0.06 - UP * 0.555, 0.040, d)],
             "pearl", "pearl_rose", None, 0.045, -0.15, 4, 10)
    for pts in ([(0.52, 2.10, -2.70, 0.095), (0.74, 2.38, -2.86, 0.085), (1.02, 2.36, -3.10, 0.055)], [(0.60, 1.86, -2.60, 0.095), (0.76, 1.42, -2.76, 0.080), (1.03, 1.215, -3.09, 0.045)]):
        tapered(st, [(s * x, *rest) for x, *rest in pts], "pearl_shade", 9, 4, lv=1)
    gem(st, top + UP * 0.04, UP + Vector((s * 0.12, 0, -0.25)), 0.080, 0.38, 1, 1)


def sac(g, s):
    """The pod: a big soft crystal with a band of light."""
    c = mir(POD, s) + SAC
    turn(g, c, UP, [(0.095, -0.42, "shell_deep"), (0.105, -0.36, "glow_pink"), (0.205, -0.25, "bubble"), (0.268, -0.09, "bubble"), (0.284, 0.0, "glow_pink"), (0.282, 0.05, "bubble"), (0.255, 0.18, "bubble"), (0.180, 0.33, "glow_pink"), (0.105, 0.42, "shell_deep"),
                    (0.104, 0.515, "shell_deep")], 20, 2, (3, 5))


# ------------------------------------------------------------------ stage 2: halo of crystals round the crown
def big_storage(st):
    """Bearing ring under the halo on two forked pearl branches from the spine."""
    y = WREATH.y - 0.20
    turn(st, (0, y, WREATH.z), UP, [(0.70, -0.030, "pearl_shade"), (0.80, -0.055, "pearl"), (0.88, 0.0, "pearl"), (0.85, 0.040, "glow_pink"), (0.72, 0.040, "glow_pink"), (0.68, 0.0, "pearl_shade")][::2 if st.tool.lod == 2 else 1], 36, 2, ring=True)
    for e, foot, knee in ((1, (0, 3.02, -0.98), (0, 3.20, -0.86)), (-1, (0, 2.72, -2.26), (0, 2.98, -2.40))):
        for s in (-1, 1):
            a = math.radians(24)
            end = Vector((s * math.sin(a) * 0.79, y - 0.02, WREATH.z + e * math.cos(a) * 0.79))
            tapered(st, [(s * 0.11, foot[1], foot[2], 0.085), (s * 0.15, knee[1], knee[2], 0.080), (*end, 0.050)], "pearl_shade", 9, 4, up=X)


def wreath(g):
    R, lod = WREATH_R, g.tool.lod
    turn(g, WREATH, UP, [(R - 0.055, -0.135, "glow_pink"), (R + 0.055, -0.135, "shell_deep"), (R + 0.095, -0.03, "shell_deep"), (R + 0.055, 0.045, "glow_pink"), (R - 0.055, 0.045, "shell_deep"), (R - 0.095, -0.03, "shell_deep")] if lod < 2 else
         [(R - 0.06, -0.12, "pearl"), (R + 0.12, -0.05, "pearl"), (R + 0.05, 0.06, "glow_pink")], 40, 2, ring=True, base=True)
    count = 8
    for k in range(count):
        a = 2 * math.pi * k / count

        def at(x, y, o, a=a):                               # pearl segment that wraps the outer half of the ring
            q, p = a + x * 0.345, math.radians(12 + 92 * y)
            rad, h = R + math.cos(p) * (0.105 + o), -0.035 + math.sin(p) * (0.095 + o)
            return WREATH + Vector((math.cos(q) * rad, h, math.sin(q) * rad))
        puff(g, at, 6, 6, "pearl", "pearl_rose", 0.030, 0.010, 0.13, sink=0.03, soft=0.45, lv=1)
    n = (12, 8, 4)[lod]
    for k in range(n):
        a = 2 * math.pi * (k + 0.5) / n
        d, t = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
        q = k % 3
        gem(g, WREATH + d * (R + 0.004) + UP * 0.030, UP + d * (0.22, 0.05, 0.28)[q] + t * (0.10, -0.22, 0.24)[q], (0.092, 0.074, 0.066)[q], (0.50, 0.38, 0.30)[q], k, 2)


# ------------------------------------------------------------------ stage 3: field arms
def arm_socket(st, s):
    a, n = mir(FIELD_ARM, s), mir(BODY.normal(1.36, 42.0), s)
    turn(st, a, n, [(0.24, -0.14, "pearl_shade"), (0.290, 0.0, "pearl"), (0.270, 0.065, "pearl"), (0.215, 0.080, "glow_pink"), (0.190, 0.03, "glow_pink"), (0.17, -0.11, "shell_night")], 24, 1, (1, 4), ring=True)


def field_arm(g, s):
    a, w = mir(FIELD_ARM, s), mir(FIELD_WHEEL, s)
    orb(g, a, 0.17, "shell_deep", 18)
    hub = w - Vector((0, 0, 0.17))
    pts = [a, Vector((s * 1.90, 2.98, 1.62)), Vector((s * 2.05, 3.22, 2.02)), Vector((s * 1.96, 3.27, 2.36)), hub]
    if g.tool.lod == 2:
        tapered(g, [(*p, r) for p, r in zip(pts, (0.13, 0.15, 0.14, 0.12, 0.09))], "pearl", 13, 4)
        return
    tapered(g, [(*p, r) for p, r in zip(pts, (0.085, 0.080, 0.070, 0.058, 0.050))], "shell_deep", 9, 4)
    path = smooth([tuple(p) for p in pts], 6)
    for q, (i0, i1, r) in enumerate(((3, 9, 0.165), (9, 15, 0.150), (15, 21, 0.114))):     # three floating drops
        p, e = Vector(path[i0]), Vector(path[i1])
        d, h = e - p, (e - p).length
        turn(g, p, d, [(0, 0.02, "glow_pink"), (r * 0.62, 0.035, "pearl_shade"), (r, h * 0.30, "pearl"), (r * 0.94, h * 0.58, "pearl"), (r * 0.60, h * 0.90, "pearl_rose"), (0, h * 0.94, "pearl_rose")], 16, 2, (1, 4))
    i = 8
    horn(g, Vector(path[i]) + Vector((s * 0.05, 0.10, -0.02)), Vector((s * 0.5, 1.0, -0.4)), 0.060, 0.28, "pearl", (0, 0.03, -0.12), 7, 1, "glow_pink")


def field_wheel(g, s):
    """Emitter: a big lens in a pearl ring, three pearl petals and three crystals reach forward; all of it turns."""
    c = mir(FIELD_WHEEL, s)
    turn(g, c, Z, [(0.330, -0.06, "pearl_shade"), (0.410, -0.080, "pearl"), (0.452, -0.01, "pearl"), (0.425, 0.060, "pearl"), (0.375, 0.080, "pearl_rose"), (0.325, 0.030, "shell_night")], 32, 2, ring=True)
    turn(g, c, Z, [(0.06, -0.13, "shell_deep"), (0.17, -0.09, "shell_deep"), (0.36, -0.035, "shell_night"), (0.35, 0.010, "shell_night"), (0.205, 0.020, "pearl"), (0.215, 0.070, "pearl"), (0.170, 0.085, "glow_pink"), (0.110, 0.140, "glow_pink"), (0, 0.165, "glow_rose")],
         24, 2, (1, 5))
    for k in range(3):
        for e, q in enumerate((0.0, math.pi / 3)):
            a = 2 * math.pi * k / 3 + q
            d = Vector((math.cos(a), math.sin(a), 0))
            f = Vector(Z)
            if e == 0:
                leaf(g, [(c + d * 0.415 + f * 0.0, 0.11, d), (c + d * 0.455 + f * 0.09, 0.145, d), (c + d * 0.415 + f * 0.19, 0.09, d), (c + d * 0.330 + f * 0.28, 0.0, d)], "pearl", "pearl_rose", None, 0.040, -0.22, 4, 8, 1)
            else:
                gem(g, c + d * 0.400 + f * 0.05, d * 0.15 + f, 0.055, 0.20, k, 1)


# ------------------------------------------------------------------ all parts
def build(r, b):
    trunk(b)
    carapace(b)
    fringe(b)
    stern(b)
    back(b)
    saddle(b)
    for k in range(3):
        for s, _ in SIDES:
            i = 2 * k + (0 if s < 0 else 1)
            g = r.part(f"Panzer{i}", plate_pivot(k, s), b)
            plate(g, k, s)
            cluster(r.part(f"Kristall{i}", cluster_base(k, s)[0], g), k, s)
    g = r.part("Kristall6", TAIL_CRYSTAL, b)
    n = BODY.normal(TAIL_CRYSTAL.z, 90)
    bunch(g, TAIL_CRYSTAL + n * 0.05, n, (0, 0.8, -1), ((0, 0, 0, 0, 0.100, 0.66, 2), (0.075, 0.03, 0.42, 0.15, 0.072, 0.46, 1), (-0.075, 0.03, -0.46, 0.10, 0.066, 0.38, 1)))
    crown(r.part("Krone", CROWN, b))
    yoke(r.part("Lenker", YOKE, b))
    for s, t in SIDES:
        for j in range(3):
            gill(r.part(f"Kieme_{t}{j}", gill_pivot(j, s), b), j, s)
    parent = b
    for i in range(3):
        parent = r.part(f"Schwanz{i}", TAIL[i], parent)
        tail(parent, i)
    heart(r.part("Herz", HEART, b))

    st = r.part("Kristallspeicher", (0, POD.y, POD.z), b, stage=1)
    for s, t in SIDES:
        storage(st, s)
        sac(r.part("Speichersack_" + t, mir(POD, s), st), s)
    st = r.part("Grossspeicher", WREATH, b, stage=2)
    big_storage(st)
    wreath(r.part("Speicherkranz", WREATH, st))
    st = r.part("Feldschwingen", (0, FIELD_ARM.y, FIELD_ARM.z), b, stage=3)
    for s, t in SIDES:
        arm_socket(st, s)
        g = r.part("Feldarm_" + t, mir(FIELD_ARM, s), st)
        field_arm(g, s)
        field_wheel(r.part("Feldrad_" + t, mir(FIELD_WHEEL, s), g), s)
    r.anchor("Sitzpunkt", SEAT + Vector((0, 0.16, 0)), b)   # the game puts the rider's root 0.2 m below
