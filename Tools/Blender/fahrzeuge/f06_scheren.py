"""f06 walking geode: everything that works on the rock: mouth, sound waves, pulse rings, the two sickles with their tuning forks,
hovering eyes, ground feelers, and the field arms of stage 3.

How it dissolves ground: the mouth bud opens, three sound waves grow out of the lens until they span between the sickles, the
tuning forks on the sickles ring. How the pulse works: the mouth opens wide and three rings telescope forward into a horn.
"""
import math

from mathutils import Vector

from f06_mass import (AHEAD, ARM_ROOT, ARM_WHEEL, ELBOW, FIELD, MOUTH_HINGE, MOUTH_PETALS, SHOULDER, SICKLE_TIP, SIDES, UP, WAVE, WAVE_REST, X, Y, Z,
                      Strand, Whorl, add_faces, bloom, monotone, cord, fork, globe, grid, hub, jewel, lerp, mir, petal, pick, plates, socket, spun)

MOUTH = Whorl(FIELD, Z, X, Y, MOUTH_PETALS, 90.0, MOUTH_HINGE,
              [(0.0, 0.45, 0.085, 17.0), (0.12, 0.485, 0.14, 25.5), (0.32, 0.49, 0.27, 28.4), (0.55, 0.415, 0.43, 27.8), (0.78, 0.25, 0.60, 25.0), (0.92, 0.115, 0.72, 18.0), (1.0, 0.078, 0.79, 20.0)], 0.022, 0.10)
CALYX = Whorl(FIELD, Z, X, Y, MOUTH_PETALS, 120.0, (0.55, -0.06),
              [(0.0, 0.565, -0.075, 25.0), (0.3, 0.70, -0.055, 24.0), (0.7, 0.90, -0.10, 13.0), (1.0, 1.03, -0.19, 1.0)], 0.0, 0.05)
RINGS = ((0.352, 0.175), (0.258, 0.315), (0.168, 0.450))  # outer radius and height above FIELD of the three pulse rings
WAVES = ((1.72, 55.0, 0.58), (2.45, 50.0, 1.20), (3.05, 58.0, 1.50))      # radius, half angle, drop of the sound waves at full size
FORKS = ((0.36, 0.60), (0.53, 0.54), (0.70, 0.44))        # place on the sickle, height of the tuning forks


def mouth(r, b):
    c = FIELD
    spun(b, c, Z, [(0.470, -0.200, "void"), (0.565, -0.225, "opal_dim"), (0.625, -0.140, "opal", "01"), (0.640, -0.030, "opal"), (0.610, 0.035, "opal_rose", "01"), (0.560, 0.045, "glow_pink"), (0.530, 0.030, "ink", "01"), (0.500, 0.010, "void")], (40, 18, 10), loop=True)
    for k in range(MOUTH_PETALS):                          # sepals: the calyx the mouth bud sits in
        petal(b, CALYX.surf(k), (grid(8), [-1, 0, 1], [-1, 1]), (grid(11, 0), [0, 0.35, 0.7, 1], [0, 1]), 0.050, lambda u, v: bloom(1.0 - 0.9 * v), "plum", "glow_rose", -1 if CALYX.e1.cross(CALYX.e2).dot(CALYX.a) < 0 else 1)
    g = r.part("Klangauge", c + AHEAD * -0.08, b)
    spun(g, c, Z, [(0.30, -0.105, "ink"), (0.345, -0.080, "ink"), (0.350, -0.020, "opal_dim"), (0.318, 0.012, "glow_deep"), (0.27, 0.030, "glow_pink", "01"), (0.16, 0.080, "glow_rose", "0"), (0, 0.105, "glow_rose")], (28, 14, 8))
    us = ([-1, -0.82, -0.52, -0.26, -0.09, 0.09, 0.26, 0.52, 0.82, 1], [-1, -0.45, 0.45, 1], [-1, 1])
    vs = ([0, 0.06, 0.14, 0.24, 0.35, 0.46, 0.58, 0.70, 0.80, 0.89, 0.95, 1], [0, 0.14, 0.35, 0.58, 0.80, 1], [0, 0.35, 0.70, 1])
    for k in range(MOUTH_PETALS):
        g = r.part(f"Blende{k}", MOUTH.pivot(k), b)
        MOUTH.draw(g, k, us, vs, 0.040, lambda u, v: bloom(1.7 * v) if v < 0.88 else "opal_rose",
                   lambda u, v: "glow_pink" if abs(u) < 0.13 and v < 0.85 else bloom(0.75 * v), "glow_rose", (0.042, 0.095))
    for k, (q, h) in enumerate(RINGS):
        p = c + AHEAD * h
        g = r.part(f"Pulsring{k}", p, b)
        d = 0.044 - 0.006 * k
        spun(g, p, Z, [(q - d, -0.010, "glow_pink"), (q - d * 0.7, -0.022, "opal_dim"), (q, -0.014, "opal"), (q, 0.014, "opal_dim"), (q - d * 0.7, 0.022, "glow_pink"), (q - d, 0.010, "glow_pink")], ((36, 18, 6), (30, 16, 6), (24, 14, 5))[k], loop=True)
    for k, wave in enumerate(WAVES):
        g = r.part(f"Klangbogen{k}", WAVE, b)
        sound(g, *wave, k)


def wave_at(radius, half, drop, q, out=0.0):
    """Point of a sound wave in full size relative to WAVE; q from -1 to 1."""
    a = math.radians(half * q)
    return Vector((math.sin(a) * (radius + out), -drop * (0.80 + 0.20 * math.cos(math.pi / 2 * q)), math.cos(a) * (radius + out)))


def sound(g, radius, half, drop, k):
    """A crescent of light, thick in the middle, with beads on it: drawn at 1/22, the game lets it grow out of the lens."""
    n = pick(g, (28, 14, 6))
    verts, faces, colors = [], [], []
    for i in range(n + 1):
        q = 2 * i / n - 1
        w = lerp(0.25, 1.0, math.cos(math.pi / 2 * q) ** 0.6 if abs(q) < 1 else 0)
        c = wave_at(radius, half, drop, q)
        o = Vector((c.x, 0, c.z)).normalized()
        for a, u in ((0.060, 0), (0, 0.105), (-0.060, 0), (0, -0.105)):
            verts.append(WAVE + (c + (o * a + UP * u) * w) * WAVE_REST)
    for i in range(n):
        for j in range(4):
            faces.append((i * 4 + j, i * 4 + (j + 1) % 4, (i + 1) * 4 + (j + 1) % 4, (i + 1) * 4 + j))
            colors.append("glow_rose" if j in (0, 3) else "glow_pink")
    faces += [(3, 2, 1, 0), tuple(n * 4 + j for j in range(4))]
    add_faces(g, verts, faces, colors + ["glow_pink", "glow_pink"])
    beads = 5 + 2 * k
    for i in range(pick(g, (beads, beads, 0))):
        q = (i - (beads - 1) / 2) / (beads - 1) * 1.72
        jewel(g, WAVE + wave_at(radius, half, drop, q) * WAVE_REST, Y, (0.125, 0.118, 0)[g.tool.lod] * WAVE_REST, 0.185 * WAVE_REST, 0.185 * WAVE_REST, i, (6, 4, 0))


def outwards(s):
    """The convex side of a sickle looks away from the middle of the work place."""
    keys = ((0.0, Vector((0.80, 0.05, -0.55))), (0.40, Vector((1, 0.05, -0.25))), (0.62, Vector((1, 0.10, 0.35))), (0.85, Vector((0.45, 0.10, 1))), (1.0, Vector((0.30, 0.10, 1))))

    def f(t):
        i = next((k for k in range(len(keys) - 1) if t <= keys[k + 1][0]), len(keys) - 2)
        (a, u), (c, v) = keys[i], keys[i + 1]
        q = (t - a) / (c - a)
        return mir(u.normalized().lerp(v.normalized(), q * q * (3 - 2 * q)), s)
    return f


def sickle(s):
    return Strand([(mir(p, s), w, a, i) for p, w, a, i in (
        ((1.480, 1.80, 2.690), .060, .070, .070), ((1.59, 1.80, 2.815), .074, .100, .090), ((1.74, 1.79, 2.965), .125, .185, .120), ((2.00, 1.72, 3.28), .175, .260, .150), ((2.13, 1.57, 3.66), .165, .245, .140),
        ((2.02, 1.37, 4.02), .125, .180, .115), ((1.77, 1.21, 4.28), .078, .105, .080), (tuple(SICKLE_TIP), .030, .034, .034))], outwards(s))


def arms(r, b):
    for s, side in SIDES:
        a, e = mir(SHOULDER, s), mir(ELBOW, s)
        way = (e - a).normalized()
        cord(b, [mir((0.30, 1.76, 1.66), s), mir((0.50, 1.70, 1.73), s), a + mir((-0.268, 0.03, -0.045), s)], [0.23, 0.20, 0.125], "ink", (14, 7, 0), (1, 1, 1), UP)
        socket(b, a, way, 0.85)
        g = h = r.part("Schwinge_" + side, a, b)
        globe(g, a, 0.2125, "ink", (16, 9, 6), way, (8, 5, 3))
        st = Strand([(a.lerp(e, 0.10), .075, .075, .075), (a.lerp(e, 0.26) + UP * 0.01, .090, .100, .090), (a.lerp(e, 0.44) + UP * 0.03, .135, .185, .130), (a.lerp(e, 0.62) + UP * 0.02, .120, .155, .115), (a.lerp(e, 0.755), .080, .090, .080)], UP)
        st.sheath(g, plates(g, 0.22, 0.92, 2, 0.024, (3, 1, 1), (0.0, 0.14), (1.0,)), {"a": lambda t: bloom(0.35 + t), "b": "lilac", "d": "ink", "g": "glow_pink"}, sweep=0.07)
        fork(g, e, UP, way, 0.8)
        g = r.part("Sichel_" + side, e, h)
        hub(g, e, UP, 0.8)
        blade = sickle(s)
        blade.sheath(g, plates(g, 0.16, 0.90, 6, 0.022, (3, 1, 0), (0.0, 0.10), (0.955, 1.0)), {"a": lambda t: bloom(1.5 - 1.3 * t), "b": lambda t: bloom(1.0 - 0.9 * t), "d": "ink", "g": "glow_pink"}, sweep=0.12)
        tip, before = blade.at(1.0), blade.at(0.94)
        jewel(g, tip, tip - before, 0.078, 0.20, 0.10, 1, (6, 5, 4))
        for k, (t, height) in enumerate(FORKS):
            side_, up_, along = blade.frame(t)
            v = side_ if side_.y > 0 else -side_
            w, hu, _ = blade.size(t)
            root = blade.at(t) + v * (w * 0.66) + up_ * (hu * 0.46) + fork_way(s, k) * (0.022, 0.032, 0.022)[k]
            f = r.part(f"Gabel_{side}{k}", root, g)
            tuning(f, root, fork_way(s, k), along, height)


def fork_way(s, k):
    return mir(Vector((0.14, 1.0, (-0.30, -0.10, 0.10)[k])).normalized(), s)


def tuning(g, root, way, along, height):
    """Tuning fork: a ball for a foot, two prongs with tips of light."""
    lod = g.tool.lod
    a = (along - way * along.dot(way)).normalized()
    globe(g, root, 0.058, "glow_pink", (10, 6, 0), way, (6, 4, 0))
    gap, r = 0.095 * height / 0.6, 0.027
    cord(g, [root - way * 0.02, root + way * (height * 0.30)], [r * 1.05, r * 1.15], "ink", (8, 5, 3), (1, 1, 1), a)
    if lod == 2:
        cord(g, [root + way * height * 0.24, root + way * height], [gap * 0.55, gap * 0.5], lambda t: "opal", (0, 0, 4), (1, 1, 1), a)
        return
    base = root + way * (height * 0.27)
    pts = [base - a * gap + way * (height * 0.73), base - a * gap + way * (height * 0.42), base - a * gap + way * (height * 0.12), base - a * (gap * 0.55), base,
           base + a * (gap * 0.55), base + a * gap + way * (height * 0.12), base + a * gap + way * (height * 0.42), base + a * gap + way * (height * 0.73)]
    s = Strand([(p, r * 0.95, r * q, r * q) for p, q in zip(pts, (0.75, 1.0, 1.25, 1.35, 1.4, 1.35, 1.25, 1.0, 0.75))], a.cross(way))
    stops = [0, 0.055, 0.075, 0.2, 0.33, 0.40, 0.45, 0.5, 0.55, 0.60, 0.67, 0.8, 0.925, 0.945, 1] if lod == 0 else [0, 0.07, 0.33, 0.44, 0.56, 0.67, 0.93, 1]
    s.sheath(g, [(t, 0) for t in stops], {"a": lambda t: "glow_pink" if t < 0.07 or t > 0.93 else "opal_rose" if t < 0.2 or t > 0.8 else "opal", "d": "lilac"}, tuple((u, v, "a", lv, 0) for u, v, lv in
             ((0, 1, "01"), (0.71, 0.71, "0"), (1, 0, "01"), (0.71, -0.71, "0"), (0, -1, "01"))), ("glow_pink", "glow_pink"))


def senses(r, b):
    for s, side in SIDES:
        c = mir((0.62, 2.93, 2.44), s)
        g = r.part("Lotse_" + side, c, b)
        spun(g, c, Z, [(0, -0.26, "opal_rose"), (0.045, -0.175, "opal"), (0.105, -0.070, "opal"), (0.132, 0.020, "opal", "01"), (0.122, 0.062, "opal_rose"), (0.100, 0.074, "void"), (0.090, 0.050, "void", "0"), (0.072, 0.076, "glow_pink"), (0.040, 0.112, "glow_rose", "01"),
                       (0, 0.125, "glow_rose")], (20, 10, 5))
        # a lid that grows out of the back like an eyebrow
        foot = 0.084 if g.tool.lod == 2 else 0.115
        petal(g, lambda u, v, c=c, s=s, foot=foot: c + Vector((s * (0.02 + 0.10 * v) + u * 0.075 * (1 - v * 0.8), foot + 0.055 * math.sin(math.pi * (0.25 + 0.6 * v)) - 0.02 * u * u, 0.06 - 0.36 * v)),
              ([-1, -0.4, 0.4, 1], [-1, 1], [-1, 1]), (grid(6, 0), [0, 0.5, 1], [0, 1]), 0.022, "lilac", "mauve", "glow_rose", -1)
        for k, (root, pts) in enumerate((((0.17, 1.37, 2.20), ((0.20, 1.00, 2.31), (0.28, 0.72, 2.72), (0.42, 0.52, 3.20), (0.52, 0.47, 3.62))),
                                         ((0.44, 1.60, 2.10), ((0.76, 1.40, 2.22), (1.12, 1.08, 2.46), (1.40, 0.82, 2.80), (1.52, 0.70, 3.12))))):
            p = mir(root, s)
            g = r.part(f"Taster_{side}{k}", p, b)
            globe(g, p, 0.074, "opal_dim", (12, 7, 0), Y, (6, 4, 0))
            line = [p] + [mir(q, s) for q in pts]
            cord(g, line, [0.040, 0.034, 0.026, 0.019, 0.013], lambda t: "ink" if t < 0.35 else "mauve" if t < 0.7 else "lilac", (7, 4, 3), (4, 2, 1))
            for q, rr in ((1, 0.046), (2, 0.038), (3, 0.031)):
                d = (line[q + 1] - line[q - 1]).normalized()
                spun(g, line[q], d, [(0.010, -rr * 1.5, "opal"), (rr, -rr * 0.3, "glow_pink"), (rr, rr * 0.3, "opal"), (0.010, rr * 1.5, "opal")], (8, 5, 0))
            jewel(g, line[-1], line[-1] - line[-2], 0.050, 0.10, 0.07, k, (6, 5, 4))


def field_arms(r, b):
    """Feldschwingen (stage 3): two arms from the neck carry field flowers high beside the mouth: the field gets wider."""
    y = r.part("Feldschwingen", (0, 2.0, 2.0), b, stage=3)
    for s, side in SIDES:
        a, w = mir(ARM_ROOT, s), mir(ARM_WHEEL, s)
        way = mir(Vector((0.55, 0.75, 0.30)).normalized(), s)
        cord(y, [mir((0.36, 2.10, 2.02), s), mir((0.50, 2.17, 2.05), s), a - way * 0.205], [0.15, 0.135, 0.085], "ink", (12, 6, 0), (1, 1, 1), AHEAD)
        socket(y, a, way, 0.62, (18, 9, 5))
        g = h = r.part("Feldarm_" + side, a, y)
        globe(g, a, 0.155, "ink", (14, 8, 5), way)
        back = w - AHEAD * 0.16
        st = Strand([(a + way * 0.09, .055, .055, .055), (a + way * 0.24, .060, .070, .065), (a.lerp(back, 0.48) + mir((0.05, 0.05, -0.05), s), .088, .115, .090), (a.lerp(back, 0.78) + mir((0.03, 0.03, -0.05), s), .072, .085, .070), (back - AHEAD * 0.02, .050, .052, .050)], mir((0.3, 0.4, -1), s))
        st.sheath(g, plates(g, 0.20, 0.94, 3, 0.016, (2, 1, 0), (0.0, 0.12), (1.0,)), {"a": "opal", "b": "lilac", "d": "ink", "g": "glow_pink"})
        spun(g, w, Z, [(0, -0.260, "opal_dim"), (0.085, -0.235, "opal"), (0.120, -0.150, "opal", "01"), (0.112, -0.095, "opal_rose"), (0.085, -0.085, "glow_pink"), (0.050, -0.090, "glow_pink", "01"), (0, -0.090, "glow_pink")], (16, 8, 5))
        g = r.part("Feldrad_" + side, w, h)
        spun(g, w, Z, [(0, -0.068, "ink"), (0.100, -0.060, "ink"), (0.135, 0.0, "opal_dim", "01"), (0.115, 0.055, "glow_pink"), (0.070, 0.095, "glow_rose", "01"), (0, 0.125, "glow_rose")], (18, 9, 6))
        spun(g, w, Z, [(0.330, -0.018, "glow_pink"), (0.350, -0.040, "opal_dim"), (0.405, -0.030, "opal"), (0.415, 0.005, "opal", "0"), (0.372, 0.040, "opal_rose"), (0.330, 0.018, "glow_pink", "0")], (36, 16, 8), loop=True)
        for k in range(6):                                  # petals of the field flower: hub to ring and beyond
            q = math.radians(60 * k + 90)
            f = monotone([(0.0, 0.075, 0.030, 0.0), (0.35, 0.24, 0.105, 0.012), (0.65, 0.40, 0.120, 0.040), (0.88, 0.52, 0.055, 0.095), (1.0, 0.580, 0.006, 0.130)])

            def vane(u, v, q=q, w=w, s=s, f=f):
                rr, half, lift = f(v)
                a_ = q + s * 0.40 * v
                e, t = Vector((math.cos(a_), math.sin(a_), 0)), Vector((-math.sin(a_), math.cos(a_), 0))
                return w + e * rr + t * (u * half) + AHEAD * (0.006 + lift + s * u * half * 0.45)
            petal(g, vane, ([-1, -0.5, -0.14, 0.14, 0.5, 1], [-1, 0, 1], [-1, 1]), (grid(8, 0), [0, 0.35, 0.7, 1], [0, 0.6, 1]), 0.028, lambda u, v: "glow_pink" if abs(u) < 0.14 and v < 0.7 else bloom(0.3 + 0.9 * v), "plum", "glow_rose", 1)


def build(r, b):
    mouth(r, b)
    arms(r, b)
    senses(r, b)
    field_arms(r, b)
