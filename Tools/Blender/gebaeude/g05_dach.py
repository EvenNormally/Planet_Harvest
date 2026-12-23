"""g05 Drohnenhangar · roof: slab round the launch well, telescoping leaves with their housings, corner heads with beacon,
radar, wind vane and aerial, charging arms, guide lights, rotor crest over the door."""
import math

from mathutils import Matrix, Vector

import g05_formen as F
from g05_formen import Form, X, Y, Z, at, bone_frame, cut_rect, moving, plan, wall

RT, DT = 2.40, 2.52            # roof slab
OP = 1.65                      # half width of the launch well
LEAF = 0.85                    # travel of one leaf stage
LOW = (DT + 0.011, DT + 0.066)    # inner leaves (stage two), below
HIGH = (DT + 0.078, DT + 0.133)   # outer leaves (stage one), above
LZ = 1.69                      # half length of the leaves
HOUSE = 1.80                   # inner face of the housings' end caps
HEAD, HEAD_TOP = 2.16, 2.80    # corner heads: centre (x = z) and top
ARM_Y = DT + 0.30


def slab(r, hall):
    p = r.part("Dach", parent=hall)
    q = plan(p)
    q.annulus(cut_rect(-2.46, 2.46, -2.46, 2.46, 0.5), cut_rect(-OP, OP, -OP, OP, 0.04), RT, DT, "steel_dark", lv=2)
    q.annulus(cut_rect(-2.52, 2.52, -2.52, 2.52, 0.52), cut_rect(-2.28, 2.28, -2.28, 2.28, 0.46), RT - 0.07, DT - 0.05, "safety", 0.012, lv=2)
    # tread plates on the strips in front of and behind the well
    for s in (-1, 1):
        for k in range(4):
            u = -1.62 + k * 0.82
            q.span((u, u + 0.78), sorted((s * 1.88, s * 2.34)), (DT - 0.01, DT + 0.007), "graphite", lv=1)
            for i in range(5):
                q.box((u + 0.11 + i * 0.14, s * 2.11, DT + 0.008), (0.03, 0.34, 0.012 + 0.003 * (i % 2)), "steel_dark", (0, 0, 32 * (1 if i % 2 else -1)))
        F.at(p, (0, 0, 0)).stripes((-1.6, 1.6), (DT - 0.1, DT - 0.03), (OP - 0.03, OP - 0.012), 14) if s > 0 else None
    return p


def leaf(r, hall, side, stage):
    """side -1 left, 1 right; stage 0 = outer leaf (on the hall), 1 = inner leaf (rides on the outer one)."""
    tag = "L" if side < 0 else "R"
    x0, x1 = (0.84, 1.72) if stage == 0 else (0.007, 0.90)
    y0, y1 = HIGH if stage == 0 else LOW
    pivot = (side * (1.28 if stage == 0 else 0.44), 2.6 if stage == 0 else 2.532, 0)
    p = moving(r, f"Luke{tag}{stage}", pivot, hall if stage == 0 else f"Luke{tag}0", "Slide", X, side * LEAF, "gate",
               "roof leaf slides into its housing when a drone starts or lands" if stage == 0 else "inner roof leaf telescopes under the outer one", 3)
    f = plan(p)
    u = tuple(sorted((side * x0, side * x1)))
    f.frame(u, (-LZ, LZ), (y0, y1), 0.075, "graphite", lv=1)
    f.span((u[0] + 0.05, u[1] - 0.05), (-LZ + 0.05, LZ - 0.05), (y0 + 0.006, y1 - 0.013), "hull" if stage == 0 else "steel", lv=1)
    if r.lod == 2:
        f.span(u, (-LZ, LZ), (y0, y1), "hull" if stage == 0 else "steel", lv=2)
    for z in (-1.02, -0.34, 0.34, 1.02):
        f.span((u[0] + 0.06, u[1] - 0.06), (z - 0.028, z + 0.028), (y0 + 0.02, y1 - 0.004), "graphite", lv=1)
    top = y1 - 0.013
    if stage == 1:
        # half of the landing target and the warning lip at the seam
        a0, a1 = (-90, 90) if side > 0 else (90, 270)
        e = 15
        f.arc(0.44, 0.56, a0 + e, a1 - e, top - 0.006, y1 - 0.002, "safety", 10, lv=1)
        f.arc(0.17, 0.25, a0 + 33, a1 - 33, top - 0.006, y1 - 0.002, "hull", 15)
        for k in range(9):
            z = -1.44 + k * 0.36
            f.box((side * 0.045, z, y1 - 0.001), (0.05, 0.15, 0.008), "hazard")
    else:
        for z in (-1.36, -0.68, 0, 0.68, 1.36):
            f.sub(Matrix.Translation((side * 1.28, z, 0))).plate(
                [(side * c, d) for c, d in ((-0.26, 0), (-0.08, 0.17), (0.08, 0.17), (-0.1, 0), (0.08, -0.17), (-0.08, -0.17))], top - 0.006, y1 + 0.002, "safety", lv=1)
        for z in (-1.5, 1.5):
            f.box((side * 1.60, z, y1 + 0.008), (0.06, 0.2, 0.03), "iron")
        # edge rail: stiffens the leaf and carries the wiper over the inner one
        f.span(sorted((side * 0.842, side * 0.885)), (-LZ + 0.02, LZ - 0.02), (y1 - 0.02, y1 + 0.028), "safety", lv=1)
    return p


def housing(b, s):
    """Armoured box over the retracted leaves of one side, open towards the well."""
    f = b.sub(bone_frame((0, 0, 0), (s, 0, 0), Y, Vector((s, 0, 0)).cross(Vector(Y))))
    shell = [(1.69, 2.725), (2.625, 2.725), (2.625, 2.47), (2.69, 2.47), (2.69, 2.72), (2.52, 2.885), (1.80, 2.885), (1.69, 2.80)]
    f.plate(shell, -HOUSE - 0.02, HOUSE + 0.02, "steel_dark", 0.012, lv=2)
    f.span((2.36, 2.65), (2.415, DT - 0.007), (-HOUSE - 0.01, HOUSE + 0.01), "graphite", lv=1)
    cap = [(1.675, 2.50), (2.71, 2.50), (2.71, 2.735), (2.53, 2.905), (1.79, 2.905), (1.675, 2.815)]
    for z in (-1, 1):
        f.plate(cap, *sorted((z * HOUSE, z * (HOUSE + 0.055))), "graphite", lv=2)
        # running rail of the leaves
        f.span((-0.012 if s > 0 else 0.012, 2.61), (DT - 0.01, DT + 0.20), sorted((z * 1.712, z * 1.748)), "graphite", lv=1)
        f.span((0.02, 1.68), (DT + 0.185, DT + 0.212), sorted((z * 1.70, z * 1.76)), "safety", lv=1)
        for k in range(4):
            f.screw((1.95 + 0.2 * k, 2.80, z * (HOUSE + 0.055)), (0, 0, z), 0.018)
    # ribs over the shell, louvres between them
    rib = [(1.683, 2.74), (1.683, 2.81), (1.795, 2.905), (2.528, 2.905), (2.71, 2.73), (2.71, 2.455), (2.66, 2.455), (2.66, 2.70), (2.51, 2.86), (1.81, 2.86), (1.72, 2.78), (1.72, 2.74)]
    for z in (-1.24, 0, 1.24):
        f.plate(rib, z - 0.05, z + 0.05, "graphite", lv=1)
    for z in (-0.62, 0.62):
        for k in range(5):
            f.box((2.11 + 0.075 * k, 2.89, z + 0.33), (0.03, 0.026, 0.3), "graphite_dark")
            f.box((2.11 + 0.075 * k, 2.89, z - 0.33), (0.03, 0.026, 0.3), "graphite_dark")
        f.span((1.86, 2.44), (2.875, 2.891), (z - 0.075, z + 0.075), "graphite_dark", lv=0)       # track of the guide lights
    slope = f.sub(bone_frame((2.69, 2.72, 0), (0, 0, 1), Vector((-0.17, 0.165, 0)).normalized(), Vector((0.165, 0.17, 0)).normalized()))
    for z in (-1.52, -0.62, 0.62, 1.52):
        half = 0.42 if abs(z) < 1 else 0.17
        slope.span((z - half, z + half), (0.05, 0.19), (-0.02, 0.009), "safety" if abs(z) > 1 else "hull", lv=1)


def guide_lights(r, roof):
    """Four rings of light bars from the outer rim to the well; they bob one after the other, so the light runs to the pad."""
    for k in range(4):
        x = 2.36 - 0.14 * k
        p = moving(r, f"Leitlicht{k}", (0, 2.9, 0), roof, "Bob", Y, 0.02, "gate", "guide lights run towards the pad while a drone starts or lands", 3,
                   rate=1.2, delay=-0.22)
        f = Form(p)
        for sx in (-1, 1):
            for z in (-0.62, 0.62):
                f.box((sx * x, 2.927, z), (0.07, 0.02, 0.11), "glow_cyan", lv=1)
                f.box((sx * x, 2.89, z), (0.03, 0.07, 0.03), "iron", lv=1)          # stem in the track


def head(b, sx, sz):
    """Corner head: overhanging armoured box on the pylon, carries one device."""
    f = plan(b.p).sub(Matrix.Translation((sx * HEAD, sz * HEAD, 0)))
    f.plate(F.square(0.27, 0.09), 2.27, HEAD_TOP - (0.03 if b.lod < 2 else 0), "steel_dark", 0.015, lv=2)
    f.plate(F.square(0.295, 0.1), HEAD_TOP - 0.10, HEAD_TOP, "graphite", 0.012, lv=1)
    f.plate(F.square(0.29, 0.1), 2.545, 2.605, "safety", lv=1)
    for c, d in ((sx, 0), (0, sz)):
        q = b.sub(bone_frame((sx * HEAD, 0, sz * HEAD), Vector(Y).cross(Vector((c, 0, d))), Y, (c, 0, d)))
        q.glow((-0.10, 0.10), (2.635, 2.665), (0.262, 0.284))


def crest(b):
    """Gable over the service door with the rotor of a drone: the sign that tells the building from afar."""
    f = b.sub(Matrix.Identity(4))
    f.plate([(-0.84, 2.38), (0.84, 2.38), (0.84, 2.60), (0.46, 3.06), (-0.46, 3.06), (-0.84, 2.60)], 2.33, 2.45, "steel_dark", 0.015, lv=2)
    f.plate([(-0.70, 2.50), (0.70, 2.50), (0.70, 2.585), (0.415, 2.995), (-0.415, 2.995), (-0.70, 2.585)], 2.40, 2.472, "graphite", 0.012, lv=1)
    F.rotor_emblem(f, (0, 2.75, 2.472), 0.215)
    for s in (-1, 1):
        f.beam((s * 0.42, 2.90, 2.478), (s * 0.55, 2.70, 2.478), 0.035, 0.03, "glow_cyan", Z, 1)
        f.beam((s * 0.60, 2.50, 2.35), (s * 0.60, 2.86, 2.35), 0.07, 0.10, "graphite", Z, 1)
        f.beam((s * 0.60, 2.51, 2.02), (s * 0.60, 2.80, 2.34), 0.05, 0.05, "graphite", Y, 0)


def charging_arm(r, roof, i):
    """Charging arm in front of (0) or behind (1) the well. Parked along the strip; it swings its plug over the pad edge."""
    s = 1 if i == 0 else -1
    bx, bz, d = -s * 1.15, s * 2.12, s
    b = at(roof, (bx, 0, bz))
    b.drum((0, DT + 0.004, 0), Y, [(0.155, 0), (0.155, 0.035), (0.12, 0.06), (0.105, 0.172), (0, 0.172)], "graphite", 18, lv=1)
    b.screws((0, DT + 0.039, 0), Y, 0.137, 6, 0.012)
    b.ring((0, DT + 0.10, 0), Y, 0.10, 0.122, 0, 0.03, "safety", 18)
    # charger cabinet beside the base with its own cable
    c = b.shift(-d * 0.36, 0, 0)
    c.box((0, DT + 0.154, 0), (0.24, 0.32, 0.26), "steel_dark", bevel=0.012, lv=1)
    c.box((0, DT + 0.317, 0), (0.27, 0.03, 0.29), "graphite")
    g = c.sub(bone_frame((0, 0, 0), (-s, 0, 0), Y, (0, 0, -s)))
    g.glow((-0.07, 0.07), (DT + 0.20, DT + 0.225), (0.118, 0.143))
    g.vent((-0.085, 0.085), (DT + 0.05, DT + 0.17), (0.12, 0.14), 3)
    b.line([(-d * 0.26, DT + 0.22, 0.05 * s), (-d * 0.17, DT + 0.22, 0.05 * s), (-d * 0.15, DT + 0.07, 0.03 * s), (-d * 0.08, DT + 0.06, 0)], 0.02, "hose", 0.04)
    arm = moving(r, f"Tankarm{i}", (bx, DT + 0.18, bz), roof, "Turn", Y, 45, "working", "charging arm swings its plug from the parking place over the edge of the raised pad", 2)
    q = Form(arm, Matrix.Translation((bx, 0, bz)) @ Matrix.Rotation(0 if d > 0 else math.pi, 4, 'Y'))
    q.lathe((0, 0, 0), Y, [(0, DT + 0.186), (0.115, DT + 0.186), (0.115, DT + 0.225), (0.085, DT + 0.24), (0.085, DT + 0.385), (0.06, DT + 0.405), (0, DT + 0.405)], "safety", 16, lv=1)
    y = ARM_Y
    # beam: C-section with a slot, the nozzle runs in it
    g = q.sub(bone_frame((0, y, 0), (0, 0, -1), Y, X))
    g.plate([(-0.06, -0.065), (0.06, -0.065), (0.06, -0.035), (-0.035, -0.035), (-0.035, 0.05), (0.06, 0.05), (0.06, 0.075), (-0.06, 0.075)], 0.04, 0.86, "steel", lv=1)
    g.frame((-0.075, 0.075), (-0.08, 0.09), (0.80, 0.90), 0.022, "safety", lv=1)
    q.box((0.40, y + 0.085, 0), (0.46, 0.022, 0.03), "glow_cyan", lv=0)
    q.line([(0.02, y + 0.09, 0.02), (0.14, y + 0.15, 0.03), (0.40, y + 0.115, 0.045), (0.70, y + 0.10, 0.045), (0.80, y + 0.105, 0.03)], 0.015, "hose", 0.08)
    for k in range(2):
        q.box((0.32 + 0.28 * k, y + 0.103, 0.045), (0.03, 0.09, 0.05), "graphite")
    noz = moving(r, f"Tankduese{i}", (bx + d * 1.0, ARM_Y, bz), arm, "Slide", X, d * 0.34, "working", "plug pushes out of the arm towards the docked drone", 2)
    q = Form(noz, Matrix.Translation((bx, 0, bz)) @ Matrix.Rotation(0 if d > 0 else math.pi, 4, 'Y'))
    q.tube((0.44, y + 0.006, 0), (0.96, y + 0.006, 0), 0.024, "chrome", 10, lv=1)
    q.tube((0.935, y + 0.006, 0), (0.985, y + 0.006, 0), 0.05, "graphite", 12, lv=1)
    q.lathe((0.985, y + 0.006, 0), X, [(0.042, -0.01), (0.042, 0.03), (0.026, 0.045), (0, 0.045)], "safety", 12, lv=1)
    for a in (90, 210, 330):
        c, e = math.cos(math.radians(a)) * 0.018, math.sin(math.radians(a)) * 0.018
        q.tube((1.02, y + 0.006 + e, c), (1.062, y + 0.006 + e, c), 0.006, "brass", 5)


def wind_vane(r, roof, base):
    x, y, z = base
    b = Form(roof)
    F.foot(b, x, y, z, 0.12)
    b.tube((x, y + 0.02, z), (x, y + 0.112, z), 0.028, "chrome", 10, lv=1)
    vane = moving(r, "Windfahne", (x, y + 0.12, z), roof, "Sway", Y, 35, "always", "wind vane swings in the wind", rate=0.07)
    f = at(vane, (x, y + 0.12, z))
    f.tube((0, 0, 0), (0, 0.085, 0), 0.036, "graphite", 10, lv=1)
    f.tube((0, 0.04, -0.17), (0, 0.04, 0.19), 0.011, "chrome", 6, lv=1)
    f.sub(bone_frame((0, 0.04, 0), (0, 0, -1), Y, X)).plate([(0.13, -0.03), (0.29, -0.07), (0.29, 0.1), (0.13, 0.03)], -0.006, 0.006, "safety", lv=1)
    f.lathe((0, 0.04, 0.18), Z, [(0, 0), (0.026, 0), (0, 0.07)], "safety", 8)
    cups = moving(r, "Anemometer", (x, y + 0.215, z), vane, "Spin", Y, 240, "always", "cup anemometer turns in the wind")
    q = at(cups, (x, y + 0.215, z))
    q.tube((0, 0, 0), (0, 0.05, 0), 0.018, "graphite", 8, lv=1)
    for k in range(3):
        a = math.radians(120 * k)
        c = Vector((0.12 * math.cos(a), 0.028, 0.12 * math.sin(a)))
        q.tube((0, 0.028, 0), tuple(c), 0.007, "chrome", 5)
        q.lathe(tuple(c), (-math.sin(a), 0, math.cos(a)), [(0, -0.028), (0.03, -0.012), (0.036, 0.016), (0.03, 0.016), (0.024, -0.004), (0, -0.016)], "hull", 10)


def aerial(b, x, y, z):
    F.foot(b, x, y, z, 0.12)
    b.tube((x, y + 0.02, z), (x, y + 0.32, z), 0.018, "chrome", 8, lv=1)
    for k in range(3):
        h = 0.13 + 0.06 * k
        b.beam((x - 0.12 + 0.02 * k, y + h, z), (x + 0.12 - 0.02 * k, y + h, z), 0.01, 0.01, "chrome")
    b.lathe((x, y + 0.31, z), Y, [(0, 0), (0.026, 0), (0.026, 0.028), (0, 0.045)], "glow_red", 8)
    # horn loudspeaker towards the yard
    b.box((x + 0.10, y + 0.06, z + 0.10), (0.05, 0.13, 0.05), "graphite")
    b.lathe((x + 0.10, y + 0.11, z + 0.07), Z, [(0, 0), (0.03, 0), (0.03, 0.05), (0.07, 0.13), (0.062, 0.13), (0.02, 0.05), (0, 0.05)], "safety", 12)


def build(r, hall):
    roof = slab(r, hall)
    b = Form(roof)
    for s in (-1, 1):
        housing(b, s)
        for z in (-1, 1):
            head(b, s, z)
    crest(b)
    for side in (-1, 1):
        leaf(r, hall, side, 0)
        leaf(r, hall, side, 1)
    guide_lights(r, roof)
    F.beacon(r, roof, (-HEAD, HEAD_TOP, HEAD), "Rundumleuchte", code=False, hint="beacon turns while a drone starts or lands")
    F.radar(r, roof, (HEAD, HEAD_TOP, -HEAD), 60, "always", 0.27, "radar bar watches the sky for returning drones")
    wind_vane(r, roof, (-HEAD, HEAD_TOP, -HEAD))
    aerial(b, HEAD, HEAD_TOP, HEAD)
    charging_arm(r, roof, 0)
    charging_arm(r, roof, 1)
    # rails along the free edges; the gap at the back is the way up from the ladder
    for s in (-1, 1):
        F.railing(b, ((s * 0.95, DT, 2.40), (s * 1.80, DT, 2.40)), 0.48, post=0.45)
    F.railing(b, ((-1.80, DT, -2.40), (1.17, DT, -2.40)), 0.48)
    return roof
