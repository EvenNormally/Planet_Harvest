"""Orbital station, upgrade room: turntable with two hanging robot arms, five desks, beam test stand, pack rack.

The bought piece is shown on the turntable: nothing but the heads of the arms may reach into the cylinder of radius 1.0 m and height
1.6 m above ST_Turntable. The lamps ST_Level_01 .. _05 stand on the fixed rim towards the door."""
import math

from mathutils import Matrix, Vector

import station_layout as L
from sta_ankunft import band, strip as _strip
from sta_innen import DH, DW, _keys, bundle, rack, room_shell, screen
from station_kit import Pen, X, Y, Z, bone_frame, dice, end_pen, room_pen, wall_pen

ROOM = L.UPGRADES


class Split(Pen):
    """Pen that draws everything that glows on a part of its own (`light`): the game dims and wakes it."""

    def __init__(self, part, m, inside, light):
        super().__init__(part, m, inside)
        self.light = light

    def sub(self, m):
        return Split(self.p, self.m @ m, self.inside, self.light)

    def put(self, geo, m, color, *rest, **more):
        if color.startswith("glow_"):
            Pen(self.light, self.m, self.inside).put(geo, m, color, *rest, **more)
        else:
            super().put(geo, m, color, *rest, **more)


def spun(q, degrees):
    return q.sub(Matrix.Rotation(math.radians(degrees), 4, 'Z'))


def bank(f, r):
    """Five stage lamps on the fixed rim of the turntable, towards the door; number 1 is the left one for who comes in.
    f: z up, 90 degrees = to the door."""
    low, high = Vector((1.800, 0.030)), Vector((1.655, 0.122))                  # (radius, height) of the slanted front
    up = (high - low).normalized()
    out = Vector((up.y, -up.x))

    def at(s, n):
        return tuple(low + up * s + out * n)
    f.sector([(1.545, 0.003), (1.800, 0.003), tuple(low), tuple(high), (1.545, 0.122)], 59, 121, "st_floor_dark", 16, lv=1)
    for i in range(5):
        a = 90 + (2 - i) * L.LEVEL_STEP
        if f.lod == 0:
            f.sector([at(0.060, -0.006), at(0.060, 0.005), at(0.160, 0.005), at(0.160, -0.006)], a - 4.9, a + 4.9, "st_black", 4)
            t = math.radians(a)
            d = Vector((math.cos(t), math.sin(t), 0))
            x, z = at(0.030, 0.0)
            n, v = d * out.x + Vector((0, 0, out.y)), d * up.x + Vector((0, 0, up.y))
            g = f.sub(bone_frame(d * x + Vector((0, 0, z)), v.cross(n), v, n))
            g.text(str(i + 1), 0.036, "st_white", 0.004, 0.004)
            for k in range(i + 1):                                              # as many marks as the number
                g.box((0.050 + 0.016 * k, 0, 0.001), (0.008, 0.026, 0.008), "st_orange" if i == 4 else "st_mint", bevel=0)
        spot = tuple(f.at((L.LEVEL_R * math.cos(math.radians(a)), L.LEVEL_R * math.sin(math.radians(a)), L.LEVEL_Y)))
        lamp = r.part(f"ST_Level_{i + 1:02d}", spot)
        Pen(lamp, f.m, True).sector([at(0.072, 0.001), at(0.072, 0.012), at(0.078, 0.017), at(0.142, 0.017), at(0.148, 0.012), at(0.148, 0.001)],
                                    a - 4.1, a + 4.1, "glow_lamp", 4, lv=1)
    if f.lod == 0:
        for a in (59, 121):                                                     # cheeks at both ends
            f.sector([(1.560, 0.009), (1.812, 0.009), (1.812, 0.040), (1.662, 0.134), (1.560, 0.134)], a - 0.9, a + 0.9, "st_orange", 1)
        f.sector([(1.560, 0.118), (1.585, 0.118), (1.585, 0.1275), (1.560, 0.1275)], 62, 118, "glow_mint", 16)


def feed(f, side):
    """Low ramp over the energy cables between the turntable and the desk on this side; x = away from the table, z up."""
    g = spun(f, 0 if side > 0 else 180)
    a, b = 1.585, 3.075
    h = g.sub(bone_frame((0, 0, 0), Y, Z, X))
    h.plate([(-0.20, -0.014), (0.20, -0.014), (0.135, 0.024), (-0.135, 0.024)], a, b, "st_shade", 0.0, lv=1)
    if f.lod:
        return
    g.span((a + 0.05, b - 0.04), (-0.016, 0.016), (0.010, 0.0285), "glow_mint", 0.0)
    m = 6
    for k in range(m):
        x = 1.665 + (b - 1.665) * (k + 0.5) / m
        for s in (-1, 1):
            g.span((x - 0.095, x + 0.095), (s * 0.028, s * 0.118), (0.012, 0.0300), "st_floor_dark" if k % 2 else "st_dark", 0.0)
            for e in (-1, 1):
                g.screw((x + e * 0.075, s * 0.073, 0.0300), Z, 0.007, "st_metal")
    g.box((1.655, 0, 0.040), (0.10, 0.22, 0.070), "st_dark", bevel=0)            # plug at the table
    g.box((1.655, 0, 0.076), (0.05, 0.14, 0.008), "st_orange", bevel=0)


def jaw(r, t, f, index):
    """Clamping jaw in a slot of the table: x = outwards, z up. At rest it stands outside the free cylinder of the shown piece, the
    game slides it L.JAW_IN towards the middle until it touches."""
    top = L.TABLE_Y
    g = spun(f, 90 * index)
    way = tuple(round(c, 6) + 0.0 for c in g.turn @ Vector((-1, 0, 0)))
    m = r.moving(f"ST_Jaw_{index + 1:02d}", tuple(g.at((1.185, 0, top))), t, "Slide", way, L.JAW_IN, "clamp", "clamps the piece")
    g = Pen(m, g.m, True)
    if g.lod:
        return
    side = g.sub(bone_frame((0, 0, top), X, Z, (0, -1, 0)))
    g.span((1.050, 1.270), (-0.018, 0.018), (top - 0.016, top + 0.010), "st_metal", 0.0)                 # foot in the slot
    side.plate([(1.062, 0.004), (1.290, 0.004), (1.290, 0.045), (1.185, 0.070), (1.145, 0.150), (1.062, 0.150)], -0.062, 0.062, "st_white", 0.008)
    side.plate([(1.150, 0.045), (1.250, 0.030), (1.250, 0.062), (1.188, 0.078), (1.156, 0.140)], -0.0675, 0.0675, "st_orange", 0.0)
    g.span((1.040, 1.068), (-0.055, 0.055), (top + 0.030, top + 0.143), "st_dark", 0.0)
    for k in range(4):
        g.span((1.033, 1.050), (-0.049, 0.049), (top + 0.038 + 0.026 * k, top + 0.054 + 0.026 * k), "st_black", 0.0)
    g.tube((1.280, 0, top + 0.026), (1.320, 0, top + 0.026), 0.015, "st_metal", 8, chamfer=0)
    g.tube((1.310, 0, top + 0.026), (1.334, 0, top + 0.026), 0.020, "st_dark", 6, chamfer=0)
    g.box((1.103, 0, top + 0.150), (0.040, 0.070, 0.010), "glow_mint", bevel=0)


def cog(pen, teeth, root, tip, z0, z1, color, phase=0.0):
    """Teeth round the local z axis, the first one on the x axis (phase in teeth): each a wedge that starts inside the body."""
    step = 2 * math.pi / teeth
    for k in range(teeth):
        a = (k + phase) * step
        c, s = math.cos(a), math.sin(a)
        rows = [(root, 0.0195), (tip, 0.0115)]
        out = [(rad * c - e * h * s, rad * s + e * h * c) for rad, h, e in ((rows[0][0], rows[0][1], -1), (rows[1][0], rows[1][1], -1), (rows[1][0], rows[1][1], 1), (rows[0][0], rows[0][1], 1))]
        pen.plate(out, z0, z1, color, 0.0, lv=0)


def drive(r, p, f):
    """Motor beside the turntable; its pinion meshes with the toothed rim. ST_Turntable_Contact = where the teeth meet: the game
    reads the ratio from it."""
    small = L.GEAR_R * L.PINION_TEETH / L.GEAR_TEETH
    g = spun(f, L.PINION_AT)
    c = L.GEAR_R + small
    at = tuple(g.at((c, 0, 0.170)))
    m = r.moving("ST_Turntable_Pinion", at, None, "Turn", Y, -360.0 * L.GEAR_TEETH / L.PINION_TEETH, "table", "drives the toothed rim, turns against the table")
    q = Pen(m, g.m, True).move(c, 0, 0)
    q.tube((0, 0, 0.128), (0, 0, 0.206), 0.040, "st_metal", 12, chamfer=0, lv=0)
    q.tube((0, 0, 0.151), (0, 0, 0.189), small - 0.019, "st_metal", 24, chamfer=0, lv=0)
    if q.lod == 0:
        cog(q, L.PINION_TEETH, small - 0.024, small + 0.0125, 0.152, 0.188, "st_metal", 0.5)
        for k in range(3):
            h = spun(q, 120 * k)
            h.tube((0.085, 0, 0.180), (0.085, 0, 0.1925), 0.016, "st_dark", 8, chamfer=0)
    g = g.move(c, 0, 0)
    g.tube((0, 0, -0.02), (0, 0, 0.128), 0.105, "st_frame", 20, chamfer=0.006, lv=0)
    if g.lod == 0:
        g.hoop((0, 0, 0), Z, 0.100, 0.1095, 0.064, 0.086, "st_orange", 20)
        g.span((0.095, 0.215), (-0.050, 0.050), (-0.02, 0.105), "st_frame", 0.0)                         # terminal box, guard over the back of the pinion
        g.span((0.205, 0.224), (-0.034, 0.034), (0.030, 0.080), "st_orange", 0.0)
        g.sector([(small + 0.030, 0.090), (small + 0.044, 0.090), (small + 0.044, 0.222), (0.060, 0.222), (0.060, 0.211), (small + 0.030, 0.211)], -75, 75, "st_hazard", 10)
        g.span((0.150, 0.190), (-0.030, 0.030), (0.080, 0.218), "st_frame", 0.0)
    r.anchor("ST_Turntable_Contact", tuple(spun(f, L.PINION_AT).at((L.GEAR_R, 0, 0.170))), p, (0, 0, 1))


def turntable(r, p):
    q = room_pen(p, ROOM)
    w, R, top = L.TABLE_W, L.TABLE_RADIUS, L.TABLE_Y
    q.lathe((0, 0, w), Y, [(R + 0.12, 0.003), (R + 0.12, 0.05), (R + 0.06, 0.115), (R - 0.10, 0.115), (R - 0.10, 0.003)], "st_shade", 56, lv=1)
    up = bone_frame((0, 0, w), X, (0, 0, -1), Y)
    f = q.sub(up)
    bank(f, r)
    for side in (-1, 1):
        feed(f, side)
    if q.lod == 0:
        q.ring((0, 0, w), Y, R + 0.066, R + 0.096, 0.06, 0.098, "glow_mint", 56, 0.0)
        for k in range(36):                                                     # screws of the rim
            a = 10 * k + 5
            if abs(a - 90) < 36:
                continue
            g = spun(f, a)
            if abs(a - L.PINION_AT) > 6:
                g.screw((1.612, 0, 0.0585), (0.735, 0, 0.678), 0.011, "st_seam")
        for k in range(24):                                                     # warning ring round the stage
            f.sector([(1.900, -0.008), (2.030, -0.008), (2.030, 0.005), (1.900, 0.005)], 15 * k + 0.4, 15 * k + 14.6, "st_frame" if k % 2 else "st_hazard", 3)
    t = r.moving("ST_Turntable_Top", L.place(ROOM, 0, top, w), None, "Turn", Y, 360.0, "table", "turns the piece that is worked on")
    q = room_pen(t, ROOM)
    rim = [(0, 0.132), (R - 0.03, 0.132), (R, 0.150), (R, top - 0.012), (R - 0.012, top), (R - 0.10, top), (R - 0.115, top - 0.014), (R - 0.14, top - 0.014), (R - 0.155, top)]
    if q.lod:
        q.lathe((0, 0, w), Y, [*rim, (0, top)], "st_floor_light", 56, lv=1)
    else:
        f = q.sub(up)
        f.turned([*rim, (R - 0.155, top - 0.030), (0.575, top - 0.030), (0.575, top), (0, top)], "st_floor_light", 72)
        f.hoop((0, 0, 0), Z, R - 0.136, R - 0.118, top - 0.03, top - 0.006, "glow_mint", 72)
        f.hoop((0, 0, 0), Z, 0.565, R - 0.147, top - 0.042, top - 0.020, "st_black", 72)
        inner, outer, half = 0.590, R - 0.163, 0.026
        for k in range(12):                                                     # twelve plates, the slots between them are real
            g = spun(f, 30 * k)
            rows = []
            for rad in (inner, outer):
                a = math.asin(half / rad)
                rows.append([(rad * math.cos(a + (math.radians(30) - 2 * a) * i / 6), rad * math.sin(a + (math.radians(30) - 2 * a) * i / 6)) for i in range(7)])
            _strip(g, *rows, top - 0.030, top, "st_floor_light" if k % 2 else "st_shade")
            h = spun(g, 15)
            for rad in (0.72, 0.90):
                h.tube((rad, 0, top - 0.008), (rad, 0, top + 0.0030), 0.016, "st_dark", 8, chamfer=0)
            for s in (-1, 1):
                h.screw((1.235, s * 0.20, top), Z, 0.010, "st_seam")
            h.sector([(1.262, top - 0.008), (1.270, top - 0.008), (1.270, top + 0.0032), (1.262, top + 0.0032)], -6, 6, "st_dark", 3)
            if k % 3:
                g.span((0.640, 1.290), (-0.007, 0.007), (top - 0.026, top - 0.012), "glow_mint", 0.0)
        # hub: scale, connector for energy and data
        f.hoop((0, 0, 0), Z, 0.520, 0.545, top - 0.01, top + 0.0032, "st_metal", 64)
        f.hoop((0, 0, 0), Z, 0.36, 0.44, top - 0.01, top + 0.006, "st_white", 56)
        for k in range(36):
            spun(f, 10 * k).span((0.460, 0.505 if k % 3 == 0 else 0.485), (-0.004, 0.004), (top - 0.008, top + 0.0032), "st_dark" if k % 9 else "st_orange", 0.0)
        for k in range(6):
            f.sector([(0.255, top - 0.01), (0.295, top - 0.01), (0.295, top + 0.004), (0.255, top + 0.004)], 60 * k + 5, 60 * k + 55, "glow_mint", 5)
            a = math.radians(60 * k + 30)
            f.tube((0.085 * math.cos(a), 0.085 * math.sin(a), top - 0.004), (0.085 * math.cos(a), 0.085 * math.sin(a), top + 0.009), 0.014, "st_foil", 8, chamfer=0)
        f.hoop((0, 0, 0), Z, 0.140, 0.180, top - 0.01, top + 0.006, "st_metal", 40)
        f.tube((0, 0, top - 0.01), (0, 0, top + 0.004), 0.130, "st_dark", 24, chamfer=0)
        f.tube((0, 0, top - 0.004), (0, 0, top + 0.009), 0.040, "glow_mint", 12, chamfer=0)
        cog(f, L.GEAR_TEETH, R - 0.006, L.GEAR_R + 0.0125, 0.155, 0.185, "st_metal", L.PINION_AT / 360 * L.GEAR_TEETH)     # toothed rim, one tooth at the pinion
    for k in range(4):
        jaw(r, t, q.sub(up), k)
    r.anchor("ST_Turntable", L.place(ROOM, 0, top, w), t, (0, 0, 1))
    drive(r, p, room_pen(p, ROOM).sub(up))


def arm(r, p, name, s):
    """Hanging arm, folded under the ceiling. Joint axes: Base and Head about y, the three between them about x."""
    w = L.ARM_W[name]
    frame = bone_frame((0, 0, w), (s, 0, 0), Y, (0, 0, s))              # x away from the middle of the room, z = joint axis
    S, E, W = Vector((L.ARM_U, L.ARM_SHOULDER_Y, 0)), Vector((*L.ARM_ELBOW, 0)), Vector((*L.ARM_WRIST, 0))
    N = Vector((W.x, L.ARM_NECK_Y, 0))
    f = room_pen(p, ROOM).sub(frame)
    top = ROOM.high
    # mount on the ceiling
    f.box((S.x, top - 0.02, 0), (0.86, 0.07, 0.86), "st_shade", bevel=0.02, lv=1)
    f.ring((S.x, top, 0), Y, 0.29, 0.38, -0.12, -0.03, "st_metal", 32, 0.01, lv=0)
    if f.lod == 0:
        drag_chain(f, S.x, top)
    if f.lod == 0:
        for k in range(4):
            a = math.radians(45 + 90 * k)
            f.screw((S.x + math.cos(a) * 0.50, top - 0.055, math.sin(a) * 0.50), (0, -1, 0), 0.026, "st_seam")

    def joint(part, parent, at, axis, amount, signal, hint, both=False, back=0.0):
        """back = how far the joint also goes the other way (degrees)."""
        m = r.moving(f"ST_Arm{name}_{part}", tuple(f.at(at)), parent, "Turn", axis, amount, signal, hint, both)
        if back and r.lod == 0:
            r.motion[m.name]["range"] = sorted((-math.copysign(back, amount), amount))
        return m, room_pen(m, ROOM).sub(frame)
    white, dark, metal = "st_white", "st_dark", "st_metal"
    base, q = joint("Base", None, (S.x, top - 0.06, 0), Y, 100.0, f"arm{name}_base", "slews the arm", True)
    q.tube((S.x, top - 0.062, 0), (S.x, top - 0.25, 0), 0.265, white, 32, chamfer=0.02, lv=1)
    q.ring((S.x, top - 0.17, 0), Y, 0.25, 0.283, -0.02, 0.02, "st_orange", 32, 0.0, lv=0)
    q.tube((S.x, top - 0.24, 0), (S.x, top - 0.31, 0), 0.20, dark, 24, chamfer=0, lv=0)
    for e in (-1, 1):
        q.plate(q.out((S.x, S.y, 0.155), (S.x - 0.19, top - 0.29), (S.x + 0.19, top - 0.29)), *sorted((e * 0.150, e * 0.215)), white, 0.012, lv=1)
        q.tube((S.x, S.y, e * 0.20), (S.x, S.y, e * 0.235), 0.095, "st_orange", 20, chamfer=0.006, lv=0)
        q.tube((S.x, S.y, e * 0.23), (S.x, S.y, e * 0.246), 0.05, dark, 6, chamfer=0, lv=0)
        q.tube((S.x, S.y, e * 0.143), (S.x, S.y, e * 0.1505), 0.118, "st_black", 20, chamfer=0, lv=0)        # gap of the bearing
    # motor of the shoulder, its cable comes down from the ceiling mount
    q.tube((S.x, S.y, 0.235), (S.x, S.y, 0.335), 0.082, "st_frame", 16, chamfer=0.006, lv=0)
    if q.lod == 0:
        q.hoop((S.x, S.y, 0.300), Z, 0.078, 0.0865, -0.010, 0.010, "st_orange", 16)
        q.hose([(S.x + 0.06, top - 0.20, 0.235), (S.x + 0.06, top - 0.20, 0.300), (S.x + 0.05, S.y + 0.115, 0.300), (S.x + 0.03, S.y + 0.055, 0.300)], 0.017, "st_black", 0.05, 6)

    def Z_(z):
        return Vector((0, 0, z))

    def link(q, a, b, r0, half0, half1, r1):
        """Joint drum at a, tapered box towards b, open fork round b."""
        d = (b - a).normalized()
        n = Vector((-d.y, d.x, 0))
        q.tube(a - Vector((0, 0, half0)), a + Vector((0, 0, half0)), r0, dark, 24, lv=1)
        q.ring(a, Z, r0 - 0.01, r0 + 0.012, -half0 * 0.45, half0 * 0.45, metal, 24, 0.0, lv=0)
        e = b - d * (r1 + 0.075)
        secs = []
        for c, h, t in ((a + d * r0 * 0.55, r0 * 0.80, half0 * 0.80), (a + d * (r0 + 0.12), r0 * 0.88, half0 * 0.92), (e, r1 * 0.95, half1 + 0.045)):
            secs.append([tuple(c + n * h * v + Vector((0, 0, t * u))) for u, v in ((-0.7, -1), (0.7, -1), (1, -0.6), (1, 0.6), (0.7, 1), (-0.7, 1), (-1, 0.6), (-1, -0.6))])
        q.loft(secs, white, 0.008, lv=1)
        for u in (-1, 1):
            lo, hi = sorted((u * (half1 + 0.006), u * (half1 + 0.052)))
            c0 = e - d * 0.05
            q.plate(q.out((b.x, b.y, r1 * 1.02), *[(c0.x + n.x * r1 * k, c0.y + n.y * r1 * k) for k in (-0.92, 0.92)]), lo, hi, white, 0.008, lv=1)
            q.tube(b + Vector((0, 0, u * (half1 + 0.045))), b + Vector((0, 0, u * (half1 + 0.072))), r1 * 0.68, "st_orange", 18, chamfer=0.004, lv=0)
            q.tube(b + Vector((0, 0, u * (half1 + 0.068))), b + Vector((0, 0, u * (half1 + 0.082))), r1 * 0.34, dark, 6, chamfer=0, lv=0)
        if q.lod == 0:
            mid = a.lerp(e, 0.55)
            m = q.sub(bone_frame(mid, d, n, d.cross(n)))
            x0, x1 = r0 + 0.12, (e - a).length                          # the covers clear the taper of the link at both ends
            side = [half0 * 0.92 + (half1 + 0.045 - half0 * 0.92) * (x1 * 0.55 + k - x0) / (x1 - x0) for k in (-0.15, 0.15)]
            lo, hi = min(side) - 0.02, max(side) + 0.008
            for u in (-1, 1):
                m.box((0, 0, u * (lo + hi) / 2), (0.30, r1 * 0.9, hi - lo), "st_shell", bevel=0)
            m.box((-0.06, 0, hi - 0.004), (0.12, 0.035, 0.022), "st_mint", bevel=0)
            # hoses: along the link, and through the hollow axle at b into the next link (the far half is drawn by follow())
            q.hose([a + d * (r0 + 0.10) + n * r0 * 0.55, a + d * (r0 + 0.16) + n * (r0 + 0.075), e + n * (r1 + 0.075), e + d * 0.0 + n * r1 * 0.6], 0.016, "st_black", 0.06, 6)
            z = half1 + 0.082
            back = -d * (r1 + 0.16)
            q.hose([b + back + Z_(half1 + 0.030), b + back + Z_(z + 0.050), b + Z_(z + 0.050), b + Z_(z - 0.020)], 0.015, "st_orange", 0.05, 6)
            q.tube(b - Z_(half1 + 0.080), b - Z_(half1 + 0.150), r1 * 0.62, "st_frame", 14, chamfer=0.005, lv=0)          # motor of the joint
            q.hoop(b - Z_(half1 + 0.128), Z, r1 * 0.60, r1 * 0.66, -0.007, 0.007, metal, 14)
    shoulder, q = joint("Shoulder", base, S, X, 100.0 * s, f"arm{name}_shoulder", "lowers the upper arm")
    link(q, S, E, 0.135, 0.140, 0.100, 0.115)
    elbow, q = joint("Elbow", shoulder, E, X, -60.0 * s, f"arm{name}_elbow", "opens the arm")
    if r.lod == 0:                                                      # alone it is free up to 60 degrees; the rest only with the shoulder lowered (AUDIT_GROUPS)
        r.motion[elbow.name]["range"] = sorted((0.0, -125.0 * s))
    link(q, E, W, 0.105, 0.096, 0.076, 0.090)
    wrist, q = joint("Wrist", elbow, W, X, 80.0 * s, f"arm{name}_wrist", "points the tool at the piece", back=12.0)
    q.tube(W - Vector((0, 0, 0.072)), W + Vector((0, 0, 0.072)), 0.082, dark, 20, lv=1)
    q.tube(W - Vector((0, 0.05, 0)), N + Vector((0, 0.03, 0)), 0.062, white, 18, lv=1)
    q.tube(N + Vector((0, 0.045, 0)), N + Vector((0, 0.003, 0)), 0.088, metal, 20, chamfer=0.004, lv=0)
    if q.lod == 0:                                                      # cable from the wrist into the hollow neck
        q.hose([W + Vector((0.030, 0.040, 0.066)), W + Vector((0.095, 0.040, 0.066)), N + Vector((0.115, 0.070, 0.030)), N + Vector((0.060, 0.050, 0.010))], 0.013, "st_orange", 0.05, 6)
    head, q = joint("Head", wrist, N, Y, 180.0, f"arm{name}_head", "turns the revolver" if name == "A" else "turns the nozzle", True)
    q.tube(N, N - Vector((0, 0.10, 0)), 0.098, white, 24, chamfer=0.01, lv=1)
    q.ring(N - Vector((0, 0.05, 0)), Y, 0.09, 0.108, -0.012, 0.012, "st_orange", 24, 0.0, lv=0)
    q.lathe(N, (0, -1, 0), [(0.0, 0.09), (0.088, 0.09), (0.088, 0.118), (0.058, 0.158), (0.0, 0.158)], dark, 18, lv=0)
    tilt = math.radians(L.TOOL_TILT)

    def tool(k):
        """Pen on the foot of tool k (0 = looks at the table while the arm rests); z = the direction the tool points in."""
        a = math.radians(180 + L.TOOL_STEP * k)
        out = Vector((math.cos(a), 0, math.sin(a)))
        z, x = out * math.sin(tilt) - Vector(Y) * math.cos(tilt), out * math.cos(tilt) + Vector(Y) * math.sin(tilt)
        return q.sub(bone_frame(N + out * L.TOOL_FOOT[0] - Vector(Y) * L.TOOL_FOOT[1], x, z.cross(x), z))

    def tip(anchor, g, long):
        """-y of the anchor = the direction the tool points in, +z = away from the axis of the head."""
        r.anchor(anchor, tuple(g.at((0, 0, long))), head, tuple(g.turn @ Vector(X)))
    if name == "A":                                                     # revolver: gripper, screwdriver, scanner
        for k in range(3):
            g = tool(k)
            tip(f"ST_ArmA_Tip_{k + 1}", g, L.TOOL_SCAN if k == 2 else L.TOOL_LONG)
            g.tube((0, 0, 0), (0, 0, 0.066), 0.044, white, 14, chamfer=0, lv=0)                       # coupling
            if g.lod == 0:
                g.hoop((0, 0, 0.056), Z, 0.040, 0.0475, -0.007, 0.007, "st_orange", 14)
        gripper(r, head, tool(0))
        driver(tool(1))
        scanner(tool(2))
    else:                                                               # welding nozzle on a bent neck, ring of light round it
        g = tool(0)
        tip("ST_ArmB_Tip", g, L.TOOL_LONG)
        g.lathe((0, 0, 0), Z, [(0, -0.01), (0.048, -0.01), (0.048, 0.080), (0.034, 0.110), (0.030, 0.190), (0.014, 0.262), (0.011, L.TOOL_LONG), (0, L.TOOL_LONG)], metal, 16, lv=0)
        if q.lod == 0:
            g.hoop((0, 0, 0.082), Z, 0.044, 0.068, -0.012, 0.012, "glow_orange", 18)
            g.hoop((0, 0, 0.140), Z, 0.028, 0.040, -0.016, 0.016, "st_frame", 14)
            g.box((0.075, 0, 0.030), (0.068, 0.060, 0.085), dark, bevel=0)                              # camera beside it, feed of the wire
            g.tube((0.090, 0, 0.066), (0.090, 0, 0.086), 0.017, "glow_screen", 10, chamfer=0)
            q.hose([N + Vector((0.090, -0.075, 0.0)), N + Vector((0.165, -0.080, 0.0)), N + Vector((0.130, -0.235, 0.0)), tuple(q.m.inverted() @ g.at((-0.020, 0, 0.120)))], 0.012, "st_orange", 0.05, 6)


def gripper(r, head, g):
    """Three fingers that swing out about hinges across the tool, 0 = shut."""
    g.tube((0, 0, 0.060), (0, 0, 0.118), 0.036, "st_dark", 12, chamfer=0, lv=0)
    for k in range(L.FINGERS):
        a = math.radians(360 / L.FINGERS * k)
        u, v = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
        hinge = u * 0.040 + Vector((0, 0, 0.112))
        # about this axis the finger swings away from the axis of the tool
        axis = Vector((0, 0, 1)).cross(u)
        m = r.moving(f"ST_ArmA_Finger_{k + 1}", tuple(g.at(hinge)), head, "Turn", tuple(round(c, 6) + 0.0 for c in g.turn @ axis), 26.0, "armA_grip", "opens the gripper")
        h = Pen(m, g.m, True).sub(bone_frame((0, 0, 0), u, Vector((0, 0, 1)), u.cross(Vector((0, 0, 1)))))        # x outwards, y along the tool
        if h.lod:
            continue
        h.plate([(0.030, 0.100), (0.052, 0.100), (0.078, 0.190), (0.034, L.TOOL_LONG), (0.012, L.TOOL_LONG), (0.050, 0.188)], -0.011, 0.011, "st_metal", 0.0, lv=0)
        h.box((0.0150, L.TOOL_LONG - 0.026, 0), (0.011, 0.044, 0.026), "st_black", bevel=0)
        for e in (-1, 1):
            Pen(head, h.m, True).box((0.037, 0.110, e * 0.0165), (0.030, 0.028, 0.008), "st_dark", bevel=0)


def driver(g):
    """Screwdriver with a socket."""
    g.tube((0, 0, 0.060), (0, 0, 0.165), 0.037, "st_petrol", 14, chamfer=0, lv=0)
    g.tube((0, 0, 0.160), (0, 0, 0.250), 0.015, "st_metal", 10, chamfer=0, lv=0)
    g.tube((0, 0, 0.240), (0, 0, L.TOOL_LONG), 0.025, "st_frame", 6, chamfer=0, lv=0)
    if g.lod == 0:
        g.hoop((0, 0, 0.150), Z, 0.034, 0.0415, -0.008, 0.008, "st_orange", 14)
        g.box((0.045, 0, 0.110), (0.030, 0.044, 0.070), "st_frame", bevel=0)
        g.box((0.060, 0, 0.115), (0.008, 0.018, 0.034), "glow_mint", bevel=0)


def scanner(g):
    """Scan head: a flat box with a wide lens; its beam starts at the glass."""
    g.box((0, 0, 0.115), (0.082, 0.150, 0.110), "st_shell", bevel=0.010, lv=0)
    if g.lod == 0:
        g.box((0, 0, 0.170), (0.062, 0.128, 0.018), "st_black", bevel=0)
        g.tube((0, 0, 0.165), (0, 0, 0.200), 0.026, "st_frame", 14, chamfer=0)
        g.tube((0, 0, 0.190), (0, 0, L.TOOL_SCAN - 0.004), 0.019, "glow_screen", 12, chamfer=0)
        for e in (-1, 1):
            g.box((0, e * 0.046, 0.178), (0.040, 0.016, 0.012), "glow_mint", bevel=0)
            g.box((0, e * 0.077, 0.115), (0.050, 0.010, 0.070), "st_petrol", bevel=0)


def drag_chain(f, x0, top):
    """Energy chain in a loop under the ceiling, from the cable tray to the mount of an arm (frame of the arm)."""
    y, z0, z1, x1 = top - 0.075, -0.80, -0.56, x0 + 0.16
    m, path = (z1 - z0) / 2, []
    pitch = 0.046
    for k in range(int((x1 - 1.52) / pitch)):
        path.append((1.52 + pitch * k, z0, 0.0))
    n = int(math.pi * m / pitch)
    for k in range(n + 1):
        a = -90 + 180 * k / n
        path.append((x1 + m * math.cos(math.radians(a)), (z0 + z1) / 2 + m * math.sin(math.radians(a)), a + 90))
    for k in range(1, 7):
        path.append((x1 - pitch * k, z1, 180.0))
    for k, (x, z, a) in enumerate(path):
        wide, high = (0.076, 0.060) if k % 2 else (0.066, 0.050)
        g = f.sub(Matrix.Translation(Vector((x, y, z))) @ Matrix.Rotation(math.radians(-a), 4, 'Y'))
        g.box((0, 0, 0), (0.052, high, wide), "st_dark" if k % 2 else "st_black", bevel=0)
    f.box((1.53, y + 0.010, z0), (0.10, 0.105, 0.13), "st_shade", bevel=0)
    f.box((1.53, y - 0.044, z0), (0.05, 0.010, 0.07), "glow_mint", bevel=0)
    f.box((x1 - pitch * 7, y + 0.012, z1 + 0.045), (0.12, 0.110, 0.19), "st_shade", bevel=0)
    f.tube((1.41, y + 0.004, z0), (1.50, y + 0.004, z0), 0.030, "st_orange", 10, chamfer=0, lv=0)


def trays(q):
    """Two ladder trays with cables along the ceiling, a ring of light over the turntable."""
    high, a, b = ROOM.high, ROOM.a + 0.03, ROOM.b - 0.03
    for s in (-1, 1):
        u, y = s * L.TRAY_U, high - 0.185
        for e in (-1, 1):
            q.span((u + e * 0.130 - 0.006, u + e * 0.130 + 0.006), (y, y + 0.060), (a, b), "st_white", 0.0, lv=0)
        if q.lod:
            continue
        n = 25
        for k in range(n):
            w = a + (b - a) * (k + 0.5) / n
            q.span((u - 0.128, u + 0.128), (y + 0.006, y + 0.018), (w - 0.016, w + 0.016), "st_shade", 0.0)
        for i in range(8):
            w = ROOM.a + 0.02 + (b - a) / 8 * (i + 0.5)
            for e in (-1, 1):
                q.span((u + e * 0.145 - 0.005, u + e * 0.145 + 0.005), (y - 0.006, high - 0.01), (w - 0.022, w + 0.022), "st_seam", 0.0)
            q.span((u - 0.155, u + 0.155), (y - 0.018, y - 0.004), (w - 0.014, w + 0.014), "st_seam", 0.0)
        g = q.sub(bone_frame((0, 0, 0), X, (0, 0, -1), Y))
        bundle(g, [(u, -a, y + 0.034), (u, -b, y + 0.034)], f"tray{s}", 5, 0.017, 1.17)
    if q.lod == 0:
        c = q.sub(bone_frame((0, high, L.TABLE_W), X, Z, (0, -1, 0)))
        band(c, 0.80, 1.05, -0.01, 0.060, "st_white", 72)
        for k in range(8):
            c.sector([(0.845, 0.05), (1.005, 0.05), (1.005, 0.070), (0.999, 0.076), (0.851, 0.076), (0.845, 0.070)], 45 * k + 5.5, 45 * k + 39.5, "glow_panel", 6)
            g = spun(c, 45 * k)                                                 # spots that look at the middle of the table
            g.box((0.925, 0, 0.066), (0.11, 0.09, 0.030), "st_shade", bevel=0)
            d = Vector((-0.40, 0, 1)).normalized()
            m = Vector((0.925, 0, 0.115))
            g.tube(m - d * 0.045, m + d * 0.060, 0.034, "st_dark", 12, chamfer=0)
            g.tube(m + d * 0.050, m + d * 0.066, 0.024, "glow_lamp", 10, chamfer=0)


def tool_changer(f, wide, high, first):
    """Magazine in the place of a rack: four heads for the arm in holders, drawers below."""
    hw, deep = wide / 2 - 0.012, L.RACK
    f.span((-hw + 0.03, hw - 0.03), (-0.03, 0.10), (-0.02, deep - 0.09), "st_dark", 0.0, lv=0)
    f.span((-hw, hw), (0.10, 1.00), (-0.02, deep - 0.03), "st_white", 0.012, lv=1)
    f.span((-hw + 0.012, hw - 0.012), (0.99, high - 0.012), (-0.03, 0.035), "st_shell", 0.0, lv=1)
    f.span((-hw, hw), (high - 0.17, high), (-0.02, deep - 0.01), "st_white", 0.012, lv=1)
    for s in (-1, 1):
        f.span((s * (hw - 0.05), s * (hw - 0.003)), (0.99, high - 0.16), (-0.012, deep - 0.04), "st_white", 0.0, lv=1)
    if f.lod:
        return
    z = deep - 0.03
    for i in range(2):
        for k in range(2):
            a, b = -hw + 0.02 + (hw - 0.02) * i, 0.0 + (hw - 0.02) * i
            f.span((a + 0.008, b - 0.008), (0.13 + 0.43 * k, 0.54 + 0.43 * k), (z - 0.01, z + 0.020), "st_white" if (i + k) % 2 else "st_shell", 0.008)
            f.handle(((a + b) / 2 - 0.13, 0.44 + 0.43 * k, z + 0.020), ((a + b) / 2 + 0.13, 0.44 + 0.43 * k, z + 0.020), (0, 0, 0.040), 0.011, "st_metal")
            f.box((a + 0.09, 0.20 + 0.43 * k, z + 0.020), (0.10, 0.035, 0.012), "st_orange" if i else "st_mint", bevel=0)
    f.span((-hw + 0.06, hw - 0.06), (1.03, high - 0.20), (0.02, 0.048), "st_dark", 0.0)
    f.box((0, high - 0.175, 0.17), (2 * hw - 0.20, 0.024, 0.05), "glow_panel", bevel=0)
    f.box((0, high - 0.085, deep - 0.008), (2 * hw - 0.12, 0.085, 0.014), "st_shade", bevel=0)
    f.span((-hw + 0.045, hw - 0.045), (1.700, 1.745), (0.040, 0.085), "st_metal", 0.0)
    rnd = dice("changer", first)
    for k in range(4):
        x = (k - 1.5) * (2 * hw - 0.16) / 4
        f.text(str(first + k), 0.050, "st_dark", 0.004, 0.004, (x + 0.05, high - 0.085, deep - 0.001))
        f.box((x - 0.05, high - 0.085, deep - 0.001), (0.06, 0.028, 0.010), "glow_mint" if rnd.random() < 0.7 else "glow_orange", bevel=0)
        # fork that carries the coupling
        for e in (-1, 1):
            f.box((x + e * 0.052, 1.722, 0.145), (0.022, 0.034, 0.140), "st_shade", bevel=0)
        g = f.move(x, 1.722, 0.165)
        g.lathe((0, 0, 0), Y, [(0, 0.090), (0.058, 0.090), (0.064, 0.082), (0.064, 0.030), (0.044, 0.022), (0.044, -0.030), (0.072, -0.040), (0.072, -0.120), (0.060, -0.132), (0, -0.132)], "st_white", 14)
        g.hoop((0, 0, 0), Y, 0.062, 0.0785, -0.092, -0.070, "st_orange", 14)
        g.tube((0, 0.085, 0), (0, 0.102, 0), 0.030, "st_metal", 8, chamfer=0)
        kind = (first + k) % 4
        if kind == 1:                                                           # gripper
            for i in range(3):
                a = math.radians(120 * i + 90)
                h = g.sub(bone_frame((0, 0, 0), (math.cos(a), 0, math.sin(a)), Y, (-math.sin(a), 0, math.cos(a))))
                h.plate([(0.020, -0.120), (0.055, -0.120), (0.072, -0.200), (0.036, -0.290), (0.018, -0.290), (0.046, -0.196)], -0.011, 0.011, "st_metal", 0.0)
        elif kind == 2:                                                         # drill
            g.tube((0, -0.125, 0), (0, -0.165, 0), 0.036, "st_dark", 12, chamfer=0)
            g.tube((0, -0.160, 0), (0, -0.330, 0), 0.020, "st_metal", 8, r1=0.004, chamfer=0)
            for i in range(4):
                y = -0.190 - 0.030 * i
                g.hoop((0, y, 0), Y, 0.006, 0.024 - 0.0028 * i, -0.005, 0.005, "st_seam", 10)
        elif kind == 3:                                                         # screwdriver with a socket
            g.tube((0, -0.125, 0), (0, -0.230, 0), 0.026, "st_metal", 10, chamfer=0)
            g.tube((0, -0.220, 0), (0, -0.290, 0), 0.040, "st_dark", 6, chamfer=0)
            g.box((0, -0.080, 0.080), (0.040, 0.050, 0.030), "st_dark", bevel=0)
        else:                                                                   # scanner
            g.box((0, -0.175, 0.005), (0.125, 0.105, 0.105), "st_shell", bevel=0)
            g.tube((0, -0.180, 0.050), (0, -0.180, 0.072), 0.038, "st_dark", 14, chamfer=0)
            g.tube((0, -0.180, 0.060), (0, -0.180, 0.077), 0.024, "glow_screen", 10, chamfer=0)
            g.box((0, -0.231, 0.005), (0.080, 0.014, 0.060), "glow_mint", bevel=0)
        f.box((x, 1.230, 0.052), (0.16, 0.20, 0.016), "st_seam", bevel=0)       # outline of the head behind it, plug below
        f.tube((x, 1.115, 0.040), (x, 1.115, 0.075), 0.026, "st_foil", 8, chamfer=0)
        f.rail([(x, 1.115, 0.070), (x, 1.115, 0.130), (x + 0.045, 1.085, 0.130), (x + 0.045, 0.995, 0.110)], 0.010, "st_black" if k % 2 else "st_orange", 0.03, 5)


def floor_marks(q):
    """Flaps for maintenance, lines from the door to the stage, corners of the working area."""
    if q.lod:
        return
    f = q.sub(bone_frame((0, 0, 0), X, (0, 0, -1), Y))
    step = (ROOM.b - ROOM.a) / 9
    for u, i, hazard in ((-1.8, 1, False), (1.8, 1, True), (0.0 - 0.6, 7, True), (1.8, 6, False), (-1.8, 6, False)):
        g = f.move(u, -(ROOM.a + step * (i + 0.5)), 0)
        g.plate([(-0.33, -0.27), (-0.27, -0.33), (0.27, -0.33), (0.33, -0.27), (0.33, 0.27), (0.27, 0.33), (-0.27, 0.33), (-0.33, 0.27)], -0.02, 0.005, "st_floor_dark", 0.0, lv=0)
        g.plate([(-0.29, -0.25), (-0.25, -0.29), (0.25, -0.29), (0.29, -0.25), (0.29, 0.25), (0.25, 0.29), (-0.25, 0.29), (-0.29, 0.25)], 0.0, 0.009, "st_floor", 0.0, lv=0)
        for x in (-0.23, 0.23):
            for y in (-0.23, 0.23):
                g.screw((x, y, 0.009), Z, 0.012, "st_seam")
        g.span((-0.075, 0.075), (0.145, 0.205), (0.004, 0.0125), "st_dark", 0.0)
        g.span((-0.055, 0.055), (0.168, 0.182), (0.0085, 0.0170), "st_metal", 0.0)
        if hazard:
            for k in range(5):
                x = -0.20 + 0.085 * k
                g.plate([(x, -0.215), (x + 0.040, -0.215), (x + 0.075, -0.150), (x + 0.035, -0.150)], 0.004, 0.0125, "st_orange", 0.0, lv=0)
        else:
            for k in range(6):
                g.span((-0.18, 0.18), (-0.20 + 0.055 * k, -0.18 + 0.055 * k), (0.004, 0.0125), "st_floor_dark", 0.0)
    for s in (-1, 1):
        for k in range(6):
            w = 4.55 + 0.46 * k
            f.span((s * 0.93 - 0.02, s * 0.93 + 0.02), (-w - 0.30, -w), (-0.02, 0.005), "st_mint", 0.0)
        for e in (-1, 1):                                                       # corners
            c = L.TABLE_W + e * 2.05
            f.span((s * 2.06, s * 2.36), sorted((-c, -c + e * 0.05)), (-0.02, 0.005), "st_white", 0.0)
            f.span((s * 2.31, s * 2.36), sorted((-c + e * 0.06, -c + e * 0.32)), (-0.02, 0.005), "st_white", 0.0)
    for k in range(2):                                                          # arrow to the stage
        w = 6.70 + 0.22 * k
        f.plate([(-0.30, -w), (-0.30, -w - 0.08), (0, -w - 0.24), (0.30, -w - 0.08), (0.30, -w), (0, -w - 0.16)], -0.02, 0.005, "st_mint" if k else "st_white", 0.0, lv=0)


def desk(r, p, name, s, w, index):
    f = wall_pen(p, ROOM, s, w)
    accent = "st_orange" if index % 2 else "st_mint"
    glow = "glow_orange" if index % 2 else "glow_mint"
    half = 0.76
    f.span((-half + 0.03, half - 0.03), (-0.03, 0.19), (-0.02, 0.525), "st_frame", 0.0, lv=1)                # dark plinth with a band
    f.span((-half + 0.022, half - 0.022), (0.150, 0.172), (0.40, 0.533), "st_band", 0.0, lv=0)
    lit = r.part("ST_DeskScreen_" + name[8:], L.place(ROOM, s * (ROOM.half - 0.16), 1.56, w))
    f.plate_side([(-0.02, 0.18), (0.545, 0.18), (0.56, 0.215), (0.56, 0.70), (0.74, 0.90), (0.76, 0.975), (0.26, 1.10), (-0.02, 1.10)], -half, half, "st_white", 0.015, lv=1)
    f.plate_side([(-0.02, 1.09), (0.20, 1.09), (0.12, 1.98), (0.06, 2.04), (-0.02, 2.04)], -half + 0.004, half - 0.004, "st_shell", 0.015, lv=1)
    if f.lod == 0:
        slant = math.degrees(math.atan2(0.125, 0.50))
        g = f.sub(bone_frame((0, 1.0375, 0.51), X, Vector((0, math.sin(math.radians(slant)), -math.cos(math.radians(slant)))), Vector((0, math.cos(math.radians(slant)), math.sin(math.radians(slant))))))
        g.box((0, 0, 0.006), (1.42, 0.44, 0.03), "st_shade", bevel=0)
        screen(Split(g.p, g.m, True, lit), 0, 0.055, 0.62, 0.28, 0.024, name + "t")
        rnd = dice(name)
        for e in (-1, 1):
            _keys(g, rnd, e * 0.52, 0.07, 0.025, 5, 4)
            g.tube((e * 0.52, -0.13, 0.015), (e * 0.52, -0.13, 0.045), 0.045, "st_dark", 16, chamfer=0)
            g.tube((e * 0.52, -0.13, 0.04), (e * 0.52, -0.13, 0.058), 0.020, accent, 10, chamfer=0)
        g.box((0, -0.155, 0.024), (0.62, 0.05, 0.02), "st_dark", bevel=0)
        for k in range(8):
            g.box((-0.27 + 0.077 * k, -0.155, 0.036), (0.05, 0.030, 0.012), glow if k % 3 == 0 else "st_shade", bevel=0)
        # screen, slightly tilted, with a hood
        tilt = math.degrees(math.atan2(0.08, 0.89))
        u = f.sub(bone_frame((0, 1.56, 0.158), X, Vector((0, math.cos(math.radians(tilt)), -math.sin(math.radians(tilt)))), Vector((0, math.sin(math.radians(tilt)), math.cos(math.radians(tilt))))))
        screen(Split(u.p, u.m, True, lit), 0, 0.02, 1.34, 0.70, 0.016, name)
        u.box((0, 0.42, 0.03), (1.40, 0.05, 0.12), "st_white", bevel=0)
        u.box((0, 0.395, 0.055), (1.20, 0.012, 0.04), "glow_panel", bevel=0)
        for e in (-1, 1):
            f.box((e * (half - 0.05), 0.45, 0.558), (0.05, 0.46, 0.02), accent, bevel=0)
        f.span((-half + 0.14, half - 0.14), (0.24, 0.66), (0.55, 0.578), "st_shell", 0.01)
        f.louvre((-0.36, 0.36), (0.30, 0.52), (0.57, 0.602), 5, "st_seam", "st_shade", "st_black")
        f.text(f"{index + 1}", 0.075, "st_dark", 0.004, 0.004, (-half + 0.24, 0.59, 0.578))
        f.handle((-0.55, 0.905, 0.75), (0.55, 0.905, 0.75), (0, -0.01, 0.055), 0.016, "st_metal")
        desk_details(f, g, u, half, accent, glow, name)
    r.anchor(name, L.place(ROOM, s * (ROOM.half - L.DESK_OUT), L.DESK_Y, w), p, L.turn(ROOM, -s, 0, 0))


def desk_details(f, g, u, half, accent, glow, name):
    """f = frame on the wall, g = on the key deck, u = on the screen."""
    rnd = dice("desk", name)
    for e in (-1, 1):
        # side cover with a vent, rail for the feet
        f.plate_side([(0.32, 0.22), (0.50, 0.22), (0.50, 0.68), (0.62, 0.84), (0.62, 0.90), (0.32, 0.90)], *sorted((e * (half - 0.004), e * (half + 0.009))), "st_shell", 0.0, lv=0)
        for k in range(4):
            f.box((e * (half + 0.008), 0.34 + 0.055 * k, 0.41), (0.010, 0.022, 0.12), "st_dark", bevel=0)
        # sliders beside the small screen, lamps beside the big one, conduit up the wall
        for k in range(2):
            y = 0.125 - 0.135 * k
            g.box((e * 0.360, y - 0.025, 0.022), (0.014, 0.110, 0.010), "st_black", bevel=0)
            g.box((e * 0.360, y - 0.025 + rnd.uniform(-0.035, 0.035), 0.031), (0.036, 0.020, 0.022), accent if k else "st_white", bevel=0)
        for k in range(6):
            u.box((e * 0.7125, -0.25 + 0.085 * k, 0.003), (0.036, 0.036, 0.014), glow if rnd.random() < 0.45 else "st_seam", bevel=0)
        f.rail([(e * 0.52, 2.02, 0.03), (e * 0.52, 2.10, 0.085), (e * 0.52, 2.78, 0.085)], 0.020, "st_cloth" if e < 0 else "st_black", 0.03, 8)
        for y in (2.22, 2.62):
            f.box((e * 0.52, y, 0.072), (0.075, 0.035, 0.070), "st_shade", bevel=0)
        f.box((e * 0.52, 2.775, 0.066), (0.10, 0.05, 0.085), "st_shade", bevel=0)
    f.rail([(-0.55, 0.155, 0.52), (-0.55, 0.155, 0.605), (0.55, 0.155, 0.605), (0.55, 0.155, 0.52)], 0.016, "st_metal", 0.04, 6)
    f.box((0, 0.685, 0.558), (1.16, 0.014, 0.014), "glow_panel", bevel=0)
    for k in range(6):
        f.screw(((-0.585, 0.585)[k % 2], (0.275, 0.45, 0.625)[k // 2], 0.578), Z, 0.009, "st_seam")
    # lamp on a bent neck, stick with a dial
    g.tube((0.672, 0.150, 0.015), (0.672, 0.150, 0.045), 0.026, "st_dark", 8, chamfer=0)
    g.rail([(0.672, 0.150, 0.035), (0.672, 0.150, 0.300), (0.560, 0.080, 0.360)], 0.008, "st_metal", 0.10, 6)
    d = Vector((-0.112, -0.070, -0.10)).normalized()
    c = Vector((0.565, 0.083, 0.357))
    g.tube(c - d * 0.02, c + d * 0.05, 0.020, "st_white", 10, r1=0.036, chamfer=0)
    g.tube(c + d * 0.045, c + d * 0.056, 0.027, "glow_panel", 10, chamfer=0)
    g.tube((-0.672, 0.0, 0.015), (-0.672, 0.0, 0.035), 0.030, "st_black", 10, chamfer=0)
    g.tube((-0.672, 0.0, 0.030), (-0.672, -0.015, 0.105), 0.010, "st_dark", 8, chamfer=0)
    g.tube((-0.672, -0.014, 0.098), (-0.672, -0.020, 0.128), 0.017, accent, 8, chamfer=0)


def beam_stand(r, p):
    """Test stand of the tractor beam: gimballed emitter on one side, target disc on the other, clear air between."""
    y, u0 = L.BEAM_Y, L.BEAM_U
    f = room_pen(p, ROOM).sub(bone_frame((-u0, 0, L.BEAM_W), (0, 0, -1), Y, (1, 0, 0)))        # z = from the emitter to the target
    f.box((0, 0.03, 0), (0.74, 0.10, 0.74), "st_shade", bevel=0.02, lv=1)
    f.lathe((0, 0.05, 0), Y, [(0.25, 0), (0.25, 0.05), (0.15, 0.14), (0.13, 0.80), (0.20, 0.92), (0.20, 0.98), (0, 0.98)], "st_white", 24, lv=1)
    for e in (-1, 1):
        f.plate_side([(-0.10, 1.00), (0.10, 1.00), (0.075, y + 0.075), (-0.075, y + 0.075)], *sorted((e * 0.225, e * 0.28)), "st_white", 0.01, lv=1)
        f.tube((e * 0.275, y, 0), (e * 0.315, y, 0), 0.06, "st_orange", 16, lv=0)
    f.box((0, 1.015, 0), (0.60, 0.05, 0.23), "st_shade", bevel=0.01, lv=1)
    if f.lod == 0:
        for sx in (-1, 1):
            for sz in (-1, 1):
                f.screw((sx * 0.31, 0.08, sz * 0.31), Y, 0.022, "st_seam")
        for y1, c in ((0.24, "st_orange"), (0.50, "st_seam"), (0.545, "st_seam"), (0.655, "st_seam"), (0.80, "st_orange")):
            f.hoop((0, y1, 0), Y, 0.120, 0.156, -0.012, 0.012, c, 20)
        f.hoop((0, 0.70, 0), Y, 0.120, 0.150, -0.022, 0.022, "glow_mint", 20)
        f.box((0, 0.38, 0.150), (0.13, 0.11, 0.05), "st_dark", bevel=0)                             # panel on the column
        for k in range(3):
            f.box((-0.036 + 0.036 * k, 0.40, 0.176), (0.020, 0.040, 0.008), ("glow_mint", "glow_orange", "st_shade")[k], bevel=0)
        f.box((0, 0.352, 0.176), (0.090, 0.014, 0.008), "st_white", bevel=0)
        for e in (-1, 1):                                                                           # scale of the angle on the yoke
            g = f.sub(bone_frame((e * 0.281, y, 0), (0, 0, 1), Y, (-1, 0, 0)))
            for k in range(-3, 4):
                a = math.radians(90 + 15 * k)
                g.beam_box((0.063 * math.cos(a), -0.063 * math.sin(a), 0), (0.074 * math.cos(a), -0.074 * math.sin(a), 0), 0.007, "st_dark", 0)
            f.rail([(e * 0.09, 0.93, -0.12), (e * 0.16, 0.86, -0.20), (e * 0.16, 0.30, -0.20), (e * 0.16, 0.06, -0.26)], 0.014, "st_orange" if e > 0 else "st_seam", 0.08, 6)
        f.hose([(0.0, 0.62, -0.12), (0.0, 0.62, -0.30), (0.0, 0.03, -0.43), (0.0, 0.03, -0.54)], 0.026, "st_black", 0.12, 8)
    e = r.moving("ST_BeamEmitter", L.place(ROOM, -u0, y, L.BEAM_W), None, "Turn", X, 18.0, "beam", "nods while it searches the target", both=True)
    g = room_pen(e, ROOM).sub(bone_frame((-u0, y, L.BEAM_W), (0, 0, -1), Y, (1, 0, 0)))
    g.tube((-0.215, 0, 0), (0.215, 0, 0), 0.055, "st_dark", 14, chamfer=0, lv=0)
    g.lathe((0, 0, -0.26), Z, [(0, 0), (0.10, 0), (0.15, 0.05), (0.17, 0.14), (0.17, 0.36), (0.12, 0.44), (0.12, 0.60), (0.155, 0.66), (0.155, 0.74), (0.11, 0.74), (0.08, 0.60), (0, 0.60)], "st_white", 28, lv=1)
    if g.lod == 0:
        for z in (0.21, 0.26, 0.31):
            g.ring((0, 0, z), Z, 0.110, 0.140, -0.013, 0.013, "st_foil", 24, 0.0)
        g.ring((0, 0, 0), Z, 0.16, 0.183, -0.035, 0.035, "st_orange", 28, 0.0)
        g.ring((0, 0, 0.44), Z, 0.146, 0.165, -0.022, 0.012, "st_dark", 28, 0.0)
        g.tube((0, 0, 0.33), (0, 0, 0.375), 0.07, "glow_mint", 18, chamfer=0)
        for k in range(8):                                              # cooling ribs along the body, claws round the mouth
            h = g.sub(Matrix.Rotation(math.radians(45 * k + 22.5), 4, 'Z'))
            h.box((0.176, 0, -0.080), (0.030, 0.010, 0.080), "st_shade", bevel=0)
            if k % 2:
                h.box((0.160, 0, 0.415), (0.030, 0.040, 0.084), "st_orange", bevel=0)
        g.box((0, 0.180, 0.060), (0.060, 0.040, 0.110), "st_dark", bevel=0)
        g.tube((0, 0.186, 0.110), (0, 0.186, 0.122), 0.014, "glow_screen", 8, chamfer=0)
        for k in range(6):
            a = math.radians(60 * k)
            d = Vector((math.cos(a), math.sin(a), 0))
            g.rail([d * 0.16 + Vector((0, 0, -0.10)), d * 0.19 + Vector((0, 0, -0.17)), d * 0.12 + Vector((0, 0, -0.235))], 0.012, "st_black", 0.03, 5)
    r.anchor("ST_BeamFrom", L.place(ROOM, -u0 + 0.50, y, L.BEAM_W), e, L.turn(ROOM, 1, 0, 0))
    # target
    t = room_pen(p, ROOM).sub(bone_frame((u0, 0, L.BEAM_W), (0, 0, 1), Y, (-1, 0, 0)))          # z = back to the emitter
    t.box((0, 0.03, 0), (0.74, 0.10, 0.60), "st_shade", bevel=0.02, lv=1)
    t.beam_box((0, 0.05, -0.12), (0, y, -0.12), 0.12, "st_white", 1)
    for e in (-1, 1):
        t.beam_box((e * 0.28, 0.06, -0.14), (e * 0.05, 0.86, -0.12), 0.045, "st_metal", 0)
    t.tube((0, y, -0.10), (0, y, 0.0), 0.50, "st_shade", 36, chamfer=0.012, lv=1)
    if t.lod == 0:
        for a, b, c, z in ((0.40, 0.47, "st_orange", 0.012), (0.27, 0.40, "st_white", 0.008), (0.20, 0.27, "st_orange", 0.012), (0.08, 0.20, "st_white", 0.008)):
            t.ring((0, y, 0), Z, a, b, -0.01, z, c, 36, 0.0)
        t.tube((0, y, -0.01), (0, y, 0.014), 0.08, "glow_mint", 18, chamfer=0)
        for k in range(24):                                             # scale round the disc, probes in its rings
            a = math.radians(15 * k)
            h = t.sub(Matrix.Translation(Vector((0, y, 0))) @ Matrix.Rotation(a, 4, 'Z'))
            h.box((0.4825, 0, 0.000), (0.014, 0.008 if k % 6 else 0.020, 0.010), "st_dark", bevel=0)
            if k % 6 == 0:
                h.tube((0.335, 0, 0.0), (0.335, 0, 0.022), 0.018, "st_dark", 8, chamfer=0)
                h.tube((0.335, 0, 0.018), (0.335, 0, 0.027), 0.009, "glow_orange", 6, chamfer=0)
        t.box((0, y - 0.66, -0.050), (0.20, 0.14, 0.045), "st_dark", bevel=0)                       # read-out below the disc
        t.box((0, y - 0.66, -0.026), (0.17, 0.11, 0.010), "st_screen", bevel=0)
        for k in range(5):
            t.box((-0.060 + 0.030 * k, y - 0.70 + 0.008 * k, -0.020), (0.018, 0.020 + 0.016 * k, 0.008), "glow_mint" if k < 4 else "glow_orange", bevel=0)
        for sx in (-1, 1):
            for sz in (-1, 1):
                t.screw((sx * 0.31, 0.08, sz * 0.24), Y, 0.022, "st_seam")
        t.rail([(0.03, y - 0.30, -0.175), (0.03, y - 0.30, -0.215), (0.03, 0.12, -0.215), (0.20, 0.09, -0.24), (0.26, 0.05, -0.24)], 0.014, "st_black", 0.05, 6)
        for k in range(4):
            a = math.radians(90 * k + 45)
            t.box((math.cos(a) * 0.52, y + math.sin(a) * 0.52, -0.05), (0.12, 0.10, 0.13), "st_dark", (0, 0, 45 + 90 * k), bevel=0)
    r.anchor("ST_BeamTo", L.place(ROOM, u0 - 0.015, y, L.BEAM_W), p, L.turn(ROOM, -1, 0, 0))
    q = room_pen(p, ROOM)
    if q.lod == 0:                                                      # marked lane on the floor
        for w in (L.BEAM_W - 0.42, L.BEAM_W + 0.42):
            q.span((-u0 + 0.45, u0 - 0.45), (-0.02, 0.005), (w - 0.025, w + 0.025), "st_orange", 0.0)
        for k in range(9):
            q.box((-1.9 + 0.475 * k, 0, L.BEAM_W), (0.26, 0.010, 0.06), "st_white", bevel=0)
            for s in (-1, 1):                                           # lights along the lane
                q.tube((-1.9 + 0.475 * k, -0.01, L.BEAM_W + s * 0.52), (-1.9 + 0.475 * k, 0.006, L.BEAM_W + s * 0.52), 0.034, "st_dark", 12, chamfer=0, lv=0)
                q.tube((-1.9 + 0.475 * k, 0, L.BEAM_W + s * 0.52), (-1.9 + 0.475 * k, 0.010, L.BEAM_W + s * 0.52), 0.020, "glow_mint", 8, chamfer=0, lv=0)


def pack_rack(p):
    """Rack with two backpacks on hangers."""
    f = wall_pen(p, ROOM, 1, L.PACK_RACK_W)
    half = 0.95
    f.span((-half, half), (-0.03, 0.16), (-0.02, 0.50), "st_shade", 0.015, lv=1)
    f.span((-half, half), (0.15, 2.36), (-0.03, 0.045), "st_shell", 0.0, lv=1)
    f.span((-half, half), (2.24, 2.42), (-0.02, 0.44), "st_white", 0.015, lv=1)
    for s in (-1, 0, 1):
        f.span((s * (half - 0.035) - 0.035, s * (half - 0.035) + 0.035), (0.15, 2.25), (0.03, 0.40 if s else 0.30), "st_white", 0.01, lv=1)
    if f.lod == 0:
        f.box((0, 2.235, 0.30), (1.5, 0.02, 0.07), "glow_panel", bevel=0)
    for k, s in enumerate((-1, 1)):
        g = f.move(s * 0.46, 1.22, 0.05)
        color, trim = (("st_white", "st_orange"), ("st_cloth", "st_mint"))[k]
        g.box((0, 0.405, 0.10), (0.44, 0.11, 0.24), "st_metal", bevel=0.01, lv=1)
        g.box((0, 0, 0.20), (0.52, 0.72, 0.26), color, bevel=0.06, seg=2, lv=1)
        if f.lod:
            continue
        g.box((0, 0.30, 0.22), (0.46, 0.20, 0.27), "st_shell", bevel=0.05, seg=2)
        g.box((0, -0.12, 0.325), (0.36, 0.34, 0.07), trim, bevel=0.03, seg=2)
        g.box((0, 0.13, 0.336), (0.30, 0.05, 0.02), "st_dark", bevel=0)
        for e in (-1, 1):
            g.tube((e * 0.29, -0.30, 0.18), (e * 0.29, 0.24, 0.18), 0.065, "st_foil" if k else "st_shade", 14, chamfer=0.01)
            g.tube((e * 0.29, 0.23, 0.18), (e * 0.29, 0.29, 0.18), 0.03, "st_dark", 8, chamfer=0)
            g.rail([(e * 0.29, 0.28, 0.18), (e * 0.29, 0.37, 0.18), (e * 0.15, 0.37, 0.18)], 0.014, "st_black", 0.04, 6)
            g.box((e * 0.16, -0.12, 0.364), (0.03, 0.30, 0.010), "st_dark", bevel=0)
        g.box((0, 0.27, 0.36), (0.14, 0.05, 0.012), "glow_mint", bevel=0)
        f.box((s * 0.46, 0.165, 0.27), (0.50, 0.03, 0.34), "st_dark", bevel=0)


def door_lamps(r):
    """Signal lamps beside every doorway, on the dark strip of the frame, on both of its sides: one part per door, the game colours it."""
    parts = {p.name: p for p in r.parts}
    y, z = 2.13, 0.035
    for room in L.ROOMS:
        lamp = r.part(f"ST_DoorLamp_{room.name}", L.place(room, 0, y, L.DOOR_AT))
        for wall, w, back in (("ST_In_Arrival", L.NODE_HALF, True), ("ST_In_" + room.name, room.a, False)):
            for s in (-1, 1):
                x = s * (DW + 0.13 + 0.026)
                f = end_pen(parts[wall], room, w, back)
                if f.lod == 0:
                    f.box((x, y, z), (0.046, 0.190, 0.024), "st_frame", bevel=0)
                end_pen(lamp, room, w, back).box((x, y, z + 0.012), (0.028, 0.160, 0.018), "glow_lamp", bevel=0, lv=0)


def build(r):
    p = r.part("ST_In_Upgrades")
    room_shell(r, p, ROOM, "upgrades", keep=((7.3, 8.6), (10.2, 11.5)), cols=6)
    turntable(r, p)
    arm(r, p, "A", 1)
    arm(r, p, "B", -1)
    for i, (name, (s, w)) in enumerate(L.DESKS.items()):
        desk(r, p, name, s, w, i)
    beam_stand(r, p)
    pack_rack(p)
    trays(room_pen(p, ROOM))
    floor_marks(room_pen(p, ROOM))
    high = 2.62
    for s, w, wide, kind in ((1, 4.94, 1.54, "instruments"), (1, 7.95, 1.36, "locker"), (1, 10.69, 1.02, "drawers"), (1, 14.16, 1.92, "bags"),
                             (-1, 4.94, 1.54, "vent"), (-1, 7.95, 1.36, "bags"), (-1, 10.85, 1.36, "drawers"), (-1, 14.12, 2.0, "power")):
        low = w in (7.95, 10.85)                                         # the elbow of an arm rests above it
        if (s, w) in L.CHANGERS:
            tool_changer(wall_pen(p, ROOM, s, w), wide, 2.24, 1 if s > 0 else 5)
        else:
            rack(wall_pen(p, ROOM, s, w), wide, 2.24 if low else high, kind, f"upgrades{s}{w}")
    for s in (-1, 1):                                                   # wall above the desks
        f = wall_pen(p, ROOM, s, 9.4)
        if f.lod == 0:
            for w in (-2.9, 0, 2.9):
                x = w if s > 0 else -w
                f.panel((x - 0.75, x + 0.75), (2.08, 2.76), (-0.01, 0.05), "st_white", bevel=0.01, rivets=True)
    e = end_pen(p, ROOM, ROOM.b, True)
    if e.lod == 0:
        for i in range(5):
            for y0, y1 in ((0.02, 0.95), (0.95, 1.9), (1.9, 2.74)):
                a = -3.24 + 1.296 * i
                e.panel((a, a + 1.296), (y0, y1), (-0.01, 0.03), "st_shell" if i in (1, 3) and y0 < 1 else "st_white", bevel=0.01, rivets=True)
        screen(e, 0, 2.32, 2.2, 0.62, 0.05, "upgrades-end")
        for s in (-1, 1):
            bundle(e, [(s * 1.95, 0.05, 0.058), (s * 1.95, 2.70, 0.058)], f"upgrades-end{s}")
