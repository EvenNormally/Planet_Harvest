"""Planet Harvest · Orbital cannon: rail with rack at 270 deg and the carriage SE_Cabin that climbs it (Unity space).

Frame F: local x = radius, y = up, z = tangential. The rail heads run at the constant radius RAIL_FACE outside the
muzzle ring, so the carriage passes every band, gallery end and the bell without touching anything."""
import math

from mathutils import Matrix, Vector

import k_kit as K
from k_kit import polar, rframe, trs, chamfer_rect, circle
import k_layout as Lo

D = Lo.DECK
W = Lo.WALK
UP = Vector((0, 1, 0))
F = rframe(Lo.RAIL_A, 0, 0)
FACE = Lo.RAIL_FACE
HZ = Lo.RAIL_HALF
SWAP = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))     # outline (r, z), extruded along y


def P(r, y, z=0.0):
    return F @ Vector((r, y, z))


def rails(p, y0, y1, slim=False):
    for e in (-1, 1):
        z = e * HZ
        if slim:
            sec = [(6.2, z - 0.17), (FACE, z - 0.17), (FACE, z + 0.17), (6.2, z + 0.17)]
        else:
            sec = [(5.86, z - 0.2), (5.94, z - 0.2), (5.94, z - 0.06), (6.22, z - 0.06), (6.24, z - 0.17), (FACE, z - 0.17), (FACE, z + 0.17),
                   (6.24, z + 0.17), (6.22, z + 0.06), (5.94, z + 0.06), (5.94, z + 0.2), (5.86, z + 0.2)]
        p.prism(sec, y0, y1, "steel", m=F @ SWAP, wear=0.7)


def rack(p, y0, y1):
    p.box((6.23, (y0 + y1) / 2, 0), (0.06, y1 - y0, 0.34), "gun", m=F, bev=0)
    n = int(round((y1 - y0) / 0.25))
    for k in range(n):
        y = y0 + (y1 - y0) * (k + 0.5) / n
        p.prism([(6.25, y - 0.085), (6.38, y - 0.04), (6.38, y + 0.04), (6.25, y + 0.085)], -0.15, 0.15, "steel_dark", m=F, d=1, wear=0.9)


def ties(p, ys, slim=False):
    for y in ys:
        r0, r1 = (6.19, 6.27) if slim else (5.94, 6.2)
        p.box(((r0 + r1) / 2, y, 0), (r1 - r0, 0.16, 2 * HZ - 0.1), "gun", m=F, bev=0, d=1)


def bracket(p, y, r0, big=True):
    """Cantilever from a bolt band to the rails: saddle, two webs with a cut-out, red clamps around the rail feet."""
    p.box((r0 + 0.04, y, 0), (0.14, 0.66, 2.0), "graphite", m=F, bev=0, wear=0.5)
    p.rivets([(P(r0 + 0.11, y + dy, z), polar(1, Lo.RAIL_A)) for z in (-0.88, 0.88) for dy in (-0.22, 0.22)], 0.08, 0.07, "steel", 6)
    for e in (-1, 1):
        z = e * 0.56
        if big:
            p.frame_prism([(r0, y - 1.0), (r0 + 0.14, y - 1.0), (5.95, y - 0.16), (5.95, y + 0.16), (r0, y + 0.16)],
                          [(r0 + 0.12, y - 0.74), (r0 + 0.16, y - 0.76), (5.78, y - 0.2), (5.78, y + 0.02), (r0 + 0.12, y + 0.02)],
                          z - 0.05, z + 0.05, "red", m=F, wear=0.5)
        c = e * HZ
        p.box((5.82, y, c), (0.12, 0.5, 0.66), "red", m=F, bev=0, wear=0.5)
        for s in (-1, 1):
            p.box((6.0, y, c + s * 0.27), (0.4, 0.5, 0.1), "red", m=F, bev=0, wear=0.6)
            p.rivets([(P(6.0, y, c + s * 0.32), F.to_3x3() @ Vector((0, 0, s)))], 0.07, 0.05, "steel", 6)


def build_rail(m):
    # foot: deck shoe, buffers under the carriage, brackets on the breech waist and collar
    p = m.part("SE_Rail_Base", "RAIL", (tuple(P(FACE, D))), {"ph_follows": "SE_Tower_Base", "ph_role": "rail foot, deck to y 10"})
    p.box((6.35, W + 0.06, 0), (1.5, 0.14, 2.9), "graphite", m=F, bev=0.02, wear=0.6)
    p.rivets([(P(r, W + 0.13, z), UP) for r in (5.95, 6.75) for z in (-1.25, 1.25)], 0.1, 0.09, "steel", 6)
    rails(p, W + 0.1, Lo.BASE_TOP)
    rack(p, W + 0.2, Lo.BASE_TOP)
    ties(p, (3.9, 4.8, 7.0, 7.9))
    for e in (-1, 1):
        p.cyl(tuple(P(6.95, W + 0.13, e * 0.75)), 0.2, 0.14, "rubber", n=12)
        p.box((5.85, 3.7, e * HZ), (0.24, 1.1, 0.5), "red", m=F, bev=0.03, wear=0.6)
    p.box((5.8, 5.85, 0), (0.3, 0.7, 2.1), "red", m=F, bev=0.03, wear=0.6)
    p.box((5.98, 9.4, 0), (0.34, 0.56, 2.1), "graphite", m=F, bev=0.03, wear=0.6)
    for i in range(Lo.N_SEG):
        y0 = Lo.BASE_TOP + i * Lo.SEG_H
        p = m.part("SE_Rail_%02d" % (i + 1), "RAIL", tuple(P(FACE, y0)), {"ph_follows": "SE_Tower_Segment_%02d" % (i + 1),
                   "ph_role": "rail and rack along barrel segment %d" % (i + 1)})
        rails(p, y0, y0 + Lo.SEG_H)
        rack(p, y0, y0 + Lo.SEG_H)
        ties(p, [y0 + t for t in (0.7, 1.7, 3.9, 6.4, 7.4)])
        for y in (2.78, 5.26):
            bracket(p, y0 + y, Lo.BAND_R)
        # fish plates on the joint
        for e in (-1, 1):
            p.box((6.08, y0 + 0.3, e * HZ), (0.24, 0.56, 0.2), "graphite", m=F, bev=0.01, d=1)
    c0 = Lo.CROWN_Y
    p = m.part("SE_Rail_Crown", "RAIL", tuple(P(FACE, c0)), {"ph_follows": "SE_Tower_Crown", "ph_role": "rail end beside the muzzle, up to y 84"})
    rails(p, c0, c0 + 6.4)
    rails(p, c0 + 6.4, Lo.MUZZLE_Y - 0.02, slim=True)
    rack(p, c0, Lo.MUZZLE_Y - 0.02)
    ties(p, [c0 + t for t in (0.7, 2.9, 5.0, 6.1)])
    ties(p, [c0 + t for t in (7.0, 7.8)], slim=True)
    bracket(p, c0 + 1.6, 5.42, big=False)
    p.box((5.6, c0 + 1.6, 0), (0.5, 0.5, 1.0), "red", m=F, bev=0.03, wear=0.5)
    bracket(p, c0 + 3.8, Lo.BAND_R)
    for e in (-1, 1):
        p.box((6.12, c0 + 9.16, e * HZ), (0.2, 0.9, 0.6), "graphite", m=F, bev=0.02, wear=0.6)
        p.prism([(5.5, c0 + 6.0), (6.22, c0 + 6.0), (6.22, c0 + 7.0), (5.62, c0 + 7.0)], e * HZ - 0.1, e * HZ + 0.1, "red", m=F, bev=0.02, wear=0.5)
        for z in (-0.24, 0.24):
            p.rivets([(P(6.22, c0 + 9.16 + dy, e * HZ + z), polar(1, Lo.RAIL_A)) for dy in (-0.32, 0.32)], 0.06, 0.05, "steel", 6)


# ------------------------------------------------------------------ carriage
PINION = (6.38 + 0.4, 5.2)


def build_carriage(m):
    c = m.part("SE_Cabin", "CABIN", tuple(P(FACE, D)), {"ph_anim": "translate along local Y on the rail", "ph_travel_min": 0.0,
                                                        "ph_travel_max": Lo.TRAVEL, "ph_role": "carriage of the loading arm"})
    for e in (-1, 1):
        # side beams with roller pairs on the rail heads and guide shoes around their outer edges
        c.box((6.98, 5.1, e * 0.82), (0.36, 3.6, 0.62), "gun", m=F, bev=0.04, wear=0.5)
        for y in (3.62, 4.14, 6.06, 6.58):
            c.cyl(tuple(P(FACE + 0.18, y, e * HZ)), 0.175, 0.26, "steel", n=14, rot=(0, Lo.RAIL_A, 90), wear=0.8)
            c.cyl(tuple(P(FACE + 0.18, y, e * HZ)), 0.07, 0.52, "graphite", n=8, rot=(0, Lo.RAIL_A, 90), d=1)
        for y in (3.88, 6.32):
            for z in (0.56, 1.04):
                c.box((6.62, y, e * z), (0.44, 0.9, 0.07), "red", m=F, bev=0.015, wear=0.6)
            c.box((6.44, y, e * 1.06), (0.3, 0.5, 0.1), "graphite", m=F, bev=0.015, d=1)
    for y in (3.5, 6.7):
        c.box((7.0, y, 0), (0.32, 0.4, 1.1), "gun", m=F, bev=0.03, wear=0.5)
    # drive: gear case beside the pinion, motors outboard
    r, y = PINION
    for e in (-1, 1):
        c.box((6.95, y, e * 0.33), (0.6, 1.1, 0.16), "graphite", m=F, bev=0.03, d=0)
        c.cyl(tuple(P(7.02, y, e * 1.36)), 0.36, 0.52, "gun_light", n=14, rot=(0, Lo.RAIL_A, 90), bev=0.03, wear=0.4)
        c.cyl(tuple(P(7.02, y, e * 1.63)), 0.27, 0.08, "red", n=14, rot=(0, Lo.RAIL_A, 90), d=1)
        for k in range(4):
            c.cyl(tuple(P(7.02, y, e * (1.2 + 0.1 * k))), 0.385, 0.03, "graphite", n=14, rot=(0, Lo.RAIL_A, 90), d=1)
    # main housing: red armoured box, frame strips, louvres, gauge, warning stripes
    out = [(7.1, 3.5), (8.62, 3.5), (9.06, 3.95), (9.06, 6.1), (8.74, 6.55), (7.1, 6.55)]
    c.prism(out, -1.0, 1.0, "red", m=F, bev=0.05, wear=0.55)
    for e in (-1, 1):
        o2 = [(7.2, 3.62), (8.56, 3.62), (8.94, 4.0), (8.94, 6.02), (8.68, 6.43), (7.2, 6.43)]
        c.frame_prism(o2, 0.2, e * 1.0 - 0.05, e * 1.0 + 0.05, "gun", m=F, bev=0.0, wear=0.5)
        for k in range(6):
            c.box((8.08, 4.5 + 0.2 * k, e * 1.02), (1.1, 0.06, 0.08), "graphite_dark", m=F, rot=(e * 25, 0, 0), bev=0, d=1)
        c.rivets([(P(7.3, 3.95 + 0.42 * k, e * 1.05), F.to_3x3() @ Vector((0, 0, e))) for k in range(6)] +
                 [(P(8.84, 4.2 + 0.42 * k, e * 1.05), F.to_3x3() @ Vector((0, 0, e))) for k in range(5)], 0.055, 0.045, "steel", 6)
        c.box((9.08, 5.0, e * 0.86), (0.1, 2.1, 0.2), "gun", m=F, bev=0.02, wear=0.6)
    c.prism(chamfer_rect(1.2, 0.72, 0.1), -0.02, 0.08, "graphite_dark", m=F @ trs((9.06, 5.3, 0), (0, 90, 0)), bev=0.015)
    for k in range(3):
        c.box((9.15, 5.3, -0.3 + 0.3 * k), (0.03, 0.46, 0.18), "cyan", m=F, bev=0, d=0)
    for k in range(6):
        c.box((9.07, 4.3, -0.625 + 0.25 * k), (0.04, 0.34, 0.25), "hazard" if k % 2 == 0 else "graphite_dark", m=F, bev=0, d=1, wear=0.8)
    c.box((8.4, 3.42, 0), (0.9, 0.2, 1.7), "graphite_dark", m=F, bev=0.03)
    # top plate and seat of the slewing ring
    c.box((8.0, 6.66, 0), (2.3, 0.22, 2.2), "gun", m=F, bev=0.03, wear=0.6)
    t = P(Lo.TURRET_R, 0)
    c.lathe([(0, 6.76), (1.08, 6.76), (1.08, 6.94), (0.98, 7.02), (0.98, 7.18), (0, 7.18)], "graphite", pos=tuple(t), n=28, wear=0.5)
    c.rivets([(t + polar(1.02, a, 6.95), UP) for a in range(0, 360, 30)], 0.05, 0.05, "steel", 6)
    for e in (-1, 1):
        c.prism([(6.9, 6.77), (7.15, 6.77), (7.15, 7.1), (6.9, 7.1)], e * 0.95 - 0.06, e * 0.95 + 0.06, "red", m=F, d=1)
        pts = [P(7.0, 6.1, e * 1.12), P(7.05, 6.6, e * 1.24), P(7.5, 6.95, e * 1.12), P(7.75, 6.98, e * 0.8)]
        c.sweep(K.bezier(*pts, 6), circle(0.05, 6), "rubber", d=1)
    # pinion on the rack (own part: may be spun around its tangential axis)
    q = P(r, y)
    g = m.part("SE_Cabin_Pinion", "CABIN", tuple(q), {"ph_follows": "SE_Cabin", "ph_role": "drive pinion on the rack, pitch radius 0.40 m; optional spin"})
    G = Matrix.Translation(q) @ F.to_3x3().to_4x4()
    g.prism(circle(0.33, 16), -0.13, 0.13, "steel", m=G, wear=0.6)
    for k in range(10):
        a = 2 * math.pi * (k + 0.5) / 10
        g.box((0.36 * math.cos(a), 0.36 * math.sin(a), 0), (0.14, 0.11, 0.24), "steel_dark", m=G, rot=(0, 0, math.degrees(a)), bev=0, d=1, wear=0.9)
    g.prism(circle(0.12, 10), -0.24, 0.24, "graphite", m=G)
    return c
