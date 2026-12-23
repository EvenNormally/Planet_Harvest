"""f06 crystal crab (AlienVehicle_CrystalCrawler): a broad eight-legged crab of alien make, half shell, half crystal.

A broad vaulted shell of mother-of-pearl over a dark core: six ribbed scallops on the back (the vent plates), a fringe of
smaller ones between the legs, a ridge of pink crystals that ends in the crown behind the rider. Eight three-part legs, armour
that floats round a slender core, with lenses for joints and a big crystal for a claw. Two unequal claws in front, left the
heavy crusher, right the slim cutter; between them the dissolving field, a lens behind iris blades inside two counter rotating
rings. Jaws, mouth flaps, palps, stalked eyes with lids, two antennae; saddle with yoke, gills on the rear flanks, the tail
curled under the stern. Stage parts: Kristallspeicher (1), Grossspeicher (2), Feldschwingen with two field arms and wheels (3).
Nothing is bolted, there is no metal and no paint; one accent only (pink, glow slots).

Files: f06_mass.py (dimensions, joints, colours, shape library), f06_beine.py, f06_scheren.py, f06_panzer.py (shapes), this file
(movements, poses, checks). f06_takt.py plays the movements like the game does.

The legs are not in the movement table: Vehicles/WalkerLegs.cs sets hip, knee and foot from the way the body walks, so the
claws stand still on the ground. Everything else is a row of Vehicles/VehicleMotions.cs (manifest_to_cs.py writes them).
"""
import math

from mathutils import Quaternion, Vector

import f06_beine
import f06_panzer
import f06_scheren
import fahrzeug_kit as V
from f06_mass import (BODY_PIVOT, FIELD, GRIP, IRIS_COUNT, LEGS, PIVOT_ARM, SEAT, SIDES, STEP, STROKE, finger_axis, leg_frame, leg_joints, mir)

NAME = "AlienVehicle_CrystalCrawler"
CATEGORY = "AlienTech"
DESCRIPTION = ("Kristallkrabbe: achtbeiniger Laeufer (Bein0..7 mit Knie und Fuss), zwei ungleiche Scheren, Zersetzungsfeld im Gesicht "
               "(Ring, Ring2, Iris0..5, Feldkern), Stielaugen, Panzerklappen mit Kristallbuendeln, Kristallkrone, Sattel, Schwanz. Pivot = Boden.")
SIZE = 9.0
OLD_SIZE = (9.0, 4.5, 8.8)
AO_REACH = 0.45
PARTS = tuple(f"{n}{i}" for n in ("Bein", "Knie", "Fuss") for i in range(LEGS)) + tuple(f"{n}_{t}" for t in "LR" for n in (
    "Scherenschulter", "Scherenarm", "Schere", "Scherenfinger", "Kiefer", "Mundklappe", "Auge", "Lid", "Feldarm", "Feldrad", "Speichersack")) + \
    tuple(f"{n}_{t}{i}" for t in "LR" for n, c in (("Taster", 2), ("Fuehler", 2), ("Kieme", 3)) for i in range(c)) + \
    tuple(f"Iris{k}" for k in range(IRIS_COUNT)) + tuple(f"Panzer{k}" for k in range(6)) + tuple(f"Kristall{k}" for k in range(7)) + \
    ("Ring", "Ring2", "Feldkern", "Krone", "Lenker", "Herz", "Schwanz0", "Schwanz1", "Schwanz2", "Kristallspeicher", "Grossspeicher",
     "Speicherkranz", "Feldschwingen")
ANCHORS = ("Sitzpunkt", "Augpunkt", "Hand_L", "Hand_R", "Fuss_L", "Fuss_R", "Feldpunkt", "Kamerapunkt") + tuple(f"Krallenpunkt{i}" for i in range(LEGS))
X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)


def _install_check():
    """fahrzeug_kit.check() is written for hover vehicles: "Bein" is reserved for the legs this model has, and "Ring" turns
    about z on heavy vehicles. Exactly these findings are dropped, for this module only."""
    base = V.check

    def check(r, mod):
        bad = base(r, mod)
        if getattr(mod, "NAME", None) != NAME:
            return bad
        return [b for b in bad if not (b.startswith("Bein") and b.endswith("name reserved for walking legs"))
                and not (b.startswith("Ring") and b.endswith("turns this name about y"))]
    V.check = check


_install_check()


def build(r):
    b = r.part("Rumpf", pivot=BODY_PIVOT)
    f06_panzer.build(r, b)
    f06_beine.build(r, b)
    f06_scheren.build(r, b)
    motions(r)
    r.anchor("Augpunkt", SEAT + Vector((0, 0.80, 0.10)), b)
    for s, t in SIDES:
        r.anchor("Hand_" + t, mir(GRIP, s), "Lenker")
        r.anchor("Fuss_" + t, SEAT + Vector((s * 0.22, 0.08, -0.26)), b)
    r.anchor("Feldpunkt", FIELD + Vector((0, 0, 0.30)), b)
    r.anchor("Kamerapunkt", (0, 7.5, 0), b)                # the game takes it off the moving body (VehicleBay.BuildHeavy)


# ------------------------------------------------------------------ movements
def row(move, amount, signal, **more):
    """One row of the movement table. more: ease, rate, delay, mirror, phase, pace ("Way" = cycles per metre walked), axis."""
    return dict(move=move, amount=amount, signal=signal, **more)


STEPS = 1 / (4 * STROKE)                                  # gait cycles per metre (WalkerLegs)


def table():
    """{part: (kind, axis, lowest, highest, hint, rows)}"""
    t = {}

    def m(name, kind, axis, lo, hi, hint, *rows):
        t[name] = (kind, tuple(axis), lo, hi, hint, rows)

    m("Rumpf", "slide", Y, -0.50, 0.10, "body on its legs (WalkerLegs keeps the claws down): sinks while parked, ducks for a pulse, bobs with the steps",
      row("Slide", -0.48, "Parked", ease=1.6), row("Slide", 0.05, "Ridden", ease=2), row("Slide", -0.12, "Dig", ease=3), row("Slide", -0.34, "Charge", ease=5),
      row("Bob", 0.02, "Always", rate=0.28), row("Bob", 0.04, "Gait", ease=6, rate=2 * STEPS, pace="Way"),
      row("Sway", 1.2, "Gait", ease=6, rate=STEPS, pace="Way", axis=Z), row("Turn", -3.0, "Strafe", axis=Z), row("Turn", -2.0, "Steer", axis=Z),
      row("Turn", 3.0, "Brake", ease=6, axis=X), row("Turn", -2.5, "Throttle", ease=6, axis=X), row("Turn", 2.0, "Dig", ease=3, axis=X),
      row("Turn", -3.0, "Charge", ease=5, axis=X))
    for i in range(LEGS):
        _, d, n = leg_frame(i)
        m(f"Bein{i}", "turn", Y, -20, 20, "hip: WalkerLegs.cs turns the leg plane (y) and lifts the thigh (leg normal)")
        m(f"Knie{i}", "turn", n, -25, 25, "knee: WalkerLegs.cs, axis = leg normal")
        m(f"Fuss{i}", "turn", n, -20, 20, "ankle: WalkerLegs.cs keeps the claw upright")

    for s, side in SIDES:
        k = 1 if s < 0 else 0
        m("Scherenschulter_" + side, "turn", Y, -20, 20, "claw arm at the body, + turns right",
          row("Turn", -10 * s, "Parked", ease=2), row("Turn", 12 * s, "Dig", ease=3), row("Turn", -7 * s, "Charge", ease=4), row("Turn", -5 * s, "Boost", ease=3),
          row("Turn", 5, "Steer"), row("Sway", 1.5, "Always", rate=0.21, phase=0.5 * k), row("Sway", 3, "Gait", ease=6, rate=STEPS, phase=0.5 * k, pace="Way", axis=X),
          row("Turn", -7, "Brake", ease=6, axis=X), row("Turn", -4, "Ridden", ease=2, axis=X), row("Turn", 4, "Parked", ease=2, axis=X))
        m("Scherenarm_" + side, "turn", Y, -25, 25, "elbow of the claw arm",
          row("Turn", -14 * s, "Parked", ease=2), row("Turn", 9 * s, "Dig", ease=3), row("Turn", -9 * s, "Charge", ease=4), row("Turn", -6 * s, "Boost", ease=3),
          row("Sway", 2, "Always", rate=0.24, phase=0.5 * k), row("Sway", 3, "Dig", rate=0.7, phase=0.5 * k))
        m("Schere_" + side, "turn", X, -15, 15, "claw at the wrist: + tips down",
          row("Turn", 9, "Parked", ease=2), row("Sway", 2.5, "Always", rate=0.31, phase=0.3 * k), row("Sway", 6, "Dig", ease=3, rate=1.1, phase=0.5 * k),
          row("Turn", -5, "Charge", ease=4), row("Turn", -8 * s, "Charge", ease=4, axis=Y), row("Turn", 6, "Steer", axis=Y))
        m("Scherenfinger_" + side, "turn", finger_axis(s), -40, 10, "moving finger of the claw, - opens it",
          row("Turn", 8, "Parked", ease=3), row("Turn", -6, "Ridden", ease=3), row("Turn", -16, "Dig", ease=3), row("Sway", 11, "Dig", ease=4, rate=1.7, phase=0.5 * k),
          row("Turn", -24, "Charge", ease=3), row("Sway", 2.5, "Always", rate=0.37, phase=0.4 * k), row("Turn", -8, "Brake", ease=6))
        m("Kiefer_" + side, "turn", Y, -20, 20, "jaw beside the mouth",
          row("Sway", 2 * s, "Always", rate=0.5), row("Turn", 5 * s, "Dig", ease=3), row("Sway", 9 * s, "Dig", ease=3, rate=1.9), row("Turn", 7 * s, "Charge", ease=3))
        m("Mundklappe_" + side, "turn", X, -25, 15, "mouth flap below the field, - lifts it forwards",
          row("Sway", 5, "Always", rate=0.7, phase=0.5 * k), row("Sway", 10, "Dig", rate=2.1, phase=0.5 * k), row("Turn", -8, "Unload", ease=3))
        for i in range(2):
            m(f"Taster_{side}{i}", "turn", X, -20, 20, "palp, feels about",
              row("Sway", 6, "Always", rate=0.55, delay=0.25, phase=0.3 * k), row("Sway", 7, "Dig", rate=1.5, delay=0.25, phase=0.3 * k), row("Turn", 5, "Speed", ease=3))
        m("Auge_" + side, "turn", X, -20, 20, "eye stalk: folds outwards onto the shell while parked, looks into the curve",
          row("Turn", -58 * s, "Parked", ease=2.5, axis=Z), row("Turn", 12, "Dig", ease=3), row("Sway", 5, "Always", rate=0.17, phase=0.35 * k),
          row("Sway", 4, "Always", rate=0.23, phase=0.6 * k, axis=Z), row("Turn", -14, "Steer", ease=5, axis=Z), row("Turn", -10, "Strafe", ease=4, axis=Z), row("Turn", -10, "Boost", ease=3))
        m("Lid_" + side, "turn", X, 0, 120, "eye lid behind the ball, + closes it over the front",
          row("Turn", 105, "Parked", ease=3), row("Turn", 22, "Charge", ease=5), row("Turn", 12, "Boost", ease=4))
        m(f"Fuehler_{side}0", "turn", X, -30, 15, "antenna, - lays it back",
          row("Sway", 4, "Always", rate=0.43, phase=0.3 * k), row("Turn", -14, "Speed", ease=3), row("Turn", -10, "Boost", ease=3), row("Turn", 7, "Dig", ease=3),
          row("Turn", 10, "Steer", ease=5, axis=Y), row("Turn", -8, "Parked", ease=2))
        m(f"Fuehler_{side}1", "turn", Y, -20, 20, "outer antenna, whips",
          row("Sway", 6, "Always", rate=0.61, phase=0.3 * k), row("Sway", 4, "Speed", rate=1.7), row("Turn", 9, "Steer", ease=3), row("Sway", 5, "Charge", rate=5))
        for i in range(3):
            m(f"Kieme_{side}{i}", "turn", Y, *((-27, 5) if s > 0 else (-5, 27)), "gill blade on the rear flank, opens outwards",
              row("Sway", 5 * s, "Always", rate=0.36, delay=0.18), row("Turn", -14 * s, "Dig", ease=3), row("Turn", -8 * s, "Speed", ease=3),
              row("Sway", 5 * s, "Unload", rate=1.6, delay=0.18))
        m("Feldarm_" + side, "turn", X, -30, 10, "field arm (stage 3), folds up while parked",
          row("Turn", -24, "Parked", ease=2), row("Sway", 1.5, "Always", rate=0.26, phase=0.5 * k), row("Turn", 5, "Dig", ease=3), row("Turn", -5 * s, "Charge", ease=3, axis=Y))
        m("Feldrad_" + side, "spin", Z, 0, 420, "wheel of the field arm", row("Spin", 24 * s, "Always"), row("Spin", 300 * s, "Dig", ease=2), row("Spin", 420 * s, "Charge", ease=2))
        m("Speichersack_" + side, "scale", Y, 0.98, 1.17, "storage sac (stage 1), fills with the hold and pumps while unloading",
          row("Swell", 0.12, "Load", ease=1.5), row("Pulse", 0.012, "Always", rate=0.3, phase=0.5 * k), row("Pulse", 0.05, "Unload", ease=3, rate=1.2, phase=0.5 * k))

    m("Ring", "spin", Z, 0, 420, "outer ring of the field", row("Spin", 22, "Always"), row("Spin", 300, "Dig", ease=2), row("Spin", 420, "Charge", ease=1.5))
    m("Ring2", "spin", Z, -360, 0, "inner ring, runs against the outer one", row("Spin", -16, "Always"), row("Spin", -240, "Dig", ease=2), row("Spin", -360, "Charge", ease=1.5))
    for i in range(IRIS_COUNT):
        m(f"Iris{i}", "turn", Z, 0, 62, "iris blade in front of the lens, + opens it",
          row("Turn", 10, "Ridden", ease=3), row("Turn", 50, "Dig", ease=5), row("Turn", 50, "Charge", ease=4), row("Sway", 2, "Ridden", rate=0.4))
    m("Feldkern", "scale", Y, 0.95, 1.35, "lens of the dissolving field", row("Swell", 0.16, "Dig", ease=3), row("Swell", 0.28, "Charge", ease=3),
      row("Pulse", 0.03, "Always", rate=0.8), row("Pulse", 0.05, "Dig", rate=3), row("Spin", 30, "Always", axis=Z))
    m("Herz", "scale", Y, 0.94, 1.2, "glowing heart in the belly, beats", row("Pulse", 0.05, "Always", rate=0.9), row("Pulse", 0.06, "Dig", rate=1.8), row("Swell", 0.14, "Charge", ease=3))
    for i in range(6):
        m(f"Panzer{i}", "turn", Z, *((-1.2, 18) if i % 2 else (-18, 1.2)), "vent plate (even = left), hinged beside the spine: lifts its outer edge",
          row("Sway", -1.2, "Always", rate=0.3, mirror=True), row("Turn", -7, "Dig", ease=3, mirror=True), row("Turn", -15, "Charge", ease=5, delay=0.12, mirror=True),
          row("Turn", -5, "Unload", ease=3, mirror=True), row("Turn", -1.4, "Ridden", ease=2, mirror=True))
    for i in range(7):
        m(f"Kristall{i}", "scale", Y, 0.93, 1.36, "crystal cluster, grows with the hold",
          row("Swell", 0.26, "Load", ease=1.5), row("Swell", 0.06, "Dig", ease=2), row("Swell", 0.08, "Charge", ease=3), row("Swell", -0.05, "Parked", ease=1),
          row("Pulse", 0.012, "Always", rate=0.4, delay=0.14))
    m("Krone", "slide", Y, 0, 0.30, "big crystal in the middle of the back: rises and turns while the pulse charges",
      row("Slide", 0.28, "Charge", ease=3), row("Slide", 0.05, "Dig", ease=2), row("Bob", 0.012, "Always", rate=0.33), row("Spin", 4, "Always"), row("Spin", 36, "Dig", ease=2),
      row("Spin", 260, "Charge", ease=2), row("Swell", 0.06, "Load", ease=1.5))
    m("Lenker", "turn", Y, -20, 20, "steering yoke", row("Turn", 18, "Steer", ease=8), row("Turn", -8, "Strafe", ease=6, axis=Z))
    for i in range(3):
        m(f"Schwanz{i}", "turn", X, -10, 35, "tail segment curled under the stern, + unrolls it backwards",
          row("Sway", 2, "Always", rate=0.35, delay=0.18), row("Turn", 24, "Unload", ease=2.5), row("Turn", 6, "Boost", ease=3), row("Turn", -3, "Load", ease=1.5),
          row("Turn", -6, "Steer", ease=3, axis=Y), row("Sway", 3, "Gait", rate=STEPS, delay=0.12, pace="Way", axis=Y))
    m("Speicherkranz", "spin", Y, 0, 60, "storage ring round the crown (stage 2)", row("Spin", 8, "Always"), row("Spin", 50, "Dig", ease=2), row("Pulse", 0.02, "Unload", ease=3, rate=1.2))
    return t


TABLE = table()


def motions(r):
    for name, (kind, axis, lo, hi, hint, rows) in TABLE.items():
        r.motion(name, kind, axis, lo, hi, hint, [(d["move"], d["amount"], d["signal"]) for d in rows])
        for out, d in zip(r.motions[name]["drive"], rows):
            for key in ("ease", "rate", "delay", "mirror", "phase", "pace", "axis"):
                if key in d:
                    out[key] = [round(c, 4) + 0.0 for c in d[key]] if key == "axis" else d[key]


# ------------------------------------------------------------------ the game's rig in Python: PartMotion (settled signals) and WalkerLegs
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


def play(time=0.0, way=0.0, spin=True, **signals):
    """Pose of every part for settled signals, seconds and metres walked: dict(turns, slides, scales) for Vehicle.pose."""
    on = {"Always": 1.0, **signals}
    if any(k in on for k in ("Walk", "Shuffle", "Pivot")):
        on.setdefault("Gait", min(1.0, sum(abs(on.get(k, 0)) for k in ("Walk", "Shuffle", "Pivot"))))
    turns, slides, scales, body = {}, {}, {}, (Vector(), Quaternion())
    for name, (kind, axis, lo, hi, hint, rows) in TABLE.items():
        digits = len(name) - len(name.rstrip("0123456789"))
        index = int(name[-digits:]) if digits else 0
        count = sum(1 for n in TABLE if digits and n[:-digits] == name[:-digits] and n[-digits:].isdigit()) or 1
        q, slide, scale = [], Vector(), 1.0
        for d in rows:
            sig = on.get(d["signal"], 0.0)
            delay, amount = d.get("delay", 0.0), d["amount"] * (-1 if d.get("mirror") and index % 2 else 1)
            ax = Vector(d.get("axis", axis)).normalized()
            wave = math.sin(((way if d.get("pace") == "Way" else time) * d.get("rate", 0.5) + d.get("phase", 0.0) + delay * index) * 2 * math.pi)
            if d["move"] in ("Turn", "Slide") and delay:
                whole = 1 + delay * (count - 1)
                sig = max(0.0, min(1.0, (sig - delay * index / whole) * whole))
            if d["move"] == "Turn":
                q.append((ax, amount * sig))
            elif d["move"] == "Sway":
                q.append((ax, amount * sig * wave))
            elif d["move"] == "Spin" and spin:
                q.append((ax, amount * sig * time))
            elif d["move"] == "Slide":
                slide += ax * (amount * sig)
            elif d["move"] == "Bob":
                slide += ax * (amount * sig * wave)
            elif d["move"] == "Swell":
                scale += amount * sig
            elif d["move"] == "Pulse":
                scale += amount * sig * wave
        if name == "Rumpf":
            body = (slide, turn_of(q))
        if q:
            turns[name] = _axis_angle(turn_of(q))
        if slide.length > 0:
            slides[name] = tuple(slide)
        if scale != 1.0:
            scales[name] = (scale,) * 3
    for i in range(LEGS):
        for part, q in zip(("Bein", "Knie", "Fuss"), leg_turns(i, *body, way * STEPS, on.get("Walk", 0), on.get("Shuffle", 0), on.get("Pivot", 0), on.get("Gait", 0))):
            turns[f"{part}{i}"] = _axis_angle(q)
    return dict(turns=turns, slides=slides, scales=scales)


POSES = {
    "geparkt": play(0.4, Parked=1),
    "gehen": play(0.3, 0.55, Ridden=1, Speed=1, Walk=1),
    "seitwaerts": play(0.3, 0.55, Ridden=1, Speed=1, Shuffle=1, Strafe=1),
    "graben": play(0.9, 0.2, Ridden=1, Dig=1, Walk=1, Speed=0.6, Load=0.6),
    "laden": play(0.6, Ridden=1, Charge=1, Load=0.5),
    "entladen": play(0.5, Ridden=1, Unload=1, Load=1),
}
CLEAR = ()                                                # f06_takt.py checks whole cycles instead
AUDIT_ALLOW = (
    ("motion", "Panzer?", "Panzer?", None, 0, "vent plates open as one wave; f06_takt.py plays it in all states without contact, only a plate opened alone meets its neighbour"),
    ("motion", "Speichersack_?", "Kristallspeicher", None, 0, "the necks of the sac sit inside the end caps of its cage; the belly stays inside the cage bars at full size"),
    ("motion", "Herz", "Rumpf", None, 0, "the back of the heart is seated in the belly, its front swells in the free opening"),
    ("motion", "Kieme_*", "Rumpf", None, 0, "the root of the gill blade turns in its slot"),
)

# the kneeling rider of the game (clip "Ride": hips 0.51, head 1.20, hands 0.90 above the root)
RIDER = {"hip": (0, 3.97, 0.10), "chest": (0, 4.40, 0.16), "head": (0, 4.76, 0.22), "thigh": (0.12, 3.95, 0.12), "knee": (0.22, 3.66, 0.22),
         "ankle": (0.22, 3.62, -0.16), "toe": (0.24, 3.58, -0.24), "shoulder": (0.24, 4.50, 0.18), "elbow": (0.36, 4.28, 0.30), "hand": (0.34, 4.35, 0.50)}
MID = (0, 1.9, 0.2)
SHOTS = (
    ("vorne", dict(target=MID, yaw=212, pitch=20, distance=16.0, stage=0)),
    ("seite", dict(target=MID, yaw=-90, pitch=6, distance=15.0, stage=0)),
    ("front", dict(target=MID, yaw=180, pitch=6, distance=15.0, stage=0)),
    ("hinten", dict(target=MID, yaw=34, pitch=24, distance=16.0, stage=0)),
    ("oben", dict(target=MID, yaw=180, pitch=84, distance=17.0, stage=0)),
    ("gesicht", dict(target=(0, 1.9, 2.4), yaw=200, pitch=8, distance=6.4, stage=0)),
    ("schere", dict(target=(-1.7, 1.7, 3.4), yaw=150, pitch=16, distance=5.0, stage=0)),
    ("schere_rechts", dict(target=(1.7, 1.7, 3.4), yaw=215, pitch=16, distance=5.0, stage=0)),
    ("ruecken", dict(target=(0, 3.1, -0.4), yaw=150, pitch=42, distance=8.0, stage=0)),
    ("bein", dict(target=(3.3, 1.6, 0.4), yaw=250, pitch=8, distance=6.5, stage=0)),
    ("unten", dict(target=(0, 1.2, 0.2), eye=(5.5, 0.25, 7.5), fov=40, stage=0)),
    ("schwanz", dict(target=(0, 1.8, -2.9), yaw=22, pitch=10, distance=6.5, stage=0)),
    ("ausbau", dict(target=MID, yaw=146, pitch=24, distance=16.0, stage=3)),
    ("ausbau_hinten", dict(target=MID, yaw=-34, pitch=26, distance=16.0, stage=3)),
    ("geparkt", dict(target=MID, yaw=212, pitch=16, distance=15.0, stage=3, pose="geparkt")),
    ("gehen", dict(target=MID, yaw=232, pitch=10, distance=15.0, stage=0, pose="gehen")),
    ("seitwaerts", dict(target=MID, yaw=190, pitch=8, distance=15.0, stage=0, pose="seitwaerts")),
    ("graben", dict(target=MID, yaw=205, pitch=14, distance=15.0, stage=3, pose="graben")),
    ("laden", dict(target=MID, yaw=215, pitch=18, distance=15.0, stage=3, pose="laden")),
    ("entladen", dict(target=MID, yaw=40, pitch=16, distance=15.0, stage=2, pose="entladen")),
    ("fahrer", dict(target=(0, 3.4, 0.3), yaw=-118, pitch=14, distance=7.0, stage=1, dummy=True)),
    ("stufe1", dict(target=MID, yaw=40, pitch=20, distance=15.0, stage=1)),
    ("stufe2", dict(target=MID, yaw=40, pitch=20, distance=15.0, stage=2)),
    ("stufe3", dict(target=MID, yaw=40, pitch=20, distance=15.0, stage=3)),
    ("fern", dict(target=MID, yaw=212, pitch=12, distance=50.0, stage=3)),
    ("lod0", dict(target=MID, yaw=212, pitch=20, distance=16.0, stage=3, level=0)),
    ("lod1", dict(target=MID, yaw=212, pitch=20, distance=16.0, stage=3, level=1)),
    ("lod2", dict(target=MID, yaw=212, pitch=20, distance=16.0, stage=3, level=2)),
)
RIG = {"seat": list(SEAT), "fit": "SpawnFitted into 9 x 4.5 x 10 m", "legs": LEGS, "legSegments": ["Bein", "Knie", "Fuss"], "stroke": STROKE, "stepHeight": STEP, "pivotArm": PIVOT_ARM,
       "gait": "WalkerLegs.cs: even and odd legs in turn, cycles counted by the way", "stages": {"1": "Kristallspeicher", "2": "Grossspeicher", "3": "Feldschwingen"}}
