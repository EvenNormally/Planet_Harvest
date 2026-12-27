"""k12 Gitterblatt (Kit_BarLeaf): sliding leaf of upright bars for the opening of Kit_DoorFrame, an INSERT like k11 with the same origin, frame
and way. One cross rail, a lock case with a pull on both faces, a collar on every bar."""
from k_formen import LEAF, LEAF_FOOT, LEAF_HI, LEAF_TOP, LEAF_WAY, LEAF_Z, Z, both, front, grip, hangers, pen, upright

CONSTRUCTION = True
INSERT = {"frame": "Kit_DoorFrame", "places": (((0, 0, 0), 0),), "slide": ((1, 0, 0), LEAF_WAY)}
NAME = "Kit_BarLeaf"
DESCRIPTION = "Gittertuerblatt 1,5 x 2,64 m fuer Kit_DoorFrame, gleicher Ursprung wie der Rahmen, geschlossen vor der Aussenseite +z, faehrt entlang +x."
SIZE = 2.8
LO, HI = (-LEAF, LEAF_FOOT, LEAF_Z[0]), LEAF_HI
EXACT = {"x": (-LEAF, LEAF)}
COLLIDERS = ("Blatt",)
BUDGET = (1500, 525, 120)
VIEWS = (
    ("aussen", (2.0, 1.9, 4.2), (0, 1.36, 0.2), 40, (-1.3, 0, 0.4, 200)),
    ("innen", (2.0, 1.9, -3.8), (0, 1.36, 0.2), 40, None),
    ("schloss", (-1.2, 1.5, 1.4), (-0.35, 1.15, 0.2), 44, None),
)
RAIL, MID = 1.1, sum(LEAF_Z) / 2


def build(r):
    part = r.part("Gitterblatt")
    p, lod = pen(part), r.lod
    a, b = LEAF_Z
    if lod < 2:
        p.frame((-LEAF, LEAF), (LEAF_FOOT, LEAF_TOP), LEAF_Z, 0.09, "frame", lv=1)
        p.span((-0.67, 0.67), (RAIL - 0.05, RAIL + 0.05), (a + 0.006, b - 0.006), "frame", lv=1)
        p.span((-0.67, 0.67), (0.09, 0.34), (MID - 0.012, MID + 0.012), "safety", lv=1)
    else:
        p.frame((-LEAF, LEAF), (LEAF_FOOT, LEAF_TOP), (a + 0.01, b - 0.01), 0.09, "frame", lv=2)
        upright(p, [(-0.67, a + 0.016), (0.67, a + 0.016), (0.67, b - 0.016), (-0.67, b - 0.016)], RAIL - 0.05, RAIL + 0.05, "frame", caps=(True, True), lv=2)
    count = (10, 10, 5)[lod]
    for i in range(count):
        x = 1.32 / count * (i - (count - 1) / 2)
        if lod == 0:
            p.tube((x, 0.06, MID), (x, 2.6, MID), 0.017, "steel_mid", 6)
            for y in (1.84,):
                p.lathe((x, y, MID), (0, 1, 0), [(0.0155, -0.04), (0.027, -0.018), (0.027, 0.018), (0.0155, 0.04)], "safety", 6)
        elif lod == 1:
            upright(p, [(x - 0.016, MID), (x, MID - 0.016), (x + 0.016, MID), (x, MID + 0.016)], 0.06, 2.6, "steel_mid", lv=1)
        else:
            upright(p, [(x - 0.025, MID - 0.015), (x + 0.025, MID - 0.015), (x, MID + 0.022)], 0.06, 2.6, "steel_mid", lv=2)
    hangers(p)
    if lod < 2:                                            # lock case between frame and third bar
        p.span((-0.69, -0.36), (RAIL - 0.25, RAIL + 0.25), (a + 0.012, b - 0.012), "steel_deep", lv=1)
    grip(p, -0.525, RAIL, (a + 0.012, b - 0.012), (0.034, 0.010))
    if lod == 0:
        f = front(part)
        for x in (-LEAF + 0.045, LEAF - 0.045):
            for k in range(8):
                f.screw((x, 0.22 + 0.317 * k, b), Z, 0.013, "steel_light")
    r.collider("Blatt", (0, (LEAF_FOOT + LEAF_TOP) / 2, MID), (2 * LEAF, LEAF_TOP - LEAF_FOOT, b - a))
