"""Orbital station, outside of the pressurised part: barrels with shield plates, node with its side ports, dome of the cupola,
airlock dummy, docking ports, supply craft, tanks, hand rails and lettering."""
import math

from mathutils import Matrix, Vector

import station_layout as L
from station_kit import Pen, X, Y, Z, axis_frame, dice, room_pen, trs

NECK_R, NECK_Y = 1.78, 1.25             # round tunnel between node and room
BULK_R = 1.74                           # hole of a bulkhead: ends inside the flange of the tunnel
HULL_A = {"Upgrades": 3.68}              # where the hull of a room starts, 3.72 for the others (its inner wall stands at 4.15)
THICK = 0.10


def polar(r, deg, w=0.0):
    a = math.radians(deg)
    return (r * math.cos(a), r * math.sin(a), w)


def circle(r, n=32):
    return [(r * math.cos(2 * math.pi * k / n), r * math.sin(2 * math.pi * k / n)) for k in range(n)]


def surface(pen, r, deg, w):
    """Frame on a barrel: x along the barrel, y round it, z outwards."""
    a = math.radians(deg)
    n = Vector((math.cos(a), math.sin(a), 0))
    m = Matrix((Vector(Z), n.cross(Vector(Z)), n)).transposed().to_4x4()
    m.translation = Vector((r * n.x, r * n.y, w))
    return pen.sub(m)


def plates(h, R, w0, w1, rows, around, key, phase=0.0, skip=None, accents=()):
    """Shield plates on a barrel: rows along, `around` round it, seams between them."""
    if h.lod:
        return
    rnd = dice("plates", key)
    step, long = 360.0 / around, (w1 - w0) / rows
    gap = math.degrees(0.011 / R)
    for i in range(rows):
        a, b = w0 + long * i + 0.011, w0 + long * (i + 1) - 0.011
        k = 0
        while k < around:
            wide = 2 if rnd.random() < 0.22 and k < around - 1 else 1
            a0, a1 = phase + step * k + gap, phase + step * (k + wide) - gap
            mid = (a0 + a1) / 2 % 360
            k += wide
            if skip and skip(mid, (a + b) / 2):
                continue
            roll = rnd.random()
            color = "st_shell" if roll < 0.20 else "st_shade" if roll < 0.24 else "st_white"
            for lo, hi, w_lo, w_hi, c in accents:
                if lo < mid < hi and w_lo < (a + b) / 2 < w_hi:
                    color = c
            lift = 0.036 + 0.006 * rnd.randrange(3)
            h.sector([(R - 0.035, a), (R + lift, a), (R + lift, b), (R - 0.035, b)], a0, a1, color, (2 if around > 12 else 3) * wide, 0.010)
            if roll > 0.80 and abs(mid - 90) > 18:                     # small service hatch on the plate
                f = surface(h, R + lift, mid, (a + b) / 2)
                half = min(0.5, long * 0.42) / 2
                f.box((0, 0, 0.0), (2 * half, 0.34, 0.074), "st_shade" if color == "st_white" else "st_white", bevel=0.01)
                for sx in (-1, 1):
                    f.screw((sx * (half - 0.045), 0.11, 0.037), Z, 0.016, "st_seam")
                    f.screw((sx * (half - 0.045), -0.11, 0.037), Z, 0.016, "st_seam")


def barrel(h, R, w0, w1, r0, r1, key, rows, around, cone0=0.75, cone1=0.75, skip=None, accents=(), cap1=False):
    """Pressure hull along local z with conical ends (r0, r1 = radius where the cones end)."""
    core = "st_seam" if h.lod == 0 else "st_white"
    out = R if h.lod == 0 else R + 0.036
    if cap1:
        h.turned([(r0, w0), (out, w0 + cone0), (out, w1 - cone1), (r1, w1), (0, w1), (0, w1 - THICK), (r1 - 0.03, w1 - THICK),
                  (out - THICK, w1 - cone1 - 0.03), (out - THICK, w0 + cone0 + 0.03), (r0, w0 + THICK)], core, closed=True, lv=2)
    else:
        h.turned([(r0, w0), (out, w0 + cone0), (out, w1 - cone1), (r1, w1), (r1, w1 - THICK), (out - THICK, w1 - cone1 - 0.05),
                  (out - THICK, w0 + cone0 + 0.05), (r0, w0 + 0.16)], core, closed=True, lv=2)
    plates(h, R, w0 + cone0 + 0.10, w1 - cone1 - 0.10, rows, around, key, 7.0, skip, accents)
    # ring frames where barrel and cones meet, bands between the plate rows on the simpler level
    for w in (w0 + cone0, w1 - cone1):
        h.turned([(R - 0.06, w - 0.085), (R + 0.075, w - 0.085), (R + 0.095, w - 0.06), (R + 0.095, w + 0.06), (R + 0.075, w + 0.085), (R - 0.06, w + 0.085)],
                 "st_shade", closed=True, lv=1)
        if h.lod == 0:
            for k in range(24):
                q = polar(R + 0.094, k * 15 + 5, w)
                h.screw(q, (q[0], q[1], 0), 0.024, "st_seam")
    if h.lod == 1:
        for i in range(1, rows):
            w = w0 + cone0 + (w1 - cone1 - w0 - cone0) * i / rows
            h.turned([(R - 0.02, w - 0.02), (R + 0.045, w - 0.02), (R + 0.045, w + 0.02), (R - 0.02, w + 0.02)], "st_seam", closed=True, lv=1)
    # plates on the cones
    if h.lod == 0:
        n = around // 2
        for base, tip, end in ((w0 + cone0, w0, r0), (w1 - cone1, w1, r1)):
            s = 1 if tip > base else -1
            run, drop = abs(tip - base), R - end
            if run < 0.3 or drop < 0.3:
                continue
            for k in range(n):
                a0, a1 = 360 / n * k + 0.5, 360 / n * (k + 1) - 0.5
                f0, f1 = 0.17, 0.90
                nx, nz = run / math.hypot(run, drop), drop / math.hypot(run, drop)
                p = [(R - drop * f0, base + s * run * f0), (R - drop * f1, base + s * run * f1)]
                prof = [(p[0][0] - nx * 0.04, p[0][1] - s * nz * 0.04), (p[0][0] + nx * 0.035, p[0][1] + s * nz * 0.035),
                        (p[1][0] + nx * 0.035, p[1][1] + s * nz * 0.035), (p[1][0] - nx * 0.04, p[1][1] - s * nz * 0.04)]
                h.sector(prof, a0, a1, "st_shell" if k % 3 == 1 else "st_white", 3, 0.008)


def hull_rails(h, R, w0, w1, angles):
    """Long hand rails along the barrel in pieces of about 1.3 m."""
    if h.lod:
        return
    n = max(1, round((w1 - w0) / 2.5))
    step = (w1 - w0) / n
    for deg in angles:
        for i in range(n):
            a, b = w0 + step * i + 0.10, w0 + step * (i + 1) - 0.10
            f = surface(h, R, deg, 0)
            f.handle((a, 0, 0.0), (b, 0, 0.0), (0, 0, 0.09), 0.02, "st_orange" if i % 4 == 3 else "st_metal")
            for w in (a, b):
                f.tube((w, 0, -0.05), (w, 0, 0.03), 0.042, "st_seam", 8, chamfer=0, lv=0)


def lettering(h, words, R, w, deg, height, color, flip=1):
    """Text round a barrel: reads along the barrel, the capitals stand round the hull."""
    k = 1.0 / R

    def wrap(x, y, z):
        a = math.radians(deg) + flip * y * k
        return ((R + z) * math.cos(a), (R + z) * math.sin(a), w + flip * x)
    h.text(words, height, color, 0.082, 0.062, wrap=wrap)    # the backs lie between the plates and the inside of the hull


def neck(h, w0, w1):
    """Round tunnel with bellows and bolted flanges between the node and a room."""
    c = h.move(0, NECK_Y, 0)
    prof = [(NECK_R - 0.10, w0), (NECK_R, w0)]
    if h.lod == 0:
        n = 3
        a, b = w0 + 0.16, w1 - 0.16
        for i in range(n):
            q, d = a + (b - a) * i / n, (b - a) / n
            prof += [(NECK_R - 0.05, q + d * 0.15), (NECK_R + 0.015, q + d * 0.4), (NECK_R + 0.015, q + d * 0.65), (NECK_R - 0.05, q + d * 0.9)]
    prof += [(NECK_R, w1), (NECK_R - 0.10, w1)]
    c.turned(prof, "st_shade", 32, closed=True, lv=2)
    for w in (w0 + 0.09, w1 - 0.09):
        c.turned([(NECK_R - 0.06, w - 0.07), (NECK_R + 0.10, w - 0.07), (NECK_R + 0.12, w - 0.05), (NECK_R + 0.12, w + 0.05), (NECK_R + 0.10, w + 0.07), (NECK_R - 0.06, w + 0.07)],
                 "st_metal", 32, closed=True, lv=1)
        if h.lod == 0:
            for k in range(16):
                q = polar(NECK_R + 0.119, k * 22.5 + 7, w)
                c.screw(q, (q[0], q[1], 0), 0.022, "st_seam")


def node(p):
    """Arrival node: barrel along z whose two sides are cut open for the ports to the upgrade room and the quarters."""
    h = room_pen(p, L.TOOLS, False).move(0, L.NODE_AXIS_Y, 0)          # axes = model axes
    R, e = L.NODE_RADIUS, L.NODE_END
    core = "st_seam" if h.lod == 0 else "st_white"
    out = R if h.lod == 0 else R + 0.036
    side = 1.86                         # half length of the cut-out
    for s in (-1, 1):
        h.pierced(circle(2.22), (0, NECK_Y - L.NODE_AXIS_Y), BULK_R, *sorted((s * (e - 0.055), s * (e - 0.040))), "st_shade", 32, 2)
        prof = [(2.16, s * e), (R - 0.55, s * e), (out, s * (e - 0.55)), (out, s * side), (out - 0.12, s * side), (out - 0.12, s * (e - 0.62)),
                (R - 0.62, s * (e - 0.14)), (2.16, s * (e - 0.14))]
        h.turned(prof, core, closed=True, lv=2)
        plates(h, R, *sorted((s * (side + 0.02), s * (e - 0.60))), 1, 14, f"node{s}", 3.0)
        h.turned([(R - 0.08, s * (e - 0.60)), (R + 0.08, s * (e - 0.60)), (R + 0.08, s * (e - 0.48)), (R - 0.20, s * (e - 0.48))], "st_shade", closed=True, lv=1)
    for a0, a1 in ({0: (26.25, 153.75), 1: (30, 150), 2: (30, 150)}[h.lod], {0: (213.75, 326.25), 1: (210, 330), 2: (210, 330)}[h.lod]):
        facets = round((a1 - a0) / (7.5, 12, 20)[h.lod])           # the same facets as the rings they join
        h.sector([(out - 0.12, -side), (out, -side), (out, side), (out - 0.12, side)], a0, a1, core, facets * (1, 2, 2)[h.lod], lv=2)
        if h.lod == 0:
            m = round((a1 - a0) / 21)
            for i in range(m):
                for w0, w1 in ((-side + 0.02, -0.02), (0.02, side - 0.02)):
                    q = (a1 - a0) / m
                    if a0 > 200 and 1 <= i <= m - 2 or a0 < 200 and abs(a0 + q * (i + 0.5) - 90) < 22:
                        continue                # docking ports sit there
                    h.sector([(R - 0.035, w0), (R + 0.04, w0), (R + 0.04, w1), (R - 0.035, w1)], a0 + q * i + 0.2, a0 + q * (i + 1) - 0.2,
                             "st_shell" if (i + (w0 > 0)) % 4 == 2 else "st_white", 2, 0.010)
    # square port housings with a chamfered face, through which the doors go
    for room in (L.UPGRADES, L.QUARTERS):
        f = room_pen(p, room, False)
        lo, hi, wide = -0.74, 3.24, 2.02
        for sx in (-1, 1):
            f.plate([(sx * 1.02, lo), (sx * (wide - 0.35), lo), (sx * wide, lo + 0.35), (sx * wide, hi - 0.35), (sx * (wide - 0.35), hi), (sx * 1.02, hi)],
                    2.58, 3.42, "st_shell", 0.03, lv=2)
        f.span((-1.03, 1.03), (2.64, hi - 0.004), (2.584, 3.416), "st_shell", 0.0, lv=2)
        f.span((-1.03, 1.03), (lo + 0.004, -0.19), (2.584, 3.416), "st_shell", 0.0, lv=2)
        if f.lod == 0:
            for sx in (-1, 1):
                for v in (0.1, 1.2, 2.3):
                    f.box((sx * (wide + 0.0), v, 2.98), (0.07, 0.5, 0.22), "st_shade", bevel=0.01)
                for v in (lo + 0.22, hi - 0.22):
                    f.screw((sx * 1.55, v, 3.42), Z, 0.03, "st_seam")
        neck(f, 3.30, HULL_A.get(room.name, 3.72) + 0.20)
    for room in (L.CUPOLA, L.TOOLS):
        neck(room_pen(p, room, False), 3.10, 3.92)
    # berthing ports above and below
    port(p, Vector((0, L.NODE_AXIS_Y + R - 0.10, 0)), Y, 0.95)
    port(p, Vector((0, L.NODE_AXIS_Y - R + 0.10, 0)), (0, -1, 0), 0.95)


def port(p, base, axis, r, long=0.55):
    """Docking port: collar, ring with guide petals, latches, closed hatch with a small dark porthole."""
    f = Pen(p, axis_frame(base, axis))
    f.lathe((0, 0, 0), Z, [(0, -0.28), (r * 1.16, -0.28), (r * 1.16, long * 0.45), (r, long * 0.70), (r, long), (0, long)], "st_shell", 32, lv=2)
    f.ring((0, 0, 0), Z, r * 0.78, r * 1.06, long - 0.03, long + 0.07, "st_metal", 32, 0.012, lv=1)
    f.lathe((0, 0, 0), Z, [(r * 0.80, long - 0.02), (r * 0.80, long + 0.012), (r * 0.62, long + 0.022), (r * 0.30, long + 0.045), (0, long + 0.055)], "st_white", 32, lv=2)
    if f.lod == 0:
        f.ring((0, 0, 0), Z, r * 0.17, r * 0.25, long + 0.02, long + 0.085, "st_dark", 16)
        f.tube((0, 0, long + 0.03), (0, 0, long + 0.066), r * 0.175, "st_screen", 16)
        for k in range(12):
            a = math.radians(30 * k + 15)
            f.screw((math.cos(a) * r * 0.93, math.sin(a) * r * 0.93, long + 0.07), Z, 0.026, "st_seam")
        for k in range(3):                              # guide petals
            g = f.sub(Matrix.Rotation(math.radians(120 * k + 30), 4, 'Z'))
            g.loft([[(r * 0.80, -0.26, long + 0.05), (r * 0.88, -0.26, long + 0.05), (r * 0.88, 0.26, long + 0.05), (r * 0.80, 0.26, long + 0.05)],
                    [(r * 0.66, -0.12, long + 0.30), (r * 0.70, -0.12, long + 0.30), (r * 0.70, 0.12, long + 0.30), (r * 0.66, 0.12, long + 0.30)]], "st_metal", 0.006)
        for k in range(4):
            g = f.sub(Matrix.Rotation(math.radians(90 * k + 45), 4, 'Z'))
            g.box((r * 1.17, 0, long * 0.22), (0.10, 0.30, 0.20), "st_shade", bevel=0.012)
            g.box((r * 1.22, 0, long * 0.22), (0.05, 0.10, 0.12), "st_orange", bevel=0.0)


def dome(p):
    """Cupola: six leaning panels round a flat one, every panel with a small round window, shutters folded open outside."""
    room = L.CUPOLA
    f = room_pen(p, room, False).move(0, L.DOME_Y, room.b)
    k = 2 / math.sqrt(3)
    # collar the dome stands on
    f.turned([(L.DOME_OUT * k - 0.05, 0.17), (1.97, 0.17), (1.97, 0.35), (1.86, 0.42), (L.DOME_OUT * k + 0.02, 0.42)], "st_shade", 48, closed=True, lv=2)
    from sta_kuppel import panels
    for frame, outline, radius, ring in panels(room_pen(p, room, False)):
        thick = 0.11
        if frame.lod == 2:                              # no rooms behind the windows on this level
            frame.plate(outline, 0.0, thick, "st_shell", 0, lv=2)
            frame.tube((0, 0, thick - 0.01), (0, 0, thick + 0.02), radius, "st_screen", 12, lv=2)
            continue
        frame.pierced(outline, (0, 0), radius + 0.03, 0.0, thick, "st_shell", 36, lv=2)
        # deep frame on both sides of the opening
        frame.hoop((0, 0, 0), Z, radius, radius + 0.105, thick - 0.03, thick + 0.075, "st_metal", 36, 0.012, lv=1)
        frame.hoop((0, 0, 0), Z, radius + 0.002, radius + 0.036, -0.02, thick - 0.02, "st_dark", 36, 0.0, lv=1)
        frame.hoop((0, 0, 0), (0, 0, -1), radius - 0.001, radius + 0.095, -0.02, 0.055, "st_shade", 36, 0.012, lv=1)
        if frame.lod == 0:
            for i in range(10):
                a = math.radians(36 * i + 18)
                q = (math.cos(a) * (radius + 0.055), math.sin(a) * (radius + 0.055))
                frame.screw((*q, thick + 0.075), Z, 0.014, "st_seam")
                frame.screw((*q, -0.055), (0, 0, -1), 0.012, "st_seam")
        if ring:                                        # shutter, hinged at the outer edge, stands open
            top = min(v for _, v in outline)
            s = frame.sub(trs((0, top + 0.03, thick + 0.05), (112, 0, 0)))
            s.plate([(-0.40, 0.03), (0.40, 0.03), (0.30, 0.70), (0.14, 0.80), (-0.14, 0.80), (-0.30, 0.70)], -0.03, 0.03, "st_white", 0.012, lv=1)
            s.box((0, 0.40, 0.036), (0.42, 0.42, 0.03), "st_foil", bevel=0.01, lv=0)
            frame.tube((-0.42, top + 0.03, thick + 0.05), (0.42, top + 0.03, thick + 0.05), 0.034, "st_metal", 10, lv=0)
            for e in (-1, 1):
                frame.box((e * 0.30, top + 0.03, thick + 0.02), (0.08, 0.10, 0.10), "st_shade", bevel=0.0, lv=0)
    # ribs over the joints of the panels
    o, i = L.DOME_OUT * k, L.DOME_IN * k
    for a in range(0, 360, 60):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        f.rail([(c * (o + 0.03), s * (o + 0.03), 0.10), (c * (i + 0.02), s * (i + 0.02), L.DOME_DEPTH + 0.108)], 0.055, "st_metal", 0.0, 8, lv=1)
        c2, s2 = math.cos(math.radians(a + 60)), math.sin(math.radians(a + 60))
        f.rail([(c * i, s * i, L.DOME_DEPTH + 0.075), (c2 * i, s2 * i, L.DOME_DEPTH + 0.075)], 0.045, "st_metal", 0.0, 8, lv=1)


def airlock(p):
    """Airlock at the far end of the tool room: a dummy, both hatches are shut."""
    f = room_pen(p, L.TOOLS, False).move(0, NECK_Y, 0)
    a, b = L.TOOLS.b + 0.55, L.TOOLS.b + 4.6
    f.turned([(1.55, a - 0.45), (1.55, a), (1.95, a + 0.35), (1.95, a + 2.2), (1.35, a + 2.7), (1.35, b - 0.1), (1.25, b), (0, b), (0, a - 0.45)], "st_seam" if f.lod == 0 else "st_white", 40, lv=2)
    plates(f, 1.95, a + 0.38, a + 2.17, 2, 10, "airlock")
    plates(f, 1.35, a + 2.74, b - 0.14, 1, 8, "airlock2")
    f.ring((0, 0, b - 0.04), Z, 0.98, 1.20, 0.0, 0.14, "st_metal", 32, 0.02, lv=1)
    f.lathe((0, 0, b), Z, [(1.0, -0.01), (1.0, 0.03), (0.6, 0.08), (0, 0.10)], "st_shell", 32, lv=1)
    if f.lod == 0:
        f.ring((0, 0, b), Z, 0.17, 0.25, 0.06, 0.14, "st_dark", 16)
        f.tube((0, 0, b + 0.05), (0, 0, b + 0.115), 0.175, "st_screen", 16)
        f.ring((0, 0.55, b), Z, 0.14, 0.18, 0.12, 0.155, "st_orange", 14)
        for k in range(3):
            q = polar(0.15, 90 + 120 * k)
            f.rail([(0, 0.55, b + 0.137), (q[0], 0.55 + q[1], b + 0.137)], 0.014, "st_orange", 0, 5)
        f.tube((0, 0.55, b + 0.05), (0, 0.55, b + 0.16), 0.035, "st_dark", 8)
        for s in (-1, 1):
            f.handle((s * 1.08, -0.5, b + 0.10), (s * 1.08, 0.5, b + 0.10), (0, 0, 0.09), 0.022, "st_orange")
            f.hazard((s * 0.62, -0.72, b + 0.045), (0.5, 0.12, 0.05), 5, (0, 0, 0), "st_dark", "st_orange", 0)
        hull_rails(f, 1.986, a + 0.4, a + 2.15, (60, 120, 200, 340))
    # high pressure tanks round the narrow part
    for deg in (40, 140, 220, 320):
        q = polar(1.35 + 0.36, deg)
        c = Vector((q[0], q[1], a + 3.05))
        tank(f, c, Z, 0.30, 1.15, "st_white", "st_foil")


def tank(f, c, axis, r, long, color, belt="st_metal"):
    """Tank with round ends along `axis`, held by two straps."""
    ax = Vector(axis).normalized()
    a = Vector(c) - ax * long / 2
    steps = (15, 40, 65) if f.lod == 0 else (45,)
    prof = [(0, 0)] + [(r * math.sin(math.radians(t)), r - r * math.cos(math.radians(t))) for t in steps] + [(r, r)]
    prof += [(q, long - h) for q, h in reversed(prof)]
    f.lathe(a, ax, prof, color, 20, lv=1)
    if f.lod == 0:
        for t in (0.34, 0.66):
            f.ring(a + ax * long * t, ax, r - 0.02, r + 0.03, -0.05, 0.05, belt, 20)
        f.tube(a - ax * 0.05, a + ax * 0.06, r * 0.18, "st_dark", 8)


def quarters_end(p):
    """Docking port at the end of the quarters."""
    room = L.QUARTERS
    f = room_pen(p, room, False).move(0, L.QUARTERS.axis_y, 0)
    b = room.b + 0.55
    f.turned([(1.42, b - 0.40), (1.30, b + 0.5), (1.16, b + 1.3), (0, b + 1.3), (0, b - 0.40)], "st_dark" if f.lod else "st_foil", 36, lv=2)
    if f.lod == 0:
        for k in range(12):                             # stringers on the adapter
            a0, a1 = polar(1.40, 30 * k, b - 0.02), polar(1.18, 30 * k, b + 1.24)
            mid = polar(1.30 + 0.0, 30 * k, b + 0.5)
            f.rail([a0, mid, a1], 0.03, "st_foil_dark", 0.05, 5)
    c = L.place(room, 0, L.QUARTERS.axis_y, b + 1.25)
    port(p, Vector(c), room.out, 0.92, long=0.5)


def supply(p):
    """Unmanned supply craft docked at the end of the upgrade room: barrel, engine section, two round solar fans."""
    room = L.UPGRADES
    f = room_pen(p, room, False).move(0, L.UPGRADES.axis_y, 0)
    a = room.b + 1.0
    f.turned([(1.25, a - 0.45), (1.25, a + 0.25), (0, a + 0.25), (0, a - 0.45)], "st_shade", 36, lv=2)
    for w in (a - 0.02, a + 0.17):
        f.turned([(1.20, w - 0.05), (1.37, w - 0.05), (1.37, w + 0.05), (1.20, w + 0.05)], "st_metal", 36, closed=True, lv=0)
    s = a + 0.20
    f.turned([(1.15, s), (1.62, s + 0.5), (1.62, s + 2.9), (1.30, s + 3.15), (0, s + 3.15), (0, s)], "st_seam" if f.lod == 0 else "st_white", 40, lv=2)
    plates(f, 1.62, s + 0.52, s + 2.88, 2, 10, "supply")
    f.turned([(1.25, s + 3.10), (1.42, s + 3.16), (1.42, s + 4.0), (1.15, s + 4.15), (0, s + 4.15), (0, s + 3.10)], "st_foil", 36, lv=2)
    f.lathe((0, 0, s + 4.10), Z, [(0.20, 0), (0.26, 0.10), (0.42, 0.55), (0.38, 0.55), (0.22, 0.12), (0, 0.10)], "st_dark", 20, lv=1)
    if f.lod == 0:
        for k in range(8):
            f.sector([(1.40, s + 3.22), (1.455, s + 3.22), (1.455, s + 3.94), (1.40, s + 3.94)], 45 * k + 3, 45 * k + 42, ("st_foil", "st_foil_dark")[k % 2], 3, 0.01)
        for k in range(4):
            q = polar(1.05, 90 * k + 45, s + 4.10)
            f.lathe(q, Z, [(0.06, 0), (0.12, 0.22), (0.10, 0.22), (0, 0.05)], "st_dark", 10)
    for e in (-1, 1):
        c = Vector((0, e * 3.35, s + 3.58))
        f.tube((0, e * 1.35, s + 3.58), (0, e * 2.0, s + 3.58), 0.07, "st_metal", 8, lv=2)
        f.tube(c - Vector((0, 0, 0.02)), c + Vector((0, 0, 0.02)), 1.50, "st_solar", 24, chamfer=0, lv=2)
        if f.lod == 0:
            f.ring(c, Z, 1.44, 1.53, -0.035, 0.035, "st_metal", 40)
            for k in range(12):
                q = polar(1.46, 30 * k)
                f.rail([c + Vector(q) * 0.09, c + Vector(q)], 0.028, "st_solar_line", 0, 4)
            f.tube(c - Vector((0, 0, 0.06)), c + Vector((0, 0, 0.06)), 0.16, "st_shade", 12)


def tanks(p):
    """Foil wrapped ball tanks beside the tool room and long tanks under the quarters, each on struts that reach into the hull."""
    h = room_pen(p, L.TOOLS, False).move(0, L.TOOLS.axis_y, 0)
    R = L.TOOLS.radius
    for deg in (200, 340):
        for w in (13.2, 15.4):
            n = Vector(polar(1, deg))
            c = n * (R + 0.95) + Vector((0, 0, w))
            r = 0.72
            steps = 8 if h.lod == 0 else 5 if h.lod == 1 else 4
            h.lathe(c - Vector((0, r, 0)), Y, [(r * math.sin(math.pi * i / steps) if 0 < i < steps else 0, r - r * math.cos(math.pi * i / steps)) for i in range(steps + 1)],
                    "st_foil", 24, lv=1)
            if h.lod == 0:
                h.ring(c, Y, r - 0.03, r + 0.035, -0.06, 0.06, "st_foil_dark", 28)
                h.ring(c, Z, r - 0.05, r + 0.03, -0.035, 0.035, "st_metal", 28)
            for dw in (-0.55, 0.55):
                for da in (-9, 9):
                    foot = Vector(polar(R - 0.02, deg + da, w + dw * 1.25))
                    h.tube(foot, c + (foot - c).normalized() * (r - 0.06), 0.035, "st_metal", 6, chamfer=0, lv=1)
        # manifold
        h.rail([Vector(polar(R + 0.12, deg + 12, 12.0)), Vector(polar(R + 0.12, deg + 12, 16.4))], 0.045, "st_metal", 0, 8)
        for w in (12.2, 14.3, 16.2):
            f = surface(h, R, deg + 12, w)
            f.box((0, 0, 0.07), (0.10, 0.16, 0.20), "st_seam", bevel=0)
    f = room_pen(p, L.QUARTERS, False).move(0, L.QUARTERS.axis_y, 0)
    R = L.QUARTERS.radius
    for deg in (236, 304):
        n = Vector(polar(1, deg))
        for w in (6.9, 10.6):
            c = n * (R + 0.62) + Vector((0, 0, w))
            tank(f, c, Z, 0.46, 3.0, "st_white", "st_orange" if deg == 236 else "st_mint")
            for dw in (-0.8, 0.8):
                g = surface(f, R, deg, w + dw)
                g.box((0, 0, 0.09), (0.16, 0.5, 0.42), "st_shade", bevel=0.02, lv=1)


def fittings(p):
    """What makes a hull busy: rails, antennas, floodlights, cable runs, vents, small foil boxes."""
    for room, angles in ((L.TOOLS, (30, 62, 118, 150)), (L.QUARTERS, (28, 60, 120, 152)), (L.CUPOLA, (35, 145)), (L.UPGRADES, (40, 75, 105, 140))):
        h = room_pen(p, room, False).move(0, room.axis_y, 0)
        a, b = room.a + 0.10, room.b - 0.35
        hull_rails(h, room.radius + 0.036, a, b, angles)
        if h.lod:
            continue
        rnd, used = dice("fittings2", room.name), []
        for i in range(max(3, int((b - a) * 1.1))):
            deg, w = rnd.choice([12, 48, 90, 132, 168, 15, 165]) + rnd.uniform(-5, 5), rnd.uniform(a + 0.4, b - 0.4)
            f = surface(h, room.radius + 0.02, deg, w)
            kind = rnd.randrange(4)
            if room is L.TOOLS and 7.3 < w < 10.7:
                continue                        # feet of the truss
            if room in (L.TOOLS, L.UPGRADES) and min(abs(deg - 9), abs(deg - 170)) < 14 and 7.6 < w < 15.9:
                continue                        # lettering
            if any(abs(w - v) < 0.95 and abs(deg - d) * room.radius < 60 for d, v in used):
                continue                        # another one sits there
            used.append((deg, w))
            if kind == 0:
                f.box((0, 0, 0.13), (0.5, 0.38, 0.28), "st_foil", bevel=0.03)
                f.box((0, 0, 0.28), (0.34, 0.24, 0.05), "st_white", bevel=0)
            elif kind == 1:
                f.box((0, 0, 0.09), (0.62, 0.44, 0.20), "st_shell", bevel=0.02)
                f.louvre((-0.26, 0.26), (-0.17, 0.17), (0.185, 0.24), 5, "st_seam", "st_shade", "st_dark")
            elif kind == 2:
                f.tube((0, 0, 0), (0, 0, 0.12), 0.09, "st_shade", 10)
                f.tube((0, 0, 0.10), (0, 0, 1.0), 0.016, "st_metal", 6, chamfer=0)
                f.tube((0, 0, 0.98), (0, 0, 1.05), 0.034, "st_orange", 6, chamfer=0)
            else:
                f.box((0, 0, 0.10), (0.12, 0.26, 0.22), "st_seam", bevel=0)
                f.tube((-0.10, 0, 0.26), (0.10, 0, 0.26), 0.11, "st_dark", 12)
                f.tube((0.095, 0, 0.26), (0.108, 0, 0.26), 0.085, "glow_panel", 12, chamfer=0)
        for deg in (90 - 9, 90 + 9):                    # cable run on the back of every room
            f = surface(h, room.radius + 0.036, deg, 0)
            f.span((a + 0.1, b - 0.1), (-0.07, 0.07), (-0.01, 0.055), "st_shade", 0.0)
            for k in range(int((b - a) / 0.8)):
                f.box((a + 0.45 + k * 0.8, 0, 0.055), (0.06, 0.20, 0.05), "st_seam", bevel=0)


def hull(r, p):
    """All of the outside except truss, wings and radiators."""
    node(p)
    for room, rows, around in ((L.CUPOLA, 4, 14), (L.TOOLS, 9, 14), (L.UPGRADES, 6, 18), (L.QUARTERS, 7, 14)):
        h = room_pen(p, room, False).move(0, room.axis_y, 0)
        start, r0 = HULL_A.get(room.name, 3.72), 1.90 + room.axis_y - NECK_Y
        end, r1, cone = {"Cupola": (0.36, 1.88, 0.32), "Upgrades": (1.0, 2.2, 1.0)}.get(room.name, (0.72, 1.50, 0.75))
        h.pierced(circle(r0 + 0.08), (0, NECK_Y - room.axis_y), BULK_R, start + 0.060, start + 0.075, "st_shade", 32, 2)
        barrel(h, room.radius, start, room.b + end, r0, r1, room.name, rows, around, 0.38, cone, cap1=room is not L.CUPOLA)
    if p.tool.lod == 0:
        t = room_pen(p, L.TOOLS, False).move(0, L.TOOLS.axis_y, 0)
        for deg, flip in ((7, 1), (172, -1)):             # clear of the seams between the plates
            lettering(t, "PLANET HARVEST", L.TOOLS.radius, 11.70, deg, 0.62, "st_dark", flip)
            for k, c in enumerate(("st_orange", "st_mint")):
                w = 7.3 - k * 0.30
                t.sector([(3.045, w), (3.185, w), (3.185, w + 0.18), (3.045, w + 0.18)], deg - 6.5, deg + 6.5, c, 2)
        u = room_pen(p, L.UPGRADES, False).move(0, L.UPGRADES.axis_y, 0)
        for deg, flip in ((12, 1), (167, -1)):
            lettering(u, "PH-01", L.UPGRADES.radius, 9.70, deg, 0.95, "st_orange", flip)
    dome(p)
    airlock(p)
    quarters_end(p)
    supply(p)
    tanks(p)
    fittings(p)
