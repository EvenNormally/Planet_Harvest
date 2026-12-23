"""g02 survey station · console: operating desk with level marks and the block model of the ground, whose layers rise one after the
other while the station sounds and through which the scan frame travels in step with the probe."""
import math

from mathutils import Vector

from gebaeude_kit import X, Y, Z, bone_frame, cut_rect
from g02_formen import Form, across, front, leftward, moving, plan
from g02_gestell import bolts

HOLO = (0.0, 1.44)                          # x, z of the block model
HALF, FOOT, THICK, GAP = 0.19, 1.332, 0.042, 0.008      # half width of the block, its foot, thickness and rest gap of a layer
LAYERS = (("stone_dark", ("glow_violet",)), ("stone", ("glow_magenta",)), ("clay", ("glow_amber", "glow_cyan")), ("clay_light", ("glow_amber",)), ("leaf", ()))
RISE = 0.04                                 # every layer lifts off the one below by this much


def console(r):
    p = r.part("Pult")
    s, b, f = across(p), Form(p), front(p, 1.62)
    body = [(1.21, 0.285), (1.62, 0.285), (1.62, 0.84), (1.745, 0.905), (1.745, 0.955), (1.63, 1.12), (1.165, 1.12), (1.165, 0.98), (1.21, 0.90)]
    s.plate(body, -0.52, 0.52, "hull_dark", 0.014, lv=2)
    cheek = [(1.18, 0.291), (1.65, 0.291), (1.65, 0.80), (1.765, 0.875), (1.765, 0.965), (1.645, 1.142), (1.15, 1.142), (1.15, 0.95), (1.18, 0.88)]
    for x0, x1 in ((-0.60, -0.51), (0.51, 0.60)):
        s.plate(cheek, x0, x1, "graphite", 0.012, lv=1)
    edge = [(1.655, 0.79), (1.778, 0.868), (1.778, 0.972), (1.652, 1.158), (1.142, 1.158), (1.142, 1.13), (1.64, 1.13), (1.752, 0.962), (1.752, 0.885), (1.655, 0.822)]
    for x0, x1 in ((-0.612, -0.555), (0.555, 0.612)):
        s.plate(edge, x0, x1, "safety", 0.0, lv=0)
    for sx in (-1, 1):
        o = across(p, 0.60) if sx > 0 else leftward(p, -0.60)
        o.plate(cut_rect(1.24, 1.56, 0.40, 0.78, 0.05), -0.01, 0.018, "hull_dark", lv=0)
        bolts(o, [(u, v, 0.018) for u in (1.28, 1.52) for v in (0.45, 0.73)], Z, 0.013)
        o.vent((1.31, 1.49), (0.50, 0.68), (0.005, 0.036), 5)
    # front: kick plate, light line, level marks
    f.span((-0.50, 0.50), (0.292, 0.40), (-0.02, 0.022), "graphite_dark", lv=1)
    f.hazard((0, 0.345, 0.022), (0.92, 0.07, 0.014), 9, base="graphite")
    f.plate(cut_rect(-0.36, 0.36, 0.57, 0.77, 0.04), -0.02, 0.022, "graphite_dark", 0.0, lv=1)
    f.span((-0.44, 0.44), (0.475, 0.495), (-0.01, 0.012), "glow_cyan", lv=1)
    f.span((-0.46, 0.46), (0.455, 0.515), (-0.012, 0.005), "graphite")
    for i in range(3):
        x = (1 - i) * 0.215                     # read from the left by the player in front
        m = r.part(f"Stufe{i + 1}", pivot=(x, 0.67, 1.66), parent=p)
        q = front(m, 1.62)
        q.plate(cut_rect(x - 0.09, x + 0.09, 0.605, 0.735, 0.025), 0.012, 0.05, "safety", 0.0, lv=1)
        for k in range(i + 1):
            y = 0.67 + (k - i / 2) * 0.034
            q.plate([(x - 0.05, y - 0.02), (x, y + 0.006), (x + 0.05, y - 0.02), (x + 0.05, y - 0.004), (x, y + 0.022), (x - 0.05, y - 0.004)], 0.04, 0.058, "graphite_dark")
    # sloped operating panel
    a, c = Vector((0, 0.955, 1.745)), Vector((0, 1.12, 1.63))
    v = (c - a).normalized()
    g = Form(p, bone_frame((a + c) / 2, X, v, Vector(X).cross(v)))
    g.span((-0.49, 0.49), (-0.082, 0.082), (-0.012, 0.012), "graphite_dark", lv=1)
    for u0, u1, col in ((-0.47, -0.20, ("glow_cyan", "glow_mint")), (0.20, 0.47, ("glow_amber", "glow_cyan"))):
        g.span((u0, u1), (-0.066, 0.066), (0.0, 0.019), "screen", lv=0)
        g.bars(u0 + 0.02, -0.052, (0.01, 0.027), 7, col, 0.022, 0.013, 0.10)
    for k in range(4):
        for j in range(2):
            g.span((-0.155 + k * 0.05, -0.12 + k * 0.05), (-0.055 + j * 0.045, -0.025 + j * 0.045), (0.0, 0.026), ("safety", "hull", "glow_cyan", "hull", "hull", "red", "hull", "glow_green")[k + 4 * j])
    g.lathe((0.105, -0.005, 0.0), Z, [(0.04, 0), (0.04, 0.02), (0.032, 0.036)], "safety", 12)
    g.span((0.101, 0.109), (-0.003, 0.028), (0.03, 0.041), "graphite_dark")
    # projector basin under the block model
    x, z = HOLO
    b.lathe((x, 1.10, z), Y, [(0.18, 0.0), (0.18, 0.045), (0.165, 0.062)], "graphite", 24, lv=1)
    b.ring((x, 1.13, z), Y, 0.176, 0.192, 0.0, 0.022, "safety", 24)
    b.lathe((x, 1.15, z), Y, [(0.13, 0), (0.12, 0.026), (0.05, 0.034)], "glow_cyan", 20, lv=1)
    for k in range(6):
        t = math.radians(60 * k)
        b.strut((x + 0.155 * math.cos(t), 1.155, z + 0.155 * math.sin(t)), (x + 0.115 * math.cos(t), 1.20, z + 0.115 * math.sin(t)), 0.02, 0.012, "iron")
    # screens on both sides of the model
    for sx in (-1, 1):
        t = math.radians(16)
        h = Form(p, bone_frame((sx * 0.475, 1.30, 1.225), (math.cos(t), 0, sx * -math.sin(t)), Y, (sx * math.sin(t) * -1 * -1, 0, math.cos(t))))
        h.plate(cut_rect(-0.105, 0.105, -0.115, 0.115, 0.03), -0.02, 0.015, "graphite", 0.0, lv=1)
        h.span((-0.085, 0.085), (-0.09, 0.09), (0.0, 0.021), "screen")
        if sx < 0:
            h.bars(-0.068, -0.072, (0.014, 0.030), 5, ("glow_cyan", "glow_amber", "glow_violet", "glow_mint"), 0.02, 0.011, 0.13)
        else:
            for rad in (0.022, 0.044, 0.066):
                h.ring((0, 0, 0), Z, rad - 0.004, rad + 0.004, 0.014, 0.028, "glow_cyan", 14)
            h.lathe((0.058, 0.066, 0.014), Z, [(0.008, 0), (0.008, 0.012), (0.005, 0.018)], "glow_amber", 6)
        b.tube((sx * 0.475, 1.10, 1.215), (sx * 0.475, 1.21, 1.215), 0.018, "iron", 8, lv=1)
    # duct over the floor into the station
    b.span((0.36, 0.50), (0.29, 0.338), (0.70, 1.22), "graphite", lv=0)
    for k in range(4):
        b.span((0.352, 0.508), (0.286, 0.345), (0.80 + k * 0.1, 0.825 + k * 0.1), "hazard")
    r.anchor("Bedienpult", (0, 0.3, 1.45), p)
    model(r, p)
    return p


# ------------------------------------------------------------------ block model of the ground
def ground(u, v):
    """Shape of the boundaries between the layers (u, v = -1..1), in metres."""
    return 0.010 * math.sin(2.1 * u + 0.6) + 0.008 * math.cos(2.7 * v - 0.4) + 0.005 * u * v


def slab(pen, y0, thick, color, hill=0.0, lv=0):
    """One layer: wavy underside and top of the same shape, so the gap to its neighbour stays the same everywhere."""
    n = (7, 3, 2)[pen.lod]
    x, z = HOLO
    low, top = [], []
    for k in range(n + 1):
        for i in range(n + 1):
            u, v = 2 * i / n - 1, 2 * k / n - 1
            w = ground(u, v)
            low.append((x + u * HALF, y0 + w, z + v * HALF))
            top.append((x + u * HALF, y0 + thick + w + hill * math.exp(-((u + 0.35) ** 2 + (v - 0.3) ** 2) * 4), z + v * HALF))
    m, w = len(low), n + 1
    faces = []
    for k in range(n):
        for i in range(n):
            q = (k * w + i, k * w + i + 1, (k + 1) * w + i + 1, (k + 1) * w + i)
            faces += [q, tuple(m + j for j in reversed(q))]
    rim = list(range(w)) + [k * w + n for k in range(1, w)] + [n * w + i for i in reversed(range(n))] + [k * w for k in reversed(range(1, n))]
    for a, c in zip(rim, rim[1:] + rim[:1]):
        faces.append((a, c, m + c, m + a))
    pen.put((low + top, faces), pen.m, color, lv=lv)


def model(r, parent):
    x, z = HOLO
    ring = moving(r, "Hologrammring", (x, 1.245, z), parent, "Spin", Y, -40, "power", "compass ring turns under the block model")
    q, f = Form(ring), plan(ring)
    q.ring((x, 1.24, z), Y, 0.262, 0.274, 0.0, 0.012, "glow_cyan", 32, lv=1)
    for k in range(12):
        f.sector((x, z), 0.27, 0.300 if k % 3 else 0.318, 30 * k - 3, 30 * k + 3, 1.2425, 1.2495, "glow_amber" if k == 0 else "glow_cyan", 9)
    holo = moving(r, "Hologramm", (x, 1.29, z), parent, "Spin", Y, 18, "power", "block model of the ground under the station turns over the console")
    f, q = plan(holo), Form(holo)
    e, top = HALF + 0.045, 1.90
    f.frame((x - e, x + e), (z - e, z + e), (1.276, 1.286), 0.014, "glow_cyan", lv=1)
    f.frame((x - e, x + e), (z - e, z + e), (top, top + 0.008), 0.008, "glow_cyan", lv=0)
    for sx in (-1, 1):
        for sz in (-1, 1):
            f.plate(cut_rect(*sorted((x + sx * (e - 0.002), x + sx * (e - 0.007))), *sorted((z + sz * (e - 0.002), z + sz * (e - 0.007)))), 1.28, top + 0.004, "glow_cyan")
    for k in (-1, 0, 1):                    # spars that carry the lowest layer
        f.span((x - e + 0.005, x + e - 0.005), (z + k * 0.12 - 0.004, z + k * 0.12 + 0.004), (1.278, 1.284), "glow_cyan")
    below, y = holo, FOOT
    for i, (color, ores) in enumerate(LAYERS):
        thick = THICK
        m = moving(r, f"Schicht{i}", (x, y, z), below, "Slide", Y, RISE, "progress", "layers of the block model rise one after the other as the sounding progresses", ease=2, delay=0.3)
        q = Form(m)
        slab(q, y, thick, color, 0.035 if i == len(LAYERS) - 1 else 0.0, lv=1)
        for n, ore in enumerate(ores):
            for k in range(3):
                t = 2.4 * k + 1.7 * i + 3.1 * n
                side, along = (k + i + n) % 4, 0.65 * math.sin(t)
                u, v = ((along, 1.0), (1.0, along), (along, -1.0), (-1.0, along))[side]
                q.box((x + u * HALF * 0.92, y + thick / 2 + ground(u, v), z + v * HALF * 0.92), (0.05, 0.024, 0.05), ore, (0, 0, 14), lv=0)
        if i == len(LAYERS) - 1:            # the station itself on the surface
            g0 = y + thick + ground(0.3, -0.2)
            q.span((x + 0.03, x + 0.085), (g0 - 0.01, g0 + 0.03), (z - 0.065, z - 0.01), "safety")
            q.span((x + 0.053, x + 0.062), (g0 + 0.02, g0 + 0.075), (z - 0.042, z - 0.033), "hull")
        below, y = m, y + thick + GAP
    scan = moving(r, "Scanrahmen", (x, 1.60, z), holo, "Slide", Z, HALF + 0.02, "reach", "scan frame travels through the block model in step with the probe", ease=3)
    g = front(scan, z)
    g.frame((x - HALF - 0.032, x + HALF + 0.032), (1.294, 1.885), (-0.005, 0.005), 0.012, "glow_mint", lv=0)
