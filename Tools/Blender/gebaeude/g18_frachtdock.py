"""g18 Frachtdock (Building_CargoDock): 4 x 4 cells (8 x 8 m), 6 m tall; the free pad lies on the LEFT (x -12..-4, z -4..4). Vehicles with a hold
(HoverHauler and others) park there; the dock unloads them into its buffer or loads them.

Unity space, metres, +z = front (console, gauge, status lamp), -x = pad side, outlets A (+x, front), B (+x, rear), C (rear wall).

Silhouette   ribbed hall with bevelled eaves on the right, on the left an open apron under a portal; a telescopic boom rests under the
             portal and reaches out over the parked vehicle, a signal mast stands at the corner a pilot sees first.
Materials    bare steel plates between dark ribs, portal light steel with orange, beam equipment graphite with cyan.
Function     two guide rollers in the apron carry a turning spiral of light: the light seems to run along them towards the pad. When cargo
             moves, the boom reaches out over the vehicle, its emitter head swings across the hold, the gate stands open, the docking buffers
             come out and the mast changes from red to green.
Room         below y 4.5 nothing ever leaves the footprint towards the pad (DrillTank, the tallest vehicle that fits, is 4.42 m high).

Moving parts (signal of BuildingRig)
  Work    Tor0..2 gate segments telescope upwards; Ausleger0/1 boom; Prallpuffer0/1 docking buffers; Signalwalze0/1 lamps of the mast turn
          from red to green; Einlassklappe0/1 flaps of the intake; Strahlring; Warnleuchte; Linse0..2; Auslassschieber0..2
  Reach   Strahlkopf emitter head at the tip of the boom swings across the vehicle
  Fill    Walze0..7 gauge rollers at the front (delay 1); Zeiger dial on the pad side
  Power   Leitwalze0/1 guide rollers; Luefter0/1
  Door    Pultklappe; Wartungstuer

Rest pose = nothing docked: gate closed, boom in, red.
"""
import math

from mathutils import Matrix, Vector

from g16_formen import (PLAN, Form, X, Y, Z, beacon, bone_frame, console, cut_rect, dial, fan, front, ladder, lamp, level_marks, lying, move, outlet,
                        pen, pipe, plan, plinth, railing, rollers, wall)

NAME = "Building_CargoDock"
DESCRIPTION = ("Frachtdock 8 x 8 m, 6 m hoch, freie Abstellflaeche links (-x): gerippte Halle mit Tor zur Flaeche, davor ein Vorfeld mit zwei "
               "Leitlichtwalzen unter einem Portal, aus dem ein Teleskopausleger mit schwenkbarem Strahlkopf ueber das Fahrzeug reicht; Signalmast, "
               "Puffertrommel mit Einlass auf dem Dach (Port_In), Auslaesse A und B rechts (Port_Out, Port_Out_B), C hinten (Port_Out_C). "
               "Bewegte Teile siehe moving.")
SIZE = 8.0
FOOTPRINT = (8.0, 8.0)
HEIGHT = 6.0
LEVELS = 3
PARTS = ("Rumpf", "Portal", "Ausleger0", "Ausleger1", "Strahlkopf")
ANCHORS = ("Port_In", "Port_Out_B", "Port_Out_C")
AO_REACH = 0.45
BUDGET = (34000, 11900, 2720)

FL = 0.24
HX0, HX1 = -1.2, 3.5               # hall
ZB, ZF = -3.5, 3.0
EAVE, ROOF = 3.1, 3.95
GATE = (1.55, 2.95)                # half width, top of the opening
DRUM = (1.44, 0.0)
DRUM_TOP = 5.3
BOOM_Y = 4.88
HEAD_X = -3.6
LAMP = (3.62, 2.25, 3.66)
CONSOLE_X, CONSOLE_Z = 0.55, 3.86

CLEAR = (
    ("beam to Port_Out", (4.04, 0.8, 1.8), (4.6, 1.2, 2.2), ()),
    ("beam to Port_Out_B", (4.04, 0.8, -2.2), (4.6, 1.2, -1.8), ()),
    ("beam to Port_Out_C", (-0.2, 0.8, -4.6), (0.2, 1.2, -4.04), ()),
    ("beam to Port_In", (DRUM[0] - 0.3, 5.86, -0.3), (DRUM[0] + 0.3, 6.6, 0.3), ()),
    ("player at the console", (CONSOLE_X - 0.6, FL + 0.05, 3.95), (CONSOLE_X + 0.6, 2.1, 4.6), ()),
    ("apron in front of the gate", (-3.95, FL + 0.03, -1.6), (HX0 - 0.12, 4.3, 1.6), ()),
    ("vehicle on the pad (HoverHauler 3.52 x 6.44, DrillTank 4.72 x 10.03 x 4.42)", (-12.0, 0.0, -5.0), (-4.1, 4.5, 5.0), ()),
)
VIEWS = (
    ("vorne", (-10.5, 6.4, 12.4), (-0.2, 2.6, 0.3), 38, (-0.6, 0, 4.6, 200)),
    ("hinten", (11.6, 7.0, -11.2), (0.2, 2.6, 0.0), 38, (2.4, 0, -4.6, 30)),
    ("oben", (-5.6, 16.0, 7.6), (-0.4, 3.0, 0.0), 40, None),
    ("rampe", (-11.4, 3.2, 3.8), (-1.6, 2.6, 0.0), 42, (-5.0, 0, 1.9, 90)),
    ("auslass", (9.8, 3.2, 6.6), (2.0, 2.2, 0.4), 40, (4.7, 0, -0.9, 260)),
)
WORK_VIEWS = (
    ("rampe", (-11.4, 3.2, 3.8), (-1.6, 2.6, 0.0), 42, None),
    ("vorne", (-10.5, 6.4, 12.4), (-0.2, 2.6, 0.3), 38, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.8, "fill": 0.6}
WORK_SECONDS = 0.35

AUDIT_GROUPS = (
    {"name": "Umschlag", "poses": tuple(
        dict(name=f"swing {s} fill {f}", signals={"power": 1, "working": 1, "door": 1, "swing": s, "fill": f}, seconds=0.4 + f)
        for s, f in ((-1, 0.0), (-0.5, 0.3), (0, 0.5), (0.5, 0.8), (1, 1.0)))},
)


# ------------------------------------------------------------------ hall
def section(d=0.0, gate=False):
    """Cross section of the hall in (x, y), grown by d; with the gate opening cut into the pad side."""
    a, b = HX0 - d, HX1 + d
    top = ROOF + d
    y = FL - 0.02 - d
    p = [(b, y), (b, EAVE + d * 0.4), (b - 0.75, top), (a + 0.75, top), (a, EAVE + d * 0.4)]
    if gate:
        p += [(a, GATE[1]), (-0.52, GATE[1]), (-0.52, 3.8), (-0.02, 3.8), (-0.02, GATE[1]), (0.25, GATE[1]), (0.25, y)]   # with the pocket of the gate
    else:
        p += [(a, y)]
    return p[::-1]


def hall(r):
    p = r.part("Rumpf")
    plinth(r, p, 3.95, 3.95, FL, 0.55, tread=((CONSOLE_X - 0.5, CONSOLE_X + 0.5, 3.5, 3.85), (-1.1, -0.3, 3.3, 3.85)))
    b = pen(p)
    f = front(p)
    G = GATE[0]
    f.plate(section(), G, ZF, "steel_mid", lv=2)
    f.plate(section(), ZB, -G, "steel_mid", lv=2)
    f.plate(section(-0.03, True), -G - 0.02, G + 0.02, "steel_deep", lv=2)
    # ribs
    for z in (ZB + 0.02, -1.62, 1.62, ZF - 0.14):
        o, i = section(0.075), section(-0.04)
        if abs(z) < 2:                                        # these two frame the gate
            z -= 0.06
        f.band(o, i, z, z + 0.12, "graphite", lv=2 if abs(z) > 2 else 1)
    # plates of the walls, lamps under the eaves
    for z0, z1 in ((-3.28, -1.78), (1.78, 2.82)):
        s = wall(p, (-1, 0), -HX0)                            # pad side, u = z
        s.plate(cut_rect(z0 + 0.04, z1 - 0.04, 0.55, 1.75, 0.09), -0.01, 0.035, "steel_light", 0.008, lv=1)
        s.warn((z0 + 0.06, z1 - 0.06), (0.32, 0.47), 0.0, 5 if z1 - z0 < 1.2 else 7, lv=1)
        s.light((z0 + 0.12, z1 - 0.12), (2.98, 3.01), 0.0, lv=1)
    s = wall(p, (-1, 0), -HX0)
    s.vent((-3.16, -1.9), (1.95, 2.8), (-0.006, 0.06), 7)
    s = wall(p, (1, 0), HX1)                                  # outlet side, u = -z
    for u0, u1 in ((-2.8, -2.45), (-1.45, 1.45), (2.45, 3.25)):
        s.plate(cut_rect(u0, u1, 0.5, 2.9, 0.09), -0.05, 0.035, "steel_light", 0.008, lv=1)
    for u in (-0.72, 0.72):
        s.vent((u - 0.5, u + 0.5), (1.75, 2.65), (0.03, 0.085), 7)
    s.span((-1.2, 1.2), (0.95, 1.0), (0.028, 0.05), "graphite")
    s.light((-1.3, 1.3), (1.3, 1.325), 0.035, lv=1)
    for u in (-2.0, 2.0):
        s.plate(cut_rect(u - 0.38, u + 0.38, 2.05, 2.9, 0.09), -0.01, 0.035, "steel_light", 0.008, lv=1)
        s.warn((u - 0.26, u + 0.26), (2.15, 2.25), 0.035, 5)
    s = wall(p, (0, -1), -ZB)                                 # rear, u = -x
    for u0, u1 in ((-3.3, -2.6), (-1.75, -0.55), (0.55, 1.05)):
        s.plate(cut_rect(u0, u1, 0.5, 3.0, 0.09), -0.01, 0.035, "steel_light", 0.008, lv=1)
    s.plate(cut_rect(-0.42, 0.42, 2.05, 3.0, 0.09), -0.01, 0.035, "steel_light", 0.008, lv=1)
    s.light((-0.3, 0.3), (2.5, 2.525), 0.035, "glow_c", lv=1)
    # rear wall: compressed air and exhaust risers, junction box, sign of outlet C
    for u, rad, col in ((-1.45, 0.07, "steel_light"), (-1.24, 0.07, "steel_light"), (-1.06, 0.035, "safety")):
        s.hose([(u, 0.62, 0.0), (u, 0.62, 0.12), (u, 3.3, 0.12), (u, 3.3, 0.0)], rad, col, 0.12, 10, lv=0)
        for v in (1.1, 1.9, 2.7):
            s.span((u - rad - 0.02, u + rad + 0.02), (v - 0.025, v + 0.025), (0.02, 0.15), "graphite")
    s.span((0.62, 0.98), (1.1, 1.7), (0.02, 0.11), "steel_deep", 0.012, lv=0)
    s.warn((0.67, 0.93), (1.56, 1.64), 0.11, 3)
    s.vent((0.68, 0.92), (1.16, 1.5), (0.104, 0.135), 3)
    s.vent((0.6, 1.0), (2.2, 2.85), (0.03, 0.08), 6)
    # gables at the front and the rear: three louvres between plates
    for n, d, x0 in (((0, 1), ZF, 1), ((0, -1), -ZB, -1)):
        t = wall(p, n, d)
        for x in (0.05, 1.15, 2.25):
            t.vent((x * x0 - 0.36, x * x0 + 0.36), (3.2, 3.68), (-0.006, 0.055), 5)
        for x in (0.6, 1.7):
            t.plate(cut_rect(x * x0 - 0.13, x * x0 + 0.13, 3.22, 3.66, 0.05), -0.01, 0.03, "steel_light", 0.005, lv=0)
            for v in (3.29, 3.59):
                t.screw((x * x0, v, 0.03), Z, 0.018)
        t.light(sorted((x0 * -0.3, x0 * 2.6)), (3.79, 3.815), 0.0, lv=1)
    # slope of the eaves on the outlet side: skylights
    n = Vector((ROOF - EAVE, 0.75, 0)).normalized()
    up = Vector((-0.75, ROOF - EAVE, 0)).normalized()
    e = Form(p, bone_frame((HX1, EAVE, 0), up.cross(n), up, n))
    for u0, u1 in ((-2.75, -1.85), (-1.4, -0.1), (0.1, 1.4), (1.85, 3.2)):
        e.plate(cut_rect(u0, u1, 0.22, 0.92, 0.08), -0.06, 0.03, "graphite_dark", 0.006, lv=1)
        for k in range(3):
            u = u0 + 0.1 + (u1 - u0 - 0.2) * (k + 0.5) / 3
            e.span((u - 0.012, u + 0.012), (0.3, 0.84), (0.02, 0.045), "glow_cyan" if k == 1 else "steel_mid")
    gate(r, p)
    outlet(r, p, 0, (3.54, 2.0), (1, 0), "Port_Out", FL)
    outlet(r, p, 1, (3.54, -2.0), (1, 0), "Port_Out_B", FL)
    outlet(r, p, 2, (0.0, -3.54), (0, -1), "Port_Out_C", FL)
    return p


def gate(r, p):
    """Opening to the apron: three segments that telescope upwards behind the lintel; in the dark behind it a beam grid and lumps."""
    G, H = GATE
    s = wall(p, (-1, 0), -HX0)                                # u = z
    # guides, light on the reveals, lintel
    for e in (-1, 1):
        s.span(sorted((e * (G + 0.01), e * (G - 0.1))), (FL - 0.01, H + 0.02), (-1.16, -0.75), "graphite", lv=1)
        f = wall(p, (0, -e), -G)                              # reveal of the opening, u along x
        f.light(sorted((e * 0.62, e * 0.66)), (0.6, 2.7), 0.0, lv=1)
        f.warn(sorted((e * 0.78, e * 1.12)), (0.4, 0.56), 0.0, 3)
    s.span((-G + 0.02, G - 0.02), (H - 0.06, EAVE - 0.03), (-0.06, 0.05), "safety", lv=1)
    # back wall of the bay with the transfer grid
    k = wall(p, (-1, 0), -0.25)
    for u in (-0.85, 0.0, 0.85):
        k.solid((u, 1.5, -0.01), Z, [(0.36, 0), (0.36, 0.06), (0.3, 0.085)], "graphite", 20, lv=1)
        k.solid((u, 1.5, 0.05), Z, [(0.24, 0), (0.24, 0.05), (0.16, 0.07)], "glow_cyan", 18, lv=1)
    for v in (0.62, 2.4):
        k.span((-1.38, 1.38), (v - 0.05, v + 0.05), (-0.01, 0.07), "steel_mid")
    rows = 3
    top, foot = H - 0.03, FL + 0.012
    h = (top - foot) / rows
    for i in range(rows):                                     # 0 = lowest and foremost
        w = -0.83 - i * 0.095
        y0, y1 = foot + i * h, foot + (i + 1) * h + (0.03 if i < rows - 1 else 0.0)
        g = move(r, f"Tor{i}", s.at((0, y0, w)), p, "Slide", Y, round((rows - i) * h - 0.14, 4), "working", "gate segment telescopes upwards while cargo moves", 3)
        q = Form(g, s.m)
        q.plate(cut_rect(-G + 0.12, G - 0.12, y0, y1, 0.02), w - 0.022, w + 0.018, "steel_light", 0.006, lv=2)
        for u in (-0.95, -0.32, 0.32, 0.95):
            q.span((u - 0.24, u + 0.24), (y0 + 0.28, y1 - 0.2), (w + 0.01, w + 0.032), "steel_mid", lv=0)
        q.span((-G + 0.16, G - 0.16), (y0 + 0.03, y0 + 0.1), (w - 0.01, w + 0.036), "safety" if i == 0 else "graphite", lv=1)
        if i == 0:
            q.warn((-G + 0.2, G - 0.2), (y0 + 0.13, y0 + 0.24), w + 0.018, 14)
        if i == 1:
            for u in (-0.95, -0.32, 0.32, 0.95):
                q.span((u - 0.16, u + 0.16), (y0 + 0.44, y0 + 0.52), (w + 0.02, w + 0.042), "glow_cyan", lv=1)


def face(r, p):
    """Front wall: service door, console, level marks, gauge."""
    f = wall(p, (0, 1), ZF)                                   # u = x
    # recess with service door
    u0, u1 = -1.02, -0.22
    f.frame((u0 - 0.07, u1 + 0.07), (FL - 0.01, 2.36), (-0.01, 0.07), 0.08, "graphite", 0.08, 0.008, lv=1)
    f.span((u0 + 0.0, u1 - 0.0), (FL + 0.05, 2.3), (-0.008, 0.02), "graphite_dark", lv=0)
    for k in range(4):
        f.span((u0 + 0.12, u1 - 0.12), (0.6 + k * 0.42, 0.82 + k * 0.42), (0.01, 0.035), "steel_mid")
        f.span((u0 + 0.18, u0 + 0.3), (0.68 + k * 0.42, 0.74 + k * 0.42), (0.028, 0.045), "glow_cyan" if k % 2 else "glow_amber")
    hinge = f.at((u0 + 0.03, 1.3, 0.1))
    d = move(r, "Wartungstuer", hinge, p, "Turn", Y, -100, "door", "service door swings open for a player nearby", 3)
    g = Form(d, f.m)
    g.plate(cut_rect(u0 + 0.045, u1 - 0.02, FL + 0.09, 2.26, 0.05), 0.08, 0.115, "steel_light", 0.006, lv=1)
    g.span((u0 + 0.2, u1 - 0.18), (1.62, 1.98), (0.105, 0.128), "graphite_dark")
    g.span((u0 + 0.24, u1 - 0.22), (1.66, 1.94), (0.12, 0.135), "screen")
    g.vent((u0 + 0.16, u1 - 0.14), (0.5, 0.9), (0.109, 0.14), 4)
    g.span((u1 - 0.12, u1 - 0.09), (1.15, 1.4), (0.105, 0.16), "safety")
    for v in (0.6, 1.95):
        g.tube((u0 + 0.03, v - 0.08, 0.1), (u0 + 0.03, v + 0.08, 0.1), 0.03, "chrome", 8)
    f.light((u0 + 0.1, u1 - 0.1), (2.46, 2.485), 0.0, lv=1)
    # behind the console: panel with level marks and conduits
    f.plate(cut_rect(0.02, 1.12, 0.5, 2.9, 0.09), -0.01, 0.035, "steel_light", 0.008, lv=1)
    level_marks(r, p, f.shift(CONSOLE_X, 2.5, 0.06), 3, depth=0.04)
    for k, u in enumerate((0.4, 0.55, 0.7)):
        f.hose([(u, 2.3, 0.02), (u, 2.2, 0.09), (u, 1.3, 0.09), (u, 0.8, 0.3), (u, 0.7, 0.55)], 0.026, ("hose", "safety", "hose")[k], 0.12, 6)
    # gauge
    c = 2.05
    g = f.shift(c, 0, 0)
    v0, v1, H = 0.52, 2.98, 0.4
    g.span((-H + 0.02, H - 0.02), (v0 + 0.02, v1 - 0.02), (-0.01, 0.03), "graphite_dark", lv=1)
    for e in (-1, 1):
        g.span(sorted((e * (H - 0.05), e * H)), (v0, v1), (-0.02, 0.2), "steel_deep", 0.008, lv=2)
        for k in range(9):
            g.span(sorted((e * 0.28, e * 0.335)), (0.607 + k * 0.28 - 0.007, 0.607 + k * 0.28 + 0.007), (0.022, 0.05), "hull" if k % 4 else "safety")
    for a, e in ((v0 - 0.07, v0 + 0.04), (v1 - 0.04, v1 + 0.07)):
        g.plate(cut_rect(-H - 0.03, H + 0.03, a, e, 0.03), -0.02, 0.225, "graphite", 0.01, lv=2)
    rollers(r, p, g, "Walze", 0, 8, 0.747, 0.28, 0.11, 0.22, w=0.17)
    f.plate(cut_rect(2.62, 3.3, 0.5, 2.9, 0.09), -0.01, 0.035, "steel_light", 0.008, lv=1)
    f.vent((2.72, 3.2), (0.7, 1.4), (0.03, 0.08), 6)
    # crate mark: what the building is for
    for w0, w1, k, col in ((0.028, 0.05, 1.0, "safety"), (0.04, 0.062, 0.72, "graphite_dark")):
        f.plate([(2.96 + 0.2 * k * math.cos(math.radians(60 * h + 30)), 2.2 + 0.2 * k * math.sin(math.radians(60 * h + 30))) for h in range(6)], w0, w1, col, lv=1)
    f.chevron((2.96, 2.2), 0.08, (0.05, 0.074), "glow_cyan")
    console(r, p, CONSOLE_X, CONSOLE_Z, FL, (0.55, 1.05, 3.92))
    # dial for the pilot
    s = wall(p, (-1, 0), -HX0)
    s.plate(cut_rect(1.94, 2.66, 1.95, 2.8, 0.1), -0.01, 0.05, "graphite_dark", 0.008, lv=1)
    dial(r, p, s.shift(2.3, 0, 0.056), 2.38, 0.27, hint="dial on the pad side: from empty over the top to full")
    b = pen(p)
    x, y, z = LAMP
    b.solid((x, FL - 0.01, z), Y, [(0.13, 0), (0.13, 0.045), (0.07, 0.075)], "graphite", 12, lv=1)
    b.tube((x, FL + 0.03, z), (x, y - 0.25, z), 0.042, "steel_light", 10, lv=2)
    b.shell((x, 1.3, z), Y, [(0.035, 0), (0.062, 0), (0.062, 0.06), (0.035, 0.06)], "safety", 10)
    lamp(r, p, LAMP)


# ------------------------------------------------------------------ roof
def roof(r, p):
    b = pen(p)
    x, z = DRUM
    b.shell((x, 0, z), Y, [(0.7, ROOF - 0.03), (1.32, ROOF - 0.03), (1.32, ROOF + 0.09), (0.7, ROOF + 0.09)], "graphite", 28, lv=1)
    b.solid((x, 0, z), Y, [(1.12, ROOF - 0.02), (1.12, 5.05), (0.9, DRUM_TOP), (0.3, DRUM_TOP + 0.03)], "steel_mid" if r.lod == 2 else "graphite", 24, lv=2)
    for y0, y1 in ((4.1, 4.5), (4.58, 4.98)):                  # plates of the drum
        for k in range(12):
            a = 30 * k + 15
            n = (math.sin(math.radians(a)), math.cos(math.radians(a)))
            f = Form(p, Matrix.Translation((x, 0, z)) @ wall(p, n, 1.12 * math.cos(math.radians(7.5))).m)
            f.span((-0.255, 0.255), (y0, y1), (-0.03, 0.03), "steel_light" if k % 2 else "steel_mid", lv=1)
    b.shell((x, 0, z), Y, [(1.08, 5.0), (1.2, 5.0), (1.2, 5.1), (1.05, 5.1)], "safety", 28, lv=2)
    b.shell((x, 0, z), Y, [(1.1, 4.52), (1.172, 4.52), (1.172, 4.56), (1.1, 4.56)], "glow_cyan", 28, lv=1)
    # intake
    b.shell((x, 0, z), Y, [(0.42, 5.29), (0.56, 5.29), (0.56, 5.5), (0.5, 5.56), (0.42, 5.56)], "steel_light", 24, lv=2)
    b.solid((x, 0, z), Y, [(0.44, 5.31), (0.44, 5.37), (0.3, 5.4)], "glow_cyan", 20, lv=1)
    ring = move(r, "Strahlring", (x, 5.42, z), p, "Spin", Y, 90, "working", "catcher ring of the intake turns while cargo moves", 1)
    g = pen(ring)
    g.shell((x, 0, z), Y, [(0.585, 5.4), (0.645, 5.4), (0.645, 5.45), (0.585, 5.45)], "graphite", 24, lv=1)
    for k in range(3):
        h = g.sub(Matrix.Translation((x, 0, z)) @ Matrix.Rotation(math.radians(120 * k), 4, 'Y'))
        h.box((0.615, 5.445, 0), (0.09, 0.07, 0.14), "safety", lv=1)
    for i, s in enumerate((-1, 1)):
        hinge = Vector((x, 5.585, z + s * 0.475))
        for e in (-1, 1):
            b.box((x + e * 0.27, 5.57, z + s * 0.475), (0.05, 0.07, 0.06), "graphite")
        c = move(r, f"Einlassklappe{i}", hinge, p, "Turn", (s, 0, 0), 100, "working", "flap of the intake stands up while cargo moves", 3)
        g = Form(c, bone_frame(hinge, X, (0, 0, -s), Vector(X).cross(Vector((0, 0, -s)))))
        up = 1 if (g.turn @ Vector(Z)).y > 0 else -1
        arc = [(-0.4, 0.05), (0.4, 0.05), (0.42, 0.25), (0.42, 0.465), (-0.42, 0.465), (-0.42, 0.25)]
        g.plate(arc, *sorted((up * -0.01, up * 0.016)), "steel_light", 0.004, lv=2)
        g.plate([(-0.24, 0.12), (0.24, 0.12), (0.28, 0.4), (-0.28, 0.4)], *sorted((up * 0.01, up * 0.032)), "safety", lv=1)
        g.tube((-0.225, 0, 0), (0.225, 0, 0), 0.016, "chrome", 8)
        for e in (-0.15, 0.15):
            g.span((e - 0.03, e + 0.03), (-0.012, 0.13), sorted((up * -0.004, up * 0.024)), "graphite")
    r.anchor("Port_In", (1.44, 6.4, 0), p)
    # exhaust fans, pipes, beacon, railing
    fan(r, p, "Luefter0", (0.35, ROOF, 2.2), 0.3, 0.3, 5, 260)
    fan(r, p, "Luefter1", (0.35, ROOF, -2.2), 0.3, 0.3, 5, -260)
    beacon(r, p, "Warnleuchte", (2.45, ROOF, 2.5))
    q = plan(p, ROOF)
    for zz in (-1.32, 1.32):
        q.span((1.3, 1.7), sorted((zz * 1.16, zz * 2.2)), (-0.01, 0.12), "steel_deep", 0.01, lv=1)
    b.hose([(2.2, ROOF - 0.02, -2.0), (2.2, ROOF + 0.12, -2.0), (2.2, ROOF + 0.12, -1.1), (1.95, ROOF + 0.12, -0.7)], 0.07, "steel_light", 0.12, 10)
    railing(p, [(-0.3, 2.82), (2.6, 2.82)], ROOF, 0.55, knee=False)
    railing(p, [(-0.3, -3.28), (1.8, -3.28)], ROOF, 0.55, knee=False)
    f = wall(p, (0, -1), -ZB)
    ladder(f.shift(-2.2, 0, 0), FL, 4.5, 0.27, (0.9, 2.0, 2.95), over=((4.62, 0.2), (4.6, 0.0), (ROOF - 0.01, -0.1)), gap=0.0)


# ------------------------------------------------------------------ apron, portal, boom
def portal(r):
    p = r.part("Portal")
    b = pen(p)
    x = HEAD_X
    for sz in (-1, 1):
        z = sz * 3.5
        b.girder((x, FL - 0.02, z), (x, 5.75, z), 0.28, 0.28, "steel_light", 0.24, 0.14, up=(1, 0, 0), lv=2)
        b.box((x, FL + 0.025, z), (0.44, 0.075, 0.44), "graphite", bevel=0.01, lv=1)
        for y in (0.62, 0.82, 1.02):
            b.box((x, y, z), (0.3, 0.09, 0.3), "hazard", lv=1)
        b.box((x, 5.55, z), (0.34, 0.36, 0.34), "safety", bevel=0.015, lv=2)
        b.strut((x, 4.6, sz * 3.42), (x, 5.45, sz * 2.6), 0.12, 0.12, "safety", up=(1, 0, 0), lv=1)
        # stay to the hall
        b.girder((x + 0.08, 5.48, sz * 2.3), (-0.35, 3.98, sz * 2.3), 0.14, 0.12, "steel_mid", 0.3, 0.2, lv=1)
        b.box((-0.4, ROOF + 0.02, sz * 2.3), (0.3, 0.1, 0.26), "graphite", bevel=0.01, lv=1)
        f = wall(p, (-1, 0), -x + 0.14)
        f.light((sz * 3.5 - 0.02, sz * 3.5 + 0.02), (1.4, 4.4), 0.0, lv=1)
    b.girder((x, 5.55, -3.36), (x, 5.55, 3.36), 0.3, 0.26, "steel_light", 0.24, 0.14, up=(0, 1, 0), lv=2)
    f = wall(p, (-1, 0), -x + 0.03)
    f.span((-0.75, 0.75), (5.47, 5.63), (-0.02, 0.12), "graphite_dark", 0.008, lv=1)
    for k in range(5):
        f.chevron((-0.52 + k * 0.26, 5.55), 0.075, (0.11, 0.135), "glow_cyan" if k == 2 else "hazard", down=True, lv=0)
    # housing of the boom
    c = BOOM_Y
    b.box((-1.5, c + 0.33, 0), (3.0, 0.05, 0.84), "steel_mid", lv=1)
    m = Form(p, bone_frame((0, c, 0), Z, Y, (-1, 0, 0)))                   # w = -x
    m.band(cut_rect(-0.42, 0.42, -0.34, 0.34, 0.08), cut_rect(-0.34, 0.34, -0.26, 0.26, 0.04), 0.05, 2.95, "steel_mid", lv=2)
    for w in (0.08, 1.0, 1.95, 2.87):
        m.band(cut_rect(-0.47, 0.47, -0.39, 0.39, 0.1), cut_rect(-0.39, 0.39, -0.31, 0.31, 0.06), w, w + 0.1, "safety" if w > 2 else "graphite", lv=1)
    for s in (-1, 1):
        f = wall(p, (0, s), 0.42)
        for k in (0.55, 1.52, 2.45):
            u = k * -s                                                     # u = x on the front, -x on the rear
            f.plate(cut_rect(u - 0.33, u + 0.33, c - 0.17, c + 0.17, 0.05), -0.01, 0.022, "steel_light", 0.005, lv=0)
        # hangers to the beam and pedestal on the hall
        b.box((-2.6, c + 0.0, s * 0.45), (0.14, 0.3, 0.1), "graphite", lv=1)
        b.strut((-2.6, c + 0.12, s * 0.45), (x + 0.1, 5.5, s * 0.45), 0.07, 0.08, "graphite", lv=1)
        b.box((-0.35, (ROOF + c - 0.3) / 2, s * 0.26), (0.5, c - 0.3 - ROOF + 0.05, 0.14), "graphite", bevel=0.01, lv=2)
    b.box((-0.35, ROOF + 0.02, 0), (0.7, 0.08, 0.9), "steel_deep", bevel=0.008, lv=1)
    b.box((0.0, c, 0), (0.14, 0.62, 0.76), "graphite", bevel=0.02, lv=1)
    boom(r, p)
    return p


def boom(r, p):
    c = BOOM_Y
    def tube(part, half_w, half_h, t, w0, w1, color, lv=2):
        m = Form(part, bone_frame((0, c, 0), Z, Y, (-1, 0, 0)))
        m.band(cut_rect(-half_w, half_w, -half_h, half_h, 0.04), cut_rect(-half_w + t, half_w - t, -half_h + t, half_h - t, 0.02), w0, w1, color, lv=lv)
        return m
    a = move(r, "Ausleger0", (-2.9, c, 0), p, "Slide", (-1, 0, 0), 0.85, "working", "first stage of the boom reaches out over the vehicle", 2)
    m = tube(a, 0.32, 0.24, 0.05, 0.9, 3.08, "steel_light")
    m.band(cut_rect(-0.345, 0.345, -0.27, 0.27, 0.05), cut_rect(-0.29, 0.29, -0.21, 0.21, 0.03), 2.99, 3.06, "safety", lv=1)
    d = move(r, "Ausleger1", (-3.0, c, 0), a, "Slide", (-1, 0, 0), 0.85, "working", "second stage of the boom", 2)
    m = tube(d, 0.25, 0.17, 0.05, 1.1, 3.22, "steel_mid")
    q = pen(d)
    q.box((-3.27, c, 0), (0.12, 0.44, 0.64), "graphite", bevel=0.015, lv=2)
    for s in (-1, 1):                                                      # fork that carries the head
        q.box((-3.6, c - 0.06, s * 0.27), (0.6, 0.2, 0.06), "graphite", bevel=0.01, lv=2)
        q.solid((HEAD_X, c - 0.06, s * 0.3 - (0.0 if s > 0 else 0.035)), Z, [(0.08, 0), (0.08, 0.035)], "safety", 12, lv=1)
    h = move(r, "Strahlkopf", (HEAD_X, c - 0.06, 0), d, "Turn", Z, 32, "swing", "emitter head swings across the hold of the vehicle", 1)
    y = c - 0.06
    g = pen(h)
    g.tube((HEAD_X, y, -0.245), (HEAD_X, y, 0.245), 0.05, "chrome", 12, lv=1)
    g.solid((HEAD_X, y + 0.18, 0), (0, -1, 0), [(0.12, 0), (0.17, 0.03), (0.17, 0.2), (0.215, 0.3), (0.215, 0.36), (0.18, 0.36)], "steel_light", 20, lv=2)
    g.shell((HEAD_X, y + 0.18, 0), (0, -1, 0), [(0.2, 0.29), (0.235, 0.29), (0.235, 0.34), (0.2, 0.34)], "safety", 20, lv=1)
    g.solid((HEAD_X, y + 0.18, 0), (0, -1, 0), [(0.15, 0.34), (0.15, 0.385), (0.08, 0.41)], "glow_cyan", 16, lv=1)
    for k in range(3):
        an = math.radians(120 * k + 90)
        g.box((HEAD_X + 0.175 * math.cos(an), y + 0.06, 0.175 * math.sin(an)), (0.05, 0.14, 0.05), "graphite")


def apron(r, p):
    """Guide rollers, docking buffers, signal mast, bollards."""
    b = pen(p)
    q = plan(p, FL)
    q.plate(cut_rect(-3.7, -1.35, -1.45, 1.45, 0.12), -0.008, 0.014, "steel_mid", 0.004, lv=1)
    for k in range(3):                                                     # arrows towards the gate
        f = q.sub(Matrix.Translation((-2.0 - k * 0.6, 0, 0)) @ Matrix.Rotation(math.radians(-90), 4, 'Z'))
        f.chevron((0, 0), 0.42, (0.006, 0.024), "hazard", lv=1)
    for i, s in enumerate((-1, 1)):
        z = s * 1.95
        for e in (-1, 1):
            b.box((-2.55, FL + 0.05, z + e * 0.2), (2.5, 0.14, 0.06), "graphite", bevel=0.01, lv=1)
        for x in (-3.8, -1.3):
            b.box((x, FL + 0.07, z), (0.1, 0.24, 0.48), "steel_deep", bevel=0.012, lv=1)
        w = move(r, f"Leitwalze{i}", (-2.55, FL + 0.16, z), p, "Spin", X, 150 , "power", "guide roller: its spiral of light runs towards the pad", 1)
        g = pen(w)
        g.tube((-3.755, FL + 0.16, z), (-1.345, FL + 0.16, z), 0.075, "graphite_dark", 12, chamfer=0, lv=1)
        n = (40, 12, 0)[r.lod]
        if n:                                                               # two strands of light wound round the roller
            for k0 in (0, math.pi):
                secs = []
                for k in range(n + 1):
                    t = k / n
                    a = k0 + 2 * math.pi * 2.5 * t
                    x = -3.7 + 2.3 * t
                    ring = []
                    for rad, dx in ((0.06, -0.075), (0.09, -0.07), (0.09, 0.07), (0.06, 0.075)):
                        ring.append((x + dx, FL + 0.16 + rad * math.cos(a), z + rad * math.sin(a)))
                    secs.append(ring)
                g.loft(secs, "glow_cyan", lv=1)
    for i, s in enumerate((-1, 1)):                                         # docking buffers at the edge of the pad
        z = s * 2.75
        b.box((-3.55, FL + 0.32, z), (0.4, 0.66, 0.46), "graphite", bevel=0.02, lv=2)
        b.box((-3.55, FL + 0.665, z), (0.44, 0.06, 0.5), "safety", bevel=0.01, lv=1)
        for e in (-1, 1):
            b.shell((-3.76, FL + 0.42, z + e * 0.12), X, [(0.03, 0), (0.055, 0), (0.055, 0.05), (0.03, 0.05)], "steel_light", 12, lv=1)
        c = move(r, f"Prallpuffer{i}", (-3.8, FL + 0.42, z), p, "Slide", (-1, 0, 0), 0.12, "working", "docking buffer comes out towards the vehicle", 3)
        g = pen(c)
        g.box((-3.85, FL + 0.42, z), (0.09, 0.34, 0.44), "hose", bevel=0.02, lv=2)
        for e in (-1, 1):
            g.tube((-3.83, FL + 0.42, z + e * 0.12), (-3.5, FL + 0.42, z + e * 0.12), 0.022, "chrome", 8)
        f = wall(c, (-1, 0), 3.895)
        f.span((z - 0.16, z + 0.16), (FL + 0.4, FL + 0.44), (-0.01, 0.012), "hazard")
    mast(r, p)


def mast(r, p):
    """Two signal rollers one above the other on the front leg of the portal, seen from the pad."""
    x, z = HEAD_X, 3.5
    b = pen(p)
    zz = 3.5 - 0.42
    b.box((x, 2.75, zz + 0.2), (0.12, 0.16, 0.3), "graphite", lv=1)
    b.box((x + 0.12, 2.75, zz), (0.06, 1.02, 0.3), "graphite", bevel=0.01, lv=1)
    for y in (2.27, 2.75, 3.23):
        b.box((x, y, zz), (0.26, 0.05, 0.34), "graphite", bevel=0.008, lv=1)
    b.box((x - 0.02, 3.29, zz), (0.36, 0.05, 0.4), "safety", bevel=0.01, lv=1)
    for i, y in enumerate((2.99, 2.51)):
        w = move(r, f"Signalwalze{i}", (x - 0.03, y, zz), p, "Turn", Y, 180, "working", "signal: red = wait, green = cargo moves", 3)
        n = (8, 5, 3)[r.lod]
        g = Form(w, Matrix.Translation((x - 0.03, 0, zz)) @ PLAN)
        for col, a0, e in (("glow_red", 90, -0.0015), ("glow_green", -90, 0.0015)):
            g.plate([(e + 0.1 * math.cos(math.radians(a0 + 180 * k / n)), 0.1 * math.sin(math.radians(a0 + 180 * k / n))) for k in range(n + 1)], y - 0.19, y + 0.19, col, lv=2)
        for e in (-1, 1):
            g.solid((0, 0, y + e * 0.175), (0, 0, e), [(0.12, 0), (0.12, 0.02), (0.03, 0.026)], "steel_mid", 14)


# ------------------------------------------------------------------ build
def build(r):
    p = hall(r)
    face(r, p)
    roof(r, p)
    portal(r)
    apron(r, p)
    colliders(r)


def colliders(r):
    r.collider("Boden", (0, FL / 2, 0), (7.9, FL, 7.9))
    r.collider("HalleV", (1.15, 2.1, 2.29), (4.8, 3.76, 1.5))
    r.collider("HalleH", (1.15, 2.1, -2.5), (4.8, 3.76, 1.98))
    r.collider("HalleM", (1.88, 2.1, 0), (3.34, 3.76, 3.2))
    r.collider("Tor", (-0.26, 1.6, 0), (0.56, 2.7, 3.2))
    r.collider("Torsturz", (-0.45, 3.45, 0), (1.4, 1.0, 3.2))
    r.collider("Puffer", (1.44, 4.6, 0), (2.4, 1.4, 2.4))
    r.collider("BeinH", (HEAD_X, 2.95, -3.5), (0.34, 5.5, 0.34))
    r.collider("BeinV", (HEAD_X, 2.95, 3.5), (0.34, 5.5, 0.34))
    r.collider("Traeger", (HEAD_X, 5.55, 0), (0.34, 0.36, 7.3))
    r.collider("Ausleger", (-1.5, BOOM_Y, 0), (3.1, 0.8, 0.96))
    r.collider("LeitlichtH", (-2.55, 0.36, -1.95), (2.6, 0.26, 0.48))
    r.collider("LeitlichtV", (-2.55, 0.36, 1.95), (2.6, 0.26, 0.48))
    r.collider("PrallpufferH", (-3.63, 0.58, -2.75), (0.54, 0.72, 0.5))
    r.collider("PrallpufferV", (-3.63, 0.58, 2.75), (0.54, 0.72, 0.5))
    r.collider("AuslassA", (3.78, 1.07, 2.0), (0.52, 1.66, 0.84))
    r.collider("AuslassB", (3.78, 1.07, -2.0), (0.52, 1.66, 0.84))
    r.collider("AuslassC", (0.0, 1.07, -3.78), (0.84, 1.66, 0.52))
    r.collider("Rohre", (1.27, 1.95, -3.58), (0.56, 2.8, 0.24))
    r.collider("Kasten", (-0.8, 1.4, -3.56), (0.42, 0.7, 0.16))
    r.collider("Leiter", (2.2, 2.4, -3.68), (0.56, 4.4, 0.3))
    r.collider("Pult", (CONSOLE_X, 0.75, 3.5), (0.9, 1.0, 0.8))
    r.collider("Pultdeckel", (CONSOLE_X, 1.3, 3.51), (0.86, 0.24, 0.14))
    r.collider("Fuellstand", (2.05, 1.75, 3.1), (0.86, 2.6, 0.26))
    r.collider("Tuer", (-0.62, 1.3, 3.05), (0.94, 2.1, 0.2))
    r.collider("Lampe", (LAMP[0], 1.2, LAMP[2]), (0.34, 2.0, 0.34))
