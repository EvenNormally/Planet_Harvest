"""Planet Harvest · Orbital cannon: freight capsule, loading bay and fire console (Unity space)."""
import math

from mathutils import Matrix, Vector

import k_kit as K
from k_kit import polar, trs, chamfer_rect, circle
import k_layout as Lo

W = Lo.WALK
UP = Vector((0, 1, 0))
SWAP = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
ALONG_X = Matrix(((0, 0, 1, 0), (0, 1, 0, 0), (1, 0, 0, 0), (0, 0, 0, 1)))      # outline (z, y), extruded along x


def build_capsule(m):
    """Template capsule on SE_Bay_01: pivot at the foot, 3.0 m high, 1.7 m wide, neck with a collar for the claws."""
    c = Lo.bay_point(Lo.BAY_ANGLES[0])
    x = Vector((c.x, 0, c.z))
    y = c.y
    f0, f1 = y + Lo.CAP_FLOOR, y + Lo.CAP_FLOOR + Lo.CAP_FILL_H
    R = Lo.CAP_R
    p = m.part("SE_Capsule", "CAPS", tuple(c), {"ph_length": Lo.CAP_H, "ph_role": "freight capsule template: cloned, scaled and tinted by the game"})

    def lat(prof, col, **kw):
        p.lathe(prof, col, pos=tuple(x), **kw)
    lat([(0, y), (R - 0.1, y), (R, y + 0.08), (R, y + 0.4), (R - 0.06, f0), (0, f0)], "gun", n=28, bev=0.01, wear=0.5)
    lat([(R - 0.02, y + 0.14), (R + 0.014, y + 0.14), (R + 0.014, y + 0.34), (R - 0.02, y + 0.34)], "red", n=28, closed=True, d=1, wear=0.6)
    lat([(R - 0.14, f0 - 0.02), (R - 0.02, f0 - 0.02), (R - 0.02, f0 + 0.1), (R - 0.14, f0 + 0.1)], "red", n=28, closed=True, wear=0.6)
    lat([(R - 0.14, f1 - 0.1), (R - 0.02, f1 - 0.1), (R - 0.02, f1 + 0.02), (R - 0.14, f1 + 0.02)], "red", n=28, closed=True, wear=0.6)
    lat([(0, f1), (R - 0.06, f1), (R, f1 + 0.06), (R, f1 + 0.2), (R - 0.1, f1 + 0.3), (0.5, f1 + 0.42), (Lo.NECK_R, f1 + 0.46), (0, f1 + 0.46)], "gun", n=28,
        bev=0.01, wear=0.5)
    top = y + Lo.CAP_H
    lat([(0, f1 + 0.4), (Lo.NECK_R, f1 + 0.4), (Lo.NECK_R, top - 0.18), (0.46, top - 0.15), (0.46, top - 0.03), (0.42, top), (0, top)], "steel", n=20, wear=0.7)
    p.rivets([(x + polar(R + 0.014, a, y + 0.24), polar(1, a)) for a in range(0, 360, 24)] + [(x + polar(R, a, f1 + 0.13), polar(1, a)) for a in range(12, 360, 24)],
             0.04, 0.03, "steel", 6)
    p.rivets([(x + polar(0.62, a, f1 + 0.362), polar(0.12, a, 0.25)) for a in range(0, 360, 45)], 0.05, 0.05, "steel", 6)
    for k in range(4):
        a = 45 + 90 * k
        p.rod(x + polar(R - 0.05, a, f0), x + polar(R - 0.05, a, f1), 0.035, "steel_dark", n=8, wear=0.5)
        p.box(x + polar(R - 0.02, a, y + 0.24), (0.2, 0.46, 0.1), "graphite", rot=(0, a, 0), bev=0.015, d=1, wear=0.6)
        p.box(x + polar(R - 0.02, a, f1 + 0.12), (0.2, 0.26, 0.1), "graphite", rot=(0, a, 0), bev=0.015, d=1, wear=0.6)
    mid = (f0 + f1) / 2
    lat([(R - 0.1, mid - 0.05), (R - 0.03, mid - 0.05), (R - 0.03, mid + 0.05), (R - 0.1, mid + 0.05)], "gun_light", n=28, closed=True, wear=0.5)
    out = 270.0
    p.box(x + polar(R + 0.005, out, y + 0.24), (0.34, 0.16, 0.05), "cyan", rot=(0, out, 0), bev=0, d=1)
    g = m.part("SE_Capsule_Glass", "CAPS", tuple(x + UP * f0), {"ph_follows": "SE_Capsule", "ph_role": "glass cylinder (see-through slot SE_Field)"})
    g.lathe([(R - 0.12, f0 + 0.02), (R - 0.12, f1 - 0.02)], "glass", pos=tuple(x), n=28, caps=False)
    q = m.part("SE_Capsule_Fill", "CAPS", tuple(x + UP * (f0 + 0.004)), {"ph_follows": "SE_Capsule", "ph_tint": True, "ph_lit": True, "ph_length": Lo.CAP_FILL_H - 0.02,
               "ph_role": "filling: white loose material, tinted with the material colour; pivot on the inner floor, scale local y with the fill level"})
    q.lathe([(0, f0 + 0.004), (R - 0.155, f0 + 0.004), (R - 0.155, f1 - 0.016), (0, f1 - 0.016)], "bulk", pos=tuple(x), n=28)


def build_bay(m):
    """Four cradles on the reach circle of the arm: cast pad with size rings, four guide horns, feed pipe."""
    for k, yaw in enumerate(Lo.BAY_ANGLES):
        c = Lo.bay_point(yaw)
        a = Lo.RAIL_A + yaw
        x = Vector((c.x, 0, c.z))
        p = m.part("SE_Bay_%02d" % (k + 1), "CAPS", tuple(c), {"ph_slot_angle": yaw, "ph_role": "cradle %d: pivot = capsule foot; ph_slot_angle = yaw of the arm" % (k + 1)})
        p.lathe([(0, W - 0.04), (1.58, W - 0.04), (1.58, W + 0.14), (1.46, W + 0.3), (0, W + 0.3)], "graphite", pos=tuple(x), n=24, wear=0.6)
        p.lathe([(0, W + 0.3), (1.42, W + 0.3), (1.4, Lo.BAY_Y), (0, Lo.BAY_Y)], "deck_dark", pos=tuple(x), n=24, wear=0.5)
        for r in (0.86, 1.18, 1.38):
            p.lathe([(r, Lo.BAY_Y - 0.01), (r + 0.05, Lo.BAY_Y - 0.01), (r + 0.05, Lo.BAY_Y + 0.006), (r, Lo.BAY_Y + 0.006)], "hazard" if r < 1.3 else "red",
                    pos=tuple(x), n=24, closed=True, d=1, wear=0.7)
        p.rivets([(x + polar(1.52, t, W + 0.22), polar(0.8, t, 0.6)) for t in range(0, 360, 20)], 0.06, 0.05, "steel", 6)
        # guide horns: inner face at 1.59 m, a capsule at scale 1.75 needs 1.57 m
        for j in range(4):
            t = a + 45 + 90 * j
            G = Matrix.Translation(x) @ K.rframe(t, 0, 0)
            p.prism([(1.4, W), (1.86, W), (1.86, W + 0.2), (1.74, W + 1.0), (1.67, W + 1.06), (1.61, W + 0.95), (1.61, W + 0.3), (1.4, W + 0.3)], -0.15, 0.15, "red",
                    m=G, bev=0, wear=0.6)
            p.box((1.607, W + 0.72, 0), (0.03, 0.4, 0.2), "rubber", m=G, bev=0, d=1)
            p.bolt(G @ Vector((1.786, W + 0.62, 0)), polar(0.8, t, 0.14), "steel", 0.06, 0.05)
        # feeder from the outer deck, status lamp towards the walkway
        G = Matrix.Translation(x) @ K.rframe(a, 0, 0)
        p.box((1.62, W + 0.12, 0), (0.5, 0.26, 0.7), "gun", m=G, bev=0.03, wear=0.6)
        p.box((1.88, W + 0.14, 0), (0.03, 0.1, 0.4), "cyan", m=G, bev=0, d=0)


# ------------------------------------------------------------------ fire console
LEVER = (0.42, 1.06, -0.06)        # joint in the console frame (x tangential, y up, z towards the player)


def console_matrix():
    return Matrix.Translation(polar(Lo.CONSOLE_R, Lo.CONSOLE_A, W)) @ Matrix.Rotation(math.radians(Lo.CONSOLE_A), 4, 'Y')


def build_console(m):
    C = console_matrix()
    O = C.translation
    p = m.part("SE_FireConsole", "CAPS", tuple(O), {"ph_slot_angle": Lo.CONSOLE_A, "ph_role": "fire console; the player stands outside and looks over it at the barrel"})
    # tread plate with hazard edge, pedestal, sloped desk between red side frames
    p.box((0, 0.02, 0.1), (2.7, 0.06, 2.1), "gun", m=C, bev=0.015, wear=0.8)
    for k in range(9):
        p.box((-1.2 + 0.3 * k, 0.054, 1.02), (0.3, 0.012, 0.2), "hazard" if k % 2 == 0 else "graphite_dark", m=C, bev=0, d=1, wear=0.8)
    p.prism([(-0.42, 0.04), (0.3, 0.04), (0.3, 0.62), (0.46, 0.78), (0.46, 0.9), (-0.42, 1.18)], -0.86, 0.86, "blue_dark", m=C @ ALONG_X, bev=0.03, wear=0.5)
    for e in (-1, 1):
        p.prism([(-0.5, 0.04), (0.38, 0.04), (0.38, 0.6), (0.54, 0.76), (0.54, 0.98), (-0.5, 1.28)], e * 0.93 - 0.07, e * 0.93 + 0.07, "red", m=C @ ALONG_X, bev=0.025, wear=0.6)
        nrm = C.to_3x3() @ Vector((e, 0, 0))
        p.rivets([(C @ Vector((e * 1.0, yy, zz)), nrm) for yy, zz in ((0.2, -0.36), (0.2, 0.22), (0.6, -0.36), (1.08, -0.36), (0.86, 0.38))], 0.045, 0.04, "steel", 6)
        p.box((e * 0.93, 0.06, -0.05), (0.34, 0.08, 1.2), "graphite", m=C, bev=0.015, wear=0.6)
    # desk face frame: slope from (z .46, y .90) to (z -.42, y 1.18)
    a, b = Vector((0, 0.9, 0.46)), Vector((0, 1.18, -0.42))
    up = (b - a).normalized()
    n = Vector((1, 0, 0)).cross(up)
    n = n if n.y > 0 else -n
    S = C @ K.basis((a + b) / 2, (1, 0, 0), up, n)
    R3 = S.to_3x3()
    p.prism(chamfer_rect(0.82, 0.66, 0.06), 0.0, 0.03, "graphite_dark", m=S @ Matrix.Translation((-0.38, 0.02, 0)), bev=0.01)
    p.prism(chamfer_rect(0.62, 0.26, 0.03), 0.03, 0.04, "cyan", m=S @ Matrix.Translation((-0.38, 0.16, 0)))
    for k in range(4):
        q = S @ Vector((-0.65 + 0.18 * k, -0.14, 0.03))
        p.rod(q, q + R3 @ Vector((0, 0, 0.05)), 0.055, ("red", "hazard", "gun_light", "gun_light")[k], n=10, d=1, wear=0.5)
    # lever block with quadrant plates, cage hoops around the swing of the lever
    lx, ly, lz = LEVER
    p.box((lx, 1.0, lz), (0.46, 0.26, 0.5), "gun", m=C, bev=0.02, wear=0.6)
    for e in (-1, 1):
        quad = [(0.2 * math.cos(math.radians(t)) + lz, 0.2 * math.sin(math.radians(t)) + ly) for t in range(0, 181, 30)]
        p.prism(quad, lx + e * 0.14 - 0.025, lx + e * 0.14 + 0.025, "red_dark", m=C @ ALONG_X, wear=0.6)
        hoop = [C @ Vector((lx + e * 0.36, ly + 1.04 * math.sin(math.radians(t)), lz + 0.0 + 0.56 * math.cos(math.radians(t)))) for t in range(0, 181, 15)]
        p.sweep([C @ Vector((lx + e * 0.36, 0.86, lz + 0.56))] + hoop + [C @ Vector((lx + e * 0.36, 0.95, lz - 0.5))], circle(0.035, 6), "red", up=C.to_3x3() @ Vector((1, 0, 0)), wear=0.6)
    for t in (90, 130, 165):
        q = [C @ Vector((lx + e * 0.36, ly + 1.04 * math.sin(math.radians(t)), lz + 0.56 * math.cos(math.radians(t)))) for e in (-1, 1)]
        p.rod(q[0], q[1], 0.026, "red", n=6, d=1)
    p.cyl(tuple(C @ Vector((lx, ly, lz))), 0.06, 0.42, "steel", n=10, rot=(0, Lo.CONSOLE_A, 90))
    # lamp mast, kick plate, conduit to the breech
    p.rod(C @ Vector((-0.72, 1.1, -0.36)), C @ Vector((-0.72, 1.82, -0.36)), 0.05, "gun", n=8)
    p.cyl(tuple(C @ Vector((-0.72, 1.85, -0.36))), 0.17, 0.08, "graphite", n=14, bev=0.01)
    p.box((0, 0.36, 0.31), (1.5, 0.4, 0.03), "gun", m=C, bev=0.01, d=1, wear=0.7)
    p.box((0, 0.004, -1.95), (0.36, 0.03, 2.5), "gun", m=C, bev=0, wear=0.8)
    for k in range(5):
        p.box((0, 0.02, -1.0 - 0.45 * k), (0.42, 0.014, 0.06), "steel_dark", m=C, bev=0, d=2)

    q = C @ Vector(LEVER)
    lv = m.part("SE_FireLever", "CAPS", tuple(q), {"ph_follows": "SE_FireConsole",
                "ph_role": "fire lever, rests 18 deg towards the barrel; pull = turn around the console's tangential axis towards the player"})
    tilt = math.radians(18)
    d = C.to_3x3() @ Vector((0, math.cos(tilt), -math.sin(tilt)))
    side = C.to_3x3() @ Vector((1, 0, 0))
    lv.rod(q - side * 0.1, q + side * 0.1, 0.12, "graphite", n=12, wear=0.5)
    lv.rod(q, q + d * 0.72, 0.042, "steel", n=10, wear=0.7)
    lv.rod(q + d * 0.08, q + d * 0.2, 0.065, "red", n=10, d=1)
    lv.rod(q + d * 0.72 - side * 0.17, q + d * 0.72 + side * 0.17, 0.062, "red", n=12, bev=0.01, wear=0.6)
    for e in (-1, 1):
        lv.rod(q + d * 0.72 + side * e * 0.17, q + d * 0.72 + side * e * 0.2, 0.075, "graphite", n=12, d=1)
    c = C @ Vector((-0.72, 1.89, -0.36))
    lp = m.part("SE_FireConsole_Light", "CAPS", tuple(c), {"ph_follows": "SE_FireConsole", "ph_role": "ready lamp (emission set in Unity)"})
    lp.lathe([(0, 0), (0.13, 0), (0.13, 0.12), (0.08, 0.2), (0, 0.22)], "warn", pos=tuple(c), n=14)
    for k in range(4):
        t = 45 + 90 * k
        lp.rod(c + polar(0.155, t, 0), c + polar(0.13, t, 0.22), 0.014, "graphite", n=5, d=1)
    lp.lathe([(0, 0.225), (0.15, 0.225), (0.12, 0.25), (0, 0.25)], "graphite", pos=tuple(c), n=12, d=1)
