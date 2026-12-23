"""g14 / g15 · what the drone sender and the drone receiver share: plinth, four columns with device heads, the round landing pad
with its hook well, docking arms, loading arm, warning light, radar, windsock, dish, service wall with fans and ladder, desk,
fill column and dials. The two buildings differ in everything below the pad: g14_drohnensender, g15_drohnenempfaenger.

Names, pivots and ranges of the parts LogisticsRig moves (RIG, CODED) are a contract with the game.
"""
import math

from mathutils import Matrix, Vector

import g05_formen as F
import g_hilfe_logistik as L
from g05_formen import Form, X, Y, Z, at, bone_frame, cut_rect, moving, plan, polar, radial, wall
from g_hilfe_logistik import coded

RIG = {"gate": 0.0, "clamp": 55.0, "arm": 28.0, "flap": 0.0}
CODED = ("Landeklammer0", "Landeklammer1", "Landeklammer2", "Landeklammer3", "Ladearm", "Warnleuchte", "Fuellstand", "Zeiger0")
FL, PAD = 0.24, 3.50           # plinth top and landing pad
PAD_LOW, PAD_R = 3.27, 2.46
WELL_R, WELL_LOW = 0.48, 2.93  # hook well in the middle of the pad
COL = 2.2                      # columns: |x| = |z|
HEAD_TOP = 3.60
CLAMP_R, CLAMP_Y = 1.9, 3.54
ARM_PIVOT = (2.2, 3.85, 2.2)
ARM_AXIS = tuple(Vector((-1, 0, 1)).normalized())
ARM_ELEV, ARM_LEN = 16.0, 1.08
LEVELS_AT = (-0.4, 2.2, 2.47)
SIGN = ((-1.90, -0.80), (1.62, 2.92))      # arrow board over the desk: x, y


class Style:
    def __init__(self, main, dark, light, glow, up):
        self.main, self.dark, self.light, self.glow, self.up = main, dark, light, glow, up


SEND = Style("safety", "safety_dark", "send_light", "glow_cyan", True)
RECEIVE = Style("receive", "receive_dark", "receive_light", "glow_green", False)

CLAMPS = CODED[:4]
CLEAR = (
    # TowDrone (2.279 x 1.606 x 2.079 m, radius 1.43, soles 1.2 m below its centre at radius 0.97 .. 1.11) + 10 % at any yaw:
    # feet and hook below, ducts (radius 1.57) from 1.0 m over the pad
    ("hook in the well", (-0.2, 3.13, -0.2), (0.2, 3.6, 0.2), ()),
    ("feet of the docked drone", (-1.16, PAD + 0.035, -1.16), (1.16, 4.5, 1.16), CLAMPS),
    ("body of the docked drone, x band", (-1.57, 4.35, -1.2), (1.57, 5.8, 1.2), ()),
    ("body of the docked drone, z band", (-1.2, 4.35, -1.57), (1.2, 5.8, 1.57), ()),
    ("player at the desk", (-1.65, 0.02, 2.98), (-0.75, 1.9, 3.88), ()),
)
UNCOVERED_OK = ("Hologramm",)
VIEWS = (
    ("vorne", (-7.0, 5.0, 9.4), (0.0, 2.0, 0.3), 36, (0.5, 0, 3.7, 200)),
    ("hinten", (7.8, 5.4, -8.8), (0.0, 2.0, -0.2), 36, (-3.4, 0, -3.0, 30)),
    ("oben", (-3.4, 12.5, 6.0), (0.0, 2.4, 0.0), 38, None),
    ("seite", (-10.2, 2.6, 0.6), (0.0, 2.1, 0.0), 34, (-3.6, 0, 1.7, 100)),
    ("pult", (0.4, 2.3, 6.6), (-0.1, 1.7, 2.0), 46, (-1.2, 0, 3.7, 180)),
)
WORK_VIEWS = (
    ("vorne", (-6.2, 6.4, 8.6), (0.0, 2.4, 0.3), 37, (0.5, 0, 3.7, 200)),
    ("feld", (-3.6, 6.0, 3.6), (0.2, 3.4, -0.1), 46, None),
)
WORK = {"power": 1, "working": 1, "swing": 0.7, "docked": 1, "fill": 0.6, "turn": 0.35, "always": 1}
WORK_SECONDS = 0.9

AUDIT_MOVES = tuple((f"Landeklammer{i}", "turn", a, 0, RIG["clamp"]) for i, a in enumerate(((1, 0, 0), (0, 0, -1), (-1, 0, 0), (0, 0, 1)))) + (
    ("Ladearm", "turn", ARM_AXIS, 0, RIG["arm"]), ("Warnleuchte", "spin", (0, 1, 0), 0, 360), ("Fuellstand", "stretch", (0, 1, 0), 0.02, 1.0),
    ("Zeiger0", "turn", (0, 0, 1), -120, 120))


def station_poses():
    return tuple({"name": f"docked {d}, swing {s}", "signals": {"power": 1, "working": d, "docked": d, "swing": s, "turn": t, "fill": f, "always": 1}, "seconds": 0.3 + f}
                 for d, s, t, f in ((0.25, -1, -1, 0.1), (0.5, -0.5, -0.5, 0.3), (0.75, 0.5, 0.25, 0.7), (1, 1, 0.6, 1.0), (1, -1, 1, 0.02), (1, 0, 0, 0.5)))


AUDIT_GROUPS = ({"name": "station at work", "poses": station_poses()},)


def install_pose(r):
    """b.signals(...) also shows what LogisticsRig moves: "docked" and "fill" next to the signals of the motion table."""
    plain = type(r).signals

    def signals(values, seconds=1.0):
        if not values or "docked" not in values:
            for p in r.parts:
                p.obj.scale = (1, 1, 1)
            return plain(r, values, seconds)
        dock, fill = values["docked"], values.get("fill", 1)
        turns = {"Ladearm": (ARM_AXIS, RIG["arm"] * dock), "Warnleuchte": (Y, 220 * seconds), "Zeiger0": (Z, 120 - 240 * fill)}
        for i in range(4):
            turns[f"Landeklammer{i}"] = (L.hinge(r, f"Landeklammer{i}"), RIG["clamp"] * dock)
        if any(p.name == "Trommel" for p in r.parts):
            turns["Trommel"] = (Y, 140 * seconds)
        L.coded_pose(r, turns, {}, {"Fuellstand": max(0.02, fill)}, values, seconds)
    r.signals = signals


# ------------------------------------------------------------------ foot and columns
def plinth(r, b, s):
    q = plan(b.p)
    q.plate(F.square(2.95, 0.12), -0.012, 0.14, "graphite", 0.025, lv=2)
    q.plate(F.square(2.89, 0.09), 0.10, FL, "steel_dark", 0.018, lv=2)
    for a in range(4):
        g = q.sub(Matrix.Rotation(math.pi / 2 * a, 4, 'Z'))
        for k in (-1, 1):
            g.span((2.52, 2.785), sorted((k * 0.72, k * 1.80)), (FL - 0.01, FL + 0.006), "graphite")
        for v in (-2.3, -1.5, -0.7, 0.7, 1.5, 2.3):
            g.screw((2.89, v, 0.185), X, 0.018)
    f = wall(b.p, "front", 0)
    f.stripes((0.30, 1.86), (0.155, 0.215), (2.87, 2.898), 9)
    F.bollard(b, -2.7, FL, 2.7, s.glow)


def columns(r, b, s):
    """Four box columns with recessed faces; every column ends in a head that carries one device beside the pad."""
    for sx in (-1, 1):
        for sz in (-1, 1):
            g = plan(b.p).sub(Matrix.Translation((sx * COL, sz * COL, 0)))
            c, i = 0.17, 0.045
            poly = [(-c, -c), (-0.07, -c), (-0.07, -c + i), (0.07, -c + i), (0.07, -c), (c, -c), (c, -0.07), (c - i, -0.07), (c - i, 0.07), (c, 0.07), (c, c), (0.07, c),
                    (0.07, c - i), (-0.07, c - i), (-0.07, c), (-c, c), (-c, 0.07), (-c + i, 0.07), (-c + i, -0.07), (-c, -0.07)]
            g.plate(poly if r.lod == 0 else F.square(c, 0), FL - 0.02, 3.22, "graphite", lv=2)
            g.plate(F.square(0.25, 0.06), FL - 0.011, 0.42, "graphite_dark", 0.015, lv=1)
            g.plate(F.square(0.205, 0.04), 0.40, 0.52, s.main, lv=2 if s.up else 1)
            g.plate(F.square(0.205, 0.04), 2.86, 2.98, s.main, lv=0)
            for u in (-0.215, 0.215):
                for v in (-0.12, 0.12):
                    g.screw((u, v, 0.42), Z, 0.013)
            # bracket and head
            g.plate(F.square(0.33, 0.12), 3.06, 3.26, "graphite_dark", 0.02, lv=1)
            g.plate(F.square(0.47, 0.17), 3.20, HEAD_TOP - (0.03 if r.lod == 0 else 0), "steel_dark", 0.02, lv=2)
            g.plate(F.square(0.44, 0.16), HEAD_TOP - 0.06, HEAD_TOP, "graphite", lv=0)
            g.plate(F.square(0.49, 0.175), 3.34, 3.41, s.main, lv=1)
            for d in ((sx, 0), (0, sz)):
                n = Vector((d[0], 0, d[1]))
                q = b.sub(bone_frame((sx * COL, 0, sz * COL), Vector(Y).cross(n), Y, n))
                q.box((0, 1.80, 0.13 if r.lod == 0 else 0.172), (0.035, 1.5, 0.02), s.glow, lv=2)
                q.glow((-0.12, 0.12), (3.455, 3.49), (0.46, 0.485), s.glow)
                for v in (0.70, 2.68):
                    q.box((0, v, 0.135), (0.10, 0.12, 0.05), "steel_dark")


# ------------------------------------------------------------------ pad
def pad(r, b, s):
    q = plan(b.p)
    q.ring((0, 0, 0), Z, WELL_R, PAD_R, PAD_LOW if r.lod < 2 else 3.124, PAD, "steel_dark", 48, 0.0, lv=2)
    q.ring((0, 0, 0), Z, PAD_R - 0.10, PAD_R + 0.045, PAD_LOW + 0.05, PAD - 0.045, s.main, 48, lv=2)
    q.screws((0, 0, PAD), Z, 2.36, 24, 0.016, phase=math.radians(7.5))
    # girders under the pad: two crossing pairs and the ring beam at the columns
    for a in range(4):
        g = b.sub(Matrix.Rotation(math.pi / 2 * a, 4, 'Y'))
        g.girder((-2.13, 3.17, 2.2), (2.13, 3.17, 2.2), Y, 0.20, 0.13, "graphite", lv=1)
        g.girder((0.62, 3.19, 0.62), (2.05, 3.19, 2.05), Y, 0.18, 0.11, "graphite", lv=0)
    # hook well
    b.lathe((0, 0, 0), Y, [(WELL_R + 0.03, PAD_LOW + 0.05), (WELL_R + 0.03, WELL_LOW - 0.03), (0, WELL_LOW - 0.03)], "graphite_dark", 28, lv=1)
    b.lathe((0, 0, 0), Y, [(0, WELL_LOW), (WELL_R - 0.012, WELL_LOW), (WELL_R - 0.012, PAD_LOW + 0.045), (WELL_R + 0.02, PAD_LOW + 0.045)], "graphite", 28, lv=1)
    b.ring((0, 0, 0), Y, WELL_R - 0.018, WELL_R + 0.07, PAD - 0.05, PAD + 0.014, s.main, 32, 0.006, lv=2)
    b.lathe((0, WELL_LOW - 0.01, 0), Y, [(0.11, 0), (0.11, 0.03), (0.07, 0.05), (0, 0.05)], s.glow, 14, lv=1)
    for k in range(3):
        a = math.radians(30 + 120 * k)
        m = radial(b.p, (math.cos(a), 0, math.sin(a)))
        m.span((WELL_R - 0.04, WELL_R - 0.002), (3.02, 3.38), (-0.025, 0.025), s.glow, lv=0)
    # pad marks: foot ring, direction arrows, rim lights
    q.ring((0, 0, 0), Z, 0.90, 1.17, PAD - 0.008, PAD + 0.005, "graphite", 40, lv=1)
    q.ring((0, 0, 0), Z, 1.205, 1.25, PAD - 0.008, PAD + 0.006, "hull", 40, lv=1)
    for k in range(8):
        g = q.sub(Matrix.Rotation(math.radians(22.5 + 45 * k), 4, 'Z'))
        # chevrons point outwards at the sender (goods leave) and inwards at the receiver (goods arrive)
        t = 1 if s.up else -1
        for u in (1.42, 1.62):
            g.plate([(u + t * x, v) for x, v in ((-0.07, -0.13), (0.0, -0.13), (0.09, 0), (0.0, 0.13), (-0.07, 0.13), (0.02, 0))], PAD - 0.008, PAD + 0.005, s.main if u < 1.5 else "hull", lv=1 if u < 1.5 else 0)
    for k in range(4):
        for e in (-1, 1):
            q.sub(Matrix.Rotation(math.radians(90 * k + e * 17), 4, 'Z')).arc(2.24, 2.29, -9, 9, PAD - 0.008, PAD + 0.008, s.glow, 6, lv=1)
    # seams of the deck plates
    for k in range(8):
        g = q.sub(Matrix.Rotation(math.radians(45 * k), 4, 'Z'))
        g.span((1.28, 1.56) if k % 2 == 0 else (1.28, 1.70), (-0.008, 0.008), (PAD - 0.008, PAD + 0.003), "graphite_dark")


def pad_lights(r, b, s):
    p = moving(r, "Landelichtring", (0, 3.508, 0), b.p, "Spin", Y, 45, "always", "ring of light round the hook well turns: this pad is in service")
    f = Form(p)
    f.ring((0, 0, 0), Y, 0.60, 0.80, PAD + 0.009, PAD + 0.024, "graphite", 36, lv=1)
    for k in range(6):
        f.sub(PLAN_M).sub(Matrix.Rotation(math.radians(60 * k), 4, 'Z')).arc(0.655, 0.745, -17, 17, PAD + 0.018, PAD + 0.030, s.glow if k % 2 == 0 else "hull", 8.5, lv=1)
    p = moving(r, "Hubstrahllinse", (0, WELL_LOW + 0.09, 0), b.p, "Spin", Y, 60 if s.up else -60, "working", "lift beam lens in the hook well turns while goods move")
    f = Form(p)
    y = WELL_LOW + 0.055
    f.ring((0, 0, 0), Y, 0.33, 0.43, y, y + 0.045, "steel", 28, 0.0, lv=1)
    f.ring((0, 0, 0), Y, 0.36, 0.395, y + 0.02, y + 0.055, s.glow, 28)
    f.ring((0, 0, 0), Y, 0.135, 0.175, y, y + 0.04, "steel", 16)
    for k in range(3):
        a = math.radians(120 * k)
        f.beam((0.16 * math.cos(a), y + 0.02, 0.16 * math.sin(a)), (0.35 * math.cos(a), y + 0.02, 0.35 * math.sin(a)), 0.05, 0.026, s.main, Y)
    for i in range(4):
        x, _, z = polar(2.13, 24 + 90 * i)
        b.ring((x, PAD, z), Y, 0.058, 0.095, -0.02, 0.022, "graphite", 14, lv=0)
        p = moving(r, f"Landelicht{i}", (x, 3.506, z), b.p, "Slide", Y, 0.12, "power", "landing light rises from its collar when the station gets power")
        g = at(p, (x, 0, z))
        g.tube((0, 3.345, 0), (0, 3.485, 0), 0.036, "chrome", 10)
        g.lathe((0, 0, 0), Y, [(0, 3.47), (0.048, 3.47), (0.048, 3.505), (0.03, 3.522), (0, 3.522)], s.glow, 12, lv=1)


PLAN_M = F.PLAN


def docking_arm(r, b, s, i):
    """Landeklammer{i}: lies flat over the pad, rises 55 degrees and holds the drone with a short beam."""
    d = (Vector((0, 0, 1)), Vector((1, 0, 0)), Vector((0, 0, -1)), Vector((-1, 0, 0)))[i]
    pivot = tuple(d * CLAMP_R + Vector((0, CLAMP_Y, 0)))
    m = bone_frame(pivot, -d, Y, (-d).cross(Vector(Y)))                  # u towards the drone, v up
    g = Form(b.p, m)
    g.span((-0.17, 0.13), (-0.055, -0.026), (-0.17, 0.17), "graphite", lv=1)
    for e in (-1, 1):
        g.plate([(-0.12, -0.04), (0.08, -0.04), (0.045, 0.045), (-0.045, 0.045)], *sorted((e * 0.105, e * 0.14)), s.dark, lv=1)
        g.tube((0, 0, e * 0.135), (0, 0, e * 0.158), 0.026, "chrome", 8)
        g.screw((-0.145, -0.026, e * 0.14), Y, 0.012)
    # ram housing behind the hinge
    g.span((-0.33, -0.15), (-0.05, 0.05), (-0.07, 0.07), "steel_dark", lv=1)
    g.box((-0.24, 0.052, 0), (0.10, 0.012, 0.08), "hazard")
    p = coded(r, f"Landeklammer{i}", pivot, b.p)
    f = Form(p, m)
    f.tube((0, 0, -0.095), (0, 0, 0.095), 0.0165, "steel", 10, lv=0)
    for e in (-1, 1):
        f.plate([(-0.018, -0.012), (0.08, -0.012), (0.40, 0.0), (0.40, 0.052), (0.08, 0.062), (0, 0.02), (-0.018, 0.012)], *sorted((e * 0.05, e * 0.085)), s.main, lv=1)
    f.span((0.10, 0.40), (0.008, 0.040), (-0.055, 0.055), "graphite", lv=1)
    f.span((0.15, 0.34), (0.036, 0.050), (-0.022, 0.022), s.glow, lv=0)
    f.span((0.385, 0.55), (-0.010, 0.075), (-0.095, 0.095), "graphite", lv=1)
    f.lathe((0.53, 0.033, 0), X, [(0, 0), (0.036, 0), (0.05, 0.07), (0.042, 0.07), (0.03, 0.035), (0, 0.035)], "steel", 12, lv=0)
    f.lathe((0.53, 0.033, 0), X, [(0, 0.03), (0.024, 0.03), (0.018, 0.055), (0, 0.06)], s.glow, 10)
    for e in (-1, 1):
        f.span((0.52, 0.60), (-0.004, 0.062), sorted((e * 0.066, e * 0.088)), "rubber")


# ------------------------------------------------------------------ devices on the heads
def loading_arm(r, b, s):
    """Ladearm: beam projector (sender) or suction hood (receiver) that lowers over the rim of the pad while a drone is docked."""
    x, y, z = ARM_PIVOT
    g = at(b.p, (x, 0, z))
    g.drum((0, HEAD_TOP, 0), Y, [(0.27, 0), (0.27, 0.04), (0.21, 0.065), (0, 0.065)], "graphite", 20, lv=1)
    g.screws((0, HEAD_TOP + 0.04, 0), Y, 0.24, 8, 0.013)
    d = radial(b.p, (-1, 0, -1)).shift(-math.hypot(x, z), 0, 0)            # u towards the pad, origin on the column axis
    for e in (-1, 1):
        d.plate([(-0.14, HEAD_TOP - 0.015), (0.12, HEAD_TOP - 0.015), (0.055, y + 0.05), (-0.055, y + 0.05)], *sorted((e * 0.105, e * 0.145)), s.main, lv=2)
        d.tube((0, y, e * 0.14), (0, y, e * 0.17), 0.04, "chrome", 10)
    p = coded(r, "Ladearm", ARM_PIVOT, b.p)
    a = math.radians(ARM_ELEV)
    u = Vector((-math.cos(a) / math.sqrt(2), math.sin(a), -math.cos(a) / math.sqrt(2)))
    side = Vector((-1, 0, -1)).normalized().cross(Vector(Y))
    f = Form(p, bone_frame(ARM_PIVOT, u, side.cross(u), side))
    f.tube((0, 0, -0.095), (0, 0, 0.095), 0.065, "graphite", 14, lv=1)
    n = ARM_LEN
    f.plate([(-0.03, -0.036), (0.10, -0.055), (n - 0.36, -0.035), (n - 0.36, 0.035), (0.10, 0.07), (-0.03, 0.036)], -0.06, 0.06, s.main, 0.0, lv=2)
    f.plate([(0.14, -0.025), (n - 0.46, -0.012), (n - 0.46, 0.014), (0.14, 0.035)], -0.067, 0.067, "graphite", lv=0)
    f.span((n - 0.40, n - 0.22), (-0.055, 0.055), (-0.075, 0.075), "graphite", lv=1)
    if s.up:
        # beam projector: three fins round a lens
        f.lathe((n - 0.24, 0, 0), X, [(0, 0), (0.055, 0), (0.055, 0.06), (0.088, 0.17), (0.088, 0.21), (0.075, 0.21), (0.05, 0.13), (0, 0.13)], "steel", 18, lv=1)
        f.lathe((n - 0.24, 0, 0), X, [(0, 0.12), (0.046, 0.12), (0.036, 0.165), (0, 0.18)], s.glow, 14, lv=1)
        f.ring((n - 0.24, 0, 0), X, 0.06, 0.098, 0.165, 0.195, s.main, 18)
    else:
        # suction hood
        f.lathe((n - 0.24, 0, 0), X, [(0, 0), (0.07, 0), (0.07, 0.05), (0.10, 0.20), (0.10, 0.24), (0.088, 0.24), (0.058, 0.07), (0, 0.07)], "steel_dark", 18, lv=1)
        f.ring((n - 0.24, 0, 0), X, 0.094, 0.112, 0.205, 0.228, s.main, 18, lv=1)
        f.lathe((n - 0.24, 0, 0), X, [(0, 0.06), (0.04, 0.06), (0.03, 0.09), (0, 0.10)], s.glow, 12)
    # counterweight and supply hose
    f.span((-0.27, -0.04), (-0.035, 0.035), (-0.045, 0.045), "graphite", lv=1)
    f.span((-0.34, -0.17), (-0.065, 0.065), (-0.085, 0.085), "steel_dark", 0.0, lv=1)
    f.line([(0.02, 0.055, 0.03), (0.14, 0.115, 0.03), (0.40, 0.085, 0.03), (n - 0.44, 0.07, 0.03), (n - 0.32, 0.045, 0.03)], 0.016, "hose", 0.08)
    f.box((0.40, 0.066, 0.03), (0.035, 0.06, 0.055), "graphite")


def devices(r, b, s):
    # warning light on its post: turns fast while a drone is near or docked
    x = -COL
    b.drum((x, HEAD_TOP, x), Y, [(0.18, 0), (0.18, 0.035), (0.148, 0.06), (0.148, 0.22), (0, 0.22)], "graphite", 16, lv=2)
    b.ring((x, HEAD_TOP + 0.09, x), Y, 0.138, 0.16, 0, 0.06, "hazard", 16)
    F.beacon(r, b.p, (x, HEAD_TOP + 0.22, x), "Warnleuchte")
    b.drum((x, HEAD_TOP, COL), Y, [(0.18, 0), (0.18, 0.03), (0.13, 0.05), (0.13, 0.20), (0, 0.20)], "steel_dark", 16, lv=1)
    F.radar(r, b.p, (x, HEAD_TOP + 0.20, COL), 50, "power", 0.31)
    F.windsock(r, b.p, (COL, HEAD_TOP, -COL), 0.60)
    b.drum((-1.1, PAD, -1.85), Y, [(0.17, 0), (0.17, 0.018), (0, 0.018)], "steel_dark", 16)
    F.dish(r, b.p, (-1.1, PAD + 0.018, -1.85), 0.17)
    # rails between the heads (the ladder side stays open)
    for a, c in (((-0.62, PAD, -2.32), (0.98, PAD, -2.32)), ((-2.32, PAD, -0.98), (-2.32, PAD, 0.98)), ((-0.98, PAD, 2.32), (0.98, PAD, 2.32))):
        F.railing(b, (a, c), 0.42, post=0.5)


# ------------------------------------------------------------------ service wall on the right
def service_wall(r, b, s):
    f = wall(b.p, "right", 0)
    f.sheet((-2.10, 2.10), (FL - 0.02, 3.12), (2.16, 2.26), [], "steel_dark", lv=2)
    f.span((-2.04, 2.04), (FL - 0.015, 0.66), (2.24, 2.36), "graphite", 0.015, lv=1)
    for k, c in enumerate((-1.4, 1.4)):
        f.pierced(cut_rect(c - 0.60, c + 0.60, 0.74, 2.42, 0.14), 0.445, 2.24, 2.44, "steel", 28, (c, 1.70), 0.012, lv=2)
        F.fan(r, b.p, f"Luefter{k}", (2.54, 1.70, -c), X, 0.40, (360, 420)[k], "power", "wall fan of the station", s.main)
        for u in (c - 0.50, c + 0.50):
            for v in (0.84, 2.32):
                f.screw((u, v, 2.44), Z, 0.018)
        f.armour((c - 0.60, c + 0.60), (2.48, 2.96), (2.24, 2.31), "steel_dark", 0.05, bolts=False)
        f.vent((c - 0.42, c + 0.42), (2.56, 2.88), (2.29, 2.34), 4)
        f.span((c - 0.40, c + 0.40), (0.86, 0.94), (2.42, 2.452), s.main, lv=0)
    f.span((-0.40, 0.40), (0.70, 3.04), (2.24, 2.32), "graphite", lv=1)
    F.ladder(f, (0, FL - 0.02, 2.60), 3.72, 0.40, 0.29, 0.24, 0.0)
    for v in (0.75, 1.55, 2.35, 3.0):
        for e in (-1, 1):
            f.beam((e * 0.20, v, 2.30), (e * 0.20, v, 2.606), 0.052, 0.034, "graphite")
    for u in (-0.62, 0.62):
        f.line([(u, 0.60, 2.345), (u, 0.76, 2.40), (u, 1.6, 2.40), (u, 2.90, 2.40), (u, 3.06, 2.24)], 0.024, "hose" if u < 0 else s.main, 0.06)


# ------------------------------------------------------------------ front instruments
def fill_column(r, b, s):
    """Fuellstand: column of light behind three bars, scaled from its foot (LogisticsRig: 0.02 .. 1)."""
    x, z = -2.15, 2.70
    g = at(b.p, (x, 0, z))
    g.drum((0, FL, 0), Y, [(0.15, 0), (0.15, 0.05), (0.12, 0.08), (0.12, 0.125), (0, 0.125)], "graphite", 16, lv=1)
    g.lathe((0, 0, 0), Y, [(0, 1.815), (0.12, 1.815), (0.12, 1.86), (0.09, 1.90), (0, 1.90)], "graphite", 16, lv=1)
    g.ring((0, 0, 0), Y, 0.112, 0.132, 1.825, 1.85, s.main, 16)
    g.span((-0.085, 0.085), (FL + 0.02, 1.86), (-0.15, -0.095), "graphite_dark", lv=1)
    for a in (35, 145):
        c, e = math.cos(math.radians(a)) * 0.105, math.sin(math.radians(a)) * 0.105
        g.tube((c, 0.34, e), (c, 1.84, e), 0.010, "chrome", 6)
    for k in range(7):
        g.box((0.10, 0.46 + 0.21 * k, -0.085), (0.05 if k % 3 else 0.075, 0.016, 0.03), "hull")
    p = coded(r, "Fuellstand", (x, 0.38, z), b.p)
    at(p, (x, 0, z)).lathe((0, 0, 0), Y, [(0, 0.38), (0.078, 0.38), (0.078, 1.80), (0, 1.80)], s.glow, 14, lv=2)


def instruments(r, b, s):
    f = at(b.p, (2.30, 0, 0))
    f.span((-0.13, 0.13), (FL - 0.02, 0.80), (2.63, 2.73), "graphite", lv=2)
    f.plate(cut_rect(-0.25, 0.25, 0.74, 1.76, 0.07), 2.62, 2.765, "steel_dark", 0.012, lv=2)
    f.plate([(-0.27, 1.70), (0.27, 1.70), (0.27, 1.735), (0.20, 1.79), (-0.20, 1.79), (-0.27, 1.735)], 2.60, 2.845, s.main, lv=1)
    F.dial(r, b.p, "Zeiger0", (2.30, 1.45, 2.81), Z, 0.165, scale=s.glow)
    F.dial(r, b.p, "Messzeiger0", (2.30, 1.03, 2.81), Z, 0.12, "power", -150, "pressure of the lift beam builds up when the station gets power", s.glow)
    for k in range(4):
        f.box((-0.15 + 0.10 * k, 0.81, 2.768), (0.055, 0.035, 0.022), (s.glow, s.glow, "glow_amber", "graphite_dark")[k])
    f.line([(0.06, 0.78, 2.70), (0.20, 0.72, 2.70), (0.32, 0.50, 2.70), (0.40, 0.27, 2.72), (0.45, 0.27, 2.75)], 0.018, "hose", 0.08)
    # status lamp on its own post
    x, z = 2.75, 2.75
    F.foot(b, x, FL, z, 0.12)
    b.tube((x, FL - 0.02, z), (x, 1.82, z), 0.034, "graphite", 10, lv=2)
    b.ring((x, 1.52, z), Y, 0.028, 0.05, 0, 0.09, s.main, 10)
    F.status_lamp(r, b.p, (x, 2.0, z))


def sign(b, s, w):
    """Direction board: an arrow up out of the tray (sender) or down into the tray (receiver); w = its back."""
    (u0, u1), (v0, v1) = SIGN
    f = wall(b.p, "front", 0)
    f.plate(cut_rect(u0, u1, v0, v1, 0.16), w, w + 0.06, "graphite", 0.012, lv=2)
    f.plate(cut_rect(u0 + 0.05, u1 - 0.05, v0 + 0.05, v1 - 0.05, 0.14), w + 0.03, w + 0.075, s.main, lv=2)
    c = (u0 + u1) / 2
    lo = v0 + 0.36
    arrow = [(-0.10, 0), (0.10, 0), (0.10, 0.34), (0.27, 0.34), (0, 0.72), (-0.27, 0.34), (-0.10, 0.34)]
    if not s.up:
        arrow = [(u, 0.72 - v) for u, v in arrow]
    f.plate([(c + u, lo + v) for u, v in arrow], w + 0.06, w + 0.088, "hull", lv=2)
    tray = [(-0.36, 0.0), (0.36, 0.0), (0.36, 0.27), (0.27, 0.27), (0.27, 0.09), (-0.27, 0.09), (-0.27, 0.27), (-0.36, 0.27)]
    f.plate([(c + u, v0 + 0.17 + v) for u, v in tray], w + 0.06, w + 0.088, "hull", lv=1)
    for u in (u0 + 0.13, u1 - 0.13):
        f.span((u - 0.02, u + 0.02), (v0 + 0.74, v1 - 0.22), (w + 0.06, w + 0.09), s.glow, lv=0)


def desk(r, b, s):
    F.desk(r, b.p, -1.2, 2.82, 0.98, FL, s.main, 0.96)
    r.anchor("Bedienpult", (-1.2, 1.05, 2.82), b.p)


def colliders(r):
    box = r.collider
    box("Sockel", (0, 0.12, 0), (5.9, 0.24, 5.9))
    box("Halle", (0, 1.87, 0), (5.0, 3.26, 5.0))
    box("Pult", (-1.2, 0.72, 2.66), (1.12, 0.96, 0.52))
    box("Schauglas", (-2.15, 1.08, 2.66), (0.34, 1.7, 0.34))
    box("Instrumente", (2.3, 1.02, 2.72), (0.52, 1.56, 0.26))
    box("Lampe", (2.75, 1.2, 2.75), (0.34, 1.96, 0.34))
    box("Poller", (-2.7, 0.37, 2.7), (0.26, 0.26, 0.26))
    box("Leiter", (2.6, 1.9, 0.0), (0.42, 3.3, 0.56))
    box("Luefter", (2.54, 1.7, 0.0), (0.28, 1.0, 3.7))
    box("Ladearm", (1.9, 3.85, 1.9), (0.9, 0.6, 0.9))
    box("Leuchtfeuer", (-2.2, 3.82, -2.2), (0.34, 0.64, 0.34))
    box("Radar", (-2.2, 3.8, 2.2), (0.4, 0.6, 0.4))
    box("Windsack", (2.2, 3.8, -2.2), (0.3, 0.64, 0.3))
    box("Antenne", (-1.1, 3.8, -1.85), (0.8, 0.6, 0.5))


def frame(r, s):
    """Everything both stations have. Returns the pen on Rumpf."""
    r.rig = RIG
    p = r.part("Rumpf")
    b = Form(p)
    plinth(r, b, s)
    columns(r, b, s)
    pad(r, b, s)
    pad_lights(r, b, s)
    for i in range(4):
        docking_arm(r, b, s, i)
    loading_arm(r, b, s)
    devices(r, b, s)
    service_wall(r, b, s)
    fill_column(r, b, s)
    instruments(r, b, s)
    desk(r, b, s)
    F.level_marks(r, p, LEVELS_AT, 3, 0.3)
    r.anchor("Start", (0, PAD, 0), p)
    colliders(r)
    install_pose(r)
    return b


# ------------------------------------------------------------------ goods
ROCKS = ("iron", "steel_dark", "brass", "steel", "petrol", "rubber")


def lump(f, c, radius, k, lv=1):
    """Lump of rubble: a squashed, skewed crystal shape (closed, 5 to 6 sides)."""
    ax = Vector((math.sin(k * 1.7), 1.2, math.cos(k * 2.3))).normalized()
    f.lathe(tuple(c), tuple(ax), [(0, -radius * 0.85), (radius * 0.75, -radius * 0.5), (radius, radius * 0.12), (radius * 0.6, radius * 0.72), (0, radius * 0.9)],
            ROCKS[k % len(ROCKS)], 6, lv=lv)


def helix(r, b, name, centre, y0, y1, radius, count, turns, s, code, amount, signal, hint, size=0.085):
    """Lumps on a helix round a rod of light. When it spins against its own winding, the goods seem to rise (or to sink)."""
    x, z = centre
    p = coded(r, name, (x, y0, z), b.p) if code else moving(r, name, (x, y0, z), b.p, "Spin", Y, amount, signal, hint)
    f = at(p, (x, 0, z))
    f.tube((0, y0, 0), (0, y1, 0), (radius - size * 0.72) * (1 if r.lod == 0 else 1.18), s.glow, 12, lv=1)
    for k in range(count):
        t = (k + 0.5) / count
        a = 2 * math.pi * turns * t
        lump(f, (radius * math.sin(a), y0 + size + (y1 - y0 - 2 * size) * t, radius * math.cos(a)), size * (0.85 + 0.3 * ((k * 7) % 5) / 4), k)
    return p
