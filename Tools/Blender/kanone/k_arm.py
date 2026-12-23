"""Planet Harvest · Orbital cannon: loading arm on the carriage. All joints lie in the radial plane at 270 deg and turn
around its tangential axis; every part is modelled in the rest pose (identity rotation) with its pivot in the joint.
No part bridges two joints: the hydraulic cylinders sit on one link each."""
import math

from mathutils import Matrix, Vector

import k_kit as K
from k_kit import polar, trs, chamfer_rect, circle
import k_layout as Lo

UP = Vector((0, 1, 0))
OUT = polar(1, Lo.RAIL_A)


def pt(rc):
    return Lo.plane(rc[0], rc[1])


SHOULDER, ELBOW, WRIST, TIP = pt(Lo.SHOULDER), pt(Lo.ELBOW), pt(Lo.WRIST), pt(Lo.TIP)


def joint(p, J, r, half, cap="steel", bolts=6):
    """Joint disc around the tangential axis (local z of J) with a bolted cap on both sides."""
    p.prism(circle(r, K.seg(20)), -half, half, "graphite", m=J, bev=0.02, wear=0.5)
    for e in (-1, 1):
        n = J.to_3x3() @ Vector((0, 0, e))
        p.prism(circle(r * 0.72, K.seg(18)), min(e * half, e * (half + 0.05)), max(e * half, e * (half + 0.05)), "red_dark", m=J, d=1, wear=0.6)
        p.rivets([(J @ Vector((r * 0.86 * c, r * 0.86 * s, e * half)), n) for c, s in circle(1.0, bolts, 0.5)], r * 0.09, 0.04, cap, 6)


def pin(p, J, r, half):
    """Pin with washers through a fork (local z)."""
    p.prism(circle(r, K.seg(14)), -half, half, "steel", m=J, wear=0.7)
    for e in (-1, 1):
        a, b = sorted((e * (half - 0.09), e * (half - 0.01)))
        p.prism(circle(r * 1.75, K.seg(16)), a, b, "graphite", m=J, bev=0.01, wear=0.6)
        p.prism(circle(r * 1.2, 6), min(e * half, e * (half + 0.06)), max(e * half, e * (half + 0.06)), "steel", m=J, d=1, wear=0.8)


def link(p, A, B, y_axis, h0, h1, knuckle, half, fork):
    """Lattice box girder from joint A (knuckle) to joint B (fork cheeks). Returns its frame: x along, y in plane."""
    L = (B - A).length
    J = K.frame(A, B - A, y_axis)
    joint(p, J, knuckle, half)
    s0, s1 = 0.36, L - 0.98

    def h(x):
        return (h0 + (h1 - h0) * (x - s0) / (s1 - s0)) / 2
    w = half - 0.04
    # chords (flanges) and side webs with three bays of cut-outs, dark core so that the holes look into shadow
    for e in (-1, 1):
        p.beam(J @ Vector((s0, e * h(s0), 0)), J @ Vector((s1 + 0.1, e * h(s1), 0)), 2 * w + 0.08, 0.09, "red", up=J.to_3x3() @ Vector((0, 1, 0)), bev=0.015,
               wear=0.6)
        n = 3
        for k in range(n):
            x0, x1 = s0 + (s1 - s0) * k / n, s0 + (s1 - s0) * (k + 1) / n
            x0 += 0.01 if k == 0 else 0.0                       # not flush with the ends of the chords
            o = [(x0, -h(x0)), (x1, -h(x1)), (x1, h(x1)), (x0, h(x0))]
            i = [(x0 + 0.16, -h(x0) + 0.13), (x1 - 0.16, -h(x1) + 0.13), (x1 - 0.16, h(x1) - 0.13), (x0 + 0.16, h(x0) - 0.13)]
            p.frame_prism(o, i, min(e * w, e * (w - 0.06)), max(e * w, e * (w - 0.06)), "red", m=J, wear=0.55)
            d0, d1 = ((x0 + 0.1, -h(x0) + 0.1), (x1 - 0.1, h(x1) - 0.1)) if k % 2 == 0 else ((x0 + 0.1, h(x0) - 0.1), (x1 - 0.1, -h(x1) + 0.1))
            p.beam(J @ Vector((*d0, e * (w - 0.04))), J @ Vector((*d1, e * (w - 0.04))), 0.05, 0.09, "red_dark", up=J.to_3x3() @ Vector((0, 1, 0)), bev=0,
                   d=1, wear=0.6)
            nrm = J.to_3x3() @ Vector((0, 0, e))
            p.rivets([(J @ Vector((x1 - 0.08, f * (h(x1) - 0.1), e * w)), nrm) for f in (-1, 0, 1)] +
                     [(J @ Vector((x0 + 0.08, f * (h(x0) - 0.1), e * w)), nrm) for f in (-1, 1)], 0.04, 0.035, "steel", 5)
    p.prism([(s0 + 0.02, -h(s0) + 0.05), (s1, -h(s1) + 0.05), (s1, h(s1) - 0.05), (s0 + 0.02, h(s0) - 0.05)], -0.07, 0.07, "graphite_dark", m=J)
    # head block and fork cheeks around joint B
    p.box((s1 + 0.12, 0, 0), (0.3, 2 * h(s1) + 0.14, 2 * fork + 0.22), "gun", m=J, bev=0.03, wear=0.5)
    for e in (-1, 1):
        a, b = sorted((e * fork, e * (fork + 0.12)))
        R = 0.36
        cheek = [(s1 + 0.2, -h(s1))] + [(L + R * math.cos(math.radians(t)), R * math.sin(math.radians(t))) for t in range(-80, 81, 20)] + [(s1 + 0.2, h(s1))]
        p.prism(cheek, a, b, "red", m=J, bev=0.02, wear=0.6)
    pin(p, J @ Matrix.Translation((L, 0, 0)), 0.17, fork + 0.22)
    return J, L, h


def ram(p, J, x0, x1, y, r=0.15):
    """Hydraulic cylinder that lies on one link."""
    y0, y1 = y
    a, b = J @ Vector((x0, y0, 0)), J @ Vector((x1, y1, 0))
    p.rod(a, a.lerp(b, 0.56), r, "gun_light", n=12, wear=0.4)
    p.rod(a.lerp(b, 0.53), a.lerp(b, 0.58), r * 1.2, "graphite", n=12, d=1)
    p.rod(a.lerp(b, 0.55), b, r * 0.55, "steel", n=10, wear=0.8)
    for x, yy in ((x0, y0), (x1, y1)):
        p.box((x, yy - 0.12, 0), (0.3, 0.34, 0.24), "red_dark", m=J, bev=0.02, wear=0.6)


def build_arm(m):
    # --- turret: slewing ring, drum, yoke, drive
    ax = Lo.plane(Lo.TURRET_R, 0)
    piv = Lo.plane(Lo.TURRET_R, Lo.TURRET_Y)
    t = m.part("SE_Arm_Turret", "ARM", tuple(piv), {"ph_follows": "SE_Cabin", "ph_role": "slewing ring of the arm; yaw around local Y"})
    J = K.frame(ax, OUT, UP)
    y0 = Lo.TURRET_Y
    t.lathe([(0, y0), (0.96, y0), (0.96, y0 + 0.14), (0.86, y0 + 0.24), (0, y0 + 0.24)], "red", pos=tuple(ax), n=28, bev=0.015, wear=0.6)
    t.rivets([(ax + polar(0.9, a, y0 + 0.2), polar(0.7, a, 1)) for a in range(12, 360, 24)], 0.055, 0.05, "steel", 6)
    t.cyl(tuple(ax + UP * (y0 + 0.32)), 0.7, 0.2, "graphite", n=24, bev=0.02)
    for e in (-1, 1):
        a, b = sorted((e * 0.42, e * 0.58))
        cheek = [(-0.62, y0 + 0.36), (0.62, y0 + 0.36)] + [(0.46 * math.cos(math.radians(q)), Lo.SHOULDER[1] + 0.46 * math.sin(math.radians(q))) for q in range(0, 181, 20)]
        t.prism(cheek, a, b, "red", m=J, bev=0.025, wear=0.6)
        t.box((0.0, y0 + 0.46, e * 0.66), (0.9, 0.24, 0.14), "gun", m=J, bev=0.02, d=1)
        t.rivets([(J @ Vector((x, y0 + 0.46, e * 0.73)), J.to_3x3() @ Vector((0, 0, e))) for x in (-0.32, 0, 0.32)], 0.05, 0.045, "steel", 6)
    pin(t, K.frame(SHOULDER, OUT, UP), 0.2, 0.72)
    t.box((-0.78, y0 + 0.52, 0), (0.5, 0.6, 0.8), "gun", m=J, bev=0.04, wear=0.5)
    t.cyl(tuple(J @ Vector((-0.78, y0 + 0.98, 0))), 0.2, 0.36, "gun_light", n=14, bev=0.02, d=0)
    t.box((-1.035, y0 + 0.56, 0), (0.03, 0.2, 0.44), "warn", m=J, bev=0, d=1)

    # --- upper arm
    u = m.part("SE_Arm_Upper", "ARM", tuple(SHOULDER), {"ph_follows": "SE_Arm_Turret", "ph_length": Lo.UPPER_L,
               "ph_role": "upper arm; pivot = shoulder, turns around the tangential axis"})
    JU, L, h = link(u, SHOULDER, ELBOW, UP, 0.92, 0.62, 0.47, 0.38, 0.42)
    ram(u, JU, 0.95, L - 1.25, (0.66, 0.56))
    for e in (-1, 1):
        q = [JU @ Vector((0.7, -h(0.7) - 0.09, e * 0.14)), JU @ Vector((1.6, -0.52, e * 0.16)), JU @ Vector((3.4, -0.46, e * 0.16)), JU @ Vector((L - 1.2, -0.34, e * 0.14))]
        u.sweep(q, circle(0.045, 6), "rubber", d=1)
    u.box((2.55, -0.45, 0), (0.12, 0.14, 0.5), "gun", m=JU, bev=0, d=1)

    # --- forearm
    f = m.part("SE_Arm_Fore", "ARM", tuple(ELBOW), {"ph_follows": "SE_Arm_Upper", "ph_length": Lo.FORE_L,
               "ph_role": "forearm; pivot = elbow, turns around the tangential axis"})
    JF, L, h = link(f, ELBOW, WRIST, UP, 0.74, 0.46, 0.42, 0.37, 0.34)
    ram(f, JF, 0.95, L - 1.3, (0.58, 0.45), 0.13)
    f.box((1.25, -h(1.25) - 0.12, 0), (0.7, 0.16, 0.4), "graphite", m=JF, bev=0.02, d=1)
    f.box((1.25, -h(1.25) - 0.21, 0), (0.5, 0.03, 0.2), "warn", m=JF, bev=0, d=1)

    # --- wrist head: hangs down to the grip point
    w = m.part("SE_Arm_Wrist", "ARM", tuple(WRIST), {"ph_follows": "SE_Arm_Fore", "ph_length": Lo.HEAD_L,
               "ph_role": "wrist and gripper head; keep it vertical by counter-rotation"})
    JW = K.frame(WRIST, OUT, UP)
    joint(w, JW, 0.32, 0.3, bolts=5)
    ty = Lo.TIP[1]
    axw = Lo.plane(Lo.WRIST[0], 0)
    w.box((0, -0.36, 0), (0.44, 0.36, 0.46), "red", m=JW, bev=0.03, wear=0.6)
    w.lathe([(0, ty + 0.62), (0.3, ty + 0.62), (0.46, ty + 0.56), (0.46, ty + 0.36), (0.36, ty + 0.3), (0, ty + 0.3)], "graphite", pos=tuple(axw), n=20, bev=0.015, wear=0.5)
    w.lathe([(0.4, ty + 0.64), (0.5, ty + 0.64), (0.5, ty + 0.72), (0.4, ty + 0.72)], "red", pos=tuple(axw), n=20, closed=True, wear=0.6)
    w.cyl(tuple(axw + UP * (ty + 0.7)), 0.42, 0.18, "gun", n=20)
    w.lathe([(0, ty + 0.02), (0.24, ty + 0.02), (0.28, ty + 0.08), (0.2, ty + 0.16), (0.16, ty + 0.34), (0, ty + 0.34)], "rubber", pos=tuple(axw), n=14)
    w.lathe([(0.45, ty + 0.44), (0.475, ty + 0.44), (0.475, ty + 0.5), (0.45, ty + 0.5)], "cyan", pos=tuple(axw), n=20, closed=True, d=1)
    for k in range(3):
        a = Lo.RAIL_A + 120 * k
        C = K.frame(axw + UP * ty, polar(1, a), UP)
        for e in (-1, 1):
            z0, z1 = sorted((e * 0.12, e * 0.18))
            w.prism([(0.36, 0.34), (0.66, 0.34), (0.7, 0.46), (0.64, 0.58), (0.36, 0.6)], z0, z1, "red", m=C, wear=0.6)
    m.empty("SE_Arm_Tip", "ARM", TIP, {"ph_follows": "SE_Arm_Wrist", "ph_role": "grip point = top edge of the capsule neck"})
    # --- claws, closed around the neck (r 0.35) under its collar
    for k in range(3):
        a = Lo.RAIL_A + 120 * k
        C = K.frame(axw + UP * ty, polar(1, a), UP)
        hinge = C @ Vector((0.56, 0.46, 0))
        c = m.part("SE_Arm_Claw_%02d" % (k + 1), "ARM", tuple(hinge), {"ph_follows": "SE_Arm_Wrist", "ph_slot_angle": float(a % 360),
                   "ph_role": "claw at %d deg, closed; opens by swinging its tip away from the head axis" % (a % 360)})
        c.prism([(0.47, 0.42), (0.55, 0.36), (0.64, 0.18), (0.64, -0.04), (0.57, -0.17), (0.37, -0.22), (0.37, -0.34), (0.66, -0.36), (0.84, -0.12),
                 (0.88, 0.16), (0.74, 0.44), (0.62, 0.56), (0.5, 0.55)], -0.1, 0.1, "steel", m=C, bev=0.018, wear=0.7)
        c.prism([(0.7, -0.24), (0.86, -0.06), (0.905, 0.16), (0.78, 0.4), (0.74, 0.36), (0.84, 0.16), (0.8, -0.05), (0.66, -0.2)], -0.13, 0.13, "red", m=C, d=1, wear=0.6)
        c.prism([(0.355, -0.33), (0.375, -0.33), (0.375, -0.23), (0.355, -0.23)], -0.12, 0.12, "rubber", m=C, d=1)
        c.prism([(0.56 + 0.075 * x, 0.46 + 0.075 * y) for x, y in circle(1, 10)], -0.23, 0.23, "graphite", m=C, wear=0.6)
    return t
