"""g16 Materialsilo (Building_Silo): 2 x 2 cells (4 x 4 m), 9 m tall, stores ONE material (plan LOGISTIKNETZ, #297).

Unity space, metres, +z = front (console, status lamp, gauge), +x = outlet A, -x = outlet B (from level 2 on: its housing, its beam tunnel and
its shutter hang below "Stufe2"; below level 2 the tunnel ends in a blind flange).

Silhouette   four riveted columns carry a sixteen sided steel barrel that hangs free above the plinth; the hopper cone, the cellular wheel
             and the beam tunnel below it stay open to view. On top a bevelled head with the intake crown: four petals that stand up like
             a flower while material arrives, two vent stacks and a beacon.
Materials    bare steel in three tones (barrel, columns, plinth), cast iron for frames and hinges, orange only for collars, moving parts and
             warnings, cyan = operating light, outlets in their own colours.
Function     the material falls through the crown, the cellular wheel portions it into the beam tunnel, where a tractor beam whirls the
             lumps to the outlet lens (no belts, no screw). The front carries a gauge cassette 5 m tall: a ladder of 16 rollers lights up
             from the bottom to the top, beside it a pointer on its rail and, on the other side, the counterweight that sinks.

Moving parts (signal of BuildingRig)
  Fill    Walze0..15 gauge rollers (delay 1); Schwimmer pointer carriage; Gegengewicht counterweight; Zeiger dial at the back
  Work    Einlassblatt0..3 petals of the intake; Zellenrad; Foerderstrahl0/1 whirling lumps in the beam tunnel; Auslassschieber0/1
          shutters; Linse0/1 lens rings; Ruettler shaker on the cone; Entlueftung0/1 lids of the vent stacks; Warnleuchte
  Power   Strahlring catcher ring round the intake; Luefter0/1 fans of the vent stacks' louvres
  Door    Pultklappe cover of the console; Schaltschranktuer door of the switch cabinet behind the silo

Rest pose = empty, idle, closed.
"""
import math

from mathutils import Matrix, Vector

from g16_formen import (Form, K, X, Y, Z, bone_frame, cut_rect, beacon, console, dial, front, ladder, lamp, level_marks, lying, move, outlet, pen, pipe,
                        plan, plinth, railing, rollers, wall)

NAME = "Building_Silo"
DESCRIPTION = ("Materialsilo 4 x 4 m, 9 m hoch, fuer EIN Material: sechzehnseitige Stahltrommel in vier Saeulen, darunter offen der Trichter mit "
               "Zellenrad und Strahltunnel zu den Auslaessen A (+x, Port_Out) und B (-x, ab Stufe 2); vorn eine 5 m hohe Fuellanzeige aus 16 "
               "Leuchtwalzen mit Zeiger und Gegengewicht, oben der Einlass mit vier Blaettern (Port_In), Leiter mit Korb. Bewegte Teile siehe moving.")
SIZE = 9.0
FOOTPRINT = (4.0, 4.0)
HEIGHT = 9.0
LEVELS = 3
PARTS = ("Silo", "Unterbau", "Auslass", "AuslassB", "Trichter")
ANCHORS = ("Port_In", "Port_Out_B")
AO_REACH = 0.4
BUDGET = (60600, 21200, 4840)

FL = 0.24                          # plinth top
AP = 1.36                          # flat distance of the barrel's core
SIDE = 2 * AP * math.tan(math.radians(11.25))
COL = 1.5                          # distance of the four columns (on the diagonals)
BOTTOM, TOP = 2.42, 7.92           # barrel
COURSES = ((2.60, 3.80), (3.93, 5.16), (5.29, 6.52), (6.65, 7.80))
DECK = 8.35
OUT_Y = 1.0
OUT_X = 1.54                       # back plane of the outlets (port at 2.3)
CONSOLE_Z = 1.95                   # front edge of the desk
LAMP = (-1.62, 2.35, 1.62)
G0, PITCH, ROLLS = 3.0, 0.3, 16    # gauge: lowest roller, distance, number

CLEAR = (
    ("beam to Port_Out", (2.04, 0.8, -0.2), (2.6, 1.2, 0.2), ()),
    ("beam to Port_Out_B", (-2.6, 0.8, -0.2), (-2.04, 1.2, 0.2), ()),
    ("beam to Port_In", (-0.4, 8.98, -0.4), (0.4, 9.6, 0.4), ()),
    ("player at the console", (-0.55, FL + 0.05, 2.04), (0.55, 2.1, 2.6), ()),
)
VIEWS = (
    ("vorne", (-8.4, 5.2, 11.0), (0.0, 4.3, 0.0), 40, (-1.2, 0, 2.7, 200)),
    ("rechts", (11.6, 5.6, 7.0), (0.0, 4.3, 0.0), 40, (2.9, 0, 1.4, 250)),
    ("hinten", (8.0, 6.4, -10.6), (0.0, 4.3, 0.0), 40, (2.2, 0, -2.4, 30)),
    ("oben", (-3.6, 13.4, 4.6), (0.0, 7.8, 0.0), 34, None),
    ("unten", (4.6, 1.9, 4.4), (0.0, 1.35, 0.0), 44, (2.9, 0, -1.7, 250)),
    ("pult", (1.7, 2.3, 5.2), (0.0, 1.5, 1.4), 44, None),
)
WORK_VIEWS = (
    ("vorne", (-8.4, 5.2, 11.0), (0.0, 4.3, 0.0), 40, None),
    ("oben", (-3.4, 11.4, 3.6), (0.0, 8.2, 0.0), 40, None),
    ("unten", (3.2, 2.6, 4.9), (0.0, 1.5, 0.0), 46, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.6, "fill": 0.62}
WORK_SECONDS = 0.35

AUDIT_GROUPS = (
    {"name": "Fuellen, Arbeit, Spieler nah", "poses": tuple(
        dict(name=f"fill {f} {t} s", signals={"power": 1, "working": 1, "door": 1, "fill": f}, seconds=t)
        for f, t in ((0.0, 0.3), (0.2, 0.7), (0.45, 1.1), (0.7, 1.6), (0.95, 2.1), (1.0, 2.9)))},
)


# ------------------------------------------------------------------ frames
def normal(k):
    a = math.radians(22.5 * k)
    return Vector((math.sin(a), 0.0, math.cos(a)))


def facet(part, k, d=AP):
    """Side k of the barrel (0 = front, 4 = +x, 8 = back, 12 = -x): u along the side, v up, w outwards from the core."""
    n = normal(k)
    return wall(part, (n.x, n.z), d)


def corner(k, d):
    """Corner between the sides k and k + 1 at the flat distance d."""
    n = normal(k + 0.5) * (d / math.cos(math.radians(11.25)))
    return n.x, n.z


def ring16(d):
    return [corner(k, d) for k in range(16)]


def wrap(p, k0, k1, d0, d1, y0, y1, color, lv=1):
    """Band round the sides k0..k1 (one body), from the flat distance d0 to d1."""
    secs = []
    for k in range(k0 - 1, k1 + 1):
        (a, b), (c, d) = corner(k, d0), corner(k, d1)
        secs.append([(a, y0, b), (c, y0, d), (c, y1, d), (a, y1, b)])
    pen(p).loft(secs, color, lv=lv)


# ------------------------------------------------------------------ plinth, columns, cone
def base(r):
    p = r.part("Unterbau")
    plinth(r, p, 1.95, 1.95, FL, 0.42, tread=((-0.5, 0.5, 1.42, 1.8), (0.62, 1.32, 1.42, 1.8), (-1.8, -1.42, -1.0, -0.5), (1.42, 1.8, 0.5, 1.0)))
    b = pen(p)
    # four riveted columns on the diagonals: foot plate with stiffeners, I section up to the head
    for k in range(4):
        a = 45 + 90 * k
        n = Vector((math.sin(math.radians(a)), 0, math.cos(math.radians(a))))
        f = wall(p, (n.x, n.z), COL)
        f.girder((0, FL - 0.02, 0), (0, 8.06, 0), 0.24, 0.24, "steel_light", 0.24, 0.14, up=(0, 0, 1), lv=2)
        f.span((-0.2, 0.2), (FL - 0.01, FL + 0.045), (-0.2, 0.18), "graphite", 0.008, lv=1)
        for s in (-1, 1):
            f.plate([(s * 0.03, FL + 0.03), (s * 0.18, FL + 0.03), (s * 0.03, FL + 0.32)], -0.012, 0.012, "steel_deep", lv=1)
            for w in (-0.155, 0.14):
                f.solid((s * 0.155, FL + 0.035, w), Y, [(0.03, 0), (0.03, 0.024), (0.015, 0.045)], "iron", 6)
        # head of the column
        f.plate(cut_rect(-0.15, 0.15, 7.83, 8.13, 0.05), -0.16, 0.155, "graphite", 0.012, lv=2)
        f.plate(cut_rect(-0.165, 0.165, 7.9, 8.0, 0.02), -0.175, 0.17, "safety", 0.008, lv=1)
        # warning sleeve in reach of vehicles
        f.span((-0.128, 0.128), (0.69, 1.18), (0.105, 0.128), "graphite_dark", lv=1)
        for i in range(3):
            f.plate([(-0.12, 0.76 + i * 0.12), (0.12, 0.70 + i * 0.12 + 0.12), (0.12, 0.76 + i * 0.12 + 0.12), (-0.12, 0.82 + i * 0.12)], 0.122, 0.135, "hazard")
        for v in (1.45, 2.05):
            for s in (-1, 1):
                f.screw((s * 0.08, v, 0.12), Z, 0.013)
    # ring beam that carries the barrel, knee braces
    q = plan(p)
    for k in range(4):
        n = ((0, 1), (1, 0), (0, -1), (-1, 0))[k]
        f = wall(p, n, 1.045)
        f.girder((-0.96, 2.23, 0), (0.96, 2.23, 0), 0.2, 0.13, "steel_deep", 0.26, 0.16, lv=2)
        for s in (-1, 1):
            f.strut((s * 0.99, 1.62, 0), (s * 0.52, 2.16, 0), 0.07, 0.07, "graphite", lv=1)
            f.solid((s * 0.5, 2.225, 0.01), Z, [(0.05, 0), (0.05, 0.068)], "safety", 8)
    # hopper cone: sixteen sided like the barrel, ribs on the corners, collar at the neck
    b.loft([[(x, y, z) for x, z in ring16(d)] for d, y in ((0.3, 1.58), (0.3, 1.66), (AP - 0.03, 2.45))], "steel_mid", lv=2)
    for k in range(8):
        (x0, z0), (x1, z1) = corner(2 * k, 0.33), corner(2 * k, AP - 0.05)
        d = Vector((x1 - x0, 0, z1 - z0)).normalized()
        g = Form(p, bone_frame((0, 0, 0), d, Y, d.cross(Vector(Y))))
        g.plate([(0.28, 1.70), (0.345, 1.66), (1.37, 2.4), (1.28, 2.4)], -0.014, 0.014, "graphite", lv=1)
    q.band(ring16(0.385), ring16(0.28), 1.61, 1.675, "safety", 0.006, lv=1)
    q.band(ring16(0.42), ring16(0.28), 1.535, 1.585, "graphite", 0.006, lv=1)
    b.screws((0, 1.585, 0), Y, 0.405, 12, 0.012)
    shaker(r, p)
    return p


def shaker(r, p):
    """Unbalanced shaker on the cone, front right between the columns and the console."""
    a = math.radians(22.5)
    slope = Vector((AP - 0.33, 2.45 - 1.66)).normalized()
    out = Vector((math.sin(a), 0, math.cos(a)))
    up = (out * slope.x + Vector((0, slope.y, 0))).normalized()
    t = Vector((0, 1, 0)).cross(out)
    n = t.cross(up)
    o = out * 0.86 + Vector((0, 1.66 + (0.86 - 0.3) * 0.79 / 1.03, 0))
    f = Form(p, bone_frame(o, t, up, n))
    f.plate(cut_rect(-0.13, 0.13, -0.17, 0.17, 0.04), -0.02, 0.03, "graphite", 0.006, lv=1)
    f.solid((0, 0, 0.02), Z, [(0.1, 0), (0.1, 0.12), (0.075, 0.14)], "steel_light", 14, lv=1)
    for i in range(2):
        f.shell((0, 0, 0.02), Z, [(0.09, 0.03 + i * 0.045), (0.114, 0.03 + i * 0.045), (0.114, 0.045 + i * 0.045), (0.09, 0.045 + i * 0.045)], "graphite", 14)
    w = move(r, "Ruettler", f.at((0, 0, 0.195)), p, "Spin", n, 360, "working", "unbalanced shaker loosens material in the cone while the silo works", 1)
    g = Form(w, f.m).shift(0, 0, 0.195)
    g.tube((0, 0, -0.045), (0, 0, 0.026), 0.022, "chrome", 8, lv=1)
    g.shell((0, 0, 0), Z, [(0.088, -0.014), (0.115, -0.014), (0.115, 0.014), (0.088, 0.014)], "safety", 18, lv=1)
    half = [(0.096 * math.cos(math.radians(q)), 0.096 * math.sin(math.radians(q))) for q in range(200, 341, 20)]
    g.plate(half + [(0.018, -0.008), (-0.018, -0.008)], -0.009, 0.009, "graphite", lv=1)
    for q in (35, 145):
        c, s = math.cos(math.radians(q)), math.sin(math.radians(q))
        g.strut((0.012 * c, 0.012 * s, 0), (0.094 * c, 0.094 * s, 0), 0.014, 0.018, "steel_mid", up=(0, 0, 1))


# ------------------------------------------------------------------ cellular wheel, beam tunnel, outlets
def tunnel(p, s):
    """Open beam tunnel from the wheel house (x = s * 0.36) to the outlet housing: four bars, coil rings with light."""
    b = pen(p)
    for a in (45, 135, 225, 315):
        c, d = 0.255 * math.cos(math.radians(a)), 0.255 * math.sin(math.radians(a))
        b.tube((s * 0.33, OUT_Y + c, d), (s * 1.51, OUT_Y + c, d), 0.022, "steel_light", 8, lv=1)
    for i, x in enumerate((0.56, 0.86, 1.16)):
        b.shell((s * x, OUT_Y, 0), X, [(0.212, -0.04), (0.3, -0.04), (0.3, 0.04), (0.212, 0.04)], "graphite", 20, lv=1)
        b.shell((s * x, OUT_Y, 0), X, [(0.285, -0.016), (0.314, -0.016), (0.314, 0.016), (0.285, 0.016)], "glow_cyan", 20, lv=1)
        b.box((s * x, OUT_Y - 0.31, 0), (0.1, 0.07, 0.16), "steel_deep", lv=1)
        b.span((s * x - 0.03, s * x + 0.03), (FL - 0.01, OUT_Y - 0.33), (-0.05, 0.05), "steel_deep", lv=1)
    b.solid((s * 1.42, OUT_Y, 0), (s, 0, 0), [(0.33, 0), (0.33, 0.07)], "graphite", 20, lv=1)
    b.screws((s * 1.42, OUT_Y, 0), (-s, 0, 0), 0.305, 8, 0.012)


def whirl(r, p, i, s):
    """Lumps that a tractor beam whirls through the tunnel: a helix round a thin beam."""
    w = move(r, f"Foerderstrahl{i}", (s * 0.9, OUT_Y, 0), p, "Spin", (s, 0, 0), 200, "working",
             f"lumps whirl in the beam to outlet {'AB'[i]} while material leaves", 1)
    b = pen(w)
    b.tube((s * 0.4, OUT_Y, 0), (s * 1.38, OUT_Y, 0), 0.026, "glow_cyan", 8, lv=1)
    n = (9, 5, 0)[r.lod]
    ro = 0.07 if r.lod == 0 else 0.058                    # coarse lumps must still touch the beam
    for k in range(n):
        t = (k + 0.5) / n
        a = 2 * math.pi * 1.5 * t
        size = 0.074 + 0.012 * ((k * 5) % 3)
        b.rock((s * (0.44 + 0.9 * t), OUT_Y + ro * math.cos(a), ro * math.sin(a)), (size, size * 0.9, size * 0.95),
               ("ore_rust", "ore_stone", "ore_earth")[k % 3], 60 + k + 20 * i, lv=1)


def handling(r, under):
    p = r.part("Auslass", parent=under)
    b = pen(p)
    # wheel house: two cheeks with bearings, half shroud, box round the start of the tunnel
    wy = 1.33
    for s in (-1, 1):
        b.solid((0, wy, s * 0.31), (0, 0, s), [(0.225, 0), (0.225, 0.045), (0.2, 0.06)], "graphite", 20, lv=2)
        b.solid((0, wy, s * 0.31), (0, 0, s), [(0.075, 0.045), (0.075, 0.085), (0.05, 0.1)], "safety", 10, lv=1)
        b.screws((0, wy, s * 0.37), (0, 0, s), 0.15, 6, 0.012)
        b.box((s * 0.265, 1.32, 0), (0.03, 0.45, 0.66), "steel_mid", lv=2)
    b.box((0, 1.045, 0), (0.74, 0.17, 0.72), "steel_mid", bevel=0.012, lv=2)
    b.box((0, 0.9, 0), (0.7, 0.18, 0.66), "steel_deep", bevel=0.012, lv=2)
    for sz in (-1, 1):
        for sx in (-1, 1):
            b.span(sorted((sx * 0.2, sx * 0.28)), (FL - 0.01, 0.83), sorted((sz * 0.2, sz * 0.28)), "graphite", lv=2)
        f = wall(p, (0, sz), 0.36)
        f.light((-0.26, 0.26), (1.035, 1.055), 0.0, lv=1)
    wheel = move(r, "Zellenrad", (0, wy, 0), p, "Spin", Z, 120, "working", "cellular wheel portions the material into the beam tunnel", 1)
    w = pen(wheel)
    w.tube((0, wy, -0.32), (0, wy, 0.32), 0.05, "chrome", 12, lv=1)
    for k in range(8):
        h = w.sub(Matrix.Translation((0, wy, 0)) @ Matrix.Rotation(math.radians(22.5 + 45 * k), 4, 'Z'))
        h.plate([(0.03, -0.007), (0.18, -0.01), (0.188, 0.02), (0.168, 0.012), (0.03, 0.007)], -0.292, 0.292, "safety" if k % 2 else "steel_light", lv=1)
    tunnel(p, 1)
    whirl(r, p, 0, 1)
    outlet(r, p, 0, (OUT_X, 0), (1, 0), "Port_Out", FL)
    # blind flange for outlet B on the wheel house
    b.solid((-0.36, OUT_Y, 0), (-1, 0, 0), [(0.2, 0), (0.2, 0.05), (0.17, 0.065)], "graphite", 20, lv=1)
    b.screws((-0.41, OUT_Y, 0), (-1, 0, 0), 0.18, 6, 0.012)
    # drive with its belt guard on the back of the wheel house
    b.box((0.0, 1.05, -0.56), (0.3, 0.26, 0.4), "steel_light", bevel=0.02, lv=1)
    for i in range(4):
        b.box((0.0, 1.05, -0.45 - i * 0.075), (0.33, 0.29, 0.022), "graphite")
    b.hose([(0.1, 1.05, -0.74), (0.1, 1.05, -0.92), (0.34, FL + 0.05, -1.05), (0.75, FL + 0.035, -1.35), (1.3, FL + 0.035, -1.42)], 0.024, "hose", 0.12, 6)


def outlet_b(r):
    mark = next(q for q in r.parts if q.name == "Stufe2")
    p = r.part("AuslassB", pivot=(-OUT_X, OUT_Y, 0), parent=mark)
    tunnel(p, -1)
    whirl(r, p, 1, -1)
    outlet(r, p, 1, (-OUT_X, 0), (-1, 0), "Port_Out_B", FL)


# ------------------------------------------------------------------ barrel
def barrel(r):
    p = r.part("Silo")
    q = plan(p)
    b = pen(p)
    q.plate(ring16(AP), BOTTOM, TOP + 0.02, "steel_mid" if r.lod == 2 else "graphite", lv=2)
    hidden = (2, 6, 10, 14)                                 # sides behind the columns
    for c, (y0, y1) in enumerate(COURSES):
        for k in range(16):
            if k == 0:
                continue
            f = facet(p, k)
            hw = SIDE / 2 + 0.004
            color = "steel_mid" if (k + c) % 2 else "steel_light"
            if k in hidden:
                f.span((-hw + 0.02, hw - 0.02), (y0, y1), (-0.01, 0.026), "steel_deep", lv=1)
                continue
            if k in (1, 15):                                # the cassette covers the front half of these two
                s = 1 if k == 1 else -1
                f.span(sorted((s * -0.02, s * (hw - 0.018))), (y0, y1), (-0.01, 0.036), color, lv=1)
                continue
            f.plate(cut_rect(-hw + 0.018, hw - 0.018, y0, y1, 0.05), -0.01, 0.038, color, 0.008, lv=1)
            for u in (-hw + 0.075, hw - 0.075):
                for v in (y0 + 0.08, y1 - 0.08):
                    f.screw((u, v, 0.038), Z, 0.016)
    # collars between the courses: orange at the ends, dark in between
    for i, (y0, y1) in enumerate(((2.44, 2.575), (3.825, 3.905), (5.185, 5.265), (6.545, 6.625), (7.825, 7.93))):
        end = i in (0, 4)
        wrap(p, 2, 14, AP - 0.03, AP + (0.075 if end else 0.06), y0, y1, "safety" if end else "graphite", lv=2)
        for k in ((2, 6, 10, 14) if i < 4 else ()):         # saddles that tie the barrel to the columns
            f = facet(p, k)
            f.span((-0.15, 0.15), (y0 - 0.035, y1 + 0.035), (0.01, 0.16), "steel_deep", 0.006, lv=1)
            for s in (-1, 1):
                f.span(sorted((s * 0.135, s * 0.165)), (y0 - 0.05, y1 + 0.05), (0.03, 0.235), "safety" if end else "graphite", lv=0)
    # light bands on the sides
    for k in (4, 12):
        f = facet(p, k)
        for y in (3.2, 7.2):
            f.light((-0.16, 0.16), (y - 0.012, y + 0.012), 0.038, lv=1, glow_lv=1)
    sides(r, p)
    gauge(r, p)
    head(r, p)
    return p


def sides(r, p):
    """What the barrel carries: louvres, material sign, riser pipes, cable tray."""
    for k in (4, 12):
        f = facet(p, k)
        f.vent((-0.19, 0.19), (4.3, 4.78), (0.032, 0.075), 6, lv=0)
        # sign of the store: one big cell = one material
        f.plate(cut_rect(-0.2, 0.2, 5.62, 6.2, 0.06), 0.03, 0.058, "graphite_dark", 0.005, lv=1)
        hx = [(0.155 * math.cos(math.radians(60 * h + 30)), 5.91 + 0.155 * math.sin(math.radians(60 * h + 30))) for h in range(6)]
        hi = [(0.115 * math.cos(math.radians(60 * h + 30)), 5.91 + 0.115 * math.sin(math.radians(60 * h + 30))) for h in range(6)]
        f.band(hx, hi, 0.05, 0.078, "safety", lv=1)
        f.plate([(u * 0.72, 5.91 + (v - 5.91) * 0.72) for u, v in hi], 0.05, 0.07, "glow_cyan", lv=1)
    # riser pipes at the rear right: exhaust of the wheel house and compressed air
    f = facet(p, 5)
    pipe(f, [(-0.08, 2.25, -0.55), (-0.08, 2.25, 0.16), (-0.08, 7.99, 0.16), (-0.08, 8.27, -0.16)], 0.095, "steel_light",
         [(-0.08, v, 0.03, 0.17) for v in (2.95, 4.4, 5.75, 7.1)], 0.16, 12, lv=1)
    for v in (3.55, 5.0, 6.3):                              # flanged joints of the big riser
        f.shell((-0.08, v, 0.16), Y, [(0.085, 0), (0.12, 0), (0.12, 0.028), (0.085, 0.028)], "graphite", 12, lv=1)
        f.shell((-0.08, v + 0.036, 0.16), Y, [(0.085, 0), (0.12, 0), (0.12, 0.028), (0.085, 0.028)], "graphite", 12, lv=1)
    pipe(f, [(0.12, 2.2, -0.4), (0.12, 2.2, 0.085), (0.12, 7.99, 0.085), (0.12, 8.2, -0.1)], 0.026, "safety", (), 0.08, 6, lv=0)
    # cable tray at the rear left
    f = facet(p, 11)
    f.span((-0.13, 0.13), (2.5, 7.9), (0.03, 0.082), "steel_deep", lv=1)
    for i in range(3):
        f.tube((-0.075 + i * 0.075, 2.42, 0.098), (-0.075 + i * 0.075, 7.96, 0.098), 0.022, ("hose", "graphite", "hose")[i], 6, chamfer=0)
    for v in (2.9, 3.6, 4.55, 5.6, 6.2, 7.1):
        f.span((-0.145, 0.145), (v - 0.025, v + 0.025), (0.06, 0.13), "steel_mid")


    manhole(facet(p, 3), 4.45)
    probes(p)
    # dial on the rear side, read from the ground beside the ladder
    f = facet(p, 7)
    f.plate(cut_rect(-0.2, 0.2, 2.9, 3.42, 0.06), 0.03, 0.062, "graphite_dark", 0.005, lv=1)
    dial(r, p, f.shift(0, 0, 0.066), 3.16, 0.15, hint="dial at the back: from empty over the top to full")
    f.vent((-0.13, 0.13), (4.3, 4.76), (0.032, 0.075), 4)
    f = facet(p, 9)
    f.vent((-0.13, 0.13), (4.3, 4.76), (0.032, 0.075), 4)
    f.plate(cut_rect(-0.17, 0.17, 2.95, 3.45, 0.05), 0.03, 0.056, "graphite", 0.005, lv=1)
    f.warn((-0.12, 0.12), (3.0, 3.09), 0.056, 4)
    f.chevron((0, 3.22), 0.1, (0.05, 0.068), "hazard")
    f.chevron((0, 3.31), 0.1, (0.05, 0.068), "hazard")
    # rivet rows beside the collars
    for k in (3, 4, 5, 7, 8, 9, 11, 12, 13):
        f = facet(p, k)
        for v in (2.508, 3.865, 5.225, 6.585, 7.878):
            w = 0.075 if v in (2.508, 7.878) else 0.06
            for u in (-0.2, 0.2):
                f.screw((u, v, w), Z, 0.014)


def manhole(f, y):
    """Round inspection hatch with hinge and hand wheel."""
    f.solid((0, y, 0.03), Z, [(0.225, 0), (0.225, 0.045), (0.2, 0.06)], "graphite", 20, lv=1)
    f.solid((0, y, 0.08), Z, [(0.182, 0), (0.182, 0.03), (0.15, 0.052), (0.06, 0.06)], "steel_light", 20, lv=1)
    f.screws((0, y, 0.1), Z, 0.162, 8, 0.012)
    f.span((-0.245, -0.12), (y - 0.05, y + 0.05), (0.06, 0.122), "graphite", 0.006, lv=1)
    f.tube((0, y, 0.12), (0, y, 0.2), 0.016, "chrome", 8)
    f.torus((0, y, 0.19), Z, 0.085, 0.012, "safety", 18, 6)
    for k in range(3):
        a = math.radians(120 * k + 30)
        f.tube((0, y, 0.19), (0.083 * math.cos(a), y + 0.083 * math.sin(a), 0.19), 0.009, "safety", 5, chamfer=0)


def probes(p):
    """Level probes on the viewer's right: a box at every course, joined by one conduit."""
    f = facet(p, 13)
    f.tube((0.09, 2.7, 0.07), (0.09, 7.62, 0.07), 0.018, "hose", 6, chamfer=0, lv=1)
    for i, y in enumerate((3.2, 4.55, 5.9, 7.22)):
        f.span((-0.09, 0.15), (y - 0.13, y + 0.13), (0.03, 0.105), "graphite", 0.008, lv=1)
        f.solid((-0.03, y, 0.1), Z, [(0.06, 0), (0.06, 0.03), (0.045, 0.044)], "steel_light", 12, lv=1)
        f.solid((-0.03, y, 0.135), Z, [(0.028, 0), (0.028, 0.018), (0.014, 0.026)], "glow_cyan", 8, lv=1)
        f.span((0.06, 0.12), (y - 0.08, y - 0.055), (0.1, 0.114), "glow_amber")
        f.span((0.06, 0.12), (y + 0.02, y + 0.08), (0.1, 0.114), "safety")


def gauge(r, p):
    """Cassette on the front: rollers in the middle, pointer on the viewer's left, counterweight on the right."""
    f = facet(p, 0)
    v0, v1 = 2.72, 7.80
    H = 0.5
    f.span((-H + 0.02, H - 0.02), (v0 + 0.02, v1 - 0.02), (-0.1, 0.03), "graphite_dark", lv=1)
    for s in (-1, 1):
        f.span(sorted((s * (H - 0.045), s * H)), (v0, v1), (-0.14, 0.215), "steel_mid", 0.008, lv=2)
        f.span(sorted((s * 0.183, s * 0.207)), (v0 + 0.03, v1 - 0.03), (0.02, 0.2), "steel_deep", lv=2)
        f.span(sorted((s * (H - 0.012), s * (H + 0.012))), (v0 + 0.35, v1 - 0.35), (0.12, 0.16), "glow_cyan", lv=1)
        # rail and rope of the runner
        f.tube((s * 0.315, v0 + 0.03, 0.062), (s * 0.315, v1 - 0.03, 0.062), 0.013, "chrome", 6, chamfer=0, lv=1)
        f.tube((s * 0.255, v0 + 0.03, 0.06), (s * 0.255, v1 - 0.03, 0.06), 0.006, "iron", 5, chamfer=0)
        for i in range(17):                              # scale beside the rollers
            v = G0 - PITCH / 2 + i * PITCH
            f.span(sorted((s * 0.4, s * (0.43 if i % 4 else 0.448))), (v - 0.007, v + 0.007), (0.022, 0.042), "hull" if i % 4 else "safety")
        for v in (v0 + 0.62, 5.27, v1 - 0.62):
            f.screw((s * (H - 0.0225), v, 0.215), Z, 0.013)
    for y0, y1, c in ((v0 - 0.07, v0 + 0.05, "safety"), (v1 - 0.05, v1 + 0.07, "safety")):
        f.plate(cut_rect(-H - 0.03, H + 0.03, y0, y1, 0.03), -0.17, 0.235, c, 0.01, lv=2)
    f.span((-H - 0.012, H + 0.012), (5.2, 5.26), (-0.13, 0.02), "graphite", lv=0)
    # rope pulleys under the top bar
    for s in (-1, 1):
        f.solid((s * 0.25, v1 - 0.09, 0.05), Z, [(0.04, 0), (0.04, 0.03)], "steel_light", 12)
    for k in range(ROLLS - 1):                             # bars behind the gaps: no light of the hidden halves shines through
        v = G0 + (k + 0.5) * PITCH
        f.span((-0.19, 0.19), (v - 0.03, v + 0.03), (0.02, 0.09), "steel_deep", lv=2)
    rollers(r, p, f, "Walze", 0, ROLLS, G0, PITCH, 0.125, 0.168, w=0.18)
    way = PITCH * (ROLLS - 1)
    c = move(r, "Schwimmer", f.at((-0.31, G0 - 0.02, 0.12)), p, "Slide", Y, way, "fill", "pointer carriage: stands beside the highest lit roller", 3, bright=True)
    g = Form(c, f.m)
    y = G0 - 0.02
    g.span((-0.385, -0.235), (y - 0.1, y + 0.1), (0.092, 0.2), "safety", 0.008, lv=1)
    for u in (-0.36, -0.275):
        g.span((u - 0.008, u + 0.008), (y - 0.07, y + 0.07), (0.048, 0.1), "graphite")
    g.plate([(-0.375, y - 0.085), (-0.3, y - 0.085), (-0.217, y), (-0.3, y + 0.085), (-0.375, y + 0.085)], 0.19, 0.232, "glow_amber", lv=1)
    m = move(r, "Gegengewicht", f.at((0.31, G0 + way, 0.12)), p, "Slide", Y, -way, "fill", "counterweight of the pointer sinks while the silo fills", 3, bright=True)
    g = Form(m, f.m)
    y = G0 + way - 0.02
    g.span((0.235, 0.385), (y - 0.14, y + 0.14), (0.092, 0.19), "steel_light", 0.008, lv=1)
    for u in (0.262, 0.36):
        g.span((u - 0.008, u + 0.008), (y - 0.1, y + 0.1), (0.048, 0.1), "graphite")
    for i in range(3):
        g.span((0.245, 0.375), (y - 0.1 + i * 0.075, y - 0.05 + i * 0.075), (0.18, 0.203), "graphite")


# ------------------------------------------------------------------ head
def head(r, p):
    b = pen(p)
    q = plan(p)
    b.loft([[(x, y, z) for x, z in ring16(d)] for d, y in ((AP + 0.05, TOP - 0.03), (AP + 0.05, TOP + 0.05), (1.17, DECK))], "steel_mid", lv=2)
    q.plate(ring16(1.14), DECK - 0.03, DECK + 0.02, "steel_deep", 0.008, lv=2)
    for k in range(16):
        (x0, z0), (x1, z1) = corner(k, AP + 0.045), corner(k, 1.165)
        b.hose([(x0, TOP + 0.05, z0), (x1, DECK, z1)], 0.018, "graphite", 0.0, 6, lv=0)
    for k in (0, 4, 12):                                    # plates on the slope
        n = normal(k)
        foot, tip = n * (AP + 0.05) + Vector((0, TOP + 0.05, 0)), n * 1.17 + Vector((0, DECK, 0))
        up = (tip - foot).normalized()
        t = Vector((0, 1, 0)).cross(n)
        f = Form(p, bone_frame(foot, t, up, t.cross(up)))
        L = (tip - foot).length
        f.plate(cut_rect(-0.21, 0.21, 0.05, L - 0.05, 0.05), -0.008, 0.02, "steel_light", 0.004, lv=1)
        f.vent((-0.14, 0.14), (0.09, L - 0.09), (0.012, 0.042), 3)
    # vent stacks at the front corners: louvred box, fan, lid that lifts while material arrives
    for i, s in enumerate((-1, 1)):
        x, z = s * 0.74, 0.62
        b.solid((x, DECK + 0.01, z), Y, [(0.162, 0), (0.162, 0.03)], "graphite", 16, lv=2)
        b.shell((x, DECK + 0.03, z), Y, [(0.1, 0), (0.125, 0), (0.125, 0.36), (0.1, 0.36)], "steel_light", 16, lv=2)
        b.shell((x, DECK + 0.05, z), Y, [(0.115, 0.2), (0.14, 0.2), (0.14, 0.245), (0.115, 0.245)], "safety", 16, lv=1)
        b.screws((x, DECK + 0.038, z), Y, 0.142, 6, 0.01)
        b.box((x, DECK + 0.325, z), (0.215, 0.012, 0.014), "graphite", rot=(0, 10, 0))
        fan = move(r, f"Luefter{i}", (x, DECK + 0.22, z), p, "Spin", Y, 300 * s, "power", "exhaust fan in the vent stack", 1)
        g = pen(fan)
        g.solid((x, DECK + 0.2, z), Y, [(0.024, 0), (0.024, 0.05), (0.012, 0.062)], "safety", 8, lv=1)
        for k in range(4):
            h = g.sub(Matrix.Translation((x, DECK + 0.222, z)) @ Matrix.Rotation(math.pi / 2 * k, 4, 'Y'))
            h.box((0.052, 0, 0), (0.07, 0.008, 0.05), "steel_light", rot=(28, 0, 0), lv=1)
        lid = move(r, f"Entlueftung{i}", (x, DECK + 0.41, z), p, "Slide", Y, 0.09, "working", "lid of the vent stack lifts while air streams out", 3)
        g = pen(lid)
        g.solid((x, DECK + 0.405, z), Y, [(0.165, 0), (0.165, 0.022), (0.06, 0.075), (0.02, 0.085)], "safety", 16, lv=2)
        for k in range(3):
            a = math.radians(120 * k + 40)
            g.tube((x + 0.085 * math.cos(a), DECK + 0.24, z + 0.085 * math.sin(a)), (x + 0.085 * math.cos(a), DECK + 0.415, z + 0.085 * math.sin(a)), 0.007, "chrome", 5, chamfer=0)
    beacon(r, p, "Warnleuchte", (0.86, DECK + 0.02, -0.42))
    # low rail round the deck, open at the ladder
    pts = [corner(k, 1.09) for k in (9, 10, 11, 12, 13)]
    railing(p, pts, DECK + 0.02, 0.4, step=2.0, knee=False, lv=0)
    pts = [corner(k, 1.09) for k in (2, 3, 4, 5, 6)]
    railing(p, pts, DECK + 0.02, 0.4, step=2.0, knee=False, lv=0)


def crown(r, silo):
    """Intake: square collar, four petals, turning catcher ring."""
    p = r.part("Trichter", parent=silo)
    q = plan(p)
    b = pen(p)
    a, h = 0.40, DECK + 0.15                                 # half opening, height of the hinges
    q.band(cut_rect(-0.5, 0.5, -0.5, 0.5, 0.07), cut_rect(-0.36, 0.36, -0.36, 0.36, 0.03), DECK + 0.005, h - 0.025, "steel_light", 0.012, lv=2)
    q.plate(cut_rect(-0.38, 0.38, -0.38, 0.38, 0.03), DECK + 0.0, DECK + 0.045, "graphite_dark", lv=1)
    q.band(cut_rect(-0.525, 0.525, -0.525, 0.525, 0.08), cut_rect(-0.47, 0.47, -0.47, 0.47, 0.055), DECK + 0.05, DECK + 0.085, "safety", 0.005, lv=1)
    for k in range(4):
        n = ((0, 1), (1, 0), (0, -1), (-1, 0))[k]
        N = Vector((n[0], 0, n[1]))
        t = Vector((0, 1, 0)).cross(N)
        hinge = N * (a + 0.035) + Vector((0, h, 0))
        for s in (-1, 1):                                    # hinge blocks on the collar
            f = wall(p, n, a + 0.035)
            f.span(sorted((s * 0.27, s * 0.31)), (h - 0.045, h + 0.022), (-0.018, 0.03), "graphite", lv=0)
        c = move(r, f"Einlassblatt{k}", hinge, p, "Turn", t, 78, "working", "petal of the intake crown stands up while material arrives", 3)
        g = Form(c, bone_frame(hinge, t, -N, Y))             # v = towards the middle, w = up
        L, W = a + 0.035, a - 0.012
        g.plate([(-W + 0.03, 0.03), (W - 0.03, 0.03), (0.02, L - 0.03), (-0.02, L - 0.03)], -0.01, 0.012, "safety" if k % 2 else "steel_light", 0.004, lv=2)
        g.plate([(-0.2, 0.065), (0.2, 0.065), (0.035, 0.27), (-0.035, 0.27)], 0.006, 0.026, "graphite", lv=1)
        g.tube((-0.255, 0, 0), (0.255, 0, 0), 0.016, "chrome", 8, lv=0)
        for s in (-1, 1):
            g.span(sorted((s * 0.13, s * 0.2)), (-0.012, 0.1), (-0.004, 0.02), "graphite")
        g.plate([(-0.03, 0.1), (0.03, 0.1), (0.008, 0.24), (-0.008, 0.24)], 0.02, 0.035, "glow_cyan", lv=1)
        g.plate([(-0.2, 0.05), (0.2, 0.05), (0.02, 0.36), (-0.02, 0.36)], -0.022, -0.006, "glow_cyan", lv=1)
    ring = move(r, "Strahlring", (0, DECK + 0.065, 0), p, "Spin", Y, 40, "power", "catcher ring for the beam turns round the intake", 1)
    g = pen(ring)
    g.shell((0, DECK, 0), Y, [(0.72, 0.042), (0.775, 0.042), (0.775, 0.08), (0.72, 0.08)], "graphite", 36, lv=1)
    for k in range(4):
        m = Matrix.Rotation(math.radians(90 * k + 45), 4, 'Y')
        h = g.sub(m)
        h.box((0.737, DECK + 0.0755, 0), (0.106, 0.087, 0.12), "safety", lv=1)
        h.solid((0.747, DECK + 0.115, 0), Y, [(0.022, 0), (0.016, 0.035), (0.006, 0.05)], "glow_cyan", 8, lv=1)
    r.anchor("Port_In", (0, 9.4, 0), p)
    return p


# ------------------------------------------------------------------ back and front
def rear(r, silo, under):
    f = facet(silo, 8)
    d = 1.72 - AP
    ladder(f, FL, 8.5, d, (2.95, 4.4, 5.85, 7.3), cage=(2.7, 7.95), over=((8.78, d - 0.12), (8.74, d - 0.42), (DECK + 0.01, d - 0.5)), gap=0.036)
    g = pen(under)
    for s in (-1, 1):
        g.strut((s * 0.21, 1.2, -1.708), (s * 0.4, 2.2, -1.1), 0.03, 0.03, "graphite", lv=0)
    # switch cabinet at the rear right corner
    c = Vector((1.545, 0, -1.545))
    n = Vector((1, 0, -1)).normalized()
    t = Vector((0, 1, 0)).cross(n)
    k = Form(under, bone_frame(c, t, Y, n))
    k.span((-0.2, 0.2), (FL - 0.01, 0.74), (-0.17, 0.12), "steel_mid", 0.012, lv=2)
    k.plate(cut_rect(-0.22, 0.22, 0.72, 0.775, 0.02, "cd"), -0.19, 0.165, "graphite", 0.006, lv=1)
    k.span((-0.17, 0.17), (0.3, 0.69), (0.114, 0.128), "graphite_dark", lv=1)
    for i in range(2):
        for j in range(4):
            k.span((-0.13 + j * 0.07, -0.085 + j * 0.07), (0.38 + i * 0.15, 0.46 + i * 0.15), (0.12, 0.139), ("steel_light", "safety", "steel_light", "graphite")[(i + j) % 4])
    hinge = k.at((-0.185, 0.5, 0.155))
    door = move(r, "Schaltschranktuer", hinge, under, "Turn", Y, -100, "door", "door of the switch cabinet swings open for a player nearby", 3)
    e = Form(door, k.m)
    e.plate(cut_rect(-0.18, 0.18, 0.29, 0.695, 0.03), 0.144, 0.162, "steel_light", 0.004, lv=1)
    e.warn((-0.12, 0.12), (0.59, 0.65), 0.162, 3)
    e.span((0.125, 0.145), (0.42, 0.53), (0.156, 0.182), "safety")
    for v in (0.38, 0.61):
        e.tube((-0.187, v - 0.035, 0.155), (-0.187, v + 0.035, 0.155), 0.022, "chrome", 6)


def face(r, under):
    console(r, under, 0.0, CONSOLE_Z, FL, (0.0, 1.05, 2.02))
    f = wall(under, (0, 1), 1.11)
    m = f.shift(0, 2.23, 0.03)
    f.span((-0.42, 0.42), (2.07, 2.39), (-0.02, 0.012), "steel_deep", lv=1)
    level_marks(r, under, m, 3)
    b = pen(under)
    x, y, z = LAMP
    b.solid((x, FL - 0.01, z), Y, [(0.13, 0), (0.13, 0.045), (0.07, 0.075)], "graphite", 12, lv=1)
    b.tube((x, FL + 0.03, z), (x, y - 0.25, z), 0.042, "steel_light", 10, lv=2)
    b.shell((x, 1.3, z), Y, [(0.035, 0), (0.062, 0), (0.062, 0.06), (0.035, 0.06)], "safety", 10)
    b.screws((x, FL + 0.035, z), Y, 0.105, 4, 0.013)
    lamp(r, under, LAMP)
    # conduit from the console to the wheel house
    b.hose([(-0.2, FL + 0.03, 1.62), (-0.2, FL + 0.03, 1.1), (-0.24, FL + 0.03, 0.6), (-0.24, FL + 0.03, 0.26)], 0.028, "hose", 0.1, 6)


# ------------------------------------------------------------------ build
def build(r):
    under = base(r)
    handling(r, under)
    s = barrel(r)
    crown(r, s)
    face(r, under)
    rear(r, s, under)
    outlet_b(r)
    colliders(r)


def colliders(r):
    # the proxies of the old model, unchanged
    r.collider("Sockel", (0, FL / 2, 0), (3.9, FL, 3.9))
    r.collider("Unterbau", (0, 1.345, 0), (2.62, 2.21, 2.62))
    r.collider("Silo", (0, 5.4, 0), (3.24, 5.9, 3.24))
    r.collider("Dach", (0, DECK + 0.3, 0), (2.5, 0.6, 2.5))
    r.collider("AuslassA", (1.78, 1.07, 0), (0.52, 1.66, 0.84))
    r.collider("AuslassB", (-1.78, 1.07, 0), (0.52, 1.66, 0.84))
    r.collider("Pult", (0.0, 0.72, 1.74), (1.12, 0.96, 0.56))
    r.collider("Pultdeckel", (0.0, 1.3, 1.6), (0.86, 0.24, 0.14))          # new: the open and the closed cover
    r.collider("Lampe", (LAMP[0], 1.2, LAMP[2]), (0.34, 2.0, 0.34))
    r.collider("Leiter", (0.0, 4.395, -1.72), (0.66, 8.31, 0.7))
    r.collider("Kasten", (1.55, 0.51, -1.55), (0.46, 0.54, 0.46))
