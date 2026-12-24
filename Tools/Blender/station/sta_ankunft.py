"""Orbital station, arrival node: four doors, free floor with the ring for the teleporter pad, light ring above it."""
import math

import station_layout as L
from sta_innen import DH, DW, WALL, cross_wall, door_frame, rack, sign_plate, tunnel
from station_kit import Pen, Y, Z, bone_frame, end_pen, room_pen

ACCENT = {"Cupola": "st_mint", "Tools": "st_orange", "Upgrades": "st_mint", "Quarters": "st_orange"}


def build(r):
    p = r.part("ST_In_Arrival")
    q = Pen(p, None, True)
    e, h = L.NODE_HALF, L.NODE_HIGH
    q.span((-e - WALL, e + WALL), (-0.16, -0.035), (-e - WALL, e + WALL), "st_floor_dark", 0.0, lv=1)
    q.span((-e, e), (h, h + WALL), (-e, e), "st_shell", 0.0, lv=1)
    if q.lod == 0:
        n = 5
        d = 2 * e / n
        for i in range(n):
            for k in range(n):
                q.span((-e + d * i + 0.006, -e + d * (i + 1) - 0.006), (-0.06, 0.0), (-e + d * k + 0.006, -e + d * (k + 1) - 0.006), "st_floor" if (i + k) % 2 else "st_floor_light", 0.006)
        # ring round the pad and four arrows to the doors
        q.ring((0, 0, 0), Y, L.PAD_RADIUS + 0.02, L.PAD_RADIUS + 0.09, -0.02, 0.005, "st_mint", 56, 0.0)
        q.ring((0, 0, 0), Y, L.PAD_RADIUS + 0.12, L.PAD_RADIUS + 0.145, -0.02, 0.005, "st_white", 56, 0.0)
        for room in L.ROOMS:
            f = room_pen(p, room)
            g = f.sub(bone_frame((0, 0, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)))
            for i in range(2):
                w = 1.92 + i * 0.20
                g.plate([(-0.34, w), (0, w + 0.20), (0.34, w), (0.34, w + 0.09), (0, w + 0.29), (-0.34, w + 0.09)], -0.005, 0.02, "st_white" if i else ACCENT[room.name], 0.0)
        # ceiling: panels round a light ring
        c = q.sub(bone_frame((0, h, 0), (1, 0, 0), (0, 0, 1), (0, -1, 0)))
        for i in range(4):
            for k in range(4):
                c.panel((-e + 1.25 * i, -e + 1.25 * (i + 1)), (-e + 1.25 * k, -e + 1.25 * (k + 1)), (-0.02, 0.022), "st_white", bevel=0.008, rivets=True)
        c.ring((0, 0, 0.02), Z, 1.05, 1.42, -0.01, 0.07, "st_shell", 48, 0.02)
        c.ring((0, 0, 0.02), Z, 1.14, 1.33, 0.0, 0.082, "glow_panel", 48, 0.0)
        c.ring((0, 0, 0.02), Z, 0.0001 + 0.42, 0.60, -0.01, 0.06, "st_shade", 32, 0.01)
        c.tube((0, 0, 0.015), (0, 0, 0.05), 0.425, "st_black", 28, chamfer=0)
        for i in range(7):
            u = -0.33 + 0.11 * i
            c.box((u, 0, 0.055), (0.02, 2 * math.sqrt(0.42 ** 2 - u * u), 0.03), "st_seam", bevel=0)
    else:
        q.span((-e, e), (-0.06, 0.0), (-e, e), "st_floor_light", 0.0, lv=1)
        q.ring((0, h, 0), (0, -1, 0), 1.10, 1.36, -0.02, 0.05, "glow_panel", 24, 0.0, lv=1)
    for i, room in enumerate(L.ROOMS):
        f = room_pen(p, room)
        cross_wall(f, e, h, 0, e, True, 1)
        tunnel(f, e, room.a)
        g = end_pen(p, room, e, True)
        door_frame(g, accent=ACCENT[room.name], glow="glow_orange" if ACCENT[room.name] == "st_orange" else "glow_mint")
        sign_plate(g, accent=ACCENT[room.name])
        for s in (-1, 1):
            rack(g.move(s * 1.68, 0, 0), 1.10, 2.52, ("vent", "instruments", "locker", "bags", "drawers", "power", "instruments", "locker")[i * 2 + (s > 0)], f"arrival{i}{s}", 0.24)
            if g.lod == 0:                          # filler above the racks
                g.panel((s * 1.14, s * 2.24) if s > 0 else (-2.24, -1.14), (2.56, 2.96), (-0.01, 0.05), "st_white", bevel=0.01, rivets=True)
    for sx in (-1, 1):                              # corner posts with an upright light
        for sz in (-1, 1):
            q.span((sx * 2.27, sx * 2.51), (-0.03, h + 0.012), (sz * 2.27, sz * 2.51), "st_shell", 0.02, lv=1)
            if q.lod == 0:
                q.box((sx * 2.27, 1.5, sz * 2.40), (0.02, 2.2, 0.07), "glow_panel", bevel=0)
                q.box((sx * 2.40, 1.5, sz * 2.27), (0.07, 2.2, 0.02), "glow_panel", bevel=0)
    r.anchor("ST_Pad", (0, 0, 0), p, (0, 0, -1))
    r.anchor("ST_Crew_01", (1.85, 0, 1.85), p, (-1, 0, -1))
    for name, (room, w, node) in L.SIGNS.items():
        if node:
            r.anchor(name, L.place(room, 0, L.SIGN_Y, w - 0.045), p, L.turn(room, 0, 0, -1))
