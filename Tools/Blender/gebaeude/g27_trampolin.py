"""g27 Trampolin (Building_Trampoline): round trampoline, 1.8 m across, rim at 0.45 m, visible springs, six feet.

Unity space, metres, origin = middle of the base at the foot. The sheet is a part of its own, Sprungtuch: pivot in its middle at the
height of its upper side, rest pose = flat at 0.45 m. The game slides it along y (about 0.2 m down, a little up); nothing touches it, the
springs end 8 mm outside its hem.
"""
import math

import g20_formen as M
from g20_formen import X, Y, Z

NAME = "Building_Trampoline"
DESCRIPTION = "Trampolin, 1,8 m Durchmesser, Rand bei 0,45 m: Rohrrahmen auf sechs Beinen, 20 Federn, Polsterkranz, Sprungtuch als eigenes Teil (Hub entlang y)."
FURNITURE = True
SIZE = 1.8
FOOTPRINT = (2.0, 2.0)
HEIGHT = 0.45
LEVELS = 1
PARTS = ("Koerper", "Sprungtuch")
BUDGET = (6500, 2275, 520)
AO_REACH = 0.18
SHADE = M.lift_buried
AUDIT_MOVES = (("Sprungtuch", "slide", (0, 1, 0), -0.22, 0.10),)
VIEWS = (
    ("vorne", (1.5, 1.7, 2.5), (0, 0.2, 0), 32, None),
    ("unten", (1.6, 0.42, 2.3), (0, 0.24, 0), 28, None),
    ("detail", (0.95, 1.0, 1.35), (0.35, 0.42, 0.55), 30, None),
    ("figur", (2.6, 1.8, 4.0), (0.3, 0.8, 0), 34, (0.0, 0.45, 0.0, 0)),
)
TOP, RING, TUBE, HEM = 0.45, 0.835, 0.030, 0.665
SPRINGS = 20
LEGS = 6


def spring(f, u0, u1, r, w, turns, color):
    """Coil along u (closed ribbed body), hooks at both ends."""
    rows = [(0, u0 + 0.022), (r * 0.6, u0 + 0.022)]
    step = (u1 - u0 - 0.044) / turns
    for i in range(turns):
        a = u0 + 0.022 + step * i
        rows += [(r, a + step * 0.35), (r * 0.62, a + step * 0.85)]
    rows += [(r * 0.6, u1 - 0.022), (0, u1 - 0.022)]
    f.put(M.K.geo_lathe_z(rows, 4), M.axis_frame(f.at((0, 0, w)), f.turn @ M.Vector((1, 0, 0))), color)
    f.span((u0, u1), (-0.0035, 0.0035), (w - 0.0035, w + 0.0035), color)


def build(r):
    body = r.part("Koerper")
    p, lod = M.pen(body), r.lod
    n = {0: 36, 1: 24, 2: 12}[lod]
    m = {0: 6, 1: 5, 2: 3}[lod]
    y = 0.395
    loop = [(RING + TUBE * math.cos(2 * math.pi * (i + 0.5) / m), TUBE * math.sin(2 * math.pi * (i + 0.5) / m)) for i in range(m)]
    if lod < 2:
        p.put(M.K.geo_lathe_z(loop, n, closed=True), M.axis_frame((0, y, 0), Y), "steel_mid", lv=1)
    # padded wreath over the frame in twelve pieces, mint and orange by turns
    pads = 12 if lod < 2 else 6
    sub = {0: 3, 1: 2, 2: 2}[lod]
    if lod == 0:
        section = [(0.786, 0.424), (0.786, 0.436), (0.800, 0.448), (0.835, TOP), (0.875, 0.448), (0.898, 0.434), (0.904, 0.410), (0.904, 0.372), (0.893, 0.372), (0.886, 0.424)]
    elif lod == 1:
        section = [(0.786, 0.424), (0.80, 0.448), (0.885, 0.448), (0.904, 0.42), (0.904, 0.372), (0.89, 0.372)]
    else:
        section = [(0.780, 0.42), (0.80, 0.45), (0.904, 0.44), (0.904, 0.36)]
    for k in range(pads):
        gap = 0.15 if lod == 0 else 0.0
        a0, a1 = 360 / pads * k + gap, 360 / pads * (k + 1) - gap
        rows = []
        for i in range(sub + 1):
            t = math.radians(a0 + (a1 - a0) * i / sub)
            rows.append([(q * math.cos(t), h, q * math.sin(t)) for q, h in section])
        p.put(M.K.geo_loft(rows), p.m, "cloth" if k % 2 else "cloth_orange", lv=2)
        if lod == 0:                                                                       # strap with a rivet over the joint
            t = 360 / pads * k
            f = p.sub(M.trs((0, 0, 0), (0, -t, 0)))
            f.span((0.795, 0.868), (0.432, 0.4535), (-0.017, 0.017), "cloth_dark")
            f.span((0.898, 0.9085), (0.379, 0.408), (-0.017, 0.017), "cloth_dark")
    # legs: bent tube pairs with rubber feet
    for k in range(LEGS):
        t = 360 / LEGS * k + 15
        f = p.sub(M.trs((0, 0, 0), (0, -t, 0)))
        if lod < 2:
            f.tube((RING, 0.035, 0), (RING, y - 0.01, 0), 0.026, "frame", 8, chamfer=0, lv=1)
            f.tube((RING, 0.0, 0), (RING, 0.055, 0), 0.044, "safety", 12, r1=0.034, lv=1)
        else:
            f.box((RING, 0.2, 0), (0.06, 0.40, 0.06), "frame", lv=2)
    # bracing ring near the ground
    if lod < 2:
        k = 4
        low = [(RING + 0.012 * math.cos(2 * math.pi * i / k), 0.012 * math.sin(2 * math.pi * i / k)) for i in range(k)]
        p.put(M.K.geo_lathe_z(low, {0: 36, 1: 18}[lod], closed=True), M.axis_frame((0, 0.135, 0), Y), "steel_mid", lv=1)
    # springs from the frame to 8 mm before the hem
    if lod == 0:
        for k in range(SPRINGS):
            f = p.sub(M.trs((0, 0, 0), (0, -(360 / SPRINGS * (k + 0.5)), 0)) @ M.bone_frame((0, 0, 0), X, Z, Y))
            spring(f, HEM + 0.008, RING - 0.018, 0.014, 0.408, 6, "steel_light")
    elif lod == 1:
        for k in range(12):
            f = p.sub(M.trs((0, 0, 0), (0, -(30 * k + 7.5), 0)))
            f.span((HEM + 0.008, RING - 0.015), (0.414, 0.434), (-0.012, 0.012), "chrome", lv=1)

    # the sheet
    s = r.part("Sprungtuch", pivot=(0, TOP, 0), parent=body)
    q = M.pen(s)
    rim = [(0, -0.026), (HEM - 0.004, -0.026), (HEM, -0.022), (HEM, -0.007), (HEM - 0.004, -0.003), (0, -0.003)] if lod == 0 else [(0, -0.026), (HEM, -0.026), (HEM, -0.003), (0, -0.003)]
    put = lambda prof, color, lv: q.put(M.K.geo_lathe_z(prof, n), M.axis_frame((0, TOP, 0), Y), color, lv=lv)  # noqa: E731
    put(rim, "cloth_dark", 2)
    band = lambda a, b, color, lv, up=0.0: q.put(M.K.geo_lathe_z([(a, -0.010), (b, -0.010), (b, up), (a, up)], n, closed=True), M.axis_frame((0, TOP, 0), Y), color, lv=lv)  # noqa: E731
    band(HEM - 0.050, HEM - 0.018, "cloth_cream", 1)
    band(0.300, 0.345, "cloth_orange", 1)
    # planet with its ring in the middle
    for a, b, c in ((0.0, 0.150, "cloth"),):
        put([(0, -0.010), (b, -0.010), (b, 0.0), (0, 0.0)], c, 1)
    if lod == 0:
        f = M.plan(s, TOP).sub(M.trs((0, 0, 0), (0, 0, 24)))
        steps = 20
        outer = [(0.245 * math.cos(2 * math.pi * i / steps), 0.070 * math.sin(2 * math.pi * i / steps)) for i in range(steps)]
        inner = [(0.205 * math.cos(2 * math.pi * i / steps), 0.040 * math.sin(2 * math.pi * i / steps)) for i in range(steps)]
        f.band(outer, inner, -0.008, 0.0025, "cloth_cream")

    r.collider("Tuch", (0, TOP / 2, 0), (1.24, TOP, 1.24))
    for i, (x, z, w, d) in enumerate(((0.755, 0, 0.27, 0.80), (-0.755, 0, 0.27, 0.80), (0, 0.755, 0.80, 0.27), (0, -0.755, 0.80, 0.27))):
        r.collider(f"Rahmen{i}", (x, TOP / 2, z), (w, TOP, d))
