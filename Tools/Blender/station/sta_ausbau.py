"""Orbital station, upgrade room: turntable with two hanging robot arms, five desks, beam test stand, pack rack."""
import math

from mathutils import Matrix, Vector

import station_layout as L
from sta_innen import _keys, bundle, rack, room_shell, screen
from station_kit import X, Y, Z, bone_frame, dice, end_pen, room_pen, wall_pen

ROOM = L.UPGRADES


def turntable(r, p):
    q = room_pen(p, ROOM)
    w, R, top = L.TABLE_W, L.TABLE_RADIUS, L.TABLE_Y
    q.lathe((0, 0, w), Y, [(R + 0.12, 0.003), (R + 0.12, 0.05), (R + 0.06, 0.115), (R - 0.10, 0.115), (R - 0.10, 0.003)], "st_shade", 56, lv=1)
    if q.lod == 0:
        q.ring((0, 0, w), Y, R + 0.066, R + 0.096, 0.06, 0.098, "glow_mint", 56, 0.0)
        for k in range(24):
            a = math.radians(15 * k)
            g = q.sub(Matrix.Translation(Vector((0, 0, w))) @ Matrix.Rotation(a, 4, 'Y'))
            g.box((0, 0.0, R + 0.20), (0.20, 0.010, 0.05), "st_orange" if k % 2 else "st_white", bevel=0)
    t = r.moving("ST_Turntable_Top", L.place(ROOM, 0, top, w), None, "Turn", Y, 360.0, "table", "turns the piece that is worked on")
    q = room_pen(t, ROOM)
    q.lathe((0, 0, w), Y, [(0, 0.132), (R - 0.03, 0.132), (R, 0.150), (R, top - 0.012), (R - 0.012, top), (R - 0.10, top), (R - 0.115, top - 0.014), (R - 0.14, top - 0.014),
                           (R - 0.155, top), (0.62, top), (0.605, top - 0.014), (0.575, top - 0.014), (0.56, top), (0, top)], "st_floor_light", 56, lv=1)
    if q.lod == 0:
        q.ring((0, 0, w), Y, R - 0.136, R - 0.118, top - 0.03, top - 0.006, "glow_mint", 56, 0.0)
        for k in range(12):
            g = q.sub(Matrix.Translation(Vector((0, 0, w))) @ Matrix.Rotation(math.radians(30 * k), 4, 'Y'))
            g.box((0, top, 0.97), (0.055, 0.010, 0.60), "st_floor_dark", bevel=0)
            if k % 3 == 0:                                      # clamps that slide in the slots
                g.box((0, top + 0.020, 1.18), (0.15, 0.06, 0.10), "st_orange", bevel=0)
                g.box((0, top + 0.055, 1.15), (0.09, 0.03, 0.09), "st_dark", bevel=0)
        q.ring((0, top, w), Y, 0.36, 0.44, -0.01, 0.006, "st_white", 40, 0.0)
        q.tube((0, top - 0.01, w), (0, top + 0.005, w), 0.14, "st_dark", 24, chamfer=0)
    r.anchor("ST_Turntable", L.place(ROOM, 0, top, w), t, (0, 0, 1))


def arm(r, p, name, s):
    """Hanging arm, folded under the ceiling. Joint axes: Base and Head about y, the three between them about x."""
    w = L.ARM_W[name]
    frame = bone_frame((0, 0, w), (s, 0, 0), Y, (0, 0, s))              # x away from the middle of the room, z = joint axis
    S, E, W = Vector((L.ARM_U, L.ARM_SHOULDER_Y, 0)), Vector((*L.ARM_ELBOW, 0)), Vector((*L.ARM_WRIST, 0))
    N, T = Vector((W.x, L.ARM_NECK_Y, 0)), Vector((W.x, L.ARM_TIP_Y, 0))
    f = room_pen(p, ROOM).sub(frame)
    top = ROOM.high
    # mount on the ceiling
    f.box((S.x, top - 0.02, 0), (0.86, 0.07, 0.86), "st_shade", bevel=0.02, lv=1)
    f.ring((S.x, top, 0), Y, 0.29, 0.38, -0.12, -0.03, "st_metal", 32, 0.01, lv=0)
    if f.lod == 0:
        for k in range(4):
            a = math.radians(45 + 90 * k)
            f.screw((S.x + math.cos(a) * 0.50, top - 0.055, math.sin(a) * 0.50), (0, -1, 0), 0.026, "st_seam")

    def joint(part, parent, at, axis, amount, signal, hint, both=False):
        point = f.at(at)
        m = r.moving(f"ST_Arm{name}_{part}", tuple(point), parent, "Turn", axis, amount, signal, hint, both)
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
            q.hose([a + d * (r0 + 0.10) + n * r0 * 0.55, a + d * (r0 + 0.16) + n * (r0 + 0.075), e + n * (r1 + 0.075), e + d * 0.0 + n * r1 * 0.6], 0.016, "st_black", 0.06, 6)
    shoulder, q = joint("Shoulder", base, S, X, 70.0 * s, f"arm{name}_shoulder", "lowers the upper arm")
    link(q, S, E, 0.135, 0.140, 0.100, 0.115)
    elbow, q = joint("Elbow", shoulder, E, X, -60.0 * s, f"arm{name}_elbow", "opens the arm")
    link(q, E, W, 0.105, 0.096, 0.076, 0.090)
    wrist, q = joint("Wrist", elbow, W, X, 12.0, f"arm{name}_wrist", "keeps the head upright", True)
    q.tube(W - Vector((0, 0, 0.072)), W + Vector((0, 0, 0.072)), 0.082, dark, 20, lv=1)
    q.tube(W - Vector((0, 0.05, 0)), N + Vector((0, 0.03, 0)), 0.062, white, 18, lv=1)
    q.tube(N + Vector((0, 0.045, 0)), N + Vector((0, 0.003, 0)), 0.088, metal, 20, chamfer=0.004, lv=0)
    _, q = joint("Head", wrist, N, Y, 180.0, f"arm{name}_head", "turns the tool", True)
    q.tube(N, N - Vector((0, 0.10, 0)), 0.098, white, 24, chamfer=0.01, lv=1)
    q.ring(N - Vector((0, 0.05, 0)), Y, 0.09, 0.108, -0.012, 0.012, "st_orange", 24, 0.0, lv=0)
    if name == "A":                                                     # gripper with three fingers
        q.tube(N - Vector((0, 0.09, 0)), N - Vector((0, 0.15, 0)), 0.060, dark, 16, chamfer=0, lv=0)
        if q.lod == 0:
            for k in range(3):
                a = math.radians(120 * k + 90)
                g = q.sub(bone_frame(N, (math.cos(a), 0, math.sin(a)), Y, (-math.sin(a), 0, math.cos(a))))
                g.plate([(0.035, -0.125), (0.085, -0.125), (0.115, -0.21), (0.050, T.y - N.y), (0.030, T.y - N.y), (0.075, -0.205)], -0.016, 0.016, metal, 0.004)
                g.box((0.036, T.y - N.y + 0.028, 0), (0.018, 0.05, 0.042), "st_black", bevel=0)
    else:                                                               # welding nozzle with a ring of light
        q.lathe(N, (0, -1, 0), [(0.07, 0.09), (0.07, 0.15), (0.045, 0.20), (0.022, 0.27), (0.018, N.y - T.y), (0, N.y - T.y)], metal, 18, lv=0)
        if q.lod == 0:
            q.ring(N - Vector((0, 0.155, 0)), Y, 0.066, 0.092, -0.014, 0.014, "glow_orange", 20, 0.0)
            q.box(N + Vector((0.105, -0.12, 0)), (0.05, 0.13, 0.07), dark, bevel=0)
            q.tube(N + Vector((0.105, -0.18, 0)), N + Vector((0.105, -0.20, 0)), 0.024, "glow_screen", 10, chamfer=0)


def desk(r, p, name, s, w, index):
    f = wall_pen(p, ROOM, s, w)
    accent = "st_orange" if index % 2 else "st_mint"
    glow = "glow_orange" if index % 2 else "glow_mint"
    half = 0.76
    f.span((-half + 0.10, half - 0.10), (-0.03, 0.10), (-0.02, 0.50), "st_dark", 0.0, lv=0)
    f.plate_side([(-0.02, 0.10), (0.52, 0.10), (0.56, 0.20), (0.56, 0.70), (0.74, 0.90), (0.76, 0.975), (0.26, 1.10), (-0.02, 1.10)], -half, half, "st_white", 0.015, lv=1)
    f.plate_side([(-0.02, 1.09), (0.20, 1.09), (0.12, 1.98), (0.06, 2.04), (-0.02, 2.04)], -half + 0.004, half - 0.004, "st_shell", 0.015, lv=1)
    if f.lod == 0:
        slant = math.degrees(math.atan2(0.125, 0.50))
        g = f.sub(bone_frame((0, 1.0375, 0.51), X, Vector((0, math.sin(math.radians(slant)), -math.cos(math.radians(slant)))), Vector((0, math.cos(math.radians(slant)), math.sin(math.radians(slant))))))
        g.box((0, 0, 0.006), (1.42, 0.44, 0.03), "st_shade", bevel=0)
        screen(g, 0, 0.055, 0.62, 0.28, 0.024, name + "t")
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
        screen(u, 0, 0.02, 1.34, 0.70, 0.016, name)
        u.box((0, 0.42, 0.03), (1.40, 0.05, 0.12), "st_white", bevel=0)
        u.box((0, 0.395, 0.055), (1.20, 0.012, 0.04), "glow_panel", bevel=0)
        for e in (-1, 1):
            f.box((e * (half - 0.05), 0.45, 0.558), (0.05, 0.46, 0.02), accent, bevel=0)
        f.span((-half + 0.14, half - 0.14), (0.24, 0.66), (0.55, 0.578), "st_shell", 0.01)
        f.louvre((-0.36, 0.36), (0.30, 0.52), (0.57, 0.602), 5, "st_seam", "st_shade", "st_black")
        f.text(f"{index + 1}", 0.075, "st_dark", 0.004, 0.004, (-half + 0.24, 0.59, 0.578))
        f.handle((-0.55, 0.905, 0.75), (0.55, 0.905, 0.75), (0, -0.01, 0.055), 0.016, "st_metal")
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
        for sx in (-1, 1):
            for sz in (-1, 1):
                f.screw((sx * 0.31, 0.08, sz * 0.31), Y, 0.022, "st_seam")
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
    high = 2.62
    for s, w, wide, kind in ((1, 4.94, 1.54, "instruments"), (1, 7.95, 1.36, "locker"), (1, 10.69, 1.02, "drawers"), (1, 14.16, 1.92, "bags"),
                             (-1, 4.94, 1.54, "vent"), (-1, 7.95, 1.36, "bags"), (-1, 10.85, 1.36, "drawers"), (-1, 14.12, 2.0, "power")):
        low = w in (7.95, 10.85)                                         # the elbow of an arm rests above it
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
