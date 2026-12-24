"""Orbital station, cupola: six leaning panels round a flat one, each with a small round window towards the planet; rail and
benches in front, pedestal for the hologram globe."""
import math

from mathutils import Vector

import station_layout as L
from sta_innen import WALL, bundle, rack, room_shell, section
from station_kit import Pen, Y, Z, bone_frame, end_pen, room_pen, trs, wall_pen


def hexagon(apothem, y=0.0):
    k = 2 / math.sqrt(3) * apothem
    return [(k * math.cos(math.radians(60 * i)), y + k * math.sin(math.radians(60 * i))) for i in range(6)]


def panels(q):
    """[(frame, outline, clear radius, belongs to the ring)]; frame of the room pen `q`: origin = middle of the opening on the
    inner face, z = outward normal, y = towards the middle of the dome (middle panel: up)."""
    room = L.CUPOLA
    out = [(q.sub(trs((0, L.DOME_Y, room.b + L.DOME_DEPTH))), hexagon(L.DOME_IN), L.WINDOW_MID, False)]
    run, deep = L.DOME_OUT - L.DOME_IN, L.DOME_DEPTH
    long = math.hypot(run, deep)
    o, i = L.DOME_OUT / math.sqrt(3), L.DOME_IN / math.sqrt(3)
    outline = [(-o, -long / 2), (o, -long / 2), (i, long / 2), (-i, long / 2)]
    for k in range(6):
        a = math.radians(30 + 60 * k)
        radial = Vector((math.cos(a), math.sin(a), 0))
        y = (radial * -run + Vector((0, 0, deep))) / long
        z = (radial * deep + Vector((0, 0, run))) / long
        c = radial * (L.DOME_OUT + L.DOME_IN) / 2 + Vector((0, L.DOME_Y, room.b + deep / 2))
        out.append((q.sub(bone_frame(c, y.cross(z), y, z)), outline, L.WINDOW_RING, True))
    return out


def build(r):
    room = L.CUPOLA
    p = r.part("ST_In_Cupola")
    q = room_shell(r, p, room, "cupola", end="open")
    q.pierced(section(room.half, room.high, room.chamfer), (0, L.DOME_Y), hexagon(L.DOME_OUT, L.DOME_Y), room.b, room.b + WALL, "st_shell", lv=1)
    for i, (frame, _, _, _) in enumerate(panels(q)):
        c, n = frame.at((0, 0, 0.05)), frame.turn @ Vector(Z)
        r.anchor(f"ST_Window_{i + 1:02d}", c, p, n)
    e = end_pen(p, room, room.b, True)
    if q.lod == 0:
        k = 2 / math.sqrt(3) * (L.DOME_OUT + 0.042)
        for i in range(6):                                  # padded rim with a light line
            a, b = (Vector((k * math.cos(math.radians(60 * j)), L.DOME_Y + k * math.sin(math.radians(60 * j)), 0.0)) for j in (i, i + 1))
            e.beam_box(a, b, 0.09, "st_shade", 0)
            d = (b - a).normalized()
            m = Vector((0, L.DOME_Y, 0))
            up = ((a + b) / 2 - m).normalized()
            e.beam_box(a + d * 0.12 + up * 0.06 + Vector((0, 0, 0.012)), b - d * 0.12 + up * 0.06 + Vector((0, 0, 0.012)), 0.022, "glow_mint", 0)
        for s in (-1, 1):
            e.text(("ZENITH", "NADIR")[s < 0], 0.05, "st_seam", 0.004, 0.004, (s * 1.93, 1.6, 0.0))
    # rail
    w = L.RAIL_W
    q.rail([(-2.16, 0.98, w), (2.16, 0.98, w)], 0.030, "st_orange", 0, 10, 1)
    q.rail([(-2.16, 0.55, w), (2.16, 0.55, w)], 0.018, "st_metal", 0, 8, 0)
    for u in (-2.0, -0.7, 0.7, 2.0):
        q.tube((u, -0.02, w), (u, 0.98, w), 0.024, "st_metal", 8, chamfer=0, lv=1)
        q.tube((u, -0.03, w), (u, 0.02, w), 0.07, "st_shade", 12, chamfer=0, lv=0)
    # racks and benches along the walls
    for s in (-1, 1):
        for i, kind in enumerate((("instruments", "bags"), ("locker", "vent"))[s > 0]):
            rack(wall_pen(p, room, s, 4.88 + 1.32 * i), 1.30, 2.34, kind, f"cupola{s}{i}")
        f = wall_pen(p, room, s, 8.3)
        long = 2.7
        f.span((-long / 2, long / 2), (0.10, 0.42), (-0.02, 0.46), "st_white", 0.015, lv=1)
        f.span((-long / 2 + 0.05, long / 2 - 0.05), (-0.03, 0.10), (-0.02, 0.38), "st_dark", 0.0, lv=0)
        if f.lod == 0:
            n = 3
            for k in range(n):
                u0, u1 = -long / 2 + long / n * k + 0.012, -long / 2 + long / n * (k + 1) - 0.012
                f.box(((u0 + u1) / 2, 0.465, 0.24), (u1 - u0, 0.11, 0.46), "st_seam", bevel=0.03, seg=2)
                f.box(((u0 + u1) / 2, 0.78, 0.035), (u1 - u0, 0.42, 0.11), "st_seam", (-6, 0, 0), bevel=0.03, seg=2)
                f.span((u0 + 0.04, u1 - 0.04), (0.14, 0.38), (0.45, 0.474), "st_shell", 0.008)
                f.box(((u0 + u1) / 2, 0.34, 0.474), (0.16, 0.022, 0.02), "st_orange", bevel=0)
                f.panel((u0, u1), (1.06, 2.34), (-0.01, 0.028), "st_white", bevel=0.01, rivets=True)
            screen(f, long)
            bundle(f, [(-long / 2 + 0.05, 2.20, 0.055), (long / 2 - 0.05, 2.20, 0.055)], f"cupola{s}")
    # pedestal of the globe
    c = (0, 0, L.HOLO_W)
    q.lathe(c, Y, [(0.44, -0.02), (0.44, 0.05), (0.34, 0.10), (0.24, 0.22), (0.21, 0.55), (0.27, 0.72), (0.40, 0.84), (0.44, 0.86), (0.44, 0.915), (0.40, 0.935), (0, 0.935)], "st_white", 36, lv=1)
    if q.lod == 0:
        q.ring((0, 0.93, L.HOLO_W), Y, 0.31, 0.345, -0.01, 0.014, "glow_mint", 36, 0.0)
        q.lathe((0, 0.93, L.HOLO_W), Y, [(0.27, -0.01), (0.27, 0.010), (0.23, 0.020), (0, 0.020)], "st_screen", 32)
        for k in range(8):
            a = math.radians(45 * k + 22.5)
            q.box((0.40 * math.sin(a), 0.888, L.HOLO_W + 0.40 * math.cos(a)), (0.16, 0.022, 0.09), "st_shade", (0, math.degrees(a), 0), bevel=0)
        q.ring((0, 0.60, L.HOLO_W), Y, 0.20, 0.26, -0.012, 0.012, "st_orange", 28, 0.0)
        for k in range(12):
            a = math.radians(30 * k)
            q.screw((0.40 * math.sin(a), 0.058, L.HOLO_W + 0.40 * math.cos(a)), Y, 0.016, "st_seam")
    r.anchor("ST_Holo", (L.place(room, 0, L.HOLO_Y, L.HOLO_W)), p, L.turn(room, 0, 0, -1))


def screen(f, long):
    from sta_innen import screen as draw
    draw(f, 0, 1.62, 1.3, 0.62, 0.05, f"cupola{f.at((0, 0, 0)).x:.0f}")
    for e in (-1, 1):
        f.box((e * (long / 2 - 0.42), 1.62, 0.036), (0.44, 0.60, 0.03), "st_shell", bevel=0.0)
        f.handle((e * (long / 2 - 0.42), 1.42, 0.05), (e * (long / 2 - 0.42), 1.82, 0.05), (0, 0, 0.06), 0.016, "st_orange")
