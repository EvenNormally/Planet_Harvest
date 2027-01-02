"""Orbital station, outside of the pressurised part: barrels with a few large shield plates, node with its side ports, dome of the
cupola, airlock dummy, docking ports, supply craft, tanks, one hand rail and one hatch per room, lettering.

The hull is calm on purpose: the game draws an ink line along every step and edge, so rivets, scratches and small panels are left to the
surface texture and only what has a purpose stands out of the plates."""
import math

from mathutils import Matrix, Vector

import station_layout as L
from station_kit import Pen, Y, Z, axis_frame, bone_frame, dice, room_pen

NECK_R, NECK_Y = 1.78, 1.25             # round tunnel between node and room
BULK_R = 1.74                           # hole of a bulkhead: ends inside the flange of the tunnel
HULL_A = {"Upgrades": 3.68}              # where the hull of a room starts, 3.72 for the others (its inner wall stands at 4.15)
THICK = 0.10
LIFT = 0.036                            # upper face of the shield plates over the radius of a barrel
SHELLS = {                              # shield plates of a room: (rows along, plates round, degrees of a seam)
    "Cupola": (2, 6, 30.0), "Tools": (4, 6, 30.0), "Upgrades": (3, 8, 22.5), "Quarters": (3, 6, 30.0)}
RAIL = {"Tools": 45, "Upgrades": 45, "Quarters": 135, "Cupola": 135}                # hand rail of a room: the way from the airlock over the hull
HATCH = {"Tools": (8, 5.60), "Upgrades": (12, 13.20), "Quarters": (172, 9.11), "Cupola": (172, 5.67)}     # maintenance hatch of a room: (degrees, w)
ENDS = {"Cupola": (0.40, 1.88, 0.31), "Upgrades": (1.0, 2.2, 0.93), "Tools": (0.72, 1.50, 0.75), "Quarters": (0.72, 1.50, 0.75)}    # how far the hull goes on behind a room, radius there, length of its cone
ROWS = {r.name: (HULL_A.get(r.name, 3.72) + 0.48, r.b + ENDS[r.name][0] - ENDS[r.name][2] - 0.10) for r in L.ROOMS}     # where the plates of a room start and end
ROUND = 72                              # facets round the barrel of a room
PORT_HALF = 22.0                        # half width in degrees of the bays of the node in which the docking ports stand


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


def plates(h, R, w0, w1, rows, around, key, phase=0.0, n=48):
    """Shield plates on a barrel: rows along, `around` round it, all equally high, clean seams between them. The simpler level draws the
    same seams as flat strips on its smooth barrel (n = segments of that barrel)."""
    if h.lod == 2:
        return
    step, long = 360.0 / around, (w1 - w0) / rows
    if h.lod == 1:
        for i in range(1, rows):
            w = w0 + long * i
            h.turned([(R - 0.02, w - 0.02), (R + 0.045, w - 0.02), (R + 0.045, w + 0.02), (R - 0.02, w + 0.02)], "st_seam", n, closed=True, lv=1)
        for k in range(around):
            seam(h, R, phase + step * k, w0, w1)
        return
    rnd = dice("plates", key)
    gap = math.degrees(0.012 / R)
    for i in range(rows):
        for k in range(around):
            shield(h, R, phase + step * k + gap, phase + step * (k + 1) - gap, w0 + long * i + 0.012, w0 + long * (i + 1) - 0.012,
                   "st_shell" if rnd.random() < 0.15 else "st_white", n)


def shield(h, R, a0, a1, w0, w1, color="st_white", n=48):
    """One shield plate, with facets as fine as those of the barrel below."""
    h.sector([(R - 0.035, w0), (R + LIFT, w0), (R + LIFT, w1), (R - 0.035, w1)], a0, a1, color, max(2, round((a1 - a0) / 360 * n)), 0.010, lv=0)


def seam(h, R, deg, w0, w1):
    """Seam along a barrel on the simpler level."""
    surface(h, R, deg, (w0 + w1) / 2).box((0, 0, 0.0), (w1 - w0, 0.035, 0.10), "st_seam", bevel=0, lv=1)


def barrel(h, R, w0, w1, r0, r1, key, cone0=0.75, cone1=0.75, cap1=False):
    """Pressure hull along local z with conical ends (r0, r1 = radius where the cones end)."""
    core = "st_seam" if h.lod == 0 else "st_white"
    out = R if h.lod == 0 else R + LIFT
    rows, around, phase = SHELLS[key]
    if cap1:
        h.turned([(r0, w0), (out, w0 + cone0), (out, w1 - cone1), (r1, w1), (0, w1), (0, w1 - THICK), (r1 - 0.03, w1 - THICK),
                  (out - THICK, w1 - cone1 - 0.03), (out - THICK, w0 + cone0 + 0.03), (r0, w0 + THICK)], core, ROUND, closed=True, lv=2)
    else:
        h.turned([(r0, w0), (out, w0 + cone0), (out, w1 - cone1), (r1, w1), (r1, w1 - THICK), (out - THICK, w1 - cone1 - 0.05),
                  (out - THICK, w0 + cone0 + 0.05), (r0, w0 + 0.16)], core, ROUND, closed=True, lv=2)
    plates(h, R, *ROWS[key], rows, around, key, phase, ROUND)
    # ring frames where barrel and cones meet, dark flange towards the cone
    for w, s in ((w0 + cone0, -1), (w1 - cone1, 1)):
        h.turned([(R - 0.06, w - 0.085), (R + 0.075, w - 0.085), (R + 0.095, w - 0.06), (R + 0.095, w + 0.06), (R + 0.075, w + 0.085), (R - 0.06, w + 0.085)],
                 "st_band", ROUND, closed=True, lv=1)
        lo, hi = sorted((w + s * 0.075, w + s * 0.125))
        h.turned([(R - 0.12, hi), (R - 0.12, lo), (R + 0.050, lo), (R + 0.050, hi)], "st_frame", ROUND, closed=True, lv=1)
    # plates on the cones, in line with those of the barrel
    if h.lod == 0:
        step = 360 / around
        for base, tip, end in ((w0 + cone0, w0, r0), (w1 - cone1, w1, r1)):
            s = 1 if tip > base else -1
            run, drop = abs(tip - base), R - end
            if run < 0.3 or drop < 0.3:
                continue
            f0, f1 = 0.17, 0.90
            nx, nz = run / math.hypot(run, drop), drop / math.hypot(run, drop)
            p = [(R - drop * f0, base + s * run * f0), (R - drop * f1, base + s * run * f1)]
            prof = [(p[0][0] - nx * 0.04, p[0][1] - s * nz * 0.04), (p[0][0] + nx * 0.035, p[0][1] + s * nz * 0.035),
                    (p[1][0] + nx * 0.035, p[1][1] + s * nz * 0.035), (p[1][0] - nx * 0.04, p[1][1] - s * nz * 0.04)]
            for k in range(around):
                h.sector(prof, phase + step * k + 0.3, phase + step * (k + 1) - 0.3, "st_white", round(step / 360 * ROUND), 0.008)


def hull_rail(h, R, deg, w0, w1, rows=1):
    """Hand rail along a barrel, one long piece per row of plates, on three posts."""
    if h.lod:
        return
    long = (w1 - w0) / rows
    f = surface(h, R, deg, 0)
    for i in range(rows):
        a, b = w0 + long * i + 0.22, w0 + long * (i + 1) - 0.22
        f.handle((a, 0, 0.0), (b, 0, 0.0), (0, 0, 0.10), 0.022, "st_metal")
        f.tube(((a + b) / 2, 0, -0.03), ((a + b) / 2, 0, 0.10), 0.020, "st_metal", 6, chamfer=0, lv=0)


def service_hatch(h, R, deg, w):
    """Maintenance hatch of a room: one cover that follows the hull, with a grab bar."""
    half = math.degrees(0.42 / R)
    h.sector([(R + 0.005, w - 0.55), (R + LIFT + 0.022, w - 0.55), (R + LIFT + 0.022, w + 0.55), (R + 0.005, w + 0.55)], deg - half, deg + half, "st_shell", 2, 0.012, lv=0)
    if h.lod == 0:
        surface(h, R + LIFT + 0.018, deg, w).handle((-0.22, 0, 0), (0.22, 0, 0), (0, 0, 0.07), 0.018, "st_metal")


def lettering(h, words, R, w, deg, height, color, flip=1):
    """Text round a barrel: reads along the barrel, the capitals stand round the hull. Flat letters on a round hull: as proud as their
    middle needs to clear the plates."""
    k = 1.0 / R
    depth = LIFT + 0.014 + R * (1 - math.cos(height / 2 * k))

    def wrap(x, y, z):
        a = math.radians(deg) + flip * y * k
        return ((R + z) * math.cos(a), (R + z) * math.sin(a), w + flip * x)
    h.text(words, height, color, depth, 0.062, wrap=wrap)    # the backs lie between the plates and the inside of the hull


def neck(h, w0, w1):
    """Round tunnel with bellows and flanges between the node and a room."""
    c = h.move(0, NECK_Y, 0)
    prof = [(NECK_R - 0.10, w0), (NECK_R, w0)]
    if h.lod == 0:
        n = 2
        a, b = w0 + 0.16, w1 - 0.16
        for i in range(n):
            q, d = a + (b - a) * i / n, (b - a) / n
            prof += [(NECK_R - 0.05, q + d * 0.15), (NECK_R + 0.015, q + d * 0.4), (NECK_R + 0.015, q + d * 0.65), (NECK_R - 0.05, q + d * 0.9)]
    prof += [(NECK_R, w1), (NECK_R - 0.10, w1)]
    c.turned(prof, "st_frame", 32, closed=True, lv=2)
    for w in (w0 + 0.09, w1 - 0.09):
        c.turned([(NECK_R - 0.06, w - 0.07), (NECK_R + 0.10, w - 0.07), (NECK_R + 0.12, w - 0.05), (NECK_R + 0.12, w + 0.05), (NECK_R + 0.10, w + 0.07), (NECK_R - 0.06, w + 0.07)],
                 "st_metal", 32, closed=True, lv=1)


def leads(p, room, w0, w1):
    """Two supply lines from the node to the room over the tunnel, a plug at both ends."""
    c = room_pen(p, room, False).move(0, NECK_Y, 0)
    if c.lod:
        return
    for i, deg in enumerate((45, 135)):
        a, b = Vector(polar(2.03, deg, w0)), Vector(polar(2.03, deg, w1))
        sag = Vector(polar(0.035, deg + (90 if i % 2 else -90)))
        e = Vector((0, 0, 0.03))
        c.rail([a + e, a.lerp(b, 0.35) + sag, a.lerp(b, 0.65) + sag, b - e], 0.042, "st_dark", 0.06, 8)
        for q, d in ((a, 1), (b, -1)):
            c.tube(q - Vector((0, 0, 0.024 * d)), q + Vector((0, 0, 0.07 * d)), 0.065, "st_metal", 10, chamfer=0)


def quad(f, tint="st_frame"):
    """Four thrusters in a cross on a small block (z = away from the surface)."""
    f.box((0, 0, 0.05), (0.40, 0.40, 0.16), tint, bevel=0.02, lv=1)
    f.box((0, 0, 0.20), (0.22, 0.22, 0.20), "st_white", bevel=0, lv=1)
    if f.lod:
        return
    for k in range(4):
        d = Vector((math.cos(math.pi / 2 * k), math.sin(math.pi / 2 * k), 0))
        f.lathe(d * 0.10 + Vector((0, 0, 0.21)), d, [(0.035, 0), (0.045, 0.03), (0.080, 0.15), (0.068, 0.15), (0, 0.04)], "st_soot", 12)


def beacon(f, glow, r=0.05):
    """Position light: socket and dome."""
    f.tube((0, 0, -0.03), (0, 0, 0.05), r * 1.5, "st_dark", 10, chamfer=0, lv=1)
    f.lathe((0, 0, 0.04), Z, [(r, 0), (r, r * 0.7), (r * 0.7, r * 1.4), (0, r * 1.7)], glow, 10, lv=1)


def side_hatch(f, r=0.56):
    """Small round hatch for work outside, on a barrel."""
    f.lathe((0, 0, 0), Z, [(r + 0.12, -0.24), (r + 0.12, 0.06), (r + 0.07, 0.11), (r, 0.11), (r, 0.05), (0, 0.05)], "st_shade", 28, lv=1)
    f.lathe((0, 0, 0), Z, [(r - 0.025, 0.03), (r - 0.025, 0.085), (r * 0.5, 0.125), (0, 0.135)], "st_white", 28, lv=1)
    if f.lod:
        return
    f.ring((0, 0, 0), Z, 0.13, 0.16, 0.165, 0.195, "st_orange", 16)
    f.tube((0, 0, 0.11), (0, 0, 0.195), 0.032, "st_dark", 8, chamfer=0)
    for k in range(3):
        q = polar(0.145, 120 * k + 90, 0.18)
        f.rail([(0, 0, 0.18), q], 0.011, "st_orange", 0, 5)
    f.box((0, -0.33, 0.112), (0.34, 0.08, 0.03), "st_hazard", bevel=0)


def node(p):
    """Arrival node: barrel along z whose two sides are cut open for the ports to the upgrade room and the quarters."""
    h = room_pen(p, L.TOOLS, False).move(0, L.NODE_AXIS_Y, 0)          # axes = model axes
    R, e = L.NODE_RADIUS, L.NODE_END
    core = "st_seam" if h.lod == 0 else "st_white"
    out = R if h.lod == 0 else R + LIFT
    side = 1.915                        # half length of the cut-out: clear of the cassettes of the doors
    for s in (-1, 1):
        h.pierced(circle(2.22), (0, NECK_Y - L.NODE_AXIS_Y), BULK_R, *sorted((s * (e - 0.055), s * (e - 0.040))), "st_shade", 32, 2)
        prof = [(2.16, s * e), (R - 0.55, s * e), (out, s * (e - 0.55)), (out, s * side), (out - 0.12, s * side), (out - 0.12, s * (e - 0.62)),
                (R - 0.62, s * (e - 0.14)), (2.16, s * (e - 0.14))]
        h.turned(prof, core, closed=True, lv=2)
        plates(h, R, *sorted((s * (side + 0.02), s * (e - 0.60))), 1, 4, f"node{s}", 45.0)       # no seam inside the port housings
        h.turned([(R - 0.08, s * (e - 0.60)), (R + 0.08, s * (e - 0.60)), (R + 0.08, s * (e - 0.48)), (R - 0.20, s * (e - 0.48))], "st_frame", closed=True, lv=1)
    for a0, a1 in ({0: (26.25, 153.75), 1: (30, 150), 2: (30, 150)}[h.lod], {0: (213.75, 326.25), 1: (210, 330), 2: (210, 330)}[h.lod]):
        facets = round((a1 - a0) / (7.5, 12, 20)[h.lod])           # the same facets as the rings they join
        h.sector([(out - 0.12, -side), (out, -side), (out, side), (out - 0.12, side)], a0, a1, core, facets * (1, 2, 2)[h.lod], lv=2)
        mid = (a0 + a1) / 2                                         # one large plate on each side of the docking port, two narrow ones before and behind it
        if h.lod == 0:
            shield(h, R, a0 + 0.2, mid - PORT_HALF - 0.2, -side + 0.02, side - 0.02)
            shield(h, R, mid + PORT_HALF + 0.2, a1 - 0.2, -side + 0.02, side - 0.02)
            for w0, w1 in ((-side + 0.02, -1.24), (1.24, side - 0.02)):
                shield(h, R, mid - PORT_HALF + 0.2, mid + PORT_HALF - 0.2, w0, w1)
        elif h.lod == 1:
            for deg in (mid - PORT_HALF, mid + PORT_HALF):
                seam(h, R, deg, -side + 0.02, side - 0.02)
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
            for v0, v1 in ((lo + 0.012, -0.13), (2.56, hi - 0.012)):
                f.span(sorted((sx * 1.024, sx * (wide - 0.362))), (v0, v1), (2.62, 2.88), "st_shell", 0.0, lv=1)
            f.span(sorted((sx * 1.93, sx * (wide - 0.012))), (lo + 0.366, hi - 0.366), (2.625, 2.875), "st_shell", 0.0, lv=1)
            for v, e in ((lo, 1), (hi, -1)):                        # the two sloped corners
                f.plate([(sx * (wide - 0.40), v + e * 0.018), (sx * (wide - 0.356), v + e * 0.018), (sx * (wide - 0.018), v + e * 0.356), (sx * (wide - 0.018), v + e * 0.40),
                         (sx * (wide - 0.07), v + e * 0.40), (sx * (wide - 0.40), v + e * 0.07)], 2.63, 2.87, "st_shell", 0.0, lv=1)
        f.span((-1.06, 1.06), (2.64, hi - 0.012), (2.588, 3.412), "st_shell", 0.0, lv=2)
        f.span((-1.06, 1.06), (lo + 0.012, -0.19), (2.588, 3.412), "st_shell", 0.0, lv=2)
        if f.lod == 0:
            for sx in (-1, 1):                              # one cover over the cassette of the sliding door
                f.span((sx * (wide - 0.015), sx * (wide + 0.022)), (lo + 0.42, hi - 0.42), (2.62, 2.84), "st_white", 0.0)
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
        for k in range(3):                              # guide petals
            g = f.sub(Matrix.Rotation(math.radians(120 * k + 30), 4, 'Z'))
            g.loft([[(r * 0.80, -0.26, long + 0.05), (r * 0.88, -0.26, long + 0.05), (r * 0.88, 0.26, long + 0.05), (r * 0.80, 0.26, long + 0.05)],
                    [(r * 0.66, -0.12, long + 0.30), (r * 0.70, -0.12, long + 0.30), (r * 0.70, 0.12, long + 0.30), (r * 0.66, 0.12, long + 0.30)]], "st_metal", 0.006)
        for k in range(4):
            g = f.sub(Matrix.Rotation(math.radians(90 * k + 45), 4, 'Z'))
            g.box((r * 1.17, 0, long * 0.22), (0.10, 0.30, 0.20), "st_shade", bevel=0.012)
        for k in range(2):                              # approach lights
            g = f.sub(Matrix.Rotation(math.radians(180 * k), 4, 'Z'))
            g.tube((r * 0.93, 0, long + 0.05), (r * 0.93, 0, long + 0.10), 0.040, "st_dark", 8, chamfer=0)
            g.tube((r * 0.93, 0, long + 0.09), (r * 0.93, 0, long + 0.112), 0.028, ("glow_mint", "glow_orange")[k], 8, chamfer=0)


def dome(p):
    """Cupola: six leaning panes round a large flat one, every pane in a frame of its own (the shutters: see shutters())."""
    room = L.CUPOLA
    f = room_pen(p, room, False).move(0, L.DOME_Y, room.b)
    k = 2 / math.sqrt(3)
    # collar the dome stands on
    f.turned([(L.DOME_OUT * k - 0.05, 0.17), (1.97, 0.17), (1.97, 0.35), (1.86, 0.42), (L.DOME_OUT * k + 0.02, 0.42)], "st_frame", 48, closed=True, lv=2)
    from sta_kuppel import HOLE, LINING, REVEAL, inset, panels
    for frame, outline, glass, ring in panels(room_pen(p, room, False)):
        thick = 0.11
        if frame.lod == 2:                              # no rooms behind the panes on this level
            frame.plate(outline, 0.0, thick, "st_shell", 0, lv=2)
            frame.plate(glass, thick - 0.01, thick + 0.02, "st_screen", 0, lv=2)
            continue
        if ring:                                        # the foot stands before the wall of the room, not in it
            (x0, y0), (x1, y1), (x2, y2), (x3, y3) = outline
            t = 0.0365 / (y2 - y1)
            outline = [(x0 + (x3 - x0) * t, y0 + 0.0365), (x1 + (x2 - x1) * t, y1 + 0.0365), (x2, y2), (x3, y3)]
        frame.pierced(outline, (0, 0), inset(glass, -HOLE), LINING + 0.002, thick, "st_shell", lv=2)        # lining and sleeves: sta_kuppel.dome_inside
        frame.pierced(inset(glass, -0.062), (0, 0), inset(glass, -REVEAL[1] - 0.0025), thick - 0.03, thick + 0.06, "st_frame", lv=1, bevel=0.008)
    # ribs over the joints of the panels
    o, i = L.DOME_OUT * k, L.DOME_IN * k
    for a in range(0, 360, 60):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        f.rail([(c * (o + 0.03), s * (o + 0.03), 0.10), (c * (i + 0.02), s * (i + 0.02), L.DOME_DEPTH + 0.108)], 0.040, "st_frame", 0.0, 8, lv=1)
        c2, s2 = math.cos(math.radians(a + 60)), math.sin(math.radians(a + 60))
        f.rail([(c * i, s * i, L.DOME_DEPTH + 0.098), (c2 * i, s2 * i, L.DOME_DEPTH + 0.098)], 0.040, "st_frame", 0.0, 8, lv=1)
        f.tube((c * i, s * i, L.DOME_DEPTH + 0.09), (c * i, s * i, L.DOME_DEPTH + 0.155), 0.056, "st_shade", 10, chamfer=0, lv=0)     # caps on the corners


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
        for e in (-1, 1):                                       # stiffeners inside, knuckles and straps
            q.beam_box((e * 0.30, 0.03, -0.031), (e * 0.24, y1 - 0.05, -0.031), 0.040, "st_frame", 0)
            q.box((e * 0.30, 0.050, 0.0), (0.084, 0.08, 0.064), "st_frame", bevel=0, lv=0)
            q.tube((e * 0.25, 0, 0), (e * 0.35, 0, 0), 0.034, "st_frame", 10, chamfer=0, lv=0)
            for x in (0.215, 0.385):                            # brackets on the collar
                t.span((e * x - 0.022, e * x + 0.022), (-0.030, 0.030), (L.COLLAR_W - w0 - 0.01, 0.030), "st_shade", 0.0, lv=0)
        t.tube((-0.42, 0, 0), (0.44, 0, 0), 0.016, "st_metal", 8, chamfer=0, lv=0)
        t.tube((0.42, 0, 0), (0.56, 0, 0), 0.034, "st_dark", 10, chamfer=0, lv=0)                       # motor
        t.span((0.45, 0.53), (-0.026, 0.026), (L.COLLAR_W - w0 - 0.01, 0.0), "st_shade", 0.0, lv=0)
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
        for e in (-1, 1):
            q.beam_box((e * 0.24, 0.03, -0.030), (e * 0.24, 2 * c - 0.05, -0.030), 0.040, "st_frame", 0)
            q.tube((e * 0.17, 0, 0), (e * 0.29, 0, 0), 0.026, "st_frame", 8, chamfer=0, lv=0)
        q.beam_box((-0.70, c, -0.022), (0.70, c, -0.022), 0.030, "st_frame", 0)
        q.tube((-0.36, 0, 0), (0.36, 0, 0), 0.013, "st_metal", 8, chamfer=0, lv=0)


def airlock(p):
    """Airlock at the far end of the tool room: a dummy, both hatches are shut."""
    f = room_pen(p, L.TOOLS, False).move(0, NECK_Y, 0)
    a, b = L.TOOLS.b + 0.55, L.TOOLS.b + 4.6
    R, tip, up = 1.95, 1.35, LIFT if f.lod else 0.0
    f.turned([(1.55, a - 0.45), (1.55, a), (R + up, a + 0.35), (R + up, a + 2.2), (tip + up, a + 2.7), (tip + up, b - 0.1), (1.25, b), (0, b), (0, a - 0.45)],
             "st_seam" if f.lod == 0 else "st_white", 40, lv=2)
    plates(f, R, a + 0.38, a + 2.17, 1, 6, "airlock", 50.0, 40)
    plates(f, tip, a + 2.74, b - 0.14, 1, 4, "airlock2", 0.0, 40)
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
        for deg, glow in ((78, "glow_mint"), (258, "glow_orange")):
            beacon(surface(f, tip + LIFT, deg, b - 0.30), glow)
    hull_rail(f, R + LIFT, 62, a + 0.38, a + 2.17)
    side_hatch(surface(f, R, 20, a + 1.27))
    # high pressure tanks round the narrow part
    for deg in (40, 140, 220, 320):
        q = polar(tip + 0.36, deg)
        c = Vector((q[0], q[1], a + 3.05))
        tank(f, c, Z, 0.30, 1.15, "st_white")


def tank(f, c, axis, r, long, color, belt="st_frame"):
    """Tank with round ends along `axis`, held by two straps, a valve at one end."""
    ax = Vector(axis).normalized()
    a = Vector(c) - ax * long / 2
    steps = (15, 40, 65) if f.lod == 0 else (45,)
    prof = [(0, 0)] + [(r * math.sin(math.radians(t)), r - r * math.cos(math.radians(t))) for t in steps] + [(r, r)]
    prof += [(q, long - h) for q, h in reversed(prof)]
    f.lathe(a, ax, prof, color, 20, lv=1)
    if f.lod == 0:
        for t in (0.34, 0.66):
            f.ring(a + ax * long * t, ax, r - 0.02, r + 0.03, -0.05, 0.05, belt, 20)
        e = a + ax * long
        f.tube(e - ax * 0.05, e + ax * 0.09, r * 0.16, "st_metal", 8, chamfer=0)


def quarters_end(p):
    """Docking port at the end of the quarters."""
    room = L.QUARTERS
    f = room_pen(p, room, False).move(0, L.QUARTERS.axis_y, 0)
    b = room.b + 0.55
    f.turned([(1.42, b - 0.40), (1.30, b + 0.5), (1.16, b + 1.3), (0, b + 1.3), (0, b - 0.40)], "st_foil", 36, lv=2)
    if f.lod == 0:
        for w, r in ((b + 0.24, 1.348), (b + 0.72, 1.262)):                # belts round the adapter
            f.hoop((0, 0, w), Z, r - 0.03, r + 0.035, -0.03, 0.03, "st_metal", 36)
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
    R = 1.62 + (LIFT if f.lod else 0.0)
    f.turned([(1.15, s), (R, s + 0.5), (R, s + 2.9), (1.30, s + 3.15), (0, s + 3.15), (0, s)], "st_seam" if f.lod == 0 else "st_white", 40, lv=2)
    plates(f, 1.62, s + 0.52, s + 2.88, 1, 4, "supply", 0.0, 40)
    f.turned([(1.25, s + 3.10), (1.42, s + 3.16), (1.42, s + 4.0), (1.15, s + 4.15), (0, s + 4.15), (0, s + 3.10)], "st_foil", 36, lv=2)
    f.lathe((0, 0, s + 4.10), Z, [(0.20, 0), (0.26, 0.10), (0.42, 0.55), (0.38, 0.55), (0.22, 0.12), (0, 0.10)], "st_soot", 20, lv=1)
    if f.lod == 0:
        for k in range(4):
            q = polar(1.05, 90 * k + 45, s + 4.10)
            f.lathe(q, Z, [(0.06, 0), (0.12, 0.22), (0.10, 0.22), (0, 0.05)], "st_soot", 10)
        for deg in (45, 135, 225, 315):
            quad(surface(f, 1.62 + LIFT, deg, s + 2.45))
        f.hoop((0, 0, s + 3.07), Z, 1.30, 1.44, -0.03, 0.05, "st_metal", 40)
    for e in (-1, 1):
        c = Vector((0, e * 3.35, s + 3.58))
        f.tube((0, e * 1.35, s + 3.58), (0, e * 2.0, s + 3.58), 0.07, "st_metal", 8, lv=2)
        f.tube(c - Vector((0, 0, 0.02)), c + Vector((0, 0, 0.02)), 1.50, "st_solar", 24, chamfer=0, lv=2)
        if f.lod == 0:
            f.ring(c, Z, 1.44, 1.53, -0.035, 0.035, "st_metal", 40)
            for k in range(6):
                q = polar(1.46, 60 * k)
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
            for dw in (-0.45, 0.45):                            # the feet stand clear of the seams of the plates
                for da in (-7, 7):
                    foot = Vector(polar(R - 0.02, deg + da, w + dw * 1.25))
                    h.tube(foot, c + (foot - c).normalized() * (r - 0.06), 0.035, "st_metal", 6, chamfer=0, lv=1)
        # manifold
        h.rail([Vector(polar(R + 0.12, deg + 12, 12.0)), Vector(polar(R + 0.12, deg + 12, 16.4))], 0.045, "st_metal", 0, 8)
        for w in (12.2, 16.2):
            f = surface(h, R, deg + 12, w)
            f.box((0, 0, 0.07), (0.10, 0.16, 0.20), "st_seam", bevel=0)
    f = room_pen(p, L.QUARTERS, False).move(0, L.QUARTERS.axis_y, 0)
    R = L.QUARTERS.radius
    for deg in (236, 304):
        n = Vector(polar(1, deg))
        for w in (6.9, 10.6):
            c = n * (R + 0.62) + Vector((0, 0, w))
            tank(f, c, Z, 0.46, 3.0, "st_white")
            for dw in (-0.8, 0.8):
                g = surface(f, R, deg, w + dw)
                g.box((0, 0, 0.09), (0.16, 0.5, 0.42), "st_shade", bevel=0.02, lv=1)


def fittings(p):
    """What the hull carries on purpose: per room one hand rail, one maintenance hatch and the cable duct along its back."""
    for room in L.ROOMS:
        h = room_pen(p, room, False).move(0, room.axis_y, 0)
        R, (w0, w1) = room.radius, ROWS[room.name]
        hull_rail(h, R + LIFT, RAIL[room.name], w0, w1, SHELLS[room.name][0])
        service_hatch(h, R, *HATCH[room.name])
        surface(h, R + LIFT, 90, 0).span((w0 + 0.02, w1 - 0.02), (-0.11, 0.11), (-0.02, 0.055), "st_shade", 0.012, lv=1)


def hull(r, p):
    """All of the outside except truss, wings and radiators."""
    node(p)
    for room in (L.CUPOLA, L.TOOLS, L.UPGRADES, L.QUARTERS):
        h = room_pen(p, room, False).move(0, room.axis_y, 0)
        start, r0 = HULL_A.get(room.name, 3.72), 1.90 + room.axis_y - NECK_Y
        end, r1, cone = ENDS[room.name]
        h.pierced(circle(r0 + 0.08), (0, NECK_Y - room.axis_y), BULK_R, start + 0.060, start + 0.075, "st_shade", 32, 2)
        barrel(h, room.radius, start, room.b + end, r0, r1, room.name, 0.38, cone, cap1=room is not L.CUPOLA)
    if p.tool.lod == 0:
        t = room_pen(p, L.TOOLS, False).move(0, L.TOOLS.axis_y, 0)
        for deg, flip in ((7, 1), (172, -1)):             # clear of the seams between the plates
            lettering(t, "PLANET HARVEST", L.TOOLS.radius, 11.70, deg, 0.62, "st_dark", flip)
            t.sector([(3.045, 6.95), (3.165, 6.95), (3.165, 7.13), (3.045, 7.13)], deg - 6.5, deg + 6.5, "st_orange", 2)
        u = room_pen(p, L.UPGRADES, False).move(0, L.UPGRADES.axis_y, 0)
        for deg, flip in ((12, 1), (167, -1)):             # fits on one plate
            lettering(u, "PH-01", L.UPGRADES.radius, 9.605, deg, 0.95, "st_orange", flip)
    dome(p)
    airlock(p)
    quarters_end(p)
    supply(p)
    tanks(p)
    fittings(p)
