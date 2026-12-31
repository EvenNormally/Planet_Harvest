"""Orbital station, outside of the pressurised part: barrels with shield plates, node with its side ports, dome of the cupola,
airlock dummy, docking ports, supply craft, tanks, hand rails and lettering."""
import math

from mathutils import Matrix, Vector

import station_layout as L
from sta_innen import quilt
from station_kit import Pen, X, Y, Z, axis_frame, bone_frame, dice, room_pen, trs

NECK_R, NECK_Y = 1.78, 1.25             # round tunnel between node and room
BULK_R = 1.74                           # hole of a bulkhead: ends inside the flange of the tunnel
HULL_A = {"Upgrades": 3.68}              # where the hull of a room starts, 3.72 for the others (its inner wall stands at 4.15)
THICK = 0.10
# what stands where on the barrels, so that nothing small is drawn into it: {room: ((middle in degrees, half width in degrees, w0, w1), ...)}
RAILS = {"Tools": (30, 62, 118, 150), "Quarters": (28, 60, 120, 152), "Cupola": (35, 145), "Upgrades": (40, 75, 105, 140)}
TAKEN = {
    "Tools": tuple((d, 8.5, 7.35, 16.1) for d in (7, 172)) + tuple((d, 8.0, 6.9, 7.6) for d in (7, 172)) + tuple((d, 11, w - 0.5, w + 0.5) for d in (66.2, 113.8) for w in (7.8, 10.2))
    + tuple((d, 13, w - 1.0, w + 1.0) for d in (200, 340) for w in (13.2, 15.4)) + tuple((d, 3.5, 11.9, 16.5) for d in (212, 352)),
    "Quarters": tuple((d, 7.5, w - 1.2, w + 1.2) for d in (236, 304) for w in (6.9, 10.6)),
    "Upgrades": tuple((d, 9.0, 7.7, 11.7) for d in (12, 167)),
    "airlock": ((20, 22, 18.8, 22.0),) + tuple((d, 3.0, 18.8, 22.0) for d in (60, 120, 200, 340)),
    "supply": tuple((d, 14, 18.6, 19.5) for d in (45, 135, 225, 315)),
}
_PLACES = {}
SIDES = ((0.19, 0.20, 0.12), (0.22, 0.17), (0.09, 0.0), (0.13, 0.11), (0.065, 0.14), (0.07, 0.15))      # half widths of the fittings round the barrel, by kind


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


def apart(a, b):
    return abs((a - b + 180) % 360 - 180)


def places(room):
    """Fittings on the barrel of a room: ((degrees, w, kind), ...), none in the way of another thing."""
    if room.name not in _PLACES:
        rnd, out = dice("fittings3", room.name), []
        a, b = room.a + 0.5, room.b - 0.75
        fixed = TAKEN.get(room.name, ()) + tuple((d, 1.2, a - 1, b + 1) for d in RAILS[room.name] + (81, 99))
        k = 180 / math.pi / room.radius
        for i in range(90):
            if len(out) >= int((b - a) * 1.5):
                break
            kind = len(out) % 6
            deg, w = rnd.choice((-14, 5, 17, 50, 90, 130, 163, 175, 194)) + rnd.uniform(-7, 7) * 1.0, rnd.uniform(a, b)
            wide, long = (0.20, 0.27, 0.12, 0.15, 0.19, 0.17)[kind] * k, (0.27, 0.33, 0.12, 0.15, 0.24, 0.19)[kind]
            if any(apart(deg, d) < half + wide and w0 - long < w < w1 + long for d, half, w0, w1 in fixed):
                continue
            step = 360 / (18 if room is L.UPGRADES else 14)     # no side of a box in the plane of a joint between two plates
            if any(abs((deg + s * e * k - 7 + step / 2) % step - step / 2) < 0.4 for e in SIDES[kind] for s in (-1, 1)):
                continue
            if any(apart(deg, d) < 0.62 * k and abs(w - v) < 1.0 for d, v, _ in out):
                continue
            out.append((deg, w, kind))
        _PLACES[room.name] = tuple(out)
    return _PLACES[room.name]


def occupied(key):
    """Stretches of a barrel that carry something."""
    room = next((r for r in L.ROOMS if r.name == key), None)
    out = list(TAKEN.get(key, ()))
    if room:
        k = 180 / math.pi / room.radius
        out += [(d, 1.4, 0, 99) for d in RAILS[key]] + [(d, 2.4, 0, 99) for d in (81, 99)] + [(d, 0.30 * k, w - 0.42, w + 0.42) for d, w, _ in places(room)]
    return out


def free(taken, deg, w, half_deg, half_w):
    return not any(apart(deg, d) < half + half_deg and w0 - half_w < w < w1 + half_w for d, half, w0, w1 in taken)


def facet(h, R, a0, a1, n, i, w):
    """Frame on the i-th flat face of a sector with n of them: x along the barrel, y round it, z outwards; and half the width of the face."""
    g = (a1 - a0) / n
    half = math.radians(g / 2)
    return surface(h, R * math.cos(half), a0 + g * (i + 0.5), w), R * math.sin(half), a0 + g * (i + 0.5)


def plate_detail(h, R, a0, a1, n, a, b, taken, key, color):
    """Screws, second shield, stringers or a quilted blanket on one shield plate; only where nothing else stands."""
    rnd = dice("detail", key, round(a, 2), round(a0, 1))
    roll, w, half = rnd.random(), (a + b) / 2, (b - a) / 2
    deg = math.degrees(1 / R)
    kind = "screws" if roll < 0.52 else "shield" if roll < 0.72 else "ribs" if roll < 0.82 else "blanket" if roll < 0.92 else "none"
    if color not in ("st_white", "st_shell", "st_shade"):
        kind = "screws"
    if kind == "screws":
        for i, s in ((0, 1), (n - 1, -1)):
            f, u, m = facet(h, R, a0, a1, n, i, w)
            for e in (-1, 1):
                if e == s and free(taken, a0 + 0.07 * deg if s > 0 else a1 - 0.07 * deg, w + e * (half - 0.07), 0.05 * deg, 0.05):
                    f.screw((e * (half - 0.07), s * (u - 0.07), 0), Z, 0.027, "st_seam")
        return
    foil = rnd.random() < 0.22
    for i in range(n):
        f, u, m = facet(h, R, a0, a1, n, i, w)
        if kind == "none" or not free(taken, m, w, u * deg, half):
            continue
        x, y = half - 0.09, u - 0.045
        if kind == "shield":
            f.span((-x, x), (-y, y), (-0.012, 0.016), "st_shell" if color == "st_white" else "st_white", 0.0)
        elif kind == "ribs":
            for e in (-0.5, 0.5):
                f.box((0, e * y, 0.006), (2 * x, 0.030, 0.036), "st_shade" if color != "st_shade" else "st_seam", bevel=0)
        else:
            quilt(f, (-x, x), (-y, y), (-0.012, 0.030), 3, 1, "st_foil" if foil else "st_cloth", 0.012, 0.030)


def plates(h, R, w0, w1, rows, around, key, phase=0.0, skip=None, accents=()):
    """Shield plates on a barrel: rows along, `around` round it, seams between them."""
    if h.lod:
        return
    rnd = dice("plates", key)
    step, long = 360.0 / around, (w1 - w0) / rows
    gap = math.degrees(0.011 / R)
    taken = occupied(key)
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
            n = (2 if around > 12 else 3) * wide
            h.sector([(R - 0.035, a), (R + lift, a), (R + lift, b), (R - 0.035, b)], a0, a1, color, n, 0.010)
            if not (roll > 0.80 and free(taken, mid, (a + b) / 2, 0.19 / R * 57.3, 0.28)):
                plate_detail(h, R + lift, a0, a1, n, a, b, taken, key, color)
            else:                                                      # small service hatch on the plate
                f = surface(h, R + lift, mid, (a + b) / 2)
                half = min(0.5, long * 0.42) / 2
                f.box((0, 0, 0.0), (2 * half, 0.34, 0.074), "st_shade" if color == "st_white" else "st_white", bevel=0.01)
                for sx in (-1, 1):
                    f.screw((sx * (half - 0.045), 0.11, 0.037), Z, 0.016, "st_seam")
                    f.screw((sx * (half - 0.045), -0.11, 0.037), Z, 0.016, "st_seam")
                f.box((0, 0.0, 0.058), (0.16, 0.022, 0.018), "st_orange", bevel=0)
                for sx in (-1, 1):
                    f.box((sx * 0.066, 0.0, 0.042), (0.020, 0.018, 0.024), "st_metal", bevel=0)
                f.box((0, 0.105, 0.038), (0.12, 0.035, 0.010), "st_dark", bevel=0)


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
                 "st_band", closed=True, lv=1)
        if h.lod == 0:                                      # dark flange towards the cone, a few large bolts on the ring
            s = -1 if w == w0 + cone0 else 1
            h.turned([(R - 0.12, a) for a in sorted((w + s * 0.075, w + s * 0.125), reverse=True)] + [(R + 0.050, a) for a in sorted((w + s * 0.075, w + s * 0.125))], "st_frame", closed=True)
            for k in range(18):
                q = polar(R + 0.094, k * 20 + 5, w)
                h.screw(q, (q[0], q[1], 0), 0.036, "st_seam")
    if h.lod == 1:
        for i in range(1, rows):
            w = w0 + cone0 + (w1 - cone1 - w0 - cone0) * i / rows
            h.turned([(R - 0.02, w - 0.02), (R + 0.045, w - 0.02), (R + 0.045, w + 0.02), (R - 0.02, w + 0.02)], "st_seam", closed=True, lv=1)
        for k in range(around):                             # seams along the barrel
            f = surface(h, R, 7.0 + 360.0 / around * k, (w0 + cone0 + w1 - cone1) / 2)
            f.box((0, 0, 0.0), (w1 - cone1 - w0 - cone0 - 0.1, 0.035, 0.10), "st_seam", bevel=0, lv=1)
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
                # two screws near the ring, on the flat of the outer facets
                g = (a1 - a0) / 3
                for i in (0, 2):
                    m = math.radians(a0 + g * (i + 0.5))
                    r = R - drop * 0.24
                    c = ((r + nx * 0.035) * math.cos(math.radians(g / 2)), base + s * run * 0.24 + s * nz * 0.035)
                    d = Vector((math.cos(m) * nx, math.sin(m) * nx, s * nz))
                    h.screw((c[0] * math.cos(m), c[0] * math.sin(m), c[1]), d, 0.018, "st_seam")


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
                f.tube((w, 0, -0.05), (w, 0, 0.03), 0.042, "st_seam", 6, chamfer=0, lv=0)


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
    c.turned(prof, "st_frame", 32, closed=True, lv=2)
    for w in (w0 + 0.09, w1 - 0.09):
        c.turned([(NECK_R - 0.06, w - 0.07), (NECK_R + 0.10, w - 0.07), (NECK_R + 0.12, w - 0.05), (NECK_R + 0.12, w + 0.05), (NECK_R + 0.10, w + 0.07), (NECK_R - 0.06, w + 0.07)],
                 "st_metal", 32, closed=True, lv=1)
        if h.lod == 0:
            for k in range(12):
                q = polar(NECK_R + 0.119, k * 30 + 15, w)
                c.screw(q, (q[0], q[1], 0), 0.032, "st_dark")


def leads(p, room, w0, w1):
    """Hoses from the node to the room round the tunnel, a plug at both ends."""
    c = room_pen(p, room, False).move(0, NECK_Y, 0)
    if c.lod:
        return
    for i, deg in enumerate((38, 47, 133, 142, 218, 227, 313, 322)[:8 if room is L.UPGRADES else 4]):       # below, the hull of the other rooms starts too close
        a, b = Vector(polar(2.03, deg, w0)), Vector(polar(2.03, deg, w1))
        sag = Vector(polar(0.035, deg + (90 if i % 2 else -90)))
        e = Vector((0, 0, 0.03))
        c.rail([a + e, a.lerp(b, 0.35) + sag, a.lerp(b, 0.65) + sag, b - e], 0.034, ("st_dark", "st_foil", "st_seam", "st_orange")[(i + (i // 4)) % 4], 0.06, 6)
        for q, d in ((a, 1), (b, -1)):
            c.tube(q - Vector((0, 0, 0.024 * d)), q + Vector((0, 0, 0.07 * d)), 0.055, "st_metal", 8, chamfer=0)


def quad(f, tint="st_frame"):
    """Four thrusters in a cross on a small block (z = away from the surface)."""
    f.box((0, 0, 0.05), (0.40, 0.40, 0.16), tint, bevel=0.02, lv=1)
    f.box((0, 0, 0.20), (0.22, 0.22, 0.20), "st_white", bevel=0, lv=1)
    if f.lod:
        return
    for k in range(4):
        d = Vector((math.cos(math.pi / 2 * k), math.sin(math.pi / 2 * k), 0))
        f.lathe(d * 0.10 + Vector((0, 0, 0.21)), d, [(0.035, 0), (0.045, 0.03), (0.080, 0.15), (0.068, 0.15), (0, 0.04)], "st_soot", 12)
        e = Vector((math.cos(math.pi / 2 * k + math.pi / 4), math.sin(math.pi / 2 * k + math.pi / 4), 0))
        f.screw(e * 0.235 + Vector((0, 0, 0.13)), Z, 0.018, "st_seam")
    f.box((0, 0, 0.302), (0.10, 0.03, 0.012), "st_orange", bevel=0)


def beacon(f, glow, r=0.05):
    """Position light: socket and dome."""
    f.tube((0, 0, -0.03), (0, 0, 0.05), r * 1.5, "st_dark", 10, chamfer=0, lv=1)
    f.lathe((0, 0, 0.04), Z, [(r, 0), (r, r * 0.7), (r * 0.7, r * 1.4), (0, r * 1.7)], glow, 10, lv=1)


def foot_rest(f):
    """Foot restraint for work outside: post, plate, two loops."""
    f.tube((0, 0, 0.0), (0, 0, 0.17), 0.030, "st_metal", 8, chamfer=0)
    f.tube((0, 0, -0.04), (0, 0, 0.025), 0.065, "st_seam", 8, chamfer=0)
    f.box((0, 0, 0.18), (0.36, 0.28, 0.022), "st_shade", bevel=0)
    for e in (-1, 1):
        f.rail([(e * 0.09 - 0.055, -0.03, 0.185), (e * 0.09 - 0.055, -0.03, 0.255), (e * 0.09 + 0.055, -0.03, 0.255), (e * 0.09 + 0.055, -0.03, 0.185)], 0.011, "st_orange", 0.03, 5)
        f.box((e * 0.09, 0.115, 0.200), (0.10, 0.020, 0.030), "st_dark", bevel=0)


def side_hatch(f, r=0.56):
    """Small round hatch for work outside, on a barrel."""
    f.lathe((0, 0, 0), Z, [(r + 0.12, -0.24), (r + 0.12, 0.06), (r + 0.07, 0.11), (r, 0.11), (r, 0.05), (0, 0.05)], "st_shade", 28, lv=1)
    f.lathe((0, 0, 0), Z, [(r - 0.025, 0.03), (r - 0.025, 0.085), (r * 0.5, 0.125), (0, 0.135)], "st_white", 28, lv=1)
    if f.lod:
        return
    for k in range(12):
        a = math.radians(30 * k)
        f.screw((math.cos(a) * (r + 0.035), math.sin(a) * (r + 0.035), 0.11), Z, 0.018, "st_seam")
    f.ring((0, 0, 0), Z, 0.13, 0.16, 0.165, 0.195, "st_orange", 16)
    f.tube((0, 0, 0.11), (0, 0, 0.195), 0.032, "st_dark", 8, chamfer=0)
    for k in range(3):
        q = polar(0.145, 120 * k + 90, 0.18)
        f.rail([(0, 0, 0.18), q], 0.011, "st_orange", 0, 5)
    for e in (-1, 1):
        f.handle((e * 0.34, -0.16, 0.115), (e * 0.34, 0.16, 0.115), (0, 0, 0.06), 0.014, "st_metal")
    f.box((0, -0.33, 0.112), (0.34, 0.08, 0.03), "st_hazard", bevel=0)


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
        h.turned([(R - 0.08, s * (e - 0.60)), (R + 0.08, s * (e - 0.60)), (R + 0.08, s * (e - 0.48)), (R - 0.20, s * (e - 0.48))], "st_frame", closed=True, lv=1)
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
                    plate_detail(h, R + 0.04, a0 + q * i + 0.2, a0 + q * (i + 1) - 0.2, 2, w0, w1, [(d, 21, -1.4, 1.4) for d in (90, 270)], "node", "st_white")
    # square port housings with a chamfered face, through which the doors go
    for room in (L.UPGRADES, L.QUARTERS):
        f = room_pen(p, room, False)
        lo, hi, wide = -0.74, 3.24, 2.02
        for sx in (-1, 1):
            face = [(sx * 1.02, lo), (sx * (wide - 0.35), lo), (sx * wide, lo + 0.35), (sx * wide, hi - 0.35), (sx * (wide - 0.35), hi), (sx * 1.02, hi)]
            if f.lod == 2:
                f.plate(face, 2.58, 3.42, "st_shell", 0.03, lv=2)
                continue
            f.plate(face, 2.58, 2.655, "st_shell", 0.0, lv=1)       # hollow between the two faces: the cassette of the sliding door stands there
            f.plate(face, 2.845, 3.42, "st_shell", 0.03, lv=1)
            for v0, v1 in ((lo + 0.012, -0.13), (2.50, hi - 0.012)):
                f.span(sorted((sx * 1.024, sx * (wide - 0.362))), (v0, v1), (2.62, 2.88), "st_shell", 0.0, lv=1)
            f.span(sorted((sx * 1.93, sx * (wide - 0.012))), (lo + 0.366, hi - 0.366), (2.625, 2.875), "st_shell", 0.0, lv=1)
            for v, e in ((lo, 1), (hi, -1)):                        # the two sloped corners
                f.plate([(sx * (wide - 0.40), v + e * 0.018), (sx * (wide - 0.356), v + e * 0.018), (sx * (wide - 0.018), v + e * 0.356), (sx * (wide - 0.018), v + e * 0.40),
                         (sx * (wide - 0.07), v + e * 0.40), (sx * (wide - 0.40), v + e * 0.07)], 2.63, 2.87, "st_shell", 0.0, lv=1)
        f.span((-1.03, 1.03), (2.64, hi - 0.004), (2.584, 3.416), "st_shell", 0.0, lv=2)
        f.span((-1.03, 1.03), (lo + 0.004, -0.19), (2.584, 3.416), "st_shell", 0.0, lv=2)
        if f.lod == 0:
            for sx in (-1, 1):
                for v in (0.1, 1.2, 2.3):
                    f.box((sx * (wide + 0.0), v, 2.98), (0.07, 0.5, 0.22), "st_shade", bevel=0.01)
                for v in (lo + 0.22, hi - 0.22):
                    f.screw((sx * 1.55, v, 3.42), Z, 0.03, "st_seam")
            for sx in (-1, 1):                              # covers and rails on the face round the tunnel, blankets on roof and belly
                for v0, v1 in ((lo + 0.42, 0.55), (0.62, 1.88), (1.95, hi - 0.42)):
                    f.span((sx * (wide - 0.015), sx * (wide + 0.022)), (v0, v1), (2.62, 2.84), "st_white", 0.0)
                for i in range(2):
                    g = f.sub(trs((sx * (0.55 + 0.0), hi, 2.83 + 0.34 * i), (-90, 0, 0)))
                    quilt(g, (-0.46, 0.46), (-0.15, 0.15), (-0.02, 0.032), 3, 1, "st_cloth", 0.014, 0.030)
                f.handle((sx * (wide - 0.12), 0.75, 3.42), (sx * (wide - 0.12), 1.75, 3.42), (0, 0, 0.075), 0.018, "st_orange")
        neck(f, 3.30, HULL_A.get(room.name, 3.72) + 0.20)
        leads(p, room, 3.41, HULL_A.get(room.name, 3.72) + 0.066)
    for room in (L.CUPOLA, L.TOOLS):
        neck(room_pen(p, room, False), 3.10, 3.92)
        leads(p, room, 3.150, 3.72 + 0.070)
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
            for e in (-0.11, 0.11):
                g.screw((r * 1.17 + 0.05, e, long * 0.22), X, 0.016, "st_seam")
        for k in range(4):                              # hand rails, plugs and lamps between the latches
            g = f.sub(Matrix.Rotation(math.radians(90 * k), 4, 'Z'))
            foot = math.sqrt((r * 1.16) ** 2 - 0.2 ** 2) - 0.012
            g.handle((foot, -0.2, long * 0.18), (foot, 0.2, long * 0.18), (0.085, 0, 0), 0.016, "st_orange" if k % 2 else "st_metal")
            g.tube((r * 0.93, 0, long + 0.05), (r * 0.93, 0, long + 0.10), 0.036, "st_dark", 8, chamfer=0)
            g.tube((r * 0.93, 0, long + 0.09), (r * 0.93, 0, long + 0.112), 0.024, ("glow_mint", "glow_orange")[k % 2], 8, chamfer=0)
            g.tube((r * 0.46, 0, long + 0.02), (r * 0.46, 0, long + 0.065), 0.045, "st_seam", 8, chamfer=0)
            g.tube((r * 0.46, 0, long + 0.06), (r * 0.46, 0, long + 0.080), 0.026, "st_foil", 6, chamfer=0)
        f.box((0, 0, long + 0.067), (r * 0.24, 0.016, 0.008), "st_white", bevel=0)       # cross to aim at
        f.box((0, 0, long + 0.070), (0.016, r * 0.24, 0.008), "st_white", bevel=0)
        for k in range(6):
            a = math.radians(60 * k + 30)
            f.screw((math.cos(a) * r * 0.70, math.sin(a) * r * 0.70, long + 0.017), Z, 0.020, "st_seam")


def dome(p):
    """Cupola: six leaning panes round a large flat one, every pane in a frame of its own (the shutters: see shutters())."""
    room = L.CUPOLA
    f = room_pen(p, room, False).move(0, L.DOME_Y, room.b)
    k = 2 / math.sqrt(3)
    if f.lod == 0:
        for a in range(0, 360, 20):                 # bolts and four hand rails on the collar
            q = polar(1.915, a + 10)
            f.screw((q[0], q[1], 0.385), (q[0] * 0.5, q[1] * 0.5, 1.9), 0.020, "st_seam")
    # collar the dome stands on
    f.turned([(L.DOME_OUT * k - 0.05, 0.17), (1.97, 0.17), (1.97, 0.35), (1.86, 0.42), (L.DOME_OUT * k + 0.02, 0.42)], "st_frame", 48, closed=True, lv=2)
    from sta_kuppel import HOLE, LINING, REVEAL, along, inset, panels
    for frame, outline, glass, _ in panels(room_pen(p, room, False)):
        thick = 0.11
        if frame.lod == 2:                              # no rooms behind the panes on this level
            frame.plate(outline, 0.0, thick, "st_shell", 0, lv=2)
            frame.plate(glass, thick - 0.01, thick + 0.02, "st_screen", 0, lv=2)
            continue
        frame.pierced(outline, (0, 0), inset(glass, -HOLE), LINING + 0.002, thick, "st_shell", lv=2)        # lining and sleeves: sta_kuppel.dome_inside
        frame.pierced(inset(glass, -0.062), (0, 0), inset(glass, -REVEAL[0]), thick - 0.03, thick + 0.06, "st_frame", lv=1, bevel=0.008)
        if frame.lod == 0:
            for u, v in along(inset(glass, -0.038), 0.34):
                frame.screw((u, v, thick + 0.06), Z, 0.018, "st_seam")
    # ribs over the joints of the panels
    o, i = L.DOME_OUT * k, L.DOME_IN * k
    for a in range(0, 360, 60):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        f.rail([(c * (o + 0.03), s * (o + 0.03), 0.10), (c * (i + 0.02), s * (i + 0.02), L.DOME_DEPTH + 0.108)], 0.055, "st_frame", 0.0, 8, lv=1)
        c2, s2 = math.cos(math.radians(a + 60)), math.sin(math.radians(a + 60))
        f.rail([(c * i, s * i, L.DOME_DEPTH + 0.075), (c2 * i, s2 * i, L.DOME_DEPTH + 0.075)], 0.045, "st_frame", 0.0, 8, lv=1)
        f.tube((c * i, s * i, L.DOME_DEPTH + 0.02), (c * i, s * i, L.DOME_DEPTH + 0.155), 0.078, "st_shade", 10, chamfer=0, lv=0)     # caps on the corners
        if f.lod == 0:
            f.screw((c * i, s * i, L.DOME_DEPTH + 0.155), Z, 0.034, "st_seam")


def shutters(r, p):
    """Shutters of the cupola: six leaves hinged on the collar and a cover for the middle pane that folds on the upper leaf. They rest
    open; shut they lie as a flat lid over the whole dome. Numbers as the windows. The anchor on the free edge of a leaf looks where
    the leaf points when it is shut: angle and hinge axis follow from it."""
    room = L.CUPOLA
    f = room_pen(p, room, False).move(0, L.DOME_Y, room.b)
    (ap0, w0), (ap1, w1) = L.SHUTTER_HINGE, L.SHUTTER_SEAM
    lift, k = math.radians(L.SHUTTER_OPEN), 1 / math.sqrt(3)
    long = math.hypot(ap0 - ap1, w1 - w0)                       # from the hinge to the seam round the middle cover
    out = Vector((0, 0, 1))
    leaves = {}

    def leaf(name, edge, at, parent, shut, turn, reach, hint):
        """Pen of a leaf: x = hinge, y = along the open leaf, z = the side that looks to space when it is shut."""
        axis = along.cross(shut).normalized()
        face = along.cross(axis)
        m = r.moving(name, tuple(f.at(at)), parent, "Turn", tuple(round(c, 6) + 0.0 for c in f.turn @ axis), turn, "shutter", hint)
        r.anchor(edge, tuple(f.at(at + along * reach)), m, tuple(f.turn @ shut))
        return m, Pen(m, f.m @ bone_frame(at, along.cross(face), along, face), False)

    for i in range(6):
        a = math.radians(30 + 60 * i)
        radial = Vector((math.cos(a), math.sin(a), 0))
        hinge = radial * ap0 + out * w0
        along = radial * math.cos(lift) + out * math.sin(lift)
        shut = (radial * (ap1 - ap0) + out * (w1 - w0)).normalized()
        n = i + 2
        turn = math.degrees(along.angle(shut))
        m, q = leaf(f"ST_Shutter_{n:02d}", f"ST_ShutterEdge_{n:02d}", hinge, None, shut, turn, long, "shuts the pane of the same number")
        leaves[n] = (m, along, hinge)
        cos = (ap0 - ap1) / long

        def half(y, gap=0.012):
            return (ap0 - y * cos) * k - gap
        y0, y1 = 0.055, long - 0.010
        q.plate([(-half(y0), y0), (half(y0), y0), (half(y1), y1), (-half(y1), y1)], -0.020, 0.020, "st_white", 0.006, lv=1)
        t = f.sub(bone_frame(hinge, radial.cross(out), radial, out))
        if q.lod:
            continue
        q.plate([(-half(0.10) + 0.05, 0.10), (half(0.10) - 0.05, 0.10), (half(0.16) - 0.05, 0.16), (-half(0.16) + 0.05, 0.16)], 0.014, 0.026, "st_hazard", 0.0, lv=0)
        q.plate([(-half(0.30) + 0.12, 0.30), (half(0.30) - 0.12, 0.30), (half(y1 - 0.08) - 0.10, y1 - 0.08), (-half(y1 - 0.08) + 0.10, y1 - 0.08)], 0.014, 0.034, "st_shell", 0.006, lv=0)
        for e in (-1, 1):                                       # stiffeners inside, knuckles and straps
            q.beam_box((e * 0.30, 0.02, -0.030), (e * 0.24, y1 - 0.05, -0.030), 0.040, "st_frame", 0)
            q.box((e * 0.30, 0.055, 0.0), (0.084, 0.09, 0.060), "st_frame", bevel=0, lv=0)
            q.tube((e * 0.25, 0, 0), (e * 0.35, 0, 0), 0.034, "st_frame", 10, chamfer=0, lv=0)
            q.screw((e * half(0.22) - e * 0.06, 0.22, 0.020), Z, 0.016, "st_seam")
            q.screw((e * half(y1) - e * 0.05, y1 - 0.045, 0.020), Z, 0.016, "st_seam")
            for x in (0.215, 0.385):                            # brackets on the collar
                t.span((e * x - 0.022, e * x + 0.022), (-0.030, 0.030), (L.COLLAR_W - w0 - 0.01, 0.030), "st_shade", 0.0, lv=0)
        t.tube((-0.42, 0, 0), (0.42, 0, 0), 0.016, "st_metal", 8, chamfer=0, lv=0)
        t.tube((0.42, 0, 0), (0.56, 0, 0), 0.034, "st_dark", 10, chamfer=0, lv=0)                       # motor
        t.span((0.45, 0.53), (-0.026, 0.026), (L.COLLAR_W - w0 - 0.01, 0.0), "st_shade", 0.0, lv=0)
        t.tube((0.56, 0, 0), (0.575, 0, 0), 0.022, "st_orange", 8, chamfer=0, lv=0)
    # cover of the middle pane, folded straight out on the upper leaf
    m, along, hinge = leaves[3]
    radial = Vector((0, 1, 0))
    seat = hinge + along * long
    shut = (radial * (ap1 - ap0) + out * (w1 - w0)).normalized()
    fold = (-radial).angle(shut)
    down = Matrix.Rotation(fold, 3, along.cross(shut).normalized()) @ along                   # where the cover points against the upper leaf when all is shut
    m, q = leaf("ST_Shutter_01", "ST_ShutterEdge_01", seat, m, down, math.degrees(fold), 2 * ap1 - 0.012, "folds over the middle pane")
    c, corner = ap1, [(math.cos(math.radians(60 * j)), math.sin(math.radians(60 * j))) for j in range(6)]

    def hexa(apothem):
        return [(x * apothem * 2 * k, c + y * apothem * 2 * k) for x, y in corner]
    q.plate(hexa(ap1 - 0.012), -0.020, 0.020, "st_white", 0.006, lv=1)
    if q.lod == 0:
        q.pierced(hexa(ap1 - 0.09), (0, c), hexa(ap1 - 0.15), 0.014, 0.026, "st_hazard", 0, lv=0)
        q.plate(hexa(ap1 - 0.28), 0.014, 0.034, "st_shell", 0.006, lv=0)
        for e in (-1, 1):
            q.beam_box((e * 0.24, 0.03, -0.030), (e * 0.24, 2 * c - 0.05, -0.030), 0.040, "st_frame", 0)
            q.tube((e * 0.17, 0, 0), (e * 0.29, 0, 0), 0.026, "st_frame", 8, chamfer=0, lv=0)
        q.beam_box((-0.70, c, -0.022), (0.70, c, -0.022), 0.030, "st_frame", 0)
        q.tube((-0.36, 0, 0), (0.36, 0, 0), 0.013, "st_metal", 8, chamfer=0, lv=0)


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
            f.box((s * 0.62, -0.72, b + 0.045), (0.5, 0.12, 0.05), "st_hazard", bevel=0)
        hull_rails(f, 1.986, a + 0.4, a + 2.15, (60, 120, 200, 340))
        for deg, w in ((90, a + 1.27), (270, a + 1.27)):
            foot_rest(surface(f, 1.95, deg, w))
        for deg, glow in ((78, "glow_mint"), (258, "glow_orange")):
            beacon(surface(f, 1.35, deg, b - 0.30), glow)
    side_hatch(surface(f, 1.95, 20, a + 1.27))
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
        e = a + ax * long
        f.tube(e - ax * 0.05, e + ax * 0.09, r * 0.16, "st_metal", 8, chamfer=0)
        f.tube(e + ax * 0.03, e + ax * 0.06, r * 0.26, "st_orange", 8, chamfer=0)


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
        for w, r in ((b + 0.24, 1.348), (b + 0.72, 1.262)):                # belts across the stringers
            f.hoop((0, 0, w), Z, r - 0.03, r + 0.055, -0.03, 0.03, "st_metal", 36)
        for deg, glow in ((45, "glow_mint"), (225, "glow_orange")):
            beacon(surface(f, 1.23, deg, b + 0.98), glow)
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
    f.lathe((0, 0, s + 4.10), Z, [(0.20, 0), (0.26, 0.10), (0.42, 0.55), (0.38, 0.55), (0.22, 0.12), (0, 0.10)], "st_soot", 20, lv=1)
    if f.lod == 0:
        for k in range(8):
            f.sector([(1.40, s + 3.22), (1.455, s + 3.22), (1.455, s + 3.94), (1.40, s + 3.94)], 45 * k + 3, 45 * k + 42, ("st_foil", "st_foil_dark")[k % 2], 3, 0.01)
        for k in range(4):
            q = polar(1.05, 90 * k + 45, s + 4.10)
            f.lathe(q, Z, [(0.06, 0), (0.12, 0.22), (0.10, 0.22), (0, 0.05)], "st_soot", 10)
        for deg in (45, 135, 225, 315):
            quad(surface(f, 1.63, deg, s + 2.45))
        f.hoop((0, 0, s + 3.07), Z, 1.30, 1.44, -0.03, 0.05, "st_metal", 40)
    for e in (-1, 1):
        c = Vector((0, e * 3.35, s + 3.58))
        f.tube((0, e * 1.35, s + 3.58), (0, e * 2.0, s + 3.58), 0.07, "st_metal", 8, lv=2)
        f.tube(c - Vector((0, 0, 0.02)), c + Vector((0, 0, 0.02)), 1.50, "st_solar", 24, chamfer=0, lv=2)
        if f.lod == 0:
            f.ring(c, Z, 1.44, 1.53, -0.035, 0.035, "st_metal", 40)
            for k in range(12):
                q = polar(1.46, 30 * k)
                f.rail([c + Vector(q) * 0.09, c + Vector(q)], 0.028, "st_solar_line", 0, 4)
            for r in (0.62, 1.05):
                f.hoop(c, Z, r, r + 0.018, -0.0245, 0.0245, "st_solar_line", 24)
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
    for room in L.ROOMS:
        angles = RAILS[room.name]
        h = room_pen(p, room, False).move(0, room.axis_y, 0)
        a, b = room.a + 0.10, room.b - 0.35
        hull_rails(h, room.radius + 0.036, a, b, angles)
        if h.lod:
            continue
        for deg, w, kind in places(room):
            f = surface(h, room.radius + 0.02, deg, w)
            if kind == 0:
                f.box((0, 0, 0.13), (0.5, 0.38, 0.28), "st_foil", bevel=0.03)
                f.box((0, 0, 0.28), (0.34, 0.24, 0.05), "st_white", bevel=0)
                for e in (-1, 1):
                    f.box((e * 0.215, 0, 0.13), (0.030, 0.40, 0.30), "st_foil_dark", bevel=0)
                    f.screw((e * 0.13, 0, 0.305), Z, 0.018, "st_seam")
            elif kind == 1:
                f.box((0, 0, 0.09), (0.62, 0.44, 0.20), "st_shell", bevel=0.02)
                f.louvre((-0.26, 0.26), (-0.17, 0.17), (0.185, 0.24), 5, "st_seam", "st_shade", "st_dark")
            elif kind == 2:
                f.tube((0, 0, 0), (0, 0, 0.12), 0.09, "st_shade", 10)
                f.tube((0, 0, 0.10), (0, 0, 1.0), 0.016, "st_metal", 6, chamfer=0)
                f.tube((0, 0, 0.98), (0, 0, 1.05), 0.034, "st_orange", 6, chamfer=0)
                for t in (0.35, 0.62):                      # cross elements of the antenna
                    f.box((0, 0, t), (0.30 - 0.15 * (t > 0.5), 0.014, 0.014), "st_metal", bevel=0)
            elif kind == 4:
                foot_rest(f)
            elif kind == 5:                                 # flat antenna on a bracket
                f.box((0, 0, 0.05), (0.14, 0.14, 0.14), "st_seam", bevel=0)
                f.box((0, 0, 0.145), (0.36, 0.30, 0.060), "st_shade", bevel=0)
                quilt(f, (-0.16, 0.16), (-0.13, 0.13), (0.170, 0.190), 3, 2, "st_white", 0.010, 0.012)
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
