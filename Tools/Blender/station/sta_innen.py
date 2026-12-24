"""Orbital station, what all rooms share: floor, wall and ceiling lining, light bands, racks, door frames, cable bundles, signs."""
import math

from mathutils import Vector

import station_layout as L
from station_kit import Pen, X, Y, Z, bone_frame, dice, end_pen, room_pen, trs, wall_pen

WALL = 0.06
DW, DH = L.DOOR_W / 2, L.DOOR_H


def section(hw, h, ch, low=-0.02):
    """Outline of the inner space, counter-clockwise."""
    return [(-hw, low), (hw, low), (hw, h - ch), (hw - ch, h), (-(hw - ch), h), (-hw, h - ch)]


def cross_wall(q, hw, h, ch, w, door=True, back=1):
    """Wall across a room at w, `back` = side its thickness lies on; with or without the door."""
    w0, w1 = sorted((w, w + back * WALL))
    if not door:
        q.plate(section(hw, h, ch), w0, w1, "st_shell", 0.0, lv=1)
        return
    a = DW + 0.03
    for s in (-1, 1):
        side = [(s * a, -0.02), (s * hw, -0.02), (s * hw, h - ch)] + ([(s * (hw - ch), h)] if ch else []) + [(s * a, h)]
        q.plate(side, w0, w1, "st_shell", 0.0, lv=1)
    q.span((-a, a), (DH + 0.03, h), (w0 + 0.004, w1 - 0.004), "st_shell", 0.0, lv=1)


def lining(q, hw, h, ch, a, b, floor_step=1.2, cols=4):
    """Floor with plates, side walls, sloped edges and ceiling of a room between a and b."""
    q.span((-hw - WALL + 0.01, hw + WALL - 0.01), (-0.16, -0.035), (a - 0.04, b + 0.04), "st_floor_dark", 0.0, lv=1)
    n = max(1, round((b - a) / floor_step))
    dw, du = (b - a) / n, 2 * hw / cols
    if q.lod == 0:
        for i in range(n):
            for k in range(cols):
                edge = k in (0, cols - 1)
                q.span((-hw + du * k + 0.006, -hw + du * (k + 1) - 0.006), (-0.06, 0.0), (a + dw * i + 0.006, a + dw * (i + 1) - 0.006),
                       "st_floor" if edge else "st_floor_light", 0.006)
    else:
        q.span((-hw, hw), (-0.06, 0.0), (a, b), "st_floor_light", 0.0, lv=1)
    vw = h - ch
    for s in (-1, 1):
        q.span((s * hw, s * (hw + WALL)), (-0.10, vw + 0.01), (a - 0.05, b + 0.05), "st_shell", 0.0, lv=1)
        if ch:
            q.plate([(s * hw, vw - 0.012), (s * (hw - ch - 0.012), h), (s * (hw - ch + 0.03), h + 0.06), (s * (hw + 0.05), vw + 0.03)], a - 0.05, b + 0.05, "st_white", 0.0, lv=1)
    q.span((-(hw - ch), hw - ch), (h, h + WALL), (a - 0.05, b + 0.05), "st_shell", 0.0, lv=1)


def slope_pen(q, hw, h, ch, s):
    """Frame on the sloped ceiling edge: x along w, y up the slope, z into the room."""
    k = math.sqrt(0.5)
    up, out = Vector((-s * k, k, 0)), Vector((-s * k, -k, 0))
    return q.sub(bone_frame((s * (hw - ch / 2), h - ch / 2, 0), up.cross(out), up, out))


def light_bands(q, hw, h, ch, a, b, step=1.45, gaps=()):
    """Glowing strips in white troughs along both sloped edges, hand rails below them."""
    n = max(1, round((b - a) / step))
    d = (b - a) / n
    for s in (-1, 1):
        f = slope_pen(q, hw, h, ch, s)
        along = 1 if (f.turn @ Vector(X)).dot(q.turn @ Vector(Z)) > 0 else -1
        for i in range(n):
            m = along * (a + d * (i + 0.5))
            half = d / 2 - 0.05
            f.box((m, 0.03, 0.02), (2 * half, 0.34, 0.07), "st_white", bevel=0.012, lv=1)
            f.box((m, 0.03, 0.058), (2 * half - 0.12, 0.17, 0.022), "glow_panel", bevel=0.0, lv=1)
            for e in (-1, 1):
                f.box((m, 0.03 + e * 0.105, 0.065), (2 * half - 0.08, 0.02, 0.05), "st_shade", bevel=0.0, lv=0)
                f.box((m + e * (half - 0.03), 0.03, 0.068), (0.03, 0.24, 0.045), "st_shade", bevel=0.0, lv=0)
            f.box((m + half + 0.05, 0.03, 0.02), (0.05, 0.40, 0.09), "st_seam", bevel=0.0, lv=0)
            if i % 2 == 0:
                f.handle((m - half + 0.2, -0.27, 0.0), (m + half - 0.2, -0.27, 0.0), (0, -0.02, 0.075), 0.017, "st_orange" if i % 4 == 2 else "st_metal")


def ceiling(q, hw, h, ch, a, b, key, step=1.45, keep=()):
    """Panels, vents, a duct and cable bundles under the ceiling; keep = (w0, w1) stretches that stay empty."""
    n = max(1, round((b - a) / step))
    d = (b - a) / n
    half = hw - ch
    rnd = dice("ceiling", key)
    f = q.sub(bone_frame((0, h, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)))         # x across, y along w, z down
    for i in range(n):
        w0, w1 = a + d * i, a + d * (i + 1)
        if any(w1 > k0 and w0 < k1 for k0, k1 in keep):
            f.panel((-half, half), (w0, w1), (-0.02, 0.022), "st_white", bevel=0.008, lv=0)
            continue
        f.panel((-half, -0.36), (w0, w1), (-0.02, 0.028), "st_white", bevel=0.008, rivets=True, lv=0)
        if rnd.random() < 0.5:
            f.louvre((-0.34, 0.34), (w0 + 0.06, w1 - 0.06), (0.0, 0.055), 14, "st_shade", "st_white", "st_black")
        else:
            f.panel((-0.35, 0.35), (w0, w1), (-0.02, 0.040), "st_shell", bevel=0.01, lv=0)
            f.ring((0, (w0 + w1) / 2, 0.03), Z, 0.17, 0.24, 0.0, 0.05, "st_shade", 24, 0.01, lv=0)
            f.tube((0, (w0 + w1) / 2, 0.035), (0, (w0 + w1) / 2, 0.052), 0.172, "st_black", 20, chamfer=0, lv=0)
            for k in range(5):
                f.box((0, (w0 + w1) / 2 - 0.12 + 0.06 * k, 0.062), (0.33 if k == 2 else 0.29 if k in (1, 3) else 0.22, 0.018, 0.018), "st_seam", bevel=0.0, lv=0)
        f.panel((0.36, half), (w0, w1), (-0.02, 0.028), "st_white", bevel=0.008, rivets=True, lv=0)
    if q.lod or any(keep):
        return
    # duct with rings and a cable bundle in clamps
    u = half - 0.14
    f.tube((u, a, 0.13), (u, b, 0.13), 0.075, "st_cloth", 12, chamfer=0, lv=0)
    m = int((b - a) / 0.45)
    for i in range(m):
        f.ring((u, a + (b - a) * (i + 0.5) / m, 0.13), Y, 0.07, 0.084, -0.012, 0.012, "st_shade", 10, 0.0, lv=0)
    bundle(f, [(-u, a, 0.07), (-u, b, 0.07)], key)


def bundle(f, points, key, count=5, r=0.017, clamp=0.9):
    """Cables side by side along a straight line of the frame (local z = away from the surface), held by clamps."""
    if f.lod or f.inside and f.lod == 2:
        return
    rnd = dice("bundle", key)
    a, b = Vector(points[0]), Vector(points[-1])
    d = (b - a).normalized()
    side = d.cross(Vector(Z)).normalized()
    for k in range(count):
        o = side * ((k - (count - 1) / 2) * r * 2.35) + Vector((0, 0, rnd.uniform(-0.005, 0.009)))
        c = ("st_black", "st_dark", "st_orange", "st_seam", "st_mint", "st_white")[(k + rnd.randrange(6)) % 6]
        m = max(2, int((b - a).length / 1.1))
        path = [a + o + (b - a) * i / m + side * rnd.uniform(-0.006, 0.006) * (0 < i < m) for i in range(m + 1)]
        f.rail(path, r, c, 0.2, 5)
    m = max(1, int((b - a).length / clamp))
    w = count * r * 2.35 + 0.03
    for i in range(m):
        c = a + (b - a) * (i + 0.5) / m
        s = side * w
        size = (abs(s.x) + 0.05 * abs(d.x), abs(s.y) + 0.05 * abs(d.y), 0.075)
        f.box(tuple(c + Vector((0, 0, -0.005))), size, "st_shade", bevel=0.0, lv=0)


# ------------------------------------------------------------------ racks: frame x along the wall, y up, z into the room
def rack(f, wide, high, kind, key, deep=L.RACK):
    """One wall rack of the given kind, standing on the floor."""
    rnd = dice("rack", key)
    hw = wide / 2 - 0.012
    f.span((-hw + 0.03, hw - 0.03), (-0.03, 0.10), (-0.02, deep - 0.09), "st_dark", 0.0, lv=0)
    f.span((-hw, hw), (0.10, high), (-0.02, deep - 0.03), "st_white", 0.012, lv=1)
    if f.lod:
        return
    z = deep - 0.03
    for s in (-1, 1):                                       # corner posts with rail holes
        f.span((s * (hw - 0.045), s * hw), (0.105, high - 0.006), (z - 0.02, deep), "st_shade", 0.0)
        for k in range(4):
            f.box((s * (hw - 0.022), 0.3 + k * (high - 0.5) / 3, deep), (0.018, 0.05, 0.012), "st_dark", bevel=0)
    iw = hw - 0.055
    lo, hi = 0.13, high - 0.03
    {"drawers": _drawers, "bags": _bags, "instruments": _instruments, "locker": _locker, "vent": _vent, "power": _power, "plants": _plants}[kind](f, rnd, iw, lo, hi, z)


def _drawers(f, rnd, iw, lo, hi, z):
    y = lo
    while y < hi - 0.12:
        h = min(rnd.choice((0.20, 0.28, 0.28, 0.40)), hi - y)
        if hi - y - h < 0.12:
            h = hi - y
        parts = 2 if rnd.random() < 0.35 else 1
        for k in range(parts):
            a = -iw + 2 * iw / parts * k
            b = a + 2 * iw / parts
            f.span((a + 0.008, b - 0.008), (y + 0.008, y + h - 0.008), (z - 0.01, z + 0.022), "st_shell" if rnd.random() < 0.3 else "st_white", 0.008)
            m, g = (a + b) / 2, min(0.16, (b - a) * 0.28)
            f.handle((m - g, y + h * 0.5, z + 0.022), (m + g, y + h * 0.5, z + 0.022), (0, 0, 0.045), 0.011, "st_metal")
            f.box((a + 0.09, y + h - 0.05, z + 0.022), (0.10, 0.035, 0.012), rnd.choice(("st_mint", "st_orange", "st_shade", "st_shade")), bevel=0)
            f.box((b - 0.05, y + h * 0.5, z + 0.022), (0.035, 0.06, 0.018), "st_dark", bevel=0)
        y += h


def _bags(f, rnd, iw, lo, hi, z):
    f.span((-iw, iw), (lo, hi), (z - 0.01, z + 0.006), "st_shade", 0.0)
    n = max(3, round((hi - lo) / 0.52))
    h = (hi - lo) / n
    for i in range(n):
        y = lo + h * i
        color = rnd.choice(("st_cloth", "st_white", "st_cloth", "st_shell"))
        out = rnd.uniform(0.035, 0.055)
        f.box((0, y + h / 2, z + out / 2), (2 * iw - 0.05, h - 0.05, out + 0.05), color, bevel=0.022, seg=2)
        for s in (-1, 1):                                   # straps over the bag, buckle, label
            f.box((s * iw * 0.52, y + h / 2, z + out + 0.026), (0.045, h - 0.03, 0.012), "st_dark", bevel=0)
            f.box((s * iw * 0.52, y + h * 0.42, z + out + 0.034), (0.07, 0.05, 0.014), "st_seam", bevel=0)
        f.box((0, y + h * 0.62, z + out + 0.026), (0.20, 0.10, 0.008), "st_white" if color != "st_white" else "st_shade", bevel=0)
        f.box((-0.045, y + h * 0.62, z + out + 0.031), (0.07, 0.05, 0.008), rnd.choice(("st_orange", "st_mint")), bevel=0)


def screen(f, x, y, w, h, z, key, glow="glow_screen", tilt=0):
    """Display: dark glass in a frame, bars and lines of light."""
    rnd = dice("screen", key)
    g = f.sub(trs((x, y, z), (tilt, 0, 0)))
    g.box((0, 0, 0.0), (w, h, 0.05), "st_dark", bevel=0.01, lv=1)
    g.box((0, 0, 0.024), (w - 0.05, h - 0.05, 0.012), "st_screen", bevel=0, lv=1)
    if f.lod:
        return
    a, b, t = -w / 2 + 0.05, w / 2 - 0.05, h / 2 - 0.05
    g.box(((a + b) / 2, t - 0.012, 0.0325), (b - a, 0.016, 0.006), glow, bevel=0)
    rows = max(2, int((h - 0.14) / 0.045))
    mid = a + (b - a) * rnd.uniform(0.42, 0.6)
    for i in range(rows):
        y0 = t - 0.055 - i * 0.045
        e = a + (mid - a - 0.03) * rnd.uniform(0.35, 1.0)
        g.box(((a + e) / 2, y0, 0.0325), (e - a, 0.014, 0.006), "glow_orange" if rnd.random() < 0.12 else glow, bevel=0)
    bars = max(3, int((b - mid) / 0.05))
    foot = -h / 2 + 0.05
    for i in range(bars):
        k = foot + (t - 0.05 - foot) * rnd.uniform(0.2, 0.95)
        u = mid + (b - mid) * (i + 0.5) / bars
        g.box((u, (foot + k) / 2, 0.0325), (0.026, k - foot, 0.006), "glow_mint", bevel=0)


def _keys(f, rnd, x, y, z, cols, rows, step=0.045):
    for i in range(cols):
        for j in range(rows):
            f.box((x + step * (i - (cols - 1) / 2), y + step * (j - (rows - 1) / 2), z), (step * 0.68, step * 0.68, 0.022),
                  rnd.choice(("st_shade", "st_shade", "st_white", "st_dark", "st_mint", "st_orange")), bevel=0)


def _instruments(f, rnd, iw, lo, hi, z):
    blocks = [(lo, lo + 0.42), (lo + 0.42, lo + 0.80), (lo + 0.80, lo + 1.15), (lo + 1.15, min(hi, lo + 1.72)), (min(hi, lo + 1.72), hi)]
    for i, (a, b) in enumerate(blocks):
        if b - a < 0.1:
            continue
        f.span((-iw + 0.006, iw - 0.006), (a + 0.007, b - 0.007), (z - 0.01, z + 0.018), "st_shell" if i % 2 else "st_white", 0.007)
    c = z + 0.018
    f.louvre((-iw + 0.08, iw - 0.08), (lo + 0.07, lo + 0.35), (c - 0.012, c + 0.03), 7, "st_seam", "st_shade", "st_black")
    for k in range(4):                                      # plugs with hoses between them
        x = -iw + 0.14 + k * (2 * iw - 0.28) / 3
        f.tube((x, lo + 0.70, c - 0.01), (x, lo + 0.70, c + 0.035), 0.034, "st_foil", 8, chamfer=0)
        f.tube((x, lo + 0.52, c - 0.01), (x, lo + 0.52, c + 0.03), 0.026, "st_metal", 8, chamfer=0)
    for k, col in ((0, "st_black"), (1, "st_orange"), (2, "st_black")):
        x0, x1 = (-iw + 0.14 + q * (2 * iw - 0.28) / 3 for q in (k, k + 1))
        f.rail([(x0, lo + 0.70, c + 0.02), (x0, lo + 0.70, c + 0.09), (x0, lo + 0.60, c + 0.10), (x1, lo + 0.60, c + 0.10), (x1, lo + 0.52, c + 0.08), (x1, lo + 0.52, c + 0.015)], 0.014, col, 0.05, 5)
    _keys(f, rnd, -iw * 0.45, lo + 0.975, c + 0.004, 6, 5)
    for k in range(3):
        x = iw * 0.2 + k * 0.13
        f.tube((x, lo + 1.03, c - 0.005), (x, lo + 1.03, c + 0.03), 0.036, "st_dark", 10, chamfer=0)
        f.box((x, lo + 1.045, c + 0.03), (0.010, 0.03, 0.012), "st_white", bevel=0)
        f.box((x, lo + 0.91, c), (0.05, 0.02, 0.012), rnd.choice(("glow_mint", "glow_orange", "glow_mint")), bevel=0)
    if blocks[3][1] - blocks[3][0] > 0.35:
        screen(f, 0, (blocks[3][0] + blocks[3][1]) / 2, 2 * iw - 0.10, blocks[3][1] - blocks[3][0] - 0.08, c + 0.015, rnd.random())


def _locker(f, rnd, iw, lo, hi, z):
    f.span((-iw + 0.004, iw - 0.004), (lo, hi), (z - 0.01, z + 0.008), "st_seam", 0.0)
    f.plate([(-iw + 0.09, lo + 0.03), (iw - 0.09, lo + 0.03), (iw - 0.03, lo + 0.09), (iw - 0.03, hi - 0.09), (iw - 0.09, hi - 0.03),
             (-iw + 0.09, hi - 0.03), (-iw + 0.03, hi - 0.09), (-iw + 0.03, lo + 0.09)], z - 0.005, z + 0.034, "st_white", 0.012)
    f.plate([(-iw + 0.17, lo + 0.14), (iw - 0.17, lo + 0.14), (iw - 0.12, lo + 0.19), (iw - 0.12, lo + 0.75), (-iw + 0.12, lo + 0.75), (-iw + 0.12, lo + 0.19)],
            z + 0.02, z + 0.044, "st_shell", 0.008)
    m = (lo + hi) / 2
    f.box((iw - 0.12, m, z + 0.036), (0.10, 0.30, 0.03), "st_shade", bevel=0)
    f.handle((iw - 0.12, m - 0.10, z + 0.05), (iw - 0.12, m + 0.10, z + 0.05), (0, 0, 0.04), 0.013, "st_orange")
    for y in (lo + 0.25, m, hi - 0.25):
        f.tube((-iw + 0.03, y - 0.06, z + 0.03), (-iw + 0.03, y + 0.06, z + 0.03), 0.018, "st_seam", 8, chamfer=0)
    f.hazard((0, hi - 0.24, z + 0.040), (0.44, 0.08, 0.02), 5, (0, 0, 0), "st_dark", "st_orange", 0)
    f.text(f"{rnd.randrange(10, 99)}", 0.13, "st_seam", 0.004, 0.004, (-iw * 0.45, hi - 0.45, z + 0.034))


def _vent(f, rnd, iw, lo, hi, z):
    m = lo + (hi - lo) * 0.42
    f.louvre((-iw + 0.02, iw - 0.02), (lo + 0.02, m - 0.02), (z - 0.012, z + 0.045), 12, "st_shade", "st_white", "st_black")
    f.span((-iw + 0.006, iw - 0.006), (m, hi), (z - 0.01, z + 0.018), "st_white", 0.007)
    c = (0, (m + hi) / 2 + 0.08, z + 0.018)
    r = min(iw * 0.62, 0.34)
    f.ring(c, Z, r, r + 0.06, -0.01, 0.055, "st_shade", 28, 0.01)
    f.tube((c[0], c[1], z + 0.012), (c[0], c[1], z + 0.024), r + 0.005, "st_black", 24, chamfer=0)
    for k in range(3):
        a = math.radians(60 * k + 15)
        d = Vector((math.cos(a), math.sin(a), 0)) * (r + 0.02)
        f.rail([Vector(c) + Vector((0, 0, 0.032)) - d, Vector(c) + Vector((0, 0, 0.032)) + d], 0.011, "st_metal", 0, 5)
    for q in (0.42, 0.74):
        f.ring((c[0], c[1], c[2] + 0.032), Z, r * q, r * q + 0.018, -0.009, 0.009, "st_metal", 20, 0.0)
    f.box((0, m + 0.10, z + 0.018), (0.36, 0.07, 0.014), "st_mint", bevel=0)


def _power(f, rnd, iw, lo, hi, z):
    """Gold wrapped batteries behind a cage, breakers above."""
    f.span((-iw + 0.004, iw - 0.004), (lo, hi), (z - 0.01, z + 0.008), "st_shade", 0.0)
    for i in range(3):
        y = lo + 0.05 + i * 0.36
        f.box((0, y + 0.15, z + 0.018), (2 * iw - 0.10, 0.30, 0.07), "st_foil", bevel=0.014)
        for s in (-1, 1):
            f.tube((s * iw * 0.55, y + 0.15, z + 0.045), (s * iw * 0.55, y + 0.15, z + 0.075), 0.04, "st_dark", 8, chamfer=0)
        f.box((0, y + 0.15, z + 0.055), (0.16, 0.07, 0.01), "st_white", bevel=0)
    top = lo + 1.17
    f.span((-iw + 0.03, iw - 0.03), (top, hi - 0.03), (z - 0.005, z + 0.03), "st_white", 0.01)
    rows = max(1, int((hi - top - 0.2) / 0.17))
    for j in range(rows):
        for i in range(5):
            x = (i - 2) * (iw * 0.36)
            y = top + 0.13 + j * 0.17
            f.box((x, y, z + 0.032), (0.075, 0.12, 0.014), "st_dark", bevel=0)
            f.box((x, y + (0.022 if rnd.random() < 0.7 else -0.022), z + 0.045), (0.035, 0.045, 0.026), rnd.choice(("st_white", "st_white", "st_orange")), bevel=0)


def _plants(f, rnd, iw, lo, hi, z):
    """Small garden: trays with leaves under a mint light."""
    f.span((-iw, iw), (lo, hi), (z - 0.01, z + 0.006), "st_dark", 0.0)
    n = 4
    h = (hi - lo) / n
    for i in range(n):
        y = lo + h * i
        f.box((0, y + 0.06, z + 0.025), (2 * iw - 0.02, 0.10, 0.12), "st_white", bevel=0.012)
        f.box((0, y + h - 0.02, z + 0.02), (2 * iw - 0.02, 0.05, 0.10), "st_shell", bevel=0)
        f.box((0, y + h - 0.05, z + 0.02), (2 * iw - 0.12, 0.016, 0.05), "glow_mint", bevel=0)
        for k in range(6):
            x = -iw + 0.16 + k * (2 * iw - 0.32) / 5 + rnd.uniform(-0.02, 0.02)
            tall = rnd.uniform(0.10, max(0.12, h - 0.24))
            for a in (-26, 0, 26):
                d = Vector((math.sin(math.radians(a)), math.cos(math.radians(a)), 0))
                b = Vector((x, y + 0.09, z + 0.03 + a * 0.0006))
                m, t = b + d * tall * 0.55, b + d * tall
                w = Vector((d.y, -d.x, 0)) * 0.032
                f.loft([[b - w * 0.3, b + w * 0.3, b + w * 0.3 + Vector((0, 0, 0.01)), b - w * 0.3 + Vector((0, 0, 0.01))],
                        [m - w, m + w, m + w + Vector((0, 0, 0.022)), m - w + Vector((0, 0, 0.022))],
                        [t - w * 0.2, t + w * 0.2, t + w * 0.2 + Vector((0, 0, 0.012)), t - w * 0.2 + Vector((0, 0, 0.012))]], "leaf", 0.0)


# ------------------------------------------------------------------ doors and signs: frame on the wall, z into the room
def door_frame(f, glow="glow_mint", accent="st_mint"):
    """Heavy frame round a door opening, light line, handles; the opening itself stays 1.8 x 2.5 m."""
    a, out = DW + 0.006, DW + 0.13
    top = DH + 0.006
    for s in (-1, 1):
        f.span((s * a, s * out), (0.0, top), (-0.03, 0.065), "st_shade", 0.012, lv=1)
        f.plate([(s * (out - 0.004), 0.004), (s * (out + 0.055), 0.004), (s * (out + 0.055), DH - 0.05), (s * (out - 0.004), DH + 0.006)], -0.02, 0.035, "st_dark", 0.0, lv=0)
        f.box((s * (a + 0.055), 1.25, 0.066), (0.022, 1.9, 0.012), glow, bevel=0, lv=0)
        f.box((s * (a + 0.062), 0.16, 0.070), (0.085, 0.22, 0.018), accent, bevel=0, lv=0)
    f.span((-out, out), (top - 0.001, DH + 0.10), (-0.03, 0.07), "st_shade", 0.012, lv=1)
    f.box((0, DH + 0.05, 0.070), (1.5, 0.022, 0.014), glow, bevel=0, lv=0)


def tunnel(q, a, b):
    """Lined passage between two rooms (frame of the room behind it)."""
    a, b = a - 0.012, b + 0.012
    q.span((-DW - 0.10, DW + 0.10), (-0.165, -0.032), (a, b), "st_floor_dark", 0.0, lv=1)
    n = 3 if q.lod == 0 else 1
    for i in range(n):
        q.span((-DW, DW), (-0.055, 0.0), (a + (b - a) * i / n + 0.005, a + (b - a) * (i + 1) / n - 0.005), "st_floor", 0.006, lv=1)
    for s in (-1, 1):
        q.span((s * DW, s * (DW + 0.09)), (-0.12, DH + 0.05), (a, b), "st_white", 0.0, lv=1)
        if q.lod == 0:
            for i in range(4):                                  # ribs of the bellows, let into the wall
                w = a + 0.22 + i * (b - a - 0.44) / 3
                q.span((s * (DW - 0.004), s * (DW + 0.02)), (0.02, DH - 0.02), (w - 0.035, w + 0.035), "st_shade", 0.0)
    q.span((-DW, DW), (DH, DH + 0.09), (a, b), "st_white", 0.0, lv=1)
    q.box((0, DH - 0.004, (a + b) / 2), (0.5, 0.02, (b - a) * 0.7), "glow_panel", bevel=0, lv=0)


def sign_plate(f, wide=1.75, accent="st_mint"):
    """Dark plate the game writes the name of the room on; its middle = the sign anchor."""
    y = L.SIGN_Y
    f.box((0, y, 0.012), (wide, 0.27, 0.05), "st_shade", bevel=0.01, lv=1)
    f.box((0, y, 0.033), (wide - 0.05, 0.22, 0.02), "st_screen", bevel=0, lv=1)
    for s in (-1, 1):
        f.box((s * (wide / 2 + 0.035), y, 0.015), (0.05, 0.27, 0.05), accent, bevel=0, lv=0)


def room_shell(r, p, room, key, end="wall", keep=(), cols=4):
    """Everything of a room that is the same everywhere. end = wall | open (the caller builds the far wall)."""
    q = room_pen(p, room)
    a, b = room.a, room.b
    lining(q, room.half, room.high, room.chamfer, a, b, cols=cols)
    cross_wall(q, room.half, room.high, room.chamfer, a, True, -1)
    if end == "wall":
        cross_wall(q, room.half, room.high, room.chamfer, b, False, 1)
    light_bands(q, room.half, room.high, room.chamfer, a + 0.03, b - 0.03)
    ceiling(q, room.half, room.high, room.chamfer, a + 0.02, b - 0.02, key, keep=keep)
    f = end_pen(p, room, a, False)
    door_frame(f)
    # panels left and right of the door
    if p.tool.lod == 0:
        for s in (-1, 1):
            lo, hi = sorted((s * (DW + 0.20), s * (room.half - 0.02)))
            for y0, y1 in ((0.02, 0.90), (0.90, 1.75), (1.75, min(2.36, room.high - room.chamfer - 0.02))):
                f.panel((lo, hi), (y0, y1), (-0.01, 0.024), "st_white", bevel=0.008, rivets=True)
            f.handle((s * (DW + 0.30), 1.02, 0.024), (s * (DW + 0.30), 1.62, 0.024), (0, 0, 0.065), 0.018, "st_orange")
    return q


def hatch(f, y=1.25, r=0.78, accent="st_orange"):
    """Shut round hatch on a wall: collar, ribbed lid, hand wheel, dark porthole, warning stripes."""
    c = (0, y, 0)
    f.ring(c, Z, r, r + 0.15, -0.02, 0.09, "st_shade", 40, 0.015, lv=1)
    f.lathe(c, Z, [(r + 0.02, -0.01), (r + 0.02, 0.035), (r - 0.06, 0.055), (r * 0.5, 0.095), (0, 0.105)], "st_white", 40, lv=1)
    if f.lod:
        return
    for k in range(16):
        a = math.radians(22.5 * k)
        f.screw((math.cos(a) * (r + 0.075), y + math.sin(a) * (r + 0.075), 0.09), Z, 0.018, "st_seam")
    for k in range(6):
        a = math.radians(60 * k)
        d = Vector((math.cos(a), math.sin(a), 0))
        f.rail([Vector(c) + d * 0.30 + Vector((0, 0, 0.10)), Vector(c) + d * (r - 0.09) + Vector((0, 0, 0.062))], 0.028, "st_shade", 0, 6)
    f.ring(c, Z, 0.21, 0.25, 0.15, 0.19, accent, 24, 0.008)
    f.tube((0, y, 0.09), (0, y, 0.19), 0.05, "st_dark", 12)
    for k in range(3):
        a = math.radians(120 * k + 90)
        f.rail([(0, y, 0.17), (math.cos(a) * 0.23, y + math.sin(a) * 0.23, 0.17)], 0.016, accent, 0, 6)
    f.ring((0, y + 0.44, 0.06), Z, 0.085, 0.13, 0.0, 0.065, "st_seam", 18, 0.0)
    f.tube((0, y + 0.44, 0.06), (0, y + 0.44, 0.108), 0.088, "st_screen", 16, chamfer=0)
    f.hazard((0, y + r + 0.27, 0.012), (1.1, 0.12, 0.03), 9, (0, 0, 0), "st_dark", "st_orange", 0)
