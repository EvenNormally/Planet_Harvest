"""g17 Grosslager (Building_GreatStore): 4 x 4 cells (8 x 8 m), 7.5 m tall, stores SEVERAL materials with four outlets (LOGISTIKNETZ).

Unity space, metres, +z = front (console, status lamp, display), outlets A..D: A (+x, front), B (-x, front), C (+x, rear), D (-x, rear).

Silhouette   four square bunkers with bevelled edges stand on heavy plinths round a cross shaped aisle; an overhead crane on two rails
             rides above their roofs, spanned by an orange portal that carries the intake crown in the middle.
Materials    bunkers in bare steel between dark corner posts, crane and portal: light steel with orange, plinths cast iron,
             cyan = operating light, every bay wears the colour of its outlet (stripe, lamp, sign).
Function     beams throw the lumps into the crown; the crane picks them up and drops them into the open hatch of a bay; each bay feeds the
             outlet at its foot. Every bay has its own gauge of rollers; they fill one bay after the other, A to D.

Moving parts (signal of BuildingRig)
  Fill    Walze0..27 gauge rollers, 7 per bay, bay after bay (delay 1); Zeiger big dial on the front; Laufkatze trolley: over the
          bays B/D while the store is nearly empty, over A/C when it is nearly full
  Reach   Kranbruecke crane bridge travels between the front and the rear bays while the store works
  Work    Bunkerdeckel0..3 roof hatches slide open; Greifrohr telescopic tube of the trolley sinks towards the hatch;
          Auslassschieber0..3 shutters; Linse0..3 lens rings; Einlassring intake ring; Warnleuchte beacon on the portal; Kranlicht on the crane
  Power   Luefter0/1 big fans in the aisle walls
  Door    Pultklappe cover of the console; Wartungstuer service door in the rear plinth

Rest pose = empty, idle, closed.
"""
import math

from mathutils import Matrix, Vector

from g16_formen import (OUTLET, Form, X, Y, Z, back, beacon, bone_frame, console, cut_rect, dial, front, ladder, lamp, level_marks, move, outlet, pen,
                        pipe, plan, plinth, railing, rollers, wall)

NAME = "Building_GreatStore"
DESCRIPTION = ("Grosslager 8 x 8 m, 7.5 m hoch, fuer mehrere Materialien: vier Bunker auf schweren Sockeln um einen kreuzfoermigen Gang, darueber "
               "ein Laufkran auf zwei Schienen und ein orangefarbenes Portal mit der Einlasskrone (Port_In); je Bunker eine Dachluke, eine "
               "Fuellanzeige aus Leuchtwalzen und ein Auslass A..D (Port_Out, Port_Out_B..D), vorn Pult und Rundanzeige. Bewegte Teile siehe moving.")
SIZE = 8.0
FOOTPRINT = (8.0, 8.0)
HEIGHT = 7.5
LEVELS = 2
PARTS = ("Sockel", "Bunker", "Portal")
ANCHORS = ("Port_In", "Port_Out_B", "Port_Out_C", "Port_Out_D")
AO_REACH = 0.5
BUDGET = (71000, 24800, 5680)

FL = 0.2
C = 1.95                           # centres of the bays
B0, B1 = 0.62, 3.28                # inner and outer face of the bays
P0, P1 = 0.56, 3.5                 # plinths
PT = 1.5                           # plinth top
ROOF = 5.6
RAIL_X = 3.56
RAIL = 6.22                        # top of the crane rails
LEG_X = 3.82                       # portal
BAYS = ((1, 1, "Port_Out"), (-1, 1, "Port_Out_B"), (1, -1, "Port_Out_C"), (-1, -1, "Port_Out_D"))
LAMP = (-3.3, 2.25, 3.62)
CONSOLE_Z = 3.95
PER_BAY = 7

CLEAR = tuple((f"beam to {port}", (4.04 if sx > 0 else -4.6, 0.8, sz * 2 - 0.2), (4.6 if sx > 0 else -4.04, 1.2, sz * 2 + 0.2), ())
              for sx, sz, port in BAYS) + (
    ("beam to Port_In", (-0.4, 7.25, -0.4), (0.4, 8.2, 0.4), ()),
    ("player at the console", (-0.6, FL + 0.05, 4.04), (0.6, 2.1, 4.6), ()),
)
VIEWS = (
    ("vorne", (-10.6, 7.6, 13.2), (0.0, 3.4, 0.2), 40, (-1.6, 0, 4.6, 200)),
    ("hinten", (11.4, 8.4, -12.2), (0.0, 3.4, 0.0), 40, (2.6, 0, -4.6, 30)),
    ("oben", (-5.4, 16.0, 8.6), (0.0, 5.0, 0.0), 40, None),
    ("auslass", (10.6, 3.2, 4.6), (1.8, 2.4, 0.0), 42, (4.6, 0, -0.8, 260)),
    ("pult", (2.4, 2.8, 8.6), (0.0, 2.2, 3.0), 44, None),
)
WORK_VIEWS = (
    ("vorne", (-10.6, 7.6, 13.2), (0.0, 3.4, 0.2), 40, None),
    ("oben", (-4.4, 11.4, 6.4), (0.0, 6.0, 0.0), 42, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.9, "fill": 0.7}
WORK_SECONDS = 0.35

AUDIT_GROUPS = (
    {"name": "Kran in allen Ecken", "poses": tuple(
        dict(name=f"swing {s} fill {f}", signals={"power": 1, "working": 1, "door": 1, "swing": s, "fill": f}, seconds=0.4 + f)
        for s in (-1, -0.5, 0, 0.5, 1) for f in (0.0, 0.5, 1.0))},
)


def bay(part, i, n):
    """Upright plane on the outer wall of bay i with the normal n ("z" front/rear, "x" side): u from the middle of the bay, v up, w out."""
    sx, sz, _ = BAYS[i]
    v = (0, sz) if n == "z" else (sx, 0)
    t = Vector((0, 1, 0)).cross(Vector((v[0], 0, v[1])))
    o = Vector((sx * C, 0, sz * C))
    return wall(part, v, B1, along=o.dot(t)), (1 if Vector((sx, 0, sz)).dot(t) > 0 else -1)


# ------------------------------------------------------------------ plinths and aisle
def base(r):
    p = r.part("Sockel")
    q = plan(p)
    plinth(r, p, 3.95, 3.95, FL, 0.55, tread=((-0.5, 0.5, 3.5, 3.85), (0.7, 1.5, 3.58, 3.86), (-1.5, -0.7, 3.58, 3.86), (-0.5, 0.5, -3.86, -3.5)))
    b = pen(p)
    for i, (sx, sz, port) in enumerate(BAYS):
        xs, zs = sorted((sx * P0, sx * P1)), sorted((sz * P0, sz * P1))
        q.plate(cut_rect(*xs, *zs, 0.3), FL - 0.01, PT, "graphite", 0.03, lv=2)
        q.plate(cut_rect(xs[0] - 0.035, xs[1] + 0.035, zs[0] - 0.035, zs[1] + 0.035, 0.31), FL - 0.006, FL + 0.16, "steel_deep", 0.012, lv=1)
        q.plate(cut_rect(xs[0] - 0.03, xs[1] + 0.03, zs[0] - 0.03, zs[1] + 0.03, 0.31), PT - 0.16, PT - 0.045, "safety", 0.01, lv=2)
        f, s = bay(p, i, "z")
        f = f.shift(0, 0, P1 - B1)
        # front of the plinth: louvre, flap, warning stripes, light in the colour of the outlet
        f.vent((-0.95, -0.15), (0.52, 1.12), (-0.006, 0.045), 6, lv=0)
        f.plate(cut_rect(0.05, 0.95, 0.5, 1.14, 0.07), -0.01, 0.026, "steel_mid", 0.007, lv=1)
        for u in (0.13, 0.87):
            for v in (0.58, 1.06):
                f.screw((u, v, 0.026), Z, 0.018)
        f.span((0.43, 0.57), (0.79, 0.85), (0.02, 0.055), "graphite", 0.006)
        f.light((-0.95, 0.95), (1.21, 1.235), 0.0, OUTLET[i], lv=1)
        # side of the plinth beside the outlet
        f, s = bay(p, i, "x")
        f = f.shift(0, 0, P1 - B1)
        for e in (-1, 1):
            f.plate(cut_rect(*sorted((e * 0.48, e * 1.04)), 0.48, 1.18, 0.06), -0.01, 0.026, "steel_mid", 0.007, lv=1)
            f.span(sorted((e * 0.58, e * 0.94)), (0.66, 0.69), (0.02, 0.04), "graphite")
            f.span(sorted((e * 0.58, e * 0.94)), (0.76, 0.79), (0.02, 0.04), "graphite")
        outlet(r, p, i, (sx * 3.54, sz * 2), (sx, 0), port, FL)
    # walls that close the aisle at the front and the rear
    for s in (-1, 1):
        f = wall(p, (0, s), 2.9)
        f.span((-0.66, 0.66), (FL - 0.02, ROOF - 0.02), (-0.12, 0.0), "graphite", lv=2)
        for e in (-1, 1):
            f.span(sorted((e * 0.5, e * 0.56)), (FL + 0.02, ROOF - 0.06), (-0.02, 0.06), "steel_mid", lv=1)
        # the big fan
        name = f"Luefter{0 if s > 0 else 1}"
        y, R = 4.72, 0.35
        f.plate(cut_rect(-0.47, 0.47, y - 0.47, y + 0.47, 0.14), -0.02, 0.05, "steel_mid", 0.012, lv=1)
        f.shell((0, y, 0.04), Z, [(R, 0), (R + 0.06, 0), (R + 0.06, 0.13), (R + 0.03, 0.17), (R, 0.17)], "safety", 24, lv=1)
        f.solid((0, y, 0.045), Z, [(R + 0.015, 0), (R + 0.015, 0.02)], "graphite_dark", 20, lv=1)
        f.tube((0, y, 0.05), (0, y, 0.1), 0.04, "graphite", 8)
        for k in range(3):
            g = f.sub(Matrix.Translation((0, y, 0)) @ Matrix.Rotation(math.radians(60 * k + 10), 4, 'Z'))
            g.span((-R - 0.012, R + 0.012), (-0.009, 0.009), (0.178 + k * 0.004, 0.193 + k * 0.004), "graphite")
        rot = move(r, name, f.at((0, y, 0.12)), p, "Spin", (0, 0, s), 260, "power", "big fan in the wall of the aisle", 1)
        g = Form(rot, f.m)
        g.solid((0, y, 0.09), Z, [(0.08, 0), (0.08, 0.04), (0.04, 0.062)], "safety", 12, lv=1)
        for k in range(6):
            h = g.sub(Matrix.Translation((0, y, 0.115)) @ Matrix.Rotation(math.radians(60 * k), 4, 'Z') @ Matrix.Translation((0.19, 0, 0)))
            h.box((0, 0, 0), (0.26, 0.13, 0.01), "steel_light", rot=(22, 0, 0), lv=1)
        f.screws((0, y, 0.05), Z, 0.44, 8, 0.013, phase=0.5)
    return p


def display(r, p):
    """Front wall of the aisle above the console: dial, plan of the four bays, cables to the console."""
    f = wall(p, (0, 1), 2.9)
    f.plate(cut_rect(-0.47, 0.47, 2.92, 3.86, 0.12), -0.02, 0.05, "steel_deep", 0.012, lv=1)
    dial(r, p, f.shift(0, 0, 0.056), 3.39, 0.34, hint="big dial above the console: from empty over the top to full")
    f.plate(cut_rect(-0.42, 0.42, 2.0, 2.76, 0.08), -0.02, 0.04, "graphite_dark", 0.008, lv=1)
    for i, (sx, sz, _) in enumerate(BAYS):
        u, v = sx * 0.19, 2.38 - sz * 0.17                  # plan of the store, the front below
        f.frame((u - 0.15, u + 0.15), (v - 0.135, v + 0.135), (0.03, 0.062), 0.022, "steel_light", 0.03, lv=0)
        f.plate(cut_rect(u - 0.1, u + 0.1, v - 0.085, v + 0.085, 0.02), 0.034, 0.052, OUTLET[i], lv=1)
    for k, u in enumerate((-0.3, -0.24, 0.3)):
        f.hose([(u, 2.03, 0.02), (u, 1.94, 0.09), (u, 1.45, 0.09), (u * 0.9, 1.0, 0.16), (u * 0.8, 0.6, 0.45), (u * 0.8, 0.5, 0.75)], 0.024, ("hose", "safety", "hose")[k], 0.12, 6)


def service(r, p):
    """Door in the rear plinth of bay C with the switch gear behind it."""
    f = wall(p, (0, -1), P1)
    u0 = -C + 0.5                                             # on the flap of bay C (u = -x)
    f.span((u0 - 0.42, u0 + 0.42), (0.28 + 0.2, 1.16), (0.018, 0.034), "graphite_dark", lv=1)
    for i in range(5):
        for j in range(2):
            u, v = u0 - 0.28 + i * 0.14, 0.64 + j * 0.27
            f.span((u - 0.045, u + 0.045), (v - 0.07, v + 0.07), (0.028, 0.05), ("steel_light", "safety", "steel_light", "graphite", "steel_light")[(i + j) % 5])
            f.span((u - 0.012, u + 0.012), (v + 0.02, v + 0.045), (0.045, 0.057), "glow_cyan" if (i * j) % 3 != 1 else "glow_amber")
    hinge = f.at((u0 - 0.43, 0.82, 0.09))
    d = move(r, "Wartungstuer", hinge, p, "Turn", Y, -105, "door", "service door swings open for a player nearby", 3)
    g = Form(d, f.m)
    g.plate(cut_rect(u0 - 0.41, u0 + 0.43, 0.49, 1.15, 0.06), 0.07, 0.1, "steel_light", 0.006, lv=1)
    g.vent((u0 - 0.24, u0 + 0.26), (0.56, 0.78), (0.094, 0.125), 3)
    g.warn((u0 - 0.24, u0 + 0.26), (0.99, 1.07), 0.1, 6)
    g.span((u0 + 0.33, u0 + 0.36), (0.74, 0.92), (0.09, 0.135), "safety")
    for v in (0.62, 1.02):
        g.tube((u0 - 0.43, v - 0.05, 0.09), (u0 - 0.43, v + 0.05, 0.09), 0.028, "chrome", 8)


# ------------------------------------------------------------------ bays
def bunkers(r):
    p = r.part("Bunker")
    q = plan(p)
    b = pen(p)
    for i, (sx, sz, _) in enumerate(BAYS):
        xs, zs = sorted((sx * B0, sx * B1)), sorted((sz * B0, sz * B1))
        q.plate(cut_rect(*xs, *zs, 0.26), PT - 0.02, ROOF, "steel_mid" if r.lod == 2 else "graphite", 0.02, lv=2)
        q.plate(cut_rect(xs[0] - 0.05, xs[1] + 0.05, zs[0] - 0.05, zs[1] + 0.05, 0.28), ROOF - 0.2, ROOF - 0.07, "safety", 0.01, lv=2)
        q.plate(cut_rect(xs[0] - 0.045, xs[1] + 0.045, zs[0] - 0.045, zs[1] + 0.045, 0.28), PT + 0.05, PT + 0.16, "steel_deep", 0.01, lv=1)
        # bevelled outer edge: plate with rungs of light
        n = Vector((sx, 0, sz)).normalized()
        d = Vector((sx * B1, 0, sz * B1)).dot(n) - 0.26 * 0.7071
        f = wall(p, (n.x, n.z), d)
        f.span((-0.13, 0.13), (1.8, 5.26), (-0.01, 0.045), "steel_deep", lv=1)
        for v in (2.35, 3.5, 4.65):
            f.span((-0.07, 0.07), (v, v + 0.02), (0.035, 0.057), "glow_cyan", lv=1)
        face(r, p, i)
        flank(p, i)
        roof(r, p, i)
    # aisle: roof plates between the bays, open cross ribs
    q.plate(cut_rect(-0.66, 0.66, -3.02, 3.02, 0.02), ROOF - 0.055, ROOF - 0.012, "steel_deep", lv=2)
    for s in (-1, 1):
        q.plate(cut_rect(*sorted((s * 0.64, s * 3.2)), -0.66, 0.66, 0.02), ROOF - 0.05, ROOF - 0.018, "steel_deep", lv=2)
        for y in (2.2, 3.55, 4.75):                           # tie beams across the side aisles
            b.box((s * 2.9, y, 0), (0.14, 0.16, 1.3), "steel_deep", lv=1)
        f = wall(p, (s, 0), 2.6)
        f.span((-0.66, 0.66), (FL - 0.02, ROOF - 0.03), (-0.1, 0.0), "graphite_dark", lv=2)
        for k, u in enumerate((-0.36, -0.12, 0.16)):          # risers in the side aisles
            rad = (0.09, 0.09, 0.05)[k]
            f.tube((u, FL - 0.02, 0.12), (u, ROOF - 0.03, 0.12), rad, ("steel_light", "steel_light", "safety")[k], 12, chamfer=0, lv=1)
            for v in (1.7, 3.0, 4.2):
                f.span((u - rad - 0.025, u + rad + 0.025), (v - 0.03, v + 0.03), (-0.01, 0.15), "graphite")
        f.light((0.34, 0.37), (1.8, 5.1), 0.0, lv=1)
    for sx in (-1, 1):                                        # louvres and seams of the aisle roof
        t = plan(p).shift(sx * 1.55, 0, ROOF - 0.018)
        t.vent((-0.5, 0.5), (-0.32, 0.32), (-0.006, 0.06), 7)
        for u in (-0.75, 0.75):
            t.span((u - 0.012, u + 0.012), (-0.6, 0.6), (-0.008, 0.018), "steel_light")
        t = plan(p).shift(0, sx * 1.75, ROOF - 0.012)
        t.plate(cut_rect(-0.42, 0.42, -0.62, 0.62, 0.08), -0.006, 0.016, "steel_mid", 0.004, lv=1)
        for u in (-0.34, 0.34):
            for v in (-0.54, 0.54):
                t.screw((u, v, 0.016), Z, 0.018)
        t.span((-0.07, 0.07), (-0.02, 0.02), (0.01, 0.045), "safety")
    # what stands between the bays on the roof: bowl under the crown
    b.solid((0, ROOF - 0.03, 0), Y, [(0.5, 0), (0.5, 0.05), (0.44, 0.09)], "graphite", 24, lv=1)
    b.shell((0, ROOF, 0), Y, [(0.34, 0.03), (0.4, 0.03), (0.46, 0.2), (0.4, 0.2)], "steel_light", 24, lv=1)
    b.solid((0, ROOF, 0), Y, [(0.3, 0.05), (0.3, 0.075), (0.2, 0.09)], "glow_cyan", 20, lv=1)
    railing(p, [(-3.1, 3.12), (-0.75, 3.12)], ROOF, 0.5, knee=False)
    railing(p, [(0.75, 3.12), (3.1, 3.12)], ROOF, 0.5, knee=False)
    railing(p, [(-3.1, -3.12), (-0.5, -3.12)], ROOF, 0.5, knee=False)
    railing(p, [(0.5, -3.12), (3.1, -3.12)], ROOF, 0.5, knee=False)
    # ladder at the rear
    f = wall(p, (0, -1), 2.9)
    w = 3.68 - 2.9
    ladder(f, FL, 5.5, w, (1.6, 3.0), over=((6.35, w), (6.42, w - 0.25), (6.3, w - 0.4), (ROOF - 0.04, w - 0.42)))
    ladder_cage(f, w)
    return p


def ladder_cage(f, w):
    for v in (2.7, 3.5, 4.3, 5.1, 5.9):
        pts = [(0.21, v, w)] + [(0.27 * math.cos(math.radians(a)), v, w + 0.03 + 0.24 * math.sin(math.radians(a))) for a in range(0, 181, 30)] + [(-0.21, v, w)]
        f.hose(pts, 0.013, "graphite", 0.05, 5)
    for a in (45, 90, 135):
        c, s = 0.268 * math.cos(math.radians(a)), w + 0.03 + 0.236 * math.sin(math.radians(a))
        f.tube((c, 2.66, s), (c, 5.95, s), 0.012, "graphite", 5, chamfer=0)


def face(r, p, i):
    """Front or rear wall of a bay: gauge cassette with seven rollers, panels, sign of the bay."""
    f, s = bay(p, i, "z")
    # gauge towards the aisle, panels towards the corner (s = side of the outer corner)
    c = -s * 0.62
    g = f.shift(c, 0, 0)
    v0, v1 = 1.95, 5.16
    H = 0.4
    g.span((-H + 0.02, H - 0.02), (v0 + 0.02, v1 - 0.02), (-0.01, 0.03), "graphite_dark", lv=1)
    for e in (-1, 1):
        g.span(sorted((e * (H - 0.05), e * H)), (v0, v1), (-0.02, 0.235), "steel_light", 0.008, lv=2)
        g.span(sorted((e * (H - 0.012), e * (H + 0.012))), (v0 + 0.2, v1 - 0.2), (0.14, 0.17), OUTLET[i], lv=1)
        for k in range(PER_BAY + 1):
            v = 2.13 + k * 0.42
            g.span(sorted((e * 0.305, e * 0.36)), (v - 0.008, v + 0.008), (0.022, 0.05), "hull" if k % 7 else "safety")
    for a, e in ((v0 - 0.08, v0 + 0.05), (v1 - 0.05, v1 + 0.08)):
        g.plate(cut_rect(-H - 0.03, H + 0.03, a, e, 0.03), -0.02, 0.26, "graphite", 0.01, lv=2)
    rollers(r, p, g, "Walze", i * PER_BAY, PER_BAY, 2.34, 0.42, 0.155, 0.24, w=0.215, axis=X)
    for k in range(PER_BAY - 1):                              # bars between the rollers
        g.span((-H + 0.03, H - 0.03), (2.34 + 0.21 + k * 0.42 - 0.025, 2.34 + 0.21 + k * 0.42 + 0.025), (0.02, 0.16), "steel_deep", lv=2)
    # panels
    h = f.shift(s * 0.42, 0, 0)
    for k, (a, e) in enumerate(((1.76, 2.86), (2.94, 4.08), (4.16, 5.3))):
        h.plate(cut_rect(-0.56, 0.56, a, e, 0.07), -0.01, 0.03, "steel_light" if k != 1 else "steel_mid", 0.008, lv=1)
        for u in (-0.49, 0.49):
            for v in (a + 0.08, e - 0.08):
                h.screw((u, v, 0.03), Z, 0.018)
    # number of the bay: pips in the colour of the outlet
    h.plate(cut_rect(-0.36, 0.36, 3.3, 3.72, 0.08), 0.02, 0.05, "graphite_dark", 0.006, lv=1)
    for k in range(i + 1):
        h.solid(((k - i / 2) * 0.16, 3.51, 0.04), Z, [(0.06, 0), (0.06, 0.02), (0.04, 0.034)], OUTLET[i], 12, lv=1)
    h.vent((-0.4, 0.4), (4.42, 5.04), (0.024, 0.07), 6)
    # brace over the lowest panel
    h.strut((-0.5, 1.84, 0.045), (0.5, 2.78, 0.045), 0.05, 0.05, "graphite", up=(0, 0, 1), lv=1)
    h.strut((0.5, 1.84, 0.05), (-0.5, 2.78, 0.05), 0.05, 0.05, "graphite", up=(0, 0, 1), lv=1)
    h.solid((0, 2.31, 0.05), Z, [(0.09, 0), (0.09, 0.04), (0.06, 0.055)], "safety", 12, lv=1)


def flank(p, i):
    """Side wall of a bay above its outlet: big ribbed panels, feed pipe down into the outlet, sign in the colour of the outlet."""
    f, s = bay(p, i, "x")
    for k, (a, e) in enumerate(((1.76, 2.86), (2.94, 4.08), (4.16, 5.3))):
        for j in (-1, 1):
            f.plate(cut_rect(*sorted((j * 0.34, j * 1.0)), a, e, 0.07), -0.01, 0.03, "steel_light" if (k + (j > 0)) % 2 else "steel_mid", 0.008, lv=1)
            for u in (0.41, 0.93):
                for v in (a + 0.08, e - 0.08):
                    f.screw((j * u, v, 0.03), Z, 0.018)
    f.span((-0.27, 0.27), (1.72, 5.32), (-0.01, 0.02), "graphite_dark", lv=1)
    # the outlet stands at z = 2, the bay's middle at 1.95: the pipe follows the outlet
    u = 0.05 * (1 if (Vector((0, 0, BAYS[i][1])).dot(f.turn @ Vector(X)) > 0) else -1)
    f.tube((u, 1.8, 0.12), (u, 5.12, 0.12), 0.1, "steel_light", 12, chamfer=0, lv=1)
    for v in (2.2, 3.1, 4.0, 4.9):
        f.span((u - 0.15, u + 0.15), (v - 0.04, v + 0.04), (0.01, 0.17), "graphite", 0.006, lv=1)
    f.shell((u, 3.5, 0.12), Y, [(0.085, 0), (0.125, 0), (0.125, 0.12), (0.085, 0.12)], OUTLET[i], 14, lv=1)
    f.shell((u, 2.6, 0.12), Y, [(0.09, 0), (0.14, 0), (0.14, 0.03), (0.09, 0.03)], "safety", 12)
    f.span((u - 0.19, u + 0.19), (5.06, 5.24), (0.0, 0.25), "steel_deep", 0.012, lv=1)
    f.span((u - 0.2, u + 0.2), (1.655, 1.86), (0.0, 0.29), "steel_deep", 0.012, lv=1)


def roof(r, p, i):
    """Hatch with a sliding lid, collar and light corners."""
    sx, sz, _ = BAYS[i]
    q = plan(p).shift(sx * C, sz * C, ROOF)
    R = 0.52
    q.band(cut_rect(-R - 0.09, R + 0.09, -R - 0.09, R + 0.09, 0.12), cut_rect(-R + 0.04, R - 0.04, -R + 0.04, R - 0.04, 0.07), -0.01, 0.1, "steel_light", 0.012, lv=2)
    q.plate(cut_rect(-R, R, -R, R, 0.1), -0.008, 0.03, "graphite_dark", lv=1)
    for e in (-1, 1):
        q.span((-1.2, 1.2), sorted((e * (R + 0.11), e * (R + 0.16))), (-0.01, 0.16), "graphite", lv=1)
    for a in (-1, 1):
        for c in (-1, 1):
            q.span((a * 0.95 - 0.05, a * 0.95 + 0.05), (c * 0.9 - 0.05, c * 0.9 + 0.05), (-0.01, 0.05), "graphite")
            q.span((a * 0.95 - 0.03, a * 0.95 + 0.03), (c * 0.9 - 0.03, c * 0.9 + 0.03), (0.04, 0.075), OUTLET[i], lv=0)
    q.warn((-0.4, 0.4), (-1.1, -0.98), 0.0, 8)
    q.warn((-0.4, 0.4), (0.98, 1.1), 0.0, 8)
    # drive of the hatch, its conduit to the aisle, seams of the roof plate
    q.box((-sx * 0.5, sz * 0.83, 0.07), (0.34, 0.2, 0.17), "steel_mid", bevel=0.012, lv=1)
    q.solid((-sx * 0.68, sz * 0.83, 0.08), (-sx, 0, 0), [(0.06, 0), (0.06, 0.12), (0.045, 0.14)], "safety", 12)
    q.hose([(-sx * 0.5, sz * 0.8, 0.02), (-sx * 0.5, sz * 0.8, 0.19), (-sx * 0.36, sz * 0.7, 0.19), (-sx * 0.3, sz * 0.64, 0.1)], 0.018, "hose", 0.05, 6)
    q.hose([(-sx * 0.76, sz * 0.78, 0.035), (-sx * 1.1, sz * 0.78, 0.035), (-sx * 1.34, sz * 0.78, 0.035)], 0.026, "hose", 0.05, 6)
    for u in (-0.72, 0.72):
        for e in (-1, 1):
            q.span((u - 0.012, u + 0.012), sorted((e * 0.7, e * 1.2)), (-0.008, 0.016), "steel_light")
    lid = move(r, f"Bunkerdeckel{i}", (sx * C, ROOF + 0.13, sz * C), p, "Slide", (sx, 0, 0), 0.86, "working", "roof hatch slides open while material arrives", 3)
    g = Form(lid, q.m)
    g.plate(cut_rect(-R - 0.06, R + 0.06, -R - 0.075, R + 0.075, 0.1), 0.115, 0.15, "steel_light", 0.008, lv=2)
    g.span((-R + 0.08, R - 0.08), (-R + 0.06, -R + 0.13), (0.14, 0.175), "graphite", lv=1)
    g.span((-R + 0.08, R - 0.08), (R - 0.13, R - 0.06), (0.14, 0.175), "graphite", lv=1)
    g.span((-0.05, 0.05), (-R + 0.2, R - 0.2), (0.14, 0.182), OUTLET[i], lv=1)
    for e in (-1, 1):
        g.warn((-0.3, 0.3), sorted((e * 0.2, e * 0.29)), 0.15, 6)


# ------------------------------------------------------------------ crane and portal
def portal(r):
    p = r.part("Portal")
    b = pen(p)
    q = plan(p)
    for sx in (-1, 1):
        for sz in (-1, 1):                                    # corner columns of the crane way
            x, z = sx * RAIL_X, sz * 3.6
            b.girder((x, FL - 0.02, z), (x, 6.03, z), 0.2, 0.2, "steel_light", 0.26, 0.15, up=(0, 0, 1), lv=2)
            b.box((x, FL + 0.02, z), (0.32, 0.06, 0.32), "graphite", bevel=0.008, lv=1)
            for v in (0.5, 0.62, 0.74):
                b.box((x, v, z), (0.215, 0.05, 0.215), "hazard", lv=1)
            for y in (2.4, 4.4):                              # ties to the bay
                b.strut((x, y, z), (sx * 3.05, y, sz * 3.05), 0.09, 0.09, "graphite", lv=1)
            b.strut((x, 5.45, sz * 3.55), (x, 6.02, sz * 3.0), 0.08, 0.08, "safety", lv=1)
        b.girder((sx * RAIL_X, 6.09, -3.86), (sx * RAIL_X, 6.09, 3.86), 0.2, 0.17, "steel_mid", 0.24, 0.16, lv=2)
        b.box((sx * RAIL_X, 6.2, 0), (0.055, 0.045, 7.5), "chrome", lv=1)
        for sz in (-1, 1):
            b.box((sx * RAIL_X, 6.29, sz * 3.72), (0.15, 0.24, 0.08), "safety", lv=1)
            b.tube((sx * RAIL_X, 6.31, sz * 3.7), (sx * RAIL_X, 6.31, sz * 3.58), 0.04, "hose", 10)
        # legs of the portal with light, knee and foot
        x = sx * LEG_X
        b.box((x, 3.62, 0), (0.17, 6.86, 0.34), "safety", bevel=0.02, lv=2)
        b.box((x, FL + 0.045, 0), (0.26, 0.12, 0.5), "graphite", bevel=0.012, lv=1)
        f = wall(p, (sx, 0), LEG_X + 0.085)
        f.light((-0.02, 0.02), (2.2, 5.6), 0.0, lv=1)
        for v in (0.55, 1.0, 1.45, 1.9, 5.9, 6.5):
            f.span((-0.185, 0.185), (v - 0.035, v + 0.035), (-0.19, 0.02), "graphite", lv=0)
        b.box((sx * (LEG_X - 0.16), 5.0, 0), (0.24, 0.14, 0.2), "graphite", lv=1)
        b.strut((sx * (LEG_X - 0.03), 6.45, 0), (sx * 3.2, 7.0, 0), 0.16, 0.14, "safety", up=(0, 0, 1), lv=1)
    b.box((0, 7.01, 0), (2 * LEG_X + 0.21, 0.19, 0.38), "safety", bevel=0.02, lv=2)
    for s in (-1, 1):
        f = wall(p, (0, s), 0.19)
        for u in (-2.9, -2.2, -1.5, 1.5, 2.2, 2.9):           # lightening pockets
            f.plate(cut_rect(u - 0.26, u + 0.26, 6.955, 7.065, 0.03), -0.01, 0.014, "graphite_dark", lv=0)
        f.light((-0.62, 0.62), (7.0, 7.02), 0.0, lv=1)
    # intake crown
    b.shell((0, 7.08, 0), Y, [(0.5, 0), (0.66, 0), (0.74, 0.1), (0.74, 0.3), (0.69, 0.36), (0.59, 0.36), (0.59, 0.06), (0.5, 0.04)], "steel_light", 32, lv=2)
    b.shell((0, 7.08, 0), Y, [(0.72, 0.15), (0.765, 0.15), (0.765, 0.24), (0.72, 0.24)], "safety", 32, lv=1)
    b.solid((0, 7.06, 0), Y, [(0.52, 0), (0.52, 0.07), (0.45, 0.085)], "graphite", 24, lv=2)
    b.solid((0, 7.09, 0), Y, [(0.3, 0), (0.3, 0.075), (0.2, 0.1), (0.06, 0.11)], "glow_cyan", 20, lv=1)
    for k in range(8):
        a = math.radians(45 * k + 22.5)
        b.strut((0.645 * math.cos(a), 7.42, 0.645 * math.sin(a)), (0.645 * math.cos(a), 7.475, 0.645 * math.sin(a)), 0.06, 0.05, "graphite", lv=0)
    ring = move(r, "Einlassring", (0, 7.185, 0), p, "Spin", Y, 90, "working", "catcher ring of the intake turns while the store works", 1)
    g = pen(ring)
    g.shell((0, 7.185, 0), Y, [(0.41, -0.012), (0.56, -0.012), (0.56, 0.02), (0.41, 0.02)], "graphite", 28, lv=1)
    for k in range(6):
        h = g.sub(Matrix.Rotation(math.radians(60 * k), 4, 'Y'))
        h.box((0.485, 7.21, 0), (0.09, 0.04, 0.16), "safety" if k % 2 else "steel_light", lv=0)
    r.anchor("Port_In", (0, 7.9, 0), p)
    beacon(r, p, "Warnleuchte", (3.3, 7.105, 0))
    b.solid((-3.3, 7.09, 0), Y, [(0.07, 0), (0.07, 0.05), (0.03, 0.08)], "graphite", 12, lv=1)
    b.tube((-3.3, 7.14, 0), (-3.3, 7.5, 0), 0.014, "steel_light", 6, lv=1)
    b.solid((-3.3, 7.49, 0), Y, [(0.026, 0), (0.026, 0.03), (0.012, 0.045)], "glow_cyan", 8, lv=1)
    crane(r, p)
    return p


def crane(r, p):
    br = move(r, "Kranbruecke", (0, 6.42, 0), p, "Slide", Z, C, "swing", "crane bridge travels between the front and the rear bays", 1)
    b = pen(br)
    for sz in (-1, 1):
        b.box((0, 6.42, sz * 0.31), (6.94, 0.24, 0.1), "steel_light", bevel=0.01, lv=2)
        f = wall(br, (0, sz), 0.36)
        for u in range(-5, 6):
            f.plate(cut_rect(u * 0.58 - 0.2, u * 0.58 + 0.2, 6.35, 6.49, 0.04), -0.008, 0.012, "graphite", lv=0)
        f.warn((-3.4, -3.12), (6.34, 6.5), 0.0, 2)
        f.warn((3.12, 3.4), (6.34, 6.5), 0.0, 2)
        b.box((0, 6.548, sz * 0.31), (6.7, 0.03, 0.04), "chrome", lv=1)
    for sx in (-1, 1):                                        # end carriages with two wheels each
        x = sx * RAIL_X
        b.box((x, 6.43, 0), (0.2, 0.2, 1.06), "safety", bevel=0.02, lv=2)
        for sz in (-1, 1):
            b.solid((x - 0.03, 6.297, sz * 0.4), X, [(0.072, 0), (0.072, 0.06)], "chrome", 14, lv=1)
            b.box((x, 6.43, sz * 0.545), (0.11, 0.09, 0.05), "hose", lv=0)
        b.box((sx * 3.0, 6.6, 0), (0.42, 0.14, 0.56), "graphite", bevel=0.012, lv=1)
        f = wall(br, (0, 1), 0.28)
        f.span(sorted((sx * 2.86, sx * 3.14)), (6.59, 6.61), (-0.004, 0.012), "glow_cyan", lv=0)
    t = move(r, "Laufkatze", (-C, 6.7, 0), br, "Slide", X, 2 * C, "fill", "trolley: over the bays B/D while the store is nearly empty, over A/C when nearly full", 3)
    b = pen(t).shift(-C, 0, 0)
    b.box((0, 6.69, 0), (0.78, 0.13, 0.84), "graphite", bevel=0.015, lv=2)
    for sx in (-1, 1):
        for sz in (-1, 1):
            b.solid((sx * 0.27, 6.613, sz * 0.31 - 0.03), Z, [(0.045, 0), (0.045, 0.06)], "chrome", 12, lv=1)
    b.box((0.18, 6.79, 0.2), (0.28, 0.1, 0.3), "safety", bevel=0.012, lv=1)
    b.solid((-0.34, 6.8, -0.18), X, [(0.055, 0), (0.055, 0.4)], "steel_light", 14, lv=1)
    for k in range(5):
        b.shell((-0.28 + k * 0.066, 6.8, -0.18), X, [(0.045, 0), (0.066, 0), (0.066, 0.02), (0.045, 0.02)], "graphite", 12)
    b.shell((0, 6.1, 0), Y, [(0.15, 0), (0.2, 0), (0.2, 0.56), (0.15, 0.56)], "steel_mid", 20, lv=2)
    b.shell((0, 6.1, 0), Y, [(0.18, 0.02), (0.225, 0.02), (0.225, 0.09), (0.18, 0.09)], "safety", 20, lv=1)
    b.shell((0, 6.1, 0), Y, [(0.19, 0.13), (0.209, 0.13), (0.209, 0.15), (0.19, 0.15)], "glow_cyan", 20, lv=0)
    s = move(r, "Greifrohr", (-C, 6.24, 0), t, "Slide", Y, -0.2, "working", "telescopic tube sinks towards the hatch of the bay", 3)
    g = pen(s).shift(-C, 0, 0)
    g.shell((0, 6.07, 0), Y, [(0.085, 0), (0.125, 0), (0.125, 0.4), (0.085, 0.4)], "steel_light", 18, lv=1)
    g.solid((0, 6.1, 0), Y, [(0.095, 0), (0.095, 0.03)], "glow_cyan", 14, lv=1)
    l = move(r, "Kranlicht", (3.0, 6.71, 0), br, "Spin", Y, 220, "working", "warning light on the crane bridge", 2)
    b = pen(br)
    b.solid((3.0, 6.66, 0), Y, [(0.075, 0), (0.075, 0.03)], "graphite", 12, lv=1)
    g = pen(l)
    g.solid((3.0, 6.7, 0), Y, [(0.05, 0), (0.05, 0.1), (0.03, 0.12)], "glow_amber", 12, lv=1)
    g.box((3.045, 6.752, 0), (0.016, 0.07, 0.07), "chrome")


# ------------------------------------------------------------------ build
def build(r):
    p = base(r)
    display(r, p)
    service(r, p)
    bunkers(r)
    portal(r)
    console(r, p, 0.0, CONSOLE_Z, FL, (0.0, 1.05, 4.02))
    # level marks on the front plinth of bay B, the lamp on a bracket of the corner column
    marks(r, p)
    b = pen(p)
    x, y, z = LAMP
    b.box((x - 0.13, y - 0.33, z), (0.34, 0.1, 0.12), "graphite", bevel=0.01, lv=2)
    b.solid((x, y - 0.33, z), Y, [(0.05, 0), (0.05, 0.075)], "graphite", 10, lv=2)
    lamp(r, p, LAMP)
    colliders(r)


def marks(r, p):
    f = wall(p, (0, 1), P1, along=-1.45, y=0.82)
    f.span((-0.36, 0.36), (-0.24, 0.24), (0.01, 0.034), "steel_deep", lv=1)
    level_marks(r, p, f.shift(0, 0, 0.045), 2, depth=0.04)


def colliders(r):
    r.collider("Boden", (0, FL / 2, 0), (7.9, FL, 7.9))
    for i, (sx, sz, _) in enumerate(BAYS):
        r.collider(f"Sockel{'ABCD'[i]}", (sx * 2.03, 0.85, sz * 2.03), (2.98, 1.3, 2.98))
        r.collider(f"Bunker{'ABCD'[i]}", (sx * C, 3.6, sz * 2.07), (2.7, 4.2, 2.94))
        r.collider(f"Auslass{'ABCD'[i]}", (sx * 3.78, 1.1, sz * 2.0), (0.5, 1.8, 0.86))
        r.collider(f"Saeule{'ABCD'[i]}", (sx * RAIL_X, 3.1, sz * 3.6), (0.26, 6.2, 0.26))
    r.collider("Gang", (0, 2.9, 0), (1.3, 5.4, 5.85))
    r.collider("Kabel", (0, 0.95, 3.2), (0.7, 1.5, 0.75))
    r.collider("Quergang", (0, 2.9, 0), (5.4, 5.4, 1.3))
    for s, n in ((1, "R"), (-1, "L")):
        r.collider(f"Portal{n}", (s * LEG_X, 3.65, 0), (0.28, 6.9, 0.52))
        r.collider(f"Schiene{n}", (s * RAIL_X, 6.12, 0), (0.2, 0.26, 7.7))
    r.collider("Portaltraeger", (0, 7.01, 0), (7.8, 0.22, 0.42))
    r.collider("Krone", (0, 7.27, 0), (1.5, 0.4, 1.5))
    r.collider("Pult", (0.0, 0.7, 3.77), (0.9, 1.0, 0.42))
    r.collider("Pultdeckel", (0.0, 1.3, 3.6), (0.86, 0.24, 0.14))
    r.collider("Lampe", (LAMP[0], 2.1, LAMP[2]), (0.4, 0.8, 0.36))
    r.collider("Leiter", (0.0, 3.25, -3.72), (0.66, 6.3, 0.62))
