"""Orbital station, tool room: seven places on each side wall, large equal frames in a row. Every place is a plain alcove for ONE tool: dark
back, a holder with two cradle arms, a locking bar (ST_Clamp_nn, turns about x = the normal of the wall), one lamp (ST_Lamp_nn) under the
canopy and a closed white base."""
from mathutils import Vector

import station_layout as L
from sta_innen import hatch, plinth, rack, room_shell, smooth
from sta_tuer import sign_plate
from station_kit import X, Z, end_pen, wall_pen

HALF = L.TOOL_PITCH / 2


def niche(r, p, number, s, w):
    f = wall_pen(p, L.TOOLS, s, w)
    # base and shelf: one white body with a rounded front edge
    plinth(f, -HALF + 0.012, HALF - 0.012, 0.385)
    gap = 0.004 if f.lod == 0 else 0.0                      # from afar the niches are one wall
    f.plate_side([(-0.02, 0.10), (0.43, 0.10), (0.43, 0.755), (0.455, 0.785), (0.47, 0.815), (0.455, 0.845), (-0.02, 0.845)], -HALF + gap, HALF - gap, "st_white", 0.008, lv=1)
    # alcove: white behind, one dark plate that the tool stands out against, white sides
    f.span((-HALF + 0.05, HALF - 0.05), (0.835, 2.07), (-0.02, 0.05), "st_shell", 0.0, lv=1)
    f.plate([(-0.64, 0.99), (-0.58, 0.93), (0.58, 0.93), (0.64, 0.99), (0.64, 1.89), (0.58, 1.95), (-0.58, 1.95), (-0.64, 1.89)], 0.03, 0.078, "st_cloth_dark", 0.012, lv=0)
    for k in (-1, 1):
        f.span((k * (HALF - 0.052), k * (HALF - gap)), (0.84, 2.06), (-0.02, 0.33), "st_white", 0.0, lv=1)
    # canopy; its front stays plain: the game hangs its sign (1.25 x 0.42 m) there, 0.8 m above the tool
    f.plate_side([(-0.02, 2.05), (0.40, 2.05), (0.47, 2.12), (0.47, 2.25), (0.36, 2.34), (-0.02, 2.34)], -HALF + gap, HALF - gap, "st_white", 0.012, lv=1)
    if f.lod == 0:
        for k in (-1, 1):                                           # cradle arms: round foot, bar, soft hook with an orange lip
            c = Vector((k * 0.27, L.TOOL_Y - 0.02, 0.0))
            smooth(f, c, Z, [(0, 0.06), (0.080, 0.06), (0.080, 0.118), (0.070, 0.130), (0, 0.130)], "st_metal", 24)
            smooth(f, c, Z, [(0, 0.12), (0.030, 0.12), (0.030, 0.29), (0, 0.29)], "st_metal", 16)
            f.plate_side([(0.270, c.y - 0.054), (0.392, c.y - 0.054), (0.392, c.y - 0.018), (0.304, c.y - 0.018), (0.304, c.y + 0.055), (0.270, c.y + 0.055)], c.x - 0.037, c.x + 0.037, "st_black", 0.006)
            f.box(c + Vector((0, 0.0, 0.40)), (0.080, 0.092, 0.024), "st_orange", (18, 0, 0), bevel=0.006)
    # bracket of the locking bar on the edge of the shelf
    y, z = L.CLAMP_Y, L.CLAMP_OUT
    f.plate_side([(0.36, 0.838), (0.462, 0.838), (z - 0.045, y - 0.075), (z - 0.045, y + 0.06), (z - 0.12, y + 0.06), (0.40, 0.93)], -0.055, 0.055, "st_frame", 0.01, lv=0)
    f.tube((0, y, z - 0.10), (0, y, z - 0.012), 0.062, "st_dark", 16, lv=0)
    # moving bar: upright = shut, it stands in front of the tool
    n = Vector(L.turn(L.TOOLS, 1, 0, 0))
    joint = L.place(L.TOOLS, s * (L.TOOLS.half - z), y, w)
    c = r.moving(f"ST_Clamp_{number:02d}", joint, None, "Turn", X, 90.0, "unlock", "0 = shut in front of the tool, +90 about x = open")
    g = wall_pen(c, L.TOOLS, s, w)
    smooth(g, (0, y, z), Z, [(0, 0), (0.082, 0), (0.082, 0.044), (0.074, 0.052), (0, 0.052)], "st_orange", 28, lv=1)
    smooth(g, (0, y, z), Z, [(0, 0.045), (0.036, 0.045), (0.036, 0.066), (0, 0.066)], "st_dark", 16, lv=0)
    g.plate([(-0.045, y + 0.03), (0.045, y + 0.03), (0.036, y + 0.40), (0.020, y + 0.43), (-0.020, y + 0.43), (-0.036, y + 0.40)], z + 0.012, z + 0.042, "st_metal", 0.007, lv=1)
    g.box((0, y + 0.355, z - 0.014), (0.060, 0.12, 0.059), "st_black", bevel=0.008, lv=0)
    assert abs(abs(n.x) - 1) < 1e-9, "the axis of the clamps is the normal of the wall"
    # lamp under the canopy
    spot = L.place(L.TOOLS, s * (L.TOOLS.half - L.LAMP_OUT), L.LAMP_Y, w)
    lamp = r.part(f"ST_Lamp_{number:02d}", spot)
    g = wall_pen(lamp, L.TOOLS, s, w)
    g.box((0, L.LAMP_Y + 0.013, L.LAMP_OUT), (0.96, 0.05, 0.10), "st_shade", bevel=0, lv=1)
    g.box((0, L.LAMP_Y - 0.012, L.LAMP_OUT), (0.90, 0.030, 0.062), "glow_lamp", bevel=0, lv=1)
    r.anchor(f"ST_Tool_{number:02d}", L.place(L.TOOLS, s * (L.TOOLS.half - L.TOOL_OUT), L.TOOL_Y, w), p, L.turn(L.TOOLS, -s, 0, 0))


def posts(p, s, a):
    """The steel posts between the places of one wall, one for both neighbours."""
    for i in range(8):
        f = wall_pen(p, L.TOOLS, s, a + i * L.TOOL_PITCH)
        # x of a wall frame runs along +w on one side of the room and along -w on the other
        inner = 1 if (f.turn @ Vector(X)).dot(Vector(L.TOOLS.out)) > 0 else -1
        lo, hi = sorted((inner * (0.005 if i == 0 else -0.052), inner * (-0.005 if i == 7 else 0.052)))
        f.span((lo, hi), (0.836, 2.064), (0.318, 0.38), "st_frame", 0.010, lv=1)


def build(r):
    room = L.TOOLS
    p = r.part("ST_In_Tools")
    q = room_shell(r, p, room, "tools")
    f = end_pen(p, room, room.a, False)
    sign_plate(f, accent="st_mint")
    r.anchor("ST_Sign_Arrival", L.place(room, 0, L.SIGN_Y, room.a + 0.045), p, room.out)
    for number, s, w in L.tools():
        niche(r, p, number, s, w)
    a = L.TOOL_FIRST - HALF
    b = a + 7 * L.TOOL_PITCH
    for s in (-1, 1):
        posts(p, s, a)
        rack(wall_pen(p, room, s, a - 0.68), 1.30, 2.34, "instruments" if s > 0 else "drawers", f"tools-a{s}")
        rack(wall_pen(p, room, s, b + 0.68), 1.30, 2.34, "power" if s > 0 else "bags", f"tools-b{s}")
        if q.lod == 0:                                      # guide line on the floor along the places
            q.span((s * 1.36, s * 1.40), (-0.02, 0.005), (a, b), "st_petrol", 0.0)
    e = end_pen(p, room, room.b, True)
    hatch(e, 1.25)
    if e.lod == 0:                                          # one large plate on a dark skirting left and right of the hatch
        for s in (-1, 1):
            lo, hi = sorted((s * 1.06, s * (room.half - 0.02)))
            e.span((lo + 0.006, hi - 0.006), (-0.02, 0.10), (-0.01, 0.030), "st_frame", 0.0)
            e.panel((lo, hi), (0.10, 2.34), (-0.01, 0.024), "st_white", bevel=0.008)
        e.text("AIRLOCK", 0.11, "st_dark", 0.004, 0.004, (0, 2.62, 0.0))
