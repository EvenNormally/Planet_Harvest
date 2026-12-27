"""k14 Torfluegel (Kit_GateLeaf): one leaf of the gate, an INSERT of k13. Origin = hinge axis at the foot, the leaf reaches 1.6 m along +x, z = 0
is its middle. The second leaf is the same model turned by 180 degrees about y, so both faces are alike. The hinge stile is a round tube
about the axis: it turns in place and hides the gap to the jamb. Nothing near the hinge is thicker than that tube."""
import math

from k_formen import Y, Z, back, front, pen, pillow, rect, upright

CONSTRUCTION = True
INSERT = {"frame": "Kit_GateFrame", "places": (((-1.6, 0, 0), 0), ((1.6, 0, 0), 180)), "turn": 90}
NAME = "Kit_GateLeaf"
DESCRIPTION = "Torfluegel 1,6 x 3,4 m fuer Kit_GateFrame, Ursprung auf der Angelachse am Fuss, Fluegel entlang +x, z = 0 ist seine Mitte."
SIZE = 3.4
TUBE, FOOT, HEAD, END = 0.045, 0.03, 3.385, 1.595
LO, HI = (-0.05, FOOT, -0.1), (END, HEAD, 0.1)
EXACT = {"y": (FOOT, HEAD)}
COLLIDERS = ("Fluegel",)
BUDGET = (1500, 525, 120)
VIEWS = (
    ("vorn", (2.6, 2.3, 5.4), (0.8, 1.7, 0), 38, (-0.6, 0, 0.4, 200)),
    ("hinten", (-1.0, 2.3, -5.4), (0.8, 1.7, 0), 38, None),
    ("angel", (-0.5, 1.2, 1.5), (0.25, 0.65, 0), 44, None),
)
MID, BANDS = 1.7, (0.5, 2.9)


def tube(p, r, y0, y1, color, n, lv):
    # flats towards +-x and +-z, so a corner never stands out beyond r
    upright(p, [(r * math.cos(2 * math.pi * (k + 0.5) / n), r * math.sin(2 * math.pi * (k + 0.5) / n)) for k in range(n)], y0, y1, color, caps=(True, True), lv=lv)


def brace(p, a, b, half, w, color, lv):
    """Flat bar from a to b (x, y) with upright ends, hidden in the frame."""
    p.plate([(a[0], a[1] - half), (b[0], b[1] - half), (b[0], b[1] + half), (a[0], a[1] + half)], -w, w, color, lv=lv)


def build(r):
    part = r.part("Fluegel")
    p, lod = pen(part), r.lod
    tube(p, TUBE, FOOT, HEAD, "steel_mid", (12, 8, 4)[lod], 2)
    if lod == 2:
        p.span((0.01, END), (FOOT + 0.01, HEAD - 0.01), (-0.018, 0.018), "sheet", lv=2)
        for f, s in ((front(part), 1), (back(part), -1)):
            u = sorted((s * 0.08, s * (END - 0.05)))
            pillow(p, f, [(u[0], 1.62), (u[1], 1.62), (u[1], 1.78), (u[0], 1.78)], 0.014, 0.034, 0.004, "frame", lv=2)
            line = [(0.1, 0.14), (1.5, 1.5), (1.5, 1.64), (0.1, 0.28)]
            pillow(p, f, [(s * x, y) for x, y in line][::s], 0.014, 0.030, 0.004, "safety", lv=2)
            line = [(0.1, 3.12), (1.5, 1.78), (1.5, 1.92), (0.1, 3.26)]
            pillow(p, f, [(s * x, y) for x, y in line][::s], 0.014, 0.030, 0.004, "safety", lv=2)
    else:
        p.frame((0.012, END), (FOOT + 0.004, HEAD - 0.004), (-0.038, 0.038), 0.10, "frame", lv=1)
        p.span((0.1, END - 0.09), (MID - 0.06, MID + 0.06), (-0.034, 0.034), "frame", lv=1)
        sheet(p, 0.095, END - 0.085, 0.12, HEAD - 0.09)
        for low, high in (((0.09, 0.22), (END - 0.08, MID - 0.10)), ((0.09, HEAD - 0.19), (END - 0.08, MID + 0.10))):
            brace(p, low, high, 0.06, 0.030, "safety", 1)
    if lod == 0:
        for f, s in ((front(part), 1), (back(part), -1)):
            u = lambda x0, x1: sorted((s * x0, s * x1))    # noqa: E731
            for y in BANDS:                                # strap hinges
                f.plate([(s * x, v) for x, v in ((0.03, y - 0.065), (0.62, y - 0.03), (0.66, y), (0.62, y + 0.03), (0.03, y + 0.065))][::s], 0.012, 0.0435, "steel_deep")
                for x in (0.2, 0.36, 0.52):
                    f.screw((s * x, y, 0.0435), Z, 0.017)
            for y in (0.45, 0.65, 0.85, 1.55, 1.9, 2.25, 2.6, 2.95):          # rivets of the frame
                f.screw((s * (END - 0.05), y, 0.038), Z, 0.013, "steel_light")
            # corner plates at the free end and a pull next to the meeting line
            for y, v in ((FOOT + 0.05, 1), (HEAD - 0.05, -1)):
                f.plate([(s * x, y + v * d) for x, d in ((END - 0.04, 0), (END - 0.04, 0.26), (END - 0.26, 0))][::s * v], 0.034, 0.0435, "steel_deep")
                f.screw((s * (END - 0.085), y + v * 0.045, 0.0435), Z, 0.016)
            x = s * (END - 0.05)
            f.span(u(END - 0.085, END - 0.015), (1.0, 1.4), (0.034, 0.046), "frame_dark2")
            for y in (1.06, 1.34):
                f.tube((x, y, 0.04), (x, y, 0.088), 0.011, "steel_mid")
            f.tube((x, 1.03, 0.084), (x, 1.37, 0.084), 0.0145, "safety", 6)
        for y in BANDS:
            tube(p, 0.049, y - 0.09, y + 0.09, "frame_dark2", 12, 0)
    r.collider("Fluegel", (0.8, 1.7, 0), (1.6, 3.4, 0.09))


def sheet(p, x0, x1, y0, y1):
    """Trapezoid sheet, the same from both sides: its waves go through the middle plane."""
    n, t, d = 6, 0.005, 0.014
    step = (x1 - x0) / n
    line = []
    for i in range(n):
        a = x0 + step * i
        line += [(a + step * k, z) for k, z in ((0.0, -d), (0.4, -d), (0.5, d), (0.9, d))]
    line.append((x1, -d))
    upright(p, [(x, z - t) for x, z in line] + [(x, z + t) for x, z in line[::-1]], y0, y1, "sheet", caps=(True, True), lv=1)
