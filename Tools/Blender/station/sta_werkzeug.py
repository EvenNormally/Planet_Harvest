"""Orbital station, tool room: seven places on each side wall. Every place has a lit niche with two cradle arms, a locking bar
(ST_Clamp_nn, turns about x = the normal of the wall) and a lamp (ST_Lamp_nn)."""
import math

from mathutils import Vector

import station_layout as L
from sta_innen import bundle, hatch, rack, room_shell, sign_plate
from station_kit import Pen, X, Y, Z, end_pen, wall_pen

HALF = L.TOOL_PITCH / 2


def niche(r, p, number, s, w):
    f = wall_pen(p, L.TOOLS, s, w)
    lod0 = f.lod == 0
    accent = "st_orange" if number % 4 in (1, 2) else "st_mint"
    # cabinet below
    f.span((-HALF + 0.05, HALF - 0.05), (-0.03, 0.10), (-0.02, 0.36), "st_dark", 0.0, lv=0)
    f.span((-HALF + 0.006, HALF - 0.006), (0.10, 0.80), (-0.02, 0.42), "st_white", 0.015, lv=1)
    f.span((-HALF + 0.004, HALF - 0.004), (0.795, 0.845), (-0.02, 0.47), "st_shade", 0.012, lv=1)
    if lod0:
        for k in (-1, 1):
            f.span((k * 0.03, k * (HALF - 0.05)), (0.14, 0.44), (0.40, 0.438), "st_shell", 0.008)
            f.span((k * 0.03, k * (HALF - 0.05)), (0.46, 0.76), (0.40, 0.438), "st_white", 0.008)
            for y in (0.29, 0.61):
                f.handle((k * 0.26, y, 0.438), (k * 0.52, y, 0.438), (0, 0, 0.045), 0.012, "st_metal")
            f.box((k * 0.66, 0.70, 0.438), (0.10, 0.035, 0.012), accent, bevel=0)
    # niche
    f.span((-HALF + 0.05, HALF - 0.05), (0.835, 2.07), (-0.02, 0.05), "st_shade", 0.0, lv=1)
    if lod0:
        f.plate([(-0.66, 0.94), (-0.58, 0.88), (0.58, 0.88), (0.66, 0.94), (0.66, 1.90), (0.58, 1.98), (-0.58, 1.98), (-0.66, 1.90)], 0.03, 0.085, "st_dark", 0.012)
        for k in range(5):                                          # padding with quilt lines
            f.span((-0.60 + k * 0.24, -0.38 + k * 0.24), (0.96, 1.88), (0.07, 0.105), "st_seam", 0.012)
        for k in (-1, 1):
            f.box((k * 0.695, 1.43, 0.056), (0.026, 0.98, 0.022), "glow_panel", bevel=0)
    for k in (-1, 1):                                               # upright sides
        f.span((k * (HALF - 0.055), k * (HALF - 0.004)), (0.84, 2.06), (-0.02, 0.38), "st_white", 0.012, lv=1)
    # canopy with number
    f.plate_side([(-0.02, 2.05), (0.40, 2.05), (0.47, 2.12), (0.47, 2.25), (0.36, 2.34), (-0.02, 2.34)], -HALF + 0.004, HALF - 0.004, "st_white", 0.012, lv=1)
    if lod0:
        f.box((0, 2.185, 0.472), (1.30, 0.10, 0.012), "st_shell", bevel=0)
        f.text(f"{number:02d}", 0.075, "st_dark", 0.004, 0.003, (-0.54, 2.185, 0.478))
        f.box((-0.36, 2.185, 0.479), (0.09, 0.05, 0.010), accent, bevel=0)
        f.span((0.30, 0.62), (2.15, 2.22), (0.47, 0.482), "st_screen", 0.0)
        # cradle arms with soft pads
        for k in (-1, 1):
            c = Vector((k * 0.27, L.TOOL_Y - 0.02, 0.0))
            f.tube(c + Vector((0, 0, 0.09)), c + Vector((0, 0, 0.135)), 0.075, "st_metal", 16)
            f.tube(c + Vector((0, 0, 0.12)), c + Vector((0, 0, 0.30)), 0.028, "st_metal", 10, chamfer=0)
            f.box(c + Vector((0, -0.035, 0.335)), (0.07, 0.035, 0.12), "st_black", bevel=0)
            f.box(c + Vector((0, 0.005, 0.288)), (0.078, 0.10, 0.032), "st_black", bevel=0)
            f.box(c + Vector((0, 0.0, 0.40)), (0.07, 0.09, 0.022), "st_orange", (18, 0, 0), bevel=0)
    # bracket of the locking bar
    y, z = L.CLAMP_Y, L.CLAMP_OUT
    f.plate_side([(0.38, 0.838), (0.50, 0.838), (z - 0.045, y - 0.075), (z - 0.045, y + 0.06), (z - 0.12, y + 0.06), (0.42, 0.93)], -0.055, 0.055, "st_shade", 0.01, lv=0)
    f.tube((0, y, z - 0.10), (0, y, z - 0.012), 0.062, "st_dark", 16, lv=0)
    if lod0:
        f.box((0, 0.87, 0.545), (0.066, 0.035, 0.035), "st_orange", bevel=0)
    # moving bar: upright = shut, it stands in front of the tool
    n = Vector(L.turn(L.TOOLS, 1, 0, 0))
    joint = L.place(L.TOOLS, s * (L.TOOLS.half - z), y, w)
    c = r.moving(f"ST_Clamp_{number:02d}", joint, None, "Turn", X, 90.0, "unlock", "0 = shut in front of the tool, +90 about x = open")
    g = wall_pen(c, L.TOOLS, s, w)
    g.tube((0, y, z), (0, y, z + 0.052), 0.082, "st_orange", 20, lv=1)
    g.tube((0, y, z + 0.045), (0, y, z + 0.068), 0.040, "st_dark", 10, chamfer=0, lv=0)
    g.plate([(-0.045, y + 0.03), (0.045, y + 0.03), (0.036, y + 0.40), (0.020, y + 0.43), (-0.020, y + 0.43), (-0.036, y + 0.40)], z + 0.012, z + 0.042, "st_metal", 0.007, lv=1)
    g.box((0, y + 0.355, z - 0.012), (0.060, 0.12, 0.055), "st_black", bevel=0, lv=0)
    if g.lod == 0:
        g.box((0, y + 0.225, z + 0.044), (0.028, 0.17, 0.010), "st_orange", bevel=0)
        for q in (0.115, 0.375):
            g.screw((0, y + q, z + 0.042), Z, 0.012, "st_dark")
    assert abs(abs(n.x) - 1) < 1e-9, "the axis of the clamps is the normal of the wall"
    # lamp under the canopy
    spot = L.place(L.TOOLS, s * (L.TOOLS.half - L.LAMP_OUT), L.LAMP_Y, w)
    lamp = r.part(f"ST_Lamp_{number:02d}", spot)
    g = wall_pen(lamp, L.TOOLS, s, w)
    g.box((0, L.LAMP_Y + 0.013, L.LAMP_OUT), (0.96, 0.05, 0.10), "st_shade", bevel=0, lv=1)
    g.box((0, L.LAMP_Y - 0.012, L.LAMP_OUT), (0.90, 0.030, 0.062), "glow_lamp", bevel=0, lv=1)
    r.anchor(f"ST_Tool_{number:02d}", L.place(L.TOOLS, s * (L.TOOLS.half - L.TOOL_OUT), L.TOOL_Y, w), p, L.turn(L.TOOLS, -s, 0, 0))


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
        rack(wall_pen(p, room, s, a - 0.68), 1.30, 2.34, "instruments" if s > 0 else "drawers", f"tools-a{s}")
        rack(wall_pen(p, room, s, b + 0.68), 1.30, 2.34, "power" if s > 0 else "bags", f"tools-b{s}")
    if q.lod == 0:                                          # guide lines on the floor along the places
        for s in (-1, 1):
            q.span((s * 1.36, s * 1.40), (-0.02, 0.005), (a, b), "st_mint", 0.0)
            for number, side, w in L.tools():
                if side == s:
                    q.box((s * 1.29, 0, w), (0.06, 0.010, 0.5), "st_white", bevel=0)
    e = end_pen(p, room, room.b, True)
    hatch(e, 1.25)
    if e.lod == 0:
        for s in (-1, 1):
            lo, hi = sorted((s * 1.06, s * (room.half - 0.02)))
            for y0, y1 in ((0.02, 0.9), (0.9, 1.75), (1.75, 2.34)):
                e.panel((lo, hi), (y0, y1), (-0.01, 0.024), "st_white", bevel=0.008, rivets=True)
            bundle(e, [(s * 1.62, 0.06, 0.05), (s * 1.62, 2.30, 0.05)], f"tools-end{s}")
        e.text("AIRLOCK", 0.11, "st_dark", 0.004, 0.004, (0, 2.62, 0.0))
