"""k04 Rampe (Kit_Ramp): 4 x 8 m, rises 4 m from -z (y = 0) to +z (y = 4). Channel beams with a curb left and right, trapezoid deck on
three joists, grip bars in two lanes, chevrons in the middle. Nothing reaches below y = 0."""
import math

from k_formen import Slope, gem, pen, pillow, tube_of

CONSTRUCTION = True
NAME = "Kit_Ramp"
DESCRIPTION = "Rampe 4 x 8 m, 4 m Hoehengewinn von -z (y = 0) nach +z (y = 4): Randtraeger mit Bordkante, Querrippen in zwei Spuren, Pfeile."
SIZE = 8.0
LO, HI = (-2.0, 0.0, -4.0), (2.0, 5.0, 4.0)
EXACT = {"x": (-2.0, 2.0), "z": (-4.0, 4.0)}
COLLIDERS = ("Lauf", "Kante0", "Kante1")
BUDGET = (3000, 1050, 240)
LIFT = 0.0
VIEWS = (
    ("vorne", (7.4, 5.0, -8.6), (0, 1.8, 0), 42, (0.6, 1.0, -2.0, 0)),
    ("hinten", (-7.4, 5.0, 9.0), (0, 1.9, 0), 42, None),
    ("unten", (6.0, 0.7, 6.2), (0, 1.7, 0), 50, None),
    ("kopf", (1.4, 1.9, 6.0), (0.3, 3.4, 3.6), 44, None),
)
S = Slope(8.0, 4.0)
CURB = 0.35                        # higher than the round foot of the player's capsule (0.3 m)


def build(r):
    part = r.part("Rampe")
    p, lod = pen(part), r.lod
    f = S.frame(part)

    def lower(d):                  # the nose of the curb rises from the foot
        return S.z0 + 0.006 - d / S.k if d < 0 else S.z0 + 0.006 + max(0.0, d - 0.04) * 0.8

    def upper(d):
        return S.z1 - 0.006 - max(0.0, d - 0.04) * 0.45
    for s in (-1, 1):
        if lod < 2:
            beam = [(2.0, -0.32), (2.0, -0.26), (1.955, -0.235), (1.955, 0.0), (1.955, 0.215), (2.0, 0.24), (2.0, 0.31), (1.97, CURB), (1.89, CURB),
                    (1.86, 0.32), (1.86, 0.0), (1.86, -0.26), (1.80, -0.275), (1.80, -0.32)]
        else:
            beam = [(2.0, -0.32), (2.0, 0.0), (2.0, CURB), (1.86, CURB), (1.86, 0.0), (1.86, -0.32)]
        S.beam(p, [(s * x, d) for x, d in beam], "frame", (lower, upper), lv=2)
        cap = [(1.888, CURB - 0.012), (1.972, CURB - 0.012), (1.962, CURB + 0.022), (1.898, CURB + 0.022)]
        S.beam(p, [(s * x, d) for x, d in cap], "safety", (lambda d: -3.68, lambda d: 3.8), lv=2)
        for k in range(8 if lod == 0 else 0):              # stiffeners in the channel
            z = -3.2 + 0.98 * k
            p.span((s * 1.94, s * 1.992), (S.y(z) - 0.245, S.y(z) + 0.225), (z - 0.008, z + 0.008), "frame")
            p.screw((s * 1.86, S.y(z) + 0.17, z), (-s, 0, 0), 0.02)
            p.screw((s * 1.86, S.y(z) + 0.05, z - 0.06), (-s, 0, 0), 0.02)
    # deck
    if lod == 0:
        low, n, w = [], 8, 1.88
        step = 2 * w / n
        for i in range(n):
            a = -w + step * i
            low += [(a + step * 0.16, -0.04), (a + step * 0.28, -0.10), (a + step * 0.72, -0.10), (a + step * 0.84, -0.04)]
        S.beam(p, [(-w, -0.012), (-w, -0.04)] + low + [(w, -0.04), (w, -0.012)], "tread", (None, lambda d: 3.90), base=0.006)
    else:
        S.beam(p, [(-1.88, -0.012), (-1.88, -0.1), (1.88, -0.1), (1.88, -0.012)], "tread", (None, lambda d: 3.90), lv=2, base=0.006)
    # foot wedge and head beam lie on the walking line and touch the neighbouring plates
    tube_of(p, [(-1.86, y, z) for z, y in ((-4, 0), (-3.72, 0.14), (-3.72, 0))], [(1.86, y, z) for z, y in ((-4, 0), (-3.72, 0.14), (-3.72, 0))], "frame_dark2", (True, True), lv=2)
    head = ((3.84, S.y(3.84)), (4.0, 4.0), (3.92, 3.738), (3.84, 3.738))
    tube_of(p, [(-1.86, y, z) for z, y in head], [(1.86, y, z) for z, y in head], "steel_deep", (True, True), lv=2)
    if lod == 1:
        pillow(p, f, [(-1.78, 0.05), (1.78, 0.05), (1.78, 0.27), (-1.78, 0.27)], -0.008, 0.004, 0.004, "hazard", lv=1)
    if lod == 0:
        for k in range(11):                                # warning stripes on the foot wedge
            x = -1.78 + 0.33 * k
            pillow(p, f, [(x, 0.05), (x + 0.15, 0.05), (x + 0.23, 0.27), (x + 0.08, 0.27)], -0.008, 0.004, 0.004, "hazard", lv=1)
    # grip bars
    if lod < 2:
        v, k = 0.52, 0
        while v < 8.7:
            for s in (-1, 1):
                a, b = sorted((s * 0.62, s * 1.79))
                pts = [(a, v - 0.032, -0.022), (b, v - 0.032, -0.022), (b, v + 0.032, -0.022), (a, v + 0.032, -0.022),
                       (a + 0.012, v - 0.016, 0.0), (b - 0.012, v - 0.016, 0.0), (b - 0.012, v + 0.016, 0.0), (a + 0.012, v + 0.016, 0.0)]
                faces = [(4, 5, 6, 7), (0, 1, 5, 4), (2, 3, 7, 6), (1, 2, 6, 5), (3, 0, 4, 7)]
                f.put((pts, faces), f.m, "tread_light", lv=1)
            v, k = v + (0.30 if lod == 0 else 0.60), k + 1
    for k in range(0, 8 if lod < 2 else 0, lod + 1):       # chevrons up the middle, lozenges between them
        v = 0.75 + 1.02 * k
        f.chevron((0, v), 0.3, (-0.02, -0.003), "hazard", lv=1)
        if lod == 0:
            for j in range(4):
                gem(p, f, -0.375 + 0.25 * j, v + 0.51, 0.09, 0.024, 45 if (j + k) % 2 else -45, -0.0155, -0.0062, "tread_light")
    # joists and cross beams below the deck
    for x in (-0.95, 0.0, 0.95):
        q, t = 0.055, 0.018
        poly = [(-q, -0.31), (q, -0.31), (q, -0.31 + t), (0.009, -0.31 + t), (0.009, -0.09 - t), (q, -0.09 - t), (q, -0.09), (-q, -0.09), (-q, -0.09 - t), (-0.009, -0.09 - t),
                (-0.009, -0.31 + t), (-q, -0.31 + t)] if lod == 0 else [(-q, -0.31), (q, -0.31), (q, -0.08), (-q, -0.08)]
        if lod < 2:
            S.beam(p, [(x + u, d) for u, d in poly], "frame", (None, lambda d: 3.87), lv=1, base=0.012)
    for k in range(4 if lod == 0 else 0):
        z = -2.2 + 1.7 * k
        p.span((-1.87, 1.87), (S.y(z) - 0.245, S.y(z) - 0.135), (z - 0.035, z + 0.035), "steel_deep")
    S.box(r, "Lauf", (-2.0, 2.0), (-0.25, 0.0), (0.0, S.length))
    high = CURB * math.cos(S.angle)
    for i, s in enumerate((-1, 1)):
        S.box(r, f"Kante{i}", tuple(sorted((s * 1.86, s * 2.0))), (0.0, high), (high * S.k, S.length))
