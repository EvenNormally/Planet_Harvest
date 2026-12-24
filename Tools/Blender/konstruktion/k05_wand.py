"""k05 Wand (Kit_Wall): 4 m along x on the edge of a cell, 4 m high, 0.3 m thick, outside = +z. Outside: smooth plates at the foot, orange
girt, trapezoid sheet with a dark girt. Inside: two rows of pressed cassettes, between them a conduit with a junction box."""
from k_formen import HALF, STILE, back, cassettes, conduit, coping, core, foot, girt, kick, pen, pillow, rect, ribs, sheet, stile, along_x, front

CONSTRUCTION = True
NAME = "Kit_Wall"
DESCRIPTION = "Wand 4 x 4 m an einer Kante, Ursprung Kantenmitte am Boden, Laenge entlang x, Aussenseite +z: Trapezblech aussen, Kassetten innen."
SIZE = 4.0
LO, HI = (-2.0, -0.019, -0.15), (2.0, 3.9921, 0.15)
EXACT = {"x": (-2.0, 2.0)}
COLLIDERS = ("Wand",)
BUDGET = (1500, 525, 120)
VIEWS = (
    ("aussen", (4.2, 2.9, 6.6), (0, 1.95, 0), 38, (-1.2, 0, 1.2, 200)),
    ("innen", (4.2, 2.9, -6.6), (0, 1.95, 0), 38, None),
    ("fuss", (2.9, 0.9, 1.7), (1.5, 0.4, 0), 40, None),
)
IN = HALF - STILE


def build(r):
    part = r.part("Wand")
    p = pen(part)
    if r.lod == 2:
        far(p)
    else:
        foot(p, -HALF, HALF)
        coping(p)
        for s in (-1, 1):
            stile(p, s)
        core(p, -IN - 0.02, IN + 0.02, 0.15, 3.85)
        kick(p, -IN, IN, 3)
        girt(p, -IN - 0.02, IN + 0.02, 1.02, "safety", 6)
        sheet(p, -IN - 0.02, IN + 0.02, 1.03, 3.83, 8)
        girt(p, -IN - 0.02, IN + 0.02, 2.45, "frame", 6)
        cassettes(p, -IN, IN, ((0.25, 1.86), (2.04, 3.75)), 3)
        if r.lod == 0:
            conduit(p, -IN - 0.02, IN + 0.02, 1.95, (-1.5, -0.5, 0.45, 1.5))
            pillow(p, back(part), rect(-1.14, -0.86, 1.82, 2.08), 0.046, 0.124, 0.012, "steel_mid")
    r.collider("Wand", (0, 2, 0), (4, 4, 0.3))


def far(p):
    """Level 2: one body with ribbed foot and coping, coloured fields on both faces."""
    t = 0.115
    along_x(p, ribs(t) + ribs(t, 4.0)[::-1], -HALF, HALF, "frame", lv=2)
    pillow(p, front(p.p), rect(-IN, IN, 1.0, 3.78), 0.10, 0.135, 0.02, "sheet", lv=2)
    pillow(p, front(p.p), rect(-IN, IN, 0.9, 0.97), 0.10, 0.135, 0.005, "safety", lv=2)
    pillow(p, back(p.p), rect(-IN, IN, 0.22, 3.78), 0.10, 0.135, 0.02, "cassette", lv=2)
