"""Machine of g10_pumpwerk: bedplate and frame, crankshaft with flywheel (Schwungrad0), four pistons with rods, governor, belt drive
and generator. Every part PumpRig.cs drives keeps its axis; the shaft lies along x at (SY, SZ)."""
import math

from mathutils import Matrix, Vector

import g10_formen as F
from g10_formen import X, Y, Z, bone_frame, coded, cut_rect, front, move, on, pen, plan, side
from gebaeude_kit import outline

RIG = {"crank": 0.15, "rod": 0.58}
CRANK, ROD = RIG["crank"], RIG["rod"]
SY, SZ = 1.0, -0.25                         # crankshaft
XS = (-0.95, -0.4, 0.15, 0.7)               # cylinders
BEARINGS = (-1.225, -0.675, -0.125, 0.425, 0.975)
PIN = SY + CRANK + ROD                      # crosshead pin at its top (even pistons rest here, odd ones 2 x crank lower)
DECK = 1.94                                 # underside of the cylinder deck, 60 mm thick
TOP = 2.52                                  # cylinder heads
FW_X, FW_R = -1.56, 0.7                     # flywheel
BELT_X = -1.85
GEN = (0.62, -1.36)                         # y, z of the generator shaft
GOV = (1.36, 1.98, SZ)                      # foot of the governor spindle
HINGE, ARM, BALL, OUT = 2.58, 0.3, 0.07, 0.1
SUCTION = (2.1, SZ + 0.36, 0.055)           # y, z, radius of the suction rail in front of the cylinders
DELIVERY = (2.2, SZ - 0.36, 0.065)


def frame(r, b):
    p, q = pen(b), plan(b)
    # bedplate: two box girders, the oil sump between them, end plates
    for s in (-1, 1):
        p.box((-0.1, 0.367, SZ + s * 0.34), (2.4, 0.266, 0.14), "steel_deep", bevel=0.015, lv=2)
        f = front(b, SZ + 0.41) if s > 0 else F.back(b, SZ - 0.41)
        for x in XS:
            f.flap((s * x - 0.17, s * x + 0.17), (0.3, 0.44), 0.0, "steel_mid")
        f.span((-1.28 if s > 0 else -1.08, 1.08 if s > 0 else 1.28), (0.464, 0.486), (-0.006, 0.012), "safety", lv=1)
    p.box((-0.1, 0.317, SZ), (2.3, 0.166, 0.56), "graphite_dark", lv=1)
    # main bearings: pedestal with a drum cap, two bolts, oil cup
    for x in BEARINGS:
        s = side(b, x)
        s.plate([(SZ - 0.26, 0.39), (SZ + 0.26, 0.39), (SZ + 0.24, 0.5), (SZ + 0.13, SY - 0.02), (SZ - 0.13, SY - 0.02), (SZ - 0.24, 0.5)], -0.045, 0.045, "graphite", 0.01, lv=1)
        p.solid((x, SY, SZ), X, [(0.106, -0.064), (0.118, -0.05), (0.118, 0.05), (0.106, 0.064)], "safety", 20, lv=1)
        p.box((x, SY + 0.03, SZ), (0.1, 0.05, 0.34), "graphite")
        for e in (-1, 1):
            p.rod((x, SY + 0.05, SZ + e * 0.145), (x, SY + 0.105, SZ + e * 0.145), 0.016, "iron", 6)
        p.solid((x, SY + 0.11, SZ), Y, [(0.012, 0), (0.012, 0.03), (0.024, 0.036), (0.024, 0.075), (0.01, 0.085)], "brass", 8)
    # outboard bearing between flywheel and belt pulley
    s = side(b, -1.74)
    s.plate([(SZ - 0.2, 0.232), (SZ + 0.2, 0.232), (SZ + 0.2, 0.3), (SZ + 0.1, SY), (SZ - 0.1, SY), (SZ - 0.2, 0.3)], -0.038, 0.038, "steel_deep", 0.01, lv=2)
    p.solid((-1.74, SY, SZ), X, [(0.1, -0.058), (0.112, -0.048), (0.112, 0.048), (0.1, 0.058)], "safety", 20, lv=2)
    # columns, tie beams, crosshead guides
    for x in BEARINGS:
        for e in (-1, 1):
            z = SZ + e * 0.34
            p.rod((x, 0.49, z), (x, DECK + 0.01, z), 0.036, "steel_light", 12, lv=2)
            p.solid((x, 0.496, z), Y, [(0.058, 0), (0.058, 0.03), (0.045, 0.045)], "graphite", 12)
    for e in (-1, 1):
        p.box((-0.125, 1.32, SZ + e * 0.275), (2.26, 0.05, 0.17), "graphite", bevel=0.0, lv=1)
        for x in XS:
            p.box((x, 1.645, SZ + e * 0.187), (0.11, 0.61, 0.03), "steel_light", lv=1)
            p.box((x, 1.642, SZ + e * 0.219), (0.03, 0.6, 0.05), "graphite")
    # cylinder deck
    q.plate(cut_rect(-1.32, 1.07, SZ - 0.42, SZ + 0.42, 0.1), DECK, DECK + 0.06, "graphite", 0.012, lv=2)
    for f, u in ((front(b, SZ + 0.42), (-1.2, 0.95)), (F.back(b, SZ - 0.42), (-0.95, 1.2))):
        f.span(u, (DECK + 0.014, DECK + 0.046), (-0.01, 0.012), "safety", lv=1)
    # cylinders: barrel, cooling fins, bolted head with a valve, chests to the suction rail and the delivery main
    y0 = DECK + 0.05
    for x in XS:
        p.solid((x, y0, SZ), Y, [(0.2, 0), (0.2, 0.05), (0.166, 0.062), (0.166, 0.4), (0.2, 0.412), (0.2, 0.47), (0.184, 0.486), (0.12, 0.51), (0.1, TOP - y0)],
                "aqua", 28, lv=2)
        for k in range(3):
            p.shell((x, y0, SZ), Y, [(0.158, 0.12 + k * 0.09), (0.198, 0.125 + k * 0.09), (0.198, 0.141 + k * 0.09), (0.158, 0.146 + k * 0.09)], "aqua_dark", 28)
        p.shell((x, y0, SZ), Y, [(0.18, 0.424), (0.212, 0.424), (0.212, 0.456), (0.18, 0.456)], "safety", 28, lv=1)
        p.screws((x, y0 + 0.4865, SZ), Y, 0.158, 8, 0.014)
        p.solid((x, TOP - 0.008, SZ), Y, [(0.05, 0), (0.05, 0.035), (0.03, 0.045), (0.03, 0.08)], "brass", 10)
        p.solid((x, DECK + 0.006, SZ), (0, -1, 0), [(0.085, 0), (0.085, 0.022), (0.062, 0.034), (0.062, 0.06)], "brass", 14)
        p.box((x, 2.0925, SZ + 0.23), (0.16, 0.145, 0.2), "steel_mid", bevel=0.012, lv=1)
        p.box((x, 2.195, SZ - 0.23), (0.16, 0.2, 0.2), "steel_mid", bevel=0.012, lv=1)
        p.box((x, 2.168, SZ + 0.265), (0.12, 0.024, 0.09), "graphite")
    p.pipe([(-1.16, SUCTION[0], SUCTION[1]), (1.04, SUCTION[0], SUCTION[1])], SUCTION[2], "aqua", lv=1)
    p.pipe([(-1.16, DELIVERY[0], DELIVERY[1]), (0.96, DELIVERY[0], DELIVERY[1])], DELIVERY[2], "aqua_dark", lv=1)
    for (y, z, rad), x in ((SUCTION, -1.17), (DELIVERY, -1.17), (DELIVERY, 0.97)):
        p.solid((x, y, z), X, [(rad * 1.5, -0.018), (rad * 1.5, 0.018)], "graphite", 16, lv=1)
    for x in (-0.675, -0.125, 0.425):
        p.flange((x, SUCTION[0], SUCTION[1]), X, SUCTION[2], "graphite", 0.02, 6, lv=0)
        p.flange((x, DELIVERY[0], DELIVERY[1]), X, DELIVERY[2], "graphite", 0.02, 6, lv=0)


def crankshaft(r, b):
    """Schwungrad0: flywheel, journals, four throws, belt pulley - everything that turns with the crank."""
    fw = coded(r, "Schwungrad0", (FW_X, SY, SZ), b)
    q = pen(fw)
    c = (FW_X, SY, SZ)
    R = FW_R
    q.shell(c, X, [(R - 0.13, -0.07), (R - 0.012, -0.085), (R, -0.073), (R, -0.02), (R - 0.012, -0.012), (R - 0.012, 0.012), (R, 0.02), (R, 0.073), (R - 0.012, 0.085), (R - 0.13, 0.07)],
            "safety", 56, lv=2)
    q.shell(c, X, [(R - 0.2, -0.045), (R - 0.12, -0.05), (R - 0.12, 0.05), (R - 0.2, 0.045)], "graphite", 40, lv=2)
    q.solid(c, X, [(0.1, -0.085), (0.125, -0.07), (0.125, 0.07), (0.1, 0.085)], "graphite", 20, lv=2)
    f = side(fw, FW_X)
    f = f.sub(Matrix.Translation((SZ, SY, 0)))
    for k in range(6):
        g = f.sub(Matrix.Rotation(math.pi / 3 * k, 4, 'Z'))
        g.plate([(0.1, -0.055), (R - 0.18, -0.032), (R - 0.18, 0.032), (0.1, 0.055)], -0.028, 0.028, "graphite", 0.008, lv=2)
        for s in (-1, 1):
            g.box((0.3, 0, s * 0.028), (0.26, 0.022, 0.024), "safety_dark")
    for k in range(3):                                          # white and black sight marks: the turning can be seen from afar
        g = f.sub(Matrix.Rotation(math.pi * 2 / 3 * k + 0.52, 4, 'Z'))
        for s in (-1, 1):
            pts = F.arc(R - 0.028, -14, 14, 4) + F.arc(R - 0.108, 14, -14, 4)
            g.plate(pts, *sorted((s * 0.06, s * 0.092)), "graphite_dark", lv=1)
    for s in (-1, 1):
        q.screws((FW_X + s * 0.083, SY, SZ), (s, 0, 0), 0.075, 6, 0.014)
    # journals and throws
    q.rod((BELT_X - 0.05, SY, SZ), (FW_X, SY, SZ), 0.05, "chrome", 14, lv=2)
    q.rod((FW_X, SY, SZ), (XS[0] - 0.08, SY, SZ), 0.062, "chrome", 14, lv=1)
    for a, e in zip(XS, XS[1:]):
        q.rod((a + 0.08, SY, SZ), (e - 0.08, SY, SZ), 0.062, "chrome", 14, lv=1)
    q.rod((XS[-1] + 0.08, SY, SZ), (GOV[0] - 0.12, SY, SZ), 0.05, "chrome", 14, lv=1)
    for i, x in enumerate(XS):
        s = 1 if i % 2 == 0 else -1
        q.rod((x - 0.075, SY + s * CRANK, SZ), (x + 0.075, SY + s * CRANK, SZ), 0.046, "chrome", 14, lv=1)
        web = outline((0, 0, 0.085), (0, s * CRANK, 0.076), (0.13, -s * 0.09), (-0.13, -s * 0.09), (0.1, -s * 0.17), (-0.1, -s * 0.17), step=(20, 40, 60)[r.lod])
        for e in (-1, 1):
            w = on(fw, (x, SY, SZ), X)
            w = F.Form(fw, bone_frame((x, SY, SZ), Z, Y, X))
            w.plate(web, *sorted((e * 0.055, e * 0.098)), "graphite", 0.0, lv=1)
            w.plate([(-0.09, -s * 0.155), (0.09, -s * 0.155), (0.108, -s * 0.105), (-0.108, -s * 0.105)], *sorted((e * 0.09, e * 0.107)), "safety")
    # belt pulley
    q.solid((BELT_X, SY, SZ), X, [(0.165, -0.034), (0.165, -0.025), (0.146, -0.02), (0.146, 0.02), (0.165, 0.025), (0.165, 0.034)], "iron", 28, lv=1)
    q.solid((BELT_X - 0.03, SY, SZ), X, [(0.075, -0.012), (0.075, 0.012)], "safety", 16)


def pistons(r, b):
    for i, x in enumerate(XS):
        y = PIN - (0 if i % 2 == 0 else 2 * CRANK)
        k = coded(r, f"Kolben{i}", (x, y, SZ), b)
        q = pen(k)
        for e in (-1, 1):
            q.box((x + e * 0.066, y + 0.008, SZ), (0.028, 0.15, 0.2), "safety", bevel=0.0, lv=1)
            q.box((x, y, SZ + e * 0.129), (0.14, 0.13, 0.076), "steel_light", lv=1)
            q.box((x, y + 0.03, SZ + e * 0.13), (0.15, 0.016, 0.062), "graphite")
        q.box((x, y + 0.079, SZ), (0.172, 0.034, 0.26), "safety", lv=1)
        q.rod((x - 0.092, y, SZ), (x + 0.092, y, SZ), 0.025, "chrome", 10)
        q.solid((x, y + 0.09, SZ), Y, [(0.056, 0), (0.056, 0.03), (0.04, 0.04)], "graphite", 12, lv=1)
        q.rod((x, y + 0.08, SZ), (x, y + 0.68, SZ), 0.036, "chrome", 12, lv=1)
        c = coded(r, f"Pleuel{i}", (x, y, SZ), k)
        q = pen(c)
        g = F.Form(c, bone_frame((x, y, SZ), Z, Y, X))
        n = 20
        q.hoop((x, y, SZ), X, 0.03, 0.05, -0.04, 0.04, "graphite", 14, lv=1)
        q.hoop((x, y - ROD, SZ), X, 0.051, 0.092, -0.042, 0.042, "graphite", n, lv=1)
        g.plate([(-0.026, -0.042), (0.026, -0.042), (0.044, -ROD + 0.075), (-0.044, -ROD + 0.075)], -0.026, 0.026, "steel_light", 0.006, lv=1)
        for e in (-1, 1):
            g.plate([(-0.012, -0.09), (0.012, -0.09), (0.02, -ROD + 0.13), (-0.02, -ROD + 0.13)], *sorted((e * 0.02, e * 0.032)), "petrol")
        q.box((x, y - ROD - 0.112, SZ), (0.074, 0.044, 0.19), "safety", lv=1)
        for e in (-1, 1):
            q.box((x, y - ROD - 0.045, SZ + e * 0.083), (0.05, 0.12, 0.034), "graphite")
            q.rod((x, y - ROD - 0.146, SZ + e * 0.072), (x, y - ROD - 0.12, SZ + e * 0.072), 0.013, "iron", 6)


def governor(r, b):
    """Flyball governor on its own gear case at the right end of the shaft."""
    gx, gy, gz = GOV
    p = pen(b)
    p.box((gx, 0.52, gz), (0.22, 0.58, 0.24), "steel_deep", bevel=0.015, lv=2)
    p.box((gx, 0.262, gz), (0.34, 0.06, 0.34), "graphite")
    p.box((gx, SY, gz), (0.3, 0.42, 0.3), "steel_mid", bevel=0.03, lv=2)
    p.shell((gx - 0.146, SY, gz), (-1, 0, 0), [(0.058, 0), (0.1, 0), (0.1, 0.022), (0.075, 0.035), (0.058, 0.035)], "safety", 18)
    f = front(b, gz + 0.15)
    f.solid((gx, SY, 0), Z, [(0.1, -0.01), (0.1, 0.014), (0.085, 0.024)], "graphite", 18, lv=1)
    f.screws((gx, SY, 0.014), Z, 0.082, 6, 0.011)
    f.flap((gx - 0.08, gx + 0.08), (0.42, 0.72), -0.03, "steel_mid")
    p.solid((gx, 1.2, gz), Y, [(0.11, 0), (0.11, 0.05), (0.075, 0.08), (0.062, 0.62), (0.1, 0.66), (0.1, 0.72), (0.06, 0.78)], "steel_deep", 18, lv=2)
    p.shell((gx, 1.5, gz), Y, [(0.05, 0), (0.092, 0), (0.092, 0.05), (0.05, 0.05)], "safety", 18, lv=1)
    p.shell((gx, 1.68, gz), Y, [(0.05, 0), (0.079, 0), (0.079, 0.06), (0.05, 0.06)], "glow_cyan", 18, lv=1)
    g = coded(r, "Regler", GOV, b)
    q = pen(g)
    q.rod((gx, gy - 0.05, gz), (gx, HINGE + 0.03, gz), 0.026, "chrome", 10, lv=1)
    q.solid((gx, 2.1, gz), Y, [(0.05, 0), (0.05, 0.02), (0.036, 0.028), (0.036, 0.075), (0.05, 0.083), (0.05, 0.103)], "safety", 14, lv=1)
    for e in (-1, 1):
        q.box((gx, HINGE, gz + e * 0.032), (2 * OUT + 0.05, 0.05, 0.014), "graphite", lv=1)
    q.solid((gx, HINGE + 0.02, gz), Y, [(0.05, 0), (0.05, 0.04), (0.03, 0.07), (0.024, 0.1)], "safety", 14, lv=1)
    for i, s in enumerate((-1, 1)):
        h = (gx + s * OUT, HINGE, gz)
        a = pen(coded(r, f"Reglerarm{i}", h, g))
        a.rod((h[0], HINGE, gz - 0.046), (h[0], HINGE, gz + 0.046), 0.012, "iron", 8)
        a.solid((h[0], HINGE, gz), Z, [(0.022, -0.019), (0.022, 0.019)], "graphite", 10)
        a.rod((h[0], HINGE - 0.01, gz), (h[0], HINGE - ARM, gz), 0.012, "chrome", 8, lv=1)
        n = 6
        a.solid((h[0], HINGE - ARM, gz), Y, [(BALL * math.sin(math.pi * k / n), -BALL * math.cos(math.pi * k / n)) for k in range(n + 1)], "safety", 16, lv=1)


def belt(b):
    """Flat belt round both pulleys, 4 mm clear of them (it does not move; its pulleys do)."""
    (y1, z1), (y0, z0) = GEN, (SY, SZ)
    r0, r1 = 0.146, 0.1
    d = Vector((z1 - z0, y1 - y0))
    base = math.degrees(math.atan2(d.y, d.x))
    lean = math.degrees(math.acos((r0 - r1) / d.length))
    n = (10, 6, 3)[b.tool.lod]

    def line(g):
        return F.arc(r1 + g, base - lean, base + lean, n, (z1, y1)) + F.arc(r0 + g, base + lean, base - lean + 360, n, (z0, y0))
    side(b, BELT_X).band(line(0.018), line(0.004), -0.016, 0.016, "hose", lv=1)


def generator(r, b):
    y, z = GEN
    p = pen(b)
    x0, x1 = -1.74, -1.2
    p.solid((x0, y, z), X, [(0.12, 0), (0.19, 0.03), (0.19, x1 - x0 - 0.03), (0.17, x1 - x0)], "steel_mid", 24, lv=2)
    for k in range(6):
        p.shell((x0 + 0.12 + k * 0.054, y, z), X, [(0.18, -0.006), (0.212, -0.005), (0.212, 0.005), (0.18, 0.006)], "steel_deep", 24)
    p.shell((x0 + 0.065, y, z), X, [(0.18, -0.02), (0.206, -0.02), (0.206, 0.02), (0.18, 0.02)], "safety", 24, lv=1)
    for x in (x0 + 0.12, x1 - 0.1):
        p.box((x, 0.351, z), (0.08, 0.238, 0.34), "graphite", lv=2)
        for e in (-1, 1):
            p.box((x, 0.252, z + e * 0.2), (0.1, 0.036, 0.1), "graphite")
            p.screw((x, 0.27, z + e * 0.22), Y, 0.016)
    p.box((-1.46, y + 0.2075, z), (0.26, 0.135, 0.17), "graphite", bevel=0.01, lv=1)
    front(b, z + 0.085).light((-1.52, -1.4), (y + 0.21, y + 0.24), 0.0)
    fan = move(r, "Generatorluefter", (-1.13, y, z), b, "Spin", X, 720, "working", "cooling fan of the generator")
    F.fan(r, b, fan, (-1.13, y, z), X, 0.13, 6, 0.13)
    s = move(r, "Riemenscheibe", (BELT_X, y, z), b, "Spin", X, 480, "working", "pulley of the generator, driven by the belt")
    q = pen(s)
    q.solid((BELT_X, y, z), X, [(0.119, -0.034), (0.119, -0.025), (0.1, -0.02), (0.1, 0.02), (0.119, 0.025), (0.119, 0.034)], "iron", 24, lv=1)
    q.solid((BELT_X - 0.03, y, z), X, [(0.05, -0.012), (0.05, 0.012)], "safety", 14)
    for k in range(4):
        t = math.pi / 2 * k
        q.box((BELT_X - 0.035, y + math.sin(t) * 0.075, z + math.cos(t) * 0.075), (0.012, 0.024, 0.024), "hazard")
    q.rod((BELT_X, y, z), (x0 + 0.04, y, z), 0.032, "chrome", 12, lv=1)


def crank_pose(theta):
    """Turns and slides of the crank train at `theta` degrees, as PumpRig.cs computes them."""
    turns, slides = {"Schwungrad0": (X, theta)}, {}
    for i in range(4):
        t = math.radians(theta + 180 * (i % 2))
        off = CRANK * math.sin(t)
        slides[f"Kolben{i}"] = (0, CRANK * math.cos(t) + math.sqrt(ROD * ROD - off * off) - ((CRANK if i % 2 == 0 else -CRANK) + ROD), 0)
        turns[f"Pleuel{i}"] = (X, -math.degrees(math.asin(off / ROD)))
    return turns, slides


def build(r, b):
    frame(r, b)
    crankshaft(r, b)
    pistons(r, b)
    governor(r, b)
    belt(b)
    generator(r, b)
