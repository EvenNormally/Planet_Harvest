"""Planet Harvest · Orbital cannon: breech, barrel segments, muzzle, recoil cylinders, braces and buyer hatch
(Unity space, see k_kit). Heavy riveted industry: staggered plate courses with butt straps, red bolt bands, patches,
ribs, a caged ladder, pipe runs, maintenance galleries, pressure vessels and steam valves."""
import math
import random

from mathutils import Matrix, Vector

import k_kit as K
from k_kit import polar, rframe, trs, chamfer_rect, circle
import k_layout as Lo

D = Lo.DECK
W = Lo.WALK
N = 48                     # segments of the barrel circumference
UP = Vector((0, 1, 0))
SWAP = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))     # outline (x, z), extruded along y


# ------------------------------------------------------------------ building blocks
def deg(width, r):
    return math.degrees(width / r)


def shell(p, a, width, y0, y1, r0, r1, color, d=0, wear=0.2, bev=0.0):
    """Curved plate on the barrel: centre angle a, tangential width in metres, from radius r0 to r1."""
    h = deg(width, r1) / 2
    steps = max(1, int(round(2 * h / 7.5)))
    p.add(K.geo_lathe([(r0, y0), (r1, y0), (r1, y1), (r0, y1)], steps, True, a - h, a + h), None, color, bev, d, wear)


def ring_rivets(p, y, r, count, color="steel_dark", start=0.0, size=0.06, h=0.045, n=5, skip=None, d=2):
    items = []
    for k in range(count):
        a = start + 360.0 * k / count
        if skip and skip(a):
            continue
        items.append((polar(r, a, y), polar(1, a)))
    p.rivets(items, size, h, color, n, d)


def handwheel(p, centre, normal, r, color="red", d=1):
    """Spoked hand wheel on a spindle."""
    m = K.axis_matrix(centre, normal)
    pts = [m @ Vector((r * c, 0, r * s)) for c, s in circle(1.0, 12)]
    p.sweep(pts, circle(r * 0.11, 4), color, closed=True, caps=False, up=normal, d=d, wear=0.6)
    for k in range(3):
        a = math.pi * k / 3
        v = m.to_3x3() @ Vector((r * math.cos(a), 0, r * math.sin(a)))
        lift = Vector(normal).normalized() * (0.004 * k)          # crossing spokes never share a plane
        p.beam(Vector(centre) - v + lift, Vector(centre) + v + lift, r * 0.12, r * 0.1, color, up=normal, bev=0, d=d, wear=0.5)
    n = Vector(normal).normalized()
    p.rod(Vector(centre) - n * r * 0.55, Vector(centre) + n * r * 0.16, r * 0.16, "steel", n=8, d=d)


def pipe_run(p, points, r, color, n=8, d=0, wear=0.25):
    p.sweep(points, circle(r, K.seg(n) if K.CUR_LOD else n), color, up=(1, 0.01, 0.02), d=d, wear=wear)


def near(a, b, half):
    return Lo.adiff(a, b) < half


def busy(a):
    """Angles that belong to the rail, the ladder and the pipe run."""
    return near(a, Lo.RAIL_A, 14) or near(a, Lo.LADDER_A, 7) or near(a, Lo.PIPES_A, 8)


# ------------------------------------------------------------------ breech (SE_Tower_Base, y 3..10)
FRONT_Z = 6.05             # flat face of the front casting
DOOR_Y, DOOR_R = 6.75, 1.22
FEET = (54, 134, 170, 190, 240, 300)


def build_base(m):
    p = m.part("SE_Tower_Base", "TOWER", (0, D, 0), {"ph_role": "breech of the cannon on the deck; loading door faces +z"})
    # foundation ring with anchor bolts, cast body, waist ring, collar under the first segment
    p.lathe([(4.6, D), (6.62, D), (6.62, W + 0.12), (6.42, D + 0.42), (4.6, D + 0.42)], "graphite", n=N, closed=True, wear=0.6)
    p.rivets([(polar(6.52, a, D + 0.29), polar(0.25, a, 0.2)) for a in range(5, 360, 10) if not near(a, 0, 24)], 0.1, 0.09, "steel_dark", 6)
    p.lathe([(4.4, D + 0.4), (5.62, D + 0.4), (5.62, 5.7), (5.5, 5.85), (5.5, 8.7), (4.4, 8.7)], "graphite_dark", n=N, closed=True)
    p.lathe([(5.4, 5.55), (5.86, 5.55), (5.94, 5.65), (5.94, 6.05), (5.86, 6.15), (5.4, 6.15)], "gun", n=N, closed=True, wear=0.4)
    ring_rivets(p, 5.85, 5.94, 36, "steel", 5, 0.085, 0.07, 6)
    p.lathe([(4.4, 8.6), (5.6, 8.6), (6.0, 8.95), (6.12, 9.1), (6.12, 9.72), (5.95, 9.86), (4.4, 9.86)], "red", n=N, closed=True, wear=0.5)
    p.lathe([(4.4, 9.8), (5.5, 9.8), (5.5, 9.93), (5.3, 9.99), (4.4, 9.99)], "gun", n=N, closed=True, wear=0.5)
    ring_rivets(p, 9.41, 6.12, 36, "steel", 0, 0.1, 0.08, 6)
    p.rivets([(polar(5.72, a, 9.86), UP) for a in range(4, 360, 12)], 0.09, 0.08, "steel_dark", 6)
    # armour plates between the ribs, two tiers, riveted
    rnd = random.Random(11)
    for (y0, y1, r) in ((D + 0.5, 5.5, 5.62), (6.2, 8.56, 5.5)):
        for k in range(12):
            a = 15 + 30 * k
            if near(a, 0, 26):
                continue
            col = rnd.choices(("blue", "blue_dark", "gun", "primer"), (5, 4, 2, 1))[0]
            shell(p, a, 2.62, y0, y1, r, r + 0.09 + 0.03 * (k % 2), col, wear=0.35)
            items = []
            for e in (-1, 1):
                for j in range(3):
                    items.append((polar(r + 0.09 + 0.03 * (k % 2), a + e * 11.9, y0 + 0.2 + (y1 - y0 - 0.4) * j / 2), polar(1, a + e * 11.9)))
            for j in range(4):
                for y in (y0 + 0.16, y1 - 0.16):
                    items.append((polar(r + 0.09 + 0.03 * (k % 2), a - 7 + 4.7 * j, y), polar(1, a - 7 + 4.7 * j)))
            p.rivets(items, 0.065, 0.05)
        for k in range(12):
            a = 30 * k
            if near(a, 0, 26):
                continue
            shell(p, a, 0.34, y0, y1, r, r + 0.2, "graphite", d=1, wear=0.5)
    # red wedge feet with foot plates (concept: red claws that hold the barrel on the deck)
    for a in FEET:
        F = rframe(a, 0, 0)
        p.prism([(5.4, D + 0.1), (7.75, D + 0.1), (7.75, D + 0.5), (6.3, 5.75), (5.4, 6.4)], -0.34, 0.34, "red", m=F, bev=0.05, wear=0.6)
        for e in (-1, 1):
            p.prism([(6.0, D + 0.5), (7.3, D + 0.5), (6.15, 5.2), (6.0, 5.2)], e * 0.34 - 0.03, e * 0.34 + 0.03, "red_dark", m=F, d=1, wear=0.4)
        p.box((7.2, D + 0.1, 0), (1.9, 0.12, 1.15), "graphite", m=F, bev=0.03, wear=0.6)
        for dz in (-0.45, 0.45):
            for r in (7.0, 7.95):
                p.bolt(F @ Vector((r, D + 0.16, dz)), UP, "steel", 0.08, 0.08)
        q0, q1 = F @ Vector((7.7, D + 0.58, 0)), F @ Vector((6.35, 5.67, 0))
        out = (polar(1, a) * 0.8 + UP * 0.22).normalized()
        p.rivets([(q0.lerp(q1, t) + polar(0.02, a), polar(2.25, a, 0) + UP * 1.45) for t in (0.1, 0.35, 0.6, 0.85)], 0.09, 0.07, "steel", 6)
    # fixed barrels of the recoil cylinders (the rods are SE_Recoil_XX)
    for a in Lo.RECOIL_ANGLES:
        c = polar(5.98, a)
        p.lathe([(0, D + 0.42), (0.4, D + 0.42), (0.4, 6.7), (0.34, 6.8), (0, 6.8)], "gun_light", pos=tuple(c), n=14, wear=0.35)
        for y in (D + 0.7, 4.9, 6.35):
            p.lathe([(0.36, y), (0.47, y), (0.47, y + 0.26), (0.36, y + 0.26)], "red", pos=tuple(c), n=14, closed=True, wear=0.5)
        p.box(tuple(polar(5.7, a, 5.0)), (0.36, 0.5, 0.6), "graphite", rot=(0, a, 0), bev=0.03, d=1)
    _front(p)
    _rear(p)
    # hand wheels of the gas valves around the body
    for a, y in ((84, 7.6), (142, 7.3), (218, 7.4), (292, 7.3)):
        handwheel(p, polar(5.95, a, y), polar(1, a), 0.34, "red" if a != 142 else "hazard")
        p.cyl(tuple(polar(5.7, a, y)), 0.2, 0.3, "graphite", n=8, rot=(90, a, 0), d=1)
    return p


def _front(p):
    """Front casting at 0 deg: a flat faced block with the round loading door, its dogs and hand wheel."""
    zf = FRONT_Z
    p.prism([(-2.75, 4.2), (2.75, 4.2), (2.75, zf - 0.35), (2.4, zf), (-2.4, zf), (-2.75, zf - 0.35)], D + 0.06, 9.0, "blue_dark", m=SWAP,
            bev=0.05, wear=0.45)
    # frame strips with bolts, warning strip above the desk
    for s in (-1, 1):
        p.box((s * 2.18, 6.55, zf + 0.04), (0.36, 4.3, 0.12), "gun", bev=0.02, wear=0.5)
        p.rivets([((s * 2.18, 4.6 + 0.48 * k, zf + 0.1), (0, 0, 1)) for k in range(9)], 0.075, 0.06, "steel", 6)
        p.prism([(4.9, D + 0.1), (6.6, D + 0.1), (6.6, D + 0.7), (zf, 5.0), (4.9, 5.0)], s * 2.95 - 0.2, s * 2.95 + 0.2, "red",
                m=Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1))), bev=0.04, wear=0.6)
    p.box((0, 8.66, zf + 0.05), (4.7, 0.5, 0.14), "gun", bev=0.02, wear=0.4)
    for k in range(12):
        p.box((-1.87 + 0.34 * k, 5.24, zf + 0.02), (0.34, 0.2, 0.05), "hazard" if k % 2 == 0 else "graphite_dark", bev=0, d=1, wear=0.7)
    # round loading door: seat ring, domed door, dogs, cross bar on a hinge, hand wheel
    M = trs((0, DOOR_Y, zf), (90, 0, 0))         # lathe axis -> +z
    r = DOOR_R
    p.lathe([(r - 0.1, -0.05), (r + 0.34, -0.05), (r + 0.34, 0.16), (r + 0.24, 0.24), (r - 0.1, 0.24)], "red", m=M, n=28, closed=True,
            bev=0.02, wear=0.5)
    p.lathe([(0, 0.0), (r - 0.04, 0.0), (r - 0.04, 0.3), (r - 0.22, 0.4), (0.5, 0.46), (0, 0.46)], "gun", m=M, n=28, wear=0.45)
    p.rivets([(M @ polar(r + 0.12, a, 0.24), (0, 0, 1)) for a in range(15, 360, 30)], 0.09, 0.08, "steel", 6)
    p.rivets([(M @ polar(r - 0.34, a, 0.42), (0, 0, 1)) for a in range(0, 360, 24)], 0.055, 0.045)
    for k in range(6):
        a = 30 + 60 * k
        q = M @ polar(r + 0.02, a, 0.34)
        p.box(tuple(q), (0.24, 0.62, 0.18), "steel_dark", rot=(0, 0, a), bev=0.02, d=1, wear=0.7)
    p.box((0, DOOR_Y, zf + 0.52), (2 * r + 0.75, 0.3, 0.14), "red_dark", bev=0.03, wear=0.5)
    p.cyl((r + 0.42, DOOR_Y, zf + 0.34), 0.13, 1.0, "steel", n=10, d=0)
    for e in (-1, 1):
        p.box((r + 0.42, DOOR_Y + e * 0.38, zf + 0.2), (0.34, 0.2, 0.44), "gun", bev=0.02, d=1)
    p.box((-r - 0.34, DOOR_Y, zf + 0.3), (0.2, 0.5, 0.6), "gun", bev=0.02, d=1)
    handwheel(p, (0, DOOR_Y, zf + 0.82), (0, 0, 1), 0.56, "red", d=0)
    # cages of the chamber lamps
    for k in range(4):
        x = LAMP_X[k]
        p.box((x, LAMP_Y, zf + 0.16), (0.66, 0.6, 0.12), "graphite_dark", bev=0.02)


LAMP_X = (-1.65, -0.55, 0.55, 1.65)
LAMP_Y = 8.66


def _rear(p):
    """Rear casting at 180 deg: exhaust louvres and a service door."""
    R = Matrix.Rotation(math.pi, 4, 'Y')
    p.prism([(-1.15, 4.2), (1.15, 4.2), (1.15, 5.95), (0.95, 6.1), (-0.95, 6.1), (-1.15, 5.95)], D + 0.06, 8.5, "blue_dark", m=R @ SWAP,
            bev=0.04, wear=0.4)
    p.box((0, 4.35, 6.12), (1.4, 2.1, 0.12), "primer", m=R, bev=0.03, wear=0.5)
    p.rivets([(R @ Vector((sx * 0.6, 3.5 + 0.42 * k, 6.18)), (0, 0, -1)) for sx in (-1, 1) for k in range(5)], 0.06, 0.05)
    handwheel(p, R @ Vector((0, 4.4, 6.42)), (0, 0, -1), 0.3)
    p.box((0, 7.0, 6.12), (1.7, 1.9, 0.1), "graphite_dark", m=R, bev=0.02)
    for k in range(7):
        p.box((0, 6.25 + 0.25 * k, 6.2), (1.56, 0.05, 0.2), "gun", m=R @ Matrix.Identity(4), rot=(28, 0, 0), bev=0, d=1, wear=0.6)


def build_status_display(m):
    """Charge desk in front of the breech (glow slot, tinted with the state by SpaceElevatorRig)."""
    s = m.part("SE_StatusDisplay", "DETAIL", (0, D, 0), {"ph_role": "charge desk at the breech, emissive screen (tinted with the state)"})
    z = FRONT_Z
    X = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))      # outline (z, y) extruded along x
    s.prism([(z - 0.1, W), (z + 0.62, W), (z + 0.72, W + 0.2), (z + 0.72, 4.05), (z + 0.1, 5.05), (z - 0.1, 5.05)], -1.55, 1.55, "graphite", m=X,
            bev=0.04, wear=0.5)
    for e in (-1, 1):
        s.prism([(z - 0.1, W), (z + 0.72, W), (z + 0.86, W + 0.2), (z + 0.86, 4.15), (z + 0.16, 5.2), (z - 0.1, 5.2)], e * 1.68 - 0.13, e * 1.68 + 0.13,
                "red", m=X, bev=0.03, wear=0.6)
        s.rivets([((e * 1.68, 3.35 + 0.32 * k, z + 0.86), (0, 0, 1)) for k in range(3)], 0.05, 0.04, "steel", 6)
    # tilted screen: normal (0, .62, 1) direction of the desk slope
    a, b = Vector((0, 4.05, z + 0.72)), Vector((0, 5.05, z + 0.1))
    up = (b - a).normalized()
    n = Vector((1, 0, 0)).cross(up)
    n = n if n.z > 0 else -n
    S = K.basis((a + b) / 2, (1, 0, 0), up, n)
    s.prism(chamfer_rect(2.9, 1.0, 0.1), 0.0, 0.05, "graphite_dark", m=S, bev=0.01)
    s.prism(chamfer_rect(2.0, 0.76, 0.06), 0.05, 0.065, "cyan", m=S @ Matrix.Translation((-0.36, 0, 0)))
    for k in range(3):
        s.cyl(tuple(S @ Vector((0.88, 0.28 - 0.28 * k, 0.07))), 0.08, 0.06, ("warn", "cyan_soft", "cyan_soft")[k], n=10, d=1,
              rot=(math.degrees(math.atan2(n.z, n.y)), 0, 0))
        s.box((1.18, 0.28 - 0.28 * k, 0.08), (0.24, 0.12, 0.08), "red", m=S, bev=0.01, d=1)
    s.box((0, 3.6, z + 0.73), (2.4, 0.5, 0.04), "gun", bev=0.01, d=1, wear=0.7)
    return s


def build_chamber_lights(m):
    for k in range(4):
        c = (LAMP_X[k], LAMP_Y, FRONT_Z + 0.22)
        p = m.part("SE_Chamber_Light_%02d" % (k + 1), "DETAIL", c, {"ph_follows": "SE_Tower_Base",
                   "ph_role": "chamber lamp %d: lit when the chamber is loaded (emission set in Unity)" % (k + 1)})
        M = trs(c, (90, 0, 0))
        p.lathe([(0, 0), (0.22, 0), (0.22, 0.1), (0.17, 0.2), (0.08, 0.26), (0, 0.27)], "cyan", m=M, n=14)
        p.lathe([(0.2, -0.01), (0.29, -0.01), (0.29, 0.1), (0.2, 0.1)], "red", m=M, n=14, closed=True, wear=0.5)
        for e in (-0.1, 0.1):
            p.sweep([M @ Vector((-0.26, 0.06, e)), M @ Vector((-0.2, 0.27, e)), M @ Vector((0, 0.33, e)), M @ Vector((0.2, 0.27, e)),
                     M @ Vector((0.26, 0.06, e))], circle(0.022, 5), "steel", up=(0, 1, 0), d=1)


def build_recoil(m):
    """Moving rods of the recoil cylinders: pivot at the upper end. Scaling local y shortens the rod; its lower end stays
    hidden in the fixed barrel for factors 0.6 .. 1.1."""
    for k, a in enumerate(Lo.RECOIL_ANGLES):
        top = polar(5.98, a, 8.98)
        p = m.part("SE_Recoil_%02d" % (k + 1), "TOWER", tuple(top), {"ph_length": round(8.98 - 4.2, 3),
                   "ph_role": "recoil rod, pivot at the upper end; squash local y"})
        c = polar(5.98, a)
        p.lathe([(0, 4.2), (0.23, 4.2), (0.23, 8.98), (0, 8.98)], "steel", pos=tuple(c), n=14, wear=0.6)
        p.lathe([(0.2, 8.4), (0.36, 8.4), (0.4, 8.5), (0.4, 8.98), (0.2, 8.98)], "red", pos=tuple(c), n=14, closed=True, bev=0.02, wear=0.5)
        p.lathe([(0.2, 7.3), (0.3, 7.3), (0.3, 7.42), (0.2, 7.42)], "rubber", pos=tuple(c), n=14, closed=True, d=1)


# ------------------------------------------------------------------ barrel segments
RIBS = (28.0, 90.0, 157.0, 192.0, 338.0)
BAND_Y = (2.78, 5.26)      # centres of the red bolt bands above the segment foot
DIGITS = {1: "bc", 2: "abged", 3: "abgcd", 4: "fgbc", 5: "afgcd", 6: "afgedc", 7: "abc", 8: "abcdefg"}


def digit_plate(p, number, y, a=0.0):
    """Riveted number plate with a stencilled digit."""
    r = Lo.PLATE_R + 0.03
    shell(p, a, 1.35, y - 0.78, y + 0.78, Lo.CORE_R, r + 0.05, "stencil", wear=0.7)
    p.rivets([(polar(r + 0.05, a + e * 6.9, y + f * 0.66), polar(1, a + e * 6.9)) for e in (-1, 1) for f in (-1, 0, 1)], 0.055, 0.045)
    bars = {"a": (0, 0.5, 0.62, 0.16), "g": (0, 0, 0.62, 0.16), "d": (0, -0.5, 0.62, 0.16), "b": (0.26, 0.25, 0.16, 0.44),
            "c": (0.26, -0.25, 0.16, 0.44), "f": (-0.26, 0.25, 0.16, 0.44), "e": (-0.26, -0.25, 0.16, 0.44)}
    for s in DIGITS[number]:
        x, dy, w, h = bars[s]
        # x to the right of a viewer who looks at the barrel from outside
        shell(p, a - deg(x, r), w, y + dy - h / 2, y + dy + h / 2, r, r + 0.066, "graphite_dark", d=1, wear=0.4)


def ladder(p, y0, y1, step=1.0):
    """Ladder with a back cage at LADDER_A, clear of the bolt bands."""
    a = Lo.LADDER_A
    F = rframe(a, 0, 0)
    r = 5.52
    for e in (-1, 1):
        p.beam(F @ Vector((r, y0, e * 0.25)), F @ Vector((r, y1, e * 0.25)), 0.05, 0.1, "gun_light", up=polar(1, a), bev=0, wear=0.5)
        for y in (y0 + 0.4, y0 + 2.78, y0 + 5.26, y1 - 0.4):
            if y1 - y0 > 6:
                p.box((r - 0.4, y, e * 0.25), (0.8, 0.08, 0.05), "gun", m=F, bev=0, d=1)
    n = int(round((y1 - y0) / 0.4))
    for k in range(n):
        p.box((r, y0 + 0.2 + 0.4 * k, 0), (0.045, 0.045, 0.5), "steel", m=F, bev=0, d=1, wear=0.9)
    if step:
        cage = [(r, -0.27), (r + 0.3, -0.4), (r + 0.6, -0.3), (r + 0.74, 0), (r + 0.6, 0.3), (r + 0.3, 0.4), (r, 0.27)]
        k = 0
        y = y0 + 0.6
        while y < y1:
            p.sweep([F @ Vector((x, y, z)) for x, z in cage], [(-0.012, -0.04), (0.012, -0.04), (0.012, 0.04), (-0.012, 0.04)], "red",
                    up=UP, d=1, wear=0.5)
            y += step
        for x, z in cage[1:-1]:
            p.beam(F @ Vector((x, y0, z)), F @ Vector((x, y1, z)), 0.045, 0.02, "red", up=F.to_3x3() @ Vector((x - r - 0.2, 0, z)), bev=0, d=1,
                   wear=0.4)


def pipe_strand(p, y0, y1):
    a = Lo.PIPES_A
    F = rframe(a, 0, 0)
    for z, r, c in ((-0.36, 0.14, "gun_light"), (-0.02, 0.1, "primer"), (0.24, 0.07, "steel_dark")):
        p.rod(F @ Vector((5.42, y0, z)), F @ Vector((5.42, y1, z)), r, c, n=8, wear=0.4)
    p.box((5.42, (y0 + y1) / 2, 0.52), (0.12, y1 - y0, 0.22), "graphite", m=F, bev=0)
    for y in (y0 + 0.45, y0 + 1.6, y0 + 3.6, y0 + 4.4, y0 + 6.5, y1 - 0.45):
        p.box((5.4, y, 0.06), (0.36, 0.12, 1.2), "red", m=F, bev=0, d=1, wear=0.6)
        p.box((5.05, y, 0.06), (0.6, 0.1, 0.2), "graphite", m=F, bev=0, d=1)
    p.cyl(tuple(F @ Vector((5.42, y0 + 0.02, -0.36))), 0.2, 0.12, "steel_dark", n=8, d=1)


def steam_valve(p, a, y, r=5.1):
    """Relief valve: flanged stub, body, bonnet, hand wheel and a bent blow-off pipe."""
    F = rframe(a, 0, y)
    p.rod(F @ Vector((4.7, 0, 0)), F @ Vector((5.5, 0, 0)), 0.17, "gun", n=8, d=0)
    p.rod(F @ Vector((4.82, 0, 0)), F @ Vector((4.92, 0, 0)), 0.34, "red", n=10, d=1, wear=0.5)
    p.rod(F @ Vector((5.5, -0.34, 0)), F @ Vector((5.5, 0.34, 0)), 0.22, "gun_light", n=8, d=0, wear=0.5)
    p.rod(F @ Vector((5.5, 0.34, 0)), F @ Vector((5.5, 0.44, 0)), 0.29, "graphite", n=8, d=1)
    handwheel(p, F @ Vector((5.5, 0.66, 0)), UP, 0.26)
    pipe_run(p, [F @ Vector((5.5, -0.3, 0)), F @ Vector((5.52, -0.75, 0)), F @ Vector((5.62, -0.95, 0.08)), F @ Vector((5.95, -1.05, 0.2))], 0.11, "primer", d=1)


def tanks(p, a, y0, y1, r=5.66):
    """Pair of strapped pressure vessels."""
    for e, col in ((-1, "red_dark"), (1, "gun_light")):
        aa = a + e * 4.0
        c = polar(r, aa)
        R = 0.33
        p.lathe([(0, y0), (0.16, y0 + 0.02), (R, y0 + 0.2), (R, y1 - 0.2), (0.16, y1 - 0.02), (0, y1)], col, pos=tuple(c), n=12, wear=0.35)
        p.cyl(tuple(polar(r, aa, y1 + 0.08)), 0.08, 0.2, "steel", n=8, d=1)
        for y in (y0 + 0.45, y1 - 0.45):
            p.lathe([(R - 0.02, y), (R + 0.035, y), (R + 0.035, y + 0.14), (R - 0.02, y + 0.14)], "graphite", pos=tuple(c), n=12, closed=True, d=1)
            p.beam(polar(4.75, aa, y + 0.07), polar(r - 0.25, aa, y + 0.07), 0.3, 0.12, "graphite", bev=0, d=1)
    pipe_run(p, [polar(r, a - 4, y1 + 0.16), polar(r - 0.1, a - 1.5, y1 + 0.34), polar(r - 0.1, a + 1.5, y1 + 0.34), polar(r, a + 4, y1 + 0.16)], 0.045,
             "steel_dark", n=6, d=1)


def gallery(p, ym):
    """Maintenance gallery: grated floor on cast brackets, open at the rail and at the ladder."""
    a0, a1 = Lo.LADDER_A + 9, Lo.RAIL_A - 20 + 360
    p.lathe([(4.82, ym), (6.12, ym), (6.12, ym + 0.07), (4.82, ym + 0.07)], "deck_dark", n=N, closed=True, a0=a0, a1=a1, wear=0.5)
    p.lathe([(6.1, ym - 0.14), (6.2, ym - 0.14), (6.2, ym + 0.2), (6.1, ym + 0.2)], "red", n=N, closed=True, a0=a0, a1=a1, wear=0.6)
    count = 13
    for k in range(count + 1):
        a = a0 + 1.0 + (a1 - a0 - 2.0) * k / count
        F = rframe(a, 0, 0)
        p.frame_prism([(4.78, ym - 1.25), (4.95, ym - 1.25), (6.08, ym - 0.2), (6.08, ym), (4.78, ym)],
                      [(4.9, ym - 0.98), (5.0, ym - 1.02), (5.78, ym - 0.26), (5.78, ym - 0.14), (4.9, ym - 0.14)], -0.07, 0.07, "gun", m=F, wear=0.4)
        p.box((6.12, ym + 0.6, 0), (0.06, 1.1, 0.06), "red", m=F, bev=0, d=0, wear=0.5)
    for h, r, dd in ((1.14, 0.05, 0), (0.64, 0.03, 1)):
        pts = K.arc_points(6.12, a0 + 1, a1 - 1, ym + h, 30)
        ends = [polar(4.95, a0 + 1, ym + h)] + pts + [polar(4.95, a1 - 1, ym + h)]
        p.sweep(ends, circle(r, 5 if h > 1 else 4), "red", d=dd, wear=0.5)
    for k in range(3):
        a = a0 + 40 + 95 * k
        p.box(polar(6.22, a, ym + 0.03), (0.5, 0.14, 0.04), "warn", rot=(0, a, 0), bev=0, d=1)


def segment_geo(p, i, y0):
    rnd = random.Random(100 + i)
    top = y0 + Lo.SEG_H
    B = Lo.SEG_PATTERN[i] == "B"
    r = Lo.PLATE_R
    # body, joint flanges with gussets and bolts
    p.skin([(Lo.CORE_R, y0), (Lo.CORE_R, top)], "graphite_dark")
    p.skin([(4.7, y0), (5.14, y0), (5.14, y0 + 0.26), (5.08, y0 + 0.32), (4.6, y0 + 0.32)], "gun", wear=0.5)
    p.skin([(4.6, top - 0.32), (5.08, top - 0.32), (5.14, top - 0.26), (5.14, top)], "gun", wear=0.5)
    fl = [a for a in range(6, 360, 15 if i < 2 else 18) if not near(a, Lo.RAIL_A, 13)]
    # nobody stands next to the upper segments: cheaper and sparser rivet heads up there
    rn, hex_n = (5, 6) if i < 2 else (4, 5)
    rows, seam = (4, 32) if i < 4 else (3, 24)
    p.rivets([(polar(4.98, a, y0 + 0.32), UP) for a in fl] + [(polar(4.98, a, top - 0.32), -UP) for a in fl], 0.085, 0.09, "steel", hex_n)
    for a in range(12, 361, 24):
        if busy(a):
            continue
        F = rframe(a, 0, 0)
        p.prism([(4.7, y0 + 0.27), (5.1, y0 + 0.27), (4.86, y0 + 0.85), (4.7, y0 + 0.85)], -0.05, 0.05, "gun", m=F, d=1, wear=0.5)
        p.prism([(4.7, top - 0.85), (4.86, top - 0.85), (5.1, top - 0.27), (4.7, top - 0.27)], -0.05, 0.05, "gun", m=F, d=1, wear=0.5)
    # three staggered plate courses: in-and-out plates, butt straps with double rivet rows, seam rivets
    edges = [y0 + 0.3, y0 + BAND_Y[0], y0 + BAND_Y[1], top - 0.3]
    for c in range(3):
        ya, yb = edges[c], edges[c + 1]
        shift = 22.5 * ((c + i) % 2) + 11.25
        for k in range(8):
            a = shift + 45 * k
            rr = r - 0.05 * (k % 2)
            col = rnd.choices(("blue", "blue_dark", "blue_pale", "gun", "primer"), (50, 20, 12, 10, 8))[0]
            h = 22.5 - 0.15
            p.add(K.geo_lathe([(Lo.CORE_R - 0.03, ya), (rr, ya), (rr, yb), (Lo.CORE_R - 0.03, yb)], max(2, int(6 * (1, 0.67, 0.34)[K.CUR_LOD])), False,
                              a - h, a + h), None, col, 0, 0, 0.2 + 0.25 * rnd.random(), outward=K.barrel_out)
            joint = a + 22.5
            if near(joint, Lo.RAIL_A, 9):
                continue
            shell(p, joint, 0.36, ya, yb, Lo.CORE_R, r + 0.045, col if rnd.random() < 0.6 else "gun", d=1, wear=0.45)
            items = []
            for e in (-1, 1):
                aa = joint + e * 1.35
                for j in range(rows):
                    items.append((polar(r + 0.045, aa, ya + 0.32 + (yb - ya - 0.64) * j / (rows - 1)), polar(1, aa)))
            p.rivets(items, 0.06, 0.05, n=rn)
        items = []
        for k in range(seam):
            a = 360.0 * k / seam + 5.6
            if near((a - shift - 22.5) % 45, 0, 3.4) or near((a - shift - 22.5) % 45, 45, 3.4) or near(a, Lo.RAIL_A, 10):
                continue
            pl = int(((a - shift + 22.5) % 360) // 45)
            rr = r - 0.05 * (pl % 2)
            for y in (ya + (0.36 if c else 0.72), yb - (0.36 if c < 2 else 0.72)):
                items.append((polar(rr, a, y), polar(1, a)))
        p.rivets(items, 0.06, 0.05, n=rn)
    # red bolt bands with clamp lugs
    for b, by in enumerate(BAND_Y):
        y = y0 + by
        q = Lo.BAND_R
        p.skin([(4.7, y - 0.25), (q - 0.05, y - 0.25), (q, y - 0.2), (q, y + 0.2), (q - 0.05, y + 0.25), (4.7, y + 0.25)], "red", wear=0.4)
        ring_rivets(p, y, q, 24, "steel", 7.5, 0.1, 0.08, hex_n, skip=lambda a: near(a, Lo.RAIL_A, 12) or near(a, Lo.LADDER_A, 3))
        for a in (14 + 40 * b, 122 + 24 * b, 176 + 28 * b, 246 - 8 * b, 296 + 4 * b):
            F = rframe(a, 0, y)
            for e in (-1, 1):
                p.box((5.1, 0, e * 0.15), (0.5, 0.62, 0.12), "red_dark", m=F, bev=0.02 if i < 2 else 0, d=0, wear=0.5)
            for dy in (-0.17, 0.17) if i < 2 else (0.0,):
                p.rod(F @ Vector((5.24, dy, -0.3)), F @ Vector((5.24, dy, 0.3)), 0.055, "steel", n=6, d=2)
    # T-ribs with a bolted cap strip
    for a in RIBS:
        F = rframe(a, 0, 0)
        p.box((4.94, y0 + 4.0, 0), (0.4, 7.36, 0.12), "gun", m=F, bev=0)
        p.box((5.15, y0 + 4.0, 0), (0.06, 7.36, 0.42), "blue_dark" if i % 2 else "gun", m=F, bev=0, wear=0.5)
        items = [(F @ Vector((5.18, y0 + 0.8 + 0.8 * j, e * 0.13)), polar(1, a)) for j in range(9) for e in (-1, 1)
                 if min(abs(0.8 + 0.8 * j - by) for by in BAND_Y) > 0.32]
        p.rivets(items, 0.055, 0.045, n=rn)
    # patches: riveted repair plates of any colour the yard had left
    done = []
    for k in range(6):
        for _ in range(30):
            a, w, h = rnd.uniform(0, 360), rnd.uniform(0.8, 1.7), rnd.uniform(0.7, 1.35)
            c = rnd.randrange(3)
            if busy(a) or any(near(a, x, 7 + w * 6) for x in RIBS) or any(near(a, x, 26) for x in done) or near(a, 0, 17):
                continue
            break
        else:
            continue
        done.append(a)
        mid = (edges[c] + edges[c + 1]) / 2 + rnd.uniform(-0.2, 0.2)
        ro = r + 0.09
        shell(p, a, w, mid - h / 2, mid + h / 2, Lo.CORE_R, ro, rnd.choice(("primer", "gun", "gun_light", "red_dark", "blue_pale")), d=1, wear=0.6)
        ha, items = deg(w, ro) / 2 - 0.9, []
        nx, ny = max(2, int(w / 0.3)), max(2, int(h / 0.32))
        for j in range(nx + 1):
            for f in (-1, 1):
                aa = a - ha + 2 * ha * j / nx
                items.append((polar(ro, aa, mid + f * (h / 2 - 0.09)), polar(1, aa)))
        for j in range(1, ny):
            for f in (-1, 1):
                items.append((polar(ro, a + f * ha, mid - h / 2 + h * j / ny), polar(1, a + f * ha)))
        p.rivets(items, 0.05, 0.045, "steel", rn)
    digit_plate(p, i + 1, y0 + 6.45)
    ladder(p, y0, top, 1.0 if i < 2 else 4 / 3)
    pipe_strand(p, y0, top)
    if B:
        gallery(p, y0 + 5.56)
        tanks(p, 176, y0 + 5.65, y0 + 7.55, 5.7)
    if i in (1, 4, 6):
        tanks(p, 174, y0 + 0.9, y0 + 4.9)
    if i in (0, 3, 4, 7):
        steam_valve(p, 207, y0 + 4.05)
        steam_valve(p, 14 if i else 350, y0 + 1.75)
    if i in (0, 3, 6):
        pipe_run(p, [polar(5.42, 226, y0 + 6.9)] + K.arc_points(5.42, 222, 205, y0 + 7.0, 4) + [polar(4.75, 203, y0 + 7.0)], 0.09, "primer", d=1)
    if i in (2, 3, 5, 7):
        handwheel(p, polar(5.32, 75, y0 + 1.7), polar(1, 75), 0.32)
        p.rod(polar(4.7, 75, y0 + 1.7), polar(5.2, 75, y0 + 1.7), 0.16, "graphite", n=8, d=1)
        pipe_run(p, [polar(5.0, 75, y0 + 1.6), polar(5.1, 75, y0 + 0.9), polar(4.98, 71, y0 + 0.75), polar(4.75, 69, y0 + 0.75)], 0.07, "steel_dark", d=1)


def build_tower(m):
    for i in range(Lo.N_SEG):
        y0 = Lo.BASE_TOP + i * Lo.SEG_H
        p = m.part("SE_Tower_Segment_%02d" % (i + 1), "TOWER", (0, y0, 0), {"ph_segment_index": i + 1,
                   "ph_role": "barrel segment, 8 m, stacked along +y; hidden from the top while the tower grows"})
        segment_geo(p, i, y0)


# ------------------------------------------------------------------ muzzle (SE_Tower_Crown, y 74..84)
def flare(y):
    """Outer radius of the bell body at height y above the crown foot."""
    pts = [(0.0, 4.66), (4.0, 4.66), (5.4, 4.80), (6.8, 5.10), (7.9, 5.42), (8.6, 5.66)]
    for (y0, r0), (y1, r1) in zip(pts, pts[1:]):
        if y <= y1:
            return r0 + (r1 - r0) * (y - y0) / (y1 - y0)
    return pts[-1][1]


def build_crown(m):
    c0 = Lo.CROWN_Y
    p = m.part("SE_Tower_Crown", "TOWER", (0, c0, 0), {"ph_role": "muzzle on the last built segment; hollow bore"})
    ys = (0.0, 4.0, 5.4, 6.8, 7.9, 8.6)
    # body, bore liner with rings and lands, dark lid
    p.lathe([(flare(y), c0 + y) for y in ys] + [(4.05, c0 + 8.6), (4.05, c0)], "graphite_dark", n=N, closed=True)
    p.lathe([(Lo.BORE_R, c0 + 1.4), (4.07, c0 + 1.4), (4.07, c0 + 8.9), (Lo.BORE_R, c0 + 8.9)], "soot", n=N, closed=True)
    p.lathe([(0, c0 + 1.2), (4.06, c0 + 1.2), (4.06, c0 + 1.5), (0, c0 + 1.5)], "soot", n=N)
    for y in (3.2, 5.2, 7.2):
        p.lathe([(3.9, c0 + y), (4.02, c0 + y - 0.06), (4.02, c0 + y + 0.3), (3.9, c0 + y + 0.24)], "graphite_dark", n=N, closed=True, d=1, wear=0.7)
    for k in range(16):
        a = 22.5 * k
        p.box(polar(3.97, a, c0 + 5.1), (0.3, 7.0, 0.1), "graphite_dark", rot=(0, a, 0), bev=0, d=1, wear=0.8)
    # joint flange, reinforced ring with bolt rows, red band under the bell
    p.lathe([(4.6, c0), (5.14, c0), (5.14, c0 + 0.26), (5.08, c0 + 0.32), (4.6, c0 + 0.32)], "gun", n=N, closed=True, wear=0.5)
    p.rivets([(polar(4.98, a, c0 + 0.32), UP) for a in range(6, 360, 12)], 0.085, 0.09, "steel", 6)
    p.lathe([(4.6, c0 + 0.7), (5.2, c0 + 0.7), (5.34, c0 + 0.84), (5.34, c0 + 2.36), (5.2, c0 + 2.5), (4.6, c0 + 2.5)], "gun", n=N, closed=True,
            wear=0.45)
    for y in (0.7, 2.24):
        p.lathe([(5.3, c0 + y), (5.42, c0 + y), (5.42, c0 + y + 0.26), (5.3, c0 + y + 0.26)], "red", n=N, closed=True, wear=0.6)
    for y in (1.2, 2.0):
        ring_rivets(p, c0 + y, 5.34, 30, "steel", 6 * (y > 1.5), 0.09, 0.075, 6, skip=lambda a: near(a, Lo.RAIL_A, 12))
    for k in range(12):
        a = 15 + 30 * k
        if near(a, Lo.RAIL_A, 14):
            continue
        p.box(polar(5.36, a, c0 + 1.6), (0.5, 1.0, 0.1), "primer" if k % 3 == 0 else "blue_dark", rot=(0, a, 0), bev=0.02, d=1, wear=0.5)
    p.skin([(4.6, c0 + 3.53), (5.17, c0 + 3.53), (5.22, c0 + 3.6), (5.22, c0 + 4.0), (5.17, c0 + 4.05), (4.6, c0 + 4.05)], "red", wear=0.4)
    ring_rivets(p, c0 + 3.8, 5.22, 24, "steel", 7.5, 0.095, 0.075, 6, skip=lambda a: near(a, Lo.RAIL_A, 12))
    # plates between the rings, bell staves with straps
    rnd = random.Random(77)
    for k in range(8):
        a = 45 * k + 22.5
        shell(p, a, 3.72, c0 + 2.5, c0 + 3.6, Lo.CORE_R - 0.03, Lo.PLATE_R - 0.05 * (k % 2), rnd.choice(("blue", "blue_dark", "blue")), wear=0.4)
    for k in range(16):
        a = 22.5 * k + 11.25
        off = 0.15 - 0.05 * (k % 2)
        outer = [(flare(y) + off, c0 + y) for y in (4.0, 5.4, 6.8, 7.9, 8.6)]
        inner = [(flare(y) - 0.02, c0 + y) for y in (8.6, 7.9, 6.8, 5.4, 4.0)]
        col = rnd.choices(("blue", "blue_dark", "blue_pale", "gun", "primer"), (50, 22, 10, 8, 10))[0]
        p.add(K.geo_lathe(outer + inner, (3, 2, 1)[K.CUR_LOD], True, a - 11.1, a + 11.1), None, col, 0, 0, 0.4)
        j = a + 11.25
        if near(j, Lo.RAIL_A, 9):
            continue
        outer = [(flare(y) + 0.2, c0 + y) for y in (4.0, 5.4, 6.8, 7.9, 8.5)]
        inner = [(flare(y), c0 + y) for y in (8.5, 7.9, 6.8, 5.4, 4.0)]
        p.add(K.geo_lathe(outer + inner, 1, True, j - 1.9, j + 1.9), None, "gun", 0, 1, 0.5)
        items = []
        for y in (4.4, 5.0, 5.7, 6.4, 7.0):
            slope = (flare(y + 0.1) - flare(y - 0.1)) / 0.2
            for e in (-1, 1):
                items.append((polar(flare(y) + 0.2, j + e * 1.1, c0 + y), polar(1, j + e * 1.1, -slope)))
        p.rivets(items, 0.06, 0.05, n=4)
        # fins that carry the muzzle ring
        F = rframe(j, 0, 0)
        p.prism([(5.0, c0 + 5.9), (5.18, c0 + 5.9), (5.98, c0 + 8.2), (5.98, c0 + 8.6), (5.3, c0 + 8.6)], -0.09, 0.09, "red_dark", m=F, wear=0.5)
    # hoop around the bell
    p.skin([(flare(6.6) + 0.1, c0 + 6.6), (flare(6.6) + 0.25, c0 + 6.6), (flare(6.95) + 0.25, c0 + 6.95), (flare(6.95) + 0.1, c0 + 6.95)], "red", wear=0.4)
    # muzzle ring: eight bolted red segments on a dark seat, steel lip towards the bore
    R = Lo.MUZZLE_R
    p.lathe([(4.02, c0 + 8.5), (R - 0.1, c0 + 8.5), (R - 0.1, c0 + 9.8), (4.6, c0 + 9.8), (4.02, c0 + 9.3)], "graphite_dark", n=N, closed=True)
    prof = [(4.62, c0 + 8.62), (R - 0.18, c0 + 8.45), (R, c0 + 8.62), (R, c0 + 9.7), (R - 0.14, c0 + 9.88), (4.72, c0 + 9.88), (4.62, c0 + 9.8)]
    for k in range(8):
        p.add(K.geo_lathe(prof, (6, 3, 2)[K.CUR_LOD], True, 45 * k + 0.35, 45 * k + 44.65), None, "red", 0, 0, 0.45)
        for e in (3.4, 41.6):
            p.box(polar(R - 0.02, 45 * k + e, c0 + 9.16), (0.3, 0.9, 0.08), "red_dark", rot=(0, 45 * k + e, 0), bev=0, d=1, wear=0.7)
    p.lathe([(4.0, c0 + 8.8), (4.66, c0 + 9.62), (4.66, c0 + 9.9), (4.5, c0 + 9.9), (3.98, c0 + 9.2)], "steel_dark", n=N, closed=True, wear=0.9)
    p.rivets([(polar(5.35, a, c0 + 9.88), UP) for a in range(5, 360, 10)], 0.13, 0.108, "steel", 6, d=1)
    p.rivets([(polar(R, a, c0 + 9.16), polar(1, a)) for a in range(10, 360, 10) if not near(a % 45, 0, 5) and not near(a % 45, 45, 5)], 0.1, 0.045,
             "steel", 6)
    ladder(p, c0, c0 + 4.2)
    pipe_strand(p, c0, c0 + 4.4)
    steam_valve(p, 200, c0 + 3.0)
    return p


# ------------------------------------------------------------------ braces (static: breech deck to segment 2)
def brace_legs(a):
    """[(foot, head)] of the two legs of one A-frame."""
    side = polar(1, a + 90)
    return [(polar(10.5, a, W + 0.75) + side * (1.55 * s), polar(5.75, a, HEAD_Y - 0.35) + side * (0.42 * s)) for s in (-1, 1)]


HEAD_Y = Lo.BASE_TOP + Lo.SEG_H + BAND_Y[1]


def build_braces(m):
    p = m.part("SE_Braces", "TOWER", (0, D, 0), {"ph_role": "two A-frame braces from the deck to segment 2 (always built)"})
    for a in Lo.BRACE_ANGLES:
        out, side = polar(1, a), polar(1, a + 90)
        legs = brace_legs(a)
        for s, (f, h) in zip((-1, 1), legs):
            ax = (h - f).normalized()
            L = (h - f).length

            def at(t):
                return f + ax * (L * t)
            # foot: bolted plate, clevis, pin
            c = Vector((f.x, 0, f.z))
            G = Matrix.Translation(c) @ Matrix.Rotation(math.radians(a), 4, 'Y')
            p.prism(chamfer_rect(1.7, 1.7, 0.3), W, W + 0.16, "graphite", m=G @ SWAP, bev=0.02, wear=0.6)
            p.rivets([(G @ Vector((sx * 0.64, W + 0.16, sz * 0.64)), UP) for sx in (-1, 1) for sz in (-1, 1)], 0.11, 0.1, "steel", 6)
            for e in (-1, 1):
                p.prism([(-0.5, 0.1), (0.5, 0.1), (0.3, 1.0), (-0.3, 1.0)], e * 0.5 - 0.09, e * 0.5 + 0.09, "red",
                        m=G @ trs((0, W, 0), (0, 90, 0)), bev=0.03, wear=0.6)
            p.cyl(tuple(f), 0.17, 1.3, "steel", n=10, rot=(0, a, 90))
            # leg: lower sleeve, screw collar with hand wheel, upper rod, bands
            p.rod(at(-0.012), at(0.52), 0.42, "blue", n=14, wear=0.35)
            p.rod(at(0.5), at(0.975), 0.29, "steel_dark", n=12, wear=0.5)
            for t0, t1, r, col in ((0.015, 0.05, 0.5, "red"), (0.17, 0.19, 0.47, "gun"), (0.34, 0.36, 0.47, "gun"), (0.49, 0.535, 0.54, "red"),
                                   (0.93, 0.985, 0.4, "red")):
                p.rod(at(t0), at(t1), r, col, n=14, wear=0.5, d=0 if col == "red" else 1)
            # screw thread and the wheel that sets the elevation
            for k in range(8):
                p.rod(at(0.56 + 0.022 * k), at(0.568 + 0.022 * k), 0.33, "steel", n=10, d=2)
            wn = (out - ax * out.dot(ax)).normalized()
            p.rod(at(0.512), at(0.512) + wn * 0.75, 0.09, "steel", n=8, d=1)
            handwheel(p, at(0.512) + wn * 0.82, wn, 0.42)
        # cross ties between the legs, a tie to the lower band
        for t, r in ((0.27, 0.13), (0.44, 0.12), (0.72, 0.1)):
            q0, q1 = legs[0][0].lerp(legs[0][1], t), legs[1][0].lerp(legs[1][1], t)
            p.rod(q0, q1, r, "gun", n=8, wear=0.4)
        q = [legs[k][0].lerp(legs[k][1], t) for k, t in ((0, 0.27), (1, 0.44), (1, 0.27), (0, 0.44))]
        p.rod(q[0], q[1], 0.07, "red_dark", n=6, d=1)
        p.rod(q[2], q[3], 0.07, "red_dark", n=6, d=1)
        yt = Lo.BASE_TOP + BAND_Y[0]
        t = (yt - legs[0][0].y) / (legs[0][1].y - legs[0][0].y)
        mid = legs[0][0].lerp(legs[0][1], t).lerp(legs[1][0].lerp(legs[1][1], t), 0.5)
        p.rod(legs[0][0].lerp(legs[0][1], t), legs[1][0].lerp(legs[1][1], t), 0.13, "gun", n=8)
        p.beam(polar(5.15, a, yt), mid, 0.3, 0.3, "red", wear=0.5)
        p.box(polar(5.24, a, yt), (1.0, 0.62, 0.22), "graphite", rot=(0, a, 0), bev=0.03)
        # head: saddle on the red band
        p.box(polar(5.3, a, HEAD_Y), (1.9, 0.86, 0.3), "graphite", rot=(0, a, 0), bev=0.04, wear=0.5)
        p.rivets([(polar(5.45, a, HEAD_Y + dy) + side * dx, out) for dx in (-0.82, 0.82) for dy in (-0.28, 0.28)], 0.1, 0.09, "steel", 6)
        for e in (-0.72, 0.0, 0.72):
            p.box(polar(5.62, a, HEAD_Y - 0.3) + side * e, (0.14, 0.8, 0.7), "red", rot=(0, a, 0), bev=0.03, wear=0.5)
        p.cyl(tuple(polar(5.75, a, HEAD_Y - 0.42)), 0.13, 1.75, "steel", n=10, rot=(0, a, 90))
    return p


# ------------------------------------------------------------------ buyer hatch
def build_buyer(m):
    a = Lo.BUYER_A
    c = polar(Lo.BUYER_R, a, Lo.BUYER_Y)
    p = m.part("SE_Buyer", "TOWER", tuple(c), {"ph_role": "buyer hatch: material thrown in is sold at once; pivot = hatch centre outside, +z outward"})
    F = rframe(a, 0, Lo.BUYER_Y)
    out = polar(1, a)
    M = F @ trs((0, 0, 0), (0, 0, -90))            # lathe axis -> outward
    # housing on the breech, seat ring, funnel lip and the dark throat with a grating
    p.prism(chamfer_rect(2.0, 2.0, 0.3), 5.5, 6.32, "blue_dark", m=F @ Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1))), bev=0.04, wear=0.5)
    p.lathe([(0.66, 6.2), (0.98, 6.2), (0.98, 6.44), (0.88, 6.52), (0.66, 6.52)], "red", m=M, n=24, closed=True, bev=0.015, wear=0.6)
    p.lathe([(0.6, 6.3), (0.72, 6.3), (0.86, Lo.BUYER_R - 0.04), (0.86, Lo.BUYER_R), (0.78, Lo.BUYER_R), (0.6, 6.42)], "steel_dark", m=M, n=24, closed=True, wear=0.8)
    p.lathe([(0, 6.3), (0.64, 6.3), (0.64, 6.36), (0, 6.36)], "soot", m=M, n=24)
    for k in range(-2, 3):
        h = math.sqrt(0.62 ** 2 - (0.22 * k) ** 2)
        p.box((6.42, 0, 0.22 * k), (0.05, 2 * h, 0.05), "gun_light", m=F, bev=0, d=1, wear=0.8)
    p.rivets([(M @ polar(0.92, 15 + 30 * k, 6.48), out) for k in range(12)], 0.055, 0.06, "steel", 6)
    p.lathe([(1.0, 6.3), (1.06, 6.3), (1.06, 6.36), (1.0, 6.36)], "warn", m=M, n=24, closed=True, d=0)
    # lid swung open to the side
    H = F @ Matrix.Translation((6.5, 0, -1.12)) @ Matrix.Rotation(math.radians(-68), 4, 'Y')
    L = H @ trs((0, 0, -0.92), (0, 0, -90))
    p.lathe([(0, -0.06), (0.84, -0.06), (0.84, 0.04), (0.7, 0.1), (0, 0.14)], "red_dark", m=L, n=20, wear=0.6)
    p.lathe([(0.3, 0.12), (0.38, 0.12), (0.38, 0.2), (0.3, 0.2)], "steel", m=L, n=14, closed=True, d=1)
    p.cyl(tuple(F @ Vector((6.46, 0, -1.12))), 0.08, 0.8, "steel", n=8, d=1)
    # ascending pipe
    pr = 0.27
    pts = [F @ Vector((6.0, 0.8, 0)), F @ Vector((6.42, 1.35, 0)), polar(6.45, a, 8.4), polar(6.45, a, 9.9), polar(6.1, a, 10.5), polar(5.72, a, 11.1),
           polar(5.72, a, 23.6), polar(5.5, a, 24.2), polar(4.7, a, 24.6)]
    p.sweep(pts, circle(pr, K.seg(12)), "gun_light", up=polar(1, a + 90), wear=0.35)
    for y in (7.4, 8.4, 9.6):
        p.lathe([(pr - 0.02, y), (pr + 0.09, y), (pr + 0.09, y + 0.14), (pr - 0.02, y + 0.14)], "red", pos=tuple(polar(6.45, a)), n=12, closed=True, d=1, wear=0.5)
    for y in (11.6, 14.0, 16.4, 19.2, 21.8):
        p.lathe([(pr - 0.02, y), (pr + 0.09, y), (pr + 0.09, y + 0.16), (pr - 0.02, y + 0.16)], "red", pos=tuple(polar(5.72, a)), n=12, closed=True, d=1, wear=0.5)
        p.beam(polar(4.75, a, y + 0.08), polar(5.5, a, y + 0.08), 0.3, 0.12, "graphite", bev=0, d=1)
    p.box(polar(4.86, a, 24.6), (0.95, 0.95, 0.2), "graphite", rot=(0, a, 0), bev=0.03)
    # pictogram: coin slot plate under the hatch
    p.box((6.35, -1.18, 0), (0.06, 0.24, 1.2), "hazard", m=F, bev=0.01, d=1, wear=0.7)
    return p


def build(m):
    build_base(m)
    build_status_display(m)
    build_chamber_lights(m)
    build_recoil(m)
    build_tower(m)
    build_crown(m)
    build_braces(m)
    build_buyer(m)
