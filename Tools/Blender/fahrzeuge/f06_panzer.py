"""f06 walking geode: ring hull, bud with gimbal and core, neck with saddle, abdomen (hold) and the storage stages 1 and 2.

The hull is a ring: one skin round the core axis, eight opal plates, between them a groove of light that leads from the bud to every hip.
In the open middle hangs the core in three gimbal rings, on the ring stand the eight petals of the bud.
"""
import math

from mathutils import Vector

from f06_mass import (AHEAD, CORE, EDGE, GIMBAL, GRIP, HIP_R, HIP_Y, HULL_R, HULL_Y, LEGS, OUTLET, PETAL_HINGE, PETALS, RIB_SIZE, RIBS, SAC, SEAT_TOP, SIDES, STORE, TAIL, UP, WREATH, WREATH_R, X, Y, YOKE, Z,
                      Strand, Whorl, bloom, cord, even, globe, grid, jewel, leg_angles, leg_frame, lerp, loft, mir, monotone, petal, pick, plates, shard, socket, spoke, spun)

# Section of the hull ring: (outwards, up) in half sizes, colour, levels, 1 = belongs to the plates on top
HULL = ((-0.62, 0.80, "opal_rose", "012", 1), (-0.26, 1.00, "opal", "0", 1), (0.24, 0.97, "opal", "012", 1), (0.70, 0.72, "opal", "01", 1), (0.96, 0.30, "lilac", "012", 1), (1.00, 0.02, "ink", "01", 1),
        (0.84, -0.04, "glow_pink", "01", 0), (0.80, -0.24, "ink", "012", 0), (0.55, -0.78, "mauve", "0", 0), (0.0, -1.00, "ink", "012", 0), (-0.52, -0.82, "ink", "0", 0),
        (-0.88, -0.36, "glow_pink", "012", 0), (-0.91, -0.16, "ink", "01", 0), (-0.86, 0.46, "ink", "0", 0), (-0.74, 0.62, "opal_rose", "01", 0))
BUD = Whorl((0, 0, 0), Y, X, Z, PETALS, 22.5, PETAL_HINGE,
            [(0.0, 1.08, 2.47, 8.0), (0.08, 1.14, 2.58, 13.0), (0.25, 1.235, 2.88, 19.4), (0.45, 1.245, 3.24, 20.6), (0.65, 1.08, 3.65, 19.6), (0.82, 0.76, 4.05, 17.0), (0.93, 0.52, 4.29, 11.0), (1.0, 0.46, 4.44, 2.4)], 0.040, 0.13)
END = Whorl(OUTLET, -AHEAD, X, Y, 5, 90.0, (0.185, 0.090), [(0.0, 0.185, 0.090, 20.0), (0.2, 0.215, 0.155, 32.0), (0.5, 0.200, 0.28, 32.5), (0.8, 0.110, 0.40, 26.0), (1.0, 0.040, 0.48, 16.0)])


def petal_name(k):
    """The two petals in front are the back rest of the rider and open less: they have names of their own."""
    return {1: "Kragen_R", 2: "Kragen_L"}.get(k) or f"Kelch{k if k == 0 else k - 2}"


def hull(b):
    lod = b.tool.lod
    marks = leg_angles()
    sec = [p for p in HULL if str(lod) in p[3]]
    stops = []
    for a, c in zip(marks, marks[1:] + [marks[0] + 360]):
        if lod == 2:
            q = 1 if c - a < 40 else 3
            stops += [(lerp(a, c, i / q), 0.0, 0) for i in range(q)]
            continue
        stops += [(a - 1.5, -0.034, 1), (a + 1.5, -0.034, 0), (a + 2.1, 0.0, 0)]
        q = max(1, int(round((c - a) / (4.5, 14.0)[lod])))
        stops += [(lerp(a + 2.1, c - 2.1, i / q), 0.030 * math.sin(math.pi * i / q) ** 0.7 if i < q else 0.0, 2 if i == q else 0) for i in range(1, q + 1)]
    rings = []
    for deg, off, _ in stops:
        near = min(abs((deg - m + 180) % 360 - 180) for m in marks)
        wo = 0.37 - 0.09 * math.exp(-(near / 8.0) ** 2)
        wi, h = 0.33, 0.40
        ring = []
        for e, u, _, _, shell in sec:
            o = off if shell else 0.0
            ring.append(spoke(deg, HULL_R + e * ((wo if e > 0 else wi) + (o if e > 0 else 0)), HULL_Y + u * (h + o)))
        rings.append(ring)

    def tone(i, k):
        _, _, color, _, shell = sec[k]
        if not shell or lod == 2:
            return color
        kind, before = stops[i][2], stops[i - 1][2]
        return "glow_pink" if kind == 1 else "ink" if kind == 2 or before == 1 else color
    loft(b, rings, tone, loop=True)
    # the inside of the geode: crystals on the inner wall point at the core
    for row, (y, high, thick, count) in enumerate(((1.98, 0.20, 0.052, (24, 12, 0)), (1.80, 0.15, 0.040, (24, 12, 0)))):
        n = pick(b, count)
        for k in range(n):
            deg = 360.0 * (k + 0.5 * row) / n + 3
            way = -spoke(deg)
            grow = 1 + 0.22 * math.sin(2.4 * k + row)
            shard(b, spoke(deg, HULL_R - 0.30, y), way + UP * (0.10 - 0.25 * row), thick, high * grow, k + row, (6, 5, 0), 0.05)


def hips(b):
    for i in range(LEGS):
        hip, d, _ = leg_frame(i)
        cord(b, [d * 1.34 + UP * 1.94, d * 1.44 + UP * HIP_Y, d * (HIP_R - 0.272) + UP * HIP_Y], [0.25, 0.215, 0.115], "ink", (14, 7, 0), (1, 1, 1), UP)
        socket(b, hip, d * 0.80 + UP * 0.60, 0.85)
    cord(b, [(0, 1.94, -1.34), (0, 1.95, -1.48), (0, TAIL.y, TAIL.z + 0.352)], [0.32, 0.28, 0.170], "ink", (14, 7, 0), (1, 1, 1), UP)
    socket(b, TAIL, -AHEAD, 1.2, (24, 12, 6))


def neck(b):
    s = Strand([((0, 2.00, 1.10), .34, .20, .20), ((0, 2.02, 1.42), .53, .455, .42), ((0, 1.99, 1.85), .57, .575, .50), ((0, 1.90, 2.24), .55, .54, .52), ((0, 1.83, 2.48), .52, .52, .52)], Y)
    s.sheath(b, plates(b, 0.30, 0.95, 3, 0.024, (3, 1, 0), (0.0, 0.14), (1.0,)), {"a": "opal", "b": "lilac", "d": "ink", "g": "glow_pink"}, caps=("ink", "void"), sweep=0.12)
    # saddle: a soft bed, two knee guards grow up beside it
    p = SEAT_TOP
    bed = Strand([(p + Vector((0, -0.19, -0.40)), .16, .10, .10), (p + Vector((0, -0.130, -0.33)), .245, .125, .12), (p + Vector((0, -0.130, 0.0)), .275, .130, .12), (p + Vector((0, -0.130, 0.34)), .255, .130, .14),
                  (p + Vector((0, -0.20, 0.43)), .17, .11, .12)], Y)
    soft = ((0.0, 0.98, "a", "012", 1), (0.45, 1.0, "a", "0", 1), (0.80, 0.90, "a", "012", 1), (1.0, 0.45, "d", "012", 1), (0.90, -0.6, "d", "0", 1), (0.0, -1.0, "d", "012", 1))
    if b.tool.lod == 0:
        stops = [(0.0, 0)]
        for q in range(4):                                  # quilted
            a, c = lerp(0.10, 0.90, q / 4), lerp(0.10, 0.90, (q + 1) / 4)
            stops += [(a + 0.008, -0.010), (lerp(a, c, 0.25), 0.0), (lerp(a, c, 0.75), 0.0), (c - 0.008, -0.010)]
        stops.append((1.0, 0))
    else:
        stops = even(b, (0, 4, 2))
    bed.sheath(b, stops, {"a": "cushion", "d": "void"}, soft)
    for s_, _ in SIDES:
        f = monotone([(0.0, 0.345, -0.42, 0.22), (0.35, 0.445, -0.02, 0.30), (0.70, 0.455, 0.14, 0.22), (1.0, 0.430, 0.27, 0.03)])

        def guard(u, v, s_=s_):
            x, y, w = f(v)
            return Vector((s_ * (x - 0.03 * u * u), p.y + y, p.z + 0.10 + 0.16 * v + u * w))
        petal(b, guard, (grid(8), [-1, 0, 1], [-1, 1]), (grid(10, 0), [0, 0.35, 0.7, 1], [0, 0.6, 1]), 0.045, "opal", "opal_rose", "glow_rose", -s_)


def yoke(r, b):
    g = r.part("Lenker", YOKE, b)
    globe(g, YOKE, 0.085, "ink", (12, 7, 0), Y, (6, 4, 0))
    top = Vector((0, GRIP.y - 0.13, GRIP.z + 0.03))
    s = Strand([(YOKE, .050, .055, .055), ((0, 2.78, 2.455), .070, .050, .050), ((0, 3.12, 2.38), .050, .036, .036), (top, .022, .020, .020)], AHEAD)
    s.sheath(g, even(g, (8, 3, 1)), {"a": "opal", "b": "opal_dim", "d": "ink", "g": "glow_pink"}, EDGE)
    ends = [mir(GRIP, s_) - Vector((s_ * 0.105, 0.035, 0)) for s_, _ in SIDES]
    cord(g, [ends[0], top + Vector((-0.13, 0.035, -0.01)), top, top + Vector((0.13, 0.035, -0.01)), ends[1]], [0.026, 0.031, 0.040, 0.031, 0.026], "ink", (10, 6, 3), (3, 1, 1))
    for s_, t in SIDES:
        grip = mir(GRIP, s_)
        way = Vector((s_, 0.22, 0)).normalized()
        spun(g, grip, way, [(0, -0.125, "opal"), (0.034, -0.110, "opal"), (0.042, -0.082, "glow_rose"), (0.030, -0.070, "glow_rose"), (0.038, 0.0, "glow_rose", "0"), (0.030, 0.075, "opal"), (0.042, 0.088, "opal"), (0, 0.135, "opal")], (10, 6, 4))


# ------------------------------------------------------------------ bud and gimbal
def inside(u, v):
    if abs(u) < 0.07 and v < 0.86:
        return "glow_pink"
    return "ink" if v < 0.12 else bloom(1.05 * v - 0.12) if v < 0.80 else "opal_rose"


def bud(r, b):
    us = ([-1, -0.92, -0.79, -0.64, -0.48, -0.34, -0.22, -0.13, -0.05, 0.05, 0.13, 0.22, 0.34, 0.48, 0.64, 0.79, 0.92, 1], [-1, -0.55, -0.07, 0.07, 0.55, 1], [-1, 0, 1])
    vs = ([0, 0.03, 0.07, 0.11, 0.155, 0.20, 0.245, 0.29, 0.335, 0.38, 0.425, 0.47, 0.515, 0.56, 0.605, 0.65, 0.695, 0.74, 0.785, 0.83, 0.87, 0.91, 0.945, 0.975, 1], [0, 0.10, 0.22, 0.36, 0.50, 0.64, 0.78, 0.90, 1], [0, 0.20, 0.42, 0.64, 0.84, 1])
    for k in range(PETALS):
        g = r.part(petal_name(k), BUD.pivot(k), b)
        BUD.draw(g, k, us, vs, 0.066, lambda u, v: bloom(1.55 * v - 0.06) if v < 0.92 else "opal_rose", inside, "glow_rose", (0.078, 0.17))


def gimbal_ring(g, r, axis, half, tones, n):
    spun(g, CORE, axis, [(r - 0.064, -half * 0.55, "glow_pink"), (r - 0.052, -half, tones[1]), (r - 0.012, -half, tones[0], "0"), (r, -half * 0.45, tones[0]), (r, half * 0.45, tones[0]), (r - 0.012, half, tones[1], "0"),
                         (r - 0.052, half, tones[1]), (r - 0.064, half * 0.55, "glow_pink")], n, loop=True)


def core(r, b):
    parent = b
    for k, (radius, along, tones) in enumerate(zip(GIMBAL, (X, Z, X), (("opal", "opal_dim"), ("lilac", "mauve"), ("opal_rose", "lilac")))):
        g = r.part(f"Kardan{k}", CORE, parent)
        gimbal_ring(g, radius, Y, (0.052, 0.044, 0.036)[k], tones, ((48, 20, 9), (42, 18, 8), (36, 16, 7))[k])
        ball = (0.050, 0.026, 0.024)[k]
        for s in (-1, 1):                                   # field bearings: beads on the axis, clear of the next ring
            globe(g, CORE + Vector(along) * s * radius, ball, "glow_pink", (10, 6, 0), along, (6, 4, 0))
        parent = g
    g = r.part("Klangkern", CORE, b)
    jewel(g, CORE, Y, 0.345, 0.500, 0.500, 1, (8, 6, 5))


# ------------------------------------------------------------------ abdomen: the hold
def rib_surf(j, s):
    k = RIB_SIZE[j]
    f = monotone([(0.0, 0.0, 0.0, 0.10), (0.14, 0.13, -0.02, 0.165), (0.38, 0.40, 0.15, 0.196), (0.60, 0.475, 0.44, 0.196), (0.80, 0.34, 0.74, 0.17), (0.93, 0.17, 0.93, 0.10), (1.0, 0.07, 1.00, 0.02)])
    p = rib_pivot(j, s)

    def at(u, v):
        x, y, w = f(v)
        return Vector((p.x + s * x * k, p.y + y * k, p.z + u * w * (0.35 + 0.65 * k) - 0.15 * k * v * v))
    return at


def rib_pivot(j, s):
    return Vector((s * (0.245, 0.285, 0.300, 0.285)[j], 2.075, RIBS[j]))


def abdomen(r, b):
    g = t = r.part("Hinterleib", TAIL, b)
    globe(g, TAIL, 0.300, "ink", (18, 10, 6), Z)
    s = Strand([((0, 1.95, -2.10), .15, .15, .15), ((0, 1.93, -2.36), .205, .25, .150), ((0, 1.90, -2.80), .265, .33, .165), ((0, 1.92, -3.32), .245, .29, .155), ((0, 1.98, -3.74), .165, .185, .135), ((0, 2.02, -3.97), .110, .110, .110)], -UP)
    s.sheath(g, plates(g, 0.12, 0.90, 5, 0.022, (2, 1, 1), (0.0, 0.08), (1.0,)), {"a": lambda q: bloom(1.2 - 0.6 * q), "b": "lilac", "d": "void", "g": "glow_pink"}, sweep=0.10)
    spun(g, OUTLET, -AHEAD, [(0.075, -0.14, "opal_dim"), (0.170, -0.075, "opal"), (0.232, 0.010, "opal", "01"), (0.236, 0.040, "opal_rose"), (0.212, 0.050, "glow_pink", "0"), (0.160, 0.005, "void"), (0.110, -0.010, "glow_pink", "01"),
                             (0, 0.035, "glow_pink")], (20, 10, 6))
    us = ([-1, -0.80, -0.55, -0.32, -0.12, 0.12, 0.32, 0.55, 0.80, 1], [-1, -0.4, 0.4, 1], [-1, 1])
    vs = (grid(16, 0), [0, 0.16, 0.36, 0.58, 0.80, 1], [0, 0.38, 0.72, 1])

    def outside(u, v):
        return bloom(1.7 * v + 0.05) if v < 0.88 else "opal_rose"

    def within(u, v):
        return "glow_pink" if abs(u) < 0.13 and 0.06 < v < 0.86 else bloom(0.8 * v)
    for s_, side in SIDES:
        for j in range(len(RIBS)):
            p = rib_pivot(j, s_)
            g = r.part(f"Rippe_{side}{j}", p, t)
            petal(g, rib_surf(j, s_), us, vs, 0.056, outside, within, "glow_rose", -s_)
            spun(g, p, Z, [(0.030, -0.135, "glow_pink"), (0.052, -0.110, "ink"), (0.052, 0.110, "glow_pink"), (0.030, 0.135, "glow_pink")], (10, 6, 0))
    for j, z in enumerate(STORE):
        p = Vector((0, 1.96, z))
        g = r.part(f"Vorrat{j}", p, t)
        shard(g, p, (0.05 * (-1) ** j, 1, -0.02 * j), (0.098, 0.104, 0.105, 0.102, 0.097, 0.088)[j], (0.78, 0.88, 0.92, 0.88, 0.80, 0.68)[j], j, (6, 6, 4), 0.24, 0.16, 0.66)
    for k in range(END.count):
        g = r.part(f"Auslass{k}", END.pivot(k), t)
        END.draw(g, k, ([-1, -0.5, 0, 0.5, 1], [-1, 0, 1], [-1, 1]), (grid(8, 0), [0, 0.3, 0.65, 1], [0, 0.45, 1]), 0.030, lambda u, v: "lilac" if v < 0.3 else "opal" if v < 0.75 else "opal_rose", "plum", "glow_rose", (0.030, 0.050), (8, 5, 0))
    return t


def stage_one(r, t):
    """Kristallspeicher: two lanterns in bowls beside the abdomen."""
    g = r.part("Kristallspeicher", TAIL, t, stage=1)
    for s, side in SIDES:
        c = mir(SAC, s)
        st = Strand([((s * 0.20, 1.72, -2.93), .070, .085, .085), ((s * 0.55, 1.40, -2.94), .085, .100, .080), ((s * 1.02, 1.15, -2.95), .080, .085, .065), ((s * 1.30, 1.14, -2.95), .060, .050, .045)], -UP)
        st.sheath(g, plates(g, 0.0, 1.0, 4, 0.016, (2, 1, 0)), {"a": "opal", "b": "lilac", "d": "ink", "g": "glow_pink"})
        spun(g, c, Y, [(0, -0.115, "opal_dim"), (0.15, -0.095, "opal_dim"), (0.29, 0.015, "opal", "01"), (0.385, 0.185, "opal"), (0.405, 0.255, "opal_rose"), (0.375, 0.262, "glow_pink", "0"), (0.358, 0.215, "void"), (0.27, 0.050, "void", "01"),
                       (0, -0.030, "void")], (24, 12, 7))
    for s, side in SIDES:
        c = mir(SAC, s)
        q = r.part(f"Speichersack_{side}", c, g)

        def skin(m):
            return lambda k: "opal" if k % 4 == 0 else "glow_rose" if k % 4 == 2 or m else "quartz"
        spun(q, c, Y, [(0, 0.015, "ink"), (0.115, 0.030, "ink"), (0.235, 0.135, skin(0)), (0.292, 0.300, skin(0)), (0.290, 0.450, skin(0), "01"), (0.235, 0.620, skin(1)), (0.150, 0.760, "opal"), (0.105, 0.800, "glow_pink", "0"), (0.090, 0.840, "opal_rose", "01"),
                       (0.055, 0.960, "opal_rose", "0"), (0, 1.100, "opal_rose")], (24, 12, 8))


def stage_two(r, t):
    """Grossspeicher: a crescent on the end of the abdomen, in it floats the turning wreath of crystals."""
    g = r.part("Grossspeicher", TAIL, t, stage=2)

    def arc(deg, q=0.0):
        """Point of the crescent (a lyre that leans back), or of a circle with radius q about the wreath."""
        a = math.radians(deg)
        if q:
            return WREATH + Vector((math.cos(a) * q, math.sin(a) * q, 0))
        return WREATH + Vector((math.cos(a) * 1.16, math.sin(a) * 1.50, 0.26 * max(0.0, -math.sin(a)) ** 3))
    keys = [(arc(a), w, h, h2) for a, w, h, h2 in ((196, .030, .032, .032), (206, .055, .060, .055), (228, .082, .090, .080), (254, .105, .105, .110), (270, .125, .105, .150), (286, .105, .105, .110), (312, .082, .090, .080), (334, .055, .060, .055), (344, .030, .032, .032))]
    s = Strand(keys, lambda q: arc(lerp(196, 344, q)) - WREATH)
    s.sheath(g, even(g, (30, 12, 6)), {"a": "opal", "b": "lilac", "d": "ink", "g": "glow_pink"})
    for a in (194, 346):
        jewel(g, arc(a), arc(a) - arc(a + (8 if a < 270 else -8)), 0.062, 0.15, 0.10, 2, (6, 5, 0))
    w = r.part("Speicherkranz", WREATH, g)
    R = WREATH_R
    spun(w, WREATH, Z, [(R - 0.095, -0.035, "glow_pink"), (R - 0.070, -0.100, "opal_dim"), (R + 0.025, -0.090, "opal", "01"), (R + 0.060, -0.030, "opal"), (R + 0.060, 0.030, "opal", "01"), (R + 0.025, 0.090, "opal_dim", "01"), (R - 0.070, 0.100, "opal_dim"),
                        (R - 0.095, 0.035, "glow_pink", "01")], (48, 22, 10), loop=True)
    count = pick(w, (14, 14, 7))
    for k in range(count):
        a = 360.0 * k / count
        out = arc(a, 1.0) - WREATH
        big = k % 2 == 0 or count == 7
        shard(w, arc(a, R + 0.045), out, 0.088 if big else 0.060, 0.235 if big else 0.145, k, (6, 5, 3), 0.045)


def build(r, b):
    hull(b)
    hips(b)
    neck(b)
    core(r, b)
    bud(r, b)
    yoke(r, b)
    t = abdomen(r, b)
    stage_one(r, t)
    stage_two(r, t)
