"""k11 Tuerblatt (Kit_DoorLeaf): sliding leaf for the opening of Kit_DoorFrame, an INSERT: same origin and axes as the frame, closed at rest,
in front of the outer face (+z). The game moves it as a whole along +x. Dark frame, pressed sheet, a real porthole, a pull on both faces."""
import math

from k_formen import (LEAF, LEAF_FOOT, LEAF_HI, LEAF_TOP, LEAF_WAY, LEAF_Z, Z, both, front, grip, hangers, pen, pillow, rect)

CONSTRUCTION = True
INSERT = {"frame": "Kit_DoorFrame", "places": (((0, 0, 0), 0),), "slide": ((1, 0, 0), LEAF_WAY)}
NAME = "Kit_DoorLeaf"
DESCRIPTION = "Schiebetuerblatt 1,5 x 2,64 m fuer Kit_DoorFrame, gleicher Ursprung wie der Rahmen, geschlossen vor der Aussenseite +z, faehrt entlang +x."
SIZE = 2.8
LO, HI = (-LEAF, LEAF_FOOT, LEAF_Z[0]), LEAF_HI
EXACT = {"x": (-LEAF, LEAF)}
COLLIDERS = ("Blatt",)
BUDGET = (1500, 525, 120)
VIEWS = (
    ("aussen", (2.0, 1.9, 4.2), (0, 1.36, 0.2), 40, (-1.3, 0, 0.4, 200)),
    ("innen", (2.0, 1.9, -3.8), (0, 1.36, 0.2), 40, None),
    ("bullauge", (-0.9, 1.7, 1.5), (-0.1, 1.65, 0.2), 44, None),
)
SEAM, EYE, HOLE = 1.28, 1.88, 0.2


def build(r):
    part = r.part("Tuerblatt")
    p = pen(part)
    if r.lod == 2:
        far(p)
    else:
        near(p)
    r.collider("Blatt", (0, (LEAF_FOOT + LEAF_TOP) / 2, sum(LEAF_Z) / 2), (2 * LEAF, LEAF_TOP - LEAF_FOOT, LEAF_Z[1] - LEAF_Z[0]))


def near(p):
    a, b = LEAF_Z
    c0, c1 = 0.200, 0.218                                  # the sheet between the frame
    p.frame((-LEAF, LEAF), (LEAF_FOOT, LEAF_TOP), LEAF_Z, 0.09, "frame", lv=1)
    p.span((-0.68, 0.68), (0.09, SEAM), (c0, c1), "cassette", lv=1)
    p.holed((-0.68, 0.68), (SEAM, 2.58), (c0, c1), (0, EYE), HOLE + 0.02, "cassette", 24, lv=1)
    p.span((-0.67, 0.67), (SEAM - 0.055, SEAM + 0.055), (a + 0.006, b - 0.004), "frame", lv=1)
    p.ring((0, EYE, 0), Z, HOLE, HOLE + 0.075, a + 0.003, b + 0.01, "steel_mid", 16, lv=1)
    hangers(p)
    for f, s, w in both(p):
        base, tall = (w(c1), 0.016) if s > 0 else (w(c0), 0.012)
        u = lambda x0, x1: sorted((s * x0, s * x1))        # noqa: E731
        pillow(p, f, rect(*u(-0.39, 0.6), 0.48, 1.16), base - 0.004, base + tall, 0.016, "sheet", lv=1)
        pillow(p, f, rect(*u(-0.6, 0.6), 0.17, 0.38), base - 0.004, base + tall, 0.016, "safety", lv=1)
        pillow(p, f, rect(-0.6, 0.6, 2.26, 2.5), base - 0.004, base + tall, 0.016, "sheet", lv=0)
        for x in (-0.47, 0.47):
            pillow(p, f, rect(x - 0.13, x + 0.13, 1.42, 2.18), base - 0.004, base + tall, 0.016, "sheet", lv=0)
        if p.lod == 0:
            for k in range(6):
                f.screw((0.2375 * math.cos(math.pi / 3 * (k + 0.5)), EYE + 0.2375 * math.sin(math.pi / 3 * (k + 0.5)), w(b + 0.01) if s > 0 else w(a + 0.003)), Z, 0.014 if s > 0 else 0.0045)
    grip(p, -0.52, 0.82, (c0, c1), (0.034, 0.0185))
    if p.lod == 0:                                         # rivets in the frame, outside only
        f = front(p.p)
        for x in (-LEAF + 0.045, LEAF - 0.045):
            for k in range(8):
                f.screw((x, 0.22 + 0.317 * k, b), Z, 0.013, "steel_light")
        for x in (-0.36, 0.0, 0.36):
            f.screw((x, LEAF_FOOT + 0.045, b), Z, 0.013, "steel_light")
            f.screw((x, SEAM, b - 0.004), Z, 0.013, "steel_light")


def far(p):
    """Level 2: a slab with coloured fields, the porthole is a dark disc."""
    p.span((-LEAF, LEAF), (LEAF_FOOT, LEAF_TOP), (LEAF_Z[0] + 0.012, LEAF_Z[1] - 0.012), "frame", lv=2)
    for f, s, w in both(p):
        base = w(LEAF_Z[1] - 0.012) if s > 0 else w(LEAF_Z[0] + 0.012)
        pillow(p, f, rect(-0.66, 0.66, 0.46, 2.56), base - 0.004, base + 0.006, 0.004, "sheet", lv=2)
        pillow(p, f, rect(-0.66, 0.66, 0.12, 0.38), base - 0.004, base + 0.006, 0.004, "safety", lv=2)
        disc = [(0.24 * math.cos(math.pi / 3 * k), EYE + 0.24 * math.sin(math.pi / 3 * k)) for k in range(6)]
        pillow(p, f, disc, base, base + 0.011, 0.004, "frame_dark2", lv=2)
