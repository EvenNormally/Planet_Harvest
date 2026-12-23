"""g11 Kugeltank (Building_BallTank): spherical water store on a 4 x 4 m grid cell, new design on the building kit.

Unity space, metres, +z = operating side. Footprint, plinth, height limit (5.2 m), anchors (Port_In, Port_Out, Bedienpult), level
marks and the parts PumpRig.cs moves (Fuellstand, Schwimmer, Zeiger0, Ventilrad0) are the contract; the shapes are new.

CONCEPT
  Silhouette   a steel ball held at its equator by four pipe columns, cut flat in front like a diving bell: a bolted porthole of
               1.8 m opens the view into the hollow ball, where the water body rises and falls. A stair winds round the back
               half and hugs the ball up to a round deck with the inlet tower. Under the ball: drain, outlet pump, valve.
  Water way    beams -> four nozzles in the inlet dish -> tower -> ball; drain -> flow eye -> outlet pump -> riser -> gate
               valve -> outlet flap (Port_Out). A segmented bypass with orange couplings joins tower and outlet.
  Materials    light worn steel for the ball, graphite for columns, frame and stair, orange for couplings, rails, wheels and
               covers, cyan for water, lamps and instruments.

  Animations and what drives them
    PumpRig    fill: Fuellstand (water body, scaled from its foot), Schwimmer (float carriage, 2.6 m); effort and speed:
               Zeiger0, Ventilrad0 (bypass valve)
    power      Ruehrwerk (stirrer in the ball and its coupling), Ruehrluefter, Schirm
    working    Laufrad and Pumpenluefter (outlet pump), Durchfluss0, Druckzeiger0/1, Auslassklappe, Einlasskragen0..3,
               Auslassrad (outlet valve), Entlueftung (relief hood breathes), Rundumleuchte0/1
    fill       Fuellzeiger (large dial)            door   Leitertor (gate of the stair), Mannlochrad (manhole at the back)
    swing      Antenne (level radio)
"""
import math

from mathutils import Matrix, Vector

import g09_bauteile as T
import g_hilfe_pumpe as H
from g09_bauteile import GAP, SINK, G, K, Pen, X, Y, Z, beam, joint, pipe, shell, sleeve, solid, strut

NAME = "Building_BallTank"
DESCRIPTION = ("Kugeltank 4 x 4 m: Stahlkugel auf vier Rohrsaeulen mit grossem verschraubtem Bullauge, dahinter Wasserkoerper und "
               "Ruehrwerk; Wendeltreppe an der Kugel, rundes Deck mit Einlassschale und vier Duesen, Peilsaeule mit Schwimmer, "
               "Anzeigetafel, Pult, Auslasspumpe, Schieber und Auslassklappe.")
SIZE = 5.2
FOOTPRINT = (4.0, 4.0)
HEIGHT = 5.2
LEVELS = 2
PARTS = ("Fuellstand", "Schwimmer", "Zeiger0", "Ventilrad0")
ANCHORS = ("Port_In",)
RIG = {"float": 2.6}
AO_REACH = 0.34
BUDGET = (67000, 23450, 5360)

BASE = 0.24
CX, CY, CZ = 0.0, 2.75, -0.12               # centre of the ball
R, RI = 1.42, 1.38                          # outer and inner radius
CUT = 0.95                                  # distance of the porthole plane from the centre
WIN = 0.90                                  # clear radius of the porthole
WATER = (0.82, 0.90, -0.05, 0.60)           # half width, half height, back and front (z from the centre) of the water body
DECK, DECK_R = 4.22, 0.95                   # floor and radius of the deck
STIR = -0.58                                # stirrer axis (z from the centre)
COL, COL_R, COLS = 1.445, 0.06, (34, 146, 225, 315)     # columns: distance from the axis, radius, angles
STAIR0, STEPS, WIDTH = 170.0, 19, 0.34      # first step (degrees, 0 = +x, 90 = +z), number, width
GAUGE = (-1.66, 1.15, 0.98)                 # float column x, z and lowest float position
BOARD = (-1.54, -0.54, 1.00, 1.98, 1.56)    # gauge board x0, x1, y0, y1, z of its face
PUMP = (1.0, 0.72)                          # x, y of the outlet pump axis (along z)
OUT = (1.40, 1.1, 0.95)                     # corner of the outlet line

CLEAR = (
    ("place in front of the console", (-0.45, 0.3, 1.93), (0.45, 2.0, 2.2), ()),
    ("place in front of the gauge board", (-1.85, 0.3, 1.9), (-0.85, 2.0, 2.2), ()),
)
UNCOVERED_OK = ()

VIEWS = (
    ("vorne", (5.2, 4.2, 8.6), (0.0, 2.45, 0.0), 40, (0.6, 0, 2.5, 190)),
    ("vorne_links", (-6.0, 3.6, 7.6), (0.0, 2.45, 0.0), 40, None),
    ("hinten", (-5.6, 4.6, -7.8), (0.0, 2.45, 0.0), 40, (-2.3, 0, -2.2, 30)),
    ("rechts", (9.4, 3.4, -0.8), (0.0, 2.45, 0.0), 40, (2.4, 0, -1.2, 90)),
    ("oben", (3.4, 9.6, 4.6), (0.0, 2.6, 0.0), 40, None),
    ("nah_fenster", (0.9, 3.0, 4.4), (0.0, 2.6, 0.5), 48, None),
    ("nah_pumpe", (3.4, 1.7, 2.9), (1.0, 0.95, 0.2), 46, None),
    ("nah_tafel", (-1.7, 2.0, 4.0), (-1.0, 1.7, 1.3), 46, None),
    ("nah_deck", (2.4, 6.2, 2.6), (0.0, 4.5, -0.2), 44, None),
)
WORK_VIEWS = (
    ("vorne", (5.2, 4.2, 8.6), (0.0, 2.45, 0.0), 40, None),
    ("nah_fenster", (0.9, 3.0, 4.4), (0.0, 2.6, 0.5), 48, None),
    ("vorne_links", (-6.0, 3.6, 7.6), (0.0, 2.45, 0.0), 40, None),
)
WORK = {"power": 1, "working": 1, "swing": 0.7, "fill": 0.55, "door": 1}
WORK_SECONDS = 0.6

def _preview(r):
    H.rig_pose(r, RIG, fill=0.55, effort=0.6, speed=0.5)
    T.pose_rig(r, slides={"Schwimmer": (0, RIG["float"] * 0.55, 0)})


H.register(NAME, RIG, pose=_preview)


def _fill(f):
    def pose(r):
        r.signals({"power": 1, "working": 1, "fill": f}, 0.3 + f)
        T.pose_rig(r, {"Zeiger0": (Z, 120 - 240 * f)}, {"Schwimmer": (0, RIG["float"] * f, 0)}, {"Fuellstand": max(0.02, f)})
    return T.named(f"Fuellung {f:.0%}", pose)


AUDIT_MOVES = (
    ("Fuellstand", "stretch", Y, 0.02, 1.0), ("Schwimmer", "slide", Y, 0.0, 2.6), ("Zeiger0", "turn", Z, -124, 124), ("Ventilrad0", "turn", Z, 0, 300),
)
AUDIT_GROUPS = (
    {"name": "Fuellen", "poses": tuple(_fill(f) for f in (0.0, 0.3, 0.6, 1.0))},
    {"name": "Betrieb", "poses": (dict(signals=WORK, seconds=0.35), dict(signals=dict(WORK, swing=-1, fill=1), seconds=1.1))},
)
AUDIT_ALLOW = ()


# ------------------------------------------------------------------ geometry of the ball
def at(rad, deg):
    return T.polar((CX, CZ), rad, deg)


def reach(y, rad=R):
    """Distance of the surface of the ball from its upright axis at height y."""
    return math.sqrt(max(0.0, rad * rad - (y - CY) ** 2))


def on_ball(azimuth, elevation, rad=R):
    a, e = math.radians(azimuth), math.radians(elevation)
    return Vector((CX + rad * math.cos(e) * math.cos(a), CY + rad * math.sin(e), CZ + rad * math.cos(e) * math.sin(a)))


def band(pen, points, side, width, proud, deep, color, lv=1):
    """Strap on the ball along `points` (on its surface); side(i) = direction across the strap."""
    c = Vector((CX, CY, CZ))
    rings = []
    for i, p in enumerate(points):
        n, s = (p - c).normalized(), side(i).normalized() * width / 2
        rings.append([tuple(p + n * h + s * e) for h, e in ((-deep, -1), (proud, -1), (proud, 1), (-deep, 1))])
    pen.put(K.geo_loft(rings), pen.m, color, lv=lv)


def plinth(r, b):
    pen, plan = Pen(b), H.plan_pen(b)
    h = 1.95
    plan.plate(G.cut_rect(-h, h, -h, h, 0.28), 0.0, 0.19, "graphite", 0.0, lv=2)
    plan.plate(G.cut_rect(-h + 0.05, h - 0.05, -h + 0.05, h - 0.05, 0.27), 0.16, BASE, "deck", 0.0, lv=2)
    T.stripes(T.wall(b, (0, 0, h), Z), (-1.6, 1.6), (0.04, 0.15), 0.0, 13, lv=1)
    for s in (-1, 1):
        T.stripes(T.wall(b, (s * h, 0, 0), (s, 0, 0)), (-1.5, 1.5), (0.04, 0.15), 0.0, 12, lv=0)
    for x0, x1, z0, z1 in ((-0.46, 0.46, 1.74, 1.86), (-1.45, -0.56, 1.66, 1.86), (0.56, 1.36, 1.35, 1.86), (-0.55, 0.42, 0.35, 1.2)):
        pen.box(((x0 + x1) / 2, BASE - 0.004, (z0 + z1) / 2), (x1 - x0, 0.024, z1 - z0), "floor_dark", bevel=0.004, lv=0)
    pen.box((-0.25, BASE, -0.12), (0.52, 0.02, 0.24), "graphite_dark", bevel=0, lv=0)              # drain grate below the ball
    for k in range(7):
        pen.box((-0.46 + k * 0.07, BASE + 0.006, -0.12), (0.028, 0.024, 0.2), "iron", bevel=0, lv=0)


# ------------------------------------------------------------------ ball, porthole, water, stirrer
def ball(r, b):
    pen = Pen(b)
    c = (CX, CY, CZ)
    step, inner = ((7.5, 13), (13, 22), (22, 44))[r.lod]
    top, low = math.degrees(math.asin(CUT / R)), math.degrees(math.asin(CUT / RI))

    def arc(rad, end, st):
        n = max(3, round((end + 90) / st))
        return [(rad * math.cos(math.radians(-90 + (end + 90) * k / n)) if k else 0.0, rad * math.sin(math.radians(-90 + (end + 90) * k / n))) for k in range(n + 1)]
    shell(pen, c, Z, arc(R, top, step) + list(reversed(arc(RI, low, inner))), "hull", 48, lv=2)
    # dark lining of the hollow: a second, thinner skin 8 mm inside the steel
    rl = RI - 0.008
    end = math.degrees(math.asin((CUT - 0.10) / rl))
    outer = [(q, z) for q, z in arc(rl, end, inner)]
    shell(pen, c, Z, outer + [(q * 0.988, z * 0.988) for q, z in reversed(outer)], "water_dark", 48, lv=1)
    # porthole: heavy frame with bolts, orange lip, light ring
    shell(pen, c, Z, [(WIN + 0.02, CUT - 0.06), (1.13, CUT - 0.06), (1.13, CUT + 0.05), (1.10, CUT + 0.08), (WIN + 0.02, CUT + 0.08)], "graphite", 48, lv=2)
    shell(pen, c, Z, [(WIN, CUT - 0.045), (WIN + 0.055, CUT - 0.045), (WIN + 0.055, CUT + 0.095), (WIN + 0.035, CUT + 0.11), (WIN, CUT + 0.11)], "safety", 48, lv=2)
    shell(pen, c, Z, [(0.975, CUT + 0.07), (0.995, CUT + 0.07), (0.995, CUT + 0.09), (0.975, CUT + 0.09)], "glow_cyan", 48, lv=0)
    pen.screws((CX, CY, CZ + CUT + 0.08), Z, 1.045, 28, 0.018)
    for x in (-0.31, 0.31):                                  # guard bars, the right one carries the fill scale
        v = math.sqrt(0.95 ** 2 - x * x)
        pen.tube((x, CY - v, CZ + CUT + 0.03), (x, CY + v, CZ + CUT + 0.03), 0.022, "graphite", 8, chamfer=0, lv=1)
    pen.tube((-0.95, CY, CZ + CUT + 0.03), (0.95, CY, CZ + CUT + 0.03), 0.015, "graphite", 8, chamfer=0, lv=1)
    for k in range(9):
        y = CY - 0.72 + k * 0.18
        if k != 4:
            pen.box((0.31 + (0.05 if k % 2 else 0.065), y, CZ + CUT + 0.03), (0.09 if k % 2 else 0.12, 0.014, 0.012), "hazard" if k in (0, 8) else "white", bevel=0, lv=0)
    # tray that carries the water body
    w, h, z0, z1 = WATER
    pen.box((CX, CY - h - 0.03, CZ + 0.29), (1.50, 0.048, 0.60), "graphite", bevel=0, lv=1)
    for x in (-0.3, 0.3):
        pen.box((x, CY - 1.1395, CZ + 0.22), (0.06, 0.419, 0.10), "graphite", bevel=0, lv=1)
    water = Pen(r.part("Fuellstand", pivot=(CX, CY - h, CZ), parent=b))
    cut = 0.10
    H.plan_pen(water.p).plate([(CX - w, CZ + z0), (CX + w, CZ + z0), (CX + w, CZ + z1 - cut), (CX + w - cut, CZ + z1), (CX - w + cut, CZ + z1), (CX - w, CZ + z1 - cut)],
                              CY - h, CY + h * 0.955, "aqua", 0, lv=2)
    H.plan_pen(water.p).plate([(CX - w - 0.006, CZ + z0 - 0.006), (CX + w + 0.006, CZ + z0 - 0.006), (CX + w + 0.006, CZ + z1 - cut), (CX + w - cut, CZ + z1 + 0.006),
                               (CX - w + cut, CZ + z1 + 0.006), (CX - w - 0.006, CZ + z1 - cut)], CY + h * 0.95, CY + h, "glow_water", 0, lv=2)
    # straps: equator (round the back, from frame to frame) and four meridians, 8 mm lower
    eq = [on_ball(145 + 250 * k / 28, 0) for k in range(29)]
    for a0, a1 in ((140.5, 259.6), (280.4, 399.5)):          # it stops in the neck of the manhole
        band(pen, [on_ball(a0 + (a1 - a0) * k / 14, 0) for k in range(15)], lambda i: Vector(Y), 0.085, 0.022, 0.012, "safety", lv=1)
    for k in range(1, 28, 2):
        if abs(145 + 250 * k / 28 - 270) > 14:
            n = (eq[k] - Vector(c)).normalized()
            pen.screw(tuple(eq[k] + n * 0.021), tuple(n), 0.014)
    for el in (-33, 33):                                     # weld beads
        a0 = 146
        band(pen, [on_ball(a0 + (540 - 2 * a0) * k / 50, el) for k in range(51)], lambda i: Vector(Y), 0.022, 0.008, 0.021, "hull_shade", lv=0)
    for az in (190, 247, 293, 350):
        pts = [on_ball(az, -62 + 118 * k / 12) for k in range(13)]
        a = math.radians(az)
        band(pen, pts, lambda i, a=a: Vector((-math.sin(a), 0, math.cos(a))), 0.055, 0.013, 0.028, "hull_dark", lv=1)
    # manhole at the back above the stair, locking wheel
    z = CZ - R
    solid(pen, (CX, CY, CZ - 1.387), (0, 0, -1), [(0.27, 0), (0.27, 0.058), (0.24, 0.068)], "graphite", 24, lv=1)
    solid(pen, (CX, CY, z - 0.03), (0, 0, -1), [(0.21, 0), (0.21, 0.022), (0.19, 0.028)], "hull_dark", 24, lv=1)
    pen.screws((CX, CY, z - 0.0345), (0, 0, -1), 0.226, 10, 0.010)
    solid(pen, (CX, CY, z - 0.05), (0, 0, -1), [(0.045, 0), (0.045, 0.022)], "iron", 12, lv=0)
    T.handwheel(r, "Mannlochrad", (CX, CY, z - 0.072 - GAP - 0.13 * 0.18), 0.13, b, axis=(0, 0, -1), color="safety",
                moving=("Turn", Z, 270, "door", "locking wheel of the manhole turns when somebody is close"))
    # company sign on both sides, square to the ball
    for a in (8, 172):
        o = on_ball(a, 18)
        w3 = (o - Vector(c)).normalized()
        u3 = Vector(Y).cross(w3).normalized()
        e = Pen(b, T.bone_frame(o, u3, w3.cross(u3), w3))
        solid(e, (0, 0, -0.030), Z, [(0.21, 0), (0.21, 0.050), (0.195, 0.056)], "graphite", 24, lv=1)
        drop = [(0.10 * math.sin(math.radians(q)), -0.035 - 0.10 * math.cos(math.radians(q))) for q in range(-110, 111, 20)] + [(0.0, 0.14)]
        e.plate(drop, 0.01, 0.036, "glow_water", 0, lv=1)
        e.screws((0, 0, 0.0245), Z, 0.178, 8, 0.009)
    # drain nozzle
    solid(pen, (CX, 0, CZ), Y, [(0.15, 1.10), (0.15, 1.19), (0.24, 1.33), (0.24, 1.358)], "graphite", 24, lv=2)


def frame(r, b):
    """Four columns at the equator, ties on the left and at the back."""
    pen = Pen(b)
    for a in COLS:
        x, z = at(COL, a)
        pen.tube((x, BASE - SINK * 1.4, z), (x, CY + 0.02, z), COL_R, "graphite", 14, chamfer=0, lv=2)
        solid(pen, (x, CY, z), Y, [(0.066, 0), (0.066, 0.03), (0.045, 0.075), (0.02, 0.088)], "safety", 12, lv=0)
        solid(pen, (x, BASE - SINK, z), Y, [(0.15, 0), (0.15, SINK + 0.03), (0.082, SINK + 0.03), (0.076, SINK + 0.12)], "graphite_dark", 12, lv=0)
        pen.screws((x, BASE + 0.03, z), Y, 0.118, 6, 0.014)
        gx, gz = at(COL - 0.045, a)
        pen.box((gx, CY - 0.455, gz), (0.09, 0.33, 0.032), "graphite", (0, -a, 0), 0, lv=1)
        for y in (0.98, 1.98):
            sleeve(pen, (x, y, z), Y, COL_R, 0.09, "safety", lv=0, proud=0.012)
    for i, j in ((1, 2), (2, 3)):
        (xa, za), (xb, zb) = at(COL, COLS[i]), at(COL, COLS[j])
        y0, y1 = 0.52, 1.86
        strut(pen, (xa, y0, za), (xb, y1, zb), 0.022, "graphite", lv=1)
        strut(pen, (xb, y0, zb), (xa, y1, za), 0.014, "graphite", lv=1)
        n = Vector((zb - za, 0, xa - xb)).normalized()
        solid(pen, tuple(Vector(((xa + xb) / 2, (y0 + y1) / 2, (za + zb) / 2)) - n * 0.03), tuple(n), [(0.075, 0), (0.075, 0.06)], "safety", 12, lv=1)


# ------------------------------------------------------------------ stair and deck
def steps():
    """(angle, inner radius, height) of every step; above the equator the stair follows the ball inwards."""
    out, deg = [], STAIR0
    rise = (DECK - BASE) / (STEPS + 1)
    for i in range(STEPS):
        y = BASE + rise * (i + 1)
        rad = 1.54 if y - CY < 0.3 else max(0.97, math.sqrt(1.57 ** 2 - (y - CY) ** 2))
        if out:
            dr = out[-1][1] - rad
            deg += math.degrees(math.sqrt(max(0.09 - dr * dr, 0.04)) / ((rad + out[-1][1]) / 2 + WIDTH / 2))
        out.append((deg, rad, y))
    return out


def rail(pen, line, posts, color="safety", height=0.9, knee=0.45, closed=False):
    """Hand rail over floor points without extra corner points; posts = indices of points that carry a post."""
    up = Vector((0, height, 0))
    P = [Vector(p) for p in line]
    L = [P[0] + (P[0] - P[1]).normalized() * 0.045] + P + [P[-1] + (P[-1] - P[-2]).normalized() * 0.045]
    pen.put(K.geo_sweep([tuple(p + up) for p in L], K.circle(0.023, (8, 6, 6)[pen.lod]), closed=closed), pen.m, color, lv=2)
    pen.put(K.geo_sweep([tuple(p + Vector((0, knee, 0))) for p in L], K.circle(0.012, 6), closed=closed), pen.m, "hull_dark", lv=0)
    for i in posts[::3] if pen.lod == 2 else posts:
        pen.tube(tuple(P[i] - Vector((0, 0.035, 0))), tuple(P[i] + up), 0.017, color, 8, chamfer=0, lv=2)


def stair(r, b):
    pen = Pen(b)
    S = steps()
    up = Vector((0, 1, 0))

    plan = H.plan_pen(b)
    line = [(S[0][0] - 9.0, S[0][1], BASE + 0.075)] + [(a, q, y - 0.035) for a, q, y in S] + [(S[-1][0] + 10.0, DECK_R - 0.03, DECK - 0.095)]

    def stringer(edge, thick):
        rings = []
        for a, q, y in line:
            c = math.radians(a)
            d = Vector((math.cos(c), 0, math.sin(c)))
            p = Vector((CX, y, CZ)) + d * (q + edge)
            rings.append([tuple(p + d * s * thick / 2 + up * e) for s, e in ((-1, -0.085), (1, -0.085), (1, 0.085), (-1, 0.085))])
        pen.put(K.geo_loft(rings), pen.m, "graphite", lv=2)
    stringer(0.0, 0.024)
    stringer(WIDTH, 0.024)
    for i, (a, q, y) in enumerate(S):
        # the ends of a step follow the middle line of both stringers, so that they stay inside the sheet on the bent part too
        (i0, i1, i2), (o0, o1, o2) = ([Vector((*at(k[1] + e, k[0]), 0)) for k in line[i:i + 3]] for e in (0.0, WIDTH))
        near, far = 0.42, 0.42
        ib, of = i1 + (i0 - i1) * near, o1 + (o2 - o1) * far
        ob, jf = o1 + (o0 - o1) * near, i1 + (i2 - i1) * far
        plan.plate([tuple(p)[:2] for p in (ib, i1, jf, of, o1, ob)], y - 0.028, y, "deck", 0, lv=1)
        m, run = (ib + ob) / 2 + ((jf + of) - (ib + ob)).normalized() * 0.012, ob - ib
        pen.box((m.x, y - 0.012, m.y), (run.length - 0.06, 0.041, 0.028), "hazard" if i in (0, STEPS - 1) else "iron", (0, -math.degrees(math.atan2(run.y, run.x)), 0), 0, lv=0)
        if i in (6, 9, 12, 15):                              # brackets to the ball
            ra = reach(y - 0.07) - 0.02
            (xa, za), (xb, zb) = at(ra, a), at(q + WIDTH - 0.01, a)
            beam(pen, (xa, y - 0.07, za), (xb, y - 0.07, zb), 0.05, 0.05, "graphite", lv=1)
            (xc, zc), low = at(reach(y - 0.40) - 0.02, a), y - 0.40
            (xb, zb) = at(q + WIDTH - 0.06, a)
            strut(pen, (xc, low, zc), (xb, y - 0.08, zb), 0.018, "graphite", lv=1)
        if i in (3,):                                        # stand below the lower flight
            for e in (0.0, WIDTH):
                x, z = at(q + e, a)
                pen.tube((x, BASE - SINK, z), (x, y - 0.05, z), 0.028, "graphite", 8, chamfer=0, lv=1)
                pen.box((x, BASE + 0.006, z), (0.12, 0.034, 0.12), "graphite_dark", (0, -a, 0), 0, lv=0)
    # landing between the last step and the deck
    a1, r1, y1 = S[-1]
    arc = [a1 + 7.5 + 4.5 * k for k in range(5)]
    H.plan_pen(b).plate([at(DECK_R - 0.06, a) for a in arc] + [at(r1 + WIDTH + 0.02, a) for a in reversed(arc)], DECK - 0.045, DECK - 0.006, "deck", 0, lv=2)
    # one hand rail: outer side of the stair, round the landing, round the deck back to the stair
    out = WIDTH
    path = [(at(q + out, a)[0], y, at(q + out, a)[1]) for a, q, y in S]
    rl = r1 + WIDTH - 0.01
    path += [(at(rl, a)[0], DECK, at(rl, a)[1]) for a in (arc[0] + 1, arc[2], arc[4] - 2)]
    n = 24
    a2, a3 = arc[4] + 2, S[-1][0] + 360 - 3
    first = len(path)
    path += [(at(DECK_R - 0.055, a)[0], DECK, at(DECK_R - 0.055, a)[1]) for a in [a2 + (a3 - a2) * k / n for k in range(n + 1)]]
    rail(pen, path, [0, 2, 4, 6, 8, 10, 12, 14, 16, 18, 20] + [first + k for k in range(1, n, 3)])
    # gate at the foot, hinged at the outer post
    a0, r0, _ = S[0]
    a0 -= 13.0
    hx, hz = at(r0 + WIDTH, a0)
    ix, iz = at(r0, a0)
    for x, z in ((hx, hz), (ix, iz)):
        pen.tube((x, BASE - SINK, z), (x, 1.22, z), 0.026, "graphite", 8, chamfer=0, lv=1)
        solid(pen, (x, BASE - 0.01, z), Y, [(0.055, 0), (0.055, 0.026), (0.034, 0.04)], "graphite_dark", 8, lv=0)
        solid(pen, (x, 1.21, z), Y, [(0.033, 0), (0.033, 0.03), (0.018, 0.045)], "safety", 8, lv=0)
    d = Vector((ix - hx, 0, iz - hz))
    ln, d = d.length, d.normalized()
    o = Vector((hx, 0, hz)) + d * 0.045
    gate = Pen(r.moving("Leitertor", (o.x, 0.75, o.z), b, "Turn", Y, -80, "door", "gate at the foot of the stair swings open when somebody is close"))
    strut(gate, o + up * 0.40, o + up * 1.14, 0.013, "safety", lv=1)
    e = o + d * (ln - 0.09)
    strut(gate, e + up * 0.46, e + up * 1.10, 0.013, "safety", lv=1)
    for y in (0.50, 1.06):
        strut(gate, o + up * y, e + up * y, 0.016, "safety", lv=1)
    m = (o + e) / 2 + up * 0.78
    gate.box(tuple(m), ((e - o).length - 0.01, 0.16, 0.012), "hazard", (0, -math.degrees(math.atan2(d.z, d.x)), 0), 0, lv=1)
    for y in (0.46, 1.10):                                   # hinge eyes on the post
        sleeve(pen, (hx, y, hz), Y, 0.026, 0.03, "iron", lv=0, proud=0.003)


def deck(r, b):
    pen = Pen(b)
    solid(pen, (CX, DECK - 0.05, CZ), Y, [(DECK_R, 0), (DECK_R, 0.05)], "deck", 28, lv=2)
    shell(pen, (CX, DECK - 0.07, CZ), Y, [(DECK_R - 0.03, 0), (DECK_R + 0.014, 0), (DECK_R + 0.014, 0.085), (DECK_R - 0.03, 0.085)], "graphite", 28, lv=1)
    for k in range(8):                                       # stands on the ball
        x, z = at(0.80, 22.5 + 45 * k)
        y = CY + math.sqrt(R * R - 0.64)
        pen.box((x, (y - 0.05 + DECK - 0.03) / 2, z), (0.10, DECK - 0.03 - y + 0.05, 0.05), "graphite", (0, -(22.5 + 45 * k), 0), 0, lv=1)
    for k in range(6):                                       # tread strips on the floor
        a = 25 + 60 * k
        x, z = at(0.68, a)
        pen.box((x, DECK, z), (0.30, 0.012, 0.05), "iron", (0, -a, 0), 0, lv=0)
    # inlet tower with the dish under the beams (Port_In)
    solid(pen, (CX, 0, CZ), Y, [(0.24, CY + 1.387), (0.24, DECK + 0.05), (0.14, DECK + 0.05), (0.125, DECK + 0.12), (0.125, 4.76), (0.42, 4.90), (0.47, 4.93), (0.47, 5.01), (0.43, 5.01),
                                (0.12, 4.86)], "graphite", 28, lv=2)
    pen.screws((CX, DECK + 0.05, CZ), Y, 0.195, 8, 0.013)
    for y in (4.55, 4.69):
        sleeve(pen, (CX, y, CZ), Y, 0.125, 0.05, "safety", lv=1)
    shell(pen, (CX, 4.985, CZ), Y, [(0.438, 0), (0.462, 0), (0.462, 0.037), (0.438, 0.037)], "glow_cyan", 28, lv=1)
    shell(pen, (CX, 4.94, CZ), Y, [(0.45, 0), (0.482, 0), (0.482, 0.04), (0.45, 0.04)], "safety", 28, lv=1)
    solid(pen, (CX, 4.84, CZ), Y, [(0.095, 0), (0.095, 0.035), (0.05, 0.06)], "glow_water", 16, lv=1)
    r.anchor("Port_In", (0.0, 5.39, -0.12), b)
    for i in range(4):
        x, z = at(0.31, 45 + 90 * i)
        solid(pen, (x, 4.87, z), Y, [(0.085, 0), (0.085, 0.165), (0.058, 0.165), (0.058, 0.27), (0.044, 0.27), (0.034, 0.17)], "hull_dark", 14, lv=1)
        solid(pen, (x, 5.03, z), Y, [(0.031, 0), (0.031, 0.045)], "glow_water", 10, lv=0)
        c = Pen(r.moving(f"Einlasskragen{i}", (x, 5.07, z), b, "Spin", Y, 160 if i % 2 == 0 else -160, "working", "collar of an inlet nozzle turns while water comes in"))
        shell(c, (x, 5.045, z), Y, [(0.068, 0), (0.095, 0), (0.095, 0.05), (0.068, 0.05)], "safety", 14, lv=1)
        for k in range(3):
            dx, dz = T.polar((0, 0), 0.097, 120 * k)
            c.box((x + dx, 5.07, z + dz), (0.03, 0.034, 0.03), "graphite", (0, -120 * k, 0), 0, lv=0)
    # stirrer drive: lantern with the open coupling, motor, fan; shaft and paddles hang in the ball
    sx, sz = CX, CZ + STIR
    solid(pen, (sx, DECK - SINK * 0.8, sz), Y, [(0.12, 0), (0.12, SINK + 0.03), (0.05, SINK + 0.03), (0.05, SINK + 0.05)], "graphite", 16, lv=1)
    for k in range(3):
        x, z = T.polar((sx, sz), 0.10, 30 + 120 * k)
        strut(pen, (x, DECK, z), (x, 4.53, z), 0.013, "iron", lv=1)
    solid(pen, (sx, 4.51, sz), Y, [(0.12, 0), (0.12, 0.03), (0.105, 0.04), (0.105, 0.25), (0.085, 0.27)], "hull_dark", 16, lv=1)
    for k in range(10):
        x, z = T.polar((sx, sz), 0.107, 36 * k)
        pen.box((x, 4.65, z), (0.02, 0.17, 0.012), "graphite", (0, -36 * k, 0), 0, lv=0)
    stir = Pen(r.moving("Ruehrwerk", (sx, 4.40, sz), b, "Spin", Y, 45, "power", "stirrer in the ball and its coupling on the deck turn slowly while the tank has power"))
    solid(stir, (sx, DECK + 0.075, sz), Y, [(0.03, 0), (0.03, 0.05), (0.065, 0.05), (0.065, 0.085), (0.03, 0.09), (0.03, 0.11), (0.065, 0.115), (0.065, 0.15), (0.03, 0.15), (0.03, 0.20)],
          "safety", 12, lv=1)
    paddles = Pen(r.moving("Ruehrblaetter", (sx, CY, sz), b, "Spin", Y, 45, "power", "stirrer blades in the ball turn with the coupling on the deck"))
    paddles.tube((sx, CY - 0.62, sz), (sx, CY + 1.10, sz), 0.024, "chrome", 8, chamfer=0, lv=1)
    solid(pen, (sx, CY + 1.12, sz), Y, [(0.05, 0), (0.07, 0.03), (0.07, 0.20)], "graphite", 12, lv=1)
    for y, turn in ((CY - 0.45, 0), (CY + 0.12, 60), (CY + 0.66, 0)):
        solid(paddles, (sx, y - 0.035, sz), Y, [(0.045, 0), (0.045, 0.07)], "safety", 10, lv=1)
        for k in range(3):
            f = paddles.sub(Matrix.Translation((sx, y, sz)) @ Matrix.Rotation(math.radians(turn + 120 * k), 4, 'Y'))
            f.box((0.17, 0, 0), (0.28, 0.13, 0.014), "safety", (38, 0, 0), 0, lv=1)
    fan = Pen(r.moving("Ruehrluefter", (sx, 4.80, sz), b, "Spin", Y, -540, "power", "cooling fan on the stirrer motor"))
    solid(fan, (sx, 4.79, sz), Y, [(0.028, 0), (0.028, 0.045), (0.015, 0.055)], "safety", 10, lv=1)
    for k in range(5):
        f = fan.sub(Matrix.Translation((sx, 4.812, sz)) @ Matrix.Rotation(math.radians(72 * k), 4, 'Y'))
        f.box((0.055, 0, 0), (0.07, 0.008, 0.045), "hull_shade", (26, 0, 0), 0, lv=0)
    shell(pen, (sx, 4.76, sz), Y, [(0.098, 0), (0.114, 0), (0.114, 0.095), (0.098, 0.095)], "graphite", 16, lv=1)
    # relief hood, level radio, beacons
    vx, vz = at(0.64, 142)
    solid(pen, (vx, DECK - SINK, vz), Y, [(0.10, 0), (0.10, SINK + 0.02), (0.07, SINK + 0.02), (0.07, SINK + 0.22), (0.082, SINK + 0.22), (0.082, SINK + 0.25)], "graphite", 14, lv=1)
    hood = Pen(r.moving("Entlueftung", (vx, DECK + 0.29, vz), b, "Slide", Y, 0.05, "working", "relief hood lifts and lets air out while the water level changes"))
    shell(hood, (vx, DECK + 0.20, vz), Y, [(0.098, 0), (0.115, 0), (0.115, 0.07), (0.05, 0.13), (0.0, 0.135), (0.0, 0.115), (0.045, 0.11), (0.098, 0.062)], "safety", 14, lv=1)
    ax, az = at(0.66, 232)
    solid(pen, (ax, DECK - SINK, az), Y, [(0.06, 0), (0.06, SINK + 0.025), (0.024, SINK + 0.03), (0.024, SINK + 0.42), (0.036, SINK + 0.42), (0.036, SINK + 0.44)], "graphite", 10, lv=1)
    y = DECK + 0.446
    ant = Pen(r.moving("Antenne", (ax, y, az), b, "Turn", Y, 80, "swing", "level radio on the deck looks around"))
    solid(ant, (ax, y, az), Y, [(0.034, 0), (0.034, 0.05)], "safety", 10, lv=1)
    ant.box((ax, y + 0.11, az - 0.02), (0.03, 0.14, 0.05), "graphite", bevel=0, lv=1)
    solid(ant, (ax, y + 0.15, az - 0.035), (0, 0, -1), [(0.03, 0), (0.09, 0.02), (0.115, 0.045), (0.105, 0.045), (0.06, 0.024), (0.02, 0.02)], "hull", 16, lv=1)
    ant.tube((ax, y + 0.15, az - 0.05), (ax, y + 0.15, az - 0.105), 0.007, "chrome", 6, chamfer=0, lv=0)
    for i, a in enumerate((58, 122)):
        x, z = at(DECK_R + 0.085, a)
        pen.box((at(DECK_R + 0.04, a)[0], DECK - 0.028, at(DECK_R + 0.04, a)[1]), (0.30, 0.032, 0.22), "graphite", (0, -a, 0), 0, lv=1)
        T.beacon(r, b, f"Rundumleuchte{i}", (x, DECK + 0.055, z), R=0.05, h=0.14,
                 moving=("Spin", Y, 220 if i == 0 else -220, "working", "beacon at the edge of the deck turns while water moves"))


# ------------------------------------------------------------------ outlet pump, riser, valve, outlet, bypass
def waterworks(r, b):
    pen = Pen(b)
    px, py = PUMP
    ox, oy, oz = OUT
    pipe(pen, [(CX, 1.14, CZ), (CX, 0.60, CZ), (px - 0.2, 0.60, CZ)], 0.085, "aqua", 0.16)
    joint(pen, (CX, 1.08, CZ), Y, 0.085)
    for x in (0.22, 0.60):
        joint(pen, (x, 0.60, CZ), X, 0.085)
    T.flow_eye(r, "Durchfluss0", b, (0.41, 0.60, CZ), Z, 0.115, 0.13, 320, "flow eye in the drain: the paddle wheel turns with the water")
    T.support(pen, (0.41, BASE, CZ), (0.41, 0.60, CZ), X, 0.085)
    # pump casing: open ring with the impeller behind a guard, motor behind it
    pen.box((px, BASE + 0.045, CZ - 0.27), (0.56, 0.13, 1.02), "graphite", bevel=0.012, lv=2)
    pen.box((px, BASE + 0.112, CZ - 0.27), (0.50, 0.012, 0.96), "graphite_dark", bevel=0, lv=0)
    c = (px, py, CZ)
    shell(pen, c, Z, [(0.17, -0.12), (0.25, -0.13), (0.31, -0.08), (0.31, 0.05), (0.25, 0.10), (0.17, 0.10)], "aqua", 24, lv=2)
    solid(pen, (px, py, CZ - 0.10), Z, [(0.20, 0), (0.20, 0.03)], "graphite_dark", 20, lv=2)
    shell(pen, (px, py, CZ + 0.09), Z, [(0.158, 0), (0.215, 0), (0.215, 0.03), (0.158, 0.03)], "safety", 20, lv=1)
    pen.screws((px, py, CZ + 0.12), Z, 0.188, 8, 0.010)
    for q, rad in ((30, 0.008), (120, 0.0105)):
        (xa, ya), (xb, yb) = T.polar((px, py), 0.18, q), T.polar((px, py), 0.18, q + 180)
        strut(pen, (xa, ya, CZ + 0.105), (xb, yb, CZ + 0.105), rad, "iron", lv=0)
    for s in (-1, 1):
        beam(pen, (px + s * 0.17, BASE + 0.09, CZ), (px + s * 0.20, py - 0.12, CZ), 0.07, 0.10, "graphite", lv=1)
    wheel = Pen(r.moving("Laufrad", (px, py, CZ + 0.02), b, "Spin", Z, -600, "working", "impeller of the outlet pump behind its guard"))
    solid(wheel, (px, py, CZ - 0.055), Z, [(0.05, 0), (0.05, 0.10), (0.02, 0.14)], "safety", 14, lv=1)
    for k in range(7):
        f = wheel.sub(Matrix.Translation((px, py, CZ - 0.005)) @ Matrix.Rotation(math.radians(360 * k / 7), 4, 'Z'))
        f.box((0.093, 0, 0), (0.10, 0.012, 0.075), "hull", (0, 0, 24), 0, lv=1)
    mz = CZ - 0.12
    solid(pen, (px, py, mz + 0.035), (0, 0, -1), [(0.15, 0), (0.15, 0.115), (0.19, 0.125), (0.19, 0.505), (0.17, 0.525)], "hull_dark", 24, lv=2)
    for k in range(16):
        a = 360 * k / 16 + 11.25
        if 60 < a < 120:
            continue
        x, y = T.polar((px, py), 0.195, a)
        pen.box((x, y, mz - 0.29), (0.035, 0.013, 0.34), "graphite", (0, 0, a), 0, lv=0)
    pen.box((px, py + 0.20, mz - 0.28), (0.17, 0.09, 0.20), "safety", bevel=0.01, lv=1)
    pen.hose([(px - 0.07, py + 0.20, mz - 0.28), (px - 0.24, py + 0.20, mz - 0.28), (px - 0.28, 0.30, mz - 0.30), (px - 0.28, BASE - 0.01, mz - 0.30)], 0.018, "hose", 0.10, 6, lv=0)
    for z in (mz - 0.17, mz - 0.42):
        pen.box((px, (BASE + 0.10 + py - 0.15) / 2, z), (0.28, py - 0.15 - BASE - 0.10, 0.07), "graphite", bevel=0, lv=1)
    fz = mz - 0.48
    shell(pen, (px, py, fz), (0, 0, -1), [(0.162, 0), (0.205, 0), (0.205, 0.15), (0.185, 0.17), (0.162, 0.17)], "graphite", 24, lv=1)
    fan = Pen(r.moving("Pumpenluefter", (px, py, fz - 0.075), b, "Spin", Z, 720, "working", "cooling fan on the pump motor"))
    solid(fan, (px, py, fz - 0.03), (0, 0, -1), [(0.04, 0), (0.04, 0.07), (0.02, 0.085)], "safety", 12, lv=1)
    for k in range(6):
        f = fan.sub(Matrix.Translation((px, py, fz - 0.07)) @ Matrix.Rotation(math.radians(60 * k), 4, 'Z'))
        f.box((0.09, 0, 0), (0.11, 0.06, 0.008), "hull_shade", (28, 0, 0), 0, lv=0)
    for k in range(2):
        T.torus(pen, (px, py, fz - 0.15), Z, 0.06 + 0.055 * k, 0.005, "iron", 18, 4, lv=0)
        (xa, ya), (xb, yb) = T.polar((px, py), 0.175, 45 + 90 * k), T.polar((px, py), 0.175, 225 + 90 * k)
        strut(pen, (xa, ya, fz - 0.15), (xb, yb, fz - 0.15), (0.0075, 0.010)[k], "iron", lv=0)
    # riser and line to the outlet, bypass from the deck in segments with couplings
    pipe(pen, [(px + 0.18, py + 0.02, CZ), (px + 0.18, oy, CZ), (ox, oy, CZ + 0.34), (ox, oy, oz), (1.875, oy, oz)], 0.08, "aqua", 0.09)
    joint(pen, (px + 0.18, py + 0.20, CZ), Y, 0.08)
    solid(pen, (ox, oy - 0.12, oz), Y, [(0.10, 0), (0.13, 0.03), (0.13, 0.21), (0.10, 0.24)], "hull_dark", 14, lv=1)
    dy = DECK + 0.17
    pipe(pen, [(ox, oy + 0.05, oz), (ox, dy, oz), (CX + 0.05, dy, CZ + 0.043)], 0.06, "hull_shade", 0.2)
    for y in (1.50, 2.62, 3.22, 3.82):
        solid(pen, (ox, y - 0.055, oz), Y, [(0.078, 0), (0.088, 0.012), (0.088, 0.098), (0.078, 0.11)], "safety", 14, lv=1)
        shell(pen, (ox, y - 0.01, oz), Y, [(0.08, 0), (0.094, 0), (0.094, 0.02), (0.08, 0.02)], "graphite", 14, lv=0)
    d = Vector((CX - ox, 0, CZ - oz)).normalized()
    joint(pen, tuple(Vector((ox, dy, oz)) + d * 0.62), tuple(d), 0.06)
    a = math.degrees(math.atan2(oz - CZ, ox - CX))           # clamps to the ball and to the column
    for y, (x, z) in ((3.22, at(reach(3.22) - 0.02, a)), (1.50, at(COL, COLS[0]))):
        beam(pen, (x, y, z), (ox, y, oz), 0.04, 0.05, "graphite", lv=1)
    T.gate_valve(r, b, "Auslassrad", (ox, oy, 0.54), Z, 0.08, 0.14, axis=Y, stem=0.05, color="safety",
                 moving=("Turn", Y, 300, "working", "outlet valve opens while water moves"))
    T.gate_valve(r, b, "Ventilrad0", (ox, 2.06, oz), Y, 0.06, 0.14, axis=Z, stem=0.05, color="red")
    T.support(pen, (1.62, BASE, oz), (1.62, oy, oz), X, 0.08)
    solid(pen, (1.80, oy, oz), X, [(0.10, 0), (0.125, 0.02), (0.125, 0.08), (0.105, 0.10)], "graphite", 16, lv=1)
    shell(pen, (1.80, oy, oz), X, [(0.07, 0.07), (0.11, 0.07), (0.11, 0.115), (0.07, 0.115)], "glow_water", 16, lv=0)
    hx = 1.94
    pen.box((1.862, oy + 0.14, oz), (0.04, 0.07, 0.05), "graphite", bevel=0, lv=0)
    pen.box((hx - 0.062, oy + 0.155, oz), (0.03, 0.045, 0.135), "graphite", bevel=0, lv=0)
    for s in (-1, 1):
        pen.box((hx - 0.03, oy + 0.155, oz + s * 0.064), (0.09, 0.035, 0.012), "graphite", bevel=0, lv=0)
    flap = Pen(r.moving("Auslassklappe", (hx, oy + 0.155, oz), b, "Turn", Z, 70, "working", "outlet flap swings up while water flows out"))
    flap.tube((hx, oy + 0.155, oz - 0.05), (hx, oy + 0.155, oz + 0.05), 0.012, "chrome", 6, chamfer=0, lv=0)
    solid(flap, (hx - 0.008, oy, oz), X, [(0.125, 0), (0.125, 0.014), (0.08, 0.014), (0.072, 0.024)], "safety", 16, lv=1)
    flap.box((hx + 0.003, oy + 0.108, oz), (0.012, 0.104, 0.05), "graphite", bevel=0, lv=0)
    r.anchor("Port_Out", (2.3, 1.1, 0.95), b)


def underside(r, b):
    """Filter pair on the drain line and the switch cabinet at the back, below the ball."""
    pen = Pen(b)
    fx = -0.62
    pen.box((fx, BASE + 0.03, CZ), (0.40, 0.10, 0.86), "graphite", bevel=0.012, lv=1)
    pipe(pen, [(CX - 0.02, 0.60, CZ), (fx, 0.60, CZ)], 0.06, "aqua", lv=1)
    joint(pen, (-0.20, 0.60, CZ), X, 0.06)
    for s in (-1, 1):
        z = CZ + s * 0.23
        solid(pen, (fx, BASE + 0.06, z), Y, [(0.10, 0), (0.15, 0.03), (0.15, 0.56), (0.12, 0.60)], "hull_shade", 20, lv=1)
        for y in (0.42, 0.72):
            sleeve(pen, (fx, y, z), Y, 0.15, 0.03, "graphite", lv=0)
        solid(pen, (fx, 0.86, z), Y, [(0.165, 0), (0.165, 0.04), (0.10, 0.075), (0.10, 0.10)], "safety", 20, lv=1)
        pen.screws((fx, 0.96, z), Y, 0.07, 5, 0.010)
        pen.box((fx + 0.15, 0.55, z), (0.02, 0.14, 0.09), "graphite", bevel=0, lv=0)
        pen.box((fx + 0.16, 0.55, z), (0.012, 0.10, 0.05), "glow_cyan" if s > 0 else "glow_water", bevel=0, lv=0)
        pen.box((fx, 0.60, CZ + s * 0.055), (0.12, 0.12, 0.09), "graphite", bevel=0, lv=1)
    x0, x1, zb, zf, top = -0.36, 0.24, -1.02, -0.72, 1.16
    pen.box(((x0 + x1) / 2, (BASE - SINK + top) / 2, (zb + zf) / 2), (x1 - x0, top - BASE + SINK, zf - zb), "hull_dark", bevel=0.012, lv=1)
    pen.box(((x0 + x1) / 2, top + 0.012, (zb + zf) / 2), (x1 - x0 + 0.05, 0.045, zf - zb + 0.05), "graphite", bevel=0.008, lv=1)
    for zz, n in ((zb, (0, 0, -1)), (zf, Z)):
        f = T.wall(b, ((x0 + x1) / 2, 0, zz), n)
        T.flap_frame(f, (-0.24, 0.24), (0.52, 1.06), 0.0, "hull_shade")
        T.grille(f, (-0.22, 0.22), (0.29, 0.45), 0.0, 3, depth=0.03)
        f.span((-0.10, 0.02), (0.88, 0.96), (0.0, 0.026), "screen", 0, lv=0)
        f.span((0.05, 0.08), (0.90, 0.94), (0.0, 0.026), "glow_cyan", 0, lv=0)
    for k in range(3):                                       # cables to the pump
        pen.hose([(x1 - 0.03, 0.42 + k * 0.07, -0.86 + k * 0.03), (0.44 + k * 0.04, 0.42 + k * 0.07, -0.86 + k * 0.03), (0.44 + k * 0.04, BASE - 0.01, -0.86 + k * 0.03)], 0.012, "hose", 0.08, 6, lv=0)


# ------------------------------------------------------------------ float column, gauge board, console, lamp
def gauges(r, b):
    pen = Pen(b)
    gx, gz, y0 = GAUGE
    travel = RIG["float"]
    # ---- float column: channel with two guide rods, scale and lamps; the carriage rides between the rods (PumpRig: Schwimmer)
    solid(pen, (gx, BASE - SINK, gz - 0.02), Y, [(0.19, 0), (0.19, SINK + 0.03), (0.13, SINK + 0.05)], "graphite", 12, lv=1)
    pen.box((gx, (BASE + y0 + travel + 0.16) / 2, gz - 0.06), (0.17, y0 + travel + 0.16 - BASE, 0.07), "graphite", bevel=0.012, lv=2)
    pen.box((gx, y0 + travel / 2, gz - 0.026), (0.13, travel + 0.10, 0.012), "dial", bevel=0, lv=1)
    for s in (-1, 1):
        pen.box((gx + s * 0.095, (BASE + 0.4 + y0 + travel + 0.13) / 2, gz - 0.045), (0.028, y0 + travel + 0.13 - BASE - 0.4, 0.09), "safety" if s < 0 else "hull_dark", bevel=0, lv=1)
        strut(pen, (gx + s * 0.05, y0 - 0.10, gz + 0.035), (gx + s * 0.05, y0 + travel + 0.10, gz + 0.035), 0.008, "chrome", lv=1)
    for y in (y0 - 0.10, y0 + travel + 0.10):
        pen.box((gx, y, gz + 0.005), (0.20, 0.045, 0.10), "graphite", bevel=0, lv=1)
    for k in range(21):
        big = k % 5 == 0
        pen.box((gx + (0.02 if big else 0.035), y0 + travel * k / 20, gz - 0.018), (0.075 if big else 0.045, 0.010, 0.010), "dial_red" if k in (0, 20) else "graphite_dark", bevel=0, lv=0)
    for k in range(6):                                       # level lamps on the edge
        solid(pen, (gx + 0.095, y0 + travel * k / 5, gz - 0.01), Z, [(0.011, 0), (0.011, 0.018), (0.006, 0.024)], "glow_amber" if k in (0, 5) else "glow_cyan", 10, lv=0)
    q = Pen(r.part("Schwimmer", pivot=(gx, y0, gz + 0.035), parent=b))
    for s in (-1, 1):
        shell(q, (gx + s * 0.05, y0 - 0.04, gz + 0.035), Y, [(0.0125, 0), (0.024, 0), (0.024, 0.08), (0.0125, 0.08)], "graphite", 10, lv=1)
    q.box((gx, y0, gz + 0.035), (0.058, 0.07, 0.03), "safety", bevel=0, lv=1)
    q.box((gx, y0, gz + 0.068), (0.165, 0.10, 0.02), "safety", bevel=0.005, lv=2)
    q.box((gx, y0, gz + 0.079), (0.13, 0.02, 0.012), "glow_water", bevel=0, lv=1)
    for y, a in ((2.50, 166), (3.30, 142.6)):                 # standpipes into the ball, the lower one passes the column
        x, z = at(reach(y) - 0.02, a)
        e = Vector((gx, y, gz - 0.06))
        d = (Vector((x, y, z)) - e).normalized()
        pen.tube(tuple(e), (x, y, z), 0.035, "aqua", 10, chamfer=0, lv=1)
        joint(pen, tuple(e + d * 0.20), tuple(d), 0.035, lv=0)
        solid(pen, tuple(Vector((x, y, z)) - d * 0.10), tuple(d), [(0.062, 0), (0.062, 0.09)], "graphite", 12, lv=0)
    # ---- gauge board on two posts
    x0, x1, v0, v1, zf = BOARD
    xm = (x0 + x1) / 2
    for x in (x0 + 0.14, x1 - 0.14):
        pen.box((x, (BASE - SINK + v1 - 0.1) / 2, zf - 0.09), (0.07, v1 - 0.1 - BASE + SINK, 0.06), "graphite", bevel=0, lv=2)
        pen.box((x, BASE + 0.006, zf - 0.09), (0.17, 0.034, 0.16), "graphite_dark", bevel=0, lv=0)
        strut(pen, (x, BASE + 0.01, zf - 0.40), (x, 1.2, zf - 0.09), 0.016, "graphite", lv=0)
    H.front_pen(b).plate(G.cut_rect(x0, x1, v0, v1, 0.08), zf - 0.07, zf, "hull_dark", 0.008, lv=2)
    H.front_pen(b).plate(G.cut_rect(x0 + 0.04, x1 - 0.04, v0 + 0.04, v1 - 0.04, 0.06), zf - 0.01, zf + 0.008, "graphite", 0, lv=1)
    pen.box((xm, v1 + 0.021, zf + 0.02), (x1 - x0 - 0.02, 0.05, 0.20), "safety", (12, 0, 0), 0.008, lv=1)
    pen.box((xm, v1 - 0.009, zf + 0.045), (x1 - x0 - 0.3, 0.025, 0.035), "glow_warm", (12, 0, 0), 0, lv=0)
    big = (x0 + 0.33, 1.675, zf + 0.055)
    T.dial(pen, big, 0.205, rim="safety")
    T.needle(r, "Fuellzeiger", big, 0.205, b, rest=210, moving=("Turn", Z, -240, "fill", "large dial on the board shows how full the tank is"))
    for i, (name, y, amount) in enumerate((("Zeiger0", 1.80, 0), ("Druckzeiger0", 1.50, -150), ("Druckzeiger1", 1.20, -160))):
        c = (x1 - 0.21, y, zf + 0.055)
        T.dial(pen, c, 0.108)
        if amount:
            T.needle(r, name, c, 0.108, b, rest=210, moving=("Turn", Z, amount, "working", ("", "pressure at the outlet pump rises while water moves",
                                                                                           "pressure at the inlet rises while water moves")[i]))
        else:
            T.needle(r, name, c, 0.108, b)
        pen.box((x1 - 0.375, y, zf + 0.012), (0.035, 0.12, 0.016), ("glow_cyan", "glow_water", "glow_amber")[i], bevel=0, lv=0)
    T.level_marks(r, b, (x0 + 0.21, 1.21, zf + 0.055), LEVELS, 0.25)
    # ---- console before the porthole
    T.console(r, b, (0.0, 1.05, 1.72), BASE, width=0.80, lever=False)
    # ---- status lamp on its mast
    lx, lz = 1.70, 1.60
    solid(pen, (lx, BASE - SINK, lz), Y, [(0.12, 0), (0.12, SINK + 0.03), (0.06, SINK + 0.08)], "graphite", 12, lv=1)
    pen.tube((lx, BASE, lz), (lx, 2.72, lz), 0.04, "hull_dark", 10, chamfer=0, lv=2)
    for y in (0.9, 1.9):
        sleeve(pen, (lx, y, lz), Y, 0.04, 0.07, "safety", lv=0)
    T.status_lamp(r, b, (lx, 2.92, lz))


def colliders(r):
    r.collider("Sockel", (0, 0.12, 0), (3.9, 0.24, 3.9))
    r.collider("Kugel", (CX, CY, CZ), (R * 1.75, R * 1.9, R * 1.75))
    r.collider("Beine", (CX, 1.0, CZ), (2.3, 1.5, 2.3))
    r.collider("Pult", (0.0, 0.95, 1.55), (0.9, 1.45, 0.55))
    r.collider("Tafel", (-1.04, 1.12, 1.50), (1.08, 1.76, 0.35))
    r.collider("Pumpe", (1.05, 0.75, -0.3), (0.7, 1.0, 1.4))
    r.collider("Auslass", (1.55, 1.1, 0.72), (0.86, 1.8, 1.1))
    r.collider("Schiene", (GAUGE[0], 1.12, GAUGE[1]), (0.4, 1.76, 0.36))
    r.collider("Leiter", (-1.62, 1.12, -0.45), (0.66, 1.76, 2.0))
    r.collider("Treppe", (-0.75, 1.12, -1.60), (2.3, 1.76, 0.80))
    r.collider("Lampe", (1.70, 1.4, 1.60), (0.26, 2.4, 0.26))


def build(r):
    b = r.part("Rumpf")
    plinth(r, b)
    ball(r, b)
    frame(r, b)
    stair(r, b)
    deck(r, b)
    waterworks(r, b)
    underside(r, b)
    gauges(r, b)
    colliders(r)
