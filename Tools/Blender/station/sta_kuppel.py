"""Orbital station, cupola: a glazed dome towards the planet, six leaning panes round a large flat one; rail and benches in
front, pedestal for the hologram globe."""
import math

from mathutils import Vector

import station_layout as L
from sta_innen import WALL, pillow, plinth, rack, room_shell, screen, section, smooth
from station_kit import X, Y, Z, bone_frame, end_pen, room_pen, trs, wall_pen


def hexagon(apothem, y=0.0):
    k = 2 / math.sqrt(3) * apothem
    return [(k * math.cos(math.radians(60 * i)), y + k * math.sin(math.radians(60 * i))) for i in range(6)]


def inset(poly, d):
    """Convex outline (counter-clockwise) with every edge moved inwards by `d` (outwards below 0)."""
    lines = []
    for (x0, y0), (x1, y1) in zip(poly, poly[1:] + poly[:1]):
        ex, ey = x1 - x0, y1 - y0
        n = math.hypot(ex, ey)
        lines.append((x0 - ey / n * d, y0 + ex / n * d, ex, ey))
    out = []
    for (ax, ay, aex, aey), (bx, by, bex, bey) in zip(lines[-1:] + lines[:-1], lines):
        t = ((bx - ax) * bey - (by - ay) * bex) / (aex * bey - aey * bex)
        out.append((ax + aex * t, ay + aey * t))
    return out


def panels(q):
    """[(frame, outline, outline of the glass, belongs to the ring)]; frame of the room pen `q`: origin = middle of the opening on
    the inner face, z = outward normal, y = towards the middle of the dome (middle panel: up)."""
    room = L.CUPOLA
    middle = hexagon(L.DOME_IN)
    out = [(q.sub(trs((0, L.DOME_Y, room.b + L.DOME_DEPTH))), middle, inset(middle, L.PANE_MID), False)]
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
        out.append((q.sub(bone_frame(c, y.cross(z), y, z)), outline, inset(outline, L.PANE_RING), True))
    return out


REVEAL = (0.018, 0.024)         # the inner sleeve of a pane ends this far outside the glass, the outer frame starts here
HOLE = 0.030                    # the shell is cut this far outside the glass


def dome_inside(q):
    """What is seen of the dome from inside: lining, sleeves through the openings, frames, joints. The outer shell stands on ST_Hull
    (sta_huelle.dome) and begins 2 mm behind the lining, so the light of the room falls on this part only."""
    room = L.CUPOLA
    for frame, outline, glass, _ in panels(q):
        frame.pierced(outline, (0, 0), inset(glass, -HOLE), 0.0, LINING, "st_shell", lv=1)
        frame.pierced(inset(glass, -REVEAL[1]), (0, 0), glass, -0.02, SHELL - 0.0325, "st_dark", lv=1)      # sleeve: ends just before the frame on the hull
        frame.pierced(inset(glass, -0.058), (0, 0), inset(glass, 0.003), -0.045, 0.02, "st_frame", lv=1)   # steel frame on the room side
    if q.lod > 1:
        return
    k = 2 / math.sqrt(3)
    f = q.move(0, L.DOME_Y, room.b)
    o, i = L.DOME_OUT * k, L.DOME_IN * k
    for a in range(0, 360, 60):                                 # strips over the joints of the lining
        c, s, c2, s2 = (g(math.radians(b)) for b in (a, a + 60) for g in (math.cos, math.sin))
        f.rail([(c * o * 0.99, s * o * 0.99, 0.005), (c * i * 0.996, s * i * 0.996, L.DOME_DEPTH + 0.004)], 0.022, "st_frame", 0, 6, 1)
        f.rail([(c * i, s * i, L.DOME_DEPTH), (c2 * i, s2 * i, L.DOME_DEPTH)], 0.018, "st_frame", 0, 6, 1)


LINING, SHELL = 0.050, 0.11     # thickness of the inner lining, outer face of the dome shell


def shutter_switch(r, p):
    """Red lever on the rail that shuts and opens the cupola: up = open (rest), down = shut."""
    lean = math.radians(L.SWITCH_LEAN)
    n, up = (0, math.sin(lean), math.cos(lean)), (0, math.cos(lean), -math.sin(lean))

    def face(part):
        f = end_pen(part, L.CUPOLA, L.RAIL_W, True)         # x = model x, z into the room
        return f, f.sub(bone_frame((L.SWITCH_X, L.SWITCH_Y, L.SWITCH_OUT), X, up, n))
    f, g = face(p)
    f.box((L.SWITCH_X, 0.915, 0.062), (0.060, 0.044, 0.130), "st_frame", bevel=0.004, lv=1)                      # arm from the post of the rail
    g.box((0, 0, 0), (0.24, 0.32, 0.09), "st_white", bevel=0.012, lv=1)
    g.box((0, 0.018, 0.045), (0.205, 0.245, 0.016), "st_hazard", bevel=0, lv=0)
    g.box((0, 0.018, 0.054), (0.165, 0.205, 0.014), "st_dark", bevel=0, lv=0)
    joint = (0, 0.018, 0.084)
    if g.lod == 0:
        for s in (-1, 1):
            g.box((s * 0.044, 0.018, 0.078), (0.014, 0.064, 0.044), "st_metal", bevel=0.003)                     # cheeks of the joint
    throw = math.radians(L.SWITCH_THROW)
    lever = r.moving("ST_Switch_Lever", tuple(g.at(joint)), None, "Turn", X, 2 * L.SWITCH_THROW, "shutter", "0 = up, cupola open; +80 about x = down, shut")
    _, h = face(lever)
    at = Vector(joint)
    way = Vector((0, math.sin(throw), math.cos(throw)))
    h.tube(at - Vector((0.066, 0, 0)), at + Vector((0.066, 0, 0)), 0.014, "st_black", 14, chamfer=0, lv=0)          # axle
    for s in (-1, 1):
        x = Vector((s * 0.061, 0, 0))
        h.tube(at + x - way * 0.004, at + x + way * L.SWITCH_ARM, 0.0085, "st_metal", 10, chamfer=0, lv=0)
    end = at + way * L.SWITCH_ARM
    smooth(h, tuple(end), X, [(0, -0.090), (0.020, -0.090), (0.027, -0.082), (0.027, 0.082), (0.020, 0.090), (0, 0.090)], "st_red", 20, lv=1)
    r.anchor("ST_Switch", tuple(g.at((0, 0.018, 0.045))), p, (0, 0, 1))


def build(r):
    room = L.CUPOLA
    p = r.part("ST_In_Cupola")
    q = room_shell(r, p, room, "cupola", end="open")
    q.pierced(section(room.half, room.high, room.chamfer), (0, L.DOME_Y), hexagon(L.DOME_OUT, L.DOME_Y), room.b, room.b + WALL, "st_shell", lv=1)
    for i, (frame, _, _, _) in enumerate(panels(q)):
        c, n = frame.at((0, 0, 0.05)), frame.turn @ Vector(Z)
        r.anchor(f"ST_Window_{i + 1:02d}", c, p, n)
    dome_inside(q)
    wall = end_pen(p, room, room.b, True)
    if q.lod < 2:                                           # padded rim in one piece: closed corners between wall and lining
        wall.pierced(hexagon(L.DOME_OUT + 0.087, L.DOME_Y), (0, L.DOME_Y), hexagon(L.DOME_OUT - 0.003, L.DOME_Y), -0.045, 0.045, "st_frame", lv=1)
    if q.lod == 0:
        k = 2 / math.sqrt(3) * (L.DOME_OUT + 0.042)
        for i in range(6):                                  # light line round the rim
            a, b = (Vector((k * math.cos(math.radians(60 * j)), L.DOME_Y + k * math.sin(math.radians(60 * j)), 0.0)) for j in (i, i + 1))
            d = (b - a).normalized()
            m = Vector((0, L.DOME_Y, 0))
            up = ((a + b) / 2 - m).normalized()
            wall.beam_box(a + d * 0.12 + up * 0.06 + Vector((0, 0, 0.012)), b - d * 0.12 + up * 0.06 + Vector((0, 0, 0.012)), 0.022, "glow_mint", 0)
    # rail
    w = L.RAIL_W
    q.rail([(-2.16, 0.98, w), (2.16, 0.98, w)], 0.030, "st_orange", 0, 10, 1)
    q.rail([(-2.16, 0.55, w), (2.16, 0.55, w)], 0.018, "st_metal", 0, 8, 0)
    for u in (-2.0, -0.7, 0.7, 2.0):
        q.tube((u, -0.02, w), (u, 0.98, w), 0.024, "st_metal", 8, chamfer=0, lv=1)
        q.tube((u, -0.03, w), (u, 0.02, w), 0.07, "st_frame", 12, chamfer=0, lv=0)
    shutter_switch(r, p)
    # racks and benches along the walls
    for s in (-1, 1):
        for i, kind in enumerate((("instruments", "bags"), ("locker", "vent"))[s > 0]):
            rack(wall_pen(p, room, s, 4.88 + 1.32 * i), 1.30, 2.34, kind, f"cupola{s}{i}")
        f = wall_pen(p, room, s, 8.3)
        long = 2.7
        f.span((-long / 2, long / 2), (0.10, 0.42), (-0.02, 0.46), "st_white", 0.015, lv=1)
        plinth(f, -long / 2 + 0.02, long / 2 - 0.02, 0.425)
        if f.lod == 0:
            u = (-long / 2 + 0.012, long / 2 - 0.012)
            f.box((0, 0.445, 0.235), (long - 0.044, 0.07, 0.44), "st_dark", bevel=0)                            # tray with the seat on it
            pillow(f.sub(bone_frame((0, 0.478, 0.245), X, (0, 0, -1), Y)), u, (-0.225, 0.225), (-0.01, 0.052), "st_cloth_petrol")
            g = f.sub(trs((0, 0.78, 0.062), (-6, 0, 0)))
            g.box((0, 0, -0.030), (long - 0.050, 0.396, 0.09), "st_dark", bevel=0)
            pillow(g, u, (-0.21, 0.21), (0.005, 0.052), "st_cloth_petrol")
            f.panel((-long / 2, long / 2), (1.06, 2.34), (-0.01, 0.028), "st_white", bevel=0.01)               # one plate with the display on it
            screen(f, 0, 1.62, 1.3, 0.62, 0.05, f"cupola{f.at((0, 0, 0)).x:.0f}")
    # pedestal of the globe
    c = (0, 0, L.HOLO_W)
    smooth(q, c, Y, [(0.44, -0.02), (0.44, 0.06), (0, 0.06)], "st_frame", 40, lv=1)
    smooth(q, c, Y, [(0.41, 0.05), (0.34, 0.10), (0.24, 0.22), (0.21, 0.55), (0.27, 0.72), (0.40, 0.84), (0.44, 0.86), (0.44, 0.915), (0.40, 0.935), (0, 0.935), (0, 0.05)], "st_white", 40, lv=1)
    if q.lod == 0:                                          # ring of light round dark glass with the projector in the middle
        q.hoop((0, 0.93, L.HOLO_W), Y, 0.31, 0.345, -0.01, 0.014, "glow_mint", 40)
        smooth(q, (0, 0.93, L.HOLO_W), Y, [(0.27, -0.01), (0.27, 0.010), (0.23, 0.020), (0, 0.020)], "st_screen", 36)
        smooth(q, (0, 0.945, L.HOLO_W), Y, [(0.070, 0), (0.070, 0.015), (0, 0.015), (0, 0)], "glow_mint", 32)
    r.anchor("ST_Holo", (L.place(room, 0, L.HOLO_Y, L.HOLO_W)), p, L.turn(room, 0, 0, -1))
