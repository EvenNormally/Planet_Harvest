"""k15 Fensterwand (Kit_Window): a wall with a real opening of 2.0 x 1.4 m, 1.0 m above the floor. Foot, coping, end stiles, sheet and
cassettes are those of the wall, the orange window frame continues its girt. A slender cross stands in the opening; there is no glass (the
shader of the game knows none)."""
from k_formen import (HALF, STILE, Z, along_x, back, cassettes, conduit, coping, core, foot, front, girt, kick, pen, pillow, put, rect, ribs, sheet, stile, upright)

CONSTRUCTION = True
NAME = "Kit_Window"
DESCRIPTION = "Fensterwand 4 x 4 m an einer Kante, Oeffnung 2,0 x 1,4 m ab 1,0 m Hoehe, Aussenseite +z: Rahmen und Fensterkreuz, ohne Glas."
SIZE = 4.0
LO, HI = (-2.0, -0.019, -0.15), (2.0, 3.9921, 0.15)
EXACT = {"x": (-2.0, 2.0)}
COLLIDERS = ("Bruestung", "Links", "Rechts", "Sturz")
BUDGET = (1500, 525, 120)
WIDE, LOW, TOP, BAR = 1.0, 1.0, 2.4, 0.11
MIDDLE, THIN = 1.7, 0.028
JOINT_ALLOW = tuple(("zfight", "Kit_Window", "Kit_Ramp", (x, 0.05, -3.93), 0.25, "level 2 only, end cap and flank of the ramp in x = +-2, both in the colour frame, like Kit_Wall")
                    for x in (-2.0, 2.0))
CLEAR = tuple((f"window pane {i}", (x0, y0, -0.3), (x1, y1, 0.3)) for i, (x0, x1, y0, y1) in enumerate(
    (a, b, c, d) for a, b in ((-0.999, -0.03), (0.03, 0.999)) for c, d in ((LOW + 0.001, MIDDLE - 0.03), (MIDDLE + 0.03, TOP - 0.001))))
VIEWS = (
    ("aussen", (4.2, 2.9, 6.6), (0, 1.95, 0), 38, (-0.3, 0, -0.9, 20)),
    ("innen", (4.2, 2.9, -6.6), (0, 1.95, 0), 38, None),
    ("rahmen", (0.2, 1.9, 2.4), (0.8, 1.5, 0), 46, None),
)
IN = HALF - STILE


def build(r):
    part = r.part("Fensterwand")
    p = pen(part)
    if r.lod == 2:
        far(p)
    else:
        near(r, p)
    side = (WIDE + HALF) / 2
    r.collider("Bruestung", (0, LOW / 2, 0), (4, LOW, 0.3))
    r.collider("Sturz", (0, (TOP + 4) / 2, 0), (4, 4 - TOP, 0.3))
    for name, x in (("Links", -side), ("Rechts", side)):
        r.collider(name, (x, (LOW + TOP) / 2, 0), (HALF - WIDE, TOP - LOW, 0.3))


def near(r, p):
    lod, e, mull = r.lod, WIDE + BAR, WIDE + 0.05
    foot(p, -HALF, HALF)
    coping(p)
    core(p, -mull, mull, 0.15, LOW - 0.05)
    core(p, -mull, mull, TOP + 0.05, 3.85)
    kick(p, -IN, IN, 3)
    sheet(p, -mull, mull, TOP + 0.05, 3.83, 4)
    for s in (-1, 1):
        stile(p, s)
        x0, x1 = sorted((s * mull, s * (IN + 0.02)))
        core(p, x0, x1, 0.15, 3.85)
        girt(p, x0, x1, 1.02, "safety", 2)
        sheet(p, x0, x1, 1.03, 3.83, 2)
        if lod == 0:
            girt(p, x0, x1, 2.45, "frame", 2)
        c0, c1 = sorted((s * e, s * IN))
        cassettes(p, c0, c1, ((0.25, 1.86), (2.04, 3.75)), 1)
        p.span((s * (mull - 0.05), s * (mull + 0.05)), (TOP + 0.06, 3.81), (-0.112, 0.124), "frame", lv=1)
        if lod == 0:
            conduit(p, *sorted((s * (e - 0.02), s * (IN + 0.02))), 1.95, (s * 1.3, s * 1.62))
    cassettes(p, -mull + 0.05, mull - 0.05, ((0.25, 0.84),), 2)
    cassettes(p, -mull + 0.05, mull - 0.05, ((TOP + 0.17, 3.75),), 2)
    # window frame (its sill 8 mm below 1.0 m: a tread of the stairs lies at that height), in the opening the cross
    p.frame((-e, e), (LOW - BAR - 0.008, TOP + BAR), (-0.1435, 0.1435), BAR, "safety", lv=1)
    p.span((-THIN, THIN), (LOW - 0.02, TOP + 0.02), (-0.036, 0.036), "frame", lv=1)
    p.span((-WIDE - 0.02, WIDE + 0.02), (MIDDLE - THIN, MIDDLE + THIN), (-0.030, 0.030), "frame", lv=1)
    for f in (front(p.p), back(p.p)):
        for x in (-0.72, 0.0, 0.72) if lod == 0 else ():
            for y in (LOW - BAR / 2, TOP + BAR / 2):
                f.screw((x, y, 0.1435), Z, 0.0095)
        for x in (-WIDE - BAR / 2, WIDE + BAR / 2):
            for y in ((LOW + 0.2, MIDDLE, TOP - 0.2) if lod == 0 else ()):
                f.screw((x, y, 0.1435), Z, 0.0095)


def far(p):
    """Level 2: wall below and above the opening, a pier on either side, the cross; ribs and fields of the wall."""
    t = 0.115
    along_x(p, ribs(t) + [(t, LOW), (-t, LOW)], -HALF, HALF, "frame", lv=2)
    along_x(p, ribs(t, 4.0)[::-1] + [(-t, TOP), (t, TOP)], -HALF, HALF, "frame", lv=2)
    for s in (-1, 1):
        q, y0, y1 = t - 0.0015, LOW - 0.01, TOP + 0.01     # open above and below, where it is let into the bodies
        put(p, [(x, y, z) for y in (y0, y1) for x, z in rect(*sorted((s * WIDE, s * (HALF - 0.002))), -q, q)], [(i, (i + 1) % 4, 4 + (i + 1) % 4, 4 + i) for i in range(4)], "frame", 2)
        pillow(p, front(p.p), rect(*sorted((s * (WIDE + 0.1), s * IN)), LOW, TOP + 0.02), 0.10, 0.133, 0.01, "sheet", lv=2)
    upright(p, [(-0.03, -0.03), (0.03, -0.03), (0, 0.035)], LOW - 0.02, TOP + 0.02, "frame", lv=2)
    along_x(p, [(-0.026, MIDDLE - 0.028), (0.03, MIDDLE), (-0.026, MIDDLE + 0.028)], -WIDE - 0.02, WIDE + 0.02, "frame", caps=(False, False), lv=2)
    f = front(p.p)
    pillow(p, f, rect(-IN, IN, 0.88, 0.97), 0.10, 0.135, 0.005, "safety", lv=2)
    pillow(p, f, rect(-IN, IN, TOP + 0.05, 3.78), 0.10, 0.135, 0.02, "sheet", lv=2)
