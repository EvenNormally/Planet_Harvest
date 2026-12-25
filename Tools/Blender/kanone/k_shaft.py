"""Planet Harvest · Orbital cannon: the shaft to the planet heart, the climbing gear in the well of the hub and the anchor on
the heart (Unity space, see k_kit).

The shaft is fixed to the planet; the platform rides down on it. The model holds ONE segment (SE_Shaft_Segment), the game
stacks it down to the heart and cuts off what would stand above the roof of the well. In plan, seen from the axis:

    0 + 60 k deg    brake rail (tapered fin), guide rollers and brake jaw    SE_Shaft_Clamp_NN slides outwards to release
    30 + 60 k deg   rack, pinion between two cheeks, gear case and motor     SE_Shaft_Pinion_NN rolls on the rack

Teeth: involute pinion (pressure angle 25 deg) on a straight-sided rack. The rack pitch divides the
segment, so the teeth mesh over every joint, and a gap of the rack lies at PINION_Y, so they mesh as modelled."""
import math

from mathutils import Matrix, Vector

import k_kit as K
from k_kit import polar, rframe, circle
import k_layout as Lo

DOWN = Vector((0, -1, 0))
SWAP = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))     # outline (r, z), extruded along y
RACKS = [30 + 60 * k for k in range(6)]
RAILS = [60 * k for k in range(6)]
SEG0 = Lo.SHAFT_TOP - Lo.SHAFT_SEG          # foot of the modelled segment
CORE = 2.0                                  # tube
BAR = Lo.RACK_LINE - 0.125                  # root of the rack teeth = front of the rack bar
RACK_TIP = Lo.RACK_LINE + 0.09
RACK_HALF = 0.22                            # half width of the rack
FLANGE_R = 2.34
TAN = math.tan(math.radians(Lo.PRESSURE))


def column(p, section, h, color, F, **kw):
    """Outline (radius, tangential) carried up the whole segment. Its ends stay open like those of the tube: in the stack the
    next segment closes them, at the top the solid hub, at the bottom the heart."""
    n = len(section)
    mid = F @ (sum((Vector((r, 0, z)) for r, z in section), Vector()) / n)
    verts = [(r, y, z) for y in (0, h) for r, z in section]
    p.add((verts, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]), F, color,
          outward=lambda q: K.B((q.x - mid.x, 0, q.z - mid.z)), **kw)


def rack_half(r):
    """Half thickness (along y) of a rack tooth at radius r; BACKLASH is shared by both partners."""
    return Lo.RACK_PITCH / 4 - Lo.BACKLASH / 4 - (r - Lo.RACK_LINE) * TAN


def rail_half(r):
    """Half width of the brake rail at radius r: a fin that narrows outwards, so a jaw sliding outwards comes free."""
    return Lo.BRAKE_HALF + (Lo.BRAKE_TIP - max(r, 2.4)) * Lo.BRAKE_TAPER


def pinion_outline(steps):
    """Outline of the pinion around its axle, involute flanks in `steps` chords, a tooth pointing along -x (into the rack)."""
    r, n = Lo.PINION_R, Lo.PINION_TEETH
    base, tip, root = r * math.cos(math.radians(Lo.PRESSURE)), r + 0.105, r - 0.115
    inv = lambda q: math.sqrt(max(0.0, (q / base) ** 2 - 1)) - math.acos(min(1.0, base / q))      # noqa: E731
    half = (Lo.RACK_PITCH / 2 - Lo.BACKLASH / 2) / (2 * r)                        # half tooth at the pitch circle (rad)
    flank = [(root, half + inv(r) + 0.03)] + [(q, half + inv(r) - inv(q)) for q in [base + 0.004 + (tip - base - 0.004) * i / steps for i in range(steps + 1)]]
    out = []
    for k in range(n):
        a = math.pi + 2 * math.pi * k / n
        out += [(q * math.cos(a - t), q * math.sin(a - t)) for q, t in flank]
        out += [(q * math.cos(a + t), q * math.sin(a + t)) for q, t in reversed(flank)]
    return out


# ------------------------------------------------------------------ one segment of the shaft
def build_segment(m):
    h, y0 = Lo.SHAFT_SEG, SEG0
    p = m.part("SE_Shaft_Segment", "SUP", (0, y0, 0), {"ph_length": h, "k_tile": h, "ph_non_minable": True,
               "ph_role": "one piece of the shaft to the planet heart, pivot at its foot on the axis; stacked along -y, fixed to the planet"})
    lod = K.CUR_LOD
    T = Matrix.Translation((0, y0, 0))
    ring = (24, 12, 6)[lod]
    # tube with half a joint flange at either end: two stacked segments show one bolted flange
    prof = [(FLANGE_R, 0), (FLANGE_R, 0.16), (CORE, 0.18), (CORE, h - 0.18), (FLANGE_R, h - 0.16), (FLANGE_R, h)]
    p.add(K.geo_lathe(prof if lod < 2 else [(2.1, 0), (2.1, h)], ring, caps=False), T, "graphite", wear=0.4, outward=K.barrel_out)
    inner = CORE - (0.1 if lod == 0 else 0.25)
    for a in RACKS:
        F = T @ rframe(a, 0, 0)
        # rack: bar on a foot plate, teeth in front; from the second level on the teeth hide between two cheeks
        if lod == 0:
            w = RACK_HALF + 0.012
            column(p, [(inner, -0.36), (2.07, -0.36), (2.11, -w), (BAR, -w), (BAR, w), (2.11, w), (2.07, 0.36), (inner, 0.36)], h, "gun", F, wear=0.5)
            half0, half1 = rack_half(BAR - 0.01), rack_half(RACK_TIP)
            for k in range(int(round(h / Lo.RACK_PITCH))):
                y = (k + 0.5) * Lo.RACK_PITCH
                sec = [(BAR - 0.01, y - half0), (RACK_TIP, y - half1), (RACK_TIP, y + half1), (BAR - 0.01, y + half0)]
                verts = [(r, q, z) for z in (-RACK_HALF, RACK_HALF) for r, q in sec]
                p.add((verts, [(0, 1, 2, 3), (7, 6, 5, 4), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6)]), F, "steel", wear=0.8)
        elif lod == 1:
            w = RACK_HALF
            column(p, [(inner, -0.27), (RACK_TIP - 0.01, -0.27), (RACK_TIP - 0.01, -w), (BAR, -w), (BAR, w), (RACK_TIP - 0.01, w), (RACK_TIP - 0.01, 0.27), (inner, 0.27)], h, "gun", F, wear=0.5)
            n = int(round(h / Lo.RACK_PITCH))
            wave = [(BAR - 0.012 if k % 2 == 0 else RACK_TIP, k * Lo.RACK_PITCH / 2) for k in range(2 * n + 1)]
            verts = [(r, q, z) for r, q in wave for z in (-RACK_HALF - 0.02, RACK_HALF + 0.02)]
            p.add((verts, [(2 * k, 2 * k + 1, 2 * k + 3, 2 * k + 2) for k in range(2 * n)]), F, "steel", wear=0.8, outward=K.barrel_out)
        else:
            column(p, [(1.75, -0.25), (RACK_TIP - 0.05, -0.25), (RACK_TIP - 0.05, 0.25), (1.75, 0.25)], h, "gun_light", F, wear=0.6)
    tip = Lo.BRAKE_TIP
    for a in RAILS:
        F = T @ rframe(a, 0, 0)
        sec = [(inner, -rail_half(2.4)), (2.4, -rail_half(2.4)), (tip, -rail_half(tip)), (tip, rail_half(tip)), (2.4, rail_half(2.4)), (inner, rail_half(2.4))]
        column(p, sec if lod < 2 else [(1.75, -0.2), (tip, -0.12), (tip, 0.12), (1.75, 0.2)], h, "steel", F, wear=0.9)
    # bays between racks and rails: armour with a guide light on one side of a rail, cable run on the other
    for a in RAILS:
        A, C = T @ rframe(a + 12.2, 0, 0), T @ rframe(a - 12.2, 0, 0)
        for lo, hi in ((0.42, 3.72), (4.28, 7.58)):
            mid, ln = (lo + hi) / 2, hi - lo
            p.box((2.03, mid, 0), (0.14, ln, 0.4), "blue", m=A, bev=0, d=1 if lod == 0 else 2, wear=0.45)
            p.rivets([(A @ Vector((2.1, y, 0)), polar(1, a + 12.2)) for y in (lo + 0.16, hi - 0.16)], 0.065, 0.03, "steel", 4)
            p.box((2.1, mid, 0) if lod == 0 else (2.03, mid, 0), (0.05 if lod == 0 else 0.19, ln - 0.7, 0.09), "cyan", m=A, bev=0)
        for z, r, col in ((-0.1, 0.085, "steel_dark"), (0.11, 0.06, "rubber")):
            column(p, [(2.06 + x, z + y) for x, y in circle(r, 5, 0.5)], h, col, C, d=2, wear=0.5)
        for y in (1.6, 6.4):
            p.box((2.04, y, 0), (0.3, 0.13, 0.44), "red", m=C, bev=0, d=2, wear=0.5)
    # stiffening ring at half height, bolts of the joint flanges
    if lod == 0:
        p.lathe([(CORE - 0.02, y0 + 3.85), (2.24, y0 + 3.89), (2.24, y0 + 4.11), (CORE - 0.02, y0 + 4.15)], "red", n=24, closed=True, wear=0.5)
        for a in RAILS:
            for s in (-1, 1):
                for y, n in ((0.165, 1), (h - 0.165, -1)):
                    p.rivets([(polar(2.19, a + 9 * s, y0 + y), (0, n, 0))], 0.075, 0.045, "steel", 4)
    return p


# ------------------------------------------------------------------ climbing gear in the well
def drum(p, F, r, y, z0, prof, color, n, **kw):
    """Shell of a drum on a tangential axis: prof = [(radius, distance outwards from |z0|)], sign of z0 = side. Its foot stays
    open and has to end inside the part that carries it."""
    s = 1 if z0 > 0 else -1
    axis = F.to_3x3() @ Vector((0, 0, s))
    foot = F @ Vector((r, y, z0))
    p.add(K.geo_lathe([(q, d) for q, d in prof], K.seg(n), caps=False), K.axis_matrix(foot, axis), color,
          outward=lambda q: K.B((q - foot) - axis * (q - foot).dot(axis) + axis * 0.02), **kw)


def build_drive(m):
    d = m.part("SE_Shaft_Drive", "SUP", (0, 0, 0), {"ph_role": "climbing gear in the well of the hub: ring frame, six gear units on the racks, six brake stations on the rails"})
    top = Lo.WELL_TOP - 0.005
    out = Lo.DRIVE_R - 0.01
    pr, py = Lo.PINION_C, Lo.PINION_Y
    fine = K.CUR_LOD == 0
    # ring frame: box ring under the roof, lower ring that ties the units together, posts between them
    n = 36 if fine else 64                        # coarse levels keep enough corners for a ring of this size
    d.ring(4.12, out, top - 0.2, top, "gun", n=n, d=1, wear=0.5)
    d.ring(4.42, out, 0.5, 0.68, "red", n=n, wear=0.5)
    for a in RAILS:
        for off in (-8.9, 8.9):
            d.box((4.4725, 1.1, 0), (0.075, 1.0, 0.2), "gun", m=rframe(a + off, 0, 0), bev=0, d=1, wear=0.5)
    for a in RACKS:
        F = rframe(a, 0, 0)
        turn = F.to_3x3()
        for e in (-1, 1):
            # cheek with the bearing of the pinion
            side = [(2.8, 0.86), (2.9, 0.58), (3.12, 0.45), (4.18, 0.45), (4.32, 0.6), (4.32, top - 0.01), (2.8, top - 0.01)] if K.CUR_LOD < 2 else [(2.8, 0.7), (3.0, 0.45), (4.2, 0.45), (4.32, 0.6), (4.32, top - 0.01), (2.8, top - 0.01)]
            d.prism(side, *sorted((e * 0.3, e * 0.4)), "red", m=F, wear=0.5)
            drum(d, F, pr, py, e * 0.38, [(0.27, 0), (0.25, 0.1), (0, 0.1)], "graphite", 10, d=1, wear=0.5)
            d.rivets([(F @ Vector((r, 0.6, e * 0.4)), turn @ Vector((0, 0, e))) for r in (3.2, 3.5)], 0.05, 0.02, "steel", 4)
        # gear case behind the pinion with an inspection cover underneath
        d.prism([(3.78, 0.64), (3.92, 0.48), (4.28, 0.48), (4.38, 0.58), (4.38, 1.56), (3.78, 1.56)] if K.CUR_LOD < 2 else [(3.78, 0.48), (4.33, 0.48), (4.33, 1.56), (3.78, 1.56)],
                -0.31, 0.31, "graphite", m=F, wear=0.5)
        d.box((4.1, 0.475, 0), (0.3, 0.05, 0.4), "gun_light", m=F, bev=0, d=2, wear=0.6)
        d.rivets([(F @ Vector((4.1 + r, 0.45, z)), DOWN) for r, z in ((-0.1, 0.15), (0.1, -0.15))], 0.035, 0.005, "steel", 4)
        # motor on one side, holding brake on the other
        mr, my = 3.93, 1.0
        drum(d, F, mr, my, 0.38, [(0.36, 0), (0.36, 0.1), (0.31, 0.12), (0.31, 0.64), (0.24, 0.74), (0, 0.74)] if K.CUR_LOD < 2 else [(0.31, 0), (0.31, 0.72), (0, 0.72)], "blue", 12, wear=0.4)
        for z in (0.6, 0.76):
            drum(d, F, mr, my, z, [(0.3, -0.04), (0.36, 0.03), (0.3, 0.1)], "graphite", 12, d=2)
        d.box((mr, my + 0.36, 0.76), (0.3, 0.2, 0.34), "graphite", m=F, bev=0, d=1, wear=0.5)
        drum(d, F, mr, my, -0.38, [(0.3, 0), (0.3, 0.2), (0.24, 0.27), (0, 0.27)] if fine else [(0.3, 0), (0.3, 0.25), (0, 0.25)], "steel_dark", 12, d=1, wear=0.6)
        drum(d, F, mr, my, -0.46, [(0.29, -0.04), (0.345, 0.03), (0.29, 0.1)], "red", 12, d=2, wear=0.5)
        # supply: hose from the terminal box to the ring, cable chain from the brake to the ring
        P = [F @ Vector(q) for q in ((mr + 0.05, my + 0.42, 0.9), (mr + 0.1, my + 0.62, 1.05), (4.15, 1.46, 1.3), (4.24, top - 0.16, 1.28))]
        d.sweep(K.bezier(*P, 3), circle(0.045, 5), "rubber", d=2)
        P = [F @ Vector(q) for q in ((4.02, 1.2, -0.56), (4.1, 1.75, -0.7), (4.2, 0.95, -1.0), (4.22, top - 0.15, -1.06))]
        d.sweep(K.bezier(*P, 5), [(-0.045, -0.08), (0.045, -0.08), (0.045, 0.08), (-0.045, 0.08)], "gun_light", d=2, up=turn @ Vector((1, 0, 0)), wear=0.6)
    jy, jh = Lo.CLAMP_Y, Lo.CLAMP_HALF_Y
    for a in RAILS:
        F = rframe(a, 0, 0)
        turn = F.to_3x3()
        for e in (-1, 1):
            # side wall: guides the jaw and carries the axles of the rollers
            side = [(2.8, jy - 0.16), (2.94, jy - jh - 0.06), (3.6, jy - jh - 0.06), (3.6, top), (2.8, top)] if K.CUR_LOD < 2 else [(2.8, 0.5), (3.6, 0.5), (3.6, top), (2.8, top)]
            d.prism(side, *sorted((e * 0.44, e * 0.52)), "graphite", m=F, wear=0.5)
            d.rivets([(F @ Vector((r, y, e * 0.52)), turn @ Vector((0, 0, e))) for r, y in ((3.45, 0.62), (3.0, 0.9))], 0.055, 0.02, "steel", 4)
            d.box((3.3, jy - jh - 0.06, e * 0.48), (0.5, 0.025, 0.05), "hazard", m=F, bev=0, d=2, wear=0.4)
        # guide roller on the crown of the rail
        for y in (jy + 0.6,):
            c = F @ Vector((Lo.BRAKE_TIP + 0.001 + Lo.ROLLER_R, y, 0))
            half = turn @ Vector((0, 0, 0.1))
            d.rod(c - half, c + half, Lo.ROLLER_R, "steel", n=12, d=1, wear=0.8)
            half = turn @ Vector((0, 0, 0.45))
            d.rod(c - half, c + half, 0.055, "graphite", n=5, d=2)
        # brake cylinder with its gland, thrust block on the ring frame, pressure line
        d.rod(F @ Vector((3.62, jy, 0)), F @ Vector((4.3, jy, 0)), 0.2, "gun_light", n=10, wear=0.5)
        d.rod(F @ Vector((3.54, jy, 0)), F @ Vector((3.7, jy, 0)), 0.25, "red", n=10, d=1, wear=0.5)
        d.box((3.57, 1.36, 0), (0.1, 0.62, 0.9), "graphite", m=F, bev=0, d=1, wear=0.5)
        d.box((4.35, jy + 0.02, 0), (0.24, 0.52, 0.56), "graphite", m=F, bev=0, wear=0.5)
        d.sweep([F @ Vector(q) for q in ((3.82, jy + 0.12, 0.1), (3.82, 1.3, 0.1), (4.02, 1.42, 0.1), (4.2, top - 0.18, 0.1))], circle(0.045, 4), "copper", d=2, up=turn @ Vector((0, 0, 1)))
    return d


def build_pinions(m):
    for k, a in enumerate(RACKS):
        q = polar(Lo.PINION_C, a, Lo.PINION_Y)
        g = m.part("SE_Shaft_Pinion_%02d" % (k + 1), "SUP", tuple(q), {"ph_follows": "SE_Shaft_Drive", "ph_length": round(Lo.PINION_R, 6),
                   "ph_role": "drive pinion on the rack of the shaft, ph_length = pitch radius; turns about the tangential axis cross(up, radial) by travel / ph_length"})
        F = Matrix.Translation(q) @ rframe(a).to_3x3().to_4x4()
        half = 0.18
        g.prism(pinion_outline(2) if K.CUR_LOD == 0 else pinion_outline(1) if K.CUR_LOD == 1 else circle(Lo.PINION_R + 0.04, 8), -half, half, "steel", m=F, wear=0.8)
        # painted web with one yellow mark: the turning shows
        g.prism(circle(0.31, K.seg(14)), -half - 0.025, half + 0.025, "red", m=F, d=1, wear=0.5)
        g.prism(circle(0.13, K.seg(8)), -half - 0.13, half + 0.13, "graphite", m=F, d=1)
        for e in (-1, 1):
            g.box((-0.215, 0, e * (half + 0.03)), (0.15, 0.07, 0.03), "hazard", m=F, bev=0, d=1)
            g.rivets([(F @ Vector((0.22 * c, 0.22 * s, e * (half + 0.025))), F.to_3x3() @ Vector((0, 0, e))) for c, s in (circle(1, 6)[k] for k in (0, 2, 4))], 0.045, 0.03, "steel", 4)


def build_clamps(m):
    tip, jy, jh = Lo.BRAKE_TIP, Lo.CLAMP_Y, Lo.CLAMP_HALF_Y
    face = 0.001                                                         # pads as good as on the rail, not in it
    for k, a in enumerate(RAILS):
        q = polar(Lo.CLAMP_R, a, jy)
        c = m.part("SE_Shaft_Clamp_%02d" % (k + 1), "SUP", tuple(q), {"ph_follows": "SE_Shaft_Drive", "ph_travel_min": 0.0, "ph_travel_max": Lo.CLAMP_TRAVEL,
                   "ph_role": "brake jaw on the rail of the shaft, modelled closed; slides outwards (radially) by ph_travel_max to release"})
        F = rframe(a, 0, jy)
        r0 = Lo.PAD_R0
        lining = lambda r: rail_half(r) + face                           # noqa: E731
        back = tip + 0.035
        # fork around the fin, lining on both flanks, painted back with bolts, piston rod into the cylinder
        for e in (-1, 1):
            z = lambda v: e * v                                          # noqa: E731,B023
            c.prism([(r0, z(lining(r0))), (tip, z(lining(tip))), (tip, z(lining(tip) + 0.07)), (r0, z(lining(r0) + 0.07))], -jh + 0.03, jh - 0.03, "copper", m=F @ SWAP, d=1, wear=0.4)
            t = 0.06 if K.CUR_LOD < 2 else 0.0
            c.prism([(r0 + 0.02, z(lining(r0 + 0.02) + t)), (back, z(lining(tip) + t)), (back, z(0.39)), (r0 + 0.14, z(0.39)), (r0 + 0.02, z(0.32))], -jh, jh, "gun", m=F @ SWAP, wear=0.6)
        c.prism([(back - 0.004, -0.4), (3.04, -0.4), (3.16, -0.26), (3.16, 0.26), (3.04, 0.4), (back - 0.004, 0.4)], -jh - 0.012, jh + 0.012, "red", m=F @ SWAP, wear=0.5)
        c.rod(F @ Vector((3.1, 0, 0)), F @ Vector((3.8, 0, 0)), 0.11, "steel", n=10, wear=0.8)
        for z in (-0.24, 0.24):
            c.box((2.88, -jh - 0.022, z), (0.2, 0.03, 0.16), "hazard", m=F, bev=0, d=1)
        c.rivets([(F @ Vector((2.88 + r, -jh - 0.012, 0)), DOWN) for r in (-0.09, 0.09)], 0.05, 0.05, "steel", 6)


def build_signal(m):
    s = m.part("SE_Shaft_Signal", "SUP", (0, 0, 0), {"ph_follows": "SE_Shaft_Drive", "ph_anim": "blink emission",
               "ph_role": "six warning lamps under the drive ring: blink while the platform is lowered"})
    for a in RAILS:
        q = polar(4.2, a + 10.3, 0)
        F = Matrix.Translation(q)
        s.box((4.33, 0.75, 0), (0.24, 0.1, 0.24), "graphite", m=rframe(a + 10.3, 0, 0), bev=0, wear=0.5)
        s.lathe([(0, 0.76), (0.15, 0.76), (0.15, 0.665), (0, 0.665)], "graphite", n=8, m=F, d=2)
        s.lathe([(0, 0.72), (0.115, 0.72), (0.115, 0.54), (0.07, 0.47), (0, 0.47)] if K.CUR_LOD == 0 else [(0, 0.72), (0.115, 0.72), (0.09, 0.47), (0, 0.47)], "warn", n=8, m=F)
        # guard bars around the lens
        for k in range(3):
            c = polar(0.135, a + 60 + 120 * k, 0)
            s.beam(q + c + Vector((0, 0.7, 0)), q + c * 0.7 + Vector((0, 0.45, 0)), 0.025, 0.025, "steel", bev=0, d=2)


# ------------------------------------------------------------------ anchor on the heart
def heart(r):
    """Height of the surface of the heart at radius r, measured from its top."""
    return math.sqrt(Lo.HEART_R ** 2 - r * r) - Lo.HEART_R


CLAW = [(2.95, -0.08, 0.34), (3.3, -0.045, 0.36), (4.55, -0.045, 0.38), (5.2, -0.13, 0.35), (5.66, -0.42, 0.28), (5.88, -0.95, 0.2), (5.8, -1.75, 0.03),
        (5.5, -1.2, 0.18), (5.05, -0.98, 0.26), (4.3, -0.9, 0.32), (2.95, -0.8, 0.34)]      # (r, y, half width)


def build_foot(m):
    y0 = Lo.FOOT_Y
    f = m.part("SE_Shaft_Foot", "SUP", (0, y0, 0), {"ph_non_minable": True, "ph_length": Lo.HEART_R,
               "ph_role": "anchor of the shaft on the planet heart, pivot = highest point of the heart on the axis, ph_length = radius of the heart it is shaped for"})
    T = Matrix.Translation((0, y0, 0))
    # collar the shaft stands in, saddle plate that follows the heart, skirt into it. The collar is closed across the axis: in
    # the bare model it is the lid of the open tube above it, on the heart the shaft runs through it
    f.lathe([(0, -0.9), (0, -0.05), (3.0, -0.05), (3.1, -0.11), (3.9, heart(3.9) + 0.17), (4.05, heart(4.05) + 0.1), (4.05, -1.12), (3.8, -1.12), (3.6, -0.9)], "graphite", n=24, closed=True, m=T, wear=0.5)
    if K.CUR_LOD == 0:
        f.rivets([(polar(3.5, 60 * k + s, y0 - 0.168), polar(0.13, 60 * k + s, 1)) for k in range(6) for s in (15, 22, 38, 45)], 0.08, 0.05, "steel", 4)
    n, trim = len(CLAW), 15 if K.CUR_LOD == 0 else 0
    for k in range(6):
        a = 60 * k
        F = T @ rframe(a, 0, 0)
        verts = [(r, y, -w) for r, y, w in CLAW] + [(r, y, w) for r, y, w in CLAW]
        faces = [tuple(range(n - 1, -1, -1)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)]
        f.add((verts, faces), F, "gun", wear=0.6)
        # armour on its back, knuckle, cyan seams where it bites
        f.beam(F @ Vector((3.5, -0.075, 0)), F @ Vector((4.5, -0.075, 0)), 0.46, 0.07, "red", bev=0, d=1, wear=0.5)
        for e in (-1, 1):
            f.beam(F @ Vector((4.45, heart(4.45) + 0.04, e * 0.345)), F @ Vector((5.5, heart(5.5) + 0.04, e * 0.255)), 0.1, 0.06, "cyan", bev=0, d=1)
            f.box((4.72, -0.3, e * 0.34), (0.42, 0.26, 0.14), "graphite", m=F, bev=0, d=2, wear=0.5)
        # glowing seam of the skirt between the claws
        f.lathe([(4.02, heart(4.05) - 0.05), (4.1, heart(4.05) - 0.05), (4.1, heart(4.05) + 0.05), (4.02, heart(4.05) + 0.05)], "cyan", n=24, closed=True, a0=a + trim, a1=a + 60 - trim, m=T, d=1)
        # cross rib between the claws
        G = T @ rframe(a + 30, 0, 0)
        f.prism([(3.0, -0.2), (3.0, -0.06), (3.2, -0.06), (4.2, -0.22), (4.3, -0.6), (4.3, -1.0), (3.8, -1.0)], -0.11, 0.11, "red_dark", m=G, d=1, wear=0.5)


def build(m):
    build_segment(m)
    build_drive(m)
    build_pinions(m)
    build_clamps(m)
    build_signal(m)
    build_foot(m)
