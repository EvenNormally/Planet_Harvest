"""g14 / g15 · what the drone sender and the drone receiver share: an open, low drone yard. Nothing encloses the drone.

A courier (TowDrone) lands on a deck at knee height, four clamps hold its feet, and an arm with a coupling slews to the crate
under its body. Every part has a job:

    yard()          base slab, landing deck 0.5 m high with wear discs where the feet stand, keep-clear ring, heading mark (nose to
                    +z), two steps on the operating side. Anchor `Start` = middle of the deck where the soles stand
    deck_lights()   Landelicht0..3   edge lights rise out of the deck when the station has power, sunk they are out of the way
    clamp()         Landeklammer0..3 forks that lie down on the feet of the docked drone
    tank()          buffer tank on -x; its sight strip shows the store (`Fuellstand`)
    port()          beam lens on the tank: the sender takes goods in high (Port_In), the receiver gives them out low (Port_Out)
    feed()          pipe between tank and slewing column: shows where the goods go
    loading_arm()   `Ladearm`        slews from its parking place behind the tank to the crate; child anchor `Kupplung` at its
                    mouth; `Strom` lights up in it while goods run
    mast()          guidance mast with warning beacon (`Warnleuchte`), status lamp, approach light, board Stufe1..3
    perch()         waiting places of the second and the third drone, anchors `Warte1`, `Warte2`
    desk()          operator desk (`Bedienpult`), a conduit ties it to the deck

yard_station(r, s, port) draws all of it (the sender). The receiver puts the same yard, clamps, arm, mast and desk together with a
store of its own, see g15. What differs per kind is the Style (SEND, RECEIVE: colours, `sends` turns the flow
chevrons round and shapes the mouths of the coupling) and the port (name of the anchor, its point, name of the lens).

------------------------------------------------------------------ RIG CONTRACT (LogisticsRig drives, the manifest's "rig" has the numbers)
  Ladearm           one rigid part, origin = pivot ARM_PIVOT on the slewing column. localRotation = AngleAxis(arm x dock, up), arm = 50.
                    Rest (identity) = parked behind the tank, clear of the landing envelope. At dock = 1 `Kupplung` lies at
                    Start + (-0.42, 0.65, 0), 2 cm before the -x side of the crate, and looks along +x. The coupling is a fork: its two
                    mouths pass left and right of the claw finger that holds the crate on this side, open or closed.
  Strom             child of Ladearm, origin = Kupplung: light in the mouths and sleeves on their tubes. Hidden at rest, scaled 0 .. 1 while
                    goods run.
  Landeklammer0..3  0 front left, 1 front right, 2 rear left, 3 rear right, like the legs of the drone. Turn by clamp x dock about
                    cross(up, horizontal part of the rest position): + tips what stands up outwards. The pivot lies on the inner side
                    of the foot; at rest the fork stands upright (the feet come from outside and above), at 90 degrees its two
                    prongs lie on the foot plate, left and right of the ankle.
  Fuellstand        scaled along y from its foot, 0.02 .. 1.      Warnleuchte   spins about y.
  Warte1, Warte2    middle of a perch where the soles stand, like Start; the drone stands aligned with the building there too.
  Stufe1..3         shown up to the building's level (BuildingModels). Stufe2 and Stufe3 are more than a mark on the board: they
                    carry the perch of the second and the third drone, so a station shows as many places as it has drones. At the
                    receiver, which has no perches, they are the sections that enlarge its silo (g15).

Drone (Tools/Blender/fahrzeuge/f08_mass.py, CourierViews.Place): centre 1.2 m over the soles, feet at (+-0.704, +-0.768) with
plates of 0.072 m radius, crate 0.8 x 0.5 x 0.8 m at (0, -0.55, 0), body and rotors x +-1.14, y -1.2 .. 0.506, z +-1.04,
radius 1.43 at any yaw.
"""
import math

from mathutils import Matrix, Vector

import g05_formen as F
import g_hilfe_logistik as L
from g05_formen import Form, X, Y, Z, at, bone_frame, moving, plan
from g_hilfe_logistik import coded

ARM_TURN, CLAMP_TURN = 50.0, 90.0
RIG = {"gate": 0.0, "clamp": CLAMP_TURN, "arm": ARM_TURN, "flap": 0.0}
CLAMPS = ("Landeklammer0", "Landeklammer1", "Landeklammer2", "Landeklammer3")
CODED = CLAMPS + ("Ladearm", "Strom", "Warnleuchte", "Fuellstand")

FL = 0.12                                  # top of the base slab
PAD = 0.50                                 # where the soles stand
SLAB = PAD - 0.012                         # top of the deck slab: plates, paint and wear discs lie on it
DECK, DECK_CUT = 1.75, 0.55                # half side and cut corners of the deck
STEPS = ((1.72, 2.20, 0.37), (2.18, 2.58, 0.245))     # z from, to, top
STEP_U = (-0.45, 1.45)

FEET = tuple(Vector((sx * 0.704, 0, sz * 0.768)) for sz in (1, -1) for sx in (-1, 1))
CLAMP_R, CLAMP_Y = 0.90, PAD + 0.062
CRATE = (-0.42, 0.65, 0.0)                 # coupling point of the docked drone, seen from Start
ARM_PIVOT = (-0.40, PAD + CRATE[1], -2.10)
ARM_X, FORK = -0.95, 0.18                  # docked: the pipe runs along z at x = ARM_X, the mouths stand at z = +-FORK

TANK_X, TANK_R, TANK_TOP = -2.50, 0.40, 2.66
LEVEL_Y = (0.66, 2.34)                     # sight strip: foot and top of the column of light
PIPE_Y = 0.235
MAST = (0.0, -2.72)                        # x, z
MAST_TOP = 3.74
PERCHES = (("Warte1", (2.20, 2.40, -2.15)), ("Warte2", (-2.20, 2.85, -2.15)))


class Style:
    def __init__(self, main, dark, light, glow, sends):
        self.main, self.dark, self.light, self.glow, self.sends = main, dark, light, glow, sends


SEND = Style("safety", "safety_dark", "send_light", "glow_cyan", True)
RECEIVE = Style("receive", "receive_dark", "receive_light", "glow_green", False)

CLEAR = (
    # the landing envelope: aligned with 0.25 m of air from the crate upwards, the circle of the rotors at any yaw above
    ("drone on the deck", (-1.39, PAD + 0.40, -1.29), (1.39, 4.4, 1.29), ()),
    ("rotors at any yaw, x band", (-1.68, PAD + 1.0, -1.2), (1.68, 4.4, 1.2), ()),
    ("rotors at any yaw, z band", (-1.2, PAD + 1.0, -1.68), (1.2, 4.4, 1.68), ()),
    ("way up the steps", (STEP_U[0], PAD + 0.02, 1.35), (STEP_U[1], 2.6, 3.4), ()),
    ("player at the desk", (-1.65, 0.13, 2.98), (-0.75, 1.9, 3.88), ()),
)
# Forks and edge lights are ankle high and move, the arm swings, and nobody may trip over a perch that is not built yet.
UNCOVERED_OK = CLAMPS + ("Landelicht0", "Landelicht1", "Landelicht2", "Landelicht3", "Ladearm", "Strom", "Stufe2", "Stufe3")
VIEWS = (
    ("vorne", (-5.6, 3.6, 9.6), (0.0, 1.55, -0.3), 36, (0.5, 0, 3.9, 200)),
    ("hinten", (7.4, 4.6, -8.8), (0.0, 1.6, -0.2), 36, (-3.6, 0, 1.6, 30)),
    ("oben", (-2.4, 12.5, 5.0), (0.0, 1.0, -0.2), 38, None),
    ("seite", (-10.2, 2.4, 0.9), (0.0, 1.7, -0.2), 34, (-3.7, 0, 2.2, 100)),
    ("auge", (1.9, 1.7, 6.6), (-0.3, 1.5, -0.4), 52, None),
)
WORK_VIEWS = (
    ("vorne", (-5.6, 3.6, 9.6), (0.0, 1.55, -0.3), 36, (0.5, 0, 3.9, 200)),
    ("feld", (1.2, 3.0, 3.6), (-0.6, 0.9, -0.3), 46, None),
)
WORK = {"power": 1, "working": 1, "docked": 1, "fill": 0.6, "always": 1}
WORK_SECONDS = 0.9


def clamp_dir(i):
    return FEET[i].normalized()


def clamp_axis(i):
    """LogisticsRig's hinge: cross(up, radial part of the rest position)."""
    return tuple(Vector(Y).cross(clamp_dir(i)))


AUDIT_MOVES = tuple((CLAMPS[i], "turn", clamp_axis(i), 0, CLAMP_TURN) for i in range(4)) + (
    ("Ladearm", "turn", (0, 1, 0), 0, ARM_TURN), ("Warnleuchte", "spin", (0, 1, 0), 0, 360), ("Fuellstand", "stretch", (0, 1, 0), 0.02, 1.0))
AUDIT_GROUPS = ({"name": "station at work",
                 "poses": tuple({"name": f"docked {d}", "signals": {"power": 1, "working": d, "docked": d, "fill": f, "always": 1}, "seconds": 0.3 + f}
                                for d, f in ((0.25, 0.1), (0.5, 0.3), (0.75, 0.7), (1, 1.0), (1, 0.02)))},)


def install_pose(r, drums=()):
    """b.signals(...) also shows what LogisticsRig moves: "docked" and "fill" next to the signals of the motion table. `drums`: parts
    it spins about y while the building works."""
    plain = type(r).signals

    def signals(values, seconds=1.0):
        if not values or "docked" not in values:
            for p in r.parts:
                p.obj.scale = (1, 1, 1)
            return plain(r, values, seconds)
        dock = values["docked"]
        turns = {"Ladearm": (Y, ARM_TURN * dock), "Warnleuchte": (Y, 220 * seconds)}
        for name in CLAMPS:
            turns[name] = (L.hinge(r, name), CLAMP_TURN * dock)
        for name in drums:
            turns[name] = (Y, 140 * seconds * values.get("working", 0))
        L.coded_pose(r, turns, {}, {"Fuellstand": max(0.02, values.get("fill", 1))}, values, seconds)
    r.signals = signals


# ------------------------------------------------------------------ base and deck
def chevron(q, u, v, half, way, w, colour, lv=0):
    """Painted chevron that points along +-u (way) on a surface at w."""
    t = half * 0.55
    q.mark([(u + way * a, v + b) for a, b in ((-t, -half), (0, -half), (t, 0), (0, half), (-t, half), (0, 0))], w, colour, lv)


def yard(r, b, s):
    q = plan(b.p)
    q.plate(F.square(2.95, 0.30), -0.012, 0.07 if r.lod < 2 else FL, "graphite" if r.lod < 2 else "steel_dark", lv=2)
    q.plate(F.square(2.90, 0.28), 0.05, FL, "steel_dark", lv=1)
    # landing deck: dark skirt set back, slab with a coloured edge, four big plates
    q.plate(F.square(DECK - 0.13, DECK_CUT - 0.05), FL - 0.02, SLAB - 0.09, "graphite_dark", lv=1)
    q.plate(F.square(DECK, DECK_CUT), SLAB - 0.11 if r.lod < 2 else FL - 0.02, SLAB, "graphite", 0.014, lv=2)
    q.annulus(F.square(DECK + 0.012, DECK_CUT), F.square(DECK - 0.05, DECK_CUT - 0.03), SLAB - 0.078, SLAB - 0.034, s.main, lv=1)
    e, g, c = DECK - 0.07, 0.012, DECK_CUT - 0.03
    for sx in (-1, 1):
        for sz in (-1, 1):
            poly = [(g, g), (e, g), (e, e - c), (e - c, e), (g, e)]
            q.plate([(sx * u, sz * v) for u, v in (poly if sx * sz > 0 else reversed(poly))], SLAB - 0.01, SLAB + 0.006, "steel_dark", lv=0)
    for a in range(4):                     # consoles that carry the overhang of the slab
        m = q.sub(Matrix.Rotation(math.pi / 2 * a, 4, 'Z'))
        for v in (-0.85, 0.85):
            m.sub(bone_frame((0, v, 0), X, Z, (0, -1, 0))).plate([(1.60, FL - 0.01), (1.66, FL - 0.01), (1.71, SLAB - 0.10), (1.60, SLAB - 0.10)], -0.05, 0.05, "graphite")
    top = SLAB + 0.006
    q.ring((0, 0, 0), Z, 1.50, 1.56, top - 0.006, top + 0.005, "hazard", 40, lv=0)          # keep clear: the rotors turn inside
    for foot in FEET:
        q.lathe((foot.x, foot.z, 0), Z, [(0.17, SLAB - 0.01), (0.17, PAD), (0, PAD)], "steel", 20, lv=1)
        q.ring((foot.x, foot.z, 0), Z, 0.185, 0.225, top - 0.006, top + 0.005, s.main, 20)
    q.mark([(-0.16, 1.14), (0.16, 1.14), (0.0, 1.36)], top, "hull")                          # the nose of the drone points here
    for u in (-1.30, -1.10):                                                                 # goods run tank -> drone or drone -> tank
        chevron(q, u, 0.0, 0.13, 1 if s.sends else -1, top, s.main)
    # steps
    for k, (z0, z1, y) in enumerate(STEPS):
        q.span((STEP_U[0] + 0.02 * (1 - k), STEP_U[1] - 0.02 * (1 - k)), (z0, z1), (FL - 0.02, y), "graphite", lv=1)
        q.span((STEP_U[0] + 0.03, STEP_U[1] - 0.03), ((1.78, 2.19)[k], z1 - 0.10), (y - 0.01, y + 0.006), "steel_dark")
        q.span((STEP_U[0] + 0.03, STEP_U[1] - 0.03), (z1 - 0.075, z1 - 0.02), (y - 0.01, y + 0.006), "hazard", lv=1)
    r.anchor("Start", (0, PAD, 0), b.p)


def deck_lights(r, b, s):
    for i in range(4):
        x, z = (1.30 * (1 if i % 2 else -1), 1.30 * (1 if i < 2 else -1))
        b.ring((x, SLAB, z), Y, 0.062, 0.105, -0.02, 0.026, "graphite", 14)
        p = moving(r, f"Landelicht{i}", (x, SLAB + 0.02, z), b.p, "Slide", Y, 0.12, "power", "edge light rises out of the deck when the station gets power")
        g = at(p, (x, 0, z))
        g.tube((0, SLAB - 0.20, 0), (0, SLAB + 0.008, 0), 0.040, "chrome", 10)
        g.lathe((0, 0, 0), Y, [(0, SLAB - 0.012), (0.050, SLAB - 0.012), (0.050, SLAB + 0.024), (0.03, SLAB + 0.040), (0, SLAB + 0.040)], s.glow, 12, lv=1)


def clamp(r, b, s, i):
    """Landeklammer{i}: fork on the inner side of the foot, upright at rest, laid over the foot plate while a drone is docked."""
    d = clamp_dir(i)
    pivot = tuple(d * CLAMP_R + Vector((0, CLAMP_Y, 0)))
    side = d.cross(Vector(Y))
    m = bone_frame(pivot, d, Y, side)                                     # u outwards to the foot, v up
    low = SLAB - CLAMP_Y
    g = Form(b.p, m)
    g.span((-0.20, 0.05), (low - 0.016, low + 0.022), (-0.155, 0.155), "graphite", lv=1)
    for e in (-1, 1):
        g.plate([(-0.07, low + 0.01), (0.045, low + 0.01), (0.034, 0.030), (-0.034, 0.030)], *sorted((e * 0.118, e * 0.146)), "graphite")
    g.span((-0.185, -0.085), (low + 0.01, 0.028), (-0.075, 0.075), "steel_dark")           # drive that turns the fork
    p = coded(r, CLAMPS[i], pivot, b.p)
    f = Form(p, Matrix.Translation(pivot) @ Matrix.Rotation(-math.radians(CLAMP_TURN), 4, Vector(clamp_axis(i))) @ Matrix.Translation(-Vector(pivot)) @ m)
    f.tube((0, 0, -0.130), (0, 0, 0.130), 0.015, "chrome", 10)
    f.tube((0, 0, -0.106), (0, 0, 0.106), 0.032, s.dark, 10, lv=1)
    for e in (-1, 1):
        f.plate([(-0.020, -0.020), (0.24, -0.020), (0.265, 0.0), (0.24, 0.018), (-0.020, 0.025)], *sorted((e * 0.045, e * 0.098)), s.main, lv=1)


# ------------------------------------------------------------------ tank, port, pipe
def tank(r, b, s):
    """Buffer tank with the sight strip towards the operating side. Fuellstand: pivot at its foot (0.02 .. 1)."""
    g = at(b.p, (TANK_X, 0, 0))
    g.drum((0, FL, 0), Y, [(0.38, 0), (0.38, 0.05), (0.32, 0.05), (0.32, 0.28), (0, 0.28)], "graphite", 24, lv=1)
    hull = [(0, 0.34), (0.30, 0.34), (TANK_R, 0.44), (TANK_R, TANK_TOP - 0.22), (0.24, TANK_TOP - 0.03), (0, TANK_TOP)]
    g.lathe((0, 0, 0), Y, hull if r.lod < 2 else [(0, FL - 0.02), (TANK_R, FL - 0.02), hull[3], (0, TANK_TOP)], "steel", 28, lv=2)
    for y in (0.50, 1.57):
        g.ring((0, y, 0), Y, TANK_R - 0.02, TANK_R + 0.022, 0, 0.09, s.main, 28, lv=1)
        for k in range(8):                                                                   # the joints of the three shells
            a = math.radians(11.25 + 45 * k)
            g.screw((math.cos(a) * (TANK_R + 0.018), y + 0.045, math.sin(a) * (TANK_R + 0.018)), (math.cos(a), 0, math.sin(a)), 0.016)
    sight(r, b, s, TANK_X, TANK_R, *LEVEL_Y)


def sight(r, b, s, x, radius, y0, y1):
    """Sight strip on the +z side of an upright tank (axis at x, z = 0): Fuellstand between y0 and y1, holder, guards, quarter marks."""
    g = at(b.p, (x, 0, 0))
    z = radius + 0.065
    g.span((-0.108, 0.108), (y0 - 0.08, y1 + 0.08), (radius - 0.10, radius + 0.008), "graphite_dark", lv=1)
    for v0, v1 in ((y0 - 0.09, y0 - 0.008), (y1 + 0.008, y1 + 0.09)):
        g.span((-0.115, 0.115), (v0, v1), (radius - 0.02, z + 0.065), "graphite", lv=1)
    for e in (-1, 1):
        g.tube((e * 0.090, y0 - 0.03, z + 0.02), (e * 0.090, y1 + 0.03, z + 0.02), 0.013, "chrome", 6)
    for k in range(1, 4):
        v = y0 + (y1 - y0) * k / 4
        g.span((0.055, 0.105), (v - 0.010, v + 0.010), (radius, radius + 0.020), "hull")
    p = coded(r, "Fuellstand", (x, y0, z), b.p)
    at(p, (x, 0, z)).lathe((0, 0, 0), Y, [(0, y0), (0.048, y0), (0.048, y1), (0, y1)], s.glow, 12, lv=2)


def port(r, b, s, anchor, point, lens, hint):
    """Beam lens on the outer side of the tank at the height of `point`."""
    F.wave_lens(r, b.p, lens, (-2.93, point[1], 0), (-1, 0, 0), 0.275, s.main, 90 if s.sends else -90, hint, glow=s.glow, back=0.30)
    r.anchor(anchor, point, b.p)


def feed(r, b, s):
    """Pipe along the edge of the base: foot of the tank to the slewing column of the arm."""
    x, z = ARM_PIVOT[0], ARM_PIVOT[2]
    b.line([(TANK_X, PIPE_Y, -0.20), (TANK_X, PIPE_Y, z), (x, PIPE_Y, z)], 0.072, "steel", 0.22, 12, lv=1)
    for c, way in (((TANK_X, PIPE_Y, -0.50), Z), ((TANK_X, PIPE_Y, -1.55), Z), ((-1.95, PIPE_Y, z), X), ((-0.72, PIPE_Y, z), X)):
        b.ring(c, way, 0.06, 0.098, -0.03, 0.03, s.main, 14)
    for c, size in (((TANK_X, 0.15, -1.05), (0.20, 0.10, 0.10)), ((-1.35, 0.15, z), (0.10, 0.10, 0.20))):
        b.box(c, size, "graphite")


# ------------------------------------------------------------------ loading arm
def arm_frame():
    """Takes points of the docked pose (model space) to the parked pose the part is modelled in."""
    c = Vector(ARM_PIVOT)
    return Matrix.Translation(c) @ Matrix.Rotation(-math.radians(ARM_TURN), 4, 'Y') @ Matrix.Translation(-c)


def coupling(docked):
    """Kupplung in model space, docked or parked."""
    c = Vector((0, PAD, 0)) + Vector(CRATE)
    return c if docked else arm_frame() @ c


def loading_arm(r, b, s):
    """Ladearm: pipe from the swivel on its column round the rear left leg of the drone to the fork with two mouths."""
    x, y, z = ARM_PIVOT
    t = y - FL - 0.135                                                                       # bearing under the swivel
    b.drum((x, FL, z), Y, [(0.20, 0), (0.20, 0.03), (0.115, 0.03), (0.115, t - 0.065), (0.165, t - 0.035), (0.165, t), (0, t)] if r.lod < 2
           else [(0.125, 0), (0.125, t), (0, t)], "graphite", 18, lv=2)
    b.screws((x, FL + 0.03, z), Y, 0.165, 6, 0.014)
    b.tube((x + 0.205, y - 0.40, z), (x + 0.205, y - 0.16, z), 0.055, "steel_dark", 12)     # slewing motor at the collar
    b.span((x + 0.08, x + 0.20), (y - 0.335, y - 0.215), (z - 0.045, z + 0.045), "graphite")
    p = coded(r, "Ladearm", ARM_PIVOT, b.p)
    f = Form(p, arm_frame())
    f.lathe((x, y, z), Y, [(0, -0.125), (0.155, -0.125), (0.155, -0.085), (0.125, -0.07), (0.125, 0.10), (0.09, 0.13), (0, 0.13)], "graphite", 18, lv=1)
    f.line([(x, y, z), (ARM_X, y, -1.50), (ARM_X, y, FORK + 0.07)], 0.078, s.main, 0.26, 12, lv=2)
    f.ring((ARM_X, y, -1.02), Z, 0.06, 0.108, -0.032, 0.032, "graphite", 16, lv=0)
    f.ring((ARM_X, y, -0.42), Z, 0.06, 0.108, -0.032, 0.032, "graphite", 16, lv=0)
    f.ring((ARM_X, y, FORK + 0.055), Z, 0.05, 0.092, 0, 0.032, "graphite", 16, lv=0)         # blind flange
    f.lathe((ARM_X, y, FORK + 0.05), Z, [(0, 0), (0.06, 0), (0.06, 0.03), (0, 0.03)], "graphite", 12, lv=0)
    end = CRATE[0]
    for e in (-1, 1):
        c = (0, y, e * FORK)
        f.tube((ARM_X, y, e * FORK), (end - 0.15, y, e * FORK), 0.043, "graphite", 12, lv=1)
        f.ring(c, X, 0.036, 0.066, ARM_X + 0.085, ARM_X + 0.115, "graphite", 12)
        if s.sends:                                                                          # filling mouth: narrows to the crate
            f.lathe(c, X, [(0, end - 0.18), (0.066, end - 0.18), (0.066, end - 0.10), (0.050, end - 0.03), (0, end - 0.03)], "steel_dark", 14, lv=1)
            f.lathe(c, X, [(0, end - 0.055), (0.060, end - 0.055), (0.060, end), (0.038, end), (0.038, end - 0.04), (0, end - 0.04)], "rubber", 14, lv=0)
        else:                                                                                # suction bell: widens to the crate
            f.lathe(c, X, [(0, end - 0.18), (0.050, end - 0.18), (0.066, end - 0.03), (0, end - 0.03)], "steel_dark", 14, lv=1)
            f.lathe(c, X, [(0, end - 0.055), (0.072, end - 0.055), (0.072, end), (0.054, end), (0.042, end - 0.04), (0, end - 0.04)], "rubber", 14, lv=0)
    r.anchor("Kupplung", tuple(coupling(False)), p, 90.0 - ARM_TURN)
    # the flow: a core of light in both mouths and a sleeve on each tube behind them, only shown while goods run
    g = Form(coded(r, "Strom", tuple(coupling(False)), p), arm_frame())
    for e in (-1, 1):
        c = (0, y, e * FORK)
        g.lathe(c, X, [(0, end - 0.046), (0.030, end - 0.046), (0.030, end + 0.006), (0.018, end + 0.014), (0, end + 0.014)], s.glow, 10, lv=1)
        g.ring(c, X, 0.036, 0.058, end - 0.245, end - 0.195, s.glow, 12, lv=1)


# ------------------------------------------------------------------ mast and perches
def mast(r, b, s, perches=True):
    """perches=False (receiver): no flanges for the waiting places and no board, its level marks sit on the store."""
    x, z = MAST
    q = plan(b.p).sub(Matrix.Translation((x, z, 0)))
    q.plate(F.square(0.28, 0.06), FL - 0.02, FL + 0.05, "graphite", lv=1)
    for a in (-0.22, 0.22):
        for c in (-0.22, 0.22):
            q.screw((a, c, FL + 0.05), Z, 0.022)
    q.plate(F.square(0.13, 0.035), FL - 0.01 if r.lod < 2 else FL - 0.02, MAST_TOP, "graphite", lv=2)
    for _, (px, h, _) in PERCHES if perches else ():                                         # flanges the perches are bolted to
        q.plate(F.square(0.165, 0.045), h - 0.40, h - 0.09, "steel_dark", lv=1)
        e = 1 if px > 0 else -1
        for v in (h - 0.35, h - 0.14):
            for w in (-0.11, 0.11):
                b.screw((x + e * 0.165, v, z + w), (e, 0, 0), 0.014)
    f = at(b.p, (x, 0, z))
    f.glow((-0.035, 0.035), (0.85, 1.85), (0.11, 0.146), s.glow)                            # lights the deck from behind
    # yoke: approach light on the left, status lamp on the right, beacon on top, board with one mark per drone below
    f.span((-0.66, 0.66), (3.42, 3.52), (-0.065, 0.065), "graphite", lv=1)
    f.lathe((-0.50, 3.52, 0), Y, [(0, 0.005), (0.115, 0.005), (0.115, 0.05), (0.095, 0.07), (0, 0.07)], "graphite", 14, lv=1)
    f.lathe((-0.50, 3.52, 0), Y, [(0, 0.06), (0.080, 0.06), (0.080, 0.15), (0.05, 0.19), (0, 0.19)], s.glow, 14, lv=1)
    F.beacon(r, b.p, (x, MAST_TOP, z), "Warnleuchte")
    b.tube((0.50, 3.50, z), (0.50, 3.58, z), 0.045, "graphite", 10)
    F.status_lamp(r, b.p, (0.50, 3.76, z))
    if perches:
        F.level_marks(r, b.p, (-0.3, 3.10, z + 0.155), 3, 0.3)


def perch(r, b, s, k):
    """Waiting place k (0, 1): grid platform on a cantilever from the mast, drawn into the level mark Stufe{k + 2}."""
    name, (px, h, pz) = PERCHES[k]
    p = next(q for q in r.parts if q.name == f"Stufe{k + 2}")
    e, (mx, mz) = (1 if px > 0 else -1), MAST
    hx, hz = 0.84, 0.895
    q = plan(p).sub(Matrix.Translation((px, pz, 0)))
    cut = 0.12 if r.lod < 2 else 0
    q.annulus(F.cut_rect(-hx, hx, -hz, hz, cut), F.cut_rect(-hx + 0.09, hx - 0.09, -hz + 0.09, hz - 0.09, cut * 0.67), h - 0.12, h - 0.004, "graphite", lv=2)
    q.annulus(F.cut_rect(-hx - 0.01, hx + 0.01, -hz - 0.01, hz + 0.01, 0.125), F.cut_rect(-hx + 0.04, hx - 0.04, -hz + 0.04, hz - 0.04, 0.10), h - 0.085, h - 0.04, s.main, lv=1)
    n = 13
    for i in range(n):                                                                       # grating: one sees the drone from below
        v = (i - (n - 1) / 2) * 0.122
        q.span((-hx + 0.05, hx - 0.05), (v - 0.011, v + 0.011), (h - 0.055, h - 0.010), "steel_dark")
    for foot in FEET:
        u, v = foot.x, foot.z
        q.plate([(u + a, v + c) for a, c in F.square(0.095, 0.03)], h - 0.035, h, "steel", lv=0)
    # cantilever below the platform and the brace to its front corner
    f = at(p, (mx, 0, mz))
    f.plate([(e * a, v) for a, v in ((0.11, h - 0.37), (0.11, h - 0.11), (2.96, h - 0.11), (2.96, h - 0.17), (1.30, h - 0.23))][::e], -0.045, 0.045, s.main, lv=2)
    f.beam((e * 0.10, h - 0.185, 0.02), (e * 1.72, h - 0.185, 1.36), 0.08, 0.13, "graphite", lv=1)
    r.anchor(name, (px, h, pz), b.p)


def desk(r, b, s):
    F.desk(r, b.p, -1.2, 2.82, 0.98, FL, s.main, 0.96, holo=False)
    b.span((-1.27, -1.13), (FL - 0.02, FL + 0.045), (1.55, 2.56), "graphite")               # conduit to the deck
    r.anchor("Bedienpult", (-1.2, 1.05, 2.82), b.p)


def colliders(r, store=True):
    """The room over the deck stays free: the drone lands there, and the player can walk up the steps. store=False: tank and pipe
    belong to the caller."""
    box = r.collider
    box("Sockel", (0, FL / 2, 0), (5.9, FL, 5.9))
    box("Deck", (0, (FL + PAD) / 2, 0), (2 * DECK, PAD - FL, 2 * (DECK - DECK_CUT)))
    box("DeckVorn", (0, (FL + PAD) / 2, DECK - DECK_CUT / 2), (2 * (DECK - DECK_CUT / 2), PAD - FL, DECK_CUT))
    box("DeckHinten", (0, (FL + PAD) / 2, DECK_CUT / 2 - DECK), (2 * (DECK - DECK_CUT / 2), PAD - FL, DECK_CUT))
    for k, (z0, z1, y) in enumerate(STEPS):
        box(f"Tritt{k}", (sum(STEP_U) / 2, (FL + y) / 2, (z0 + z1) / 2), (STEP_U[1] - STEP_U[0], y - FL, z1 - z0))
    if store:
        box("Tank", (TANK_X, (FL + TANK_TOP) / 2, 0.03), (0.84, TANK_TOP - FL, 0.90))
        box("LeitungTank", (TANK_X, 0.215, -1.28), (0.20, 0.19, 1.80))
        box("LeitungArm", (-1.45, 0.215, ARM_PIVOT[2]), (1.90, 0.19, 0.20))
    box("Armsaeule", (ARM_PIVOT[0], 0.70, ARM_PIVOT[2]), (0.34, 1.16, 0.34))
    box("Mast", (MAST[0], 1.93, MAST[1]), (0.34, 3.62, 0.34))
    box("Pult", (-1.2, 0.60, 2.66), (1.12, 0.96, 0.52))


def yard_station(r, s, anchor, point, lens, hint):
    """Everything a station has. `anchor`, `point`, `lens`, `hint`: see port(). Returns the pen on Rumpf."""
    r.rig = RIG
    p = r.part("Rumpf")
    b = Form(p)
    yard(r, b, s)
    deck_lights(r, b, s)
    for i in range(4):
        clamp(r, b, s, i)
    tank(r, b, s)
    port(r, b, s, anchor, point, lens, hint)
    feed(r, b, s)
    loading_arm(r, b, s)
    mast(r, b, s)
    for k in range(2):
        perch(r, b, s, k)
    desk(r, b, s)
    colliders(r)
    install_pose(r)
    return b
