"""Orbital station, quarters: two arcade machines, status wall, galley, small garden, sleeping cabins, table."""
import math

from mathutils import Vector

import station_layout as L
from sta_innen import bundle, hatch, rack, room_shell, screen
from station_kit import X, Y, Z, bone_frame, dice, end_pen, room_pen, wall_pen


# Side view of an arcade cabinet, (z, y) from the anchor on the floor, counter-clockwise; z looks into the room.
CHEEK = [(-0.30, 0.055), (0.19, 0.055), (0.19, 0.74), (0.30, 0.86), (0.30, 0.925), (0.105, 1.022), (0.015, 1.405), (0.20, 1.495),
         (0.20, 1.715), (0.175, 1.742), (-0.30, 1.742)]
CORE = [(-0.285, 0.075), (0.165, 0.075), (0.165, 0.75), (0.275, 0.87), (0.275, 0.905), (0.082, 1.0), (-0.012, 1.40), (0.175, 1.491),
        (0.175, 1.722), (-0.285, 1.722)]
CHEEK_IN, CHEEK_OUT = 0.455, 0.497      # |x| of the side plates


def outset(poly, d):
    """Counter-clockwise outline moved outwards by d, mitred corners."""
    out = []
    for i, q in enumerate(poly):
        a, b, c = Vector(poly[i - 1]), Vector(q), Vector(poly[(i + 1) % len(poly)])
        e, g = (b - a).normalized(), (c - b).normalized()
        n, m = Vector((e.y, -e.x)), Vector((g.y, -g.x))
        out.append(tuple(b + (n + m) * d / (1 + n.dot(m))))
    return out


def slope(f, a, b):
    """Frame in the middle of a face of the cabinet that runs from a to b, both (z, y): x across, y from a to b, z out of the face."""
    a, b = Vector((0, a[1], a[0])), Vector((0, b[1], b[0]))
    up = (b - a).normalized()
    return f.sub(bone_frame((a + b) / 2, X, up, Vector(X).cross(up)))


def scrapball_screen(g):
    """Throwing game: scrap flies in an arc from the heap into a hoop. The local x runs to the left of who looks at it."""
    z = 0.013
    for x, y, turn, c in ((0.33, -0.125, 12, "glow_orange"), (0.285, -0.13, -20, "glow_screen"), (0.312, -0.088, 40, "glow_panel")):
        g.box((x, y, z), (0.036, 0.036, 0.007), c, (0, 0, turn), bevel=0)
    for i in range(6):
        t = (i + 0.6) / 6
        g.tube((0.27 - 0.47 * t, -0.07 + 0.72 * t * (1 - t) + 0.09 * t, 0.008), (0.27 - 0.47 * t, -0.07 + 0.72 * t * (1 - t) + 0.09 * t, 0.016),
               0.0085 + 0.0012 * i, "glow_orange", 6, chamfer=0)
    g.box((-0.335, 0.045, z), (0.014, 0.17, 0.007), "glow_panel", bevel=0)                    # backboard, hoop, net
    g.box((-0.262, 0.0, z), (0.118, 0.015, 0.007), "glow_orange", bevel=0)
    for k in (-1, 0, 1):
        g.box((-0.262 + 0.036 * k, -0.044, z), (0.007, 0.062, 0.007), "glow_mint", (0, 0, -14 * k), bevel=0)
    g.box((0, -0.156, z), (0.74, 0.008, 0.007), "glow_mint", bevel=0)


def sorter_screen(g):
    """Sorting game: crates on three lanes run to the gate of their colour."""
    z = 0.013
    colors = ("glow_orange", "glow_mint", "glow_panel")
    for i, c in enumerate(colors):
        y = 0.098 - 0.105 * i
        g.box((0.03, y - 0.034, z), (0.63, 0.007, 0.007), "glow_screen", bevel=0)
        g.box((-0.345, y, z), (0.022, 0.080, 0.007), c, bevel=0)                             # gate
        for x, k in (((0.29, 0), (0.09, 1), (-0.16, 0)), ((0.20, 2), (-0.05, 0), (-0.22, 0)), ((0.31, 1), (0.13, 0), (-0.10, 0)))[i]:
            g.box((x, y - 0.001, z), (0.052, 0.050, 0.007), colors[(i + k) % 3], bevel=0)
    for k in range(3):
        g.box((0.33 - 0.045 * k, 0.157, z), (0.032, 0.010, 0.007), "glow_mint", bevel=0)


def cabinet(p, w, game):
    """Stand-up arcade machine on its anchor: about 1.0 x 1.75 x 0.6 m, never outside 1.1 x 1.9 x 0.7 m (checked by the contract).
    game 0 = Schrottball (orange), 1 = Frachtsortierer (mint). The game itself adds sign and interaction."""
    f = wall_pen(p, L.QUARTERS, -1, w, off=L.QUARTERS.half + L.ARCADE_U)
    paint, glow = (("st_orange", "glow_orange"), ("st_mint", "glow_mint"))[game]
    f.plate_side(CORE, -CHEEK_IN - 0.006, CHEEK_IN + 0.006, "st_shell", 0.0, lv=1)
    for s in (-1, 1):
        f.plate_side(CHEEK, *sorted((s * CHEEK_IN, s * CHEEK_OUT)), "st_white", 0.006, lv=1)
    glass = slope(f, CORE[5], CORE[6])
    glass.box((0, 0, 0.002), (0.80, 0.35, 0.014), "st_screen", bevel=0, lv=1)
    f.span((-0.36, 0.36), (-0.02, 0.09), (-0.22, 0.07), "st_dark", 0.0, lv=1)                 # plinth
    front, nose = slope(f, CORE[7], CORE[8]), slope(f, CORE[3], CORE[4])
    front.box((0, 0, 0.002), (0.84, 0.176, 0.018), "st_screen", bevel=0, lv=1)
    for y in (-0.098, 0.098):
        front.box((0, y, 0.004), (0.86, 0.012, 0.020), glow, bevel=0, lv=1)
    nose.box((0, 0, 0.002), (0.88, 0.016, 0.014), glow, bevel=0, lv=1)
    if f.lod:
        return
    for x in (-0.42, 0.42):
        for z in (-0.24, 0.12):
            f.span((x - 0.026, x + 0.026), (-0.01, 0.085), (z - 0.026, z + 0.026), "st_black", 0.0)
    # coloured edge all round the side plates, stripes on their outside
    for s in (-1, 1):
        f.plate_side(outset(CHEEK, 0.006), *sorted((s * (CHEEK_IN + 0.013), s * (CHEEK_OUT - 0.013))), paint, 0.0)
        for k, c in enumerate((paint, "st_shade")):
            z = -0.255 + 0.115 * k
            f.plate_side([(z, 0.30), (z + 0.085, 0.30), (z + 0.255, 1.02), (z + 0.17, 1.02)], *sorted((s * (CHEEK_OUT - 0.01), s * (CHEEK_OUT + 0.004))), c, 0.0)
        for k in range(2):
            f.box((s * CHEEK_OUT, 1.54 + 0.05 * k, -0.17), (0.008, 0.018, 0.16), "st_dark", bevel=0)
    # front: panel, coin door, vent
    leg = slope(f, CORE[1], CORE[2])
    leg.span((-0.435, 0.435), (-0.12, 0.315), (-0.01, 0.014), "st_white", 0.008)
    leg.span((-0.15, 0.15), (-0.085, 0.275), (0.0, 0.030), "st_shade", 0.008)
    for x in (-0.065, 0.065):
        leg.box((x, 0.185, 0.030), (0.075, 0.095, 0.014), "st_dark", bevel=0)
        leg.box((x, 0.190, 0.036), (0.012, 0.055, 0.010), glow, bevel=0)
    leg.box((0, 0.012, 0.030), (0.17, 0.10, 0.012), "st_black", bevel=0)
    leg.box((0, 0.050, 0.041), (0.19, 0.016, 0.022), "st_metal", bevel=0)
    leg.box((0, 0.105, 0.030), (0.026, 0.026, 0.018), "st_metal", bevel=0)
    for x in (-0.29, 0.29):
        leg.box((x, 0.10, 0.013), (0.16, 0.024, 0.010), paint, bevel=0)
    leg.louvre((-0.34, 0.34), (-0.31, -0.15), (-0.004, 0.026), 4, "st_seam", "st_shade", "st_black")
    # control deck
    deck = slope(f, CORE[4], CORE[5])
    deck.box((0, 0, 0.002), (0.86, 0.180, 0.014), "st_dark", bevel=0)
    deck.tube((0.25, 0, 0.0), (0.25, 0, 0.019), 0.046, "st_black", 12, chamfer=0)
    deck.tube((0.25, 0, 0.014), (0.25, 0, 0.082), 0.009, "st_metal", 6, chamfer=0)
    deck.lathe((0.25, 0, 0.074), Z, [(0, 0), (0.020, 0.005), (0.028, 0.022), (0.020, 0.040), (0, 0.046)], paint, 10)
    if game == 0:                                                                            # one big button to throw
        deck.tube((-0.21, 0, 0.0), (-0.21, 0, 0.017), 0.062, "st_shade", 12, chamfer=0)
        deck.tube((-0.21, 0, 0.012), (-0.21, 0, 0.030), 0.046, glow, 14, chamfer=0)
        keys = ((-0.04, 0.032, "st_white"), (-0.04, -0.034, "st_white"), (-0.36, 0.0, "glow_mint"))
    else:                                                                                    # one key per lane, two more
        keys = ((-0.06, 0.028, "glow_orange"), (-0.16, 0.034, "glow_mint"), (-0.26, 0.028, "glow_panel"), (-0.11, -0.038, "st_shade"), (-0.21, -0.038, "st_shade"))
    for x, y, c in keys:
        deck.tube((x, y, 0.0), (x, y, 0.022), 0.023, c, 10, chamfer=0)
    # screen in its frame
    glass.pierced([(-0.445, -0.198), (0.445, -0.198), (0.445, 0.198), (-0.445, 0.198)], (0, 0), [(-0.385, -0.165), (0.385, -0.165), (0.385, 0.165), (-0.385, 0.165)],
                  -0.010, 0.024, "st_dark")
    (scrapball_screen, sorter_screen)[game](glass)
    # light and loudspeakers under the marquee, picture on it
    lid = slope(f, CORE[6], CORE[7])
    lid.box((0, 0, 0.002), (0.46, 0.045, 0.014), "glow_panel", bevel=0)
    for x in (-0.34, 0.34):
        for k in (-1, 1):
            lid.box((x, 0.022 * k, 0.001), (0.13, 0.018, 0.010), "st_black", bevel=0)
    z = 0.013
    if game == 0:
        front.ring((0, 0, z), Z, 0.038, 0.052, -0.004, 0.004, glow, 14, 0.0)
        front.tube((0, 0, 0.008), (0, 0, z + 0.004), 0.018, "glow_panel", 8, chamfer=0)
    else:
        for x, y, c in ((-0.036, -0.032, "glow_mint"), (0.036, -0.032, "glow_orange"), (0, 0.036, "glow_panel")):
            front.box((x, y, z), (0.056, 0.056, 0.008), c, bevel=0)
    for s in (-1, 1):                                                                        # arrow heads to both sides
        for k in range(2):
            x = s * (0.17 + 0.10 * k)
            front.plate([(x, -0.045), (x + 0.024, -0.045), (x + 0.024 + s * 0.035, 0), (x + 0.024, 0.045), (x, 0.045), (x + s * 0.035, 0)],
                        z - 0.004, z + 0.004, paint if k else glow, 0.0)


def arcades(p):
    """The two arcade machines, static: the game adds only sign and interaction. Behind each a lit wall panel, round it an outline on the floor."""
    for i, w in enumerate(L.ARCADES):
        cabinet(p, w, i)
    room = L.QUARTERS
    q = room_pen(p, room)
    if q.lod:
        return
    for i, w in enumerate(L.ARCADES):
        glow = ("glow_orange", "glow_mint")[i]
        f = wall_pen(p, room, -1, w)
        f.panel((-0.78, 0.78), (0.02, 2.36), (-0.01, 0.006), "st_shade", bevel=0)
        for e in (-1, 1):
            f.box((e * 0.70, 1.2, 0.007), (0.03, 2.1, 0.012), glow, bevel=0)
        f.box((0, 2.27, 0.007), (1.36, 0.03, 0.012), glow, bevel=0)
        f.box((0.45, 0.22, 0.008), (0.14, 0.10, 0.014), "st_dark", bevel=0)
        for a, b, c, d in ((-0.62, -0.58, -0.62, 0.62), (0.58, 0.62, -0.62, 0.62)):       # outline on the floor
            q.span((L.ARCADE_U - 0.40, L.ARCADE_U + 0.54), (-0.02, 0.005), (w + a, w + b), "st_white", 0.0)
        q.span((L.ARCADE_U + 0.50, L.ARCADE_U + 0.54), (-0.02, 0.005), (w - 0.575, w + 0.575), "st_white", 0.0)


def status_wall(p):
    f = wall_pen(p, L.QUARTERS, 1, L.STATUS_W)
    wide, y = 2.9, L.STATUS_Y
    f.span((-wide / 2, wide / 2), (0.10, 0.62), (-0.02, 0.22), "st_white", 0.015, lv=1)
    f.span((-wide / 2 + 0.05, wide / 2 - 0.05), (-0.03, 0.10), (-0.02, 0.16), "st_dark", 0.0, lv=0)
    f.span((-wide / 2, wide / 2), (0.615, 2.35), (-0.02, 0.06), "st_shell", 0.012, lv=1)
    f.box((0, y, 0.065), (2.62, 1.30, 0.06), "st_shade", bevel=0.02, lv=1)
    f.box((0, y, 0.090), (2.50, 1.18, 0.025), "st_screen", bevel=0, lv=1)
    if f.lod:
        return
    for s in (-1, 1):
        f.box((s * 1.275, y, 0.098), (0.020, 1.14, 0.012), "glow_mint", bevel=0)
        for k in (-1, 1):
            f.box((s * 1.20, y + k * 0.61, 0.092), (0.14, 0.05, 0.03), "st_orange", bevel=0)
    n = 4
    for i in range(n):
        x = -wide / 2 + wide / n * (i + 0.5)
        f.span((x - wide / n / 2 + 0.012, x + wide / n / 2 - 0.012), (0.13, 0.59), (0.20, 0.238), "st_white" if i % 2 else "st_shell", 0.008)
        f.handle((x - 0.12, 0.36, 0.238), (x + 0.12, 0.36, 0.238), (0, 0, 0.045), 0.012, "st_metal")
    bundle(f, [(-wide / 2 + 0.06, 0.78, 0.085), (wide / 2 - 0.06, 0.78, 0.085)], "status")


def galley(p, w):
    """Kitchen niche: counter, water tap, food lockers, warmer."""
    f = wall_pen(p, L.QUARTERS, 1, w)
    rnd = dice("galley")
    f.span((-0.93, 0.93), (0.10, 0.90), (-0.02, 0.44), "st_white", 0.015, lv=1)
    f.span((-0.90, 0.90), (-0.03, 0.10), (-0.02, 0.38), "st_dark", 0.0, lv=0)
    f.span((-0.945, 0.945), (0.895, 0.945), (-0.02, 0.48), "st_shade", 0.012, lv=1)
    f.span((-0.93, 0.93), (0.94, 1.50), (-0.02, 0.04), "st_shell", 0.0, lv=1)
    f.span((-0.93, 0.93), (1.50, 2.34), (-0.02, 0.30), "st_white", 0.015, lv=1)
    if f.lod:
        return
    f.box((0, 1.49, 0.20), (1.6, 0.03, 0.06), "glow_panel", bevel=0)
    for i in range(3):
        x = -0.62 + 0.62 * i
        f.span((x - 0.295, x + 0.295), (0.14, 0.86), (0.42, 0.458), "st_shell" if i == 1 else "st_white", 0.01)
        f.handle((x - 0.12, 0.78, 0.458), (x + 0.12, 0.78, 0.458), (0, 0, 0.045), 0.012, "st_metal")
        f.span((x - 0.295, x + 0.295), (1.55, 2.30), (0.28, 0.318), "st_white", 0.01)
        f.box((x, 1.66, 0.32), (0.22, 0.03, 0.03), "st_orange" if i == 1 else "st_mint", bevel=0)
    f.box((-0.55, 1.17, 0.14), (0.52, 0.40, 0.26), "st_shade", bevel=0.02)                 # warmer
    f.box((-0.60, 1.17, 0.272), (0.34, 0.30, 0.02), "st_black", bevel=0)
    f.box((-0.36, 1.25, 0.273), (0.06, 0.05, 0.014), "glow_orange", bevel=0)
    f.box((-0.36, 1.13, 0.273), (0.06, 0.12, 0.018), "st_dark", bevel=0)
    f.rail([(0.25, 0.93, 0.16), (0.25, 1.28, 0.16), (0.25, 1.28, 0.33), (0.25, 1.20, 0.33)], 0.02, "st_metal", 0.06, 8)
    f.box((0.25, 0.952, 0.30), (0.40, 0.02, 0.24), "st_dark", bevel=0)
    for k in range(3):                                                                       # cups
        x = 0.58 + k * 0.12
        f.lathe((x, 0.94, 0.14 + 0.04 * (k % 2)), Y, [(0.034, 0), (0.042, 0.11), (0.036, 0.11), (0.030, 0.02), (0, 0.02)], rnd.choice(("st_orange", "st_mint", "st_white")), 12)


def cabins(p):
    """Two sleeping cabins: upright bunk boxes with a round-cornered opening, sleeping bag, lamp, pictures."""
    room = L.QUARTERS
    for i, w in enumerate((10.75, 12.45)):
        f = wall_pen(p, room, -1, w)
        half, deep = 0.83, 0.62
        f.span((-half, half), (-0.03, 0.12), (-0.02, deep), "st_shade", 0.012, lv=1)
        f.span((-half, half), (2.20, 2.352), (-0.02, deep), "st_white", 0.015, lv=1)
        for s in (-1, 1):
            f.span((s * (half - 0.09), s * half), (0.11, 2.21), (-0.02, deep - 0.004), "st_white", 0.015, lv=1)
        f.span((-half + 0.08, half - 0.08), (0.11, 2.21), (-0.02, 0.03), "st_cloth", 0.0, lv=1)
        if f.lod:
            continue
        for s in (-1, 1):                                                                    # cut corners of the opening
            for y, d in ((0.12, 1), (2.20, -1)):
                f.plate([(s * (half - 0.095), y - d * 0.006), (s * (half - 0.32), y - d * 0.006), (s * (half - 0.095), y + d * 0.22)], deep - 0.09, deep - 0.012, "st_white", 0.0)
        f.box((-0.08, 1.05, 0.13), (0.62, 1.62, 0.22), "st_orange" if i else "st_mint", bevel=0.07, seg=2)       # sleeping bag, upright
        f.box((-0.08, 1.70, 0.255), (0.40, 0.24, 0.10), "st_white", bevel=0.03, seg=2)
        for y in (0.62, 1.12):
            f.box((-0.08, y, 0.245), (0.66, 0.05, 0.020), "st_dark", bevel=0)
        f.box((0.52, 1.45, 0.05), (0.26, 0.34, 0.05), "st_shade", bevel=0)                    # small display and pictures
        f.box((0.52, 1.47, 0.077), (0.20, 0.22, 0.012), "glow_screen", bevel=0)
        for k, c in enumerate(("st_foil", "st_solar", "st_white")):
            f.box((0.52 + 0.04 * (k - 1), 1.05 - 0.17 * k, 0.034), (0.16, 0.12, 0.012), c, (0, 0, 7 * (k - 1)), bevel=0)
        f.box((0, 2.195, 0.35), (0.9, 0.02, 0.07), "glow_panel", bevel=0)
        for k in range(7):                                                                    # curtain pushed aside
            f.tube((-0.70 + 0.028 * k, 0.13, deep - 0.075 + 0.022 * (k % 2)), (-0.70 + 0.028 * k, 2.19, deep - 0.075 + 0.022 * (k % 2)), 0.021, "st_shade", 6, chamfer=0)
        f.text(f"{i + 1:02d}", 0.09, "st_dark", 0.004, 0.004, (0.0, 2.275, deep))


def table(p):
    q = room_pen(p, L.QUARTERS)
    w = L.TABLE2_W
    for a in (0, 90):
        q.box((0, 0.012, w), (0.72, 0.055, 0.10), "st_dark", (0, a + 45, 0), bevel=0, lv=0)
    q.tube((0, 0.02, w), (0, 0.72, w), 0.065, "st_metal", 14, lv=1)
    q.plate_top([(-0.36, w - 0.62), (0.36, w - 0.62), (0.46, w - 0.52), (0.46, w + 0.52), (0.36, w + 0.62), (-0.36, w + 0.62), (-0.46, w + 0.52), (-0.46, w - 0.52)], 0.71, 0.76, "st_white", 0.014, lv=1)
    if q.lod:
        return
    q.plate_top([(-0.38, w - 0.50), (0.38, w - 0.50), (0.38, w + 0.50), (-0.38, w + 0.50)], 0.75, 0.766, "st_shell", 0.0)
    for k, e in enumerate((-1, 1)):
        c = Vector((0, 0, w + e * 0.92))
        q.tube(c + Vector((0, -0.02, 0)), c + Vector((0, 0.025, 0)), 0.17, "st_dark", 18, chamfer=0)
        q.tube(c + Vector((0, 0.02, 0)), c + Vector((0, 0.42, 0)), 0.035, "st_metal", 10, chamfer=0)
        q.lathe(c + Vector((0, 0.41, 0)), Y, [(0, 0), (0.15, 0), (0.185, 0.03), (0.185, 0.065), (0.15, 0.09), (0, 0.09)], ("st_orange", "st_mint")[k], 22)
    q.box((-0.12, 0.775, w - 0.18), (0.24, 0.02, 0.17), "st_dark", (0, 14, 0), bevel=0)        # tablet, cup, game board
    q.box((-0.12, 0.787, w - 0.18), (0.20, 0.008, 0.13), "glow_screen", (0, 14, 0), bevel=0)
    q.lathe((0.24, 0.763, w + 0.1), Y, [(0.034, 0), (0.042, 0.11), (0.036, 0.11), (0.030, 0.02), (0, 0.02)], "st_orange", 12)
    q.box((-0.05, 0.772, w + 0.26), (0.30, 0.018, 0.30), "st_dark", bevel=0)
    for i in range(4):
        for j in range(4):
            if (i + j) % 2:
                q.box((-0.05 - 0.105 + 0.07 * i, 0.782, w + 0.26 - 0.105 + 0.07 * j), (0.066, 0.008, 0.066), "st_white", bevel=0)
    for x, z, c in ((-0.155, 0.225, "st_orange"), (0.055, 0.295, "st_mint"), (-0.015, 0.155, "st_orange")):
        q.tube((x, 0.772, w + z), (x, 0.80, w + z), 0.022, c, 10, chamfer=0)


def build(r):
    room = L.QUARTERS
    p = r.part("ST_In_Quarters")
    room_shell(r, p, room, "quarters")
    arcades(p)
    status_wall(p)
    galley(p, 9.90)
    cabins(p)
    table(p)
    rack(wall_pen(p, room, 1, 5.04), 1.64, 2.34, "bags", "quarters1")
    rack(wall_pen(p, room, 1, 11.62), 1.42, 2.34, "plants", "quarters2")
    rack(wall_pen(p, room, 1, 13.22), 1.66, 2.34, "locker", "quarters3")
    rack(wall_pen(p, room, -1, 4.72), 1.02, 2.34, "vent", "quarters4")
    rack(wall_pen(p, room, -1, 9.22), 1.18, 2.34, "drawers", "quarters5")
    rack(wall_pen(p, room, -1, 13.70), 0.74, 2.34, "power", "quarters6")
    e = end_pen(p, room, room.b, True)
    hatch(e, 1.25, accent="st_mint")
    if e.lod == 0:
        for s in (-1, 1):
            lo, hi = sorted((s * 1.06, s * (room.half - 0.02)))
            for y0, y1 in ((0.02, 0.9), (0.9, 1.75), (1.75, 2.34)):
                e.panel((lo, hi), (y0, y1), (-0.01, 0.024), "st_white", bevel=0.008, rivets=True)
        e.text("DOCK", 0.11, "st_dark", 0.004, 0.004, (0, 2.62, 0.0))
    for i, w in enumerate(L.ARCADES):
        r.anchor(f"ST_Arcade_{i + 1:02d}", L.place(room, L.ARCADE_U, 0, w), p, L.turn(room, 1, 0, 0))
    r.anchor("ST_Status", L.place(room, room.half - 0.11, L.STATUS_Y, L.STATUS_W), p, L.turn(room, -1, 0, 0))
    r.anchor("ST_Crew_02", L.place(room, -0.95, 0, 10.1), p, L.turn(room, 1, 0, 0.6))
