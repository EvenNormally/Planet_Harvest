"""f05 drift collector (AlienVehicle_DriftCollector): THE TIDE CRESCENT, a hovering one-seater that swallows loose material.

IDEA   One line shows what the machine does: mouth -> throat -> heart -> crescent. Loose material is drawn through an iris into a
       row of floating throat rings, the heart in front of the rider presses it into light, and the light is stored in the crescent
       that lies round the machine like the high tide round an island. Nothing is a housing; every organ is out in the open.

SILHOUETTE   From above a wide crescent (4.4 m) of twelve floating vertebrae, open to the front, its horns hold the mouth; in the
       free space inside it a slim boat for the rider and, below, a hubless wheel of swept blades (the tide ring). From the side a
       flat curve that rises from the horns to the stern, four lift lenses beneath it, feathers behind.

MATERIAL   Upper side mother-of-pearl (class alien shell) that turns from white to ice to dusk blue towards the stern, lower side deep
       water blue (same class), joints and wells dark (joint class), cargo pale crystal. One accent only: cyan light (glow slot), and
       it always means flow: channels along both edges of every vertebra, lenses in the gaps, beads on every hinge. No metal, no paint.

ANIMATIONS and the state of the game that drives them (VehicleRig signals; COLLECT and GULP are the names used here for Dig and Charge)
  hovering     lens rings breathe and trim (Auftrieb0..3), rotors turn (Schwebekissen0..3); a slow swell runs through the crescent
               from the horns to the stern (Sichel_*), ribs (Spange_*) and fins (Flosse_*) follow it
  driving      the swell grows and quickens with speed, petals fold to a bud, feathers close; throttle and brake tilt the lenses,
               braking raises the fins and spreads the feathers (Feder0..4); sprint: heart and its two gimbal rings race
  steering     the crescent dips on the inner side, the inner gimbals of the lenses lean (Kardan0..3), the mouth looks into the
               curve (Maulkardan), feathers swing out, the yoke turns (Lenker)
  collecting   the mouth bows to the ground (Maulring), petals unfold to a funnel (Fang0..5), the iris opens like an eye
               (Iris0..6), three vane wheels race and wander backwards (Wirbel0..2), the throat works in waves (Kehle0..2), the tide
               ring speeds up (Ring)
  pack taken   GULP: petals snap, the throat rings swell one after another, the heart flares, all cells flash
  hold filling ten storage cells rise out of the crescent on columns of light, one pair after another from the horns to the stern
               (Perle0..9); the crescent spreads; the fillings of the lanterns and bubbles grow
  unloading    the stern valve opens (Ventil0..3), feathers spread, cells and fillings pump in a wave towards the stern
  springing    every lens hangs on a bellows below the bent tip of a horn (Federbein0..3) and rides over the ground on Travel0..3: folded
               when the ground comes up, stretched with light in the folds when it hangs out
  parked       the lenses sink to the ground and carry the machine like feet, the saddle leaves and the back leaf close over the seat
               (Sattelblatt_*, Lehne), the yoke folds up, the mouth waits half open; all of it opens again when somebody mounts
  upgrades     1 Seitenspeicher: two lanterns in the free space beside the boat; 2 Heckspeicher: a lantern behind the rider;
               3 Sammelkrone: a crescent with five floating crystals over the mouth; 4 Grossspeicher: a floating collar with eight
               bubbles above the rear half of the crescent

Files: f05_form.py (shape library), f05_mass.py (dimensions, joints, colours), f05_teile.py (shapes), this file (parts, movements,
poses, checks), f05_takt.py (plays all states like the game does and looks for collisions).

Unity space, metres, z = driving direction, ground = y 0. The game spawns hover vehicles unscaled (VehicleBay.Show); ridden, the
model origin is the rider centre - 1.05 m and the first-person eye is at (0, 1.85, 0): the saddle is placed so that a SEATED rider
has his eyes there.
"""
import math

from mathutils import Quaternion, Vector

import f05_teile as T
from f05_form import Form, mir
from f05_mass import (ARC, BACK, BUBBLES, FANGS, FEATHERS, FIN_AT, FOOT, GRIP, HEAD, HEART, IRIS, LEAF, LENS, LENS_LOW, LIFT_BOB, LIFT_PARKED, LIFT_TRAVEL, MOUTH, REAR, RING, SEAT_POINT,
                      SEGMENTS, SIDE, SPIKES, STRUT_SEAT, TAIL, THROAT, VALVE, VALVES, WHIRL, cell, rib, segment_pivot, strut_joints, strut_stroke)
from fahrzeug_kit import X, Y, Z

NAME = "AlienVehicle_DriftCollector"
CATEGORY = "AlienTech"
DESCRIPTION = ("Schwebe-Sammler: Gezeitensichel aus zwoelf schwebenden Wirbeln um ein schmales Boot; Mund mit Kardanringen, Blaettern und Iris, "
               "drei Schlundringe mit Schaufelraedern, Herz, zehn Speicherzellen als Fuellanzeige, vier Schwebelinsen, Gezeitenring, Heckventil. Pivot = Boden.")
SIZE = 4.4
# x and z: footprint of the spec box (VehicleBay: 4.4 x 0.9 x 3.6 m, not fitted); y: height of the first model (0.955 m).
OLD_SIZE = (4.4, 0.955, 3.6)
BUDGET = (79900, 27960, 6390)
AO_REACH = 0.26
SIDES = ((1, "R"), (-1, "L"))
CELLS = 10
PARTS = ("Ring", "Herz", "Lenker", "Maulring", "Maulkardan") + tuple(f"Schwebekissen{k}" for k in range(4)) + tuple(f"Perle{k}" for k in range(CELLS)) + \
    ("Seitenspeicher", "Heckspeicher", "Sammelkrone", "Grossspeicher")
ANCHORS = ("Sitzpunkt", "Kamerapunkt", "Augpunkt", "Hand_L", "Hand_R", "Fuss_L", "Fuss_R", "Sammelpunkt", "Strahlpunkt", "Auswurf",
           "Schwebepunkt0", "Schwebepunkt1", "Schwebepunkt2", "Schwebepunkt3")


# ------------------------------------------------------------------ assembly
def build(r):
    def p(name, pivot, parent, draw, *args, stage=0):
        part = r.part(name, pivot, parent, stage)
        draw(Form(part), *args)
        return part

    b = p("Rumpf", (0, 0.700, 0), None, T.boat)
    ring = p("Maulring", MOUTH, b, T.mouth_ring)
    inner = p("Maulkardan", MOUTH, ring, T.inner_ring)
    for i in range(FANGS):
        p(f"Fang{i}", T.fang_pivot(i), ring, T.fang, i)
    for i in range(IRIS):
        p(f"Iris{i}", T.iris_pivot(i), inner, T.iris, i)
    for i in range(3):
        p(f"Kehle{i}", THROAT[i][0], b, T.throat, i)
        p(f"Wirbel{i}", WHIRL[i][0], b, T.whirl, i)
    outer = p("Herzring1", HEART, b, T.heart_ring, 1)
    p("Herzring0", HEART, outer, T.heart_ring, 0)
    p("Herz", HEART, b, T.heart)
    p("Lenker", HEAD, b, T.yoke)
    p("Lehne", BACK, b, T.back_leaf)
    for s, t in SIDES:
        p("Sattelblatt_" + t, mir(LEAF, s), b, T.saddle_leaf, s)
        for i in range(3):
            p(f"Spange_{t}{i}", mir(rib(i)[0][0], s), b, T.rib_of, i, s)
        for i in range(SEGMENTS):
            p(f"Sichel_{t}{i}", mir(segment_pivot(i), s), b, T.segment, i, s)
        for j, (i, _) in enumerate(FIN_AT):
            p(f"Flosse_{t}{j}", mir(T.fin_frame(j)[0], s), f"Sichel_{t}{i}", T.fin, j, s)
    for k in range(CELLS):
        foot, _, s, i = cell(k)
        owner = next(q for q in r.parts if q.name == f"Sichel_{'R' if s > 0 else 'L'}{i}")
        T.crater(Form(owner), k)
        p(f"Perle{k}", foot, owner, T.pearl, k)
    for i in range(VALVES):
        p(f"Ventil{i}", T.valve_pivot(i), b, T.valve, i)
    for i in range(FEATHERS):
        p(f"Feder{i}", TAIL, b, T.feather, i)
    p("Ring", RING, b, T.tide_ring)
    for k, c in enumerate(LENS):
        g = p(f"Auftrieb{k}", c, b, T.lens_ring, k)
        q = p(f"Kardan{k}", c, g, T.lens_gimbal, k)
        p(f"Schwebekissen{k}", c, q, T.rotor, k)
        a, low = strut_joints(k)
        top, foot, fold = r.strut(k, b, g, a, low, strut_stroke(k), (STRUT_SEAT, STRUT_SEAT))
        T.bellows_end(Form(top), a, low - a)
        T.bellows_end(Form(foot), low, a - low)
        T.bellows(Form(fold), k)
        r.station(k, (c.x, LENS_LOW, c.z), LIFT_TRAVEL, b, f"lift lens Auftrieb{k}, middle of its underside")

    side = p("Seitenspeicher", (0, SIDE.y, SIDE.z), b, T.side_store, stage=1)
    for s, t in SIDES:
        p("Seitenfuellung_" + t, mir(SIDE, s), side, T.side_fill, s)
    p("Heckfuellung", REAR, p("Heckspeicher", REAR, b, T.rear_store, stage=2), T.rear_fill)
    crown = p("Sammelkrone", MOUTH, ring, T.crown, stage=3)
    for i in range(SPIKES):
        p(f"Kronenspitze{i}", T.spike_frame(i)[1], crown, T.spike, i)
    big = p("Grossspeicher", (0, 1.000, -0.900), b, T.big_store, stage=4)
    for k in range(BUBBLES):
        p(f"Grossblase{k}", T.bubble_foot(k)[0], big, T.bubble, k)

    motions(r)
    r.anchor("Sitzpunkt", SEAT_POINT, b)
    r.anchor("Kamerapunkt", (0, 1.850, 0), b)
    r.anchor("Augpunkt", (0, 1.850, 0), b)
    for s, t in SIDES:
        r.anchor("Hand_" + t, mir(GRIP, s), "Lenker")
        r.anchor("Fuss_" + t, mir(FOOT, s) + Vector((0, 0.010, 0)), b)
    r.anchor("Sammelpunkt", MOUTH + Vector((0, 0, 0.060)), "Maulring")
    r.anchor("Strahlpunkt", RING - Vector((0, 0.030, 0)), b)
    r.anchor("Auswurf", VALVE + Vector((0, 0, -0.080)), b)
    for k, c in enumerate(LENS):
        r.anchor(f"Schwebepunkt{k}", c - Vector((0, 0.100, 0)), f"Auftrieb{k}")
    r.anchor("Kernpunkt", HEART, b)
    r.anchor("Kronenpunkt", MOUTH + Vector((0, 0.500, 0.060)), crown)


# ------------------------------------------------------------------ movements
COLLECT, GULP = "Dig", "Charge"                          # signals of VehicleRig used for "takes material in" and "a pack was swallowed"


def row(move, amount, signal, **more):
    """One row of the movement table. more: ease, rate, delay, mirror, phase, axis. A negative delay of a wave runs to the higher numbers."""
    return dict(move=move, amount=amount, signal=signal, **more)


def fin_axis(j, s):
    """+ lifts the tip of the fin."""
    return mir(T.fin_frame(j)[1], s) * -s


def table():
    """{part: (kind, axis, lowest, highest, hint, rows)}"""
    t = {}

    def m(name, kind, axis, lo, hi, hint, *rows):
        t[name] = (kind, tuple(axis), lo, hi, hint, rows)

    # mouth
    m("Maulring", "turn", X, -12, 34, "outer gimbal ring of the mouth, + bows to the ground: collecting, waiting while parked; nods up for a gulp",
      row("Turn", 20, COLLECT, ease=3), row("Turn", 10, "Parked", ease=2), row("Turn", -5, "Speed", ease=3), row("Turn", -5, GULP, ease=8), row("Sway", 1.5, "Always", rate=0.27))
    m("Maulkardan", "turn", Y, -20, 20, "inner gimbal ring: looks into the curve, searches while collecting",
      row("Turn", 12, "Steer", ease=5), row("Turn", 4, "Strafe"), row("Sway", 1.5, "Always", rate=0.19), row("Sway", 2.5, COLLECT, rate=0.7))
    for i in range(FANGS):
        m(f"Fang{i}", "turn", T.fang_axis(i), -22, 40, "petal of the mouth (0 = top, then clockwise from the front), + opens it: funnel while collecting, bud at speed, snaps for a gulp",
          row("Turn", 24, COLLECT, ease=4), row("Turn", 12, "Parked", ease=2), row("Turn", -11, "Speed", ease=3), row("Turn", -8, GULP, ease=10), row("Sway", 2.5, "Always", rate=0.4, delay=-0.17))
    for i in range(IRIS):
        m(f"Iris{i}", "turn", Z, -2, 62, "blade of the iris, + turns it out of the way; all seven open together like an eye",
          row("Turn", 38, COLLECT, ease=5), row("Turn", 20, "Parked", ease=2), row("Turn", 4, "Ridden", ease=3), row("Turn", 14, GULP, ease=9), row("Sway", 1.5, "Ridden", rate=0.35))
    # throat and heart
    for i in range(3):
        m(f"Wirbel{i}", "spin", Z, 0, 900, "vane wheel in the throat (the middle one runs against the others); wanders backwards while collecting",
          row("Spin", 50, "Always", mirror=True), row("Spin", 180, "Speed", ease=2, mirror=True), row("Spin", 420, COLLECT, ease=2, mirror=True), row("Spin", 500, GULP, ease=6, mirror=True),
          row("Bob", 0.007, COLLECT, rate=1.2, delay=-0.30))
        m(f"Kehle{i}", "scale", Z, 0.95, 1.11, "ring of the throat: breathes, works in waves while collecting; a gulp runs through the three rings one after another",
          row("Pulse", 0.012, "Always", rate=0.4, delay=-0.22), row("Pulse", 0.030, COLLECT, ease=3, rate=1.2, delay=-0.30), row("Swell", 0.060, GULP, ease=(14, 6, 3)[i]),
          row("Bob", 0.007, COLLECT, ease=3, rate=1.2, delay=-0.30))
    m("Herz", "scale", Y, 0.94, 1.29, "heart: beats, faster while collecting, flares for a gulp and on sprint",
      row("Pulse", 0.030, "Always", rate=0.8), row("Pulse", 0.030, COLLECT, rate=1.8), row("Swell", 0.120, GULP, ease=5), row("Swell", 0.060, "Boost", ease=3), row("Swell", 0.050, "Load", ease=2),
      row("Spin", 24, "Always"), row("Spin", 140, COLLECT, ease=2))
    m("Herzring1", "spin", Y, 0, 400, "outer gimbal ring round the heart", row("Spin", 22, "Always"), row("Spin", 60, "Ridden", ease=2), row("Spin", 150, COLLECT, ease=2), row("Spin", 220, "Boost", ease=2))
    m("Herzring0", "spin", X, 0, 400, "inner gimbal ring round the heart", row("Spin", 34, "Always"), row("Spin", 80, "Ridden", ease=2), row("Spin", 190, COLLECT, ease=2), row("Spin", 260, "Boost", ease=2))
    # rider
    m("Lenker", "turn", Y, -20, 20, "yoke, + steers to the right; folds up while parked", row("Turn", 20, "Steer", ease=9), row("Turn", -12, "Parked", ease=3, axis=X), row("Turn", -5, "Strafe", ease=6, axis=Z))
    m("Lehne", "turn", X, -8, 28, "back leaf, + bends over the seat while parked, gives way under acceleration", row("Turn", 26, "Parked", ease=2.5), row("Turn", -5, "Throttle", ease=5), row("Turn", -3, "Boost"))
    for s, side in SIDES:
        m("Sattelblatt_" + side, "turn", Z, *((0, 52) if s > 0 else (-52, 0)), "leaf beside the saddle: open for the rider, closes over the seat while parked", row("Turn", 50 * s, "Parked", ease=2.5))
        for i in range(3):
            m(f"Spange_{side}{i}", "turn", Z, -4, 4, "rib between boat and crescent, + (R) / - (L) lifts its tip; follows the crescent",
              row("Sway", 0.5 * s, "Always", rate=0.30, delay=-0.22), row("Sway", 0.8 * s, "Speed", rate=0.90, delay=-0.25), row("Turn", -1.4, "Steer"), row("Turn", -0.8, "Strafe"))
        for i in range(SEGMENTS):
            m(f"Sichel_{side}{i}", "slide", Y, -0.055, 0.055, "vertebra of the crescent (0 = horn): a swell runs from the horns to the stern, stronger with speed; the inner side of a curve dips; spreads with the hold",
              row("Bob", 0.008, "Always", rate=0.30, delay=-0.13), row("Bob", 0.013, "Speed", ease=2, rate=0.90, delay=-0.15), row("Slide", -0.024 * s, "Steer", ease=4), row("Slide", -0.012 * s, "Strafe", ease=4),
              row("Slide", 0.016 * s, "Load", ease=1.5, axis=X), row("Pulse", 0.010, "Unload", ease=3, rate=1.2, delay=-0.15))
        for j in range(len(FIN_AT)):
            m(f"Flosse_{side}{j}", "turn", fin_axis(j, s), -20, 31, "fin on the outer edge of the crescent, + lifts its tip: air brake, leans into the curve, hangs while parked",
              row("Sway", 4, "Always", rate=0.35, delay=-0.25), row("Turn", 17, "Brake", ease=10), row("Turn", 7 * s, "Steer", ease=6), row("Turn", 4 * s, "Strafe", ease=5), row("Turn", -6, "Parked", ease=2))
    # cargo
    for k in range(CELLS):
        m(f"Perle{k}", "slide", Y, -0.010, 0.082, "storage cell (even = right, front to rear): the row rises one after another while the hold fills, flashes for a gulp, pumps while unloading",
          row("Slide", 0.070, "Load", ease=2, delay=0.8), row("Bob", 0.003, "Always", rate=0.5, delay=-0.12), row("Swell", 0.060, GULP, ease=7), row("Bob", 0.007, "Unload", ease=4, rate=1.6, delay=-0.12))
    # stern
    for i in range(VALVES):
        m(f"Ventil{i}", "turn", T.valve_axis(i), -2, 48, "petal of the stern valve, + opens it: the hold runs out", row("Turn", 40, "Unload", ease=5), row("Turn", 3, "Ridden", ease=3), row("Sway", 1, "Always", rate=0.4), row("Sway", 3, "Unload", rate=1.6))
    for i in range(FEATHERS):
        k = i - (FEATHERS - 1) / 2
        m(f"Feder{i}", "turn", Y, -34, 34, "tail feather: spread for braking and unloading, closed at speed, swings out of the curve",
          row("Turn", 6 * k, "Brake", ease=8), row("Turn", 4 * k, "Unload", ease=4), row("Turn", -5 * k, "Speed", ease=3), row("Turn", -10, "Steer", ease=4), row("Sway", 2, "Always", rate=0.45, delay=0.08),
          row("Sway", 2, "Boost", rate=1.8, delay=0.08), row("Turn", 6, "Brake", ease=8, axis=X), row("Turn", -5, "Parked", ease=2, axis=X))
    # lift
    m("Ring", "spin", Y, 0, 400, "tide ring below the machine: stirs up loose material, races while collecting", row("Spin", 18, "Always"), row("Spin", 25, "Parked", ease=2), row("Spin", 70, "Speed", ease=2), row("Spin", 220, COLLECT, ease=2))
    for k in range(4):
        q = 1.0 if k < 2 else 0.75
        m(f"Auftrieb{k}", "slide", Y, -LIFT_PARKED - LIFT_TRAVEL[1] - LIFT_BOB, LIFT_TRAVEL[0] + LIFT_BOB,
          "outer ring of a lift lens: springs up and down with the ground below it, sinks to the ground while parked; turns about x (+ tips its front edge down): forward on throttle, back on braking",
          row("Turn", 11 * q, "Throttle", ease=7, axis=X), row("Turn", -11 * q, "Brake", ease=7, axis=X), row("Sway", 1.5, "Ridden", rate=(0.40, 0.36, 0.33, 0.30)[k], axis=X), row("Slide", -LIFT_PARKED, "Parked", ease=1.8),
          row("Bob", LIFT_BOB, "Ridden", rate=0.45, phase=0.25 * k), row("Slide", max(LIFT_TRAVEL), f"Travel{k}"))
        m(f"Kardan{k}", "turn", Z, -26, 26, "inner ring of a lift lens: leans into the curve and against the side", row("Turn", -13, "Steer", ease=6), row("Turn", -9, "Strafe", ease=5), row("Sway", 2, "Ridden", rate=0.37, delay=0.25))
        m(f"Schwebekissen{k}", "spin", Y, 0, 1400, "rotor of the lens (odd = right, mirrored blades)",
          row("Spin", -80, "Always", mirror=True), row("Spin", -380, "Ridden", ease=2, mirror=True), row("Spin", -700, "Speed", ease=3, mirror=True), row("Pulse", 0.015, "Always", rate=0.45, delay=0.25))
    # upgrades
    for side in "RL":
        m("Seitenfuellung_" + side, "scale", Y, 0.95, 1.29, "filling of the side lantern (stage 1): grows with the hold, pumps while unloading",
          row("Swell", 0.240, "Load", ease=1.5), row("Pulse", 0.015, "Always", rate=0.3, phase=0.5 if side == "L" else 0.0), row("Pulse", 0.030, "Unload", ease=3, rate=1.2), row("Spin", 14, "Always"))
    m("Heckfuellung", "scale", Y, 0.95, 1.29, "filling of the stern lantern (stage 2)", row("Swell", 0.240, "Load", ease=1.5), row("Pulse", 0.015, "Always", rate=0.3, phase=0.25), row("Pulse", 0.030, "Unload", ease=3, rate=1.2, phase=-0.3), row("Spin", 14, "Always"))
    for i in range(SPIKES):
        d = T.spike_frame(i)[0]
        m(f"Kronenspitze{i}", "slide", d, -0.010, 0.050, "crystal of the crown (stage 3): slides out and turns while it searches the surroundings",
          row("Slide", 0.032, COLLECT, ease=3), row("Slide", 0.012, "Parked", ease=2), row("Bob", 0.005, "Always", rate=0.5, delay=0.2), row("Spin", 40, "Always"), row("Spin", 240, COLLECT, ease=2))
    m("Grossspeicher", "slide", Y, -0.012, 0.012, "collar (stage 4) floats above the crescent", row("Bob", 0.008, "Always", rate=0.30, phase=0.1))
    for k in range(BUBBLES):
        m(f"Grossblase{k}", "scale", Y, 0.93, 1.26, "bubble of the collar: grows with the hold, pumps while unloading",
          row("Swell", 0.200, "Load", ease=1.5), row("Pulse", 0.015, "Always", rate=0.35, delay=-0.13), row("Pulse", 0.040, "Unload", ease=3, rate=1.2, delay=-0.12))
    return t


TABLE = table()


def motions(r):
    for name, (kind, axis, lo, hi, hint, rows) in TABLE.items():
        r.motion(name, kind, axis, lo, hi, hint, [(d["move"], d["amount"], d["signal"]) for d in rows])
        for out, d in zip(r.motions[name]["drive"], rows):
            for key in ("ease", "rate", "delay", "mirror", "phase", "axis"):
                if key in d:
                    out[key] = [round(c, 4) + 0.0 for c in d[key]] if key == "axis" else d[key]


# ------------------------------------------------------------------ PartMotion in Python (settled signals)
def _numbered(name):
    stem = name.rstrip("0123456789")
    return stem, int(name[len(stem):]) if len(stem) < len(name) else 0


ROW_COUNT = {}                                            # part of a row "Name*" -> length of the row (only these stagger their way)
for _name in TABLE:
    _stem, _ = _numbered(_name)
    _set = [n for n in TABLE if _numbered(n)[0] == _stem]
    ROW_COUNT[_name] = len(_set) if all(TABLE[n][1] == TABLE[_set[0]][1] and TABLE[n][5] == TABLE[_set[0]][5] for n in _set) else 1


def turn_of(rows):
    q = Quaternion()
    for axis, deg in rows:
        q = Quaternion(Vector(axis).normalized(), math.radians(deg)) @ q
    return q


def play(time=0.0, **signals):
    """Pose of every part for settled signals at a time: dict(turns, slides, scales) for Vehicle.pose."""
    on = {"Always": 1.0, **signals}
    turns, slides, scales = {}, {}, {}
    for name, (kind, axis, lo, hi, hint, rows) in TABLE.items():
        index, count = _numbered(name)[1], ROW_COUNT[name]
        q, slide, scale = [], Vector(), 1.0
        for d in rows:
            sig, move, delay = on.get(d["signal"], 0.0), d["move"], d.get("delay", 0.0)
            amount = d["amount"] * (-1 if d.get("mirror") and index % 2 else 1)
            ax = Vector(d.get("axis", axis)).normalized()
            wave = math.sin((time * d.get("rate", 0.5) + d.get("phase", 0.0) + delay * index) * 2 * math.pi)
            if move in ("Turn", "Slide") and delay > 0 and count > 1:
                whole = 1 + delay * (count - 1)
                sig = max(0.0, min(1.0, (sig - delay * index / whole) * whole))
            if move == "Turn":
                q.append((ax, amount * sig))
            elif move == "Sway":
                q.append((ax, amount * sig * wave))
            elif move == "Spin":
                q.append((ax, amount * sig * time))
            elif move == "Slide":
                slide += ax * (amount * sig)
            elif move == "Bob":
                slide += ax * (amount * sig * wave)
            elif move == "Swell":
                scale += amount * sig
            elif move == "Pulse":
                scale += amount * sig * wave
        if q:
            a, angle = turn_of(q).to_axis_angle()
            turns[name] = (tuple(a), math.degrees(angle))
        if slide.length > 0:
            slides[name] = tuple(slide)
        if scale != 1.0:
            scales[name] = (scale,) * 3
    return dict(turns=turns, slides=slides, scales=scales)


def travel(*metres):
    """Signals Travel0..3 for four ways of the lenses (+ = pushed in)."""
    return {f"Travel{k}": way / max(LIFT_TRAVEL) for k, way in enumerate(metres)}


IN, OUT = LIFT_TRAVEL[0], -LIFT_TRAVEL[1]
STATES = {                                                # signals of typical moments, also for f05_takt.py
    "geparkt": dict(Parked=1), "geparkt_voll": dict(Parked=1, Load=1), "geparkt_sammeln": dict(Parked=1, **{COLLECT: 1}, Load=0.4), "geparkt_schluck": dict(Parked=1, **{COLLECT: 1, GULP: 1}, Load=0.6),
    "schweben": dict(Ridden=1), "fahrt": dict(Ridden=1, Speed=1, Throttle=0.4), "sprint": dict(Ridden=1, Speed=1, Boost=1, Throttle=1, Load=1),
    "rechts": dict(Ridden=1, Speed=1, Steer=1, Strafe=0.4), "links_voll": dict(Ridden=1, Speed=1, Steer=-1, Strafe=-1, Load=1), "bremsen": dict(Ridden=1, Speed=0.5, Brake=1, Steer=0.7, Load=0.5),
    "sammeln": dict(Ridden=1, Speed=0.3, Load=0.45, **{COLLECT: 1}), "sammeln_kurve": dict(Ridden=1, Speed=0.6, Steer=-1, Strafe=-0.5, Load=0.8, **{COLLECT: 1}),
    "schluck": dict(Ridden=1, Load=0.5, **{COLLECT: 1, GULP: 1}), "schluck_fahrt": dict(Ridden=1, Speed=1, Load=1, **{GULP: 1}),
    "entladen": dict(Ridden=1, Unload=1, Load=1), "entladen_leer": dict(Ridden=1, Unload=1, Brake=1, Steer=0.5), "geparkt_entladen": dict(Parked=1, Unload=1, Load=0.5),
    "feder_ein": dict(Ridden=1, **travel(IN, IN, IN, IN)), "feder_aus": dict(Ridden=1, **travel(OUT, OUT, OUT, OUT)), "feder_geparkt": dict(Parked=1, Load=1, **travel(OUT, OUT, OUT, OUT)),
    "feder_bremsen": dict(Ridden=1, Speed=0.5, Brake=1, **travel(IN, IN, OUT, OUT)), "feder_gas": dict(Ridden=1, Speed=0.5, Throttle=1, Load=1, **travel(OUT, OUT, IN, IN)),
    "feder_kurve": dict(Ridden=1, Speed=1, Steer=1, Strafe=0.4, **travel(IN, OUT, IN, OUT)), "feder_sammeln": dict(Ridden=1, Speed=0.3, Load=0.6, Steer=-1, **{COLLECT: 1}, **travel(OUT, IN, OUT, IN)),
}
POSES = {name: play(0.9, **signals) for name, signals in STATES.items()}
CLEAR = (
    ("sammeln", "Maulring", ("Sichel_R0", "Sichel_L0", "Kehle0", "Rumpf", "Ring")), ("geparkt_sammeln", "Fang3", ("Ring", "Fang2", "Fang4", "Iris0")),
    ("schluck_fahrt", "Fang0", ("Fang1", "Fang5", "Iris0", "Iris1", "Maulkardan", "Sammelkrone")), ("sammeln_kurve", "Maulkardan", ("Maulring", "Fang1", "Fang2", "Fang4", "Fang5", "Wirbel0")),
    ("sammeln", "Iris0", ("Iris1", "Iris6", "Maulkardan")), ("schluck", "Iris3", ("Iris2", "Iris4", "Fang2", "Fang3")), ("schluck", "Kehle1", ("Kehle0", "Kehle2", "Rumpf", "Wirbel1")),
    ("rechts", "Sichel_R2", ("Sichel_R1", "Sichel_R3", "Spange_R0", "Spange_R1")), ("links_voll", "Sichel_L3", ("Sichel_L2", "Sichel_L4", "Spange_L1", "Grossspeicher")),
    ("bremsen", "Flosse_R0", ("Sichel_R3", "Flosse_R1")), ("bremsen", "Flosse_R1", ("Sichel_R4", "Grossspeicher")), ("entladen_leer", "Feder1", ("Feder0", "Feder2", "Ventil2", "Ventil3")),
    ("sprint", "Feder2", ("Feder1", "Feder3", "Rumpf")), ("bremsen", "Kardan1", ("Auftrieb1", "Schwebekissen1")), ("bremsen", "Auftrieb3", ("Sichel_R4", "Ring")),
    ("geparkt", "Sattelblatt_R", ("Rumpf", "Sattelblatt_L", "Lehne")), ("geparkt", "Lenker", ("Rumpf", "Herzring1")), ("rechts", "Lenker", ("Rumpf", "Herzring1")),
)

# joints of the seated puppet in the pictures (right side): eyes at the game's camera
RIDER = {"hip": (0, 1.215, -0.270), "chest": (0, 1.500, -0.165), "head": (0, 1.785, -0.055), "thigh": (0.120, 1.190, -0.235), "knee": (0.340, 1.075, 0.100),
         "ankle": (0.575, 0.885, -0.060), "toe": (0.590, 0.848, 0.070), "shoulder": (0.235, 1.560, -0.145), "elbow": (0.380, 1.330, 0.030), "hand": (0.315, 1.170, 0.290)}
# the broadest miner of the game sits on Sitzpunkt with the pack on (Tools/Blender/common/rider.py)
RIDER_CLEAR = {"at": "Sitzpunkt", "pose": "sit", "figure": "Yellow", "poses": ("schweben", "fahrt", "sprint", "rechts", "links_voll", "bremsen", "sammeln", "schluck")}

# ------------------------------------------------------------------ pictures
MID = (0, 0.66, -0.03)
SHOTS = (
    ("vorne", dict(target=MID, yaw=214, pitch=24, distance=6.4, stage=0)),
    ("front", dict(target=MID, yaw=180, pitch=5, distance=6.2, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=4, distance=6.0, stage=0)),
    ("hinten", dict(target=MID, yaw=34, pitch=24, distance=6.4, stage=0)),
    ("oben", dict(target=MID, yaw=180, pitch=84, distance=6.6, stage=0)),
    ("maul", dict(target=(0, 0.68, 1.15), yaw=202, pitch=14, distance=2.7, stage=0, pose="sammeln")),
    ("herz", dict(target=(0, 0.86, 0.45), yaw=222, pitch=38, distance=2.6, stage=0)),
    ("flanke", dict(target=(1.55, 0.70, -0.1), yaw=250, pitch=30, distance=2.8, stage=0, pose="sammeln")),
    ("heck", dict(target=(0, 0.80, -1.30), yaw=28, pitch=24, distance=2.6, stage=0, pose="entladen")),
    ("unten", dict(target=(0, 0.45, 0), eye=(2.9, 0.10, 3.6), fov=36, stage=0)),
    ("ich", dict(eye=(0, 1.85, 0.0), target=(0, 1.10, 1.0), fov=70, stage=0, pose="fahrt")),
    ("fahrer", dict(target=(0, 0.95, 0), yaw=-118, pitch=12, distance=5.6, stage=2, dummy=True, pose="fahrt")),
    ("ausbau", dict(target=MID, yaw=146, pitch=24, distance=6.4, stage=4, pose="links_voll")),
    ("ausbau_hinten", dict(target=MID, yaw=-36, pitch=26, distance=6.4, stage=4, pose="geparkt_voll")),
    ("stufe1", dict(target=MID, yaw=34, pitch=20, distance=6.2, stage=1, size=(960, 540))),
    ("stufe2", dict(target=MID, yaw=34, pitch=20, distance=6.2, stage=2, size=(960, 540))),
    ("stufe3", dict(target=MID, yaw=214, pitch=14, distance=6.2, stage=3, size=(960, 540))),
    ("stufe4", dict(target=MID, yaw=34, pitch=20, distance=6.2, stage=4, size=(960, 540))),
    ("sammeln", dict(target=MID, yaw=212, pitch=16, distance=6.0, stage=0, pose="sammeln")),
    ("voll", dict(target=MID, yaw=150, pitch=30, distance=6.2, stage=0, pose="links_voll")),
    ("entladen", dict(target=MID, yaw=30, pitch=18, distance=6.0, stage=4, pose="entladen")),
    ("bremsen", dict(target=MID, yaw=36, pitch=14, distance=6.0, stage=0, pose="bremsen")),
    ("geparkt", dict(target=MID, yaw=222, pitch=12, distance=6.0, stage=0, pose="geparkt")),
    ("fern", dict(target=MID, yaw=214, pitch=10, distance=40, stage=4)),
    ("lod0", dict(target=MID, yaw=214, pitch=22, distance=6.4, stage=4)),
    ("lod1", dict(target=MID, yaw=214, pitch=22, distance=6.4, stage=4, level=1)),
    ("lod2", dict(target=MID, yaw=214, pitch=22, distance=6.4, stage=4, level=2)),
    ("feder_ruhe", dict(target=(1.12, 0.50, 0.93), yaw=226, pitch=27, distance=2.4, stage=0)),
    ("feder_ein", dict(target=(1.12, 0.50, 0.93), yaw=226, pitch=27, distance=2.4, stage=0, pose="feder_ein")),
    ("feder_aus", dict(target=(1.12, 0.50, 0.93), yaw=226, pitch=27, distance=2.4, stage=0, pose="feder_aus")),
    ("feder_geparkt", dict(target=(1.12, 0.45, 0.93), yaw=226, pitch=27, distance=2.4, stage=0, pose="feder_geparkt")),
    ("feder_heck", dict(target=(1.05, 0.55, -0.80), yaw=28, pitch=12, distance=2.4, stage=1)),
    ("feder_heck_ein", dict(target=(1.05, 0.55, -0.80), yaw=28, pitch=12, distance=2.4, stage=1, pose="feder_ein")),
    ("feder_heck_aus", dict(target=(1.05, 0.55, -0.80), yaw=28, pitch=12, distance=2.4, stage=1, pose="feder_aus")),
    ("feder_ganz", dict(target=MID, yaw=196, pitch=10, distance=8.0, stage=0, pose="feder_kurve")),
    ("lod2_oben", dict(target=MID, yaw=180, pitch=84, distance=6.6, stage=4, level=2)),
)
AUDIT_ALLOW = (
    ("motion", "Iris*", "Iris*", None, 0, "the seven blades share one row of movement without delay, they only ever turn together; the group Iris0..6 and all states are checked in step"),
)
AUDIT_GROUPS = (tuple(f"Iris{i}" for i in range(IRIS)),) + tuple({"name": name, "poses": (name,)} for name in STATES)
SUSPENSION = dict(frequency=1.1, damping=0.32, heave=0.10, pitch=5.0, roll=6.0, dive=2.5, lean=5.0)      # soft, floats on for two swings
RIG = {"seat": list(SEAT_POINT), "eye": [0, 1.85, 0], "footY": 0.0, "lensTravel": LIFT_PARKED, "petals": FANGS, "irisBlades": IRIS, "cells": CELLS,
       "stages": {"1": "Seitenspeicher (800 m3)", "2": "Heckspeicher (1600 m3)", "3": "Sammelkrone (25 %, 50 m)", "4": "Grossspeicher (4000 m3)"},
       "signals": "VehicleRig as it is. For this vehicle Dig = takes material in (0/1), Charge = pulse when a pack was swallowed, Load = share of the hold, Unload = intake empties the hold"}
