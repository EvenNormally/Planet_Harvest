"""Orbital station · sliding doors: leaves, lock, bolts, frames and the lining of the passage. Nothing here is put together from
boxes: a leaf is one body modelled from both sides (Pen.relief), a frame and a lining are one profile led round the opening (Pen.portal).

A door, seen shut from the arrival node (x = from the middle outwards, y = up):

    the seam steps aside at hand height, so the leaves key into each other; every leaf carries a round lock that turns and a bolt that
    shoots across the seam into the other leaf (upper bolt: leaf R, lower bolt: leaf L).

Rest = open, unlocked. Moving parts (names are contract, the game reads them): ST_Door_<Room>_<L|R> slides L.DOOR_SLIDE, its children
ST_DoorLock_<Room>_<L|R> turn L.LOCK_TURN and ST_DoorBolt_<Room>_<L|R> slide L.BOLT_SLIDE.
"""
import math

import station_layout as L
from station_kit import X, Y, Z, arc, bone_frame, dish, inset, room_pen, soft

DW, DH = L.DOOR_W / 2, L.DOOR_H
ACCENT = {"Cupola": "st_mint", "Tools": "st_orange", "Upgrades": "st_mint", "Quarters": "st_orange"}
GLOW = {"st_mint": "glow_mint", "st_orange": "glow_orange"}

LOW, HIGH = 0.009, DH + 0.012           # a leaf ends in the slot of the ceiling: no gap above it
WIDE = 0.908                            # from the middle of the shut door to the back edge
STEP, GAP = 0.045, 0.002                # the seam steps this far to both sides of the middle; half the gap between the leaves
STEP_LOW, STEP_HIGH = 1.05, 1.33
BACK, FACE = 0.026, 0.036               # half thickness of the black core and of the plates on it
LOCK = (0.285, 1.19)                    # middle of the lock
BOLT = {"L": 0.96, "R": 1.42}           # height of the bolt a leaf carries
BOLT_HIGH, MOUTH = 0.029, 0.039         # half height of a bolt and of its groove


def circle(c, r, n):
    return arc(c, r, 0, 360 - 360 / n, n - 1)


def edge(name):
    """(lower, upper) place of the seam edge of a leaf."""
    low, high = STEP + GAP, -STEP + GAP
    return (low, high) if name == "R" else (high, low)


def leaf(h, name, accent):
    """One leaf in its own frame: x from the middle of the shut door outwards, z to the viewer; the far side is the same."""
    low, high = edge(name)
    n = 1 if h.lod else 2
    # where the seam steps aside the corners lie a little apart, so the gap stays even along the slope
    outline = [(low, LOW), (WIDE, LOW), (WIDE, HIGH), (high, HIGH), (high, STEP_HIGH), (low, STEP_LOW)]
    m = 0.022
    a, b = low + m, high + m
    lean = 0.006 if low > high else -0.006
    plate = [(a, LOW + m), (WIDE - m, LOW + m), (WIDE - m, HIGH - m), (b, HIGH - m)]
    grooves = {y: edge(name)[1 if y > 1.19 else 0] + (0.20 if name == side else 0.13) for side, y in BOLT.items()}
    up, down = BOLT["R"], BOLT["L"]
    if h.lod == 0:
        plate += [(b, up + MOUTH), (grooves[up], up + MOUTH), (grooves[up], up - MOUTH), (b, up - MOUTH)]
    plate += [(b, STEP_HIGH + lean), (a, STEP_LOW + lean)]
    if h.lod == 0:
        plate += [(a, down + MOUTH), (grooves[down], down + MOUTH), (grooves[down], down - MOUTH), (a, down - MOUTH)]
    skin, rim, deep = "st_door", "st_door_rim", 0.025
    fields = dish(plate if h.lod else soft(plate, 0.010, 2), BACK, FACE, 0.010 if h.lod == 0 else 0.008, skin, rim, n)
    band = [(0.505, 1.09), (WIDE - 0.060, 1.09), (WIDE - 0.060, 1.29), (0.455, 1.29)]
    fields += dish(band if h.lod else soft(band, 0.014, 2), FACE, 0.031, 0.006, accent, rim, 1)
    if h.lod < 2:
        cut, x0, x1 = 0.075, 0.118, WIDE - 0.060
        lower = [(x0 + cut, 0.18), (x1, 0.18), (x1, 0.895 - cut), (x1 - cut, 0.895), (x0, 0.895), (x0, 0.18 + cut)]
        upper = [(x0, 1.535), (x1 - cut, 1.535), (x1, 1.535 + cut), (x1, 2.395), (x0 + cut, 2.395), (x0, 2.395 - cut)]
        for loop in (lower, upper):
            fields += dish(loop if h.lod else soft(loop, 0.022, 3), FACE, deep, 0.016, skin, rim, n)
        window = [(0.245, 1.80), (0.735, 1.80), (0.785, 1.85), (0.785, 2.12), (0.735, 2.17), (0.245, 2.17), (0.195, 2.12), (0.195, 1.85)]
        fields += dish(window if h.lod else soft(window, 0.012, 2), deep, 0.033, 0.010, "st_frame", "st_frame", 1)
        fields += dish(inset(window, 0.030), 0.033, 0.020, 0.008, "st_screen", "st_black", 1)
        slit = [(0.195, 1.675), (0.760, 1.675), (0.785, 1.700), (0.220, 1.700)]
        fields += dish(slit, deep, 0.019, 0.003, GLOW[accent], "st_black", 1)
    if h.lod == 0:
        for k in range(3):                                                      # pressed ribs that stiffen the lower field
            y = 0.36 + 0.175 * k
            rib = [(0.215 + 0.02 * k, y - 0.030), (0.745 + 0.02 * k, y - 0.030), (0.765 + 0.02 * k, y + 0.030), (0.235 + 0.02 * k, y + 0.030)]
            fields += dish(soft(rib, 0.020, 2), deep, 0.033, 0.012, skin, skin, 2)
        fields += dish(circle(LOCK, 0.166, 32), FACE, 0.020, 0.012, "st_black", "st_frame", 2)
        fields += [([(0.110, 0.060), (WIDE - 0.060, 0.060), (WIDE - 0.060, 0.128), (0.110, 0.128)], FACE, "st_hazard")]
    h.relief(outline, BACK, (0.008, 0.008), fields, "st_black")


def faces(h):
    """The frame of a leaf and the same turned round: what is drawn once shows on both sides."""
    return (h, h.sub(bone_frame((0, 0, 0), (-1, 0, 0), Y, (0, 0, -1))))


def lock(h, accent):
    """Round lock on both faces of a leaf: a disc with three grips round a light."""
    for e, f in zip((1, -1), faces(h)):
        g = f.move(e * LOCK[0], LOCK[1], 0.0335)
        fields = dish(circle((0, 0), 0.122, 28), 0.0055, 0.0015, 0.004, accent, "st_frame", 1)
        fields += dish(circle((0, 0), 0.104, 28), 0.0015, 0.0055, 0.004, "st_door", "st_frame", 1)
        for k in range(3):
            d = 120 * k + 90
            grip = arc((0, 0), 0.088, d - 40, d + 40, 7) + arc((0, 0), 0.040, d + 30, d - 30, 3)
            fields += dish(soft(grip, 0.008, 1, 60), 0.0055, -0.0015, 0.005, "st_dark", "st_frame", 1)
        fields += dish(circle((0, 0), 0.022, 18), 0.0055, 0.0035, 0.003, GLOW[accent], "st_frame", 1)
        g.relief(circle((0, 0), 0.140, 32), 0.0055, (0.003, 0.003), fields, "st_frame", back=[])


def bolt(h, name, accent):
    """Flat bolt on both faces, in the groove of its leaf; its tip is slanted and marked."""
    y, e = BOLT[name], -STEP + GAP
    for s, f in zip((1, -1), faces(h)):
        g = f.move(0, y, 0.034)
        body = [(s * (e + 0.006), -0.017), (s * (e + 0.018), -BOLT_HIGH), (s * (e + 0.188), -BOLT_HIGH), (s * (e + 0.188), BOLT_HIGH), (s * (e + 0.018), BOLT_HIGH), (s * (e + 0.006), 0.017)]
        mark = [(s * (e + 0.030), -0.019), (s * (e + 0.062), -0.019), (s * (e + 0.062), 0.019), (s * (e + 0.030), 0.019)]
        groove = [(s * (e + 0.080), -0.008), (s * (e + 0.172), -0.008), (s * (e + 0.172), 0.008), (s * (e + 0.080), 0.008)]
        if s < 0:
            body, mark, groove = body[::-1], mark[::-1], groove[::-1]
        g.relief(body, 0.0045, (0.003, 0.003), [(mark, 0.0045, accent), *dish(groove, 0.0045, 0.0005, 0.003, "st_dark", "st_frame", 1)], "st_metal", back=[])


def doors(r, room):
    accent, key = ACCENT[room.name], f"door_{room.name.lower()}"
    for name, s in (("L", -1), ("R", 1)):
        way = tuple(c + 0.0 for c in L.turn(room, -s, 0, 0))
        out = tuple(c + 0.0 for c in L.turn(room, 0, 0, s))
        t = r.moving(f"ST_Door_{room.name}_{name}", L.place(room, s * L.DOOR_PIVOT, 0, L.DOOR_AT), None, "Slide", way, L.DOOR_SLIDE,
                     key, "rest = open; closes towards the middle of the passage")
        u = s * (LOCK[0] + L.DOOR_SLIDE)
        k = r.moving(f"ST_DoorLock_{room.name}_{name}", L.place(room, u, LOCK[1], L.DOOR_AT), t, "Turn", out, L.LOCK_TURN, key, "0 = unlocked; turns while the bolts run")
        b = r.moving(f"ST_DoorBolt_{room.name}_{name}", L.place(room, s * L.DOOR_PIVOT, BOLT[name], L.DOOR_AT), t, "Slide", way, L.BOLT_SLIDE, key,
                     "0 = drawn back into its leaf; shoots across the seam of the shut door")
        for part, draw in ((t, lambda h: leaf(h, name, accent)), (k, lambda h: lock(h, accent)), (b, lambda h: bolt(h, name, accent))):
            h = room_pen(part, room).move(0, 0, L.DOOR_AT)
            if h.lod == 0 or part is t:
                draw(h.sub(bone_frame((s * L.DOOR_SLIDE, 0, 0), (s, 0, 0), Y, (0, 0, s))))


def pose(shut, locked=0.0, rooms=L.ROOMS, title=None):
    """Pose of doors for the audit and the pictures: shut 0 (open) .. 1, locked 0 .. 1 (bolts across the seam, discs turned)."""
    turns, slides = {}, {}
    for o in rooms:
        for n, s in (("L", -1), ("R", 1)):
            way = L.turn(o, -s, 0, 0)
            slides[f"ST_Door_{o.name}_{n}"] = tuple(c * L.DOOR_SLIDE * shut for c in way)
            slides[f"ST_DoorBolt_{o.name}_{n}"] = tuple(c * L.BOLT_SLIDE * locked for c in way)
            turns[f"ST_DoorLock_{o.name}_{n}"] = L.LOCK_TURN * locked
    return dict(name=title or f"zu {shut} verriegelt {locked}", turns=turns, slides=slides)


# ------------------------------------------------------------------ frame and lining
def door_frame(f, glow="glow_mint", accent="st_mint"):
    """Frame of a doorway on the wall of a room, one profile led round the opening: bevelled lips, a channel with a light line, a slope in the
    colour of the room that ends in the wall. The opening itself stays 1.8 x 2.5 m."""
    if f.lod == 0:
        profile = [(0.006, -0.028), (0.006, 0.046), (0.020, 0.064), (0.050, 0.064), (0.055, 0.050), (0.073, 0.050), (0.078, 0.064), (0.112, 0.064),
                   (0.128, 0.040), (0.136, 0.034), (0.176, 0.030), (0.186, 0.018), (0.186, -0.028)]
        colors = ["st_frame", "st_frame", "st_frame", "st_black", glow, "st_black", "st_frame", "st_frame", "st_black", accent, "st_frame", "st_frame", "st_frame"]
    else:
        profile = [(0.006, -0.028), (0.006, 0.060), (0.112, 0.060), (0.136, 0.034), (0.186, 0.022), (0.186, -0.028)]
        colors = ["st_frame", "st_frame", "st_frame", accent, "st_frame", "st_frame"]
    f.portal(DW, DH, profile, colors, 0.004, top=0.56)


def sign_plate(f, wide=1.75, accent="st_mint"):
    """Dark plate the game writes the name of the room on; its middle = the sign anchor. One body with the two marks at its ends."""
    y, a, b = L.SIGN_Y, wide / 2 + 0.065, 0.137
    c = 0.045
    outline = [(-a + c, y - b), (a - c, y - b), (a, y - b + c), (a, y + b), (-a, y + b), (-a, y - b + c)]
    half = 0.030
    w = wide / 2 - 0.025
    fields = dish([(-w, y - 0.110), (w, y - 0.110), (w, y + 0.110), (-w, y + 0.110)], half, half - 0.007, 0.005, "st_screen", "st_black", 1)
    if f.lod == 0:
        for s in (-1, 1):
            mark = [(s * (w + 0.022), y - 0.100), (s * (w + 0.060), y - 0.082), (s * (w + 0.060), y + 0.110), (s * (w + 0.022), y + 0.110)]
            fields.append((mark if s > 0 else mark[::-1], half, accent))
    f.move(0, 0, 0.020).relief(outline, half, (0.006, 0.006), fields, "st_frame", back=[])


def passage(q, a, b, accent):
    """Passage to a room (frame of the room behind it): a white lining of two profiles with the slot of the door between them, an arch of light
    before and behind the middle of the long one. Nothing of it reaches into the wall, the floor or the frame of the room: the lining
    ends as a thin lip, the floor in a sill."""
    a, end, b = a - 0.012, b, b - 0.031
    s0, s1 = L.DOOR_AT - 0.048, L.DOOR_AT + 0.048
    glow = GLOW[accent]
    q.span((-DW - 0.10, DW + 0.10), (-0.084, -0.032), (a, end - 0.043), "st_floor_dark", 0.0, lv=1)
    for w0, w1 in ((a + 0.005, s0 - 0.004), (s1 + 0.004, end - 0.045)):
        q.span((-DW, DW), (-0.055, 0.0), (w0, w1), "st_floor", 0.006, lv=1)
    q.span((-DW + 0.002, DW - 0.002), (-0.030, 0.004), (end - 0.052, end + 0.003), "st_frame", 0.0, lv=1)
    q.span((-DW, DW), (-0.050, 0.003), (s0, s1), "st_dark", 0.0, lv=1)          # threshold
    if q.lod == 0:                                                              # warning stripes at both ends
        for w0 in (a + 0.030, end - 0.170):
            q.span((-DW + 0.02, DW - 0.02), (-0.02, 0.005), (w0, w0 + 0.10), "st_hazard", 0.0)
    t = 0.09
    q.portal(DW, DH, [(0, a), (0, s0 - 0.022), (0.007, s0 - 0.014), (0.007, s0), (t, s0), (t, a)], ["st_white", "st_black", "st_black", "st_black", "st_white", "st_white"], -0.0325)
    profile, colors = [(0.007, s1), (0.007, s1 + 0.014), (0, s1 + 0.022)], ["st_black", "st_black", "st_white"]
    if q.lod == 0:
        for w in (3.14, 3.80):
            profile += [(0, w - 0.030), (0.012, w - 0.018), (0.012, w + 0.018), (0, w + 0.030)]
            colors += ["st_frame", glow, "st_frame", "st_white"]
    profile += [(0, b), (0.026, b), (0.026, end - 0.064), (t, end - 0.064), (t, s1)]
    colors += ["st_white", "st_white", "st_white", "st_white", "st_black"]
    q.portal(DW, DH, profile, colors, -0.0325)
    q.box((0, DH - 0.001, 3.47), (0.5, 0.02, 0.44), "glow_panel", bevel=0, lv=0)
    for s in (-1, 1):                                                           # cassette the open leaf stands in
        u0, u1 = DW + 0.082, DW + 1.00
        for w0, w1 in ((s0 - 0.030, s0 - 0.004), (s1 + 0.004, s1 + 0.030)):
            q.span((s * u0, s * u1), (-0.09, DH + 0.046), (w0, w1), "st_black", 0.0, lv=0)
        q.span((s * (u1 - 0.030), s * (u1 + 0.004)), (-0.08, DH + 0.040), (s0 - 0.020, s1 + 0.020), "st_black", 0.0, lv=0)
        q.span((s * (DW + 0.006), s * (u1 - 0.010)), (-0.075, -0.012), (s0 - 0.016, s1 + 0.016), "st_black", 0.0, lv=0)
    q.span((-DW - 0.990, DW + 0.990), (DH + 0.022, DH + 0.040), (s0 - 0.016, s1 + 0.016), "st_black", 0.0, lv=0)
