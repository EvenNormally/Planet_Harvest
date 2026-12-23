"""g19 Sammelstation (Building_CollectorStation): 3 x 3 cells (6 x 6 m), 4.2 m tall; home and unloading point of the collection drones.

Unity space, metres, +z = front (console, gauge, status lamp), outlet A (+x), outlet B (-x, from level 2 on, hangs below "Stufe2").

Silhouette   a mushroom: an octagonal landing pad 4.9 m wide rests on ribs that fan out of a narrow machine core; under the overhang the beam
             tunnels to the outlets stay open to view. Suction arm, beacon and dish stand on brackets outside the pad.
Materials    core in bare steel plates on dark cast iron, pad graphite with an orange rim, cyan = operating light.
Function     a drone hovers 1.2 to 1.6 m above "Start" and drops its load into the hatch, the suction arm swings in beside it and catches the dust;
             the load falls through the core and leaves in a beam. The row of rollers along the front edge of the pad shows how full it is.

Moving parts (signal of BuildingRig)
  Always  Landelichtring ring with running lights round the pad (a drone finds home even while the station is paused)
  Power   Antenne mast head turns; Luefter0 fan in the core
  Reach   Antennenschuessel dish nods while the station works
  Work    Lukenklappe0/1 hatch; Saugarm suction arm swings in; Einzugsring in the hatch; Foerderstrahl0/1; Linse0/1; Auslassschieber0/1;
          Warnleuchte
  Fill    Walze0..7 gauge rollers (delay 1); Zeiger dial on the core
  Door    Pultklappe

Rest pose = nobody unloads: hatch closed, arm stowed along the edge, empty.
"""
import math

from mathutils import Matrix, Vector

from g16_formen import (Form, X, Y, Z, beacon, bone_frame, console, cut_rect, dial, ladder, lamp, level_marks, move, outlet, pen, plan, plinth,
                        rollers, wall)

NAME = "Building_CollectorStation"
DESCRIPTION = ("Sammeldrohnenstation 6 x 6 m, 4.2 m hoch: achteckiger Landeplatz (Start) auf Rippen ueber einem schmalen Maschinenkern, "
               "Entladeluke mit zwei Schiebeklappen, Lauflichtring, einschwenkender Saugarm, Leuchtfeuer, drehende Antenne, Fuellanzeige aus "
               "Leuchtwalzen an der Vorderkante, offene Strahltunnel zu den Auslaessen A (+x, Port_Out) und B (-x, Port_Out_B, ab Stufe 2), "
               "Pult, Leiter. Bewegte Teile siehe moving.")
SIZE = 6.0
FOOTPRINT = (6.0, 6.0)
HEIGHT = 4.2
LEVELS = 3
PARTS = ("Rumpf", "Landeplatz", "AuslassB", "Lukenklappe0", "Lukenklappe1", "Saugarm")
ANCHORS = ("Start", "Port_Out_B")
AO_REACH = 0.35
BUDGET = (21900, 7660, 1750)

FL = 0.24
CORE = 1.5                         # flat distance of the core
PAD = 3.3                          # pad surface (Start)
PAD_R = 2.45                       # flat distance of the pad
UNDER = 2.86                       # underside of the pad
HATCH = 0.48
OUT_X = 2.54
CONSOLE_X, CONSOLE_Z = -1.05, 2.9
LAMP = (2.62, 2.05, 2.62)
BR = 2.72                          # distance of what stands on the brackets
T8 = math.tan(math.radians(22.5))

CLEAR = (
    ("docked drone over the pad", (-1.3, PAD + 0.06, -1.3), (1.3, 4.6, 1.3), ()),
    ("beam to Port_Out", (3.04, 0.8, -0.2), (3.6, 1.2, 0.2), ()),
    ("beam to Port_Out_B", (-3.6, 0.8, -0.2), (-3.04, 1.2, 0.2), ()),
    ("player at the console", (CONSOLE_X - 0.55, FL + 0.05, 2.99), (CONSOLE_X + 0.55, 2.1, 3.5), ()),
)
VIEWS = (
    ("vorne", (-7.6, 5.0, 9.4), (0.0, 1.9, 0.2), 38, (0.5, 0, 3.6, 200)),
    ("hinten", (8.4, 5.6, -8.8), (0.0, 1.9, -0.2), 38, (-1.2, 0, -3.6, 30)),
    ("nah", (3.8, 7.0, 4.4), (0.0, 3.2, 0.0), 44, None),
    ("seite", (8.4, 2.0, 5.2), (0.4, 1.7, 0.0), 40, (3.6, 0, -1.6, 260)),
    ("pult", (-0.2, 2.2, 6.4), (-0.4, 1.7, 1.6), 46, None),
)
WORK_VIEWS = (("nah", (3.8, 7.0, 4.4), (0.0, 3.2, 0.0), 44, None), ("vorne", (-7.6, 5.0, 9.4), (0.0, 1.9, 0.2), 38, None))
WORK = {"power": 1, "working": 1, "door": 1, "progress": 0.5, "swing": 0.7, "fill": 0.6}
WORK_SECONDS = 0.8

AUDIT_GROUPS = (
    {"name": "Entladen", "poses": tuple(
        dict(name=f"swing {s} fill {f}", signals={"power": 1, "working": w, "door": 1, "swing": s, "fill": f}, seconds=0.5 + 2 * f)
        for s, f, w in ((-1, 0.0, 1), (-0.5, 0.3, 0.33), (0, 0.5, 0.66), (0.5, 0.8, 1), (1, 1.0, 1)))},
)


def d8(k):
    a = math.radians(45 * k)
    return math.sin(a), math.cos(a)


def oct8(d):
    """Octagon (x, z) with the flat distance d; one flat faces the front."""
    e = d * T8
    return [(e, d), (d, e), (d, -e), (e, -d), (-e, -d), (-d, -e), (-d, e), (-e, d)][::-1]


# ------------------------------------------------------------------ plinth and core
def core(r):
    p = r.part("Rumpf")
    plinth(r, p, 2.95, 2.95, FL, 0.5, tread=((-1.5, -0.6, 2.5, 2.88), (0.3, 1.2, 2.45, 2.85)))
    q = plan(p)
    b = pen(p)
    q.plate(oct8(CORE), FL - 0.01, UNDER + 0.03, "steel_mid" if r.lod == 2 else "graphite", 0.012, lv=2)
    q.plate(oct8(CORE + 0.09), FL - 0.006, FL + 0.16, "steel_deep", 0.012, lv=1)
    q.band(oct8(CORE + 0.06), oct8(CORE - 0.04), 1.88, 1.97, "safety", 0.008, lv=2)
    for k in range(8):
        f = wall(p, d8(k), CORE)
        e = CORE * T8
        low, high = (0.5, 1.8), (2.05, 2.72)
        if k in (2, 6):                                       # beam tunnels leave here
            f.plate(cut_rect(-e + 0.06, e - 0.06, *high, 0.07), -0.01, 0.032, "steel_light", 0.006, lv=1)
            f.vent((-0.34, 0.34), (2.18, 2.6), (0.026, 0.075), 4)
            continue
        f.plate(cut_rect(-e + 0.06, e - 0.06, *low, 0.09), -0.01, 0.032, "steel_light" if k % 2 else "steel_mid", 0.006, lv=1)
        f.plate(cut_rect(-e + 0.06, e - 0.06, *high, 0.07), -0.01, 0.032, "steel_mid" if k % 2 else "steel_light", 0.006, lv=1)
        for u in (-e + 0.13, e - 0.13):
            for v in (0.57, 1.73, 2.12, 2.65):
                f.screw((u, v, 0.032), Z, 0.015)
        f.light((-0.3, 0.3), (2.6, 2.622), 0.032, lv=1)
        if k == 3:
            f.vent((-0.4, 0.4), (0.62, 1.6), (0.026, 0.08), 8)
        if k == 5:                                            # flap with handle and warning stripes
            f.plate(cut_rect(-0.36, 0.36, 0.66, 1.62, 0.06), 0.022, 0.055, "steel_mid", 0.006)
            f.warn((-0.26, 0.26), (1.42, 1.52), 0.055, 5)
            f.span((0.2, 0.24), (1.0, 1.22), (0.045, 0.1), "safety")
        if k == 7:
            f.vent((-0.4, 0.4), (0.62, 1.1), (0.026, 0.08), 4)
            f.warn((-0.36, 0.36), (1.42, 1.54), 0.032, 6)
    # ribs that carry the pad: on the corners of the core
    for k in range(8):
        a = math.radians(45 * k + 22.5)
        o = Vector((math.sin(a), 0, math.cos(a)))
        g = Form(p, bone_frame((0, 0, 0), o, Y, o.cross(Vector(Y))))
        c, s = CORE / math.cos(math.radians(22.5)), PAD_R / math.cos(math.radians(22.5))
        g.plate([(c - 0.06, 2.04), (c + 0.05, 2.04), (s - 0.18, 2.72), (s - 0.18, UNDER + 0.02), (c - 0.06, UNDER + 0.02)], -0.045, 0.045, "steel_mid", lv=2)
        g.plate([(c + 0.02, 2.0), (c + 0.1, 2.0), (s - 0.12, 2.69), (s - 0.12, 2.76)], -0.075, 0.075, "safety" if k % 2 else "graphite", lv=1)
    # front of the core: dial between two cable runs
    f = wall(p, (0, 1), CORE)
    dial(r, p, f.shift(0, 0, 0.036), 1.22, 0.3, hint="dial on the core: from empty over the top to full")
    # fan in the front right wall of the core
    f = wall(p, d8(1), CORE).shift(0, 1.15, 0.032)
    R = 0.33
    f.shell((0, 0, -0.01), Z, [(R, 0), (R + 0.06, 0), (R + 0.06, 0.12), (R + 0.03, 0.15), (R, 0.15)], "safety", 20, lv=1)
    f.solid((0, 0, -0.008), Z, [(R + 0.015, 0), (R + 0.015, 0.025)], "graphite_dark", 18, lv=1)
    f.tube((0, 0, 0), (0, 0, 0.06), 0.04, "graphite", 8)
    for k in range(2):
        g = f.sub(Matrix.Rotation(math.radians(90 * k + 45), 4, 'Z'))
        g.span((-R - 0.012, R + 0.012), (-0.01, 0.01), (0.142 + k * 0.004, 0.157 + k * 0.004), "graphite")
    n = f.turn @ Vector(Z)
    fan = move(r, "Luefter0", f.at((0, 0, 0.08)), p, "Spin", n, 240, "power", "fan in the wall of the core", 1)
    g = Form(fan, f.m)
    g.solid((0, 0, 0.05), Z, [(0.075, 0), (0.075, 0.04), (0.04, 0.058)], "safety", 10, lv=1)
    for k in range(5):
        h = g.sub(Matrix.Translation((0, 0, 0.075)) @ Matrix.Rotation(math.radians(72 * k), 4, 'Z') @ Matrix.Translation((0.18, 0, 0)))
        h.box((0, 0, 0), (0.24, 0.13, 0.01), "steel_light", rot=(20, 0, 0), lv=1)
    tunnel(r, p, 0, 1)
    outlet(r, p, 0, (OUT_X, 0), (1, 0), "Port_Out", FL)
    # console, conduit, lamp, ladder
    console(r, p, CONSOLE_X, CONSOLE_Z, FL, (-1.05, 1.05, 2.97))
    b.hose([(-1.05, FL + 0.03, 2.62), (-1.05, FL + 0.03, 2.0), (-0.75, FL + 0.03, 1.62), (-0.62, FL + 0.03, 1.5)], 0.028, "hose", 0.12, 6)
    x, y, z = LAMP
    b.solid((x, FL - 0.01, z), Y, [(0.13, 0), (0.13, 0.045), (0.07, 0.075)], "graphite", 12, lv=1)
    b.tube((x, FL + 0.03, z), (x, y - 0.25, z), 0.042, "steel_light", 10, lv=2)
    b.shell((x, 1.2, z), Y, [(0.035, 0), (0.062, 0), (0.062, 0.06), (0.035, 0.06)], "safety", 10)
    lamp(r, p, LAMP)
    f = wall(p, (0, -1), PAD_R)
    w = 0.27
    ladder(f, FL, 3.75, w, (3.08,), over=((3.98, w), (4.0, w - 0.15), (3.9, w - 0.42), (PAD - 0.01, w - 0.45)))
    return p


def tunnel(r, p, i, s):
    """Open beam tunnel from the core to outlet i with whirling lumps."""
    b = pen(p)
    b.solid((s * (CORE - 0.02), 1.0, 0), (s, 0, 0), [(0.36, 0), (0.36, 0.07), (0.33, 0.09)], "graphite", 20, lv=1)
    b.solid((s * 2.4, 1.0, 0), (s, 0, 0), [(0.32, 0), (0.32, 0.1)], "graphite", 20, lv=1)
    for a in (45, 135, 225, 315):
        c, d = 0.255 * math.cos(math.radians(a)), 0.255 * math.sin(math.radians(a))
        b.tube((s * 1.52, 1.0 + c, d), (s * 2.45, 1.0 + c, d), 0.022, "steel_light", 8 if r.lod == 0 else 5, chamfer=0, lv=1)
    for x in (1.8, 2.14):
        b.shell((s * x, 1.0, 0), X, [(0.212, -0.04), (0.3, -0.04), (0.3, 0.04), (0.212, 0.04)], "graphite", 18, lv=1)
        b.shell((s * x, 1.0, 0), X, [(0.285, -0.016), (0.314, -0.016), (0.314, 0.016), (0.285, 0.016)], "glow_cyan", 18, lv=1)
        b.span((s * x - 0.03, s * x + 0.03), (FL - 0.01, 0.73), (-0.06, 0.06), "steel_deep", lv=1)
    w = move(r, f"Foerderstrahl{i}", (s * 1.98, 1.0, 0), p, "Spin", (s, 0, 0), 200, "working",
             f"lumps whirl in the beam to outlet {'AB'[i]} while material leaves", 1)
    g = pen(w)
    g.tube((s * 1.6, 1.0, 0), (s * 2.37, 1.0, 0), 0.026, "glow_cyan", 8, chamfer=0, lv=1)
    n = (7, 4, 0)[r.lod]
    ro = 0.07 if r.lod == 0 else 0.058
    for k in range(n):
        t = (k + 0.5) / n
        a = 2 * math.pi * 1.3 * t
        size = 0.07 + 0.01 * ((k * 5) % 3)
        g.rock((s * (1.68 + 0.6 * t), 1.0 + ro * math.cos(a), ro * math.sin(a)), (size, size * 0.9, size * 0.95),
               ("ore_rust", "ore_stone", "ore_earth")[k % 3], 160 + k + 20 * i, lv=1)


# ------------------------------------------------------------------ pad
def pad(r, base):
    p = r.part("Landeplatz", parent=base)
    q = plan(p)
    b = pen(p)
    q.band(oct8(PAD_R), oct8(HATCH), UNDER, PAD, "steel_deep", 0.018, lv=2)
    q.band(oct8(PAD_R + 0.04), oct8(PAD_R - 0.05), PAD - 0.13, PAD - 0.035, "safety", 0.008, lv=2)
    q.band(oct8(PAD_R + 0.03), oct8(PAD_R - 0.05), UNDER - 0.03, UNDER + 0.05, "graphite", 0.008, lv=1)
    # plates of the surface, seams between them, marks
    for k in range(8):
        n = d8(k)
        t = wall(p, n, 0)
        g = Form(p, bone_frame((0, PAD, 0), t.turn @ Vector(X), t.turn @ Vector(Z), Y))    # v = outwards, w = up
        i, o = 0.86, 1.86
        g.plate([(i * T8 - 0.03, i), (o * T8 - 0.03, o), (-o * T8 + 0.03, o), (-i * T8 + 0.03, i)], -0.008, 0.012, "steel_mid" if k % 2 else "graphite", 0.003, lv=1)
        for u, v in ((0.64, 1.79), (-0.64, 1.79), (0.5, 1.45), (-0.5, 1.45)):
            g.screw((u, v, 0.012), Z, 0.016)
        g.chevron((0, 1.18), 0.15, (0.006, 0.022), "hazard", down=True, lv=1)
        if k % 2 == 0:
            g.warn((-0.42, 0.42), (1.62, 1.76), 0.012, 9, lift=0.004)
        a = PAD_R * T8
        g.solid((a - 0.02, PAD_R - 0.12, -0.01), Z, [(0.06, 0), (0.06, 0.025), (0.045, 0.035)], "graphite_dark", 10, lv=0)
        g.solid((a - 0.02, PAD_R - 0.12, 0.018), Z, [(0.035, 0), (0.035, 0.018), (0.02, 0.026)], "glow_cyan" if k % 2 else "glow_amber", 8, lv=0)
    # bowl of the hatch
    q.plate(oct8(HATCH + 0.05), UNDER - 0.01, UNDER + 0.06, "graphite_dark", lv=1)
    b.solid((0, UNDER + 0.05, 0), Y, [(0.22, 0), (0.22, 0.04), (0.14, 0.06)], "glow_cyan", 16, lv=1)
    ring = move(r, "Einzugsring", (0, UNDER + 0.13, 0), p, "Spin", Y, 160, "working", "intake ring in the hatch turns while a drone unloads", 1)
    g = pen(ring)
    g.shell((0, UNDER + 0.13, 0), Y, [(0.27, -0.03), (0.4, -0.03), (0.4, 0.01), (0.27, 0.03)], "steel_mid", 20, lv=1)
    for k in range(4):
        h = g.sub(Matrix.Rotation(math.radians(90 * k), 4, 'Y'))
        h.box((0.335, UNDER + 0.155, 0), (0.11, 0.05, 0.07), "safety", lv=0)
    # hatch: two halves on rails
    for i, s in enumerate((-1, 1)):
        c = move(r, f"Lukenklappe{i}", (s * 0.28, PAD + 0.03, 0), p, "Slide", (s, 0, 0), 0.5, "working", "half of the unloading hatch slides aside", 3)
        g = plan(c, PAD)
        e = HATCH + 0.06
        poly = [(s * 0.004, -e), (s * e * T8, -e), (s * e, -e * T8), (s * e, e * T8), (s * e * T8, e), (s * 0.004, e)]
        g.plate(poly if s > 0 else poly[::-1], 0.017, 0.04, "steel_light", 0.004, lv=2)
        g.span(sorted((s * 0.03, s * 0.09)), (-0.42, 0.42), (0.03, 0.052), "hazard" if s > 0 else "safety", lv=1)
        for v in (-0.2, 0.2):
            g.span(sorted((s * 0.18, s * 0.42)), (v - 0.025, v + 0.025), (0.03, 0.05), "graphite")
    # running lights
    ring = move(r, "Landelichtring", (0, PAD + 0.03, 0), p, "Spin", Y, 45, "always", "running lights round the pad show a drone the way home", 1)
    g = pen(ring)
    g.shell((0, PAD, 0), Y, [(1.98, 0.024), (2.12, 0.024), (2.12, 0.036), (1.98, 0.036)], "graphite_dark", 40, lv=1)
    m = (5, 3, 0)[r.lod]
    for k in range(6 if m else 0):
        arc = [(rad, math.radians(60 * k + 26 * j / m)) for rad, js in ((2.09, range(m + 1)), (2.01, range(m, -1, -1))) for j in js]
        plan(ring, PAD).plate([(rad * math.cos(a), rad * math.sin(a)) for rad, a in arc], 0.03, 0.047, "glow_cyan" if k % 3 else "glow_amber", lv=1)
    r.anchor("Start", (0, PAD, 0), p)
    # gauge along the front edge
    f = wall(p, (0, 1), PAD_R)
    y = 3.0
    f.plate(cut_rect(-0.98, 0.98, y - 0.16, y + 0.136, 0.03), -0.036, 0.05, "graphite_dark", lv=2)
    for v in (y - 0.17, y + 0.145):
        f.span((-1.0, 1.0), (v - 0.02, v + 0.02), (-0.02, 0.17), "steel_light", 0.006, lv=2)
    for s in (-1, 1):
        f.span(sorted((s * 0.965, s * 1.01)), (y - 0.2, y + 0.18), (-0.028, 0.185), "safety", 0.006, lv=1)
    for k in range(7):
        f.span((-0.012 + (k - 3) * 0.232, 0.012 + (k - 3) * 0.232), (y - 0.16, y + 0.135), (0.04, 0.12), "steel_deep", lv=1)
    g = f.shift(0, y - 0.012, 0).sub(bone_frame((0, 0, 0), Y, (-1, 0, 0), Z))
    rollers(r, p, g, "Walze", 0, 8, -3.5 * 0.232, 0.232, 0.082, 0.1, w=0.16)
    # level marks on the edge above the console
    level_marks(r, p, wall(p, d8(7), PAD_R, y=3.02).shift(0, 0, 0.02), 3, step=0.26, size=(0.2, 0.17), depth=0.035)
    # light under the overhang
    for k in (2, 3, 4, 5, 6):
        wall(p, d8(k), PAD_R).light((-0.6, 0.6), (3.0, 3.03), 0.0, lv=1)
    brackets(r, p)
    return p


def bracket(p, sx, sz):
    """Console outside the pad on the diagonal (sx, sz); returns the middle of its top plate (y = 3.14)."""
    n = Vector((sx, 0, sz)).normalized()
    f = wall(p, (sx, sz), PAD_R)
    f.plate(cut_rect(-0.26, 0.26, UNDER + 0.03, 3.13, 0.05), -0.02, 0.07, "steel_mid", 0.01, lv=1)
    g = Form(p, bone_frame(tuple(n * PAD_R + Vector((0, 3.1, 0))), f.turn @ Vector(X), f.turn @ Vector(Z), Y))
    g.plate(cut_rect(-0.22, 0.22, 0.0, 0.48, 0.09, "cd"), -0.02, 0.04, "steel_deep", 0.008, lv=2)
    for s in (-1, 1):
        h = f.sub(bone_frame((s * 0.16, 0, 0), Z, Y, (-1, 0, 0)))
        h.plate([(0.05, UNDER + 0.06), (0.1, UNDER + 0.06), (0.42, 3.09), (0.05, 3.09)], -0.015, 0.015, "graphite", lv=1)
    return n * BR + Vector((0, 3.14, 0))


def brackets(r, p):
    b = pen(p)
    # suction arm, front right: stowed along the edge, swings in beside the drone (never nearer than 1.24 m to its middle in x and z)
    c = bracket(p, 1, 1)
    b.solid(c - Vector((0, 0.01, 0)), Y, [(0.15, 0), (0.15, 0.04), (0.1, 0.07), (0.1, 0.36)], "graphite", 16, lv=2)
    b.shell(c + Vector((0, 0.2, 0)), Y, [(0.09, 0), (0.122, 0), (0.122, 0.05), (0.09, 0.05)], "safety", 16, lv=1)
    t = Vector((-1, 0, 1)).normalized()                       # along the edge, towards the front
    y = c.y + 0.47
    a = move(r, "Saugarm", (c.x, y, c.z), p, "Turn", Y, -90, "working", "suction arm swings in beside the drone and catches the dust", 3)
    g = Form(a, bone_frame((c.x, y, c.z), t, Y, t.cross(Vector(Y))))      # u along the arm
    g.solid((0, -0.13, 0), Y, [(0.125, 0), (0.125, 0.2), (0.09, 0.235)], "steel_light", 16, lv=2)
    g.strut((0.05, 0, 0), (0.93, 0, 0), 0.13, 0.13, "steel_mid", lv=2)
    g.span((0.2, 0.62), (-0.03, 0.03), (-0.077, 0.077), "graphite", lv=0)
    g.hose([(0.06, 0.05, 0.0), (0.12, 0.17, 0.0), (0.45, 0.15, 0.0), (0.8, 0.17, 0.0), (0.95, 0.05, 0.0)], 0.045, "hose", 0.12, 8, lv=1)
    for u in (0.3, 0.62):
        g.span((u - 0.02, u + 0.02), (0.05, 0.215), (-0.06, 0.06), "safety")
    g.solid((0.95, 0.08, 0), (0, -1, 0), [(0.08, 0), (0.1, 0.03), (0.1, 0.1), (0.19, 0.24), (0.19, 0.265)], "steel_light", 18, lv=2)
    g.shell((0.95, 0.08, 0), (0, -1, 0), [(0.17, 0.225), (0.21, 0.225), (0.21, 0.27), (0.17, 0.27)], "safety", 18, lv=1)
    g.solid((0.95, 0.08, 0), (0, -1, 0), [(0.13, 0.255), (0.13, 0.275), (0.06, 0.285)], "glow_cyan", 14, lv=1)
    # beacon, rear right
    c = bracket(p, 1, -1)
    beacon(r, p, "Warnleuchte", tuple(c))
    # dish, rear left
    c = bracket(p, -1, -1)
    b.solid(c - Vector((0, 0.01, 0)), Y, [(0.12, 0), (0.12, 0.04), (0.05, 0.08), (0.05, 0.42)], "steel_light", 12, lv=2)
    m = move(r, "Antenne", (c.x, c.y + 0.47, c.z), p, "Spin", Y, 24, "power", "head of the antenna looks round for its drones", 1)
    g = pen(m).shift(c.x, c.y + 0.47, c.z)
    g.solid((0, -0.04, 0), Y, [(0.075, 0), (0.075, 0.08), (0.05, 0.1)], "graphite", 12, lv=1)
    for s in (-1, 1):
        g.span(sorted((s * 0.07, s * 0.1)), (-0.03, 0.27), (-0.035, 0.035), "graphite", lv=1)
    g.span((-0.085, 0.085), (-0.02, 0.03), (-0.028, 0.028), "graphite", lv=1)
    d = move(r, "Antennenschuessel", (c.x, c.y + 0.69, c.z), m, "Turn", X, 14, "swing", "dish nods while the station works", 1)
    g = pen(d).shift(c.x, c.y + 0.69, c.z).sub(Matrix.Rotation(math.radians(-35), 4, 'X'))
    g.tube((-0.115, 0, 0), (0.115, 0, 0), 0.016, "chrome", 8, lv=1)
    g.shell((0, 0, 0), Z, [(0.03, 0.02), (0.15, 0.055), (0.225, 0.12), (0.215, 0.13), (0.14, 0.075), (0.03, 0.045)], "steel_light", 18, lv=2)
    g.solid((0, 0, -0.03), Z, [(0.045, 0), (0.045, 0.07), (0.012, 0.09), (0.012, 0.2), (0.03, 0.21), (0.03, 0.235)], "safety", 10, lv=1)


# ------------------------------------------------------------------ build
def build(r):
    base = core(r)
    p = pad(r, base)
    mark = next(q for q in r.parts if q.name == "Stufe2")
    b = r.part("AuslassB", pivot=(-2.36, 1.0, 0), parent=mark)
    tunnel(r, b, 1, -1)
    outlet(r, b, 1, (-OUT_X, 0), (-1, 0), "Port_Out_B", FL)
    colliders(r)


def colliders(r):
    r.collider("Sockel", (0, FL / 2, 0), (5.9, FL, 5.9))
    r.collider("Kern", (0, 1.55, 0), (3.02, 2.62, 3.02))
    r.collider("Anzeige", (0, 1.22, 1.6), (0.76, 0.76, 0.2))
    e = 2 * PAD_R * T8
    r.collider("PlatzX", (0, 3.08, 0), (2 * PAD_R, 0.44, e))
    r.collider("PlatzZ", (0, 3.08, 0), (e, 0.44, 2 * PAD_R))
    r.collider("PlatzM", (0, 3.08, 0), (3.46, 0.44, 3.46))
    r.collider("AuslassA", (2.27, 1.07, 0), (1.46, 1.66, 0.84))
    r.collider("AuslassB", (-2.27, 1.07, 0), (1.46, 1.66, 0.84))
    r.collider("Pult", (CONSOLE_X, 0.72, 2.7), (0.9, 0.96, 0.4))
    r.collider("Pultdeckel", (CONSOLE_X, 1.3, 2.55), (0.86, 0.24, 0.14))
    r.collider("Lampe", (LAMP[0], 1.15, LAMP[2]), (0.34, 1.9, 0.34))
    r.collider("Leiter", (0, 2.08, -2.72), (0.56, 3.68, 0.2))
    d = BR * 0.7071
    r.collider("Saugarm", (d, 3.4, d), (0.3, 0.6, 0.3))
    r.collider("Leuchtfeuer", (d, 3.3, -d), (0.3, 0.5, 0.3))
    r.collider("Antenne", (-d, 3.55, -d), (0.4, 0.9, 0.4))
