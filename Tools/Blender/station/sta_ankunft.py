"""Orbital station, arrival node: four doors and the teleporter. Floor lens with a turning iris (ST_PadIris), three rings that rest
in a trench round it (ST_PadRing_01 .. _03, the game lifts and spins them), ducts to four energy pylons in the corners, projector
under the ceiling (ST_PadTop) and a control post on the wall to the cupola with its status light (ST_PadLamp).

The teleporter is the centre piece: a few broad rings and clean lines of light. Everything round it is a large flush plate.

Heights: whatever lies inside L.PAD_RADIUS ends at most 6 mm above the floor. The trench is L.TRENCH wide and 9 cm deep."""
import math

from mathutils import Matrix, Vector

import station_layout as L
from sta_innen import DH, DW, WALL, cross_wall, door_frame, plinth, rack, screen, sign_plate
from station_kit import Pen, X, Y, Z, bone_frame, end_pen, room_pen

ACCENT = {"Cupola": "st_mint", "Tools": "st_orange", "Upgrades": "st_mint", "Quarters": "st_orange"}
KINDS = ("vent", None, "locker", "bags", "drawers", "power", "vent", "locker")      # None = control post
FLOOR = bone_frame((0, 0, 0), X, (0, 0, -1), Y)            # x, y in the floor, z up
SLAB, BED = -0.100, -0.045                                 # floor of the trench, bed of the lens
HOLE = L.TRENCH[1] + 0.066                                 # the floor plates begin here
DUCT = 0.118                                               # half width of the floor ducts
T0, T1 = L.TRENCH


def spun(q, degrees):
    return q.sub(Matrix.Rotation(math.radians(degrees), 4, 'Z'))


def strip(q, inner, outer, z0, z1, color, lv=None):
    """Closed plate between two rows of equally many points (x, y): floor plates with one round side."""
    n = len(inner)
    pts = [*inner, *outer]
    verts = [(x, y, z) for z in (z0, z1) for x, y in pts]
    m, faces = 2 * n, [(0, n, 3 * n, 2 * n), (n - 1, 3 * n - 1, 4 * n - 1, 2 * n - 1)]
    for k in range(n - 1):
        faces += [(k, k + 1, n + k + 1, n + k), (m + k, m + n + k, m + n + k + 1, m + k + 1), (k, m + k, m + k + 1, k + 1), (n + k, n + k + 1, m + n + k + 1, m + n + k)]
    q.put((verts, faces), q.m, color, 0.0, lv=lv)


def band(q, r0, r1, z0, z1, color, n=72, cut=0.004, lv=None):
    """Flat ring with chamfered upper edges."""
    e = 0.0 if q.lod else cut
    q.turned([(r0, z0), (r1, z0), (r1, z1 - e), (r1 - e, z1), (r0 + e, z1), (r0, z1 - e)] if e else [(r0, z0), (r1, z0), (r1, z1), (r0, z1)], color, n, True, lv)


# ------------------------------------------------------------------ floor
def floor(q):
    e = L.NODE_HALF
    f = q.sub(FLOOR)
    s = e + WALL
    f.span((-s, s), (-s, s), (-0.16, SLAB), "st_floor_dark", 0.0, lv=1)
    s -= 0.008
    square = [(-s, -s), (s, -s), (s, s), (-s, s)]
    f.pierced(square, (0, 0), T1 + 0.045, SLAB - 0.02, -0.035, "st_floor_dark", 64, lv=1)
    if q.lod:
        f.pierced([(-e, -e), (e, -e), (e, e), (-e, e)], (0, 0), HOLE, -0.06, 0.0, "st_floor_light", 64, lv=1)
        return
    n = 8
    for i in range(4):
        g = spun(f, 90 * i)                                                     # x = towards a door
        half = DW - 0.006
        ys = [-half + 2 * half * k / 16 for k in range(17)]
        strip(g, [(math.sqrt(HOLE ** 2 - y * y), y) for y in ys], [(e, y) for y in ys], -0.06, 0.0, "st_floor_light")
        for side in (-1, 1):
            a0, a1 = math.asin((DW + 0.006) / HOLE), math.radians(45) - math.asin(DUCT / HOLE)
            arc = [a0 + (a1 - a0) * k / n for k in range(n + 1)]
            y0, y1 = DW + 0.006, e - DUCT * math.sqrt(2)
            out = [(e, y0 + (y1 - y0) * k / n) for k in range(n + 1)]
            inn = [(HOLE * math.cos(a), HOLE * math.sin(a)) for a in arc]
            strip(g, [(x, y * side) for x, y in inn], [(x, y * side) for x, y in out], -0.06, 0.0, "st_floor")
        duct(spun(f, 90 * i + 45), i)


def duct(g, i):
    """Cable duct in the floor from the trench to a pylon: two flush covers with a line of light between them. x = away from the pad."""
    a, b = HOLE - 0.012, PYLON_R - 0.09
    g.span((a, b), (-0.014, 0.014), (-0.05, -0.006), "glow_mint", 0.0)
    for s in (-1, 1):
        g.span((a, b), (s * 0.018, s * (DUCT - 0.006)), (-0.05, 0.0), "st_floor_dark", 0.0)


# ------------------------------------------------------------------ lens, iris, rings
def lens(r, p, q):
    f = q.sub(FLOOR)
    lod0 = f.lod == 0
    f.tube((0, 0, SLAB - 0.02), (0, 0, BED), T0 - 0.03, "st_black", 48, chamfer=0, lv=1)
    # middle: six plates of dark glass round a seventh, the light under them shows in the joints and as a ring
    f.turned([(0, BED - 0.01), (0.585, BED - 0.01), (0.585, -0.012), (0, -0.012)], "glow_mint", 64, lv=0)
    if lod0:
        f.turned([(0, -0.036), (0.170, -0.036), (0.170, -0.006), (0.166, -0.002), (0, -0.002)], "st_screen", 48, lv=0)
        for k in range(6):
            def side(rad, n=12):
                a = math.radians(30) - math.asin(0.011 / rad)
                return [(rad * math.cos(t), rad * math.sin(t)) for t in (-a + 2 * a * j / n for j in range(n + 1))]
            strip(spun(f, 60 * k), side(0.196), side(0.556), -0.036, -0.002, "st_screen", 0)
    else:
        f.tube((0, 0, BED - 0.01), (0, 0, -0.004), 0.585, "st_screen", 32, lv=1)
    band(f, 0.590, 0.632, BED - 0.016, 0.003, "st_metal", 64, lv=0)
    # bed of the iris: light that shows between its blades
    if lod0:
        flat = ((-1, BED - 0.006), (-1, -0.037), (1, -0.037), (1, BED - 0.006))
        for k in range(BLADES):
            swirl(f, 360 / BLADES * (k + 0.5), lambda rad: 0.006 / rad, flat, "glow_mint")
            swirl(f, 360 / BLADES * k, lambda rad: math.radians(6.8), flat, "glow_mint")
    band(f, 1.138, 1.182, BED - 0.016, 0.003, "st_metal", 72, lv=0)
    # broad ring of dark glass, light ring, white rim
    f.hoop((0, 0, 0), Z, 1.176, 1.424, BED - 0.01, -0.003, "st_screen", 96, lv=1)
    band(f, 1.420, 1.506, BED - 0.016, -0.008, "st_shade", 96, lv=0)
    band(f, 1.434, 1.488, BED - 0.010, 0.002, "glow_mint", 96, lv=1)
    band(f, 1.500, T0, SLAB - 0.01, 0.004, "st_white", 96, lv=1)
    # trench: lining, one line of light under the rings, outer rim
    f.hoop((0, 0, 0), Z, T0 - 0.02, T1 + 0.02, SLAB - 0.016, -0.088, "st_black", 72, lv=0)
    f.hoop((0, 0, 0), Z, 1.680, 1.710, -0.092, -0.074, "glow_mint", 72, lv=0)
    band(f, T1, HOLE - 0.006, SLAB - 0.01, 0.004, "st_frame", 96, lv=1)            # dark steel collar, warning stripes towards the four doors
    if lod0:
        for k in range(4):
            f.sector([(T1 + 0.012, -0.004), (HOLE - 0.018, -0.004), (HOLE - 0.018, 0.0085), (T1 + 0.012, 0.0085)], 90 * k - 18, 90 * k + 18, "st_hazard", 8)


BLADES, TWIST = 9, 52.0


def swirl(f, a0, half, section, color, r0=0.664, r1=1.104, steps=8):
    """Curved strip between two radii. half = function(radius) -> half width in radians, section = ((side -1 .. 1, z), ...)."""
    verts, faces, c = [], [], len(section)
    for i in range(steps + 1):
        rad = r0 + (r1 - r0) * i / steps
        a, h = math.radians(a0 + TWIST * i / steps), half(rad)
        verts += [(rad * math.cos(a + s * h), rad * math.sin(a + s * h), z) for s, z in section]
    for i in range(steps):
        a, b = c * i, c * (i + 1)
        faces += [(a + j, a + (j + 1) % c, b + (j + 1) % c, b + j) for j in range(c)]
    faces += [tuple(range(c))[::-1], tuple(range(c * steps, c * steps + c))]
    f.put((verts, faces), f.m, color, 0.0, lv=0)


def iris(r):
    """Shut at rest: only thin lines of light between the blades. A turn by 60 degrees either way is one and a half blades, then the
    gaps stand over the wide lights of the bed (see lens)."""
    t = r.moving("ST_PadIris", (0, 0, 0), None, "Turn", Y, 60.0, "pad_iris", "turns while the teleporter charges", True)
    f = Pen(t, None, True).sub(FLOOR)
    band(f, 0.640, 0.676, -0.030, 0.002, "st_metal", 64, lv=0)
    band(f, 1.092, 1.130, -0.030, 0.002, "st_metal", 72, lv=0)
    if f.lod:
        f.hoop((0, 0, 0), Z, 0.642, 1.128, -0.040, 0.001, "st_dark", 64, lv=1)
        return
    for k in range(BLADES):                                                     # the blades lean like a fan of sheets
        swirl(f, 360 / BLADES * k, lambda rad: math.radians(12.5) + 0.004 / rad, ((-1, -0.026), (-1, -0.015), (-0.42, -0.002), (1, -0.009), (1, -0.026)), "st_dark")


CLAMP = 9.0                                                # half the length of a clamp on the rings, degrees


def rings(r):
    for i, (r0, r1) in enumerate(L.PAD_RINGS):
        t = r.moving(f"ST_PadRing_{i + 1:02d}", (0, 0, 0), None, "Slide", Y, L.PAD_LIFT[i], "pad_ring", "rises out of the floor and turns about y")
        f = Pen(t, None, True).sub(FLOOR)
        low, top = -0.060, -0.004
        if f.lod:
            f.hoop((0, 0, 0), Z, r0, r1, low, top, "st_white", 72, lv=1)
            continue
        # H section: white shells above and below a dark web, light in the channel on both sides
        e = 0.005
        f.turned([(r0, top - 0.018), (r1, top - 0.018), (r1, top - e), (r1 - e, top), (r0 + e, top), (r0, top - e)], "st_white", 96, True, lv=0)
        f.turned([(r0, low + e), (r0 + e, low), (r1 - e, low), (r1, low + e), (r1, low + 0.018), (r0, low + 0.018)], "st_white", 96, True, lv=0)
        f.hoop((0, 0, 0), Z, r0 + 0.007, r1 - 0.007, low + 0.012, top - 0.012, "glow_mint", 96, lv=0)
        for k in range(4):                                                      # four long clamps: one sees the ring turn; at rest they point to the pylons
            f.sector([(r0 - 0.003, low + 0.004), (r1 + 0.003, low + 0.004), (r1 + 0.003, top - 0.004), (r1 - 0.004, top + 0.003), (r0 + 0.004, top + 0.003), (r0 - 0.003, top - 0.004)],
                     90 * k + 45 - CLAMP, 90 * k + 45 + CLAMP, "st_frame", 8)


# ------------------------------------------------------------------ pylons
PYLON_R = L.PYLON * math.sqrt(2)


def pylon(q, i):
    """Slim energy pylon in a corner, from the end of the floor duct to the ceiling: a plain column of light in two fields between a
    white foot, a collar at half height and a white head. x = towards the pad, z up."""
    h = L.NODE_HIGH
    a = math.radians(90 * i + 45)
    d = Vector((-math.cos(a), 0, math.sin(a)))
    f = q.sub(bone_frame((-d.x * PYLON_R, 0, -d.z * PYLON_R), d, Vector(Y).cross(d), Y))
    f.turned([(0, -0.02), (0.138, -0.02), (0.138, 0.10), (0, 0.10)], "st_frame", 32, lv=1)
    f.turned([(0, 0.09), (0.126, 0.09), (0.126, 0.26), (0.092, 0.38), (0.092, 0.46), (0, 0.46)], "st_white", 32, lv=1)
    f.turned([(0, 2.42), (0.092, 2.42), (0.092, 2.50), (0.126, 2.62), (0.126, h + 0.01), (0, h + 0.01)], "st_white", 32, lv=1)
    f.turned([(0, 0.45), (0.058, 0.45), (0.058, 2.43), (0, 2.43)], "glow_mint", 24, lv=1)
    f.turned([(0.050, 1.34), (0.092, 1.34), (0.092, 1.54), (0.050, 1.54)], "st_white", 32, True, lv=0)


# ------------------------------------------------------------------ ceiling
def projector(r, p, q):
    """Hangs over the pad; its lower lens face looks down on it. Frame: z = down from the ceiling."""
    h = L.NODE_HIGH
    c = q.sub(bone_frame((0, h, 0), X, Z, (0, -1, 0)))
    drop = h - L.PADTOP_Y
    c.turned([(1.30, -0.01), (1.30, 0.040), (1.275, 0.062), (0.30, 0.062), (0.30, -0.01)], "st_white", 72, True, lv=1)
    # one smooth bell from the light ring down to the lens
    c.turned([(0.94, 0.05), (0.94, 0.085), (0.80, 0.125), (0.66, 0.205), (0.58, 0.290), (0.55, drop - 0.050), (0.55, drop - 0.012), (0.525, drop + 0.012), (0.455, drop + 0.012),
              (0.440, drop - 0.03), (0, drop - 0.03), (0, 0.05)], "st_white", 64, lv=1)
    c.turned([(0, drop - 0.05), (0.446, drop - 0.05), (0.446, drop - 0.012), (0, drop - 0.012)], "st_screen", 64, lv=1)
    # room light: one ring in a trough
    band(c, 1.020, 1.250, 0.05, 0.078, "st_shade", 72, lv=0)
    band(c, 1.050, 1.220, 0.066, 0.092, "glow_panel", 72, 0.006, lv=1)
    # conduits along the ceiling to the pylons
    for k in range(4):
        spun(c, 90 * k + 45).span((1.27, PYLON_R - 0.08), (-0.10, 0.10), (-0.01, 0.075), "st_shell", 0.012, lv=0)
    if c.lod == 0:
        # edge band, dark glass with one ring of light round one emitter
        c.hoop((0, 0, drop - 0.031), Z, 0.540, 0.560, -0.016, 0.016, "st_band", 64)
        band(c, 0.250, 0.310, drop - 0.03, drop - 0.003, "glow_mint", 48, lv=0)
        c.turned([(0, drop - 0.03), (0.120, drop - 0.03), (0.120, drop - 0.006), (0.114, drop), (0, drop)], "glow_mint", 40, lv=0)
    r.anchor("ST_PadTop", (0, L.PADTOP_Y, 0), p)


# ------------------------------------------------------------------ control post
def control_post(r, p, f):
    """Desk of the teleporter in the place of a wall rack (frame on the wall, z into the room)."""
    half = 0.44
    plinth(f, -half + 0.03, half - 0.03, 0.265)
    f.plate_side([(-0.02, 0.10), (0.30, 0.10), (0.34, 0.17), (0.34, 0.72), (0.45, 0.90), (0.46, 0.975), (0.18, 1.08), (-0.02, 1.08)], -half, half, "st_white", 0.012, lv=1)
    f.plate_side([(-0.02, 1.07), (0.15, 1.07), (0.10, 1.92), (0.16, 1.98), (0.16, 2.50), (0.12, 2.54), (-0.02, 2.54)], -half + 0.005, half - 0.005, "st_shell", 0.012, lv=1)
    y0 = L.PADLAMP_Y
    spot = tuple(f.at((0, y0, 0.18)))
    if f.lod == 0:
        a = math.atan2(0.105, 0.28)
        g = f.sub(bone_frame((0, 1.0275, 0.32), X, (0, math.sin(a), -math.cos(a)), (0, math.cos(a), math.sin(a))))
        g.box((0, 0, 0.004), (0.80, 0.25, 0.026), "st_dark", bevel=0)               # one dark desk top: lit field and a large dial
        g.box((-0.17, 0, 0.0205), (0.38, 0.17, 0.011), "glow_dials", bevel=0)
        g = g.move(0.22)
        g.turned([(0, 0.010), (0.098, 0.010), (0.098, 0.030), (0, 0.030)], "glow_mint", 40)
        g.turned([(0, 0.020), (0.076, 0.020), (0.076, 0.050), (0.070, 0.056), (0, 0.056)], "st_white", 40)
        t = math.atan2(0.05, 0.85)
        u = f.sub(bone_frame((0, 1.50, 0.1247), X, (0, math.cos(t), -math.sin(t)), (0, math.sin(t), math.cos(t))))
        screen(u, 0, 0, 0.76, 0.62, 0.016, "pad-post")
        # housing of the status light
        f.move(0, y0).turned([(0, 0.150), (0.178, 0.150), (0.178, 0.170), (0.172, 0.176), (0, 0.176)], "st_frame", 48)
    lamp = r.part("ST_PadLamp", spot)
    g = Pen(lamp, f.m, True)
    g.tube((0, y0, 0.170), (0, y0, 0.200), 0.062, "glow_lamp", 16, chamfer=0.004, lv=1)
    g.hoop((0, y0, 0.0), Z, 0.092, 0.132, 0.170, 0.194, "glow_lamp", 32, lv=0)


# ------------------------------------------------------------------ passages and sliding doors
def passage(q, a, b):
    """Passage to a room (frame of the room behind it), plain white lining with a slot in both sides for the leaves of the door."""
    a, b = a - 0.012, b + 0.012
    s0, s1 = L.DOOR_AT - 0.048, L.DOOR_AT + 0.048
    q.span((-DW - 0.10, DW + 0.10), (-0.165, -0.032), (a, b), "st_floor_dark", 0.0, lv=1)
    for w0, w1 in ((a + 0.005, s0 - 0.004), (s1 + 0.004, b - 0.005)):
        q.span((-DW, DW), (-0.055, 0.0), (w0, w1), "st_floor", 0.006, lv=1)
    q.span((-DW, DW), (-0.050, 0.003), (s0, s1), "st_dark", 0.0, lv=1)          # threshold
    if q.lod == 0:                                                              # warning stripes at both ends
        for w0 in (a + 0.030, b - 0.130):
            q.span((-DW + 0.02, DW - 0.02), (-0.02, 0.005), (w0, w0 + 0.10), "st_hazard", 0.0)
    for s in (-1, 1):
        q.span((s * DW, s * (DW + 0.09)), (-0.12, DH + 0.05), (a, s0), "st_white", 0.0, lv=1)
        q.span((s * DW, s * (DW + 0.09)), (-0.12, DH + 0.05), (s1, b), "st_white", 0.0, lv=1)
        # cassette the open leaf stands in
        u0, u1 = DW + 0.082, DW + 1.00
        for w0, w1 in ((s0 - 0.030, s0 - 0.004), (s1 + 0.004, s1 + 0.030)):
            q.span((s * u0, s * u1), (-0.09, DH + 0.040), (w0, w1), "st_black", 0.0, lv=0)
        q.span((s * (u1 - 0.030), s * (u1 + 0.004)), (-0.08, DH + 0.030), (s0 - 0.020, s1 + 0.020), "st_black", 0.0, lv=0)
        q.span((s * (DW + 0.006), s * (u1 - 0.010)), (-0.075, -0.012), (s0 - 0.016, s1 + 0.016), "st_black", 0.0, lv=0)
        q.span((s * (DW + 0.006), s * (u1 - 0.010)), (DH + 0.006, DH + 0.024), (s0 - 0.016, s1 + 0.016), "st_black", 0.0, lv=0)
    q.span((-DW, DW), (DH, DH + 0.09), (a, b), "st_white", 0.0, lv=1)
    q.box((0, DH - 0.004, 3.47), (0.5, 0.02, 1.0), "glow_panel", bevel=0, lv=0)


def doors(r, room):
    """Two leaves per passage, each one large plate with a band in the colour of the room; at rest they stand open in their cassettes, the game slides them L.DOOR_SLIDE towards the middle."""
    accent = ACCENT[room.name]
    lo, hi, u0, u1 = 0.009, DH - 0.010, DW + 0.002, DW + 0.892
    for name, s in (("L", -1), ("R", 1)):
        way = tuple(c + 0.0 for c in L.turn(room, -s, 0, 0))
        t = r.moving(f"ST_Door_{room.name}_{name}", L.place(room, s * L.DOOR_PIVOT, 0, L.DOOR_AT), None, "Slide", way, L.DOOR_SLIDE,
                     f"door_{room.name.lower()}", "rest = open; closes towards the middle of the passage")
        q = room_pen(t, room).move(0, 0, L.DOOR_AT)
        q.span((s * (u0 + 0.012), s * u1), (lo, hi), (-0.022, 0.022), "st_shell", 0.0, lv=1)
        if q.lod:
            continue
        q.span((s * u0, s * (u0 + 0.040)), (lo + 0.004, hi - 0.004), (-0.026, 0.026), "st_black", 0.0)
        for e in (-1, 1):
            f = q.sub(bone_frame((0, 0, 0), (e, 0, 0), Y, (0, 0, e)))           # z away from the leaf
            lo_x, hi_x = sorted((s * e * (u0 + 0.060), s * e * (u1 - 0.030)))
            f.span((lo_x, hi_x), (0.06, hi - 0.05), (0.018, 0.029), "st_white", 0.0, lv=0)
            f.span((lo_x + 0.006, hi_x - 0.006), (1.10, 1.28), (0.024, 0.033), accent, 0.0, lv=0)


# ------------------------------------------------------------------ the room
def build(r):
    p = r.part("ST_In_Arrival")
    q = Pen(p, None, True)
    e, h = L.NODE_HALF, L.NODE_HIGH
    floor(q)
    q.span((-e, e), (h, h + WALL), (-e, e), "st_shell", 0.0, lv=1)
    if q.lod == 0:
        for room in L.ROOMS:                                                    # an arrow to every door
            f = room_pen(p, room)
            g = f.sub(bone_frame((0, 0, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)))
            w = 2.06
            g.plate([(-0.34, w), (0, w + 0.16), (0.34, w), (0.34, w + 0.10), (0, w + 0.26), (-0.34, w + 0.10)], -0.005, 0.02, ACCENT[room.name], 0.0)
        c = q.sub(bone_frame((0, h, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)))
        for i in (-1, 1):                                                       # four large plates, their joints point to the doors
            for k in (-1, 1):
                c.panel(tuple(sorted((0, i * e))), tuple(sorted((0, k * e))), (-0.02, 0.022), "st_white", bevel=0.008)
    lens(r, p, q)
    iris(r)
    rings(r)
    projector(r, p, q)
    for i in range(4):
        pylon(q, i)
    for i, room in enumerate(L.ROOMS):
        f = room_pen(p, room)
        cross_wall(f, e, h, 0, e, True, 1)
        passage(f, e, room.a)
        doors(r, room)
        g = end_pen(p, room, e, True)
        door_frame(g, accent=ACCENT[room.name], glow="glow_orange" if ACCENT[room.name] == "st_orange" else "glow_mint")
        sign_plate(g, accent=ACCENT[room.name])
        for s in (-1, 1):
            kind = KINDS[i * 2 + (s > 0)]
            if kind:
                rack(g.move(s * 1.57, 0, 0), 0.90, 2.52, kind, f"arrival{i}{s}", 0.24)
            else:
                control_post(r, p, g.move(s * 1.57, 0, 0))
            if g.lod == 0:                                                      # wall above the racks and behind the pylons
                g.panel(tuple(sorted((s * 1.14, s * 2.03))), (2.56, 2.96), (-0.01, 0.05), "st_white", bevel=0.01)
                g.panel(tuple(sorted((s * 2.04, s * 2.392))), (0.02, 2.96), (-0.01, 0.022), "st_shell", bevel=0.0)
    for sx in (-1, 1):                                                          # corner posts behind the pylons
        for sz in (-1, 1):
            q.span((sx * 2.410, sx * 2.51), (-0.03, h + 0.012), (sz * 2.410, sz * 2.51), "st_frame", 0.0, lv=1)
    for s in (-1, 1):                                                           # steel beams between them over the doors
        q.span((s * 2.402, s * 2.51), (h - 0.094, h + 0.016), (-2.515, 2.515), "st_frame", 0.006, lv=1)
        q.span((-2.495, 2.495), (h - 0.088, h + 0.036), (s * 2.406, s * 2.5075), "st_frame", 0.006, lv=1)
    r.anchor("ST_Pad", (0, 0, 0), p, (0, 0, -1))
    r.anchor("ST_Crew_01", (1.85, 0, 1.85), p, (-1, 0, -1))
    for name, (room, w, node) in L.SIGNS.items():
        if node:
            r.anchor(name, L.place(room, 0, L.SIGN_Y, w - 0.045), p, L.turn(room, 0, 0, -1))
