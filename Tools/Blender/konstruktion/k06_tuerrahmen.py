"""k06 Tuerrahmen (Kit_DoorFrame): a wall with an opening of 1.4 x 2.6 m. Foot, coping and end stiles are those of the wall, so both stand
in one line. Orange portal of jambs and lintel, a strip of light above it on both faces, the sill lies 6 mm high."""
from k_formen import (FACE, HALF, STILE, Z, along_x, back, cassettes, coping, core, foot, front, girt, kick, pen, pillow, rect, ribs, sheet, stile)

CONSTRUCTION = True
NAME = "Kit_DoorFrame"
DESCRIPTION = "Tuerrahmen 4 x 4 m an einer Kante, Oeffnung 1,4 x 2,6 m in der Mitte, Aussenseite +z: Portal mit Sturz und Lichtleiste."
SIZE = 4.0
LO, HI = (-2.0, -0.019, -0.15), (2.0, 3.9921, 0.15)
EXACT = {"x": (-2.0, 2.0)}
COLLIDERS = ("Links", "Rechts", "Sturz")
GLOW = True
BUDGET = (1500, 525, 120)
CLEAR = (("door opening 1.4 x 2.6 m", (-0.699, 0.008, -0.3), (0.699, 2.599, 0.3)),)
VIEWS = (
    ("aussen", (4.2, 2.9, 6.6), (0, 1.95, 0), 38, (0.1, 0, 0.6, 200)),
    ("innen", (4.2, 2.9, -6.6), (0, 1.95, 0), 38, None),
    ("sturz", (1.6, 2.2, 2.6), (0, 2.7, 0), 44, None),
)
IN, DOOR, TOP, JAMB = HALF - STILE, 0.7, 2.6, 0.16


def build(r):
    part = r.part("Tuerrahmen")
    p = pen(part)
    if r.lod == 2:
        far(p)
    else:
        near(r, p)
    for name, x in (("Links", -1.35), ("Rechts", 1.35)):
        r.collider(name, (x, 2, 0), (1.3, 4, 0.3))
    r.collider("Sturz", (0, 3.3, 0), (1.4, 1.4, 0.3))


def near(r, p):
    a, b, mull = DOOR + JAMB - 0.02, IN + 0.02, 0.78
    coping(p)
    for s in (-1, 1):
        stile(p, s)
        x0, x1 = sorted((s * a, s * b))
        foot(p, *sorted((s * (DOOR + JAMB - 0.01), s * HALF)))
        core(p, x0, x1, 0.15, 3.85)
        c0, c1 = sorted((s * (DOOR + JAMB), s * IN))
        kick(p, c0, c1, 1)
        girt(p, x0, x1, 1.02, "safety", 2)
        s0, s1 = sorted((s * mull, s * b))
        sheet(p, s0, s1, 1.03, 3.83, 2)
        if r.lod == 0:
            girt(p, x0, x1, 2.45, "frame", 2)
        cassettes(p, c0, c1, ((0.25, 1.86), (2.04, 3.75)), 1)
        # portal
        p.span((s * DOOR, s * (DOOR + JAMB)), (-0.005, TOP), (-0.146, 0.146), "safety", lv=1)
        p.span((s * (mull - 0.05), s * (mull + 0.05)), (TOP + 0.18, 3.81), (-0.12, 0.124), "frame", lv=1)
        for f, m in ((front(p.p), s), (back(p.p), -s)):
            if r.lod == 0:                                 # dark shoe with bolts at the foot of the jamb
                u = sorted((m * (DOOR + 0.03), m * (DOOR + JAMB - 0.03)))
                f.span(u, (0.24, 0.52), (0.14, 0.1492), "frame_dark2")
                f.span(u, (2.16, 2.44), (0.14, 0.1492), "frame_dark2")
                for y in (0.75, 1.1, 1.45, 1.8):
                    f.screw((m * (DOOR + JAMB / 2), y, 0.146), Z, 0.0062)
    p.span((-DOOR - JAMB, DOOR + JAMB), (TOP, TOP + 0.2), (-0.146, 0.146), "safety", lv=1)
    p.span((-0.74, 0.74), (-0.0015, 0.006), (-0.10, 0.10), "steel_deep")
    # above the lintel
    core(p, -mull, mull, TOP + 0.15, 3.85)
    sheet(p, -mull, mull, TOP + 0.15, 3.83, 3)
    cassettes(p, -mull + 0.05, mull - 0.05, ((3.12, 3.75),), 2)
    for f, w in ((front(p.p), 0.11), (back(p.p), 0.095)):
        f.span((-0.66, 0.66), (2.86, 3.04), (0.03, w), "frame_dark2")
        f.span((-0.58, 0.58), (2.915, 2.985), (0.02, w + 0.014), "glow_cyan", lv=1)
        for x in (-0.62, 0.62):
            f.screw((x, 2.95, w), Z, 0.014)


def far(p):
    """Level 2: two leaves and a lintel beam, all with the ribs of the wall."""
    t = 0.115
    for s in (-1, 1):
        x0, x1 = sorted((s * DOOR, s * HALF))
        along_x(p, ribs(t) + [(t, TOP), (-t, TOP)], x0, x1, "frame", lv=2)
        a, b = sorted((s * DOOR, s * (DOOR + JAMB)))
        pillow(p, front(p.p), rect(a + 0.014, b - 0.014, 0.02, TOP), 0.10, 0.14, 0.004, "safety", lv=2)
        c, d = sorted((s * 0.95, s * IN))
        pillow(p, front(p.p), rect(c, d, 1.0, TOP - 0.03), 0.10, 0.135, 0.02, "sheet", lv=2)
    along_x(p, ribs(t, 4.0)[::-1] + [(-t, TOP), (t, TOP)], -HALF, HALF, "frame", lv=2)
