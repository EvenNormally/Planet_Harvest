"""g06 Pufferlager (Building_Buffer): 4 x 4 m grid building, 4.5 m tall, a silo that stores material between two beam chains.

Unity space, metres, +z = front (console, status lamp, fill gauge), +x = outlet side. Everything the code looks up keeps the
place of the old model (Tools/Blender/buildings/models_buildings.py): "Port_In" (0, 4.8, -0.6) over the intake funnel,
"Port_Out" (2.3, 1.0, 0) in front of the outlet nozzle, "Bedienpult" (1.15, 0.3, 1.55), status lamp at (-1.4, 2.5, 1.4),
level marks Stufe1..3 on the console, colliders Silo / Sockel / Trichter / Auslass / Pult.

A round silo (armour panels in three tiers between vertical ribs, orange collars) on a chamfered 3.84 m plinth; a domed
shoulder carries the top deck with the intake funnel (agitator rotor inside, beam catcher ring on its rim), two compaction
rams, two vent fans and a warning beacon. Two fill gauges (front and left) are telescoping columns that rise with the fill
level, a dial on the front shows it as well. On the outlet side a cellular wheel feeds the beam nozzle, closed by a sliding
gate. Back: service ladder with cage, vibrator motor, maintenance hatch.

Rest pose = empty, idle and closed: gauges retracted, rams up, gate down, hatch shut. Every moving part is declared with
r.moving(...) (gebaeude_kit: MOTION TABLE). The kit has no "fill" signal yet; this module adds it to gebaeude_kit.SIGNALS
at import (the game's BuildingRig.Signal.Fill, 0..1 = stored volume / capacity).
"""
import math

from mathutils import Matrix, Vector

import gebaeude_kit as G
from gebaeude_kit import (PLAN, Pen, X, Y, Z, K, bone_frame, cut_rect, trs)
from pump_kit import hexc
import pump_kit as P

if "fill" not in G.SIGNALS:
    G.SIGNALS = G.SIGNALS + ("fill",)      # BuildingRig.Signal.Fill (0..1), see the module docstring

K.PALETTE.update({
    "violet_dark": (hexc("#5A3F9E"), K.PAINTED),
    "glow_violet": (hexc("#C9A8FF"), K.CRYSTAL),
})

NAME = "Building_Buffer"
DESCRIPTION = ("Pufferlager 4 x 4 m: Silo mit Panzerplatten in drei Ringen, Einlauftrichter oben (Port_In) mit Ruehrwerk und "
               "Strahlring, Auslass mit Zellenrad und Schieber an +x (Port_Out), zwei Teleskop-Fuellstandsanzeigen und Zeiger, "
               "zwei Pressen, zwei Luefter, Warnleuchte, Ruettler, Wartungsluke. Bewegte Teile siehe moving.")
SIZE = 4.0
FOOTPRINT = (4.0, 4.0)
HEIGHT = 4.5
LEVELS = 3
PARTS = ()
ANCHORS = ("Port_In",)
AO_REACH = 0.35

FL = 0.30                     # plinth top
R = 1.52                      # silo core radius
RA = 1.58                     # outside of the armour panels
TIERS = ((0.40, 1.27), (1.33, 2.20), (2.26, 3.16))     # armour tiers (y from, y to)
TOP = 3.30                    # top of the drum = start of the shoulder
DECK = 3.76                   # top deck
FUNNEL = (0.0, -0.6)          # x, z of the intake funnel axis
F_BASE = DECK - 0.02
LAMP = (-1.4, 2.5, 1.4)
CONSOLE = (1.15, 1.55)
OUT = (1.0, 2.3)              # outlet nozzle: centre height, Port_Out x
RIBS = tuple(15 + 30 * k for k in range(12))
GAUGES = (-15, -105)          # angles of the two fill gauge columns (from +z towards +x)
GAPS = ((-15, 6.0), (-105, 6.0))     # openings in the armour for the gauge columns: centre angle, half width (deg)
SEG, RISE = 0.6, 0.55         # gauge segments: height and rise per segment at full fill
HATCH = -150                  # maintenance hatch angle

CLEAR = (
    ("beam to Port_Out", (2.06, 0.8, -0.2), (2.6, 1.2, 0.2), ("Auslassschieber",)),
    ("beam to Port_In", (-0.45, 4.58, -1.05), (0.45, 5.0, -0.15), ()),
)

VIEWS = (
    ("vorne", (-6.2, 4.4, 7.8), (0.1, 2.0, 0.2), 34, (-1.3, 0, 2.6, 200)),
    ("hinten", (6.8, 5.2, -7.2), (0.0, 2.1, 0.0), 34, (2.5, 0, -1.6, 30)),
    ("oben", (-4.2, 10.8, 5.4), (0.0, 2.7, -0.2), 34, (-1.3, 0, 2.6, 200)),
    ("auslass", (8.2, 2.6, 3.4), (0.4, 1.8, 0.0), 34, (2.6, 0, 1.5, 250)),
    ("pult", (3.1, 2.1, 5.3), (0.6, 1.4, 1.3), 40, (-0.2, 0, 2.7, 170)),
)
WORK_VIEWS = (
    ("vorne", (-6.2, 4.4, 7.8), (0.1, 2.0, 0.2), 34, (-1.3, 0, 2.6, 200)),
    ("oben", (-3.0, 8.4, 3.6), (0.0, 3.6, -0.3), 36, None),
    ("auslass", (5.6, 2.4, 3.2), (1.4, 1.2, 0.0), 36, None),
)
WORK = {"power": 1, "working": 1, "door": 1, "gate": 1, "progress": 0.5, "swing": 0.6, "fill": 0.8}
WORK_SECONDS = 0.35


# ------------------------------------------------------------------ helpers
def at(a, r, y=0.0):
    """Point on a circle round the silo axis: angle a (degrees) from +z towards +x."""
    a = math.radians(a)
    return (r * math.sin(a), y, r * math.cos(a))


def normal(a):
    a = math.radians(a)
    return (math.sin(a), 0.0, math.cos(a))


def tangent(a):
    a = math.radians(a)
    return (math.cos(a), 0.0, -math.sin(a))


def surf(part, a, r, y=0.0, inside=False):
    """Pen on the silo wall at angle a: u = along the circumference, v = up, w = outwards from radius r."""
    return Pen(part, bone_frame(at(a, r, y), tangent(a), Y, normal(a)), inside)


def plan(part, y=0.0):
    """Pen with u = x, v = z, w = height above y."""
    return Pen(part, Matrix.Translation((0, y, 0)) @ PLAN)


def arc(pen, r0, r1, a0, a1, y0, y1, color, bevel=0.0, lv=None, step=3.0):
    """Curved slab round the silo axis: radius r0..r1, angle a0..a1 (degrees), height y0..y1."""
    n = max(1, int(math.ceil(abs(a1 - a0) / step)))
    verts, faces = [], []
    for i in range(n + 1):
        a = a0 + (a1 - a0) * i / n
        for r, y in ((r0, y0), (r1, y0), (r1, y1), (r0, y1)):
            verts.append(at(a, r, y))
    for i in range(n):
        for k in range(4):
            faces.append((4 * i + k, 4 * i + (k + 1) % 4, 4 * (i + 1) + (k + 1) % 4, 4 * (i + 1) + k))
    faces += [(0, 1, 2, 3), (4 * n + 3, 4 * n + 2, 4 * n + 1, 4 * n)]
    pen.put((verts, faces), Matrix.Identity(4), color, bevel, lv=lv)


def free(a0, a1):
    """Splits a0..a1 at the armour openings; returns the closed pieces."""
    pieces = [(a0, a1)]
    for c, h in GAPS:
        out = []
        for p0, p1 in pieces:
            for shift in (-360, 0, 360):
                g0, g1 = c - h + shift, c + h + shift
                if g0 < p1 and g1 > p0:
                    if p0 < g0:
                        out.append((p0, g0))
                    p0 = max(p0, g1)
            if p0 < p1:
                out.append((p0, p1))
        pieces = out
    return [p for p in pieces if p[1] - p[0] > 1.0]


def in_gap(a, extra=0.0):
    return any(abs((a - c + 180) % 360 - 180) < h + extra for c, h in GAPS)


# ------------------------------------------------------------------ plinth
def plinth(r):
    p = r.part("Sockel")
    q = plan(p)
    q.plate(cut_rect(-1.92, 1.92, -1.92, 1.92, 0.3), 0.0, 0.16, "graphite_dark", 0.035, lv=2)
    q.plate(cut_rect(-1.86, 1.86, -1.86, 1.86, 0.27), 0.16, FL, "deck", 0.025, lv=2)
    b = Pen(p)
    # glowing foot line in the dark band, hazard edge in front, anchor bolts round the silo
    for s in (-1, 1):
        b.span((-1.4, 1.4), (0.07, 0.1), sorted((s * 1.915, s * 1.93)), "glow_violet", 0, lv=1)
        b.span(sorted((s * 1.915, s * 1.93)), (0.07, 0.1), (-1.4, 1.4), "glow_violet", 0, lv=1)
    for k in range(8):
        x = -0.35 + k * 0.22
        if x + 0.16 < 0.68 or x > 1.62:
            q.plate([(x - 0.07, 1.72), (x + 0.05, 1.72), (x + 0.13, 1.82), (x + 0.01, 1.82)], FL - 0.004, FL + 0.005, "hazard", 0, lv=0)
    for k in range(16):
        b.screw(at(k * 22.5 + 11.25, 1.72, FL), Y, 0.04)
    for sx in (-1, 1):
        for sz in (-1, 1):
            # corner bumpers (low: they stay under the collider height check)
            c = (sx * 1.7, sz * 1.7)
            q.plate([(c[0] - sx * 0.2, sz * 1.93), (c[0] + sx * 0.08, sz * 1.93), (sx * 1.93, c[1] + sz * 0.08), (sx * 1.93, c[1] - sz * 0.2),
                     (sx * 1.8, c[1] - sz * 0.2), (c[0] - sx * 0.2, sz * 1.8)], 0.02, 0.2, "safety", 0.02, lv=1)
            b.screw((sx * 1.78, 0.2, sz * 1.78), Y, 0.03)
    # grates beside the silo
    for sx in (-1, 1):
        g = Pen(p, bone_frame((sx * 1.62, FL, -1.25), X, (0, 0, -1), Y))
        g.louvre((-0.15, 0.15), (-0.22, 0.22), (-0.01, 0.006), 5, lv=0)
    return p


# ------------------------------------------------------------------ silo
def silo(r):
    p = r.part("Silo")
    b = Pen(p)
    if b.lod < 2:
        # dark core: shows in the seams between the armour panels
        b.lathe((0, FL, 0), Y, [(0, 0), (R, 0), (R, TOP - FL), (0, TOP - FL)], "graphite", 48, lv=1)
    else:
        # far level: the armour as one white drum with its two orange collars and the violet middle band
        b.lathe((0, FL, 0), Y, [(0, 0), (RA, 0), (RA, TOP - FL), (0, TOP - FL)], "hull", 20, lv=2)
        for y0, y1 in ((FL, 0.40), (3.16, TOP)):
            b.ring((0, y0, 0), Y, RA - 0.01, RA + 0.07, 0, y1 - y0, "safety", 20, 0, lv=2)
        b.ring((0, 1.33, 0), Y, RA - 0.01, RA + 0.01, 0, 0.87, "violet", 20, 0, lv=2)
    # armour panels between the ribs, three tiers
    for t, (y0, y1) in enumerate(TIERS):
        for k in range(12):
            a0, a1 = RIBS[k] - 30 + 1.4, RIBS[k] - 1.4
            colour = "violet" if t == 1 and k % 3 == 0 else "hull_shade" if t == 0 else "hull"
            for p0, p1 in free(a0, a1):
                arc(b, R - 0.01, RA, p0, p1, y0, y1, colour, 0.012, lv=1)
                if t != 1 and p1 - p0 > 14:
                    # recessed lip and a pair of bolts on the big panels
                    m = (p0 + p1) / 2
                    arc(b, RA - 0.004, RA + 0.008, m - 6, m + 6, y1 - 0.12, y1 - 0.09, "graphite_dark", lv=0)
                    for e in (-1, 1):
                        b.screw(at(m + e * 9, RA, y0 + 0.1), normal(m + e * 9), 0.022)
                        b.screw(at(m + e * 9, RA, y1 - 0.2), normal(m + e * 9), 0.022)
    # collars: orange at the foot and under the shoulder, graphite between the tiers
    for y0, y1, colour, ext in ((FL, 0.40, "safety", 0.08), (1.27, 1.33, "graphite_dark", 0.025), (2.20, 2.26, "graphite_dark", 0.025),
                                (3.16, TOP, "safety", 0.06)):
        for p0, p1 in free(-180, 180):
            arc(b, R - 0.01, RA + ext, p0, p1, y0, y1, colour, 0.01 if ext > 0.05 else 0.0, lv=1 if ext > 0.05 else 0)
    # ribs between the panels
    for a in RIBS:
        if in_gap(a, 1.6) or a in (345 + 0,):
            continue
        f = surf(p, a, RA)
        f.span((-0.035, 0.035), (0.4, 3.16), (-0.02, 0.035), "graphite", 0.01, lv=1)
        for y in (0.84, 1.75, 2.7):
            f.span((-0.05, 0.05), (y - 0.06, y + 0.06), (0.0, 0.05), "safety", 0.006, lv=0)
            f.screw((0, y, 0.05), Z, 0.016)
    # vent louvres on the middle tier panels at the back and the sides
    for k in (4, 5, 7, 8, 10):
        m = RIBS[k] - 15
        g = surf(p, m, RA)
        g.plate(cut_rect(-0.24, 0.24, 1.56, 1.98, 0.05), -0.01, 0.012, "graphite_dark", 0, lv=1)
        g.louvre((-0.2, 0.2), (1.6, 1.94), (0.0, 0.03), 5, lv=0)
    # violet glow band on the middle tier panels that are violet
    for k in range(0, 12, 3):
        for p0, p1 in free(RIBS[k] - 26, RIBS[k] - 4):
            arc(b, RA - 0.004, RA + 0.008, p0, p1, 1.72, 1.78, "glow_violet", lv=0)
    shoulder(r, p)
    return p


def shoulder(r, p):
    b = Pen(p)
    b.lathe((0, TOP, 0), Y, [(0, 0), (RA + 0.02, 0), (RA, 0.06), (1.44, 0.24), (1.26, 0.39), (1.17, 0.44), (1.17, DECK - TOP),
                              (0, DECK - TOP)], "hull", 48, lv=2)
    # radial stiffeners and a glow ring on the shoulder
    for k in range(12):
        a = k * 30
        if a == 0:
            continue
        f = Pen(p, bone_frame(at(a, 0, TOP), normal(a), Y, tangent(a)))
        f.plate([(1.17, 0.44), (1.26, 0.39), (1.44, 0.24), (RA, 0.06), (RA + 0.02, 0.0), (RA + 0.02, 0.04), (1.47, 0.27), (1.29, 0.43),
                 (1.17, 0.48)], -0.025, 0.025, "graphite", 0.0, lv=1)
    b.ring((0, TOP + 0.13, 0), Y, 1.5, 1.535, 0, 0.03, "glow_violet", 48, 0, lv=1)
    for k in range(24):
        a = 7.5 + 15 * k
        b.screw(at(a, RA + 0.06, TOP - 0.07), normal(a), 0.02)
    # top deck: graphite plate with a hazard ring at its edge
    b.lathe((0, DECK - 0.02, 0), Y, [(0, 0), (1.15, 0), (1.15, 0.04), (0, 0.04)], "deck", 40, lv=1)
    for k in range(20):
        a0 = k * 18
        arc(b, 1.02, 1.12, a0 + 1, a0 + 9, DECK + 0.02, DECK + 0.026, "hazard", lv=0)
        arc(b, 1.02, 1.12, a0 + 9, a0 + 17, DECK + 0.02, DECK + 0.026, "graphite_dark", lv=0)
    # front label plate between the gauge and the dial (storage cells)
    f = surf(p, 0, RA + 0.01)
    f.plate(cut_rect(-0.27, 0.27, 2.45, 2.98, 0.08), 0.0, 0.025, "graphite_dark", 0.008, lv=1)
    for i in range(3):
        for j in range(3 - abs(i - 1) // 2 if i != 1 else 3):
            cx, cy = -0.14 + i * 0.14, 2.58 + j * 0.13 - (0.065 if i != 1 else 0)
            hx = [(cx + 0.06 * math.cos(math.radians(60 * h + 30)), cy + 0.06 * math.sin(math.radians(60 * h + 30))) for h in range(6)]
            f.plate(hx, 0.02, 0.032, "glow_violet" if (i + j) % 2 else "violet", 0, lv=0)


# ------------------------------------------------------------------ fill gauges
def gauge_column(r, silo_part, a, tag):
    """Open channel in the armour with a telescoping column that rises with the fill level (four nested segments)."""
    f = surf(silo_part, a, R)
    f.span((-0.16, 0.16), (0.4, 3.16), (-0.01, 0.02), "violet_dark", 0, lv=1)
    for k in range(20):
        y = 1.05 + k * 0.105
        f.span((-0.07, 0.07) if k % 5 == 4 else (-0.035, 0.035), (y - 0.008, y + 0.008), (0.02, 0.026), "hull", 0, lv=0)
    for s in (-1, 1):
        f.span(sorted((s * 0.115, s * 0.175)), (0.38, 3.18), (0.0, 0.1), "graphite", 0.01, lv=1)
        f.span(sorted((s * 0.112, s * 0.118)), (1.0, 3.1), (0.04, 0.08), "glow_violet", 0, lv=0)
        for k in range(1, 5):
            y = 0.95 + k * RISE
            f.span(sorted((s * 0.13, s * 0.2)), (y - 0.012, y + 0.012), (0.06, 0.105), "safety" if k == 4 else "hull", 0, lv=0)
    # base housing that hides the retracted column, cap at the top
    f.plate(cut_rect(-0.19, 0.19, 0.32, 1.0, 0.05, "cd"), 0.0, 0.16, "hull", 0.015, lv=1)
    f.span((-0.15, 0.15), (0.97, 1.0), (0.02, 0.13), "graphite_dark", 0, lv=0)
    f.span((-0.14, 0.14), (0.55, 0.62), (0.155, 0.165), "safety", 0, lv=0)
    f.span((-0.19, 0.19), (3.16, 3.24), (0.0, 0.13), "safety", 0.01, lv=1)
    pen = f
    parent = silo_part
    for k in range(4):
        half = 0.085 - k * 0.012
        depth = (0.025 + k * 0.006, 0.12 - k * 0.006)
        base = 0.36
        piv = pen.at((0, base + SEG, (depth[0] + depth[1]) / 2))
        part = r.moving(f"Pegel{tag}_{k}", tuple(piv), parent, "Slide", Y, RISE, "fill",
                        f"fill gauge segment {k + 1} of 4: rises {RISE} m at full fill (the column is nested, the four add up)", bright=True)
        q = surf(part, a, R)
        q.span((-half, half), (base, base + SEG), depth, "graphite", 0.008, lv=1)
        q.span((-half + 0.015, half - 0.015), (base + 0.04, base + SEG - 0.05), (depth[1] - 0.004, depth[1] + 0.004), "glow_violet", 0, lv=1)
        q.span((-half - 0.008, half + 0.008), (base + SEG - 0.04, base + SEG), (depth[0] - 0.006, depth[1] + 0.006), "safety", 0.004, lv=1)
        parent = part


def dial(r, silo_part):
    a, y = 15, 1.78
    f = surf(silo_part, a, RA)
    f.plate(cut_rect(-0.27, 0.27, y - 0.3, y + 0.28, 0.1), -0.02, 0.08, "hull", 0.015, lv=1)
    f.plate(cut_rect(-0.24, 0.24, y - 0.27, y + 0.25, 0.08), 0.08, 0.09, "graphite_dark", 0, lv=1)
    c = Vector(at(a, RA + 0.09, y)) + Vector(normal(a)) * 0.0
    P.gauge(silo_part, tuple(c + Vector(normal(a)) * 0.03), 0.19, normal(a))
    # violet band on the scale: the needle starts at the left (empty) and turns clockwise to the right (full)
    tip = c + Vector(normal(a)) * 0.065
    piv = tuple(tip)
    part = r.moving("Zeiger", piv, silo_part, "Turn", normal(a), -240, "fill", "fill dial needle: empty = left, full = right")
    m = Pen(part, bone_frame(piv, tangent(a), Y, normal(a)))
    d = (math.cos(math.radians(210)), math.sin(math.radians(210)))
    m.plate([(d[0] * 0.15 - d[1] * 0.012, d[1] * 0.15 + d[0] * 0.012), (d[0] * 0.15 + d[1] * 0.012, d[1] * 0.15 - d[0] * 0.012),
             (-d[0] * 0.03 + d[1] * 0.02, -d[1] * 0.03 - d[0] * 0.02), (-d[0] * 0.03 - d[1] * 0.02, -d[1] * 0.03 + d[0] * 0.02)],
            0.0, 0.012, "safety", 0, lv=1)
    m.lathe((0, 0, 0), Z, [(0.03, 0), (0.03, 0.02), (0, 0.03)], "graphite_dark", 10, lv=1)
    f.span((-0.14, 0.14), (y - 0.24, y - 0.2), (0.09, 0.1), "glow_violet", 0, lv=0)


# ------------------------------------------------------------------ console and lamp
def console(r):
    p = r.part("Pult")
    cx, cz = CONSOLE
    f = Pen(p, bone_frame((cx, 0, 0), Z, Y, X))
    body = [(1.22, FL), (1.80, FL), (1.80, 0.42), (1.765, 0.46), (1.765, 1.10), (1.82, 1.16), (1.34, 1.36), (1.22, 1.36)]
    f.plate(body, -0.38, 0.38, "hull", 0.02, lv=2)
    for s in (-1, 1):
        f.plate([(1.2, FL), (1.82, FL), (1.82, 1.14), (1.86, 1.19), (1.34, 1.40), (1.2, 1.40)], *sorted((s * 0.38, s * 0.44)), "safety", 0.015, lv=1)
    f.span((1.78, 1.81), (0.32, 0.42), (-0.3, 0.3), "graphite_dark", 0, lv=0)
    b = Pen(p)
    for k in range(3):
        b.box((cx - 0.26 + k * 0.26, 0.56, 1.775), (0.16, 0.12, 0.02), "graphite_dark", bevel=0, lv=0)
        b.box((cx - 0.26 + k * 0.26, 0.56, 1.785), (0.1, 0.04, 0.01), ("glow_violet", "glow_cyan", "glow_amber")[k], bevel=0, lv=0)
    # slanted desk: screen with fill bars, keys, a big round button
    up = Vector((0, 0.936, 0.351))
    d = Pen(p, bone_frame((cx, 1.27 + 0.005, 1.58), X, Vector((0, 0.351, -0.936)), up))
    d.span((-0.36, 0.36), (-0.2, 0.2), (0.0, 0.016), "graphite", 0.005, lv=1)
    d.span((-0.32, 0.06), (-0.15, 0.15), (0.014, 0.024), "screen", 0, lv=0)
    for k in range(6):
        h = (0.1, 0.16, 0.22, 0.18, 0.24, 0.12)[k]
        d.span((-0.3 + k * 0.058, -0.26 + k * 0.058), (-0.12, -0.12 + h), (0.022, 0.03), "glow_violet" if k != 4 else "glow_amber", 0, lv=0)
    for k in range(4):
        d.box((0.12 + (k % 2) * 0.08, 0.07 - (k // 2) * 0.09, 0.02), (0.06, 0.06, 0.03), ("safety", "hull", "petrol", "red")[k], bevel=0.006, lv=0)
    d.lathe((0.29, 0.0, 0.014), Z, [(0.05, 0), (0.05, 0.02), (0.04, 0.035), (0, 0.04)], "red", 12, lv=0)
    d.ring((0.29, 0.0, 0.014), Z, 0.05, 0.065, 0, 0.012, "hazard", 12, 0, lv=0)
    # cable duct from the console into the silo
    b.span((cx - 0.12, cx + 0.12), (FL, 0.5), (1.1, 1.24), "graphite", 0.01, lv=1)
    b.hose([(cx + 0.2, 1.0, 1.22), (cx + 0.2, 1.0, 1.15), (cx + 0.34, 1.0, 1.1)], 0.025, "hose", 0.05, 6, lv=0)
    P.level_marks(r, p, (0.89, 0.95, 1.8), 3, 0.26)
    r.anchor("Bedienpult", (cx, FL, cz), p)
    return p


def lamp(r, silo_part):
    x, y, z = LAMP
    b = Pen(silo_part)
    root = Vector(at(-45, RA + 0.03, 2.27))
    b.box(tuple(root), (0.16, 0.26, 0.16), "graphite", rot=(0, -45, 0), bevel=0.02, lv=1)
    b.tube(tuple(root), (x, 2.27, z), 0.045, "graphite", 10, lv=1)
    b.hose([tuple(root + Vector((0, -0.11, 0))), (x * 0.94, 2.12, z * 0.94), (x, 2.2, z)], 0.02, "graphite_dark", 0.08, 6, lv=0)
    b.lathe((x, 2.2, z), Y, [(0, 0), (0.1, 0), (0.15, 0.05), (0.15, 0.13), (0.13, 0.15)], "safety", 16, lv=1)
    for a in (0, 120, 240):
        c, s = math.cos(math.radians(a + 30)), math.sin(math.radians(a + 30))
        b.hose([(x + 0.15 * c, y - 0.14, z + 0.15 * s), (x + 0.15 * c, y + 0.16, z + 0.15 * s), (x, y + 0.2, z)], 0.008, "graphite", 0.05, 5, lv=0)
    p = r.part("Statuslampe", pivot=LAMP, parent=silo_part)
    Pen(p).lathe((x, y - 0.15, z), Y, [(0.13, 0), (0.145, 0.06), (0.145, 0.2), (0.11, 0.28), (0, 0.31)], "lamp", 18, lv=2)
    b.lathe((x, y + 0.17, z), Y, [(0.06, 0), (0.06, 0.02), (0, 0.03)], "graphite", 10, lv=0)


# ------------------------------------------------------------------ outlet
def outlet(r, silo_part):
    p = r.part("Auslass")
    y = OUT[0]
    f = Pen(p, bone_frame((0, 0, 0), (0, 0, -1), Y, X))           # u = -z, v = y, w = x
    # housing between the silo and the nozzle; its back reaches into the armour opening
    f.plate(cut_rect(-0.46, 0.46, 0.58, 1.42, 0.1), 1.48, 1.9, "hull", 0.025, lv=2)
    for k in range(4):
        f.span((-0.3 + k * 0.2 - 0.06, -0.3 + k * 0.2 + 0.06), (1.42, 1.44), (1.58, 1.84), "graphite_dark", 0, lv=0)
    f.plate(cut_rect(-0.4, 0.4, 0.64, 1.36, 0.08), 1.9, 1.95, "graphite", 0.01, lv=1)
    for s in (-1, 1):
        f.span(sorted((s * 0.46, s * 0.5)), (0.6, 1.4), (1.48, 1.86), "safety", 0.01, lv=1)
        f.span(sorted((s * 0.465, s * 0.475)), (0.75, 1.25), (1.6, 1.74), "glow_violet", 0, lv=0)
    for e in (0.68, 1.32):
        for k in range(3):
            f.screw((-0.3 + k * 0.3, e, 1.95), X, 0.018)
    # support legs on the plinth (inside the silo collider)
    for s in (-1, 1):
        f.span(sorted((s * 0.28, s * 0.36)), (FL, 0.6), (1.5, 1.7), "graphite", 0.01, lv=1)
    # nozzle: orange ring, violet core
    b = Pen(p)
    b.ring((1.95, y, 0), X, 0.17, 0.27, 0, 0.08, "safety", 24, lv=1)
    b.ring((1.95, y, 0), X, 0.13, 0.17, -0.02, 0.05, "graphite", 20, 0, lv=1)
    b.lathe((1.93, y, 0), X, [(0.13, 0), (0.13, 0.03), (0.08, 0.06), (0, 0.065)], "glow_violet", 16, lv=1)
    for k in range(4):
        aa = math.radians(45 + 90 * k)
        b.box((2.0, y + 0.22 * math.sin(aa), 0.22 * math.cos(aa)), (0.04, 0.05, 0.05), "graphite_dark", bevel=0, lv=0)
    # gate guides on the nozzle face
    for s in (-1, 1):
        b.span((1.95, 2.06), (0.66, 1.8), sorted((s * 0.3, s * 0.36)), "graphite", 0.008, lv=1)
        b.span((2.0, 2.06), (0.66, 1.8), sorted((s * 0.285, s * 0.3)), "graphite_dark", 0, lv=0)
    b.span((1.95, 2.012), (1.74, 1.8), (-0.36, 0.36), "graphite", 0.008, lv=1)
    gate = r.moving("Auslassschieber", (2.035, 0.72, 0), p, "Slide", Y, 0.5, "working",
                    "slide gate in front of the nozzle: down = closed, opens upwards while material leaves")
    g = Pen(gate)
    g.span((2.02, 2.05), (0.72, 1.28), (-0.284, 0.284), "hull", 0.006, lv=1)
    g.hazard((2.052, 0.8, 0), (0.5, 0.1, 0.006), 4, rot=(0, 90, 0), lv=0)
    g.span((2.05, 2.06), (1.1, 1.22), (-0.06, 0.06), "graphite_dark", 0, lv=0)
    # cellular wheel on top of the housing: end plates, chute from the silo, rotor
    for s in (-1, 1):
        b.tube((1.7, 1.62, s * 0.36), (1.7, 1.62, s * 0.42), 0.22, "graphite", 20, lv=1)
        b.tube((1.7, 1.62, s * 0.42), (1.7, 1.62, s * 0.45), 0.08, "safety", 12, lv=0)
        b.box((1.7, 1.48, s * 0.39), (0.4, 0.14, 0.06), "graphite", bevel=0.01, lv=1)
    b.span((1.46, 1.56), (1.4, 1.7), (-0.3, 0.3), "graphite_dark", 0.01, lv=1)
    b.span((1.5, 1.57), (1.66, 1.76), (-0.32, 0.32), "safety", 0.008, lv=1)
    wheel = r.moving("Zellenrad", (1.7, 1.62, 0), p, "Spin", Z, 120, "working", "cellular wheel feeds the nozzle while the outlet works")
    w = Pen(wheel)
    w.tube((1.7, 1.62, -0.36), (1.7, 1.62, 0.36), 0.06, "chrome", 12, lv=1)
    for k in range(8):
        aa = math.radians(22.5 + 45 * k)
        c, s = math.cos(aa), math.sin(aa)
        w.box((1.7 + 0.12 * c, 1.62 + 0.12 * s, 0), (0.13, 0.025, 0.7), "safety" if k % 2 else "graphite", rot=(0, 0, math.degrees(aa)), bevel=0, lv=1)
    r.anchor("Port_Out", (OUT[1], y, 0), p)
    return p


# ------------------------------------------------------------------ top deck
def funnel(r, silo_part):
    p = r.part("Trichter")
    fx, fz = FUNNEL
    b = Pen(p)
    b.lathe((fx, F_BASE, fz), Y, [(0, 0), (0.34, 0), (0.34, 0.24), (0.86, 0.66), (0.88, 0.68), (0.88, 0.73), (0.79, 0.73), (0.79, 0.69),
                                   (0.31, 0.3), (0, 0.3)], "safety", 40, lv=2)
    b.ring((fx, F_BASE, fz), Y, 0.3, 0.42, 0.02, 0.12, "graphite", 24, lv=1)
    b.ring((fx, F_BASE + 0.13, fz), Y, 0.33, 0.37, 0, 0.03, "glow_violet", 20, 0, lv=0)
    # graphite stiffeners on the cone and bolts on the lip
    for k in range(8):
        a = 22.5 + 45 * k
        g = Pen(p, bone_frame((fx, F_BASE, fz), normal(a), Y, tangent(a)))
        g.plate([(0.33, 0.12), (0.37, 0.12), (0.37, 0.25), (0.88, 0.68), (0.84, 0.68), (0.33, 0.25)], -0.02, 0.02, "graphite", 0, lv=1)
        b.screw((fx + 0.835 * math.sin(math.radians(a)), F_BASE + 0.73, fz + 0.835 * math.cos(math.radians(a))), Y, 0.016)
    # wear ring inside
    b.ring((fx, F_BASE + 0.31, fz), Y, 0.32, 0.35, 0, 0.03, "graphite_dark", 20, 0, lv=0)
    rotor = r.moving("Einlassrotor", (fx, F_BASE + 0.3, fz), p, "Spin", Y, 90, "working", "agitator in the intake funnel turns while material arrives")
    q = Pen(rotor)
    q.tube((fx, F_BASE + 0.3, fz), (fx, F_BASE + 0.58, fz), 0.05, "graphite", 12, lv=1)
    q.lathe((fx, F_BASE + 0.58, fz), Y, [(0.07, 0), (0.07, 0.03), (0.04, 0.06), (0, 0.07)], "safety", 12, lv=1)
    for k in range(3):
        a = 120 * k
        g = Pen(rotor, bone_frame((fx, F_BASE, fz), normal(a), Y, tangent(a)))
        g.plate([(0.04, 0.33), (0.3, 0.33), (0.62, 0.62), (0.04, 0.62)], -0.016, 0.016, "chrome" if k else "hull", 0, lv=1)
        g.span((0.58, 0.62), (0.56, 0.62), (-0.02, 0.02), "glow_violet", 0, lv=0)
    ring = r.moving("Strahlring", (fx, F_BASE + 0.73, fz), p, "Spin", Y, 40, "power", "beam catcher ring on the funnel rim turns while powered")
    q = Pen(ring)
    q.ring((fx, F_BASE + 0.73, fz), Y, 0.8, 0.87, 0, 0.035, "graphite", 40, lv=1)
    q.ring((fx, F_BASE + 0.765, fz), Y, 0.81, 0.84, 0, 0.008, "glow_violet", 40, 0, lv=0)
    for k in range(3):
        a = 120 * k + 60
        g = Pen(ring, bone_frame((fx, F_BASE + 0.73, fz), normal(a), Y, tangent(a)))
        g.plate([(0.8, 0.0), (0.88, 0.0), (0.87, 0.05), (0.8, 0.06)], -0.04, 0.04, "safety", 0, lv=1)
        g.lathe((0.825, 0.055, 0), (-1, 0.5, 0), [(0.02, 0), (0.014, 0.03), (0, 0.04)], "glow_violet", 8, lv=0)
    r.anchor("Port_In", (fx, 4.8, fz), p)
    return p


def presses(r, silo_part):
    b = Pen(silo_part)
    for i, s in enumerate((-1, 1)):
        x, z = s * 0.62, 0.42
        b.lathe((x, DECK, z), Y, [(0.16, 0), (0.16, 0.03), (0.12, 0.05), (0, 0.05)], "graphite", 16, lv=1)
        b.screws((x, DECK + 0.03, z), Y, 0.14, 6, 0.014)
        b.tube((x, DECK + 0.04, z), (x, DECK + 0.34, z), 0.1, "hull", 16, lv=1)
        b.ring((x, DECK + 0.12, z), Y, 0.098, 0.112, 0, 0.05, "safety", 16, 0, lv=0)
        b.ring((x, DECK + 0.3, z), Y, 0.098, 0.115, 0, 0.05, "graphite", 16, 0, lv=0)
        b.hose([(x - s * 0.1, DECK + 0.1, z), (x - s * 0.2, DECK + 0.08, z - 0.05), (x - s * 0.24, DECK + 0.005, z - 0.1)], 0.02, "hose", 0.05, 6, lv=0)
        ram = r.moving(f"Presse{i}", (x, DECK + 0.34, z), silo_part, "Slide", Y, -0.22, "working",
                       "compaction ram pushes down while material is stored")
        q = Pen(ram)
        q.tube((x, DECK + 0.1, z), (x, DECK + 0.6, z), 0.04, "chrome", 10, lv=1)
        q.box((x, DECK + 0.63, z), (0.26, 0.07, 0.14), "safety", bevel=0.015, lv=1)
        q.box((x, DECK + 0.67, z), (0.12, 0.015, 0.06), "glow_violet", bevel=0, lv=0)


def fans(r, silo_part):
    b = Pen(silo_part)
    for i, s in enumerate((-1, 1)):
        x, z = s * 0.7, -0.35
        b.lathe((x, DECK, z), Y, [(0.2, 0), (0.2, 0.18), (0.18, 0.2), (0.16, 0.2), (0.16, 0.06), (0, 0.06)], "graphite", 20, lv=1)
        b.ring((x, DECK + 0.08, z), Y, 0.198, 0.212, 0, 0.04, "safety", 20, 0, lv=0)
        fan = r.moving(f"Luefter{i}", (x, DECK + 0.14, z), silo_part, "Spin", Y, 280 * s, "power", "vent fan in the top deck")
        Pen(fan).fan((x, DECK + 0.14, z), Y, 0.15, 5, color="graphite_dark", tip="safety", depth=0.03, lv=1)
        for k in range(4):
            b.box((x, DECK + 0.19, z - 0.105 + k * 0.07), (0.3, 0.012, 0.016), "chrome", bevel=0, lv=0)


def beacon(r, silo_part):
    x, z = 0.0, 0.88
    b = Pen(silo_part)
    b.lathe((x, DECK, z), Y, [(0.13, 0), (0.13, 0.03), (0.1, 0.05), (0.08, 0.1), (0.1, 0.12)], "safety", 16, lv=1)
    b.screws((x, DECK + 0.03, z), Y, 0.11, 4, 0.014, phase=math.pi / 4)
    part = r.moving("Warnleuchte", (x, DECK + 0.12, z), silo_part, "Spin", Y, 220, "working", "warning beacon reflector turns while the store works")
    q = Pen(part)
    q.lathe((x, DECK + 0.12, z), Y, [(0.085, 0), (0.09, 0.12), (0.05, 0.16), (0, 0.17)], "glow_amber", 14, lv=1)
    arcp = [(0.07 * math.cos(math.radians(a)), 0.07 * math.sin(math.radians(a))) for a in range(-70, 71, 20)]
    arcp += [(0.056 * math.cos(math.radians(a)), 0.056 * math.sin(math.radians(a))) for a in range(70, -71, -20)]
    Pen(part, Matrix.Translation((x, DECK + 0.14, z)) @ PLAN).plate(arcp, 0.0, 0.1, "chrome", 0, lv=1)
    for a in range(0, 360, 90):
        c, s = math.cos(math.radians(a + 45)), math.sin(math.radians(a + 45))
        b.hose([(x + 0.105 * c, DECK + 0.12, z + 0.105 * s), (x + 0.1 * c, DECK + 0.28, z + 0.1 * s), (x, DECK + 0.31, z)], 0.008, "graphite", 0.04, 5, lv=0)


# ------------------------------------------------------------------ back: ladder, vibrator, hatch
def deck_rail(silo_part):
    """Low guard rail round the top deck, open at the back where the ladder arrives."""
    b = Pen(silo_part)
    posts = [a for a in range(-150, 151, 30)]
    for a in posts:
        b.tube(at(a, 1.07, DECK), at(a, 1.07, DECK + 0.3), 0.02, "graphite", 6, chamfer=0, lv=0)
        b.lathe(at(a, 1.07, DECK), Y, [(0.04, 0), (0.04, 0.02), (0, 0.025)], "graphite_dark", 8, lv=0)
    for y, c in ((DECK + 0.3, "safety"), (DECK + 0.16, "graphite")):
        pts = [at(a, 1.07, y) for a in range(-150, 151, 10)]
        b.hose(pts, 0.018, c, 0.0, 6, lv=0)


def junction(silo_part):
    """Power junction box on the back left corner of the plinth, conduit into the silo."""
    b = Pen(silo_part)
    c = (-1.5, FL, -1.5)
    b.box((c[0], FL + 0.24, c[2]), (0.3, 0.48, 0.3), "hull", rot=(0, 45, 0), bevel=0.03, lv=1)
    b.box((c[0], FL + 0.5, c[2]), (0.34, 0.05, 0.34), "safety", rot=(0, 45, 0), bevel=0.01, lv=1)
    n = Pen(silo_part, bone_frame((c[0] - 0.106, FL, c[2] + 0.106), (0.7071, 0, 0.7071), Y, (-0.7071, 0, 0.7071)))
    n.span((-0.1, 0.1), (0.12, 0.4), (0.0, 0.012), "graphite_dark", 0, lv=0)
    n.span((-0.06, 0.06), (0.32, 0.36), (0.01, 0.018), "glow_violet", 0, lv=0)
    n.hazard((0, 0.18, 0.014), (0.16, 0.06, 0.006), 3, lv=0)
    b.hose([(c[0] + 0.1, FL + 0.38, c[2] + 0.1), (-1.26, FL + 0.38, -1.26), (-1.14, FL + 0.6, -1.14)], 0.035, "hose", 0.1, 8, lv=0)


def ladder(silo_part):
    b = Pen(silo_part)
    z = -1.74
    for s in (-1, 1):
        x = s * 0.22
        b.tube((x, FL + 0.01, z), (x, DECK + 0.2, z), 0.026, "safety", 8, lv=1)
        b.hose([(x, DECK + 0.2, z), (x, DECK + 0.32, z + 0.06), (x, DECK + 0.3, -1.3), (x, DECK + 0.02, -1.12)], 0.026, "safety", 0.1, 8, lv=1)
        for y in (0.6, 1.5, 2.4, 3.2):
            b.tube((x, y, z), (x, y, -RA + 0.02), 0.018, "graphite", 6, chamfer=0, lv=0)
    for k in range(int((DECK - 0.5) / 0.3)):
        y = 0.55 + k * 0.3
        b.tube((-0.22, y, z), (0.22, y, z), 0.016, "chrome", 6, chamfer=0, lv=0)
    # cage from 2.3 m upwards
    for y in (2.3, 2.75, 3.2, 3.65):
        pts = [(0.3 * math.cos(math.radians(a)), y, z - 0.3 * math.sin(math.radians(a))) for a in range(0, 181, 30)]
        b.hose([(0.22, y, z)] + pts + [(-0.22, y, z)], 0.014, "graphite", 0.04, 5, lv=0)
    for a in (40, 90, 140):
        x, dz = 0.3 * math.cos(math.radians(a)), 0.3 * math.sin(math.radians(a))
        b.tube((x, 2.3, z - dz), (x, 3.65, z - dz), 0.012, "graphite", 5, chamfer=0, lv=0)


def vibrator(r, silo_part):
    a, y = 135, 0.95
    f = surf(silo_part, a, RA)
    f.plate(cut_rect(-0.2, 0.2, y - 0.25, y + 0.25, 0.06), 0.0, 0.05, "graphite", 0.01, lv=1)
    f.span((-0.13, 0.13), (y - 0.13, y + 0.13), (0.05, 0.25), "violet", 0.02, lv=1)
    f.span((-0.135, 0.135), (y + 0.02, y + 0.06), (0.05, 0.252), "safety", 0, lv=0)
    for k in range(4):
        f.screw((-0.16 + (k % 2) * 0.32, y - 0.21 + (k // 2) * 0.42, 0.05), Z, 0.018)
    c = Vector(at(a, RA + 0.3, y))
    part = r.moving("Ruettler", tuple(c), silo_part, "Spin", normal(a), 360, "working",
                    "unbalanced vibrator flywheel shakes material loose while the outlet works")
    P.flywheel(part, tuple(c), 0.15, 0.05, spokes=4, rim="safety", axis=normal(a))


def hatch(r, silo_part):
    a, y0, y1 = HATCH, 0.48, 1.14
    f = surf(silo_part, a, RA)
    f.plate(cut_rect(-0.3, 0.3, y0 - 0.05, y1 + 0.05, 0.1), -0.06, 0.05, "graphite", 0.012, lv=1)
    f.plate(cut_rect(-0.26, 0.26, y0 - 0.01, y1 + 0.01, 0.08), 0.05, 0.06, "graphite_dark", 0, lv=0)
    hinge = surf(silo_part, a, RA).at((-0.27, (y0 + y1) / 2, 0.07))
    for v in (y0 + 0.1, y1 - 0.1):
        f.tube((-0.28, v - 0.05, 0.07), (-0.28, v + 0.05, 0.07), 0.025, "chrome", 8, lv=0)
    part = r.moving("Wartungsluke", tuple(hinge), silo_part, "Turn", Y, -100, "door", "maintenance hatch on the back swings open on its side hinge")
    q = surf(part, a, RA)
    q.plate(cut_rect(-0.25, 0.25, y0, y1, 0.08), 0.06, 0.1, "hull", 0.012, lv=1)
    q.plate(cut_rect(-0.19, 0.19, y0 + 0.06, y1 - 0.06, 0.05), 0.1, 0.11, "violet", 0, lv=0)
    q.span((0.12, 0.2), (y0 + 0.28, y0 + 0.38), (0.1, 0.14), "safety", 0.005, lv=0)
    q.tube((-0.28, y0 + 0.15, 0.07), (-0.28, y1 - 0.15, 0.07), 0.02, "chrome", 8, lv=0)
    q.hazard((0.0, y1 - 0.12, 0.11), (0.32, 0.08, 0.006), 3, lv=0)


def pipes(silo_part):
    """Sensor line from the dial up to the deck and a cable riser on the left."""
    b = Pen(silo_part)
    for a, y0, y1, c in ((30, 0.42, 3.16, "hose"), (-60, 0.42, 3.16, "safety")):
        b.tube(at(a, RA + 0.05, y0), at(a, RA + 0.05, y1), 0.025, c, 8, lv=0)
        for y in (0.8, 1.7, 2.6):
            b.box(at(a, RA + 0.03, y), (0.07, 0.06, 0.07), "graphite", rot=(0, a, 0), bevel=0, lv=0)


# ------------------------------------------------------------------ build
def build(r):
    plinth(r)
    s = silo(r)
    for a, tag in zip(GAUGES, (0, 1)):
        gauge_column(r, s, a, tag)
    dial(r, s)
    console(r)
    lamp(r, s)
    outlet(r, s)
    funnel(r, s)
    presses(r, s)
    fans(r, s)
    beacon(r, s)
    ladder(s)
    deck_rail(s)
    junction(s)
    vibrator(r, s)
    hatch(r, s)
    pipes(s)
    colliders(r)


def colliders(r):
    # ---- the old proxies, unchanged
    r.collider("Silo", (0, 1.9, 0), (3.3, 3.8, 3.3))
    r.collider("Sockel", (0, 0.15, 0), (3.7, 0.3, 3.7))
    r.collider("Trichter", (0, 4.1, -0.6), (1.4, 0.8, 1.4))
    r.collider("Auslass", (1.72, 1.0, 0), (0.56, 0.9, 1.0))
    r.collider("Pult", (1.15, 0.95, 1.55), (0.9, 1.3, 0.6))
    # ---- new: the cellular wheel on the outlet housing
    r.collider("Zellenrad", (1.7, 1.62, 0), (0.5, 0.46, 0.92))
