"""f04 bucket wheel excavator · close-up details (level 0 only): bogies, gratings, pipes, winch, bolts, spray bar."""
from f04_werk import *  # noqa: F401,F403
from f04_werk import PLAN, SIDE, X, Y, Z, Stift, bone_frame, math, span, tube_line, vec
from f04_ausleger import BUCKETS, KING, L, LOW, M, SIDE_B, chord_y, wheel_frame
from f04_fahrwerk import ROAD_R, ROAD_Z, SHOE, UNITS, UNIT_X, UNIT_Z, WIDTH
from f04_oberbau import BACK, COL_X, COL_Z, DECK, JIB_Y


def bogies(r, part):
    """Rocker plates that carry two road wheels each, pinned to the centre frame."""
    for tag, s, e in UNITS:
        c = vec(s * UNIT_X, 0, e * UNIT_Z)
        p = part("Raupe_" + tag)
        b, side = Stift(p, V.trs(c)), Stift(p, V.trs(c) @ SIDE)
        y = SHOE * 0.8 + ROAD_R + 0.01
        for z in (-0.81, 0.81):
            b.tube((-0.93, 0.84, z), (0.93, 0.84, z), 0.07, "iron", 8, chamfer=0, lv=0)
            for k in (-1, 1):
                side.plate([(z - 0.50, y - 0.07), (z + 0.50, y - 0.07), (z + 0.50, y + 0.06), (z + 0.16, 0.95), (z - 0.16, 0.95), (z - 0.50, y + 0.06)], *span(k, 0.835, 0.905), "graphite", 0.0, lv=0)
                if k == s:
                    for w in ROAD_Z:
                        if abs(w - z) < 0.5:
                            b.rivet((k * 0.905, y, w), (k, 0, 0), 0.06)


def deck_gear(r, ob):
    b = Stift(ob)
    # grating bars on the floor plates of both walks
    for x, w, z0, z1 in ((-4.33, 0.50, -4.28, -1.72), (-4.33, 0.50, -1.40, 1.48), (4.25, 0.38, -4.28, -1.67), (4.25, 0.38, -1.35, 1.43)):
        n = int((z1 - z0) / 0.26)
        for k in range(n + 1):
            b.box((x, 3.955, z0 + (z1 - z0) * k / n), (w, 0.03, 0.05), "graphite", bevel=0, lv=0)
    # tool chest, two drums and a fire extinguisher on the left front corner
    b.box((-3.62, 4.10, 1.62), (0.42, 0.44, 0.86), "safety", bevel=0.03, lv=0)
    b.box((-3.62, 4.35, 1.62), (0.46, 0.09, 0.90), "graphite", bevel=0, lv=0)
    for z in (1.40, 1.84):
        b.box((-3.84, 4.27, z), (0.05, 0.12, 0.08), "chrome", bevel=0, lv=0)
    for x, z in ((-3.12, 2.02), (-3.02, 2.62)):
        b.revolve((x, 0, z), Y, [(0, 3.86, "hull_dark"), (0.23, 3.86, "hull_dark"), (0.23, 4.12, "safety"), (0.245, 4.14, "safety"), (0.245, 4.18, "hull_dark"), (0.23, 4.20, "hull_dark"), (0.23, 4.58, "graphite"), (0.20, 4.60, "graphite"),
                                  (0.20, 4.56, "graphite"), (0, 4.56, "graphite")], 14, 0)
    # hydraulic manifold behind the right boom bearing with its pipes down through the deck
    b.box((2.98, 4.28, 0.05), (0.50, 0.80, 0.70), "graphite", bevel=0.03, lv=0)
    for k in range(4):
        z = -0.21 + k * 0.17
        tube_line(b, [(3.18, 4.50, z), (3.42, 4.50, z), (3.42, 3.86, z)], 0.035, "chrome", 0)
        b.rivet((2.98, 4.68, z), Y, 0.06, "safety")


def tower_gear(r, h):
    b, side = Stift(h), Stift(h, SIDE)

    def outer(y, off):
        t = (y - BACK[0].y) / (BACK[1].y - BACK[0].y)
        p = BACK[0].lerp(BACK[1], t)
        return vec(-(p.x + off), y, p.z)
    # riser pipes from the engine house up the left rear leg to the head
    for dz, rr, c in ((0.0, 0.045, "hose"), (0.13, 0.035, "chrome")):
        d = vec(0, 0, dz)
        tube_line(b, [vec(-2.78, 6.50, -3.42) + d, vec(-2.78, 7.02, -3.42) + d, vec(-2.50, 7.20, -3.42) + d, vec(-2.50, 8.15, -3.22) + d, outer(8.9, 0.27) + d, outer(13.1, 0.27) + d, vec(-1.50, 13.70, -1.33) + d], rr, c, 0)
    for y in (8.75, 10.2, 11.95, 12.85):
        b.box(outer(y, 0.215) + vec(0, 0, 0.065), (0.25, 0.09, 0.30), "iron", bevel=0, lv=0)
    for s in (-1, 1):
        for dy in (-0.21, 0.21):
            for dz in (-0.21, 0.21):
                b.rivet((s * (COL_X + 0.25), 7.75 + dy, COL_Z + dz), (s, 0, 0), 0.05)
    # maintenance winch on the jib platform, its rope runs over a sheave at the tower head
    y0 = JIB_Y + 0.20
    b.box((0, y0 + 0.05, -7.25), (1.24, 0.16, 0.74), "graphite", bevel=0, lv=0)
    for s in (-1, 1):
        side.plate([(-7.56, y0 + 0.08), (-6.94, y0 + 0.08), (-7.08, y0 + 0.62), (-7.42, y0 + 0.62)], *span(s, 0.40, 0.48), "safety", 0.0, lv=0)
    c = vec(0, y0 + 0.40, -7.25)
    b.revolve(c, X, [(0, -0.60, "graphite"), (0.17, -0.60, "graphite"), (0.17, -0.36, "iron"), (0.27, -0.35, "iron"), (0.27, -0.30, "iron"), (0.17, -0.29, "hose"), (0.19, -0.1, "hose"), (0.17, 0.0, "hose"), (0.19, 0.1, "hose"),
                     (0.17, 0.29, "iron"), (0.27, 0.30, "iron"), (0.27, 0.35, "iron"), (0.14, 0.36, "chrome"), (0.14, 0.56, "chrome"), (0, 0.56, "chrome")], 16, 0)
    top = vec(0, 13.56, -1.52)
    b.revolve(top, X, [(0, -0.06, "iron"), (0.25, -0.06, "safety"), (0.21, 0.0, "safety"), (0.25, 0.06, "iron"), (0, 0.06, "iron")], 18, 0)
    for s in (-1, 1):
        side.plate([(-1.10, 13.70), (-1.62, 13.46), (-1.46, 13.42), (-0.90, 13.66)], *span(s, 0.085, 0.13), "graphite", 0.0, lv=0)
    b.tube(c + vec(0, 0.17, -0.02), top + vec(0, 0.02, -0.215), 0.022, "chrome", 5, chamfer=0, lv=0)
    for k in range(13):                                 # grating on the platform
        z = -4.10 - k * 0.21
        b.box((0, y0 + 0.002, z), (1.70, 0.04, 0.05), "graphite", bevel=0, lv=0)
    for x in (-0.95, 0.95):                             # lifting eyes of the ballast
        for z in (-8.42, -7.30):
            b.ring((x, 7.40, z), X, 0.06, 0.115, -0.03, 0.03, "iron", 10, 0.0, lv=0)
    # cab: mirrors, grab rail beside the door
    b.tube((5.58, 8.47, 3.02), (5.93, 8.40, 3.12), 0.028, "graphite", 6, chamfer=0, lv=0)
    b.tube((5.92, 8.44, 3.12), (5.92, 7.74, 3.12), 0.022, "graphite", 6, chamfer=0, lv=0)
    b.box((5.92, 8.04, 3.12), (0.26, 0.50, 0.08), "hull_dark", bevel=0.02, lv=0)
    b.box((5.92, 8.04, 3.075), (0.20, 0.42, 0.03), "chrome", bevel=0, lv=0)
    tube_line(b, [(5.20, 6.95, -0.09), (5.20, 6.95, -0.24), (5.20, 7.85, -0.24), (5.20, 7.85, -0.09)], 0.026, "safety", 0)


def boom_gear(r, a):
    b, side = Stift(a, M), Stift(a, SIDE_B)
    for k in range(27):                                 # grating of the walk
        b.box((-2.22, -0.497, 2.10 + k * 0.265), (0.60, 0.035, 0.05), "graphite", bevel=0, lv=0)
    for z in (3.40, 5.40):                              # floodlights under the boom
        b.tube((0, chord_y(LOW, z) - 0.04, z), (0, chord_y(LOW, z) - 0.17, z), 0.04, "iron", 6, chamfer=0, lv=0)
        b.flood((0, chord_y(LOW, z) - 0.24, z), (0, -0.8, 0.6), 0.13, "glow_cyan", lv=0)
    for s in (-1, 1):                                   # bolts of the hinge castings and of the king frame
        for z, y in ((0.06, 0.54), (0.42, 0.66), (0.74, 0.86), (0.60, -0.66), (0.22, -0.54)):
            b.rivet((s * 1.81, y, z), (s, 0, 0), 0.05)
        b.box((s * 1.62, KING[0] - 0.34, KING[1] + 0.245), (0.22, 0.10, 0.20), "graphite", bevel=0, lv=0)
        for x in (-0.5, 0.5):
            b.rivet((s * 0.75 + x * 0.4, KING[0] - 0.19, KING[1]), Y, 0.05)
    # spray bar on the upper edge of the hood, binds the dust; its feed runs down the back of the hood
    c = vec(0, 0, L)

    def on(deg, q, x=0.0):
        t = math.radians(deg)
        return c + vec(x, math.sin(t) * q, -math.cos(t) * q)
    b.tube(on(52.6, 5.68, -1.22), on(52.6, 5.68, 1.22), 0.05, "chrome", 8, chamfer=0, lv=0)
    for x in (-1.05, 0.0, 1.05):
        b.bar(on(52.6, 5.47, x), on(52.6, 5.68, x), 0.07, 0.07, "graphite", up=X, lv=0)
    for k in range(7):
        q = on(52.6, 5.68, -1.05 + 0.35 * k + 0.12 * (1 if k < 3 else -1 if k > 3 else 1))
        b.tube(q, q + vec(0, 0.02, 0.17), 0.03, "safety", 6, chamfer=0, lv=0)
    tube_line(b, [on(52.6, 5.66)] + [on(t, 5.585) for t in (48, 42, 36, 30, 24, 18)] + [vec(0, 1.30, 7.42), vec(0, 0.88, 7.40)], 0.035, "chrome", 0)


def wheel_gear(r, w):
    for k in range(BUCKETS):
        f = Stift(w, wheel_frame(2 * math.pi * k / BUCKETS))
        for x in (-0.94, -0.47, 0.0, 0.47, 0.94):       # adapters that hold the teeth
            f.box((x, 4.61, 0.50), (0.25, 0.25, 0.26), "graphite", bevel=0, lv=0)
        for e in (-1, 1):
            f.rivet((e * 1.15, 4.30, -0.25), (e, 0, 0), 0.05)
            f.rivet((e * 1.15, 3.35, -0.25), (e, 0, 0), 0.05)
    for k in range(24):                                 # webs inside the rim drum
        f = Stift(w, wheel_frame(2 * math.pi * (k + 0.25) / 24))
        f.box((0, 3.00, 0), (1.15, 0.20, 0.06), "graphite", bevel=0, lv=0)
    for e in (-1, 1):
        for k in range(8):                              # bolts at the feet of the spokes
            f = Stift(w, wheel_frame(math.pi / 4 * k + (math.pi / 8 if e > 0 else 0)))
            for z in (-0.20, 0.20):
                f.rivet((e * 0.935, 1.30, z), (e, 0.035, 0), 0.045)


def build(r, u, ob, h, a, w):
    if r.lod:
        return
    byname = {p.name: p for p in r.parts}
    bogies(r, byname.__getitem__)
    deck_gear(r, ob)
    tower_gear(r, h)
    boom_gear(r, a)
    wheel_gear(r, w)
