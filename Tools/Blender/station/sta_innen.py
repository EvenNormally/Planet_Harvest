"""Orbital station, what all rooms share: floor, wall and ceiling lining, light bands, racks, door frames, conduits, signs.

The game draws an ink line at every step and sharp edge, so walls and ceilings are large flush plates: nothing on them is smaller than a
fist. Wear, scratches and rivets come from the material."""
import math

from mathutils import Vector

import station_layout as L
from station_kit import K, Pen, X, Y, Z, axis_frame, bone_frame, dice, end_pen, room_pen, trs, wall_pen

WALL = 0.06
DW, DH = L.DOOR_W / 2, L.DOOR_H
FANS = {"tools": {2: "ST_Fan_01", 7: "ST_Fan_04"}, "cupola": {1: "ST_Fan_02"}, "quarters": {3: "ST_Fan_03"}}      # room key: {bay of the ceiling: rotor}
FAN_R, FAN_UP = 0.245, 0.12             # rotor, height of its middle above the ceiling
BAY = 1.45                              # plates of the ceiling; the fans hang in the middle of a bay
GRIP_Y, GRIP = 0.98, 0.030              # grip channel of the racks: height of its middle (the same line through every room), half its width


# ------------------------------------------------------------------ small things: frame with z out of the surface
def pillow(f, u, v, w, color, soft=0.035, lv=0):
    """Cushion or quilted field: block whose front is rounded with one step; w = (foot, front)."""
    d = w[1] - w[0]
    f.loft([[(u[0] + e, v[0] + e, z), (u[1] - e, v[0] + e, z), (u[1] - e, v[1] - e, z), (u[0] + e, v[1] - e, z)]
            for e, z in ((0, w[0]), (soft * 0.15, w[0] + d * 0.62), (soft, w[1]))], color, 0.0, lv=lv)


def quilt(f, u, v, w, cols, rows, color, gap=0.008, soft=0.03, lv=0):
    """Padded field: a few large cushions, one for every three fields asked for in each direction."""
    cols, rows = max(1, round(cols / 3)), max(1, round(rows / 3))
    du, dv = (u[1] - u[0]) / cols, (v[1] - v[0]) / rows
    for i in range(cols):
        for k in range(rows):
            pillow(f, (u[0] + du * i + gap / 2, u[0] + du * (i + 1) - gap / 2), (v[0] + dv * k + gap / 2, v[0] + dv * (k + 1) - gap / 2), w, color, soft, lv)


def smooth(f, c, axis, profile, color, n=36, lv=None):
    """Turned body with all the segments asked for (the pen itself gives a radius below half a metre only 16)."""
    f.put(K.geo_lathe_z(profile, n if f.lod == 0 else 14), f.m @ axis_frame(Vector(c), Vector(axis)), color, lv=lv)


def corners(f, u, v, w, r=0.012, color="st_seam", inset=0.03):
    """A bolt in every corner of a big structural plate (r from 2 cm); smaller fields stay plain."""
    if r < 0.02:
        return
    for a in (u[0] + inset, u[1] - inset):
        for b in (v[0] + inset, v[1] - inset):
            f.screw((a, b, w), Z, r * 1.3, color)


def label(f, x, y, z, accent="st_orange", wide=0.12, high=0.045):
    """Flat colour field, from 14 x 5 cm on; smaller placards are left out. z = surface it sits on."""
    if f.lod == 0 and wide >= 0.14 and high >= 0.05:
        f.box((x, y, z), (wide, high, 0.008), accent, bevel=0)


def pull(f, a, b, out, r, color):
    """Grip of a drawer: one flat bar on the front."""
    f.grip(a, b, out, color)


def latch(f, x, y, z, turn=0, color="st_dark"):
    """Nothing: the grip of a door is enough. Kept for the rooms that still name it."""


def bays(a, b, step=BAY):
    """Stretches of the ceiling between a and b."""
    n = max(1, round((b - a) / step))
    d = (b - a) / n
    return [(a + d * i, a + d * (i + 1)) for i in range(n)]


def fields(a, b, step=BAY):
    """The bays in groups of two, with an odd number one group of three: [(first bay, bay after the last), ...]. A rib stands between two
    groups; lamps and plates run through."""
    n = len(bays(a, b, step))
    sizes = [2] * (n // 2) or [n]
    if n > 2 and n % 2:
        sizes[len(sizes) // 2] += 1
    ends = [sum(sizes[:i]) for i in range(len(sizes) + 1)]
    return list(zip(ends, ends[1:]))


def fan_well(f, w0, w1):
    """Opening in the ceiling with a shaft, a plain grille in front of it (frame of the ceiling: z down); the rotor is a part of its own."""
    m = (w0 + w1) / 2
    f.holed((-0.342, 0.342), (w0 + 0.008, w1 - 0.008), (-0.02, 0.040), (0, m), 0.285, "st_shell", 36, lv=0)
    f.hoop((0, m, 0), Z, 0.262, 0.31, -0.30, 0.018, "st_shade", 36, lv=0)
    f.tube((0, m, -0.31), (0, m, -0.285), 0.30, "st_black", 16, chamfer=0, lv=0)
    f.tube((0, m, -0.29), (0, m, -0.19), 0.06, "st_dark", 12, chamfer=0, lv=0)
    for k in range(3):                                      # the motor hangs on three struts behind the rotor
        g = f.sub(trs((0, m, -0.24), (0, 0, 120 * k + 30)))
        g.box((0.165, 0, 0), (0.23, 0.035, 0.03), "st_seam", bevel=0, lv=0)
    f.tube((0, m, 0.012), (0, m, 0.040), 0.075, "st_shade", 16, chamfer=0, lv=0)
    for k in range(4):
        g = f.sub(trs((0, m, 0.026), (0, 0, 90 * k + 45)))
        g.box((0.167, 0, 0), (0.25, 0.030, 0.016), "st_shade", bevel=0, lv=0)


def fans(r, room, key):
    """Rotors behind the grilles: ST_Fan_nn, free about y, joint = middle of the rotor."""
    spans = bays(room.a + 0.02, room.b - 0.02)
    for i, name in sorted(FANS.get(key, {}).items()):
        w = sum(spans[i]) / 2
        t = r.moving(name, L.place(room, 0, room.high + FAN_UP, w), None, "Spin", Y, 240.0, "fan", "ceiling fan, runs while there is somebody on board")
        room_pen(t, room).fan((0, room.high + FAN_UP, w), (0, -1, 0), FAN_R, 7, "st_dark", "st_orange", 0.08, lv=0)


def section(hw, h, ch, low=-0.02):
    """Outline of the inner space, counter-clockwise."""
    return [(-hw, low), (hw, low), (hw, h - ch), (hw - ch, h), (-(hw - ch), h), (-hw, h - ch)]


def cross_wall(q, hw, h, ch, w, door=True, back=1):
    """Wall across a room at w, `back` = side its thickness lies on; with or without the door."""
    w0, w1 = sorted((w, w + back * WALL))
    if not door:
        deep = [(u, v if v > 0.001 else -0.05) for u, v in section(hw, h, ch)]      # down into the sub-floor: closed joint
        q.plate(deep, w0, w1, "st_shell", 0.0, lv=1)
        return
    a = DW + 0.03
    for s in (-1, 1):
        top = h if ch else h + 0.03                          # reaches past the edge of a flat ceiling: no crack in the corner
        side = [(s * a, -0.02), (s * hw, -0.02), (s * hw, top - ch)] + ([(s * (hw - ch), h)] if ch else []) + [(s * a, top)]
        q.plate(side, w0, w1, "st_shell", 0.0, lv=1)
    q.span((-a, a), (DH + 0.03, h if ch else h + 0.027), (w0 + 0.004, w1 - 0.004), "st_shell", 0.0, lv=1)


def lining(q, hw, h, ch, a, b, floor_step=2.4, cols=4, wells=()):
    """Floor with plates, side walls, sloped edges and ceiling of a room between a and b; wells = middles of the fan shafts."""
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
    if q.lod or not wells:
        q.span((-(hw - ch), hw - ch), (h, h + WALL), (a - 0.05, b + 0.05), "st_shell", 0.0, lv=1)
        return
    f = q.sub(bone_frame((0, h, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)))
    low = a - 0.05
    for m in wells:
        f.span((-(hw - ch), hw - ch), (low, m - 0.4), (-WALL, 0), "st_shell", 0.0)
        f.holed((-(hw - ch), hw - ch), (m - 0.4, m + 0.4), (-WALL, 0), (0, m), 0.30, "st_shell", 36)
        low = m + 0.4
    f.span((-(hw - ch), hw - ch), (low, b + 0.05), (-WALL, 0), "st_shell", 0.0)


def slope_pen(q, hw, h, ch, s):
    """Frame on the sloped ceiling edge: x along w, y up the slope, z into the room."""
    k = math.sqrt(0.5)
    up, out = Vector((-s * k, k, 0)), Vector((-s * k, -k, 0))
    return q.sub(bone_frame((s * (hw - ch / 2), h - ch / 2, 0), up.cross(out), up, out))


def light_bands(q, hw, h, ch, a, b, step=BAY, glow="glow_panel"):
    """Glowing strips in white troughs along both sloped edges, one from rib to rib."""
    spans = bays(a, b, step)
    for s in (-1, 1):
        f = slope_pen(q, hw, h, ch, s)
        along = 1 if (f.turn @ Vector(X)).dot(q.turn @ Vector(Z)) > 0 else -1
        for i, j in fields(a, b, step):
            w0, w1 = spans[i][0] + 0.05, spans[j - 1][1] - 0.05
            m = along * (w0 + w1) / 2
            f.box((m, 0.03, 0.02), (w1 - w0, 0.34, 0.07), "st_white", bevel=0.012, lv=1)
            f.box((m, 0.03, 0.050), (w1 - w0 - 0.12, 0.17, 0.022), glow, bevel=0.0, lv=1)


def ribs(q, hw, h, ch, a, b, step=BAY, keep=()):
    """The dark steel skeleton in sight: a frame over both sloped edges between two fields of the lining, with knees at wall and ceiling,
    and a beam under the ceiling between them; keep = (w0, w1) stretches without the beam."""
    vw, half = h - ch, hw - ch
    spans = bays(a, b, step)
    for i, _ in fields(a, b, step)[1:]:
        w = spans[i][0]
        for s in (-1, 1):
            inner = [(half - 0.22, h - 0.050), (half - 0.16, h - 0.092), (half + 0.05, h - 0.190), (hw - 0.170, vw + 0.030), (hw - 0.090, vw - 0.025)]
            outer = [(hw + 0.02, vw - 0.025), (hw + 0.02, vw + 0.005), (half + 0.01, h + 0.02), (half - 0.22, h + 0.02)]
            q.plate([(s * u, v) for u, v in inner + outer], w - 0.036, w + 0.036, "st_frame", 0.007, lv=1)
        if not any(k0 - 0.1 < w < k1 + 0.1 for k0, k1 in keep):
            q.span((-(half - 0.21), half - 0.21), (h - 0.085, h + 0.015), (w - 0.033, w + 0.033), "st_frame", 0.006, lv=1)


def ceiling(q, hw, h, ch, a, b, key, step=BAY, keep=()):
    """Large plates from rib to rib with a raised strip down the middle, a duct and a conduit; keep = (w0, w1) stretches that stay empty."""
    if q.lod:
        return
    spans = bays(a, b, step)
    half = hw - ch
    f = q.sub(bone_frame((0, h, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)))         # x across, y along w, z down
    for i, j in fields(a, b, step):
        w0, w1 = spans[i][0], spans[j - 1][1]
        if any(w1 > k0 and w0 < k1 for k0, k1 in keep):
            f.panel((-half, half), (w0, w1), (-0.02, 0.022), "st_white", bevel=0.008, lv=0)
            continue
        for s in (-1, 1):
            f.panel(tuple(sorted((s * 0.35, s * half))), (w0, w1), (-0.02, 0.028), "st_white", bevel=0.008, lv=0)
        low = w0
        for k in [k for k in range(i, j) if k in FANS.get(key, {})] + [None]:
            high = w1 if k is None else spans[k][0]
            if high - low > 0.01:
                f.panel((-0.35, 0.35), (low, high), (-0.02, 0.040), "st_shell", bevel=0.01, lv=0)
            if k is not None:
                fan_well(f, *spans[k])
                low = spans[k][1]
    if any(keep):
        return
    u = half - 0.14
    f.tube((u, a, 0.13), (u, b, 0.13), 0.085, "st_cloth", 16, chamfer=0, lv=0)
    bundle(f, [(-u, a, 0.07), (-u, b, 0.07)], key)


def bundle(f, points, key, count=5, r=0.017, clamp=0.9):
    """Closed conduit along a straight line of the frame (local z = away from the surface); `count` and `r` of the cables it stands for
    give its width."""
    if f.lod:
        return
    a, b = Vector(points[0]), Vector(points[-1])
    d = (b - a).normalized()
    size = d * (b - a).length + d.cross(Vector(Z)) * (count * r * 1.5)
    f.box(tuple((a + b) / 2 + Vector((0, 0, -0.005))), (abs(size.x), abs(size.y), 0.075), "st_shell", bevel=0.012, lv=0)


# ------------------------------------------------------------------ racks: frame x along the wall, y up, z into the room
def plinth(f, a, b, deep):
    """Foot of everything that stands along a wall: dark steel with a rust orange band, as on the ground equipment."""
    f.span((a, b), (-0.03, 0.10), (-0.02, deep), "st_frame", 0.0, lv=0)
    if f.lod == 0:
        f.span((a + 0.004, b - 0.004), (0.058, 0.084), (deep - 0.01, deep + 0.006), "st_band", 0.0)


def rack(f, wide, high, kind, key, deep=L.RACK):
    """One wall rack of the given kind, standing on the floor: a white cabinet with flush doors."""
    hw = wide / 2 - 0.012
    plinth(f, -hw + 0.012, hw - 0.012, deep - 0.055)
    f.span((-hw, hw), (0.10, high), (-0.02, deep - 0.03), "st_white", 0.012, lv=1)
    if f.lod:
        return
    v, z = (0.112, high - 0.012), deep - 0.03
    {"drawers": _drawers, "bags": _bags, "instruments": _instruments, "locker": _locker, "vent": _vent, "power": _power,
     "plants": _plants}[kind](f, dice("rack", key), hw - 0.012, *v, z)


def _door(f, u, v, z, color="st_white"):
    """One large door, flush with the front of the rack."""
    f.span((u[0] + 0.005, u[1] - 0.005), (v[0] + 0.005, v[1] - 0.005), (z - 0.01, z + 0.026), color, 0.010, 2)


def _cabinet(f, iw, lo, hi, z, lower="st_white", upper="st_white"):
    """Doors below and above the dark grip channel that runs across the rack; wide racks have two bays."""
    f.span((-iw + 0.005, iw - 0.005), (GRIP_Y - GRIP - 0.01, GRIP_Y + GRIP + 0.01), (z - 0.01, z + 0.006), "st_frame", 0.0)
    n = 2 if iw > 0.85 else 1
    for i in range(n):
        u = (-iw + 2 * iw / n * i, -iw + 2 * iw / n * (i + 1))
        _door(f, u, (lo, GRIP_Y - GRIP), z, lower)
        _door(f, u, (GRIP_Y + GRIP, hi), z, upper)


def _drawers(f, rnd, iw, lo, hi, z):
    """Stores: plain white."""
    _cabinet(f, iw, lo, hi, z)


def _bags(f, rnd, iw, lo, hi, z):
    """Soft goods: fabric front above the grip."""
    _cabinet(f, iw, lo, hi, z, upper="st_cloth")


PICTURES = ("glow_plan", "glow_curves", "glow_dials", "glow_curves")


def screen(f, x, y, w, h, z, key, glow=None, tilt=0):
    """Display: dark glass in a steel frame, on it one lit field. The game's texture draws the picture: plan, curves or dials."""
    glow = glow or dice("screen", key).choice(PICTURES)
    g = f.sub(trs((x, y, z), (tilt, 0, 0)))
    g.box((0, 0, 0.0), (w, h, 0.05), "st_frame", bevel=0.01, lv=1)
    g.box((0, 0, 0.024), (w - 0.05, h - 0.05, 0.012), "st_screen", bevel=0, lv=1)
    if f.lod == 0:
        g.box((0, 0, 0.0325), (w - 0.074, h - 0.074, 0.008), glow, bevel=0)


def _keys(f, rnd, x, y, z, cols, rows, step=0.045):
    """Input field: one dark touch pad as large as the keys it stands for."""
    f.box((x, y, z), (step * cols, step * rows, 0.022), "st_dark", bevel=0)


def _instruments(f, rnd, iw, lo, hi, z):
    """Electronics: one large display at eye height in a grey front."""
    _cabinet(f, iw, lo, hi, z, upper="st_shell")
    screen(f, 0, 1.58, min(1.10, 2 * iw - 0.24), 0.56, z + 0.018, rnd.random())


def _locker(f, rnd, iw, lo, hi, z):
    """Suits and tall things: two doors over the whole height, the grip channel stands between them."""
    f.span((-GRIP - 0.01, GRIP + 0.01), (lo + 0.005, hi - 0.005), (z - 0.01, z + 0.006), "st_frame", 0.0)
    for s in (-1, 1):
        _door(f, tuple(sorted((s * GRIP, s * iw))), (lo, hi), z)


def _vent(f, rnd, iw, lo, hi, z):
    """Air: grey front below, where the filters are."""
    _cabinet(f, iw, lo, hi, z, lower="st_shade")


def _power(f, rnd, iw, lo, hi, z):
    """Batteries and breakers: a rust orange edge band over the doors."""
    _cabinet(f, iw, lo, hi - 0.07, z)
    f.span((-iw + 0.005, iw - 0.005), (hi - 0.065, hi - 0.005), (z - 0.01, z + 0.026), "st_band", 0.006)


def _plants(f, rnd, iw, lo, hi, z):
    """Small garden: three plain trays with large leaves under a mint light."""
    f.span((-iw, iw), (lo, hi), (z - 0.01, z + 0.006), "st_frame", 0.0)
    n = 3
    h = (hi - lo) / n
    for i in range(n):
        y = lo + h * i
        f.box((0, y + 0.085, z + 0.025), (2 * iw - 0.02, 0.15, 0.12), "st_white", bevel=0.014, seg=2)
        f.box((0, y + h - 0.018, z + 0.010), (2 * iw - 0.12, 0.028, 0.060), "glow_mint", bevel=0)
        for k in range(5):
            x = -iw + 0.20 + k * (2 * iw - 0.40) / 4 + rnd.uniform(-0.03, 0.03)
            tall = rnd.uniform(0.24, h - 0.26)
            for a in (-24, 0, 24):
                d = Vector((math.sin(math.radians(a)), math.cos(math.radians(a)), 0))
                b = Vector((x, y + 0.14, z + 0.03 + a * 0.0006))
                w = Vector((d.y, -d.x, 0)) * 0.040
                rings = []
                for up, half, thick in ((0, 0.45, 0.012), (0.35, 0.95, 0.022), (0.70, 0.80, 0.020), (1, 0.12, 0.012)):
                    c, t = b + d * tall * up * (1 - abs(a) * 0.008), Vector((0, 0, thick))
                    rings.append([c - w * half, c + w * half, c + w * half + t, c - w * half + t])
                f.loft(rings, "leaf", 0.0)


# ------------------------------------------------------------------ doors and signs: frame on the wall, z into the room
def door_frame(f, glow="glow_mint", accent="st_mint"):
    """Heavy plain frame round a door opening with a light line; the opening itself stays 1.8 x 2.5 m."""
    a, out = DW + 0.006, DW + 0.13
    top = DH + 0.006
    for s in (-1, 1):
        f.span((s * a, s * out), (0.0, top), (-0.03, 0.065), "st_frame", 0.012, lv=1)
        f.plate([(s * (out - 0.004), 0.004), (s * (out + 0.055), 0.004), (s * (out + 0.055), DH - 0.05), (s * (out - 0.004), DH + 0.006)], -0.02, 0.035, "st_band", 0.0, lv=0)
        f.box((s * (a + 0.055), 1.25, 0.066), (0.022, 1.9, 0.012), glow, bevel=0, lv=0)
    f.span((-out, out), (top - 0.001, DH + 0.10), (-0.03, 0.07), "st_frame", 0.012, lv=1)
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
        if q.lod == 0:
            for i in range(3):                                  # guide light between the ribs
                w = a + 0.22 + (i + 0.5) * (b - a - 0.44) / 3
                q.span((s * (DW - 0.003), s * (DW + 0.02)), (0.10, 0.14), (w - 0.12, w + 0.12), "glow_mint", 0.0)
    q.span((-DW, DW), (DH, DH + 0.09), (a, b), "st_white", 0.0, lv=1)
    q.box((0, DH - 0.004, (a + b) / 2), (0.5, 0.02, (b - a) * 0.7), "glow_panel", bevel=0, lv=0)


def sign_plate(f, wide=1.75, accent="st_mint"):
    """Dark plate the game writes the name of the room on; its middle = the sign anchor."""
    y = L.SIGN_Y
    f.box((0, y, 0.012), (wide, 0.27, 0.05), "st_frame", bevel=0.01, lv=1)
    f.box((0, y, 0.033), (wide - 0.05, 0.22, 0.02), "st_screen", bevel=0, lv=1)
    for s in (-1, 1):
        f.box((s * (wide / 2 + 0.035), y, 0.015), (0.05, 0.27, 0.05), accent, bevel=0, lv=0)


def room_shell(r, p, room, key, end="wall", keep=(), cols=4, glow="glow_panel"):
    """Everything of a room that is the same everywhere. end = wall | open (the caller builds the far wall)."""
    q = room_pen(p, room)
    a, b = room.a, room.b
    wells = [sum(bays(a + 0.02, b - 0.02)[i]) / 2 for i in sorted(FANS.get(key, {}))]
    lining(q, room.half, room.high, room.chamfer, a, b, cols=cols, wells=wells)
    fans(r, room, key)
    cross_wall(q, room.half, room.high, room.chamfer, a, True, -1)
    if end == "wall":
        cross_wall(q, room.half, room.high, room.chamfer, b, False, 1)
    light_bands(q, room.half, room.high, room.chamfer, a + 0.02, b - 0.02, glow=glow)
    ribs(q, room.half, room.high, room.chamfer, a + 0.02, b - 0.02, keep=keep)
    ceiling(q, room.half, room.high, room.chamfer, a + 0.02, b - 0.02, key, keep=keep)
    f = end_pen(p, room, a, False)
    door_frame(f)
    if p.tool.lod == 0:                                     # one large plate on a dark skirting left and right of the door
        for s in (-1, 1):
            lo, hi = sorted((s * (DW + 0.20), s * (room.half - 0.02)))
            n = max(1, round((hi - lo) / 1.3))
            f.span((lo + 0.006, hi - 0.006), (-0.02, 0.10), (-0.01, 0.030), "st_frame", 0.0)
            for k in range(n):
                f.panel((lo + (hi - lo) / n * k, lo + (hi - lo) / n * (k + 1)), (0.10, min(2.36, room.high - room.chamfer - 0.02)), (-0.01, 0.024), "st_white", bevel=0.008)
    return q


def hatch(f, y=1.25, r=0.78, accent="st_orange"):
    """Shut round hatch on a wall: collar, plain lid with four dogs, hand wheel, dark porthole, warning stripe."""
    c = (0, y, 0)
    f.ring(c, Z, r, r + 0.15, -0.02, 0.09, "st_frame", 40, 0.015, lv=1)
    f.lathe(c, Z, [(r + 0.02, -0.01), (r + 0.02, 0.035), (r - 0.06, 0.055), (r * 0.5, 0.095), (0, 0.105)], "st_white", 40, lv=1)
    if f.lod:
        return
    for k in range(4):                                      # dogs that hold the lid
        a = math.radians(90 * k + 45)
        g = f.sub(trs((math.cos(a) * (r + 0.01), y + math.sin(a) * (r + 0.01), 0.05), (0, 0, math.degrees(a))))
        g.box((0.0, 0, 0.018), (0.20, 0.11, 0.085), "st_metal", bevel=0.010)
    f.ring(c, Z, 0.20, 0.25, 0.14, 0.19, accent, 24, 0.008)
    f.tube((0, y, 0.09), (0, y, 0.19), 0.06, "st_dark", 12)
    for k in range(3):
        a = math.radians(120 * k + 90)
        f.rail([(0, y, 0.165), (math.cos(a) * 0.22, y + math.sin(a) * 0.22, 0.165)], 0.020, accent, 0, 6)
    f.ring((0, y + 0.44, 0.06), Z, 0.085, 0.13, 0.0, 0.065, "st_seam", 18, 0.0)
    f.tube((0, y + 0.44, 0.06), (0, y + 0.44, 0.108), 0.088, "st_screen", 16, chamfer=0)
    f.box((0, y + r + 0.27, 0.012), (1.1, 0.12, 0.03), "st_hazard", bevel=0)
