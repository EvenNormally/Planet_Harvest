"""k03 Treppe (Kit_Stairs): 2 x 6 m, rises 4 m from -z (y = 0) to +z (y = 4). 15 treads lie half above and half below the walking line of
the collider (at most 12.5 cm), the landing ends flush with the plate of the next storey. Nothing reaches below y = 0."""
import math

from k_formen import Slope, Y, along_x, front, gem, inset, pen, plan, side, tube_of
from g16_formen import Form
from mathutils import Matrix

CONSTRUCTION = True
NAME = "Kit_Stairs"
DESCRIPTION = "Treppe 2 x 6 m, 4 m Hoehengewinn von -z (y = 0) nach +z (y = 4): 15 Stufen und Austritt, Wangen, Handlauf und Knieleiste."
SIZE = 6.0
LO, HI = (-1.0, 0.0, -3.0), (1.0, 5.0, 3.0)
EXACT = {"x": (-1.0, 1.0), "z": (-3.0, 3.0)}
COLLIDERS = ("Lauf", "Wange0", "Wange1")
BUDGET = (3000, 1050, 240)
LIFT = 0.0
VIEWS = (
    ("vorne", (5.2, 3.6, -7.0), (0, 2.1, 0.2), 42, (0.3, 0.6, -2.0, 0)),
    ("hinten", (-5.6, 4.6, 7.4), (0, 2.2, 0), 42, None),
    ("unten", (4.2, 0.7, 4.6), (0, 2.0, 0), 50, None),
    ("stufen", (0.5, 2.9, -3.0), (-0.1, 1.5, -0.3), 46, None),
)
S = Slope(6.0, 4.0)
STEPS, RISE, DEEP = 16, 0.25, 0.375


def build(r):
    part = r.part("Treppe")
    p, lod = pen(part), r.lod
    # stringers: channel of web and flange band, foot plates on the ground
    line = [(-2.99, 0.006), (-2.99, 0.157), (2.7285, 3.969), (2.99, 3.969), (2.99, 3.6333), (-2.451, 0.006)]
    for s in (-1, 1):
        f = side(part)
        if lod < 2:
            f.band(line, inset(line, 0.045), *sorted((s * 0.884, s * 0.992)), "frame", lv=1)
            f.plate(inset(line, 0.02), *sorted((s * 0.944, s * 0.972)), "steel_deep", lv=1)
        else:
            f.plate(line, *sorted((s * 0.878, s * 0.992)), "frame", lv=2)
        p.span((s * 0.86, s * 1.0), (0, 0.014), (-2.994, -2.44), "frame_dark2", lv=2)
        for z in (-2.93, -2.52):
            p.screw((s * 0.88, 0.014, z), Y, 0.013)
    lip = [(-3.0, 0), (-2.98, 0.009), (-2.86, 0.009), (-2.86, 0)]
    along_x(p, lip, -0.86, 0.86, "hazard", lv=2)
    # treads
    top = plan(part)
    for i in range(1, STEPS):
        z, y = -3.0 + DEEP * i, RISE * i
        if lod == 2:
            break
        x = 0.962
        if lod == 0:
            p.span((-x, x), (y - 0.045, y - 0.004), (z - 0.16, z + 0.17), "tread")
            p.span((-0.955, 0.955), (y - 0.055, y), (z - 0.19, z - 0.145), "safety")
            for s in (-1, 1):                              # the treads are bolted to the webs
                for d in (-0.09, 0.09):
                    p.screw((s * 0.972, y - 0.03, z + d), (s, 0, 0), 0.013)
            for k in range(8):
                gem(p, top, -0.735 + 0.21 * k, z + 0.012, 0.09, 0.024, 45 if k % 2 else -45, y - 0.0075, y + 0.0015, "tread_light")
        else:
            tube_of(p, [(-x, a, b) for b, a in ((z - 0.19, y), (z + 0.17, y), (z + 0.17, y - 0.045), (z - 0.19, y - 0.045))],
                    [(x, a, b) for b, a in ((z - 0.19, y), (z + 0.17, y), (z + 0.17, y - 0.045), (z - 0.19, y - 0.045))], "tread", lv=1)
            tube_of(p, [(-x, a, b) for b, a in ((z - 0.2, y - 0.05), (z - 0.2, y + 0.004), (z - 0.16, y + 0.004))],
                    [(x, a, b) for b, a in ((z - 0.2, y - 0.05), (z - 0.2, y + 0.004), (z - 0.16, y + 0.004))], "safety", lv=1)
    if lod == 2:
        S.beam(p, [(-0.94, -0.02), (0.94, -0.02), (0.94, -0.16), (-0.94, -0.16)], "tread", ends=(None, lambda d: 2.9), lv=2, base=0.02)
    # landing: flush with the plate of the next storey
    along_x(p, [(2.815, 3.94), (2.815, 4.0), (3.0, 4.0), (2.979, 3.94)], -0.884, 0.884, "tread", lv=2)
    along_x(p, [(2.77, 3.93), (2.77, 4.0), (2.815, 4.0), (2.815, 3.93)], -0.884, 0.884, "safety", lv=1)
    # hand rail, knee rail, posts
    q = {0: 6, 1: 4, 2: 3}[lod]
    for s in (-1, 1):
        x = s * 0.95
        if lod == 0:
            a, b = 2.7, 2.9
            p.hose([(x, S.y(-a) + 0.5, -a), (x, S.y(-b) + 0.5, -b), (x, S.y(-b) + 0.92, -b), (x, S.y(b) + 0.92, b), (x, S.y(b) + 0.5, b), (x, S.y(a) + 0.5, a)],
                   0.026, "safety", 0.1, 6)
            p.tube((x, S.y(-a) + 0.5, -a), (x, S.y(a) + 0.5, a), 0.019, "steel_mid", 6)
        else:
            def bar(h, t, color, z=2.9):
                ring = [(t * math.sin(2 * math.pi * k / q), t * math.cos(2 * math.pi * k / q)) for k in range(q)]
                tube_of(p, [(x + u, S.y(-z) + h + v, -z) for u, v in ring], [(x + u, S.y(z) + h + v, z) for u, v in ring], color, (True, True), lv=2)
            bar(0.92, 0.03, "safety")
            if lod == 1:
                bar(0.5, 0.022, "steel_mid")
        for z in (-2.7, -1.35, 0.0, 1.35, 2.7) if lod < 2 else (-2.7, 0.0, 2.7):
            t = 0.03 if lod < 2 else 0.035
            ring = [(-t, -t), (t, -t), (t, t), (-t, t)] if lod < 2 else [(-t, -t), (t, -t), (0, t)]
            tube_of(p, [(x + u, S.y(z) + 0.12, z + v) for u, v in ring], [(x + u, S.y(z) + 0.905, z + v) for u, v in ring], "frame", (False, True), lv=2)
    # walking surface and guards
    S.box(r, "Lauf", (-1.0, 1.0), (-0.2, 0.0), (0.0, S.length))
    for i, s in enumerate((-1, 1)):
        S.box(r, f"Wange{i}", tuple(sorted((s * 0.9, s * 1.0))), (0.0, 0.79), (0.79 * S.k, S.length))
