"""Planet Harvest · Orbital cannon: base teleporter on a supported balcony at the outer deck ring (Unity space).

The balcony sits behind the intake hopper (TP_ANGLE, see k_layout): no port, no ramp, no beam path and no cabin
portal there. Its top is flush with the walking plates; two struts carry it into the girder ring at +-15 deg, where two
cantilevers of the platform end (k_deck.build_underside).

Parts (all direct children of the root, as every part):
  SE_Teleporter_Balcony   slab, fascia, cantilevers, struts, railing, supply conduit and floor channel
  SE_Teleporter           pivot = pad centre on the walking surface (TeleportPad transform, return point);
                          flush stand plate, access arrows, the two field arches and the terminal
  SE_Teleporter_Ring      transparent light rings over the pad (spun and pulsed by TeleportPad), pivot on the pad axis
  SE_Teleporter_Lamp      status light on the terminal (pulsed by TeleportPad), pivot at its centre
"""
import math

from mathutils import Matrix, Vector

import k_kit as K
from k_kit import polar, chamfer_rect, circle
import k_layout as Lo

D = Lo.DECK
W = Lo.WALK
SLAB_BOT = D - 0.55
ARCH_L = dict(side=1, i=0.2, foot_s=2.35, top=3.65, tip_s=0.95, depth=0.92, width=0.6)
ARCH_R = dict(side=-1, i=-0.2, foot_s=2.35, top=4.5, tip_s=0.7, depth=1.0, width=0.66)
TERMINAL = (2.35, 1.72)      # (i, s) of the terminal pedestal
RAIL_RC = Lo.TP_BALCONY_R - 0.2


def C(y=W):
    return Lo.tp_centre(y)


def P(i, s, h=0.0):
    """Point in the pad frame: i towards the tower, s along the side axis, h above the walking surface."""
    return Lo.tp_point(i, s, W + h)


def pad_matrix(i=0.0, s=0.0, h=0.0):
    """Frame at a pad-frame point: local x = side, y = up, z = outward (away from the tower)."""
    inward, side = Lo.tp_axes()
    return K.basis(P(i, s, h), side, (0, 1, 0), -inward)


def local_xz(phi, r):
    """Pad-frame polar point (phi from the outward axis towards +side) as (i, s)."""
    a = math.radians(phi)
    return -r * math.cos(a), r * math.sin(a)


def balcony_outline(r=Lo.TP_BALCONY_R, neck=Lo.TP_NECK_HALF, start=16.95, steps=40):
    """Outline in world (x, z) of the balcony: circle around the pad plus the neck to the platform rim."""
    c = C(0)
    out = polar(1, Lo.TP_ANGLE)
    _, side = Lo.tp_axes()
    dr = math.sqrt(max(0.0, r * r - neck * neck))
    phi0 = math.degrees(math.atan2(neck, -dr))     # angle of the circle point at s = neck on the tower side
    pts = []
    root_r = start
    pts.append(polar(root_r, Lo.TP_ANGLE) - side * neck)
    for k in range(steps + 1):
        phi = -phi0 + (2 * phi0) * k / steps
        i, s = local_xz(phi, r)
        pts.append(c + (-out) * i + side * s)
    pts.append(polar(root_r, Lo.TP_ANGLE) + side * neck)
    return [(p.x, p.z) for p in pts]


def ccw(poly):
    area = sum(poly[k][0] * poly[(k + 1) % len(poly)][1] - poly[(k + 1) % len(poly)][0] * poly[k][1] for k in range(len(poly)))
    return poly if area > 0 else list(reversed(poly))


# ------------------------------------------------------------------ balcony
def build_balcony(m):
    b = m.part("SE_Teleporter_Balcony", "TELE", tuple(C(D)),
               {"ph_role": "supported balcony for the base teleporter, top flush with the walking plates"})
    Y = K.yflip_frame()
    out_line = ccw(balcony_outline())
    # slab body (graphite) and anti-slip top plate, fascia with an orange protective edge
    b.prism(out_line, SLAB_BOT, D, "graphite_dark", m=Y)
    top = ccw(balcony_outline(r=Lo.TP_BALCONY_R - 0.06, neck=Lo.TP_NECK_HALF - 0.06, start=16.97))
    b.prism(top, D, W, "deck", m=Y, wear=0.7)
    fascia = [(Lo.TP_BALCONY_R - 0.02, SLAB_BOT + 0.05), (Lo.TP_BALCONY_R + 0.1, SLAB_BOT + 0.12),
              (Lo.TP_BALCONY_R + 0.12, W - 0.2), (Lo.TP_BALCONY_R + 0.02, W - 0.16)]
    _, phi_lim = 0, math.degrees(math.atan2(Lo.TP_NECK_HALF, -math.sqrt(Lo.TP_BALCONY_R ** 2 - Lo.TP_NECK_HALF ** 2)))
    inward, side = Lo.tp_axes()
    c0 = C(0)
    # the lathe frame: local +z = outward, so the lathe angle (from +z towards +x) is phi measured towards +side
    LM = K.basis(c0, side, (0, 1, 0), -inward)
    b.lathe(fascia, "blue", n=72, closed=True, a0=-phi_lim + 2, a1=phi_lim - 2, m=LM, wear=0.2)
    b.lathe([(Lo.TP_BALCONY_R + 0.0, W - 0.2), (Lo.TP_BALCONY_R + 0.14, W - 0.18), (Lo.TP_BALCONY_R + 0.16, W + 0.06),
             (Lo.TP_BALCONY_R - 0.04, W + 0.08), (Lo.TP_BALCONY_R - 0.04, W - 0.2)], "red", n=72, closed=True,
            a0=-phi_lim + 1, a1=phi_lim - 1, m=LM, bev=0.01, wear=0.6)
    for k in range(9):
        phi = -110 + k * 27.5
        b.lathe([(Lo.TP_BALCONY_R + 0.11, W - 0.6), (Lo.TP_BALCONY_R + 0.13, W - 0.6), (Lo.TP_BALCONY_R + 0.13, W - 0.5),
                 (Lo.TP_BALCONY_R + 0.11, W - 0.5)], "cyan", n=72, closed=True, a0=phi - 4, a1=phi + 4, m=LM, d=1)
    # cantilever girders under the slab: tapering webs with cut-outs from the platform girder ring
    for s in (-1.35, 1.35):
        i0, i1 = 5.45, -2.9           # from r = 15.25 (inside the girder ring) to near the balcony tip
        F = K.basis(P(0, s, 0) - Vector((0, W, 0)), -inward, (0, 1, 0), side)   # x outward, y up, z side
        x0, x1 = -i0, -i1
        outline = [(x0, 0.75), (x1, SLAB_BOT - 0.35), (x1, SLAB_BOT + 0.02), (x0, SLAB_BOT + 0.02)]
        hole = [(x0 + 2.3, 1.55), (x1 - 0.5, SLAB_BOT - 0.22), (x1 - 0.5, SLAB_BOT - 0.12), (x0 + 2.3, SLAB_BOT - 0.12)]
        b.frame_prism(outline, hole, -0.14, 0.14, "graphite", m=F, bev=0.015)
        b.beam(F @ Vector((x0, 0.7, 0)), F @ Vector((x1, SLAB_BOT - 0.4, 0)), 0.42, 0.1, "gun", up=(0, 1, 0), bev=0.02)
        b.beam(F @ Vector((x0 + 0.1, SLAB_BOT - 0.045, 0)), F @ Vector((x1 + 0.03, SLAB_BOT - 0.045, 0)), 0.42, 0.1, "graphite_dark",
               up=(0, 1, 0), bev=0.0, d=1)
        for xs in (x0 + 1.9, (x0 + x1) / 2 + 0.6, x1 - 0.25):
            yb = 0.75 + (SLAB_BOT - 0.35 - 0.75) * (xs - x0) / (x1 - x0)
            b.box(tuple(F @ Vector((xs, (yb + SLAB_BOT + 0.012) / 2, 0))), (0.1, SLAB_BOT + 0.012 - yb, 0.4), "red", m=None,
                  rot=(0, Lo.TP_ANGLE - 90, 0), bev=0.01, d=1)
    for i in (2.2, 0.0, -2.2):
        b.beam(P(i, -1.5, SLAB_BOT - W - 0.15), P(i, 1.5, SLAB_BOT - W - 0.15), 0.26, 0.3, "graphite", up=(0, 1, 0), bev=0.02, d=1)
    # struts: from the girder ring at the ends of two cantilevers (+-15 deg) to the balcony underside, cast end lugs with pins
    for s in (-1, 1):
        a = Lo.TP_ANGLE + 15 * s * (1 if side.z > 0 else -1)
        lo = polar(16.05, a, 0.95)
        hi = P(-2.55, 1.15 * s, SLAB_BOT - W - 0.3)
        b.sweep([lo, hi], chamfer_rect(0.34, 0.34, 0.08), "blue", up=(0, 1, 0), bev=0.0, wear=0.2)
        b.sweep([lo.lerp(hi, 0.06), lo.lerp(hi, 0.14)], chamfer_rect(0.44, 0.44, 0.1), "red", up=(0, 1, 0), d=1, wear=0.4)
        b.sweep([lo.lerp(hi, 0.86), lo.lerp(hi, 0.94)], chamfer_rect(0.44, 0.44, 0.1), "red", up=(0, 1, 0), d=1, wear=0.4)
        for end in (lo, hi):
            b.box(tuple(end), (0.5, 0.5, 0.5), "graphite", rot=(0, a, 0), bev=0.04)
            b.cyl(tuple(end), 0.09, 0.62, "steel", n=10, rot=(0, a, 90), d=1)
        b.box(tuple(polar(16.3, a, 1.05)), (0.18, 0.95, 0.95), "graphite", rot=(0, a, 0), bev=0.03, d=1)
    # railing around the outer edge of the balcony and along the neck, joined to the deck railing ends
    phi_r = math.degrees(math.atan2(Lo.TP_NECK_HALF - 0.02, -math.sqrt(RAIL_RC ** 2 - (Lo.TP_NECK_HALF - 0.02) ** 2)))
    arc = [LM @ polar(RAIL_RC, -phi_r + 2 * phi_r * k / 36, 0) for k in range(37)]
    sg = 1 if side.z > 0 else -1           # deck railing end on the -side first, then the +side
    deck_end = [polar(Lo.RAIL_R, Lo.TP_ANGLE + Lo.tp_half_angle(Lo.RAIL_R) * sg),
                polar(Lo.RAIL_R, Lo.TP_ANGLE - Lo.tp_half_angle(Lo.RAIL_R) * sg)]
    path = [deck_end[0]] + arc + [deck_end[1]]
    for y, sec, col, dd in ((1.1, circle(0.055, 10), "red", 0), (0.62, circle(0.026, 6), "steel", 1),
                            (0.32, circle(0.022, 6), "steel", 2)):
        b.sweep([p + Vector((0, W + y, 0)) for p in path], sec, col, up=(0, 1, 0), d=dd, wear=0.35 if col == "red" else 0)
    for k, p in enumerate(path):
        if k in (0, len(path) - 1) or (k % 4 and k not in (1, len(path) - 2)):
            continue
        b.rod(p + Vector((0, W + 0.01, 0)), p + Vector((0, W + 1.08, 0)), 0.045, "blue", n=8)
        b.box(tuple(p + Vector((0, W + 0.02, 0))), (0.22, 0.04, 0.22), "graphite", bev=0.01, d=1)
    # supply conduit: terminal -> junction box -> framed pipe along the neck -> flush floor channel to the tower foot
    jb = P(3.2, 1.78, 0.0)
    b.box(tuple(jb + Vector((0, 0.42, 0))), (0.62, 0.84, 0.62), "graphite", rot=(0, Lo.TP_ANGLE, 0), bev=0.04)
    b.box(tuple(jb + Vector((0, 0.42, 0)) - side * 0.315), (0.5, 0.6, 0.02), "blue", rot=(0, Lo.TP_ANGLE - 90, 0), bev=0.0, d=1)
    b.box(tuple(jb + Vector((0, 0.66, 0)) - side * 0.33), (0.22, 0.06, 0.02), "cyan", rot=(0, Lo.TP_ANGLE - 90, 0), bev=0.0, d=1)
    tgt = polar(6.55, Lo.CONDUIT_ANGLE, W)
    start = jb + inward * 0.4
    ch = [start, start.lerp(tgt, 0.5), tgt]
    b.sweep(ch, [(-0.21, -0.12), (0.21, -0.12), (0.21, 0.008), (-0.21, 0.008)], "steel_dark", up=(0, 1, 0), wear=0.6)
    ch = [start.lerp(tgt, t) for t in (0.002, 0.5, 0.998)]
    b.sweep(ch, [(-0.06, 0.006), (0.06, 0.006), (0.06, 0.0115), (-0.06, 0.0115)], "cyan", up=(0, 1, 0), d=1)
    n = int((tgt - start).length / 1.2)
    for k in range(1, n):
        q = start.lerp(tgt, k / n)
        d = (tgt - start).normalized()
        b.beam(q - d * 0.02 + Vector((0, 0.015, 0)), q + d * 0.02 + Vector((0, 0.015, 0)), 0.46, 0.006, "graphite", up=(0, 1, 0),
               bev=0, d=2)
    # socket on the tower foot (orange frame, graphite plug housing)
    sk = polar(6.45, Lo.CONDUIT_ANGLE, W)
    b.box(tuple(sk + Vector((0, 0.38, 0))), (0.45, 0.76, 0.78), "red", rot=(0, Lo.CONDUIT_ANGLE, 0), bev=0.04, wear=0.4)
    b.box(tuple(sk + Vector((0, 0.42, 0)) + polar(0.39, Lo.CONDUIT_ANGLE)), (0.34, 0.46, 0.1), "graphite",
          rot=(0, Lo.CONDUIT_ANGLE, 0), bev=0.02, d=1)
    b.box(tuple(sk + Vector((0, 0.62, 0)) + polar(0.445, Lo.CONDUIT_ANGLE)), (0.24, 0.06, 0.02), "cyan",
          rot=(0, Lo.CONDUIT_ANGLE, 0), bev=0, d=1)
    # framed pipe from the junction box to the terminal, on the slab surface along the balcony edge
    tp = P(TERMINAL[0] + 0.2, TERMINAL[1], 0.0)
    pipe = [jb + side * 0.0 + Vector((0, 0.15, 0)) - inward * 0.32, tp + Vector((0, 0.15, 0))]
    b.sweep(pipe, circle(0.085, 10), "graphite", up=(0, 1, 0))
    for f in (0.2, 0.8):
        q = pipe[0].lerp(pipe[1], f)
        b.box(tuple(q - Vector((0, 0.05, 0))), (0.3, 0.2, 0.12), "red", rot=(0, Lo.TP_ANGLE, 0), bev=0.02, d=1)
    return b


# ------------------------------------------------------------------ teleporter
def arch_path(a):
    """Centre line of an arch in the pad frame (list of world points): rises at the foot, curves over the pad."""
    s0, top, tip = a["side"] * a["foot_s"], a["top"], a["side"] * a["tip_s"]
    i = a["i"]
    ctrl = K.bezier((s0, 0.45), (s0 * 1.05, top * 0.62), (s0 * 0.98, top * 1.03), (tip, top), 14)
    return [P(i, v.x, v.y) for v in ctrl]


def _outer_sign(a, p, x):
    """+1 if the frame x axis points away from the pad axis at p."""
    to_axis = P(a["i"], 0, (p - C()).y) - p
    return -1 if x.dot(to_axis) > 0 else 1


def build_arch(t, a):
    """Field arch: one swept body with a varying, chamfered cross-section (deep at the foot, slim at the head), split
    at a joint with side caps; orange armour on the outer face and the flanks, recessed emitters on the inner face,
    emitter head at the tip, cast foot block with orange gussets on a bolted flange."""
    pts = arch_path(a)
    inward, side = Lo.tp_axes()
    n = len(pts)
    W0, D0 = a["width"], a["depth"]
    scales = []
    for k in range(n):
        f = k / (n - 1)
        sw = 1.0 + 0.12 * math.sin(math.pi * min(1.0, f * 1.5))
        scales.append(((1.0 - 0.42 * f) * sw, (1.0 - 0.36 * f) * sw))
    sec = chamfer_rect(W0, D0, 0.14)
    split = 6
    frames = K.path_frames(pts, up=inward)
    t.sweep(pts[:split + 1], sec, "blue", up=inward, scales=scales[:split + 1], wear=0.3)
    t.sweep(pts[split:], sec, "blue", up=inward, scales=scales[split:], wear=0.15)

    def offset(k, along_x, along_y):
        p, tt, x, y = frames[k]
        return p + x * along_x + y * along_y

    # orange armour on the outer face (lower and upper shell, the joint stays visible) and flank plates
    for k0, k1 in ((1, split - 1), (split + 1, n - 3)):
        pts_a, sc_a = [], []
        for k in range(k0, k1 + 1):
            p, tt, x, y = frames[k]
            sg = _outer_sign(a, p, x)
            pts_a.append(p + x * sg * (W0 / 2 * scales[k][0] + 0.02))
            sc_a.append((1.0, scales[k][1]))
        t.sweep(pts_a, [(-0.035, -D0 * 0.4), (0.035, -D0 * 0.4), (0.035, D0 * 0.4), (-0.035, D0 * 0.4)], "red",
                up=inward, scales=sc_a, bev=0.01, wear=0.45)
    for e in (-1, 1):
        pts_f, sc_f = [], []
        for k in range(1, split):
            p, tt, x, y = frames[k]
            sg = _outer_sign(a, p, x)
            pts_f.append(p + y * e * (D0 / 2 * scales[k][1] + 0.015) + x * sg * W0 * 0.12 * scales[k][0])
            sc_f.append((scales[k][0], 1.0))
        t.sweep(pts_f, [(-W0 * 0.3, -0.025), (W0 * 0.3, -0.025), (W0 * 0.3, 0.025), (-W0 * 0.3, 0.025)], "red",
                up=inward, scales=sc_f, d=1, wear=0.4)
    # joint: graphite band around the split and a side cap (pin) on each flank
    p, tt, x, y = frames[split]
    sx, sy = scales[split]
    t.sweep([p - tt * 0.13, p + tt * 0.13], chamfer_rect(W0 * sx + 0.08, D0 * sy + 0.06, 0.12), "graphite", up=inward,
            bev=0.015, wear=0.5)
    for e in (-1, 1):
        c = p + y * e * (D0 / 2 * sy + 0.03)
        J = K.basis(c, x, y * e, tt)
        t.lathe([(0, 0), (0.36, 0), (0.36, 0.07), (0.3, 0.13), (0, 0.13)], "graphite", m=J, n=18, bev=0.01, wear=0.4)
        t.lathe([(0, 0.13), (0.16, 0.13), (0.16, 0.2), (0.12, 0.23), (0, 0.23)], "steel", m=J, n=14, d=1)
        t.lathe([(0.22, 0.125), (0.27, 0.125), (0.27, 0.145), (0.22, 0.145)], "cyan", m=J, n=18, closed=True, d=1)
        for k in range(6):
            q = J @ polar(0.3, 30 + 60 * k, 0.07)
            t.bolt(q, y * e, r=0.035, h=0.03, d=2)
    # emitter head at the tip, pointing along the arch towards the pad axis
    p, tt, x, y = frames[-1]
    T = K.basis(p, x, tt, y)
    sx, sy = scales[-1]
    t.sweep([p - tt * 0.05, p + tt * 0.22], chamfer_rect(W0 * sx + 0.1, D0 * sy + 0.08, 0.1), "graphite", up=inward,
            bev=0.015, wear=0.3)
    t.lathe([(0, 0.2), (0.2, 0.2), (0.17, 0.3), (0, 0.33)], "cyan", m=T, n=14)
    # recessed emitters along the inner face (towards the pad axis)
    for k in range(2, n - 2, 2):
        p, tt, x, y = frames[k]
        sg = -_outer_sign(a, p, x)
        face = p + x * sg * (W0 / 2 * scales[k][0])
        E = K.basis(face, tt, y, x * sg)          # outline in (tangent, depth), extruded along the face normal
        dd = D0 * 0.6 * scales[k][1]
        win = chamfer_rect(0.3, dd - 0.12, 0.04)
        up = 0.018 if k == split else 0.0           # over the band of the joint
        t.frame_prism(chamfer_rect(0.46, dd, 0.07), win, -0.01, 0.04 + up, "graphite_dark", m=E, d=1)
        t.prism(win, -0.01, 0.026 + up, "cyan", m=E, d=1)     # the inner face is hollow: a lower light would sink into it
    # cast foot block on a bolted flange, orange gussets on the outer face
    F = pad_matrix(a["i"], a["side"] * a["foot_s"], 0.0)
    swap = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
    t.prism(chamfer_rect(1.45, 1.7, 0.22), 0.0, 0.1, "graphite", m=F @ swap, bev=0.02, wear=0.6)
    t.prism([(-0.62, 0.08), (0.62, 0.08), (0.62, 0.3), (0.44, 0.66), (-0.44, 0.66), (-0.62, 0.3)], -0.62, 0.62, "graphite",
            m=F, bev=0.03, wear=0.45)
    so = a["side"]
    for z in (-0.4, 0.4):
        G = F @ Matrix.Translation(Vector((so * 0.62, 0.08, z))) @ Matrix.Diagonal((so, 1, 1, 1))
        t.prism([(0, 0), (0.42, 0), (0.42, 0.1), (0.08, 0.62), (0, 0.62)], -0.06, 0.06, "red", m=G, bev=0.01, wear=0.5)
    for sx in (-0.45, 0.0, 0.45):
        for sz in (-0.74, 0.74):
            t.bolt(F @ Vector((sx, 0.1, sz)), (0, 1, 0), r=0.05, h=0.045, d=2)
    t.box((so * -0.625, 0.36, 0.0), (0.02, 0.12, 0.8), "cyan", m=F, bev=0, d=1)


def build_terminal(t):
    inward, side = Lo.tp_axes()
    i, s = TERMINAL
    base = P(i, s, 0.0)
    # face: towards the access path (-side) and the approaching player (+inward), tilted back 25 deg
    n = (-side * 0.8 + inward * 0.6).normalized()
    up = Vector((0, 1, 0))
    right = up.cross(n).normalized()        # screen x
    tilt = math.radians(25)
    face_n = (n * math.cos(tilt) + up * math.sin(tilt)).normalized()
    face_up = (up - face_n * up.dot(face_n)).normalized()
    head = base + Vector((0, 1.12, 0)) - n * 0.05
    # pedestal: tapered graphite column on a foot plate, orange kick guard
    PM = K.basis(base, right, up, n)
    t.prism(chamfer_rect(0.8, 0.62, 0.12), 0.0, 0.08, "graphite", m=PM @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1))),
            bev=0.015, wear=0.6)
    t.sweep([base + Vector((0, 0.06, 0)), base + Vector((0, 0.95, 0))], chamfer_rect(0.5, 0.36, 0.08), "blue", up=n,
            scales=[(1.0, 1.0), (0.8, 0.85)], wear=0.2)
    t.box(tuple(base + Vector((0, 0.2, 0)) + n * 0.19), (0.52, 0.3, 0.04), "red", m=None, rot=(0, math.degrees(math.atan2(n.x, n.z)), 0),
          bev=0.01, d=1, wear=0.7)
    # console head (tilted), screen with the ship silhouette and an orbit line
    H = K.basis(head, right, face_up, face_n)
    t.prism(chamfer_rect(0.9, 0.62, 0.1), -0.14, 0.04, "graphite", m=H, bev=0.02, wear=0.3)
    t.prism(chamfer_rect(0.98, 0.7, 0.12), -0.2, -0.14, "red", m=H, bev=0.01, d=1, wear=0.4)
    t.prism(chamfer_rect(0.76, 0.48, 0.06), 0.04, 0.05, "screen", m=H)
    ship = [(0.0, 0.17), (0.035, 0.1), (0.04, 0.02), (0.13, -0.06), (0.13, -0.1), (0.04, -0.07), (0.035, -0.12),
            (-0.035, -0.12), (-0.04, -0.07), (-0.13, -0.1), (-0.13, -0.06), (-0.04, 0.02), (-0.035, 0.1)]
    ship = list(reversed(ship))
    t.prism([(x * 1.1 - 0.08, y * 1.1 + 0.01) for x, y in ship], 0.05, 0.056, "cyan", m=H, d=1)
    orbit = [(0.12 + 0.2 * math.cos(math.radians(a)), 0.0 + 0.16 * math.sin(math.radians(a))) for a in range(-150, 151, 15)]
    t.sweep([H @ Vector((x, y, 0.056)) for x, y in orbit], [(-0.008, -0.002), (0.008, -0.002), (0.008, 0.002), (-0.008, 0.002)],
            "cyan_soft", up=face_n, d=2)
    for k in range(3):
        t.box((0.27 - k * 0.09, -0.19, 0.053), (0.06, 0.04, 0.006), "cyan_soft" if k else "warn", m=H, bev=0, d=2)
    # handle bar under the screen
    t.rod(H @ Vector((-0.3, -0.36, 0.0)), H @ Vector((0.3, -0.36, 0.0)), 0.025, "steel", n=8, d=1)
    return head, face_up, face_n


def build_teleporter(m):
    t = m.part("SE_Teleporter", "TELE", tuple(C()),
               {"ph_role": "base teleporter: pivot = pad centre on the walking surface; TeleportPad sits here",
                "ph_teleporter": True})
    inward, side = Lo.tp_axes()
    c = C()
    PM = pad_matrix(0.0, 0.0, 0.01)
    # flush stand plate: anti-slip disc, steel rim with a fine groove, cyan target ring, centre mark
    t.lathe([(0, -0.08), (Lo.TP_PAD_R, -0.08), (Lo.TP_PAD_R, -0.0075), (0, -0.0075)], "deck_dark", pos=(0, 0, 0), m=PM, n=40,
            closed=True, wear=0.5)
    t.lathe([(Lo.TP_PAD_R, -0.1), (Lo.TP_RIM_R, -0.1), (Lo.TP_RIM_R, -0.002), (Lo.TP_RIM_R - 0.04, 0.0),
             (Lo.TP_PAD_R + 0.04, 0.0), (Lo.TP_PAD_R, -0.002)], "steel_dark", m=PM, n=48, closed=True, wear=0.8)
    t.lathe([(Lo.TP_PAD_R - 0.02, -0.02), (Lo.TP_PAD_R + 0.07, -0.02), (Lo.TP_PAD_R + 0.07, 0.0035),
             (Lo.TP_PAD_R - 0.02, 0.0035)], "cyan", m=PM, n=48, closed=True, d=0)
    t.lathe([(1.05, -0.01), (1.12, -0.01), (1.12, -0.003), (1.05, -0.003)], "cyan_soft", m=PM, n=40, closed=True, d=1)
    t.lathe([(0, -0.01), (0.22, -0.01), (0.22, -0.003), (0, -0.003)], "cyan_soft", m=PM, n=16, d=1)
    for k in range(8):
        a = 22.5 + 45 * k
        t.box(tuple(PM @ polar(Lo.TP_RIM_R - 0.18, a, -0.001)), (0.05, 0.01, 0.2), "graphite_dark", rot=(0, a, 0), bev=0, d=2)
    # three floor arrows on the access path, pointing to the pad (= outward)
    for k in range(3):
        i = 2.45 + 0.55 * k
        A = pad_matrix(i, 0.0, 0.004)
        chev = [(-0.55, -0.1), (0.0, 0.26), (0.55, -0.1), (0.55, -0.32), (0.0, 0.04), (-0.55, -0.32)]
        # tip at +z of the pad frame = outward, towards the pad (drawn in (x, z))
        t.prism([(x, z) for x, z in chev], -0.004, 0.003, "cyan", m=A @ Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1))))
    # the two arches (left lower, right higher)
    build_arch(t, ARCH_L)
    build_arch(t, ARCH_R)
    head, fu, fn = build_terminal(t)
    lamp_pos = head + fu * 0.44 - fn * 0.06
    lamp = m.part("SE_Teleporter_Lamp", "TELE", tuple(lamp_pos), {"ph_follows": "SE_Teleporter",
                  "ph_role": "status light of the teleporter, pulsed by TeleportPad"})
    lamp.lathe([(0, -0.07), (0.07, -0.06), (0.09, 0.0), (0.07, 0.06), (0, 0.08)], "cyan", pos=tuple(lamp_pos), n=12)
    t.cyl(tuple(lamp_pos - Vector((0, 0.1, 0))), 0.06, 0.12, "graphite", n=10, d=1)
    # transparent light rings: target marker that keeps the view open (spun around the pad axis by TeleportPad)
    rc = C(W + 1.25)
    ring = m.part("SE_Teleporter_Ring", "TELE", tuple(rc), {"ph_follows": "SE_Teleporter",
                  "ph_role": "light rings over the pad, spun and pulsed by TeleportPad (pivot on the pad axis)"})
    for h, r, w in ((0.4, 1.52, 0.3), (1.3, 1.42, 0.22), (2.15, 1.32, 0.16)):
        y0, y1 = W + h - w / 2, W + h + w / 2
        ring.lathe([(r, y0), (r, y1)], "field", pos=(c.x, 0, c.z), n=48, caps=False)
        ring.lathe([(r - 0.012, y1), (r + 0.012, y1), (r + 0.012, y1 + 0.012), (r - 0.012, y1 + 0.012)], "cyan_soft",
                   pos=(c.x, 0, c.z), n=48, closed=True, d=1)
        for k in range(3):
            a = 120 * k + h * 40
            q = Vector((c.x, 0, c.z)) + polar(r + 0.02, a, W + h)
            ring.box(tuple(q), (0.05, w * 1.6, 0.16), "cyan", rot=(0, a, 0), bev=0, d=1)
    return t


def build_colliders(m):
    """Simple game colliders: slab (top = DeckHeight like COL_Platform_Deck), neck, railing, arch feet, terminal."""
    c = C(D)
    m.col_cyl("COL_Teleporter_Deck", (c.x, D - 0.3, c.z), Lo.TP_BALCONY_R, 0.6, 20)
    mid = polar((16.9 + 18.3) / 2, Lo.TP_ANGLE, D - 0.3)
    m.col_box("COL_Teleporter_Neck", tuple(mid), (2 * Lo.TP_NECK_HALF, 0.6, 18.3 - 16.9), rot=(0, Lo.TP_ANGLE, 0))
    inward, side = Lo.tp_axes()
    phi_r = math.degrees(math.atan2(Lo.TP_NECK_HALF, -math.sqrt(RAIL_RC ** 2 - Lo.TP_NECK_HALF ** 2)))
    LM = K.basis(C(0), side, (0, 1, 0), -inward)
    segs = 8
    for k in range(segs):
        a0 = -phi_r + 2 * phi_r * k / segs
        a1 = -phi_r + 2 * phi_r * (k + 1) / segs
        p0, p1 = LM @ polar(RAIL_RC, a0, 0), LM @ polar(RAIL_RC, a1, 0)
        q = (p0 + p1) / 2
        d = p1 - p0
        yaw = math.degrees(math.atan2(d.x, d.z))
        m.col_box("COL_Teleporter_Rail_%02d" % (k + 1), (q.x, W + 0.6, q.z), (0.2, 1.2, d.length + 0.05), rot=(0, yaw, 0))
    for k, sg in enumerate((-1, 1)):
        p0 = polar(Lo.RAIL_R, Lo.TP_ANGLE - Lo.tp_half_angle(Lo.RAIL_R) * sg * (1 if side.z > 0 else -1))
        p1 = LM @ polar(RAIL_RC, phi_r * sg, 0)
        q, d = (p0 + p1) / 2, p1 - p0
        m.col_box("COL_Teleporter_Rail_%02d" % (segs + k + 1), (q.x, W + 0.6, q.z), (0.2, 1.2, d.length + 0.1),
                  rot=(0, math.degrees(math.atan2(d.x, d.z)), 0))
    for a, tag in ((ARCH_L, "L"), (ARCH_R, "R")):
        q = P(a["i"], a["side"] * a["foot_s"], 1.3)
        m.col_box("COL_Teleporter_Arch_" + tag, tuple(q), (1.3, 2.6, 1.3), rot=(0, Lo.TP_ANGLE, 0))
    q = P(TERMINAL[0], TERMINAL[1], 0.65)
    m.col_box("COL_Teleporter_Terminal", tuple(q), (0.7, 1.3, 0.7), rot=(0, Lo.TP_ANGLE, 0))


def build(m):
    build_balcony(m)
    build_teleporter(m)
