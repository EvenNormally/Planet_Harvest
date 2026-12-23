"""g06 Pufferlager (Building_Buffer): 4 x 4 m grid building, 4.5 m tall, the store between two tractor beam chains.

Unity space, metres, +z = front (console, lamp, dial), +x = outlet side, -x = place of the second outlet that the game adds from
level 2 on (BuildingModels.OutletStub at (-1.7, 1, 0)). The store shows what it holds: an eight sided steel cage whose four straight
sides are open bars, inside it the stored material rises with the fill level.

Silhouette   plinth with a cable trench - eight posts, four armoured corner walls, four barred windows - a bevelled hood with a
             six sided intake tub, two compactor rams like horns, two fans, a beacon and a signal arm that shows the fill from afar.
Materials    bare steel (steel_light, steel_mid, steel_deep), cast iron (graphite), orange only at the foot, the eaves, moving parts and
             warnings; cyan = operating light; the material in the cage carries the ore colours.

Moving parts (signal of BuildingRig)
  Fill    Pegel0_0..3 heap of material, four rings that telescope out of the tub; Pegel1_0..3 level column with a pointer on the
          front right wall; Zeiger dial on the front left wall; Vollmelder signal arm on the hood: hanging = empty, raised = full
  Work    Einlassklappe0..5 six flaps of the intake open downwards; Einlassrotor conical auger pulls the material in; Verteiler
          spreader arm under the ceiling levels the heap; Presse0/1 compactor rams; Zellenrad cellular wheel feeds the outlet;
          Auslassschieber gate in front of the beam port opens; Ausrichtring aims the outlet beam; Ruettler shakes the corner wall;
          Warnleuchte
  Power   Strahlring catcher ring round the intake, Luefter0/1, Lueftungsklappe0/1 vent flaps on the rear wall
  Door    Wartungsluke hatch to the switchgear at the back, Pultklappe cover of the console opens for the player

Rest pose = empty, idle, closed.
"""
import math

from mathutils import Matrix, Vector

from g04_formen import (Form, K, PLAN, X, Y, Z, back, bone_frame, cut_rect, beacon, fan, front, lamp, level_marks, move, pen, plan)  # noqa: F401

NAME = "Building_Buffer"
DESCRIPTION = ("Pufferlager 4 x 4 m: achteckiger Stahlkaefig mit sichtbarem Lagergut, das mit dem Fuellstand steigt; sechseckiger "
               "Einlass mit Klappen und Foerderschnecke (Port_In), Auslass mit Zellenrad, Schieber und Ausrichtring an +x (Port_Out), "
               "Pegelsaeule, Zeiger und Signalarm, zwei Pressen, zwei Luefter, Verteilerarm, Ruettler, Wartungsluke, Pult mit "
               "Klappe. Bewegte Teile siehe moving.")
SIZE = 4.0
FOOTPRINT = (4.0, 4.0)
HEIGHT = 4.5
LEVELS = 3
PARTS = ()
ANCHORS = ("Port_In",)
AO_REACH = 0.3
BUDGET = (48000, 16000, 3800)

FL = 0.30                          # plinth top
B, S = 1.42, 0.70                  # body: distance of the straight walls, half their width
T = math.tan(math.radians(22.5))
DIAG = (B + S) / math.sqrt(2)      # distance of the corner walls
DW = (B - S) / math.sqrt(2)        # half their width
SILL = {0: 1.02, 2: 1.98, 4: 1.50, 6: 1.46}      # lower edge of the four windows
HEAD, TOP, DECK = 3.06, 3.28, 3.66
RISE, SEG = 0.5, 0.60              # way of each telescope ring at full fill, height of a ring
HEAP = (1.16, 1.01, 0.86, 0.71)    # flat distance of the four rings of material
FUN = (0.0, -0.6)                  # x, z of the intake
LAMP = (-1.4, 2.5, 1.4)
CONSOLE = (1.15, 1.55)
OUT = 1.0                          # height of the outlet

CLEAR = (
    ("beam to Port_Out", (2.08, 0.8, -0.2), (2.6, 1.2, 0.2), ()),
    ("beam to Port_In", (-0.45, 4.58, -1.05), (0.45, 5.0, -0.15), ()),
    ("second outlet", (-1.95, 0.82, -0.18), (-1.455, 1.18, 0.18), ()),
    ("player at the console", (0.75, 0.32, 1.9), (1.55, 2.1, 2.4), ()),
)
VIEWS = (
    ("vorne", (-6.2, 4.0, 7.8), (0.0, 2.1, 0.1), 34, (-1.3, 0, 2.8, 200)),
    ("rechts", (7.4, 3.6, 5.6), (0.2, 2.1, 0.0), 34, (2.9, 0, 1.6, 250)),
    ("hinten", (6.0, 5.0, -7.4), (0.0, 2.1, 0.0), 34, (2.4, 0, -1.9, 30)),
    ("links", (-7.6, 3.4, -5.2), (0.0, 2.1, 0.0), 34, (-2.8, 0, -1.0, 90)),
    ("oben", (-3.6, 9.4, 5.0), (0.0, 3.0, -0.1), 34, None),
    ("pult", (2.2, 2.2, 4.6), (0.9, 1.5, 1.2), 42, None),
)
WORK_VIEWS = (
    ("vorne", (-6.2, 4.0, 7.8), (0.0, 2.1, 0.1), 34, None),
    ("rechts", (7.4, 3.6, 5.6), (0.2, 2.1, 0.0), 34, None),
    ("hinten", (6.0, 5.0, -7.4), (0.0, 2.1, 0.0), 34, None),
    ("oben", (-2.4, 7.4, 2.6), (0.0, 3.8, -0.4), 34, None),
    ("fenster", (0.5, 1.75, 3.6), (0.0, 2.0, 0.0), 52, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.6, "fill": 0.55}
WORK_SECONDS = 0.35

AUDIT_GROUPS = (
    {"name": "voll, Arbeit, Spieler am Pult", "poses": tuple(
        dict(name=f"fill {f} {t} s", signals={"power": 1, "working": 1, "door": 1, "fill": f}, seconds=t)
        for f, t in ((0.0, 0.3), (0.25, 0.7), (0.5, 1.1), (0.75, 1.6), (1.0, 2.1), (1.0, 2.9)))},
)


# ------------------------------------------------------------------ frames
def normal(k):
    a = math.radians(45 * k)
    return Vector((math.sin(a), 0.0, math.cos(a)))


def tangent(k):
    a = math.radians(45 * k)
    return Vector((math.cos(a), 0.0, -math.sin(a)))


def wall(part, k, y=0.0):
    """Wall k (0 = front, then every 45 degrees towards +x): u along the wall, v up, w outwards from its outer face."""
    n = normal(k) * (DIAG if k % 2 else B)
    return Form(part, bone_frame((n.x, y, n.z), tangent(k), Y, normal(k)))


def octa(d=0.0, half=None, s=None):
    """Outline of the body in plan, moved outwards by d."""
    b, q = (B if half is None else half) + d, (S if s is None else s) + d * T
    return [(b, q), (q, b), (-q, b), (-b, q), (-b, -q), (-q, -b), (q, -b), (b, -q)]


def regular(a):
    return octa(0.0, a, a * T)


def at_wall(k, u, v, w):
    n = normal(k) * ((DIAG if k % 2 else B) + w) + tangent(k) * u
    return (n.x, v, n.z)


# ------------------------------------------------------------------ plinth
def plinth(r):
    p = r.part("Sockel")
    q = plan(p)
    q.plate(cut_rect(-1.94, 1.94, -1.94, 1.94, 0.42), 0.0, 0.15, "graphite_dark", 0.03, lv=2)
    q.plate(cut_rect(-1.86, 1.86, -1.86, 1.86, 0.39), 0.14, FL, "steel_deep", 0.022, lv=2)
    for k in range(8):
        a = math.radians(45 * k)
        n, t = Vector((math.sin(a), 0, math.cos(a))), Vector((math.cos(a), 0, -math.sin(a)))
        d = 1.94 if k % 2 == 0 else (1.94 * 2 - 0.42) / math.sqrt(2)
        f = Form(p, bone_frame(tuple(n * d), t, Y, n))
        half = 1.36 if k % 2 == 0 else 0.2
        if k % 2 == 0:
            f.light((-half, half), (0.055, 0.075), 0.0, lv=1, glow_lv=1)
        else:                                              # corner feet with an anchor bolt
            f.plate(cut_rect(-0.24, 0.24, 0.018, 0.128, 0.03), -0.1, 0.035, "safety", 0.008, lv=1)
            f.screw((-0.17, 0.073, 0.035), Z, 0.018)
            f.screw((0.17, 0.073, 0.035), Z, 0.018)
    b = plan(p, FL)
    # checker plates of the walkway, bolts, the cable trench from the console to the wall
    for sx in (-1, 1):
        for sz in (-1, 1):
            for i in range(3):
                c = Vector((sx * (1.28 + i * 0.13), sz * (1.54 - i * 0.13)))
                if sx > 0 and sz > 0:
                    continue
                f = b.sub(Matrix.Translation((c.x, c.y, 0)) @ Matrix.Rotation(math.radians(45 * sx * sz * -1), 4, 'Z'))
                f.span((-0.07, 0.07), (-0.012, 0.012), (-0.004, 0.006), "steel_light")
    for x, z in ((-1.76, 0.6), (-1.76, -0.6), (1.76, -0.85), (1.76, 0.85), (-0.8, 1.76), (-0.6, -1.76), (0.6, -1.76)):
        b.solid((x, z, -0.006), Z, [(0.045, 0), (0.045, 0.016), (0.03, 0.026)], "graphite", 8)
    b.warn((-0.62, 0.42), (1.73, 1.81), 0.0, 8)
    b.warn((0.84, 1.46), (1.735, 1.805), 0.0, 5)
    # drain grate behind
    b.span((-0.2, 0.5), (-1.79, -1.67), (-0.01, 0.008), "graphite_dark")
    for i in range(9):
        b.span((-0.18 + i * 0.075, -0.145 + i * 0.075), (-1.778, -1.682), (0.0, 0.016), "steel_mid")
    return p


# ------------------------------------------------------------------ cage
def body(r):
    p = r.part("Silo")
    b = pen(p)
    q = plan(p)
    # walls: full height at the corners, up to the sill and above the head of the windows on the straight sides
    cut = 0.11 * T
    for k in range(8):
        f = wall(p, k)
        if k % 2:
            f.span((-DW + cut, DW - cut), (FL - 0.02, TOP), (-0.11, 0.0), "steel_mid", lv=2)
        else:
            f.span((-S + cut, S - cut), (FL - 0.02, SILL[k]), (-0.11, 0.0), "steel_mid", lv=2)
            f.span((-S + cut, S - cut), (HEAD, TOP), (-0.11, 0.0), "steel_mid", lv=2)
    # eight posts on the edges
    for i, (x, z) in enumerate(octa(-0.028)):
        q.plate([(x + 0.088 * math.cos(math.radians(22.5 + 45 * j)), z + 0.088 * math.sin(math.radians(22.5 + 45 * j))) for j in range(8)],
                FL - 0.025, TOP - 0.02, "graphite", lv=2)
    # bands round the body: foot, window belt, eaves
    q.band(octa(0.085), octa(-0.05), FL - 0.03, 0.425, "safety", 0.012, lv=2)
    q.band(octa(0.125), octa(-0.055), 3.2, 3.345, "safety", 0.014, lv=2)
    for k in range(8):
        f = wall(p, k)
        half = (DW if k % 2 else S) - 0.12
        for u in (-half, 0, half) if k % 2 == 0 else (-half, half):
            f.screw((u, 0.362, 0.085), Z, 0.017)
            f.screw((u * 0.96, 3.272, 0.125), Z, 0.017)
        if k != 1:                                         # belt; the level column passes on the front right wall
            half2 = DW if k % 2 else S
            f.span((-half2 + 0.03, half2 - 0.03), (2.035, 2.115), (-0.055, 0.036), "graphite", lv=2)
        if k not in (1, 7):
            f.light((-half * 0.72, half * 0.72), (3.14, 3.16), 0.0, lv=1, glow_lv=1)
    windows(p)
    corners(r, p)
    hood(r, p)
    return p


def windows(p):
    for k in (0, 2, 4, 6):
        f = wall(p, k)
        sill = SILL[k]
        f.span((-S + 0.03, S - 0.03), (sill - 0.045, sill + 0.03), (-0.145, 0.06), "graphite", 0.008, lv=1)
        f.span((-S + 0.035, S - 0.035), (HEAD - 0.03, HEAD + 0.035), (-0.14, 0.057), "graphite", 0.008, lv=1)
        # bars: five upright flats, thin ties across
        for i in range(4):
            u = (i - 1.5) * 0.275
            f.span((u - 0.014, u + 0.014), (sill + 0.01, HEAD - 0.01), (-0.088, -0.028), "steel_light", lv=2 if i in (1, 2) else 1)
        n = 3 if k == 0 else 2
        for i in range(n):
            v = sill + (HEAD - sill) * (i + 1) / (n + 1)
            if abs(v - 2.075) < 0.09:
                v += 0.13
            f.span((-S + 0.045, S - 0.045), (v - 0.016, v + 0.016), (-0.04, -0.012), "steel_mid", lv=0)
        # guard plates with gussets in the upper corners
        for s in (-1, 1):
            f.plate([(s * (S - 0.04), HEAD - 0.01), (s * (S - 0.27), HEAD - 0.01), (s * (S - 0.04), HEAD - 0.24)], -0.024, 0.022, "graphite", lv=1)
            f.screw((s * (S - 0.12), HEAD - 0.075, 0.022), Z, 0.014)
        # cladding below the window
        if k in (0, 6):
            for u0, u1 in ((-0.6, -0.42), (0.42, 0.6)) if k == 6 else ((-0.6, -0.02), (0.02, 0.6)):
                f.plate(cut_rect(u0, u1, 0.47, sill - 0.08, 0.05), -0.006, 0.026, "steel_light", 0.006, lv=1)
                for u in (u0 + 0.06, u1 - 0.06):
                    for v in (0.55, sill - 0.16):
                        f.screw((u, v, 0.026), Z, 0.013)
    # front: name plate of the store below the window (three stacked cells)
    f = wall(p, 0)
    f.plate(cut_rect(-0.3, 0.3, 0.6, 0.86, 0.05), 0.02, 0.042, "graphite_dark", lv=1)
    for i in range(5):
        f.plate(cut_rect(-0.25 + i * 0.1, -0.17 + i * 0.1, 0.65, 0.7 + i * 0.027, 0.012), 0.036, 0.054, "glow_cyan" if i < 4 else "glow_amber")
    # inside: light bars on the corner walls, work light under the ceiling
    for k in (1, 3, 5, 7):
        f = wall(p, k)
        for u in (-0.36, 0.36):
            f.span((u - 0.03, u + 0.03), (1.05, 3.02), (-0.125, -0.104), "graphite_dark", lv=1)
            f.span((u - 0.014, u + 0.014), (1.09, 2.98), (-0.135, -0.115), "glow_cyan", lv=1)


def corners(r, p):
    """What the four corner walls carry."""
    # front right: level column (gauge), front left: dial and lamp, rear right: vents and vibrator, rear left: ladder
    f = wall(p, 1)
    f.span((-0.185, 0.185), (0.45, 3.13), (-0.01, 0.022), "graphite_dark", lv=1)
    for s in (-1, 1):
        f.span(sorted((s * 0.128, s * 0.178)), (0.46, 3.125), (0.012, 0.132), "steel_deep", lv=1)
        f.plate(cut_rect(*sorted((s * 0.24, s * 0.37)), 1.4, 1.98, 0.03), -0.006, 0.024, "steel_light", lv=1)
        f.plate(cut_rect(*sorted((s * 0.24, s * 0.37)), 2.17, 3.05, 0.03), -0.006, 0.024, "steel_light", lv=1)
        for i in range(9):                                      # scale: empty to full, long ticks at the quarters
            v = 1.04 + i * RISE * 4 / 8
            long = i % 2 == 0
            f.span(sorted((s * (0.134 if long else 0.15), s * 0.172)), (v - 0.008, v + 0.008), (0.126, 0.139), "safety" if i == 8 else "hull")
    f.span((-0.195, 0.195), (0.455, 1.0), (0.142, 0.168), "steel_light", 0.006, lv=1)
    for s in (-1, 1):
        f.span(sorted((s * 0.14, s * 0.168)), (0.47, 0.97), (0.12, 0.15), "steel_deep", lv=1)
    f.span((-0.19, 0.19), (3.11, 3.165), (0.0, 0.15), "graphite", lv=1)
    f.light((-0.11, 0.11), (0.86, 0.885), 0.168)

    f = wall(p, 7)
    for v0, v1 in ((0.47, 1.36), (2.17, 3.05)):
        f.plate(cut_rect(-0.36, 0.36, v0, v1, 0.07), -0.006, 0.026, "steel_light", 0.006, lv=1)
        for u in (-0.29, 0.29):
            for v in (v0 + 0.09, v1 - 0.09):
                f.screw((u, v, 0.026), Z, 0.014)
    f.vent((-0.24, 0.24), (0.62, 1.2), (0.018, 0.055), 7)
    dial(r, p, f)
    # lamp bracket
    f.plate(cut_rect(-0.11, 0.11, 2.2, 2.52, 0.03), 0.018, 0.05, "graphite", lv=1)
    f.strut((0, 2.283, 0.03), (0, 2.283, 0.5), 0.07, 0.05, "steel_deep", lv=2)
    f.plate([(0.04, 2.275), (0.33, 2.275), (0.04, 2.21)], -0.014, 0.014, "steel_deep")
    g = f.sub(bone_frame((0, 0, 0), (0, 0, 1), Y, (-1, 0, 0)))
    g.plate([(0.035, 2.28), (0.34, 2.28), (0.035, 2.02 + 0.14)], -0.013, 0.013, "steel_deep")
    for u in (-0.075, 0.075):
        for v in (2.24, 2.48):
            f.screw((u, v, 0.05), Z, 0.013)
    lamp(r, p, LAMP)

    f = wall(p, 3)
    f.plate(cut_rect(-0.36, 0.36, 0.47, 1.95, 0.07), -0.006, 0.026, "steel_light", 0.006, lv=1)
    for u in (-0.3, 0.3):
        for v in (0.55, 1.87):
            f.screw((u, v, 0.026), Z, 0.014)
    vent_flaps(r, p, f)
    vibrator(r, p, f)
    ladder(p)


def dial(r, p, f):
    """Round gauge: empty = left as seen by the player, over the top to full = right (u points to the player's left)."""
    y, R = 1.72, 0.235
    f.solid((0, y, -0.01), Z, [(R + 0.05, 0), (R + 0.05, 0.055), (R + 0.02, 0.055), (R + 0.02, 0.072)], "graphite", 24, lv=1)
    f.shell((0, y, 0), Z, [(R - 0.018, 0.05), (R + 0.012, 0.05), (R + 0.012, 0.1), (R - 0.004, 0.112), (R - 0.018, 0.1)], "safety", 24, lv=1)
    f.solid((0, y, 0.05), Z, [(R - 0.012, 0), (R - 0.012, 0.022)], "hull", 24, lv=1)
    for i in range(9):
        a = math.radians(-30 + 30 * i)
        c, s = math.cos(a), math.sin(a)
        g = f.sub(Matrix.Translation((0, y, 0)) @ Matrix.Rotation(a, 4, 'Z'))
        g.span((0.155 if i % 2 else 0.14, 0.198), (-0.006, 0.006) if i % 2 else (-0.009, 0.009), (0.066, 0.079), "graphite_dark" if i < 7 else "red")
    arc = [(0.128 * math.cos(math.radians(a)), y + 0.128 * math.sin(math.radians(a))) for a in range(-30, 211, 20)]
    arc += [(0.112 * math.cos(math.radians(a)), y + 0.112 * math.sin(math.radians(a))) for a in range(210, -31, -20)]
    f.plate(arc, 0.066, 0.077, "steel_deep")
    for k in range(6):
        a = math.radians(30 + 60 * k)
        f.screw((math.cos(a) * (R + 0.034), y + math.sin(a) * (R + 0.034), 0.045), Z, 0.009)
    piv = f.at((0, y, 0.09))
    z = move(r, "Zeiger", piv, p, "Turn", normal(7), 240, "fill", "dial needle: from empty over the top to full", 3)
    g = wall(z, 7).sub(Matrix.Translation((0, y, 0.09)) @ Matrix.Rotation(math.radians(-30), 4, 'Z'))
    g.plate([(-0.05, -0.013), (0.0, -0.016), (0.18, -0.004), (0.18, 0.004), (0.0, 0.016), (-0.05, 0.013)], -0.005, 0.008, "safety", lv=1)
    g.solid((0, 0, -0.012), Z, [(0.028, 0), (0.028, 0.026), (0.018, 0.034)], "graphite_dark", 10, lv=1)


def vent_flaps(r, p, f):
    """Air shaft in the upper half of the rear right wall, two flaps hinged at their upper edges."""
    f.frame((-0.3, 0.3), (2.2, 3.04), (-0.006, 0.07), 0.05, "graphite", 0.05, 0.006, lv=1)
    f.span((-0.27, 0.27), (2.23, 3.01), (0.0, 0.012), "graphite_dark", lv=1)
    f.span((-0.26, 0.26), (2.6, 2.64), (0.005, 0.066), "graphite", lv=1)
    for i, v in enumerate((2.965, 2.565)):
        for k in range(3):
            f.span((-0.26, 0.26), (v - 0.272 + k * 0.09, v - 0.257 + k * 0.09), (0.006, 0.026), "steel_deep")
        piv = f.at((0, v, 0.05))
        flap = move(r, f"Lueftungsklappe{i}", piv, p, "Turn", tangent(3), -42, "power", "vent flap swings open while the store has power", 2)
        g = wall(flap, 3)
        g.span((-0.235, 0.235), (v - 0.305, v + 0.008), (0.042, 0.058), "steel_light", lv=1)
        g.tube((-0.24, v, 0.05), (0.24, v, 0.05), 0.013, "chrome", 6)
        g.span((-0.2, 0.2), (v - 0.285, v - 0.265), (0.05, 0.068), "safety")
        for u in (-0.12, 0.12):
            g.span((u - 0.01, u + 0.01), (v - 0.255, v - 0.03), (0.052, 0.066), "steel_mid")


def vibrator(r, p, f):
    """Unbalanced shaker on the rear right wall: loosens what sticks in the corner."""
    y = 1.2
    f.plate(cut_rect(-0.21, 0.21, y - 0.24, y + 0.24, 0.06), 0.016, 0.055, "graphite", 0.006, lv=1)
    for u in (-0.165, 0.165):
        for v in (-0.18, 0.18):
            f.solid((u, y + v, 0.045), Z, [(0.026, 0), (0.026, 0.02), (0.014, 0.036)], "iron", 6)
    f.solid((0, y, 0.045), Z, [(0.13, 0), (0.13, 0.13), (0.1, 0.15)], "steel_mid", 16, lv=1)
    for i in range(3):
        f.shell((0, y, 0.045), Z, [(0.12, 0.03 + i * 0.035), (0.146, 0.03 + i * 0.035), (0.146, 0.044 + i * 0.035), (0.12, 0.044 + i * 0.035)], "graphite", 16)
    f.box((0.0, y + 0.15, 0.11), (0.12, 0.08, 0.09), "graphite_dark")
    f.hose([(0, y + 0.18, 0.11), (0, y + 0.33, 0.11), (0.18, y + 0.45, 0.06), (0.18, y + 0.62, 0.012)], 0.018, "hose", 0.08, 6)
    piv = f.at((0, y, 0.225))
    w = move(r, "Ruettler", piv, p, "Spin", normal(3), 360, "working", "unbalanced shaker loosens material while the store works", 1)
    g = wall(w, 3).shift(0, y, 0.225)
    g.tube((0, 0, -0.045), (0, 0, 0.035), 0.03, "chrome", 8, lv=1)
    g.shell((0, 0, 0), Z, [(0.115, -0.018), (0.15, -0.018), (0.15, 0.018), (0.115, 0.018)], "safety", 20, lv=1)
    half = [(0.125 * math.cos(math.radians(a)), 0.125 * math.sin(math.radians(a))) for a in range(200, 341, 20)]
    g.plate(half + [(0.024, -0.012), (-0.024, -0.012)], -0.012, 0.012, "graphite", lv=1)
    for a in (35, 145):
        c, s = math.cos(math.radians(a)), math.sin(math.radians(a))
        g.strut((0.02 * c, 0.02 * s, 0), (0.12 * c, 0.12 * s, 0), 0.018, 0.022, "steel_mid", up=(0, 0, 1), lv=1)


def ladder(p):
    """Service ladder on the rear left corner up to the intake."""
    f = wall(p, 5)
    f.span((-0.36, 0.36), (0.47, 1.95), (-0.006, 0.02), "steel_light", lv=1)
    f.span((-0.36, 0.36), (2.17, 3.08), (-0.006, 0.02), "steel_light", lv=1)
    for s in (-1, 1):
        u = s * 0.21
        f.hose([(u, FL - 0.01, 0.17), (u, 3.95, 0.17), (u, 4.12, 0.02), (u, 3.98, -0.13), (u, 3.42, -0.13)], 0.024, "safety", 0.13, 6, lv=1)
        for v in (0.7, 1.75, 2.75):
            f.strut((u, v, 0.012), (u, v, 0.168), 0.03, 0.02, "graphite")
    for i in range(10):
        f.tube((-0.21, 0.6 + i * 0.3, 0.17), (0.21, 0.6 + i * 0.3, 0.17), 0.015, "steel_light", 6)
    # safety hoops from 2.4 m on
    for v in (2.42, 2.82, 3.45):
        pts = [(0.21, v, 0.17)] + [(0.27 * math.cos(math.radians(a)), v, 0.2 + 0.3 * math.sin(math.radians(a))) for a in range(0, 181, 30)] + [(-0.21, v, 0.17)]
        f.hose(pts, 0.012, "graphite", 0.05, 5)
    for a in (45, 90, 135):
        c, s = 0.268 * math.cos(math.radians(a)), 0.2 + 0.296 * math.sin(math.radians(a))
        f.tube((c, 2.4, s), (c, 3.47, s), 0.011, "graphite", 5)
    # riser pipes beside the ladder
    for u, c, r0 in ((0.31, "steel_deep", 0.026), (-0.31, "hose", 0.02)):
        f.tube((u, 0.44, 0.045), (u, 3.21, 0.045), r0, c, 8)
        for v in (0.9, 1.6, 2.6):
            f.box((u, v, 0.03), (0.075, 0.04, 0.05), "graphite")


# ------------------------------------------------------------------ hood
def hood(r, p):
    b = pen(p)
    low, high = octa(0.03), octa(0.0, 1.0, 0.44)
    b.loft([[(x, TOP - 0.03, z) for x, z in low], [(x, DECK, z) for x, z in high]], "steel_mid", 0.0, lv=2)
    plan(p).plate(octa(-0.03, 1.0, 0.44), DECK - 0.02, DECK + 0.025, "steel_deep", 0.008, lv=2)
    # ribs on the eight edges, plates on the four straight slopes
    for (x0, z0), (x1, z1) in zip(low, high):
        a, c = Vector((x0, TOP - 0.03, z0)), Vector((x1, DECK, z1))
        b.hose([tuple(a.lerp(c, 0.12)), tuple(a.lerp(c, 0.985))], 0.028, "graphite", 0.0, 6, lv=1)
    for k in (0, 2, 6):
        n, t = normal(k), tangent(k)
        foot = n * (B + 0.03) + Vector((0, TOP - 0.03, 0))
        up = (n * 1.0 + Vector((0, DECK, 0)) - foot)
        length = up.length
        up.normalize()
        f = Form(p, bone_frame(foot, t, up, t.cross(up)))
        f.plate([(-0.52, 0.2), (0.52, 0.2), (0.44, length - 0.07), (-0.44, length - 0.07)], -0.008, 0.022, "steel_light", 0.005, lv=1)
        f.vent((-0.3, 0.3), (0.25, length - 0.12), (0.014, 0.05), 3)
        for s in (-1, 1):
            f.screw((s * 0.42, 0.27, 0.022), Z, 0.014)
            f.screw((s * 0.37, length - 0.13, 0.022), Z, 0.014)
    d = plan(p, DECK + 0.025)                                  # tread plates of the deck, conduit to the arm
    for x0, x1, z0, z1 in ((-0.66, -0.2, 0.12, 0.38), (-0.16, 0.16, 0.12, 0.7), (0.2, 0.66, 0.12, 0.38), (0.7, 0.92, 0.0, 0.4)):
        d.plate(cut_rect(x0, x1, z0, z1, 0.03), -0.006, 0.009, "steel_mid")
        for j in range(int((x1 - x0) / 0.075)):
            u = x0 + 0.05 + j * 0.075
            d.span((u - 0.007, u + 0.007), (z0 + 0.03, z1 - 0.03), (0.004, 0.017), "steel_light")
    funnel(r, p)
    for i, s in enumerate((-1, 1)):
        fan(r, p, f"Luefter{i}", (s * 0.4, DECK + 0.025, 0.66), 0.17, 0.2, 6, 280 * s, hint="exhaust fan in the hood")
        press(r, p, i, s)
    beacon(r, p, "Warnleuchte", (-0.86, DECK + 0.025, 0.22))
    signal_arm(r, p)
    # hand rail along the front edge of the deck
    pts = [(-0.95, 0.2), (-0.95, 0.44), (-0.44, 0.95), (0.44, 0.95), (0.95, 0.44), (0.95, 0.2)]
    y = DECK + 0.02
    for x, z in pts:
        b.tube((x, y - 0.03, z), (x, y + 0.3, z), 0.017, "graphite", 6, lv=1)
    for x in (-0.16, 0.16):
        b.tube((x, y - 0.03, 0.95), (x, y + 0.3, 0.95), 0.015, "graphite", 6, lv=0)
    b.hose([(x, y + 0.3, z) for x, z in pts], 0.02, "safety", 0.06, 6, lv=1)
    b.hose([(x, y + 0.16, z) for x, z in pts], 0.012, "graphite", 0.06, 5)


def press(r, p, i, s):
    """Compactor ram on the front corner: pushes the plate under the hood onto the heap."""
    x, z = s * 0.98, 0.98
    b = pen(p)
    b.solid((x, 3.3, z), Y, [(0.175, 0), (0.175, 0.27), (0.13, 0.27), (0.13, 0.3)], "graphite", 16, lv=2)
    b.screws((x, 3.57, z), Y, 0.15, 8, 0.012)
    b.solid((x, 3.58, z), Y, [(0.1, 0), (0.1, 0.4), (0.112, 0.41), (0.112, 0.45)], "steel_light", 16, lv=2)
    b.shell((x, 3.58, z), Y, [(0.09, 0.11), (0.118, 0.11), (0.118, 0.15), (0.09, 0.15)], "safety", 16, lv=1)
    b.hose([(x - s * 0.08, 3.68, z - 0.03), (x - s * 0.2, 3.68, z - 0.08), (x - s * 0.24, 3.5, z - 0.12)], 0.02, "hose", 0.07, 6)
    q = move(r, f"Presse{i}", (x, 4.03, z), p, "Slide", Y, -0.2, "working", "compactor ram pushes the heap down", 2)
    g = pen(q)
    g.tube((x, 3.86, z), (x, 4.32, z), 0.05, "chrome", 12, lv=2)
    g.solid((x, 4.28, z), Y, [(0.09, 0), (0.115, 0.03), (0.115, 0.09), (0.085, 0.12)], "safety", 12, lv=2)
    g.solid((x, 4.39, z), Y, [(0.05, 0), (0.05, 0.022)], "glow_cyan", 10)


def signal_arm(r, p):
    """Signal arm (semaphore): hangs beside its post while the store is empty and rises with the fill, visible from afar."""
    x, z, y = 0.0, 0.84, 4.08
    b = pen(p)
    b.solid((x, DECK - 0.01, z), Y, [(0.08, 0), (0.08, 0.06), (0.045, 0.08)], "graphite", 10, lv=1)
    b.tube((x, DECK + 0.02, z), (x, y + 0.05, z), 0.026, "steel_light", 8, lv=1)
    b.solid((x, y, z - 0.035), Z, [(0.05, 0), (0.05, 0.075)], "graphite", 10, lv=1)
    a = move(r, "Vollmelder", (x, y, z + 0.07), p, "Turn", Z, -150, "fill", "signal arm: hanging = empty, level = half, raised = full", 3)
    f = front(a, z + 0.07)
    f.solid((x, y, -0.025), Z, [(0.036, 0), (0.036, 0.05)], "steel_mid", 10, lv=1)
    f.plate([(x - 0.022, y - 0.02), (x + 0.022, y - 0.02), (x + 0.05, y - 0.33), (x + 0.025, y - 0.37), (x - 0.025, y - 0.37), (x - 0.05, y - 0.33)],
            -0.009, 0.009, "safety", lv=1)
    f.solid((x, y - 0.29, -0.017), Z, [(0.034, 0), (0.034, 0.034)], "glow_amber", 10, lv=1)
    f.plate([(x - 0.035, y - 0.13), (x + 0.035, y - 0.13), (x + 0.04, y - 0.18), (x - 0.04, y - 0.18)], -0.015, 0.015, "hull")


def funnel(r, silo):
    """Six sided intake tub with flaps, auger and the turning catcher ring."""
    p = r.part("Trichter")
    fx, fz = FUN
    q = plan(p).shift(fx, fz, 0)
    k6 = 1 / math.cos(math.pi / 6)

    def hexa(loop, color, bevel=0.0, lv=None):
        geo = K.geo_lathe_z([(a * k6, y) for a, y in loop], 6, 0.0, True)
        q.put(geo, q.m, color, bevel, lv=lv)
    hexa([(0.6, DECK - 0.012), (0.6, 3.76), (0.8, 4.32), (0.8, 4.45), (0.74, 4.45), (0.74, 4.36), (0.55, 3.8), (0.55, DECK - 0.012)], "steel_mid", lv=2)
    hexa([(0.58, DECK + 0.004), (0.655, DECK + 0.004), (0.655, 3.755), (0.58, 3.765)], "graphite", lv=1)
    hexa([(0.77, 4.34), (0.812, 4.34), (0.812, 4.425), (0.77, 4.425)], "safety", 0.006, lv=1)
    q.plate([(0.57 * k6 * math.cos(math.radians(60 * k)), 0.57 * k6 * math.sin(math.radians(60 * k))) for k in range(6)], DECK, 3.72, "graphite_dark", lv=2)
    for k in range(6):
        a = math.radians(30 + 60 * k)
        n, t = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
        o = Vector((fx, 0, fz))
        # outer face: rib and chevrons that point inwards
        low, high = o + n * 0.6 + Vector((0, 3.76, 0)), o + n * 0.8 + Vector((0, 4.32, 0))
        up = (high - low).normalized()
        f = Form(p, bone_frame(low, t, up, t.cross(up) if t.cross(up).dot(n) > 0 else up.cross(t)))
        f.plate([(-0.2, 0.08), (0.2, 0.08), (0.28, 0.5), (-0.28, 0.5)], -0.006, 0.018, "steel_light", lv=1)
        for j in range(2):
            f.chevron((0, 0.2 + j * 0.15), 0.085, (0.012, 0.03), "glow_cyan" if j else "safety", down=True, lv=0)
        # corner ribs with the rollers of the catcher ring
        a2 = math.radians(60 * k)
        n2, t2 = Vector((math.cos(a2), 0, math.sin(a2))), Vector((-math.sin(a2), 0, math.cos(a2)))
        g = Form(p, bone_frame(o, n2, Y, t2))
        g.plate([(0.66, 3.74), (0.72, 3.74), (1.0, 4.2), (1.0, 4.29), (0.89, 4.29)], -0.02, 0.02, "graphite", lv=1)
        g.solid((0.965, 4.312, 0), X, [(0.026, 0), (0.026, 0.05)], "chrome", 8, lv=0)
        # flap
        name = f"Einlassklappe{k}"
        h = o + n * 0.722 + Vector((0, 4.415, 0))
        axis = Vector((-math.sin(a), 0, math.cos(a)))
        c = move(r, name, h, p, "Turn", axis, 72, "working", "intake flap swings down into the tub while material arrives", 3)
        u = Form(c, bone_frame(h, t, -n, Y))
        w0, L = 0.722 * math.tan(math.pi / 6), 0.722
        e = 0.012
        u.plate([(-w0 + e * 1.8, 0.0), (w0 - e * 1.8, 0.0), (e * 0.9, L - e * 2.6), (-e * 0.9, L - e * 2.6)], -0.009, 0.009, "safety" if k % 2 else "steel_light", lv=2)
        u.plate([(-0.2, 0.08), (0.2, 0.08), (0.05, 0.4), (-0.05, 0.4)], 0.004, 0.018, "graphite", lv=1)
        u.tube((-w0 + 0.06, 0.0, 0), (w0 - 0.06, 0.0, 0), 0.014, "chrome", 6)
        u.span((-0.016, 0.016), (0.12, 0.34), (0.012, 0.024), "glow_cyan")
    auger(r, p)
    ring = move(r, "Strahlring", (fx, 4.375, fz), p, "Spin", Y, 40, "power", "catcher ring for the beam turns round the intake", 1)
    g = pen(ring)
    g.shell((fx, 0, fz), Y, [(0.956, 4.35), (1.036, 4.35), (1.036, 4.392), (1.02, 4.407), (0.972, 4.407), (0.956, 4.392)], "steel_deep", 36, lv=2)
    for k in range(3):
        a = math.radians(120 * k + 30)
        n, t = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
        f = Form(ring, bone_frame((fx, 0, fz), t, Y, n))
        f.plate(cut_rect(-0.1, 0.1, 4.342, 4.46, 0.03), 0.962, 1.05, "safety", lv=1)
        f.solid((0, 4.452, 1.005), (0, 1, 0), [(0.034, 0), (0.026, 0.05), (0.012, 0.075)], "glow_cyan", 8, lv=1)
        for i in range(1, 4):
            m = Matrix.Rotation(math.radians(30 * i), 4, 'Y')
            f2 = Form(ring, Matrix.Translation((fx, 0, fz)) @ m @ bone_frame((0, 0, 0), t, Y, n))
            f2.span((-0.09, 0.09), (4.398, 4.416), (0.985, 1.005), "glow_cyan")
    r.anchor("Port_In", (fx, 4.8, fz), p)
    return p


def auger_line(t):
    """Angle, height and radius of the auger's edge: stays below the arc that the tips of the flaps draw."""
    y = 3.755 + 0.33 * t
    return t * 2.35 * 2 * math.pi, y, min(0.38, 0.722 - math.sqrt(0.765 ** 2 - (4.415 - y) ** 2))


def auger(r, p):
    fx, fz = FUN
    s = move(r, "Einlassrotor", (fx, 3.72, fz), p, "Spin", Y, -90, "working", "conical auger pulls the arriving material down", 1)
    b = pen(s)
    b.solid((fx, 3.708, fz), Y, [(0.09, 0), (0.09, 0.05), (0.04, 0.12), (0.03, 0.42), (0.016, 0.47)], "steel_light", 10, lv=1)
    b.solid((fx, 4.165, fz), Y, [(0.012, 0), (0.026, 0.02), (0.012, 0.045)], "glow_cyan", 8)
    n = 40 if r.lod == 0 else 14
    secs = []
    for i in range(n + 1):
        t = i / n
        a, y, ro = auger_line(t)
        c, d = math.cos(a), math.sin(a)
        secs.append([(fx + q * c, y + h, fz + q * d) for q, h in ((0.018, -0.008), (ro, -0.012), (ro, 0.004), (0.018, 0.008))])
    b.loft(secs, "steel_mid", lv=1)
    # lumps that ride on the blade
    for j, (t, k) in enumerate(((0.06, 0.72), (0.18, 0.7), (0.3, 0.68), (0.42, 0.64), (0.54, 0.6))):
        a, y, ro = auger_line(t)
        b.sub(Matrix.Translation((fx + ro * k * math.cos(a), y + 0.02, fz + ro * k * math.sin(a)))).rock(
            (0, 0, 0), (0.042 - j * 0.003,) * 3, ("ore_rust", "ore_copper", "ore_stone", "ore_earth", "ore_quartz")[j], 40 + j)


# ------------------------------------------------------------------ inside
def heap(r, p):
    """The stored material: four rings, the outer one lowest, each rises RISE further than the one that carries it."""
    parent = p
    colors = ("ore_sand", "ore_rust", "ore_stone", "ore_earth", "ore_sand", "ore_rust", "ore_stone", "ore_copper", "ore_earth", "ore_rust", "ore_quartz", "ore_sand", "ore_stone", "ore_earth", "ore_stone", "ore_rust", "ore_dark", "ore_sand", "ore_stone")
    y0 = 0.34
    for i, a in enumerate(HEAP):
        part = move(r, f"Pegel0_{i}", (0, y0 + SEG, 0), parent, "Slide", Y, RISE, "fill",
                    f"stored material, ring {i + 1} of 4: rises {RISE} m on top of the ring below", 3, bright=True)
        q = plan(part)
        last = i == 3
        if last:
            b = pen(part)
            b.loft([[(x, y, z) for x, z in regular(s)] for s, y in ((a, y0), (a, y0 + SEG), (0.5, y0 + SEG + 0.07), (0.2, y0 + SEG + 0.1))], "ore_earth", lv=2)
        else:
            q.band(regular(a), regular(a - 0.05), y0, y0 + SEG, "ore_earth", lv=2)
            q.band(regular(a - 0.012), regular(a - 0.082), y0 + SEG - 0.03, y0 + SEG + 0.02, "ore_rust", lv=2)
        width = 2 * a * T
        for k in range(8):
            n = normal(k) * a
            f = Form(part, bone_frame((n.x, 0, n.z), tangent(k), Y, normal(k)))
            for row in range(3):
                cols = (4 if a > 1.0 else 3) + row % 2
                step = (width - 0.03) / cols
                for c in range(cols):
                    seed = i * 1000 + k * 100 + row * 10 + c
                    j = (seed * 7919) % 97 / 97.0 - 0.5
                    size = min(step * 0.52, 0.12) * (0.74 + 0.26 * ((seed * 31) % 17) / 16)
                    u = -width / 2 + 0.015 + step * (c + 0.5)
                    if row == 2 and (seed % 3) == 0:
                        size *= 0.8
                    f.lump((u, y0 + 0.13 + row * 0.175 + j * 0.05, 0.0), (size, min(size, 0.1) * 0.95), 0.05 + 0.014 * abs(j), colors[(seed * 13 + row) % len(colors)], seed,
                           lv=(row + c + k) % 2)
            # lumps on the rim
            g = Form(part, bone_frame((n.x, y0 + SEG, n.z), tangent(k), normal(k), Y))
            for c in range(3):
                seed = i * 1000 + k * 100 + 70 + c
                f_u = (c - 1) * (width - 0.12) / 3
                g.lump((f_u, -0.047, 0.02), (0.09, 0.027), 0.05, colors[(seed * 5) % len(colors)], seed, lv=1)
        if last:
            b = pen(part)
            for c in range(16):
                ang = c * 2.4
                rad = 0.1 + 0.52 * math.sqrt((c + 0.5) / 16)
                h = y0 + SEG + (0.1 if rad < 0.2 else 0.1 - (rad - 0.2) * 0.1 if rad < 0.5 else 0.07 - (rad - 0.5) * 0.29)
                Form(part, bone_frame((rad * math.cos(ang), h, rad * math.sin(ang)), X, Z, Y)).lump((0, 0, 0), (0.1, 0.09), 0.055, colors[(c * 7) % len(colors)], 560 + c, lv=1, foot=0.05)
        parent = part


def spreader(r, p):
    """Arm under the ceiling that levels the heap."""
    b = pen(p)
    b.solid((0, TOP - 0.02, 0), (0, -1, 0), [(0.24, 0), (0.24, 0.03), (0.13, 0.05)], "graphite", 16, lv=1)
    for k in range(4):
        a = math.radians(45 + 90 * k)
        f = b.sub(Matrix.Rotation(a, 4, 'Y'))
        f.span((0.3, 1.1), (TOP - 0.06, TOP - 0.024), (-0.03, 0.03), "graphite", lv=1)
        f.span((0.4, 1.0), (TOP - 0.068, TOP - 0.05), (-0.014, 0.014), "glow_cyan", lv=1)
    s = move(r, "Verteiler", (0, 3.15, 0), p, "Spin", Y, 45, "working", "spreader arm levels the material under the ceiling", 1)
    g = pen(s)
    g.solid((0, 3.115, 0), Y, [(0.05, 0), (0.085, 0.02), (0.085, 0.075), (0.05, 0.1)], "safety", 12, lv=1)
    for k in range(2):
        f = g.sub(Matrix.Rotation(math.pi * k, 4, 'Y'))
        f.girder((0.06, 3.16, 0), (1.02, 3.16, 0), 0.05, 0.05, "steel_light", lv=1)
        for i in range(6):
            u = 0.22 + i * 0.15
            f.box((u, 3.125, 0), (0.09, 0.05, 0.012), "safety" if i % 2 else "graphite", rot=(0, 28, 0))


def level_column(r, p):
    """Level column on the front right wall: four telescope tubes, the pointer rides on the last one."""
    parent, y0 = p, 0.48
    for i in range(4):
        half, w0, w1 = 0.1 - i * 0.011, 0.03 + i * 0.011, 0.126 - i * 0.011
        foot, top = y0 + i * 0.012, 0.985 + i * 0.012
        part = move(r, f"Pegel1_{i}", at_wall(1, 0, top, 0.08), parent, "Slide", Y, RISE, "fill",
                    f"level column, tube {i + 1} of 4: rises {RISE} m on top of the tube below", 3, bright=True)
        f = wall(part, 1)
        g = f.sub(bone_frame((0, 0, 0), X, Z, Y))                   # u along the wall, v outwards, w up
        color = "steel_deep" if i else "graphite"
        if i < 3:                                                # tubes with a wall of 7 mm and 4 mm play
            e = 0.007
            g.band([(-half, w0), (half, w0), (half, w1), (-half, w1)], [(-half + e, w0 + e), (half - e, w0 + e), (half - e, w1 - e), (-half + e, w1 - e)],
                   foot, top, color, lv=1)
        else:
            f.span((-half, half), (foot, top), (w0, w1), color, lv=2)
        f.span((-half + 0.014, half - 0.014), (foot + 0.04, top - 0.03), (w1 - 0.003, w1 + 0.0026), "glow_cyan", lv=2)
        if i == 3:
            f.span((-0.03, 0.03), (0.98, 1.075), (0.064, 0.096), "graphite", lv=1)
            for s in (-1, 1):
                f.plate([(s * 0.02, 1.02), (s * 0.02, 1.07), (s * 0.12, 1.07), (s * 0.16, 1.045), (s * 0.12, 1.02)], 0.15, 0.178, "safety", lv=1)
            f.span((-0.05, 0.05), (1.027, 1.063), (0.086, 0.17), "safety", lv=1)
        parent = part


# ------------------------------------------------------------------ outlet
def outlet(r):
    p = r.part("Auslass")
    f = Form(p, bone_frame((0, 0, 0), (0, 0, -1), Y, X))           # u = -z, v = y, w = x
    y = OUT
    f.plate(cut_rect(-0.44, 0.44, 0.58, 1.40, 0.1), 1.40, 1.86, "steel_mid", 0.018, lv=2)
    for w0, w1 in ((1.51, 1.57), (1.72, 1.78)):
        f.frame((-0.465, 0.465), (0.555, 1.425), (w0, w1), 0.06, "safety", 0.11, lv=1)
    f.plate(cut_rect(-0.4, 0.4, 0.62, 1.36, 0.09), 1.85, 1.905, "graphite", 0.008, lv=1)
    for s in (-1, 1):
        g = Form(p, bone_frame((1.645, 0, -s * 0.44), (-s, 0, 0), Y, (0, 0, -s)))
        g.light((-0.03, 0.03), (0.78, 1.2), 0.0)
        # legs on the plinth
        f.span(sorted((s * 0.25, s * 0.34)), (FL - 0.01, 0.62), (1.56, 1.72), "graphite", 0.008, lv=2)
        f.span(sorted((s * 0.21, s * 0.38)), (FL - 0.006, FL + 0.03), (1.52, 1.76), "steel_deep", lv=1)
        # gate guides with their lips
        f.span(sorted((s * 0.31, s * 0.37)), (0.64, 1.87), (1.89, 2.066), "steel_deep", lv=1)
        f.span(sorted((s * 0.262, s * 0.345)), (0.66, 1.86), (2.06, 2.074), "steel_light", lv=0)
    f.span((-0.365, 0.365), (1.835, 1.9), (1.93, 2.05), "graphite", lv=1)
    for u in (-0.2, 0.0, 0.2):
        f.span((u - 0.05, u + 0.05), (1.892, 1.906), (1.96, 2.02), "glow_amber" if u == 0 else "hazard")
    # beam port: lens in a deep collar, aiming ring round it
    f.shell((0, y, 1.89), Z, [(0.235, 0), (0.285, 0), (0.285, 0.07), (0.262, 0.09), (0.235, 0.09)], "steel_light", 24, lv=1)
    f.solid((0, y, 1.89), Z, [(0.12, 0), (0.12, 0.035), (0.07, 0.06)], "glow_cyan", 16, lv=1)
    f.shell((0, y, 1.89), Z, [(0.112, 0), (0.15, 0), (0.15, 0.045), (0.112, 0.045)], "graphite", 16, lv=0)
    f.screws((0, y, 1.89 + 0.0885), Z, 0.249, 8, 0.009)
    a = move(r, "Ausrichtring", (1.955, y, 0), p, "Spin", X, 80, "working", "aiming ring of the beam port turns while material leaves", 1)
    g = Form(a, bone_frame((0, 0, 0), (0, 0, -1), Y, X))
    g.shell((0, y, 1.94), Z, [(0.165, 0), (0.22, 0), (0.22, 0.03), (0.165, 0.03)], "safety", 20, lv=1)
    for k in range(3):
        h = g.sub(Matrix.Translation((0, y, 0)) @ Matrix.Rotation(math.radians(120 * k + 30), 4, 'Z'))
        h.plate([(0.1, -0.03), (0.17, -0.05), (0.21, -0.05), (0.21, 0.05), (0.17, 0.05), (0.1, 0.03)], 1.958, 1.99, "graphite", lv=0)
        h.solid((0.13, 0, 1.984), Z, [(0.016, 0), (0.016, 0.014)], "glow_cyan", 8)
    gate = move(r, "Auslassschieber", (2.035, 0.72, 0), p, "Slide", Y, 0.5, "working", "gate in front of the beam port: down = closed, opens upwards", 3)
    g = Form(gate, bone_frame((0, 0, 0), (0, 0, -1), Y, X))
    g.span((-0.297, 0.297), (0.70, 1.29), (2.016, 2.036), "steel_light", lv=1)
    for v in (0.93, 1.1):
        g.span((-0.25, 0.25), (v - 0.014, v + 0.014), (2.03, 2.05), "steel_deep")
    g.warn((-0.25, 0.25), (0.735, 0.835), 2.036, 5, lift=0.004)
    g.span((-0.07, 0.07), (1.19, 1.225), (2.03, 2.056), "safety")
    # cellular wheel on the housing: cheeks, shroud towards the wall, chute out of the body
    wx, wy = 1.7, 1.62
    e = pen(p)
    for s in (-1, 1):
        e.solid((wx, wy, s * 0.365), (0, 0, s), [(0.215, 0), (0.215, 0.05), (0.19, 0.065)], "graphite", 20, lv=2)
        e.solid((wx, wy, s * 0.365), (0, 0, s), [(0.07, 0.05), (0.07, 0.09), (0.05, 0.1)], "safety", 10, lv=1)
        e.screws((wx, wy, s * 0.43), (0, 0, s), 0.135, 6, 0.012)
        e.box((wx, 1.43, s * 0.39), (0.3, 0.09, 0.055), "steel_deep", lv=2)
    sh = front(p, 0.0)
    out = [(wx + 0.222 * math.cos(math.radians(d)), wy + 0.222 * math.sin(math.radians(d))) for d in range(62, 183, 20)]
    out += [(wx + 0.202 * math.cos(math.radians(d)), wy + 0.202 * math.sin(math.radians(d))) for d in range(182, 61, -20)]
    sh.plate(out, -0.372, 0.372, "steel_mid", lv=1)
    sh.plate([(1.39, 1.5), (1.485, 1.47), (1.487, 1.7), (1.39, 1.86)], -0.3, 0.3, "steel_deep", lv=1)
    wheel = move(r, "Zellenrad", (wx, wy, 0), p, "Spin", Z, -120, "working", "cellular wheel portions the material into the beam port", 1)
    w = pen(wheel)
    w.tube((wx, wy, -0.375), (wx, wy, 0.375), 0.05, "chrome", 12, lv=1)
    for k in range(8):
        h = w.sub(Matrix.Translation((wx, wy, 0)) @ Matrix.Rotation(math.radians(22.5 + 45 * k), 4, 'Z'))
        h.plate([(0.03, -0.007), (0.18, -0.01), (0.188, 0.02), (0.168, 0.012), (0.03, 0.007)], -0.345, 0.345, "safety" if k % 2 else "steel_light", lv=1)
    r.anchor("Port_Out", (2.3, y, 0), p)
    return p


def side_flange(p):
    """Blind flange on the left where the second outlet docks (r 0.25 m, from x = -1.45 outwards)."""
    f = wall(p, 6)
    f.shell((0, OUT, -0.01), Z, [(0.275, 0), (0.38, 0), (0.38, 0.06), (0.33, 0.06), (0.322, 0.08), (0.275, 0.08)], "graphite", 24, lv=1)
    f.solid((0, OUT, -0.01), Z, [(0.285, 0), (0.285, 0.028)], "steel_deep", 24, lv=1)
    f.shell((0, OUT, -0.01), Z, [(0.29, 0.07), (0.31, 0.07), (0.31, 0.088), (0.29, 0.088)], "glow_cyan", 24, lv=0)
    f.screws((0, OUT, 0.05), Z, 0.355, 10, 0.012)


# ------------------------------------------------------------------ back
def rear(r, p):
    """Switchgear behind the hatch, two gas bottles for the rams, conduit."""
    f = wall(p, 4)
    u0, u1, v0, v1 = 0.0, 0.58, 0.48, 1.34
    f.frame((u0 - 0.05, u1 + 0.05), (v0 - 0.04, v1 + 0.05), (-0.01, 0.11), 0.055, "graphite", 0.05, 0.006, lv=1)
    f.span((u0 - 0.02, u1 + 0.02), (v0 - 0.01, v1 + 0.02), (-0.006, 0.012), "graphite_dark", lv=1)
    for i in range(3):
        v = 0.66 + i * 0.22
        f.span((u0 + 0.05, u1 - 0.05), (v - 0.07, v + 0.07), (0.006, 0.036), "steel_deep")
        for j in range(5):
            f.span((u0 + 0.075 + j * 0.09, u0 + 0.135 + j * 0.09), (v - 0.045, v + 0.045), (0.03, 0.054), ("steel_light", "safety", "steel_light", "graphite", "steel_light")[(i + j) % 5])
            f.span((u0 + 0.09 + j * 0.09, u0 + 0.12 + j * 0.09), (v + 0.018, v + 0.032), (0.05, 0.06), ("glow_green", "glow_green", "glow_amber")[(i * 2 + j) % 3])
    hx = u0 - 0.052
    piv = at_wall(4, hx, 0.9, 0.136)
    h = move(r, "Wartungsluke", piv, p, "Turn", Y, -105, "door", "hatch in front of the switchgear swings open for a player nearby", 3)
    g = wall(h, 4)
    g.plate(cut_rect(u0 - 0.03, u1 + 0.03, v0 - 0.02, v1 + 0.03, 0.05), 0.122, 0.145, "steel_light", 0.005, lv=1)
    g.plate(cut_rect(u0 + 0.06, u1 - 0.08, v0 + 0.08, v1 - 0.3, 0.04), 0.139, 0.158, "steel_mid", lv=0)
    g.warn((u0 + 0.08, u1 - 0.1), (v1 - 0.18, v1 - 0.09), 0.145, 4)
    g.span((u1 - 0.055, u1 - 0.025), (0.82, 1.0), (0.14, 0.175), "safety")
    for v in (0.6, 1.2):
        g.tube((hx, v - 0.06, 0.136), (hx, v + 0.06, 0.136), 0.021, "chrome", 8)
        g.span((hx, u0 + 0.05), (v - 0.03, v + 0.03), (0.13, 0.153), "graphite")
    # gas bottles
    b = pen(p)
    for i, x in enumerate((0.24, 0.5)):
        z = -B - 0.155
        b.solid((x, FL - 0.008, z), Y, [(0.095, 0), (0.105, 0.03), (0.105, 0.93), (0.07, 1.0), (0.034, 1.03), (0.034, 1.09)], ("steel_light", "safety")[i], 14, lv=1)
        b.solid((x, FL + 1.07, z), Y, [(0.05, 0), (0.05, 0.035), (0.03, 0.05)], "graphite", 8)
        b.hose([(x, FL + 1.1, z), (x, FL + 1.26, z), (x, FL + 1.3, -B + 0.02)], 0.014, "hose", 0.06, 6)
    for v in (0.62, 1.08):
        f.span((-0.65, -0.09), (v - 0.022, v + 0.022), (-0.01, 0.1), "graphite", lv=1)
    # cladding right of the hatch is the bottles' place; above both a data plate
    f.plate(cut_rect(-0.5, -0.2, 1.36, 1.44, 0.015), -0.006, 0.018, "steel_light")


# ------------------------------------------------------------------ console
def console(r):
    p = r.part("Pult")
    cx, cz = CONSOLE
    f = Form(p, bone_frame((cx, 0, 0), Z, Y, X))                  # u = z, v = y, w = x
    z0, z1 = 1.46, 1.80
    y0, y1 = 1.12, 1.35
    f.plate([(z0, FL - 0.01), (1.73, FL - 0.01), (1.73, 0.44), (1.70, 0.5), (1.70, 1.0), (z1 - 0.012, 1.075), (z1 - 0.012, y0), (z0, y1)], -0.355, 0.355, "steel_mid", 0.012, lv=2)
    for s in (-1, 1):
        f.plate([(z0 - 0.02, FL - 0.006), (1.75, FL - 0.006), (1.75, 0.45), (1.72, 0.51), (1.72, 0.98), (z1 + 0.02, 1.065), (z1 + 0.02, y0 + 0.02), (z0 - 0.02, y1 + 0.045)],
                *sorted((s * 0.34, s * 0.4)), "graphite", 0.01, lv=2)
        f.plate([(1.52, 0.5), (1.66, 0.5), (1.66, 0.94), (1.52, 1.1)], *sorted((s * 0.39, s * 0.412)), "steel_light", lv=0)
    g = front(p, 1.70)
    g.vent((cx - 0.26, cx + 0.26), (0.55, 0.78), (-0.008, 0.03), 4)
    h = front(p, 1.73)
    h.warn((cx - 0.3, cx + 0.3), (0.335, 0.4), 0.0, 6)
    level_marks(r, p, (cx, 0.9, 1.72), 0.215, (0.16, 0.11), depth=0.03)
    # desk: screen with the stock bars, keys, a knob
    up = Vector((0, y1 - y0, z0 - z1 + 0.012)).normalized()
    n = Vector(X).cross(up)
    n = n if n.y > 0 else -n
    mid = Vector((cx, (y0 + y1) / 2, (z0 + z1 - 0.012) / 2))
    d = Form(p, bone_frame(mid, X, up, n))
    d.span((-0.33, 0.33), (-0.175, 0.17), (-0.01, 0.01), "graphite_dark", lv=1)
    d.span((-0.06, 0.305), (-0.145, 0.145), (0.004, 0.018), "screen", lv=0)
    for k in range(6):
        d.span((0.265 - k * 0.055, 0.3 - k * 0.055), (-0.12, -0.12 + (0.09, 0.15, 0.2, 0.12, 0.23, 0.17)[k]), (0.012, 0.024), "glow_amber" if k == 4 else "glow_cyan")
    for i in range(2):
        for j in range(3):
            d.span((-0.13 - i * 0.08, -0.075 - i * 0.08), (0.075 - j * 0.085, 0.13 - j * 0.085), (0.004, 0.026), ("steel_light", "safety", "steel_light", "graphite", "red", "steel_light")[i * 3 + j])
    d.solid((-0.275, 0.06, 0.004), Z, [(0.035, 0), (0.035, 0.018), (0.024, 0.03)], "safety", 10)
    # cover: protects the desk and lifts for the player; its inside is the big read-out
    hinge = Vector((cx, y1 + 0.075, z0 - 0.01))
    c = move(r, "Pultklappe", hinge, p, "Turn", X, -98, "door", "cover of the console swings up for a player nearby and shows the read-out", 4)
    e = Form(c, bone_frame(hinge, X, -up, n))                      # v = down the desk
    e.plate(cut_rect(-0.41, 0.41, -0.01, 0.41, 0.05, "cd"), -0.012, 0.012, "steel_light", 0.005, lv=2)
    e.span((-0.3, 0.3), (0.06, 0.33), (-0.022, -0.006), "screen", lv=0)
    for k in range(4):
        e.span((-0.25, 0.25 - k * 0.09), (0.1 + k * 0.055, 0.125 + k * 0.055), (-0.03, -0.016), ("glow_cyan", "glow_amber", "glow_cyan", "glow_mint")[k])
    e.tube((-0.39, 0, 0), (0.39, 0, 0), 0.018, "chrome", 8)
    e.warn((-0.33, 0.33), (0.3, 0.37), 0.012, 7)
    for s in (-1, 1):
        f.plate([(z0 - 0.035, y1 - 0.04), (z0 + 0.02, y1 - 0.04), (z0 + 0.012, y1 + 0.102), (z0 - 0.027, y1 + 0.102)], *sorted((s * 0.36, s * 0.382)), "steel_deep", lv=1)
    r.anchor("Bedienpult", (cx, FL, cz), p)
    # cable duct into the body
    pen(p).span((cx - 0.12, cx + 0.12), (FL - 0.006, 0.46), (1.2, 1.5), "graphite", lv=1)
    return p


# ------------------------------------------------------------------ build
def build(r):
    plinth(r)
    s = body(r)
    heap(r, s)
    spreader(r, s)
    level_column(r, s)
    side_flange(s)
    rear(r, s)
    console(r)
    outlet(r)
    colliders(r)


def colliders(r):
    # the proxies of the old model, unchanged
    r.collider("Silo", (0, 1.9, 0), (3.3, 3.8, 3.3))
    r.collider("Sockel", (0, 0.15, 0), (3.7, 0.3, 3.7))
    r.collider("Trichter", (0, 4.1, -0.6), (1.4, 0.8, 1.4))
    r.collider("Auslass", (1.72, 1.0, 0), (0.56, 0.9, 1.0))
    r.collider("Pult", (1.15, 0.95, 1.55), (0.9, 1.3, 0.6))
    r.collider("Zellenrad", (1.7, 1.62, 0), (0.5, 0.46, 0.92))
