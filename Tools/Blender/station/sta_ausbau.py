"""Orbital station, upgrade room: turntable with two hanging robot arms, five desks, beam test stand, pack rack.

The bought piece is shown on the turntable: nothing but the heads of the arms may reach into the cylinder of radius 1.0 m and height
1.6 m above ST_Turntable. The lamps ST_Level_01 .. _05 stand on the fixed rim towards the door.

The machines carry the detail (gear, jaws, arms, emitter); desks, walls and ceiling round them are large plain shapes, because the game
draws an ink line at every step."""
import math

from mathutils import Matrix, Vector

import station_layout as L
from sta_ankunft import band, strip as _strip
from sta_innen import DW, GRIP, GRIP_Y, PICTURES, plinth, rack, room_shell, screen, smooth
from station_kit import Pen, X, Y, Z, bone_frame, end_pen, room_pen, wall_pen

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
    """Five stage lamps on the fixed rim of the turntable, towards the door; number 1 is the left one for who comes in. They read
    as a bar that fills up, so no digits. f: z up, 90 degrees = to the door."""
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
        spot = tuple(f.at((L.LEVEL_R * math.cos(math.radians(a)), L.LEVEL_R * math.sin(math.radians(a)), L.LEVEL_Y)))
        lamp = r.part(f"ST_Level_{i + 1:02d}", spot)
        Pen(lamp, f.m, True).sector([at(0.072, 0.001), at(0.072, 0.012), at(0.078, 0.017), at(0.142, 0.017), at(0.148, 0.012), at(0.148, 0.001)],
                                    a - 4.1, a + 4.1, "glow_lamp", 4, lv=1)
    if f.lod == 0:
        for a in (59, 121):                                                     # cheeks at both ends
            f.sector([(1.560, 0.009), (1.812, 0.009), (1.812, 0.040), (1.662, 0.134), (1.560, 0.134)], a - 0.9, a + 0.9, "st_orange", 1)
        f.sector([(1.560, 0.118), (1.585, 0.118), (1.585, 0.1275), (1.560, 0.1275)], 62, 118, "glow_mint", 16)


def feed(f, side):
    """Low ramp over the energy cables between the turntable and the desk on this side: two long covers, light between them; x = away
    from the table, z up."""
    g = spun(f, 0 if side > 0 else 180)
    a, b = 1.585, 3.075
    h = g.sub(bone_frame((0, 0, 0), Y, Z, X))
    h.plate([(-0.20, -0.014), (0.20, -0.014), (0.135, 0.024), (-0.135, 0.024)], a, b, "st_shade", 0.0, lv=1)
    if f.lod:
        return
    g.span((a + 0.085, b - 0.04), (-0.016, 0.016), (0.010, 0.0285), "glow_mint", 0.0)
    for s in (-1, 1):
        g.span((a + 0.085, b - 0.02), (s * 0.028, s * 0.118), (0.012, 0.0300), "st_frame", 0.0)
    g.box((1.655, 0, 0.040), (0.10, 0.256, 0.070), "st_frame", bevel=0.008)       # plug at the table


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
    g.span((1.033, 1.068), (-0.055, 0.055), (top + 0.030, top + 0.143), "st_black", 0.0)                 # soft pad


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
        g.span((0.095, 0.215), (-0.050, 0.050), (-0.02, 0.105), "st_frame", 0.008)                       # terminal box, guard over the back of the pinion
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
        f.hoop((0, 0, 0), Z, 1.900, 2.030, -0.008, 0.005, "st_hazard", 72)        # warning ring round the stage, its bars come from the material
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
        inner, outer, half, m = 0.590, R - 0.163, 0.026, 20
        for k in range(4):                                                      # four large plates, the slots between them are real: the jaws run in them
            rows = []
            for rad in (inner, outer):
                a = math.asin(half / rad)
                rows.append([(rad * math.cos(a + (math.radians(90) - 2 * a) * i / m), rad * math.sin(a + (math.radians(90) - 2 * a) * i / m)) for i in range(m + 1)])
            _strip(spun(f, 90 * k), *rows, top - 0.030, top, "st_floor_light")
        # hub: steel edge, ring of light, connector for energy and data
        f.hoop((0, 0, 0), Z, 0.500, 0.545, top - 0.01, top + 0.0040, "st_metal", 64)
        f.hoop((0, 0, 0), Z, 0.255, 0.295, top - 0.01, top + 0.0040, "glow_mint", 48)
        f.tube((0, 0, top - 0.01), (0, 0, top + 0.006), 0.150, "st_frame", 24, chamfer=0)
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
            # one hose along the link
            q.hose([a + d * (r0 + 0.10) + n * r0 * 0.55, a + d * (r0 + 0.16) + n * (r0 + 0.075), e + n * (r1 + 0.075), e + d * 0.0 + n * r1 * 0.6], 0.016, "st_black", 0.06, 6)
            q.tube(b - Z_(half1 + 0.080), b - Z_(half1 + 0.150), r1 * 0.62, "st_frame", 14, chamfer=0.005, lv=0)          # motor of the joint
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


def scanner(g):
    """Scan head: a flat box with a wide lens; its beam starts at the glass."""
    g.box((0, 0, 0.115), (0.082, 0.150, 0.110), "st_shell", bevel=0.010, lv=0)
    if g.lod == 0:
        g.box((0, 0, 0.170), (0.062, 0.128, 0.018), "st_black", bevel=0)
        g.tube((0, 0, 0.165), (0, 0, 0.200), 0.026, "st_frame", 14, chamfer=0)
        g.tube((0, 0, 0.190), (0, 0, L.TOOL_SCAN - 0.004), 0.019, "glow_screen", 12, chamfer=0)


def table_light(q):
    """Plain ring of light under the ceiling over the turntable, deeper than the rib that crosses it."""
    if q.lod == 0:
        c = q.sub(bone_frame((0, ROOM.high, L.TABLE_W), X, Z, (0, -1, 0)))
        band(c, 0.78, 1.07, -0.01, 0.092, "st_white", 72, 0.012)
        c.hoop((0, 0, 0), Z, 0.850, 1.000, 0.070, 0.104, "glow_panel", 72)


def tool_changer(f, wide, high):
    """Magazine in the place of a rack: spare heads for the arm (gripper, screwdriver, scanner) on one rail in a plain alcove, a closed
    cabinet below with the grip line of the racks."""
    hw, deep = wide / 2 - 0.012, L.RACK
    z = deep - 0.03
    plinth(f, -hw + 0.012, hw - 0.012, deep - 0.055)
    f.span((-hw, hw), (0.10, GRIP_Y + GRIP), (-0.02, z), "st_white", 0.0, lv=1)
    f.span((-hw + 0.012, hw - 0.012), (GRIP_Y, high - 0.012), (-0.03, 0.035), "st_shell", 0.0, lv=1)
    f.span((-hw, hw), (high - 0.17, high), (-0.02, deep - 0.004), "st_white", 0.012, lv=1)
    for s in (-1, 1):
        f.span((s * (hw - 0.05), s * (hw - 0.003)), (GRIP_Y, high - 0.16), (-0.012, deep - 0.014), "st_white", 0.008, lv=1)
    if f.lod:
        return
    f.span((-hw + 0.012, hw - 0.012), (0.112, GRIP_Y - GRIP), (z - 0.01, z + 0.026), "st_white", 0.010, 2)
    f.span((-hw + 0.012, hw - 0.012), (GRIP_Y - GRIP - 0.01, GRIP_Y + GRIP - 0.004), (z - 0.01, z + 0.006), "st_frame", 0.0)
    f.span((-hw + 0.07, hw - 0.07), (1.07, high - 0.22), (0.02, 0.055), "st_cloth_dark", 0.008)
    f.box((0, high - 0.175, 0.15), (2 * hw - 0.20, 0.024, 0.07), "glow_panel", bevel=0)
    f.span((-hw + 0.045, hw - 0.045), (1.685, 1.755), (0.045, 0.105), "st_metal", 0.0)
    for k in range(3):
        g = f.move((k - 1) * (2 * hw - 0.16) / 3, 1.722, 0.165)
        g.box((0, 0, -0.055), (0.088, 0.040, 0.100), "st_frame", bevel=0)       # fork that carries the coupling
        smooth(g, (0, 0, 0), Y, [(0, 0.090), (0.060, 0.090), (0.066, 0.080), (0.066, 0.030), (0.044, 0.022), (0.044, -0.030), (0.074, -0.040), (0.074, -0.122), (0.064, -0.132), (0, -0.132)], "st_white", 20)
        g.hoop((0, 0, 0), Y, 0.062, 0.0800, -0.100, -0.066, "st_orange", 20)
        if k == 0:                                                              # gripper
            for i in range(3):
                a = math.radians(120 * i + 90)
                h = g.sub(bone_frame((0, 0, 0), (math.cos(a), 0, math.sin(a)), Y, (-math.sin(a), 0, math.cos(a))))
                h.plate([(0.020, -0.120), (0.055, -0.120), (0.072, -0.200), (0.036, -0.290), (0.018, -0.290), (0.046, -0.196)], -0.013, 0.013, "st_metal", 0.0)
        elif k == 1:                                                            # screwdriver with a socket
            g.tube((0, -0.125, 0), (0, -0.230, 0), 0.028, "st_metal", 12, chamfer=0)
            g.tube((0, -0.220, 0), (0, -0.290, 0), 0.044, "st_frame", 6, chamfer=0)
        else:                                                                   # scanner
            g.box((0, -0.185, 0.005), (0.140, 0.125, 0.110), "st_shell", bevel=0.010)
            smooth(g, (0, -0.185, 0), Z, [(0, 0.050), (0.044, 0.050), (0.040, 0.074), (0, 0.074)], "st_black", 20)


def floor_marks(q):
    """Two lines lead from the door to the stage."""
    if q.lod == 0:
        for s in (-1, 1):
            q.span((s * 0.91, s * 0.95), (-0.02, 0.005), (ROOM.a + 0.35, 7.30), "st_petrol", 0.0)


def desk(r, p, name, s, w, index):
    """Plain white body on a dark plinth, one large screen, one slanted control glass: a small display in its middle, a touch field on one
    side, a dial on the other."""
    f = wall_pen(p, ROOM, s, w)
    accent = "st_orange" if index % 2 else "st_mint"
    half = 0.76
    f.span((-half + 0.03, half - 0.03), (-0.03, 0.19), (-0.02, 0.525), "st_frame", 0.0, lv=1)                # dark plinth with a band
    f.span((-half + 0.022, half - 0.022), (0.150, 0.172), (0.40, 0.533), "st_band", 0.0, lv=0)
    lit = r.part("ST_DeskScreen_" + name[8:], L.place(ROOM, s * (ROOM.half - 0.16), 1.56, w))
    f.plate_side([(-0.02, 0.18), (0.545, 0.18), (0.56, 0.215), (0.56, 0.70), (0.74, 0.90), (0.76, 0.975), (0.26, 1.10), (-0.02, 1.10)], -half, half, "st_white", 0.015, lv=1)
    f.plate_side([(-0.02, 1.09), (0.20, 1.09), (0.12, 1.98), (0.06, 2.04), (-0.02, 2.04)], -half + 0.004, half - 0.004, "st_shell", 0.015, lv=1)
    if f.lod == 0:
        slant = math.atan2(0.125, 0.50)
        g = f.sub(bone_frame((0, 1.0375, 0.51), X, Vector((0, math.sin(slant), -math.cos(slant))), Vector((0, math.cos(slant), math.sin(slant)))))
        g.box((0, 0, 0.004), (1.36, 0.40, 0.030), "st_frame", bevel=0.008)
        g.box((0, 0, 0.016), (1.32, 0.36, 0.014), "st_screen", bevel=0)
        Split(g.p, g.m, True, lit).box((0, 0, 0.0225), (0.58, 0.28, 0.009), PICTURES[index % len(PICTURES)], bevel=0)
        g.box((-0.47, 0, 0.0225), (0.26, 0.28, 0.009), "st_frame", bevel=0)
        smooth(g, (0.47, 0, 0), Z, [(0, 0.015), (0.105, 0.015), (0.105, 0.040), (0.095, 0.050), (0, 0.050)], accent, 32)
        smooth(g, (0.47, 0, 0), Z, [(0, 0.045), (0.070, 0.045), (0.066, 0.056), (0, 0.056)], "st_white", 32)
        # screen, slightly tilted, under a hood
        tilt = math.atan2(0.08, 0.89)
        u = f.sub(bone_frame((0, 1.56, 0.158), X, Vector((0, math.cos(tilt), -math.sin(tilt))), Vector((0, math.sin(tilt), math.cos(tilt)))))
        screen(Split(u.p, u.m, True, lit), 0, 0.02, 1.34, 0.70, 0.016, name)
        u.box((0, 0.42, 0.03), (1.40, 0.06, 0.12), "st_white", bevel=0.012)
    r.anchor(name, L.place(ROOM, s * (ROOM.half - L.DESK_OUT), L.DESK_Y, w), p, L.turn(ROOM, -s, 0, 0))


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
        f.hoop((0, 0.24, 0), Y, 0.120, 0.156, -0.014, 0.014, "st_orange", 24)
        f.hoop((0, 0.70, 0), Y, 0.120, 0.150, -0.030, 0.030, "glow_mint", 24)
        f.hose([(0.0, 0.62, -0.12), (0.0, 0.62, -0.30), (0.0, 0.03, -0.43), (0.0, 0.03, -0.54)], 0.030, "st_black", 0.12, 8)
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
        for k in range(4):                                              # claws round the mouth
            h = g.sub(Matrix.Rotation(math.radians(90 * k + 67.5), 4, 'Z'))
            h.box((0.160, 0, 0.415), (0.030, 0.040, 0.084), "st_orange", bevel=0)
    r.anchor("ST_BeamFrom", L.place(ROOM, -u0 + 0.50, y, L.BEAM_W), e, L.turn(ROOM, 1, 0, 0))
    # target
    t = room_pen(p, ROOM).sub(bone_frame((u0, 0, L.BEAM_W), (0, 0, 1), Y, (-1, 0, 0)))          # z = back to the emitter
    t.box((0, 0.03, 0), (0.74, 0.10, 0.60), "st_shade", bevel=0.02, lv=1)
    t.beam_box((0, 0.05, -0.12), (0, y, -0.12), 0.12, "st_white", 1)
    for e in (-1, 1):
        t.beam_box((e * 0.28, 0.06, -0.14), (e * 0.05, 0.86, -0.12), 0.045, "st_metal", 0)
    t.tube((0, y, -0.10), (0, y, 0.0), 0.50, "st_shade", 36, chamfer=0.012, lv=1)
    if t.lod == 0:
        for a, b, c, z in ((0.40, 0.47, "st_orange", 0.012), (0.265, 0.405, "st_white", 0.008), (0.20, 0.27, "st_orange", 0.012), (0.075, 0.205, "st_white", 0.008)):
            t.ring((0, y, 0), Z, a, b, -0.01, z, c, 36, 0.0)
        t.tube((0, y, -0.01), (0, y, 0.014), 0.08, "glow_mint", 18, chamfer=0)
        for k in range(4):
            a = math.radians(90 * k + 45)
            t.box((math.cos(a) * 0.52, y + math.sin(a) * 0.52, -0.05), (0.12, 0.10, 0.13), "st_dark", (0, 0, 45 + 90 * k), bevel=0)
    r.anchor("ST_BeamTo", L.place(ROOM, u0 - 0.015, y, L.BEAM_W), p, L.turn(ROOM, -1, 0, 0))
    q = room_pen(p, ROOM)
    if q.lod == 0:                                                      # marked lane on the floor
        for w in (L.BEAM_W - 0.42, L.BEAM_W + 0.42):
            q.span((-u0 + 0.45, u0 - 0.45), (-0.02, 0.005), (w - 0.025, w + 0.025), "st_orange", 0.0)


def pack_rack(p):
    """Open rack with two backpacks on hangers."""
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
        for e in (-1, 1):
            g.tube((e * 0.29, -0.30, 0.18), (e * 0.29, 0.24, 0.18), 0.065, "st_foil" if k else "st_shade", 14, chamfer=0.01)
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
    table_light(room_pen(p, ROOM))
    floor_marks(room_pen(p, ROOM))
    high = 2.62
    for s, w, wide, kind in ((1, 4.94, 1.54, "instruments"), (1, 7.95, 1.36, "locker"), (1, 10.69, 1.02, "drawers"), (1, 14.16, 1.92, "bags"),
                             (-1, 4.94, 1.54, "vent"), (-1, 7.95, 1.36, "bags"), (-1, 10.85, 1.36, "drawers"), (-1, 14.12, 2.0, "power")):
        low = w in (7.95, 10.85)                                         # the elbow of an arm rests above it
        if (s, w) in L.CHANGERS:
            tool_changer(wall_pen(p, ROOM, s, w), wide, 2.24)
        else:
            rack(wall_pen(p, ROOM, s, w), wide, 2.24 if low else high, kind, f"upgrades{s}{w}")
    if p.tool.lod:
        return
    for s in (-1, 1):                                                   # three long plates on the wall above desks and low racks
        f, lo, hi = wall_pen(p, ROOM, s, 9.43), -3.69, 3.69
        for k in range(3):
            f.panel((lo + (hi - lo) / 3 * k, lo + (hi - lo) / 3 * (k + 1)), (2.28, 2.76), (-0.01, 0.05), "st_white", bevel=0.01)
    e = end_pen(p, ROOM, ROOM.b, True)                                  # end wall: three plates on a dark skirting, one wide screen
    e.span((-3.24, 3.24), (-0.02, 0.10), (-0.01, 0.036), "st_frame", 0.0)
    for a, b in ((-3.24, -1.25), (-1.25, 1.25), (1.25, 3.24)):
        e.panel((a, b), (0.10, 2.74), (-0.01, 0.03), "st_white", bevel=0.01)
    screen(e, 0, 2.32, 2.2, 0.62, 0.05, "upgrades-end")
