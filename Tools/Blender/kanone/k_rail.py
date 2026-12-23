"""Planet Harvest · Orbital cannon: ring rail around the breech, vertical rail with rack at 270 deg, and the carriage
SE_Cabin that circles on the one and climbs the other (Unity space).

Frame F: local x = radius, y = up, z = tangential. The rail heads run at the constant radius RAIL_FACE outside the
muzzle ring, so the carriage passes every band, gallery end and the bell without touching anything. The guide ring has
the same running face: at the switch (270 deg) it opens and the rail heads take over its rollers. The carriage stands
on the crane rail of the box girder; going up it simply lifts off. Nothing static reaches beyond RAIL_FACE above the
crane rail, so the carriage passes the full circle."""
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


LEAD = 3.0                 # lead-in at the foot of the vertical rail: heads cut back to the circle of the guide ring


def rails(p, y0, y1, slim=False, lead=False):
    for e in (-1, 1):
        z = e * HZ
        if lead:
            on = lambda t: (math.sqrt(FACE ** 2 - t * t) - 0.002, t)       # noqa: E731  on the running circle
            sec = [(5.86, z - 0.2), (5.94, z - 0.2), (5.94, z - 0.06), (6.18, z - 0.06), (6.2, z - 0.17), on(z - 0.17), on(z + 0.17), (6.2, z + 0.17), (6.18, z + 0.06),
                   (5.94, z + 0.06), (5.94, z + 0.2), (5.86, z + 0.2)]
        elif slim:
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


def bracket(p, y, r0, big=True, sides=(-1, 1)):
    """Cantilever from a bolt band to the rails: saddle, two webs with a cut-out, red clamps around the rail feet.
    sides = flanks of each foot with a clamp, -1 towards the other rail."""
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
        for s in (e * side for side in sides):
            p.box((6.0, y, c + s * 0.27), (0.4, 0.48, 0.1), "red", m=F, bev=0, wear=0.6)
            p.rivets([(P(6.0, y, c + s * 0.32), F.to_3x3() @ Vector((0, 0, s)))], 0.07, 0.05, "steel", 6)


def smooth_ring(p, prof, color, a0=0.0, a1=360.0, n=72, **kw):
    p.lathe(prof, color, n=n, closed=True, a0=a0, a1=a1, **kw)


POSTS = [a for a in range(6, 360, 24) if Lo.adiff(a, Lo.RAIL_A) > 16 and Lo.adiff(a, Lo.LADDER_A) > 7]
CONSOLES = (48, 76, 96, 126, 162, 198, 232, 252, 282, 312)
TEETH = 132


def build_ring_rail(m):
    """Box girder with crane rail and gear rim, held by consoles on the breech; guide ring on posts above it."""
    y0, y1, gi, go = Lo.GIRDER_Y0, Lo.GIRDER_Y1, Lo.GIRDER_IN, Lo.GIRDER_OUT
    p = m.part("SE_Ring_Rail", "RAIL", (0, Lo.CRANE_Y, 0), {"ph_follows": "SE_Tower_Base", "ph_ring_radius": Lo.CRANE_R, "ph_slot_angle": Lo.RAIL_A,
               "ph_role": "ring rail of the carriage around the breech; ph_ring_radius = crane rail, ph_slot_angle = switch to the vertical rail"})
    # at the switch its inner edge steps back: there the foot of the vertical rail sinks past it on a shot
    pit = Lo.RAIL_PIT
    smooth_ring(p, [(gi, y0), (go - 0.12, y0), (go, y0 + 0.12), (go, y1 - 0.1), (go - 0.1, y1), (gi, y1)], "gun", Lo.RAIL_A + pit, Lo.RAIL_A - pit + 360, wear=0.45)
    smooth_ring(p, [(6.47, y0 + 0.005), (go - 0.127, y0 + 0.005), (go - 0.005, y0 + 0.127), (go - 0.005, y1 - 0.107), (go - 0.107, y1 - 0.005), (6.47, y1 - 0.005)], "gun",
                Lo.RAIL_A - pit - 0.15, Lo.RAIL_A + pit + 0.15, wear=0.45)
    # blue web plates on the inside of the flanges are never seen; the outer face carries a red band and the gear rim
    smooth_ring(p, [(go - 0.05, y0 + 0.02), (go + 0.18, y0 + 0.02), (go + 0.18, y0 + 0.24), (go - 0.05, y0 + 0.24)], "red", wear=0.5)
    smooth_ring(p, [(go - 0.05, 9.36), (7.49, 9.36), (7.49, 9.8), (go - 0.05, 9.8)], "steel_dark", wear=0.6)
    for k in range(TEETH):
        t = 360.0 * k / TEETH
        p.prism([(7.48, -0.115), (Lo.GEAR_R, -0.055), (Lo.GEAR_R, 0.055), (7.48, 0.115)], 9.4, 9.76, "steel", m=rframe(t, 0, 0) @ SWAP, d=1, wear=0.8)
    # crane rail with clips
    r, t = Lo.CRANE_R, Lo.CRANE_Y
    smooth_ring(p, [(r - 0.15, y1 - 0.01), (r + 0.15, y1 - 0.01), (r + 0.09, y1 + 0.05), (r + 0.09, t), (r - 0.09, t), (r - 0.09, y1 + 0.05)], "steel", wear=0.8)
    p.rivets([(polar(r + e * 0.22, 10 * k + 2, y1), UP) for k in range(36) for e in (-1, 1)], 0.06, 0.05, "steel_dark", 4)
    # underside: cross ribs, plate joints, work lights over the deck
    for k in range(24):
        a = 15 * k
        if a != Lo.RAIL_A:
            p.box((6.8, y0 - 0.03, 0), (0.96, 0.08, 0.12), "graphite", m=rframe(a, 0, 0), bev=0, d=1, wear=0.5)
        if k % 2 == 0:
            p.lathe([(6.62, y0 - 0.05), (6.98, y0 - 0.05), (6.98, y0 + 0.01), (6.62, y0 + 0.01)], "graphite_dark", n=96, closed=True, a0=a + 4.2, a1=a + 10.8, d=1)
            p.lathe([(6.7, y0 - 0.075), (6.9, y0 - 0.075), (6.9, y0 - 0.04), (6.7, y0 - 0.04)], "warn", n=96, closed=True, a0=a + 5, a1=a + 10, d=0)
    p.rivets([(polar(go + 0.18, 10 * k, y0 + 0.13), polar(1, 10 * k)) for k in range(36)], 0.07, 0.05, "steel", 5)
    # consoles on the breech: twin webs with a cut-out, saddle and bolts
    for a in CONSOLES:
        G = rframe(a, 0, 0)
        # inner edge raked where ladder and pipes of the barrel come down behind it on a shot
        rake = 0.2 if min(Lo.adiff(a, Lo.LADDER_A), Lo.adiff(a, Lo.PIPES_A)) < 8 else 0.0
        for e in (-1, 1):
            p.frame_prism([(5.5, 6.35), (5.72, 6.35), (7.3, 8.6), (7.3, y0 + 0.02), (5.5 + rake, y0 + 0.02)],
                          [(5.72, 7.0), (5.78, 7.0), (6.95, 8.62), (6.95, 8.8), (5.72 + 0.7 * rake, 8.8)], e * 0.2 - 0.05, e * 0.2 + 0.05, "red", m=G, wear=0.55)
        q0, q1 = G @ Vector((5.74, 6.32, 0)), G @ Vector((7.34, 8.6, 0))
        p.beam(q0, q1, 0.6, 0.08, "red_dark", up=polar(1, a) - UP, wear=0.5)
        p.box((7.32, 8.8, 0), (0.08, 0.5, 0.62), "red_dark", m=G, bev=0, wear=0.5)
        p.box((5.72, 6.42, 0), (0.22, 0.44, 0.8), "graphite", m=G, bev=0.02, wear=0.5)
        p.rivets([(G @ Vector((5.83, 6.42, z)), polar(1, a)) for z in (-0.31, 0.31)] +
                 [(q0.lerp(q1, f) + (polar(0.031, a) - UP * 0.022), polar(1, a) - UP * 0.7) for f in (0.2, 0.5, 0.8)], 0.08, 0.07, "steel", 6)
    # guide ring on raking posts: takes the tilt of the carriage; open at the switch
    f = Lo.RAIL_FACE
    a0, a1 = Lo.RAIL_A + Lo.GUIDE_GAP, Lo.RAIL_A - Lo.GUIDE_GAP + 360
    g0, g1 = Lo.GUIDE_Y0, Lo.GUIDE_Y1
    smooth_ring(p, [(f - 0.1, g0), (f, g0), (f, g1), (f - 0.1, g1)], "steel", a0, a1, wear=0.7)
    for y in (g1 - 0.06,):
        smooth_ring(p, [(f - 0.115, y), (f - 0.02, y), (f - 0.02, y + 0.12), (f - 0.115, y + 0.12)], "red", a0 + 0.1, a1 - 0.1, wear=0.5, d=1)
    for a in POSTS:
        G = rframe(a, 0, 0)
        p.box((f - 0.17, (y1 + g1) / 2 - 0.02, 0), (0.14, g1 - y1, 0.3), "red", m=G, bev=0, wear=0.5)
        p.box((f - 0.12, y1 + 0.05, 0), (0.44, 0.12, 0.56), "graphite", m=G, bev=0, d=1, wear=0.5)
        p.rivets([(G @ Vector((f - 0.1, y, 0)), polar(1, a)) for y in (10.3, 10.9, 11.5)], 0.06, 0.05, "steel", 5)
    for i, a in enumerate(POSTS):
        b = POSTS[(i + 1) % len(POSTS)]
        if (b - a) % 360 != 24:
            continue
        # sagging tie rods between the posts, a half ring at mid height
        p.sweep([polar(f - 0.14, a + 0.5 + 23 * t / 4, 11.0 + 0.7 * abs(t / 2 - 1)) for t in range(5)], circle(0.04, 5), "gun", d=1, wear=0.5)
        p.sweep([polar(f - 0.225, a + 0.5 + 23 * t / 4, 11.0 - 0.7 * abs(t / 2 - 1)) for t in range(5)], circle(0.04, 5), "gun", d=1, wear=0.5)


def build_rail(m):
    # the switch: portal columns that end the guide ring, lead-in tongues, lock housing and signals
    p = m.part("SE_Rail_Base", "RAIL", (tuple(P(FACE, D))), {"ph_follows": "SE_Tower_Base", "ph_slot_angle": Lo.RAIL_A,
               "ph_role": "switch between ring rail and vertical rail: portal, lock housing and signals"})
    y1, f = Lo.GIRDER_Y1, FACE
    gap = math.radians(Lo.GUIDE_GAP)
    for e in (-1, 1):
        G = rframe(Lo.RAIL_A + e * (Lo.GUIDE_GAP + 1.2), 0, 0)
        p.box((f - 0.21, (y1 + Lo.GUIDE_Y1 + 0.2) / 2, 0), (0.38, Lo.GUIDE_Y1 + 0.2 - y1, 0.42), "red", m=G, bev=0.03, wear=0.5)
        for k in range(6):
            p.box((f - 0.02, y1 + 0.3 + 0.3 * k, 0), (0.024, 0.15, 0.4), "hazard", m=G, bev=0, d=1, wear=0.5)
        p.box((f - 0.2, Lo.GUIDE_Y1 + 0.26, 0), (0.3, 0.12, 0.34), "graphite", m=G, bev=0.02)
        p.cyl(tuple(G @ Vector((f - 0.2, Lo.GUIDE_Y1 + 0.44, 0))), 0.12, 0.26, "warn", n=12)
        p.cyl(tuple(G @ Vector((f - 0.2, Lo.GUIDE_Y1 + 0.59, 0))), 0.15, 0.05, "graphite", n=12, d=1)
        # tongue between guide ring and rail head
        z0, z1 = f * math.sin(gap) + 0.02, 0.99
        for y in (Lo.GUIDE_Y0 + 0.1, Lo.GUIDE_Y1 - 0.12):
            p.prism([(6.2, e * z0), (math.sqrt(f * f - z0 * z0) - 0.003, e * z0), (math.sqrt(f * f - z1 * z1) - 0.003, e * z1), (6.2, e * z1)][::e], y - 0.09, y + 0.09, "steel", m=F @ SWAP, wear=0.8)
        # lock bolts through the girder from the housing below
        p.cyl(tuple(P(6.62, y1 + 0.06, e * 0.36)), 0.12, 0.2, "steel", n=12, wear=0.7)
        p.rod(P(6.9, 8.06, e * 0.62), P(6.9, 8.5, e * 0.62), 0.17, "gun_light", n=12, wear=0.5)
        p.rod(P(6.9, 7.98, e * 0.62), P(6.9, 8.08, e * 0.62), 0.21, "red", n=12, d=1)
    p.box((6.64, y1 + 0.03, 0), (0.24, 0.08, 1.9), "red_dark", m=F, bev=0, wear=0.6)
    # lock housing, open at the top towards the breech: the pit the rail foot sinks into on a shot
    p.prism([(5.5, 7.3), (6.2, 8.45), (7.36, 8.45), (7.36, 9.04), (6.46, 9.04), (6.46, 8.66), (5.5, 8.66)], -1.05, 1.05, "graphite", m=F, bev=0.03, wear=0.5)
    p.box((7.37, 8.74, 0), (0.05, 0.4, 1.8), "gun", m=F, bev=0, d=1)
    for k in range(6):
        p.box((7.4, 8.74, -0.75 + 0.3 * k), (0.03, 0.26, 0.16), "hazard" if k % 2 == 0 else "graphite_dark", m=F, bev=0, d=1)
    for e in (-1, 1):
        p.prism([(5.5, 6.0), (5.75, 6.0), (7.4, 8.4), (7.4, 9.04), (5.5, 9.04)], e * 1.13 - 0.08, e * 1.13 + 0.08, "red", m=F, bev=0.02, wear=0.55)
        # painted segment of the gear rim's band: here the carriage changes over
    for k in range(9):
        p.lathe([(7.5, Lo.GIRDER_Y0 + 0.05), (7.535, Lo.GIRDER_Y0 + 0.05), (7.535, Lo.GIRDER_Y0 + 0.21), (7.5, Lo.GIRDER_Y0 + 0.21)],
                "hazard" if k % 2 == 0 else "graphite_dark", n=180, closed=True, a0=Lo.RAIL_A - 9 + 2 * k, a1=Lo.RAIL_A - 7 + 2 * k, d=1, wear=0.5)
    for i in range(Lo.N_SEG):
        y0 = Lo.BASE_TOP + i * Lo.SEG_H
        p = m.part("SE_Rail_%02d" % (i + 1), "RAIL", tuple(P(FACE, y0)), {"ph_follows": "SE_Tower_Segment_%02d" % (i + 1),
                   "ph_role": "rail and rack along barrel segment %d" % (i + 1)})
        if i == 0:
            rails(p, y0, y0 + LEAD, lead=True)
        rails(p, y0 + (LEAD if i == 0 else 0), y0 + Lo.SEG_H)
        rack(p, y0, y0 + Lo.SEG_H)
        ties(p, [y0 + t for t in (0.7, 1.7, 3.9, 6.4, 7.4)])
        for y in (2.78, 5.26):
            bracket(p, y0 + y, Lo.BAND_R, sides=(-1,) if i == 0 and y < 3 else (-1, 1))      # the lowest one passes the portal of the switch on a shot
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
    p.box((5.6, c0 + 1.6, 0), (0.5, 0.48, 1.0), "red", m=F, bev=0.03, wear=0.5)
    bracket(p, c0 + 3.8, Lo.BAND_R)
    for e in (-1, 1):
        p.box((6.12, c0 + 9.16, e * HZ), (0.2, 0.9, 0.6), "graphite", m=F, bev=0.02, wear=0.6)
        p.prism([(5.5, c0 + 6.0), (6.22, c0 + 6.0), (6.22, c0 + 7.0), (5.62, c0 + 7.0)], e * HZ - 0.1, e * HZ + 0.1, "red", m=F, bev=0.02, wear=0.5)
        for z in (-0.24, 0.24):
            p.rivets([(P(6.22, c0 + 9.16 + dy, e * HZ + z), polar(1, Lo.RAIL_A)) for dy in (-0.32, 0.32)], 0.06, 0.05, "steel", 6)


# ------------------------------------------------------------------ carriage
PINION = (FACE + 0.02 + 0.43, 11.5)            # on the rack of the vertical rail
RING_PINION = (Lo.GEAR_R + 0.01 + 0.43, 10.6)  # radius and tangential offset (deg) on the gear rim


def gear(p, G, r, half, teeth, bore=0.12):
    """Spur gear around local z of G, tip radius r + 0.07."""
    p.prism(circle(r - 0.03, K.seg(16)), -half, half, "steel", m=G, wear=0.6)
    for k in range(teeth):
        a = 2 * math.pi * (k + 0.5) / teeth
        p.box((r * math.cos(a), r * math.sin(a), 0), (0.14, 0.11, 2 * half - 0.02), "steel_dark", m=G, rot=(0, 0, math.degrees(a)), bev=0, d=1, wear=0.9)
    p.prism(circle(bore, 10), -half - 0.11, half + 0.11, "graphite", m=G)


def build_carriage(m):
    c = m.part("SE_Cabin", "CABIN", tuple(P(FACE, D)), {"ph_anim": "circle around the barrel axis on the ring rail; translate along local Y on the vertical rail",
               "ph_travel_min": 0.0, "ph_travel_max": Lo.TRAVEL, "ph_slot_angle": Lo.RAIL_A, "ph_ring_radius": Lo.CRANE_R,
               "ph_role": "carriage of the loading arm, modelled at the switch (ph_slot_angle = its azimuth there), standing on the ring rail"})
    ry = Lo.ROLLER_Y
    top = Lo.TURRET_Y
    for e in (-1, 1):
        # side beams with roller pairs for the vertical rail and guide shoes around them
        c.box((6.98, 11.75, e * 0.82), (0.36, 2.2, 0.62), "gun", m=F, bev=0.04, wear=0.5)
        for y in ry:
            c.cyl(tuple(P(FACE + 0.18, y, e * HZ)), 0.175, 0.26, "steel", n=12, rot=(0, Lo.RAIL_A, 90), wear=0.8)
            c.cyl(tuple(P(FACE + 0.18, y, e * HZ)), 0.07, 0.52, "graphite", n=8, rot=(0, Lo.RAIL_A, 90), d=1)
        for y in ((ry[0] + ry[1]) / 2, (ry[2] + ry[3]) / 2):
            for z in (0.56, 1.04):
                c.box((6.63, y, e * z), (0.42, 0.86, 0.07), "red", m=F, bev=0.015, wear=0.6)
        # guide rollers with an upright axis against the guide ring
        G = rframe(Lo.RAIL_A + e * 13.2, 0, 0)
        q = G @ Vector((FACE + 0.215, (Lo.GUIDE_Y0 + Lo.GUIDE_Y1) / 2, 0))
        c.cyl(tuple(q), 0.2, 0.3, "steel", n=14, wear=0.8)
        c.cyl(tuple(q), 0.08, 0.56, "graphite", n=8, d=1)
        for dy in (-0.23, 0.23):
            c.box((6.83, q.y + dy, -e * 0.1), (0.6, 0.09, 0.42), "red", m=G, bev=0.015, wear=0.6)
        c.box((7.06, q.y, -e * 0.26), (0.2, 0.62, 0.34), "red_dark", m=G, bev=0.02, wear=0.5)
        # bogie on the crane rail: two wheels between side plates, sweeper at its end
        ar = Lo.CRANE_R
        s0, s1 = sorted((Lo.RAIL_A + e * 4.2, Lo.RAIL_A + e * 17.6))
        for r0, r1 in ((ar - 0.16, ar - 0.115), (ar + 0.115, ar + 0.18)):
            c.lathe([(r0, 10.27), (r1, 10.27), (r1, 10.7), (r0, 10.7)], "red", n=96, closed=True, a0=s0 + 0.1, a1=s1 - 0.1, wear=0.6)
        c.lathe([(ar - 0.17, 10.62), (ar + 0.19, 10.62), (ar + 0.19, 10.78), (ar - 0.17, 10.78)], "red_dark", n=96, closed=True, a0=s0, a1=s1, wear=0.5)
        for off in (7.0, 14.6):
            W0 = rframe(Lo.RAIL_A + e * off, 0, Lo.CRANE_Y + 0.215)
            c.rod(W0 @ Vector((ar - 0.09, 0, 0)), W0 @ Vector((ar + 0.09, 0, 0)), 0.21, "steel", n=16, wear=0.8)
            c.rod(W0 @ Vector((ar + 0.18, 0, 0)), W0 @ Vector((ar + 0.24, 0, 0)), 0.12, "graphite", n=10, d=1)
        S = rframe(Lo.RAIL_A + e * 18.0, 0, 0)
        c.box((ar, 10.45, 0), (0.42, 0.4, 0.1), "hazard", m=S, bev=0.01, wear=0.5)
        c.box((ar, 10.22, 0), (0.24, 0.11, 0.05), "rubber", m=S, bev=0, d=1)
        c.cyl(tuple(S @ Vector((ar + 0.02, 10.74, 0))), 0.08, 0.16, "warn", n=10)
        # beam from the housing to the end of the bogie
        s = P(7.5, 10.95, -e * 0.9)
        c.beam(s, s.lerp(S @ Vector((ar + 0.02, 10.88, -e * 0.24)), 0.9789), 0.3, 0.26, "gun", wear=0.5)
    for y in (10.86, 12.3):
        c.box((7.0, y, 0), (0.32, 0.34, 1.1), "gun", m=F, bev=0.03, wear=0.5)
    # drive for the climb: gear case beside the pinion, motors outboard
    r, y = PINION
    for e in (-1, 1):
        c.box((7.0, y, e * 0.33), (0.66, 1.0, 0.16), "graphite", m=F, bev=0.03, d=0)
        c.cyl(tuple(P(7.1, 11.12, e * 1.4)), 0.3, 0.5, "gun_light", n=14, rot=(0, Lo.RAIL_A, 90), bev=0.03, wear=0.4)
        for k in range(3):
            c.cyl(tuple(P(7.1, 11.12, e * (1.26 + 0.13 * k))), 0.325, 0.03, "graphite", n=14, rot=(0, Lo.RAIL_A, 90), d=1)
    # drive for the ring: upright motors over the gear rim, gear case, bracket to the housing
    rr, off = RING_PINION
    for e in (-1, 1):
        G = rframe(Lo.RAIL_A + e * off, 0, 0)
        q = G @ Vector((rr + 0.06, 0, 0))
        c.lathe([(0, 9.86), (0.4, 9.86), (0.44, 9.92), (0.44, 10.16), (0.3, 10.24), (0, 10.24)], "graphite", pos=tuple(q), n=16, wear=0.5)
        c.lathe([(0, 10.22), (0.29, 10.22), (0.31, 10.28), (0.31, 11.16), (0.2, 11.28), (0, 11.28)], "blue", pos=tuple(q), n=16, wear=0.4)
        for k in range(4):
            c.lathe([(0.3, 10.4 + 0.18 * k), (0.345, 10.4 + 0.18 * k), (0.345, 10.45 + 0.18 * k), (0.3, 10.45 + 0.18 * k)], "graphite", pos=tuple(q), n=16, closed=True, d=1)
        c.cyl(tuple(q + UP * 11.33), 0.13, 0.1, "red", n=10, d=1)
        for yy in (10.04, 10.98):
            s = P(8.12, yy, -e * 0.9)
            c.beam(s, s.lerp(Vector((q.x, yy, q.z)), 0.86), 0.34, 0.14, "red", wear=0.6)
    # main housing: hangs in front of the gear rim; armour, frame strips, louvres, gauge, warning stripes
    out = [(7.76, 8.98), (8.62, 8.74), (9.02, 9.12), (9.02, 11.9), (8.74, 12.3), (7.12, 12.3), (7.12, 10.82), (7.76, 10.6)]
    c.prism(out, -1.0, 1.0, "red", m=F, bev=0.05, wear=0.55)
    for e in (-1, 1):
        o2 = [(7.86, 9.08), (8.58, 8.88), (8.9, 9.18), (8.9, 11.84), (8.68, 12.18), (7.24, 12.18), (7.24, 10.94), (7.86, 10.7)]
        c.frame_prism(o2, 0.17, e * 1.0 - 0.05, e * 1.0 + 0.05, "gun", m=F, bev=0.0, wear=0.5)
        for k in range(5):
            c.box((8.36, 9.5 + 0.2 * k, e * 1.02), (0.72, 0.06, 0.08), "graphite_dark", m=F, rot=(e * 25, 0, 0), bev=0, d=1)
        c.prism(chamfer_rect(0.9, 0.7, 0.1), e * 1.0 - 0.03, e * 1.0 + 0.03, "blue_dark", m=F @ Matrix.Translation((8.2, 11.45, 0)), d=1, wear=0.5)
        nrm = F.to_3x3() @ Vector((0, 0, e))
        c.rivets([(P(8.82, 9.4 + 0.42 * k, e * 1.05), nrm) for k in range(6)] + [(P(7.94, 9.3 + 0.4 * k, e * 1.05), nrm) for k in range(4)] +
                 [(P(7.45 + 0.36 * k, 12.1, e * 1.05), nrm) for k in range(4)], 0.055, 0.045, "steel", 6)
        c.box((9.04, 10.4, e * 0.86), (0.1, 2.5, 0.2), "gun", m=F, bev=0.02, wear=0.6)
        # work lights over the containers
        L = F @ trs((9.0, 8.86, e * 0.62), (0, 0, 38))
        c.box((0, 0, 0), (0.34, 0.2, 0.42), "graphite", m=L, bev=0.02, wear=0.5)
        c.box((0.02, -0.11, 0), (0.24, 0.03, 0.32), "warn", m=L, bev=0, d=0)
    c.prism(chamfer_rect(1.2, 0.72, 0.1), -0.02, 0.08, "graphite_dark", m=F @ trs((9.02, 10.95, 0), (0, 90, 0)), bev=0.015)
    for k in range(3):
        c.box((9.11, 10.95, -0.3 + 0.3 * k), (0.03, 0.46, 0.18), "cyan", m=F, bev=0, d=0)
    for k in range(6):
        c.box((9.03, 9.55, -0.625 + 0.25 * k), (0.04, 0.34, 0.25), "hazard" if k % 2 == 0 else "graphite_dark", m=F, bev=0, d=1, wear=0.8)
    # top plate and seat of the slewing ring, hoses from the beams into the housing
    c.box((8.1, 12.4, 0), (2.0, 0.22, 2.2), "gun", m=F, bev=0.03, wear=0.6)
    t = P(Lo.TURRET_R, 0)
    c.lathe([(0, 12.49), (1.08, 12.49), (1.08, 12.62), (0.98, 12.67), (0.98, top - 0.02), (0, top - 0.02)], "graphite", pos=tuple(t), n=28, wear=0.5)
    c.rivets([(t + polar(1.03, a, 12.645), polar(0.447, a, 0.894)) for a in range(0, 360, 30)], 0.05, 0.05, "steel", 6)
    for e in (-1, 1):
        pts = [P(7.02, 12.0, e * 1.14), P(7.1, 12.6, e * 1.36), P(7.5, 12.8, e * 1.2), P(7.6, 12.5, e * 0.98)]
        c.sweep(K.bezier(*pts, 6), circle(0.05, 6), "rubber", d=1)
    # pinions (own parts: may be spun)
    q = P(r, y)
    g = m.part("SE_Cabin_Pinion", "CABIN", tuple(q), {"ph_follows": "SE_Cabin", "ph_length": 0.4, "ph_role": "drive pinion on the rack, pitch radius 0.40 m; optional spin around the tangential axis"})
    gear(g, Matrix.Translation(q) @ F.to_3x3().to_4x4(), 0.36, 0.13, 10)
    for k, e in enumerate((-1, 1)):
        q = rframe(Lo.RAIL_A + e * off, 0, 0) @ Vector((rr, 9.58, 0))
        g = m.part("SE_Cabin_RingPinion_%02d" % (k + 1), "CABIN", tuple(q), {"ph_follows": "SE_Cabin", "ph_length": 0.4,
                   "ph_role": "drive pinion on the gear rim of the ring rail, pitch radius 0.40 m; optional spin around local Y"})
        gear(g, Matrix.Translation(q) @ SWAP, 0.36, 0.17, 10)
    return c
