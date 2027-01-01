"""Orbital station, quarters: two arcade machines, status wall, galley, small garden, wardrobe, sleeping cabins, table.

Lived in through a few large things: flush fronts with one grip line, petrol cloth and mats, warm light. No trim, signs or gadgets."""
from mathutils import Vector

import station_layout as L
from sta_innen import GRIP, _door as door, hatch, pillow, plinth, quilt, rack, room_shell, screen, smooth
from station_kit import X, Y, Z, bone_frame, end_pen, room_pen, wall_pen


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
    g.box((0.30, -0.105, z), (0.080, 0.080, 0.007), "glow_orange", (0, 0, 20), bevel=0)
    for i in range(4):
        t = (i + 0.9) / 4.6
        x, y = 0.27 - 0.47 * t, -0.07 + 0.72 * t * (1 - t) + 0.09 * t
        smooth(g, (x, y, 0.008), Z, [(0, 0), (0.017, 0), (0.017, 0.008), (0, 0.008)], "glow_orange", 16)
    g.box((-0.335, 0.045, z), (0.020, 0.19, 0.007), "glow_panel", bevel=0)                    # backboard, hoop
    g.box((-0.256, 0.0, z), (0.118, 0.024, 0.007), "glow_mint", bevel=0)


def sorter_screen(g):
    """Sorting game: crates on three lanes run to the gate of their colour."""
    z = 0.013
    colors = ("glow_orange", "glow_mint", "glow_panel")
    for i, c in enumerate(colors):
        y = 0.105 - 0.105 * i
        g.box((-0.345, y, z), (0.030, 0.080, 0.007), c, bevel=0)                             # gate
        for x, k in (((0.27, 0), (0.02, 1)), ((0.14, 2), (-0.14, 0)), ((0.29, 1), (-0.06, 0)))[i]:
            g.box((x, y, z), (0.072, 0.064, 0.007), colors[(i + k) % 3], bevel=0)


def cabinet(p, w, game):
    """Stand-up arcade machine on its anchor: about 1.0 x 1.75 x 0.6 m, never outside 1.1 x 1.9 x 0.7 m (checked by the contract).
    White body with a coloured edge, screen, control deck, lit sign, coin door. game 0 = Schrottball (orange), 1 = Frachtsortierer (mint).
    The game itself adds sign and interaction."""
    f = wall_pen(p, L.QUARTERS, -1, w, off=L.QUARTERS.half + L.ARCADE_U)
    paint, glow = (("st_orange", "glow_orange"), ("st_mint", "glow_mint"))[game]
    f.plate_side(CORE, -CHEEK_IN - 0.006, CHEEK_IN + 0.006, "st_shell", 0.0, lv=1)
    for s in (-1, 1):
        f.plate_side(CHEEK, *sorted((s * CHEEK_IN, s * CHEEK_OUT)), "st_white", 0.006, lv=1)
    glass = slope(f, CORE[5], CORE[6])
    glass.box((0, 0, 0.002), (0.80, 0.35, 0.014), "st_screen", bevel=0, lv=1)
    f.span((-0.44, 0.44), (-0.02, 0.09), (-0.26, 0.12), "st_dark", 0.0, lv=1)                 # plinth
    front, nose = slope(f, CORE[7], CORE[8]), slope(f, CORE[3], CORE[4])
    front.box((0, 0, 0.002), (0.86, 0.196, 0.018), "st_screen", bevel=0, lv=1)
    nose.box((0, 0, 0.002), (0.88, 0.016, 0.014), glow, bevel=0, lv=1)
    if f.lod:
        return
    for s in (-1, 1):                                                                        # coloured edge all round the side plates
        f.plate_side(outset(CHEEK, 0.006), *sorted((s * (CHEEK_IN + 0.013), s * (CHEEK_OUT - 0.013))), paint, 0.0)
    leg = slope(f, CORE[1], CORE[2])                                                         # front with the coin door
    leg.span((-0.435, 0.435), (-0.31, 0.315), (-0.01, 0.014), "st_white", 0.008)
    leg.span((-0.15, 0.15), (-0.12, 0.20), (0.0, 0.026), "st_shade", 0.008)
    leg.box((0, 0.11, 0.027), (0.16, 0.05, 0.012), glow, bevel=0)
    # control deck: stick, and one big button to throw or a key for each lane
    deck = slope(f, CORE[4], CORE[5])
    deck.box((0, 0, 0.002), (0.86, 0.180, 0.014), "st_dark", bevel=0)
    deck.tube((0.25, 0, 0.0), (0.25, 0, 0.078), 0.012, "st_metal", 8, chamfer=0)
    deck.lathe((0.25, 0, 0.066), Z, [(0, 0), (0.026, 0.006), (0.036, 0.028), (0.026, 0.050), (0, 0.058)], paint, 12)
    for x, r, c in ((-0.20, 0.060, "glow_orange"),) if game == 0 else ((-0.05, 0.040, "glow_orange"), (-0.17, 0.040, "glow_mint"), (-0.29, 0.040, "glow_panel")):
        smooth(deck, (x, 0, 0), Z, [(0, 0), (r, 0), (r, 0.020), (r - 0.008, 0.028), (0, 0.028)], c, 24)
    # screen in its frame, light under the sign, emblem on it
    glass.pierced([(-0.445, -0.198), (0.445, -0.198), (0.445, 0.198), (-0.445, 0.198)], (0, 0), [(-0.385, -0.165), (0.385, -0.165), (0.385, 0.165), (-0.385, 0.165)],
                  -0.010, 0.024, "st_dark")
    (scrapball_screen, sorter_screen)[game](glass)
    slope(f, CORE[6], CORE[7]).box((0, 0, 0.002), (0.70, 0.045, 0.014), "glow_panel", bevel=0)
    z = 0.013
    if game == 0:
        front.hoop((0, 0, z), Z, 0.038, 0.062, -0.004, 0.004, glow, 28)
    else:
        front.box((0, 0, z), (0.094, 0.094, 0.008), glow, bevel=0)
    for s in (-1, 1):                                                                        # an arrow head to each side
        x = s * 0.20
        front.plate([(x, -0.055), (x + 0.032, -0.055), (x + 0.032 + s * 0.045, 0), (x + 0.032, 0.055), (x, 0.055), (x + s * 0.045, 0)], z - 0.004, z + 0.004, glow, 0.0)


def arcades(p):
    """The two arcade machines, static: the game adds only sign and interaction. Behind each a field of petrol cloth under a light in its
    colour, below both one mat."""
    for i, w in enumerate(L.ARCADES):
        cabinet(p, w, i)
    q = room_pen(p, L.QUARTERS)
    if q.lod:
        return
    a, b, back, front = L.ARCADES[0] - 0.70, L.ARCADES[1] + 0.70, L.ARCADE_U - 0.42, L.ARCADE_U + 1.06
    q.plate_top([(back, a), (front - 0.30, a), (front, a + 0.30), (front, b - 0.30), (front - 0.30, b), (back, b)], -0.010, 0.0145, "st_cloth_petrol", 0.0)
    for w, glow in zip(L.ARCADES, ("glow_orange", "glow_mint")):                              # nothing here deeper than 2 cm: free place of the machine
        f = wall_pen(p, L.QUARTERS, -1, w)
        f.span((-0.77, 0.77), (-0.02, 0.10), (-0.01, 0.014), "st_frame", 0.0)
        f.panel((-0.78, 0.78), (0.10, 2.36), (-0.01, 0.006), "st_white", bevel=0)
        pillow(f, (-0.68, 0.68), (0.20, 2.16), (0.0, 0.017), "st_cloth_petrol", 0.016)
        f.box((0, 2.25, 0.007), (1.36, 0.045, 0.012), glow, bevel=0)


def status_wall(p):
    """One large dark display in a plain frame on a petrol wall (the game writes on it), below it a low cabinet with two doors."""
    f = wall_pen(p, L.QUARTERS, 1, L.STATUS_W)
    wide, y = 2.9, L.STATUS_Y
    f.span((-wide / 2, wide / 2), (0.10, 0.62), (-0.02, 0.22), "st_white", 0.015, lv=1)
    plinth(f, -wide / 2 + 0.02, wide / 2 - 0.02, 0.185)
    f.span((-wide / 2, wide / 2), (0.615, 2.35), (-0.02, 0.06), "st_petrol", 0.012, lv=1)
    f.box((0, y, 0.065), (2.62, 1.30, 0.06), "st_frame", bevel=0.02, lv=1)
    f.box((0, y, 0.090), (2.50, 1.18, 0.025), "st_screen", bevel=0, lv=1)
    if f.lod:
        return
    half = wide / 2 - 0.012
    f.span((-half + 0.005, half - 0.005), (0.49, 0.57), (0.21, 0.226), "st_frame", 0.0)       # grip channel under the top
    f.span((-half, half), (0.56, 0.632), (0.05, 0.246), "st_white", 0.010, 2)
    for s in (-1, 1):
        door(f, sorted((0, s * half)), (0.112, 0.50), 0.22)


def galley(p, w):
    """Kitchen niche: counter with a sink, two flush doors below and above, an oven and a kettle."""
    f = wall_pen(p, L.QUARTERS, 1, w)
    f.span((-0.93, 0.93), (0.10, 0.90), (-0.02, 0.44), "st_white", 0.015, lv=1)
    plinth(f, -0.91, 0.91, 0.405)
    f.span((-0.945, 0.945), (0.895, 0.945), (-0.02, 0.48), "st_frame", 0.012, lv=1)
    f.span((-0.93, 0.93), (0.94, 1.50), (-0.02, 0.04), "st_petrol", 0.0, lv=1)
    f.span((-0.93, 0.93), (1.50, 2.34), (-0.02, 0.30), "st_white", 0.015, lv=1)
    if f.lod:
        return
    f.span((-0.913, 0.913), (0.825, 0.905), (0.43, 0.446), "st_frame", 0.0)                   # grip channel under the worktop
    for s in (-1, 1):
        u = sorted((0, s * 0.918))
        door(f, u, (0.112, 0.835), 0.44)
        door(f, u, (1.512, 2.328), 0.30)
    f.box((0, 1.49, 0.20), (1.6, 0.03, 0.09), "glow_warm", bevel=0)
    f.box((-0.52, 1.145, 0.16), (0.60, 0.42, 0.30), "st_white", bevel=0.03, seg=2)            # oven with a dark glass door
    f.box((-0.52, 1.145, 0.308), (0.48, 0.30, 0.016), "st_screen", bevel=0)
    f.box((0.22, 0.945, 0.30), (0.46, 0.024, 0.27), "st_metal", bevel=0)                      # sink and tap
    f.box((0.22, 0.952, 0.30), (0.38, 0.020, 0.19), "st_dark", bevel=0)
    f.rail([(0.22, 0.93, 0.11), (0.22, 1.28, 0.11), (0.22, 1.28, 0.30), (0.22, 1.19, 0.30)], 0.024, "st_metal", 0.07, 10)
    smooth(f, (0.68, 0.943, 0.22), Y, [(0, 0), (0.095, 0), (0.105, 0.03), (0.095, 0.15), (0.065, 0.20), (0.030, 0.215), (0.030, 0.245), (0, 0.250)], "st_orange", 28)


def cabins(p):
    """Two sleeping cabins: upright bunk boxes with a padded back, sleeping bag, one light and one screen."""
    for i, w in enumerate((10.75, 12.45)):
        f = wall_pen(p, L.QUARTERS, -1, w)
        half, deep = 0.83, 0.62
        f.span((-half, half), (-0.03, 0.12), (-0.02, deep), "st_frame", 0.012, lv=1)
        f.span((-half, half), (2.20, 2.352), (-0.02, deep), "st_white", 0.015, lv=1)
        for s in (-1, 1):
            f.span((s * (half - 0.09), s * half), (0.11, 2.21), (-0.02, deep - 0.004), "st_white", 0.015, lv=1)
        f.span((-half + 0.08, half - 0.08), (0.11, 2.21), (-0.02, 0.03), "st_cloth", 0.0, lv=1)
        if f.lod:
            continue
        pillow(f, (-0.738, 0.738), (0.122, 2.198), (0.02, 0.055), "st_cloth_petrol", 0.022)                        # padded back of the cabin
        f.box((-0.08, 1.05, 0.115), (0.60, 1.64, 0.15), "st_cloth_dark", bevel=0.05, seg=2)                       # mattress, sleeping bag on it, upright
        quilt(f, (-0.37, 0.21), (0.28, 1.50), (0.14, 0.265), 3, 6, ("st_mint", "st_orange")[i], 0.004, 0.045)
        pillow(f, (-0.31, 0.15), (1.54, 1.82), (0.15, 0.290), "st_white", 0.040)
        f.span((-0.395, 0.235), (0.82, 0.96), (0.10, 0.277), "st_dark", 0.010)                                    # belt
        screen(f, 0.48, 1.52, 0.36, 0.46, 0.070, "cabin", "glow_plan")
        f.box((0, 2.195, 0.35), (1.1, 0.02, 0.14), "glow_warm", bevel=0)
        f.text(f"{i + 1:02d}", 0.10, "st_dark", 0.004, 0.004, (0.0, 2.275, deep))


def table(p):
    """Table on a column with a game board and a cup on it, two stools, all on one mat."""
    q = room_pen(p, L.QUARTERS)
    w = L.TABLE2_W
    for a in (0, 90):
        q.box((0, 0.012, w), (0.72, 0.055, 0.10), "st_dark", (0, a + 45, 0), bevel=0, lv=0)
    q.plate_top([(-0.95, w - 1.10), (-0.55, w - 1.42), (0.55, w - 1.42), (0.95, w - 1.10), (0.95, w + 1.10), (0.55, w + 1.42), (-0.55, w + 1.42), (-0.95, w + 1.10)], -0.010, 0.0145, "st_cloth_petrol", 0.0, lv=1)      # mat
    q.tube((0, 0.02, w), (0, 0.72, w), 0.065, "st_metal", 14, lv=1)
    q.plate_top([(-0.36, w - 0.62), (0.36, w - 0.62), (0.46, w - 0.52), (0.46, w + 0.52), (0.36, w + 0.62), (-0.36, w + 0.62), (-0.46, w + 0.52), (-0.46, w - 0.52)], 0.71, 0.76, "st_white", 0.014, lv=1)
    if q.lod:
        return
    q.tube((0, 0.62, w), (0, 0.715, w), 0.13, "st_dark", 14, chamfer=0)                        # head and foot of the column
    q.tube((0, 0.035, w), (0, 0.075, w), 0.10, "st_dark", 14, chamfer=0)
    for e, c in ((-1, "st_orange"), (1, "st_mint")):
        at = Vector((0, 0, w + e * 0.92))
        q.tube(at + Vector((0, -0.02, 0)), at + Vector((0, 0.025, 0)), 0.17, "st_dark", 18, chamfer=0)
        q.tube(at + Vector((0, 0.02, 0)), at + Vector((0, 0.42, 0)), 0.045, "st_metal", 12, chamfer=0)
        smooth(q, at + Vector((0, 0.41, 0)), Y, [(0, 0), (0.15, 0), (0.185, 0.03), (0.185, 0.065), (0.165, 0.085), (0.12, 0.094), (0.02, 0.088), (0, 0.084)], c, 28)
    q.lathe((0.24, 0.757, w - 0.22), Y, [(0.040, 0), (0.050, 0.13), (0.043, 0.13), (0.036, 0.02), (0, 0.02)], "st_orange", 14)
    q.box((-0.05, 0.766, w + 0.16), (0.36, 0.022, 0.36), "st_dark", bevel=0)
    for i in range(4):
        for j in range(4):
            if (i + j) % 2:
                q.box((-0.05 - 0.126 + 0.084 * i, 0.777, w + 0.16 - 0.126 + 0.084 * j), (0.080, 0.008, 0.080), "st_white", bevel=0)


def wardrobe(p):
    """Built-in wardrobe: here the crew changes its looks (ST_Wardrobe). Two tall doors with the grip channel between them, the left one
    petrol, the right one a mirror between two lights. As wide and deep as the rack it replaces."""
    f = wall_pen(p, L.QUARTERS, 1, L.WARDROBE_W)
    hw, high, z = L.WARDROBE_WIDE / 2 - 0.012, 2.34, L.RACK - 0.03
    plinth(f, -hw + 0.012, hw - 0.012, z - 0.025)
    f.span((-hw, hw), (0.10, high), (-0.02, z), "st_white", 0.012, lv=1)
    if f.lod:
        return
    lo, hi = 0.112, high - 0.012
    f.span((-GRIP - 0.01, GRIP + 0.01), (lo + 0.005, hi - 0.005), (z - 0.01, z + 0.006), "st_frame", 0.0)
    door(f, (-hw + 0.012, -GRIP), (lo, hi), z, "st_petrol")
    door(f, (GRIP, hw - 0.012), (lo, hi), z)
    m = (GRIP + hw - 0.012) / 2
    f.span((m - 0.25, m + 0.25), (0.26, 2.05), (z + 0.015, z + 0.032), "st_metal", 0.0)
    for s in (-1, 1):
        f.box((m + s * 0.310, 1.155, z + 0.026), (0.036, 1.79, 0.012), "glow_warm", bevel=0)


def build(r):
    room = L.QUARTERS
    p = r.part("ST_In_Quarters")
    room_shell(r, p, room, "quarters", glow="glow_warm")
    arcades(p)
    status_wall(p)
    galley(p, 9.90)
    cabins(p)
    table(p)
    rack(wall_pen(p, room, 1, 5.04), 1.64, 2.34, "bags", "quarters1")
    rack(wall_pen(p, room, 1, 11.62), 1.42, 2.34, "plants", "quarters2")
    wardrobe(p)
    rack(wall_pen(p, room, -1, 4.72), 1.02, 2.34, "vent", "quarters4")
    rack(wall_pen(p, room, -1, 9.22), 1.18, 2.34, "drawers", "quarters5")
    rack(wall_pen(p, room, -1, 13.70), 0.74, 2.34, "power", "quarters6")
    e = end_pen(p, room, room.b, True)
    hatch(e, 1.25, accent="st_mint")
    if e.lod == 0:
        for s in (-1, 1):                                       # one large plate on a dark skirting, as beside the door
            lo, hi = sorted((s * 1.06, s * (room.half - 0.02)))
            e.span((lo + 0.006, hi - 0.006), (-0.02, 0.10), (-0.01, 0.030), "st_frame", 0.0)
            e.panel((lo, hi), (0.10, 2.36), (-0.01, 0.024), "st_white", bevel=0.008)
        e.text("DOCK", 0.11, "st_dark", 0.004, 0.004, (0, 2.62, 0.0))
    for i, w in enumerate(L.ARCADES):
        r.anchor(f"ST_Arcade_{i + 1:02d}", L.place(room, L.ARCADE_U, 0, w), p, L.turn(room, 1, 0, 0))
    r.anchor("ST_Wardrobe", L.place(room, room.half - L.RACK, 0, L.WARDROBE_W), p, L.turn(room, -1, 0, 0))
    r.anchor("ST_Status", L.place(room, room.half - 0.11, L.STATUS_Y, L.STATUS_W), p, L.turn(room, -1, 0, 0))
    r.anchor("ST_Crew_02", L.place(room, -0.95, 0, 10.1), p, L.turn(room, 1, 0, 0.6))
