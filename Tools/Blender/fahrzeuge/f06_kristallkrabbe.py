"""f06 walking geode (AlienVehicle_CrystalCrawler): a closed bud on eight stilts that opens whenever it works.

IDEA. "Everything that works opens like a flower; what sleeps is a bud." Deep in a ring-shaped hull hangs a sounding crystal, the core,
in three nested gimbal rings. It sings rock apart. One motif at four sizes carries the whole creature: the big bud round the core,
the mouth bud in front, the ribs over the hold, the outlet at the stern. Closed they are quiet shells with light in the seams,
open they show the crystal that does the work. So one can always read what the machine is doing, also from the saddle and from behind.

SILHOUETTE. A ring on eight long arched legs that radiate from the core like spokes; on it the bud, highest point; in front of the bud
the rider on the neck; two sickles reach round the work place in front like a lyre and carry tuning forks; behind trails a slim
abdomen with ribs, between them the hold crystals. No crab: no claws, no jaws, no broad shell.

MATERIAL. Alien shell (class 11) in opal, lilac, mauve, plum and ink, joint class for hollows and the saddle, crystal class and glow
slots in the one accent, pink. The petals run from plum at the root to opal at the tip. No metal, no paint, no screws; joints are balls that
float in cups, glowing hubs between two rings, rollers of light.

WHAT MOVES, AND WHICH SIGNAL IT FOLLOWS
  springing   the game lets the hull bounce over the planted claws; the crystal pistons in the knees (Federbein0..7) take it up.
  walking     legs: WalkerLegs. Hull bobs and rolls with the steps (Gait), abdomen swings against them, a ripple runs over the ribs.
  asleep      Parked: hull sinks 0.48 m, all buds closed, sickles fold in, eyes sink and look down, feelers are lifted.
  awake       Ridden: the bud opens a hand wide, the core shows. Always: core turns and beats, gimbals tumble, petals breathe in a wave
              that runs round the bud, eyes hover, feelers touch the ground.
  dissolving  Dig: the mouth bud opens, three sound waves grow out of the lens until they span between the sickles and swell in turn
              (they travel outwards); sickles spread and sweep, the waves sweep with them; the tuning forks ring; the gimbals run faster.
  pulse       Charge: the ribs open one pair after the other from the stern to the core (four steps), the bud blooms, the gimbals rise out of
              it and race, the mouth opens wide, three rings telescope into a horn, the hull crouches and leans back. Release: all snaps back.
  hold        Load: six crystals rise between the ribs one after the other and grow, the lanterns (stage 1) swell, the abdomen sags.
  unloading   Unload: ribs and outlet bud open, crystals sink with the load, the lanterns pump, the abdomen lifts.
  steering    eyes, yoke, sickles and abdomen turn into the curve; the forks lie back at speed.
  stages      1 Kristallspeicher: two lanterns in bowls beside the abdomen. 2 Grossspeicher: a crescent at the stern with a turning wreath of
              crystals. 3 Feldschwingen: two arms with field flowers high beside the mouth.

Files: f06_mass.py (dimensions, joints, colours, shape library), f06_beine.py (legs), f06_panzer.py (hull, bud, core, abdomen, stages 1 and 2),
f06_scheren.py (mouth, waves, sickles, senses, stage 3), this file (movements, checks). f06_takt.py plays the movements like the game does.
"""
import math
import re

import bpy
from mathutils import Quaternion, Vector
from mathutils.bvhtree import BVHTree

import f06_beine
import f06_panzer
import f06_scheren
import fahrzeug_kit as V
from f06_mass import (BODY_PIVOT, FIELD, GRIP, KNEE_RANGE, LEGS, MOUTH_PETALS, PETALS, PIVOT_ARM, RIBS, SEAT, SEAT_TOP, SIDES, STEP, STORE, STROKE, leg_frame, leg_joints, mir)

NAME = "AlienVehicle_CrystalCrawler"
CATEGORY = "AlienTech"
DESCRIPTION = ("Wandelnde Druse: Knospe auf acht Stelzen (Bein0..7 mit Knie und Fuss), Klangkern in drei Kardanringen, Bluetenkelch (Kelch0..5, Kragen_L/R), "
               "Mundknospe (Blende0..5) mit Klangboegen und Pulsringen, zwei Sicheln mit Stimmgabeln, Hinterleib mit Rippen und Vorratskristallen. Pivot = Boden.")
SIZE = 9.0
OLD_SIZE = (9.0, 4.5, 8.8)
AO_REACH = 0.45
BUDGET = (108500, 36750, 8400)
PARTS = tuple(f"{n}{i}" for n in ("Bein", "Knie", "Fuss") for i in range(LEGS)) + tuple(f"Kelch{k}" for k in range(PETALS - 2)) + ("Kragen_L", "Kragen_R") + \
    tuple(f"Kardan{k}" for k in range(3)) + tuple(f"Blende{k}" for k in range(MOUTH_PETALS)) + tuple(f"{n}{k}" for n in ("Pulsring", "Klangbogen") for k in range(3)) + \
    tuple(f"{n}_{t}" for t in "LR" for n in ("Schwinge", "Sichel", "Lotse", "Speichersack", "Feldarm", "Feldrad")) + tuple(f"Gabel_{t}{k}" for t in "LR" for k in range(3)) + \
    tuple(f"Rippe_{t}{j}" for t in "LR" for j in range(len(RIBS))) + tuple(f"Vorrat{j}" for j in range(len(STORE))) + tuple(f"Auslass{k}" for k in range(5)) + \
    tuple(f"Taster_{t}{k}" for t in "LR" for k in range(2)) + ("Klangkern", "Klangauge", "Lenker", "Hinterleib", "Kristallspeicher", "Grossspeicher", "Speicherkranz", "Feldschwingen")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Hand_L", "Hand_R", "Fuss_L", "Fuss_R", "Feldpunkt", "Kamerapunkt") + tuple(f"Krallenpunkt{i}" for i in range(LEGS))
X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)


def build(r):
    b = r.part("Rumpf", pivot=BODY_PIVOT)
    f06_panzer.build(r, b)
    f06_beine.build(r, b)
    f06_scheren.build(r, b)
    motions(r)
    r.anchor("Sitzpunkt", SEAT, b)
    r.anchor("Augpunkt", SEAT + Vector((0, 0.98, 0.12)), b)
    for s, t in SIDES:
        r.anchor("Hand_" + t, mir(GRIP, s), "Lenker")
        r.anchor("Fuss_" + t, SEAT_TOP + Vector((s * 0.22, 0.08, -0.26)), b)
    r.anchor("Feldpunkt", FIELD + Vector((0, 0, 0.30)), b)
    r.anchor("Kamerapunkt", (0, 7.5, 0), b)                # the game takes it off the moving body (VehicleBay.BuildHeavy)


# ------------------------------------------------------------------ movements
def row(move, amount, signal, **more):
    """One row of the movement table. more: ease, rate, delay, phase, pace ("Way" = cycles per metre walked), axis."""
    return dict(move=move, amount=amount, signal=signal, **more)


STEPS = 1 / (4 * STROKE)                                  # gait cycles per metre (WalkerLegs)

# signals of the states the game can be in; metres per second
STATES = {
    "geparkt": (dict(Parked=1), 0), "geparkt_voll": (dict(Parked=1, Load=1), 0), "leerlauf": (dict(Ridden=1), 0),
    "gehen": (dict(Ridden=1, Speed=1, Walk=1), 5), "rueckwaerts": (dict(Ridden=1, Speed=1, Walk=-1, Load=1), 5),
    "seitwaerts": (dict(Ridden=1, Speed=1, Shuffle=1, Strafe=1), 5), "drehen": (dict(Ridden=1, Pivot=1, Steer=0.6), 2.5),
    "kurve": (dict(Ridden=1, Speed=1, Walk=0.7, Pivot=-0.3, Steer=-0.8), 5), "sprint": (dict(Ridden=1, Speed=1, Boost=1, Walk=1), 7),
    "bremsen": (dict(Ridden=1, Speed=0.5, Brake=1, Walk=1), 3), "graben": (dict(Ridden=1, Dig=1, Speed=0.6, Walk=1, Load=0.5), 3),
    "graben_seitwaerts": (dict(Ridden=1, Dig=1, Speed=0.6, Shuffle=-1, Strafe=-0.6, Load=1), 3), "graben_kurve": (dict(Ridden=1, Dig=1, Speed=0.6, Walk=0.8, Pivot=0.2, Steer=0.5, Load=1), 3),
    "graben_stand": (dict(Ridden=1, Dig=1), 0), "laden_viertel": (dict(Ridden=1, Charge=0.25, Load=1), 0), "laden_halb": (dict(Ridden=1, Charge=0.5), 0), "laden_dreiviertel": (dict(Ridden=1, Charge=0.75, Load=0.5), 0),
    "laden": (dict(Ridden=1, Charge=1), 0), "laden_voll": (dict(Ridden=1, Charge=1, Load=1), 0), "entladen": (dict(Ridden=1, Unload=1, Load=1), 0), "entladen_leer": (dict(Ridden=1, Unload=1, Load=0.1), 0),
}


def table():
    """{part: (kind, main axis, hint, rows)}"""
    t = {}

    def m(name, kind, axis, hint, *rows):
        t[name] = (kind, tuple(axis), hint, rows)

    m("Rumpf", "slide", Y, "hull on its legs (WalkerLegs keeps the points down): sinks while parked, crouches for a pulse, bobs with the steps",
      row("Slide", -0.48, "Parked", ease=1.6), row("Slide", 0.05, "Ridden", ease=2), row("Slide", -0.10, "Dig", ease=3), row("Slide", -0.30, "Charge", ease=5),
      row("Bob", 0.02, "Always", rate=0.28), row("Bob", 0.014, "Gait", ease=6, rate=2 * STEPS, pace="Way"),
      row("Sway", 0.6, "Gait", ease=6, rate=STEPS, pace="Way", axis=Z), row("Turn", -3.0, "Strafe", axis=Z), row("Turn", -2.0, "Steer", axis=Z),
      row("Turn", 3.0, "Brake", ease=6, axis=X), row("Turn", -2.5, "Throttle", ease=6, axis=X), row("Turn", 1.5, "Dig", ease=3, axis=X), row("Turn", -4.0, "Charge", ease=5, axis=X))
    for i in range(LEGS):
        n = leg_frame(i)[2]
        m(f"Bein{i}", "turn", Y, "hip: WalkerLegs.cs turns the leg plane (y) and lifts the thigh (leg normal)")
        m(f"Knie{i}", "turn", n, "knee: WalkerLegs.cs, axis = leg normal")
        m(f"Fuss{i}", "turn", n, "ankle: WalkerLegs.cs keeps the point upright")

    for k in range(PETALS):
        name, axis, turn = f06_panzer.petal_name(k), f06_panzer.BUD.hinge(k), k / PETALS
        if name.startswith("Kragen"):
            m(name, "turn", axis, "petal behind the rider, the back rest: + opens it forward, only a little",
              row("Turn", 3, "Ridden", ease=1.2), row("Sway", 0.6, "Always", rate=0.18, phase=turn), row("Turn", 3, "Dig", ease=2.5), row("Turn", 9, "Charge", ease=5))
            continue
        m(name, "turn", axis, "petal of the bud, + opens it outwards",
          row("Turn", 13, "Ridden", ease=1.2), row("Turn", 3, "Load", ease=1.5), row("Turn", 9, "Dig", ease=2.5), row("Turn", 32, "Charge", ease=6), row("Turn", 7, "Unload", ease=2.5),
          row("Sway", 1.4, "Always", rate=0.18, phase=turn), row("Sway", 2.0, "Gait", ease=6, rate=STEPS, phase=turn, pace="Way"), row("Sway", 3.5, "Dig", ease=3, rate=0.8, phase=turn))
    rise = (row("Slide", 0.04, "Ridden", ease=2, axis=Y), row("Slide", 0.60, "Charge", ease=5, axis=Y))
    m("Kardan0", "spin", X, "outer gimbal ring: tumbles, rises out of the bud while the pulse charges",
      *rise, row("Spin", 18, "Always"), row("Spin", 70, "Dig", ease=2), row("Spin", 240, "Charge", ease=2), row("Spin", 40, "Unload", ease=2))
    m("Kardan1", "spin", Z, "middle gimbal ring", row("Spin", -26, "Always"), row("Spin", -110, "Dig", ease=2), row("Spin", -330, "Charge", ease=2))
    m("Kardan2", "spin", X, "inner gimbal ring", row("Spin", 34, "Always"), row("Spin", 150, "Dig", ease=2), row("Spin", 460, "Charge", ease=2))
    m("Klangkern", "spin", Y, "the sounding crystal: turns, beats, rises with the gimbals",
      *rise, row("Spin", 20, "Always"), row("Spin", 90, "Dig", ease=2), row("Spin", 380, "Charge", ease=2), row("Pulse", 0.03, "Always", rate=0.8), row("Pulse", 0.03, "Dig", rate=2.4), row("Swell", 0.05, "Charge", ease=3))
    m("Lenker", "turn", Y, "steering yoke", row("Turn", 16, "Steer", ease=8), row("Turn", -7, "Strafe", ease=6, axis=Z))

    for k in range(MOUTH_PETALS):
        m(f"Blende{k}", "turn", f06_scheren.MOUTH.hinge(k), "petal of the mouth bud, + opens it",
          row("Turn", 5, "Ridden", ease=2), row("Sway", 1.5, "Ridden", rate=0.35, phase=k / MOUTH_PETALS), row("Turn", 60, "Dig", ease=5), row("Turn", 60, "Charge", ease=8))
    m("Klangauge", "scale", Y, "lens in the mouth", row("Swell", 0.07, "Dig", ease=3), row("Swell", 0.11, "Charge", ease=3), row("Pulse", 0.02, "Always", rate=0.8), row("Pulse", 0.04, "Dig", rate=3))
    for k in range(3):
        m(f"Klangbogen{k}", "scale", Y, "sound wave: gone while the mouth is closed (seed of 1/22 in the model); same ease as the petals: it only grows once they are open and is gone before they close",
          row("Swell", -(98, 80, 65)[k], "Always", ease=20), row("Swell", (119, 101, 86)[k], "Dig", ease=5), row("Pulse", 0.75, "Dig", ease=5, rate=1.6, phase=1 - k / 3), row("Sway", 3, "Dig", ease=3, rate=0.45))
        m(f"Pulsring{k}", "slide", Z, "ring of the horn: rests in the closed mouth, lies back round the lens while digging, telescopes forward while the pulse charges",
          row("Slide", (0.45, 0.85, 1.25)[k], "Charge", ease=8), row("Slide", (0, -0.14, -0.27)[k], "Dig", ease=8), row("Swell", 0.72, "Charge", ease=8), row("Bob", 0.018, "Charge", ease=3, rate=5, phase=k / 3))

    for s, side in SIDES:
        other = 0.5 if s < 0 else 0.0
        m("Schwinge_" + side, "turn", Y, "arm of the sickle at the hull, + turns right",
          row("Turn", 9 * s, "Dig", ease=3), row("Sway", 2.5, "Dig", ease=3, rate=0.45), row("Turn", 8 * s, "Charge", ease=4), row("Turn", -5 * s, "Parked", ease=2), row("Turn", 4, "Steer"), row("Turn", 3, "Strafe"),
          row("Turn", -5, "Parked", ease=2, axis=X), row("Turn", -4, "Charge", axis=X), row("Turn", -4, "Brake", ease=6, axis=X), row("Sway", 1.0, "Always", rate=0.21, phase=other, axis=X),
          row("Sway", 1.8, "Gait", ease=6, rate=STEPS, phase=other, pace="Way", axis=X))
        m("Sichel_" + side, "turn", Y, "sickle at the elbow, + turns right",
          row("Turn", 5 * s, "Dig", ease=3), row("Turn", 5 * s, "Charge", ease=4), row("Turn", -2.5 * s, "Parked", ease=2), row("Turn", -1.5 * s, "Boost", ease=3), row("Sway", 1.5, "Always", rate=0.24, phase=other),
          row("Sway", 2.0, "Dig", ease=3, rate=0.9, phase=other, axis=X))
        blade = f06_scheren.sickle(s)
        for k, (place, _) in enumerate(f06_scheren.FORKS):
            along = blade.frame(place)[2]
            back = f06_scheren.fork_way(s, k).cross(-along).normalized()
            m(f"Gabel_{side}{k}", "turn", back, "tuning fork, + lays it back",
              row("Sway", 1.5, "Always", rate=0.3, phase=0.2 * k + other), row("Turn", (14, 9, 5)[k], "Speed", ease=3), row("Turn", (5, 3, 2)[k], "Boost", ease=3), row("Turn", (17, 11, 6)[k], "Parked", ease=2), row("Turn", -14, "Dig", ease=4),
              row("Sway", 3.0, "Dig", ease=4, rate=5.5, phase=0.3 * k), row("Sway", 3.5, "Charge", ease=2, rate=7.5, phase=0.3 * k))
        m("Lotse_" + side, "turn", Y, "hovering eye: looks into the curve, sinks and looks down while parked",
          row("Turn", 16, "Steer", ease=5), row("Turn", 12, "Strafe", ease=4), row("Sway", 5, "Always", rate=0.13, phase=other), row("Turn", 10, "Dig", ease=3, axis=X), row("Turn", 22, "Parked", ease=2, axis=X),
          row("Turn", -8, "Boost", ease=3, axis=X), row("Bob", 0.035, "Always", rate=0.4, phase=other, axis=Y), row("Slide", -0.03, "Parked", ease=2, axis=Y))
        for k in range(2):
            m(f"Taster_{side}{k}", "turn", Y, "feeler, reads the ground beside the mouth",
              row("Sway", 6, "Always", rate=0.33, delay=0.3, phase=other), row("Sway", 3, "Always", rate=0.47, delay=0.2, phase=other, axis=X), row("Turn", -6, "Speed", ease=3, axis=X), row("Turn", -9, "Parked", ease=2, axis=X),
              row("Turn", -5, "Dig", ease=4, axis=X), row("Turn", -7, "Charge", ease=4, axis=X), row("Sway", 3, "Dig", rate=1.4, delay=0.3, phase=other))
        for j in range(len(RIBS)):
            m(f"Rippe_{side}{j}", "turn", (0, 0, -s), "rib over the hold (0 = rear), + opens it; opens in steps from the stern to the core",
              row("Turn", 26, "Charge", ease=7, delay=0.55), row("Turn", 28, "Unload", ease=4, delay=0.35), row("Turn", 6, "Load", ease=1.5), row("Turn", 5, "Dig", ease=3),
              row("Sway", 1.5, "Always", rate=0.25, delay=0.12), row("Sway", 2.0, "Gait", ease=6, rate=STEPS, delay=0.14, pace="Way"))
        m("Speichersack_" + side, "scale", Y, "lantern (stage 1): fills with the hold, pumps while unloading",
          row("Swell", 0.11, "Load", ease=1.5), row("Pulse", 0.012, "Always", rate=0.3, phase=other), row("Pulse", 0.035, "Unload", ease=3, rate=1.2, phase=other))
        m("Feldarm_" + side, "turn", (0, 0, -s), "field arm (stage 3), + spreads it outwards",
          row("Turn", 7, "Dig", ease=3), row("Turn", 5, "Charge", ease=3), row("Sway", 1.2, "Always", rate=0.26, phase=other), row("Turn", 9, "Parked", ease=2, axis=X), row("Turn", -4, "Boost", ease=3, axis=X))
        m("Feldrad_" + side, "spin", Z, "field flower (stage 3)", row("Spin", 24 * s, "Always"), row("Spin", 280 * s, "Dig", ease=2), row("Spin", 420 * s, "Charge", ease=2))

    m("Hinterleib", "turn", X, "abdomen: + lifts the stern; swings against the steps",
      row("Sway", 0.9, "Always", rate=0.22), row("Turn", 5, "Unload", ease=2.5), row("Turn", -1.5, "Load", ease=1.5), row("Turn", 3, "Boost", ease=3), row("Turn", 3, "Parked", ease=2),
      row("Turn", -4, "Steer", ease=3, axis=Y), row("Sway", 2.6, "Gait", ease=6, rate=STEPS, phase=0.25, pace="Way", axis=Y))
    for j in range(len(STORE)):
        m(f"Vorrat{j}", "slide", Y, "hold crystal (0 = front): the six rise one after the other and grow with the load",
          row("Slide", 0.34, "Load", ease=1.5, delay=0.6), row("Swell", 0.24, "Load", ease=1.5), row("Pulse", 0.015, "Always", rate=0.4, delay=0.16), row("Pulse", 0.03, "Dig", rate=1.5, delay=0.16))
    for k in range(5):
        m(f"Auslass{k}", "turn", f06_panzer.END.hinge(k), "petal of the outlet at the stern, + opens it", row("Turn", 55, "Unload", ease=4), row("Turn", 3, "Ridden", ease=2), row("Sway", 1.5, "Ridden", rate=0.4, phase=k / 5))
    m("Speicherkranz", "spin", Z, "wreath of crystals (stage 2), floats in its crescent", row("Spin", 8, "Always"), row("Spin", 45, "Dig", ease=2), row("Spin", 160, "Charge", ease=2), row("Pulse", 0.012, "Unload", ease=3, rate=1.2))
    return t


TABLE = table()


def extremes(name):
    """Lowest and highest value of the main movement of a part over all states of STATES (sways at full swing)."""
    kind, axis, _, rows = TABLE[name]
    if name[:-1] in ("Bein", "Knie", "Fuss"):
        return {"Bein": (-20, 20), "Knie": (-25, 25), "Fuss": (-20, 20)}[name[:-1]]
    want = {"turn": ("Turn", "Sway"), "spin": ("Spin",), "slide": ("Slide", "Bob"), "scale": ("Swell", "Pulse")}[kind]
    lo = hi = 0.0
    for signals, _ in STATES.values():
        on = with_gait(signals)
        a = b = 0.0
        for d in rows:
            if d["move"] not in want or tuple(d.get("axis", axis)) != axis:
                continue
            v = d["amount"] * on.get(d["signal"], 0.0)
            swing = d["move"] in ("Sway", "Bob", "Pulse")
            a, b = a - abs(v) if swing else a + v, b + abs(v) if swing else b + v
        lo, hi = min(lo, a), max(hi, b)
    if kind == "scale":
        return round(max(0.0, 1 + lo), 3), round(1 + hi, 3)
    return round(lo, 3), round(hi, 3)


def with_gait(signals):
    on = {"Always": 1.0, **signals}
    if any(k in on for k in ("Walk", "Shuffle", "Pivot")):
        on.setdefault("Gait", min(1.0, sum(abs(on.get(k, 0)) for k in ("Walk", "Shuffle", "Pivot"))))
    return on


def motions(r):
    for name, (kind, axis, hint, rows) in TABLE.items():
        lo, hi = extremes(name)
        r.motion(name, kind, axis, lo, hi, hint, [(d["move"], d["amount"], d["signal"]) for d in rows])
        for out, d in zip(r.motions[name]["drive"], rows):
            for key in ("ease", "rate", "delay", "phase", "pace", "axis"):
                if key in d:
                    out[key] = [round(c, 4) + 0.0 for c in d[key]] if key == "axis" else round(d[key], 4) if isinstance(d[key], float) else d[key]


# ------------------------------------------------------------------ the game's rig in Python: PartMotion and WalkerLegs
def turn_of(rows):
    q = Quaternion()
    for axis, deg in rows:
        q = Quaternion(Vector(axis).normalized(), math.radians(deg)) @ q
    return q


def _axis_angle(q):
    axis, angle = q.to_axis_angle()
    return tuple(axis), math.degrees(angle)


def _above(v, flat):
    return math.degrees(math.atan2(v.y, v.dot(flat)))


def _yaw(i, hip, to):
    _, d, _ = leg_frame(i)
    f = Vector((to.x - hip.x, 0, to.z - hip.z)).normalized()
    return Quaternion(Vector(Y), math.atan2(d.cross(f).y, d.dot(f)))


def leg_turns(i, body_slide, body_turn, cycle, walk, shuffle, pivot, gait):
    """Hip, knee and foot rotation of leg i (WalkerLegs.Place)."""
    hip, knee, ankle, tip = leg_joints(i)
    _, d, n = leg_frame(i)
    phase = (cycle + (i & 1) * 0.5) % 1.0
    stand = phase < 0.5
    stride = 1 - 4 * phase if stand else -math.cos((phase - 0.5) * 2 * math.pi)
    lift = 0.0 if stand else math.sin((phase - 0.5) * 2 * math.pi)
    go = Vector((shuffle + pivot * tip.z / PIVOT_ARM, 0, walk - pivot * tip.x / PIVOT_ARM))
    claw = tip + go * (STROKE * stride) + Vector((0, STEP * gait * lift, 0))
    level = body_turn.inverted()
    claw = level @ (claw - BODY_PIVOT - body_slide) + BODY_PIVOT
    foot = level @ _yaw(i, hip, claw)
    a = claw + foot @ (ankle - tip)
    swing = _yaw(i, hip, a)
    out = swing @ d
    a = a - hip
    up, lo = (knee - hip).length, (ankle - knee).length
    reach = min(max(a.length, abs(up - lo) + 0.01), up + lo - 0.01)
    aim = _above(a, out)
    upper = aim + math.degrees(math.acos(max(-1, min(1, (up * up + reach * reach - lo * lo) / (2 * up * reach)))))
    kx, ky = up * math.cos(math.radians(upper)), up * math.sin(math.radians(upper))
    ex, ey = reach * math.cos(math.radians(aim)), reach * math.sin(math.radians(aim))
    lower = math.degrees(math.atan2(ey - ky, ex - kx))
    first, second = upper - _above(knee - hip, d), lower - _above(ankle - knee, d)
    q0 = swing @ Quaternion(n, math.radians(first))
    q1 = Quaternion(n, math.radians(second - first))
    return q0, q1, (q0 @ q1).inverted() @ foot


def _rows_of_names():
    """Rows the table writes as "Name*" (manifest_to_cs.py: numbered 0..n-1, all alike): {part: (index, count)}. All others stand alone:
    for them a delay only shifts the phase, by the number at the end of the name."""
    groups = {}
    for name in TABLE:
        head = re.match(r"^(.*?)(\d+)$", name)
        if head:
            groups.setdefault(head.group(1), []).append((int(head.group(2)), name))
    out = {}
    for members in groups.values():
        first = TABLE[members[0][1]]
        if len(members) > 1 and sorted(i for i, _ in members) == list(range(len(members))) and all(TABLE[n][1] == first[1] and TABLE[n][3] == first[3] for _, n in members):
            out.update({n: (i, len(members)) for i, n in members})
    return out


ROWS_OF_NAMES = _rows_of_names()


class Rig:
    """PartMotion.Step and WalkerLegs.Step for the preview: signals ease in and out like in the game."""

    def __init__(self):
        self.time = self.way = 0.0
        self.sprung = Vector(), Quaternion()              # what the springs add to the hull (the game computes it)
        self.tracks = []
        for name, (kind, axis, _, rows) in TABLE.items():
            tail = re.search(r"\d+$", name)
            for d in rows:
                index, count = ROWS_OF_NAMES.get(name, (0, 1))
                delay = d.get("delay", 0.0)
                whole = 1 + delay * (count - 1)
                self.tracks.append(dict(d, part=name, axis=Vector(d.get("axis", axis)).normalized(), start=delay * index / whole, span=1 / whole, shown=0.0, angle=0.0,
                                        shift=d.get("phase", 0.0) + delay * (index if name in ROWS_OF_NAMES else int(tail.group()) if tail else 0)))

    def step(self, seconds, signals, walked=0.0, settle=False):
        self.time += seconds
        self.way += walked
        self.on = with_gait(signals)
        for t in self.tracks:
            v = self.on.get(t["signal"], 0.0)
            if t["move"] in ("Turn", "Slide") and t["span"] < 1:
                v = max(0.0, min(1.0, (v - t["start"]) / t["span"]))
            t["shown"] = v if settle else lerp_exp(t["shown"], v, t.get("ease", 4), seconds)
            if t["move"] == "Spin":
                t["angle"] = (t["angle"] + t["amount"] * t["shown"] * seconds) % 360

    def pose(self):
        """dict(turns, slides, scales) for Vehicle.pose."""
        q, slides, scales = {}, {}, {}
        for t in self.tracks:
            n, a = t["part"], t["amount"] * t["shown"]
            wave = math.sin(((self.way if t.get("pace") == "Way" else self.time) * t.get("rate", 0.5) + t["shift"]) * 2 * math.pi)
            if t["move"] in ("Turn", "Sway", "Spin"):
                q.setdefault(n, []).append((t["axis"], t["angle"] if t["move"] == "Spin" else a if t["move"] == "Turn" else a * wave))
            elif t["move"] in ("Slide", "Bob"):
                slides[n] = slides.get(n, Vector()) + t["axis"] * (a if t["move"] == "Slide" else a * wave)
            else:
                scales[n] = scales.get(n, 1.0) + (a if t["move"] == "Swell" else a * wave)
        q = {n: turn_of(v) for n, v in q.items()}
        slides["Rumpf"] = slides.get("Rumpf", Vector()) + self.sprung[0]
        q["Rumpf"] = self.sprung[1] @ q.get("Rumpf", Quaternion())
        body = slides.get("Rumpf", Vector()), q.get("Rumpf", Quaternion())
        turns = {n: _axis_angle(v) for n, v in q.items()}
        for i in range(LEGS):
            for part, v in zip(("Bein", "Knie", "Fuss"), leg_turns(i, *body, self.way * STEPS, *(self.on.get(k, 0) for k in ("Walk", "Shuffle", "Pivot", "Gait")))):
                turns[f"{part}{i}"] = _axis_angle(v)
        return dict(turns=turns, slides={n: tuple(v) for n, v in slides.items()}, scales={n: (max(1e-4, v),) * 3 for n, v in scales.items()})


def lerp_exp(a, b, ease, seconds):
    return a + (b - a) * (1 - math.exp(-ease * seconds))


def play(time=0.0, way=0.0, heave=0.0, pitch=0.0, roll=0.0, **signals):
    """Pose for settled signals after `time` seconds and `way` metres; heave (m), pitch and roll (degrees) = where the sprung hull stands."""
    rig = Rig()
    rig.sprung = Vector((0, heave, 0)), turn_of(((X, pitch), (Z, roll)))
    rig.step(0.0, signals, settle=True)
    rig.step(time, signals, way, settle=True)
    return rig.pose()


POSES = {
    "geparkt": play(0.4, Parked=1),
    "gehen": play(0.7, 0.75, Ridden=1, Speed=1, Walk=1),
    "seitwaerts": play(0.7, 0.75, Ridden=1, Speed=1, Shuffle=1, Strafe=1),
    "graben": play(0.55, 0.2, Ridden=1, Dig=1, Walk=1, Speed=0.6, Load=0.6),
    "graben_links": play(1.66, 0.7, Ridden=1, Dig=1, Shuffle=-1, Strafe=-0.6, Speed=0.6, Load=1),
    "laden_halb": play(0.8, Ridden=1, Charge=0.5, Load=0.5),
    "laden": play(1.1, Ridden=1, Charge=1, Load=0.7),
    "entladen": play(0.5, Ridden=1, Unload=1, Load=0.6),
    "voll": play(0.5, Ridden=1, Load=1),
    # the hull at the ends of its springs over standing claws, and in a stride with the hull rolled and pitched
    "feder_ein": play(0.4, Parked=1, heave=-0.16), "feder_aus": play(0.4, Ridden=1, heave=0.16),
    "feder_gehen": play(0.7, 0.25, Ridden=1, Speed=1, Walk=1, heave=-0.16, pitch=3.0, roll=4.0),
    "feder_seitwaerts": play(0.7, 0.5, Ridden=1, Speed=1, Shuffle=1, Strafe=1, heave=0.16, pitch=-3.0, roll=-4.0),
    # every knee at the ends of the way its piston is built for
    "knie_ein": dict(turns={f"Knie{i}": (tuple(leg_frame(i)[2]), -KNEE_RANGE) for i in range(LEGS)}), "knie_aus": dict(turns={f"Knie{i}": (tuple(leg_frame(i)[2]), KNEE_RANGE) for i in range(LEGS)}),
}
_LEGS_FRONT = tuple(f"{p}{i}" for p in ("Bein", "Knie", "Fuss") for i in (6, 7))
_LEGS_REAR = tuple(f"{p}{i}" for p in ("Bein", "Knie", "Fuss") for i in (0, 1))
_LEGS = tuple(f"{p}{i}" for p in ("Bein", "Knie", "Fuss") for i in range(LEGS))
CLEAR = tuple((pose, part, others) for pose in ("gehen", "seitwaerts", "graben", "graben_links", "laden") for part, others in (
    ("Sichel_L", _LEGS_FRONT + ("Rumpf", "Feldrad_L")), ("Sichel_R", _LEGS_FRONT + ("Rumpf", "Feldrad_R")), ("Schwinge_L", _LEGS_FRONT + ("Rumpf",)), ("Schwinge_R", _LEGS_FRONT + ("Rumpf",)),
    ("Kelch0", _LEGS + ("Kardan0", "Rumpf")), ("Kelch1", _LEGS + ("Kardan0", "Rumpf")), ("Klangbogen1", ("Sichel_L", "Sichel_R", "Blende0", "Blende3", "Rumpf")),
    ("Pulsring0", ("Blende0", "Blende1", "Blende2", "Blende3", "Pulsring1")), ("Hinterleib", _LEGS_REAR + ("Rumpf",)))) + tuple(
    (pose, f"{part}{a}", (f"{part}{a + 2}",)) for pose in ("gehen", "seitwaerts", "graben") for part in ("Knie", "Fuss") for a in range(LEGS - 2)) + (
    ("entladen", "Rippe_L2", ("Speichersack_L", "Kristallspeicher", "Vorrat1", "Vorrat2")), ("entladen", "Rippe_R2", ("Speichersack_R", "Kristallspeicher", "Vorrat1", "Vorrat2")),
    ("voll", "Vorrat5", ("Rippe_L0", "Rippe_R0", "Speicherkranz", "Grossspeicher")), ("laden", "Speicherkranz", ("Grossspeicher", "Hinterleib")))
AUDIT_ALLOW = ()
AUDIT_GROUPS = tuple({"name": n, "parts": tuple(f"Federbein{i}_{h}" for i in range(LEGS) for h in ("Zylinder", "Stange")) + _LEGS, "poses": (n,)} for n in POSES)
SUSPENSION = dict(frequency=1.6, damping=0.45, heave=0.16, pitch=3.0, roll=4.0, dive=3.0, lean=2.5)     # the hull sways over the planted claws

# the kneeling rider of the game (clip "Ride")
_S = SEAT_TOP
RIDER = {n: tuple(_S + Vector(v)) for n, v in {"hip": (0, 0.45, -0.02), "chest": (0, 0.88, 0.04), "head": (0, 1.24, 0.10), "thigh": (0.12, 0.43, 0), "knee": (0.22, 0.14, 0.10), "ankle": (0.22, 0.10, -0.28), "toe": (0.24, 0.06, -0.36),
                                               "shoulder": (0.24, 0.98, 0.06), "elbow": (0.36, 0.76, 0.18), "hand": (0.34, 0.83, 0.38)}.items()}
# room the rider needs, wider than the figure (shoulders 0.9 m): (middle above the saddle, half sizes)
RIDER_ROOM = (((0, 0.84, 0.03), (0.45, 0.36, 0.21)), ((0, 0.42, -0.02), (0.27, 0.27, 0.24)), ((0, 1.34, 0.10), (0.17, 0.20, 0.17)), ((0, 0.18, -0.02), (0.32, 0.14, 0.36)))


def rider_hits(r, pose):
    """Parts that reach into the room of the rider in a pose ({part: face pairs})."""
    r.pose(**pose)
    mw = r.obj("Rumpf").matrix_world
    trees = []
    for c, h in RIDER_ROOM:
        pts, faces, n = [], [], 16
        for i in range(9):
            for k in range(n):
                a, e = 2 * math.pi * k / n, math.pi * i / 8
                p = _S + Vector((c[0] + h[0] * math.sin(e) * math.cos(a), c[1] - h[1] * math.cos(e), c[2] + h[2] * math.sin(e) * math.sin(a)))
                pts.append(mw @ (V.K.B(p) - V.K.B(BODY_PIVOT)))
        for i in range(8):
            faces += [(i * n + k, i * n + (k + 1) % n, (i + 1) * n + (k + 1) % n, (i + 1) * n + k) for k in range(n)]
        trees.append(BVHTree.FromPolygons(pts, faces))
    out = {}
    for p in r.parts:
        t = r.tree(p.name)
        n = sum(len(t.overlap(q)) for q in trees)
        if n:
            out[p.name] = n
    r.pose()
    return out


def _install():
    """Local additions to the kit, for this module only:
    * check(): "Bein" is reserved for the legs this model has; the room of the rider is tested in every pose;
    * occlusion is baked with the buds half open, otherwise everything they show when they open would be black;
      the sound waves (1/22 of their size at rest) get no occlusion at all;
    * findings of the audit name the line that uses a shape of f06_mass, not the line inside the library."""
    base, bake = V.check, V.K.bake_surface
    V._MODULE = re.compile(r"f0[1-57-9]_\w+\.py$|f06_(beine|panzer|scheren)\.py$")

    def mine(tool):
        return any(p.name.startswith("Klangbogen") for p in tool.parts)

    def check(r, mod):
        bad = base(r, mod)
        if getattr(mod, "NAME", None) != NAME:
            return bad
        bad = [b for b in bad if not (b.startswith("Bein") and b.endswith("name reserved for walking legs"))]
        for tag, pose in {"ruhe": {}, **POSES}.items():
            hits = rider_hits(r, pose)
            if hits:
                bad.append(f"rider, pose {tag}: {hits}")
        return bad

    def bake_open(tool, reach):
        if not mine(tool):
            return bake(tool, reach)
        opened = {}
        for p in tool.parts:
            n = p.name
            deg = 34 if n.startswith("Kelch") else 12 if n.startswith("Kragen") else 55 if n.startswith("Blende") else 18 if n.startswith("Rippe") else 45 if n.startswith("Auslass") else 0
            if deg:
                opened[p] = deg
                p.obj.rotation_quaternion = Quaternion(V.K.B_axis(TABLE[n][1]), math.radians(-deg))
        bpy.context.view_layer.update()
        bake(tool, reach)
        for p in opened:
            p.obj.rotation_quaternion = Quaternion()
        bpy.context.view_layer.update()
        for p in tool.parts:
            if p.name.startswith("Klangbogen"):
                col = p.obj.data.color_attributes["Col"]
                data = [0.0] * (len(p.obj.data.loops) * 4)
                col.data.foreach_get("color_srgb", data)
                data[3::4] = [1.0] * (len(data) // 4)
                col.data.foreach_set("color_srgb", data)
    V.check, V.K.bake_surface = check, bake_open


_install()

MID = (0, 1.9, 0.0)
SHOTS = (
    ("vorne", dict(target=MID, yaw=212, pitch=18, distance=15.5, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=5, distance=15.0, stage=0)),
    ("front", dict(target=MID, yaw=180, pitch=5, distance=15.0, stage=0)),
    ("hinten", dict(target=MID, yaw=34, pitch=24, distance=15.5, stage=0)),
    ("oben", dict(target=MID, yaw=180, pitch=84, distance=17.0, stage=0)),
    ("unten", dict(target=(0, 1.6, 0.0), eye=(5.0, 0.25, 7.0), fov=42, stage=0)),
    ("knospe", dict(target=(0, 3.0, 0.2), yaw=150, pitch=30, distance=7.0, stage=0)),
    ("bluete", dict(target=(0, 3.2, 0.2), yaw=40, pitch=38, distance=8.5, stage=0, pose="laden")),
    ("mund", dict(target=(0, 1.8, 2.8), yaw=205, pitch=10, distance=6.0, stage=0)),
    ("sichel", dict(target=(1.7, 1.7, 3.2), yaw=228, pitch=20, distance=5.0, stage=0)),
    ("bein", dict(target=(3.3, 1.7, 0.6), yaw=238, pitch=8, distance=6.0, stage=0)),
    ("hinterleib", dict(target=(0, 2.1, -2.9), yaw=38, pitch=24, distance=6.0, stage=0)),
    ("fahrer", dict(target=(0, 3.2, 1.6), yaw=-118, pitch=12, distance=6.5, stage=1, dummy=True)),
    ("geparkt", dict(target=(0, 1.6, 0), yaw=212, pitch=14, distance=15.0, stage=3, pose="geparkt")),
    ("gehen", dict(target=MID, yaw=236, pitch=9, distance=15.0, stage=0, pose="gehen")),
    ("seitwaerts", dict(target=MID, yaw=190, pitch=8, distance=15.5, stage=0, pose="seitwaerts")),
    ("graben", dict(target=(0, 1.7, 1.0), yaw=212, pitch=16, distance=16.0, stage=0, pose="graben")),
    ("graben_hinten", dict(target=(0, 1.8, 0.8), yaw=25, pitch=26, distance=17.0, stage=3, pose="graben")),
    ("laden", dict(target=(0, 1.9, 0.4), yaw=222, pitch=14, distance=15.0, stage=0, pose="laden")),
    ("laden_hinten", dict(target=(0, 2.1, -0.3), yaw=35, pitch=26, distance=15.0, stage=3, pose="laden")),
    ("laden_halb", dict(target=(0, 1.9, 0.2), yaw=60, pitch=18, distance=15.0, stage=0, pose="laden_halb")),
    ("entladen", dict(target=(0, 2.0, -1.6), yaw=40, pitch=20, distance=11.0, stage=1, pose="entladen")),
    ("voll", dict(target=MID, yaw=38, pitch=20, distance=15.0, stage=2, pose="voll")),
    ("stufe1", dict(target=MID, yaw=40, pitch=20, distance=15.0, stage=1)),
    ("stufe2", dict(target=MID, yaw=40, pitch=20, distance=15.0, stage=2)),
    ("stufe3", dict(target=MID, yaw=40, pitch=20, distance=15.0, stage=3)),
    ("ausbau", dict(target=MID, yaw=148, pitch=20, distance=15.5, stage=3)),
    ("fern", dict(target=MID, yaw=212, pitch=12, distance=50.0, stage=3)),
    ("lod0", dict(target=MID, yaw=212, pitch=18, distance=15.5, stage=3, level=0)),
    ("lod1", dict(target=MID, yaw=212, pitch=18, distance=15.5, stage=3, level=1)),
    ("lod2", dict(target=MID, yaw=212, pitch=18, distance=15.5, stage=3, level=2)),
    ("feder_ruhe", dict(target=(2.9, 2.1, 1.0), yaw=196, pitch=4, distance=5.0, stage=0)),
    ("feder_ein", dict(target=(2.9, 2.1, 1.0), yaw=196, pitch=4, distance=5.0, stage=0, pose="feder_ein")),
    ("feder_aus", dict(target=(2.9, 2.1, 1.0), yaw=196, pitch=4, distance=5.0, stage=0, pose="feder_aus")),
    ("knie_ein", dict(target=(2.9, 2.1, 1.0), yaw=196, pitch=4, distance=5.0, stage=0, pose="knie_ein")),
    ("knie_aus", dict(target=(2.9, 2.1, 1.0), yaw=196, pitch=4, distance=5.0, stage=0, pose="knie_aus")),
    ("feder_gehen", dict(target=(2.9, 2.1, 0.0), yaw=228, pitch=5, distance=8.0, stage=0, pose="feder_gehen")),
    ("feder_seitwaerts", dict(target=MID, yaw=180, pitch=4, distance=12.0, stage=0, pose="feder_seitwaerts")),
    ("feder_nah", dict(target=(2.95, 2.45, 0.7), yaw=182, pitch=2, distance=2.2, stage=0)),
    ("lod2_hinten", dict(target=MID, yaw=34, pitch=24, distance=15.5, stage=3, level=2)),
)
RIG = {"seat": list(SEAT), "fit": "SpawnFitted into 9 x 4.5 x 10 m", "legs": LEGS, "legSegments": ["Bein", "Knie", "Fuss"], "stroke": STROKE, "stepHeight": STEP, "pivotArm": PIVOT_ARM,
       "gait": "WalkerLegs.cs: even and odd legs in turn, cycles counted by the way", "stages": {"1": "Kristallspeicher", "2": "Grossspeicher", "3": "Feldschwingen"}}
